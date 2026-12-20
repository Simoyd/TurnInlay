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
using TurnInlay.Core;

namespace TurnInlay.Controls.Tests;

public sealed partial class AgentSessionViewTests
{
    [Fact]
    public async Task SelectedHistorySubagentResultNavigatesExactChildWithoutHistoricalMutation()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady();
            var child = new TurnInlaySessionReference("old-child", session.SessionId, "Review", null, "general", null, "old-launch", "old-call");
            var descriptor = CreateCompactionRegionDescriptor("old", "marker", 1, 2, "summary", "Earlier work");
            var notice = CreateTestMessage("old-result", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("Full child result") { IsSynthetic = true }],
                new(null, null) { BackgroundResult = new(TurnInlayBackgroundActivityKind.Subagent, "Review", TurnInlayBackgroundOutcome.Completed, child) });
            var toolMessage = CreateTestMessage("old-tool", TurnInlayMessageRole.Assistant,
                [new TurnInlayToolMessagePart("old-call", "read", TurnInlayToolStatus.Completed, "Read", "output", null)
                    { Details = new Dictionary<string, string> { ["url"] = "https://example.test/tool" } }]);
            session.Messages = [CreateTestMessage("tail", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("Current tail")])];
            session.TranscriptBaseline = new([descriptor]);
            session.Capabilities = session.Capabilities with { SupportsCompactionRecall = true };
            session.CompactionRegionHandler = (region, _) => Task.FromResult(new TurnInlayCompactionRegionBody(region, TurnInlayCompactionRegionBodyStatus.Complete, [notice, toolMessage])
            { Rows = [new(notice.Id, TurnInlayTranscriptSemanticRowKind.Ordinary, notice), new(toolMessage.Id, TurnInlayTranscriptSemanticRowKind.Ordinary, toolMessage)] });
            var control = new AgentSessionView { Session = session };
            var navigation = new List<AgentSessionView.TurnInlaySessionNavigationRequestedEventArgs>();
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
                var result = Assert.IsType<TurnInlayGeneratedContextViewItem>(toggle.CommandParameter);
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
                var tool = Assert.IsType<TurnInlayToolDetailViewItem>(toolToggle.CommandParameter);
                Assert.True(tool.HasExternalTargets);
                Assert.True(tool.CanCopyOutput);
                Assert.False(tool.CanOpenChildSession);
                var parameter = toolToggle.CommandParameter;
                toolToggle.CommandParameter = child;
                InvokeNonPublicHandler(control, "OnChildSessionClick", toolToggle, new RoutedEventArgs(Button.ClickEvent));
                toolToggle.CommandParameter = "https://example.test/tool";
                InvokeNonPublicHandler(control, "OnOpenExternalClick", toolToggle, new RoutedEventArgs(Button.ClickEvent));
                toolToggle.CommandParameter = parameter;

                control.FeatureToggles = TurnInlayFeatureToggles.Default with { ShowChildSessions = false };
                await WaitForTranscriptAsync(control);
                Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible && Equals(b.Content, "Open child session"));
                control.FeatureToggles = TurnInlayFeatureToggles.Default;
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
            var notice = CreateTestMessage("old-result", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart(body) { IsSynthetic = true }],
                new(null, null) { BackgroundResult = new(TurnInlayBackgroundActivityKind.Shell, "Old build", TurnInlayBackgroundOutcome.Compacted) });
            session.Messages = [CreateTestMessage("tail", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("Current tail")])];
            session.TranscriptBaseline = new([descriptor]);
            session.Capabilities = session.Capabilities with { SupportsCompactionRecall = true };
            session.CompactionRegionHandler = (region, _) => Task.FromResult(new TurnInlayCompactionRegionBody(region, TurnInlayCompactionRegionBodyStatus.Complete, [notice])
            { Rows = [new(notice.Id, TurnInlayTranscriptSemanticRowKind.Ordinary, notice)] });
            var control = new AgentSessionView { Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await WaitForTranscriptAsync(control);
            var summaryToggle = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "CompactionSummaryToggleButton" && b.IsEffectivelyVisible);
            summaryToggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForTranscriptAsync(control);
            var resultToggle = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "GeneratedContextToggleButton" && b.IsEffectivelyVisible);
            var detail = Assert.IsType<TurnInlayGeneratedContextViewItem>(resultToggle.CommandParameter);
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
            session.Messages = Enumerable.Range(0, 30).Select(i => CreateTestMessage($"line-{i}", TurnInlayMessageRole.Assistant,
                [new TurnInlayTextMessagePart($"History paragraph {i}\nRetained transcript content.")], new(null, null) { CompletedAt = DateTimeOffset.UnixEpoch })).ToArray();
            session.BackgroundActivities = [ShellActivity()];
            session.ReadShellOutput = (_, _, _, _) => Task.FromResult(new TurnInlayBackgroundShellOutputPage(Encoding.UTF8.GetBytes("shell output"), 12, 12, false));
            var control = new AgentSessionView { Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await WaitForTranscriptAsync(control);
            var viewer = control.FindControl<ScrollViewer>("TranscriptScrollViewer")!;
            await UserScrollToAsync(control, viewer, 0, settle: true);
            var before = viewer.Offset.Y;
            session.BackgroundActivities = [session.BackgroundActivities[0] with { Title = "Updated build" }, new("image", TurnInlayBackgroundActivityKind.Image, "Image", TurnInlayBackgroundActivityState.Running, null)];
            session.RaiseChanged(TurnInlaySessionChangeKind.ToolActivity);
            await WaitForTranscriptAsync(control);
            Assert.InRange(Math.Abs(viewer.Offset.Y - before), 0, 1);
            await UserScrollToAsync(control, viewer, Math.Max(0, viewer.Extent.Height - viewer.Viewport.Height), settle: true);
            session.BackgroundActivities = [.. session.BackgroundActivities, new("second-image", TurnInlayBackgroundActivityKind.Image, "Another image", TurnInlayBackgroundActivityState.Running, null)];
            session.RaiseChanged(TurnInlaySessionChangeKind.ToolActivity);
            await WaitForTranscriptAsync(control);
            Assert.InRange(Math.Abs(viewer.Offset.Y - (viewer.Extent.Height - viewer.Viewport.Height)), 0, 1);
            var shell = control.FindControl<ItemsControl>("BackgroundActivityItems")!.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && b.CommandParameter is TurnInlayBackgroundActivityViewItem);
            var point = shell.TranslatePoint(new Avalonia.Point(10, 10), window)!.Value;
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            await WaitForTranscriptAsync(control);
            var row = Assert.IsType<TurnInlayBackgroundActivityViewItem>(shell.CommandParameter);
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

    private static TurnInlayBackgroundActivity ShellActivity(string id = "shell")
    {
        var activity = new TurnInlayBackgroundActivity(id, TurnInlayBackgroundActivityKind.Shell, "Build sample", TurnInlayBackgroundActivityState.Running, DateTimeOffset.UnixEpoch);
        // The fake stands in for the Runtime boundary that owns this opaque identity.
        typeof(TurnInlayBackgroundActivity).GetProperty("ShellReadIdentity", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(activity, new object());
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
                return Task.FromResult(new TurnInlayBackgroundShellOutputPage(bytes.AsMemory((int)cursor, count), cursor + count,
                    cursor == 0 ? bytes.Length : bytes.Length + 100, false) { Command = "build --sample" });
            };
            var first = new TurnInlayBackgroundActivityViewItem(ShellActivity());
            var second = new TurnInlayBackgroundActivityViewItem(ShellActivity("second"));
            await TurnInlayBackgroundActivityPresentation.Toggle(first, session);
            await TurnInlayBackgroundActivityPresentation.Toggle(second, session);
            Assert.Equal(body, first.Output);
            Assert.Equal(body, second.Output);
            Assert.True(first.IsExpanded && second.IsExpanded);
            Assert.Equal("build --sample", first.Command);
            Assert.Equal(6, calls.Count);
            Assert.Equal(bytes.Length - 131072, calls[2].Limit);
            TurnInlayBackgroundActivityPresentation.Collapse(first);
            Assert.Empty(first.Output);
            Assert.Empty(first.Command);
            Assert.Null(first.ReadCancellation);
            Assert.True(second.IsExpanded);
            await TurnInlayBackgroundActivityPresentation.Toggle(first, session);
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
            var held = new TaskCompletionSource<TurnInlayBackgroundShellOutputPage>();
            CancellationToken token = default;
            session.ReadShellOutput = (_, _, _, cancellation) => { token = cancellation; return held.Task; };
            var control = new AgentSessionView { Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await WaitForTranscriptAsync(control);
            var vm = (AgentSessionViewViewModel)control.DataContext!;
            var row = Assert.Single(vm.BackgroundActivities);
            vm.ToggleBackgroundShell(row, session);
            Assert.True(row.IsExpanded);
            Task retirement = Task.CompletedTask;
            if (boundary == "collapse") TurnInlayBackgroundActivityPresentation.Collapse(row);
            if (boundary == "remove")
            {
                session.BackgroundActivities = [];
                session.RaiseChanged(TurnInlaySessionChangeKind.ToolActivity);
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
            ? Task.FromException<TurnInlayBackgroundShellOutputPage>(new IOException("private diagnostic"))
            : Task.FromResult(new TurnInlayBackgroundShellOutputPage(Encoding.UTF8.GetBytes("text"), condition == "no-progress" ? 0 : 4, 4, condition == "truncated"));
        var activity = condition == "unavailable"
            ? new TurnInlayBackgroundActivity("old", TurnInlayBackgroundActivityKind.Shell, "Old launch", TurnInlayBackgroundActivityState.Running, null)
            : ShellActivity();
        var row = new TurnInlayBackgroundActivityViewItem(activity);
        await TurnInlayBackgroundActivityPresentation.Toggle(row, session);
        Assert.Contains(condition == "truncated" ? "truncation" : "unavailable", row.ReadStatus, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("private", row.ReadStatus);
    }

    [Fact]
    public async Task BackgroundActiveRowsStayVisibleStableAndNavigableWhileReadyAndThinking()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady("parent");
            var child = new TurnInlaySessionReference("child", "parent", "Review", null, "general", null, "launch", "call");
            var lifecycle = CreateExactTaskLifecycle(child, "parent", "launch", "call", TurnInlayToolStatus.Running, DateTimeOffset.UnixEpoch) with { OriginBackground = true };
            var resumedChild = child with { SessionId = "resumed-child", SourceMessageId = "resume", SourceToolCallId = "resume-call" };
            var resumed = CreateExactTaskLifecycle(resumedChild, "parent", "resume", "resume-call", TurnInlayToolStatus.Running, DateTimeOffset.UnixEpoch, inputClassification: TurnInlayTaskInputClassification.Supplied) with { OriginBackground = true };
            session.ChildTaskLifecycles = [lifecycle, resumed];
            // Native launch has ended while its independently owned child is still running.
            session.Messages = [CreateTaskMessage("launch", "call", TurnInlayToolStatus.Completed, "Review", "input", "launched", null),
                CreateTaskMessage("resume", "resume-call", TurnInlayToolStatus.Completed, "Resume review", "input", "launched", null)];
            var activity = new TurnInlayBackgroundActivity("job", TurnInlayBackgroundActivityKind.Subagent, "Review", TurnInlayBackgroundActivityState.Running, DateTimeOffset.UnixEpoch, child) { TaskKey = new("parent", "launch", "call") };
            session.BackgroundActivities = [activity, new("resumed-job", TurnInlayBackgroundActivityKind.Subagent, "Resume review", TurnInlayBackgroundActivityState.Running, DateTimeOffset.UnixEpoch, resumedChild) { TaskKey = new("parent", "resume", "resume-call") }, ShellActivity(), new("image", TurnInlayBackgroundActivityKind.Image, "Draw sample", TurnInlayBackgroundActivityState.Running, null)];
            session.ReadShellOutput = (_, _, _, _) => Task.FromResult(new TurnInlayBackgroundShellOutputPage(Encoding.UTF8.GetBytes("output"), 6, 6, false));
            var control = new AgentSessionView();
            var started = new List<TurnInlaySessionBoundTask>();
            var finished = new List<TurnInlaySessionBoundTask>();
            control.TaskStarted += (_, args) => started.Add(args.Task);
            control.TaskFinished += (_, args) => finished.Add(args.Task);
            control.Session = session;
            var navigations = new List<string>();
            control.SessionNavigationRequested += (_, args) => navigations.Add(args.Request.Target.SessionId);
            var window = new Window { Width = 360, Height = 700, Content = control };
            window.Show();
            await WaitForTranscriptAsync(control);
            var vm = (AgentSessionViewViewModel)control.DataContext!;
            Assert.Equal(4, vm.BackgroundActivities.Count);
            Assert.Equal("child", Assert.Single(started).ChildSession.SessionId);
            Assert.Equal(2, control.SessionBoundTasks.Count);
            var row = vm.BackgroundActivities[0];
            var button = control.FindControl<ItemsControl>("BackgroundActivityItems")!.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && b.CommandParameter is TurnInlaySessionReference { SessionId: "child" });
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
            session.BackgroundActivities = [activity with { Title = "Updated review", State = TurnInlayBackgroundActivityState.WaitingForQuestion }, .. session.BackgroundActivities.Skip(1)];
            session.SetStateForTest(TurnInlaySessionState.Running, "Thinking");
            session.RaiseChanged(TurnInlaySessionChangeKind.ToolActivity | TurnInlaySessionChangeKind.State);
            await WaitForTranscriptAsync(control);
            Assert.Same(row, vm.BackgroundActivities[0]);
            Assert.True(button.IsFocused);
            Assert.Contains("Waiting for answer", AutomationProperties.GetName(button));
            Assert.Contains("Thinking", VisibleText(window));
            control.FeatureToggles = TurnInlayFeatureToggles.Default with { ShowChildSessions = false };
            await WaitForTranscriptAsync(control);
            Assert.Same(row, vm.BackgroundActivities[0]);
            Assert.False(row.CanNavigate);
            Assert.True(row.IsPassive);
            Assert.False(button.IsEffectivelyVisible);
            Assert.Equal(4, vm.BackgroundActivities.Count); // Disabling navigation does not hide work.
            session.BackgroundActivities = [activity with { State = TurnInlayBackgroundActivityState.Settled }];
            session.ChildTaskLifecycles = [lifecycle with { Status = TurnInlayToolStatus.Completed, IsCompacted = true }, resumed with { Status = TurnInlayToolStatus.Completed }];
            session.RaiseChanged(TurnInlaySessionChangeKind.ToolActivity);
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
    [InlineData(TurnInlayBackgroundOutcome.Completed, "Completed")]
    [InlineData(TurnInlayBackgroundOutcome.Error, "Failed")]
    [InlineData(TurnInlayBackgroundOutcome.Cancelled, "Cancelled")]
    [InlineData(TurnInlayBackgroundOutcome.Compacted, "Compacted — unfinished")]
    public async Task BackgroundResultQueuedReadyDisclosureAndConsumptionKeepFullBodyAndIdentity(TurnInlayBackgroundOutcome outcome, string label)
    {
        await _session.Dispatch(async () =>
        {
            var body = "Complete result\n" + new string('x', 9000) + "\nEND";
            var session = FakeSession.CreateReady();
            var notice = CreateTestMessage("result", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart(body) { IsSynthetic = true }],
                QueuedInputMetadata() with { BackgroundResult = new(TurnInlayBackgroundActivityKind.Shell, "Sample build", outcome) });
            session.Messages = [notice];
            var control = new AgentSessionView { Session = session };
            var window = new Window { Width = 360, Height = 700, Content = control };
            window.Show();
            await WaitForTranscriptAsync(control);
            var toggle = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "GeneratedContextToggleButton" && b.IsEffectivelyVisible);
            var detail = Assert.IsType<TurnInlayGeneratedContextViewItem>(toggle.CommandParameter);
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
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitForTranscriptAsync(control);
            Assert.Single(ReadViewModelMessages(control));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Border>(), b => b.Name == "QueuedBackgroundResultIndicator" && b.IsEffectivelyVisible);
            var consumed = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "GeneratedContextToggleButton" && b.IsEffectivelyVisible);
            var consumedDetail = Assert.IsType<TurnInlayGeneratedContextViewItem>(consumed.CommandParameter);
            Assert.Equal(detail.ExpansionKey, consumedDetail.ExpansionKey);
            Assert.Equal(body, consumedDetail.FullText);
            Assert.NotEqual(fingerprint, ReadRenderFingerprint(control, "result"));
            window.Close();
            await control.ResetAsync();
            return true;
        }, CancellationToken.None);
    }
}
