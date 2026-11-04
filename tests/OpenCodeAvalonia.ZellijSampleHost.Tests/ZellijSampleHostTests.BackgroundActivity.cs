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
                source.Control.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "GeneratedContextToggleButton" && b.IsEffectivelyVisible).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await WaitForRenderHydrationAsync(window);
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
