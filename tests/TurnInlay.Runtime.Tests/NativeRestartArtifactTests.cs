using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TurnInlay.Runtime.Tests;

public sealed partial class NativeArtifactTests
{
    [Theory, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NativeRestartRoutesFreshChildFormAndPreservesCompactedParentPause(bool pauseParent)
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        using var fixture = new NativeApiFixture();
        await using var provider = new ScriptedNativeProvider();
        var childCalls = 0;
        var parentCalls = 0;
        provider.Reply = body =>
        {
            if (!IsPolicyModelCall(body.ToJsonString())) return (null, null, null);
            if (body["model"]?.ToString() == "child-model")
            {
                var call = Interlocked.Increment(ref childCalls);
                return call <= 2
                    ? (null, "question", new { questions = new[] { new { header = "Checkpoint", question = call == 1 ? "Before restart?" : "After restart?",
                        options = new[] { new { label = "Yes", description = "Continue" } } } } })
                    : ("recovered child result", null, null);
            }
            Interlocked.Increment(ref parentCalls);
            return body["messages"]!.AsArray().Last()!["content"]?.ToString() == "launch-restart-child"
                ? (null, "subagent", new { agent = "restart-child", description = "Restart child", prompt = "wait" })
                : ("parent received outcome", null, null);
        };
        await WriteRestartProfileAsync(fixture.Profile, provider, deadline.Token);
        var leases = new RecordingLeaseProvider();
        TurnInlayRuntimeSession Create(string? id = null) => RestartSession(fixture, leases, id);
        await using var first = Create();
        await first.InitializeAsync(deadline.Token);
        await UntilAsync(first, () => first.State == TurnInlaySessionState.Ready && first.RoutedPendingQuestion is not null,
            () => first.SubmitAsync("launch-restart-child", deadline.Token), deadline.Token);
        var old = first.RoutedPendingQuestion!;
        var child = Assert.Single(first.ChildTaskLifecycles);
        var receiptPath = $"/api/experimental/session/{first.SessionId}/subagent/{child.SourceMessageId}/{child.ToolCallId}";
        using var originalClient = PolicyClient(leases);
        var origin = (await originalClient.GetFromJsonAsync<JsonObject>(receiptPath, deadline.Token))!["data"]!["origin"]!.DeepClone();
        // A borrower must not boot another server or run recovery over a live child's claim.
        await using var borrower = await fixture.ConnectAsync(deadline.Token);
        Assert.True(borrower.Borrowed);
        Assert.Equal(1, Volatile.Read(ref childCalls));
        Assert.NotNull(await borrower.SendAsync(HttpMethod.Get, "/api/info", null, deadline.Token));
        if (pauseParent)
        {
            await UntilAsync(first, () => first.State == TurnInlaySessionState.Ready && first.TranscriptBaseline.Regions.Count == 1,
                () => first.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Compact, deadline.Token), deadline.Token);
            Assert.True(Assert.Single(first.ChildTaskLifecycles).IsActive);
        }
        var id = first.SessionId;
        var parentBeforeRestart = Volatile.Read(ref parentCalls);
        await first.DisposeAsync();
        // Keeping a borrower open does not extend the owner's lifetime.
        await ProviderSetupTests.AssertStoppedAsync(borrower.ProcessId, deadline.Token);
        await using var reopened = Create(id);
        await reopened.InitializeAsync(deadline.Token);
        await UntilAsync(reopened, () => reopened.RoutedPendingQuestion is { } question && question.RequestId != old.RequestId,
            () => Task.CompletedTask, deadline.Token);
        var fresh = reopened.RoutedPendingQuestion!;
        using var restartedClient = PolicyClient(leases);
        Assert.True(JsonNode.DeepEquals(origin, (await restartedClient.GetFromJsonAsync<JsonObject>(receiptPath, deadline.Token))!["data"]!["origin"]));
        await Assert.ThrowsAsync<InvalidOperationException>(() => reopened.RespondToRoutedQuestionAsync(old, new(old.RequestId, [["Yes"]]), deadline.Token));
        Assert.Equal(2, Volatile.Read(ref childCalls));
        await UntilAsync(reopened, () => reopened.Messages.Any(message => message.Metadata.BackgroundResult?.ChildSession?.SessionId == child.ChildSession.SessionId),
            () => reopened.RespondToRoutedQuestionAsync(fresh, new(fresh.RequestId, [["Yes"]]), deadline.Token), deadline.Token);
        if (pauseParent)
        {
            Assert.Equal(parentBeforeRestart, Volatile.Read(ref parentCalls));
            Assert.Single(reopened.PendingInputs);
            Assert.Empty(reopened.ChildTaskLifecycles);
            Assert.NotNull(Assert.Single(reopened.Messages.Where(message => message.Metadata.BackgroundResult is not null)).Metadata.PendingInput);
            await UntilAsync(reopened, () => reopened.State == TurnInlaySessionState.Ready && reopened.PendingInputs.Count == 0,
                () => reopened.SubmitAsync("fresh human input", deadline.Token), deadline.Token);
        }
        await UntilAsync(reopened, () => reopened.State == TurnInlaySessionState.Ready && reopened.PendingInputs.Count == 0 && reopened.BackgroundActivities.Count == 0,
            () => Task.CompletedTask, deadline.Token);
        var result = Assert.Single(reopened.Messages.Where(message => message.Metadata.BackgroundResult is not null));
        Assert.Equal(TurnInlayBackgroundOutcome.Completed, result.Metadata.BackgroundResult!.Outcome);
        Assert.Equal(child.SourceMessageId, result.Metadata.BackgroundResult.ChildSession!.SourceMessageId);
        Assert.Equal(child.ToolCallId, result.Metadata.BackgroundResult.ChildSession.SourceToolCallId);
        Assert.Equal(3, Volatile.Read(ref childCalls));
    }

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task NativeRestartKeepsAsyncLaunchDistinctFromUnfinishedChild()
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        using var fixture = new NativeApiFixture();
        await using var provider = new ScriptedNativeProvider();
        var childCalls = 0;
        provider.Reply = body =>
        {
            if (!IsPolicyModelCall(body.ToJsonString())) return (null, null, null);
            if (body["model"]?.ToString() == "child-model")
            {
                var call = Interlocked.Increment(ref childCalls);
                return call <= 2
                    ? (null, "question", new { questions = new[] { new { header = "Checkpoint", question = "Child still working?",
                        options = new[] { new { label = "Yes", description = "Continue" } } } } })
                    : ("actual final child result", null, null);
            }
            return body["messages"]!.AsArray().Last()!["content"]?.ToString() == "launch-async-child"
                ? (null, "subagent", new { agent = "restart-child", description = "Async child", prompt = "wait" })
                : ("parent resumed", null, null);
        };
        await WriteRestartProfileAsync(fixture.Profile, provider, deadline.Token);
        var leases = new RecordingLeaseProvider();
        await using var first = RestartSession(fixture, leases);
        await first.InitializeAsync(deadline.Token);
        await UntilAsync(first, () => first.RoutedPendingQuestion is not null,
            () => first.SubmitAsync("launch-async-child", deadline.Token), deadline.Token);
        var child = Assert.Single(first.ChildTaskLifecycles);
        Assert.True(child.OriginBackground);
        Assert.True(child.IsActive);
        var old = first.RoutedPendingQuestion!;
        var id = first.SessionId;
        await first.DisposeAsync();
        await using var reopened = RestartSession(fixture, leases, id);
        await reopened.InitializeAsync(deadline.Token);
        await UntilAsync(reopened, () => reopened.State == TurnInlaySessionState.Ready && Texts(reopened.Messages).Contains("parent resumed")
                && reopened.RoutedPendingQuestion is { } question && question.RequestId != old.RequestId,
            () => Task.CompletedTask, deadline.Token);
        Assert.Equal(2, Volatile.Read(ref childCalls));
        Assert.True(Assert.Single(reopened.ChildTaskLifecycles).IsActive);
        Assert.DoesNotContain(reopened.Messages, message => message.Metadata.BackgroundResult is not null);
        Assert.DoesNotContain(reopened.ChildTaskActivitySummaries.Values, item => item.Kind == TurnInlayTaskActivitySummaryKind.FinalSummary);
        using var client = PolicyClient(leases);
        var receipt = (await client.GetFromJsonAsync<JsonObject>($"/api/experimental/session/{id}/subagent/{child.SourceMessageId}/{child.ToolCallId}", deadline.Token))!["data"]!;
        Assert.Equal("running", receipt["status"]!.ToString());
        Assert.Null(receipt["output"]);
        var fresh = reopened.RoutedPendingQuestion!;
        await UntilAsync(reopened, () => reopened.Messages.Any(message => message.Metadata.BackgroundResult is not null),
            () => reopened.RespondToRoutedQuestionAsync(fresh, new(fresh.RequestId, [["Yes"]]), deadline.Token), deadline.Token);
        var result = Assert.Single(reopened.Messages.Where(message => message.Metadata.BackgroundResult is not null));
        Assert.Equal(receipt["origin"]!["promptID"] + "_completion", result.Id);
        Assert.Contains("actual final child result", string.Join("\n", Texts([result])));
        Assert.Equal(3, Volatile.Read(ref childCalls));
    }

    [Theory, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NativeRestartCancelsBackgroundShellOnceWithoutReplayOrWakingIdleParent(bool temporaryHelperOwner)
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        using var fixture = new NativeApiFixture();
        await using var provider = new ScriptedNativeProvider();
        var calls = 0;
        var marker = Path.Combine(fixture.Root, "shell-launches");
        var release = Path.Combine(fixture.Root, "release-shell");
        var command = $"echo launched >> '{marker}'; while [ ! -f '{release}' ]; do sleep 0.01; done";
        provider.Reply = body =>
        {
            if (!IsPolicyModelCall(body.ToJsonString())) return (null, null, null);
            Interlocked.Increment(ref calls);
            return body["messages"]!.AsArray().Last()!["content"]?.ToString() == "launch-shell"
                ? (null, "shell", new { command, background = true }) : ("idle parent", null, null);
        };
        await WriteRestartProfileAsync(fixture.Profile, provider, deadline.Token);
        var leases = new RecordingLeaseProvider();
        await using var first = RestartSession(fixture, leases);
        await first.InitializeAsync(deadline.Token);
        await UntilAsync(first, () => first.State == TurnInlaySessionState.Ready && first.BackgroundActivities.Any(activity => activity.State == TurnInlayBackgroundActivityState.Running),
            () => first.SubmitAsync("launch-shell", deadline.Token), deadline.Token);
        Assert.Single(first.BackgroundActivities);
        var id = first.SessionId;
        var before = Volatile.Read(ref calls);
        await first.DisposeAsync();
        if (temporaryHelperOwner)
        {
            await using var helper = await fixture.ConnectAsync(deadline.Token);
            Assert.False(helper.Borrowed);
            while (true)
            {
                var inbox = (await helper.SendAsync(HttpMethod.Get, $"/api/session/{id}/inbox", null, deadline.Token))!["data"]!.AsArray();
                if (inbox.Count != 0)
                {
                    Assert.Single(inbox);
                    Assert.Contains("server restarted", inbox.ToJsonString());
                    break;
                }
                await Task.Delay(20, deadline.Token);
            }
            Assert.Equal(before, Volatile.Read(ref calls));
        }
        await using var reopened = RestartSession(fixture, leases, id);
        await reopened.InitializeAsync(deadline.Token);
        await UntilAsync(reopened, () => reopened.PendingInputs.Count == 1, () => Task.CompletedTask, deadline.Token);
        Assert.Equal(before, Volatile.Read(ref calls));
        Assert.Equal(TurnInlaySessionState.Ready, reopened.State);
        var notice = Assert.Single(reopened.Messages.Where(message => message.Metadata.BackgroundResult is not null));
        Assert.Equal(TurnInlayBackgroundOutcome.Cancelled, notice.Metadata.BackgroundResult!.Outcome);
        Assert.Contains("server restarted", Texts([notice]).Single());
        Assert.NotNull(notice.Metadata.PendingInput);
        Assert.Single(await File.ReadAllLinesAsync(marker, deadline.Token));
        await UntilAsync(reopened, () => reopened.State == TurnInlaySessionState.Ready && reopened.PendingInputs.Count == 0,
            () => reopened.SubmitAsync("fresh human input", deadline.Token), deadline.Token);
        Assert.Equal(notice.Id, Assert.Single(reopened.Messages.Where(message => message.Metadata.BackgroundResult is not null)).Id);
        Assert.Single(await File.ReadAllLinesAsync(marker, deadline.Token));
        Assert.Empty(reopened.BackgroundActivities);
    }

    private static TurnInlayRuntimeSession RestartSession(NativeApiFixture fixture, RecordingLeaseProvider leases, string? id = null) => new(new()
    {
        WorkspacePath = fixture.Root, PrivateSidecarStateRoot = fixture.Profile, ExistingSessionId = id,
        CreateSessionOnStart = id is null, RestoreLatestAutosaveOnStart = false, PureMode = true,
        PreferredModel = new("native-fixture", "probe-model"),
    }, null, sidecarLeaseProvider: leases);

    private static Task WriteRestartProfileAsync(string profile, ScriptedNativeProvider provider, CancellationToken token) =>
        File.WriteAllTextAsync(Path.Combine(profile, "config", "opencode.json"), JsonSerializer.Serialize(new
        {
            model = "native-fixture/probe-model", compaction = new { auto_continue = false },
            experimental = new { turninlay = new { native_api_access = true } },
            permissions = new[] { new { action = "shell", resource = "*", effect = "allow" } },
            agents = new Dictionary<string, object> { ["restart-child"] = new { mode = "subagent", model = "native-fixture/child-model",
                permissions = new[] { new { action = "question", resource = "*", effect = "allow" } } } },
            providers = new Dictionary<string, object> { ["native-fixture"] = new
            {
                name = "Native fixture", package = "@opencode/ai/providers/openai-compatible",
                settings = new { apiKey = "fixture-only", baseURL = provider.Url + "v1" },
                models = new Dictionary<string, object>
                {
                    ["probe-model"] = new { name = "Probe", limit = new { context = 64000, output = 4096 } },
                    ["child-model"] = new { name = "Child", limit = new { context = 64000, output = 4096 } },
                },
            } },
        }), token);

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task NativePrivateOwnerRestartRecoversBackgroundChildAndSettlesItsOriginalInvocation()
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "turninlay-private-restart-" + Guid.NewGuid().ToString("N"));
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var profile = Directory.CreateDirectory(Path.Combine(root, "profile")).FullName;
        await using var provider = new ScriptedNativeProvider();
        var resumed = 0;
        provider.Reply = body =>
        {
            if (!IsPolicyModelCall(body.ToJsonString())) return (null, null, null);
            if (body["model"]?.ToString() == "child-model")
            {
                if (body["messages"]!.AsArray().Any(message => message?["role"]?.ToString() == "user"
                    && message["content"]?.ToString().Contains("The server restarted while you were working.", StringComparison.Ordinal) == true))
                {
                    Interlocked.Increment(ref resumed);
                    return ("recovered original child invocation", null, null);
                }
                return (null, "question", new { questions = new[] { new { header = "Checkpoint", question = "Continue?",
                    options = new[] { new { label = "Yes", description = "Continue" } } } } });
            }
            return body["messages"]!.AsArray().Last()!["content"]?.ToString() == "launch-restart-child"
                ? (null, "subagent", new { agent = "restart-child", description = "Restart fixture child", prompt = "wait for restart" })
                : ("parent received native outcome", null, null);
        };
        try
        {
            Directory.CreateDirectory(Path.Combine(profile, "config"));
            await File.WriteAllTextAsync(Path.Combine(profile, "config", "opencode.json"), JsonSerializer.Serialize(new
            {
                model = "native-fixture/probe-model",
                agents = new Dictionary<string, object> { ["restart-child"] = new { mode = "subagent", model = "native-fixture/child-model",
                    permissions = new[] { new { action = "question", resource = "*", effect = "allow" } } } },
                providers = new Dictionary<string, object> { ["native-fixture"] = new
                {
                    name = "Native fixture", package = "@opencode/ai/providers/openai-compatible",
                    settings = new { apiKey = "fixture-only", baseURL = provider.Url + "v1" },
                    models = new Dictionary<string, object>
                    {
                        ["probe-model"] = new { name = "Probe", limit = new { context = 64000, output = 4096 } },
                        ["child-model"] = new { name = "Child", limit = new { context = 64000, output = 4096 } },
                    },
                } },
            }), deadline.Token);
            var leases = new RecordingLeaseProvider();
            TurnInlayRuntimeSession Create(string? id = null) => new(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, ExistingSessionId = id,
                CreateSessionOnStart = id is null, SessionTitle = "Private restart fixture", RestoreLatestAutosaveOnStart = false,
                PureMode = true, PreferredModel = new("native-fixture", "probe-model"),
            }, null, sidecarLeaseProvider: leases);
            await using var first = Create();
            await first.InitializeAsync(deadline.Token);
            await UntilAsync(first, () => first.State == TurnInlaySessionState.Ready && first.RoutedPendingQuestion is not null,
                () => first.SubmitAsync("launch-restart-child", deadline.Token), deadline.Token);
            var child = Assert.Single(first.ChildTaskLifecycles);
            var id = first.SessionId;
            var starts = TurnInlaySharedSidecarLeaseManager.Shared.StartedProcessCount;
            await first.DisposeAsync();

            await using var reopened = Create(id);
            await reopened.InitializeAsync(deadline.Token);
            Assert.Equal(starts + 1, TurnInlaySharedSidecarLeaseManager.Shared.StartedProcessCount);
            // No new prompt/resume/interrupt call: private owner startup must invoke native recovery.
            await UntilAsync(reopened, () => reopened.State == TurnInlaySessionState.Ready
                && reopened.Messages.Any(message => message.Metadata.BackgroundResult?.ChildSession?.SessionId == child.ChildSession.SessionId)
                && reopened.ChildTaskLifecycles.All(item => item.IsFinished)
                && reopened.BackgroundActivities.Count == 0 && reopened.PendingInputs.Count == 0,
                () => Task.CompletedTask, deadline.Token);
            Assert.Equal(1, Volatile.Read(ref resumed));
            var result = Assert.Single(reopened.Messages.Where(message => message.Metadata.BackgroundResult is not null));
            Assert.Equal(TurnInlayBackgroundOutcome.Completed, result.Metadata.BackgroundResult!.Outcome);
            Assert.Equal(child.SourceMessageId, result.Metadata.BackgroundResult.ChildSession!.SourceMessageId);
            Assert.Equal(child.ToolCallId, result.Metadata.BackgroundResult.ChildSession.SourceToolCallId);
            Assert.Contains("recovered original child invocation", Texts([result]).Single());
            Assert.Null(reopened.RoutedPendingQuestion);
        }
        finally { Directory.Delete(root, true); }
    }
}
