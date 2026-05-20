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
        client.DefaultRequestHeaders.Add("x-opencode-directory", Uri.EscapeDataString(_normalizedWorkspacePath));
        return client;
    }

    private async Task EnsureHealthyAsync(CancellationToken cancellationToken)
    {
        using var response = await _httpClient!.GetAsync("/global/health", cancellationToken).ConfigureAwait(false);
        await EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);
    }

    private async Task RecoverFromCommandFailureAsync(
        Exception exception,
        OpenCodeSessionChangeKind refreshKind,
        CancellationToken cancellationToken)
    {
        LastError = exception.Message;
        NotifyChanged(OpenCodeSessionChangeKind.Error);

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
        using var request = new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        using var response = await _httpClient!.SendAsync(request, cancellationToken).ConfigureAwait(false);
        await EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);
    }

    private async Task<HttpStatusCode> SendAndReturnStatusAsync(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        using var response = await _httpClient!.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var statusCode = response.StatusCode;
        await EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);
        return statusCode;
    }

    private async Task<bool> SendOptionalAsync(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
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
        double? millisecondsSincePreviousNotification)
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
            millisecondsSincePreviousNotification);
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
        return string.Equals(kind, "sse", StringComparison.Ordinal)
            && !string.Equals(eventType, "message.part.delta", StringComparison.Ordinal)
            && sessionMatched == true
            && string.Equals(action, "received", StringComparison.Ordinal);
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
