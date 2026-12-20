using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using TurnInlay.Core;

namespace TurnInlay.Runtime;

internal interface ITurnInlayServerProcess : IAsyncDisposable
{
    Uri Endpoint { get; }

    bool IsRunning { get; }
}

internal sealed class TurnInlayServerProcess : ITurnInlayServerProcess
{
    private readonly ITurnInlayManagedSidecarProcessHandle _process;
    private const int StartupHealthProbeTimeoutSeconds = 10;
    private const int MaxProcessOutputLineCharacters = 16 * 1024;
    private const int MaxRetainedOutputLineCount = 32;

    internal TurnInlayServerProcess(ITurnInlayManagedSidecarProcessHandle process, Uri endpoint)
    {
        _process = process;
        Endpoint = endpoint;
    }

    public Uri Endpoint { get; }

    internal TurnInlayNativeApiConnection? NativeConnection { get; private init; }

    public bool IsRunning
    {
        get
        {
            try
            {
                return !_process.HasExited;
            }
            catch
            {
                return false;
            }
        }
    }

    public static async Task<TurnInlayServerProcess> StartAsync(
        string workingDirectory,
        string hostname,
        int port,
        bool pureMode,
        CancellationToken cancellationToken)
    {
        var request = new TurnInlaySidecarLeaseRequest(workingDirectory, hostname, port, pureMode);
        var launch = await CreateLaunchAsync(request, cancellationToken).ConfigureAwait(false);
        return await StartAsync(launch, cancellationToken).ConfigureAwait(false);
    }

