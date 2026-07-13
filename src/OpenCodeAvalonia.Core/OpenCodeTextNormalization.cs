using System.Globalization;
using System.Text;

namespace OpenCodeAvalonia.Core;

internal static class OpenCodeTextNormalization
{
    public static string? NormalizeSingleLine(string? value, int? maxTextElements = null)
    {
        if (string.IsNullOrWhiteSpace(value) || maxTextElements <= 0)
        {
            return null;
        }

        var builder = new StringBuilder(value.Length);
        var pendingSpace = false;
        foreach (var rune in value.EnumerateRunes())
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
            return normalized;
        }

        var indexes = StringInfo.ParseCombiningCharacters(normalized);
        if (indexes.Length <= maximum)
        {
            return normalized;
        }

        var contentCount = Math.Max(0, maximum - 1);
        var end = contentCount == 0 ? 0 : indexes[contentCount];
        return normalized[..end].TrimEnd() + "…";
    }
}
