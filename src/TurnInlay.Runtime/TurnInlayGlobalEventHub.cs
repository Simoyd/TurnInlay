using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using TurnInlay.Core;

namespace TurnInlay.Runtime;

// One volatile native stream per managed process. A broken stream retires its consumers;
// reconnecting without a new authoritative baseline would silently lose native deltas.
internal sealed class TurnInlayGlobalEventHub : IAsyncDisposable
{
    // Retained acquisition policy: complete selected current-RID events are unbounded;
    // external/managed-WSL events retain the old UTF-8 (not UTF-16) transport bounds.
    private const long MaxEventDataBytes = 80L * 1024 * 1024;
    private const long MaxPhysicalLineBytes = MaxEventDataBytes + 4 * 1024;
    private readonly bool _acceptCompleteSelectedEvents;
    private readonly object _sync = new();
    private readonly Uri _endpoint;
    private readonly Func<Uri, HttpClient>? _clientFactory;
    private readonly TurnInlaySidecarConnectionCredentials? _credentials;
    private readonly Func<bool>? _isEndpointRunning;
    private readonly TurnInlayWorkspaceIdentityComparer _directories;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly List<TurnInlayGlobalEventSubscription> _subscriptions = [];
    private readonly TaskCompletionSource _connected = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Task? _stream;
    private Exception? _failure;
    private bool _disposed;
    internal Exception? Failure { get { lock (_sync) return _failure; } }

    public TurnInlayGlobalEventHub(Uri endpoint, Func<Uri, HttpClient>? httpClientFactory = null,
        TurnInlaySidecarConnectionCredentials? credentials = null,
        TurnInlayWorkspaceIdentityComparer? workspaceIdentityComparer = null,
        Func<bool>? isEndpointRunning = null,
        TurnInlayRuntimeAcquisitionKind acquisitionKind = TurnInlayRuntimeAcquisitionKind.ExternalEndpoint)
    {
        _endpoint = endpoint;
        _clientFactory = httpClientFactory;
        _credentials = credentials;
        _directories = workspaceIdentityComparer ?? TurnInlayWorkspaceIdentityComparer.For(acquisitionKind);
        _isEndpointRunning = isEndpointRunning;
        _acceptCompleteSelectedEvents = acquisitionKind == TurnInlayRuntimeAcquisitionKind.BuiltInCurrentRid;
    }

