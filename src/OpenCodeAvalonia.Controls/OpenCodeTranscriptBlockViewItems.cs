using OpenCodeAvalonia.Core;
namespace OpenCodeAvalonia.Controls;
internal enum OpenCodeTranscriptBlockKind
{
    Working,
    CompactionSummary,
    GeneratedContext,
    Text,
    Reasoning,
    OriginalPrompt,
    Tool,
    Compaction,
    ChildSession,
    File,
    ProtocolNotice,
    PromptError,
    PromptInterrupted,
    TodoBlock,
    ActivityRow,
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
        OpenCodeGeneratedContextViewItem? generatedContext,
        OpenCodeReasoningViewItem? reasoning,
        OpenCodeOriginalPromptViewItem? originalPrompt,
        OpenCodeToolDetailViewItem? tool,
        OpenCodeCompactionMarkerViewItem? compaction,
        OpenCodeSessionReference? childSession,
        OpenCodeExternalTargetViewItem? file,
        OpenCodeTranscriptTodoBlockViewItem? todoBlock,
        OpenCodeTranscriptActivityRowViewItem? activityRow,
        bool hostsMessageActionCluster,
        bool allowsGranularActions = true)
    {
        Key = key;
        MessageId = messageId;
        Kind = kind;
        TextBlocks = textBlocks;
        RenderedTextBlocks = OpenCodeTextBlockViewItem.CreateSelectableRenderBlocks(textBlocks);
        TextForCopy = textForCopy;
        Working = working;
        CompactionSummary = compactionSummary;
        GeneratedContext = generatedContext;
        Reasoning = reasoning;
        OriginalPrompt = originalPrompt;
        Tool = tool;
        Compaction = compaction;
        ChildSession = childSession;
        File = file;
        TodoBlock = todoBlock;
        ActivityRow = activityRow;
        HostsMessageActionCluster = hostsMessageActionCluster;
        AllowsGranularActions = allowsGranularActions;
    }
    public string Key { get; }
    public string MessageId { get; }
    public OpenCodeTranscriptBlockKind Kind { get; }
    public IReadOnlyList<OpenCodeTextBlockViewItem> TextBlocks { get; }
    public IReadOnlyList<OpenCodeTextBlockViewItem> RenderedTextBlocks { get; }
    public string? TextForCopy { get; }
    public OpenCodeWorkingSpanViewItem? Working { get; }
    public OpenCodeCompactionSummaryViewItem? CompactionSummary { get; }
    public OpenCodeGeneratedContextViewItem? GeneratedContext { get; }
    public OpenCodeReasoningViewItem? Reasoning { get; }
    public OpenCodeOriginalPromptViewItem? OriginalPrompt { get; }
    public OpenCodeToolDetailViewItem? Tool { get; }
    public OpenCodeCompactionMarkerViewItem? Compaction { get; }
    public OpenCodeSessionReference? ChildSession { get; }
    public OpenCodeExternalTargetViewItem? File { get; }
    public OpenCodeTranscriptTodoBlockViewItem? TodoBlock { get; }
    public OpenCodeTranscriptActivityRowViewItem? ActivityRow { get; }
    public bool HostsMessageActionCluster { get; }
    public bool AllowsGranularActions { get; }
    public bool IsWorking => Kind == OpenCodeTranscriptBlockKind.Working;
    public bool IsCompactionSummary => Kind == OpenCodeTranscriptBlockKind.CompactionSummary;
    public bool IsGeneratedContext => Kind == OpenCodeTranscriptBlockKind.GeneratedContext;
    public bool IsText => Kind == OpenCodeTranscriptBlockKind.Text;
    public bool IsReasoning => Kind == OpenCodeTranscriptBlockKind.Reasoning;
    public bool IsOriginalPrompt => Kind == OpenCodeTranscriptBlockKind.OriginalPrompt;
    public bool IsTool => Kind == OpenCodeTranscriptBlockKind.Tool;
    public bool IsCompaction => Kind == OpenCodeTranscriptBlockKind.Compaction;
    public bool IsChildSession => Kind == OpenCodeTranscriptBlockKind.ChildSession;
    public bool IsFile => Kind == OpenCodeTranscriptBlockKind.File;
    public bool IsProtocolNotice => Kind == OpenCodeTranscriptBlockKind.ProtocolNotice;
    public bool IsPromptError => Kind == OpenCodeTranscriptBlockKind.PromptError;
    public bool IsPromptInterrupted => Kind == OpenCodeTranscriptBlockKind.PromptInterrupted;
    public bool IsTodoBlock => Kind == OpenCodeTranscriptBlockKind.TodoBlock;
    public bool IsActivityRow => Kind == OpenCodeTranscriptBlockKind.ActivityRow;
    public string ProtocolNoticeText => TextBlocks.Count > 0 ? TextBlocks[0].DisplayText : string.Empty;
    public string TerminalNoticeText => TextBlocks.Count > 0 ? TextBlocks[0].DisplayText : string.Empty;
    public bool CanCopyText => (IsText || IsGeneratedContext) && !string.IsNullOrWhiteSpace(TextForCopy);
    public OpenCodeTranscriptBlockViewItem WithMessageActionClusterHost()
    {
        if (HostsMessageActionCluster)
        {
            return this;
        }
        return new OpenCodeTranscriptBlockViewItem(Key, MessageId, Kind, TextBlocks, TextForCopy, Working, CompactionSummary, GeneratedContext, Reasoning, OriginalPrompt, Tool, Compaction, ChildSession, File, TodoBlock, ActivityRow, true, AllowsGranularActions);
    }
    public static OpenCodeTranscriptBlockViewItem CreateWorking(string workId, OpenCodeWorkingSpanViewItem working)
    {
        return new OpenCodeTranscriptBlockViewItem(OpenCodeTranscriptProjectionKeys.CreateWorkingBlockKey(workId), workId, OpenCodeTranscriptBlockKind.Working, Array.Empty<OpenCodeTextBlockViewItem>(), null, working, null, null, null, null, null, null, null, null, null, null, false);
    }
    public static OpenCodeTranscriptBlockViewItem CreateCompactionSummary(string messageId, OpenCodeCompactionSummaryViewItem summary)
    {
        return new OpenCodeTranscriptBlockViewItem(OpenCodeTranscriptProjectionKeys.CreateCompactionSummaryBlockKey(messageId), messageId, OpenCodeTranscriptBlockKind.CompactionSummary, Array.Empty<OpenCodeTextBlockViewItem>(), null, null, summary, null, null, null, null, null, null, null, null, null, false);
    }
    public static OpenCodeTranscriptBlockViewItem CreateGeneratedContext(string messageId, int ordinal, OpenCodeGeneratedContextViewItem generatedContext)
    {
        return new OpenCodeTranscriptBlockViewItem(OpenCodeTranscriptProjectionKeys.CreateGeneratedContextBlockKey(messageId, ordinal), messageId, OpenCodeTranscriptBlockKind.GeneratedContext, Array.Empty<OpenCodeTextBlockViewItem>(), generatedContext.FullText, null, null, generatedContext, null, null, null, null, null, null, null, null, false);
    }
    public static OpenCodeTranscriptBlockViewItem CreateText(string messageId, int ordinal, IReadOnlyList<OpenCodeTextBlockViewItem> textBlocks, string text)
    {
        return new OpenCodeTranscriptBlockViewItem(OpenCodeTranscriptProjectionKeys.CreateTextBlockKey(messageId, ordinal), messageId, OpenCodeTranscriptBlockKind.Text, textBlocks, text, null, null, null, null, null, null, null, null, null, null, null, false);
    }
    public static OpenCodeTranscriptBlockViewItem CreateReasoning(string messageId, int ordinal, OpenCodeReasoningViewItem reasoning)
    {
        return new OpenCodeTranscriptBlockViewItem(OpenCodeTranscriptProjectionKeys.CreateReasoningBlockKey(messageId, ordinal), messageId, OpenCodeTranscriptBlockKind.Reasoning, Array.Empty<OpenCodeTextBlockViewItem>(), null, null, null, null, reasoning, null, null, null, null, null, null, null, false);
    }
    public static OpenCodeTranscriptBlockViewItem CreateOriginalPrompt(string messageId, OpenCodeOriginalPromptViewItem originalPrompt)
    {
        return new OpenCodeTranscriptBlockViewItem(OpenCodeTranscriptProjectionKeys.CreateOriginalPromptBlockKey(messageId), messageId, OpenCodeTranscriptBlockKind.OriginalPrompt, Array.Empty<OpenCodeTextBlockViewItem>(), null, null, null, null, null, originalPrompt, null, null, null, null, null, null, false);
    }
    public static OpenCodeTranscriptBlockViewItem CreateTool(string messageId, OpenCodeToolDetailViewItem tool)
    {
        return new OpenCodeTranscriptBlockViewItem(tool.ExpansionKey, messageId, OpenCodeTranscriptBlockKind.Tool, Array.Empty<OpenCodeTextBlockViewItem>(), null, null, null, null, null, null, tool, null, null, null, null, null, false);
    }
    public static OpenCodeTranscriptBlockViewItem CreateCompaction(string messageId, int ordinal, OpenCodeCompactionMarkerViewItem compaction)
    {
        return new OpenCodeTranscriptBlockViewItem(OpenCodeTranscriptProjectionKeys.CreateCompactionBlockKey(messageId, ordinal), messageId, OpenCodeTranscriptBlockKind.Compaction, Array.Empty<OpenCodeTextBlockViewItem>(), null, null, null, null, null, null, null, compaction, null, null, null, null, false);
    }
    public static OpenCodeTranscriptBlockViewItem CreateChildSession(string messageId, OpenCodeSessionReference childSession, bool allowsGranularActions = true)
    {
        return new OpenCodeTranscriptBlockViewItem(OpenCodeTranscriptProjectionKeys.CreateChildSessionBlockKey(messageId, childSession.SessionId), messageId, OpenCodeTranscriptBlockKind.ChildSession, Array.Empty<OpenCodeTextBlockViewItem>(), null, null, null, null, null, null, null, null, childSession, null, null, null, false, allowsGranularActions);
    }
    public static OpenCodeTranscriptBlockViewItem CreateFile(string messageId, int ordinal, OpenCodeExternalTargetViewItem file, bool allowsGranularActions = true)
    {
        return new OpenCodeTranscriptBlockViewItem(OpenCodeTranscriptProjectionKeys.CreateFileBlockKey(messageId, ordinal), messageId, OpenCodeTranscriptBlockKind.File, Array.Empty<OpenCodeTextBlockViewItem>(), null, null, null, null, null, null, null, null, null, file, null, null, false, allowsGranularActions);
    }
    public static OpenCodeTranscriptBlockViewItem CreateProtocolNotice(string messageId, string text)
    {
        return new OpenCodeTranscriptBlockViewItem(OpenCodeTranscriptProjectionKeys.CreateProtocolNoticeBlockKey(messageId), messageId, OpenCodeTranscriptBlockKind.ProtocolNotice, [OpenCodeTextBlockViewItem.CreateParagraph(messageId, text)], null, null, null, null, null, null, null, null, null, null, null, null, false);
    }
    public static OpenCodeTranscriptBlockViewItem CreatePromptError(string messageId, int ordinal, string text)
    {
        return new OpenCodeTranscriptBlockViewItem($"{OpenCodeTranscriptProjectionKeys.CreateTextBlockKey(messageId, ordinal)}:prompt-error", messageId, OpenCodeTranscriptBlockKind.PromptError, [OpenCodeTextBlockViewItem.CreateParagraph(messageId, text)], text, null, null, null, null, null, null, null, null, null, null, null, false);
    }
    public static OpenCodeTranscriptBlockViewItem CreatePromptInterrupted(string messageId, int ordinal, string text)
    {
        return new OpenCodeTranscriptBlockViewItem($"{OpenCodeTranscriptProjectionKeys.CreateTextBlockKey(messageId, ordinal)}:prompt-interrupted", messageId, OpenCodeTranscriptBlockKind.PromptInterrupted, [OpenCodeTextBlockViewItem.CreateParagraph(messageId, text)], text, null, null, null, null, null, null, null, null, null, null, null, false);
    }
    public static OpenCodeTranscriptBlockViewItem CreateTodoBlock(string messageId, OpenCodeTranscriptTodoBlockViewItem todoBlock)
    {
        return new OpenCodeTranscriptBlockViewItem(OpenCodeTranscriptProjectionKeys.CreateTodoBlockKey(messageId), messageId, OpenCodeTranscriptBlockKind.TodoBlock, Array.Empty<OpenCodeTextBlockViewItem>(), todoBlock.CopyText, null, null, null, null, null, null, null, null, null, todoBlock, null, false);
    }
    public static OpenCodeTranscriptBlockViewItem CreateActivityRow(string messageId, OpenCodeTranscriptActivityRowViewItem activityRow)
    {
        return new OpenCodeTranscriptBlockViewItem(OpenCodeTranscriptProjectionKeys.CreateActivityBlockKey(messageId), messageId, OpenCodeTranscriptBlockKind.ActivityRow, Array.Empty<OpenCodeTextBlockViewItem>(), activityRow.DisplayText, null, null, null, null, null, null, null, null, null, null, activityRow, false);
    }
}
internal sealed record OpenCodeWorkingSpanMessagePart(IReadOnlyList<OpenCodeMessage> Messages) : OpenCodeMessagePart;
internal sealed record OpenCodeOriginalPromptMessagePart(string SourceMessageId, string Text, bool IsDisplayOnlyFallback) : OpenCodeMessagePart;
internal sealed record OpenCodeCompactionSummaryMessagePart(
    string SummaryPreview,
    OpenCodeCompactionRegionDescriptor? Descriptor) : OpenCodeMessagePart;
