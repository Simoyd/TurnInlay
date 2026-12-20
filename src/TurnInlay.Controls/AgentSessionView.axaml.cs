using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TurnInlay.Core;
using TurnInlay.Runtime;

namespace TurnInlay.Controls;

public partial class AgentSessionView : UserControl
{
    private const double TranscriptBottomTolerance = 8;
    private const int MaxControlSyncDiagnosticEvents = 300;
    private const int MaxControlPresentationDiagnosticEvents = 300;
    private const int MaxControlTranscriptScrollDiagnosticEvents = 300;

    private static readonly ITurnInlaySession EmptySessionInstance = new EmptySession();

    // These public Avalonia properties are host contract, lifecycle, content-slot, or state
    // inputs with field-backed side effects. Keep the property-system rationale in sync with
    // docs/reference/control-contract.md before changing any of them to StyledProperty.
    public static readonly DirectProperty<AgentSessionView, TurnInlayRuntimeConfiguration?> RuntimeConfigurationProperty =
        AvaloniaProperty.RegisterDirect<AgentSessionView, TurnInlayRuntimeConfiguration?>(
            nameof(RuntimeConfiguration),
            control => control.RuntimeConfiguration,
            (control, value) => control.RuntimeConfiguration = value);

    [EditorBrowsable(EditorBrowsableState.Advanced)]
    public static readonly DirectProperty<AgentSessionView, ITurnInlaySession?> SessionProperty =
        AvaloniaProperty.RegisterDirect<AgentSessionView, ITurnInlaySession?>(
            nameof(Session),
            control => control.Session,
            (control, value) => control.Session = value);

    public static readonly DirectProperty<AgentSessionView, ITurnInlayHostBridge?> HostBridgeProperty =
        AvaloniaProperty.RegisterDirect<AgentSessionView, ITurnInlayHostBridge?>(
            nameof(HostBridge),
            control => control.HostBridge,
            (control, value) => control.HostBridge = value);

    public static readonly DirectProperty<AgentSessionView, bool> RoutePendingRequestsToHostBridgeProperty =
        AvaloniaProperty.RegisterDirect<AgentSessionView, bool>(
            nameof(RoutePendingRequestsToHostBridge),
            control => control.RoutePendingRequestsToHostBridge,
            (control, value) => control.RoutePendingRequestsToHostBridge = value);

    public static readonly DirectProperty<AgentSessionView, string?> StorageRootProperty =
        AvaloniaProperty.RegisterDirect<AgentSessionView, string?>(
            nameof(StorageRoot),
            control => control.StorageRoot,
            (control, value) => control.StorageRoot = value);

    public static readonly DirectProperty<AgentSessionView, TurnInlayPersistenceOptions> PersistenceOptionsProperty =
        AvaloniaProperty.RegisterDirect<AgentSessionView, TurnInlayPersistenceOptions>(
            nameof(PersistenceOptions),
            control => control.PersistenceOptions,
            (control, value) => control.PersistenceOptions = value,
            TurnInlayPersistenceOptions.Disabled);

    public static readonly DirectProperty<AgentSessionView, bool> AllowUserInputProperty =
        AvaloniaProperty.RegisterDirect<AgentSessionView, bool>(
            nameof(AllowUserInput),
            control => control.AllowUserInput,
            (control, value) => control.AllowUserInput = value,
            true);

    public static readonly DirectProperty<AgentSessionView, AgentSessionViewInteractionMode> InteractionModeProperty =
        AvaloniaProperty.RegisterDirect<AgentSessionView, AgentSessionViewInteractionMode>(
            nameof(InteractionMode),
            control => control.InteractionMode,
            (control, value) => control.InteractionMode = value,
            AgentSessionViewInteractionMode.Interactive);

    public static readonly DirectProperty<AgentSessionView, bool> AllowMonitorChildSessionApprovalActionsProperty =
        AvaloniaProperty.RegisterDirect<AgentSessionView, bool>(
            nameof(AllowMonitorChildSessionApprovalActions),
            control => control.AllowMonitorChildSessionApprovalActions,
            (control, value) => control.AllowMonitorChildSessionApprovalActions = value);

    public static readonly DirectProperty<AgentSessionView, bool> HasRecordedUserMessageProperty =
        AvaloniaProperty.RegisterDirect<AgentSessionView, bool>(
            nameof(HasRecordedUserMessage),
            control => control.HasRecordedUserMessage);

    public static readonly DirectProperty<AgentSessionView, bool> HasUnreadOperatorInputProperty =
        AvaloniaProperty.RegisterDirect<AgentSessionView, bool>(
            nameof(HasUnreadOperatorInput),
            control => control.HasUnreadOperatorInput);

    public static readonly DirectProperty<AgentSessionView, string?> PlaceholderTextProperty =
        AvaloniaProperty.RegisterDirect<AgentSessionView, string?>(
            nameof(PlaceholderText),
            control => control.PlaceholderText,
            (control, value) => control.PlaceholderText = value);

    public static readonly DirectProperty<AgentSessionView, string?> HeaderTitleProperty =
        AvaloniaProperty.RegisterDirect<AgentSessionView, string?>(
            nameof(HeaderTitle),
            control => control.HeaderTitle,
            (control, value) => control.HeaderTitle = value);

    public static readonly DirectProperty<AgentSessionView, object?> HeaderContentProperty =
        AvaloniaProperty.RegisterDirect<AgentSessionView, object?>(
            nameof(HeaderContent),
            control => control.HeaderContent,
            (control, value) => control.HeaderContent = value);

    public static readonly DirectProperty<AgentSessionView, object?> ToolbarContentProperty =
        AvaloniaProperty.RegisterDirect<AgentSessionView, object?>(
            nameof(ToolbarContent),
            control => control.ToolbarContent,
            (control, value) => control.ToolbarContent = value);

    public static readonly DirectProperty<AgentSessionView, object?> ToolbarDetailContentProperty =
        AvaloniaProperty.RegisterDirect<AgentSessionView, object?>(
            nameof(ToolbarDetailContent),
            control => control.ToolbarDetailContent,
            (control, value) => control.ToolbarDetailContent = value);

    public static readonly DirectProperty<AgentSessionView, bool> DiagnosticsEnabledProperty =
        AvaloniaProperty.RegisterDirect<AgentSessionView, bool>(
            nameof(DiagnosticsEnabled),
            control => control.DiagnosticsEnabled,
            (control, value) => control.DiagnosticsEnabled = value,
            true);

    public static readonly DirectProperty<AgentSessionView, TurnInlayFeatureToggles> FeatureTogglesProperty =
        AvaloniaProperty.RegisterDirect<AgentSessionView, TurnInlayFeatureToggles>(
            nameof(FeatureToggles),
            control => control.FeatureToggles,
            (control, value) => control.FeatureToggles = value,
            TurnInlayFeatureToggles.Default);

    public static readonly DirectProperty<AgentSessionView, AgentSessionViewStartupMode> StartupModeProperty =
        AvaloniaProperty.RegisterDirect<AgentSessionView, AgentSessionViewStartupMode>(
            nameof(StartupMode),
            control => control.StartupMode,
            (control, value) => control.StartupMode = value,
            AgentSessionViewStartupMode.Automatic);

    public static readonly DirectProperty<AgentSessionView, string> WorkspacePathProperty =
        AvaloniaProperty.RegisterDirect<AgentSessionView, string>(
            nameof(WorkspacePath),
            control => control.WorkspacePath,
            (control, value) => control.WorkspacePath = value,
            ResolveDefaultWorkspacePath());

