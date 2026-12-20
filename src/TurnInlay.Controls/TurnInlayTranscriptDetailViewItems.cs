using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using TurnInlay.Core;

namespace TurnInlay.Controls;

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

internal interface ITurnInlayExpandableTranscriptDetail
{
    string ExpansionKey { get; }

    bool IsExpanded { get; }

    bool HasOperatorExpansionState { get; }

    bool PersistsExpansionState { get; }

    void RestoreExpansionState(bool isExpanded, bool hasOperatorExpansionState);

    void ResetVolatileState();
}

internal sealed class TurnInlayWorkingSpanViewItem : ViewModelBase, ITurnInlayExpandableTranscriptDetail
{
    private bool _isExpanded;
    private bool _hasOperatorExpansionState;
    private IReadOnlyList<TurnInlayMessageViewItem> _messages = [];
    private bool _isPreparing;

    public TurnInlayWorkingSpanViewItem(string expansionKey, IReadOnlyList<TurnInlayMessage> sources, string displayText = "Working")
    {
        ExpansionKey = expansionKey;
        Sources = sources;
        DisplayText = displayText;
    }

    public string DisplayText { get; }
    public string AutomationName => $"{DisplayText} transcript details, {(IsExpanded ? "expanded" : "collapsed")}";

    public string ExpansionKey { get; }

    internal IReadOnlyList<TurnInlayMessage> Sources { get; }
    internal IReadOnlyList<TurnInlayMessageViewItem> MaterializedMessages => _messages;

    public IReadOnlyList<TurnInlayMessageViewItem> Messages => IsExpanded ? _messages : [];

    public bool HasMessages => Sources.Count > 0;
    public bool IsPreparing => _isPreparing;
    public bool IsPrepared => !_isPreparing;

    public bool IsExpanded
    {
        get => _isExpanded;
        private set
        {
            if (SetField(ref _isExpanded, value))
            {
                OnPropertyChanged(nameof(ToggleGlyph));
                OnPropertyChanged(nameof(AutomationName));
                OnPropertyChanged(nameof(Messages));
            }
        }
    }

    public bool HasOperatorExpansionState => _hasOperatorExpansionState;

    public bool PersistsExpansionState => true;

    public string ToggleGlyph => IsExpanded ? "-" : "+";

    public void RestoreExpansionState(bool isExpanded, bool hasOperatorExpansionState)
    {
        _hasOperatorExpansionState = hasOperatorExpansionState;
        IsExpanded = isExpanded;
    }

    public void ResetVolatileState()
    {
        SetPreparedMessages([]);
        IsExpanded = false;
    }

    internal void SetPreparedMessages(IReadOnlyList<TurnInlayMessageViewItem> messages, bool preparing = false)
    {
        if (ReferenceEquals(_messages, messages) && _isPreparing == preparing) return;
        _messages = messages;
        _isPreparing = preparing;
        OnPropertyChanged(nameof(Messages));
        OnPropertyChanged(nameof(IsPreparing));
        OnPropertyChanged(nameof(IsPrepared));
    }
}

internal sealed class TurnInlayCompactionSummaryViewItem : ViewModelBase, ITurnInlayExpandableTranscriptDetail
{
    private bool _isExpanded;
    private bool _hasOperatorExpansionState;
    private IReadOnlyList<TurnInlayMessageViewItem> _messages = Array.Empty<TurnInlayMessageViewItem>();
    private TurnInlayCompactionRegionBodyStatus _recallStatus;
    private string? _recallErrorText;
    private readonly bool _canRecall;
    internal IReadOnlyList<string> SourceMessageIds { get; private set; } = [];

    public TurnInlayCompactionSummaryViewItem(
        string expansionKey,
        string summaryPreview,
        TurnInlayCompactionRegionDescriptor? descriptor,
        bool canRecall)
    {
        ExpansionKey = expansionKey;
        SummaryPreview = summaryPreview;
        Descriptor = descriptor;
        _canRecall = canRecall && descriptor is not null;
    }

    public string ExpansionKey { get; }

    public string SummaryPreview { get; }

    public TurnInlayCompactionRegionDescriptor? Descriptor { get; }


    public IReadOnlyList<TurnInlayMessageViewItem> Messages => IsExpanded ? _messages : Array.Empty<TurnInlayMessageViewItem>();

    public bool HasMessages => _messages.Count > 0;

    public bool CanRecall => _canRecall;

    public bool IsRecallLoading => _recallStatus == TurnInlayCompactionRegionBodyStatus.Loading;
    public bool IsPrepared => _recallStatus == TurnInlayCompactionRegionBodyStatus.Complete;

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

    public bool HasRecallError => !string.IsNullOrWhiteSpace(RecallErrorText);

    public string DisplayText => $"Compacted - {SummaryPreview}";

    public bool IsExpanded
    {
        get => _isExpanded;
        private set
        {
            if (SetField(ref _isExpanded, value))
            {
                OnPropertyChanged(nameof(ToggleGlyph));
                OnPropertyChanged(nameof(Messages));
                OnPropertyChanged(nameof(AutomationName));
            }
        }
    }

