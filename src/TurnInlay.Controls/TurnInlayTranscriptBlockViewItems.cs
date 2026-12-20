using System.Collections.ObjectModel;
using TurnInlay.Core;
namespace TurnInlay.Controls;
internal enum TurnInlayTranscriptBlockKind
{
    Working,
    CompactionSummary,
    GeneratedContext,
    Text,
    Reasoning,
    Tool,
    Compaction,
    ChildSession,
    File,
    ProtocolNotice,
    PromptError,
    PromptInterrupted,
}
internal sealed class TurnInlayTranscriptBlockViewItem
{
    private TurnInlayTranscriptBlockViewItem(
        string key,
        string messageId,
        TurnInlayTranscriptBlockKind kind,
        IReadOnlyList<TurnInlayTextBlockViewItem> textBlocks,
        string? textForCopy,
        TurnInlayWorkingSpanViewItem? working,
        TurnInlayCompactionSummaryViewItem? compactionSummary,
        TurnInlayGeneratedContextViewItem? generatedContext,
        TurnInlayReasoningViewItem? reasoning,
        TurnInlayToolDetailViewItem? tool,
        TurnInlayCompactionMarkerViewItem? compaction,
        TurnInlaySessionReference? childSession,
        TurnInlayExternalTargetViewItem? file,
        bool hostsMessageActionCluster,
        bool allowsGranularActions = true,
        string? noticeTitle = null,
        bool usesMarkdown = false,
        IReadOnlyList<TurnInlayTextBlockViewItem>? renderedTextBlocks = null)
    {
        Key = key;
        MessageId = messageId;
        Kind = kind;
        TextBlocks = textBlocks;
        RenderedTextBlocks = renderedTextBlocks ?? TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(textBlocks);
        TextForCopy = textForCopy;
        Working = working;
        CompactionSummary = compactionSummary;
        GeneratedContext = generatedContext;
        Reasoning = reasoning;
        Tool = tool;
        Compaction = compaction;
        ChildSession = childSession;
        File = file;
        HostsMessageActionCluster = hostsMessageActionCluster;
        AllowsGranularActions = allowsGranularActions;
        NoticeTitle = noticeTitle ?? (kind == TurnInlayTranscriptBlockKind.PromptInterrupted ? "Interrupted" : "Prompt failed");
        UsesMarkdown = usesMarkdown;
    }
    public string Key { get; }
    public string MessageId { get; }
    public TurnInlayTranscriptBlockKind Kind { get; }
    public IReadOnlyList<TurnInlayTextBlockViewItem> TextBlocks { get; }
    public IReadOnlyList<TurnInlayTextBlockViewItem> RenderedTextBlocks { get; private set; }
    // Called before binding a new adapter. Its selectable islands are admitted one
    // at a time by the owning presentation operation, not a synchronous Items reset.
    internal (ObservableCollection<TurnInlayTextBlockViewItem> Target, IReadOnlyList<TurnInlayTextBlockViewItem> Content) StageText()
    {
        var content = RenderedTextBlocks;
        var target = new ObservableCollection<TurnInlayTextBlockViewItem>();
        RenderedTextBlocks = target;
        return (target, content);
    }
    public string? TextForCopy { get; }
    public TurnInlayWorkingSpanViewItem? Working { get; }
    public TurnInlayCompactionSummaryViewItem? CompactionSummary { get; }
    public TurnInlayGeneratedContextViewItem? GeneratedContext { get; }
    public TurnInlayReasoningViewItem? Reasoning { get; }
    public TurnInlayToolDetailViewItem? Tool { get; }
    public TurnInlayCompactionMarkerViewItem? Compaction { get; }
    public TurnInlaySessionReference? ChildSession { get; }
    public TurnInlayExternalTargetViewItem? File { get; }
    public bool HostsMessageActionCluster { get; }
    public bool AllowsGranularActions { get; }
    internal bool UsesMarkdown { get; }
    public bool IsWorking => Kind == TurnInlayTranscriptBlockKind.Working;
    public bool IsCompactionSummary => Kind == TurnInlayTranscriptBlockKind.CompactionSummary;
    public bool IsGeneratedContext => Kind == TurnInlayTranscriptBlockKind.GeneratedContext;
    public bool IsText => Kind == TurnInlayTranscriptBlockKind.Text;
    public bool IsReasoning => Kind == TurnInlayTranscriptBlockKind.Reasoning;
    public bool IsTool => Kind == TurnInlayTranscriptBlockKind.Tool;
    public bool IsCompaction => Kind == TurnInlayTranscriptBlockKind.Compaction;
    public bool IsChildSession => Kind == TurnInlayTranscriptBlockKind.ChildSession;
    public bool IsFile => Kind == TurnInlayTranscriptBlockKind.File;
    public bool IsProtocolNotice => Kind == TurnInlayTranscriptBlockKind.ProtocolNotice;
    public bool IsPromptError => Kind == TurnInlayTranscriptBlockKind.PromptError;
    public bool IsPromptInterrupted => Kind == TurnInlayTranscriptBlockKind.PromptInterrupted;
    public string ProtocolNoticeText => TextBlocks.Count > 0 ? TextBlocks[0].DisplayText : string.Empty;
    public string TerminalNoticeText => TextBlocks.Count > 0 ? TextBlocks[0].DisplayText : string.Empty;
    public string NoticeTitle { get; }
    public string NoticeAutomationText => $"{NoticeTitle}. {TerminalNoticeText}";
    public bool CanCopyText => (IsText || IsGeneratedContext) && !string.IsNullOrWhiteSpace(TextForCopy);
    public TurnInlayTranscriptBlockViewItem WithMessageActionClusterHost()
    {
        if (HostsMessageActionCluster)
        {
            return this;
        }
        return new TurnInlayTranscriptBlockViewItem(Key, MessageId, Kind, TextBlocks, TextForCopy, Working, CompactionSummary, GeneratedContext, Reasoning, Tool, Compaction, ChildSession, File, true, AllowsGranularActions, NoticeTitle, UsesMarkdown, RenderedTextBlocks);
    }
    internal TurnInlayTranscriptBlockViewItem WithTextBlocks(IReadOnlyList<TurnInlayTextBlockViewItem> textBlocks) =>
        new(Key, MessageId, Kind, textBlocks, TextForCopy, Working, CompactionSummary, GeneratedContext,
            Reasoning, Tool, Compaction, ChildSession, File, HostsMessageActionCluster, AllowsGranularActions,
            NoticeTitle, UsesMarkdown);
    public static TurnInlayTranscriptBlockViewItem CreateWorking(string workId, TurnInlayWorkingSpanViewItem working)
    {
        return new TurnInlayTranscriptBlockViewItem(TurnInlayTranscriptProjectionKeys.CreateWorkingBlockKey(workId), workId, TurnInlayTranscriptBlockKind.Working, Array.Empty<TurnInlayTextBlockViewItem>(), null, working, null, null, null, null, null, null, null, false);
    }
    public static TurnInlayTranscriptBlockViewItem CreateCompactionSummary(string messageId, TurnInlayCompactionSummaryViewItem summary)
    {
        return new TurnInlayTranscriptBlockViewItem(TurnInlayTranscriptProjectionKeys.CreateCompactionSummaryBlockKey(messageId), messageId, TurnInlayTranscriptBlockKind.CompactionSummary, Array.Empty<TurnInlayTextBlockViewItem>(), null, null, summary, null, null, null, null, null, null, false);
    }
    public static TurnInlayTranscriptBlockViewItem CreateGeneratedContext(string messageId, int ordinal, TurnInlayGeneratedContextViewItem generatedContext)
    {
        return new TurnInlayTranscriptBlockViewItem(TurnInlayTranscriptProjectionKeys.CreateGeneratedContextBlockKey(messageId, ordinal), messageId, TurnInlayTranscriptBlockKind.GeneratedContext, Array.Empty<TurnInlayTextBlockViewItem>(), generatedContext.FullText, null, null, generatedContext, null, null, null, null, null, false);
    }
    public static TurnInlayTranscriptBlockViewItem CreateText(string messageId, int ordinal, IReadOnlyList<TurnInlayTextBlockViewItem> textBlocks, string text, bool allowsGranularActions = true, bool usesMarkdown = false, IReadOnlyList<TurnInlayTextBlockViewItem>? renderedTextBlocks = null)
    {
        return new TurnInlayTranscriptBlockViewItem(TurnInlayTranscriptProjectionKeys.CreateTextBlockKey(messageId, ordinal), messageId, TurnInlayTranscriptBlockKind.Text, textBlocks, text, null, null, null, null, null, null, null, null, false, allowsGranularActions, usesMarkdown: usesMarkdown, renderedTextBlocks: renderedTextBlocks);
    }
    public static TurnInlayTranscriptBlockViewItem CreateReasoning(string messageId, int ordinal, TurnInlayReasoningViewItem reasoning)
    {
        return new TurnInlayTranscriptBlockViewItem(TurnInlayTranscriptProjectionKeys.CreateReasoningBlockKey(messageId, ordinal), messageId, TurnInlayTranscriptBlockKind.Reasoning, Array.Empty<TurnInlayTextBlockViewItem>(), null, null, null, null, reasoning, null, null, null, null, false);
    }
    public static TurnInlayTranscriptBlockViewItem CreateTool(string messageId, TurnInlayToolDetailViewItem tool)
    {
        return new TurnInlayTranscriptBlockViewItem(tool.ExpansionKey, messageId, TurnInlayTranscriptBlockKind.Tool, Array.Empty<TurnInlayTextBlockViewItem>(), null, null, null, null, null, tool, null, null, null, false);
    }
    public static TurnInlayTranscriptBlockViewItem CreateCompaction(string messageId, int ordinal, TurnInlayCompactionMarkerViewItem compaction)
    {
        return new TurnInlayTranscriptBlockViewItem(TurnInlayTranscriptProjectionKeys.CreateCompactionBlockKey(messageId, ordinal), messageId, TurnInlayTranscriptBlockKind.Compaction, Array.Empty<TurnInlayTextBlockViewItem>(), null, null, null, null, null, null, compaction, null, null, false);
    }
    public static TurnInlayTranscriptBlockViewItem CreateChildSession(string messageId, TurnInlaySessionReference childSession, bool allowsGranularActions = true)
    {
        return new TurnInlayTranscriptBlockViewItem(TurnInlayTranscriptProjectionKeys.CreateChildSessionBlockKey(messageId, childSession.SessionId), messageId, TurnInlayTranscriptBlockKind.ChildSession, Array.Empty<TurnInlayTextBlockViewItem>(), null, null, null, null, null, null, null, childSession, null, false, allowsGranularActions);
    }
    public static TurnInlayTranscriptBlockViewItem CreateFile(string messageId, int ordinal, TurnInlayExternalTargetViewItem file, bool allowsGranularActions = true)
    {
        return new TurnInlayTranscriptBlockViewItem(TurnInlayTranscriptProjectionKeys.CreateFileBlockKey(messageId, ordinal), messageId, TurnInlayTranscriptBlockKind.File, Array.Empty<TurnInlayTextBlockViewItem>(), null, null, null, null, null, null, null, null, file, false, allowsGranularActions);
    }
    public static TurnInlayTranscriptBlockViewItem CreateProtocolNotice(string messageId, string text)
    {
        return new TurnInlayTranscriptBlockViewItem(TurnInlayTranscriptProjectionKeys.CreateProtocolNoticeBlockKey(messageId), messageId, TurnInlayTranscriptBlockKind.ProtocolNotice, [TurnInlayTextBlockViewItem.CreateParagraph(messageId, text)], null, null, null, null, null, null, null, null, null, false);
    }
    public static TurnInlayTranscriptBlockViewItem CreatePromptError(string messageId, int ordinal, string text)
    {
        return new TurnInlayTranscriptBlockViewItem($"{TurnInlayTranscriptProjectionKeys.CreateTextBlockKey(messageId, ordinal)}:prompt-error", messageId, TurnInlayTranscriptBlockKind.PromptError, [TurnInlayTextBlockViewItem.CreateParagraph(messageId, text)], text, null, null, null, null, null, null, null, null, false);
    }
    public static TurnInlayTranscriptBlockViewItem CreateProviderNotice(string messageId, string key, string title, string text, bool interrupted = false)
    {
        return new TurnInlayTranscriptBlockViewItem(key, messageId,
            interrupted ? TurnInlayTranscriptBlockKind.PromptInterrupted : TurnInlayTranscriptBlockKind.PromptError,
            [TurnInlayTextBlockViewItem.CreateParagraph(messageId, text)], text,
            null, null, null, null, null, null, null, null, false, noticeTitle: title);
    }
    public static TurnInlayTranscriptBlockViewItem CreatePromptInterrupted(string messageId, int ordinal, string text)
    {
        return new TurnInlayTranscriptBlockViewItem($"{TurnInlayTranscriptProjectionKeys.CreateTextBlockKey(messageId, ordinal)}:prompt-interrupted", messageId, TurnInlayTranscriptBlockKind.PromptInterrupted, [TurnInlayTextBlockViewItem.CreateParagraph(messageId, text)], text, null, null, null, null, null, null, null, null, false);
    }
}
internal sealed record TurnInlayWorkingSpanMessagePart(IReadOnlyList<TurnInlayMessage> Messages) : TurnInlayMessagePart
{
    public string DisplayText { get; init; } = "Working";
}
// Ephemeral projection only: source identity and ordinals stay with the physical message.
internal sealed record TurnInlayRetrySegmentMessagePart(
    TurnInlayMessage Source, int Start, int End, TurnInlayRetryMessagePart? Preceding) : TurnInlayMessagePart;
