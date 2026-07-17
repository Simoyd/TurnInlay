using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

public sealed partial class OpenCodeRuntimeSession
{
    private const int TransportErrorBodyLimitBytes = 64 * 1024;
    private const int TransportPublicErrorLimitCharacters = 2_000;
    private static readonly TimeSpan ExternalEndpointTransportDeadline = TimeSpan.FromSeconds(30);
    private static readonly RuntimeHttpResponseProfile Metadata512K = new(512 * 1024, 512 * 1024, 32, 1_572_864);
    private static readonly RuntimeHttpResponseProfile Facts8M = new(8 * 1024 * 1024, 8 * 1024 * 1024, 32, 24 * 1024 * 1024);
    private static readonly RuntimeHttpResponseProfile LargeBody80M = new(80 * 1024 * 1024, 80_000_000, 64, 192 * 1024 * 1024);
    private HttpClient CreateHttpClient(Uri endpoint, OpenCodeSidecarConnectionCredentials? credentials)
    {
        var client = _httpClientFactory?.Invoke(endpoint)
            ?? OpenCodeSidecarConnectionSecurity.CreateNoRedirectHttpClient(endpoint);
        client.BaseAddress ??= endpoint;
        client.Timeout = Timeout.InfiniteTimeSpan;
        OpenCodeSidecarConnectionSecurity.ApplyAuthorization(client, credentials);
        client.DefaultRequestHeaders.Add("x-opencode-directory", Uri.EscapeDataString(_requestWorkspacePath));
        return client;
    }

    private async Task EnsureHealthyAsync(CancellationToken cancellationToken)
    {
        await ExecuteTransportAsync(cancellationToken, async operationToken =>
        {
            EnsureServerLeaseRunning();
            using var request = new HttpRequestMessage(HttpMethod.Get, "/global/health");
            using var response = await SendTransportRequestAsync(request, operationToken).ConfigureAwait(false);
            EnsureNoRedirect(_httpClient!, request, response);
            await EnsureSuccessAsync(response, operationToken).ConfigureAwait(false);
            return true;
        }).ConfigureAwait(false);
    }

    private void EnsureServerLeaseRunning()
    {
        if (_terminalRuntimeFailure is { } terminalFailure)
        {
            throw new InvalidOperationException(
                $"The OpenCode Runtime is terminally faulted and cannot perform further transport operations. {terminalFailure.Message}",
                terminalFailure);
        }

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
            await RefreshAllAsync(
                refreshKind | OpenCodeSessionChangeKind.Error,
                _disposeCts.Token,
                mutationLockAlreadyHeld: true).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (_disposeCts.IsCancellationRequested || cancellationToken.IsCancellationRequested)
        {
        }
    }

    private async Task SendAsync(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        await ExecuteTransportAsync(cancellationToken, async operationToken =>
        {
            EnsureServerLeaseRunning();
            using var request = new HttpRequestMessage(method, path)
            {
                Content = body is null ? null : JsonContent.Create(body),
            };
            AddStreamingDiagnosticCorrelationHeader(request, path);
            using var response = await SendTransportRequestAsync(request, operationToken).ConfigureAwait(false);
            EnsureNoRedirect(_httpClient!, request, response);
            await EnsureSuccessAsync(response, operationToken).ConfigureAwait(false);
            return true;
        }).ConfigureAwait(false);
    }

