using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Controls;

[Flags]
internal enum OpenCodeControlSyncScope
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

internal enum OpenCodePendingInteractionKind
{
    Approval,
    Question,
}

internal readonly record struct OpenCodePendingInteractionIdentity(
    OpenCodePendingInteractionKind Kind,
    string SessionId,
    string RequestId);

internal readonly record struct OpenCodeActionablePendingSnapshot(
    OpenCodeApprovalRequest? Approval,
    OpenCodeQuestionRequest? Question)
{
    public IReadOnlyList<OpenCodePendingInteractionIdentity> Identities
    {
        get
        {
            var identities = new List<OpenCodePendingInteractionIdentity>(2);
            if (Approval is not null)
            {
                identities.Add(OpenCodeControlSubmissionRules.CreatePendingIdentity(Approval));
            }

            if (Question is not null)
            {
                identities.Add(OpenCodeControlSubmissionRules.CreatePendingIdentity(Question));
            }

            return identities;
        }
    }
}

internal static class OpenCodeControlSubmissionRules
{
    public static bool CanSubmitPrompt(OpenCodeSessionState state)
    {
        return state == OpenCodeSessionState.Ready;
    }

    public static bool CanSubmitActiveRunPromptFollowUp(IOpenCodeSession session)
    {
        return session is IOpenCodeActiveRunPromptSession
               && session.Capabilities.SupportsActiveRunPromptFollowUp
               && ResolvePendingApproval(session) is null
               && ResolvePendingQuestion(session) is null
               && session.CanCancel
               && session.State is OpenCodeSessionState.Running or OpenCodeSessionState.WaitingForTool;
    }

    public static OpenCodeApprovalRequest? ResolvePendingApproval(IOpenCodeSession session)
    {
        return ResolveActionablePendingSnapshot(session, allowMutationAffordances: true, allowMonitorChildSessionApprovalActions: false).Approval;
    }

    public static OpenCodeQuestionRequest? ResolvePendingQuestion(IOpenCodeSession session)
    {
        return ResolveActionablePendingSnapshot(session, allowMutationAffordances: true, allowMonitorChildSessionApprovalActions: false).Question;
    }

    public static OpenCodeActionablePendingSnapshot ResolveActionablePendingSnapshot(
        IOpenCodeSession session,
        bool allowMutationAffordances,
        bool allowMonitorChildSessionApprovalActions)
    {
        if (allowMutationAffordances)
        {
            if (session.PendingApproval is not null || session.PendingQuestion is not null)
            {
                return new OpenCodeActionablePendingSnapshot(session.PendingApproval, session.PendingQuestion);
            }

            return session is IOpenCodeRoutedPendingInteractionSession routedSession
                ? new OpenCodeActionablePendingSnapshot(routedSession.RoutedPendingApproval, routedSession.RoutedPendingQuestion)
                : default;
        }

        return allowMonitorChildSessionApprovalActions
            ? new OpenCodeActionablePendingSnapshot(session.PendingApproval, null)
            : default;
    }

    public static HashSet<OpenCodePendingInteractionIdentity> ResolvePresentPendingIdentities(IOpenCodeSession session)
    {
        var identities = new HashSet<OpenCodePendingInteractionIdentity>();
        if (session.PendingApproval is not null)
        {
            identities.Add(CreatePendingIdentity(session.PendingApproval));
        }

        if (session.PendingQuestion is not null)
        {
            identities.Add(CreatePendingIdentity(session.PendingQuestion));
        }

        if (session is IOpenCodeRoutedPendingInteractionSession routedSession)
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

    public static OpenCodePendingInteractionIdentity CreatePendingIdentity(OpenCodeApprovalRequest request)
    {
        return new OpenCodePendingInteractionIdentity(
            OpenCodePendingInteractionKind.Approval,
            request.SessionId,
            request.RequestId);
    }

    public static OpenCodePendingInteractionIdentity CreatePendingIdentity(OpenCodeQuestionRequest request)
    {
        return new OpenCodePendingInteractionIdentity(
            OpenCodePendingInteractionKind.Question,
            request.SessionId,
            request.RequestId);
    }

    public static bool IsRoutedPendingApproval(IOpenCodeSession session, OpenCodeApprovalRequest request)
    {
        return !HasActiveParentPendingInteraction(session)
            && session is IOpenCodeRoutedPendingInteractionSession routedSession
            && SamePendingApproval(routedSession.RoutedPendingApproval, request);
    }

    public static bool IsRoutedPendingQuestion(IOpenCodeSession session, OpenCodeQuestionRequest request)
    {
        return !HasActiveParentPendingInteraction(session)
            && session is IOpenCodeRoutedPendingInteractionSession routedSession
            && SamePendingQuestion(routedSession.RoutedPendingQuestion, request);
    }

    private static bool HasActiveParentPendingInteraction(IOpenCodeSession session)
    {
        return session.PendingApproval is not null || session.PendingQuestion is not null;
    }

    public static bool SamePendingApproval(OpenCodeApprovalRequest? left, OpenCodeApprovalRequest? right)
    {
        return left is not null
            && right is not null
            && string.Equals(left.RequestId, right.RequestId, StringComparison.Ordinal)
            && string.Equals(left.SessionId, right.SessionId, StringComparison.Ordinal);
    }

    private static bool SamePendingQuestion(OpenCodeQuestionRequest? left, OpenCodeQuestionRequest right)
    {
        return left is not null
            && string.Equals(left.RequestId, right.RequestId, StringComparison.Ordinal)
            && string.Equals(left.SessionId, right.SessionId, StringComparison.Ordinal);
    }
}

internal sealed record OpenCodeVariantPickerItem(string DisplayName, string? Variant)
{
    public static OpenCodeVariantPickerItem Default { get; } = new("Default", null);

    public override string ToString() => DisplayName;
}

internal sealed partial class OpenCodeControlViewModel : INotifyPropertyChanged
{
    private const string DefaultTitleText = "OpenCode";
    private readonly Dictionary<string, OpenCodeMessageViewItem> _messagesById = new(StringComparer.Ordinal);
    private readonly Dictionary<string, OpenCodeTranscriptDetailExpansionState> _detailExpansionOverrides = new(StringComparer.Ordinal);
    private readonly List<FrozenTodoTranscriptBlock> _frozenTodoBlocks = new();
    private OpenCodeProjectionDiagnosticSnapshot _lastProjectionDiagnostics = OpenCodeProjectionDiagnosticSnapshot.Empty;
    private OpenCodeControlRenderApplyDiagnostic? _lastRenderApplyDiagnostics;
    private string? _compactionProjectionSessionId;
    private HashSet<string> _compactionProjectionIds = new(StringComparer.Ordinal);
    private string? _todoProjectionSessionId;
    private string? _activeTodoTurnId;
    private FrozenTodoTranscriptBlock? _activeTodoBlock;
    private int _nextFrozenTodoSequence;
    private string _titleText = DefaultTitleText;
    private string _statusText = "Not started";
    private string? _errorText;
    private bool _canCancel;
    private bool _canSubmit;
    private bool _canSubmitActiveRunFollowUp;
    private bool _operatorInputAvailable = true;
    private OpenCodeSessionState _state;
    private OpenCodeApprovalRequest? _pendingApproval;
    private OpenCodeQuestionRequestViewItem? _pendingQuestion;
    private bool _showApprovalsManager;
    private IReadOnlyList<OpenCodeModelOption> _allAvailableModels = Array.Empty<OpenCodeModelOption>();
    private OpenCodeModelProviderViewItem? _selectedModelProvider;
    private OpenCodeModelOption? _selectedModel;
    private OpenCodeAgentOption? _selectedAgent;
    private string? _selectedVariant;
    private OpenCodeVariantPickerItem? _selectedVariantItem;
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
    private IReadOnlyList<OpenCodeTodoItemViewItem> _allTaskProgressRows = Array.Empty<OpenCodeTodoItemViewItem>();
    private OpenCodeTodoItemViewItem? _currentTaskProgressRow;
    private long? _contextTokenCount;
    private OpenCodeStagedContextStatus _stagedContextStatus = OpenCodeStagedContextStatus.Empty;
    private string _contextSizeText = "--";
    private bool _showDiagnostics;
    private bool _showReasoning;
    private bool _showCompactionMarkers;
    private bool _showMessageActions;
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

    public ObservableCollection<OpenCodeMessageViewItem> Messages { get; } = new();

    public ObservableCollection<OpenCodeToolActivity> ToolActivities { get; } = new();

    public ObservableCollection<OpenCodeToolActivityChipViewItem> ActiveToolActivityChips { get; } = new();

    public ObservableCollection<OpenCodeModelProviderViewItem> AvailableModelProviders { get; } = new();

    public ObservableCollection<OpenCodeModelOption> AvailableModels { get; } = new();

    public ObservableCollection<OpenCodeAgentOption> AvailablePrimaryAgents { get; } = new();

    public ObservableCollection<OpenCodeAgentOption> MentionableAgents { get; } = new();

    public ObservableCollection<OpenCodeCommandOption> AvailableCommands { get; } = new();

    public ObservableCollection<OpenCodeSessionReference> ChildSessions { get; } = new();

    public ObservableCollection<OpenCodeRuntimeActionOption> RuntimeActions { get; } = new();

    public ObservableCollection<OpenCodeTodoItemViewItem> TodoItems { get; } = new();

    public ObservableCollection<OpenCodeTodoItemViewItem> TaskProgressRows { get; } = new();

    public ObservableCollection<string> AvailableVariants { get; } = new();

    public ObservableCollection<OpenCodeVariantPickerItem> AvailableVariantItems { get; } = new();

    public ObservableCollection<OpenCodeApprovalReviewItem> ApprovalReviewItems { get; } = new();

    public ObservableCollection<OpenCodeApprovalHistoryRecord> ApprovalHistoryRecords { get; } = new();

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
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorText);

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

    public OpenCodeSessionState State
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

