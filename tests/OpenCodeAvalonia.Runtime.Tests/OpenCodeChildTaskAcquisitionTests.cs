using System.Collections;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.Json;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class OpenCodeChildTaskAcquisitionTests
{
    private static readonly Uri Endpoint = new("https://sidecar.test:7443/");
    private const string ChildSessionId = "child-id";

    [Fact]
    public async Task CompleteAggregatePaginates101MessagesWithExactCursorAndCanonicalDuration()
    {
        var requests = new List<CapturedRequest>();
        var handler = new DelegateHandler((request, _) =>
        {
            requests.Add(CapturedRequest.Create(request));
            var query = request.RequestUri?.Query ?? string.Empty;
            if (!query.Contains("before=", StringComparison.Ordinal))
            {
                var response = JsonResponse(BuildMessages(1, 100));
                response.Headers.TryAddWithoutValidation("X-Next-Cursor", "next_cursor-1");
                response.Headers.TryAddWithoutValidation(
                    "Link",
                    $"<{Endpoint}session/{ChildSessionId}/message?limit=100&before=next_cursor-1>; rel=next");
                return Task.FromResult(response);
            }

            return Task.FromResult(JsonResponse(BuildMessages(0, 1)));
        });
        await using var session = CreateSession(handler);

        var aggregate = await FetchAggregateAsync(session);

        Assert.Equal(101, GetProperty<int>(aggregate, "ToolCallCount"));
        Assert.Equal(TimeSpan.FromSeconds(69), GetProperty<TimeSpan?>(aggregate, "Duration"));
        Assert.Collection(
            requests,
            request =>
            {
                Assert.Equal($"/session/{ChildSessionId}/message?limit=100", request.PathAndQuery);
                Assert.Equal(Uri.EscapeDataString(Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar)), request.WorkspaceHeader);
            },
            request => Assert.Equal(
                $"/session/{ChildSessionId}/message?limit=100&before=next_cursor-1",
                request.PathAndQuery));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(99)]
    [InlineData(100)]
    public async Task CompleteAggregateAcceptsSinglePageCountBoundaries(int count)
    {
        var handler = new DelegateHandler((_, _) => Task.FromResult(JsonResponse(BuildMessages(0, count))));
        await using var session = CreateSession(handler);

        var aggregate = await FetchAggregateAsync(session);

        Assert.Equal(count, GetProperty<int>(aggregate, "ToolCallCount"));
    }

    [Fact]
    public async Task CompleteAggregateAcceptsExactly2000MessagesAcross20Pages()
    {
        var page = 0;
        var handler = new DelegateHandler((_, _) =>
        {
            var current = Interlocked.Increment(ref page);
            var response = JsonResponse(BuildMessages((current - 1) * 100, 100));
            if (current < 20)
            {
                response.Headers.TryAddWithoutValidation("X-Next-Cursor", $"cursor-{current}");
            }

            return Task.FromResult(response);
        });
        await using var session = CreateSession(handler);

        var aggregate = await FetchAggregateAsync(session);

        Assert.Equal(2000, GetProperty<int>(aggregate, "ToolCallCount"));
        Assert.Equal(20, page);
    }

    [Fact]
    public async Task CompleteAggregateEnforcesByteCapForUnknownLengthStream()
    {
        var bytes = Encoding.UTF8.GetBytes("\"" + new string('x', 8 * 1024 * 1024) + "\"");
        var handler = new DelegateHandler((_, _) =>
        {
            var content = new StreamContent(new MemoryStream(bytes, writable: false));
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            content.Headers.ContentLength = null;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });
        await using var session = CreateSession(handler);

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => FetchAggregateAsync(session));

        AssertAcquisitionFailure(exception, "byte-cap");
    }

    [Theory]
    [InlineData(HttpStatusCode.NonAuthoritativeInformation)]
    [InlineData(HttpStatusCode.PartialContent)]
    [InlineData((HttpStatusCode)226)]
    [InlineData(HttpStatusCode.Redirect)]
    public async Task CompleteAggregateRejectsEveryNon200Status(HttpStatusCode status)
    {
        var handler = new DelegateHandler((_, _) => Task.FromResult(JsonResponse(Array.Empty<object>(), status)));
        await using var session = CreateSession(handler);

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => FetchAggregateAsync(session));

        AssertAcquisitionFailure(exception, "http-status", (int)status);
    }

    [Theory]
    [InlineData("media", "response-headers")]
    [InlineData("encoding", "response-headers")]
    [InlineData("range", "response-headers")]
    [InlineData("route", "origin-or-route")]
    [InlineData("origin", "origin-or-route")]
    public async Task CompleteAggregateRejectsTransformedOrMisdirectedResponses(string mode, string expectedCode)
    {
        var handler = new DelegateHandler((request, _) =>
        {
            var response = JsonResponse(Array.Empty<object>());
            switch (mode)
            {
                case "media":
                    response.Content.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
                    break;
                case "encoding":
                    response.Content.Headers.ContentEncoding.Add("gzip");
                    break;
                case "range":
                    response.Content.Headers.ContentRange = new ContentRangeHeaderValue(0, 1, 2);
                    break;
                case "route":
                    response.RequestMessage = new HttpRequestMessage(HttpMethod.Get, new Uri(Endpoint, "/different"));
                    break;
                case "origin":
                    response.RequestMessage = new HttpRequestMessage(HttpMethod.Get, "https://other.test/session/child-id/message?limit=100");
                    break;
            }

            return Task.FromResult(response);
        });
        await using var session = CreateSession(handler);

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => FetchAggregateAsync(session));

        AssertAcquisitionFailure(exception, expectedCode);
    }

    [Theory]
    [InlineData("malformed-cursor", "cursor-malformed")]
    [InlineData("link-without-cursor", "link-malformed")]
    [InlineData("disagreeing-link", "link-disagreement")]
    [InlineData("duplicate-cursor", "cursor-duplicate")]
    public async Task CompleteAggregateRejectsUntrustedPaginationHeaders(string mode, string expectedCode)
    {
        var handler = new DelegateHandler((_, _) =>
        {
            var response = JsonResponse(Array.Empty<object>());
            switch (mode)
            {
                case "malformed-cursor":
                    response.Headers.TryAddWithoutValidation("X-Next-Cursor", "not valid!");
                    break;
                case "link-without-cursor":
                    response.Headers.TryAddWithoutValidation("Link", $"<{Endpoint}session/{ChildSessionId}/message?limit=100&before=cursor>; rel=next");
                    break;
                case "disagreeing-link":
                    response.Headers.TryAddWithoutValidation("X-Next-Cursor", "cursor");
                    response.Headers.TryAddWithoutValidation("Link", $"<{Endpoint}session/other/message?limit=100&before=cursor>; rel=next");
                    break;
                case "duplicate-cursor":
                    response.Headers.TryAddWithoutValidation("X-Next-Cursor", new[] { "one", "two" });
                    break;
            }

            return Task.FromResult(response);
        });
        await using var session = CreateSession(handler);

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => FetchAggregateAsync(session));

        AssertAcquisitionFailure(exception, expectedCode);
    }

    [Fact]
    public async Task CompleteAggregateRejectsCursorCycleAndPage20Continuation()
    {
        var cycleHandler = new DelegateHandler((_, _) =>
        {
            var response = JsonResponse(Array.Empty<object>());
            response.Headers.TryAddWithoutValidation("X-Next-Cursor", "same");
            return Task.FromResult(response);
        });
        await using (var cycleSession = CreateSession(cycleHandler))
        {
            var cycle = await Assert.ThrowsAnyAsync<Exception>(() => FetchAggregateAsync(cycleSession));
            AssertAcquisitionFailure(cycle, "cursor-cycle");
        }

        var page = 0;
        var pageCapHandler = new DelegateHandler((_, _) =>
        {
            var response = JsonResponse(Array.Empty<object>());
            response.Headers.TryAddWithoutValidation("X-Next-Cursor", $"cursor-{Interlocked.Increment(ref page)}");
            return Task.FromResult(response);
        });
        await using var pageCapSession = CreateSession(pageCapHandler);

        var pageCap = await Assert.ThrowsAnyAsync<Exception>(() => FetchAggregateAsync(pageCapSession));

        AssertAcquisitionFailure(pageCap, "page-cap");
        Assert.Equal(20, page);
    }

    [Fact]
    public async Task CompleteAggregateRejectsLengthAndMessageCapsBeforePublishingResult()
    {
        var lengthHandler = new DelegateHandler((_, _) =>
        {
            var response = JsonResponse(Array.Empty<object>());
            response.Content.Headers.ContentLength = 8L * 1024 * 1024 + 1;
            return Task.FromResult(response);
        });
        await using (var lengthSession = CreateSession(lengthHandler))
        {
            var length = await Assert.ThrowsAnyAsync<Exception>(() => FetchAggregateAsync(lengthSession));
            AssertAcquisitionFailure(length, "byte-cap");
        }

        var countHandler = new DelegateHandler((_, _) => Task.FromResult(JsonResponse(BuildMessages(0, 2001))));
        await using var countSession = CreateSession(countHandler);

        var count = await Assert.ThrowsAnyAsync<Exception>(() => FetchAggregateAsync(countSession));

        AssertAcquisitionFailure(count, "aggregate-cap");
    }

    [Fact]
    public async Task CompleteAggregateCountsDuplicateMessageRowsTowardTheHardCap()
    {
        var duplicate = BuildMessage(0);
        var handler = new DelegateHandler((_, _) => Task.FromResult(JsonResponse(
            Enumerable.Repeat(duplicate, 2001).ToArray())));
        await using var session = CreateSession(handler);

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => FetchAggregateAsync(session));

        AssertAcquisitionFailure(exception, "aggregate-cap");
    }

    public static TheoryData<string, string> DuplicateAggregateIdentityCases => new()
    {
        { "[{\"info\":{\"id\":\"m0\",\"id\":\"m1\",\"role\":\"user\",\"sessionID\":\"child-id\"},\"parts\":[]}]", "message-identity" },
        { "[{\"info\":{\"id\":\"m0\",\"role\":\"user\",\"sessionID\":\"child-id\",\"time\":{\"created\":1,\"created\":2}},\"parts\":[]}]", "time-conflict" },
        { "[{\"info\":{\"id\":\"m0\",\"role\":\"assistant\",\"sessionID\":\"child-id\"},\"parts\":[{\"id\":\"p0\",\"id\":\"p1\",\"type\":\"tool\",\"tool\":\"glob\"}]}]", "part-identity" },
    };

    [Theory]
    [MemberData(nameof(DuplicateAggregateIdentityCases))]
    public async Task CompleteAggregateRejectsDuplicateIdentityAndTimeFacts(string json, string expectedCode)
    {
        var handler = new DelegateHandler((_, _) => Task.FromResult(JsonResponseRaw(json)));
        await using var session = CreateSession(handler);

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => FetchAggregateAsync(session));

        AssertAcquisitionFailure(exception, expectedCode);
    }

    [Fact]
    public async Task CompleteAggregateAcceptsExactly10000PartsAndRejects10001()
    {
        var acceptedHandler = new DelegateHandler((_, _) =>
            Task.FromResult(JsonResponse(new[] { BuildMessageWithPartCount(10_000) })));
        await using (var acceptedSession = CreateSession(acceptedHandler))
        {
            var accepted = await FetchAggregateAsync(acceptedSession);
            Assert.Equal(10_000, GetProperty<int>(accepted, "ToolCallCount"));
        }

        var rejectedHandler = new DelegateHandler((_, _) =>
            Task.FromResult(JsonResponse(new[] { BuildMessageWithPartCount(10_001) })));
        await using var rejectedSession = CreateSession(rejectedHandler);

        var rejected = await Assert.ThrowsAnyAsync<Exception>(() => FetchAggregateAsync(rejectedSession));

        AssertAcquisitionFailure(rejected, "aggregate-cap");
    }

    [Fact]
    public async Task CompleteAggregateOmitsDurationWhenLatestAssistantCompletesBeforeItStarts()
    {
        var payload = new object[]
        {
            new
            {
                info = new { id = "m-user", role = "user", sessionID = ChildSessionId, time = new { created = 1000L } },
                parts = new[] { new { id = "p-user", type = "text" } },
            },
            new
            {
                info = new { id = "m-assistant", role = "assistant", sessionID = ChildSessionId, time = new { created = 5000L, completed = 2000L } },
                parts = new[] { new { id = "p-assistant", type = "text" } },
            },
        };
        var handler = new DelegateHandler((_, _) => Task.FromResult(JsonResponse(payload)));
        await using var session = CreateSession(handler);

        var aggregate = await FetchAggregateAsync(session);

        Assert.Null(GetProperty<TimeSpan?>(aggregate, "Duration"));
    }

    [Fact]
    public async Task CompleteAggregateCollapsesIdenticalDuplicatesAndRejectsConflictingPartOwnership()
    {
        var duplicate = BuildMessages(0, 1);
        var duplicatePage = 0;
        var duplicateHandler = new DelegateHandler((_, _) =>
        {
            var response = JsonResponse(duplicate);
            if (Interlocked.Increment(ref duplicatePage) == 1)
            {
                response.Headers.TryAddWithoutValidation("X-Next-Cursor", "next");
            }

            return Task.FromResult(response);
        });
        await using (var duplicateSession = CreateSession(duplicateHandler))
        {
            var result = await FetchAggregateAsync(duplicateSession);
            Assert.Equal(1, GetProperty<int>(result, "ToolCallCount"));
        }

        var conflictPage = 0;
        var conflictHandler = new DelegateHandler((_, _) =>
        {
            var index = Interlocked.Increment(ref conflictPage);
            var payload = index == 1
                ? new[] { BuildMessage(0, partId: "shared-part") }
                : new[] { BuildMessage(1, partId: "shared-part") };
            var response = JsonResponse(payload);
            if (index == 1)
            {
                response.Headers.TryAddWithoutValidation("X-Next-Cursor", "next");
            }

            return Task.FromResult(response);
        });
        await using var conflictSession = CreateSession(conflictHandler);

        var conflict = await Assert.ThrowsAnyAsync<Exception>(() => FetchAggregateAsync(conflictSession));

        AssertAcquisitionFailure(conflict, "part-conflict");
    }

    [Fact]
    public async Task CompleteAggregateRejectsMissingPartIdentityWithoutLeakingPayloadOrLastError()
    {
        const string sentinel = "ordinary-child-sentinel";
        var payload = new[]
        {
            new
            {
                info = new { id = "m0", role = "user", sessionID = ChildSessionId, time = new { created = 1000L } },
                parts = new[] { new { type = "tool", tool = sentinel } },
            },
        };
        var handler = new DelegateHandler((_, _) => Task.FromResult(JsonResponse(payload)));
        await using var session = CreateSession(handler);

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => FetchAggregateAsync(session));

        AssertAcquisitionFailure(exception, "part-identity");
        Assert.DoesNotContain(sentinel, exception.ToString(), StringComparison.Ordinal);
        Assert.Null(session.LastError);
    }

    [Fact]
    public async Task ExactOriginPreflightAcceptsMatchingForegroundReceipt()
    {
        var payload = new[]
        {
            new
            {
                id = "child-0",
                parentSessionId = "parent",
                title = "Task child",
                metadata = new
                {
                    taskOrigin = new
                    {
                        parentSessionId = "parent",
                        sourceMessageId = "message-0",
                        toolCallId = "call-0",
                        childSessionId = "child-0",
                        agent = "agent",
                        background = false,
                    },
                },
            },
        };
        var handler = new DelegateHandler((_, _) => Task.FromResult(JsonResponse(payload)));
        await using var session = CreateSession(handler);
        var result = await FetchExactOriginAsync(session);

        Assert.NotNull(result);
    }

    [Fact]
    public async Task ExactOriginPreflightRejectsConflictingDuplicateChildRows()
    {
        var payload = new object[]
        {
            BuildExactOriginChild("agent"),
            BuildExactOriginChild("other-agent"),
        };
        var handler = new DelegateHandler((_, _) => Task.FromResult(JsonResponse(payload)));
        await using var session = CreateSession(handler);

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => FetchExactOriginAsync(session));

        AssertAcquisitionFailure(exception, "origin-unavailable");
    }

    [Fact]
    public async Task SchedulerCoalescesIdenticalRevisionAndRunsOnlyLatestChangedTrailingRevision()
    {
        var firstEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var childMessagePaths = new List<string>();
        var requestOrdinal = 0;
        var handler = new DelegateHandler(async (request, cancellationToken) =>
        {
            if (Interlocked.Increment(ref requestOrdinal) == 1)
            {
                firstEntered.TrySetResult();
                await releaseFirst.Task.WaitAsync(cancellationToken);
            }

            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path.EndsWith("/children", StringComparison.Ordinal))
            {
                return JsonResponse(new[]
                {
                    BuildExactOriginChild("agent", "child-0", "message-0", "call-0"),
                    BuildExactOriginChild("agent", "child-1", "message-0", "call-0"),
                    BuildExactOriginChild("agent", "child-2", "message-0", "call-0"),
                });
            }

            lock (childMessagePaths)
            {
                childMessagePaths.Add(path);
            }

            return JsonResponse(Array.Empty<object>());
        });
        await using var session = CreateSession(handler);
        var enqueue = typeof(OpenCodeRuntimeSession).GetMethod(
            "EnqueueChildTaskAcquisition",
            BindingFlags.Instance | BindingFlags.NonPublic)!;

        enqueue.Invoke(session, new[] { CreateSchedulerRequest(0, keyIndex: 0) });
        await firstEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        enqueue.Invoke(session, new[] { CreateSchedulerRequest(0, keyIndex: 0) });

        var states = (IDictionary)GetPrivateField(session, "_childTaskScheduledStates");
        var state = Assert.Single(states.Values.Cast<object>());
        Assert.False(GetProperty<bool>(state, "Dirty"));

        enqueue.Invoke(session, new[] { CreateSchedulerRequest(1, keyIndex: 0) });
        enqueue.Invoke(session, new[] { CreateSchedulerRequest(2, keyIndex: 0) });
        state = Assert.Single(states.Values.Cast<object>());
        Assert.True(GetProperty<bool>(state, "Dirty"));
        Assert.Equal("child-2", GetProperty<string>(GetProperty<object>(state, "Latest"), "ChildSessionId"));

        releaseFirst.TrySetResult();
        await WaitUntilAsync(
            () =>
            {
                lock (childMessagePaths)
                {
                    return childMessagePaths.Contains("/session/child-2/message", StringComparer.Ordinal);
                }
            },
            TimeSpan.FromSeconds(5));
        await WaitUntilAsync(() => states.Count == 0, TimeSpan.FromSeconds(5));

        lock (childMessagePaths)
        {
            Assert.Equal(2, childMessagePaths.Count);
            Assert.Contains("/session/child-0/message", childMessagePaths);
            Assert.Contains("/session/child-2/message", childMessagePaths);
            Assert.DoesNotContain("/session/child-1/message", childMessagePaths);
        }
    }

    [Fact]
    public async Task SchedulerDisposalCancelsActiveRequestAndDrainsWorkers()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handler = new DelegateHandler(async (_, cancellationToken) =>
        {
            entered.TrySetResult();
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                cancelled.TrySetResult();
                throw;
            }

            return JsonResponse(Array.Empty<object>());
        });
        var session = CreateSession(handler);
        var enqueue = typeof(OpenCodeRuntimeSession).GetMethod(
            "EnqueueChildTaskAcquisition",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        enqueue.Invoke(session, new[] { CreateSchedulerRequest(0) });
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        await session.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));

        await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(0, GetCollectionCount(GetPrivateField(session, "_childTaskScheduledStates")));
        Assert.Empty(((IEnumerable)GetPrivateField(session, "_childTaskSchedulerWorkers")).Cast<object>());
    }

    [Fact]
    public async Task SchedulerKeepsFirst64StructuralKeysAndOmitsThe65thWithoutBlockingCaller()
    {
        var started = 0;
        var handler = new DelegateHandler(async (_, cancellationToken) =>
        {
            Interlocked.Increment(ref started);
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return JsonResponse(Array.Empty<object>());
        });
        await using var session = CreateSession(handler);
        var enqueue = typeof(OpenCodeRuntimeSession).GetMethod(
            "EnqueueChildTaskAcquisition",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        var stopwatch = Stopwatch.StartNew();

        for (var index = 0; index < 65; index++)
        {
            enqueue.Invoke(session, new[] { CreateSchedulerRequest(index) });
        }

        stopwatch.Stop();
        var states = GetPrivateField(session, "_childTaskScheduledStates");
        Assert.Equal(64, GetCollectionCount(states));
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(1), $"Enqueue took {stopwatch.Elapsed}.");
        Assert.True(Volatile.Read(ref started) <= 2);
    }

    private static object[] BuildMessages(int start, int count)
    {
        return Enumerable.Range(start, count).Select(index => BuildMessage(index)).ToArray();
    }

    private static object BuildMessage(int index, string? partId = null)
    {
        var role = index == 0 ? "user" : "assistant";
        var created = 1000L + index * 500L;
        long? completed = role == "assistant" ? created + 500L : null;
        if (index == 100)
        {
            completed = 70_000L;
        }

        var messageId = $"m{index:D4}";
        return new
        {
            info = new
            {
                id = messageId,
                role,
                sessionID = ChildSessionId,
                time = new { created, completed },
            },
            parts = new[]
            {
                new
                {
                    id = partId ?? $"p{index:D4}",
                    type = "tool",
                    tool = index % 2 == 0 ? "glob" : "read",
                    messageID = messageId,
                    sessionID = ChildSessionId,
                },
            },
        };
    }

    private static object BuildMessageWithPartCount(int count)
    {
        return new
        {
            info = new
            {
                id = "many-parts",
                role = "assistant",
                sessionID = ChildSessionId,
                time = new { created = 1000L, completed = 2000L },
            },
            parts = Enumerable.Range(0, count)
                .Select(index => new
                {
                    id = $"part-{index:D5}",
                    type = "tool",
                    tool = "glob",
                    messageID = "many-parts",
                    sessionID = ChildSessionId,
                })
                .ToArray(),
        };
    }

    private static object BuildExactOriginChild(
        string agent,
        string childSessionId = "child-0",
        string sourceMessageId = "message-0",
        string toolCallId = "call-0")
    {
        return new
        {
            id = childSessionId,
            parentSessionId = "parent",
            title = "Task child",
            metadata = new
            {
                taskOrigin = new
                {
                    parentSessionId = "parent",
                    sourceMessageId,
                    toolCallId,
                    childSessionId,
                    agent,
                    background = false,
                },
            },
        };
    }

    private static OpenCodeRuntimeSession CreateSession(HttpMessageHandler handler)
    {
        var primary = new HttpClient(handler, disposeHandler: false)
        {
            BaseAddress = Endpoint,
            Timeout = Timeout.InfiniteTimeSpan,
        };
        return new OpenCodeRuntimeSession(
            new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = Path.GetTempPath(),
                AcquisitionKind = OpenCodeRuntimeAcquisitionKind.ExternalEndpoint,
                ServerEndpoint = Endpoint,
                CreateSessionOnStart = false,
            },
            primary,
            httpClientFactory: endpoint => new HttpClient(handler, disposeHandler: false)
            {
                BaseAddress = endpoint,
                Timeout = Timeout.InfiniteTimeSpan,
            });
    }

    private static async Task<object> FetchAggregateAsync(OpenCodeRuntimeSession session)
    {
        var method = typeof(OpenCodeRuntimeSession).GetMethod(
            "FetchCompleteChildAggregateAsync",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        var task = (Task)method.Invoke(session, new object[] { ChildSessionId, CancellationToken.None })!;
        await task;
        return task.GetType().GetProperty("Result")!.GetValue(task)!;
    }

    private static async Task<object> FetchExactOriginAsync(OpenCodeRuntimeSession session)
    {
        var method = typeof(OpenCodeRuntimeSession).GetMethod(
            "FetchExactTaskOriginAsync",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        var task = (Task)method.Invoke(session, new[] { CreateSchedulerRequest(0), CancellationToken.None })!;
        await task;
        return task.GetType().GetProperty("Result")!.GetValue(task)!;
    }

    private static object CreateSchedulerRequest(int index, int? keyIndex = null)
    {
        var structuralIndex = keyIndex ?? index;
        var owner = typeof(OpenCodeRuntimeSession);
        var revisionType = owner.GetNestedType("ChildTaskRevision", BindingFlags.NonPublic)!;
        var revision = Activator.CreateInstance(
            revisionType,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            binder: null,
            args: new object?[]
            {
                $"child-{index}",
                "agent",
                false,
                OpenCodeTaskInputClassification.Fresh,
                OpenCodeToolStatus.Completed,
                OpenCodeTaskInputClassification.Fresh,
                false,
                false,
                DateTimeOffset.UnixEpoch,
            },
            culture: null)!;
        var requestType = owner.GetNestedType("ChildTaskAcquisitionRequest", BindingFlags.NonPublic)!;
        return Activator.CreateInstance(
            requestType,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            binder: null,
            args: new object?[]
            {
                new OpenCodeSessionBoundTaskKey("parent", $"message-{structuralIndex}", $"call-{structuralIndex}"),
                $"child-{index}",
                "agent",
                "description",
                Path.GetTempPath(),
                0L,
                revision,
                DateTimeOffset.UtcNow,
            },
            culture: null)!;
    }

    private static HttpResponseMessage JsonResponse(object payload, HttpStatusCode status = HttpStatusCode.OK)
    {
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"),
        };
    }

    private static HttpResponseMessage JsonResponseRaw(string json)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
    }

    private static T GetProperty<T>(object instance, string name)
    {
        return (T)instance.GetType().GetProperty(name)!.GetValue(instance)!;
    }

    private static object GetPrivateField(object instance, string name)
    {
        return instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(instance)!;
    }

    private static int GetCollectionCount(object collection)
    {
        return (int)collection.GetType().GetProperty("Count")!.GetValue(collection)!;
    }

    private static async Task WaitUntilAsync(Func<bool> predicate, TimeSpan timeout)
    {
        var started = Stopwatch.StartNew();
        while (!predicate())
        {
            if (started.Elapsed >= timeout)
            {
                throw new TimeoutException($"Condition was not satisfied within {timeout}.");
            }

            await Task.Delay(10);
        }
    }

    private static void AssertAcquisitionFailure(Exception exception, string code, int? status = null)
    {
        Assert.Equal("ChildTaskAcquisitionException", exception.GetType().Name);
        Assert.Equal(code, GetProperty<string>(exception, "Code"));
        Assert.Equal(status, GetProperty<int?>(exception, "StatusCode"));
        Assert.Empty(exception.Data);
    }

    private sealed class DelegateHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var response = await handler(request, cancellationToken);
            response.RequestMessage ??= request;
            return response;
        }
    }

    private sealed record CapturedRequest(string PathAndQuery, string? WorkspaceHeader)
    {
        public static CapturedRequest Create(HttpRequestMessage request)
        {
            var path = request.RequestUri?.GetComponents(UriComponents.PathAndQuery, UriFormat.UriEscaped) ?? string.Empty;
            var workspace = request.Headers.TryGetValues("x-opencode-directory", out var values)
                ? Assert.Single(values)
                : null;
            return new CapturedRequest("/" + path.TrimStart('/'), workspace);
        }
    }
}
