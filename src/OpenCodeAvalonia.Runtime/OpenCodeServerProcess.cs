using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

internal interface IOpenCodeServerProcess : IAsyncDisposable
{
    Uri Endpoint { get; }

    bool IsRunning { get; }
}

internal sealed class OpenCodeServerProcess : IOpenCodeServerProcess
{
    private readonly IOpenCodeManagedSidecarProcessHandle _process;
    private const int StartupHealthProbeTimeoutSeconds = 10;

    internal OpenCodeServerProcess(IOpenCodeManagedSidecarProcessHandle process, Uri endpoint)
    {
        _process = process;
        Endpoint = endpoint;
    }

    public Uri Endpoint { get; }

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

    public static async Task<OpenCodeServerProcess> StartAsync(
        string workingDirectory,
        string hostname,
        int port,
        bool pureMode,
        CancellationToken cancellationToken)
    {
        var request = new OpenCodeSidecarLeaseRequest(workingDirectory, hostname, port, pureMode);
        var launch = await CreateLaunchAsync(request, cancellationToken).ConfigureAwait(false);
        return await StartAsync(launch, cancellationToken).ConfigureAwait(false);
    }

    internal static async Task<OpenCodeSidecarLaunch> CreateLaunchAsync(
        OpenCodeSidecarLeaseRequest request,
        CancellationToken cancellationToken)
    {
        request = OpenCodeSidecarConnectionSecurity.NormalizeBuiltInRequest(request);
        if (request.AcquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl)
        {
            return await CreateManagedWslLaunchAsync(request, cancellationToken).ConfigureAwait(false);
        }

        var devSourceLaunchEnabled = IsDevSourceLaunchEnabled();
        Exception? supportedLaunchFailure = null;
        var credentials = OpenCodeSidecarConnectionCredentials.Generate();

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var supportedSidecar = await OpenCodeRuntimeSidecarResolver.ResolveAsync(request.SidecarEnvironmentRoot, cancellationToken).ConfigureAwait(false);
            var supportedLaunch = CreateBinaryLaunch(
                supportedSidecar.ExecutablePath,
                supportedSidecar.Description,
                request.Hostname,
                request.Port,
                request.PureMode,
                credentials,
                request.StreamDiagnosticsEnabled,
                request.SidecarEnvironmentRoot);
            return new OpenCodeSidecarLaunch(
                supportedLaunch.StartInfo,
                supportedLaunch.Description,
                OpenCodeSidecarLeaseKeyFactory.Create(
                    request,
                    Path.GetFullPath(supportedSidecar.ExecutablePath),
                    supportedSidecar.Version,
                    supportedSidecar.IdentityKind,
                    supportedSidecar.SelectedIdentity.ExpectedForkSourceCommit),
                new OpenCodeRuntimeDiagnosticSidecarProvenance(
                    supportedSidecar.IdentityKind == OpenCodeRuntimeSidecarIdentityKind.Release ? "release-artifact" : "dev-artifact",
                    supportedSidecar.Asset.RuntimeIdentifier,
                    supportedSidecar.SelectedIdentity.ExpectedForkSourceCommit,
                    supportedSidecar.StampSourceMatched,
                    supportedSidecar.ExecutableHashMatched,
                    request.StreamDiagnosticsSchemaMarker,
                    request.StreamDiagnosticsEnabled,
                    !devSourceLaunchEnabled,
                    supportedSidecar.Version,
                    CreateLaunchLabel()),
                credentials);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (devSourceLaunchEnabled)
        {
            supportedLaunchFailure = ex;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "Failed to resolve a supported custom OpenCodeAvalonia sidecar. Official anomalyco/opencode sidecars, old runtime caches, and ambient PATH executables are not supported fallbacks. Run the DebugHost build to produce the repo-recorded custom sidecar, or set OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT to a validated custom fork artifact.",
                ex);
        }

