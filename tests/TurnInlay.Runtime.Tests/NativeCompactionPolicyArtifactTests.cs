using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TurnInlay.Runtime.Tests;

public sealed partial class NativeArtifactTests
{
    [Theory, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task NativeArtifactCompactionContinuationAndRetentionAreIndependent(bool autoContinue, bool keep)
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "turninlay-compaction-policy-" + Guid.NewGuid().ToString("N"));
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var profile = Directory.CreateDirectory(Path.Combine(root, "profile")).FullName;
        await using var provider = new ScriptedNativeProvider();
        var replies = 0;
        provider.Reply = body => IsPolicyModelCall(body.ToJsonString())
            ? ($"policy reply {Interlocked.Increment(ref replies)}", null, null) : (null, null, null);
        try
        {
            await WriteCompactionPolicyAsync(profile, provider, autoContinue, keep, deadline.Token);
            var leases = new RecordingLeaseProvider();
            await using var session = new TurnInlayRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, CreateSessionOnStart = true,
                SessionTitle = "Compaction policy fixture", RestoreLatestAutosaveOnStart = false, PureMode = true,
                PreferredModel = new("native-fixture", "probe-model"),
            }, null, sidecarLeaseProvider: leases);
            await session.InitializeAsync(deadline.Token);
            using var client = PolicyClient(leases);
            async Task Reply(int number, Func<Task> action) => await UntilAsync(session,
                () => session.State == TurnInlaySessionState.Ready && Texts(session.Messages).Contains($"policy reply {number}"), action, deadline.Token);
            await Reply(1, () => session.SubmitAsync("older-exact-context-marker", deadline.Token));
            await Reply(2, () => session.SubmitAsync("latest-exact-context-marker", deadline.Token));
            await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready && session.TranscriptBaseline.Regions.Count == 1,
                () => session.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Compact, deadline.Token), deadline.Token);
            if (autoContinue)
                await Reply(3, () => PolicyNoticeAsync(client, session.SessionId, "late-first-notice", deadline.Token));
            else
            {
                await UntilAsync(session, () => session.PendingInputs.Count == 1,
                    () => PolicyNoticeAsync(client, session.SessionId, "late-first-notice", deadline.Token), deadline.Token);
                Assert.Equal(2, Volatile.Read(ref replies));
                Assert.Equal(TurnInlaySessionState.Ready, session.State);
                await session.CancelAsync(deadline.Token);
                using var pending = await client.GetAsync($"/api/session/{session.SessionId}/inbox", deadline.Token);
                pending.EnsureSuccessStatusCode();
                Assert.Contains("late-first-notice", await pending.Content.ReadAsStringAsync(deadline.Token));
                Assert.Equal(2, Volatile.Read(ref replies));
                await Reply(3, () => session.SubmitAsync("human-rearms-session", deadline.Token));
            }
            var resumed = JsonNode.Parse(provider.Bodies.Where(IsPolicyModelCall).Last())!;
            var input = string.Join("\n", resumed["messages"]!.AsArray().OfType<JsonObject>()
                .Where(message => message["role"]?.ToString() == "user").Select(message => message["content"]?.ToString()));
            Assert.Contains("<summary>", input);
            Assert.Equal(keep, input.Contains("<recent-context>", StringComparison.Ordinal));
            Assert.Equal(keep, input.Contains("latest-exact-context-marker", StringComparison.Ordinal));
            Assert.DoesNotContain("older-exact-context-marker", input);
            Assert.Equal(1, input.Split("late-first-notice", StringSplitOptions.None).Length - 1);
            Assert.Empty(session.PendingInputs);
            // Re-arming is not a permanent ban on normal idle/background continuation.
            await Reply(4, () => PolicyNoticeAsync(client, session.SessionId, "late-second-notice", deadline.Token));
            Assert.Equal(4, Volatile.Read(ref replies));
            // Archival bodies remain available even when the provider keeps no raw tail.
            session.AttachTranscriptPresentation(new object());
            await session.SelectCompactionRegionAsync(Assert.Single(session.TranscriptBaseline.Regions), deadline.Token);
            Assert.Contains("latest-exact-context-marker", Texts(session.SelectedCompactionRegion.Messages));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task NativeArtifactCompactionPauseAndQueuedResultSurviveOwnerRestart()
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "turninlay-compaction-restart-" + Guid.NewGuid().ToString("N"));
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var profile = Directory.CreateDirectory(Path.Combine(root, "profile")).FullName;
        await using var provider = new ScriptedNativeProvider();
        var replies = 0;
        provider.Reply = body => IsPolicyModelCall(body.ToJsonString())
            ? ($"restart reply {Interlocked.Increment(ref replies)}", null, null) : (null, null, null);
        try
        {
            await WriteCompactionPolicyAsync(profile, provider, false, false, deadline.Token);
            var leases = new RecordingLeaseProvider();
            TurnInlayRuntimeSession Create(string? id = null) => new(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, CreateSessionOnStart = id is null,
                ExistingSessionId = id, SessionTitle = "Compaction restart fixture", RestoreLatestAutosaveOnStart = false,
                PureMode = true, PreferredModel = new("native-fixture", "probe-model"),
            }, null, sidecarLeaseProvider: leases);
            await using var first = Create();
            await first.InitializeAsync(deadline.Token);
            await first.AppendVisibleContextAsync(new("old context to compact"), deadline.Token);
            await UntilAsync(first, () => first.State == TurnInlaySessionState.Ready && first.TranscriptBaseline.Regions.Count == 1,
                () => first.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Compact, deadline.Token), deadline.Token);
            using (var client = PolicyClient(leases))
                await UntilAsync(first, () => first.PendingInputs.Count == 1,
                    () => PolicyNoticeAsync(client, first.SessionId, "durable-late-notice", deadline.Token), deadline.Token);
            var id = first.SessionId;
            var starts = TurnInlaySharedSidecarLeaseManager.Shared.StartedProcessCount;
            await first.DisposeAsync();
            await using var reopened = Create(id);
            await reopened.InitializeAsync(deadline.Token);
            Assert.Equal(starts + 1, TurnInlaySharedSidecarLeaseManager.Shared.StartedProcessCount);
            Assert.Single(reopened.PendingInputs);
            Assert.Equal(0, Volatile.Read(ref replies));
            using var restartedClient = PolicyClient(leases);
            using (var resume = await restartedClient.PostAsJsonAsync($"/api/session/{id}/interrupt?resume=true", new { }, deadline.Token))
                resume.EnsureSuccessStatusCode();
            await UntilAsync(reopened, () => reopened.State == TurnInlaySessionState.Ready && Texts(reopened.Messages).Contains("restart reply 1"),
                () => reopened.SubmitAsync("human after restart", deadline.Token), deadline.Token);
            Assert.Equal(1, Volatile.Read(ref replies));
            Assert.Contains("durable-late-notice", provider.Bodies.Last());
            Assert.DoesNotContain("old context to compact", provider.Bodies.Last());
            await UntilAsync(reopened, () => reopened.State == TurnInlaySessionState.Ready && reopened.TranscriptBaseline.Regions.Count == 2,
                () => reopened.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Compact, deadline.Token), deadline.Token);
            await UntilAsync(reopened, () => reopened.PendingInputs.Count == 1,
                () => PolicyNoticeAsync(restartedClient, id, "next-pause-notice", deadline.Token), deadline.Token);
            Assert.Equal(1, Volatile.Read(ref replies));
        }
        finally { Directory.Delete(root, true); }
    }

    [Theory, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NativeArtifactCompactedChildReturnsUnfinishedSummary(bool background)
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "turninlay-compacted-child-" + Guid.NewGuid().ToString("N"));
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var profile = Directory.CreateDirectory(Path.Combine(root, "profile")).FullName;
        await using var provider = new ScriptedNativeProvider();
        provider.Reply = body =>
        {
            if (!IsPolicyModelCall(body.ToJsonString())) return (null, null, null);
            var last = body["messages"]!.AsArray().Last()!;
            return last["content"]?.ToString() == "launch-compacting-child"
                ? (null, "subagent", new { agent = "fixture-child", description = "Compacting child", prompt = new string('q', 70000), background })
                : ("parent received handoff", null, null);
        };
        try
        {
            await WriteCompactionPolicyAsync(profile, provider, false, false, deadline.Token);
            var leases = new RecordingLeaseProvider();
            await using var session = new TurnInlayRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, CreateSessionOnStart = true,
                SessionTitle = "Compacted child fixture", RestoreLatestAutosaveOnStart = false, PureMode = true,
                PreferredModel = new("native-fixture", "probe-model"),
            }, null, sidecarLeaseProvider: leases);
            await session.InitializeAsync(deadline.Token);
            using var client = PolicyClient(leases);
            await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready
                && session.ChildTaskLifecycles.Any(child => child.IsFinished)
                && provider.Bodies.Any(body => IsPolicyModelCall(body) && body.Contains("state=\\\"compacted\\\"", StringComparison.Ordinal)),
                () => session.SubmitAsync("launch-compacting-child", deadline.Token), deadline.Token);
            var child = Assert.Single(session.ChildTaskLifecycles);
            Assert.Equal(TurnInlayToolStatus.Completed, child.Status); // Invocation ended, not task completed.
            Assert.DoesNotContain(session.ChildTaskActivitySummaries.Values, summary => summary.Kind == TurnInlayTaskActivitySummaryKind.FinalSummary);
            var route = $"/api/experimental/session/{session.SessionId}/subagent/{child.SourceMessageId}/{child.ToolCallId}";
            var receipt = (await client.GetFromJsonAsync<JsonObject>(route, deadline.Token))!["data"]!;
            Assert.Equal("compacted", receipt["status"]!.ToString());
            Assert.Contains("## Objective", receipt["output"]!.ToString());
            Assert.DoesNotContain("<recent-context>", receipt["output"]!.ToString());
            Assert.Contains(provider.Bodies, body => body.Contains("Task unfinished: the subagent stopped after compaction.", StringComparison.Ordinal));
            Assert.DoesNotContain(provider.Bodies, body => body.Contains("Subagent completed without a text response.", StringComparison.Ordinal));
        }
        finally { Directory.Delete(root, true); }
    }

    private static bool IsPolicyModelCall(string body) => !body.Contains("You MUST use this format for your response", StringComparison.Ordinal)
        && !body.Contains("Reply with only the title.", StringComparison.Ordinal);

    private static HttpClient PolicyClient(RecordingLeaseProvider leases)
    {
        var client = new HttpClient { BaseAddress = leases.Leases.Last().Endpoint };
        TurnInlaySidecarConnectionSecurity.ApplyAuthorization(client, leases.Leases.Last().Credentials);
        return client;
    }

    private static async Task PolicyNoticeAsync(HttpClient client, string session, string text, CancellationToken token)
    {
        using var response = await client.PostAsJsonAsync($"/api/session/{session}/synthetic", new { text }, token);
        response.EnsureSuccessStatusCode();
    }

    private static Task WriteCompactionPolicyAsync(string profile, ScriptedNativeProvider provider, bool autoContinue, bool keep, CancellationToken token)
    {
        Directory.CreateDirectory(Path.Combine(profile, "config"));
        return File.WriteAllTextAsync(Path.Combine(profile, "config", "opencode.json"), JsonSerializer.Serialize(new
        {
            model = "native-fixture/probe-model",
            compaction = new { auto_continue = autoContinue, keep = keep ? (object)new { tokens = 0 } : false },
            agents = new Dictionary<string, object> { ["fixture-child"] = new { mode = "subagent", model = "native-fixture/child-model" } },
            providers = new Dictionary<string, object> { ["native-fixture"] = new
            {
                name = "Native fixture", package = "@opencode/ai/providers/openai-compatible",
                settings = new { apiKey = "fixture-only", baseURL = provider.Url + "v1" },
                models = new Dictionary<string, object>
                {
                    ["probe-model"] = new { name = "Probe", limit = new { context = 200000, output = 4096 } },
                    ["child-model"] = new { name = "Child", limit = new { context = 16000, output = 2048 } },
                },
            } },
        }), token);
    }
}