    private async Task<HttpStatusCode> SendAndReturnStatusAsync(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        return await ExecuteTransportAsync<HttpStatusCode>(cancellationToken, async operationToken =>
        {
            EnsureServerLeaseRunning();
            using var request = new HttpRequestMessage(method, path)
            {
                Content = body is null ? null : JsonContent.Create(body),
            };
            AddStreamingDiagnosticCorrelationHeader(request, path);
            using var response = await SendTransportRequestAsync(request, operationToken).ConfigureAwait(false);
            EnsureNoRedirect(_httpClient!, request, response);
            var statusCode = response.StatusCode;
            await EnsureSuccessAsync(response, operationToken).ConfigureAwait(false);
            return statusCode;
        }).ConfigureAwait(false);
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

    private async Task<bool> SendOptionalAsync(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        return await ExecuteTransportAsync(cancellationToken, async operationToken =>
        {
            EnsureServerLeaseRunning();
            using var request = new HttpRequestMessage(method, path)
            {
                Content = body is null ? null : JsonContent.Create(body),
            };
            using var response = await SendTransportRequestAsync(request, operationToken).ConfigureAwait(false);
            EnsureNoRedirect(_httpClient!, request, response);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return false;
            }

            await EnsureSuccessAsync(response, operationToken).ConfigureAwait(false);
            return true;
        }).ConfigureAwait(false);
    }

    private async Task<HttpStatusCode?> SendOptionalAndReturnStatusAsync(
        HttpMethod method,
        string path,
        object? body,
        CancellationToken cancellationToken)
    {
        return await ExecuteTransportAsync<HttpStatusCode?>(cancellationToken, async operationToken =>
        {
            EnsureServerLeaseRunning();
            using var request = new HttpRequestMessage(method, path)
            {
                Content = body is null ? null : JsonContent.Create(body),
            };
            using var response = await SendTransportRequestAsync(request, operationToken).ConfigureAwait(false);
            EnsureNoRedirect(_httpClient!, request, response);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            await EnsureSuccessAsync(response, operationToken).ConfigureAwait(false);
            return response.StatusCode;
        }).ConfigureAwait(false);
    }