        var upstreamLaunch = TryCreateUpstreamLaunch(request.NormalizedWorkspacePath, request.Hostname, request.Port, request.PureMode, credentials, request.StreamDiagnosticsEnabled, request.SidecarEnvironmentRoot);
        if (upstreamLaunch is not null)
        {
            return new OpenCodeSidecarLaunch(
                upstreamLaunch.Value.StartInfo,
                upstreamLaunch.Value.Description,
                OpenCodeSidecarLeaseKeyFactory.Create(
                    request,
                    Path.GetFullPath(upstreamLaunch.Value.StartInfo.FileName) + "|" + upstreamLaunch.Value.StartInfo.WorkingDirectory,
                    OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
                    OpenCodeRuntimeSidecarIdentityKind.Dev,
                    OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit),
                new OpenCodeRuntimeDiagnosticSidecarProvenance(
                    "source-launch",
                    OpenCodeRuntimeSidecarResolver.CurrentRuntimeIdentifierLabel,
                    OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit,
                    StampSourceMatched: false,
                    ExecutableHashMatched: false,
                    request.StreamDiagnosticsSchemaMarker,
                    request.StreamDiagnosticsEnabled,
                    SourceLaunchDisabled: false,
                    OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
                    CreateLaunchLabel()),
                credentials);
        }