internal sealed record OpenCodeTodoBlockMessagePart(IReadOnlyList<OpenCodeTodoItem> Items) : OpenCodeMessagePart;
internal sealed record OpenCodeActivityRowMessagePart(string Kind, string Title, string StatusText, string? DetailText) : OpenCodeMessagePart;
internal sealed record OpenCodeTranscriptTodoBlockViewItem(IReadOnlyList<OpenCodeTranscriptTodoLineViewItem> Items)
{
    public string HeaderText => "# Todos";
    public string AutomationName => "Todos";
    public string AutomationHelpText => Items.Count == 1 ? "1 read-only todo item" : $"{Items.Count} read-only todo items";
    public string CopyText => string.Join(Environment.NewLine, new[] { HeaderText }.Concat(Items.Select(item => item.DisplayText)));

    public static OpenCodeTranscriptTodoBlockViewItem Create(IReadOnlyList<OpenCodeTodoItem> items)
    {
        return new OpenCodeTranscriptTodoBlockViewItem(items.Select(OpenCodeTranscriptTodoLineViewItem.Create).ToArray());
    }
}
internal sealed record OpenCodeTranscriptTodoLineViewItem(string MarkerText, string Content, string? StatusSuffix, bool IsCompleted)
{
    public string DisplayText => string.IsNullOrWhiteSpace(StatusSuffix) ? $"{MarkerText} {Content}" : $"{MarkerText} {Content} {StatusSuffix}";
    public string AutomationHelpText => string.IsNullOrWhiteSpace(StatusSuffix) ? Content : $"{Content} {StatusSuffix}";

