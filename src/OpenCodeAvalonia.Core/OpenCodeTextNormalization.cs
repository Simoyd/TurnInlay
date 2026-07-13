using System.Globalization;
using System.Text;

namespace OpenCodeAvalonia.Core;

internal static class OpenCodeTextNormalization
{
    internal const int DefaultMaxSourceCodeUnits = 4096;

    public static string? NormalizeSingleLine(
        string? value,
        int? maxTextElements = null,
        int maxSourceCodeUnits = DefaultMaxSourceCodeUnits)
    {
        if (value is null || value.Length == 0 || maxTextElements <= 0 || maxSourceCodeUnits <= 0)
        {
            return null;
        }

        var sourceLength = Math.Min(value.Length, maxSourceCodeUnits);
        if (sourceLength < value.Length
            && sourceLength > 0
            && char.IsHighSurrogate(value[sourceLength - 1])
            && char.IsLowSurrogate(value[sourceLength]))
        {
            sourceLength--;
        }

        var sourceWasTruncated = sourceLength < value.Length;
        var builder = new StringBuilder(sourceLength);
        var pendingSpace = false;
        foreach (var rune in value.AsSpan(0, sourceLength).EnumerateRunes())
        {
            if (Rune.IsWhiteSpace(rune))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            var category = Rune.GetUnicodeCategory(rune);
            if (category is UnicodeCategory.Control or UnicodeCategory.Format)
            {
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(rune.ToString());
        }

        var normalized = builder.ToString().Trim();
        if (normalized.Length == 0)
        {
            return null;
        }

        if (maxTextElements is not { } maximum)
        {
            return sourceWasTruncated ? normalized + "…" : normalized;
        }

        var indexes = StringInfo.ParseCombiningCharacters(normalized);
        if (!sourceWasTruncated && indexes.Length <= maximum)
        {
            return normalized;
        }

        var contentCount = Math.Min(indexes.Length, Math.Max(0, maximum - 1));
        var end = contentCount switch
        {
            0 => 0,
            _ when contentCount < indexes.Length => indexes[contentCount],
            _ => normalized.Length,
        };
        return normalized[..end].TrimEnd() + "…";
    }
}
