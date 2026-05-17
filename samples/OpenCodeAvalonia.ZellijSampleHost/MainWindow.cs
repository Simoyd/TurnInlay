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
    private readonly Grid _paneGrid = new() { RowSpacing = 8, ColumnSpacing = 8 };
    private readonly StackPanel _tabButtons = new() { Orientation = Orientation.Horizontal, Spacing = 6 };
    private readonly Border _topWorkspaceHeaderHost = CreateWorkspaceHeaderHost("Top workspace tabs");
    private readonly Border _leftWorkspaceHeaderHost = CreateWorkspaceHeaderHost("Left workspace list");
    private readonly ComboBox _layoutSelector = new() { MinWidth = 150 };
    private readonly TextBlock _statusText = new() { TextWrapping = TextWrapping.Wrap };
    private readonly ListBox _hiddenPaneList = new() { MinHeight = 80 };
    private Border? _paneFrame;
    private int _activeTabIndex;
    private bool _workspaceHeadersOnLeft;
    private bool _rendering;
    private bool _closeAfterShutdown;
    private bool _shutdownStarted;

    public MainWindow()
        : this(ZellijSampleHostSettings.CreateDefault())
    {
    }

    public MainWindow(ZellijSampleHostSettings settings)
    {
        _layoutDocument = ZellijLayoutParser.Parse(BuiltInLayoutText);
        _tabs = CreateTabs(settings.WorkspacePath);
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
        Closing += OnClosing;
        RenderActiveTab();
    }

    public IReadOnlyList<ZellijSampleTab> Tabs => _tabs;

    public ZellijSampleTab ActiveTab => _tabs[_activeTabIndex];

    public ZellijArrangedLayout CurrentArrangement { get; private set; } = null!;

    public IReadOnlyList<OpenCodeControl> VisibleControls => CurrentArrangement.VisiblePanes
        .Select(assignment => FindPane(assignment.Pane.Id).Control)
        .ToArray();

    public string StatusText => _statusText.Text ?? string.Empty;

    internal bool WorkspaceHeadersOnLeft => _workspaceHeadersOnLeft;

    internal Func<Window, Task>? WorkspaceEditorOpenedForTesting { get; set; }

    internal Func<Window, ZellijSampleTab, Task<string?>>? WorkspaceFolderPickerForTesting { get; set; }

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
            errorMessage = $"{pane.Title} is already running; Reset it before starting again.";
            return false;
        }

        var workspacePath = GetEffectiveWorkspacePath(ActiveTab, pane);
        if (string.IsNullOrWhiteSpace(workspacePath))
        {
            errorMessage = "Workspace path is required before starting a pane.";
            return false;
        }

        string normalizedWorkspacePath;
        try
        {
            normalizedWorkspacePath = Path.GetFullPath(workspacePath);
        }
        catch (Exception ex)
        {
            errorMessage = $"Workspace path is invalid: {ex.Message}";
            return false;
        }

        if (!Directory.Exists(normalizedWorkspacePath))
        {
            errorMessage = "Workspace path must be an existing directory.";
            return false;
        }

        pane.Control.RuntimeConfiguration = new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = normalizedWorkspacePath,
            ServerEndpoint = null,
        };
        pane.AppliedWorkspacePath = normalizedWorkspacePath;
        pane.Control.HeaderTitle = $"{ActiveTab.Title} / {pane.Title}";
        pane.Control.PlaceholderText = $"Prompt {pane.Title} in {ActiveTab.Title}";
        errorMessage = null;
        return true;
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
        tab.Panes.Add(pane);
        RenderActiveTab();
        _statusText.Text = $"Added {pane.Title} to {tab.Title}. It is not started; click Start to create a runtime session.";
        return pane;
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
            ColumnDefinitions = new ColumnDefinitions("Auto,*,360"),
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
        Grid.SetColumnSpan(_topWorkspaceHeaderHost, 2);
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

        var side = BuildSidePanel();
        Grid.SetRow(side, 1);
        Grid.SetColumn(side, 2);
        root.Children.Add(side);

        ApplyWorkspaceHeaderPlacement();

        return root;
    }

    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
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
        _statusText.Text = "Shutting down started or pending sample panes...";
        try
        {
            await ShutdownStartedPanesAsync(CancellationToken.None).ConfigureAwait(true);
            _statusText.Text = "Closed sample host after shutting down started or pending panes.";
        }
        catch (Exception ex)
        {
            _statusText.Text = $"Sample host close cleanup failed: {ex.Message}";
        }
        finally
        {
            _closeAfterShutdown = true;
            Close();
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

    private Control BuildSidePanel()
    {
        AutomationProperties.SetName(_hiddenPaneList, "Overflow hidden panes");
        return new Border
        {
            Background = Brush.Parse("#111925"),
            BorderBrush = Brush.Parse("#2B3646"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(12),
            Child = new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = "Sample shell state", FontSize = 16, FontWeight = FontWeight.SemiBold },
                    _statusText,
                    new TextBlock { Text = "Overflow-hidden panes", FontWeight = FontWeight.SemiBold },
                    _hiddenPaneList,
                    new TextBlock
                    {
                        Text = "Deferred: no persisted pane archive/retention, runtime delete/kill, provider/account UI, persistence/recovery proof, host tool mediation, embedded editor/browser/viewer/terminal, or WU11 live-validation claim.",
                        Foreground = Brush.Parse("#B8C2D0"),
                        TextWrapping = TextWrapping.Wrap,
                    },
                },
            },
        };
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
            _hiddenPaneList.ItemsSource = CurrentArrangement.HiddenPanes.Select(pane => $"{pane.Title} ({pane.Id})").ToArray();
            var pendingPanes = ActiveTab.Panes.Where(pane => HasPendingWorkspaceChange(ActiveTab, pane)).Select(pane => pane.Title).ToArray();
            var pendingText = pendingPanes.Length == 0 ? string.Empty : $" Workspace changes pending after Reset/Start for: {string.Join(", ", pendingPanes)}.";
            _statusText.Text = $"Tab '{ActiveTab.Title}' uses layout '{CurrentArrangement.LayoutName}'. Visible panes: {CurrentArrangement.VisiblePanes.Count}. Hidden panes: {CurrentArrangement.HiddenPanes.Count}. Runtime uses built-in shared sidecar only when a pane Start action is clicked.{pendingText}";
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
            if (pane.Control.GetVisualParent<Panel>() is { } parent)
            {
                parent.Children.Remove(pane.Control);
            }
        }
    }

    private Border BuildPaneChrome(ZellijPaneAssignment assignment)
    {
        var pane = FindPane(assignment.Pane.Id);
        ConfigurePaneForDisplay(pane);

        var overrideBox = new TextBox
        {
            Text = pane.WorkspaceOverride ?? string.Empty,
            MinWidth = 180,
        };
        AutomationProperties.SetName(overrideBox, $"Workspace override for {pane.Title}");
        overrideBox.PropertyChanged += (_, args) =>
        {
            if (args.Property == TextBox.TextProperty)
            {
                UpdatePaneWorkspaceOverride(pane, overrideBox.Text);
            }
        };

        var startButton = new Button { Content = "Start", IsEnabled = !pane.IsOperationInProgress && !pane.IsStarted };
        AutomationProperties.SetName(startButton, $"Start {pane.Title}");

        var resetButton = new Button { Content = "Reset", IsEnabled = !pane.IsOperationInProgress };
        AutomationProperties.SetName(resetButton, $"Reset {pane.Title}");
        var closeButton = new HoldToCloseButton { IsEnabled = !pane.IsOperationInProgress };
        AutomationProperties.SetName(closeButton, $"Hold to close sample pane {pane.Title}");
        pane.CurrentStartButton = startButton;
        pane.CurrentResetButton = resetButton;
        pane.CurrentCloseButton = closeButton;
        startButton.Click += async (_, _) => await StartPaneAsync(pane).ConfigureAwait(true);
        resetButton.Click += async (_, _) => await ResetPaneAsync(pane).ConfigureAwait(true);
        closeButton.HoldCompleted += async (_, _) => await ClosePaneAsync(pane).ConfigureAwait(true);

        var header = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto,Auto"),
            ColumnSpacing = 6,
        };
        header.Children.Add(new StackPanel
        {
            Spacing = 2,
            Children =
            {
                new TextBlock { Text = $"{assignment.DisplayTitle} - {pane.Title}", FontWeight = FontWeight.SemiBold },
                new TextBlock { Text = GetPaneWorkspaceStatusText(ActiveTab, pane), Foreground = Brush.Parse("#B8C2D0"), TextTrimming = TextTrimming.CharacterEllipsis },
            },
        });
        Grid.SetColumn(overrideBox, 1);
        Grid.SetColumn(startButton, 2);
        Grid.SetColumn(resetButton, 3);
        Grid.SetColumn(closeButton, 4);
        header.Children.Add(overrideBox);
        header.Children.Add(startButton);
        header.Children.Add(resetButton);
        header.Children.Add(closeButton);

        return new Border
        {
            BorderBrush = Brush.Parse("#334155"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Background = Brush.Parse("#0B1018"),
            ClipToBounds = true,
            Child = new Grid
            {
                RowDefinitions = new RowDefinitions("Auto,*"),
                Children =
                {
                    new Border
                    {
                        Background = Brush.Parse("#151F2C"),
                        Padding = new Thickness(8),
                        Child = header,
                    },
                    pane.Control,
                },
            },
        }.Also(border =>
        {
            Grid.SetRow(pane.Control, 1);
            AutomationProperties.SetName(border, $"Pane chrome {pane.Title}");
        });
    }

    private void ConfigurePaneForDisplay(ZellijSamplePane pane, bool force = false)
    {
        if (!force && (pane.IsStarted || pane.IsOperationInProgress))
        {
            return;
        }

        var workspacePath = NormalizeDisplayWorkspace(GetEffectiveWorkspacePath(ActiveTab, pane));
        pane.Control.RuntimeConfiguration = new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspacePath,
            ServerEndpoint = null,
        };
        pane.AppliedWorkspacePath = workspacePath;
    }

    private async Task StartPaneAsync(ZellijSamplePane pane)
    {
        if (!TryBeginPaneOperation(pane))
        {
            return;
        }

        try
        {
            if (!ConfigurePaneForStart(pane.Id, out var errorMessage))
            {
                _statusText.Text = errorMessage;
                return;
            }

            _statusText.Text = $"Starting {pane.Title}...";
            await pane.ResetControlAsync(pane.Control, CancellationToken.None).ConfigureAwait(true);
            await pane.StartControlAsync(pane.Control, CancellationToken.None).ConfigureAwait(true);
            pane.IsStarted = true;
            _statusText.Text = $"Started {pane.Title} with workspace '{pane.AppliedWorkspacePath}'.";
        }
        catch (Exception ex)
        {
            pane.IsStarted = false;
            _statusText.Text = $"Failed to start {pane.Title}: {ex.Message}";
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
            _statusText.Text = $"Resetting {pane.Title}...";
            await pane.ResetControlAsync(pane.Control, CancellationToken.None).ConfigureAwait(true);
            pane.IsStarted = false;
            ConfigurePaneForDisplay(pane, force: true);
            _statusText.Text = $"Reset {pane.Title}; workspace changes are staged for the next Start and no pane was killed or archived by the sample shell.";
        }
        catch (Exception ex)
        {
            _statusText.Text = $"Failed to reset {pane.Title}: {ex.Message}";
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
            _statusText.Text = $"Close blocked for {pane.Title}; a Start, Reset, or Close operation is in progress.";
            UpdatePaneButtons(pane);
            return;
        }

        var tab = FindPaneOwner(pane);
        if (!pane.IsStarted)
        {
            tab.Panes.Remove(pane);
            RenderActiveTab();
            _statusText.Text = $"Closed not-started sample pane {pane.Title}. No runtime shutdown, archive, or delete was performed.";
            return;
        }

        pane.IsOperationInProgress = true;
        UpdatePaneButtons(pane);
        try
        {
            _statusText.Text = $"Closing {pane.Title}; gracefully shutting down the started control first.";
            await pane.ShutdownControlAsync(pane.Control, CancellationToken.None).ConfigureAwait(true);
            pane.IsStarted = false;
            pane.IsOperationInProgress = false;
            tab.Panes.Remove(pane);
            RenderActiveTab();
            _statusText.Text = $"Closed {pane.Title} after successful control shutdown. No archive, delete, or runtime kill was performed.";
        }
        catch (Exception ex)
        {
            pane.IsOperationInProgress = false;
            UpdatePaneButtons(pane);
            _statusText.Text = $"Failed to close {pane.Title}: shutdown failed and the pane was kept. No archive, delete, or runtime kill was performed. {ex.Message}";
        }
    }

    private bool TryBeginPaneOperation(ZellijSamplePane pane)
    {
        if (pane.IsOperationInProgress)
        {
            _statusText.Text = $"{pane.Title} already has a Start, Reset, or Close operation in progress.";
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
        var startButton = pane.CurrentStartButton;
        var resetButton = pane.CurrentResetButton;
        var closeButton = pane.CurrentCloseButton;

        if (startButton is not null)
        {
            startButton.IsEnabled = !pane.IsOperationInProgress && !pane.IsStarted;
        }

        if (resetButton is not null)
        {
            resetButton.IsEnabled = !pane.IsOperationInProgress;
        }

        if (closeButton is not null)
        {
            closeButton.IsEnabled = !pane.IsOperationInProgress;
        }
    }

    private void UpdatePaneWorkspaceOverride(ZellijSamplePane pane, string? workspaceOverride)
    {
        pane.WorkspaceOverride = string.IsNullOrWhiteSpace(workspaceOverride) ? null : workspaceOverride;
        if (pane.IsStarted)
        {
            _statusText.Text = $"Workspace change for {pane.Title} is pending; Reset then Start the pane to apply it.";
            RenderActiveTab();
            _statusText.Text = $"Workspace change for {pane.Title} is pending; Reset then Start the pane to apply it.";
            return;
        }

        ConfigurePaneForDisplay(pane);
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

        Grid.SetColumn(_paneFrame, _workspaceHeadersOnLeft ? 1 : 0);
        Grid.SetColumnSpan(_paneFrame, _workspaceHeadersOnLeft ? 1 : 2);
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
        _statusText.Text = $"Workspace path for {tab.Title} updated. Started panes use the new path after Reset then Start.";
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
            return $"Running workspace: {pane.AppliedWorkspacePath}; pending after Reset/Start: {desiredWorkspacePath}";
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
