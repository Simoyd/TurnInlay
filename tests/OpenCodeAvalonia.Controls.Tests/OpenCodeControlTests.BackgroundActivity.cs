using System.Text;
using System.Reflection;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Headless;
using Avalonia.VisualTree;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls.Tests;

public sealed partial class OpenCodeControlTests
{
    [Fact]
    public async Task SelectedHistorySubagentResultNavigatesExactChildWithoutHistoricalMutation()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady();
            var child = new OpenCodeSessionReference("old-child", session.SessionId, "Review", null, "general", null, "old-launch", "old-call");
            var descriptor = CreateCompactionRegionDescriptor("old", "marker", 1, 2, "summary", "Earlier work");
            var notice = CreateTestMessage("old-result", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Full child result") { IsSynthetic = true }],
                new(null, null) { BackgroundResult = new(OpenCodeBackgroundActivityKind.Subagent, "Review", OpenCodeBackgroundOutcome.Completed, child) });
            var toolMessage = CreateTestMessage("old-tool", OpenCodeMessageRole.Assistant,
                [new OpenCodeToolMessagePart("old-call", "read", OpenCodeToolStatus.Completed, "Read", "output", null)
                    { Details = new Dictionary<string, string> { ["url"] = "https://example.test/tool" } }]);
            session.Messages = [CreateTestMessage("tail", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Current tail")])];
            session.TranscriptBaseline = new([descriptor]);
            session.Capabilities = session.Capabilities with { SupportsCompactionRecall = true };
            session.CompactionRegionHandler = (region, _) => Task.FromResult(new OpenCodeCompactionRegionBody(region, OpenCodeCompactionRegionBodyStatus.Complete, [notice, toolMessage])
            { Rows = [new(notice.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, notice), new(toolMessage.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, toolMessage)] });
            var control = new OpenCodeControl { Session = session };
            var navigation = new List<OpenCodeControl.OpenCodeSessionNavigationRequestedEventArgs>();
            var externalOpens = 0;
            control.SessionNavigationRequested += (_, args) => navigation.Add(args);
            control.ExternalOpenRequested += (_, _) => externalOpens++;
            var window = new Window { Width = 900, Height = 700, Content = control };
            try
            {
                window.Show();
                await WaitForTranscriptAsync(control);
                window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "CompactionSummaryToggleButton" && b.IsEffectivelyVisible)
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await WaitForTranscriptAsync(control);
                var toggle = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "GeneratedContextToggleButton" && b.IsEffectivelyVisible);
                var result = Assert.IsType<OpenCodeGeneratedContextViewItem>(toggle.CommandParameter);
                Assert.False(result.IsExpanded);
                toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await WaitForTranscriptAsync(control);
                Button ResultButton() => window.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && Equals(b.Content, "Open child session"));
                var button = ResultButton();
                Assert.Same(result, button.DataContext); // Actual rebound XAML context, not a fabricated block.
                Assert.Equal(child, button.CommandParameter);
                Assert.Contains(button.GetVisualAncestors().OfType<Control>(), c => c.Classes.Contains("historicalCompactionRegion"));
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal(child, Assert.Single(navigation).Request.Target);

