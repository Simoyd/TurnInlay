using System.ComponentModel;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OpenCodeAvalonia.Controls;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.DebugHost;

internal sealed class DebugHostDiagnosticsServer : IAsyncDisposable
{
    private const string BindHost = "127.0.0.1";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };
    private static readonly char[] TextLikeDiagnosticMetadataChars = [' ', '\\', '/', ':', '{', '}', '[', ']', '"'];

    private readonly DebugHostDiagnosticsSettings _settings;
    private readonly Func<DebugHostDiagnosticsRequest, CancellationToken, Task<DebugHostDiagnosticSnapshot>> _captureAsync;
    private readonly Func<CancellationToken, Task<DebugHostDiagnosticWindowsSnapshot>> _captureWindowsAsync;
    private readonly Action<string> _log;
    private readonly CancellationTokenSource _disposeCts = new();
    private HttpListener? _listener;
    private Task? _listenerTask;

    public DebugHostDiagnosticsServer(
        DebugHostDiagnosticsSettings settings,
        Func<DebugHostDiagnosticsRequest, CancellationToken, Task<DebugHostDiagnosticSnapshot>> captureAsync,
        Action<string> log,
        Func<CancellationToken, Task<DebugHostDiagnosticWindowsSnapshot>>? captureWindowsAsync = null)
    {
        _settings = settings;
        _captureAsync = captureAsync;
        _captureWindowsAsync = captureWindowsAsync ?? (_ => Task.FromResult(DebugHostDiagnosticWindowsSnapshot.Empty));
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

        var configuredPort = _settings.Port;
        var port = configuredPort > 0 ? configuredPort : GetRandomLoopbackPort();
        var prefix = $"http://{BindHost}:{port.ToString(CultureInfo.InvariantCulture)}/";
        var listener = new HttpListener();

        try
        {
            listener.Prefixes.Add(prefix);
            listener.Start();
        }
        catch (Exception ex)
        {
            listener.Close();
            throw new InvalidOperationException(FormatStartupFailure(prefix, BindHost, configuredPort, port, ex), ex);
        }

        _listener = listener;
        Endpoint = new Uri(prefix);
        _listenerTask = Task.Run(() => ListenAsync(listener, _disposeCts.Token), CancellationToken.None);
        _log($"debug-only read-only diagnostics HTTP enabled on loopback at {Endpoint}; bearer token: {Token}");
        _log($"diagnostics example: Invoke-WebRequest -Headers @{{Authorization='Bearer {Token}'}} '{Endpoint}debug/diagnostic-snapshot?includeText=true&includeToolInputs=false&includePaths=false&includeRawPayload=false&historyLimit=300'");
        await Task.CompletedTask;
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

            var request = DebugHostDiagnosticsRequest.From(context.Request);
            var payload = await SelectPayloadAsync(request, cancellationToken).ConfigureAwait(false);
            if (payload is null)
            {
                context.Response.StatusCode = StatusCodes.NotFound;
                context.Response.Close();
                return;
            }

            context.Response.StatusCode = StatusCodes.Ok;
            context.Response.Headers["Cache-Control"] = "no-store";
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

    private object? SelectPayload(string path, DebugHostDiagnosticSnapshot snapshot)
    {
        return path switch
        {
            "/debug/health" => snapshot.Health,
            "/debug/config" => snapshot.Config,
            "/debug/host" => snapshot.DebugHost,
            "/debug/session" => snapshot.Control.Session,
            "/debug/messages" => snapshot.Control.Messages,
            "/debug/work-boundaries" => new { snapshot.Control.Session.SupportsAuthoritativeWorkBoundaries, Boundaries = snapshot.Control.WorkBoundaries },
            "/debug/projection" => snapshot.Control.Projection,
            "/debug/events" => snapshot.Control.Runtime,
            "/debug/diagnostic-snapshot" => snapshot,
            _ => null,
        };
    }

    private async Task<object?> SelectPayloadAsync(DebugHostDiagnosticsRequest request, CancellationToken cancellationToken)
    {
        if (IsDiagnosticWindowPath(request.Path))
        {
            var windows = await _captureWindowsAsync(cancellationToken).ConfigureAwait(false);
            return SelectWindowPayload(request.Path, windows);
        }

        var snapshot = await _captureAsync(request, cancellationToken).ConfigureAwait(false);
        return SelectPayload(request.Path, snapshot);
    }

    private static bool IsDiagnosticWindowPath(string path)
    {
        return string.Equals(path, "/debug/diagnostic-windows", StringComparison.Ordinal)
               || path.StartsWith("/debug/diagnostic-windows/", StringComparison.Ordinal);
    }

    private static object? SelectWindowPayload(string path, DebugHostDiagnosticWindowsSnapshot windows)
    {
        if (string.Equals(path, "/debug/diagnostic-windows", StringComparison.Ordinal))
        {
            return new DebugHostDiagnosticWindowList(
                windows.SchemaVersion,
                windows.CapturedAtUtc,
                windows.RetentionLimit,
                windows.EventLimitPerWindow,
                windows.DroppedWindowCount,
                windows.Current is null ? null : SanitizeWindowSummary(DebugHostDiagnosticWindowSummary.From(windows.Current)),
                windows.Completed.Select(DebugHostDiagnosticWindowSummary.From).Select(SanitizeWindowSummary).ToArray());
        }

        if (string.Equals(path, "/debug/diagnostic-windows/export", StringComparison.Ordinal))
        {
            return SanitizeWindowSnapshot(windows);
        }

        if (string.Equals(path, "/debug/diagnostic-windows/latest", StringComparison.Ordinal))
        {
            return windows.Completed.LastOrDefault() is { } latest ? SanitizeWindow(latest) : null;
        }

        if (string.Equals(path, "/debug/diagnostic-windows/current", StringComparison.Ordinal))
        {
            return windows.Current is { } current ? SanitizeWindow(current) : null;
        }

        const string prefix = "/debug/diagnostic-windows/";
        var windowId = Uri.UnescapeDataString(path[prefix.Length..]);
        var window = windows.Completed.Concat(windows.Current is null ? Array.Empty<DebugHostDiagnosticWindow>() : [windows.Current])
            .FirstOrDefault(window => string.Equals(window.WindowId, windowId, StringComparison.Ordinal));
        return window is null ? null : SanitizeWindow(window);
    }

    private static DebugHostDiagnosticWindowsSnapshot SanitizeWindowSnapshot(DebugHostDiagnosticWindowsSnapshot windows)
    {
        return windows with
        {
            Current = windows.Current is null ? null : SanitizeWindow(windows.Current),
            Completed = windows.Completed.Select(SanitizeWindow).ToArray(),
        };
    }

    private static DebugHostDiagnosticWindow SanitizeWindow(DebugHostDiagnosticWindow window)
    {
        return window with
        {
            RuntimeInstanceId = SanitizeLocalDiagnosticId(window.RuntimeInstanceId) ?? "local:unknown",
            SessionId = SanitizeLocalDiagnosticId(window.SessionId),
            Trigger = SanitizeDiagnosticTrigger(window.Trigger),
            SseReceive = window.SseReceive with
            {
                EventTypeSummaries = window.SseReceive.EventTypeSummaries.Select(summary => summary with
                {
                    EventType = SanitizeDiagnosticEventType(summary.EventType),
                    Action = SanitizeDiagnosticAction(summary.Action),
                }).ToArray(),
            },
            Events = window.Events.Select(entry => entry with
            {
                Phase = SanitizeDiagnosticPhase(entry.Phase),
                Action = SanitizeDiagnosticAction(entry.Action),
                EventType = entry.EventType is null ? null : SanitizeDiagnosticEventType(entry.EventType),
                MessageId = SanitizeLocalDiagnosticId(entry.MessageId),
                PartId = SanitizeLocalDiagnosticId(entry.PartId),
                RejectReason = SanitizeTextLikeWindowMetadata(entry.RejectReason, window.Redaction),
                RefreshKind = SanitizeDiagnosticRefreshKind(entry.RefreshKind),
                Status = SanitizeDiagnosticStatus(entry.Status),
                ReceiveState = SanitizeDiagnosticReceiveState(entry.ReceiveState),
                HubPhase = SanitizeDiagnosticHubPhase(entry.HubPhase),
                SessionIdSource = SanitizeDiagnosticSessionIdSource(entry.SessionIdSource),
            }).ToArray(),
            UpstreamChain = window.UpstreamChain with
            {
                SchemaMarker = SanitizeDiagnosticSchemaMarker(window.UpstreamChain.SchemaMarker),
                StageSummaries = window.UpstreamChain.StageSummaries.Select(summary => summary with
                {
                    Stage = SanitizeDiagnosticStage(summary.Stage),
                    Action = SanitizeDiagnosticAction(summary.Action),
                    EventType = SanitizeDiagnosticEventType(summary.EventType),
                    Shape = SanitizeDiagnosticShape(summary.Shape) ?? "unknown",
                    RouteMode = SanitizeDiagnosticRouteMode(summary.RouteMode) ?? "unknown",
                }).ToArray(),
                Events = window.UpstreamChain.Events.Select(entry => entry with
                {
                    Stage = SanitizeDiagnosticStage(entry.Stage),
                    Action = entry.Action is null ? null : SanitizeDiagnosticAction(entry.Action),
                    EventType = entry.EventType is null ? null : SanitizeDiagnosticEventType(entry.EventType),
                    Readiness = SanitizeDiagnosticReceiveState(entry.Readiness),
                    RouteMode = SanitizeDiagnosticRouteMode(entry.RouteMode),
                    Shape = SanitizeDiagnosticShape(entry.Shape),
                }).ToArray(),
            },
            ProtocolProbe = window.ProtocolProbe with
            {
                Routes = window.ProtocolProbe.Routes.Select(route => route with
                {
                    RouteMode = SanitizeDiagnosticRouteMode(route.RouteMode) ?? "unknown",
                    ConnectState = SanitizeDiagnosticReceiveState(route.ConnectState) ?? "unknown",
                    EndState = SanitizeDiagnosticReceiveState(route.EndState) ?? "unknown",
                    EventShapeCategory = SanitizeDiagnosticShape(route.EventShapeCategory) ?? "unknown",
                }).ToArray(),
            },
            EventLossTree = window.EventLossTree with
            {
                Classification = SanitizeDiagnosticClassification(window.EventLossTree.Classification),
                FirstMissingStage = SanitizeDiagnosticStage(window.EventLossTree.FirstMissingStage),
                EvidenceState = SanitizeDiagnosticReceiveState(window.EventLossTree.EvidenceState) ?? "unknown",
                Reason = SanitizeTextLikeWindowMetadata(window.EventLossTree.Reason, window.Redaction) ?? "unknown",
            },
        };
    }

    private static DebugHostDiagnosticWindowSummary SanitizeWindowSummary(DebugHostDiagnosticWindowSummary summary)
    {
        return summary with
        {
            Trigger = SanitizeDiagnosticTrigger(summary.Trigger),
        };
    }

    private static string? SanitizeLocalDiagnosticId(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value.Trim()));
        return $"local:{Convert.ToHexString(bytes, 0, 6).ToLowerInvariant()}";
    }

    private static string SanitizeDiagnosticTrigger(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "unknown";
        }

        var trimmed = value.Trim();
        if (trimmed is "submit" or "manual" or "retry" or "resume" or "state-transition" or "queued-refresh" or "poll-tick")
        {
            return trimmed;
        }

        if (trimmed.StartsWith("event:", StringComparison.Ordinal))
        {
            var sanitized = SanitizeDiagnosticEventType(trimmed["event:".Length..]);
            return sanitized == "redacted" ? "event:unknown" : $"event:{sanitized}";
        }

        return "redacted";
    }

    private static string SanitizeDiagnosticPhase(string? value)
    {
        return value switch
        {
            "window" or "prompt-post" or "sse" or "global-sse" or "global-hub" or "stream-delta" or "refresh" or "notify" or "state" or "route-correlation" or "upstream-chain" => value,
            _ => "unknown",
        };
    }

    private static string SanitizeDiagnosticEventType(string? value)
    {
        return value switch
        {
            "server.connected" or "server.heartbeat" or "session.status" or "session.idle" or "session.created" or "session.updated" or "session.deleted" or "session.diff" or "session.compacted" or "session.error" or "permission.asked" or "permission.updated" or "permission.replied" or "question.asked" or "question.replied" or "question.rejected" or "message.updated" or "message.removed" or "message.part.updated" or "message.part.delta" or "message.part.removed" or "todo.updated" or "session.prompt_async" or "event.filtered-fallback" or "text-delta" or "reasoning-delta" or "tool-call" or "tool-result" or "final" or "error" => value,
            null or "" => "unknown",
            _ => "redacted",
        };
    }

    private static string SanitizeDiagnosticAction(string? value)
    {
        return value switch
        {
            "start" or "complete" or "failed" or "cancelled" or "queued" or "received" or "unsupported-event" or "ignored-session-mismatch" or "ignored-sync" or "applied" or "rejected" or "parsed" or "ignored" or "connected" or "delivered" or "delivered-session-id-directory-mismatch" or "drop-no-subscriber" or "drop-directory-mismatch" or "retry-delay" or "authorization-failed" or "envelope-error" or "shape" or "superseded" or "new-window-started" or "refresh-complete" or "refresh-failed" or "refresh-cancelled" or "header-sent" or "snapshot" or "disabled" or "snapshot-failed" or "accepted" or "dispatched" or "returned" or "error" or "provider-stream-start" or "chunk" or "publish" or "emit" or "write" or "attempt" or "published" or "emit-attempt" or "emit-returned" or "observed" or "updated" or "skipped" or "end" or "connect" or "queue" or "disconnect" or "fault" or "envelope" => value,
            null or "" => "unknown",
            _ => "redacted",
        };
    }

    private static string? SanitizeDiagnosticRefreshKind(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.All(static character => char.IsAsciiLetter(character) || character is ',' or ' ')
            && value.Length <= 80
            ? value
            : "redacted";
    }

    private static string? SanitizeDiagnosticStatus(string? value)
    {
        return value switch
        {
            null => null,
            "current" or "completed" or "failed" or "cancelled" or "superseded" or "error" or "complete" or "no-active" or "unknown" or "delivered-session-id-directory-mismatch" or "opencode.avalonia.stream.diagnostics.v1" => value,
            _ when int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _) => value,
            _ => "redacted",
        };
    }

    private static string? SanitizeDiagnosticReceiveState(string? value)
    {
        return value switch
        {
            null => null,
            "parsed" or "session-mismatch" or "directory-mismatch" or "session-id-directory-mismatch-tolerated" or "missing-directory" or "missing-session-id" or "unsupported-event" or "no-subscriber" or "parse-or-envelope-error" or "diagnostic-only-sync" or "heartbeat" or "delivered" or "reconnect" or "fail-closed" or "ready" or "not-started" or "insufficient/subscription-race" or "connected" or "failed" or "ended" or "active" or "cancelled" or "faulted" or "blocked" or "insufficient" or "classified" or "text-delta" or "reasoning-delta" or "tool-control" or "final" or "error" or "control" => value,
            _ => "redacted",
        };
    }

    private static string SanitizeDiagnosticSchemaMarker(string? value)
    {
        return value == "opencode.avalonia.stream.diagnostics.v1" ? value : "unknown";
    }

    private static string SanitizeDiagnosticStage(string? value)
    {
        return value switch
        {
            "prompt.route" or "provider.stream" or "processor.delta" or "session.updatePartDelta" or "bus.publish" or "bus.global" or "global.bus" or "route.event" or "route.global" or "route.global-event" or "sidecar.provenance" or "upstream.debug-route" or "upstream.correlation" or "protocol-probe.readiness" or "retention" or "runtime.receive-apply" or "sidecar.event-publication" or "provider-boundary" or "route.event.write" or "runtime.receive" or "runtime.apply" or "control.projection" or "none" or "unknown" => value,
            null or "" => "unknown",
            _ => "redacted",
        };
    }

    private static string? SanitizeDiagnosticRouteMode(string? value)
    {
        return value switch
        {
            null => null,
            "managed-global-event" or "instance-event-filtered" or "instance-event-unfiltered" or "prompt-sync" or "prompt-async" or "provider-stream" or "global" => value,
            _ => "redacted",
        };
    }

    private static string? SanitizeDiagnosticShape(string? value)
    {
        return value switch
        {
            null => null,
            "global-envelope" or "bus-payload" or "event-label" or "unknown" or "text-delta" or "reasoning-delta" or "tool-control" or "final" or "error" or "control" => value,
            _ => "redacted",
        };
    }

    private static string SanitizeDiagnosticClassification(string? value)
    {
        return value switch
        {
            "blocked/instrumented-artifact-not-proven" or "insufficient/retention-overflow" or "insufficient/subscription-race" or "blocked/upstream-diagnostics-disabled" or "insufficient/correlation-missing" or "global-bridge-or-topology-suspect" or "sidecar-provider-or-publication-suspect" or "opencodeavalonia-demux-or-apply-suspect" or "insufficient/unclassified" or "provider-boundary-missing" or "processor-delta-missing" or "session-updatePartDelta-missing" or "bus-publish-missing" or "global-bus-emit-missing" or "route-write-missing" or "runtime-receive-missing" or "runtime-apply-missing" or "projection-growth-missing" or "no-loss-detected" => value,
            null or "" => "unknown",
            _ => "redacted",
        };
    }

    private static string? SanitizeDiagnosticHubPhase(string? value)
    {
        return value switch
        {
            null => null,
            "connect" or "first-event" or "raw" or "dispatch" or "parse" or "reconnect" or "fail-closed" => value,
            _ => "redacted",
        };
    }

    private static string? SanitizeDiagnosticSessionIdSource(string? value)
    {
        return value switch
        {
            null => null,
            "properties.sessionID" or "properties.sessionId" => value,
            _ => "redacted",
        };
    }

    private static string? SanitizeTextLikeWindowMetadata(string? value, DebugHostDiagnosticsRedaction redaction)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (redaction.IncludeText)
        {
            return value.Length <= redaction.MaxTextChars ? value : value[..redaction.MaxTextChars];
        }

        return value.IndexOfAny(TextLikeDiagnosticMetadataChars) >= 0
            ? "[diagnostic-metadata-redacted]"
            : value;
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