    private readonly AgentSessionViewViewModel _viewModel;
    private DispatcherTimer? _thinkingAnimationTimer;
    private readonly DispatcherTimer _startupOverlayHideTimer = new() { Interval = TimeSpan.FromMilliseconds(140) };
    private readonly DispatcherTimer _unreadOperatorInputClearTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly Grid _chromeRoot;
    private readonly Grid _startupOverlay;
    private readonly Button _startupOverlayButton;
    private readonly Image _startupBackdropSnapshot;
    private readonly Border _headerStatusDot;
    private readonly ItemsRepeater _transcriptItems;
    private readonly ScrollViewer _transcriptScrollViewer;
    private readonly TextBox _composerTextBox;
    private readonly ItemsControl _composerAttachmentItems;
    private readonly ContentPresenter _headerPresenter;
    private readonly ContentPresenter _toolbarPresenter;
    private readonly ContentPresenter _toolbarDetailPresenter;
    private readonly Grid _approvalsManagerOverlay;
    private readonly Border _approvalCard;
    private readonly Border _questionCard;
    private readonly Button _sessionMenuButton;
    private readonly Button _commandPaletteButton;
    private readonly StackPanel _toolbarDetailMenuSection;
    private readonly TurnInlayWorkspaceSelector _workspaceSelector;
    private readonly Button _attachButton;
    private readonly Button _runTargetButton;
    private readonly Button _cancelButton;
    private readonly Button _submitButton;
    private readonly ComboBox _agentPicker;
    private readonly ComboBox _providerPicker;
    private readonly ComboBox _modelPicker;
    private readonly ComboBox _variantPicker;
    private readonly ObservableCollection<ComposerAttachmentViewItem> _composerAttachments = new();
    private readonly ObservableCollection<ComposerSuggestionViewItem> _composerSuggestions = new();
    private readonly ObservableCollection<CommandPaletteItemViewItem> _commandPaletteItems = new();
    private TurnInlayEditablePrompt _editableDraft = TurnInlayEditablePrompt.Empty;
    private readonly HashSet<TurnInlayPendingInteractionIdentity> _observedPendingOperatorInputIdentities = new();
    private readonly HashSet<TurnInlayPendingInteractionIdentity> _unreadPendingOperatorInputIdentities = new();
    private readonly HashSet<TurnInlayPendingInteractionIdentity> _visibleUnreadPendingOperatorInputIdentities = new();
    private string? _lastObservedCompletedTurnOperatorInputKey;
    private string? _unreadCompletedTurnOperatorInputKey;
    private string? _visibleUnreadCompletedTurnOperatorInputKey;
    private UnreadOperatorInputIdentity? _unreadOperatorInputClearIdentity;
    private bool _hasObservedUnreadOperatorInputBaseline;
    private long _unreadOperatorInputGeneration;
    private long _unreadOperatorInputClearGeneration;
    private readonly Border _composerSuggestionCard;
    private readonly ItemsControl _composerSuggestionItems;
    private readonly Border _composerCommandHintCard;
    private readonly TextBlock _composerCommandHintShortcut;
    private readonly TextBlock _composerCommandHintTitle;
    private readonly TextBlock _composerCommandHintDescription;
    private readonly TextBlock _composerCommandHintKind;
    private readonly Border _commandPaletteCard;
    private readonly ItemsControl _commandPaletteItemsControl;
    private IReadOnlyList<TurnInlayEditablePrompt> _promptHistory = Array.Empty<TurnInlayEditablePrompt>();
    private TurnInlayRuntimeConfiguration? _runtimeConfiguration;
    private ITurnInlaySession? _session;
    private ITurnInlaySession? _activeSession;
    private ITurnInlayHostBridge? _hostBridge;
    private bool _routePendingRequestsToHostBridge;
    private string? _storageRoot;
    private TurnInlayPersistenceOptions _persistenceOptions = TurnInlayPersistenceOptions.Disabled;
    private bool _allowUserInput = true;
    private AgentSessionViewInteractionMode _interactionMode = AgentSessionViewInteractionMode.Interactive;
    private bool _allowMonitorChildSessionApprovalActions;
    private bool _hasRecordedUserMessage;
    private bool _hasUnreadOperatorInput;
    private string? _placeholderText = "Ask about your code, paste files/images, or attach context";
    private string? _headerTitle;
    private object? _headerContent;
    private object? _toolbarContent;
    private object? _toolbarDetailContent;
    private bool _diagnosticsEnabled = true;
    private TurnInlayFeatureToggles _featureToggles = TurnInlayFeatureToggles.Default;
    private AgentSessionViewStartupMode _startupMode = AgentSessionViewStartupMode.Automatic;
    private string _workspacePath = ResolveDefaultWorkspacePath();
    private readonly object _syncGate = new();
    private readonly object _syncDiagnosticGate = new();
    private readonly object _presentationDiagnosticGate = new();
    private readonly object _transcriptScrollDiagnosticGate = new();
    private readonly Queue<AgentSessionViewSyncDiagnosticEvent> _syncDiagnosticEvents = new();
    private readonly Queue<AgentSessionViewPresentationDiagnosticEvent> _presentationDiagnosticEvents = new();
    private readonly Queue<AgentSessionViewTranscriptScrollDiagnosticEvent> _transcriptScrollDiagnosticEvents = new();
    private readonly SemaphoreSlim _startGate = new(1, 1);
    private readonly CancellationTokenSource _shutdownCts = new();
    private CancellationTokenSource _hostBridgeCts = new();
    private long _lifecycleVersion;
    private long _hostBridgeVersion;
    private long _approvalHistoryLoadVersion;
    private bool _ownsSession;
    private Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions, CancellationToken, Task<ITurnInlaySession>> _startBuiltInSessionAsync = TurnInlayRuntime.StartSessionAsync;
    private Task? _automaticStartupTask;
    private CancellationTokenSource? _automaticStartupCts;
    private bool _workspaceEditorOpen;
    private bool _workspaceOperationInProgress;
    private string? _workspaceMenuStatusText;
    private bool _workspaceMenuStatusIsError;
    private bool _isAttachedToVisualTree;
    private AgentSessionViewPresentationLifetime? _transcriptPresentationLifetime;
    private AgentSessionViewSyncScope _transcriptPresentationPendingScope;
    private AgentSessionViewSyncScope _queuedSyncScope = AgentSessionViewSyncScope.None;
    private bool _backgroundSyncQueued;
    private bool _foregroundSyncQueued;
    private bool _syncFlushInProgress;
    private long _syncDiagnosticSequence;
    private long _presentationDiagnosticSequence;
    private long _transcriptScrollDiagnosticSequence;
    private DateTimeOffset _lastSessionChangedDiagnosticUtc = DateTimeOffset.MinValue;
    private DateTimeOffset _lastSyncQueuedDiagnosticUtc = DateTimeOffset.MinValue;
    private DateTimeOffset _lastSyncAppliedDiagnosticUtc = DateTimeOffset.MinValue;
    private DateTimeOffset _lastPresentationQueuedDiagnosticUtc = DateTimeOffset.MinValue;
    private PendingRequestIdentity? _handledApprovalRequestId;
    private PendingRequestIdentity? _handledQuestionRequestId;
    private PendingRequestIdentity? _lastPublishedApprovalRequestId;
    private PendingRequestIdentity? _lastPublishedQuestionRequestId;
    private bool _hasPublishedPassivePendingInteractionState;
    private bool _lastPublishedHasPendingApprovalRequest;
    private bool _lastPublishedHasPendingQuestionRequest;
    private IReadOnlyList<TurnInlaySessionReference> _lastPublishedChildSessions = Array.Empty<TurnInlaySessionReference>();
    private IReadOnlyList<TurnInlayChildTaskLifecycle> _lastPublishedChildTaskLifecycles = Array.AsReadOnly(Array.Empty<TurnInlayChildTaskLifecycle>());
    private IReadOnlyList<TurnInlaySessionBoundTask> _lastPublishedSessionBoundTasks = Array.AsReadOnly(Array.Empty<TurnInlaySessionBoundTask>());
    private string? _lastToolActivityPresentationFingerprint;
    private readonly HashSet<TurnInlaySessionBoundTaskKey> _startedSessionBoundTaskKeys = [];
    private readonly HashSet<TurnInlaySessionBoundTaskKey> _finishedSessionBoundTaskKeys = [];
    private TurnInlaySessionState _lastPublishedState;
    private string? _lastPublishedStatusText;
    private string? _lastRaisedErrorText;
    private bool _hasPublishedState;
    private bool _suppressSelectionEvents;
    private bool _transcriptBottomLocked = true;
    private bool _transcriptProgrammaticScroll;
    private bool _transcriptFollowQueued;
    private long _transcriptFollowGeneration;
    private bool _hasTranscriptScrollGeometry;
    private double _lastTranscriptExtentHeight;
    private double _lastTranscriptViewportHeight;
    private double _lastTranscriptBottomOffsetY;
    private bool _transcriptUserScrollActive;
    private bool _transcriptUserScrollPending;
    private long _transcriptUserScrollGeneration;
    private double _transcriptUserScrollStartOffsetY;
    private double _transcriptUserScrollStartBottomY;
    private TranscriptViewportAnchor? _transcriptViewportAnchor;
    private bool _transcriptAnchorRestoreQueued;
    private long _transcriptAnchorGeneration;
    private Control? _pendingTranscriptDetailInteraction;
    private Control? _pendingTranscriptDetailAnchor;
    private bool _hasPendingTranscriptDetailAnchorPoint;
    private double _pendingTranscriptDetailAnchorY;
    private double _pendingTranscriptDetailOffsetY;
    private long _transcriptDetailAnchorGeneration;
    private bool _transcriptSelectableTextFocusInputActive;
    private SelectableTextBlock? _pendingTranscriptSelectableTextFocusTarget;
    private Vector _pendingTranscriptSelectableTextFocusOffset;
    private long _transcriptSelectableTextFocusGeneration;
    private long _reasoningFocusRestoreGeneration;
    private long _toolFocusRestoreGeneration;
    private int _thinkingAnimationFrame;
    private Bitmap? _startupBackdropBitmap;
    private bool _startupBackdropRefreshQueued;
    private long _fileMentionSearchGeneration;
    private CancellationTokenSource? _fileMentionSearchCts;
    private int _selectedComposerSuggestionIndex = -1;
    private bool _shareConsentAccepted;
    private Func<string, CancellationToken, Task>? _clipboardTextSetterOverride;
    private Func<TurnInlayExternalOpenRequest, CancellationToken, Task> _defaultExternalOpenAsync = TurnInlayDefaultExternalOpenLauncher.OpenAsync;

    private void SetClipboardTextSetterForTesting(Func<string, CancellationToken, Task>? setter)
    {
        _clipboardTextSetterOverride = setter;
    }

