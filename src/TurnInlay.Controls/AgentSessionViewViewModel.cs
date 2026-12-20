using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using TurnInlay.Core;
using TurnInlay.Runtime;
using static TurnInlay.Controls.TurnInlayTranscriptProjection;

namespace TurnInlay.Controls;

[Flags]
internal enum AgentSessionViewSyncScope
{
    None = 0,
    State = 1,
    Error = 2,
    Transcript = 4,
    ToolActivity = 8,
    Approval = 16,
    Question = 32,
    Capabilities = 64,
    Title = 128,
    TaskProgress = 256,
    All = State | Error | Transcript | ToolActivity | Approval | Question | Capabilities | Title | TaskProgress,
}

internal enum TurnInlayPendingInteractionKind
{
    Approval,
    Question,
}

internal readonly record struct TurnInlayPendingInteractionIdentity(
    TurnInlayPendingInteractionKind Kind,
    string SessionId,
    string RequestId);

internal readonly record struct TurnInlayActionablePendingSnapshot(
    TurnInlayApprovalRequest? Approval,
    TurnInlayQuestionRequest? Question)
{
    public IReadOnlyList<TurnInlayPendingInteractionIdentity> Identities
    {
        get
        {
            var identities = new List<TurnInlayPendingInteractionIdentity>(2);
            if (Approval is not null)
            {
                identities.Add(AgentSessionViewSubmissionRules.CreatePendingIdentity(Approval));
            }

            if (Question is not null)
            {
                identities.Add(AgentSessionViewSubmissionRules.CreatePendingIdentity(Question));
            }

            return identities;
        }
    }
}

internal static class AgentSessionViewSubmissionRules
{
    public static bool CanSubmitPrompt(TurnInlaySessionState state)
    {
        return state == TurnInlaySessionState.Ready;
    }

    public static bool CanSubmitActiveRunPromptFollowUp(ITurnInlaySession session)
    {
        return session is ITurnInlayActiveRunPromptSession activeRunSession
               && session.Capabilities.SupportsActiveRunPromptFollowUp
               && ResolvePendingApproval(session) is null
               && ResolvePendingQuestion(session) is null
               && session.CanCancel
               && session.State is TurnInlaySessionState.Running or TurnInlaySessionState.WaitingForTool
               && activeRunSession.CanSubmitActiveRunPrompt;
    }

    public static TurnInlayApprovalRequest? ResolvePendingApproval(ITurnInlaySession session)
    {
        return ResolveActionablePendingSnapshot(session, allowMutationAffordances: true, allowMonitorChildSessionApprovalActions: false).Approval;
    }

    public static TurnInlayQuestionRequest? ResolvePendingQuestion(ITurnInlaySession session)
    {
        return ResolveActionablePendingSnapshot(session, allowMutationAffordances: true, allowMonitorChildSessionApprovalActions: false).Question;
    }

    public static TurnInlayActionablePendingSnapshot ResolveActionablePendingSnapshot(
        ITurnInlaySession session,
        bool allowMutationAffordances,
        bool allowMonitorChildSessionApprovalActions)
    {
        if (allowMutationAffordances)
        {
            if (session.PendingApproval is not null || session.PendingQuestion is not null)
            {
                return new TurnInlayActionablePendingSnapshot(session.PendingApproval, session.PendingQuestion);
            }

            return session is ITurnInlayRoutedPendingInteractionSession routedSession
                ? new TurnInlayActionablePendingSnapshot(routedSession.RoutedPendingApproval, routedSession.RoutedPendingQuestion)
                : default;
        }

        return allowMonitorChildSessionApprovalActions
            ? new TurnInlayActionablePendingSnapshot(session.PendingApproval, null)
            : default;
    }

    public static HashSet<TurnInlayPendingInteractionIdentity> ResolvePresentPendingIdentities(ITurnInlaySession session)
    {
        var identities = new HashSet<TurnInlayPendingInteractionIdentity>();
        if (session.PendingApproval is not null)
        {
            identities.Add(CreatePendingIdentity(session.PendingApproval));
        }

        if (session.PendingQuestion is not null)
        {
            identities.Add(CreatePendingIdentity(session.PendingQuestion));
        }

        if (session is ITurnInlayRoutedPendingInteractionSession routedSession)
        {
            if (routedSession.RoutedPendingApproval is not null)
            {
                identities.Add(CreatePendingIdentity(routedSession.RoutedPendingApproval));
            }

            if (routedSession.RoutedPendingQuestion is not null)
            {
                identities.Add(CreatePendingIdentity(routedSession.RoutedPendingQuestion));
            }
        }

        return identities;
    }

    public static TurnInlayPendingInteractionIdentity CreatePendingIdentity(TurnInlayApprovalRequest request)
    {
        return new TurnInlayPendingInteractionIdentity(
            TurnInlayPendingInteractionKind.Approval,
            request.SessionId,
            request.RequestId);
    }

    public static TurnInlayPendingInteractionIdentity CreatePendingIdentity(TurnInlayQuestionRequest request)
    {
        return new TurnInlayPendingInteractionIdentity(
            TurnInlayPendingInteractionKind.Question,
            request.SessionId,
            request.RequestId);
    }

    public static bool IsRoutedPendingApproval(ITurnInlaySession session, TurnInlayApprovalRequest request)
    {
        return !HasActiveParentPendingInteraction(session)
            && session is ITurnInlayRoutedPendingInteractionSession routedSession
            && SamePendingApproval(routedSession.RoutedPendingApproval, request);
    }

    public static bool IsRoutedPendingQuestion(ITurnInlaySession session, TurnInlayQuestionRequest request)
    {
        return !HasActiveParentPendingInteraction(session)
            && session is ITurnInlayRoutedPendingInteractionSession routedSession
            && SamePendingQuestion(routedSession.RoutedPendingQuestion, request);
    }

    private static bool HasActiveParentPendingInteraction(ITurnInlaySession session)
    {
        return session.PendingApproval is not null || session.PendingQuestion is not null;
    }

    public static bool SamePendingApproval(TurnInlayApprovalRequest? left, TurnInlayApprovalRequest? right)
    {
        return left is not null
            && right is not null
            && string.Equals(left.RequestId, right.RequestId, StringComparison.Ordinal)
            && string.Equals(left.SessionId, right.SessionId, StringComparison.Ordinal)
            && left.Permission == right.Permission && left.ToolCallId == right.ToolCallId && left.MessageId == right.MessageId
            && left.Explanation == right.Explanation && left.ProjectId == right.ProjectId && left.IsChildOwned == right.IsChildOwned
            && left.Patterns.SequenceEqual(right.Patterns) && left.SavePatterns.SequenceEqual(right.SavePatterns)
            && left.Metadata.Count == right.Metadata.Count && left.Metadata.All(pair => right.Metadata.TryGetValue(pair.Key, out var value) && pair.Value == value);
    }

    private static bool SamePendingQuestion(TurnInlayQuestionRequest? left, TurnInlayQuestionRequest right)
    {
        return left is not null
            && string.Equals(left.RequestId, right.RequestId, StringComparison.Ordinal)
            && string.Equals(left.SessionId, right.SessionId, StringComparison.Ordinal);
    }
}

internal sealed record TurnInlayVariantPickerItem(string DisplayName, string? Variant)
{
    public static TurnInlayVariantPickerItem Default { get; } = new("Default", null);

    public override string ToString() => DisplayName;
}

internal sealed partial class AgentSessionViewViewModel : INotifyPropertyChanged
{
    private const string DefaultTitleText = "TurnInlay";
    private readonly Dictionary<string, TurnInlayMessageViewItem> _messagesById = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TurnInlayTranscriptDetailExpansionState> _detailExpansionOverrides = new(StringComparer.Ordinal);
    private TurnInlayProjectionDiagnosticSnapshot _lastProjectionDiagnostics = TurnInlayProjectionDiagnosticSnapshot.Empty;
    private AgentSessionViewRenderApplyDiagnostic? _lastRenderApplyDiagnostics;
    private string _titleText = DefaultTitleText;
    private string _statusText = "Not started";
    private string? _errorText;
    private bool _isErrorNoticeDismissed;
    private bool _canCancel;
    private bool _canSubmit;
    private bool _canSubmitActiveRunFollowUp;
    private bool _operatorInputAvailable = true;
    private TurnInlaySessionState _state;
    private TurnInlayApprovalRequest? _pendingApproval;
    private TurnInlayQuestionRequestViewItem? _pendingQuestion;
    private bool _showApprovalsManager;
    private IReadOnlyList<TurnInlayModelOption> _allAvailableModels = Array.Empty<TurnInlayModelOption>();
    private TurnInlayModelProviderViewItem? _selectedModelProvider;
    private TurnInlayModelOption? _selectedModel;
    private TurnInlayAgentOption? _selectedAgent;
    private string? _selectedVariant;
    private TurnInlayVariantPickerItem? _selectedVariantItem;
    private bool _showAgentPicker;
    private bool _showModelPicker;
    private bool _showVariantPicker;
    private bool _showSlashCommands;
    private bool _showAgentMentions;
    private bool _showFileMentions;
    private bool _showShellCommands;
    private bool _showRuntimeActions;
    private bool _showTaskProgress;
    private bool _isTaskProgressExpanded;
    private IReadOnlyList<TurnInlayTodoItemViewItem> _allTaskProgressRows = Array.Empty<TurnInlayTodoItemViewItem>();
    private TurnInlayTodoItemViewItem? _currentTaskProgressRow;
    private long? _contextTokenCount;
    private TurnInlayStagedContextStatus _stagedContextStatus = TurnInlayStagedContextStatus.Empty;
    private string _contextSizeText = "--";
    private bool _isThinking;
    private bool _isStarting;
    private string _thinkingIndicatorText = "Thinking";
    private string _thinkingIndicatorDots = ".";
    private string? _submittedPromptInlineHostMessageId;
    private bool _showShareConfirmation;
    private string? _shareNoticeText;
    private string? _shareNoticeUrl;
    private bool _showPendingApprovalDebugCopy;

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<TurnInlayMessageViewItem> Messages { get; } = new();

    public ObservableCollection<TurnInlayToolActivityChipViewItem> ActiveToolActivityChips { get; } = new();

    public ObservableCollection<TurnInlayModelProviderViewItem> AvailableModelProviders { get; } = new();

    public ObservableCollection<TurnInlayModelOption> AvailableModels { get; } = new();

    public ObservableCollection<TurnInlayAgentOption> AvailablePrimaryAgents { get; } = new();

