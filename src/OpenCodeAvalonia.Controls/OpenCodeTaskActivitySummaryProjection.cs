using System.Globalization;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal static class OpenCodeTaskActivitySummaryProjection
{
    public static OpenCodeTaskActivitySummary? SelectForTask(
        OpenCodeChildTaskLifecycle lifecycle,
        OpenCodeTaskInputClassification effectiveInputClassification,
        IReadOnlyDictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary> activitySummariesByTaskKey)
    {
        if (effectiveInputClassification != OpenCodeTaskInputClassification.Fresh
            && (effectiveInputClassification != OpenCodeTaskInputClassification.Supplied
                || !lifecycle.InvocationActivityAuthorized))
        {
            return null;
        }

        var key = new OpenCodeSessionBoundTaskKey(
            lifecycle.ParentSessionId.Trim(),
            lifecycle.SourceMessageId.Trim(),
            lifecycle.ToolCallId.Trim());
        if (!activitySummariesByTaskKey.TryGetValue(key, out var summary))
        {
            return null;
        }

        if (lifecycle.IsActive && summary.Kind != OpenCodeTaskActivitySummaryKind.FinalSummary)
        {
            return IsDisplayableActivitySummary(summary) ? summary : null;
        }

        return !lifecycle.IsCompacted && lifecycle.Status == OpenCodeToolStatus.Completed
            && summary.Kind == OpenCodeTaskActivitySummaryKind.FinalSummary
            && IsDisplayableActivitySummary(summary)
                ? summary
                : null;
    }

    public static bool IsDisplayableActivitySummary(OpenCodeTaskActivitySummary? summary)
    {
        if (summary is null)
        {
            return false;
        }

        return summary.Kind switch
        {
            OpenCodeTaskActivitySummaryKind.Tool => summary.Status is OpenCodeToolStatus.Running or OpenCodeToolStatus.Completed
                                                    && !string.IsNullOrWhiteSpace(summary.ToolName)
                                                    && !string.IsNullOrWhiteSpace(summary.Title),
            OpenCodeTaskActivitySummaryKind.Retry => summary.Status == OpenCodeToolStatus.Running
                                                     && summary.RetryAttempt is > 0,
            OpenCodeTaskActivitySummaryKind.ToolCallCount => summary.Status is OpenCodeToolStatus.Pending or OpenCodeToolStatus.Running
                                                             && summary.ToolCallCount is > 0,
            OpenCodeTaskActivitySummaryKind.FinalSummary => summary.Status == OpenCodeToolStatus.Completed
                                                            && (summary.ToolCallCount is > 0 || summary.Duration is not null),
            _ => false,
        };
    }

    public static string FormatSummaryLine(OpenCodeTaskActivitySummary? summary)
    {
        if (!IsDisplayableActivitySummary(summary))
        {
            return string.Empty;
        }

        return summary!.Kind switch
        {
            OpenCodeTaskActivitySummaryKind.Retry => $"↳ {FormatRetry(summary)}",
            OpenCodeTaskActivitySummaryKind.ToolCallCount => $"↳ {FormatToolCallCount(summary.ToolCallCount!.Value)}",
            OpenCodeTaskActivitySummaryKind.FinalSummary => $"↳ {FormatFinalSummary(summary)}",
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

    private static string FormatRetry(OpenCodeTaskActivitySummary summary)
    {
        var text = $"Retrying (attempt {summary.RetryAttempt!.Value.ToString(CultureInfo.InvariantCulture)})";
        return string.IsNullOrWhiteSpace(summary.Title) ? text : $"{text} · {summary.Title}";
    }

    private static string FormatFinalSummary(OpenCodeTaskActivitySummary summary)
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
