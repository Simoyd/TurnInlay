using System.Net;
using System.Text;
using System.Text.Json;

namespace OpenCodeAvalonia.Runtime;

internal sealed class OpenCodeGlobalEventHub : IAsyncDisposable
{
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(1);
    private readonly object _sync = new();
    private readonly Uri _endpoint;
    private readonly string? _requestDirectory;
    private readonly Func<Uri, HttpClient>? _httpClientFactory;
    private readonly OpenCodeSidecarConnectionCredentials? _credentials;
    private readonly Dictionary<string, List<Subscriber>> _subscribersBySessionId = new(StringComparer.Ordinal);
    private readonly CancellationTokenSource _disposeCts = new();
    private Task? _streamTask;
    private TaskCompletionSource? _startup;
    private bool _disposed;

    public OpenCodeGlobalEventHub(
        Uri endpoint,
        Func<Uri, HttpClient>? httpClientFactory = null,
        OpenCodeSidecarConnectionCredentials? credentials = null)
    {
        _endpoint = endpoint;
        _httpClientFactory = httpClientFactory;
        _credentials = credentials;
    }

    public OpenCodeGlobalEventHub(
        Uri endpoint,
        string requestDirectory,
        Func<Uri, HttpClient>? httpClientFactory = null,
        OpenCodeSidecarConnectionCredentials? credentials = null)
        : this(endpoint, httpClientFactory, credentials)
    {
        _requestDirectory = NormalizeDirectory(requestDirectory);
    }

    public DateTimeOffset? LastHeartbeatUtc { get; private set; }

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

        var subscriberDirectory = NormalizeDirectory(normalizedDirectory);
        Subscriber subscriber;
        Task startupTask;
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            subscriber = new Subscriber(subscriberDirectory, sessionId, handler);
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

