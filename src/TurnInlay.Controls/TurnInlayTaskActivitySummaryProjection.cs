using System.Globalization;
using TurnInlay.Core;

namespace TurnInlay.Controls;

internal static class TurnInlayTaskActivitySummaryProjection
{
    public static TurnInlayTaskActivitySummary? SelectForTask(
        TurnInlayChildTaskLifecycle lifecycle,
        TurnInlayTaskInputClassification effectiveInputClassification,
        IReadOnlyDictionary<TurnInlaySessionBoundTaskKey, TurnInlayTaskActivitySummary> activitySummariesByTaskKey)
    {
        if (effectiveInputClassification != TurnInlayTaskInputClassification.Fresh
            && (effectiveInputClassification != TurnInlayTaskInputClassification.Supplied
                || !lifecycle.InvocationActivityAuthorized))
        {
            return null;
        }

        var key = new TurnInlaySessionBoundTaskKey(
            lifecycle.ParentSessionId.Trim(),
            lifecycle.SourceMessageId.Trim(),
            lifecycle.ToolCallId.Trim());
        if (!activitySummariesByTaskKey.TryGetValue(key, out var summary))
        {
            return null;
        }

        if (lifecycle.IsActive && summary.Kind != TurnInlayTaskActivitySummaryKind.FinalSummary)
        {
            return IsDisplayableActivitySummary(summary) ? summary : null;
        }

        return !lifecycle.IsCompacted && lifecycle.Status == TurnInlayToolStatus.Completed
            && summary.Kind == TurnInlayTaskActivitySummaryKind.FinalSummary
            && IsDisplayableActivitySummary(summary)
                ? summary
                : null;
    }

    public static bool IsDisplayableActivitySummary(TurnInlayTaskActivitySummary? summary)
    {
        if (summary is null)
        {
            return false;
        }

        return summary.Kind switch
        {
            TurnInlayTaskActivitySummaryKind.Tool => summary.Status is TurnInlayToolStatus.Running or TurnInlayToolStatus.Completed
                                                    && !string.IsNullOrWhiteSpace(summary.ToolName)
                                                    && !string.IsNullOrWhiteSpace(summary.Title),
            TurnInlayTaskActivitySummaryKind.Retry => summary.Status == TurnInlayToolStatus.Running
                                                     && summary.RetryAttempt is > 0,
            TurnInlayTaskActivitySummaryKind.ToolCallCount => summary.Status is TurnInlayToolStatus.Pending or TurnInlayToolStatus.Running
                                                             && summary.ToolCallCount is > 0,
            TurnInlayTaskActivitySummaryKind.FinalSummary => summary.Status == TurnInlayToolStatus.Completed
                                                            && (summary.ToolCallCount is > 0 || summary.Duration is not null),
            _ => false,
        };
    }

    public static string FormatSummaryLine(TurnInlayTaskActivitySummary? summary)
    {
        if (!IsDisplayableActivitySummary(summary))
        {
            return string.Empty;
        }

        return summary!.Kind switch
        {
            TurnInlayTaskActivitySummaryKind.Retry => $"↳ {FormatRetry(summary)}",
            TurnInlayTaskActivitySummaryKind.ToolCallCount => $"↳ {FormatToolCallCount(summary.ToolCallCount!.Value)}",
            TurnInlayTaskActivitySummaryKind.FinalSummary => $"↳ {FormatFinalSummary(summary)}",
            _ => $"↳ {FormatActivityToolName(summary.ToolName)}: {summary.Title}",
        };
    }

    internal static string FormatDuration(TimeSpan duration)
    {
        var totalMilliseconds = Math.Max(0L, (long)Math.Floor(duration.TotalMilliseconds));
        if (totalMilliseconds < 1000)
        {
            return $"{totalMilliseconds.ToString(CultureInfo.InvariantCulture)}ms";
        }

        if (totalMilliseconds < 60_000)
        {
            var flooredTenths = totalMilliseconds / 100;
            return $"{(flooredTenths / 10d).ToString("0.0", CultureInfo.InvariantCulture)}s";
        }

        var totalSeconds = totalMilliseconds / 1000;
        if (totalSeconds < 3600)
        {
            return $"{(totalSeconds / 60).ToString(CultureInfo.InvariantCulture)}m {(totalSeconds % 60).ToString(CultureInfo.InvariantCulture)}s";
        }

        var totalMinutes = totalSeconds / 60;
        if (totalMinutes < 1440)
        {
            return $"{(totalMinutes / 60).ToString(CultureInfo.InvariantCulture)}h {(totalMinutes % 60).ToString(CultureInfo.InvariantCulture)}m";
        }

        var totalHours = totalMinutes / 60;
        return $"{(totalHours / 24).ToString(CultureInfo.InvariantCulture)}d {(totalHours % 24).ToString(CultureInfo.InvariantCulture)}h";
    }

    private static string FormatRetry(TurnInlayTaskActivitySummary summary)
    {
        var text = $"Retrying (attempt {summary.RetryAttempt!.Value.ToString(CultureInfo.InvariantCulture)})";
        return string.IsNullOrWhiteSpace(summary.Title) ? text : $"{text} · {summary.Title}";
    }

    private static string FormatFinalSummary(TurnInlayTaskActivitySummary summary)
    {
        var count = summary.ToolCallCount is > 0 ? FormatToolCallCount(summary.ToolCallCount.Value) : null;
        var duration = summary.Duration is { } value ? FormatDuration(value) : null;
        return !string.IsNullOrWhiteSpace(count) && !string.IsNullOrWhiteSpace(duration)
            ? $"{count} · {duration}"
            : count ?? duration ?? string.Empty;
    }

    private static string FormatToolCallCount(int count)
    {
        return count == 1 ? "1 toolcall" : $"{count.ToString(CultureInfo.InvariantCulture)} toolcalls";
    }

    private static string FormatActivityToolName(string? toolName)
    {
        if (string.IsNullOrWhiteSpace(toolName))
        {
            return "Tool";
        }

        var trimmed = toolName.Trim();
        return trimmed.Length == 1
            ? trimmed.ToUpperInvariant()
            : string.Create(trimmed.Length, trimmed, static (span, value) =>
            {
                span[0] = char.ToUpperInvariant(value[0]);
                value.AsSpan(1).CopyTo(span[1..]);
            });
    }
}