    internal static async Task<TurnInlaySidecarLaunch> CreateLaunchAsync(
        TurnInlaySidecarLeaseRequest request,
        CancellationToken cancellationToken,
        string? runtimeAssetRoot = null)
    {
        request = TurnInlaySidecarConnectionSecurity.NormalizeBuiltInRequest(request);
        if (request.AcquisitionKind == TurnInlayRuntimeAcquisitionKind.ManagedWsl)
        {
            return await CreateManagedWslLaunchAsync(request, cancellationToken, runtimeAssetRoot).ConfigureAwait(false);
        }

        var credentials = TurnInlaySidecarConnectionCredentials.Generate();

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var supportedSidecar = runtimeAssetRoot is null
                ? await TurnInlayRuntimeSidecarResolver.ResolveAsync(request.SidecarEnvironmentRoot, cancellationToken).ConfigureAwait(false)
                : await TurnInlayRuntimeSidecarResolver.ResolveFromRootAsync(runtimeAssetRoot, request.SidecarEnvironmentRoot, cancellationToken).ConfigureAwait(false);
            var supportedLaunch = CreateBinaryLaunch(
                supportedSidecar.ExecutablePath,
                supportedSidecar.Description,
                request.Hostname,
                request.Port,
                request.PureMode,
                credentials,
                request.SidecarEnvironmentRoot);
            TurnInlayNativeApiAttachment.ApplyEnvironment(supportedLaunch.StartInfo, request,
                supportedSidecar.SelectedIdentity.ExpectedForkSourceCommit, supportedSidecar.ExecutableSha256,
                supportedSidecar.Asset.RuntimeIdentifier);
            return new TurnInlaySidecarLaunch(
                supportedLaunch.StartInfo,
                supportedLaunch.Description,
                TurnInlaySidecarLeaseKeyFactory.Create(
                    request,
                    Path.GetFullPath(supportedSidecar.ExecutablePath),
                    supportedSidecar.Version,
                    supportedSidecar.IdentityKind,
                    supportedSidecar.SelectedIdentity.ExpectedForkSourceCommit),
                new TurnInlayRuntimeDiagnosticSidecarProvenance(
                    "dev-artifact",
                    supportedSidecar.Asset.RuntimeIdentifier,
                    supportedSidecar.SelectedIdentity.ExpectedForkSourceCommit,
                    supportedSidecar.StampSourceMatched,
                    supportedSidecar.ExecutableHashMatched,
                    supportedSidecar.Version,
                     CreateLaunchLabel()),
                credentials,
                LaunchTicketFactory: () => VerifiedSidecarLaunchTicket.Create(
                    supportedSidecar.Asset,
                    supportedSidecar.ExecutablePath,
                    supportedSidecar.Version,
                    supportedSidecar.ExecutableSha256));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "Failed to resolve the exact stamped TurnInlay dev sidecar. Release-version, source-launch, old-cache, official, and ambient PATH fallbacks are not supported.",
                ex);
        }
    }

    internal static async Task<TurnInlayServerProcess> StartAsync(
        TurnInlaySidecarLaunch launch,
        CancellationToken cancellationToken)
    {
        using var launchTicket = launch.LaunchTicketFactory?.Invoke();
        var process = await StartProcessAsync(
            launch.StartInfo,
            launch.Description,
            launch.Credentials,
            launchTicket,
            cancellationToken).ConfigureAwait(false);
        try
        {
            _ = TurnInlaySidecarConnectionSecurity.ValidateBuiltInEndpoint(
                process.Endpoint,
                launch.LeaseKey.Hostname,
                TurnInlayNativeApiAttachment.IsConnect(launch.StartInfo) ? 0 : launch.StartupPort ?? launch.LeaseKey.Port);
            await ProbeStartupHealthAsync(process.Endpoint, process.NativeConnection?.Credentials ?? launch.Credentials, cancellationToken).ConfigureAwait(false);
            return process;
        }
        catch
        {
            await process.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    internal static (ProcessStartInfo StartInfo, string Description) CreateBinaryLaunch(
        string executablePath,
        string description,
        string hostname,
        int port,
        bool pureMode,
        TurnInlaySidecarConnectionCredentials credentials,
        string? sidecarEnvironmentRoot = null)
    {
        var startInfo = CreateCommonStartInfo(executablePath, ResolveNeutralSidecarStartupDirectory());
        TurnInlaySidecarConnectionSecurity.ApplyLaunchEnvironment(startInfo, credentials);
        ApplySidecarStateEnvironment(startInfo, sidecarEnvironmentRoot);
        startInfo.ArgumentList.Add("serve");
        startInfo.ArgumentList.Add("--hostname");
        startInfo.ArgumentList.Add(hostname);
        startInfo.ArgumentList.Add("--port");
        startInfo.ArgumentList.Add(port.ToString());
        startInfo.ArgumentList.Add("--print-logs");
        if (pureMode)
        {
            // Native serve has no --pure flag. The process option disables only
            // config-discovered external plugins, not built-in tools or providers.
            startInfo.Environment["OPENCODE_PURE"] = "1";
        }

        return (startInfo, description);
    }

    internal static (ProcessStartInfo StartInfo, string Description) CreateManagedWslRunnerLaunch(
        string distro,
        string linuxExecutablePath,
        string description,
        string hostname,
        int port,
        bool pureMode,
        TurnInlaySidecarConnectionCredentials credentials,
        string? wslExecutablePath = null,
        TurnInlayManagedWslStateScope? managedWslStateScope = null,
        string? expectedExecutableSha256 = null,
        string? expectedStampSha256 = null,
        int expectedStampSchemaVersion = 1)
    {
        return TurnInlayManagedWslRunnerSupervisor.CreateLaunch(
            distro,
            linuxExecutablePath,
            description,
            hostname,
            port,
            pureMode,
            credentials,
            wslExecutablePath,
            managedWslStateScope,
            expectedExecutableSha256,
            expectedStampSha256,
            expectedStampSchemaVersion);
    }

    private static async Task<TurnInlaySidecarLaunch> CreateManagedWslLaunchAsync(
        TurnInlaySidecarLeaseRequest request,
        CancellationToken cancellationToken,
        string? runtimeAssetRoot)
    {
        var launchRequest = ResolveManagedWslPortIfNeeded(request);
        if (launchRequest.ManagedWslStateScope is null)
        {
            throw new InvalidOperationException(
                "Managed WSL sidecar provisioning requires a state label before resolving or installing the Linux sidecar; refusing to fall back to the distro user's default OpenCode config/state.");
        }

        var credentials = TurnInlaySidecarConnectionCredentials.Generate();
        var resolved = runtimeAssetRoot is null
            ? await TurnInlayRuntimeSidecarResolver.ResolveManagedWslAsync(
                request.TargetAuthority, launchRequest.ManagedWslStateScope, cancellationToken).ConfigureAwait(false)
            : await TurnInlayRuntimeSidecarResolver.ResolveManagedWslAsync(
                request.TargetAuthority, runtimeAssetRoot, TurnInlayManagedWslProcessCommandRunner.Shared,
                requireWindowsHost: true, launchRequest.ManagedWslStateScope, cancellationToken).ConfigureAwait(false);
        var launch = CreateManagedWslRunnerLaunch(
            resolved.Distro,
            resolved.LinuxExecutablePath,
            resolved.Description,
            launchRequest.Hostname,
            launchRequest.Port,
            launchRequest.PureMode,
            credentials,
            managedWslStateScope: launchRequest.ManagedWslStateScope,
            expectedExecutableSha256: resolved.ExecutableSha256,
            expectedStampSha256: resolved.StampSha256,
            expectedStampSchemaVersion: resolved.StampSchemaVersion);

        TurnInlayNativeApiAttachment.ApplyEnvironment(launch.StartInfo, request,
            resolved.SelectedIdentity.ExpectedForkSourceCommit, resolved.ExecutableSha256, resolved.Asset.RuntimeIdentifier);

        return new TurnInlaySidecarLaunch(
            launch.StartInfo,
            launch.Description,
            TurnInlaySidecarLeaseKeyFactory.Create(
                request,
                $"wsl:{resolved.Distro}:{resolved.LinuxExecutablePath}",
                resolved.Version,
                resolved.IdentityKind,
                resolved.SelectedIdentity.ExpectedForkSourceCommit),
            new TurnInlayRuntimeDiagnosticSidecarProvenance(
                "managed-wsl-explicit-linux-artifact",
                resolved.Asset.RuntimeIdentifier,
                resolved.SelectedIdentity.ExpectedForkSourceCommit,
                resolved.StampSourceMatched,
                resolved.ExecutableHashMatched,
                resolved.Version,
                CreateLaunchLabel()),
            credentials,
            launchRequest.Port);
    }

    internal static TurnInlaySidecarLeaseRequest ResolveManagedWslPortIfNeeded(TurnInlaySidecarLeaseRequest request)
    {
        if (request.AcquisitionKind != TurnInlayRuntimeAcquisitionKind.ManagedWsl || request.Port != 0)
        {
            return request;
        }

        return request with { Port = SelectFreeLoopbackPort() };
    }

    internal static int SelectFreeLoopbackPort()
    {
        for (var attempt = 0; attempt < 16; attempt++)
        {
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            if (listener.LocalEndpoint is IPEndPoint endpoint && endpoint.Port != 4096)
            {
                return endpoint.Port;
            }
        }

        throw new InvalidOperationException("Failed to reserve a non-default concrete loopback port for managed WSL sidecar startup.");
    }

    internal static string ResolveNeutralSidecarStartupDirectory()
    {
        foreach (var candidate in GetNeutralSidecarStartupDirectoryCandidates())
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                continue;
            }

            var fullPath = Path.GetFullPath(candidate);
            if (Directory.Exists(fullPath))
            {
                return fullPath;
            }
        }

        throw new DirectoryNotFoundException(
            "Could not resolve an existing neutral startup directory for the OpenCode sidecar process.");
    }

    private static IEnumerable<string?> GetNeutralSidecarStartupDirectoryCandidates()
    {
        yield return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        yield return AppContext.BaseDirectory;
        yield return Path.GetTempPath();
    }

    private static async Task<TurnInlayServerProcess> StartProcessAsync(
        ProcessStartInfo startInfo,
        string description,
        TurnInlaySidecarConnectionCredentials? credentials,
        VerifiedSidecarLaunchTicket? launchTicket,
        CancellationToken cancellationToken)
    {
        var managedWslRunnerLaunch = TurnInlayManagedWslRunnerSupervisor.IsRunnerLaunch(startInfo);
        var ready = new TaskCompletionSource<Uri>(TaskCreationOptions.RunContinuationsAsynchronously);
        var output = new StringBuilder();
        var observedOutputLines = 0;
        var connect = TurnInlayNativeApiAttachment.IsConnect(startInfo);
        TurnInlayNativeApiConnection? connection = null;

        void HandleOutput(string? line)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                return;
            }

            var lineNumber = Interlocked.Increment(ref observedOutputLines);
            if (lineNumber <= MaxRetainedOutputLineCount + 1)
            {
                lock (output)
                {
                    output.AppendLine(lineNumber <= MaxRetainedOutputLineCount
                        ? "[sidecar output content omitted]"
                        : "[additional sidecar output omitted]");
                }
            }

            if (line == TurnInlayNativeApiAttachment.BusyMarker)
            {
                ready.TrySetException(new TurnInlayNativeProfileBusyException());
                return;
            }
            if (connect)
            {
                if (ready.Task.IsCompleted) return;
                if (!line.StartsWith(TurnInlayNativeApiAttachment.Marker, StringComparison.Ordinal)) return;
                try
                {
                    connection = TurnInlayNativeApiAttachment.ReadConnection(line, startInfo);
                    ready.TrySetResult(connection.Endpoint);
                }
                catch (Exception error)
                {
                    ready.TrySetException(error);
                }
                return;
            }
            if (TryReadEndpointFromStartupLine(line, managedWslRunnerLaunch, out var endpoint, startInfo.ArgumentList.Contains("--stdio")))
            {
                ready.TrySetResult(endpoint);
            }
        }

        ITurnInlayManagedSidecarProcessHandle process;
        try
        {
            process = TurnInlayManagedSidecarProcessLauncher.Start(startInfo, description, launchTicket);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Failed to start the OpenCode server process using {description}.", ex);
        }

        var standardOutputTask = DrainOutputAsync(process.StandardOutput, HandleOutput, ready);
        var standardErrorTask = DrainOutputAsync(process.StandardError, HandleOutput, ready);
        _ = CompleteStartupOnProcessExitAsync(process, description, output, ready, standardOutputTask, standardErrorTask);

        using var registration = cancellationToken.Register(() =>
        {
            ready.TrySetCanceled(cancellationToken);
        });

        Uri endpoint;
        try
        {
            endpoint = await ready.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException ex)
        {
            var diagnosticOutput = GetDiagnosticOutput(output);
            try
            {
                await process.DisposeAsync().ConfigureAwait(false);
            }
            catch
            {
            }

            throw new InvalidOperationException(
                $"Timed out waiting for the OpenCode server readiness marker using {description}. Redacted startup output:{Environment.NewLine}{diagnosticOutput}",
                ex);
        }
        catch
        {
            try
            {
                await process.DisposeAsync().ConfigureAwait(false);
            }
            catch
            {
            }

            throw;
        }

        return new TurnInlayServerProcess(process, endpoint) { NativeConnection = connection };
    }

    internal static bool TryReadEndpointFromStartupLine(string? line, bool managedWslRunnerLaunch, out Uri endpoint, bool nativeStdio = false)
    {
        endpoint = null!;
        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        if (managedWslRunnerLaunch)
        {
            return TurnInlayManagedWslRunnerSupervisor.TryParseReadiness(line, out endpoint);
        }

        if (nativeStdio)
        {
            try
            {
                using var document = JsonDocument.Parse(line);
                return document.RootElement.ValueKind == JsonValueKind.Object
                    && document.RootElement.TryGetProperty("url", out var url)
                    && url.ValueKind == JsonValueKind.String
                    && Uri.TryCreate(url.GetString(), UriKind.Absolute, out endpoint!);
            }
            catch (JsonException)
            {
                return false;
            }
        }

        const string marker = "server listening on ";
        var index = line.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (index < 0)
        {
            return false;
        }

        var uriText = line[(index + marker.Length)..].Trim();
        if (!Uri.TryCreate(uriText, UriKind.Absolute, out var parsed))
        {
            return false;
        }

        endpoint = parsed;
        return true;
    }

    private static async Task DrainOutputAsync(
        StreamReader reader,
        Action<string?> handleOutput,
        TaskCompletionSource<Uri> ready)
    {
        try
        {
            var buffer = new char[4096];
            var line = new StringBuilder(Math.Min(MaxProcessOutputLineCharacters, buffer.Length));
            var truncated = false;
            while (true)
            {
                var read = await reader.ReadAsync(buffer).ConfigureAwait(false);
                if (read == 0)
                {
                    if (line.Length > 0 || truncated)
                    {
                        handleOutput(truncated ? line + " [truncated]" : line.ToString());
                    }

                    break;
                }

                for (var index = 0; index < read; index++)
                {
                    var character = buffer[index];
                    if (character == '\n')
                    {
                        handleOutput(truncated ? line + " [truncated]" : line.ToString().TrimEnd('\r'));
                        line.Clear();
                        truncated = false;
                        continue;
                    }

                    if (line.Length < MaxProcessOutputLineCharacters)
                    {
                        line.Append(character);
                    }
                    else
                    {
                        truncated = true;
                    }
                }
            }
        }
        catch (ObjectDisposedException)
        {
        }
        catch (IOException) when (ready.Task.IsCompleted)
        {
        }
        catch (Exception ex)
        {
            ready.TrySetException(new InvalidOperationException("Failed to read OpenCode server startup output.", ex));
        }
    }

    private static async Task CompleteStartupOnProcessExitAsync(
        ITurnInlayManagedSidecarProcessHandle process,
        string description,
        StringBuilder output,
        TaskCompletionSource<Uri> ready,
        Task standardOutputTask,
        Task standardErrorTask)
    {
        try
        {
            await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch
        {
            return;
        }

        if (ready.Task.IsCompleted)
        {
            return;
        }

        try
        {
            await Task.WhenAll(standardOutputTask, standardErrorTask).WaitAsync(TimeSpan.FromMilliseconds(250)).ConfigureAwait(false);
        }
        catch
        {
        }

        lock (output)
        {
            ready.TrySetException(new InvalidOperationException(
                $"OpenCode server exited before startup completed using {description}. Exit code: {process.ExitCode?.ToString() ?? "unknown"}. Redacted startup output:{Environment.NewLine}{GetDiagnosticOutput(output)}"));
        }
    }

    private static async Task ProbeStartupHealthAsync(
        Uri endpoint,
        TurnInlaySidecarConnectionCredentials? credentials,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(StartupHealthProbeTimeoutSeconds));
        using var client = TurnInlaySidecarConnectionSecurity.CreateNoRedirectHttpClient(endpoint);
        TurnInlaySidecarConnectionSecurity.ApplyAuthorization(client, credentials);

        HttpResponseMessage response;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/info");
            response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            try
            {
                TurnInlaySidecarConnectionSecurity.EnsureExactResponseUri(new Uri(endpoint, "/api/info"), response);
            }
            catch
            {
                response.Dispose();
                throw;
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new InvalidOperationException("Timed out probing authenticated OpenCode sidecar startup health.");
        }

        using (response)
        {
            if (response.IsSuccessStatusCode)
            {
                return;
            }

            var rawBody = await ReadStartupHealthErrorAsync(response.Content, timeout.Token).ConfigureAwait(false);
            var body = TurnInlaySidecarConnectionSecurity.RedactSensitiveText(rawBody, credentials) ?? rawBody ?? string.Empty;
            throw new InvalidOperationException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Authenticated OpenCode sidecar startup health probe failed with status {0}: {1}",
                    (int)response.StatusCode,
                    body));
        }
    }

    private static async Task<string> ReadStartupHealthErrorAsync(HttpContent content, CancellationToken cancellationToken)
    {
        const int limit = 64 * 1024;
        if (content.Headers.ContentLength is > limit)
        {
            return "Response body exceeded the safe error-detail limit.";
        }

        await using var stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream(limit);
        var chunk = new byte[8 * 1024];
        while (true)
        {
            var read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            if (buffer.Length + read > limit)
            {
                return "Response body exceeded the safe error-detail limit.";
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }

        try
        {
            return new UTF8Encoding(false, true).GetString(buffer.GetBuffer(), 0, checked((int)buffer.Length));
        }
        catch (DecoderFallbackException)
        {
            return "Response body contained invalid UTF-8.";
        }
    }

    private static string GetDiagnosticOutput(StringBuilder output)
    {
        lock (output)
        {
            return output.Length == 0 ? "(no output captured)" : output.ToString();
        }
    }

    internal static void ApplySidecarStateEnvironment(ProcessStartInfo startInfo, string? sidecarEnvironmentRoot)
    {
        if (string.IsNullOrWhiteSpace(sidecarEnvironmentRoot))
        {
            return;
        }

        var root = Path.GetFullPath(sidecarEnvironmentRoot);
        Directory.CreateDirectory(root);
        TurnInlayNativeApiAttachment.ProtectRegistrationDirectory(root);

        startInfo.Environment[TurnInlaySidecarConnectionSecurity.SidecarEnvironmentRootEnvironmentVariable] = root;
    }

    private static string CreateLaunchLabel()
    {
        return "launch-" + Guid.NewGuid().ToString("N")[..16];
    }

    private static ProcessStartInfo CreateCommonStartInfo(string fileName, string workingDirectory)
    {
        return new ProcessStartInfo
        {
            FileName = fileName,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
    }

    public async ValueTask DisposeAsync()
    {
        await _process.DisposeAsync().ConfigureAwait(false);
    }
}
