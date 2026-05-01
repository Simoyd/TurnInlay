using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using OpenCodeAvalonia.Core;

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

internal static class OpenCodeControlSubmissionRules
{
    public static bool CanSubmitPrompt(OpenCodeSessionState state)
    {
        return state == OpenCodeSessionState.Ready;
    }
}

internal sealed class OpenCodeControlViewModel : INotifyPropertyChanged
{
    private const int MaxMessageRenderCacheEntries = 256;
    private const int MaxMarkdownRenderCacheEntries = 128;
    private const string DefaultTitleText = "OpenCode";
    private const string SyntheticWorkingMessagePrefix = "oca-working:";
    private const string SyntheticCompactionEventMessagePrefix = "oca-compaction-event:";
    private const string SyntheticOriginalPromptMessagePrefix = "oca-original-prompt:";
    private const string DisplayOnlyFallbackDiagnosticKey = "Projection";
    private const string DisplayOnlyFallbackDiagnosticValue = "Display-only fallback prompt projected from archived/source content; not a real runtime message.";
    private readonly Dictionary<string, OpenCodeMessageViewItem> _messagesById = new(StringComparer.Ordinal);
    private readonly Dictionary<string, OpenCodeMessageRenderCacheEntry> _messageRenderCache = new(StringComparer.Ordinal);
    private readonly Dictionary<string, LinkedListNode<string>> _messageRenderCacheNodes = new(StringComparer.Ordinal);
    private readonly LinkedList<string> _messageRenderCacheLru = new();
    private readonly Dictionary<string, OpenCodeMarkdownParseResult> _markdownRenderCache = new(StringComparer.Ordinal);
    private readonly Dictionary<string, LinkedListNode<string>> _markdownRenderCacheNodes = new(StringComparer.Ordinal);
    private readonly LinkedList<string> _markdownRenderCacheLru = new();
    private readonly Dictionary<string, OpenCodeTranscriptDetailExpansionState> _detailExpansionOverrides = new(StringComparer.Ordinal);
    private OpenCodeProjectionDiagnosticSnapshot _lastProjectionDiagnostics = OpenCodeProjectionDiagnosticSnapshot.Empty;
    private string _titleText = DefaultTitleText;
    private string _statusText = "Not started";
    private string? _errorText;
    private bool _canCancel;
    private bool _canSubmit;
    private OpenCodeSessionState _state;
    private OpenCodeApprovalRequest? _pendingApproval;
    private OpenCodeQuestionRequestViewItem? _pendingQuestion;
    private IReadOnlyList<OpenCodeModelOption> _allAvailableModels = Array.Empty<OpenCodeModelOption>();
    private OpenCodeModelProviderViewItem? _selectedModelProvider;
    private OpenCodeModelOption? _selectedModel;
    private OpenCodeAgentOption? _selectedAgent;
    private string? _selectedVariant;
    private bool _showAgentPicker;
    private bool _showModelPicker;
    private bool _showVariantPicker;
    private bool _showSlashCommands;
    private bool _showAgentMentions;
    private bool _showFileMentions;
    private bool _showShellCommands;
    private bool _showChildSessions;
    private bool _showRuntimeActions;
    private bool _showTaskProgress;
    private long? _contextTokenCount;
    private OpenCodeStagedContextStatus _stagedContextStatus = OpenCodeStagedContextStatus.Empty;
    private string _contextSizeText = "Context --";
    private bool _showDiagnostics;
    private bool _showReasoning;
    private bool _showCompactionMarkers;
    private bool _showMessageActions;
    private bool _isThinking;
    private bool _isStarting;
    private string _thinkingIndicatorText = "Thinking";
    private string _thinkingIndicatorDots = ".";
    private bool _showShareConfirmation;
    private string? _shareNoticeText;
    private string? _shareNoticeUrl;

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

    public ObservableCollection<string> AvailableVariants { get; } = new();

