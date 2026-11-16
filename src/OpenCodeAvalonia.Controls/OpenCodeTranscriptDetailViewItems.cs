using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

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
    private IReadOnlyList<OpenCodeMessageViewItem> _messages = [];
    private bool _materialized;
    private readonly Func<IReadOnlyList<OpenCodeMessageViewItem>, IReadOnlyList<OpenCodeMessageViewItem>> _materialize;

    public OpenCodeWorkingSpanViewItem(string expansionKey, IReadOnlyList<OpenCodeMessage> sources,
        Func<IReadOnlyList<OpenCodeMessageViewItem>, IReadOnlyList<OpenCodeMessageViewItem>> materialize, string displayText = "Working")
    {
        ExpansionKey = expansionKey;
        Sources = sources;
        _materialize = materialize;
        DisplayText = displayText;
    }

    public string DisplayText { get; }
    public string AutomationName => $"{DisplayText} transcript details, {(IsExpanded ? "expanded" : "collapsed")}";

    public string ExpansionKey { get; }

    internal IReadOnlyList<OpenCodeMessage> Sources { get; }
    internal IReadOnlyList<OpenCodeMessageViewItem> MaterializedMessages => _messages;

    public IReadOnlyList<OpenCodeMessageViewItem> Messages
    {
        get
        {
            if (!IsExpanded) return [];
            if (!_materialized)
            {
                _messages = _materialize(_messages);
                _materialized = true;
            }
            return _messages;
        }
    }

    public bool HasMessages => Sources.Count > 0;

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
        _messages = [];
        _materialized = false;
        IsExpanded = false;
    }

    internal void ReuseMaterializedMessages(OpenCodeWorkingSpanViewItem previous)
    {
        if (previous.IsExpanded) _messages = previous.MaterializedMessages;
    }
}

internal sealed class OpenCodeCompactionSummaryViewItem : ViewModelBase, IOpenCodeExpandableTranscriptDetail
{
    private bool _isExpanded;
    private bool _hasOperatorExpansionState;
    private IReadOnlyList<OpenCodeMessageViewItem> _messages = Array.Empty<OpenCodeMessageViewItem>();
    private OpenCodeCompactionRegionBodyStatus _recallStatus;
    private string? _recallErrorText;
    private readonly bool _canRecall;
    private OpenCodeCompactionRegionBody? _appliedRange;
    private string[] _appliedCurrentSummaryIds = [];
    internal IReadOnlyList<string> SourceMessageIds { get; private set; } = [];

    public OpenCodeCompactionSummaryViewItem(
        string expansionKey,
        string summaryPreview,
        OpenCodeCompactionRegionDescriptor? descriptor,
        bool canRecall,
        Func<IReadOnlyList<OpenCodeMessage>, IReadOnlyList<OpenCodeMessageViewItem>> messageFactory)
    {
        ExpansionKey = expansionKey;
        SummaryPreview = summaryPreview;
        Descriptor = descriptor;
        _canRecall = canRecall && descriptor is not null;
        MessageFactory = messageFactory;
    }

    public string ExpansionKey { get; }

    public string SummaryPreview { get; }

    public OpenCodeCompactionRegionDescriptor? Descriptor { get; }

    private Func<IReadOnlyList<OpenCodeMessage>, IReadOnlyList<OpenCodeMessageViewItem>> MessageFactory { get; }

    public IReadOnlyList<OpenCodeMessageViewItem> Messages => IsExpanded ? _messages : Array.Empty<OpenCodeMessageViewItem>();

    public bool HasMessages => _messages.Count > 0;

    public bool CanRecall => _canRecall;

    public bool IsRecallLoading => _recallStatus == OpenCodeCompactionRegionBodyStatus.Loading;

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