    private void SetDefaultExternalOpenForTesting(Func<TurnInlayExternalOpenRequest, CancellationToken, Task>? opener)
    {
        _defaultExternalOpenAsync = opener ?? TurnInlayDefaultExternalOpenLauncher.OpenAsync;
    }
    private PromptHistorySlot _promptHistorySlot = PromptHistorySlot.Live;
    private int? _promptHistorySubmittedIndex;
    private TurnInlayEditablePrompt? _promptHistoryLiveDraft;
    private TurnInlayEditablePrompt? _promptHistoryEditedRecallDraft;
    private ComposerPromptHistoryKeyRequest? _pendingPromptHistoryKeyRequest;
    private bool _isApplyingPromptHistory;
    private long _composerDraftVersion;

    private enum PromptHistorySlot
    {
        Live,
        Submitted,
        EditedRecall,
    }

    private readonly record struct ComposerPromptHistoryKeyRequest(
        Key Key,
        string Text,
        int CaretIndex,
        int SelectionStart,
        int SelectionEnd)
    {
        public bool SelectionWasCollapsed => SelectionStart == SelectionEnd;
    }

    private static readonly RuntimeActionCommandDescriptor[] RuntimeActionCommandDescriptors =
    [
        new(TurnInlayRuntimeActionKind.Compact, "compact", "Compact session", "Summarize and compact the current session.", ["summarize"]),
        new(TurnInlayRuntimeActionKind.Undo, "undo", "Undo previous message", "Revert the previous user message when the runtime supports it."),
        new(TurnInlayRuntimeActionKind.Redo, "redo", "Redo", "Restore the next reverted message when the runtime supports it."),
        new(TurnInlayRuntimeActionKind.Fork, "fork", "Fork session", "Create a fork of the current session."),
        new(TurnInlayRuntimeActionKind.Share, "share", "Share session", "Create or copy a runtime-managed share link."),
        new(TurnInlayRuntimeActionKind.Unshare, "unshare", "Unshare session", "Remove the runtime-managed share link."),
    ];

    private static readonly ControlBuiltinCommandDescriptor[] ControlBuiltinCommandDescriptors =
    [
        new(ControlBuiltinCommandKind.NewConversation, "new", "New conversation", "Start a fresh control-owned conversation for the current workspace."),
    ];

    public AgentSessionView()
        : this(markdownRenderer: null)
    {
    }

    internal AgentSessionView(Func<string, TurnInlayMarkdownParseResult>? markdownRenderer)
    {
        _viewModel = new AgentSessionViewViewModel(markdownRenderer);
        _viewModel.TranscriptPreparationStateChanged = OnTranscriptPreparationStateChanged;
        _viewModel.CommitTranscriptPresentationAsync = CommitPreparedTranscriptPresentationAsync;
        _viewModel.TranscriptPreparationFailed = error => RaiseError(error);
        InitializeComponent();
        _chromeRoot = this.FindControl<Grid>("ChromeRoot") ?? throw new InvalidOperationException("ChromeRoot was not found.");
        _startupOverlay = this.FindControl<Grid>("StartupOverlay") ?? throw new InvalidOperationException("StartupOverlay was not found.");
        _startupOverlayButton = this.FindControl<Button>("StartupOverlayButton") ?? throw new InvalidOperationException("StartupOverlayButton was not found.");
        _startupBackdropSnapshot = this.FindControl<Image>("StartupBackdropSnapshot") ?? throw new InvalidOperationException("StartupBackdropSnapshot was not found.");
        _headerStatusDot = this.FindControl<Border>("HeaderStatusDot") ?? throw new InvalidOperationException("HeaderStatusDot was not found.");
        _transcriptScrollViewer = this.FindControl<ScrollViewer>("TranscriptScrollViewer") ?? throw new InvalidOperationException("TranscriptScrollViewer was not found.");
        _transcriptItems = this.FindControl<ItemsRepeater>("TranscriptItems") ?? throw new InvalidOperationException("TranscriptItems was not found.");
        _composerTextBox = this.FindControl<TextBox>("ComposerTextBox") ?? throw new InvalidOperationException("ComposerTextBox was not found.");
        _composerAttachmentItems = this.FindControl<ItemsControl>("ComposerAttachmentItems") ?? throw new InvalidOperationException("ComposerAttachmentItems was not found.");
        _headerPresenter = this.FindControl<ContentPresenter>("HeaderPresenter") ?? throw new InvalidOperationException("HeaderPresenter was not found.");
        _toolbarPresenter = this.FindControl<ContentPresenter>("ToolbarPresenter") ?? throw new InvalidOperationException("ToolbarPresenter was not found.");
        _toolbarDetailPresenter = this.FindControl<ContentPresenter>("ToolbarDetailPresenter") ?? throw new InvalidOperationException("ToolbarDetailPresenter was not found.");
        _approvalsManagerOverlay = this.FindControl<Grid>("ApprovalsManagerOverlay") ?? throw new InvalidOperationException("ApprovalsManagerOverlay was not found.");
        _approvalCard = this.FindControl<Border>("ApprovalCard") ?? throw new InvalidOperationException("ApprovalCard was not found.");
        _questionCard = this.FindControl<Border>("QuestionCard") ?? throw new InvalidOperationException("QuestionCard was not found.");
        _sessionMenuButton = this.FindControl<Button>("SessionMenuButton") ?? throw new InvalidOperationException("SessionMenuButton was not found.");
        _ = this.FindControl<Button>("TaskProgressPanel") ?? throw new InvalidOperationException("TaskProgressPanel was not found.");
        _commandPaletteButton = this.FindControl<Button>("CommandPaletteButton") ?? throw new InvalidOperationException("CommandPaletteButton was not found.");
        _toolbarDetailMenuSection = this.FindControl<StackPanel>("ToolbarDetailMenuSection") ?? throw new InvalidOperationException("ToolbarDetailMenuSection was not found.");
        _workspaceSelector = this.FindControl<TurnInlayWorkspaceSelector>("WorkspaceSelector") ?? throw new InvalidOperationException("WorkspaceSelector was not found.");
        _workspaceSelector.ChangeRequested += OnWorkspaceChangeClick;
        _workspaceSelector.HomeRequested += OnWorkspaceHomeClick;
        _workspaceSelector.BrowseRequested += OnWorkspaceBrowseClick;
        _workspaceSelector.ApplyRequested += OnWorkspaceApplyClick;
        _workspaceSelector.CancelRequested += OnWorkspaceCancelClick;
        _headerPresenter.IsVisible = false;
        _toolbarPresenter.IsVisible = false;
        _toolbarDetailPresenter.IsVisible = false;
        _toolbarDetailMenuSection.IsVisible = false;
        _attachButton = this.FindControl<Button>("AttachButton") ?? throw new InvalidOperationException("AttachButton was not found.");
        _runTargetButton = this.FindControl<Button>("RunTargetButton") ?? throw new InvalidOperationException("RunTargetButton was not found.");
        _cancelButton = this.FindControl<Button>("CancelButton") ?? throw new InvalidOperationException("CancelButton was not found.");
        _submitButton = this.FindControl<Button>("SubmitButton") ?? throw new InvalidOperationException("SubmitButton was not found.");
        _agentPicker = this.FindControl<ComboBox>("AgentPicker") ?? throw new InvalidOperationException("AgentPicker was not found.");
        _providerPicker = this.FindControl<ComboBox>("ProviderPicker") ?? throw new InvalidOperationException("ProviderPicker was not found.");
        _modelPicker = this.FindControl<ComboBox>("ModelPicker") ?? throw new InvalidOperationException("ModelPicker was not found.");
        _variantPicker = this.FindControl<ComboBox>("VariantPicker") ?? throw new InvalidOperationException("VariantPicker was not found.");
        _composerSuggestionCard = this.FindControl<Border>("ComposerSuggestionCard") ?? throw new InvalidOperationException("ComposerSuggestionCard was not found.");
        _composerSuggestionItems = this.FindControl<ItemsControl>("ComposerSuggestionItems") ?? throw new InvalidOperationException("ComposerSuggestionItems was not found.");
        _composerCommandHintCard = this.FindControl<Border>("ComposerCommandHintCard") ?? throw new InvalidOperationException("ComposerCommandHintCard was not found.");
        _composerCommandHintShortcut = this.FindControl<TextBlock>("ComposerCommandHintShortcut") ?? throw new InvalidOperationException("ComposerCommandHintShortcut was not found.");
        _composerCommandHintTitle = this.FindControl<TextBlock>("ComposerCommandHintTitle") ?? throw new InvalidOperationException("ComposerCommandHintTitle was not found.");
        _composerCommandHintDescription = this.FindControl<TextBlock>("ComposerCommandHintDescription") ?? throw new InvalidOperationException("ComposerCommandHintDescription was not found.");
        _composerCommandHintKind = this.FindControl<TextBlock>("ComposerCommandHintKind") ?? throw new InvalidOperationException("ComposerCommandHintKind was not found.");
        _commandPaletteCard = this.FindControl<Border>("CommandPaletteCard") ?? throw new InvalidOperationException("CommandPaletteCard was not found.");
        _commandPaletteItemsControl = this.FindControl<ItemsControl>("CommandPaletteItems") ?? throw new InvalidOperationException("CommandPaletteItems was not found.");
        DataContext = _viewModel;
        _composerAttachmentItems.ItemsSource = _composerAttachments;
        _composerSuggestionItems.ItemsSource = _composerSuggestions;
        _commandPaletteItemsControl.ItemsSource = _commandPaletteItems;
        AddHandler(KeyDownEvent, OnControlKeyDown, RoutingStrategies.Tunnel);
        _composerTextBox.PropertyChanged += OnComposerTextBoxPropertyChanged;
        _composerTextBox.GotFocus += OnComposerFocusChanged;
        _composerTextBox.LostFocus += OnComposerFocusChanged;
        _approvalCard.AddHandler(InputElement.GotFocusEvent, OnPendingOperatorInputSurfaceFocusChanged, RoutingStrategies.Bubble, handledEventsToo: true);
        _approvalCard.AddHandler(InputElement.LostFocusEvent, OnPendingOperatorInputSurfaceFocusChanged, RoutingStrategies.Bubble, handledEventsToo: true);
        _questionCard.AddHandler(InputElement.GotFocusEvent, OnPendingOperatorInputSurfaceFocusChanged, RoutingStrategies.Bubble, handledEventsToo: true);
        _questionCard.AddHandler(InputElement.LostFocusEvent, OnPendingOperatorInputSurfaceFocusChanged, RoutingStrategies.Bubble, handledEventsToo: true);
        _composerTextBox.AddHandler(KeyDownEvent, OnComposerKeyDown, RoutingStrategies.Tunnel);
        this.FindControl<TextBox>("ApprovalFeedbackEditor")!.AddHandler(KeyDownEvent, OnApprovalFeedbackKeyDown, RoutingStrategies.Tunnel);
        _composerTextBox.AddHandler(KeyDownEvent, OnComposerKeyDownAfterTextBox, RoutingStrategies.Bubble, handledEventsToo: true);
        _composerTextBox.AddHandler(TextBox.PastingFromClipboardEvent, OnComposerPastingFromClipboard, RoutingStrategies.Bubble);
        DragDrop.SetAllowDrop(_composerTextBox, true);
        _composerTextBox.AddHandler(DragDrop.DragOverEvent, OnComposerDragOver, RoutingStrategies.Bubble);
        _composerTextBox.AddHandler(DragDrop.DropEvent, OnComposerDrop, RoutingStrategies.Bubble);
        _viewModel.Messages.CollectionChanged += OnTranscriptMessagesChanged;
        _viewModel.StreamingMarkdownRenderAvailable += OnStreamingMarkdownRenderAvailable;
        _transcriptScrollViewer.ScrollChanged += OnTranscriptScrollChanged;
        _transcriptScrollViewer.LayoutUpdated += OnTranscriptLayoutUpdated;
        _transcriptScrollViewer.SizeChanged += OnTranscriptSizeChanged;
        _transcriptScrollViewer.AddHandler(PointerWheelChangedEvent, OnTranscriptPointerWheelChanged, RoutingStrategies.Tunnel);
        _transcriptScrollViewer.AddHandler(KeyDownEvent, OnTranscriptKeyDown, RoutingStrategies.Tunnel);
        _transcriptScrollViewer.AddHandler(PointerPressedEvent, OnTranscriptPointerPressed, RoutingStrategies.Tunnel);
        _transcriptScrollViewer.AddHandler(PointerReleasedEvent, OnTranscriptPointerReleased, RoutingStrategies.Tunnel);
        _transcriptScrollViewer.AddHandler(ContextRequestedEvent, OnTranscriptContextRequested, RoutingStrategies.Tunnel);
        _transcriptItems.AddHandler(Control.RequestBringIntoViewEvent, OnTranscriptRequestBringIntoView, RoutingStrategies.Bubble, handledEventsToo: true);
        _transcriptItems.LayoutUpdated += OnTranscriptLayoutUpdated;
        _transcriptItems.SizeChanged += OnTranscriptSizeChanged;
        _chromeRoot.SizeChanged += OnChromeRootSizeChanged;
        _startupOverlayHideTimer.Tick += OnStartupOverlayHideTimerTick;
        _unreadOperatorInputClearTimer.Tick += OnUnreadOperatorInputClearTimerTick;
        AttachedToVisualTree += OnAttachedToVisualTree;
        DetachedFromVisualTree += OnDetachedFromVisualTree;
        UpdateUnreadOperatorInputAccessibility(false);
        ApplyPropertyState();
    }