        return new OpenCodeGlobalEventSubscription(() => UnsubscribeAsync(subscriber));
    }

    public async ValueTask DisposeAsync()
    {
        Task? streamTask;
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _subscribersBySessionId.Clear();
            _disposeCts.Cancel();
            _startup?.TrySetCanceled(_disposeCts.Token);
            streamTask = _streamTask;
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

    private ValueTask UnsubscribeAsync(Subscriber subscriber)
    {
        lock (_sync)
        {
            subscriber.IsDisposed = true;
            if (!_subscribersBySessionId.TryGetValue(subscriber.SessionId, out var subscribers))
            {
                return ValueTask.CompletedTask;
            }

            subscribers.Remove(subscriber);
            if (subscribers.Count == 0)
            {
                _subscribersBySessionId.Remove(subscriber.SessionId);
            }
        }

        return ValueTask.CompletedTask;
    }

    private async Task RunStreamLoopAsync(TaskCompletionSource startup, CancellationToken cancellationToken)
    {
        var startupCompleted = false;
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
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
                    return;
                }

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

    private async Task RunStreamOnceAsync(
        TaskCompletionSource startup,
        Action markStartupCompleted,
        CancellationToken cancellationToken)
    {
        using var client = CreateHttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/global/event");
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

        while (!cancellationToken.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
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
                    throw CreateInvalidEnvelope(firstEvent, "OpenCode global event envelope is missing a directory.");
                }
            }
            else
            {
                eventDirectory = NormalizeDirectory(directoryProperty.GetString()!);
            }

            if (string.Equals(type, "server.heartbeat", StringComparison.Ordinal))
            {
                LastHeartbeatUtc = DateTimeOffset.UtcNow;
                return OpenCodeGlobalEventDelivery.Ignore;
            }

            if (string.Equals(type, "server.connected", StringComparison.Ordinal))
            {
                return OpenCodeGlobalEventDelivery.ForAll(eventDirectory, payload.GetRawText(), diagnosticOnly: false);
            }

            if (IsCatalogInvalidationEvent(type))
            {
                return OpenCodeGlobalEventDelivery.ForAll(eventDirectory, payload.GetRawText(), diagnosticOnly: false);
            }

            var sessionId = TryGetSessionId(payload);
            if (!string.IsNullOrWhiteSpace(sessionId))
            {
                return OpenCodeGlobalEventDelivery.ForSession(eventDirectory, sessionId, payload.GetRawText());
            }

            if (IsSyncVariant(type, payload))
            {
                return OpenCodeGlobalEventDelivery.ForAll(eventDirectory, payload.GetRawText(), diagnosticOnly: true);
            }

            return OpenCodeGlobalEventDelivery.Ignore;
        }
        catch (JsonException ex)
        {
            throw CreateInvalidEnvelope(firstEvent, "OpenCode global event stream emitted malformed JSON.", ex);
        }
    }

    private static Exception CreateInvalidEnvelope(bool firstEvent, string message, Exception? inner = null)
    {
        return firstEvent
            ? new InvalidOperationException(message, inner)
            : new OpenCodeGlobalEventEnvelopeException(message, inner);
    }

    private async Task DispatchAsync(OpenCodeGlobalEventDelivery delivery, CancellationToken cancellationToken)
    {
        if (delivery.Ignored)
        {
            return;
        }

        Subscriber[] subscribers;
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            subscribers = delivery.SessionId is null
                ? _subscribersBySessionId.Values.SelectMany(static group => group).Where(subscriber => SubscriberMatchesDirectory(subscriber, delivery.Directory)).ToArray()
                : _subscribersBySessionId.TryGetValue(delivery.SessionId, out var group)
                    ? group.Where(subscriber => SubscriberMatchesDirectory(subscriber, delivery.Directory)).ToArray()
                    : [];
        }

        foreach (var subscriber in subscribers)
        {
            if (subscriber.IsDisposed)
            {
                continue;
            }

            await subscriber.Handler(delivery, cancellationToken).ConfigureAwait(false);
        }
    }

    private static bool SubscriberMatchesDirectory(Subscriber subscriber, string? deliveryDirectory)
    {
        return deliveryDirectory is null || DirectoriesEqual(subscriber.NormalizedDirectory, deliveryDirectory);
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

    private static string? TryGetSessionId(JsonElement payload)
    {
        if (payload.TryGetProperty("properties", out var properties) && properties.ValueKind == JsonValueKind.Object)
        {
            var direct = GetOptionalString(properties, "sessionID");
            if (!string.IsNullOrWhiteSpace(direct))
            {
                return direct;
            }
        }

        return null;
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

    private static bool DirectoriesEqual(string left, string right)
    {
        return string.Equals(
            NormalizeDirectory(left),
            NormalizeDirectory(right),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    private static string NormalizeDirectory(string directory)
    {
        return Path.GetFullPath(directory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private sealed class Subscriber(
        string normalizedDirectory,
        string sessionId,
        Func<OpenCodeGlobalEventDelivery, CancellationToken, Task> handler)
    {
        public string NormalizedDirectory { get; } = normalizedDirectory;

        public string SessionId { get; } = sessionId;

        public Func<OpenCodeGlobalEventDelivery, CancellationToken, Task> Handler { get; } = handler;

        public bool IsDisposed { get; set; }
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
    bool Ignored)
{
    public static OpenCodeGlobalEventDelivery Ignore { get; } = new(null, null, string.Empty, false, true);

    public static OpenCodeGlobalEventDelivery ForSession(string? directory, string sessionId, string payloadJson)
    {
        return new OpenCodeGlobalEventDelivery(directory, sessionId, payloadJson, false, false);
    }

    public static OpenCodeGlobalEventDelivery ForAll(string? directory, string payloadJson, bool diagnosticOnly)
    {
        return new OpenCodeGlobalEventDelivery(directory, null, payloadJson, diagnosticOnly, false);
    }
}

internal sealed class OpenCodeGlobalEventEnvelopeException : Exception
{
    public OpenCodeGlobalEventEnvelopeException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}
