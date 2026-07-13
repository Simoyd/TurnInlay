using System.Globalization;
using System.Text.RegularExpressions;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal sealed record OpenCodeReasoningPresentation(
    string SourceText,
    string? Title,
    string BodyText,
    string StateText,
    string? DurationText,
    string HeaderText)
{
    private static readonly Regex LeadingTitlePattern = new(
        @"^\*\*([^*\n]+)\*\*(?:\r?\n\r?\n|$)",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public bool HasBody => !string.IsNullOrWhiteSpace(BodyText);

    public static OpenCodeReasoningPresentation? Create(OpenCodeReasoningMessagePart part)
    {
        var content = part.Text.Replace("[REDACTED]", string.Empty, StringComparison.Ordinal).Trim();
        if (content.Length == 0)
        {
            return null;
        }

        string? title = null;
        var body = content;
        var match = LeadingTitlePattern.Match(content);
        if (match.Success)
        {
            var candidateTitle = match.Groups[1].Value.Trim();
            title = candidateTitle.Length == 0 ? null : candidateTitle;
            body = content[match.Length..].TrimEnd();
        }

        var state = part.StartedAt is not null && part.CompletedAt is null ? "Thinking" : "Thought";
        var duration = FormatDuration(part.StartedAt, part.CompletedAt);
        var header = title is not null
            ? $"{state}: {title}"
            : state;
        if (duration is not null)
        {
            header = title is not null ? $"{header} · {duration}" : $"{header}: {duration}";
        }

        return new OpenCodeReasoningPresentation(part.Text, title, body, state, duration, header);
    }

    internal static string? FormatDuration(DateTimeOffset? startedAt, DateTimeOffset? completedAt)
    {
        if (startedAt is null || completedAt is null || completedAt < startedAt)
        {
            return null;
        }

        var milliseconds = (long)Math.Floor((completedAt.Value - startedAt.Value).TotalMilliseconds);
        if (milliseconds < 1_000)
        {
            return $"{milliseconds.ToString(CultureInfo.InvariantCulture)}ms";
        }

        if (milliseconds < 60_000)
        {
            return $"{(milliseconds / 1_000d).ToString("0.0", CultureInfo.InvariantCulture)}s";
        }

        if (milliseconds < 3_600_000)
        {
            var minutes = milliseconds / 60_000;
            var seconds = milliseconds % 60_000 / 1_000;
            return $"{minutes.ToString(CultureInfo.InvariantCulture)}m {seconds.ToString(CultureInfo.InvariantCulture)}s";
        }

        if (milliseconds < 86_400_000)
        {
            var hours = milliseconds / 3_600_000;
            var minutes = milliseconds % 3_600_000 / 60_000;
            return $"{hours.ToString(CultureInfo.InvariantCulture)}h {minutes.ToString(CultureInfo.InvariantCulture)}m";
        }

        var days = milliseconds / 86_400_000;
        var remainingHours = milliseconds % 86_400_000 / 3_600_000;
        return $"{days.ToString(CultureInfo.InvariantCulture)}d {remainingHours.ToString(CultureInfo.InvariantCulture)}h";
    }
}