    public bool HasOperatorExpansionState => _hasOperatorExpansionState;

    public bool PersistsExpansionState => false;

    public string ToggleGlyph => IsExpanded ? "-" : "+";

    public string AutomationName => IsExpanded
        ? "Compaction summary details, expanded"
        : "Compaction summary details, collapsed";

    public string AutomationHelpText => "Press Enter or Space to toggle compacted transcript details.";

    internal void BeginPreparing()
    {
        _recallStatus = TurnInlayCompactionRegionBodyStatus.Loading;
        RecallErrorText = null;
        RaiseRecallStateChanged();
    }

    internal bool SetRecallState(TurnInlayCompactionRegionBody range, bool preparing = false)
    {
        if (!IsExpanded || Descriptor is null || range.Descriptor != Descriptor)
        {
            return false;
        }

        _recallStatus = preparing ? TurnInlayCompactionRegionBodyStatus.Loading : range.Status;
        RecallErrorText = range.Status == TurnInlayCompactionRegionBodyStatus.Error
            ? string.IsNullOrWhiteSpace(range.Error) ? "Compacted range recall is unavailable." : range.Error.Trim()
            : null;
        RaiseRecallStateChanged();
        return true;
    }

    internal void SetSourceMessageIds(IReadOnlyList<string> owners) => SourceMessageIds = owners;

    internal void SetPreparedMessages(IReadOnlyList<TurnInlayMessageViewItem> messages, IReadOnlyList<string> owners)
    {
        _messages = messages;
        SourceMessageIds = owners;
        _recallStatus = TurnInlayCompactionRegionBodyStatus.Complete;
        RaiseRecallStateChanged();
    }

    internal void SetStagedMessages(IReadOnlyList<TurnInlayMessageViewItem> messages)
    {
        if (ReferenceEquals(_messages, messages)) return;
        _messages = messages;
        RaiseRecallStateChanged();
    }

    public void RestoreExpansionState(bool isExpanded, bool hasOperatorExpansionState)
    {
        _hasOperatorExpansionState = hasOperatorExpansionState;
        IsExpanded = isExpanded;
    }

    public void ResetVolatileState()
    {
        _messages = Array.Empty<TurnInlayMessageViewItem>();
        SourceMessageIds = [];
        _recallStatus = TurnInlayCompactionRegionBodyStatus.None;
        RecallErrorText = null;
        RaiseRecallStateChanged();
    }

    private void RaiseRecallStateChanged()
    {
        OnPropertyChanged(nameof(Messages));
        OnPropertyChanged(nameof(HasMessages));
        OnPropertyChanged(nameof(IsRecallLoading));
        OnPropertyChanged(nameof(IsPrepared));
    }
}

internal sealed class TurnInlayReasoningViewItem : ViewModelBase, ITurnInlayExpandableTranscriptDetail
{
    private bool _isExpanded;
    private bool _hasOperatorExpansionState;

    public TurnInlayReasoningViewItem(string messageId, int ordinal, TurnInlayReasoningPresentation presentation, bool allowsGranularActions = true)
    {
        MessageId = messageId;
        SourceText = presentation.SourceText;
        Title = presentation.Title;
        BodyText = presentation.BodyText;
        StateText = presentation.StateText;
        DurationText = presentation.DurationText;
        HeaderText = presentation.HeaderText;
        ExpansionKey = TurnInlayTranscriptProjectionKeys.CreateReasoningExpansionKey(messageId, ordinal);
        CopyTarget = new TurnInlayToolCopyTargetViewItem(messageId, TurnInlayTranscriptProjectionKeys.CopyReasoningAction, presentation.SourceText);
        AllowsGranularActions = allowsGranularActions;
    }

    public string MessageId { get; }

    public string SourceText { get; }

    public string? Title { get; }

    public string BodyText { get; }

    public bool HasBody => !string.IsNullOrWhiteSpace(BodyText);

    public bool ShowBody => IsExpanded && HasBody;

    public string StateText { get; }

    public string? DurationText { get; }

    public string HeaderText { get; }

    public string ToolTipText => HeaderText;

    public string AutomationName => $"{HeaderText}, {(IsExpanded ? "expanded" : "collapsed")}";

    public string AutomationHelpText => IsExpanded
        ? "Press Enter or Space to hide reasoning details."
        : "Press Enter or Space to show reasoning details.";

    public double HeaderOpacity => IsExpanded ? 0.70 : 1;

    public string ExpansionKey { get; }

    public TurnInlayToolCopyTargetViewItem CopyTarget { get; }

    public bool AllowsGranularActions { get; }

    public bool CanCopy => AllowsGranularActions && IsExpanded && CopyTarget.CanCopy;

    public bool IsExpanded
    {
        get => _isExpanded;
        private set
        {
            if (SetField(ref _isExpanded, value))
            {
                OnPropertyChanged(nameof(ToggleGlyph));
                OnPropertyChanged(nameof(AutomationName));
                OnPropertyChanged(nameof(AutomationHelpText));
                OnPropertyChanged(nameof(HeaderOpacity));
                OnPropertyChanged(nameof(ShowBody));
                OnPropertyChanged(nameof(CanCopy));
            }
        }
    }

