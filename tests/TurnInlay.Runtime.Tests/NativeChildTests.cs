using System.Text.Json.Nodes;

namespace TurnInlay.Runtime.Tests;

public sealed partial class NativeChildTests
{
    [Fact]
    public async Task ChildActivityReadsOnlyAffectedInvocationWithoutBackgroundDiscovery()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var child = new ChildFixture();
        var second = (JsonObject)child.Message.DeepClone(); second["id"] = "msg_second";
        var origin = second["content"]![0]!["state"]!["metadata"]!["experimental"]!["subagent"]!;
        origin["parentMessageID"] = "msg_second"; origin["childSessionID"] = "ses_second"; origin["promptID"] = "msg_second_prompt";
        var receipt = (JsonObject)child.Receipt.DeepClone(); receipt["origin"] = origin.DeepClone();
        var info = (JsonObject)child.Info.DeepClone(); info["id"] = "ses_second";
        child.Wire.Transcript = NativeWire.Transcript(2, NativeWire.Entry(1, child.Message), NativeWire.Entry(2, second));
        var original = child.Wire.Override!;
        child.Wire.Override = (path, body) => path switch
        {
            "/api/experimental/session/ses_fixture/subagent/msg_second/call_parent" => Task.FromResult<JsonNode?>(new JsonObject { ["data"] = receipt.DeepClone() }),
            "/api/session/ses_second" => Task.FromResult<JsonNode?>(new JsonObject { ["data"] = info.DeepClone() }),
            "/api/session/ses_second/permission" or "/api/session/ses_second/form" => Task.FromResult<JsonNode?>(new JsonObject { ["data"] = new JsonArray() }),
            _ => original(path, body),
        };
        await using var session = child.Wire.Session(); await session.InitializeAsync(deadline.Token);
        Assert.Equal(2, session.ChildTaskLifecycles.Count);
        var before = child.Wire.Requests.Count;
        child.Receipt["through"] = 4; child.Receipt["retry"] = 2;
        await NativeArtifactTests.UntilAsync(session, () => session.ChildTaskActivitySummaries.Values.Any(summary => summary.RetryAttempt == 2), () =>
        {
            child.Wire.Events.Send(NativeWire.Event("session.retry.changed", new JsonObject
            { ["sessionID"] = "ses_child", ["assistantMessageID"] = "msg_child", ["attempt"] = 2, ["started"] = 1000 }, 4));
            return Task.CompletedTask;
        }, deadline.Token);
        var reads = child.Wire.Requests.Skip(before).ToArray();
        Assert.DoesNotContain(reads, request => request.Path.EndsWith("/background") || request.Path.Contains("ses_second") || request.Path.Contains("msg_second"));
        Assert.Contains(reads, request => request.Path.Contains("/subagent/msg_parent/"));
        Assert.Equal(2, session.ChildTaskLifecycles.Count);
    }

    [Fact]
    public async Task BackgroundJobInvalidationDoesNotRereadUnchangedSettledChildInvocation()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var child = new ChildFixture();
        child.Receipt["status"] = "completed"; child.Receipt["routing"] = false;
        child.Receipt["tools"]![0]!["status"] = "completed";
        child.Wire.Background["subagents"]!.AsArray().Add(child.Receipt.DeepClone());
        await using var session = child.Wire.Session(); await session.InitializeAsync(deadline.Token);
        var before = child.Wire.Requests.Count;
        child.Wire.Background["jobs"]!.AsArray().Add(NativeWire.Json("""{"id":"job_shell","notificationID":"msg_shell_notice","completionID":"msg_shell_completion","kind":"shell","status":"running","started":1000}"""));
        await NativeArtifactTests.UntilAsync(session, () => session.BackgroundActivities.Any(activity => activity.Kind == TurnInlayBackgroundActivityKind.Shell), () =>
        {
            child.Wire.Events.Send(NativeWire.Event("session.background.changed", NativeWire.Data()));
            return Task.CompletedTask;
        }, deadline.Token);
        var reads = child.Wire.Requests.Skip(before).ToArray();
        Assert.Single(reads);
        Assert.EndsWith("/background", reads[0].Path);
        Assert.Null(session.RoutedPendingApproval);
    }

    [Theory]
    [InlineData(1000L, 2000L, 1000L)]
    [InlineData(1000L, 1000L, 0L)]
    [InlineData(1000L, 900L, null)]
    [InlineData(null, 2000L, null)]
    [InlineData(1000L, null, null)]
    public async Task CompletedChildKeepsToolCountWhenElapsedTimeIsUnknown(long? started, long? completed, long? elapsed)
    {
        using var child = new ChildFixture();
        child.Tool["state"]!["status"] = "completed";
        child.Receipt["status"] = "completed";
        child.Receipt["routing"] = false;
        child.Receipt["tools"]![0]!["status"] = "completed";
        if (started is { } start) child.Receipt["started"] = start;
        else child.Receipt.Remove("started");
        if (completed is { } end) child.Receipt["completed"] = end;
        else child.Receipt.Remove("completed");
        child.SetTranscript();
        await using var session = child.Wire.Session();
        await session.InitializeAsync();
        var summary = Assert.Single(session.ChildTaskActivitySummaries).Value;
        Assert.Equal(TurnInlayTaskActivitySummaryKind.FinalSummary, summary.Kind);
        Assert.Equal(1, summary.ToolCallCount);
        Assert.Equal(elapsed is { } duration ? TimeSpan.FromMilliseconds(duration) : (TimeSpan?)null, summary.Duration);
        Assert.True(Assert.Single(session.ChildTaskLifecycles).IsFinished);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompactedChildIsNotAnErrorOrAFinalTaskSummary(bool background)
    {
        using var child = new ChildFixture();
        child.Origin["background"] = background;
        child.Tool["state"]!["status"] = "completed";
        child.Tool["state"]!["metadata"]!["experimental"]!["subagent"] = child.Origin.DeepClone();
        child.Receipt["origin"] = child.Origin.DeepClone();
        child.Receipt["status"] = "compacted";
        child.Receipt["routing"] = false;
        child.Receipt["completed"] = 2000;
        child.SetTranscript();
        await using var session = child.Wire.Session();
        await session.InitializeAsync();
        var lifecycle = Assert.Single(session.ChildTaskLifecycles);
        Assert.Equal(TurnInlayToolStatus.Completed, lifecycle.Status);
        Assert.True(lifecycle.IsFinished);
        Assert.True(lifecycle.IsCompacted);
        Assert.False(lifecycle.IsActive);
        Assert.Empty(session.ChildTaskActivitySummaries);
        Assert.Null(session.RoutedPendingApproval);
        Assert.Null(session.RoutedPendingQuestion);
    }

    [Fact]
    public async Task UncertainRoutedReplyNeverPersistsResolvedHistory()
    {
        using var child = new ChildFixture();
        var handle = child.Wire.Override!;
        child.Wire.Override = (path, body) => path.EndsWith("/interaction", StringComparison.Ordinal)
            ? throw new IOException("Uncertain fixture response") : handle(path, body);
        await using var session = child.Wire.Session();
        await session.InitializeAsync();
        var request = Assert.IsType<TurnInlayApprovalRequest>(session.RoutedPendingApproval);
        await Assert.ThrowsAsync<IOException>(() => session.RespondToRoutedApprovalAsync(request, new(request.RequestId, TurnInlayApprovalReply.Always)));
        Assert.Empty(session.ApprovalHistory);
        Assert.DoesNotContain(child.Wire.Requests, request => request.Method == "PATCH");
        Assert.Single(child.Wire.Requests.Where(request => request.Path.EndsWith("/interaction", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("selection")]
    [InlineData("reset")]
    [InlineData("dispose")]
    public async Task HeldHistoricalChildReceiptCannotResurrectRetiredSelection(string retirement)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var child = new ChildFixture();
        var region = NativeWire.Json("""{"id":"msg_compact","seq":10,"created":10,"startID":"msg_parent","startCreated":1,"count":2,"summaryPreview":"summary"}""");
        child.Wire.Transcript = NativeWire.Transcript(10, NativeWire.Entry(10, NativeHistoryTests.Summary("msg_compact")));
        child.Wire.Transcript["regions"]!.AsArray().Add(region.DeepClone());
        child.Wire.SelectedBody = new JsonObject { ["through"] = 10, ["region"] = region,
            ["entries"] = new JsonArray(NativeWire.Entry(1, child.Message), NativeWire.Entry(10, NativeHistoryTests.Summary("msg_compact"))) };
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handle = child.Wire.Override!;
        child.Wire.Override = async (path, body) =>
        {
            if (path.Contains("/subagent/", StringComparison.Ordinal))
            {
                entered.TrySetResult();
                await release.Task.WaitAsync(deadline.Token);
            }
            return await handle(path, body);
        };
        await using var session = child.Wire.Session();
        await session.InitializeAsync(deadline.Token);
        session.AttachTranscriptPresentation(new object());
        var selection = session.SelectCompactionRegionAsync(Assert.Single(session.TranscriptBaseline.Regions), deadline.Token);
        await entered.Task.WaitAsync(deadline.Token);
        var retire = retirement switch
        {
            "reset" => session.StartNewConversationAsync(deadline.Token),
            "dispose" => session.DisposeAsync().AsTask(),
            _ => session.SelectCompactionRegionAsync(null, deadline.Token),
        };
        release.TrySetResult();
        await Task.WhenAll(selection, retire).WaitAsync(deadline.Token);
        Assert.Empty(session.SelectedCompactionRegion.Messages);
        Assert.Empty(session.ChildTaskLifecycles);
        Assert.Empty(session.ChildTaskActivitySummaries);
        Assert.Null(session.RoutedPendingApproval);
    }

    [Fact]
    public async Task ReplacementOriginRetiresPreviouslyDisplayedChildRequest()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var child = new ChildFixture();
        await using var session = child.Wire.Session();
        await session.InitializeAsync(deadline.Token);
        var displayed = Assert.IsType<TurnInlayApprovalRequest>(session.RoutedPendingApproval);
        var changed = child.Origin.DeepClone(); changed["promptID"] = "msg_successor";
        await NativeArtifactTests.UntilAsync(session, () => session.RoutedPendingApproval is null, () =>
        {
            var data = NativeWire.Data("msg_parent"); data["id"] = "call_parent";
            data["experimental"] = new JsonObject { ["subagent"] = changed };
            child.Wire.Events.Send(NativeWire.Event("session.tool.subagent.bound", data, 2));
            return Task.CompletedTask;
        }, deadline.Token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.RespondToRoutedApprovalAsync(displayed, new(displayed.RequestId, TurnInlayApprovalReply.Once), deadline.Token));
        Assert.DoesNotContain(child.Wire.Requests, request => request.Method is "POST" or "PATCH");
    }

    [Theory]
    [InlineData("parentSessionID")]
    [InlineData("parentMessageID")]
    [InlineData("toolCallID")]
    [InlineData("childSessionID")]
    [InlineData("promptID")]
    [InlineData("agent")]
    [InlineData("description")]
    [InlineData("resumed")]
    [InlineData("current")]
    [InlineData("routing")]
    [InlineData("status")]
    public async Task UnverifiedOrNonCurrentReceiptNeverRoutes(string mismatch)
    {
        using var child = new ChildFixture();
        if (mismatch == "resumed") child.Receipt["origin"]![mismatch] = true;
        else if (mismatch is "current" or "routing") child.Receipt[mismatch] = false;
        else if (mismatch == "status") child.Receipt[mismatch] = "superseded";
        else child.Receipt["origin"]![mismatch] = "other";
        await using var session = child.Wire.Session();
        await session.InitializeAsync();
        Assert.Null(session.RoutedPendingApproval);
        Assert.DoesNotContain(child.Wire.Requests, request => request.Path == "/api/session/ses_child/permission");
    }

    [Theory]
    [InlineData("pending", false)]
    [InlineData("completed", false)]
    [InlineData("completed", true)]
    public async Task ExactInvocationRoutesIndependentlyOfLaunchState(string state, bool background)
    {
        using var child = new ChildFixture();
        child.Tool["state"]!["status"] = state;
        child.Receipt["origin"]!["background"] = background;
        child.SetTranscript();
        await using var session = child.Wire.Session();
        await session.InitializeAsync();
        Assert.NotNull(session.RoutedPendingApproval);
        Assert.Equal(background, Assert.Single(session.ChildTaskLifecycles).OriginBackground);
    }

    [Fact]
    public async Task ParentOwnerMustBeUnambiguous()
    {
        using var child = new ChildFixture();
        child.Message["content"]!.AsArray().Add(child.Tool.DeepClone());
        child.SetTranscript();
        await using var session = child.Wire.Session();
        await session.InitializeAsync();
        Assert.Null(session.RoutedPendingApproval);
    }

    [Theory]
    [InlineData("id")]
    [InlineData("parentID")]
    public async Task ChildInformationMustMatchExactParentAndSession(string field)
    {
        using var child = new ChildFixture();
        child.Info[field] = "ses_other";
        await using var session = child.Wire.Session();
        await Assert.ThrowsAsync<InvalidDataException>(() => session.InitializeAsync());
        Assert.Null(session.RoutedPendingApproval);
    }

    [Fact]
    public async Task VerifiedChildRetainsItsOwnLocationAfterParentMoves()
    {
        using var child = new ChildFixture();
        child.Info["location"]!["directory"] = "/child-worktree";
        await using var session = child.Wire.Session();
        await session.InitializeAsync();
        Assert.Equal("ses_child", session.RoutedPendingApproval?.SessionId);
        Assert.Single(session.ChildTaskLifecycles);
    }

    [Fact]
    public async Task LocationlessChildActivityFollowsNativeBindingWithoutTestSubscriptionInjection()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var child = new ChildFixture();
        child.Available = false;
        await using var attached = child.Wire.Session();
        await attached.InitializeAsync(deadline.Token);
        child.Available = true;
        await NativeArtifactTests.UntilAsync(attached, () => attached.RoutedPendingApproval is not null, () =>
        {
            child.Wire.Events.Send(NativeWire.Event("permission.asked", child.Permission, directory: null));
            return Task.CompletedTask;
        }, deadline.Token);
        Assert.Single(attached.ChildTaskLifecycles);
        Assert.Equal(1, Assert.Single(attached.ChildTaskActivitySummaries).Value.ToolCallCount);
        child.Receipt["through"] = 4;
        child.Receipt["retry"] = 2;
        await NativeArtifactTests.UntilAsync(attached, () => attached.ChildTaskActivitySummaries.Values.Any(summary => summary.RetryAttempt == 2), () =>
        {
            child.Wire.Events.Send(NativeWire.Event("session.retry.changed", new()
            {
                ["sessionID"] = "ses_child", ["assistantMessageID"] = "msg_child", ["attempt"] = 2, ["started"] = 1000,
            }, 4, directory: null));
            return Task.CompletedTask;
        }, deadline.Token);
        Assert.DoesNotContain(attached.Messages, message => message.Id == "msg_child");
    }

    [Theory]
    [InlineData("prompt")]
    [InlineData("facts")]
    [InlineData("tool")]
    [InlineData("current")]
    public async Task RoutedClickRechecksInvocationAndDisplayedFactsBeforeMutation(string changed)
    {
        using var child = new ChildFixture();
        await using var session = child.Wire.Session();
        await session.InitializeAsync();
        var displayed = Assert.IsType<TurnInlayApprovalRequest>(session.RoutedPendingApproval);
        if (changed == "prompt") child.Receipt["origin"]!["promptID"] = "msg_replaced";
        if (changed == "facts") child.Permission["resources"] = new JsonArray("different command");
        if (changed == "tool") child.Receipt["tools"]![0]!["id"] = "call_other";
        if (changed == "current") child.Receipt["current"] = false;
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.RespondToRoutedApprovalAsync(displayed, new(displayed.RequestId, TurnInlayApprovalReply.Always)));
        Assert.DoesNotContain(child.Wire.Requests, request => request.Method is "PATCH" or "POST");
    }

    private sealed class ChildFixture : IDisposable
    {
        public NativeSessionFixture Wire { get; } = new();
        public JsonObject Origin { get; } = NativeWire.Json("""{"parentSessionID":"ses_fixture","parentMessageID":"msg_parent","toolCallID":"call_parent","childSessionID":"ses_child","promptID":"msg_prompt","agent":"fixture","description":"Child fixture","resumed":false,"background":false}""");
        public JsonObject Message { get; } = NativeWire.Assistant("msg_parent", "");
        public JsonObject Tool { get; }
        public JsonObject Receipt { get; }
        public JsonObject Info { get; } = NativeWire.Info();
        public JsonObject Permission { get; } = NativeWire.Json("""{"id":"per_child","sessionID":"ses_child","action":"shell","resources":["printf fixture"],"save":["printf fixture"],"source":{"type":"tool","messageID":"msg_child","id":"call_child"}}""");
        public bool Available { get; set; } = true;
        public ChildFixture()
        {
            Tool = NativeWire.Json("""{"type":"tool","id":"call_parent","name":"subagent","time":{"created":1000,"ran":1000},"state":{"status":"running","input":{"agent":"fixture","prompt":"fixture"},"metadata":{}}}""");
            Tool["state"]!["metadata"]!["experimental"] = new JsonObject { ["subagent"] = Origin.DeepClone() };
            Message["content"] = new JsonArray(Tool);
            Receipt = NativeWire.Json("""{"through":3,"current":true,"routing":true,"status":"running","started":1000,"messageCount":2,"partCount":1,"toolCount":1,"tools":[{"messageID":"msg_child","id":"call_child","name":"shell","status":"running","title":"Child work"}]}""");
            Receipt["origin"] = Origin.DeepClone();
            Info["id"] = "ses_child"; Info["parentID"] = NativeWire.Session;
            SetTranscript();
            Wire.Override = (path, _) => Task.FromResult<JsonNode?>(path switch
            {
                "/api/experimental/session/ses_fixture/subagent/msg_parent/call_parent" => new JsonObject { ["data"] = Available ? Receipt.DeepClone() : null },
                "/api/session/ses_child" => new JsonObject { ["data"] = Info.DeepClone() },
                "/api/session/ses_child/permission" => new JsonObject { ["data"] = new JsonArray(Permission.DeepClone()) },
                "/api/session/ses_child/form" => new JsonObject { ["data"] = new JsonArray() },
                _ => null,
            });
        }
        public void SetTranscript() => Wire.Transcript = NativeWire.Transcript(1, NativeWire.Entry(1, Message));
        public void Dispose() => Wire.Dispose();
    }
}