    private void OnStreamingMarkdownRenderAvailable(object? sender, TurnInlayStreamingMarkdownRenderAvailableEventArgs e)
    {
        // UI thread required: ownership is checked before render caches or bound message state can change.
        if (!IsCurrentTranscriptPresentationLifetime(e.Lifetime)
            || !_viewModel.ApplyStreamingMarkdownRenderAvailable(e))
        {
            e.Complete(continueRendering: false);
            return;
        }

        QueueTranscriptAutoFollow();
        this.Dispatcher.Post(
            () => e.Complete(IsCurrentTranscriptPresentationLifetime(e.Lifetime)),
            DispatcherPriority.Background);
    }

    public event EventHandler<string>? PromptSubmitted;

    public event EventHandler? StartupRequested;

    public event EventHandler? RecordedUserMessageStateChanged;

    public event EventHandler<TurnInlayUnreadOperatorInputStateChangedEventArgs>? UnreadOperatorInputStateChanged;

    public event EventHandler? CancelRequested;

    public event EventHandler<TurnInlaySessionStateChangedEventArgs>? SessionStateChanged;

    public event EventHandler<TurnInlayMessageInvokedEventArgs>? MessageInvoked;

    public event EventHandler<TurnInlayApprovalRequestedEventArgs>? ApprovalRequested;

    public event EventHandler<TurnInlayPendingInteractionStateChangedEventArgs>? PendingInteractionStateChanged;

    public event EventHandler<TurnInlayExternalOpenRequestedEventArgs>? ExternalOpenRequested;

    public event EventHandler<TurnInlaySessionNavigationRequestedEventArgs>? SessionNavigationRequested;

    public event EventHandler<TurnInlayPermissionDebugInfoRequestedEventArgs>? PermissionDebugInfoRequested;

    public event EventHandler<TurnInlayChildSessionsChangedEventArgs>? ChildSessionsChanged;

    public event EventHandler<TurnInlayChildTaskLifecyclesChangedEventArgs>? ChildTaskLifecyclesChanged;

    public event EventHandler<TurnInlayTaskStartedEventArgs>? TaskStarted;

    public event EventHandler<TurnInlayTaskFinishedEventArgs>? TaskFinished;

    public event EventHandler<TurnInlayErrorRaisedEventArgs>? ErrorRaised;

    public TurnInlayRuntimeConfiguration? RuntimeConfiguration
    {
        get => _runtimeConfiguration;
        set
        {
            SetAndRaise(RuntimeConfigurationProperty, ref _runtimeConfiguration, value);
            if (!string.IsNullOrWhiteSpace(value?.WorkspacePath))
            {
                SetAndRaise(WorkspacePathProperty, ref _workspacePath, value.WorkspacePath.Trim());
            }

            ApplyPropertyState();
        }
    }

    [EditorBrowsable(EditorBrowsableState.Advanced)]
    public ITurnInlaySession? Session
    {
        get => _session;
        set
        {
            if (ReferenceEquals(_session, value))
            {
                return;
            }

            EnsureCanAssignSession(value);
            SetAndRaise(SessionProperty, ref _session, value);
            CancelAutomaticStartup();
            BindSession(value, ownsSession: false);
        }
    }

    public ITurnInlayHostBridge? HostBridge
    {
        get => _hostBridge;
        set
        {
            SetAndRaise(HostBridgeProperty, ref _hostBridge, value);
            ResetHostBridgeAwaitState();
            ResetHandledPendingRequestState();
            QueueSyncFromSession(AgentSessionViewSyncScope.Approval | AgentSessionViewSyncScope.Question);
        }
    }

    public bool RoutePendingRequestsToHostBridge
    {
        get => _routePendingRequestsToHostBridge;
        set
        {
            SetAndRaise(RoutePendingRequestsToHostBridgeProperty, ref _routePendingRequestsToHostBridge, value);
            ResetHostBridgeAwaitState();
            ResetHandledPendingRequestState();
            QueueSyncFromSession(AgentSessionViewSyncScope.Approval | AgentSessionViewSyncScope.Question);
        }
    }

    public string? StorageRoot
    {
        get => _storageRoot;
        set => SetAndRaise(StorageRootProperty, ref _storageRoot, value);
    }

    public TurnInlayPersistenceOptions PersistenceOptions
    {
        get => _persistenceOptions;
        set => SetAndRaise(PersistenceOptionsProperty, ref _persistenceOptions, value ?? TurnInlayPersistenceOptions.Disabled);
    }

    public bool AllowUserInput
    {
        get => _allowUserInput;
        set
        {
            SetAndRaise(AllowUserInputProperty, ref _allowUserInput, value);
            QueueSyncFromSession(AgentSessionViewSyncScope.State | AgentSessionViewSyncScope.Approval | AgentSessionViewSyncScope.Question);
        }
    }

    public AgentSessionViewInteractionMode InteractionMode
    {
        get => _interactionMode;
        set
        {
            var changed = _interactionMode != value;
            SetAndRaise(InteractionModeProperty, ref _interactionMode, value);
            if (changed)
            {
                ResetHostBridgeAwaitState();
                ResetHandledPendingRequestState();
                ClearComposerSuggestions();
                CloseCommandPalette();
            }

            QueueSyncFromSession(AgentSessionViewSyncScope.State | AgentSessionViewSyncScope.Approval | AgentSessionViewSyncScope.Question | AgentSessionViewSyncScope.Capabilities);
        }
    }

