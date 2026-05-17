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
    private readonly ComboBox _layoutSelector = new() { MinWidth = 150 };
    private readonly TextBox _workspacePathBox = new() { MinWidth = 280 };
    private readonly TextBlock _statusText = new() { TextWrapping = TextWrapping.Wrap };
    private readonly ListBox _hiddenPaneList = new() { MinHeight = 80 };
    private int _activeTabIndex;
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
        _statusText.Text = $"Added {pane.Title} to {tab.Title}. Use the center start affordance to create a runtime session.";
        return pane;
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
        var root = new Grid
        {
            Margin = new Thickness(12),
            ColumnDefinitions = new ColumnDefinitions("*,360"),
            RowDefinitions = new RowDefinitions("Auto,*"),
            RowSpacing = 10,
            ColumnSpacing = 10,
        };

        var toolbar = BuildToolbar();
        Grid.SetRow(toolbar, 0);
        Grid.SetColumn(toolbar, 0);
        Grid.SetColumnSpan(toolbar, 2);
        root.Children.Add(toolbar);

        var paneFrame = new Border
        {
            Background = Brush.Parse("#05080D"),
            BorderBrush = Brush.Parse("#283241"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(10),
            ClipToBounds = true,
            Child = _paneGrid,
        };
        Grid.SetRow(paneFrame, 1);
        Grid.SetColumn(paneFrame, 0);
        root.Children.Add(paneFrame);

        var side = BuildSidePanel();
        Grid.SetRow(side, 1);
        Grid.SetColumn(side, 1);
        root.Children.Add(side);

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

    private Control BuildToolbar()
    {
        _workspacePathBox.PropertyChanged += (_, args) =>
        {
            if (!_rendering && args.Property == TextBox.TextProperty)
            {
                ActiveTab.WorkspacePath = _workspacePathBox.Text ?? string.Empty;
                RenderActiveTab();
            }
        };
        AutomationProperties.SetName(_workspacePathBox, "Active sample tab workspace path");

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

        var previousButton = new Button { Content = "Previous layout" };
        previousButton.Click += (_, _) => CycleLayout(-1);
        AutomationProperties.SetName(previousButton, "Previous Zellij layout");

        var nextButton = new Button { Content = "Next layout" };
        nextButton.Click += (_, _) => CycleLayout(1);
        AutomationProperties.SetName(nextButton, "Next Zellij layout");

        var addPaneButton = new Button { Content = "+ Pane" };
        addPaneButton.Click += (_, _) => AddPaneToActiveTab();
        AutomationProperties.SetName(addPaneButton, "Add pane to active sample tab");

        return new Border
        {
            Background = Brush.Parse("#111925"),
            BorderBrush = Brush.Parse("#2B3646"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(10),
            Child = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new DockPanel
                    {
                        LastChildFill = true,
                        Children =
                        {
                            new TextBlock
                            {
                                Text = "Zellij sample host",
                                FontSize = 22,
                                FontWeight = FontWeight.SemiBold,
                                VerticalAlignment = VerticalAlignment.Center,
                            },
                        },
                    },
                    new TextBlock
                    {
                        Text = "Host-owned tabs, Zellij-style swap layout cycling, pane chrome, and real OpenCodeControl instances. Pane startup is available from the centered control affordance.",
                        Foreground = Brush.Parse("#B8C2D0"),
                        TextWrapping = TextWrapping.Wrap,
                    },
                    new WrapPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Children =
                        {
                            _tabButtons,
                            new TextBlock { Text = "Workspace", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 4, 0) },
                            _workspacePathBox,
                            new TextBlock { Text = "Layout", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 4, 0) },
                            _layoutSelector,
                            previousButton,
                            nextButton,
                            addPaneButton,
                        },
                    },
                },
            },
        };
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
            for (var i = 0; i < _tabs.Count; i++)
            {
                var tabIndex = i;
                var button = new Button
                {
                    Content = _tabs[i].Title,
                    FontWeight = tabIndex == _activeTabIndex ? FontWeight.SemiBold : FontWeight.Normal,
                };
                button.Click += (_, _) => SelectTab(tabIndex);
                AutomationProperties.SetName(button, $"Select sample tab {_tabs[i].Title}");
                _tabButtons.Children.Add(button);
            }

            _workspacePathBox.Text = ActiveTab.WorkspacePath;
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
            var pendingText = pendingPanes.Length == 0 ? string.Empty : $" Workspace changes pending for empty-session retargeting: {string.Join(", ", pendingPanes)}.";
            _statusText.Text = $"Tab '{ActiveTab.Title}' uses layout '{CurrentArrangement.LayoutName}'. Visible panes: {CurrentArrangement.VisiblePanes.Count}. Hidden panes: {CurrentArrangement.HiddenPanes.Count}. Runtime uses the built-in shared sidecar when a pane startup is requested.{pendingText}";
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

        var workspacePath = NormalizeDisplayWorkspace(GetEffectiveWorkspacePath(ActiveTab, pane));
        pane.Control.RuntimeConfiguration = new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspacePath,
            ServerEndpoint = null,
        };
        pane.AppliedWorkspacePath = workspacePath;
    }

    private bool TryApplyPaneRuntimeConfiguration(ZellijSamplePane pane, out string? errorMessage)
    {
        var workspacePath = GetEffectiveWorkspacePath(ActiveTab, pane);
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
                pane.StartupFailed = true;
                return;
            }

            _statusText.Text = $"Starting {pane.Title}...";
            await pane.ResetControlAsync(pane.Control, CancellationToken.None).ConfigureAwait(true);
            await pane.StartControlAsync(pane.Control, CancellationToken.None).ConfigureAwait(true);
            pane.IsStarted = true;
            pane.StartupFailed = false;
            _statusText.Text = $"Started {pane.Title} with workspace '{pane.AppliedWorkspacePath}'.";
        }
        catch (Exception ex)
        {
            pane.IsStarted = false;
            pane.StartupFailed = true;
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
            pane.StartupFailed = false;
            pane.HasRecordedUserPrompt = false;
            ConfigurePaneForDisplay(pane, force: true);
            _statusText.Text = $"Reset {pane.Title}; no pane was killed or archived by the sample shell.";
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
            _statusText.Text = $"Close blocked for {pane.Title}; a pane operation is in progress.";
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
            _statusText.Text = $"{pane.Title} already has a pane operation in progress.";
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
        UpdatePaneToolbarDetail(ActiveTab, pane);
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
            var folders = await dialog.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = $"Select workspace for {pane.Title}",
                AllowMultiple = false,
            }).ConfigureAwait(true);
            var selected = folders.FirstOrDefault();
            var localPath = selected?.TryGetLocalPath();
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

        return await dialog.ShowDialog<string?>(this).ConfigureAwait(true);
    }

    private async Task<bool> ChangePaneWorkspaceAsync(ZellijSamplePane pane, string workspacePath)
    {
        var ownerTab = FindPaneOwner(pane);
        var ownerWorkspacePath = NormalizeDisplayWorkspace(ownerTab.WorkspacePath);

        if (!IsWorkspaceSwitchAvailable(pane))
        {
            _statusText.Text = $"Workspace change is available for {pane.Title} only before the first recorded user message or after /new clears the pane.";
            UpdatePaneToolbarDetail(ownerTab, pane);
            return false;
        }

        if (!TryNormalizeExistingWorkspacePath(workspacePath, out var normalizedWorkspacePath, out var errorMessage))
        {
            _statusText.Text = errorMessage;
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
            _statusText.Text = $"Switching {pane.Title} to workspace '{normalizedWorkspacePath}'...";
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
                    _statusText.Text = $"Failed to switch {pane.Title} workspace: reset failed and the existing started pane was kept. {ex.Message}";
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
            _statusText.Text = $"Switched {pane.Title} to workspace '{pane.AppliedWorkspacePath}'.";
            return true;
        }
        catch (Exception ex)
        {
            pane.IsStarted = false;
            pane.StartupFailed = true;
            pane.HasRecordedUserPrompt = false;
            pane.Control.SetDraftText(draft);
            _statusText.Text = $"Failed to switch {pane.Title} workspace: {ex.Message}";
            return false;
        }
        finally
        {
            EndPaneOperation(pane);
            UpdatePaneToolbarDetail(ownerTab, pane);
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
