using System.Globalization;
using System.Text;

namespace OpenCodeAvalonia.Controls;

internal static class OpenCodeTranscriptProjectionKeys
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    public const string SyntheticWorkingMessagePrefix = "oca-working:";
    public const string SyntheticCompactionSummaryMessagePrefix = "oca-compacted:";

    public const string SpanPre = "pre";

    public const string CopyReasoningAction = "copy-reasoning";
    public const string CopyToolInputAction = "copy-tool-input";
    public const string CopyToolOutputAction = "copy-tool-output";
    public const string CopyToolErrorAction = "copy-tool-error";

    public static string CreateWorkingMessageId(string workId, string spanId)
    {
        return $"{SyntheticWorkingMessagePrefix}v2:{EncodeComponent(workId)}.{EncodeComponent(spanId)}";
    }

    public static string CreateCompactionSummaryMessageId(string workId)
    {
        return $"{SyntheticCompactionSummaryMessagePrefix}v2:{EncodeComponent(workId)}";
    }

    public static bool IsSyntheticWorkingMessageId(string messageId)
    {
        return messageId.StartsWith(SyntheticWorkingMessagePrefix, StringComparison.Ordinal);
    }

    public static bool IsSyntheticCompactionSummaryMessageId(string messageId)
    {
        return messageId.StartsWith(SyntheticCompactionSummaryMessagePrefix, StringComparison.Ordinal);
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
        return $"v2:tool|m:{EncodeComponent(NormalizeMessageId(messageId))}|c:{EncodeComponent(callId)}";
    }

    public static string CreateToolOrdinalExpansionKey(string messageId, int ordinal, string normalizedToolName)
    {
        return $"v2:tool|m:{EncodeComponent(NormalizeMessageId(messageId))}|o:{FormatOrdinal(Math.Max(0, ordinal))}|n:{EncodeComponent(normalizedToolName)}";
    }

    public static bool IsPersistentExpansionKey(string? expansionKey)
    {
        return !string.IsNullOrWhiteSpace(expansionKey)
               && (IsCanonicalToolExpansionKey(expansionKey)
                    || expansionKey.StartsWith("v1:working|", StringComparison.Ordinal)
                    || expansionKey.StartsWith("v1:generated-context|", StringComparison.Ordinal));
    }

    public static bool TryGetPersistentOwnerMessageId(string? expansionKey, out string messageId)
    {
        messageId = string.Empty;
        if (!IsPersistentExpansionKey(expansionKey))
        {
            return false;
        }

        if (expansionKey!.StartsWith("v1:working|message:", StringComparison.Ordinal)
            || expansionKey.StartsWith("v1:generated-context|message:", StringComparison.Ordinal))
        {
            var start = expansionKey.IndexOf("|message:", StringComparison.Ordinal) + "|message:".Length;
            var end = expansionKey.IndexOf('|', start);
            messageId = end < 0 ? expansionKey[start..] : expansionKey[start..end];
            return messageId.Length > 0;
        }

        var messageComponent = expansionKey.Split('|', StringSplitOptions.None)
            .FirstOrDefault(static component => component.StartsWith("m:", StringComparison.Ordinal));
        if (messageComponent is null)
        {
            return false;
        }

        try
        {
            var encoded = messageComponent[2..];
            var base64 = encoded.Replace('-', '+').Replace('_', '/');
            base64 = base64.PadRight(base64.Length + ((4 - base64.Length % 4) % 4), '=');
            messageId = StrictUtf8.GetString(Convert.FromBase64String(base64));
            return messageId.Length > 0 && string.Equals(EncodeComponent(messageId), encoded, StringComparison.Ordinal);
        }
        catch (Exception exception) when (exception is FormatException or DecoderFallbackException)
        {
            messageId = string.Empty;
            return false;
        }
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

    public static string CreateCompactionBlockKey(string messageId, int ordinal)
    {
        return $"{messageId}:compaction:{FormatOrdinal(ordinal)}";
    }

    public static string CreateChildSessionBlockKey(string messageId, string sessionId)
    {
        return $"v2:child|m:{EncodeComponent(NormalizeMessageId(messageId))}|s:{EncodeComponent(sessionId)}";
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

    private static bool IsCanonicalToolExpansionKey(string expansionKey)
    {
        var components = expansionKey.Split('|', StringSplitOptions.None);
        if (components.Length == 3
            && string.Equals(components[0], "v2:tool", StringComparison.Ordinal)
            && components[1].StartsWith("m:", StringComparison.Ordinal)
            && components[2].StartsWith("c:", StringComparison.Ordinal))
        {
            return IsCanonicalEncodedComponent(components[1][2..])
                && IsCanonicalEncodedComponent(components[2][2..]);
        }

        return components.Length == 4
            && string.Equals(components[0], "v2:tool", StringComparison.Ordinal)
            && components[1].StartsWith("m:", StringComparison.Ordinal)
            && components[2].StartsWith("o:", StringComparison.Ordinal)
            && components[3].StartsWith("n:", StringComparison.Ordinal)
            && IsCanonicalEncodedComponent(components[1][2..])
            && int.TryParse(components[2][2..], NumberStyles.None, CultureInfo.InvariantCulture, out var ordinal)
            && ordinal >= 0
            && string.Equals(ordinal.ToString(CultureInfo.InvariantCulture), components[2][2..], StringComparison.Ordinal)
            && IsCanonicalEncodedComponent(components[3][2..]);
    }

    private static bool IsCanonicalEncodedComponent(string encoded)
    {
        if (encoded.Length == 0
            || encoded.Length % 4 == 1
            || encoded.Any(static character => !((character >= 'A' && character <= 'Z')
                || (character >= 'a' && character <= 'z')
                || (character >= '0' && character <= '9')
                || character is '-' or '_')))
        {
            return false;
        }

        try
        {
            var base64 = encoded.Replace('-', '+').Replace('_', '/');
            base64 = base64.PadRight(base64.Length + ((4 - base64.Length % 4) % 4), '=');
            var value = StrictUtf8.GetString(Convert.FromBase64String(base64));
            return value.Length > 0 && string.Equals(EncodeComponent(value), encoded, StringComparison.Ordinal);
        }
        catch (Exception exception) when (exception is FormatException or DecoderFallbackException)
        {
            return false;
        }
    }

    private static string EncodeComponent(string value)
    {
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(value ?? string.Empty))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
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
