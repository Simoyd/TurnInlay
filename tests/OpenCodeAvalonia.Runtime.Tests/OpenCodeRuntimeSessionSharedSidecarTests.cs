using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class OpenCodeRuntimeSessionSharedSidecarTests
{
    [Fact]
    public async Task BuiltInRuntimeStartupAcquiresSidecarLease()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint);
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            CreateSessionOnStart = false,
        });

        await session.InitializeAsync();

        Assert.Equal(1, leaseProvider.AcquireCount);
        Assert.Equal(1, leaseProvider.ActiveLeaseCount);
        Assert.Equal(OpenCodeSessionState.Ready, session.State);
    }

    [Fact]
    public async Task ExternalServerEndpointBypassesSidecarLeaseProvider()
    {
        using var server = new MultiSessionOpenCodeServer(new Uri("http://external.test/"));
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint) { ThrowOnAcquire = true };
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            ServerEndpoint = server.Endpoint,
            CreateSessionOnStart = false,
        });

        await session.InitializeAsync();

        Assert.Equal(0, leaseProvider.AcquireCount);
        Assert.Equal(OpenCodeSessionState.Ready, session.State);
    }

    [Fact]
    public async Task SharedLeaseKeepsPerSessionEventRequestsAndSurvivesOtherSessionDisposal()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint);
        var first = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            CreateSessionOnStart = true,
        });
        var second = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            CreateSessionOnStart = true,
        });

        await first.InitializeAsync();
        await second.InitializeAsync();

        await WaitUntilAsync(() => server.EventRequestPaths.Count >= 2, TimeSpan.FromSeconds(3));

        Assert.Equal(2, leaseProvider.AcquireCount);
        Assert.Equal(2, leaseProvider.ActiveLeaseCount);
        Assert.Contains($"/event?sessionID={Uri.EscapeDataString(first.SessionId)}", server.EventRequestPaths);
        Assert.Contains($"/event?sessionID={Uri.EscapeDataString(second.SessionId)}", server.EventRequestPaths);

        await first.DisposeAsync();

        Assert.Equal(1, leaseProvider.ReleaseCount);
        Assert.Equal(1, leaseProvider.ActiveLeaseCount);

        await second.SubmitAsync("prove second session still uses shared endpoint");

        Assert.Contains(second.SessionId, server.PromptSessionIds);

        await second.DisposeAsync();

        Assert.Equal(2, leaseProvider.ReleaseCount);
        Assert.Equal(0, leaseProvider.ActiveLeaseCount);
    }

    private static OpenCodeRuntimeSession CreateSession(
        MultiSessionOpenCodeServer server,
        IOpenCodeSidecarLeaseProvider leaseProvider,
        OpenCodeRuntimeConfiguration configuration)
    {
        return new OpenCodeRuntimeSession(
            configuration,
            httpClient: null,
            sidecarLeaseProvider: leaseProvider,
            httpClientFactory: server.CreateClient);
    }

    private static async Task WaitUntilAsync(Func<bool> predicate, TimeSpan timeout)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (predicate())
            {
                return;
            }

            await Task.Delay(20);
        }

        Assert.True(predicate(), "Condition was not satisfied before timeout.");
    }

    private sealed class FakeSidecarLeaseProvider(Uri endpoint) : IOpenCodeSidecarLeaseProvider
    {
        private int _activeLeaseCount;

        public bool ThrowOnAcquire { get; init; }

        public int AcquireCount { get; private set; }

        public int ReleaseCount { get; private set; }

        public int ActiveLeaseCount => Volatile.Read(ref _activeLeaseCount);

        public Task<OpenCodeSidecarLease> AcquireAsync(OpenCodeSidecarLeaseRequest request, CancellationToken cancellationToken)
        {
            AcquireCount++;
            if (ThrowOnAcquire)
            {
                throw new InvalidOperationException("Lease provider should not be called.");
            }

            Interlocked.Increment(ref _activeLeaseCount);
            return Task.FromResult(new OpenCodeSidecarLease(endpoint, () =>
            {
                ReleaseCount++;
                Interlocked.Decrement(ref _activeLeaseCount);
                return ValueTask.CompletedTask;
            }));
        }
    }

    private sealed class MultiSessionOpenCodeServer : IDisposable
    {
        private readonly object _sync = new();
        private readonly List<string> _eventRequestPaths = [];
        private readonly List<string> _promptSessionIds = [];
        private readonly HashSet<string> _sessionIds = new(StringComparer.Ordinal);
        private int _sessionCounter;

        public MultiSessionOpenCodeServer(Uri? endpoint = null)
        {
            Endpoint = endpoint ?? new Uri("http://shared-sidecar.test/");
        }

        public Uri Endpoint { get; }

        public IReadOnlyList<string> EventRequestPaths
        {
            get
            {
                lock (_sync)
                {
                    return _eventRequestPaths.ToArray();
                }
            }
        }

        public IReadOnlyList<string> PromptSessionIds
        {
            get
            {
                lock (_sync)
                {
                    return _promptSessionIds.ToArray();
                }
            }
        }

        public HttpClient CreateClient(Uri endpoint)
        {
            return new HttpClient(new Handler(this))
            {
                BaseAddress = endpoint,
                Timeout = Timeout.InfiniteTimeSpan,
            };
        }

        public void Dispose()
        {
        }

        private HttpResponseMessage Handle(HttpRequestMessage request)
        {
            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (request.Method == HttpMethod.Get && path == "/global/health")
            {
                return JsonResponse(new { ok = true });
            }

            if (request.Method == HttpMethod.Get && path == "/provider")
            {
                return JsonResponse(new { all = Array.Empty<object>() });
            }

            if (request.Method == HttpMethod.Get && path == "/agent")
            {
                return JsonResponse(Array.Empty<object>());
            }

            if (request.Method == HttpMethod.Get && path == "/command")
            {
                return JsonResponse(Array.Empty<object>());
            }

            if (request.Method == HttpMethod.Post && path == "/session")
            {
                var createdSessionId = $"ses_{Interlocked.Increment(ref _sessionCounter)}";
                lock (_sync)
                {
                    _sessionIds.Add(createdSessionId);
                }

                return JsonResponse(CreateSessionInfo(createdSessionId));
            }

            if (request.Method == HttpMethod.Get && path == "/event")
            {
                lock (_sync)
                {
                    _eventRequestPaths.Add(request.RequestUri?.PathAndQuery ?? path);
                }

                var stream = new SseStream();
                stream.WriteEvent(JsonSerializer.Serialize(new
                {
                    type = "server.connected",
                    properties = new { },
                }));

                var response = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(stream),
                };
                response.Content.Headers.ContentType = MediaTypeHeaderValue.Parse("text/event-stream");
                return response;
            }

            if (request.Method == HttpMethod.Get && path == "/session/status")
            {
                Dictionary<string, object> statuses;
                lock (_sync)
                {
                    statuses = _sessionIds.ToDictionary(static id => id, static _ => (object)new { type = "idle" }, StringComparer.Ordinal);
                }

                return JsonResponse(statuses);
            }

            if (TryGetSessionPath(path, out var sessionId, out var suffix))
            {
                if (request.Method == HttpMethod.Get && string.IsNullOrEmpty(suffix))
                {
                    return JsonResponse(CreateSessionInfo(sessionId));
                }

                if (request.Method == HttpMethod.Get && suffix == "/message")
                {
                    return JsonResponse(Array.Empty<object>());
                }

                if (request.Method == HttpMethod.Get && suffix == "/todo")
                {
                    return JsonResponse(Array.Empty<object>());
                }

                if (request.Method == HttpMethod.Get && suffix == "/turns")
                {
                    return JsonResponse(new { turns = Array.Empty<object>() });
                }

                if (request.Method == HttpMethod.Get && suffix == "/children")
                {
                    return JsonResponse(Array.Empty<object>());
                }

                if (request.Method == HttpMethod.Post && suffix == "/prompt_async")
                {
                    lock (_sync)
                    {
                        _promptSessionIds.Add(sessionId);
                    }

                    return JsonResponse(new { ok = true });
                }
            }

            if (request.Method == HttpMethod.Get && path == "/permission")
            {
                return JsonResponse(Array.Empty<object>());
            }

            if (request.Method == HttpMethod.Get && path == "/question")
            {
                return JsonResponse(Array.Empty<object>());
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound)
            {
                Content = new StringContent(path),
            };
        }

        private static object CreateSessionInfo(string sessionId)
        {
            return new { id = sessionId, title = "New session" };
        }

        private static bool TryGetSessionPath(string path, out string sessionId, out string suffix)
        {
            sessionId = string.Empty;
            suffix = string.Empty;
            const string prefix = "/session/";
            if (!path.StartsWith(prefix, StringComparison.Ordinal))
            {
                return false;
            }

            var rest = path[prefix.Length..];
            var slashIndex = rest.IndexOf('/', StringComparison.Ordinal);
            if (slashIndex < 0)
            {
                sessionId = Uri.UnescapeDataString(rest);
                return !string.IsNullOrWhiteSpace(sessionId);
            }

            sessionId = Uri.UnescapeDataString(rest[..slashIndex]);
            suffix = rest[slashIndex..];
            return !string.IsNullOrWhiteSpace(sessionId);
        }

        private static HttpResponseMessage JsonResponse(object payload)
        {
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"),
            };
        }

        private sealed class Handler(MultiSessionOpenCodeServer server) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                return Task.FromResult(server.Handle(request));
            }
        }
    }

    private sealed class SseStream : Stream
    {
        private readonly Channel<byte[]> _chunks = Channel.CreateUnbounded<byte[]>();
        private byte[]? _currentChunk;
        private int _currentOffset;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public void WriteEvent(string json)
        {
            _chunks.Writer.TryWrite(Encoding.UTF8.GetBytes($"data: {json}\n\n"));
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            return ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (TryCopyCurrentChunk(buffer.Span, out var copied))
            {
                return copied;
            }

            while (await _chunks.Reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false))
            {
                if (!_chunks.Reader.TryRead(out var chunk))
                {
                    continue;
                }

                _currentChunk = chunk;
                _currentOffset = 0;
                if (TryCopyCurrentChunk(buffer.Span, out copied))
                {
                    return copied;
                }
            }

            return 0;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _chunks.Writer.TryComplete();
            }

            base.Dispose(disposing);
        }

        private bool TryCopyCurrentChunk(Span<byte> buffer, out int copied)
        {
            copied = 0;
            if (_currentChunk is null)
            {
                return false;
            }

            var remaining = _currentChunk.Length - _currentOffset;
            if (remaining <= 0)
            {
                _currentChunk = null;
                _currentOffset = 0;
                return false;
            }

            copied = Math.Min(buffer.Length, remaining);
            _currentChunk.AsSpan(_currentOffset, copied).CopyTo(buffer);
            _currentOffset += copied;
            if (_currentOffset >= _currentChunk.Length)
            {
                _currentChunk = null;
                _currentOffset = 0;
            }

            return true;
        }
    }
}