    public static OpenCodeTranscriptTodoLineViewItem Create(OpenCodeTodoItem item)
    {
        var marker = item.Status switch
        {
            OpenCodeTodoStatus.Completed => "[✓]",
            OpenCodeTodoStatus.InProgress => "[•]",
            _ => "[ ]",
        };
        var suffix = item.Status switch
        {
            OpenCodeTodoStatus.Cancelled => "(cancelled)",
            OpenCodeTodoStatus.Failed => "(failed)",
            OpenCodeTodoStatus.Unknown => string.IsNullOrWhiteSpace(item.RawStatus) ? "(unknown)" : $"({item.RawStatus.Trim()})",
            _ => null,
        };
        var content = string.IsNullOrWhiteSpace(item.Content) ? "Untitled todo" : item.Content.Trim();
        return new OpenCodeTranscriptTodoLineViewItem(marker, content, suffix, item.Status == OpenCodeTodoStatus.Completed);
    }
}
internal sealed record OpenCodeTranscriptActivityRowViewItem(string Kind, string Title, string StatusText, string? DetailText)
{
    public string AutomationName => "Active work";
    public string AutomationHelpText => string.IsNullOrWhiteSpace(DetailText)
        ? $"{Kind}: {Title} {StatusText}"
        : $"{Kind}: {Title} {StatusText}. {DetailText}";
    public string DisplayText => string.IsNullOrWhiteSpace(DetailText)
        ? $"Active work: {Title} ({StatusText})"
        : $"Active work: {Title} — {DetailText} ({StatusText})";
}
