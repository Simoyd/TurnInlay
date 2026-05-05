using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using OpenCodeAvalonia.Controls;

namespace OpenCodeAvalonia.ZellijSampleHost.Tests;

public sealed class ZellijSampleHostTests : IDisposable
{
    private readonly HeadlessUnitTestSession _session = HeadlessUnitTestSession.StartNew(typeof(HeadlessZellijSampleHostTestApp));

    public void Dispose()
    {
        _session.Dispose();
    }

    [Fact]
    public void SettingsAcceptWorkspaceFlagAndFirstPositionalWorkspace()
    {
        var positional = ZellijSampleHostSettings.FromArgs(["C:\\sample-a"]);
        var flagged = ZellijSampleHostSettings.FromArgs(["C:\\ignored", "--workspace", "C:\\sample-b"]);

        Assert.Equal("C:\\sample-a", positional.WorkspacePath);
        Assert.Equal("C:\\sample-b", flagged.WorkspacePath);
    }

    [Fact]
    public async Task MainWindowComposesHostOwnedTabsAndVisibleOpenCodeControlsWithoutStartingSidecar()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.Show();
            await Task.Delay(50);

            Assert.Equal(2, window.Tabs.Count);
            Assert.Equal("stacked", window.CurrentArrangement.LayoutName);
            Assert.Equal(5, window.VisibleControls.Count);
            Assert.Empty(window.CurrentArrangement.HiddenPanes);
            Assert.Equal(5, window.GetVisualDescendants().OfType<OpenCodeControl>().Count());
            Assert.All(window.VisibleControls, control =>
            {
                Assert.Null(control.Session);
                Assert.NotNull(control.RuntimeConfiguration);
                Assert.Equal(Path.GetFullPath(workspace.Path), control.RuntimeConfiguration!.WorkspacePath);
                Assert.Null(control.RuntimeConfiguration.ServerEndpoint);
            });
            Assert.Contains("Hidden panes: 0", window.StatusText, StringComparison.Ordinal);

            var hiddenList = window.GetVisualDescendants().OfType<ListBox>().Single(listBox => AutomationProperties.GetName(listBox) == "Overflow hidden panes");
            Assert.Equal(0, hiddenList.ItemCount);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MainWindowCyclesLayoutsAndKeepsStartExplicit()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.Show();
            await Task.Delay(50);

            window.CycleLayout(1);

            Assert.Equal("stacked", window.CurrentArrangement.LayoutName);
            Assert.Equal(5, window.VisibleControls.Count);
            Assert.Empty(window.CurrentArrangement.HiddenPanes);
            Assert.All(window.VisibleControls, control => Assert.Null(control.Session));

            window.SelectTab(1);