    public bool HasOperatorExpansionState => _hasOperatorExpansionState;

    public bool PersistsExpansionState => false;

    public string ToggleGlyph => IsExpanded ? "-" : "+";

    public void RestoreExpansionState(bool isExpanded, bool hasOperatorExpansionState)
    {
        _hasOperatorExpansionState = hasOperatorExpansionState;
        IsExpanded = isExpanded;
    }

    public void ResetVolatileState()
    {
    }
}

internal sealed class TurnInlayGeneratedContextViewItem : ViewModelBase, ITurnInlayExpandableTranscriptDetail
{
    private bool _isExpanded;
    private bool _hasOperatorExpansionState;

    public TurnInlayGeneratedContextViewItem(string expansionKey, string messageId, string label, string fullText, string previewText, long byteCount)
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

    public TurnInlayBackgroundResult? BackgroundResult { get; init; }
    public TurnInlayNativeNotice? NativeNotice { get; init; }
    public bool AllowChildSessionNavigation { get; init; }
    public TurnInlaySessionReference? ChildSession => BackgroundResult?.ChildSession;
    public bool CanNavigate => AllowChildSessionNavigation && !string.IsNullOrWhiteSpace(ChildSession?.SessionId);
    public bool HasPreview => BackgroundResult is null && !string.IsNullOrEmpty(PreviewText);
    public string CopyLabel => NativeNotice is not null ? "Copy message" : BackgroundResult is null ? "Copy context" : "Copy result";
    public string AutomationName => $"{DisplayText}; {(IsExpanded ? "expanded" : "collapsed")}";
    public string AutomationHelpText => "Press Enter or Space to show or hide the complete text.";

    public string FullText { get; }

    public string PreviewText { get; }

    public long ByteCount { get; }

    public int CharacterCount => FullText.Length;

    public string DisplayText => NativeNotice is not null ? Label : BackgroundResult is null
        ? $"{Label} - {FormatByteCount(ByteCount)} visible generated context"
        : $"{BackgroundResult.Kind} — {Label} — {TurnInlayBackgroundActivityPresentation.FormatOutcome(BackgroundResult.Outcome)}";

    public string DetailText => NativeNotice is not null ? "Complete native message; model-facing text is unchanged." : BackgroundResult is null
        ? $"{CharacterCount.ToString("N0", CultureInfo.CurrentCulture)} characters; complete retained context."
        : "Complete background result";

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
                OnPropertyChanged(nameof(AutomationName));
            }
        }
    }

    public bool HasOperatorExpansionState => _hasOperatorExpansionState;

    public bool PersistsExpansionState => true;

    public string ToggleGlyph => IsExpanded ? "-" : "+";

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

internal sealed record TurnInlayExternalTargetViewItem(
    string MessageId,
    string Target,
    string DisplayName,
    TurnInlayExternalOpenKind Kind,
    string SourceSurface,
    string? DisplayContext = null,
    string? ToolCallId = null,
    string? MessagePartId = null,
    bool CanActivate = true)
{
    public TurnInlayRetainedFile? RetainedFile { get; init; }
    public string OpenLabel => RetainedFile is null ? "Open" : RetainedFile.IsAvailable ? "Open copy" : "Contents unavailable";
    public string OpenHelp => RetainedFile is null ? DisplayName : (RetainedFile.IsAvailable
        ? "Open an independent copy of retained contents: " : "Retained contents are unavailable: ") + DisplayName;

    public static TurnInlayExternalTargetViewItem FromFile(TurnInlayFileMessagePart file, string messageId, string? toolCallId = null)
    {
        var name = file.FileName ?? (file.RetainedFile is null ? file.Target : "Attachment");
        if (file.RetainedFile is not null)
        {
            name = name.StartsWith("data:", StringComparison.OrdinalIgnoreCase) ? "Attachment"
                : string.Concat(name.Replace('\\', '/').Split('/')[^1].Where(character => !char.IsControl(character)));
            if (string.IsNullOrWhiteSpace(name)) name = "Attachment";
        }
        return new(messageId, file.Target, name, TurnInlayExternalOpenKind.File,
            toolCallId is null ? "FilePart" : "ToolResult", name, toolCallId,
            CanActivate: file.RetainedFile?.IsAvailable ?? !string.IsNullOrEmpty(file.Target)) { RetainedFile = file.RetainedFile };
    }
}

internal sealed record TurnInlayToolResultViewItem(string? Text, TurnInlayExternalTargetViewItem? File)
{
    public bool IsText => Text is not null;
    public bool IsFile => File is not null;
}

internal sealed record TurnInlayToolCopyTargetViewItem(string MessageId, string Action, string Text)
{
    public bool CanCopy => !string.IsNullOrWhiteSpace(Text);
}

