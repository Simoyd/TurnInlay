using System.Globalization;
using System.Text;

namespace OpenCodeAvalonia.Core;

internal readonly record struct OpenCodeSingleLineNormalization(string? Value, bool SourceComplete);

internal static class OpenCodeTextNormalization
{
    internal const int DefaultMaxSourceCodeUnits = 4096;

    public static string? NormalizeSingleLine(
        string? value,
        int? maxTextElements = null,
        int maxSourceCodeUnits = DefaultMaxSourceCodeUnits,
        bool treatControlsAsWhitespace = false)
    {
        if (maxTextElements <= 0)
        {
            return null;
        }

        var comparison = NormalizeSingleLineForComparison(value, maxSourceCodeUnits, treatControlsAsWhitespace);
        var normalized = comparison.Value;
        if (normalized is null)
        {
            return null;
        }

        if (maxTextElements is not { } maximum)
        {
            return comparison.SourceComplete ? normalized : normalized + "…";
        }

        var indexes = StringInfo.ParseCombiningCharacters(normalized);
        if (comparison.SourceComplete && indexes.Length <= maximum)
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

    internal static OpenCodeSingleLineNormalization NormalizeSingleLineForComparison(
        string? value,
        int maxSourceCodeUnits = DefaultMaxSourceCodeUnits,
        bool treatControlsAsWhitespace = false)
    {
        if (value is null || value.Length == 0)
        {
            return new OpenCodeSingleLineNormalization(null, true);
        }

        if (maxSourceCodeUnits <= 0)
        {
            return new OpenCodeSingleLineNormalization(null, false);
        }

        var sourceLength = Math.Min(value.Length, maxSourceCodeUnits);
        if (sourceLength < value.Length
            && sourceLength > 0
            && char.IsHighSurrogate(value[sourceLength - 1])
            && char.IsLowSurrogate(value[sourceLength]))
        {
            sourceLength--;
        }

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
            if (category == UnicodeCategory.Control)
            {
                if (treatControlsAsWhitespace)
                {
                    pendingSpace = builder.Length > 0;
                }

                continue;
            }

            if (category == UnicodeCategory.Format)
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
        return new OpenCodeSingleLineNormalization(
            normalized.Length == 0 ? null : normalized,
            sourceLength == value.Length);
    }
}