    private async Task<JsonDocument> SendAndReadDocumentAsync(
        HttpMethod method,
        string path,
        object? body,
        CancellationToken cancellationToken)
    {
        return await ExecuteTransportAsync(cancellationToken, async operationToken =>
        {
            EnsureServerLeaseRunning();
            using var request = new HttpRequestMessage(method, path)
            {
                Content = body is null ? null : JsonContent.Create(body),
            };
            using var response = await SendTransportRequestAsync(request, operationToken).ConfigureAwait(false);
            EnsureNoRedirect(_httpClient!, request, response);
            await EnsureSuccessAsync(response, operationToken).ConfigureAwait(false);
            return await ReadBoundedDocumentAsync(response, ResolveResponseProfile(path), operationToken).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    private async Task<JsonDocument> SendAndReadBoundedDocumentAsync(
        HttpMethod method,
        string path,
        int maxBytes,
        object? body,
        CancellationToken cancellationToken)
    {
        return await ExecuteTransportAsync(cancellationToken, async operationToken =>
        {
            EnsureServerLeaseRunning();
            using var request = new HttpRequestMessage(method, path)
            {
                Content = body is null ? null : JsonContent.Create(body),
            };
            using var response = await SendTransportRequestAsync(request, operationToken).ConfigureAwait(false);
            EnsureNoRedirect(_httpClient!, request, response);
            await EnsureSuccessAsync(response, operationToken).ConfigureAwait(false);
            var selected = ResolveResponseProfile(path);
            return await ReadBoundedDocumentAsync(response, selected with { MaxBytes = Math.Min(selected.MaxBytes, maxBytes) }, operationToken).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    private async Task<JsonDocument?> SendAndReadOptionalBoundedDocumentAsync(
        HttpMethod method,
        string path,
        int maxBytes,
        CancellationToken cancellationToken)
    {
        return await SendAndReadOptionalBoundedDocumentAsync(method, path, maxBytes, null, cancellationToken).ConfigureAwait(false);
    }

    private async Task<JsonDocument?> SendAndReadOptionalBoundedDocumentAsync(
        HttpMethod method,
        string path,
        int maxBytes,
        object? body,
        CancellationToken cancellationToken)
    {
        return await ExecuteTransportAsync(cancellationToken, async operationToken =>
        {
            EnsureServerLeaseRunning();
            using var request = new HttpRequestMessage(method, path)
            {
                Content = body is null ? null : JsonContent.Create(body),
            };
            using var response = await SendTransportRequestAsync(request, operationToken).ConfigureAwait(false);
            EnsureNoRedirect(_httpClient!, request, response);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return null;
            }

            await EnsureSuccessAsync(response, operationToken).ConfigureAwait(false);
            var selected = ResolveResponseProfile(path);
            return await ReadBoundedDocumentAsync(response, selected with { MaxBytes = Math.Min(selected.MaxBytes, maxBytes) }, operationToken).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    private async Task<T> ExecuteTransportAsync<T>(
        CancellationToken callerCancellation,
        Func<CancellationToken, Task<T>> operation)
    {
        using var deadline = _acquisitionKind == OpenCodeRuntimeAcquisitionKind.ExternalEndpoint
            ? new CancellationTokenSource(ExternalEndpointTransportDeadline)
            : null;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            callerCancellation,
            _disposeCts.Token,
            _mutationAdmissionCts.Token,
            deadline?.Token ?? CancellationToken.None);
        try
        {
            return await operation(linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception) when (
            deadline?.IsCancellationRequested == true
            && !callerCancellation.IsCancellationRequested
            && Volatile.Read(ref _disposeStarted) == 0
            && !_disposeCts.IsCancellationRequested
            && !_mutationAdmissionCts.IsCancellationRequested)
        {
            throw new TimeoutException(
                $"The advanced OpenCode endpoint exceeded the {ExternalEndpointTransportDeadline.TotalSeconds:0} second response deadline.",
                exception);
        }
        catch (OperationCanceledException exception) when (
            _mutationAdmissionCts.IsCancellationRequested
            && !callerCancellation.IsCancellationRequested
            && Volatile.Read(ref _disposeStarted) == 0
            && !_disposeCts.IsCancellationRequested)
        {
            throw new InvalidOperationException(
                "The OpenCode Runtime crossed a terminal boundary while the transport operation was in flight.",
                _terminalRuntimeFailure ?? exception);
        }
    }

    private async Task<HttpResponseMessage> SendTransportRequestAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var terminalGeneration = Interlocked.Read(ref _terminalGeneration);
        var response = await _httpClient!
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        if (terminalGeneration != Interlocked.Read(ref _terminalGeneration))
        {
            response.Dispose();
            throw new InvalidOperationException("The OpenCode Runtime crossed a terminal boundary while the transport operation was in flight.", _terminalRuntimeFailure);
        }

        return response;
    }

    private static async Task<JsonDocument> ReadBoundedDocumentAsync(
        HttpResponseMessage response,
        RuntimeHttpResponseProfile profile,
        CancellationToken cancellationToken)
    {
        var mediaType = response.Content.Headers.ContentType?.MediaType;
        if (string.IsNullOrWhiteSpace(mediaType)
            || !(string.Equals(mediaType, "application/json", StringComparison.OrdinalIgnoreCase)
                 || mediaType.EndsWith("+json", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidDataException("OpenCode response did not use a JSON content type.");
        }

        var contentLength = response.Content.Headers.ContentLength;
        if (contentLength.HasValue && contentLength.Value > profile.MaxBytes)
        {
            throw new InvalidDataException("OpenCode response exceeds its safe route body limit.");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream(Math.Min(profile.MaxBytes, 64 * 1024));
        var chunk = new byte[64 * 1024];
        while (true)
        {
            var read = await stream.ReadAsync(chunk.AsMemory(), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            if (buffer.Length + read > profile.MaxBytes)
            {
                throw new InvalidDataException("OpenCode response exceeds its safe route body limit.");
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }

        var bytes = buffer.ToArray();
        try
        {
            var codeUnits = new UTF8Encoding(false, true).GetCharCount(bytes);
            if (codeUnits > profile.MaxCodeUnits
                || bytes.LongLength + (long)codeUnits * sizeof(char) > profile.MaxNormalizedBytes)
            {
                throw new InvalidDataException("OpenCode response exceeds its safe normalized-memory limit.");
            }

            ValidateResponseJsonComplexity(bytes, profile);
            var document = JsonDocument.Parse(bytes, new JsonDocumentOptions
            {
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow,
                MaxDepth = profile.MaxDepth,
            });
            ValidateNoDuplicateResponseJsonProperties(document.RootElement);
            return document;
        }
        catch (DecoderFallbackException ex)
        {
            throw new InvalidDataException("OpenCode response contains invalid UTF-8.", ex);
        }
    }

    private static void ValidateResponseJsonComplexity(ReadOnlySpan<byte> bytes, RuntimeHttpResponseProfile profile)
    {
        var maxTokens = profile == LargeBody80M ? 4_000_000 : 1_000_000;
        var maxPropertiesAndElements = profile == LargeBody80M ? 1_500_000 : 250_000;
        var reader = new Utf8JsonReader(bytes, new JsonReaderOptions { MaxDepth = profile.MaxDepth });
        var tokens = 0;
        var propertiesAndElements = 0;
        while (reader.Read())
        {
            tokens++;
            if (reader.TokenType is JsonTokenType.PropertyName
                or JsonTokenType.StartObject
                or JsonTokenType.StartArray)
            {
                propertiesAndElements++;
            }

            if (tokens > maxTokens || propertiesAndElements > maxPropertiesAndElements)
            {
                throw new InvalidDataException("OpenCode transcript JSON exceeds the safe complexity limit.");
            }
        }
    }

    private async Task<JsonDocument?> SendAndReadOptionalDocumentAsync(
        HttpMethod method,
        string path,
        object? body,
        CancellationToken cancellationToken)
    {
        return await SendAndReadOptionalDocumentAsync(_httpClient!, method, path, body, _sidecarCredentials, cancellationToken).ConfigureAwait(false);
    }

    private async Task<JsonDocument?> SendAndReadSelectedSidecarDocumentAsync(
        HttpClient httpClient,
        string path,
        OpenCodeSidecarConnectionCredentials? credentials,
        CancellationToken cancellationToken)
    {
        if (_serverLease is null)
        {
            throw new InvalidOperationException("Selected-sidecar document routes require a managed built-in lease.");
        }

        return await ExecuteTransportAsync(cancellationToken, async operationToken =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, operationToken).ConfigureAwait(false);
            EnsureNoRedirect(httpClient, request, response);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            await EnsureSuccessAsync(response, operationToken, credentials).ConfigureAwait(false);
            var mediaType = response.Content.Headers.ContentType?.MediaType;
            if (string.IsNullOrWhiteSpace(mediaType)
                || !(string.Equals(mediaType, "application/json", StringComparison.OrdinalIgnoreCase)
                     || mediaType.EndsWith("+json", StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidDataException("OpenCode response did not use a JSON content type.");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(operationToken).ConfigureAwait(false);
            var document = await JsonDocument.ParseAsync(
                stream,
                new JsonDocumentOptions
                {
                    AllowTrailingCommas = false,
                    CommentHandling = JsonCommentHandling.Disallow,
                },
                operationToken).ConfigureAwait(false);
            try
            {
                ValidateNoDuplicateResponseJsonProperties(document.RootElement);
                return document;
            }
            catch
            {
                document.Dispose();
                throw;
            }
        }).ConfigureAwait(false);
    }

    private async Task<JsonDocument?> SendAndReadOptionalDocumentAsync(
        HttpClient httpClient,
        HttpMethod method,
        string path,
        object? body,
        OpenCodeSidecarConnectionCredentials? credentials,
        CancellationToken cancellationToken)
    {
        return await ExecuteTransportAsync(cancellationToken, async operationToken =>
        {
            if (ReferenceEquals(httpClient, _httpClient))
            {
                EnsureServerLeaseRunning();
            }

            using var request = new HttpRequestMessage(method, path)
            {
                Content = body is null ? null : JsonContent.Create(body),
            };
            using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, operationToken).ConfigureAwait(false);
            EnsureNoRedirect(httpClient, request, response);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            await EnsureSuccessAsync(response, operationToken, credentials).ConfigureAwait(false);

            return await ReadBoundedDocumentAsync(response, ResolveResponseProfile(path), operationToken).ConfigureAwait(false);
        }).ConfigureAwait(false);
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

        var rawBody = await ReadBoundedTextAsync(response.Content, TransportErrorBodyLimitBytes, cancellationToken).ConfigureAwait(false);
        var body = OpenCodeSidecarConnectionSecurity.RedactSensitiveText(rawBody, credentials) ?? rawBody ?? string.Empty;
        if (body.Length > TransportPublicErrorLimitCharacters)
        {
            body = body[..TransportPublicErrorLimitCharacters];
        }
        throw new InvalidOperationException(
            string.Format(
                CultureInfo.InvariantCulture,
                "OpenCode request failed with status {0}: {1}",
                (int)response.StatusCode,
                body));
    }

    private static async Task<string> ReadBoundedTextAsync(
        HttpContent content,
        int maxBytes,
        CancellationToken cancellationToken)
    {
        var contentLength = content.Headers.ContentLength;
        if (contentLength.HasValue && contentLength.Value > maxBytes)
        {
            return "Response body exceeded the safe error-detail limit.";
        }

        await using var stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream(Math.Min(maxBytes, 8 * 1024));
        var chunk = new byte[8 * 1024];
        while (true)
        {
            var read = await stream.ReadAsync(chunk.AsMemory(), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            if (buffer.Length + read > maxBytes)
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

    private static RuntimeHttpResponseProfile ResolveResponseProfile(string path)
    {
        var route = path.Split('?', 2)[0];
        if (route is "/debug/stream-diagnostics" or "/permission" or "/question"
            || route.Contains("/context/stage", StringComparison.Ordinal)
            || route.Contains("/todo", StringComparison.Ordinal)
            || route.StartsWith("/find/file", StringComparison.Ordinal))
        {
            return Metadata512K;
        }

        if (route.Contains("/transcript_window", StringComparison.Ordinal)
            || route.Contains("/compacted_range", StringComparison.Ordinal)
            || route.EndsWith("/message", StringComparison.Ordinal) && string.Equals(path, route, StringComparison.Ordinal))
        {
            return LargeBody80M;
        }

        return Facts8M;
    }

    private static void EnsureNoRedirect(HttpClient client, HttpRequestMessage request, HttpResponseMessage response)
    {
        var requested = request.RequestUri
            ?? throw new InvalidOperationException("OpenCode request did not contain a request URI.");
        var expected = requested.IsAbsoluteUri
            ? requested
            : new Uri(client.BaseAddress ?? throw new InvalidOperationException("OpenCode HTTP client has no base address."), requested);
        try
        {
            OpenCodeSidecarConnectionSecurity.EnsureExactResponseUri(expected, response);
        }
        catch (InvalidOperationException ex)
        {
            throw new InvalidOperationException("OpenCode request redirected unexpectedly.", ex);
        }
    }

    private static void ValidateNoDuplicateResponseJsonProperties(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
            {
                var names = new HashSet<string>(StringComparer.Ordinal);
                foreach (var property in element.EnumerateObject())
                {
                    if (!names.Add(property.Name))
                    {
                        throw new InvalidDataException($"OpenCode response contains duplicate JSON property '{property.Name}'.");
                    }

                    ValidateNoDuplicateResponseJsonProperties(property.Value);
                }

                break;
            }
            case JsonValueKind.Array:
            {
                foreach (var item in element.EnumerateArray())
                {
                    ValidateNoDuplicateResponseJsonProperties(item);
                }

                break;
            }
        }
    }

    private sealed record RuntimeHttpResponseProfile(
        int MaxBytes,
        int MaxCodeUnits,
        int MaxDepth,
        int MaxNormalizedBytes);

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
