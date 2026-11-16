using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenCodeAvalonia.Controls;
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace OpenCodeAvalonia.ZellijSampleHost.Tests;

public sealed partial class ZellijSampleHostTests
{
    [Fact]
    public async Task StackedSelectionSupersedesHeldHydrationWithoutTouchingVisibleSibling()
    {
        using var workspace = TemporaryDirectory.Create();
        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new(workspace.Path));
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            try
            {
                StubSeededPaneLifecycle(window);
                window.Show();
                await WaitForDefaultStartupAsync(window);
                window.SelectLayout("stacked");
                await WaitForRenderHydrationAsync(window);
                var operatorControl = window.Tabs[0].Panes[0].Control;
                var operatorHost = operatorControl.Parent;
                var detached = 0;
                operatorControl.DetachedFromVisualTree += (_, _) => detached++;
                var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var blockedGeneration = 0L;
                window.RenderHydrationGateForTesting = context =>
                {
                    if (context.PaneId == "a-3" && blockedGeneration == 0)
                    {
                        blockedGeneration = context.Generation;
                        entered.TrySetResult();
                        return release.Task;
                    }

                    return Task.CompletedTask;
                };

                FindButton(window, "Select stacked pane Planner").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await entered.Task.WaitAsync(TimeSpan.FromSeconds(2));
                var staleHydration = window.LatestRenderHydrationForTesting;
                Assert.Equal(new[] { "a-1" }, GetMountedPaneIds(window));
                Assert.Equal(new[] { "a-3" }, window.PlaceholderPaneIdsForTesting);
                FindButton(window, "Select stacked pane Reviewer").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await WaitForRenderHydrationAsync(window);
                release.TrySetResult();
                await staleHydration.WaitAsync(TimeSpan.FromSeconds(2));

                Assert.True(window.RenderGenerationForTesting > blockedGeneration);
                Assert.True(window.StaleHydrationDropCountForTesting > 0);
                Assert.Equal(new[] { "a-1", "a-2" }, GetMountedPaneIds(window));
                Assert.Null(window.Tabs[0].Panes[2].Control.Parent);
                Assert.Same(operatorHost, operatorControl.Parent);
                Assert.Equal(0, detached);
                AssertHostRetainsOnlyCurrentPaneSlots(window, 2);
            }
            finally
            {
                release.TrySetResult();
                window.RenderHydrationGateForTesting = null;
                await CloseShownWindowAndDrainAsync(window);
            }

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RepeatedStackSelectionReleasesOutgoingSlotsAndClosedPaneSubscriptions()
    {
        using var workspace = TemporaryDirectory.Create();
        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new(workspace.Path));
            StubSeededPaneLifecycle(window, createVisibleSessions: true);
            foreach (var pane in window.Tabs.SelectMany(tab => tab.Panes))
            {
                pane.ShutdownControlAsync = static (control, token) => control.ShutdownAsync(token);
            }

            window.Show();
            try
            {
                var result = await ExerciseStackSlotRetirementAsync(window);
                CollectRetiredStackObjects();
                Assert.All(result.Retired, reference => Assert.False(reference.IsAlive));
                await CloseShownWindowAndDrainAsync(window);
                Assert.All(result.Sessions, session => Assert.Equal(0, session.ChangedSubscriberCount));
            }
            finally
            {
                if (window.IsVisible) await CloseShownWindowAndDrainAsync(window);
            }

