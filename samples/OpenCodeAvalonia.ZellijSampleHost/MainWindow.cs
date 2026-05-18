using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using OpenCodeAvalonia.Controls;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.ZellijSampleHost;

public sealed class MainWindow : Window
{
    private const string BuiltInLayoutText = """
layout {
  swap_tiled_layout name="columns" {
    tab max_panes=8 {
      pane split_direction="vertical" {
        pane name="Focus" size="50%";
        pane name="Pair" size="25%";
        pane name="Notes" size="25%";
      }
    }
  }

  swap_tiled_layout name="stacked" {
    tab min_panes=1 {
      pane split_direction="horizontal" {
        pane name="Lead" size="60%";
        pane { children; }
      }
    }
  }
}
""";

    private readonly ZellijLayoutDocument _layoutDocument;
    private readonly List<ZellijSampleTab> _tabs;
    private readonly IReadOnlyList<ZellijSamplePane> _seededPanes;
    private readonly CancellationTokenSource _defaultStartupCts = new();
    private readonly Grid _paneGrid = new() { RowSpacing = 8, ColumnSpacing = 8 };
    private readonly StackPanel _tabButtons = new() { Orientation = Orientation.Horizontal, Spacing = 6 };
    private readonly Border _topWorkspaceHeaderHost = CreateWorkspaceHeaderHost("Top workspace tabs");
    private readonly Border _leftWorkspaceHeaderHost = CreateWorkspaceHeaderHost("Left workspace list");
    private readonly ComboBox _layoutSelector = new() { MinWidth = 150 };
    private Border? _paneFrame;
    private string _statusText = string.Empty;
    private int _activeTabIndex;
    private bool _workspaceHeadersOnLeft;
    private bool _rendering;
    private bool _closeAfterShutdown;
    private bool _shutdownStarted;
    private bool _defaultStartupStarted;

    public MainWindow()
        : this(ZellijSampleHostSettings.CreateDefault())
    {
    }

    public MainWindow(ZellijSampleHostSettings settings)
    {
        _layoutDocument = ZellijLayoutParser.Parse(BuiltInLayoutText);
        _tabs = CreateTabs(settings.WorkspacePath);
        _seededPanes = _tabs.SelectMany(tab => tab.Panes).ToArray();
        foreach (var pane in _tabs.SelectMany(tab => tab.Panes))
        {
            WirePaneControl(pane);
        }

        foreach (var tab in _tabs)
        {
            tab.SelectedLayoutName = _layoutDocument.SwapLayouts.FirstOrDefault()?.Name;
        }

        Title = "OpenCodeAvalonia Zellij Sample Host";
        Width = 1600;
        Height = 980;
        MinWidth = 1180;
        MinHeight = 760;
        Background = Brush.Parse("#070A10");
        Content = BuildShell();
        Opened += OnOpened;
        Closing += OnClosing;
        RenderActiveTab();
    }

    public IReadOnlyList<ZellijSampleTab> Tabs => _tabs;

    public ZellijSampleTab ActiveTab => _tabs[_activeTabIndex];

    public ZellijArrangedLayout CurrentArrangement { get; private set; } = null!;

    public IReadOnlyList<OpenCodeControl> VisibleControls => CurrentArrangement.VisiblePanes
        .Select(assignment => FindPane(assignment.Pane.Id).Control)
        .ToArray();

    public string StatusText => _statusText;

    internal bool WorkspaceHeadersOnLeft => _workspaceHeadersOnLeft;

    internal Func<Window, Task>? WorkspaceEditorOpenedForTesting { get; set; }

    internal Func<Window, ZellijSampleTab, Task<string?>>? WorkspaceFolderPickerForTesting { get; set; }

    internal Func<Window, ZellijSamplePane, Task<string?>>? PaneWorkspaceFolderPickerForTesting { get; set; }