    public bool AllowMonitorChildSessionApprovalActions
    {
        get => _allowMonitorChildSessionApprovalActions;
        set
        {
            SetAndRaise(AllowMonitorChildSessionApprovalActionsProperty, ref _allowMonitorChildSessionApprovalActions, value);
            QueueSyncFromSession(AgentSessionViewSyncScope.Approval | AgentSessionViewSyncScope.Question | AgentSessionViewSyncScope.State);
        }
    }

    public bool HasRecordedUserMessage => _hasRecordedUserMessage;

    public bool HasUnreadOperatorInput => _hasUnreadOperatorInput;

    public TurnInlayRunTarget? CurrentRunTarget => CreateCurrentRunTarget(_activeSession?.Capabilities);

    public string? PlaceholderText
    {
        get => _placeholderText;
        set
        {
            SetAndRaise(PlaceholderTextProperty, ref _placeholderText, value);
            ApplyPropertyState();
        }
    }

    public string? HeaderTitle
    {
        get => _headerTitle;
        set
        {
            SetAndRaise(HeaderTitleProperty, ref _headerTitle, value);
            QueueSyncFromSession(AgentSessionViewSyncScope.Title);
        }
    }

    public object? HeaderContent
    {
        get => _headerContent;
        set
        {
            SetAndRaise(HeaderContentProperty, ref _headerContent, value);
            _headerPresenter.Content = value;
            _headerPresenter.IsVisible = value is not null;
        }
    }

    public object? ToolbarContent
    {
        get => _toolbarContent;
        set
        {
            SetAndRaise(ToolbarContentProperty, ref _toolbarContent, value);
            _toolbarPresenter.Content = value;
            _toolbarPresenter.IsVisible = value is not null;
        }
    }

    public object? ToolbarDetailContent
    {
        get => _toolbarDetailContent;
        set
        {
            SetAndRaise(ToolbarDetailContentProperty, ref _toolbarDetailContent, value);
            ApplyToolbarDetailContent(value);
        }
    }

    public bool DiagnosticsEnabled
    {
        get => _diagnosticsEnabled;
        set
        {
            SetAndRaise(DiagnosticsEnabledProperty, ref _diagnosticsEnabled, value);
            QueueSyncFromSession(AgentSessionViewSyncScope.Transcript | AgentSessionViewSyncScope.Capabilities);
        }
    }

    private void ApplyToolbarDetailContent(object? value)
    {
        _toolbarDetailPresenter.Content = value;
        var hasDetail = value is not null;
        _toolbarDetailPresenter.IsVisible = hasDetail;
        _toolbarDetailMenuSection.IsVisible = hasDetail;
    }

    private void OnSessionMenuClick(object? sender, RoutedEventArgs e)
    {
        FlyoutBase.ShowAttachedFlyout(_sessionMenuButton);
    }

    private void CloseSessionMenu()
    {
        FlyoutBase.GetAttachedFlyout(_sessionMenuButton)?.Hide();
    }

    private void OnTaskProgressPanelClick(object? sender, RoutedEventArgs e)
    {
        _viewModel.ToggleTaskProgressPanel();
    }

    public TurnInlayFeatureToggles FeatureToggles
    {
        get => _featureToggles;
        set
        {
            SetAndRaise(FeatureTogglesProperty, ref _featureToggles, value ?? TurnInlayFeatureToggles.Default);
            QueueSyncFromSession(AgentSessionViewSyncScope.Transcript | AgentSessionViewSyncScope.Capabilities);
            RevalidateSelectedCompactionPresentation();
        }
    }

    public AgentSessionViewStartupMode StartupMode
    {
        get => _startupMode;
        set
        {
            SetAndRaise(StartupModeProperty, ref _startupMode, value);
            if (value == AgentSessionViewStartupMode.HostManaged)
            {
                CancelAutomaticStartup();
            }
            else
            {
                ScheduleAutomaticStartup();
            }

            ApplyPropertyState();
        }
    }

    public string WorkspacePath
    {
        get => _workspacePath;
        set
        {
            var normalized = string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
            SetAndRaise(WorkspacePathProperty, ref _workspacePath, normalized);
            ApplyPropertyState();
        }
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        using var startupCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _shutdownCts.Token);
        var startupToken = startupCts.Token;
        await _startGate.WaitAsync(startupToken).ConfigureAwait(false);
        ITurnInlaySession? session = null;
        try
        {
            TurnInlayRuntimeConfiguration? configuration = null;
            string? storageRoot = null;
            var persistenceOptions = TurnInlayPersistenceOptions.Disabled;
            var lifecycleVersion = 0L;

            await RunOnUiThreadAsync(() =>
            {
                if (_shutdownCts.IsCancellationRequested)
                {
                    throw new ObjectDisposedException(nameof(AgentSessionView), "The control has been shut down and cannot be started again.");
                }

                if (Session is not null)
                {
                    throw new InvalidOperationException("StartAsync is only valid in black-box mode.");
                }

                if (_activeSession is not null)
                {
                    throw new InvalidOperationException("ResetAsync() is required before starting a new built-in session.");
                }

                configuration = WithHeaderTitleOverride(ResolveEffectiveRuntimeConfiguration());
                ValidateRuntimeConfigurationForStart(configuration);
                storageRoot = StorageRoot;
                persistenceOptions = PersistenceOptions;
                lifecycleVersion = Interlocked.Read(ref _lifecycleVersion);
                _viewModel.SetStartupInProgress(true);
                ApplyPropertyState();
            }).ConfigureAwait(false);

            session = await _startBuiltInSessionAsync(configuration!, storageRoot, persistenceOptions, startupToken).ConfigureAwait(false);
            await RunOnUiThreadAsync(() =>
            {
                if (_shutdownCts.IsCancellationRequested
                    || lifecycleVersion != Interlocked.Read(ref _lifecycleVersion)
                    || Session is not null
                    || _activeSession is not null)
                {
                    throw new InvalidOperationException("The control lifecycle changed while the built-in session was starting. ResetAsync() is required before binding the started session.");
                }

                BindSession(session, ownsSession: true);
                _viewModel.SetStartupInProgress(false);
                ApplyPropertyState();
            }).ConfigureAwait(false);
            session = null;
        }
        catch
        {
            await RunOnUiThreadAsync(() =>
            {
                _viewModel.SetStartupInProgress(false);
                ApplyPropertyState();
            }).ConfigureAwait(false);

            if (session is not null)
            {
                await session.DisposeAsync().ConfigureAwait(false);
            }

            throw;
        }
        finally
        {
            _startGate.Release();
        }
    }

    public async Task ShutdownAsync(CancellationToken cancellationToken = default)
    {
#if DEBUG
        var timing = new ShutdownTimingLog();
#endif
        (ITurnInlaySession? Session, bool OwnsSession) previous;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            CancelAutomaticStartup();
            _shutdownCts.Cancel();
            Task renderDrain;
            if (this.Dispatcher.CheckAccess())
            {
                renderDrain = SuspendTranscriptPresentationForLifecycleReset();
            }
            else
            {
                Task? dispatchedRenderDrain = null;
                await this.Dispatcher.InvokeAsync(() => dispatchedRenderDrain = SuspendTranscriptPresentationForLifecycleReset());
                renderDrain = dispatchedRenderDrain!;
            }

            await Task.WhenAll(DrainPresentationAsync(), renderDrain).ConfigureAwait(false);
#if DEBUG
            timing.Mark("cancel-lifecycle");
#endif

            if (this.Dispatcher.CheckAccess())
            {
                previous = ResetBoundSession();
            }
            else
            {
                previous = await this.Dispatcher.InvokeAsync(ResetBoundSession);
            }
#if DEBUG
            timing.Mark("reset-control-state");
#endif

            await _startGate.WaitAsync().ConfigureAwait(false);
#if DEBUG
            timing.Mark("wait-startup-gate");
#endif
            _startGate.Release();
#if DEBUG
            timing.Mark("release-startup-gate");
#endif

            if (previous is { OwnsSession: true, Session: not null })
            {
                await previous.Session.DisposeAsync().ConfigureAwait(false);
#if DEBUG
                timing.Mark("dispose-owned-session");
#endif
            }
#if DEBUG
            else
            {
                timing.Mark("dispose-owned-session-skipped");
            }

            timing.Complete();
#endif
        }
#if DEBUG
        catch (Exception ex)
#else
        catch
