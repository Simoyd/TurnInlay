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
        bool hostsMessageActionCluster)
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
        HostsMessageActionCluster = hostsMessageActionCluster;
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
    public bool HostsMessageActionCluster { get; }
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
    public string ProtocolNoticeText => TextBlocks.Count > 0 ? TextBlocks[0].DisplayText : string.Empty;
    public string TerminalNoticeText => TextBlocks.Count > 0 ? TextBlocks[0].DisplayText : string.Empty;
    public bool CanCopyText => (IsText || IsGeneratedContext) && !string.IsNullOrWhiteSpace(TextForCopy);
    public OpenCodeTranscriptBlockViewItem WithMessageActionClusterHost()
    {
        if (HostsMessageActionCluster)
        {
            return this;
        }
        return new OpenCodeTranscriptBlockViewItem(Key, MessageId, Kind, TextBlocks, TextForCopy, Working, CompactionSummary, GeneratedContext, Reasoning, OriginalPrompt, Tool, Compaction, ChildSession, File, true);
    }
    public static OpenCodeTranscriptBlockViewItem CreateWorking(string workId, OpenCodeWorkingSpanViewItem working)
    {
        return new OpenCodeTranscriptBlockViewItem(OpenCodeTranscriptProjectionKeys.CreateWorkingBlockKey(workId), workId, OpenCodeTranscriptBlockKind.Working, Array.Empty<OpenCodeTextBlockViewItem>(), null, working, null, null, null, null, null, null, null, null, false);
    }
    public static OpenCodeTranscriptBlockViewItem CreateCompactionSummary(string messageId, OpenCodeCompactionSummaryViewItem summary)
    {
        return new OpenCodeTranscriptBlockViewItem(OpenCodeTranscriptProjectionKeys.CreateCompactionSummaryBlockKey(messageId), messageId, OpenCodeTranscriptBlockKind.CompactionSummary, Array.Empty<OpenCodeTextBlockViewItem>(), null, null, summary, null, null, null, null, null, null, null, false);
    }
    public static OpenCodeTranscriptBlockViewItem CreateGeneratedContext(string messageId, int ordinal, OpenCodeGeneratedContextViewItem generatedContext)
    {
        return new OpenCodeTranscriptBlockViewItem(OpenCodeTranscriptProjectionKeys.CreateGeneratedContextBlockKey(messageId, ordinal), messageId, OpenCodeTranscriptBlockKind.GeneratedContext, Array.Empty<OpenCodeTextBlockViewItem>(), generatedContext.FullText, null, null, generatedContext, null, null, null, null, null, null, false);
    }
    public static OpenCodeTranscriptBlockViewItem CreateText(string messageId, int ordinal, IReadOnlyList<OpenCodeTextBlockViewItem> textBlocks, string text)
    {
        return new OpenCodeTranscriptBlockViewItem(OpenCodeTranscriptProjectionKeys.CreateTextBlockKey(messageId, ordinal), messageId, OpenCodeTranscriptBlockKind.Text, textBlocks, text, null, null, null, null, null, null, null, null, null, false);
    }
    public static OpenCodeTranscriptBlockViewItem CreateReasoning(string messageId, int ordinal, OpenCodeReasoningViewItem reasoning)
    {
        return new OpenCodeTranscriptBlockViewItem(OpenCodeTranscriptProjectionKeys.CreateReasoningBlockKey(messageId, ordinal), messageId, OpenCodeTranscriptBlockKind.Reasoning, Array.Empty<OpenCodeTextBlockViewItem>(), null, null, null, null, reasoning, null, null, null, null, null, false);
    }
    public static OpenCodeTranscriptBlockViewItem CreateOriginalPrompt(string messageId, OpenCodeOriginalPromptViewItem originalPrompt)
    {
        return new OpenCodeTranscriptBlockViewItem(OpenCodeTranscriptProjectionKeys.CreateOriginalPromptBlockKey(messageId), messageId, OpenCodeTranscriptBlockKind.OriginalPrompt, Array.Empty<OpenCodeTextBlockViewItem>(), null, null, null, null, null, originalPrompt, null, null, null, null, false);
    }
    public static OpenCodeTranscriptBlockViewItem CreateTool(string messageId, OpenCodeToolDetailViewItem tool)
    {
        return new OpenCodeTranscriptBlockViewItem(tool.ExpansionKey, messageId, OpenCodeTranscriptBlockKind.Tool, Array.Empty<OpenCodeTextBlockViewItem>(), null, null, null, null, null, null, tool, null, null, null, false);
    }
    public static OpenCodeTranscriptBlockViewItem CreateCompaction(string messageId, int ordinal, OpenCodeCompactionMarkerViewItem compaction)
    {
        return new OpenCodeTranscriptBlockViewItem(OpenCodeTranscriptProjectionKeys.CreateCompactionBlockKey(messageId, ordinal), messageId, OpenCodeTranscriptBlockKind.Compaction, Array.Empty<OpenCodeTextBlockViewItem>(), null, null, null, null, null, null, null, compaction, null, null, false);
    }
    public static OpenCodeTranscriptBlockViewItem CreateChildSession(string messageId, OpenCodeSessionReference childSession)
    {
        return new OpenCodeTranscriptBlockViewItem(OpenCodeTranscriptProjectionKeys.CreateChildSessionBlockKey(messageId, childSession.SessionId), messageId, OpenCodeTranscriptBlockKind.ChildSession, Array.Empty<OpenCodeTextBlockViewItem>(), null, null, null, null, null, null, null, null, childSession, null, false);
    }
    public static OpenCodeTranscriptBlockViewItem CreateFile(string messageId, int ordinal, OpenCodeExternalTargetViewItem file)
    {
        return new OpenCodeTranscriptBlockViewItem(OpenCodeTranscriptProjectionKeys.CreateFileBlockKey(messageId, ordinal), messageId, OpenCodeTranscriptBlockKind.File, Array.Empty<OpenCodeTextBlockViewItem>(), null, null, null, null, null, null, null, null, null, file, false);
    }
    public static OpenCodeTranscriptBlockViewItem CreateProtocolNotice(string messageId, string text)
    {
        return new OpenCodeTranscriptBlockViewItem(OpenCodeTranscriptProjectionKeys.CreateProtocolNoticeBlockKey(messageId), messageId, OpenCodeTranscriptBlockKind.ProtocolNotice, [OpenCodeTextBlockViewItem.CreateParagraph(messageId, text)], null, null, null, null, null, null, null, null, null, null, false);
    }
    public static OpenCodeTranscriptBlockViewItem CreatePromptError(string messageId, int ordinal, string text)
    {
        return new OpenCodeTranscriptBlockViewItem($"{OpenCodeTranscriptProjectionKeys.CreateTextBlockKey(messageId, ordinal)}:prompt-error", messageId, OpenCodeTranscriptBlockKind.PromptError, [OpenCodeTextBlockViewItem.CreateParagraph(messageId, text)], text, null, null, null, null, null, null, null, null, null, false);
    }
    public static OpenCodeTranscriptBlockViewItem CreatePromptInterrupted(string messageId, int ordinal, string text)
    {
        return new OpenCodeTranscriptBlockViewItem($"{OpenCodeTranscriptProjectionKeys.CreateTextBlockKey(messageId, ordinal)}:prompt-interrupted", messageId, OpenCodeTranscriptBlockKind.PromptInterrupted, [OpenCodeTextBlockViewItem.CreateParagraph(messageId, text)], text, null, null, null, null, null, null, null, null, null, false);
    }
}
internal sealed record OpenCodeWorkingSpanMessagePart(IReadOnlyList<OpenCodeMessage> Messages) : OpenCodeMessagePart;
internal sealed record OpenCodeOriginalPromptMessagePart(string SourceMessageId, string Text, bool IsDisplayOnlyFallback) : OpenCodeMessagePart;
internal sealed record OpenCodeCompactionSummaryMessagePart(
    string SummaryPreview,
    string FullSummary,
    string? RecallMarkerId,
    string? RecallTailStartMessageId,
    string SourceMessageId,
    IReadOnlyList<OpenCodeMessage> Messages) : OpenCodeMessagePart;