    public void SelectTab(int index)
    {
        if (index < 0 || index >= _tabs.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        _activeTabIndex = index;
        RenderActiveTab();
    }

    public void SelectLayout(string layoutName)
    {
        ActiveTab.SelectedLayoutName = layoutName;
        RenderActiveTab();
    }

    public void CycleLayout(int delta)
    {
        if (_layoutDocument.SwapLayouts.Count == 0)
        {
            return;
        }

        var names = _layoutDocument.SwapLayouts.Select(layout => layout.Name).ToArray();
        var currentIndex = Array.FindIndex(names, name => string.Equals(name, ActiveTab.SelectedLayoutName, StringComparison.OrdinalIgnoreCase));
        if (currentIndex < 0)
        {
            currentIndex = 0;
        }

        var nextIndex = (currentIndex + delta) % names.Length;
        if (nextIndex < 0)
        {
            nextIndex += names.Length;
        }

        ActiveTab.SelectedLayoutName = names[nextIndex];
        RenderActiveTab();
    }

    public bool ConfigurePaneForStart(string paneId, out string? errorMessage)
    {
        var pane = FindPane(paneId);
        if (pane.IsStarted)
        {
            errorMessage = $"{pane.Title} is already running; use /new and the pane workspace button before changing workspace.";
            return false;
        }

        return TryApplyPaneRuntimeConfiguration(pane, out errorMessage);
    }

    internal Task StartPaneAsync(string paneId)
    {
        return StartPaneAsync(FindPane(paneId));
    }

    internal Task ResetPaneAsync(string paneId)
    {
        return ResetPaneAsync(FindPane(paneId));
    }

    internal ZellijSamplePane AddPaneToActiveTab()
    {
        var tab = ActiveTab;
        var pane = tab.CreateNextPane();
        WirePaneControl(pane);
        tab.Panes.Add(pane);
        RenderActiveTab();
        _statusText = $"Added {pane.Title} to {tab.Title}; starting runtime session...";
        _ = StartAddedPaneAsync(tab, pane, _defaultStartupCts.Token);
        return pane;
    }

    private async Task StartAddedPaneAsync(ZellijSampleTab tab, ZellijSamplePane pane, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Yield();
            if (_shutdownStarted || cancellationToken.IsCancellationRequested)
            {
                _statusText = $"Skipped startup for {pane.Title} because sample host shutdown has started.";
                return;
            }

            if (!tab.Panes.Contains(pane))
            {
                _statusText = $"Skipped startup for removed sample pane {pane.Title}.";
                return;
            }

            var paneStarted = await StartPaneAsync(pane, cancellationToken).ConfigureAwait(true);
            if (paneStarted)
            {
                _statusText = $"Added and started {pane.Title} in {tab.Title} with workspace '{pane.AppliedWorkspacePath}'.";
            }
            else if (pane.StartupFailed)
            {
                var startupStatus = _statusText;
                _statusText = $"Added {pane.Title} to {tab.Title}, but startup failed. {startupStatus} Use the center start affordance to retry.";
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _statusText = $"Canceled startup for {pane.Title} during sample host shutdown.";
        }
        catch (Exception ex)
        {
            pane.IsStarted = false;
            pane.StartupFailed = true;
            pane.IsOperationInProgress = false;
            UpdatePaneButtons(pane);
            _statusText = $"Added {pane.Title} to {tab.Title}, but startup failed. {ex.Message} Use the center start affordance to retry.";
        }
    }

    internal void ToggleWorkspaceHeaderPlacement()
    {
        _workspaceHeadersOnLeft = !_workspaceHeadersOnLeft;
        ApplyWorkspaceHeaderPlacement();
        RenderActiveTab();
    }

    internal Task ClosePaneAsync(string paneId)
    {
        return ClosePaneAsync(FindPane(paneId));
    }

    internal Task<bool> ChangePaneWorkspaceAsync(string paneId, string workspacePath)
    {
        return ChangePaneWorkspaceAsync(FindPane(paneId), workspacePath);
    }

    internal async Task ShutdownStartedPanesAsync(CancellationToken cancellationToken)
    {
        var panesToShutdown = _tabs
            .SelectMany(tab => tab.Panes)
            .Where(pane => pane.IsStarted || pane.IsOperationInProgress)
            .ToArray();

        var failures = new List<Exception>();
        foreach (var pane in panesToShutdown)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await pane.ShutdownControlAsync(pane.Control, cancellationToken).ConfigureAwait(true);
                pane.IsStarted = false;
                pane.IsOperationInProgress = false;
                UpdatePaneButtons(pane);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                failures.Add(new InvalidOperationException($"Failed to shut down pane {pane.Title} ({pane.Id}).", ex));
            }
        }