    public ObservableCollection<TurnInlayAgentOption> MentionableAgents { get; } = new();

    public ObservableCollection<TurnInlayCommandOption> AvailableCommands { get; } = new();

    public ObservableCollection<TurnInlaySessionReference> ChildSessions { get; } = new();

    public ObservableCollection<TurnInlayRuntimeActionOption> RuntimeActions { get; } = new();

    public ObservableCollection<TurnInlayTodoItemViewItem> TaskProgressRows { get; } = new();

    public ObservableCollection<string> AvailableVariants { get; } = new();

    public ObservableCollection<TurnInlayVariantPickerItem> AvailableVariantItems { get; } = new();

    public ObservableCollection<TurnInlayApprovalReviewItem> ApprovalReviewItems { get; } = new();

    public ObservableCollection<TurnInlayApprovalHistoryRecord> ApprovalHistoryRecords { get; } = new();

    public string TitleText
    {
        get => _titleText;
        private set => SetField(ref _titleText, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetField(ref _statusText, value);
    }

    public string? ErrorText
    {
        get => _errorText;
        private set
        {
            if (SetField(ref _errorText, value))
            {
                _isErrorNoticeDismissed = false;
                OnPropertyChanged(nameof(HasError));
                OnPropertyChanged(nameof(ShowErrorNotice));
            }
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorText);

    public bool ShowErrorNotice => HasError && !_isErrorNoticeDismissed;

    public void DismissErrorNotice()
    {
        _isErrorNoticeDismissed = true;
        OnPropertyChanged(nameof(ShowErrorNotice));
    }

    public bool ShowShareConfirmation
    {
        get => _showShareConfirmation;
        private set => SetField(ref _showShareConfirmation, value);
    }

    public string? ShareNoticeText
    {
        get => _shareNoticeText;
        private set
        {
            if (SetField(ref _shareNoticeText, value))
            {
                OnPropertyChanged(nameof(HasShareNotice));
            }
        }
    }

    public string? ShareNoticeUrl
    {
        get => _shareNoticeUrl;
        private set
        {
            if (SetField(ref _shareNoticeUrl, value))
            {
                OnPropertyChanged(nameof(HasShareNoticeUrl));
            }
        }
    }

    public bool HasShareNotice => !string.IsNullOrWhiteSpace(ShareNoticeText);

    public bool HasShareNoticeUrl => !string.IsNullOrWhiteSpace(ShareNoticeUrl);

    public void ShowShareConfirmationPrompt()
    {
        ShowShareConfirmation = true;
        ShareNoticeText = null;
        ShareNoticeUrl = null;
    }

    public void HideShareConfirmationPrompt()
    {
        ShowShareConfirmation = false;
    }

    public void SetShareNotice(string message, Uri? shareUri = null)
    {
        ShareNoticeText = message;
        ShareNoticeUrl = shareUri?.ToString();
        ShowShareConfirmation = false;
    }

    public bool CanCancel
    {
        get => _canCancel;
        private set => SetField(ref _canCancel, value);
    }

    public bool CanSubmit
    {
        get => _canSubmit;
        private set => SetField(ref _canSubmit, value);
    }

    public bool CanSubmitActiveRunFollowUp
    {
        get => _canSubmitActiveRunFollowUp;
        private set
        {
            if (SetField(ref _canSubmitActiveRunFollowUp, value))
            {
                OnPropertyChanged(nameof(SubmitButtonHelpText));
                OnPropertyChanged(nameof(SubmitButtonAutomationName));
            }
        }
    }

    public string SubmitButtonHelpText => CanSubmitActiveRunFollowUp
        ? "Send follow-up to active run"
        : "Submit prompt";

    public string SubmitButtonAutomationName => SubmitButtonHelpText;

    public bool OperatorInputAvailable
    {
        get => _operatorInputAvailable;
        private set
        {
            if (SetField(ref _operatorInputAvailable, value))
            {
                OnPropertyChanged(nameof(CanShowComposer));
            }
        }
    }

    public TurnInlaySessionState State
    {
        get => _state;
        private set
        {
            if (SetField(ref _state, value))
            {
                RaiseStartupOverlayPropertyChanges();
            }
        }
    }

    public TurnInlayApprovalRequest? PendingApproval
    {
        get => _pendingApproval;
        private set
        {
            if (SetField(ref _pendingApproval, value))
            {
                OnPropertyChanged(nameof(HasPendingApproval));
                OnPropertyChanged(nameof(HasNoPendingApproval));
                OnPropertyChanged(nameof(ApprovalPatternsText));
                OnPropertyChanged(nameof(ApprovalSaveScopeText));
                if (!AgentSessionViewSubmissionRules.SamePendingApproval(value, ApprovalFeedbackRequest)) ApprovalFeedbackRequest = null;
                OnPropertyChanged(nameof(HasNoPendingInteraction));
                OnPropertyChanged(nameof(HasPendingInteraction));
                OnPropertyChanged(nameof(CanShowComposer));
                RebuildApprovalReviewItems();
            }
        }
    }

    public bool HasPendingApproval => PendingApproval is not null;

    public bool HasNoPendingApproval => PendingApproval is null;

    public bool ShowPendingApprovalDebugCopy
    {
        get => _showPendingApprovalDebugCopy;
        private set => SetField(ref _showPendingApprovalDebugCopy, value);
    }

    public string ApprovalPatternsText => PendingApproval is null
        ? string.Empty
        : string.Join(", ", PendingApproval.Patterns);

    public string ApprovalSaveScopeText => PendingApproval?.CanAlwaysAllow == true
        ? "Always allows for this native project: " + string.Join(", ", PendingApproval.SavePatterns) : string.Empty;
    private bool _isApprovalResponsePending;
    public bool IsApprovalResponsePending
    {
        get => _isApprovalResponsePending;
        set { if (SetField(ref _isApprovalResponsePending, value)) OnPropertyChanged(nameof(ApprovalPromptTitle)); }
    }
    public string ApprovalPromptTitle => IsApprovalResponsePending ? "Sending approval response..." : "Approval needed to continue";
    private TurnInlayApprovalRequest? _approvalFeedbackRequest;
    private string _approvalFeedbackText = string.Empty;
    public TurnInlayApprovalRequest? ApprovalFeedbackRequest
    {
        get => _approvalFeedbackRequest;
        set
        {
            if (!SetField(ref _approvalFeedbackRequest, value)) return;
            ApprovalFeedbackText = string.Empty;
            OnPropertyChanged(nameof(IsApprovalFeedbackActive));
            OnPropertyChanged(nameof(IsApprovalDecisionVisible));
        }
    }
    public string ApprovalFeedbackText { get => _approvalFeedbackText; set => SetField(ref _approvalFeedbackText, value); }
    public bool IsApprovalFeedbackActive => ApprovalFeedbackRequest is not null;
    public bool IsApprovalDecisionVisible => !IsApprovalFeedbackActive;

    public TurnInlayQuestionRequestViewItem? PendingQuestion
    {
        get => _pendingQuestion;
        private set
        {
            if (SetField(ref _pendingQuestion, value))
            {
                OnPropertyChanged(nameof(HasPendingQuestion));
                OnPropertyChanged(nameof(HasNoPendingQuestion));
                OnPropertyChanged(nameof(HasNoPendingInteraction));
                OnPropertyChanged(nameof(HasPendingInteraction));
                OnPropertyChanged(nameof(CanShowComposer));
            }
        }
    }

    public bool HasPendingQuestion => PendingQuestion is not null;

    public bool HasNoPendingQuestion => PendingQuestion is null;

    public bool HasNoPendingInteraction => PendingApproval is null && PendingQuestion is null;

    public bool HasPendingInteraction => PendingApproval is not null || PendingQuestion is not null;

    public bool CanShowComposer => OperatorInputAvailable && HasNoPendingInteraction;

    public bool ShowApprovalsManager
    {
        get => _showApprovalsManager;
        private set => SetField(ref _showApprovalsManager, value);
    }

    public int ApprovalPendingCount => PendingApproval is null ? 0 : 1;

    public int ApprovalResolvedCount => ApprovalHistoryRecords.Count;

    public int ApprovalTotalCount => ApprovalPendingCount + ApprovalResolvedCount;

    public bool HasApprovalReviewItems => ApprovalReviewItems.Count > 0;

    public bool HasNoApprovalReviewItems => ApprovalReviewItems.Count == 0;

    public string ApprovalManageMenuText => $"Manage approvals ({ApprovalTotalCount.ToString(CultureInfo.InvariantCulture)})";

    public string ApprovalSummaryText => $"{ApprovalPendingCount.ToString(CultureInfo.InvariantCulture)} pending, {ApprovalResolvedCount.ToString(CultureInfo.InvariantCulture)} decided";

    public string ApprovalManagerSummaryText => ApprovalTotalCount == 1
        ? $"1 session approval ({ApprovalSummaryText})"
        : $"{ApprovalTotalCount.ToString(CultureInfo.InvariantCulture)} session approvals ({ApprovalSummaryText})";

    public string ApprovalManagerEmptyText => "No approvals have been recorded for this session.";

    public TurnInlayModelProviderViewItem? SelectedModelProvider
    {
        get => _selectedModelProvider;
        set
        {
            if (SetField(ref _selectedModelProvider, value))
            {
                OnPropertyChanged(nameof(RunTargetSummary));
            }
        }
    }

    public TurnInlayModelOption? SelectedModel
    {
        get => _selectedModel;
        set
        {
            if (SetField(ref _selectedModel, value))
            {
                OnPropertyChanged(nameof(RunTargetSummary));
            }
        }
    }

    public TurnInlayAgentOption? SelectedAgent
    {
        get => _selectedAgent;
        set => SetField(ref _selectedAgent, value);
    }

    public string? SelectedVariant
    {
        get => _selectedVariant;
        set
        {
            var normalized = NormalizeVariant(value);
            if (SetField(ref _selectedVariant, normalized))
            {
                RefreshSelectedVariantItem();
                OnPropertyChanged(nameof(RunTargetSummary));
            }
        }
    }

    public TurnInlayVariantPickerItem? SelectedVariantItem
    {
        get => _selectedVariantItem;
        private set => SetField(ref _selectedVariantItem, value);
    }

    public string RunTargetSummary => CreateRunTargetSummary();

    public bool ShowRunTargetSelector => ShowModelPicker || ShowVariantPicker;

    public bool ShowAgentPicker
    {
        get => _showAgentPicker;
        private set => SetField(ref _showAgentPicker, value);
    }

    public bool ShowModelPicker
    {
        get => _showModelPicker;
        private set
        {
            if (SetField(ref _showModelPicker, value))
            {
                OnPropertyChanged(nameof(ShowRunTargetSelector));
            }
        }
    }

    public bool ShowVariantPicker
    {
        get => _showVariantPicker;
        private set
        {
            if (SetField(ref _showVariantPicker, value))
            {
                OnPropertyChanged(nameof(ShowRunTargetSelector));
            }
        }
    }

    public bool ShowSlashCommands
    {
        get => _showSlashCommands;
        private set => SetField(ref _showSlashCommands, value);
    }

    public bool ShowAgentMentions
    {
        get => _showAgentMentions;
        private set => SetField(ref _showAgentMentions, value);
    }

    public bool ShowFileMentions
    {
        get => _showFileMentions;
        private set => SetField(ref _showFileMentions, value);
    }

    public bool ShowShellCommands
    {
        get => _showShellCommands;
        private set => SetField(ref _showShellCommands, value);
    }

    public bool ShowRuntimeActions
    {
        get => _showRuntimeActions;
        private set => SetField(ref _showRuntimeActions, value);
    }

    public bool ShowTaskProgress
    {
        get => _showTaskProgress;
        private set
        {
            if (SetField(ref _showTaskProgress, value))
            {
                OnPropertyChanged(nameof(TaskProgressAutomationName));
                OnPropertyChanged(nameof(TaskProgressHelpText));
            }
        }
    }

    public bool IsTaskProgressExpanded
    {
        get => _isTaskProgressExpanded;
        private set
        {
            if (SetField(ref _isTaskProgressExpanded, value))
            {
                OnPropertyChanged(nameof(TaskProgressDisclosureGlyph));
                OnPropertyChanged(nameof(TaskProgressAutomationName));
                OnPropertyChanged(nameof(TaskProgressHelpText));
            }
        }
    }

    public string TaskProgressDisclosureGlyph => IsTaskProgressExpanded ? "v" : ">";

    public string TaskProgressAutomationName => IsTaskProgressExpanded
        ? "Read-only task progress, expanded"
        : "Read-only task progress, collapsed";

    public string TaskProgressHelpText => IsTaskProgressExpanded
        ? "Read-only task progress. Expanded to show all todo rows. Activate to collapse."
        : "Read-only task progress. Collapsed to the current todo row. Activate to expand.";

    public string ContextSizeText
    {
        get => _contextSizeText;
        private set => SetField(ref _contextSizeText, value);
    }

    internal AgentSessionViewRenderApplyDiagnostic? LastRenderApplyDiagnostics => _lastRenderApplyDiagnostics;

    public bool IsThinking
    {
        get => _isThinking;
        private set => SetField(ref _isThinking, value);
    }

    public bool IsStarting
    {
        get => _isStarting;
        private set
        {
            if (SetField(ref _isStarting, value))
            {
                RaiseStartupOverlayPropertyChanges();
            }
        }
    }

    public bool ShowStartupOverlay => IsStarting || State == TurnInlaySessionState.Uninitialized;

    public bool ShowStartupPowerIcon => ShowStartupOverlay && !IsStarting && State == TurnInlaySessionState.Uninitialized;

    public bool ShowStartupProgress => IsStarting || State != TurnInlaySessionState.Uninitialized;

    public string StartupOverlayTitle => IsStarting || State != TurnInlaySessionState.Uninitialized ? "Starting TurnInlay" : "TurnInlay not started";

    public string StartupOverlayDetail => IsStarting
        || State != TurnInlaySessionState.Uninitialized
        ? "Preparing the runtime and connecting the control."
        : "Use the host start control when you are ready to bring this session online.";

    public void SetControlStatus(string statusText, string? errorText)
    {
        StatusText = statusText;
        ErrorText = errorText;
        // A newly reported action/startup failure is visible even when its text repeats.
        _isErrorNoticeDismissed = false;
        OnPropertyChanged(nameof(ShowErrorNotice));
    }

    public string ThinkingIndicatorText
    {
        get => _thinkingIndicatorText;
        private set => SetField(ref _thinkingIndicatorText, value);
    }

    public string ThinkingIndicatorDots
    {
        get => _thinkingIndicatorDots;
        private set => SetField(ref _thinkingIndicatorDots, value);
    }

    public void SyncFromSession(
        ITurnInlaySession session,
        AgentSessionViewSyncScope scope,
        bool synchronizeTranscriptPresentation,
        AgentSessionViewPresentationLifetime? presentationLifetime,
        TurnInlayTranscriptInput? input,
        IReadOnlyList<TurnInlaySessionBoundTask> sessionBoundTasks,
        TurnInlayFeatureToggles toggles,
        bool diagnosticsEnabled,
        bool allowUserInput,
        bool allowMutationAffordances,
        bool allowMonitorChildSessionApprovalActions,
        string? fixedHeaderTitle)
    {
        // Lazy disclosure activation can occur after an urgent non-transcript sync.
        // Retain the current active lifetime; actual suspension/retirement clears it.
        _streamingMarkdownPresentationLifetime = presentationLifetime;
        if (scope == AgentSessionViewSyncScope.None)
        {
            return;
        }

        OperatorInputAvailable = allowUserInput;

        if (synchronizeTranscriptPresentation && (scope.HasFlag(AgentSessionViewSyncScope.ToolActivity)
            || scope.HasFlag(AgentSessionViewSyncScope.Transcript) || scope.HasFlag(AgentSessionViewSyncScope.Capabilities)))
            SyncBackgroundActivities(session, sessionBoundTasks, toggles.ShowChildSessions);

        if (scope.HasFlag(AgentSessionViewSyncScope.State))
        {
            StatusText = ResolveDisplayStatusText(session.State, session.StatusText, session.Messages);
            CanCancel = allowMutationAffordances && session.CanCancel;
            CanSubmitActiveRunFollowUp = allowUserInput && AgentSessionViewSubmissionRules.CanSubmitActiveRunPromptFollowUp(session);
            CanSubmit = allowUserInput
                && (AgentSessionViewSubmissionRules.CanSubmitPrompt(session.State) || CanSubmitActiveRunFollowUp);
            State = session.State;
            SyncThinkingIndicator(session.State, session.StatusText, session.Messages);
        }

        if (scope.HasFlag(AgentSessionViewSyncScope.State)
            || scope.HasFlag(AgentSessionViewSyncScope.Transcript)
            || scope.HasFlag(AgentSessionViewSyncScope.Capabilities))
        {
            SyncStagedContext(session);
        }

        if (scope.HasFlag(AgentSessionViewSyncScope.Title))
        {
            TitleText = ResolveTitleText(session.Title, fixedHeaderTitle);
        }

        if (scope.HasFlag(AgentSessionViewSyncScope.Error))
        {
            ErrorText = session.LastError;
        }

        if (scope.HasFlag(AgentSessionViewSyncScope.Approval) || scope.HasFlag(AgentSessionViewSyncScope.Question))
        {
            var actionablePending = AgentSessionViewSubmissionRules.ResolveActionablePendingSnapshot(
                session,
                allowMutationAffordances,
                allowMonitorChildSessionApprovalActions);
            PendingApproval = actionablePending.Approval;
            ShowPendingApprovalDebugCopy = allowMonitorChildSessionApprovalActions && AgentSessionViewSubmissionRules.SamePendingApproval(session.PendingApproval, PendingApproval);
            PendingQuestion = BuildQuestionViewItem(actionablePending.Question, PendingQuestion);
        }

        if (synchronizeTranscriptPresentation && input is not null)
        {
            RequestTranscriptPreparation(session, input, sessionBoundTasks, toggles, diagnosticsEnabled, scope);
        }

        if (scope.HasFlag(AgentSessionViewSyncScope.Transcript)
            || scope.HasFlag(AgentSessionViewSyncScope.ToolActivity)
            || scope.HasFlag(AgentSessionViewSyncScope.Capabilities))
        {
            var showChildSessionNavigation = toggles.ShowChildSessions;
            if (synchronizeTranscriptPresentation)
            {
                SyncToolChildSessionNavigationTargets(sessionBoundTasks, showChildSessionNavigation);
            }

            SyncCollection(ActiveToolActivityChips, CreateActiveToolActivityChips(input!, session.ToolActivities, sessionBoundTasks, showChildSessionNavigation));
        }

        if (scope.HasFlag(AgentSessionViewSyncScope.Capabilities))
        {
            SyncCapabilities(input!.Capabilities, toggles);
        }

        if ((scope & (AgentSessionViewSyncScope.TaskProgress | AgentSessionViewSyncScope.Capabilities)) != 0)
        {
            SyncTaskProgress(session, toggles);
        }

        if (synchronizeTranscriptPresentation
            && (scope.HasFlag(AgentSessionViewSyncScope.Transcript) || scope.HasFlag(AgentSessionViewSyncScope.Capabilities)))
        {
            SyncMessageRuntimeSourceActions(input!.Capabilities);
        }

        if (synchronizeTranscriptPresentation
            && (scope.HasFlag(AgentSessionViewSyncScope.State) || scope.HasFlag(AgentSessionViewSyncScope.Transcript)))
        {
            SyncInlineThinkingIndicator(scope.HasFlag(AgentSessionViewSyncScope.Transcript));
        }
    }

    private static string ResolveTitleText(string? sessionTitle, string? fixedHeaderTitle)
    {
        if (!string.IsNullOrWhiteSpace(fixedHeaderTitle))
        {
            return fixedHeaderTitle.Trim();
        }

        return string.IsNullOrWhiteSpace(sessionTitle) ? DefaultTitleText : sessionTitle.Trim();
    }

    public TurnInlayMessageViewItem? GetMessage(string? messageId)
    {
        if (messageId is not null && _messagesById.TryGetValue(messageId, out var current)) return current;
        return messageId is null ? null : EnumeratePresentedMessages(Messages).FirstOrDefault(message => message.Id == messageId);
    }

    private static IEnumerable<TurnInlayMessageViewItem> EnumeratePresentedMessages(IEnumerable<TurnInlayMessageViewItem> messages)
    {
        foreach (var message in messages)
        {
            yield return message;
            foreach (var nested in EnumeratePresentedMessages(message.Blocks.SelectMany(EnumerateNestedMessages))) yield return nested;
        }
    }

    public TurnInlayQuestionResponse? BuildQuestionResponse()
    {
        return PendingQuestion?.BuildResponse();
    }

    public void OpenApprovalsManager()
    {
        ShowApprovalsManager = true;
    }

    public void CloseApprovalsManager()
    {
        ShowApprovalsManager = false;
    }

    public void SetApprovalHistoryRecords(IEnumerable<TurnInlayApprovalHistoryRecord> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        ApprovalHistoryRecords.Clear();
        foreach (var record in records
                     .Where(static record => !string.IsNullOrWhiteSpace(record.RequestId))
                     .GroupBy(static record => record.RequestId, StringComparer.Ordinal)
                     .Select(static group => group.OrderBy(record => record.RecordedAtUtc).Last())
                     .OrderByDescending(static record => record.RecordedAtUtc)
                     .ThenBy(static record => record.RequestId, StringComparer.Ordinal))
        {
            ApprovalHistoryRecords.Add(record);
        }

        RebuildApprovalReviewItems();
    }

    public void ClearApprovalHistoryRecords()
    {
        ApprovalHistoryRecords.Clear();
        RebuildApprovalReviewItems();
    }

    private void RebuildApprovalReviewItems()
    {
        ApprovalReviewItems.Clear();
        var resolvedIds = ApprovalHistoryRecords
            .Select(static record => record.RequestId)
            .ToHashSet(StringComparer.Ordinal);
        if (PendingApproval is not null && !resolvedIds.Contains(PendingApproval.RequestId))
        {
            ApprovalReviewItems.Add(TurnInlayApprovalReviewItem.ForPending(PendingApproval));
        }

        foreach (var record in ApprovalHistoryRecords)
        {
            ApprovalReviewItems.Add(TurnInlayApprovalReviewItem.ForHistory(record));
        }

        RaiseApprovalSummaryPropertyChanges();
    }

    private void RaiseApprovalSummaryPropertyChanges()
    {
        OnPropertyChanged(nameof(ApprovalPendingCount));
        OnPropertyChanged(nameof(ApprovalResolvedCount));
        OnPropertyChanged(nameof(ApprovalTotalCount));
        OnPropertyChanged(nameof(HasApprovalReviewItems));
        OnPropertyChanged(nameof(HasNoApprovalReviewItems));
        OnPropertyChanged(nameof(ApprovalManageMenuText));
        OnPropertyChanged(nameof(ApprovalSummaryText));
        OnPropertyChanged(nameof(ApprovalManagerSummaryText));
        OnPropertyChanged(nameof(ApprovalManagerEmptyText));
    }

    public TurnInlayTranscriptPresentationState? ExportTranscriptPresentationState(
        IReadOnlySet<string>? physicallyRetiredOwnerIds = null,
        IReadOnlySet<string>? visibleOwnerIds = null)
    {
        var statesByKey = _detailExpansionOverrides
            .Where(state => TurnInlayTranscriptProjectionKeys.IsPersistentExpansionKey(state.Key))
            .ToDictionary(state => state.Key, state => state.Value, StringComparer.Ordinal);
        foreach (var detail in Messages.SelectMany(EnumerateToolDetails))
        {
            if (detail.HasOperatorExpansionState && TurnInlayTranscriptProjectionKeys.IsPersistentExpansionKey(detail.ExpansionKey))
            {
                statesByKey[detail.ExpansionKey] = new TurnInlayTranscriptDetailExpansionState(
                    detail.ExpansionKey,
                    detail.IsExpanded,
                    DateTimeOffset.UtcNow);
            }
        }

        foreach (var detail in Messages.SelectMany(EnumerateExpandableTranscriptDetails))
        {
            if (detail.PersistsExpansionState
                && detail.HasOperatorExpansionState
                && TurnInlayTranscriptProjectionKeys.IsPersistentExpansionKey(detail.ExpansionKey))
            {
                statesByKey[detail.ExpansionKey] = new TurnInlayTranscriptDetailExpansionState(
                    detail.ExpansionKey,
                    detail.IsExpanded,
                    DateTimeOffset.UtcNow);
            }
        }

        foreach (var key in statesByKey.Keys.ToArray())
        {
            if (!TurnInlayTranscriptProjectionKeys.TryParsePersistentExpansionKey(key, out var parsed)
                || physicallyRetiredOwnerIds?.Contains(parsed.OwnerMessageId) == true
                || visibleOwnerIds is not null && !visibleOwnerIds.Contains(parsed.OwnerMessageId))
            {
                statesByKey.Remove(key);
            }
        }

        var states = statesByKey.Values
            .OrderBy(state => state.DetailKey, StringComparer.Ordinal)
            .ToArray();

        return states.Length == 0
            ? null
            : new TurnInlayTranscriptPresentationState(states);
    }

    public void ImportTranscriptPresentationState(
        TurnInlayTranscriptPresentationState? state,
        IReadOnlySet<string>? physicallyRetiredOwnerIds = null,
        IReadOnlySet<string>? visibleOwnerIds = null)
    {
        _detailExpansionOverrides.Clear();
        ResetTranscriptExpansionState();
        _ = ClearRenderCaches();
        InvalidateMessageRenderStates();
        if (state is null)
        {
            ApplyExpansionOverridesToMessages();
            return;
        }

        foreach (var detailState in state.DetailExpansionStates)
        {
            if (TurnInlayTranscriptProjectionKeys.TryParsePersistentExpansionKey(detailState.DetailKey, out var parsed)
                && physicallyRetiredOwnerIds?.Contains(parsed.OwnerMessageId) != true
                && (visibleOwnerIds is null || visibleOwnerIds.Contains(parsed.OwnerMessageId)))
            {
                _detailExpansionOverrides[detailState.DetailKey] = detailState;
            }
        }

        PrunePhysicallyRetiredPresentationOwners(physicallyRetiredOwnerIds);

        ApplyExpansionOverridesToMessages();
    }

    internal static TurnInlayTranscriptPresentationState? PrepareTranscriptPresentationStateImport(
        TurnInlayTranscriptPresentationState? state)
    {
        if (state is null)
        {
            return null;
        }

        if (state.DetailExpansionStates is null || state.DetailExpansionStates.Count > 2_048)
        {
            throw new InvalidDataException("Transcript presentation state exceeds the safe entry limit.");
        }

        var prepared = new TurnInlayTranscriptDetailExpansionState[state.DetailExpansionStates.Count];
        for (var index = 0; index < state.DetailExpansionStates.Count; index++)
        {
            var entry = state.DetailExpansionStates[index]
                        ?? throw new InvalidDataException("Transcript presentation state contains a null entry.");
            if (string.IsNullOrWhiteSpace(entry.DetailKey) || entry.DetailKey.Length > 1_024)
            {
                throw new InvalidDataException("Transcript presentation state contains an invalid detail key.");
            }

            prepared[index] = entry;
        }

        return new TurnInlayTranscriptPresentationState(prepared);
    }

    private void ResetTranscriptExpansionState()
    {
        ResetNestedExpansionState(Messages);
    }

    private void InvalidateMessageRenderStates()
    {
        foreach (var message in Messages)
        {
            message.InvalidateRenderState();
        }
    }

    public void SetToolDetailExpansion(TurnInlayToolDetailViewItem detail, bool isExpanded)
    {
        ArgumentNullException.ThrowIfNull(detail);
        detail.RestoreExpansionState(isExpanded, hasOperatorExpansionState: true);
        if (TurnInlayTranscriptProjectionKeys.IsPersistentExpansionKey(detail.ExpansionKey))
        {
            _detailExpansionOverrides[detail.ExpansionKey] = new TurnInlayTranscriptDetailExpansionState(
                detail.ExpansionKey,
                isExpanded,
                DateTimeOffset.UtcNow);
        }
        RefreshTranscriptDemand();
    }

    public void SetTranscriptDetailExpansion(ITurnInlayExpandableTranscriptDetail detail, bool isExpanded)
    {
        ArgumentNullException.ThrowIfNull(detail);
        if (detail is TurnInlayCompactionSummaryViewItem compactionSummary)
        {
            SetCompactionSummaryExpansion(compactionSummary, isExpanded);
            RefreshTranscriptDemand();
            return;
        }

        if (!isExpanded)
        {
            ResetNestedDetailExpansionState(detail);
            detail.ResetVolatileState();
        }

        detail.RestoreExpansionState(isExpanded, hasOperatorExpansionState: true);
        if (detail.PersistsExpansionState && TurnInlayTranscriptProjectionKeys.IsPersistentExpansionKey(detail.ExpansionKey))
        {
            _detailExpansionOverrides[detail.ExpansionKey] = new TurnInlayTranscriptDetailExpansionState(
                detail.ExpansionKey,
                isExpanded,
                DateTimeOffset.UtcNow);
        }
        if (detail is TurnInlayWorkingSpanViewItem working && isExpanded) working.SetPreparedMessages([], preparing: true);
        RefreshTranscriptDemand();
    }

    internal bool TryGetDirectWorkingPresentation(
        string childMessageId,
        out string hostMessageId,
        out TurnInlayWorkingSpanViewItem working)
    {
        foreach (var host in Messages)
        {
            foreach (var block in host.Blocks)
            {
                if (block.Working is not { } candidate
                    || !candidate.Sources.Any(child => string.Equals(child.Id, childMessageId, StringComparison.Ordinal)))
                {
                    continue;
                }

                hostMessageId = host.Id;
                working = candidate;
                return true;
            }
        }

        hostMessageId = string.Empty;
        working = null!;
        return false;
    }

    private void SetCompactionSummaryExpansion(TurnInlayCompactionSummaryViewItem target, bool isExpanded)
    {
        if (isExpanded && !target.CanRecall)
        {
            return;
        }

        foreach (var summary in Messages
                     .SelectMany(message => message.Blocks)
                     .Select(block => block.CompactionSummary)
                     .Where(summary => summary is not null)
                     .Select(summary => summary!))
        {
            if (!ReferenceEquals(summary, target) && summary.IsExpanded)
            {
                _ = RetireMessageRenderStatesAsync(summary.SourceMessageIds);
                ResetNestedExpansionState(summary.Messages);
                summary.ResetVolatileState();
                summary.RestoreExpansionState(false, hasOperatorExpansionState: false);
            }
        }

        if (!isExpanded)
        {
            _ = RetireMessageRenderStatesAsync(target.SourceMessageIds);
            ResetNestedExpansionState(target.Messages);
            target.ResetVolatileState();
        }

        target.RestoreExpansionState(isExpanded, hasOperatorExpansionState: true);
        if (isExpanded) target.BeginPreparing();
        _detailExpansionOverrides.Remove(target.ExpansionKey);
    }

    private void ResetNestedExpansionState(IReadOnlyList<TurnInlayMessageViewItem> messages)
    {
        foreach (var nested in messages)
        {
            foreach (var tool in nested.ToolSegments)
            {
                _detailExpansionOverrides.Remove(tool.ExpansionKey);
                tool.RestoreExpansionState(tool.IsExpandedByDefault, hasOperatorExpansionState: false);
            }

            foreach (var detail in GetExpandableTranscriptDetails(nested))
            {
                _detailExpansionOverrides.Remove(detail.ExpansionKey);
                ResetNestedDetailExpansionState(detail);
                detail.ResetVolatileState();
                detail.RestoreExpansionState(false, hasOperatorExpansionState: false);
            }
        }
    }

    private void ResetNestedDetailExpansionState(ITurnInlayExpandableTranscriptDetail detail)
    {
        switch (detail)
        {
            case TurnInlayWorkingSpanViewItem working:
                ResetNestedExpansionState(working.Messages);
                break;
            case TurnInlayCompactionSummaryViewItem compactionSummary when compactionSummary.IsExpanded:
                ResetNestedExpansionState(compactionSummary.Messages);
                break;
        }
    }

    public TurnInlayModelOption? GetDefaultModelForProvider(string providerId)
    {
        return _allAvailableModels
            .Where(model => string.Equals(model.ProviderId, providerId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(model => model.DisplayName, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
    }

    public void AdvanceThinkingIndicatorFrame(int frame)
    {
        ThinkingIndicatorDots = new string('.', frame % 3 + 1);
        SyncInlineThinkingIndicator();
    }

    public void ResetThinkingIndicatorFrame()
    {
        ThinkingIndicatorDots = ".";
        SyncInlineThinkingIndicator();
    }

    public void SetStartupInProgress(bool isStarting)
    {
        IsStarting = isStarting;
    }

    private void SyncThinkingIndicator(TurnInlaySessionState state, string statusText, IReadOnlyList<TurnInlayMessage> messages)
    {
        IsThinking = state is TurnInlaySessionState.Initializing
            or TurnInlaySessionState.Running
            or TurnInlaySessionState.WaitingForTool
            or TurnInlaySessionState.Cancelling;

        ThinkingIndicatorText = ResolveThinkingIndicatorText(state, statusText, messages);
    }

    private TurnInlayMessageViewItem? _inlineThinkingIndicatorOwner;

    private void SyncInlineThinkingIndicator(bool transcriptSynced = false)
    {
        var activeMessage = ResolveInlineThinkingIndicatorHost(IsThinking, ThinkingIndicatorText, Messages, transcriptSynced);

        if (!ReferenceEquals(_inlineThinkingIndicatorOwner, activeMessage))
        {
            _inlineThinkingIndicatorOwner?.SetInlineThinkingIndicator(false, ThinkingIndicatorText, ThinkingIndicatorDots);
            _inlineThinkingIndicatorOwner = activeMessage;
        }
        activeMessage?.SetInlineThinkingIndicator(true, ThinkingIndicatorText, ThinkingIndicatorDots);
    }

    private TurnInlayMessageViewItem? ResolveInlineThinkingIndicatorHost(
        bool isThinking,
        string thinkingIndicatorText,
        IReadOnlyList<TurnInlayMessageViewItem> messages,
        bool transcriptSynced)
    {
        if (messages.Count == 0)
        {
            _submittedPromptInlineHostMessageId = null;
            return null;
        }

        if (!isThinking)
        {
            _submittedPromptInlineHostMessageId = null;
            return null;
        }

        var isSubmittingPrompt = string.Equals(thinkingIndicatorText, "Submitting prompt...", StringComparison.Ordinal);
        if (transcriptSynced && isSubmittingPrompt && messages[^1].CanHostPendingPromptActivityIndicator)
        {
            _submittedPromptInlineHostMessageId = messages[^1].Id;
        }

        var pinnedPrompt = ResolvePinnedSubmittedPromptHost(messages);
        if (isSubmittingPrompt)
        {
            return pinnedPrompt;
        }

        var latestMessage = messages[^1];
        if (latestMessage.CanHostPendingPromptActivityIndicator)
        {
            return latestMessage;
        }

        if (pinnedPrompt is not null)
        {
            var pinnedIndex = IndexOfMessage(messages, pinnedPrompt.Id);
            var laterAssistant = pinnedIndex >= 0
                ? messages.Skip(pinnedIndex + 1).LastOrDefault(static message => message.CanHostAssistantActivityIndicator)
                : null;
            if (laterAssistant is null)
            {
                return pinnedPrompt;
            }

            _submittedPromptInlineHostMessageId = null;
            return laterAssistant;
        }

        return messages.LastOrDefault(static message => message.CanHostAssistantActivityIndicator);
    }

    private TurnInlayMessageViewItem? ResolvePinnedSubmittedPromptHost(IReadOnlyList<TurnInlayMessageViewItem> messages)
    {
        if (string.IsNullOrWhiteSpace(_submittedPromptInlineHostMessageId))
        {
            return null;
        }

        var pinned = messages.FirstOrDefault(message => string.Equals(message.Id, _submittedPromptInlineHostMessageId, StringComparison.Ordinal));
        if (pinned?.CanHostPendingPromptActivityIndicator == true)
        {
            return pinned;
        }

        _submittedPromptInlineHostMessageId = null;
        return null;
    }

    private static int IndexOfMessage(IReadOnlyList<TurnInlayMessageViewItem> messages, string messageId)
    {
        for (var index = 0; index < messages.Count; index++)
        {
            if (string.Equals(messages[index].Id, messageId, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    private static string ResolveDisplayStatusText(TurnInlaySessionState state, string statusText, IReadOnlyList<TurnInlayMessage> messages)
    {
        if (string.Equals(statusText, "Waiting for final response", StringComparison.OrdinalIgnoreCase))
        {
            return ResolveActivityStatusTextFromMessages(messages)
                   ?? (state == TurnInlaySessionState.WaitingForTool ? "Using tools" : "Working");
        }

        if (string.Equals(statusText, "Running tools", StringComparison.OrdinalIgnoreCase))
        {
            return "Using tools";
        }

        return statusText;
    }

    private void RaiseStartupOverlayPropertyChanges()
    {
        OnPropertyChanged(nameof(ShowStartupOverlay));
        OnPropertyChanged(nameof(ShowStartupPowerIcon));
        OnPropertyChanged(nameof(ShowStartupProgress));
        OnPropertyChanged(nameof(StartupOverlayTitle));
        OnPropertyChanged(nameof(StartupOverlayDetail));
    }

    private static string ResolveThinkingIndicatorText(TurnInlaySessionState state, string statusText, IReadOnlyList<TurnInlayMessage> messages)
    {
        var displayStatusText = ResolveDisplayStatusText(state, statusText, messages);
        if (!string.IsNullOrWhiteSpace(displayStatusText)
            && !string.Equals(displayStatusText, state.ToString(), StringComparison.OrdinalIgnoreCase)
            && !string.Equals(displayStatusText, "Ready", StringComparison.OrdinalIgnoreCase))
        {
            return displayStatusText;
        }

        return state switch
        {
            TurnInlaySessionState.Initializing => "Starting session",
            TurnInlaySessionState.WaitingForTool => "Using tools",
            TurnInlaySessionState.Cancelling => "Stopping",
            _ => "Thinking",
        };
    }

    private static string? ResolveActivityStatusTextFromMessages(IReadOnlyList<TurnInlayMessage> messages)
    {
        var latestUserIndex = -1;
        for (var index = 0; index < messages.Count; index++)
        {
            if (IsUserAuthoredPromptMessage(messages[index]))
            {
                latestUserIndex = index;
            }
        }

        if (latestUserIndex < 0)
        {
            return null;
        }

        var turnMessages = messages.Skip(latestUserIndex + 1).ToArray();
        for (var index = turnMessages.Length - 1; index >= 0; index--)
        {
            var message = turnMessages[index];

            if (message.Role == TurnInlayMessageRole.Assistant)
            {
                return ResolveAssistantActivityStatusText(message);
            }

            if (IsCompactionActivityMessage(message))
            {
                return "Compacting context";
            }

            if (IsCompactionContinuationMessage(message))
            {
                return "Working";
            }
        }

        return "Starting response";
    }

    private static string ResolveAssistantActivityStatusText(TurnInlayMessage message)
    {
        if (IsCompactionActivityMessage(message))
        {
            return "Compacting context";
        }

        if (HasActiveToolPart(message))
        {
            return "Using tools";
        }

        if (HasToolContinuationEvidence(message))
        {
            return "Working";
        }

        if (HasVisibleAssistantText(message))
        {
            return "Responding";
        }

        if (HasReasoningOnlyActivity(message) || HasReasoningActivity(message))
        {
            return "Thinking";
        }

        return "Working";
    }

    private static bool IsCompactionActivityMessage(TurnInlayMessage message)
    {
        return message.Metadata.IsSummaryMessage
               || message.Parts.OfType<TurnInlayCompactionMessagePart>().Any();
    }

    private static bool IsCompactionContinuationMessage(TurnInlayMessage message)
    {
        return message.Parts
            .OfType<TurnInlayTextMessagePart>()
            .Any(part => part.IsCompactionContinue || part.IsCompactionReplay);
    }

    private static bool HasActiveToolPart(TurnInlayMessage message)
    {
        return message.Parts
            .OfType<TurnInlayToolMessagePart>()
            .Any(part => part.Status is TurnInlayToolStatus.Pending or TurnInlayToolStatus.Running);
    }

    private static bool HasToolContinuationEvidence(TurnInlayMessage message)
    {
        var finishReason = NormalizeToken(message.Metadata.FinishReason);
        return finishReason is "toolcalls" or "toolcall"
               || message.Parts
                   .OfType<TurnInlayToolMessagePart>()
                   .Any(part => part.Status is TurnInlayToolStatus.Completed or TurnInlayToolStatus.Error);
    }

    private static bool HasVisibleAssistantText(TurnInlayMessage message)
    {
        return message.Parts
            .OfType<TurnInlayTextMessagePart>()
            .Any(part => !string.IsNullOrWhiteSpace(part.Text)
                         && !part.IsSynthetic
                         && !part.IsCompactionContinue
                         && !part.IsCompactionReplay);
    }

    private static bool HasReasoningOnlyActivity(TurnInlayMessage message)
    {
        return HasReasoningActivity(message)
               && !HasVisibleAssistantText(message)
               && !message.Parts.OfType<TurnInlayToolMessagePart>().Any();
    }

    private static bool HasReasoningActivity(TurnInlayMessage message)
    {
        return message.Parts
            .OfType<TurnInlayReasoningMessagePart>()
            .Any(part => !string.IsNullOrWhiteSpace(part.Text));
    }

    private static string NormalizeToken(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Trim()
                .Replace("-", string.Empty, StringComparison.Ordinal)
                .Replace("_", string.Empty, StringComparison.Ordinal)
                .Replace(" ", string.Empty, StringComparison.Ordinal)
                .ToLowerInvariant();
    }

    private static TurnInlayQuestionRequestViewItem? BuildQuestionViewItem(
        TurnInlayQuestionRequest? request,
        TurnInlayQuestionRequestViewItem? current)
    {
        if (request is null)
        {
            return null;
        }

        if (current is not null
            && string.Equals(current.SessionId, request.SessionId, StringComparison.Ordinal)
            && string.Equals(current.RequestId, request.RequestId, StringComparison.Ordinal))
        {
            return current;
        }

        return TurnInlayQuestionRequestViewItem.Create(request);
    }

    private void UpdateRenderApplyDiagnostics(
        int projectedCount,
        RenderApplyCounts applyCounts,
        string? beforeTailId,
        int? beforeTailFingerprint,
        double elapsedMilliseconds)
    {
        var afterTail = Messages.LastOrDefault();
        var afterTailFingerprint = afterTail?.HasRenderState == true ? (int?)afterTail.RenderFingerprint : null;
        _lastRenderApplyDiagnostics = new AgentSessionViewRenderApplyDiagnostic(
            projectedCount,
            applyCounts.Applied,
            applyCounts.Changed,
            applyCounts.NoOp,
            afterTail?.Id,
            afterTail?.Role,
            GetDiagnosticTailKind(afterTail),
            afterTail?.PlainText.Length ?? 0,
            string.Equals(beforeTailId, afterTail?.Id, StringComparison.Ordinal) ? beforeTailFingerprint : null,
            afterTailFingerprint,
            beforeTailFingerprint is not null
                && afterTailFingerprint is not null
                && string.Equals(beforeTailId, afterTail?.Id, StringComparison.Ordinal)
                && beforeTailFingerprint == afterTailFingerprint,
            elapsedMilliseconds);
    }

    private readonly HashSet<string> _renderSourceOwners = new(StringComparer.Ordinal);

    private void ReconcileMaterializedPresentationOwners(IReadOnlyList<TurnInlayMessage> projected, IReadOnlySet<string> currentOwners)
    {
        // Render-cache keys include synthetic Working/compaction containers, unlike
        // persisted source-owner keys. Retirement cannot depend on mounted rows:
        // hide has already cleared that map before a source can be removed.
        var renderOwners = currentOwners.Concat(projected.Select(message => message.Id)).ToHashSet(StringComparer.Ordinal);
        var retired = _renderSourceOwners.Where(owner => !renderOwners.Contains(owner)).ToArray();
        if (retired.Length > 0) _ = RetireMessageRenderStatesAsync(retired);
        _renderSourceOwners.Clear();
        _renderSourceOwners.UnionWith(renderOwners);

        PruneMaterializedPresentationOwnerState(owner => !currentOwners.Contains(owner));

        foreach (var key in _detailExpansionOverrides.Keys.ToArray())
        {
            if (!TurnInlayTranscriptProjectionKeys.TryGetPersistentOwnerMessageId(key, out var owner)
                || !currentOwners.Contains(owner))
            {
                _detailExpansionOverrides.Remove(key);
            }
        }
    }

    internal void PrunePhysicallyRetiredPresentationOwners(IReadOnlySet<string>? retiredOwners)
    {
        if (retiredOwners is null || retiredOwners.Count == 0)
        {
            return;
        }

        PruneMaterializedPresentationOwnerState(retiredOwners.Contains);

        foreach (var key in _detailExpansionOverrides.Keys.ToArray())
        {
            if (TurnInlayTranscriptProjectionKeys.TryGetPersistentOwnerMessageId(key, out var owner)
                && retiredOwners.Contains(owner))
            {
                _detailExpansionOverrides.Remove(key);
            }
        }
    }

    private void PruneMaterializedPresentationOwnerState(Func<string, bool> shouldPrune)
    {
        foreach (var tool in Messages.SelectMany(EnumerateToolDetails))
        {
            if (TurnInlayTranscriptProjectionKeys.TryGetPersistentOwnerMessageId(tool.ExpansionKey, out var owner)
                && shouldPrune(owner))
            {
                tool.RestoreExpansionState(tool.IsExpandedByDefault, hasOperatorExpansionState: false);
            }
        }

        foreach (var detail in Messages.SelectMany(EnumerateExpandableTranscriptDetails))
        {
            if (detail.PersistsExpansionState
                && TurnInlayTranscriptProjectionKeys.TryGetPersistentOwnerMessageId(detail.ExpansionKey, out var owner)
                && shouldPrune(owner))
            {
                ResetNestedDetailExpansionState(detail);
                detail.ResetVolatileState();
                detail.RestoreExpansionState(isExpanded: false, hasOperatorExpansionState: false);
            }
        }
    }

    internal void DiscardNestedTranscriptExpansionState(IReadOnlyList<TurnInlayMessageViewItem> messages)
    {
        ResetNestedExpansionState(messages);
    }

    private static bool IsAssistantMessageComplete(TurnInlayMessage message)
    {
        if (message.Role != TurnInlayMessageRole.Assistant)
        {
            return false;
        }

        if (message.Metadata.CompletedAt is not null)
        {
            return true;
        }

        return TurnInlayMessageRenderState.IsAcceptedTerminalFinish(message.Metadata.FinishReason);
    }

    private static string? GetDiagnosticTailKind(TurnInlayMessageViewItem? item)
    {
        if (item is null)
        {
            return null;
        }

        return item.Blocks.Count == 0
            ? "empty"
            : string.Join(",", item.Blocks.Select(static block => block.Kind.ToString()).Distinct(StringComparer.Ordinal));
    }

    private readonly record struct RenderApplyCounts(int Applied, int Changed, int NoOp);

    internal static string? ResolveLiveEmptyAssistantNoticeSuppressionMessageId(
        IReadOnlyList<TurnInlayMessage> projected,
        TurnInlaySessionState sessionState)
    {
        if (!IsLiveAssistantTailState(sessionState) || projected.Count == 0)
        {
            return null;
        }

        var candidate = projected[^1];
        return candidate.Role == TurnInlayMessageRole.Assistant ? candidate.Id : null;
    }

    internal static int ResolveLiveTranscriptMessageIndex(
        IReadOnlyList<TurnInlayMessage> projected,
        TurnInlaySessionState sessionState,
        TurnInlayMessageRenderOptions options)
    {
        if (!IsLiveAssistantTailState(sessionState) || projected.Count == 0)
        {
            return -1;
        }

        for (var index = projected.Count - 1; index >= 0; index--)
        {
            var candidate = projected[index];
            if (candidate.Role != TurnInlayMessageRole.Assistant)
            {
                continue;
            }

            if (IsAssistantMessageComplete(candidate) || options.CompleteFinalOutputMessageIds.Contains(candidate.Id)
                || candidate.Parts.FirstOrDefault() is TurnInlayWorkingSpanMessagePart or TurnInlayCompactionSummaryMessagePart)
            {
                return -1;
            }

            // Live ownership is an execution/completion fact, not a Markdown
            // format flag. Plain text or a disabled Markdown capability must not
            // make settled history wait for a continuously changing live tail.
            return index;
        }

        return -1;
    }

    private static bool IsLiveAssistantTailState(TurnInlaySessionState state)
    {
        return state is TurnInlaySessionState.Initializing
            or TurnInlaySessionState.Running
            or TurnInlaySessionState.WaitingForTool
            or TurnInlaySessionState.Cancelling;
    }

    private void ApplyExpansionOverridesToMessages()
    {
        ApplyExpansionOverridesToMessages(Messages);
    }

    private void ApplyExpansionOverridesToMessages(IEnumerable<TurnInlayMessageViewItem> messages)
    {
        foreach (var message in messages)
        {
            foreach (var detail in message.ToolSegments)
            {
                if (_detailExpansionOverrides.TryGetValue(detail.ExpansionKey, out var state))
                {
                    detail.RestoreExpansionState(state.IsExpanded, hasOperatorExpansionState: true);
                }
                else
                {
                    detail.RestoreExpansionState(detail.IsExpandedByDefault, hasOperatorExpansionState: false);
                }
            }

            foreach (var detail in GetExpandableTranscriptDetails(message))
            {
                if (detail.PersistsExpansionState && _detailExpansionOverrides.TryGetValue(detail.ExpansionKey, out var state))
                {
                    detail.RestoreExpansionState(state.IsExpanded, hasOperatorExpansionState: true);
                }
                else
                {
                    detail.RestoreExpansionState(false, hasOperatorExpansionState: false);
                }

                switch (detail)
                {
                    case TurnInlayWorkingSpanViewItem working:
                        ApplyExpansionOverridesToMessages(working.Messages);
                        break;
                    case TurnInlayCompactionSummaryViewItem compactionSummary when compactionSummary.IsExpanded:
                        ApplyExpansionOverridesToMessages(compactionSummary.Messages);
                        break;
                }
            }
        }
    }

    private static IEnumerable<ITurnInlayExpandableTranscriptDetail> GetExpandableTranscriptDetails(TurnInlayMessageViewItem message)
    {
        return message.Blocks.SelectMany(block => new ITurnInlayExpandableTranscriptDetail?[] { block.Working, block.CompactionSummary, block.GeneratedContext, block.Reasoning })
            .Where(detail => detail is not null)
            .Select(detail => detail!);
    }

    private static IEnumerable<ITurnInlayExpandableTranscriptDetail> EnumerateExpandableTranscriptDetails(TurnInlayMessageViewItem message)
    {
        foreach (var detail in GetExpandableTranscriptDetails(message))
        {
            yield return detail;
            switch (detail)
            {
                case TurnInlayWorkingSpanViewItem working:
                    foreach (var nested in working.Messages.SelectMany(EnumerateExpandableTranscriptDetails))
                    {
                        yield return nested;
                    }

                    break;
                case TurnInlayCompactionSummaryViewItem compactionSummary when compactionSummary.IsExpanded:
                    foreach (var nested in compactionSummary.Messages.SelectMany(EnumerateExpandableTranscriptDetails))
                    {
                        yield return nested;
                    }

                    break;
            }
        }
    }

    private void SyncCapabilities(TurnInlaySessionCapabilities capabilities, TurnInlayFeatureToggles toggles)
    {
        var committedModel = capabilities.CurrentModel;
        _committedContextWindowTokens = capabilities.AvailableModels.FirstOrDefault(model =>
            model.ProviderId == committedModel?.ProviderId && model.ModelId == committedModel?.ModelId)?.ContextWindowTokens;
        ReconcileDraftTarget(capabilities);
        _allAvailableModels = capabilities.AvailableModels
            .OrderBy(model => model.ProviderDisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(model => model.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var providers = _allAvailableModels
            .GroupBy(model => model.ProviderId, StringComparer.OrdinalIgnoreCase)
            .Select(group => new TurnInlayModelProviderViewItem(
                group.Key,
                group.Select(model => model.ProviderDisplayName).FirstOrDefault(name => !string.IsNullOrWhiteSpace(name)) ?? group.Key))
            .OrderBy(provider => provider.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        SyncCollection(AvailableModelProviders, providers);

        var primaryAgents = capabilities.AvailableAgents
            .Where(agent => agent.IsPrimarySelectable)
            .OrderBy(agent => agent.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var mentionableAgents = capabilities.AvailableAgents
            .Where(agent => agent.IsMentionable)
            .OrderBy(agent => agent.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var commands = capabilities.AvailableCommands
            .OrderBy(command => command.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var childSessions = capabilities.ChildSessions
            .OrderBy(sessionReference => sessionReference.DisplayTitle, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var runtimeActions = capabilities.RuntimeActions
            .OrderBy(action => action.Kind)
            .ToArray();
        SyncCollection(AvailablePrimaryAgents, primaryAgents);
        SyncCollection(MentionableAgents, mentionableAgents);
        SyncCollection(AvailableCommands, commands);
        SyncCollection(ChildSessions, childSessions);
        SyncCollection(RuntimeActions, runtimeActions);
        ShowAgentPicker = toggles.ShowAgentPicker && capabilities.SupportsAgentSelection && AvailablePrimaryAgents.Count > 0;
        ShowModelPicker = toggles.ShowModelPicker && capabilities.SupportsModelSelection;
        _allowVariantPicker = toggles.ShowVariantPicker && capabilities.SupportsVariantSelection;
        ShowSlashCommands = toggles.ShowSlashCommands && (capabilities.SupportsSlashCommands || (capabilities.SupportsRuntimeActions && RuntimeActions.Count > 0));
        ShowAgentMentions = toggles.ShowAgentMentions && capabilities.SupportsAgentMentions;
        ShowFileMentions = toggles.ShowFileMentions && capabilities.SupportsFileMentions;
        ShowShellCommands = toggles.ShowShellCommands && capabilities.SupportsShellCommands;
        ShowRuntimeActions = toggles.ShowRuntimeActions && capabilities.SupportsRuntimeActions && RuntimeActions.Count > 0;
        ApplyDraftTarget();
        RefreshContextSizeText();
    }

    private static IReadOnlyList<TurnInlayToolActivityChipViewItem> CreateActiveToolActivityChips(
        TurnInlayTranscriptInput input,
        IReadOnlyList<TurnInlayToolActivity> toolActivities,
        IReadOnlyList<TurnInlaySessionBoundTask> sessionBoundTasks,
        bool showChildSessionNavigation)
    {
        var childSessionsByTaskKey = sessionBoundTasks
            .Where(static task => task.IsActive && task.CanNavigate)
            .ToDictionary(static task => task.TaskKey, static task => task.ChildSession);
        var chips = new List<TurnInlayToolActivityChipViewItem>();
        var transcriptToolKeys = new HashSet<TurnInlayToolKey>();
        var transcriptToolCallIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var (messageId, toolPart) in EnumerateActiveTranscriptToolParts(input.Messages))
        {
            var toolCallId = string.IsNullOrWhiteSpace(toolPart.CallId) ? null : toolPart.CallId.Trim();
            if (!string.IsNullOrWhiteSpace(toolCallId) && !string.IsNullOrWhiteSpace(messageId))
            {
                transcriptToolKeys.Add(new TurnInlayToolKey(messageId.Trim(), toolCallId));
                transcriptToolCallIds.Add(toolCallId);
            }

            TurnInlaySessionReference? childSession = null;
            if (showChildSessionNavigation
                && TurnInlayToolIdentity.Is(toolPart.ToolName, "task")
                && !string.IsNullOrWhiteSpace(messageId)
                && !string.IsNullOrWhiteSpace(toolCallId))
            {
                childSessionsByTaskKey.TryGetValue(
                    new TurnInlaySessionBoundTaskKey(input.SessionId.Trim(), messageId.Trim(), toolCallId),
                    out childSession);
            }

            chips.Add(TurnInlayToolActivityChipViewItem.Create(toolPart, messageId, childSession));
        }

        foreach (var activity in toolActivities.Where(static activity => activity.Status is TurnInlayToolStatus.Pending or TurnInlayToolStatus.Running))
        {
            var activityCallId = string.IsNullOrWhiteSpace(activity.CallId) ? null : activity.CallId.Trim();
            var matchesTranscriptTool = !string.IsNullOrWhiteSpace(activityCallId)
                && (string.IsNullOrWhiteSpace(activity.SourceMessageId)
                    ? transcriptToolCallIds.Contains(activityCallId)
                    : transcriptToolKeys.Contains(new TurnInlayToolKey(activity.SourceMessageId.Trim(), activityCallId)));
            if (matchesTranscriptTool)
            {
                continue;
            }

            chips.Add(TurnInlayToolActivityChipViewItem.Create(activity));
        }

        return chips;
    }

    private static IEnumerable<(string MessageId, TurnInlayToolMessagePart ToolPart)> EnumerateActiveTranscriptToolParts(IReadOnlyList<TurnInlayMessage> messages)
    {
        foreach (var message in messages)
        {
            if (string.IsNullOrWhiteSpace(message.Id))
            {
                continue;
            }

            foreach (var toolPart in message.Parts.OfType<TurnInlayToolMessagePart>())
            {
                if (toolPart.Status is TurnInlayToolStatus.Pending or TurnInlayToolStatus.Running)
                {
                    yield return (message.Id, toolPart);
                }
            }
        }
    }

    internal void RefreshMaterializedToolChildSessionNavigationTargets(
        IReadOnlyList<TurnInlaySessionBoundTask> sessionBoundTasks,
        bool showChildSessionNavigation)
    {
        SyncToolChildSessionNavigationTargets(sessionBoundTasks, showChildSessionNavigation);
    }

    private void SyncToolChildSessionNavigationTargets(
        IReadOnlyList<TurnInlaySessionBoundTask> sessionBoundTasks,
        bool showChildSessionNavigation)
    {
        var childSessionsBySourceToolKey = sessionBoundTasks
            .Where(static task => task.CanNavigate)
            .ToDictionary(static task => CreateSourceToolKey(task.SourceMessageId, task.ToolCallId), static task => task.ChildSession);

        foreach (var tool in Messages.SelectMany(EnumerateToolDetails))
        {
            TurnInlaySessionReference? target = null;
            if (showChildSessionNavigation
                && TurnInlayToolIdentity.Is(tool.ToolName, "task")
                && !string.IsNullOrWhiteSpace(tool.MessageId)
                && !string.IsNullOrWhiteSpace(tool.CallId))
            {
                childSessionsBySourceToolKey.TryGetValue(CreateSourceToolKey(tool.MessageId, tool.CallId), out target);
            }

            tool.SetChildSessionNavigationTarget(target);
        }
    }

    private static TurnInlayToolKey CreateSourceToolKey(string sourceMessageId, string toolCallId)
    {
        return new TurnInlayToolKey(sourceMessageId.Trim(), toolCallId.Trim());
    }

    private static IEnumerable<TurnInlayToolDetailViewItem> EnumerateToolDetails(TurnInlayMessageViewItem message)
    {
        foreach (var tool in message.ToolSegments)
        {
            yield return tool;
        }

        foreach (var nestedMessage in message.Blocks.SelectMany(EnumerateNestedMessages))
        {
            foreach (var tool in EnumerateToolDetails(nestedMessage))
            {
                yield return tool;
            }
        }
    }

    private static IEnumerable<TurnInlayMessageViewItem> EnumerateNestedMessages(TurnInlayTranscriptBlockViewItem block)
    {
        if (block.Working is not null)
        {
            foreach (var message in block.Working.Messages)
            {
                yield return message;
            }
        }

        if (block.CompactionSummary is not null)
        {
            foreach (var message in block.CompactionSummary.Messages)
            {
                yield return message;
            }
        }
    }

    internal TurnInlayTaskTruthViewProjectionFacts ExportTaskTruthViewProjectionDiagnostics(TurnInlayTaskTruthDiagnosticTokenMap tokens)
    {
        var chips = ActiveToolActivityChips.Select((chip, index) =>
        {
            var toolKind = TurnInlayTaskTruthDiagnosticSnapshotBuilder.ClassifyToolName(chip.ToolName);
            var origin = string.IsNullOrWhiteSpace(chip.SourceMessageId) ? "tool-activities-fallback" : "transcript-tool";
            var terminalReason = chip.CanOpenChildSession ? "chip.target-found"
                : origin == "tool-activities-fallback" ? "chip.fallback-no-source-message"
                : toolKind == "task" ? "chip.task-no-session-bound-task"
                : "chip.non-task-status-only";
            return new TurnInlayTaskTruthActiveChipFact(
                index,
                origin,
                tokens.Get("message", chip.SourceMessageId),
                tokens.Get("toolCall", chip.ToolCallId),
                toolKind,
                TurnInlayTaskTruthDiagnosticSnapshotBuilder.NormalizeToolStatusText(chip.StatusText),
                chip.CanOpenChildSession,
                tokens.Get("childSession", chip.ChildSession?.SessionId),
                terminalReason);
        }).ToArray();

        var details = Messages
            .SelectMany(EnumerateToolDetails)
            .Where(static detail => TurnInlayTaskTruthDiagnosticSnapshotBuilder.ClassifyToolName(detail.ToolName) == "task")
            .Select((detail, index) => new TurnInlayTaskTruthTaskDetailFact(
                index,
                tokens.Get("message", detail.MessageId),
                tokens.Get("toolCall", detail.CallId),
                TurnInlayTaskTruthDiagnosticSnapshotBuilder.ClassifyToolName(detail.ToolName),
                TurnInlayTaskTruthDiagnosticSnapshotBuilder.NormalizeToolStatus(detail.Status),
                detail.IsExpanded,
                detail.CanOpenChildSession,
                tokens.Get("childSession", detail.ChildSessionNavigationTarget?.SessionId),
                detail.CanOpenChildSession ? "decoration.target-set" : "decoration.no-session-bound-task"))
            .ToArray();

        return new TurnInlayTaskTruthViewProjectionFacts(chips, details);
    }

    private void SyncMessageRuntimeSourceActions(TurnInlaySessionCapabilities capabilities)
    {
        var forkSourceIds = GetRuntimeActionSourceMessageIds(capabilities, TurnInlayRuntimeActionKind.Fork);
        var revertSourceIds = GetRuntimeActionSourceMessageIds(capabilities, TurnInlayRuntimeActionKind.Undo);
        foreach (var message in EnumeratePresentedMessages(Messages))
        {
            message.SetRuntimeSourceActions(forkSourceIds.Contains(message.Id), revertSourceIds.Contains(message.Id));
        }
    }

    private static HashSet<string> GetRuntimeActionSourceMessageIds(TurnInlaySessionCapabilities capabilities, TurnInlayRuntimeActionKind kind)
    {
        if (!capabilities.SupportsRuntimeActions)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        var option = capabilities.RuntimeActions.FirstOrDefault(action => action.Kind == kind && !action.IsDisabled && action.SupportsSourceMessage);
        return option is null
            ? new HashSet<string>(StringComparer.Ordinal)
            : option.SupportedSourceMessageIds.ToHashSet(StringComparer.Ordinal);
    }

    private void SyncTaskProgress(ITurnInlaySession session, TurnInlayFeatureToggles toggles)
    {
        var items = session.Capabilities.TodoItems;
        if (session is ITurnInlayTaskProgressSession taskProgressSession)
        {
            items = taskProgressSession.TodoItems;
        }

        var rows = items.Select(TurnInlayTodoItemViewItem.Create).ToArray();
        _allTaskProgressRows = rows;
        _currentTaskProgressRow = ResolveCurrentTaskProgressRow(rows);

        var shouldShowTaskProgress = toggles.ShowTaskProgress
            && session.Capabilities.SupportsTaskProgress
            && _currentTaskProgressRow is not null;
        if (!shouldShowTaskProgress)
        {
            IsTaskProgressExpanded = false;
            ShowTaskProgress = false;
            SyncCollection(TaskProgressRows, Array.Empty<TurnInlayTodoItemViewItem>());
            return;
        }

        ShowTaskProgress = true;
        RefreshVisibleTaskProgressRows();
    }

    public void ToggleTaskProgressPanel()
    {
        if (!ShowTaskProgress)
        {
            return;
        }

        IsTaskProgressExpanded = !IsTaskProgressExpanded;
        RefreshVisibleTaskProgressRows();
    }

    private void RefreshVisibleTaskProgressRows()
    {
        var currentRow = _currentTaskProgressRow;
        if (!ShowTaskProgress || currentRow is null)
        {
            SyncCollection(TaskProgressRows, Array.Empty<TurnInlayTodoItemViewItem>());
            return;
        }

        SyncCollection(
            TaskProgressRows,
            IsTaskProgressExpanded
                ? _allTaskProgressRows
                : new[] { currentRow });
    }

    private static TurnInlayTodoItemViewItem? ResolveCurrentTaskProgressRow(IReadOnlyList<TurnInlayTodoItemViewItem> rows)
    {
        return rows.FirstOrDefault(static row => row.IsInProgress)
            ?? rows.FirstOrDefault(static row => !row.IsFinished);
    }

    private void SyncStagedContext(ITurnInlaySession session)
    {
        _stagedContextStatus = session is ITurnInlayStagedContextStatusSession stagedContextSession
            ? stagedContextSession.StagedContextStatus
            : TurnInlayStagedContextStatus.Empty;
        RefreshContextSizeText();
    }

    private long? _committedContextWindowTokens;

    private void RefreshContextSizeText()
    {
        var stagedTokenEstimate = _stagedContextStatus.EstimatedTokenCount;
        if (_contextTokenCount is null && stagedTokenEstimate <= 0)
        {
            ContextSizeText = "--";
            return;
        }

        var totalTokenCount = (_contextTokenCount ?? 0) + stagedTokenEstimate;
        var text = _contextTokenCount is null
            ? $"~{FormatTokenCount(stagedTokenEstimate)} staged"
            : FormatTokenCount(totalTokenCount);
        if (_contextTokenCount is not null && stagedTokenEstimate > 0)
        {
            text = $"{text} (+~{FormatTokenCount(stagedTokenEstimate)} staged)";
        }

        var contextWindow = _committedContextWindowTokens;
        if (contextWindow is > 0)
        {
            var percentage = Math.Clamp((int)Math.Round(totalTokenCount * 100d / contextWindow.Value, MidpointRounding.AwayFromZero), 0, 100);
            if (totalTokenCount > 0 && percentage == 0)
            {
                percentage = 1;
            }

            text = $"{text} ({percentage.ToString(CultureInfo.InvariantCulture)}%)";
        }

        ContextSizeText = text;
    }

    private static long? ExtractLatestContextTokenCount(IEnumerable<TurnInlayMessage> messages)
    {
        foreach (var message in messages.Reverse())
        {
            long? totalCount = null;
            long? inputCount = null;
            foreach (var diagnostic in message.Diagnostics)
            {
                if (IsContextTokenTotalDiagnostic(diagnostic.Key) && TryParseTokenCount(diagnostic.Value, out var total))
                {
                    totalCount = total;
                    break;
                }

                if (inputCount is null && IsContextTokenInputDiagnostic(diagnostic.Key) && TryParseTokenCount(diagnostic.Value, out var input))
                {
                    inputCount = input;
                }
            }

            if (totalCount is not null)
            {
                return totalCount;
            }

            if (inputCount is not null)
            {
                return inputCount;
            }
        }

        return null;
    }

    private static bool IsContextTokenTotalDiagnostic(string key)
    {
        return string.Equals(key, "tokens.total", StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, "total", StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, "total_tokens", StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, "tokens.total_tokens", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsContextTokenInputDiagnostic(string key)
    {
        return string.Equals(key, "input", StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, "tokens.input", StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, "input_tokens", StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, "tokens.input_tokens", StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, "prompt_tokens", StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, "tokens.prompt_tokens", StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryParseTokenCount(string value, out long count)
    {
        if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out count) && count >= 0)
        {
            return true;
        }

        var normalized = value.Replace(",", string.Empty, StringComparison.Ordinal);
        if (double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) && parsed >= 0)
        {
            count = (long)Math.Round(parsed, MidpointRounding.AwayFromZero);
            return true;
        }

        count = 0;
        return false;
    }

    private static string FormatTokenCount(long count)
    {
        if (count >= 1_000_000)
        {
            return $"{FormatCompactNumber(count / 1_000_000d)}M";
        }

        if (count >= 1_000)
        {
            return $"{FormatCompactNumber(count / 1_000d)}K";
        }

        return count.ToString(CultureInfo.InvariantCulture);
    }

    private static string FormatCompactNumber(double value)
    {
        return value >= 10
            ? value.ToString("0", CultureInfo.InvariantCulture)
            : value.ToString("0.#", CultureInfo.InvariantCulture);
    }

    private string CreateRunTargetSummary()
    {
        if (SelectedModel is null)
        {
            return SelectedModelProvider is null
                ? "Model"
                : SelectedModelProvider.DisplayName;
        }

        return TurnInlayModelDisplayFormatter.FormatConnectorModelVariant(
            SelectedModel.ProviderId,
            SelectedModel.ModelId,
            SelectedVariant,
            SelectedModel.ProviderDisplayName,
            SelectedModel.DisplayName) ?? "Model";
    }

    private void SyncProviderModels(string? providerId)
    {
        var providerModels = string.IsNullOrWhiteSpace(providerId)
            ? Array.Empty<TurnInlayModelOption>()
            : _allAvailableModels
                .Where(model => string.Equals(model.ProviderId, providerId, StringComparison.OrdinalIgnoreCase))
                .OrderBy(model => model.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        SyncCollection(AvailableModels, providerModels);
    }

    private void SyncVariants(IReadOnlyList<string> availableVariants, string? currentVariant)
    {
        SyncCollection(AvailableVariants, availableVariants);

        var pickerItems = availableVariants.Count == 0
            ? Array.Empty<TurnInlayVariantPickerItem>()
            : availableVariants
                .Select(static variant => new TurnInlayVariantPickerItem(variant, variant))
                .Prepend(TurnInlayVariantPickerItem.Default)
                .ToArray();
        SyncCollection(AvailableVariantItems, pickerItems);

        SelectedVariant = ResolveAvailableVariant(currentVariant);
        RefreshSelectedVariantItem();
    }

    private string? ResolveAvailableVariant(string? variant)
    {
        var normalized = NormalizeVariant(variant);
        if (normalized is null || AvailableVariants.Count == 0)
        {
            return normalized;
        }

        return AvailableVariants.FirstOrDefault(available => string.Equals(available, normalized, StringComparison.OrdinalIgnoreCase));
    }

    private void RefreshSelectedVariantItem()
    {
        SelectedVariantItem = SelectedVariant is null
            ? AvailableVariantItems.FirstOrDefault(item => item.Variant is null)
            : AvailableVariantItems.FirstOrDefault(item => string.Equals(item.Variant, SelectedVariant, StringComparison.OrdinalIgnoreCase));
    }

    private static string? NormalizeVariant(string? variant)
    {
        return string.IsNullOrWhiteSpace(variant) ? null : variant.Trim();
    }


    private static void SyncCollection<T>(ObservableCollection<T> target, IReadOnlyList<T> source)
    {
        var sharedCount = Math.Min(target.Count, source.Count);
        for (var index = 0; index < sharedCount; index++)
        {
            if (!EqualityComparer<T>.Default.Equals(target[index], source[index]))
            {
                target[index] = source[index];
            }
        }

        while (target.Count > source.Count)
        {
            target.RemoveAt(target.Count - 1);
        }

        for (var index = target.Count; index < source.Count; index++)
        {
            target.Add(source[index]);
        }
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
