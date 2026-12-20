using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using TurnInlay.Core;

namespace TurnInlay.Controls.Tests;

public sealed partial class AgentSessionViewTests
{
    [Fact]
    public void WorkingRegionsAbsorbNoticesAndSupersededFinalsWithoutLosingSourceIdentity()
    {
        var prompt = WorkingRow("prompt", TurnInlayMessageRole.User);
        var work = WorkingRow("work", kind: TurnInlayTranscriptSemanticRowKind.Working);
        var instructions = WorkingRow("instructions", TurnInlayMessageRole.System,
            metadata: new(null, null) { Notice = new(TurnInlayNativeNoticeKind.InstructionLoad, "Loaded instructions") });
        var first = WorkingRow("first", kind: TurnInlayTranscriptSemanticRowKind.Final);
        var result = WorkingRow("result", TurnInlayMessageRole.System,
            metadata: new(null, null) { BackgroundResult = new(TurnInlayBackgroundActivityKind.Shell, "Build", TurnInlayBackgroundOutcome.Completed) });
        var continuation = WorkingRow("continuation", kind: TurnInlayTranscriptSemanticRowKind.Working);
        var last = WorkingRow("last", kind: TurnInlayTranscriptSemanticRowKind.Final);
        TurnInlayTranscriptSemanticRow[] rows = [prompt, work, instructions, first, result, continuation, last];

        var projected = TurnInlayTranscriptProjection.ProjectSemanticTranscriptRows(rows);

        Assert.Equal(3, projected.Count);
        Assert.Equal(prompt.StableId, projected[0].Id);
        Assert.Equal(last.StableId, projected[2].Id);
        var nested = Assert.IsType<TurnInlayWorkingSpanMessagePart>(Assert.Single(projected[1].Parts)).Messages;
        Assert.Equal(rows[1..^1].Select(row => row.Message), nested);
        Assert.Same(first.Message, nested[2]);
        Assert.Equal(TurnInlayMessageActionAvailability.Copy, nested[2].AvailableActions);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WorkingRegionsFoldUnfinishedOrFailedWorkOnlyWhenNextPromptArrives(bool failed)
    {
        var prompt = WorkingRow("prompt", TurnInlayMessageRole.User);
        var work = WorkingRow("work");
        var stopped = WorkingRow("stopped", TurnInlayMessageRole.System);
        if (failed) stopped = stopped with { Message = stopped.Message with
            { Metadata = new(null, null) { Failure = new("interrupted", "Execution interrupted.", true) } } };
        TurnInlayTranscriptSemanticRow[] current = [prompt, work, stopped];
        Assert.Equal(current.Select(row => row.StableId),
            TurnInlayTranscriptProjection.ProjectSemanticTranscriptRows(current).Select(message => message.Id));

        var next = WorkingRow("queued-prompt", TurnInlayMessageRole.User);
        next = next with { Message = next.Message with { Metadata = new(null, null)
            { PendingInput = new(next.StableId, TurnInlayPromptDelivery.Queue, TurnInlayPendingInputStatus.Queued, "user") } } };
        var projected = TurnInlayTranscriptProjection.ProjectSemanticTranscriptRows([.. current, next]);

        Assert.Equal(3, projected.Count);
        Assert.Equal(next.StableId, projected[2].Id);
        Assert.Equal(new[] { work.Message, stopped.Message },
            Assert.IsType<TurnInlayWorkingSpanMessagePart>(Assert.Single(projected[1].Parts)).Messages);
        Assert.NotNull(projected[2].Metadata.PendingInput);
    }

    [Fact]
    public void WorkingRegionsKeepLiveContinuationRawUntilItsFinalThenExtendSameGroup()
    {
        var prompt = WorkingRow("prompt", TurnInlayMessageRole.User);
        var work = WorkingRow("work", kind: TurnInlayTranscriptSemanticRowKind.Working);
        var first = WorkingRow("first", kind: TurnInlayTranscriptSemanticRowKind.Final);
        var result = WorkingRow("result", TurnInlayMessageRole.System);
        var live = WorkingRow("live");
        var before = TurnInlayTranscriptProjection.ProjectSemanticTranscriptRows([prompt, work, first, result, live]);
        Assert.Equal(5, before.Count);
        Assert.Equal(first.StableId, before[2].Id);
        Assert.Equal(live.StableId, before[4].Id);

        var after = TurnInlayTranscriptProjection.ProjectSemanticTranscriptRows(
            [prompt, work, first, result, live with { Kind = TurnInlayTranscriptSemanticRowKind.Final }]);

        Assert.Equal(3, after.Count);
        Assert.Equal(before[1].Id, after[1].Id);
        Assert.Equal(new[] { "work", "first", "result" },
            Assert.IsType<TurnInlayWorkingSpanMessagePart>(Assert.Single(after[1].Parts)).Messages.Select(message => message.Id));
        Assert.Equal(live.StableId, after[2].Id);
    }

    [Fact]
    public void WorkingRegionsNeverCrossCompactionAndCanStartAfterSummaryWithoutLoadedPrompt()
    {
        var prompt = WorkingRow("prompt", TurnInlayMessageRole.User);
        var work = WorkingRow("before");
        var summary = WorkingRow("summary", TurnInlayMessageRole.System);
        summary = summary with { Message = summary.Message with
            { Metadata = new(null, null) { IsSummaryMessage = true }, Parts = [new TurnInlayCompactionMessagePart(true, false)] } };
        var after = WorkingRow("after", kind: TurnInlayTranscriptSemanticRowKind.Working);
        var final = WorkingRow("final", kind: TurnInlayTranscriptSemanticRowKind.Final);
        var projected = TurnInlayTranscriptProjection.ProjectSemanticTranscriptRows([prompt, work, summary, after, final]);

        Assert.Equal(5, projected.Count);
        Assert.Equal("summary", projected[2].Id);
        Assert.Equal("before", Assert.Single(Assert.IsType<TurnInlayWorkingSpanMessagePart>(Assert.Single(projected[1].Parts)).Messages).Id);
        Assert.Equal("after", Assert.Single(Assert.IsType<TurnInlayWorkingSpanMessagePart>(Assert.Single(projected[3].Parts)).Messages).Id);
        Assert.NotEqual(projected[1].Id, projected[3].Id);
        Assert.Equal(projected.Skip(2).Select(message => message.Id),
            TurnInlayTranscriptProjection.ProjectSemanticTranscriptRows([summary, after, final]).Select(message => message.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WorkingRegionsKeepPassiveNoticesFromInvalidatingFinalButFoldFailedContinuation(bool failed)
    {
        var prompt = WorkingRow("prompt", TurnInlayMessageRole.User);
        var first = WorkingRow("first", kind: TurnInlayTranscriptSemanticRowKind.Final);
        var notice = WorkingRow("notice", TurnInlayMessageRole.System,
            metadata: new(null, null) { Failure = failed ? new("error", "Failed continuation", false) : null,
                Notice = failed ? null : new(TurnInlayNativeNoticeKind.AgentSwitch, "Agent changed") });
        var next = WorkingRow("next", TurnInlayMessageRole.User);
        var projected = TurnInlayTranscriptProjection.ProjectSemanticTranscriptRows([prompt, first, notice, next]);

        Assert.Equal(failed ? 3 : 4, projected.Count);
        Assert.Equal("next", projected[^1].Id);
        var nested = Assert.IsType<TurnInlayWorkingSpanMessagePart>(Assert.Single(projected[1].Parts)).Messages;
        Assert.Equal(failed ? new[] { "first", "notice" } : ["notice"], nested.Select(message => message.Id));
        if (!failed) Assert.Equal("first", projected[2].Id);
    }

    [Fact]
    public void WorkingRegionsDoNotTreatSyntheticContextOrPendingResultsAsHumanBoundaries()
    {
        var prompt = WorkingRow("prompt", TurnInlayMessageRole.User);
        var context = WorkingRow("context", TurnInlayMessageRole.User);
        context = context with { Message = context.Message with { Parts = [new TurnInlayTextMessagePart("Context")
            { Metadata = new Dictionary<string, string> { ["source"] = "host_visible_context" } }] } };
        var synthetic = WorkingRow("synthetic", TurnInlayMessageRole.User);
        synthetic = synthetic with { Message = synthetic.Message with { Parts = [new TurnInlayTextMessagePart("Synthetic input") { IsSynthetic = true }] } };
        var first = WorkingRow("first", kind: TurnInlayTranscriptSemanticRowKind.Final);
        var pending = WorkingRow("pending", TurnInlayMessageRole.System, metadata: new(null, null)
            { BackgroundResult = new(TurnInlayBackgroundActivityKind.Shell, "Build", TurnInlayBackgroundOutcome.Completed),
              PendingInput = new("pending", TurnInlayPromptDelivery.Steer, TurnInlayPendingInputStatus.Starting, "synthetic") });
        var next = WorkingRow("next", TurnInlayMessageRole.User);
        var projected = TurnInlayTranscriptProjection.ProjectSemanticTranscriptRows([prompt, context, synthetic, first, pending, next]);

        Assert.Equal(5, projected.Count);
        Assert.Equal(new[] { "context", "synthetic" },
            Assert.IsType<TurnInlayWorkingSpanMessagePart>(Assert.Single(projected[1].Parts)).Messages.Select(message => message.Id));
        Assert.Equal(new[] { "first", "pending", "next" }, projected.Skip(2).Select(message => message.Id));
        Assert.NotNull(projected[3].Metadata.PendingInput);
    }

    [Fact]
    public void WorkingRegionsDoNotReplaceUsefulAnswerWithEmptyFinal()
    {
        var prompt = WorkingRow("prompt", TurnInlayMessageRole.User);
        var answer = WorkingRow("answer", kind: TurnInlayTranscriptSemanticRowKind.Final);
        var empty = WorkingRow("empty", kind: TurnInlayTranscriptSemanticRowKind.Final);
        empty = empty with { Message = empty.Message with { Parts = [] } };
        var current = TurnInlayTranscriptProjection.ProjectSemanticTranscriptRows([prompt, answer, empty]);
        Assert.Equal(new[] { "prompt", "answer", "empty" }, current.Select(message => message.Id));
        var closed = TurnInlayTranscriptProjection.ProjectSemanticTranscriptRows([prompt, answer, empty, WorkingRow("next", TurnInlayMessageRole.User)]);
        Assert.Equal("answer", closed[2].Id);
        Assert.Equal("empty", Assert.Single(Assert.IsType<TurnInlayWorkingSpanMessagePart>(Assert.Single(closed[1].Parts)).Messages).Id);
    }

    [Fact]
    public async Task WorkingRegionsReplacementPreservesDisclosureCopyAndIndependentBackgroundActivity()
    {
        await _session.Dispatch(async () =>
        {
            var prompt = WorkingRow("prompt", TurnInlayMessageRole.User);
            var work = WorkingRow("work", kind: TurnInlayTranscriptSemanticRowKind.Working);
            var first = WorkingRow("first", kind: TurnInlayTranscriptSemanticRowKind.Final);
            var result = WorkingRow("result", TurnInlayMessageRole.System, metadata: new(null, null)
                { BackgroundResult = new(TurnInlayBackgroundActivityKind.Shell, "Build", TurnInlayBackgroundOutcome.Completed) });
            var last = WorkingRow("last");
            var session = FakeSession.CreateRich();
            session.BackgroundActivities = [new("job", TurnInlayBackgroundActivityKind.Image, "Still running", TurnInlayBackgroundActivityState.Running, null)];
            void Publish(params TurnInlayTranscriptSemanticRow[] rows)
            {
                session.Messages = rows.Select(row => row.Message).ToArray();
                session.TranscriptBaseline = new([]) { CurrentRows = rows };
                session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            }
            Publish(prompt, work, first);
            var control = new AgentSessionView { Session = session };
            var window = new Window { Width = 760, Height = 700, Content = control };
            try
            {
                window.Show(); await WaitForTranscriptAsync(control);
                var viewModel = (AgentSessionViewViewModel)control.DataContext!;
                var groupId = viewModel.Messages[1].Id;
                var toggle = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "WorkingDetailToggleButton" && button.IsEffectivelyVisible);
                toggle.Focus(); window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                await WaitForTranscriptAsync(control);
                Assert.True(viewModel.Messages[1].Blocks.Single().Working!.IsExpanded);

                Publish(prompt, work, first, result, last);
                await WaitForTranscriptAsync(control);
                Assert.Contains(viewModel.Messages, message => message.Id == first.StableId);
                Assert.Contains(viewModel.Messages, message => message.Id == last.StableId);

                Publish(prompt, work, first, result, last with { Kind = TurnInlayTranscriptSemanticRowKind.Final });
                await WaitForTranscriptAsync(control);
                Assert.Equal(new[] { "prompt", groupId, "last" }, viewModel.Messages.Select(message => message.Id));
                var working = viewModel.Messages[1].Blocks.Single().Working!;
                Assert.True(working.IsExpanded);
                Assert.Equal(new[] { "work", "first", "result" }, working.Messages.Select(message => message.Id));
                var oldAnswer = viewModel.GetMessage("first");
                var copy = window.GetVisualDescendants().OfType<Button>().Single(button => button.IsEffectivelyVisible
                    && ReferenceEquals(button.DataContext, oldAnswer) && AutomationProperties.GetName(button) == "Copy message");
                copy.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await WaitForLayoutAsync(2);
                Assert.Equal("first", await window.Clipboard!.TryGetTextAsync());
                Assert.Single(viewModel.BackgroundActivities);
                Assert.Contains("Still running", string.Join(" ", VisibleText(window)));
                Assert.Equal(1, viewModel.ExportTranscriptPresentationState()!.DetailExpansionStates.Count(state =>
                    state.DetailKey == working.ExpansionKey));
            }
            finally { window.Close(); await control.ResetAsync(); await session.DisposeAsync(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkingRegionsSelectedHistoryUsesSameGroupingAndKeepsCurrentSummaryOutside()
    {
        await _session.Dispatch(async () =>
        {
            var prompt = WorkingRow("prompt", TurnInlayMessageRole.User);
            var work = WorkingRow("work", kind: TurnInlayTranscriptSemanticRowKind.Working);
            var first = WorkingRow("first", kind: TurnInlayTranscriptSemanticRowKind.Final);
            var notice = WorkingRow("notice", TurnInlayMessageRole.System);
            var last = WorkingRow("last", kind: TurnInlayTranscriptSemanticRowKind.Final);
            var summary = WorkingRow("summary", TurnInlayMessageRole.System, metadata: new(null, null) { IsSummaryMessage = true });
            summary = summary with { Message = summary.Message with { Parts = [new TurnInlayCompactionMessagePart(true, false), new TurnInlayTextMessagePart("Full summary")] } };
            TurnInlayTranscriptSemanticRow[] rows = [prompt, work, first, notice, last, summary];
            var descriptor = CreateCompactionRegionDescriptor("prompt", "summary", 6, 6, "summary", "Full summary");
            var session = FakeSession.CreateRich();
            session.Messages = [summary.Message];
            session.TranscriptBaseline = new([descriptor]) { CurrentRows = [summary] };
            session.Capabilities = session.Capabilities with { SupportsCompactionRecall = true };
            session.CompactionRegionResult = new(descriptor, TurnInlayCompactionRegionBodyStatus.Complete, rows.Select(row => row.Message).ToArray()) { Rows = rows };
            var control = new AgentSessionView { Session = session };
            var window = new Window { Width = 760, Height = 700, Content = control };
            try
            {
                window.Show(); await WaitForTranscriptAsync(control);
                var toggle = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "CompactionSummaryToggleButton" && button.IsEffectivelyVisible);
                toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await WaitForTranscriptAsync(control);
                var viewModel = (AgentSessionViewViewModel)control.DataContext!;
                var history = viewModel.Messages[0].Blocks.Single().CompactionSummary!.Messages;
                Assert.Equal(3, history.Count);
                Assert.Equal("prompt", history[0].Id);
                Assert.Equal("last", history[2].Id);
                var working = history[1].Blocks.Single().Working!;
                Assert.Empty(working.Messages);
                Assert.Equal(new[] { "work", "first", "notice" }, working.Sources.Select(message => message.Id));
                viewModel.SetTranscriptDetailExpansion(working, true);
                await WaitForTranscriptAsync(control);
                Assert.Equal(new[] { "work", "first", "notice" }, working.Messages.Select(message => message.Id));
                Assert.DoesNotContain(history, message => message.Id == "summary");
                Assert.Single(viewModel.Messages, message => message.Id == "summary");
            }
            finally { window.Close(); await control.ResetAsync(); await session.DisposeAsync(); }
            return true;
        }, CancellationToken.None);
    }

    private static TurnInlayTranscriptSemanticRow WorkingRow(string id,
        TurnInlayMessageRole role = TurnInlayMessageRole.Assistant,
        TurnInlayTranscriptSemanticRowKind kind = TurnInlayTranscriptSemanticRowKind.Ordinary,
        TurnInlayMessageMetadata? metadata = null) => new(id, kind,
        new(id, role, DateTimeOffset.UnixEpoch, [new TurnInlayTextMessagePart(id)], metadata ?? new(null, null), [], TurnInlayMessageActionAvailability.Copy));
}