            return true;
        }, CancellationToken.None);
    }

    private static async Task<(ZellijTestSession[] Sessions, WeakReference[] Retired)> ExerciseStackSlotRetirementAsync(MainWindow window)
    {
        await WaitForDefaultStartupAsync(window);
        window.SelectLayout("stacked");
        await WaitForRenderHydrationAsync(window);
        var sessions = window.Tabs.SelectMany(tab => tab.Panes).Select(pane => Assert.IsType<ZellijTestSession>(pane.Control.Session)).ToArray();
        var subscribers = sessions.Select(session => session.ChangedSubscriberCount).ToArray();
        Assert.All(subscribers, count => Assert.True(count > 0));
        var retired = new List<WeakReference>();
        for (var iteration = 0; iteration < 8; iteration++)
        {
            var outgoingId = iteration % 2 == 0 ? "a-2" : "a-3";
            retired.Add(CaptureWeakReference(window.Tabs[0].Panes.Single(pane => pane.Id == outgoingId).Control.Parent!));
            FindButton(window, iteration % 2 == 0 ? "Select stacked pane Planner" : "Select stacked pane Reviewer")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForRenderHydrationAsync(window);
            Assert.Equal(subscribers, sessions.Select(session => session.ChangedSubscriberCount));
            AssertHostRetainsOnlyCurrentPaneSlots(window, 2);
        }

        retired.Add(CaptureWeakReference(window.Tabs[0].Panes.Single(pane => pane.Id == "a-3")));
        retired.Add(CaptureWeakReference(window.Tabs[0].Panes.Single(pane => pane.Id == "a-3").Control));
        await window.ClosePaneAsync("a-3");
        await WaitForRenderHydrationAsync(window);
        Assert.Equal(0, sessions[2].ChangedSubscriberCount);
        Assert.DoesNotContain(window.Tabs[0].Panes, pane => pane.Id == "a-3");
        AssertHostRetainsOnlyCurrentPaneSlots(window, 2);
        return (sessions, retired.ToArray());
    }

    [Fact]
    public async Task ReplacedStackContainerAndPlaceholderCanBeCollectedWhileWindowRemainsOpen()
    {
        using var workspace = TemporaryDirectory.Create();
        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            try
            {
                var result = await ExerciseStackContainerRetirementAsync(window);
                CollectRetiredStackObjects();
                Assert.False(result.Stack.IsAlive);
                Assert.False(result.Placeholder.IsAlive);
            }
            finally
            {
                await CloseShownWindowAndDrainAsync(window);
            }

            return true;
        }, CancellationToken.None);
    }

    private static async Task<(WeakReference Stack, WeakReference Placeholder)> ExerciseStackContainerRetirementAsync(MainWindow window)
    {
        await WaitForDefaultStartupAsync(window);
        window.SelectLayout("stacked");
        await WaitForRenderHydrationAsync(window);
        var stack = CaptureWeakReference(FindControl<Grid>(window, "Stacked pane group stacked:slot.2"));
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        window.RenderHydrationGateForTesting = _ => { entered.TrySetResult(); return release.Task; };
        try
        {
            FindButton(window, "Select stacked pane Planner").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(2));
            var placeholder = CaptureWeakReference(FindControl<Border>(window, "Sample pane placeholder Planner"));
            release.SetResult();
            await WaitForRenderHydrationAsync(window);
            window.SelectLayout("vertical3");
            await WaitForRenderHydrationAsync(window);
            AssertHostRetainsOnlyCurrentPaneSlots(window, 5);
            return (stack, placeholder);
        }
        finally
        {
            release.TrySetResult();
            window.RenderHydrationGateForTesting = null;
        }
    }

    private static void AssertHostRetainsOnlyCurrentPaneSlots(MainWindow window, int count)
    {
        IDictionary ReadMap(string name) => Assert.IsAssignableFrom<IDictionary>(typeof(MainWindow).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window));
        var slots = ReadMap("_paneSlotHosts");
        Assert.Equal(count, slots.Count);
        Assert.Equal(count, ReadMap("_mountedPaneControls").Count);
        Assert.Empty(ReadMap("_panePlaceholderStatusBlocks"));
        var visible = window.GetVisualDescendants().ToHashSet();
        Assert.All(slots.Values.Cast<Border>(), slot => Assert.Contains(slot, visible));
        foreach (var badges in ReadMap("_paneActivityBadges").Values.Cast<IEnumerable<TextBlock>>())
        {
            Assert.All(badges, badge => Assert.Contains(badge, visible));
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CaptureWeakReference(object target) => new(target);

    private static void CollectRetiredStackObjects()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }
}
