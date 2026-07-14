using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

namespace OpenCodeAvalonia.Runtime;

internal sealed class OpenCodeGlobalEventHub : IAsyncDisposable
{
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(1);
    private readonly object _sync = new();
    private readonly Uri _endpoint;
    private readonly string? _requestDirectory;
    private readonly Func<Uri, HttpClient>? _httpClientFactory;
    private readonly OpenCodeSidecarConnectionCredentials? _credentials;
    private readonly OpenCodeWorkspaceIdentityComparer _workspaceIdentityComparer;
    private readonly Func<bool>? _isEndpointRunning;
    private readonly Dictionary<string, List<Subscriber>> _subscribersBySessionId = new(StringComparer.Ordinal);
    private readonly CancellationTokenSource _disposeCts = new();
    private Task? _streamTask;
    private TaskCompletionSource? _startup;
    private bool _disposed;

    public OpenCodeGlobalEventHub(
        Uri endpoint,
        Func<Uri, HttpClient>? httpClientFactory = null,
        OpenCodeSidecarConnectionCredentials? credentials = null,
        OpenCodeWorkspaceIdentityComparer? workspaceIdentityComparer = null,
        Func<bool>? isEndpointRunning = null)
    {
        _endpoint = endpoint;
        _httpClientFactory = httpClientFactory;
        _credentials = credentials;
        _workspaceIdentityComparer = workspaceIdentityComparer ?? OpenCodeWorkspaceIdentityComparer.Default;
        _isEndpointRunning = isEndpointRunning;
    }

    public OpenCodeGlobalEventHub(
        Uri endpoint,
        string requestDirectory,
        Func<Uri, HttpClient>? httpClientFactory = null,
        OpenCodeSidecarConnectionCredentials? credentials = null,
        OpenCodeWorkspaceIdentityComparer? workspaceIdentityComparer = null,
        Func<bool>? isEndpointRunning = null)
        : this(endpoint, httpClientFactory, credentials, workspaceIdentityComparer, isEndpointRunning)
    {
        _requestDirectory = NormalizeRequestDirectory(requestDirectory);
    }

    public DateTimeOffset? LastHeartbeatUtc { get; private set; }

    public event Action<OpenCodeGlobalEventHubDiagnosticEvent>? DiagnosticRecorded;

    public async Task<OpenCodeGlobalEventSubscription> SubscribeAsync(
        string normalizedDirectory,
        string sessionId,
        Func<OpenCodeGlobalEventDelivery, CancellationToken, Task> handler,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(normalizedDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentNullException.ThrowIfNull(handler);
        cancellationToken.ThrowIfCancellationRequested();

        var subscriberDirectory = NormalizeRequestDirectory(normalizedDirectory);
        Subscriber subscriber;
        OpenCodeGlobalEventSubscription subscription;
        Task startupTask;
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            subscriber = new Subscriber(subscriberDirectory, sessionId, handler, _disposeCts.Token);
            subscription = new OpenCodeGlobalEventSubscription(() => UnsubscribeAsync(subscriber));
            subscriber.Subscription = subscription;
            if (!_subscribersBySessionId.TryGetValue(sessionId, out var subscribers))
            {
                subscribers = [];
                _subscribersBySessionId[sessionId] = subscribers;
            }

            subscribers.Add(subscriber);
            startupTask = EnsureStartedLocked();
        }

        try
        {
            await startupTask.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await UnsubscribeAsync(subscriber).ConfigureAwait(false);
            throw;
        }

        return subscription;
    }

    public async ValueTask DisposeAsync()
    {
        Task? streamTask;
        Subscriber[] subscribers;
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            subscribers = _subscribersBySessionId.Values.SelectMany(static group => group).ToArray();
            _subscribersBySessionId.Clear();
            _disposeCts.Cancel();
            _startup?.TrySetCanceled(_disposeCts.Token);
            streamTask = _streamTask;
        }

        foreach (var subscriber in subscribers)
        {
            subscriber.Stop();
        }

        if (subscribers.Length > 0)
        {
            await Task.WhenAll(subscribers.Select(static subscriber => subscriber.Completion)).ConfigureAwait(false);
        }

        if (streamTask is not null)
        {
            try
            {
                await streamTask.ConfigureAwait(false);
            }
            catch
            {
            }
        }

