using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

// One volatile native stream per managed process. A broken stream retires its consumers;
// reconnecting without a new authoritative baseline would silently lose native deltas.
internal sealed class OpenCodeGlobalEventHub : IAsyncDisposable
{
    private readonly object _sync = new();
    private readonly Uri _endpoint;
    private readonly Func<Uri, HttpClient>? _clientFactory;
    private readonly OpenCodeSidecarConnectionCredentials? _credentials;
    private readonly Func<bool>? _isEndpointRunning;
    private readonly OpenCodeWorkspaceIdentityComparer _directories;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly List<OpenCodeGlobalEventSubscription> _subscriptions = [];
    private readonly TaskCompletionSource _connected = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Task? _stream;
    private Exception? _failure;
    private bool _disposed;

    public OpenCodeGlobalEventHub(Uri endpoint, Func<Uri, HttpClient>? httpClientFactory = null,
        OpenCodeSidecarConnectionCredentials? credentials = null,
        OpenCodeWorkspaceIdentityComparer? workspaceIdentityComparer = null,
        Func<bool>? isEndpointRunning = null,
        OpenCodeRuntimeAcquisitionKind acquisitionKind = OpenCodeRuntimeAcquisitionKind.ExternalEndpoint)
    {
        _endpoint = endpoint;
        _clientFactory = httpClientFactory;
        _credentials = credentials;
        _directories = workspaceIdentityComparer ?? OpenCodeWorkspaceIdentityComparer.Default;
        _isEndpointRunning = isEndpointRunning;
    }

    public async Task<OpenCodeGlobalEventSubscription> SubscribeAsync(string directory, string? sessionId,
        Func<JsonObject, CancellationToken, Task> handler, CancellationToken cancellationToken)
    {
        OpenCodeGlobalEventSubscription subscription;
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

    private void Remove(OpenCodeGlobalEventSubscription subscription)
    {
        lock (_sync) _subscriptions.Remove(subscription);
    }

    private async Task ReadAsync()
    {
        try
        {
            using var client = _clientFactory?.Invoke(_endpoint)
                ?? OpenCodeSidecarConnectionSecurity.CreateNoRedirectHttpClient(_endpoint);
            client.BaseAddress ??= _endpoint;
            client.Timeout = Timeout.InfiniteTimeSpan;
            OpenCodeSidecarConnectionSecurity.ApplyAuthorization(client, _credentials);
            using var connect = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
            connect.CancelAfter(TimeSpan.FromSeconds(30));
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/event");
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, connect.Token).ConfigureAwait(false);
            OpenCodeSidecarConnectionSecurity.EnsureExactResponseUri(new Uri(client.BaseAddress, "/api/event"), response);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentType?.MediaType != "text/event-stream")
                throw new InvalidDataException("Native events require text/event-stream.");
            await using var stream = await response.Content.ReadAsStreamAsync(_lifetime.Token).ConfigureAwait(false);
            using var reader = new StreamReader(stream, new UTF8Encoding(false, true));
            var data = new StringBuilder();
            var first = true;
            while (!_lifetime.IsCancellationRequested)
            {
                if (_isEndpointRunning?.Invoke() == false) throw new IOException("The owned sidecar exited.");
                using var idle = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
                idle.CancelAfter(TimeSpan.FromSeconds(30));
                // Native keepalive comments count as activity, not just data events.
                var line = await reader.ReadLineAsync(idle.Token).ConfigureAwait(false)
                    ?? throw new IOException("The native event stream disconnected; reattach to acquire a new baseline.");
                if (line.Length != 0)
                {
                    if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;
                    if (data.Length != 0) data.Append('\n');
                    data.Append(line.AsSpan(5).TrimStart(' '));
                    if (data.Length > 80_000_000) throw new InvalidDataException("Native event exceeds the transport event limit.");
                    continue;
                }
                if (data.Length == 0) continue;
                var envelope = JsonNode.Parse(data.ToString()) as JsonObject
                    ?? throw new InvalidDataException("Invalid native event envelope.");
                data.Clear();
                var type = NativeJson.String(envelope, "type") ?? throw new InvalidDataException("Native event type is missing.");
                if (envelope["data"] is not JsonObject) throw new InvalidDataException("Native event data is missing.");
                if (first)
                {
                    if (type != "server.connected") throw new InvalidDataException("Native event stream did not begin with server.connected.");
                    first = false;
                    _connected.TrySetResult();
                    continue;
                }
                if (type == "server.connected") throw new InvalidDataException("Unexpected second native connection boundary.");
                var directory = NativeJson.String(envelope["location"], "directory");
                var body = envelope["data"]!;
                var sessionId = NativeJson.String(body, "sessionID") ?? NativeJson.String(body["form"], "sessionID");
                lock (_sync)
                {
                    foreach (var subscriber in _subscriptions)
                    {
                        // Native process-global execution events have no envelope location. Only
                        // an exact attached session or its verified child may consume those facts;
                        // a workspace-wide catalog subscription cannot infer their location.
                        if (directory is null)
                        {
                            if (sessionId is null || subscriber.SessionId is null || !subscriber.AcceptsSession(sessionId)) continue;
                        }
                        else if (!_directories.AreEquivalent(subscriber.Directory, directory)) continue;
                        if (!subscriber.AcceptsSession(sessionId) && type != "location.shutdown") continue;
                        subscriber.Publish(envelope);
                    }
                }
            }
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
        catch (Exception error)
        {
            // Do not publish response bodies or endpoint credentials to consumers.
            var safe = new IOException(OpenCodeSidecarConnectionSecurity.RedactSensitiveText(error.Message, _credentials));
            lock (_sync)
            {
                _failure = safe;
                foreach (var subscriber in _subscriptions) subscriber.Fail(safe);
            }
            _connected.TrySetException(safe);
        }
    }