internal sealed record DebugHostDiagnosticWindowsSnapshot(
    string SchemaVersion,
    DateTimeOffset CapturedAtUtc,
    int RetentionLimit,
    int EventLimitPerWindow,
    int DroppedWindowCount,
    DebugHostDiagnosticWindow? Current,
    IReadOnlyList<DebugHostDiagnosticWindow> Completed,
    DebugHostDiagnosticsRedaction Redaction)
{
    public static DebugHostDiagnosticWindowsSnapshot Empty { get; } = new(
        "debug-host-diagnostic-windows.v1",
        DateTimeOffset.MinValue,
        RetentionLimit: 0,
        EventLimitPerWindow: 0,
        DroppedWindowCount: 0,
        Current: null,
        Completed: Array.Empty<DebugHostDiagnosticWindow>(),
        new DebugHostDiagnosticsRedaction(false, 0, false, false, false));
}

internal sealed record DebugHostDiagnosticWindowList(
    string SchemaVersion,
    DateTimeOffset CapturedAtUtc,
    int RetentionLimit,
    int EventLimitPerWindow,
    int DroppedWindowCount,
    DebugHostDiagnosticWindowSummary? Current,
    IReadOnlyList<DebugHostDiagnosticWindowSummary> Completed);

internal sealed record DebugHostDiagnosticWindowSummary(
    string WindowId,
    long Sequence,
    string Status,
    string Trigger,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    DateTimeOffset? SettledAtUtc,
    double? DurationMs,
    int EventCount,
    int DroppedEventCount,
    int DroppedRefreshSummaryCount)
{
    public static DebugHostDiagnosticWindowSummary From(DebugHostDiagnosticWindow window)
    {
        return new DebugHostDiagnosticWindowSummary(
            window.WindowId,
            window.Sequence,
            window.Status,
            window.Trigger,
            window.StartedAtUtc,
            window.CompletedAtUtc,
            window.SettledAtUtc,
            window.DurationMs,
            window.Events.Count,
            window.DroppedEventCount,
            window.DroppedRefreshSummaryCount);
    }
}

