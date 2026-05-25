using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using OpenCodeAvalonia.Controls;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.ZellijSampleHost;

public sealed class MainWindow : Window
{
    private static readonly AttachedProperty<FocusRestoreTarget?> FocusRestoreTargetProperty =
        AvaloniaProperty.RegisterAttached<MainWindow, Control, FocusRestoreTarget?>("FocusRestoreTarget");

    private const double ThinPaneGap = 1;
    private const double WorkspaceChromeGap = 4;
    private const double WorkspaceChromeRowHeight = 26;
    private const double WorkspaceChromeIconTarget = 24;
    private const double WorkspaceLeftRailWidth = 206;
    private const double WorkspaceLayoutSelectorTopMinWidth = 134;
    private const double WorkspaceLayoutSelectorTopMaxWidth = 150;
    private const double WorkspaceLayoutSelectorLeftWidth = 96;
    private const double WorkspaceAddPaneLeftWidth = 62;
    private const double WorkspaceLeftSelectMaxWidth = 144;
    private const double WorkspaceLeftTitleMaxWidth = 126;
    private const double StackedPaneTabMaxWidth = 156;

    private readonly ZellijLayoutDocument _layoutDocument;
    private readonly IReadOnlyList<ZellijLayoutCatalogEntry> _layoutCatalog;
    private readonly List<ZellijSampleTab> _tabs;
    private readonly ZellijSampleHostSettings _settings;
    private readonly List<ZellijSampleModalMessage> _startupModalMessages = [];
    private readonly HashSet<string> _workspacesPendingRemoval = new(StringComparer.Ordinal);
    private readonly IReadOnlyList<ZellijSamplePane> _seededPanes;
    private IReadOnlyList<ZellijLayoutOption> _layoutOptions = Array.Empty<ZellijLayoutOption>();
    private IReadOnlyList<ComboBoxItem> _layoutSelectorItems = Array.Empty<ComboBoxItem>();
    private readonly CancellationTokenSource _defaultStartupCts = new();
    private readonly SemaphoreSlim _workspaceRemovalGate = new(1, 1);
    private readonly Grid _paneGrid = new() { RowSpacing = ThinPaneGap, ColumnSpacing = ThinPaneGap };
    private readonly StackPanel _tabButtons = new() { Orientation = Orientation.Horizontal, Spacing = WorkspaceChromeGap, Focusable = false };
    private readonly Border _workspaceHeaderCard = CreateWorkspaceHeaderHost("Workspace header card");
    private readonly ScrollViewer _workspaceHeaderScroller;
    private readonly Border _workspaceControlsSeparator = new()
    {
        Width = 1,
        Height = WorkspaceChromeRowHeight,
        Background = Brush.Parse("#3A4658"),
        Focusable = false,
        IsHitTestVisible = false,
    };
    private readonly Grid _workspaceHeaderContent = new() { Focusable = false };
    private readonly ComboBox _layoutSelector = new() { MinWidth = WorkspaceLayoutSelectorTopMinWidth, MaxWidth = WorkspaceLayoutSelectorTopMaxWidth, MinHeight = WorkspaceChromeRowHeight };
    private readonly Button _addPaneButton = new() { Content = "+ Pane", MinHeight = WorkspaceChromeRowHeight };
    private string _statusText = string.Empty;
    private int _activeTabIndex;
    private bool _workspaceHeadersOnLeft;
    private bool _rendering;
    private bool _closeAfterShutdown;
    private bool _shutdownStarted;
    private bool _defaultStartupStarted;
    private bool _startupFatal;
    private bool _suppressShellStateSave;
    private string? _lastInteractedPaneId;
    private int _nextWorkspaceOrdinal;

    public MainWindow()
        : this(ZellijSampleHostSettings.CreateDefault())
    {
    }