    public ObservableCollection<OpenCodeDecisionReviewItem> DecisionReviewItems { get; } = new();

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
            }
        }
    }

    public bool HasPendingApproval => PendingApproval is not null;

    public bool HasNoPendingApproval => PendingApproval is null;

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
            }
        }
    }

    public bool HasPendingQuestion => PendingQuestion is not null;

    public bool HasNoPendingQuestion => PendingQuestion is null;

    public bool HasNoPendingInteraction => PendingApproval is null && PendingQuestion is null;

    public bool HasDecisionReviewItems => DecisionReviewItems.Count > 0;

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
            if (SetField(ref _selectedVariant, value))
            {
                OnPropertyChanged(nameof(RunTargetSummary));
            }
        }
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

    public bool ShowChildSessions
    {
        get => _showChildSessions;
        private set => SetField(ref _showChildSessions, value);
    }

    public bool ShowRuntimeActions
    {
        get => _showRuntimeActions;
        private set => SetField(ref _showRuntimeActions, value);
    }

    public bool ShowTaskProgress
    {
        get => _showTaskProgress;
        private set => SetField(ref _showTaskProgress, value);
    }

    public string ContextSizeText
    {
        get => _contextSizeText;
        private set => SetField(ref _contextSizeText, value);
    }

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

    public string StartupOverlayTitle => IsStarting || State != OpenCodeSessionState.Uninitialized ? "Starting OpenCode" : "OpenCode is off";

    public string StartupOverlayDetail => IsStarting
        || State != OpenCodeSessionState.Uninitialized
        ? "Preparing the runtime and connecting the control."
        : "Call StartAsync() when the host is ready to bring this session online.";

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
        OpenCodeFeatureToggles toggles,
        bool diagnosticsEnabled,
        bool allowUserInput,
        string? fixedHeaderTitle)
    {
        if (scope == OpenCodeControlSyncScope.None)
        {
            return;
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.State))
        {
            StatusText = ResolveDisplayStatusText(session.State, session.StatusText, session.Messages);
            CanCancel = session.CanCancel;
            CanSubmit = allowUserInput && OpenCodeControlSubmissionRules.CanSubmitPrompt(session.State);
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

        if (scope.HasFlag(OpenCodeControlSyncScope.Approval))
        {
            PendingApproval = session.PendingApproval;
            SyncDecisionReviewPendingItems();
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.Question))
        {
            PendingQuestion = BuildQuestionViewItem(session.PendingQuestion, PendingQuestion);
            SyncDecisionReviewPendingItems();
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.Transcript) || scope.HasFlag(OpenCodeControlSyncScope.State))
        {
            SyncMessages(session.Messages, GetWorkBoundaries(session), session.Capabilities, toggles, diagnosticsEnabled, session.State);
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.ToolActivity))
        {
            SyncCollection(ToolActivities, session.ToolActivities);
            SyncCollection(
                ActiveToolActivityChips,
                session.ToolActivities
                    .Where(static activity => activity.Status is OpenCodeToolStatus.Pending or OpenCodeToolStatus.Running)
                    .Select(OpenCodeToolActivityChipViewItem.Create)
                    .ToArray());
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.TaskProgress))
        {
            SyncTaskProgress(session, toggles);
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.Capabilities))
        {
            SyncCapabilities(session, toggles, diagnosticsEnabled);
            SyncTaskProgress(session, toggles);
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.State) || scope.HasFlag(OpenCodeControlSyncScope.Transcript))
        {
            SyncInlineThinkingIndicator();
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

    public void AddDecisionReviewRecord(OpenCodeDecisionReviewItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        for (var index = DecisionReviewItems.Count - 1; index >= 0; index--)
        {
            if (DecisionReviewItems[index].IsPending
                && string.Equals(DecisionReviewItems[index].RequestId, item.RequestId, StringComparison.Ordinal))
            {
                DecisionReviewItems.RemoveAt(index);
            }
        }

        DecisionReviewItems.Insert(0, item);
        while (DecisionReviewItems.Count > 8)
        {
            DecisionReviewItems.RemoveAt(DecisionReviewItems.Count - 1);
        }

        OnPropertyChanged(nameof(HasDecisionReviewItems));
    }

    public void ClearDecisionReviewRecords()
    {
        DecisionReviewItems.Clear();
        OnPropertyChanged(nameof(HasDecisionReviewItems));
    }

    private void SyncDecisionReviewPendingItems()
    {
        for (var index = DecisionReviewItems.Count - 1; index >= 0; index--)
        {
            if (DecisionReviewItems[index].IsPending)
            {
                DecisionReviewItems.RemoveAt(index);
            }
        }

        if (PendingQuestion is not null)
        {
            DecisionReviewItems.Insert(0, OpenCodeDecisionReviewItem.ForPendingQuestion(PendingQuestion.RequestId, PendingQuestion.DisplayTitle));
        }

        if (PendingApproval is not null)
        {
            DecisionReviewItems.Insert(0, OpenCodeDecisionReviewItem.ForPendingApproval(PendingApproval.RequestId, PendingApproval.Permission, ApprovalPatternsText));
        }

        OnPropertyChanged(nameof(HasDecisionReviewItems));
    }

    public OpenCodeTranscriptPresentationState? ExportTranscriptPresentationState()
    {
        var statesByKey = new Dictionary<string, OpenCodeTranscriptDetailExpansionState>(_detailExpansionOverrides, StringComparer.Ordinal);
        foreach (var detail in Messages.SelectMany(message => message.ToolSegments))
        {
            if (detail.HasOperatorExpansionState)
            {
                statesByKey[detail.ExpansionKey] = new OpenCodeTranscriptDetailExpansionState(
                    detail.ExpansionKey,
                    detail.IsExpanded,
                    DateTimeOffset.UtcNow);
            }
        }

        foreach (var detail in Messages.SelectMany(GetExpandableTranscriptDetails))
        {
            if (detail.PersistsExpansionState && detail.HasOperatorExpansionState)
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
        if (state is null)
        {
            ApplyExpansionOverridesToMessages();
            return;
        }

        foreach (var detailState in state.DetailExpansionStates)
        {
            if (!string.IsNullOrWhiteSpace(detailState.DetailKey))
            {
                _detailExpansionOverrides[detailState.DetailKey] = detailState;
            }
        }

        ApplyExpansionOverridesToMessages();
    }

    public void SetToolDetailExpansion(OpenCodeToolDetailViewItem detail, bool isExpanded)
    {
        ArgumentNullException.ThrowIfNull(detail);
        detail.RestoreExpansionState(isExpanded, hasOperatorExpansionState: true);
        _detailExpansionOverrides[detail.ExpansionKey] = new OpenCodeTranscriptDetailExpansionState(
            detail.ExpansionKey,
            isExpanded,
            DateTimeOffset.UtcNow);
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
            detail.ResetVolatileState();
        }

        detail.RestoreExpansionState(isExpanded, hasOperatorExpansionState: true);
        if (detail.PersistsExpansionState)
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
                detail.ResetVolatileState();
                detail.RestoreExpansionState(detail is OpenCodeCompactionEventViewItem, hasOperatorExpansionState: false);
            }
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

    private void SyncInlineThinkingIndicator()
    {
        var activeMessage = IsThinking
            ? Messages.LastOrDefault(static message => message.CanHostInlineThinkingIndicator)
            : null;

        foreach (var message in Messages)
        {
            message.SetInlineThinkingIndicator(
                ReferenceEquals(message, activeMessage),
                ThinkingIndicatorText,
                ThinkingIndicatorDots);
        }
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

        if (current is not null && string.Equals(current.RequestId, request.RequestId, StringComparison.Ordinal))
        {
            return current;
        }

        return OpenCodeQuestionRequestViewItem.Create(request);
    }

    private static IReadOnlyList<OpenCodeTranscriptWorkBoundary> GetWorkBoundaries(IOpenCodeSession session)
    {
        return session.Capabilities.SupportsAuthoritativeWorkBoundaries
               && session is IOpenCodeTranscriptWorkBoundarySession boundarySession
            ? boundarySession.WorkBoundaries
            : Array.Empty<OpenCodeTranscriptWorkBoundary>();
    }

    private static IReadOnlySet<string> GetCompleteFinalOutputMessageIds(IReadOnlyList<OpenCodeTranscriptWorkBoundary> workBoundaries)
    {
        if (workBoundaries.Count == 0)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        var ids = workBoundaries
            .Where(boundary => boundary.Status == OpenCodeTranscriptWorkBoundaryStatus.Complete)
            .Select(boundary => boundary.FinalOutputMessageId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id!)
            .ToHashSet(StringComparer.Ordinal);
        return ids;
    }

    private void SyncMessages(
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyList<OpenCodeTranscriptWorkBoundary> workBoundaries,
        OpenCodeSessionCapabilities capabilities,
        OpenCodeFeatureToggles toggles,
        bool diagnosticsEnabled,
        OpenCodeSessionState sessionState)
    {
        var renderOptions = OpenCodeMessageRenderOptions.Create(capabilities, toggles, diagnosticsEnabled, GetCompleteFinalOutputMessageIds(workBoundaries));
        var projected = ProjectMessagesForWorkBoundaries(source, workBoundaries, renderOptions);
        var suppressEmptyAssistantNoticeMessageId = ResolveLiveEmptyAssistantNoticeSuppressionMessageId(projected, sessionState);

        if (HasSameMessageOrder(projected))
        {
            ApplyProjectedMessages(projected, renderOptions, suppressEmptyAssistantNoticeMessageId);
        }
        else if (IsAppendOnlyProjection(projected))
        {
            AppendProjectedMessages(projected, renderOptions, suppressEmptyAssistantNoticeMessageId);
        }
        else
        {
            RebuildProjectedMessages(projected, renderOptions, suppressEmptyAssistantNoticeMessageId);
        }

        _lastProjectionDiagnostics = BuildProjectionDiagnostics(source, workBoundaries, projected, renderOptions, new OpenCodeDiagnosticCaptureOptions());
        _contextTokenCount = ExtractLatestContextTokenCount(source);
        TrimExpansionOverridesToCurrentTranscript();
        RefreshContextSizeText();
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

    private void ApplyProjectedMessages(
        IReadOnlyList<OpenCodeMessage> projected,
        OpenCodeMessageRenderOptions renderOptions,
        string? suppressEmptyAssistantNoticeMessageId)
    {
        for (var index = 0; index < projected.Count; index++)
        {
            var message = projected[index];
            Messages[index].Apply(GetOrCreateRenderState(
                message,
                renderOptions,
                ShouldSuppressEmptyAssistantNotice(message, suppressEmptyAssistantNoticeMessageId)));
        }
    }

    private void AppendProjectedMessages(
        IReadOnlyList<OpenCodeMessage> projected,
        OpenCodeMessageRenderOptions renderOptions,
        string? suppressEmptyAssistantNoticeMessageId)
    {
        ApplyProjectedMessages(projected.Take(Messages.Count).ToArray(), renderOptions, suppressEmptyAssistantNoticeMessageId);

        for (var index = Messages.Count; index < projected.Count; index++)
        {
            var message = projected[index];
            Messages.Add(GetOrCreateMessageViewItem(
                message,
                renderOptions,
                ShouldSuppressEmptyAssistantNotice(message, suppressEmptyAssistantNoticeMessageId)));
        }
    }

    private void RebuildProjectedMessages(
        IReadOnlyList<OpenCodeMessage> projected,
        OpenCodeMessageRenderOptions renderOptions,
        string? suppressEmptyAssistantNoticeMessageId)
    {
        var projectedIds = projected.Select(message => message.Id).ToHashSet(StringComparer.Ordinal);
        var next = projected
            .Select(message => GetOrCreateMessageViewItem(
                message,
                renderOptions,
                ShouldSuppressEmptyAssistantNotice(message, suppressEmptyAssistantNoticeMessageId)))
            .ToArray();
        foreach (var staleId in _messagesById.Keys.Where(id => !projectedIds.Contains(id)).ToArray())
        {
            _messagesById.Remove(staleId);
        }

        Messages.Clear();
        foreach (var message in next)
        {
            Messages.Add(message);
        }
    }

    private OpenCodeMessageViewItem GetOrCreateMessageViewItem(
        OpenCodeMessage message,
        OpenCodeMessageRenderOptions renderOptions,
        bool suppressEmptyAssistantNotice)
    {
        if (!_messagesById.TryGetValue(message.Id, out var item))
        {
            item = new OpenCodeMessageViewItem(message.Id);
            _messagesById[message.Id] = item;
        }

        item.Apply(GetOrCreateRenderState(message, renderOptions, suppressEmptyAssistantNotice));
        return item;
    }

    private static string? ResolveLiveEmptyAssistantNoticeSuppressionMessageId(
        IReadOnlyList<OpenCodeMessage> projected,
        OpenCodeSessionState sessionState)
    {
        if (!IsLiveAssistantTailState(sessionState) || projected.Count == 0)
        {
            return null;
        }

        var tail = projected[^1];
        return tail.Role == OpenCodeMessageRole.Assistant ? tail.Id : null;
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

    public OpenCodeProjectionDiagnosticSnapshot ExportProjectionDiagnostics(OpenCodeDiagnosticCaptureOptions options)
    {
        if (!options.IncludeText)
        {
            return _lastProjectionDiagnostics;
        }

        return _lastProjectionDiagnostics with
        {
            Rows = Messages.Select((message, index) => BuildProjectionRowDiagnostics(index, message, options)).ToArray(),
        };
    }

    private static IReadOnlyList<OpenCodeMessage> ProjectMessagesForWorkBoundaries(
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyList<OpenCodeTranscriptWorkBoundary> workBoundaries,
        OpenCodeMessageRenderOptions renderOptions)
    {
        if (source.Count == 0 || workBoundaries.Count == 0)
        {
            return source;
        }

        var sourceIds = source.Select(message => message.Id).ToHashSet(StringComparer.Ordinal);
        var sourceById = source.ToDictionary(message => message.Id, StringComparer.Ordinal);
        var completeBoundaries = workBoundaries
            .Where(boundary => CanProjectWorkBoundary(boundary, sourceById, renderOptions))
            .GroupBy(GetProjectionDeduplicationKey, StringComparer.Ordinal)
            .Select(group => group.First())
            .ToArray();
        if (completeBoundaries.Length == 0)
        {
            return source;
        }

        var boundaryTerminalIds = completeBoundaries
            .SelectMany(boundary => new[] { boundary.StartMessageId, boundary.FinalOutputMessageId })
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .ToHashSet(StringComparer.Ordinal);
        var finalOutputIds = completeBoundaries
            .Select(boundary => boundary.FinalOutputMessageId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .ToHashSet(StringComparer.Ordinal);
        var projectionItems = SelectNonOverlappingProjectionItems(completeBoundaries
            .Select(boundary =>
            {
                var rawHiddenMessageIds = boundary.CompactionCollapse is { IsComplete: true }
                    ? GetHiddenMessageIds(boundary, source, sourceById)
                        .Concat([boundary.StartMessageId])
                        .Distinct(StringComparer.Ordinal)
                        .ToArray()
                    : GetHiddenMessageIds(boundary, source, sourceById);
                var anchorMessageId = boundary.CompactionCollapse is { IsComplete: true }
                    ? GetCompactionProjectionAnchorMessageId(boundary)
                    : boundary.StartMessageId;
                var hiddenMessageIds = rawHiddenMessageIds
                    .Where(id => sourceIds.Contains(id)
                        && !string.Equals(id, anchorMessageId, StringComparison.Ordinal)
                        && !string.Equals(id, boundary.FinalOutputMessageId, StringComparison.Ordinal)
                        && (boundary.CompactionCollapse is { IsComplete: true } || !finalOutputIds.Contains(id))
                        && (boundary.CompactionCollapse is { IsComplete: true } || !boundaryTerminalIds.Contains(id)))
                    .ToArray();

                return new TranscriptProjectionItem(boundary, anchorMessageId, hiddenMessageIds);
            })
            .Where(item => item.HiddenMessageIds.Count > 0), source)
            .ToArray();
        if (projectionItems.Length == 0)
        {
            return source;
        }

        var projectionByAnchor = projectionItems
            .GroupBy(item => item.AnchorMessageId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var compactionContexts = BuildCompactionProjectionContexts(projectionItems, source, sourceById)
            .ToDictionary(context => context.AnchorMessageId, StringComparer.Ordinal);
        var hiddenMessageIds = projectionItems
            .SelectMany(item => item.HiddenMessageIds)
            .ToHashSet(StringComparer.Ordinal);
        var projected = new List<OpenCodeMessage>(source.Count + completeBoundaries.Length);
        foreach (var message in source)
        {
            if (projectionByAnchor.TryGetValue(message.Id, out var item))
            {
                var boundary = item.Boundary;
                if (boundary.CompactionCollapse is { IsComplete: true } compaction)
                {
                    AddCompactionProjection(projected, boundary, compaction, source, sourceById, message.CreatedAt, compactionContexts[item.AnchorMessageId]);
                    continue;
                }

                projected.Add(message);
                var hidden = GetMessagesById(item.HiddenMessageIds, sourceById);
                projected.Add(CreateWorkingSpanMessage(GetBoundaryProjectionId(boundary), "pre", hidden, message.CreatedAt));
                continue;
            }

            if (hiddenMessageIds.Contains(message.Id))
            {
                continue;
            }

            projected.Add(message);
        }

        return projected.ToReadOnly();
    }

    private sealed record TranscriptProjectionItem(
        OpenCodeTranscriptWorkBoundary Boundary,
        string AnchorMessageId,
        IReadOnlyList<string> HiddenMessageIds);

    private sealed record CompactionProjectionContext(
        string AnchorMessageId,
        bool HasFollowingCompaction,
        OpenCodeMessage? SummaryMessage,
        CompactionPromptProjection? PromptProjection,
        OpenCodeMessage? CarriedSummaryMessage,
        CompactionPromptProjection? CarriedPromptProjection);

    private sealed record CompactionPromptProjection(
        OpenCodeMessage Message,
        IReadOnlySet<string> RepresentedMessageIds);

    private OpenCodeProjectionDiagnosticSnapshot BuildProjectionDiagnostics(
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyList<OpenCodeTranscriptWorkBoundary> workBoundaries,
        IReadOnlyList<OpenCodeMessage> projected,
        OpenCodeMessageRenderOptions renderOptions,
        OpenCodeDiagnosticCaptureOptions options)
    {
        var sourceById = source.ToDictionary(message => message.Id, StringComparer.Ordinal);
        var projectedRows = Messages.Select((message, index) => BuildProjectionRowDiagnostics(index, message, options)).ToArray();
        var projectedIds = projected.Select(message => message.Id).ToArray();
        var projectedIdSet = projectedIds.ToHashSet(StringComparer.Ordinal);
        return new OpenCodeProjectionDiagnosticSnapshot(
            DateTimeOffset.UtcNow,
            source.Select(message => message.Id).ToArray(),
            workBoundaries.Select(boundary => boundary.WorkId).ToArray(),
            projectedIds,
            projectedRows,
            workBoundaries.Select(boundary => DescribeProjectionDecision(boundary, sourceById, projectedIdSet, renderOptions)).ToArray());
    }

    private static string DescribeProjectionDecision(
        OpenCodeTranscriptWorkBoundary boundary,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById,
        IReadOnlySet<string> projectedIds,
        OpenCodeMessageRenderOptions renderOptions)
    {
        if (!sourceById.ContainsKey(boundary.StartMessageId))
        {
            return $"{boundary.WorkId}: rejected missing start {boundary.StartMessageId}";
        }

        var hasValidFinalOutput = boundary.IsComplete
                                  && !string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId)
                                  && sourceById.ContainsKey(boundary.FinalOutputMessageId!);

        if (!hasValidFinalOutput && boundary.CompactionBoundaryMessageIds.Count == 0)
        {
            return $"{boundary.WorkId}: rejected incomplete";
        }

        if (boundary.Status == OpenCodeTranscriptWorkBoundaryStatus.Complete && !hasValidFinalOutput)
        {
            return $"{boundary.WorkId}: rejected missing final {boundary.FinalOutputMessageId}";
        }

        if (boundary.CompactionBoundaryMessageIds.Count == 0 && IsDuplicateImplicitFinalOutput(boundary, sourceById))
        {
            return $"{boundary.WorkId}: rejected duplicate implicit final {boundary.FinalOutputMessageId}";
        }

        if (boundary.CompactionBoundaryMessageIds.Count > 0
            && (!renderOptions.ShowCompactionMarkers
                || boundary.CompactionCollapse is not { IsComplete: true } compaction
                || !HasConsistentCompactionCollapseFacts(boundary, compaction, sourceById, requireFinalOutput: hasValidFinalOutput)))
        {
            return $"{boundary.WorkId}: rejected inconsistent compaction facts";
        }

        var projectionId = boundary.CompactionCollapse is { IsComplete: true } projectionCompaction
            ? GetCompactionProjectionId(boundary, projectionCompaction)
            : GetBoundaryProjectionId(boundary);
        var accepted = projectedIds.Any(id => id.Contains(projectionId, StringComparison.Ordinal));
        return accepted
            ? $"{boundary.WorkId}: accepted"
            : $"{boundary.WorkId}: valid but not projected, likely no hidden rows or overlap";
    }

    private static OpenCodeProjectionRowDiagnosticView BuildProjectionRowDiagnostics(
        int index,
        OpenCodeMessageViewItem message,
        OpenCodeDiagnosticCaptureOptions options)
    {
        return new OpenCodeProjectionRowDiagnosticView(
            index,
            message.Id,
            message.Role,
            message.ShowHeader,
            message.Blocks.Select(block => block.Kind.ToString()).ToArray(),
            message.Blocks.Select((block, blockIndex) => BuildProjectionBlockDiagnostics(blockIndex, block)).ToArray(),
            message.ToolSegments.Select(tool => tool.CallId).Where(id => !string.IsNullOrWhiteSpace(id)).ToArray(),
            message.PlainText.Length,
            OpenCodeControl.RedactText(message.PlainText, options)?.Hash ?? string.Empty,
            OpenCodeControl.RedactText(message.PlainText, options)?.Preview);
    }

    private static OpenCodeProjectionBlockDiagnosticView BuildProjectionBlockDiagnostics(
        int index,
        OpenCodeTranscriptBlockViewItem block)
    {
        var nestedMessages = block.Working?.Messages
            ?? block.CompactionSummary?.Messages
            ?? block.CompactionEvent?.Messages
            ?? Array.Empty<OpenCodeMessageViewItem>();
        return new OpenCodeProjectionBlockDiagnosticView(
            index,
            block.Kind.ToString(),
            block.Key,
            nestedMessages.Select(message => message.Id).ToArray(),
            block.CompactionSummary?.SummaryPreview,
            block.Working?.IsExpanded ?? block.CompactionSummary?.IsExpanded ?? block.CompactionEvent?.IsExpanded,
            nestedMessages.Sum(message => message.ToolSegments.Count) + (block.Tool is null ? 0 : 1));
    }

    private static IReadOnlyList<TranscriptProjectionItem> SelectNonOverlappingProjectionItems(
        IEnumerable<TranscriptProjectionItem> projectionItems,
        IReadOnlyList<OpenCodeMessage> source)
    {
        var claimedHiddenIds = new HashSet<string>(StringComparer.Ordinal);
        var selected = new List<TranscriptProjectionItem>();

        var items = projectionItems.ToArray();
        foreach (var item in items
                     .Where(IsCompactionProjectionItem)
                     .OrderBy(item => FindMessageIndex(source, item.AnchorMessageId)))
        {
            selected.Add(item);
            foreach (var hiddenId in item.HiddenMessageIds)
            {
                claimedHiddenIds.Add(hiddenId);
            }
        }

        foreach (var item in items
                     .Where(item => !IsCompactionProjectionItem(item))
                     .OrderBy(item => FindMessageIndex(source, item.AnchorMessageId)))
        {
            if (claimedHiddenIds.Contains(item.AnchorMessageId)
                || item.HiddenMessageIds.Any(claimedHiddenIds.Contains))
            {
                continue;
            }

            selected.Add(item);
            foreach (var hiddenId in item.HiddenMessageIds)
            {
                claimedHiddenIds.Add(hiddenId);
            }
        }

        return selected.ToReadOnly();
    }

    private static string GetProjectionDeduplicationKey(OpenCodeTranscriptWorkBoundary boundary)
    {
        return boundary.CompactionCollapse is { IsComplete: true } compaction
            ? GetCompactionProjectionId(boundary, compaction)
            : boundary.StartMessageId;
    }

    private static bool IsCompactionProjectionItem(TranscriptProjectionItem item)
    {
        return item.Boundary.CompactionCollapse is { IsComplete: true };
    }

    private static IReadOnlyList<CompactionProjectionContext> BuildCompactionProjectionContexts(
        IReadOnlyList<TranscriptProjectionItem> projectionItems,
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById)
    {
        var compactionItems = projectionItems
            .Where(IsCompactionProjectionItem)
            .OrderBy(item => FindMessageIndex(source, item.AnchorMessageId))
            .ToArray();
        if (compactionItems.Length == 0)
        {
            return Array.Empty<CompactionProjectionContext>();
        }

        var ownFacts = compactionItems
            .Select(item =>
            {
                var compaction = item.Boundary.CompactionCollapse!;
                var projectionId = GetCompactionProjectionId(item.Boundary, compaction);
                var promptCreatedAt = sourceById.TryGetValue(item.AnchorMessageId, out var anchorMessage)
                    ? anchorMessage.CreatedAt
                    : DateTimeOffset.MinValue;
                sourceById.TryGetValue(compaction.SummaryMessageId, out var summaryMessage);
                return new
                {
                    item,
                    summaryMessage,
                    promptProjection = CreateCompactionArchivePromptProjection(item.Boundary, compaction, source, sourceById, promptCreatedAt, projectionId),
                };
            })
            .ToArray();

        var contexts = new List<CompactionProjectionContext>(ownFacts.Length);
        for (var index = 0; index < ownFacts.Length; index++)
        {
            var previous = index > 0 ? ownFacts[index - 1] : null;
            contexts.Add(new CompactionProjectionContext(
                ownFacts[index].item.AnchorMessageId,
                index < ownFacts.Length - 1,
                ownFacts[index].summaryMessage,
                ownFacts[index].promptProjection,
                previous?.summaryMessage,
                previous?.promptProjection));
        }

        return contexts.ToReadOnly();
    }

    private static string GetCompactionProjectionAnchorMessageId(OpenCodeTranscriptWorkBoundary boundary)
    {
        return boundary.CompactionCollapse?.CompactionMessageId ?? boundary.StartMessageId;
    }

    private static bool CanProjectWorkBoundary(
        OpenCodeTranscriptWorkBoundary boundary,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById,
        OpenCodeMessageRenderOptions renderOptions)
    {
        if (!sourceById.ContainsKey(boundary.StartMessageId))
        {
            return false;
        }

        if (boundary.CompactionBoundaryMessageIds.Count > 0)
        {
            var hasValidFinalOutput = boundary.IsComplete
                                      && !string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId)
                                      && sourceById.ContainsKey(boundary.FinalOutputMessageId!);
            return renderOptions.ShowCompactionMarkers
                   && (boundary.Status == OpenCodeTranscriptWorkBoundaryStatus.Incomplete || hasValidFinalOutput)
                   && boundary.CompactionCollapse is { IsComplete: true } compaction
                   && HasConsistentCompactionCollapseFacts(boundary, compaction, sourceById, requireFinalOutput: hasValidFinalOutput);
        }

        if (!boundary.IsComplete
            || string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId)
            || !sourceById.ContainsKey(boundary.FinalOutputMessageId!))
        {
            return false;
        }

        return !IsDuplicateImplicitFinalOutput(boundary, sourceById);
    }

    private static bool IsDuplicateImplicitFinalOutput(
        OpenCodeTranscriptWorkBoundary boundary,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById)
    {
        if (string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId)
            || !sourceById.TryGetValue(boundary.FinalOutputMessageId!, out var finalMessage)
            || finalMessage.Role != OpenCodeMessageRole.Assistant
            || !string.IsNullOrWhiteSpace(finalMessage.Metadata.FinishReason)
            || finalMessage.Parts.OfType<OpenCodeToolMessagePart>().Any())
        {
            return false;
        }

        var finalText = GetPlainText(finalMessage);
        if (string.IsNullOrWhiteSpace(finalText))
        {
            return false;
        }

        return boundary.IntermediateMessageIds.Any(id =>
            sourceById.TryGetValue(id, out var intermediate)
            && intermediate.Role == OpenCodeMessageRole.Assistant
            && string.Equals(finalText, GetPlainText(intermediate), StringComparison.Ordinal));
    }

    private static bool HasConsistentCompactionCollapseFacts(
        OpenCodeTranscriptWorkBoundary boundary,
        OpenCodeTranscriptCompactionCollapse compaction,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById,
        bool requireFinalOutput = true)
    {
        var hasFinalOutput = !string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId);
        if (!sourceById.TryGetValue(compaction.CompactionMessageId, out var compactionMessage)
            || !sourceById.TryGetValue(compaction.SummaryMessageId, out var summaryMessage)
            || (requireFinalOutput && (!hasFinalOutput || !sourceById.ContainsKey(boundary.FinalOutputMessageId!)))
            || !boundary.CompactionBoundaryMessageIds.Contains(compaction.CompactionMessageId, StringComparer.Ordinal))
        {
            return false;
        }

        var compactionParts = compactionMessage.Parts.OfType<OpenCodeCompactionMessagePart>().ToArray();
        if (compactionParts.Length != 1
            || summaryMessage.Role != OpenCodeMessageRole.Assistant
            || !summaryMessage.Metadata.IsSummaryMessage
            || !string.Equals(summaryMessage.Metadata.ParentMessageId, compaction.CompactionMessageId, StringComparison.Ordinal))
        {
            return false;
        }

        var representedIds = compaction.PreCompactionMessageIds
            .Concat([compaction.CompactionMessageId, compaction.SummaryMessageId])
            .Concat(compaction.SyntheticPromptMessageIds)
            .Concat(compaction.ReplayPromptMessageIds)
            .Concat(compaction.PostCompactionMessageIds)
            .ToArray();
        if (representedIds.Any(string.IsNullOrWhiteSpace)
            || representedIds.Distinct(StringComparer.Ordinal).Count() != representedIds.Length
            || representedIds.Any(id => !sourceById.ContainsKey(id))
            || representedIds.Contains(boundary.StartMessageId, StringComparer.Ordinal)
            || (hasFinalOutput && representedIds.Contains(boundary.FinalOutputMessageId!, StringComparer.Ordinal)))
        {
            return false;
        }

        if (requireFinalOutput
            && compaction.SyntheticPromptMessageIds.Count == 0
            && compaction.ReplayPromptMessageIds.Count == 0)
        {
            return false;
        }

        if (requireFinalOutput && compactionParts[0].IsOverflow && compaction.ReplayPromptMessageIds.Count == 0)
        {
            return false;
        }

        return compaction.SyntheticPromptMessageIds.All(id => HasTextPart(id, sourceById, part => part.IsSynthetic && part.IsCompactionContinue))
               && compaction.ReplayPromptMessageIds.All(id => HasTextPart(id, sourceById, part => part.IsCompactionReplay));
    }

    private static bool HasTextPart(
        string messageId,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById,
        Func<OpenCodeTextMessagePart, bool> predicate)
    {
        return sourceById.TryGetValue(messageId, out var message)
               && message.Parts.OfType<OpenCodeTextMessagePart>().Any(predicate);
    }

    private static IReadOnlyList<string> GetHiddenMessageIds(
        OpenCodeTranscriptWorkBoundary boundary,
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById)
    {
        if (boundary.CompactionCollapse is not { IsComplete: true } compaction)
        {
            return boundary.IntermediateMessageIds;
        }

        var hiddenIds = new List<string>();
        var compactionIndex = FindMessageIndex(source, compaction.CompactionMessageId);
        if (compactionIndex >= 0)
        {
            hiddenIds.AddRange(source
                .Take(compactionIndex)
                .Select(message => message.Id)
                .Where(id => !string.Equals(id, boundary.StartMessageId, StringComparison.Ordinal)));
        }

        hiddenIds.AddRange(compaction.PreCompactionMessageIds);
        hiddenIds.Add(compaction.CompactionMessageId);
        hiddenIds.Add(compaction.SummaryMessageId);
        hiddenIds.AddRange(compaction.SyntheticPromptMessageIds);
        hiddenIds.AddRange(compaction.ReplayPromptMessageIds);
        hiddenIds.AddRange(GetImplicitCompactionPromptMessageIds(boundary, compaction, source, sourceById));
        hiddenIds.AddRange(compaction.PostCompactionMessageIds);
        return hiddenIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    private static IReadOnlyList<string> GetImplicitCompactionPromptMessageIds(
        OpenCodeTranscriptWorkBoundary boundary,
        OpenCodeTranscriptCompactionCollapse compaction,
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById)
    {
        var compactionIndex = FindMessageIndex(source, compaction.CompactionMessageId);
        if (compactionIndex < 0)
        {
            return Array.Empty<string>();
        }

        var finalIndex = string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId)
            ? -1
            : FindMessageIndex(source, boundary.FinalOutputMessageId!);
        var stopIndex = finalIndex > compactionIndex ? finalIndex : source.Count;
        var knownPromptIds = compaction.SyntheticPromptMessageIds
            .Concat(compaction.ReplayPromptMessageIds)
            .ToHashSet(StringComparer.Ordinal);
        sourceById.TryGetValue(boundary.StartMessageId, out var startMessage);
        var canSuppressSameTextReplay = !string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId)
            && sourceById.ContainsKey(boundary.FinalOutputMessageId!)
            && startMessage is not null;
        var originalPromptText = canSuppressSameTextReplay && startMessage is not null ? GetPlainText(startMessage) : string.Empty;
        canSuppressSameTextReplay = canSuppressSameTextReplay && !string.IsNullOrWhiteSpace(originalPromptText);

        var implicitPromptIds = new List<string>();
        for (var index = compactionIndex + 1; index < stopIndex; index++)
        {
            var message = source[index];
            if (knownPromptIds.Contains(message.Id)
                || string.Equals(message.Id, boundary.StartMessageId, StringComparison.Ordinal)
                || message.Role != OpenCodeMessageRole.User)
            {
                continue;
            }

            var textParts = message.Parts.OfType<OpenCodeTextMessagePart>().ToArray();
            if (textParts.Length == 0)
            {
                continue;
            }

            var text = GetPlainText(message);
            if (textParts.Any(part => part.IsCompactionReplay || part.IsCompactionContinue)
                || (canSuppressSameTextReplay && string.Equals(text, originalPromptText, StringComparison.Ordinal)))
            {
                implicitPromptIds.Add(message.Id);
            }
        }

        return implicitPromptIds.ToReadOnly();
    }

    private static string GetPlainText(OpenCodeMessage message)
    {
        return string.Join(
            Environment.NewLine,
            message.Parts.OfType<OpenCodeTextMessagePart>()
                .Select(part => part.Text)
                .Where(static value => !string.IsNullOrWhiteSpace(value)))
            .Trim();
    }

    private static void AddCompactionProjection(
        ICollection<OpenCodeMessage> projected,
        OpenCodeTranscriptWorkBoundary boundary,
        OpenCodeTranscriptCompactionCollapse compaction,
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById,
        DateTimeOffset promptCreatedAt,
        CompactionProjectionContext context)
    {
        var projectionId = GetCompactionProjectionId(boundary, compaction);
        var carriedMessages = new[] { context.CarriedSummaryMessage, context.CarriedPromptProjection?.Message }
            .Where(message => message is not null)
            .Select(message => message!)
            .ToArray();
        var representedPromptIds = new HashSet<string>(StringComparer.Ordinal);
        if (context.CarriedPromptProjection is not null)
        {
            representedPromptIds.UnionWith(context.CarriedPromptProjection.RepresentedMessageIds);
        }

        if (context.PromptProjection is not null)
        {
            representedPromptIds.UnionWith(context.PromptProjection.RepresentedMessageIds);
        }

        var compactedMessages = CreateCompactedTranscriptMessages(boundary, compaction, source, sourceById, promptCreatedAt, projectionId, carriedMessages, representedPromptIds);
        projected.Add(CreateCompactionSummaryMessage(projectionId, compaction, compactedMessages, promptCreatedAt));

        if (!context.HasFollowingCompaction)
        {
            if (context.SummaryMessage is not null)
            {
                projected.Add(context.SummaryMessage);
            }

            if (context.PromptProjection?.Message is not null)
            {
                projected.Add(context.PromptProjection.Message);
            }
        }

        var postCompaction = GetMessagesById(compaction.PostCompactionMessageIds, sourceById);
        if (!context.HasFollowingCompaction && postCompaction.Count > 0)
        {
            projected.Add(CreateWorkingSpanMessage(projectionId, "post", postCompaction, promptCreatedAt));
        }
    }

    private static string GetBoundaryProjectionId(OpenCodeTranscriptWorkBoundary boundary)
    {
        return string.Join(
            ':',
            boundary.WorkId,
            boundary.StartMessageId,
            string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId) ? "pending" : boundary.FinalOutputMessageId);
    }

    private static string GetCompactionProjectionId(
        OpenCodeTranscriptWorkBoundary boundary,
        OpenCodeTranscriptCompactionCollapse compaction)
    {
        return string.Join(':', boundary.WorkId, compaction.CompactionMessageId, compaction.SummaryMessageId);
    }

    private static bool ShouldShowFallbackPromptAfterCompaction(
        OpenCodeTranscriptWorkBoundary boundary,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById)
    {
        return boundary.IsComplete
               && !string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId)
               && sourceById.ContainsKey(boundary.FinalOutputMessageId!);
    }

    private static IReadOnlyList<OpenCodeMessage> CreateCompactedTranscriptMessages(
        OpenCodeTranscriptWorkBoundary boundary,
        OpenCodeTranscriptCompactionCollapse compaction,
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById,
        DateTimeOffset promptCreatedAt,
        string projectionId,
        IReadOnlyList<OpenCodeMessage> carriedMessages,
        IReadOnlySet<string> representedPromptMessageIds)
    {
        var compactionIndex = FindMessageIndex(source, compaction.CompactionMessageId);
        if (compactionIndex < 0)
        {
            return BuildCompactionArchiveDetailMessages(GetCompactionSystemMessages(compaction, sourceById), carriedMessages, representedPromptMessageIds);
        }

        var preCompactionIds = compaction.PreCompactionMessageIds.ToHashSet(StringComparer.Ordinal);
        var preCompactionMessages = GetMessagesById(compaction.PreCompactionMessageIds, sourceById)
            .Where(message => !representedPromptMessageIds.Contains(message.Id))
            .ToArray();
        var compacted = new List<OpenCodeMessage>(compactionIndex + 1);
        var insertedPreCompactionMessages = false;
        for (var index = 0; index < compactionIndex; index++)
        {
            var message = source[index];
            if (preCompactionIds.Contains(message.Id)
                || representedPromptMessageIds.Contains(message.Id)
                || IsRawCompactionProjectionSystemMessage(message))
            {
                continue;
            }

            compacted.Add(message);
            if (string.Equals(message.Id, boundary.StartMessageId, StringComparison.Ordinal) && preCompactionMessages.Length > 0)
            {
                compacted.Add(CreateWorkingSpanMessage(projectionId, "pre", preCompactionMessages, promptCreatedAt));
                insertedPreCompactionMessages = true;
            }
        }

        if (!insertedPreCompactionMessages && preCompactionMessages.Length > 0)
        {
            compacted.Add(CreateWorkingSpanMessage(projectionId, "pre", preCompactionMessages, promptCreatedAt));
        }

        return compacted.Count == 0
            ? BuildCompactionArchiveDetailMessages(GetCompactionSystemMessages(compaction, sourceById), carriedMessages, representedPromptMessageIds)
            : BuildCompactionArchiveDetailMessages(compacted, carriedMessages, representedPromptMessageIds);
    }

    private static CompactionPromptProjection? CreateCompactionArchivePromptProjection(
        OpenCodeTranscriptWorkBoundary boundary,
        OpenCodeTranscriptCompactionCollapse compaction,
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById,
        DateTimeOffset promptCreatedAt,
        string projectionId)
    {
        if (FindCompactionReplayPromptMessage(boundary, compaction, source, sourceById) is { } replayPrompt)
        {
            var message = TryCreateOriginalPromptMessage(projectionId, replayPrompt, promptCreatedAt, isDisplayOnlyFallback: false);
            return message is null
                ? null
                : new CompactionPromptProjection(message, GetRepresentedReplayPromptMessageIds(replayPrompt, compaction));
        }

        if (!ShouldShowFallbackPromptAfterCompaction(boundary, sourceById))
        {
            return null;
        }

        var originalPromptSource = FindFallbackOriginalPromptMessage(boundary, compaction, source, sourceById);
        var fallbackMessage = TryCreateOriginalPromptMessage(projectionId, originalPromptSource, promptCreatedAt, isDisplayOnlyFallback: true);
        return fallbackMessage is null || originalPromptSource is null
            ? null
            : new CompactionPromptProjection(fallbackMessage, new HashSet<string>([originalPromptSource.Id], StringComparer.Ordinal));
    }

    private static IReadOnlyList<OpenCodeMessage> BuildCompactionArchiveDetailMessages(
        IReadOnlyList<OpenCodeMessage> archivedMessages,
        IReadOnlyList<OpenCodeMessage> carriedMessages,
        IReadOnlySet<string> representedPromptMessageIds)
    {
        var messages = new List<OpenCodeMessage>(carriedMessages.Count + archivedMessages.Count);
        foreach (var message in carriedMessages)
        {
            if (!messages.Any(existing => string.Equals(existing.Id, message.Id, StringComparison.Ordinal)))
            {
                messages.Add(message);
            }
        }

        foreach (var message in archivedMessages)
        {
            if (!representedPromptMessageIds.Contains(message.Id)
                && !messages.Any(existing => string.Equals(existing.Id, message.Id, StringComparison.Ordinal)))
            {
                messages.Add(message);
            }
        }

        return messages.ToReadOnly();
    }

    private static IReadOnlySet<string> GetRepresentedReplayPromptMessageIds(
        OpenCodeMessage replayPrompt,
        OpenCodeTranscriptCompactionCollapse compaction)
    {
        var represented = new HashSet<string>(StringComparer.Ordinal) { replayPrompt.Id };
        foreach (var id in compaction.ReplayPromptMessageIds)
        {
            represented.Add(id);
        }

        foreach (var sourceId in replayPrompt.Parts.OfType<OpenCodeTextMessagePart>()
                     .Select(part => part.CompactionReplaySourceMessageId)
                     .Where(id => !string.IsNullOrWhiteSpace(id)))
        {
            represented.Add(sourceId!);
        }

        return represented;
    }

    private static bool IsRawCompactionProjectionSystemMessage(OpenCodeMessage message)
    {
        return message.Metadata.IsSummaryMessage
               || message.Parts.OfType<OpenCodeCompactionMessagePart>().Any()
               || message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.IsCompactionContinue || part.IsCompactionReplay);
    }

    private static OpenCodeMessage? FindFallbackOriginalPromptMessage(
        OpenCodeTranscriptWorkBoundary boundary,
        OpenCodeTranscriptCompactionCollapse compaction,
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById)
    {
        if (sourceById.TryGetValue(boundary.StartMessageId, out var startMessage)
            && IsUserAuthoredPromptMessage(startMessage))
        {
            return startMessage;
        }

        var compactionIndex = FindMessageIndex(source, compaction.CompactionMessageId);
        for (var index = compactionIndex - 1; index >= 0; index--)
        {
            var message = source[index];
            if (IsUserAuthoredPromptMessage(message))
            {
                return message;
            }
        }

        return startMessage;
    }

    private static OpenCodeMessage? FindCompactionReplayPromptMessage(
        OpenCodeTranscriptWorkBoundary boundary,
        OpenCodeTranscriptCompactionCollapse compaction,
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById)
    {
        var compactionIndex = FindMessageIndex(source, compaction.CompactionMessageId);
        var summaryIndex = FindMessageIndex(source, compaction.SummaryMessageId);
        if (compactionIndex < 0)
        {
            return null;
        }

        var startIndex = summaryIndex > compactionIndex ? summaryIndex + 1 : compactionIndex + 1;
        var finalIndex = string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId)
            ? -1
            : FindMessageIndex(source, boundary.FinalOutputMessageId!);
        var stopIndex = finalIndex > startIndex ? finalIndex : source.Count;
        for (var index = startIndex; index < stopIndex; index++)
        {
            var message = source[index];
            if (message.Role == OpenCodeMessageRole.Assistant)
            {
                stopIndex = index;
                break;
            }
        }

        foreach (var id in compaction.ReplayPromptMessageIds)
        {
            if (sourceById.TryGetValue(id, out var message)
                && IsCompactionReplayPromptMessage(message))
            {
                var index = FindMessageIndex(source, message.Id);
                if (index >= startIndex && index < stopIndex)
                {
                    return message;
                }
            }
        }

        for (var index = startIndex; index < stopIndex; index++)
        {
            var message = source[index];
            if (IsCompactionReplayPromptMessage(message))
            {
                return message;
            }
        }

        return null;
    }

    private static bool IsCompactionReplayPromptMessage(OpenCodeMessage message)
    {
        return message.Role == OpenCodeMessageRole.User
               && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.IsCompactionReplay);
    }

    private static bool IsUserAuthoredPromptMessage(OpenCodeMessage message)
    {
        if (message.Role != OpenCodeMessageRole.User
            || message.Parts.OfType<OpenCodeCompactionMessagePart>().Any())
        {
            return false;
        }

        var textParts = message.Parts.OfType<OpenCodeTextMessagePart>().ToArray();
        return textParts.Any(part => !string.IsNullOrWhiteSpace(part.Text))
               && textParts.All(part => !part.IsSynthetic && !part.IsCompactionContinue && !part.IsCompactionReplay);
    }

    private static IReadOnlyList<OpenCodeMessage> GetCompactionSystemMessages(
        OpenCodeTranscriptCompactionCollapse compaction,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById)
    {
        return GetMessagesById(
            new[] { compaction.CompactionMessageId, compaction.SummaryMessageId }
                .Concat(compaction.SyntheticPromptMessageIds)
                .Concat(compaction.ReplayPromptMessageIds),
            sourceById);
    }

    private static int FindMessageIndex(IReadOnlyList<OpenCodeMessage> source, string messageId)
    {
        for (var index = 0; index < source.Count; index++)
        {
            if (string.Equals(source[index].Id, messageId, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    private static IReadOnlyList<OpenCodeMessage> GetMessagesById(IEnumerable<string> ids, IReadOnlyDictionary<string, OpenCodeMessage> sourceById)
    {
        return ids
            .Select(id => sourceById.TryGetValue(id, out var message) ? message : null)
            .Where(message => message is not null)
            .Select(message => message!)
            .ToArray();
    }

    private static OpenCodeMessage CreateWorkingSpanMessage(string workId, string spanId, IReadOnlyList<OpenCodeMessage> hiddenMessages, DateTimeOffset promptCreatedAt)
    {
        return new OpenCodeMessage(
            $"{SyntheticWorkingMessagePrefix}{workId}:{spanId}",
            OpenCodeMessageRole.Assistant,
            promptCreatedAt.AddTicks(1),
            [new OpenCodeWorkingSpanMessagePart(hiddenMessages.ToArray())],
            new OpenCodeMessageMetadata(null, null),
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.None);
    }

    private static OpenCodeMessage CreateCompactionSummaryMessage(
        string workId,
        OpenCodeTranscriptCompactionCollapse compaction,
        IReadOnlyList<OpenCodeMessage> compactedMessages,
        DateTimeOffset promptCreatedAt)
    {
        return new OpenCodeMessage(
            $"oca-compacted:{workId}",
            OpenCodeMessageRole.Assistant,
            promptCreatedAt.AddTicks(2),
            [new OpenCodeCompactionSummaryMessagePart(compaction.SummaryPreview, compaction.FullSummary, compaction.RecallMarkerId, compaction.RecallTailStartMessageId, compaction.CompactionMessageId, compactedMessages.ToArray())],
            new OpenCodeMessageMetadata(null, null),
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.None);
    }

    private static OpenCodeMessage CreateCompactionEventMessage(string workId, IReadOnlyList<OpenCodeMessage> eventMessages, DateTimeOffset promptCreatedAt)
    {
        return new OpenCodeMessage(
            $"{SyntheticCompactionEventMessagePrefix}{workId}",
            OpenCodeMessageRole.Assistant,
            promptCreatedAt.AddTicks(3),
            [new OpenCodeCompactionEventMessagePart(eventMessages.ToArray())],
            new OpenCodeMessageMetadata(null, null),
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.None);
    }

    private static OpenCodeMessage? TryCreateOriginalPromptMessage(string workId, OpenCodeMessage? prompt, DateTimeOffset promptCreatedAt, bool isDisplayOnlyFallback)
    {
        if (prompt is null)
        {
            return null;
        }

        var text = string.Join(
            Environment.NewLine,
            prompt.Parts.OfType<OpenCodeTextMessagePart>()
                .Select(part => part.Text)
                .Where(static value => !string.IsNullOrWhiteSpace(value)));
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var diagnostics = isDisplayOnlyFallback
            ? new[] { new OpenCodeDiagnosticItem(DisplayOnlyFallbackDiagnosticKey, DisplayOnlyFallbackDiagnosticValue) }
            : Array.Empty<OpenCodeDiagnosticItem>();

        return new OpenCodeMessage(
            $"{SyntheticOriginalPromptMessagePrefix}{workId}",
            OpenCodeMessageRole.User,
            promptCreatedAt.AddTicks(4),
            [new OpenCodeOriginalPromptMessagePart(prompt.Id, text, isDisplayOnlyFallback)],
            new OpenCodeMessageMetadata(null, null),
            diagnostics,
            OpenCodeMessageActionAvailability.Copy);
    }

    private void ApplyExpansionOverridesToMessages()
    {
        foreach (var message in Messages)
        {
            foreach (var detail in message.ToolSegments)
            {
                if (_detailExpansionOverrides.TryGetValue(detail.ExpansionKey, out var state))
                {
                    detail.RestoreExpansionState(state.IsExpanded, hasOperatorExpansionState: true);
                    continue;
                }

                detail.RestoreExpansionState(detail.IsExpandedByDefault, hasOperatorExpansionState: false);
            }

            foreach (var detail in GetExpandableTranscriptDetails(message))
            {
                if (detail.PersistsExpansionState && _detailExpansionOverrides.TryGetValue(detail.ExpansionKey, out var state))
                {
                    detail.RestoreExpansionState(state.IsExpanded, hasOperatorExpansionState: true);
                    continue;
                }

                detail.RestoreExpansionState(detail is OpenCodeCompactionEventViewItem, hasOperatorExpansionState: false);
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
            .SelectMany(message => message.ToolSegments)
            .Select(detail => detail.ExpansionKey)
            .Concat(Messages.SelectMany(GetExpandableTranscriptDetails).Select(detail => detail.ExpansionKey))
            .ToHashSet(StringComparer.Ordinal);

        foreach (var key in _detailExpansionOverrides.Keys.ToArray())
        {
            if (!currentKeys.Contains(key))
            {
                _detailExpansionOverrides.Remove(key);
            }
        }
    }

    private static IEnumerable<IOpenCodeExpandableTranscriptDetail> GetExpandableTranscriptDetails(OpenCodeMessageViewItem message)
    {
        return message.Blocks.SelectMany(block => new IOpenCodeExpandableTranscriptDetail?[] { block.Working, block.CompactionSummary, block.CompactionEvent, block.GeneratedContext, block.Reasoning })
            .Where(detail => detail is not null)
            .Select(detail => detail!);
    }

    private void SyncCapabilities(IOpenCodeSession session, OpenCodeFeatureToggles toggles, bool diagnosticsEnabled)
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

        SyncCollection(AvailableVariants, session.Capabilities.AvailableVariants);
        SelectedVariant = session.Capabilities.CurrentVariant;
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
        ShowChildSessions = toggles.ShowChildSessions && session.Capabilities.SupportsChildSessions && ChildSessions.Count > 0;
        ShowRuntimeActions = toggles.ShowRuntimeActions && session.Capabilities.SupportsRuntimeActions && RuntimeActions.Count > 0;
        ShowTaskProgress = toggles.ShowTaskProgress && session.Capabilities.SupportsTaskProgress && TodoItems.Count > 0;
        ShowDiagnostics = toggles.ShowDiagnostics && diagnosticsEnabled && session.Capabilities.SupportsDiagnostics;
        ShowReasoning = toggles.ShowReasoning && session.Capabilities.SupportsReasoning;
        ShowCompactionMarkers = toggles.ShowCompactionMarkers && session.Capabilities.SupportsCompactionMarkers;
        ShowMessageActions = toggles.ShowMessageActions && session.Capabilities.SupportsMessageActions;
        RefreshContextSizeText();
    }

    private void SyncTaskProgress(IOpenCodeSession session, OpenCodeFeatureToggles toggles)
    {
        var items = session.Capabilities.TodoItems;
        if (session is IOpenCodeTaskProgressSession taskProgressSession)
        {
            items = taskProgressSession.TodoItems;
        }

        SyncCollection(TodoItems, items.Select(OpenCodeTodoItemViewItem.Create).ToArray());
        ShowTaskProgress = toggles.ShowTaskProgress && session.Capabilities.SupportsTaskProgress && TodoItems.Count > 0;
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
            ContextSizeText = "Context --";
            return;
        }

        var totalTokenCount = (_contextTokenCount ?? 0) + stagedTokenEstimate;
        var text = _contextTokenCount is null
            ? $"Context ~{FormatTokenCount(stagedTokenEstimate)} staged"
            : $"Context {FormatTokenCount(totalTokenCount)}";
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
            foreach (var diagnostic in message.Diagnostics)
            {
                if (IsContextTokenDiagnostic(diagnostic.Key) && TryParseTokenCount(diagnostic.Value, out var count))
                {
                    return count;
                }
            }
        }

        return null;
    }

    private static bool IsContextTokenDiagnostic(string key)
    {
        return string.Equals(key, "tokens.total", StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, "total", StringComparison.OrdinalIgnoreCase);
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

    private OpenCodeMessageRenderState GetOrCreateRenderState(OpenCodeMessage message, OpenCodeMessageRenderOptions options, bool suppressEmptyAssistantNotice)
    {
        var fingerprint = OpenCodeMessageRenderState.ComputeFingerprint(message, options, suppressEmptyAssistantNotice);
        if (_messageRenderCache.TryGetValue(message.Id, out var cached) && cached.Fingerprint == fingerprint)
        {
            TouchRenderCache(message.Id);
            return cached.RenderState;
        }

        var renderState = OpenCodeMessageRenderState.Create(
            message,
            options,
            fingerprint,
            suppressEmptyAssistantNotice,
            GetOrCreateMarkdownParseResult,
            RestoreToolExpansionOverride,
            RestoreTranscriptDetailExpansionOverride);
        _messageRenderCache[message.Id] = new OpenCodeMessageRenderCacheEntry(fingerprint, renderState);
        TouchRenderCache(message.Id);
        TrimRenderCache();
        return renderState;
    }

    private void RestoreToolExpansionOverride(OpenCodeToolDetailViewItem detail)
    {
        if (_detailExpansionOverrides.TryGetValue(detail.ExpansionKey, out var state))
        {
            detail.RestoreExpansionState(state.IsExpanded, hasOperatorExpansionState: true);
        }
    }

    private void RestoreTranscriptDetailExpansionOverride(IOpenCodeExpandableTranscriptDetail detail)
    {
        if (_detailExpansionOverrides.TryGetValue(detail.ExpansionKey, out var state))
        {
            detail.RestoreExpansionState(state.IsExpanded, hasOperatorExpansionState: true);
        }
    }

    private OpenCodeMarkdownParseResult GetOrCreateMarkdownParseResult(string markdown)
    {
        if (_markdownRenderCache.TryGetValue(markdown, out var cached))
        {
            TouchMarkdownRenderCache(markdown);
            return cached;
        }

        var rendered = OpenCodeMarkdownRenderer.Render(markdown);
        _markdownRenderCache[markdown] = rendered;
        TouchMarkdownRenderCache(markdown);
        TrimMarkdownRenderCache();
        return rendered;
    }

    private void TouchRenderCache(string messageId)
    {
        if (_messageRenderCacheNodes.TryGetValue(messageId, out var existingNode))
        {
            _messageRenderCacheLru.Remove(existingNode);
            _messageRenderCacheLru.AddLast(existingNode);
            return;
        }

        _messageRenderCacheNodes[messageId] = _messageRenderCacheLru.AddLast(messageId);
    }

    private void TrimRenderCache()
    {
        while (_messageRenderCache.Count > MaxMessageRenderCacheEntries && _messageRenderCacheLru.First is not null)
        {
            var evictedId = _messageRenderCacheLru.First.Value;
            _messageRenderCacheLru.RemoveFirst();
            _messageRenderCacheNodes.Remove(evictedId);
            _messageRenderCache.Remove(evictedId);
        }
    }

    private void TouchMarkdownRenderCache(string markdown)
    {
        if (_markdownRenderCacheNodes.TryGetValue(markdown, out var existingNode))
        {
            _markdownRenderCacheLru.Remove(existingNode);
            _markdownRenderCacheLru.AddLast(existingNode);
            return;
        }

        _markdownRenderCacheNodes[markdown] = _markdownRenderCacheLru.AddLast(markdown);
    }

    private void TrimMarkdownRenderCache()
    {
        while (_markdownRenderCache.Count > MaxMarkdownRenderCacheEntries && _markdownRenderCacheLru.First is not null)
        {
            var evicted = _markdownRenderCacheLru.First.Value;
            _markdownRenderCacheLru.RemoveFirst();
            _markdownRenderCacheNodes.Remove(evicted);
            _markdownRenderCache.Remove(evicted);
        }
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

internal sealed record OpenCodeModelProviderViewItem(string ProviderId, string DisplayName);

internal sealed record OpenCodeToolActivityChipViewItem(string ToolName, string StatusText)
{
    public static OpenCodeToolActivityChipViewItem Create(OpenCodeToolActivity activity)
    {
        return new OpenCodeToolActivityChipViewItem(
            string.IsNullOrWhiteSpace(activity.ToolName) ? "tool" : activity.ToolName,
            activity.Status == OpenCodeToolStatus.Pending ? "Pending" : "Running");
    }
}

internal sealed record OpenCodeTodoItemViewItem(string Content, string StatusText, string PriorityText)
{
    public static OpenCodeTodoItemViewItem Create(OpenCodeTodoItem item)
    {
        return new OpenCodeTodoItemViewItem(item.Content, FormatStatus(item), FormatPriority(item));
    }

    private static string FormatStatus(OpenCodeTodoItem item)
    {
        return item.Status switch
        {
            OpenCodeTodoStatus.Pending => "Pending",
            OpenCodeTodoStatus.InProgress => "Active",
            OpenCodeTodoStatus.Completed => "Done",
            OpenCodeTodoStatus.Cancelled => "Cancelled",
            OpenCodeTodoStatus.Failed => "Failed",
            _ => string.IsNullOrWhiteSpace(item.RawStatus) ? "Unknown" : item.RawStatus.Trim(),
        };
    }

    private static string FormatPriority(OpenCodeTodoItem item)
    {
        return item.Priority switch
        {
            OpenCodeTodoPriority.Low => "Low",
            OpenCodeTodoPriority.Medium => "Medium",
            OpenCodeTodoPriority.High => "High",
            _ => string.IsNullOrWhiteSpace(item.RawPriority) ? "Priority unknown" : item.RawPriority.Trim(),
        };
    }
}

internal enum OpenCodeTranscriptBlockKind
{
    Working,
    CompactionSummary,
    CompactionEvent,
    GeneratedContext,
    Text,
    Reasoning,
    OriginalPrompt,
    Tool,
    Compaction,
    ChildSession,
    File,
    ProtocolNotice,
}

internal sealed class OpenCodeTranscriptBlockViewItem
{
    private OpenCodeTranscriptBlockViewItem(
        string key,
        string messageId,
        OpenCodeTranscriptBlockKind kind,
        IReadOnlyList<OpenCodeTextBlockViewItem> textBlocks,
        string? textForCopy,
        OpenCodeWorkingSpanViewItem? working,
        OpenCodeCompactionSummaryViewItem? compactionSummary,
        OpenCodeCompactionEventViewItem? compactionEvent,
        OpenCodeGeneratedContextViewItem? generatedContext,
        OpenCodeReasoningViewItem? reasoning,
        OpenCodeOriginalPromptViewItem? originalPrompt,
        OpenCodeToolDetailViewItem? tool,
        OpenCodeCompactionMarkerViewItem? compaction,
        OpenCodeSessionReference? childSession,
        OpenCodeExternalTargetViewItem? file,
        bool hostsMessageActionCluster)
    {
        Key = key;
        MessageId = messageId;
        Kind = kind;
        TextBlocks = textBlocks;
        TextForCopy = textForCopy;
        Working = working;
        CompactionSummary = compactionSummary;
        CompactionEvent = compactionEvent;
        GeneratedContext = generatedContext;
        Reasoning = reasoning;
        OriginalPrompt = originalPrompt;
        Tool = tool;
        Compaction = compaction;
        ChildSession = childSession;
        File = file;
        HostsMessageActionCluster = hostsMessageActionCluster;
    }

    public string Key { get; }

    public string MessageId { get; }

    public OpenCodeTranscriptBlockKind Kind { get; }

    public IReadOnlyList<OpenCodeTextBlockViewItem> TextBlocks { get; }

    public string? TextForCopy { get; }

    public OpenCodeWorkingSpanViewItem? Working { get; }

    public OpenCodeCompactionSummaryViewItem? CompactionSummary { get; }

    public OpenCodeCompactionEventViewItem? CompactionEvent { get; }

    public OpenCodeGeneratedContextViewItem? GeneratedContext { get; }

    public OpenCodeReasoningViewItem? Reasoning { get; }

    public OpenCodeOriginalPromptViewItem? OriginalPrompt { get; }

    public OpenCodeToolDetailViewItem? Tool { get; }

    public OpenCodeCompactionMarkerViewItem? Compaction { get; }

    public OpenCodeSessionReference? ChildSession { get; }

    public OpenCodeExternalTargetViewItem? File { get; }

    public bool HostsMessageActionCluster { get; }

    public bool IsWorking => Kind == OpenCodeTranscriptBlockKind.Working;

    public bool IsCompactionSummary => Kind == OpenCodeTranscriptBlockKind.CompactionSummary;

    public bool IsCompactionEvent => Kind == OpenCodeTranscriptBlockKind.CompactionEvent;

    public bool IsGeneratedContext => Kind == OpenCodeTranscriptBlockKind.GeneratedContext;

    public bool IsText => Kind == OpenCodeTranscriptBlockKind.Text;

    public bool IsReasoning => Kind == OpenCodeTranscriptBlockKind.Reasoning;

    public bool IsOriginalPrompt => Kind == OpenCodeTranscriptBlockKind.OriginalPrompt;

    public bool IsTool => Kind == OpenCodeTranscriptBlockKind.Tool;

    public bool IsCompaction => Kind == OpenCodeTranscriptBlockKind.Compaction;

    public bool IsChildSession => Kind == OpenCodeTranscriptBlockKind.ChildSession;

    public bool IsFile => Kind == OpenCodeTranscriptBlockKind.File;

    public bool IsProtocolNotice => Kind == OpenCodeTranscriptBlockKind.ProtocolNotice;

    public string ProtocolNoticeText => TextBlocks.Count > 0 ? TextBlocks[0].DisplayText : string.Empty;

    public bool CanCopyText => (IsText || IsGeneratedContext) && !string.IsNullOrWhiteSpace(TextForCopy);

    public OpenCodeTranscriptBlockViewItem WithMessageActionClusterHost()
    {
        if (HostsMessageActionCluster)
        {
            return this;
        }

        return new OpenCodeTranscriptBlockViewItem(Key, MessageId, Kind, TextBlocks, TextForCopy, Working, CompactionSummary, CompactionEvent, GeneratedContext, Reasoning, OriginalPrompt, Tool, Compaction, ChildSession, File, true);
    }

    public static OpenCodeTranscriptBlockViewItem CreateWorking(string workId, OpenCodeWorkingSpanViewItem working)
    {
        return new OpenCodeTranscriptBlockViewItem($"{workId}:working", workId, OpenCodeTranscriptBlockKind.Working, Array.Empty<OpenCodeTextBlockViewItem>(), null, working, null, null, null, null, null, null, null, null, null, false);
    }

    public static OpenCodeTranscriptBlockViewItem CreateCompactionSummary(string messageId, OpenCodeCompactionSummaryViewItem summary)
    {
        return new OpenCodeTranscriptBlockViewItem($"{messageId}:compaction-summary", messageId, OpenCodeTranscriptBlockKind.CompactionSummary, Array.Empty<OpenCodeTextBlockViewItem>(), null, null, summary, null, null, null, null, null, null, null, null, false);
    }

    public static OpenCodeTranscriptBlockViewItem CreateCompactionEvent(string messageId, OpenCodeCompactionEventViewItem compactionEvent)
    {
        return new OpenCodeTranscriptBlockViewItem($"{messageId}:compaction-event", messageId, OpenCodeTranscriptBlockKind.CompactionEvent, Array.Empty<OpenCodeTextBlockViewItem>(), null, null, null, compactionEvent, null, null, null, null, null, null, null, false);
    }

    public static OpenCodeTranscriptBlockViewItem CreateGeneratedContext(string messageId, int ordinal, OpenCodeGeneratedContextViewItem generatedContext)
    {
        return new OpenCodeTranscriptBlockViewItem($"{messageId}:generated-context:{ordinal.ToString(CultureInfo.InvariantCulture)}", messageId, OpenCodeTranscriptBlockKind.GeneratedContext, Array.Empty<OpenCodeTextBlockViewItem>(), generatedContext.FullText, null, null, null, generatedContext, null, null, null, null, null, null, false);
    }

    public static OpenCodeTranscriptBlockViewItem CreateText(string messageId, int ordinal, IReadOnlyList<OpenCodeTextBlockViewItem> textBlocks, string text)
    {
        return new OpenCodeTranscriptBlockViewItem($"{messageId}:text:{ordinal.ToString(CultureInfo.InvariantCulture)}", messageId, OpenCodeTranscriptBlockKind.Text, textBlocks, text, null, null, null, null, null, null, null, null, null, null, false);
    }

    public static OpenCodeTranscriptBlockViewItem CreateReasoning(string messageId, int ordinal, OpenCodeReasoningViewItem reasoning)
    {
        return new OpenCodeTranscriptBlockViewItem($"{messageId}:reasoning:{ordinal.ToString(CultureInfo.InvariantCulture)}", messageId, OpenCodeTranscriptBlockKind.Reasoning, Array.Empty<OpenCodeTextBlockViewItem>(), null, null, null, null, null, reasoning, null, null, null, null, null, false);
    }

    public static OpenCodeTranscriptBlockViewItem CreateOriginalPrompt(string messageId, OpenCodeOriginalPromptViewItem originalPrompt)
    {
        return new OpenCodeTranscriptBlockViewItem($"{messageId}:original-prompt", messageId, OpenCodeTranscriptBlockKind.OriginalPrompt, Array.Empty<OpenCodeTextBlockViewItem>(), null, null, null, null, null, null, originalPrompt, null, null, null, null, false);
    }

    public static OpenCodeTranscriptBlockViewItem CreateTool(string messageId, OpenCodeToolDetailViewItem tool)
    {
        return new OpenCodeTranscriptBlockViewItem(tool.ExpansionKey, messageId, OpenCodeTranscriptBlockKind.Tool, Array.Empty<OpenCodeTextBlockViewItem>(), null, null, null, null, null, null, null, tool, null, null, null, false);
    }

    public static OpenCodeTranscriptBlockViewItem CreateCompaction(string messageId, int ordinal, OpenCodeCompactionMarkerViewItem compaction)
    {
        return new OpenCodeTranscriptBlockViewItem($"{messageId}:compaction:{ordinal.ToString(CultureInfo.InvariantCulture)}", messageId, OpenCodeTranscriptBlockKind.Compaction, Array.Empty<OpenCodeTextBlockViewItem>(), null, null, null, null, null, null, null, null, compaction, null, null, false);
    }

    public static OpenCodeTranscriptBlockViewItem CreateChildSession(string messageId, OpenCodeSessionReference childSession)
    {
        return new OpenCodeTranscriptBlockViewItem($"{messageId}:child:{childSession.SessionId}", messageId, OpenCodeTranscriptBlockKind.ChildSession, Array.Empty<OpenCodeTextBlockViewItem>(), null, null, null, null, null, null, null, null, null, childSession, null, false);
    }

    public static OpenCodeTranscriptBlockViewItem CreateFile(string messageId, int ordinal, OpenCodeExternalTargetViewItem file)
    {
        return new OpenCodeTranscriptBlockViewItem($"{messageId}:file:{ordinal.ToString(CultureInfo.InvariantCulture)}", messageId, OpenCodeTranscriptBlockKind.File, Array.Empty<OpenCodeTextBlockViewItem>(), null, null, null, null, null, null, null, null, null, null, file, false);
    }

    public static OpenCodeTranscriptBlockViewItem CreateProtocolNotice(string messageId, string text)
    {
        return new OpenCodeTranscriptBlockViewItem($"{messageId}:protocol-notice", messageId, OpenCodeTranscriptBlockKind.ProtocolNotice, [OpenCodeTextBlockViewItem.CreateParagraph(messageId, text)], null, null, null, null, null, null, null, null, null, null, null, false);
    }
}

internal sealed record OpenCodeWorkingSpanMessagePart(IReadOnlyList<OpenCodeMessage> Messages) : OpenCodeMessagePart;

internal sealed record OpenCodeCompactionEventMessagePart(IReadOnlyList<OpenCodeMessage> Messages) : OpenCodeMessagePart;

internal sealed record OpenCodeOriginalPromptMessagePart(string SourceMessageId, string Text, bool IsDisplayOnlyFallback) : OpenCodeMessagePart;

internal sealed record OpenCodeCompactionSummaryMessagePart(
    string SummaryPreview,
    string FullSummary,
    string? RecallMarkerId,
    string? RecallTailStartMessageId,
    string SourceMessageId,
    IReadOnlyList<OpenCodeMessage> Messages) : OpenCodeMessagePart;

internal abstract class ViewModelBase : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName ?? string.Empty);
        return true;
    }

    protected void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

internal interface IOpenCodeExpandableTranscriptDetail
{
    string ExpansionKey { get; }

    bool IsExpanded { get; }

    bool HasOperatorExpansionState { get; }

    bool PersistsExpansionState { get; }

    void RestoreExpansionState(bool isExpanded, bool hasOperatorExpansionState);

    void ResetVolatileState();
}

internal sealed class OpenCodeWorkingSpanViewItem : ViewModelBase, IOpenCodeExpandableTranscriptDetail
{
    private bool _isExpanded;
    private bool _hasOperatorExpansionState;

    public OpenCodeWorkingSpanViewItem(string expansionKey, IReadOnlyList<OpenCodeMessageViewItem> messages)
    {
        ExpansionKey = expansionKey;
        Messages = messages;
    }

    public string DisplayText => "Working";

    public string ExpansionKey { get; }

    public IReadOnlyList<OpenCodeMessageViewItem> Messages { get; }

    public bool HasMessages => Messages.Count > 0;

    public bool IsExpanded
    {
        get => _isExpanded;
        private set
        {
            if (SetField(ref _isExpanded, value))
            {
                OnPropertyChanged(nameof(ToggleGlyph));
            }
        }
    }

    public bool HasOperatorExpansionState => _hasOperatorExpansionState;

    public bool PersistsExpansionState => true;

    public string ToggleGlyph => IsExpanded ? "v" : ">";

    public void RestoreExpansionState(bool isExpanded, bool hasOperatorExpansionState)
    {
        _hasOperatorExpansionState = hasOperatorExpansionState;
        IsExpanded = isExpanded;
    }

    public void ResetVolatileState()
    {
    }
}

internal sealed class OpenCodeCompactionSummaryViewItem : ViewModelBase, IOpenCodeExpandableTranscriptDetail
{
    private bool _isExpanded;
    private bool _hasOperatorExpansionState;
    private IReadOnlyList<OpenCodeMessageViewItem> _messages = Array.Empty<OpenCodeMessageViewItem>();
    private int _recallGeneration;
    private bool _isRecallLoading;
    private string? _recallErrorText;
    private string? _recallNoticeText;
    private bool _fallbackLoaded;

    public OpenCodeCompactionSummaryViewItem(
        string expansionKey,
        string summaryPreview,
        string fullSummary,
        OpenCodeCompactionRangeReference? reference,
        IReadOnlyList<OpenCodeMessage> localMessages,
        Func<IReadOnlyList<OpenCodeMessage>, IReadOnlyList<OpenCodeMessageViewItem>> messageFactory)
    {
        ExpansionKey = expansionKey;
        SummaryPreview = summaryPreview;
        FullSummary = fullSummary;
        Reference = reference;
        LocalMessages = localMessages;
        MessageFactory = messageFactory;
    }

    public string ExpansionKey { get; }

    public string SummaryPreview { get; }

    public string FullSummary { get; }

    public OpenCodeCompactionRangeReference? Reference { get; }

    private IReadOnlyList<OpenCodeMessage> LocalMessages { get; }

    private Func<IReadOnlyList<OpenCodeMessage>, IReadOnlyList<OpenCodeMessageViewItem>> MessageFactory { get; }

    public IReadOnlyList<OpenCodeMessageViewItem> Messages => IsExpanded ? EnsureMessages() : Array.Empty<OpenCodeMessageViewItem>();

    public bool HasMessages => LocalMessages.Count > 0 || _messages.Count > 0;

    public bool HasLocalMessages => LocalMessages.Count > 0;

    public bool CanRecall => Reference is not null;

    public bool IsRecallLoading
    {
        get => _isRecallLoading;
        private set => SetField(ref _isRecallLoading, value);
    }

    public string? RecallErrorText
    {
        get => _recallErrorText;
        private set
        {
            if (SetField(ref _recallErrorText, value))
            {
                OnPropertyChanged(nameof(HasRecallError));
            }
        }
    }

    public string? RecallNoticeText
    {
        get => _recallNoticeText;
        private set
        {
            if (SetField(ref _recallNoticeText, value))
            {
                OnPropertyChanged(nameof(HasRecallNotice));
            }
        }
    }

    public bool HasRecallError => !string.IsNullOrWhiteSpace(RecallErrorText);

    public bool HasRecallNotice => !string.IsNullOrWhiteSpace(RecallNoticeText);

    public bool ShowEmptyRecallState => IsExpanded && !IsRecallLoading && !HasRecallError && !HasMessages && _fallbackLoaded;

    public string EmptyRecallText => "No earlier messages were archived for this compaction.";

    public bool CanRetryRecall => CanRecall && !HasLocalMessages && !IsRecallLoading;

    public bool ShouldRequestFallbackRecall => IsExpanded && CanRecall && !HasLocalMessages && !IsRecallLoading && !_fallbackLoaded && !HasRecallError;

    public string DisplayText => string.Equals(SummaryPreview, "Compacted", StringComparison.Ordinal)
        ? "Compacted"
        : $"Compacted - {SummaryPreview}";

    public bool IsExpanded
    {
        get => _isExpanded;
        private set
        {
            if (SetField(ref _isExpanded, value))
            {
                OnPropertyChanged(nameof(ToggleGlyph));
                OnPropertyChanged(nameof(Messages));
                OnPropertyChanged(nameof(ShowEmptyRecallState));
                OnPropertyChanged(nameof(ShouldRequestFallbackRecall));
            }
        }
    }

    public bool HasOperatorExpansionState => _hasOperatorExpansionState;

    public bool PersistsExpansionState => false;

    public string ToggleGlyph => IsExpanded ? "v" : ">";

    public int BeginFallbackRecall()
    {
        _recallGeneration++;
        _fallbackLoaded = false;
        RecallErrorText = null;
        RecallNoticeText = null;
        IsRecallLoading = true;
        RaiseRecallStateChanged();
        return _recallGeneration;
    }

    public bool ApplyFallbackRecall(int generation, OpenCodeCompactedTranscriptRange range)
    {
        if (generation != _recallGeneration || !IsExpanded || HasLocalMessages)
        {
            return false;
        }

        _messages = MessageFactory(range.Messages);
        _fallbackLoaded = true;
        IsRecallLoading = false;
        RecallErrorText = null;
        RecallNoticeText = string.IsNullOrWhiteSpace(range.Notice)
            ? range.IsComplete ? "Loaded compacted range." : "Loaded partial compacted range."
            : range.Notice.Trim();
        RaiseRecallStateChanged();
        return true;
    }

    public bool ApplyFallbackRecallFailure(int generation, string message)
    {
        if (generation != _recallGeneration || !IsExpanded || HasLocalMessages)
        {
            return false;
        }

        _messages = Array.Empty<OpenCodeMessageViewItem>();
        _fallbackLoaded = false;
        IsRecallLoading = false;
        RecallErrorText = string.IsNullOrWhiteSpace(message) ? "Compacted range recall is unavailable." : message.Trim();
        RecallNoticeText = null;
        RaiseRecallStateChanged();
        return true;
    }

    public void RestoreExpansionState(bool isExpanded, bool hasOperatorExpansionState)
    {
        _hasOperatorExpansionState = hasOperatorExpansionState;
        IsExpanded = isExpanded;
    }

    public void ResetVolatileState()
    {
        _recallGeneration++;
        _messages = Array.Empty<OpenCodeMessageViewItem>();
        _fallbackLoaded = false;
        IsRecallLoading = false;
        RecallErrorText = null;
        RecallNoticeText = null;
        RaiseRecallStateChanged();
    }

    private IReadOnlyList<OpenCodeMessageViewItem> EnsureMessages()
    {
        if (_messages.Count == 0 && LocalMessages.Count > 0)
        {
            _messages = MessageFactory(LocalMessages);
        }

        return _messages;
    }

    private void RaiseRecallStateChanged()
    {
        OnPropertyChanged(nameof(Messages));
        OnPropertyChanged(nameof(HasMessages));
        OnPropertyChanged(nameof(ShowEmptyRecallState));
        OnPropertyChanged(nameof(CanRetryRecall));
        OnPropertyChanged(nameof(ShouldRequestFallbackRecall));
    }
}

internal sealed class OpenCodeCompactionEventViewItem : ViewModelBase, IOpenCodeExpandableTranscriptDetail
{
    private readonly IReadOnlyList<OpenCodeMessage> _sourceMessages;
    private readonly Func<IReadOnlyList<OpenCodeMessage>, IReadOnlyList<OpenCodeMessageViewItem>> _messageFactory;
    private IReadOnlyList<OpenCodeMessageViewItem> _messages = Array.Empty<OpenCodeMessageViewItem>();
    private bool _isExpanded;
    private bool _hasOperatorExpansionState;

    public OpenCodeCompactionEventViewItem(string expansionKey, IReadOnlyList<OpenCodeMessage> sourceMessages, Func<IReadOnlyList<OpenCodeMessage>, IReadOnlyList<OpenCodeMessageViewItem>> messageFactory)
    {
        ExpansionKey = expansionKey;
        _sourceMessages = sourceMessages;
        _messageFactory = messageFactory;
        _isExpanded = true;
    }

    public string ExpansionKey { get; }

    public string DisplayText => "Compaction";

    public IReadOnlyList<OpenCodeMessageViewItem> Messages => IsExpanded ? EnsureMessages() : Array.Empty<OpenCodeMessageViewItem>();

    public bool IsExpanded
    {
        get => _isExpanded;
        private set
        {
            if (SetField(ref _isExpanded, value))
            {
                OnPropertyChanged(nameof(ToggleGlyph));
                OnPropertyChanged(nameof(Messages));
            }
        }
    }

    public bool HasOperatorExpansionState => _hasOperatorExpansionState;

    public bool PersistsExpansionState => false;

    public string ToggleGlyph => IsExpanded ? "v" : ">";

    public void RestoreExpansionState(bool isExpanded, bool hasOperatorExpansionState)
    {
        _hasOperatorExpansionState = hasOperatorExpansionState;
        IsExpanded = isExpanded;
    }

    public void ResetVolatileState()
    {
        _messages = Array.Empty<OpenCodeMessageViewItem>();
        OnPropertyChanged(nameof(Messages));
    }

    private IReadOnlyList<OpenCodeMessageViewItem> EnsureMessages()
    {
        if (_messages.Count == 0 && _sourceMessages.Count > 0)
        {
            _messages = _messageFactory(_sourceMessages);
        }

        return _messages;
    }
}

internal sealed class OpenCodeReasoningViewItem : ViewModelBase, IOpenCodeExpandableTranscriptDetail
{
    private bool _isExpanded;
    private bool _hasOperatorExpansionState;

    public OpenCodeReasoningViewItem(string messageId, int ordinal, string text)
    {
        MessageId = messageId;
        Text = text;
        ExpansionKey = $"v1:reasoning|message:{messageId}|part:{ordinal.ToString(CultureInfo.InvariantCulture)}";
        CopyTarget = new OpenCodeToolCopyTargetViewItem(messageId, "copy-reasoning", text);
    }

    public string MessageId { get; }

    public string Text { get; }

    public string ExpansionKey { get; }

    public OpenCodeToolCopyTargetViewItem CopyTarget { get; }

    public bool IsExpanded
    {
        get => _isExpanded;
        private set
        {
            if (SetField(ref _isExpanded, value))
            {
                OnPropertyChanged(nameof(ToggleGlyph));
            }
        }
    }

    public bool HasOperatorExpansionState => _hasOperatorExpansionState;

    public bool PersistsExpansionState => false;

    public string ToggleGlyph => IsExpanded ? "v" : ">";

    public void RestoreExpansionState(bool isExpanded, bool hasOperatorExpansionState)
    {
        _hasOperatorExpansionState = hasOperatorExpansionState;
        IsExpanded = isExpanded;
    }

    public void ResetVolatileState()
    {
    }
}

internal sealed class OpenCodeOriginalPromptViewItem
{
    public OpenCodeOriginalPromptViewItem(string messageId, string sourceMessageId, string text)
    {
        MessageId = messageId;
        SourceMessageId = sourceMessageId;
        Text = text;
    }

    public string MessageId { get; }

    public string SourceMessageId { get; }

    public string Text { get; }
}

internal sealed class OpenCodeGeneratedContextViewItem : ViewModelBase, IOpenCodeExpandableTranscriptDetail
{
    private bool _isExpanded;
    private bool _hasOperatorExpansionState;

    public OpenCodeGeneratedContextViewItem(string expansionKey, string messageId, string label, string fullText, string previewText, long byteCount)
    {
        ExpansionKey = expansionKey;
        MessageId = messageId;
        Label = label;
        FullText = fullText;
        PreviewText = previewText;
        ByteCount = byteCount;
    }

    public string ExpansionKey { get; }

    public string MessageId { get; }

    public string Label { get; }

    public string FullText { get; }

    public string PreviewText { get; }

    public long ByteCount { get; }

    public int CharacterCount => FullText.Length;

    public string DisplayText => $"{Label} - {FormatByteCount(ByteCount)} visible generated context";

    public string DetailText => $"{CharacterCount.ToString("N0", CultureInfo.CurrentCulture)} characters; copied/sent as ordinary visible history.";

    public string ExpandedText => IsExpanded ? FullText : string.Empty;

    public bool IsExpanded
    {
        get => _isExpanded;
        private set
        {
            if (SetField(ref _isExpanded, value))
            {
                OnPropertyChanged(nameof(ToggleGlyph));
                OnPropertyChanged(nameof(ExpandedText));
            }
        }
    }

    public bool HasOperatorExpansionState => _hasOperatorExpansionState;

    public bool PersistsExpansionState => true;

    public string ToggleGlyph => IsExpanded ? "v" : ">";

    public void RestoreExpansionState(bool isExpanded, bool hasOperatorExpansionState)
    {
        _hasOperatorExpansionState = hasOperatorExpansionState;
        IsExpanded = isExpanded;
    }

    public void ResetVolatileState()
    {
    }

    private static string FormatByteCount(long bytes)
    {
        string[] suffixes = ["B", "KB", "MB", "GB"];
        double value = bytes;
        var suffix = 0;
        while (value >= 1024 && suffix < suffixes.Length - 1)
        {
            value /= 1024;
            suffix++;
        }

        return suffix == 0
            ? $"{bytes.ToString("N0", CultureInfo.CurrentCulture)} {suffixes[suffix]}"
            : $"{value.ToString(value >= 10 ? "N0" : "N1", CultureInfo.CurrentCulture)} {suffixes[suffix]}";
    }
}

internal sealed class OpenCodeMessageViewItem : INotifyPropertyChanged
{
    private int _renderFingerprint;
    private string _role = string.Empty;
    private string _timestamp = string.Empty;
    private bool _showHeader = true;
    private IReadOnlyList<string> _textSegments = Array.Empty<string>();
    private IReadOnlyList<OpenCodeTextBlockViewItem> _textBlocks = Array.Empty<OpenCodeTextBlockViewItem>();
    private IReadOnlyList<OpenCodeTranscriptBlockViewItem> _blocks = Array.Empty<OpenCodeTranscriptBlockViewItem>();
    private IReadOnlyList<string> _reasoningSegments = Array.Empty<string>();
    private IReadOnlyList<OpenCodeToolDetailViewItem> _toolSegments = Array.Empty<OpenCodeToolDetailViewItem>();
    private IReadOnlyList<OpenCodeCompactionMarkerViewItem> _compactionSegments = Array.Empty<OpenCodeCompactionMarkerViewItem>();
    private IReadOnlyList<OpenCodeSessionReference> _childSessions = Array.Empty<OpenCodeSessionReference>();
    private IReadOnlyList<OpenCodeExternalTargetViewItem> _files = Array.Empty<OpenCodeExternalTargetViewItem>();
    private IReadOnlyList<OpenCodeDiagnosticViewItem> _diagnosticItems = Array.Empty<OpenCodeDiagnosticViewItem>();
    private OpenCodeMessageActionAvailability _actions;
    private string _plainText = string.Empty;
    private OpenCodeExternalTargetViewItem? _primaryExternalTarget;
    private bool _showInlineThinkingIndicator;
    private bool _isDiagnosticsDisclosureOpen;
    private bool _isSummaryMessage;
    private string? _turnFooterText;
    private string _inlineThinkingIndicatorText = "Thinking";
    private string _inlineThinkingIndicatorDots = ".";

    public OpenCodeMessageViewItem(string id)
    {
        Id = id;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Id { get; }

    public string Role => _role;

    public string Timestamp => _timestamp;

    public bool ShowHeader => _showHeader;

    public IReadOnlyList<string> TextSegments => _textSegments;

    public IReadOnlyList<OpenCodeTextBlockViewItem> TextBlocks => _textBlocks;

    public IReadOnlyList<OpenCodeTranscriptBlockViewItem> Blocks => _blocks;

    public int TranscriptBracketColumn => Blocks.Count == 1 && Blocks[0].IsCompactionSummary
        ? 0
        : Blocks.Count == 1 && (Blocks[0].IsWorking || Blocks[0].IsCompactionEvent)
            ? 2
            : string.Equals(Role, nameof(OpenCodeMessageRole.User), StringComparison.OrdinalIgnoreCase)
                ? 6
                : 4;

    public IReadOnlyList<string> ReasoningSegments => _reasoningSegments;

    public IReadOnlyList<OpenCodeToolDetailViewItem> ToolSegments => _toolSegments;

    public IReadOnlyList<OpenCodeCompactionMarkerViewItem> CompactionSegments => _compactionSegments;

    public IReadOnlyList<OpenCodeSessionReference> ChildSessions => _childSessions;

    public IReadOnlyList<OpenCodeExternalTargetViewItem> Files => _files;

    public IReadOnlyList<OpenCodeDiagnosticViewItem> DiagnosticItems => _diagnosticItems;

    public OpenCodeMessageActionAvailability Actions => _actions;

    public string PlainText => _plainText;

    public OpenCodeExternalTargetViewItem? PrimaryExternalTarget => _primaryExternalTarget;

    public bool ShowInlineThinkingIndicator => _showInlineThinkingIndicator;

    public string InlineThinkingIndicatorText => _inlineThinkingIndicatorText;

    public string InlineThinkingIndicatorDots => _inlineThinkingIndicatorDots;

    public bool HasText => TextBlocks.Count > 0;

    public bool HasReasoning => ReasoningSegments.Count > 0;

    public bool HasToolSegments => ToolSegments.Count > 0;

    public bool HasCompactionMarkers => CompactionSegments.Count > 0;

    public bool HasChildSessions => ChildSessions.Count > 0;

    public bool HasFiles => Files.Count > 0;

    public bool HasDiagnostics => DiagnosticItems.Count > 0;

    public bool IsDiagnosticsDisclosureOpen => _isDiagnosticsDisclosureOpen;

    public bool IsSummaryMessage => _isSummaryMessage;

    public string? TurnFooterText => _turnFooterText;

    public bool HasTurnFooter => !string.IsNullOrWhiteSpace(TurnFooterText);

    public string DiagnosticsLabel => DiagnosticItems.Count == 1
        ? "Debug 1"
        : $"Debug {DiagnosticItems.Count.ToString(CultureInfo.InvariantCulture)}";

    public bool CanCopy => Actions.HasFlag(OpenCodeMessageActionAvailability.Copy);

    public bool CanRetry => string.Equals(Role, nameof(OpenCodeMessageRole.User), StringComparison.OrdinalIgnoreCase)
        && Actions.HasFlag(OpenCodeMessageActionAvailability.Retry);

    public bool CanOpenExternal => PrimaryExternalTarget is not null;

    public bool CanHostInlineThinkingIndicator => string.Equals(Role, nameof(OpenCodeMessageRole.Assistant), StringComparison.OrdinalIgnoreCase);

    public void Apply(OpenCodeMessageRenderState renderState)
    {
        if (_renderFingerprint == renderState.Fingerprint)
        {
            return;
        }

        _renderFingerprint = renderState.Fingerprint;
        _role = renderState.Role;
        _timestamp = renderState.Timestamp;
        _showHeader = renderState.ShowHeader;
        _textSegments = renderState.TextSegments;
        _textBlocks = renderState.TextBlocks;
        _blocks = renderState.Blocks;
        _reasoningSegments = renderState.ReasoningSegments;
        _toolSegments = MergeToolExpansionState(_toolSegments, renderState.ToolSegments);
        _compactionSegments = renderState.CompactionSegments;
        _childSessions = renderState.ChildSessions;
        _files = renderState.Files;
        _diagnosticItems = renderState.DiagnosticItems;
        _actions = renderState.Actions;
        _plainText = renderState.PlainText;
        _primaryExternalTarget = renderState.PrimaryExternalTarget;
        _isSummaryMessage = renderState.IsSummaryMessage;
        _turnFooterText = renderState.TurnFooterText;
        if (_diagnosticItems.Count == 0)
        {
            SetDiagnosticsDisclosureOpen(false);
        }

        OnPropertyChanged(nameof(Role));
        OnPropertyChanged(nameof(Timestamp));
        OnPropertyChanged(nameof(ShowHeader));
        OnPropertyChanged(nameof(TextSegments));
        OnPropertyChanged(nameof(TextBlocks));
        OnPropertyChanged(nameof(Blocks));
        OnPropertyChanged(nameof(TranscriptBracketColumn));
        OnPropertyChanged(nameof(ReasoningSegments));
        OnPropertyChanged(nameof(ToolSegments));
        OnPropertyChanged(nameof(CompactionSegments));
        OnPropertyChanged(nameof(ChildSessions));
        OnPropertyChanged(nameof(Files));
        OnPropertyChanged(nameof(DiagnosticItems));
        OnPropertyChanged(nameof(Actions));
        OnPropertyChanged(nameof(PlainText));
        OnPropertyChanged(nameof(PrimaryExternalTarget));
        OnPropertyChanged(nameof(HasText));
        OnPropertyChanged(nameof(HasReasoning));
        OnPropertyChanged(nameof(HasToolSegments));
        OnPropertyChanged(nameof(HasCompactionMarkers));
        OnPropertyChanged(nameof(HasChildSessions));
        OnPropertyChanged(nameof(HasFiles));
        OnPropertyChanged(nameof(HasDiagnostics));
        OnPropertyChanged(nameof(IsDiagnosticsDisclosureOpen));
        OnPropertyChanged(nameof(IsSummaryMessage));
        OnPropertyChanged(nameof(TurnFooterText));
        OnPropertyChanged(nameof(HasTurnFooter));
        OnPropertyChanged(nameof(DiagnosticsLabel));
        OnPropertyChanged(nameof(CanCopy));
        OnPropertyChanged(nameof(CanRetry));
        OnPropertyChanged(nameof(CanOpenExternal));
        OnPropertyChanged(nameof(CanHostInlineThinkingIndicator));
    }

    public void SetInlineThinkingIndicator(bool isVisible, string text, string dots)
    {
        if (_showInlineThinkingIndicator != isVisible)
        {
            _showInlineThinkingIndicator = isVisible;
            OnPropertyChanged(nameof(ShowInlineThinkingIndicator));
        }

        if (!string.Equals(_inlineThinkingIndicatorText, text, StringComparison.Ordinal))
        {
            _inlineThinkingIndicatorText = text;
            OnPropertyChanged(nameof(InlineThinkingIndicatorText));
        }

        if (!string.Equals(_inlineThinkingIndicatorDots, dots, StringComparison.Ordinal))
        {
            _inlineThinkingIndicatorDots = dots;
            OnPropertyChanged(nameof(InlineThinkingIndicatorDots));
        }
    }

    public void SetDiagnosticsDisclosureOpen(bool isOpen)
    {
        if (_isDiagnosticsDisclosureOpen == isOpen)
        {
            return;
        }

        _isDiagnosticsDisclosureOpen = isOpen;
        OnPropertyChanged(nameof(IsDiagnosticsDisclosureOpen));
    }

    private void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private static IReadOnlyList<OpenCodeToolDetailViewItem> MergeToolExpansionState(
        IReadOnlyList<OpenCodeToolDetailViewItem> previous,
        IReadOnlyList<OpenCodeToolDetailViewItem> next)
    {
        if (previous.Count == 0 || next.Count == 0)
        {
            return next;
        }

        var matchedPrevious = new bool[previous.Count];
        for (var nextIndex = 0; nextIndex < next.Count; nextIndex++)
        {
            var previousIndex = FindMatchingToolSegment(previous, next[nextIndex], matchedPrevious);
            if (previousIndex < 0)
            {
                continue;
            }

            var previousSegment = previous[previousIndex];
            if (previousSegment.HasOperatorExpansionState
                || previousSegment.IsExpandedByDefault == next[nextIndex].IsExpandedByDefault)
            {
                next[nextIndex].RestoreExpansionState(previousSegment.IsExpanded, previousSegment.HasOperatorExpansionState);
            }

            matchedPrevious[previousIndex] = true;
        }

        return next;
    }

    private static int FindMatchingToolSegment(
        IReadOnlyList<OpenCodeToolDetailViewItem> previous,
        OpenCodeToolDetailViewItem next,
        bool[] matchedPrevious)
    {
        for (var index = 0; index < previous.Count; index++)
        {
            if (!matchedPrevious[index]
                && string.Equals(previous[index].ExpansionKey, next.ExpansionKey, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }
}

internal sealed record OpenCodeExternalTargetViewItem(
    string MessageId,
    string Target,
    string DisplayName,
    OpenCodeExternalOpenKind Kind,
    string SourceSurface,
    string? DisplayContext = null,
    string? ToolCallId = null,
    string? MessagePartId = null);

internal sealed record OpenCodeToolCopyTargetViewItem(string MessageId, string Action, string Text)
{
    public bool CanCopy => !string.IsNullOrWhiteSpace(Text);
}

internal sealed class OpenCodeToolDetailViewItem : INotifyPropertyChanged
{
    private bool _isExpanded;
    private bool _hasOperatorExpansionState;

    public OpenCodeToolDetailViewItem(
        string messageId,
        string expansionKey,
        string callId,
        string toolName,
        string statusText,
        string header,
        string? title,
        string? input,
        string? output,
        string? errorText,
        OpenCodePatchProgressViewItem? patchProgress,
        IReadOnlyList<OpenCodeDiagnosticViewItem> details,
        IReadOnlyList<OpenCodeExternalTargetViewItem> externalTargets,
        bool isExpandedByDefault)
    {
        MessageId = messageId;
        ExpansionKey = expansionKey;
        CallId = callId;
        ToolName = toolName;
        StatusText = statusText;
        Header = header;
        Title = title;
        Input = input;
        Output = output;
        ErrorText = errorText;
        PatchProgress = patchProgress;
        Details = details;
        ExternalTargets = externalTargets;
        InputCopyTarget = CreateCopyTarget(messageId, "copy-tool-input", input);
        OutputCopyTarget = CreateCopyTarget(messageId, "copy-tool-output", output);
        ErrorCopyTarget = CreateCopyTarget(messageId, "copy-tool-error", errorText);
        IsExpandedByDefault = isExpandedByDefault;
        _isExpanded = isExpandedByDefault;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string MessageId { get; }

    public string ExpansionKey { get; }

    public string CallId { get; }

    public string ToolName { get; }

    public string StatusText { get; }

    public string Header { get; }

    public string ToggleGlyph => IsExpanded ? "v" : ">";

    public string? Title { get; }

    public string? Input { get; }

    public string? Output { get; }

    public string? ErrorText { get; }

    public OpenCodePatchProgressViewItem? PatchProgress { get; }

    public IReadOnlyList<OpenCodeDiagnosticViewItem> Details { get; }

    public IReadOnlyList<OpenCodeExternalTargetViewItem> ExternalTargets { get; }

    public OpenCodeToolCopyTargetViewItem? InputCopyTarget { get; }

    public OpenCodeToolCopyTargetViewItem? OutputCopyTarget { get; }

    public OpenCodeToolCopyTargetViewItem? ErrorCopyTarget { get; }

    public bool IsExpandedByDefault { get; }

    internal bool HasOperatorExpansionState => _hasOperatorExpansionState;

    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetExpansionState(value, hasOperatorExpansionState: true);
    }

    internal void RestoreExpansionState(bool isExpanded, bool hasOperatorExpansionState)
    {
        SetExpansionState(isExpanded, hasOperatorExpansionState);
    }

    public bool HasCallId => !string.IsNullOrWhiteSpace(CallId);

    public bool HasTitle => !string.IsNullOrWhiteSpace(Title) && !string.Equals(Title, ToolName, StringComparison.OrdinalIgnoreCase);

    public bool HasInput => !string.IsNullOrWhiteSpace(Input);

    public bool HasOutput => !string.IsNullOrWhiteSpace(Output);

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorText);

    public bool CanCopyInput => InputCopyTarget?.CanCopy == true;

    public bool CanCopyOutput => OutputCopyTarget?.CanCopy == true;

    public bool CanCopyError => ErrorCopyTarget?.CanCopy == true;

    public bool HasPatchProgress => PatchProgress is not null;

    public bool HasDetails => Details.Count > 0;

    public bool HasExternalTargets => ExternalTargets.Count > 0;

    public static OpenCodeToolDetailViewItem Create(OpenCodeToolMessagePart part, string messageId, int toolPartOrdinal)
    {
        var toolName = string.IsNullOrWhiteSpace(part.ToolName) ? "tool" : part.ToolName;
        var statusText = FormatToolStatus(part.Status);
        var patchProgress = OpenCodePatchProgressViewItem.TryCreate(part);
        var header = patchProgress?.Header ?? (string.IsNullOrWhiteSpace(part.Title) || string.Equals(part.Title, toolName, StringComparison.OrdinalIgnoreCase)
            ? $"{toolName} - {statusText}"
            : $"{toolName} - {part.Title} - {statusText}");

        return new OpenCodeToolDetailViewItem(
            messageId,
            CreateExpansionKey(part, messageId, toolPartOrdinal, toolName),
            part.CallId,
            toolName,
            statusText,
            header,
            part.Title,
            part.Input,
            part.Summary,
            part.ErrorText,
            patchProgress,
            part.Details.Select(detail => OpenCodeDiagnosticViewItem.Create(new OpenCodeDiagnosticItem(detail.Key, detail.Value))).ToArray(),
            CreateToolExternalTargets(part, messageId),
            part.Status is OpenCodeToolStatus.Pending or OpenCodeToolStatus.Running);
    }

    private static OpenCodeToolCopyTargetViewItem? CreateCopyTarget(string messageId, string action, string? text)
    {
        return string.IsNullOrWhiteSpace(text)
            ? null
            : new OpenCodeToolCopyTargetViewItem(messageId, action, text);
    }

    private static IReadOnlyList<OpenCodeExternalTargetViewItem> CreateToolExternalTargets(OpenCodeToolMessagePart part, string messageId)
    {
        return part.Details
            .Select(detail => TryCreateToolExternalTarget(part, messageId, detail.Key, detail.Value))
            .Where(target => target is not null)
            .Select(target => target!)
            .DistinctBy(target => (target.Kind, target.Target, target.DisplayName), EqualityComparer<(OpenCodeExternalOpenKind, string, string)>.Default)
            .ToArray();
    }

    private static OpenCodeExternalTargetViewItem? TryCreateToolExternalTarget(OpenCodeToolMessagePart part, string messageId, string key, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        var kind = InferOpenKind(trimmed);
        if (kind != OpenCodeExternalOpenKind.Url && !LooksLikeFileTarget(key, trimmed))
        {
            return null;
        }

        return new OpenCodeExternalTargetViewItem(
            messageId,
            trimmed,
            string.IsNullOrWhiteSpace(key) ? trimmed : key,
            kind,
            "ToolDetail",
            string.IsNullOrWhiteSpace(part.Title) ? part.ToolName : part.Title,
            part.CallId);
    }

    private static bool LooksLikeFileTarget(string key, string value)
    {
        if (Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            return string.Equals(uri.Scheme, Uri.UriSchemeFile, StringComparison.OrdinalIgnoreCase);
        }

        return key.Contains("file", StringComparison.OrdinalIgnoreCase)
               || key.Contains("path", StringComparison.OrdinalIgnoreCase)
               || value.Contains('/')
               || value.Contains('\\');
    }

    private static OpenCodeExternalOpenKind InferOpenKind(string target)
    {
        return Uri.TryCreate(target, UriKind.Absolute, out var uri)
               && (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            ? OpenCodeExternalOpenKind.Url
            : OpenCodeExternalOpenKind.File;
    }

    private static string CreateExpansionKey(OpenCodeToolMessagePart part, string messageId, int toolPartOrdinal, string toolName)
    {
        var normalizedMessageId = string.IsNullOrWhiteSpace(messageId) ? "unknown" : messageId;
        if (!string.IsNullOrWhiteSpace(part.CallId))
        {
            return $"v1:tool|message:{normalizedMessageId}|call:{part.CallId}";
        }

        var identity = string.Join("\n", toolName, part.Title, part.Input, part.Summary, part.ErrorText);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)))[..16].ToLowerInvariant();
        return $"v1:tool|message:{normalizedMessageId}|ordinal:{toolPartOrdinal.ToString(CultureInfo.InvariantCulture)}|hash:{hash}";
    }

    private void SetExpansionState(bool isExpanded, bool hasOperatorExpansionState)
    {
        if (_isExpanded == isExpanded && _hasOperatorExpansionState == hasOperatorExpansionState)
        {
            return;
        }

        var expansionChanged = _isExpanded != isExpanded;
        _isExpanded = isExpanded;
        _hasOperatorExpansionState = hasOperatorExpansionState;
        if (expansionChanged)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsExpanded)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ToggleGlyph)));
        }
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
}

