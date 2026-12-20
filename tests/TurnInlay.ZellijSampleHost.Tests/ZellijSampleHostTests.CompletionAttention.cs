using Avalonia.Controls;
using Avalonia.Threading;
using TurnInlay.Core;

namespace TurnInlay.ZellijSampleHost.Tests;

public sealed partial class ZellijSampleHostTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WorkspaceIdleCompletionWaitsForBackgroundFinal(bool hidden)
    {
        using var workspace = TemporaryDirectory.Create();
        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SelectLayout("stacked");
            window.Show();
            try
            {
                await WaitForDefaultStartupAsync(window);
                await WaitForRenderHydrationAsync(window);
                var mounted = GetMountedPaneIds(window);
                var pane = window.Tabs[0].Panes.First(pane => mounted.Contains(pane.Id) != hidden);
                var session = new ZellijTestSession("completion-pane");
                var user = new TurnInlayMessage("user", TurnInlayMessageRole.User, DateTimeOffset.UtcNow,
                    [new TurnInlayTextMessagePart("work")], new(null, null), [], TurnInlayMessageActionAvailability.None);
                var interim = user with { Id = "interim", Role = TurnInlayMessageRole.Assistant,
                    Metadata = new(null, null) { CompletedAt = DateTimeOffset.UtcNow, FinishReason = "stop" } };
                var result = user with { Id = "result", Role = TurnInlayMessageRole.System,
                    Metadata = new(null, null) { BackgroundResult = new(TurnInlayBackgroundActivityKind.Shell, "Build", TurnInlayBackgroundOutcome.Completed) } };
                session.SetMessages(user);
                pane.Control.Session = session;
                await WaitForRenderHydrationAsync(window);
                FindButton(window, "Select workspace Workspace A").Focus();
                session.BackgroundActivities = [new("job", TurnInlayBackgroundActivityKind.Shell, "Build", TurnInlayBackgroundActivityState.Running, null)
                    { CompletionMessageId = result.Id }];
                session.SetMessages(user, interim);
                session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
                await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
                Assert.False(pane.Control.HasUnreadOperatorInput);
                Assert.False(pane.HasUnreadOperatorInput);
                Assert.Empty(FindControls<Border>(window, "Unread operator input in Workspace A"));

                session.BackgroundActivities = [];
                session.SetMessages(user, interim, result);
                session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
                await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
                Assert.False(pane.HasUnreadOperatorInput);
                Assert.Empty(FindControls<Border>(window, "Unread operator input in Workspace A"));

                session.SetMessages(user, interim, result, interim with { Id = "final" });
                session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
                await WaitUntilAsync(() => pane.HasUnreadOperatorInput);
                Assert.True(pane.Control.HasUnreadOperatorInput);
                Assert.Single(FindControls<Border>(window, "Unread operator input in Workspace A"));

                session.SetState(TurnInlaySessionState.Running, "Working again");
                await WaitUntilAsync(() => !pane.HasUnreadOperatorInput);
                Assert.Empty(FindControls<Border>(window, "Unread operator input in Workspace A"));
                session.SetState(TurnInlaySessionState.Ready, "Ready");
            }
            finally { await CloseShownWindowAndDrainAsync(window); }
            return true;
        }, CancellationToken.None);
    }
}