    public bool ApplySelectedRegion(OpenCodeCompactionRegionBody range, OpenCodeTranscriptBaseline baseline)
    {
        if (!IsExpanded || Descriptor is null || range.Descriptor != Descriptor)
        {
            return false;
        }

        var currentSummaryIds = baseline.CurrentRows.Where(row => row.Message.Metadata.IsSummaryMessage)
            .Select(row => row.Message.Id).ToArray();
        if (ReferenceEquals(range, _appliedRange) && currentSummaryIds.SequenceEqual(_appliedCurrentSummaryIds)) return false;
        _appliedRange = range;
        _appliedCurrentSummaryIds = currentSummaryIds;
        _messages = Array.Empty<OpenCodeMessageViewItem>();
        _recallStatus = range.Status;
        RecallErrorText = range.Status == OpenCodeCompactionRegionBodyStatus.Error
            ? string.IsNullOrWhiteSpace(range.Error) ? "Compacted range recall is unavailable." : range.Error.Trim()
            : null;
        if (range.Status == OpenCodeCompactionRegionBodyStatus.Complete)
        {
            var semanticRows = new[] { range.PrecedingSummaryRow }
                .Where(static row => row is not null)
                .Select(static row => row!)
                .Concat(range.Rows)
                .ToArray();
            var source = OpenCodeControlViewModel.ProjectSemanticTranscriptRows(semanticRows)
                // Keep the compaction boundary during grouping, then omit the newest
                // full summary because it remains top-level in the current transcript.
                .Where(message => !message.Metadata.IsSummaryMessage
                    || !baseline.CurrentRows.Any(current => current.Message.Id == message.Id))
                .Select(static message => message with
                {
                    AvailableActions = message.AvailableActions & ~OpenCodeMessageActionAvailability.Retry,
                })
                .ToArray();
            SourceMessageIds = source.SelectMany(OpenCodeControlViewModel.EnumerateProjectedSourceIds).Distinct(StringComparer.Ordinal).ToArray();
            _messages = MessageFactory(source);
        }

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
        _messages = Array.Empty<OpenCodeMessageViewItem>();
        _appliedRange = null;
        _appliedCurrentSummaryIds = [];
        SourceMessageIds = [];
        _recallStatus = OpenCodeCompactionRegionBodyStatus.None;
        RecallErrorText = null;
        RaiseRecallStateChanged();
    }

    private void RaiseRecallStateChanged()
    {
        OnPropertyChanged(nameof(Messages));
        OnPropertyChanged(nameof(HasMessages));
        OnPropertyChanged(nameof(IsRecallLoading));
    }
}

internal sealed class OpenCodeReasoningViewItem : ViewModelBase, IOpenCodeExpandableTranscriptDetail
{
    private bool _isExpanded;
    private bool _hasOperatorExpansionState;