    public async ValueTask DisposeAsync()
    {
        OpenCodeGlobalEventSubscription[] subscriptions;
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

internal sealed class OpenCodeGlobalEventSubscription : IAsyncDisposable
{
    // Preserve the existing lossless per-consumer queue. No cross-consumer blocking or delta coalescing.
    private readonly Channel<(JsonObject? Event, TaskCompletionSource? Barrier)> _queue = Channel.CreateUnbounded<(JsonObject?, TaskCompletionSource?)>(
        new UnboundedChannelOptions { SingleReader = true, AllowSynchronousContinuations = false });
    private readonly CancellationTokenSource _lifetime = new();
    private readonly Action<OpenCodeGlobalEventSubscription> _remove;
    private int _disposed;
    public string Directory { get; }
    public string? SessionId { get; }
    private IReadOnlySet<string> _relatedSessions = new HashSet<string>(StringComparer.Ordinal);
    public void SetRelatedSessions(IEnumerable<string> ids) => Volatile.Write(ref _relatedSessions, ids.ToHashSet(StringComparer.Ordinal));
    public bool AcceptsSession(string? id) => SessionId is null || SessionId == id || id is not null && Volatile.Read(ref _relatedSessions).Contains(id);
    public Task Completion { get; }

    public OpenCodeGlobalEventSubscription(string directory, string? sessionId,
        Func<JsonObject, CancellationToken, Task> handler, Action<OpenCodeGlobalEventSubscription> remove)
    {
        Directory = directory;
        SessionId = sessionId;
        _remove = remove;
        Completion = Task.Run(async () =>
        {
            try
            {
                await foreach (var item in _queue.Reader.ReadAllAsync(_lifetime.Token).ConfigureAwait(false))
                {
                    if (item.Event is not null) await handler(item.Event, _lifetime.Token).ConfigureAwait(false);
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

    public void Publish(JsonObject envelope) => _queue.Writer.TryWrite((envelope, null));
    public void Fail(Exception error) => _queue.Writer.TryComplete(error);
    public async Task DrainAsync(CancellationToken cancellationToken = default)
    {
        var barrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!_queue.Writer.TryWrite((null, barrier))) { await Completion.ConfigureAwait(false); return; }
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
