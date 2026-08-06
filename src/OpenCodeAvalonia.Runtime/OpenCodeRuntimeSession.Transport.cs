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
    private const int SingleMessageBodyLimitBytes = 80 * 1024 * 1024;
    private static readonly TimeSpan TransportDeadline = TimeSpan.FromSeconds(30);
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
        RuntimeEventWriteAdmission writeAdmission,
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
                requiredPromptMessageId: terminalPromptMessageId,
                expectedEventSessionId: writeAdmission.SessionId,
                connectionOwnership: writeAdmission.ConnectionOwnership,
                responseWriteAdmission: writeAdmission).ConfigureAwait(false);
        }
        else
        {
            var commit = await MutatePublicStateAsync(
                () =>
                {
                    EnsureEventWriteResponseOwnership(writeAdmission);
                    LastError = errorText;
                    return true;
                },
                cancellationToken).ConfigureAwait(false);
            EnsureEventWriteResponseOwnership(writeAdmission);
            PublishCommittedProjectionChange(
                commit.ChangeKind,
                writeAdmission.ConnectionOwnership,
                writeAdmission.SessionId);
        }

    }

    private async Task SendAsync(
        HttpMethod method,
        string path,
        object? body,
        RuntimeEventWriteAdmission writeAdmission,
        CancellationToken cancellationToken)
    {
        await ExecuteTransportAsync(cancellationToken, async operationToken =>
        {
            EnsureServerLeaseRunning();
            using var request = new HttpRequestMessage(method, path)
            {
                Content = body is null ? null : JsonContent.Create(body),
            };
            using var response = await SendTransportRequestAsync(request, operationToken, writeAdmission).ConfigureAwait(false);
            EnsureNoRedirect(_httpClient!, request, response, writeAdmission);
            await EnsureSuccessAsync(response, operationToken, _sidecarCredentials, writeAdmission).ConfigureAwait(false);
            EnsureEventWriteResponseOwnership(writeAdmission);
            return true;
        }).ConfigureAwait(false);
    }

    private void StartCompactRequest(
        HttpMethod method,
        string path,
        object? body,
        RuntimeEventWriteAdmission writeAdmission,
        CancellationToken callerCancellation)
    {
        CancellationToken observerAdmission;
        lock (_compactRequestObserverSync)
        {
            if (_compactRequestObserverAdmissionClosed)
            {
                throw new InvalidOperationException("The OpenCode Runtime is retiring Compact request observation.");
            }

            observerAdmission = _compactRequestObserverAdmissionCts.Token;
        }

        var deadline = new CancellationTokenSource(TransportDeadline, _timeProvider);
        CancellationTokenSource? lifetime = null;
        HttpRequestMessage? request = null;
        try
        {
            lifetime = CancellationTokenSource.CreateLinkedTokenSource(
                callerCancellation,
                _disposeCts.Token,
                _mutationAdmissionCts.Token,
                observerAdmission,
                deadline.Token);
            EnsureServerLeaseRunning();
            request = new HttpRequestMessage(method, path)
            {
                Content = body is null ? null : JsonContent.Create(body),
            };

            Task<HttpResponseMessage> responseTask;
            lock (_eventLoopSync)
            {
                EnsureCurrentEventWritePermitLocked(writeAdmission.SessionId, writeAdmission.ConnectionOwnership);
                responseTask = _httpClient!.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    lifetime.Token);
            }

            var observer = ObserveCompactRequestAsync(
                responseTask,
                request,
                deadline,
                lifetime,
                observerAdmission,
                writeAdmission);
            request = null;
            lifetime = null;
            RegisterCompactRequestObserver(observer);
        }
        finally
        {
            request?.Dispose();
            lifetime?.Dispose();
            if (request is not null || lifetime is not null)
            {
                deadline.Dispose();
            }
        }
    }

    private async Task ObserveCompactRequestAsync(
        Task<HttpResponseMessage> responseTask,
        HttpRequestMessage request,
        CancellationTokenSource deadline,
        CancellationTokenSource lifetime,
        CancellationToken observerAdmission,
        RuntimeEventWriteAdmission writeAdmission)
    {
        HttpResponseMessage? response = null;
        try
        {
            response = await responseTask.ConfigureAwait(false);
            var statusCode = response.StatusCode;
            if ((int)statusCode is >= 200 and <= 299)
            {
                return;
            }

            string? body = null;
            try
            {
                body = await ReadBoundedTextAsync(
                    response.Content,
                    TransportErrorBodyLimitBytes,
                    lifetime.Token).ConfigureAwait(false);
            }
            catch
            {
                // The status is authoritative even when the optional error body is lost.
            }

            var errorText = CreateCompactRequestErrorText(statusCode, body);
            await PublishCompactRequestErrorAsync(
                errorText,
                writeAdmission,
                observerAdmission).ConfigureAwait(false);
        }
        catch
        {
            // No response status is outcome-unknown. Persisted facts and SSE remain authoritative.
        }
        finally
        {
            response?.Dispose();
            request.Dispose();
            lifetime.Dispose();
            deadline.Dispose();
        }
    }

    private string CreateCompactRequestErrorText(HttpStatusCode statusCode, string? body)
    {
        var sanitizedBody = OpenCodeSidecarConnectionSecurity.RedactSensitiveText(body, _sidecarCredentials)?.Trim();
        if (!string.IsNullOrEmpty(sanitizedBody) && sanitizedBody.Length > TransportPublicErrorLimitCharacters)
        {
            sanitizedBody = sanitizedBody[..TransportPublicErrorLimitCharacters];
        }

        return string.IsNullOrEmpty(sanitizedBody)
            ? string.Format(
                CultureInfo.InvariantCulture,
                "OpenCode request failed with status {0}.",
                (int)statusCode)
            : string.Format(
                CultureInfo.InvariantCulture,
                "OpenCode request failed with status {0}: {1}",
                (int)statusCode,
                sanitizedBody);
    }

    private async Task PublishCompactRequestErrorAsync(
        string errorText,
        RuntimeEventWriteAdmission writeAdmission,
        CancellationToken observerAdmission)
    {
        await _eventApplicationLock.WaitAsync(observerAdmission).ConfigureAwait(false);
        try
        {
            await _stateLock.WaitAsync(observerAdmission).ConfigureAwait(false);
            try
            {
                lock (_eventLoopSync)
                {
                    EnsureCurrentEventWritePermitLocked(writeAdmission.SessionId, writeAdmission.ConnectionOwnership);
                    LastError = NormalizeRuntimeOwnedErrorText(errorText);
                }
            }
            finally
            {
                _stateLock.Release();
            }

            NotifyChanged(
                OpenCodeSessionChangeKind.Error,
                writeAdmission.SessionId,
                writeAdmission.ConnectionOwnership);
        }
        finally
        {
            _eventApplicationLock.Release();
        }
    }

    private void RegisterCompactRequestObserver(Task observer)
    {
        lock (_compactRequestObserverSync)
        {
            _compactRequestObserverDrain = Task.WhenAll(_compactRequestObserverDrain, observer);
        }
    }

    // The caller owns _eventApplicationLock so request-error mutation plus notification
    // either completes before retirement or observes the closed admission.
    private CompactRequestObserverRetirement RetireCompactRequestObservers()
    {
        CancellationTokenSource admission;
        Task drain;
        lock (_compactRequestObserverSync)
        {
            _compactRequestObserverAdmissionClosed = true;
            admission = _compactRequestObserverAdmissionCts;
            drain = _compactRequestObserverDrain;
        }

        try
        {
            admission.Cancel();
        }
        catch
        {
        }
        return new CompactRequestObserverRetirement(admission, drain);
    }

    private void ReplaceCompactRequestObservers(CompactRequestObserverRetirement retirement)
    {
        lock (_compactRequestObserverSync)
        {
            if (!ReferenceEquals(_compactRequestObserverAdmissionCts, retirement.Admission))
            {
                throw new InvalidOperationException("Compact request observer ownership changed during a session transition.");
            }

            // Keep retired observers in the aggregate drain so a concurrent disposal
            // cannot tear down transport while an earlier generation is still settling.
            // New observers still receive only the replacement generation token.
            _compactRequestObserverDrain = retirement.Drain;
            _compactRequestObserverAdmissionCts = new CancellationTokenSource();
            _compactRequestObserverAdmissionClosed = Volatile.Read(ref _disposeStarted) != 0;
        }
    }

    private static async Task DrainCompactRequestObserversAsync(CompactRequestObserverRetirement retirement)
    {
        try
        {
            await retirement.Drain.ConfigureAwait(false);
        }
        catch
        {
        }
        finally
        {
            retirement.Admission.Dispose();
        }
    }

    private sealed record CompactRequestObserverRetirement(CancellationTokenSource Admission, Task Drain);

    private async Task<HttpStatusCode> SendAndReturnStatusAsync(
        HttpMethod method,
        string path,
        object? body,
        RuntimeEventWriteAdmission writeAdmission,
        StagedOperationReceipt dispatchReceipt,
        CancellationToken cancellationToken)
    {
        var serializedBody = SerializeRequestBody(body);
        return await ExecuteTransportAsync<HttpStatusCode>(cancellationToken, async operationToken =>
        {
            EnsureServerLeaseRunning();
            using var request = new HttpRequestMessage(method, path)
            {
                Content = CreateSerializedJsonContent(serializedBody),
            };
            using var response = await SendTransportRequestAsync(request, operationToken, writeAdmission, dispatchReceipt).ConfigureAwait(false);
            EnsureNoRedirect(_httpClient!, request, response, writeAdmission);
            var statusCode = response.StatusCode;
            await EnsureSuccessAsync(response, operationToken, _sidecarCredentials, writeAdmission).ConfigureAwait(false);
            await EnsureBodylessCommitResponseAsync(response, writeAdmission, operationToken).ConfigureAwait(false);
            EnsureEventWriteResponseOwnership(writeAdmission);
            return statusCode;
        }).ConfigureAwait(false);
    }

    private async Task<JsonDocument> SendAndReadDocumentAsync(
        HttpMethod method,
        string path,
        object? body,
        CancellationToken cancellationToken)
    {
        return await SendAndReadDocumentCoreAsync(
            method,
            path,
            body,
            writeAdmission: null,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private async Task<JsonDocument> SendAndReadDocumentAsync(
        HttpMethod method,
        string path,
        object? body,
        RuntimeEventWriteAdmission writeAdmission,
        CancellationToken cancellationToken)
    {
        return await SendAndReadDocumentCoreAsync(method, path, body, writeAdmission, cancellationToken).ConfigureAwait(false);
    }

    private async Task<JsonDocument> SendAndReadDocumentCoreAsync(
        HttpMethod method,
        string path,
        object? body,
        RuntimeEventWriteAdmission? writeAdmission,
        CancellationToken cancellationToken)
    {
        return await ExecuteTransportAsync(cancellationToken, async operationToken =>
        {
            EnsureServerLeaseRunning();
            using var request = new HttpRequestMessage(method, path)
            {
                Content = body is null ? null : JsonContent.Create(body),
            };
            using var response = await SendTransportRequestAsync(request, operationToken, writeAdmission).ConfigureAwait(false);
            EnsureNoRedirect(_httpClient!, request, response, writeAdmission);
            await EnsureSuccessAsync(response, operationToken, writeAdmission).ConfigureAwait(false);
            var document = await ReadBoundedDocumentAsync(
                response,
                ResolveResponseProfile(path),
                writeAdmission,
                operationToken).ConfigureAwait(false);
            try
            {
                EnsureEventWriteResponseOwnership(writeAdmission);
                return document;
            }
            catch
            {
                document.Dispose();
                throw;
            }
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
        object? body,
        RuntimeEventWriteAdmission writeAdmission,
        CancellationToken cancellationToken)
    {
        return await ExecuteTransportAsync(cancellationToken, async operationToken =>
        {
            EnsureServerLeaseRunning();
            using var request = new HttpRequestMessage(method, path)
            {
                Content = body is null ? null : JsonContent.Create(body),
            };
            using var response = await SendTransportRequestAsync(
                request,
                operationToken,
                writeAdmission).ConfigureAwait(false);
            EnsureNoRedirect(_httpClient!, request, response, writeAdmission);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                EnsureEventWriteResponseOwnership(writeAdmission);
                return null;
            }

            await EnsureSuccessAsync(response, operationToken, writeAdmission).ConfigureAwait(false);
            var selected = ResolveResponseProfile(path);
            var document = await ReadBoundedDocumentAsync(
                response,
                selected with { MaxBytes = Math.Min(selected.MaxBytes, maxBytes) },
                writeAdmission,
                operationToken).ConfigureAwait(false);
            try
            {
                EnsureEventWriteResponseOwnership(writeAdmission);
                return document;
            }
            catch
            {
                document.Dispose();
                throw;
            }
        }).ConfigureAwait(false);
    }

    private async Task<T> ExecuteTransportAsync<T>(
        CancellationToken callerCancellation,
        Func<CancellationToken, Task<T>> operation)
    {
        using var deadline = new CancellationTokenSource(TransportDeadline);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            callerCancellation,
            _disposeCts.Token,
            _mutationAdmissionCts.Token,
            deadline.Token);
        try
        {
            return await operation(linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception) when (
            deadline.IsCancellationRequested
            && !callerCancellation.IsCancellationRequested
            && Volatile.Read(ref _disposeStarted) == 0
            && !_disposeCts.IsCancellationRequested
            && !_mutationAdmissionCts.IsCancellationRequested)
        {
            throw new TimeoutException(
                $"OpenCode transport exceeded the {TransportDeadline.TotalSeconds:0} second response deadline.",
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
        CancellationToken cancellationToken,
        RuntimeEventWriteAdmission? writeAdmission = null,
        StagedOperationReceipt? dispatchReceipt = null)
    {
        var path = request.RequestUri?.OriginalString ?? string.Empty;
        Task<HttpResponseMessage> responseTask;
        long terminalGeneration;
        if (writeAdmission is { } admission)
        {
            lock (_eventLoopSync)
            {
                EnsureCurrentEventWritePermitLocked(admission.SessionId, admission.ConnectionOwnership);
                terminalGeneration = Interlocked.Read(ref _terminalGeneration);
                responseTask = _httpClient!.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken);
                dispatchReceipt?.MarkDispatched();
            }
        }
        else
        {
            EnsureTransportRequestDoesNotRequireConnectionOwnership(request.Method, path);
            terminalGeneration = Interlocked.Read(ref _terminalGeneration);
            responseTask = _httpClient!.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            dispatchReceipt?.MarkDispatched();
        }
        var response = await responseTask.ConfigureAwait(false);
        try
        {
            if (terminalGeneration != Interlocked.Read(ref _terminalGeneration))
            {
                throw new InvalidOperationException("The OpenCode Runtime crossed a terminal boundary while the transport operation was in flight.", _terminalRuntimeFailure);
            }
            EnsureEventWriteResponseOwnership(writeAdmission);
        }
        catch
        {
            response.Dispose();
            throw;
        }

        return response;
    }

    private static void EnsureTransportRequestDoesNotRequireConnectionOwnership(HttpMethod method, string path)
    {
        var route = path.Split('?', 2)[0];
        if (method == HttpMethod.Get
            || method == HttpMethod.Head
            || method == HttpMethod.Options
            || method == HttpMethod.Post && string.Equals(route, "/session", StringComparison.Ordinal))
        {
            return;
        }

        throw new InvalidOperationException("Active-session mutations require an explicit event-connection write admission.");
    }

    private void EnsureEventWriteResponseOwnership(RuntimeEventWriteAdmission? writeAdmission)
    {
        if (writeAdmission is { } admission)
        {
            lock (_eventLoopSync)
            {
                EnsureCurrentEventWritePermitLocked(admission.SessionId, admission.ConnectionOwnership);
            }
        }
    }

    private void EnsureCommittedChangeOwnership(RuntimeEventWriteAdmission admission)
    {
        lock (_eventLoopSync)
        {
            if (!string.Equals(SessionId, admission.SessionId, StringComparison.Ordinal)
                || admission.ConnectionOwnership.EventLoopGeneration != _eventLoopGeneration)
            {
                throw new InvalidOperationException(
                    "The committed OpenCode state change belongs to a retired session generation.");
            }
        }
    }

    private async Task EnsureBodylessCommitResponseAsync(
        HttpResponseMessage response,
        RuntimeEventWriteAdmission writeAdmission,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var content = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            var probe = new byte[1];
            if (await content.ReadAsync(probe.AsMemory(), cancellationToken).ConfigureAwait(false) != 0)
            {
                throw new InvalidDataException("OpenCode bodyless commit response unexpectedly contained a response body.");
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            EnsureEventWriteResponseOwnership(writeAdmission);
            throw;
        }
    }

    private async Task<JsonDocument> ReadBoundedDocumentAsync(
        HttpResponseMessage response,
        RuntimeHttpResponseProfile profile,
        RuntimeEventWriteAdmission? writeAdmission,
        CancellationToken cancellationToken)
    {
        try
        {
            return await ReadBoundedDocumentAsync(response, profile, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            EnsureEventWriteResponseOwnership(writeAdmission);
            throw;
        }
    }

    private static async Task<JsonDocument> ReadBoundedDocumentAsync(
        HttpResponseMessage response,
        RuntimeHttpResponseProfile profile,
        CancellationToken cancellationToken)
    {
        EnsureJsonResponseContentType(response);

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
            return ValidateResponseDocument(document);
        }
        catch (DecoderFallbackException ex)
        {
            throw new InvalidDataException("OpenCode response contains invalid UTF-8.", ex);
        }
    }

    private static async Task<JsonDocument> ReadCompleteSelectedSidecarTranscriptDocumentAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        EnsureJsonResponseContentType(response);
        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _ = new UTF8Encoding(false, true).GetCharCount(bytes);
            var document = JsonDocument.Parse(
                bytes.AsMemory(),
                new JsonDocumentOptions
                {
                    AllowTrailingCommas = false,
                    CommentHandling = JsonCommentHandling.Disallow,
                    MaxDepth = int.MaxValue,
                });
            return ValidateResponseDocument(document);
        }
        catch (DecoderFallbackException ex)
        {
            throw new InvalidDataException("OpenCode response contains invalid UTF-8.", ex);
        }
    }

    private static void EnsureJsonResponseContentType(HttpResponseMessage response)
    {
        var mediaType = response.Content.Headers.ContentType?.MediaType;
        if (string.IsNullOrWhiteSpace(mediaType)
            || !(string.Equals(mediaType, "application/json", StringComparison.OrdinalIgnoreCase)
                 || mediaType.EndsWith("+json", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidDataException("OpenCode response did not use a JSON content type.");
        }
    }

    private static JsonDocument ValidateResponseDocument(JsonDocument document)
    {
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
        return await SendAndReadOptionalDocumentAsync(
            _httpClient!,
            method,
            path,
            body,
            _sidecarCredentials,
            writeAdmission: null,
            dispatchReceipt: null,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private async Task<JsonDocument?> SendAndReadOptionalDocumentAsync(
        HttpMethod method,
        string path,
        object? body,
        RuntimeEventWriteAdmission writeAdmission,
        CancellationToken cancellationToken)
    {
        return await SendAndReadOptionalDocumentAsync(
            _httpClient!,
            method,
            path,
            body,
            _sidecarCredentials,
            writeAdmission,
            dispatchReceipt: null,
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<JsonDocument?> SendAndReadOptionalDocumentAsync(
        HttpMethod method,
        string path,
        object? body,
        RuntimeEventWriteAdmission writeAdmission,
        StagedOperationReceipt dispatchReceipt,
        CancellationToken cancellationToken)
    {
        return await SendAndReadOptionalDocumentAsync(
            _httpClient!,
            method,
            path,
            body,
            _sidecarCredentials,
            writeAdmission,
            dispatchReceipt,
            cancellationToken).ConfigureAwait(false);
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

        EnsureServerLeaseRunning();
        return await SendAndReadOptionalDocumentAsync(
            httpClient,
            HttpMethod.Get,
            path,
            null,
            credentials,
            writeAdmission: null,
            dispatchReceipt: null,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private async Task<JsonDocument?> SendAndReadOptionalDocumentAsync(
        HttpClient httpClient,
        HttpMethod method,
        string path,
        object? body,
        OpenCodeSidecarConnectionCredentials? credentials,
        RuntimeEventWriteAdmission? writeAdmission,
        StagedOperationReceipt? dispatchReceipt,
        CancellationToken cancellationToken)
    {
        var serializedBody = SerializeRequestBody(body);
        return await ExecuteTransportAsync(cancellationToken, async operationToken =>
        {
            if (ReferenceEquals(httpClient, _httpClient))
            {
                EnsureServerLeaseRunning();
            }

            using var request = new HttpRequestMessage(method, path)
            {
                Content = CreateSerializedJsonContent(serializedBody),
            };
            using var response = ReferenceEquals(httpClient, _httpClient)
                ? await SendTransportRequestAsync(request, operationToken, writeAdmission, dispatchReceipt).ConfigureAwait(false)
                : await SendUnownedExternalTransportRequestAsync(httpClient, request, operationToken).ConfigureAwait(false);
            EnsureNoRedirect(httpClient, request, response, writeAdmission);
            if (response.StatusCode == HttpStatusCode.NotFound && dispatchReceipt is null)
            {
                EnsureEventWriteResponseOwnership(writeAdmission);
                return null;
            }

            await EnsureSuccessAsync(response, operationToken, credentials, writeAdmission).ConfigureAwait(false);

            var document = await ReadBoundedDocumentAsync(
                response,
                ResolveResponseProfile(path),
                writeAdmission,
                operationToken).ConfigureAwait(false);
            try
            {
                EnsureEventWriteResponseOwnership(writeAdmission);
                return document;
            }
            catch
            {
                document.Dispose();
                throw;
            }
        }).ConfigureAwait(false);
    }

    private static byte[]? SerializeRequestBody(object? body) =>
        body is null ? null : JsonSerializer.SerializeToUtf8Bytes(body);

    private static HttpContent? CreateSerializedJsonContent(byte[]? body)
    {
        if (body is null) return null;
        var content = new ByteArrayContent(body);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
        return content;
    }

    private static async Task<HttpResponseMessage> SendUnownedExternalTransportRequestAsync(
        HttpClient httpClient,
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var path = request.RequestUri?.OriginalString ?? string.Empty;
        EnsureTransportRequestDoesNotRequireConnectionOwnership(request.Method, path);
        return await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
    }

    private async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await EnsureSuccessAsync(response, cancellationToken, _sidecarCredentials, writeAdmission: null).ConfigureAwait(false);
    }

    private async Task EnsureSuccessAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken,
        RuntimeEventWriteAdmission? writeAdmission)
    {
        await EnsureSuccessAsync(response, cancellationToken, _sidecarCredentials, writeAdmission).ConfigureAwait(false);
    }

    private async Task EnsureSuccessAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken,
        OpenCodeSidecarConnectionCredentials? credentials,
        RuntimeEventWriteAdmission? writeAdmission)
    {
        try
        {
            await EnsureSuccessCoreAsync(response, cancellationToken, credentials).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            EnsureEventWriteResponseOwnership(writeAdmission);
            throw;
        }
    }

    private static async Task EnsureSuccessCoreAsync(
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
        var message = string.Format(
                CultureInfo.InvariantCulture,
                "OpenCode request failed with status {0}: {1}",
                (int)response.StatusCode,
                body);
        throw new InvalidOperationException(
            message,
            new HttpRequestException(message, null, response.StatusCode));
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
        if (route is "/permission" or "/question"
            || route.Contains("/context/stage", StringComparison.Ordinal)
            || route.Contains("/todo", StringComparison.Ordinal)
            || route.StartsWith("/find/file", StringComparison.Ordinal))
        {
            return Metadata512K;
        }

        if (route.EndsWith("/message", StringComparison.Ordinal) && string.Equals(path, route, StringComparison.Ordinal))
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

    private void EnsureNoRedirect(
        HttpClient client,
        HttpRequestMessage request,
        HttpResponseMessage response,
        RuntimeEventWriteAdmission? writeAdmission)
    {
        try
        {
            EnsureNoRedirect(client, request, response);
        }
        catch
        {
            EnsureEventWriteResponseOwnership(writeAdmission);
            throw;
        }
    }

    private static void ValidateNoDuplicateResponseJsonProperties(JsonElement element)
    {
        var ancestors = new Stack<ResponseJsonContainerEnumerator>();
        while (true)
        {
            ResponseJsonContainerEnumerator children;
            if (element.ValueKind == JsonValueKind.Object)
            {
                var names = new HashSet<string>(StringComparer.Ordinal);
                foreach (var property in element.EnumerateObject())
                {
                    if (!names.Add(property.Name))
                    {
                        throw new InvalidDataException($"OpenCode response contains duplicate JSON property '{property.Name}'.");
                    }
                }

                children = new ResponseJsonContainerEnumerator(element.EnumerateObject());
            }
            else if (element.ValueKind == JsonValueKind.Array)
            {
                children = new ResponseJsonContainerEnumerator(element.EnumerateArray());
            }
            else
            {
                children = default;
            }

            if (children.MoveNext(out var child))
            {
                ancestors.Push(children);
                element = child;
                continue;
            }

            while (ancestors.TryPop(out var ancestor))
            {
                if (ancestor.MoveNext(out child))
                {
                    ancestors.Push(ancestor);
                    element = child;
                    break;
                }
            }

            if (ancestors.Count == 0)
            {
                return;
            }
        }
    }

    private struct ResponseJsonContainerEnumerator
    {
        private JsonElement.ObjectEnumerator _objectEnumerator;
        private JsonElement.ArrayEnumerator _arrayEnumerator;
        private readonly bool _isObject;
        private readonly bool _hasValue;

        internal ResponseJsonContainerEnumerator(JsonElement.ObjectEnumerator objectEnumerator)
        {
            _objectEnumerator = objectEnumerator;
            _arrayEnumerator = default;
            _isObject = true;
            _hasValue = true;
        }

        internal ResponseJsonContainerEnumerator(JsonElement.ArrayEnumerator arrayEnumerator)
        {
            _objectEnumerator = default;
            _arrayEnumerator = arrayEnumerator;
            _isObject = false;
            _hasValue = true;
        }

        internal bool MoveNext(out JsonElement child)
        {
            if (_hasValue && _isObject && _objectEnumerator.MoveNext())
            {
                child = _objectEnumerator.Current.Value;
                return true;
            }

            if (_hasValue && !_isObject && _arrayEnumerator.MoveNext())
            {
                child = _arrayEnumerator.Current;
                return true;
            }

            child = default;
            return false;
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
        string? error)
    {
        var entry = new OpenCodeRuntimeDiagnosticRefresh(
            Interlocked.Increment(ref _diagnosticSequence),
            DateTimeOffset.UtcNow,
            NormalizeDiagnosticMetadata(phase) ?? string.Empty,
            NormalizeDiagnosticMetadata(requestedKind.ToString()) ?? string.Empty,
            messagesBefore,
            messagesAfter,
            NormalizeDiagnosticMetadata(RedactSensitiveTransportText(error), MaxDiagnosticErrorChars));
        lock (_diagnosticSync)
        {
            _diagnosticRefreshes.Enqueue(entry);
            while (_diagnosticRefreshes.Count > MaxDiagnosticRefreshes)
            {
                _diagnosticRefreshes.Dequeue();
            }
        }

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