    public OpenCodeReasoningViewItem(string messageId, int ordinal, OpenCodeReasoningPresentation presentation, bool allowsGranularActions = true)
    {
        MessageId = messageId;
        SourceText = presentation.SourceText;
        Title = presentation.Title;
        BodyText = presentation.BodyText;
        StateText = presentation.StateText;
        DurationText = presentation.DurationText;
        HeaderText = presentation.HeaderText;
        ExpansionKey = OpenCodeTranscriptProjectionKeys.CreateReasoningExpansionKey(messageId, ordinal);
        CopyTarget = new OpenCodeToolCopyTargetViewItem(messageId, OpenCodeTranscriptProjectionKeys.CopyReasoningAction, presentation.SourceText);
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

    public OpenCodeToolCopyTargetViewItem CopyTarget { get; }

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

    public OpenCodeBackgroundResult? BackgroundResult { get; init; }
    public OpenCodeNativeNotice? NativeNotice { get; init; }
    public bool AllowChildSessionNavigation { get; init; }
    public OpenCodeSessionReference? ChildSession => BackgroundResult?.ChildSession;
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
        : $"{BackgroundResult.Kind} — {Label} — {OpenCodeBackgroundActivityPresentation.FormatOutcome(BackgroundResult.Outcome)}";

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

internal sealed record OpenCodeExternalTargetViewItem(
    string MessageId,
    string Target,
    string DisplayName,
    OpenCodeExternalOpenKind Kind,
    string SourceSurface,
    string? DisplayContext = null,
    string? ToolCallId = null,
    string? MessagePartId = null,
    bool CanActivate = true)
{
    public OpenCodeRetainedFile? RetainedFile { get; init; }
    public string OpenLabel => RetainedFile is null ? "Open" : RetainedFile.IsAvailable ? "Open copy" : "Contents unavailable";
    public string OpenHelp => RetainedFile is null ? DisplayName : (RetainedFile.IsAvailable
        ? "Open an independent copy of retained contents: " : "Retained contents are unavailable: ") + DisplayName;

    public static OpenCodeExternalTargetViewItem FromFile(OpenCodeFileMessagePart file, string messageId, string? toolCallId = null)
    {
        var name = file.FileName ?? (file.RetainedFile is null ? file.Target : "Attachment");
        if (file.RetainedFile is not null)
        {
            name = name.StartsWith("data:", StringComparison.OrdinalIgnoreCase) ? "Attachment"
                : string.Concat(name.Replace('\\', '/').Split('/')[^1].Where(character => !char.IsControl(character)));
            if (string.IsNullOrWhiteSpace(name)) name = "Attachment";
        }
        return new(messageId, file.Target, name, OpenCodeExternalOpenKind.File,
            toolCallId is null ? "FilePart" : "ToolResult", name, toolCallId,
            CanActivate: file.RetainedFile?.IsAvailable ?? !string.IsNullOrEmpty(file.Target)) { RetainedFile = file.RetainedFile };
    }
}

internal sealed record OpenCodeToolResultViewItem(string? Text, OpenCodeExternalTargetViewItem? File)
{
    public bool IsText => Text is not null;
    public bool IsFile => File is not null;
}

internal sealed record OpenCodeToolCopyTargetViewItem(string MessageId, string Action, string Text)
{
    public bool CanCopy => !string.IsNullOrWhiteSpace(Text);
}

internal sealed class OpenCodeToolDetailViewItem : INotifyPropertyChanged, IOpenCodeExpandableTranscriptDetail
{
    private bool _isExpanded;
    private bool _hasOperatorExpansionState;
    private OpenCodeSessionReference? _childSessionNavigationTarget;

    public OpenCodeToolDetailViewItem(
        string messageId,
        string expansionKey,
        string callId,
        string toolName,
        OpenCodeToolStatus status,
        string expandedStatusText,
        OpenCodeToolPresentation presentation,
        string? title,
        string? input,
        string? output,
        string? errorText,
        OpenCodePatchProgressViewItem? patchProgress,
        OpenCodeTranscriptToolReplacementKind replacementKind,
        OpenCodeTaskActivitySummary? activitySummary,
        OpenCodeTranscriptTodoBlockViewItem? todoDetails,
        IReadOnlyList<OpenCodeDiagnosticViewItem> details,
        IReadOnlyList<OpenCodeExternalTargetViewItem> externalTargets,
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
        InputCopyTarget = CreateCopyTarget(messageId, OpenCodeTranscriptProjectionKeys.CopyToolInputAction, input);
        OutputCopyTarget = CreateCopyTarget(messageId, OpenCodeTranscriptProjectionKeys.CopyToolOutputAction, output);
        ErrorCopyTarget = CreateCopyTarget(messageId, OpenCodeTranscriptProjectionKeys.CopyToolErrorAction, errorText);
        IsExpandedByDefault = isExpandedByDefault;
        AllowsGranularActions = allowsGranularActions;
        _isExpanded = isExpandedByDefault;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string MessageId { get; }

    public string ExpansionKey { get; }

    public string CallId { get; }

    public string ToolName { get; }

    internal OpenCodeToolStatus Status { get; }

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

    public OpenCodePatchProgressViewItem? PatchProgress { get; }

    public OpenCodeTranscriptToolReplacementKind ReplacementKind { get; }

    public bool IsSpecializedTask { get; }

    public bool IsCompacted { get; init; }

    public bool IsPendingTaskPlaceholder { get; }

    public bool ShowsTaskStatusIndicator => !IsCompacted && (IsSpecializedTask || IsPendingTaskPlaceholder);

    public bool ShowsLiteralStatus => !ShowsTaskStatusIndicator;

    public bool IsTaskRunning => IsSpecializedTask && Status == OpenCodeToolStatus.Running;

    public bool IsTaskStaticStatusIndicator => ShowsTaskStatusIndicator && !IsTaskRunning;

    public bool IsTaskError => ShowsTaskStatusIndicator && Status == OpenCodeToolStatus.Error;

    public string TaskStatusIndicatorText => !ShowsTaskStatusIndicator
        ? string.Empty
        : Status switch
        {
            OpenCodeToolStatus.Pending => "~",
            OpenCodeToolStatus.Running => string.Empty,
            OpenCodeToolStatus.Completed => "✓",
            OpenCodeToolStatus.Error => "✕",
            _ => "✕",
        };

    public OpenCodeTaskActivitySummary? ActivitySummary { get; }

    public OpenCodeTranscriptTodoBlockViewItem? TodoDetails { get; }

    public IReadOnlyList<OpenCodeDiagnosticViewItem> Details { get; }

    public IReadOnlyList<OpenCodeExternalTargetViewItem> ExternalTargets { get; }
    public IReadOnlyList<OpenCodeToolResultViewItem> ResultContent { get; private init; } = [];

    public OpenCodeToolCopyTargetViewItem? InputCopyTarget { get; }

    public OpenCodeToolCopyTargetViewItem? OutputCopyTarget { get; }

    public OpenCodeToolCopyTargetViewItem? ErrorCopyTarget { get; }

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

    public OpenCodeSessionReference? ChildSessionNavigationTarget => _childSessionNavigationTarget;

    public bool CanOpenChildSession => AllowsGranularActions && ChildSessionNavigationTarget is not null;

    public string ChildSessionNavigationAutomationName => CanOpenChildSession
        ? "Open child session"
        : "Child session unavailable";

    public string ChildSessionNavigationHelpText => CanOpenChildSession
        ? "Opens the child session for this task."
        : string.Empty;

    public void SetChildSessionNavigationTarget(OpenCodeSessionReference? target)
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

    public static OpenCodeToolDetailViewItem Create(
        OpenCodeToolMessagePart part,
        string messageId,
        int toolPartOrdinal,
        OpenCodeTranscriptToolReplacementContext replacementContext,
        bool allowsGranularActions = true)
    {
        var toolName = string.IsNullOrWhiteSpace(part.ToolName) ? "tool" : part.ToolName;
        var descriptor = part.DisplayDescriptor;
        var title = string.IsNullOrWhiteSpace(descriptor?.Title) ? part.Title : descriptor!.Title;
        var replacement = CreateReplacement(part, messageId, toolName, replacementContext);
        var status = replacement.Task?.Status ?? part.Status;
        var literalStatusText = replacement.Task?.IsCompacted == true
            ? "Compacted — unfinished" : OpenCodeToolPresentation.FormatStatus(status);
        var patchProgress = OpenCodePatchProgressViewItem.TryCreate(part);
        var presentation = OpenCodeToolPresentation.Create(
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

        return new OpenCodeToolDetailViewItem(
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
                    OpenCodeFileMessagePart file => new OpenCodeToolResultViewItem(null, OpenCodeExternalTargetViewItem.FromFile(file, messageId, part.CallId)),
                    OpenCodeTextMessagePart text => new OpenCodeToolResultViewItem(text.Text, null),
                    _ => new OpenCodeToolResultViewItem(null, null),
                }).ToArray(),
        };
    }

    private static OpenCodeToolReplacement CreateReplacement(
        OpenCodeToolMessagePart part,
        string messageId,
        string toolName,
        OpenCodeTranscriptToolReplacementContext replacementContext)
    {
        if (IsTodoWriteToolName(toolName))
        {
            var todoDetails = TryCreateTodoDetailsFromToolPayload(part, out var sourceTodoItems)
                ? OpenCodeTranscriptTodoBlockViewItem.Create(sourceTodoItems)
                : replacementContext.TryGetTodoItems(messageId, part.CallId, out var todoItems)
                ? OpenCodeTranscriptTodoBlockViewItem.Create(todoItems)
                : null;
            return new OpenCodeToolReplacement(OpenCodeTranscriptToolReplacementKind.Todos, null, todoDetails, null);
        }

        if (IsTaskToolName(toolName) && replacementContext.TryGetTask(messageId, part.CallId, out var task))
        {
            return new OpenCodeToolReplacement(
                OpenCodeTranscriptToolReplacementKind.Task,
                task.ActivitySummary,
                null,
                task);
        }

        return new OpenCodeToolReplacement(OpenCodeTranscriptToolReplacementKind.Tool, null, null, null);
    }

    private static bool TryCreateTodoDetailsFromToolPayload(OpenCodeToolMessagePart part, out IReadOnlyList<OpenCodeTodoItem> items)
    {
        foreach (var payload in EnumerateTodoPayloadCandidates(part))
        {
            if (TryParseTodoItems(payload, out items))
            {
                return true;
            }
        }

        items = Array.Empty<OpenCodeTodoItem>();
        return false;
    }

    private static IEnumerable<string> EnumerateTodoPayloadCandidates(OpenCodeToolMessagePart part)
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

    private static bool TryParseTodoItems(string payload, out IReadOnlyList<OpenCodeTodoItem> items)
    {
        items = Array.Empty<OpenCodeTodoItem>();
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

            var parsed = new List<OpenCodeTodoItem>();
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

    private static bool TryParseTodoItem(JsonElement element, out OpenCodeTodoItem item)
    {
        item = null!;
        if (element.ValueKind == JsonValueKind.String)
        {
            var text = element.GetString();
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            item = new OpenCodeTodoItem(text.Trim(), OpenCodeTodoStatus.Pending, OpenCodeTodoPriority.Unknown);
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
        item = new OpenCodeTodoItem(content, status, priority)
        {
            RawStatus = status == OpenCodeTodoStatus.Unknown ? rawStatus : null,
            RawPriority = priority == OpenCodeTodoPriority.Unknown ? rawPriority : null,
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

    private static OpenCodeTodoStatus ParseTodoStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return OpenCodeTodoStatus.Pending;
        }

        var normalized = new string(status.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
        return normalized switch
        {
            "completed" or "complete" or "done" or "success" => OpenCodeTodoStatus.Completed,
            "inprogress" or "active" or "running" or "current" => OpenCodeTodoStatus.InProgress,
            "pending" or "todo" or "open" => OpenCodeTodoStatus.Pending,
            "cancelled" or "canceled" or "cancel" => OpenCodeTodoStatus.Cancelled,
            "failed" or "failure" or "error" => OpenCodeTodoStatus.Failed,
            _ => OpenCodeTodoStatus.Unknown,
        };
    }

    private static OpenCodeTodoPriority ParseTodoPriority(string? priority)
    {
        if (string.IsNullOrWhiteSpace(priority))
        {
            return OpenCodeTodoPriority.Unknown;
        }

        var normalized = new string(priority.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
        return normalized switch
        {
            "low" => OpenCodeTodoPriority.Low,
            "medium" or "normal" => OpenCodeTodoPriority.Medium,
            "high" => OpenCodeTodoPriority.High,
            _ => OpenCodeTodoPriority.Unknown,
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

        return OpenCodeToolIdentity.Is(toolName, "todowrite");
    }

    private static bool IsTaskToolName(string? toolName)
    {
        return OpenCodeToolIdentity.Is(toolName, "task");
    }

    private static OpenCodeDiagnosticViewItem CreateDetailViewItem(OpenCodeToolDisplayDetailDescriptor detail, bool isDisplayDescriptor)
    {
        return isDisplayDescriptor
            ? new OpenCodeDiagnosticViewItem(detail.Label, detail.Value)
            : OpenCodeDiagnosticViewItem.Create(new OpenCodeDiagnosticItem(detail.Label, detail.Value));
    }

    private static IReadOnlyList<OpenCodeToolDisplayDetailDescriptor> CreateDetails(OpenCodeToolMessagePart part, out bool isDisplayDescriptor)
    {
        if (part.DisplayDescriptor?.Details is { Count: > 0 } descriptorDetails)
        {
            isDisplayDescriptor = true;
            return descriptorDetails
                .Where(static detail => !string.IsNullOrWhiteSpace(detail.Label) || !string.IsNullOrWhiteSpace(detail.Value))
                .Select(static detail => new OpenCodeToolDisplayDetailDescriptor(
                    string.IsNullOrWhiteSpace(detail.Label) ? "Detail" : detail.Label.Trim(),
                    detail.Value?.Trim() ?? string.Empty))
                .ToArray();
        }

        isDisplayDescriptor = false;
        return part.Details
            .Select(static detail => new OpenCodeToolDisplayDetailDescriptor(detail.Key, detail.Value))
            .ToArray();
    }

    private static OpenCodeToolCopyTargetViewItem? CreateCopyTarget(string messageId, string action, string? text)
    {
        return string.IsNullOrWhiteSpace(text)
            ? null
            : new OpenCodeToolCopyTargetViewItem(messageId, action, text);
    }

    private static IReadOnlyList<OpenCodeExternalTargetViewItem> CreateToolExternalTargets(
        OpenCodeToolMessagePart part,
        string messageId,
        IReadOnlyList<OpenCodeToolDisplayDetailDescriptor> details,
        string? title)
    {
        return details
            .Select(detail => TryCreateToolExternalTarget(part, messageId, detail.Label, detail.Value, title))
            .Where(target => target is not null)
            .Select(target => target!)
            .DistinctBy(target => (target.Kind, target.Target, target.DisplayName), EqualityComparer<(OpenCodeExternalOpenKind, string, string)>.Default)
            .ToArray();
    }

    private static OpenCodeExternalTargetViewItem? TryCreateToolExternalTarget(OpenCodeToolMessagePart part, string messageId, string key, string value, string? title)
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
        if (!string.IsNullOrWhiteSpace(part.CallId))
        {
            return OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey(messageId, part.CallId);
        }

        return OpenCodeTranscriptProjectionKeys.CreateToolOrdinalExpansionKey(
            messageId,
            toolPartOrdinal,
            OpenCodeToolPresentation.NormalizeToolId(toolName));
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

internal enum OpenCodeTranscriptToolReplacementKind
{
    Tool,
    Todos,
    Task,
}

internal sealed record OpenCodeToolReplacement(
    OpenCodeTranscriptToolReplacementKind Kind,
    OpenCodeTaskActivitySummary? ActivitySummary,
    OpenCodeTranscriptTodoBlockViewItem? TodoDetails,
    OpenCodeSessionBoundTask? Task);

internal sealed record OpenCodePatchProgressViewItem(
    string PhaseText,
    string SummaryText,
    IReadOnlyList<OpenCodePatchFileViewItem> Files)
{
    public string Header => $"Patch - {PhaseText} - {SummaryText}";

    public bool HasFiles => Files.Count > 0;

    public static OpenCodePatchProgressViewItem? TryCreate(OpenCodeToolMessagePart part)
    {
        var phase = part.Status switch
        {
            OpenCodeToolStatus.Pending => "Preparing patch",
            OpenCodeToolStatus.Running => "Applying patch",
            OpenCodeToolStatus.Completed => "Applied patch",
            OpenCodeToolStatus.Error => "Patch failed",
            _ => "Patch",
        };
        var descriptor = part.DisplayDescriptor?.PatchProgress;
        if (descriptor is not null)
        {
            return CreateFromDescriptor(descriptor, phase);
        }

        if (!OpenCodeToolIdentity.Is(part.ToolName, "apply_patch"))
        {
            return null;
        }

        return new OpenCodePatchProgressViewItem(phase, "waiting for patch text", Array.Empty<OpenCodePatchFileViewItem>());
    }

    private static OpenCodePatchProgressViewItem CreateFromDescriptor(
        OpenCodeToolPatchProgressDescriptor descriptor,
        string fallbackPhase)
    {
        var phase = string.IsNullOrWhiteSpace(descriptor.PhaseText) ? fallbackPhase : descriptor.PhaseText.Trim();
        var files = descriptor.Files
            .Where(static file => !string.IsNullOrWhiteSpace(file.Path))
            .Select(static file => new OpenCodePatchFileViewItem(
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

        return new OpenCodePatchProgressViewItem(phase, summary, files);
    }

}

internal sealed record OpenCodePatchFileViewItem(string Action, string Path, int Additions, int Deletions)
{
    public string ChangeText => $"+{Additions.ToString(CultureInfo.InvariantCulture)}/-{Deletions.ToString(CultureInfo.InvariantCulture)}";
}

internal sealed record OpenCodeCompactionMarkerViewItem(string DisplayText);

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