    public async Task<TurnInlayGlobalEventSubscription> SubscribeAsync(string directory, string? sessionId,
        Func<JsonObject, CancellationToken, Task> handler, CancellationToken cancellationToken)
    {
        TurnInlayGlobalEventSubscription subscription;
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_failure is not null) throw new InvalidOperationException("The native event stream is terminal.", _failure);
            subscription = new(directory, sessionId, handler, Remove);
            _subscriptions.Add(subscription);
            _stream ??= Task.Run(ReadAsync);
        }
        try
        {
            await _connected.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            return subscription;
        }
        catch
        {
            await subscription.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private void Remove(TurnInlayGlobalEventSubscription subscription)
    {
        lock (_sync) _subscriptions.Remove(subscription);
    }

    private async Task ReadAsync()
    {
        try
        {
            using var client = _clientFactory?.Invoke(_endpoint)
                ?? TurnInlaySidecarConnectionSecurity.CreateNoRedirectHttpClient(_endpoint);
            client.BaseAddress ??= _endpoint;
            client.Timeout = Timeout.InfiniteTimeSpan;
            TurnInlaySidecarConnectionSecurity.ApplyAuthorization(client, _credentials);
            using var connect = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
            connect.CancelAfter(TimeSpan.FromSeconds(30));
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/event");
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, connect.Token).ConfigureAwait(false);
            TurnInlaySidecarConnectionSecurity.EnsureExactResponseUri(new Uri(client.BaseAddress, "/api/event"), response);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentType?.MediaType != "text/event-stream")
                throw new InvalidDataException("Native events require text/event-stream.");
            await using var stream = await response.Content.ReadAsStreamAsync(_lifetime.Token).ConfigureAwait(false);
            using var reader = new StreamReader(stream, new UTF8Encoding(false, true));
            var lines = new SseLineReader(reader, _acceptCompleteSelectedEvents ? null : MaxPhysicalLineBytes);
            var data = new StringBuilder();
            long dataBytes = 0;
            var first = true;
            while (!_lifetime.IsCancellationRequested)
            {
                if (_isEndpointRunning?.Invoke() == false) throw new IOException("The owned sidecar exited.");
                using var idle = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
                idle.CancelAfter(TimeSpan.FromSeconds(30));
                // Native keepalive comments count as activity, not just data events.
                var line = await lines.ReadLineAsync(idle.Token).ConfigureAwait(false)
                    ?? throw new IOException("The native event stream disconnected; reattach to acquire a new baseline.");
                if (line.Length != 0)
                {
                    if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;
                    var value = line.AsMemory(5);
                    // SSE strips one optional space, not arbitrary leading data whitespace.
                    if (value.Span.StartsWith(" ")) value = value[1..];
                    dataBytes += (data.Length == 0 ? 0 : 1) + Encoding.UTF8.GetByteCount(value.Span);
                    if (!_acceptCompleteSelectedEvents && dataBytes > MaxEventDataBytes)
                        throw new InvalidDataException("Native event exceeds the transport event byte limit.");
                    if (data.Length != 0) data.Append('\n');
                    data.Append(value.Span);
                    continue;
                }
                if (data.Length == 0) continue;
                var envelope = JsonNode.Parse(data.ToString()) as JsonObject
                    ?? throw new InvalidDataException("Invalid native event envelope.");
                // Do not keep a body-sized builder for the remainder of a long-lived stream.
                data = new StringBuilder();
                dataBytes = 0;
                var type = NativeJson.String(envelope, "type") ?? throw new InvalidDataException("Native event type is missing.");
                if (envelope["data"] is not JsonObject) throw new InvalidDataException("Native event data is missing.");
                // The native HTTP handler's connection frame intentionally has no created field;
                // ordinary EventFeed envelopes do (packages/server/src/handlers/event.ts).
                if (type.Length == 0 || NativeJson.String(envelope, "id") is not { } eventId || !eventId.StartsWith("evt_", StringComparison.Ordinal)
                    || type != "server.connected" && (envelope["created"] is not JsonValue created
                        || !created.TryGetValue<double>(out var timestamp) || !double.IsFinite(timestamp)))
                    throw new InvalidDataException("Invalid native event identity or timestamp.");
                var body = envelope["data"]!;
                var directSession = NativeJson.String(body, "sessionID");
                var formSession = NativeJson.String(body["form"], "sessionID");
                if (directSession is not null && formSession is not null && directSession != formSession)
                    throw new InvalidDataException("Native event has conflicting session ownership.");
                var sessionId = directSession ?? formSession;
                if (envelope["durable"] is { } durable && (NativeJson.Number(durable, "seq") is not >= 0
                    || NativeJson.Number(durable, "version") is not >= 1 || NativeJson.String(durable, "aggregateID") is not { Length: > 0 } aggregate
                    || type.StartsWith("session.", StringComparison.Ordinal) && aggregate != sessionId))
                    throw new InvalidDataException("Invalid native durable event ownership or position.");
                if (first)
                {
                    if (type != "server.connected") throw new InvalidDataException("Native event stream did not begin with server.connected.");
                    first = false;
                    _connected.TrySetResult();
                    continue;
                }
                if (type == "server.connected") throw new InvalidDataException("Unexpected second native connection boundary.");
                var directory = NativeJson.String(envelope["location"], "directory");
                lock (_sync)
                {
                    foreach (var subscriber in _subscriptions)
                    {
                        if (subscriber.SessionId is null)
                        {
                            // Only body-free catalog invalidations can be global. Never
                            // forward locationless session facts to a workspace observer.
                            if (directory is null
                                ? envelope["location"] is not null || body.AsObject().Count != 0 || !NativeJson.IsCatalogUpdate(type)
                                : !_directories.AreEquivalent(subscriber.Directory, directory)) continue;
                        }
                        // Session identity survives a move. Filtering its destination events by
                        // the lagging consumer's directory would silently drop them before adoption.
                        else if (sessionId is null ? type != "location.shutdown" : !subscriber.AcceptsSession(sessionId)) continue;
                        subscriber.Publish(envelope);
                    }
                }
            }
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
        catch (Exception error)
        {
            // Do not publish response bodies or endpoint credentials to consumers.
            var message = TurnInlaySidecarConnectionSecurity.RedactSensitiveText(error.Message, _credentials);
            IOException safe = IsTransientTransportFailure(error) ? new NativeEventTransportException(message) : new IOException(message);
            lock (_sync)
            {
                _failure = safe;
                foreach (var subscriber in _subscriptions) subscriber.Fail(safe);
            }
            _connected.TrySetException(safe);
        }
    }

    private static bool IsTransientTransportFailure(Exception error) => error switch
    {
        InvalidDataException => false,
        IOException => true,
        HttpRequestException request => request.StatusCode is null || (int)request.StatusCode >= 500,
        OperationCanceledException => true, // Existing connect/idle deadline, not lifetime disposal.
        _ => false,
    };

    private sealed class SseLineReader(TextReader reader, long? maximumBytes)
    {
        private readonly char[] _buffer = new char[4096];
        private int _offset;
        private int _length;

        public async Task<string?> ReadLineAsync(CancellationToken token)
        {
            var line = new StringBuilder();
            long bytes = 0;
            var highSurrogate = false;
            while (true)
            {
                if (_offset == _length)
                {
                    _length = await reader.ReadAsync(_buffer.AsMemory(), token).ConfigureAwait(false);
                    _offset = 0;
                    if (_length == 0)
                    {
                        if (highSurrogate) throw new InvalidDataException("Incomplete Unicode scalar in native SSE.");
                        return line.Length == 0 ? null : line.ToString();
                    }
                }
                var ch = _buffer[_offset++];
                if (ch == '\n')
                {
                    if (highSurrogate) throw new InvalidDataException("Incomplete Unicode scalar in native SSE.");
                    if (line.Length > 0 && line[^1] == '\r') line.Length--;
                    return line.ToString();
                }
                if (char.IsHighSurrogate(ch))
                {
                    if (highSurrogate) throw new InvalidDataException("Invalid Unicode scalar in native SSE.");
                    highSurrogate = true;
                }
                else if (char.IsLowSurrogate(ch))
                {
                    if (!highSurrogate) throw new InvalidDataException("Invalid Unicode scalar in native SSE.");
                    bytes += 4; highSurrogate = false;
                }
                else
                {
                    if (highSurrogate) throw new InvalidDataException("Invalid Unicode scalar in native SSE.");
                    bytes += ch <= '\u007f' ? 1 : ch <= '\u07ff' ? 2 : 3;
                }
                if (maximumBytes is { } limit && bytes > limit)
                    throw new InvalidDataException("Native SSE physical line exceeds the transport byte limit.");
                line.Append(ch);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        TurnInlayGlobalEventSubscription[] subscriptions;
        Task? stream;
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
            subscriptions = _subscriptions.ToArray();
            stream = _stream;
            _lifetime.Cancel();
            _connected.TrySetCanceled();
        }
        foreach (var subscriber in subscriptions) await subscriber.DisposeAsync().ConfigureAwait(false);
        if (stream is not null) await stream.ConfigureAwait(false);
        _lifetime.Dispose();
    }
}

