using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

namespace OpenCodeAvalonia.Runtime;

internal sealed class OpenCodeGlobalEventHub : IAsyncDisposable
{
    private const int MaxEventDataBytes = 80 * 1024 * 1024;
    private const int MaxEventCodeUnits = 80_000_000;
    private const int MaxPhysicalLineBytes = MaxEventDataBytes + 4 * 1024;
    private const int MaxIdentityCodeUnits = 4_096;
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ReadIdleTimeout = TimeSpan.FromSeconds(30);
    private readonly object _sync = new();
    private readonly Uri _endpoint;
    private readonly string? _requestDirectory;
    private readonly Func<Uri, HttpClient>? _httpClientFactory;
    private readonly OpenCodeSidecarConnectionCredentials? _credentials;
    private readonly OpenCodeWorkspaceIdentityComparer _workspaceIdentityComparer;
    private readonly Func<bool>? _isEndpointRunning;
    private readonly TimeProvider _timeProvider;
    private readonly Dictionary<string, List<Subscriber>> _subscribersBySessionId = new(StringComparer.Ordinal);
    private readonly List<CatalogSubscriber> _catalogSubscribers = [];
    private readonly Dictionary<ChildRouteKey, ChildRouteState> _childRoutes = [];
    private readonly List<DiagnosticObserver> _diagnosticObservers = [];
    private readonly Queue<OpenCodeGlobalEventSubscriberQueueSnapshot> _terminalQueueSnapshots = new();
    private readonly List<WorkspaceTerminalFailure> _workspaceTerminalFailures = [];
    private readonly CancellationTokenSource _disposeCts = new();
    private Task? _streamTask;
    private TaskCompletionSource? _startup;
    private long _connectionEpoch;
    private long _acceptedEventOrdinal;
    private long _pendingProductItems;
    private long _pendingProductLogicalBytes;
    private long _productItemHighWater;
    private long _productLogicalByteHighWater;
    private long _diagnosticDropCount;
    private Exception? _terminalFailure;
    private bool _disposed;

    public OpenCodeGlobalEventHub(
        Uri endpoint,
        Func<Uri, HttpClient>? httpClientFactory = null,
        OpenCodeSidecarConnectionCredentials? credentials = null,
        OpenCodeWorkspaceIdentityComparer? workspaceIdentityComparer = null,
        Func<bool>? isEndpointRunning = null,
        TimeProvider? timeProvider = null)
    {
        _endpoint = endpoint;
        _httpClientFactory = httpClientFactory;
        _credentials = credentials;
        _workspaceIdentityComparer = workspaceIdentityComparer ?? OpenCodeWorkspaceIdentityComparer.Default;
        _isEndpointRunning = isEndpointRunning;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public OpenCodeGlobalEventHub(
        Uri endpoint,
        string requestDirectory,
        Func<Uri, HttpClient>? httpClientFactory = null,
        OpenCodeSidecarConnectionCredentials? credentials = null,
        OpenCodeWorkspaceIdentityComparer? workspaceIdentityComparer = null,
        Func<bool>? isEndpointRunning = null,
        TimeProvider? timeProvider = null)
        : this(endpoint, httpClientFactory, credentials, workspaceIdentityComparer, isEndpointRunning, timeProvider)
    {
        _requestDirectory = NormalizeRequestDirectory(requestDirectory);
    }

    public DateTimeOffset? LastHeartbeatUtc { get; private set; }

    public event Action<OpenCodeGlobalEventHubDiagnosticEvent>? DiagnosticRecorded
    {
        add
        {
            if (value is null)
            {
                return;
            }

            lock (_sync)
            {
                if (!_disposed)
                {
                    _diagnosticObservers.Add(new DiagnosticObserver(
                        value,
                        _disposeCts.Token,
                        () => Interlocked.Increment(ref _diagnosticDropCount)));
                }
            }
        }
        remove
        {
            if (value is null)
            {
                return;
            }

            DiagnosticObserver? observer = null;
            lock (_sync)
            {
                for (var index = _diagnosticObservers.Count - 1; index >= 0; index--)
                {
                    if (_diagnosticObservers[index].Matches(value))
                    {
                        observer = _diagnosticObservers[index];
                        _diagnosticObservers.RemoveAt(index);
                        break;
                    }
                }
            }

            observer?.Stop();
        }
    }

    public async Task<OpenCodeGlobalEventSubscription> SubscribeAsync(
        string normalizedDirectory,
        string sessionId,
        Func<OpenCodeGlobalEventDelivery, CancellationToken, Task> handler,
        CancellationToken cancellationToken,
        Func<OpenCodeCompactionIncidentRecorder?>? incidentRecorder = null)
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
            ThrowIfTerminalFailureLocked();
            ThrowIfWorkspaceTerminalFailureLocked(subscriberDirectory);
            subscriber = new Subscriber(
                subscriberDirectory,
                sessionId,
                handler,
                _disposeCts.Token,
                OnProductEnqueued,
                OnProductDequeued,
                OnSubscriberTerminated,
                incidentRecorder);
            subscription = new OpenCodeGlobalEventSubscription(
                () => UnsubscribeAsync(subscriber),
                subscriber.CaptureEnqueuedWatermark,
                subscriber.WaitForAppliedWatermarkAsync);
            subscriber.Subscription = subscription;
            if (!_subscribersBySessionId.TryGetValue(sessionId, out var subscribers))
            {
                subscribers = [];
                _subscribersBySessionId[sessionId] = subscribers;
            }

            subscribers.Add(subscriber);
            if (_connectionEpoch > 0)
            {
                subscriber.TryEnqueue(CreateConnectedBaselineDelivery(subscriberDirectory));
            }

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

    public async Task<OpenCodeGlobalEventSubscription> SubscribeCatalogAsync(
        string normalizedDirectory,
        Func<OpenCodeGlobalEventCatalogSignal, CancellationToken, Task> handler,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(normalizedDirectory);
        ArgumentNullException.ThrowIfNull(handler);
        cancellationToken.ThrowIfCancellationRequested();

        var subscriberDirectory = NormalizeRequestDirectory(normalizedDirectory);
        CatalogSubscriber subscriber;
        OpenCodeGlobalEventSubscription subscription;
        Task startupTask;
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ThrowIfTerminalFailureLocked();
            ThrowIfWorkspaceTerminalFailureLocked(subscriberDirectory);
            subscriber = new CatalogSubscriber(
                subscriberDirectory,
                handler,
                _disposeCts.Token);
            subscription = new OpenCodeGlobalEventSubscription(() => UnsubscribeCatalogAsync(subscriber));
            subscriber.Subscription = subscription;
            _catalogSubscribers.Add(subscriber);
            if (_connectionEpoch > 0)
            {
                subscriber.TryEnqueue(new OpenCodeGlobalEventCatalogSignal(
                    "server.connected",
                    null,
                    subscriberDirectory,
                    _connectionEpoch));
            }

            startupTask = EnsureStartedLocked();
        }

        try
        {
            await startupTask.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await UnsubscribeCatalogAsync(subscriber).ConfigureAwait(false);
            throw;
        }

        return subscription;
    }

    public async ValueTask DisposeAsync()
    {
        Task? streamTask;
        Subscriber[] subscribers;
        CatalogSubscriber[] catalogSubscribers;
        DiagnosticObserver[] diagnosticObservers;
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            subscribers = _subscribersBySessionId.Values.SelectMany(static group => group).ToArray();
            catalogSubscribers = _catalogSubscribers.ToArray();
            _subscribersBySessionId.Clear();
            _catalogSubscribers.Clear();
            _childRoutes.Clear();
            diagnosticObservers = _diagnosticObservers.ToArray();
            _diagnosticObservers.Clear();
            foreach (var subscriber in subscribers)
            {
                subscriber.Stop();
            }

            foreach (var subscriber in catalogSubscribers)
            {
                subscriber.Stop();
            }

            _disposeCts.Cancel();
            _startup?.TrySetCanceled(_disposeCts.Token);
            streamTask = _streamTask;
        }