        var sourceLaunchFailure = new InvalidOperationException(
            "The explicit development source-launch fallback was enabled, but no repo-local custom fork checkout could be resolved. The runtime never falls back to official sidecars or ambient PATH opencode executables because that bypasses the custom sidecar artifact boundary.");
        throw new AggregateException(
            "Both the custom sidecar path and the explicit custom fork source-launch fallback failed to start.",
            supportedLaunchFailure!,
            sourceLaunchFailure);
    }

    internal static async Task<OpenCodeServerProcess> StartAsync(
        OpenCodeSidecarLaunch launch,
        CancellationToken cancellationToken)
    {
        var process = await StartProcessAsync(launch.StartInfo, launch.Description, launch.Credentials, cancellationToken).ConfigureAwait(false);
        try
        {
            _ = OpenCodeSidecarConnectionSecurity.ValidateBuiltInEndpoint(
                process.Endpoint,
                launch.LeaseKey.Hostname,
                launch.StartupPort ?? launch.LeaseKey.Port);
            await ProbeStartupHealthAsync(process.Endpoint, launch.Credentials, cancellationToken).ConfigureAwait(false);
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
        OpenCodeSidecarConnectionCredentials credentials,
        bool streamDiagnosticsEnabled,
        string? sidecarEnvironmentRoot = null)
    {
        var startInfo = CreateCommonStartInfo(executablePath, ResolveNeutralSidecarStartupDirectory());
        OpenCodeSidecarConnectionSecurity.ApplyLaunchEnvironment(startInfo, credentials);
        ApplyStreamDiagnosticsEnvironment(startInfo, streamDiagnosticsEnabled);
        ApplySidecarStateEnvironment(startInfo, sidecarEnvironmentRoot);
        startInfo.ArgumentList.Add("serve");
        startInfo.ArgumentList.Add("--hostname");
        startInfo.ArgumentList.Add(hostname);
        startInfo.ArgumentList.Add("--port");
        startInfo.ArgumentList.Add(port.ToString());
        startInfo.ArgumentList.Add("--print-logs");
        if (pureMode)
        {
            startInfo.ArgumentList.Add("--pure");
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
        OpenCodeSidecarConnectionCredentials credentials,
        bool streamDiagnosticsEnabled,
        string? wslExecutablePath = null,
        OpenCodeManagedWslStateScope? managedWslStateScope = null)
    {
        return OpenCodeManagedWslRunnerSupervisor.CreateLaunch(
            distro,
            linuxExecutablePath,
            description,
            hostname,
            port,
            pureMode,
            credentials,
            streamDiagnosticsEnabled,
            wslExecutablePath,
            managedWslStateScope);
    }

    private static async Task<OpenCodeSidecarLaunch> CreateManagedWslLaunchAsync(
        OpenCodeSidecarLeaseRequest request,
        CancellationToken cancellationToken)
    {
        var launchRequest = ResolveManagedWslPortIfNeeded(request);
        if (launchRequest.ManagedWslStateScope is null)
        {
            throw new InvalidOperationException(
                "Managed WSL sidecar provisioning requires a state label before resolving or installing the Linux sidecar; refusing to fall back to the distro user's default OpenCode config/state.");
        }

        var credentials = OpenCodeSidecarConnectionCredentials.Generate();
        var resolved = await OpenCodeRuntimeSidecarResolver.ResolveManagedWslAsync(
            request.TargetAuthority,
            launchRequest.ManagedWslStateScope,
            cancellationToken).ConfigureAwait(false);
        var launch = CreateManagedWslRunnerLaunch(
            resolved.Distro,
            resolved.LinuxExecutablePath,
            resolved.Description,
            launchRequest.Hostname,
            launchRequest.Port,
            launchRequest.PureMode,
            credentials,
            launchRequest.StreamDiagnosticsEnabled,
            managedWslStateScope: launchRequest.ManagedWslStateScope);

        return new OpenCodeSidecarLaunch(
            launch.StartInfo,
            launch.Description,
            OpenCodeSidecarLeaseKeyFactory.Create(
                request,
                $"wsl:{resolved.Distro}:{resolved.LinuxExecutablePath}",
                resolved.Version,
                resolved.IdentityKind,
                resolved.SelectedIdentity.ExpectedForkSourceCommit),
            new OpenCodeRuntimeDiagnosticSidecarProvenance(
                "managed-wsl-explicit-linux-artifact",
                resolved.Asset.RuntimeIdentifier,
                resolved.SelectedIdentity.ExpectedForkSourceCommit,
                resolved.StampSourceMatched,
                resolved.ExecutableHashMatched,
                request.StreamDiagnosticsSchemaMarker,
                request.StreamDiagnosticsEnabled,
                SourceLaunchDisabled: true,
                resolved.Version,
                CreateLaunchLabel()),
            credentials,
            launchRequest.Port);
    }

    internal static OpenCodeSidecarLeaseRequest ResolveManagedWslPortIfNeeded(OpenCodeSidecarLeaseRequest request)
    {
        if (request.AcquisitionKind != OpenCodeRuntimeAcquisitionKind.ManagedWsl || request.Port != 0)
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

    private static async Task<OpenCodeServerProcess> StartProcessAsync(
        ProcessStartInfo startInfo,
        string description,
        OpenCodeSidecarConnectionCredentials? credentials,
        CancellationToken cancellationToken)
    {
        var managedWslRunnerLaunch = OpenCodeManagedWslRunnerSupervisor.IsRunnerLaunch(startInfo);
        var ready = new TaskCompletionSource<Uri>(TaskCreationOptions.RunContinuationsAsynchronously);
        var output = new StringBuilder();

        void HandleOutput(string? line)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                return;
            }

            var redactedLine = OpenCodeSidecarConnectionSecurity.RedactSensitiveText(line, credentials) ?? line;
            lock (output)
            {
                output.AppendLine(redactedLine);
            }

            if (TryReadEndpointFromStartupLine(line, managedWslRunnerLaunch, out var endpoint))
            {
                ready.TrySetResult(endpoint);
            }
        }

        IOpenCodeManagedSidecarProcessHandle process;
        try
        {
            process = OpenCodeManagedSidecarProcessLauncher.Start(startInfo, description);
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

        return new OpenCodeServerProcess(process, endpoint);
    }

    internal static bool TryReadEndpointFromStartupLine(string? line, bool managedWslRunnerLaunch, out Uri endpoint)
    {
        endpoint = null!;
        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        if (managedWslRunnerLaunch)
        {
            return OpenCodeManagedWslRunnerSupervisor.TryParseReadiness(line, out endpoint);
        }

        const string marker = "opencode server listening on ";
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
            while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
            {
                handleOutput(line);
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
        IOpenCodeManagedSidecarProcessHandle process,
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
        OpenCodeSidecarConnectionCredentials? credentials,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(StartupHealthProbeTimeoutSeconds));
        using var client = new HttpClient
        {
            BaseAddress = endpoint,
            Timeout = Timeout.InfiniteTimeSpan,
        };
        OpenCodeSidecarConnectionSecurity.ApplyAuthorization(client, credentials);

        HttpResponseMessage response;
        try
        {
            response = await client.GetAsync("/global/health", timeout.Token).ConfigureAwait(false);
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

            var rawBody = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
            var body = OpenCodeSidecarConnectionSecurity.RedactSensitiveText(rawBody, credentials) ?? rawBody ?? string.Empty;
            throw new InvalidOperationException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Authenticated OpenCode sidecar startup health probe failed with status {0}: {1}",
                    (int)response.StatusCode,
                    body));
        }
    }

    private static string GetDiagnosticOutput(StringBuilder output)
    {
        lock (output)
        {
            return output.Length == 0 ? "(no output captured)" : output.ToString();
        }
    }

    private static (ProcessStartInfo StartInfo, string Description)? TryCreateUpstreamLaunch(
        string workingDirectory,
        string hostname,
        int port,
        bool pureMode,
        OpenCodeSidecarConnectionCredentials credentials,
        bool streamDiagnosticsEnabled,
        string? sidecarEnvironmentRoot)
    {
        var upstreamRoot = ResolveUpstreamRoot(workingDirectory);
        if (upstreamRoot is null)
        {
            return null;
        }

        var bunPath = ResolveBunPath();
        if (bunPath is null)
        {
            throw new InvalidOperationException(
                $"Found repo-local upstream checkout at '{upstreamRoot}', but Bun could not be found. Checked PATH and the default ~/.bun/bin location.");
        }

        if (!Directory.Exists(Path.Combine(upstreamRoot, "node_modules")))
        {
            throw new InvalidOperationException(
                $"Found repo-local upstream checkout at '{upstreamRoot}', but dependencies are not installed. Run Bun install in that checkout first.");
        }

        var startInfo = CreateCommonStartInfo(bunPath, upstreamRoot);
        OpenCodeSidecarConnectionSecurity.ApplyLaunchEnvironment(startInfo, credentials);
        ApplyStreamDiagnosticsEnvironment(startInfo, streamDiagnosticsEnabled);
        ApplySidecarStateEnvironment(startInfo, sidecarEnvironmentRoot);
        startInfo.ArgumentList.Add("run");
        startInfo.ArgumentList.Add("--cwd");
        startInfo.ArgumentList.Add("packages/opencode");
        startInfo.ArgumentList.Add("--conditions=browser");
        startInfo.ArgumentList.Add("src/index.ts");
        startInfo.ArgumentList.Add("serve");
        startInfo.ArgumentList.Add("--hostname");
        startInfo.ArgumentList.Add(hostname);
        startInfo.ArgumentList.Add("--port");
        startInfo.ArgumentList.Add(port.ToString());
        startInfo.ArgumentList.Add("--print-logs");
        if (pureMode)
        {
            startInfo.ArgumentList.Add("--pure");
        }

        EnsurePathContains(startInfo, Path.GetDirectoryName(bunPath)!);
        return (startInfo, $"repo-local custom OpenCode fork checkout '{upstreamRoot}' via bun source run");
    }

    private static bool IsDevSourceLaunchEnabled()
    {
        var value = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        return string.Equals(value, "1", StringComparison.Ordinal)
               || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
               || string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase);
    }

    private static void ApplyStreamDiagnosticsEnvironment(ProcessStartInfo startInfo, bool enabled)
    {
        if (enabled)
        {
            startInfo.Environment[OpenCodeRuntimeStreamDiagnostics.EnvironmentVariableName] = "1";
        }
        else
        {
            startInfo.Environment.Remove(OpenCodeRuntimeStreamDiagnostics.EnvironmentVariableName);
        }
    }

    internal static void ApplySidecarStateEnvironment(ProcessStartInfo startInfo, string? sidecarEnvironmentRoot)
    {
        if (string.IsNullOrWhiteSpace(sidecarEnvironmentRoot))
        {
            return;
        }

        var root = Path.GetFullPath(sidecarEnvironmentRoot);
        var configRoot = Path.Combine(root, "config");
        var dataRoot = Path.Combine(root, "data");
        var cacheRoot = Path.Combine(root, "cache");
        var stateRoot = Path.Combine(root, "state");
        Directory.CreateDirectory(configRoot);
        Directory.CreateDirectory(dataRoot);
        Directory.CreateDirectory(cacheRoot);
        Directory.CreateDirectory(stateRoot);

        startInfo.Environment["XDG_CONFIG_HOME"] = configRoot;
        startInfo.Environment["XDG_DATA_HOME"] = dataRoot;
        startInfo.Environment["XDG_CACHE_HOME"] = cacheRoot;
        startInfo.Environment["XDG_STATE_HOME"] = stateRoot;
        startInfo.Environment["OPENCODE_CONFIG_DIR"] = configRoot;
        startInfo.Environment["OPENCODE_DB"] = Path.Combine(dataRoot, "opencode.db");
        startInfo.Environment["OPENCODE_PLUGIN_META_FILE"] = Path.Combine(stateRoot, "plugin-meta.json");
        startInfo.Environment["OPENCODE_AVALONIA_ENVIRONMENT_ROOT"] = root;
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

    private static void EnsurePathContains(ProcessStartInfo startInfo, string pathEntry)
    {
        var current = startInfo.Environment.TryGetValue("PATH", out var existing)
            ? existing ?? string.Empty
            : Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        var segments = current.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (segments.Any(segment => string.Equals(segment, pathEntry, StringComparison.OrdinalIgnoreCase)))
        {
            startInfo.Environment["PATH"] = current;
            return;
        }

        startInfo.Environment["PATH"] = string.IsNullOrWhiteSpace(current)
            ? pathEntry
            : pathEntry + Path.PathSeparator + current;
    }

    private static string? ResolveUpstreamRoot(string workingDirectory)
    {
        var overridePath = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT");
        if (IsValidUpstreamRoot(overridePath))
        {
            return Path.GetFullPath(overridePath!);
        }

        foreach (var candidate in new[]
                 {
                     workingDirectory,
                     AppContext.BaseDirectory,
                     Environment.CurrentDirectory,
                 })
        {
            var resolved = SearchForUpstreamRoot(candidate);
            if (resolved is not null)
            {
                return resolved;
            }
        }

        return null;
    }

    private static string? SearchForUpstreamRoot(string? startPath)
    {
        if (string.IsNullOrWhiteSpace(startPath))
        {
            return null;
        }

        var directory = Directory.Exists(startPath)
            ? new DirectoryInfo(startPath)
            : new FileInfo(startPath).Directory;

        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "upstream", "opencode");
            if (IsValidUpstreamRoot(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        return null;
    }

    private static bool IsValidUpstreamRoot(string? candidate)
    {
        if (string.IsNullOrWhiteSpace(candidate)
            || !File.Exists(Path.Combine(candidate, "package.json"))
            || !File.Exists(Path.Combine(candidate, "bun.lock")))
        {
            return false;
        }

        // Dev-source launch is an explicit custom-fork development lane, not a way
        // to run an official OpenCode checkout when the custom sidecar is missing.
        return HasOpencodePackageVersion(candidate, "1.15.10")
               && FileContains(
                   Path.Combine(candidate, "packages", "opencode", "src", "session", "compaction.ts"),
                   "compaction_replay",
                   "compaction_continue")
               && FileContains(
                   Path.Combine(candidate, "packages", "opencode", "src", "session", "staged-context.ts"),
                   "staged_context",
                   "provider-only")
               && FileContains(
                   Path.Combine(candidate, "packages", "opencode", "src", "server", "routes", "instance", "httpapi", "groups", "session.ts"),
                   "SessionPaths.turns",
                   "contextStage",
                   "compactedRange")
               && FileContains(
                   Path.Combine(candidate, "packages", "opencode", "src", "server", "routes", "instance", "httpapi", "groups", "diagnostics.ts"),
                   "/debug/stream-diagnostics")
               && FileContains(
                   Path.Combine(candidate, "packages", "opencode", "src", "server", "routes", "instance", "httpapi", "middleware", "workspace-routing.ts"),
                   "OPENCODE_AVALONIA_DISABLE_WORKSPACE_ROUTING",
                   "x-opencode-directory")
               && FileContains(
                   Path.Combine(candidate, "packages", "core", "src", "flag", "flag.ts"),
                   "OPENCODE_AVALONIA_DISABLE_WORKSPACE_ROUTING",
                   "OPENCODE_AVALONIA_STREAM_DIAGNOSTICS");
    }

    private static bool HasOpencodePackageVersion(string upstreamRoot, string expectedVersion)
    {
        var packageJsonPath = Path.Combine(upstreamRoot, "packages", "opencode", "package.json");
        if (!File.Exists(packageJsonPath))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(packageJsonPath));
            return document.RootElement.TryGetProperty("version", out var version)
                   && version.ValueKind == JsonValueKind.String
                   && string.Equals(version.GetString(), expectedVersion, StringComparison.Ordinal);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool FileContains(string path, params string[] markers)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        var text = File.ReadAllText(path);
        return markers.All(marker => text.Contains(marker, StringComparison.Ordinal));
    }

    private static string? ResolveBunPath()
    {
        var overridePath = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_BUN_PATH");
        if (IsExecutableFile(overridePath))
        {
            return Path.GetFullPath(overridePath!);
        }

        var executableName = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "bun.exe" : "bun";
        var pathValue = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var segment in pathValue.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var candidate = Path.Combine(segment, executableName);
            if (IsExecutableFile(candidate))
            {
                return candidate;
            }
        }

        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var defaultCandidate = Path.Combine(userProfile, ".bun", "bin", executableName);
        return IsExecutableFile(defaultCandidate) ? defaultCandidate : null;
    }

    private static bool IsExecutableFile(string? path)
    {
        return !string.IsNullOrWhiteSpace(path) && File.Exists(path);
    }

    public async ValueTask DisposeAsync()
    {
        await _process.DisposeAsync().ConfigureAwait(false);
    }
}