    public OpenCodeApprovalRequest? PendingApproval
    {
        get => _pendingApproval;
        private set
        {
            if (SetField(ref _pendingApproval, value))
            {
                OnPropertyChanged(nameof(HasPendingApproval));
                OnPropertyChanged(nameof(HasNoPendingApproval));
                OnPropertyChanged(nameof(ApprovalPatternsText));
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

    public OpenCodeQuestionRequestViewItem? PendingQuestion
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

    public OpenCodeModelProviderViewItem? SelectedModelProvider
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

    public OpenCodeModelOption? SelectedModel
    {
        get => _selectedModel;
        set
        {
            if (SetField(ref _selectedModel, value))
            {
                RefreshContextSizeText();
                OnPropertyChanged(nameof(RunTargetSummary));
            }
        }
    }

    public OpenCodeAgentOption? SelectedAgent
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

    public OpenCodeVariantPickerItem? SelectedVariantItem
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

    internal OpenCodeControlRenderApplyDiagnostic? LastRenderApplyDiagnostics => _lastRenderApplyDiagnostics;

    public bool ShowDiagnostics
    {
        get => _showDiagnostics;
        private set => SetField(ref _showDiagnostics, value);
    }

    public bool ShowReasoning
    {
        get => _showReasoning;
        private set => SetField(ref _showReasoning, value);
    }

    public bool ShowCompactionMarkers
    {
        get => _showCompactionMarkers;
        private set => SetField(ref _showCompactionMarkers, value);
    }

    public bool ShowMessageActions
    {
        get => _showMessageActions;
        private set => SetField(ref _showMessageActions, value);
    }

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

    public bool ShowStartupOverlay => IsStarting || State == OpenCodeSessionState.Uninitialized;

    public bool ShowStartupPowerIcon => ShowStartupOverlay && !IsStarting && State == OpenCodeSessionState.Uninitialized;

    public bool ShowStartupProgress => IsStarting || State != OpenCodeSessionState.Uninitialized;

    public string StartupOverlayTitle => IsStarting || State != OpenCodeSessionState.Uninitialized ? "Starting OpenCode" : "OpenCode not started";

    public string StartupOverlayDetail => IsStarting
        || State != OpenCodeSessionState.Uninitialized
        ? "Preparing the runtime and connecting the control."
        : "Use the host start control when you are ready to bring this session online.";

    public void SetControlStatus(string statusText, string? errorText)
    {
        StatusText = statusText;
        ErrorText = errorText;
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
        IOpenCodeSession session,
        OpenCodeControlSyncScope scope,
        IReadOnlyList<OpenCodeSessionBoundTask> sessionBoundTasks,
        OpenCodeFeatureToggles toggles,
        bool diagnosticsEnabled,
        bool allowUserInput,
        bool allowMutationAffordances,
        bool allowMonitorChildSessionApprovalActions,
        string? fixedHeaderTitle)
    {
        if (scope == OpenCodeControlSyncScope.None)
        {
            return;
        }

        OperatorInputAvailable = allowUserInput;

        if (scope.HasFlag(OpenCodeControlSyncScope.State))
        {
            StatusText = ResolveDisplayStatusText(session.State, session.StatusText, session.Messages);
            CanCancel = allowMutationAffordances && session.CanCancel;
            CanSubmitActiveRunFollowUp = allowUserInput && OpenCodeControlSubmissionRules.CanSubmitActiveRunPromptFollowUp(session);
            CanSubmit = allowUserInput
                && (OpenCodeControlSubmissionRules.CanSubmitPrompt(session.State) || CanSubmitActiveRunFollowUp);
            State = session.State;
            SyncThinkingIndicator(session.State, session.StatusText, session.Messages);
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.State)
            || scope.HasFlag(OpenCodeControlSyncScope.Transcript)
            || scope.HasFlag(OpenCodeControlSyncScope.Capabilities))
        {
            SyncStagedContext(session);
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.Title))
        {
            TitleText = ResolveTitleText(session.Title, fixedHeaderTitle);
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.Error))
        {
            ErrorText = session.LastError;
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.Approval) || scope.HasFlag(OpenCodeControlSyncScope.Question))
        {
            var actionablePending = OpenCodeControlSubmissionRules.ResolveActionablePendingSnapshot(
                session,
                allowMutationAffordances,
                allowMonitorChildSessionApprovalActions);
            PendingApproval = actionablePending.Approval;
            ShowPendingApprovalDebugCopy = allowMonitorChildSessionApprovalActions && OpenCodeControlSubmissionRules.SamePendingApproval(session.PendingApproval, PendingApproval);
            PendingQuestion = BuildQuestionViewItem(actionablePending.Question, PendingQuestion);
        }