internal sealed record TurnInlayCompactionSummaryMessagePart(
    string SummaryPreview,
    TurnInlayCompactionRegionDescriptor? Descriptor) : TurnInlayMessagePart;
internal sealed record TurnInlayTranscriptTodoBlockViewItem(IReadOnlyList<TurnInlayTranscriptTodoLineViewItem> Items)
{
    public string HeaderText => "# Todos";
    public string AutomationName => "Todos";
    public string AutomationHelpText => Items.Count == 1 ? "1 read-only todo item" : $"{Items.Count} read-only todo items";
    public string CopyText => string.Join(Environment.NewLine, new[] { HeaderText }.Concat(Items.Select(item => item.DisplayText)));

    public static TurnInlayTranscriptTodoBlockViewItem Create(IReadOnlyList<TurnInlayTodoItem> items)
    {
        return new TurnInlayTranscriptTodoBlockViewItem(items.Select(TurnInlayTranscriptTodoLineViewItem.Create).ToArray());
    }
}
internal sealed record TurnInlayTranscriptTodoLineViewItem(string MarkerText, string Content, string? StatusSuffix, bool IsCompleted)
{
    public string DisplayText => string.IsNullOrWhiteSpace(StatusSuffix) ? $"{MarkerText} {Content}" : $"{MarkerText} {Content} {StatusSuffix}";
    public string AutomationHelpText => string.IsNullOrWhiteSpace(StatusSuffix) ? Content : $"{Content} {StatusSuffix}";

    public static TurnInlayTranscriptTodoLineViewItem Create(TurnInlayTodoItem item)
    {
        var marker = item.Status switch
        {
            TurnInlayTodoStatus.Completed => "[✓]",
            TurnInlayTodoStatus.InProgress => "[•]",
            _ => "[ ]",
        };
        var suffix = item.Status switch
        {
            TurnInlayTodoStatus.Cancelled => "(cancelled)",
            TurnInlayTodoStatus.Failed => "(failed)",
            TurnInlayTodoStatus.Unknown => string.IsNullOrWhiteSpace(item.RawStatus) ? "(unknown)" : $"({item.RawStatus.Trim()})",
            _ => null,
        };
        var content = string.IsNullOrWhiteSpace(item.Content) ? "Untitled todo" : item.Content.Trim();
        return new TurnInlayTranscriptTodoLineViewItem(marker, content, suffix, item.Status == TurnInlayTodoStatus.Completed);
    }
}
