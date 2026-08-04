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

    [Fact]
    public async Task CompleteAggregateIsolatesExactResumedTurn()
    {
        const string oldTurn = "turn-old";
        const string resumedTurn = "turn-resumed";
        var handler = new DelegateHandler((_, _) => Task.FromResult(JsonResponse(new object[]
        {
            BuildInvocationMessage(oldTurn, "user", 1_000),
            BuildInvocationMessage("assistant-old", "assistant", 2_000, 3_000, oldTurn, "call-old"),
            BuildInvocationMessage(resumedTurn, "user", 10_000),
            BuildInvocationMessage("assistant-resumed-a", "assistant", 11_000, 12_000, resumedTurn, "call-resumed-a"),
            BuildInvocationMessage("assistant-resumed-b", "assistant", 13_000, 16_000, resumedTurn, "call-resumed-b"),
        })));
        await using var session = CreateSession(handler);

        var aggregate = await FetchAggregateAsync(session, resumedTurn);

        Assert.Equal(2, GetProperty<int>(aggregate, "ToolCallCount"));
        Assert.Equal(TimeSpan.FromSeconds(6), GetProperty<TimeSpan?>(aggregate, "Duration"));
    }

    [Fact]
    public async Task CompleteAggregateRejectsMissingResumedTurnBoundary()
    {
        var handler = new DelegateHandler((_, _) => Task.FromResult(JsonResponse(new object[]
        {
            BuildInvocationMessage("turn-other", "user", 1_000),
            BuildInvocationMessage("assistant-other", "assistant", 2_000, 3_000, "turn-other", "call-other"),
        })));
        await using var session = CreateSession(handler);

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => FetchAggregateAsync(session, "turn-missing"));

        AssertAcquisitionFailure(exception, "turn-boundary-unavailable");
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
    public async Task ExactOriginPreflightRejectsDistinctChildrenClaimingSameStructuralTaskKey()
    {
        var handler = new DelegateHandler((_, _) => Task.FromResult(JsonResponse(new[]
        {
            BuildExactOriginChild("agent", "child-0", "message-0", "call-0"),
            BuildExactOriginChild("agent", "child-other", "message-0", "call-0"),
        })));
        await using var session = CreateSession(handler);

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => FetchExactOriginAsync(session));

        AssertAcquisitionFailure(exception, "origin-unavailable");
    }

    [Fact]
    public async Task ExactOriginPostflightDuplicatePreventsVerifiedReceipt()
    {
        var childrenRequests = 0;
        var handler = new DelegateHandler((request, _) =>
        {
            if (request.RequestUri?.AbsolutePath.EndsWith("/children", StringComparison.Ordinal) == true)
            {
                var duplicate = Interlocked.Increment(ref childrenRequests) > 1;
                return Task.FromResult(JsonResponse(duplicate
                    ? new[]
                    {
                        BuildExactOriginChild("agent", "child-0", "message-0", "call-0"),
                        BuildExactOriginChild("agent", "child-other", "message-0", "call-0"),
                    }
                    : new[] { BuildExactOriginChild("agent", "child-0", "message-0", "call-0") }));
            }

            return Task.FromResult(JsonResponse(Array.Empty<object>()));
        });
        await using var session = CreateSession(handler);
        var acquire = typeof(OpenCodeRuntimeSession).GetMethod(
            "AcquireCompletedTaskReceiptAsync",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        var task = (Task)acquire.Invoke(session, [CreateSchedulerRequest(0), CancellationToken.None])!;

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => task);

        AssertAcquisitionFailure(exception, "origin-unavailable");
        Assert.Equal(0, GetCollectionCount(GetPrivateField(session, "_verifiedCompletedTaskReceipts")));
    }

    [Fact]
    public async Task SchedulerCoalescesIdenticalRevisionAndRunsOnlyLatestChangedTrailingRevision()
    {
        var firstEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var childMessagePaths = new List<string>();
        var requestOrdinal = 0;
        var childrenRequestOrdinal = 0;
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
                    Interlocked.Increment(ref childrenRequestOrdinal) <= 2
                        ? BuildExactOriginChild("agent", "child-0", "message-0", "call-0")
                        : BuildExactOriginChild("agent", "child-2", "message-0", "call-0"),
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
        Assert.Equal(1L, GetProperty<long>(state, "RevisionEpoch"));

        enqueue.Invoke(session, new[] { CreateSchedulerRequest(1, keyIndex: 0) });
        enqueue.Invoke(session, new[] { CreateSchedulerRequest(2, keyIndex: 0) });
        state = Assert.Single(states.Values.Cast<object>());
        Assert.Equal(3L, GetProperty<long>(state, "RevisionEpoch"));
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

    [Fact]
    public async Task ManagedLeaseStopWhileWaitingForSlowLanePreventsQueuedRequestSend()
    {
        var running = 1;
        var sends = 0;
        var limiter = new OpenCodeSlowLaneLimiter();
        var firstLease = await limiter.AcquireAsync(CancellationToken.None);
        var secondLease = await limiter.AcquireAsync(CancellationToken.None);
        var handler = new DelegateHandler((_, _) =>
        {
            Interlocked.Increment(ref sends);
            return Task.FromResult(JsonResponse(Array.Empty<object>()));
        });
        await using var session = CreateSession(handler);
        SetPrivateField(
            session,
            "_serverLease",
            new OpenCodeSidecarLease(
                Endpoint,
                static () => ValueTask.CompletedTask,
                slowLaneLimiter: limiter,
                isRunning: () => Volatile.Read(ref running) == 1));

        var fetch = FetchAggregateAsync(session);
        await WaitUntilAsync(() => GetPrivateField<int>(limiter, "_queuedCount") == 1, TimeSpan.FromSeconds(5));
        Volatile.Write(ref running, 0);
        firstLease.Dispose();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => fetch);
        secondLease.Dispose();

        Assert.Contains("no longer supervised", exception.Message, StringComparison.Ordinal);
        Assert.Equal(0, Volatile.Read(ref sends));
    }

    [Fact]
    public async Task ManagedLeaseStopBetweenAggregatePagesPreventsNextPageSend()
    {
        var running = 1;
        var sends = 0;
        var handler = new DelegateHandler((_, _) =>
        {
            var ordinal = Interlocked.Increment(ref sends);
            var response = JsonResponse(BuildMessages(0, 1));
            if (ordinal == 1)
            {
                response.Headers.TryAddWithoutValidation("X-Next-Cursor", "next-page");
                Volatile.Write(ref running, 0);
            }

            return Task.FromResult(response);
        });
        await using var session = CreateSession(handler);
        SetPrivateField(
            session,
            "_serverLease",
            new OpenCodeSidecarLease(
                Endpoint,
                static () => ValueTask.CompletedTask,
                isRunning: () => Volatile.Read(ref running) == 1));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => FetchAggregateAsync(session));

        Assert.Contains("no longer supervised", exception.Message, StringComparison.Ordinal);
        Assert.Equal(1, Volatile.Read(ref sends));
    }

    [Fact]
    public async Task CompleteAggregateRequiresConsistentCanonicalCallIdentity()
    {
        var missingHandler = new DelegateHandler((_, _) => Task.FromResult(JsonResponseRaw(
            "[{\"info\":{\"id\":\"m0\",\"role\":\"assistant\",\"sessionID\":\"child-id\"},\"parts\":[{\"id\":\"p0\",\"type\":\"tool\",\"tool\":\"glob\"}]}]")));
        await using (var missingSession = CreateSession(missingHandler))
        {
            var missing = await Assert.ThrowsAnyAsync<Exception>(() => FetchAggregateAsync(missingSession));
            AssertAcquisitionFailure(missing, "tool-identity");
        }

        var duplicateHandler = new DelegateHandler((_, _) => Task.FromResult(JsonResponseRaw(
            "[{\"info\":{\"id\":\"m0\",\"role\":\"assistant\",\"sessionID\":\"child-id\"},\"parts\":[{\"id\":\"p0\",\"type\":\"tool\",\"tool\":\"glob\",\"callID\":\"one\",\"callID\":\"two\"}]}]")));
        await using (var duplicateSession = CreateSession(duplicateHandler))
        {
            var duplicate = await Assert.ThrowsAnyAsync<Exception>(() => FetchAggregateAsync(duplicateSession));
            AssertAcquisitionFailure(duplicate, "tool-identity");
        }

        var repeatedHandler = new DelegateHandler((_, _) => Task.FromResult(JsonResponseRaw(
            "[{\"info\":{\"id\":\"m0\",\"role\":\"assistant\",\"sessionID\":\"child-id\"},\"parts\":[{\"id\":\"p0\",\"type\":\"tool\",\"tool\":\"glob\",\"callID\":\"same\"},{\"id\":\"p1\",\"type\":\"tool\",\"tool\":\"glob\",\"callID\":\"same\"}]}]")));
        await using var repeatedSession = CreateSession(repeatedHandler);

        var repeated = await Assert.ThrowsAnyAsync<Exception>(() => FetchAggregateAsync(repeatedSession));

        AssertAcquisitionFailure(repeated, "call-conflict");
    }

    [Fact]
    public async Task CompleteAggregateCountsSameCallIdInDifferentMessagesAsStructuralCalls()
    {
        var payload = new[]
        {
            BuildMessage(0, callId: "shared-call"),
            BuildMessage(1, callId: "shared-call"),
        };
        var handler = new DelegateHandler((_, _) => Task.FromResult(JsonResponse(payload)));
        await using var session = CreateSession(handler);

        var aggregate = await FetchAggregateAsync(session);

        Assert.Equal(2, GetProperty<int>(aggregate, "ToolCallCount"));
    }

    [Fact]
    public async Task CompleteAggregateAcceptsOrdinaryChunkedAndIdentityResponses()
    {
        foreach (var mode in new[] { "chunked", "identity", "no-length" })
        {
            var handler = new DelegateHandler((_, _) =>
            {
                var response = JsonResponse(Array.Empty<object>());
                response.Content.Headers.ContentLength = null;
                if (mode == "chunked")
                {
                    response.Headers.TransferEncodingChunked = true;
                }
                else if (mode == "identity")
                {
                    response.Content.Headers.ContentEncoding.Add("identity");
                }

                return Task.FromResult(response);
            });
            await using var session = CreateSession(handler);

            var aggregate = await FetchAggregateAsync(session);

            Assert.Equal(0, GetProperty<int>(aggregate, "ToolCallCount"));
        }
    }

    [Theory]
    [InlineData("gzip")]
    [InlineData("duplicate-chunked")]
    [InlineData("chunked-with-length")]
    public async Task CompleteAggregateRejectsTransformedOrAmbiguousTransferCoding(string mode)
    {
        var handler = new DelegateHandler((_, _) =>
        {
            var response = JsonResponse(Array.Empty<object>());
            response.Content.Headers.ContentLength = null;
            switch (mode)
            {
                case "gzip":
                    response.Headers.TransferEncoding.ParseAdd("gzip");
                    break;
                case "duplicate-chunked":
                    response.Headers.TryAddWithoutValidation("Transfer-Encoding", "chunked, chunked");
                    break;
                case "chunked-with-length":
                    response.Headers.TransferEncodingChunked = true;
                    response.Content.Headers.ContentLength = 2;
                    break;
            }

            return Task.FromResult(response);
        });
        await using var session = CreateSession(handler);

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => FetchAggregateAsync(session));

        AssertAcquisitionFailure(exception, "response-headers");
    }

    [Fact]
    public async Task SchedulerRunsTrailingARevisionAfterAbaChange()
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
                });
            }

            lock (childMessagePaths)
            {
                childMessagePaths.Add(path);
            }

            return JsonResponse(Array.Empty<object>());
        });
        await using var session = CreateSession(handler);
        var enqueue = GetEnqueueMethod();

        enqueue.Invoke(session, new[] { CreateSchedulerRequest(0, keyIndex: 0) });
        await firstEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        enqueue.Invoke(session, new[] { CreateSchedulerRequest(1, keyIndex: 0) });
        enqueue.Invoke(session, new[] { CreateSchedulerRequest(0, keyIndex: 0) });
        releaseFirst.TrySetResult();

        await WaitUntilAsync(() =>
        {
            lock (childMessagePaths)
            {
                return childMessagePaths.Count == 2;
            }
        }, TimeSpan.FromSeconds(5));

        lock (childMessagePaths)
        {
            Assert.Equal(new[] { "/session/child-0/message", "/session/child-0/message" }, childMessagePaths);
        }
    }

    [Fact]
    public async Task SchedulerChangedTrailingRevisionGetsItsOwnDeadline()
    {
        var firstAggregateEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstCancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondAggregateEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var childrenRequestOrdinal = 0;
        var handler = new DelegateHandler(async (request, cancellationToken) =>
        {
            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path.EndsWith("/children", StringComparison.Ordinal))
            {
                return JsonResponse(new[]
                {
                    Interlocked.Increment(ref childrenRequestOrdinal) <= 1
                        ? BuildExactOriginChild("agent", "child-0", "message-0", "call-0")
                        : BuildExactOriginChild("agent", "child-1", "message-0", "call-0"),
                });
            }

            if (path == "/session/child-0/message")
            {
                firstAggregateEntered.TrySetResult();
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    firstCancelled.TrySetResult();
                    throw;
                }
            }

            if (path == "/session/child-1/message")
            {
                secondAggregateEntered.TrySetResult();
            }

            return JsonResponse(Array.Empty<object>());
        });
        await using var session = CreateSession(handler);
        var enqueue = GetEnqueueMethod();

        enqueue.Invoke(session, new[]
        {
            CreateSchedulerRequest(0, keyIndex: 0, enqueuedTimestamp: Stopwatch.GetTimestamp() - (long)(Stopwatch.Frequency * 9.5)),
        });
        await firstAggregateEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        enqueue.Invoke(session, new[] { CreateSchedulerRequest(1, keyIndex: 0) });

        await firstCancelled.Task.WaitAsync(TimeSpan.FromSeconds(3));
        await secondAggregateEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task SchedulerCancellationRemovesQueuedTokensAndSameKeyReaddRunsBehindExistingKey()
    {
        var entered = 0;
        var workersBlocked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseWorkers = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var aggregatePaths = new List<string>();
        var children = Enumerable.Range(0, 64)
            .Select(index => BuildExactOriginChild("agent", $"child-{index}", $"message-{index}", $"call-{index}"))
            .ToArray();
        var handler = new DelegateHandler(async (request, cancellationToken) =>
        {
            if (Interlocked.Increment(ref entered) <= 2)
            {
                if (Volatile.Read(ref entered) == 2)
                {
                    workersBlocked.TrySetResult();
                }

                await releaseWorkers.Task.WaitAsync(cancellationToken);
            }

            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path.EndsWith("/children", StringComparison.Ordinal))
            {
                return JsonResponse(children);
            }

            lock (aggregatePaths)
            {
                aggregatePaths.Add(path);
            }

            return JsonResponse(Array.Empty<object>());
        });
        await using var session = CreateSession(handler);
        var enqueue = GetEnqueueMethod();
        enqueue.Invoke(session, [CreateSchedulerRequest(0)]);
        enqueue.Invoke(session, [CreateSchedulerRequest(1)]);
        await workersBlocked.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var cancelExcept = typeof(OpenCodeRuntimeSession).GetMethod(
            "CancelChildTaskAcquisitionExcept",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        for (var index = 0; index < 128; index++)
        {
            enqueue.Invoke(session, [CreateSchedulerRequest(2)]);
            cancelExcept.Invoke(session, [new[]
            {
                new OpenCodeSessionBoundTaskKey("parent", "message-0", "call-0"),
                new OpenCodeSessionBoundTaskKey("parent", "message-1", "call-1"),
            }]);
        }

        Assert.Equal(0, GetCollectionCount(GetPrivateField(session, "_childTaskSchedulerQueue")));
        Assert.Equal(0, GetPrivateField<SemaphoreSlim>(session, "_childTaskSchedulerSignal").CurrentCount);

        enqueue.Invoke(session, [CreateSchedulerRequest(2)]);
        cancelExcept.Invoke(session, [new[]
        {
            new OpenCodeSessionBoundTaskKey("parent", "message-0", "call-0"),
            new OpenCodeSessionBoundTaskKey("parent", "message-1", "call-1"),
        }]);
        enqueue.Invoke(session, [CreateSchedulerRequest(3)]);
        enqueue.Invoke(session, [CreateSchedulerRequest(2)]);
        Assert.True(GetCollectionCount(GetPrivateField(session, "_childTaskSchedulerQueue")) <= 62);
        Assert.True(GetPrivateField<SemaphoreSlim>(session, "_childTaskSchedulerSignal").CurrentCount <= 62);
        var queuedKeys = Assert.IsAssignableFrom<IEnumerable>(GetPrivateField(session, "_childTaskSchedulerQueue"))
            .Cast<OpenCodeSessionBoundTaskKey>()
            .ToArray();
        Assert.Equal(["message-3", "message-2"], queuedKeys.Select(static key => key.SourceMessageId));

        releaseWorkers.TrySetResult();
        await WaitUntilAsync(() =>
        {
            lock (aggregatePaths)
            {
                return aggregatePaths.Contains("/session/child-3/message", StringComparer.Ordinal)
                    && aggregatePaths.Contains("/session/child-2/message", StringComparer.Ordinal);
            }
        }, TimeSpan.FromSeconds(5));

        Assert.Contains("/session/child-3/message", aggregatePaths);
        Assert.Contains("/session/child-2/message", aggregatePaths);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SchedulerDeadlineUsesMonotonicQueueBudgetDespiteWallClockMovement(bool moveWallForward)
    {
        var clock = new AdjustableTimeProvider();
        var entered = 0;
        var workersBlocked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseWorkers = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var aggregatePaths = new List<string>();
        var handler = new DelegateHandler(async (request, cancellationToken) =>
        {
            if (Interlocked.Increment(ref entered) <= 2)
            {
                if (Volatile.Read(ref entered) == 2)
                {
                    workersBlocked.TrySetResult();
                }

                await releaseWorkers.Task.WaitAsync(cancellationToken);
            }

            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path.EndsWith("/children", StringComparison.Ordinal))
            {
                return JsonResponse(Enumerable.Range(0, 3)
                    .Select(index => BuildExactOriginChild("agent", $"child-{index}", $"message-{index}", $"call-{index}"))
                    .ToArray());
            }

            lock (aggregatePaths)
            {
                aggregatePaths.Add(path);
            }

            return JsonResponse(Array.Empty<object>());
        });
        await using var session = CreateSession(handler, timeProvider: clock);
        var enqueue = GetEnqueueMethod();
        enqueue.Invoke(session, [CreateSchedulerRequest(0, enqueuedTimestamp: clock.GetTimestamp())]);
        enqueue.Invoke(session, [CreateSchedulerRequest(1, enqueuedTimestamp: clock.GetTimestamp())]);
        enqueue.Invoke(session, [CreateSchedulerRequest(2, enqueuedTimestamp: clock.GetTimestamp())]);
        await workersBlocked.Task.WaitAsync(TimeSpan.FromSeconds(5));

        clock.ShiftWallClock(moveWallForward ? TimeSpan.FromDays(30) : TimeSpan.FromDays(-30));
        clock.AdvanceMonotonic(moveWallForward ? TimeSpan.FromSeconds(1) : TimeSpan.FromSeconds(11));
        releaseWorkers.TrySetResult();
        await WaitUntilAsync(
            () => GetCollectionCount(GetPrivateField(session, "_childTaskScheduledStates")) == 0,
            TimeSpan.FromSeconds(5));

        lock (aggregatePaths)
        {
            Assert.Equal(moveWallForward, aggregatePaths.Contains("/session/child-2/message", StringComparer.Ordinal));
        }
    }

    [Fact]
    public async Task SchedulerDrainsQueuedDeadlineCallbackBeforeDisposingCancellationSource()
    {
        var clock = new LateCallbackTimeProvider();
        var aggregatePaths = new List<string>();
        var handler = new DelegateHandler((request, _) =>
        {
            lock (aggregatePaths)
            {
                aggregatePaths.Add(request.RequestUri?.AbsolutePath ?? string.Empty);
            }

            return Task.FromResult(JsonResponse(Array.Empty<object>()));
        });
        await using var session = CreateSession(handler, timeProvider: clock);
        var enqueue = GetEnqueueMethod();

        enqueue.Invoke(session, [CreateSchedulerRequest(0, enqueuedTimestamp: clock.GetTimestamp())]);
        await clock.CallbackQueued.WaitAsync(TimeSpan.FromSeconds(5));
        await clock.DisposalStarted.WaitAsync(TimeSpan.FromSeconds(5));

        clock.ReleaseCallback();
        await clock.CallbackCompleted.WaitAsync(TimeSpan.FromSeconds(5));
        await WaitUntilAsync(
            () => GetCollectionCount(GetPrivateField(session, "_childTaskScheduledStates")) == 0,
            TimeSpan.FromSeconds(5));

        await clock.DisposalCompleted.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Null(clock.CallbackException);
        Assert.All(
            GetPrivateField<IEnumerable<Task>>(session, "_childTaskSchedulerWorkers"),
            worker => Assert.False(worker.IsFaulted));
    }

    [Fact]
    public async Task SchedulerDeadlineIncludesSlowLaneWait()
    {
        var clock = new AdjustableTimeProvider();
        var limiter = new OpenCodeSlowLaneLimiter();
        var firstLease = await limiter.AcquireAsync(CancellationToken.None);
        var secondLease = await limiter.AcquireAsync(CancellationToken.None);
        var sends = 0;
        var handler = new DelegateHandler((_, _) =>
        {
            Interlocked.Increment(ref sends);
            return Task.FromResult(JsonResponse(Array.Empty<object>()));
        });
        await using var session = CreateSession(handler, timeProvider: clock);
        SetPrivateField(
            session,
            "_serverLease",
            new OpenCodeSidecarLease(Endpoint, static () => ValueTask.CompletedTask, slowLaneLimiter: limiter));
        GetEnqueueMethod().Invoke(session, [CreateSchedulerRequest(0, enqueuedTimestamp: clock.GetTimestamp())]);
        await WaitUntilAsync(() => GetPrivateField<int>(limiter, "_queuedCount") == 1, TimeSpan.FromSeconds(5));

        clock.AdvanceMonotonic(TimeSpan.FromSeconds(11));
        await WaitUntilAsync(
            () => GetCollectionCount(GetPrivateField(session, "_childTaskScheduledStates")) == 0,
            TimeSpan.FromSeconds(5));
        firstLease.Dispose();
        secondLease.Dispose();

        Assert.Equal(0, Volatile.Read(ref sends));
    }

    [Fact]
    public async Task VerifiedReceiptStoresNoChildReferenceAndRevisionMismatchIsNotCurrent()
    {
        var primaryHandler = new DelegateHandler((_, _) => Task.FromResult(JsonResponse(Array.Empty<object>())));
        await using var session = CreateSession(primaryHandler);
        var request = CreateSchedulerRequest(0, keyIndex: 0);
        var revision = GetProperty<object>(request, "Revision");
        var fingerprintMethod = typeof(OpenCodeRuntimeSession).GetMethod(
            "CreateTaskRevisionFingerprint",
            BindingFlags.Static | BindingFlags.NonPublic)!;
        var fingerprint = Assert.IsType<string>(fingerprintMethod.Invoke(null, new[] { revision }));
        var receiptType = typeof(OpenCodeRuntimeSession).GetNestedType(
            "VerifiedCompletedTaskReceipt",
            BindingFlags.NonPublic)!;
        Assert.Null(receiptType.GetProperty("ChildSession"));
        Assert.Null(receiptType.GetProperty("ChildSessionId"));
        Assert.Null(receiptType.GetProperty("ChildTurnMessageId"));
        var receipt = Activator.CreateInstance(
            receiptType,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            binder: null,
            args:
            [
                GetProperty<OpenCodeSessionBoundTaskKey>(request, "TaskKey"),
                "agent",
                OpenCodeTaskOriginAgentProvenance.Valid,
                OpenCodeTaskInputAgentProvenance.Valid,
                "description",
                null,
                DateTimeOffset.UnixEpoch,
                0L,
                GetCurrentEventConnectionOwnership(session),
                fingerprint,
                "source-fingerprint",
                OpenCodeTaskInputClassification.Fresh,
                true,
            ],
            culture: null)!;
        var store = typeof(OpenCodeRuntimeSession).GetMethod(
            "StoreVerifiedCompletedTaskReceipt",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        var hasCurrent = typeof(OpenCodeRuntimeSession).GetMethod(
            "HasCurrentVerifiedCompletedTaskReceipt",
            BindingFlags.Instance | BindingFlags.NonPublic)!;

        Assert.True((bool)store.Invoke(session, new[] { receipt })!);
        Assert.True((bool)hasCurrent.Invoke(session, new[] { request })!);
        var lifecycleReceipt = Assert.Single(session.ChildTaskLifecycles);
        Assert.Equal(OpenCodeTaskBindingAuthority.VerifiedCompletedReceipt, lifecycleReceipt.Authority);
        Assert.Equal(string.Empty, lifecycleReceipt.ChildSession.SessionId);
        Assert.Equal("message-0", lifecycleReceipt.SourceMessageId);
        Assert.Equal("call-0", lifecycleReceipt.ToolCallId);
        Assert.DoesNotContain("child-0", JsonSerializer.Serialize(receipt), StringComparison.Ordinal);
        Assert.DoesNotContain("child-0", JsonSerializer.Serialize(lifecycleReceipt), StringComparison.Ordinal);

        var changedChild = CreateSchedulerRequest(1, keyIndex: 0);
        Assert.False((bool)hasCurrent.Invoke(session, new[] { changedChild })!);

        var changedOrigin = CreateSchedulerRequest(0, keyIndex: 0, agent: "other-agent");
        Assert.False((bool)hasCurrent.Invoke(session, new[] { changedOrigin })!);

        var changedSource = CreateSchedulerRequest(
            0,
            keyIndex: 0,
            sourceCreatedAt: DateTimeOffset.UnixEpoch.AddSeconds(1));
        Assert.False((bool)hasCurrent.Invoke(session, new[] { changedSource })!);
        Assert.Equal(1, GetCollectionCount(GetPrivateField(session, "_verifiedCompletedTaskReceipts")));
    }

    [Fact]
    public async Task MalformedInputAgentProvenanceNeverIssuesChildHttpRequest()
    {
        var sends = 0;
        var handler = new DelegateHandler((_, _) =>
        {
            Interlocked.Increment(ref sends);
            return Task.FromResult(JsonResponse(Array.Empty<object>()));
        });
        await using var session = CreateSession(handler);
        SetProperty(session, nameof(OpenCodeRuntimeSession.SessionId), "parent");
        var reference = new OpenCodeSessionReference("child", "parent", "Child", null, "agent", null, "message", "call")
        {
            TaskOrigin = new OpenCodeTaskOrigin("parent", "message", "call", "child", "agent", false),
        };
        SetProperty(session, nameof(OpenCodeRuntimeSession.Capabilities), new OpenCodeSessionCapabilities { ChildSessions = [reference] });
        var tool = new OpenCodeToolMessagePart("call", " task ", OpenCodeToolStatus.Completed, "Task", "done", null)
        {
            PresentationFacts = new OpenCodeToolPresentationFacts
            {
                Description = "description",
                InputAgentProvenance = OpenCodeTaskInputAgentProvenance.Malformed,
                Background = false,
                TaskInputClassification = OpenCodeTaskInputClassification.Fresh,
            },
        };
        SetPrivateField(session, "_liveMessages", new[]
        {
            new OpenCodeMessage("message", OpenCodeMessageRole.Assistant, DateTimeOffset.UnixEpoch, [tool], new OpenCodeMessageMetadata(null, null), [], OpenCodeMessageActionAvailability.None),
        });
        var reconcile = typeof(OpenCodeRuntimeSession).GetMethod(
            "ReconcileChildTaskAcquisitionQueue",
            BindingFlags.Instance | BindingFlags.NonPublic)!;

        reconcile.Invoke(session, null);
        await Task.Delay(50);

        Assert.Equal(0, Volatile.Read(ref sends));
        Assert.Equal(0, GetCollectionCount(GetPrivateField(session, "_childTaskScheduledStates")));
    }

    [Fact]
    public async Task RevertVisibilityCancelsInFlightAcquisitionAndRedoReacquiresCurrentTask()
    {
        var firstAggregateEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstAggregateCancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var redoAggregateEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var aggregateRequests = 0;
        var handler = new DelegateHandler(async (request, cancellationToken) =>
        {
            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path.EndsWith("/children", StringComparison.Ordinal))
            {
                return JsonResponse(new[] { BuildExactOriginChild("agent", ChildSessionId, "message-task", "call-task") });
            }

            if (path == $"/session/{ChildSessionId}/message")
            {
                if (Interlocked.Increment(ref aggregateRequests) == 1)
                {
                    firstAggregateEntered.TrySetResult();
                    try
                    {
                        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        firstAggregateCancelled.TrySetResult();
                        throw;
                    }
                }
                else
                {
                    redoAggregateEntered.TrySetResult();
                }
            }

            return JsonResponse(Array.Empty<object>());
        });
        await using var session = CreateSession(handler);
        SetProperty(session, nameof(OpenCodeRuntimeSession.SessionId), "parent");
        var taskReference = new OpenCodeSessionReference(
            ChildSessionId,
            "parent",
            "Child",
            null,
            "agent",
            null,
            "message-task",
            "call-task")
        {
            TaskOrigin = new OpenCodeTaskOrigin("parent", "message-task", "call-task", ChildSessionId, "agent", false),
        };
        SetProperty(session, nameof(OpenCodeRuntimeSession.Capabilities), new OpenCodeSessionCapabilities
        {
            ChildSessions = [taskReference],
        });
        var taskTool = new OpenCodeToolMessagePart("call-task", "task", OpenCodeToolStatus.Completed, "Task", "done", null)
        {
            PresentationFacts = new OpenCodeToolPresentationFacts
            {
                Description = "description",
                SubagentType = "agent",
                Background = false,
                TaskInputClassification = OpenCodeTaskInputClassification.Fresh,
            },
        };
        var messages = new OpenCodeMessage[]
        {
            new(
                "message-user",
                OpenCodeMessageRole.User,
                DateTimeOffset.UnixEpoch,
                [new OpenCodeTextMessagePart("start")],
                new OpenCodeMessageMetadata(null, null),
                Array.Empty<OpenCodeDiagnosticItem>(),
                OpenCodeMessageActionAvailability.None),
            new(
                "message-task",
                OpenCodeMessageRole.Assistant,
                DateTimeOffset.UnixEpoch.AddSeconds(1),
                [taskTool],
                new OpenCodeMessageMetadata(null, null),
                Array.Empty<OpenCodeDiagnosticItem>(),
                OpenCodeMessageActionAvailability.None),
        };
        SetPrivateField(session, "_liveMessages", messages);
        var reconcile = typeof(OpenCodeRuntimeSession).GetMethod(
            "ReconcileChildTaskAcquisitionQueue",
            BindingFlags.Instance | BindingFlags.NonPublic)!;

        reconcile.Invoke(session, null);
        await firstAggregateEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        SetPrivateField(session, "_revertMessageId", "message-user");
        reconcile.Invoke(session, null);
        await firstAggregateCancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(0, GetCollectionCount(GetPrivateField(session, "_verifiedCompletedTaskReceipts")));

        SetPrivateField(session, "_revertMessageId", "missing-boundary");
        reconcile.Invoke(session, null);
        await WaitUntilAsync(
            () => GetCollectionCount(GetPrivateField(session, "_childTaskScheduledStates")) == 0,
            TimeSpan.FromSeconds(5));

        SetPrivateField(session, "_revertMessageId", null);
        reconcile.Invoke(session, null);
        await redoAggregateEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task SchedulerDisposalFencesConcurrentChildClientCreationAndDisposesCreatedClient()
    {
        var factoryEntered = new ManualResetEventSlim();
        var releaseFactory = new ManualResetEventSlim();
        var childHandler = new TrackingHandler();
        var primaryHandler = new DelegateHandler((_, _) => Task.FromResult(JsonResponse(Array.Empty<object>())));
        var session = CreateSession(primaryHandler, endpoint =>
        {
            factoryEntered.Set();
            releaseFactory.Wait(TimeSpan.FromSeconds(5));
            return new HttpClient(childHandler, disposeHandler: true)
            {
                BaseAddress = endpoint,
                Timeout = Timeout.InfiniteTimeSpan,
            };
        });
        var enqueue = GetEnqueueMethod();
        enqueue.Invoke(session, new[] { CreateSchedulerRequest(0) });
        Assert.True(factoryEntered.Wait(TimeSpan.FromSeconds(5)));

        var disposal = Task.Run(async () => await session.DisposeAsync());
        await WaitUntilAsync(() => GetPrivateField<int>(session, "_disposeStarted") != 0, TimeSpan.FromSeconds(2));
        releaseFactory.Set();
        await disposal.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(childHandler.IsDisposed);
        Assert.Null(GetPrivateField(session, "_childTaskHttpClient"));
        Assert.Empty(((IEnumerable)GetPrivateField(session, "_childTaskSchedulerWorkers")).Cast<object>());
    }

    private static object[] BuildMessages(int start, int count)
    {
        return Enumerable.Range(start, count).Select(index => BuildMessage(index)).ToArray();
    }

    private static object BuildMessage(int index, string? partId = null, string? callId = null)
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
                    callID = callId ?? $"call-{index:D4}",
                    messageID = messageId,
                    sessionID = ChildSessionId,
                },
            },
        };
    }

    private static object BuildInvocationMessage(
        string messageId,
        string role,
        long created,
        long? completed = null,
        string? parentMessageId = null,
        string? callId = null)
    {
        var info = new Dictionary<string, object?>
        {
            ["id"] = messageId,
            ["role"] = role,
            ["sessionID"] = ChildSessionId,
            ["time"] = new { created, completed },
        };
        if (parentMessageId is not null)
        {
            info["parentID"] = parentMessageId;
        }

        var parts = role == "assistant"
            ? new object[]
            {
                new
                {
                    id = $"part-{messageId}",
                    type = "tool",
                    tool = "glob",
                    callID = callId,
                    messageID = messageId,
                    sessionID = ChildSessionId,
                },
            }
            : new object[]
            {
                new
                {
                    id = $"part-{messageId}",
                    type = "text",
                    messageID = messageId,
                    sessionID = ChildSessionId,
                },
            };
        return new { info, parts };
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
                    callID = $"call-{index:D5}",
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

    private static OpenCodeRuntimeSession CreateSession(
        HttpMessageHandler handler,
        Func<Uri, HttpClient>? childHttpClientFactory = null,
        TimeProvider? timeProvider = null)
    {
        var primary = new HttpClient(handler, disposeHandler: false)
        {
            BaseAddress = Endpoint,
            Timeout = Timeout.InfiniteTimeSpan,
        };
        var session = new OpenCodeRuntimeSession(
            new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = Path.GetTempPath(),
                AcquisitionKind = OpenCodeRuntimeAcquisitionKind.ExternalEndpoint,
                ServerEndpoint = Endpoint,
                CreateSessionOnStart = false,
            },
            primary,
            httpClientFactory: childHttpClientFactory ?? (endpoint => new HttpClient(handler, disposeHandler: false)
            {
                BaseAddress = endpoint,
                Timeout = Timeout.InfiniteTimeSpan,
            }),
            timeProvider: timeProvider);
        SetProperty(session, nameof(OpenCodeRuntimeSession.SessionId), "parent");
        SetPrivateField(session, "_eventLoopSessionId", "parent");
        SetPrivateField(session, "_eventLoopGeneration", 1L);
        SetPrivateField(session, "_eventConnectionGeneration", 1L);
        SetPrivateField(session, "_eventConnectionEpoch", 1L);
        SetPrivateField(session, "_eventConnectionRetired", false);
        return session;
    }

    private static object GetCurrentEventConnectionOwnership(OpenCodeRuntimeSession session)
    {
        var method = typeof(OpenCodeRuntimeSession).GetMethod(
            "CaptureCurrentEventConnectionOwnership",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        return method.Invoke(session, null)!;
    }

    private static object CreateEventConnectionOwnership(long eventLoopGeneration, long connectionEpoch)
    {
        var ownershipType = typeof(OpenCodeRuntimeSession).GetNestedType(
            "RuntimeEventConnectionOwnership",
            BindingFlags.NonPublic)!;
        return Activator.CreateInstance(ownershipType, [eventLoopGeneration, connectionEpoch])!;
    }

    private static async Task<object> FetchAggregateAsync(
        OpenCodeRuntimeSession session,
        string? exactTurnMessageId = null)
    {
        var method = typeof(OpenCodeRuntimeSession).GetMethod(
            "FetchCompleteChildAggregateAsync",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        var task = (Task)method.Invoke(session, new object?[]
        {
            ChildSessionId,
            exactTurnMessageId,
            GetCurrentEventConnectionOwnership(session),
            CancellationToken.None,
        })!;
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

    private static object CreateSchedulerRequest(
        int index,
        int? keyIndex = null,
        long? enqueuedTimestamp = null,
        string agent = "agent",
        OpenCodeTaskOriginAgentProvenance agentProvenance = OpenCodeTaskOriginAgentProvenance.Valid,
        OpenCodeTaskInputAgentProvenance inputAgentProvenance = OpenCodeTaskInputAgentProvenance.Valid,
        DateTimeOffset? sourceCreatedAt = null)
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
                agent,
                agentProvenance,
                inputAgentProvenance,
                false,
                OpenCodeTaskInputClassification.Fresh,
                OpenCodeToolStatus.Completed,
                OpenCodeTaskInputClassification.Fresh,
                false,
                false,
                sourceCreatedAt ?? DateTimeOffset.UnixEpoch,
                null,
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
                agent,
                "description",
                Path.GetTempPath(),
                0L,
                "parent",
                CreateEventConnectionOwnership(1L, 1L),
                revision,
                enqueuedTimestamp ?? Stopwatch.GetTimestamp(),
                OpenCodeTaskInputClassification.Fresh,
                null,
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

    private static MethodInfo GetEnqueueMethod()
    {
        return typeof(OpenCodeRuntimeSession).GetMethod(
            "EnqueueChildTaskAcquisition",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
    }

    private static object GetPrivateField(object instance, string name)
    {
        return instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(instance)!;
    }

    private static T GetPrivateField<T>(object instance, string name)
    {
        return (T)GetPrivateField(instance, name);
    }

    private static void SetPrivateField(object instance, string name, object? value)
    {
        instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(instance, value);
    }

    private static void SetProperty(object instance, string name, object? value)
    {
        instance.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(instance, value);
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

    private sealed class LateCallbackTimeProvider : TimeProvider
    {
        private readonly TaskCompletionSource _callbackQueued = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _disposalStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _callbackRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _callbackCompleted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _disposalCompleted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _timerCount;

        public Task CallbackQueued => _callbackQueued.Task;

        public Task DisposalStarted => _disposalStarted.Task;

        public Task CallbackCompleted => _callbackCompleted.Task;

        public Task DisposalCompleted => _disposalCompleted.Task;

        public Exception? CallbackException { get; private set; }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            if (Interlocked.Increment(ref _timerCount) != 1)
            {
                return new PassiveTimer();
            }

            return new LateCallbackTimer(this, callback, state);
        }

        public void ReleaseCallback() => _callbackRelease.TrySetResult();

        private sealed class LateCallbackTimer : ITimer
        {
            private readonly LateCallbackTimeProvider _owner;
            private readonly object? _state;
            private readonly Task _callbackTask;

            public LateCallbackTimer(LateCallbackTimeProvider owner, TimerCallback callback, object? state)
            {
                _owner = owner;
                _state = state;
                _callbackTask = Task.Run(async () =>
                {
                    owner._callbackQueued.TrySetResult();
                    await owner._callbackRelease.Task;
                    try
                    {
                        callback(state);
                    }
                    catch (Exception ex)
                    {
                        owner.CallbackException = ex;
                    }
                    finally
                    {
                        owner._callbackCompleted.TrySetResult();
                    }
                });
            }

            public bool Change(TimeSpan dueTime, TimeSpan period) => true;

            public void Dispose()
            {
                _ = SignalAfterCancellationSourceIsDisposedAsync();
            }

            private async Task SignalAfterCancellationSourceIsDisposedAsync()
            {
                while (true)
                {
                    try
                    {
                        _ = ((CancellationTokenSource)_state!).Token;
                    }
                    catch (ObjectDisposedException)
                    {
                        _owner._disposalStarted.TrySetResult();
                        return;
                    }

                    await Task.Delay(1);
                }
            }

            public ValueTask DisposeAsync()
            {
                _owner._disposalStarted.TrySetResult();
                return new ValueTask(DrainCallbackAsync());
            }

            private async Task DrainCallbackAsync()
            {
                await _callbackTask;
                _owner._disposalCompleted.TrySetResult();
            }
        }

        private sealed class PassiveTimer : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;

            public void Dispose()
            {
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    private sealed class AdjustableTimeProvider : TimeProvider
    {
        private readonly object _gate = new();
        private readonly List<AdjustableTimer> _timers = [];
        private DateTimeOffset _utcNow = DateTimeOffset.UnixEpoch;
        private long _timestamp;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override DateTimeOffset GetUtcNow()
        {
            lock (_gate)
            {
                return _utcNow;
            }
        }

        public override long GetTimestamp()
        {
            lock (_gate)
            {
                return _timestamp;
            }
        }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new AdjustableTimer(this, callback, state, dueTime, period);
            lock (_gate)
            {
                _timers.Add(timer);
            }

            return timer;
        }

        public void ShiftWallClock(TimeSpan delta)
        {
            lock (_gate)
            {
                _utcNow += delta;
            }
        }

        public void AdvanceMonotonic(TimeSpan delta)
        {
            AdjustableTimer[] due;
            lock (_gate)
            {
                _timestamp += delta.Ticks;
                due = _timers.Where(timer => timer.IsDue(_timestamp)).ToArray();
            }

            foreach (var timer in due)
            {
                timer.Fire();
            }
        }

        private void Remove(AdjustableTimer timer)
        {
            lock (_gate)
            {
                _timers.Remove(timer);
            }
        }

        private sealed class AdjustableTimer : ITimer
        {
            private readonly AdjustableTimeProvider _owner;
            private readonly TimerCallback _callback;
            private readonly object? _state;
            private long _dueTimestamp;
            private TimeSpan _period;
            private bool _disposed;

            public AdjustableTimer(AdjustableTimeProvider owner, TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
            {
                _owner = owner;
                _callback = callback;
                _state = state;
                Change(dueTime, period);
            }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                if (_disposed)
                {
                    return false;
                }

                _period = period;
                _dueTimestamp = dueTime == Timeout.InfiniteTimeSpan
                    ? long.MaxValue
                    : checked(_owner.GetTimestamp() + dueTime.Ticks);
                return true;
            }

            public bool IsDue(long timestamp) => !_disposed && timestamp >= _dueTimestamp;

            public void Fire()
            {
                if (_disposed)
                {
                    return;
                }

                if (_period == Timeout.InfiniteTimeSpan)
                {
                    _dueTimestamp = long.MaxValue;
                }
                else
                {
                    _dueTimestamp = checked(_dueTimestamp + _period.Ticks);
                }

                _callback(_state);
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _owner.Remove(this);
            }

            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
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

    private sealed class TrackingHandler : HttpMessageHandler
    {
        public bool IsDisposed { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(JsonResponse(Array.Empty<object>()));
        }

        protected override void Dispose(bool disposing)
        {
            IsDisposed = true;
            base.Dispose(disposing);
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
