using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls.Tests;

public sealed partial class OpenCodeControlTests
{
    [Fact]
    public void WorkingRegionsAbsorbNoticesAndSupersededFinalsWithoutLosingSourceIdentity()
    {
        var prompt = WorkingRow("prompt", OpenCodeMessageRole.User);
        var work = WorkingRow("work", kind: OpenCodeTranscriptSemanticRowKind.Working);
        var instructions = WorkingRow("instructions", OpenCodeMessageRole.System,
            metadata: new(null, null) { Notice = new(OpenCodeNativeNoticeKind.InstructionLoad, "Loaded instructions") });
        var first = WorkingRow("first", kind: OpenCodeTranscriptSemanticRowKind.Final);
        var result = WorkingRow("result", OpenCodeMessageRole.System,
            metadata: new(null, null) { BackgroundResult = new(OpenCodeBackgroundActivityKind.Shell, "Build", OpenCodeBackgroundOutcome.Completed) });
        var continuation = WorkingRow("continuation", kind: OpenCodeTranscriptSemanticRowKind.Working);
        var last = WorkingRow("last", kind: OpenCodeTranscriptSemanticRowKind.Final);
        OpenCodeTranscriptSemanticRow[] rows = [prompt, work, instructions, first, result, continuation, last];

        var projected = OpenCodeTranscriptProjection.ProjectSemanticTranscriptRows(rows);

        Assert.Equal(3, projected.Count);
        Assert.Equal(prompt.StableId, projected[0].Id);
        Assert.Equal(last.StableId, projected[2].Id);
        var nested = Assert.IsType<OpenCodeWorkingSpanMessagePart>(Assert.Single(projected[1].Parts)).Messages;
        Assert.Equal(rows[1..^1].Select(row => row.Message), nested);
        Assert.Same(first.Message, nested[2]);
        Assert.Equal(OpenCodeMessageActionAvailability.Copy, nested[2].AvailableActions);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WorkingRegionsFoldUnfinishedOrFailedWorkOnlyWhenNextPromptArrives(bool failed)
    {
        var prompt = WorkingRow("prompt", OpenCodeMessageRole.User);
        var work = WorkingRow("work");
        var stopped = WorkingRow("stopped", OpenCodeMessageRole.System);
        if (failed) stopped = stopped with { Message = stopped.Message with
            { Metadata = new(null, null) { Failure = new("interrupted", "Execution interrupted.", true) } } };
        OpenCodeTranscriptSemanticRow[] current = [prompt, work, stopped];
        Assert.Equal(current.Select(row => row.StableId),
            OpenCodeTranscriptProjection.ProjectSemanticTranscriptRows(current).Select(message => message.Id));

        var next = WorkingRow("queued-prompt", OpenCodeMessageRole.User);
        next = next with { Message = next.Message with { Metadata = new(null, null)
            { PendingInput = new(next.StableId, OpenCodePromptDelivery.Queue, OpenCodePendingInputStatus.Queued, "user") } } };
        var projected = OpenCodeTranscriptProjection.ProjectSemanticTranscriptRows([.. current, next]);

        Assert.Equal(3, projected.Count);
        Assert.Equal(next.StableId, projected[2].Id);
        Assert.Equal(new[] { work.Message, stopped.Message },
            Assert.IsType<OpenCodeWorkingSpanMessagePart>(Assert.Single(projected[1].Parts)).Messages);
        Assert.NotNull(projected[2].Metadata.PendingInput);
    }

    [Fact]
    public void WorkingRegionsKeepLiveContinuationRawUntilItsFinalThenExtendSameGroup()
    {
        var prompt = WorkingRow("prompt", OpenCodeMessageRole.User);
        var work = WorkingRow("work", kind: OpenCodeTranscriptSemanticRowKind.Working);
        var first = WorkingRow("first", kind: OpenCodeTranscriptSemanticRowKind.Final);
        var result = WorkingRow("result", OpenCodeMessageRole.System);
        var live = WorkingRow("live");
        var before = OpenCodeTranscriptProjection.ProjectSemanticTranscriptRows([prompt, work, first, result, live]);
        Assert.Equal(5, before.Count);
        Assert.Equal(first.StableId, before[2].Id);
        Assert.Equal(live.StableId, before[4].Id);

        var after = OpenCodeTranscriptProjection.ProjectSemanticTranscriptRows(
            [prompt, work, first, result, live with { Kind = OpenCodeTranscriptSemanticRowKind.Final }]);

        Assert.Equal(3, after.Count);
        Assert.Equal(before[1].Id, after[1].Id);
        Assert.Equal(new[] { "work", "first", "result" },
            Assert.IsType<OpenCodeWorkingSpanMessagePart>(Assert.Single(after[1].Parts)).Messages.Select(message => message.Id));
        Assert.Equal(live.StableId, after[2].Id);
    }

    [Fact]
    public void WorkingRegionsNeverCrossCompactionAndCanStartAfterSummaryWithoutLoadedPrompt()
    {
        var prompt = WorkingRow("prompt", OpenCodeMessageRole.User);
        var work = WorkingRow("before");
        var summary = WorkingRow("summary", OpenCodeMessageRole.System);
        summary = summary with { Message = summary.Message with
            { Metadata = new(null, null) { IsSummaryMessage = true }, Parts = [new OpenCodeCompactionMessagePart(true, false)] } };
        var after = WorkingRow("after", kind: OpenCodeTranscriptSemanticRowKind.Working);
        var final = WorkingRow("final", kind: OpenCodeTranscriptSemanticRowKind.Final);
        var projected = OpenCodeTranscriptProjection.ProjectSemanticTranscriptRows([prompt, work, summary, after, final]);

        Assert.Equal(5, projected.Count);
        Assert.Equal("summary", projected[2].Id);
        Assert.Equal("before", Assert.Single(Assert.IsType<OpenCodeWorkingSpanMessagePart>(Assert.Single(projected[1].Parts)).Messages).Id);
        Assert.Equal("after", Assert.Single(Assert.IsType<OpenCodeWorkingSpanMessagePart>(Assert.Single(projected[3].Parts)).Messages).Id);
        Assert.NotEqual(projected[1].Id, projected[3].Id);
        Assert.Equal(projected.Skip(2).Select(message => message.Id),
            OpenCodeTranscriptProjection.ProjectSemanticTranscriptRows([summary, after, final]).Select(message => message.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WorkingRegionsKeepPassiveNoticesFromInvalidatingFinalButFoldFailedContinuation(bool failed)
    {
        var prompt = WorkingRow("prompt", OpenCodeMessageRole.User);
        var first = WorkingRow("first", kind: OpenCodeTranscriptSemanticRowKind.Final);
        var notice = WorkingRow("notice", OpenCodeMessageRole.System,
            metadata: new(null, null) { Failure = failed ? new("error", "Failed continuation", false) : null,
                Notice = failed ? null : new(OpenCodeNativeNoticeKind.AgentSwitch, "Agent changed") });
        var next = WorkingRow("next", OpenCodeMessageRole.User);
        var projected = OpenCodeTranscriptProjection.ProjectSemanticTranscriptRows([prompt, first, notice, next]);

        Assert.Equal(failed ? 3 : 4, projected.Count);
        Assert.Equal("next", projected[^1].Id);
        var nested = Assert.IsType<OpenCodeWorkingSpanMessagePart>(Assert.Single(projected[1].Parts)).Messages;
        Assert.Equal(failed ? new[] { "first", "notice" } : ["notice"], nested.Select(message => message.Id));
        if (!failed) Assert.Equal("first", projected[2].Id);
    }

    [Fact]
    public void WorkingRegionsDoNotTreatSyntheticContextOrPendingResultsAsHumanBoundaries()
    {
        var prompt = WorkingRow("prompt", OpenCodeMessageRole.User);
        var context = WorkingRow("context", OpenCodeMessageRole.User);
        context = context with { Message = context.Message with { Parts = [new OpenCodeTextMessagePart("Context")
            { Metadata = new Dictionary<string, string> { ["source"] = "host_visible_context" } }] } };
        var synthetic = WorkingRow("synthetic", OpenCodeMessageRole.User);
        synthetic = synthetic with { Message = synthetic.Message with { Parts = [new OpenCodeTextMessagePart("Synthetic input") { IsSynthetic = true }] } };
        var first = WorkingRow("first", kind: OpenCodeTranscriptSemanticRowKind.Final);
        var pending = WorkingRow("pending", OpenCodeMessageRole.System, metadata: new(null, null)
            { BackgroundResult = new(OpenCodeBackgroundActivityKind.Shell, "Build", OpenCodeBackgroundOutcome.Completed),
              PendingInput = new("pending", OpenCodePromptDelivery.Steer, OpenCodePendingInputStatus.Starting, "synthetic") });
        var next = WorkingRow("next", OpenCodeMessageRole.User);
        var projected = OpenCodeTranscriptProjection.ProjectSemanticTranscriptRows([prompt, context, synthetic, first, pending, next]);

        Assert.Equal(5, projected.Count);
        Assert.Equal(new[] { "context", "synthetic" },
            Assert.IsType<OpenCodeWorkingSpanMessagePart>(Assert.Single(projected[1].Parts)).Messages.Select(message => message.Id));
        Assert.Equal(new[] { "first", "pending", "next" }, projected.Skip(2).Select(message => message.Id));
        Assert.NotNull(projected[3].Metadata.PendingInput);
    }

    [Fact]
    public void WorkingRegionsDoNotReplaceUsefulAnswerWithEmptyFinal()
    {
        var prompt = WorkingRow("prompt", OpenCodeMessageRole.User);
        var answer = WorkingRow("answer", kind: OpenCodeTranscriptSemanticRowKind.Final);
        var empty = WorkingRow("empty", kind: OpenCodeTranscriptSemanticRowKind.Final);
        empty = empty with { Message = empty.Message with { Parts = [] } };
        var current = OpenCodeTranscriptProjection.ProjectSemanticTranscriptRows([prompt, answer, empty]);
        Assert.Equal(new[] { "prompt", "answer", "empty" }, current.Select(message => message.Id));
        var closed = OpenCodeTranscriptProjection.ProjectSemanticTranscriptRows([prompt, answer, empty, WorkingRow("next", OpenCodeMessageRole.User)]);
        Assert.Equal("answer", closed[2].Id);
        Assert.Equal("empty", Assert.Single(Assert.IsType<OpenCodeWorkingSpanMessagePart>(Assert.Single(closed[1].Parts)).Messages).Id);
    }

    [Fact]
    public async Task WorkingRegionsReplacementPreservesDisclosureCopyAndIndependentBackgroundActivity()
    {
        await _session.Dispatch(async () =>
        {
            var prompt = WorkingRow("prompt", OpenCodeMessageRole.User);
            var work = WorkingRow("work", kind: OpenCodeTranscriptSemanticRowKind.Working);
            var first = WorkingRow("first", kind: OpenCodeTranscriptSemanticRowKind.Final);
            var result = WorkingRow("result", OpenCodeMessageRole.System, metadata: new(null, null)
                { BackgroundResult = new(OpenCodeBackgroundActivityKind.Shell, "Build", OpenCodeBackgroundOutcome.Completed) });
            var last = WorkingRow("last");
            var session = FakeSession.CreateRich();
            session.BackgroundActivities = [new("job", OpenCodeBackgroundActivityKind.Image, "Still running", OpenCodeBackgroundActivityState.Running, null)];
            void Publish(params OpenCodeTranscriptSemanticRow[] rows)
            {
                session.Messages = rows.Select(row => row.Message).ToArray();
                session.TranscriptBaseline = new([]) { CurrentRows = rows };
                session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            }
            Publish(prompt, work, first);
            var control = new OpenCodeControl { Session = session };
            var window = new Window { Width = 760, Height = 700, Content = control };
            try
            {
                window.Show(); await WaitForTranscriptAsync(control);
                var viewModel = (OpenCodeControlViewModel)control.DataContext!;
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

                Publish(prompt, work, first, result, last with { Kind = OpenCodeTranscriptSemanticRowKind.Final });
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
            var prompt = WorkingRow("prompt", OpenCodeMessageRole.User);
            var work = WorkingRow("work", kind: OpenCodeTranscriptSemanticRowKind.Working);
            var first = WorkingRow("first", kind: OpenCodeTranscriptSemanticRowKind.Final);
            var notice = WorkingRow("notice", OpenCodeMessageRole.System);
            var last = WorkingRow("last", kind: OpenCodeTranscriptSemanticRowKind.Final);
            var summary = WorkingRow("summary", OpenCodeMessageRole.System, metadata: new(null, null) { IsSummaryMessage = true });
            summary = summary with { Message = summary.Message with { Parts = [new OpenCodeCompactionMessagePart(true, false), new OpenCodeTextMessagePart("Full summary")] } };
            OpenCodeTranscriptSemanticRow[] rows = [prompt, work, first, notice, last, summary];
            var descriptor = CreateCompactionRegionDescriptor("prompt", "summary", 6, 6, "summary", "Full summary");
            var session = FakeSession.CreateRich();
            session.Messages = [summary.Message];
            session.TranscriptBaseline = new([descriptor]) { CurrentRows = [summary] };
            session.Capabilities = session.Capabilities with { SupportsCompactionRecall = true };
            session.CompactionRegionResult = new(descriptor, OpenCodeCompactionRegionBodyStatus.Complete, rows.Select(row => row.Message).ToArray()) { Rows = rows };
            var control = new OpenCodeControl { Session = session };
            var window = new Window { Width = 760, Height = 700, Content = control };
            try
            {
                window.Show(); await WaitForTranscriptAsync(control);
                var toggle = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "CompactionSummaryToggleButton" && button.IsEffectivelyVisible);
                toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await WaitForTranscriptAsync(control);
                var viewModel = (OpenCodeControlViewModel)control.DataContext!;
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

    private static OpenCodeTranscriptSemanticRow WorkingRow(string id,
        OpenCodeMessageRole role = OpenCodeMessageRole.Assistant,
        OpenCodeTranscriptSemanticRowKind kind = OpenCodeTranscriptSemanticRowKind.Ordinary,
        OpenCodeMessageMetadata? metadata = null) => new(id, kind,
        new(id, role, DateTimeOffset.UnixEpoch, [new OpenCodeTextMessagePart(id)], metadata ?? new(null, null), [], OpenCodeMessageActionAvailability.Copy));
}
