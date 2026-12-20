using System.Reflection;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using TurnInlay.Controls;
using TurnInlay.Core;

namespace TurnInlay.ZellijSampleHost.Tests;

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
                TurnInlayChildTaskLifecycle Invocation(string message, string call, bool resumed, TurnInlayToolStatus status)
                {
                    var origin = new TurnInlayTaskOrigin(parent.SessionId, message, call, childSession.SessionId, "general", true);
                    typeof(TurnInlayTaskOrigin).GetProperty("ChildTurnMessageId", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(origin, message + "-prompt");
                    var child = new TurnInlaySessionReference(childSession.SessionId, parent.SessionId, "Review", null, "general", null, message, call) { TaskOrigin = origin };
                    var task = CreateExactTaskLifecycle(child, parent.SessionId, message, call, status, DateTimeOffset.UnixEpoch.AddSeconds(resumed ? 1 : 0)) with
                    { OriginBackground = true, InputClassification = resumed ? TurnInlayTaskInputClassification.Supplied : TurnInlayTaskInputClassification.Fresh };
                    typeof(TurnInlayChildTaskLifecycle).GetProperty("ChildTurnMessageId", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(task, message + "-prompt");
                    typeof(TurnInlayChildTaskLifecycle).GetProperty("InvocationActivityAuthorized", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(task, true);
                    return task;
                }
                var running = Invocation("launch", "call", false, TurnInlayToolStatus.Running);
                var pending = Invocation("followup", "followup-call", true, TurnInlayToolStatus.Pending);
                void Publish(params TurnInlayChildTaskLifecycle[] tasks)
                {
                    parent.ChildTaskLifecycles = tasks;
                    parent.BackgroundActivities = tasks.Where(t => t.Status is TurnInlayToolStatus.Running or TurnInlayToolStatus.Pending)
                        .Select(t => new TurnInlayBackgroundActivity(t.SourceMessageId, TurnInlayBackgroundActivityKind.Subagent, "Review",
                            TurnInlayBackgroundActivityState.Running,
                            t.Timestamp, t.ChildSession) { TaskKey = new(parent.SessionId, t.SourceMessageId, t.ToolCallId) }).ToArray();
                    if (!archived) parent.SetMessages(tasks.Select(t => CreateAssistantTaskMessage(t.SourceMessageId, t.ToolCallId, TurnInlayToolStatus.Completed)).ToArray());
                    parent.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
                }
                source.Control.Session = parent;
                Publish(running);
                await WaitForRenderHydrationAsync(window);
                Button Row(string message) => source.Control.FindControl<ItemsControl>("BackgroundActivityItems")!.GetVisualDescendants().OfType<Button>()
                    .Single(b => b.IsEffectivelyVisible && b.CommandParameter is TurnInlaySessionReference r && r.SourceMessageId == message);
                if (openFrom == "existing") Row("launch").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                else Assert.Equal(paneCount, window.ActiveTab.Panes.Count);
                if (openFrom == "existing")
                {
                    var existing = window.ActiveTab.Panes.Single(p => p.RestoredSessionId == childSession.SessionId);
                    StubPaneLifecycle(existing);
                    await WaitUntilAsync(() => existing.IsStarted);
                    Assert.Equal(AgentSessionViewInteractionMode.Monitor, existing.Control.InteractionMode);
                }
                Publish(running, pending);
                await WaitForRenderHydrationAsync(window);
                Assert.Equal(2, source.Control.SessionBoundTasks.Count);
                Assert.All(source.Control.SessionBoundTasks, t => Assert.True(t.CanNavigate));
                if (openFrom == "existing")
                {
                    var existing = window.ActiveTab.Panes.Single(p => p.RestoredSessionId == childSession.SessionId);
                    Assert.True(existing.IsControlledSubagentNavigationPane);
                    Assert.Equal(AgentSessionViewInteractionMode.Monitor, existing.Control.InteractionMode);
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
                    Assert.Equal(AgentSessionViewInteractionMode.Monitor, pane.Control.InteractionMode);
                    Assert.False(pane.Control.AllowUserInput);
                    Assert.True(pane.Control.AllowMonitorChildSessionApprovalActions);
                    Assert.False(IsEffectivelyVisible(pane.Control.FindControl<TextBox>("ComposerTextBox")!));
                    childSession.SetPendingApproval("approval-" + childSession.SubmittedPromptCount);
                    await WaitForRenderHydrationAsync(window);
                    var approve = pane.Control.FindControl<Button>("ApprovalOnceButton")!;
                    Assert.True(approve.IsEffectivelyVisible);
                    approve.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await WaitUntilAsync(() => childSession.PendingApproval is null);
                    Assert.Equal(TurnInlayApprovalReply.Once, childSession.LastApprovalDecision!.Reply);
                    childSession.PendingQuestion = new("question", childSession.SessionId,
                        [new("Choice", "Continue?", [new("Yes", "Continue")], false, false)], "child-call", "child-message");
                    childSession.RaiseChanged(TurnInlaySessionChangeKind.Question);
                    await WaitForRenderHydrationAsync(window);
                    Assert.False(IsEffectivelyVisible(pane.Control.FindControl<Border>("QuestionCard")!));
                    pane.Control.FindControl<Button>("QuestionSubmitButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    pane.Control.FindControl<Button>("QuestionRejectButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await Assert.ThrowsAsync<InvalidOperationException>(() => pane.Control.SubmitPromptAsync("must not submit"));
                    Assert.Equal(0, childSession.SubmittedPromptCount);
                    Assert.Equal(0, childSession.QuestionMutationCount);
                    childSession.PendingQuestion = null;
                    childSession.RaiseChanged(TurnInlaySessionChangeKind.Question);
                }
                await AssertMonitorActions();
                foreach (var message in new[] { "followup", "launch" })
                {
                    Row(message).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.Equal(paneCount + 1, window.ActiveTab.Panes.Count);
                    Assert.Contains("Focused existing pane", window.StatusText, StringComparison.Ordinal);
                }
                Publish(settleRunningFirst ? running with { Status = TurnInlayToolStatus.Completed } : running,
                    settleRunningFirst ? pending : pending with { Status = TurnInlayToolStatus.Completed });
                await AssertMonitorActions();
                Assert.Equal(settleRunningFirst ? "followup" : "launch", pane.SubagentSessionReference!.SourceMessageId);
                Publish(running with { Status = TurnInlayToolStatus.Completed }, pending with { Status = TurnInlayToolStatus.Completed });
                await WaitForRenderHydrationAsync(window);
                Assert.False(pane.IsControlledSubagentNavigationPane);
                Assert.Equal(AgentSessionViewInteractionMode.Interactive, pane.Control.InteractionMode);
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
                var origin = new TurnInlayTaskOrigin(session.SessionId, "launch", "call", "background-child", "general", true);
                typeof(TurnInlayTaskOrigin).GetProperty("ChildTurnMessageId", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(origin, "child-prompt");
                var child = new TurnInlaySessionReference("background-child", session.SessionId, "Review", null, "general", null, "launch", "call") { TaskOrigin = origin };
                var lifecycle = CreateExactTaskLifecycle(child, session.SessionId, "launch", "call", TurnInlayToolStatus.Running, DateTimeOffset.UnixEpoch) with { OriginAgent = "general", OriginBackground = true };
                typeof(TurnInlayChildTaskLifecycle).GetProperty("ChildTurnMessageId", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(lifecycle, "child-prompt");
                typeof(TurnInlayChildTaskLifecycle).GetProperty("InvocationActivityAuthorized", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(lifecycle, true);
                session.ChildTaskLifecycles = [lifecycle];
                if (!archived) session.SetMessages(CreateAssistantTaskMessage("launch", "call", TurnInlayToolStatus.Completed));
                session.BackgroundActivities = [new("job", TurnInlayBackgroundActivityKind.Subagent, "Review", TurnInlayBackgroundActivityState.Running, DateTimeOffset.UnixEpoch, child) { TaskKey = new(session.SessionId, "launch", "call") }];
                source.Control.Session = session;
                await WaitForRenderHydrationAsync(window);
                await WaitUntilAsync(() => source.Control.SessionBoundTasks.Count == 1);
                await WaitForPreparedTranscriptAsync(source.Control);
                Button ActivityButton() => source.Control.FindControl<ItemsControl>("BackgroundActivityItems")!.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && b.CommandParameter is TurnInlaySessionReference);
                Assert.Equal(paneCount, window.ActiveTab.Panes.Count); // Activity does not auto-open a pane.
                ActivityButton().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var pane = window.ActiveTab.Panes.Single(p => p.RestoredSessionId == child.SessionId);
                StubPaneLifecycle(pane);
                await WaitUntilAsync(() => pane.IsStarted);
                Assert.True(pane.IsControlledSubagentNavigationPane);
                Assert.Equal(AgentSessionViewInteractionMode.Monitor, pane.Control.InteractionMode);
                Assert.False(pane.Control.AllowUserInput);
                Assert.True(pane.Control.AllowMonitorChildSessionApprovalActions);
                ActivityButton().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal(paneCount + 1, window.ActiveTab.Panes.Count);
                Assert.Contains("Focused existing pane", window.StatusText, StringComparison.Ordinal);
                // A visible contradictory source must not use the archived-source exception.
                session.SetMessages(new TurnInlayMessage("launch", TurnInlayMessageRole.Assistant, DateTimeOffset.UnixEpoch,
                    [new TurnInlayTextMessagePart("Not a task launch")], new(null, null), [], TurnInlayMessageActionAvailability.None));
                session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
                await WaitForRenderHydrationAsync(window);
                Assert.Empty(source.Control.SessionBoundTasks);
                Assert.DoesNotContain(source.Control.FindControl<ItemsControl>("BackgroundActivityItems")!.GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible && b.CommandParameter is TurnInlaySessionReference);
                // Settled notices continue through the same host navigation route, never resume a child.
                session.BackgroundActivities = [];
                session.ChildTaskLifecycles = [lifecycle with { Status = TurnInlayToolStatus.Completed }];
                session.SetMessages(new TurnInlayMessage("result", TurnInlayMessageRole.User, DateTimeOffset.UnixEpoch,
                    [new TurnInlayTextMessagePart("Complete result") { IsSynthetic = true }], new(null, null) { BackgroundResult = new(TurnInlayBackgroundActivityKind.Subagent, "Review", TurnInlayBackgroundOutcome.Completed, child) }, [], TurnInlayMessageActionAvailability.Copy));
                session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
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