#endif
        {
#if DEBUG
            timing.Fail(ex);
#endif
            throw;
        }
    }

    public async Task ResetAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        CancelAutomaticStartup();
        Task renderDrain;
        if (this.Dispatcher.CheckAccess())
        {
            renderDrain = SuspendTranscriptPresentationForLifecycleReset();
        }
        else
        {
            Task? dispatchedRenderDrain = null;
            await this.Dispatcher.InvokeAsync(() => dispatchedRenderDrain = SuspendTranscriptPresentationForLifecycleReset());
            renderDrain = dispatchedRenderDrain!;
        }

        await Task.WhenAll(DrainPresentationAsync(), renderDrain).ConfigureAwait(false);

        (ITurnInlaySession? Session, bool OwnsSession) previous;
        if (this.Dispatcher.CheckAccess())
        {
            previous = ResetBoundSession();
        }
        else
        {
            previous = await this.Dispatcher.InvokeAsync(ResetBoundSession);
        }

        await this.Dispatcher.InvokeAsync(UpdateTranscriptPresentationAvailability);

        if (previous is { OwnsSession: true, Session: not null })
        {
            await previous.Session.DisposeAsync().ConfigureAwait(false);
        }
    }

    private TurnInlayRuntimeConfiguration WithHeaderTitleOverride(TurnInlayRuntimeConfiguration configuration)
    {
        return string.IsNullOrWhiteSpace(HeaderTitle)
            ? configuration
            : configuration with { SessionTitle = HeaderTitle.Trim() };
    }

    public Task SubmitPromptAsync(string text, CancellationToken cancellationToken = default)
    {
        return SubmitPromptAsync(text, Array.Empty<TurnInlayPromptAttachment>(), cancellationToken);
    }

    public Task SubmitPromptAsync(
        string text,
        IReadOnlyList<TurnInlayPromptAttachment> attachments,
        CancellationToken cancellationToken = default)
    {
        var normalizedText = text ?? string.Empty;
        var normalizedAttachments = attachments ?? Array.Empty<TurnInlayPromptAttachment>();
        return SubmitPromptAsync(new TurnInlayPromptSubmission(normalizedText, normalizedAttachments), cancellationToken);
    }

    public async Task SubmitPromptAsync(TurnInlayPromptSubmission submission, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(submission);
        var normalizedSubmission = submission with
        {
            Text = submission.Text ?? string.Empty,
            Attachments = submission.Attachments ?? Array.Empty<TurnInlayPromptAttachment>(),
            Parts = submission.Parts ?? Array.Empty<TurnInlayPromptPart>(),
        };
        if (!normalizedSubmission.HasContent)
        {
            return;
        }

        await EnsureAutomaticStartupAsync(cancellationToken).ConfigureAwait(false);
        await EnsureAutomaticWorkspacePathValidForSubmitAsync(cancellationToken).ConfigureAwait(false);
        var activeSession = EnsureSession();
        EnsureInteractiveOperation("Prompt submission");
        if (!AllowUserInput)
        {
            throw new InvalidOperationException("Prompt submission is not allowed while user input is disabled.");
        }

        if (activeSession.PendingQuestion is not null)
        {
            throw new InvalidOperationException("Prompt submission is not allowed while a question is pending.");
        }

        if (!AgentSessionViewSubmissionRules.CanSubmitPrompt(activeSession.State))
        {
            throw new InvalidOperationException($"Prompt submission is not allowed while the session state is '{activeSession.State}'.");
        }

        if (activeSession is ITurnInlayPromptSubmissionSession promptSession)
        {
            await promptSession.SubmitAsync(normalizedSubmission, cancellationToken).ConfigureAwait(false);
        }
        else if (normalizedSubmission.Attachments.Count == 0 && normalizedSubmission.Parts.Count == 0
            && normalizedSubmission.Model is null && normalizedSubmission.Agent is null && normalizedSubmission.Variant is null
            && normalizedSubmission.Delivery == TurnInlayPromptDelivery.Steer)
        {
            await activeSession.SubmitAsync(normalizedSubmission.Text, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            throw new InvalidOperationException("Structured prompt submissions require an active session that supports structured prompt submissions.");
        }

        await RaiseOnUiThreadAsync(PromptSubmitted, normalizedSubmission.Text).ConfigureAwait(false);
    }

    public async Task SubmitActiveRunFollowUpAsync(TurnInlayPromptSubmission submission, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(submission);
        var normalizedSubmission = submission with
        {
            Text = submission.Text ?? string.Empty,
            Attachments = submission.Attachments ?? Array.Empty<TurnInlayPromptAttachment>(),
            Parts = submission.Parts ?? Array.Empty<TurnInlayPromptPart>(),
        };
        if (!normalizedSubmission.HasContent)
        {
            return;
        }

        var activeSession = EnsureSession();
        EnsureInteractiveOperation("Active-run follow-up");
        if (!AllowUserInput)
        {
            throw new InvalidOperationException("Active-run follow-up is not allowed while user input is disabled.");
        }

        if (AgentSessionViewSubmissionRules.ResolvePendingApproval(activeSession) is not null
            || AgentSessionViewSubmissionRules.ResolvePendingQuestion(activeSession) is not null)
        {
            throw new InvalidOperationException("Active-run follow-up is not allowed while an approval or question is pending.");
        }

        if (activeSession is not ITurnInlayActiveRunPromptSession activeRunPromptSession)
        {
            throw new NotSupportedException("The active session does not support active-run prompt follow-up submissions.");
        }

        if (!activeSession.Capabilities.SupportsActiveRunPromptFollowUp)
        {
            throw new NotSupportedException("The active session has not advertised support for active-run prompt follow-up submissions.");
        }

        if (!AgentSessionViewSubmissionRules.CanSubmitActiveRunPromptFollowUp(activeSession))
        {
            throw new InvalidOperationException($"Active-run follow-up is not allowed while the session state is '{activeSession.State}'.");
        }

        await activeRunPromptSession.SubmitActiveRunPromptAsync(normalizedSubmission, cancellationToken).ConfigureAwait(false);
        await RaiseOnUiThreadAsync(PromptSubmitted, normalizedSubmission.Text).ConfigureAwait(false);
    }

    [EditorBrowsable(EditorBrowsableState.Advanced)]
    public async Task StageContextAsync(TurnInlayStagedContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (string.IsNullOrWhiteSpace(context.Text))
        {
            throw new ArgumentException("Staged context text is required.", nameof(context));
        }

        var activeSession = EnsureSession();
        EnsureInteractiveOperation("Context staging");
        if (activeSession is not ITurnInlayStagedContextSession stagedContextSession)
        {
            throw new NotSupportedException("The active session does not support staged provider-only context.");
        }

        if (!AgentSessionViewSubmissionRules.CanSubmitPrompt(activeSession.State))
        {
            throw new InvalidOperationException($"Context staging is not allowed while the session state is '{activeSession.State}'.");
        }

        await stagedContextSession.StageContextAsync(context, cancellationToken).ConfigureAwait(false);
    }

    public async Task AppendVisibleContextAsync(TurnInlayVisibleContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (string.IsNullOrWhiteSpace(context.Text))
        {
            throw new ArgumentException("Visible context text is required.", nameof(context));
        }

        var activeSession = EnsureSession();
        EnsureInteractiveOperation("Visible context append");
        if (activeSession is not ITurnInlayVisibleContextSession visibleContextSession)
        {
            throw new NotSupportedException("The active session does not support visible context history append.");
        }

        if (!AgentSessionViewSubmissionRules.CanSubmitPrompt(activeSession.State))
        {
            throw new InvalidOperationException($"Visible context append is not allowed while the session state is '{activeSession.State}'.");
        }

        await visibleContextSession.AppendVisibleContextAsync(context, cancellationToken).ConfigureAwait(false);
    }

    public void SetDraftText(string text)
    {
        RunOnUiThread(() => _composerTextBox.Text = text);
    }

    public string GetDraftText()
    {
        return RunOnUiThread(() => _composerTextBox.Text ?? string.Empty);
    }

    public void AppendDraftText(string text)
    {
        RunOnUiThread(() => _composerTextBox.Text += text);
    }

    public TurnInlayEditablePrompt GetDraft() => RunOnUiThread(CaptureComposerDraft);
    public void SetDraft(TurnInlayEditablePrompt draft) => RunOnUiThread(() => ApplyEditableDraft(draft));
    public void AppendDraft(TurnInlayEditablePrompt draft) => RunOnUiThread(() => ApplyEditableDraft(TurnInlayEditablePrompts.Append(CaptureComposerDraft(), draft)));
    public event EventHandler? PromptHistoryChanged;
    public IReadOnlyList<TurnInlayEditablePrompt> GetPromptHistory() => RunOnUiThread(() => _promptHistory);
    public void SetPromptHistory(IReadOnlyList<TurnInlayEditablePrompt> history) => RunOnUiThread(() =>
    {
        _promptHistory = history.TakeLast(50).ToArray();
        ResetPromptHistoryNavigation();
    });

    private void ApplyEditableDraft(TurnInlayEditablePrompt draft)
    {
        _composerTextBox.Text = draft.Text;
        _editableDraft = draft;
        _composerAttachments.Clear();
        foreach (var part in draft.Parts.Where(part => part is not TurnInlayPromptTextPart && TurnInlayEditablePrompts.Mention(part) is null))
            _composerAttachments.Add(new ComposerAttachmentViewItem(part));
        _composerDraftVersion++;
        _composerTextBox.CaretIndex = draft.Text.Length;
        _composerTextBox.SelectionStart = draft.Text.Length;
        _composerTextBox.SelectionEnd = draft.Text.Length;
        SyncComposerAttachmentVisibility();
        ApplyPropertyState();
    }

    public async Task CancelCurrentRunAsync(CancellationToken cancellationToken = default)
    {
        EnsureInteractiveOperation("Cancellation");
        var activeSession = EnsureSession();
        await activeSession.CancelAsync(cancellationToken).ConfigureAwait(false);
        await RaiseOnUiThreadAsync(CancelRequested, EventArgs.Empty).ConfigureAwait(false);
    }

    public async Task RetryLastTurnAsync(CancellationToken cancellationToken = default)
    {
        EnsureInteractiveOperation("Retry");
        EnsureSession();
        await _activeSession!.RetryLastTurnAsync(cancellationToken).ConfigureAwait(false);
    }

    public void FocusComposer()
    {
        RunOnUiThread(() => _composerTextBox.Focus());
    }

    public async Task SetModelAsync(TurnInlayModelSelection selection, CancellationToken cancellationToken = default)
    {
        EnsureInteractiveOperation("Model selection");
        var session = EnsureSession();
        var revision = _viewModel.DraftTargetRevision;
        await session.SetModelAsync(selection, cancellationToken).ConfigureAwait(false);
        await this.Dispatcher.InvokeAsync(() =>
        {
            if (!ReferenceEquals(session, _activeSession) || revision != _viewModel.DraftTargetRevision) return;
            ChangeDraftTarget(() => _viewModel.SelectDraftModel(selection));
            _viewModel.AcceptDraftTarget(_viewModel.DraftTargetRevision);
        });
    }

    public async Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default)
    {
        EnsureInteractiveOperation("Variant selection");
        var session = EnsureSession();
        var revision = _viewModel.DraftTargetRevision;
        await session.SetVariantAsync(variant, cancellationToken).ConfigureAwait(false);
        await this.Dispatcher.InvokeAsync(() =>
        {
            if (!ReferenceEquals(session, _activeSession) || revision != _viewModel.DraftTargetRevision) return;
            if (session.Capabilities.CurrentModel is { } model) ChangeDraftTarget(() => _viewModel.SelectDraftModel(model with { Variant = variant }));
            _viewModel.AcceptDraftTarget(_viewModel.DraftTargetRevision);
        });
    }

    public async Task SetAgentAsync(string agentName, CancellationToken cancellationToken = default)
    {
        EnsureInteractiveOperation("Agent selection");
        var session = EnsureSession();
        var revision = _viewModel.DraftTargetRevision;
        if (_activeSession is not ITurnInlayAgentSession agentSession)
        {
            throw new NotSupportedException("The active session does not support agent selection.");
        }

        await agentSession.SetAgentAsync(agentName, cancellationToken).ConfigureAwait(false);
        await this.Dispatcher.InvokeAsync(() =>
        {
            if (!ReferenceEquals(session, _activeSession) || revision != _viewModel.DraftTargetRevision) return;
            var agent = session.Capabilities.AvailableAgents.FirstOrDefault(item => item.Name == agentName);
            if (agent is not null) ChangeDraftTarget(() => _viewModel.SelectDraftAgent(agent));
            _viewModel.AcceptDraftTarget(_viewModel.DraftTargetRevision);
        });
    }

    public async Task ExecuteCommandAsync(TurnInlayCommandInvocation invocation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        EnsureInteractiveOperation("Command execution");
        await EnsureAutomaticStartupAsync(cancellationToken).ConfigureAwait(false);
        await EnsureAutomaticWorkspacePathValidForSubmitAsync(cancellationToken).ConfigureAwait(false);
        EnsureSession();
        if (string.IsNullOrWhiteSpace(invocation.Name))
        {
            throw new ArgumentException("Command name is required.", nameof(invocation));
        }

        var commandName = invocation.Name.Trim();
        if (!_activeSession!.Capabilities.SupportsSlashCommands)
        {
            throw new NotSupportedException("The active session does not support slash commands.");
        }

        var command = _activeSession.Capabilities.AvailableCommands.FirstOrDefault(item => string.Equals(item.Name, commandName, StringComparison.OrdinalIgnoreCase));
        if (command is null)
        {
            throw new NotSupportedException($"The runtime slash command '/{commandName}' is not available.");
        }

        if (command.IsDisabled)
        {
            var reason = string.IsNullOrWhiteSpace(command.DisabledReason) ? "The command is disabled." : command.DisabledReason;
            throw new InvalidOperationException($"The runtime slash command '/{command.Name}' is disabled: {reason}");
        }

        if (_activeSession is not ITurnInlayCommandSession commandSession)
        {
            throw new NotSupportedException("The active session does not support slash commands.");
        }

        await commandSession.ExecuteCommandAsync(invocation, cancellationToken).ConfigureAwait(false);
    }

    public async Task ExecuteShellCommandAsync(TurnInlayShellCommandInvocation invocation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        EnsureInteractiveOperation("Shell command execution");
        await EnsureAutomaticStartupAsync(cancellationToken).ConfigureAwait(false);
        await EnsureAutomaticWorkspacePathValidForSubmitAsync(cancellationToken).ConfigureAwait(false);
        EnsureSession();
        if (_activeSession is not ITurnInlayShellCommandSession shellSession)
        {
            throw new NotSupportedException("The active session does not support shell commands.");
        }

        await shellSession.ExecuteShellCommandAsync(invocation, cancellationToken).ConfigureAwait(false);
    }

    public async Task ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind action, CancellationToken cancellationToken = default)
    {
        await ExecuteRuntimeActionAsync(new TurnInlayRuntimeActionInvocation(action), cancellationToken).ConfigureAwait(false);
    }

    public async Task ExecuteRuntimeActionAsync(TurnInlayRuntimeActionInvocation invocation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        EnsureInteractiveOperation("Runtime action execution");
        await EnsureAutomaticStartupAsync(cancellationToken).ConfigureAwait(false);
        await EnsureAutomaticWorkspacePathValidForSubmitAsync(cancellationToken).ConfigureAwait(false);
        EnsureSession();
        if (!_activeSession!.Capabilities.SupportsRuntimeActions)
        {
            throw new NotSupportedException("The active session does not support runtime-backed actions.");
        }

        var action = invocation.Kind;
        var actionOption = FindRuntimeActionOption(action);
        if (actionOption is null)
        {
            throw new NotSupportedException($"The runtime action '{action}' is not available.");
        }

        if (actionOption.IsDisabled)
        {
            var reason = string.IsNullOrWhiteSpace(actionOption.DisabledReason) ? "The action is disabled." : actionOption.DisabledReason;
            throw new InvalidOperationException($"The runtime action '{actionOption.DisplayName}' is disabled: {reason}");
        }

        if (_activeSession is not ITurnInlayRuntimeActionSession actionSession)
        {
            throw new NotSupportedException("The active session does not support runtime-backed actions.");
        }

        if (action == TurnInlayRuntimeActionKind.Share)
        {
            if (actionOption.ShareUri is not null)
            {
                await CopyShareUriAsync(actionOption.ShareUri, "Existing share URL copied to the clipboard.", cancellationToken).ConfigureAwait(false);
                return;
            }

            if (!_shareConsentAccepted)
            {
                await this.Dispatcher.InvokeAsync(_viewModel.ShowShareConfirmationPrompt);
                return;
            }
        }

        var originatingSession = _activeSession;
        var originatingId = originatingSession.SessionId;
        var lifecycle = Interlocked.Read(ref _lifecycleVersion);
        var result = await actionSession.ExecuteRuntimeActionAsync(invocation with { SourceSessionId = invocation.SourceSessionId ?? originatingId }, cancellationToken).ConfigureAwait(false);
        await this.Dispatcher.InvokeAsync(() =>
        {
            if (lifecycle != Interlocked.Read(ref _lifecycleVersion) || !ReferenceEquals(originatingSession, _activeSession) || _activeSession?.SessionId != originatingId) return;
            if (action == TurnInlayRuntimeActionKind.Undo && result.RestoredPrompt is { } restored) AppendDraft(restored);
            if (result.Warning is { } warning) RaiseError(new InvalidOperationException(warning));
        });
        if (lifecycle != Interlocked.Read(ref _lifecycleVersion) || !ReferenceEquals(originatingSession, _activeSession) || _activeSession?.SessionId != originatingId) return;
        if (action == TurnInlayRuntimeActionKind.Share && result.ShareUri is not null)
        {
            await CopyShareUriAsync(result.ShareUri, "Share URL copied to the clipboard.", cancellationToken).ConfigureAwait(false);
        }

        if (result.SessionReference is not null)
        {
            await RaiseOnUiThreadAsync(
                SessionNavigationRequested,
                new TurnInlaySessionNavigationRequestedEventArgs(new TurnInlaySessionNavigationRequest(result.SessionReference, TurnInlaySessionNavigationDirection.Specific, action.ToString()) { DraftSeed = result.RestoredPrompt })).ConfigureAwait(false);
        }
    }

    private Task ExecuteControlBuiltinCommandAsync(ControlBuiltinCommandKind kind, CancellationToken cancellationToken = default)
    {
        return kind switch
        {
            ControlBuiltinCommandKind.NewConversation => StartNewConversationAsync(cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };
    }

    private async Task StartNewConversationAsync(CancellationToken cancellationToken)
    {
        ITurnInlayConversationLifecycleSession lifecycleSession = null!;
        ITurnInlaySession session = null!;
        TranscriptPresentationHandoff? presentationHandoff = null;
        await this.Dispatcher.InvokeAsync(() =>
        {
            if (!CanExecuteNewConversationCommand())
            {
                throw new InvalidOperationException("/new is available only for a ready control-owned session that supports new conversations.");
            }

            lifecycleSession = (ITurnInlayConversationLifecycleSession)_activeSession!;
            session = _activeSession!;
            presentationHandoff = BeginTranscriptPresentationHandoff(session);
        });

        var runtimeMutationCompleted = false;
        try
        {
            await lifecycleSession.StartNewConversationAsync(cancellationToken).ConfigureAwait(false);
            runtimeMutationCompleted = true;
            if (presentationHandoff is { } drainingHandoff)
            {
                await DrainTranscriptPresentationHandoffAsync(drainingHandoff).ConfigureAwait(false);
            }
            await this.Dispatcher.InvokeAsync(() =>
            {
                if (presentationHandoff is { } handoff)
                {
                    if (!IsCurrentTranscriptPresentationHandoff(handoff))
                    {
                        throw new InvalidOperationException("The control lifecycle changed during the transcript presentation handoff.");
                    }
                    EndTranscriptPresentationHandoff(handoff, restoreAttachment: true);
                }
                ResetSelectedCompactionPresentation();
                _viewModel.ImportTranscriptPresentationState(null);
                InvalidateApprovalHistoryLoads();
                _viewModel.ClearApprovalHistoryRecords();
                _viewModel.CloseApprovalsManager();
                // /new retired the conversation, not just its visibility. Apply its empty
                // transcript now so hidden controls release old containers too.
                SyncFromSession(AgentSessionViewSyncScope.Transcript, true, _transcriptPresentationLifetime);
                QueueSyncFromSession(AgentSessionViewSyncScope.All);
            });
        }
        catch
        {
            if (presentationHandoff is { } handoff)
            {
                await RestoreTranscriptPresentationHandoffAfterFailureAsync(
                    handoff,
                    allowPrecommitRecovery: !runtimeMutationCompleted).ConfigureAwait(false);
            }
            throw;
        }
    }

    private async Task CopyShareUriAsync(Uri shareUri, string successMessage, CancellationToken cancellationToken)
    {
        try
        {
            await CopyTextToClipboardAsync(shareUri.ToString(), cancellationToken).ConfigureAwait(false);
            await this.Dispatcher.InvokeAsync(() => _viewModel.SetShareNotice(successMessage, shareUri));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await this.Dispatcher.InvokeAsync(() => _viewModel.SetShareNotice($"Share URL is ready, but clipboard copy failed. You can copy it manually. ({ex.Message})", shareUri));
        }
    }

    private async Task CopyTextToClipboardAsync(string text, CancellationToken cancellationToken)
    {
        if (_clipboardTextSetterOverride is not null)
        {
            await _clipboardTextSetterOverride(text, cancellationToken).ConfigureAwait(false);
            return;
        }

        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null)
        {
            throw new InvalidOperationException("Clipboard is not available.");
        }

        await clipboard.SetTextAsync(text).ConfigureAwait(false);
    }

    public string? ActiveSessionId => string.IsNullOrWhiteSpace(_activeSession?.SessionId) ? null : _activeSession.SessionId;

    public IReadOnlyList<TurnInlaySessionReference> ChildSessions => _viewModel.ChildSessions.ToArray();

    public IReadOnlyList<TurnInlayChildTaskLifecycle> ChildTaskLifecycles => _lastPublishedChildTaskLifecycles;

    public IReadOnlyList<TurnInlaySessionBoundTask> SessionBoundTasks => _lastPublishedSessionBoundTasks;

    private bool IsInteractive => InteractionMode == AgentSessionViewInteractionMode.Interactive;

    private bool AllowsOperatorInput => IsInteractive && AllowUserInput;

    private bool AllowsMonitorChildSessionApprovalActions => !IsInteractive && AllowMonitorChildSessionApprovalActions;

    private bool AllowsApprovalActionSurface => IsInteractive || AllowsMonitorChildSessionApprovalActions;

    private void EnsureInteractiveOperation(string operationName)
    {
        if (!IsInteractive)
        {
            throw new InvalidOperationException($"{operationName} is not allowed while the control is in monitor interaction mode.");
        }
    }

    private static TurnInlayRunTarget? CreateCurrentRunTarget(TurnInlaySessionCapabilities? capabilities)
    {
        if (capabilities?.CurrentModel is not { } model)
        {
            return null;
        }

        var agent = string.IsNullOrWhiteSpace(capabilities.CurrentAgent)
            ? null
            : capabilities.CurrentAgent;
        return new TurnInlayRunTarget(model, agent);
    }

    public async Task<TurnInlaySessionSnapshot> ExportSessionSnapshotAsync(CancellationToken cancellationToken = default)
    {
        EnsureSession();
        var session = _activeSession!;
        var lifecycleVersion = Interlocked.Read(ref _lifecycleVersion);
        if (session is not ITurnInlaySnapshotSession snapshotSession)
        {
            throw new NotSupportedException("The active session does not support snapshot export.");
        }

        var snapshot = await snapshotSession.ExportSnapshotAsync(cancellationToken).ConfigureAwait(false);
        EnsureSnapshotLifecycleCurrent(session, lifecycleVersion, "exporting");
        var retiredOwnerIds = (session as ITurnInlayTranscriptHistorySession)?.PhysicallyRetiredTranscriptOwnerIds;
        var presentationState = await this.Dispatcher.InvokeAsync(() =>
        {
            EnsureSnapshotLifecycleCurrent(session, lifecycleVersion, "exporting");
            _viewModel.PrunePhysicallyRetiredPresentationOwners(retiredOwnerIds);
            return _viewModel.ExportTranscriptPresentationState(
                retiredOwnerIds,
                GetCanonicalVisibleTranscriptOwnerIds(session));
        });
        EnsureSnapshotLifecycleCurrent(session, lifecycleVersion, "exporting");
        var decorated = snapshot with
        {
            TranscriptPresentationState = AgentSessionViewViewModel.PrepareTranscriptPresentationStateImport(presentationState),
        };
        TurnInlaySessionSnapshotEnvelope.EnsureWithinSizeLimit(decorated);
        EnsureSnapshotLifecycleCurrent(session, lifecycleVersion, "exporting");

        return decorated;
    }

    public async Task ImportSessionSnapshotAsync(TurnInlaySessionSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        EnsureSession();
        var session = _activeSession!;
        var lifecycleVersion = Interlocked.Read(ref _lifecycleVersion);
        if (session is not ITurnInlaySnapshotSession snapshotSession)
        {
            throw new NotSupportedException("The active session does not support snapshot import.");
        }

        var presentationState = AgentSessionViewViewModel.PrepareTranscriptPresentationStateImport(snapshot.TranscriptPresentationState);
        var preparedSnapshot = snapshot with { TranscriptPresentationState = presentationState };
        var presentationHandoff = await this.Dispatcher.InvokeAsync(() =>
        {
            EnsureSnapshotLifecycleCurrent(session, lifecycleVersion, "importing");
            return BeginTranscriptPresentationHandoff(session);
        });
        var runtimeMutationCompleted = false;
        try
        {
            await snapshotSession.ImportSnapshotAsync(preparedSnapshot, cancellationToken).ConfigureAwait(false);
            runtimeMutationCompleted = true;
            if (presentationHandoff is { } drainingHandoff)
            {
                await DrainTranscriptPresentationHandoffAsync(drainingHandoff).ConfigureAwait(false);
            }
            EnsureSnapshotLifecycleCurrent(session, lifecycleVersion, "importing");
            var retiredOwnerIds = (session as ITurnInlayTranscriptHistorySession)?.PhysicallyRetiredTranscriptOwnerIds;
            await this.Dispatcher.InvokeAsync(() =>
            {
                EnsureSnapshotLifecycleCurrent(session, lifecycleVersion, "importing");
                if (presentationHandoff is { } handoff)
                {
                    if (!IsCurrentTranscriptPresentationHandoff(handoff))
                    {
                        throw new InvalidOperationException("The control lifecycle changed during the transcript presentation handoff.");
                    }
                    EndTranscriptPresentationHandoff(handoff, restoreAttachment: true);
                }
                _viewModel.ImportTranscriptPresentationState(
                    presentationState,
                    retiredOwnerIds,
                    GetCanonicalVisibleTranscriptOwnerIds(session));
            });
            EnsureSnapshotLifecycleCurrent(session, lifecycleVersion, "importing");
        }
        catch
        {
            if (presentationHandoff is { } handoff)
            {
                await RestoreTranscriptPresentationHandoffAfterFailureAsync(
                    handoff,
                    allowPrecommitRecovery: !runtimeMutationCompleted).ConfigureAwait(false);
            }
            throw;
        }
    }

    private static IReadOnlySet<string> GetCanonicalVisibleTranscriptOwnerIds(ITurnInlaySession session)
        => TurnInlayTranscriptProjection.GetProjectionPresentationOwnerIds(session.CaptureTranscriptInput());

    private void EnsureSnapshotLifecycleCurrent(ITurnInlaySession session, long lifecycleVersion, string operation)
    {
        if (_shutdownCts.IsCancellationRequested
            || lifecycleVersion != Interlocked.Read(ref _lifecycleVersion)
            || !ReferenceEquals(_activeSession, session))
        {
            throw new InvalidOperationException(
                $"The control lifecycle changed while {operation} a session snapshot. Reset or rebind invalidated the operation.");
        }
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