        foreach (var observer in diagnosticObservers)
        {
            observer.Stop();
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

    internal OpenCodeGlobalEventRouteObservation CaptureRouteObservation()
    {
        lock (_sync)
        {
            return new OpenCodeGlobalEventRouteObservation(_connectionEpoch, _acceptedEventOrdinal);
        }
    }

    internal void ReplaceChildRoutes(
        string normalizedDirectory,
        string parentSessionId,
        IEnumerable<string> childSessionIds,
        OpenCodeGlobalEventRouteObservation observation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(normalizedDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(parentSessionId);
        ArgumentNullException.ThrowIfNull(childSessionIds);

        var directory = NormalizeRequestDirectory(normalizedDirectory);
        var parent = parentSessionId.Trim();
        var children = childSessionIds
            .Where(static child => !string.IsNullOrWhiteSpace(child))
            .Select(static child => child.Trim())
            .Where(child => !string.Equals(child, parent, StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToHashSet(StringComparer.Ordinal);

        lock (_sync)
        {
            if (_disposed || observation.ConnectionEpoch != _connectionEpoch)
            {
                return;
            }

            var ownedKeys = _childRoutes
                .Where(pair => string.Equals(pair.Key.Directory, directory, StringComparison.Ordinal)
                    && pair.Value.SnapshotClaims.TryGetValue(parent, out var claim)
                    && claim.ObservationOrdinal <= observation.EventOrdinal)
                .Select(static pair => pair.Key)
                .ToArray();
            foreach (var key in ownedKeys)
            {
                if (!children.Contains(key.ChildSessionId))
                {
                    var state = _childRoutes[key];
                    state.SnapshotClaims.Remove(parent);
                    RemoveEmptyRouteStateLocked(key, state);
                }
            }

            foreach (var child in children)
            {
                var key = new ChildRouteKey(directory, child);
                if (!_childRoutes.TryGetValue(key, out var state))
                {
                    state = new ChildRouteState();
                    _childRoutes[key] = state;
                }

                if (state.HasClaimNewerThan(observation.ConnectionEpoch, observation.EventOrdinal))
                {
                    continue;
                }

                if (state.Tombstone is { } tombstone
                    && (observation.ConnectionEpoch > tombstone.ConnectionEpoch
                        || observation.ConnectionEpoch == tombstone.ConnectionEpoch
                        && observation.EventOrdinal >= tombstone.EventOrdinal))
                {
                    state.Tombstone = null;
                }

                state.SnapshotClaims[parent] = new ChildRouteClaim(
                    parent,
                    observation.ConnectionEpoch,
                    observation.EventOrdinal,
                    ChildRouteSource.Snapshot);
            }
        }
    }

    internal OpenCodeGlobalEventHubQueueSnapshot GetQueueSnapshot()
    {
        Subscriber[] subscribers;
        OpenCodeGlobalEventSubscriberQueueSnapshot[] terminalSnapshots;
        lock (_sync)
        {
            subscribers = _subscribersBySessionId.Values.SelectMany(static group => group).ToArray();
            terminalSnapshots = _terminalQueueSnapshots.ToArray();
        }

        return new OpenCodeGlobalEventHubQueueSnapshot(
            Math.Max(0, Interlocked.Read(ref _pendingProductItems)),
            Math.Max(0, Interlocked.Read(ref _pendingProductLogicalBytes)),
            Math.Max(0, Interlocked.Read(ref _productItemHighWater)),
            Math.Max(0, Interlocked.Read(ref _productLogicalByteHighWater)),
            Math.Max(0, Interlocked.Read(ref _diagnosticDropCount)),
            subscribers.Select(static subscriber => subscriber.GetQueueSnapshot())
                .Concat(terminalSnapshots)
                .ToArray());
    }

    private void ThrowIfTerminalFailureLocked()
    {
        if (_terminalFailure is not null)
        {
            throw new InvalidOperationException(
                "The OpenCode global event boundary is terminal and cannot accept new subscriptions.",
                _terminalFailure);
        }
    }

    private OpenCodeGlobalEventDelivery CreateConnectedBaselineDelivery(string directory)
    {
        return OpenCodeGlobalEventDelivery.ForAll(
            directory,
            "{\"type\":\"server.connected\",\"properties\":{}}",
            diagnosticOnly: false,
            "server.connected",
            directoryMatched: true) with
        {
            ConnectionEpoch = _connectionEpoch,
            EventOrdinal = _acceptedEventOrdinal,
            LogicalByteCount = 52,
        };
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

            subscriber.Stop();
        }
        await subscriber.Completion.ConfigureAwait(false);
    }

    private ValueTask UnsubscribeCatalogAsync(CatalogSubscriber subscriber)
    {
        lock (_sync)
        {
            subscriber.IsDisposed = true;
            _catalogSubscribers.Remove(subscriber);
            subscriber.Stop();
        }
        return ValueTask.CompletedTask;
    }

    private async Task RunStreamLoopAsync(TaskCompletionSource startup, CancellationToken cancellationToken)
    {
        var startupCompleted = false;
        var startupDeadline = _timeProvider.GetUtcNow() + StartupTimeout;
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                EnsureEndpointRunning();
                await RunStreamOnceAsync(
                    startup,
                    () => startupCompleted = true,
                    initialStartupPending: !startupCompleted,
                    startupDeadline,
                    cancellationToken).ConfigureAwait(false);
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
                    if (IsTerminalTransportFailure(ex) || _timeProvider.GetUtcNow() >= startupDeadline)
                    {
                        FailActiveSubscriptions(ex);
                        startup.TrySetException(ex);
                        return;
                    }

                    await DelayBeforeReconnectAsync(cancellationToken).ConfigureAwait(false);
                    continue;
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

                if (IsTerminalTransportFailure(ex))
                {
                    EmitDiagnostic("fail-closed", null, "protocol-or-transport-terminal", DirectoryHeaderPresent, null, null, null, null, null, null, null, "fail-closed", null);
                    FailActiveSubscriptions(ex);
                    return;
                }

                EmitDiagnostic("reconnect", null, "retry-delay", DirectoryHeaderPresent, null, null, null, null, null, null, null, "reconnect", null);

                await DelayBeforeReconnectAsync(cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task DelayBeforeReconnectAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(ReconnectDelay, _timeProvider, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private static bool IsTerminalTransportFailure(Exception exception)
    {
        if (exception is OpenCodeGlobalEventEnvelopeException or InvalidDataException or DecoderFallbackException)
        {
            return true;
        }

        return exception is HttpRequestException { StatusCode: { } status }
               && status is not (HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests)
               && (int)status < 500;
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
        CatalogSubscriber[] catalogSubscribers;
        lock (_sync)
        {
            _terminalFailure ??= exception;
            subscribers = _subscribersBySessionId.Values.SelectMany(static group => group).ToArray();
            catalogSubscribers = _catalogSubscribers.ToArray();
            foreach (var subscriber in subscribers)
            {
                subscriber.Fail(exception, "hub-terminal");
            }

            foreach (var subscriber in catalogSubscribers)
            {
                subscriber.Fail(exception);
            }
        }
    }

    private void FailWorkspaceSubscriptions(string directory, Exception exception)
    {
        Subscriber[] subscribers;
        CatalogSubscriber[] catalogSubscribers;
        lock (_sync)
        {
            var existing = _workspaceTerminalFailures.FindIndex(failure =>
                _workspaceIdentityComparer.AreEquivalent(failure.Directory, directory));
            if (existing >= 0)
            {
                _workspaceTerminalFailures[existing] = new WorkspaceTerminalFailure(directory, exception);
            }
            else
            {
                _workspaceTerminalFailures.Add(new WorkspaceTerminalFailure(directory, exception));
            }

            subscribers = _subscribersBySessionId.Values
                .SelectMany(static group => group)
                .Where(subscriber => SubscriberMatchesDirectory(subscriber, directory))
                .ToArray();
            catalogSubscribers = _catalogSubscribers
                .Where(subscriber => SubscriberMatchesDirectory(subscriber, directory))
                .ToArray();
            foreach (var key in _childRoutes.Keys.Where(key => _workspaceIdentityComparer.AreEquivalent(key.Directory, directory)).ToArray())
            {
                _childRoutes.Remove(key);
            }
            foreach (var subscriber in subscribers)
            {
                subscriber.Fail(exception, "workspace-terminal");
            }

            foreach (var subscriber in catalogSubscribers)
            {
                subscriber.Fail(exception);
            }
        }
    }

    private void ThrowIfWorkspaceTerminalFailureLocked(string directory)
    {
        var failure = _workspaceTerminalFailures.LastOrDefault(candidate =>
            _workspaceIdentityComparer.AreEquivalent(candidate.Directory, directory));
        if (failure is not null)
        {
            throw new InvalidOperationException(failure.Exception.Message, failure.Exception);
        }
    }

    private async Task RunStreamOnceAsync(
        TaskCompletionSource startup,
        Action markStartupCompleted,
        bool initialStartupPending,
        DateTimeOffset startupDeadline,
        CancellationToken cancellationToken)
    {
        EnsureEndpointRunning();
        using var client = CreateHttpClient();
        var eventPath = OpenCodeSelectedEventProjection.AddToPath("/global/event");
        using var request = new HttpRequestMessage(HttpMethod.Get, eventPath);
        var connectStarted = Stopwatch.GetTimestamp();
        var connectDeadline = initialStartupPending
            ? startupDeadline
            : _timeProvider.GetUtcNow() + ReadIdleTimeout;
        using var response = await AwaitBeforeDeadlineAsync(
            token => client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token),
            connectDeadline,
            "OpenCode global event stream exceeded its connect/startup deadline.",
            cancellationToken).ConfigureAwait(false);

        var expectedRequestUri = new Uri(client.BaseAddress!, eventPath);
        try
        {
            OpenCodeSidecarConnectionSecurity.EnsureExactResponseUri(expectedRequestUri, response);
        }
        catch (InvalidOperationException ex)
        {
            throw new OpenCodeGlobalEventEnvelopeException("OpenCode global event stream redirected unexpectedly.", ex);
        }

        if (!response.IsSuccessStatusCode)
        {
            var reasonPhrase = OpenCodeSidecarConnectionSecurity.RedactSensitiveText(response.ReasonPhrase, _credentials);
            throw new HttpRequestException(
                $"OpenCode global event stream returned {(int)response.StatusCode} ({reasonPhrase}).",
                null,
                response.StatusCode);
        }

        try
        {
            OpenCodeSelectedEventProjection.RequireAcknowledgement(response);
        }
        catch (InvalidDataException ex)
        {
            throw new OpenCodeGlobalEventEnvelopeException(ex.Message, ex);
        }

        if (!string.Equals(response.Content.Headers.ContentType?.MediaType, "text/event-stream", StringComparison.OrdinalIgnoreCase))
        {
            throw new OpenCodeGlobalEventEnvelopeException("OpenCode global event stream did not return text/event-stream content.");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var reader = new StreamReader(
            stream,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true),
            detectEncodingFromByteOrderMarks: false,
            bufferSize: 4_096,
            leaveOpen: true);
        var boundedReader = new BoundedSseLineReader(reader, MaxPhysicalLineBytes);
        var builder = new StringBuilder();
        var eventDataBytes = 0;
        var receivedFirstEvent = false;
        var connectionEpoch = 0L;
        var completeEventDeadline = connectDeadline;
        EmitDiagnostic("connect", null, "connected", DirectoryHeaderPresent, null, null, null, null, null, null, null, null, Stopwatch.GetElapsedTime(connectStarted, Stopwatch.GetTimestamp()).TotalMilliseconds);

        while (!cancellationToken.IsCancellationRequested)
        {
            EnsureEndpointRunning();
            var line = await AwaitBeforeDeadlineAsync(
                boundedReader.ReadLineAsync,
                completeEventDeadline,
                receivedFirstEvent
                    ? "OpenCode global event stream exceeded its complete-event read-idle deadline."
                    : "OpenCode global event stream exceeded its first-event startup deadline.",
                cancellationToken).ConfigureAwait(false);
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
                    var delivery = ParseEnvelope(data, firstEvent: !receivedFirstEvent) with
                    {
                        LogicalByteCount = eventDataBytes,
                    };
                    eventDataBytes = 0;
                    if (!receivedFirstEvent)
                    {
                        if (!string.Equals(delivery.EventType, "server.connected", StringComparison.Ordinal)
                            || delivery.Ignored)
                        {
                            throw new OpenCodeGlobalEventEnvelopeException("OpenCode global event stream did not begin with server.connected.");
                        }

                        lock (_sync)
                        {
                            connectionEpoch = ++_connectionEpoch;
                            _acceptedEventOrdinal = 0;
                            _childRoutes.Clear();
                        }
                    }
                    else if (string.Equals(delivery.EventType, "server.connected", StringComparison.Ordinal))
                    {
                        throw new OpenCodeGlobalEventEnvelopeException("OpenCode global event stream emitted duplicate server.connected.");
                    }

                    if (!delivery.Ignored)
                    {
                        lock (_sync)
                        {
                            delivery = delivery with
                            {
                                ConnectionEpoch = connectionEpoch,
                                EventOrdinal = ++_acceptedEventOrdinal,
                            };
                        }
                    }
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
                    if (delivery.EventType == "server.instance.disposed")
                    {
                        var terminalFailure = new InvalidOperationException("The managed OpenCode workspace instance was disposed unexpectedly.");
                        FailWorkspaceSubscriptions(delivery.Directory!, terminalFailure);
                        completeEventDeadline = _timeProvider.GetUtcNow() + ReadIdleTimeout;
                        continue;
                    }

                    if (delivery.EventType == "global.disposed")
                    {
                        var terminalFailure = new InvalidOperationException("The managed OpenCode global service was disposed unexpectedly.");
                        FailActiveSubscriptions(terminalFailure);
                        throw new OpenCodeGlobalEventEnvelopeException(terminalFailure.Message, terminalFailure);
                    }

                    await DispatchAsync(delivery, cancellationToken).ConfigureAwait(false);
                    completeEventDeadline = _timeProvider.GetUtcNow() + ReadIdleTimeout;
                }

                continue;
            }

            if (!line.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var dataSegment = line.AsSpan(5);
            if (!dataSegment.IsEmpty && dataSegment[0] == ' ')
            {
                dataSegment = dataSegment[1..];
            }

            var separatorLength = builder.Length > 0 ? 1 : 0;
            var dataBytes = Encoding.UTF8.GetByteCount(dataSegment);
            if (eventDataBytes > MaxEventDataBytes - separatorLength - dataBytes)
            {
                throw new InvalidDataException("OpenCode global event stream payload exceeds the safe event byte limit.");
            }

            var newCodeUnits = (long)builder.Length + separatorLength + dataSegment.Length;
            if (newCodeUnits > MaxEventCodeUnits || newCodeUnits * sizeof(char) > 192L * 1024 * 1024)
            {
                throw new InvalidDataException("OpenCode global event stream payload exceeds the safe normalized event limit.");
            }

            if (separatorLength != 0)
            {
                eventDataBytes++;
                builder.Append('\n');
            }

            builder.Append(dataSegment);
            eventDataBytes += dataBytes;
        }
    }

    private async Task<T> AwaitBeforeDeadlineAsync<T>(
        Func<CancellationToken, Task<T>> operationFactory,
        DateTimeOffset deadline,
        string timeoutMessage,
        CancellationToken cancellationToken)
    {
        var remaining = deadline - _timeProvider.GetUtcNow();
        if (remaining <= TimeSpan.Zero)
        {
            throw new IOException(timeoutMessage);
        }

        using var operationCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var operation = operationFactory(operationCts.Token);
        try
        {
            return await operation.WaitAsync(remaining, _timeProvider, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException ex)
        {
            await operationCts.CancelAsync().ConfigureAwait(false);
            _ = operation.ContinueWith(
                static task => _ = task.Exception,
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
            throw new IOException(timeoutMessage, ex);
        }
    }

    private HttpClient CreateHttpClient()
    {
        var client = _httpClientFactory?.Invoke(_endpoint)
            ?? OpenCodeSidecarConnectionSecurity.CreateNoRedirectHttpClient(_endpoint);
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
            using var document = JsonDocument.Parse(data, new JsonDocumentOptions
            {
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow,
                MaxDepth = 64,
            });
            var root = document.RootElement;
            ValidateNoDuplicateJsonProperties(root);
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
            var eventId = GetOptionalString(payload, "id");
            if (!string.IsNullOrWhiteSpace(eventId))
            {
                eventId = ValidateBoundedIdentity(eventId, "event identity");
            }

            string? eventDirectory = null;
            var hasDirectory = root.TryGetProperty("directory", out var directoryProperty)
                && directoryProperty.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(directoryProperty.GetString());
            if (!hasDirectory)
            {
                if (!IsDirectorylessServerEvent(type))
                {
                    if (IsSelectedProductEvent(type))
                    {
                        throw CreateInvalidEnvelope(firstEvent, "OpenCode global event envelope is missing its required directory.");
                    }

                    return OpenCodeGlobalEventDelivery.IgnoreEvent(type, "missing-directory", directoryMatched: false);
                }
            }
            else
            {
                eventDirectory = NormalizeRequestDirectory(ValidateBoundedIdentity(directoryProperty.GetString(), "envelope directory"));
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

            if (type is "server.instance.disposed" or "global.disposed")
            {
                return OpenCodeGlobalEventDelivery.ForAll(eventDirectory, payload.GetRawText(), diagnosticOnly: false, type, DirectoryMatches(eventDirectory));
            }

            if (IsSyncVariant(type, payload)
                || type is "session.diff" or "permission.updated")
            {
                return OpenCodeGlobalEventDelivery.IgnoreEvent(type, "diagnostic-only", DirectoryMatches(eventDirectory), diagnosticDirectory: eventDirectory);
            }

            if (!payload.TryGetProperty("properties", out var properties)
                || properties.ValueKind != JsonValueKind.Object)
            {
                if (IsSelectedProductEvent(type))
                {
                    throw CreateInvalidEnvelope(firstEvent, "OpenCode global event envelope is missing required properties.");
                }

                return OpenCodeGlobalEventDelivery.IgnoreEvent(type, "missing-properties", DirectoryMatches(eventDirectory), diagnosticDirectory: eventDirectory);
            }

            var sessionId = TryGetSessionId(properties);
            var nestedSessionId = GetNestedSessionId(type, properties);
            if (!string.IsNullOrWhiteSpace(sessionId.AuthoritativeValue)
                && !string.IsNullOrWhiteSpace(nestedSessionId)
                && !string.Equals(sessionId.AuthoritativeValue, nestedSessionId, StringComparison.Ordinal))
            {
                throw CreateInvalidEnvelope(firstEvent, "OpenCode global event envelope contains contradictory session identity.");
            }

            var authoritativeSessionId = sessionId.AuthoritativeValue ?? nestedSessionId;
            var parentSessionId = GetLifecycleParentSessionId(type, properties);
            ValidateLifecycleDirectory(type, properties, eventDirectory, firstEvent);
            var parentEligible = IsParentConsumableEvent(type, properties);

            if (!IsSelectedProductEvent(type))
            {
                return OpenCodeGlobalEventDelivery.IgnoreEvent(type, "unsupported-event", DirectoryMatches(eventDirectory), diagnosticDirectory: eventDirectory);
            }

            if (!string.IsNullOrWhiteSpace(authoritativeSessionId))
            {
                return OpenCodeGlobalEventDelivery.ForSession(
                    eventDirectory,
                    authoritativeSessionId!,
                    payload.GetRawText(),
                    type,
                    DirectoryMatches(eventDirectory),
                    sessionId.Source ?? GetNestedSessionIdSource(type),
                    sessionId.HasSessionID,
                    sessionId.HasSessionId) with
                {
                    EventId = eventId,
                    ParentSessionId = parentSessionId,
                    ParentEligible = parentEligible,
                    CatalogInvalidation = IsCatalogInvalidationEvent(type),
                };
            }

            if (!string.IsNullOrWhiteSpace(sessionId.ObservedLowercaseValue))
            {
                throw CreateInvalidEnvelope(firstEvent, "OpenCode global event envelope does not contain an authoritative session identity.");
            }

            if (string.Equals(type, "session.error", StringComparison.Ordinal))
            {
                return OpenCodeGlobalEventDelivery.IgnoreEvent(
                    type,
                    "diagnostic-only-sessionless-error",
                    DirectoryMatches(eventDirectory),
                    diagnosticDirectory: eventDirectory);
            }

            throw CreateInvalidEnvelope(firstEvent, "OpenCode global event envelope is missing its required session identity.");
        }
        catch (JsonException ex)
        {
            EmitDiagnostic("parse", null, "envelope-error", DirectoryHeaderPresent, null, null, null, null, null, null, null, "parse-or-envelope-error", null);
            throw CreateInvalidEnvelope(firstEvent, "OpenCode global event stream emitted malformed JSON.", ex);
        }
    }

    private static Exception CreateInvalidEnvelope(bool firstEvent, string message, Exception? inner = null)
    {
        return new OpenCodeGlobalEventEnvelopeException(message, inner);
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
        Subscriber[] allSubscribers;
        CatalogSubscriber[] catalogSubscribers;
        HashSet<Subscriber>? sessionIdDirectoryMismatchToleratedSubscribers = null;
        HashSet<Subscriber>? parentRouteRetractionSubscribers = null;
        var directoryMismatchDrop = false;
        lock (_sync)
        {
            if (_disposed)
            {
                return Task.CompletedTask;
            }
            allSubscribers = _subscribersBySessionId.Values.SelectMany(static group => group).ToArray();

            if (delivery.SessionId is null)
            {
                var candidates = _subscribersBySessionId.Values.SelectMany(static group => group).ToArray();
                subscribers = candidates.Where(subscriber => SubscriberMatchesDirectory(subscriber, delivery.Directory)).ToArray();
                directoryMismatchDrop = subscribers.Length == 0 && candidates.Length > 0 && delivery.Directory is not null;
            }
            else
            {
                var selected = new HashSet<Subscriber>();
                if (_subscribersBySessionId.TryGetValue(delivery.SessionId, out var group))
                {
                    var candidates = group.ToArray();
                    foreach (var candidate in candidates.Where(subscriber => SubscriberMatchesDirectory(subscriber, delivery.Directory)))
                    {
                        selected.Add(candidate);
                    }

                    if (selected.Count == 0 && candidates.Length > 0 && HasAuthoritativeSessionId(delivery))
                    {
                        foreach (var candidate in candidates)
                        {
                            selected.Add(candidate);
                        }

                        if (delivery.Directory is not null)
                        {
                            sessionIdDirectoryMismatchToleratedSubscribers = candidates.ToHashSet();
                        }
                    }
                    else
                    {
                        directoryMismatchDrop = selected.Count == 0 && candidates.Length > 0 && delivery.Directory is not null;
                    }
                }

                var parentResolution = ResolveParentSessionIdLocked(delivery);
                var parentSessionId = parentResolution.CurrentParentSessionId;
                if (delivery.ParentEligible
                    && !string.IsNullOrWhiteSpace(parentSessionId)
                    && _subscribersBySessionId.TryGetValue(parentSessionId, out var parentGroup))
                {
                    foreach (var parentSubscriber in parentGroup.Where(subscriber => SubscriberMatchesDirectory(subscriber, delivery.Directory)))
                    {
                        selected.Add(parentSubscriber);
                    }
                }

                if (!string.IsNullOrWhiteSpace(parentResolution.FormerParentSessionId)
                    && _subscribersBySessionId.TryGetValue(parentResolution.FormerParentSessionId, out var formerParentGroup))
                {
                    parentRouteRetractionSubscribers = [];
                    foreach (var formerParentSubscriber in formerParentGroup.Where(subscriber => SubscriberMatchesDirectory(subscriber, delivery.Directory)))
                    {
                        selected.Add(formerParentSubscriber);
                        parentRouteRetractionSubscribers.Add(formerParentSubscriber);
                    }
                }

                subscribers = selected.ToArray();
            }

            catalogSubscribers = IsCatalogDelivery(delivery)
                ? _catalogSubscribers
                    .Where(subscriber => SubscriberMatchesDirectory(subscriber, delivery.Directory))
                    .ToArray()
                : [];
            if (subscribers.Length > 0)
            {
                directoryMismatchDrop = false;
            }

            foreach (var subscriber in subscribers)
            {
                var subscriberSessionIdDirectoryMismatchTolerated = sessionIdDirectoryMismatchToleratedSubscribers?.Contains(subscriber) == true;
                var subscriberDelivery = CreateSubscriberDelivery(delivery, subscriber, subscriberSessionIdDirectoryMismatchTolerated) with
                {
                    ParentRouteRetraction = parentRouteRetractionSubscribers?.Contains(subscriber) == true,
                };
                subscriber.TryEnqueue(subscriberDelivery);
            }

            foreach (var subscriber in catalogSubscribers)
            {
                subscriber.TryEnqueue(new OpenCodeGlobalEventCatalogSignal(
                    delivery.EventType!,
                    delivery.SessionId,
                    delivery.Directory,
                    delivery.ConnectionEpoch));
            }
        }

        var incident = subscribers
            .Select(static subscriber => subscriber.GetIncidentRecorder())
            .FirstOrDefault(static recorder => recorder is not null);
        if (incident is not null && OpenCodeCompactionIncidentRecorder.IsRelevantEventType(delivery.EventType))
        {
            incident.Record("hub.route", "selected", new Dictionary<string, object?>
            {
                ["selectedSubscribers"] = subscribers.Length,
                ["startedSubscribers"] = allSubscribers.Length,
            }, delivery.EventType, delivery.EventId, delivery.ConnectionEpoch, delivery.EventOrdinal);
            foreach (var subscriber in allSubscribers)
            {
                var snapshot = subscriber.GetQueueSnapshot();
                incident.Record("hub.sibling", "summary", new Dictionary<string, object?>
                {
                    ["subscriberToken"] = incident.Opaque("subscriber", subscriber.SessionId),
                    ["selected"] = subscribers.Contains(subscriber),
                    ["pendingItems"] = snapshot.PendingItems,
                    ["processing"] = snapshot.Processing,
                }, delivery.EventType, delivery.EventId, delivery.ConnectionEpoch, delivery.EventOrdinal);
            }
        }

        var sessionIdDirectoryMismatchTolerated = sessionIdDirectoryMismatchToleratedSubscribers is { Count: > 0 };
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

    private ParentRouteResolution ResolveParentSessionIdLocked(OpenCodeGlobalEventDelivery delivery)
    {
        if (string.IsNullOrWhiteSpace(delivery.SessionId) || delivery.Directory is null)
        {
            return default;
        }

        var key = new ChildRouteKey(delivery.Directory, delivery.SessionId);
        var lifecycle = delivery.EventType is "session.created" or "session.updated" or "session.deleted";
        if (lifecycle)
        {
            var existingParent = _childRoutes.TryGetValue(key, out var existing)
                ? existing.ResolveParent(delivery.ConnectionEpoch)
                : null;
            var selectedParent = delivery.ParentSessionId ?? existingParent;
            if (delivery.EventType == "session.deleted")
            {
                existing ??= new ChildRouteState();
                existing.LifecycleClaim = null;
                existing.SnapshotClaims.Clear();
                existing.Tombstone = new ChildRouteObservation(delivery.ConnectionEpoch, delivery.EventOrdinal);
                _childRoutes[key] = existing;
                RemoveParentRoutesLocked(delivery.SessionId, delivery.ConnectionEpoch, delivery.EventOrdinal);
                return new ParentRouteResolution(null, selectedParent);
            }

            if (delivery.ParentSessionId is null)
            {
                existing ??= new ChildRouteState();
                existing.LifecycleClaim = null;
                existing.SnapshotClaims.Clear();
                existing.Tombstone = new ChildRouteObservation(delivery.ConnectionEpoch, delivery.EventOrdinal);
                _childRoutes[key] = existing;
                return new ParentRouteResolution(null, existingParent);
            }

            existing ??= new ChildRouteState();
            foreach (var staleParent in existing.SnapshotClaims
                         .Where(pair => pair.Value.ConnectionEpoch != delivery.ConnectionEpoch
                             || pair.Value.ObservationOrdinal < delivery.EventOrdinal)
                         .Select(static pair => pair.Key)
                         .ToArray())
            {
                existing.SnapshotClaims.Remove(staleParent);
            }

            existing.LifecycleClaim = new ChildRouteClaim(
                delivery.ParentSessionId,
                delivery.ConnectionEpoch,
                delivery.EventOrdinal,
                ChildRouteSource.Lifecycle);
            existing.Tombstone = null;
            _childRoutes[key] = existing;
            var currentParent = existing.ResolveParent(delivery.ConnectionEpoch);
            return new ParentRouteResolution(
                currentParent,
                !string.IsNullOrWhiteSpace(existingParent)
                && !string.Equals(existingParent, currentParent, StringComparison.Ordinal)
                    ? existingParent
                    : null);
        }

        return new ParentRouteResolution(
            _childRoutes.TryGetValue(key, out var route)
                ? route.ResolveParent(delivery.ConnectionEpoch)
                : null,
            null);
    }

    private void RemoveParentRoutesLocked(string parentSessionId, long connectionEpoch, long eventOrdinal)
    {
        foreach (var pair in _childRoutes.ToArray())
        {
            var state = pair.Value;
            var removed = state.SnapshotClaims.Remove(parentSessionId);
            if (string.Equals(state.LifecycleClaim?.ParentSessionId, parentSessionId, StringComparison.Ordinal))
            {
                state.LifecycleClaim = null;
                removed = true;
            }

            if (removed)
            {
                state.Tombstone = new ChildRouteObservation(connectionEpoch, eventOrdinal);
            }

            RemoveEmptyRouteStateLocked(pair.Key, state);
        }
    }

    private void RemoveEmptyRouteStateLocked(ChildRouteKey key, ChildRouteState state)
    {
        if (state.LifecycleClaim is null && state.SnapshotClaims.Count == 0 && state.Tombstone is null)
        {
            _childRoutes.Remove(key);
        }
    }

    private static bool IsCatalogDelivery(OpenCodeGlobalEventDelivery delivery)
    {
        return delivery.CatalogInvalidation
               || delivery.EventType is "server.connected" or "server.instance.disposed" or "global.disposed";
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

    private bool SubscriberMatchesDirectory(CatalogSubscriber subscriber, string? deliveryDirectory)
    {
        return deliveryDirectory is null || RequestDirectoriesAreEquivalent(subscriber.NormalizedDirectory, deliveryDirectory);
    }

    private static bool IsDirectorylessServerEvent(string type)
    {
        return string.Equals(type, "server.connected", StringComparison.Ordinal)
               || string.Equals(type, "server.heartbeat", StringComparison.Ordinal)
               || string.Equals(type, "global.disposed", StringComparison.Ordinal);
    }

    private static bool IsCatalogInvalidationEvent(string type)
    {
        return string.Equals(type, "session.created", StringComparison.Ordinal)
               || string.Equals(type, "session.updated", StringComparison.Ordinal)
               || string.Equals(type, "session.deleted", StringComparison.Ordinal);
    }

    private static bool IsParentConsumableEvent(string type, JsonElement properties)
    {
        if (type is "session.created" or "session.updated" or "session.deleted"
            or "message.updated" or "session.status"
            or "permission.asked" or "permission.replied"
            or "question.asked" or "question.replied" or "question.rejected")
        {
            return true;
        }

        if (type != "message.part.updated"
            || !properties.TryGetProperty("part", out var part)
            || part.ValueKind != JsonValueKind.Object
            || !string.Equals(GetOptionalString(part, "type"), "tool", StringComparison.Ordinal))
        {
            return false;
        }

        return HasBoundedIdentity(part, "id")
               && HasBoundedIdentity(part, "messageID")
               && HasBoundedIdentity(part, "sessionID")
               && HasBoundedIdentity(part, "callID")
               && part.TryGetProperty("state", out var state)
               && state.ValueKind == JsonValueKind.Object;
    }

    private static bool IsSelectedProductEvent(string type)
    {
        return type is "server.instance.disposed" or "global.disposed"
            or "session.status" or "session.idle"
            or "message.updated" or "message.part.updated" or "message.part.delta"
            or "message.removed" or "message.part.removed"
            or "permission.asked" or "permission.replied"
            or "question.asked" or "question.replied" or "question.rejected"
            or "todo.updated" or "session.updated" or "session.created" or "session.deleted"
            or "session.compacted" or "session.transcript.reconciled" or "session.error";
    }

    private static bool HasBoundedIdentity(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property))
        {
            return false;
        }

        if (property.ValueKind != JsonValueKind.String)
        {
            throw new JsonException($"OpenCode global event {propertyName} has an invalid identity type.");
        }

        _ = ValidateBoundedIdentity(property.GetString(), propertyName);
        return true;
    }

    private bool DirectoryHeaderPresent => !string.IsNullOrWhiteSpace(_requestDirectory);

    private static GlobalEventSessionIdExtraction TryGetSessionId(JsonElement properties)
    {
        if (properties.ValueKind == JsonValueKind.Object)
        {
            var hasSessionID = false;
            var hasSessionId = false;
            string? authoritativeValue = null;
            string? observedLowercaseValue = null;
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

                if (property.Value.ValueKind != JsonValueKind.String
                    || string.IsNullOrWhiteSpace(property.Value.GetString()))
                {
                    throw new JsonException($"OpenCode global event {property.Name} has an invalid identity value.");
                }

                var sessionId = ValidateBoundedIdentity(property.Value.GetString(), property.Name);

                if (property.Name == "sessionID")
                {
                    authoritativeValue = sessionId;
                }
                else
                {
                    observedLowercaseValue = sessionId;
                }
            }

            if (authoritativeValue is not null
                && observedLowercaseValue is not null
                && !string.Equals(authoritativeValue, observedLowercaseValue, StringComparison.Ordinal))
            {
                throw new JsonException("Conflicting sessionID and sessionId aliases are not allowed.");
            }

            return new GlobalEventSessionIdExtraction(
                authoritativeValue,
                authoritativeValue is not null
                    ? "properties.sessionID"
                    : observedLowercaseValue is not null
                        ? "properties.sessionId"
                        : null,
                hasSessionID,
                hasSessionId,
                observedLowercaseValue);
        }

        return new GlobalEventSessionIdExtraction(null, null, false, false, null);
    }

    private static string? GetNestedSessionId(string type, JsonElement properties)
    {
        if (type is "session.created" or "session.updated" or "session.deleted")
        {
            return properties.TryGetProperty("info", out var info) && info.ValueKind == JsonValueKind.Object
                ? GetOptionalBoundedIdentity(info, "id")
                : null;
        }

        if (type == "message.updated")
        {
            return properties.TryGetProperty("info", out var info) && info.ValueKind == JsonValueKind.Object
                ? GetOptionalBoundedIdentity(info, "sessionID")
                : null;
        }

        if (type is "message.part.updated" or "message.part.delta" or "message.part.removed")
        {
            return properties.TryGetProperty("part", out var part) && part.ValueKind == JsonValueKind.Object
                ? GetOptionalBoundedIdentity(part, "sessionID")
                : null;
        }

        return null;
    }

    private static string? GetNestedSessionIdSource(string type)
    {
        return type switch
        {
            "session.created" or "session.updated" or "session.deleted" => "properties.info.id",
            "message.updated" => "properties.info.sessionID",
            "message.part.updated" or "message.part.delta" or "message.part.removed" => "properties.part.sessionID",
            _ => null,
        };
    }

    private static string? GetLifecycleParentSessionId(string type, JsonElement properties)
    {
        if (type is not ("session.created" or "session.updated" or "session.deleted")
            || !properties.TryGetProperty("info", out var info)
            || info.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return GetOptionalBoundedIdentity(info, "parentID");
    }

    private void ValidateLifecycleDirectory(string type, JsonElement properties, string? eventDirectory, bool firstEvent)
    {
        if (type is not ("session.created" or "session.updated" or "session.deleted")
            || eventDirectory is null
            || !properties.TryGetProperty("info", out var info)
            || info.ValueKind != JsonValueKind.Object
            || GetOptionalBoundedIdentity(info, "directory") is not { } nestedDirectory)
        {
            return;
        }

        if (!RequestDirectoriesAreEquivalent(eventDirectory, NormalizeRequestDirectory(nestedDirectory)))
        {
            throw CreateInvalidEnvelope(firstEvent, "OpenCode global event lifecycle directory conflicts with its envelope directory.");
        }
    }

    private static void ValidateNoDuplicateJsonProperties(JsonElement element)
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
                        throw new JsonException($"Duplicate JSON property '{property.Name}' is not allowed.");
                    }

                    ValidateNoDuplicateJsonProperties(property.Value);
                }

                break;
            }
            case JsonValueKind.Array:
            {
                foreach (var item in element.EnumerateArray())
                {
                    ValidateNoDuplicateJsonProperties(item);
                }

                break;
            }
        }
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
        var diagnostic = new OpenCodeGlobalEventHubDiagnosticEvent(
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
            deliverySessionId);
        DiagnosticObserver[] observers;
        lock (_sync)
        {
            observers = _diagnosticObservers.ToArray();
        }

        foreach (var observer in observers)
        {
            observer.Publish(diagnostic);
        }
    }

    private void OnProductEnqueued(long logicalBytes)
    {
        var items = Interlocked.Increment(ref _pendingProductItems);
        var bytes = Interlocked.Add(ref _pendingProductLogicalBytes, logicalBytes);
        UpdateHighWater(ref _productItemHighWater, items);
        UpdateHighWater(ref _productLogicalByteHighWater, bytes);
    }

    private void OnProductDequeued(long logicalBytes)
    {
        Interlocked.Decrement(ref _pendingProductItems);
        Interlocked.Add(ref _pendingProductLogicalBytes, -logicalBytes);
    }

    private void OnSubscriberTerminated(Subscriber subscriber, Exception? exception)
    {
        lock (_sync)
        {
            _terminalQueueSnapshots.Enqueue(subscriber.GetQueueSnapshot());
            while (_terminalQueueSnapshots.Count > 64)
            {
                _terminalQueueSnapshots.Dequeue();
            }

            if (_subscribersBySessionId.TryGetValue(subscriber.SessionId, out var subscribers))
            {
                subscribers.Remove(subscriber);
                if (subscribers.Count == 0)
                {
                    _subscribersBySessionId.Remove(subscriber.SessionId);
                }
            }
        }

        if (exception is null)
        {
            subscriber.Subscription?.Complete();
        }
        else
        {
            subscriber.Subscription?.Fail(exception);
        }
    }

    private static void UpdateHighWater(ref long target, long value)
    {
        var observed = Interlocked.Read(ref target);
        while (value > observed)
        {
            var exchanged = Interlocked.CompareExchange(ref target, value, observed);
            if (exchanged == observed)
            {
                return;
            }

            observed = exchanged;
        }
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

    private static string? GetOptionalBoundedIdentity(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property))
        {
            return null;
        }

        if (property.ValueKind != JsonValueKind.String)
        {
            throw new JsonException($"OpenCode global event {propertyName} has an invalid identity type.");
        }

        return ValidateBoundedIdentity(property.GetString(), propertyName);
    }