    public MainWindow(ZellijSampleHostSettings settings)
    {
        _settings = settings;
        _layoutDocument = ZellijLayoutParser.Parse(ZellijSampleLayouts.LayoutText);
        _layoutCatalog = ZellijSampleLayouts.CreateCatalog(_layoutDocument);
        var startupState = ZellijSampleShellStateStore.PrepareStartup(settings);
        if (!string.IsNullOrWhiteSpace(startupState.NoticeTitle) && !string.IsNullOrWhiteSpace(startupState.NoticeMessage))
        {
            _startupModalMessages.Add(new ZellijSampleModalMessage(startupState.NoticeTitle, startupState.NoticeMessage));
        }

        _startupFatal = startupState.Fatal;
        _suppressShellStateSave = startupState.SuppressSave;
        var restoredState = startupState.State;
        _tabs = restoredState is null
            ? CreateTabs(settings.WorkspacePath)
            : CreateTabs(restoredState, settings.WorkspacePath);
        _workspaceHeaderScroller = new ScrollViewer
        {
            Content = _tabButtons,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
        };
        _nextWorkspaceOrdinal = Math.Max(_tabs.Count + 1, restoredState?.NextWorkspaceOrdinal ?? 0);
        _seededPanes = _tabs.SelectMany(tab => tab.Panes).ToArray();
        foreach (var pane in _tabs.SelectMany(tab => tab.Panes))
        {
            WirePaneControl(pane);
        }

        foreach (var tab in _tabs)
        {
            tab.SelectedLayoutName ??= _layoutDocument.SwapLayouts.FirstOrDefault()?.Name;
        }

        _workspaceHeadersOnLeft = restoredState?.WorkspaceHeadersOnLeft ?? false;
        if (restoredState is not null)
        {
            var restoredActiveIndex = _tabs.FindIndex(tab => string.Equals(tab.Id, restoredState.ActiveTabId, StringComparison.Ordinal));
            _activeTabIndex = restoredActiveIndex >= 0 ? restoredActiveIndex : 0;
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

    internal IReadOnlyList<ZellijLayoutOption> CurrentLayoutOptions => _layoutOptions;

    internal bool WorkspaceHeadersOnLeft => _workspaceHeadersOnLeft;

    internal IReadOnlyList<ZellijSampleModalMessage> ModalMessagesForTesting => _startupModalMessages;

    internal Func<Window, ZellijSampleModalMessage, Task>? ModalDialogForTesting { get; set; }

    internal ZellijSampleShellState ExportShellStateForTesting()
    {
        return ExportShellState();
    }

    internal void SaveShellStateForTesting(string filePath)
    {
        SaveShellState(filePath);
    }

    internal void MarkPaneAsCurrentForTesting(string paneId)
    {
        MarkPaneAsSourceCandidate(FindPane(paneId));
    }

    internal Func<Window, Task>? WorkspaceEditorOpenedForTesting { get; set; }

    internal Func<Window, Task>? WorkspaceAddOpenedForTesting { get; set; }

    internal Func<Window, Task>? WorkspaceRenameOpenedForTesting { get; set; }

    internal Func<Window, ZellijSampleTab, Task<string?>>? WorkspaceFolderPickerForTesting { get; set; }

    internal Func<Window, ZellijSamplePane, Task>? PaneWorkspaceDialogOpenedForTesting { get; set; }

    internal Func<Window, ZellijSamplePane, Task<string?>>? PaneWorkspaceFolderPickerForTesting { get; set; }

    internal Func<string, CancellationToken, Task<ZellijSampleModelDefaultState?>>? ModelDefaultBootstrapForTesting { get; set; }

    public void SelectTab(int index)
    {
        if (index < 0 || index >= _tabs.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        if (TryBlockWorkspaceRemovalPending(_tabs[index], "Select"))
        {
            return;
        }

        _activeTabIndex = index;
        RenderActiveTab();
    }

    private void SelectTabById(string tabId)
    {
        var index = FindTabIndexById(tabId);
        if (index < 0)
        {
            _statusText = "Select blocked because the workspace is no longer open.";
            return;
        }

        SelectTab(index);
    }

    public void SelectLayout(string layoutName)
    {
        if (TryBlockWorkspaceRemovalPending(ActiveTab, "Layout change"))
        {
            return;
        }

        var option = EvaluateLayoutOptions(ActiveTab.Panes.Select(pane => pane.ToDescriptor()).ToArray())
            .FirstOrDefault(candidate => string.Equals(candidate.Name, layoutName, StringComparison.OrdinalIgnoreCase));
        if (option is null)
        {
            _statusText = $"Layout change blocked because '{layoutName}' is not in the sample layout catalog.";
            return;
        }

        if (!option.IsSelectable)
        {
            _statusText = $"Layout change blocked because '{option.Name}' is unavailable for {ActiveTab.Title}: {option.DisabledReason}";
            return;
        }

        ActiveTab.SelectedLayoutName = layoutName;
        RenderActiveTab();
    }

    public void CycleLayout(int delta)
    {
        if (TryBlockWorkspaceRemovalPending(ActiveTab, "Layout change"))
        {
            return;
        }

        var options = EvaluateLayoutOptions(ActiveTab.Panes.Select(pane => pane.ToDescriptor()).ToArray())
            .Where(option => option.IsSelectable)
            .ToArray();
        if (options.Length <= 1 || delta == 0)
        {
            return;
        }

        var names = options.Select(option => option.Name).ToArray();
        var currentIndex = Array.FindIndex(names, name => string.Equals(name, ActiveTab.SelectedLayoutName, StringComparison.OrdinalIgnoreCase));
        if (currentIndex < 0)
        {
            currentIndex = delta > 0 ? -1 : 0;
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
        if (TryFindPaneOwner(pane, out var ownerTab) && IsWorkspaceRemovalPending(ownerTab))
        {
            errorMessage = $"Start blocked for {pane.Title} because workspace removal is pending for {ownerTab.Title}.";
            return false;
        }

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

    internal ZellijSamplePane? AddPaneToActiveTab()
    {
        var tab = ActiveTab;
        if (TryBlockWorkspaceRemovalPending(tab, "Add pane"))
        {
            return null;
        }

        var pane = tab.CreateNextPane();
        ApplyWorkspaceDefaultToNewPane(tab, pane);
        WirePaneControl(pane);
        tab.Panes.Add(pane);
        RenderActiveTab();
        if (TrySelectPaneInAnyStack(tab, pane.Id, CurrentArrangement.Root))
        {
            RenderActiveTab();
        }

        _statusText = $"Added {pane.Title} to {tab.Title}; starting runtime session...";
        _ = StartAddedPaneAsync(tab, pane, _defaultStartupCts.Token);
        return pane;
    }

    internal ZellijSampleTab? AddWorkspace(string title, string workspacePath)
    {
        if (TryBlockAnyWorkspaceRemovalPending("Add workspace"))
        {
            return null;
        }

        if (!TryNormalizeWorkspaceTitle(title, null, out var normalizedTitle, out var titleError))
        {
            _statusText = titleError ?? string.Empty;
            return null;
        }

        if (!TryNormalizeExistingWorkspacePath(workspacePath, out var normalizedWorkspacePath, out var pathError))
        {
            _statusText = pathError ?? string.Empty;
            return null;
        }

        var ordinal = _nextWorkspaceOrdinal++;
        var id = $"tab-dynamic-{ordinal}";
        var pane = new ZellijSamplePane($"{id}-1", "Operator");
        var tab = new ZellijSampleTab(id, normalizedTitle, normalizedWorkspacePath, new[] { pane })
        {
            SelectedLayoutName = _layoutDocument.SwapLayouts.FirstOrDefault()?.Name,
            ModelDefault = ActiveTab.ModelDefault,
            IsModelDefaultCleared = ActiveTab.ModelDefault is null && ActiveTab.IsModelDefaultCleared,
        };
        ApplyWorkspaceDefaultToNewPane(tab, pane);
        WirePaneControl(pane);

        _tabs.Add(tab);
        _activeTabIndex = _tabs.Count - 1;
        RenderActiveTab();
        _statusText = $"Added workspace {tab.Title}; starting initial pane...";
        _ = StartAddedPaneAsync(tab, pane, _defaultStartupCts.Token);
        return tab;
    }

    internal bool RenameWorkspace(string workspaceId, string title)
    {
        var tab = FindTabByIdOrDefault(workspaceId);
        if (tab is null)
        {
            _statusText = "Rename blocked because the workspace is no longer open.";
            return false;
        }

        if (TryBlockWorkspaceRemovalPending(tab, "Rename"))
        {
            return false;
        }

        if (!TryNormalizeWorkspaceTitle(title, tab, out var normalizedTitle, out var errorMessage))
        {
            _statusText = errorMessage ?? string.Empty;
            return false;
        }

        var previousTitle = tab.Title;
        tab.Title = normalizedTitle;
        RenderActiveTab();
        _statusText = $"Renamed workspace {previousTitle} to {tab.Title}. Pane titles and runtime sessions were not renamed.";
        return true;
    }

    internal bool ChangeWorkspacePath(string workspaceId, string workspacePath)
    {
        var tab = FindTabByIdOrDefault(workspaceId);
        if (tab is null)
        {
            _statusText = "Workspace path change blocked because the workspace is no longer open.";
            return false;
        }

        if (TryBlockWorkspaceRemovalPending(tab, "Workspace path change"))
        {
            return false;
        }

        if (!TryNormalizeExistingWorkspacePath(workspacePath, out var normalizedWorkspacePath, out var errorMessage))
        {
            _statusText = errorMessage ?? string.Empty;
            return false;
        }

        tab.WorkspacePath = normalizedWorkspacePath;
        RenderActiveTab();
        _statusText = $"Workspace path for {tab.Title} updated. Started panes keep their current workspace until an empty pane is switched or restarted.";
        return true;
    }

    internal Task<bool> RemoveWorkspaceAsync(string workspaceId)
    {
        return RemoveWorkspaceAsync(workspaceId, CancellationToken.None);
    }

    private async Task<bool> RemoveWorkspaceAsync(string workspaceId, CancellationToken cancellationToken)
    {
        await _workspaceRemovalGate.WaitAsync(cancellationToken).ConfigureAwait(true);
        try
        {
            var tab = FindTabByIdOrDefault(workspaceId);
            if (tab is null)
            {
                _statusText = "Remove blocked because the workspace is no longer open.";
                return false;
            }

            if (_tabs.Count == 1)
            {
                RenderActiveTab();
                _statusText = "Remove blocked because at least one workspace is required.";
                return false;
            }

            if (tab.Panes.Any(pane => pane.IsOperationInProgress))
            {
                RenderActiveTab();
                _statusText = $"Remove blocked for {tab.Title}; a pane operation is in progress.";
                return false;
            }

            _workspacesPendingRemoval.Add(tab.Id);
            RenderActiveTab();

            var paneSnapshot = tab.Panes.ToArray();
            var titleSnapshot = tab.Title;
            var workspacePathSnapshot = tab.WorkspacePath;
            var startedPanes = tab.Panes.Where(pane => pane.IsStarted).ToArray();
            var failures = new List<Exception>();
            foreach (var pane in startedPanes)
            {
                cancellationToken.ThrowIfCancellationRequested();
                pane.IsOperationInProgress = true;
                UpdatePaneButtons(pane);
                try
                {
                    _statusText = $"Removing {tab.Title}; shutting down {pane.Title} first.";
                    await pane.ShutdownControlAsync(pane.Control, cancellationToken).ConfigureAwait(true);
                    pane.IsStarted = false;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    failures.Add(new InvalidOperationException($"Failed to shut down pane {pane.Title} ({pane.Id}).", ex));
                }
                finally
                {
                    pane.IsOperationInProgress = false;
                    UpdatePaneButtons(pane);
                }
            }

            if (failures.Count > 0)
            {
                _workspacesPendingRemoval.Remove(tab.Id);
                RenderActiveTab();
                _statusText = $"Failed to remove {tab.Title}: shutdown failed and the workspace was kept. No archive, delete, or runtime kill was performed. {failures[0].InnerException?.Message ?? failures[0].Message}";
                return false;
            }

            if (HasWorkspaceChangedDuringRemoval(tab, paneSnapshot, titleSnapshot, workspacePathSnapshot, startedPanes))
            {
                _workspacesPendingRemoval.Remove(tab.Id);
                RenderActiveTab();
                _statusText = $"Remove blocked for {tab.Title}; the workspace changed while shutdown was pending, so it was kept.";
                return false;
            }

            var tabIndex = _tabs.IndexOf(tab);
            if (tabIndex < 0)
            {
                _workspacesPendingRemoval.Remove(tab.Id);
                RenderActiveTab();
                _statusText = "Remove blocked because the workspace is no longer open.";
                return false;
            }

            if (_tabs.Count == 1)
            {
                _workspacesPendingRemoval.Remove(tab.Id);
                RenderActiveTab();
                _statusText = "Remove blocked because at least one workspace is required.";
                return false;
            }

            var removedTitle = tab.Title;
            var activeTab = _activeTabIndex >= 0 && _activeTabIndex < _tabs.Count ? _tabs[_activeTabIndex] : null;
            _tabs.RemoveAt(tabIndex);
            if (ReferenceEquals(activeTab, tab))
            {
                _activeTabIndex = Math.Min(tabIndex, _tabs.Count - 1);
            }
            else if (activeTab is not null)
            {
                var activeIndex = _tabs.IndexOf(activeTab);
                _activeTabIndex = activeIndex < 0 ? Math.Min(_activeTabIndex, _tabs.Count - 1) : activeIndex;
            }
            else
            {
                _activeTabIndex = Math.Min(_activeTabIndex, _tabs.Count - 1);
            }

            _workspacesPendingRemoval.Remove(tab.Id);
            RenderActiveTab();
            _statusText = $"Removed workspace {removedTitle} after shutting down {startedPanes.Length} started pane(s). No archive, delete, or runtime kill was performed.";
            return true;
        }
        finally
        {
            _workspacesPendingRemoval.Remove(workspaceId);
            _workspaceRemovalGate.Release();
        }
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

            if (!_tabs.Contains(tab) || !tab.Panes.Contains(pane))
            {
                _statusText = $"Skipped startup for removed sample pane {pane.Title}.";
                return;
            }

            if (IsWorkspaceRemovalPending(tab))
            {
                _statusText = $"Skipped startup for {pane.Title} because workspace removal is pending for {tab.Title}.";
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
            Margin = new Thickness(ThinPaneGap),
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            RowDefinitions = new RowDefinitions("Auto,*"),
            RowSpacing = ThinPaneGap,
            ColumnSpacing = ThinPaneGap,
        };

        var controls = BuildWorkspaceControls();
        AutomationProperties.SetName(_workspaceControlsSeparator, "Workspace controls separator");
        AutomationProperties.SetName(_workspaceHeaderContent, "Workspace header content");
        AutomationProperties.SetName(_workspaceHeaderScroller, "Workspace header scroll viewer");
        _workspaceHeaderContent.Children.Add(controls);
        _workspaceHeaderContent.Children.Add(_workspaceControlsSeparator);
        _workspaceHeaderContent.Children.Add(_workspaceHeaderScroller);
        _workspaceHeaderCard.Child = _workspaceHeaderContent;
        root.Children.Add(_workspaceHeaderCard);

        AutomationProperties.SetName(_paneGrid, "Sample pane layout host");
        Grid.SetRow(_paneGrid, 1);
        root.Children.Add(_paneGrid);

        ApplyWorkspaceHeaderPlacement();

        return root;
    }

    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_closeAfterShutdown)
        {
            _defaultStartupCts.Cancel();
            Closing -= OnClosing;
            return;
        }

        e.Cancel = true;
        if (_shutdownStarted)
        {
            return;
        }

        if (!_suppressShellStateSave && !await TrySaveConfiguredShellStateAsync().ConfigureAwait(true))
        {
            return;
        }

        _defaultStartupCts.Cancel();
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
            foreach (var message in _startupModalMessages)
            {
                await ShowModalMessageAsync(message).ConfigureAwait(true);
            }

            if (_startupFatal)
            {
                _suppressShellStateSave = true;
                _shutdownStarted = true;
                _closeAfterShutdown = true;
                Close();
                return;
            }

            await SeedMissingWorkspaceModelDefaultsAsync(_defaultStartupCts.Token).ConfigureAwait(true);
            // Startup default seeding runs after the constructor-rendered chrome exists.
            RenderActiveTab();
            await StartSeededPanesAsync(_defaultStartupCts.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException) when (_defaultStartupCts.IsCancellationRequested)
        {
            _statusText = "Default pane startup canceled during sample host shutdown.";
        }
    }

    private async Task ShowModalMessageAsync(ZellijSampleModalMessage message)
    {
        if (ModalDialogForTesting is { } showForTesting)
        {
            await showForTesting(this, message).ConfigureAwait(true);
            return;
        }

        var dialog = new Window
        {
            Title = message.Title,
            Width = 560,
            Height = 260,
            MinWidth = 460,
            MinHeight = 220,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        dialog.Content = BuildModalMessageContent(message, dialog);
        await dialog.ShowDialog(this).ConfigureAwait(true);
    }

    private static Control BuildModalMessageContent(ZellijSampleModalMessage message, Window dialog)
    {
        var closeButton = new Button
        {
            Content = "OK",
            HorizontalAlignment = HorizontalAlignment.Right,
            MinWidth = 84,
        };
        var panel = new StackPanel
        {
            Spacing = 14,
            Margin = new Thickness(18),
            Children =
            {
                new TextBlock
                {
                    Text = message.Title,
                    FontWeight = FontWeight.SemiBold,
                    TextWrapping = TextWrapping.Wrap,
                },
                new TextBlock
                {
                    Text = message.Message,
                    TextWrapping = TextWrapping.Wrap,
                },
                closeButton,
            },
        };
        closeButton.Click += (_, _) => dialog.Close();
        return panel;
    }

    private Control BuildWorkspaceControls()
    {
        _layoutSelector.SelectionChanged += (_, _) =>
        {
            var selected = (_layoutSelector.SelectedItem as ComboBoxItem)?.Tag as ZellijLayoutOption;
            if (!_rendering
                && selected is not null
                && !IsWorkspaceRemovalPending(ActiveTab)
                && !string.Equals(ActiveTab.SelectedLayoutName, selected.Name, StringComparison.Ordinal))
            {
                SelectLayout(selected.Name);
                if (!selected.IsSelectable)
                {
                    SetLayoutSelectorSelection(ActiveTab.SelectedLayoutName);
                }
            }
        };
        AutomationProperties.SetName(_layoutSelector, "Zellij swap layout selector");
        _layoutSelector.Classes.Add("zellijChromeCombo");
        ToolTip.SetTip(_layoutSelector, "Choose the active Zellij sample layout.");

        var placementButton = new Button { Content = "⇄", MinHeight = WorkspaceChromeRowHeight, MinWidth = WorkspaceChromeIconTarget, Width = WorkspaceChromeIconTarget, Padding = new Thickness(0) };
        placementButton.Classes.Add("zellijChromeButton");
        placementButton.Classes.Add("zellijWorkspaceAction");
        placementButton.Click += (_, _) => ToggleWorkspaceHeaderPlacement();
        AutomationProperties.SetName(placementButton, "Toggle workspace headers top or left");
        ToolTip.SetTip(placementButton, "Move workspace headers between the top strip and left rail.");

        _addPaneButton.Click += (_, _) => AddPaneToActiveTab();
        _addPaneButton.Classes.Add("zellijChromeButton");
        AutomationProperties.SetName(_addPaneButton, "Add pane to active sample tab");
        ToolTip.SetTip(_addPaneButton, "Add a pane to the active sample workspace.");

        return new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            Focusable = false,
            Children =
            {
                placementButton,
                _addPaneButton,
                _layoutSelector,
            },
        }.Also(panel => AutomationProperties.SetName(panel, "Workspace header controls"));
    }

    private void RefreshLayoutSelectorOptions(IReadOnlyList<ZellijPaneDescriptor> panes)
    {
        _layoutOptions = EvaluateLayoutOptions(panes);
        _layoutSelectorItems = _layoutOptions.Select(CreateLayoutSelectorItem).ToArray();
        _layoutSelector.ItemsSource = _layoutSelectorItems;
    }

    private IReadOnlyList<ZellijLayoutOption> EvaluateLayoutOptions(IReadOnlyList<ZellijPaneDescriptor> panes)
    {
        return _layoutCatalog.Select(entry => EvaluateLayoutOption(entry, panes)).ToArray();
    }

    private ZellijLayoutOption EvaluateLayoutOption(ZellijLayoutCatalogEntry entry, IReadOnlyList<ZellijPaneDescriptor> panes)
    {
        if (!entry.IsTiled)
        {
            return new ZellijLayoutOption(entry.Name, false, entry.DisabledReason ?? ZellijSampleLayouts.UnsupportedFloatingReason);
        }

        var arranged = ZellijLayoutEngine.ArrangeSpecificLayout(_layoutDocument, entry.Name, panes);
        if (arranged is null)
        {
            return new ZellijLayoutOption(entry.Name, false, $"No matching tiled variant for {panes.Count} pane(s).");
        }

        if (!string.Equals(arranged.LayoutName, entry.Name, StringComparison.Ordinal))
        {
            return new ZellijLayoutOption(entry.Name, false, $"Requested layout resolved as '{arranged.LayoutName}'.");
        }

        if (arranged.HiddenPanes.Count > 0)
        {
            return new ZellijLayoutOption(entry.Name, false, $"Would hide {arranged.HiddenPanes.Count} pane(s).");
        }

        return new ZellijLayoutOption(entry.Name, true, null);
    }

    private static ComboBoxItem CreateLayoutSelectorItem(ZellijLayoutOption option)
    {
        var item = new ComboBoxItem
        {
            Content = option.Name,
            Tag = option,
            IsEnabled = option.IsSelectable,
            Opacity = option.IsSelectable ? 1.0 : 0.52,
        };
        item.Classes.Add("zellijLayoutOption");

        if (option.IsSelectable)
        {
            AutomationProperties.SetName(item, $"Layout {option.Name}");
            ToolTip.SetTip(item, $"Use layout {option.Name}.");
        }
        else
        {
            var reason = option.DisabledReason ?? "Layout is unavailable.";
            AutomationProperties.SetName(item, $"Layout {option.Name} unavailable: {reason}");
            AutomationProperties.SetHelpText(item, reason);
            ToolTip.SetTip(item, reason);
        }

        return item;
    }

    private void SetLayoutSelectorSelection(string? layoutName)
    {
        _layoutSelector.SelectedItem = _layoutSelectorItems.FirstOrDefault(item =>
            item.Tag is ZellijLayoutOption option
            && string.Equals(option.Name, layoutName, StringComparison.OrdinalIgnoreCase));
    }

    private bool ShouldSyncSelectedLayout(ZellijArrangedLayout arrangement, IReadOnlyList<ZellijPaneDescriptor> panes)
    {
        if (arrangement.HiddenPanes.Count > 0
            || string.Equals(arrangement.LayoutName, "empty", StringComparison.OrdinalIgnoreCase)
            || string.Equals(arrangement.LayoutName, "fallback", StringComparison.OrdinalIgnoreCase)
            || string.Equals(arrangement.LayoutName, ActiveTab.SelectedLayoutName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return _layoutOptions.Any(option => option.IsSelectable && string.Equals(option.Name, arrangement.LayoutName, StringComparison.OrdinalIgnoreCase))
            && ZellijLayoutEngine.ArrangeSpecificLayout(_layoutDocument, arrangement.LayoutName, panes) is { HiddenPanes.Count: 0 } exact
            && string.Equals(exact.LayoutName, arrangement.LayoutName, StringComparison.Ordinal);
    }

    private void RenderActiveTab()
    {
        if (_rendering)
        {
            return;
        }

        var focusedTarget = CaptureFocusedRestoreTarget();
        _rendering = true;
        try
        {
            _tabButtons.Children.Clear();
            _tabButtons.Orientation = _workspaceHeadersOnLeft ? Orientation.Vertical : Orientation.Horizontal;
            foreach (var tab in _tabs)
            {
                _tabButtons.Children.Add(BuildWorkspaceHeaderItem(tab));
            }

            _tabButtons.Children.Add(CreateAddWorkspaceButton());

            var activeRemovalPending = IsWorkspaceRemovalPending(ActiveTab);
            var paneDescriptors = ActiveTab.Panes.Select(pane => pane.ToDescriptor()).ToArray();
            RefreshLayoutSelectorOptions(paneDescriptors);
            _addPaneButton.IsEnabled = !activeRemovalPending;
            _layoutSelector.IsEnabled = !activeRemovalPending;

            CurrentArrangement = ZellijLayoutEngine.Arrange(
                _layoutDocument,
                ActiveTab.SelectedLayoutName,
                paneDescriptors);
            if (ShouldSyncSelectedLayout(CurrentArrangement, paneDescriptors))
            {
                ActiveTab.SelectedLayoutName = CurrentArrangement.LayoutName;
            }

            PruneStackSelections(ActiveTab, CurrentArrangement.Root);
            SetLayoutSelectorSelection(ActiveTab.SelectedLayoutName);

            DetachPaneControls();
            _paneGrid.Children.Clear();
            _paneGrid.RowDefinitions.Clear();
            _paneGrid.ColumnDefinitions.Clear();
            BuildResolvedNode(CurrentArrangement.Root, _paneGrid);
            var pendingPanes = ActiveTab.Panes.Where(pane => HasPendingWorkspaceChange(ActiveTab, pane)).Select(pane => pane.Title).ToArray();
            var pendingText = pendingPanes.Length == 0 ? string.Empty : $" Workspace changes pending for empty-session retargeting: {string.Join(", ", pendingPanes)}.";
            var removalText = activeRemovalPending ? " Workspace removal is pending; workspace actions are temporarily disabled." : string.Empty;
            _statusText = $"Tab '{ActiveTab.Title}' uses layout '{CurrentArrangement.LayoutName}'. Visible panes: {CurrentArrangement.VisiblePanes.Count}. Hidden panes: {CurrentArrangement.HiddenPanes.Count}. Constructor-seeded and added panes start automatically; failed startups keep the center affordance for retry.{pendingText}{removalText}";
            RestoreFocus(focusedTarget);
        }
        finally
        {
            _rendering = false;
        }
    }

    private Control BuildWorkspaceHeaderItem(ZellijSampleTab tab)
    {
        var tabId = tab.Id;
        var isActive = string.Equals(ActiveTab.Id, tabId, StringComparison.Ordinal);
        var removalPending = IsWorkspaceRemovalPending(tab);
        var titleText = new TextBlock
        {
            Text = tab.Title,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = _workspaceHeadersOnLeft ? WorkspaceLeftTitleMaxWidth : 180,
        };

        var selectButton = new Button
        {
            Content = titleText,
            FontWeight = isActive ? FontWeight.SemiBold : FontWeight.Normal,
            MinWidth = 0,
            MinHeight = WorkspaceChromeRowHeight,
            MaxWidth = _workspaceHeadersOnLeft ? WorkspaceLeftSelectMaxWidth : 196,
            IsEnabled = !removalPending,
        };
        selectButton.Classes.Add("zellijChromeButton");
        selectButton.Classes.Add("zellijWorkspaceSelect");
        if (isActive)
        {
            selectButton.Classes.Add("zellijChromeActive");
        }

        var contextMenu = CreateWorkspaceContextMenu(tabId, tab.Title);
        selectButton.ContextMenu = contextMenu;
        selectButton.Click += (_, _) => SelectTabById(tabId);
        SetFocusRestoreTarget(selectButton, new FocusRestoreTarget(FocusRestoreTargetKind.WorkspaceSelect, tabId, null));
        selectButton.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Apps && (e.Key != Key.F10 || !e.KeyModifiers.HasFlag(KeyModifiers.Shift)))
            {
                return;
            }

            contextMenu.Open(selectButton);
            e.Handled = true;
        };
        var defaultDescription = DescribeWorkspaceModelDefault(tab);
        AutomationProperties.SetName(selectButton, $"Select workspace {tab.Title}");
        AutomationProperties.SetHelpText(selectButton, $"Workspace default for future panes: {defaultDescription}. Active pane current model is separate.");
        ToolTip.SetTip(selectButton, $"{tab.Title}\nWorkspace default for future panes: {defaultDescription}");

        var removeButton = new HoldToCloseButton
        {
            IsEnabled = _tabs.Count > 1 && !removalPending,
            Margin = new Thickness(2, 0, 3, 0),
        };
        removeButton.Classes.Add("zellijWorkspaceHoldClose");
        SetFocusRestoreTarget(removeButton, new FocusRestoreTarget(FocusRestoreTargetKind.WorkspaceRemove, tabId, null));
        removeButton.HoldCompleted += async (_, _) => await RemoveWorkspaceAsync(tabId).ConfigureAwait(true);
        var removeTip = removalPending
            ? $"Workspace removal is already pending for {tab.Title}."
            : _tabs.Count > 1
            ? $"Hold X, Space, or Enter to remove {tab.Title}."
            : "At least one workspace is required.";
        AutomationProperties.SetName(removeButton, removalPending
            ? $"Removing workspace {tab.Title}"
            : _tabs.Count > 1
            ? $"Hold to remove workspace {tab.Title}"
            : $"Cannot remove final workspace {tab.Title}");
        ToolTip.SetTip(removeButton, removeTip);

        var itemContent = new Grid
        {
            MinHeight = WorkspaceChromeRowHeight,
            Focusable = false,
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
        };
        itemContent.Children.Add(selectButton);
        Grid.SetColumn(removeButton, 1);
        itemContent.Children.Add(removeButton);

        var item = new Border
        {
            MinHeight = WorkspaceChromeRowHeight,
            Focusable = false,
            Child = itemContent,
        };
        item.Classes.Add("zellijWorkspaceRow");
        item.Classes.Add("zellijWorkspaceTabBubble");
        item.Classes.Add(_workspaceHeadersOnLeft ? "zellijWorkspaceVerticalTab" : "zellijWorkspaceHorizontalTab");
        if (!isActive && !_workspaceHeadersOnLeft)
        {
            item.Classes.Add("zellijWorkspaceHorizontalSeparated");
        }

        if (isActive)
        {
            item.Classes.Add("zellijChromeActive");
        }

        AutomationProperties.SetName(item, $"Workspace header item {tab.Title}");
        ToolTip.SetTip(item, tab.Title);
        return item;
    }

    private ContextMenu CreateWorkspaceContextMenu(string workspaceId, string title)
    {
        var removalPending = _workspacesPendingRemoval.Contains(workspaceId);
        var statusItem = new MenuItem { IsEnabled = false };

        var setDefaultItem = new MenuItem { Header = "Set workspace default from current pane" };
        setDefaultItem.Click += (_, _) => SetWorkspaceDefaultFromCurrentPane(workspaceId);

        var clearDefaultItem = new MenuItem { Header = "Clear workspace default" };
        clearDefaultItem.Click += (_, _) => ClearWorkspaceDefault(workspaceId);

        var renameItem = new MenuItem { Header = "Rename workspace", IsEnabled = !removalPending };
        renameItem.Click += async (_, _) => await ShowWorkspaceRenameAsync(workspaceId).ConfigureAwait(true);
        AutomationProperties.SetName(renameItem, $"Rename workspace {title}");

        var pathItem = new MenuItem { Header = "Change workspace path", IsEnabled = !removalPending };
        pathItem.Click += async (_, _) => await ShowWorkspaceEditorAsync(workspaceId).ConfigureAwait(true);
        AutomationProperties.SetName(pathItem, $"Change workspace path for {title}");

        var contextMenu = new ContextMenu
        {
            ItemsSource = new[] { statusItem, setDefaultItem, clearDefaultItem, renameItem, pathItem },
        };
        contextMenu.DataContext = new WorkspaceContextMenuState(workspaceId, title, statusItem, setDefaultItem, clearDefaultItem, renameItem, pathItem);
        RefreshWorkspaceContextMenu(contextMenu);
        return contextMenu;
    }

    private void RefreshWorkspaceContextMenus()
    {
        foreach (var contextMenu in _tabButtons.GetVisualDescendants()
            .OfType<Button>()
            .Select(button => button.ContextMenu)
            .OfType<ContextMenu>())
        {
            RefreshWorkspaceContextMenu(contextMenu);
        }
    }

    private void RefreshWorkspaceContextMenu(ContextMenu contextMenu)
    {
        if (contextMenu.DataContext is not WorkspaceContextMenuState state)
        {
            return;
        }

        var tab = FindTabByIdOrDefault(state.WorkspaceId);
        var defaultDescription = tab is null ? "unavailable" : DescribeWorkspaceModelDefault(tab);
        state.StatusItem.Header = $"Workspace default: {defaultDescription}";
        AutomationProperties.SetName(state.StatusItem, $"Workspace default for {state.Title}: {defaultDescription}");
        AutomationProperties.SetHelpText(state.StatusItem, "This default applies only to future fresh panes. It is separate from the active pane current model.");
        ToolTip.SetTip(state.StatusItem, "Workspace default applies to future fresh panes only; active pane current model is separate.");

        var removalPending = _workspacesPendingRemoval.Contains(state.WorkspaceId);
        var setState = EvaluateSetWorkspaceDefaultState(state.WorkspaceId);
        state.SetDefaultItem.IsEnabled = !removalPending && setState.Target is not null;
        var setHelp = setState.Target is null ? setState.DisabledReason : $"Set {state.Title}'s future-pane default to {FormatModelDefault(setState.Target)}.";
        AutomationProperties.SetName(state.SetDefaultItem, $"Set workspace default from current pane for {state.Title}");
        AutomationProperties.SetHelpText(state.SetDefaultItem, setHelp);
        ToolTip.SetTip(state.SetDefaultItem, setHelp);

        var isActiveWorkspace = tab is not null && string.Equals(tab.Id, ActiveTab.Id, StringComparison.Ordinal);
        state.ClearDefaultItem.IsEnabled = !removalPending && isActiveWorkspace && (tab!.ModelDefault is not null || tab.IsModelDefaultCleared);
        var clearHelp = tab is null
            ? "Workspace is no longer open."
            : !isActiveWorkspace
            ? $"Clear workspace default is available only for the active workspace. {state.Title} is inactive."
            : state.ClearDefaultItem.IsEnabled
            ? $"Clear {state.Title}'s workspace default for future fresh panes and persist the cleared state."
            : $"{state.Title} has no workspace default to clear.";
        AutomationProperties.SetName(state.ClearDefaultItem, $"Clear workspace default for {state.Title}");
        AutomationProperties.SetHelpText(state.ClearDefaultItem, clearHelp);
        ToolTip.SetTip(state.ClearDefaultItem, clearHelp);

        state.RenameItem.IsEnabled = !removalPending;
        state.PathItem.IsEnabled = !removalPending;
    }

    private Button CreateAddWorkspaceButton()
    {
        var button = new Button
        {
            Content = "+",
            MinWidth = WorkspaceChromeIconTarget,
            MinHeight = WorkspaceChromeRowHeight,
            IsEnabled = !HasWorkspaceRemovalPending(),
        };
        button.Classes.Add("zellijChromeButton");
        button.Classes.Add("zellijWorkspaceAdd");
        SetFocusRestoreTarget(button, new FocusRestoreTarget(FocusRestoreTargetKind.AddWorkspace, string.Empty, null));
        button.Click += async (_, _) => await ShowAddWorkspaceAsync().ConfigureAwait(true);
        AutomationProperties.SetName(button, "Add workspace");
        ToolTip.SetTip(button, "Add a sample workspace with an existing local directory.");
        return button;
    }

    private void BuildResolvedNode(ZellijResolvedNode node, Panel parent)
    {
        if (node.Assignment is not null)
        {
            parent.Children.Add(BuildPaneControl(node.Assignment));
            return;
        }

        if (node.Children.Count == 0)
        {
            return;
        }

        if (node.IsStacked)
        {
            BuildStackedResolvedNode(node, parent);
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

    private void BuildStackedResolvedNode(ZellijResolvedNode node, Panel parent)
    {
        var keyedChildren = node.Children
            .Select(child => new { Node = child, Assignment = FindFirstAssignment(child) })
            .Where(child => child.Assignment is not null)
            .ToArray();
        if (keyedChildren.Length == 0)
        {
            return;
        }

        if (keyedChildren.Length == 1)
        {
            BuildResolvedNode(keyedChildren[0].Node, parent);
            return;
        }

        var tab = ActiveTab;
        var stackGroupId = node.StackGroupId!;
        var selectedPaneId = ResolveSelectedStackPaneId(tab, stackGroupId, keyedChildren.Select(child => child.Assignment!).ToArray());
        var selectedChild = keyedChildren.FirstOrDefault(child => string.Equals(child.Assignment!.Pane.Id, selectedPaneId, StringComparison.Ordinal)) ?? keyedChildren[0];

        var tabStrip = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = WorkspaceChromeGap,
            Focusable = false,
            ClipToBounds = true,
        };
        tabStrip.Classes.Add("zellijStackedPaneTabs");
        AutomationProperties.SetName(tabStrip, $"Stacked pane tabs {stackGroupId}");

        foreach (var child in keyedChildren)
        {
            tabStrip.Children.Add(BuildStackedPaneTab(stackGroupId, child.Assignment!, string.Equals(child.Assignment!.Pane.Id, selectedPaneId, StringComparison.Ordinal)));
        }

        var contentHost = CreateChildGrid();
        AutomationProperties.SetName(contentHost, $"Stacked pane content {stackGroupId}");
        BuildResolvedNode(selectedChild.Node, contentHost);

        var hostGrid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*"),
            RowSpacing = ThinPaneGap,
            Focusable = false,
            ClipToBounds = true,
        };
        AutomationProperties.SetName(hostGrid, $"Stacked pane group {stackGroupId}");
        hostGrid.Children.Add(tabStrip);
        Grid.SetRow(contentHost, 1);
        hostGrid.Children.Add(contentHost);
        parent.Children.Add(hostGrid);
    }

    private Control BuildStackedPaneTab(string stackGroupId, ZellijPaneAssignment assignment, bool isSelected)
    {
        var title = assignment.Pane.Title;
        var titleText = new TextBlock
        {
            Text = title,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = StackedPaneTabMaxWidth,
            MaxLines = 1,
        };

        var selectButton = new Button
        {
            Content = titleText,
            FontWeight = isSelected ? FontWeight.SemiBold : FontWeight.Normal,
            MinWidth = 0,
            MinHeight = WorkspaceChromeRowHeight,
            MaxWidth = StackedPaneTabMaxWidth + 24,
        };
        selectButton.Classes.Add("zellijChromeButton");
        selectButton.Classes.Add("zellijWorkspaceSelect");
        selectButton.Classes.Add("zellijStackedPaneSelect");
        SetFocusRestoreTarget(selectButton, new FocusRestoreTarget(FocusRestoreTargetKind.StackedPaneSelect, stackGroupId, assignment.Pane.Id));
        if (isSelected)
        {
            selectButton.Classes.Add("zellijChromeActive");
        }

        selectButton.Click += (_, _) =>
        {
            ActiveTab.SelectedStackedPaneIds[stackGroupId] = assignment.Pane.Id;
            RenderActiveTab();
        };
        AutomationProperties.SetName(selectButton, $"Select stacked pane {title}");
        AutomationProperties.SetHelpText(selectButton, isSelected ? "Current stacked pane" : "Inactive stacked pane");
        ToolTip.SetTip(selectButton, $"Select stacked pane {title}");

        var item = new Border
        {
            MinHeight = WorkspaceChromeRowHeight,
            Focusable = false,
            Child = selectButton,
        };
        item.Classes.Add("zellijWorkspaceTabBubble");
        item.Classes.Add("zellijStackedPaneTabBubble");
        if (isSelected)
        {
            item.Classes.Add("zellijChromeActive");
        }

        AutomationProperties.SetName(item, $"Stacked pane tab {title}");
        ToolTip.SetTip(item, title);
        return item;
    }

    private static ZellijPaneAssignment? FindFirstAssignment(ZellijResolvedNode node)
    {
        if (node.Assignment is not null)
        {
            return node.Assignment;
        }

        foreach (var child in node.Children)
        {
            var assignment = FindFirstAssignment(child);
            if (assignment is not null)
            {
                return assignment;
            }
        }

        return null;
    }

    private static string ResolveSelectedStackPaneId(ZellijSampleTab tab, string stackGroupId, IReadOnlyList<ZellijPaneAssignment> assignments)
    {
        if (assignments.Count == 0)
        {
            return string.Empty;
        }

        if (tab.SelectedStackedPaneIds.TryGetValue(stackGroupId, out var selectedPaneId)
            && assignments.Any(assignment => string.Equals(assignment.Pane.Id, selectedPaneId, StringComparison.Ordinal)))
        {
            return selectedPaneId;
        }

        var fallbackPaneId = assignments[0].Pane.Id;
        tab.SelectedStackedPaneIds[stackGroupId] = fallbackPaneId;
        return fallbackPaneId;
    }

    private static void PruneStackSelections(ZellijSampleTab tab, ZellijResolvedNode root)
    {
        var validSelections = new HashSet<string>(StringComparer.Ordinal);
        PruneStackSelections(tab, root, validSelections);

        foreach (var staleKey in tab.SelectedStackedPaneIds.Keys.Where(key => !validSelections.Contains(key)).ToArray())
        {
            tab.SelectedStackedPaneIds.Remove(staleKey);
        }
    }

    private static void PruneStackSelections(ZellijSampleTab tab, ZellijResolvedNode node, HashSet<string> validSelections)
    {
        if (node.IsStacked)
        {
            var assignments = node.Children
                .Select(FindFirstAssignment)
                .Where(assignment => assignment is not null)
                .Select(assignment => assignment!)
                .ToArray();
            if (assignments.Length > 1)
            {
                var stackGroupId = node.StackGroupId!;
                validSelections.Add(stackGroupId);
                _ = ResolveSelectedStackPaneId(tab, stackGroupId, assignments);
            }
        }

        foreach (var child in node.Children)
        {
            PruneStackSelections(tab, child, validSelections);
        }
    }

    private static bool TrySelectPaneInAnyStack(ZellijSampleTab tab, string paneId, ZellijResolvedNode root)
    {
        if (!TryFindStackContainingPane(root, paneId, out var stackGroupId))
        {
            return false;
        }

        tab.SelectedStackedPaneIds[stackGroupId] = paneId;
        return true;
    }

    private static bool TryFindStackContainingPane(ZellijResolvedNode node, string paneId, out string stackGroupId)
    {
        if (node.IsStacked && node.Children.Count > 1)
        {
            foreach (var child in node.Children)
            {
                if (string.Equals(FindFirstAssignment(child)?.Pane.Id, paneId, StringComparison.Ordinal))
                {
                    stackGroupId = node.StackGroupId!;
                    return true;
                }
            }
        }

        foreach (var child in node.Children)
        {
            if (TryFindStackContainingPane(child, paneId, out stackGroupId))
            {
                return true;
            }
        }

        stackGroupId = string.Empty;
        return false;
    }

    private (string StackGroupId, string PaneId)? FindStackSelectionAfterRemoval(ZellijSampleTab tab, string paneId)
    {
        return CurrentArrangement is null ? null : FindStackSelectionAfterRemoval(tab, CurrentArrangement.Root, paneId);
    }

    private static (string StackGroupId, string PaneId)? FindStackSelectionAfterRemoval(ZellijSampleTab tab, ZellijResolvedNode node, string paneId)
    {
        if (node.IsStacked && node.Children.Count > 1)
        {
            var assignments = node.Children
                .Select(FindFirstAssignment)
                .Where(assignment => assignment is not null)
                .Select(assignment => assignment!)
                .ToArray();
            var removedIndex = Array.FindIndex(assignments, assignment => string.Equals(assignment.Pane.Id, paneId, StringComparison.Ordinal));
            if (removedIndex >= 0)
            {
                var stackGroupId = node.StackGroupId!;
                if (tab.SelectedStackedPaneIds.TryGetValue(stackGroupId, out var selectedPaneId)
                    && string.Equals(selectedPaneId, paneId, StringComparison.Ordinal))
                {
                    var fallbackIndex = removedIndex + 1 < assignments.Length ? removedIndex + 1 : removedIndex - 1;
                    if (fallbackIndex >= 0)
                    {
                        return (stackGroupId, assignments[fallbackIndex].Pane.Id);
                    }
                }

                return null;
            }
        }

        foreach (var child in node.Children)
        {
            var selection = FindStackSelectionAfterRemoval(tab, child, paneId);
            if (selection is not null)
            {
                return selection;
            }
        }

        return null;
    }

    private static void ApplyStackSelection(ZellijSampleTab tab, (string StackGroupId, string PaneId)? selection)
    {
        if (selection is not null)
        {
            tab.SelectedStackedPaneIds[selection.Value.StackGroupId] = selection.Value.PaneId;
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

    private OpenCodeControl BuildPaneControl(ZellijPaneAssignment assignment)
    {
        var pane = FindPane(assignment.Pane.Id);
        ConfigurePaneForDisplay(pane, assignment);
        var ownerTab = FindPaneOwner(pane);

        var closeButton = new HoldToCloseButton { IsEnabled = !pane.IsOperationInProgress && !IsWorkspaceRemovalPending(ownerTab) };
        closeButton.Classes.Add("ghost");
        closeButton.Classes.Add("headerAction");
        AutomationProperties.SetName(closeButton, $"Hold to close sample pane {pane.Title}");
        pane.CurrentCloseButton = closeButton;
        closeButton.HoldCompleted += async (_, _) => await ClosePaneAsync(pane).ConfigureAwait(true);
        pane.Control.ToolbarContent = closeButton;
        UpdatePaneToolbarDetail(ownerTab, pane);

        AutomationProperties.SetName(pane.Control, $"Sample pane {pane.Title}");
        return pane.Control;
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
        FreezePaneModelDefaultForStart(ownerTab, pane);
        pane.Control.RuntimeConfiguration = CreateRuntimeConfiguration(ownerTab, pane, workspacePath);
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

        FreezePaneModelDefaultForStart(ownerTab, pane);
        pane.Control.RuntimeConfiguration = CreateRuntimeConfiguration(ownerTab, pane, normalizedWorkspacePath);
        pane.AppliedWorkspacePath = normalizedWorkspacePath;
        pane.Control.HeaderTitle = ResolvePaneHeaderTitle(pane);
        pane.Control.PlaceholderText = $"Prompt {pane.Control.HeaderTitle}";
        errorMessage = null;
        return true;
    }

    private void ApplyPaneRuntimeConfiguration(ZellijSamplePane pane, string normalizedWorkspacePath)
    {
        var ownerTab = FindPaneOwner(pane);
        FreezePaneModelDefaultForStart(ownerTab, pane);
        pane.Control.RuntimeConfiguration = CreateRuntimeConfiguration(ownerTab, pane, normalizedWorkspacePath);
        pane.AppliedWorkspacePath = normalizedWorkspacePath;
        pane.Control.HeaderTitle = ResolvePaneHeaderTitle(pane);
        pane.Control.PlaceholderText = $"Prompt {pane.Control.HeaderTitle}";
    }

    private OpenCodeRuntimeConfiguration CreateRuntimeConfiguration(ZellijSampleTab ownerTab, ZellijSamplePane pane, string normalizedWorkspacePath)
    {
        var modelDefault = string.IsNullOrWhiteSpace(pane.RestoredSessionId)
            ? pane.ModelDefault ?? (pane.IsModelDefaultCleared ? null : ownerTab.ModelDefault)
            : null;
        var sessionRunTarget = string.IsNullOrWhiteSpace(pane.RestoredSessionId)
            ? null
            : pane.SessionRunTarget;
        return new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = normalizedWorkspacePath,
            ServerEndpoint = null,
            ExistingSessionId = pane.RestoredSessionId,
            RestoreLatestAutosaveOnStart = false,
            PreferredModel = ToModelSelection(sessionRunTarget) ?? ToModelSelection(modelDefault),
            PreferredAgent = sessionRunTarget?.Agent ?? modelDefault?.PreferredAgent,
        };
    }

    private bool SetWorkspaceDefaultFromCurrentPane(string workspaceId)
    {
        var state = EvaluateSetWorkspaceDefaultState(workspaceId);
        if (state.Target is null)
        {
            _statusText = state.DisabledReason;
            RefreshWorkspaceContextMenus();
            return false;
        }

        var tab = FindTabByIdOrDefault(workspaceId)!;
        FreezePaneModelDefaultsForWorkspace(tab);
        tab.ModelDefault = state.Target;
        tab.IsModelDefaultCleared = false;
        RenderActiveTab();
        _statusText = $"Workspace default for {tab.Title} set to {FormatModelDefault(state.Target)}. Existing panes were not retargeted.";
        return true;
    }

    private bool ClearWorkspaceDefault(string workspaceId)
    {
        var tab = FindTabByIdOrDefault(workspaceId);
        if (tab is null)
        {
            _statusText = "Clear workspace default blocked because the workspace is no longer open.";
            RefreshWorkspaceContextMenus();
            return false;
        }

        if (!string.Equals(tab.Id, ActiveTab.Id, StringComparison.Ordinal))
        {
            _statusText = $"Clear workspace default blocked because {tab.Title} is not the active workspace.";
            RefreshWorkspaceContextMenus();
            return false;
        }

        if (TryBlockWorkspaceRemovalPending(tab, "Clear workspace default"))
        {
            RefreshWorkspaceContextMenus();
            return false;
        }

        FreezePaneModelDefaultsForWorkspace(tab);
        tab.ModelDefault = null;
        tab.IsModelDefaultCleared = true;
        RenderActiveTab();
        _statusText = $"Workspace default for {tab.Title} cleared. Future fresh panes will use runtime startup defaults; existing panes were not retargeted.";
        return true;
    }

    private SetWorkspaceDefaultState EvaluateSetWorkspaceDefaultState(string workspaceId)
    {
        var tab = FindTabByIdOrDefault(workspaceId);
        if (tab is null)
        {
            return new SetWorkspaceDefaultState(null, "Set workspace default blocked because the workspace is no longer open.");
        }

        if (!string.Equals(tab.Id, ActiveTab.Id, StringComparison.Ordinal))
        {
            return new SetWorkspaceDefaultState(null, $"Set workspace default is available only for the active workspace. {tab.Title} is inactive.");
        }

        if (IsWorkspaceRemovalPending(tab))
        {
            return new SetWorkspaceDefaultState(null, $"Set workspace default blocked because workspace removal is pending for {tab.Title}.");
        }

        if (string.IsNullOrWhiteSpace(_lastInteractedPaneId))
        {
            return new SetWorkspaceDefaultState(null, "No current source pane is known. Interact with a visible pane first.");
        }

        var sourcePane = tab.Panes.FirstOrDefault(pane => string.Equals(pane.Id, _lastInteractedPaneId, StringComparison.Ordinal));
        if (sourcePane is null || !IsPaneVisibleInActiveArrangement(sourcePane))
        {
            return new SetWorkspaceDefaultState(null, "The last-interacted pane is not visible in the active workspace.");
        }

        var target = ToModelDefault(sourcePane.Control.CurrentRunTarget);
        return target is null
            ? new SetWorkspaceDefaultState(null, $"{sourcePane.Title} has no observable current run target yet.")
            : new SetWorkspaceDefaultState(target, string.Empty);
    }

    private bool IsPaneVisibleInActiveArrangement(ZellijSamplePane pane)
    {
        return CurrentArrangement.VisiblePanes.Any(assignment => string.Equals(assignment.Pane.Id, pane.Id, StringComparison.Ordinal));
    }

    private void MarkPaneAsSourceCandidate(ZellijSamplePane pane)
    {
        if (TryFindPaneOwner(pane, out var ownerTab)
            && string.Equals(ownerTab.Id, ActiveTab.Id, StringComparison.Ordinal)
            && IsPaneVisibleInActiveArrangement(pane))
        {
            _lastInteractedPaneId = pane.Id;
            RefreshWorkspaceContextMenus();
        }
    }

    private static void ApplyWorkspaceDefaultToNewPane(ZellijSampleTab tab, ZellijSamplePane pane)
    {
        pane.ModelDefault = tab.ModelDefault;
        pane.IsModelDefaultCleared = tab.ModelDefault is null && tab.IsModelDefaultCleared;
    }

    private static void FreezePaneModelDefaultForStart(ZellijSampleTab ownerTab, ZellijSamplePane pane)
    {
        if (!string.IsNullOrWhiteSpace(pane.RestoredSessionId)
            || pane.ModelDefault is not null
            || pane.IsModelDefaultCleared)
        {
            return;
        }

        if (ownerTab.ModelDefault is not null)
        {
            pane.ModelDefault = ownerTab.ModelDefault;
        }
        else if (ownerTab.IsModelDefaultCleared)
        {
            pane.IsModelDefaultCleared = true;
        }
    }

    private void FreezePaneModelDefaultsForWorkspace(ZellijSampleTab tab)
    {
        foreach (var pane in tab.Panes)
        {
            if (!string.IsNullOrWhiteSpace(pane.RestoredSessionId)
                || pane.ModelDefault is not null
                || pane.IsModelDefaultCleared)
            {
                continue;
            }

            var currentTarget = ToModelDefault(pane.Control.CurrentRunTarget);
            if (currentTarget is not null)
            {
                pane.ModelDefault = currentTarget;
            }
            else if (tab.ModelDefault is not null)
            {
                pane.ModelDefault = tab.ModelDefault;
            }
            else
            {
                pane.IsModelDefaultCleared = true;
            }
        }
    }

    private static ZellijSampleModelDefaultState? ToModelDefault(OpenCodeRunTarget? target)
    {
        if (target?.Model is not { } model
            || string.IsNullOrWhiteSpace(model.ProviderId)
            || string.IsNullOrWhiteSpace(model.ModelId))
        {
            return null;
        }

        return new ZellijSampleModelDefaultState(
            model.ProviderId,
            model.ModelId,
            string.IsNullOrWhiteSpace(model.Variant) ? null : model.Variant,
            string.IsNullOrWhiteSpace(target.Agent) ? null : target.Agent);
    }

    private static ZellijSampleRunTargetState? ToRunTargetState(OpenCodeRunTarget? target)
    {
        if (target?.Model is not { } model
            || string.IsNullOrWhiteSpace(model.ProviderId)
            || string.IsNullOrWhiteSpace(model.ModelId))
        {
            return null;
        }

        return new ZellijSampleRunTargetState(
            model.ProviderId,
            model.ModelId,
            string.IsNullOrWhiteSpace(model.Variant) ? null : model.Variant,
            string.IsNullOrWhiteSpace(target.Agent) ? null : target.Agent);
    }

    private static string DescribeWorkspaceModelDefault(ZellijSampleTab tab)
    {
        if (tab.ModelDefault is not null)
        {
            return FormatModelDefault(tab.ModelDefault);
        }

        return tab.IsModelDefaultCleared
            ? "cleared; future panes use runtime startup defaults"
            : "not seeded yet; future panes use runtime startup defaults until a default is available";
    }

    private static string FormatModelDefault(ZellijSampleModelDefaultState modelDefault)
    {
        var model = string.IsNullOrWhiteSpace(modelDefault.Variant)
            ? $"{modelDefault.ProviderId}/{modelDefault.ModelId}"
            : $"{modelDefault.ProviderId}/{modelDefault.ModelId} ({modelDefault.Variant})";
        return string.IsNullOrWhiteSpace(modelDefault.PreferredAgent)
            ? model
            : $"{model} with agent {modelDefault.PreferredAgent}";
    }

    private async Task SeedMissingWorkspaceModelDefaultsAsync(CancellationToken cancellationToken)
    {
        if (_suppressShellStateSave
            || _settings.ResetShellState
            || !_settings.ShellStateEnabled
            || !_settings.IsDefaultShellStatePath
            || _tabs.All(tab => tab.ModelDefault is not null || tab.IsModelDefaultCleared))
        {
            return;
        }

        var seedWorkspacePath = ActiveTab.WorkspacePath;
        if (!TryNormalizeExistingWorkspacePath(seedWorkspacePath, out var normalizedWorkspacePath, out _))
        {
            return;
        }

        var bootstrap = ModelDefaultBootstrapForTesting ?? BootstrapModelDefaultAsync;
        var modelDefault = await bootstrap(normalizedWorkspacePath, cancellationToken).ConfigureAwait(true);
        if (modelDefault is null)
        {
            return;
        }

        foreach (var tab in _tabs.Where(tab => tab.ModelDefault is null && !tab.IsModelDefaultCleared))
        {
            tab.ModelDefault = modelDefault;
        }
    }

    private static async Task<ZellijSampleModelDefaultState?> BootstrapModelDefaultAsync(string workspacePath, CancellationToken cancellationToken)
    {
        try
        {
            await using var session = await OpenCodeRuntime.StartSessionAsync(
                new OpenCodeRuntimeConfiguration
                {
                    WorkspacePath = workspacePath,
                    CreateSessionOnStart = false,
                    RestoreLatestAutosaveOnStart = false,
                },
                cancellationToken: cancellationToken).ConfigureAwait(false);
            var capabilities = session.Capabilities;
            var model = capabilities.CurrentModel
                ?? capabilities.AvailableModels.Select(static option => new OpenCodeModelSelection(
                    option.ProviderId,
                    option.ModelId,
                    option.Variants.FirstOrDefault())).FirstOrDefault();
            if (model is null)
            {
                return null;
            }

            var preferredAgent = string.IsNullOrWhiteSpace(capabilities.CurrentAgent) ? null : capabilities.CurrentAgent;
            return new ZellijSampleModelDefaultState(model.ProviderId, model.ModelId, model.Variant, preferredAgent);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or HttpRequestException or TaskCanceledException)
        {
            return null;
        }
    }

    private static OpenCodeModelSelection? ToModelSelection(ZellijSampleModelDefaultState? modelDefault)
    {
        return modelDefault is null
            ? null
            : new OpenCodeModelSelection(modelDefault.ProviderId, modelDefault.ModelId, modelDefault.Variant);
    }

    private static OpenCodeModelSelection? ToModelSelection(ZellijSampleRunTargetState? runTarget)
    {
        return runTarget is null
            ? null
            : new OpenCodeModelSelection(runTarget.ProviderId, runTarget.ModelId, runTarget.Variant);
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

        var candidates = new List<ZellijSamplePane>();
        var skipped = 0;
        foreach (var pane in orderedSeededPanes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_shutdownStarted)
            {
                _statusText = "Default pane startup stopped because sample host shutdown has started.";
                return;
            }

            if (!TryFindPaneOwner(pane, out var ownerTab))
            {
                skipped++;
                _statusText = $"Skipped startup for removed sample pane {pane.Title}.";
                continue;
            }

            if (IsWorkspaceRemovalPending(ownerTab))
            {
                skipped++;
                _statusText = $"Skipped startup for {pane.Title} because workspace removal is pending for {ownerTab.Title}.";
                continue;
            }

            if (pane.IsStarted || pane.IsOperationInProgress)
            {
                skipped++;
                continue;
            }

            candidates.Add(pane);
        }

        var results = await Task.WhenAll(candidates.Select(StartSeededPaneAsync)).ConfigureAwait(true);
        var started = results.Count(static result => result.Started);
        skipped += results.Count(static result => !result.Started && !result.Pane.StartupFailed);
        var failedPanes = results
            .Where(static result => !result.Started && result.Pane.StartupFailed)
            .Select(static result => result.Pane.Title)
            .ToArray();

        if (failedPanes.Length > 0)
        {
            _statusText = $"Default pane startup finished with {started} started, {failedPanes.Length} failed ({string.Join(", ", failedPanes)}), and {skipped} skipped.";
            return;
        }

        _statusText = $"Default pane startup finished with {started} started and {skipped} skipped.";

        async Task<(ZellijSamplePane Pane, bool Started)> StartSeededPaneAsync(ZellijSamplePane pane)
        {
            var paneStarted = await StartPaneAsync(pane, cancellationToken).ConfigureAwait(true);
            return (pane, paneStarted);
        }
    }

    private async Task<bool> StartPaneAsync(ZellijSamplePane pane, CancellationToken cancellationToken = default)
    {
        if (TryBlockPaneWorkspaceRemovalPending(pane, "Start"))
        {
            return false;
        }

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
        if (TryBlockPaneWorkspaceRemovalPending(pane, "Reset"))
        {
            return;
        }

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
            pane.RestoredSessionId = null;
            pane.SessionRunTarget = null;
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
        if (TryBlockPaneWorkspaceRemovalPending(pane, "Close"))
        {
            UpdatePaneButtons(pane);
            return;
        }

        if (pane.IsOperationInProgress)
        {
            _statusText = $"Close blocked for {pane.Title}; a pane operation is in progress.";
            UpdatePaneButtons(pane);
            return;
        }

        var tab = FindPaneOwner(pane);
        var fallbackStackSelection = FindStackSelectionAfterRemoval(tab, pane.Id);
        if (!pane.IsStarted)
        {
            tab.Panes.Remove(pane);
            ApplyStackSelection(tab, fallbackStackSelection);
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
            ApplyStackSelection(tab, fallbackStackSelection);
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

    private void UpdatePaneButtons(ZellijSamplePane pane)
    {
        var closeButton = pane.CurrentCloseButton;
        var workspaceButton = pane.CurrentWorkspaceButton;
        var removalPending = TryFindPaneOwner(pane, out var ownerTab) && IsWorkspaceRemovalPending(ownerTab);

        if (closeButton is not null)
        {
            closeButton.IsEnabled = !removalPending && !pane.IsOperationInProgress;
        }

        if (workspaceButton is not null)
        {
            workspaceButton.IsEnabled = !removalPending && !pane.IsOperationInProgress && IsWorkspaceSwitchAvailable(pane);
            workspaceButton.IsVisible = IsWorkspaceSwitchAvailable(pane);
        }
    }

    private void UpdatePaneToolbarDetail(ZellijSamplePane pane)
    {
        UpdatePaneToolbarDetail(FindPaneOwner(pane), pane);
    }

    private void UpdatePaneToolbarDetail(ZellijSampleTab tab, ZellijSamplePane pane)
    {
        var removalPending = IsWorkspaceRemovalPending(tab);
        var pathText = new TextBlock
        {
            Text = GetPaneWorkspaceStatusText(tab, pane),
            Foreground = Brush.Parse("#B8C2D0"),
            FontSize = 12,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(pathText, $"Workspace path for {pane.Title}");
        ToolTip.SetTip(pathText, pathText.Text);
        AutomationProperties.SetHelpText(pathText, pathText.Text);

        var workspaceButton = new Button
        {
            Content = "Change workspace...",
            IsVisible = IsWorkspaceSwitchAvailable(pane),
            IsEnabled = !removalPending && !pane.IsOperationInProgress && IsWorkspaceSwitchAvailable(pane),
        };
        workspaceButton.Classes.Add("ghost");
        workspaceButton.Classes.Add("headerAction");
        AutomationProperties.SetName(workspaceButton, $"Change workspace for {pane.Title}");
        workspaceButton.Click += async (_, _) =>
        {
            DismissPaneSessionMenu(pane);
            await ShowWorkspaceDialogAndApplyAsync(pane).ConfigureAwait(true);
        };
        pane.CurrentWorkspaceButton = workspaceButton;

        var toolbarDetail = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 4,
            ClipToBounds = true,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Children =
            {
                pathText,
                workspaceButton,
            },
        };
        Grid.SetColumn(workspaceButton, 1);
        AutomationProperties.SetName(toolbarDetail, $"Pane toolbar detail for {pane.Title}");
        pane.Control.ToolbarDetailContent = toolbarDetail;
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
        var dialog = CreatePaneWorkspaceDialog(pane);
        if (PaneWorkspaceDialogOpenedForTesting is { } dialogOpened)
        {
            dialog.Opened += async (_, _) => await dialogOpened(dialog, pane).ConfigureAwait(true);
        }

        return await dialog.ShowDialog<string?>(this).ConfigureAwait(true);
    }

    private static void DismissPaneSessionMenu(ZellijSamplePane pane)
    {
        var sessionMenuButton = pane.Control.FindControl<Button>("SessionMenuButton");
        if (sessionMenuButton is not null)
        {
            FlyoutBase.GetAttachedFlyout(sessionMenuButton)?.Hide();
        }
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
            CanResize = true,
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

        dialog.Content = CreateDialogContentShell(
            new StackPanel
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
            padding: new Thickness(16));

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

        if (TryBlockWorkspaceRemovalPending(ownerTab, $"Workspace change for {pane.Title}"))
        {
            UpdatePaneToolbarDetail(ownerTab, pane);
            return false;
        }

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
            pane.RestoredSessionId = null;
            pane.SessionRunTarget = null;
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
        _workspaceHeaderContent.RowDefinitions.Clear();
        _workspaceHeaderContent.ColumnDefinitions.Clear();
        _tabButtons.Orientation = _workspaceHeadersOnLeft ? Orientation.Vertical : Orientation.Horizontal;
        if (_workspaceHeadersOnLeft)
        {
            _workspaceHeaderContent.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            _workspaceHeaderContent.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            _workspaceHeaderContent.RowDefinitions.Add(new RowDefinition(GridLength.Star));
            _workspaceHeaderContent.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            Grid.SetRow(_workspaceHeaderContent.Children[0], 0);
            Grid.SetColumn(_workspaceHeaderContent.Children[0], 0);
            Grid.SetRow(_workspaceControlsSeparator, 1);
            Grid.SetColumn(_workspaceControlsSeparator, 0);
            Grid.SetRow(_workspaceHeaderScroller, 2);
            Grid.SetColumn(_workspaceHeaderScroller, 0);
            _workspaceHeaderScroller.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            _workspaceHeaderScroller.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _workspaceControlsSeparator.IsVisible = false;
            _workspaceControlsSeparator.Width = 0;
            _workspaceControlsSeparator.Height = 0;
            _workspaceControlsSeparator.Margin = new Thickness(0);
            _workspaceHeaderCard.Width = WorkspaceLeftRailWidth;
            _addPaneButton.Width = WorkspaceAddPaneLeftWidth;
            _addPaneButton.MinWidth = WorkspaceAddPaneLeftWidth;
            _addPaneButton.MaxWidth = WorkspaceAddPaneLeftWidth;
            _layoutSelector.Width = WorkspaceLayoutSelectorLeftWidth;
            _layoutSelector.MinWidth = WorkspaceLayoutSelectorLeftWidth;
            _layoutSelector.MaxWidth = WorkspaceLayoutSelectorLeftWidth;
            Grid.SetRow(_workspaceHeaderCard, 0);
            Grid.SetRowSpan(_workspaceHeaderCard, 2);
            Grid.SetColumn(_workspaceHeaderCard, 0);
            Grid.SetColumnSpan(_workspaceHeaderCard, 1);

            Grid.SetRow(_paneGrid, 0);
            Grid.SetRowSpan(_paneGrid, 2);
            Grid.SetColumn(_paneGrid, 1);
            Grid.SetColumnSpan(_paneGrid, 1);
        }
        else
        {
            _workspaceHeaderContent.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            _workspaceHeaderContent.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            _workspaceHeaderContent.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            _workspaceHeaderContent.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            Grid.SetRow(_workspaceHeaderContent.Children[0], 0);
            Grid.SetColumn(_workspaceHeaderContent.Children[0], 0);
            Grid.SetRow(_workspaceControlsSeparator, 0);
            Grid.SetColumn(_workspaceControlsSeparator, 1);
            Grid.SetRow(_workspaceHeaderScroller, 0);
            Grid.SetColumn(_workspaceHeaderScroller, 2);
            _workspaceHeaderScroller.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            _workspaceHeaderScroller.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
            _workspaceControlsSeparator.IsVisible = true;
            _workspaceControlsSeparator.Width = 1;
            _workspaceControlsSeparator.Height = WorkspaceChromeRowHeight;
            _workspaceControlsSeparator.Margin = new Thickness(4, 0);
            _workspaceHeaderCard.Width = double.NaN;
            _addPaneButton.Width = double.NaN;
            _addPaneButton.MinWidth = 0;
            _addPaneButton.MaxWidth = double.PositiveInfinity;
            _layoutSelector.Width = double.NaN;
            _layoutSelector.MinWidth = WorkspaceLayoutSelectorTopMinWidth;
            _layoutSelector.MaxWidth = WorkspaceLayoutSelectorTopMaxWidth;
            Grid.SetRow(_workspaceHeaderCard, 0);
            Grid.SetRowSpan(_workspaceHeaderCard, 1);
            Grid.SetColumn(_workspaceHeaderCard, 0);
            Grid.SetColumnSpan(_workspaceHeaderCard, 2);

            Grid.SetRow(_paneGrid, 1);
            Grid.SetRowSpan(_paneGrid, 1);
            Grid.SetColumn(_paneGrid, 0);
            Grid.SetColumnSpan(_paneGrid, 2);
        }
    }

    private FocusRestoreTarget? CaptureFocusedRestoreTarget()
    {
        return EnumerateSampleFocusRestoreControls()
            .FirstOrDefault(control => control.IsFocused) is { } focused
            ? GetFocusRestoreTarget(focused)
            : null;
    }

    private void RestoreFocus(FocusRestoreTarget? target)
    {
        if (target is null)
        {
            return;
        }

        var control = EnumerateSampleFocusRestoreControls()
            .FirstOrDefault(control => control.Focusable
                && control.IsEnabled
                && target.Equals(GetFocusRestoreTarget(control)));
        control?.Focus();
    }

    private IEnumerable<Control> EnumerateSampleFocusRestoreControls()
    {
        foreach (var control in EnumerateSampleFocusRestoreControls(_tabButtons))
        {
            yield return control;
        }

        foreach (var control in EnumerateSampleFocusRestoreControls(_paneGrid))
        {
            yield return control;
        }
    }

    private static IEnumerable<Control> EnumerateSampleFocusRestoreControls(Visual root)
    {
        foreach (var child in root.GetVisualChildren())
        {
            if (child is OpenCodeControl)
            {
                continue;
            }

            if (child is Control control && GetFocusRestoreTarget(control) is not null)
            {
                yield return control;
            }

            foreach (var descendant in EnumerateSampleFocusRestoreControls(child))
            {
                yield return descendant;
            }
        }
    }

    private static FocusRestoreTarget? GetFocusRestoreTarget(Control control)
    {
        return control.GetValue(FocusRestoreTargetProperty);
    }

    private static void SetFocusRestoreTarget(Control control, FocusRestoreTarget target)
    {
        control.SetValue(FocusRestoreTargetProperty, target);
    }

    private enum FocusRestoreTargetKind
    {
        WorkspaceSelect,
        WorkspaceRemove,
        AddWorkspace,
        StackedPaneSelect,
    }

    private sealed record FocusRestoreTarget(FocusRestoreTargetKind Kind, string ScopeId, string? ItemId);

    private sealed record SetWorkspaceDefaultState(ZellijSampleModelDefaultState? Target, string DisabledReason);

    private sealed record WorkspaceContextMenuState(
        string WorkspaceId,
        string Title,
        MenuItem StatusItem,
        MenuItem SetDefaultItem,
        MenuItem ClearDefaultItem,
        MenuItem RenameItem,
        MenuItem PathItem);

    private async Task ShowAddWorkspaceAsync()
    {
        if (TryBlockAnyWorkspaceRemovalPending("Add workspace"))
        {
            return;
        }

        var defaultTitle = CreateDefaultWorkspaceTitle(_nextWorkspaceOrdinal);
        var dialog = CreateAddWorkspaceDialog(defaultTitle, ActiveTab.WorkspacePath);
        if (WorkspaceAddOpenedForTesting is { } addOpened)
        {
            dialog.Opened += async (_, _) => await addOpened(dialog).ConfigureAwait(true);
        }

        var draft = await dialog.ShowDialog<WorkspaceDraft?>(this).ConfigureAwait(true);
        if (draft is null)
        {
            return;
        }

        AddWorkspace(draft.Title, draft.WorkspacePath);
    }

    private async Task ShowWorkspaceRenameAsync(string workspaceId)
    {
        var tab = FindTabByIdOrDefault(workspaceId);
        if (tab is null)
        {
            _statusText = "Rename blocked because the workspace is no longer open.";
            return;
        }

        if (TryBlockWorkspaceRemovalPending(tab, "Rename"))
        {
            return;
        }

        var dialog = CreateWorkspaceRenameDialog(tab);
        if (WorkspaceRenameOpenedForTesting is { } renameOpened)
        {
            dialog.Opened += async (_, _) => await renameOpened(dialog).ConfigureAwait(true);
        }

        var title = await dialog.ShowDialog<string?>(this).ConfigureAwait(true);
        if (title is null)
        {
            return;
        }

        RenameWorkspace(workspaceId, title);
    }

    private async Task ShowWorkspaceEditorAsync(string workspaceId)
    {
        var tab = FindTabByIdOrDefault(workspaceId);
        if (tab is null)
        {
            _statusText = "Workspace path change blocked because the workspace is no longer open.";
            return;
        }

        if (TryBlockWorkspaceRemovalPending(tab, "Workspace path change"))
        {
            return;
        }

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

        ChangeWorkspacePath(workspaceId, selectedWorkspace);
    }

    internal Window CreateAddWorkspaceDialogForTesting()
    {
        return CreateAddWorkspaceDialog(CreateDefaultWorkspaceTitle(_nextWorkspaceOrdinal), ActiveTab.WorkspacePath);
    }

    private Window CreateAddWorkspaceDialog(string defaultTitle, string defaultWorkspacePath)
    {
        var titleBox = new TextBox
        {
            Text = defaultTitle,
            MinWidth = 520,
        };
        AutomationProperties.SetName(titleBox, "New workspace title editor");

        var pathBox = new TextBox
        {
            Text = defaultWorkspacePath,
            MinWidth = 520,
        };
        AutomationProperties.SetName(pathBox, "New workspace path editor");

        var statusText = new TextBlock
        {
            Foreground = Brush.Parse("#FCA5A5"),
            TextWrapping = TextWrapping.Wrap,
        };
        AutomationProperties.SetName(statusText, "New workspace validation status");

        var dialog = CreateWorkspaceDialogShell("Add workspace");
        var browseButton = new Button { Content = "Browse" };
        browseButton.Click += async (_, _) =>
        {
            statusText.Text = string.Empty;
            var selectedPath = await PickWorkspaceFolderPathAsync(dialog, ActiveTab, "Choose new workspace path", statusText).ConfigureAwait(true);
            if (!string.IsNullOrWhiteSpace(selectedPath))
            {
                pathBox.Text = selectedPath;
            }
        };
        AutomationProperties.SetName(browseButton, "Browse new workspace folder");

        var applyButton = new Button { Content = "Add" };
        applyButton.Click += (_, _) =>
        {
            if (!TryNormalizeWorkspaceTitle(titleBox.Text, null, out var normalizedTitle, out var titleError))
            {
                statusText.Text = titleError;
                return;
            }

            if (!TryNormalizeExistingWorkspacePath(pathBox.Text, out var normalizedPath, out var pathError))
            {
                statusText.Text = pathError;
                return;
            }

            dialog.Close(new WorkspaceDraft(normalizedTitle, normalizedPath));
        };
        AutomationProperties.SetName(applyButton, "Add workspace from dialog");

        var cancelButton = new Button { Content = "Cancel" };
        cancelButton.Click += (_, _) => dialog.Close(null);
        AutomationProperties.SetName(cancelButton, "Cancel add workspace");

        dialog.Content = CreateWorkspaceDialogContent(
            new TextBlock { Text = "Add a sample workspace. Existing local directories are required; no folder is created.", Foreground = Brush.Parse("#B8C2D0"), TextWrapping = TextWrapping.Wrap },
            new TextBlock { Text = "Workspace title" },
            titleBox,
            new TextBlock { Text = "Workspace path" },
            CreatePathEditor(pathBox, browseButton),
            statusText,
            CreateDialogButtonRow(cancelButton, applyButton));
        AutomationProperties.SetName(dialog, "Add workspace dialog");
        return dialog;
    }

    internal Window CreateWorkspaceRenameDialogForTesting(int tabIndex)
    {
        return CreateWorkspaceRenameDialog(_tabs[tabIndex]);
    }

    private Window CreateWorkspaceRenameDialog(ZellijSampleTab tab)
    {
        var titleBox = new TextBox
        {
            Text = tab.Title,
            MinWidth = 420,
        };
        AutomationProperties.SetName(titleBox, $"Workspace title editor for {tab.Title}");

        var statusText = new TextBlock
        {
            Foreground = Brush.Parse("#FCA5A5"),
            TextWrapping = TextWrapping.Wrap,
        };
        AutomationProperties.SetName(statusText, $"Workspace title status for {tab.Title}");

        var dialog = CreateWorkspaceDialogShell($"Rename workspace - {tab.Title}");
        var applyButton = new Button { Content = "Rename" };
        applyButton.Click += (_, _) =>
        {
            if (!TryNormalizeWorkspaceTitle(titleBox.Text, tab, out var normalizedTitle, out var errorMessage))
            {
                statusText.Text = errorMessage;
                return;
            }

            dialog.Close(normalizedTitle);
        };
        AutomationProperties.SetName(applyButton, $"Rename workspace {tab.Title}");

        var cancelButton = new Button { Content = "Cancel" };
        cancelButton.Click += (_, _) => dialog.Close(null);
        AutomationProperties.SetName(cancelButton, $"Cancel rename workspace {tab.Title}");

        dialog.Content = CreateWorkspaceDialogContent(
            new TextBlock { Text = "Rename sample-shell workspace chrome only. Pane titles and runtime sessions are not renamed.", Foreground = Brush.Parse("#B8C2D0"), TextWrapping = TextWrapping.Wrap },
            titleBox,
            statusText,
            CreateDialogButtonRow(cancelButton, applyButton));
        AutomationProperties.SetName(dialog, $"Rename workspace dialog for {tab.Title}");
        return dialog;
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
            Height = 320,
            MinWidth = 560,
            MinHeight = 240,
            CanResize = true,
            Background = Brush.Parse("#070A10"),
        };

        var browseButton = new Button { Content = "Browse" };
        browseButton.Click += async (_, _) =>
        {
            browseStatus.Text = string.Empty;
            var selectedPath = await PickWorkspaceFolderPathAsync(dialog, tab, $"Choose workspace for {tab.Title}", browseStatus).ConfigureAwait(true);
            if (!string.IsNullOrWhiteSpace(selectedPath))
            {
                pathBox.Text = selectedPath;
            }
        };
        AutomationProperties.SetName(browseButton, $"Browse workspace folder for {tab.Title}");

        var applyButton = new Button { Content = "Apply" };
        applyButton.Click += (_, _) =>
        {
            if (!TryNormalizeExistingWorkspacePath(pathBox.Text, out var normalizedPath, out var errorMessage))
            {
                browseStatus.Text = errorMessage;
                return;
            }

            dialog.Close(normalizedPath);
        };
        AutomationProperties.SetName(applyButton, $"Apply workspace path for {tab.Title}");

        var cancelButton = new Button { Content = "Cancel" };
        cancelButton.Click += (_, _) => dialog.Close(null);
        AutomationProperties.SetName(cancelButton, $"Cancel workspace path edit for {tab.Title}");

        dialog.Content = CreateDialogContentShell(
            new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = tab.Title, FontWeight = FontWeight.SemiBold },
                    CreatePathEditor(pathBox, browseButton),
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
            });
        AutomationProperties.SetName(dialog, $"Workspace editor for {tab.Title}");
        return dialog;
    }

    private async Task<string?> PickWorkspaceFolderPathAsync(Window owner, ZellijSampleTab workspaceTab, string title, TextBlock statusText)
    {
        try
        {
            if (WorkspaceFolderPickerForTesting is { } picker)
            {
                return await picker(owner, workspaceTab).ConfigureAwait(true);
            }

            var folders = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = title,
                AllowMultiple = false,
            }).ConfigureAwait(true);
            return folders.FirstOrDefault()?.TryGetLocalPath();
        }
        catch (Exception ex)
        {
            statusText.Text = $"Browse failed: {ex.Message}";
            return null;
        }
    }

