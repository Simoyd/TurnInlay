using TurnInlay.Core;
using TurnInlay.Testing;
using TurnInlay.Controls;
using System.Reflection;

namespace TurnInlay.ZellijSampleHost.Tests;

public sealed partial class ZellijSampleHostTests
{
    [Fact]
    public void OldTextDraftImportsOnceAndRichStateHonorsNoStateAndReset()
    {
        using var directory = TemporaryDirectory.Create();
        var path = Path.Combine(directory.Path, "custom.json");
        File.WriteAllText(path, $$"""
            {"schemaVersion":1,"activeTabId":"tab","workspaceHeadersOnLeft":false,"nextWorkspaceOrdinal":2,
             "tabs":[{"id":"tab","title":"Fixture","workspacePath":{{System.Text.Json.JsonSerializer.Serialize(directory.Path)}},
               "nextPaneOrdinal":2,"selectedStackedPaneIds":{},"panes":[{"id":"one","title":"One","promptDraftText":"  old 😀 draft  "}]}]}
            """);
        var settings = new ZellijSampleHostSettings(directory.Path, path, RecoverShellState: true);
        var imported = ZellijSampleShellStateStore.PrepareStartup(settings).State!;
        Assert.Equal("  old 😀 draft  ", imported.Tabs[0].Panes[0].PromptDraft!.Text);
        Assert.Empty(imported.Tabs[0].Panes[0].PromptDraft!.Parts);
        ZellijSampleShellStateStore.Save(path, imported with { PromptHistory = [RichHostDraft()] });
        Assert.DoesNotContain("promptDraftText", File.ReadAllText(path));
        var bytes = File.ReadAllBytes(path);
        Assert.Null(ZellijSampleShellStateStore.PrepareStartup(settings with { ShellStateEnabled = false, ResetShellState = true }).State);
        Assert.Equal(bytes, File.ReadAllBytes(path));
        Assert.Null(ZellijSampleShellStateStore.PrepareStartup(settings with { ResetShellState = true }).State);
        Assert.False(File.Exists(path));
        Assert.Contains(Directory.EnumerateFiles(directory.Path, "*", SearchOption.AllDirectories), candidate => File.ReadAllBytes(candidate).SequenceEqual(bytes));
    }

    private static TurnInlayEditablePrompt RichHostDraft(string text = "😀 @same") => new(text, [
        new TurnInlayPromptSkillPart("exact-skill", new("@same", 3, 8)),
        new TurnInlayPromptFilePart("data:application/pdf;base64," + Convert.ToBase64String(new byte[1024 * 1024]), "application/pdf", "fixture.pdf")
        { SourceUri = "file:///fixture/original.pdf", IsHostLocal = true },
    ]);