internal sealed record DebugHostDiagnosticWindow(
    string SchemaVersion,
    string WindowId,
    long Sequence,
    string RuntimeInstanceId,
    string? SessionId,
    string Status,
    string Trigger,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    DateTimeOffset? SettledAtUtc,
    double? DurationMs,
    double? SettledAfterMs,
    int DroppedEventCount,
    int DroppedRefreshSummaryCount,
    int DroppedWindowCountBeforeCapture,
    OpenCodeRuntimeDiagnosticTraceCounters Counters,
    OpenCodeRuntimeDiagnosticTraceClassifications Classifications,
    OpenCodeRuntimeDiagnosticTextGrowthSummary TextGrowth,
    OpenCodeRuntimeDiagnosticStreamingDeltaSummary StreamingDeltas,
    OpenCodeRuntimeDiagnosticRefreshInterferenceSummary RefreshInterference,
    OpenCodeRuntimeDiagnosticSseReceiveSummary SseReceive,
    OpenCodeRuntimeDiagnosticSidecarProvenance SidecarProvenance,
    OpenCodeRuntimeDiagnosticUpstreamChain UpstreamChain,
    OpenCodeRuntimeDiagnosticProtocolProbe ProtocolProbe,
    OpenCodeRuntimeDiagnosticRouteCorrelation RouteCorrelation,
    OpenCodeRuntimeDiagnosticEventLossTree EventLossTree,
    IReadOnlyList<OpenCodeRuntimeDiagnosticRefreshSummary> RefreshSummaries,
    IReadOnlyList<OpenCodeRuntimeDiagnosticTraceEvent> Events,
    DebugHostDiagnosticsRedaction Redaction)
{
    public static DebugHostDiagnosticWindow From(OpenCodeRuntimeDiagnosticTraceWindow window, DebugHostDiagnosticsRedaction redaction)
    {
        return new DebugHostDiagnosticWindow(
            window.SchemaVersion,
            window.WindowId,
            window.Sequence,
            window.RuntimeInstanceId,
            window.SessionId,
            window.Status,
            window.Trigger,
            window.StartedAtUtc,
            window.CompletedAtUtc,
            window.SettledAtUtc,
            window.DurationMs,
            window.SettledAfterMs,
            window.DroppedEventCount,
            window.DroppedRefreshSummaryCount,
            window.DroppedWindowCountBeforeCapture,
            window.Counters,
            window.Classifications,
            window.TextGrowth,
            window.StreamingDeltas,
            window.RefreshInterference,
            window.SseReceive,
            window.SidecarProvenance,
            window.UpstreamChain,
            window.ProtocolProbe,
            window.RouteCorrelation,
            window.EventLossTree,
            window.RefreshSummaries,
            window.Events,
            redaction);
    }
}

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
