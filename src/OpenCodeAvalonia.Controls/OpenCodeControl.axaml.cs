using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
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
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl : UserControl
{
    private const double TranscriptBottomTolerance = 8;

    private static readonly IOpenCodeSession EmptySessionInstance = new EmptySession();

    public static readonly DirectProperty<OpenCodeControl, OpenCodeRuntimeConfiguration?> RuntimeConfigurationProperty =
        AvaloniaProperty.RegisterDirect<OpenCodeControl, OpenCodeRuntimeConfiguration?>(
            nameof(RuntimeConfiguration),
            control => control.RuntimeConfiguration,
            (control, value) => control.RuntimeConfiguration = value);

    public static readonly DirectProperty<OpenCodeControl, IOpenCodeSession?> SessionProperty =
        AvaloniaProperty.RegisterDirect<OpenCodeControl, IOpenCodeSession?>(
            nameof(Session),
            control => control.Session,
            (control, value) => control.Session = value);

    public static readonly DirectProperty<OpenCodeControl, IOpenCodeHostBridge?> HostBridgeProperty =
        AvaloniaProperty.RegisterDirect<OpenCodeControl, IOpenCodeHostBridge?>(
            nameof(HostBridge),
            control => control.HostBridge,
            (control, value) => control.HostBridge = value);

    public static readonly DirectProperty<OpenCodeControl, bool> RoutePendingRequestsToHostBridgeProperty =
        AvaloniaProperty.RegisterDirect<OpenCodeControl, bool>(
            nameof(RoutePendingRequestsToHostBridge),
            control => control.RoutePendingRequestsToHostBridge,
            (control, value) => control.RoutePendingRequestsToHostBridge = value);

    public static readonly DirectProperty<OpenCodeControl, string?> StorageRootProperty =
        AvaloniaProperty.RegisterDirect<OpenCodeControl, string?>(
            nameof(StorageRoot),
            control => control.StorageRoot,
            (control, value) => control.StorageRoot = value);

    public static readonly DirectProperty<OpenCodeControl, OpenCodePersistenceOptions> PersistenceOptionsProperty =
        AvaloniaProperty.RegisterDirect<OpenCodeControl, OpenCodePersistenceOptions>(
            nameof(PersistenceOptions),
            control => control.PersistenceOptions,
            (control, value) => control.PersistenceOptions = value,
            OpenCodePersistenceOptions.Disabled);

    public static readonly DirectProperty<OpenCodeControl, bool> AllowUserInputProperty =
        AvaloniaProperty.RegisterDirect<OpenCodeControl, bool>(
            nameof(AllowUserInput),
            control => control.AllowUserInput,
            (control, value) => control.AllowUserInput = value,
            true);

    public static readonly DirectProperty<OpenCodeControl, string?> PlaceholderTextProperty =
        AvaloniaProperty.RegisterDirect<OpenCodeControl, string?>(
            nameof(PlaceholderText),
            control => control.PlaceholderText,
            (control, value) => control.PlaceholderText = value);

    public static readonly DirectProperty<OpenCodeControl, string?> HeaderTitleProperty =
        AvaloniaProperty.RegisterDirect<OpenCodeControl, string?>(
            nameof(HeaderTitle),
            control => control.HeaderTitle,
            (control, value) => control.HeaderTitle = value);

    public static readonly DirectProperty<OpenCodeControl, object?> HeaderContentProperty =
        AvaloniaProperty.RegisterDirect<OpenCodeControl, object?>(
            nameof(HeaderContent),
            control => control.HeaderContent,
            (control, value) => control.HeaderContent = value);

    public static readonly DirectProperty<OpenCodeControl, object?> FooterContentProperty =
        AvaloniaProperty.RegisterDirect<OpenCodeControl, object?>(
            nameof(FooterContent),
            control => control.FooterContent,
            (control, value) => control.FooterContent = value);

    public static readonly DirectProperty<OpenCodeControl, bool> DiagnosticsEnabledProperty =
        AvaloniaProperty.RegisterDirect<OpenCodeControl, bool>(
            nameof(DiagnosticsEnabled),
            control => control.DiagnosticsEnabled,
            (control, value) => control.DiagnosticsEnabled = value,
            true);

    public static readonly DirectProperty<OpenCodeControl, OpenCodeFeatureToggles> FeatureTogglesProperty =
        AvaloniaProperty.RegisterDirect<OpenCodeControl, OpenCodeFeatureToggles>(
            nameof(FeatureToggles),
            control => control.FeatureToggles,
            (control, value) => control.FeatureToggles = value,
            OpenCodeFeatureToggles.Default);

    private readonly OpenCodeControlViewModel _viewModel = new();
    private readonly DispatcherTimer _thinkingAnimationTimer = new() { Interval = TimeSpan.FromMilliseconds(450) };
    private readonly DispatcherTimer _startupOverlayHideTimer = new() { Interval = TimeSpan.FromMilliseconds(140) };
    private readonly Grid _chromeRoot;
    private readonly Grid _startupOverlay;
    private readonly Image _startupBackdropSnapshot;
    private readonly ListBox _transcriptItems;
    private readonly TextBox _composerTextBox;
    private readonly ItemsControl _composerAttachmentItems;
    private readonly ContentPresenter _headerPresenter;
    private readonly ContentPresenter _footerPresenter;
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
    private readonly Dictionary<string, OpenCodeFileMentionOption> _selectedFileMentions = new(StringComparer.OrdinalIgnoreCase);
    private readonly Border _composerSuggestionCard;
    private readonly ItemsControl _composerSuggestionItems;
    private readonly Border _composerCommandHintCard;
    private readonly TextBlock _composerCommandHintShortcut;
    private readonly TextBlock _composerCommandHintTitle;
    private readonly TextBlock _composerCommandHintDescription;
    private readonly TextBlock _composerCommandHintKind;
    private readonly Border _commandPaletteCard;
    private readonly ItemsControl _commandPaletteItemsControl;
    private readonly List<PromptHistoryEntry> _promptHistory = new();
    private OpenCodeRuntimeConfiguration? _runtimeConfiguration;
    private IOpenCodeSession? _session;
    private IOpenCodeSession? _activeSession;
    private IOpenCodeHostBridge? _hostBridge;
    private bool _routePendingRequestsToHostBridge;
    private string? _storageRoot;
    private OpenCodePersistenceOptions _persistenceOptions = OpenCodePersistenceOptions.Disabled;
    private bool _allowUserInput = true;
    private string? _placeholderText = "Ask about your code, paste files/images, or attach context";
    private string? _headerTitle;
    private object? _headerContent;
    private object? _footerContent;
    private bool _diagnosticsEnabled = true;
    private OpenCodeFeatureToggles _featureToggles = OpenCodeFeatureToggles.Default;
    private readonly object _syncGate = new();
    private readonly SemaphoreSlim _startGate = new(1, 1);
    private readonly CancellationTokenSource _shutdownCts = new();
    private CancellationTokenSource _hostBridgeCts = new();
    private long _lifecycleVersion;
    private long _hostBridgeVersion;
    private bool _ownsSession;
    private Func<OpenCodeRuntimeConfiguration, string?, OpenCodePersistenceOptions, CancellationToken, Task<IOpenCodeSession>> _startBuiltInSessionAsync = OpenCodeRuntime.StartSessionAsync;
    private OpenCodeControlSyncScope _queuedSyncScope = OpenCodeControlSyncScope.None;
    private bool _syncQueued;
    private string? _handledApprovalRequestId;
    private string? _handledQuestionRequestId;
    private string? _lastPublishedApprovalRequestId;
    private string? _lastPublishedQuestionRequestId;
    private OpenCodeSessionState _lastPublishedState;
    private string? _lastPublishedStatusText;
    private string? _lastRaisedErrorText;
    private bool _hasPublishedState;
    private bool _suppressSelectionEvents;
    private ScrollViewer? _transcriptScrollViewer;
    private bool _transcriptBottomLocked = true;
    private bool _transcriptProgrammaticScroll;
    private bool _transcriptFollowQueued;
    private long _transcriptFollowGeneration;
    private bool _transcriptUserScrollActive;
    private bool _transcriptUserScrollPending;
    private long _transcriptUserScrollGeneration;
    private double _transcriptUserScrollStartOffsetY;
    private TranscriptViewportAnchor? _transcriptViewportAnchor;
    private bool _transcriptAnchorRestoreQueued;
    private long _transcriptAnchorGeneration;
    private Control? _pendingTranscriptDetailExpanderInteraction;
    private Control? _pendingTranscriptDetailAnchor;
    private bool _hasPendingTranscriptDetailAnchorPoint;
    private double _pendingTranscriptDetailAnchorY;
    private double _pendingTranscriptDetailOffsetY;
    private long _transcriptDetailAnchorGeneration;
    private int _thinkingAnimationFrame;
    private Bitmap? _startupBackdropBitmap;
    private bool _startupBackdropRefreshQueued;
    private long _fileMentionSearchGeneration;
    private CancellationTokenSource? _fileMentionSearchCts;
    private int _selectedComposerSuggestionIndex = -1;
    private bool _shareConsentAccepted;
    private Func<string, CancellationToken, Task>? _clipboardTextSetterOverride;

    private void SetClipboardTextSetterForTesting(Func<string, CancellationToken, Task>? setter)
    {
        _clipboardTextSetterOverride = setter;
    }
    private int? _promptHistoryIndex;
    private string? _promptHistoryDraft;
    private bool _isApplyingPromptHistory;

    private static readonly RuntimeActionCommandDescriptor[] RuntimeActionCommandDescriptors =
    [
        new(OpenCodeRuntimeActionKind.Compact, "compact", "Compact session", "Summarize and compact the current session.", ["summarize"]),
        new(OpenCodeRuntimeActionKind.Undo, "undo", "Undo previous message", "Revert the previous user message when the runtime supports it."),
        new(OpenCodeRuntimeActionKind.Redo, "redo", "Redo", "Restore the next reverted message when the runtime supports it."),
        new(OpenCodeRuntimeActionKind.Fork, "fork", "Fork session", "Create a fork of the current session."),
        new(OpenCodeRuntimeActionKind.Share, "share", "Share session", "Create or copy a runtime-managed share link."),
        new(OpenCodeRuntimeActionKind.Unshare, "unshare", "Unshare session", "Remove the runtime-managed share link."),
    ];

    private static readonly ControlBuiltinCommandDescriptor[] ControlBuiltinCommandDescriptors =
    [
        new(ControlBuiltinCommandKind.NewConversation, "new", "New conversation", "Start a fresh control-owned conversation for the current workspace."),
    ];

    public OpenCodeControl()
    {
        InitializeComponent();
        _chromeRoot = this.FindControl<Grid>("ChromeRoot") ?? throw new InvalidOperationException("ChromeRoot was not found.");
        _startupOverlay = this.FindControl<Grid>("StartupOverlay") ?? throw new InvalidOperationException("StartupOverlay was not found.");
        _startupBackdropSnapshot = this.FindControl<Image>("StartupBackdropSnapshot") ?? throw new InvalidOperationException("StartupBackdropSnapshot was not found.");
        _transcriptItems = this.FindControl<ListBox>("TranscriptItems") ?? throw new InvalidOperationException("TranscriptItems was not found.");
        _composerTextBox = this.FindControl<TextBox>("ComposerTextBox") ?? throw new InvalidOperationException("ComposerTextBox was not found.");
        _composerAttachmentItems = this.FindControl<ItemsControl>("ComposerAttachmentItems") ?? throw new InvalidOperationException("ComposerAttachmentItems was not found.");
        _headerPresenter = this.FindControl<ContentPresenter>("HeaderPresenter") ?? throw new InvalidOperationException("HeaderPresenter was not found.");
        _footerPresenter = this.FindControl<ContentPresenter>("FooterPresenter") ?? throw new InvalidOperationException("FooterPresenter was not found.");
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
        _composerTextBox.AddHandler(KeyDownEvent, OnComposerKeyDown, RoutingStrategies.Tunnel);
        _composerTextBox.AddHandler(TextBox.PastingFromClipboardEvent, OnComposerPastingFromClipboard, RoutingStrategies.Bubble);
        DragDrop.SetAllowDrop(_composerTextBox, true);
        _composerTextBox.AddHandler(DragDrop.DragOverEvent, OnComposerDragOver, RoutingStrategies.Bubble);
        _composerTextBox.AddHandler(DragDrop.DropEvent, OnComposerDrop, RoutingStrategies.Bubble);
        _viewModel.Messages.CollectionChanged += OnTranscriptMessagesChanged;
        _transcriptItems.LayoutUpdated += OnTranscriptLayoutUpdated;
        _transcriptItems.SizeChanged += OnTranscriptSizeChanged;
        _chromeRoot.SizeChanged += OnChromeRootSizeChanged;
        _transcriptItems.AddHandler(PointerWheelChangedEvent, OnTranscriptPointerWheelChanged, RoutingStrategies.Tunnel);
        _transcriptItems.AddHandler(KeyDownEvent, OnTranscriptKeyDown, RoutingStrategies.Tunnel);
        _transcriptItems.AddHandler(PointerPressedEvent, OnTranscriptPointerPressed, RoutingStrategies.Tunnel);
        _transcriptItems.AddHandler(PointerReleasedEvent, OnTranscriptPointerReleased, RoutingStrategies.Tunnel);
        _thinkingAnimationTimer.Tick += OnThinkingAnimationTick;
        _startupOverlayHideTimer.Tick += OnStartupOverlayHideTimerTick;
        AttachedToVisualTree += OnAttachedToVisualTree;
        DetachedFromVisualTree += OnDetachedFromVisualTree;
        ApplyPropertyState();
    }

    public event EventHandler<string>? PromptSubmitted;

    public event EventHandler? CancelRequested;

    public event EventHandler<OpenCodeSessionStateChangedEventArgs>? SessionStateChanged;

    public event EventHandler<OpenCodeMessageInvokedEventArgs>? MessageInvoked;

    public event EventHandler<OpenCodeApprovalRequestedEventArgs>? ApprovalRequested;

    public event EventHandler<OpenCodeExternalOpenRequestedEventArgs>? ExternalOpenRequested;

    public event EventHandler<OpenCodeSessionNavigationRequestedEventArgs>? SessionNavigationRequested;

    public event EventHandler<OpenCodeErrorRaisedEventArgs>? ErrorRaised;

    public OpenCodeRuntimeConfiguration? RuntimeConfiguration
    {
        get => _runtimeConfiguration;
        set => SetAndRaise(RuntimeConfigurationProperty, ref _runtimeConfiguration, value);
    }

    public IOpenCodeSession? Session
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
            BindSession(value, ownsSession: false);
        }
    }

    public IOpenCodeHostBridge? HostBridge
    {
        get => _hostBridge;
        set
        {
            SetAndRaise(HostBridgeProperty, ref _hostBridge, value);
            ResetHostBridgeAwaitState();
            ResetHandledPendingRequestState();
            QueueSyncFromSession(OpenCodeControlSyncScope.Approval | OpenCodeControlSyncScope.Question);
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
            QueueSyncFromSession(OpenCodeControlSyncScope.Approval | OpenCodeControlSyncScope.Question);
        }
    }

    public string? StorageRoot
    {
        get => _storageRoot;
        set => SetAndRaise(StorageRootProperty, ref _storageRoot, value);
    }

    public OpenCodePersistenceOptions PersistenceOptions
    {
        get => _persistenceOptions;
        set => SetAndRaise(PersistenceOptionsProperty, ref _persistenceOptions, value ?? OpenCodePersistenceOptions.Disabled);
    }

    public bool AllowUserInput
    {
        get => _allowUserInput;
        set
        {
            SetAndRaise(AllowUserInputProperty, ref _allowUserInput, value);
            QueueSyncFromSession(OpenCodeControlSyncScope.State);
        }
    }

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
            QueueSyncFromSession(OpenCodeControlSyncScope.Title);
        }
    }

    public object? HeaderContent
    {
        get => _headerContent;
        set
        {
            SetAndRaise(HeaderContentProperty, ref _headerContent, value);
            _headerPresenter.Content = value;
        }
    }

    public object? FooterContent
    {
        get => _footerContent;
        set
        {
            SetAndRaise(FooterContentProperty, ref _footerContent, value);
            _footerPresenter.Content = value;
        }
    }

    public bool DiagnosticsEnabled
    {
        get => _diagnosticsEnabled;
        set
        {
            SetAndRaise(DiagnosticsEnabledProperty, ref _diagnosticsEnabled, value);
            QueueSyncFromSession(OpenCodeControlSyncScope.Transcript | OpenCodeControlSyncScope.Capabilities);
        }
    }

    public OpenCodeFeatureToggles FeatureToggles
    {
        get => _featureToggles;
        set
        {
            SetAndRaise(FeatureTogglesProperty, ref _featureToggles, value ?? OpenCodeFeatureToggles.Default);
            QueueSyncFromSession(OpenCodeControlSyncScope.Transcript | OpenCodeControlSyncScope.Capabilities);
        }
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        using var startupCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _shutdownCts.Token);
        var startupToken = startupCts.Token;
        await _startGate.WaitAsync(startupToken).ConfigureAwait(false);
        IOpenCodeSession? session = null;
        try
        {
            OpenCodeRuntimeConfiguration? configuration = null;
            string? storageRoot = null;
            var persistenceOptions = OpenCodePersistenceOptions.Disabled;
            var lifecycleVersion = 0L;

            await RunOnUiThreadAsync(() =>
            {
                if (_shutdownCts.IsCancellationRequested)
                {
                    throw new ObjectDisposedException(nameof(OpenCodeControl), "The control has been shut down and cannot be started again.");
                }

                if (Session is not null)
                {
                    throw new InvalidOperationException("StartAsync is only valid in black-box mode.");
                }

                if (_activeSession is not null)
                {
                    throw new InvalidOperationException("ResetAsync() is required before starting a new built-in session.");
                }

                configuration = WithHeaderTitleOverride(RuntimeConfiguration ?? throw new InvalidOperationException("RuntimeConfiguration is required for the built-in startup path."));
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
        (IOpenCodeSession? Session, bool OwnsSession) previous;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            _shutdownCts.Cancel();
#if DEBUG
            timing.Mark("cancel-lifecycle");
#endif

            if (Dispatcher.UIThread.CheckAccess())
            {
                previous = ResetBoundSession();
            }
            else
            {
                previous = await Dispatcher.UIThread.InvokeAsync(ResetBoundSession);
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
        catch (Exception ex)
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

        (IOpenCodeSession? Session, bool OwnsSession) previous;
        if (Dispatcher.UIThread.CheckAccess())
        {
            previous = ResetBoundSession();
        }
        else
        {
            previous = await Dispatcher.UIThread.InvokeAsync(ResetBoundSession);
        }

        if (previous is { OwnsSession: true, Session: not null })
        {
            await previous.Session.DisposeAsync().ConfigureAwait(false);
        }
    }

    private OpenCodeRuntimeConfiguration WithHeaderTitleOverride(OpenCodeRuntimeConfiguration configuration)
    {
        return string.IsNullOrWhiteSpace(HeaderTitle)
            ? configuration
            : configuration with { SessionTitle = HeaderTitle.Trim() };
    }

    public Task SubmitPromptAsync(string text, CancellationToken cancellationToken = default)
    {
        return SubmitPromptAsync(text, Array.Empty<OpenCodePromptAttachment>(), cancellationToken);
    }

    public Task SubmitPromptAsync(
        string text,
        IReadOnlyList<OpenCodePromptAttachment> attachments,
        CancellationToken cancellationToken = default)
    {
        var normalizedText = text ?? string.Empty;
        var normalizedAttachments = attachments ?? Array.Empty<OpenCodePromptAttachment>();
        return SubmitPromptAsync(new OpenCodePromptSubmission(normalizedText, normalizedAttachments), cancellationToken);
    }

    public async Task SubmitPromptAsync(OpenCodePromptSubmission submission, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(submission);
        var normalizedSubmission = submission with
        {
            Text = submission.Text ?? string.Empty,
            Attachments = submission.Attachments ?? Array.Empty<OpenCodePromptAttachment>(),
            Parts = submission.Parts ?? Array.Empty<OpenCodePromptPart>(),
        };
        if (!normalizedSubmission.HasContent)
        {
            return;
        }

        var activeSession = EnsureSession();
        if (!AllowUserInput)
        {
            throw new InvalidOperationException("Prompt submission is not allowed while user input is disabled.");
        }

        if (activeSession.PendingQuestion is not null)
        {
            throw new InvalidOperationException("Prompt submission is not allowed while a question is pending.");
        }

        if (!OpenCodeControlSubmissionRules.CanSubmitPrompt(activeSession.State))
        {
            throw new InvalidOperationException($"Prompt submission is not allowed while the session state is '{activeSession.State}'.");
        }

        var hasStructuredContent = normalizedSubmission.Attachments.Count > 0 || normalizedSubmission.Parts.Count > 0;
        if (!hasStructuredContent)
        {
            await activeSession.SubmitAsync(normalizedSubmission.Text, cancellationToken).ConfigureAwait(false);
        }
        else if (activeSession is IOpenCodePromptSubmissionSession promptSession)
        {
            await promptSession.SubmitAsync(normalizedSubmission, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            throw new InvalidOperationException("Structured prompt submissions require an active session that supports structured prompt submissions.");
        }

        await RaiseOnUiThreadAsync(PromptSubmitted, normalizedSubmission.Text).ConfigureAwait(false);
    }

    public async Task StageContextAsync(OpenCodeStagedContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (string.IsNullOrWhiteSpace(context.Text))
        {
            throw new ArgumentException("Staged context text is required.", nameof(context));
        }

        var activeSession = EnsureSession();
        if (activeSession is not IOpenCodeStagedContextSession stagedContextSession)
        {
            throw new NotSupportedException("The active session does not support staged provider-only context.");
        }

        if (!OpenCodeControlSubmissionRules.CanSubmitPrompt(activeSession.State))
        {
            throw new InvalidOperationException($"Context staging is not allowed while the session state is '{activeSession.State}'.");
        }

        await stagedContextSession.StageContextAsync(context, cancellationToken).ConfigureAwait(false);
    }

    public async Task AppendVisibleContextAsync(OpenCodeVisibleContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (string.IsNullOrWhiteSpace(context.Text))
        {
            throw new ArgumentException("Visible context text is required.", nameof(context));
        }

        var activeSession = EnsureSession();
        if (activeSession is not IOpenCodeVisibleContextSession visibleContextSession)
        {
            throw new NotSupportedException("The active session does not support visible context history append.");
        }

        if (!OpenCodeControlSubmissionRules.CanSubmitPrompt(activeSession.State))
        {
            throw new InvalidOperationException($"Visible context append is not allowed while the session state is '{activeSession.State}'.");
        }

        await visibleContextSession.AppendVisibleContextAsync(context, cancellationToken).ConfigureAwait(false);
    }

    public void SetDraftText(string text)
    {
        RunOnUiThread(() => _composerTextBox.Text = text);
    }

    public void AppendDraftText(string text)
    {
        RunOnUiThread(() => _composerTextBox.Text += text);
    }

    public async Task CancelCurrentRunAsync(CancellationToken cancellationToken = default)
    {
        var activeSession = EnsureSession();
        await activeSession.CancelAsync(cancellationToken).ConfigureAwait(false);
        await RaiseOnUiThreadAsync(CancelRequested, EventArgs.Empty).ConfigureAwait(false);
    }

    public async Task RetryLastTurnAsync(CancellationToken cancellationToken = default)
    {
        EnsureSession();
        await _activeSession!.RetryLastTurnAsync(cancellationToken).ConfigureAwait(false);
    }

    public void FocusComposer()
    {
        RunOnUiThread(() => _composerTextBox.Focus());
    }

    public async Task SetModelAsync(OpenCodeModelSelection selection, CancellationToken cancellationToken = default)
    {
        EnsureSession();
        await _activeSession!.SetModelAsync(selection, cancellationToken).ConfigureAwait(false);
    }

    public async Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default)
    {
        EnsureSession();
        await _activeSession!.SetVariantAsync(variant, cancellationToken).ConfigureAwait(false);
    }

    public async Task SetAgentAsync(string agentName, CancellationToken cancellationToken = default)
    {
        EnsureSession();
        if (_activeSession is not IOpenCodeAgentSession agentSession)
        {
            throw new NotSupportedException("The active session does not support agent selection.");
        }

        await agentSession.SetAgentAsync(agentName, cancellationToken).ConfigureAwait(false);
    }

    public async Task ExecuteCommandAsync(OpenCodeCommandInvocation invocation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        EnsureSession();
        if (_activeSession is not IOpenCodeCommandSession commandSession)
        {
            throw new NotSupportedException("The active session does not support slash commands.");
        }

        await commandSession.ExecuteCommandAsync(invocation, cancellationToken).ConfigureAwait(false);
    }

    public async Task ExecuteShellCommandAsync(OpenCodeShellCommandInvocation invocation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        EnsureSession();
        if (_activeSession is not IOpenCodeShellCommandSession shellSession)
        {
            throw new NotSupportedException("The active session does not support shell commands.");
        }

        await shellSession.ExecuteShellCommandAsync(invocation, cancellationToken).ConfigureAwait(false);
    }

    public async Task ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind action, CancellationToken cancellationToken = default)
    {
        EnsureSession();
        if (_activeSession is not IOpenCodeRuntimeActionSession actionSession)
        {
            throw new NotSupportedException("The active session does not support runtime-backed actions.");
        }

        if (action == OpenCodeRuntimeActionKind.Share)
        {
            var shareOption = FindRuntimeActionOption(OpenCodeRuntimeActionKind.Share);
            if (shareOption?.ShareUri is not null)
            {
                await CopyShareUriAsync(shareOption.ShareUri, "Existing share URL copied to the clipboard.", cancellationToken).ConfigureAwait(false);
                return;
            }

            if (!_shareConsentAccepted)
            {
                await Dispatcher.UIThread.InvokeAsync(_viewModel.ShowShareConfirmationPrompt);
                return;
            }
        }

        var result = await actionSession.ExecuteRuntimeActionAsync(action, cancellationToken).ConfigureAwait(false);
        if (action == OpenCodeRuntimeActionKind.Share && result.ShareUri is not null)
        {
            await CopyShareUriAsync(result.ShareUri, "Share URL copied to the clipboard.", cancellationToken).ConfigureAwait(false);
        }

        if (result.SessionReference is not null)
        {
            await RaiseOnUiThreadAsync(
                SessionNavigationRequested,
                new OpenCodeSessionNavigationRequestedEventArgs(new OpenCodeSessionNavigationRequest(result.SessionReference, OpenCodeSessionNavigationDirection.Specific, action.ToString()))).ConfigureAwait(false);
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
        IOpenCodeConversationLifecycleSession lifecycleSession = null!;
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (!CanExecuteNewConversationCommand())
            {
                throw new InvalidOperationException("/new is available only for a ready control-owned session that supports new conversations.");
            }

            lifecycleSession = (IOpenCodeConversationLifecycleSession)_activeSession!;
        });

        await lifecycleSession.StartNewConversationAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task CopyShareUriAsync(Uri shareUri, string successMessage, CancellationToken cancellationToken)
    {
        try
        {
            await CopyTextToClipboardAsync(shareUri.ToString(), cancellationToken).ConfigureAwait(false);
            await Dispatcher.UIThread.InvokeAsync(() => _viewModel.SetShareNotice(successMessage, shareUri));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await Dispatcher.UIThread.InvokeAsync(() => _viewModel.SetShareNotice($"Share URL is ready, but clipboard copy failed. You can copy it manually. ({ex.Message})", shareUri));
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

    public async Task<OpenCodeCompactedTranscriptRange> RecallCompactedRangeAsync(OpenCodeCompactionRangeReference reference, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reference);
        EnsureSession();
        if (_activeSession is not IOpenCodeCompactionRecallSession recallSession)
        {
            throw new NotSupportedException("The active session does not support compaction recall.");
        }

        var range = await recallSession.RecallCompactedRangeAsync(reference, cancellationToken).ConfigureAwait(false);
        await Dispatcher.UIThread.InvokeAsync(() => _viewModel.AppendCompactedRange(range, FeatureToggles, DiagnosticsEnabled));
        return range;
    }

    public async Task<OpenCodeSessionSnapshot> ExportSessionSnapshotAsync(CancellationToken cancellationToken = default)
    {
        EnsureSession();
        if (_activeSession is not IOpenCodeSnapshotSession snapshotSession)
        {
            throw new NotSupportedException("The active session does not support snapshot export.");
        }

        var snapshot = await snapshotSession.ExportSnapshotAsync(cancellationToken).ConfigureAwait(false);
        var presentationState = await Dispatcher.UIThread.InvokeAsync(_viewModel.ExportTranscriptPresentationState);
        return snapshot with { TranscriptPresentationState = presentationState };
    }

    public async Task ImportSessionSnapshotAsync(OpenCodeSessionSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        EnsureSession();
        if (_activeSession is not IOpenCodeSnapshotSession snapshotSession)
        {
            throw new NotSupportedException("The active session does not support snapshot import.");
        }

        await Dispatcher.UIThread.InvokeAsync(() => _viewModel.ImportTranscriptPresentationState(snapshot.TranscriptPresentationState));
        await snapshotSession.ImportSnapshotAsync(snapshot, cancellationToken).ConfigureAwait(false);
    }

    private void EnsureCanAssignSession(IOpenCodeSession? session)
    {
        if (_activeSession is null || ReferenceEquals(_activeSession, session))
        {
            return;
        }

        throw new InvalidOperationException("ResetAsync() is required before replacing the active session.");
    }

    private void BindSession(IOpenCodeSession? session, bool ownsSession)
    {
        if (_activeSession is not null && !ReferenceEquals(_activeSession, session))
        {
            throw new InvalidOperationException("ResetAsync() is required before replacing the active session.");
        }

        if (ReferenceEquals(_activeSession, session) && _ownsSession == ownsSession)
        {
            QueueSyncFromSession(OpenCodeControlSyncScope.All);
            return;
        }

        if (_activeSession is not null)
        {
            _activeSession.Changed -= OnSessionChanged;
        }

        _activeSession = session;
        _ownsSession = ownsSession;
        ResetPublishedEventState();
        ResetHandledPendingRequestState();
        ClearQueuedSync();
        _shareConsentAccepted = false;

        if (session is not null)
        {
            session.Changed += OnSessionChanged;
        }

        QueueSyncFromSession(OpenCodeControlSyncScope.All);
    }

    private (IOpenCodeSession? Session, bool OwnsSession) ResetBoundSession()
    {
        Interlocked.Increment(ref _lifecycleVersion);
        ResetHostBridgeAwaitState();
        var previous = _activeSession;
        var previousOwnsSession = _ownsSession;

        if (previous is not null)
        {
            previous.Changed -= OnSessionChanged;
        }

        _activeSession = null;
        _ownsSession = false;
        ResetPublishedEventState();
        ResetHandledPendingRequestState();
        ClearQueuedSync();
        _shareConsentAccepted = false;

        if (_session is not null)
        {
            SetAndRaise(SessionProperty, ref _session, null);
        }
        else
        {
            _session = null;
        }

        _composerTextBox.Text = string.Empty;
        ClearComposerAttachments();
        ClearComposerSuggestions();
        CloseCommandPalette();
        ClearPromptHistory();
        _selectedFileMentions.Clear();
        _transcriptBottomLocked = true;
        _viewModel.ClearDecisionReviewRecords();
        _viewModel.ImportTranscriptPresentationState(null);
        _viewModel.SetStartupInProgress(false);
        _viewModel.SyncFromSession(EmptySessionInstance, OpenCodeControlSyncScope.All, FeatureToggles, DiagnosticsEnabled, AllowUserInput, HeaderTitle);
        ApplyPropertyState();

        return (previous, previousOwnsSession);
    }

    private void QueueSyncFromSession(OpenCodeControlSyncScope scope)
    {
        if (scope == OpenCodeControlSyncScope.None)
        {
            return;
        }

        var shouldQueue = false;
        lock (_syncGate)
        {
            _queuedSyncScope |= scope;
            if (!_syncQueued)
            {
                _syncQueued = true;
                shouldQueue = true;
            }
        }

        if (!shouldQueue)
        {
            return;
        }

        if (Dispatcher.UIThread.CheckAccess())
        {
            FlushQueuedSyncFromSession();
            return;
        }

        Dispatcher.UIThread.Post(FlushQueuedSyncFromSession);
    }

    private void OnSessionChanged(object? sender, OpenCodeSessionChangedEventArgs e)
    {
        QueueSyncFromSession(MapSyncScope(e.Kind));
    }

    private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        EnsureTranscriptScrollViewer();
        _transcriptFollowQueued = false;
        QueueTranscriptAutoFollow();
        Dispatcher.UIThread.Post(() => FollowTranscriptToBottomIfNeeded(), DispatcherPriority.Loaded);
        DispatcherTimer.RunOnce(() =>
        {
            if (_transcriptBottomLocked && !_transcriptUserScrollActive)
            {
                FollowTranscriptToBottomIfNeeded();
            }
        }, TimeSpan.FromMilliseconds(100), DispatcherPriority.Background);
        _ = QueueDelayedInitialTranscriptFollowAsync();
        UpdateThinkingAnimation();
        QueueStartupBackdropRefresh();
    }

    private async Task QueueDelayedInitialTranscriptFollowAsync()
    {
        await Task.Delay(75).ConfigureAwait(false);
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (_transcriptBottomLocked && !_transcriptUserScrollActive)
            {
                _transcriptFollowQueued = false;
                QueueTranscriptAutoFollow();
            }
        });
    }

    private void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _thinkingAnimationTimer.Stop();
        _startupOverlayHideTimer.Stop();
        ClearStartupBackdropSnapshot();
    }

    private void OnChromeRootSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        QueueStartupBackdropRefresh();
    }

    private void OnTranscriptMessagesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_transcriptBottomLocked)
        {
            QueueTranscriptAutoFollow();
            return;
        }

        QueueTranscriptAnchorRestore();
    }

    private void OnTranscriptLayoutUpdated(object? sender, EventArgs e)
    {
        EnsureTranscriptScrollViewer();
        if (_transcriptBottomLocked && !_transcriptUserScrollActive && !IsTranscriptPinnedToBottom())
        {
            ScrollTranscriptToBottom();
            QueueTranscriptAutoFollow();
        }
    }

    private void OnTranscriptSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (_transcriptBottomLocked)
        {
            QueueTranscriptAutoFollow();
            return;
        }

        QueueTranscriptAnchorRestore();
    }

    private void OnTranscriptPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (Math.Abs(e.Delta.Y) > 0.01)
        {
            BeginTranscriptUserScrollInput();
        }
    }

    private void OnTranscriptKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Up or Key.Down or Key.PageUp or Key.PageDown or Key.Home or Key.End or Key.Space)
        {
            BeginTranscriptUserScrollInput();
        }
    }

    private void OnTranscriptPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (IsTranscriptScrollbarInput(e.Source))
        {
            BeginTranscriptUserScrollInput();
        }
    }

    private void OnTranscriptPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_transcriptUserScrollActive)
        {
            EndTranscriptUserScrollInput();
        }
    }

    private void OnTranscriptDetailExpanderPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Expander expander)
        {
            BeginTranscriptDetailExpanderInteraction(expander);
        }
    }

    private void OnTranscriptDetailExpanderKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is Expander expander && e.Key is Key.Enter or Key.Space)
        {
            BeginTranscriptDetailExpanderInteraction(expander);
        }
    }

    private void OnToolDetailTogglePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Control control)
        {
            BeginTranscriptDetailInteraction(control);
        }
    }

    private void OnToolDetailToggleKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is Control control && e.Key is Key.Enter or Key.Space)
        {
            BeginTranscriptDetailInteraction(control);
        }
    }

    private void OnTranscriptDetailTogglePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Control control)
        {
            BeginTranscriptDetailInteraction(control);
        }
    }

    private void OnTranscriptDetailToggleKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is Control control && e.Key is Key.Enter or Key.Space)
        {
            BeginTranscriptDetailInteraction(control);
        }
    }

    private void OnTranscriptDetailToggleClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { CommandParameter: IOpenCodeExpandableTranscriptDetail detail } button)
        {
            return;
        }

        Control control = button;
        var isOperatorInteraction = ReferenceEquals(_pendingTranscriptDetailExpanderInteraction, control);
        if (!isOperatorInteraction)
        {
            BeginTranscriptDetailInteraction(control);
        }

        _viewModel.SetTranscriptDetailExpansion(detail, !detail.IsExpanded);
        QueueTranscriptDetailAnchorRestore(control, _transcriptDetailAnchorGeneration, 0);
        _pendingTranscriptDetailExpanderInteraction = null;
    }

    private void OnToolDetailToggleClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { CommandParameter: OpenCodeToolDetailViewItem detail } button)
        {
            return;
        }

        Control control = button;
        var isOperatorInteraction = ReferenceEquals(_pendingTranscriptDetailExpanderInteraction, control);
        if (!isOperatorInteraction)
        {
            BeginTranscriptDetailInteraction(control);
        }

        _viewModel.SetToolDetailExpansion(detail, !detail.IsExpanded);
        QueueTranscriptDetailAnchorRestore(control, _transcriptDetailAnchorGeneration, 0);
        _pendingTranscriptDetailExpanderInteraction = null;
    }

    private void OnDiagnosticsDisclosureOpenRequested(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: OpenCodeMessageViewItem message })
        {
            message.SetDiagnosticsDisclosureOpen(true);
        }
    }

    private void OnDiagnosticsDisclosureCloseRequested(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: OpenCodeMessageViewItem message })
        {
            message.SetDiagnosticsDisclosureOpen(false);
        }
    }

    private void OnTranscriptDetailExpanderExpansionChanged(object? sender, RoutedEventArgs e)
    {
        if (sender is not Expander expander)
        {
            return;
        }

        var isOperatorInteraction = ReferenceEquals(_pendingTranscriptDetailExpanderInteraction, expander);
        var toolDetail = expander.DataContext switch
        {
            OpenCodeToolDetailViewItem detail => detail,
            OpenCodeTranscriptBlockViewItem { Tool: { } detail } => detail,
            _ => null,
        };
        if (isOperatorInteraction && toolDetail is not null)
        {
            _viewModel.SetToolDetailExpansion(toolDetail, expander.IsExpanded);
        }

        if (isOperatorInteraction)
        {
            QueueTranscriptDetailAnchorRestore(expander, _transcriptDetailAnchorGeneration, 0);
            _pendingTranscriptDetailExpanderInteraction = null;
        }
    }

    private void OnTranscriptScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (sender is not ScrollViewer scrollViewer)
        {
            return;
        }

        if (_transcriptProgrammaticScroll)
        {
            if (_transcriptBottomLocked && !_transcriptUserScrollActive && !IsTranscriptAtBottom(scrollViewer))
            {
                QueueTranscriptAutoFollow();
            }

            return;
        }

        if ((_transcriptUserScrollActive || _transcriptUserScrollPending) && ApplyTranscriptUserScrollInput(scrollViewer))
        {
            return;
        }

        if (_pendingTranscriptDetailAnchor is { } anchor)
        {
            RestoreTranscriptDetailAnchor(anchor);
            return;
        }

        if (_transcriptBottomLocked && !_transcriptUserScrollActive && !IsTranscriptAtBottom(scrollViewer))
        {
            QueueTranscriptAutoFollow();
            return;
        }

    }

    private void FlushQueuedSyncFromSession()
    {
        while (true)
        {
            OpenCodeControlSyncScope scope;
            lock (_syncGate)
            {
                scope = _queuedSyncScope;
                _queuedSyncScope = OpenCodeControlSyncScope.None;
                if (scope == OpenCodeControlSyncScope.None)
                {
                    _syncQueued = false;
                    return;
                }
            }

            SyncFromSession(scope);
        }
    }

    private void SyncFromSession(OpenCodeControlSyncScope scope)
    {
        var activeSession = _activeSession;
        if (activeSession is null)
        {
            _viewModel.SyncFromSession(EmptySessionInstance, scope, FeatureToggles, DiagnosticsEnabled, AllowUserInput, HeaderTitle);
            ApplyPropertyState();
            return;
        }

        _viewModel.SyncFromSession(activeSession, scope, FeatureToggles, DiagnosticsEnabled, AllowUserInput, HeaderTitle);
        ApplyPropertyState();

        if (scope.HasFlag(OpenCodeControlSyncScope.Transcript))
        {
            QueueTranscriptAutoFollow();
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.State)
            && (!_hasPublishedState
                || _lastPublishedState != activeSession.State
                || !string.Equals(_lastPublishedStatusText, activeSession.StatusText, StringComparison.Ordinal)))
        {
            _hasPublishedState = true;
            _lastPublishedState = activeSession.State;
            _lastPublishedStatusText = activeSession.StatusText;
            RaiseOnUiThread(SessionStateChanged, new OpenCodeSessionStateChangedEventArgs(activeSession.State, activeSession.StatusText));
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.Error))
        {
            if (string.IsNullOrWhiteSpace(activeSession.LastError))
            {
                _lastRaisedErrorText = null;
            }
            else if (!string.Equals(_lastRaisedErrorText, activeSession.LastError, StringComparison.Ordinal))
            {
                _lastRaisedErrorText = activeSession.LastError;
                RaiseOnUiThread(ErrorRaised, new OpenCodeErrorRaisedEventArgs(activeSession.LastError));
            }
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.Approval))
        {
            var approval = activeSession.PendingApproval;
            var approvalRequestId = approval?.RequestId;
            if (!string.Equals(_lastPublishedApprovalRequestId, approvalRequestId, StringComparison.Ordinal))
            {
                _lastPublishedApprovalRequestId = approvalRequestId;
                if (approval is not null)
                {
                    RaiseOnUiThread(ApprovalRequested, new OpenCodeApprovalRequestedEventArgs(approval, null, ShouldRoutePendingRequestsToHostBridge));
                }
            }

            if (approval is null)
            {
                _handledApprovalRequestId = null;
            }
            else if (ShouldRoutePendingRequestsToHostBridge && !string.Equals(_handledApprovalRequestId, approval.RequestId, StringComparison.Ordinal))
            {
                _handledApprovalRequestId = approval.RequestId;
                _ = HandleApprovalThroughHostBridgeAsync(activeSession, approval);
            }
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.Question))
        {
            var question = activeSession.PendingQuestion;
            var questionRequestId = question?.RequestId;
            if (!string.Equals(_lastPublishedQuestionRequestId, questionRequestId, StringComparison.Ordinal))
            {
                _lastPublishedQuestionRequestId = questionRequestId;
                if (question is not null)
                {
                    RaiseOnUiThread(ApprovalRequested, new OpenCodeApprovalRequestedEventArgs(null, question, ShouldRoutePendingRequestsToHostBridge));
                }
            }

            if (question is null)
            {
                _handledQuestionRequestId = null;
            }
            else if (ShouldRoutePendingRequestsToHostBridge && !string.Equals(_handledQuestionRequestId, question.RequestId, StringComparison.Ordinal))
            {
                _handledQuestionRequestId = question.RequestId;
                _ = HandleQuestionThroughHostBridgeAsync(activeSession, question);
            }
        }
    }

    private bool ShouldRoutePendingRequestsToHostBridge => RoutePendingRequestsToHostBridge && HostBridge is not null;

    private static OpenCodeControlSyncScope MapSyncScope(OpenCodeSessionChangeKind changeKind)
    {
        if (changeKind == OpenCodeSessionChangeKind.None)
        {
            return OpenCodeControlSyncScope.None;
        }

        var scope = OpenCodeControlSyncScope.None;
        if (changeKind.HasFlag(OpenCodeSessionChangeKind.State))
        {
            scope |= OpenCodeControlSyncScope.State;
        }

        if (changeKind.HasFlag(OpenCodeSessionChangeKind.Transcript))
        {
            scope |= OpenCodeControlSyncScope.Transcript;
        }

        if (changeKind.HasFlag(OpenCodeSessionChangeKind.Approval))
        {
            scope |= OpenCodeControlSyncScope.Approval | OpenCodeControlSyncScope.State;
        }

        if (changeKind.HasFlag(OpenCodeSessionChangeKind.Question))
        {
            scope |= OpenCodeControlSyncScope.Question | OpenCodeControlSyncScope.State;
        }

        if (changeKind.HasFlag(OpenCodeSessionChangeKind.ToolActivity))
        {
            scope |= OpenCodeControlSyncScope.ToolActivity;
        }

        if (changeKind.HasFlag(OpenCodeSessionChangeKind.TaskProgress))
        {
            scope |= OpenCodeControlSyncScope.TaskProgress;
        }

        if (changeKind.HasFlag(OpenCodeSessionChangeKind.Capabilities))
        {
            scope |= OpenCodeControlSyncScope.Capabilities | OpenCodeControlSyncScope.Transcript;
        }

        if (changeKind.HasFlag(OpenCodeSessionChangeKind.Children))
        {
            scope |= OpenCodeControlSyncScope.Capabilities | OpenCodeControlSyncScope.Transcript;
        }

        if (changeKind.HasFlag(OpenCodeSessionChangeKind.Error))
        {
            scope |= OpenCodeControlSyncScope.Error | OpenCodeControlSyncScope.State;
        }

        if (changeKind.HasFlag(OpenCodeSessionChangeKind.Title))
        {
            scope |= OpenCodeControlSyncScope.Title;
        }

        return scope == OpenCodeControlSyncScope.None ? OpenCodeControlSyncScope.All : scope;
    }

    private void ClearQueuedSync()
    {
        lock (_syncGate)
        {
            _queuedSyncScope = OpenCodeControlSyncScope.None;
            _syncQueued = false;
        }
    }

    private void ResetHandledPendingRequestState()
    {
        _handledApprovalRequestId = null;
        _handledQuestionRequestId = null;
    }

    private void ResetPublishedEventState()
    {
        _hasPublishedState = false;
        _lastPublishedStatusText = null;
        _lastRaisedErrorText = null;
        _lastPublishedApprovalRequestId = null;
        _lastPublishedQuestionRequestId = null;
    }

    private void ResetHostBridgeAwaitState()
    {
        Interlocked.Increment(ref _hostBridgeVersion);
        var previous = _hostBridgeCts;
        _hostBridgeCts = new CancellationTokenSource();
        previous.Cancel();
    }

    private (IOpenCodeHostBridge HostBridge, long Version, CancellationToken CancellationToken)? CaptureHostBridgeInvocation()
    {
        var hostBridge = HostBridge;
        return hostBridge is null
            ? null
            : (hostBridge, Interlocked.Read(ref _hostBridgeVersion), _hostBridgeCts.Token);
    }

    private async Task HandleApprovalThroughHostBridgeAsync(IOpenCodeSession originatingSession, OpenCodeApprovalRequest request)
    {
        var invocation = CaptureHostBridgeInvocation();
        if (invocation is null)
        {
            return;
        }

        try
        {
            var (hostBridge, version, cancellationToken) = invocation.Value;
            var decision = await hostBridge.RequestApprovalAsync(request, cancellationToken).WaitAsync(cancellationToken).ConfigureAwait(false);
            if (version == Interlocked.Read(ref _hostBridgeVersion)
                && ReferenceEquals(originatingSession, _activeSession)
                && string.Equals(originatingSession.PendingApproval?.RequestId, request.RequestId, StringComparison.Ordinal))
            {
                await originatingSession.RespondToApprovalAsync(decision, cancellationToken).ConfigureAwait(false);
                await Dispatcher.UIThread.InvokeAsync(() => _viewModel.AddDecisionReviewRecord(OpenCodeDecisionReviewItem.ForApprovalResult(request.RequestId, decision.Reply, request.Permission)));
            }
        }
        catch (OperationCanceledException) when (invocation.Value.CancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            RaiseError(ex);
        }
    }

    private async Task HandleQuestionThroughHostBridgeAsync(IOpenCodeSession originatingSession, OpenCodeQuestionRequest request)
    {
        var invocation = CaptureHostBridgeInvocation();
        if (invocation is null)
        {
            return;
        }

        try
        {
            var (hostBridge, version, cancellationToken) = invocation.Value;
            var response = await hostBridge.RequestQuestionAsync(request, cancellationToken).WaitAsync(cancellationToken).ConfigureAwait(false);
            if (version == Interlocked.Read(ref _hostBridgeVersion)
                && ReferenceEquals(originatingSession, _activeSession)
                && string.Equals(originatingSession.PendingQuestion?.RequestId, request.RequestId, StringComparison.Ordinal))
            {
                await originatingSession.RespondToQuestionAsync(response, cancellationToken).ConfigureAwait(false);
                await Dispatcher.UIThread.InvokeAsync(() => _viewModel.AddDecisionReviewRecord(OpenCodeDecisionReviewItem.ForQuestionResult(request.RequestId, "Host bridge answered", dismissed: false)));
            }
        }
        catch (OperationCanceledException) when (invocation.Value.CancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            RaiseError(ex);
        }
    }

    private void RaiseError(Exception ex)
    {
        RaiseOnUiThread(ErrorRaised, new OpenCodeErrorRaisedEventArgs(ex.Message));
    }

    private void RaiseOnUiThread(EventHandler? handler, EventArgs args)
    {
        if (handler is null)
        {
            return;
        }

        RunOnUiThread(() => handler(this, args));
    }

    private void RaiseOnUiThread<TEventArgs>(EventHandler<TEventArgs>? handler, TEventArgs args)
    {
        if (handler is null)
        {
            return;
        }

        RunOnUiThread(() => handler(this, args));
    }

    private async Task RaiseOnUiThreadAsync(EventHandler? handler, EventArgs args)
    {
        if (handler is null)
        {
            return;
        }

        await RunOnUiThreadAsync(() => handler(this, args)).ConfigureAwait(false);
    }

    private async Task RaiseOnUiThreadAsync<TEventArgs>(EventHandler<TEventArgs>? handler, TEventArgs args)
    {
        if (handler is null)
        {
            return;
        }

        await RunOnUiThreadAsync(() => handler(this, args)).ConfigureAwait(false);
    }

    private static void RunOnUiThread(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            action();
            return;
        }

        Dispatcher.UIThread.InvokeAsync(action).GetAwaiter().GetResult();
    }

    private static async Task RunOnUiThreadAsync(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            action();
            return;
        }

        await Dispatcher.UIThread.InvokeAsync(action);
    }

    private void EnsureTranscriptScrollViewer()
    {
        if (_transcriptScrollViewer is not null)
        {
            return;
        }

        _transcriptScrollViewer = _transcriptItems.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
        if (_transcriptScrollViewer is not null)
        {
            _transcriptScrollViewer.ScrollChanged += OnTranscriptScrollChanged;
        }
    }

    private void QueueTranscriptAutoFollow()
    {
        if (!_transcriptBottomLocked || _transcriptUserScrollActive)
        {
            return;
        }

        if (_transcriptFollowQueued)
        {
            return;
        }

        _transcriptFollowQueued = true;
        var generation = _transcriptFollowGeneration;
        Dispatcher.UIThread.Post(() =>
        {
            _transcriptFollowQueued = false;
            if (generation != _transcriptFollowGeneration)
            {
                return;
            }

            FollowTranscriptToBottomIfNeeded();
        }, DispatcherPriority.Background);
    }

    private void FollowTranscriptToBottomIfNeeded(int pass = 0)
    {
        if (!_transcriptBottomLocked || _transcriptUserScrollActive)
        {
            return;
        }

        EnsureTranscriptScrollViewer();
        ScrollTranscriptToBottom();

        if (_transcriptBottomLocked && !_transcriptUserScrollActive && pass < 4)
        {
            var generation = _transcriptFollowGeneration;
            QueueTranscriptFollowCorrection(generation, 3);
        }
    }

    private void QueueTranscriptFollowCorrection(long generation, int remainingPasses)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (!_transcriptBottomLocked
                || _transcriptUserScrollActive
                || generation != _transcriptFollowGeneration)
            {
                return;
            }

            ScrollTranscriptToBottom();
            if (remainingPasses > 1 && !IsTranscriptPinnedToBottom())
            {
                QueueTranscriptFollowCorrection(generation, remainingPasses - 1);
            }
        }, DispatcherPriority.Background);
    }

    private void ScrollTranscriptToBottom()
    {
        EnsureTranscriptScrollViewer();
        _transcriptProgrammaticScroll = true;
        try
        {
            _transcriptViewportAnchor = null;
            if (_viewModel.Messages.Count > 0)
            {
                _transcriptItems.ScrollIntoView(_viewModel.Messages[^1]);
            }

            if (_transcriptScrollViewer is not null)
            {
                _transcriptScrollViewer.ScrollToEnd();
                var bottom = Math.Max(0, _transcriptScrollViewer.Extent.Height - _transcriptScrollViewer.Viewport.Height);
                _transcriptScrollViewer.Offset = new Vector(_transcriptScrollViewer.Offset.X, bottom);
            }
            if (_transcriptScrollViewer is not null && IsTranscriptAtBottom(_transcriptScrollViewer))
            {
                _transcriptUserScrollPending = false;
            }
        }
        finally
        {
            _transcriptProgrammaticScroll = false;
        }
    }

    private void CaptureTranscriptViewportAnchor()
    {
        EnsureTranscriptScrollViewer();
        if (_transcriptScrollViewer is not null)
        {
            CaptureTranscriptViewportAnchor(_transcriptScrollViewer);
        }
    }

    private void CaptureTranscriptViewportAnchor(ScrollViewer scrollViewer)
    {
        var anchor = FindFirstVisibleTranscriptAnchor(scrollViewer);
        if (anchor is not null)
        {
            _transcriptViewportAnchor = anchor;
        }
    }

    private void QueueTranscriptAnchorRestore()
    {
        if (_transcriptBottomLocked || _transcriptUserScrollActive)
        {
            return;
        }

        if (_transcriptViewportAnchor is null)
        {
            CaptureTranscriptViewportAnchor();
        }

        if (_transcriptViewportAnchor is null || _transcriptAnchorRestoreQueued)
        {
            return;
        }

        _transcriptAnchorRestoreQueued = true;
        var generation = ++_transcriptAnchorGeneration;
        QueueTranscriptAnchorRestore(generation, 0);
    }

    private void QueueTranscriptAnchorRestore(long generation, int pass)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (generation != _transcriptAnchorGeneration)
            {
                _transcriptAnchorRestoreQueued = false;
                return;
            }

            RestoreTranscriptViewportAnchorIfNeeded(captureAfterRestore: pass >= 2);
            if (pass < 2 && !_transcriptBottomLocked && !_transcriptUserScrollActive)
            {
                QueueTranscriptAnchorRestore(generation, pass + 1);
                return;
            }

            _transcriptAnchorRestoreQueued = false;
        }, DispatcherPriority.Background);
    }

    private void RestoreTranscriptViewportAnchorIfNeeded(bool captureAfterRestore)
    {
        if (_transcriptBottomLocked || _transcriptUserScrollActive || _transcriptViewportAnchor is null)
        {
            return;
        }

        EnsureTranscriptScrollViewer();
        var scrollViewer = _transcriptScrollViewer;
        if (scrollViewer is null)
        {
            return;
        }

        var anchor = _transcriptViewportAnchor.Value;
        var current = FindTranscriptAnchor(scrollViewer, anchor.MessageId);
        if (current is null)
        {
            return;
        }

        var deltaY = current.Value.Y - anchor.Y;
        if (Math.Abs(deltaY) > 0.5)
        {
            var bottom = Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height);
            var offsetY = Math.Clamp(scrollViewer.Offset.Y + deltaY, 0, bottom);
            _transcriptProgrammaticScroll = true;
            try
            {
                scrollViewer.Offset = new Vector(scrollViewer.Offset.X, offsetY);
            }
            finally
            {
                _transcriptProgrammaticScroll = false;
            }
        }

        if (captureAfterRestore)
        {
            CaptureTranscriptViewportAnchor(scrollViewer);
        }
    }

    private TranscriptViewportAnchor? FindFirstVisibleTranscriptAnchor(ScrollViewer scrollViewer)
    {
        var middleY = Math.Max(0, scrollViewer.Viewport.Height / 2);
        return _transcriptItems
            .GetVisualDescendants()
            .OfType<ListBoxItem>()
            .Select(item => CreateTranscriptAnchor(scrollViewer, item, visibleOnly: true))
            .Where(anchor => anchor is not null)
            .OrderBy(anchor => Math.Abs(anchor!.Value.Y - middleY))
            .ThenBy(anchor => anchor!.Value.Y)
            .FirstOrDefault();
    }

    private TranscriptViewportAnchor? FindTranscriptAnchor(ScrollViewer scrollViewer, string messageId)
    {
        return _transcriptItems
            .GetVisualDescendants()
            .OfType<ListBoxItem>()
            .Select(item => CreateTranscriptAnchor(scrollViewer, item, visibleOnly: false))
            .FirstOrDefault(anchor => anchor is not null && string.Equals(anchor.Value.MessageId, messageId, StringComparison.Ordinal));
    }

    private static TranscriptViewportAnchor? CreateTranscriptAnchor(ScrollViewer scrollViewer, ListBoxItem item, bool visibleOnly)
    {
        if (item.DataContext is not OpenCodeMessageViewItem message)
        {
            return null;
        }

        var point = item.TranslatePoint(new Point(0, 0), scrollViewer);
        if (point is null)
        {
            return null;
        }

        var y = point.Value.Y;
        if (visibleOnly && (y + item.Bounds.Height < 0 || y > scrollViewer.Viewport.Height))
        {
            return null;
        }

        return new TranscriptViewportAnchor(message.Id, y);
    }

    private static bool IsTranscriptAtBottom(ScrollViewer scrollViewer)
    {
        var bottom = Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height);
        return bottom - scrollViewer.Offset.Y <= TranscriptBottomTolerance;
    }

    private bool IsTranscriptPinnedToBottom()
    {
        EnsureTranscriptScrollViewer();
        return _transcriptScrollViewer is null
            ? _viewModel.Messages.Count == 0
            : IsTranscriptAtBottom(_transcriptScrollViewer);
    }

    private void BeginTranscriptUserScrollInput()
    {
        EnsureTranscriptScrollViewer();
        if (_transcriptScrollViewer is null)
        {
            return;
        }

        _transcriptUserScrollActive = true;
        _transcriptUserScrollPending = true;
        _transcriptUserScrollGeneration++;
        _transcriptFollowGeneration++;
        _transcriptUserScrollStartOffsetY = _transcriptScrollViewer.Offset.Y;

        QueueTranscriptUserScrollIdleCheck(_transcriptUserScrollGeneration);
    }

    private void PauseTranscriptAutoFollowForDetailInteraction()
    {
        CaptureTranscriptViewportAnchor();
        _transcriptBottomLocked = false;
        _transcriptUserScrollActive = false;
        _transcriptUserScrollPending = false;
        _transcriptUserScrollGeneration++;
        _transcriptFollowGeneration++;
    }

    private void BeginTranscriptDetailExpanderInteraction(Expander expander)
    {
        BeginTranscriptDetailInteraction(expander);
    }

    private void BeginTranscriptDetailInteraction(Control control)
    {
        _pendingTranscriptDetailExpanderInteraction = control;
        CaptureTranscriptDetailAnchor(control);
        PauseTranscriptAutoFollowForDetailInteraction();
        QueueTranscriptDetailAnchorRestore(control, _transcriptDetailAnchorGeneration, 0);
    }

    private void CaptureTranscriptDetailAnchor(Control anchor)
    {
        EnsureTranscriptScrollViewer();
        _transcriptDetailAnchorGeneration++;
        _pendingTranscriptDetailAnchor = null;
        _hasPendingTranscriptDetailAnchorPoint = false;

        if (_transcriptScrollViewer is null)
        {
            return;
        }

        _pendingTranscriptDetailAnchor = anchor;
        _pendingTranscriptDetailOffsetY = _transcriptScrollViewer.Offset.Y;

        var point = anchor.TranslatePoint(new Point(0, 0), _transcriptScrollViewer);
        if (point is null)
        {
            return;
        }

        _hasPendingTranscriptDetailAnchorPoint = true;
        _pendingTranscriptDetailAnchorY = point.Value.Y;
    }

    private void QueueTranscriptDetailAnchorRestore(Control anchor, long generation, int pass)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (generation != _transcriptDetailAnchorGeneration || !ReferenceEquals(_pendingTranscriptDetailAnchor, anchor))
            {
                return;
            }

            RestoreTranscriptDetailAnchor(anchor);
            if (pass < 2)
            {
                QueueTranscriptDetailAnchorRestore(anchor, generation, pass + 1);
                return;
            }

            QueueTranscriptDetailAnchorCleanup(generation);
        }, DispatcherPriority.Background);
    }

    private void QueueTranscriptDetailAnchorCleanup(long generation)
    {
        _ = ClearTranscriptDetailAnchorAfterDelayAsync(generation);
    }

    private async Task ClearTranscriptDetailAnchorAfterDelayAsync(long generation)
    {
        await Task.Delay(500).ConfigureAwait(false);
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (generation == _transcriptDetailAnchorGeneration)
            {
                _pendingTranscriptDetailAnchor = null;
                _hasPendingTranscriptDetailAnchorPoint = false;
            }
        });
    }

    private void RestoreTranscriptDetailAnchor(Control anchor)
    {
        EnsureTranscriptScrollViewer();
        if (_transcriptScrollViewer is null)
        {
            return;
        }

        var point = anchor.TranslatePoint(new Point(0, 0), _transcriptScrollViewer);
        var hasAnchorPoint = _hasPendingTranscriptDetailAnchorPoint && point is not null;
        if (!hasAnchorPoint
            && Math.Abs(_transcriptScrollViewer.Offset.Y - _pendingTranscriptDetailOffsetY) <= TranscriptBottomTolerance)
        {
            return;
        }

        var deltaY = hasAnchorPoint ? point!.Value.Y - _pendingTranscriptDetailAnchorY : 0;
        if (Math.Abs(deltaY) <= 0.5
            && Math.Abs(_transcriptScrollViewer.Offset.Y - _pendingTranscriptDetailOffsetY) <= TranscriptBottomTolerance)
        {
            return;
        }

        var maximumOffsetY = Math.Max(0, _transcriptScrollViewer.Extent.Height - _transcriptScrollViewer.Viewport.Height);
        var targetOffsetY = Math.Abs(deltaY) > 0.5
            ? _transcriptScrollViewer.Offset.Y + deltaY
            : _pendingTranscriptDetailOffsetY;
        targetOffsetY = Math.Clamp(targetOffsetY, 0, maximumOffsetY);

        _transcriptProgrammaticScroll = true;
        try
        {
            _transcriptScrollViewer.Offset = new Vector(_transcriptScrollViewer.Offset.X, targetOffsetY);
        }
        finally
        {
            _transcriptProgrammaticScroll = false;
        }
    }

    private bool ApplyTranscriptUserScrollInput(ScrollViewer scrollViewer)
    {
        if (!_transcriptUserScrollActive && !_transcriptUserScrollPending)
        {
            return false;
        }

        _transcriptUserScrollGeneration++;

        if (IsTranscriptAtBottom(scrollViewer))
        {
            _transcriptBottomLocked = true;
            _transcriptViewportAnchor = null;
            _transcriptUserScrollPending = false;
            QueueTranscriptAutoFollow();
            QueueTranscriptUserScrollIdleCheck(_transcriptUserScrollGeneration);
            return true;
        }

        _transcriptBottomLocked = false;
        _transcriptUserScrollPending = false;
        CaptureTranscriptViewportAnchor(scrollViewer);
        QueueTranscriptUserScrollIdleCheck(_transcriptUserScrollGeneration);
        return true;
    }

    private void EndTranscriptUserScrollInput()
    {
        if (!_transcriptUserScrollActive && !_transcriptUserScrollPending)
        {
            return;
        }

        var wasPending = _transcriptUserScrollPending;
        _transcriptUserScrollGeneration++;
        _transcriptUserScrollActive = false;
        _transcriptUserScrollPending = false;

        EnsureTranscriptScrollViewer();
        if (_transcriptScrollViewer is null)
        {
            return;
        }

        if (IsTranscriptAtBottom(_transcriptScrollViewer))
        {
            _transcriptBottomLocked = true;
            _transcriptViewportAnchor = null;
            QueueTranscriptAutoFollow();
        }
        else if (wasPending
            && Math.Abs(_transcriptScrollViewer.Offset.Y - _transcriptUserScrollStartOffsetY) > TranscriptBottomTolerance)
        {
            _transcriptBottomLocked = false;
        }
        else if (_transcriptBottomLocked)
        {
            QueueTranscriptAutoFollow();
        }

        if (!_transcriptBottomLocked)
        {
            CaptureTranscriptViewportAnchor(_transcriptScrollViewer);
        }
    }

    private void QueueTranscriptUserScrollIdleCheck(long generation)
    {
        _ = EndTranscriptUserScrollInputAfterIdleAsync(generation);
    }

    private async Task EndTranscriptUserScrollInputAfterIdleAsync(long generation)
    {
        await Task.Delay(250).ConfigureAwait(false);
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (generation == _transcriptUserScrollGeneration && _transcriptUserScrollActive)
            {
                EndTranscriptUserScrollInput();
            }
        });
    }

    private static bool IsTranscriptScrollbarInput(object? source)
    {
        return source is Visual visual
            && (visual is ScrollBar or Thumb
                || visual.GetVisualAncestors().Any(ancestor => ancestor is ScrollBar or Thumb));
    }

    private void RunUiAction(Func<Task> action)
    {
        _ = RunUiActionAsync(action);
    }

    private async Task RunUiActionAsync(Func<Task> action)
    {
        try
        {
            await action().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            RaiseError(ex);
        }
    }

    private void ApplyPropertyState()
    {
        _composerTextBox.IsEnabled = AllowUserInput && _viewModel.HasNoPendingInteraction;
        _composerTextBox.PlaceholderText = PlaceholderText;
        _headerPresenter.Content = HeaderContent;
        _footerPresenter.Content = FooterContent;
        _attachButton.IsEnabled = AllowUserInput && _viewModel.HasNoPendingInteraction;
        _agentPicker.IsEnabled = AllowUserInput;
        _runTargetButton.IsEnabled = AllowUserInput;
        _providerPicker.IsEnabled = AllowUserInput;
        _modelPicker.IsEnabled = AllowUserInput;
        _variantPicker.IsEnabled = AllowUserInput;
        _cancelButton.IsEnabled = _viewModel.CanCancel;
        _submitButton.IsEnabled = _viewModel.CanSubmit && _viewModel.HasNoPendingInteraction;
        _suppressSelectionEvents = true;
        try
        {
            _agentPicker.SelectedItem = _viewModel.SelectedAgent;
            _providerPicker.SelectedItem = _viewModel.SelectedModelProvider;
            _modelPicker.SelectedItem = _viewModel.SelectedModel;
            _variantPicker.SelectedItem = _viewModel.SelectedVariant;
        }
        finally
        {
            _suppressSelectionEvents = false;
        }

        UpdateThinkingAnimation();
        SyncComposerAttachmentVisibility();
        RefreshComposerSuggestions();
        if (_commandPaletteCard.IsVisible)
        {
            RefreshCommandPaletteItems();
        }

        ApplyStartupOverlayState();
    }

    private void ApplyStartupOverlayState()
    {
        if (_viewModel.ShowStartupOverlay)
        {
            _startupOverlayHideTimer.Stop();
            _startupOverlay.IsVisible = true;
            _startupOverlay.Opacity = 1;
            _startupOverlay.IsHitTestVisible = true;
            QueueStartupBackdropRefresh();
            _chromeRoot.IsEnabled = true;
            _chromeRoot.IsHitTestVisible = false;
            _startupOverlay.Focus();
            return;
        }

        _startupOverlay.Opacity = 0;
        _startupOverlay.IsHitTestVisible = false;
        _chromeRoot.IsEnabled = true;
        _chromeRoot.IsHitTestVisible = true;
        if (_startupOverlay.IsVisible && !_startupOverlayHideTimer.IsEnabled)
        {
            _startupOverlayHideTimer.Start();
        }
    }

    private void OnStartupOverlayHideTimerTick(object? sender, EventArgs e)
    {
        _startupOverlayHideTimer.Stop();
        if (!_viewModel.ShowStartupOverlay)
        {
            _startupOverlay.IsVisible = false;
            ClearStartupBackdropSnapshot();
        }
    }

    private void QueueStartupBackdropRefresh()
    {
        if (!_viewModel.ShowStartupOverlay || _startupBackdropRefreshQueued)
        {
            return;
        }

        _startupBackdropRefreshQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _startupBackdropRefreshQueued = false;
            RefreshStartupBackdropSnapshot();
        }, DispatcherPriority.Render);
    }

    private void RefreshStartupBackdropSnapshot()
    {
        if (!_viewModel.ShowStartupOverlay || !_chromeRoot.IsEffectivelyVisible)
        {
            return;
        }

        var bounds = _chromeRoot.Bounds;
        if (bounds.Width < 1 || bounds.Height < 1)
        {
            return;
        }

        try
        {
            var scaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1d;
            var pixelWidth = Math.Max(1, (int)Math.Ceiling(bounds.Width * scaling));
            var pixelHeight = Math.Max(1, (int)Math.Ceiling(bounds.Height * scaling));
            var fullSize = new PixelSize(pixelWidth, pixelHeight);
            using var fullBitmap = new RenderTargetBitmap(fullSize, new Vector(96 * scaling, 96 * scaling));

            fullBitmap.Render(_chromeRoot);

            const int downscale = 7;
            var defocusedSize = new PixelSize(
                Math.Max(1, fullSize.Width / downscale),
                Math.Max(1, fullSize.Height / downscale));
            var defocusedBitmap = fullBitmap.CreateScaledBitmap(defocusedSize, BitmapInterpolationMode.MediumQuality);
            var previousBitmap = _startupBackdropBitmap;

            _startupBackdropBitmap = defocusedBitmap;
            _startupBackdropSnapshot.Source = defocusedBitmap;
            previousBitmap?.Dispose();
        }
        catch
        {
            ClearStartupBackdropSnapshot();
        }
    }

    private void ClearStartupBackdropSnapshot()
    {
        _startupBackdropSnapshot.Source = null;
        _startupBackdropBitmap?.Dispose();
        _startupBackdropBitmap = null;
    }

    private void UpdateThinkingAnimation()
    {
        if (_viewModel.IsThinking)
        {
            if (!_thinkingAnimationTimer.IsEnabled)
            {
                _thinkingAnimationFrame = 0;
                _viewModel.ResetThinkingIndicatorFrame();
                _thinkingAnimationTimer.Start();
            }

            return;
        }

        if (_thinkingAnimationTimer.IsEnabled)
        {
            _thinkingAnimationTimer.Stop();
        }

        _thinkingAnimationFrame = 0;
        _viewModel.ResetThinkingIndicatorFrame();
    }

    private void OnThinkingAnimationTick(object? sender, EventArgs e)
    {
        if (!_viewModel.IsThinking)
        {
            UpdateThinkingAnimation();
            return;
        }

        _thinkingAnimationFrame++;
        _viewModel.AdvanceThinkingIndicatorFrame(_thinkingAnimationFrame);
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private void OnSubmitClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        RunUiAction(SubmitComposerDraftAsync);
    }

    private void OnAttachClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        RunUiAction(AttachFilesAsync);
    }

    private async Task SubmitComposerDraftAsync()
    {
        if (_viewModel.HasPendingApproval || _viewModel.HasPendingQuestion)
        {
            ClearComposerSuggestions();
            return;
        }

        var text = _composerTextBox.Text ?? string.Empty;
        var attachments = _composerAttachments
            .Select(item => item.Attachment)
            .ToArray();

        var historyEntry = CreatePromptHistoryEntry(text, attachments);
        var clearBeforeDispatch = ShouldClearComposerBeforeDispatch(text);
        if (clearBeforeDispatch)
        {
            ClearSubmittedComposerDraft();
        }

        await SubmitComposerInputAsync(text, attachments).ConfigureAwait(false);
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (historyEntry is not null)
            {
                AddPromptHistoryEntry(historyEntry.Value);
            }

            if (!clearBeforeDispatch)
            {
                ClearSubmittedComposerDraft();
            }
        });
    }

    private bool ShouldClearComposerBeforeDispatch(string text)
    {
        return TryParseSlashCommandInput(text, out var commandName, out var commandArguments)
               && string.IsNullOrWhiteSpace(commandArguments)
               && TryGetEnabledRuntimeActionCommand(commandName, out _, out _);
    }

    private void ClearSubmittedComposerDraft()
    {
        _composerTextBox.Text = string.Empty;
        ClearComposerAttachments();
        ClearComposerSuggestions();
        ResetPromptHistoryNavigation();
    }

    private async Task SubmitComposerInputAsync(string text, IReadOnlyList<OpenCodePromptAttachment> attachments)
    {
        if (TryParseSlashCommandInput(text, out var commandName, out var commandArguments))
        {
            if (string.IsNullOrWhiteSpace(commandArguments) && TryGetEnabledControlBuiltinCommand(commandName, out var controlBuiltin))
            {
                await ExecuteControlBuiltinCommandAsync(controlBuiltin.Kind).ConfigureAwait(false);
                return;
            }

            if (string.IsNullOrWhiteSpace(commandArguments) && TryGetEnabledRuntimeActionCommand(commandName, out var actionOption, out _))
            {
                await ExecuteRuntimeActionAsync(actionOption.Kind).ConfigureAwait(false);
                return;
            }

            if (TryGetEnabledRuntimeCommand(commandName, out _))
            {
                var fileParts = BuildComposerCommandFileParts(text, attachments);
                await ExecuteCommandAsync(new OpenCodeCommandInvocation(commandName, commandArguments)
                {
                    FileParts = fileParts,
                }).ConfigureAwait(false);
                return;
            }
        }

        if (TryParseShellCommandInput(text, out var shellCommand))
        {
            if (_viewModel.ShowShellCommands && _activeSession is IOpenCodeShellCommandSession)
            {
                await ExecuteShellCommandAsync(new OpenCodeShellCommandInvocation(shellCommand)).ConfigureAwait(false);
                return;
            }
        }

        var mentionParts = BuildComposerMentionParts(text);
        if (mentionParts.Count == 0)
        {
            await SubmitPromptAsync(text, attachments).ConfigureAwait(false);
            return;
        }

        var parts = new List<OpenCodePromptPart>(mentionParts);
        foreach (var attachment in attachments)
        {
            parts.Add(new OpenCodePromptFilePart(attachment.Url, attachment.MimeType, attachment.FileName));
        }

        await SubmitPromptAsync(new OpenCodePromptSubmission(text, Array.Empty<OpenCodePromptAttachment>())
        {
            Parts = parts,
        }).ConfigureAwait(false);
    }

    private async Task AttachFilesAsync()
    {
        var storageProvider = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storageProvider is null || !storageProvider.CanOpen)
        {
            return;
        }

        var files = await storageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Attach files",
            AllowMultiple = true,
        }).ConfigureAwait(false);

        if (files.Count == 0)
        {
            return;
        }

        var attachments = new List<OpenCodePromptAttachment>();
        foreach (var file in files)
        {
            using (file)
            {
                var attachment = await TryCreateAttachmentFromStorageItemAsync(file).ConfigureAwait(false);
                if (attachment is not null)
                {
                    attachments.Add(attachment);
                }
            }
        }

        if (attachments.Count > 0)
        {
            await Dispatcher.UIThread.InvokeAsync(() => AddComposerAttachments(attachments));
        }
    }

    private void OnCancelClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        RunUiAction(() => CancelCurrentRunAsync());
    }

    private void OnRetryLastTurnClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        RunUiAction(() => RetryLastTurnAsync());
    }

    private void OnApprovalOnceClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        RunUiAction(() => RespondToApprovalAsync(OpenCodeApprovalReply.Once));
    }

    private void OnApprovalAlwaysClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        RunUiAction(() => RespondToApprovalAsync(OpenCodeApprovalReply.Always));
    }

    private void OnApprovalRejectClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        RunUiAction(() => RespondToApprovalAsync(OpenCodeApprovalReply.Reject));
    }

    private async Task RespondToApprovalAsync(OpenCodeApprovalReply reply)
    {
        try
        {
            EnsureSession();
            var request = _activeSession!.PendingApproval;
            if (request is null)
            {
                return;
            }

            await _activeSession.RespondToApprovalAsync(new OpenCodeApprovalDecision(request.RequestId, reply)).ConfigureAwait(false);
            await Dispatcher.UIThread.InvokeAsync(() => _viewModel.AddDecisionReviewRecord(OpenCodeDecisionReviewItem.ForApprovalResult(request.RequestId, reply, request.Permission)));
        }
        catch (Exception ex)
        {
            RaiseError(ex);
        }
    }

    private async void OnQuestionSubmitClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        try
        {
            EnsureSession();
            var response = _viewModel.BuildQuestionResponse();
            if (response is null)
            {
                return;
            }

            await _activeSession!.RespondToQuestionAsync(response).ConfigureAwait(false);
            await Dispatcher.UIThread.InvokeAsync(() => _viewModel.AddDecisionReviewRecord(OpenCodeDecisionReviewItem.ForQuestionResult(response.RequestId, "Submitted answers", dismissed: false)));
        }
        catch (Exception ex)
        {
            RaiseError(ex);
        }
    }

    private async void OnQuestionRejectClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        try
        {
            EnsureSession();
            var request = _activeSession!.PendingQuestion;
            if (request is null)
            {
                return;
            }

            await _activeSession.RejectQuestionAsync(request.RequestId).ConfigureAwait(false);
            await Dispatcher.UIThread.InvokeAsync(() => _viewModel.AddDecisionReviewRecord(OpenCodeDecisionReviewItem.ForQuestionResult(request.RequestId, "Question dismissed", dismissed: true)));
        }
        catch (Exception ex)
        {
            RaiseError(ex);
        }
    }

    private void OnCopyMessageClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        RunUiAction(async () =>
        {
            if (sender is not Button button)
            {
                return;
            }

            var message = _viewModel.GetMessage(button.CommandParameter as string);
            if (message is null)
            {
                return;
            }

            await RaiseOnUiThreadAsync(MessageInvoked, new OpenCodeMessageInvokedEventArgs(message.Id, "copy")).ConfigureAwait(false);
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
            {
                await clipboard.SetTextAsync(message.PlainText).ConfigureAwait(false);
            }
        });
    }

    private void OnRetryMessageClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        RunUiAction(async () =>
        {
            if (sender is not Button button)
            {
                return;
            }

            await RaiseOnUiThreadAsync(MessageInvoked, new OpenCodeMessageInvokedEventArgs(button.CommandParameter as string ?? string.Empty, "retry")).ConfigureAwait(false);
            await RetryLastTurnAsync().ConfigureAwait(false);
        });
    }

    private void OnCopyCodeBlockClick(object? sender, RoutedEventArgs e)
    {
        RunUiAction(async () =>
        {
            if (sender is not Button button || button.CommandParameter is not OpenCodeTextBlockViewItem block || !block.CanCopyCode)
            {
                return;
            }

            await RaiseOnUiThreadAsync(MessageInvoked, new OpenCodeMessageInvokedEventArgs(block.MessageId, "copy-code")).ConfigureAwait(false);
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
            {
                await clipboard.SetTextAsync(block.Code).ConfigureAwait(false);
            }
        });
    }

    private void OnCopyTextBlockClick(object? sender, RoutedEventArgs e)
    {
        RunUiAction(async () =>
        {
            if (sender is not Button button)
            {
                return;
            }

            var text = button.CommandParameter switch
            {
                OpenCodeTranscriptBlockViewItem block when block.CanCopyText => block.TextForCopy,
                OpenCodeGeneratedContextViewItem generatedContext => generatedContext.FullText,
                _ => null,
            };
            var messageId = button.CommandParameter switch
            {
                OpenCodeTranscriptBlockViewItem block => block.MessageId,
                OpenCodeGeneratedContextViewItem generatedContext => generatedContext.MessageId,
                _ => null,
            };
            if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(messageId))
            {
                return;
            }

            await RaiseOnUiThreadAsync(MessageInvoked, new OpenCodeMessageInvokedEventArgs(messageId, "copy-text")).ConfigureAwait(false);
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
            {
                await clipboard.SetTextAsync(text).ConfigureAwait(false);
            }
        });
    }

    private void OnCopyToolFieldClick(object? sender, RoutedEventArgs e)
    {
        RunUiAction(async () =>
        {
            if (sender is not Button button
                || button.CommandParameter is not OpenCodeToolCopyTargetViewItem target
                || !target.CanCopy)
            {
                return;
            }

            await RaiseOnUiThreadAsync(MessageInvoked, new OpenCodeMessageInvokedEventArgs(target.MessageId, target.Action)).ConfigureAwait(false);
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
            {
                await clipboard.SetTextAsync(target.Text).ConfigureAwait(false);
            }
        });
    }

    private void OnOpenExternalClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        RunUiAction(async () =>
        {
            if (sender is not Button button || !TryCreateExternalRequest(button.CommandParameter, out var request, out var messageId))
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(messageId))
            {
                await RaiseOnUiThreadAsync(MessageInvoked, new OpenCodeMessageInvokedEventArgs(messageId, "open-external")).ConfigureAwait(false);
            }

            if (string.IsNullOrWhiteSpace(request.SessionId) && !string.IsNullOrWhiteSpace(_activeSession?.SessionId))
            {
                request = request with { SessionId = _activeSession.SessionId };
            }

            var hostBridge = HostBridge;
            await RaiseOnUiThreadAsync(ExternalOpenRequested, new OpenCodeExternalOpenRequestedEventArgs(request, hostBridge is not null)).ConfigureAwait(false);
            if (hostBridge is not null)
            {
                var cancellationToken = _hostBridgeCts.Token;
                try
                {
                    await hostBridge.OpenExternalAsync(request, cancellationToken).WaitAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                }
            }
        });
    }

    private void OnChildSessionClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { CommandParameter: OpenCodeSessionReference reference })
        {
            return;
        }

        RaiseOnUiThread(
            SessionNavigationRequested,
            new OpenCodeSessionNavigationRequestedEventArgs(new OpenCodeSessionNavigationRequest(reference, OpenCodeSessionNavigationDirection.Specific, "child-session")));
    }

    private void OnRecallCompactionClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { CommandParameter: OpenCodeCompactionRangeReference reference })
        {
            return;
        }

        RunUiAction(() => RecallCompactedRangeAsync(reference));
    }

    private void OnRuntimeActionClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { CommandParameter: OpenCodeRuntimeActionKind action })
        {
            return;
        }

        RunUiAction(() => ExecuteRuntimeActionAsync(action));
    }

    private void OnShareConfirmClick(object? sender, RoutedEventArgs e)
    {
        _shareConsentAccepted = true;
        _viewModel.HideShareConfirmationPrompt();
        RunUiAction(() => ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Share));
    }

    private void OnShareCancelClick(object? sender, RoutedEventArgs e)
    {
        _viewModel.HideShareConfirmationPrompt();
        _viewModel.SetShareNotice("Share was cancelled before publishing.");
    }

    private void OnCopyShareUrlClick(object? sender, RoutedEventArgs e)
    {
        var rawUrl = _viewModel.ShareNoticeUrl;
        if (string.IsNullOrWhiteSpace(rawUrl) || !Uri.TryCreate(rawUrl, UriKind.Absolute, out var shareUri))
        {
            return;
        }

        RunUiAction(() => CopyShareUriAsync(shareUri, "Share URL copied to the clipboard.", CancellationToken.None));
    }

    private void OnRunTargetClick(object? sender, RoutedEventArgs e)
    {
        FlyoutBase.ShowAttachedFlyout(_runTargetButton);
    }

    private void OnProviderSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelectionEvents)
        {
            return;
        }

        if (_providerPicker.SelectedItem is not OpenCodeModelProviderViewItem selectedProvider)
        {
            return;
        }

        if (IsSameProvider(_viewModel.SelectedModelProvider, selectedProvider))
        {
            return;
        }

        var selectedModel = _viewModel.GetDefaultModelForProvider(selectedProvider.ProviderId);
        if (selectedModel is null)
        {
            return;
        }

        var variant = ResolveSelectedModelVariant(selectedModel);
        RunUiAction(() => SetModelAsync(new OpenCodeModelSelection(selectedModel.ProviderId, selectedModel.ModelId, variant)));
    }

    private void OnAgentSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelectionEvents)
        {
            return;
        }

        if (_agentPicker.SelectedItem is not OpenCodeAgentOption selected)
        {
            return;
        }

        RunUiAction(() => SetAgentAsync(selected.Name));
    }

    private void OnModelSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelectionEvents)
        {
            return;
        }

        if (_modelPicker.SelectedItem is not OpenCodeModelOption selected)
        {
            return;
        }

        if (IsSameModel(_viewModel.SelectedModel, selected))
        {
            return;
        }

        var variant = ResolveSelectedModelVariant(selected);
        RunUiAction(() => SetModelAsync(new OpenCodeModelSelection(selected.ProviderId, selected.ModelId, variant)));
    }

    private string? ResolveSelectedModelVariant(OpenCodeModelOption selectedModel)
    {
        var currentVariant = _viewModel.SelectedVariant;
        return string.IsNullOrWhiteSpace(currentVariant)
            ? null
            : selectedModel.Variants.FirstOrDefault(variant => string.Equals(variant, currentVariant, StringComparison.OrdinalIgnoreCase));
    }

    private void OnVariantSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelectionEvents)
        {
            return;
        }

        if (_variantPicker.SelectedItem is not string selectedVariant || string.IsNullOrWhiteSpace(selectedVariant))
        {
            return;
        }

        if (string.Equals(selectedVariant, _viewModel.SelectedVariant, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        RunUiAction(() => SetVariantAsync(selectedVariant));
    }

    private static bool IsSameProvider(OpenCodeModelProviderViewItem? current, OpenCodeModelProviderViewItem selected)
    {
        return current is not null
            && string.Equals(current.ProviderId, selected.ProviderId, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSameModel(OpenCodeModelOption? current, OpenCodeModelOption selected)
    {
        return current is not null
            && string.Equals(current.ProviderId, selected.ProviderId, StringComparison.OrdinalIgnoreCase)
            && string.Equals(current.ModelId, selected.ModelId, StringComparison.OrdinalIgnoreCase);
    }

    private void OnControlKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.P && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            e.Handled = true;
            OpenCommandPalette();
            return;
        }

        if (_commandPaletteCard.IsVisible && e.Key == Key.Escape)
        {
            e.Handled = true;
            CloseCommandPalette();
        }
    }

    private void OnCommandPaletteClick(object? sender, RoutedEventArgs e)
    {
        OpenCommandPalette();
    }

    private void OnCloseCommandPaletteClick(object? sender, RoutedEventArgs e)
    {
        CloseCommandPalette();
    }

    private void OpenCommandPalette()
    {
        RefreshCommandPaletteItems();
        _commandPaletteCard.IsVisible = true;
    }

    private void CloseCommandPalette()
    {
        _commandPaletteCard.IsVisible = false;
        _commandPaletteItems.Clear();
    }

    private void RefreshCommandPaletteItems()
    {
        _commandPaletteItems.Clear();
        _commandPaletteItems.Add(CommandPaletteItemViewItem.ForControlAction(CommandPaletteActionKind.FocusComposer, "Focus composer", "Move keyboard focus to the prompt composer.", "Ctrl+P"));
        _commandPaletteItems.Add(CommandPaletteItemViewItem.ForControlAction(CommandPaletteActionKind.Cancel, "Stop current run", _viewModel.CanCancel ? "Cancel the active runtime operation." : "No cancellable run is active.", "Control", _viewModel.CanCancel));
        var canRetry = _activeSession is not null && _viewModel.Messages.Any(message => message.CanRetry);
        _commandPaletteItems.Add(CommandPaletteItemViewItem.ForControlAction(CommandPaletteActionKind.Retry, "Retry last turn", canRetry ? "Retry the previous user turn." : "No retryable turn is available.", "Control", canRetry));

        if (_viewModel.ShowRuntimeActions)
        {
            foreach (var descriptor in RuntimeActionCommandDescriptors)
            {
                var option = FindRuntimeActionOption(descriptor.Kind);
                if (option is null)
                {
                    continue;
                }

                _commandPaletteItems.Add(CommandPaletteItemViewItem.ForRuntimeAction(descriptor, option));
            }
        }
    }

    private void OnCommandPaletteItemClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { CommandParameter: CommandPaletteItemViewItem item } || !item.IsEnabled)
        {
            return;
        }

        CloseCommandPalette();
        switch (item.ActionKind)
        {
            case CommandPaletteActionKind.FocusComposer:
                FocusComposer();
                break;
            case CommandPaletteActionKind.Cancel:
                RunUiAction(() => CancelCurrentRunAsync());
                break;
            case CommandPaletteActionKind.Retry:
                RunUiAction(() => RetryLastTurnAsync());
                break;
            case CommandPaletteActionKind.RuntimeAction when item.RuntimeAction is { } action:
                RunUiAction(() => ExecuteRuntimeActionAsync(action));
                break;
        }
    }

    private void OnComposerKeyDown(object? sender, KeyEventArgs e)
    {
        if (_composerSuggestions.Count == 0 && TryNavigatePromptHistory(e))
        {
            return;
        }

        if (_composerSuggestions.Count > 0 && (e.Key == Key.Escape || (e.Key == Key.G && e.KeyModifiers.HasFlag(KeyModifiers.Control))))
        {
            e.Handled = true;
            ClearComposerSuggestions();
            return;
        }

        if (_composerSuggestions.Count > 0 && e.Key is Key.Down or Key.Up)
        {
            e.Handled = true;
            MoveComposerSuggestionSelection(e.Key == Key.Down ? 1 : -1);
            return;
        }

        if (e.Key == Key.Tab && _composerSuggestions.Count > 0)
        {
            e.Handled = true;
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            {
                MoveComposerSuggestionSelection(-1);
                return;
            }

            if (TryGetSelectedComposerSuggestion(out var selected))
            {
                ApplyComposerSuggestion(selected);
            }
            return;
        }

        if (e.Key == Key.J && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            e.Handled = true;
            ReplaceComposerSelection(Environment.NewLine);
            return;
        }

        if (e.Key != Key.Enter)
        {
            return;
        }

        e.Handled = true;

        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift)
            || e.KeyModifiers.HasFlag(KeyModifiers.Control)
            || e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            ReplaceComposerSelection(Environment.NewLine);
            return;
        }

        if (_composerSuggestions.Count > 0 && TryGetSelectedComposerSuggestion(out var selectedSuggestion) && selectedSuggestion.CanApplyFromKeyboard)
        {
            ApplyComposerSuggestion(selectedSuggestion);
            return;
        }

        RunUiAction(SubmitComposerDraftAsync);
    }

    private bool TryNavigatePromptHistory(KeyEventArgs e)
    {
        if (_promptHistory.Count == 0 || e.KeyModifiers != KeyModifiers.None)
        {
            return false;
        }

        if (e.Key == Key.Up && IsComposerCaretAtStartBoundary())
        {
            e.Handled = true;
            MovePromptHistory(-1);
            return true;
        }

        if (e.Key == Key.Down && IsComposerCaretAtEndBoundary())
        {
            e.Handled = true;
            MovePromptHistory(1);
            return true;
        }

        return false;
    }

    private bool IsComposerCaretAtStartBoundary()
    {
        var text = _composerTextBox.Text ?? string.Empty;
        var caret = Math.Clamp(_composerTextBox.CaretIndex, 0, text.Length);
        return caret == 0 || !text[..caret].Contains('\n', StringComparison.Ordinal);
    }

    private bool IsComposerCaretAtEndBoundary()
    {
        var text = _composerTextBox.Text ?? string.Empty;
        var caret = Math.Clamp(_composerTextBox.CaretIndex, 0, text.Length);
        return caret == text.Length || !text[caret..].Contains('\n', StringComparison.Ordinal);
    }

    private void MovePromptHistory(int direction)
    {
        if (_promptHistoryIndex is null)
        {
            _promptHistoryDraft = _composerTextBox.Text ?? string.Empty;
            _promptHistoryIndex = direction < 0 ? _promptHistory.Count - 1 : 0;
        }
        else
        {
            _promptHistoryIndex += direction;
        }

        if (_promptHistoryIndex < 0 || _promptHistoryIndex >= _promptHistory.Count)
        {
            _promptHistoryIndex = null;
            SetComposerTextFromHistory(_promptHistoryDraft ?? string.Empty);
            _promptHistoryDraft = null;
            return;
        }

        var entry = _promptHistory[_promptHistoryIndex.Value];
        SetComposerTextFromHistory(entry.Text);
    }

    private void SetComposerTextFromHistory(string text)
    {
        _isApplyingPromptHistory = true;
        try
        {
            _composerTextBox.Text = text;
            _composerTextBox.CaretIndex = text.Length;
            _composerTextBox.SelectionStart = _composerTextBox.CaretIndex;
            _composerTextBox.SelectionEnd = _composerTextBox.CaretIndex;
            ClearComposerSuggestions();
        }
        finally
        {
            _isApplyingPromptHistory = false;
        }
    }

    private PromptHistoryEntry? CreatePromptHistoryEntry(string text, IReadOnlyList<OpenCodePromptAttachment> attachments)
    {
        if (TryParseSlashCommandInput(text, out var commandName, out var commandArguments))
        {
            if (string.IsNullOrWhiteSpace(commandArguments) && TryGetEnabledControlBuiltinCommand(commandName, out _))
            {
                return null;
            }

            if (string.IsNullOrWhiteSpace(commandArguments) && TryGetEnabledRuntimeActionCommand(commandName, out _, out _))
            {
                return null;
            }

            if (TryGetEnabledRuntimeCommand(commandName, out _))
            {
                return null;
            }
        }

        if (TryParseShellCommandInput(text, out var shellCommand))
        {
            return new PromptHistoryEntry($"!{shellCommand}");
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (attachments.Any(attachment => attachment.Url.StartsWith("data:", StringComparison.OrdinalIgnoreCase)))
        {
            return new PromptHistoryEntry(text);
        }

        return new PromptHistoryEntry(text);
    }

    private void AddPromptHistoryEntry(PromptHistoryEntry entry)
    {
        if (_promptHistory.Count > 0 && string.Equals(_promptHistory[^1].Text, entry.Text, StringComparison.Ordinal))
        {
            return;
        }

        _promptHistory.Add(entry);
        while (_promptHistory.Count > 50)
        {
            _promptHistory.RemoveAt(0);
        }
    }

    private void ResetPromptHistoryNavigation()
    {
        _promptHistoryIndex = null;
        _promptHistoryDraft = null;
    }

    private void ClearPromptHistory()
    {
        _promptHistory.Clear();
        ResetPromptHistoryNavigation();
    }

    private void OnComposerTextBoxPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TextBox.TextProperty || e.Property == TextBox.CaretIndexProperty)
        {
            if (_isApplyingPromptHistory)
            {
                return;
            }

            RefreshComposerSuggestions();
        }
    }

    private void RefreshComposerSuggestions()
    {
        if (!AllowUserInput || _viewModel.HasPendingApproval || _viewModel.HasPendingQuestion)
        {
            ClearComposerSuggestions();
            return;
        }

        if (_promptHistoryIndex is not null)
        {
            ClearComposerSuggestions();
            return;
        }

        var text = _composerTextBox.Text ?? string.Empty;
        if (TryGetCurrentComposerToken(text, _composerTextBox.CaretIndex, out var token, out var tokenStart, out var tokenEnd))
        {
            if (tokenStart == 0 && token.StartsWith("/", StringComparison.Ordinal) && ShouldShowSlashCommandSuggestions())
            {
                var query = token[1..];
                var controlBuiltinSuggestions = GetControlBuiltinCommandSuggestions(query, tokenStart, tokenEnd);
                var runtimeCommandSuggestions = _viewModel.AvailableCommands
                    .Where(command => command.Source is not OpenCodeCommandSource.Host and not OpenCodeCommandSource.ControlBuiltin)
                    .Where(command => !command.IsDisabled)
                    .Where(command => MatchesComposerQuery(command.Name, query) || MatchesComposerQuery(command.Description, query))
                    .Take(8)
                    .Select(command => ComposerSuggestionViewItem.ForCommand(command, tokenStart, tokenEnd));
                var actionSuggestions = GetRuntimeActionCommandSuggestions(query, tokenStart, tokenEnd);
                SyncComposerSuggestions(controlBuiltinSuggestions.Concat(runtimeCommandSuggestions).Concat(actionSuggestions).Take(10).ToArray());
                return;
            }

            if (token.StartsWith("@", StringComparison.Ordinal) && (_viewModel.ShowAgentMentions || _viewModel.ShowFileMentions))
            {
                var query = token.TrimStart('@').TrimStart('"');
                var agentSuggestions = _viewModel.ShowAgentMentions
                    ? _viewModel.MentionableAgents
                        .Where(agent => MatchesComposerQuery(agent.Name, query) || MatchesComposerQuery(agent.Description, query))
                        .Take(6)
                        .Select(agent => ComposerSuggestionViewItem.ForAgentMention(agent, tokenStart, tokenEnd))
                        .ToArray()
                    : Array.Empty<ComposerSuggestionViewItem>();

                SyncComposerSuggestions(agentSuggestions);
                StartFileMentionSearch(query, tokenStart, tokenEnd);
                return;
            }
        }

        if (text.TrimStart().StartsWith("!", StringComparison.Ordinal) && _viewModel.ShowShellCommands)
        {
            SyncComposerSuggestions([ComposerSuggestionViewItem.ForShellMode()]);
            return;
        }

        ClearComposerSuggestions();
        RefreshComposerCommandHint(text);
    }

    private void StartFileMentionSearch(string query, int tokenStart, int tokenEnd)
    {
        _fileMentionSearchCts?.Cancel();
        if (!_viewModel.ShowFileMentions || _activeSession is not IOpenCodeFileMentionSession fileMentionSession)
        {
            return;
        }

        var generation = ++_fileMentionSearchGeneration;
        var cts = new CancellationTokenSource();
        _fileMentionSearchCts = cts;
        SyncComposerSuggestions(_composerSuggestions
            .Where(suggestion => suggestion.Kind != ComposerSuggestionKind.FileMention && suggestion.Kind != ComposerSuggestionKind.Status)
            .Append(ComposerSuggestionViewItem.ForStatus("Searching files", "File mention results are loading."))
            .ToArray());
        _ = SearchFileMentionsAsync(fileMentionSession, query, tokenStart, tokenEnd, generation, cts.Token);
    }

    private async Task SearchFileMentionsAsync(
        IOpenCodeFileMentionSession fileMentionSession,
        string query,
        int tokenStart,
        int tokenEnd,
        long generation,
        CancellationToken cancellationToken)
    {
        try
        {
            var files = await fileMentionSession.SearchFilesAsync(query, includeDirectories: true, limit: 8, cancellationToken).ConfigureAwait(false);
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (generation != _fileMentionSearchGeneration || cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                var text = _composerTextBox.Text ?? string.Empty;
                if (!TryGetCurrentComposerToken(text, _composerTextBox.CaretIndex, out var currentToken, out var currentStart, out var currentEnd)
                    || currentStart != tokenStart
                    || currentEnd != tokenEnd
                    || !currentToken.StartsWith("@", StringComparison.Ordinal))
                {
                    return;
                }

                var existing = _composerSuggestions
                    .Where(suggestion => suggestion.Kind != ComposerSuggestionKind.FileMention && suggestion.Kind != ComposerSuggestionKind.Status)
                    .ToArray();
                var fileSuggestions = files
                    .Select(file => ComposerSuggestionViewItem.ForFileMention(file, tokenStart, tokenEnd))
                    .ToArray();
                var next = fileSuggestions.Length == 0
                    ? existing.Append(ComposerSuggestionViewItem.ForStatus("No file matches", "Keep typing or choose an agent mention.")).ToArray()
                    : existing.Concat(fileSuggestions).Take(12).ToArray();
                SyncComposerSuggestions(next);
            });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (generation == _fileMentionSearchGeneration)
                {
                    SyncComposerSuggestions(_composerSuggestions
                        .Where(suggestion => suggestion.Kind != ComposerSuggestionKind.FileMention && suggestion.Kind != ComposerSuggestionKind.Status)
                        .Append(ComposerSuggestionViewItem.ForStatus("File search failed", ex.Message))
                        .ToArray());
                }
            });
        }
    }

    private static bool MatchesComposerQuery(string? value, string query)
    {
        return string.IsNullOrWhiteSpace(query)
            || (!string.IsNullOrWhiteSpace(value) && value.Contains(query, StringComparison.OrdinalIgnoreCase));
    }

    private bool ShouldShowSlashCommandSuggestions()
    {
        return _viewModel.ShowSlashCommands || HasEnabledControlBuiltinCommands();
    }

    private bool HasEnabledControlBuiltinCommands()
    {
        return ControlBuiltinCommandDescriptors.Any(descriptor => CanExecuteControlBuiltinCommand(descriptor.Kind));
    }

    private IReadOnlyList<ComposerSuggestionViewItem> GetControlBuiltinCommandSuggestions(string query, int tokenStart, int tokenEnd)
    {
        return ControlBuiltinCommandDescriptors
            .Where(descriptor => CanExecuteControlBuiltinCommand(descriptor.Kind))
            .Where(descriptor => MatchesControlBuiltinCommand(descriptor, query))
            .Select(descriptor => ComposerSuggestionViewItem.ForControlBuiltinCommand(descriptor, tokenStart, tokenEnd))
            .ToArray();
    }

    private IReadOnlyList<ComposerSuggestionViewItem> GetRuntimeActionCommandSuggestions(string query, int tokenStart, int tokenEnd)
    {
        if (!_viewModel.ShowRuntimeActions)
        {
            return Array.Empty<ComposerSuggestionViewItem>();
        }

        return RuntimeActionCommandDescriptors
            .Select(descriptor => (Descriptor: descriptor, Option: FindRuntimeActionOption(descriptor.Kind)))
            .Where(item => item.Option is not null && !item.Option.IsDisabled)
            .Where(item => MatchesRuntimeActionCommand(item.Descriptor, query))
            .Select(item => ComposerSuggestionViewItem.ForRuntimeActionCommand(item.Descriptor, item.Option!, tokenStart, tokenEnd))
            .ToArray();
    }

    private bool TryGetEnabledControlBuiltinCommand(string commandName, out ControlBuiltinCommandDescriptor descriptor)
    {
        descriptor = null!;
        if (!FeatureToggles.ShowSlashCommands)
        {
            return false;
        }

        descriptor = ControlBuiltinCommandDescriptors.FirstOrDefault(item => item.Matches(commandName))!;
        return descriptor is not null && CanExecuteControlBuiltinCommand(descriptor.Kind);
    }

    private bool CanExecuteControlBuiltinCommand(ControlBuiltinCommandKind kind)
    {
        return kind switch
        {
            ControlBuiltinCommandKind.NewConversation => CanExecuteNewConversationCommand(),
            _ => false,
        };
    }

    private bool CanExecuteNewConversationCommand()
    {
        return FeatureToggles.ShowSlashCommands
               && AllowUserInput
               && _viewModel.HasNoPendingInteraction
               && _ownsSession
               && _activeSession is IOpenCodeConversationLifecycleSession
               && RuntimeConfiguration is not null
               && _activeSession.State is OpenCodeSessionState.Ready or OpenCodeSessionState.Faulted;
    }

    private bool TryGetEnabledRuntimeActionCommand(string commandName, out OpenCodeRuntimeActionOption option, out RuntimeActionCommandDescriptor descriptor)
    {
        option = null!;
        descriptor = null!;
        if (!_viewModel.ShowSlashCommands || !_viewModel.ShowRuntimeActions)
        {
            return false;
        }

        descriptor = RuntimeActionCommandDescriptors.FirstOrDefault(item => item.Matches(commandName))!;
        if (descriptor is null)
        {
            return false;
        }

        option = FindRuntimeActionOption(descriptor.Kind)!;
        if (option is null || option.IsDisabled)
        {
            return false;
        }

        return true;
    }

    private bool TryGetEnabledRuntimeCommand(string commandName, out OpenCodeCommandOption command)
    {
        command = null!;
        if (!_viewModel.ShowSlashCommands || _activeSession is not IOpenCodeCommandSession)
        {
            return false;
        }

        command = _viewModel.AvailableCommands.FirstOrDefault(item => string.Equals(item.Name, commandName, StringComparison.OrdinalIgnoreCase))!;
        return command is not null
            && command.Source is not OpenCodeCommandSource.Host and not OpenCodeCommandSource.ControlBuiltin
            && !command.IsDisabled;
    }

    private IReadOnlyList<OpenCodePromptFilePart> BuildComposerCommandFileParts(string text, IReadOnlyList<OpenCodePromptAttachment> attachments)
    {
        var parts = BuildComposerMentionParts(text).OfType<OpenCodePromptFilePart>().ToList();
        foreach (var attachment in attachments)
        {
            parts.Add(new OpenCodePromptFilePart(attachment.Url, attachment.MimeType, attachment.FileName));
        }

        return parts;
    }

    private OpenCodeRuntimeActionOption? FindRuntimeActionOption(OpenCodeRuntimeActionKind kind)
    {
        return _viewModel.RuntimeActions.FirstOrDefault(action => action.Kind == kind);
    }

    private static bool MatchesRuntimeActionCommand(RuntimeActionCommandDescriptor descriptor, string query)
    {
        return MatchesComposerQuery(descriptor.Name, query)
            || MatchesComposerQuery(descriptor.Title, query)
            || MatchesComposerQuery(descriptor.Description, query)
            || descriptor.Aliases.Any(alias => MatchesComposerQuery(alias, query));
    }

    private static bool MatchesControlBuiltinCommand(ControlBuiltinCommandDescriptor descriptor, string query)
    {
        return MatchesComposerQuery(descriptor.Name, query)
            || MatchesComposerQuery(descriptor.Title, query)
            || MatchesComposerQuery(descriptor.Description, query)
            || descriptor.Aliases.Any(alias => MatchesComposerQuery(alias, query));
    }

    private void SyncComposerSuggestions(IReadOnlyList<ComposerSuggestionViewItem> suggestions)
    {
        HideComposerCommandHint();
        _composerSuggestions.Clear();
        _selectedComposerSuggestionIndex = suggestions.Count == 0 ? -1 : Math.Clamp(_selectedComposerSuggestionIndex, 0, suggestions.Count - 1);
        for (var index = 0; index < suggestions.Count; index++)
        {
            _composerSuggestions.Add(suggestions[index].WithSelection(index == _selectedComposerSuggestionIndex));
        }

        SyncComposerSuggestionVisibility();
    }

    private void ClearComposerSuggestions()
    {
        _fileMentionSearchCts?.Cancel();
        _composerSuggestions.Clear();
        _selectedComposerSuggestionIndex = -1;
        SyncComposerSuggestionVisibility();
        HideComposerCommandHint();
    }

    private void SyncComposerSuggestionVisibility()
    {
        _composerSuggestionCard.IsVisible = _composerSuggestions.Count > 0;
    }

    private void RefreshComposerCommandHint(string text)
    {
        if (_composerSuggestions.Count > 0
            || !_viewModel.ShowSlashCommands
            || !TryParseSlashCommandInput(text, out var commandName, out var arguments)
            || string.IsNullOrWhiteSpace(arguments)
            || !TryGetEnabledRuntimeCommand(commandName, out var command))
        {
            HideComposerCommandHint();
            return;
        }

        var metadata = new[]
            {
                command.Description,
                command.Agent is null ? null : $"agent {command.Agent}",
                command.Model is null ? null : $"model {command.Model}",
                command.RunsAsSubtask == true ? "runs as subtask" : null,
                command.Hints.Count == 0 ? null : string.Join(", ", command.Hints),
                command.KeyBinding is null ? null : command.KeyBinding,
            }
            .Where(value => !string.IsNullOrWhiteSpace(value));

        _composerCommandHintShortcut.Text = $"/{command.Name}";
        _composerCommandHintTitle.Text = command.Name;
        _composerCommandHintDescription.Text = string.Join(" - ", metadata.DefaultIfEmpty("Arguments will be sent with this slash command."));
        _composerCommandHintKind.Text = command.Source.ToString();
        _composerCommandHintCard.IsVisible = true;
    }

    private void HideComposerCommandHint()
    {
        _composerCommandHintCard.IsVisible = false;
    }

    private ComposerSuggestionViewItem? MoveComposerSuggestionSelection(int direction)
    {
        if (_composerSuggestions.Count == 0)
        {
            return null;
        }

        var next = _selectedComposerSuggestionIndex < 0
            ? 0
            : (_selectedComposerSuggestionIndex + direction + _composerSuggestions.Count) % _composerSuggestions.Count;
        _selectedComposerSuggestionIndex = next;
        var snapshot = _composerSuggestions.Select((suggestion, index) => suggestion.WithSelection(index == next)).ToArray();
        _composerSuggestions.Clear();
        foreach (var suggestion in snapshot)
        {
            _composerSuggestions.Add(suggestion);
        }

        return _composerSuggestions[next];
    }

    private bool TryGetSelectedComposerSuggestion(out ComposerSuggestionViewItem suggestion)
    {
        var index = _selectedComposerSuggestionIndex < 0 ? 0 : _selectedComposerSuggestionIndex;
        if (index >= 0 && index < _composerSuggestions.Count)
        {
            suggestion = _composerSuggestions[index];
            return true;
        }

        suggestion = null!;
        return false;
    }

    private void OnComposerSuggestionClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { CommandParameter: ComposerSuggestionViewItem suggestion })
        {
            ApplyComposerSuggestion(suggestion);
        }
    }

    private void ApplyComposerSuggestion(ComposerSuggestionViewItem suggestion)
    {
        if (!suggestion.CanApplyFromKeyboard)
        {
            return;
        }

        if (suggestion.Kind == ComposerSuggestionKind.ShellMode)
        {
            _composerTextBox.Focus();
            return;
        }

        if (suggestion.RuntimeAction is not null)
        {
            ClearComposerSuggestions();
            _composerTextBox.Focus();
            RunUiAction(() => ExecuteSelectedRuntimeActionTransactionAsync(suggestion.RuntimeAction.Value));
            return;
        }

        if (suggestion.ControlBuiltin is not null)
        {
            ClearComposerSuggestions();
            _composerTextBox.Focus();
            RunUiAction(() => ExecuteSelectedControlBuiltinCommandTransactionAsync(suggestion.ControlBuiltin.Value));
            return;
        }

        var current = _composerTextBox.Text ?? string.Empty;
        var start = Math.Clamp(suggestion.TokenStart, 0, current.Length);
        var end = Math.Clamp(suggestion.TokenEnd, start, current.Length);
        var next = current.Remove(start, end - start).Insert(start, suggestion.ReplacementText);
        var nextCaret = start + suggestion.ReplacementText.Length;
        _composerTextBox.Text = next;
        _composerTextBox.CaretIndex = nextCaret;
        _composerTextBox.SelectionStart = nextCaret;
        _composerTextBox.SelectionEnd = nextCaret;

        if (suggestion.FileMention is not null)
        {
            _selectedFileMentions[suggestion.MentionValue] = suggestion.FileMention;
            _selectedFileMentions[suggestion.SourceText] = suggestion.FileMention;
        }

        ClearComposerSuggestions();
        _composerTextBox.Focus();
    }

    private async Task ExecuteSelectedRuntimeActionTransactionAsync(OpenCodeRuntimeActionKind action)
    {
        var clearBeforeDispatch = ShouldClearComposerBeforeDispatch(_composerTextBox.Text ?? string.Empty);
        if (clearBeforeDispatch)
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                ClearSubmittedComposerDraft();
                _composerTextBox.Focus();
            });
        }

        await ExecuteRuntimeActionAsync(action).ConfigureAwait(false);
        if (!clearBeforeDispatch)
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                ClearSubmittedComposerDraft();
                _composerTextBox.Focus();
            });
        }
    }

    private async Task ExecuteSelectedControlBuiltinCommandTransactionAsync(ControlBuiltinCommandKind kind)
    {
        await ExecuteControlBuiltinCommandAsync(kind).ConfigureAwait(false);
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            _composerTextBox.Text = string.Empty;
            ClearComposerAttachments();
            ClearComposerSuggestions();
            _composerTextBox.Focus();
        });
    }

    private static bool TryGetCurrentComposerToken(string text, int caretIndex, out string token, out int tokenStart, out int tokenEnd)
    {
        var caret = Math.Clamp(caretIndex, 0, text.Length);
        tokenStart = caret;
        while (tokenStart > 0 && !char.IsWhiteSpace(text[tokenStart - 1]))
        {
            tokenStart--;
        }

        tokenEnd = caret;
        while (tokenEnd < text.Length && !char.IsWhiteSpace(text[tokenEnd]))
        {
            tokenEnd++;
        }

        if (tokenStart == tokenEnd)
        {
            token = string.Empty;
            return false;
        }

        token = text[tokenStart..tokenEnd];
        return true;
    }

    private IReadOnlyList<OpenCodePromptPart> BuildComposerMentionParts(string text)
    {
        var parts = new List<OpenCodePromptPart>();
        var textStart = 0;
        var index = 0;
        while (index < text.Length)
        {
            if (text[index] != '@' || !TryReadMentionToken(text, index, out var sourceText, out var value, out var end))
            {
                index++;
                continue;
            }

            var mentionPart = CreateMentionPart(sourceText, value, index, end);
            if (mentionPart is null)
            {
                index = end;
                continue;
            }

            if (index > textStart)
            {
                parts.Add(new OpenCodePromptTextPart(text[textStart..index]));
            }

            parts.Add(mentionPart);
            index = end;
            textStart = end;
        }

        if (parts.Count == 0)
        {
            return Array.Empty<OpenCodePromptPart>();
        }

        if (textStart < text.Length)
        {
            parts.Add(new OpenCodePromptTextPart(text[textStart..]));
        }

        return parts;
    }

    private OpenCodePromptPart? CreateMentionPart(string sourceText, string value, int start, int end)
    {
        var agent = _viewModel.MentionableAgents.FirstOrDefault(item => string.Equals(item.Name, value, StringComparison.OrdinalIgnoreCase));
        if (agent is not null)
        {
            return new OpenCodePromptAgentMentionPart(agent.Name, sourceText, start, end);
        }

        if (_selectedFileMentions.TryGetValue(value, out var fileMention)
            || _selectedFileMentions.TryGetValue(sourceText, out fileMention))
        {
            return CreateFilePromptPart(fileMention, sourceText);
        }

        return null;
    }

    private static bool TryReadMentionToken(string text, int start, out string sourceText, out string value, out int end)
    {
        if (start + 1 >= text.Length)
        {
            sourceText = string.Empty;
            value = string.Empty;
            end = start + 1;
            return false;
        }

        if (text[start + 1] == '"')
        {
            var close = text.IndexOf('"', start + 2);
            if (close < 0)
            {
                sourceText = string.Empty;
                value = string.Empty;
                end = text.Length;
                return false;
            }

            end = close + 1;
            sourceText = text[start..end];
            value = text[(start + 2)..close];
            return !string.IsNullOrWhiteSpace(value);
        }

        end = start + 1;
        while (end < text.Length && !char.IsWhiteSpace(text[end]))
        {
            end++;
        }

        sourceText = text[start..end];
        value = text[(start + 1)..end];
        return !string.IsNullOrWhiteSpace(value);
    }

    private static OpenCodePromptFilePart CreateFilePromptPart(OpenCodeFileMentionOption fileMention, string sourceText)
    {
        var fileName = Path.GetFileName(fileMention.Path);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = fileMention.Display;
        }

        return new OpenCodePromptFilePart(CreateFileMentionUrl(fileMention.Path), fileMention.IsDirectory ? "application/x-directory" : GuessMimeType(fileName), fileName)
        {
            SourceText = sourceText,
            SourcePath = fileMention.Path,
        };
    }

    private static string CreateFileMentionUrl(string path)
    {
        if (Uri.TryCreate(path, UriKind.Absolute, out var absolute) && !string.IsNullOrWhiteSpace(absolute.Scheme))
        {
            return absolute.AbsoluteUri;
        }

        return $"file:///{path.Replace('\\', '/').TrimStart('/')}";
    }

    private static bool TryParseSlashCommandInput(string text, out string commandName, out string arguments)
    {
        var trimmed = text.TrimStart();
        if (!trimmed.StartsWith("/", StringComparison.Ordinal) || trimmed.Length == 1)
        {
            commandName = string.Empty;
            arguments = string.Empty;
            return false;
        }

        var body = trimmed[1..].TrimStart();
        var separator = body.IndexOfAny([' ', '\t', '\r', '\n']);
        commandName = separator < 0 ? body : body[..separator];
        arguments = separator < 0 ? string.Empty : body[(separator + 1)..];
        return !string.IsNullOrWhiteSpace(commandName);
    }

    private static bool TryParseShellCommandInput(string text, out string command)
    {
        var trimmed = text.TrimStart();
        if (!trimmed.StartsWith("!", StringComparison.Ordinal) || trimmed.Length == 1)
        {
            command = string.Empty;
            return false;
        }

        command = trimmed[1..].TrimStart();
        return !string.IsNullOrWhiteSpace(command);
    }

    private void OnComposerPastingFromClipboard(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        RunUiAction(PasteComposerClipboardAsync);
    }

    private void OnComposerDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = e.DataTransfer.Contains(DataFormat.File)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnComposerDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true;
        RunUiAction(() => AddDataTransferAttachmentsAsync(e.DataTransfer));
    }

    private async Task PasteComposerClipboardAsync()
    {
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null)
        {
            return;
        }

        var attachments = await ReadClipboardAttachmentsAsync(clipboard).ConfigureAwait(false);
        if (attachments.Count > 0)
        {
            await Dispatcher.UIThread.InvokeAsync(() => AddComposerAttachments(attachments));
            return;
        }

        var text = await clipboard.TryGetTextAsync().ConfigureAwait(false);
        if (!string.IsNullOrEmpty(text))
        {
            await Dispatcher.UIThread.InvokeAsync(() => ReplaceComposerSelection(text));
        }
    }

    private async Task AddDataTransferAttachmentsAsync(IDataTransfer data)
    {
        var items = data.TryGetFiles();
        if (items is null)
        {
            return;
        }

        var attachments = new List<OpenCodePromptAttachment>();
        foreach (var item in items)
        {
            using (item)
            {
                var attachment = await TryCreateAttachmentFromStorageItemAsync(item).ConfigureAwait(false);
                if (attachment is not null)
                {
                    attachments.Add(attachment);
                }
            }
        }

        if (attachments.Count > 0)
        {
            await Dispatcher.UIThread.InvokeAsync(() => AddComposerAttachments(attachments));
        }
    }

    private static async Task<IReadOnlyList<OpenCodePromptAttachment>> ReadClipboardAttachmentsAsync(IClipboard clipboard)
    {
        var attachments = new List<OpenCodePromptAttachment>();
        var files = await clipboard.TryGetFilesAsync().ConfigureAwait(false);
        if (files is not null)
        {
            foreach (var item in files)
            {
                using (item)
                {
                    var attachment = await TryCreateAttachmentFromStorageItemAsync(item).ConfigureAwait(false);
                    if (attachment is not null)
                    {
                        attachments.Add(attachment);
                    }
                }
            }
        }

        if (attachments.Count > 0)
        {
            return attachments;
        }

        var bitmap = await clipboard.TryGetBitmapAsync().ConfigureAwait(false);
        if (bitmap is not null)
        {
            using (bitmap)
            {
                attachments.Add(CreateBitmapAttachment(bitmap));
            }
        }

        return attachments;
    }

    private static async Task<OpenCodePromptAttachment?> TryCreateAttachmentFromStorageItemAsync(IStorageItem item)
    {
        var name = string.IsNullOrWhiteSpace(item.Name) ? "attachment" : item.Name;
        var mimeType = item is IStorageFolder ? "application/x-directory" : GuessMimeType(name);

        if (item.Path is { Scheme: var scheme } path && string.Equals(scheme, Uri.UriSchemeFile, StringComparison.OrdinalIgnoreCase))
        {
            return new OpenCodePromptAttachment(path.AbsoluteUri, mimeType, name);
        }

        if (item is not IStorageFile file)
        {
            return null;
        }

        await using var stream = await file.OpenReadAsync().ConfigureAwait(false);
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer).ConfigureAwait(false);
        return new OpenCodePromptAttachment(
            $"data:{mimeType};base64,{Convert.ToBase64String(buffer.ToArray())}",
            mimeType,
            name);
    }

    private static OpenCodePromptAttachment CreateBitmapAttachment(Bitmap bitmap)
    {
        using var stream = new MemoryStream();
        bitmap.Save(stream);
        return new OpenCodePromptAttachment(
            $"data:image/png;base64,{Convert.ToBase64String(stream.ToArray())}",
            "image/png",
            "clipboard.png");
    }

    private void AddComposerAttachments(IEnumerable<OpenCodePromptAttachment> attachments)
    {
        foreach (var attachment in attachments)
        {
            _composerAttachments.Add(new ComposerAttachmentViewItem(attachment));
        }

        SyncComposerAttachmentVisibility();
    }

    private void ClearComposerAttachments()
    {
        _composerAttachments.Clear();
        SyncComposerAttachmentVisibility();
    }

    private void SyncComposerAttachmentVisibility()
    {
        _composerAttachmentItems.IsVisible = _composerAttachments.Count > 0 && _viewModel.HasNoPendingInteraction;
    }

    private void OnRemoveComposerAttachmentClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { CommandParameter: ComposerAttachmentViewItem item })
        {
            _composerAttachments.Remove(item);
            SyncComposerAttachmentVisibility();
        }
    }

    private void ReplaceComposerSelection(string text)
    {
        var current = _composerTextBox.Text ?? string.Empty;
        var selectionStart = Math.Clamp(Math.Min(_composerTextBox.SelectionStart, _composerTextBox.SelectionEnd), 0, current.Length);
        var selectionEnd = Math.Clamp(Math.Max(_composerTextBox.SelectionStart, _composerTextBox.SelectionEnd), 0, current.Length);
        var next = current.Remove(selectionStart, selectionEnd - selectionStart).Insert(selectionStart, text);
        var nextCaret = selectionStart + text.Length;

        _composerTextBox.Text = next;
        _composerTextBox.CaretIndex = nextCaret;
        _composerTextBox.SelectionStart = nextCaret;
        _composerTextBox.SelectionEnd = nextCaret;
    }

    private static string GuessMimeType(string fileName)
    {
        return Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            ".bmp" => "image/bmp",
            ".svg" => "image/svg+xml",
            ".pdf" => "application/pdf",
            ".txt" or ".md" or ".markdown" or ".cs" or ".csproj" or ".sln" or ".json" or ".xml" or ".xaml" or ".axaml" or ".yaml" or ".yml" or ".js" or ".jsx" or ".ts" or ".tsx" or ".css" or ".html" or ".htm" or ".py" or ".ps1" or ".sh" or ".sql" or ".log" => "text/plain",
            _ => "application/octet-stream",
        };
    }

    private IOpenCodeSession EnsureSession()
    {
        if (_activeSession is null)
        {
            throw new InvalidOperationException("There is no active session bound to the control.");
        }

        return _activeSession;
    }

    private static bool TryCreateExternalRequest(object? parameter, out OpenCodeExternalOpenRequest request, out string? messageId)
    {
        switch (parameter)
        {
            case OpenCodeExternalTargetViewItem target:
                request = new OpenCodeExternalOpenRequest(target.Kind, target.Target, target.DisplayName)
                {
                    MessageId = target.MessageId,
                    MessagePartId = target.MessagePartId,
                    ToolCallId = target.ToolCallId,
                    SourceSurface = target.SourceSurface,
                    DisplayContext = target.DisplayContext,
                };
                messageId = target.MessageId;
                return true;
            case string rawTarget when !string.IsNullOrWhiteSpace(rawTarget):
                request = new OpenCodeExternalOpenRequest(
                    Uri.TryCreate(rawTarget, UriKind.Absolute, out var uri) && IsHttpOrHttps(uri)
                        ? OpenCodeExternalOpenKind.Url
                        : OpenCodeExternalOpenKind.File,
                    rawTarget,
                    rawTarget)
                {
                    SourceSurface = "RawTarget",
                    DisplayContext = rawTarget,
                };
                messageId = null;
                return true;
            default:
                request = default!;
                messageId = null;
                return false;
        }
    }

    private static bool IsHttpOrHttps(Uri uri)
    {
        return string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
               || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
    }

    private enum ComposerSuggestionKind
    {
        Command,
        ControlBuiltinCommand,
        RuntimeActionCommand,
        AgentMention,
        FileMention,
        ShellMode,
        Status,
    }

    private enum ControlBuiltinCommandKind
    {
        NewConversation,
    }

    private enum CommandPaletteActionKind
    {
        FocusComposer,
        Cancel,
        Retry,
        RuntimeAction,
    }

    private sealed class CommandPaletteItemViewItem
    {
        private CommandPaletteItemViewItem(
            CommandPaletteActionKind actionKind,
            string title,
            string description,
            string kindText,
            string shortcut,
            bool isEnabled,
            OpenCodeRuntimeActionKind? runtimeAction = null)
        {
            ActionKind = actionKind;
            Title = title;
            Description = description;
            KindText = kindText;
            Shortcut = shortcut;
            IsEnabled = isEnabled;
            RuntimeAction = runtimeAction;
        }

        public CommandPaletteActionKind ActionKind { get; }

        public string Title { get; }

        public string Description { get; }

        public string KindText { get; }

        public string Shortcut { get; }

        public bool IsEnabled { get; }

        public OpenCodeRuntimeActionKind? RuntimeAction { get; }

        public string AutomationName => IsEnabled ? $"Command palette item {Title}" : $"Disabled command palette item {Title}";

        public static CommandPaletteItemViewItem ForControlAction(CommandPaletteActionKind actionKind, string title, string description, string shortcut, bool isEnabled = true)
        {
            return new CommandPaletteItemViewItem(actionKind, title, description, "Control", shortcut, isEnabled);
        }

        public static CommandPaletteItemViewItem ForRuntimeAction(RuntimeActionCommandDescriptor descriptor, OpenCodeRuntimeActionOption option)
        {
            var description = option.IsDisabled
                ? option.DisabledReason ?? "This runtime action is disabled for the active session."
                : string.IsNullOrWhiteSpace(option.Description) ? descriptor.Description : option.Description;
            return new CommandPaletteItemViewItem(
                CommandPaletteActionKind.RuntimeAction,
                descriptor.Title,
                description,
                "RuntimeAction",
                $"/{descriptor.Name}",
                !option.IsDisabled,
                descriptor.Kind);
        }
    }

    private readonly record struct PromptHistoryEntry(string Text);

    private sealed record RuntimeActionCommandDescriptor(
        OpenCodeRuntimeActionKind Kind,
        string Name,
        string Title,
        string Description,
        IReadOnlyList<string>? CommandAliases = null)
    {
        public IReadOnlyList<string> Aliases { get; } = CommandAliases ?? Array.Empty<string>();

        public bool Matches(string name)
        {
            return string.Equals(Name, name, StringComparison.OrdinalIgnoreCase)
                || Aliases.Any(alias => string.Equals(alias, name, StringComparison.OrdinalIgnoreCase));
        }
    }

    private sealed record ControlBuiltinCommandDescriptor(
        ControlBuiltinCommandKind Kind,
        string Name,
        string Title,
        string Description,
        IReadOnlyList<string>? CommandAliases = null)
    {
        public IReadOnlyList<string> Aliases { get; } = CommandAliases ?? Array.Empty<string>();

        public bool Matches(string name)
        {
            return string.Equals(Name, name, StringComparison.OrdinalIgnoreCase)
                || Aliases.Any(alias => string.Equals(alias, name, StringComparison.OrdinalIgnoreCase));
        }
    }

    private sealed class ComposerSuggestionViewItem
    {
        private ComposerSuggestionViewItem(
            ComposerSuggestionKind kind,
            string shortcut,
            string title,
            string description,
            string kindText,
            string replacementText,
            string sourceText,
            string mentionValue,
            int tokenStart,
            int tokenEnd,
            OpenCodeRuntimeActionKind? runtimeAction = null,
            ControlBuiltinCommandKind? controlBuiltin = null,
            OpenCodeFileMentionOption? fileMention = null)
        {
            Kind = kind;
            Shortcut = shortcut;
            Title = title;
            Description = description;
            KindText = kindText;
            ReplacementText = replacementText;
            SourceText = sourceText;
            MentionValue = mentionValue;
            TokenStart = tokenStart;
            TokenEnd = tokenEnd;
            RuntimeAction = runtimeAction;
            ControlBuiltin = controlBuiltin;
            FileMention = fileMention;
        }

        public ComposerSuggestionKind Kind { get; }

        public string Shortcut { get; }

        public string Title { get; }

        public string Description { get; }

        public string KindText { get; }

        public string ReplacementText { get; }

        public string SourceText { get; }

        public string MentionValue { get; }

        public int TokenStart { get; }

        public int TokenEnd { get; }

        public OpenCodeRuntimeActionKind? RuntimeAction { get; }

        public ControlBuiltinCommandKind? ControlBuiltin { get; }

        public OpenCodeFileMentionOption? FileMention { get; }

        public bool IsSelected { get; private init; }

        public bool CanApplyFromKeyboard => Kind is ComposerSuggestionKind.Command or ComposerSuggestionKind.ControlBuiltinCommand or ComposerSuggestionKind.RuntimeActionCommand or ComposerSuggestionKind.AgentMention or ComposerSuggestionKind.FileMention;

        public string AutomationName => IsSelected
            ? $"Selected composer suggestion {Title}"
            : $"Composer suggestion {Title}";

        public string MetadataText => Description;

        public ComposerSuggestionViewItem WithSelection(bool isSelected)
        {
            return new ComposerSuggestionViewItem(
                Kind,
                Shortcut,
                Title,
                Description,
                KindText,
                ReplacementText,
                SourceText,
                MentionValue,
                TokenStart,
                TokenEnd,
                RuntimeAction,
                ControlBuiltin,
                FileMention)
            {
                IsSelected = isSelected,
            };
        }

        public static ComposerSuggestionViewItem ForControlBuiltinCommand(ControlBuiltinCommandDescriptor descriptor, int tokenStart, int tokenEnd)
        {
            var aliases = descriptor.Aliases.Count == 0
                ? null
                : $"aliases {string.Join(", ", descriptor.Aliases.Select(alias => $"/{alias}"))}";
            var metadata = new[]
                {
                    descriptor.Description,
                    aliases,
                }
                .Where(value => !string.IsNullOrWhiteSpace(value));
            return new ComposerSuggestionViewItem(
                ComposerSuggestionKind.ControlBuiltinCommand,
                $"/{descriptor.Name}",
                descriptor.Title,
                string.Join(" - ", metadata.DefaultIfEmpty("Run control command")),
                "ControlBuiltin",
                string.Empty,
                $"/{descriptor.Name}",
                descriptor.Name,
                tokenStart,
                tokenEnd,
                controlBuiltin: descriptor.Kind);
        }

        public static ComposerSuggestionViewItem ForCommand(OpenCodeCommandOption command, int tokenStart, int tokenEnd)
        {
            var replacement = $"/{command.Name} ";
            var metadata = new[]
                {
                    command.Description,
                    command.Agent is null ? null : $"agent {command.Agent}",
                    command.Model is null ? null : $"model {command.Model}",
                    command.RunsAsSubtask == true ? "runs as subtask" : null,
                    command.Hints.Count == 0 ? null : string.Join(", ", command.Hints),
                    command.DisabledReason,
                }
                .Where(value => !string.IsNullOrWhiteSpace(value));
            return new ComposerSuggestionViewItem(
                ComposerSuggestionKind.Command,
                $"/{command.Name}",
                command.Name,
                string.Join(" - ", metadata.DefaultIfEmpty("Run slash command")),
                command.Source.ToString(),
                replacement,
                replacement.TrimEnd(),
                command.Name,
                tokenStart,
                tokenEnd);
        }

        public static ComposerSuggestionViewItem ForRuntimeActionCommand(RuntimeActionCommandDescriptor descriptor, OpenCodeRuntimeActionOption option, int tokenStart, int tokenEnd)
        {
            var aliases = descriptor.Aliases.Count == 0
                ? null
                : $"aliases {string.Join(", ", descriptor.Aliases.Select(alias => $"/{alias}"))}";
            var policy = option.RequiresHostPolicy ? "host policy" : null;
            var metadata = new[]
                {
                    option.Description,
                    descriptor.Description,
                    aliases,
                    policy,
                    option.DisabledReason,
                }
                .Where(value => !string.IsNullOrWhiteSpace(value));
            return new ComposerSuggestionViewItem(
                ComposerSuggestionKind.RuntimeActionCommand,
                $"/{descriptor.Name}",
                descriptor.Title,
                string.Join(" - ", metadata.DefaultIfEmpty("Run session action")),
                "ControlBuiltin",
                string.Empty,
                $"/{descriptor.Name}",
                descriptor.Name,
                tokenStart,
                tokenEnd,
                descriptor.Kind);
        }

        public static ComposerSuggestionViewItem ForAgentMention(OpenCodeAgentOption agent, int tokenStart, int tokenEnd)
        {
            var replacement = $"@{agent.Name} ";
            return new ComposerSuggestionViewItem(
                ComposerSuggestionKind.AgentMention,
                $"@{agent.Name}",
                agent.Name,
                string.IsNullOrWhiteSpace(agent.Description) ? "Mention subagent" : agent.Description,
                "Agent",
                replacement,
                replacement.TrimEnd(),
                agent.Name,
                tokenStart,
                tokenEnd);
        }

        public static ComposerSuggestionViewItem ForFileMention(OpenCodeFileMentionOption file, int tokenStart, int tokenEnd)
        {
            var mentionValue = string.IsNullOrWhiteSpace(file.Display) ? file.Path : file.Display;
            var sourceText = mentionValue.Any(char.IsWhiteSpace)
                ? $"@\"{mentionValue}\""
                : $"@{mentionValue}";
            return new ComposerSuggestionViewItem(
                ComposerSuggestionKind.FileMention,
                "@file",
                mentionValue,
                file.Path,
                file.IsDirectory ? "Folder" : "File",
                $"{sourceText} ",
                sourceText,
                mentionValue,
                tokenStart,
                tokenEnd,
                fileMention: file);
        }

        public static ComposerSuggestionViewItem ForShellMode()
        {
            return new ComposerSuggestionViewItem(
                ComposerSuggestionKind.ShellMode,
                "!",
                "One-shot shell command",
                "Enter sends the command to the runtime shell seam; this is not an embedded terminal.",
                "Shell",
                string.Empty,
                string.Empty,
                string.Empty,
                0,
                0);
        }

        public static ComposerSuggestionViewItem ForStatus(string title, string description)
        {
            return new ComposerSuggestionViewItem(
                ComposerSuggestionKind.Status,
                string.Empty,
                title,
                description,
                "Status",
                string.Empty,
                string.Empty,
                string.Empty,
                0,
                0);
        }
    }

    private sealed class ComposerAttachmentViewItem
    {
        public ComposerAttachmentViewItem(OpenCodePromptAttachment attachment)
        {
            Attachment = attachment;
            DisplayName = string.IsNullOrWhiteSpace(attachment.FileName) ? "attachment" : attachment.FileName;
            Kind = attachment.MimeType switch
            {
                "application/x-directory" => "Folder",
                var mime when mime.StartsWith("image/", StringComparison.OrdinalIgnoreCase) => "Image",
                _ => "File",
            };
        }

        public OpenCodePromptAttachment Attachment { get; }

        public string DisplayName { get; }

        public string Kind { get; }
    }

    public sealed class OpenCodeSessionStateChangedEventArgs : EventArgs
    {
        public OpenCodeSessionStateChangedEventArgs(OpenCodeSessionState state, string statusText)
        {
            State = state;
            StatusText = statusText;
        }

        public OpenCodeSessionState State { get; }

        public string StatusText { get; }
    }

    public sealed class OpenCodeMessageInvokedEventArgs : EventArgs
    {
        public OpenCodeMessageInvokedEventArgs(string messageId, string action)
        {
            MessageId = messageId;
            Action = action;
        }

        public string MessageId { get; }

        public string Action { get; }
    }

    public sealed class OpenCodeApprovalRequestedEventArgs : EventArgs
    {
        public OpenCodeApprovalRequestedEventArgs(OpenCodeApprovalRequest? approval, OpenCodeQuestionRequest? question, bool handledByHostBridge = false)
        {
            Approval = approval;
            Question = question;
            HandledByHostBridge = handledByHostBridge;
        }

        public OpenCodeApprovalRequest? Approval { get; }

        public OpenCodeQuestionRequest? Question { get; }

        public bool HandledByHostBridge { get; }
    }

    public sealed class OpenCodeExternalOpenRequestedEventArgs : EventArgs
    {
        public OpenCodeExternalOpenRequestedEventArgs(OpenCodeExternalOpenRequest request, bool handledByHostBridge = false)
        {
            Request = request;
            HandledByHostBridge = handledByHostBridge;
        }

        public OpenCodeExternalOpenRequest Request { get; }

        public bool HandledByHostBridge { get; }
    }

    public sealed class OpenCodeSessionNavigationRequestedEventArgs : EventArgs
    {
        public OpenCodeSessionNavigationRequestedEventArgs(OpenCodeSessionNavigationRequest request)
        {
            Request = request;
        }

        public OpenCodeSessionNavigationRequest Request { get; }
    }

    public sealed class OpenCodeErrorRaisedEventArgs : EventArgs
    {
        public OpenCodeErrorRaisedEventArgs(string message)
        {
            Message = message;
        }

        public string Message { get; }
    }