internal sealed class TurnInlayToolDetailViewItem : INotifyPropertyChanged, ITurnInlayExpandableTranscriptDetail
{
    private bool _isExpanded;
    private bool _hasOperatorExpansionState;
    private TurnInlaySessionReference? _childSessionNavigationTarget;

    public TurnInlayToolDetailViewItem(
        string messageId,
        string expansionKey,
        string callId,
        string toolName,
        TurnInlayToolStatus status,
        string expandedStatusText,
        TurnInlayToolPresentation presentation,
        string? title,
        string? input,
        string? output,
        string? errorText,
        TurnInlayPatchProgressViewItem? patchProgress,
        TurnInlayTranscriptToolReplacementKind replacementKind,
        TurnInlayTaskActivitySummary? activitySummary,
        TurnInlayTranscriptTodoBlockViewItem? todoDetails,
        IReadOnlyList<TurnInlayDiagnosticViewItem> details,
        IReadOnlyList<TurnInlayExternalTargetViewItem> externalTargets,
        bool isExpandedByDefault,
        bool allowsGranularActions)
    {
        MessageId = messageId;
        ExpansionKey = expansionKey;
        CallId = callId;
        ToolName = toolName;
        Status = status;
        ExpandedStatusText = expandedStatusText;
        BodyText = presentation.BodyText;
        StatusText = presentation.StatusText;
        IsSpecializedTask = presentation.IsSpecializedTask;
        IsPendingTaskPlaceholder = presentation.IsPendingTaskPlaceholder;
        SecondaryText = presentation.SecondaryText;
        AutomationHelpText = presentation.AutomationHelpText;
        ToolTipText = presentation.ToolTipText;
        Title = title;
        Input = input;
        Output = output;
        ErrorText = errorText;
        PatchProgress = patchProgress;
        ReplacementKind = replacementKind;
        ActivitySummary = activitySummary;
        TodoDetails = todoDetails;
        Details = details;
        ExternalTargets = externalTargets;
        InputCopyTarget = CreateCopyTarget(messageId, TurnInlayTranscriptProjectionKeys.CopyToolInputAction, input);
        OutputCopyTarget = CreateCopyTarget(messageId, TurnInlayTranscriptProjectionKeys.CopyToolOutputAction, output);
        ErrorCopyTarget = CreateCopyTarget(messageId, TurnInlayTranscriptProjectionKeys.CopyToolErrorAction, errorText);
        IsExpandedByDefault = isExpandedByDefault;
        AllowsGranularActions = allowsGranularActions;
        _isExpanded = isExpandedByDefault;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string MessageId { get; }

    public string ExpansionKey { get; }

    public string CallId { get; }

    public string ToolName { get; }

    internal TurnInlayToolStatus Status { get; }

    public string BodyText { get; }

    public string StatusText { get; }

    public string ExpandedStatusText { get; }

    public string Header => BodyText + StatusText;

    public string? SecondaryText { get; }

    public string ToggleGlyph => IsExpanded ? "-" : "+";

    public string? Title { get; }

    public string? Input { get; }

    public string? Output { get; }

    public string? ErrorText { get; }

    public TurnInlayPatchProgressViewItem? PatchProgress { get; }

    public TurnInlayTranscriptToolReplacementKind ReplacementKind { get; }

    public bool IsSpecializedTask { get; }

    public bool IsCompacted { get; init; }

    public bool IsPendingTaskPlaceholder { get; }

    public bool ShowsTaskStatusIndicator => !IsCompacted && (IsSpecializedTask || IsPendingTaskPlaceholder);

    public bool ShowsLiteralStatus => !ShowsTaskStatusIndicator;

    public bool IsTaskRunning => IsSpecializedTask && Status == TurnInlayToolStatus.Running;

    public bool IsTaskStaticStatusIndicator => ShowsTaskStatusIndicator && !IsTaskRunning;

    public bool IsTaskError => ShowsTaskStatusIndicator && Status == TurnInlayToolStatus.Error;

    public string TaskStatusIndicatorText => !ShowsTaskStatusIndicator
        ? string.Empty
        : Status switch
        {
            TurnInlayToolStatus.Pending => "~",
            TurnInlayToolStatus.Running => string.Empty,
            TurnInlayToolStatus.Completed => "✓",
            TurnInlayToolStatus.Error => "✕",
            _ => "✕",
        };

    public TurnInlayTaskActivitySummary? ActivitySummary { get; }

    public TurnInlayTranscriptTodoBlockViewItem? TodoDetails { get; }

    public IReadOnlyList<TurnInlayDiagnosticViewItem> Details { get; }

    public IReadOnlyList<TurnInlayExternalTargetViewItem> ExternalTargets { get; }
    public IReadOnlyList<TurnInlayToolResultViewItem> ResultContent { get; private init; } = [];

    public TurnInlayToolCopyTargetViewItem? InputCopyTarget { get; }

    public TurnInlayToolCopyTargetViewItem? OutputCopyTarget { get; }

    public TurnInlayToolCopyTargetViewItem? ErrorCopyTarget { get; }

    public bool IsExpandedByDefault { get; }

    public bool AllowsGranularActions { get; }

    public bool HasOperatorExpansionState => _hasOperatorExpansionState;

    public bool PersistsExpansionState => true;

    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetExpansionState(value, hasOperatorExpansionState: true);
    }

