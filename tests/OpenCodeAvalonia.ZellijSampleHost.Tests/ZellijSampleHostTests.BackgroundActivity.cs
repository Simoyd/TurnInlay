using System.Reflection;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using OpenCodeAvalonia.Controls;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.ZellijSampleHost.Tests;

public sealed partial class ZellijSampleHostTests
{
    [Theory]
    [InlineData("existing", false, true)]
    [InlineData("existing", true, false)]
    [InlineData("running", false, false)]
    [InlineData("running", true, true)]
    [InlineData("pending", false, true)]
    [InlineData("pending", true, false)]
    public async Task SameChildFollowupKeepsMountedPaneApprovalOnlyUntilLastInvocationSettles(string openFrom, bool archived, bool settleRunningFirst)
    {
        using var workspace = TemporaryDirectory.Create();
        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            try
            {
                window.Show();
                await WaitForRenderHydrationAsync(window);
                var source = window.ActiveTab.Panes[0];
                var paneCount = window.ActiveTab.Panes.Count;
                var parent = new ZellijTestSession("followup-parent");
                var childSession = new ZellijTestSession("same-child");
                OpenCodeChildTaskLifecycle Invocation(string message, string call, bool resumed, OpenCodeToolStatus status)
                {
                    var origin = new OpenCodeTaskOrigin(parent.SessionId, message, call, childSession.SessionId, "general", true);
                    typeof(OpenCodeTaskOrigin).GetProperty("ChildTurnMessageId", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(origin, message + "-prompt");
                    var child = new OpenCodeSessionReference(childSession.SessionId, parent.SessionId, "Review", null, "general", null, message, call) { TaskOrigin = origin };
                    var task = CreateExactTaskLifecycle(child, parent.SessionId, message, call, status, DateTimeOffset.UnixEpoch.AddSeconds(resumed ? 1 : 0)) with
                    { OriginBackground = true, InputClassification = resumed ? OpenCodeTaskInputClassification.Supplied : OpenCodeTaskInputClassification.Fresh };
                    typeof(OpenCodeChildTaskLifecycle).GetProperty("ChildTurnMessageId", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(task, message + "-prompt");
                    typeof(OpenCodeChildTaskLifecycle).GetProperty("InvocationActivityAuthorized", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(task, true);
                    return task;
                }
                var running = Invocation("launch", "call", false, OpenCodeToolStatus.Running);
                var pending = Invocation("followup", "followup-call", true, OpenCodeToolStatus.Pending);
                void Publish(params OpenCodeChildTaskLifecycle[] tasks)
                {
                    parent.ChildTaskLifecycles = tasks;
                    parent.BackgroundActivities = tasks.Where(t => t.Status is OpenCodeToolStatus.Running or OpenCodeToolStatus.Pending)
                        .Select(t => new OpenCodeBackgroundActivity(t.SourceMessageId, OpenCodeBackgroundActivityKind.Subagent, "Review",
                            OpenCodeBackgroundActivityState.Running,
                            t.Timestamp, t.ChildSession) { TaskKey = new(parent.SessionId, t.SourceMessageId, t.ToolCallId) }).ToArray();
                    if (!archived) parent.SetMessages(tasks.Select(t => CreateAssistantTaskMessage(t.SourceMessageId, t.ToolCallId, OpenCodeToolStatus.Completed)).ToArray());
                    parent.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
                }
                source.Control.Session = parent;
                Publish(running);
                await WaitForRenderHydrationAsync(window);
                Button Row(string message) => source.Control.FindControl<ItemsControl>("BackgroundActivityItems")!.GetVisualDescendants().OfType<Button>()
                    .Single(b => b.IsEffectivelyVisible && b.CommandParameter is OpenCodeSessionReference r && r.SourceMessageId == message);
                if (openFrom == "existing") Row("launch").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                else Assert.Equal(paneCount, window.ActiveTab.Panes.Count);
                if (openFrom == "existing")
                {
                    var existing = window.ActiveTab.Panes.Single(p => p.RestoredSessionId == childSession.SessionId);
                    StubPaneLifecycle(existing);
                    await WaitUntilAsync(() => existing.IsStarted);
                    Assert.Equal(OpenCodeControlInteractionMode.Monitor, existing.Control.InteractionMode);
                }
                Publish(running, pending);
                await WaitForRenderHydrationAsync(window);
                Assert.Equal(2, source.Control.SessionBoundTasks.Count);
                Assert.All(source.Control.SessionBoundTasks, t => Assert.True(t.CanNavigate));
                if (openFrom == "existing")
                {
                    var existing = window.ActiveTab.Panes.Single(p => p.RestoredSessionId == childSession.SessionId);
                    Assert.True(existing.IsControlledSubagentNavigationPane);
                    Assert.Equal(OpenCodeControlInteractionMode.Monitor, existing.Control.InteractionMode);
                    Assert.False(existing.Control.AllowUserInput);
                    Assert.Equal("launch", existing.SubagentSessionReference!.SourceMessageId);
                }
                Row(openFrom == "pending" ? "followup" : "launch").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var pane = window.ActiveTab.Panes.Single(p => p.RestoredSessionId == childSession.SessionId);
                if (openFrom != "existing") { StubPaneLifecycle(pane); await WaitUntilAsync(() => pane.IsStarted); }
                Assert.Equal(openFrom == "pending" ? "followup" : "launch", pane.SubagentSessionReference!.SourceMessageId);
                pane.Control.Session = childSession;
                async Task AssertMonitorActions()
                {
                    await WaitForRenderHydrationAsync(window);
                    Assert.True(pane.IsControlledSubagentNavigationPane);
                    Assert.Equal(source.Id, pane.ControlledSubagentSourcePaneId);
                    Assert.Equal(OpenCodeControlInteractionMode.Monitor, pane.Control.InteractionMode);
                    Assert.False(pane.Control.AllowUserInput);
                    Assert.True(pane.Control.AllowMonitorChildSessionApprovalActions);
                    Assert.False(IsEffectivelyVisible(pane.Control.FindControl<TextBox>("ComposerTextBox")!));
                    childSession.SetPendingApproval("approval-" + childSession.SubmittedPromptCount);
                    await WaitForRenderHydrationAsync(window);
                    var approve = pane.Control.FindControl<Button>("ApprovalOnceButton")!;
                    Assert.True(approve.IsEffectivelyVisible);
                    approve.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await WaitUntilAsync(() => childSession.PendingApproval is null);
                    Assert.Equal(OpenCodeApprovalReply.Once, childSession.LastApprovalDecision!.Reply);
                    childSession.PendingQuestion = new("question", childSession.SessionId,
                        [new("Choice", "Continue?", [new("Yes", "Continue")], false, false)], "child-call", "child-message");
                    childSession.RaiseChanged(OpenCodeSessionChangeKind.Question);
                    await WaitForRenderHydrationAsync(window);
                    Assert.False(IsEffectivelyVisible(pane.Control.FindControl<Border>("QuestionCard")!));
                    pane.Control.FindControl<Button>("QuestionSubmitButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    pane.Control.FindControl<Button>("QuestionRejectButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await Assert.ThrowsAsync<InvalidOperationException>(() => pane.Control.SubmitPromptAsync("must not submit"));
                    Assert.Equal(0, childSession.SubmittedPromptCount);
                    Assert.Equal(0, childSession.QuestionMutationCount);
                    childSession.PendingQuestion = null;
                    childSession.RaiseChanged(OpenCodeSessionChangeKind.Question);
                }
                await AssertMonitorActions();
                foreach (var message in new[] { "followup", "launch" })
                {
                    Row(message).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.Equal(paneCount + 1, window.ActiveTab.Panes.Count);
                    Assert.Contains("Focused existing pane", window.StatusText, StringComparison.Ordinal);
                }
                Publish(settleRunningFirst ? running with { Status = OpenCodeToolStatus.Completed } : running,
                    settleRunningFirst ? pending : pending with { Status = OpenCodeToolStatus.Completed });
                await AssertMonitorActions();
                Assert.Equal(settleRunningFirst ? "followup" : "launch", pane.SubagentSessionReference!.SourceMessageId);
                Publish(running with { Status = OpenCodeToolStatus.Completed }, pending with { Status = OpenCodeToolStatus.Completed });
                await WaitForRenderHydrationAsync(window);
                Assert.False(pane.IsControlledSubagentNavigationPane);
                Assert.Equal(OpenCodeControlInteractionMode.Interactive, pane.Control.InteractionMode);
                Assert.True(pane.Control.AllowUserInput);
                Assert.False(pane.Control.AllowMonitorChildSessionApprovalActions);
                Assert.Equal(paneCount + 1, window.ActiveTab.Panes.Count);
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BackgroundActivityButtonUsesExistingMonitorPaneIncludingArchivedParent(bool archived)
    {
        using var workspace = TemporaryDirectory.Create();
        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            try
            {
                window.Show();
                await WaitForRenderHydrationAsync(window);
                var source = window.ActiveTab.Panes[0];
                var paneCount = window.ActiveTab.Panes.Count;
                var session = new ZellijTestSession("background-parent");
                var origin = new OpenCodeTaskOrigin(session.SessionId, "launch", "call", "background-child", "general", true);
                typeof(OpenCodeTaskOrigin).GetProperty("ChildTurnMessageId", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(origin, "child-prompt");
                var child = new OpenCodeSessionReference("background-child", session.SessionId, "Review", null, "general", null, "launch", "call") { TaskOrigin = origin };
                var lifecycle = CreateExactTaskLifecycle(child, session.SessionId, "launch", "call", OpenCodeToolStatus.Running, DateTimeOffset.UnixEpoch) with { OriginAgent = "general", OriginBackground = true };
                typeof(OpenCodeChildTaskLifecycle).GetProperty("ChildTurnMessageId", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(lifecycle, "child-prompt");
                typeof(OpenCodeChildTaskLifecycle).GetProperty("InvocationActivityAuthorized", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(lifecycle, true);
                session.ChildTaskLifecycles = [lifecycle];
                if (!archived) session.SetMessages(CreateAssistantTaskMessage("launch", "call", OpenCodeToolStatus.Completed));
                session.BackgroundActivities = [new("job", OpenCodeBackgroundActivityKind.Subagent, "Review", OpenCodeBackgroundActivityState.Running, DateTimeOffset.UnixEpoch, child) { TaskKey = new(session.SessionId, "launch", "call") }];
                source.Control.Session = session;
                await WaitForRenderHydrationAsync(window);
                await WaitUntilAsync(() => source.Control.SessionBoundTasks.Count == 1);
                await WaitForPreparedTranscriptAsync(source.Control);
                Button ActivityButton() => source.Control.FindControl<ItemsControl>("BackgroundActivityItems")!.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && b.CommandParameter is OpenCodeSessionReference);
                Assert.Equal(paneCount, window.ActiveTab.Panes.Count); // Activity does not auto-open a pane.
                ActivityButton().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var pane = window.ActiveTab.Panes.Single(p => p.RestoredSessionId == child.SessionId);
                StubPaneLifecycle(pane);
                await WaitUntilAsync(() => pane.IsStarted);
                Assert.True(pane.IsControlledSubagentNavigationPane);
                Assert.Equal(OpenCodeControlInteractionMode.Monitor, pane.Control.InteractionMode);
                Assert.False(pane.Control.AllowUserInput);
                Assert.True(pane.Control.AllowMonitorChildSessionApprovalActions);
                ActivityButton().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal(paneCount + 1, window.ActiveTab.Panes.Count);
                Assert.Contains("Focused existing pane", window.StatusText, StringComparison.Ordinal);
                // A visible contradictory source must not use the archived-source exception.
                session.SetMessages(new OpenCodeMessage("launch", OpenCodeMessageRole.Assistant, DateTimeOffset.UnixEpoch,
                    [new OpenCodeTextMessagePart("Not a task launch")], new(null, null), [], OpenCodeMessageActionAvailability.None));
                session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
                await WaitForRenderHydrationAsync(window);
                Assert.Empty(source.Control.SessionBoundTasks);
                Assert.DoesNotContain(source.Control.FindControl<ItemsControl>("BackgroundActivityItems")!.GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible && b.CommandParameter is OpenCodeSessionReference);
                // Settled notices continue through the same host navigation route, never resume a child.
                session.BackgroundActivities = [];
                session.ChildTaskLifecycles = [lifecycle with { Status = OpenCodeToolStatus.Completed }];
                session.SetMessages(new OpenCodeMessage("result", OpenCodeMessageRole.User, DateTimeOffset.UnixEpoch,
                    [new OpenCodeTextMessagePart("Complete result") { IsSynthetic = true }], new(null, null) { BackgroundResult = new(OpenCodeBackgroundActivityKind.Subagent, "Review", OpenCodeBackgroundOutcome.Completed, child) }, [], OpenCodeMessageActionAvailability.Copy));
                session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
                await WaitForRenderHydrationAsync(window);
                await WaitForPreparedTranscriptAsync(source.Control);
                source.Control.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "GeneratedContextToggleButton" && b.IsEffectivelyVisible).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await WaitForRenderHydrationAsync(window);
                await WaitForPreparedTranscriptAsync(source.Control);
                var resultButton = source.Control.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && Equals(b.Content, "Open child session"));
                resultButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal(paneCount + 1, window.ActiveTab.Panes.Count);
                Assert.Contains("Focused existing pane", window.StatusText, StringComparison.Ordinal);
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }
}