#pragma warning disable CS0067
    private sealed class EmptySession : IOpenCodeSession
    {
        public string SessionId => string.Empty;
        public string? Title => null;
        public OpenCodeSessionState State => OpenCodeSessionState.Uninitialized;
        public string StatusText => "Not started";
        public bool IsBusy => false;
        public bool CanCancel => false;
        public string? LastError => null;
        public IReadOnlyList<OpenCodeMessage> Messages => Array.Empty<OpenCodeMessage>();
        public IReadOnlyList<OpenCodeToolActivity> ToolActivities => Array.Empty<OpenCodeToolActivity>();
        public OpenCodeApprovalRequest? PendingApproval => null;
        public OpenCodeQuestionRequest? PendingQuestion => null;
        public OpenCodeSessionCapabilities Capabilities => OpenCodeSessionCapabilities.Empty;
        public event EventHandler<OpenCodeSessionChangedEventArgs>? Changed;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SubmitAsync(string text, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CancelAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RetryLastTurnAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SetModelAsync(OpenCodeModelSelection selection, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RespondToApprovalAsync(OpenCodeApprovalDecision decision, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RespondToQuestionAsync(OpenCodeQuestionResponse response, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RejectQuestionAsync(string requestId, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
#pragma warning restore CS0067

#if DEBUG
    private sealed class ShutdownTimingLog
    {
        private readonly Stopwatch _total = Stopwatch.StartNew();
        private readonly Stopwatch _stage = Stopwatch.StartNew();
        private readonly List<string> _segments = new();

        public void Mark(string name)
        {
            _segments.Add($"{name}={_stage.Elapsed.TotalMilliseconds:0.###}ms");
            _stage.Restart();
        }

        public void Complete()
        {
            _total.Stop();
            Debug.WriteLine($"OpenCodeControl.ShutdownAsync timings: {string.Join(", ", _segments)}, total={_total.Elapsed.TotalMilliseconds:0.###}ms");
        }

        public void Fail(Exception exception)
        {
            _total.Stop();
            Debug.WriteLine($"OpenCodeControl.ShutdownAsync failed after {_total.Elapsed.TotalMilliseconds:0.###}ms: {exception.GetType().Name}: {exception.Message}; completed segments: {string.Join(", ", _segments)}");
        }
    }
#endif

    private readonly record struct TranscriptViewportAnchor(string MessageId, double Y);
}

public sealed class MessageActionVisibilityConverter : Avalonia.Data.Converters.IValueConverter
{
    public static MessageActionVisibilityConverter Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is OpenCodeMessageViewItem message
            && (message.CanCopyInFooter || message.CanRetry || message.CanOpenExternal);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

public sealed class MessageFooterVisibilityConverter : Avalonia.Data.Converters.IValueConverter
{
    public static MessageFooterVisibilityConverter Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is OpenCodeMessageViewItem message
            && (message.HasDiagnostics || message.CanCopyInFooter || message.CanRetry || message.CanOpenExternal);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

public sealed class MessageFooterAlignmentGrid : Grid
{
    private const double WidthChangeTolerance = 0.5;
    private double _contentAlignedWidth = double.NaN;
    private string? _contentAlignedMessageId;

    protected override Size MeasureOverride(Size availableSize)
    {
        var desired = base.MeasureOverride(availableSize);
        var alignedWidth = ResolveContentAlignedWidth() ?? GetCachedContentAlignedWidth();
        if (alignedWidth is null)
        {
            return desired;
        }

        var width = Math.Max(desired.Width, alignedWidth.Value);
        if (!double.IsInfinity(availableSize.Width))
        {
            width = Math.Min(width, availableSize.Width);
        }

        return new Size(width, desired.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var arranged = base.ArrangeOverride(finalSize);
        var alignedWidth = ResolveContentAlignedWidth();
        if (alignedWidth is not null && !AreClose(alignedWidth.Value, _contentAlignedWidth))
        {
            _contentAlignedWidth = alignedWidth.Value;
            InvalidateMeasure();
        }

        return arranged;
    }

    private double? GetCachedContentAlignedWidth()
    {
        return double.IsNaN(_contentAlignedWidth) ? null : _contentAlignedWidth;
    }

    private double? ResolveContentAlignedWidth()
    {
        var message = ResolveMessage();
        if (message is null)
        {
            return null;
        }

        var group = this.GetVisualAncestors()
            .OfType<Grid>()
            .FirstOrDefault(grid => grid.Name == "TranscriptMessageGroup" && ReferenceEquals(grid.DataContext, message));
        if (group is null)
        {
            return null;
        }

        var footerOrigin = this.TranslatePoint(new Point(0, 0), group);
        if (footerOrigin is null)
        {
            return null;
        }

        var maxContentRight = 0d;
        foreach (var target in group.GetVisualDescendants().OfType<Control>())
        {
            if (!IsMessageContentTarget(target, message.Id))
            {
                continue;
            }

            var targetOrigin = target.TranslatePoint(new Point(0, 0), group);
            if (targetOrigin is null)
            {
                continue;
            }

            maxContentRight = Math.Max(maxContentRight, targetOrigin.Value.X + target.Bounds.Width);
        }

        var width = maxContentRight - footerOrigin.Value.X;
        return width > 0 ? width : null;
    }

    private OpenCodeMessageViewItem? ResolveMessage()
    {
        if (DataContext is not OpenCodeMessageViewItem message)
        {
            _contentAlignedMessageId = null;
            _contentAlignedWidth = double.NaN;
            return null;
        }

        if (!string.Equals(_contentAlignedMessageId, message.Id, StringComparison.Ordinal))
        {
            _contentAlignedMessageId = message.Id;
            _contentAlignedWidth = double.NaN;
        }

        return message;
    }

    private static bool IsMessageContentTarget(Control target, string messageId)
    {
        return target.IsVisible
               && target.DataContext is OpenCodeTranscriptBlockViewItem block
               && string.Equals(block.MessageId, messageId, StringComparison.Ordinal)
               && IsContentTargetName(target.Name);
    }

    private static bool IsContentTargetName(string? name)
    {
        return name is "TranscriptTextBlock"
            or "WorkingDetailToggleButton"
            or "CompactionSummaryToggleButton"
            or "ToolDetailToggleButton"
            or "ToolDetailBubble"
            or "CompactionMarkerBlock"
            or "ChildSessionBlock"
            or "FilePartBlock";
    }

    private static bool AreClose(double left, double right)
    {
        return Math.Abs(left - right) <= WidthChangeTolerance;
    }
}

public sealed class TranscriptBlockKindVisibilityConverter : Avalonia.Data.Converters.IValueConverter
{
    public static TranscriptBlockKindVisibilityConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is not null
               && parameter is not null
               && string.Equals(value.ToString(), parameter.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

public sealed class MessageHorizontalAlignmentConverter : Avalonia.Data.Converters.IValueConverter
{
    public static MessageHorizontalAlignmentConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return IsUserRole(value) ? HorizontalAlignment.Right : HorizontalAlignment.Left;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }

    internal static bool IsUserRole(object? value)
    {
        return value is string role && string.Equals(role, nameof(OpenCodeMessageRole.User), StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsToolRole(object? value)
    {
        return value is string role && string.Equals(role, "Tool", StringComparison.OrdinalIgnoreCase);
    }
}

public sealed class MessageActionAlignmentConverter : Avalonia.Data.Converters.IValueConverter
{
    public static MessageActionAlignmentConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return MessageHorizontalAlignmentConverter.IsUserRole(value) ? HorizontalAlignment.Right : HorizontalAlignment.Left;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

public sealed class MessageMaxWidthConverter : Avalonia.Data.Converters.IValueConverter
{
    public static MessageMaxWidthConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return MessageHorizontalAlignmentConverter.IsUserRole(value) ? 720d : 920d;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

public sealed class MessageBubbleBackgroundConverter : Avalonia.Data.Converters.IValueConverter
{
    public static MessageBubbleBackgroundConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (MessageHorizontalAlignmentConverter.IsUserRole(value))
        {
            return Brush.Parse("#252B35");
        }

        return MessageHorizontalAlignmentConverter.IsToolRole(value)
            ? Brush.Parse("#17202A")
            : Brush.Parse("#1A1F27");
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

public sealed class MessageBubbleBorderBrushConverter : Avalonia.Data.Converters.IValueConverter
{
    public static MessageBubbleBorderBrushConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (MessageHorizontalAlignmentConverter.IsUserRole(value))
        {
            return Brush.Parse("#3A4656");
        }

        return MessageHorizontalAlignmentConverter.IsToolRole(value)
            ? Brush.Parse("#2F4053")
            : Brush.Parse("#293240");
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

public sealed class MessageRoleForegroundConverter : Avalonia.Data.Converters.IValueConverter
{
    public static MessageRoleForegroundConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (MessageHorizontalAlignmentConverter.IsUserRole(value))
        {
            return Brush.Parse("#7AA2F7");
        }

        if (MessageHorizontalAlignmentConverter.IsToolRole(value))
        {
            return Brush.Parse("#7DD3FC");
        }

        return value is string role && string.Equals(role, nameof(OpenCodeMessageRole.Assistant), StringComparison.OrdinalIgnoreCase)
            ? Brush.Parse("#8FD694")
            : Brush.Parse("#B9C4D2");
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

public sealed class PositiveCountVisibilityConverter : Avalonia.Data.Converters.IValueConverter
{
    public static PositiveCountVisibilityConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is int count && count > 0;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

public sealed class SyntaxTokenForegroundConverter : Avalonia.Data.Converters.IValueConverter
{
    public static SyntaxTokenForegroundConverter Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value switch
        {
            OpenCodeSyntaxTokenKind.Keyword => Brush.Parse("#8AA4FF"),
            OpenCodeSyntaxTokenKind.String => Brush.Parse("#A7D59C"),
            OpenCodeSyntaxTokenKind.Comment => Brush.Parse("#7A8A99"),
            OpenCodeSyntaxTokenKind.Number => Brush.Parse("#F0C674"),
            OpenCodeSyntaxTokenKind.Type => Brush.Parse("#F7A072"),
            OpenCodeSyntaxTokenKind.Tag => Brush.Parse("#F28482"),
            OpenCodeSyntaxTokenKind.Attribute => Brush.Parse("#84D2F6"),
            OpenCodeSyntaxTokenKind.Operator => Brush.Parse("#D0D7DE"),
            OpenCodeSyntaxTokenKind.Punctuation => Brush.Parse("#9AA5B1"),
            _ => Brush.Parse("#E6EDF3"),
        };
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
