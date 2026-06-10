using System.Globalization;

namespace OpenCodeAvalonia.Controls;

internal static class OpenCodeTranscriptProjectionKeys
{
    public const string SyntheticWorkingMessagePrefix = "oca-working:";
    public const string SyntheticCompactionSummaryMessagePrefix = "oca-compacted:";
    public const string SyntheticOriginalPromptMessagePrefix = "oca-original-prompt:";
    public const string SyntheticTodoBlockMessagePrefix = "oca-todos:";
    public const string SyntheticActivityMessagePrefix = "oca-activity:";

    public const string SpanPre = "pre";
    public const string SpanPost = "post";
    public const string PendingFinalOutputId = "pending";

    public const string DisplayOnlyFallbackDiagnosticKey = "Projection";
    public const string DisplayOnlyFallbackDiagnosticValue = "Display-only fallback prompt projected from archived/source content; not a real runtime message.";

    public const string CopyReasoningAction = "copy-reasoning";
    public const string CopyToolInputAction = "copy-tool-input";
    public const string CopyToolOutputAction = "copy-tool-output";
    public const string CopyToolErrorAction = "copy-tool-error";

    public static string CreateWorkingMessageId(string workId, string spanId)
    {
        return $"{SyntheticWorkingMessagePrefix}{workId}:{spanId}";
    }

    public static string CreateCompactionSummaryMessageId(string workId)
    {
        return $"{SyntheticCompactionSummaryMessagePrefix}{workId}";
    }

    public static string CreateOriginalPromptMessageId(string workId)
    {
        return $"{SyntheticOriginalPromptMessagePrefix}{workId}";
    }

    public static string CreateTodoBlockMessageId(string contextKey)
    {
        return $"{SyntheticTodoBlockMessagePrefix}{contextKey}";
    }

    public static string CreateActivityMessageId(string activityKey)
    {
        return $"{SyntheticActivityMessagePrefix}{activityKey}";
    }

    public static bool IsSyntheticWorkingMessageId(string messageId)
    {
        return messageId.StartsWith(SyntheticWorkingMessagePrefix, StringComparison.Ordinal);
    }

    public static bool IsSyntheticCompactionSummaryMessageId(string messageId)
    {
        return messageId.StartsWith(SyntheticCompactionSummaryMessagePrefix, StringComparison.Ordinal);
    }

    public static bool IsSyntheticOriginalPromptMessageId(string messageId)
    {
        return messageId.StartsWith(SyntheticOriginalPromptMessagePrefix, StringComparison.Ordinal);
    }

    public static bool IsSyntheticTodoBlockMessageId(string messageId)
    {
        return messageId.StartsWith(SyntheticTodoBlockMessagePrefix, StringComparison.Ordinal);
    }

    public static bool IsSyntheticActivityMessageId(string messageId)
    {
        return messageId.StartsWith(SyntheticActivityMessagePrefix, StringComparison.Ordinal);
    }

    public static string CreateWorkingExpansionKey(string messageId)
    {
        return $"v1:working|message:{messageId}";
    }

    public static string CreateCompactionSummaryExpansionKey(string messageId)
    {
        return $"v1:compaction-summary|message:{messageId}";
    }

    public static string CreateGeneratedContextExpansionKey(string messageId, int ordinal)
    {
        return $"v1:generated-context|message:{messageId}|part:{FormatOrdinal(ordinal)}";
    }

    public static string CreateReasoningExpansionKey(string messageId, int ordinal)
    {
        return $"v1:reasoning|message:{messageId}|part:{FormatOrdinal(ordinal)}";
    }

    public static string CreateToolCallExpansionKey(string messageId, string callId)
    {
        return $"v1:tool|message:{NormalizeMessageId(messageId)}|call:{callId}";
    }

    public static string CreateToolOrdinalExpansionKey(string messageId, int ordinal, string hash)
    {
        return $"v1:tool|message:{NormalizeMessageId(messageId)}|ordinal:{FormatOrdinal(ordinal)}|hash:{hash}";
    }

    public static bool IsPersistentExpansionKey(string? expansionKey)
    {
        return !string.IsNullOrWhiteSpace(expansionKey)
               && (expansionKey.StartsWith("v1:tool|", StringComparison.Ordinal)
                   || expansionKey.StartsWith("v1:working|", StringComparison.Ordinal)
                   || expansionKey.StartsWith("v1:generated-context|", StringComparison.Ordinal));
    }

    public static string CreateWorkingBlockKey(string workId)
    {
        return $"{workId}:working";
    }

    public static string CreateCompactionSummaryBlockKey(string messageId)
    {
        return $"{messageId}:compaction-summary";
    }

    public static string CreateGeneratedContextBlockKey(string messageId, int ordinal)
    {
        return $"{messageId}:generated-context:{FormatOrdinal(ordinal)}";
    }

    public static string CreateTextBlockKey(string messageId, int ordinal)
    {
        return $"{messageId}:text:{FormatOrdinal(ordinal)}";
    }

    public static string CreateReasoningBlockKey(string messageId, int ordinal)
    {
        return $"{messageId}:reasoning:{FormatOrdinal(ordinal)}";
    }

    public static string CreateOriginalPromptBlockKey(string messageId)
    {
        return $"{messageId}:original-prompt";
    }

    public static string CreateCompactionBlockKey(string messageId, int ordinal)
    {
        return $"{messageId}:compaction:{FormatOrdinal(ordinal)}";
    }

    public static string CreateChildSessionBlockKey(string messageId, string sessionId)
    {
        return $"{messageId}:child:{sessionId}";
    }

    public static string CreateFileBlockKey(string messageId, int ordinal)
    {
        return $"{messageId}:file:{FormatOrdinal(ordinal)}";
    }

    public static string CreateProtocolNoticeBlockKey(string messageId)
    {
        return $"{messageId}:protocol-notice";
    }

    public static string CreateTodoBlockKey(string messageId)
    {
        return $"{messageId}:todos";
    }

    public static string CreateActivityBlockKey(string messageId)
    {
        return $"{messageId}:activity";
    }

    private static string NormalizeMessageId(string messageId)
    {
        return string.IsNullOrWhiteSpace(messageId) ? "unknown" : messageId;
    }

    private static string FormatOrdinal(int ordinal)
    {
        return ordinal.ToString(CultureInfo.InvariantCulture);
    }
}
