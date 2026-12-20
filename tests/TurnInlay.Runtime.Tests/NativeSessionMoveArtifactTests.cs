using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TurnInlay.Runtime.Tests;

public sealed partial class NativeArtifactTests
{
    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task NativeArtifactAgentMovesReturnReopenAndNewKeepPaneRoot()
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "turninlay-session-moves-" + Guid.NewGuid().ToString("N"));
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var first = Directory.CreateDirectory(Path.Combine(root, "worktree-one")).FullName;
        var second = Directory.CreateDirectory(Path.Combine(root, "worktree-two")).FullName;
        var profile = Directory.CreateDirectory(Path.Combine(root, "profile")).FullName;
        var storage = Path.Combine(root, "references");
        await using var provider = new ScriptedNativeProvider();
        var destinations = new Dictionary<string, string>
        {
            ["move to first task"] = first, ["return to pane root"] = workspace, ["move to second task"] = second,
        };
        provider.Reply = body =>
        {
            if (body.ToJsonString().Contains("Reply with only the title.", StringComparison.Ordinal)) return (null, null, null);
            var last = body["messages"]!.AsArray().Last()!;
            return last["role"]!.ToString() == "user" && destinations.TryGetValue(last["content"]!.ToString(), out var destination)
                ? (null, "execute", new { code = "return await tools.opencode.session.move({directory:" + JsonSerializer.Serialize(destination) + "});" })
                : ("native move fixture reply", null, null);
        };
        try
        {
            foreach (var directory in new[] { workspace, first, second })
                await File.WriteAllTextAsync(Path.Combine(directory, Path.GetFileName(directory) + "-only.txt"), "fixture", deadline.Token);
            Directory.CreateDirectory(Path.Combine(profile, "config"));
            await File.WriteAllTextAsync(Path.Combine(profile, "config", "opencode.json"), JsonSerializer.Serialize(new
            {
                model = "native-fixture/probe-model",
                providers = new Dictionary<string, object> { ["native-fixture"] = new
                {
                    name = "Native fixture", package = "@opencode/ai/providers/openai-compatible",
                    settings = new { apiKey = "fixture-only", baseURL = provider.Url + "v1" },
                    models = new Dictionary<string, object> { ["probe-model"] = new { name = "Probe", limit = new { context = 64000, output = 4096 } } },
                } },
            }), deadline.Token);
            var leases = new RecordingLeaseProvider();
            TurnInlayRuntimeConfiguration Configuration(bool restore) => new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, CreateSessionOnStart = false,
                RestoreLatestAutosaveOnStart = restore, PureMode = true, PreferredModel = new("native-fixture", "probe-model"),
            };
            await using var sibling = new TurnInlayRuntimeSession(Configuration(false), null, sidecarLeaseProvider: leases);
            await sibling.InitializeAsync(deadline.Token);
            var processCount = TurnInlaySharedSidecarLeaseManager.Shared.StartedProcessCount;
            await using var session = new TurnInlayRuntimeSession(Configuration(false), null, storage, new() { Enabled = true, AutosaveEnabled = true }, leases);
            await session.InitializeAsync(deadline.Token);
            Assert.Equal(workspace, session.ExecutionDirectory);
            string? originalId = null;
            foreach (var (prompt, destination) in destinations)
            {
                var replies = Texts(session.Messages).Count(text => text == "native move fixture reply");
                await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready
                        && Texts(session.Messages).Count(text => text == "native move fixture reply") > replies,
                    () => session.SubmitAsync(prompt, deadline.Token), deadline.Token);
                originalId ??= session.SessionId;
                Assert.Equal(originalId, session.SessionId);
                Assert.Equal(destination, ((ITurnInlaySession)session).ExecutionDirectory);
                Assert.Equal(destination, (await session.GetSessionAsync(originalId, deadline.Token))!.WorkspacePath);
                Assert.Contains(await session.SearchFilesAsync("-only.txt", cancellationToken: deadline.Token),
                    file => file.Path.EndsWith(Path.GetFileName(destination) + "-only.txt", StringComparison.Ordinal));
                Assert.Equal(workspace, (await session.ExportSnapshotAsync(deadline.Token)).WorkspacePath);
                Assert.Empty(sibling.Messages);
                Assert.Empty(sibling.SessionId);
                Assert.Equal(workspace, sibling.ExecutionDirectory);
                if (destination == workspace) Directory.Delete(first, true); // Completed task can be removed after returning.
            }
            var referencePath = Assert.Single(Directory.GetFiles(storage, "*.json", SearchOption.AllDirectories));
            Assert.DoesNotContain("native move fixture reply", await File.ReadAllTextAsync(referencePath, deadline.Token));
            await session.DisposeAsync();

            await using var restored = new TurnInlayRuntimeSession(Configuration(true), null, storage, new() { Enabled = true, AutosaveEnabled = true }, leases);
            await restored.InitializeAsync(deadline.Token);
            Assert.Equal(originalId, restored.SessionId);
            Assert.Equal(second, restored.ExecutionDirectory);
            Assert.Equal(second, (await restored.GetSessionAsync(originalId!, deadline.Token))!.WorkspacePath);
            var previousReplies = Texts(restored.Messages).Count(text => text == "native move fixture reply");
            await UntilAsync(restored, () => restored.State == TurnInlaySessionState.Ready
                    && Texts(restored.Messages).Count(text => text == "native move fixture reply") > previousReplies,
                () => restored.SubmitAsync("continue after reopening", deadline.Token), deadline.Token);

            // This is the lifecycle operation invoked by the control's /new command.
            await restored.StartNewConversationAsync(deadline.Token);
            Assert.Empty(restored.SessionId);
            Assert.Equal(workspace, restored.ExecutionDirectory);
            Assert.False(File.Exists(referencePath));
            Assert.Contains(await restored.SearchFilesAsync("workspace-only", cancellationToken: deadline.Token), file => file.Path.EndsWith("workspace-only.txt", StringComparison.Ordinal));
            await UntilAsync(restored, () => restored.State == TurnInlaySessionState.Ready && Texts(restored.Messages).Contains("native move fixture reply"),
                () => restored.SubmitAsync("fresh conversation at pane root", deadline.Token), deadline.Token);
            Assert.NotEqual(originalId, restored.SessionId);
            Assert.Equal(workspace, (await restored.GetSessionAsync(restored.SessionId, deadline.Token))!.WorkspacePath);
            Assert.Equal(second, (await restored.GetSessionAsync(originalId!, deadline.Token))!.WorkspacePath);
            Assert.Equal(processCount, TurnInlaySharedSidecarLeaseManager.Shared.StartedProcessCount);
        }
        finally { Directory.Delete(root, true); }
    }

    private static async Task MoveNativeSessionAsync(TurnInlayRuntimeSession session, HttpClient client, string directory, CancellationToken token)
    {
        var before = session.ExportDiagnosticSnapshot().Events.LastOrDefault()?.Sequence ?? 0;
        await UntilAsync(session, () => session.ExportDiagnosticSnapshot().Events.Any(e => e.Sequence > before && e.EventType == "session.moved"), async () =>
        {
            using var response = await client.PostAsJsonAsync($"/api/session/{session.SessionId}/move", new { directory }, token);
            Assert.True(response.IsSuccessStatusCode, $"Native move failed ({(int)response.StatusCode}).");
        }, token);
        Assert.Equal(directory, (await session.GetSessionAsync(session.SessionId, token))!.WorkspacePath);
    }
}