                // Mismatched parameters and ordinary historical tools cannot borrow the result exception.
                button.CommandParameter = child with { SessionId = "wrong-child" };
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                button.CommandParameter = child;
                var toolToggle = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "ToolDetailToggleButton" && b.IsEffectivelyVisible);
                var tool = Assert.IsType<OpenCodeToolDetailViewItem>(toolToggle.CommandParameter);
                Assert.True(tool.HasExternalTargets);
                Assert.True(tool.CanCopyOutput);
                Assert.False(tool.CanOpenChildSession);
                var parameter = toolToggle.CommandParameter;
                toolToggle.CommandParameter = child;
                InvokeNonPublicHandler(control, "OnChildSessionClick", toolToggle, new RoutedEventArgs(Button.ClickEvent));
                toolToggle.CommandParameter = "https://example.test/tool";
                InvokeNonPublicHandler(control, "OnOpenExternalClick", toolToggle, new RoutedEventArgs(Button.ClickEvent));
                toolToggle.CommandParameter = parameter;

                control.FeatureToggles = OpenCodeFeatureToggles.Default with { ShowChildSessions = false };
                await WaitForTranscriptAsync(control);
                Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible && Equals(b.Content, "Open child session"));
                control.FeatureToggles = OpenCodeFeatureToggles.Default;
                await WaitForTranscriptAsync(control);
                Assert.Equal(child, ResultButton().CommandParameter);
                Assert.Single(navigation);
                Assert.Equal(1, externalOpens); // Ordinary links are available in selected history; child mutation is not.
                Assert.Equal(0, session.SubmitAsyncCallCount);
                Assert.Equal(0, session.ActiveRunSubmitAsyncCallCount);
                Assert.Equal(0, session.RetryLastTurnAsyncCallCount);
                Assert.Equal(0, session.RuntimeActionCallCount);
            }
            finally { window.Close(); await control.ResetAsync(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task BackgroundResultSelectedHistoryPreservesCollapsedBodyAndCopy()
    {
        await _session.Dispatch(async () =>
        {
            const string body = "Full historical result\n🦀 unchanged";
            var session = FakeSession.CreateReady();
            var descriptor = CreateCompactionRegionDescriptor("old", "marker", 1, 1, "summary", "Earlier work");
            var notice = CreateTestMessage("old-result", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart(body) { IsSynthetic = true }],
                new(null, null) { BackgroundResult = new(OpenCodeBackgroundActivityKind.Shell, "Old build", OpenCodeBackgroundOutcome.Compacted) });
            session.Messages = [CreateTestMessage("tail", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Current tail")])];
            session.TranscriptBaseline = new([descriptor]);
            session.Capabilities = session.Capabilities with { SupportsCompactionRecall = true };
            session.CompactionRegionHandler = (region, _) => Task.FromResult(new OpenCodeCompactionRegionBody(region, OpenCodeCompactionRegionBodyStatus.Complete, [notice])
            { Rows = [new(notice.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, notice)] });
            var control = new OpenCodeControl { Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await WaitForTranscriptAsync(control);
            var summaryToggle = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "CompactionSummaryToggleButton" && b.IsEffectivelyVisible);
            summaryToggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForTranscriptAsync(control);
            var resultToggle = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "GeneratedContextToggleButton" && b.IsEffectivelyVisible);
            var detail = Assert.IsType<OpenCodeGeneratedContextViewItem>(resultToggle.CommandParameter);
            Assert.False(detail.IsExpanded);
            Assert.Equal(body, detail.FullText);
            Assert.Contains("unfinished", detail.DisplayText);
            resultToggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForTranscriptAsync(control);
            var copy = window.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && Equals(b.Content, "Copy result"));
            copy.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForTranscriptAsync(control);
            Assert.Equal(body, await window.Clipboard!.TryGetTextAsync());
            Assert.Equal(2, ReadViewModelMessages(control).Count());
            window.Close();
            await control.ResetAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptScroll")]
    public async Task BackgroundActivityUpdatesPreserveManualAnchorAndFollowBottom()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady();
            session.Messages = Enumerable.Range(0, 30).Select(i => CreateTestMessage($"line-{i}", OpenCodeMessageRole.Assistant,
                [new OpenCodeTextMessagePart($"History paragraph {i}\nRetained transcript content.")], new(null, null) { CompletedAt = DateTimeOffset.UnixEpoch })).ToArray();
            session.BackgroundActivities = [ShellActivity()];
            session.ReadShellOutput = (_, _, _, _) => Task.FromResult(new OpenCodeBackgroundShellOutputPage(Encoding.UTF8.GetBytes("shell output"), 12, 12, false));
            var control = new OpenCodeControl { Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await WaitForTranscriptAsync(control);
            var viewer = control.FindControl<ScrollViewer>("TranscriptScrollViewer")!;
            await UserScrollToAsync(control, viewer, 0, settle: true);
            var before = viewer.Offset.Y;
            session.BackgroundActivities = [session.BackgroundActivities[0] with { Title = "Updated build" }, new("image", OpenCodeBackgroundActivityKind.Image, "Image", OpenCodeBackgroundActivityState.Running, null)];
            session.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
            await WaitForTranscriptAsync(control);
            Assert.InRange(Math.Abs(viewer.Offset.Y - before), 0, 1);
            await UserScrollToAsync(control, viewer, Math.Max(0, viewer.Extent.Height - viewer.Viewport.Height), settle: true);
            session.BackgroundActivities = [.. session.BackgroundActivities, new("second-image", OpenCodeBackgroundActivityKind.Image, "Another image", OpenCodeBackgroundActivityState.Running, null)];
            session.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
            await WaitForTranscriptAsync(control);
            Assert.InRange(Math.Abs(viewer.Offset.Y - (viewer.Extent.Height - viewer.Viewport.Height)), 0, 1);
            var shell = control.FindControl<ItemsControl>("BackgroundActivityItems")!.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && b.CommandParameter is OpenCodeBackgroundActivityViewItem);
            var point = shell.TranslatePoint(new Avalonia.Point(10, 10), window)!.Value;
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            await WaitForTranscriptAsync(control);
            var row = Assert.IsType<OpenCodeBackgroundActivityViewItem>(shell.CommandParameter);
            Assert.True(row.IsExpanded);
            Assert.Equal("shell output", row.Output);
            shell.Focus();
            window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            Assert.False(row.IsExpanded);
            Assert.Empty(row.Output);
            window.Close();
            await control.ResetAsync();
            return true;
        }, CancellationToken.None);
    }

    private static OpenCodeBackgroundActivity ShellActivity(string id = "shell")
    {
        var activity = new OpenCodeBackgroundActivity(id, OpenCodeBackgroundActivityKind.Shell, "Build sample", OpenCodeBackgroundActivityState.Running, DateTimeOffset.UnixEpoch);
        // The fake stands in for the Runtime boundary that owns this opaque identity.
        typeof(OpenCodeBackgroundActivity).GetProperty("ShellReadIdentity", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(activity, new object());
        return activity;
    }

    [Fact]
    public async Task BackgroundShellReadsCompleteUtf8AtFirstSizeAndAllowsMultipleExpandedRows()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady();
            var body = new string('a', 65535) + "🦀界" + new string('z', 70000);
            var bytes = Encoding.UTF8.GetBytes(body);
            var calls = new List<(long Cursor, int Limit)>();
            session.ReadShellOutput = (_, cursor, limit, _) =>
            {
                calls.Add((cursor, limit));
                var count = Math.Min(limit, bytes.Length - (int)cursor);
                return Task.FromResult(new OpenCodeBackgroundShellOutputPage(bytes.AsMemory((int)cursor, count), cursor + count,
                    cursor == 0 ? bytes.Length : bytes.Length + 100, false) { Command = "build --sample" });
            };
            var first = new OpenCodeBackgroundActivityViewItem(ShellActivity());
            var second = new OpenCodeBackgroundActivityViewItem(ShellActivity("second"));
            await OpenCodeBackgroundActivityPresentation.Toggle(first, session);
            await OpenCodeBackgroundActivityPresentation.Toggle(second, session);
            Assert.Equal(body, first.Output);
            Assert.Equal(body, second.Output);
            Assert.True(first.IsExpanded && second.IsExpanded);
            Assert.Equal("build --sample", first.Command);
            Assert.Equal(6, calls.Count);
            Assert.Equal(bytes.Length - 131072, calls[2].Limit);
            OpenCodeBackgroundActivityPresentation.Collapse(first);
            Assert.Empty(first.Output);
            Assert.Empty(first.Command);
            Assert.Null(first.ReadCancellation);
            Assert.True(second.IsExpanded);
            await OpenCodeBackgroundActivityPresentation.Toggle(first, session);
            Assert.Equal(9, calls.Count); // Reopening reads a fresh snapshot through the same disclosure.
            Assert.Equal(body, first.Output);
            Assert.True(second.IsExpanded);
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData("collapse")]
    [InlineData("remove")]
    [InlineData("reset")]
    [InlineData("dispose")]
    public async Task BackgroundShellRetiresHeldReadWithoutPublishingStaleBody(string boundary)
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady();
            session.BackgroundActivities = [ShellActivity()];
            var held = new TaskCompletionSource<OpenCodeBackgroundShellOutputPage>();
            CancellationToken token = default;
            session.ReadShellOutput = (_, _, _, cancellation) => { token = cancellation; return held.Task; };
            var control = new OpenCodeControl { Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await WaitForTranscriptAsync(control);
            var vm = (OpenCodeControlViewModel)control.DataContext!;
            var row = Assert.Single(vm.BackgroundActivities);
            vm.ToggleBackgroundShell(row, session);
            Assert.True(row.IsExpanded);
            Task retirement = Task.CompletedTask;
            if (boundary == "collapse") OpenCodeBackgroundActivityPresentation.Collapse(row);
            if (boundary == "remove")
            {
                session.BackgroundActivities = [];
                session.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
                await WaitForTranscriptAsync(control);
            }
            if (boundary == "reset") retirement = control.ResetAsync();
            if (boundary == "dispose") retirement = control.ShutdownAsync();
            await WaitForTranscriptAsync(control);
            Assert.True(token.IsCancellationRequested);
            held.SetResult(new(Encoding.UTF8.GetBytes("stale"), 5, 5, false));
            await retirement;
            await WaitForTranscriptAsync(control);
            Assert.False(row.IsExpanded);
            Assert.Empty(row.Output);
            Assert.Empty(row.Command);
            Assert.Null(row.ReadCancellation);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData("unavailable")]
    [InlineData("error")]
    [InlineData("truncated")]
    [InlineData("no-progress")]
    public async Task BackgroundShellMakesReadLimitsVisible(string condition)
    {
        var session = FakeSession.CreateReady();
        session.ReadShellOutput = (_, _, _, _) => condition == "error"
            ? Task.FromException<OpenCodeBackgroundShellOutputPage>(new IOException("private diagnostic"))
            : Task.FromResult(new OpenCodeBackgroundShellOutputPage(Encoding.UTF8.GetBytes("text"), condition == "no-progress" ? 0 : 4, 4, condition == "truncated"));
        var activity = condition == "unavailable"
            ? new OpenCodeBackgroundActivity("old", OpenCodeBackgroundActivityKind.Shell, "Old launch", OpenCodeBackgroundActivityState.Running, null)
            : ShellActivity();
        var row = new OpenCodeBackgroundActivityViewItem(activity);
        await OpenCodeBackgroundActivityPresentation.Toggle(row, session);
        Assert.Contains(condition == "truncated" ? "truncation" : "unavailable", row.ReadStatus, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("private", row.ReadStatus);
    }

    [Fact]
    public async Task BackgroundActiveRowsStayVisibleStableAndNavigableWhileReadyAndThinking()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady("parent");
            var child = new OpenCodeSessionReference("child", "parent", "Review", null, "general", null, "launch", "call");
            var lifecycle = CreateExactTaskLifecycle(child, "parent", "launch", "call", OpenCodeToolStatus.Running, DateTimeOffset.UnixEpoch) with { OriginBackground = true };
            var resumedChild = child with { SessionId = "resumed-child", SourceMessageId = "resume", SourceToolCallId = "resume-call" };
            var resumed = CreateExactTaskLifecycle(resumedChild, "parent", "resume", "resume-call", OpenCodeToolStatus.Running, DateTimeOffset.UnixEpoch, inputClassification: OpenCodeTaskInputClassification.Supplied) with { OriginBackground = true };
            session.ChildTaskLifecycles = [lifecycle, resumed];
            // Native launch has ended while its independently owned child is still running.
            session.Messages = [CreateTaskMessage("launch", "call", OpenCodeToolStatus.Completed, "Review", "input", "launched", null),
                CreateTaskMessage("resume", "resume-call", OpenCodeToolStatus.Completed, "Resume review", "input", "launched", null)];
            var activity = new OpenCodeBackgroundActivity("job", OpenCodeBackgroundActivityKind.Subagent, "Review", OpenCodeBackgroundActivityState.Running, DateTimeOffset.UnixEpoch, child) { TaskKey = new("parent", "launch", "call") };
            session.BackgroundActivities = [activity, new("resumed-job", OpenCodeBackgroundActivityKind.Subagent, "Resume review", OpenCodeBackgroundActivityState.Running, DateTimeOffset.UnixEpoch, resumedChild) { TaskKey = new("parent", "resume", "resume-call") }, ShellActivity(), new("image", OpenCodeBackgroundActivityKind.Image, "Draw sample", OpenCodeBackgroundActivityState.Running, null)];
            session.ReadShellOutput = (_, _, _, _) => Task.FromResult(new OpenCodeBackgroundShellOutputPage(Encoding.UTF8.GetBytes("output"), 6, 6, false));
            var control = new OpenCodeControl();
            var started = new List<OpenCodeSessionBoundTask>();
            var finished = new List<OpenCodeSessionBoundTask>();
            control.TaskStarted += (_, args) => started.Add(args.Task);
            control.TaskFinished += (_, args) => finished.Add(args.Task);
            control.Session = session;
            var navigations = new List<string>();
            control.SessionNavigationRequested += (_, args) => navigations.Add(args.Request.Target.SessionId);
            var window = new Window { Width = 360, Height = 700, Content = control };
            window.Show();
            await WaitForTranscriptAsync(control);
            var vm = (OpenCodeControlViewModel)control.DataContext!;
            Assert.Equal(4, vm.BackgroundActivities.Count);
            Assert.Equal("child", Assert.Single(started).ChildSession.SessionId);
            Assert.Equal(2, control.SessionBoundTasks.Count);
            var row = vm.BackgroundActivities[0];
            var button = control.FindControl<ItemsControl>("BackgroundActivityItems")!.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && b.CommandParameter is OpenCodeSessionReference { SessionId: "child" });
            button.Focus();
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Assert.Equal(["child"], navigations);
            var originalToggle = control.GetVisualDescendants().OfType<Button>().First(b => b.Name == "ToolDetailToggleButton" && b.IsEffectivelyVisible);
            originalToggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForTranscriptAsync(control);
            var originalOpen = control.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && Equals(b.Content, "Open child session"));
            originalOpen.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(["child", "child"], navigations);
            button.Focus();
            session.BackgroundActivities = [activity with { Title = "Updated review", State = OpenCodeBackgroundActivityState.WaitingForQuestion }, .. session.BackgroundActivities.Skip(1)];
            session.SetStateForTest(OpenCodeSessionState.Running, "Thinking");
            session.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity | OpenCodeSessionChangeKind.State);
            await WaitForTranscriptAsync(control);
            Assert.Same(row, vm.BackgroundActivities[0]);
            Assert.True(button.IsFocused);
            Assert.Contains("Waiting for answer", AutomationProperties.GetName(button));
            Assert.Contains("Thinking", VisibleText(window));
            control.FeatureToggles = OpenCodeFeatureToggles.Default with { ShowChildSessions = false };
            await WaitForTranscriptAsync(control);
            Assert.Same(row, vm.BackgroundActivities[0]);
            Assert.False(row.CanNavigate);
            Assert.True(row.IsPassive);
            Assert.False(button.IsEffectivelyVisible);
            Assert.Equal(4, vm.BackgroundActivities.Count); // Disabling navigation does not hide work.
            session.BackgroundActivities = [activity with { State = OpenCodeBackgroundActivityState.Settled }];
            session.ChildTaskLifecycles = [lifecycle with { Status = OpenCodeToolStatus.Completed, IsCompacted = true }, resumed with { Status = OpenCodeToolStatus.Completed }];
            session.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
            await WaitForTranscriptAsync(control);
            Assert.Empty(vm.BackgroundActivities);
            Assert.Equal("child", Assert.Single(finished).ChildSession.SessionId);
            Assert.True(finished[0].IsCompacted);
            window.Close();
            await control.ResetAsync();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(OpenCodeBackgroundOutcome.Completed, "Completed")]
    [InlineData(OpenCodeBackgroundOutcome.Error, "Failed")]
    [InlineData(OpenCodeBackgroundOutcome.Cancelled, "Cancelled")]
    [InlineData(OpenCodeBackgroundOutcome.Compacted, "Compacted — unfinished")]
    public async Task BackgroundResultQueuedReadyDisclosureAndConsumptionKeepFullBodyAndIdentity(OpenCodeBackgroundOutcome outcome, string label)
    {
        await _session.Dispatch(async () =>
        {
            var body = "Complete result\n" + new string('x', 9000) + "\nEND";
            var session = FakeSession.CreateReady();
            var notice = CreateTestMessage("result", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart(body) { IsSynthetic = true }],
                QueuedInputMetadata() with { BackgroundResult = new(OpenCodeBackgroundActivityKind.Shell, "Sample build", outcome) });
            session.Messages = [notice];
            var control = new OpenCodeControl { Session = session };
            var window = new Window { Width = 360, Height = 700, Content = control };
            window.Show();
            await WaitForTranscriptAsync(control);
            var toggle = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "GeneratedContextToggleButton" && b.IsEffectivelyVisible);
            var detail = Assert.IsType<OpenCodeGeneratedContextViewItem>(toggle.CommandParameter);
            Assert.False(detail.IsExpanded);
            Assert.False(detail.HasPreview);
            Assert.Equal(body, detail.FullText);
            Assert.Contains(label, detail.DisplayText);
            var fingerprint = ReadRenderFingerprint(control, "result");
            Assert.Single(window.GetVisualDescendants().OfType<Border>(), b => b.Name == "QueuedBackgroundResultIndicator" && b.IsEffectivelyVisible);
            toggle.Focus();
            window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            await WaitForTranscriptAsync(control);
            Assert.True(detail.IsExpanded);
            Assert.Equal(body, detail.ExpandedText);
            Assert.Contains(window.GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible && Equals(b.Content, "Copy result") && ReferenceEquals(b.CommandParameter, detail));
            session.Messages = [notice with { Metadata = notice.Metadata with { PendingInput = null } }];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitForTranscriptAsync(control);
            Assert.Single(ReadViewModelMessages(control));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Border>(), b => b.Name == "QueuedBackgroundResultIndicator" && b.IsEffectivelyVisible);
            var consumed = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "GeneratedContextToggleButton" && b.IsEffectivelyVisible);
            var consumedDetail = Assert.IsType<OpenCodeGeneratedContextViewItem>(consumed.CommandParameter);
            Assert.Equal(detail.ExpansionKey, consumedDetail.ExpansionKey);
            Assert.Equal(body, consumedDetail.FullText);
            Assert.NotEqual(fingerprint, ReadRenderFingerprint(control, "result"));
            window.Close();
            await control.ResetAsync();
            return true;
        }, CancellationToken.None);
    }
}