    private static Task SubmitHostComposerAsync(AgentSessionView control) => (Task)typeof(AgentSessionView)
        .GetMethod("SubmitComposerDraftAsync", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(control, null)!;

    [Fact]
    public async Task LivePaneRichHistorySharesFullPayloadDedupEvictionAndRestart()
    {
        using var workspace = TemporaryDirectory.Create();
        using var directory = TemporaryDirectory.Create();
        var path = Path.Combine(directory.Path, "shared-rich.json");
        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new(workspace.Path, path));
            window.PromptDraftPollIntervalForTesting = TimeSpan.FromHours(1);
            StubSeededPaneLifecycle(window);
            var panes = window.Tabs[0].Panes.Take(2).ToArray();
            foreach (var pane in panes) pane.Control.Session = new ZellijTestSession("ses-" + pane.Id);
            var rich = RichHostDraft();
            async Task Send(int index, TurnInlayEditablePrompt draft)
            {
                panes[index].Control.SetDraft(draft);
                await SubmitHostComposerAsync(panes[index].Control);
                var sent = Assert.IsType<ZellijTestSession>(panes[index].Control.Session).LastPromptSubmission!;
                Assert.True(TurnInlayEditablePrompts.Equal(draft, new(sent.Text, sent.Parts)));
            }
            await Send(0, rich); await Send(1, rich);
            Assert.Single(panes[0].Control.GetPromptHistory());
            var changed = rich with { Parts = [new TurnInlayPromptSkillPart("distinct-id", new("@same", 3, 8)), rich.Parts[1]] };
            await Send(1, changed);
            Assert.Equal(2, panes[0].Control.GetPromptHistory().Count);
            Assert.True(TurnInlayEditablePrompts.Equal(changed, panes[0].Control.GetPromptHistory()[1]));
            for (var i = 0; i < 49; i++) await Send(i % 2, new("history " + i, []));
            Assert.Equal(50, panes[0].Control.GetPromptHistory().Count);
            Assert.True(TurnInlayEditablePrompts.Equal(changed, panes[0].Control.GetPromptHistory()[0]));
            Assert.Equal(panes[0].Control.GetPromptHistory(), panes[1].Control.GetPromptHistory());
            panes[0].Control.SetDraft(rich); panes[1].Control.SetDraft(changed);
            window.ToggleWorkspaceHeaderPlacement();
            await window.FlushShellStateAutosaveForTestingAsync();
            var before = window.ShellStateSaveAttemptCountForTesting;
            for (var i = 0; i < 5; i++) window.PollPromptDraftPersistenceForTesting();
            await window.FlushShellStateAutosaveForTestingAsync();
            Assert.Equal(before, window.ShellStateSaveAttemptCountForTesting);
            Assert.Same(rich, panes[0].Control.GetDraft());
            Assert.Same(rich, panes[0].PromptDraft);
            var saved = await ReadShellStateAsync(path);
            Assert.Equal(50, saved.PromptHistory.Count);
            Assert.True(TurnInlayEditablePrompts.Equal(rich, saved.Tabs[0].Panes[0].PromptDraft));
            Assert.True(TurnInlayEditablePrompts.Equal(changed, saved.Tabs[0].Panes[1].PromptDraft));
            await CloseShownWindowAndDrainAsync(window);
            var reopened = new MainWindow(new(workspace.Path, path, RecoverShellState: true));
            StubSeededPaneLifecycle(reopened);
            Assert.True(TurnInlayEditablePrompts.Equal(rich, reopened.Tabs[0].Panes[0].Control.GetDraft()));
            Assert.True(TurnInlayEditablePrompts.Equal(changed, reopened.Tabs[0].Panes[1].Control.GetDraft()));
            Assert.Equal(50, reopened.Tabs[0].Panes[1].Control.GetPromptHistory().Count);
            Assert.Equal(saved.WorkspaceHeadersOnLeft, reopened.WorkspaceHeadersOnLeft);
            await CloseShownWindowAndDrainAsync(reopened);
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RealControlRetirementAndFailedShutdownCannotAutosaveOverRichDraft(bool ownDisposalFails)
    {
        using var workspace = TemporaryDirectory.Create();
        using var directory = TemporaryDirectory.Create();
        var path = Path.Combine(directory.Path, "failed-close-rich.json");
        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new(workspace.Path, path));
            window.PromptDraftPollIntervalForTesting = TimeSpan.FromHours(1);
            StubSeededPaneLifecycle(window);
            var pane = window.Tabs[0].Panes[0];
            var other = window.Tabs[0].Panes[1];
            pane.Control.RuntimeConfiguration = new() { WorkspacePath = workspace.Path };
            var session = new ZellijTestSession("ses-owned")
            { DisposeException = ownDisposalFails ? new IOException("fixture disposal failure") : null };
            SetControlStartSessionFactoryForTesting(pane.Control, (_, _, _, _) => Task.FromResult<ITurnInlaySession>(session));
            await pane.Control.StartAsync();
            pane.IsStarted = true;
            pane.ShutdownControlAsync = (control, token) => control.ShutdownAsync(token);
            var rich = RichHostDraft(); pane.Control.SetDraft(rich);
            other.Control.SetDraft(rich with { Text = "😀 @same other" });
            if (!ownDisposalFails)
            {
                other.IsStarted = true;
                other.ShutdownControlAsync = (_, _) => throw new IOException("fixture other pane failure");
            }
            window.ToggleWorkspaceHeaderPlacement(); await window.FlushShellStateAutosaveForTestingAsync();
            await Assert.ThrowsAsync<AggregateException>(() => window.ShutdownStartedPanesAsync(CancellationToken.None));
            Assert.Null(pane.Control.ActiveSessionId);
            Assert.True(TurnInlayEditablePrompts.Equal(rich, pane.Control.GetDraft()));
            window.PollPromptDraftPersistenceForTesting();
            window.ToggleWorkspaceHeaderPlacement(); await window.FlushShellStateAutosaveForTestingAsync();
            var saved = await ReadShellStateAsync(path);
            Assert.True(TurnInlayEditablePrompts.Equal(rich, saved.Tabs[0].Panes[0].PromptDraft));
            Assert.True(TurnInlayEditablePrompts.Equal(other.Control.GetDraft(), saved.Tabs[0].Panes[1].PromptDraft));
            session.DisposeException = null;
            pane.IsStarted = false; other.IsStarted = false;
            await CloseShownWindowAndDrainAsync(window);
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RichDraftSurvivesStartupFailureOrCancellationAndWorkspaceReset(bool cancel)
    {
        using var workspace = TemporaryDirectory.Create();
        using var next = TemporaryDirectory.Create();
        using var directory = TemporaryDirectory.Create();
        var path = Path.Combine(directory.Path, "startup-rich.json");
        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new(workspace.Path, path));
            StubSeededPaneLifecycle(window);
            var pane = window.Tabs[0].Panes[0];
            var rich = RichHostDraft(); pane.Control.SetDraft(rich);
            using var cancellation = new CancellationTokenSource();
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            SetControlStartSessionFactoryForTesting(pane.Control, async (_, _, _, token) =>
            {
                entered.TrySetResult();
                if (cancel) await Task.Delay(Timeout.Infinite, token);
                throw new IOException("fixture startup failure");
            });
            pane.Control.RuntimeConfiguration = new() { WorkspacePath = workspace.Path };
            var start = pane.Control.StartAsync(cancellation.Token);
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(2));
            if (cancel)
            {
                cancellation.Cancel();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => start);
            }
            else await Assert.ThrowsAsync<IOException>(() => start);
            Assert.Same(rich, pane.Control.GetDraft());
            pane.ResetControlAsync = (control, _) => control.ResetAsync();
            Assert.True(await window.ChangePaneWorkspaceAsync(pane, ZellijSampleWorkspaceReference.Local(next.Path)));
            Assert.True(TurnInlayEditablePrompts.Equal(rich, pane.Control.GetDraft()));
            await window.FlushShellStateAutosaveForTestingAsync();
            var saved = await ReadShellStateAsync(path);
            Assert.True(TurnInlayEditablePrompts.Equal(rich, saved.Tabs[0].Panes[0].PromptDraft));
            await CloseShownWindowAndDrainAsync(window);
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ForkNavigationSeedsOnlyDestinationAndFullForkStartsEmpty(bool selected)
    {
        using var workspace = TemporaryDirectory.Create();
        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new(workspace.Path));
            StubSeededPaneLifecycle(window);
            var source = window.Tabs[0].Panes[0];
            source.Control.Session = new ZellijTestSession("ses-source");
            var draft = RichHostDraft(); source.Control.SetDraft(draft);
            var seed = selected ? draft with { Text = "😀 @same restored" } : null;
            RaiseSessionNavigationRequested(source.Control, new("ses-fork-seed", null, "Fork", null, null, null, null, null), "Fork", seed);
            var destination = window.ActiveTab.Panes.Single(pane => pane.RestoredSessionId == "ses-fork-seed");
            StubPaneLifecycle(destination);
            await WaitUntilAsync(() => destination.IsStarted);
            Assert.True(TurnInlayEditablePrompts.Equal(draft, source.Control.GetDraft()));
            Assert.True(TurnInlayEditablePrompts.Equal(seed ?? TurnInlayEditablePrompt.Empty, destination.Control.GetDraft()));
            Assert.Equal(AgentSessionViewInteractionMode.Interactive, destination.Control.InteractionMode);
            await CloseShownWindowAndDrainAsync(window);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public void StructuredDraftStoreRoundTripsTwoPanesAndSharedHistoryAndPreservesPreviousFileOnFailure()
    {
        using var directory = TemporaryDirectory.Create();
        var path = Path.Combine(directory.Path, "rich-state.json");
        var body = Convert.ToBase64String(new byte[1024 * 1024]);
        var draft = new TurnInlayEditablePrompt("😀 @same", [
            new TurnInlayPromptFilePart("data:application/pdf;base64," + body, "application/pdf", "fixture.pdf") { SourceUri = "file:///fixture.pdf" },
            new TurnInlayPromptSkillPart("skill-a", new("@same", 3, 8)),
            new TurnInlayPromptAgentMentionPart("agent-a"),
        ]);
        var other = draft with { Parts = [new TurnInlayPromptSkillPart("skill-b", new("@same", 3, 8))] };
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
        Assert.True(TurnInlayEditablePrompts.Equal(draft, restored.State!.Tabs[0].Panes[0].PromptDraft));
        Assert.True(TurnInlayEditablePrompts.Equal(other, restored.State.Tabs[0].Panes[1].PromptDraft));
        Assert.True(TurnInlayEditablePrompts.Equal(draft, restored.State.PromptHistory[0]));
        Assert.True(TurnInlayEditablePrompts.Equal(other, restored.State.PromptHistory[1]));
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