    public void RestoreExpansionState(bool isExpanded, bool hasOperatorExpansionState)
    {
        SetExpansionState(isExpanded, hasOperatorExpansionState);
    }

    public void ResetVolatileState()
    {
    }

    public bool HasCallId => !string.IsNullOrWhiteSpace(CallId);

    public bool HasTitle => !string.IsNullOrWhiteSpace(Title) && !string.Equals(Title, ToolName, StringComparison.OrdinalIgnoreCase);

    public bool HasInput => !string.IsNullOrWhiteSpace(Input);

    public bool HasOutput => ResultContent.Any(item => item.IsFile || !string.IsNullOrWhiteSpace(item.Text));

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorText);

    public bool CanCopyInput => AllowsGranularActions && InputCopyTarget?.CanCopy == true;

    public bool CanCopyOutput => AllowsGranularActions && OutputCopyTarget?.CanCopy == true;

    public bool CanCopyError => AllowsGranularActions && ErrorCopyTarget?.CanCopy == true;

    public bool HasPatchProgress => PatchProgress is not null;

    public bool HasTodoDetails => TodoDetails is not null && TodoDetails.Items.Count > 0;

    public bool HasActivitySummary => !string.IsNullOrEmpty(SecondaryText);

    public string ActivitySummaryText => SecondaryText ?? string.Empty;

    public bool HasDetails => Details.Count > 0;

    public bool HasExternalTargets => ExternalTargets.Any(static target => target.CanActivate);

    public string AutomationName => $"{Header}; {(IsExpanded ? "expanded" : "collapsed")}";

    public string AutomationHelpText { get; }

    public string ToolTipText { get; }

    public TurnInlaySessionReference? ChildSessionNavigationTarget => _childSessionNavigationTarget;

    public bool CanOpenChildSession => AllowsGranularActions && ChildSessionNavigationTarget is not null;

    public string ChildSessionNavigationAutomationName => CanOpenChildSession
        ? "Open child session"
        : "Child session unavailable";

    public string ChildSessionNavigationHelpText => CanOpenChildSession
        ? "Opens the child session for this task."
        : string.Empty;

    public void SetChildSessionNavigationTarget(TurnInlaySessionReference? target)
    {
        if (Equals(_childSessionNavigationTarget, target))
        {
            return;
        }

        _childSessionNavigationTarget = target;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ChildSessionNavigationTarget)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CanOpenChildSession)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ChildSessionNavigationAutomationName)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ChildSessionNavigationHelpText)));
    }

    public static TurnInlayToolDetailViewItem Create(
        TurnInlayToolMessagePart part,
        string messageId,
        int toolPartOrdinal,
        TurnInlayTranscriptToolReplacementContext replacementContext,
        bool allowsGranularActions = true)
    {
        var toolName = string.IsNullOrWhiteSpace(part.ToolName) ? "tool" : part.ToolName;
        var descriptor = part.DisplayDescriptor;
        var title = string.IsNullOrWhiteSpace(descriptor?.Title) ? part.Title : descriptor!.Title;
        var replacement = CreateReplacement(part, messageId, toolName, replacementContext);
        var status = replacement.Task?.Status ?? part.Status;
        var literalStatusText = replacement.Task?.IsCompacted == true
            ? "Compacted — unfinished" : TurnInlayToolPresentation.FormatStatus(status);
        var patchProgress = TurnInlayPatchProgressViewItem.TryCreate(part);
        var presentation = TurnInlayToolPresentation.Create(
            part,
            toolName,
            title,
            replacement.Task,
            replacement.ActivitySummary,
            replacement.TodoDetails);
        var expandedStatusText = presentation.IsSpecializedTask
            || presentation.IsPendingTaskPlaceholder
            || string.IsNullOrWhiteSpace(descriptor?.StatusText)
                ? literalStatusText
                : descriptor!.StatusText!;
        var details = CreateDetails(part, out var detailsAreDisplayDescriptors);

        return new TurnInlayToolDetailViewItem(
            messageId,
            CreateExpansionKey(part, messageId, toolPartOrdinal, toolName),
            part.CallId,
            toolName,
            status,
            expandedStatusText,
            presentation,
            title,
            part.Input,
            part.Summary,
            part.ErrorText,
            patchProgress,
            replacement.Kind,
            replacement.ActivitySummary,
            replacement.TodoDetails,
            details.Select(detail => CreateDetailViewItem(detail, detailsAreDisplayDescriptors)).ToArray(),
            CreateToolExternalTargets(part, messageId, details, title)
                .Select(target => target with { CanActivate = allowsGranularActions })
                .ToArray(),
            isExpandedByDefault: false,
            allowsGranularActions)
        {
            IsCompacted = replacement.Task?.IsCompacted == true,
            ResultContent = part.ResultContent.Count == 0 ? [new(part.Summary, null)]
                : part.ResultContent.Select(content => content switch
                {
                    TurnInlayFileMessagePart file => new TurnInlayToolResultViewItem(null, TurnInlayExternalTargetViewItem.FromFile(file, messageId, part.CallId)),
                    TurnInlayTextMessagePart text => new TurnInlayToolResultViewItem(text.Text, null),
                    _ => new TurnInlayToolResultViewItem(null, null),
                }).ToArray(),
        };
    }

    private static TurnInlayToolReplacement CreateReplacement(
        TurnInlayToolMessagePart part,
        string messageId,
        string toolName,
        TurnInlayTranscriptToolReplacementContext replacementContext)
    {
        if (IsTodoWriteToolName(toolName))
        {
            var todoDetails = TryCreateTodoDetailsFromToolPayload(part, out var sourceTodoItems)
                ? TurnInlayTranscriptTodoBlockViewItem.Create(sourceTodoItems)
                : replacementContext.TryGetTodoItems(messageId, part.CallId, out var todoItems)
                ? TurnInlayTranscriptTodoBlockViewItem.Create(todoItems)
                : null;
            return new TurnInlayToolReplacement(TurnInlayTranscriptToolReplacementKind.Todos, null, todoDetails, null);
        }

        if (IsTaskToolName(toolName) && replacementContext.TryGetTask(messageId, part.CallId, out var task))
        {
            return new TurnInlayToolReplacement(
                TurnInlayTranscriptToolReplacementKind.Task,
                task.ActivitySummary,
                null,
                task);
        }

        return new TurnInlayToolReplacement(TurnInlayTranscriptToolReplacementKind.Tool, null, null, null);
    }

    private static bool TryCreateTodoDetailsFromToolPayload(TurnInlayToolMessagePart part, out IReadOnlyList<TurnInlayTodoItem> items)
    {
        foreach (var payload in EnumerateTodoPayloadCandidates(part))
        {
            if (TryParseTodoItems(payload, out items))
            {
                return true;
            }
        }

        items = Array.Empty<TurnInlayTodoItem>();
        return false;
    }

    private static IEnumerable<string> EnumerateTodoPayloadCandidates(TurnInlayToolMessagePart part)
    {
        if (!string.IsNullOrWhiteSpace(part.Input))
        {
            yield return part.Input;
        }

        foreach (var detail in part.Details.OrderBy(static detail => detail.Key, StringComparer.Ordinal))
        {
            if (!string.IsNullOrWhiteSpace(detail.Value)
                && (detail.Key.Contains("input", StringComparison.OrdinalIgnoreCase)
                    || detail.Key.Contains("payload", StringComparison.OrdinalIgnoreCase)
                    || detail.Key.Contains("argument", StringComparison.OrdinalIgnoreCase)
                    || detail.Key.Contains("todo", StringComparison.OrdinalIgnoreCase)))
            {
                yield return detail.Value;
            }
        }

        if (!string.IsNullOrWhiteSpace(part.Summary))
        {
            yield return part.Summary;
        }
    }

    private static bool TryParseTodoItems(string payload, out IReadOnlyList<TurnInlayTodoItem> items)
    {
        items = Array.Empty<TurnInlayTodoItem>();
        if (string.IsNullOrWhiteSpace(payload))
        {
            return false;
        }

        if (Encoding.UTF8.GetByteCount(payload) > 64 * 1024)
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(payload, new JsonDocumentOptions
            {
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow,
                MaxDepth = 16,
            });
            if (!TryGetTodoArray(document.RootElement, out var todos))
            {
                return false;
            }

            var parsed = new List<TurnInlayTodoItem>();
            var sawTodoElement = false;
            foreach (var todo in todos.EnumerateArray())
            {
                if (parsed.Count >= 256)
                {
                    return false;
                }

                sawTodoElement = true;
                if (TryParseTodoItem(todo, out var item))
                {
                    parsed.Add(item);
                }
            }

            if (sawTodoElement && parsed.Count == 0)
            {
                return false;
            }

            items = parsed.ToArray();
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryGetTodoArray(JsonElement element, out JsonElement todos)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            todos = element;
            return true;
        }

        if (element.ValueKind == JsonValueKind.Object)
        {
            if (TryGetPropertyIgnoreCase(element, "todos", out todos) && todos.ValueKind == JsonValueKind.Array)
            {
                return true;
            }

            foreach (var key in new[] { "input", "arguments", "payload" })
            {
                if (TryGetPropertyIgnoreCase(element, key, out var nested) && TryGetTodoArray(nested, out todos))
                {
                    return true;
                }
            }
        }

        todos = default;
        return false;
    }

    private static bool TryParseTodoItem(JsonElement element, out TurnInlayTodoItem item)
    {
        item = null!;
        if (element.ValueKind == JsonValueKind.String)
        {
            var text = element.GetString();
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            item = new TurnInlayTodoItem(text.Trim(), TurnInlayTodoStatus.Pending, TurnInlayTodoPriority.Unknown);
            return true;
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var content = FirstNonBlankOrNull(
            GetStringProperty(element, "content"),
            GetStringProperty(element, "title"),
            GetStringProperty(element, "text"),
            GetStringProperty(element, "task"),
            GetStringProperty(element, "todo"));
        if (string.IsNullOrWhiteSpace(content))
        {
            return false;
        }

        var rawStatus = FirstNonBlankOrNull(GetStringProperty(element, "status"), GetStringProperty(element, "state"));
        var rawPriority = GetStringProperty(element, "priority");
        var status = ParseTodoStatus(rawStatus);
        var priority = ParseTodoPriority(rawPriority);
        item = new TurnInlayTodoItem(content, status, priority)
        {
            RawStatus = status == TurnInlayTodoStatus.Unknown ? rawStatus : null,
            RawPriority = priority == TurnInlayTodoPriority.Unknown ? rawPriority : null,
        };
        return true;
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement element, string propertyName, out JsonElement value)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static string? GetStringProperty(JsonElement element, string propertyName)
    {
        if (!TryGetPropertyIgnoreCase(element, propertyName, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null,
        };
    }

    private static TurnInlayTodoStatus ParseTodoStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return TurnInlayTodoStatus.Pending;
        }

        var normalized = new string(status.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
        return normalized switch
        {
            "completed" or "complete" or "done" or "success" => TurnInlayTodoStatus.Completed,
            "inprogress" or "active" or "running" or "current" => TurnInlayTodoStatus.InProgress,
            "pending" or "todo" or "open" => TurnInlayTodoStatus.Pending,
            "cancelled" or "canceled" or "cancel" => TurnInlayTodoStatus.Cancelled,
            "failed" or "failure" or "error" => TurnInlayTodoStatus.Failed,
            _ => TurnInlayTodoStatus.Unknown,
        };
    }

    private static TurnInlayTodoPriority ParseTodoPriority(string? priority)
    {
        if (string.IsNullOrWhiteSpace(priority))
        {
            return TurnInlayTodoPriority.Unknown;
        }

        var normalized = new string(priority.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
        return normalized switch
        {
            "low" => TurnInlayTodoPriority.Low,
            "medium" or "normal" => TurnInlayTodoPriority.Medium,
            "high" => TurnInlayTodoPriority.High,
            _ => TurnInlayTodoPriority.Unknown,
        };
    }

    private static string? FirstNonBlankOrNull(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return null;
    }

    private static bool IsTodoWriteToolName(string? toolName)
    {
        if (string.IsNullOrWhiteSpace(toolName))
        {
            return false;
        }

        return TurnInlayToolIdentity.Is(toolName, "todowrite");
    }

    private static bool IsTaskToolName(string? toolName)
    {
        return TurnInlayToolIdentity.Is(toolName, "task");
    }

    private static TurnInlayDiagnosticViewItem CreateDetailViewItem(TurnInlayToolDisplayDetailDescriptor detail, bool isDisplayDescriptor)
    {
        return isDisplayDescriptor
            ? new TurnInlayDiagnosticViewItem(detail.Label, detail.Value)
            : TurnInlayDiagnosticViewItem.Create(new TurnInlayDiagnosticItem(detail.Label, detail.Value));
    }

    private static IReadOnlyList<TurnInlayToolDisplayDetailDescriptor> CreateDetails(TurnInlayToolMessagePart part, out bool isDisplayDescriptor)
    {
        if (part.DisplayDescriptor?.Details is { Count: > 0 } descriptorDetails)
        {
            isDisplayDescriptor = true;
            return descriptorDetails
                .Where(static detail => !string.IsNullOrWhiteSpace(detail.Label) || !string.IsNullOrWhiteSpace(detail.Value))
                .Select(static detail => new TurnInlayToolDisplayDetailDescriptor(
                    string.IsNullOrWhiteSpace(detail.Label) ? "Detail" : detail.Label.Trim(),
                    detail.Value?.Trim() ?? string.Empty))
                .ToArray();
        }

        isDisplayDescriptor = false;
        return part.Details
            .Select(static detail => new TurnInlayToolDisplayDetailDescriptor(detail.Key, detail.Value))
            .ToArray();
    }

    private static TurnInlayToolCopyTargetViewItem? CreateCopyTarget(string messageId, string action, string? text)
    {
        return string.IsNullOrWhiteSpace(text)
            ? null
            : new TurnInlayToolCopyTargetViewItem(messageId, action, text);
    }

    private static IReadOnlyList<TurnInlayExternalTargetViewItem> CreateToolExternalTargets(
        TurnInlayToolMessagePart part,
        string messageId,
        IReadOnlyList<TurnInlayToolDisplayDetailDescriptor> details,
        string? title)
    {
        return details
            .Select(detail => TryCreateToolExternalTarget(part, messageId, detail.Label, detail.Value, title))
            .Where(target => target is not null)
            .Select(target => target!)
            .DistinctBy(target => (target.Kind, target.Target, target.DisplayName), EqualityComparer<(TurnInlayExternalOpenKind, string, string)>.Default)
            .ToArray();
    }

    private static TurnInlayExternalTargetViewItem? TryCreateToolExternalTarget(TurnInlayToolMessagePart part, string messageId, string key, string value, string? title)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        var kind = InferOpenKind(trimmed);
        if (kind != TurnInlayExternalOpenKind.Url && !LooksLikeFileTarget(key, trimmed))
        {
            return null;
        }

        return new TurnInlayExternalTargetViewItem(
            messageId,
            trimmed,
            string.IsNullOrWhiteSpace(key) ? trimmed : key,
            kind,
            "ToolDetail",
            string.IsNullOrWhiteSpace(title) ? part.ToolName : title,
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

    private static TurnInlayExternalOpenKind InferOpenKind(string target)
    {
        return Uri.TryCreate(target, UriKind.Absolute, out var uri)
               && (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            ? TurnInlayExternalOpenKind.Url
            : TurnInlayExternalOpenKind.File;
    }

    private static string CreateExpansionKey(TurnInlayToolMessagePart part, string messageId, int toolPartOrdinal, string toolName)
    {
        if (!string.IsNullOrWhiteSpace(part.CallId))
        {
            return TurnInlayTranscriptProjectionKeys.CreateToolCallExpansionKey(messageId, part.CallId);
        }

        return TurnInlayTranscriptProjectionKeys.CreateToolOrdinalExpansionKey(
            messageId,
            toolPartOrdinal,
            TurnInlayToolPresentation.NormalizeToolId(toolName));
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
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AutomationName)));
        }
    }


}