// Classification only; the hub never reconnects or replays. Session owns fresh baseline acquisition.
internal sealed class NativeEventTransportException(string? message) : IOException(message);

internal sealed class TurnInlayGlobalEventSubscription : IAsyncDisposable
{
    // Preserve the existing lossless per-consumer queue. No cross-consumer blocking or delta coalescing.
    private readonly Channel<(JsonObject? Event, Func<CancellationToken, Task>? Operation, TaskCompletionSource? Barrier)> _queue = Channel.CreateUnbounded<(JsonObject?, Func<CancellationToken, Task>?, TaskCompletionSource?)>(
        new UnboundedChannelOptions { SingleReader = true, AllowSynchronousContinuations = false });
    private readonly CancellationTokenSource _lifetime = new();
    private readonly Action<TurnInlayGlobalEventSubscription> _remove;
    private int _disposed;
    private string _directory;
    public string Directory => Volatile.Read(ref _directory);
    public void SetDirectory(string directory) => Volatile.Write(ref _directory, directory);
    public string? SessionId { get; }
    private IReadOnlySet<string> _relatedSessions = new HashSet<string>(StringComparer.Ordinal);
    public void SetRelatedSessions(IEnumerable<string> ids) => Volatile.Write(ref _relatedSessions, ids.ToHashSet(StringComparer.Ordinal));
    public bool AcceptsSession(string? id) => SessionId is null || SessionId == id || id is not null && Volatile.Read(ref _relatedSessions).Contains(id);
    public Task Completion { get; }

    public TurnInlayGlobalEventSubscription(string directory, string? sessionId,
        Func<JsonObject, CancellationToken, Task> handler, Action<TurnInlayGlobalEventSubscription> remove)
    {
        _directory = directory;
        SessionId = sessionId;
        _remove = remove;
        Completion = Task.Run(async () =>
        {
            try
            {
                await foreach (var item in _queue.Reader.ReadAllAsync(_lifetime.Token).ConfigureAwait(false))
                {
                    if (_lifetime.IsCancellationRequested)
                    {
                        item.Barrier?.TrySetCanceled();
                        break;
                    }
                    if (item.Event is not null) await handler(item.Event, _lifetime.Token).ConfigureAwait(false);
                    if (item.Operation is not null) await item.Operation(_lifetime.Token).ConfigureAwait(false);
                    item.Barrier?.TrySetResult();
                }
            }
            finally
            {
                _queue.Writer.TryComplete();
                while (_queue.Reader.TryRead(out var item)) item.Barrier?.TrySetCanceled();
            }
        });
        _ = Completion.ContinueWith(static task => _ = task.Exception, TaskContinuationOptions.OnlyOnFaulted);
    }

    public void Publish(JsonObject envelope) => _queue.Writer.TryWrite((envelope, null, null));
    public void EnqueueOperation(Func<CancellationToken, Task> operation) => _queue.Writer.TryWrite((null, operation, null));
    public void Fail(Exception error) => _queue.Writer.TryComplete(error);
    public async Task DrainAsync(CancellationToken cancellationToken = default)
    {
        var barrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!_queue.Writer.TryWrite((null, null, barrier))) { await Completion.ConfigureAwait(false); return; }
        await barrier.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
    }
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _remove(this);
        _queue.Writer.TryComplete();
        await _lifetime.CancelAsync().ConfigureAwait(false);
        try { await Completion.ConfigureAwait(false); }
        catch (Exception) when (Completion.IsCanceled || Completion.IsFaulted) { }
        _lifetime.Dispose();
    }
}