            Assert.Equal("Workspace B", window.ActiveTab.Title);
            Assert.Equal(3, window.VisibleControls.Count);
            Assert.All(window.VisibleControls, control => Assert.Null(control.Session));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ConfigurePaneForStartRequiresExistingWorkspaceAndKeepsEndpointNull()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(() =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));

            Assert.True(window.ConfigurePaneForStart("a-1", out var errorMessage));
            Assert.Null(errorMessage);
            var control = window.Tabs[0].Panes[0].Control;
            Assert.Equal(Path.GetFullPath(workspace.Path), control.RuntimeConfiguration!.WorkspacePath);
            Assert.Null(control.RuntimeConfiguration.ServerEndpoint);
            Assert.Null(control.Session);

            window.Tabs[0].Panes[0].WorkspaceOverride = Path.Combine(workspace.Path, "missing");

            Assert.False(window.ConfigurePaneForStart("a-1", out errorMessage));
            Assert.Equal("Workspace path must be an existing directory.", errorMessage);
            Assert.Null(control.Session);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StartedPaneKeepsAppliedRuntimeConfigurationUntilResetStagesNextStart()
    {
        using var workspace = TemporaryDirectory.Create();
        using var nextWorkspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            var pane = window.Tabs[0].Panes[0];
            pane.ResetControlAsync = (_, _) => Task.CompletedTask;
            pane.StartControlAsync = (_, _) => Task.CompletedTask;

            await window.StartPaneAsync("a-1");

            Assert.True(pane.IsStarted);
            Assert.Equal(Path.GetFullPath(workspace.Path), pane.Control.RuntimeConfiguration!.WorkspacePath);

            window.Tabs[0].WorkspacePath = nextWorkspace.Path;
            window.SelectTab(0);

            Assert.True(pane.IsStarted);
            Assert.Equal(Path.GetFullPath(workspace.Path), pane.Control.RuntimeConfiguration!.WorkspacePath);
            Assert.Contains("Workspace changes pending after Reset/Start", window.StatusText, StringComparison.Ordinal);

            await window.ResetPaneAsync("a-1");

            Assert.False(pane.IsStarted);
            Assert.Equal(Path.GetFullPath(nextWorkspace.Path), pane.Control.RuntimeConfiguration!.WorkspacePath);
            Assert.Contains("workspace changes are staged for the next Start", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PaneStartAndResetHandlersSurfaceFailuresAndClearOperationGuard()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            var pane = window.Tabs[0].Panes[0];
            pane.ResetControlAsync = (_, _) => Task.CompletedTask;
            pane.StartControlAsync = (_, _) => throw new InvalidOperationException("fake startup failure");

            await window.StartPaneAsync("a-1");

            Assert.False(pane.IsStarted);
            Assert.False(pane.IsOperationInProgress);
            Assert.Contains("Failed to start Operator: fake startup failure", window.StatusText, StringComparison.Ordinal);

            pane.IsStarted = true;
            pane.ResetControlAsync = (_, _) => throw new InvalidOperationException("fake reset failure");

            await window.ResetPaneAsync("a-1");

            Assert.True(pane.IsStarted);
            Assert.False(pane.IsOperationInProgress);
            Assert.Contains("Failed to reset Operator: fake reset failure", window.StatusText, StringComparison.Ordinal);

            pane.IsOperationInProgress = true;
            await window.StartPaneAsync("a-1");

            Assert.Contains("already has a Start or Reset operation in progress", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PendingPaneOperationKeepsReRenderedButtonsDisabledAndPreservesFinalStatus()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.Show();
            await Task.Delay(50);

            var pane = window.Tabs[0].Panes[0];
            var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            pane.ResetControlAsync = (_, _) => Task.CompletedTask;
            pane.StartControlAsync = (_, _) => startGate.Task;

            var startTask = window.StartPaneAsync("a-1");
            await Task.Delay(50);

            window.SelectLayout("columns");

            var startButton = FindButton(window, "Start Operator");
            var resetButton = FindButton(window, "Reset Operator");
            Assert.False(startButton.IsEnabled);
            Assert.False(resetButton.IsEnabled);

            startGate.SetResult();
            await startTask;

            Assert.False(startButton.IsEnabled);
            Assert.True(resetButton.IsEnabled);
            Assert.Contains("Started Operator with workspace", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WindowCloseShutsDownStartedAndPendingPanesIncludingHiddenPanes()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.Show();
            await Task.Delay(50);
            window.SelectLayout("columns");

            var visibleStartedPane = window.Tabs[0].Panes.Single(pane => pane.Id == "a-1");
            var pendingPane = window.Tabs[0].Panes.Single(pane => pane.Id == "a-2");
            var hiddenPane = window.Tabs[1].Panes[0];
            var untouchedPane = window.Tabs[1].Panes[1];
            var shutdowns = new List<string>();

            foreach (var pane in new[] { visibleStartedPane, pendingPane, hiddenPane, untouchedPane })
            {
                pane.ShutdownControlAsync = (_, _) =>
                {
                    shutdowns.Add(pane.Id);
                    return Task.CompletedTask;
                };
            }

            visibleStartedPane.IsStarted = true;
            pendingPane.IsOperationInProgress = true;
            hiddenPane.IsStarted = true;

            Assert.DoesNotContain(hiddenPane.Control, window.GetVisualDescendants().OfType<OpenCodeControl>());

            window.Close();
            await Task.Delay(50);

            Assert.Contains("a-1", shutdowns);
            Assert.Contains("a-2", shutdowns);
            Assert.Contains(hiddenPane.Id, shutdowns);
            Assert.DoesNotContain(untouchedPane.Id, shutdowns);
            Assert.All(new[] { visibleStartedPane, pendingPane, hiddenPane }, pane =>
            {
                Assert.False(pane.IsStarted);
                Assert.False(pane.IsOperationInProgress);
            });

            return true;
        }, CancellationToken.None);
    }

    private static Button FindButton(Window window, string automationName)
    {
        return window.GetVisualDescendants()
            .OfType<Button>()
            .Single(button => string.Equals(AutomationProperties.GetName(button), automationName, StringComparison.Ordinal));
    }
}
