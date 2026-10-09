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

    public static string CreateRetrySegmentId(string messageId, string markerId) =>
        $"oca-attempt:v1:{EncodeComponent(messageId)}.{EncodeComponent(markerId)}";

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
        return TryParsePersistentExpansionKey(expansionKey, out _);
    }

    public static bool TryGetPersistentOwnerMessageId(string? expansionKey, out string messageId)
    {
        if (!TryParsePersistentExpansionKey(expansionKey, out var parsed))
        {
            messageId = string.Empty;
            return false;
        }

        messageId = parsed.OwnerMessageId;
        return true;
    }

    internal static bool TryParsePersistentExpansionKey(
        string? expansionKey,
        out PersistentExpansionKey parsed)
    {
        parsed = default;
        if (string.IsNullOrWhiteSpace(expansionKey))
        {
            return false;
        }

        var components = expansionKey.Split('|', StringSplitOptions.None);
        if (components.Length == 2
            && string.Equals(components[0], "v1:working", StringComparison.Ordinal)
            && components[1].StartsWith("message:", StringComparison.Ordinal)
            && TryGetWorkingOwnerMessageId(components[1]["message:".Length..], out var workingOwner))
        {
            parsed = new PersistentExpansionKey(PersistentExpansionKeyKind.Working, workingOwner);
            return true;
        }

        if (components.Length == 3
            && string.Equals(components[0], "v1:generated-context", StringComparison.Ordinal)
            && components[1].StartsWith("message:", StringComparison.Ordinal)
            && components[2].StartsWith("part:", StringComparison.Ordinal))
        {
            var owner = components[1]["message:".Length..];
            var ordinalText = components[2]["part:".Length..];
            if (owner.Length > 0
                && !IsSyntheticWorkingMessageId(owner)
                && !IsSyntheticCompactionSummaryMessageId(owner)
                && TryParseCanonicalOrdinal(ordinalText, out var ordinal))
            {
                parsed = new PersistentExpansionKey(
                    PersistentExpansionKeyKind.GeneratedContext,
                    owner,
                    ordinal);
                return true;
            }

            return false;
        }

        return TryParseCanonicalToolExpansionKey(components, out parsed);
    }

    private static bool TryGetWorkingOwnerMessageId(string messageId, out string ownerMessageId)
    {
        ownerMessageId = string.Empty;
        if (!messageId.StartsWith($"{SyntheticWorkingMessagePrefix}v2:", StringComparison.Ordinal))
        {
            return false;
        }

        var encodedProjection = messageId[(SyntheticWorkingMessagePrefix.Length + "v2:".Length)..];
        var separator = encodedProjection.IndexOf('.');
        if (separator <= 0
            || separator == encodedProjection.Length - 1
            || encodedProjection.IndexOf('.', separator + 1) >= 0
            || !TryDecodeComponent(encodedProjection[..separator], out ownerMessageId)
            || !TryDecodeComponent(encodedProjection[(separator + 1)..], out _))
        {
            ownerMessageId = string.Empty;
            return false;
        }

        return true;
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

    private static bool TryParseCanonicalToolExpansionKey(
        string[] components,
        out PersistentExpansionKey parsed)
    {
        parsed = default;
        if (components.Length == 3
            && string.Equals(components[0], "v2:tool", StringComparison.Ordinal)
            && components[1].StartsWith("m:", StringComparison.Ordinal)
            && components[2].StartsWith("c:", StringComparison.Ordinal)
            && TryDecodeComponent(components[1][2..], out var callOwner)
            && TryDecodeComponent(components[2][2..], out var callId))
        {
            parsed = new PersistentExpansionKey(
                PersistentExpansionKeyKind.ToolCall,
                callOwner,
                CallId: callId);
            return true;
        }

        if (components.Length == 4
            && string.Equals(components[0], "v2:tool", StringComparison.Ordinal)
            && components[1].StartsWith("m:", StringComparison.Ordinal)
            && components[2].StartsWith("o:", StringComparison.Ordinal)
            && components[3].StartsWith("n:", StringComparison.Ordinal)
            && TryDecodeComponent(components[1][2..], out var ordinalOwner)
            && TryParseCanonicalOrdinal(components[2][2..], out var ordinal)
            && TryDecodeComponent(components[3][2..], out var normalizedToolName))
        {
            parsed = new PersistentExpansionKey(
                PersistentExpansionKeyKind.ToolOrdinal,
                ordinalOwner,
                ordinal,
                NormalizedToolName: normalizedToolName);
            return true;
        }

        return false;
    }

    private static bool TryParseCanonicalOrdinal(string value, out int ordinal)
    {
        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out ordinal)
            && ordinal >= 0
            && string.Equals(ordinal.ToString(CultureInfo.InvariantCulture), value, StringComparison.Ordinal);
    }

    private static bool TryDecodeComponent(string encoded, out string value)
    {
        value = string.Empty;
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
            value = StrictUtf8.GetString(Convert.FromBase64String(base64));
            return value.Length > 0 && string.Equals(EncodeComponent(value), encoded, StringComparison.Ordinal);
        }
        catch (Exception exception) when (exception is FormatException or DecoderFallbackException)
        {
            value = string.Empty;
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

    internal enum PersistentExpansionKeyKind
    {
        Working,
        GeneratedContext,
        ToolCall,
        ToolOrdinal,
    }

    internal readonly record struct PersistentExpansionKey(
        PersistentExpansionKeyKind Kind,
        string OwnerMessageId,
        int? Ordinal = null,
        string? CallId = null,
        string? NormalizedToolName = null);
}
