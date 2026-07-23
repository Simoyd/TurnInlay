using System.ComponentModel;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OpenCodeAvalonia.Controls;
using OpenCodeAvalonia.Runtime;
using OpenCodeAvalonia.SampleHostCommon;

namespace OpenCodeAvalonia.DebugHost;

internal sealed class DebugHostDiagnosticsServer : IAsyncDisposable
{
    private const string BindHost = "127.0.0.1";
    private const int FallbackPortAttemptCount = 5;
    private const string LocatorSchema = "opencode-avalonia.debug-host-diagnostics.locator.v1";
    private const int LocatorVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };
    private readonly DebugHostDiagnosticsSettings _settings;
    private readonly Func<DebugHostDiagnosticsRequest, CancellationToken, Task<DebugHostDiagnosticSnapshot>> _captureAsync;
    private readonly Func<string, int, CancellationToken, Task<OpenCodeTaskTruthDiagnosticSnapshot>> _captureTaskTruthAsync;
    private readonly Action<string> _log;
    private readonly string _locatorPath;
    private readonly CancellationTokenSource _disposeCts = new();
    private HttpListener? _listener;
    private Task? _listenerTask;

    public DebugHostDiagnosticsServer(
        DebugHostDiagnosticsSettings settings,
        Func<DebugHostDiagnosticsRequest, CancellationToken, Task<DebugHostDiagnosticSnapshot>> captureAsync,
        Action<string> log,
        Func<string, int, CancellationToken, Task<OpenCodeTaskTruthDiagnosticSnapshot>>? captureTaskTruthAsync = null,
        string? locatorPath = null)
    {
        _settings = settings;
        _captureAsync = captureAsync;
        _captureTaskTruthAsync = captureTaskTruthAsync ?? ((_, _, _) => Task.FromResult(CreateUnavailableTaskTruthSnapshot()));
        _log = log;
        _locatorPath = string.IsNullOrWhiteSpace(locatorPath) ? GetLocatorPath() : locatorPath;
        Token = string.IsNullOrWhiteSpace(settings.Token) ? GenerateToken() : settings.Token.Trim();
    }

    public Uri? Endpoint { get; private set; }

    public string Token { get; }

    public bool IsRunning => _listener is not null;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (!_settings.HttpEnabled || _listener is not null)
        {
            return;
        }

        var configuredPort = _settings.Port;
        var failures = new List<DebugHostDiagnosticsStartupFailure>();
        foreach (var port in SelectStartupPorts(configuredPort))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var prefix = FormatEndpoint(port);
            var listener = new HttpListener();

            try
            {
                listener.Prefixes.Add(prefix);
                listener.Start();
            }
            catch (Exception ex)
            {
                listener.Close();
                var failure = new DebugHostDiagnosticsStartupFailure(prefix, configuredPort, port, ex);
                failures.Add(failure);
                _log($"diagnostics HTTP start attempt failed: {FormatStartupFailure(failure.Endpoint, BindHost, failure.ConfiguredPort, failure.SelectedPort, failure.Exception)}");
                continue;
            }

            _listener = listener;
            Endpoint = new Uri(prefix);
            _listenerTask = Task.Run(() => ListenAsync(listener, _disposeCts.Token), CancellationToken.None);
            var fallbackUsed = configuredPort > 0 && port != configuredPort;
            if (fallbackUsed)
            {
                _log($"diagnostics HTTP port fallback used: configuredPort={configuredPort.ToString(CultureInfo.InvariantCulture)}; selectedPort={port.ToString(CultureInfo.InvariantCulture)}; endpoint={Endpoint}");
            }

            WriteLocatorFile(configuredPort, port, fallbackUsed, DateTimeOffset.UtcNow);
            _log($"debug-only read-only diagnostics HTTP enabled on loopback at {Endpoint}; bearer token: {Token}");
            _log($"diagnostics example: Invoke-WebRequest -Headers @{{Authorization='Bearer {Token}'}} '{Endpoint}debug/diagnostic-snapshot?includeText=true&includeToolInputs=false&includePaths=false&includeRawPayload=false&historyLimit=300'");
            _log($"task-truth diagnostics example (no text/raw IDs): Invoke-WebRequest -Headers @{{Authorization='Bearer {Token}'}} '{Endpoint}debug/task-truth/latest'");
            await Task.CompletedTask;
            return;
        }

        var message = FormatAggregateStartupFailure(configuredPort, failures);
        _log($"diagnostics HTTP startup failed after fallback attempts: {message}");
        throw new InvalidOperationException(message, new AggregateException(failures.Select(failure => failure.Exception)));
    }

    internal static string GetLocatorPath()
    {
        return Path.Combine(Path.GetTempPath(), OpenCodeSampleHostFilesystemNames.AppDataDirectoryName, "debug-host-diagnostics.json");
    }

    internal static string FormatStartupFailure(string prefix, string bindHost, int configuredPort, int selectedPort, Exception exception)
    {
        var details = new List<string>
        {
            $"attemptedEndpoint={prefix}",
            $"prefix={prefix}",
            $"bindHost={bindHost}",
            $"configuredPort={configuredPort.ToString(CultureInfo.InvariantCulture)}",
            $"selectedPort={selectedPort.ToString(CultureInfo.InvariantCulture)}",
            $"exception={exception.GetType().Name}",
            $"message={exception.Message}",
            $"hresult={FormatHResult(exception.HResult)}",
        };

        if (exception is HttpListenerException httpListenerException)
        {
            details.Add($"httpListenerErrorCode={httpListenerException.ErrorCode.ToString(CultureInfo.InvariantCulture)}");
            details.Add($"httpListenerNativeErrorCode={httpListenerException.NativeErrorCode.ToString(CultureInfo.InvariantCulture)}");
        }
        else if (exception is Win32Exception win32Exception)
        {
            details.Add($"win32ErrorCode={win32Exception.ErrorCode.ToString(CultureInfo.InvariantCulture)}");
            details.Add($"nativeErrorCode={win32Exception.NativeErrorCode.ToString(CultureInfo.InvariantCulture)}");
        }

        if (exception.InnerException is { } innerException)
        {
            details.Add($"innerException={innerException.GetType().Name}");
            details.Add($"innerMessage={innerException.Message}");
            details.Add($"innerHResult={FormatHResult(innerException.HResult)}");
        }

        return string.Join("; ", details);
    }

    internal static string FormatAggregateStartupFailure(int configuredPort, IReadOnlyList<DebugHostDiagnosticsStartupFailure> failures)
    {
        var details = new List<string>
        {
            $"initialConfiguredPort={configuredPort.ToString(CultureInfo.InvariantCulture)}",
            $"attemptCount={failures.Count.ToString(CultureInfo.InvariantCulture)}",
        };

        for (var index = 0; index < failures.Count; index++)
        {
            var failure = failures[index];
            details.Add($"attempt[{index.ToString(CultureInfo.InvariantCulture)}]={FormatStartupFailure(failure.Endpoint, BindHost, failure.ConfiguredPort, failure.SelectedPort, failure.Exception)}");
        }

        return string.Join("; ", details);
    }

    internal DebugHostDiagnosticsLocator BuildLocator(int configuredPort, int selectedPort, bool fallbackUsed, DateTimeOffset startedAtUtc)
    {
        var endpoint = Endpoint ?? throw new InvalidOperationException("Diagnostics endpoint is not available.");
        return new DebugHostDiagnosticsLocator(
            LocatorSchema,
            LocatorVersion,
            Environment.ProcessId,
            startedAtUtc,
            endpoint.ToString(),
            new Uri(endpoint, "debug/health").ToString(),
            new Uri(endpoint, "debug/diagnostic-snapshot").ToString(),
            new Uri(endpoint, "debug/task-truth/latest").ToString(),
            new Uri(endpoint, "debug/task-truth/export").ToString(),
            string.IsNullOrWhiteSpace(_settings.Token) ? "generated-per-process" : "provided",
            Token,
            configuredPort,
            selectedPort,
            fallbackUsed);
    }

    private static string FormatHResult(int hresult)
    {
        return $"0x{hresult:X8}";
    }

    public async Task StopAsync()
    {
        _disposeCts.Cancel();
        var listener = _listener;
        _listener = null;
        if (listener is not null)
        {
            listener.Stop();
            listener.Close();
        }

        if (_listenerTask is not null)
        {
            try
            {
                await _listenerTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            catch (HttpListenerException)
            {
            }
        }

        if (Endpoint is not null)
        {
            DeleteLocatorFileIfOwned(Endpoint);
            _log("diagnostics HTTP stopped");
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
        _disposeCts.Dispose();
    }

    private async Task ListenAsync(HttpListener listener, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await listener.GetContextAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (HttpListenerException)
            {
                return;
            }

            _ = Task.Run(() => HandleAsync(context, cancellationToken), CancellationToken.None);
        }
    }

    private async Task HandleAsync(HttpListenerContext context, CancellationToken cancellationToken)
    {
        try
        {
            SetNoStore(context.Response);
            if (!string.Equals(context.Request.HttpMethod, "GET", StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = StatusCodes.MethodNotAllowed;
                context.Response.Headers["Allow"] = "GET";
                context.Response.Close();
                return;
            }

            if (!IsAuthorized(context.Request))
            {
                context.Response.StatusCode = StatusCodes.Unauthorized;
                context.Response.Headers["WWW-Authenticate"] = "Bearer";
                context.Response.Close();
                return;
            }

            var request = DebugHostDiagnosticsRequest.From(context.Request);
            var payload = await SelectPayloadAsync(request, cancellationToken).ConfigureAwait(false);
            if (payload is null)
            {
                context.Response.StatusCode = StatusCodes.NotFound;
                context.Response.Close();
                return;
            }

            context.Response.StatusCode = StatusCodes.Ok;
            SetNoStore(context.Response);
            context.Response.ContentType = "application/json; charset=utf-8";
            await JsonSerializer.SerializeAsync(context.Response.OutputStream, payload, JsonOptions, cancellationToken).ConfigureAwait(false);
            context.Response.Close();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var taskTruthRequest = IsTaskTruthPath(context.Request.Url?.AbsolutePath ?? string.Empty);
            var safeError = taskTruthRequest ? "task-truth diagnostic capture failed" : ex.Message;
            _log(taskTruthRequest
                ? $"diagnostics HTTP task-truth request failed: exception={ex.GetType().Name}"
                : $"diagnostics HTTP request failed: {ex.Message}");
            if (context.Response.OutputStream.CanWrite)
            {
                context.Response.StatusCode = StatusCodes.InternalServerError;
                SetNoStore(context.Response);
                await JsonSerializer.SerializeAsync(context.Response.OutputStream, new { error = safeError }, JsonOptions, cancellationToken).ConfigureAwait(false);
                context.Response.Close();
            }
        }
    }

    private static void SetNoStore(HttpListenerResponse response)
    {
        response.Headers["Cache-Control"] = "no-store";
    }

    private bool IsAuthorized(HttpListenerRequest request)
    {
        var authorization = request.Headers["Authorization"];
        return !string.IsNullOrWhiteSpace(authorization)
               && authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
               && string.Equals(authorization["Bearer ".Length..].Trim(), Token, StringComparison.Ordinal);
    }

    private object? SelectPayload(string path, DebugHostDiagnosticSnapshot snapshot)
    {
        return path switch
        {
            "/debug/health" => snapshot.Health,
            "/debug/config" => snapshot.Config,
            "/debug/host" => snapshot.DebugHost,
            "/debug/session" => snapshot.Control.Session,
            "/debug/messages" => snapshot.Control.Messages,
            "/debug/projection" => snapshot.Control.Projection,
            "/debug/events" => snapshot.Control.Runtime,
            "/debug/diagnostic-snapshot" => snapshot,
            _ => null,
        };
    }

    private async Task<object?> SelectPayloadAsync(DebugHostDiagnosticsRequest request, CancellationToken cancellationToken)
    {
        if (IsTaskTruthPath(request.Path))
        {
            var trigger = string.Equals(request.Path, "/debug/task-truth/export", StringComparison.Ordinal) ? "export" : "latest";
            return await _captureTaskTruthAsync(trigger, request.HistoryLimit, cancellationToken).ConfigureAwait(false);
        }

        var snapshot = await _captureAsync(request, cancellationToken).ConfigureAwait(false);
        return SelectPayload(request.Path, snapshot);
    }

    private static bool IsTaskTruthPath(string path)
    {
        return string.Equals(path, "/debug/task-truth/latest", StringComparison.Ordinal)
               || string.Equals(path, "/debug/task-truth/export", StringComparison.Ordinal);
    }

    private static int GetRandomLoopbackPort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }
        finally
        {
            listener.Stop();
        }
    }

    private static IEnumerable<int> SelectStartupPorts(int configuredPort)
    {
        var yielded = new HashSet<int>();
        if (configuredPort > 0)
        {
            yielded.Add(configuredPort);
            yield return configuredPort;
        }

        for (var attempt = 0; attempt < FallbackPortAttemptCount;)
        {
            var port = GetRandomLoopbackPort();
            if (!yielded.Add(port))
            {
                continue;
            }

            attempt++;
            yield return port;
        }
    }

    private static string FormatEndpoint(int port)
    {
        return $"http://{BindHost}:{port.ToString(CultureInfo.InvariantCulture)}/";
    }

    private void WriteLocatorFile(int configuredPort, int selectedPort, bool fallbackUsed, DateTimeOffset startedAtUtc)
    {
        try
        {
            var locator = BuildLocator(configuredPort, selectedPort, fallbackUsed, startedAtUtc);
            var directory = Path.GetDirectoryName(_locatorPath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var tempPath = _locatorPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(tempPath, JsonSerializer.Serialize(locator, JsonOptions), Encoding.UTF8);
                File.Move(tempPath, _locatorPath, overwrite: true);
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }

            _log($"diagnostics locator written: {_locatorPath}");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log($"diagnostics locator write failed: {ex.Message}");
        }
    }

    private void DeleteLocatorFileIfOwned(Uri endpoint)
    {
        try
        {
            if (!File.Exists(_locatorPath))
            {
                return;
            }

            using var document = JsonDocument.Parse(File.ReadAllText(_locatorPath, Encoding.UTF8));
            var root = document.RootElement;
            if (root.TryGetProperty("processId", out var processId)
                && processId.ValueKind == JsonValueKind.Number
                && processId.GetInt32() == Environment.ProcessId
                && root.TryGetProperty("endpoint", out var locatorEndpoint)
                && string.Equals(locatorEndpoint.GetString(), endpoint.ToString(), StringComparison.Ordinal))
            {
                File.Delete(_locatorPath);
                _log($"diagnostics locator deleted: {_locatorPath}");
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log($"diagnostics locator delete skipped: {ex.Message}");
        }
    }

    private static string GenerateToken()
    {
        Span<byte> bytes = stackalloc byte[24];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    private static OpenCodeTaskTruthDiagnosticSnapshot CreateUnavailableTaskTruthSnapshot()
    {
        var tokens = new OpenCodeTaskTruthDiagnosticTokenMap();
        return new OpenCodeTaskTruthDiagnosticSnapshot(
            new OpenCodeTaskTruthDiagnosticEnvelope(
                "opencode-avalonia.task-truth.v1",
                tokens.Get("capture", Guid.NewGuid().ToString("N"))!,
                DateTimeOffset.UtcNow,
                "latest",
                "debug-host.task-truth.unavailable",
                new OpenCodeTaskTruthRedaction(false, false, false, false, "pass-scoped-opaque-tokens", false),
                0,
                new OpenCodeTaskTruthWatermarks(0, 0, 0, 0, 0, 0, 0, 0),
                new OpenCodeTaskTruthRuntimeProvenance(false, "unavailable", "unavailable", "No task-truth capture delegate is configured.")),
            new OpenCodeTaskTruthHostSessionContext(null, "Unavailable", false, false, false, false, 0, 0, 0, 0, 0, 0, 0),
            new OpenCodeTaskTruthRuntimeSourceFacts(Array.Empty<OpenCodeTaskTruthToolPartFact>(), Array.Empty<OpenCodeTaskTruthToolActivityFact>(), Array.Empty<OpenCodeTaskTruthCapabilityChildFact>()),
            new OpenCodeTaskTruthRuntimeLifecycleFacts(Array.Empty<OpenCodeTaskTruthLifecycleCandidate>(), Array.Empty<OpenCodeTaskTruthCandidateGroup>()),
            new OpenCodeTaskTruthControlProjectionFacts(Array.Empty<OpenCodeTaskTruthProjectionDecision>(), Array.Empty<OpenCodeTaskTruthCandidateGroup>(), Array.Empty<OpenCodeTaskTruthPublishedTaskFact>()),
            new OpenCodeTaskTruthViewProjectionFacts(Array.Empty<OpenCodeTaskTruthActiveChipFact>(), Array.Empty<OpenCodeTaskTruthTaskDetailFact>()),
            Array.Empty<OpenCodeTaskTruthJoinRow>(),
            Array.Empty<OpenCodeTaskTruthMetadataTransitionFact>(),
            ["task-truth capture delegate unavailable"]);
    }
}

internal sealed record DebugHostDiagnosticsStartupFailure(
    string Endpoint,
    int ConfiguredPort,
    int SelectedPort,
    Exception Exception);

internal sealed record DebugHostDiagnosticsLocator(
    string Schema,
    int Version,
    int ProcessId,
    DateTimeOffset StartedAtUtc,
    string Endpoint,
    string HealthUrl,
    string SnapshotUrl,
    string TaskTruthLatestUrl,
    string TaskTruthExportUrl,
    string TokenMode,
    string Token,
    int ConfiguredPort,
    int SelectedPort,
    bool FallbackUsed);

internal sealed record DebugHostDiagnosticsRequest(
    string Path,
    bool IncludeText,
    int MaxTextChars,
    bool IncludeToolInputs,
    bool IncludePaths,
    bool IncludeRawPayload,
    int HistoryLimit,
    int DebugLogLimit)
{
    public OpenCodeDiagnosticCaptureOptions ToControlOptions()
    {
        return new OpenCodeDiagnosticCaptureOptions(
            IncludeText: IncludeText,
            MaxTextChars: MaxTextChars,
            IncludeToolInputs: IncludeToolInputs,
            HistoryLimit: HistoryLimit,
            IncludePaths: IncludePaths,
            IncludeRawPayload: false,
            MaxPayloadChars: 1000);
    }

    public static DebugHostDiagnosticsRequest From(HttpListenerRequest request)
    {
        return new DebugHostDiagnosticsRequest(
            request.Url?.AbsolutePath ?? string.Empty,
            GetBool(request, "includeText", defaultValue: false),
            Math.Clamp(GetInt(request, "maxTextChars", 240), 0, 4000),
            GetBool(request, "includeToolInputs", defaultValue: false),
            GetBool(request, "includePaths", defaultValue: false),
            IncludeRawPayload: false,
            Math.Clamp(GetInt(request, "historyLimit", 200), 0, 1000),
            Math.Clamp(GetInt(request, "debugLogLimit", 100), 0, 300));
    }

    private static bool GetBool(HttpListenerRequest request, string name, bool defaultValue)
    {
        var value = request.QueryString[name];
        return string.IsNullOrWhiteSpace(value) ? defaultValue : bool.TryParse(value, out var parsed) && parsed;
    }

    private static int GetInt(HttpListenerRequest request, string name, int defaultValue)
    {
        var value = request.QueryString[name];
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : defaultValue;
    }
}

internal sealed record DebugHostDiagnosticSnapshot(
    DebugHostDiagnosticsHealth Health,
    DebugHostDiagnosticsConfig Config,
    DebugHostDiagnosticsState DebugHost,
    OpenCodeControlDiagnosticSnapshot Control,
    DebugHostDiagnosticsRedaction Redaction);

internal sealed record DebugHostDiagnosticsHealth(
    string Service,
    string Version,
    DateTimeOffset StartedAtUtc,
    string? ActiveSessionId,
    int ProcessId,
    bool ReadOnly);

internal sealed record DebugHostDiagnosticsConfig(
    bool Enabled,
    string BindHost,
    int Port,
    string TokenMode,
    IReadOnlyList<string> Endpoints,
    DebugHostDiagnosticsRedaction Redaction);

internal sealed record DebugHostDiagnosticsState(
    string? ActiveSessionId,
    string? ControlActiveSessionId,
    string? WorkspacePath,
    bool WorkspacePathRedacted,
    string? StorageRoot,
    bool StorageRootRedacted,
    bool AutosaveEnabled,
    bool HostDialogRoutingEnabled,
    long ContextByteCount,
    int NavigationBackStackCount,
    string? DebugHostStatusText,
    string? NavigationStatusText,
    IReadOnlyList<string> DebugLogEntries);

internal sealed record DebugHostDiagnosticsRedaction(
    bool IncludeText,
    int MaxTextChars,
    bool IncludeToolInputs,
    bool IncludePaths,
    bool IncludeRawPayload);

internal static class StatusCodes
{
    public const int Ok = 200;
    public const int Unauthorized = 401;
    public const int NotFound = 404;
    public const int MethodNotAllowed = 405;
    public const int InternalServerError = 500;
}
