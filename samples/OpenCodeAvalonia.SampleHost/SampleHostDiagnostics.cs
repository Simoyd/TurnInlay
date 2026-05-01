using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OpenCodeAvalonia.Controls;

namespace OpenCodeAvalonia.SampleHost;

internal sealed class SampleHostDiagnosticsServer : IAsyncDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };

    private readonly SampleHostDiagnosticsSettings _settings;
    private readonly Func<SampleHostDiagnosticsRequest, CancellationToken, Task<SampleHostDiagnosticSnapshot>> _captureAsync;
    private readonly Action<string> _log;
    private readonly CancellationTokenSource _disposeCts = new();
    private HttpListener? _listener;
    private Task? _listenerTask;

    public SampleHostDiagnosticsServer(
        SampleHostDiagnosticsSettings settings,
        Func<SampleHostDiagnosticsRequest, CancellationToken, Task<SampleHostDiagnosticSnapshot>> captureAsync,
        Action<string> log)
    {
        _settings = settings;
        _captureAsync = captureAsync;
        _log = log;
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

        var port = _settings.Port > 0 ? _settings.Port : GetRandomLoopbackPort();
        var prefix = $"http://127.0.0.1:{port.ToString(CultureInfo.InvariantCulture)}/";
        var listener = new HttpListener();
        listener.Prefixes.Add(prefix);
        listener.Start();
        _listener = listener;
        Endpoint = new Uri(prefix);
        _listenerTask = Task.Run(() => ListenAsync(listener, _disposeCts.Token), CancellationToken.None);
        _log($"debug-only read-only diagnostics HTTP enabled on loopback at {Endpoint}; bearer token: {Token}");
        _log($"diagnostics example: Invoke-WebRequest -Headers @{{Authorization='Bearer {Token}'}} '{Endpoint}debug/diagnostic-snapshot?includeText=true&includeToolInputs=false&includePaths=false&includeRawPayload=false&historyLimit=300'");
        await Task.CompletedTask;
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

            var request = SampleHostDiagnosticsRequest.From(context.Request);
            var snapshot = await _captureAsync(request, cancellationToken).ConfigureAwait(false);
            var payload = SelectPayload(request.Path, snapshot);
            if (payload is null)
            {
                context.Response.StatusCode = StatusCodes.NotFound;
                context.Response.Close();
                return;
            }

            context.Response.StatusCode = StatusCodes.Ok;
            context.Response.ContentType = "application/json; charset=utf-8";
            await JsonSerializer.SerializeAsync(context.Response.OutputStream, payload, JsonOptions, cancellationToken).ConfigureAwait(false);
            context.Response.Close();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log($"diagnostics HTTP request failed: {ex.Message}");
            if (context.Response.OutputStream.CanWrite)
            {
                context.Response.StatusCode = StatusCodes.InternalServerError;
                await JsonSerializer.SerializeAsync(context.Response.OutputStream, new { error = ex.Message }, JsonOptions, cancellationToken).ConfigureAwait(false);
                context.Response.Close();
            }
        }
    }

    private bool IsAuthorized(HttpListenerRequest request)
    {
        var authorization = request.Headers["Authorization"];
        return !string.IsNullOrWhiteSpace(authorization)
               && authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
               && string.Equals(authorization["Bearer ".Length..].Trim(), Token, StringComparison.Ordinal);
    }

    private object? SelectPayload(string path, SampleHostDiagnosticSnapshot snapshot)
    {
        return path switch
        {
            "/debug/health" => snapshot.Health,
            "/debug/config" => snapshot.Config,
            "/debug/sample-host" => snapshot.SampleHost,
            "/debug/session" => snapshot.Control.Session,
            "/debug/messages" => snapshot.Control.Messages,
            "/debug/work-boundaries" => new { snapshot.Control.Session.SupportsAuthoritativeWorkBoundaries, Boundaries = snapshot.Control.WorkBoundaries },
            "/debug/projection" => snapshot.Control.Projection,
            "/debug/events" => snapshot.Control.Runtime,
            "/debug/diagnostic-snapshot" => snapshot,
            _ => null,
        };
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

    private static string GenerateToken()
    {
        Span<byte> bytes = stackalloc byte[24];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}

internal sealed record SampleHostDiagnosticsRequest(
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
            IncludeRawPayload: IncludeRawPayload,
            MaxPayloadChars: 1000);
    }

    public static SampleHostDiagnosticsRequest From(HttpListenerRequest request)
    {
        return new SampleHostDiagnosticsRequest(
            request.Url?.AbsolutePath ?? string.Empty,
            GetBool(request, "includeText", defaultValue: false),
            Math.Clamp(GetInt(request, "maxTextChars", 240), 0, 4000),
            GetBool(request, "includeToolInputs", defaultValue: false),
            GetBool(request, "includePaths", defaultValue: false),
            GetBool(request, "includeRawPayload", defaultValue: false),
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

internal sealed record SampleHostDiagnosticSnapshot(
    SampleHostDiagnosticsHealth Health,
    SampleHostDiagnosticsConfig Config,
    SampleHostDiagnosticsState SampleHost,
    OpenCodeControlDiagnosticSnapshot Control,
    SampleHostDiagnosticsRedaction Redaction);

internal sealed record SampleHostDiagnosticsHealth(
    string Service,
    string Version,
    DateTimeOffset StartedAtUtc,
    string? ActiveSessionId,
    int ProcessId,
    bool ReadOnly);

internal sealed record SampleHostDiagnosticsConfig(
    bool Enabled,
    string BindHost,
    int Port,
    string TokenMode,
    IReadOnlyList<string> Endpoints,
    SampleHostDiagnosticsRedaction Redaction);

internal sealed record SampleHostDiagnosticsState(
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
    string? SampleStatusText,
    string? NavigationStatusText,
    IReadOnlyList<string> DebugLogEntries);

internal sealed record SampleHostDiagnosticsRedaction(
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
