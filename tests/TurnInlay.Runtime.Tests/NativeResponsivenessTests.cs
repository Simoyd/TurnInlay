using System.Text.Json.Nodes;

namespace TurnInlay.Runtime.Tests;

public sealed class NativeResponsivenessTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("default")]
    public async Task CapturedCurrentTargetDoesNotWriteModelBeforeEveryPrompt(string? nativeVariant)
    {
        using var fixture = new NativeSessionFixture();
        fixture.Transcript["session"]!["model"] = NativeWire.Model();
        if (nativeVariant is not null) fixture.Transcript["session"]!["model"]!["variant"] = nativeVariant;
        fixture.Override = (path, body) => Task.FromResult<JsonNode?>(path.EndsWith("/prompt") ? new JsonObject
        {
            ["data"] = new JsonObject { ["id"] = body!["id"]!.DeepClone(), ["sessionID"] = NativeWire.Session,
                ["type"] = "user", ["delivery"] = "steer", ["payload"] = new JsonObject { ["text"] = "fixture" },
                ["time"] = new JsonObject { ["created"] = 1 } },
        } : null);
        await using var session = fixture.Session(); await session.InitializeAsync();
        var capabilities = session.Capabilities;
        Assert.Null(capabilities.CurrentVariant);
        await session.SubmitAsync(new TurnInlayPromptSubmission("fixture", []) { Model = capabilities.CurrentModel });
        Assert.DoesNotContain(fixture.Requests, request => request.Method == "POST" && request.Path.EndsWith("/model"));
        Assert.Same(capabilities, session.Capabilities);
    }

    [Fact]
    public async Task TextDeltaKeepsUnchangedSnapshotsAndNotifiesOnlyTranscript()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        fixture.Transcript = NativeWire.Transcript(1, NativeWire.Entry(1, NativeWire.Assistant("msg_live", "")));
        fixture.Transcript["current"]![0]!["message"]!["content"] = new JsonArray();
        await using var session = fixture.Session(); await session.InitializeAsync(deadline.Token);
        var data = NativeWire.Data("msg_live"); data["ordinal"] = 0;
        await SendAsync(session, fixture, NativeWire.Event("session.text.started", data, 2), deadline.Token);
        var capabilities = session.Capabilities; var approvalHistory = session.ApprovalHistory;
        var tools = session.ToolActivities; var children = session.ChildTaskLifecycles;
        var pending = session.PendingInputs;
        var change = new TaskCompletionSource<TurnInlaySessionChangeKind>(TaskCreationOptions.RunContinuationsAsynchronously);
        session.Changed += (_, args) => change.TrySetResult(args.Kind);
        data["delta"] = "next";
        fixture.Events.Send(NativeWire.Event("session.text.delta", data));
        Assert.Equal(TurnInlaySessionChangeKind.Transcript, await change.Task.WaitAsync(deadline.Token));
        Assert.Equal("next", Assert.Single(NativeArtifactTests.Texts(session.Messages)));
        Assert.Same(capabilities, session.Capabilities); Assert.Same(approvalHistory, session.ApprovalHistory);
        Assert.Same(tools, session.ToolActivities); Assert.Same(children, session.ChildTaskLifecycles);
        Assert.Same(pending, session.PendingInputs);
    }

    [Fact]
    public async Task StagedStatusGetterDoesNotWaitForReducerGate()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        await using var session = fixture.Session(); await session.InitializeAsync(deadline.Token);
        var gate = typeof(TurnInlayRuntimeSession).GetField("_sync", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(session)!;
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reducer = Task.Run(() => { lock (gate) { entered.TrySetResult(); release.Task.Wait(deadline.Token); } });
        await entered.Task.WaitAsync(deadline.Token);
        try { Assert.Equal(TurnInlayStagedContextStatus.Empty, await Task.Run(() => session.StagedContextStatus).WaitAsync(TimeSpan.FromSeconds(2))); }
        finally { release.TrySetResult(); await reducer; }
        var status = NativeWire.Data();
        status["status"] = NativeWire.Json("""{"through":1,"count":1,"byteCount":4,"estimatedTokenCount":1}""");
        await SendAsync(session, fixture, NativeWire.Event("session.context.status", status, 1), deadline.Token);
        Assert.Equal(new TurnInlayStagedContextStatus(1, 4, 1), session.StagedContextStatus);
    }

    [Fact]
    public async Task StopDoesNotWaitForIndependentFileSearch()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Override = async (path, _) =>
        {
            if (path != "/api/fs/find") return null;
            entered.TrySetResult(); await release.Task.WaitAsync(deadline.Token); return null;
        };
        await using var session = fixture.Session(); await session.InitializeAsync(deadline.Token);
        var search = session.SearchFilesAsync("fixture", cancellationToken: deadline.Token);
        await entered.Task.WaitAsync(deadline.Token);
        try { await session.CancelAsync(deadline.Token).WaitAsync(TimeSpan.FromSeconds(2)); }
        finally { release.TrySetResult(); await search; }
    }

    [Fact]
    public async Task RetirementSnapshotGetterDoesNotWaitForReducerGate()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        await using var session = fixture.Session(); await session.InitializeAsync(deadline.Token);
        var snapshot = session.PhysicallyRetiredTranscriptOwnerIds;
        var gate = typeof(TurnInlayRuntimeSession).GetField("_sync", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(session)!;
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reducer = Task.Run(() => { lock (gate) { entered.TrySetResult(); release.Task.Wait(deadline.Token); } });
        await entered.Task.WaitAsync(deadline.Token);
        try
        {
            var current = await Task.Run(() => session.PhysicallyRetiredTranscriptOwnerIds).WaitAsync(TimeSpan.FromSeconds(2));
            Assert.Same(snapshot, current);
            Assert.Empty(current);
        }
        finally { release.TrySetResult(); await reducer; }
    }

    [Theory]
    [InlineData(false, "deep")]
    [InlineData(true, "deep")]
    [InlineData(true, null)]
    public async Task ChangedAgentStillPrecedesExplicitModelAndNullClearsVariant(bool changeAgent, string? currentVariant)
    {
        using var fixture = new NativeSessionFixture();
        var selected = NativeWire.Model();
        if (currentVariant is not null) selected["variant"] = currentVariant;
        fixture.Transcript["session"]!["model"] = selected;
        fixture.Transcript["session"]!["agent"] = "old";
        await using var session = fixture.Session(); await session.InitializeAsync();
        fixture.Override = (path, body) => Task.FromResult<JsonNode?>(path.EndsWith("/prompt") ? new JsonObject
        {
            ["data"] = new JsonObject { ["id"] = body!["id"]!.DeepClone(), ["sessionID"] = NativeWire.Session,
                ["type"] = "user", ["delivery"] = "steer", ["payload"] = new JsonObject { ["text"] = "fixture" },
                ["time"] = new JsonObject { ["created"] = 1 } },
        } : null);
        await session.SubmitAsync(new TurnInlayPromptSubmission("fixture", [])
        { Model = new("fixture", "model"), Agent = changeAgent ? "build" : null });
        Assert.Equal(changeAgent ? new[] { "/api/session/ses_fixture/agent", "/api/session/ses_fixture/model" }
            : new[] { "/api/session/ses_fixture/model" }, fixture.Requests.Where(request => request.Method == "POST"
                && !request.Path.EndsWith("/prompt")).Select(request => request.Path));
        Assert.Null(Assert.Single(fixture.Requests, request => request.Method == "POST" && request.Path.EndsWith("/model")).Body!["model"]!["variant"]);
        Assert.Null(session.Capabilities.CurrentVariant);
    }

    [Fact]
    public async Task OrdinaryToolEventsDoNotReadUnrelatedBackgroundOrBlockFollowingText()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        var message = NativeWire.Assistant("msg_live", "");
        message["content"] = new JsonArray();
        message["content"]!.AsArray().Add(NativeWire.Json("""{"type":"tool","id":"call_read","name":"read","time":{"created":1},"state":{"status":"running","input":{}}}"""));
        fixture.Transcript = NativeWire.Transcript(1, NativeWire.Entry(1, message));
        await using var session = fixture.Session(); await session.InitializeAsync(deadline.Token);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var backgroundReads = fixture.Requests.Count(request => request.Path.EndsWith("/background"));
        fixture.Override = async (path, _) =>
        {
            if (path.EndsWith("/background")) await release.Task.WaitAsync(deadline.Token);
            return null;
        };
        try
        {
            foreach (var type in new[] { "session.tool.progress", "session.tool.success", "session.tool.failed" })
            {
                var data = NativeWire.Data("msg_live"); data["id"] = "call_read";
                data["metadata"] = new JsonObject { ["title"] = "reading" };
                if (type == "session.tool.success") data["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = "read" });
                if (type == "session.tool.failed") data["error"] = new JsonObject { ["type"] = "unknown", ["message"] = "failed" };
                await SendAsync(session, fixture, NativeWire.Event(type, data, type.EndsWith("progress") ? null : type.EndsWith("success") ? 2 : 3), deadline.Token);
            }
            var delta = NativeWire.Data("msg_live"); delta["ordinal"] = 0;
            await SendAsync(session, fixture, NativeWire.Event("session.text.started", delta, 4), deadline.Token);
            delta["delta"] = "after tools";
            await SendAsync(session, fixture, NativeWire.Event("session.text.delta", delta), deadline.Token);
            Assert.Equal("after tools", Assert.Single(NativeArtifactTests.Texts(session.Messages)));
            Assert.Equal(backgroundReads, fixture.Requests.Count(request => request.Path.EndsWith("/background")));
        }
        finally { release.TrySetResult(); }
    }

    [Fact]
    public async Task UnrelatedCurrentEventsKeepSelectedBodyWhilePendingAndRetryChangesStillApply()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        var region = NativeHistoryTests.Region();
        fixture.Transcript = NativeWire.Transcript(30, NativeWire.Entry(10, NativeHistoryTests.Summary("msg_compact")),
            NativeWire.Entry(20, NativeWire.Assistant("msg_live", "")));
        fixture.Transcript["regions"]!.AsArray().Add(region.DeepClone());
        fixture.SelectedBody = NativeHistoryTests.Body(region, NativeWire.Entry(1, NativeWire.Assistant("msg_old", "old")),
            NativeWire.Entry(10, NativeHistoryTests.Summary("msg_compact")));
        await using var session = fixture.Session(); await session.InitializeAsync(deadline.Token);
        session.AttachTranscriptPresentation(this);
        await session.SelectCompactionRegionAsync(Assert.Single(session.TranscriptBaseline.Regions), deadline.Token);
        var body = session.SelectedCompactionRegion;
        var delta = NativeWire.Data("msg_live"); delta["ordinal"] = 0; delta["delta"] = "current";
        await SendAsync(session, fixture, NativeWire.Event("session.text.delta", delta), deadline.Token);
        Assert.Same(body, session.SelectedCompactionRegion);
        var retry = NativeWire.Data("msg_old"); retry["attempt"] = 2; retry["at"] = 2000;
        retry["error"] = new JsonObject { ["type"] = "unknown", ["message"] = "retry" };
        await SendAsync(session, fixture, NativeWire.Event("session.retry.scheduled", retry, 31), deadline.Token);
        Assert.NotSame(body, session.SelectedCompactionRegion);
        Assert.DoesNotContain(session.SelectedCompactionRegion.Messages, message => message.AvailableActions.HasFlag(TurnInlayMessageActionAvailability.Retry));
        var enqueued = NativeWire.Data(); enqueued["inboxID"] = "msg_old";
        enqueued["item"] = NativeWire.Json("""{"type":"synthetic","delivery":"queue","payload":{"text":"pending"}}""");
        await SendAsync(session, fixture, NativeWire.Event("session.inbox.enqueued", enqueued, 32), deadline.Token);
        Assert.NotNull(session.SelectedCompactionRegion.Messages.Single(message => message.Id == "msg_old").Metadata.PendingInput);
        var delivered = NativeWire.Data(); delivered["inboxID"] = "msg_old";
        await SendAsync(session, fixture, NativeWire.Event("session.inbox.delivered", delivered, 33), deadline.Token);
        Assert.Null(session.SelectedCompactionRegion.Messages.Single(message => message.Id == "msg_old").Metadata.PendingInput);
    }

    [Theory]
    [InlineData("search", false)]
    [InlineData("search", true)]
    [InlineData("list", false)]
    [InlineData("get", false)]
    [InlineData("children", false)]
    public async Task DiscoveryDoesNotBlockNewConversationAndRetiredResultsOrFailuresAreDiscarded(string kind, bool fail)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        await using var session = fixture.Session(); await session.InitializeAsync(deadline.Token);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Override = async (path, _) =>
        {
            if (path is not ("/api/fs/find" or "/api/session" or "/api/session/ses_fixture")) return null;
            entered.TrySetResult(); await release.Task.WaitAsync(deadline.Token);
            if (fail) throw new IOException("Retired read failed");
            return new JsonObject { ["location"] = new JsonObject { ["directory"] = NativeWire.Directory }, ["data"] = path == "/api/fs/find"
                ? new JsonArray(NativeWire.Json("""{"path":"old.txt","type":"file"}""")) : path == "/api/session" ? new JsonArray(NativeWire.Info()) : NativeWire.Info() };
        };
        var read = kind switch
        {
            "search" => ReadSearch(), "get" => ReadGet(), "children" => ReadChildren(), _ => ReadList(),
        };
        await entered.Task.WaitAsync(deadline.Token);
        try { await session.StartNewConversationAsync(deadline.Token).WaitAsync(TimeSpan.FromSeconds(2)); }
        finally { release.TrySetResult(); }
        Assert.Equal(0, await read);
        Assert.Null(session.LastError);

        async Task<int> ReadSearch() => (await session.SearchFilesAsync("old", cancellationToken: deadline.Token)).Count;
        async Task<int> ReadGet() => await session.GetSessionAsync(NativeWire.Session, deadline.Token) is null ? 0 : 1;
        async Task<int> ReadList() => (await session.ListSessionsAsync(cancellationToken: deadline.Token)).Count;
        async Task<int> ReadChildren() => (await session.ListChildSessionsAsync(NativeWire.Session, deadline.Token)).Count;
    }

    [Fact]
    public async Task DisposeCancelsAndDrainsAdmittedDiscoveryBeforeReleasingTransport()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        await using var session = fixture.Session(); await session.InitializeAsync(deadline.Token);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Override = async (path, _) =>
        {
            if (path != "/api/fs/find") return null;
            entered.TrySetResult(); await release.Task.WaitAsync(deadline.Token); return null;
        };
        var read = session.SearchFilesAsync("held", cancellationToken: deadline.Token);
        await entered.Task.WaitAsync(deadline.Token);
        var dispose = session.DisposeAsync().AsTask();
        try { Assert.False(dispose.IsCompleted); }
        finally { release.TrySetResult(); }
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => read);
        await dispose.WaitAsync(deadline.Token);
        Assert.Equal(TurnInlaySessionState.Disposed, session.State);
    }

    [Fact]
    public async Task ReturningToSameDirectoryDoesNotReviveOldDiscovery()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        await using var session = fixture.Session(); await session.InitializeAsync(deadline.Token);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Override = async (path, _) =>
        {
            if (path != "/api/fs/find") return null;
            entered.TrySetResult(); await release.Task.WaitAsync(deadline.Token);
            return new JsonObject { ["location"] = new JsonObject { ["directory"] = NativeWire.Directory },
                ["data"] = new JsonArray(NativeWire.Json("""{"path":"old.txt","type":"file"}""")) };
        };
        var read = session.SearchFilesAsync("old", cancellationToken: deadline.Token);
        await entered.Task.WaitAsync(deadline.Token);
        try
        {
            var sequence = 0;
            foreach (var directory in new[] { "/other-location", NativeWire.Directory })
            {
                var move = NativeWire.Data(); move["projectID"] = "global";
                move["location"] = new JsonObject { ["directory"] = directory };
                await SendAsync(session, fixture, NativeWire.Event("session.moved", move, ++sequence), deadline.Token);
            }
        }
        finally { release.TrySetResult(); }
        Assert.Empty(await read);
    }

    [Fact]
    public async Task ExecutionAvailabilityChangesButOrdinaryToolProgressKeepsCapabilityAndInteractionSnapshots()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        var message = NativeWire.Assistant("msg_live", "");
        message["content"]!.AsArray().Add(NativeWire.Json("""{"type":"tool","id":"call_read","name":"read","time":{"created":1},"state":{"status":"running","input":{}}}"""));
        fixture.Transcript = NativeWire.Transcript(1, NativeWire.Entry(1, message));
        await using var session = fixture.Session(); await session.InitializeAsync(deadline.Token);
        Assert.Null(session.Capabilities.RuntimeActions.Single(action => action.Kind == TurnInlayRuntimeActionKind.Fork).DisabledReason);
        await SendAsync(session, fixture, NativeWire.Event("session.execution.started", NativeWire.Data(), 2), deadline.Token);
        Assert.NotNull(session.Capabilities.RuntimeActions.Single(action => action.Kind == TurnInlayRuntimeActionKind.Fork).DisabledReason);
        Assert.Equal(TurnInlaySessionState.WaitingForTool, session.State);
        var capabilities = session.Capabilities; var pending = session.PendingInputs;
        var history = session.ApprovalHistory; var children = session.ChildTaskLifecycles;
        var complete = new TaskCompletionSource<TurnInlaySessionChangeKind>(TaskCreationOptions.RunContinuationsAsynchronously);
        session.Changed += (_, args) => complete.TrySetResult(args.Kind);
        var progress = NativeWire.Data("msg_live"); progress["id"] = "call_read";
        progress["metadata"] = new JsonObject { ["title"] = "reading" };
        fixture.Events.Send(NativeWire.Event("session.tool.progress", progress));
        Assert.Equal(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity, await complete.Task.WaitAsync(deadline.Token));
        Assert.Same(capabilities, session.Capabilities); Assert.Same(history, session.ApprovalHistory);
        Assert.Same(children, session.ChildTaskLifecycles); Assert.Same(pending, session.PendingInputs);
        await SendAsync(session, fixture, NativeWire.Event("session.execution.succeeded", NativeWire.Data(), 3), deadline.Token);
        Assert.Null(session.Capabilities.RuntimeActions.Single(action => action.Kind == TurnInlayRuntimeActionKind.Fork).DisabledReason);
        Assert.Equal(TurnInlaySessionState.Ready, session.State);
    }

    private static async Task SendAsync(TurnInlayRuntimeSession session, NativeSessionFixture fixture, JsonObject envelope, CancellationToken token)
    {
        var complete = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var type = envelope["type"]!.GetValue<string>();
        var count = session.ExportDiagnosticSnapshot().Events.Count(item => item.EventType == type);
        void Changed(object? sender, TurnInlaySessionChangedEventArgs args)
        {
            if (session.ExportDiagnosticSnapshot().Events.Count(item => item.EventType == type) > count) complete.TrySetResult();
        }
        session.Changed += Changed;
        try { fixture.Events.Send(envelope); await complete.Task.WaitAsync(token); }
        finally { session.Changed -= Changed; }
    }
}
