using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Testing;

namespace OpenCodeAvalonia.ZellijSampleHost.Tests;

public sealed partial class ZellijSampleHostTests
{
    [Fact]
    public void StructuredDraftStoreRoundTripsTwoPanesAndSharedHistoryAndPreservesPreviousFileOnFailure()
    {
        using var directory = TemporaryDirectory.Create();
        var path = Path.Combine(directory.Path, "rich-state.json");
        var body = Convert.ToBase64String(new byte[1024 * 1024]);
        var draft = new OpenCodeEditablePrompt("😀 @same", [
            new OpenCodePromptFilePart("data:application/pdf;base64," + body, "application/pdf", "fixture.pdf") { SourceUri = "file:///fixture.pdf" },
            new OpenCodePromptSkillPart("skill-a", new("@same", 3, 8)),
            new OpenCodePromptAgentMentionPart("agent-a"),
        ]);
        var other = draft with { Parts = [new OpenCodePromptSkillPart("skill-b", new("@same", 3, 8))] };
        var state = new ZellijSampleShellState(1, "tab", "tab", false, 2, [
            new("tab", "Fixture", directory.Path, null, 3, new Dictionary<string, string>(), [
                new("one", "One", null, null) { PromptDraft = draft },
                new("two", "Two", null, null) { PromptDraft = other },
            ]),
        ]) { PromptHistory = [draft, other] };
        ZellijSampleShellStateStore.Save(path, state);
        var settings = new ZellijSampleHostSettings(directory.Path, path, RecoverShellState: true);
        var restored = ZellijSampleShellStateStore.PrepareStartup(settings);
        Assert.NotNull(restored.State);
        Assert.True(OpenCodeEditablePrompts.Equal(draft, restored.State!.Tabs[0].Panes[0].PromptDraft));
        Assert.True(OpenCodeEditablePrompts.Equal(other, restored.State.Tabs[0].Panes[1].PromptDraft));
        Assert.True(OpenCodeEditablePrompts.Equal(draft, restored.State.PromptHistory[0]));
        Assert.True(OpenCodeEditablePrompts.Equal(other, restored.State.PromptHistory[1]));
        var original = File.ReadAllBytes(path);
        try
        {
            ZellijSampleShellStateStore.FaultInjectorForTesting = point =>
            {
                if (point == ZellijSampleShellStateStoreFaultPoint.BeforeReplaceExistingTarget)
                    throw new IOException("Fixture save failure");
            };
            Assert.Throws<IOException>(() => ZellijSampleShellStateStore.Save(path, state with { PromptHistory = [] }));
            Assert.Equal(original, File.ReadAllBytes(path));
        }
        finally { ZellijSampleShellStateStore.FaultInjectorForTesting = null; }
    }

    [Theory]
    [InlineData("{\"text\":null,\"parts\":[]}")]
    [InlineData("{\"text\":\"x\",\"parts\":null}")]
    [InlineData("{\"text\":\"x\",\"parts\":[null]}")]
    [InlineData("{\"text\":\"x\",\"parts\":[{\"type\":\"skill\",\"id\":\"skill\",\"mention\":{\"text\":\"x\",\"start\":0,\"end\":2}}]}")]
    public void InvalidStructuredDraftUsesExistingRecoveryPolicy(string draft)
    {
        using var directory = TemporaryDirectory.Create();
        var path = Path.Combine(directory.Path, "invalid-rich-state.json");
        File.WriteAllText(path, $$"""
            {"schemaVersion":1,"activeTabId":"tab","workspaceHeadersOnLeft":false,"nextWorkspaceOrdinal":2,
             "tabs":[{"id":"tab","title":"Fixture","workspacePath":{{System.Text.Json.JsonSerializer.Serialize(directory.Path)}},
               "nextPaneOrdinal":2,"selectedStackedPaneIds":{},"panes":[{"id":"one","title":"One","promptDraft":{{draft}}}]}]}
            """);
        var result = ZellijSampleShellStateStore.PrepareStartup(new(directory.Path, path, RecoverShellState: true));
        Assert.Null(result.State);
        Assert.NotNull(result.NoticeMessage);
    }
}