        _disposeCts.Dispose();
    }

    private Task EnsureStartedLocked()
    {
        if (_streamTask is { IsCompleted: false } && _startup is not null)
        {
            return _startup.Task;
        }

        _startup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _streamTask = Task.Run(() => RunStreamLoopAsync(_startup, _disposeCts.Token), _disposeCts.Token);
        return _startup.Task;
    }

    private async ValueTask UnsubscribeAsync(Subscriber subscriber)
    {
        lock (_sync)
        {
            subscriber.IsDisposed = true;
            if (_subscribersBySessionId.TryGetValue(subscriber.SessionId, out var subscribers))
            {
                subscribers.Remove(subscriber);
                if (subscribers.Count == 0)
                {
                    _subscribersBySessionId.Remove(subscriber.SessionId);
                }
            }
        }

        subscriber.Stop();
        await subscriber.Completion.ConfigureAwait(false);
    }

    private async Task RunStreamLoopAsync(TaskCompletionSource startup, CancellationToken cancellationToken)
    {
        var startupCompleted = false;
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                EnsureEndpointRunning();
                await RunStreamOnceAsync(startup, () => startupCompleted = true, cancellationToken).ConfigureAwait(false);
                if (!cancellationToken.IsCancellationRequested)
                {
                    throw new IOException("OpenCode global event stream disconnected unexpectedly.");
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                startup.TrySetCanceled(cancellationToken);
                return;
            }
            catch (Exception ex)
            {
                if (!startupCompleted)
                {
                    startup.TrySetException(ex);
                    return;
                }

                if (IsAuthorizationFailure(ex))
                {
                    EmitDiagnostic("fail-closed", null, "authorization-failed", DirectoryHeaderPresent, null, null, null, null, null, null, null, "fail-closed", null);
                    FailActiveSubscriptions(ex);
                    return;
                }

                if (IsEndpointLivenessFailure(ex) || !EndpointIsRunning())
                {
                    var livenessFailure = IsEndpointLivenessFailure(ex) ? ex : CreateEndpointLivenessFailure();
                    EmitDiagnostic("fail-closed", null, "endpoint-liveness-failed", DirectoryHeaderPresent, null, null, null, null, null, null, null, "fail-closed", null);
                    FailActiveSubscriptions(livenessFailure);
                    return;
                }

                EmitDiagnostic("reconnect", null, "retry-delay", DirectoryHeaderPresent, null, null, null, null, null, null, null, "reconnect", null);

                try
                {
                    await Task.Delay(ReconnectDelay, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return;
                }
            }
        }
    }

    private static bool IsAuthorizationFailure(Exception exception)
    {
        return exception is HttpRequestException
        {
            StatusCode: HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden,
        };
    }

    private bool EndpointIsRunning()
    {
        return _isEndpointRunning?.Invoke() ?? true;
    }

    private void EnsureEndpointRunning()
    {
        if (!EndpointIsRunning())
        {
            throw CreateEndpointLivenessFailure();
        }
    }

    private static InvalidOperationException CreateEndpointLivenessFailure()
    {
        return new InvalidOperationException("The managed OpenCode sidecar process exited after readiness; the global event stream endpoint is no longer supervised.");
    }

    private static bool IsEndpointLivenessFailure(Exception exception)
    {
        return exception is InvalidOperationException invalidOperation
               && invalidOperation.Message.Contains("global event stream endpoint is no longer supervised", StringComparison.Ordinal);
    }

    private void FailActiveSubscriptions(Exception exception)
    {
        Subscriber[] subscribers;
        lock (_sync)
        {
            subscribers = _subscribersBySessionId.Values.SelectMany(static group => group).ToArray();
        }

        foreach (var subscriber in subscribers)
        {
            subscriber.Fail(exception);
        }
    }

    private async Task RunStreamOnceAsync(
        TaskCompletionSource startup,
        Action markStartupCompleted,
        CancellationToken cancellationToken)
    {
        EnsureEndpointRunning();
        using var client = CreateHttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/global/event");
        var connectStarted = Stopwatch.GetTimestamp();
        using var response = await client
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            var reasonPhrase = OpenCodeSidecarConnectionSecurity.RedactSensitiveText(response.ReasonPhrase, _credentials);
            throw new HttpRequestException(
                $"OpenCode global event stream returned {(int)response.StatusCode} ({reasonPhrase}).",
                null,
                response.StatusCode);
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var reader = new StreamReader(stream);
        var builder = new StringBuilder();
        var receivedFirstEvent = false;
        EmitDiagnostic("connect", null, "connected", DirectoryHeaderPresent, null, null, null, null, null, null, null, null, Stopwatch.GetElapsedTime(connectStarted, Stopwatch.GetTimestamp()).TotalMilliseconds);

        while (!cancellationToken.IsCancellationRequested)
        {
            EnsureEndpointRunning();
            var line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            EnsureEndpointRunning();
            if (line is null)
            {
                if (!receivedFirstEvent)
                {
                    throw new InvalidOperationException("OpenCode global event stream ended before emitting a valid envelope.");
                }

                return;
            }

            if (line.Length == 0)
            {
                if (builder.Length > 0)
                {
                    var data = builder.ToString();
                    builder.Clear();
                    var delivery = ParseEnvelope(data, firstEvent: !receivedFirstEvent);
                    EmitDiagnostic(
                        receivedFirstEvent ? "raw" : "first-event",
                        delivery.EventType,
                        delivery.Ignored ? "ignored" : "parsed",
                        DirectoryHeaderPresent,
                        delivery.SessionMatched,
                        delivery.SessionIdSource,
                        delivery.PropertiesSessionUpperFieldPresent,
                        delivery.PropertiesSessionLowerFieldPresent,
                        delivery.DirectoryMatched,
                        null,
                        delivery.DiagnosticOnly,
                        delivery.ReceiveState,
                        null,
                        null,
                        delivery.Directory,
                        delivery.SessionId);
                    receivedFirstEvent = true;
                    markStartupCompleted();
                    startup.TrySetResult();
                    await DispatchAsync(delivery, cancellationToken).ConfigureAwait(false);
                }

                continue;
            }

            if (!line.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (builder.Length > 0)
            {
                builder.Append('\n');
            }

            builder.Append(line[5..].TrimStart());
        }
    }

    private HttpClient CreateHttpClient()
    {
        var client = _httpClientFactory?.Invoke(_endpoint) ?? new HttpClient
        {
            BaseAddress = _endpoint,
            Timeout = Timeout.InfiniteTimeSpan,
        };
        client.BaseAddress ??= _endpoint;
        client.Timeout = Timeout.InfiniteTimeSpan;
        OpenCodeSidecarConnectionSecurity.ApplyAuthorization(client, _credentials);
        if (!string.IsNullOrWhiteSpace(_requestDirectory))
        {
            client.DefaultRequestHeaders.Remove("x-opencode-directory");
            client.DefaultRequestHeaders.Add("x-opencode-directory", Uri.EscapeDataString(_requestDirectory));
        }

        return client;
    }

    private OpenCodeGlobalEventDelivery ParseEnvelope(string data, bool firstEvent)
    {
        try
        {
            using var document = JsonDocument.Parse(data);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("payload", out var payload)
                || payload.ValueKind != JsonValueKind.Object)
            {
                throw CreateInvalidEnvelope(firstEvent, "OpenCode global event stream emitted a non-envelope payload.");
            }

            var type = GetOptionalString(payload, "type");
            if (string.IsNullOrWhiteSpace(type))
            {
                throw CreateInvalidEnvelope(firstEvent, "OpenCode global event envelope payload is missing a type.");
            }

            string? eventDirectory = null;
            var hasDirectory = root.TryGetProperty("directory", out var directoryProperty)
                && directoryProperty.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(directoryProperty.GetString());
            if (!hasDirectory)
            {
                if (!IsDirectorylessServerEvent(type))
                {
                    return OpenCodeGlobalEventDelivery.IgnoreEvent(type, "missing-directory", directoryMatched: false);
                }
            }
            else
            {
                eventDirectory = NormalizeRequestDirectory(directoryProperty.GetString()!);
            }

            if (string.Equals(type, "server.heartbeat", StringComparison.Ordinal))
            {
                LastHeartbeatUtc = DateTimeOffset.UtcNow;
                return OpenCodeGlobalEventDelivery.IgnoreEvent(type, "heartbeat");
            }

            if (string.Equals(type, "server.connected", StringComparison.Ordinal))
            {
                return OpenCodeGlobalEventDelivery.ForAll(eventDirectory, payload.GetRawText(), diagnosticOnly: false, type, DirectoryMatches(eventDirectory));
            }

            if (IsCatalogInvalidationEvent(type))
            {
                return OpenCodeGlobalEventDelivery.ForAll(eventDirectory, payload.GetRawText(), diagnosticOnly: false, type, DirectoryMatches(eventDirectory));
            }

            var sessionId = TryGetSessionId(payload);
            if (!string.IsNullOrWhiteSpace(sessionId.AuthoritativeValue))
            {
                return OpenCodeGlobalEventDelivery.ForSession(
                    eventDirectory,
                    sessionId.AuthoritativeValue!,
                    payload.GetRawText(),
                    type,
                    DirectoryMatches(eventDirectory),
                    sessionId.Source,
                    sessionId.HasSessionID,
                    sessionId.HasSessionId);
            }

            if (!string.IsNullOrWhiteSpace(sessionId.ObservedLowercaseValue))
            {
                return OpenCodeGlobalEventDelivery.IgnoreEvent(
                    type,
                    "missing-session-id",
                    DirectoryMatches(eventDirectory),
                    sessionId.HasSessionID,
                    sessionId.HasSessionId,
                    sessionId.Source,
                    sessionId.ObservedLowercaseValue,
                    eventDirectory);
            }

            if (IsSyncVariant(type, payload))
            {
                return OpenCodeGlobalEventDelivery.ForAll(eventDirectory, payload.GetRawText(), diagnosticOnly: true, type, DirectoryMatches(eventDirectory));
            }

            return OpenCodeGlobalEventDelivery.IgnoreEvent(type, "missing-session-id", DirectoryMatches(eventDirectory), sessionId.HasSessionID, sessionId.HasSessionId);
        }
        catch (JsonException ex)
        {
            EmitDiagnostic("parse", null, "envelope-error", DirectoryHeaderPresent, null, null, null, null, null, null, null, "parse-or-envelope-error", null);
            throw CreateInvalidEnvelope(firstEvent, "OpenCode global event stream emitted malformed JSON.", ex);
        }
    }

    private static Exception CreateInvalidEnvelope(bool firstEvent, string message, Exception? inner = null)
    {
        return firstEvent
            ? new InvalidOperationException(message, inner)
            : new OpenCodeGlobalEventEnvelopeException(message, inner);
    }

    private Task DispatchAsync(OpenCodeGlobalEventDelivery delivery, CancellationToken cancellationToken)
    {
        if (delivery.Ignored)
        {
            return Task.CompletedTask;
        }

        cancellationToken.ThrowIfCancellationRequested();

        var dispatchStarted = Stopwatch.GetTimestamp();
        Subscriber[] subscribers;
        HashSet<Subscriber>? sessionIdDirectoryMismatchToleratedSubscribers = null;
        var directoryMismatchDrop = false;
        lock (_sync)
        {
            if (_disposed)
            {
                return Task.CompletedTask;
            }

            if (delivery.SessionId is null)
            {
                var candidates = _subscribersBySessionId.Values.SelectMany(static group => group).ToArray();
                subscribers = candidates.Where(subscriber => SubscriberMatchesDirectory(subscriber, delivery.Directory)).ToArray();
                directoryMismatchDrop = subscribers.Length == 0 && candidates.Length > 0 && delivery.Directory is not null;
            }
            else if (_subscribersBySessionId.TryGetValue(delivery.SessionId, out var group))
            {
                var candidates = group.ToArray();
                subscribers = candidates.Where(subscriber => SubscriberMatchesDirectory(subscriber, delivery.Directory)).ToArray();
                if (subscribers.Length == 0 && candidates.Length > 0 && HasAuthoritativeSessionId(delivery))
                {
                    subscribers = candidates;
                    if (delivery.Directory is not null)
                    {
                        sessionIdDirectoryMismatchToleratedSubscribers = subscribers.ToHashSet();
                    }
                }
                else
                {
                    directoryMismatchDrop = subscribers.Length == 0 && candidates.Length > 0 && delivery.Directory is not null;
                }

                subscribers = AddSameDirectoryChildEventSubscribers(delivery, subscribers);
            }
            else
            {
                subscribers = AddSameDirectoryChildEventSubscribers(delivery, []);
            }
        }

        var sessionIdDirectoryMismatchTolerated = sessionIdDirectoryMismatchToleratedSubscribers is { Count: > 0 };
        if (subscribers.Length > 0)
        {
            directoryMismatchDrop = false;
        }

        foreach (var subscriber in subscribers)
        {
            if (subscriber.IsDisposed)
            {
                continue;
            }

            var subscriberSessionIdDirectoryMismatchTolerated = sessionIdDirectoryMismatchToleratedSubscribers?.Contains(subscriber) == true;
            var subscriberDelivery = CreateSubscriberDelivery(delivery, subscriber, subscriberSessionIdDirectoryMismatchTolerated);
            if (!subscriber.TryEnqueue(subscriberDelivery))
            {
                subscriber.Fail(new InvalidOperationException("OpenCode global event subscriber queue exceeded its bounded capacity."));
            }
        }

        var dispatchAction = subscribers.Length == 0
            ? (directoryMismatchDrop ? "drop-directory-mismatch" : "drop-no-subscriber")
            : sessionIdDirectoryMismatchTolerated ? "delivered-session-id-directory-mismatch" : "delivered";
        var dispatchReceiveState = subscribers.Length == 0
            ? (directoryMismatchDrop ? "directory-mismatch" : "no-subscriber")
            : sessionIdDirectoryMismatchTolerated ? "session-id-directory-mismatch-tolerated" : "delivered";
        var dispatchDirectoryMatched = ResolveDispatchDirectoryMatched(delivery, subscribers.Length, sessionIdDirectoryMismatchTolerated, directoryMismatchDrop);

        EmitDiagnostic(
            "dispatch",
            delivery.EventType,
            dispatchAction,
            DirectoryHeaderPresent,
            delivery.SessionMatched,
            delivery.SessionIdSource,
            delivery.PropertiesSessionUpperFieldPresent,
            delivery.PropertiesSessionLowerFieldPresent,
            dispatchDirectoryMatched,
            subscribers.Length > 0,
            delivery.DiagnosticOnly,
            dispatchReceiveState,
            Stopwatch.GetElapsedTime(dispatchStarted, Stopwatch.GetTimestamp()).TotalMilliseconds,
            subscribers.Length,
            delivery.Directory,
            delivery.SessionId);
        return Task.CompletedTask;
    }

    private Subscriber[] AddSameDirectoryChildEventSubscribers(OpenCodeGlobalEventDelivery delivery, Subscriber[] subscribers)
    {
        if (!IsChildFanoutCandidateEvent(delivery.EventType)
            || string.IsNullOrWhiteSpace(delivery.SessionId)
            || delivery.Directory is null)
        {
            return subscribers;
        }

        var existing = subscribers.ToHashSet();
        foreach (var group in _subscribersBySessionId)
        {
            if (string.Equals(group.Key, delivery.SessionId, StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var subscriber in group.Value)
            {
                if (SubscriberMatchesDirectory(subscriber, delivery.Directory))
                {
                    existing.Add(subscriber);
                }
            }
        }

        return existing.Count == subscribers.Length ? subscribers : existing.ToArray();
    }

    private static bool HasAuthoritativeSessionId(OpenCodeGlobalEventDelivery delivery)
    {
        return string.Equals(delivery.SessionIdSource, "properties.sessionID", StringComparison.Ordinal)
               && delivery.PropertiesSessionUpperFieldPresent == true
               && !string.IsNullOrWhiteSpace(delivery.SessionId);
    }

    private OpenCodeGlobalEventDelivery CreateSubscriberDelivery(
        OpenCodeGlobalEventDelivery delivery,
        Subscriber subscriber,
        bool sessionIdDirectoryMismatchTolerated)
    {
        if (sessionIdDirectoryMismatchTolerated)
        {
            return delivery with
            {
                DirectoryMatched = false,
                ReceiveState = "session-id-directory-mismatch-tolerated",
            };
        }

        if (delivery.Directory is null)
        {
            return delivery;
        }

        return delivery with { DirectoryMatched = SubscriberMatchesDirectory(subscriber, delivery.Directory) };
    }

    private static bool? ResolveDispatchDirectoryMatched(
        OpenCodeGlobalEventDelivery delivery,
        int subscriberCount,
        bool sessionIdDirectoryMismatchTolerated,
        bool directoryMismatchDrop)
    {
        if (sessionIdDirectoryMismatchTolerated || directoryMismatchDrop)
        {
            return false;
        }

        if (delivery.Directory is not null && subscriberCount > 0)
        {
            return true;
        }

        return delivery.DirectoryMatched;
    }

    private bool SubscriberMatchesDirectory(Subscriber subscriber, string? deliveryDirectory)
    {
        return deliveryDirectory is null || RequestDirectoriesAreEquivalent(subscriber.NormalizedDirectory, deliveryDirectory);
    }

    private static bool IsDirectorylessServerEvent(string type)
    {
        return string.Equals(type, "server.connected", StringComparison.Ordinal)
               || string.Equals(type, "server.heartbeat", StringComparison.Ordinal);
    }

    private static bool IsCatalogInvalidationEvent(string type)
    {
        return string.Equals(type, "session.created", StringComparison.Ordinal)
               || string.Equals(type, "session.updated", StringComparison.Ordinal)
               || string.Equals(type, "session.deleted", StringComparison.Ordinal);
    }

    private static bool IsChildFanoutCandidateEvent(string? type)
    {
        return type is "message.updated"
            or "message.part.updated"
            or "message.part.delta"
            or "session.status"
            or "permission.asked"
            or "permission.updated"
            or "permission.replied"
            or "question.asked"
            or "question.replied"
            or "question.rejected";
    }

    private bool DirectoryHeaderPresent => !string.IsNullOrWhiteSpace(_requestDirectory);

    private static GlobalEventSessionIdExtraction TryGetSessionId(JsonElement payload)
    {
        if (payload.TryGetProperty("properties", out var properties) && properties.ValueKind == JsonValueKind.Object)
        {
            var hasSessionID = false;
            var hasSessionId = false;
            string? value = null;
            string? source = null;
            var found = false;
            foreach (var property in properties.EnumerateObject())
            {
                if (property.Name == "sessionID")
                {
                    hasSessionID = true;
                }
                else if (property.Name == "sessionId")
                {
                    hasSessionId = true;
                }
                else
                {
                    continue;
                }

                if (found
                    || property.Value.ValueKind != JsonValueKind.String
                    || string.IsNullOrWhiteSpace(property.Value.GetString()))
                {
                    return new GlobalEventSessionIdExtraction(null, source, hasSessionID, hasSessionId, null);
                }

                found = true;
                value = property.Value.GetString();
                source = $"properties.{property.Name}";
            }

            return new GlobalEventSessionIdExtraction(value, source, hasSessionID, hasSessionId, null);
        }

        return new GlobalEventSessionIdExtraction(null, null, false, false, null);
    }

    private bool? DirectoryMatches(string? eventDirectory)
    {
        return string.IsNullOrWhiteSpace(_requestDirectory) || eventDirectory is null
            ? null
            : RequestDirectoriesAreEquivalent(_requestDirectory, eventDirectory);
    }

    private string NormalizeRequestDirectory(string directory)
    {
        if (directory.StartsWith("/", StringComparison.Ordinal))
        {
            var normalized = directory.Trim();
            return normalized == "/" ? normalized : normalized.TrimEnd('/');
        }

        return _workspaceIdentityComparer.NormalizePath(directory);
    }

    private bool RequestDirectoriesAreEquivalent(string left, string right)
    {
        if (left.StartsWith("/", StringComparison.Ordinal) || right.StartsWith("/", StringComparison.Ordinal))
        {
            return string.Equals(NormalizeRequestDirectory(left), NormalizeRequestDirectory(right), StringComparison.Ordinal);
        }

        return _workspaceIdentityComparer.AreEquivalent(left, right);
    }

    private void EmitDiagnostic(
        string phase,
        string? eventType,
        string action,
        bool directoryHeaderPresent,
        bool? sessionMatched,
        string? sessionIdSource,
        bool? propertiesSessionIDPresent,
        bool? propertiesSessionIdPresent,
        bool? directoryMatched,
        bool? activeSubscriptionMatched,
        bool? diagnosticOnly,
        string? receiveState,
        double? dispatchDurationMs,
        int? subscriberCount = null,
        string? deliveryDirectory = null,
        string? deliverySessionId = null)
    {
        DiagnosticRecorded?.Invoke(new OpenCodeGlobalEventHubDiagnosticEvent(
            phase,
            eventType,
            action,
            directoryHeaderPresent,
            sessionMatched,
            sessionIdSource,
            propertiesSessionIDPresent,
            propertiesSessionIdPresent,
            directoryMatched,
            activeSubscriptionMatched,
            diagnosticOnly,
            receiveState,
            dispatchDurationMs,
            subscriberCount,
            deliveryDirectory,
            deliverySessionId));
    }

    private static bool IsSyncVariant(string type, JsonElement payload)
    {
        if (type.Contains("sync", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (payload.TryGetProperty("sync", out _))
        {
            return true;
        }

        return payload.TryGetProperty("properties", out var properties)
               && properties.ValueKind == JsonValueKind.Object
               && (properties.TryGetProperty("sync", out _)
                   || properties.TryGetProperty("sessions", out _)
                   || properties.TryGetProperty("session", out _));
    }

    private static string? GetOptionalString(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
    }

    private sealed class Subscriber
    {
        private const int QueueCapacity = 64;
        private readonly object _lifetimeSync = new();
        private readonly Func<OpenCodeGlobalEventDelivery, CancellationToken, Task> _handler;
        private readonly Channel<OpenCodeGlobalEventDelivery> _deliveries;
        private readonly CancellationTokenSource _cts;
        private readonly Task _worker;
        private bool _ctsDisposed;
        private int _stopped;

        public Subscriber(
            string normalizedDirectory,
            string sessionId,
            Func<OpenCodeGlobalEventDelivery, CancellationToken, Task> handler,
            CancellationToken hubCancellationToken)
        {
            NormalizedDirectory = normalizedDirectory;
            SessionId = sessionId;
            _handler = handler;
            _deliveries = Channel.CreateBounded<OpenCodeGlobalEventDelivery>(new BoundedChannelOptions(QueueCapacity)
            {
                SingleReader = true,
                SingleWriter = true,
                FullMode = BoundedChannelFullMode.Wait,
                AllowSynchronousContinuations = false,
            });
            _cts = CancellationTokenSource.CreateLinkedTokenSource(hubCancellationToken);
            _worker = Task.Run(RunAsync);
            _ = _worker.ContinueWith(
                static task => _ = task.Exception,
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        public string NormalizedDirectory { get; }

        public string SessionId { get; }

        public OpenCodeGlobalEventSubscription? Subscription { get; set; }

        public Task Completion => _worker;

        public bool IsDisposed { get; set; }

        public bool TryEnqueue(OpenCodeGlobalEventDelivery delivery)
        {
            return Volatile.Read(ref _stopped) == 0 && _deliveries.Writer.TryWrite(delivery);
        }

        public void Stop()
        {
            if (Interlocked.Exchange(ref _stopped, 1) != 0)
            {
                return;
            }

            _deliveries.Writer.TryComplete();
            lock (_lifetimeSync)
            {
                if (!_ctsDisposed)
                {
                    _cts.Cancel();
                }
            }
        }

        public void Fail(Exception exception)
        {
            Subscription?.Fail(exception);
            Stop();
        }

        private async Task RunAsync()
        {
            try
            {
                await foreach (var delivery in _deliveries.Reader.ReadAllAsync(_cts.Token).ConfigureAwait(false))
                {
                    await _handler(delivery, _cts.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (_cts.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                Subscription?.Fail(exception);
                Stop();
            }
            finally
            {
                Interlocked.Exchange(ref _stopped, 1);
                _deliveries.Writer.TryComplete();
                lock (_lifetimeSync)
                {
                    if (!_ctsDisposed)
                    {
                        _cts.Dispose();
                        _ctsDisposed = true;
                    }
                }
            }
        }
    }
}

internal sealed class OpenCodeGlobalEventSubscription : IAsyncDisposable
{
    private readonly Func<ValueTask> _unsubscribe;
    private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _disposed;

    public OpenCodeGlobalEventSubscription(Func<ValueTask> unsubscribe)
    {
        _unsubscribe = unsubscribe;
    }

    public Task Completion => _completion.Task;

    internal void Fail(Exception exception)
    {
        _completion.TrySetException(exception);
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        try
        {
            await _unsubscribe().ConfigureAwait(false);
        }
        finally
        {
            _completion.TrySetResult();
        }
    }
}

internal sealed record OpenCodeGlobalEventDelivery(
    string? Directory,
    string? SessionId,
    string PayloadJson,
    bool DiagnosticOnly,
    bool Ignored,
    string? EventType,
    string? SessionIdSource,
    bool? PropertiesSessionUpperFieldPresent,
    bool? PropertiesSessionLowerFieldPresent,
    bool? DirectoryMatched,
    bool? SessionMatched,
    string? ReceiveState)
{
    public static OpenCodeGlobalEventDelivery Ignore { get; } = IgnoreEvent(null, "ignored");

    public static OpenCodeGlobalEventDelivery IgnoreEvent(
        string? eventType,
        string receiveState,
        bool? directoryMatched = null,
        bool? propertiesSessionIDPresent = null,
        bool? propertiesSessionIdPresent = null,
        string? sessionIdSource = null,
        string? diagnosticSessionId = null,
        string? diagnosticDirectory = null)
    {
        return new OpenCodeGlobalEventDelivery(diagnosticDirectory, diagnosticSessionId, string.Empty, false, true, eventType, sessionIdSource, propertiesSessionIDPresent, propertiesSessionIdPresent, directoryMatched, null, receiveState);
    }

    public static OpenCodeGlobalEventDelivery ForSession(
        string? directory,
        string sessionId,
        string payloadJson,
        string eventType,
        bool? directoryMatched,
        string? sessionIdSource,
        bool propertiesSessionIDPresent,
        bool propertiesSessionIdPresent)
    {
        return new OpenCodeGlobalEventDelivery(directory, sessionId, payloadJson, false, false, eventType, sessionIdSource, propertiesSessionIDPresent, propertiesSessionIdPresent, directoryMatched, true, "parsed");
    }

    public static OpenCodeGlobalEventDelivery ForAll(string? directory, string payloadJson, bool diagnosticOnly, string eventType, bool? directoryMatched)
    {
        return new OpenCodeGlobalEventDelivery(directory, null, payloadJson, diagnosticOnly, false, eventType, null, null, null, directoryMatched, null, diagnosticOnly ? "diagnostic-only-sync" : "parsed");
    }
}

internal sealed record OpenCodeGlobalEventHubDiagnosticEvent(
    string Phase,
    string? EventType,
    string Action,
    bool DirectoryHeaderPresent,
    bool? SessionMatched,
    string? SessionIdSource,
    bool? PropertiesSessionUpperFieldPresent,
    bool? PropertiesSessionLowerFieldPresent,
    bool? DirectoryMatched,
    bool? ActiveSubscriptionMatched,
    bool? DiagnosticOnly,
    string? ReceiveState,
    double? DispatchDurationMs,
    int? SubscriberCount,
    string? DeliveryDirectory,
    string? DeliverySessionId)
{
    public RuntimeRelevance GetRuntimeRelevance(string runtimeDirectory, string? runtimeSessionId)
    {
        var directoryMatches = DeliveryDirectory is null || DirectoriesEqualForDiagnostics(runtimeDirectory, DeliveryDirectory);
        if (!string.IsNullOrWhiteSpace(DeliverySessionId) && !string.IsNullOrWhiteSpace(runtimeSessionId))
        {
            if (!string.Equals(DeliverySessionId, runtimeSessionId, StringComparison.Ordinal))
            {
                return new RuntimeRelevance(true, false, false, false, "session-mismatch");
            }

            if (!directoryMatches)
            {
                var tolerated = Action == "delivered-session-id-directory-mismatch"
                    || ReceiveState == "session-id-directory-mismatch-tolerated";
                return new RuntimeRelevance(
                    true,
                    tolerated || Phase is "raw" or "first-event",
                    true,
                    ActiveSubscriptionMatched,
                    tolerated ? ReceiveState : "directory-mismatch");
            }

            return new RuntimeRelevance(true, true, true, ActiveSubscriptionMatched, ReceiveState);
        }

        if (!directoryMatches)
        {
            return new RuntimeRelevance(true, false, false, false, "directory-mismatch");
        }

        var includeInTrace = DeliverySessionId is null || ActiveSubscriptionMatched == true || SessionMatched == true;
        return new RuntimeRelevance(true, includeInTrace, SessionMatched, ActiveSubscriptionMatched, ReceiveState);
    }

    private static bool DirectoriesEqualForDiagnostics(string left, string right)
    {
        return OpenCodeWorkspaceIdentityComparer.Default.AreEquivalent(left, right);
    }
}

internal sealed record RuntimeRelevance(
    bool Record,
    bool IncludeInTrace,
    bool? SessionMatched,
    bool? ActiveSubscriptionMatched,
    string? ReceiveState);

internal sealed record GlobalEventSessionIdExtraction(
    string? AuthoritativeValue,
    string? Source,
    bool HasSessionID,
    bool HasSessionId,
    string? ObservedLowercaseValue);

internal sealed class OpenCodeGlobalEventEnvelopeException : Exception
{
    public OpenCodeGlobalEventEnvelopeException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}
