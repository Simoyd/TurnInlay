using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

public sealed partial class OpenCodeRuntimeSession
{
    private HttpClient CreateHttpClient(Uri endpoint, OpenCodeSidecarConnectionCredentials? credentials)
    {
        var client = _httpClientFactory?.Invoke(endpoint) ?? new HttpClient
        {
            BaseAddress = endpoint,
            Timeout = Timeout.InfiniteTimeSpan,
        };
        client.BaseAddress ??= endpoint;
        client.Timeout = Timeout.InfiniteTimeSpan;
        OpenCodeSidecarConnectionSecurity.ApplyAuthorization(client, credentials);
        client.DefaultRequestHeaders.Add("x-opencode-directory", Uri.EscapeDataString(_requestWorkspacePath));
        return client;
    }

    private async Task EnsureHealthyAsync(CancellationToken cancellationToken)
    {
        EnsureServerLeaseRunning();
        using var response = await _httpClient!.GetAsync("/global/health", cancellationToken).ConfigureAwait(false);
        await EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);
    }

    private void EnsureServerLeaseRunning()
    {
        if (_serverLease is not null && !_serverLease.IsRunning())
        {
            throw new InvalidOperationException("The managed OpenCode sidecar process exited after readiness; the endpoint is no longer supervised.");
        }
    }

    private async Task RecoverFromCommandFailureAsync(
        Exception exception,
        OpenCodeSessionChangeKind refreshKind,
        CancellationToken cancellationToken,
        bool terminalPromptFailure = false,
        string? terminalPromptMessageId = null)
    {
        var errorText = NormalizeRuntimeOwnedErrorText(exception.Message);
        if (terminalPromptFailure)
        {
            await ApplyRuntimeTerminalPromptFailureAsync(
                errorText,
                RuntimePromptTerminalKind.Error,
                setLastError: true,
                cancellationToken: cancellationToken,
                requiredPromptMessageId: terminalPromptMessageId).ConfigureAwait(false);
        }
        else
        {
            LastError = errorText;
            NotifyChanged(OpenCodeSessionChangeKind.Error);
        }

        try
        {
            await RefreshAllAsync(refreshKind | OpenCodeSessionChangeKind.Error, _disposeCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (_disposeCts.IsCancellationRequested || cancellationToken.IsCancellationRequested)
        {
        }
    }

    private async Task SendAsync(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        EnsureServerLeaseRunning();
        using var request = new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        AddStreamingDiagnosticCorrelationHeader(request, path);
        using var response = await _httpClient!.SendAsync(request, cancellationToken).ConfigureAwait(false);
        await EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);
    }

    private async Task<HttpStatusCode> SendAndReturnStatusAsync(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        EnsureServerLeaseRunning();
        using var request = new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        AddStreamingDiagnosticCorrelationHeader(request, path);
        using var response = await _httpClient!.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var statusCode = response.StatusCode;
        await EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);
        return statusCode;
    }

    private void AddStreamingDiagnosticCorrelationHeader(HttpRequestMessage request, string path)
    {
        if (string.IsNullOrWhiteSpace(_diagnosticActiveCorrelationLabel)
            || !path.Contains("/prompt", StringComparison.Ordinal))
        {
            return;
        }

        request.Headers.Remove(OpenCodeRuntimeStreamDiagnostics.CorrelationHeaderName);
        request.Headers.Add(OpenCodeRuntimeStreamDiagnostics.CorrelationHeaderName, _diagnosticActiveCorrelationLabel);
        RecordDiagnosticTraceEvent(
            "route-correlation",
            "header-sent",
            eventType: "session.prompt_async",
            messageId: null,
            partId: null,
            deltaLength: null,
            applied: null,
            rejectReason: null,
            refreshKind: null,
            status: null,
            durationMs: null,
            messagesBefore: null,
            messagesAfter: null,
            workBoundariesBefore: null,
            workBoundariesAfter: null);
    }

    private async Task StartStreamingDiagnosticsProbeIfNeededAsync(CancellationToken cancellationToken)
    {
        if (!OpenCodeRuntimeStreamDiagnostics.IsEnabled()
            || _httpClient?.BaseAddress is null
            || string.IsNullOrWhiteSpace(SessionId))
        {
            return;
        }

        if (_diagnosticProtocolProbe is not null)
        {
            await _diagnosticProtocolProbe.DisposeAsync().ConfigureAwait(false);
        }

        _diagnosticProtocolProbe = new OpenCodeStreamingProtocolProbe(
            _httpClient.BaseAddress,
            SessionId,
            _requestWorkspacePath,
            _sidecarCredentials,
            _httpClientFactory);
        await _diagnosticProtocolProbe.StartAsync(cancellationToken).ConfigureAwait(false);
        UpdateDiagnosticProtocolProbeSnapshot(_diagnosticProtocolProbe.CaptureSnapshot());
    }

    private async Task CaptureStreamingDiagnosticsAfterPromptAsync(CancellationToken cancellationToken)
    {
        if (!OpenCodeRuntimeStreamDiagnostics.IsEnabled())
        {
            return;
        }

        if (_diagnosticProtocolProbe is not null)
        {
            UpdateDiagnosticProtocolProbeSnapshot(_diagnosticProtocolProbe.CaptureSnapshot());
        }

        await CaptureUpstreamStreamDiagnosticsAsync(GetCurrentDiagnosticTraceCorrelationLabel(), cancellationToken).ConfigureAwait(false);
    }

    private async Task CaptureUpstreamStreamDiagnosticsAsync(string? correlationLabel, CancellationToken cancellationToken)
    {
        if (_httpClient is null || string.IsNullOrWhiteSpace(correlationLabel))
        {
            return;
        }

        try
        {
            using var document = await SendAndReadOptionalDocumentAsync(
                _httpClient,
                HttpMethod.Get,
                "/debug/stream-diagnostics",
                body: null,
                _sidecarCredentials,
            cancellationToken).ConfigureAwait(false);
            if (document is not null)
            {
                RecordUpstreamStreamDiagnostics(document.RootElement, correlationLabel);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            RecordDiagnosticTraceEvent(
                "upstream-chain",
                "snapshot-failed",
                eventType: null,
                messageId: null,
                partId: null,
                deltaLength: null,
                applied: null,
                rejectReason: ex.GetType().Name,
                refreshKind: null,
                status: null,
                durationMs: null,
                messagesBefore: null,
                messagesAfter: null,
                workBoundariesBefore: null,
                workBoundariesAfter: null);
        }
    }

    internal async Task<OpenCodeRuntimeUpstreamTaskMetadataTraceSnapshot> CaptureUpstreamTaskMetadataTraceAsync(
        int historyLimit,
        CancellationToken cancellationToken)
    {
        if (!OpenCodeRuntimeStreamDiagnostics.IsEnabled())
        {
            return OpenCodeRuntimeUpstreamTaskMetadataTraceSnapshot.Unavailable("upstream-diagnostics-disabled");
        }

        if (_httpClient is null)
        {
            return OpenCodeRuntimeUpstreamTaskMetadataTraceSnapshot.Unavailable("runtime-http-unavailable");
        }

        try
        {
            using var document = await SendAndReadOptionalDocumentAsync(
                _httpClient,
                HttpMethod.Get,
                "/debug/stream-diagnostics",
                body: null,
                _sidecarCredentials,
                cancellationToken).ConfigureAwait(false);
            return document is null
                ? OpenCodeRuntimeUpstreamTaskMetadataTraceSnapshot.Unavailable("upstream-debug-route-unavailable")
                : ParseUpstreamTaskMetadataTrace(document.RootElement, historyLimit);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return OpenCodeRuntimeUpstreamTaskMetadataTraceSnapshot.Unavailable("upstream-debug-route-failed");
        }
    }

    private static OpenCodeRuntimeUpstreamTaskMetadataTraceSnapshot ParseUpstreamTaskMetadataTrace(
        JsonElement root,
        int historyLimit)
    {
        var schema = NormalizeDiagnosticMetadata(GetOptionalString(root, "schema")) ?? "unknown";
        var enabled = GetOptionalBoolean(root, "enabled") == true;
        if (!root.TryGetProperty("taskMetadataTrace", out var trace) || trace.ValueKind != JsonValueKind.Object)
        {
            return new OpenCodeRuntimeUpstreamTaskMetadataTraceSnapshot(
                schema,
                enabled,
                Limit: 0,
                DroppedEventCount: 0,
                Overflow: false,
                Array.Empty<OpenCodeRuntimeUpstreamTaskMetadataTraceEvent>());
        }

        var limit = GetOptionalInt(trace, "limit").GetValueOrDefault();
        var dropped = GetOptionalInt(trace, "dropped").GetValueOrDefault();
        var overflow = GetOptionalBoolean(trace, "overflow") == true || dropped > 0;
        var events = trace.TryGetProperty("events", out var eventsProperty) && eventsProperty.ValueKind == JsonValueKind.Array
            ? eventsProperty.EnumerateArray().Select(ParseUpstreamTaskMetadataTraceEvent).Where(static item => item is not null).Select(static item => item!).ToArray()
            : Array.Empty<OpenCodeRuntimeUpstreamTaskMetadataTraceEvent>();
        var boundedLimit = Math.Clamp(historyLimit, 0, 300);
        if (boundedLimit > 0 && events.Length > boundedLimit)
        {
            events = events[^boundedLimit..];
        }

        return new OpenCodeRuntimeUpstreamTaskMetadataTraceSnapshot(
            schema,
            enabled,
            limit,
            dropped,
            overflow,
            events);
    }

    private static OpenCodeRuntimeUpstreamTaskMetadataTraceEvent? ParseUpstreamTaskMetadataTraceEvent(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var action = NormalizeDiagnosticMetadata(GetOptionalString(item, "action"));
        if (action is null)
        {
            return null;
        }

        return new OpenCodeRuntimeUpstreamTaskMetadataTraceEvent(
            item.TryGetProperty("seq", out var seqProperty) && seqProperty.TryGetInt64(out var seq) ? seq : 0,
            item.TryGetProperty("relativeMs", out var relativeMsProperty) && relativeMsProperty.TryGetDouble(out var relativeMs) ? Math.Max(0, relativeMs) : 0,
            action,
            NormalizeDiagnosticMetadata(GetOptionalString(item, "eventSource")),
            NormalizeDiagnosticMetadata(GetOptionalString(item, "toolCallToken")),
            NormalizeDiagnosticMetadata(GetOptionalString(item, "sessionToken")),
            NormalizeDiagnosticMetadata(GetOptionalString(item, "parentSessionToken")),
            NormalizeDiagnosticMetadata(GetOptionalString(item, "sourceMessageToken")),
            NormalizeDiagnosticMetadata(GetOptionalString(item, "childSessionToken")),
            GetOptionalBoolean(item, "hasTaskMetadataChildSession"),
            GetOptionalBoolean(item, "childSessionOriginPresent"),
            GetOptionalBoolean(item, "childSessionReused"),
            GetOptionalBoolean(item, "originParentSessionPresent"),
            GetOptionalBoolean(item, "originSourceMessagePresent"),
            GetOptionalBoolean(item, "originToolCallPresent"),
            GetOptionalBoolean(item, "originChildSessionPresent"),
            GetOptionalBoolean(item, "updateMatched"),
            GetOptionalInt(item, "registeredToolCallCount"),
            GetOptionalBoolean(item, "stateMetadataChildSessionPresent"),
            GetOptionalBoolean(item, "topLevelProviderMetadataPresent"));
    }

    private async Task<bool> SendOptionalAsync(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        EnsureServerLeaseRunning();
        using var request = new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        using var response = await _httpClient!.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }

        await EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);
        return true;
    }

    private async Task<JsonDocument> SendAndReadDocumentAsync(
        HttpMethod method,
        string path,
        object? body,
        CancellationToken cancellationToken)
    {
        EnsureServerLeaseRunning();
        using var request = new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        using var response = await _httpClient!.SendAsync(request, cancellationToken).ConfigureAwait(false);
        await EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private async Task<JsonDocument?> SendAndReadOptionalDocumentAsync(
        HttpMethod method,
        string path,
        object? body,
        CancellationToken cancellationToken)
    {
        return await SendAndReadOptionalDocumentAsync(_httpClient!, method, path, body, _sidecarCredentials, cancellationToken).ConfigureAwait(false);
    }

    private async Task<JsonDocument?> SendAndReadOptionalDocumentAsync(
        HttpClient httpClient,
        HttpMethod method,
        string path,
        object? body,
        OpenCodeSidecarConnectionCredentials? credentials,
        CancellationToken cancellationToken)
    {
        if (ReferenceEquals(httpClient, _httpClient))
        {
            EnsureServerLeaseRunning();
        }

        using var request = new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        using var response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        await EnsureSuccessAsync(response, cancellationToken, credentials).ConfigureAwait(false);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await EnsureSuccessAsync(response, cancellationToken, _sidecarCredentials).ConfigureAwait(false);
    }

    private static async Task EnsureSuccessAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken,
        OpenCodeSidecarConnectionCredentials? credentials)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var rawBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var body = OpenCodeSidecarConnectionSecurity.RedactSensitiveText(rawBody, credentials) ?? rawBody ?? string.Empty;
        throw new InvalidOperationException(
            string.Format(
                CultureInfo.InvariantCulture,
                "OpenCode request failed with status {0}: {1}",
                (int)response.StatusCode,
                body));
    }

    private string? RedactSensitiveTransportText(string? value)
    {
        return OpenCodeSidecarConnectionSecurity.RedactSensitiveText(value, _sidecarCredentials) ?? value;
    }

    private void RecordDiagnosticEvent(
        string kind,
        string? eventType,
        bool? sessionMatched,
        string action,
        string? messageId,
        string? partId,
        string? queuedRefreshKind,
        string? rawPayload,
        string? routeMode = null,
        string? sessionIdSource = null,
        bool? propertiesSessionIDPresent = null,
        bool? propertiesSessionIdPresent = null,
        bool? activeSubscriptionMatched = null,
        bool? directoryHeaderPresent = null,
        bool? directoryMatched = null,
        string? receiveState = null)
    {
        var storedRawPayload = ShouldStoreRawDiagnosticPayload(kind, eventType, sessionMatched, action)
            ? rawPayload
            : null;
        var entry = new OpenCodeRuntimeDiagnosticEvent(
            Interlocked.Increment(ref _diagnosticSequence),
            DateTimeOffset.UtcNow,
            NormalizeDiagnosticMetadata(kind) ?? string.Empty,
            NormalizeDiagnosticMetadata(eventType),
            sessionMatched,
            NormalizeDiagnosticMetadata(action) ?? string.Empty,
            NormalizeDiagnosticMetadata(messageId),
            NormalizeDiagnosticMetadata(partId),
            NormalizeDiagnosticMetadata(queuedRefreshKind),
            Truncate(RedactSensitiveTransportText(storedRawPayload), MaxStoredRawPayloadChars),
            RouteMode: NormalizeDiagnosticMetadata(routeMode),
            SessionIdSource: NormalizeDiagnosticMetadata(sessionIdSource),
            PropertiesSessionUpperFieldPresent: propertiesSessionIDPresent,
            PropertiesSessionLowerFieldPresent: propertiesSessionIdPresent,
            ActiveSubscriptionMatched: activeSubscriptionMatched,
            DirectoryHeaderPresent: directoryHeaderPresent,
            DirectoryMatched: directoryMatched,
            ReceiveState: NormalizeDiagnosticMetadata(receiveState));
        lock (_diagnosticSync)
        {
            _diagnosticEvents.Enqueue(entry);
            while (_diagnosticEvents.Count > MaxDiagnosticEvents)
            {
                _diagnosticEvents.Dequeue();
            }
        }

        RecordDiagnosticTraceFromEvent(entry);
    }

    private void RecordStreamingDeltaDiagnosticEvent(
        string action,
        string? messageId,
        string? partId,
        int? deltaLength,
        bool applied,
        string? rejectReason,
        int? pendingCharactersBefore,
        int? pendingCharactersAfter,
        bool? transcriptNotifyEmitted,
        double? millisecondsSincePreviousNotification,
        double? receiveToApplyMs = null,
        double? stateLockWaitMs = null,
        double? stateLockDurationMs = null,
        double? applyToNotifyMs = null,
        bool? activeRefreshOverlap = null)
    {
        var entry = new OpenCodeRuntimeDiagnosticEvent(
            Interlocked.Increment(ref _diagnosticSequence),
            DateTimeOffset.UtcNow,
            "stream-delta",
            "message.part.delta",
            true,
            NormalizeDiagnosticMetadata(action) ?? string.Empty,
            NormalizeDiagnosticMetadata(messageId),
            NormalizeDiagnosticMetadata(partId),
            null,
            null,
            deltaLength,
            applied,
            NormalizeDiagnosticMetadata(rejectReason),
            pendingCharactersBefore,
            pendingCharactersAfter,
            transcriptNotifyEmitted,
            millisecondsSincePreviousNotification,
            ReceiveToApplyMs: receiveToApplyMs,
            StateLockWaitMs: stateLockWaitMs,
            StateLockDurationMs: stateLockDurationMs,
            ApplyToNotifyMs: applyToNotifyMs,
            ActiveRefreshOverlap: activeRefreshOverlap);
        lock (_diagnosticSync)
        {
            _diagnosticEvents.Enqueue(entry);
            while (_diagnosticEvents.Count > MaxDiagnosticEvents)
            {
                _diagnosticEvents.Dequeue();
            }
        }

        RecordDiagnosticTraceFromEvent(entry);
    }

    private static bool ShouldStoreRawDiagnosticPayload(string kind, string? eventType, bool? sessionMatched, string action)
    {
        return false;
    }

    private void RecordDiagnosticRefresh(
        string phase,
        OpenCodeSessionChangeKind requestedKind,
        int messagesBefore,
        int messagesAfter,
        int workBoundariesBefore,
        int workBoundariesAfter,
        string? turnsRouteState,
        string? error)
    {
        var entry = new OpenCodeRuntimeDiagnosticRefresh(
            Interlocked.Increment(ref _diagnosticSequence),
            DateTimeOffset.UtcNow,
            NormalizeDiagnosticMetadata(phase) ?? string.Empty,
            NormalizeDiagnosticMetadata(requestedKind.ToString()) ?? string.Empty,
            messagesBefore,
            messagesAfter,
            workBoundariesBefore,
            workBoundariesAfter,
            NormalizeDiagnosticMetadata(turnsRouteState),
            NormalizeDiagnosticMetadata(RedactSensitiveTransportText(error), MaxDiagnosticTraceErrorChars));
        lock (_diagnosticSync)
        {
            _diagnosticRefreshes.Enqueue(entry);
            while (_diagnosticRefreshes.Count > MaxDiagnosticRefreshes)
            {
                _diagnosticRefreshes.Dequeue();
            }
        }

        RecordDiagnosticTraceFromRefresh(entry);
    }

    private string GetAuthoritativeWorkBoundaryRouteState()
    {
        return _routeSupport.AuthoritativeWorkBoundary switch
        {
            OpenCodeRuntimeRouteSupport.Supported => "supported",
            OpenCodeRuntimeRouteSupport.Unsupported => "unsupported",
            _ => "unknown",
        };
    }

    private static string? GetDiagnosticMessageId(JsonElement properties)
    {
        if (properties.TryGetProperty("messageID", out var direct) && direct.ValueKind == JsonValueKind.String)
        {
            return direct.GetString();
        }

        if (properties.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.Object)
        {
            var id = GetOptionalString(message, "id") ?? GetOptionalString(message, "messageID");
            if (!string.IsNullOrWhiteSpace(id))
            {
                return id;
            }
        }

        return properties.TryGetProperty("info", out var info) && info.ValueKind == JsonValueKind.Object
            ? GetOptionalString(info, "id") ?? GetOptionalString(info, "messageID")
            : null;
    }

    private static string? GetDiagnosticPartId(JsonElement properties)
    {
        if (properties.TryGetProperty("partID", out var direct) && direct.ValueKind == JsonValueKind.String)
        {
            return direct.GetString();
        }

        if (properties.TryGetProperty("part", out var part) && part.ValueKind == JsonValueKind.Object)
        {
            var id = GetOptionalString(part, "id") ?? GetOptionalString(part, "partID");
            if (!string.IsNullOrWhiteSpace(id))
            {
                return id;
            }
        }

        return properties.TryGetProperty("info", out var info) && info.ValueKind == JsonValueKind.Object
            ? GetOptionalString(info, "partID")
            : null;
    }

    private static string? Truncate(string? value, int maxChars)
    {
        if (string.IsNullOrEmpty(value) || maxChars <= 0)
        {
            return null;
        }

        return value.Length <= maxChars ? value : value[..maxChars];
    }
}
