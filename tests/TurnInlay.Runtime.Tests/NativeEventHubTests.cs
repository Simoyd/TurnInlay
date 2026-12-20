using System.Collections.Concurrent;
using System.Text.Json.Nodes;

namespace TurnInlay.Runtime.Tests;

public sealed class NativeEventHubTests
{
    [Fact]
    public async Task ManagedWslCatalogInvalidationsPreserveLinuxCaseAndOnlyGlobalizeEmptyCatalogSignals()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var stream = new NativeEventStream();
        using var handler = new NativeStreamHandler(stream);
        stream.Send(NativeWire.Event("server.connected", new(), directory: null));
        await using var hub = new TurnInlayGlobalEventHub(new("http://127.0.0.1:1234"), _ => new(handler, false),
            acquisitionKind: TurnInlayRuntimeAcquisitionKind.ManagedWsl);
        var upper = new ConcurrentQueue<string>();
        var lower = new ConcurrentQueue<string>();
        var barrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task Record(ConcurrentQueue<string> target, JsonObject envelope)
        {
            var type = envelope["type"]!.GetValue<string>();
            target.Enqueue(type);
            if (type == "skill.updated" && target == lower) barrier.TrySetResult();
            return Task.CompletedTask;
        }
        await using var a = await hub.SubscribeAsync("/home/User/repo", null, (e, _) => Record(upper, e), timeout.Token);
        await using var b = await hub.SubscribeAsync("/home/user/repo", null, (e, _) => Record(lower, e), timeout.Token);
        stream.Send(NativeWire.Event("agent.updated", new(), directory: "/home/User/repo"));
        stream.Send(NativeWire.Event("permission.asked", NativeWire.Data(), directory: null));
        stream.Send(NativeWire.Event("agent.updated", NativeWire.Data(), directory: null));
        stream.Send(NativeWire.Event("command.updated", new(), directory: null));
        stream.Send(NativeWire.Event("skill.updated", new(), directory: "/home/user/repo"));
        await barrier.Task.WaitAsync(timeout.Token);
        await a.DrainAsync(timeout.Token);
        Assert.Equal(new[] { "agent.updated", "command.updated" }, upper);
        Assert.Equal(new[] { "command.updated", "skill.updated" }, lower);
    }

    [Fact]
    public async Task LocatedDestinationEventsReachOnlyExactSessionAndVerifiedChildren()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var stream = new NativeEventStream();
        using var handler = new NativeStreamHandler(stream);
        stream.Send(NativeWire.Event("server.connected", new(), directory: null));
        await using var hub = new TurnInlayGlobalEventHub(new("http://127.0.0.1:1234"), _ => new(handler, false));
        var exact = new ConcurrentQueue<string>();
        var workspace = new ConcurrentQueue<string>();
        var peer = new ConcurrentQueue<string>();
        var delivered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task Record(ConcurrentQueue<string> target, JsonObject e)
        {
            var title = e["data"]!["title"]!.ToString();
            target.Enqueue(title);
            if (ReferenceEquals(target, exact) && title == "barrier") delivered.TrySetResult();
            return Task.CompletedTask;
        }
        await using var attached = await hub.SubscribeAsync(NativeWire.Directory, NativeWire.Session, (e, _) => Record(exact, e), timeout.Token);
        await using var catalog = await hub.SubscribeAsync(NativeWire.Directory, null, (e, _) => Record(workspace, e), timeout.Token);
        await using var other = await hub.SubscribeAsync(NativeWire.Directory, "ses_peer", (e, _) => Record(peer, e), timeout.Token);
        attached.SetRelatedSessions(["ses_child"]);
        foreach (var (id, title) in new[] { (NativeWire.Session, "moved"), ("ses_child", "child elsewhere"), ("ses_unknown", "unrelated"), (NativeWire.Session, "barrier") })
            stream.Send(NativeWire.Event("session.renamed", new() { ["sessionID"] = id, ["title"] = title }, directory: "/destination"));
        await delivered.Task.WaitAsync(timeout.Token);
        await catalog.DrainAsync(timeout.Token); await other.DrainAsync(timeout.Token);
        Assert.Equal(new[] { "moved", "child elsewhere", "barrier" }, exact);
        Assert.Empty(workspace);
        Assert.Empty(peer);
    }

    [Fact]
    public async Task BlockedSubscriberCannotStallPeerOnSharedStream()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var stream = new NativeEventStream();
        using var handler = new NativeStreamHandler(stream);
        stream.Send(NativeWire.Event("server.connected", new(), directory: null));
        await using var hub = new TurnInlayGlobalEventHub(new("http://127.0.0.1:1234"), _ => new(handler, false));
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var received = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var blocked = await hub.SubscribeAsync(NativeWire.Directory, NativeWire.Session,
            async (_, token) => { entered.TrySetResult(); await release.Task.WaitAsync(token); }, timeout.Token);
        await using var peer = await hub.SubscribeAsync(NativeWire.Directory, NativeWire.Session,
            (_, _) => { received.TrySetResult(); return Task.CompletedTask; }, timeout.Token);
        try
        {
            stream.Send(NativeWire.Event("session.execution.started", NativeWire.Data(), directory: null));
            await entered.Task.WaitAsync(timeout.Token);
            await received.Task.WaitAsync(timeout.Token);
            await peer.DrainAsync(timeout.Token);
            Assert.False(blocked.Completion.IsCompleted);
            Assert.Equal(1, handler.Requests);
        }
        finally { release.TrySetResult(); }
    }

    [Theory]
    [InlineData("aggregate")]
    [InlineData("negative-sequence")]
    [InlineData("missing-id")]
    [InlineData("duplicate-session")]
    [InlineData("conflicting-form-session")]
    public async Task InvalidNativeEnvelopeFailsClosedBeforeDispatch(string invalid)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var stream = new NativeEventStream();
        using var handler = new NativeStreamHandler(stream);
        stream.Send(NativeWire.Event("server.connected", new(), directory: null));
        await using var hub = new TurnInlayGlobalEventHub(new("http://127.0.0.1:1234"), _ => new(handler, false));
        var delivered = false;
        await using var subscription = await hub.SubscribeAsync(NativeWire.Directory, NativeWire.Session,
            (_, _) => { delivered = true; return Task.CompletedTask; }, timeout.Token);
        var envelope = NativeWire.Event("session.execution.succeeded", NativeWire.Data(), 1, directory: null);
        if (invalid == "aggregate") envelope["durable"]!["aggregateID"] = "ses_other";
        if (invalid == "negative-sequence") envelope["durable"]!["seq"] = -1;
        if (invalid == "missing-id") envelope.Remove("id");
        if (invalid == "conflicting-form-session") envelope["data"]!["form"] = new JsonObject { ["sessionID"] = "ses_other" };
        var json = envelope.ToJsonString();
        if (invalid == "duplicate-session") json = json.Replace("\"sessionID\":\"ses_fixture\"", "\"sessionID\":\"ses_other\",\"sessionID\":\"ses_fixture\"", StringComparison.Ordinal);
        stream.SendRaw("data: " + json + "\n\n");
        // EOF distinguishes accepted malformed input from the required rejection before dispatch.
        stream.End();
        await Assert.ThrowsAsync<IOException>(() => subscription.Completion.WaitAsync(timeout.Token));
        Assert.False(delivered);
        Assert.Equal(1, handler.Requests);
    }

    [Fact]
    public async Task LocationlessExecutionOnlyReachesExactSessionAndVerifiedChildNotWorkspaceWildcard()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var stream = new NativeEventStream();
        using var handler = new NativeStreamHandler(stream);
        stream.Send(NativeWire.Event("server.connected", new(), directory: null));
        await using var hub = new TurnInlayGlobalEventHub(new("http://127.0.0.1:1234"), _ => new(handler, false));
        var exact = new ConcurrentQueue<string>();
        var wildcard = new ConcurrentQueue<string>();
        var other = new ConcurrentQueue<string>();
        var received = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var workspaceReceived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task Record(ConcurrentQueue<string> target, JsonObject e)
        {
            target.Enqueue(e["type"]!.GetValue<string>());
            if (e["type"]!.GetValue<string>() == "session.renamed" && ReferenceEquals(target, exact)) received.TrySetResult();
            if (e["type"]!.GetValue<string>() == "session.renamed" && ReferenceEquals(target, wildcard)) workspaceReceived.TrySetResult();
            return Task.CompletedTask;
        }
        await using var a = await hub.SubscribeAsync(NativeWire.Directory, NativeWire.Session, (e, _) => Record(exact, e), timeout.Token);
        await using var b = await hub.SubscribeAsync(NativeWire.Directory, null, (e, _) => Record(wildcard, e), timeout.Token);
        await using var c = await hub.SubscribeAsync("/other", "ses_other", (e, _) => Record(other, e), timeout.Token);
        a.SetRelatedSessions(["ses_child"]);
        stream.Send(NativeWire.Event("session.execution.started", NativeWire.Data(), directory: null));
        stream.Send(NativeWire.Event("session.execution.succeeded", new() { ["sessionID"] = "ses_child" }, 2, directory: null));
        stream.Send(NativeWire.Event("session.execution.started", new() { ["sessionID"] = "ses_unknown" }, directory: null));
        stream.Send(NativeWire.Event("session.renamed", new() { ["sessionID"] = NativeWire.Session, ["title"] = "barrier" }, 3));
        await Task.WhenAll(received.Task, workspaceReceived.Task).WaitAsync(timeout.Token);
        await b.DrainAsync(timeout.Token); await c.DrainAsync(timeout.Token);
        Assert.Equal(new[] { "session.execution.started", "session.execution.succeeded", "session.renamed" }, exact);
        Assert.Equal(new[] { "session.renamed" }, wildcard);
        Assert.Empty(other);
        Assert.Equal(1, handler.Requests);
    }

    [Theory, Trait("Speed", "Slow"), Trait("Risk", "RuntimeLifecycle")]
    [InlineData(TurnInlayRuntimeAcquisitionKind.BuiltInCurrentRid, true, false)]
    [InlineData(TurnInlayRuntimeAcquisitionKind.BuiltInCurrentRid, true, true)]
    [InlineData(TurnInlayRuntimeAcquisitionKind.ExternalEndpoint, false, false)]
    [InlineData(TurnInlayRuntimeAcquisitionKind.ManagedWsl, false, false)]
    public async Task CompleteEventOverEightyMiBUtf8PreservesAcquisitionPolicy(TurnInlayRuntimeAcquisitionKind kind, bool accepted, bool ascii)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        using var stream = new NativeEventStream();
        using var handler = new NativeStreamHandler(stream);
        stream.Send(NativeWire.Event("server.connected", new(), directory: null));
        await using var hub = new TurnInlayGlobalEventHub(new("http://127.0.0.1:1234"), _ => new(handler, false), acquisitionKind: kind);
        var received = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var subscription = await hub.SubscribeAsync(NativeWire.Directory, NativeWire.Session,
            (e, _) => { received.TrySetResult(e["data"]!["text"]!.GetValue<string>().Length); return Task.CompletedTask; }, timeout.Token);
        // Both >80M UTF-16 ASCII and raw Unicode <80M units but >80MiB UTF-8.
        var text = new string(ascii ? 'x' : '\u00e9', (ascii ? 84 : 42) * 1024 * 1024);
        stream.SendRaw("data: {\"id\":\"evt_large\",\"type\":\"session.text.ended\",\"created\":1,\"durable\":{\"aggregateID\":\"ses_fixture\",\"seq\":1,\"version\":1},\"location\":{\"directory\":\"/native-fixture\"},\"data\":{\"sessionID\":\"ses_fixture\",\"assistantMessageID\":\"msg_a\",\"ordinal\":0,\"text\":\"" + text + "\"}}\n\n");
        if (accepted) Assert.Equal(text.Length, await received.Task.WaitAsync(timeout.Token));
        else
        {
            await Assert.ThrowsAsync<IOException>(() => subscription.Completion.WaitAsync(timeout.Token));
            Assert.False(received.Task.IsCompleted);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SubscriptionDisposalWaitsForActiveHandlerAndCancelsQueuedDrain(bool queuedOperation)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task Work(CancellationToken _) { entered.TrySetResult(); await release.Task; }
        var subscription = new TurnInlayGlobalEventSubscription(NativeWire.Directory, NativeWire.Session,
            (_, token) => Work(token), _ => { });
        if (queuedOperation) subscription.EnqueueOperation(Work);
        else subscription.Publish(NativeWire.Event("session.execution.started", NativeWire.Data()));
        await entered.Task.WaitAsync(timeout.Token);
        var drain = subscription.DrainAsync(timeout.Token);
        var dispose = subscription.DisposeAsync().AsTask();
        Assert.False(dispose.IsCompleted);
        release.TrySetResult();
        await dispose.WaitAsync(timeout.Token);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => drain);
        await subscription.DisposeAsync();
    }
}
