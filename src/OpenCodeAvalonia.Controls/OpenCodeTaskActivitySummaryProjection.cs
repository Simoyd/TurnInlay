using System.Globalization;
using System.Text.Json;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal static class OpenCodeTaskActivitySummaryProjection
{
    public static OpenCodeTaskActivitySummary? SelectForTask(
        OpenCodeChildTaskLifecycle lifecycle,
        string childSessionId,
        OpenCodeToolMessagePart sourceTool,
        IReadOnlyDictionary<string, OpenCodeTaskActivitySummary> activitySummariesByChildSessionId)
    {
        if (lifecycle.IsActive
            && activitySummariesByChildSessionId.TryGetValue(childSessionId, out var activitySummary)
            && IsDisplayableActiveActivitySummary(activitySummary))
        {
            return activitySummary;
        }

        if (lifecycle.IsFinished && TryCreateFinalSummary(sourceTool, out var finalSummary))
        {
            return finalSummary;
        }

        return null;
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
            OpenCodeTaskActivitySummaryKind.FinalSummary => summary.Status is OpenCodeToolStatus.Completed or OpenCodeToolStatus.Error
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

    private static bool IsDisplayableActiveActivitySummary(OpenCodeTaskActivitySummary summary)
    {
        return summary.Kind != OpenCodeTaskActivitySummaryKind.FinalSummary
               && IsDisplayableActivitySummary(summary);
    }

    private static bool TryCreateFinalSummary(OpenCodeToolMessagePart sourceTool, out OpenCodeTaskActivitySummary summary)
    {
        summary = null!;
        if (sourceTool.Status is not (OpenCodeToolStatus.Completed or OpenCodeToolStatus.Error))
        {
            return false;
        }

        var toolCallCount = TryReadToolCallCount(sourceTool.Details);
        var duration = TryReadDuration(sourceTool.Details);
        if (toolCallCount is not > 0 && duration is null)
        {
            return false;
        }

        summary = new OpenCodeTaskActivitySummary("task", sourceTool.Status, null, DateTimeOffset.UtcNow)
        {
            Kind = OpenCodeTaskActivitySummaryKind.FinalSummary,
            ToolCallCount = toolCallCount,
            Duration = duration,
        };
        return true;
    }

    private static int? TryReadToolCallCount(IReadOnlyDictionary<string, string> details)
    {
        foreach (var detail in details.Values)
        {
            if (TryParseJson(detail, out var document))
            {
                using (document)
                {
                    if (TryReadToolCallCount(document.RootElement) is { } count)
                    {
                        return count;
                    }
                }
            }
        }

        return null;
    }

    private static int? TryReadToolCallCount(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var propertyName in new[] { "toolCallCount", "toolCalls", "toolcalls", "tool_call_count", "tool_calls", "count" })
        {
            if (element.TryGetProperty(propertyName, out var value) && TryReadPositiveInt(value) is { } count)
            {
                return count;
            }
        }

        foreach (var property in element.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.Object
                && TryReadToolCallCount(property.Value) is { } nestedCount)
            {
                return nestedCount;
            }
        }

        return null;
    }

    private static TimeSpan? TryReadDuration(IReadOnlyDictionary<string, string> details)
    {
        foreach (var key in new[] { "time", "metadata" })
        {
            if (details.TryGetValue(key, out var value)
                && TryParseJson(value, out var document))
            {
                using (document)
                {
                    if (TryReadDuration(document.RootElement) is { } duration)
                    {
                        return duration;
                    }
                }
            }
        }

        return null;
    }

    private static TimeSpan? TryReadDuration(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var propertyName in new[] { "durationMs", "durationMS", "elapsedMs", "milliseconds", "ms" })
        {
            if (element.TryGetProperty(propertyName, out var value) && TryReadPositiveDouble(value) is { } milliseconds)
            {
                return TimeSpan.FromMilliseconds(milliseconds);
            }
        }

        if (element.TryGetProperty("duration", out var durationValue))
        {
            if (TryReadPositiveDouble(durationValue) is { } durationNumber)
            {
                return TimeSpan.FromMilliseconds(durationNumber);
            }

            if (durationValue.ValueKind == JsonValueKind.String
                && TimeSpan.TryParse(durationValue.GetString(), CultureInfo.InvariantCulture, out var parsedDuration)
                && parsedDuration > TimeSpan.Zero)
            {
                return parsedDuration;
            }
        }

        foreach (var property in element.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.Object
                && TryReadDuration(property.Value) is { } nestedDuration)
            {
                return nestedDuration;
            }
        }

        return null;
    }

    private static int? TryReadPositiveInt(JsonElement value)
    {
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var count) && count > 0
            ? count
            : null;
    }

    private static double? TryReadPositiveDouble(JsonElement value)
    {
        return value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number) && number > 0
            ? number
            : null;
    }

    private static bool TryParseJson(string value, out JsonDocument document)
    {
        document = null!;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        try
        {
            document = JsonDocument.Parse(value);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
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

    private static string FormatDuration(TimeSpan duration)
    {
        if (duration.TotalMilliseconds < 1000)
        {
            return $"{Math.Max(1, (int)Math.Round(duration.TotalMilliseconds)).ToString(CultureInfo.InvariantCulture)}ms";
        }

        if (duration.TotalMinutes < 1)
        {
            return $"{duration.TotalSeconds.ToString(duration.TotalSeconds >= 10 ? "0" : "0.#", CultureInfo.InvariantCulture)}s";
        }

        if (duration.TotalHours < 1)
        {
            return $"{((int)duration.TotalMinutes).ToString(CultureInfo.InvariantCulture)}m {duration.Seconds.ToString(CultureInfo.InvariantCulture)}s";
        }

        return $"{((int)duration.TotalHours).ToString(CultureInfo.InvariantCulture)}h {duration.Minutes.ToString(CultureInfo.InvariantCulture)}m";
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
