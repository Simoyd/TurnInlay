using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenCodeAvalonia.Controls;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.SampleHostCommon;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace OpenCodeAvalonia.ZellijSampleHost;

public sealed class MainWindow : Window
{
    private static readonly AttachedProperty<FocusRestoreTarget?> FocusRestoreTargetProperty =
        AvaloniaProperty.RegisterAttached<MainWindow, Control, FocusRestoreTarget?>("FocusRestoreTarget");
    private static readonly AttachedProperty<bool> PaneDragSurfaceConfiguredProperty =
        AvaloniaProperty.RegisterAttached<MainWindow, Control, bool>("PaneDragSurfaceConfigured");

    private const double ThinPaneGap = 1;
    private const double WorkspaceChromeGap = 4;
    private const double WorkspaceChromeRowHeight = 26;
    private const double WorkspaceChromeControlHeight = 24;
    private const double WorkspaceChromeIconTarget = 24;
    private const double WorkspaceUnreadDotSize = 6;
    private const double WorkspaceLeftRailWidth = 206;
    private const double WorkspaceLayoutSelectorTopMinWidth = 134;
    private const double WorkspaceLayoutSelectorTopMaxWidth = 150;
    private const double WorkspaceLayoutSelectorLeftWidth = 96;
    private const double WorkspaceAddPaneLeftWidth = 62;
    private const double WorkspaceLeftSelectMaxWidth = 144;
    private const double WorkspaceLeftTitleMaxWidth = 126;
    private const double StackedPaneTabMaxWidth = 156;
    private const int SubagentPanelsMinFixedRecentCount = 1;
    private const int SubagentPanelsInitialFixedRecentSelectorValue = 2;
    private const int SubagentPanelsMaxFixedRecentCount = 12;
    private static readonly TimeSpan AllActiveSubagentPanelGracePeriod = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan PromptDraftPollInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan PromptDraftIdleThreshold = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan PromptDraftMaxUnsavedAge = TimeSpan.FromSeconds(12);
    private const int MaxConcurrentPaneShutdowns = 3;
    private const double DefaultWindowWidth = 1536;
    private const double DefaultWindowHeight = 832;
    private static readonly DataFormat<string> PaneDragDataFormat = DataFormat.CreateInProcessFormat<string>("opencodeavalonia-zellij-pane-id");
    private static readonly OpenCodePersistenceOptions PanePersistenceOptions = new()
    {
        Enabled = true,
        AutosaveEnabled = false,
        MaxAutosaveSnapshots = 1,
    };

    private readonly ZellijLayoutDocument _layoutDocument;
    private readonly IReadOnlyList<ZellijLayoutCatalogEntry> _layoutCatalog;
    private readonly List<ZellijSampleTab> _tabs;
    private readonly ZellijSampleHostSettings _settings;
    private readonly string? _paneStorageRoot;
    private readonly List<ZellijSampleModalMessage> _startupModalMessages = [];
    private readonly HashSet<string> _workspacesPendingRemoval = new(StringComparer.Ordinal);
    private IReadOnlyList<ZellijSamplePane> _seededPanes;
    private readonly DispatcherTimer _shellStateAutosaveTimer = new() { Interval = TimeSpan.FromMilliseconds(600) };
    private readonly DispatcherTimer _promptDraftPersistenceTimer = new() { Interval = PromptDraftPollInterval };
    private IReadOnlyList<ZellijLayoutOption> _layoutOptions = Array.Empty<ZellijLayoutOption>();
    private IReadOnlyList<ComboBoxItem> _layoutSelectorItems = Array.Empty<ComboBoxItem>();
    private readonly CancellationTokenSource _defaultStartupCts = new();
    private readonly SemaphoreSlim _workspaceRemovalGate = new(1, 1);
    private readonly Grid _paneGrid = new() { RowSpacing = ThinPaneGap, ColumnSpacing = ThinPaneGap };
    private readonly Dictionary<string, Border> _paneSlotHosts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, OpenCodeControl> _mountedPaneControls = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<TextBlock>> _paneActivityBadges = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TextBlock> _panePlaceholderStatusBlocks = new(StringComparer.Ordinal);
    private readonly Dictionary<AllActiveSubagentKey, CancellationTokenSource> _allActiveSubagentGraceTimers = [];
    private readonly Dictionary<AllActiveSubagentKey, long> _allActiveSubagentCloseIntentGenerations = [];
    private readonly Dictionary<AllActiveSubagentKey, long> _explicitAllActiveSubagentCleanupIntentGenerations = [];
    private readonly Dictionary<string, AllActiveSubagentSlotCleanupIntent> _explicitAllActiveSubagentSlotCleanupIntents = new(StringComparer.Ordinal);
    private readonly HashSet<AllActiveSubagentKey> _activeAllActiveSubagentKeys = [];
    private readonly HashSet<AllActiveSubagentKey> _terminalAllActiveSubagentKeys = [];
    private readonly Dictionary<string, long> _subagentSourceGenerations = new(StringComparer.Ordinal);
    // Includes canceled grace callbacks until their delay/close continuation has actually retired.
    private readonly Dictionary<string, int> _subagentGraceOperations = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PromptDraftPersistenceState> _promptDraftPersistenceStates = new(StringComparer.Ordinal);
    private readonly StackPanel _tabButtons = new() { Orientation = Orientation.Horizontal, Spacing = 0, Focusable = false };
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
    private readonly Dictionary<string, Button> _workspaceSelectButtons = new(StringComparer.Ordinal);
    private WorkspaceHeaderInputs[] _workspaceHeaderInputs = [];
    private readonly ComboBox _layoutSelector = new() { MinWidth = WorkspaceLayoutSelectorTopMinWidth, MaxWidth = WorkspaceLayoutSelectorTopMaxWidth, Height = WorkspaceChromeControlHeight, MinHeight = WorkspaceChromeControlHeight };
    private readonly Button _addPaneButton = new() { Content = "+ Pane", Height = WorkspaceChromeControlHeight, MinHeight = WorkspaceChromeControlHeight };
    private string _statusText = string.Empty;
    private int _activeTabIndex;
    private bool _workspaceHeadersOnLeft;
    private bool _rendering;
    private bool _renderSchedulerRunning;
    private long _renderGeneration;
    private string _paneGridLayoutFingerprint = string.Empty;
    private CancellationTokenSource? _renderHydrationCts;
    private Task _renderHydrationTask = Task.CompletedTask;
    private FocusRestoreTarget? _lastRenderFocusRestoreTarget;
    private PendingRenderRequest? _pendingRenderRequest;
    private int _renderHydrationCancellationDisposalCount;
    private bool _closeAfterShutdown;
    private bool _shutdownStarted;
    private bool _defaultStartupStarted;
    private bool _startupFatal;
    private bool _suppressShellStateSave;
    private bool _shellStateDirty;
    private long _shellStateSaveGeneration;
    private bool _shellStateSaveLoopRunning;
    private bool _shellStateSaveRequested;
    private bool _shellStateSaveForceSnapshot;
    private Task<bool> _shellStateSaveDrainTask = Task.FromResult(true);
    private Exception? _lastShellStateSaveError;
    private byte[]? _lastSavedShellStateBytes;
    private string? _shellStateSaveSuppressedWarning;
    private bool _allowUnlockedSaveFailureForInvalidPath;
    private ZellijSampleShellStateLock? _shellStateLock;
    private string? _lastInteractedPaneId;
    private string? _dragSourcePaneId;
    private long _nextSubagentActivationOrdinal = 1;
    private long _nextAllActiveSubagentCloseIntentGeneration;
    private string _primaryWorkspaceId = string.Empty;
    private int _nextWorkspaceOrdinal;
    private readonly Dictionary<ZellijSampleCatalogTargetKey, ZellijSampleTargetModelCatalogState> _modelCatalogs = new();
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
    private readonly ZellijSampleLiveDiagnosticsRecorder _diagnostics = new();
    private int _diagnosticsCaptureInFlight;
    private long _diagnosticsLastCaptureTimestamp;
#endif

    private sealed record ModelDefaultDialogResult(bool Apply, OpenCodeModelSelection Selection);

    private sealed record WorkspaceHeaderInputs(string Id, string Title, string? IconId, string WorkspaceLabel, bool RemovalPending, bool Active, bool HeadersOnLeft);

    // Owned by the currently mounted stack grid, not an inactive-layout cache.
    private sealed class StackedPaneHostState(string groupId, Grid contentHost, StackPanel tabs, string selectedPaneId)
    {
        public string GroupId { get; } = groupId;
        public Grid ContentHost { get; } = contentHost;
        public StackPanel Tabs { get; } = tabs;
        public string SelectedPaneId { get; set; } = selectedPaneId;
    }

    private sealed record PaneToolbarDetailInputs(string Title, string WorkspaceStatus, string DefaultWorkspaceLabel, bool RemovalPending,
        bool OperationPending, bool WorkspaceEditVisible, bool CanReset, bool MonitorChild, ZellijSampleSubagentPanelsMode SubagentMode, int SubagentCount);

    private sealed record AllActiveSubagentSlotCleanupIntent(string SourcePaneId, AllActiveSubagentKey Key, long Generation);

    private sealed record ZellijSampleCatalogTargetKey(
        OpenCodeRuntimeAcquisitionKind AcquisitionKind,
        ZellijSampleWorkspaceTargetKind TargetKind,
        string? Authority,
        string? EndpointIdentity);

    private sealed class ZellijSampleTargetModelCatalogState(ZellijSampleCatalogTargetKey key, string targetLabel)
    {
        public ZellijSampleCatalogTargetKey Key { get; } = key;

        public string TargetLabel { get; set; } = targetLabel;

        public ZellijSampleModelCatalog Catalog { get; set; } = ZellijSampleModelCatalog.Loading;

        public Task<ZellijSampleModelCatalog>? LoadTask { get; set; }

        public long Generation { get; set; }
    }

    private sealed record CatalogProviderItem(string ProviderId, string DisplayText);

    private sealed record CatalogModelItem(string ProviderId, string ModelId, string DisplayText);

    private sealed record CatalogVariantItem(string? Variant, string DisplayText);

    private sealed record WorkspaceTargetChoice(ZellijSampleWorkspaceTargetKind Kind, OpenCodeRuntimeAcquisitionKind AcquisitionKind);

    private sealed record CatalogResolutionFailureContext(ZellijSampleWorkspaceReference Workspace, ZellijSampleModelCatalog Catalog);

    private sealed record ShellStateSaveResult(bool Success, byte[]? SerializedState, bool AttemptedWrite, Exception? Error);

    private IReadOnlyList<OpenCodeEditablePrompt> _promptHistory = Array.Empty<OpenCodeEditablePrompt>();

    private sealed class PromptDraftPersistenceState(OpenCodeEditablePrompt? observedDraft, DateTimeOffset observedAt)
    {
        public OpenCodeEditablePrompt? LastObservedDraft { get; set; } = observedDraft;

        public DateTimeOffset? FirstUnsavedAt { get; set; }

        public DateTimeOffset LastChangedAt { get; set; } = observedAt;
    }

    internal sealed record RenderPlaceholderCommitContext(long Generation, string Reason);

    internal sealed record RenderHydrationGateContext(long Generation, string Reason, string PaneId, CancellationToken CancellationToken);

    private sealed record PendingRenderRequest(long Generation, string Reason, FocusRestoreTarget? FocusedTarget, bool PreserveStatus);

    private sealed record PaneOperationSnapshot(string PaneId, long OperationGeneration);

    private enum ShellStateSaveUrgency
    {
        Debounced,
        Immediate,
    }

    private enum WorkspaceModelRetargetResult
    {
        Applied,
        StaleWorkspace,
        StalePane,
    }

    public MainWindow()
        : this(ZellijSampleHostSettings.CreateDefault())
    {
    }

    public MainWindow(ZellijSampleHostSettings settings)
    {
        _settings = settings;
        _paneStorageRoot = ResolvePaneStorageRoot(settings);
        _shellStateAutosaveTimer.Tick += OnShellStateAutosaveTimerTick;
        _promptDraftPersistenceTimer.Tick += OnPromptDraftPersistenceTimerTick;
        _layoutDocument = ZellijLayoutParser.Parse(ZellijSampleLayouts.LayoutText);
        _layoutCatalog = ZellijSampleLayouts.CreateCatalog(_layoutDocument);
        var startupState = PrepareShellStateStartup(settings);
        if (!string.IsNullOrWhiteSpace(startupState.NoticeTitle) && !string.IsNullOrWhiteSpace(startupState.NoticeMessage))
        {
            _startupModalMessages.Add(new ZellijSampleModalMessage(startupState.NoticeTitle, startupState.NoticeMessage));
        }

        _startupFatal = startupState.Fatal;
        _suppressShellStateSave = startupState.SuppressSave;
        var restoredState = startupState.State;
        _lastSavedShellStateBytes = restoredState is null ? null : ZellijSampleShellStateStore.Serialize(restoredState);
        _tabs = restoredState is null
            ? CreateTabs(settings.WorkspacePath)
            : CreateTabs(restoredState, settings.WorkspacePath);
        _primaryWorkspaceId = ResolvePrimaryWorkspaceId(restoredState?.PrimaryWorkspaceId);
        _workspaceHeaderScroller = new ScrollViewer
        {
            Content = _tabButtons,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
        };
        _nextWorkspaceOrdinal = Math.Max(_tabs.Count + 1, restoredState?.NextWorkspaceOrdinal ?? 0);
        _seededPanes = _tabs.SelectMany(tab => tab.Panes).ToArray();
        _nextSubagentActivationOrdinal = _seededPanes
            .SelectMany(pane => pane.SubagentActivationRegistry.Values.Select(activation => (long?)activation.ActivationOrdinal).Append(pane.SubagentActivationOrdinal))
            .Where(ordinal => ordinal is not null)
            .Select(ordinal => ordinal!.Value)
            .DefaultIfEmpty(0)
            .Max() + 1;
        foreach (var pane in _tabs.SelectMany(tab => tab.Panes))
        {
            WirePaneControl(pane);
        }

        StartPromptDraftPersistenceTimerIfEnabled();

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
        // Hard-coded to 80% of a 1920x1040 desktop work area: 1080p minus a 40px bottom taskbar.
        Width = DefaultWindowWidth;
        Height = DefaultWindowHeight;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        MinWidth = 1180;
        MinHeight = 760;
        Background = Brush.Parse("#070A10");
        Content = BuildShell();
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
        AddHandler(InputElement.KeyDownEvent, OnDiagnosticsKeyDown, RoutingStrategies.Tunnel, handledEventsToo: true);
        _diagnostics.StartDispatcherHeartbeat();
#endif
        Opened += OnOpened;
        Closing += OnClosing;
        Closed += (_, _) =>
        {
            _renderHydrationCts?.Cancel();
            _renderHydrationCts?.Dispose();
            _shellStateAutosaveTimer.Stop();
            _promptDraftPersistenceTimer.Stop();
            _shellStateLock?.Dispose();
            foreach (var key in _allActiveSubagentGraceTimers.Keys.ToArray())
            {
                CancelAllActiveGraceTimer(key);
            }

            _allActiveSubagentGraceTimers.Clear();
            _allActiveSubagentCloseIntentGenerations.Clear();
            _explicitAllActiveSubagentCleanupIntentGenerations.Clear();
            _explicitAllActiveSubagentSlotCleanupIntents.Clear();
            _activeAllActiveSubagentKeys.Clear();
            _terminalAllActiveSubagentKeys.Clear();
            foreach (var sourceId in _subagentSourceGenerations.Keys.ToArray())
            {
                ReleaseRemovedSubagentSourceGeneration(sourceId);
            }
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
            _diagnostics.Dispose();
#endif
        };
        RequestRender("initial render");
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

    internal int ShellStateSaveAttemptCountForTesting { get; private set; }

    internal TimeSpan ShellStateAutosaveDelayForTesting
    {
        get => _shellStateAutosaveTimer.Interval;
        set => _shellStateAutosaveTimer.Interval = value;
    }

    internal TimeSpan PromptDraftPollIntervalForTesting
    {
        get => _promptDraftPersistenceTimer.Interval;
        set => _promptDraftPersistenceTimer.Interval = value;
    }

    internal TimeSpan PromptDraftIdleThresholdForTesting { get; set; } = PromptDraftIdleThreshold;

    internal TimeSpan PromptDraftMaxUnsavedAgeForTesting { get; set; } = PromptDraftMaxUnsavedAge;

    internal Func<DateTimeOffset> PromptDraftClockForTesting { get; set; } = static () => DateTimeOffset.UtcNow;

    internal void PollPromptDraftPersistenceForTesting()
    {
        OnPromptDraftPersistenceTimerTick(this, EventArgs.Empty);
    }

    internal Task FlushShellStateAutosaveForTestingAsync()
    {
        return FlushPendingShellStateSaveAsync(showModalOnFailure: false);
    }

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

    internal Func<Window, ZellijSampleTab, string?, Task<string?>>? WorkspaceFolderPickerForTesting { get; set; }

    internal Func<Window, ZellijSampleTab, Task>? WorkspaceDefaultModelDialogOpenedForTesting { get; set; }

    internal Func<OpenCodeRuntimeConfiguration, CancellationToken, Task<OpenCodeSessionCapabilities>>? ModelCatalogLoaderForTesting { get; set; }

    internal Func<OpenCodeRuntimeConfiguration, string?, CancellationToken, Task<OpenCodeSessionCapabilities>>? ModelCatalogLoaderWithStorageForTesting { get; set; }

    internal Func<TimeSpan, CancellationToken, Task> AllActiveSubagentPanelGraceDelayForTesting { get; set; } = Task.Delay;

    internal Action<ZellijSamplePane>? SubagentSlotCreatedForTesting { get; set; }

    internal ZellijSampleModelCatalog ModelCatalogForTesting => GetCatalogState(GetPrimaryWorkspace()?.Workspace ?? ZellijSampleWorkspaceReference.Local(_settings.WorkspacePath)).Catalog;

    internal ZellijSampleModelCatalog GetModelCatalogForTesting(ZellijSampleWorkspaceReference workspace) => GetCatalogState(workspace).Catalog;

    internal bool SwapPanesForTesting(string sourcePaneId, string targetPaneId) => TrySwapPanesInActiveTab(sourcePaneId, targetPaneId, fromDragDrop: false);

    internal Task<bool> ConfigureFixedRecentSubagentPanelsForTestingAsync(string sourcePaneId, int count) => ConfigureFixedRecentSubagentPanelsAsync(FindPane(sourcePaneId), count);

    internal Task<bool> ConfigureAllActiveSubagentPanelsForTestingAsync(string sourcePaneId) => ConfigureSubagentPanelsAsync(FindPane(sourcePaneId), ZellijSampleSubagentPanelsMode.AllActive, 0);

    internal void ObserveChildSessionsForTesting(string sourcePaneId, params OpenCodeSessionReference[] references)
    {
        ObserveSourcePaneChildSessions(FindPane(sourcePaneId), references);
    }

    internal void ObserveChildTaskLifecyclesForTesting(string sourcePaneId, params OpenCodeChildTaskLifecycle[] lifecycles)
    {
        var sourcePane = FindPane(sourcePaneId);
        var tasks = lifecycles
            .Where(lifecycle => !string.IsNullOrWhiteSpace(lifecycle.ParentSessionId)
                && !string.IsNullOrWhiteSpace(lifecycle.SourceMessageId)
                && !string.IsNullOrWhiteSpace(lifecycle.ToolCallId)
                && !string.IsNullOrWhiteSpace(lifecycle.ChildSession.SessionId))
            .Select(lifecycle => new OpenCodeSessionBoundTask(
                new OpenCodeSessionBoundTaskKey(lifecycle.ParentSessionId, lifecycle.SourceMessageId, lifecycle.ToolCallId),
                lifecycle.ChildSession,
                lifecycle.Status,
                lifecycle.ChildSession.Title,
                lifecycle.ChildSession.Description,
                null,
                null,
                lifecycle.Timestamp))
            .ToArray();
        ObserveSourcePaneTaskSnapshot(sourcePane, tasks);
    }

    internal void ObserveTaskStartedForTesting(string sourcePaneId, OpenCodeSessionBoundTask task) => ObserveSourcePaneTaskStarted(FindPane(sourcePaneId), task);

    internal void ObserveTaskFinishedForTesting(string sourcePaneId, OpenCodeSessionBoundTask task) => ObserveSourcePaneTaskFinished(FindPane(sourcePaneId), task);

    internal void ObserveTaskSnapshotForTesting(string sourcePaneId, params OpenCodeSessionBoundTask[] tasks) => ObserveSourcePaneTaskSnapshot(FindPane(sourcePaneId), tasks);

    internal Func<PointerPressedEventArgs, IDataTransfer, DragDropEffects, Task<DragDropEffects>>? PaneDragDropForTesting { get; set; }

    internal Func<Window, ZellijSamplePane, Task>? PaneWorkspaceDialogOpenedForTesting { get; set; }

    internal Func<Window, ZellijSamplePane, Task>? PaneRenameDialogOpenedForTesting { get; set; }

    internal Func<Window, ZellijSamplePane, string?, Task<string?>>? PaneWorkspaceFolderPickerForTesting { get; set; }

    internal Func<IManagedWslWorkspacePickerService>? ManagedWslWorkspacePickerServiceFactoryForTesting { get; set; }

    internal Action<RenderPlaceholderCommitContext>? RenderPlaceholderCommitGateForTesting { get; set; }

    internal Func<RenderHydrationGateContext, Task>? RenderHydrationGateForTesting { get; set; }

#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
    internal Func<string, CancellationToken, Task>? DiagnosticsClipboardTextSetterForTesting { get; set; }

    internal ZellijSampleDiagnosticsSnapshot CaptureDiagnosticsSnapshotForTesting()
    {
        return CaptureDiagnosticsSnapshot();
    }
#endif

    internal long RenderGenerationForTesting => _renderGeneration;

    internal long PlaceholderCommittedRenderGenerationForTesting { get; private set; }

    internal long HydratedRenderGenerationForTesting { get; private set; }

    internal int StaleHydrationDropCountForTesting { get; private set; }

    internal Task LatestRenderHydrationForTesting => _renderHydrationTask;

    internal int RenderHydrationCancellationDisposalCountForTesting => _renderHydrationCancellationDisposalCount;

    internal IReadOnlyList<string> PlaceholderPaneIdsForTesting => _paneSlotHosts
        .Where(slot => slot.Value.Child is not OpenCodeControl)
        .Select(slot => slot.Key)
        .ToArray();

    public void SelectTab(int index)
    {
        SelectTab(index, CaptureFocusedRestoreTarget());
    }

    private void SelectTabById(string tabId)
    {
        SelectTabById(tabId, CaptureFocusedRestoreTarget());
    }

    private void SelectTabById(string tabId, FocusRestoreTarget? focusedTarget)
    {
        var index = FindTabIndexById(tabId);
        if (index < 0)
        {
            _statusText = "Select blocked because the workspace is no longer open.";
            return;
        }

        SelectTab(index, focusedTarget);
    }

    private void SelectTab(int index, FocusRestoreTarget? focusedTarget)
    {
        if (index < 0 || index >= _tabs.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        if (TryBlockShutdownStarted("Select"))
        {
            return;
        }

        if (TryBlockWorkspaceRemovalPending(_tabs[index], "Select"))
        {
            return;
        }

        if (_activeTabIndex == index)
        {
            RestoreFocus(focusedTarget);
            return;
        }

        _activeTabIndex = index;
        RequestRender("active workspace changed", focusedTarget);
        MarkShellStateDirty("active workspace changed");
    }

    public void SelectLayout(string layoutName)
    {
        if (TryBlockShutdownStarted("Layout change"))
        {
            return;
        }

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
        RequestRender("layout changed");
        MarkShellStateDirty("layout changed");
    }

    public void CycleLayout(int delta)
    {
        if (TryBlockShutdownStarted("Layout change"))
        {
            return;
        }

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
        RequestRender("layout cycled");
        MarkShellStateDirty("layout cycled");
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
        return StartPaneAsync(FindPane(paneId), allowCatalogRefresh: true, showFailureDialog: true);
    }

    internal Task ResetPaneAsync(string paneId)
    {
        return ResetPaneAsync(FindPane(paneId));
    }

    internal ZellijSamplePane? AddPaneToActiveTab()
    {
        var tab = ActiveTab;
        if (TryBlockShutdownStarted("Add pane"))
        {
            return null;
        }

        if (TryBlockWorkspaceRemovalPending(tab, "Add pane"))
        {
            return null;
        }

        var pane = tab.CreateNextPane();
        WirePaneControl(pane);
        tab.Panes.Add(pane);
        var previewArrangement = ArrangeTab(tab);
        TrySelectPaneInAnyStack(tab, pane.Id, previewArrangement.Root);
        RequestRender("pane added");

        _statusText = $"Added {pane.Title} to {tab.Title}; starting runtime session...";
        MarkShellStateDirty("pane added", ShellStateSaveUrgency.Immediate);
        _ = StartAddedPaneAsync(tab, pane, _defaultStartupCts.Token);
        return pane;
    }

    private ZellijSamplePane AddAttachedPaneToTab(
        ZellijSampleTab tab,
        ZellijSamplePane sourcePane,
        OpenCodeSessionReference target,
        string reason,
        bool allowControlledSubagentNavigation)
    {
        var pane = tab.CreateNextPane();
        pane.RestoredSessionId = target.SessionId;
        pane.SessionRunTarget = ToRunTargetState(target);
        pane.RestoredSessionBinding = CreateSessionBindingForWorkspace(GetEffectiveWorkspaceReference(tab, sourcePane));
        pane.AllowsControlledSubagentNavigationReclassification = allowControlledSubagentNavigation;
        if (allowControlledSubagentNavigation
            && TryFindSafeControlledSubagentNavigation(sourcePane, target, out var controlledReference))
        {
            MarkPaneAsControlledSubagentNavigation(sourcePane, pane, controlledReference);
        }

        WirePaneControl(pane);
        if (pane.IsControlledSubagentNavigationPane)
        {
            ConfigureSubagentSlotControl(pane);
        }

        var sourceIndex = tab.Panes.IndexOf(sourcePane);
        tab.Panes.Insert(sourceIndex < 0 ? tab.Panes.Count : sourceIndex + 1, pane);
        var previewArrangement = ArrangeTab(tab);
        TrySelectPaneInAnyStack(tab, pane.Id, previewArrangement.Root);
        _activeTabIndex = _tabs.IndexOf(tab);
        RequestRender(reason, new FocusRestoreTarget(FocusRestoreTargetKind.PaneControl, tab.Id, pane.Id));
        MarkShellStateDirty(reason, ShellStateSaveUrgency.Immediate);
        _ = StartAddedPaneAsync(tab, pane, _defaultStartupCts.Token);
        return pane;
    }

    private static bool TryFindSafeControlledSubagentNavigation(
        ZellijSamplePane sourcePane,
        OpenCodeSessionReference target,
        out OpenCodeSessionReference controlledReference)
    {
        controlledReference = null!;
        if (IsMonitorChildPane(sourcePane) || string.IsNullOrWhiteSpace(target.SessionId))
        {
            return false;
        }

        var matches = sourcePane.Control.SessionBoundTasks
            .Where(task => task.IsActive
                && task.CanNavigate
                && IsSupportedSubagentTask(sourcePane, task)
                && string.Equals(task.ChildSession.SessionId, target.SessionId, StringComparison.Ordinal)
                && string.Equals(task.ParentSessionId, sourcePane.Control.ActiveSessionId, StringComparison.Ordinal)
                && string.Equals(task.ChildSession.ParentSessionId, sourcePane.Control.ActiveSessionId, StringComparison.Ordinal)
                && string.Equals(task.ChildSession.SourceMessageId, task.SourceMessageId, StringComparison.Ordinal)
                && string.Equals(task.ChildSession.SourceToolCallId, task.ToolCallId, StringComparison.Ordinal))
            .ToArray();
        if (matches.Length == 0)
        {
            return false;
        }

        // A delivered invocation and its pending follow-up can share one child. Both
        // are verified ownership, not competing authorities or permission to edit it.
        controlledReference = (matches.FirstOrDefault(task => task.SourceMessageId == target.SourceMessageId
                && task.ToolCallId == target.SourceToolCallId)
            ?? matches.OrderBy(task => task.Status == OpenCodeToolStatus.Running ? 0 : 1).ThenBy(task => task.Timestamp).First()).ChildSession;
        return true;
    }

    private static bool IsMonitorChildPane(ZellijSamplePane pane)
    {
        return pane.IsSubagentSlot || pane.IsControlledSubagentNavigationPane;
    }

    private static void MarkPaneAsControlledSubagentNavigation(
        ZellijSamplePane sourcePane,
        ZellijSamplePane pane,
        OpenCodeSessionReference controlledReference)
    {
        pane.IsControlledSubagentNavigationPane = true;
        pane.ControlledSubagentSourcePaneId = sourcePane.Id;
        pane.SubagentSessionReference = controlledReference;
        ConfigureSubagentSlotControl(pane);
    }

    private static void ClearControlledSubagentNavigationPane(ZellijSamplePane pane)
    {
        if (!pane.IsControlledSubagentNavigationPane && pane.ControlledSubagentSourcePaneId is null)
        {
            return;
        }

        pane.IsControlledSubagentNavigationPane = false;
        pane.ControlledSubagentSourcePaneId = null;
        pane.SubagentSessionReference = null;
        pane.Control.InteractionMode = OpenCodeControlInteractionMode.Interactive;
        pane.Control.AllowMonitorChildSessionApprovalActions = false;
        pane.Control.AllowUserInput = true;
        pane.Control.FeatureToggles = OpenCodeFeatureToggles.Default;
    }

    private void ReconcileControlledSubagentNavigationPanesForSource(ZellijSamplePane sourcePane)
    {
        if (IsMonitorChildPane(sourcePane))
        {
            return;
        }

        var safeTasksByChild = sourcePane.Control.SessionBoundTasks
            .Where(task => task.IsActive && task.CanNavigate && IsSupportedSubagentTask(sourcePane, task))
            .GroupBy(static task => task.ChildSession.SessionId, StringComparer.Ordinal)
            .ToDictionary(static group => group.Key, static group => group
                .OrderBy(task => task.Status == OpenCodeToolStatus.Running ? 0 : 1)
                .ThenBy(task => task.Timestamp).First().ChildSession, StringComparer.Ordinal);
        foreach (var pane in _tabs.SelectMany(static tab => tab.Panes).Where(pane => !ReferenceEquals(pane, sourcePane) && !pane.IsSubagentSlot))
        {
            var isControlledBySource = string.Equals(pane.ControlledSubagentSourcePaneId, sourcePane.Id, StringComparison.Ordinal);
            var sessionId = ResolvePaneBoundSessionId(pane);
            if (!string.IsNullOrWhiteSpace(sessionId)
                && (isControlledBySource || pane.AllowsControlledSubagentNavigationReclassification)
                && PaneWorkspacesMatch(sourcePane, pane)
                && safeTasksByChild.TryGetValue(sessionId, out var controlledReference))
            {
                MarkPaneAsControlledSubagentNavigation(sourcePane, pane, controlledReference);
                continue;
            }

            if (isControlledBySource)
            {
                ClearControlledSubagentNavigationPane(pane);
            }
        }
    }

    private void ClearControlledSubagentNavigationPanesForSource(ZellijSamplePane sourcePane)
    {
        foreach (var pane in _tabs.SelectMany(static tab => tab.Panes)
                     .Where(pane => string.Equals(pane.ControlledSubagentSourcePaneId, sourcePane.Id, StringComparison.Ordinal)))
        {
            ClearControlledSubagentNavigationPane(pane);
        }
    }

    private static string? ResolvePaneBoundSessionId(ZellijSamplePane pane)
    {
        return !string.IsNullOrWhiteSpace(pane.Control.ActiveSessionId)
            ? pane.Control.ActiveSessionId
            : !string.IsNullOrWhiteSpace(pane.RestoredSessionId)
                ? pane.RestoredSessionId
                : pane.SubagentSessionReference?.SessionId;
    }

    private bool PaneWorkspacesMatch(ZellijSamplePane sourcePane, ZellijSamplePane targetPane)
    {
        return TryFindPaneOwner(sourcePane, out var sourceTab)
            && TryFindPaneOwner(targetPane, out var targetTab)
            && WorkspaceReferencesEqual(
                NormalizeWorkspaceReference(GetEffectiveWorkspaceReference(sourceTab, sourcePane)),
                NormalizeWorkspaceReference(GetEffectiveWorkspaceReference(targetTab, targetPane)));
    }

    private bool TrySwapPanesInActiveTab(string sourcePaneId, string targetPaneId, bool fromDragDrop)
    {
        if (string.Equals(sourcePaneId, targetPaneId, StringComparison.Ordinal))
        {
            return false;
        }

        var tab = ActiveTab;
        if (TryBlockShutdownStarted("Move pane") || TryBlockWorkspaceRemovalPending(tab, "Move pane"))
        {
            return false;
        }

        var sourceIndex = tab.Panes.FindIndex(pane => string.Equals(pane.Id, sourcePaneId, StringComparison.Ordinal));
        var targetIndex = tab.Panes.FindIndex(pane => string.Equals(pane.Id, targetPaneId, StringComparison.Ordinal));
        if (sourceIndex < 0 || targetIndex < 0)
        {
            _statusText = "Move blocked because both panes must be visible in the active workspace.";
            return false;
        }

        var sourcePane = tab.Panes[sourceIndex];
        var targetPane = tab.Panes[targetIndex];
        if (sourcePane.IsOperationInProgress || targetPane.IsOperationInProgress)
        {
            _statusText = $"Move blocked because {sourcePane.Title} or {targetPane.Title} has an operation in progress.";
            return false;
        }

        if (!CurrentArrangement.VisiblePanes.Any(assignment => string.Equals(assignment.Pane.Id, sourcePaneId, StringComparison.Ordinal))
            || !CurrentArrangement.VisiblePanes.Any(assignment => string.Equals(assignment.Pane.Id, targetPaneId, StringComparison.Ordinal)))
        {
            _statusText = "Move blocked because hidden panes are not movable in the first drag/drop slice.";
            return false;
        }

        tab.Panes[sourceIndex] = targetPane;
        tab.Panes[targetIndex] = sourcePane;
        var previewArrangement = ArrangeTab(tab);
        TrySelectPaneInAnyStack(tab, sourcePane.Id, previewArrangement.Root);
        RequestRender(fromDragDrop ? "pane drag/drop swap" : "pane swap", new FocusRestoreTarget(FocusRestoreTargetKind.PaneControl, tab.Id, sourcePane.Id));
        _statusText = $"Moved {sourcePane.Title} by swapping with {targetPane.Title}.";
        MarkShellStateDirty("pane order changed", ShellStateSaveUrgency.Immediate);
        return true;
    }

    private async void OnPaneHeaderDragSurfacePointerPressed(ZellijSamplePane pane, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || IsPaneHeaderDragBlockedSource(e.Source))
        {
            return;
        }

        _dragSourcePaneId = pane.Id;
        MarkPaneAsSourceCandidate(pane);
        e.Handled = true;

        var data = new DataTransfer();
        data.Add(DataTransferItem.Create(PaneDragDataFormat, pane.Id));
        try
        {
            var doDragDrop = PaneDragDropForTesting ?? DragDrop.DoDragDropAsync;
            await doDragDrop(e, data, DragDropEffects.Move).ConfigureAwait(true);
        }
        finally
        {
            if (string.Equals(_dragSourcePaneId, pane.Id, StringComparison.Ordinal))
            {
                _dragSourcePaneId = null;
            }
        }
    }

    private void OnPaneDragOver(ZellijSamplePane pane, DragEventArgs e)
    {
        var sourcePaneId = GetPaneDragSourceId(e) ?? _dragSourcePaneId;
        if (string.IsNullOrWhiteSpace(sourcePaneId) || string.Equals(sourcePaneId, pane.Id, StringComparison.Ordinal))
        {
            return;
        }

        e.DragEffects = DragDropEffects.Move;
        e.Handled = true;
    }

    private void OnPaneDrop(ZellijSamplePane pane, DragEventArgs e)
    {
        var sourcePaneId = GetPaneDragSourceId(e) ?? _dragSourcePaneId;
        _dragSourcePaneId = null;
        if (string.IsNullOrWhiteSpace(sourcePaneId))
        {
            return;
        }

        e.Handled = TrySwapPanesInActiveTab(sourcePaneId, pane.Id, fromDragDrop: true);
    }

    private static string? GetPaneDragSourceId(DragEventArgs e)
    {
        return e.DataTransfer.TryGetValue(PaneDragDataFormat);
    }

    private static bool IsPaneHeaderDragBlockedSource(object? source)
    {
        return HasVisualAncestor<Button>(source)
            || HasVisualAncestor<MenuItem>(source)
            || HasVisualAncestor<TextBox>(source)
            || HasVisualAncestor<ComboBox>(source)
            || HasVisualAncestor<SelectingItemsControl>(source)
            || HasVisualAncestor<Slider>(source);
    }

    private void RouteSessionNavigationRequest(ZellijSamplePane sourcePane, OpenCodeSessionNavigationRequest request)
    {
        var target = request.Target;
        if (string.IsNullOrWhiteSpace(target.SessionId))
        {
            _statusText = "Session navigation blocked because the target session id is missing.";
            return;
        }

        var isForkRequest = IsForkNavigationRequest(request);
        if (!isForkRequest)
        {
            ReconcileControlledSubagentNavigationPanesForSource(sourcePane);
        }

        if (TryFocusExistingSessionPane(target.SessionId, includeMonitorChildPanes: !isForkRequest, out var focusedPane))
        {
            _statusText = $"Focused existing pane {focusedPane.Title} for session {target.SessionId}.";
            return;
        }

        if (!TryFindPaneOwner(sourcePane, out var tab))
        {
            _statusText = "Session navigation blocked because the source pane is no longer open.";
            return;
        }

        if (TryBlockShutdownStarted("Open session pane") || TryBlockWorkspaceRemovalPending(tab, "Open session pane"))
        {
            return;
        }

        var pane = AddAttachedPaneToTab(
            tab,
            sourcePane,
            target,
            isForkRequest ? "fork session navigation pane added" : "session navigation pane added",
            allowControlledSubagentNavigation: !isForkRequest);
        if (isForkRequest && request.DraftSeed is { } seed)
        {
            pane.Control.SetDraft(seed);
            SetPromptDraftSnapshot(pane, seed);
            MarkShellStateDirty("fork prompt seed", ShellStateSaveUrgency.Immediate);
        }
        _statusText = $"Opened {target.DisplayTitle} in {pane.Title}.";
    }

    private static bool IsForkNavigationRequest(OpenCodeSessionNavigationRequest request)
    {
        return string.Equals(request.Source, OpenCodeRuntimeActionKind.Fork.ToString(), StringComparison.OrdinalIgnoreCase)
            || string.Equals(request.Source, "fork", StringComparison.OrdinalIgnoreCase);
    }

    private bool TryFocusExistingSessionPane(string sessionId, bool includeMonitorChildPanes, out ZellijSamplePane pane)
    {
        foreach (var tab in _tabs)
        {
            pane = tab.Panes.FirstOrDefault(candidate => (includeMonitorChildPanes || !IsMonitorChildPane(candidate)) && IsPaneBoundToSession(candidate, sessionId))!;
            if (pane is null)
            {
                continue;
            }

            _activeTabIndex = _tabs.IndexOf(tab);
            var arrangement = ArrangeTab(tab);
            TrySelectPaneInAnyStack(tab, pane.Id, arrangement.Root);
            RequestRender("existing session pane focused", new FocusRestoreTarget(FocusRestoreTargetKind.PaneControl, tab.Id, pane.Id));
            return true;
        }

        pane = null!;
        return false;
    }

    private static bool IsPaneBoundToSession(ZellijSamplePane pane, string sessionId)
    {
        return string.Equals(pane.Control.ActiveSessionId, sessionId, StringComparison.Ordinal)
            || string.Equals(pane.RestoredSessionId, sessionId, StringComparison.Ordinal)
            || string.Equals(pane.SubagentSessionReference?.SessionId, sessionId, StringComparison.Ordinal);
    }

    private static ZellijSampleRunTargetState? ToRunTargetState(OpenCodeSessionReference reference)
    {
        return reference.Model is null
            ? null
            : new ZellijSampleRunTargetState(reference.Model.ProviderId, reference.Model.ModelId, reference.Model.Variant, string.IsNullOrWhiteSpace(reference.Agent) ? null : reference.Agent);
    }

    private async Task<bool> ConfigureFixedRecentSubagentPanelsAsync(ZellijSamplePane sourcePane, int count)
    {
        return await ConfigureSubagentPanelsAsync(
            sourcePane,
            count <= 0 ? ZellijSampleSubagentPanelsMode.Off : ZellijSampleSubagentPanelsMode.FixedRecent,
            count).ConfigureAwait(true);
    }

    private async Task<bool> ConfigureSubagentPanelsAsync(ZellijSamplePane sourcePane, ZellijSampleSubagentPanelsMode mode, int count)
    {
        if (count < 0 || count > SubagentPanelsMaxFixedRecentCount)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        if (mode == ZellijSampleSubagentPanelsMode.FixedRecent && !IsValidFixedRecentSubagentPanelsCount(count))
        {
            _statusText = CreateInvalidFixedRecentSubagentPanelsCountMessage();
            UpdatePaneButtons(sourcePane);
            return false;
        }

        if (mode != ZellijSampleSubagentPanelsMode.FixedRecent)
        {
            count = 0;
        }

        if (IsMonitorChildPane(sourcePane))
        {
            _statusText = "Subagent Panels can only be configured from a source pane, not a monitor-only subagent pane.";
            UpdatePaneButtons(sourcePane);
            return false;
        }

        if (!TryFindPaneOwner(sourcePane, out var tab))
        {
            _statusText = "Subagent Panels blocked because the source pane is no longer open.";
            return false;
        }

        if (TryBlockShutdownStarted("Subagent Panels") || TryBlockWorkspaceRemovalPending(tab, "Subagent Panels"))
        {
            return false;
        }

        var existingSlots = tab.Panes
            .Where(pane => string.Equals(pane.SubagentSourcePaneId, sourcePane.Id, StringComparison.Ordinal))
            .OrderBy(pane => pane.SubagentSlotIndex ?? int.MaxValue)
            .ToArray();

        var currentTaskFacts = mode == ZellijSampleSubagentPanelsMode.AllActive
            ? sourcePane.Control.SessionBoundTasks
            : Array.Empty<OpenCodeSessionBoundTask>();
        var staleSlots = mode switch
        {
            ZellijSampleSubagentPanelsMode.FixedRecent => existingSlots.Where(slot => (slot.SubagentSlotIndex ?? int.MaxValue) >= count).ToArray(),
            ZellijSampleSubagentPanelsMode.AllActive => existingSlots
                .Where(slot => !HasActiveAllActiveTask(sourcePane, slot, currentTaskFacts))
                .ToArray(),
            _ => existingSlots,
        };
        var retainedAllActiveSlots = GetEffectiveSubagentPanelsMode(sourcePane) == ZellijSampleSubagentPanelsMode.AllActive
            && mode == ZellijSampleSubagentPanelsMode.FixedRecent
            ? existingSlots.Except(staleSlots).ToArray()
            : Array.Empty<ZellijSamplePane>();

        foreach (var slot in retainedAllActiveSlots)
        {
            ClearAllActiveSubagentStateForRetainedSlot(sourcePane, slot);
        }

        var previousMode = sourcePane.SubagentPanelsMode;
        var previousCount = sourcePane.SubagentPanelsFixedRecentCount;
        sourcePane.SubagentPanelsFixedRecentCount = count;
        sourcePane.SubagentPanelsMode = mode;
        if (previousMode != mode || previousCount != count)
        {
            AdvanceSubagentSourceGeneration(sourcePane);
        }
        if (!await CloseSubagentSlotsAsync(
                sourcePane,
                staleSlots,
                "Subagent Panels",
                explicitCleanupOverridesAllActiveRenewal: mode != ZellijSampleSubagentPanelsMode.AllActive).ConfigureAwait(true))
        {
            return false;
        }

        if (mode != ZellijSampleSubagentPanelsMode.AllActive
            && !await CloseSubagentSlotsAsync(
                sourcePane,
                FindUnexpectedSubagentSlotsForModeTransition(tab, sourcePane, mode, count),
                "Subagent Panels",
                explicitCleanupOverridesAllActiveRenewal: true).ConfigureAwait(true))
        {
            return false;
        }

        existingSlots = tab.Panes
            .Where(pane => string.Equals(pane.SubagentSourcePaneId, sourcePane.Id, StringComparison.Ordinal))
            .OrderBy(pane => pane.SubagentSlotIndex ?? int.MaxValue)
            .ToArray();

        if (mode == ZellijSampleSubagentPanelsMode.FixedRecent)
        {
            var insertIndex = tab.Panes.IndexOf(sourcePane) + 1;
            for (var slotIndex = 0; slotIndex < count; slotIndex++)
            {
                var slot = existingSlots.FirstOrDefault(pane => pane.SubagentSlotIndex == slotIndex);
                if (slot is null)
                {
                    slot = CreateSubagentSlotPane(tab, sourcePane, slotIndex);
                    SubagentSlotCreatedForTesting?.Invoke(slot);
                    WirePaneControl(slot);
                }

                tab.Panes.Remove(slot);
                tab.Panes.Insert(Math.Min(insertIndex + slotIndex, tab.Panes.Count), slot);
            }

            ApplyFixedRecentSubagentAssignments(sourcePane);
            StartAssignedFixedRecentSubagentSlots(tab, sourcePane);
        }
        else if (mode == ZellijSampleSubagentPanelsMode.AllActive)
        {
            ObserveSourcePaneTaskSnapshot(sourcePane, currentTaskFacts);
        }

        RequestRender("subagent panels changed");
        _statusText = mode switch
        {
            ZellijSampleSubagentPanelsMode.Off => $"Subagent Panels disabled for {sourcePane.Title}.",
            ZellijSampleSubagentPanelsMode.AllActive => $"Subagent Panels set to all active for {sourcePane.Title}.",
            _ => $"Subagent Panels set to fixed recent {count} for {sourcePane.Title}.",
        };
        UpdatePaneButtons(sourcePane);
        UpdatePaneToolbarDetail(tab, sourcePane);
        MarkShellStateDirty("subagent panels changed", ShellStateSaveUrgency.Immediate);
        return true;
    }

    private async Task<bool> CloseOwnedSubagentSlotsForSourcePaneAsync(ZellijSamplePane sourcePane, string operationName)
    {
        var slots = FindSubagentSlots(sourcePane).ToArray();
        if (slots.Length == 0)
        {
            sourcePane.SubagentPanelsFixedRecentCount = 0;
            sourcePane.SubagentPanelsMode = ZellijSampleSubagentPanelsMode.Off;
            AdvanceSubagentSourceGeneration(sourcePane);
            return true;
        }

        sourcePane.SubagentPanelsFixedRecentCount = 0;
        sourcePane.SubagentPanelsMode = ZellijSampleSubagentPanelsMode.Off;
        AdvanceSubagentSourceGeneration(sourcePane);
        if (!await CloseSubagentSlotsAsync(sourcePane, slots, operationName, explicitCleanupOverridesAllActiveRenewal: true).ConfigureAwait(true))
        {
            return false;
        }

        if (!await CloseSubagentSlotsAsync(
                sourcePane,
                FindUnexpectedSubagentSlotsForModeTransition(null, sourcePane, ZellijSampleSubagentPanelsMode.Off, 0),
                operationName,
                explicitCleanupOverridesAllActiveRenewal: true).ConfigureAwait(true))
        {
            return false;
        }

        return true;
    }

    private IReadOnlyList<ZellijSamplePane> FindUnexpectedSubagentSlotsForModeTransition(
        ZellijSampleTab? tab,
        ZellijSamplePane sourcePane,
        ZellijSampleSubagentPanelsMode mode,
        int count)
    {
        var slotSource = tab is null
            ? FindSubagentSlots(sourcePane)
            : tab.Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, sourcePane.Id, StringComparison.Ordinal));
        var slots = slotSource
            .OrderBy(pane => pane.SubagentSlotIndex ?? int.MaxValue)
            .ThenBy(pane => pane.Id, StringComparer.Ordinal)
            .ToArray();

        if (mode != ZellijSampleSubagentPanelsMode.FixedRecent)
        {
            return slots;
        }

        var retainedIndexes = new HashSet<int>();
        var unexpectedSlots = new List<ZellijSamplePane>();
        foreach (var slot in slots)
        {
            if (slot.SubagentSlotIndex is { } slotIndex
                && slotIndex >= 0
                && slotIndex < count
                && retainedIndexes.Add(slotIndex))
            {
                continue;
            }

            unexpectedSlots.Add(slot);
        }

        return unexpectedSlots;
    }

    private async Task<bool> CloseSubagentSlotsAsync(
        ZellijSamplePane sourcePane,
        IReadOnlyList<ZellijSamplePane> slots,
        string operationName,
        bool explicitCleanupOverridesAllActiveRenewal)
    {
        foreach (var slot in slots)
        {
            if (!TryFindPaneOwner(slot, out _))
            {
                continue;
            }

            var closePreparation = PrepareAllActiveSubagentSlotForExplicitClose(sourcePane, slot, explicitCleanupOverridesAllActiveRenewal);
            if (closePreparation.ShouldWaitForCleanupOpportunity)
            {
                await WaitForSubagentSlotCleanupOpportunityAsync(slot).ConfigureAwait(true);
            }

            if (TryFindPaneOwner(slot, out _))
            {
                if (!explicitCleanupOverridesAllActiveRenewal && IsRenewedActiveAllActiveSlot(sourcePane.Id, slot, closePreparation.Key))
                {
                    CancelAllActiveCloseIntent(closePreparation.Key);
                    continue;
                }

                _activeAllActiveSubagentKeys.Remove(closePreparation.Key);
                _terminalAllActiveSubagentKeys.Remove(closePreparation.Key);
                CancelAllActiveGraceTimer(closePreparation.Key);
                CancelAllActiveCloseIntent(closePreparation.Key);
                await ClosePaneAsync(slot).ConfigureAwait(true);
                ClearExplicitAllActiveCleanupIntentForSlot(slot.Id);
            }
            else
            {
                CancelAllActiveCloseIntent(closePreparation.Key);
                ClearExplicitAllActiveCleanupIntentForSlot(slot.Id);
            }

            if (TryFindPaneOwner(slot, out _))
            {
                _statusText = $"{operationName} blocked for {sourcePane.Title}; owned subagent slot {slot.Title} could not be closed.";
                return false;
            }
        }

        return true;
    }

    private (AllActiveSubagentKey Key, bool ShouldWaitForCleanupOpportunity) PrepareAllActiveSubagentSlotForExplicitClose(
        ZellijSamplePane sourcePane,
        ZellijSamplePane slot,
        bool explicitCleanupOverridesAllActiveRenewal)
    {
        var key = CreateAllActiveSubagentKey(sourcePane.Id, slot.SubagentSessionReference?.ParentSessionId, slot.SubagentSessionReference?.SourceMessageId, slot.SubagentSessionReference?.SourceToolCallId);
        var hasPendingAllActiveCloseIntent = _allActiveSubagentCloseIntentGenerations.ContainsKey(key);
        var shouldWaitForCleanupOpportunity = IsAllActiveSubagentSlotIdentity(sourcePane.Id, slot, key)
            && slot.IsOperationInProgress
            && (slot.OperationKind == ZellijSamplePaneOperationKind.Closing
                || explicitCleanupOverridesAllActiveRenewal
                || hasPendingAllActiveCloseIntent);
        _activeAllActiveSubagentKeys.Remove(key);
        _terminalAllActiveSubagentKeys.Remove(key);
        CancelAllActiveGraceTimer(key);
        if (shouldWaitForCleanupOpportunity)
        {
            BeginAllActiveCloseIntent(key, explicitCleanupOverridesAllActiveRenewal, explicitCleanupOverridesAllActiveRenewal ? slot.Id : null);
        }
        else
        {
            CancelAllActiveCloseIntent(key);
            ClearExplicitAllActiveCleanupIntentForSlot(slot.Id);
        }

        return (key, shouldWaitForCleanupOpportunity);
    }

    private async Task WaitForSubagentSlotCleanupOpportunityAsync(ZellijSamplePane slot)
    {
        while (TryFindPaneOwner(slot, out _) && slot.IsOperationInProgress)
        {
            var operationGeneration = slot.OperationGeneration;
            while (TryFindPaneOwner(slot, out _)
                && slot.IsOperationInProgress
                && slot.OperationGeneration == operationGeneration)
            {
                await Task.Delay(10).ConfigureAwait(true);
            }
        }
    }

    private static ZellijSamplePane CreateSubagentSlotPane(ZellijSampleTab tab, ZellijSamplePane sourcePane, int slotIndex)
    {
        return new ZellijSamplePane($"{sourcePane.Id}-subagent-slot-{slotIndex + 1}", $"Subagent {slotIndex + 1}")
        {
            SubagentSourcePaneId = sourcePane.Id,
            SubagentSlotIndex = slotIndex,
            WorkspaceOverrideReference = sourcePane.WorkspaceOverrideReference,
            WorkspaceOverride = sourcePane.WorkspaceOverride,
            PreferredModel = tab.WorkspaceDefaultModel,
        };
    }

    private void ObserveSourcePaneChildSessions(ZellijSamplePane sourcePane, IReadOnlyList<OpenCodeSessionReference> references)
    {
        sourcePane.LastKnownChildSessions = references.ToArray();
        if (sourcePane.SubagentPanelsMode != ZellijSampleSubagentPanelsMode.FixedRecent
            || sourcePane.SubagentPanelsFixedRecentCount <= 0
            || !TryFindPaneOwner(sourcePane, out var ownerTab))
        {
            return;
        }

        if (HydrateFixedRecentSubagentActivationRegistry(sourcePane, references))
        {
            ApplyFixedRecentSubagentAssignments(sourcePane);
            StartAssignedFixedRecentSubagentSlots(ownerTab, sourcePane);
            RequestRender("fixed-recent subagent child sessions changed");
            MarkShellStateDirty("fixed-recent subagent child sessions changed", ShellStateSaveUrgency.Immediate);
        }
    }

    private bool HydrateFixedRecentSubagentActivationRegistry(ZellijSamplePane sourcePane, IReadOnlyList<OpenCodeSessionReference> references)
    {
        var changed = false;
        foreach (var reference in references.Where(reference => IsDeterministicChildReference(sourcePane, reference)))
        {
            changed |= UpsertSubagentActivation(sourcePane, reference, activationOrdinal: null);
        }

        return changed;
    }

    private void StartAssignedFixedRecentSubagentSlots(ZellijSampleTab ownerTab, ZellijSamplePane sourcePane)
    {
        foreach (var slot in FindSubagentSlots(sourcePane).Where(slot => slot.SubagentSessionReference is not null && !slot.IsStarted && !slot.IsOperationInProgress))
        {
            _ = StartAddedPaneAsync(ownerTab, slot, _defaultStartupCts.Token);
        }
    }

    private void ObserveSourcePaneAllActiveChildSessions(ZellijSamplePane sourcePane, IReadOnlyList<OpenCodeSessionReference> references)
    {
        _ = references;
        ObserveSourcePaneTaskSnapshot(sourcePane, sourcePane.Control.SessionBoundTasks);
    }

    private void ObserveSourcePaneTaskSnapshot(ZellijSamplePane sourcePane, IReadOnlyList<OpenCodeSessionBoundTask> tasks)
    {
        ReconcileControlledSubagentNavigationPanesForSource(sourcePane);

        if (GetEffectiveSubagentPanelsMode(sourcePane) != ZellijSampleSubagentPanelsMode.AllActive
            || !TryFindPaneOwner(sourcePane, out _))
        {
            return;
        }

        var supportedTasks = tasks
            .Where(task => IsSupportedAllActiveTask(sourcePane, task))
            .ToArray();
        foreach (var task in supportedTasks)
        {
            if (task.IsActive)
            {
                ApplySourcePaneTaskStarted(sourcePane, task);
            }
            else if (task.IsFinished)
            {
                ApplySourcePaneTaskFinished(sourcePane, task);
            }
        }
    }

    private void ObserveSourcePaneTaskStarted(ZellijSamplePane sourcePane, OpenCodeSessionBoundTask task)
    {
        ReconcileControlledSubagentNavigationPanesForSource(sourcePane);
        ApplySourcePaneTaskStarted(sourcePane, task);
    }

    private void ApplySourcePaneTaskStarted(ZellijSamplePane sourcePane, OpenCodeSessionBoundTask task)
    {
        if (!TryFindPaneOwner(sourcePane, out var ownerTab))
        {
            return;
        }

        var mode = GetEffectiveSubagentPanelsMode(sourcePane);
        if (mode == ZellijSampleSubagentPanelsMode.FixedRecent)
        {
            if (sourcePane.SubagentPanelsFixedRecentCount <= 0 || !IsSupportedFixedRecentTask(sourcePane, task))
            {
                return;
            }

            var added = UpsertSubagentActivation(sourcePane, task);
            ApplyFixedRecentSubagentAssignments(sourcePane);
            if (added)
            {
                StartAssignedFixedRecentSubagentSlots(ownerTab, sourcePane);
            }

            RequestRender("fixed-recent subagent task started");
            MarkShellStateDirty("fixed-recent subagent task started", ShellStateSaveUrgency.Immediate);

            return;
        }

        if (mode != ZellijSampleSubagentPanelsMode.AllActive || !task.IsActive || !IsSupportedAllActiveTask(sourcePane, task))
        {
            return;
        }

        var key = CreateAllActiveSubagentKey(sourcePane, task);
        _activeAllActiveSubagentKeys.Add(key);
        _terminalAllActiveSubagentKeys.Remove(key);
        CancelAllActiveGraceTimer(key);
        CancelAllActiveCloseIntent(key);
        UpsertSubagentActivation(sourcePane, task);
        EnsureAllActiveSubagentPane(ownerTab, sourcePane, task);
    }

    private void ObserveSourcePaneTaskFinished(ZellijSamplePane sourcePane, OpenCodeSessionBoundTask task)
    {
        ReconcileControlledSubagentNavigationPanesForSource(sourcePane);
        ApplySourcePaneTaskFinished(sourcePane, task);
    }

    private void ApplySourcePaneTaskFinished(ZellijSamplePane sourcePane, OpenCodeSessionBoundTask task)
    {
        if (GetEffectiveSubagentPanelsMode(sourcePane) != ZellijSampleSubagentPanelsMode.AllActive
            || !task.IsFinished
            || !IsSupportedAllActiveTask(sourcePane, task)
            || !TryFindPaneOwner(sourcePane, out _))
        {
            return;
        }

        var key = CreateAllActiveSubagentKey(sourcePane, task);
        var slot = FindSubagentSlots(sourcePane).FirstOrDefault(slot => IsAllActiveSubagentSlotIdentity(sourcePane.Id, slot, key)
            && string.Equals(slot.SubagentSessionReference?.SessionId, task.ChildSession.SessionId, StringComparison.Ordinal));
        if (slot is null)
        {
            return;
        }

        _terminalAllActiveSubagentKeys.Add(key);
        if (IsAllActiveSubagentPaneActivelyBusy(slot))
        {
            ObserveAllActiveSubagentSlotActivity(slot);
            return;
        }
        _activeAllActiveSubagentKeys.Remove(key);
        StartAllActiveGraceTimer(sourcePane, task);
    }

    private bool HasAllActiveSubagentStateForSource(string sourcePaneId)
    {
        return _activeAllActiveSubagentKeys.Any(key => IsAllActiveSubagentKeyForSource(sourcePaneId, key))
            || _terminalAllActiveSubagentKeys.Any(key => IsAllActiveSubagentKeyForSource(sourcePaneId, key))
            || _allActiveSubagentGraceTimers.Keys.Any(key => IsAllActiveSubagentKeyForSource(sourcePaneId, key));
    }

    private void ObserveSourcePaneChildTaskLifecycles(ZellijSamplePane sourcePane, IReadOnlyList<OpenCodeChildTaskLifecycle> lifecycles)
    {
        ObserveSourcePaneTaskSnapshot(sourcePane, sourcePane.Control.SessionBoundTasks);
        if (GetEffectiveSubagentPanelsMode(sourcePane) != ZellijSampleSubagentPanelsMode.AllActive
            || sourcePane.LastKnownSessionState is OpenCodeSessionState.Uninitialized or OpenCodeSessionState.Initializing
                or OpenCodeSessionState.Faulted or OpenCodeSessionState.Disposed
            || string.IsNullOrWhiteSpace(sourcePane.Control.ActiveSessionId))
        {
            return;
        }

        // The control's current lifecycle notification is a snapshot, unlike individual
        // start signals. Native snapshots remove settled, archived-source invocations.
        // Retire only their shell slots; absence is not a successful task outcome.
        var present = lifecycles.Select(task => CreateAllActiveSubagentKey(sourcePane.Id,
            task.ParentSessionId, task.SourceMessageId, task.ToolCallId)).ToHashSet();
        foreach (var slot in FindSubagentSlots(sourcePane).ToArray())
        {
            var reference = slot.SubagentSessionReference;
            if (reference is null || reference.ParentSessionId != sourcePane.Control.ActiveSessionId) continue;
            var key = CreateAllActiveSubagentKey(sourcePane.Id, reference.ParentSessionId, reference.SourceMessageId, reference.SourceToolCallId);
            if (present.Contains(key)) continue;
            _terminalAllActiveSubagentKeys.Add(key);
            if (IsAllActiveSubagentPaneActivelyBusy(slot)) continue;
            _activeAllActiveSubagentKeys.Remove(key);
            StartAllActiveTerminalRetryGraceTimer(sourcePane, key);
        }
    }

    private bool HasActiveAllActiveTask(ZellijSamplePane sourcePane, ZellijSamplePane slot, IReadOnlyList<OpenCodeSessionBoundTask>? currentTaskFacts = null)
    {
        var key = CreateAllActiveSubagentKey(sourcePane.Id, slot.SubagentSessionReference?.ParentSessionId, slot.SubagentSessionReference?.SourceMessageId, slot.SubagentSessionReference?.SourceToolCallId);
        return _activeAllActiveSubagentKeys.Contains(key)
            || IsAllActiveSubagentPaneActivelyBusy(slot)
            || _allActiveSubagentGraceTimers.ContainsKey(key)
            || (currentTaskFacts is not null
                && currentTaskFacts.Any(task => task.IsActive
                    && IsSupportedAllActiveTask(sourcePane, task)
                    && key == CreateAllActiveSubagentKey(sourcePane, task)));
    }

    private void EnsureAllActiveSubagentPane(ZellijSampleTab tab, ZellijSamplePane sourcePane, OpenCodeSessionBoundTask task)
    {
        var key = CreateAllActiveSubagentKey(sourcePane, task);
        var existing = FindSubagentSlots(sourcePane)
            .FirstOrDefault(slot => CreateAllActiveSubagentKey(sourcePane.Id, slot.SubagentSessionReference?.ParentSessionId, slot.SubagentSessionReference?.SourceMessageId, slot.SubagentSessionReference?.SourceToolCallId) == key);
        if (existing is not null)
        {
            CancelAllActiveCloseIntent(key);
            AssignSubagentSlot(sourcePane, existing, task.ChildSession, sourcePane.SubagentActivationRegistry[CreateSubagentActivationKey(task)].ActivationOrdinal);
            ConfigureSubagentSlotControl(existing);
            if (!existing.IsStarted && !existing.IsOperationInProgress)
            {
                _ = StartAddedPaneAsync(tab, existing, _defaultStartupCts.Token);
                RequestRender("all-active subagent panel restarted");
                MarkShellStateDirty("all-active subagent panel restarted", ShellStateSaveUrgency.Immediate);
            }

            return;
        }

        var slotIndex = FindSubagentSlots(sourcePane).Select(slot => slot.SubagentSlotIndex ?? -1).DefaultIfEmpty(-1).Max() + 1;
        var slot = CreateSubagentSlotPane(tab, sourcePane, slotIndex);
        AssignSubagentSlot(sourcePane, slot, task.ChildSession, sourcePane.SubagentActivationRegistry[CreateSubagentActivationKey(task)].ActivationOrdinal);
        ConfigureSubagentSlotControl(slot);
        SubagentSlotCreatedForTesting?.Invoke(slot);
        WirePaneControl(slot);
        var insertIndex = tab.Panes.IndexOf(sourcePane) + 1;
        tab.Panes.Insert(Math.Min(insertIndex, tab.Panes.Count), slot);
        _ = StartAddedPaneAsync(tab, slot, _defaultStartupCts.Token);
        RequestRender("all-active subagent panel opened");
        MarkShellStateDirty("all-active subagent panel opened", ShellStateSaveUrgency.Immediate);
    }

    private bool UpsertSubagentActivation(ZellijSamplePane sourcePane, OpenCodeSessionBoundTask task)
    {
        return UpsertSubagentActivationCore(sourcePane, CreateSubagentActivationKey(task), task.ChildSession, activationOrdinal: null);
    }

    private void UpsertSubagentActivation(ZellijSamplePane sourcePane, OpenCodeSessionReference reference)
    {
        UpsertSubagentActivation(sourcePane, reference, activationOrdinal: null);
    }

    private bool UpsertSubagentActivation(ZellijSamplePane sourcePane, OpenCodeSessionReference reference, long? activationOrdinal)
    {
        if (!TryCreateSubagentActivationKey(reference, out var key))
        {
            return false;
        }

        return UpsertSubagentActivationCore(sourcePane, key, reference, activationOrdinal);
    }

    private bool UpsertSubagentActivationCore(
        ZellijSamplePane sourcePane,
        string candidateKey,
        OpenCodeSessionReference reference,
        long? activationOrdinal)
    {
        var matches = sourcePane.SubagentActivationRegistry
            .Where(pair => string.Equals(pair.Key, candidateKey, StringComparison.Ordinal)
                || string.Equals(pair.Value.Reference.SessionId, reference.SessionId, StringComparison.Ordinal))
            .ToArray();
        var targetKey = IsCanonicalSubagentActivationKey(candidateKey)
            ? candidateKey
            : matches.Select(static pair => pair.Key).FirstOrDefault(IsCanonicalSubagentActivationKey)
                ?? matches.Select(static pair => pair.Key).FirstOrDefault(IsStableSubagentActivationKey)
                ?? candidateKey;
        if (matches.Length == 0)
        {
            sourcePane.SubagentActivationRegistry[targetKey] = new ZellijSampleSubagentActivation(
                reference,
                activationOrdinal ?? _nextSubagentActivationOrdinal++);
            return true;
        }

        var selectedOrdinal = matches.Select(static pair => pair.Value.ActivationOrdinal)
            .Append(activationOrdinal ?? long.MaxValue)
            .Min();
        var mergedReference = matches
            .Select(static pair => pair.Value.Reference)
            .Append(reference)
            .Aggregate(MergeSubagentActivationReference);
        var changed = matches.Length != 1
            || !string.Equals(matches[0].Key, targetKey, StringComparison.Ordinal)
            || !Equals(matches[0].Value.Reference, mergedReference)
            || matches[0].Value.ActivationOrdinal != selectedOrdinal;
        foreach (var match in matches)
        {
            sourcePane.SubagentActivationRegistry.Remove(match.Key);
        }

        sourcePane.SubagentActivationRegistry[targetKey] = new ZellijSampleSubagentActivation(mergedReference, selectedOrdinal);
        return changed;
    }

    private static string CreateSubagentActivationKey(OpenCodeSessionBoundTask task)
    {
        return task.TaskKey.StableId;
    }

    private static bool TryCreateSubagentActivationKey(OpenCodeSessionReference reference, out string key)
    {
        key = string.Empty;
        if (string.IsNullOrWhiteSpace(reference.SessionId))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(reference.ParentSessionId)
            && !string.IsNullOrWhiteSpace(reference.SourceMessageId)
            && !string.IsNullOrWhiteSpace(reference.SourceToolCallId))
        {
            key = new OpenCodeSessionBoundTaskKey(
                reference.ParentSessionId.Trim(),
                reference.SourceMessageId.Trim(),
                reference.SourceToolCallId.Trim()).StableId;
            return true;
        }

        key = reference.SessionId.Trim();
        return true;
    }

    private static bool IsStableSubagentActivationKey(string key)
    {
        return IsCanonicalSubagentActivationKey(key)
            || OpenCodeSessionBoundTaskKey.TryParseLegacyStableId(key, out _);
    }

    private static bool IsCanonicalSubagentActivationKey(string key)
    {
        return OpenCodeSessionBoundTaskKey.TryParseStableId(key, out _);
    }

    private void StartAllActiveGraceTimer(ZellijSamplePane sourcePane, OpenCodeSessionBoundTask task)
    {
        var key = CreateAllActiveSubagentKey(sourcePane, task);
        StartAllActiveGraceTimer(sourcePane.Id, sourcePane.Control.ActiveSessionId ?? sourcePane.RestoredSessionId, task.ChildSession.SessionId, task.SourceMessageId, task.ToolCallId, key, CaptureSubagentSourceGeneration(sourcePane));
    }

    private void StartAllActiveTerminalRetryGraceTimer(ZellijSamplePane sourcePane, AllActiveSubagentKey key)
    {
        var slot = FindSubagentSlots(sourcePane)
            .FirstOrDefault(candidate => CreateAllActiveSubagentKey(sourcePane.Id, candidate.SubagentSessionReference?.ParentSessionId, candidate.SubagentSessionReference?.SourceMessageId, candidate.SubagentSessionReference?.SourceToolCallId) == key);
        if (slot?.SubagentSessionReference is null)
        {
            return;
        }

        StartAllActiveGraceTimer(sourcePane.Id, slot.SubagentSessionReference.ParentSessionId, slot.SubagentSessionReference.SessionId, slot.SubagentSessionReference.SourceMessageId ?? string.Empty, slot.SubagentSessionReference.SourceToolCallId ?? string.Empty, key, CaptureSubagentSourceGeneration(sourcePane));
    }

    private void StartAllActiveGraceTimer(string sourcePaneId, string? parentSessionId, string childSessionId, string sourceMessageId, string toolCallId, AllActiveSubagentKey key, long sourceGeneration)
    {
        if (_allActiveSubagentGraceTimers.ContainsKey(key))
        {
            return;
        }

        var cts = new CancellationTokenSource();
        _allActiveSubagentGraceTimers[key] = cts;
        _subagentGraceOperations[sourcePaneId] = _subagentGraceOperations.GetValueOrDefault(sourcePaneId) + 1;
        _ = CloseAllActiveSubagentPaneAfterGraceAsync(sourcePaneId, parentSessionId, childSessionId, sourceMessageId, toolCallId, key, sourceGeneration, cts);
    }

    private void ClearAllActiveSubagentStateForRetainedSlot(ZellijSamplePane sourcePane, ZellijSamplePane slot)
    {
        var key = CreateAllActiveSubagentKey(sourcePane.Id, slot.SubagentSessionReference?.ParentSessionId, slot.SubagentSessionReference?.SourceMessageId, slot.SubagentSessionReference?.SourceToolCallId);
        _activeAllActiveSubagentKeys.Remove(key);
        _terminalAllActiveSubagentKeys.Remove(key);
        CancelAllActiveGraceTimer(key);
    }

    private async Task CloseAllActiveSubagentPaneAfterGraceAsync(string sourcePaneId, string? parentSessionId, string childSessionId, string sourceMessageId, string toolCallId, AllActiveSubagentKey key, long sourceGeneration, CancellationTokenSource cts)
    {
        try
        {
            await AllActiveSubagentPanelGraceDelayForTesting(AllActiveSubagentPanelGracePeriod, cts.Token).ConfigureAwait(true);
            if (cts.IsCancellationRequested || !TryRemoveAllActiveGraceTimer(key, cts))
            {
                return;
            }

            if (_activeAllActiveSubagentKeys.Contains(key))
            {
                return;
            }

            if (!TryFindPaneById(sourcePaneId, out var sourcePane)
                || GetEffectiveSubagentPanelsMode(sourcePane) != ZellijSampleSubagentPanelsMode.AllActive
                || CaptureSubagentSourceGeneration(sourcePane) != sourceGeneration
                || (!string.IsNullOrWhiteSpace(parentSessionId)
                    && !string.Equals(sourcePane.Control.ActiveSessionId ?? sourcePane.RestoredSessionId, parentSessionId, StringComparison.Ordinal)))
            {
                return;
            }

            var slot = FindSubagentSlots(sourcePane)
                .FirstOrDefault(candidate => string.Equals(candidate.SubagentSessionReference?.SessionId, childSessionId, StringComparison.Ordinal)
                    && string.Equals(candidate.SubagentSessionReference?.ParentSessionId, parentSessionId, StringComparison.Ordinal)
                    && string.Equals(candidate.SubagentSessionReference?.SourceMessageId, sourceMessageId, StringComparison.Ordinal)
                    && string.Equals(candidate.SubagentSessionReference?.SourceToolCallId, toolCallId, StringComparison.Ordinal));
            if (slot is null)
            {
                return;
            }

            if (IsAllActiveSubagentPaneActivelyBusy(slot))
            {
                _activeAllActiveSubagentKeys.Add(key);
                return;
            }

            await CloseAllActiveSubagentSlotWithIntentAsync(sourcePane, slot, key).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            TryRemoveAllActiveGraceTimer(key, cts);
            cts.Dispose();
            var remaining = _subagentGraceOperations[sourcePaneId] - 1;
            if (remaining == 0)
            {
                _subagentGraceOperations.Remove(sourcePaneId);
                ReleaseRemovedSubagentSourceGeneration(sourcePaneId);
            }
            else
            {
                _subagentGraceOperations[sourcePaneId] = remaining;
            }
        }
    }

    private async Task CloseAllActiveSubagentSlotWithIntentAsync(ZellijSamplePane sourcePane, ZellijSamplePane slot, AllActiveSubagentKey key)
    {
        var sourcePaneId = sourcePane.Id;
        var closeIntentGeneration = BeginAllActiveCloseIntent(key);
        while (TryFindPaneOwner(slot, out _)
            && _allActiveSubagentCloseIntentGenerations.TryGetValue(key, out var currentGeneration)
            && currentGeneration == closeIntentGeneration)
        {
            if (slot.IsOperationInProgress)
            {
                if (slot.OperationKind == ZellijSamplePaneOperationKind.Closing)
                {
                    break;
                }

                await WaitForPaneOperationToSettleAsync(slot, key, closeIntentGeneration).ConfigureAwait(true);
                continue;
            }

            if (!ShouldCompleteAllActiveAutomaticClose(sourcePaneId, slot, key, closeIntentGeneration))
            {
                CancelAllActiveCloseIntent(key, closeIntentGeneration);
                break;
            }

            await ClosePaneAsync(
                slot,
                (_, currentPane) => ShouldCompleteAllActiveAutomaticClose(sourcePaneId, currentPane, key, closeIntentGeneration),
                (currentTab, currentPane) => RestartAllActiveSubagentSlotAfterCanceledClose(currentTab, currentPane, sourcePaneId, key, closeIntentGeneration)).ConfigureAwait(true);

            if (slot.IsOperationInProgress)
            {
                continue;
            }

            CancelAllActiveCloseIntent(key, closeIntentGeneration);
            break;
        }

        if (!TryFindPaneOwner(slot, out _))
        {
            _terminalAllActiveSubagentKeys.Remove(key);
            RequestRender("all-active subagent panel grace expired");
            MarkShellStateDirty("all-active subagent panel grace expired", ShellStateSaveUrgency.Immediate);
        }
    }

    private async Task WaitForPaneOperationToSettleAsync(ZellijSamplePane slot, AllActiveSubagentKey key, long closeIntentGeneration)
    {
        var operationGeneration = slot.OperationGeneration;
        while (TryFindPaneOwner(slot, out _)
            && slot.IsOperationInProgress
            && slot.OperationGeneration == operationGeneration
            && _allActiveSubagentCloseIntentGenerations.TryGetValue(key, out var currentGeneration)
            && currentGeneration == closeIntentGeneration)
        {
            await Task.Delay(10).ConfigureAwait(true);
        }
    }

    private long BeginAllActiveCloseIntent(AllActiveSubagentKey key, bool explicitCleanupIntent = false, string? explicitCleanupSlotId = null)
    {
        var generation = unchecked(++_nextAllActiveSubagentCloseIntentGeneration);
        _allActiveSubagentCloseIntentGenerations[key] = generation;
        if (explicitCleanupIntent)
        {
            _explicitAllActiveSubagentCleanupIntentGenerations[key] = generation;
            if (!string.IsNullOrWhiteSpace(explicitCleanupSlotId))
            {
                _explicitAllActiveSubagentSlotCleanupIntents[explicitCleanupSlotId] = new AllActiveSubagentSlotCleanupIntent(GetAllActiveSubagentSourcePaneIdFromKey(key), key, generation);
            }
        }
        else
        {
            _explicitAllActiveSubagentCleanupIntentGenerations.Remove(key);
        }

        return generation;
    }

    private bool ShouldCompleteAllActiveAutomaticClose(string sourcePaneId, ZellijSamplePane slot, AllActiveSubagentKey key, long closeIntentGeneration)
    {
        return _allActiveSubagentCloseIntentGenerations.TryGetValue(key, out var currentGeneration)
            && currentGeneration == closeIntentGeneration
            && IsCurrentAllActiveSubagentSlot(sourcePaneId, slot, key)
            && TryFindPaneById(sourcePaneId, out var sourcePane)
            && sourcePane.LastKnownSessionState is not (OpenCodeSessionState.Faulted or OpenCodeSessionState.Disposed)
            && _terminalAllActiveSubagentKeys.Contains(key)
            && !_activeAllActiveSubagentKeys.Contains(key)
            && !IsAllActiveSubagentPaneActivelyBusy(slot);
    }

    private bool IsRenewedActiveAllActiveSlot(string sourcePaneId, ZellijSamplePane slot, AllActiveSubagentKey key)
    {
        return _activeAllActiveSubagentKeys.Contains(key)
            && IsCurrentAllActiveSubagentSlot(sourcePaneId, slot, key);
    }

    private bool IsCurrentAllActiveSubagentSlot(string sourcePaneId, ZellijSamplePane slot, AllActiveSubagentKey key)
    {
        return TryFindPaneById(sourcePaneId, out var sourcePane)
            && GetEffectiveSubagentPanelsMode(sourcePane) == ZellijSampleSubagentPanelsMode.AllActive
            && IsAllActiveSubagentSlotIdentity(sourcePaneId, slot, key);
    }

    private static bool IsAllActiveSubagentSlotIdentity(string sourcePaneId, ZellijSamplePane slot, AllActiveSubagentKey key)
    {
        return string.Equals(slot.SubagentSourcePaneId, sourcePaneId, StringComparison.Ordinal)
            && CreateAllActiveSubagentKey(sourcePaneId, slot.SubagentSessionReference?.ParentSessionId, slot.SubagentSessionReference?.SourceMessageId, slot.SubagentSessionReference?.SourceToolCallId) == key;
    }

    private void ObserveAllActiveSubagentSlotActivity(ZellijSamplePane slot)
    {
        if (!slot.IsSubagentSlot
            || slot.SubagentSessionReference is null
            || string.IsNullOrWhiteSpace(slot.SubagentSourcePaneId)
            || !TryFindPaneById(slot.SubagentSourcePaneId, out var sourcePane)
            || GetEffectiveSubagentPanelsMode(sourcePane) != ZellijSampleSubagentPanelsMode.AllActive)
        {
            return;
        }

        var key = CreateAllActiveSubagentKey(sourcePane.Id, slot.SubagentSessionReference?.ParentSessionId, slot.SubagentSessionReference?.SourceMessageId, slot.SubagentSessionReference?.SourceToolCallId);
        if (IsAllActiveSubagentPaneActivelyBusy(slot))
        {
            _activeAllActiveSubagentKeys.Add(key);
            CancelAllActiveGraceTimer(key);
            CancelAllActiveCloseIntent(key);
            return;
        }

        if (!_activeAllActiveSubagentKeys.Remove(key)
            || !_terminalAllActiveSubagentKeys.Contains(key)
            || HasCurrentActiveAllActiveLifecycleForKey(sourcePane, key)
            || _allActiveSubagentGraceTimers.ContainsKey(key))
        {
            return;
        }

        StartAllActiveTerminalRetryGraceTimer(sourcePane, key);
    }

    private static bool IsAllActiveSubagentPaneActivelyBusy(ZellijSamplePane pane)
    {
        return pane.LastKnownSessionState == OpenCodeSessionState.WaitingForApproval
            || IsPaneRunningOrThinking(pane)
            || pane.HasPendingApprovalRequest
            || pane.HasPendingQuestionRequest;
    }

    private bool HasCurrentActiveAllActiveLifecycleForKey(ZellijSamplePane sourcePane, AllActiveSubagentKey key)
    {
        return sourcePane.Control.SessionBoundTasks.Any(task => task.IsActive
            && IsSupportedAllActiveTask(sourcePane, task)
            && key == CreateAllActiveSubagentKey(sourcePane, task));
    }

    private bool ShouldCompleteExplicitAllActiveCleanupClose(string sourcePaneId, ZellijSamplePane slot, AllActiveSubagentKey key, long closeIntentGeneration)
    {
        return _explicitAllActiveSubagentCleanupIntentGenerations.TryGetValue(key, out var currentGeneration)
            && currentGeneration == closeIntentGeneration
            && string.Equals(slot.SubagentSourcePaneId, sourcePaneId, StringComparison.Ordinal)
            && IsAllActiveSubagentSlotIdentity(sourcePaneId, slot, key);
    }

    private bool RestartAllActiveSubagentSlotAfterCanceledClose(ZellijSampleTab tab, ZellijSamplePane slot, string sourcePaneId, AllActiveSubagentKey key, long closeIntentGeneration)
    {
        if (TryCompleteExplicitAllActiveCleanupForSlot(tab, slot, sourcePaneId, key, closeIntentGeneration))
        {
            return true;
        }

        if (TryCompleteSupersedingAllActiveAutomaticClose(tab, slot, sourcePaneId, key, closeIntentGeneration))
        {
            return true;
        }

        CancelAllActiveCloseIntent(key, closeIntentGeneration);
        if (RestartRetainedFixedRecentSubagentSlotAfterCanceledAllActiveClose(tab, slot, sourcePaneId))
        {
            return true;
        }

        if (!IsRenewedActiveAllActiveSlot(sourcePaneId, slot, key))
        {
            return false;
        }

        ConfigureSubagentSlotControl(slot);
        _ = StartAddedPaneAsync(tab, slot, _defaultStartupCts.Token);
        RequestRender("all-active subagent panel stale close canceled");
        MarkShellStateDirty("all-active subagent panel stale close canceled", ShellStateSaveUrgency.Immediate);
        return false;
    }

    private bool RestartRetainedFixedRecentSubagentSlotAfterCanceledAllActiveClose(ZellijSampleTab tab, ZellijSamplePane slot, string sourcePaneId)
    {
        if (!TryFindPaneById(sourcePaneId, out var sourcePane)
            || sourcePane.SubagentPanelsMode != ZellijSampleSubagentPanelsMode.FixedRecent
            || sourcePane.SubagentPanelsFixedRecentCount <= 0
            || !string.Equals(slot.SubagentSourcePaneId, sourcePaneId, StringComparison.Ordinal)
            || slot.SubagentSlotIndex is not { } slotIndex
            || slotIndex < 0
            || slotIndex >= sourcePane.SubagentPanelsFixedRecentCount
            || !TryFindPaneOwner(slot, out var ownerTab)
            || !string.Equals(ownerTab.Id, tab.Id, StringComparison.Ordinal))
        {
            return false;
        }

        ApplyFixedRecentSubagentAssignments(sourcePane);
        if (slot.SubagentSessionReference is null)
        {
            return false;
        }

        StartAssignedFixedRecentSubagentSlots(tab, sourcePane);
        RequestRender("fixed-recent subagent panel stale close canceled");
        _statusText = $"Kept retained fixed-recent subagent pane {slot.Title} after an all-active stale close settled; restarting the assigned monitor pane.";
        MarkShellStateDirty($"fixed-recent retained subagent stale close canceled {slot.Id}", ShellStateSaveUrgency.Immediate);
        return true;
    }

    private bool TryCompleteExplicitAllActiveCleanupForSlot(ZellijSampleTab tab, ZellijSamplePane slot, string sourcePaneId, AllActiveSubagentKey key, long closeIntentGeneration)
    {
        if (!_explicitAllActiveSubagentSlotCleanupIntents.TryGetValue(slot.Id, out var intent)
            || !string.Equals(intent.SourcePaneId, sourcePaneId, StringComparison.Ordinal)
            || !string.Equals(slot.SubagentSourcePaneId, sourcePaneId, StringComparison.Ordinal))
        {
            return false;
        }

        var fallbackStackSelection = FindStackSelectionAfterRemoval(tab, slot.Id);
        tab.Panes.Remove(slot);
        ForgetRemovedPaneSubagentState(slot);
        ApplyStackSelection(tab, fallbackStackSelection);
        CancelAllActiveCloseIntent(key, closeIntentGeneration);
        CancelAllActiveCloseIntent(intent.Key, intent.Generation);
        ClearExplicitAllActiveCleanupIntentForSlot(slot.Id);
        RequestRender("all-active subagent panel explicit cleanup completed");
        _statusText = $"Closed stale all-active subagent pane {slot.Title} after explicit cleanup superseded a retained slot handoff.";
        MarkShellStateDirty($"all-active explicit cleanup completed {slot.Id}", ShellStateSaveUrgency.Immediate);
        return true;
    }

    private bool TryCompleteSupersedingAllActiveAutomaticClose(ZellijSampleTab tab, ZellijSamplePane slot, string sourcePaneId, AllActiveSubagentKey key, long supersededCloseIntentGeneration)
    {
        if (!_allActiveSubagentCloseIntentGenerations.TryGetValue(key, out var currentGeneration)
            || currentGeneration == supersededCloseIntentGeneration
            || (!ShouldCompleteAllActiveAutomaticClose(sourcePaneId, slot, key, currentGeneration)
                && !ShouldCompleteExplicitAllActiveCleanupClose(sourcePaneId, slot, key, currentGeneration)))
        {
            return false;
        }

        var fallbackStackSelection = FindStackSelectionAfterRemoval(tab, slot.Id);
        tab.Panes.Remove(slot);
        ForgetRemovedPaneSubagentState(slot);
        ApplyStackSelection(tab, fallbackStackSelection);
        CancelAllActiveCloseIntent(key, currentGeneration);
        RequestRender("all-active subagent panel superseded stale close completed");
        _statusText = $"Closed stale all-active subagent pane {slot.Title} after a newer missing snapshot superseded an older close.";
        MarkShellStateDirty($"all-active superseded stale close completed {slot.Id}", ShellStateSaveUrgency.Immediate);
        return true;
    }

    private void CancelAllActiveGraceTimer(AllActiveSubagentKey key)
    {
        if (!_allActiveSubagentGraceTimers.Remove(key, out var cts))
        {
            return;
        }

        cts.Cancel();
        // The callback owns disposal after the delay and any in-flight close have settled.
    }

    private bool TryRemoveAllActiveGraceTimer(AllActiveSubagentKey key, CancellationTokenSource cts)
    {
        if (!_allActiveSubagentGraceTimers.TryGetValue(key, out var current)
            || !ReferenceEquals(current, cts))
        {
            return false;
        }

        _allActiveSubagentGraceTimers.Remove(key);
        return true;
    }

    private void CancelAllActiveCloseIntent(AllActiveSubagentKey key)
    {
        _allActiveSubagentCloseIntentGenerations.Remove(key);
        _explicitAllActiveSubagentCleanupIntentGenerations.Remove(key);
        ClearExplicitAllActiveCleanupIntentsForKey(key);
    }

    private void CancelAllActiveCloseIntent(AllActiveSubagentKey key, long closeIntentGeneration)
    {
        if (_allActiveSubagentCloseIntentGenerations.TryGetValue(key, out var currentGeneration)
            && currentGeneration == closeIntentGeneration)
        {
            _allActiveSubagentCloseIntentGenerations.Remove(key);
            if (_explicitAllActiveSubagentCleanupIntentGenerations.TryGetValue(key, out var explicitGeneration)
                && explicitGeneration == closeIntentGeneration)
            {
                _explicitAllActiveSubagentCleanupIntentGenerations.Remove(key);
            }

            ClearExplicitAllActiveCleanupIntentsForKey(key, closeIntentGeneration);
        }
    }

    private void ClearExplicitAllActiveCleanupIntentForSlot(string slotId)
    {
        _explicitAllActiveSubagentSlotCleanupIntents.Remove(slotId);
    }

    private void ClearExplicitAllActiveCleanupIntentsForKey(AllActiveSubagentKey key, long? generation = null)
    {
        foreach (var intent in _explicitAllActiveSubagentSlotCleanupIntents.ToArray())
        {
            if (intent.Value.Key == key
                && (generation is null || intent.Value.Generation == generation.Value))
            {
                _explicitAllActiveSubagentSlotCleanupIntents.Remove(intent.Key);
            }
        }
    }

    private long AdvanceSubagentSourceGeneration(ZellijSamplePane sourcePane)
    {
        var next = CaptureSubagentSourceGeneration(sourcePane) + 1;
        _subagentSourceGenerations[sourcePane.Id] = next;
        return next;
    }

    private void ClearSourceConversationHistory(ZellijSamplePane sourcePane)
    {
        sourcePane.SubagentActivationRegistry.Clear();
        sourcePane.LastKnownChildSessions = Array.Empty<OpenCodeSessionReference>();
        ClearControlledSubagentNavigationPanesForSource(sourcePane);
        if (_subagentSourceGenerations.ContainsKey(sourcePane.Id))
        {
            AdvanceSubagentSourceGeneration(sourcePane);
        }

        _activeAllActiveSubagentKeys.RemoveWhere(key => IsAllActiveSubagentKeyForSource(sourcePane.Id, key));
        _terminalAllActiveSubagentKeys.RemoveWhere(key => IsAllActiveSubagentKeyForSource(sourcePane.Id, key));
        foreach (var key in _allActiveSubagentGraceTimers.Keys.Where(key => IsAllActiveSubagentKeyForSource(sourcePane.Id, key)).ToArray())
        {
            CancelAllActiveGraceTimer(key);
        }
    }

    private void ForgetRemovedPaneSubagentState(ZellijSamplePane pane)
    {
        if (pane.IsSubagentSlot && pane.SubagentSourcePaneId is { } sourceId)
        {
            var key = CreateAllActiveSubagentKey(sourceId, pane.SubagentSessionReference?.ParentSessionId, pane.SubagentSessionReference?.SourceMessageId, pane.SubagentSessionReference?.SourceToolCallId);
            _activeAllActiveSubagentKeys.Remove(key);
            _terminalAllActiveSubagentKeys.Remove(key);
            CancelAllActiveGraceTimer(key);
            CancelAllActiveCloseIntent(key);
        }
        ClearSourceConversationHistory(pane);
        foreach (var key in _allActiveSubagentCloseIntentGenerations.Keys.Where(key => IsAllActiveSubagentKeyForSource(pane.Id, key)).ToArray())
        {
            CancelAllActiveCloseIntent(key);
        }
        ClearExplicitAllActiveCleanupIntentForSlot(pane.Id);
        ReleaseRemovedSubagentSourceGeneration(pane.Id);
    }

    private void ReleaseRemovedSubagentSourceGeneration(string sourcePaneId)
    {
        if (!_subagentGraceOperations.ContainsKey(sourcePaneId)
            && (_closeAfterShutdown || !TryFindPaneById(sourcePaneId, out _)))
        {
            _subagentSourceGenerations.Remove(sourcePaneId);
        }
    }

    private long CaptureSubagentSourceGeneration(ZellijSamplePane sourcePane)
    {
        if (!_subagentSourceGenerations.TryGetValue(sourcePane.Id, out var generation))
        {
            generation = 1;
            _subagentSourceGenerations[sourcePane.Id] = generation;
        }

        return generation;
    }

    private static bool IsSupportedFixedRecentTask(ZellijSamplePane sourcePane, OpenCodeSessionBoundTask task)
    {
        return IsSupportedSubagentTask(sourcePane, task);
    }

    private static bool IsSupportedAllActiveTask(ZellijSamplePane sourcePane, OpenCodeSessionBoundTask task)
    {
        return IsSupportedSubagentTask(sourcePane, task);
    }

    private static bool IsSupportedSubagentTask(ZellijSamplePane sourcePane, OpenCodeSessionBoundTask task)
    {
        var parentSessionId = sourcePane.Control.ActiveSessionId ?? sourcePane.RestoredSessionId;
        return !string.IsNullOrWhiteSpace(task.ChildSession.SessionId)
            && !string.IsNullOrWhiteSpace(task.ParentSessionId)
            && !string.IsNullOrWhiteSpace(task.SourceMessageId)
            && !string.IsNullOrWhiteSpace(task.ToolCallId)
            && string.Equals(task.ParentSessionId, task.ChildSession.ParentSessionId, StringComparison.Ordinal)
            && string.Equals(task.SourceMessageId, task.ChildSession.SourceMessageId, StringComparison.Ordinal)
            && string.Equals(task.ToolCallId, task.ChildSession.SourceToolCallId, StringComparison.Ordinal)
            && string.Equals(task.ParentSessionId, parentSessionId, StringComparison.Ordinal)
            && !string.Equals(task.ChildSession.SessionId, task.ParentSessionId, StringComparison.Ordinal);
    }

    private static AllActiveSubagentKey CreateAllActiveSubagentKey(ZellijSamplePane sourcePane, OpenCodeSessionBoundTask task)
    {
        return CreateAllActiveSubagentKey(sourcePane.Id, task.ParentSessionId, task.SourceMessageId, task.ToolCallId);
    }

    private static AllActiveSubagentKey CreateAllActiveSubagentKey(
        string sourcePaneId,
        string? parentSessionId,
        string? sourceMessageId,
        string? toolCallId)
    {
        return new AllActiveSubagentKey(
            sourcePaneId,
            parentSessionId,
            sourceMessageId,
            toolCallId);
    }

    private static bool IsAllActiveSubagentKeyForSource(string sourcePaneId, AllActiveSubagentKey key)
    {
        return string.Equals(key.SourcePaneId, sourcePaneId, StringComparison.Ordinal);
    }

    private static string GetAllActiveSubagentSourcePaneIdFromKey(AllActiveSubagentKey key)
    {
        return key.SourcePaneId;
    }

    private readonly record struct AllActiveSubagentKey(
        string SourcePaneId,
        string? ParentSessionId,
        string? SourceMessageId,
        string? ToolCallId);

    private void ApplyFixedRecentSubagentAssignments(ZellijSamplePane sourcePane)
    {
        var slots = FindSubagentSlots(sourcePane).ToArray();
        if (slots.Length == 0)
        {
            return;
        }

        var assignments = sourcePane.SubagentActivationRegistry.Values
            .OrderByDescending(activation => activation.ActivationOrdinal)
            .Take(sourcePane.SubagentPanelsFixedRecentCount)
            .Select(activation => new SubagentSlotAssignmentSnapshot(activation.Reference, activation.ActivationOrdinal))
            .ToArray();
        for (var i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];
            var assigned = i < assignments.Length ? assignments[i] : null;
            if (assigned is null)
            {
                ClearSubagentSlot(slot);
            }
            else if (!SubagentSlotMatchesAssignment(slot, assigned))
            {
                AssignSubagentSlot(sourcePane, slot, assigned.Reference, assigned.ActivationOrdinal);
            }

            ConfigureSubagentSlotControl(slot);
        }
    }

    private sealed record SubagentSlotAssignmentSnapshot(OpenCodeSessionReference Reference, long ActivationOrdinal);

    private static OpenCodeSessionReference MergeSubagentActivationReference(OpenCodeSessionReference current, OpenCodeSessionReference next)
    {
        return current with
        {
            ParentSessionId = SelectRicherString(current.ParentSessionId, next.ParentSessionId),
            Title = SelectRicherString(current.Title, next.Title),
            Description = SelectRicherString(current.Description, next.Description),
            Agent = SelectRicherString(current.Agent, next.Agent),
            Model = next.Model ?? current.Model,
            SourceMessageId = SelectRicherString(current.SourceMessageId, next.SourceMessageId),
            SourceToolCallId = SelectRicherString(current.SourceToolCallId, next.SourceToolCallId),
        };
    }

    private static string? SelectRicherString(string? current, string? next)
    {
        return string.IsNullOrWhiteSpace(next) ? current : next;
    }

    private static bool SubagentSlotMatchesAssignment(ZellijSamplePane slot, SubagentSlotAssignmentSnapshot assignment)
    {
        return Equals(slot.SubagentSessionReference, assignment.Reference)
            && slot.SubagentActivationOrdinal == assignment.ActivationOrdinal
            && string.Equals(slot.RestoredSessionId, assignment.Reference.SessionId, StringComparison.Ordinal);
    }

    private IEnumerable<ZellijSamplePane> FindSubagentSlots(ZellijSamplePane sourcePane)
    {
        return _tabs.SelectMany(tab => tab.Panes)
            .Where(pane => string.Equals(pane.SubagentSourcePaneId, sourcePane.Id, StringComparison.Ordinal))
            .OrderBy(pane => pane.SubagentSlotIndex ?? int.MaxValue);
    }

    private static bool IsDeterministicChildReference(ZellijSamplePane sourcePane, OpenCodeSessionReference reference)
    {
        return !string.IsNullOrWhiteSpace(reference.SessionId)
            && (string.IsNullOrWhiteSpace(reference.ParentSessionId)
                || string.Equals(reference.ParentSessionId, sourcePane.Control.ActiveSessionId, StringComparison.Ordinal)
                || string.Equals(reference.ParentSessionId, sourcePane.RestoredSessionId, StringComparison.Ordinal));
    }

    private static void AssignSubagentSlot(ZellijSamplePane sourcePane, ZellijSamplePane slot, OpenCodeSessionReference reference, long activationOrdinal)
    {
        var previousRestoredSessionId = slot.RestoredSessionId;
        var startedSessionChanged = slot.IsStarted
            && !slot.IsOperationInProgress
            && !string.Equals(slot.RestoredSessionId, reference.SessionId, StringComparison.Ordinal);
        slot.SubagentSourcePaneId = sourcePane.Id;
        slot.SubagentSessionReference = reference;
        slot.SubagentActivationOrdinal = activationOrdinal;
        slot.RestoredSessionId = reference.SessionId;
        slot.SessionRunTarget = ToRunTargetState(reference);
        slot.RestoredSessionBinding = sourcePane.RestoredSessionBinding;
        if (startedSessionChanged)
        {
            slot.IsStarted = false;
            slot.StartupFailed = false;
            slot.StartupFailureKind = ZellijSampleStartupFailureKind.None;
        }

        if (slot.IsOperationInProgress
            && slot.OperationKind == ZellijSamplePaneOperationKind.Starting
            && !string.Equals(previousRestoredSessionId, reference.SessionId, StringComparison.Ordinal))
        {
            slot.PendingStartupReconfigure = true;
        }
    }

    private static void ClearSubagentSlot(ZellijSamplePane slot)
    {
        slot.SubagentSessionReference = null;
        slot.SubagentActivationOrdinal = null;
        slot.RestoredSessionId = null;
        slot.SessionRunTarget = null;
        slot.RestoredSessionBinding = null;
        slot.IsStarted = false;
        slot.StartupFailed = false;
        slot.StartupFailureKind = ZellijSampleStartupFailureKind.None;
        slot.Control.AllowMonitorChildSessionApprovalActions = false;
        slot.Control.InteractionMode = OpenCodeControlInteractionMode.Monitor;
    }

    private static void ConfigureSubagentSlotControl(ZellijSamplePane slot)
    {
        slot.Control.AllowMonitorChildSessionApprovalActions = slot.SubagentSessionReference is not null;
        slot.Control.InteractionMode = OpenCodeControlInteractionMode.Monitor;
        slot.Control.AllowUserInput = false;
        slot.Control.FeatureToggles = slot.Control.FeatureToggles with
        {
            ShowAgentPicker = false,
            ShowModelPicker = false,
            ShowVariantPicker = false,
            ShowSlashCommands = false,
            ShowRuntimeActions = false,
        };
    }

    internal ZellijSampleTab? AddWorkspace(string title, string workspacePath)
    {
        if (!TryNormalizeExistingWorkspacePath(workspacePath, out var normalizedWorkspacePath, out var pathError))
        {
            _statusText = pathError ?? string.Empty;
            return null;
        }

        return AddWorkspace(title, ZellijSampleWorkspaceReference.Local(normalizedWorkspacePath));
    }

    internal ZellijSampleTab? AddWorkspace(string title, ZellijSampleWorkspaceReference workspace)
    {
        if (TryBlockShutdownStarted("Add workspace"))
        {
            return null;
        }

        if (TryBlockAnyWorkspaceRemovalPending("Add workspace"))
        {
            return null;
        }

        if (!TryNormalizeWorkspaceTitle(title, null, out var normalizedTitle, out var titleError))
        {
            _statusText = titleError ?? string.Empty;
            return null;
        }

        if (!TryNormalizeWorkspaceReference(workspace, out var workspaceReference, out var pathWarning))
        {
            _statusText = pathWarning ?? string.Empty;
            return null;
        }

        var ordinal = _nextWorkspaceOrdinal++;
        var id = $"tab-dynamic-{ordinal}";
        var catalogState = GetCatalogState(workspaceReference);
        var workspaceDefault = catalogState.Catalog.HasRows
            ? ResolveCatalogBackedSelection(catalogState.Catalog, GetPrimaryWorkspace()?.WorkspaceDefaultModel, out _)
            : null;
        var pane = new ZellijSamplePane($"{id}-1", "Operator")
        {
            PreferredModel = workspaceDefault,
        };
        var tab = new ZellijSampleTab(id, normalizedTitle, workspaceReference, new[] { pane })
        {
            SelectedLayoutName = _layoutDocument.SwapLayouts.FirstOrDefault()?.Name,
            WorkspaceDefaultModel = workspaceDefault,
        };
        WirePaneControl(pane);

        _tabs.Add(tab);
        _activeTabIndex = _tabs.Count - 1;
        RequestRender("workspace added");
        _statusText = FormatStatusWithWorkspaceWarning($"Added workspace {tab.Title}; starting initial pane...", pathWarning);
        MarkShellStateDirty("workspace added", ShellStateSaveUrgency.Immediate);
        _ = StartAddedPaneAsync(tab, pane, _defaultStartupCts.Token);
        return tab;
    }

    internal bool RenameWorkspace(string workspaceId, string title)
    {
        if (TryBlockShutdownStarted("Rename"))
        {
            return false;
        }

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
        RequestRender("workspace renamed");
        _statusText = $"Renamed workspace {previousTitle} to {tab.Title}. Pane titles and runtime sessions were not renamed.";
        MarkShellStateDirty("workspace renamed");
        return true;
    }

    internal bool ChangeWorkspacePath(string workspaceId, string workspacePath)
    {
        if (!TryNormalizeExistingWorkspacePath(workspacePath, out var normalizedWorkspacePath, out var errorMessage))
        {
            _statusText = errorMessage ?? string.Empty;
            return false;
        }

        return ChangeWorkspace(workspaceId, ZellijSampleWorkspaceReference.Local(normalizedWorkspacePath));
    }

    internal bool ChangeWorkspace(string workspaceId, ZellijSampleWorkspaceReference workspace)
    {
        if (!CanChangeWorkspace(workspaceId, workspace, out _, out _, out _))
        {
            return false;
        }

        _ = ChangeWorkspaceAsync(workspaceId, workspace, _defaultStartupCts.Token);
        return true;
    }

    internal async Task<bool> ChangeWorkspaceAsync(string workspaceId, ZellijSampleWorkspaceReference workspace, CancellationToken cancellationToken = default)
    {
        if (!CanChangeWorkspace(workspaceId, workspace, out var tab, out var normalizedWorkspace, out var pathWarning))
        {
            return false;
        }

        var workspaceChangeGeneration = unchecked(tab.WorkspaceChangeGeneration + 1);
        tab.WorkspaceChangeGeneration = workspaceChangeGeneration;
        tab.Workspace = normalizedWorkspace;

        bool IsCurrentWorkspaceChange()
        {
            return _tabs.Contains(tab)
                && tab.WorkspaceChangeGeneration == workspaceChangeGeneration
                && !IsWorkspaceRemovalPending(tab)
                && WorkspaceReferencesEqual(tab.Workspace, normalizedWorkspace);
        }

        var retargetResult = await RetargetWorkspaceModelDefaultsAsync(tab, normalizedWorkspace, workspaceChangeGeneration, IsCurrentWorkspaceChange, cancellationToken).ConfigureAwait(true);
        if (retargetResult != WorkspaceModelRetargetResult.Applied)
        {
            if (retargetResult == WorkspaceModelRetargetResult.StaleWorkspace && IsCurrentWorkspaceChange())
            {
                _statusText = "Workspace path change skipped because the workspace was removed or retargeted again before the model catalog finished loading.";
            }

            return false;
        }

        if (!IsCurrentWorkspaceChange())
        {
            return false;
        }

        RequestRender("workspace path changed");
        _statusText = FormatStatusWithWorkspaceWarning($"Workspace path for {tab.Title} updated. Started panes keep their current workspace until an empty pane is switched or restarted.", pathWarning);
        MarkShellStateDirty("workspace path changed");
        return true;
    }

    private bool CanChangeWorkspace(
        string workspaceId,
        ZellijSampleWorkspaceReference workspace,
        out ZellijSampleTab tab,
        out ZellijSampleWorkspaceReference normalizedWorkspace,
        out string? pathWarning)
    {
        if (TryBlockShutdownStarted("Workspace path change"))
        {
            tab = null!;
            normalizedWorkspace = default!;
            pathWarning = null;
            return false;
        }

        tab = FindTabByIdOrDefault(workspaceId)!;
        if (tab is null)
        {
            _statusText = "Workspace path change blocked because the workspace is no longer open.";
            normalizedWorkspace = default!;
            pathWarning = null;
            return false;
        }

        if (TryBlockWorkspaceRemovalPending(tab, "Workspace path change"))
        {
            normalizedWorkspace = default!;
            pathWarning = null;
            return false;
        }

        if (!TryNormalizeWorkspaceReference(workspace, out var normalizedCandidate, out var warningCandidate))
        {
            _statusText = warningCandidate ?? string.Empty;
            normalizedWorkspace = default!;
            pathWarning = warningCandidate;
            return false;
        }

        normalizedWorkspace = normalizedCandidate;
        pathWarning = warningCandidate;
        return true;
    }

    internal Task<bool> RemoveWorkspaceAsync(string workspaceId)
    {
        return RemoveWorkspaceAsync(workspaceId, CancellationToken.None);
    }

    private async Task<bool> RemoveWorkspaceAsync(string workspaceId, CancellationToken cancellationToken)
    {
        if (TryBlockShutdownStarted("Remove workspace"))
        {
            return false;
        }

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
                RequestRender("workspace removal blocked");
                _statusText = "Remove blocked because at least one workspace is required.";
                return false;
            }

            if (tab.Panes.Any(pane => pane.IsOperationInProgress))
            {
                RequestRender("workspace removal blocked");
                _statusText = $"Remove blocked for {tab.Title}; a pane operation is in progress.";
                return false;
            }

            var paneSnapshot = tab.Panes.ToArray();
            var titleSnapshot = tab.Title;
            var workspacePathSnapshot = tab.WorkspacePath;
            var startedPanes = tab.Panes.Where(pane => pane.IsStarted).ToArray();
            var removalGeneration = unchecked(tab.RemovalGeneration + 1);
            tab.RemovalGeneration = removalGeneration;
            _workspacesPendingRemoval.Add(tab.Id);
            var shutdownOperations = startedPanes
                .Select(pane => new PaneOperationSnapshot(pane.Id, TryBeginPaneOperation(pane, ZellijSamplePaneOperationKind.WorkspaceRemoval, out var operationGeneration) ? operationGeneration : -1))
                .Where(operation => operation.OperationGeneration >= 0)
                .ToArray();
            if (shutdownOperations.Length != startedPanes.Length)
            {
                foreach (var operation in shutdownOperations)
                {
                    EndPaneOperation(operation.PaneId, operation.OperationGeneration);
                }

                _workspacesPendingRemoval.Remove(tab.Id);
                RequestRender("workspace removal blocked");
                _statusText = $"Remove blocked for {tab.Title}; a pane operation started while removal was being prepared.";
                return false;
            }

            _statusText = $"Removing {tab.Title}; shutting down {startedPanes.Length} started pane(s).";
            RequestRender("workspace removal pending");
            var failures = await ShutdownPanesWithBoundedConcurrencyAsync(shutdownOperations, ZellijSamplePaneOperationKind.WorkspaceRemoval, cancellationToken).ConfigureAwait(true);

            if (failures.Count > 0)
            {
                _workspacesPendingRemoval.Remove(tab.Id);
                ClearPaneOperations(shutdownOperations);
                RequestRender("workspace removal failed");
                _statusText = $"Failed to remove {tab.Title}: shutdown failed and the workspace was kept. No archive, delete, or runtime kill was performed. {failures[0].InnerException?.Message ?? failures[0].Message}";
                return false;
            }

            ClearPaneOperations(shutdownOperations);

            if (tab.RemovalGeneration != removalGeneration)
            {
                _workspacesPendingRemoval.Remove(tab.Id);
                RequestRender("workspace removal stale");
                _statusText = $"Remove blocked for {tab.Title}; a newer workspace removal operation superseded this completion.";
                return false;
            }

            if (HasWorkspaceChangedDuringRemoval(tab, paneSnapshot, titleSnapshot, workspacePathSnapshot, startedPanes))
            {
                _workspacesPendingRemoval.Remove(tab.Id);
                RequestRender("workspace removal blocked");
                _statusText = $"Remove blocked for {tab.Title}; the workspace changed while shutdown was pending, so it was kept.";
                return false;
            }

            var tabIndex = _tabs.IndexOf(tab);
            if (tabIndex < 0)
            {
                _workspacesPendingRemoval.Remove(tab.Id);
                RequestRender("workspace removal blocked");
                _statusText = "Remove blocked because the workspace is no longer open.";
                return false;
            }

            if (_tabs.Count == 1)
            {
                _workspacesPendingRemoval.Remove(tab.Id);
                RequestRender("workspace removal blocked");
                _statusText = "Remove blocked because at least one workspace is required.";
                return false;
            }

            var removedTitle = tab.Title;
            var activeTab = _activeTabIndex >= 0 && _activeTabIndex < _tabs.Count ? _tabs[_activeTabIndex] : null;
            var removedPrimaryWorkspace = IsPrimaryWorkspace(tab);
            _tabs.RemoveAt(tabIndex);
            foreach (var pane in paneSnapshot)
            {
                ForgetRemovedPaneSubagentState(pane);
            }
            if (removedPrimaryWorkspace)
            {
                _primaryWorkspaceId = _tabs[Math.Min(tabIndex, _tabs.Count - 1)].Id;
            }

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
            RequestRender("workspace removed");
            _statusText = $"Removed workspace {removedTitle} after shutting down {startedPanes.Length} started pane(s). No archive, delete, or runtime kill was performed.";
            MarkShellStateDirty("workspace removed", ShellStateSaveUrgency.Immediate);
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

            // Repeated task snapshots can enqueue this same slot before the first
            // yielded startup runs. Do not reset or fail an already-started owner.
            if (pane.IsStarted || pane.IsOperationInProgress)
            {
                return;
            }

            var paneStarted = await StartPaneAsync(pane, cancellationToken, allowCatalogRefresh: false, showFailureDialog: true).ConfigureAwait(true);
            if (!_tabs.Contains(tab) || !tab.Panes.Contains(pane))
            {
                StaleHydrationDropCountForTesting++;
                return;
            }

            if (paneStarted)
            {
                _statusText = FormatStatusWithWorkspaceWarning(
                    $"Added and started {pane.Title} in {tab.Title} with workspace '{pane.AppliedWorkspacePath}'.",
                    TryGetWorkspaceSuccessWarning(pane.AppliedWorkspace ?? GetEffectiveWorkspaceReference(tab, pane)));
            }
            else if (pane.StartupFailed)
            {
                var startupStatus = _statusText;
                _statusText = HasRuntimeStartupFailed(pane)
                    ? $"Added {pane.Title} to {tab.Title}, but startup failed. {startupStatus} Restart the app or use a host-level runtime reset before trying built-in sidecar startup again."
                    : HasExternalRuntimeStartupFailed(pane)
                    ? $"Added {pane.Title} to {tab.Title}, but external server startup failed. {startupStatus} Check the external OpenCode server endpoint/path, then try startup again."
                    : $"Added {pane.Title} to {tab.Title}, but startup is blocked. {startupStatus}";
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _statusText = $"Canceled startup for {pane.Title} during sample host shutdown.";
        }
        catch (Exception ex)
        {
            pane.IsStarted = false;
            MarkPaneRuntimeStartupFailed(pane, ex);
            pane.IsOperationInProgress = false;
            UpdatePaneButtons(pane);
            _statusText = HasRuntimeStartupFailed(pane)
                ? $"Added {pane.Title} to {tab.Title}, but startup failed. {ex.Message} Restart the app or use a host-level runtime reset before trying built-in sidecar startup again."
                : $"Added {pane.Title} to {tab.Title}, but external server startup failed. {ex.Message} Check the external OpenCode server endpoint/path, then try startup again.";
            await ShowPaneStartupFailureAsync(pane).ConfigureAwait(true);
        }
    }

    internal void ToggleWorkspaceHeaderPlacement()
    {
        if (TryBlockShutdownStarted("Workspace header placement change"))
        {
            return;
        }

        _workspaceHeadersOnLeft = !_workspaceHeadersOnLeft;
        ApplyWorkspaceHeaderPlacement();
        RequestRender("workspace header placement changed");
        MarkShellStateDirty("workspace header placement changed");
    }

    internal Task ClosePaneAsync(string paneId)
    {
        return ClosePaneAsync(FindPane(paneId));
    }

    internal Task<bool> ChangePaneWorkspaceAsync(string paneId, string workspacePath)
    {
        return ChangePaneWorkspaceAsync(FindPane(paneId), workspacePath);
    }

    internal bool RenamePane(string paneId, string? title)
    {
        var pane = FindPane(paneId);
        if (!TryFindPaneOwner(pane, out var ownerTab))
        {
            _statusText = $"Pane rename for {pane.Title} blocked because the pane is no longer open.";
            return false;
        }

        if (TryBlockShutdownStarted($"Pane rename for {pane.Title}"))
        {
            UpdatePaneToolbarDetail(ownerTab, pane);
            return false;
        }

        if (TryBlockWorkspaceRemovalPending(ownerTab, $"Pane rename for {pane.Title}"))
        {
            UpdatePaneToolbarDetail(ownerTab, pane);
            return false;
        }

        var normalizedTitle = NormalizePaneTitleOverride(title);
        if (string.Equals(pane.CustomTitleOverride, normalizedTitle, StringComparison.Ordinal))
        {
            return true;
        }

        pane.CustomTitleOverride = normalizedTitle;
        ConfigurePaneForDisplay(pane);
        UpdatePaneToolbarDetail(ownerTab, pane);
        RequestRender(string.IsNullOrWhiteSpace(normalizedTitle) ? "pane title override cleared" : "pane renamed");
        _statusText = string.IsNullOrWhiteSpace(normalizedTitle)
            ? $"Cleared custom title for {pane.Title}; automatic/default naming is active."
            : $"Renamed pane {pane.Title} to {normalizedTitle}.";
        MarkShellStateDirty("pane title override changed");
        return true;
    }

    internal async Task ShutdownStartedPanesAsync(CancellationToken cancellationToken)
    {
        var panesToShutdown = _tabs
            .SelectMany(tab => tab.Panes)
            .Where(pane => pane.IsStarted || pane.IsOperationInProgress)
            .ToArray();

        var operations = panesToShutdown
            .Select(pane => new PaneOperationSnapshot(pane.Id, BeginPaneOperation(pane, ZellijSamplePaneOperationKind.Shutdown)))
            .ToArray();
        var failures = await ShutdownPanesWithBoundedConcurrencyAsync(operations, ZellijSamplePaneOperationKind.Shutdown, cancellationToken).ConfigureAwait(true);
        foreach (var operation in operations)
        {
            if (TryFindPaneById(operation.PaneId, out var pane)
                && pane.OperationGeneration == operation.OperationGeneration)
            {
                pane.IsOperationInProgress = false;
                pane.OperationKind = ZellijSamplePaneOperationKind.None;
                UpdatePaneButtons(pane);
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
            RowSpacing = 0,
            ColumnSpacing = 0,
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

        var busyPanes = _tabs
            .SelectMany(tab => tab.Panes)
            .Where(IsPaneBusyForConservativeClose)
            .Select(pane => pane.Title)
            .ToArray();
        if (busyPanes.Length > 0)
        {
            _statusText = $"Close blocked while pane work is in progress: {string.Join(", ", busyPanes)}.";
            await ShowModalMessageAsync(new ZellijSampleModalMessage(
                "Zellij SampleHost close blocked",
                $"Close is blocked while pane work is in progress: {string.Join(", ", busyPanes)}. Wait for the pane operation to finish before closing.")).ConfigureAwait(true);
            return;
        }

        _shutdownStarted = true;
        if (!_suppressShellStateSave && !await TrySaveConfiguredShellStateAsync().ConfigureAwait(true))
        {
            _shutdownStarted = false;
            return;
        }

        _renderHydrationCts?.Cancel();
        _defaultStartupCts.Cancel();
        _statusText = "Shutting down started or pending sample panes...";
        try
        {
            await ShutdownStartedPanesAsync(CancellationToken.None).ConfigureAwait(true);
            _statusText = "Closed sample host after shutting down started or pending panes.";
        }
        catch (Exception ex)
        {
            _statusText = $"Sample host close cleanup failed: {ex.Message}";
            _shutdownStarted = false;
            RequestRender("close cleanup failed");
            await ShowModalMessageAsync(new ZellijSampleModalMessage(
                "Zellij SampleHost close cleanup failed",
                $"The shell state was saved, but pane shutdown failed and the window was kept open. No force close, archive, delete, or runtime kill was performed. {ex.Message}")).ConfigureAwait(true);
            return;
        }

        _closeAfterShutdown = true;
        Close();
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

            var startupCatalogTask = EnsureStartupModelCatalogAsync(forceRefresh: false, _defaultStartupCts.Token);
            await StartSeededPanesAsync(_defaultStartupCts.Token, startupCatalogTask).ConfigureAwait(true);
        }
        catch (OperationCanceledException) when (_defaultStartupCts.IsCancellationRequested)
        {
            _statusText = "Default pane startup canceled during sample host shutdown.";
        }
    }

#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
    private async void OnDiagnosticsKeyDown(object? sender, KeyEventArgs e)
    {
        if (!IsDiagnosticsHotkey(e))
        {
            return;
        }

        _diagnostics.Increment("hotkey.keydown.observed");
        _diagnostics.Increment("hotkey.keydown.matched");
        e.Handled = true;
        var now = Stopwatch.GetTimestamp();
        var last = Interlocked.Read(ref _diagnosticsLastCaptureTimestamp);
        if (last != 0 && Stopwatch.GetElapsedTime(last, now) < TimeSpan.FromMilliseconds(750))
        {
            _diagnostics.Increment("hotkey.capture.repeat-suppressed");
            return;
        }

        Interlocked.Exchange(ref _diagnosticsLastCaptureTimestamp, now);
        if (Interlocked.Exchange(ref _diagnosticsCaptureInFlight, 1) != 0)
        {
            _diagnostics.Increment("hotkey.capture.reentrant-suppressed");
            return;
        }

        _diagnostics.Increment("hotkey.keydown.handled");
        var captureStart = Stopwatch.GetTimestamp();
        try
        {
            var snapshot = CaptureDiagnosticsSnapshot();
            var report = await Task.Run(() => ZellijSampleDiagnosticsReportFormatter.Format(snapshot)).ConfigureAwait(true);
            if (DiagnosticsClipboardTextSetterForTesting is { } setter)
            {
                await setter(report, CancellationToken.None).ConfigureAwait(true);
            }
            else if (Clipboard is not null)
            {
                await Clipboard.SetTextAsync(report).ConfigureAwait(true);
            }
            else
            {
                _statusText = "Diagnostics capture could not access the clipboard; no file fallback was written.";
                _diagnostics.Increment("hotkey.capture.clipboard-unavailable");
                return;
            }

            _diagnostics.Increment("hotkey.capture.succeeded");
            _statusText = "Copied sanitized SampleHost diagnostics to the clipboard.";
        }
        catch
        {
            _diagnostics.Increment("hotkey.capture.failed");
            _statusText = "Diagnostics capture failed; details were omitted and no file fallback was written.";
        }
        finally
        {
            _diagnostics.RecordDuration("hotkey.capture", "clipboard", Stopwatch.GetElapsedTime(captureStart), slowThresholdMs: 16);
            Interlocked.Exchange(ref _diagnosticsCaptureInFlight, 0);
        }
    }

    private static bool IsDiagnosticsHotkey(KeyEventArgs e)
    {
        return e.Key == Key.D
            && e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift);
    }

    private ZellijSampleDiagnosticsSnapshot CaptureDiagnosticsSnapshot()
    {
        if (!this.Dispatcher.CheckAccess())
        {
            return this.Dispatcher.InvokeAsync(CaptureDiagnosticsSnapshot).GetAwaiter().GetResult();
        }

        var captureStart = Stopwatch.GetTimestamp();
        _diagnostics.Increment("snapshot.capture.started");
        try
        {
            var allPanes = _tabs.SelectMany(static tab => tab.Panes).ToArray();
            var activeTab = ActiveTab;
            var visiblePaneIds = CurrentArrangement?.VisiblePanes
                .Select(static assignment => assignment.Pane.Id)
                .ToHashSet(StringComparer.Ordinal) ?? new HashSet<string>(StringComparer.Ordinal);
            var mountedPaneIds = _mountedPaneControls.Keys.ToHashSet(StringComparer.Ordinal);
            var sourceById = allPanes.ToDictionary(static pane => pane.Id, StringComparer.Ordinal);
            var sessionStates = CountBy(allPanes, static pane => pane.LastKnownSessionState.ToString());
            var operationKinds = CountBy(allPanes.Where(static pane => pane.IsOperationInProgress), static pane => pane.OperationKind.ToString());
            var visiblePanes = activeTab.Panes.Count(pane => visiblePaneIds.Contains(pane.Id));
            var paneInventory = new ZellijSampleDiagnosticsPaneInventory(
                TotalPanes: allPanes.Length,
                ActiveTabPanes: activeTab.Panes.Count,
                InactiveTabPanes: allPanes.Length - activeTab.Panes.Count,
                VisiblePanes: visiblePanes,
                HiddenPanes: Math.Max(0, activeTab.Panes.Count - visiblePanes),
                MountedPanes: mountedPaneIds.Count,
                UnmountedPanes: Math.Max(0, allPanes.Length - mountedPaneIds.Count),
                StartedPanes: allPanes.Count(static pane => pane.IsStarted),
                StartedHiddenPanes: allPanes.Count(pane => pane.IsStarted && activeTab.Panes.Contains(pane) && !visiblePaneIds.Contains(pane.Id)),
                StartedInactiveWorkspacePanes: _tabs.Where(tab => !ReferenceEquals(tab, activeTab)).SelectMany(static tab => tab.Panes).Count(static pane => pane.IsStarted),
                PendingOperationPanes: allPanes.Count(static pane => pane.IsOperationInProgress),
                StartupFailedPanes: allPanes.Count(static pane => pane.StartupFailed),
                SessionStates: sessionStates,
                OperationKinds: operationKinds);

            var transientSlots = allPanes
                .Where(pane => pane.IsSubagentSlot
                    && !string.IsNullOrWhiteSpace(pane.SubagentSourcePaneId)
                    && sourceById.TryGetValue(pane.SubagentSourcePaneId, out var source)
                    && source.SubagentPanelsMode == ZellijSampleSubagentPanelsMode.AllActive)
                .ToArray();
            var orphanTransientSlots = allPanes.Count(pane => pane.IsSubagentSlot
                && !string.IsNullOrWhiteSpace(pane.SubagentSourcePaneId)
                && !sourceById.ContainsKey(pane.SubagentSourcePaneId));
            var staleTransientSlots = allPanes.Count(pane => pane.IsSubagentSlot
                && !string.IsNullOrWhiteSpace(pane.SubagentSourcePaneId)
                && sourceById.TryGetValue(pane.SubagentSourcePaneId, out var source)
                && source.SubagentPanelsMode != ZellijSampleSubagentPanelsMode.AllActive);
            var transientBySource = transientSlots
                .GroupBy(static pane => pane.SubagentSourcePaneId!, StringComparer.Ordinal)
                .OrderByDescending(static group => group.Count())
                .ThenBy(static group => group.Key, StringComparer.Ordinal)
                .Select(group => new ZellijSampleDiagnosticsTokenCount(_diagnostics.Tokenize("pane", group.Key), group.Count()))
                .ToArray();
            var allActive = new ZellijSampleDiagnosticsAllActiveState(
                TransientSlotCount: transientSlots.Length,
                OrphanTransientSlotCount: orphanTransientSlots,
                StaleTransientSlotCount: staleTransientSlots,
                ActiveKeyCount: _activeAllActiveSubagentKeys.Count,
                TerminalKeyCount: _terminalAllActiveSubagentKeys.Count,
                GraceTimerCount: _allActiveSubagentGraceTimers.Count,
                CloseIntentCount: _allActiveSubagentCloseIntentGenerations.Count,
                ExplicitCleanupIntentCount: _explicitAllActiveSubagentCleanupIntentGenerations.Count + _explicitAllActiveSubagentSlotCleanupIntents.Count,
                TransientSlotsBySource: transientBySource);

            var subagentSources = allPanes
                .Where(pane => !pane.IsSubagentSlot
                    && (pane.SubagentPanelsMode != ZellijSampleSubagentPanelsMode.Off
                        || pane.SubagentActivationRegistry.Count > 0
                        || pane.LastKnownChildSessions.Count > 0
                        || allPanes.Any(candidate => string.Equals(candidate.SubagentSourcePaneId, pane.Id, StringComparison.Ordinal))))
                .OrderBy(static pane => pane.Id, StringComparer.Ordinal)
                .Select(pane => new ZellijSampleDiagnosticsSubagentSourceState(
                    SourcePaneToken: _diagnostics.Tokenize("pane", pane.Id),
                    Mode: pane.SubagentPanelsMode.ToString(),
                    ActivationRegistryCount: pane.SubagentActivationRegistry.Count,
                    LastKnownChildSessionCount: pane.LastKnownChildSessions.Count,
                    SourceGeneration: _subagentSourceGenerations.GetValueOrDefault(pane.Id),
                    FixedRecentSlotCount: allPanes.Count(candidate => candidate.IsSubagentSlot && string.Equals(candidate.SubagentSourcePaneId, pane.Id, StringComparison.Ordinal) && pane.SubagentPanelsMode == ZellijSampleSubagentPanelsMode.FixedRecent),
                    AllActiveSlotCount: allPanes.Count(candidate => candidate.IsSubagentSlot && string.Equals(candidate.SubagentSourcePaneId, pane.Id, StringComparison.Ordinal) && pane.SubagentPanelsMode == ZellijSampleSubagentPanelsMode.AllActive),
                    MonitorChildCount: allPanes.Count(candidate => string.Equals(candidate.SubagentSourcePaneId, pane.Id, StringComparison.Ordinal) || string.Equals(candidate.ControlledSubagentSourcePaneId, pane.Id, StringComparison.Ordinal))))
                .ToArray();
            var liveEventSummaries = allPanes
                .Select(static pane => pane.Control)
                .Distinct()
                .Select(static control => control.ExportLiveEventDiagnosticSummary())
                .Where(static summary => summary.HasObservations)
                .ToArray();
            var liveEvents = new ZellijSampleDiagnosticsLiveEventState(
                ControlObservationSources: liveEventSummaries.Length,
                MaxLogicalByteCount: liveEventSummaries.Select(static summary => summary.MaxLogicalByteCount).DefaultIfEmpty().Max(),
                MaxPhysicalLineByteCount: liveEventSummaries.Select(static summary => summary.MaxPhysicalLineByteCount).DefaultIfEmpty().Max(),
                EventTypes: CombineDiagnosticPresence(liveEventSummaries, static summary => summary.EventTypes),
                AcquisitionModes: CombineDiagnosticPresence(liveEventSummaries, static summary => summary.AcquisitionModes),
                Outcomes: CombineDiagnosticPresence(liveEventSummaries, static summary => summary.Outcomes),
                TerminalClassifications: CombineDiagnosticPresence(liveEventSummaries, static summary => summary.TerminalClassifications));

            var snapshot = new ZellijSampleDiagnosticsSnapshot(
                Schema: "opencodeavalonia-zellij-samplehost-live-diagnostics.v1",
                CaptureUtc: DateTimeOffset.UtcNow,
                StartedUtc: _diagnostics.StartedUtc,
                Uptime: _diagnostics.Uptime,
                PaneInventory: paneInventory,
                AllActive: allActive,
                SubagentSources: subagentSources,
                LiveEvents: liveEvents,
                Recorder: _diagnostics.CaptureRecorderSnapshot(),
                Process: CaptureProcessSnapshot(),
                OmittedSections:
                [
                    "runtime subscriber fanout polling and watchdog internals unavailable through sample local observation",
                    "raw prompts transcripts draft text payloads paths provider identifiers status text errors and ids intentionally omitted",
                ]);
            _diagnostics.Increment("snapshot.capture.succeeded");
            return snapshot;
        }
        finally
        {
            _diagnostics.RecordDuration("snapshot.capture", "ui-thread", Stopwatch.GetElapsedTime(captureStart), slowThresholdMs: 16);
        }
    }

    private static IReadOnlyDictionary<string, int> CountBy<T>(IEnumerable<T> values, Func<T, string> keySelector)
    {
        return values
            .GroupBy(value => ZellijSampleLiveDiagnosticsRecorder.NormalizeLabel(keySelector(value)), StringComparer.Ordinal)
            .ToDictionary(static group => group.Key, static group => group.Count(), StringComparer.Ordinal);
    }

    private static IReadOnlyList<string> CombineDiagnosticPresence<T>(
        IEnumerable<T> summaries,
        Func<T, IReadOnlyList<string>> selector)
    {
        return summaries
            .SelectMany(summary => selector(summary))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(static value => value, StringComparer.Ordinal)
            .ToArray();
    }

    private static ZellijSampleDiagnosticsProcessSnapshot CaptureProcessSnapshot()
    {
        using var process = Process.GetCurrentProcess();
        return new ZellijSampleDiagnosticsProcessSnapshot(
            ManagedMemoryBytes: GC.GetTotalMemory(forceFullCollection: false),
            Gen0Collections: GC.CollectionCount(0),
            Gen1Collections: GC.CollectionCount(1),
            Gen2Collections: GC.CollectionCount(2),
            ThreadCount: process.Threads.Count,
            ProcessUptime: DateTimeOffset.Now - new DateTimeOffset(process.StartTime));
    }
#endif

    private async Task ShowModalMessageAsync(ZellijSampleModalMessage message)
    {
        if (ModalDialogForTesting is { } showForTesting)
        {
            await showForTesting(this, message).ConfigureAwait(true);
            return;
        }

        if (!IsVisible)
        {
            return;
        }

        var dialog = new Window
        {
            Title = message.Title,
            Width = 620,
            Height = string.IsNullOrWhiteSpace(message.Details) ? 260 : 360,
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
        var copyDetailsButton = new Button
        {
            Content = "Copy Details",
            HorizontalAlignment = HorizontalAlignment.Right,
            MinWidth = 116,
            IsVisible = !string.IsNullOrWhiteSpace(message.Details),
        };
        AutomationProperties.SetName(copyDetailsButton, "Copy dialog details");

        var closeButton = new Button
        {
            Content = "OK",
            HorizontalAlignment = HorizontalAlignment.Right,
            MinWidth = 84,
        };
        AutomationProperties.SetName(closeButton, "Close dialog");
        var buttonRow = CreateDialogButtonRow(copyDetailsButton, closeButton);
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
                buttonRow,
            },
        };
        if (!string.IsNullOrWhiteSpace(message.Details))
        {
            panel.Children.Insert(2, new TextBox
            {
                Text = message.Details,
                IsReadOnly = true,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                MinHeight = 120,
                MaxHeight = 160,
            });
        }

        copyDetailsButton.Click += async (_, _) =>
        {
            if (dialog.Clipboard is not null && !string.IsNullOrWhiteSpace(message.Details))
            {
                await dialog.Clipboard.SetTextAsync(message.Details).ConfigureAwait(true);
            }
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

        var placementButton = new Button { Content = "⇄", Height = WorkspaceChromeControlHeight, MinHeight = WorkspaceChromeControlHeight, MinWidth = WorkspaceChromeIconTarget, Width = WorkspaceChromeIconTarget, Padding = new Thickness(0) };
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
            Height = WorkspaceChromeControlHeight,
            Margin = new Thickness(0, 1),
            VerticalAlignment = VerticalAlignment.Center,
            Focusable = false,
            Children =
            {
                placementButton,
                _addPaneButton,
                _layoutSelector,
            },
        }.Also(panel =>
        {
            panel.Classes.Add("zellijWorkspaceControls");
            AutomationProperties.SetName(panel, "Workspace header controls");
        });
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

    private void RequestRender(string reason, FocusRestoreTarget? focusedTarget = null, bool preserveStatus = false)
    {
        if (!this.Dispatcher.CheckAccess())
        {
            this.Dispatcher.Post(() => RequestRender(reason, focusedTarget, preserveStatus));
            return;
        }

#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
        _diagnostics.Increment("render.request.total");
        _diagnostics.IncrementCategory("render.request.reason", ZellijSampleLiveDiagnosticsRecorder.CanonicalizeReason(reason));
        if (_pendingRenderRequest is not null)
        {
            _diagnostics.Increment("render.request.pending-overwrite");
        }
#endif
        var generation = unchecked(++_renderGeneration);
        var resolvedFocusedTarget = focusedTarget ?? CaptureFocusedRestoreTarget();
        var previousHydrationCts = _renderHydrationCts;
        var previousHydrationTask = _renderHydrationTask;
        _renderHydrationCts = null;
        _pendingRenderRequest = new PendingRenderRequest(generation, reason, resolvedFocusedTarget, preserveStatus);
        previousHydrationCts?.Cancel();
        if (previousHydrationCts is not null)
        {
            _ = DisposeCancellationTokenSourceAfterCompletionAsync(previousHydrationCts, previousHydrationTask);
        }

        _ = RunPendingRenderRequestsAsync();
    }

    private async Task RunPendingRenderRequestsAsync()
    {
        if (_renderSchedulerRunning)
        {
            return;
        }

        _renderSchedulerRunning = true;
        try
        {
            while (_pendingRenderRequest is { } request)
            {
                _pendingRenderRequest = null;
                var hydrationCts = new CancellationTokenSource();
                IReadOnlyList<RenderHydrationItem> hydrationItems;
                try
                {
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
                    var placeholderStart = Stopwatch.GetTimestamp();
#endif
                    hydrationItems = await CommitRenderPlaceholdersAsync(request.Generation, request.Reason, hydrationCts.Token, request.FocusedTarget, request.PreserveStatus);
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
                    _diagnostics.Increment("render.placeholder.commit.total");
                    _diagnostics.Add("render.placeholder.item.total", hydrationItems.Count);
                    _diagnostics.RecordDuration("render.placeholder", ZellijSampleLiveDiagnosticsRecorder.CanonicalizeReason(request.Reason), Stopwatch.GetElapsedTime(placeholderStart), hydrationItems.Count, slowThresholdMs: 16);
#endif
                }
                catch
                {
                    hydrationCts.Dispose();
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
                    _diagnostics.Increment("render.placeholder.commit.failed");
#endif
                    throw;
                }

                if (request.Generation != _renderGeneration || hydrationCts.IsCancellationRequested)
                {
                    hydrationCts.Dispose();
                    continue;
                }

                _renderHydrationCts = hydrationCts;
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
                _diagnostics.Increment("render.hydration.started");
                _diagnostics.Add("render.hydration.item.total", hydrationItems.Count);
#endif
                _renderHydrationTask = HydrateRenderAsync(request.Generation, request.Reason, hydrationItems, hydrationCts.Token);
            }
        }
        finally
        {
            _renderSchedulerRunning = false;
        }
    }

    private async Task DisposeCancellationTokenSourceAfterCompletionAsync(CancellationTokenSource cancellationTokenSource, Task task)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch
        {
            // The render task itself remains the observable validation surface; this cleanup path only owns CTS disposal.
        }
        finally
        {
            cancellationTokenSource.Dispose();
            Interlocked.Increment(ref _renderHydrationCancellationDisposalCount);
        }
    }

    private async Task<IReadOnlyList<RenderHydrationItem>> CommitRenderPlaceholdersAsync(long generation, string reason, CancellationToken cancellationToken, FocusRestoreTarget? focusedTarget, bool preserveStatus)
    {
        focusedTarget ??= CaptureFocusedRestoreTarget();
        _lastRenderFocusRestoreTarget = focusedTarget;
        _rendering = true;
        try
        {
            _paneActivityBadges.Clear();
            _panePlaceholderStatusBlocks.Clear();
            var headerInputs = _tabs.Select(tab => new WorkspaceHeaderInputs(tab.Id, tab.Title, tab.WorkspaceIconId,
                NormalizeWorkspaceReference(tab.Workspace).DisplayLabel, IsWorkspaceRemovalPending(tab), ReferenceEquals(tab, ActiveTab), _workspaceHeadersOnLeft)).ToArray();
            if (!_workspaceHeaderInputs.SequenceEqual(headerInputs))
            {
                _workspaceSelectButtons.Clear();
                _tabButtons.Children.Clear();
                _tabButtons.Orientation = _workspaceHeadersOnLeft ? Orientation.Vertical : Orientation.Horizontal;
                for (var index = 0; index < _tabs.Count; index++)
                {
                    _tabButtons.Children.Add(BuildWorkspaceHeaderItem(index));
                }

                _tabButtons.Children.Add(CreateAddWorkspaceButton());
                _workspaceHeaderInputs = headerInputs;
            }

            foreach (var tab in _tabs)
            {
                RefreshWorkspaceUnreadChrome(tab);
            }

            var activeRemovalPending = IsWorkspaceRemovalPending(ActiveTab);
            var paneDescriptors = ActiveTab.Panes.Select(pane => pane.ToDescriptor()).ToArray();
            RefreshLayoutSelectorOptions(paneDescriptors);
            _addPaneButton.IsEnabled = !activeRemovalPending;
            _layoutSelector.IsEnabled = !activeRemovalPending;

            CurrentArrangement = ArrangeTab(ActiveTab, paneDescriptors);
            var previousLayoutName = ActiveTab.SelectedLayoutName;
            var previousStackSelections = CreateStackSelectionFingerprint(ActiveTab);
            if (ShouldSyncSelectedLayout(CurrentArrangement, paneDescriptors))
            {
                ActiveTab.SelectedLayoutName = CurrentArrangement.LayoutName;
            }

            PruneStackSelections(ActiveTab, CurrentArrangement.Root);
            if (!string.Equals(previousLayoutName, ActiveTab.SelectedLayoutName, StringComparison.Ordinal)
                || !string.Equals(previousStackSelections, CreateStackSelectionFingerprint(ActiveTab), StringComparison.Ordinal))
            {
                MarkShellStateDirty("render repaired persisted layout state");
            }
            SetLayoutSelectorSelection(ActiveTab.SelectedLayoutName);

            var paneSlotAssignments = GetPaneSlotAssignments(ActiveTab, CurrentArrangement.Root);
            var visiblePaneIds = paneSlotAssignments
                .Select(assignment => assignment.Pane.Id)
                .ToHashSet(StringComparer.Ordinal);
            var layoutFingerprint = CreateLayoutFingerprint(CurrentArrangement.Root);
            var canCommitStableLayout = CanCommitStablePaneGridLayout(CurrentArrangement.Root, paneSlotAssignments);
            var canRefreshExistingSlots = string.Equals(_paneGridLayoutFingerprint, layoutFingerprint, StringComparison.Ordinal)
                                          && CanRefreshExistingPaneSlots(CurrentArrangement.Root);
            var willRebuildPaneGrid = !canCommitStableLayout && !canRefreshExistingSlots;
            var controlsToDrain = GetControlsThatWillDetach(paneSlotAssignments, visiblePaneIds, willRebuildPaneGrid);
            await Task.WhenAll(controlsToDrain.Select(control => control.DrainPresentationAsync()));
            cancellationToken.ThrowIfCancellationRequested();
            if (generation != _renderGeneration)
            {
                return Array.Empty<RenderHydrationItem>();
            }

            DetachMountedPaneControlsExcept(visiblePaneIds);
            PrunePaneSlotHostsExcept(visiblePaneIds);
            if (canRefreshExistingSlots && TryRefreshExistingPaneSlots(CurrentArrangement.Root, paneSlotAssignments))
            {
                // The current layout owns these slots; only a changed stack selection replaces content.
            }
            else if (TryCommitStablePaneGridLayout(CurrentArrangement.Root, paneSlotAssignments))
            {
                _paneGridLayoutFingerprint = layoutFingerprint;
            }
            else
            {
                _paneGrid.Children.Clear();
                _paneGrid.RowDefinitions.Clear();
                _paneGrid.ColumnDefinitions.Clear();
                BuildResolvedNode(CurrentArrangement.Root, _paneGrid);
                _paneGridLayoutFingerprint = layoutFingerprint;
            }

            RefreshRenderedPaneActivityChrome();

            if (!preserveStatus)
            {
                var pendingPanes = ActiveTab.Panes.Where(pane => HasPendingWorkspaceChange(ActiveTab, pane)).Select(pane => pane.Title).ToArray();
                var pendingText = pendingPanes.Length == 0 ? string.Empty : $" Workspace changes pending for empty-session retargeting: {string.Join(", ", pendingPanes)}.";
                var removalText = activeRemovalPending ? " Workspace removal is pending; workspace actions are temporarily disabled." : string.Empty;
                var renderStatus = $"Tab '{ActiveTab.Title}' uses layout '{CurrentArrangement.LayoutName}'. Visible panes: {CurrentArrangement.VisiblePanes.Count}. Hidden panes: {CurrentArrangement.HiddenPanes.Count}. Constructor-seeded and added panes start automatically; failed built-in startups require app restart or a host-level runtime reset before another attempt.{pendingText}{removalText}";
                _statusText = string.IsNullOrWhiteSpace(_shellStateSaveSuppressedWarning)
                    ? renderStatus
                    : $"{_shellStateSaveSuppressedWarning} {renderStatus}";
            }
            PlaceholderCommittedRenderGenerationForTesting = generation;
            RestoreFocus(focusedTarget);
            RenderPlaceholderCommitGateForTesting?.Invoke(new RenderPlaceholderCommitContext(generation, reason));
            return paneSlotAssignments
                .Where(assignment => !ShouldKeepPanePlaceholder(FindPane(assignment.Pane.Id))
                    && !ReferenceEquals(_paneSlotHosts[assignment.Pane.Id].Child, FindPane(assignment.Pane.Id).Control))
                .Select(assignment => new RenderHydrationItem(assignment.Pane.Id, assignment, cancellationToken))
                .ToArray();
        }
        finally
        {
            _rendering = false;
        }
    }

    private ZellijArrangedLayout ArrangeTab(ZellijSampleTab tab)
    {
        return ArrangeTab(tab, tab.Panes.Select(pane => pane.ToDescriptor()).ToArray());
    }

    private ZellijArrangedLayout ArrangeTab(ZellijSampleTab tab, IReadOnlyList<ZellijPaneDescriptor> paneDescriptors)
    {
        return ZellijLayoutEngine.Arrange(
            _layoutDocument,
            tab.SelectedLayoutName,
            paneDescriptors);
    }

    private static IReadOnlyList<ZellijPaneAssignment> GetPaneSlotAssignments(ZellijSampleTab tab, ZellijResolvedNode root)
    {
        var assignments = new List<ZellijPaneAssignment>();
        AppendPaneSlotAssignments(tab, root, assignments);
        return assignments;
    }

    private static void AppendPaneSlotAssignments(ZellijSampleTab tab, ZellijResolvedNode node, List<ZellijPaneAssignment> assignments)
    {
        if (node.Assignment is not null)
        {
            assignments.Add(node.Assignment);
            return;
        }

        if (node.Children.Count == 0)
        {
            return;
        }

        if (node.IsStacked)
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
                AppendPaneSlotAssignments(tab, keyedChildren[0].Node, assignments);
                return;
            }

            var selectedPaneId = ResolveSelectedStackPaneId(tab, node.StackGroupId!, keyedChildren.Select(child => child.Assignment!).ToArray());
            var selectedChild = keyedChildren.FirstOrDefault(child => string.Equals(child.Assignment!.Pane.Id, selectedPaneId, StringComparison.Ordinal)) ?? keyedChildren[0];
            AppendPaneSlotAssignments(tab, selectedChild.Node, assignments);
            return;
        }

        foreach (var child in node.Children)
        {
            AppendPaneSlotAssignments(tab, child, assignments);
        }
    }

    private Control BuildWorkspaceHeaderItem(int tabIndex)
    {
        var tab = _tabs[tabIndex];
        var tabId = tab.Id;
        var isActive = string.Equals(ActiveTab.Id, tabId, StringComparison.Ordinal);
        var removalPending = IsWorkspaceRemovalPending(tab);
        var icon = ZellijWorkspaceIconCatalog.Resolve(tab.WorkspaceIconId);
        var titleText = new TextBlock
        {
            Text = tab.Title,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = _workspaceHeadersOnLeft ? WorkspaceLeftTitleMaxWidth : 180,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var tabContent = CreateWorkspaceTabContent(tab, icon, titleText);

        var selectButton = new Button
        {
            Content = tabContent,
            FontWeight = FontWeight.Normal,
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

        var contextMenu = CreateWorkspaceContextMenu(tab);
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
        AutomationProperties.SetName(selectButton, $"Select workspace {tab.Title}");
        _workspaceSelectButtons[tabId] = selectButton;
        RefreshWorkspaceUnreadChrome(tab);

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
            Padding = new Thickness(2, 0),
            Focusable = false,
            Child = itemContent,
        };
        item.ContextMenu = CreateWorkspaceContextMenu(tab);
        item.PointerPressed += (_, e) =>
        {
            if (removalPending
                || !e.GetCurrentPoint(item).Properties.IsLeftButtonPressed
                || HasVisualAncestor<Button>(e.Source)
                || IsPointerInCloseTarget(e, item, removeButton))
            {
                return;
            }

            SelectTabById(tabId, new FocusRestoreTarget(FocusRestoreTargetKind.WorkspaceSelect, tabId, null));
            this.Dispatcher.Post(() => FocusWorkspaceSelectById(tabId));
            e.Handled = true;
        };
        item.AddHandler(InputElement.ContextRequestedEvent, (_, e) =>
        {
            if (HasVisualAncestor<HoldToCloseButton>(e.Source)
                || IsContextRequestInCloseTarget(e, item, removeButton))
            {
                e.Handled = true;
            }
        }, RoutingStrategies.Tunnel);
        item.Classes.Add("zellijWorkspaceRow");
        item.Classes.Add("zellijWorkspaceTab");
        item.Classes.Add(_workspaceHeadersOnLeft ? "zellijWorkspaceVerticalTab" : "zellijWorkspaceHorizontalTab");
        item.Classes.Add(isActive ? "zellijWorkspaceTabActive" : "zellijWorkspaceTabInactive");
        if (isActive)
        {
            item.Classes.Add("zellijChromeActive");
            item.SetValue(Panel.ZIndexProperty, 1);
        }

        AutomationProperties.SetName(item, $"Workspace header item {tab.Title}");
        ToolTip.SetTip(item, tab.Title);
        return item;
    }

    private Control CreateWorkspaceTabContent(ZellijSampleTab tab, ZellijWorkspaceIconDefinition icon, TextBlock titleText)
    {
        var containsUnread = WorkspaceHasUnreadOperatorInput(tab);
        if (icon.Geometry is null && !containsUnread)
        {
            return titleText;
        }

        var content = new StackPanel
        {
            Focusable = false,
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
        };

        if (icon.Geometry is not null)
        {
            var iconControl = new PathIcon
            {
                Data = icon.Geometry,
                Width = 14,
                Height = 14,
                Focusable = false,
                IsHitTestVisible = false,
                VerticalAlignment = VerticalAlignment.Center,
            };
            iconControl.Classes.Add("zellijWorkspaceIcon");
            AutomationProperties.SetName(iconControl, $"{icon.AccessibilityLabel} for {tab.Title}");
            content.Children.Add(iconControl);
        }

        if (containsUnread)
        {
            content.Children.Add(CreateWorkspaceUnreadDot(tab));
        }

        content.Children.Add(titleText);
        return content;
    }

    private static Border CreateWorkspaceUnreadDot(ZellijSampleTab tab)
    {
        var unreadDot = new Border
        {
            Width = WorkspaceUnreadDotSize,
            Height = WorkspaceUnreadDotSize,
            CornerRadius = new CornerRadius(999),
            Focusable = false,
            IsHitTestVisible = false,
            VerticalAlignment = VerticalAlignment.Center,
        };
        unreadDot.Classes.Add("zellijUnreadDot");
        AutomationProperties.SetName(unreadDot, $"Unread operator input in {tab.Title}");
        AutomationProperties.SetHelpText(unreadDot, "Contains unread operator input pane.");
        ToolTip.SetTip(unreadDot, "Contains unread operator input pane");
        return unreadDot;
    }

    // UI thread required. Unread changes affect one header, never pane layout or hydration.
    private void RefreshWorkspaceUnreadChrome(ZellijSampleTab tab)
    {
        if (!_workspaceSelectButtons.TryGetValue(tab.Id, out var selectButton))
        {
            return; // A structural render will build this workspace's current state.
        }

        var containsUnread = WorkspaceHasUnreadOperatorInput(tab);
        if (selectButton.Content is StackPanel content)
        {
            var unreadDot = content.Children.OfType<Border>().FirstOrDefault(child => child.Classes.Contains("zellijUnreadDot"));
            if (containsUnread && unreadDot is null)
            {
                content.Children.Insert(content.Children.Count - 1, CreateWorkspaceUnreadDot(tab));
            }
            else if (!containsUnread && unreadDot is not null)
            {
                content.Children.Remove(unreadDot);
                if (content.Children.Count == 1)
                {
                    var titleText = content.Children[0];
                    content.Children.Remove(titleText);
                    selectButton.Content = titleText;
                }
            }
        }
        else if (containsUnread && selectButton.Content is TextBlock titleText)
        {
            selectButton.Content = null;
            selectButton.Content = CreateWorkspaceTabContent(tab, ZellijWorkspaceIconCatalog.Resolve(tab.WorkspaceIconId), titleText);
        }

        var workspaceLabel = NormalizeWorkspaceReference(tab.Workspace).DisplayLabel;
        var defaultDescription = DescribeWorkspaceModelDefault(tab);
        AutomationProperties.SetHelpText(selectButton, $"Workspace target: {workspaceLabel}. Workspace default for future panes: {defaultDescription}. Active pane current model is separate.{(containsUnread ? " Contains unread operator input pane." : string.Empty)}");
        ToolTip.SetTip(selectButton, containsUnread
            ? $"{tab.Title}\n{workspaceLabel}\nWorkspace default for future panes: {defaultDescription}\nContains unread operator input pane"
            : $"{tab.Title}\n{workspaceLabel}\nWorkspace default for future panes: {defaultDescription}");
    }

    private static bool WorkspaceHasUnreadOperatorInput(ZellijSampleTab tab)
    {
        return tab.Panes.Any(static pane => pane.HasUnreadOperatorInput);
    }

    private static bool HasVisualAncestor<T>(object? source)
        where T : Visual
    {
        return source is Visual visual
            && (visual is T || visual.GetVisualAncestors().OfType<T>().Any());
    }

    private static bool IsPointerInCloseTarget(PointerEventArgs e, Visual relativeTo, Control closeButton)
    {
        var point = e.GetPosition(relativeTo);
        return IsPointInsideControl(point, relativeTo, closeButton);
    }

    private static bool IsContextRequestInCloseTarget(ContextRequestedEventArgs e, InputElement relativeTo, Control closeButton)
    {
        return e.TryGetPosition(relativeTo, out var point)
            && IsPointInsideControl(point, relativeTo, closeButton);
    }

    private static bool IsPointInsideControl(Point point, Visual relativeTo, Control control)
    {
        var topLeft = control.TranslatePoint(new Point(0, 0), relativeTo);
        if (topLeft is null)
        {
            return false;
        }

        return new Rect(topLeft.Value, control.Bounds.Size).Contains(point);
    }

    private ContextMenu CreateWorkspaceContextMenu(ZellijSampleTab tab)
    {
        var workspaceId = tab.Id;
        var title = tab.Title;
        var removalPending = _workspacesPendingRemoval.Contains(workspaceId);
        var workspaceLabel = NormalizeWorkspaceReference(tab.Workspace).DisplayLabel;
        var targetItem = new MenuItem { Header = workspaceLabel, IsEnabled = false };
        AutomationProperties.SetName(targetItem, $"Workspace target for {title}: {workspaceLabel}");
        var renameItem = new MenuItem { Header = "Rename workspace", IsEnabled = !removalPending };
        renameItem.Click += async (_, _) => await ShowWorkspaceRenameAsync(workspaceId).ConfigureAwait(true);
        AutomationProperties.SetName(renameItem, $"Rename workspace {title}");

        var pathItem = new MenuItem { Header = "Change workspace path", IsEnabled = !removalPending };
        pathItem.Click += async (_, _) => await ShowWorkspaceEditorAsync(workspaceId).ConfigureAwait(true);
        AutomationProperties.SetName(pathItem, $"Change workspace path for {title}");

        var modelItem = new MenuItem { Header = "Change default model...", IsEnabled = !removalPending };
        modelItem.Click += async (_, _) => await ShowWorkspaceDefaultModelAsync(workspaceId).ConfigureAwait(true);
        AutomationProperties.SetName(modelItem, $"Change default model for {title}");

        var iconItem = new MenuItem
        {
            Header = "Workspace icon",
            IsEnabled = !removalPending,
            ItemsSource = CreateWorkspaceIconMenuItems(tab),
        };
        AutomationProperties.SetName(iconItem, $"Choose workspace icon for {title}");

        return new ContextMenu
        {
            ItemsSource = new[] { targetItem, renameItem, pathItem, modelItem, iconItem },
        };
    }

    private MenuItem[] CreateWorkspaceIconMenuItems(ZellijSampleTab tab)
    {
        var currentIconId = ZellijWorkspaceIconCatalog.NormalizeIconId(tab.WorkspaceIconId);
        return ZellijWorkspaceIconCatalog.All.Select(icon =>
        {
            var item = new MenuItem
            {
                Header = icon.Label,
                Tag = icon.Id,
                IsChecked = string.Equals(icon.Id, currentIconId, StringComparison.Ordinal),
            };
            if (icon.Geometry is not null)
            {
                var iconControl = new PathIcon
                {
                    Data = icon.Geometry,
                    Width = 14,
                    Height = 14,
                    Focusable = false,
                    IsHitTestVisible = false,
                };
                iconControl.Classes.Add("zellijWorkspaceIcon");
                item.Icon = iconControl;
            }

            item.Click += (_, _) => ChangeWorkspaceIcon(tab.Id, icon.Id);
            AutomationProperties.SetName(item, $"Set workspace icon {icon.Label} for {tab.Title}");
            AutomationProperties.SetHelpText(item, icon.AccessibilityLabel);
            return item;
        }).ToArray();
    }

    private bool ChangeWorkspaceIcon(string workspaceId, string iconId)
    {
        var tab = FindTabByIdOrDefault(workspaceId);
        if (tab is null)
        {
            _statusText = "Workspace icon change blocked because the workspace is no longer open.";
            return false;
        }

        if (TryBlockWorkspaceRemovalPending(tab, "Workspace icon change"))
        {
            return false;
        }

        var icon = ZellijWorkspaceIconCatalog.Resolve(iconId);
        tab.WorkspaceIconId = icon.Id;
        RequestRender("workspace icon changed");
        _statusText = string.Equals(icon.Id, ZellijWorkspaceIconCatalog.DefaultIconId, StringComparison.Ordinal)
            ? $"Workspace icon for {tab.Title} reset to Default."
            : $"Workspace icon for {tab.Title} set to {icon.Label}.";
        MarkShellStateDirty("workspace icon changed");
        return true;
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
            parent.Children.Add(BuildPanePlaceholderSlot(node.Assignment));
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
        hostGrid.Tag = new StackedPaneHostState(stackGroupId, contentHost, tabStrip, selectedPaneId);
        hostGrid.Children.Add(tabStrip);
        Grid.SetRow(contentHost, 1);
        hostGrid.Children.Add(contentHost);
        parent.Children.Add(hostGrid);
    }

    private Control BuildStackedPaneTab(string stackGroupId, ZellijPaneAssignment assignment, bool isSelected)
    {
        var title = assignment.Pane.Title;
        var pane = FindPane(assignment.Pane.Id);
        var paneBusy = pane.IsOperationInProgress
            && pane.OperationKind is ZellijSamplePaneOperationKind.Closing
                or ZellijSamplePaneOperationKind.WorkspaceRemoval
                or ZellijSamplePaneOperationKind.Shutdown;
        var titleText = new TextBlock
        {
            Text = title,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = StackedPaneTabMaxWidth,
            MaxLines = 1,
        };
        var activityBadge = CreatePaneActivityBadge(pane, $"Stacked pane activity for {title}");
        var selectContent = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                titleText,
                activityBadge,
            },
        };

        var selectButton = new Button
        {
            Content = selectContent,
            FontWeight = FontWeight.Normal,
            MinWidth = 0,
            MinHeight = WorkspaceChromeRowHeight,
            MaxWidth = StackedPaneTabMaxWidth + 24,
            IsEnabled = !paneBusy,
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
            if (TryBlockShutdownStarted("Stacked pane selection"))
            {
                return;
            }

            if (ActiveTab.SelectedStackedPaneIds.TryGetValue(stackGroupId, out var selectedId)
                && string.Equals(selectedId, assignment.Pane.Id, StringComparison.Ordinal))
            {
                return;
            }

            ActiveTab.SelectedStackedPaneIds[stackGroupId] = assignment.Pane.Id;
            RequestRender("stacked pane selection changed");
            MarkShellStateDirty("stacked pane selection changed");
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

    private bool TryRefreshExistingPaneSlots(ZellijResolvedNode root, IReadOnlyList<ZellijPaneAssignment> visiblePanes)
    {
        if (!CanRefreshExistingPaneSlots(root))
        {
            return false;
        }

        foreach (var assignment in visiblePanes)
        {
            var pane = FindPane(assignment.Pane.Id);
            if (_paneSlotHosts.TryGetValue(pane.Id, out var host))
            {
                RefreshPaneSlotContent(host, pane, assignment);
            }
        }

        RefreshStackedPaneSlots(root);
        return true;
    }

    private bool CanRefreshExistingPaneSlots(ZellijResolvedNode node)
    {
        if (node.Assignment is not null)
        {
            return _paneSlotHosts.ContainsKey(node.Assignment.Pane.Id);
        }

        if (node.IsStacked && node.Children.Count > 1)
        {
            var state = FindStackedPaneHost(_paneGrid, node.StackGroupId!);
            if (state is null)
            {
                return false;
            }

            var assignments = node.Children.Select(FindFirstAssignment).OfType<ZellijPaneAssignment>().ToArray();
            var selectedId = ResolveSelectedStackPaneId(ActiveTab, node.StackGroupId!, assignments);
            // The selected subtree will be constructed in the existing content slot.
            return !string.Equals(state.SelectedPaneId, selectedId, StringComparison.Ordinal)
                || CanRefreshExistingPaneSlots(node.Children.First(child => string.Equals(FindFirstAssignment(child)?.Pane.Id, selectedId, StringComparison.Ordinal)));
        }

        return node.Children.All(CanRefreshExistingPaneSlots);
    }

    private static StackedPaneHostState? FindStackedPaneHost(Panel parent, string groupId)
    {
        if (parent.Tag is StackedPaneHostState state && string.Equals(state.GroupId, groupId, StringComparison.Ordinal))
        {
            return state;
        }

        // Walk layout containers only; never traverse transcript/control templates.
        foreach (var child in parent.Children.OfType<Panel>())
        {
            if (FindStackedPaneHost(child, groupId) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private void RefreshStackedPaneSlots(ZellijResolvedNode node)
    {
        if (node.IsStacked && node.Children.Count > 1)
        {
            var state = FindStackedPaneHost(_paneGrid, node.StackGroupId!)!;
            var assignments = node.Children.Select(FindFirstAssignment).OfType<ZellijPaneAssignment>().ToArray();
            var selectedId = ResolveSelectedStackPaneId(ActiveTab, node.StackGroupId!, assignments);
            var selectedChild = node.Children.First(child => string.Equals(FindFirstAssignment(child)?.Pane.Id, selectedId, StringComparison.Ordinal));
            if (!string.Equals(state.SelectedPaneId, selectedId, StringComparison.Ordinal))
            {
                state.ContentHost.Children.Clear();
                BuildResolvedNode(selectedChild, state.ContentHost);
                state.SelectedPaneId = selectedId;
            }
            else
            {
                RefreshStackedPaneSlots(selectedChild);
            }

            foreach (var item in state.Tabs.Children.OfType<Border>())
            {
                var button = (Button)item.Child!;
                var target = button.GetValue(FocusRestoreTargetProperty)!;
                var selected = string.Equals(target.ItemId, selectedId, StringComparison.Ordinal);
                button.Classes.Set("zellijChromeActive", selected);
                item.Classes.Set("zellijChromeActive", selected);
                var pane = FindPane(target.ItemId!);
                button.IsEnabled = !pane.IsOperationInProgress || pane.OperationKind is not (ZellijSamplePaneOperationKind.Closing
                    or ZellijSamplePaneOperationKind.WorkspaceRemoval or ZellijSamplePaneOperationKind.Shutdown);
                AutomationProperties.SetHelpText(button, selected ? "Current stacked pane" : "Inactive stacked pane");
            }

            return;
        }

        foreach (var child in node.Children)
        {
            RefreshStackedPaneSlots(child);
        }
    }

    private bool CanCommitStablePaneGridLayout(ZellijResolvedNode root, IReadOnlyList<ZellijPaneAssignment> visiblePanes)
    {
        if (ContainsStackedNode(root))
        {
            return false;
        }

        var placements = CreatePaneSlotPlacements(root);
        if (placements.Count != visiblePanes.Count)
        {
            return false;
        }

        var visiblePaneIds = placements
            .Select(placement => placement.Assignment.Pane.Id)
            .ToHashSet(StringComparer.Ordinal);
        if (_paneGrid.Children.Any(child => child is not Border host
                                           || !_paneSlotHosts.Any(slot => ReferenceEquals(slot.Value, host) && visiblePaneIds.Contains(slot.Key))))
        {
            return false;
        }

        var columns = CreateSortedBoundaries(placements.SelectMany(static placement => new[] { placement.Rect.Left, placement.Rect.Right }));
        var rows = CreateSortedBoundaries(placements.SelectMany(static placement => new[] { placement.Rect.Top, placement.Rect.Bottom }));
        return columns.Count >= 2 && rows.Count >= 2;
    }

    private IReadOnlyList<OpenCodeControl> GetControlsThatWillDetach(
        IReadOnlyList<ZellijPaneAssignment> assignments,
        IReadOnlySet<string> visiblePaneIds,
        bool willRebuildPaneGrid)
    {
        var controls = new HashSet<OpenCodeControl>(ReferenceEqualityComparer.Instance);
        foreach (var mounted in _mountedPaneControls)
        {
            if (!visiblePaneIds.Contains(mounted.Key))
            {
                controls.Add(mounted.Value);
            }
        }

        var assignmentsByPaneId = assignments.ToDictionary(assignment => assignment.Pane.Id, StringComparer.Ordinal);
        foreach (var slot in _paneSlotHosts)
        {
            if (slot.Value.Child is not OpenCodeControl control)
            {
                continue;
            }

            if (willRebuildPaneGrid
                || !assignmentsByPaneId.TryGetValue(slot.Key, out var assignment)
                || ShouldKeepPanePlaceholder(FindPane(assignment.Pane.Id))
                || !ReferenceEquals(control, FindPane(assignment.Pane.Id).Control))
            {
                controls.Add(control);
            }
        }

        foreach (var assignment in assignments)
        {
            var pane = FindPane(assignment.Pane.Id);
            if (pane.Control.Parent is not null
                && (!_paneSlotHosts.TryGetValue(pane.Id, out var destinationHost)
                    || !ReferenceEquals(pane.Control.Parent, destinationHost)))
            {
                controls.Add(pane.Control);
            }
        }

        return controls.ToArray();
    }

    private bool TryCommitStablePaneGridLayout(ZellijResolvedNode root, IReadOnlyList<ZellijPaneAssignment> visiblePanes)
    {
        if (ContainsStackedNode(root))
        {
            return false;
        }

        var placements = CreatePaneSlotPlacements(root);
        if (placements.Count != visiblePanes.Count)
        {
            return false;
        }

        var visiblePaneIds = placements
            .Select(placement => placement.Assignment.Pane.Id)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var child in _paneGrid.Children)
        {
            if (child is not Border host
                || !_paneSlotHosts.Any(slot => ReferenceEquals(slot.Value, host) && visiblePaneIds.Contains(slot.Key)))
            {
                return false;
            }
        }

        var columns = CreateSortedBoundaries(placements.SelectMany(static placement => new[] { placement.Rect.Left, placement.Rect.Right }));
        var rows = CreateSortedBoundaries(placements.SelectMany(static placement => new[] { placement.Rect.Top, placement.Rect.Bottom }));
        if (columns.Count < 2 || rows.Count < 2)
        {
            return false;
        }

        _paneGrid.ColumnDefinitions.Clear();
        for (var i = 0; i < columns.Count - 1; i++)
        {
            _paneGrid.ColumnDefinitions.Add(new ColumnDefinition(CreateSegmentGridLength(columns[i], columns[i + 1])));
        }

        _paneGrid.RowDefinitions.Clear();
        for (var i = 0; i < rows.Count - 1; i++)
        {
            _paneGrid.RowDefinitions.Add(new RowDefinition(CreateSegmentGridLength(rows[i], rows[i + 1])));
        }

        foreach (var placement in placements)
        {
            var pane = FindPane(placement.Assignment.Pane.Id);
            var host = EnsurePaneSlotHost(pane, placement.Assignment);
            if (host.Parent is null)
            {
                _paneGrid.Children.Add(host);
            }
            else if (!ReferenceEquals(host.Parent, _paneGrid))
            {
                return false;
            }

            var column = FindBoundaryIndex(columns, placement.Rect.Left);
            var columnEnd = FindBoundaryIndex(columns, placement.Rect.Right);
            var row = FindBoundaryIndex(rows, placement.Rect.Top);
            var rowEnd = FindBoundaryIndex(rows, placement.Rect.Bottom);
            Grid.SetColumn(host, column);
            Grid.SetColumnSpan(host, Math.Max(1, columnEnd - column));
            Grid.SetRow(host, row);
            Grid.SetRowSpan(host, Math.Max(1, rowEnd - row));
        }

        return true;
    }

    private Border EnsurePaneSlotHost(ZellijSamplePane pane, ZellijPaneAssignment assignment)
    {
        if (!_paneSlotHosts.TryGetValue(pane.Id, out var host))
        {
            host = new Border
            {
                Focusable = false,
            };
            _paneSlotHosts[pane.Id] = host;
        }

        AutomationProperties.SetName(host, $"Sample pane slot {pane.Title}");
        RefreshPaneSlotContent(host, pane, assignment);
        return host;
    }

    private static bool ContainsStackedNode(ZellijResolvedNode node)
    {
        if (node.IsStacked)
        {
            return true;
        }

        return node.Children.Any(ContainsStackedNode);
    }

    private static IReadOnlyList<PaneSlotPlacement> CreatePaneSlotPlacements(ZellijResolvedNode root)
    {
        var placements = new List<PaneSlotPlacement>();
        AppendPaneSlotPlacements(root, new PaneSlotRect(0d, 0d, 1d, 1d), placements);
        return placements;
    }

    private static void AppendPaneSlotPlacements(ZellijResolvedNode node, PaneSlotRect rect, List<PaneSlotPlacement> placements)
    {
        if (node.Assignment is not null)
        {
            placements.Add(new PaneSlotPlacement(node.Assignment, rect));
            return;
        }

        if (node.Children.Count == 0)
        {
            return;
        }

        var weights = CreateSiblingWeights(node.Children);
        var totalWeight = weights.Sum();
        if (totalWeight <= 0d)
        {
            return;
        }

        var cursor = node.SplitDirection == ZellijSplitDirection.Horizontal ? rect.Top : rect.Left;
        var totalSpan = node.SplitDirection == ZellijSplitDirection.Horizontal ? rect.Bottom - rect.Top : rect.Right - rect.Left;
        for (var i = 0; i < node.Children.Count; i++)
        {
            var childSpan = totalSpan * (weights[i] / totalWeight);
            var childRect = node.SplitDirection == ZellijSplitDirection.Horizontal
                ? new PaneSlotRect(rect.Left, cursor, rect.Right, cursor + childSpan)
                : new PaneSlotRect(cursor, rect.Top, cursor + childSpan, rect.Bottom);
            AppendPaneSlotPlacements(node.Children[i], childRect, placements);
            cursor += childSpan;
        }
    }

    private static double[] CreateSiblingWeights(IReadOnlyList<ZellijResolvedNode> children)
    {
        var weights = new double[children.Count];
        var explicitTotal = 0d;
        var unsizedCount = 0;
        for (var i = 0; i < children.Count; i++)
        {
            if (children[i].SizePercent is > 0)
            {
                explicitTotal += children[i].SizePercent!.Value;
            }
            else
            {
                unsizedCount++;
            }
        }

        if (explicitTotal == 0d)
        {
            Array.Fill(weights, 1d);
            return weights;
        }

        var unsizedWeight = unsizedCount > 0 && explicitTotal < 100d
            ? (100d - explicitTotal) / unsizedCount
            : 1d;
        for (var i = 0; i < children.Count; i++)
        {
            weights[i] = children[i].SizePercent is > 0 ? children[i].SizePercent!.Value : unsizedWeight;
        }

        return weights;
    }

    private static IReadOnlyList<double> CreateSortedBoundaries(IEnumerable<double> values)
    {
        var boundaries = new List<double>();
        foreach (var value in values.OrderBy(static candidate => candidate))
        {
            if (boundaries.Count == 0 || Math.Abs(boundaries[^1] - value) > 0.000_001d)
            {
                boundaries.Add(value);
            }
        }

        return boundaries;
    }

    private static int FindBoundaryIndex(IReadOnlyList<double> boundaries, double value)
    {
        for (var i = 0; i < boundaries.Count; i++)
        {
            if (Math.Abs(boundaries[i] - value) <= 0.000_001d)
            {
                return i;
            }
        }

        return -1;
    }

    private static GridLength CreateSegmentGridLength(double start, double end)
    {
        return new GridLength(Math.Max(0.000_001d, end - start), GridUnitType.Star);
    }

    private static string CreateLayoutFingerprint(ZellijResolvedNode node)
    {
        var builder = new StringBuilder();
        AppendLayoutFingerprint(node, builder);
        return builder.ToString();
    }

    private static void AppendLayoutFingerprint(ZellijResolvedNode node, StringBuilder builder)
    {
        if (node.Assignment is not null)
        {
            builder.Append("pane:").Append(node.Assignment.Pane.Id).Append(';');
            return;
        }

        builder
            .Append("node:")
            .Append(node.SplitDirection)
            .Append(':')
            .Append(node.SizePercent?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty)
            .Append(':')
            .Append(node.IsStacked)
            .Append(':')
            .Append(node.StackGroupId ?? string.Empty)
            .Append('[');
        foreach (var child in node.Children)
        {
            AppendLayoutFingerprint(child, builder);
        }

        builder.Append("]; ");
    }

    private static void ApplyStackSelection(ZellijSampleTab tab, (string StackGroupId, string PaneId)? selection)
    {
        if (selection is not null)
        {
            tab.SelectedStackedPaneIds[selection.Value.StackGroupId] = selection.Value.PaneId;
        }
    }

    private async Task HydrateRenderAsync(long generation, string reason, IReadOnlyList<RenderHydrationItem> items, CancellationToken cancellationToken)
    {
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
        var hydrationStart = Stopwatch.GetTimestamp();
#endif
        try
        {
            await this.Dispatcher.InvokeAsync(static () => { }, DispatcherPriority.Background);
            foreach (var item in items)
            {
                if (!IsLatestRenderGeneration(generation, cancellationToken))
                {
                    StaleHydrationDropCountForTesting++;
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
                    _diagnostics.Increment("render.hydration.stale-drop");
#endif
                    return;
                }

                if (RenderHydrationGateForTesting is { } gate)
                {
                    await gate(new RenderHydrationGateContext(generation, reason, item.PaneId, item.CancellationToken)).ConfigureAwait(true);
                    if (!IsLatestRenderGeneration(generation, cancellationToken))
                    {
                        StaleHydrationDropCountForTesting++;
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
                        _diagnostics.Increment("render.hydration.stale-drop");
#endif
                        return;
                    }
                }

                if (!TryHydratePaneSlot(generation, item))
                {
                    continue;
                }

                RestoreFocus(_lastRenderFocusRestoreTarget);

                await this.Dispatcher.InvokeAsync(static () => { }, DispatcherPriority.Background);
            }

            if (generation == _renderGeneration)
            {
                RestoreFocus(_lastRenderFocusRestoreTarget);
                HydratedRenderGenerationForTesting = generation;
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
                _diagnostics.Increment("render.hydration.completed");
                _diagnostics.RecordDuration("render.hydration", ZellijSampleLiveDiagnosticsRecorder.CanonicalizeReason(reason), Stopwatch.GetElapsedTime(hydrationStart), items.Count, slowThresholdMs: 50);
#endif
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            StaleHydrationDropCountForTesting++;
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
            _diagnostics.Increment("render.hydration.canceled");
#endif
        }
    }

    private bool IsLatestRenderGeneration(long generation, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return generation == _renderGeneration;
    }

    private bool TryHydratePaneSlot(long generation, RenderHydrationItem item)
    {
        if (generation != _renderGeneration
            || !_paneSlotHosts.TryGetValue(item.PaneId, out var host)
            || !TryFindPaneById(item.PaneId, out var pane)
            || ShouldKeepPanePlaceholder(pane)
            || !CurrentArrangement.VisiblePanes.Any(assignment => string.Equals(assignment.Pane.Id, item.PaneId, StringComparison.Ordinal)))
        {
            return false;
        }

        var focusedTarget = CaptureFocusedRestoreTarget();
        if (ReferenceEquals(host.Child, pane.Control))
        {
            return false; // Already updated during placeholder commit; never hydrate it twice.
        }

        DetachControl(pane.Control);
        ReleasePanePlaceholderChrome(item.PaneId, host);
        host.Child = BuildPaneControl(item.Assignment);
        _mountedPaneControls[item.PaneId] = pane.Control;
        RestoreFocus(focusedTarget);
        return true;
    }

    private bool ShouldKeepPanePlaceholder(ZellijSamplePane pane)
    {
        if (pane.IsSubagentSlot && pane.SubagentSessionReference is null)
        {
            return true;
        }

        if (!pane.IsOperationInProgress)
        {
            return TryFindPaneOwner(pane, out var ownerTab) && IsWorkspaceRemovalPending(ownerTab);
        }

        return pane.OperationKind is ZellijSamplePaneOperationKind.Closing
            or ZellijSamplePaneOperationKind.WorkspaceRemoval
            or ZellijSamplePaneOperationKind.Shutdown;
    }

    private Control BuildPanePlaceholderSlot(ZellijPaneAssignment assignment)
    {
        var pane = FindPane(assignment.Pane.Id);
        if (_paneSlotHosts.TryGetValue(pane.Id, out var existingHost))
        {
            DetachSlotHostFromParent(existingHost);
            AutomationProperties.SetName(existingHost, $"Sample pane slot {pane.Title}");
            if (existingHost.Child is OpenCodeControl)
            {
                _mountedPaneControls.Remove(pane.Id);
            }

            existingHost.Child = BuildPanePlaceholder(pane, assignment);
            return existingHost;
        }

        var host = new Border
        {
            Focusable = false,
        };
        AutomationProperties.SetName(host, $"Sample pane slot {pane.Title}");
        host.Child = BuildPanePlaceholder(pane, assignment);
        _paneSlotHosts[pane.Id] = host;
        return host;
    }

    private static void DetachSlotHostFromParent(Border host)
    {
        switch (host.Parent)
        {
            case Panel parentPanel:
                parentPanel.Children.Remove(host);
                break;
            case Decorator parentDecorator when ReferenceEquals(parentDecorator.Child, host):
                parentDecorator.Child = null;
                break;
            case ContentControl parentContentControl when ReferenceEquals(parentContentControl.Content, host):
                parentContentControl.Content = null;
                break;
        }
    }

    private void RefreshPaneSlotContent(Border host, ZellijSamplePane pane, ZellijPaneAssignment assignment)
    {
        if (ShouldKeepPanePlaceholder(pane))
        {
            if (host.Child is OpenCodeControl)
            {
                _mountedPaneControls.Remove(pane.Id);
            }

            host.Child = BuildPanePlaceholder(pane, assignment);
            return;
        }

        if (ReferenceEquals(host.Child, pane.Control))
        {
            UpdateMountedPaneControl(pane, assignment);
            _mountedPaneControls[pane.Id] = pane.Control;
            return;
        }

        host.Child = BuildPanePlaceholder(pane, assignment);
    }

    private void ReleasePanePlaceholderChrome(string paneId, Border host)
    {
        _panePlaceholderStatusBlocks.Remove(paneId);
        if (host.Child is { } placeholder && _paneActivityBadges.TryGetValue(paneId, out var badges))
        {
            badges.RemoveAll(text => text.GetVisualAncestors().Contains(placeholder));
            if (badges.Count == 0)
            {
                _paneActivityBadges.Remove(paneId);
            }
        }
    }

    private Control BuildPanePlaceholder(ZellijSamplePane pane, ZellijPaneAssignment assignment)
    {
        var ownerTab = FindPaneOwner(pane);
        var status = CreatePanePlaceholderStatus(ownerTab, pane);
        var title = ResolvePaneDisplayTitle(pane, assignment);
        var titleBlock = new TextBlock
        {
            Text = title,
            Foreground = Brush.Parse("#D7DEE9"),
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap,
        };
        var statusBlock = new TextBlock
        {
            Text = status,
            Foreground = Brush.Parse("#D7DEE9"),
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.74,
        };
        AutomationProperties.SetName(statusBlock, $"Pane placeholder status for {pane.Title}");
        _panePlaceholderStatusBlocks[pane.Id] = statusBlock;
        var activityBadge = CreatePaneActivityBadge(pane, $"Pane activity badges for {pane.Title}");
        var workspaceBlock = new TextBlock
        {
            Text = GetPaneWorkspaceStatusText(ownerTab, pane),
            Foreground = Brush.Parse("#D7DEE9"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
            Opacity = 0.62,
        };

        var panel = new StackPanel
        {
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            MaxWidth = 420,
            Children =
            {
                titleBlock,
                activityBadge,
                statusBlock,
                workspaceBlock,
            },
        };

        var placeholder = new Border
        {
            Child = panel,
            Padding = new Thickness(16),
            Focusable = false,
        };
        placeholder.Classes.Add("zellijPanePlaceholder");
        if (pane.IsOperationInProgress)
        {
            placeholder.Classes.Add("zellijPanePlaceholderPending");
        }

        AutomationProperties.SetName(placeholder, $"Sample pane placeholder {pane.Title}");
        AutomationProperties.SetHelpText(placeholder, status);
        ToolTip.SetTip(placeholder, $"{title}\n{status}\n{workspaceBlock.Text}");
        return placeholder;
    }

    private string CreatePanePlaceholderStatus(ZellijSampleTab ownerTab, ZellijSamplePane pane)
    {
        string status;
        if (pane.IsOperationInProgress)
        {
            status = pane.OperationKind switch
            {
                ZellijSamplePaneOperationKind.Closing => "Shutting down before pane close; controls are disabled and the pane remains recoverable until shutdown succeeds.",
                ZellijSamplePaneOperationKind.WorkspaceRemoval => "Shutting down before workspace removal; controls are disabled and the workspace remains recoverable until shutdown succeeds.",
                ZellijSamplePaneOperationKind.Shutdown => "Shutting down before sample host close; controls are disabled until the operation finishes.",
                _ => "Pane operation pending; controls are disabled until the operation finishes.",
            };
            return AppendPaneActivityStatus(pane, status);
        }

        if (pane.IsSubagentSlot && pane.SubagentSessionReference is null)
        {
            status = "Waiting for subagent. This source-owned slot attaches only after the source pane observes a deterministic child session reference.";
            return AppendPaneActivityStatus(pane, status);
        }

        if (pane.StartupFailed)
        {
            status = pane.StartupFailureKind == ZellijSampleStartupFailureKind.ConfigurationBlocked
                ? "Startup is configuration-blocked; resolve provider/model/workspace settings before retrying."
                : "Startup failed; restart the app or use a host-level runtime reset before retrying built-in sidecar startup.";
            return AppendPaneActivityStatus(pane, status);
        }

        if (IsWorkspaceRemovalPending(ownerTab))
        {
            status = "Workspace removal is pending; pane hydration is temporarily disabled.";
            return AppendPaneActivityStatus(pane, status);
        }

        status = pane.IsStarted
            ? "Hydrating started pane without stealing focus."
            : "Hydrating pane placeholder; startup remains controlled by the sample host.";
        return AppendPaneActivityStatus(pane, status);
    }

    private static string AppendPaneActivityStatus(ZellijSamplePane pane, string status)
    {
        var activity = CreatePaneActivityHelpText(pane);
        return string.IsNullOrWhiteSpace(activity) ? status : $"{activity} {status}";
    }

    private Border CreatePaneActivityBadge(ZellijSamplePane pane, string automationName)
    {
        var text = CreatePaneActivityBadgeText(pane);
        var badge = CreateActivityBadge(automationName, text, CreatePaneActivityHelpText(pane));
        badge.Tag = pane.Id;
        RegisterPaneActivityBadge(pane.Id, (TextBlock)badge.Child!);
        UpdateActivityBadgeClasses(badge, ResolvePaneActivityClass(pane));
        return badge;
    }

    private static Border CreateActivityBadge(string automationName, string text, string helpText)
    {
        var textBlock = new TextBlock
        {
            Text = text,
            FontSize = 11,
            FontWeight = FontWeight.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
        };
        AutomationProperties.SetName(textBlock, automationName);

        var badge = new Border
        {
            Child = textBlock,
            IsVisible = !string.IsNullOrWhiteSpace(text),
            Focusable = false,
        };
        badge.Classes.Add("zellijActivityBadge");
        AutomationProperties.SetName(badge, automationName);
        AutomationProperties.SetHelpText(badge, helpText);
        ToolTip.SetTip(badge, helpText);
        return badge;
    }

    private void RegisterPaneActivityBadge(string paneId, TextBlock textBlock)
    {
        if (!_paneActivityBadges.TryGetValue(paneId, out var badges))
        {
            badges = [];
            _paneActivityBadges[paneId] = badges;
        }

        if (!badges.Contains(textBlock))
        {
            badges.Add(textBlock);
        }
    }

    private void RefreshRenderedPaneActivityChrome()
    {
        RegisterExistingPaneActivityBadges(_paneGrid);
        foreach (var pane in ActiveTab.Panes)
        {
            RefreshLightweightPaneActivityChrome(pane);
        }
    }

    private void RegisterExistingPaneActivityBadges(Visual scope)
    {
        foreach (var badge in scope.GetVisualDescendants().OfType<Border>())
        {
            if (!badge.Classes.Contains("zellijActivityBadge")
                || badge.Tag is not string paneId
                || badge.Child is not TextBlock textBlock)
            {
                continue;
            }

            RegisterPaneActivityBadge(paneId, textBlock);
        }
    }

    private void RefreshLightweightPaneActivityChrome(ZellijSamplePane pane)
    {
        if (_paneActivityBadges.TryGetValue(pane.Id, out var badges))
        {
            var text = CreatePaneActivityBadgeText(pane);
            var helpText = CreatePaneActivityHelpText(pane);
            var activityClass = ResolvePaneActivityClass(pane);
            foreach (var badgeText in badges)
            {
                badgeText.Text = text;
                if (badgeText.Parent is Border badge)
                {
                    badge.IsVisible = !string.IsNullOrWhiteSpace(text);
                    UpdateActivityBadgeClasses(badge, activityClass);
                    AutomationProperties.SetHelpText(badge, helpText);
                    ToolTip.SetTip(badge, helpText);
                }
            }
        }

        if (_panePlaceholderStatusBlocks.TryGetValue(pane.Id, out var statusBlock)
            && TryFindPaneOwner(pane, out var placeholderOwner))
        {
            var status = CreatePanePlaceholderStatus(placeholderOwner, pane);
            statusBlock.Text = status;
            if (_paneSlotHosts.TryGetValue(pane.Id, out var host) && host.Child is Border placeholder)
            {
                AutomationProperties.SetHelpText(placeholder, status);
                ToolTip.SetTip(placeholder, status);
            }
        }
    }

    private static void UpdateActivityBadgeClasses(Border badge, string activityClass)
    {
        badge.Classes.Remove("zellijActivityRunning");
        badge.Classes.Remove("zellijActivityAttention");
        badge.Classes.Remove("zellijActivityError");
        badge.Classes.Remove("zellijActivityPending");
        badge.Classes.Remove("zellijActivitySession");
        if (!string.IsNullOrWhiteSpace(activityClass))
        {
            badge.Classes.Add(activityClass);
        }
    }

    private static string CreatePaneActivityBadgeText(ZellijSamplePane pane)
    {
        if (pane.IsOperationInProgress)
        {
            return pane.OperationKind switch
            {
                ZellijSamplePaneOperationKind.Starting => "Starting",
                ZellijSamplePaneOperationKind.Resetting => "Resetting",
                ZellijSamplePaneOperationKind.SwitchingWorkspace => "Switching",
                ZellijSamplePaneOperationKind.Closing => "Closing",
                ZellijSamplePaneOperationKind.WorkspaceRemoval => "Removing",
                ZellijSamplePaneOperationKind.Shutdown => "Shutdown",
                _ => "Pending",
            };
        }

        if (pane.HasPendingApprovalRequest)
        {
            return "Approval";
        }

        if (pane.HasPendingQuestionRequest)
        {
            return "Question";
        }

        if (pane.HasRaisedError || pane.StartupFailed)
        {
            return "Error";
        }

        return pane.LastKnownSessionState switch
        {
            OpenCodeSessionState.Initializing => "Starting",
            OpenCodeSessionState.Running => "Working",
            OpenCodeSessionState.WaitingForTool => "Tools",
            OpenCodeSessionState.Cancelling => "Canceling",
            _ => HasPaneSessionActivity(pane) ? "Session" : string.Empty,
        };
    }

    private static string CreatePaneActivityHelpText(ZellijSamplePane pane)
    {
        var text = CreatePaneActivityBadgeText(pane);
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var sessionText = string.IsNullOrWhiteSpace(pane.RestoredSessionId)
            ? "no recorded session id"
            : $"session {pane.RestoredSessionId}";
        var promptText = pane.HasRecordedUserPrompt || pane.HasSubmittedPromptInCurrentRun
            ? "recorded prompt"
            : "no recorded prompt";
        var statusText = string.IsNullOrWhiteSpace(pane.LastKnownSessionStatusText)
            ? pane.LastKnownSessionState.ToString()
            : pane.LastKnownSessionStatusText;
        return pane.HasRaisedError && !string.IsNullOrWhiteSpace(pane.LastRaisedErrorMessage)
            ? $"{pane.Title}: {text}; {pane.LastRaisedErrorMessage}; {promptText}; {sessionText}."
            : $"{pane.Title}: {text}; {statusText}; {promptText}; {sessionText}.";
    }

    private static string ResolvePaneActivityClass(ZellijSamplePane pane)
    {
        if (pane.HasPendingApprovalRequest || pane.HasPendingQuestionRequest)
        {
            return "zellijActivityAttention";
        }

        if (pane.HasRaisedError || pane.StartupFailed)
        {
            return "zellijActivityError";
        }

        if (pane.IsOperationInProgress)
        {
            return "zellijActivityPending";
        }

        if (IsPaneRunningOrThinking(pane))
        {
            return "zellijActivityRunning";
        }

        return HasPaneSessionActivity(pane) ? "zellijActivitySession" : string.Empty;
    }

    private static bool IsPaneRunningOrThinking(ZellijSamplePane pane)
    {
        return pane.LastKnownSessionState is OpenCodeSessionState.Initializing
            or OpenCodeSessionState.Running
            or OpenCodeSessionState.WaitingForTool
            or OpenCodeSessionState.Cancelling;
    }

    private static bool HasPaneSessionActivity(ZellijSamplePane pane)
    {
        return pane.IsStarted
            || pane.HasRecordedUserPrompt
            || pane.HasSubmittedPromptInCurrentRun
            || pane.ObservedActiveSessionInCurrentRun
            || !string.IsNullOrWhiteSpace(pane.RestoredSessionId);
    }

    private static string CreatePaneActivityFingerprint(ZellijSamplePane pane)
    {
        return string.Join('|',
            pane.IsStarted,
            pane.IsOperationInProgress,
            pane.OperationKind,
            pane.StartupFailed,
            pane.HasSubmittedPromptInCurrentRun,
            pane.HasRecordedUserPrompt,
            pane.LastKnownSessionState,
            pane.LastKnownSessionStatusText,
            pane.HasPendingApprovalRequest,
            pane.HasPendingQuestionRequest,
            pane.HasRaisedError,
            pane.LastRaisedErrorMessage,
            pane.ObservedActiveSessionInCurrentRun,
            pane.RestoredSessionId,
            pane.SessionRunTarget?.ProviderId,
            pane.SessionRunTarget?.ModelId,
            pane.SessionRunTarget?.Variant,
            pane.SessionRunTarget?.Agent);
    }

    private void RefreshLightweightPaneActivityChromeIfChanged(ZellijSamplePane pane, string previousFingerprint)
    {
        if (!string.Equals(previousFingerprint, CreatePaneActivityFingerprint(pane), StringComparison.Ordinal))
        {
            RefreshLightweightPaneActivityChrome(pane);
        }
    }

    private void DetachMountedPaneControlsExcept(IReadOnlySet<string> keepPaneIds)
    {
        foreach (var mounted in _mountedPaneControls.ToArray())
        {
            if (keepPaneIds.Contains(mounted.Key))
            {
                continue;
            }

            DetachControl(mounted.Value);
            _mountedPaneControls.Remove(mounted.Key);
        }
    }

    private void PrunePaneSlotHostsExcept(IReadOnlySet<string> keepPaneIds)
    {
        foreach (var slot in _paneSlotHosts.ToArray())
        {
            if (keepPaneIds.Contains(slot.Key))
            {
                continue;
            }

            if (slot.Value.Child is OpenCodeControl control)
            {
                DetachControl(control);
            }

            DetachSlotHostFromParent(slot.Value);
            ReleasePanePlaceholderChrome(slot.Key, slot.Value);
            _paneSlotHosts.Remove(slot.Key);
        }
    }

    private static void DetachControl(Control control)
    {
        switch (control.Parent)
        {
            case Panel parentPanel:
                parentPanel.Children.Remove(control);
                break;
            case Decorator parentDecorator when ReferenceEquals(parentDecorator.Child, control):
                parentDecorator.Child = null;
                break;
            case ContentControl parentContentControl when ReferenceEquals(parentContentControl.Content, control):
                parentContentControl.Content = null;
                break;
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
        pane.CurrentSubagentPanelsButton = null;
        pane.Control.ToolbarContent = closeButton;
        UpdatePaneToolbarDetail(ownerTab, pane);

        AutomationProperties.SetName(pane.Control, $"Sample pane {pane.Title}");
        return pane.Control;
    }

    private void UpdateMountedPaneControl(ZellijSamplePane pane, ZellijPaneAssignment assignment)
    {
        ConfigurePaneForDisplay(pane, assignment);
        UpdatePaneButtons(pane);
        UpdatePaneToolbarDetail(FindPaneOwner(pane), pane);
        AutomationProperties.SetName(pane.Control, $"Sample pane {pane.Title}");
    }

    private void ConfigurePaneForDisplay(ZellijSamplePane pane, ZellijPaneAssignment? assignment = null, bool force = false)
    {
        pane.Control.HeaderTitle = ResolvePaneHeaderTitleOverride(pane, assignment);
        pane.Control.PlaceholderText = $"Prompt {pane.Title} in {ResolvePaneDisplayTitle(pane, assignment)}";
        if (IsMonitorChildPane(pane))
        {
            ConfigureSubagentSlotControl(pane);
            pane.Control.HeaderTitle = ResolvePaneHeaderTitleOverride(pane, assignment);
        }

        if (!force && (pane.IsStarted || pane.IsOperationInProgress))
        {
            return;
        }

        var ownerTab = FindPaneOwner(pane);
        var workspace = NormalizeWorkspaceReference(GetEffectiveWorkspaceReference(ownerTab, pane));
        var includeFreshPreferredModel = !NeedsFreshModelCatalogResolution(pane) || HasResolvedFreshPaneModel(ownerTab, pane);
        pane.Control.RuntimeConfiguration = CreateRuntimeConfiguration(pane, workspace, includeFreshPreferredModel);
        pane.AppliedWorkspacePath = workspace.DisplayPath;
        pane.AppliedWorkspace = workspace;
    }

    private bool TryApplyPaneRuntimeConfiguration(ZellijSamplePane pane, out string? errorMessage)
    {
        var ownerTab = FindPaneOwner(pane);
        var workspace = GetEffectiveWorkspaceReference(ownerTab, pane);
        if (!TryNormalizeWorkspaceReference(workspace, out var normalizedWorkspace, out errorMessage))
        {
            return false;
        }

        if (NeedsExplicitFreshModel(pane) || !HasResolvedFreshPaneModel(ownerTab, pane))
        {
            errorMessage = CreateUnresolvedModelDefaultStatus(ownerTab, normalizedWorkspace);
            return false;
        }

        pane.Control.RuntimeConfiguration = CreateRuntimeConfiguration(pane, normalizedWorkspace);
        pane.AppliedWorkspacePath = normalizedWorkspace.DisplayPath;
        pane.AppliedWorkspace = normalizedWorkspace;
        pane.Control.HeaderTitle = ResolvePaneHeaderTitleOverride(pane);
        pane.Control.PlaceholderText = $"Prompt {ResolvePaneDisplayTitle(pane)}";
        errorMessage = null;
        return true;
    }

    private void ApplyPaneRuntimeConfiguration(ZellijSamplePane pane, ZellijSampleWorkspaceReference normalizedWorkspace)
    {
        pane.Control.RuntimeConfiguration = CreateRuntimeConfiguration(pane, normalizedWorkspace);
        pane.AppliedWorkspacePath = normalizedWorkspace.DisplayPath;
        pane.AppliedWorkspace = normalizedWorkspace;
        pane.Control.HeaderTitle = ResolvePaneHeaderTitleOverride(pane);
        pane.Control.PlaceholderText = $"Prompt {ResolvePaneDisplayTitle(pane)}";
    }

    private OpenCodeRuntimeConfiguration CreateRuntimeConfiguration(
        ZellijSamplePane pane,
        ZellijSampleWorkspaceReference workspace,
        bool includeFreshPreferredModel = true)
    {
        var sessionRunTarget = string.IsNullOrWhiteSpace(pane.RestoredSessionId)
            ? null
            : pane.SessionRunTarget;
        return new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace.DisplayPath,
            ServerEndpoint = workspace.ServerEndpoint,
            ServerWorkspacePath = workspace.ServerEndpoint is null ? null : workspace.ServerPath,
            AcquisitionKind = workspace.AcquisitionKind,
            ExecutionTarget = workspace.TargetKind == ZellijSampleWorkspaceTargetKind.WslDistro
                ? new OpenCodeRuntimeExecutionTarget(OpenCodeRuntimeTargetKind.WslDistro, workspace.Authority, workspace.ServerPath)
                : null,
            PrivateSidecarStateRoot = ResolveCurrentRidPrivateSidecarStateRoot(workspace),
            ExistingSessionId = pane.RestoredSessionId,
            RestoreLatestAutosaveOnStart = false,
            PreferredModel = ToModelSelection(sessionRunTarget) ?? (pane.RestoredSessionId is null && includeFreshPreferredModel ? pane.PreferredModel : null),
            PreferredAgent = sessionRunTarget?.Agent,
        };
    }

    private bool IsPaneVisibleInActiveArrangement(ZellijSamplePane pane)
    {
        return CurrentArrangement.VisiblePanes.Any(assignment => string.Equals(assignment.Pane.Id, pane.Id, StringComparison.Ordinal));
    }

    private void MarkPaneAsSourceCandidate(ZellijSamplePane pane)
    {
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
        var inputStart = Stopwatch.GetTimestamp();
#endif
        if (TryFindPaneOwner(pane, out var ownerTab)
            && string.Equals(ownerTab.Id, ActiveTab.Id, StringComparison.Ordinal)
            && IsPaneVisibleInActiveArrangement(pane))
        {
            _lastInteractedPaneId = pane.Id;
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
            _diagnostics.RecordInputSourceCandidate(true, Stopwatch.GetElapsedTime(inputStart), CurrentArrangement.VisiblePanes.Count);
#endif
            return;
        }

#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
        _diagnostics.RecordInputSourceCandidate(false, Stopwatch.GetElapsedTime(inputStart), 0);
#endif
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
        return tab.WorkspaceDefaultModel is null
            ? "unresolved until the OpenCode model catalog loads"
            : tab.WorkspaceDefaultModel.ToString();
    }

    private static OpenCodeModelSelection? ToModelSelection(ZellijSampleRunTargetState? runTarget)
    {
        return runTarget is null
            ? null
            : new OpenCodeModelSelection(runTarget.ProviderId, runTarget.ModelId, runTarget.Variant);
    }

    private async Task EnsureStartupModelCatalogAsync(bool forceRefresh, CancellationToken cancellationToken)
    {
        await EnsureModelCatalogAsync(
            GetPrimaryWorkspace()?.Workspace ?? ZellijSampleWorkspaceReference.Local(_settings.WorkspacePath),
            forceRefresh,
            cancellationToken).ConfigureAwait(true);
    }

    private bool NeedsExplicitFreshModel(ZellijSamplePane pane)
    {
        return pane.RestoredSessionId is null && pane.PreferredModel is null;
    }

    private static bool NeedsFreshModelCatalogResolution(ZellijSamplePane pane)
    {
        return pane.RestoredSessionId is null;
    }

    private bool HasResolvedFreshPaneModel(ZellijSampleTab ownerTab, ZellijSamplePane pane)
    {
        if (!NeedsFreshModelCatalogResolution(pane))
        {
            return true;
        }

        if (pane.PreferredModel is not { } preferredModel)
        {
            return false;
        }

        var state = GetCatalogState(GetEffectiveWorkspaceReference(ownerTab, pane));
        return state.Catalog.HasRows
            && state.Catalog.TryResolveSelection(preferredModel, out var resolvedModel)
            && Equals(preferredModel, resolvedModel);
    }

    private bool IsWorkspaceModelCatalogCompatibleWithPrimary(ZellijSampleWorkspaceReference workspace)
    {
        return GetPrimaryWorkspace() is { } primary
            && WorkspaceModelCatalogSourcesEqual(primary.Workspace, workspace);
    }

    private static bool WorkspaceModelCatalogSourcesEqual(ZellijSampleWorkspaceReference left, ZellijSampleWorkspaceReference right)
    {
        return CatalogTargetKeysEqual(CreateCatalogTargetKey(left), CreateCatalogTargetKey(right));
    }

    private ZellijSampleTargetModelCatalogState GetCatalogState(ZellijSampleWorkspaceReference workspace)
    {
        var normalizedWorkspace = NormalizeWorkspaceReference(workspace);
        var key = CreateCatalogTargetKey(normalizedWorkspace);
        if (_modelCatalogs.TryGetValue(key, out var state))
        {
            state.TargetLabel = normalizedWorkspace.TargetLabel;
            return state;
        }

        state = new ZellijSampleTargetModelCatalogState(key, normalizedWorkspace.TargetLabel);
        _modelCatalogs[key] = state;
        return state;
    }

    private static ZellijSampleCatalogTargetKey CreateCatalogTargetKey(ZellijSampleWorkspaceReference workspace)
    {
        var normalizedWorkspace = NormalizeWorkspaceReference(workspace);
        return new ZellijSampleCatalogTargetKey(
            normalizedWorkspace.AcquisitionKind,
            normalizedWorkspace.TargetKind,
            normalizedWorkspace.TargetKind == ZellijSampleWorkspaceTargetKind.WslDistro ? normalizedWorkspace.Authority?.Trim() : null,
            normalizedWorkspace.ServerEndpoint?.ToString());
    }

    private static bool CatalogTargetKeysEqual(ZellijSampleCatalogTargetKey left, ZellijSampleCatalogTargetKey right)
    {
        return left.AcquisitionKind == right.AcquisitionKind
            && left.TargetKind == right.TargetKind
            && string.Equals(left.Authority, right.Authority, StringComparison.Ordinal)
            && string.Equals(left.EndpointIdentity, right.EndpointIdentity, StringComparison.Ordinal);
    }

    private static bool IsTerminalCatalogStatus(ZellijSampleModelCatalogStatus status)
    {
        return status is ZellijSampleModelCatalogStatus.Loaded
            or ZellijSampleModelCatalogStatus.Empty
            or ZellijSampleModelCatalogStatus.Failed
            or ZellijSampleModelCatalogStatus.BuiltInSidecarStartupFailed
            or ZellijSampleModelCatalogStatus.ExternalRuntimeStartupFailed;
    }

    private Func<OpenCodeRuntimeConfiguration, string?, CancellationToken, Task<OpenCodeSessionCapabilities>>? CreateModelCatalogCapabilityLoaderForTesting()
    {
        if (ModelCatalogLoaderWithStorageForTesting is { } loaderWithStorage)
        {
            return loaderWithStorage;
        }

        return ModelCatalogLoaderForTesting is { } loader
            ? (configuration, _, cancellationToken) => loader(configuration, cancellationToken)
            : null;
    }

    private async Task<ZellijSampleModelCatalog> EnsureModelCatalogAsync(
        ZellijSampleWorkspaceReference workspace,
        bool forceRefresh,
        CancellationToken cancellationToken,
        Func<bool>? shouldApplyCompletionEffects = null)
    {
        var normalizedWorkspace = NormalizeWorkspaceReference(workspace);
        var state = GetCatalogState(normalizedWorkspace);
        if (state.LoadTask is not null)
        {
            await state.LoadTask.ConfigureAwait(true);
            return state.Catalog;
        }

        if (!forceRefresh && IsTerminalCatalogStatus(state.Catalog.Status))
        {
            return state.Catalog;
        }

        if (forceRefresh && state.Catalog.Status == ZellijSampleModelCatalogStatus.BuiltInSidecarStartupFailed)
        {
            return state.Catalog;
        }

        var generation = unchecked(state.Generation + 1);
        state.Generation = generation;
        state.TargetLabel = normalizedWorkspace.TargetLabel;
        state.Catalog = ZellijSampleModelCatalog.Loading;
        _statusText = $"Loading model catalog for {normalizedWorkspace.TargetLabel}...";
        var loadTask = ZellijSampleModelCatalogLoader.LoadAsync(
            normalizedWorkspace,
            _paneStorageRoot,
            ResolveCurrentRidPrivateSidecarStateRoot(normalizedWorkspace),
            CreateModelCatalogCapabilityLoaderForTesting(),
            cancellationToken);
        state.LoadTask = loadTask;
        try
        {
            var catalog = await loadTask.ConfigureAwait(true);
            if (state.Generation == generation && ReferenceEquals(state.LoadTask, loadTask))
            {
                state.Catalog = catalog;
                state.LoadTask = null;
                if (shouldApplyCompletionEffects is null || shouldApplyCompletionEffects())
                {
                    RepairWorkspaceDefaultsAfterCatalogLoad(state);
                }
            }

            return state.Catalog;
        }
        finally
        {
            if (state.Generation == generation && ReferenceEquals(state.LoadTask, loadTask))
            {
                state.LoadTask = null;
            }
        }
    }

    private void RepairWorkspaceDefaultsAfterCatalogLoad(ZellijSampleTargetModelCatalogState state)
    {
        var catalog = state.Catalog;
        if (catalog.Status == ZellijSampleModelCatalogStatus.BuiltInSidecarStartupFailed)
        {
            _statusText = $"Could not start the built-in OpenCode sidecar while loading the model catalog for {state.TargetLabel}. {catalog.ErrorMessage} Restart the app or use a host-level runtime reset before trying built-in sidecar startup again.";
            return;
        }

        if (catalog.Status == ZellijSampleModelCatalogStatus.ExternalRuntimeStartupFailed)
        {
            _statusText = $"Could not load the model catalog from the external OpenCode server for {state.TargetLabel}. {catalog.ErrorMessage}";
            return;
        }

        if (catalog.Status == ZellijSampleModelCatalogStatus.Failed)
        {
            _statusText = $"Could not load the model catalog for {state.TargetLabel}. {FormatCatalogFailureReason(catalog)} {CreateCatalogFailureRetryGuidance(catalog)}";
            return;
        }

        if (catalog.Status == ZellijSampleModelCatalogStatus.Empty)
        {
            _statusText = $"OpenCode did not report any provider/model options for {state.TargetLabel}.";
            return;
        }

        if (!catalog.HasRows)
        {
            return;
        }

        var repaired = 0;
        var usedFirstRowFallback = false;
        foreach (var tab in _tabs.Where(tab => CatalogTargetKeysEqual(state.Key, CreateCatalogTargetKey(tab.Workspace))))
        {
            var previousDefault = tab.WorkspaceDefaultModel;
            tab.WorkspaceDefaultModel = ResolveCatalogBackedSelection(catalog, previousDefault, out var usedFallback);
            usedFirstRowFallback |= usedFallback;
            if (!Equals(previousDefault, tab.WorkspaceDefaultModel))
            {
                repaired++;
            }

            foreach (var pane in tab.Panes.Where(pane => pane.RestoredSessionId is null && CatalogTargetKeysEqual(state.Key, CreateCatalogTargetKey(GetEffectiveWorkspaceReference(tab, pane)))))
            {
                var previousModel = pane.PreferredModel;
                pane.PreferredModel = ResolveCatalogBackedSelection(catalog, pane.PreferredModel ?? tab.WorkspaceDefaultModel, out var paneUsedFallback);
                usedFirstRowFallback |= paneUsedFallback;
                if (!Equals(previousModel, pane.PreferredModel))
                {
                    repaired++;
                }
            }
        }

        if (repaired > 0)
        {
            MarkShellStateDirty("target model catalog repaired workspace defaults");
        }

        _statusText = usedFirstRowFallback
            ? $"Model catalog loaded for {state.TargetLabel}; no OpenCode default was reported for at least one workspace, so the first catalog row was used."
            : repaired > 0
            ? $"Model catalog loaded for {state.TargetLabel}; repaired {repaired} target-scoped default model selection(s)."
            : $"Model catalog loaded for {state.TargetLabel}.";
    }

    private static OpenCodeModelSelection? ResolveCatalogBackedSelection(
        ZellijSampleModelCatalog catalog,
        OpenCodeModelSelection? preference,
        out bool usedFirstRowFallback)
    {
        usedFirstRowFallback = false;
        if (preference is not null && catalog.TryResolveSelection(preference, out var resolvedPreference))
        {
            return resolvedPreference;
        }

        return catalog.ResolveStartupDefault(out usedFirstRowFallback);
    }

    private static string FormatCatalogFailureReason(ZellijSampleModelCatalog catalog)
    {
        return string.IsNullOrWhiteSpace(catalog.ErrorMessage)
            ? "No catalog failure reason was reported."
            : $"Catalog failure reason: {catalog.ErrorMessage}";
    }

    private static string CreateCatalogFailureRetryGuidance(ZellijSampleModelCatalog catalog)
    {
        return IsHostRuntimeCatalogFailure(catalog.ErrorMessage)
            ? "Retry after checking catalog failure details and host runtime configuration."
            : "Retry after checking catalog failure details, provider configuration, and host runtime configuration.";
    }

    private static bool IsHostRuntimeCatalogFailure(string? errorMessage)
    {
        return !string.IsNullOrWhiteSpace(errorMessage)
            && (errorMessage.Contains("Managed WSL", StringComparison.OrdinalIgnoreCase)
                || errorMessage.Contains("storage root", StringComparison.OrdinalIgnoreCase)
                || errorMessage.Contains("environment-metadata", StringComparison.OrdinalIgnoreCase)
                || errorMessage.Contains("runtime configuration", StringComparison.OrdinalIgnoreCase));
    }

    private async Task<bool> ResolveFreshPaneModelAsync(
        ZellijSampleTab ownerTab,
        ZellijSamplePane pane,
        bool forceRefresh,
        CancellationToken cancellationToken,
        Func<bool>? isCurrent = null)
    {
        if (pane.RestoredSessionId is not null)
        {
            return true;
        }

        var workspace = NormalizeWorkspaceReference(GetEffectiveWorkspaceReference(ownerTab, pane));
        var catalog = await EnsureModelCatalogAsync(workspace, forceRefresh, cancellationToken, isCurrent).ConfigureAwait(true);
        if (isCurrent is not null && !isCurrent())
        {
            return false;
        }

        if (!ownerTab.Panes.Contains(pane)
            || !WorkspaceReferencesEqual(NormalizeWorkspaceReference(GetEffectiveWorkspaceReference(ownerTab, pane)), workspace))
        {
            return false;
        }

        var ownerAndPaneTargetsMatch = CatalogTargetKeysEqual(CreateCatalogTargetKey(ownerTab.Workspace), CreateCatalogTargetKey(workspace));
        if (!catalog.HasRows)
        {
            if (ownerAndPaneTargetsMatch)
            {
                ownerTab.WorkspaceDefaultModel = null;
            }

            pane.PreferredModel = null;
            MarkShellStateDirty("target model catalog cleared unresolved fresh pane model");
            return true;
        }

        if (ownerAndPaneTargetsMatch)
        {
            ownerTab.WorkspaceDefaultModel = ResolveCatalogBackedSelection(catalog, ownerTab.WorkspaceDefaultModel, out _);
        }

        pane.PreferredModel = ResolveCatalogBackedSelection(catalog, pane.PreferredModel ?? ownerTab.WorkspaceDefaultModel, out _);
        MarkShellStateDirty("target model catalog resolved fresh pane model");
        return true;
    }

    private async Task<WorkspaceModelRetargetResult> RetargetWorkspaceModelDefaultsAsync(
        ZellijSampleTab tab,
        ZellijSampleWorkspaceReference workspace,
        long workspaceChangeGeneration,
        Func<bool> isCurrentWorkspaceChange,
        CancellationToken cancellationToken)
    {
        var catalog = await EnsureModelCatalogAsync(workspace, forceRefresh: false, cancellationToken, isCurrentWorkspaceChange).ConfigureAwait(true);
        if (!isCurrentWorkspaceChange())
        {
            return WorkspaceModelRetargetResult.StaleWorkspace;
        }

        if (catalog.HasRows)
        {
            tab.WorkspaceDefaultModel = ResolveCatalogBackedSelection(catalog, tab.WorkspaceDefaultModel, out _);
        }
        else
        {
            tab.WorkspaceDefaultModel = null;
        }

        foreach (var pane in tab.Panes.Where(pane => pane.RestoredSessionId is null))
        {
            var paneWorkspace = NormalizeWorkspaceReference(GetEffectiveWorkspaceReference(tab, pane));
            bool IsCurrentPaneWorkspaceRepair()
            {
                return isCurrentWorkspaceChange()
                    && tab.Panes.Contains(pane)
                    && tab.WorkspaceChangeGeneration == workspaceChangeGeneration
                    && WorkspaceReferencesEqual(NormalizeWorkspaceReference(GetEffectiveWorkspaceReference(tab, pane)), paneWorkspace);
            }

            if (!await ResolveFreshPaneModelAsync(tab, pane, forceRefresh: false, cancellationToken, IsCurrentPaneWorkspaceRepair).ConfigureAwait(true))
            {
                return isCurrentWorkspaceChange()
                    ? WorkspaceModelRetargetResult.StalePane
                    : WorkspaceModelRetargetResult.StaleWorkspace;
            }
        }

        return isCurrentWorkspaceChange()
            ? WorkspaceModelRetargetResult.Applied
            : WorkspaceModelRetargetResult.StaleWorkspace;
    }

    private string CreateUnresolvedModelDefaultStatus(ZellijSampleTab ownerTab, ZellijSampleWorkspaceReference? workspace = null)
    {
        var state = GetCatalogState(workspace ?? ownerTab.Workspace);
        return state.Catalog.Status switch
        {
            ZellijSampleModelCatalogStatus.Loading => $"Start blocked for {ownerTab.Title} while the {state.TargetLabel} model catalog is loading.",
            ZellijSampleModelCatalogStatus.Empty => $"Start blocked for {ownerTab.Title} because OpenCode did not report any provider/model options for {state.TargetLabel}. Retry after checking provider configuration.",
            ZellijSampleModelCatalogStatus.BuiltInSidecarStartupFailed => $"Start blocked for {ownerTab.Title} because built-in OpenCode sidecar startup failed while loading the {state.TargetLabel} model catalog. Restart the app or use a host-level runtime reset before trying built-in sidecar startup again.",
            ZellijSampleModelCatalogStatus.ExternalRuntimeStartupFailed => $"Start blocked for {ownerTab.Title} because the external OpenCode server model catalog failed to load for {state.TargetLabel}. {state.Catalog.ErrorMessage}",
            ZellijSampleModelCatalogStatus.Failed => $"Start blocked for {ownerTab.Title} because model catalog resolution for {state.TargetLabel} failed before applying runtime configuration. {FormatCatalogFailureReason(state.Catalog)} {CreateCatalogFailureRetryGuidance(state.Catalog)}",
            _ => $"Start blocked for {ownerTab.Title} until a catalog-backed workspace default model is selected for {state.TargetLabel}.",
        };
    }

    private async Task StartSeededPanesAsync(CancellationToken cancellationToken, Task? startupCatalogTask = null)
    {
        // The startup operation, not the window, owns this snapshot. Closed panes
        // must become collectible once the one-shot startup work settles.
        var seededPanes = _seededPanes;
        _seededPanes = Array.Empty<ZellijSamplePane>();
        var orderedSeededPanes = seededPanes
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
        var blockedFreshPanes = new List<(ZellijSamplePane Pane, ZellijSampleTab OwnerTab)>();
        var catalogDeferredFreshPanes = new List<(ZellijSamplePane Pane, ZellijSampleTab OwnerTab)>();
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

            if (NeedsFreshModelCatalogResolution(pane))
            {
                catalogDeferredFreshPanes.Add((pane, ownerTab));
                continue;
            }

            candidates.Add(pane);
        }

        var initialResults = await Task.WhenAll(candidates.Select(StartSeededPaneAsync)).ConfigureAwait(true);
        var deferredResults = Array.Empty<(ZellijSamplePane Pane, bool Started)>();
        if (startupCatalogTask is not null)
        {
            await startupCatalogTask.ConfigureAwait(true);
            var repairedDeferredCandidates = new List<ZellijSamplePane>();
            foreach (var (pane, ownerTab) in catalogDeferredFreshPanes)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (_shutdownStarted)
                {
                    _statusText = "Default pane startup stopped because sample host shutdown has started.";
                    return;
                }

                if (!TryFindPaneOwner(pane, out _))
                {
                    skipped++;
                    _statusText = $"Skipped startup for removed sample pane {pane.Title}.";
                    continue;
                }

                await ResolveFreshPaneModelAsync(ownerTab, pane, forceRefresh: false, cancellationToken).ConfigureAwait(true);
                if (NeedsExplicitFreshModel(pane))
                {
                    MarkPaneCatalogBootstrapBlocked(pane, GetCatalogState(GetEffectiveWorkspaceReference(ownerTab, pane)).Catalog, CreateUnresolvedModelDefaultStatus(ownerTab, GetEffectiveWorkspaceReference(ownerTab, pane)));
                    blockedFreshPanes.Add((pane, ownerTab));
                    continue;
                }

                repairedDeferredCandidates.Add(pane);
            }

            deferredResults = await Task.WhenAll(repairedDeferredCandidates.Select(StartSeededPaneAsync)).ConfigureAwait(true);
        }

        var results = initialResults.Concat(deferredResults).ToArray();
        var started = results.Count(static result => result.Started);
        skipped += results.Count(static result => !result.Started && !result.Pane.StartupFailed);
        var runtimeStartupFailedPanes = results
            .Where(static result => !result.Started && HasRuntimeStartupFailed(result.Pane))
            .Select(static result => result.Pane.Title)
            .Concat(blockedFreshPanes.Where(static result => HasRuntimeStartupFailed(result.Pane)).Select(static result => result.Pane.Title))
            .ToArray();
        var externalRuntimeStartupFailedPanes = results
            .Where(static result => !result.Started && HasExternalRuntimeStartupFailed(result.Pane))
            .Select(static result => result.Pane.Title)
            .Concat(blockedFreshPanes.Where(static result => HasExternalRuntimeStartupFailed(result.Pane)).Select(static result => result.Pane.Title))
            .ToArray();
        var configurationBlockedPanes = results
            .Where(static result => !result.Started && result.Pane.StartupFailureKind == ZellijSampleStartupFailureKind.ConfigurationBlocked)
            .Select(static result => result.Pane.Title)
            .Concat(blockedFreshPanes.Where(static result => result.Pane.StartupFailureKind == ZellijSampleStartupFailureKind.ConfigurationBlocked).Select(static result => result.Pane.Title))
            .ToArray();
        var failedPanes = runtimeStartupFailedPanes.Concat(externalRuntimeStartupFailedPanes).Concat(configurationBlockedPanes).ToArray();

        if (failedPanes.Length > 0)
        {
            if (runtimeStartupFailedPanes.Length > 0 && externalRuntimeStartupFailedPanes.Length == 0 && configurationBlockedPanes.Length == 0 && blockedFreshPanes.Any(static result => HasRuntimeStartupFailed(result.Pane)))
            {
                var firstBlocked = blockedFreshPanes[0];
                _statusText = $"Default pane startup blocked {runtimeStartupFailedPanes.Length} pane(s) after built-in sidecar catalog bootstrap failed. {CreateUnresolvedModelDefaultStatus(firstBlocked.OwnerTab, GetEffectiveWorkspaceReference(firstBlocked.OwnerTab, firstBlocked.Pane))}";
                return;
            }

            if (externalRuntimeStartupFailedPanes.Length > 0 && runtimeStartupFailedPanes.Length == 0 && configurationBlockedPanes.Length == 0 && blockedFreshPanes.Any(static result => HasExternalRuntimeStartupFailed(result.Pane)))
            {
                var firstBlocked = blockedFreshPanes[0];
                _statusText = $"Default pane startup blocked {externalRuntimeStartupFailedPanes.Length} pane(s) after external OpenCode server catalog bootstrap failed. {CreateUnresolvedModelDefaultStatus(firstBlocked.OwnerTab, GetEffectiveWorkspaceReference(firstBlocked.OwnerTab, firstBlocked.Pane))}";
                return;
            }

            if (runtimeStartupFailedPanes.Length == 0 && externalRuntimeStartupFailedPanes.Length == 0 && configurationBlockedPanes.Length > 0)
            {
                var blockReason = blockedFreshPanes.Count > 0
                    ? CreateUnresolvedModelDefaultStatus(blockedFreshPanes[0].OwnerTab, GetEffectiveWorkspaceReference(blockedFreshPanes[0].OwnerTab, blockedFreshPanes[0].Pane))
                    : "Check workspace paths and pane configuration before starting again.";
                _statusText = $"Default pane startup blocked {configurationBlockedPanes.Length} pane(s) until configuration is resolved. {blockReason}";
                return;
            }

            var runtimeFailureCount = runtimeStartupFailedPanes.Length + externalRuntimeStartupFailedPanes.Length;
            var runtimeFailureTitles = string.Join(", ", runtimeStartupFailedPanes.Concat(externalRuntimeStartupFailedPanes));
            _statusText = configurationBlockedPanes.Length > 0
                ? $"Default pane startup finished with {started} started, {runtimeFailureCount} failed ({runtimeFailureTitles}), {configurationBlockedPanes.Length} configuration-blocked ({string.Join(", ", configurationBlockedPanes)}), and {skipped} skipped."
                : $"Default pane startup finished with {started} started, {runtimeFailureCount} failed ({runtimeFailureTitles}), and {skipped} skipped.";
            await ShowSeededStartupFailuresAsync(results.Where(static result => !result.Started && (HasRuntimeStartupFailed(result.Pane) || HasExternalRuntimeStartupFailed(result.Pane))).Select(static result => result.Pane)).ConfigureAwait(true);
            return;
        }

        _statusText = $"Default pane startup finished with {started} started and {skipped} skipped.";

        async Task<(ZellijSamplePane Pane, bool Started)> StartSeededPaneAsync(ZellijSamplePane pane)
        {
            var paneStarted = await StartPaneAsync(pane, cancellationToken, allowCatalogRefresh: false, showFailureDialog: false).ConfigureAwait(true);
            return (pane, paneStarted);
        }
    }

    private async Task<bool> StartPaneAsync(
        ZellijSamplePane pane,
        CancellationToken cancellationToken = default,
        bool allowCatalogRefresh = true,
        bool showFailureDialog = false)
    {
        if (TryBlockShutdownStarted($"Start {pane.Title}"))
        {
            return false;
        }

        if (TryBlockPaneWorkspaceRemovalPending(pane, "Start"))
        {
            return false;
        }

        var paneId = pane.Id;
        var ownerTabId = TryFindPaneOwner(pane, out var startOwnerTab) ? startOwnerTab.Id : string.Empty;
        if (!TryBeginPaneOperation(pane, ZellijSamplePaneOperationKind.Starting, out var operationGeneration))
        {
            return false;
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (TryFindPaneOwner(pane, out var catalogOwnerTab) && NeedsFreshModelCatalogResolution(pane))
            {
                await ResolveFreshPaneModelAsync(catalogOwnerTab, pane, forceRefresh: allowCatalogRefresh, cancellationToken).ConfigureAwait(true);
            }

            if (!ConfigurePaneForStart(pane.Id, out var errorMessage))
            {
                _statusText = errorMessage ?? string.Empty;
                MarkPaneCatalogBootstrapBlocked(pane, GetCatalogState(GetEffectiveWorkspaceReference(FindPaneOwner(pane), pane)).Catalog, errorMessage);
                if (showFailureDialog)
                {
                    await ShowPaneStartupFailureAsync(pane).ConfigureAwait(true);
                }

                return false;
            }

            _statusText = $"Starting {pane.Title}...";
            await pane.ResetControlAsync(pane.Control, cancellationToken).ConfigureAwait(true);
            if (!IsCurrentPaneOperation(ownerTabId, paneId, operationGeneration))
            {
                StaleHydrationDropCountForTesting++;
                return false;
            }

            await pane.StartControlAsync(pane.Control, cancellationToken).ConfigureAwait(true);
            if (!TryGetCurrentPaneOperation(ownerTabId, paneId, operationGeneration, out _, out var currentPane))
            {
                StaleHydrationDropCountForTesting++;
                return false;
            }

            pane = currentPane;
            pane.IsStarted = true;
            ClearPaneStartupFailure(pane);
            pane.HasRaisedError = false;
            pane.LastRaisedErrorMessage = null;
            TrackPaneSessionIdentity(pane);
            MarkShellStateDirty($"pane started {pane.Id}", ShellStateSaveUrgency.Immediate);
            _statusText = FormatStatusWithWorkspaceWarning(
                $"Started {pane.Title} with workspace '{pane.AppliedWorkspacePath}'.",
                TryGetWorkspaceSuccessWarning(pane.AppliedWorkspace ?? GetEffectiveWorkspaceReference(FindPaneOwner(pane), pane)));
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            if (!TryGetCurrentPaneOperation(ownerTabId, paneId, operationGeneration, out _, out pane))
            {
                StaleHydrationDropCountForTesting++;
                throw;
            }

            pane.IsStarted = false;
            ClearPaneStartupFailure(pane);
            _statusText = $"Canceled startup for {pane.Title}.";
            throw;
        }
        catch (Exception ex)
        {
            if (!TryGetCurrentPaneOperation(ownerTabId, paneId, operationGeneration, out _, out pane))
            {
                StaleHydrationDropCountForTesting++;
                return false;
            }

            pane.IsStarted = false;
            MarkPaneRuntimeStartupFailed(pane, ex);
            _statusText = $"Failed to start {pane.Title}: {ex.Message}";
            if (showFailureDialog)
            {
                await ShowPaneStartupFailureAsync(pane).ConfigureAwait(true);
            }

            return false;
        }
        finally
        {
            try
            {
                if (pane.IsSubagentSlot)
                {
                    await ReconfigureSubagentSlotAfterStartupAssignmentChangesAsync(ownerTabId, paneId, operationGeneration, cancellationToken).ConfigureAwait(true);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                _statusText = $"Canceled reassigned startup restart for {pane.Title}.";
            }
            catch (Exception ex)
            {
                if (TryGetCurrentPaneOperation(ownerTabId, paneId, operationGeneration, out _, out var currentPane))
                {
                    currentPane.IsStarted = false;
                    MarkPaneRuntimeStartupFailed(currentPane, ex);
                    _statusText = $"Failed to restart {currentPane.Title} for reassigned subagent session: {ex.Message}";
                }
            }

            EndPaneOperation(pane, operationGeneration);
            RequestRender("pane startup finished", preserveStatus: true);
        }
    }

    private async Task ReconfigureSubagentSlotAfterStartupAssignmentChangesAsync(
        string ownerTabId,
        string paneId,
        long operationGeneration,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 8; attempt++)
        {
            if (!TryGetCurrentPaneOperation(ownerTabId, paneId, operationGeneration, out _, out var pane)
                || !pane.PendingStartupReconfigure
                || !pane.IsSubagentSlot
                || pane.SubagentSessionReference is null)
            {
                return;
            }

            pane.PendingStartupReconfigure = false;
            if (pane.IsStarted)
            {
                pane.IsStarted = false;
            }

            ReassertSubagentSlotStartupTarget(pane);
            if (!ConfigurePaneForStart(pane.Id, out var errorMessage))
            {
                _statusText = errorMessage ?? string.Empty;
                return;
            }

            await pane.ResetControlAsync(pane.Control, cancellationToken).ConfigureAwait(true);
            if (!TryGetCurrentPaneOperation(ownerTabId, paneId, operationGeneration, out _, out pane))
            {
                StaleHydrationDropCountForTesting++;
                return;
            }

            await pane.StartControlAsync(pane.Control, cancellationToken).ConfigureAwait(true);
            if (!TryGetCurrentPaneOperation(ownerTabId, paneId, operationGeneration, out _, out pane))
            {
                StaleHydrationDropCountForTesting++;
                return;
            }

            pane.IsStarted = true;
            ClearPaneStartupFailure(pane);
            pane.HasRaisedError = false;
            pane.LastRaisedErrorMessage = null;
            TrackPaneSessionIdentity(pane);
            MarkShellStateDirty($"subagent pane startup reassigned {pane.Id}", ShellStateSaveUrgency.Immediate);
            _statusText = $"Restarted {pane.Title} for reassigned subagent session {pane.RestoredSessionId}.";
        }
    }

    private void ReassertSubagentSlotStartupTarget(ZellijSamplePane slot)
    {
        if (!slot.IsSubagentSlot || slot.SubagentSessionReference is not { } reference)
        {
            return;
        }

        slot.RestoredSessionId = reference.SessionId;
        slot.SessionRunTarget = ToRunTargetState(reference);
        if (!string.IsNullOrWhiteSpace(slot.SubagentSourcePaneId)
            && TryFindPaneById(slot.SubagentSourcePaneId, out var sourcePane)
            && sourcePane.RestoredSessionBinding is not null)
        {
            slot.RestoredSessionBinding = sourcePane.RestoredSessionBinding;
            return;
        }

        if (TryFindPaneOwner(slot, out var ownerTab))
        {
            slot.RestoredSessionBinding = CreateSessionBindingForWorkspace(GetEffectiveWorkspaceReference(ownerTab, slot));
        }
    }

    private Task ShowPaneStartupFailureAsync(ZellijSamplePane pane)
    {
        var message = HasRuntimeStartupFailed(pane)
            ? $"{pane.Title} did not start. The pane is off; restart the app or use a host-level runtime reset before trying built-in sidecar startup again."
            : HasExternalRuntimeStartupFailed(pane)
            ? $"{pane.Title} did not start. The pane is off; check the external OpenCode server endpoint/path, then try startup again."
            : $"{pane.Title} did not start because configuration is not ready. The pane is off; resolve the model catalog/default or workspace configuration, then start it again.";
        return ShowModalMessageAsync(new ZellijSampleModalMessage(
            $"Failed to start {pane.Title}",
            message,
            pane.LastStartupErrorDetails ?? CreateStartupFailureDetails(pane, null, _statusText)));
    }

    private Task ShowPaneWorkspaceSwitchFailureAsync(ZellijSamplePane pane, ZellijSampleWorkspaceReference attemptedWorkspace)
    {
        var message = HasRuntimeStartupFailed(pane)
            ? $"{pane.Title} could not switch to workspace '{attemptedWorkspace.DisplayLabel}'. The pane is off on that attempted target; restart the app or use a host-level runtime reset before trying built-in sidecar startup again."
            : HasExternalRuntimeStartupFailed(pane)
            ? $"{pane.Title} could not switch to workspace '{attemptedWorkspace.DisplayLabel}'. The pane is off on that attempted external endpoint target; check the external OpenCode server endpoint/path, then try startup again."
            : $"{pane.Title} could not switch to workspace '{attemptedWorkspace.DisplayLabel}'. The pane is off; resolve the model catalog/default or workspace configuration, then start it again.";
        return ShowModalMessageAsync(new ZellijSampleModalMessage(
            $"Failed to switch {pane.Title} workspace",
            message,
            pane.LastStartupErrorDetails ?? CreateStartupFailureDetails(pane, null, _statusText)));
    }

    private Task ShowSeededStartupFailuresAsync(IEnumerable<ZellijSamplePane> failedPanes)
    {
        var failures = failedPanes.ToArray();
        if (failures.Length == 0)
        {
            return Task.CompletedTask;
        }

        var titles = string.Join(", ", failures.Select(static pane => pane.Title));
        var details = string.Join(
            Environment.NewLine + Environment.NewLine + "---" + Environment.NewLine + Environment.NewLine,
            failures.Select(pane => pane.LastStartupErrorDetails ?? CreateStartupFailureDetails(pane, null, _statusText)));
        return ShowModalMessageAsync(new ZellijSampleModalMessage(
            "Default pane startup failures",
            failures.All(HasRuntimeStartupFailed)
                ? $"{failures.Length} seeded pane(s) failed to start after the parallel startup attempt completed: {titles}. Failed panes are off; restart the app or use a host-level runtime reset before trying built-in sidecar startup again."
                : failures.All(HasExternalRuntimeStartupFailed)
                ? $"{failures.Length} seeded pane(s) failed to start after the parallel startup attempt completed: {titles}. Failed external endpoint panes are off; check the external OpenCode server endpoint/path, then try startup again."
                : $"{failures.Length} seeded pane(s) failed to start after the parallel startup attempt completed: {titles}. Failed built-in sidecar panes require app restart or a host-level runtime reset; external endpoint panes can be retried after checking the external OpenCode server endpoint/path.",
            details));
    }

    private string CreateStartupFailureDetails(
        ZellijSamplePane pane,
        Exception? exception,
        string? message = null,
        CatalogResolutionFailureContext? catalogResolution = null)
    {
        var configuration = pane.Control.RuntimeConfiguration;
        var builder = new StringBuilder();
        builder.AppendLine($"Pane: {pane.Title} ({pane.Id})");
        if (TryFindPaneOwner(pane, out var ownerTab))
        {
            builder.AppendLine($"Workspace: {ownerTab.Title} ({ownerTab.Id})");
            builder.AppendLine($"Workspace path: {ownerTab.WorkspacePath}");
        }

        builder.AppendLine($"Pane workspace override: {pane.WorkspaceOverride ?? "(none)"}");
        builder.AppendLine($"Applied workspace path: {pane.AppliedWorkspacePath ?? "(none)"}");
        if (catalogResolution is not null)
        {
            AppendCatalogResolutionDetails(builder, catalogResolution.Workspace, catalogResolution.Catalog);
            builder.AppendLine("Previously applied runtime configuration (if any; catalog resolution failed before applying the desired runtime configuration):");
        }

        builder.AppendLine($"App base path: {AppContext.BaseDirectory}");
        builder.AppendLine($"Pane storage root: {_paneStorageRoot ?? "(disabled)"}");
        if (configuration is not null)
        {
            builder.AppendLine($"Runtime workspace path: {configuration.WorkspacePath}");
            builder.AppendLine($"Runtime acquisition: {configuration.AcquisitionKind}");
            builder.AppendLine($"Runtime target: {configuration.ExecutionTarget?.Kind.ToString() ?? "CurrentProcess"}");
            builder.AppendLine($"Runtime target authority: {configuration.ExecutionTarget?.Authority ?? "(none)"}");
            builder.AppendLine($"Runtime target server path: {configuration.ExecutionTarget?.WorkspacePath ?? "(none)"}");
            builder.AppendLine($"Runtime server endpoint: {(configuration.ServerEndpoint is null ? "runtime-owned or built-in sidecar" : "host-supplied endpoint")}");
            if (configuration.ServerEndpoint is not null)
            {
                builder.AppendLine($"Runtime external endpoint URL: {configuration.ServerEndpoint}");
                builder.AppendLine($"Runtime external server path: {configuration.ServerWorkspacePath ?? "(none)"}");
            }

            builder.AppendLine($"Runtime hostname: {configuration.Hostname}");
            builder.AppendLine($"Runtime port: {configuration.Port}");
            builder.AppendLine($"Runtime pure mode: {configuration.PureMode}");
            builder.AppendLine($"Runtime existing session: {configuration.ExistingSessionId ?? "(none)"}");
            builder.AppendLine($"Runtime create session on start: {configuration.CreateSessionOnStart}");
            builder.AppendLine($"Runtime restore latest autosave: {configuration.RestoreLatestAutosaveOnStart}");
            builder.AppendLine($"Runtime preferred model: {FormatModelSelection(configuration.PreferredModel)}");
            builder.AppendLine($"Runtime preferred agent: {configuration.PreferredAgent ?? "(none)"}");
        }
        else
        {
            builder.AppendLine("Runtime configuration: (not applied)");
        }

        builder.AppendLine($"Message: {message ?? exception?.Message ?? "Startup failed."}");
        if (exception is not null)
        {
            builder.AppendLine("Exception:");
            builder.AppendLine(exception.ToString());
        }

        return builder.ToString();
    }

    private static void AppendCatalogResolutionDetails(
        StringBuilder builder,
        ZellijSampleWorkspaceReference workspace,
        ZellijSampleModelCatalog catalog)
    {
        var normalizedWorkspace = NormalizeWorkspaceReference(workspace);
        builder.AppendLine("Catalog resolution target used before runtime configuration was applied:");
        builder.AppendLine($"Desired/effective catalog target label: {normalizedWorkspace.TargetLabel}");
        builder.AppendLine($"Desired/effective catalog acquisition: {normalizedWorkspace.AcquisitionKind}");
        builder.AppendLine($"Desired/effective catalog target kind: {normalizedWorkspace.TargetKind}");
        builder.AppendLine($"Desired/effective catalog authority: {normalizedWorkspace.Authority ?? "(none)"}");
        builder.AppendLine($"Desired/effective catalog display path: {normalizedWorkspace.DisplayPath}");
        builder.AppendLine($"Desired/effective catalog server path: {normalizedWorkspace.ServerPath}");
        builder.AppendLine($"Desired/effective catalog server endpoint: {normalizedWorkspace.ServerEndpoint?.ToString() ?? "(none)"}");
        builder.AppendLine($"Catalog status: {catalog.Status}");
        builder.AppendLine($"Catalog failure reason: {catalog.ErrorMessage ?? "(none)"}");
    }

    private static string FormatModelSelection(OpenCodeModelSelection? selection)
    {
        return selection is null
            ? "(none)"
            : string.IsNullOrWhiteSpace(selection.Variant)
                ? $"{selection.ProviderId}/{selection.ModelId}"
                : $"{selection.ProviderId}/{selection.ModelId} ({selection.Variant})";
    }

    private async Task ResetPaneAsync(ZellijSamplePane pane)
    {
        if (TryBlockShutdownStarted($"Reset {pane.Title}"))
        {
            return;
        }

        if (TryBlockPaneWorkspaceRemovalPending(pane, "Reset"))
        {
            return;
        }

        if (!IsMonitorChildPane(pane) && !await CloseOwnedSubagentSlotsForSourcePaneAsync(pane, $"Reset {pane.Title}").ConfigureAwait(true))
        {
            return;
        }

        ClearControlledSubagentNavigationPanesForSource(pane);

        var paneId = pane.Id;
        var ownerTabId = TryFindPaneOwner(pane, out var resetOwnerTab) ? resetOwnerTab.Id : string.Empty;
        if (!TryBeginPaneOperation(pane, ZellijSamplePaneOperationKind.Resetting, out var operationGeneration))
        {
            return;
        }

        try
        {
            _statusText = $"Resetting {pane.Title}...";
            await pane.ResetControlAsync(pane.Control, CancellationToken.None).ConfigureAwait(true);
            if (!TryGetCurrentPaneOperation(ownerTabId, paneId, operationGeneration, out _, out var currentPane))
            {
                StaleHydrationDropCountForTesting++;
                return;
            }

            pane = currentPane;
            pane.IsStarted = false;
            ClearPaneStartupFailure(pane);
            pane.HasSubmittedPromptInCurrentRun = false;
            ClearSourceConversationHistory(pane);
            pane.HasRecordedUserPrompt = false;
            pane.RestoredSessionId = null;
            pane.SessionRunTarget = null;
            pane.RestoredSessionBinding = null;
            ClearControlledSubagentNavigationPane(pane);
            pane.ObservedActiveSessionInCurrentRun = false;
            pane.LastKnownSessionState = OpenCodeSessionState.Uninitialized;
            pane.LastKnownSessionStatusText = "Not started";
            pane.HasPendingApprovalRequest = false;
            pane.HasPendingQuestionRequest = false;
            pane.HasRaisedError = false;
            pane.HasUnreadOperatorInput = false;
            pane.LastRaisedErrorMessage = null;
            ClearPromptDraftSnapshot(pane);
            ConfigurePaneForDisplay(pane, force: true);
            _statusText = $"Reset {pane.Title}; no pane was killed or archived by the sample shell.";
            MarkShellStateDirty($"pane reset {pane.Id}", ShellStateSaveUrgency.Immediate);
        }
        catch (Exception ex)
        {
            if (!TryGetCurrentPaneOperation(ownerTabId, paneId, operationGeneration, out _, out pane))
            {
                StaleHydrationDropCountForTesting++;
                return;
            }

            _statusText = $"Failed to reset {pane.Title}: {ex.Message}";
        }
        finally
        {
            EndPaneOperation(pane, operationGeneration);
        }
    }

    private async Task ClosePaneAsync(
        ZellijSamplePane pane,
        Func<ZellijSampleTab, ZellijSamplePane, bool>? shouldRemoveAfterShutdown = null,
        Func<ZellijSampleTab, ZellijSamplePane, bool>? removalCanceledAfterShutdown = null)
    {
        if (TryBlockShutdownStarted($"Close {pane.Title}"))
        {
            UpdatePaneButtons(pane);
            return;
        }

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

        if (!IsMonitorChildPane(pane) && !await CloseOwnedSubagentSlotsForSourcePaneAsync(pane, $"Close {pane.Title}").ConfigureAwait(true))
        {
            UpdatePaneButtons(pane);
            return;
        }

        ClearControlledSubagentNavigationPanesForSource(pane);

        var tab = FindPaneOwner(pane);
        var fallbackStackSelection = FindStackSelectionAfterRemoval(tab, pane.Id);
        if (!pane.IsStarted)
        {
            ClearPromptDraftSnapshot(pane);
            tab.Panes.Remove(pane);
            ForgetRemovedPaneSubagentState(pane);
            ApplyStackSelection(tab, fallbackStackSelection);
            RequestRender("not-started pane closed");
            _statusText = $"Closed not-started sample pane {pane.Title}. No runtime shutdown, archive, or delete was performed.";
            MarkShellStateDirty($"not-started pane closed {pane.Id}", ShellStateSaveUrgency.Immediate);
            return;
        }

        var tabId = tab.Id;
        var paneId = pane.Id;
        var closeGeneration = BeginPaneOperation(pane, ZellijSamplePaneOperationKind.Closing);
        RequestRender("pane close pending");
        try
        {
            _statusText = $"Closing {pane.Title}; gracefully shutting down the started control first.";
            await pane.ShutdownControlAsync(pane.Control, CancellationToken.None).ConfigureAwait(true);
            if (!TryGetCurrentPaneOperation(tabId, paneId, closeGeneration, out var currentTab, out var currentPane))
            {
                StaleHydrationDropCountForTesting++;
                return;
            }

            currentPane.IsStarted = false;
            EndPaneOperation(currentPane, closeGeneration);
            if (shouldRemoveAfterShutdown is not null && !shouldRemoveAfterShutdown(currentTab, currentPane))
            {
                if (removalCanceledAfterShutdown?.Invoke(currentTab, currentPane) != true)
                {
                    RequestRender("pane close canceled after shutdown");
                    _statusText = $"Kept {currentPane.Title} because newer state superseded the pending close; restarting the pane if it is still active.";
                    MarkShellStateDirty($"pane close canceled {paneId}", ShellStateSaveUrgency.Immediate);
                }

                return;
            }

            var stackSelectionAfterClose = FindStackSelectionAfterRemoval(currentTab, paneId, fallbackStackSelection);
            ClearPromptDraftSnapshot(currentPane);
            currentTab.Panes.Remove(currentPane);
            ForgetRemovedPaneSubagentState(currentPane);
            ApplyStackSelection(currentTab, stackSelectionAfterClose);
            RequestRender("pane closed");
            _statusText = $"Closed {currentPane.Title} after successful control shutdown. No archive, delete, or runtime kill was performed.";
            MarkShellStateDirty($"pane closed {paneId}", ShellStateSaveUrgency.Immediate);
        }
        catch (Exception ex)
        {
            if (!TryGetCurrentPaneOperation(tabId, paneId, closeGeneration, out _, out var currentPane))
            {
                StaleHydrationDropCountForTesting++;
                return;
            }

            EndPaneOperation(currentPane, closeGeneration);
            RequestRender("pane close failed");
            _statusText = $"Failed to close {currentPane.Title}: shutdown failed and the pane was kept. No archive, delete, or runtime kill was performed. {ex.Message}";
        }
    }

    private (string StackGroupId, string PaneId)? FindStackSelectionAfterRemoval(
        ZellijSampleTab tab,
        string paneId,
        (string StackGroupId, string PaneId)? fallbackSelection)
    {
        var currentArrangement = ArrangeTab(tab);
        var currentSelection = FindStackSelectionAfterRemoval(tab, currentArrangement.Root, paneId);
        if (currentSelection is null
            || fallbackSelection is null
            || !string.Equals(currentSelection.Value.StackGroupId, fallbackSelection.Value.StackGroupId, StringComparison.Ordinal))
        {
            return currentSelection;
        }

        return tab.SelectedStackedPaneIds.TryGetValue(currentSelection.Value.StackGroupId, out var selectedPaneId)
            && !string.Equals(selectedPaneId, paneId, StringComparison.Ordinal)
            ? null
            : currentSelection;
    }

    private long BeginPaneOperation(ZellijSamplePane pane, ZellijSamplePaneOperationKind operationKind)
    {
        var operationGeneration = unchecked(pane.OperationGeneration + 1);
        pane.OperationGeneration = operationGeneration;
        pane.OperationKind = operationKind;
        pane.IsOperationInProgress = true;
        UpdatePaneButtons(pane);
        return operationGeneration;
    }

    private bool TryBeginPaneOperation(ZellijSamplePane pane, ZellijSamplePaneOperationKind operationKind, out long operationGeneration)
    {
        if (pane.IsOperationInProgress)
        {
            _statusText = $"{pane.Title} already has a pane operation in progress.";
            operationGeneration = pane.OperationGeneration;
            return false;
        }

        operationGeneration = BeginPaneOperation(pane, operationKind);
        return true;
    }

    private void EndPaneOperation(string paneId, long operationGeneration)
    {
        if (TryFindPaneById(paneId, out var pane))
        {
            EndPaneOperation(pane, operationGeneration);
        }
    }

    private void EndPaneOperation(ZellijSamplePane pane, long operationGeneration)
    {
        if (pane.OperationGeneration != operationGeneration)
        {
            return;
        }

        pane.IsOperationInProgress = false;
        pane.OperationKind = ZellijSamplePaneOperationKind.None;
        UpdatePaneButtons(pane);
    }

    private bool IsCurrentPaneOperation(string tabId, string paneId, long operationGeneration)
    {
        return TryGetCurrentPaneOperation(tabId, paneId, operationGeneration, out _, out _);
    }

    private bool TryGetCurrentPaneOperation(string tabId, string paneId, long operationGeneration, out ZellijSampleTab tab, out ZellijSamplePane pane)
    {
        tab = FindTabByIdOrDefault(tabId)!;
        pane = null!;
        if (tab is null)
        {
            return false;
        }

        pane = tab.Panes.FirstOrDefault(candidate => string.Equals(candidate.Id, paneId, StringComparison.Ordinal))!;
        return pane is not null
            && pane.OperationGeneration == operationGeneration
            && pane.IsOperationInProgress;
    }

    private void ClearPaneOperations(IReadOnlyList<PaneOperationSnapshot> operations)
    {
        foreach (var operation in operations)
        {
            EndPaneOperation(operation.PaneId, operation.OperationGeneration);
        }
    }

    private async Task<IReadOnlyList<Exception>> ShutdownPanesWithBoundedConcurrencyAsync(
        IReadOnlyList<PaneOperationSnapshot> operations,
        ZellijSamplePaneOperationKind expectedOperationKind,
        CancellationToken cancellationToken)
    {
        if (operations.Count == 0)
        {
            return Array.Empty<Exception>();
        }

        using var gate = new SemaphoreSlim(MaxConcurrentPaneShutdowns, MaxConcurrentPaneShutdowns);
        var failures = new List<Exception>();
        var failureLock = new object();
        var tasks = operations.Select(ShutdownOneAsync).ToArray();
        await Task.WhenAll(tasks).ConfigureAwait(true);
        return failures;

        async Task ShutdownOneAsync(PaneOperationSnapshot operation)
        {
            await gate.WaitAsync(cancellationToken).ConfigureAwait(true);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!TryFindPaneById(operation.PaneId, out var pane)
                    || pane.OperationGeneration != operation.OperationGeneration
                    || pane.OperationKind != expectedOperationKind)
                {
                    StaleHydrationDropCountForTesting++;
                    return;
                }

                await pane.ShutdownControlAsync(pane.Control, cancellationToken).ConfigureAwait(true);
                if (!TryFindPaneById(operation.PaneId, out pane)
                    || pane.OperationGeneration != operation.OperationGeneration
                    || pane.OperationKind != expectedOperationKind)
                {
                    StaleHydrationDropCountForTesting++;
                    return;
                }

                pane.IsStarted = false;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                var title = TryFindPaneById(operation.PaneId, out var pane) ? pane.Title : operation.PaneId;
                lock (failureLock)
                {
                    failures.Add(new InvalidOperationException($"Failed to shut down pane {title} ({operation.PaneId}).", ex));
                }
            }
            finally
            {
                gate.Release();
            }
        }
    }

    private void UpdatePaneButtons(ZellijSamplePane pane)
    {
        var closeButton = pane.CurrentCloseButton;
        var workspaceButton = pane.CurrentWorkspaceButton;
        var renameButton = pane.CurrentRenameButton;
        var resetWorkspaceButton = pane.CurrentResetWorkspaceButton;
        var hasOwner = TryFindPaneOwner(pane, out var ownerTab);
        var removalPending = hasOwner && IsWorkspaceRemovalPending(ownerTab);
        var canResetToTabDefault = hasOwner && CanResetPaneWorkspaceToTabDefault(ownerTab, pane);

        if (closeButton is not null)
        {
            closeButton.IsEnabled = !removalPending && !pane.IsOperationInProgress;
        }

        if (workspaceButton is not null)
        {
            workspaceButton.IsEnabled = !removalPending && !pane.IsOperationInProgress;
            workspaceButton.IsVisible = IsWorkspaceEditAffordanceVisible(pane);
        }

        if (renameButton is not null)
        {
            renameButton.IsEnabled = !removalPending && !pane.IsOperationInProgress;
        }

        if (resetWorkspaceButton is not null)
        {
            resetWorkspaceButton.IsEnabled = canResetToTabDefault && !removalPending && !pane.IsOperationInProgress;
            resetWorkspaceButton.IsVisible = IsWorkspaceEditAffordanceVisible(pane) && canResetToTabDefault;
        }
    }

    private void UpdatePaneToolbarDetail(ZellijSamplePane pane)
    {
        UpdatePaneToolbarDetail(FindPaneOwner(pane), pane);
    }

    private void UpdatePaneToolbarDetail(ZellijSampleTab tab, ZellijSamplePane pane)
    {
        var removalPending = IsWorkspaceRemovalPending(tab);
        var currentPaneTitle = ResolvePaneHeaderTitleOverride(pane) ?? pane.Title;
        ConfigurePaneHeaderDragSurface(tab, pane);
        var inputs = new PaneToolbarDetailInputs(currentPaneTitle, GetPaneWorkspaceStatusText(tab, pane), NormalizeWorkspaceReference(tab.Workspace).DisplayLabel,
            removalPending, pane.IsOperationInProgress, IsWorkspaceEditAffordanceVisible(pane), CanResetPaneWorkspaceToTabDefault(tab, pane), IsMonitorChildPane(pane),
            GetEffectiveSubagentPanelsMode(pane), pane.SubagentPanelsFixedRecentCount);
        if (pane.Control.ToolbarDetailContent is Grid { Tag: PaneToolbarDetailInputs previous } && previous == inputs)
        {
            return;
        }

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
            Content = "Workspace...",
            IsVisible = IsWorkspaceEditAffordanceVisible(pane),
            IsEnabled = !removalPending && !pane.IsOperationInProgress,
        };
        workspaceButton.Classes.Add("ghost");
        workspaceButton.Classes.Add("headerAction");

        AutomationProperties.SetName(workspaceButton, $"Workspace for {pane.Title}");
        AutomationProperties.SetHelpText(workspaceButton, $"Change workspace target/path. Current target/path: {pathText.Text}");
        ToolTip.SetTip(workspaceButton, $"Change workspace target/path for {pane.Title}. Current: {pathText.Text}");
        workspaceButton.Click += async (_, _) =>
        {
            DismissPaneSessionMenu(pane);
            await ShowWorkspaceDialogAndApplyAsync(pane).ConfigureAwait(true);
        };
        pane.CurrentWorkspaceButton = workspaceButton;

        var renameButton = new Button
        {
            Content = "Rename pane...",
            IsEnabled = !removalPending && !pane.IsOperationInProgress,
        };
        renameButton.Classes.Add("ghost");
        renameButton.Classes.Add("headerAction");
        AutomationProperties.SetName(renameButton, $"Rename pane {currentPaneTitle}");
        AutomationProperties.SetHelpText(renameButton, "Set a custom pane title. Leave the dialog blank to use automatic/default naming.");
        ToolTip.SetTip(renameButton, $"Rename pane {currentPaneTitle}");
        renameButton.Click += async (_, _) =>
        {
            DismissPaneSessionMenu(pane);
            await ShowPaneRenameDialogAndApplyAsync(pane).ConfigureAwait(true);
        };
        pane.CurrentRenameButton = renameButton;

        var canResetToTabDefault = CanResetPaneWorkspaceToTabDefault(tab, pane);
        var resetWorkspaceButton = new Button
        {
            Content = "Tab default",
            IsVisible = IsWorkspaceEditAffordanceVisible(pane) && canResetToTabDefault,
            IsEnabled = canResetToTabDefault && !removalPending && !pane.IsOperationInProgress,
        };
        resetWorkspaceButton.Classes.Add("ghost");
        resetWorkspaceButton.Classes.Add("headerAction");
        AutomationProperties.SetName(resetWorkspaceButton, $"Reset workspace to tab default for {pane.Title}");
        AutomationProperties.SetHelpText(resetWorkspaceButton, $"Reset {pane.Title} to tab default workspace: {NormalizeWorkspaceReference(tab.Workspace).DisplayLabel}");
        ToolTip.SetTip(resetWorkspaceButton, $"Reset workspace to tab default for {pane.Title}: {NormalizeWorkspaceReference(tab.Workspace).DisplayLabel}");
        resetWorkspaceButton.Click += async (_, _) =>
        {
            DismissPaneSessionMenu(pane);
            if (!TryFindPaneOwner(pane, out var ownerTab))
            {
                _statusText = $"Workspace reset for {pane.Title} blocked because the pane is no longer open.";
                return;
            }

            await ChangePaneWorkspaceAsync(pane, ownerTab.Workspace).ConfigureAwait(true);
        };
        pane.CurrentResetWorkspaceButton = resetWorkspaceButton;

        var toolbarDetail = new Grid
        {
            Tag = inputs,
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto"),
            ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
            ColumnSpacing = 4,
            RowSpacing = 10,
            ClipToBounds = true,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Children =
            {
                pathText,
                resetWorkspaceButton,
                workspaceButton,
                renameButton,
            },
        };
        Grid.SetColumn(resetWorkspaceButton, 1);
        Grid.SetColumn(workspaceButton, 2);
        Grid.SetRow(renameButton, 1);
        Grid.SetColumnSpan(renameButton, 3);
        var subagentPanelsSection = CreateSubagentPanelsMenuSection(pane, removalPending);
        Grid.SetRow(subagentPanelsSection, 2);
        Grid.SetColumnSpan(subagentPanelsSection, 3);
        toolbarDetail.Children.Add(subagentPanelsSection);
        AutomationProperties.SetName(toolbarDetail, $"Pane toolbar detail for {pane.Title}");
        pane.Control.ToolbarDetailContent = toolbarDetail;
    }

    private Control CreateSubagentPanelsMenuSection(ZellijSamplePane pane, bool removalPending)
    {
        var mode = GetEffectiveSubagentPanelsMode(pane);
        var selectedCount = pane.SubagentPanelsFixedRecentCount > 0
            ? Math.Clamp(pane.SubagentPanelsFixedRecentCount, SubagentPanelsMinFixedRecentCount, SubagentPanelsMaxFixedRecentCount)
            : SubagentPanelsInitialFixedRecentSelectorValue;
        var offOption = new RadioButton
        {
            Content = "Off",
            GroupName = $"SubagentPanelsMode-{pane.Id}",
            IsChecked = mode == ZellijSampleSubagentPanelsMode.Off,
            IsEnabled = !IsMonitorChildPane(pane),
        };
        AutomationProperties.SetName(offOption, $"Subagent Panels off for {pane.Title}");

        var fixedRecentOption = new RadioButton
        {
            Content = "Fixed recent",
            GroupName = offOption.GroupName,
            IsChecked = mode == ZellijSampleSubagentPanelsMode.FixedRecent,
            IsEnabled = !IsMonitorChildPane(pane),
        };
        AutomationProperties.SetName(fixedRecentOption, $"Subagent Panels fixed recent for {pane.Title}");

        var allActiveOption = new RadioButton
        {
            Content = "All active",
            GroupName = offOption.GroupName,
            IsChecked = mode == ZellijSampleSubagentPanelsMode.AllActive,
            IsEnabled = !IsMonitorChildPane(pane),
        };
        AutomationProperties.SetName(allActiveOption, $"Subagent Panels all active for {pane.Title}");
        AutomationProperties.SetHelpText(allActiveOption, "Uses foreground task tool lifecycle facts only; background or ambiguous child work fails closed.");

        var countSelector = new NumericUpDown
        {
            Minimum = SubagentPanelsMinFixedRecentCount,
            Maximum = SubagentPanelsMaxFixedRecentCount,
            Increment = 1,
            Value = selectedCount,
            MinWidth = 86,
            IsEnabled = fixedRecentOption.IsChecked == true && !IsMonitorChildPane(pane),
        };
        AutomationProperties.SetName(countSelector, $"Fixed recent Subagent Panels count for {pane.Title}");
        AutomationProperties.SetHelpText(countSelector, $"Choose a fixed recent count from {SubagentPanelsMinFixedRecentCount.ToString(CultureInfo.InvariantCulture)} to {SubagentPanelsMaxFixedRecentCount.ToString(CultureInfo.InvariantCulture)}.");
        ToolTip.SetTip(countSelector, $"Fixed recent count ({SubagentPanelsMinFixedRecentCount.ToString(CultureInfo.InvariantCulture)}-{SubagentPanelsMaxFixedRecentCount.ToString(CultureInfo.InvariantCulture)})");

        offOption.IsCheckedChanged += (_, _) => countSelector.IsEnabled = fixedRecentOption.IsChecked == true && !IsMonitorChildPane(pane);
        fixedRecentOption.IsCheckedChanged += (_, _) => countSelector.IsEnabled = fixedRecentOption.IsChecked == true && !IsMonitorChildPane(pane);
        allActiveOption.IsCheckedChanged += (_, _) => countSelector.IsEnabled = fixedRecentOption.IsChecked == true && !IsMonitorChildPane(pane);

        var modeSummary = new TextBlock
        {
            Text = CreateSubagentPanelsModeSummary(pane),
            Foreground = Brush.Parse("#B8C2D0"),
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
        };
        AutomationProperties.SetName(modeSummary, $"Subagent Panels status for {pane.Title}");

        var applyButton = new Button
        {
            Content = "Apply",
            IsEnabled = !IsMonitorChildPane(pane) && !removalPending && !pane.IsOperationInProgress,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        applyButton.Classes.Add("ghost");
        applyButton.Classes.Add("headerAction");
        AutomationProperties.SetName(applyButton, $"Apply Subagent Panels settings for {pane.Title}");
        applyButton.Click += async (_, _) =>
        {
            var selectedMode = allActiveOption.IsChecked == true
                ? ZellijSampleSubagentPanelsMode.AllActive
                : fixedRecentOption.IsChecked == true
                    ? ZellijSampleSubagentPanelsMode.FixedRecent
                    : ZellijSampleSubagentPanelsMode.Off;
            var count = 0;
            if (selectedMode == ZellijSampleSubagentPanelsMode.FixedRecent
                && !TryReadFixedRecentSubagentPanelsCount(countSelector.Value, out count, out var validationMessage))
            {
                _statusText = validationMessage;
                modeSummary.Text = validationMessage;
                AutomationProperties.SetHelpText(modeSummary, validationMessage);
                AutomationProperties.SetHelpText(countSelector, validationMessage);
                ToolTip.SetTip(countSelector, validationMessage);
                countSelector.Focus();
                return;
            }

            DismissPaneSessionMenu(pane);
            await ConfigureSubagentPanelsAsync(pane, selectedMode, count).ConfigureAwait(true);
        };

        var section = new StackPanel
        {
            Spacing = 5,
            Children =
            {
                new TextBlock { Text = "Subagent Panels", FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = Brush.Parse("#B8C2D0") },
                modeSummary,
                offOption,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children = { fixedRecentOption, countSelector },
                },
                allActiveOption,
                new TextBlock
                {
                    Text = "All active opens foreground task panels while pending/running and keeps them for a 5-second finish grace; unsupported background or ambiguous metadata is ignored.",
                    FontSize = 11,
                    Foreground = Brush.Parse("#B8C2D0"),
                    TextWrapping = TextWrapping.Wrap,
                },
                applyButton,
            },
        };
        AutomationProperties.SetName(section, $"Subagent Panels menu section for {pane.Title}");
        return section;
    }

    private static ZellijSampleSubagentPanelsMode GetEffectiveSubagentPanelsMode(ZellijSamplePane pane)
    {
        return pane.SubagentPanelsMode;
    }

    private static string CreateSubagentPanelsModeSummary(ZellijSamplePane pane)
    {
        return GetEffectiveSubagentPanelsMode(pane) switch
        {
            ZellijSampleSubagentPanelsMode.FixedRecent => $"Fixed recent {pane.SubagentPanelsFixedRecentCount.ToString(CultureInfo.InvariantCulture)}; newest child session is shown leftmost.",
            ZellijSampleSubagentPanelsMode.AllActive => "All active foreground task panels; finished tasks close after grace without deleting sessions.",
            _ => "Off; no monitor-only subagent panels are reserved.",
        };
    }

    private void ConfigurePaneHeaderDragSurface(ZellijSampleTab tab, ZellijSamplePane pane)
    {
        pane.Control.HeaderContent = null;
        var headerSurface = pane.Control.FindControl<Grid>("ToolbarTitleRow");
        if (headerSurface is null)
        {
            return;
        }

        headerSurface.Focusable = true;
        headerSurface.Classes.Add("zellijPaneDragSurface");
        headerSurface.ContextMenu = CreatePaneMoveContextMenu(tab, pane);
        AutomationProperties.SetName(headerSurface, $"Pane header drag surface {pane.Title}");
        AutomationProperties.SetHelpText(headerSurface, "Drag this existing pane header/title surface onto another visible pane in the same workspace to swap positions. Buttons and menus in the header are excluded; use Shift+F10 or the context menu for keyboard swap targets.");
        ToolTip.SetTip(headerSurface, $"Drag the {pane.Title} header/title surface onto another pane to swap positions. Use Shift+F10 for swap targets.");

        if (headerSurface.GetValue(PaneDragSurfaceConfiguredProperty))
        {
            return;
        }

        headerSurface.SetValue(PaneDragSurfaceConfiguredProperty, true);
        headerSurface.AddHandler(InputElement.PointerPressedEvent, (_, e) => OnPaneHeaderDragSurfacePointerPressed(pane, e), RoutingStrategies.Tunnel, handledEventsToo: true);
        Key? pendingContextMenuKey = null;
        headerSurface.LostFocus += (_, _) => pendingContextMenuKey = null;
        headerSurface.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            if (!IsPaneHeaderContextMenuKeyDown(e))
            {
                pendingContextMenuKey = null;
                return;
            }

            pendingContextMenuKey = e.Key;
            e.Handled = true;
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
        headerSurface.AddHandler(InputElement.KeyUpEvent, (_, e) =>
        {
            if (pendingContextMenuKey != e.Key)
            {
                pendingContextMenuKey = null;
                return;
            }

            pendingContextMenuKey = null;
            headerSurface.RaiseEvent(new ContextRequestedEventArgs
            {
                RoutedEvent = InputElement.ContextRequestedEvent,
                Source = headerSurface,
            });
            e.Handled = true;
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    private static bool IsPaneHeaderContextMenuKeyDown(KeyEventArgs e)
    {
        return e.Key == Key.Apps || (e.Key == Key.F10 && e.KeyModifiers.HasFlag(KeyModifiers.Shift));
    }

    private ContextMenu CreatePaneMoveContextMenu(ZellijSampleTab tab, ZellijSamplePane sourcePane)
    {
        var visiblePaneIds = CurrentArrangement.VisiblePanes
            .Select(assignment => assignment.Pane.Id)
            .ToHashSet(StringComparer.Ordinal);
        var targets = tab.Panes
            .Where(pane => !string.Equals(pane.Id, sourcePane.Id, StringComparison.Ordinal))
            .Where(pane => visiblePaneIds.Contains(pane.Id))
            .Select(pane =>
            {
                var item = new MenuItem
                {
                    Header = $"Swap with {pane.Title}",
                    IsEnabled = !sourcePane.IsOperationInProgress && !pane.IsOperationInProgress && !IsWorkspaceRemovalPending(tab),
                };
                item.Click += (_, _) => TrySwapPanesInActiveTab(sourcePane.Id, pane.Id, fromDragDrop: false);
                AutomationProperties.SetName(item, $"Swap {sourcePane.Title} with {pane.Title}");
                ToolTip.SetTip(item, $"Move {sourcePane.Title} by swapping with {pane.Title} in the current workspace.");
                return item;
            })
            .ToArray();

        if (targets.Length == 0)
        {
            targets =
            [
                new MenuItem
                {
                    Header = "No visible pane swap targets",
                    IsEnabled = false,
                },
            ];
        }

        return new ContextMenu
        {
            ItemsSource = targets,
        };
    }

    private static bool TryReadFixedRecentSubagentPanelsCount(decimal? value, out int count, out string message)
    {
        if (value is not { } candidate
            || candidate != decimal.Truncate(candidate)
            || candidate < SubagentPanelsMinFixedRecentCount
            || candidate > SubagentPanelsMaxFixedRecentCount)
        {
            count = 0;
            message = CreateInvalidFixedRecentSubagentPanelsCountMessage();
            return false;
        }

        count = (int)candidate;
        message = string.Empty;
        return true;
    }

    private static bool IsValidFixedRecentSubagentPanelsCount(int count)
    {
        return count >= SubagentPanelsMinFixedRecentCount && count <= SubagentPanelsMaxFixedRecentCount;
    }

    private static string CreateInvalidFixedRecentSubagentPanelsCountMessage()
    {
        return $"Subagent Panels fixed recent count must be a whole number from {SubagentPanelsMinFixedRecentCount.ToString(CultureInfo.InvariantCulture)} to {SubagentPanelsMaxFixedRecentCount.ToString(CultureInfo.InvariantCulture)}.";
    }

    private static bool CanResetPaneWorkspaceToTabDefault(ZellijSampleTab tab, ZellijSamplePane pane)
    {
        if (pane.WorkspaceOverrideReference is not null || !string.IsNullOrWhiteSpace(pane.WorkspaceOverride))
        {
            return true;
        }

        return HasPendingWorkspaceChange(tab, pane);
    }

    private async Task ShowWorkspaceDialogAndApplyAsync(ZellijSamplePane pane)
    {
        var selectedWorkspace = await ShowWorkspaceDialogAsync(pane).ConfigureAwait(true);
        if (selectedWorkspace is null)
        {
            return;
        }

        await ChangePaneWorkspaceAsync(pane, selectedWorkspace).ConfigureAwait(true);
    }

    private async Task<ZellijSampleWorkspaceReference?> ShowWorkspaceDialogAsync(ZellijSamplePane pane)
    {
        var dialog = CreatePaneWorkspaceDialog(pane);
        if (PaneWorkspaceDialogOpenedForTesting is { } dialogOpened)
        {
            dialog.Opened += async (_, _) => await dialogOpened(dialog, pane).ConfigureAwait(true);
        }

        return await dialog.ShowDialog<ZellijSampleWorkspaceReference?>(this).ConfigureAwait(true);
    }

    private async Task ShowPaneRenameDialogAndApplyAsync(ZellijSamplePane pane)
    {
        var dialog = CreatePaneRenameDialog(pane);
        if (PaneRenameDialogOpenedForTesting is { } dialogOpened)
        {
            dialog.Opened += async (_, _) => await dialogOpened(dialog, pane).ConfigureAwait(true);
        }

        var title = await dialog.ShowDialog<string?>(this).ConfigureAwait(true);
        if (title is null)
        {
            return;
        }

        RenamePane(pane.Id, title);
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

    internal Window CreatePaneRenameDialogForTesting(string paneId)
    {
        return CreatePaneRenameDialog(FindPane(paneId));
    }

    private Window CreatePaneRenameDialog(ZellijSamplePane pane)
    {
        var currentTitle = ResolvePaneHeaderTitleOverride(pane) ?? pane.Title;
        var titleBox = new TextBox
        {
            Text = pane.CustomTitleOverride ?? string.Empty,
            PlaceholderText = "Blank uses automatic/default title",
            MinWidth = 420,
        };
        AutomationProperties.SetName(titleBox, $"Pane title editor for {currentTitle}");
        AutomationProperties.SetHelpText(titleBox, "Leave blank to clear the custom pane title and return to automatic/default naming.");

        var dialog = CreateWorkspaceDialogShell($"Rename pane - {currentTitle}");
        var applyButton = new Button { Content = "Rename" };
        applyButton.Click += (_, _) => dialog.Close(titleBox.Text ?? string.Empty);
        AutomationProperties.SetName(applyButton, $"Rename pane {currentTitle}");

        var clearButton = new Button { Content = "Clear" };
        clearButton.Click += (_, _) => dialog.Close(string.Empty);
        AutomationProperties.SetName(clearButton, $"Clear custom title for {currentTitle}");

        var cancelButton = new Button { Content = "Cancel" };
        cancelButton.Click += (_, _) => dialog.Close(null);
        AutomationProperties.SetName(cancelButton, $"Cancel rename pane {currentTitle}");

        dialog.Content = CreateWorkspaceDialogContent(
            new TextBlock { Text = "Rename this sample pane header only. A custom title pins the pane name until it is cleared.", Foreground = Brush.Parse("#B8C2D0"), TextWrapping = TextWrapping.Wrap },
            new TextBlock { Text = "Leave blank to clear the custom title and return to automatic/default naming.", Foreground = Brush.Parse("#B8C2D0"), TextWrapping = TextWrapping.Wrap },
            titleBox,
            CreateDialogButtonRow(cancelButton, clearButton, applyButton));
        AutomationProperties.SetName(dialog, $"Rename pane dialog for {currentTitle}");
        return dialog;
    }

    private Window CreatePaneWorkspaceDialog(ZellijSamplePane pane)
    {
        var currentWorkspace = NormalizeWorkspaceReference(GetEffectiveWorkspaceReference(FindPaneOwner(pane), pane));
        var pathBox = new TextBox
        {
            Text = currentWorkspace.DisplayPath,
            MinWidth = 440,
        };
        AutomationProperties.SetName(pathBox, $"Workspace path entry for {pane.Title}");
        var targetSelector = CreateWorkspaceTargetSelector(currentWorkspace.TargetKind, currentWorkspace.AcquisitionKind);
        var managedWslPicker = CreateManagedWslWorkspacePicker(
            currentWorkspace.Authority,
            currentWorkspace.TargetKind == ZellijSampleWorkspaceTargetKind.WslDistro ? currentWorkspace.ServerPath : string.Empty,
            $"Managed WSL picker for {pane.Title}");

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
            Height = 470,
            MinWidth = 560,
            MinHeight = 200,
            CanResize = true,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Brush.Parse("#0B1018"),
        };

        var browseButton = new Button { Content = "Browse..." };
        AutomationProperties.SetName(browseButton, $"Browse workspace for {pane.Title}");
        WireWorkspacePathMode(targetSelector, pathBox, browseButton, managedWslPicker);
        browseButton.Click += async (_, _) =>
        {
            errorText.Text = string.Empty;
            var initialFolderPath = ResolveDirectoryPickerStartPath(pathBox.Text);
            var localPath = await PickPaneWorkspaceFolderPathAsync(dialog, pane, initialFolderPath).ConfigureAwait(true);
            if (!string.IsNullOrWhiteSpace(localPath))
            {
                pathBox.Text = localPath;
            }
        };

        var applyButton = new Button { Content = "Apply" };
        AutomationProperties.SetName(applyButton, $"Apply workspace for {pane.Title}");
        applyButton.Click += async (_, _) =>
        {
            var workspace = await TryReadWorkspaceDialogReferenceAsync(targetSelector, pathBox.Text, managedWslPicker, errorText).ConfigureAwait(true);
            if (workspace is null)
            {
                return;
            }

            dialog.Close(workspace);
        };

        var cancelButton = new Button { Content = "Cancel" };
        cancelButton.Click += (_, _) => dialog.Close(null);
        dialog.Closed += (_, _) => managedWslPicker.ClosePicker();

        dialog.Content = CreateDialogContentShell(
            new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = "Change only this pane's workspace. Windows/local requires an existing local directory. Managed Ubuntu WSL uses an installed Ubuntu WSL2 distro with a non-root default user and a Linux workspace path.", Foreground = Brush.Parse("#B8C2D0"), TextWrapping = TextWrapping.Wrap },
                    new TextBlock { Text = "On first managed WSL use, the app installs its OpenCode sidecar into an app-owned cache inside the selected distro. It does not use sudo, write system/profile/workspace files, or copy Windows credentials. Provider configuration stays separate inside the target environment. To clean it up, remove the app-owned OpenCodeAvalonia cache directory from that distro user's cache/home area.", Foreground = Brush.Parse("#B8C2D0"), TextWrapping = TextWrapping.Wrap },
                    new TextBlock { Text = "Target" },
                    targetSelector,
                    new TextBlock { Text = "Workspace path" },
                    new DockPanel
                    {
                        LastChildFill = true,
                        Children =
                        {
                            browseButton.Also(button => DockPanel.SetDock(button, Dock.Right)),
                            pathBox,
                        },
                    },
                    managedWslPicker,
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

        async Task<string?> PickPaneWorkspaceFolderPathAsync(Window owner, ZellijSamplePane targetPane, string? initialFolderPath)
        {
            try
            {
                if (PaneWorkspaceFolderPickerForTesting is { } picker)
                {
                    return await picker(owner, targetPane, initialFolderPath).ConfigureAwait(true);
                }

                var options = new FolderPickerOpenOptions
                {
                    Title = $"Select workspace for {targetPane.Title}",
                    AllowMultiple = false,
                };
                options.SuggestedStartLocation = await ResolveSuggestedStartLocationAsync(owner, initialFolderPath).ConfigureAwait(true);

                var folders = await owner.StorageProvider.OpenFolderPickerAsync(options).ConfigureAwait(true);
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
        if (!TryNormalizeExistingWorkspacePath(workspacePath, out var normalizedWorkspacePath, out var errorMessage))
        {
            _statusText = errorMessage ?? string.Empty;
            UpdatePaneToolbarDetail(FindPaneOwner(pane), pane);
            return false;
        }

        return await ChangePaneWorkspaceAsync(pane, ZellijSampleWorkspaceReference.Local(normalizedWorkspacePath)).ConfigureAwait(true);
    }

    internal async Task<bool> ChangePaneWorkspaceAsync(ZellijSamplePane pane, ZellijSampleWorkspaceReference workspace)
    {
        var ownerTab = FindPaneOwner(pane);
        var ownerWorkspace = NormalizeWorkspaceReference(ownerTab.Workspace);

        if (TryBlockShutdownStarted($"Workspace change for {pane.Title}"))
        {
            UpdatePaneToolbarDetail(ownerTab, pane);
            return false;
        }

        if (TryBlockWorkspaceRemovalPending(ownerTab, $"Workspace change for {pane.Title}"))
        {
            UpdatePaneToolbarDetail(ownerTab, pane);
            return false;
        }

        if (IsMonitorChildPane(pane))
        {
            _statusText = $"Workspace change for {pane.Title} is blocked because monitor-only subagent slots/panes follow their source pane workspace and cannot be retargeted directly.";
            UpdatePaneToolbarDetail(ownerTab, pane);
            return false;
        }

        if (HasPanePromptWorkspaceSwitchBlock(pane))
        {
            _statusText = $"Workspace change for {pane.Title} is blocked because the pane has a recorded or submitted prompt in the current session. Use /new or reset/clear the pane before switching workspace.";
            UpdatePaneToolbarDetail(ownerTab, pane);
            return false;
        }

        if (!TryNormalizeWorkspaceReference(workspace, out var normalizedWorkspace, out var pathWarning))
        {
            _statusText = pathWarning ?? string.Empty;
            UpdatePaneToolbarDetail(ownerTab, pane);
            return false;
        }

        if (!pane.IsStarted)
        {
            return await RetargetInactivePaneWorkspaceAsync(ownerTab, pane, ownerWorkspace, normalizedWorkspace, pathWarning).ConfigureAwait(true);
        }

        var paneId = pane.Id;
        var ownerTabId = ownerTab.Id;
        if (!TryBeginPaneOperation(pane, ZellijSamplePaneOperationKind.SwitchingWorkspace, out var operationGeneration))
        {
            return false;
        }

        var previousOverride = pane.WorkspaceOverride;
        var previousOverrideReference = pane.WorkspaceOverrideReference;
        var previousConfiguration = pane.Control.RuntimeConfiguration;
        var previousAppliedWorkspacePath = pane.AppliedWorkspacePath;
        var previousAppliedWorkspace = pane.AppliedWorkspace;
        var previousStartupFailed = pane.StartupFailed;
        var previousStartupFailureKind = pane.StartupFailureKind;
        var previousStartupErrorDetails = pane.LastStartupErrorDetails;
        var previousHasRecordedUserPrompt = pane.HasRecordedUserPrompt;
        var wasStarted = pane.IsStarted;
        bool IsCurrentStartedWorkspaceSwitch()
        {
            return TryGetCurrentPaneOperation(ownerTabId, paneId, operationGeneration, out var currentOwnerTab, out var currentPane)
                && ReferenceEquals(currentOwnerTab, ownerTab)
                && ReferenceEquals(currentPane, pane)
                && currentPane.OperationKind == ZellijSamplePaneOperationKind.SwitchingWorkspace
                && !IsWorkspaceRemovalPending(currentOwnerTab)
                && WorkspaceReferencesEqual(NormalizeWorkspaceReference(GetEffectiveWorkspaceReference(currentOwnerTab, currentPane)), normalizedWorkspace);
        }

        try
        {
            _statusText = $"Switching {pane.Title} to workspace '{normalizedWorkspace.DisplayLabel}'...";
            if (wasStarted)
            {
                try
                {
                    await pane.ResetControlAsync(pane.Control, CancellationToken.None).ConfigureAwait(true);
                    if (!TryGetCurrentPaneOperation(ownerTabId, paneId, operationGeneration, out _, out pane))
                    {
                        StaleHydrationDropCountForTesting++;
                        return false;
                    }
                }
                catch (Exception ex)
                {
                    if (!TryGetCurrentPaneOperation(ownerTabId, paneId, operationGeneration, out _, out pane))
                    {
                        StaleHydrationDropCountForTesting++;
                        return false;
                    }

                    pane.WorkspaceOverride = previousOverride;
                    pane.WorkspaceOverrideReference = previousOverrideReference;
                    pane.Control.RuntimeConfiguration = previousConfiguration;
                    pane.AppliedWorkspacePath = previousAppliedWorkspacePath;
                    pane.AppliedWorkspace = previousAppliedWorkspace;
                    pane.IsStarted = wasStarted;
                    pane.StartupFailed = previousStartupFailed;
                    pane.StartupFailureKind = previousStartupFailureKind;
                    pane.LastStartupErrorDetails = previousStartupErrorDetails;
                    pane.HasRecordedUserPrompt = previousHasRecordedUserPrompt;
                    _statusText = $"Failed to switch {pane.Title} workspace: reset failed and the existing started pane was kept. {ex.Message}";
                    return false;
                }

                pane.IsStarted = false;
                ClearPaneStartupFailure(pane);
                pane.HasRecordedUserPrompt = false;
            }

            if (!await CloseOwnedSubagentSlotsForSourcePaneAsync(pane, "Workspace change").ConfigureAwait(true))
            {
                return false;
            }

            ClearSourceConversationHistory(pane);

            if (WorkspaceReferencesEqual(normalizedWorkspace, ownerWorkspace))
            {
                pane.WorkspaceOverride = null;
                pane.WorkspaceOverrideReference = null;
            }
            else
            {
                pane.WorkspaceOverride = normalizedWorkspace.DisplayPath;
                pane.WorkspaceOverrideReference = normalizedWorkspace;
            }
            pane.RestoredSessionId = null;
            pane.SessionRunTarget = null;
            pane.RestoredSessionBinding = null;
            ClearControlledSubagentNavigationPane(pane);
            pane.ObservedActiveSessionInCurrentRun = false;
            pane.LastKnownSessionState = OpenCodeSessionState.Uninitialized;
            if (!await ResolveFreshPaneModelAsync(ownerTab, pane, forceRefresh: true, CancellationToken.None, IsCurrentStartedWorkspaceSwitch).ConfigureAwait(true)
                || !IsCurrentStartedWorkspaceSwitch())
            {
                StaleHydrationDropCountForTesting++;
                return false;
            }

            if (NeedsExplicitFreshModel(pane))
            {
                MarkPaneCatalogBootstrapBlocked(pane, GetCatalogState(normalizedWorkspace).Catalog, CreateUnresolvedModelDefaultStatus(ownerTab, normalizedWorkspace));
                _statusText = CreateUnresolvedModelDefaultStatus(ownerTab, normalizedWorkspace);
                await ShowPaneWorkspaceSwitchFailureAsync(pane, normalizedWorkspace).ConfigureAwait(true);
                return false;
            }

            ApplyPaneRuntimeConfiguration(pane, normalizedWorkspace);
            await pane.StartControlAsync(pane.Control, CancellationToken.None).ConfigureAwait(true);
            if (!TryGetCurrentPaneOperation(ownerTabId, paneId, operationGeneration, out _, out pane))
            {
                StaleHydrationDropCountForTesting++;
                return false;
            }

            pane.IsStarted = true;
            ClearPaneStartupFailure(pane);
            pane.HasRecordedUserPrompt = false;
            TrackPaneSessionIdentity(pane);
            _statusText = FormatStatusWithWorkspaceWarning($"Switched {pane.Title} to workspace '{normalizedWorkspace.DisplayLabel}'.", pathWarning);
            MarkShellStateDirty($"pane workspace changed {pane.Id}", ShellStateSaveUrgency.Immediate);
            return true;
        }
        catch (Exception ex)
        {
            if (!TryGetCurrentPaneOperation(ownerTabId, paneId, operationGeneration, out _, out pane))
            {
                StaleHydrationDropCountForTesting++;
                return false;
            }

            pane.IsStarted = false;
            MarkPaneRuntimeStartupFailed(pane, ex);
            pane.HasRecordedUserPrompt = false;
            _statusText = HasExternalRuntimeStartupFailed(pane)
                ? $"Failed to switch {pane.Title} workspace. The pane is off on attempted workspace '{normalizedWorkspace.DisplayLabel}'; check the external OpenCode server endpoint/path, then try startup again. {ex.Message}"
                : $"Failed to switch {pane.Title} workspace. The pane is off on attempted workspace '{normalizedWorkspace.DisplayLabel}'; restart the app or use a host-level runtime reset before trying built-in sidecar startup again. {ex.Message}";
            await ShowPaneWorkspaceSwitchFailureAsync(pane, normalizedWorkspace).ConfigureAwait(true);
            return false;
        }
        finally
        {
            EndPaneOperation(pane, operationGeneration);
            UpdatePaneToolbarDetail(ownerTab, pane);
        }
    }

    private async Task<bool> RetargetInactivePaneWorkspaceAsync(
        ZellijSampleTab ownerTab,
        ZellijSamplePane pane,
        ZellijSampleWorkspaceReference ownerWorkspace,
        ZellijSampleWorkspaceReference normalizedWorkspace,
        string? pathWarning)
    {
        if (pane.IsOperationInProgress && pane.OperationKind != ZellijSamplePaneOperationKind.SwitchingWorkspace)
        {
            _statusText = $"Workspace change for {pane.Title} is blocked because a pane operation is in progress.";
            UpdatePaneButtons(pane);
            return false;
        }

        var paneId = pane.Id;
        var ownerTabId = ownerTab.Id;
        var operationGeneration = BeginPaneOperation(pane, ZellijSamplePaneOperationKind.SwitchingWorkspace);
        var updateToolbar = false;
        bool IsCurrentRetarget()
        {
            return IsCurrentInactivePaneRetarget(ownerTabId, paneId, operationGeneration, normalizedWorkspace, ownerTab, pane);
        }

        try
        {
            if (!await CloseOwnedSubagentSlotsForSourcePaneAsync(pane, "Workspace change").ConfigureAwait(true))
            {
                return false;
            }

            ClearSourceConversationHistory(pane);

            if (WorkspaceReferencesEqual(normalizedWorkspace, ownerWorkspace))
            {
                pane.WorkspaceOverride = null;
                pane.WorkspaceOverrideReference = null;
            }
            else
            {
                pane.WorkspaceOverride = normalizedWorkspace.DisplayPath;
                pane.WorkspaceOverrideReference = normalizedWorkspace;
            }

            ClearPaneSessionTargetState(pane);
            if (!await ResolveFreshPaneModelAsync(ownerTab, pane, forceRefresh: true, CancellationToken.None, IsCurrentRetarget).ConfigureAwait(true)
                || !IsCurrentRetarget())
            {
                StaleHydrationDropCountForTesting++;
                return false;
            }

            ApplyPaneRuntimeConfiguration(pane, normalizedWorkspace);
            if (NeedsExplicitFreshModel(pane))
            {
                MarkPaneCatalogBootstrapBlocked(pane, GetCatalogState(normalizedWorkspace).Catalog, CreateUnresolvedModelDefaultStatus(ownerTab, normalizedWorkspace));
            }

            if (pane.StartupFailureKind == ZellijSampleStartupFailureKind.ConfigurationBlocked && !NeedsExplicitFreshModel(pane))
            {
                ClearPaneStartupFailure(pane);
            }

            updateToolbar = true;
            RequestRender("inactive pane workspace retargeted");
            var status = HasRuntimeStartupFailed(pane)
                ? $"Retargeted {pane.Title} to workspace '{normalizedWorkspace.DisplayLabel}'. Built-in sidecar startup is still blocked until app restart or an explicit host-level runtime reset."
                : HasExternalRuntimeStartupFailed(pane)
                ? $"Retargeted {pane.Title} to workspace '{normalizedWorkspace.DisplayLabel}'. External runtime startup may still fail until the endpoint/path is fixed."
                : $"Retargeted {pane.Title} to workspace '{normalizedWorkspace.DisplayLabel}' without starting the pane.";
            _statusText = FormatStatusWithWorkspaceWarning(status, pathWarning);
            MarkShellStateDirty($"inactive pane workspace retargeted {pane.Id}", ShellStateSaveUrgency.Immediate);
            return true;
        }
        finally
        {
            EndPaneOperation(pane, operationGeneration);
            if (updateToolbar && TryFindPaneOwner(pane, out var currentOwnerTab))
            {
                UpdatePaneToolbarDetail(currentOwnerTab, pane);
            }
        }
    }

    private bool IsCurrentInactivePaneRetarget(
        string ownerTabId,
        string paneId,
        long operationGeneration,
        ZellijSampleWorkspaceReference expectedWorkspace,
        ZellijSampleTab expectedOwnerTab,
        ZellijSamplePane expectedPane)
    {
        return TryGetCurrentPaneOperation(ownerTabId, paneId, operationGeneration, out var currentOwnerTab, out var currentPane)
            && ReferenceEquals(currentOwnerTab, expectedOwnerTab)
            && ReferenceEquals(currentPane, expectedPane)
            && currentPane.OperationKind == ZellijSamplePaneOperationKind.SwitchingWorkspace
            && !currentPane.IsStarted
            && !IsWorkspaceRemovalPending(currentOwnerTab)
            && WorkspaceReferencesEqual(NormalizeWorkspaceReference(GetEffectiveWorkspaceReference(currentOwnerTab, currentPane)), expectedWorkspace);
    }

    private static void ClearPaneSessionTargetState(ZellijSamplePane pane)
    {
        pane.RestoredSessionId = null;
        pane.SessionRunTarget = null;
        pane.RestoredSessionBinding = null;
        ClearControlledSubagentNavigationPane(pane);
        pane.ObservedActiveSessionInCurrentRun = false;
        pane.HasSubmittedPromptInCurrentRun = false;
        pane.HasRecordedUserPrompt = false;
        pane.LastKnownSessionState = OpenCodeSessionState.Uninitialized;
        pane.LastKnownSessionStatusText = "Not started";
        pane.HasPendingApprovalRequest = false;
        pane.HasPendingQuestionRequest = false;
        pane.HasRaisedError = false;
        pane.LastRaisedErrorMessage = null;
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
            _workspaceHeaderCard.BorderThickness = new Thickness(0);
            _workspaceHeaderCard.Padding = new Thickness(4, 4, 0, 4);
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
            _workspaceHeaderCard.BorderThickness = new Thickness(0);
            _workspaceHeaderCard.Padding = new Thickness(2, 2, 2, 0);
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
        if (EnumerateSampleFocusRestoreControls()
            .FirstOrDefault(control => control.IsFocused) is { } focused
            && GetFocusRestoreTarget(focused) is { } target)
        {
            return target;
        }

        foreach (var mounted in _mountedPaneControls)
        {
            if (IsFocusedWithin(mounted.Value))
            {
                return new FocusRestoreTarget(FocusRestoreTargetKind.PaneControl, mounted.Key, null);
            }
        }

        return null;
    }

    private void RestoreFocus(FocusRestoreTarget? target)
    {
        if (target is null)
        {
            return;
        }

        if (target.Kind == FocusRestoreTargetKind.PaneControl)
        {
            if (_mountedPaneControls.TryGetValue(target.ScopeId, out var paneControl)
                && IsFocusedWithin(paneControl))
            {
                return;
            }

            if (_paneSlotHosts.TryGetValue(target.ScopeId, out var host)
                && host.Child is OpenCodeControl paneFocusControl
                && paneFocusControl.Focusable
                && paneFocusControl.IsEnabled)
            {
                paneFocusControl.Focus();
            }

            return;
        }

        var control = EnumerateSampleFocusRestoreControls()
            .FirstOrDefault(control => control.Focusable
                && control.IsEnabled
                && target.Equals(GetFocusRestoreTarget(control)));
        control?.Focus();
    }

    private static bool IsFocusedWithin(OpenCodeControl control)
    {
        return control.IsFocused
            || control.GetVisualDescendants().OfType<Control>().Any(static descendant => descendant.IsFocused);
    }

    private void FocusWorkspaceSelectById(string tabId)
    {
        var target = new FocusRestoreTarget(FocusRestoreTargetKind.WorkspaceSelect, tabId, null);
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
        PaneControl,
    }

    private sealed record FocusRestoreTarget(FocusRestoreTargetKind Kind, string ScopeId, string? ItemId);

    private sealed record RenderHydrationItem(string PaneId, ZellijPaneAssignment Assignment, CancellationToken CancellationToken);

    private readonly record struct PaneSlotRect(double Left, double Top, double Right, double Bottom);

    private sealed record PaneSlotPlacement(ZellijPaneAssignment Assignment, PaneSlotRect Rect);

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

        AddWorkspace(draft.Title, draft.Workspace);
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

        var selectedWorkspace = await dialog.ShowDialog<ZellijSampleWorkspaceReference?>(this).ConfigureAwait(true);
        if (selectedWorkspace is null)
        {
            return;
        }

        await ChangeWorkspaceAsync(workspaceId, selectedWorkspace, _defaultStartupCts.Token).ConfigureAwait(true);
    }

    private async Task ShowWorkspaceDefaultModelAsync(string workspaceId)
    {
        var tab = FindTabByIdOrDefault(workspaceId);
        if (tab is null)
        {
            _statusText = "Default model change blocked because the workspace is no longer open.";
            return;
        }

        if (TryBlockWorkspaceRemovalPending(tab, "Default model change"))
        {
            return;
        }

        await EnsureModelCatalogAsync(tab.Workspace, forceRefresh: false, _defaultStartupCts.Token).ConfigureAwait(true);
        var dialog = CreateWorkspaceDefaultModelDialog(tab);
        if (WorkspaceDefaultModelDialogOpenedForTesting is { } dialogOpened)
        {
            dialog.Opened += async (_, _) => await dialogOpened(dialog, tab).ConfigureAwait(true);
        }

        var result = await dialog.ShowDialog<ModelDefaultDialogResult?>(this).ConfigureAwait(true);
        if (result is null || !result.Apply)
        {
            return;
        }

        tab.WorkspaceDefaultModel = result.Selection;
        _statusText = $"Workspace default model for {tab.Title} set to {result.Selection}. Existing panes were not changed.";
        MarkShellStateDirty("workspace default model changed");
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
        var targetSelector = CreateWorkspaceTargetSelector(ZellijSampleWorkspaceTargetKind.LocalCurrentRid);
        var managedWslPicker = CreateManagedWslWorkspacePicker(string.Empty, string.Empty, "Managed WSL picker for new workspace");

        var statusText = new TextBlock
        {
            Foreground = Brush.Parse("#FCA5A5"),
            TextWrapping = TextWrapping.Wrap,
        };
        AutomationProperties.SetName(statusText, "New workspace validation status");

        var dialog = CreateWorkspaceDialogShell("Add workspace");
        var browseButton = new Button { Content = "Browse" };
        WireWorkspacePathMode(targetSelector, pathBox, browseButton, managedWslPicker);
        browseButton.Click += async (_, _) =>
        {
            statusText.Text = string.Empty;
            var initialFolderPath = ResolveDirectoryPickerStartPath(pathBox.Text);
            var selectedPath = await PickWorkspaceFolderPathAsync(dialog, ActiveTab, "Choose new workspace path", initialFolderPath, statusText).ConfigureAwait(true);
            if (!string.IsNullOrWhiteSpace(selectedPath))
            {
                pathBox.Text = selectedPath;
            }
        };
        AutomationProperties.SetName(browseButton, "Browse new workspace folder");

        var applyButton = new Button { Content = "Add" };
        applyButton.Click += async (_, _) =>
        {
            if (!TryNormalizeWorkspaceTitle(titleBox.Text, null, out var normalizedTitle, out var titleError))
            {
                statusText.Text = titleError;
                return;
            }

            var workspace = await TryReadWorkspaceDialogReferenceAsync(targetSelector, pathBox.Text, managedWslPicker, statusText).ConfigureAwait(true);
            if (workspace is null)
            {
                return;
            }

            dialog.Close(new WorkspaceDraft(normalizedTitle, workspace));
        };
        AutomationProperties.SetName(applyButton, "Add workspace from dialog");

        var cancelButton = new Button { Content = "Cancel" };
        cancelButton.Click += (_, _) => dialog.Close(null);
        AutomationProperties.SetName(cancelButton, "Cancel add workspace");
        dialog.Closed += (_, _) => managedWslPicker.ClosePicker();

        dialog.Content = CreateWorkspaceDialogContent(
            new TextBlock { Text = "Add a sample workspace. Windows/local requires an existing local directory. Managed Ubuntu WSL uses an installed Ubuntu WSL2 distro with a non-root default user and a Linux workspace path.", Foreground = Brush.Parse("#B8C2D0"), TextWrapping = TextWrapping.Wrap },
            new TextBlock { Text = "On first managed WSL use, the app installs its OpenCode sidecar into an app-owned cache inside the selected distro. It does not use sudo, write system/profile/workspace files, or copy Windows credentials. Provider configuration stays separate inside the target environment. To clean it up, remove the app-owned OpenCodeAvalonia cache directory from that distro user's cache/home area.", Foreground = Brush.Parse("#B8C2D0"), TextWrapping = TextWrapping.Wrap },
            new TextBlock { Text = "Workspace title" },
            titleBox,
            new TextBlock { Text = "Target" },
            targetSelector,
            new TextBlock { Text = "Workspace path" },
            CreatePathEditor(pathBox, browseButton),
            managedWslPicker,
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

    internal Window CreateWorkspaceDefaultModelDialogForTesting(int tabIndex)
    {
        return CreateWorkspaceDefaultModelDialog(_tabs[tabIndex]);
    }

    private Window CreateWorkspaceDefaultModelDialog(ZellijSampleTab tab)
    {
        var currentText = new TextBlock
        {
            Text = CreateCurrentWorkspaceDefaultText(tab),
            Foreground = Brush.Parse("#B8C2D0"),
            TextWrapping = TextWrapping.Wrap,
        };
        AutomationProperties.SetName(currentText, $"Workspace default model status for {tab.Title}");

        var catalogState = GetCatalogState(tab.Workspace);
        var statusText = new TextBlock
        {
            Text = CreateCatalogDialogStatusText(tab),
            Foreground = catalogState.Catalog.HasRows ? Brush.Parse("#B8C2D0") : Brush.Parse("#FBBF24"),
            TextWrapping = TextWrapping.Wrap,
        };
        AutomationProperties.SetName(statusText, $"Workspace default model help for {tab.Title}");

        var dialog = CreateWorkspaceDialogShell($"Default model - {tab.Title}");
        var providerSelector = new ComboBox { MinWidth = 520, IsEnabled = catalogState.Catalog.HasRows };
        var modelSelector = new ComboBox { MinWidth = 520, IsEnabled = false };
        var variantSelector = new ComboBox { MinWidth = 520, IsEnabled = false };
        AutomationProperties.SetName(providerSelector, $"Workspace default provider selector for {tab.Title}");
        AutomationProperties.SetName(modelSelector, $"Workspace default model selector for {tab.Title}");
        AutomationProperties.SetName(variantSelector, $"Workspace default variant selector for {tab.Title}");

        var applyButton = new Button { Content = "Apply", IsEnabled = false };
        OpenCodeModelSelection? selectedSelection = null;

        void UpdateApplyState()
        {
            selectedSelection = TryReadCatalogSelection(providerSelector, modelSelector, variantSelector);
            applyButton.IsEnabled = selectedSelection is not null;
        }

        void LoadVariants()
        {
            variantSelector.ItemsSource = CreateVariantItems(catalogState.Catalog, providerSelector, modelSelector);
            variantSelector.SelectedIndex = 0;
            variantSelector.IsEnabled = modelSelector.SelectedItem is ComboBoxItem;
            UpdateApplyState();
        }

        void LoadModels()
        {
            modelSelector.ItemsSource = CreateModelItems(catalogState.Catalog, providerSelector);
            modelSelector.SelectedIndex = modelSelector.ItemCount > 0 ? 0 : -1;
            modelSelector.IsEnabled = providerSelector.SelectedItem is ComboBoxItem && modelSelector.ItemCount > 0;
            LoadVariants();
        }

        providerSelector.ItemsSource = CreateProviderItems(catalogState.Catalog);
        providerSelector.SelectionChanged += (_, _) => LoadModels();
        modelSelector.SelectionChanged += (_, _) => LoadVariants();
        variantSelector.SelectionChanged += (_, _) => UpdateApplyState();
        SelectInitialCatalogItems(catalogState.Catalog, tab, providerSelector, modelSelector, variantSelector);
        UpdateApplyState();

        applyButton.Click += (_, _) =>
        {
            if (selectedSelection is null)
            {
                statusText.Text = "Choose a provider and model from the loaded OpenCode catalog.";
                statusText.Foreground = Brush.Parse("#FCA5A5");
                return;
            }

            dialog.Close(new ModelDefaultDialogResult(true, selectedSelection));
        };
        AutomationProperties.SetName(applyButton, $"Apply default model for {tab.Title}");

        var retryButton = new Button { Content = "Retry", IsVisible = !catalogState.Catalog.HasRows };
        retryButton.Click += async (_, _) =>
        {
            retryButton.IsEnabled = false;
            statusText.Text = $"Loading model catalog for {NormalizeWorkspaceReference(tab.Workspace).TargetLabel}...";
            await EnsureModelCatalogAsync(tab.Workspace, forceRefresh: true, _defaultStartupCts.Token).ConfigureAwait(true);
            catalogState = GetCatalogState(tab.Workspace);
            currentText.Text = CreateCurrentWorkspaceDefaultText(tab);
            statusText.Text = CreateCatalogDialogStatusText(tab);
            statusText.Foreground = catalogState.Catalog.HasRows ? Brush.Parse("#B8C2D0") : Brush.Parse("#FBBF24");
            providerSelector.IsEnabled = catalogState.Catalog.HasRows;
            providerSelector.ItemsSource = CreateProviderItems(catalogState.Catalog);
            SelectInitialCatalogItems(catalogState.Catalog, tab, providerSelector, modelSelector, variantSelector);
            retryButton.IsVisible = !catalogState.Catalog.HasRows;
            retryButton.IsEnabled = true;
            UpdateApplyState();
        };
        AutomationProperties.SetName(retryButton, $"Retry model catalog load for {tab.Title}");

        var cancelButton = new Button { Content = "Cancel" };
        cancelButton.Click += (_, _) => dialog.Close(null);
        AutomationProperties.SetName(cancelButton, $"Cancel default model for {tab.Title}");

        dialog.Content = CreateWorkspaceDialogContent(
            new TextBlock { Text = tab.Title, FontWeight = FontWeight.SemiBold },
            currentText,
            new TextBlock { Text = "Provider" },
            providerSelector,
            new TextBlock { Text = "Model" },
            modelSelector,
            new TextBlock { Text = "Variant" },
            variantSelector,
            statusText,
            CreateDialogButtonRow(cancelButton, retryButton, applyButton));
        AutomationProperties.SetName(dialog, $"Workspace default model dialog for {tab.Title}");
        return dialog;
    }

    private string CreateCurrentWorkspaceDefaultText(ZellijSampleTab tab)
    {
        if (tab.WorkspaceDefaultModel is not { } current)
        {
            return "Workspace default: unresolved until the OpenCode model catalog loads.";
        }

        var catalog = GetCatalogState(tab.Workspace).Catalog;
        return catalog.TryResolveSelection(current, out _)
            ? $"Workspace default: {current.ProviderId} / {current.ModelId} / {FormatVariantLabel(current.Variant)}"
            : $"Workspace default unavailable in the loaded target catalog: {current.ProviderId} / {current.ModelId} / {FormatVariantLabel(current.Variant)}";
    }

    private string CreateCatalogDialogStatusText(ZellijSampleTab tab)
    {
        var state = GetCatalogState(tab.Workspace);
        return state.Catalog.Status switch
        {
            ZellijSampleModelCatalogStatus.Loading => $"Loading model catalog for {state.TargetLabel}...",
            ZellijSampleModelCatalogStatus.Empty => $"OpenCode did not report any provider/model options for {state.TargetLabel}.",
            ZellijSampleModelCatalogStatus.BuiltInSidecarStartupFailed => $"Built-in OpenCode sidecar startup failed while loading the {state.TargetLabel} model catalog. Restart the app or use a host-level runtime reset before trying built-in sidecar startup again.",
            ZellijSampleModelCatalogStatus.ExternalRuntimeStartupFailed => $"External OpenCode server model catalog failed to load for {state.TargetLabel}. {state.Catalog.ErrorMessage}",
            ZellijSampleModelCatalogStatus.Failed => $"Could not load the model catalog for {state.TargetLabel}. Retry after checking provider configuration.",
            _ when tab.WorkspaceDefaultModel is not null && !state.Catalog.TryResolveSelection(tab.WorkspaceDefaultModel, out _) =>
                "The persisted default is no longer in the loaded catalog. Choose a valid replacement before applying.",
            _ => "Applies to future fresh panes. Existing panes and exact restored sessions are not retargeted.",
        };
    }

    private static ComboBoxItem[] CreateProviderItems(ZellijSampleModelCatalog catalog)
    {
        return catalog.Providers
            .Select(provider => new ComboBoxItem
            {
                Content = provider.DisplayName,
                Tag = new CatalogProviderItem(provider.ProviderId, provider.DisplayName),
            })
            .ToArray();
    }

    private static ComboBoxItem[] CreateModelItems(ZellijSampleModelCatalog catalog, ComboBox providerSelector)
    {
        if (providerSelector.SelectedItem is not ComboBoxItem { Tag: CatalogProviderItem providerItem })
        {
            return Array.Empty<ComboBoxItem>();
        }

        return catalog.Providers
            .FirstOrDefault(provider => string.Equals(provider.ProviderId, providerItem.ProviderId, StringComparison.Ordinal))
            ?.Models
            .Select(model => new ComboBoxItem
            {
                Content = model.DisplayName,
                Tag = new CatalogModelItem(model.ProviderId, model.ModelId, model.DisplayName),
            })
            .ToArray() ?? Array.Empty<ComboBoxItem>();
    }

    private static ComboBoxItem[] CreateVariantItems(ZellijSampleModelCatalog catalog, ComboBox providerSelector, ComboBox modelSelector)
    {
        if (providerSelector.SelectedItem is not ComboBoxItem { Tag: CatalogProviderItem providerItem }
            || modelSelector.SelectedItem is not ComboBoxItem { Tag: CatalogModelItem modelItem })
        {
            return Array.Empty<ComboBoxItem>();
        }

        var model = catalog.Providers
            .FirstOrDefault(provider => string.Equals(provider.ProviderId, providerItem.ProviderId, StringComparison.Ordinal))
            ?.Models
            .FirstOrDefault(model => string.Equals(model.ModelId, modelItem.ModelId, StringComparison.Ordinal));
        if (model is null)
        {
            return Array.Empty<ComboBoxItem>();
        }

        return new[] { new CatalogVariantItem(null, "Default") }
            .Concat(model.Variants.Select(variant => new CatalogVariantItem(variant, variant)))
            .Select(variant => new ComboBoxItem { Content = variant.DisplayText, Tag = variant })
            .ToArray();
    }

    private static void SelectInitialCatalogItems(ZellijSampleModelCatalog catalog, ZellijSampleTab tab, ComboBox providerSelector, ComboBox modelSelector, ComboBox variantSelector)
    {
        var current = tab.WorkspaceDefaultModel;
        if (current is not null)
        {
            SelectComboItem(providerSelector, item => item.Tag is CatalogProviderItem provider && string.Equals(provider.ProviderId, current.ProviderId, StringComparison.Ordinal));
        }

        providerSelector.SelectedIndex = providerSelector.SelectedIndex >= 0 ? providerSelector.SelectedIndex : providerSelector.ItemCount > 0 ? 0 : -1;
        modelSelector.ItemsSource = CreateModelItems(catalog, providerSelector);
        if (current is not null)
        {
            SelectComboItem(modelSelector, item => item.Tag is CatalogModelItem model && string.Equals(model.ModelId, current.ModelId, StringComparison.Ordinal));
        }

        modelSelector.SelectedIndex = modelSelector.SelectedIndex >= 0 ? modelSelector.SelectedIndex : modelSelector.ItemCount > 0 ? 0 : -1;
        modelSelector.IsEnabled = providerSelector.SelectedItem is ComboBoxItem && modelSelector.ItemCount > 0;
        variantSelector.ItemsSource = CreateVariantItems(catalog, providerSelector, modelSelector);
        if (current is not null)
        {
            SelectComboItem(variantSelector, item => item.Tag is CatalogVariantItem variant && string.Equals(variant.Variant, current.Variant, StringComparison.Ordinal));
        }

        variantSelector.SelectedIndex = variantSelector.SelectedIndex >= 0 ? variantSelector.SelectedIndex : variantSelector.ItemCount > 0 ? 0 : -1;
        variantSelector.IsEnabled = modelSelector.SelectedItem is ComboBoxItem;
    }

    private static void SelectComboItem(ComboBox selector, Func<ComboBoxItem, bool> predicate)
    {
        foreach (var item in selector.Items.OfType<ComboBoxItem>())
        {
            if (predicate(item))
            {
                selector.SelectedItem = item;
                return;
            }
        }
    }

    private static ComboBox CreateWorkspaceTargetSelector(
        ZellijSampleWorkspaceTargetKind targetKind,
        OpenCodeRuntimeAcquisitionKind acquisitionKind = OpenCodeRuntimeAcquisitionKind.BuiltInCurrentRid)
    {
        var selector = new ComboBox { MinWidth = 240 };
        selector.ItemsSource = new[]
        {
            new ComboBoxItem { Content = "Windows/local current RID", Tag = new WorkspaceTargetChoice(ZellijSampleWorkspaceTargetKind.LocalCurrentRid, OpenCodeRuntimeAcquisitionKind.BuiltInCurrentRid) },
            new ComboBoxItem { Content = "Managed Ubuntu WSL", Tag = new WorkspaceTargetChoice(ZellijSampleWorkspaceTargetKind.WslDistro, OpenCodeRuntimeAcquisitionKind.ManagedWsl) },
        };
        selector.SelectedIndex = targetKind == ZellijSampleWorkspaceTargetKind.WslDistro
            ? 1
            : 0;
        AutomationProperties.SetName(selector, "Workspace execution target");
        return selector;
    }

    private ManagedWslWorkspacePicker CreateManagedWslWorkspacePicker(string? distro, string? linuxPath, string automationName)
    {
        var picker = new ManagedWslWorkspacePicker
        {
            Distro = string.IsNullOrWhiteSpace(distro) ? "Ubuntu" : distro,
            LinuxWorkspacePath = string.IsNullOrWhiteSpace(linuxPath) ? "/home/user/repo" : linuxPath,
        };
        if (ManagedWslWorkspacePickerServiceFactoryForTesting is { } serviceFactory)
        {
            picker.Service = serviceFactory();
        }

        AutomationProperties.SetName(picker, automationName);
        return picker;
    }

    private static void WireWorkspacePathMode(ComboBox targetSelector, TextBox localPathBox, Button browseButton, ManagedWslWorkspacePicker managedWslPicker)
    {
        void ApplyMode()
        {
            var managedWsl = IsManagedWslTargetSelected(targetSelector);
            localPathBox.IsEnabled = !managedWsl;
            browseButton.IsEnabled = !managedWsl;
            managedWslPicker.IsVisible = managedWsl;
            managedWslPicker.ConfigurationEnabled = managedWsl;
        }

        targetSelector.SelectionChanged += (_, _) => ApplyMode();
        ApplyMode();
    }

    private static bool IsManagedWslTargetSelected(ComboBox targetSelector)
    {
        return targetSelector.SelectedItem is ComboBoxItem { Tag: WorkspaceTargetChoice { Kind: ZellijSampleWorkspaceTargetKind.WslDistro } };
    }

    private async Task<ZellijSampleWorkspaceReference?> TryReadWorkspaceDialogReferenceAsync(
        ComboBox targetSelector,
        string? displayPath,
        ManagedWslWorkspacePicker managedWslPicker,
        TextBlock statusText)
    {
        if (!IsManagedWslTargetSelected(targetSelector))
        {
            if (TryReadWorkspaceDialogReference(targetSelector, displayPath, null, null, out var localWorkspace, out var localError))
            {
                return localWorkspace;
            }

            statusText.Text = localError;
            return null;
        }

        var validation = await managedWslPicker.CheckPathAsync().ConfigureAwait(true);
        if (validation is null)
        {
            statusText.Text = "Managed WSL validation failed; fix the distro/path or use Check path before applying.";
            return null;
        }

        if (TryCreateManagedWslWorkspaceReference(validation.LinuxPath, validation.Distro, validation.LinuxPath, out var workspace, out var errorMessage))
        {
            statusText.Text = validation.StatusMessage;
            return workspace;
        }

        statusText.Text = errorMessage;
        return null;
    }

    private static bool TryReadWorkspaceDialogReference(
        ComboBox targetSelector,
        string? displayPath,
        string? authority,
        string? serverPath,
        out ZellijSampleWorkspaceReference workspace,
        out string? errorMessage)
    {
        var targetChoice = targetSelector.SelectedItem is ComboBoxItem { Tag: WorkspaceTargetChoice selectedChoice }
            ? selectedChoice
            : new WorkspaceTargetChoice(ZellijSampleWorkspaceTargetKind.LocalCurrentRid, OpenCodeRuntimeAcquisitionKind.BuiltInCurrentRid);
        if (targetChoice.Kind == ZellijSampleWorkspaceTargetKind.WslDistro)
        {
            return TryCreateManagedWslWorkspaceReference(displayPath, authority, serverPath, out workspace, out errorMessage);
        }

        if (!TryNormalizeExistingWorkspacePath(displayPath, out var normalizedPath, out errorMessage))
        {
            workspace = ZellijSampleWorkspaceReference.Local(displayPath ?? string.Empty);
            return false;
        }

        workspace = ZellijSampleWorkspaceReference.Local(normalizedPath);
        return true;
    }

    private static OpenCodeModelSelection? TryReadCatalogSelection(ComboBox providerSelector, ComboBox modelSelector, ComboBox variantSelector)
    {
        if (providerSelector.SelectedItem is not ComboBoxItem { Tag: CatalogProviderItem provider }
            || modelSelector.SelectedItem is not ComboBoxItem { Tag: CatalogModelItem model }
            || variantSelector.SelectedItem is not ComboBoxItem { Tag: CatalogVariantItem variant })
        {
            return null;
        }

        return string.Equals(provider.ProviderId, model.ProviderId, StringComparison.Ordinal)
            ? new OpenCodeModelSelection(provider.ProviderId, model.ModelId, variant.Variant)
            : null;
    }

    private static string FormatVariantLabel(string? variant)
    {
        return string.IsNullOrWhiteSpace(variant) ? "Default" : variant;
    }

    private Window CreateWorkspaceEditorDialog(ZellijSampleTab tab)
    {
        var currentWorkspace = NormalizeWorkspaceReference(tab.Workspace);
        var pathBox = new TextBox
        {
            Text = currentWorkspace.DisplayPath,
            MinWidth = 520,
        };
        AutomationProperties.SetName(pathBox, $"Workspace path editor for {tab.Title}");
        var targetSelector = CreateWorkspaceTargetSelector(currentWorkspace.TargetKind, currentWorkspace.AcquisitionKind);
        var managedWslPicker = CreateManagedWslWorkspacePicker(
            currentWorkspace.Authority,
            currentWorkspace.TargetKind == ZellijSampleWorkspaceTargetKind.WslDistro ? currentWorkspace.ServerPath : string.Empty,
            $"Managed WSL picker for {tab.Title}");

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
            Height = 520,
            MinWidth = 560,
            MinHeight = 240,
            CanResize = true,
            Background = Brush.Parse("#070A10"),
        };

        var browseButton = new Button { Content = "Browse" };
        WireWorkspacePathMode(targetSelector, pathBox, browseButton, managedWslPicker);
        browseButton.Click += async (_, _) =>
        {
            browseStatus.Text = string.Empty;
            var initialFolderPath = ResolveDirectoryPickerStartPath(pathBox.Text);
            var selectedPath = await PickWorkspaceFolderPathAsync(dialog, tab, $"Choose workspace for {tab.Title}", initialFolderPath, browseStatus).ConfigureAwait(true);
            if (!string.IsNullOrWhiteSpace(selectedPath))
            {
                pathBox.Text = selectedPath;
            }
        };
        AutomationProperties.SetName(browseButton, $"Browse workspace folder for {tab.Title}");

        var applyButton = new Button { Content = "Apply" };
        applyButton.Click += async (_, _) =>
        {
            var workspace = await TryReadWorkspaceDialogReferenceAsync(targetSelector, pathBox.Text, managedWslPicker, browseStatus).ConfigureAwait(true);
            if (workspace is null)
            {
                return;
            }

            dialog.Close(workspace);
        };
        AutomationProperties.SetName(applyButton, $"Apply workspace path for {tab.Title}");

        var cancelButton = new Button { Content = "Cancel" };
        cancelButton.Click += (_, _) => dialog.Close(null);
        AutomationProperties.SetName(cancelButton, $"Cancel workspace path edit for {tab.Title}");
        dialog.Closed += (_, _) => managedWslPicker.ClosePicker();

        dialog.Content = CreateDialogContentShell(
            new StackPanel
            {
                Spacing = 10,
                    Children =
                    {
                        new TextBlock { Text = tab.Title, FontWeight = FontWeight.SemiBold },
                        new TextBlock { Text = "Target" },
                        targetSelector,
                        new TextBlock { Text = "Managed Ubuntu WSL uses an installed Ubuntu WSL2 distro with a non-root default user and a Linux workspace path. First use installs the app-owned OpenCode sidecar cache in that distro without sudo, system/profile/workspace writes, or Windows credential copying; provider configuration stays separate inside the target environment. To clean it up, remove the app-owned OpenCodeAvalonia cache directory from that distro user's cache/home area.", Foreground = Brush.Parse("#B8C2D0"), TextWrapping = TextWrapping.Wrap },
                        new TextBlock { Text = "Workspace path" },
                        CreatePathEditor(pathBox, browseButton),
                        managedWslPicker,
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

    private async Task<string?> PickWorkspaceFolderPathAsync(Window owner, ZellijSampleTab workspaceTab, string title, string? initialFolderPath, TextBlock statusText)
    {
        try
        {
            if (WorkspaceFolderPickerForTesting is { } picker)
            {
                return await picker(owner, workspaceTab, initialFolderPath).ConfigureAwait(true);
            }

            var options = new FolderPickerOpenOptions
            {
                Title = title,
                AllowMultiple = false,
            };
            options.SuggestedStartLocation = await ResolveSuggestedStartLocationAsync(owner, initialFolderPath).ConfigureAwait(true);

            var folders = await owner.StorageProvider.OpenFolderPickerAsync(options).ConfigureAwait(true);
            return folders.FirstOrDefault()?.TryGetLocalPath();
        }
        catch (Exception ex)
        {
            statusText.Text = $"Browse failed: {ex.Message}";
            return null;
        }
    }

    private static string? ResolveDirectoryPickerStartPath(string? preferredPath)
    {
        return TryResolveExistingDirectoryPath(preferredPath)
            ?? TryResolveExistingDirectoryPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
    }

    private static string? TryResolveExistingDirectoryPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        try
        {
            return Directory.Exists(path) ? Path.GetFullPath(path) : null;
        }
        catch
        {
            return null;
        }
    }

    private static async Task<IStorageFolder?> ResolveSuggestedStartLocationAsync(Window owner, string? initialFolderPath)
    {
        return await ResolveSuggestedStartLocationAsync(initialFolderPath, path => owner.StorageProvider.TryGetFolderFromPathAsync(path)).ConfigureAwait(true);
    }

    internal static async Task<IStorageFolder?> ResolveSuggestedStartLocationAsync(string? initialFolderPath, Func<string, Task<IStorageFolder?>> resolveFolderAsync)
    {
        foreach (var path in EnumerateDirectoryPickerStartPaths(initialFolderPath))
        {
            try
            {
                var folder = await resolveFolderAsync(path).ConfigureAwait(true);
                if (folder is not null)
                {
                    return folder;
                }
            }
            catch
            {
            }
        }

        return null;
    }

    private static IEnumerable<string> EnumerateDirectoryPickerStartPaths(string? initialFolderPath)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var candidate in new[] { initialFolderPath, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) })
        {
            var path = TryResolveExistingDirectoryPath(candidate);
            if (path is not null && seen.Add(path))
            {
                yield return path;
            }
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
        pane.Control.SetPromptHistory(_promptHistory);
        pane.Control.PromptHistoryChanged += (_, _) =>
        {
            if (!IsPromptDraftPersistenceEligible(pane)) return;
            _promptHistory = pane.Control.GetPromptHistory();
            foreach (var other in _tabs.SelectMany(tab => tab.Panes).Where(other => !ReferenceEquals(other, pane) && IsPromptDraftPersistenceEligible(other)))
                other.Control.SetPromptHistory(_promptHistory);
            MarkShellStateDirty("submitted prompt history", ShellStateSaveUrgency.Immediate);
        };
        ConfigurePanePersistence(pane);
        DragDrop.SetAllowDrop(pane.Control, true);
        pane.Control.AddHandler(DragDrop.DragOverEvent, (_, e) => OnPaneDragOver(pane, e), RoutingStrategies.Bubble);
        pane.Control.AddHandler(DragDrop.DropEvent, (_, e) => OnPaneDrop(pane, e), RoutingStrategies.Bubble);
        pane.Control.AddHandler(InputElement.PointerPressedEvent, (_, _) => MarkPaneAsSourceCandidate(pane), RoutingStrategies.Tunnel, handledEventsToo: true);
        pane.Control.AddHandler(InputElement.KeyDownEvent, (_, _) => MarkPaneAsSourceCandidate(pane), RoutingStrategies.Tunnel, handledEventsToo: true);
        pane.Control.StartupRequested += async (_, _) =>
        {
            if (HasRuntimeStartupFailed(pane))
            {
                _statusText = $"{pane.Title} startup already failed. Restart the app or use a host-level runtime reset before trying built-in sidecar startup again.";
                return;
            }

            await StartPaneAsync(pane, showFailureDialog: true).ConfigureAwait(true);
        };
        pane.Control.PromptSubmitted += (_, _) =>
        {
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
            _diagnostics.Increment("control.prompt-submitted.total");
#endif
            var activityFingerprint = CreatePaneActivityFingerprint(pane);
            pane.HasSubmittedPromptInCurrentRun = true;
            var promptDraftChanged = SyncPromptDraftAfterSubmittedPrompt(pane);
            if (TrackPaneSessionIdentity(pane))
            {
                MarkShellStateDirty($"prompt submitted for {pane.Id}", ShellStateSaveUrgency.Immediate);
            }
            else if (promptDraftChanged)
            {
                MarkShellStateDirty($"prompt draft changed after submitted prompt for {pane.Id}", ShellStateSaveUrgency.Immediate);
            }

            RefreshLightweightPaneActivityChromeIfChanged(pane, activityFingerprint);
        };
        pane.Control.RecordedUserMessageStateChanged += (_, _) =>
        {
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
            _diagnostics.Increment("control.recorded-user-message-state-changed.total");
#endif
            var activityFingerprint = CreatePaneActivityFingerprint(pane);
            pane.HasRecordedUserPrompt = pane.Control.HasRecordedUserMessage;
            if (pane.IsStarted)
            {
                ClearPaneStartupFailure(pane);
            }

            UpdatePaneToolbarDetail(pane);
            if (TrackPaneSessionIdentity(pane))
            {
                MarkShellStateDirty($"recorded user message state changed for {pane.Id}", ShellStateSaveUrgency.Immediate);
            }

            RefreshLightweightPaneActivityChromeIfChanged(pane, activityFingerprint);
        };
        pane.Control.SessionNavigationRequested += (_, args) => RouteSessionNavigationRequest(pane, args.Request);
        pane.Control.PermissionDebugInfoRequested += (_, args) => PopulatePermissionDebugInfo(pane, args);
        pane.Control.ChildSessionsChanged += (_, args) =>
        {
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
            _diagnostics.Increment("control.child-sessions-changed.total");
            _diagnostics.Add("control.child-sessions.observed.total", args.ChildSessions.Count);
#endif
            if (TrackPaneSessionIdentity(pane))
            {
                MarkShellStateDirty($"child session source identity changed for {pane.Id}", ShellStateSaveUrgency.Immediate);
            }
            ObserveSourcePaneChildSessions(pane, args.ChildSessions);
        };
        pane.Control.ChildTaskLifecyclesChanged += (_, args) =>
        {
            if (TrackPaneSessionIdentity(pane))
            {
                MarkShellStateDirty($"task source identity changed for {pane.Id}", ShellStateSaveUrgency.Immediate);
            }
            ObserveSourcePaneChildTaskLifecycles(pane, args.ChildTaskLifecycles);
        };
        pane.Control.TaskStarted += (_, args) =>
        {
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
            _diagnostics.Increment("control.task-started.total");
#endif
            ObserveSourcePaneTaskStarted(pane, args.Task);
        };
        pane.Control.TaskFinished += (_, args) =>
        {
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
            _diagnostics.Increment("control.task-finished.total");
#endif
            ObserveSourcePaneTaskFinished(pane, args.Task);
        };
        pane.Control.PendingInteractionStateChanged += (_, args) => ApplyPanePassivePendingInteractionState(pane, args);
        pane.Control.UnreadOperatorInputStateChanged += (_, args) =>
        {
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
            _diagnostics.Increment("control.unread-operator-input-state-changed.total");
#endif
            if (pane.HasUnreadOperatorInput == args.HasUnreadOperatorInput)
            {
                return;
            }

            pane.HasUnreadOperatorInput = args.HasUnreadOperatorInput;
            if (TryFindPaneOwner(pane, out var ownerTab))
            {
                RefreshWorkspaceUnreadChrome(ownerTab);
            }
        };
        pane.Control.SessionStateChanged += (_, args) =>
        {
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
            _diagnostics.Increment("control.session-state-changed.total");
            _diagnostics.IncrementCategory("control.session-state", args.State.ToString());
#endif
            var activityFingerprint = CreatePaneActivityFingerprint(pane);
            pane.LastKnownSessionState = args.State;
            pane.LastKnownSessionStatusText = args.StatusText;

            if (TrackPaneSessionIdentity(pane))
            {
                MarkShellStateDirty($"session state changed for {pane.Id}", ShellStateSaveUrgency.Immediate);
            }

            ObserveSourcePaneChildTaskLifecycles(pane, pane.Control.ChildTaskLifecycles);
            ObserveAllActiveSubagentSlotActivity(pane);
            RefreshLightweightPaneActivityChromeIfChanged(pane, activityFingerprint);
        };
        pane.Control.ApprovalRequested += (_, args) =>
        {
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
            _diagnostics.Increment("control.approval-requested.total");
            _diagnostics.IncrementCategory("control.pending-interaction.kind", args.Question is not null ? "question" : args.Approval is not null ? "approval" : "none");
#endif
            var activityFingerprint = CreatePaneActivityFingerprint(pane);
            pane.HasPendingApprovalRequest = args.Approval is not null;
            pane.HasPendingQuestionRequest = args.Question is not null;
            if (TrackPaneSessionIdentity(pane))
            {
                MarkShellStateDirty($"approval requested for {pane.Id}", ShellStateSaveUrgency.Immediate);
            }

            ObserveAllActiveSubagentSlotActivity(pane);
            RefreshLightweightPaneActivityChromeIfChanged(pane, activityFingerprint);
        };
        pane.Control.ErrorRaised += (_, args) =>
        {
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
            _diagnostics.Increment("control.error-raised.total");
#endif
            var activityFingerprint = CreatePaneActivityFingerprint(pane);
            pane.HasRaisedError = true;
            pane.LastRaisedErrorMessage = args.Message;
            if (TrackPaneSessionIdentity(pane))
            {
                MarkShellStateDirty($"error raised for {pane.Id}", ShellStateSaveUrgency.Immediate);
            }

            RefreshLightweightPaneActivityChromeIfChanged(pane, activityFingerprint);
        };
    }

    private void ApplyPanePassivePendingInteractionState(ZellijSamplePane pane, OpenCodeControl.OpenCodePendingInteractionStateChangedEventArgs args)
    {
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
        _diagnostics.Increment("control.pending-interaction-state-changed.total");
        _diagnostics.IncrementCategory("control.pending-interaction.passive-kind", args.HasPendingQuestionRequest ? "question" : args.HasPendingApprovalRequest ? "approval" : "none");
#endif
        var activityFingerprint = CreatePaneActivityFingerprint(pane);
        pane.HasPendingApprovalRequest = args.HasPendingApprovalRequest;
        pane.HasPendingQuestionRequest = args.HasPendingQuestionRequest;

        ObserveAllActiveSubagentSlotActivity(pane);
        RefreshLightweightPaneActivityChromeIfChanged(pane, activityFingerprint);
    }

    private void PopulatePermissionDebugInfo(ZellijSamplePane childPane, OpenCodePermissionDebugInfoRequestedEventArgs args)
    {
        var paneLink = CreatePermissionDebugPaneLink(childPane);
        var limitations = new List<string>();
        if (!paneLink.Available || string.IsNullOrWhiteSpace(paneLink.SourcePaneId))
        {
            limitations.Add("Child pane has no validated source-pane linkage in the sample host.");
            args.SetHostSnapshot(new OpenCodePermissionDebugInfoHostSnapshot(
                PaneLink: paneLink,
                ParentSource: new OpenCodePermissionDebugInfoParentSourceSnapshot(false, paneLink.UnavailableReason ?? "source-pane-link-missing"),
                TaskBinding: new OpenCodePermissionDebugInfoTaskBindingSnapshot(false, RejectionReasons: [paneLink.UnavailableReason ?? "source-pane-link-missing"]),
                EventRefreshStatus: new OpenCodePermissionDebugInfoEventRefreshStatusSnapshot(false, "source-pane-link-missing"),
                Classification: "no-source-pane-link",
                Limitations: limitations));
            return;
        }

        if (!TryFindPaneById(paneLink.SourcePaneId, out var sourcePane))
        {
            limitations.Add("Source pane id was recorded by the child pane, but the pane no longer exists.");
            args.SetHostSnapshot(new OpenCodePermissionDebugInfoHostSnapshot(
                PaneLink: paneLink with { Available = false, UnavailableReason = "source-pane-not-found" },
                ParentSource: new OpenCodePermissionDebugInfoParentSourceSnapshot(false, "source-pane-not-found"),
                TaskBinding: new OpenCodePermissionDebugInfoTaskBindingSnapshot(false, RejectionReasons: ["source-pane-not-found"]),
                EventRefreshStatus: new OpenCodePermissionDebugInfoEventRefreshStatusSnapshot(false, "source-pane-not-found"),
                Classification: "no-source-pane-link",
                Limitations: limitations));
            return;
        }

        var taskBinding = CreatePermissionDebugTaskBinding(childPane, sourcePane, args.Request);
        if (!taskBinding.Available)
        {
            limitations.AddRange(taskBinding.RejectionReasons ?? ["safe-task-binding-rejected"]);
            args.SetHostSnapshot(new OpenCodePermissionDebugInfoHostSnapshot(
                paneLink,
                new OpenCodePermissionDebugInfoParentSourceSnapshot(false, "safe-task-binding-rejected"),
                taskBinding,
                new OpenCodePermissionDebugInfoEventRefreshStatusSnapshot(false, "safe-task-binding-rejected"),
                ClassifyPermissionDebugInfo(
                    new OpenCodePermissionDebugInfoParentSourceSnapshot(false, "safe-task-binding-rejected"),
                    taskBinding,
                    new OpenCodePermissionDebugInfoEventRefreshStatusSnapshot(false, "safe-task-binding-rejected"),
                    args.Request),
                limitations));
            return;
        }

        var parentSource = sourcePane.Control.CreatePermissionDebugInfoParentSourceSnapshot(sourcePane.Id);
        var eventRefreshStatus = sourcePane.Control.CreatePermissionDebugInfoEventRefreshStatusSnapshot(args.Request);
        if (!eventRefreshStatus.Available)
        {
            limitations.Add(eventRefreshStatus.UnavailableReason ?? "runtime-diagnostics-unavailable");
        }

        var classification = ClassifyPermissionDebugInfo(parentSource, taskBinding, eventRefreshStatus, args.Request);
        args.SetHostSnapshot(new OpenCodePermissionDebugInfoHostSnapshot(
            paneLink,
            parentSource,
            taskBinding,
            eventRefreshStatus,
            classification,
            limitations));
    }

    private OpenCodePermissionDebugInfoPaneLinkSnapshot CreatePermissionDebugPaneLink(ZellijSamplePane childPane)
    {
        if (childPane.IsControlledSubagentNavigationPane)
        {
            return string.IsNullOrWhiteSpace(childPane.ControlledSubagentSourcePaneId)
                ? new OpenCodePermissionDebugInfoPaneLinkSnapshot(false, "controlled-navigation-source-pane-missing", childPane.Id, "controlled-subagent-navigation", LinkMode: "controlled-navigation")
                : new OpenCodePermissionDebugInfoPaneLinkSnapshot(true, ChildPaneId: childPane.Id, ChildPaneKind: "controlled-subagent-navigation", SourcePaneId: childPane.ControlledSubagentSourcePaneId, LinkMode: "controlled-navigation");
        }

        if (childPane.IsSubagentSlot)
        {
            return new OpenCodePermissionDebugInfoPaneLinkSnapshot(
                true,
                ChildPaneId: childPane.Id,
                ChildPaneKind: "subagent-slot",
                SourcePaneId: childPane.SubagentSourcePaneId,
                LinkMode: "subagent-slot",
                SlotIndex: childPane.SubagentSlotIndex,
                SlotOrdinal: childPane.SubagentActivationOrdinal);
        }

        return new OpenCodePermissionDebugInfoPaneLinkSnapshot(false, "pane-is-not-controlled-child-or-subagent", childPane.Id, "regular");
    }

    private OpenCodePermissionDebugInfoTaskBindingSnapshot CreatePermissionDebugTaskBinding(
        ZellijSamplePane childPane,
        ZellijSamplePane sourcePane,
        OpenCodePermissionDebugInfoRequestContext request)
    {
        var rejectionReasons = new List<string>();
        var childSessionId = string.IsNullOrWhiteSpace(request.SessionId) ? childPane.Control.ActiveSessionId : request.SessionId;
        if (string.IsNullOrWhiteSpace(childSessionId))
        {
            rejectionReasons.Add("child-session-id-missing");
        }

        var expectedReference = childPane.SubagentSessionReference;
        var matches = sourcePane.Control.SessionBoundTasks
            .Where(task => string.Equals(task.ChildSession.SessionId, childSessionId, StringComparison.Ordinal))
            .ToArray();
        if (expectedReference is not null)
        {
            matches = matches
                .Where(task => string.Equals(task.ParentSessionId, expectedReference.ParentSessionId, StringComparison.Ordinal)
                    && string.Equals(task.SourceMessageId, expectedReference.SourceMessageId, StringComparison.Ordinal)
                    && string.Equals(task.ToolCallId, expectedReference.SourceToolCallId, StringComparison.Ordinal))
                .ToArray();
        }

        OpenCodeSessionReference? hostActivationMatch = null;
        if (matches.Length == 0 && expectedReference is not null)
        {
            hostActivationMatch = sourcePane.SubagentActivationRegistry.Values
                .Select(static activation => activation.Reference)
                .FirstOrDefault(reference => string.Equals(reference.SessionId, childSessionId, StringComparison.Ordinal)
                    && string.Equals(reference.ParentSessionId, expectedReference.ParentSessionId, StringComparison.Ordinal)
                    && string.Equals(reference.SourceMessageId, expectedReference.SourceMessageId, StringComparison.Ordinal)
                    && string.Equals(reference.SourceToolCallId, expectedReference.SourceToolCallId, StringComparison.Ordinal));
        }

        if (matches.Length == 0 && hostActivationMatch is null)
        {
            rejectionReasons.Add("source-session-bound-task-missing");
        }
        else if (matches.Length > 1)
        {
            rejectionReasons.Add("source-session-bound-task-ambiguous");
        }

        var selected = matches.Length == 1 ? matches[0] : null;
        if (selected is not null && !selected.IsActive)
        {
            rejectionReasons.Add("source-session-bound-task-not-active");
        }

        var sourceForeground = CurrentArrangement?.VisiblePanes.Any(assignment => string.Equals(assignment.Pane.Id, sourcePane.Id, StringComparison.Ordinal)) == true;
        var terminal = selected?.IsFinished;
        var active = selected?.IsActive;
        var bindingAvailable = rejectionReasons.Count == 0;
        var matchCount = matches.Length == 0 && hostActivationMatch is not null ? 1 : matches.Length;
        return new OpenCodePermissionDebugInfoTaskBindingSnapshot(
            bindingAvailable,
            ExpectedParentSessionId: bindingAvailable ? expectedReference?.ParentSessionId ?? selected?.ParentSessionId ?? hostActivationMatch?.ParentSessionId : null,
            ExpectedSourceMessageId: bindingAvailable ? expectedReference?.SourceMessageId ?? selected?.SourceMessageId ?? hostActivationMatch?.SourceMessageId : null,
            ExpectedToolCallId: bindingAvailable ? expectedReference?.SourceToolCallId ?? selected?.ToolCallId ?? hostActivationMatch?.SourceToolCallId : null,
            ChildSessionId: childSessionId,
            ChildToolCallId: request.ToolCallId,
            ChildMessageId: request.MessageId,
            MatchCount: bindingAvailable ? matchCount : 0,
            SelectedTaskKey: bindingAvailable ? (selected?.TaskKey.StableId ?? CreatePermissionDebugTaskKey(hostActivationMatch)) : null,
            SelectedTaskStatus: bindingAvailable ? (selected?.Status.ToString() ?? (hostActivationMatch is null ? null : "host-activation")) : null,
            Active: bindingAvailable ? (active ?? (hostActivationMatch is null ? null : true)) : null,
            Foreground: bindingAvailable ? sourceForeground : null,
            Terminal: bindingAvailable ? (terminal ?? (hostActivationMatch is null ? null : false)) : null,
            Background: bindingAvailable ? !sourceForeground : null,
            RejectionReasons: rejectionReasons);
    }

    private static string? CreatePermissionDebugTaskKey(OpenCodeSessionReference? reference)
    {
        return reference is null
            || string.IsNullOrWhiteSpace(reference.ParentSessionId)
            || string.IsNullOrWhiteSpace(reference.SourceMessageId)
            || string.IsNullOrWhiteSpace(reference.SourceToolCallId)
            ? null
            : new OpenCodeSessionBoundTaskKey(reference.ParentSessionId, reference.SourceMessageId, reference.SourceToolCallId).StableId;
    }

    private static string ClassifyPermissionDebugInfo(
        OpenCodePermissionDebugInfoParentSourceSnapshot parentSource,
        OpenCodePermissionDebugInfoTaskBindingSnapshot taskBinding,
        OpenCodePermissionDebugInfoEventRefreshStatusSnapshot eventRefreshStatus,
        OpenCodePermissionDebugInfoRequestContext request)
    {
        if (!taskBinding.Available)
        {
            return "safe-binding-missing";
        }

        if (!request.Current || request.Stale)
        {
            return "request-stale";
        }

        if (!eventRefreshStatus.Available || !eventRefreshStatus.ChildOperatorEventObserved)
        {
            return "child-operator-event-not-observed";
        }

        if (!eventRefreshStatus.PermissionRouteObserved
            || eventRefreshStatus.PermissionRouteContainedTarget is null)
        {
            return "permission-route-missing-target";
        }

        if (eventRefreshStatus.PermissionRouteContainedTarget == false)
        {
            if (eventRefreshStatus.PermissionRouteTargetPresenceCount.GetValueOrDefault() > 0)
            {
                return "request-stale";
            }

            return "permission-route-missing-target";
        }

        var routedApprovalIds = parentSource.RoutedPendingApprovalIds ?? Array.Empty<string>();
        if (eventRefreshStatus.RoutedSelectedContainedTarget == true
            && !routedApprovalIds.Contains(request.RequestId, StringComparer.Ordinal))
        {
            return "routed-selected-but-ui-suppressed";
        }

        if (eventRefreshStatus.PermissionRouteContainedTarget == true
            && !routedApprovalIds.Contains(request.RequestId, StringComparer.Ordinal))
        {
            if (string.Equals(eventRefreshStatus.LatestPermissionRouteApplyStatus, "discarded:operator-state-revision", StringComparison.Ordinal))
            {
                return "apply-discarded";
            }

            var safeTaskReason = eventRefreshStatus.TargetSafeTask?.RejectionReasonCounts?
                .Select(static reason => reason.Id)
                .FirstOrDefault(static reason => !string.IsNullOrWhiteSpace(reason));
            return string.IsNullOrWhiteSpace(safeTaskReason)
                ? "safe-route-rejected"
                : $"safe-route-rejected:{safeTaskReason}";
        }

        if (routedApprovalIds.Contains(request.RequestId, StringComparer.Ordinal)
            && string.Equals(parentSource.VisiblePendingKind, "routed-approval", StringComparison.Ordinal))
        {
            return "routed-selected-visible";
        }

        return "routed-selected-but-ui-suppressed";
    }

    private void ConfigurePanePersistence(ZellijSamplePane pane)
    {
        pane.Control.StorageRoot = _paneStorageRoot;
        pane.Control.PersistenceOptions = _paneStorageRoot is null
            ? OpenCodePersistenceOptions.Disabled
            : PanePersistenceOptions;
    }

    private static string? ResolvePaneStorageRoot(ZellijSampleHostSettings settings)
    {
        if (!settings.ShellStateEnabled || string.IsNullOrWhiteSpace(settings.ShellStatePath))
        {
            return null;
        }

        var shellStatePath = Path.GetFullPath(settings.ShellStatePath);
        var shellStateRoot = Path.GetDirectoryName(shellStatePath);
        return string.IsNullOrWhiteSpace(shellStateRoot)
            ? null
            : Path.Combine(shellStateRoot, "runtime-storage");
    }

    private string? ResolveCurrentRidPrivateSidecarStateRoot(ZellijSampleWorkspaceReference workspace)
    {
        return workspace.AcquisitionKind == OpenCodeRuntimeAcquisitionKind.BuiltInCurrentRid
               && workspace.TargetKind == ZellijSampleWorkspaceTargetKind.LocalCurrentRid
               && workspace.ServerEndpoint is null
               && !string.IsNullOrWhiteSpace(_settings.EnvironmentRoot)
            ? Path.Combine(_settings.EnvironmentRoot, "sidecar-state")
            : null;
    }

    private bool TrackPaneSessionIdentity(ZellijSamplePane pane)
    {
        if (!TryFindPaneOwner(pane, out _))
        {
            return false;
        }

        var previousRestoredSessionId = pane.RestoredSessionId;
        var previousRunTarget = pane.SessionRunTarget;
        var previousBinding = pane.RestoredSessionBinding;
        var activeSessionId = pane.Control.ActiveSessionId;
        if (!string.IsNullOrWhiteSpace(activeSessionId))
        {
            if (pane.IsControlledSubagentNavigationPane
                && !string.Equals(pane.SubagentSessionReference?.SessionId, activeSessionId, StringComparison.Ordinal))
            {
                ClearControlledSubagentNavigationPane(pane);
            }

            pane.ObservedActiveSessionInCurrentRun = true;
            pane.RestoredSessionId = activeSessionId;
            pane.SessionRunTarget = ToRunTargetState(pane.Control.CurrentRunTarget) ?? pane.SessionRunTarget;
            pane.RestoredSessionBinding = (pane.AppliedWorkspace ?? NormalizeWorkspaceReference(GetEffectiveWorkspaceReference(FindPaneOwner(pane), pane))).ToSessionBinding();
            RetireReplacedSourceConversation(pane, previousRestoredSessionId);
            return !string.Equals(previousRestoredSessionId, pane.RestoredSessionId, StringComparison.Ordinal)
                || !Equals(previousRunTarget, pane.SessionRunTarget)
                || !Equals(previousBinding, pane.RestoredSessionBinding);
        }

        if (pane.ObservedActiveSessionInCurrentRun)
        {
            pane.RestoredSessionId = null;
            pane.SessionRunTarget = null;
            pane.RestoredSessionBinding = null;
            RetireReplacedSourceConversation(pane, previousRestoredSessionId);
        }

        return !string.Equals(previousRestoredSessionId, pane.RestoredSessionId, StringComparison.Ordinal)
            || !Equals(previousRunTarget, pane.SessionRunTarget)
            || !Equals(previousBinding, pane.RestoredSessionBinding);
    }

    private void RetireReplacedSourceConversation(ZellijSamplePane pane, string? previousSessionId)
    {
        if (IsMonitorChildPane(pane)
            || string.IsNullOrWhiteSpace(previousSessionId)
            || string.Equals(previousSessionId, pane.RestoredSessionId, StringComparison.Ordinal))
        {
            return;
        }

        ClearSourceConversationHistory(pane);
        // This boundary is observed synchronously; the existing authored-close path owns
        // pending slot startup/shutdown and reports a failed close without deleting the pane.
        _ = CloseOwnedSubagentSlotsForSourcePaneAsync(pane, $"Conversation changed for {pane.Title}");
    }

    private string? ResolvePaneHeaderTitleOverride(ZellijSamplePane pane, ZellijPaneAssignment? assignment = null)
    {
        return pane.CustomTitleOverride ?? ResolvePaneAssignment(pane, assignment)?.ExplicitLayoutPaneTitle;
    }

    private static string? NormalizePaneTitleOverride(string? title)
    {
        var normalizedTitle = title?.Trim();
        return string.IsNullOrWhiteSpace(normalizedTitle) ? null : normalizedTitle;
    }

    private string ResolvePaneDisplayTitle(ZellijSamplePane pane, ZellijPaneAssignment? assignment = null)
    {
        var resolvedAssignment = ResolvePaneAssignment(pane, assignment);
        var explicitLayoutPaneTitle = resolvedAssignment?.ExplicitLayoutPaneTitle;
        if (!string.IsNullOrWhiteSpace(explicitLayoutPaneTitle))
        {
            return string.Equals(explicitLayoutPaneTitle, pane.Title, StringComparison.Ordinal)
                ? explicitLayoutPaneTitle
                : $"{explicitLayoutPaneTitle} - {pane.Title}";
        }

        return string.IsNullOrWhiteSpace(resolvedAssignment?.DisplayTitle)
            ? pane.Title
            : resolvedAssignment!.DisplayTitle;
    }

    private ZellijPaneAssignment? ResolvePaneAssignment(ZellijSamplePane pane, ZellijPaneAssignment? assignment)
    {
        return assignment
            ?? CurrentArrangement?.VisiblePanes.FirstOrDefault(candidate => string.Equals(candidate.Pane.Id, pane.Id, StringComparison.Ordinal));
    }

    private static bool IsWorkspaceEditAffordanceVisible(ZellijSamplePane pane)
    {
        return !IsMonitorChildPane(pane);
    }

    private static bool HasPanePromptWorkspaceSwitchBlock(ZellijSamplePane pane)
    {
        return pane.HasRecordedUserPrompt || pane.HasSubmittedPromptInCurrentRun;
    }

    private static bool HasRuntimeStartupFailed(ZellijSamplePane pane)
    {
        return pane.StartupFailed && pane.StartupFailureKind == ZellijSampleStartupFailureKind.RuntimeStartupFailed;
    }

    private static bool HasExternalRuntimeStartupFailed(ZellijSamplePane pane)
    {
        return pane.StartupFailed && pane.StartupFailureKind == ZellijSampleStartupFailureKind.ExternalRuntimeStartupFailed;
    }

    private void MarkPaneCatalogBootstrapBlocked(ZellijSamplePane pane, ZellijSampleModelCatalog catalog, string? message)
    {
        var catalogResolution = TryFindPaneOwner(pane, out var ownerTab)
            ? new CatalogResolutionFailureContext(NormalizeWorkspaceReference(GetEffectiveWorkspaceReference(ownerTab, pane)), catalog)
            : null;
        if (catalog.Status == ZellijSampleModelCatalogStatus.BuiltInSidecarStartupFailed)
        {
            MarkPaneStartupFailed(pane, ZellijSampleStartupFailureKind.RuntimeStartupFailed, message, catalogResolution);
            return;
        }

        if (catalog.Status == ZellijSampleModelCatalogStatus.ExternalRuntimeStartupFailed)
        {
            MarkPaneStartupFailed(pane, ZellijSampleStartupFailureKind.ExternalRuntimeStartupFailed, message, catalogResolution);
            return;
        }

        MarkPaneStartupFailed(pane, ZellijSampleStartupFailureKind.ConfigurationBlocked, message, catalogResolution);
    }

    private void MarkPaneStartupFailed(
        ZellijSamplePane pane,
        ZellijSampleStartupFailureKind kind,
        string? message,
        CatalogResolutionFailureContext? catalogResolution = null)
    {
        pane.IsStarted = false;
        pane.StartupFailed = true;
        pane.StartupFailureKind = kind;
        pane.LastStartupErrorDetails = CreateStartupFailureDetails(pane, null, message, catalogResolution);
    }

    private void MarkPaneRuntimeStartupFailed(ZellijSamplePane pane, Exception exception)
    {
        pane.IsStarted = false;
        pane.StartupFailed = true;
        pane.StartupFailureKind = pane.Control.RuntimeConfiguration?.ServerEndpoint is null
            ? ZellijSampleStartupFailureKind.RuntimeStartupFailed
            : ZellijSampleStartupFailureKind.ExternalRuntimeStartupFailed;
        pane.LastStartupErrorDetails = CreateStartupFailureDetails(pane, exception);
    }

    private static void ClearPaneStartupFailure(ZellijSamplePane pane)
    {
        pane.StartupFailed = false;
        pane.StartupFailureKind = ZellijSampleStartupFailureKind.None;
        pane.LastStartupErrorDetails = null;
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

    private static string FormatStatusWithWorkspaceWarning(string status, string? warning)
    {
        return string.IsNullOrWhiteSpace(warning) ? status : $"{status} {warning}";
    }

    private static string? TryGetWorkspaceSuccessWarning(ZellijSampleWorkspaceReference workspace)
    {
        return TryNormalizeWorkspaceReference(workspace, out _, out var warning) ? warning : null;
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
            Background = Brush.Parse("#090E15"),
            BorderBrush = Brush.Parse("#1D2734"),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            Padding = new Thickness(2, 2, 2, 0),
            ClipToBounds = false,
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
        _promptHistory = state.PromptHistory;
        var tabs = new List<ZellijSampleTab>();
        foreach (var tabState in state.Tabs)
        {
            var tabWorkspace = CreateWorkspaceReferenceFromState(
                string.IsNullOrWhiteSpace(tabState.WorkspacePath) ? fallbackWorkspacePath : tabState.WorkspacePath,
                tabState.WorkspaceTarget);
            var restoredPanes = tabState.Panes.Select(paneState =>
            {
                var (subagentPanelsMode, fixedRecentCount) = NormalizeRestoredSubagentPanelsSettings(
                    paneState.SubagentPanelsMode,
                    paneState.SubagentPanelsFixedRecentCount);
                var pane = new ZellijSamplePane(
                    paneState.Id,
                    paneState.Title,
                    string.IsNullOrWhiteSpace(paneState.WorkspaceOverride) ? null : paneState.WorkspaceOverride)
                {
                    PreferredModel = TryReadModelSelection(paneState.PreferredModel),
                    SubagentPanelsFixedRecentCount = fixedRecentCount,
                    SubagentPanelsMode = subagentPanelsMode,
                    CustomTitleOverride = NormalizePaneTitleOverride(paneState.CustomTitleOverride),
                    SubagentSourcePaneId = string.IsNullOrWhiteSpace(paneState.SubagentSourcePaneId) ? null : paneState.SubagentSourcePaneId,
                    SubagentSlotIndex = paneState.SubagentSlotIndex,
                    SubagentSessionReference = paneState.SubagentSessionReference,
                    SubagentActivationOrdinal = paneState.SubagentActivationOrdinal,
                    WorkspaceOverrideReference = string.IsNullOrWhiteSpace(paneState.WorkspaceOverride)
                        ? null
                        : CreateWorkspaceReferenceFromState(paneState.WorkspaceOverride, paneState.WorkspaceOverrideTarget),
                    RestoredSessionBinding = paneState.SessionBinding,
                };

                var restoredPromptDraft = NormalizePromptDraft(paneState.PromptDraft);
                if (restoredPromptDraft is not null && !IsMonitorChildPane(pane))
                {
                    pane.PromptDraft = restoredPromptDraft;
                    pane.Control.SetDraft(restoredPromptDraft);
                }

                if (subagentPanelsMode != ZellijSampleSubagentPanelsMode.Off)
                {
                    foreach (var activation in paneState.SubagentActivationRegistry)
                    {
                        UpsertSubagentActivation(pane, activation.Reference, activation.ActivationOrdinal);
                    }
                }

                return pane;
            }).Select(pane =>
            {
                var paneState = tabState.Panes.First(statePane => string.Equals(statePane.Id, pane.Id, StringComparison.Ordinal));
                var effectiveWorkspace = pane.WorkspaceOverrideReference ?? tabWorkspace;
                var allowPathOnlySessionBinding = paneState.WorkspaceOverrideTarget?.Kind != ZellijSampleWorkspaceTargetKind.WslDistro
                    && tabState.WorkspaceTarget?.Kind != ZellijSampleWorkspaceTargetKind.WslDistro;
                var keepSession = !string.IsNullOrWhiteSpace(paneState.ExistingSessionId)
                    && IsSessionBindingCompatible(pane.RestoredSessionBinding, effectiveWorkspace, allowPathOnlySessionBinding);
                pane.RestoredSessionId = keepSession ? paneState.ExistingSessionId : null;
                pane.SessionRunTarget = keepSession ? paneState.SessionRunTarget : null;
                pane.RestoredSessionBinding = keepSession
                    ? CreateSessionBindingForWorkspace(effectiveWorkspace)
                    : null;
                if (pane.IsSubagentSlot)
                {
                    if (!keepSession)
                    {
                        pane.SubagentSessionReference = null;
                        pane.SubagentActivationOrdinal = null;
                    }

                    ConfigureSubagentSlotControl(pane);
                }

                return pane;
            }).ToArray();
            var panes = DropRestoredSubagentSlotsWithoutConfiguredSource(restoredPanes);
            foreach (var slot in panes.Where(pane => pane.IsSubagentSlot && pane.SubagentSessionReference is not null && pane.SubagentActivationOrdinal is not null))
            {
                var source = panes.FirstOrDefault(candidate => string.Equals(candidate.Id, slot.SubagentSourcePaneId, StringComparison.Ordinal));
                if (source is not null && slot.SubagentActivationOrdinal is { } activationOrdinal)
                {
                    UpsertSubagentActivation(source, slot.SubagentSessionReference!, activationOrdinal);
                }
            }

            var tab = new ZellijSampleTab(
                tabState.Id,
                tabState.Title,
                tabWorkspace,
                panes)
            {
                SelectedLayoutName = tabState.SelectedLayoutName,
                WorkspaceDefaultModel = TryReadModelSelection(tabState.WorkspaceDefaultModel),
                WorkspaceIconId = ZellijWorkspaceIconCatalog.NormalizeIconId(tabState.WorkspaceIconId),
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

    private static ZellijSamplePane[] DropRestoredSubagentSlotsWithoutConfiguredSource(IReadOnlyList<ZellijSamplePane> panes)
    {
        var configuredSourcePaneIds = panes
            .Where(pane => !pane.IsSubagentSlot && RestoredSubagentPanelSourceCanOwnSlots(pane))
            .Select(pane => pane.Id)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var source in panes.Where(pane => !pane.IsSubagentSlot && !configuredSourcePaneIds.Contains(pane.Id)))
        {
            source.SubagentActivationRegistry.Clear();
        }

        return panes
            .Where(pane => !pane.IsSubagentSlot
                || (!string.IsNullOrWhiteSpace(pane.SubagentSourcePaneId)
                    && configuredSourcePaneIds.Contains(pane.SubagentSourcePaneId)))
            .ToArray();
    }

    private static bool RestoredSubagentPanelSourceCanOwnSlots(ZellijSamplePane pane)
    {
        return pane.SubagentPanelsMode == ZellijSampleSubagentPanelsMode.FixedRecent
            && IsValidFixedRecentSubagentPanelsCount(pane.SubagentPanelsFixedRecentCount);
    }

    private static (ZellijSampleSubagentPanelsMode Mode, int FixedRecentCount) NormalizeRestoredSubagentPanelsSettings(
        ZellijSampleSubagentPanelsMode mode,
        int fixedRecentCount)
    {
        if (mode == ZellijSampleSubagentPanelsMode.FixedRecent)
        {
            return IsValidFixedRecentSubagentPanelsCount(fixedRecentCount)
                ? (ZellijSampleSubagentPanelsMode.FixedRecent, fixedRecentCount)
                : (ZellijSampleSubagentPanelsMode.Off, 0);
        }

        return mode == ZellijSampleSubagentPanelsMode.AllActive
            ? (ZellijSampleSubagentPanelsMode.AllActive, 0)
            : (ZellijSampleSubagentPanelsMode.Off, 0);
    }

    private ZellijSampleShellState ExportShellState()
    {
        CapturePromptDraftSnapshots(force: true);
        return new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            ActiveTab.Id,
            _primaryWorkspaceId,
            _workspaceHeadersOnLeft,
            _nextWorkspaceOrdinal,
            _tabs.Select(tab => new ZellijSampleShellTabState(
                tab.Id,
                tab.Title,
                tab.WorkspacePath,
                tab.SelectedLayoutName,
                tab.NextPaneOrdinal,
                new Dictionary<string, string>(tab.SelectedStackedPaneIds, StringComparer.Ordinal),
                tab.Panes.Where(pane => !IsTransientAllActiveSubagentSlot(pane)).Select(pane =>
                {
                    var activeSessionId = pane.Control.ActiveSessionId;
                    var existingSessionId = activeSessionId ?? (pane.ObservedActiveSessionInCurrentRun ? null : pane.RestoredSessionId);
                    var sessionRunTarget = ResolveExportedSessionRunTarget(pane, existingSessionId);
                    var sessionBinding = ResolveExportedSessionBinding(tab, pane, existingSessionId);
                    return new ZellijSampleShellPaneState(
                        pane.Id,
                        pane.Title,
                        pane.WorkspaceOverride,
                        existingSessionId)
                    {
                        PreferredModel = pane.PreferredModel,
                        SessionRunTarget = sessionRunTarget,
                        CustomTitleOverride = pane.CustomTitleOverride,
                        WorkspaceOverrideTarget = pane.WorkspaceOverrideReference?.ToState(),
                        SessionBinding = sessionBinding,
                        SubagentPanelsFixedRecentCount = pane.SubagentPanelsFixedRecentCount,
                        SubagentPanelsMode = GetEffectiveSubagentPanelsMode(pane),
                        SubagentActivationRegistry = pane.SubagentPanelsMode == ZellijSampleSubagentPanelsMode.AllActive
                            ? Array.Empty<ZellijSampleSubagentActivationState>()
                            : pane.SubagentActivationRegistry.Values
                            .OrderBy(activation => activation.ActivationOrdinal)
                            .Select(activation => new ZellijSampleSubagentActivationState(activation.Reference, activation.ActivationOrdinal))
                            .ToArray(),
                        SubagentSourcePaneId = pane.IsSubagentSlot ? pane.SubagentSourcePaneId : null,
                        SubagentSlotIndex = pane.IsSubagentSlot ? pane.SubagentSlotIndex : null,
                        SubagentSessionReference = pane.IsSubagentSlot ? pane.SubagentSessionReference : null,
                        SubagentActivationOrdinal = pane.IsSubagentSlot ? pane.SubagentActivationOrdinal : null,
                        PromptDraft = IsPromptDraftPersistenceEligible(pane) ? pane.PromptDraft : null,
                    };
                }).ToArray())
            {
                WorkspaceDefaultModel = tab.WorkspaceDefaultModel,
                WorkspaceTarget = tab.Workspace.ToState(),
                WorkspaceIconId = ZellijWorkspaceIconCatalog.NormalizeIconId(tab.WorkspaceIconId),
            }).ToArray()) { PromptHistory = _promptHistory };
    }

    private bool IsTransientAllActiveSubagentSlot(ZellijSamplePane pane)
    {
        return pane.IsSubagentSlot
            && !string.IsNullOrWhiteSpace(pane.SubagentSourcePaneId)
            && TryFindPaneById(pane.SubagentSourcePaneId, out var sourcePane)
            && sourcePane.SubagentPanelsMode == ZellijSampleSubagentPanelsMode.AllActive;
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

    private static ZellijSampleSessionBindingState? ResolveExportedSessionBinding(ZellijSampleTab tab, ZellijSamplePane pane, string? existingSessionId)
    {
        return string.IsNullOrWhiteSpace(existingSessionId)
            ? null
            : CreateSessionBindingForWorkspace(pane.AppliedWorkspace ?? GetEffectiveWorkspaceReference(tab, pane));
    }

    private static ZellijSampleSessionBindingState CreateSessionBindingForWorkspace(ZellijSampleWorkspaceReference workspace)
    {
        return NormalizeWorkspaceReference(workspace).ToSessionBinding();
    }

    private static OpenCodeModelSelection? TryReadModelSelection(object? value)
    {
        if (value is OpenCodeModelSelection selection
            && !string.IsNullOrWhiteSpace(selection.ProviderId)
            && !string.IsNullOrWhiteSpace(selection.ModelId))
        {
            return new OpenCodeModelSelection(selection.ProviderId, selection.ModelId, NormalizeOptionalModelVariant(selection.Variant));
        }

        if (value is not JsonElement element || element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        if (element.ValueKind != JsonValueKind.Object
            || !TryGetJsonString(element, "providerId", out var providerId)
            || !TryGetJsonString(element, "modelId", out var modelId))
        {
            return null;
        }

        var variant = TryGetJsonString(element, "variant", out var rawVariant)
            ? NormalizeOptionalModelVariant(rawVariant)
            : null;
        return new OpenCodeModelSelection(providerId, modelId, variant);
    }

    private static string? NormalizeOptionalModelVariant(string? variant)
    {
        return string.IsNullOrWhiteSpace(variant) ? null : variant;
    }

    private static bool TryGetJsonString(JsonElement element, string propertyName, out string value)
    {
        value = string.Empty;
        if (!element.TryGetProperty(propertyName, out var property)
            || property.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        var text = property.GetString();
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        value = text;
        return true;
    }

    private async Task<bool> TrySaveConfiguredShellStateAsync()
    {
        if (!_settings.ShellStateEnabled || string.IsNullOrWhiteSpace(_settings.ShellStatePath))
        {
            return true;
        }

        try
        {
            _shellStateAutosaveTimer.Stop();
            return await FlushPendingShellStateSaveAsync(showModalOnFailure: true).ConfigureAwait(true);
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
        if (IsConfiguredShellStatePath(filePath)
            && _shellStateLock is not { Acquired: true }
            && !_allowUnlockedSaveFailureForInvalidPath)
        {
            _suppressShellStateSave = true;
            _shellStateSaveSuppressedWarning = "Shell-state save suppressed because the state-path lock is not held by this SampleHost instance.";
            _statusText = _shellStateSaveSuppressedWarning;
            return;
        }

        var serializedState = ZellijSampleShellStateStore.Serialize(ExportShellState());
        ZellijSampleShellStateStore.Save(filePath, serializedState);
        if (IsConfiguredShellStatePath(filePath))
        {
            _shellStateAutosaveTimer.Stop();
            _lastSavedShellStateBytes = serializedState;
            _lastShellStateSaveError = null;
            _shellStateDirty = false;
        }
    }

    private ZellijSampleShellStateStartupResult PrepareShellStateStartup(ZellijSampleHostSettings settings)
    {
        if (!settings.ShellStateEnabled || string.IsNullOrWhiteSpace(settings.ShellStatePath))
        {
            return ZellijSampleShellStateStore.PrepareStartup(settings);
        }

        var stateLock = ZellijSampleShellStateStore.TryAcquireLock(settings.ShellStatePath);
        if (!stateLock.Acquired)
        {
            var targetPath = Path.GetFullPath(settings.ShellStatePath);
            var directory = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrWhiteSpace(directory) && !Directory.Exists(directory))
            {
                _allowUnlockedSaveFailureForInvalidPath = true;
                return ZellijSampleShellStateStore.PrepareStartup(settings);
            }

            _suppressShellStateSave = true;
            _shellStateSaveSuppressedWarning = $"Shell-state lock could not be acquired, so shell-state saving is suppressed for this window. {stateLock.FailureMessage}";
            _statusText = _shellStateSaveSuppressedWarning;
            return ZellijSampleShellStateStartupResult.Fresh(
                NoticeTitle: "Zellij SampleHost shell state lock unavailable",
                NoticeMessage: _shellStateSaveSuppressedWarning,
                SuppressSave: true);
        }

        _shellStateLock = stateLock;
        var startupState = ZellijSampleShellStateStore.PrepareStartup(settings);
        if (startupState.Fatal || startupState.SuppressSave)
        {
            return startupState;
        }

        var deletedTempFiles = ZellijSampleShellStateStore.CleanupStaleTempFiles(settings.ShellStatePath, DateTimeOffset.UtcNow);
        if (deletedTempFiles > 0)
        {
            _statusText = $"Cleaned {deletedTempFiles} stale SampleHost shell-state temp file(s).";
        }

        return startupState;
    }

    private bool IsConfiguredShellStatePath(string filePath)
    {
        return !string.IsNullOrWhiteSpace(_settings.ShellStatePath)
            && string.Equals(Path.GetFullPath(filePath), Path.GetFullPath(_settings.ShellStatePath), StringComparison.OrdinalIgnoreCase);
    }

    private void StartPromptDraftPersistenceTimerIfEnabled()
    {
        if (_settings.ShellStateEnabled
            && !string.IsNullOrWhiteSpace(_settings.ShellStatePath)
            && !_suppressShellStateSave
            && !_promptDraftPersistenceTimer.IsEnabled)
        {
            _promptDraftPersistenceTimer.Start();
        }
    }

    private void OnPromptDraftPersistenceTimerTick(object? sender, EventArgs e)
    {
        if (CapturePromptDraftSnapshots(force: false))
        {
            MarkShellStateDirty("prompt draft changed", ShellStateSaveUrgency.Immediate);
        }

        StartPromptDraftPersistenceTimerIfEnabled();
    }

    private bool CapturePromptDraftSnapshots(bool force)
    {
        if (!this.Dispatcher.CheckAccess())
        {
            return this.Dispatcher.InvokeAsync(() => CapturePromptDraftSnapshots(force)).GetAwaiter().GetResult();
        }

#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
        var draftStart = Stopwatch.GetTimestamp();
        _diagnostics.Increment("prompt-draft.tick.total");
        if (force)
        {
            _diagnostics.Increment("prompt-draft.force-capture.total");
        }
#endif
        var now = PromptDraftClockForTesting();
        var livePaneIds = new HashSet<string>(StringComparer.Ordinal);
        var changed = false;
        var scanned = 0;
        var eligible = 0;
        var ineligible = 0;
        var changedCount = 0;
        foreach (var pane in _tabs.SelectMany(static tab => tab.Panes))
        {
            scanned++;
            if (!IsPromptDraftPersistenceEligible(pane))
            {
                ineligible++;
                ClearPromptDraftSnapshot(pane);
                continue;
            }

            eligible++;
            livePaneIds.Add(pane.Id);
            var liveDraft = NormalizePromptDraft(pane.Control.GetDraft());
            var state = GetPromptDraftPersistenceState(pane.Id, liveDraft, now);
            if (!OpenCodeEditablePrompts.Equal(state.LastObservedDraft, liveDraft))
            {
                state.LastObservedDraft = liveDraft;
                state.LastChangedAt = now;
                state.FirstUnsavedAt ??= now;
            }

            if (OpenCodeEditablePrompts.Equal(pane.PromptDraft, liveDraft))
            {
                state.FirstUnsavedAt = null;
                continue;
            }

            state.FirstUnsavedAt ??= now;
            if (force
                || now - state.LastChangedAt >= PromptDraftIdleThresholdForTesting
                || now - state.FirstUnsavedAt.Value >= PromptDraftMaxUnsavedAgeForTesting)
            {
                if (SetPromptDraftSnapshot(pane, liveDraft))
                {
                    changed = true;
                    changedCount++;
                }

                state.FirstUnsavedAt = null;
            }
        }

#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
        var staleRemoved = RemoveStalePromptDraftPersistenceStates(livePaneIds);
        _diagnostics.Add("prompt-draft.scanned-pane.total", scanned);
        _diagnostics.Add("prompt-draft.eligible-pane.total", eligible);
        _diagnostics.Add("prompt-draft.ineligible-pane.total", ineligible);
        _diagnostics.Add("prompt-draft.changed.total", changedCount);
        _diagnostics.Add("prompt-draft.stale-state-removed.total", staleRemoved);
        _diagnostics.RecordDuration("prompt-draft.tick", force ? "force" : "timer", Stopwatch.GetElapsedTime(draftStart), scanned, slowThresholdMs: 25);
#else
        RemoveStalePromptDraftPersistenceStates(livePaneIds);
#endif
        return changed;
    }

    private PromptDraftPersistenceState GetPromptDraftPersistenceState(string paneId, OpenCodeEditablePrompt? liveDraft, DateTimeOffset now)
    {
        if (_promptDraftPersistenceStates.TryGetValue(paneId, out var state))
        {
            return state;
        }

        state = new PromptDraftPersistenceState(liveDraft, now);
        _promptDraftPersistenceStates[paneId] = state;
        return state;
    }

    private int RemoveStalePromptDraftPersistenceStates(HashSet<string> livePaneIds)
    {
        var removed = 0;
        foreach (var paneId in _promptDraftPersistenceStates.Keys.ToArray())
        {
            if (!livePaneIds.Contains(paneId))
            {
                _promptDraftPersistenceStates.Remove(paneId);
                removed++;
            }
        }

        return removed;
    }

    private bool SetPromptDraftSnapshot(ZellijSamplePane pane, OpenCodeEditablePrompt? draft)
    {
        draft = NormalizePromptDraft(draft);
        if (OpenCodeEditablePrompts.Equal(pane.PromptDraft, draft))
        {
            return false;
        }

        pane.PromptDraft = draft;
        return true;
    }

    private void ClearPromptDraftSnapshot(ZellijSamplePane pane)
    {
        pane.PromptDraft = null;
        _promptDraftPersistenceStates.Remove(pane.Id);
    }

    private bool SyncPromptDraftAfterSubmittedPrompt(ZellijSamplePane pane)
    {
        var liveDraft = IsPromptDraftPersistenceEligible(pane)
            ? NormalizePromptDraft(pane.Control.GetDraft())
            : null;
        var changed = SetPromptDraftSnapshot(pane, liveDraft);
        var now = PromptDraftClockForTesting();
        _promptDraftPersistenceStates[pane.Id] = new PromptDraftPersistenceState(liveDraft, now);
        return changed;
    }

    private static OpenCodeEditablePrompt? NormalizePromptDraft(OpenCodeEditablePrompt? value)
    {
        return value is { HasContent: true } ? value : null;
    }

    private bool IsPromptDraftPersistenceEligible(ZellijSamplePane pane)
    {
        return !IsMonitorChildPane(pane)
            && !IsTransientAllActiveSubagentSlot(pane)
            && pane.Control.AllowUserInput;
    }

    private async void OnShellStateAutosaveTimerTick(object? sender, EventArgs e)
    {
        _shellStateAutosaveTimer.Stop();
        await FlushPendingShellStateSaveAsync(showModalOnFailure: false).ConfigureAwait(true);
    }

    private void MarkShellStateDirty(string reason, ShellStateSaveUrgency urgency = ShellStateSaveUrgency.Debounced)
    {
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
        _diagnostics.Increment("shell-state.dirty.total");
        _diagnostics.IncrementCategory("shell-state.dirty.reason", ZellijSampleLiveDiagnosticsRecorder.CanonicalizeReason(reason));
        _diagnostics.Increment(urgency == ShellStateSaveUrgency.Immediate ? "shell-state.dirty.immediate" : "shell-state.dirty.debounced");
#endif
        if (_shutdownStarted || !_settings.ShellStateEnabled || string.IsNullOrWhiteSpace(_settings.ShellStatePath))
        {
            return;
        }

        if (_suppressShellStateSave)
        {
            _statusText = _shellStateSaveSuppressedWarning ?? "Shell-state save is suppressed for this SampleHost instance.";
            return;
        }

        _shellStateDirty = true;
        _shellStateSaveGeneration = unchecked(_shellStateSaveGeneration + 1);
        if (_shellStateSaveLoopRunning)
        {
            _shellStateSaveRequested = true;
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
            _diagnostics.Increment("shell-state.save.reentry-requested");
#endif
            return;
        }

        if (urgency == ShellStateSaveUrgency.Immediate)
        {
            _shellStateAutosaveTimer.Stop();
            _ = RequestShellStateSaveAsync(forceSnapshot: false, reportBackgroundFailure: true);
            return;
        }

        if (!_shellStateAutosaveTimer.IsEnabled)
        {
            _shellStateAutosaveTimer.Start();
        }
    }

    private async Task<bool> FlushPendingShellStateSaveAsync(bool showModalOnFailure)
    {
        if (!this.Dispatcher.CheckAccess())
        {
            return await this.Dispatcher.InvokeAsync(async () => await FlushPendingShellStateSaveAsync(showModalOnFailure).ConfigureAwait(true));
        }

        _shellStateAutosaveTimer.Stop();
        if (await RequestShellStateSaveAsync(forceSnapshot: true, reportBackgroundFailure: !showModalOnFailure).ConfigureAwait(true))
        {
            return true;
        }

        var error = _lastShellStateSaveError;
        if (showModalOnFailure)
        {
            await ShowModalMessageAsync(new ZellijSampleModalMessage(
                "Zellij SampleHost shell state was not saved",
                $"Shell-state save failed. The previous shell state was preserved and the app was kept open. {error?.Message}")).ConfigureAwait(true);
        }
        else
        {
            _statusText = $"Background shell-state save failed; changes remain pending and will retry on the next save. {error?.Message}";
        }

        return false;
    }

    private Task<bool> RequestShellStateSaveAsync(bool forceSnapshot, bool reportBackgroundFailure)
    {
        if (!this.Dispatcher.CheckAccess())
        {
            return this.Dispatcher.InvokeAsync(async () => await RequestShellStateSaveAsync(forceSnapshot, reportBackgroundFailure).ConfigureAwait(true));
        }

        _shellStateAutosaveTimer.Stop();
        if (!TryEnsureShellStateSaveAllowed())
        {
            return Task.FromResult(true);
        }

        if (_shellStateSaveLoopRunning)
        {
            if (forceSnapshot)
            {
                _shellStateSaveForceSnapshot = true;
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
                _diagnostics.Increment("shell-state.save.force-snapshot-requested");
#endif
            }
            else
            {
                _shellStateSaveRequested = true;
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
                _diagnostics.Increment("shell-state.save.reentry-requested");
#endif
            }

            return _shellStateSaveDrainTask;
        }

        _shellStateSaveRequested = true;
        _shellStateSaveForceSnapshot |= forceSnapshot;
        _shellStateSaveDrainTask = RunShellStateSaveLoopAsync(reportBackgroundFailure);
        return _shellStateSaveDrainTask;
    }

    private bool TryEnsureShellStateSaveAllowed()
    {
        if (!_settings.ShellStateEnabled || string.IsNullOrWhiteSpace(_settings.ShellStatePath) || _suppressShellStateSave)
        {
            return false;
        }

        if (_shellStateLock is { Acquired: true } || _allowUnlockedSaveFailureForInvalidPath)
        {
            return true;
        }

        _suppressShellStateSave = true;
        _shellStateSaveSuppressedWarning = "Shell-state save suppressed because the state-path lock is not held by this SampleHost instance.";
        _statusText = _shellStateSaveSuppressedWarning;
        return false;
    }

    private async Task<bool> RunShellStateSaveLoopAsync(bool reportBackgroundFailure)
    {
        _shellStateSaveLoopRunning = true;
        try
        {
            while (true)
            {
                if (!TryEnsureShellStateSaveAllowed())
                {
                    return true;
                }

                var forceSnapshot = _shellStateSaveForceSnapshot;
                _shellStateSaveForceSnapshot = false;
                _shellStateSaveRequested = false;
                if (!_shellStateDirty && !forceSnapshot)
                {
                    return true;
                }

                var saveGeneration = _shellStateSaveGeneration;
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
                var exportStart = Stopwatch.GetTimestamp();
#endif
                var state = ExportShellState();
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
                _diagnostics.Increment("shell-state.save.loop-iteration");
                if (forceSnapshot)
                {
                    _diagnostics.Increment("shell-state.save.force-snapshot");
                }

                _diagnostics.RecordDuration("shell-state.export", forceSnapshot ? "force" : "dirty", Stopwatch.GetElapsedTime(exportStart), state.Tabs.Sum(static tab => tab.Panes.Count), slowThresholdMs: 50);
#endif
                var filePath = _settings.ShellStatePath!;
                var previousBytes = _lastSavedShellStateBytes;
                var result = await Task.Run(() => SaveShellStateSnapshot(filePath, state, previousBytes)).ConfigureAwait(true);
                if (result.AttemptedWrite)
                {
                    ShellStateSaveAttemptCountForTesting++;
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
                    _diagnostics.Increment("shell-state.save.attempted-write");
#endif
                }
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
                else
                {
                    _diagnostics.Increment("shell-state.save.unchanged-fingerprint");
                }
#endif

                if (!result.Success)
                {
                    _shellStateDirty = true;
                    _lastShellStateSaveError = result.Error;
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
                    _diagnostics.Increment("shell-state.save.failed");
                    _diagnostics.IncrementCategory("shell-state.save.failure-kind", ZellijSampleLiveDiagnosticsRecorder.ClassifyException(result.Error));
#endif
                    if (reportBackgroundFailure)
                    {
                        _statusText = $"Background shell-state save failed; changes remain pending and will retry on the next save. {result.Error?.Message}";
                    }

                    return false;
                }

                _lastShellStateSaveError = null;
#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS
                _diagnostics.Increment("shell-state.save.succeeded");
#endif
                _lastSavedShellStateBytes = result.SerializedState;
                _shellStateDirty = saveGeneration != _shellStateSaveGeneration || _shellStateSaveRequested;
                if (!_shellStateDirty && !_shellStateSaveForceSnapshot)
                {
                    return true;
                }
            }
        }
        finally
        {
            _shellStateSaveLoopRunning = false;
        }
    }

    private static ShellStateSaveResult SaveShellStateSnapshot(string filePath, ZellijSampleShellState state, byte[]? previousBytes)
    {
        var attemptedWrite = false;
        try
        {
            // Compare and write the same serialization, including rich draft/history bodies.
            var serializedState = ZellijSampleShellStateStore.Serialize(state);
            if (previousBytes is not null && serializedState.AsSpan().SequenceEqual(previousBytes))
            {
                return new ShellStateSaveResult(Success: true, SerializedState: previousBytes, AttemptedWrite: false, Error: null);
            }

            attemptedWrite = true;
            ZellijSampleShellStateStore.Save(filePath, serializedState);
            return new ShellStateSaveResult(Success: true, SerializedState: serializedState, AttemptedWrite: true, Error: null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return new ShellStateSaveResult(Success: false, SerializedState: null, attemptedWrite, ex);
        }
    }

    private static string CreateDefaultWorkspaceTitle(int ordinal)
    {
        return $"Workspace {ordinal}";
    }

    private bool HasWorkspaceRemovalPending()
    {
        return _workspacesPendingRemoval.Count > 0;
    }

    private string ResolvePrimaryWorkspaceId(string? persistedPrimaryWorkspaceId)
    {
        if (!string.IsNullOrWhiteSpace(persistedPrimaryWorkspaceId)
            && _tabs.Any(tab => string.Equals(tab.Id, persistedPrimaryWorkspaceId, StringComparison.Ordinal)))
        {
            return persistedPrimaryWorkspaceId;
        }

        return _tabs[0].Id;
    }

    private ZellijSampleTab? GetPrimaryWorkspace()
    {
        return _tabs.FirstOrDefault(tab => string.Equals(tab.Id, _primaryWorkspaceId, StringComparison.Ordinal))
            ?? _tabs.FirstOrDefault();
    }

    private bool IsPrimaryWorkspace(ZellijSampleTab tab)
    {
        return string.Equals(tab.Id, _primaryWorkspaceId, StringComparison.Ordinal);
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

    private bool TryBlockShutdownStarted(string action)
    {
        if (!_shutdownStarted)
        {
            return false;
        }

        _statusText = $"{action} blocked because sample host shutdown has started.";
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

    private static bool IsPaneBusyForConservativeClose(ZellijSamplePane pane)
    {
        var currentState = pane.Control.Session?.State ?? pane.LastKnownSessionState;
        return currentState is OpenCodeSessionState.Running
                or OpenCodeSessionState.WaitingForTool
                or OpenCodeSessionState.WaitingForApproval
                or OpenCodeSessionState.Cancelling;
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

    private bool TryFindPaneById(string paneId, out ZellijSamplePane pane)
    {
        pane = _tabs.SelectMany(tab => tab.Panes).FirstOrDefault(candidate => string.Equals(candidate.Id, paneId, StringComparison.Ordinal))!;
        return pane is not null;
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
        return GetEffectiveWorkspaceReference(tab, pane).DisplayPath;
    }

    private static ZellijSampleWorkspaceReference GetEffectiveWorkspaceReference(ZellijSampleTab tab, ZellijSamplePane pane)
    {
        return pane.WorkspaceOverrideReference
            ?? (string.IsNullOrWhiteSpace(pane.WorkspaceOverride) ? null : ZellijSampleWorkspaceReference.Local(pane.WorkspaceOverride))
            ?? tab.Workspace;
    }

    private static string GetPaneWorkspaceStatusText(ZellijSampleTab tab, ZellijSamplePane pane)
    {
        var desiredWorkspace = NormalizeWorkspaceReference(GetEffectiveWorkspaceReference(tab, pane));
        if (HasPendingWorkspaceChange(tab, pane))
        {
            var runningWorkspace = pane.AppliedWorkspace?.DisplayLabel ?? pane.AppliedWorkspacePath ?? string.Empty;
            return $"Running workspace: {runningWorkspace}; next empty workspace: {desiredWorkspace.DisplayLabel}";
        }

        return desiredWorkspace.DisplayLabel;
    }

    private static bool HasPendingWorkspaceChange(ZellijSampleTab tab, ZellijSamplePane pane)
    {
        return pane.IsStarted
            && !WorkspaceReferencesEqual(pane.AppliedWorkspace, NormalizeWorkspaceReference(GetEffectiveWorkspaceReference(tab, pane)));
    }

    private static ZellijSampleWorkspaceReference NormalizeWorkspaceReference(ZellijSampleWorkspaceReference workspace)
    {
        return TryNormalizeWorkspaceReference(workspace, out var normalized, out _)
            ? normalized
            : workspace;
    }

    private static bool TryNormalizeWorkspaceReference(
        ZellijSampleWorkspaceReference workspace,
        out ZellijSampleWorkspaceReference normalized,
        out string? errorMessage)
    {
        if (workspace.TargetKind == ZellijSampleWorkspaceTargetKind.LocalCurrentRid)
        {
            if (!TryNormalizeExistingWorkspacePath(workspace.DisplayPath, out var normalizedWorkspacePath, out errorMessage))
            {
                normalized = workspace;
                return false;
            }

            normalized = ZellijSampleWorkspaceReference.Local(normalizedWorkspacePath);
            return true;
        }

        var authority = workspace.Authority?.Trim() ?? string.Empty;
        if (authority.Length == 0)
        {
            normalized = workspace;
            errorMessage = "Managed Ubuntu WSL workspaces require an explicit Ubuntu WSL distro.";
            return false;
        }

        if (!TryNormalizeWslServerPath(workspace.ServerPath, out var serverPath))
        {
            normalized = workspace;
            errorMessage = "Managed Ubuntu WSL workspaces require an absolute Linux workspace path such as /home/user/repo.";
            return false;
        }

        if (workspace.AcquisitionKind != OpenCodeRuntimeAcquisitionKind.ManagedWsl)
        {
            normalized = workspace;
            errorMessage = "Manual WSL external server targets are no longer supported in this sample host.";
            return false;
        }

        normalized = workspace with
        {
            Authority = authority,
            DisplayPath = string.IsNullOrWhiteSpace(workspace.DisplayPath) ? serverPath : workspace.DisplayPath.Trim(),
            ServerPath = serverPath,
            ServerEndpoint = null,
            AcquisitionKind = OpenCodeRuntimeAcquisitionKind.ManagedWsl,
        };
        errorMessage = IsMountedWindowsPath(normalized.ServerPath)
            ? "Managed Ubuntu WSL workspace uses /mnt/<drive>; this is deliberate mounted-Windows-filesystem execution, not a Windows workspace conversion."
            : null;
        return true;
    }

    private static bool IsMountedWindowsPath(string serverPath)
    {
        return serverPath.StartsWith("/mnt/", StringComparison.Ordinal)
            && serverPath.Length > 6
            && char.IsLetter(serverPath[5])
            && serverPath[6] == '/';
    }

    private static ZellijSampleWorkspaceReference CreateWorkspaceReferenceFromState(string displayPath, ZellijSampleWorkspaceTargetState? state)
    {
        if (state?.Kind != ZellijSampleWorkspaceTargetKind.WslDistro)
        {
            return ZellijSampleWorkspaceReference.Local(displayPath);
        }

        if (state.AcquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl)
        {
            return TryCreateManagedWslWorkspaceReference(
                displayPath,
                state.Authority,
                state.ServerPath,
                out var managedReference,
                out _)
                ? managedReference
                : ZellijSampleWorkspaceReference.Local(displayPath);
        }

        return ZellijSampleWorkspaceReference.Local(displayPath);
    }

    private static bool TryCreateManagedWslWorkspaceReference(
        string? displayPath,
        string? authority,
        string? serverPath,
        out ZellijSampleWorkspaceReference reference,
        out string? errorMessage)
    {
        reference = ZellijSampleWorkspaceReference.Local(displayPath ?? string.Empty);
        var normalizedAuthority = authority?.Trim() ?? string.Empty;
        if (normalizedAuthority.Length == 0)
        {
            errorMessage = "Managed Ubuntu WSL workspaces require an explicit Ubuntu WSL distro.";
            return false;
        }

        reference = new ZellijSampleWorkspaceReference(
            ZellijSampleWorkspaceTargetKind.WslDistro,
            normalizedAuthority,
            string.IsNullOrWhiteSpace(displayPath) ? serverPath?.Trim() ?? string.Empty : displayPath.Trim(),
            serverPath?.Trim() ?? string.Empty,
            null,
            OpenCodeRuntimeAcquisitionKind.ManagedWsl);
        return TryNormalizeWorkspaceReference(reference, out reference, out errorMessage);
    }

    private static bool IsSessionBindingCompatible(ZellijSampleSessionBindingState? binding, ZellijSampleWorkspaceReference workspace, bool allowPathOnlySessionBinding)
    {
        if (binding is null)
        {
            return allowPathOnlySessionBinding
                && NormalizeWorkspaceReference(workspace).TargetKind == ZellijSampleWorkspaceTargetKind.LocalCurrentRid;
        }

        var normalizedWorkspace = NormalizeWorkspaceReference(workspace);
        if (binding.TargetKind != normalizedWorkspace.TargetKind
            || !string.Equals(binding.Authority?.Trim(), normalizedWorkspace.Authority?.Trim(), StringComparison.Ordinal))
        {
            return false;
        }

        if (normalizedWorkspace.TargetKind == ZellijSampleWorkspaceTargetKind.WslDistro)
        {
            if (binding.AcquisitionKind != normalizedWorkspace.AcquisitionKind)
            {
                return false;
            }

            return TryNormalizeWslServerPath(binding.ServerPath, out var bindingServerPath)
                && TryNormalizeWslServerPath(normalizedWorkspace.ServerPath, out var workspaceServerPath)
                && string.Equals(bindingServerPath, workspaceServerPath, StringComparison.Ordinal);
        }

        return string.Equals(
            binding.ServerPath.Trim().TrimEnd('/', '\\'),
            normalizedWorkspace.ServerPath.Trim().TrimEnd('/', '\\'),
            WorkspacePathStringComparison);
    }

    private static bool TryNormalizeWslServerPath(string? serverPath, out string normalized)
    {
        normalized = serverPath?.Trim() ?? string.Empty;
        if (normalized.Length == 0 || !normalized.StartsWith("/", StringComparison.Ordinal))
        {
            return false;
        }

        if (normalized == "/")
        {
            return true;
        }

        normalized = normalized.TrimEnd('/');
        return normalized.Length > 0;
    }

    private static bool WorkspaceReferencesEqual(ZellijSampleWorkspaceReference? left, ZellijSampleWorkspaceReference? right)
    {
        if (left is null || right is null)
        {
            return left is null && right is null;
        }

        var normalizedLeft = NormalizeWorkspaceReference(left);
        var normalizedRight = NormalizeWorkspaceReference(right);
        return normalizedLeft.TargetKind == normalizedRight.TargetKind
            && normalizedLeft.AcquisitionKind == normalizedRight.AcquisitionKind
            && string.Equals(normalizedLeft.Authority, normalizedRight.Authority, StringComparison.Ordinal)
            && string.Equals(normalizedLeft.ServerPath, normalizedRight.ServerPath, normalizedLeft.TargetKind == ZellijSampleWorkspaceTargetKind.LocalCurrentRid ? WorkspacePathStringComparison : StringComparison.Ordinal)
            && Uri.Equals(normalizedLeft.ServerEndpoint, normalizedRight.ServerEndpoint);
    }

    private static string NormalizeDisplayWorkspace(string workspacePath)
    {
        if (string.IsNullOrWhiteSpace(workspacePath))
        {
            try
            {
                workspacePath = ZellijSampleHostSettings.ResolveDefaultWorkspacePath(Directory.GetCurrentDirectory());
            }
            catch (InvalidOperationException)
            {
                return string.Empty;
            }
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

    private static string CreateStackSelectionFingerprint(ZellijSampleTab tab)
    {
        return string.Join("|", tab.SelectedStackedPaneIds
            .OrderBy(selection => selection.Key, StringComparer.Ordinal)
            .Select(selection => $"{selection.Key}={selection.Value}"));
    }

    private static bool WorkspacePathsEqual(string? left, string? right)
    {
        return string.Equals(left, right, WorkspacePathStringComparison);
    }

    private static StringComparison WorkspacePathStringComparison => OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
        ? StringComparison.OrdinalIgnoreCase
        : StringComparison.Ordinal;

    private sealed record WorkspaceDraft(string Title, ZellijSampleWorkspaceReference Workspace);
}

file static class ControlExtensions
{
    public static T Also<T>(this T value, Action<T> action)
    {
        action(value);
        return value;
    }
}