internal sealed record OpenCodePatchProgressViewItem(
    string PhaseText,
    string SummaryText,
    IReadOnlyList<OpenCodePatchFileViewItem> Files)
{
    public string Header => $"Patch - {PhaseText} - {SummaryText}";

    public bool HasFiles => Files.Count > 0;

    public static OpenCodePatchProgressViewItem? TryCreate(OpenCodeToolMessagePart part)
    {
        if (!string.Equals(part.ToolName, "apply_patch", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(part.ToolName, "patch", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var phase = part.Status switch
        {
            OpenCodeToolStatus.Pending => "Preparing patch",
            OpenCodeToolStatus.Running => "Applying patch",
            OpenCodeToolStatus.Completed => "Applied patch",
            OpenCodeToolStatus.Error => "Patch failed",
            _ => "Patch",
        };

        var patchText = ExtractPatchText(part.Input);
        if (string.IsNullOrWhiteSpace(patchText))
        {
            return new OpenCodePatchProgressViewItem(phase, "waiting for patch text", Array.Empty<OpenCodePatchFileViewItem>());
        }

        var files = ParsePatchFiles(patchText);
        if (files.Count == 0)
        {
            return new OpenCodePatchProgressViewItem(phase, "patch text received", Array.Empty<OpenCodePatchFileViewItem>());
        }

        var additions = files.Sum(file => file.Additions);
        var deletions = files.Sum(file => file.Deletions);
        var fileLabel = files.Count == 1 ? "1 file" : $"{files.Count.ToString(CultureInfo.InvariantCulture)} files";
        var summary = $"{fileLabel}, +{additions.ToString(CultureInfo.InvariantCulture)}/-{deletions.ToString(CultureInfo.InvariantCulture)}";
        return new OpenCodePatchProgressViewItem(phase, summary, files);
    }

    private static string? ExtractPatchText(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        var trimmed = input.Trim();
        if (trimmed.StartsWith("*** Begin Patch", StringComparison.Ordinal))
        {
            return trimmed;
        }

        try
        {
            using var document = JsonDocument.Parse(trimmed);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("patchText", out var patchText)
                && patchText.ValueKind == JsonValueKind.String)
            {
                return patchText.GetString();
            }
        }
        catch (JsonException)
        {
        }

        return null;
    }

    private static IReadOnlyList<OpenCodePatchFileViewItem> ParsePatchFiles(string patchText)
    {
        var files = new List<PatchFileBuilder>();
        PatchFileBuilder? current = null;
        foreach (var rawLine in patchText.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n'))
        {
            var line = rawLine.TrimEnd();
            if (TryReadPatchHeader(line, "*** Add File:", out var path))
            {
                current = AddFile(files, path, "Created");
                continue;
            }

            if (TryReadPatchHeader(line, "*** Delete File:", out path))
            {
                current = AddFile(files, path, "Deleted");
                continue;
            }

            if (TryReadPatchHeader(line, "*** Update File:", out path))
            {
                current = AddFile(files, path, "Patched");
                continue;
            }

            if (current is not null && TryReadPatchHeader(line, "*** Move to:", out path))
            {
                current.Action = "Moved";
                current.Path = $"{current.Path} -> {path}";
                continue;
            }

            if (current is null || line.StartsWith("***", StringComparison.Ordinal))
            {
                continue;
            }

            if (line.StartsWith('+') && !line.StartsWith("+++", StringComparison.Ordinal))
            {
                current.Additions++;
                continue;
            }

            if (line.StartsWith('-') && !line.StartsWith("---", StringComparison.Ordinal))
            {
                current.Deletions++;
            }
        }

        return files
            .Select(file => new OpenCodePatchFileViewItem(file.Action, file.Path, file.Additions, file.Deletions))
            .ToArray();
    }

    private static PatchFileBuilder AddFile(ICollection<PatchFileBuilder> files, string path, string action)
    {
        var file = new PatchFileBuilder(path, action);
        files.Add(file);
        return file;
    }

    private static bool TryReadPatchHeader(string line, string prefix, out string path)
    {
        path = string.Empty;
        if (!line.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        path = line[prefix.Length..].Trim();
        return !string.IsNullOrWhiteSpace(path);
    }

    private sealed class PatchFileBuilder(string path, string action)
    {
        public string Path { get; set; } = path;

        public string Action { get; set; } = action;

        public int Additions { get; set; }

        public int Deletions { get; set; }
    }
}

internal sealed record OpenCodePatchFileViewItem(string Action, string Path, int Additions, int Deletions)
{
    public string ChangeText => $"+{Additions.ToString(CultureInfo.InvariantCulture)}/-{Deletions.ToString(CultureInfo.InvariantCulture)}";
}

internal sealed record OpenCodeCompactionMarkerViewItem(string DisplayText, OpenCodeCompactionRangeReference? Reference)
{
    public bool CanRecall => Reference is not null;
}

internal sealed record OpenCodeDiagnosticViewItem(string Label, string Value)
{
    public static OpenCodeDiagnosticViewItem Create(OpenCodeDiagnosticItem item)
    {
        return new OpenCodeDiagnosticViewItem(FormatLabel(item.Key), item.Value);
    }

    private static string FormatLabel(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return "Detail";
        }

        var words = key
            .Split(new[] { '.', '_' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(part => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(part));
        return string.Join(" ", words);
    }
}

internal enum OpenCodeTextBlockKind
{
    Paragraph,
    Heading,
    Quote,
    ListItem,
    CodeBlock,
    HorizontalRule,
}

internal enum OpenCodeSyntaxTokenKind
{
    Plain,
    Keyword,
    String,
    Comment,
    Number,
    Type,
    Punctuation,
    Tag,
    Attribute,
    Operator,
}

internal sealed class OpenCodeTextBlockViewItem
{
    public OpenCodeTextBlockViewItem(
        string messageId,
        OpenCodeTextBlockKind kind,
        string text,
        int headingLevel,
        string? prefix,
        string code,
        string? language,
        IReadOnlyList<OpenCodeCodeLineViewItem> codeLines,
        IReadOnlyList<OpenCodeExternalTargetViewItem> links)
    {
        MessageId = messageId;
        Kind = kind;
        Text = text;
        HeadingLevel = headingLevel;
        Prefix = prefix;
        Code = code;
        Language = language;
        CodeLines = codeLines;
        Links = links;
    }

    public string MessageId { get; }

    public OpenCodeTextBlockKind Kind { get; }

    public string Text { get; }

    public int HeadingLevel { get; }

    public string? Prefix { get; }

    public string Code { get; }

    public string? Language { get; }

    public IReadOnlyList<OpenCodeCodeLineViewItem> CodeLines { get; }

    public IReadOnlyList<OpenCodeExternalTargetViewItem> Links { get; }

    public string DisplayText => string.IsNullOrWhiteSpace(Prefix)
        ? Text
        : $"{Prefix} {Text}";

    public string DetailText => IsCodeBlock ? Code : DisplayText;

    public string LanguageLabel => string.IsNullOrWhiteSpace(Language)
        ? "code"
        : Language!;

    public bool IsParagraph => Kind == OpenCodeTextBlockKind.Paragraph;

    public bool IsHeading => Kind == OpenCodeTextBlockKind.Heading;

    public bool IsQuote => Kind == OpenCodeTextBlockKind.Quote;

    public bool IsListItem => Kind == OpenCodeTextBlockKind.ListItem;

    public bool IsCodeBlock => Kind == OpenCodeTextBlockKind.CodeBlock;

    public bool IsHorizontalRule => Kind == OpenCodeTextBlockKind.HorizontalRule;

    public bool HasLinks => Links.Count > 0;

    public bool CanCopyCode => IsCodeBlock && !string.IsNullOrWhiteSpace(Code);

    public double HeadingFontSize => HeadingLevel switch
    {
        1 => 20,
        2 => 18,
        3 => 16,
        _ => 14,
    };

    public static OpenCodeTextBlockViewItem CreateParagraph(string messageId, string text)
    {
        return new OpenCodeTextBlockViewItem(
            messageId,
            OpenCodeTextBlockKind.Paragraph,
            text,
            0,
            null,
            string.Empty,
            null,
            Array.Empty<OpenCodeCodeLineViewItem>(),
            Array.Empty<OpenCodeExternalTargetViewItem>());
    }
}

internal sealed record OpenCodeCodeLineViewItem(IReadOnlyList<OpenCodeCodeTokenViewItem> Tokens);

internal sealed record OpenCodeCodeTokenViewItem(string Text, OpenCodeSyntaxTokenKind Kind);

internal readonly record struct OpenCodeMessageRenderOptions(
    bool ShowMarkdown,
    bool ShowReasoning,
    bool ShowCompactionMarkers,
    bool ShowCompactionRecall,
    bool ShowDiagnostics,
    bool ShowMessageActions,
    IReadOnlySet<string> CompleteFinalOutputMessageIds)
{
    public static OpenCodeMessageRenderOptions Create(
        OpenCodeSessionCapabilities capabilities,
        OpenCodeFeatureToggles toggles,
        bool diagnosticsEnabled,
        IReadOnlySet<string> completeFinalOutputMessageIds)
    {
        return new OpenCodeMessageRenderOptions(
            toggles.ShowMarkdown && capabilities.SupportsMarkdown,
            toggles.ShowReasoning && capabilities.SupportsReasoning,
            toggles.ShowCompactionMarkers && capabilities.SupportsCompactionMarkers,
            toggles.ShowCompactionRecall && capabilities.SupportsCompactionRecall,
            toggles.ShowDiagnostics && diagnosticsEnabled && capabilities.SupportsDiagnostics,
            toggles.ShowMessageActions && capabilities.SupportsMessageActions,
            completeFinalOutputMessageIds);
    }
}

internal sealed record OpenCodeMessageRenderCacheEntry(int Fingerprint, OpenCodeMessageRenderState RenderState);

internal static class OpenCodeModelDisplayFormatter
{
    public static string? FormatConnectorModelVariant(OpenCodeModelSelection? selection)
    {
        return selection is null
            ? null
            : FormatConnectorModelVariant(selection.ProviderId, selection.ModelId, selection.Variant, null, null);
    }

    public static string? FormatConnectorModelVariant(
        string? providerId,
        string? modelId,
        string? variant,
        string? providerDisplayName,
        string? modelDisplayName)
    {
        var provider = string.IsNullOrWhiteSpace(providerDisplayName) ? providerId?.Trim() : providerDisplayName.Trim();
        var model = string.IsNullOrWhiteSpace(modelDisplayName) ? modelId?.Trim() : modelDisplayName.Trim();
        if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(model))
        {
            return null;
        }

        var text = $"{provider}/{model}";
        return string.IsNullOrWhiteSpace(variant) ? text : $"{text}/{variant.Trim()}";
    }
}

internal sealed class OpenCodeMarkdownParseResult
{
    public OpenCodeMarkdownParseResult(IReadOnlyList<OpenCodeMarkdownBlockSpec> blocks)
    {
        Blocks = blocks;
    }

    public IReadOnlyList<OpenCodeMarkdownBlockSpec> Blocks { get; }

    public IReadOnlyList<OpenCodeTextBlockViewItem> Bind(string messageId)
    {
        return Blocks.Select(block => block.Bind(messageId)).ToArray();
    }
}

internal sealed record OpenCodeMarkdownBlockSpec(
    OpenCodeTextBlockKind Kind,
    string Text,
    int HeadingLevel,
    string? Prefix,
    string Code,
    string? Language,
    IReadOnlyList<OpenCodeCodeLineSpec> CodeLines,
    IReadOnlyList<OpenCodeExternalTargetSpec> Links)
{
    public OpenCodeTextBlockViewItem Bind(string messageId)
    {
        return new OpenCodeTextBlockViewItem(
            messageId,
            Kind,
            Text,
            HeadingLevel,
            Prefix,
            Code,
            Language,
            CodeLines.Select(line => line.Bind()).ToArray(),
            Links.Select(link => link.Bind(messageId)).ToArray());
    }

    public static OpenCodeMarkdownBlockSpec CreateParagraph(string text, IReadOnlyList<OpenCodeExternalTargetSpec> links)
    {
        return new OpenCodeMarkdownBlockSpec(
            OpenCodeTextBlockKind.Paragraph,
            text,
            0,
            null,
            string.Empty,
            null,
            Array.Empty<OpenCodeCodeLineSpec>(),
            links);
    }

    public static OpenCodeMarkdownBlockSpec CreateHeading(string text, int headingLevel, IReadOnlyList<OpenCodeExternalTargetSpec> links)
    {
        return new OpenCodeMarkdownBlockSpec(
            OpenCodeTextBlockKind.Heading,
            text,
            headingLevel,
            null,
            string.Empty,
            null,
            Array.Empty<OpenCodeCodeLineSpec>(),
            links);
    }

    public static OpenCodeMarkdownBlockSpec CreateQuote(string text, IReadOnlyList<OpenCodeExternalTargetSpec> links)
    {
        return new OpenCodeMarkdownBlockSpec(
            OpenCodeTextBlockKind.Quote,
            text,
            0,
            null,
            string.Empty,
            null,
            Array.Empty<OpenCodeCodeLineSpec>(),
            links);
    }

    public static OpenCodeMarkdownBlockSpec CreateListItem(string prefix, string text, IReadOnlyList<OpenCodeExternalTargetSpec> links)
    {
        return new OpenCodeMarkdownBlockSpec(
            OpenCodeTextBlockKind.ListItem,
            text,
            0,
            prefix,
            string.Empty,
            null,
            Array.Empty<OpenCodeCodeLineSpec>(),
            links);
    }

    public static OpenCodeMarkdownBlockSpec CreateCodeBlock(string code, string? language, IReadOnlyList<OpenCodeCodeLineSpec> codeLines)
    {
        return new OpenCodeMarkdownBlockSpec(
            OpenCodeTextBlockKind.CodeBlock,
            string.Empty,
            0,
            null,
            code,
            language,
            codeLines,
            Array.Empty<OpenCodeExternalTargetSpec>());
    }

    public static OpenCodeMarkdownBlockSpec CreateHorizontalRule()
    {
        return new OpenCodeMarkdownBlockSpec(
            OpenCodeTextBlockKind.HorizontalRule,
            string.Empty,
            0,
            null,
            string.Empty,
            null,
            Array.Empty<OpenCodeCodeLineSpec>(),
            Array.Empty<OpenCodeExternalTargetSpec>());
    }
}

internal sealed record OpenCodeCodeLineSpec(IReadOnlyList<OpenCodeCodeTokenSpec> Tokens)
{
    public OpenCodeCodeLineViewItem Bind()
    {
        return new OpenCodeCodeLineViewItem(Tokens.Select(token => token.Bind()).ToArray());
    }
}

internal sealed record OpenCodeCodeTokenSpec(string Text, OpenCodeSyntaxTokenKind Kind)
{
    public OpenCodeCodeTokenViewItem Bind()
    {
        return new OpenCodeCodeTokenViewItem(Text, Kind);
    }
}

internal sealed record OpenCodeExternalTargetSpec(string DisplayName, string Target, OpenCodeExternalOpenKind Kind)
{
    public OpenCodeExternalTargetViewItem Bind(string messageId)
    {
        return new OpenCodeExternalTargetViewItem(messageId, Target, DisplayName, Kind, "MarkdownLink", DisplayName);
    }
}

internal sealed class OpenCodeMessageRenderState
{
    private const string SyntheticWorkingMessagePrefix = "oca-working:";
    private const string SyntheticCompactionSummaryMessagePrefix = "oca-compacted:";
    private const string SyntheticCompactionEventMessagePrefix = "oca-compaction-event:";
    private const string SyntheticOriginalPromptMessagePrefix = "oca-original-prompt:";
    private const string EmptyProtocolAssistantNoticeText = "Response opened. No visible Content.";
    private const string HostVisibleContextMetadataSource = "host_visible_context";
    private const int LargeGeneratedContextCollapseThreshold = 16 * 1024;
    private const int GeneratedContextPreviewLength = 640;

    private OpenCodeMessageRenderState(
        int fingerprint,
        string role,
        string timestamp,
        bool showHeader,
        IReadOnlyList<string> textSegments,
        IReadOnlyList<OpenCodeTextBlockViewItem> textBlocks,
        IReadOnlyList<OpenCodeTranscriptBlockViewItem> blocks,
        IReadOnlyList<string> reasoningSegments,
        IReadOnlyList<OpenCodeToolDetailViewItem> toolSegments,
        IReadOnlyList<OpenCodeCompactionMarkerViewItem> compactionSegments,
        IReadOnlyList<OpenCodeSessionReference> childSessions,
        IReadOnlyList<OpenCodeExternalTargetViewItem> files,
        IReadOnlyList<OpenCodeDiagnosticViewItem> diagnosticItems,
        OpenCodeMessageActionAvailability actions,
        string plainText,
        OpenCodeExternalTargetViewItem? primaryExternalTarget,
        bool isSummaryMessage,
        string? turnFooterText)
    {
        Fingerprint = fingerprint;
        Role = role;
        Timestamp = timestamp;
        ShowHeader = showHeader;
        TextSegments = textSegments;
        TextBlocks = textBlocks;
        Blocks = blocks;
        ReasoningSegments = reasoningSegments;
        ToolSegments = toolSegments;
        CompactionSegments = compactionSegments;
        ChildSessions = childSessions;
        Files = files;
        DiagnosticItems = diagnosticItems;
        Actions = actions;
        PlainText = plainText;
        PrimaryExternalTarget = primaryExternalTarget;
        IsSummaryMessage = isSummaryMessage;
        TurnFooterText = turnFooterText;
    }

    public int Fingerprint { get; }

    public string Role { get; }

    public string Timestamp { get; }

    public bool ShowHeader { get; }

    public IReadOnlyList<string> TextSegments { get; }

    public IReadOnlyList<OpenCodeTextBlockViewItem> TextBlocks { get; }

    public IReadOnlyList<OpenCodeTranscriptBlockViewItem> Blocks { get; }

    public IReadOnlyList<string> ReasoningSegments { get; }

    public IReadOnlyList<OpenCodeToolDetailViewItem> ToolSegments { get; }

    public IReadOnlyList<OpenCodeCompactionMarkerViewItem> CompactionSegments { get; }

    public IReadOnlyList<OpenCodeSessionReference> ChildSessions { get; }

    public IReadOnlyList<OpenCodeExternalTargetViewItem> Files { get; }

    public IReadOnlyList<OpenCodeDiagnosticViewItem> DiagnosticItems { get; }

    public OpenCodeMessageActionAvailability Actions { get; }

    public string PlainText { get; }

    public OpenCodeExternalTargetViewItem? PrimaryExternalTarget { get; }

    public bool IsSummaryMessage { get; }

    public string? TurnFooterText { get; }

    public static OpenCodeMessageRenderState Create(
        OpenCodeMessage message,
        OpenCodeMessageRenderOptions options,
        int fingerprint,
        bool suppressEmptyAssistantNotice,
        Func<string, OpenCodeMarkdownParseResult> getMarkdownParseResult,
        Action<OpenCodeToolDetailViewItem> restoreToolExpansionOverride,
        Action<IOpenCodeExpandableTranscriptDetail> restoreTranscriptDetailExpansionOverride)
    {
        if (IsSyntheticWorkingMessage(message))
        {
            var workingPart = message.Parts.OfType<OpenCodeWorkingSpanMessagePart>().FirstOrDefault();
            var workingMessages = workingPart?.Messages
                .Select(hiddenMessage => CreateNestedMessageViewItem(
                    hiddenMessage,
                    options,
                    getMarkdownParseResult,
                    restoreToolExpansionOverride,
                    restoreTranscriptDetailExpansionOverride))
                .ToArray() ?? Array.Empty<OpenCodeMessageViewItem>();
            var working = new OpenCodeWorkingSpanViewItem($"v1:working|message:{message.Id}", workingMessages);
            restoreTranscriptDetailExpansionOverride(working);
            return new OpenCodeMessageRenderState(
                fingerprint,
                nameof(OpenCodeMessageRole.Assistant),
                string.Empty,
                false,
                Array.Empty<string>(),
                Array.Empty<OpenCodeTextBlockViewItem>(),
                [OpenCodeTranscriptBlockViewItem.CreateWorking(message.Id, working)],
                Array.Empty<string>(),
                Array.Empty<OpenCodeToolDetailViewItem>(),
                Array.Empty<OpenCodeCompactionMarkerViewItem>(),
                Array.Empty<OpenCodeSessionReference>(),
                Array.Empty<OpenCodeExternalTargetViewItem>(),
                Array.Empty<OpenCodeDiagnosticViewItem>(),
                OpenCodeMessageActionAvailability.None,
                string.Empty,
                null,
                false,
                null);
        }

        if (IsSyntheticCompactionSummaryMessage(message))
        {
            var summaryPart = message.Parts.OfType<OpenCodeCompactionSummaryMessagePart>().First();
            var markerId = string.IsNullOrWhiteSpace(summaryPart.RecallMarkerId)
                ? null
                : summaryPart.RecallMarkerId;
            var reference = markerId is null
                ? null
                : new OpenCodeCompactionRangeReference(markerId, summaryPart.RecallTailStartMessageId, summaryPart.SourceMessageId);
            var summary = new OpenCodeCompactionSummaryViewItem(
                $"v1:compaction-summary|message:{message.Id}",
                summaryPart.SummaryPreview,
                summaryPart.FullSummary,
                reference,
                summaryPart.Messages,
                nestedMessages => CreateNestedMessageViewItems(nestedMessages, options, getMarkdownParseResult, restoreToolExpansionOverride, restoreTranscriptDetailExpansionOverride, suppressEmptySummaryNotices: true));
            restoreTranscriptDetailExpansionOverride(summary);
            return new OpenCodeMessageRenderState(
                fingerprint,
                nameof(OpenCodeMessageRole.Assistant),
                string.Empty,
                false,
                Array.Empty<string>(),
                Array.Empty<OpenCodeTextBlockViewItem>(),
                [OpenCodeTranscriptBlockViewItem.CreateCompactionSummary(message.Id, summary)],
                Array.Empty<string>(),
                Array.Empty<OpenCodeToolDetailViewItem>(),
                Array.Empty<OpenCodeCompactionMarkerViewItem>(),
                Array.Empty<OpenCodeSessionReference>(),
                Array.Empty<OpenCodeExternalTargetViewItem>(),
                Array.Empty<OpenCodeDiagnosticViewItem>(),
                OpenCodeMessageActionAvailability.None,
                summaryPart.FullSummary,
                null,
                false,
                null);
        }

        if (IsSyntheticCompactionEventMessage(message))
        {
            var eventPart = message.Parts.OfType<OpenCodeCompactionEventMessagePart>().First();
            var compactionEvent = new OpenCodeCompactionEventViewItem(
                $"v1:compaction-event|message:{message.Id}",
                eventPart.Messages,
                nestedMessages => CreateNestedMessageViewItems(nestedMessages, options, getMarkdownParseResult, restoreToolExpansionOverride, restoreTranscriptDetailExpansionOverride, suppressEmptySummaryNotices: true));
            restoreTranscriptDetailExpansionOverride(compactionEvent);
            return new OpenCodeMessageRenderState(
                fingerprint,
                nameof(OpenCodeMessageRole.Assistant),
                string.Empty,
                false,
                Array.Empty<string>(),
                Array.Empty<OpenCodeTextBlockViewItem>(),
                [OpenCodeTranscriptBlockViewItem.CreateCompactionEvent(message.Id, compactionEvent)],
                Array.Empty<string>(),
                Array.Empty<OpenCodeToolDetailViewItem>(),
                Array.Empty<OpenCodeCompactionMarkerViewItem>(),
                Array.Empty<OpenCodeSessionReference>(),
                Array.Empty<OpenCodeExternalTargetViewItem>(),
                Array.Empty<OpenCodeDiagnosticViewItem>(),
                OpenCodeMessageActionAvailability.None,
                "Compaction",
                null,
                false,
                null);
        }

        if (IsSyntheticOriginalPromptMessage(message))
        {
            var promptPart = message.Parts.OfType<OpenCodeOriginalPromptMessagePart>().First();
            var originalPrompt = new OpenCodeOriginalPromptViewItem(message.Id, promptPart.SourceMessageId, promptPart.Text);
            var originalPromptTimestamp = message.CreatedAt.LocalDateTime.ToString("g", CultureInfo.CurrentCulture);
            return new OpenCodeMessageRenderState(
                fingerprint,
                nameof(OpenCodeMessageRole.User),
                originalPromptTimestamp,
                false,
                [promptPart.Text],
                Array.Empty<OpenCodeTextBlockViewItem>(),
                [OpenCodeTranscriptBlockViewItem.CreateOriginalPrompt(message.Id, originalPrompt).WithMessageActionClusterHost()],
                Array.Empty<string>(),
                Array.Empty<OpenCodeToolDetailViewItem>(),
                Array.Empty<OpenCodeCompactionMarkerViewItem>(),
                Array.Empty<OpenCodeSessionReference>(),
                Array.Empty<OpenCodeExternalTargetViewItem>(),
                CreateDiagnosticItems(message, options.ShowDiagnostics, originalPromptTimestamp),
                OpenCodeMessageActionAvailability.Copy,
                promptPart.Text,
                null,
                false,
                null);
        }

        var textSegments = message.Parts
            .OfType<OpenCodeTextMessagePart>()
            .Select(part => part.Text)
            .Where(static text => !string.IsNullOrWhiteSpace(text))
            .ToArray();
        var textBlocks = new List<OpenCodeTextBlockViewItem>();
        var reasoningSegments = new List<string>();
        var toolSegments = new List<OpenCodeToolDetailViewItem>();
        var compactionSegments = new List<OpenCodeCompactionMarkerViewItem>();
        var childSessions = new List<OpenCodeSessionReference>();
        var files = new List<OpenCodeExternalTargetViewItem>();
        var blocks = new List<OpenCodeTranscriptBlockViewItem>();
        var pendingTextParts = new List<OpenCodeTextMessagePart>();
        var textBlockOrdinal = 0;
        var reasoningOrdinal = 0;
        var toolOrdinal = 0;
        var compactionOrdinal = 0;
        var fileOrdinal = 0;
        var generatedContextOrdinal = 0;

        void FlushPendingTextParts()
        {
            if (pendingTextParts.Count == 0)
            {
                return;
            }

            var formattedAsMarkdown = options.ShowMarkdown && pendingTextParts.Any(part => part.Format == OpenCodeTextFormat.Markdown);
            var text = string.Join(Environment.NewLine, pendingTextParts.Select(part => part.Text).Where(static value => !string.IsNullOrWhiteSpace(value)));
            pendingTextParts.Clear();
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            var rendered = formattedAsMarkdown
                ? getMarkdownParseResult(text).Bind(message.Id)
                : [OpenCodeTextBlockViewItem.CreateParagraph(message.Id, text)];
            textBlocks.AddRange(rendered);
            blocks.Add(OpenCodeTranscriptBlockViewItem.CreateText(message.Id, textBlockOrdinal++, rendered, text));
        }

        foreach (var part in message.Parts)
        {
            switch (part)
            {
                case OpenCodeTextMessagePart textPart when !string.IsNullOrWhiteSpace(textPart.Text):
                    if (ShouldCollapseGeneratedContext(textPart))
                    {
                        FlushPendingTextParts();
                        var generatedContext = CreateGeneratedContext(message.Id, generatedContextOrdinal, textPart);
                        restoreTranscriptDetailExpansionOverride(generatedContext);
                        blocks.Add(OpenCodeTranscriptBlockViewItem.CreateGeneratedContext(message.Id, generatedContextOrdinal++, generatedContext));
                        break;
                    }

                    if (pendingTextParts.Count > 0 && pendingTextParts[^1].Format != textPart.Format)
                    {
                        FlushPendingTextParts();
                    }

                    pendingTextParts.Add(textPart);
                    break;
                case OpenCodeReasoningMessagePart reasoningPart when options.ShowReasoning && !string.IsNullOrWhiteSpace(reasoningPart.Text):
                    FlushPendingTextParts();
                    reasoningSegments.Add(reasoningPart.Text);
                    var reasoning = new OpenCodeReasoningViewItem(message.Id, reasoningOrdinal, reasoningPart.Text);
                    restoreTranscriptDetailExpansionOverride(reasoning);
                    blocks.Add(OpenCodeTranscriptBlockViewItem.CreateReasoning(message.Id, reasoningOrdinal++, reasoning));
                    break;
                case OpenCodeToolMessagePart toolPart:
                    FlushPendingTextParts();
                    var tool = OpenCodeToolDetailViewItem.Create(toolPart, message.Id, toolOrdinal++);
                    restoreToolExpansionOverride(tool);
                    toolSegments.Add(tool);
                    blocks.Add(OpenCodeTranscriptBlockViewItem.CreateTool(message.Id, tool));
                    break;
                case OpenCodeCompactionMessagePart compactionPart when options.ShowCompactionMarkers:
                    FlushPendingTextParts();
                    var compaction = CreateCompactionMarker(message.Id, compactionPart, compactionOrdinal++, options.ShowCompactionRecall);
                    compactionSegments.Add(compaction);
                    blocks.Add(OpenCodeTranscriptBlockViewItem.CreateCompaction(message.Id, compactionOrdinal - 1, compaction));
                    break;
                case OpenCodeChildSessionMessagePart childPart:
                    FlushPendingTextParts();
                    childSessions.Add(childPart.Reference);
                    blocks.Add(OpenCodeTranscriptBlockViewItem.CreateChildSession(message.Id, childPart.Reference));
                    break;
                case OpenCodeFileMessagePart filePart:
                    FlushPendingTextParts();
                    var file = new OpenCodeExternalTargetViewItem(
                        message.Id,
                        filePart.Target,
                        string.IsNullOrWhiteSpace(filePart.FileName) ? filePart.Target : filePart.FileName,
                        OpenCodeExternalOpenKind.File,
                        "FilePart",
                        string.IsNullOrWhiteSpace(filePart.FileName) ? filePart.Target : filePart.FileName);
                    files.Add(file);
                    blocks.Add(OpenCodeTranscriptBlockViewItem.CreateFile(message.Id, fileOrdinal++, file));
                    break;
            }
        }

        FlushPendingTextParts();

        if (blocks.Count == 0 && message.Role == OpenCodeMessageRole.Assistant && !suppressEmptyAssistantNotice)
        {
            blocks.Add(OpenCodeTranscriptBlockViewItem.CreateProtocolNotice(message.Id, EmptyProtocolAssistantNoticeText));
        }

        var toolSegmentArray = toolSegments.ToArray();

        var primaryExternalTarget = ResolvePrimaryExternalTarget(textBlocks, files);
        var actions = options.ShowMessageActions ? message.AvailableActions : OpenCodeMessageActionAvailability.None;
        var displayRole = ResolveDisplayRole(message.Role, textBlocks.Count, reasoningSegments.Count, toolSegments.Count, compactionSegments.Count, childSessions.Count, files.Count);
        var renderBlocks = AttachMessageActionHosts(blocks, actions);
        var timestamp = message.CreatedAt.LocalDateTime.ToString("g", CultureInfo.CurrentCulture);
        var diagnosticItems = CreateDiagnosticItems(message, options.ShowDiagnostics, timestamp);

        return new OpenCodeMessageRenderState(
            fingerprint,
            displayRole,
            timestamp,
            true,
            textSegments,
            textBlocks.ToArray(),
            renderBlocks,
            reasoningSegments.ToArray(),
            toolSegmentArray,
            compactionSegments.ToArray(),
            childSessions.ToArray(),
            files.ToArray(),
            diagnosticItems,
            actions,
            string.Join(Environment.NewLine, textSegments.Concat(reasoningSegments)),
            primaryExternalTarget,
            message.Metadata.IsSummaryMessage,
            CreateTurnFooterText(message, options));
    }

    private static IReadOnlyList<OpenCodeDiagnosticViewItem> CreateDiagnosticItems(OpenCodeMessage message, bool showDiagnostics, string timestamp)
    {
        if (!showDiagnostics)
        {
            return Array.Empty<OpenCodeDiagnosticViewItem>();
        }

        var runtimeDiagnostics = message.Diagnostics.Select(OpenCodeDiagnosticViewItem.Create).ToArray();
        if (string.IsNullOrWhiteSpace(timestamp))
        {
            return runtimeDiagnostics;
        }

        var diagnosticItems = new OpenCodeDiagnosticViewItem[runtimeDiagnostics.Length + 1];
        diagnosticItems[0] = new OpenCodeDiagnosticViewItem("Timestamp", timestamp);
        Array.Copy(runtimeDiagnostics, 0, diagnosticItems, 1, runtimeDiagnostics.Length);
        return diagnosticItems;
    }

    private static string? CreateTurnFooterText(OpenCodeMessage message, OpenCodeMessageRenderOptions options)
    {
        if (!ShouldShowTurnFooter(message, options))
        {
            return null;
        }

        var agent = string.IsNullOrWhiteSpace(message.Metadata.Agent) ? null : message.Metadata.Agent.Trim();
        var model = OpenCodeModelDisplayFormatter.FormatConnectorModelVariant(message.Metadata.Model);
        return (agent, model) switch
        {
            (not null, not null) => $"{agent} - {model}",
            (not null, null) => agent,
            (null, not null) => model,
            _ => null,
        };
    }

    private static bool ShouldShowTurnFooter(OpenCodeMessage message, OpenCodeMessageRenderOptions options)
    {
        if (message.Role != OpenCodeMessageRole.Assistant
            || message.Metadata.IsSummaryMessage
            || (string.IsNullOrWhiteSpace(message.Metadata.Agent) && message.Metadata.Model is null))
        {
            return false;
        }

        return IsAcceptedTerminalFinish(message.Metadata.FinishReason)
               || options.CompleteFinalOutputMessageIds.Contains(message.Id);
    }

    private static bool IsAcceptedTerminalFinish(string? finishReason)
    {
        if (string.IsNullOrWhiteSpace(finishReason))
        {
            return false;
        }

        var normalized = finishReason.Trim().Replace('_', '-').ToLowerInvariant();
        return normalized is not "tool-calls" and not "tool-call" and not "unknown";
    }

    private static bool ShouldCollapseGeneratedContext(OpenCodeTextMessagePart part)
    {
        return part.Text.Length >= LargeGeneratedContextCollapseThreshold
               && part.Metadata.TryGetValue("source", out var source)
               && string.Equals(source, HostVisibleContextMetadataSource, StringComparison.Ordinal);
    }

    private static OpenCodeGeneratedContextViewItem CreateGeneratedContext(string messageId, int ordinal, OpenCodeTextMessagePart part)
    {
        var label = part.Metadata.TryGetValue("label", out var metadataLabel) && !string.IsNullOrWhiteSpace(metadataLabel)
            ? metadataLabel.Trim()
            : "Generated context";
        var preview = part.Text.Length <= GeneratedContextPreviewLength
            ? part.Text
            : part.Text[..GeneratedContextPreviewLength] + "...";
        return new OpenCodeGeneratedContextViewItem(
            $"v1:generated-context|message:{messageId}|part:{ordinal.ToString(CultureInfo.InvariantCulture)}",
            messageId,
            label,
            part.Text,
            preview,
            Encoding.UTF8.GetByteCount(part.Text));
    }

    private static IReadOnlyList<OpenCodeTranscriptBlockViewItem> AttachMessageActionHosts(
        IReadOnlyList<OpenCodeTranscriptBlockViewItem> blocks,
        OpenCodeMessageActionAvailability actions)
    {
        if (!actions.HasFlag(OpenCodeMessageActionAvailability.Copy)
            || blocks.Count == 0)
        {
            return blocks.ToArray();
        }

        var hostIndex = FindLastMessageActionHost(blocks, static block => block.IsText || block.IsOriginalPrompt);
        if (hostIndex < 0)
        {
            hostIndex = FindLastMessageActionHost(blocks, CanHostMessageActionCluster);
        }

        if (hostIndex < 0)
        {
            return blocks.ToArray();
        }

        var attached = new OpenCodeTranscriptBlockViewItem[blocks.Count];
        for (var index = 0; index < blocks.Count; index++)
        {
            var block = blocks[index];
            attached[index] = index == hostIndex ? block.WithMessageActionClusterHost() : block;
        }

        return attached;
    }

    private static bool CanHostMessageActionCluster(OpenCodeTranscriptBlockViewItem block)
    {
        return block.IsText
            || block.IsOriginalPrompt
            || block.IsGeneratedContext
            || block.IsReasoning
            || block.IsTool
            || block.IsChildSession
            || block.IsFile
            || block.IsCompaction
            || block.IsProtocolNotice;
    }

    private static int FindLastMessageActionHost(IReadOnlyList<OpenCodeTranscriptBlockViewItem> blocks, Func<OpenCodeTranscriptBlockViewItem, bool> predicate)
    {
        for (var index = blocks.Count - 1; index >= 0; index--)
        {
            if (predicate(blocks[index]))
            {
                return index;
            }
        }

        return -1;
    }

    private static OpenCodeMessageViewItem CreateNestedMessageViewItem(
        OpenCodeMessage message,
        OpenCodeMessageRenderOptions options,
        Func<string, OpenCodeMarkdownParseResult> getMarkdownParseResult,
        Action<OpenCodeToolDetailViewItem> restoreToolExpansionOverride,
        Action<IOpenCodeExpandableTranscriptDetail> restoreTranscriptDetailExpansionOverride,
        bool suppressEmptySummaryNotices = false)
    {
        var suppressEmptyAssistantNotice = suppressEmptySummaryNotices && message.Metadata.IsSummaryMessage;
        var renderState = Create(
            message,
            options,
            ComputeFingerprint(message, options, suppressEmptyAssistantNotice),
            suppressEmptyAssistantNotice,
            getMarkdownParseResult,
            restoreToolExpansionOverride,
            restoreTranscriptDetailExpansionOverride);
        var viewItem = new OpenCodeMessageViewItem(message.Id);
        viewItem.Apply(renderState);
        return viewItem;
    }

    private static IReadOnlyList<OpenCodeMessageViewItem> CreateNestedMessageViewItems(
        IReadOnlyList<OpenCodeMessage> messages,
        OpenCodeMessageRenderOptions options,
        Func<string, OpenCodeMarkdownParseResult> getMarkdownParseResult,
        Action<OpenCodeToolDetailViewItem> restoreToolExpansionOverride,
        Action<IOpenCodeExpandableTranscriptDetail> restoreTranscriptDetailExpansionOverride,
        bool suppressEmptySummaryNotices = false)
    {
        return messages
            .Select(message => CreateNestedMessageViewItem(
                message,
                options,
                getMarkdownParseResult,
                restoreToolExpansionOverride,
                restoreTranscriptDetailExpansionOverride,
                suppressEmptySummaryNotices))
            .ToArray();
    }

    private static string ResolveDisplayRole(
        OpenCodeMessageRole role,
        int textBlockCount,
        int reasoningCount,
        int toolCount,
        int compactionCount,
        int childSessionCount,
        int fileCount)
    {
        _ = textBlockCount;
        _ = reasoningCount;
        _ = toolCount;
        _ = compactionCount;
        _ = childSessionCount;
        _ = fileCount;
        return role.ToString();
    }

    public static int ComputeFingerprint(OpenCodeMessage message, OpenCodeMessageRenderOptions options, bool suppressEmptyAssistantNotice)
    {
        var hash = new HashCode();
        hash.Add(message.Id, StringComparer.Ordinal);
        hash.Add(suppressEmptyAssistantNotice);
        hash.Add(IsSyntheticWorkingMessage(message));
        hash.Add(IsSyntheticCompactionSummaryMessage(message));
        hash.Add(IsSyntheticCompactionEventMessage(message));
        hash.Add(IsSyntheticOriginalPromptMessage(message));
        hash.Add((int)message.Role);
        hash.Add(message.CreatedAt.UtcTicks);
        hash.Add(message.Metadata.IsSummaryMessage);
        hash.Add(message.Metadata.Agent, StringComparer.Ordinal);
        hash.Add(message.Metadata.FinishReason, StringComparer.Ordinal);
        hash.Add(message.Metadata.Model?.ProviderId, StringComparer.Ordinal);
        hash.Add(message.Metadata.Model?.ModelId, StringComparer.Ordinal);
        hash.Add(message.Metadata.Model?.Variant, StringComparer.Ordinal);
        hash.Add(options.CompleteFinalOutputMessageIds.Contains(message.Id));
        hash.Add(CultureInfo.CurrentCulture.Name, StringComparer.Ordinal);
        hash.Add(options.ShowMarkdown);
        hash.Add(options.ShowReasoning);
        hash.Add(options.ShowCompactionMarkers);
        hash.Add(options.ShowCompactionRecall);
        hash.Add(options.ShowDiagnostics);
        hash.Add(options.ShowMessageActions);

        foreach (var part in message.Parts)
        {
            switch (part)
            {
                case OpenCodeTextMessagePart text:
                    hash.Add(1);
                    hash.Add(text.Text, StringComparer.Ordinal);
                    hash.Add((int)text.Format);
                    hash.Add(text.IsSynthetic);
                    foreach (var detail in text.Metadata.OrderBy(detail => detail.Key, StringComparer.Ordinal))
                    {
                        hash.Add(detail.Key, StringComparer.Ordinal);
                        hash.Add(detail.Value, StringComparer.Ordinal);
                    }
                    break;
                case OpenCodeReasoningMessagePart reasoning when options.ShowReasoning:
                    hash.Add(2);
                    hash.Add(reasoning.Text, StringComparer.Ordinal);
                    hash.Add((int)reasoning.Format);
                    break;
                case OpenCodeCompactionMessagePart compaction when options.ShowCompactionMarkers:
                    hash.Add(3);
                    hash.Add(compaction.IsAutomatic);
                    hash.Add(compaction.IsOverflow);
                    hash.Add(compaction.MarkerId, StringComparer.Ordinal);
                    hash.Add(compaction.TailStartMessageId, StringComparer.Ordinal);
                    break;
                case OpenCodeFileMessagePart file:
                    hash.Add(4);
                    hash.Add(file.Target, StringComparer.Ordinal);
                    hash.Add(file.FileName, StringComparer.Ordinal);
                    break;
                case OpenCodeToolMessagePart tool:
                    hash.Add(5);
                    hash.Add(tool.CallId, StringComparer.Ordinal);
                    hash.Add(tool.ToolName, StringComparer.Ordinal);
                    hash.Add((int)tool.Status);
                    hash.Add(tool.Title, StringComparer.Ordinal);
                    hash.Add(tool.Summary, StringComparer.Ordinal);
                    hash.Add(tool.ErrorText, StringComparer.Ordinal);
                    hash.Add(tool.Input, StringComparer.Ordinal);
                    foreach (var detail in tool.Details.OrderBy(detail => detail.Key, StringComparer.Ordinal))
                    {
                        hash.Add(detail.Key, StringComparer.Ordinal);
                        hash.Add(detail.Value, StringComparer.Ordinal);
                    }
                    break;
                case OpenCodeChildSessionMessagePart child:
                    hash.Add(6);
                    hash.Add(child.Reference.SessionId, StringComparer.Ordinal);
                    hash.Add(child.Reference.ParentSessionId, StringComparer.Ordinal);
                    hash.Add(child.Reference.Title, StringComparer.Ordinal);
                    hash.Add(child.Reference.Description, StringComparer.Ordinal);
                    hash.Add(child.Reference.SourceMessageId, StringComparer.Ordinal);
                    hash.Add(child.Reference.SourceToolCallId, StringComparer.Ordinal);
                    break;
                case OpenCodeWorkingSpanMessagePart working:
                    hash.Add(7);
                    foreach (var hiddenMessage in working.Messages)
                    {
                        hash.Add(ComputeFingerprint(hiddenMessage, options, suppressEmptyAssistantNotice: false));
                    }

                    break;
                case OpenCodeCompactionSummaryMessagePart summary:
                    hash.Add(8);
                    hash.Add(summary.SummaryPreview, StringComparer.Ordinal);
                    hash.Add(summary.FullSummary, StringComparer.Ordinal);
                    hash.Add(summary.RecallMarkerId, StringComparer.Ordinal);
                    hash.Add(summary.RecallTailStartMessageId, StringComparer.Ordinal);
                    hash.Add(summary.SourceMessageId, StringComparer.Ordinal);
                    foreach (var compactedMessage in summary.Messages)
                    {
                        hash.Add(ComputeFingerprint(compactedMessage, options, suppressEmptyAssistantNotice: false));
                    }

                    break;
                case OpenCodeCompactionEventMessagePart compactionEvent:
                    hash.Add(9);
                    foreach (var eventMessage in compactionEvent.Messages)
                    {
                        hash.Add(ComputeFingerprint(eventMessage, options, suppressEmptyAssistantNotice: false));
                    }

                    break;
                case OpenCodeOriginalPromptMessagePart originalPrompt:
                    hash.Add(10);
                    hash.Add(originalPrompt.SourceMessageId, StringComparer.Ordinal);
                    hash.Add(originalPrompt.Text, StringComparer.Ordinal);
                    hash.Add(originalPrompt.IsDisplayOnlyFallback);
                    break;
            }
        }

        if (options.ShowDiagnostics)
        {
            foreach (var diagnostic in message.Diagnostics)
            {
                hash.Add(diagnostic.Key, StringComparer.Ordinal);
                hash.Add(diagnostic.Value, StringComparer.Ordinal);
            }
        }

        hash.Add(options.ShowMessageActions ? (int)message.AvailableActions : 0);
        return hash.ToHashCode();
    }

    private static bool IsSyntheticWorkingMessage(OpenCodeMessage message)
    {
        return message.Id.StartsWith(SyntheticWorkingMessagePrefix, StringComparison.Ordinal);
    }

    private static bool IsSyntheticCompactionSummaryMessage(OpenCodeMessage message)
    {
        return message.Id.StartsWith(SyntheticCompactionSummaryMessagePrefix, StringComparison.Ordinal);
    }

    private static bool IsSyntheticCompactionEventMessage(OpenCodeMessage message)
    {
        return message.Id.StartsWith(SyntheticCompactionEventMessagePrefix, StringComparison.Ordinal);
    }

    private static bool IsSyntheticOriginalPromptMessage(OpenCodeMessage message)
    {
        return message.Id.StartsWith(SyntheticOriginalPromptMessagePrefix, StringComparison.Ordinal);
    }

    private static OpenCodeCompactionMarkerViewItem CreateCompactionMarker(
        string messageId,
        OpenCodeCompactionMessagePart part,
        int ordinal,
        bool canRecall)
    {
        var text = part.IsOverflow
            ? "Compacted - context overflow"
            : "Compacted - earlier transcript content summarized";
        var markerId = string.IsNullOrWhiteSpace(part.MarkerId)
            ? $"{messageId}:compaction:{ordinal.ToString(CultureInfo.InvariantCulture)}"
            : part.MarkerId.Trim();
        var reference = canRecall
            ? new OpenCodeCompactionRangeReference(markerId, part.TailStartMessageId, messageId)
            : null;
        return new OpenCodeCompactionMarkerViewItem(text, reference);
    }

    private static OpenCodeExternalTargetViewItem? ResolvePrimaryExternalTarget(
        IReadOnlyList<OpenCodeTextBlockViewItem> textBlocks,
        IReadOnlyList<OpenCodeExternalTargetViewItem> files)
    {
        var targets = textBlocks
            .SelectMany(block => block.Links)
            .Concat(files)
            .DistinctBy(target => (target.Kind, target.Target, target.DisplayName), EqualityComparer<(OpenCodeExternalOpenKind, string, string)>.Default)
            .ToArray();

        return targets.Length == 1 ? targets[0] : null;
    }
}

internal static class OpenCodeMarkdownRenderer
{
    private static readonly Regex HeadingPattern = new(@"^\s*(#{1,6})\s+(.*)$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex ListPattern = new(@"^\s*((?:[-+*])|(?:\d+\.))\s+(.*)$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex QuotePattern = new(@"^\s*>\s?(.*)$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex FencePattern = new(@"^\s*(`{3,}|~{3,})(.*)$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex ImagePattern = new("""!\[(?<label>[^\]]*)\]\((?<target>[^)\s]+)(?:\s+"[^"]*")?\)""", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex LinkPattern = new("""\[(?<label>[^\]]+)\]\((?<target>[^)\s]+)(?:\s+"[^"]*")?\)""", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex BareUrlPattern = new(@"(?<target>https?://[^\s<>()]+)", RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly Regex InlineCodePattern = new(@"`(?<value>[^`]+)`", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex StrongPattern = new(@"\*\*(?<value>.+?)\*\*|__(?<value>.+?)__", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex EmphasisPattern = new(@"\*(?<value>[^*\n]+)\*|_(?<value>[^_\n]+)_", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex StrikePattern = new(@"~~(?<value>.+?)~~", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static OpenCodeMarkdownParseResult Render(string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return new OpenCodeMarkdownParseResult(Array.Empty<OpenCodeMarkdownBlockSpec>());
        }

        var normalized = markdown.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var blocks = new List<OpenCodeMarkdownBlockSpec>();
        var paragraphLines = new List<string>();
        var codeLines = new List<string>();
        string? fenceMarker = null;
        string? fenceLanguage = null;

        void FlushParagraph()
        {
            if (paragraphLines.Count == 0)
            {
                return;
            }

            var paragraphText = string.Join(Environment.NewLine, paragraphLines).Trim();
            paragraphLines.Clear();
            if (string.IsNullOrWhiteSpace(paragraphText))
            {
                return;
            }

            var (text, links) = ParseInlineText(paragraphText);
            if (!string.IsNullOrWhiteSpace(text) || links.Count > 0)
            {
                blocks.Add(OpenCodeMarkdownBlockSpec.CreateParagraph(text, links));
            }
        }

        void FlushCodeBlock()
        {
            var code = string.Join(Environment.NewLine, codeLines);
            codeLines.Clear();
            blocks.Add(OpenCodeMarkdownBlockSpec.CreateCodeBlock(code, fenceLanguage, OpenCodeSyntaxHighlighter.Highlight(code, fenceLanguage)));
            fenceLanguage = null;
        }

        foreach (var line in normalized.Split('\n'))
        {
            if (fenceMarker is not null)
            {
                if (IsFenceClose(line, fenceMarker))
                {
                    FlushCodeBlock();
                    fenceMarker = null;
                    continue;
                }

                codeLines.Add(line);
                continue;
            }

            if (TryParseFenceStart(line, out var marker, out var language))
            {
                FlushParagraph();
                fenceMarker = marker;
                fenceLanguage = language;
                continue;
            }

            if (string.IsNullOrWhiteSpace(line))
            {
                FlushParagraph();
                continue;
            }

            if (TryParseHeading(line, out var headingLevel, out var headingText))
            {
                FlushParagraph();
                var (text, links) = ParseInlineText(headingText);
                blocks.Add(OpenCodeMarkdownBlockSpec.CreateHeading(text, headingLevel, links));
                continue;
            }

            if (IsHorizontalRule(line))
            {
                FlushParagraph();
                blocks.Add(OpenCodeMarkdownBlockSpec.CreateHorizontalRule());
                continue;
            }

            if (TryParseQuote(line, out var quoteText))
            {
                FlushParagraph();
                var (text, links) = ParseInlineText(quoteText);
                blocks.Add(OpenCodeMarkdownBlockSpec.CreateQuote(text, links));
                continue;
            }

            if (TryParseListItem(line, out var prefix, out var listText))
            {
                FlushParagraph();
                var (text, links) = ParseInlineText(listText);
                blocks.Add(OpenCodeMarkdownBlockSpec.CreateListItem(prefix, text, links));
                continue;
            }

            paragraphLines.Add(line);
        }

        if (fenceMarker is not null)
        {
            FlushCodeBlock();
        }

        FlushParagraph();
        return new OpenCodeMarkdownParseResult(blocks);
    }

    private static (string Text, IReadOnlyList<OpenCodeExternalTargetSpec> Links) ParseInlineText(string text)
    {
        var links = new List<OpenCodeExternalTargetSpec>();
        var seenTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        text = ImagePattern.Replace(text, match =>
        {
            var label = match.Groups["label"].Value;
            return string.IsNullOrWhiteSpace(label) ? "Image" : $"Image: {label}";
        });

        text = LinkPattern.Replace(text, match =>
        {
            var label = match.Groups["label"].Value.Trim();
            var target = match.Groups["target"].Value.Trim();
            if (seenTargets.Add(target))
            {
                links.Add(new OpenCodeExternalTargetSpec(
                    string.IsNullOrWhiteSpace(label) ? target : label,
                    target,
                    InferOpenKind(target)));
            }

            return string.IsNullOrWhiteSpace(label) ? target : label;
        });

        foreach (Match match in BareUrlPattern.Matches(text))
        {
            var target = match.Groups["target"].Value.Trim();
            if (seenTargets.Add(target))
            {
                links.Add(new OpenCodeExternalTargetSpec(target, target, OpenCodeExternalOpenKind.Url));
            }
        }

        text = InlineCodePattern.Replace(text, match => match.Groups["value"].Value);
        text = StrongPattern.Replace(text, match => match.Groups["value"].Value);
        text = EmphasisPattern.Replace(text, match => match.Groups["value"].Value);
        text = StrikePattern.Replace(text, match => match.Groups["value"].Value);
        return (text.Trim(), links);
    }

    private static bool TryParseFenceStart(string line, out string marker, out string? language)
    {
        var match = FencePattern.Match(line);
        if (!match.Success)
        {
            marker = string.Empty;
            language = null;
            return false;
        }

        marker = match.Groups[1].Value;
        var info = match.Groups[2].Value.Trim();
        language = string.IsNullOrWhiteSpace(info)
            ? null
            : info.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
        return true;
    }

    private static bool IsFenceClose(string line, string marker)
    {
        var trimmed = line.Trim();
        if (trimmed.Length < marker.Length || trimmed[0] != marker[0])
        {
            return false;
        }

        return trimmed.All(character => character == marker[0]);
    }

    private static bool TryParseHeading(string line, out int level, out string text)
    {
        var match = HeadingPattern.Match(line);
        if (!match.Success)
        {
            level = 0;
            text = string.Empty;
            return false;
        }

        level = match.Groups[1].Value.Length;
        text = match.Groups[2].Value.Trim();
        return true;
    }

    private static bool TryParseListItem(string line, out string prefix, out string text)
    {
        var match = ListPattern.Match(line);
        if (!match.Success)
        {
            prefix = string.Empty;
            text = string.Empty;
            return false;
        }

        prefix = match.Groups[1].Value.EndsWith(".", StringComparison.Ordinal) ? match.Groups[1].Value : "•";
        text = match.Groups[2].Value.Trim();
        return true;
    }

    private static bool TryParseQuote(string line, out string text)
    {
        var match = QuotePattern.Match(line);
        if (!match.Success)
        {
            text = string.Empty;
            return false;
        }

        text = match.Groups[1].Value.Trim();
        return true;
    }

    private static bool IsHorizontalRule(string line)
    {
        var trimmed = line.Trim().Replace(" ", string.Empty, StringComparison.Ordinal);
        if (trimmed.Length < 3)
        {
            return false;
        }

        var marker = trimmed[0];
        return (marker == '-' || marker == '*' || marker == '_') && trimmed.All(character => character == marker);
    }

    private static OpenCodeExternalOpenKind InferOpenKind(string target)
    {
        return Uri.TryCreate(target, UriKind.Absolute, out var uri)
               && (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            ? OpenCodeExternalOpenKind.Url
            : OpenCodeExternalOpenKind.File;
    }
}

internal static class OpenCodeSyntaxHighlighter
{
    private static readonly Regex CStyleTokenPattern = new("""(?<comment>//.*$)|(?<string>@?"(?:""|[^"])*"|'(?:\\.|[^'])*')|(?<number>\b\d+(?:\.\d+)?\b)|(?<type>\b(?:string|int|bool|void|Task|var|object|decimal|double|float|long|short)\b)|(?<keyword>\b(?:using|namespace|class|record|enum|public|private|internal|protected|static|async|await|return|new|if|else|switch|case|break|continue|for|foreach|while|do|true|false|null|sealed)\b)|(?<operator>[{}()\[\].,;:+\-*/=<>!|&%]+)""", RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.Multiline);
    private static readonly Regex JsonTokenPattern = new("""(?<property>"(?:\\.|[^"])*"\s*:)|(?<string>"(?:\\.|[^"])*")|(?<number>\b\d+(?:\.\d+)?\b)|(?<keyword>\b(?:true|false|null)\b)|(?<punctuation>[{}\[\],:])""", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex XmlTokenPattern = new("""(?<comment><!--.*?-->)|(?<tag></?[A-Za-z_:][-A-Za-z0-9_:.]*)|(?<attribute>[A-Za-z_:][-A-Za-z0-9_:.]*(?==))|(?<string>"(?:\\.|[^"])*"|'(?:\\.|[^'])*')|(?<punctuation>/?>)""", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex ShellTokenPattern = new("""(?<comment>#.*$)|(?<string>"(?:\\.|[^"])*"|'(?:\\.|[^'])*')|(?<attribute>\$[A-Za-z_][A-Za-z0-9_]*)|(?<number>\b\d+(?:\.\d+)?\b)|(?<keyword>\b(?:if|then|else|fi|for|do|done|case|esac|while|function|in)\b)|(?<operator>--?[A-Za-z][A-Za-z-]*|[(){}\[\];|&<>]+)""", RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.Multiline);

    public static IReadOnlyList<OpenCodeCodeLineSpec> Highlight(string code, string? language)
    {
        var normalized = code.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var lines = normalized.Split('\n');
        if (lines.Length == 0)
        {
            return new[]
            {
                new OpenCodeCodeLineSpec(new[]
                {
                    new OpenCodeCodeTokenSpec(" ", OpenCodeSyntaxTokenKind.Plain),
                }),
            };
        }

        var normalizedLanguage = NormalizeLanguage(language);
        return lines.Select(line => new OpenCodeCodeLineSpec(Tokenize(line, normalizedLanguage))).ToArray();
    }

    private static IReadOnlyList<OpenCodeCodeTokenSpec> Tokenize(string line, string language)
    {
        if (string.IsNullOrEmpty(line))
        {
            return new[]
            {
                new OpenCodeCodeTokenSpec(" ", OpenCodeSyntaxTokenKind.Plain),
            };
        }

        var pattern = language switch
        {
            "json" => JsonTokenPattern,
            "xml" => XmlTokenPattern,
            "shell" => ShellTokenPattern,
            _ => CStyleTokenPattern,
        };

        var tokens = new List<OpenCodeCodeTokenSpec>();
        var lastIndex = 0;
        foreach (Match match in pattern.Matches(line))
        {
            if (match.Index > lastIndex)
            {
                tokens.Add(new OpenCodeCodeTokenSpec(line[lastIndex..match.Index], OpenCodeSyntaxTokenKind.Plain));
            }

            tokens.Add(new OpenCodeCodeTokenSpec(match.Value, Classify(match)));
            lastIndex = match.Index + match.Length;
        }

        if (lastIndex < line.Length)
        {
            tokens.Add(new OpenCodeCodeTokenSpec(line[lastIndex..], OpenCodeSyntaxTokenKind.Plain));
        }

        return tokens.Count == 0
            ? new[] { new OpenCodeCodeTokenSpec(line, OpenCodeSyntaxTokenKind.Plain) }
            : tokens;
    }

    private static OpenCodeSyntaxTokenKind Classify(Match match)
    {
        if (match.Groups["comment"].Success)
        {
            return OpenCodeSyntaxTokenKind.Comment;
        }

        if (match.Groups["property"].Success || match.Groups["attribute"].Success)
        {
            return OpenCodeSyntaxTokenKind.Attribute;
        }

        if (match.Groups["tag"].Success)
        {
            return OpenCodeSyntaxTokenKind.Tag;
        }

        if (match.Groups["string"].Success)
        {
            return OpenCodeSyntaxTokenKind.String;
        }

        if (match.Groups["number"].Success)
        {
            return OpenCodeSyntaxTokenKind.Number;
        }

        if (match.Groups["type"].Success)
        {
            return OpenCodeSyntaxTokenKind.Type;
        }

        if (match.Groups["keyword"].Success)
        {
            return OpenCodeSyntaxTokenKind.Keyword;
        }

        if (match.Groups["operator"].Success)
        {
            return OpenCodeSyntaxTokenKind.Operator;
        }

        if (match.Groups["punctuation"].Success)
        {
            return OpenCodeSyntaxTokenKind.Punctuation;
        }

        return OpenCodeSyntaxTokenKind.Plain;
    }

    private static string NormalizeLanguage(string? language)
    {
        var normalized = language?.Trim().ToLowerInvariant();
        return normalized switch
        {
            "c#" or "cs" or "csharp" => "csharp",
            "js" or "jsx" or "ts" or "tsx" or "typescript" or "javascript" => "csharp",
            "jsonc" => "json",
            "bash" or "sh" or "zsh" or "pwsh" or "powershell" or "ps1" => "shell",
            "html" or "xml" or "svg" or "xaml" => "xml",
            _ => normalized ?? "csharp",
        };
    }
}

internal sealed class OpenCodeQuestionRequestViewItem
{
    private OpenCodeQuestionRequestViewItem(string requestId, IReadOnlyList<OpenCodeQuestionPromptViewItem> prompts)
    {
        RequestId = requestId;
        Prompts = prompts;
    }

    public string RequestId { get; }

    public IReadOnlyList<OpenCodeQuestionPromptViewItem> Prompts { get; }

    public string DisplayTitle => Prompts.FirstOrDefault()?.Header ?? "Question";

    public static OpenCodeQuestionRequestViewItem Create(OpenCodeQuestionRequest request)
    {
        return new OpenCodeQuestionRequestViewItem(
            request.RequestId,
            request.Questions.Select(OpenCodeQuestionPromptViewItem.Create).ToArray());
    }

    public OpenCodeQuestionResponse BuildResponse()
    {
        return new OpenCodeQuestionResponse(
            RequestId,
            Prompts.Select(prompt => (IReadOnlyList<string>)prompt.BuildAnswer().ToArray()).ToArray());
    }
}

internal sealed class OpenCodeDecisionReviewItem
{
    private OpenCodeDecisionReviewItem(string requestId, string kind, string summary, string detail, string status, bool isPending)
    {
        RequestId = requestId;
        Kind = kind;
        Summary = summary;
        Detail = detail;
        Status = status;
        IsPending = isPending;
    }

    public string RequestId { get; }

    public string Kind { get; }

    public string Summary { get; }

    public string Detail { get; }

    public string Status { get; }

    public bool IsPending { get; }

    public string AutomationName => $"{Status} {Kind} decision";

    public static OpenCodeDecisionReviewItem ForPendingApproval(string requestId, string permission, string patterns)
    {
        return new OpenCodeDecisionReviewItem(requestId, "Approval", permission, patterns, "Pending", true);
    }

    public static OpenCodeDecisionReviewItem ForPendingQuestion(string requestId, string title)
    {
        return new OpenCodeDecisionReviewItem(requestId, "Question", title, "Waiting for operator input", "Pending", true);
    }

    public static OpenCodeDecisionReviewItem ForApprovalResult(string requestId, OpenCodeApprovalReply reply, string permission)
    {
        var status = reply switch
        {
            OpenCodeApprovalReply.Once => "Allowed once",
            OpenCodeApprovalReply.Always => "Always allowed",
            OpenCodeApprovalReply.Reject => "Rejected",
            _ => reply.ToString(),
        };
        return new OpenCodeDecisionReviewItem(requestId, "Approval", permission, "Current session only", status, false);
    }

    public static OpenCodeDecisionReviewItem ForQuestionResult(string requestId, string summary, bool dismissed)
    {
        return new OpenCodeDecisionReviewItem(requestId, "Question", summary, "Current session only", dismissed ? "Dismissed" : "Answered", false);
    }
}

internal sealed class OpenCodeQuestionPromptViewItem : INotifyPropertyChanged
{
    private OpenCodeQuestionOptionViewItem? _selectedSingleOption;
    private string? _customAnswer;

    private OpenCodeQuestionPromptViewItem(
        string header,
        string question,
        bool allowsMultiple,
        bool allowsCustomAnswer,
        IReadOnlyList<OpenCodeQuestionOptionViewItem> options)
    {
        Header = header;
        Question = question;
        AllowsMultiple = allowsMultiple;
        AllowsCustomAnswer = allowsCustomAnswer;
        Options = options;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Header { get; }

    public string Question { get; }

    public bool AllowsMultiple { get; }

    public bool AllowsCustomAnswer { get; }

    public IReadOnlyList<OpenCodeQuestionOptionViewItem> Options { get; }

    public bool IsSingleChoice => !AllowsMultiple;

    public OpenCodeQuestionOptionViewItem? SelectedSingleOption
    {
        get => _selectedSingleOption;
        set
        {
            if (ReferenceEquals(_selectedSingleOption, value))
            {
                return;
            }

            _selectedSingleOption = value;
            foreach (var option in Options)
            {
                option.IsSelected = ReferenceEquals(option, value);
            }

            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedSingleOption)));
        }
    }

    public string? CustomAnswer
    {
        get => _customAnswer;
        set
        {
            if (string.Equals(_customAnswer, value, StringComparison.Ordinal))
            {
                return;
            }

            _customAnswer = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CustomAnswer)));
        }
    }

    public static OpenCodeQuestionPromptViewItem Create(OpenCodeQuestionPrompt prompt)
    {
        var options = prompt.Options.Select(option => new OpenCodeQuestionOptionViewItem(option.Label, option.Description)).ToArray();
        return new OpenCodeQuestionPromptViewItem(prompt.Header, prompt.Question, prompt.AllowsMultiple, prompt.AllowsCustomAnswer, options);
    }

    public IEnumerable<string> BuildAnswer()
    {
        foreach (var option in Options.Where(option => option.IsSelected))
        {
            yield return option.Label;
        }

        if (AllowsCustomAnswer && !string.IsNullOrWhiteSpace(CustomAnswer))
        {
            yield return CustomAnswer.Trim();
        }
    }
}

internal sealed class OpenCodeQuestionOptionViewItem : INotifyPropertyChanged
{
    private bool _isSelected;

    public OpenCodeQuestionOptionViewItem(string label, string description)
    {
        Label = label;
        Description = description;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Label { get; }

    public string Description { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
            {
                return;
            }

            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }
}