    private static Window CreateWorkspaceDialogShell(string title)
    {
        return new Window
        {
            Title = title,
            Width = 680,
            Height = 360,
            MinWidth = 560,
            MinHeight = 240,
            CanResize = true,
            Background = Brush.Parse("#070A10"),
        };
    }

    private static Border CreateWorkspaceDialogContent(params Control[] children)
    {
        var panel = new StackPanel { Spacing = 10 };
        panel.Children.AddRange(children);
        return CreateDialogContentShell(panel);
    }

    private static Border CreateDialogContentShell(Control content, Thickness? padding = null)
    {
        return new Border
        {
            Padding = padding ?? new Thickness(14),
            Background = Brush.Parse("#111925"),
            BorderBrush = Brush.Parse("#2B3646"),
            BorderThickness = new Thickness(1),
            Child = new ScrollViewer
            {
                Content = content,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Focusable = false,
            },
        };
    }

    private static DockPanel CreatePathEditor(TextBox pathBox, Button browseButton)
    {
        return new DockPanel
        {
            LastChildFill = true,
            Children =
            {
                browseButton.Also(button => DockPanel.SetDock(button, Dock.Right)),
                pathBox,
            },
        };
    }

    private static StackPanel CreateDialogButtonRow(params Button[] buttons)
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 6,
        };
        panel.Children.AddRange(buttons);
        return panel;
    }

    private static Grid CreateChildGrid()
    {
        return new Grid { RowSpacing = ThinPaneGap, ColumnSpacing = ThinPaneGap };
    }

    private void WirePaneControl(ZellijSamplePane pane)
    {
        pane.Control.AddHandler(InputElement.PointerPressedEvent, (_, _) => MarkPaneAsSourceCandidate(pane), RoutingStrategies.Tunnel, handledEventsToo: true);
        pane.Control.AddHandler(InputElement.KeyDownEvent, (_, _) => MarkPaneAsSourceCandidate(pane), RoutingStrategies.Tunnel, handledEventsToo: true);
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

    private bool TryNormalizeWorkspaceTitle(string? title, ZellijSampleTab? currentTab, out string normalizedTitle, out string? errorMessage)
    {
        normalizedTitle = title?.Trim() ?? string.Empty;
        if (normalizedTitle.Length == 0)
        {
            errorMessage = "Workspace title is required.";
            return false;
        }

        var candidateTitle = normalizedTitle;
        if (_tabs.Any(tab => !ReferenceEquals(tab, currentTab) && string.Equals(tab.Title.Trim(), candidateTitle, StringComparison.OrdinalIgnoreCase)))
        {
            errorMessage = "Workspace title must be unique.";
            return false;
        }

        errorMessage = null;
        return true;
    }

    private static Border CreateWorkspaceHeaderHost(string automationName)
    {
        return new Border
        {
            Background = Brush.Parse("#0D131C"),
            BorderBrush = Brush.Parse("#26303D"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(6, 4),
            ClipToBounds = true,
            Focusable = false,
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

    private List<ZellijSampleTab> CreateTabs(ZellijSampleShellState state, string fallbackWorkspacePath)
    {
        var tabs = new List<ZellijSampleTab>();
        foreach (var tabState in state.Tabs)
        {
            var panes = tabState.Panes.Select(paneState => new ZellijSamplePane(
                paneState.Id,
                paneState.Title,
                string.IsNullOrWhiteSpace(paneState.WorkspaceOverride) ? null : paneState.WorkspaceOverride)
            {
                RestoredSessionId = string.IsNullOrWhiteSpace(paneState.ExistingSessionId) ? null : paneState.ExistingSessionId,
                ModelDefault = paneState.ModelDefault,
                IsModelDefaultCleared = paneState.ModelDefault is null && paneState.ModelDefaultCleared,
                SessionRunTarget = string.IsNullOrWhiteSpace(paneState.ExistingSessionId) ? null : paneState.SessionRunTarget,
            }).ToArray();
            var tab = new ZellijSampleTab(
                tabState.Id,
                tabState.Title,
                string.IsNullOrWhiteSpace(tabState.WorkspacePath) ? fallbackWorkspacePath : tabState.WorkspacePath,
                panes)
            {
                SelectedLayoutName = tabState.SelectedLayoutName,
                ModelDefault = tabState.ModelDefault,
                IsModelDefaultCleared = tabState.ModelDefault is null && tabState.ModelDefaultCleared,
            };
            tab.RestoreNextPaneOrdinal(tabState.NextPaneOrdinal);
            foreach (var selection in tabState.SelectedStackedPaneIds)
            {
                if (!string.IsNullOrWhiteSpace(selection.Key)
                    && panes.Any(pane => string.Equals(pane.Id, selection.Value, StringComparison.Ordinal)))
                {
                    tab.SelectedStackedPaneIds[selection.Key] = selection.Value;
                }
            }

            tabs.Add(tab);
        }

        return tabs.Count == 0 ? CreateTabs(fallbackWorkspacePath) : tabs;
    }

    private ZellijSampleShellState ExportShellState()
    {
        return new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            ActiveTab.Id,
            _workspaceHeadersOnLeft,
            _nextWorkspaceOrdinal,
            _tabs.Select(tab => new ZellijSampleShellTabState(
                tab.Id,
                tab.Title,
                tab.WorkspacePath,
                tab.SelectedLayoutName,
                tab.NextPaneOrdinal,
                new Dictionary<string, string>(tab.SelectedStackedPaneIds, StringComparer.Ordinal),
                tab.Panes.Select(pane =>
                {
                    var existingSessionId = pane.Control.ActiveSessionId ?? pane.RestoredSessionId;
                    var sessionRunTarget = ResolveExportedSessionRunTarget(pane, existingSessionId);
                    return new ZellijSampleShellPaneState(
                        pane.Id,
                        pane.Title,
                        pane.WorkspaceOverride,
                        existingSessionId,
                        pane.ModelDefault,
                        pane.ModelDefault is null && pane.IsModelDefaultCleared,
                        sessionRunTarget);
                }).ToArray(),
                tab.ModelDefault,
                tab.ModelDefault is null && tab.IsModelDefaultCleared)).ToArray());
    }

    private static ZellijSampleRunTargetState? ResolveExportedSessionRunTarget(ZellijSamplePane pane, string? existingSessionId)
    {
        if (string.IsNullOrWhiteSpace(existingSessionId))
        {
            return null;
        }

        var currentTarget = ToRunTargetState(pane.Control.CurrentRunTarget);
        if (currentTarget is not null)
        {
            return currentTarget;
        }

        return string.Equals(existingSessionId, pane.RestoredSessionId, StringComparison.Ordinal)
            ? pane.SessionRunTarget
            : null;
    }

    private async Task<bool> TrySaveConfiguredShellStateAsync()
    {
        if (!_settings.ShellStateEnabled || string.IsNullOrWhiteSpace(_settings.ShellStatePath))
        {
            return true;
        }

        try
        {
            SaveShellState(_settings.ShellStatePath);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            await ShowModalMessageAsync(new ZellijSampleModalMessage(
                "Zellij SampleHost shell state was not saved",
                $"Shell-state save failed. The previous shell state was preserved and the app was kept open. {ex.Message}")).ConfigureAwait(true);
            return false;
        }
    }

    private void SaveShellState(string filePath)
    {
        ZellijSampleShellStateStore.Save(filePath, ExportShellState());
    }

    private static string CreateDefaultWorkspaceTitle(int ordinal)
    {
        return $"Workspace {ordinal}";
    }

    private bool HasWorkspaceRemovalPending()
    {
        return _workspacesPendingRemoval.Count > 0;
    }

    private bool IsWorkspaceRemovalPending(ZellijSampleTab tab)
    {
        return _workspacesPendingRemoval.Contains(tab.Id);
    }

    private bool TryBlockAnyWorkspaceRemovalPending(string action)
    {
        if (!HasWorkspaceRemovalPending())
        {
            return false;
        }

        _statusText = $"{action} blocked because workspace removal is pending.";
        return true;
    }

    private bool TryBlockWorkspaceRemovalPending(ZellijSampleTab tab, string action)
    {
        if (!IsWorkspaceRemovalPending(tab))
        {
            return false;
        }

        _statusText = $"{action} blocked for {tab.Title} because workspace removal is pending.";
        return true;
    }

    private bool TryBlockPaneWorkspaceRemovalPending(ZellijSamplePane pane, string action)
    {
        if (!TryFindPaneOwner(pane, out var ownerTab))
        {
            _statusText = $"{action} blocked for removed sample pane {pane.Title}.";
            return true;
        }

        return TryBlockWorkspaceRemovalPending(ownerTab, $"{action} {pane.Title}");
    }

    private static bool HasWorkspaceChangedDuringRemoval(
        ZellijSampleTab tab,
        IReadOnlyList<ZellijSamplePane> paneSnapshot,
        string titleSnapshot,
        string workspacePathSnapshot,
        IReadOnlyList<ZellijSamplePane> startedPanes)
    {
        return !tab.Panes.SequenceEqual(paneSnapshot)
            || !string.Equals(tab.Title, titleSnapshot, StringComparison.Ordinal)
            || !WorkspacePathsEqual(tab.WorkspacePath, workspacePathSnapshot)
            || tab.Panes.Any(pane => pane.IsOperationInProgress)
            || tab.Panes.Any(pane => pane.IsStarted && !startedPanes.Contains(pane));
    }

    private int FindTabIndexById(string tabId)
    {
        return _tabs.FindIndex(tab => string.Equals(tab.Id, tabId, StringComparison.Ordinal));
    }

    private ZellijSampleTab? FindTabByIdOrDefault(string tabId)
    {
        var index = FindTabIndexById(tabId);
        return index < 0 ? null : _tabs[index];
    }

    private ZellijSamplePane FindPane(string paneId)
    {
        return _tabs.SelectMany(tab => tab.Panes).Single(pane => string.Equals(pane.Id, paneId, StringComparison.Ordinal));
    }

    private ZellijSampleTab FindPaneOwner(ZellijSamplePane pane)
    {
        return _tabs.Single(tab => tab.Panes.Contains(pane));
    }

    private bool TryFindPaneOwner(ZellijSamplePane pane, out ZellijSampleTab owner)
    {
        owner = _tabs.FirstOrDefault(tab => tab.Panes.Contains(pane))!;
        return owner is not null;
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
        return string.Equals(left, right, WorkspacePathStringComparison);
    }

    private static StringComparison WorkspacePathStringComparison => OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
        ? StringComparison.OrdinalIgnoreCase
        : StringComparison.Ordinal;

    private sealed record WorkspaceDraft(string Title, string WorkspacePath);
}

file static class ControlExtensions
{
    public static T Also<T>(this T value, Action<T> action)
    {
        action(value);
        return value;
    }
}