        if (failures.Count > 0)
        {
            throw new AggregateException("Failed to shut down one or more sample panes.", failures);
        }
    }

    private Control BuildShell()
    {
        AutomationProperties.SetName(_tabButtons, "Workspace header buttons");

        var root = new Grid
        {
            Margin = new Thickness(12),
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            RowDefinitions = new RowDefinitions("Auto,*"),
            RowSpacing = 10,
            ColumnSpacing = 10,
        };

        var controls = BuildWorkspaceControls();
        Grid.SetRow(controls, 0);
        Grid.SetColumn(controls, 0);
        root.Children.Add(controls);

        Grid.SetRow(_topWorkspaceHeaderHost, 0);
        Grid.SetColumn(_topWorkspaceHeaderHost, 1);
        root.Children.Add(_topWorkspaceHeaderHost);

        Grid.SetRow(_leftWorkspaceHeaderHost, 1);
        Grid.SetColumn(_leftWorkspaceHeaderHost, 0);
        root.Children.Add(_leftWorkspaceHeaderHost);

        _paneFrame = new Border
        {
            Background = Brush.Parse("#05080D"),
            BorderBrush = Brush.Parse("#283241"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(10),
            ClipToBounds = true,
            Child = _paneGrid,
        }.Also(border => AutomationProperties.SetName(border, "Sample pane layout frame"));
        Grid.SetRow(_paneFrame, 1);
        root.Children.Add(_paneFrame);

        ApplyWorkspaceHeaderPlacement();

        return root;
    }

    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        _defaultStartupCts.Cancel();
        if (_closeAfterShutdown)
        {
            Closing -= OnClosing;
            return;
        }

        e.Cancel = true;
        if (_shutdownStarted)
        {
            return;
        }

        _shutdownStarted = true;
        _statusText = "Shutting down started or pending sample panes...";
        try
        {
            await ShutdownStartedPanesAsync(CancellationToken.None).ConfigureAwait(true);
            _statusText = "Closed sample host after shutting down started or pending panes.";
        }
        catch (Exception ex)
        {
            _statusText = $"Sample host close cleanup failed: {ex.Message}";
        }
        finally
        {
            _closeAfterShutdown = true;
            Close();
        }
    }

    private async void OnOpened(object? sender, EventArgs e)
    {
        if (_defaultStartupStarted)
        {
            return;
        }

        _defaultStartupStarted = true;
        Opened -= OnOpened;
        try
        {
            await StartSeededPanesAsync(_defaultStartupCts.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException) when (_defaultStartupCts.IsCancellationRequested)
        {
            _statusText = "Default pane startup canceled during sample host shutdown.";
        }
    }

    private Control BuildWorkspaceControls()
    {
        _layoutSelector.ItemsSource = _layoutDocument.SwapLayouts.Select(layout => layout.Name).ToArray();
        _layoutSelector.SelectionChanged += (_, _) =>
        {
            if (!_rendering && _layoutSelector.SelectedItem is string selected && !string.Equals(ActiveTab.SelectedLayoutName, selected, StringComparison.Ordinal))
            {
                ActiveTab.SelectedLayoutName = selected;
                RenderActiveTab();
            }
        };
        AutomationProperties.SetName(_layoutSelector, "Zellij swap layout selector");

        var placementButton = new Button { Content = "⇄" };
        placementButton.Click += (_, _) => ToggleWorkspaceHeaderPlacement();
        AutomationProperties.SetName(placementButton, "Toggle workspace headers top or left");

        var addPaneButton = new Button { Content = "+ Pane" };
        addPaneButton.Click += (_, _) => AddPaneToActiveTab();
        AutomationProperties.SetName(addPaneButton, "Add pane to active sample tab");

        var workspaceButton = new Button { Content = "WS" };
        workspaceButton.Click += async (_, _) => await ShowWorkspaceEditorAsync(_activeTabIndex).ConfigureAwait(true);
        AutomationProperties.SetName(workspaceButton, "Edit active workspace path");

        return new Border
        {
            Background = Brush.Parse("#111925"),
            BorderBrush = Brush.Parse("#2B3646"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(8),
            Child = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    placementButton,
                    addPaneButton,
                    _layoutSelector,
                    workspaceButton,
                },
            },
        }.Also(border => AutomationProperties.SetName(border, "Fixed workspace bar controls"));
    }

    private void RenderActiveTab()
    {
        if (_rendering)
        {
            return;
        }

        _rendering = true;
        try
        {
            _tabButtons.Children.Clear();
            _tabButtons.Orientation = _workspaceHeadersOnLeft ? Orientation.Vertical : Orientation.Horizontal;
            for (var i = 0; i < _tabs.Count; i++)
            {
                var tabIndex = i;
                var selectButton = new Button
                {
                    Content = _tabs[i].Title,
                    FontWeight = tabIndex == _activeTabIndex ? FontWeight.SemiBold : FontWeight.Normal,
                };
                selectButton.Click += (_, _) => SelectTab(tabIndex);
                AutomationProperties.SetName(selectButton, $"Select sample tab {_tabs[i].Title}");

                var workspaceButton = new Button { Content = "WS" };
                workspaceButton.Click += async (_, _) => await ShowWorkspaceEditorAsync(tabIndex).ConfigureAwait(true);
                AutomationProperties.SetName(workspaceButton, $"Edit workspace path for {_tabs[i].Title}");

                _tabButtons.Children.Add(new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 2,
                    Children =
                    {
                        selectButton,
                        workspaceButton,
                    },
                });
            }

            _layoutSelector.SelectedItem = ActiveTab.SelectedLayoutName;

            CurrentArrangement = ZellijLayoutEngine.Arrange(
                _layoutDocument,
                ActiveTab.SelectedLayoutName,
                ActiveTab.Panes.Select(pane => pane.ToDescriptor()).ToArray());

            DetachPaneControls();
            _paneGrid.Children.Clear();
            _paneGrid.RowDefinitions.Clear();
            _paneGrid.ColumnDefinitions.Clear();
            BuildResolvedNode(CurrentArrangement.Root, _paneGrid);
            var pendingPanes = ActiveTab.Panes.Where(pane => HasPendingWorkspaceChange(ActiveTab, pane)).Select(pane => pane.Title).ToArray();
            var pendingText = pendingPanes.Length == 0 ? string.Empty : $" Workspace changes pending for empty-session retargeting: {string.Join(", ", pendingPanes)}.";
            _statusText = $"Tab '{ActiveTab.Title}' uses layout '{CurrentArrangement.LayoutName}'. Visible panes: {CurrentArrangement.VisiblePanes.Count}. Hidden panes: {CurrentArrangement.HiddenPanes.Count}. Constructor-seeded and added panes start automatically; failed startups keep the center affordance for retry.{pendingText}";
        }
        finally
        {
            _rendering = false;
        }
    }

    private void BuildResolvedNode(ZellijResolvedNode node, Panel parent)
    {
        if (node.Assignment is not null)
        {
            parent.Children.Add(BuildPaneChrome(node.Assignment));
            return;
        }

        if (node.Children.Count == 0)
        {
            return;
        }

        if (parent is Grid grid)
        {
            if (node.SplitDirection == ZellijSplitDirection.Horizontal)
            {
                var rowLengths = ZellijLayoutSizing.CreateSiblingGridLengths(node.Children.Select(child => child.SizePercent).ToArray());
                grid.RowDefinitions.AddRange(rowLengths.Select(length => new RowDefinition(length)));
                grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
                for (var i = 0; i < node.Children.Count; i++)
                {
                    var childPanel = CreateChildGrid();
                    Grid.SetRow(childPanel, i);
                    Grid.SetColumn(childPanel, 0);
                    grid.Children.Add(childPanel);
                    BuildResolvedNode(node.Children[i], childPanel);
                }
            }
            else
            {
                var columnLengths = ZellijLayoutSizing.CreateSiblingGridLengths(node.Children.Select(child => child.SizePercent).ToArray());
                grid.ColumnDefinitions.AddRange(columnLengths.Select(length => new ColumnDefinition(length)));
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Star));
                for (var i = 0; i < node.Children.Count; i++)
                {
                    var childPanel = CreateChildGrid();
                    Grid.SetColumn(childPanel, i);
                    Grid.SetRow(childPanel, 0);
                    grid.Children.Add(childPanel);
                    BuildResolvedNode(node.Children[i], childPanel);
                }
            }
        }
    }

    private void DetachPaneControls()
    {
        foreach (var pane in _tabs.SelectMany(tab => tab.Panes))
        {
            switch (pane.Control.Parent)
            {
                case Panel parentPanel:
                    parentPanel.Children.Remove(pane.Control);
                    break;
                case Decorator parentDecorator when ReferenceEquals(parentDecorator.Child, pane.Control):
                    parentDecorator.Child = null;
                    break;
                case ContentControl parentContentControl when ReferenceEquals(parentContentControl.Content, pane.Control):
                    parentContentControl.Content = null;
                    break;
            }
        }
    }

    private Border BuildPaneChrome(ZellijPaneAssignment assignment)
    {
        var pane = FindPane(assignment.Pane.Id);
        ConfigurePaneForDisplay(pane, assignment);

        var closeButton = new HoldToCloseButton { IsEnabled = !pane.IsOperationInProgress };
        AutomationProperties.SetName(closeButton, $"Hold to close sample pane {pane.Title}");
        pane.CurrentCloseButton = closeButton;
        closeButton.HoldCompleted += async (_, _) => await ClosePaneAsync(pane).ConfigureAwait(true);
        pane.Control.ToolbarContent = closeButton;
        UpdatePaneToolbarDetail(FindPaneOwner(pane), pane);

        return new Border
        {
            BorderBrush = Brush.Parse("#334155"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Background = Brush.Parse("#0B1018"),
            ClipToBounds = true,
            Child = pane.Control,
        }.Also(border =>
        {
            AutomationProperties.SetName(border, $"Pane chrome {pane.Title}");
        });
    }

    private void ConfigurePaneForDisplay(ZellijSamplePane pane, ZellijPaneAssignment? assignment = null, bool force = false)
    {
        pane.Control.HeaderTitle = ResolvePaneHeaderTitle(pane, assignment);
        pane.Control.PlaceholderText = $"Prompt {pane.Title} in {ResolvePaneHeaderTitle(pane, assignment)}";
        if (!force && (pane.IsStarted || pane.IsOperationInProgress))
        {
            return;
        }

        var ownerTab = FindPaneOwner(pane);
        var workspacePath = NormalizeDisplayWorkspace(GetEffectiveWorkspacePath(ownerTab, pane));
        pane.Control.RuntimeConfiguration = new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspacePath,
            ServerEndpoint = null,
        };
        pane.AppliedWorkspacePath = workspacePath;
    }

    private bool TryApplyPaneRuntimeConfiguration(ZellijSamplePane pane, out string? errorMessage)
    {
        var ownerTab = FindPaneOwner(pane);
        var workspacePath = GetEffectiveWorkspacePath(ownerTab, pane);
        if (!TryNormalizeExistingWorkspacePath(workspacePath, out var normalizedWorkspacePath, out errorMessage))
        {
            return false;
        }

        pane.Control.RuntimeConfiguration = new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = normalizedWorkspacePath,
            ServerEndpoint = null,
        };
        pane.AppliedWorkspacePath = normalizedWorkspacePath;
        pane.Control.HeaderTitle = ResolvePaneHeaderTitle(pane);
        pane.Control.PlaceholderText = $"Prompt {pane.Control.HeaderTitle}";
        errorMessage = null;
        return true;
    }

    private void ApplyPaneRuntimeConfiguration(ZellijSamplePane pane, string normalizedWorkspacePath)
    {
        pane.Control.RuntimeConfiguration = new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = normalizedWorkspacePath,
            ServerEndpoint = null,
        };
        pane.AppliedWorkspacePath = normalizedWorkspacePath;
        pane.Control.HeaderTitle = ResolvePaneHeaderTitle(pane);
        pane.Control.PlaceholderText = $"Prompt {pane.Control.HeaderTitle}";
    }

    private async Task StartSeededPanesAsync(CancellationToken cancellationToken)
    {
        var orderedSeededPanes = _seededPanes
            .Select(pane => new
            {
                Pane = pane,
                OwnerTabIndex = _tabs.FindIndex(tab => tab.Panes.Contains(pane)),
            })
            .OrderBy(item => item.OwnerTabIndex == _activeTabIndex ? 0 : 1)
            .ThenBy(item => item.OwnerTabIndex)
            .Select(item => item.Pane)
            .ToArray();

        var started = 0;
        var skipped = 0;
        var failedPanes = new List<string>();
        foreach (var pane in orderedSeededPanes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_shutdownStarted)
            {
                _statusText = "Default pane startup stopped because sample host shutdown has started.";
                return;
            }

            if (pane.IsStarted || pane.IsOperationInProgress)
            {
                skipped++;
                continue;
            }

            var paneStarted = await StartPaneAsync(pane, cancellationToken).ConfigureAwait(true);
            if (paneStarted)
            {
                started++;
            }
            else if (pane.StartupFailed)
            {
                failedPanes.Add(pane.Title);
            }
        }

        if (failedPanes.Count > 0)
        {
            _statusText = $"Default pane startup finished with {started} started, {failedPanes.Count} failed ({string.Join(", ", failedPanes)}), and {skipped} skipped.";
            return;
        }

        _statusText = $"Default pane startup finished with {started} started and {skipped} skipped.";
    }

    private async Task<bool> StartPaneAsync(ZellijSamplePane pane, CancellationToken cancellationToken = default)
    {
        if (!TryBeginPaneOperation(pane))
        {
            return false;
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!ConfigurePaneForStart(pane.Id, out var errorMessage))
            {
                _statusText = errorMessage ?? string.Empty;
                pane.StartupFailed = true;
                return false;
            }

            _statusText = $"Starting {pane.Title}...";
            await pane.ResetControlAsync(pane.Control, cancellationToken).ConfigureAwait(true);
            await pane.StartControlAsync(pane.Control, cancellationToken).ConfigureAwait(true);
            pane.IsStarted = true;
            pane.StartupFailed = false;
            _statusText = $"Started {pane.Title} with workspace '{pane.AppliedWorkspacePath}'.";
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            pane.IsStarted = false;
            pane.StartupFailed = false;
            _statusText = $"Canceled startup for {pane.Title}.";
            throw;
        }
        catch (Exception ex)
        {
            pane.IsStarted = false;
            pane.StartupFailed = true;
            _statusText = $"Failed to start {pane.Title}: {ex.Message}";
            return false;
        }
        finally
        {
            EndPaneOperation(pane);
        }
    }

    private async Task ResetPaneAsync(ZellijSamplePane pane)
    {
        if (!TryBeginPaneOperation(pane))
        {
            return;
        }

        try
        {
            _statusText = $"Resetting {pane.Title}...";
            await pane.ResetControlAsync(pane.Control, CancellationToken.None).ConfigureAwait(true);
            pane.IsStarted = false;
            pane.StartupFailed = false;
            pane.HasRecordedUserPrompt = false;
            ConfigurePaneForDisplay(pane, force: true);
            _statusText = $"Reset {pane.Title}; no pane was killed or archived by the sample shell.";
        }
        catch (Exception ex)
        {
            _statusText = $"Failed to reset {pane.Title}: {ex.Message}";
        }
        finally
        {
            EndPaneOperation(pane);
        }
    }

    private async Task ClosePaneAsync(ZellijSamplePane pane)
    {
        if (pane.IsOperationInProgress)
        {
            _statusText = $"Close blocked for {pane.Title}; a pane operation is in progress.";
            UpdatePaneButtons(pane);
            return;
        }

        var tab = FindPaneOwner(pane);
        if (!pane.IsStarted)
        {
            tab.Panes.Remove(pane);
            RenderActiveTab();
            _statusText = $"Closed not-started sample pane {pane.Title}. No runtime shutdown, archive, or delete was performed.";
            return;
        }

        pane.IsOperationInProgress = true;
        UpdatePaneButtons(pane);
        try
        {
            _statusText = $"Closing {pane.Title}; gracefully shutting down the started control first.";
            await pane.ShutdownControlAsync(pane.Control, CancellationToken.None).ConfigureAwait(true);
            pane.IsStarted = false;
            pane.IsOperationInProgress = false;
            tab.Panes.Remove(pane);
            RenderActiveTab();
            _statusText = $"Closed {pane.Title} after successful control shutdown. No archive, delete, or runtime kill was performed.";
        }
        catch (Exception ex)
        {
            pane.IsOperationInProgress = false;
            UpdatePaneButtons(pane);
            _statusText = $"Failed to close {pane.Title}: shutdown failed and the pane was kept. No archive, delete, or runtime kill was performed. {ex.Message}";
        }
    }

    private bool TryBeginPaneOperation(ZellijSamplePane pane)
    {
        if (pane.IsOperationInProgress)
        {
            _statusText = $"{pane.Title} already has a pane operation in progress.";
            return false;
        }

        pane.IsOperationInProgress = true;
        UpdatePaneButtons(pane);
        return true;
    }

    private void EndPaneOperation(ZellijSamplePane pane)
    {
        pane.IsOperationInProgress = false;
        UpdatePaneButtons(pane);
    }

    private static void UpdatePaneButtons(ZellijSamplePane pane)
    {
        var closeButton = pane.CurrentCloseButton;
        var workspaceButton = pane.CurrentWorkspaceButton;

        if (closeButton is not null)
        {
            closeButton.IsEnabled = !pane.IsOperationInProgress;
        }

        if (workspaceButton is not null)
        {
            workspaceButton.IsEnabled = !pane.IsOperationInProgress && IsWorkspaceSwitchAvailable(pane);
            workspaceButton.IsVisible = IsWorkspaceSwitchAvailable(pane);
        }
    }

    private void UpdatePaneToolbarDetail(ZellijSamplePane pane)
    {
        UpdatePaneToolbarDetail(FindPaneOwner(pane), pane);
    }

    private void UpdatePaneToolbarDetail(ZellijSampleTab tab, ZellijSamplePane pane)
    {
        var pathText = new TextBlock
        {
            Text = GetPaneWorkspaceStatusText(tab, pane),
            Foreground = Brush.Parse("#B8C2D0"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 520,
        };
        AutomationProperties.SetName(pathText, $"Workspace path for {pane.Title}");

        var workspaceButton = new Button
        {
            Content = "WS",
            IsVisible = IsWorkspaceSwitchAvailable(pane),
            IsEnabled = !pane.IsOperationInProgress && IsWorkspaceSwitchAvailable(pane),
        };
        AutomationProperties.SetName(workspaceButton, $"Change workspace for {pane.Title}");
        workspaceButton.Click += async (_, _) => await ShowWorkspaceDialogAndApplyAsync(pane).ConfigureAwait(true);
        pane.CurrentWorkspaceButton = workspaceButton;

        pane.Control.ToolbarDetailContent = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children =
            {
                pathText,
                workspaceButton,
            },
        };
    }

    private async Task ShowWorkspaceDialogAndApplyAsync(ZellijSamplePane pane)
    {
        var selectedPath = await ShowWorkspaceDialogAsync(pane).ConfigureAwait(true);
        if (string.IsNullOrWhiteSpace(selectedPath))
        {
            return;
        }

        await ChangePaneWorkspaceAsync(pane, selectedPath).ConfigureAwait(true);
    }

    private async Task<string?> ShowWorkspaceDialogAsync(ZellijSamplePane pane)
    {
        return await CreatePaneWorkspaceDialog(pane).ShowDialog<string?>(this).ConfigureAwait(true);
    }

    internal Window CreatePaneWorkspaceDialogForTesting(string paneId)
    {
        return CreatePaneWorkspaceDialog(FindPane(paneId));
    }

    private Window CreatePaneWorkspaceDialog(ZellijSamplePane pane)
    {
        var pathBox = new TextBox
        {
            Text = NormalizeDisplayWorkspace(GetEffectiveWorkspacePath(ActiveTab, pane)),
            MinWidth = 440,
        };
        AutomationProperties.SetName(pathBox, $"Workspace path entry for {pane.Title}");

        var errorText = new TextBlock
        {
            Foreground = Brush.Parse("#FCA5A5"),
            TextWrapping = TextWrapping.Wrap,
        };
        AutomationProperties.SetName(errorText, $"Workspace browse status for {pane.Title}");

        var dialog = new Window
        {
            Title = $"Change workspace for {pane.Title}",
            Width = 620,
            Height = 220,
            MinWidth = 560,
            MinHeight = 200,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Brush.Parse("#0B1018"),
        };

        var browseButton = new Button { Content = "Browse..." };
        AutomationProperties.SetName(browseButton, $"Browse workspace for {pane.Title}");
        browseButton.Click += async (_, _) =>
        {
            errorText.Text = string.Empty;
            var localPath = await PickPaneWorkspaceFolderPathAsync(dialog, pane).ConfigureAwait(true);
            if (!string.IsNullOrWhiteSpace(localPath))
            {
                pathBox.Text = localPath;
            }
        };

        var applyButton = new Button { Content = "Apply" };
        AutomationProperties.SetName(applyButton, $"Apply workspace for {pane.Title}");
        applyButton.Click += (_, _) =>
        {
            if (!TryNormalizeExistingWorkspacePath(pathBox.Text, out var normalized, out var errorMessage))
            {
                errorText.Text = errorMessage;
                return;
            }

            dialog.Close(normalized);
        };

        var cancelButton = new Button { Content = "Cancel" };
        cancelButton.Click += (_, _) => dialog.Close(null);

        dialog.Content = new Border
        {
            Padding = new Thickness(16),
            Child = new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = "Change only this pane's workspace. Existing local directories are required.", Foreground = Brush.Parse("#B8C2D0"), TextWrapping = TextWrapping.Wrap },
                    new DockPanel
                    {
                        LastChildFill = true,
                        Children =
                        {
                            browseButton.Also(button => DockPanel.SetDock(button, Dock.Right)),
                            pathBox,
                        },
                    },
                    errorText,
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        Spacing = 8,
                        Children = { cancelButton, applyButton },
                    },
                },
            },
        };

        return dialog;

        async Task<string?> PickPaneWorkspaceFolderPathAsync(Window owner, ZellijSamplePane targetPane)
        {
            try
            {
                if (PaneWorkspaceFolderPickerForTesting is { } picker)
                {
                    return await picker(owner, targetPane).ConfigureAwait(true);
                }

                var folders = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
                {
                    Title = $"Select workspace for {targetPane.Title}",
                    AllowMultiple = false,
                }).ConfigureAwait(true);
                return folders.FirstOrDefault()?.TryGetLocalPath();
            }
            catch (Exception ex)
            {
                errorText.Text = $"Browse failed: {ex.Message}";
                return null;
            }
        }
    }

    private async Task<bool> ChangePaneWorkspaceAsync(ZellijSamplePane pane, string workspacePath)
    {
        var ownerTab = FindPaneOwner(pane);
        var ownerWorkspacePath = NormalizeDisplayWorkspace(ownerTab.WorkspacePath);

        if (!IsWorkspaceSwitchAvailable(pane))
        {
            _statusText = $"Workspace change is available for {pane.Title} only before the first recorded user message or after /new clears the pane.";
            UpdatePaneToolbarDetail(ownerTab, pane);
            return false;
        }

        if (!TryNormalizeExistingWorkspacePath(workspacePath, out var normalizedWorkspacePath, out var errorMessage))
        {
            _statusText = errorMessage ?? string.Empty;
            UpdatePaneToolbarDetail(ownerTab, pane);
            return false;
        }

        if (!TryBeginPaneOperation(pane))
        {
            return false;
        }

        var previousOverride = pane.WorkspaceOverride;
        var previousConfiguration = pane.Control.RuntimeConfiguration;
        var previousAppliedWorkspacePath = pane.AppliedWorkspacePath;
        var previousStartupFailed = pane.StartupFailed;
        var previousHasRecordedUserPrompt = pane.HasRecordedUserPrompt;
        var wasStarted = pane.IsStarted;
        var draft = pane.Control.GetDraftText();
        try
        {
            _statusText = $"Switching {pane.Title} to workspace '{normalizedWorkspacePath}'...";
            if (wasStarted)
            {
                try
                {
                    await pane.ResetControlAsync(pane.Control, CancellationToken.None).ConfigureAwait(true);
                }
                catch (Exception ex)
                {
                    pane.WorkspaceOverride = previousOverride;
                    pane.Control.RuntimeConfiguration = previousConfiguration;
                    pane.AppliedWorkspacePath = previousAppliedWorkspacePath;
                    pane.IsStarted = wasStarted;
                    pane.StartupFailed = previousStartupFailed;
                    pane.HasRecordedUserPrompt = previousHasRecordedUserPrompt;
                    pane.Control.SetDraftText(draft);
                    _statusText = $"Failed to switch {pane.Title} workspace: reset failed and the existing started pane was kept. {ex.Message}";
                    return false;
                }

                pane.IsStarted = false;
                pane.StartupFailed = false;
                pane.HasRecordedUserPrompt = false;
            }

            pane.WorkspaceOverride = WorkspacePathsEqual(normalizedWorkspacePath, ownerWorkspacePath)
                ? null
                : normalizedWorkspacePath;
            ApplyPaneRuntimeConfiguration(pane, normalizedWorkspacePath);
            await pane.StartControlAsync(pane.Control, CancellationToken.None).ConfigureAwait(true);
            pane.IsStarted = true;
            pane.StartupFailed = false;
            pane.HasRecordedUserPrompt = false;
            pane.Control.SetDraftText(draft);
            _statusText = $"Switched {pane.Title} to workspace '{pane.AppliedWorkspacePath}'.";
            return true;
        }
        catch (Exception ex)
        {
            pane.IsStarted = false;
            pane.StartupFailed = true;
            pane.HasRecordedUserPrompt = false;
            pane.Control.SetDraftText(draft);
            _statusText = $"Failed to switch {pane.Title} workspace: {ex.Message}";
            return false;
        }
        finally
        {
            EndPaneOperation(pane);
            UpdatePaneToolbarDetail(ownerTab, pane);
        }
    }

    private void ApplyWorkspaceHeaderPlacement()
    {
        _topWorkspaceHeaderHost.Child = null;
        _leftWorkspaceHeaderHost.Child = null;
        _tabButtons.Orientation = _workspaceHeadersOnLeft ? Orientation.Vertical : Orientation.Horizontal;
        if (_workspaceHeadersOnLeft)
        {
            _leftWorkspaceHeaderHost.Child = _tabButtons;
        }
        else
        {
            _topWorkspaceHeaderHost.Child = _tabButtons;
        }

        _topWorkspaceHeaderHost.IsVisible = !_workspaceHeadersOnLeft;
        _leftWorkspaceHeaderHost.IsVisible = _workspaceHeadersOnLeft;
        if (_paneFrame is null)
        {
            return;
        }

        if (_workspaceHeadersOnLeft)
        {
            Grid.SetRow(_paneFrame, 0);
            Grid.SetRowSpan(_paneFrame, 2);
            Grid.SetColumn(_paneFrame, 1);
            Grid.SetColumnSpan(_paneFrame, 1);
        }
        else
        {
            Grid.SetRow(_paneFrame, 1);
            Grid.SetRowSpan(_paneFrame, 1);
            Grid.SetColumn(_paneFrame, 0);
            Grid.SetColumnSpan(_paneFrame, 2);
        }
    }

    private async Task ShowWorkspaceEditorAsync(int tabIndex)
    {
        SelectTab(tabIndex);
        var tab = _tabs[tabIndex];
        var dialog = CreateWorkspaceEditorDialog(tab);
        if (WorkspaceEditorOpenedForTesting is { } editorOpened)
        {
            dialog.Opened += async (_, _) => await editorOpened(dialog).ConfigureAwait(true);
        }

        var selectedWorkspace = await dialog.ShowDialog<string?>(this).ConfigureAwait(true);
        if (selectedWorkspace is null)
        {
            return;
        }

        tab.WorkspacePath = selectedWorkspace;
        RenderActiveTab();
        _statusText = $"Workspace path for {tab.Title} updated. Started panes keep their current workspace until an empty pane is switched or restarted.";
    }

    internal Window CreateWorkspaceEditorDialogForTesting(int tabIndex)
    {
        return CreateWorkspaceEditorDialog(_tabs[tabIndex]);
    }

    private Window CreateWorkspaceEditorDialog(ZellijSampleTab tab)
    {
        var pathBox = new TextBox
        {
            Text = tab.WorkspacePath,
            MinWidth = 520,
        };
        AutomationProperties.SetName(pathBox, $"Workspace path editor for {tab.Title}");

        var browseStatus = new TextBlock
        {
            Foreground = Brush.Parse("#FCA5A5"),
            TextWrapping = TextWrapping.Wrap,
        };
        AutomationProperties.SetName(browseStatus, $"Workspace browse status for {tab.Title}");

        var dialog = new Window
        {
            Title = $"Workspace - {tab.Title}",
            Width = 680,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            Background = Brush.Parse("#070A10"),
        };

        var browseButton = new Button { Content = "Browse" };
        browseButton.Click += async (_, _) =>
        {
            browseStatus.Text = string.Empty;
            var selectedPath = await PickWorkspaceFolderPathAsync(dialog, tab).ConfigureAwait(true);
            if (!string.IsNullOrWhiteSpace(selectedPath))
            {
                pathBox.Text = selectedPath;
            }
        };
        AutomationProperties.SetName(browseButton, $"Browse workspace folder for {tab.Title}");

        var applyButton = new Button { Content = "Apply" };
        applyButton.Click += (_, _) => dialog.Close(pathBox.Text ?? string.Empty);
        AutomationProperties.SetName(applyButton, $"Apply workspace path for {tab.Title}");

        var cancelButton = new Button { Content = "Cancel" };
        cancelButton.Click += (_, _) => dialog.Close(null);
        AutomationProperties.SetName(cancelButton, $"Cancel workspace path edit for {tab.Title}");

        dialog.Content = new Border
        {
            Padding = new Thickness(14),
            Background = Brush.Parse("#111925"),
            BorderBrush = Brush.Parse("#2B3646"),
            BorderThickness = new Thickness(1),
            Child = new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = tab.Title, FontWeight = FontWeight.SemiBold },
                    new DockPanel
                    {
                        LastChildFill = true,
                        Children =
                        {
                            browseButton.Also(button => DockPanel.SetDock(button, Dock.Right)),
                            pathBox,
                        },
                    },
                    browseStatus,
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        Spacing = 6,
                        Children =
                        {
                            cancelButton,
                            applyButton,
                        },
                    },
                },
            },
        };
        AutomationProperties.SetName(dialog, $"Workspace editor for {tab.Title}");
        return dialog;

        async Task<string?> PickWorkspaceFolderPathAsync(Window owner, ZellijSampleTab workspaceTab)
        {
            try
            {
                if (WorkspaceFolderPickerForTesting is { } picker)
                {
                    return await picker(owner, workspaceTab).ConfigureAwait(true);
                }

                var folders = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
                {
                    Title = $"Choose workspace for {workspaceTab.Title}",
                    AllowMultiple = false,
                }).ConfigureAwait(true);
                return folders.FirstOrDefault()?.Path.LocalPath;
            }
            catch (Exception ex)
            {
                browseStatus.Text = $"Browse failed: {ex.Message}";
                return null;
            }
        }
    }

    private static Grid CreateChildGrid()
    {
        return new Grid { RowSpacing = 8, ColumnSpacing = 8 };
    }

    private void WirePaneControl(ZellijSamplePane pane)
    {
        pane.Control.StartupRequested += async (_, _) => await StartPaneAsync(pane).ConfigureAwait(true);
        pane.Control.RecordedUserMessageStateChanged += (_, _) =>
        {
            pane.HasRecordedUserPrompt = pane.Control.HasRecordedUserMessage;
            if (pane.IsStarted)
            {
                pane.StartupFailed = false;
            }

            UpdatePaneToolbarDetail(pane);
        };
    }

    private string ResolvePaneHeaderTitle(ZellijSamplePane pane, ZellijPaneAssignment? assignment = null)
    {
        var displayTitle = assignment?.DisplayTitle
            ?? CurrentArrangement?.VisiblePanes.FirstOrDefault(candidate => string.Equals(candidate.Pane.Id, pane.Id, StringComparison.Ordinal))?.DisplayTitle;
        return string.IsNullOrWhiteSpace(displayTitle)
            ? pane.Title
            : $"{displayTitle} - {pane.Title}";
    }

    private static bool IsWorkspaceSwitchAvailable(ZellijSamplePane pane)
    {
        return !pane.IsOperationInProgress
            && !pane.HasRecordedUserPrompt
            && (pane.IsStarted || pane.StartupFailed);
    }

    private static bool TryNormalizeExistingWorkspacePath(string? workspacePath, out string normalizedWorkspacePath, out string? errorMessage)
    {
        if (string.IsNullOrWhiteSpace(workspacePath))
        {
            normalizedWorkspacePath = string.Empty;
            errorMessage = "Workspace path is required before starting a pane.";
            return false;
        }

        try
        {
            normalizedWorkspacePath = Path.GetFullPath(workspacePath);
        }
        catch (Exception ex)
        {
            normalizedWorkspacePath = string.Empty;
            errorMessage = $"Workspace path is invalid: {ex.Message}";
            return false;
        }

        if (!Directory.Exists(normalizedWorkspacePath))
        {
            errorMessage = "Workspace path must be an existing directory.";
            return false;
        }

        errorMessage = null;
        return true;
    }

    private static Border CreateWorkspaceHeaderHost(string automationName)
    {
        return new Border
        {
            Background = Brush.Parse("#111925"),
            BorderBrush = Brush.Parse("#2B3646"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(8),
            ClipToBounds = true,
        }.Also(border => AutomationProperties.SetName(border, automationName));
    }

    private static List<ZellijSampleTab> CreateTabs(string workspacePath)
    {
        return new List<ZellijSampleTab>
        {
            new(
                "tab-a",
                "Workspace A",
                workspacePath,
                new[]
                {
                    new ZellijSamplePane("a-1", "Operator"),
                    new ZellijSamplePane("a-2", "Reviewer"),
                    new ZellijSamplePane("a-3", "Planner"),
                    new ZellijSamplePane("a-4", "Verifier"),
                    new ZellijSamplePane("a-5", "Notes"),
                }),
            new(
                "tab-b",
                "Workspace B",
                workspacePath,
                new[]
                {
                    new ZellijSamplePane("b-1", "Primary"),
                    new ZellijSamplePane("b-2", "Parallel"),
                    new ZellijSamplePane("b-3", "Follow-up"),
                }),
        };
    }

    private ZellijSamplePane FindPane(string paneId)
    {
        return _tabs.SelectMany(tab => tab.Panes).Single(pane => string.Equals(pane.Id, paneId, StringComparison.Ordinal));
    }

    private ZellijSampleTab FindPaneOwner(ZellijSamplePane pane)
    {
        return _tabs.Single(tab => tab.Panes.Contains(pane));
    }

    private static string GetEffectiveWorkspacePath(ZellijSampleTab tab, ZellijSamplePane pane)
    {
        return string.IsNullOrWhiteSpace(pane.WorkspaceOverride) ? tab.WorkspacePath : pane.WorkspaceOverride!;
    }

    private static string GetPaneWorkspaceStatusText(ZellijSampleTab tab, ZellijSamplePane pane)
    {
        var desiredWorkspacePath = NormalizeDisplayWorkspace(GetEffectiveWorkspacePath(tab, pane));
        if (HasPendingWorkspaceChange(tab, pane))
        {
            return $"Running workspace: {pane.AppliedWorkspacePath}; next empty workspace: {desiredWorkspacePath}";
        }

        return desiredWorkspacePath;
    }

    private static bool HasPendingWorkspaceChange(ZellijSampleTab tab, ZellijSamplePane pane)
    {
        return pane.IsStarted
            && !WorkspacePathsEqual(pane.AppliedWorkspacePath, NormalizeDisplayWorkspace(GetEffectiveWorkspacePath(tab, pane)));
    }

    private static string NormalizeDisplayWorkspace(string workspacePath)
    {
        if (string.IsNullOrWhiteSpace(workspacePath))
        {
            return Directory.GetCurrentDirectory();
        }

        try
        {
            return Path.GetFullPath(workspacePath);
        }
        catch
        {
            return workspacePath;
        }
    }

    private static bool WorkspacePathsEqual(string? left, string? right)
    {
        return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    }
}

file static class ControlExtensions
{
    public static T Also<T>(this T value, Action<T> action)
    {
        action(value);
        return value;
    }
}