        var requiresFullMessageSync = scope.HasFlag(OpenCodeControlSyncScope.Transcript)
            || scope.HasFlag(OpenCodeControlSyncScope.State)
            || scope.HasFlag(OpenCodeControlSyncScope.TaskProgress)
            || scope.HasFlag(OpenCodeControlSyncScope.Capabilities);
        if (requiresFullMessageSync)
        {
            SyncMessages(session, GetWorkBoundaries(session), sessionBoundTasks, toggles, diagnosticsEnabled);
        }
        else if (scope.HasFlag(OpenCodeControlSyncScope.ToolActivity))
        {
            SyncTaskActivityTranscriptRows(session, GetWorkBoundaries(session), sessionBoundTasks, toggles, diagnosticsEnabled);
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.ToolActivity))
        {
            SyncCollection(ToolActivities, session.ToolActivities);
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.Transcript)
            || scope.HasFlag(OpenCodeControlSyncScope.ToolActivity)
            || scope.HasFlag(OpenCodeControlSyncScope.Capabilities))
        {
            var showChildSessionNavigation = toggles.ShowChildSessions;
            SyncToolChildSessionNavigationTargets(sessionBoundTasks, showChildSessionNavigation);
            SyncCollection(ActiveToolActivityChips, CreateActiveToolActivityChips(session, sessionBoundTasks, showChildSessionNavigation));
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.TaskProgress) && !scope.HasFlag(OpenCodeControlSyncScope.Capabilities))
        {
            SyncTaskProgress(session, toggles);
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.Capabilities))
        {
            SyncCapabilities(session, toggles, diagnosticsEnabled, sessionBoundTasks);
            SyncTaskProgress(session, toggles);
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.Transcript) || scope.HasFlag(OpenCodeControlSyncScope.Capabilities))
        {
            SyncMessageRuntimeSourceActions(session);
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.State) || scope.HasFlag(OpenCodeControlSyncScope.Transcript))
        {
            SyncInlineThinkingIndicator(scope.HasFlag(OpenCodeControlSyncScope.Transcript));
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

    public OpenCodeMessageViewItem? GetMessage(string? messageId)
    {
        return messageId is not null && _messagesById.TryGetValue(messageId, out var message)
            ? message
            : null;
    }

    public OpenCodeQuestionResponse? BuildQuestionResponse()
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

    public void SetApprovalHistoryRecords(IEnumerable<OpenCodeApprovalHistoryRecord> records)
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

    public void UpsertApprovalHistoryRecord(OpenCodeApprovalHistoryRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        var existing = ApprovalHistoryRecords.FirstOrDefault(item => string.Equals(item.RequestId, record.RequestId, StringComparison.Ordinal));
        if (existing is not null)
        {
            ApprovalHistoryRecords.Remove(existing);
        }

        var insertIndex = 0;
        while (insertIndex < ApprovalHistoryRecords.Count && ApprovalHistoryRecords[insertIndex].RecordedAtUtc > record.RecordedAtUtc)
        {
            insertIndex++;
        }

        ApprovalHistoryRecords.Insert(insertIndex, record);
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
            ApprovalReviewItems.Add(OpenCodeApprovalReviewItem.ForPending(PendingApproval));
        }

        foreach (var record in ApprovalHistoryRecords)
        {
            ApprovalReviewItems.Add(OpenCodeApprovalReviewItem.ForHistory(record));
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

    public OpenCodeTranscriptPresentationState? ExportTranscriptPresentationState()
    {
        var statesByKey = _detailExpansionOverrides
            .Where(state => OpenCodeTranscriptProjectionKeys.IsPersistentExpansionKey(state.Key))
            .ToDictionary(state => state.Key, state => state.Value, StringComparer.Ordinal);
        foreach (var detail in Messages.SelectMany(EnumerateToolDetails))
        {
            if (detail.HasOperatorExpansionState && OpenCodeTranscriptProjectionKeys.IsPersistentExpansionKey(detail.ExpansionKey))
            {
                statesByKey[detail.ExpansionKey] = new OpenCodeTranscriptDetailExpansionState(
                    detail.ExpansionKey,
                    detail.IsExpanded,
                    DateTimeOffset.UtcNow);
            }
        }

        foreach (var detail in Messages.SelectMany(EnumerateExpandableTranscriptDetails))
        {
            if (detail.PersistsExpansionState
                && detail.HasOperatorExpansionState
                && OpenCodeTranscriptProjectionKeys.IsPersistentExpansionKey(detail.ExpansionKey))
            {
                statesByKey[detail.ExpansionKey] = new OpenCodeTranscriptDetailExpansionState(
                    detail.ExpansionKey,
                    detail.IsExpanded,
                    DateTimeOffset.UtcNow);
            }
        }

        var states = statesByKey.Values
            .OrderBy(state => state.DetailKey, StringComparer.Ordinal)
            .ToArray();

        return states.Length == 0
            ? null
            : new OpenCodeTranscriptPresentationState(states);
    }

    public void ImportTranscriptPresentationState(OpenCodeTranscriptPresentationState? state)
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

        var tools = Messages.SelectMany(EnumerateToolDetails).ToArray();
        var canonicalImportedKeys = new HashSet<string>(StringComparer.Ordinal);
        var promotedAliasTargets = new HashSet<string>(StringComparer.Ordinal);
        var ambiguousAliasTargets = new HashSet<string>(StringComparer.Ordinal);
        foreach (var detailState in state.DetailExpansionStates)
        {
            if (OpenCodeTranscriptProjectionKeys.IsPersistentExpansionKey(detailState.DetailKey))
            {
                _detailExpansionOverrides[detailState.DetailKey] = detailState;
                canonicalImportedKeys.Add(detailState.DetailKey);
                continue;
            }

            if (!detailState.IsExpanded || !OpenCodeTranscriptProjectionKeys.IsLegacyToolExpansionKey(detailState.DetailKey))
            {
                continue;
            }

            var matches = tools
                .Where(tool => tool.LegacyExpansionKeys.Contains(detailState.DetailKey, StringComparer.Ordinal))
                .ToArray();
            if (matches.Length != 1)
            {
                continue;
            }

            var canonicalKey = matches[0].ExpansionKey;
            if (canonicalImportedKeys.Contains(canonicalKey))
            {
                continue;
            }

            if (!promotedAliasTargets.Add(canonicalKey))
            {
                ambiguousAliasTargets.Add(canonicalKey);
                continue;
            }

            _detailExpansionOverrides[canonicalKey] = detailState with { DetailKey = canonicalKey };
        }

        foreach (var ambiguousKey in ambiguousAliasTargets)
        {
            if (!canonicalImportedKeys.Contains(ambiguousKey))
            {
                _detailExpansionOverrides.Remove(ambiguousKey);
            }
        }

        ApplyExpansionOverridesToMessages();
    }

    internal static OpenCodeTranscriptPresentationState? PrepareTranscriptPresentationStateImport(
        OpenCodeTranscriptPresentationState? state)
    {
        if (state is null)
        {
            return null;
        }

        if (state.DetailExpansionStates is null || state.DetailExpansionStates.Count > 2_048)
        {
            throw new InvalidDataException("Transcript presentation state exceeds the safe entry limit.");
        }

        var prepared = new OpenCodeTranscriptDetailExpansionState[state.DetailExpansionStates.Count];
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

        return new OpenCodeTranscriptPresentationState(prepared);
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

    public void SetToolDetailExpansion(OpenCodeToolDetailViewItem detail, bool isExpanded)
    {
        ArgumentNullException.ThrowIfNull(detail);
        detail.RestoreExpansionState(isExpanded, hasOperatorExpansionState: true);
        if (OpenCodeTranscriptProjectionKeys.IsPersistentExpansionKey(detail.ExpansionKey))
        {
            _detailExpansionOverrides[detail.ExpansionKey] = new OpenCodeTranscriptDetailExpansionState(
                detail.ExpansionKey,
                isExpanded,
                DateTimeOffset.UtcNow);
        }
    }

    public void SetTranscriptDetailExpansion(IOpenCodeExpandableTranscriptDetail detail, bool isExpanded)
    {
        ArgumentNullException.ThrowIfNull(detail);
        if (detail is OpenCodeCompactionSummaryViewItem compactionSummary)
        {
            SetCompactionSummaryExpansion(compactionSummary, isExpanded);
            return;
        }

        if (!isExpanded)
        {
            ResetNestedDetailExpansionState(detail);
            detail.ResetVolatileState();
        }

        detail.RestoreExpansionState(isExpanded, hasOperatorExpansionState: true);
        if (detail.PersistsExpansionState && OpenCodeTranscriptProjectionKeys.IsPersistentExpansionKey(detail.ExpansionKey))
        {
            _detailExpansionOverrides[detail.ExpansionKey] = new OpenCodeTranscriptDetailExpansionState(
                detail.ExpansionKey,
                isExpanded,
                DateTimeOffset.UtcNow);
        }
    }

    private void SetCompactionSummaryExpansion(OpenCodeCompactionSummaryViewItem target, bool isExpanded)
    {
        foreach (var summary in Messages
                     .SelectMany(message => message.Blocks)
                     .Select(block => block.CompactionSummary)
                     .Where(summary => summary is not null)
                     .Select(summary => summary!))
        {
            if (!ReferenceEquals(summary, target) && summary.IsExpanded)
            {
                ResetNestedExpansionState(summary.Messages);
                summary.ResetVolatileState();
                summary.RestoreExpansionState(false, hasOperatorExpansionState: false);
            }
        }

        if (!isExpanded)
        {
            ResetNestedExpansionState(target.Messages);
            target.ResetVolatileState();
        }

        target.RestoreExpansionState(isExpanded, hasOperatorExpansionState: true);
        _detailExpansionOverrides.Remove(target.ExpansionKey);
    }

    private void ResetNestedExpansionState(IReadOnlyList<OpenCodeMessageViewItem> messages)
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

    private void ResetNestedDetailExpansionState(IOpenCodeExpandableTranscriptDetail detail)
    {
        switch (detail)
        {
            case OpenCodeWorkingSpanViewItem working:
                ResetNestedExpansionState(working.Messages);
                break;
            case OpenCodeCompactionSummaryViewItem compactionSummary when compactionSummary.IsExpanded:
                ResetNestedExpansionState(compactionSummary.Messages);
                break;
        }
    }

    public OpenCodeModelOption? GetDefaultModelForProvider(string providerId)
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

    private void SyncThinkingIndicator(OpenCodeSessionState state, string statusText, IReadOnlyList<OpenCodeMessage> messages)
    {
        IsThinking = state is OpenCodeSessionState.Initializing
            or OpenCodeSessionState.Running
            or OpenCodeSessionState.WaitingForTool
            or OpenCodeSessionState.Cancelling;

        ThinkingIndicatorText = ResolveThinkingIndicatorText(state, statusText, messages);
    }

    private void SyncInlineThinkingIndicator(bool transcriptSynced = false)
    {
        var activeMessage = ResolveInlineThinkingIndicatorHost(IsThinking, ThinkingIndicatorText, Messages, transcriptSynced);

        foreach (var message in Messages)
        {
            message.SetInlineThinkingIndicator(
                ReferenceEquals(message, activeMessage),
                ThinkingIndicatorText,
                ThinkingIndicatorDots);
        }
    }

    private OpenCodeMessageViewItem? ResolveInlineThinkingIndicatorHost(
        bool isThinking,
        string thinkingIndicatorText,
        IReadOnlyList<OpenCodeMessageViewItem> messages,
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

    private OpenCodeMessageViewItem? ResolvePinnedSubmittedPromptHost(IReadOnlyList<OpenCodeMessageViewItem> messages)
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

    private static int IndexOfMessage(IReadOnlyList<OpenCodeMessageViewItem> messages, string messageId)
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

    private static string ResolveDisplayStatusText(OpenCodeSessionState state, string statusText, IReadOnlyList<OpenCodeMessage> messages)
    {
        if (string.Equals(statusText, "Waiting for final response", StringComparison.OrdinalIgnoreCase))
        {
            return ResolveActivityStatusTextFromMessages(messages)
                   ?? (state == OpenCodeSessionState.WaitingForTool ? "Using tools" : "Working");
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

    private static string ResolveThinkingIndicatorText(OpenCodeSessionState state, string statusText, IReadOnlyList<OpenCodeMessage> messages)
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
            OpenCodeSessionState.Initializing => "Starting session",
            OpenCodeSessionState.WaitingForTool => "Using tools",
            OpenCodeSessionState.Cancelling => "Stopping",
            _ => "Thinking",
        };
    }

    private static string? ResolveActivityStatusTextFromMessages(IReadOnlyList<OpenCodeMessage> messages)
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

            if (message.Role == OpenCodeMessageRole.Assistant)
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

    private static string ResolveAssistantActivityStatusText(OpenCodeMessage message)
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

    private static bool IsCompactionActivityMessage(OpenCodeMessage message)
    {
        return message.Metadata.IsSummaryMessage
               || message.Parts.OfType<OpenCodeCompactionMessagePart>().Any();
    }

    private static bool IsCompactionContinuationMessage(OpenCodeMessage message)
    {
        return message.Parts
            .OfType<OpenCodeTextMessagePart>()
            .Any(part => part.IsCompactionContinue || part.IsCompactionReplay);
    }

    private static bool HasActiveToolPart(OpenCodeMessage message)
    {
        return message.Parts
            .OfType<OpenCodeToolMessagePart>()
            .Any(part => part.Status is OpenCodeToolStatus.Pending or OpenCodeToolStatus.Running);
    }

    private static bool HasToolContinuationEvidence(OpenCodeMessage message)
    {
        var finishReason = NormalizeToken(message.Metadata.FinishReason);
        return finishReason is "toolcalls" or "toolcall"
               || message.Parts
                   .OfType<OpenCodeToolMessagePart>()
                   .Any(part => part.Status is OpenCodeToolStatus.Completed or OpenCodeToolStatus.Error);
    }

    private static bool HasVisibleAssistantText(OpenCodeMessage message)
    {
        return message.Parts
            .OfType<OpenCodeTextMessagePart>()
            .Any(part => !string.IsNullOrWhiteSpace(part.Text)
                         && !part.IsSynthetic
                         && !part.IsCompactionContinue
                         && !part.IsCompactionReplay);
    }

    private static bool HasReasoningOnlyActivity(OpenCodeMessage message)
    {
        return HasReasoningActivity(message)
               && !HasVisibleAssistantText(message)
               && !message.Parts.OfType<OpenCodeToolMessagePart>().Any();
    }

    private static bool HasReasoningActivity(OpenCodeMessage message)
    {
        return message.Parts
            .OfType<OpenCodeReasoningMessagePart>()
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

    private static OpenCodeQuestionRequestViewItem? BuildQuestionViewItem(
        OpenCodeQuestionRequest? request,
        OpenCodeQuestionRequestViewItem? current)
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

        return OpenCodeQuestionRequestViewItem.Create(request);
    }

    private void SyncMessages(
        IOpenCodeSession session,
        IReadOnlyList<OpenCodeTranscriptWorkBoundary> workBoundaries,
        IReadOnlyList<OpenCodeSessionBoundTask> sessionBoundTasks,
        OpenCodeFeatureToggles toggles,
        bool diagnosticsEnabled)
    {
        var source = session.Messages;
        var capabilities = session.Capabilities;
        var sessionState = session.State;
        var queuedUserMessageIds = GetQueuedUserMessageIds(source, sessionState);
        var renderOptions = OpenCodeMessageRenderOptions.Create(capabilities, toggles, diagnosticsEnabled, GetCompleteFinalOutputMessageIds(workBoundaries));
        var projected = ProjectTranscriptWindow(session, source, workBoundaries, renderOptions);
        renderOptions = renderOptions with
        {
            QueuedUserMessageIds = queuedUserMessageIds,
            ReplacementContext = OpenCodeTranscriptToolReplacementContext.Create(session, projected, CanShowTaskProgress(toggles, capabilities), sessionBoundTasks),
        };
        var suppressEmptyAssistantNoticeMessageId = ResolveLiveEmptyAssistantNoticeSuppressionMessageId(projected, sessionState);
        var streamingMarkdownMessageId = session is IOpenCodeTranscriptWindowSession
            ? null
            : ResolveStreamingMarkdownMessageId(projected, sessionState, renderOptions);
        ResetTranscriptSupplementStateIfSessionChanged(session.SessionId);
        ClearTodoProjectionBlocks();
        var beforeTail = Messages.LastOrDefault();
        var beforeTailId = beforeTail?.Id;
        var beforeTailFingerprint = beforeTail?.HasRenderState == true ? (int?)beforeTail.RenderFingerprint : null;
        var stopwatch = Stopwatch.StartNew();
        RenderApplyCounts applyCounts;
        string applyMode;

        if (HasSameMessageOrder(projected))
        {
            applyMode = "in-place";
            applyCounts = ApplyProjectedMessages(projected, renderOptions, suppressEmptyAssistantNoticeMessageId, streamingMarkdownMessageId);
        }
        else if (IsAppendOnlyProjection(projected))
        {
            applyMode = "append";
            applyCounts = AppendProjectedMessages(projected, renderOptions, suppressEmptyAssistantNoticeMessageId, streamingMarkdownMessageId);
        }
        else
        {
            applyMode = "rebuild";
            applyCounts = RebuildProjectedMessages(projected, renderOptions, suppressEmptyAssistantNoticeMessageId, streamingMarkdownMessageId);
        }

        stopwatch.Stop();
        UpdateRenderApplyDiagnostics(projected.Count, applyCounts, beforeTailId, beforeTailFingerprint, stopwatch.Elapsed.TotalMilliseconds);

        _lastProjectionDiagnostics = BuildProjectionDiagnostics(source, workBoundaries, projected, renderOptions, new OpenCodeDiagnosticCaptureOptions());
        RecordCompactionProjectionIncident(session, projected, applyMode);
        _contextTokenCount = ExtractLatestContextTokenCount(source);
        TrimExpansionOverridesToCurrentTranscript();
        RefreshContextSizeText();
    }

    private void RecordCompactionProjectionIncident(
        IOpenCodeSession session,
        IReadOnlyList<OpenCodeMessage> projected,
        string applyMode)
    {
        if (session is not OpenCodeRuntimeSession runtime || runtime.CurrentCompactionIncident is not { } incident)
        {
            return;
        }

        if (!string.Equals(_compactionProjectionSessionId, session.SessionId, StringComparison.Ordinal))
        {
            _compactionProjectionSessionId = session.SessionId;
            _compactionProjectionIds = new HashSet<string>(StringComparer.Ordinal);
        }

        var nextIds = projected
            .Where(static message => message.Parts.Any(static part => part is OpenCodeCompactionSummaryMessagePart))
            .Select(static message => message.Id)
            .ToHashSet(StringComparer.Ordinal);
        var removed = _compactionProjectionIds.Except(nextIds, StringComparer.Ordinal).ToArray();
        var restored = nextIds.Except(_compactionProjectionIds, StringComparer.Ordinal).ToArray();
        var window = session is IOpenCodeTranscriptWindowSession windowSession
            ? windowSession.TranscriptWindow
            : null;
        incident.Record("control.projection", "applied", new Dictionary<string, object?>
        {
            ["mode"] = applyMode,
            ["windowStatus"] = window?.Status ?? OpenCodeTranscriptWindowStatus.Stale,
            ["descriptors"] = window?.ArchiveDescriptors.Count ?? 0,
            ["projectedCompactionsBefore"] = _compactionProjectionIds.Count,
            ["projectedCompactionsAfter"] = nextIds.Count,
            ["removed"] = removed.Length,
            ["restored"] = restored.Length,
        });
        foreach (var row in removed)
        {
            incident.Record("control.projection", "row-removed", new Dictionary<string, object?>
            {
                ["rowToken"] = incident.Opaque("row", row),
            });
        }

        foreach (var row in restored)
        {
            incident.Record("control.projection", "row-restored", new Dictionary<string, object?>
            {
                ["rowToken"] = incident.Opaque("row", row),
            });
        }

        _compactionProjectionIds = nextIds;
    }

    private void SyncTaskActivityTranscriptRows(
        IOpenCodeSession session,
        IReadOnlyList<OpenCodeTranscriptWorkBoundary> workBoundaries,
        IReadOnlyList<OpenCodeSessionBoundTask> sessionBoundTasks,
        OpenCodeFeatureToggles toggles,
        bool diagnosticsEnabled)
    {
        // UI thread required: applies render state to existing bound transcript rows.
        var source = session.Messages;
        var capabilities = session.Capabilities;
        var sessionState = session.State;
        var queuedUserMessageIds = GetQueuedUserMessageIds(source, sessionState);
        var renderOptions = OpenCodeMessageRenderOptions.Create(capabilities, toggles, diagnosticsEnabled, GetCompleteFinalOutputMessageIds(workBoundaries));
        var projected = ProjectTranscriptWindow(session, source, workBoundaries, renderOptions);
        if (!HasSameMessageOrder(projected))
        {
            SyncMessages(session, workBoundaries, sessionBoundTasks, toggles, diagnosticsEnabled);
            return;
        }

        renderOptions = renderOptions with
        {
            QueuedUserMessageIds = queuedUserMessageIds,
            ReplacementContext = OpenCodeTranscriptToolReplacementContext.Create(session, projected, CanShowTaskProgress(toggles, capabilities), sessionBoundTasks),
        };
        var suppressEmptyAssistantNoticeMessageId = ResolveLiveEmptyAssistantNoticeSuppressionMessageId(projected, sessionState);
        var streamingMarkdownMessageId = session is IOpenCodeTranscriptWindowSession
            ? null
            : ResolveStreamingMarkdownMessageId(projected, sessionState, renderOptions);
        var beforeTail = Messages.LastOrDefault();
        var beforeTailId = beforeTail?.Id;
        var beforeTailFingerprint = beforeTail?.HasRenderState == true ? (int?)beforeTail.RenderFingerprint : null;
        var stopwatch = Stopwatch.StartNew();
        var applied = 0;
        var changed = 0;

        foreach (var message in projected)
        {
            if (string.IsNullOrEmpty(renderOptions.ReplacementContext.GetMessageFingerprint(message))
                || !_messagesById.TryGetValue(message.Id, out var item))
            {
                continue;
            }

            applied++;
            if (item.Apply(GetOrCreateRenderState(
                message,
                renderOptions,
                ShouldSuppressEmptyAssistantNotice(message, suppressEmptyAssistantNoticeMessageId),
                ShouldUseStreamingMarkdown(message, streamingMarkdownMessageId))))
            {
                changed++;
            }
        }

        stopwatch.Stop();
        UpdateRenderApplyDiagnostics(
            projected.Count,
            new RenderApplyCounts(applied, changed, applied - changed),
            beforeTailId,
            beforeTailFingerprint,
            stopwatch.Elapsed.TotalMilliseconds);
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
        _lastRenderApplyDiagnostics = new OpenCodeControlRenderApplyDiagnostic(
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

    private IReadOnlyList<OpenCodeMessage> ProjectTranscriptSupplements(
        IOpenCodeSession session,
        IReadOnlyList<OpenCodeMessage> projected,
        OpenCodeFeatureToggles toggles,
        IReadOnlySet<string> queuedUserMessageIds)
    {
        ResetTranscriptSupplementStateIfSessionChanged(session.SessionId);
        var result = projected.ToList();
        var source = session.Messages;
        var todoItems = GetTaskProgressItems(session);
        var canShowTaskProgress = CanShowTaskProgress(toggles, session.Capabilities);
        if (canShowTaskProgress)
        {
            var todoContext = ResolveTodoContext(session, source, projected, queuedUserMessageIds);
            var activeTodo = CreateActiveTodoBlock(todoContext, todoItems);
            activeTodo = UpdateTodoFreezeState(activeTodo, todoContext?.TurnId);

            foreach (var frozen in _frozenTodoBlocks.OrderBy(block => block.Sequence))
            {
                InsertAfterAnchor(result, frozen.AnchorMessageId, frozen.Message);
            }

            if (activeTodo is not null)
            {
                InsertAfterAnchor(result, activeTodo.AnchorMessageId, activeTodo.Message);
            }
        }
        else
        {
            ClearTodoProjectionBlocks();
        }

        foreach (var activity in CreateActiveActivityMessages(session, toggles))
        {
            result.Add(activity);
        }

        return result;
    }

    private static bool CanShowTaskProgress(OpenCodeFeatureToggles toggles, OpenCodeSessionCapabilities capabilities)
    {
        return toggles.ShowTaskProgress && capabilities.SupportsTaskProgress;
    }

    private void ResetTranscriptSupplementStateIfSessionChanged(string? sessionId)
    {
        var normalizedSessionId = string.IsNullOrWhiteSpace(sessionId) ? string.Empty : sessionId.Trim();
        if (string.Equals(_todoProjectionSessionId, normalizedSessionId, StringComparison.Ordinal))
        {
            return;
        }

        _todoProjectionSessionId = normalizedSessionId;
        _activeTodoTurnId = null;
        _activeTodoBlock = null;
        _frozenTodoBlocks.Clear();
        _nextFrozenTodoSequence = 0;
    }

    private void ClearTodoProjectionBlocks()
    {
        _activeTodoTurnId = null;
        _activeTodoBlock = null;
        _frozenTodoBlocks.Clear();
        _nextFrozenTodoSequence = 0;
    }

    private FrozenTodoTranscriptBlock? CreateActiveTodoBlock(
        TodoProjectionContext? context,
        IReadOnlyList<OpenCodeTodoItem> todoItems)
    {
        if (context is null
            || todoItems.Count == 0)
        {
            return null;
        }

        var messageId = OpenCodeTranscriptProjectionKeys.CreateTodoBlockMessageId(context.Value.ProjectionKey);
        var message = new OpenCodeMessage(
            messageId,
            OpenCodeMessageRole.Assistant,
            DateTimeOffset.UnixEpoch,
            [new OpenCodeTodoBlockMessagePart(todoItems)],
            new OpenCodeMessageMetadata(null, null),
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.None);
        return new FrozenTodoTranscriptBlock(
            context.Value.ProjectionKey,
            context.Value.TurnId,
            context.Value.AnchorMessageId,
            context.Value.HasFreshCurrentTurnSignal,
            CreateTodoItemsFingerprint(todoItems),
            message,
            _nextFrozenTodoSequence);
    }

    private FrozenTodoTranscriptBlock? UpdateTodoFreezeState(FrozenTodoTranscriptBlock? activeTodo, string? currentTurnId)
    {
        var previousActiveTodo = _activeTodoBlock;
        var turnChanged = previousActiveTodo is not null
            && !string.IsNullOrWhiteSpace(currentTurnId)
            && !string.Equals(_activeTodoTurnId, currentTurnId, StringComparison.Ordinal);
        if (turnChanged
            && previousActiveTodo is not null
            && _frozenTodoBlocks.All(block => !string.Equals(block.Message.Id, previousActiveTodo.Message.Id, StringComparison.Ordinal)))
        {
            _frozenTodoBlocks.Add(previousActiveTodo with { Sequence = _nextFrozenTodoSequence++ });
        }

        if (activeTodo is null)
        {
            return null;
        }

        if (turnChanged
            && previousActiveTodo is not null
            && string.Equals(activeTodo.Fingerprint, previousActiveTodo.Fingerprint, StringComparison.Ordinal)
            && !activeTodo.HasFreshCurrentTurnSignal)
        {
            return null;
        }

        _activeTodoTurnId = activeTodo.TurnId;
        _activeTodoBlock = activeTodo;
        return activeTodo;
    }

    private static TodoProjectionContext? ResolveTodoContext(
        IOpenCodeSession session,
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyList<OpenCodeMessage> projected,
        IReadOnlySet<string> queuedUserMessageIds)
    {
        var latestNonQueuedMessageIndex = -1;
        for (var index = source.Count - 1; index >= 0; index--)
        {
            if (!queuedUserMessageIds.Contains(source[index].Id))
            {
                latestNonQueuedMessageIndex = index;
                break;
            }
        }

        var latestUserIndex = -1;
        for (var index = latestNonQueuedMessageIndex; index >= 0; index--)
        {
            if (source[index].Role == OpenCodeMessageRole.User
                && !queuedUserMessageIds.Contains(source[index].Id)
                && IsRealPromptMessage(source[index]))
            {
                latestUserIndex = index;
                break;
            }
        }

        var turnId = latestUserIndex >= 0
            ? source[latestUserIndex].Id
            : string.IsNullOrWhiteSpace(session.SessionId) ? null : session.SessionId.Trim();
        if (string.IsNullOrWhiteSpace(turnId) && source.Count == 0)
        {
            return null;
        }

        for (var messageIndex = latestNonQueuedMessageIndex; messageIndex >= Math.Max(0, latestUserIndex); messageIndex--)
        {
            var message = source[messageIndex];
            foreach (var toolPart in message.Parts.OfType<OpenCodeToolMessagePart>().Reverse())
            {
                if (IsTodoWriteToolName(toolPart.ToolName))
                {
                    var callKey = string.IsNullOrWhiteSpace(toolPart.CallId) ? "unknown" : toolPart.CallId.Trim();
                    var projectedAnchor = ResolveProjectedAnchorMessageId(message.Id, projected);
                    return new TodoProjectionContext(
                        OpenCodeTranscriptProjectionKeys.CreateTodoToolContextKey(message.Id, callKey),
                        turnId ?? message.Id,
                        projectedAnchor ?? message.Id,
                        projectedAnchor is not null);
                }
            }
        }

        var anchor = latestNonQueuedMessageIndex >= 0 ? source[latestNonQueuedMessageIndex].Id : turnId;
        var projectedFallbackAnchor = anchor is null
            ? projected.LastOrDefault()?.Id
            : ResolveProjectedAnchorMessageId(anchor, projected) ?? projected.LastOrDefault()?.Id ?? anchor;
        return string.IsNullOrWhiteSpace(anchor)
            ? null
            : new TodoProjectionContext(OpenCodeTranscriptProjectionKeys.CreateTodoTurnContextKey(turnId ?? anchor), turnId ?? anchor, projectedFallbackAnchor ?? anchor, false);
    }

    private static string? ResolveProjectedAnchorMessageId(string? rawAnchorMessageId, IReadOnlyList<OpenCodeMessage> projected)
    {
        if (string.IsNullOrWhiteSpace(rawAnchorMessageId))
        {
            return null;
        }

        foreach (var message in projected)
        {
            if (string.Equals(message.Id, rawAnchorMessageId, StringComparison.Ordinal))
            {
                return message.Id;
            }
        }

        foreach (var message in projected)
        {
            if (message.Parts.OfType<OpenCodeWorkingSpanMessagePart>().Any(part => part.Messages.Any(hidden => string.Equals(hidden.Id, rawAnchorMessageId, StringComparison.Ordinal))))
            {
                return message.Id;
            }
        }

        return null;
    }

    private static string CreateTodoItemsFingerprint(IReadOnlyList<OpenCodeTodoItem> items)
    {
        var builder = new StringBuilder();
        builder.Append(items.Count.ToString(CultureInfo.InvariantCulture));
        foreach (var item in items)
        {
            AppendFingerprintValue(builder, item.Content);
            AppendFingerprintValue(builder, ((int)item.Status).ToString(CultureInfo.InvariantCulture));
            AppendFingerprintValue(builder, ((int)item.Priority).ToString(CultureInfo.InvariantCulture));
            AppendFingerprintValue(builder, item.RawStatus);
            AppendFingerprintValue(builder, item.RawPriority);
        }

        return builder.ToString();
    }

    private static void AppendFingerprintValue(StringBuilder builder, string? value)
    {
        value ??= string.Empty;
        builder.Append('|');
        builder.Append(value.Length.ToString(CultureInfo.InvariantCulture));
        builder.Append(':');
        builder.Append(value);
    }

    private static bool IsTodoWriteToolName(string? toolName)
    {
        if (string.IsNullOrWhiteSpace(toolName))
        {
            return false;
        }

        return OpenCodeToolIdentity.Is(toolName, "todowrite");
    }

    private static IReadOnlyList<OpenCodeTodoItem> GetTaskProgressItems(IOpenCodeSession session)
    {
        return session is IOpenCodeTaskProgressSession taskProgressSession
            ? taskProgressSession.TodoItems
            : session.Capabilities.TodoItems;
    }

    private static IReadOnlyList<OpenCodeMessage> CreateActiveActivityMessages(IOpenCodeSession session, OpenCodeFeatureToggles toggles)
    {
        if (!toggles.ShowTaskProgress || !session.Capabilities.SupportsTaskProgress)
        {
            return Array.Empty<OpenCodeMessage>();
        }

        if (session.State is not (OpenCodeSessionState.Running or OpenCodeSessionState.WaitingForTool))
        {
            return Array.Empty<OpenCodeMessage>();
        }

        var messages = new List<OpenCodeMessage>();
        // Task activity is rendered only through the canonical SessionBoundTasks projection.
        foreach (var activity in session.ToolActivities
                     .Where(static activity => activity.Status is OpenCodeToolStatus.Pending or OpenCodeToolStatus.Running)
                     .GroupBy(static activity => new OpenCodeToolKey(activity.SourceMessageId ?? string.Empty, activity.CallId))
                     .Select(static group => group.OrderBy(item => item.Timestamp).Last())
                     .OrderBy(static activity => activity.Timestamp))
        {
            if (IsTaskToolName(activity.ToolName))
            {
                continue;
            }

            var title = string.IsNullOrWhiteSpace(activity.Title) ? FormatToolName(activity.ToolName) : activity.Title.Trim();
            var activityMessageId = string.IsNullOrWhiteSpace(activity.SourceMessageId)
                ? OpenCodeTranscriptProjectionKeys.CreateActivityMessageId($"fallback-{activity.Timestamp.UtcTicks.ToString(CultureInfo.InvariantCulture)}", activity.CallId)
                : OpenCodeTranscriptProjectionKeys.CreateActivityMessageId(activity.SourceMessageId, activity.CallId);
            messages.Add(CreateActivityMessage(
                activityMessageId,
                "Tool",
                title,
                FormatToolStatus(activity.Status),
                activity.Summary));
        }

        return messages;
    }

    private static OpenCodeMessage CreateActivityMessage(string activityKey, string kind, string title, string statusText, string? detailText)
    {
        return new OpenCodeMessage(
            activityKey.StartsWith(OpenCodeTranscriptProjectionKeys.SyntheticActivityMessagePrefix, StringComparison.Ordinal)
                ? activityKey
                : OpenCodeTranscriptProjectionKeys.CreateActivityMessageId(activityKey),
            OpenCodeMessageRole.Assistant,
            DateTimeOffset.UnixEpoch,
            [new OpenCodeActivityRowMessagePart(kind, title, statusText, string.IsNullOrWhiteSpace(detailText) ? null : detailText.Trim())],
            new OpenCodeMessageMetadata(null, null),
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.None);
    }

    private static bool IsTaskToolName(string? toolName)
    {
        return OpenCodeToolIdentity.Is(toolName, "task");
    }

    private static string FormatToolName(string? toolName)
    {
        return string.IsNullOrWhiteSpace(toolName) ? "tool" : toolName.Trim();
    }

    private static string FormatToolStatus(OpenCodeToolStatus status)
    {
        return status switch
        {
            OpenCodeToolStatus.Pending => "Pending",
            OpenCodeToolStatus.Running => "Running",
            OpenCodeToolStatus.Completed => "Completed",
            OpenCodeToolStatus.Error => "Error",
            _ => status.ToString(),
        };
    }

    private static void InsertAfterAnchor(List<OpenCodeMessage> messages, string? anchorMessageId, OpenCodeMessage message)
    {
        if (messages.Any(existing => string.Equals(existing.Id, message.Id, StringComparison.Ordinal)))
        {
            return;
        }

        var anchorIndex = string.IsNullOrWhiteSpace(anchorMessageId)
            ? -1
            : messages.FindLastIndex(existing => string.Equals(existing.Id, anchorMessageId, StringComparison.Ordinal));
        if (anchorIndex < 0)
        {
            messages.Add(message);
            return;
        }

        messages.Insert(anchorIndex + 1, message);
    }

    private readonly record struct TodoProjectionContext(string ProjectionKey, string TurnId, string AnchorMessageId, bool HasFreshCurrentTurnSignal);

    private sealed record FrozenTodoTranscriptBlock(string ProjectionKey, string TurnId, string AnchorMessageId, bool HasFreshCurrentTurnSignal, string Fingerprint, OpenCodeMessage Message, int Sequence);

    private static IReadOnlySet<string> GetQueuedUserMessageIds(
        IReadOnlyList<OpenCodeMessage> messages,
        OpenCodeSessionState sessionState)
    {
        if (sessionState is not (OpenCodeSessionState.Running or OpenCodeSessionState.WaitingForTool)
            || messages.Count == 0)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        var nextAssistantIndexes = new int[messages.Count];
        var nextAssistantIndex = -1;
        for (var index = messages.Count - 1; index >= 0; index--)
        {
            nextAssistantIndexes[index] = nextAssistantIndex;
            if (messages[index].Role == OpenCodeMessageRole.Assistant)
            {
                nextAssistantIndex = index;
            }
        }

        var latestUnfinishedAssistantIndex = -1;
        var queuedIds = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < messages.Count; index++)
        {
            var message = messages[index];
            if (message.Role == OpenCodeMessageRole.Assistant)
            {
                latestUnfinishedAssistantIndex = IsAssistantMessageComplete(message) ? -1 : index;
                continue;
            }

            if (message.Role == OpenCodeMessageRole.User
                && latestUnfinishedAssistantIndex >= 0
                && nextAssistantIndexes[index] < 0
                && IsRealPromptMessage(message))
            {
                queuedIds.Add(message.Id);
            }
        }

        return queuedIds;
    }

    private static bool IsAssistantMessageComplete(OpenCodeMessage message)
    {
        if (message.Role != OpenCodeMessageRole.Assistant)
        {
            return false;
        }

        if (message.Metadata.CompletedAt is not null)
        {
            return true;
        }

        return OpenCodeMessageRenderState.IsAcceptedTerminalFinish(message.Metadata.FinishReason);
    }

    private static bool IsRealPromptMessage(OpenCodeMessage message)
    {
        return message.Parts.OfType<OpenCodeFileMessagePart>().Any()
               || message.Parts.OfType<OpenCodeTextMessagePart>().Any(static part =>
                   !string.IsNullOrWhiteSpace(part.Text)
                   && !part.IsSynthetic
                   && !part.IsCompactionContinue
                   && !part.IsCompactionReplay
                   && (!part.Metadata.TryGetValue("source", out var source)
                       || !string.Equals(source, "host_visible_context", StringComparison.Ordinal)));
    }

    private bool HasSameMessageOrder(IReadOnlyList<OpenCodeMessage> projected)
    {
        if (Messages.Count != projected.Count)
        {
            return false;
        }

        for (var index = 0; index < projected.Count; index++)
        {
            if (!string.Equals(Messages[index].Id, projected[index].Id, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private bool IsAppendOnlyProjection(IReadOnlyList<OpenCodeMessage> projected)
    {
        if (Messages.Count > projected.Count)
        {
            return false;
        }

        for (var index = 0; index < Messages.Count; index++)
        {
            if (!string.Equals(Messages[index].Id, projected[index].Id, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private RenderApplyCounts ApplyProjectedMessages(
        IReadOnlyList<OpenCodeMessage> projected,
        OpenCodeMessageRenderOptions renderOptions,
        string? suppressEmptyAssistantNoticeMessageId,
        string? streamingMarkdownMessageId)
    {
        var changed = 0;
        for (var index = 0; index < projected.Count; index++)
        {
            var message = projected[index];
            if (Messages[index].Apply(GetOrCreateRenderState(
                message,
                renderOptions,
                ShouldSuppressEmptyAssistantNotice(message, suppressEmptyAssistantNoticeMessageId),
                ShouldUseStreamingMarkdown(message, streamingMarkdownMessageId))))
            {
                changed++;
            }
        }

        return new RenderApplyCounts(projected.Count, changed, projected.Count - changed);
    }

    private RenderApplyCounts AppendProjectedMessages(
        IReadOnlyList<OpenCodeMessage> projected,
        OpenCodeMessageRenderOptions renderOptions,
        string? suppressEmptyAssistantNoticeMessageId,
        string? streamingMarkdownMessageId)
    {
        var counts = ApplyProjectedMessages(projected.Take(Messages.Count).ToArray(), renderOptions, suppressEmptyAssistantNoticeMessageId, streamingMarkdownMessageId);

        for (var index = Messages.Count; index < projected.Count; index++)
        {
            var message = projected[index];
            Messages.Add(GetOrCreateMessageViewItem(
                message,
                renderOptions,
                ShouldSuppressEmptyAssistantNotice(message, suppressEmptyAssistantNoticeMessageId),
                ShouldUseStreamingMarkdown(message, streamingMarkdownMessageId)));
            counts = counts with
            {
                Applied = counts.Applied + 1,
                Changed = counts.Changed + 1,
            };
        }

        return counts;
    }

    private RenderApplyCounts RebuildProjectedMessages(
        IReadOnlyList<OpenCodeMessage> projected,
        OpenCodeMessageRenderOptions renderOptions,
        string? suppressEmptyAssistantNoticeMessageId,
        string? streamingMarkdownMessageId)
    {
        var projectedIds = projected.Select(message => message.Id).ToHashSet(StringComparer.Ordinal);
        var changed = 0;
        var next = new OpenCodeMessageViewItem[projected.Count];
        for (var index = 0; index < projected.Count; index++)
        {
            var message = projected[index];
            next[index] = GetOrCreateMessageViewItem(
                message,
                renderOptions,
                ShouldSuppressEmptyAssistantNotice(message, suppressEmptyAssistantNoticeMessageId),
                ShouldUseStreamingMarkdown(message, streamingMarkdownMessageId),
                out var itemChanged);
            if (itemChanged)
            {
                changed++;
            }
        }

        foreach (var staleId in _messagesById.Keys.Where(id => !projectedIds.Contains(id)).ToArray())
        {
            _ = RetireMessageRenderStatesAsync([staleId]);
            _messagesById.Remove(staleId);
        }

        Messages.Clear();
        foreach (var message in next)
        {
            Messages.Add(message);
        }

        return new RenderApplyCounts(projected.Count, changed, projected.Count - changed);
    }

    private OpenCodeMessageViewItem GetOrCreateMessageViewItem(
        OpenCodeMessage message,
        OpenCodeMessageRenderOptions renderOptions,
        bool suppressEmptyAssistantNotice,
        bool useStreamingMarkdown)
    {
        return GetOrCreateMessageViewItem(message, renderOptions, suppressEmptyAssistantNotice, useStreamingMarkdown, out _);
    }

    private OpenCodeMessageViewItem GetOrCreateMessageViewItem(
        OpenCodeMessage message,
        OpenCodeMessageRenderOptions renderOptions,
        bool suppressEmptyAssistantNotice,
        bool useStreamingMarkdown,
        out bool changed)
    {
        if (!_messagesById.TryGetValue(message.Id, out var item))
        {
            item = new OpenCodeMessageViewItem(message.Id);
            _messagesById[message.Id] = item;
        }

        changed = item.Apply(GetOrCreateRenderState(message, renderOptions, suppressEmptyAssistantNotice, useStreamingMarkdown));
        return item;
    }

    private static string? GetDiagnosticTailKind(OpenCodeMessageViewItem? item)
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

    private static string? ResolveLiveEmptyAssistantNoticeSuppressionMessageId(
        IReadOnlyList<OpenCodeMessage> projected,
        OpenCodeSessionState sessionState)
    {
        if (!IsLiveAssistantTailState(sessionState) || projected.Count == 0)
        {
            return null;
        }

        for (var index = projected.Count - 1; index >= 0; index--)
        {
            var candidate = projected[index];
            if (IsSyntheticTranscriptSupplement(candidate))
            {
                continue;
            }

            return candidate.Role == OpenCodeMessageRole.Assistant ? candidate.Id : null;
        }

        return null;
    }

    private static string? ResolveStreamingMarkdownMessageId(
        IReadOnlyList<OpenCodeMessage> projected,
        OpenCodeSessionState sessionState,
        OpenCodeMessageRenderOptions options)
    {
        if (!options.ShowMarkdown || !IsLiveAssistantTailState(sessionState) || projected.Count == 0)
        {
            return null;
        }

        for (var index = projected.Count - 1; index >= 0; index--)
        {
            var candidate = projected[index];
            if (IsSyntheticTranscriptSupplement(candidate))
            {
                continue;
            }

            if (candidate.Role != OpenCodeMessageRole.Assistant)
            {
                continue;
            }

            if (IsAssistantMessageComplete(candidate))
            {
                return null;
            }

            return candidate.Parts.OfType<OpenCodeTextMessagePart>().Any(static part => part.Format == OpenCodeTextFormat.Markdown && !string.IsNullOrWhiteSpace(part.Text))
                ? candidate.Id
                : null;
        }

        return null;
    }

    private static bool ShouldUseStreamingMarkdown(OpenCodeMessage message, string? streamingMarkdownMessageId)
    {
        return streamingMarkdownMessageId is not null
               && string.Equals(message.Id, streamingMarkdownMessageId, StringComparison.Ordinal);
    }

    private static bool IsSyntheticTranscriptSupplement(OpenCodeMessage message)
    {
        return OpenCodeTranscriptProjectionKeys.IsSyntheticTodoBlockMessageId(message.Id)
            || OpenCodeTranscriptProjectionKeys.IsSyntheticActivityMessageId(message.Id);
    }

    private static bool IsLiveAssistantTailState(OpenCodeSessionState state)
    {
        return state is OpenCodeSessionState.Initializing
            or OpenCodeSessionState.Running
            or OpenCodeSessionState.WaitingForTool
            or OpenCodeSessionState.Cancelling;
    }

    private static bool ShouldSuppressEmptyAssistantNotice(OpenCodeMessage message, string? suppressMessageId)
    {
        return suppressMessageId is not null
            && string.Equals(message.Id, suppressMessageId, StringComparison.Ordinal);
    }

    private void ApplyExpansionOverridesToMessages()
    {
        ApplyExpansionOverridesToMessages(Messages);
    }

    private void ApplyExpansionOverridesToMessages(IEnumerable<OpenCodeMessageViewItem> messages)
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
                    case OpenCodeWorkingSpanViewItem working:
                        ApplyExpansionOverridesToMessages(working.Messages);
                        break;
                    case OpenCodeCompactionSummaryViewItem compactionSummary when compactionSummary.IsExpanded:
                        ApplyExpansionOverridesToMessages(compactionSummary.Messages);
                        break;
                }
            }
        }
    }

    private void TrimExpansionOverridesToCurrentTranscript()
    {
        if (_detailExpansionOverrides.Count == 0)
        {
            return;
        }

        var currentKeys = Messages
            .SelectMany(EnumerateToolDetails)
            .Select(detail => detail.ExpansionKey)
            .Concat(Messages
                .SelectMany(EnumerateExpandableTranscriptDetails)
                .Where(detail => detail.PersistsExpansionState)
                .Select(detail => detail.ExpansionKey))
            .Where(OpenCodeTranscriptProjectionKeys.IsPersistentExpansionKey)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var key in _detailExpansionOverrides.Keys.ToArray())
        {
            if (!OpenCodeTranscriptProjectionKeys.IsPersistentExpansionKey(key) || !currentKeys.Contains(key))
            {
                _detailExpansionOverrides.Remove(key);
            }
        }
    }

    private static IEnumerable<IOpenCodeExpandableTranscriptDetail> GetExpandableTranscriptDetails(OpenCodeMessageViewItem message)
    {
        return message.Blocks.SelectMany(block => new IOpenCodeExpandableTranscriptDetail?[] { block.Working, block.CompactionSummary, block.GeneratedContext, block.Reasoning })
            .Where(detail => detail is not null)
            .Select(detail => detail!);
    }

    private static IEnumerable<IOpenCodeExpandableTranscriptDetail> EnumerateExpandableTranscriptDetails(OpenCodeMessageViewItem message)
    {
        foreach (var detail in GetExpandableTranscriptDetails(message))
        {
            yield return detail;
            switch (detail)
            {
                case OpenCodeWorkingSpanViewItem working:
                    foreach (var nested in working.Messages.SelectMany(EnumerateExpandableTranscriptDetails))
                    {
                        yield return nested;
                    }

                    break;
                case OpenCodeCompactionSummaryViewItem compactionSummary when compactionSummary.IsExpanded:
                    foreach (var nested in compactionSummary.Messages.SelectMany(EnumerateExpandableTranscriptDetails))
                    {
                        yield return nested;
                    }

                    break;
            }
        }
    }

    private void SyncCapabilities(
        IOpenCodeSession session,
        OpenCodeFeatureToggles toggles,
        bool diagnosticsEnabled,
        IReadOnlyList<OpenCodeSessionBoundTask> sessionBoundTasks)
    {
        _allAvailableModels = session.Capabilities.AvailableModels
            .OrderBy(model => model.ProviderDisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(model => model.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var providers = _allAvailableModels
            .GroupBy(model => model.ProviderId, StringComparer.OrdinalIgnoreCase)
            .Select(group => new OpenCodeModelProviderViewItem(
                group.Key,
                group.Select(model => model.ProviderDisplayName).FirstOrDefault(name => !string.IsNullOrWhiteSpace(name)) ?? group.Key))
            .OrderBy(provider => provider.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        SyncCollection(AvailableModelProviders, providers);

        var selectedProviderId = session.Capabilities.CurrentModel?.ProviderId
            ?? providers.FirstOrDefault()?.ProviderId;
        if (selectedProviderId is not null && !providers.Any(provider => string.Equals(provider.ProviderId, selectedProviderId, StringComparison.OrdinalIgnoreCase)))
        {
            selectedProviderId = providers.FirstOrDefault()?.ProviderId;
        }

        SelectedModelProvider = selectedProviderId is null
            ? null
            : AvailableModelProviders.FirstOrDefault(provider => string.Equals(provider.ProviderId, selectedProviderId, StringComparison.OrdinalIgnoreCase));

        SyncProviderModels(SelectedModelProvider?.ProviderId);

        SelectedModel = session.Capabilities.CurrentModel is null
            ? null
            : AvailableModels.FirstOrDefault(model =>
                string.Equals(model.ProviderId, session.Capabilities.CurrentModel.ProviderId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(model.ModelId, session.Capabilities.CurrentModel.ModelId, StringComparison.OrdinalIgnoreCase));

        SyncVariants(session.Capabilities.AvailableVariants, session.Capabilities.CurrentVariant);
        var primaryAgents = session.Capabilities.AvailableAgents
            .Where(agent => agent.IsPrimarySelectable)
            .OrderBy(agent => agent.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var mentionableAgents = session.Capabilities.AvailableAgents
            .Where(agent => agent.IsMentionable)
            .OrderBy(agent => agent.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var commands = session.Capabilities.AvailableCommands
            .OrderBy(command => command.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var childSessions = session.Capabilities.ChildSessions
            .OrderBy(sessionReference => sessionReference.DisplayTitle, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var runtimeActions = session.Capabilities.RuntimeActions
            .OrderBy(action => action.Kind)
            .ToArray();
        SyncCollection(AvailablePrimaryAgents, primaryAgents);
        SyncCollection(MentionableAgents, mentionableAgents);
        SyncCollection(AvailableCommands, commands);
        SyncCollection(ChildSessions, childSessions);
        SyncCollection(RuntimeActions, runtimeActions);
        SelectedAgent = string.IsNullOrWhiteSpace(session.Capabilities.CurrentAgent)
            ? AvailablePrimaryAgents.FirstOrDefault()
            : AvailablePrimaryAgents.FirstOrDefault(agent => string.Equals(agent.Name, session.Capabilities.CurrentAgent, StringComparison.OrdinalIgnoreCase));
        ShowAgentPicker = toggles.ShowAgentPicker && session.Capabilities.SupportsAgentSelection && AvailablePrimaryAgents.Count > 0;
        ShowModelPicker = toggles.ShowModelPicker && session.Capabilities.SupportsModelSelection;
        ShowVariantPicker = toggles.ShowVariantPicker && session.Capabilities.SupportsVariantSelection;
        ShowSlashCommands = toggles.ShowSlashCommands && (session.Capabilities.SupportsSlashCommands || (session.Capabilities.SupportsRuntimeActions && RuntimeActions.Count > 0));
        ShowAgentMentions = toggles.ShowAgentMentions && session.Capabilities.SupportsAgentMentions;
        ShowFileMentions = toggles.ShowFileMentions && session.Capabilities.SupportsFileMentions;
        ShowShellCommands = toggles.ShowShellCommands && session.Capabilities.SupportsShellCommands;
        ShowRuntimeActions = toggles.ShowRuntimeActions && session.Capabilities.SupportsRuntimeActions && RuntimeActions.Count > 0;
        ShowDiagnostics = toggles.ShowDiagnostics && diagnosticsEnabled && session.Capabilities.SupportsDiagnostics;
        ShowReasoning = toggles.ShowReasoning && session.Capabilities.SupportsReasoning;
        ShowCompactionMarkers = toggles.ShowCompactionMarkers && session.Capabilities.SupportsCompactionMarkers;
        ShowMessageActions = toggles.ShowMessageActions && session.Capabilities.SupportsMessageActions;
        RefreshContextSizeText();
    }

    private static IReadOnlyList<OpenCodeToolActivityChipViewItem> CreateActiveToolActivityChips(
        IOpenCodeSession session,
        IReadOnlyList<OpenCodeSessionBoundTask> sessionBoundTasks,
        bool showChildSessionNavigation)
    {
        var childSessionsByTaskKey = sessionBoundTasks
            .Where(static task => task.IsActive && task.CanNavigate)
            .ToDictionary(static task => task.TaskKey, static task => task.ChildSession);
        var chips = new List<OpenCodeToolActivityChipViewItem>();
        var transcriptToolKeys = new HashSet<OpenCodeToolKey>();
        var transcriptToolCallIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var (messageId, toolPart) in EnumerateActiveTranscriptToolParts(session.Messages))
        {
            var toolCallId = string.IsNullOrWhiteSpace(toolPart.CallId) ? null : toolPart.CallId.Trim();
            if (!string.IsNullOrWhiteSpace(toolCallId) && !string.IsNullOrWhiteSpace(messageId))
            {
                transcriptToolKeys.Add(new OpenCodeToolKey(messageId.Trim(), toolCallId));
                transcriptToolCallIds.Add(toolCallId);
            }

            OpenCodeSessionReference? childSession = null;
            if (showChildSessionNavigation
                && OpenCodeToolIdentity.Is(toolPart.ToolName, "task")
                && !string.IsNullOrWhiteSpace(messageId)
                && !string.IsNullOrWhiteSpace(toolCallId))
            {
                childSessionsByTaskKey.TryGetValue(
                    new OpenCodeSessionBoundTaskKey(session.SessionId.Trim(), messageId.Trim(), toolCallId),
                    out childSession);
            }

            chips.Add(OpenCodeToolActivityChipViewItem.Create(toolPart, messageId, childSession));
        }

        foreach (var activity in session.ToolActivities.Where(static activity => activity.Status is OpenCodeToolStatus.Pending or OpenCodeToolStatus.Running))
        {
            var activityCallId = string.IsNullOrWhiteSpace(activity.CallId) ? null : activity.CallId.Trim();
            var matchesTranscriptTool = !string.IsNullOrWhiteSpace(activityCallId)
                && (string.IsNullOrWhiteSpace(activity.SourceMessageId)
                    ? transcriptToolCallIds.Contains(activityCallId)
                    : transcriptToolKeys.Contains(new OpenCodeToolKey(activity.SourceMessageId.Trim(), activityCallId)));
            if (matchesTranscriptTool)
            {
                continue;
            }

            chips.Add(OpenCodeToolActivityChipViewItem.Create(activity));
        }

        return chips;
    }

    private static IEnumerable<(string MessageId, OpenCodeToolMessagePart ToolPart)> EnumerateActiveTranscriptToolParts(IReadOnlyList<OpenCodeMessage> messages)
    {
        foreach (var message in messages)
        {
            if (string.IsNullOrWhiteSpace(message.Id))
            {
                continue;
            }

            foreach (var toolPart in message.Parts.OfType<OpenCodeToolMessagePart>())
            {
                if (toolPart.Status is OpenCodeToolStatus.Pending or OpenCodeToolStatus.Running)
                {
                    yield return (message.Id, toolPart);
                }
            }
        }
    }

    internal void RefreshMaterializedToolChildSessionNavigationTargets(
        IReadOnlyList<OpenCodeSessionBoundTask> sessionBoundTasks,
        bool showChildSessionNavigation)
    {
        SyncToolChildSessionNavigationTargets(sessionBoundTasks, showChildSessionNavigation);
    }

    private void SyncToolChildSessionNavigationTargets(
        IReadOnlyList<OpenCodeSessionBoundTask> sessionBoundTasks,
        bool showChildSessionNavigation)
    {
        var childSessionsBySourceToolKey = sessionBoundTasks
            .Where(static task => task.CanNavigate)
            .ToDictionary(static task => CreateSourceToolKey(task.SourceMessageId, task.ToolCallId), static task => task.ChildSession);

        foreach (var tool in Messages.SelectMany(EnumerateToolDetails))
        {
            OpenCodeSessionReference? target = null;
            if (showChildSessionNavigation
                && OpenCodeToolIdentity.Is(tool.ToolName, "task")
                && !string.IsNullOrWhiteSpace(tool.MessageId)
                && !string.IsNullOrWhiteSpace(tool.CallId))
            {
                childSessionsBySourceToolKey.TryGetValue(CreateSourceToolKey(tool.MessageId, tool.CallId), out target);
            }

            tool.SetChildSessionNavigationTarget(target);
        }
    }

    private static OpenCodeToolKey CreateSourceToolKey(string sourceMessageId, string toolCallId)
    {
        return new OpenCodeToolKey(sourceMessageId.Trim(), toolCallId.Trim());
    }

    private static IEnumerable<OpenCodeToolDetailViewItem> EnumerateToolDetails(OpenCodeMessageViewItem message)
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

    private static IEnumerable<OpenCodeMessageViewItem> EnumerateNestedMessages(OpenCodeTranscriptBlockViewItem block)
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

    internal OpenCodeTaskTruthViewProjectionFacts ExportTaskTruthViewProjectionDiagnostics(OpenCodeTaskTruthDiagnosticTokenMap tokens)
    {
        var chips = ActiveToolActivityChips.Select((chip, index) =>
        {
            var toolKind = OpenCodeTaskTruthDiagnosticSnapshotBuilder.ClassifyToolName(chip.ToolName);
            var origin = string.IsNullOrWhiteSpace(chip.SourceMessageId) ? "tool-activities-fallback" : "transcript-tool";
            var terminalReason = chip.CanOpenChildSession ? "chip.target-found"
                : origin == "tool-activities-fallback" ? "chip.fallback-no-source-message"
                : toolKind == "task" ? "chip.task-no-session-bound-task"
                : "chip.non-task-status-only";
            return new OpenCodeTaskTruthActiveChipFact(
                index,
                origin,
                tokens.Get("message", chip.SourceMessageId),
                tokens.Get("toolCall", chip.ToolCallId),
                toolKind,
                OpenCodeTaskTruthDiagnosticSnapshotBuilder.NormalizeToolStatusText(chip.StatusText),
                chip.CanOpenChildSession,
                tokens.Get("childSession", chip.ChildSession?.SessionId),
                terminalReason);
        }).ToArray();

        var details = Messages
            .SelectMany(EnumerateToolDetails)
            .Where(static detail => OpenCodeTaskTruthDiagnosticSnapshotBuilder.ClassifyToolName(detail.ToolName) == "task")
            .Select((detail, index) => new OpenCodeTaskTruthTaskDetailFact(
                index,
                tokens.Get("message", detail.MessageId),
                tokens.Get("toolCall", detail.CallId),
                OpenCodeTaskTruthDiagnosticSnapshotBuilder.ClassifyToolName(detail.ToolName),
                OpenCodeTaskTruthDiagnosticSnapshotBuilder.NormalizeToolStatusText(detail.StatusText),
                detail.IsExpanded,
                detail.CanOpenChildSession,
                tokens.Get("childSession", detail.ChildSessionNavigationTarget?.SessionId),
                detail.CanOpenChildSession ? "decoration.target-set" : "decoration.no-session-bound-task"))
            .ToArray();

        return new OpenCodeTaskTruthViewProjectionFacts(chips, details);
    }

    private void SyncMessageRuntimeSourceActions(IOpenCodeSession session)
    {
        var forkSourceIds = GetRuntimeActionSourceMessageIds(session, OpenCodeRuntimeActionKind.Fork);
        var revertSourceIds = GetRuntimeActionSourceMessageIds(session, OpenCodeRuntimeActionKind.Undo);
        foreach (var message in Messages)
        {
            message.SetRuntimeSourceActions(forkSourceIds.Contains(message.Id), revertSourceIds.Contains(message.Id));
        }
    }

    private static HashSet<string> GetRuntimeActionSourceMessageIds(IOpenCodeSession session, OpenCodeRuntimeActionKind kind)
    {
        if (!session.Capabilities.SupportsRuntimeActions)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        var option = session.Capabilities.RuntimeActions.FirstOrDefault(action => action.Kind == kind && !action.IsDisabled && action.SupportsSourceMessage);
        return option is null
            ? new HashSet<string>(StringComparer.Ordinal)
            : option.SupportedSourceMessageIds.ToHashSet(StringComparer.Ordinal);
    }

    private void SyncTaskProgress(IOpenCodeSession session, OpenCodeFeatureToggles toggles)
    {
        var items = session.Capabilities.TodoItems;
        if (session is IOpenCodeTaskProgressSession taskProgressSession)
        {
            items = taskProgressSession.TodoItems;
        }

        var rows = items.Select(OpenCodeTodoItemViewItem.Create).ToArray();
        SyncCollection(TodoItems, rows);
        _allTaskProgressRows = rows;
        _currentTaskProgressRow = ResolveCurrentTaskProgressRow(rows);

        var shouldShowTaskProgress = toggles.ShowTaskProgress
            && session.Capabilities.SupportsTaskProgress
            && _currentTaskProgressRow is not null;
        if (!shouldShowTaskProgress)
        {
            IsTaskProgressExpanded = false;
            ShowTaskProgress = false;
            SyncCollection(TaskProgressRows, Array.Empty<OpenCodeTodoItemViewItem>());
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
            SyncCollection(TaskProgressRows, Array.Empty<OpenCodeTodoItemViewItem>());
            return;
        }

        SyncCollection(
            TaskProgressRows,
            IsTaskProgressExpanded
                ? _allTaskProgressRows
                : new[] { currentRow });
    }

    private static OpenCodeTodoItemViewItem? ResolveCurrentTaskProgressRow(IReadOnlyList<OpenCodeTodoItemViewItem> rows)
    {
        return rows.FirstOrDefault(static row => row.IsInProgress)
            ?? rows.FirstOrDefault(static row => !row.IsFinished);
    }

    private void SyncStagedContext(IOpenCodeSession session)
    {
        _stagedContextStatus = session is IOpenCodeStagedContextStatusSession stagedContextSession
            ? stagedContextSession.StagedContextStatus
            : OpenCodeStagedContextStatus.Empty;
        RefreshContextSizeText();
    }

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

        var contextWindow = SelectedModel?.ContextWindowTokens;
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

    private static long? ExtractLatestContextTokenCount(IEnumerable<OpenCodeMessage> messages)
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

        return OpenCodeModelDisplayFormatter.FormatConnectorModelVariant(
            SelectedModel.ProviderId,
            SelectedModel.ModelId,
            SelectedVariant,
            SelectedModel.ProviderDisplayName,
            SelectedModel.DisplayName) ?? "Model";
    }

    private void SyncProviderModels(string? providerId)
    {
        var providerModels = string.IsNullOrWhiteSpace(providerId)
            ? Array.Empty<OpenCodeModelOption>()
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
            ? Array.Empty<OpenCodeVariantPickerItem>()
            : availableVariants
                .Select(static variant => new OpenCodeVariantPickerItem(variant, variant))
                .Prepend(OpenCodeVariantPickerItem.Default)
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
