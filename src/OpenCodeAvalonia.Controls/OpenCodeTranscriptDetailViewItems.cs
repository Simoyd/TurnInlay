using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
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
    private readonly bool _canRecall;
    private readonly bool _hasSafeLocalMessages;

    public OpenCodeCompactionSummaryViewItem(
        string expansionKey,
        string summaryPreview,
        string fullSummary,
        OpenCodeCompactionRangeReference? reference,
        bool canRecall,
        IReadOnlyList<OpenCodeMessage> localMessages,
        Func<IReadOnlyList<OpenCodeMessage>, IReadOnlyList<OpenCodeMessageViewItem>> messageFactory)
    {
        ExpansionKey = expansionKey;
        SummaryPreview = summaryPreview;
        FullSummary = fullSummary;
        Reference = reference;
        _canRecall = canRecall && reference is not null;
        LocalMessages = localMessages;
        _hasSafeLocalMessages = localMessages.Any(IsSafeLocalArchiveDetailMessage);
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

    public bool HasSafeLocalMessages => _hasSafeLocalMessages;

    public bool CanRecall => _canRecall;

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

    public bool CanRetryRecall => CanRecall && !HasSafeLocalMessages && !IsRecallLoading;

    public bool ShouldRequestFallbackRecall => IsExpanded && CanRecall && !HasSafeLocalMessages && !IsRecallLoading && !_fallbackLoaded && !HasRecallError;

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
        if (generation != _recallGeneration || !IsExpanded || HasSafeLocalMessages)
        {
            return false;
        }

        if (Reference is not null && !IsMatchingRecallReference(Reference, range.Reference))
        {
            _messages = Array.Empty<OpenCodeMessageViewItem>();
            _fallbackLoaded = false;
            IsRecallLoading = false;
            RecallErrorText = "Compacted range recall returned a different compaction row.";
            RecallNoticeText = null;
            RaiseRecallStateChanged();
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

    private static bool IsMatchingRecallReference(OpenCodeCompactionRangeReference expected, OpenCodeCompactionRangeReference actual)
    {
        return string.Equals(expected.MarkerId, actual.MarkerId, StringComparison.Ordinal)
               && OptionalEchoMatches(expected.TailStartMessageId, actual.TailStartMessageId)
               && OptionalEchoMatches(expected.SourceMessageId, actual.SourceMessageId);
    }

    private static bool OptionalEchoMatches(string? expected, string? actual)
    {
        return string.IsNullOrWhiteSpace(expected)
               || (!string.IsNullOrWhiteSpace(actual) && string.Equals(expected, actual, StringComparison.Ordinal));
    }

    public bool ApplyFallbackRecallFailure(int generation, string message)
    {
        if (generation != _recallGeneration || !IsExpanded || HasSafeLocalMessages)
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

    private static bool IsSafeLocalArchiveDetailMessage(OpenCodeMessage message)
    {
        if (message.Metadata.IsSummaryMessage
            || OpenCodeTranscriptProjectionKeys.IsSyntheticOriginalPromptMessageId(message.Id)
            || message.Parts.OfType<OpenCodeCompactionMessagePart>().Any()
            || message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.IsCompactionContinue || part.IsCompactionReplay))
        {
            return false;
        }

        return message.Parts.Count > 0;
    }
}

internal sealed class OpenCodeReasoningViewItem : ViewModelBase, IOpenCodeExpandableTranscriptDetail
{
    private bool _isExpanded;
    private bool _hasOperatorExpansionState;

    public OpenCodeReasoningViewItem(string messageId, int ordinal, OpenCodeReasoningPresentation presentation)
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
        string statusText,
        string header,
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
        ReplacementKind = replacementKind;
        ActivitySummary = activitySummary;
        TodoDetails = todoDetails;
        Details = details;
        ExternalTargets = externalTargets;
        InputCopyTarget = CreateCopyTarget(messageId, OpenCodeTranscriptProjectionKeys.CopyToolInputAction, input);
        OutputCopyTarget = CreateCopyTarget(messageId, OpenCodeTranscriptProjectionKeys.CopyToolOutputAction, output);
        ErrorCopyTarget = CreateCopyTarget(messageId, OpenCodeTranscriptProjectionKeys.CopyToolErrorAction, errorText);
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

    public OpenCodeTranscriptToolReplacementKind ReplacementKind { get; }

    public OpenCodeTaskActivitySummary? ActivitySummary { get; }

    public OpenCodeTranscriptTodoBlockViewItem? TodoDetails { get; }

    public IReadOnlyList<OpenCodeDiagnosticViewItem> Details { get; }

    public IReadOnlyList<OpenCodeExternalTargetViewItem> ExternalTargets { get; }

    public OpenCodeToolCopyTargetViewItem? InputCopyTarget { get; }

    public OpenCodeToolCopyTargetViewItem? OutputCopyTarget { get; }

    public OpenCodeToolCopyTargetViewItem? ErrorCopyTarget { get; }

    public bool IsExpandedByDefault { get; }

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

    public bool HasOutput => !string.IsNullOrWhiteSpace(Output);

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorText);

    public bool CanCopyInput => InputCopyTarget?.CanCopy == true;

    public bool CanCopyOutput => OutputCopyTarget?.CanCopy == true;

    public bool CanCopyError => ErrorCopyTarget?.CanCopy == true;

    public bool HasPatchProgress => PatchProgress is not null;

    public bool HasTodoDetails => TodoDetails is not null && TodoDetails.Items.Count > 0;

    public bool HasActivitySummary => OpenCodeTaskActivitySummaryProjection.IsDisplayableActivitySummary(ActivitySummary);

    public string ActivitySummaryText => OpenCodeTaskActivitySummaryProjection.FormatSummaryLine(ActivitySummary);

    public bool HasDetails => Details.Count > 0;

    public bool HasExternalTargets => ExternalTargets.Count > 0;

    public string AutomationName => $"{Header}; {(IsExpanded ? "expanded" : "collapsed")}";

    public string AutomationHelpText
    {
        get
        {
            var baseText = HasTodoDetails
                ? "Read-only todo list is visible. Press Enter or Space to show or hide original tool details."
                : "Press Enter or Space to show or hide original tool details.";
            return HasActivitySummary
                ? $"{baseText} Current child activity: {ActivitySummaryText}."
                : baseText;
        }
    }

    public string ToolTipText => HasActivitySummary ? $"{Header}{Environment.NewLine}{ActivitySummaryText}" : Header;

    public OpenCodeSessionReference? ChildSessionNavigationTarget => _childSessionNavigationTarget;

    public bool CanOpenChildSession => ChildSessionNavigationTarget is not null;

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
        OpenCodeTranscriptToolReplacementContext replacementContext)
    {
        var toolName = string.IsNullOrWhiteSpace(part.ToolName) ? "tool" : part.ToolName;
        var descriptor = part.DisplayDescriptor;
        var title = string.IsNullOrWhiteSpace(descriptor?.Title) ? part.Title : descriptor!.Title;
        var statusText = string.IsNullOrWhiteSpace(descriptor?.StatusText) ? FormatToolStatus(part.Status) : descriptor!.StatusText!;
        var patchProgress = OpenCodePatchProgressViewItem.TryCreate(part);
        var replacement = CreateReplacement(part, messageId, toolName, title, statusText, patchProgress, replacementContext);
        var details = CreateDetails(part, out var detailsAreDisplayDescriptors);

        return new OpenCodeToolDetailViewItem(
            messageId,
            CreateExpansionKey(part, messageId, toolPartOrdinal, toolName),
            part.CallId,
            toolName,
            statusText,
            replacement.Header,
            title,
            part.Input,
            part.Summary,
            part.ErrorText,
            patchProgress,
            replacement.Kind,
            replacement.ActivitySummary,
            replacement.TodoDetails,
            details.Select(detail => CreateDetailViewItem(detail, detailsAreDisplayDescriptors)).ToArray(),
            CreateToolExternalTargets(part, messageId, details, title),
            isExpandedByDefault: false);
    }

    private static OpenCodeToolReplacement CreateReplacement(
        OpenCodeToolMessagePart part,
        string messageId,
        string toolName,
        string? title,
        string statusText,
        OpenCodePatchProgressViewItem? patchProgress,
        OpenCodeTranscriptToolReplacementContext replacementContext)
    {
        if (IsTodoWriteToolName(toolName))
        {
            var todoDetails = TryCreateTodoDetailsFromToolPayload(part, out var sourceTodoItems)
                ? OpenCodeTranscriptTodoBlockViewItem.Create(sourceTodoItems)
                : replacementContext.TryGetTodoItems(messageId, part.CallId, out var todoItems)
                ? OpenCodeTranscriptTodoBlockViewItem.Create(todoItems)
                : null;
            var header = todoDetails is null
                ? $"Todos — {statusText}"
                : $"Todos — {FormatTodoSummary(todoDetails.Items)} — {statusText}";
            return new OpenCodeToolReplacement(OpenCodeTranscriptToolReplacementKind.Todos, header, null, todoDetails);
        }

        if (IsTaskToolName(toolName) && replacementContext.TryGetTask(messageId, part.CallId, out var task))
        {
            var taskTitle = FirstNonBlank(title, task.Title, task.ChildSession.DisplayTitle, task.Input, "task");
            return new OpenCodeToolReplacement(
                OpenCodeTranscriptToolReplacementKind.Task,
                $"Task — {taskTitle} — {FormatToolStatus(task.Status)}",
                task.ActivitySummary,
                null);
        }

        var displayTitle = !string.IsNullOrWhiteSpace(title) ? title.Trim() : patchProgress?.Header;
        var display = string.IsNullOrWhiteSpace(displayTitle) || string.Equals(displayTitle, toolName, StringComparison.OrdinalIgnoreCase)
            ? FirstNonBlank(toolName, "tool")
            : $"{toolName}: {displayTitle}";
        return new OpenCodeToolReplacement(OpenCodeTranscriptToolReplacementKind.Tool, $"Tool — {display} — {statusText}", null, null);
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

        try
        {
            using var document = JsonDocument.Parse(payload);
            if (!TryGetTodoArray(document.RootElement, out var todos))
            {
                return false;
            }

            var parsed = new List<OpenCodeTodoItem>();
            var sawTodoElement = false;
            foreach (var todo in todos.EnumerateArray())
            {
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

    private static string FormatTodoSummary(IReadOnlyList<OpenCodeTranscriptTodoLineViewItem> items)
    {
        var completed = items.Count(static item => item.IsCompleted);
        var noun = items.Count == 1 ? "todo" : "todos";
        return $"{completed.ToString(CultureInfo.InvariantCulture)}/{items.Count.ToString(CultureInfo.InvariantCulture)} {noun}";
    }

    private static string FirstNonBlank(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return "tool";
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

        var normalized = new string(toolName.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
        return string.Equals(normalized, "todowrite", StringComparison.Ordinal)
               || string.Equals(normalized, "todo", StringComparison.Ordinal);
    }

    private static bool IsTaskToolName(string? toolName)
    {
        return string.Equals(toolName, "task", StringComparison.OrdinalIgnoreCase);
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

        var identity = string.Join("\n", toolName, part.Title, part.Input, part.Summary, part.ErrorText);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)))[..16].ToLowerInvariant();
        return OpenCodeTranscriptProjectionKeys.CreateToolOrdinalExpansionKey(messageId, toolPartOrdinal, hash);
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

internal enum OpenCodeTranscriptToolReplacementKind
{
    Tool,
    Todos,
    Task,
}

internal sealed record OpenCodeToolReplacement(
    OpenCodeTranscriptToolReplacementKind Kind,
    string Header,
    OpenCodeTaskActivitySummary? ActivitySummary,
    OpenCodeTranscriptTodoBlockViewItem? TodoDetails);

internal sealed record OpenCodePatchProgressViewItem(
    string PhaseText,
    string SummaryText,
    IReadOnlyList<OpenCodePatchFileViewItem> Files)
{
    public string Header => $"Patch - {PhaseText} - {SummaryText}";

    public bool HasFiles => Files.Count > 0;

    public static OpenCodePatchProgressViewItem? TryCreate(OpenCodeToolMessagePart part)
    {
        var descriptor = part.DisplayDescriptor?.PatchProgress;
        if (descriptor is not null)
        {
            var descriptorProgress = CreateFromDescriptor(descriptor);
            if (descriptorProgress is not null)
            {
                return descriptorProgress;
            }
        }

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

    private static OpenCodePatchProgressViewItem? CreateFromDescriptor(OpenCodeToolPatchProgressDescriptor descriptor)
    {
        var phase = string.IsNullOrWhiteSpace(descriptor.PhaseText) ? "Patch" : descriptor.PhaseText.Trim();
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

        if (string.IsNullOrWhiteSpace(descriptor.PhaseText)
            && string.IsNullOrWhiteSpace(descriptor.SummaryText)
            && files.Length == 0)
        {
            return null;
        }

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