internal enum TurnInlayTranscriptToolReplacementKind
{
    Tool,
    Todos,
    Task,
}

internal sealed record TurnInlayToolReplacement(
    TurnInlayTranscriptToolReplacementKind Kind,
    TurnInlayTaskActivitySummary? ActivitySummary,
    TurnInlayTranscriptTodoBlockViewItem? TodoDetails,
    TurnInlaySessionBoundTask? Task);

internal sealed record TurnInlayPatchProgressViewItem(
    string PhaseText,
    string SummaryText,
    IReadOnlyList<TurnInlayPatchFileViewItem> Files)
{
    public string Header => $"Patch - {PhaseText} - {SummaryText}";

    public bool HasFiles => Files.Count > 0;

    public static TurnInlayPatchProgressViewItem? TryCreate(TurnInlayToolMessagePart part)
    {
        var phase = part.Status switch
        {
            TurnInlayToolStatus.Pending => "Preparing patch",
            TurnInlayToolStatus.Running => "Applying patch",
            TurnInlayToolStatus.Completed => "Applied patch",
            TurnInlayToolStatus.Error => "Patch failed",
            _ => "Patch",
        };
        var descriptor = part.DisplayDescriptor?.PatchProgress;
        if (descriptor is not null)
        {
            return CreateFromDescriptor(descriptor, phase);
        }

        if (!TurnInlayToolIdentity.Is(part.ToolName, "apply_patch"))
        {
            return null;
        }

        return new TurnInlayPatchProgressViewItem(phase, "waiting for patch text", Array.Empty<TurnInlayPatchFileViewItem>());
    }

    private static TurnInlayPatchProgressViewItem CreateFromDescriptor(
        TurnInlayToolPatchProgressDescriptor descriptor,
        string fallbackPhase)
    {
        var phase = string.IsNullOrWhiteSpace(descriptor.PhaseText) ? fallbackPhase : descriptor.PhaseText.Trim();
        var files = descriptor.Files
            .Where(static file => !string.IsNullOrWhiteSpace(file.Path))
            .Select(static file => new TurnInlayPatchFileViewItem(
                string.IsNullOrWhiteSpace(file.Action) ? "Patched" : file.Action.Trim(),
                file.Path.Trim(),
                file.Additions.GetValueOrDefault(),
                file.Deletions.GetValueOrDefault()))
            .ToArray();
        var summary = !string.IsNullOrWhiteSpace(descriptor.SummaryText)
            ? descriptor.SummaryText.Trim()
            : files.Length == 0
                ? "patch progress"
                : files.Length == 1
                    ? "1 file"
                    : $"{files.Length.ToString(CultureInfo.InvariantCulture)} files";

        return new TurnInlayPatchProgressViewItem(phase, summary, files);
    }

}

internal sealed record TurnInlayPatchFileViewItem(string Action, string Path, int Additions, int Deletions)
{
    public string ChangeText => $"+{Additions.ToString(CultureInfo.InvariantCulture)}/-{Deletions.ToString(CultureInfo.InvariantCulture)}";
}

internal sealed record TurnInlayCompactionMarkerViewItem(string DisplayText);

internal sealed record TurnInlayDiagnosticViewItem(string Label, string Value)
{
    public static TurnInlayDiagnosticViewItem Create(TurnInlayDiagnosticItem item)
    {
        return new TurnInlayDiagnosticViewItem(FormatLabel(item.Key), item.Value);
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