    private static string ValidateBoundedIdentity(string? value, string description)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > MaxIdentityCodeUnits)
        {
            throw new JsonException($"OpenCode global event {description} exceeds its valid identity contract.");
        }

        return value;
    }

    private sealed class BoundedSseLineReader
    {
        private readonly TextReader _reader;
        private readonly int _maxLineBytes;
        private readonly char[] _buffer = new char[4_096];
        private int _bufferOffset;
        private int _bufferLength;

        public BoundedSseLineReader(TextReader reader, int maxLineBytes)
        {
            _reader = reader;
            _maxLineBytes = maxLineBytes;
        }

        public async Task<string?> ReadLineAsync(CancellationToken cancellationToken)
        {
            var line = new StringBuilder(4_096);
            var encodedBytes = 0;
            var pendingHighSurrogate = false;
            while (true)
            {
                if (_bufferOffset >= _bufferLength)
                {
                    _bufferLength = await _reader.ReadAsync(_buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
                    _bufferOffset = 0;
                    if (_bufferLength == 0)
                    {
                        if (pendingHighSurrogate)
                        {
                            throw new InvalidDataException("OpenCode global event stream line contains an incomplete Unicode scalar.");
                        }

                        return line.Length == 0 ? null : line.ToString();
                    }
                }

                var character = _buffer[_bufferOffset++];
                if (character == '\n')
                {
                    if (pendingHighSurrogate)
                    {
                        throw new InvalidDataException("OpenCode global event stream line contains an incomplete Unicode scalar.");
                    }

                    if (line.Length > 0 && line[^1] == '\r')
                    {
                        line.Length--;
                    }

                    return line.ToString();
                }

                if (char.IsHighSurrogate(character))
                {
                    if (pendingHighSurrogate)
                    {
                        throw new InvalidDataException("OpenCode global event stream line contains invalid Unicode scalars.");
                    }

                    pendingHighSurrogate = true;
                }
                else if (char.IsLowSurrogate(character))
                {
                    if (!pendingHighSurrogate)
                    {
                        throw new InvalidDataException("OpenCode global event stream line contains invalid Unicode scalars.");
                    }

                    encodedBytes += 4;
                    pendingHighSurrogate = false;
                }
                else
                {
                    if (pendingHighSurrogate)
                    {
                        throw new InvalidDataException("OpenCode global event stream line contains invalid Unicode scalars.");
                    }

                    encodedBytes += character switch
                    {
                        <= '\u007f' => 1,
                        <= '\u07ff' => 2,
                        _ => 3,
                    };
                }

                if (encodedBytes > _maxLineBytes)
                {
                    throw new InvalidDataException("OpenCode global event stream line exceeds the safe byte limit.");
                }

                line.Append(character);
            }
        }
    }

    private sealed class DiagnosticObserver
    {
        private readonly object _lifetimeSync = new();
        private readonly Action<OpenCodeGlobalEventHubDiagnosticEvent> _handler;
        private readonly Channel<OpenCodeGlobalEventHubDiagnosticEvent> _pending;
        private readonly CancellationTokenSource _cts;
        private readonly Task _worker;
        private readonly Action _onDropped;
        private bool _ctsDisposed;
        private int _stopped;

        public DiagnosticObserver(
            Action<OpenCodeGlobalEventHubDiagnosticEvent> handler,
            CancellationToken hubToken,
            Action onDropped)
        {
            _handler = handler;
            _onDropped = onDropped;
            _pending = Channel.CreateBounded<OpenCodeGlobalEventHubDiagnosticEvent>(new BoundedChannelOptions(256)
            {
                SingleReader = true,
                SingleWriter = false,
                FullMode = BoundedChannelFullMode.Wait,
                AllowSynchronousContinuations = false,
            });
            _cts = CancellationTokenSource.CreateLinkedTokenSource(hubToken);
            _worker = Task.Run(RunAsync);
            _ = _worker.ContinueWith(
                static task => _ = task.Exception,
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        public bool Matches(Action<OpenCodeGlobalEventHubDiagnosticEvent> handler) => _handler == handler;

        public void Publish(OpenCodeGlobalEventHubDiagnosticEvent diagnostic)
        {
            if (Volatile.Read(ref _stopped) == 0)
            {
                if (!_pending.Writer.TryWrite(diagnostic))
                {
                    _pending.Reader.TryRead(out _);
                    _onDropped();
                    _pending.Writer.TryWrite(diagnostic);
                }
            }
        }

        public void Stop()
        {
            if (Interlocked.Exchange(ref _stopped, 1) != 0)
            {
                return;
            }

            _pending.Writer.TryComplete();
            lock (_lifetimeSync)
            {
                if (!_ctsDisposed)
                {
                    _cts.Cancel();
                }
            }
        }

        private async Task RunAsync()
        {
            try
            {
                await foreach (var diagnostic in _pending.Reader.ReadAllAsync(_cts.Token).ConfigureAwait(false))
                {
                    try
                    {
                        _handler(diagnostic);
                    }
                    catch
                    {
                    }
                }
            }
            catch (OperationCanceledException) when (_cts.IsCancellationRequested)
            {
            }
            finally
            {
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

    private sealed class CatalogSubscriber
    {
        private readonly Func<OpenCodeGlobalEventCatalogSignal, CancellationToken, Task> _handler;
        private readonly CancellationTokenSource _cts;
        private readonly BoundedSemanticObserverLane<OpenCodeGlobalEventCatalogSignal> _lane;
        private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _stopped;

        public CatalogSubscriber(
            string normalizedDirectory,
            Func<OpenCodeGlobalEventCatalogSignal, CancellationToken, Task> handler,
            CancellationToken hubCancellationToken)
        {
            NormalizedDirectory = normalizedDirectory;
            _handler = handler;
            _cts = CancellationTokenSource.CreateLinkedTokenSource(hubCancellationToken);
            _lane = new BoundedSemanticObserverLane<OpenCodeGlobalEventCatalogSignal>(
                4,
                static signal => signal.EventType == "server.connected" ? "connected" : "sessions",
                static (existing, next) => new OpenCodeGlobalEventCatalogSignal(
                    next.EventType,
                    string.Equals(existing.SessionId, next.SessionId, StringComparison.Ordinal) ? next.SessionId : null,
                    next.Directory,
                    Math.Max(existing.ConnectionEpoch, next.ConnectionEpoch)),
                Dispatch);
        }

        public string NormalizedDirectory { get; }

        public OpenCodeGlobalEventSubscription? Subscription { get; set; }

        public Task Completion => _completion.Task;

        public bool IsDisposed { get; set; }

        public void TryEnqueue(OpenCodeGlobalEventCatalogSignal signal)
        {
            if (Volatile.Read(ref _stopped) == 0)
            {
                _lane.Publish(signal);
            }
        }

        public void Stop()
        {
            if (Interlocked.Exchange(ref _stopped, 1) != 0)
            {
                return;
            }

            _lane.Stop();
            _cts.Cancel();
            _completion.TrySetResult();
            Subscription?.Complete();
        }

        public void Fail(Exception exception)
        {
            if (Interlocked.Exchange(ref _stopped, 1) != 0)
            {
                return;
            }

            _lane.Stop();
            _cts.Cancel();
            _completion.TrySetException(exception);
            Subscription?.Fail(exception);
        }

        private void Dispatch(OpenCodeGlobalEventCatalogSignal signal)
        {
            try
            {
                _handler(signal, _cts.Token).GetAwaiter().GetResult();
            }
            catch (OperationCanceledException) when (_cts.IsCancellationRequested)
            {
            }
            catch
            {
            }
        }
    }

    private sealed class Subscriber
    {
        private readonly object _lifetimeSync = new();
        private readonly object _watermarkSync = new();
        private readonly Func<OpenCodeGlobalEventDelivery, CancellationToken, Task> _handler;
        private readonly Channel<OpenCodeGlobalEventDelivery> _deliveries;
        private readonly CancellationTokenSource _cts;
        private readonly Action<long> _onEnqueued;
        private readonly Action<long> _onDequeued;
        private readonly Action<Subscriber, Exception?> _onTerminated;
        private readonly Func<OpenCodeCompactionIncidentRecorder?>? _incidentRecorder;
        private readonly Task _worker;
        private bool _ctsDisposed;
        private int _stopped;
        private long _pendingItems;
        private long _pendingLogicalBytes;
        private long _itemHighWater;
        private long _logicalByteHighWater;
        private int _processing;
        private int _completed;
        private string? _terminalReason;
        private long _unreadAtTerminal;
        private Exception? _terminalException;
        private OpenCodeGlobalEventWatermark _enqueuedWatermark;
        private OpenCodeGlobalEventWatermark _appliedWatermark;
        private TaskCompletionSource _watermarkAdvanced = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Subscriber(
            string normalizedDirectory,
            string sessionId,
            Func<OpenCodeGlobalEventDelivery, CancellationToken, Task> handler,
            CancellationToken hubCancellationToken,
            Action<long> onEnqueued,
            Action<long> onDequeued,
            Action<Subscriber, Exception?> onTerminated,
            Func<OpenCodeCompactionIncidentRecorder?>? incidentRecorder)
        {
            NormalizedDirectory = normalizedDirectory;
            SessionId = sessionId;
            _handler = handler;
            _onEnqueued = onEnqueued;
            _onDequeued = onDequeued;
            _onTerminated = onTerminated;
            _incidentRecorder = incidentRecorder;
            _deliveries = Channel.CreateUnbounded<OpenCodeGlobalEventDelivery>(new UnboundedChannelOptions
            {
                SingleReader = true,
                SingleWriter = true,
                AllowSynchronousContinuations = false,
            });
            _cts = new CancellationTokenSource();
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
            if (Volatile.Read(ref _stopped) != 0)
            {
                return false;
            }

            var incident = GetIncidentRecorder();
            if (incident is not null && OpenCodeCompactionIncidentRecorder.IsRelevantEventType(delivery.EventType))
            {
                delivery = delivery with
                {
                    IncidentRecorder = incident,
                    SubscriberToken = incident.Opaque("subscriber", SessionId),
                };
                incident.Record("hub.subscriber", "selected", new Dictionary<string, object?>
                {
                    ["subscriberToken"] = delivery.SubscriberToken,
                }, delivery.EventType, delivery.EventId, delivery.ConnectionEpoch, delivery.EventOrdinal);
            }

            var logicalBytes = Math.Max(0, delivery.LogicalByteCount);
            var pendingItems = Interlocked.Increment(ref _pendingItems);
            var pendingBytes = Interlocked.Add(ref _pendingLogicalBytes, logicalBytes);
            UpdateHighWater(ref _itemHighWater, pendingItems);
            UpdateHighWater(ref _logicalByteHighWater, pendingBytes);
            _onEnqueued(logicalBytes);
            if (_deliveries.Writer.TryWrite(delivery))
            {
                lock (_watermarkSync)
                {
                    _enqueuedWatermark = OpenCodeGlobalEventWatermark.Max(
                        _enqueuedWatermark,
                        new OpenCodeGlobalEventWatermark(delivery.ConnectionEpoch, delivery.EventOrdinal));
                }

                incident?.Record("hub.subscriber", "enqueued", new Dictionary<string, object?>
                {
                    ["subscriberToken"] = delivery.SubscriberToken,
                    ["accepted"] = true,
                }, delivery.EventType, delivery.EventId, delivery.ConnectionEpoch, delivery.EventOrdinal);
                return true;
            }

            Interlocked.Decrement(ref _pendingItems);
            Interlocked.Add(ref _pendingLogicalBytes, -logicalBytes);
            _onDequeued(logicalBytes);
            incident?.Record("hub.subscriber", "enqueue-rejected", new Dictionary<string, object?>
            {
                ["subscriberToken"] = delivery.SubscriberToken,
                ["accepted"] = false,
            }, delivery.EventType, delivery.EventId, delivery.ConnectionEpoch, delivery.EventOrdinal);
            return false;
        }

        public OpenCodeCompactionIncidentRecorder? GetIncidentRecorder() => _incidentRecorder?.Invoke();

        public void Stop()
        {
            if (Interlocked.Exchange(ref _stopped, 1) != 0)
            {
                return;
            }

            _terminalReason ??= "expected-stop";
            if (_terminalException is not null)
            {
                _unreadAtTerminal = Math.Max(_unreadAtTerminal, Interlocked.Read(ref _pendingItems));
            }

            _deliveries.Writer.TryComplete();
        }

        public void Fail(Exception exception, string reason = "handler-failed")
        {
            _terminalReason = reason;
            _terminalException = exception;
            Stop();
        }

        public OpenCodeGlobalEventSubscriberQueueSnapshot GetQueueSnapshot()
        {
            return new OpenCodeGlobalEventSubscriberQueueSnapshot(
                SessionId,
                Math.Max(0, Interlocked.Read(ref _pendingItems)),
                Math.Max(0, Interlocked.Read(ref _pendingLogicalBytes)),
                Math.Max(0, Interlocked.Read(ref _itemHighWater)),
                Math.Max(0, Interlocked.Read(ref _logicalByteHighWater)),
                Volatile.Read(ref _processing) != 0,
                _terminalReason,
                Math.Max(0, Interlocked.Read(ref _unreadAtTerminal)));
        }

        public OpenCodeGlobalEventWatermark CaptureEnqueuedWatermark()
        {
            lock (_watermarkSync)
            {
                return _enqueuedWatermark;
            }
        }

        public async Task WaitForAppliedWatermarkAsync(
            OpenCodeGlobalEventWatermark watermark,
            CancellationToken cancellationToken)
        {
            while (true)
            {
                Task advanced;
                lock (_watermarkSync)
                {
                    if (_appliedWatermark.CompareTo(watermark) >= 0)
                    {
                        return;
                    }

                    if (Volatile.Read(ref _completed) != 0)
                    {
                        throw _terminalException
                            ?? new OperationCanceledException("The global-event subscriber terminated before the requested watermark was applied.");
                    }

                    advanced = _watermarkAdvanced.Task;
                }

                await advanced.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        private async Task RunAsync()
        {
            var discardRemaining = false;
            try
            {
                await foreach (var delivery in _deliveries.Reader.ReadAllAsync().ConfigureAwait(false))
                {
                    var logicalBytes = Math.Max(0, delivery.LogicalByteCount);
                    Interlocked.Decrement(ref _pendingItems);
                    Interlocked.Add(ref _pendingLogicalBytes, -logicalBytes);
                    _onDequeued(logicalBytes);
                    delivery.IncidentRecorder?.Record("hub.subscriber", "dequeued", new Dictionary<string, object?>
                    {
                        ["subscriberToken"] = delivery.SubscriberToken,
                    }, delivery.EventType, delivery.EventId, delivery.ConnectionEpoch, delivery.EventOrdinal);
                    if (discardRemaining)
                    {
                        continue;
                    }

                    Volatile.Write(ref _processing, 1);
                    try
                    {
                        delivery.IncidentRecorder?.Record("hub.subscriber", "callback-started", new Dictionary<string, object?>
                        {
                            ["subscriberToken"] = delivery.SubscriberToken,
                        }, delivery.EventType, delivery.EventId, delivery.ConnectionEpoch, delivery.EventOrdinal);
                        await _handler(delivery, _cts.Token).ConfigureAwait(false);
                        delivery.IncidentRecorder?.Record("hub.subscriber", "callback-completed", new Dictionary<string, object?>
                        {
                            ["subscriberToken"] = delivery.SubscriberToken,
                        }, delivery.EventType, delivery.EventId, delivery.ConnectionEpoch, delivery.EventOrdinal);
                    }
                    catch (Exception exception)
                    {
                        _terminalReason = "handler-failed";
                        _terminalException = exception;
                        _unreadAtTerminal = Math.Max(_unreadAtTerminal, Interlocked.Read(ref _pendingItems));
                        Stop();
                        discardRemaining = true;
                    }
                    finally
                    {
                        Volatile.Write(ref _processing, 0);
                    }

                    if (!discardRemaining)
                    {
                        lock (_watermarkSync)
                        {
                            _appliedWatermark = OpenCodeGlobalEventWatermark.Max(
                                _appliedWatermark,
                                new OpenCodeGlobalEventWatermark(delivery.ConnectionEpoch, delivery.EventOrdinal));
                            var advanced = _watermarkAdvanced;
                            _watermarkAdvanced = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                            advanced.TrySetResult();
                        }
                        delivery.IncidentRecorder?.Record("hub.subscriber", "watermark-applied", new Dictionary<string, object?>
                        {
                            ["subscriberToken"] = delivery.SubscriberToken,
                        }, delivery.EventType, delivery.EventId, delivery.ConnectionEpoch, delivery.EventOrdinal);
                    }
                }

                if (_terminalException is not null)
                {
                    throw _terminalException;
                }
            }
            catch (Exception exception)
            {
                _terminalReason ??= "handler-failed";
                _terminalException ??= exception;
                Stop();
            }
            finally
            {
                Interlocked.Exchange(ref _stopped, 1);
                _unreadAtTerminal = Math.Max(_unreadAtTerminal, Interlocked.Read(ref _pendingItems));
                _deliveries.Writer.TryComplete();
                while (_deliveries.Reader.TryRead(out var unread))
                {
                    var logicalBytes = Math.Max(0, unread.LogicalByteCount);
                    Interlocked.Decrement(ref _pendingItems);
                    Interlocked.Add(ref _pendingLogicalBytes, -logicalBytes);
                    _onDequeued(logicalBytes);
                }
                lock (_watermarkSync)
                {
                    Volatile.Write(ref _completed, 1);
                    if (_terminalException is null)
                    {
                        _watermarkAdvanced.TrySetResult();
                    }
                    else
                    {
                        _watermarkAdvanced.TrySetException(_terminalException);
                    }
                }
                lock (_lifetimeSync)
                {
                    if (!_ctsDisposed)
                    {
                        _cts.Cancel();
                        _cts.Dispose();
                        _ctsDisposed = true;
                    }
                }

                _onTerminated(this, _terminalException);
            }
        }
    }

    private sealed record WorkspaceTerminalFailure(string Directory, Exception Exception);

    private readonly record struct ParentRouteResolution(
        string? CurrentParentSessionId,
        string? FormerParentSessionId);
}

internal sealed class OpenCodeGlobalEventSubscription : IAsyncDisposable
{
    private readonly Func<ValueTask> _unsubscribe;
    private readonly Func<OpenCodeGlobalEventWatermark>? _captureEnqueuedWatermark;
    private readonly Func<OpenCodeGlobalEventWatermark, CancellationToken, Task>? _waitForAppliedWatermark;
    private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _disposed;

    public OpenCodeGlobalEventSubscription(
        Func<ValueTask> unsubscribe,
        Func<OpenCodeGlobalEventWatermark>? captureEnqueuedWatermark = null,
        Func<OpenCodeGlobalEventWatermark, CancellationToken, Task>? waitForAppliedWatermark = null)
    {
        _unsubscribe = unsubscribe;
        _captureEnqueuedWatermark = captureEnqueuedWatermark;
        _waitForAppliedWatermark = waitForAppliedWatermark;
    }

    public Task Completion => _completion.Task;

    internal OpenCodeGlobalEventWatermark CaptureEnqueuedWatermark()
    {
        return _captureEnqueuedWatermark?.Invoke() ?? default;
    }

    internal Task WaitForAppliedWatermarkAsync(
        OpenCodeGlobalEventWatermark watermark,
        CancellationToken cancellationToken)
    {
        return _waitForAppliedWatermark?.Invoke(watermark, cancellationToken) ?? Task.CompletedTask;
    }

    internal void Fail(Exception exception)
    {
        _completion.TrySetException(exception);
    }

    internal void Complete()
    {
        _completion.TrySetResult();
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

internal readonly record struct OpenCodeGlobalEventWatermark(long ConnectionEpoch, long EventOrdinal)
    : IComparable<OpenCodeGlobalEventWatermark>
{
    public int CompareTo(OpenCodeGlobalEventWatermark other)
    {
        var epoch = ConnectionEpoch.CompareTo(other.ConnectionEpoch);
        return epoch != 0 ? epoch : EventOrdinal.CompareTo(other.EventOrdinal);
    }

    public static OpenCodeGlobalEventWatermark Max(
        OpenCodeGlobalEventWatermark left,
        OpenCodeGlobalEventWatermark right)
    {
        return left.CompareTo(right) >= 0 ? left : right;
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
    public string? ParentSessionId { get; init; }

    public bool ParentEligible { get; init; }

    public bool CatalogInvalidation { get; init; }

    public bool ParentRouteRetraction { get; init; }

    public long ConnectionEpoch { get; init; }

    public long EventOrdinal { get; init; }

    public long LogicalByteCount { get; init; }

    public string? EventId { get; init; }

    public string? SubscriberToken { get; init; }

    public OpenCodeCompactionIncidentRecorder? IncidentRecorder { get; init; }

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

internal readonly record struct OpenCodeGlobalEventRouteObservation(long ConnectionEpoch, long EventOrdinal);

internal sealed record OpenCodeGlobalEventCatalogSignal(
    string EventType,
    string? SessionId,
    string? Directory,
    long ConnectionEpoch);

internal sealed record OpenCodeGlobalEventHubQueueSnapshot(
    long PendingItems,
    long PendingLogicalBytes,
    long ItemHighWater,
    long LogicalByteHighWater,
    long DiagnosticDropCount,
    IReadOnlyList<OpenCodeGlobalEventSubscriberQueueSnapshot> Subscribers);

internal sealed record OpenCodeGlobalEventSubscriberQueueSnapshot(
    string SessionId,
    long PendingItems,
    long PendingLogicalBytes,
    long ItemHighWater,
    long LogicalByteHighWater,
    bool Processing,
    string? TerminalReason,
    long UnreadAtTerminal);

internal readonly record struct ChildRouteKey(string Directory, string ChildSessionId);

internal sealed class ChildRouteState
{
    public ChildRouteClaim? LifecycleClaim { get; set; }

    public Dictionary<string, ChildRouteClaim> SnapshotClaims { get; } = new(StringComparer.Ordinal);

    public ChildRouteObservation? Tombstone { get; set; }

    public bool HasClaimNewerThan(long connectionEpoch, long eventOrdinal)
    {
        return IsNewer(LifecycleClaim, connectionEpoch, eventOrdinal)
               || SnapshotClaims.Values.Any(claim => IsNewer(claim, connectionEpoch, eventOrdinal))
               || Tombstone is { } tombstone
                  && (tombstone.ConnectionEpoch > connectionEpoch
                      || tombstone.ConnectionEpoch == connectionEpoch && tombstone.EventOrdinal > eventOrdinal);
    }

    public string? ResolveParent(long connectionEpoch)
    {
        if (Tombstone is { } tombstone && tombstone.ConnectionEpoch == connectionEpoch)
        {
            var newestClaimOrdinal = EnumerateCurrentClaims(connectionEpoch)
                .Select(static claim => claim.ObservationOrdinal)
                .DefaultIfEmpty(-1)
                .Max();
            if (tombstone.EventOrdinal >= newestClaimOrdinal)
            {
                return null;
            }
        }

        string? parent = null;
        foreach (var claim in EnumerateCurrentClaims(connectionEpoch))
        {
            if (parent is null)
            {
                parent = claim.ParentSessionId;
                continue;
            }

            if (!string.Equals(parent, claim.ParentSessionId, StringComparison.Ordinal))
            {
                return null;
            }
        }

        return parent;
    }

    private IEnumerable<ChildRouteClaim> EnumerateCurrentClaims(long connectionEpoch)
    {
        if (LifecycleClaim?.ConnectionEpoch == connectionEpoch)
        {
            yield return LifecycleClaim;
        }

        foreach (var claim in SnapshotClaims.Values)
        {
            if (claim.ConnectionEpoch == connectionEpoch)
            {
                yield return claim;
            }
        }
    }

    private static bool IsNewer(ChildRouteClaim? claim, long connectionEpoch, long eventOrdinal)
    {
        return claim is not null
               && (claim.ConnectionEpoch > connectionEpoch
                   || claim.ConnectionEpoch == connectionEpoch && claim.ObservationOrdinal > eventOrdinal);
    }
}

internal readonly record struct ChildRouteObservation(long ConnectionEpoch, long EventOrdinal);

internal sealed record ChildRouteClaim(
    string ParentSessionId,
    long ConnectionEpoch,
    long ObservationOrdinal,
    ChildRouteSource Source);

internal enum ChildRouteSource
{
    Snapshot,
    Lifecycle,
}

internal sealed class OpenCodeGlobalEventEnvelopeException : Exception
{
    public OpenCodeGlobalEventEnvelopeException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}
