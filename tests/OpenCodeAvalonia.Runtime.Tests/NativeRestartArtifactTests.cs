using System.Text.Json;
using System.Text.Json.Nodes;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed partial class NativeArtifactTests
{
    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task NativePrivateOwnerRestartRecoversBackgroundChildAndSettlesItsOriginalInvocation()
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "oca-private-restart-" + Guid.NewGuid().ToString("N"));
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
                ? (null, "subagent", new { agent = "restart-child", description = "Restart fixture child", prompt = "wait for restart", background = true })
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
            OpenCodeRuntimeSession Create(string? id = null) => new(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, ExistingSessionId = id,
                CreateSessionOnStart = id is null, SessionTitle = "Private restart fixture", RestoreLatestAutosaveOnStart = false,
                PureMode = true, PreferredModel = new("native-fixture", "probe-model"),
            }, null, sidecarLeaseProvider: leases);
            await using var first = Create();
            await first.InitializeAsync(deadline.Token);
            await UntilAsync(first, () => first.State == OpenCodeSessionState.Ready && first.RoutedPendingQuestion is not null,
                () => first.SubmitAsync("launch-restart-child", deadline.Token), deadline.Token);
            var child = Assert.Single(first.ChildTaskLifecycles);
            var id = first.SessionId;
            var starts = OpenCodeSharedSidecarLeaseManager.Shared.StartedProcessCount;
            await first.DisposeAsync();

            await using var reopened = Create(id);
            await reopened.InitializeAsync(deadline.Token);
            Assert.Equal(starts + 1, OpenCodeSharedSidecarLeaseManager.Shared.StartedProcessCount);
            // No new prompt/resume/interrupt call: private owner startup must invoke native recovery.
            await UntilAsync(reopened, () => reopened.State == OpenCodeSessionState.Ready
                && reopened.Messages.Any(message => message.Metadata.BackgroundResult?.ChildSession?.SessionId == child.ChildSession.SessionId)
                && reopened.ChildTaskLifecycles.All(item => item.IsFinished)
                && reopened.BackgroundActivities.Count == 0 && reopened.PendingInputs.Count == 0,
                () => Task.CompletedTask, deadline.Token);
            Assert.Equal(1, Volatile.Read(ref resumed));
            var result = Assert.Single(reopened.Messages.Where(message => message.Metadata.BackgroundResult is not null));
            Assert.Equal(OpenCodeBackgroundOutcome.Completed, result.Metadata.BackgroundResult!.Outcome);
            Assert.Equal(child.SourceMessageId, result.Metadata.BackgroundResult.ChildSession!.SourceMessageId);
            Assert.Equal(child.ToolCallId, result.Metadata.BackgroundResult.ChildSession.SourceToolCallId);
            Assert.Contains("recovered original child invocation", Texts([result]).Single());
            Assert.Null(reopened.RoutedPendingQuestion);
        }
        finally { Directory.Delete(root, true); }
    }
}
