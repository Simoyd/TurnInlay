using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed partial class NativeArtifactTests
{
    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task NativeArtifactPublicSelectedActionsRestoreRichSourceAndReconcileRedoAndCommit()
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "oca-selected-prompt-" + Guid.NewGuid().ToString("N"));
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var profile = Directory.CreateDirectory(Path.Combine(root, "profile")).FullName;
        await using var provider = new ScriptedNativeProvider();
        try
        {
            await WriteHistoryProviderAsync(profile, provider, deadline.Token);
            var leases = new RecordingLeaseProvider();
            await using var bootstrap = new OpenCodeRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile,
                RestoreLatestAutosaveOnStart = false, PureMode = true,
            }, null, sidecarLeaseProvider: leases);
            await bootstrap.InitializeAsync(deadline.Token);
            using var client = PolicyClient(leases);
            var info = NativeWire.Info(); info["id"] = OpenCodeRuntimeSession.CreateId("ses_");
            info["location"]!["directory"] = workspace;
            var source = NativeWire.Json("""
                {"id":"msg_retained_prompt","type":"user","text":"😀 @same @same","time":{"created":1},
                 "files":[{"mime":"text/plain","name":"original.txt","data":"Y2FwdHVyZWQ=","source":{"type":"uri","uri":"file:///fixture/original.txt?start=2&end=4"}},
                          {"mime":"text/plain","name":"inline.txt","data":"aW5saW5l","source":{"type":"inline"}}],
                 "agents":[{"name":"build","mention":{"text":"@same","start":3,"end":8}}],
                 "skills":[{"id":"retained-skill","name":"same","mention":{"text":"@same","start":9,"end":14}}]}
                """);
            using var imported = await client.PostAsJsonAsync("/api/experimental/session/import", new JsonObject
            {
                ["info"] = info, ["location"] = new JsonObject { ["directory"] = workspace },
                ["messages"] = new JsonArray(source, NativeHistoryTests.Summary("msg_retained_summary")),
            }, deadline.Token);
            imported.EnsureSuccessStatusCode();
            var id = (await imported.Content.ReadFromJsonAsync<JsonObject>(deadline.Token))!["data"]!["id"]!.GetValue<string>();
            await using var session = new OpenCodeRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, ExistingSessionId = id,
                RestoreLatestAutosaveOnStart = false, PureMode = true, PreferredModel = new("native-fixture", "probe-model"),
            });
            await session.InitializeAsync(deadline.Token);
            Assert.Equal(OpenCodeRuntimeAcquisitionKind.BuiltInCurrentRid, session.AcquisitionKind);
            session.AttachTranscriptPresentation(this);
            await session.SelectCompactionRegionAsync(Assert.Single(session.TranscriptBaseline.Regions), deadline.Token);
            Assert.Contains(session.SelectedCompactionRegion.Messages, message => message.Id == "msg_retained_prompt");
            var invocation = new OpenCodeRuntimeActionInvocation(OpenCodeRuntimeActionKind.Fork)
            { SourceSessionId = id, SourceMessageId = "msg_retained_prompt" };
            var fork = await session.ExecuteRuntimeActionAsync(invocation, deadline.Token);
            Assert.NotEqual(id, fork.SessionReference!.SessionId);
            var forkInfo = await client.GetFromJsonAsync<JsonObject>("/api/session/" + fork.SessionReference.SessionId, deadline.Token);
            Assert.Equal(id, forkInfo!["data"]!["fork"]!["sessionID"]!.GetValue<string>());
            Assert.Equal("msg_retained_prompt", forkInfo["data"]!["fork"]!["boundary"]!["messageID"]!.GetValue<string>());
            Assert.Equal("before", forkInfo["data"]!["fork"]!["boundary"]!["type"]!.GetValue<string>());
            var seed = Assert.IsType<OpenCodeEditablePrompt>(fork.RestoredPrompt);
            Assert.Equal("😀 @same @same", seed.Text);
            Assert.Equal("file:///fixture/original.txt?start=2&end=4", Assert.IsType<OpenCodePromptFilePart>(seed.Parts[0]).Url);
            Assert.Equal("data:text/plain;base64,aW5saW5l", Assert.IsType<OpenCodePromptFilePart>(seed.Parts[1]).Url);
            Assert.Equal(new OpenCodePromptAgentMentionPart("build", new("@same", 3, 8)), seed.Parts[2]);
            Assert.Equal(new OpenCodePromptSkillPart("retained-skill", new("@same", 9, 14)), seed.Parts[3]);
            var full = await session.ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Fork, deadline.Token);
            Assert.Null(full.RestoredPrompt);
            Assert.Contains(session.SelectedCompactionRegion.Messages, message => message.Id == "msg_retained_prompt");
            OpenCodeRuntimeActionResult? undo = null;
            await UntilAsync(session, () => session.TranscriptBaseline.Regions.Count == 0,
                async () => undo = await session.ExecuteRuntimeActionAsync(invocation with { Kind = OpenCodeRuntimeActionKind.Undo }, deadline.Token), deadline.Token);
            Assert.True(OpenCodeEditablePrompts.Equal(seed, undo!.RestoredPrompt));
            Assert.Empty(session.SelectedCompactionRegion.Messages);
            await Assert.ThrowsAsync<InvalidOperationException>(() => session.ExecuteRuntimeActionAsync(invocation, deadline.Token));
            await UntilAsync(session, () => session.TranscriptBaseline.Regions.Count == 1,
                () => session.ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Redo, deadline.Token), deadline.Token);
            await session.SelectCompactionRegionAsync(Assert.Single(session.TranscriptBaseline.Regions), deadline.Token);
            Assert.Contains(session.SelectedCompactionRegion.Messages, message => message.Id == "msg_retained_prompt");
            await session.ExecuteRuntimeActionAsync(invocation with { Kind = OpenCodeRuntimeActionKind.Undo }, deadline.Token);
            await UntilAsync(session, () => session.State == OpenCodeSessionState.Ready && Texts(session.Messages).Contains("native fixture reply"),
                () => session.SubmitAsync(new OpenCodePromptSubmission("replacement after selected undo", []) { Model = new("native-fixture", "probe-model") }, deadline.Token), deadline.Token);
            Assert.Empty(session.TranscriptBaseline.Regions);
            Assert.Empty(session.SelectedCompactionRegion.Messages);
            await Assert.ThrowsAsync<InvalidOperationException>(() => session.ExecuteRuntimeActionAsync(invocation, deadline.Token));
            await Assert.ThrowsAsync<InvalidOperationException>(() => session.ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Redo, deadline.Token));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task NativeArtifactUnavailableSkillRejectsBeforeProviderAdmission()
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "oca-unavailable-skill-" + Guid.NewGuid().ToString("N"));
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var profile = Directory.CreateDirectory(Path.Combine(root, "profile")).FullName;
        await using var provider = new ScriptedNativeProvider();
        try
        {
            await WriteHistoryProviderAsync(profile, provider, deadline.Token);
            await using var session = new OpenCodeRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, CreateSessionOnStart = true,
                RestoreLatestAutosaveOnStart = false, PureMode = true, PreferredModel = new("native-fixture", "probe-model"),
            });
            await session.InitializeAsync(deadline.Token);
            var error = await Assert.ThrowsAsync<HttpRequestException>(() => session.SubmitAsync(new OpenCodePromptSubmission("", [])
            { Parts = [new OpenCodePromptSkillPart("unavailable-exact-id")] }, deadline.Token));
            Assert.NotNull(error.StatusCode);
            Assert.Empty(session.PendingInputs);
            Assert.Empty(session.Messages.Where(message => message.Role == OpenCodeMessageRole.User));
            Assert.Empty(provider.Bodies);
            // Already-editable capture is authoritative even after its original changes/disappears.
            var original = Path.Combine(workspace, "captured.txt");
            await File.WriteAllTextAsync(original, "captured bytes", deadline.Token);
            var captured = new OpenCodePromptFilePart("data:text/plain;base64," + Convert.ToBase64String(await File.ReadAllBytesAsync(original, deadline.Token)), "text/plain", "captured.txt")
            { SourceUri = new Uri(original).AbsoluteUri, IsHostLocal = true };
            await File.WriteAllTextAsync(original, "changed bytes", deadline.Token);
            File.Delete(original);
            await UntilAsync(session, () => session.State == OpenCodeSessionState.Ready && Texts(session.Messages).Contains("native fixture reply"),
                () => session.SubmitAsync(new OpenCodePromptSubmission("", []) { Parts = [captured] }, deadline.Token), deadline.Token);
            var user = Assert.Single(session.Messages.Where(message => message.Role == OpenCodeMessageRole.User));
            var file = Assert.Single(user.Parts.OfType<OpenCodeFileMessagePart>());
            Assert.Equal(captured.SourceUri, file.RetainedFile!.SourceUri);
            Assert.Equal(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("captured bytes")), file.RetainedFile.Base64);
        }
        finally { Directory.Delete(root, true); }
    }
}
