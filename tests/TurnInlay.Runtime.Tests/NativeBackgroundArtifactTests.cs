using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TurnInlay.Runtime.Tests;

public sealed partial class NativeArtifactTests
{
    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task NativeArtifactBackgroundShellPagesAreLosslessAndNoticeWaitsForSafeStep()
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "turninlay-background-shell-" + Guid.NewGuid().ToString("N"));
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var profile = Directory.CreateDirectory(Path.Combine(root, "profile")).FullName;
        await using var provider = new ScriptedNativeProvider();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var expected = new string('x', 65535) + "😀tail";
        var shellRelease = Path.Combine(workspace, "release-shell");
        var outputFile = Path.Combine(workspace, "shell-output.txt");
        var command = "cat '" + outputFile + "'; while [ ! -f '" + shellRelease + "' ]; do sleep 0.01; done";
        provider.BeforeReply = async (body, token) =>
        {
            var last = JsonNode.Parse(body)!["messages"]!.AsArray().Last()!;
            if (last["role"]?.ToString() == "tool") { entered.TrySetResult(); await release.Task.WaitAsync(token); }
        };
        provider.Reply = body => body["messages"]!.AsArray().Last()!["content"]?.ToString() == "start-shell"
            ? (null, "shell", new { command, background = true }) : ("parent done", null, null);
        try
        {
            await File.WriteAllTextAsync(outputFile, expected, deadline.Token);
            Directory.CreateDirectory(Path.Combine(profile, "config"));
            await File.WriteAllTextAsync(Path.Combine(profile, "config", "opencode.json"), JsonSerializer.Serialize(new
            {
                model = "native-fixture/probe-model",
                permissions = new[] { new { action = "shell", resource = "*", effect = "allow" } },
                providers = new Dictionary<string, object> { ["native-fixture"] = new
                {
                    name = "Native fixture", package = "@opencode/ai/providers/openai-compatible",
                    settings = new { apiKey = "fixture-only", baseURL = provider.Url + "v1" },
                    models = new Dictionary<string, object> { ["probe-model"] = new { name = "Probe", limit = new { context = 64000, output = 4096 } } },
                } },
            }), deadline.Token);
            await using var session = new TurnInlayRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, CreateSessionOnStart = true,
                RestoreLatestAutosaveOnStart = false, PureMode = true, PreferredModel = new("native-fixture", "probe-model"),
            });
            await session.InitializeAsync(deadline.Token);
            await session.SubmitAsync("start-shell", deadline.Token);
            await entered.Task.WaitAsync(deadline.Token);
            await UntilAsync(session, () => session.Messages.SelectMany(message => message.Parts).OfType<TurnInlayToolMessagePart>()
                .Any(tool => tool.Status is TurnInlayToolStatus.Completed or TurnInlayToolStatus.Error), () => Task.CompletedTask, deadline.Token);
            Assert.True(session.Messages.SelectMany(message => message.Parts).OfType<TurnInlayToolMessagePart>()
                .Any(tool => tool.Status == TurnInlayToolStatus.Completed),
                JsonSerializer.Serialize(session.Messages.SelectMany(message => message.Parts).OfType<TurnInlayToolMessagePart>()
                    .Select(tool => new { tool.Status, tool.ErrorText })));
            await UntilAsync(session, () => session.BackgroundActivities.Any(activity => activity.State == TurnInlayBackgroundActivityState.Running),
                () => Task.CompletedTask, deadline.Token);
            var activity = Assert.Single(session.BackgroundActivities);
            Assert.Equal(TurnInlayBackgroundActivityKind.Shell, activity.Kind);
            var first = await session.ReadBackgroundShellOutputAsync(activity, 0, 65536, deadline.Token);
            Assert.Equal(command, first.Command);
            Assert.Equal(65536, first.Cursor);
            var second = await session.ReadBackgroundShellOutputAsync(activity, first.Cursor, (int)(first.Size - first.Cursor), deadline.Token);
            Assert.Equal(expected, System.Text.Encoding.UTF8.GetString(first.Output.ToArray().Concat(second.Output.ToArray()).ToArray()));
            await File.WriteAllTextAsync(shellRelease, "release", deadline.Token);
            await UntilAsync(session, () => session.Messages.Any(message => message.Metadata.BackgroundResult?.Kind == TurnInlayBackgroundActivityKind.Shell && message.Metadata.PendingInput is not null),
                () => Task.CompletedTask, deadline.Token);
            var notice = Assert.Single(session.Messages.Where(message => message.Metadata.BackgroundResult is not null));
            Assert.NotNull(notice.Metadata.PendingInput);
            release.TrySetResult();
            await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready && session.Messages.Single(message => message.Id == notice.Id).Metadata.PendingInput is null,
                () => Task.CompletedTask, deadline.Token);
            Assert.Equal(notice.Parts.OfType<TurnInlayTextMessagePart>().Single().Text,
                session.Messages.Single(message => message.Id == notice.Id).Parts.OfType<TurnInlayTextMessagePart>().Single().Text);
        }
        finally { release.TrySetResult(); Directory.Delete(root, true); }
    }

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task NativeArtifactBackgroundFormsSurviveParentCompactionColdAttachAndNoticeDelivery()
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "turninlay-background-forms-" + Guid.NewGuid().ToString("N"));
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var profile = Directory.CreateDirectory(Path.Combine(root, "profile")).FullName;
        await using var provider = new ScriptedNativeProvider();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        provider.BeforeReply = async (body, token) =>
        {
            var last = JsonNode.Parse(body)!["messages"]!.AsArray().Last()!;
            if (last["content"]?.ToString().Contains("resume-parent", StringComparison.Ordinal) == true)
            { entered.TrySetResult(); await release.Task.WaitAsync(token); }
        };
        provider.Reply = body =>
        {
            if (body.ToJsonString().Contains("Reply with only the title.", StringComparison.Ordinal)
                || body.ToJsonString().Contains("You MUST use this format for your response", StringComparison.Ordinal)) return (null, null, null);
            var last = body["messages"]!.AsArray().Last()!;
            if (last["role"]?.ToString() == "tool") return ("complete child body 😀\nsecond line", null, null);
            var text = last["content"]?.ToString() ?? "";
            if (text is "parent-one" or "parent-two")
                return (null, "subagent", new { agent = "general", description = text, prompt = "child-question-" + text });
            if (text.Contains("child-question-", StringComparison.Ordinal))
                return (null, "question", new { questions = new[] { new { header = "Choice", question = "Continue?", options = new[] { new { label = "Yes", description = "Continue" } } } } });
            return ("parent done", null, null);
        };
        try
        {
            Directory.CreateDirectory(Path.Combine(profile, "config"));
            await File.WriteAllTextAsync(Path.Combine(profile, "config", "opencode.json"), JsonSerializer.Serialize(new
            {
                model = "native-fixture/probe-model",
                compaction = new { auto_continue = false },
                // ConfigAgent has no name field. The native built-in has ID general and display name General.
                agents = new Dictionary<string, object> { ["general"] = new { mode = "subagent",
                    permissions = new[] { new { action = "question", resource = "*", effect = "allow" } } } },
                providers = new Dictionary<string, object> { ["native-fixture"] = new
                {
                    name = "Native fixture", package = "@opencode/ai/providers/openai-compatible",
                    settings = new { apiKey = "fixture-only", baseURL = provider.Url + "v1" },
                    models = new Dictionary<string, object> { ["probe-model"] = new { name = "Probe", limit = new { context = 64000, output = 4096 } } },
                } },
            }), deadline.Token);
            await using var session = new TurnInlayRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, CreateSessionOnStart = true,
                RestoreLatestAutosaveOnStart = false, PureMode = true, PreferredModel = new("native-fixture", "probe-model"),
            });
            await session.InitializeAsync(deadline.Token);
            await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready && session.BackgroundActivities.Count(a => a.State == TurnInlayBackgroundActivityState.WaitingForQuestion) == 1,
                () => session.SubmitAsync("parent-one", deadline.Token), deadline.Token);
            await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready && session.BackgroundActivities.Count(a => a.State == TurnInlayBackgroundActivityState.WaitingForQuestion) == 2,
                () => session.SubmitAsync("parent-two", deadline.Token), deadline.Token);
            await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready && session.TranscriptBaseline.Regions.Count == 1,
                async () => await session.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Compact, deadline.Token), deadline.Token);
            var leases = new RecordingLeaseProvider();
            await using var attached = new TurnInlayRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, ExistingSessionId = session.SessionId,
                RestoreLatestAutosaveOnStart = false, PureMode = true,
            }, null, sidecarLeaseProvider: leases);
            await attached.InitializeAsync(deadline.Token);
            Assert.Equal(2, attached.BackgroundActivities.Count(a => a.State == TurnInlayBackgroundActivityState.WaitingForQuestion));
            var invocations = attached.ChildTaskLifecycles.ToArray(); // Live facts retire once archived invocations settle.
            Assert.Equal(2, invocations.Length);
            Assert.DoesNotContain(attached.Messages.SelectMany(message => message.Parts), part => part is TurnInlayToolMessagePart { ToolName: "task" });
            var first = Assert.IsType<TurnInlayQuestionRequest>(attached.RoutedPendingQuestion);
            await UntilAsync(attached, () => attached.RoutedPendingQuestion is { } next && next.RequestId != first.RequestId,
                () => attached.RespondToRoutedQuestionAsync(first, new(first.RequestId, [["Yes"]]), deadline.Token), deadline.Token);
            var second = attached.RoutedPendingQuestion!;
            Assert.NotEqual(first.SessionId, second.SessionId);
            await UntilAsync(attached, () => attached.Messages.Count(message => message.Metadata.BackgroundResult is not null) == 2,
                () => attached.RejectRoutedQuestionAsync(second, deadline.Token), deadline.Token);
            Assert.Equal(TurnInlaySessionState.Ready, attached.State);
            var notices = attached.Messages.Where(message => message.Metadata.BackgroundResult is not null).ToArray();
            Assert.All(notices, message => Assert.NotNull(message.Metadata.PendingInput));
            Assert.All(notices, message =>
            {
                var child = Assert.IsType<TurnInlaySessionReference>(message.Metadata.BackgroundResult?.ChildSession);
                Assert.Equal("general", child.Agent);
                Assert.Equal(attached.SessionId, child.ParentSessionId);
                Assert.Contains(child.SessionId, new[] { first.SessionId, second.SessionId });
                var invocation = Assert.Single(invocations.Where(task => task.ChildSession.SessionId == child.SessionId));
                Assert.Equal(invocation.SourceMessageId, child.SourceMessageId);
                Assert.Equal(invocation.ToolCallId, child.SourceToolCallId);
                var prompt = typeof(TurnInlayTaskOrigin).GetProperty("ChildTurnMessageId", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(child.TaskOrigin);
                Assert.Equal(prompt + "_completion", message.Id);
            });
            Assert.Contains(notices, message => message.Parts.OfType<TurnInlayTextMessagePart>().Any(part => part.Text.Contains("complete child body 😀\nsecond line", StringComparison.Ordinal)));
            var submit = attached.SubmitAsync("resume-parent", deadline.Token);
            await entered.Task.WaitAsync(deadline.Token);
            await UntilAsync(attached, () => notices.All(notice => attached.Messages.Single(message => message.Id == notice.Id).Metadata.PendingInput is null),
                () => Task.CompletedTask, deadline.Token);
            using var client = new HttpClient { BaseAddress = leases.Leases[0].Endpoint };
            TurnInlaySidecarConnectionSecurity.ApplyAuthorization(client, leases.Leases[0].Credentials);
            var transcript = (await client.GetFromJsonAsync<JsonObject>("/api/experimental/session/" + attached.SessionId + "/transcript", deadline.Token))!["data"]!;
            foreach (var notice in notices)
            {
                var delivered = Assert.Single(attached.Messages.Where(message => message.Id == notice.Id));
                Assert.Equal(notice.Metadata.BackgroundResult, delivered.Metadata.BackgroundResult);
                Assert.Equal(notice.Parts.OfType<TurnInlayTextMessagePart>().Single().Text, delivered.Parts.OfType<TurnInlayTextMessagePart>().Single().Text);
                var native = transcript["current"]!.AsArray().Select(entry => entry!["message"]!).Single(message => message["id"]!.ToString() == notice.Id);
                Assert.Equal("General", native["metadata"]!["agent"]!.ToString());
                Assert.Equal("general", native["metadata"]!["experimental"]!["subagent"]!["agent"]!.ToString());
            }
            release.TrySetResult();
            await submit;
            await UntilAsync(attached, () => attached.State == TurnInlaySessionState.Ready, () => Task.CompletedTask, deadline.Token);
        }
        finally { release.TrySetResult(); Directory.Delete(root, true); }
    }
}
