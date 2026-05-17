using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Layout;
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

            Assert.DoesNotContain(
                window.GetVisualDescendants().OfType<ListBox>(),
                listBox => AutomationProperties.GetName(listBox) == "Overflow hidden panes");

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.Show();
            await Task.Delay(50);

            Assert.False(window.WorkspaceHeadersOnLeft);
            Assert.NotNull(FindControl<Border>(window, "Fixed workspace bar controls"));
            Assert.True(FindControl<Border>(window, "Top workspace tabs").IsVisible);
            Assert.False(FindControl<Border>(window, "Left workspace list").IsVisible);
            Assert.Equal(Orientation.Horizontal, FindControl<StackPanel>(window, "Workspace header buttons").Orientation);
            Assert.NotNull(FindButton(window, "Toggle workspace headers top or left"));
            Assert.NotNull(FindButton(window, "Add pane to active sample tab"));
            Assert.NotNull(FindControl<ComboBox>(window, "Zellij swap layout selector"));
            Assert.NotNull(FindButton(window, "Edit active workspace path"));
            Assert.NotNull(FindButton(window, "Edit workspace path for Workspace A"));
            Assert.NotNull(FindButton(window, "Edit workspace path for Workspace B"));
            var paneFrame = FindControl<Border>(window, "Sample pane layout frame");
            Assert.Equal(1, Grid.GetRow(paneFrame));
            Assert.Equal(1, Grid.GetRowSpan(paneFrame));
            Assert.Equal(0, Grid.GetColumn(paneFrame));
            Assert.Equal(2, Grid.GetColumnSpan(paneFrame));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => AutomationProperties.GetName(button) == "Previous Zellij layout");
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => AutomationProperties.GetName(button) == "Next Zellij layout");
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Zellij sample host");
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), text => text.Text?.StartsWith("Host-owned tabs", StringComparison.Ordinal) == true);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceHeaderToggleMovesHeadersToLeftRailAndPreservesPaneState()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.Show();
            await Task.Delay(50);

            FindButton(window, "Toggle workspace headers top or left").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.True(window.WorkspaceHeadersOnLeft);
            Assert.False(FindControl<Border>(window, "Top workspace tabs").IsVisible);
            Assert.True(FindControl<Border>(window, "Left workspace list").IsVisible);
            Assert.Equal(Orientation.Vertical, FindControl<StackPanel>(window, "Workspace header buttons").Orientation);
            var paneFrame = FindControl<Border>(window, "Sample pane layout frame");
            Assert.Equal(0, Grid.GetRow(paneFrame));
            Assert.Equal(2, Grid.GetRowSpan(paneFrame));
            Assert.Equal(1, Grid.GetColumn(paneFrame));
            Assert.Equal(1, Grid.GetColumnSpan(paneFrame));
            Assert.Equal("Workspace A", window.ActiveTab.Title);
            Assert.Equal("stacked", window.CurrentArrangement.LayoutName);
            Assert.Equal(5, window.VisibleControls.Count);
            Assert.All(window.VisibleControls, control => Assert.Null(control.Session));

            FindButton(window, "Toggle workspace headers top or left").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.False(window.WorkspaceHeadersOnLeft);
            Assert.True(FindControl<Border>(window, "Top workspace tabs").IsVisible);
            Assert.False(FindControl<Border>(window, "Left workspace list").IsVisible);
            Assert.Equal(Orientation.Horizontal, FindControl<StackPanel>(window, "Workspace header buttons").Orientation);
            Assert.Equal(1, Grid.GetRow(paneFrame));
            Assert.Equal(1, Grid.GetRowSpan(paneFrame));
            Assert.Equal(0, Grid.GetColumn(paneFrame));
            Assert.Equal(2, Grid.GetColumnSpan(paneFrame));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceEditorDialogContainsTypablePathAndBrowseAffordance()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.Show();
            var dialog = window.CreateWorkspaceEditorDialogForTesting(0);
            dialog.Show();
            await Task.Delay(50);

            var pathBox = FindControl<TextBox>(dialog, "Workspace path editor for Workspace A");
            Assert.Equal(workspace.Path, pathBox.Text);
            Assert.NotNull(FindButton(dialog, "Browse workspace folder for Workspace A"));
            Assert.NotNull(FindButton(dialog, "Apply workspace path for Workspace A"));
            Assert.NotNull(FindButton(dialog, "Cancel workspace path edit for Workspace A"));
            Assert.NotNull(FindControl<TextBlock>(dialog, "Workspace browse status for Workspace A"));

            dialog.Close();
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceEditorBrowseFailureKeepsDialogUsableAndReportsStatus()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.WorkspaceFolderPickerForTesting = (_, _) => throw new InvalidOperationException("picker unavailable");
            window.Show();
            var dialog = window.CreateWorkspaceEditorDialogForTesting(0);
            dialog.Show();
            await Task.Delay(50);

            FindButton(dialog, "Browse workspace folder for Workspace A").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            var browseStatus = FindControl<TextBlock>(dialog, "Workspace browse status for Workspace A");
            await WaitUntilAsync(() => browseStatus.Text?.Contains("picker unavailable", StringComparison.Ordinal) == true);
            Assert.True(dialog.IsVisible);
            Assert.Equal(workspace.Path, FindControl<TextBox>(dialog, "Workspace path editor for Workspace A").Text);

            dialog.Close();
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceButtonsApplyAndCancelThroughModalEditorWithoutStartingSessions()
    {
        using var workspace = TemporaryDirectory.Create();
        using var nextWorkspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.Show();
            await Task.Delay(50);

            window.WorkspaceEditorOpenedForTesting = dialog =>
            {
                FindControl<TextBox>(dialog, "Workspace path editor for Workspace B").Text = nextWorkspace.Path;
                FindButton(dialog, "Apply workspace path for Workspace B").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                return Task.CompletedTask;
            };

            FindButton(window, "Edit workspace path for Workspace B").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            await WaitUntilAsync(() => string.Equals(window.Tabs[1].WorkspacePath, nextWorkspace.Path, StringComparison.Ordinal));
            Assert.Equal("Workspace B", window.ActiveTab.Title);
            Assert.Contains("Workspace path for Workspace B updated", window.StatusText, StringComparison.Ordinal);
            Assert.All(window.VisibleControls, control => Assert.Null(control.Session));

            window.WorkspaceEditorOpenedForTesting = dialog =>
            {
                FindControl<TextBox>(dialog, "Workspace path editor for Workspace A").Text = Path.Combine(nextWorkspace.Path, "cancelled");
                FindButton(dialog, "Cancel workspace path edit for Workspace A").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                return Task.CompletedTask;
            };

            FindButton(window, "Edit workspace path for Workspace A").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            await WaitUntilAsync(() => string.Equals(window.ActiveTab.Title, "Workspace A", StringComparison.Ordinal));
            Assert.Equal(workspace.Path, window.Tabs[0].WorkspacePath);
            Assert.All(window.VisibleControls, control => Assert.Null(control.Session));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task LayoutSelectorSelectionChangesActiveLayoutWithoutStartingSessions()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.Show();
            await Task.Delay(50);

            var selector = FindControl<ComboBox>(window, "Zellij swap layout selector");
            var targetLayout = string.Equals(window.ActiveTab.SelectedLayoutName, "stacked", StringComparison.Ordinal)
                ? "columns"
                : "stacked";
            selector.SelectedItem = targetLayout;

            await WaitUntilAsync(() => string.Equals(window.ActiveTab.SelectedLayoutName, targetLayout, StringComparison.Ordinal));
            Assert.Equal(targetLayout, selector.SelectedItem);
            Assert.NotNull(window.CurrentArrangement);
            Assert.All(window.VisibleControls, control => Assert.Null(control.Session));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AddPaneButtonAppendsNotStartedPaneWithoutStartingSidecarOrSession()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.Show();
            await Task.Delay(50);

            FindButton(window, "Add pane to active sample tab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            var pane = window.ActiveTab.Panes.Last();
            Assert.Equal(6, window.ActiveTab.Panes.Count);
            Assert.Equal("tab-a-dynamic-6", pane.Id);
            Assert.False(pane.IsStarted);
            Assert.False(pane.IsOperationInProgress);
            Assert.Null(pane.Control.Session);
            Assert.Contains(pane.Control, window.VisibleControls);
            Assert.Contains("It is not started", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MainWindowRendersStackedLayoutAsSixtyFortyRowsWithoutStartingSidecar()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.Show();
            await Task.Delay(50);

            var splitGrid = window.GetVisualDescendants()
                .OfType<Grid>()
                .Single(grid => grid.RowDefinitions.Count == 2
                    && grid.RowDefinitions.All(row => row.Height.GridUnitType == GridUnitType.Star)
                    && grid.RowDefinitions[0].Height.Value == 60d
                    && grid.RowDefinitions[1].Height.Value == 40d);

            Assert.Equal(60d, splitGrid.RowDefinitions[0].Height.Value);
            Assert.Equal(40d, splitGrid.RowDefinitions[1].Height.Value);
            Assert.All(window.VisibleControls, control => Assert.Null(control.Session));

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

            Assert.Contains("already has a Start, Reset, or Close operation in progress", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AddPaneAppendsNotStartedPaneAndDoesNotStartSidecarOrSession()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.Show();
            await Task.Delay(50);

            var pane = window.AddPaneToActiveTab();

            Assert.Equal(6, window.ActiveTab.Panes.Count);
            Assert.Equal("tab-a-dynamic-6", pane.Id);
            Assert.Equal("Pane 6", pane.Title);
            Assert.False(pane.IsStarted);
            Assert.False(pane.IsOperationInProgress);
            Assert.Null(pane.Control.Session);
            Assert.Contains(pane.Control, window.VisibleControls);
            Assert.Contains("It is not started", window.StatusText, StringComparison.Ordinal);

            await window.ClosePaneAsync(pane.Id);
            var nextPane = window.AddPaneToActiveTab();

            Assert.Equal("tab-a-dynamic-7", nextPane.Id);
            Assert.Equal("Pane 7", nextPane.Title);
            Assert.False(nextPane.IsStarted);
            Assert.Null(nextPane.Control.Session);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CloseNotStartedPaneRemovesOnlySamplePaneAndDoesNotShutdownControl()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            var pane = window.Tabs[0].Panes[0];
            var shutdowns = 0;
            pane.ShutdownControlAsync = (_, _) =>
            {
                shutdowns++;
                return Task.CompletedTask;
            };

            await window.ClosePaneAsync("a-1");

            Assert.Equal(0, shutdowns);
            Assert.DoesNotContain(pane, window.Tabs[0].Panes);
            Assert.Contains("Closed not-started sample pane Operator", window.StatusText, StringComparison.Ordinal);
            Assert.Contains("No runtime shutdown, archive, or delete", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CloseStartedIdlePaneCallsShutdownThenRemovesPane()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.Show();
            await Task.Delay(50);
            var pane = window.Tabs[0].Panes[0];
            var shutdowns = 0;
            var shutdownGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            pane.IsStarted = true;
            pane.ShutdownControlAsync = (_, _) =>
            {
                shutdowns++;
                return shutdownGate.Task;
            };

            var closeTask = window.ClosePaneAsync("a-1");
            await WaitUntilAsync(() => pane.IsOperationInProgress);

            Assert.False(FindButton(window, "Start Operator").IsEnabled);
            Assert.False(FindButton(window, "Reset Operator").IsEnabled);
            Assert.False(FindButton(window, "Hold to close sample pane Operator").IsEnabled);

            shutdownGate.SetResult();
            await closeTask;

            Assert.Equal(1, shutdowns);
            Assert.False(pane.IsStarted);
            Assert.False(pane.IsOperationInProgress);
            Assert.DoesNotContain(pane, window.Tabs[0].Panes);
            Assert.Contains("Closed Operator after successful control shutdown", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CloseStartedPaneShutdownFailureKeepsPaneVisibleStartedAndReportsStatus()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.Show();
            await Task.Delay(50);
            var pane = window.Tabs[0].Panes[0];
            pane.IsStarted = true;
            pane.ShutdownControlAsync = (_, _) => throw new InvalidOperationException("fake shutdown failure");

            await window.ClosePaneAsync("a-1");

            Assert.True(pane.IsStarted);
            Assert.False(pane.IsOperationInProgress);
            Assert.Contains(pane, window.Tabs[0].Panes);
            Assert.Contains(pane.Control, window.VisibleControls);
            Assert.Contains("shutdown failed and the pane was kept", window.StatusText, StringComparison.Ordinal);
            Assert.Contains("fake shutdown failure", window.StatusText, StringComparison.Ordinal);

            pane.IsStarted = false;
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ClosePaneOperationInProgressIsRejectedAndKeepsPane()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            var pane = window.Tabs[0].Panes[0];
            var shutdowns = 0;
            pane.IsStarted = true;
            pane.IsOperationInProgress = true;
            pane.ShutdownControlAsync = (_, _) =>
            {
                shutdowns++;
                return Task.CompletedTask;
            };

            await window.ClosePaneAsync("a-1");

            Assert.Equal(0, shutdowns);
            Assert.True(pane.IsStarted);
            Assert.True(pane.IsOperationInProgress);
            Assert.Contains(pane, window.Tabs[0].Panes);
            Assert.Contains("Close blocked for Operator", window.StatusText, StringComparison.Ordinal);

            pane.IsStarted = false;
            pane.IsOperationInProgress = false;
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ClickedStartAndResetUpdateCurrentlyRenderedButtonsAfterMidOperationRender()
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

            var clickedStartButton = FindButton(window, "Start Operator");
            clickedStartButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => pane.IsOperationInProgress);

            window.SelectLayout("columns");

            var renderedStartButtonDuringStart = FindButton(window, "Start Operator");
            var renderedResetButtonDuringStart = FindButton(window, "Reset Operator");
            var renderedCloseButtonDuringStart = FindButton(window, "Hold to close sample pane Operator");
            Assert.NotSame(clickedStartButton, renderedStartButtonDuringStart);
            Assert.False(renderedStartButtonDuringStart.IsEnabled);
            Assert.False(renderedResetButtonDuringStart.IsEnabled);
            Assert.False(renderedCloseButtonDuringStart.IsEnabled);

            startGate.SetResult();
            await WaitUntilAsync(() => !pane.IsOperationInProgress);

            var renderedStartButtonAfterStart = FindButton(window, "Start Operator");
            var renderedResetButtonAfterStart = FindButton(window, "Reset Operator");
            var renderedCloseButtonAfterStart = FindButton(window, "Hold to close sample pane Operator");
            Assert.False(renderedStartButtonAfterStart.IsEnabled);
            Assert.True(renderedResetButtonAfterStart.IsEnabled);
            Assert.True(renderedCloseButtonAfterStart.IsEnabled);
            Assert.Contains("Started Operator with workspace", window.StatusText, StringComparison.Ordinal);

            var resetGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            pane.ResetControlAsync = (_, _) => resetGate.Task;

            renderedResetButtonAfterStart.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => pane.IsOperationInProgress);

            window.SelectLayout("stacked");

            var renderedStartButtonDuringReset = FindButton(window, "Start Operator");
            var renderedResetButtonDuringReset = FindButton(window, "Reset Operator");
            var renderedCloseButtonDuringReset = FindButton(window, "Hold to close sample pane Operator");
            Assert.NotSame(renderedResetButtonAfterStart, renderedResetButtonDuringReset);
            Assert.False(renderedStartButtonDuringReset.IsEnabled);
            Assert.False(renderedResetButtonDuringReset.IsEnabled);
            Assert.False(renderedCloseButtonDuringReset.IsEnabled);

            resetGate.SetResult();
            await WaitUntilAsync(() => !pane.IsOperationInProgress);

            var renderedStartButtonAfterReset = FindButton(window, "Start Operator");
            var renderedResetButtonAfterReset = FindButton(window, "Reset Operator");
            var renderedCloseButtonAfterReset = FindButton(window, "Hold to close sample pane Operator");
            Assert.True(renderedStartButtonAfterReset.IsEnabled);
            Assert.True(renderedResetButtonAfterReset.IsEnabled);
            Assert.True(renderedCloseButtonAfterReset.IsEnabled);
            Assert.Contains("workspace changes are staged for the next Start", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HoldToCloseButtonHasAutomationNameDurationAndNormalClickDoesNotClose()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.Show();
            await Task.Delay(50);

            var pane = window.Tabs[0].Panes[0];
            var closeButton = Assert.IsType<HoldToCloseButton>(FindButton(window, "Hold to close sample pane Operator"));

            Assert.Equal(TimeSpan.FromMilliseconds(900), closeButton.HoldDuration);

            closeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.Contains(pane, window.Tabs[0].Panes);
            Assert.Contains(pane.Control, window.VisibleControls);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HoldToCloseButtonContinuesActiveHoldAfterPointerExitAndCompletesOnce()
    {
        await _session.Dispatch(async () =>
        {
            var completionCount = 0;
            var button = new HoldToCloseButton(TimeSpan.FromMilliseconds(80));
            button.HoldCompleted += (_, _) => completionCount++;

            button.BeginHoldForTesting();
            button.SimulatePointerExitForTesting();

            await WaitUntilAsync(() => completionCount == 1);

            button.CancelHoldForTesting();
            await Task.Delay(120);

            Assert.Equal(1, completionCount);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HoldToCloseButtonReleaseBeforeDurationCancelsHold()
    {
        await _session.Dispatch(async () =>
        {
            var completionCount = 0;
            var button = new HoldToCloseButton(TimeSpan.FromMilliseconds(120));
            button.HoldCompleted += (_, _) => completionCount++;

            button.BeginHoldForTesting();
            await Task.Delay(40);
            button.CancelHoldForTesting();
            await Task.Delay(150);

            Assert.Equal(0, completionCount);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ShutdownStartedPanesAggregatesFailuresAndContinuesToLaterPendingHiddenPanes()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.Show();
            await Task.Delay(50);
            window.SelectLayout("columns");

            var failingPane = window.Tabs[0].Panes.Single(pane => pane.Id == "a-1");
            var laterPendingPane = window.Tabs[0].Panes.Single(pane => pane.Id == "a-2");
            var hiddenPane = window.Tabs[1].Panes[0];
            var attempts = new List<string>();

            failingPane.ShutdownControlAsync = (_, _) =>
            {
                attempts.Add(failingPane.Id);
                throw new InvalidOperationException("fake close failure");
            };
            laterPendingPane.ShutdownControlAsync = (_, _) =>
            {
                attempts.Add(laterPendingPane.Id);
                return Task.CompletedTask;
            };
            hiddenPane.ShutdownControlAsync = (_, _) =>
            {
                attempts.Add(hiddenPane.Id);
                return Task.CompletedTask;
            };

            failingPane.IsStarted = true;
            laterPendingPane.IsOperationInProgress = true;
            hiddenPane.IsStarted = true;

            Assert.DoesNotContain(hiddenPane.Control, window.GetVisualDescendants().OfType<OpenCodeControl>());

            var ex = await Assert.ThrowsAsync<AggregateException>(() => window.ShutdownStartedPanesAsync(CancellationToken.None));

            Assert.Equal(new[] { "a-1", "a-2", hiddenPane.Id }, attempts);
            var failure = Assert.Single(ex.InnerExceptions);
            Assert.Contains("Operator (a-1)", failure.Message, StringComparison.Ordinal);
            Assert.Contains("fake close failure", failure.InnerException?.Message, StringComparison.Ordinal);
            Assert.True(failingPane.IsStarted);
            Assert.False(laterPendingPane.IsStarted);
            Assert.False(laterPendingPane.IsOperationInProgress);
            Assert.False(hiddenPane.IsStarted);
            Assert.False(hiddenPane.IsOperationInProgress);

            failingPane.IsStarted = false;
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

    private static Button FindButton(Control root, string automationName)
    {
        return FindControl<Button>(root, automationName);
    }

    private static T FindControl<T>(Control root, string automationName)
        where T : Control
    {
        return root.GetVisualDescendants()
            .OfType<T>()
            .Single(control => string.Equals(AutomationProperties.GetName(control), automationName, StringComparison.Ordinal));
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var timeout = DateTimeOffset.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTimeOffset.UtcNow >= timeout)
            {
                throw new TimeoutException("Timed out waiting for SampleHost test condition.");
            }

            await Task.Delay(10);
        }
    }
}
