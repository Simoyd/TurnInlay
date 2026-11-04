using System.Globalization;
using System.Text;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal readonly record struct OpenCodeToolKey(string MessageId, string CallId)
{
    public static bool TryCreate(string? messageId, string? callId, out OpenCodeToolKey key)
    {
        key = default;
        if (string.IsNullOrWhiteSpace(messageId) || string.IsNullOrWhiteSpace(callId))
        {
            return false;
        }

        key = new OpenCodeToolKey(messageId.Trim(), callId.Trim());
        return true;
    }
}

internal sealed record OpenCodeToolPresentation(
    string BodyText,
    string StatusText,
    bool IsSpecializedTask,
    bool IsPendingTaskPlaceholder,
    string? SecondaryText,
    string AutomationName,
    string AutomationHelpText,
    string ToolTipText)
{
    internal const int MaxFieldTextElements = 160;
    internal const int MaxBodyTextElements = 320;

    private static readonly IReadOnlyDictionary<string, string> KnownDisplayNames =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["bash"] = "Bash",
            ["glob"] = "Glob",
            ["read"] = "Read",
            ["grep"] = "Grep",
            ["webfetch"] = "WebFetch",
            ["websearch"] = "Web Search",
            ["write"] = "Write",
            ["edit"] = "Edit",
            ["task"] = "Task",
            ["apply_patch"] = "Patch",
            ["todowrite"] = "Todos",
            ["question"] = "Questions",
            ["skill"] = "Skill",
        };

    public static OpenCodeToolPresentation Create(
        OpenCodeToolMessagePart part,
        string fallbackToolName,
        string? fallbackTitle,
        OpenCodeSessionBoundTask? task,
        OpenCodeTaskActivitySummary? activitySummary,
        OpenCodeTranscriptTodoBlockViewItem? todoDetails)
    {
        var canonicalId = NormalizeToolId(part.ToolName);
        var facts = ResolveFacts(part);
        var body = CreateBody(
            canonicalId,
            part.Status,
            fallbackToolName,
            fallbackTitle,
            facts,
            task,
            todoDetails,
            out var isSpecializedTask,
            out var isPendingTaskPlaceholder);
        var status = isSpecializedTask && task?.IsCompacted == true
            ? "Compacted — unfinished"
            : FormatStatus(isSpecializedTask ? task!.Status : part.Status);
        var statusText = $" — {status}";
        body = BoundText(body, MaxBodyTextElements) ?? ResolveKnownDisplayName(canonicalId, fallbackToolName);
        var secondary = !isPendingTaskPlaceholder
            && OpenCodeTaskActivitySummaryProjection.IsDisplayableActivitySummary(activitySummary)
            ? OpenCodeTaskActivitySummaryProjection.FormatSummaryLine(activitySummary)
            : null;
        var visibleText = body + statusText;
        var automationName = $"{visibleText}; collapsed";
        var help = todoDetails is not null
            ? "Read-only todo list is visible. Press Enter or Space to show or hide original tool details."
            : "Press Enter or Space to show or hide original tool details.";
        if (isSpecializedTask || isPendingTaskPlaceholder)
        {
            help = $"{help} Current task status: {status}.";
        }

        if (!string.IsNullOrEmpty(secondary))
        {
            help = $"{help} Current child activity: {secondary}.";
        }

        return new OpenCodeToolPresentation(
            body,
            statusText,
            isSpecializedTask,
            isPendingTaskPlaceholder,
            secondary,
            automationName,
            BoundText(help, MaxBodyTextElements) ?? help,
            string.IsNullOrEmpty(secondary) ? visibleText : $"{visibleText}{Environment.NewLine}{secondary}");
    }

    public OpenCodeToolPresentation WithExpansion(bool isExpanded)
    {
        var separator = AutomationName.LastIndexOf(';');
        var baseName = separator >= 0 ? AutomationName[..separator] : AutomationName;
        return this with { AutomationName = $"{baseName}; {(isExpanded ? "expanded" : "collapsed")}" };
    }

    private static string CreateBody(
        string canonicalId,
        OpenCodeToolStatus status,
        string fallbackToolName,
        string? fallbackTitle,
        OpenCodeToolPresentationFacts facts,
        OpenCodeSessionBoundTask? task,
        OpenCodeTranscriptTodoBlockViewItem? todoDetails,
        out bool isSpecializedTask,
        out bool isPendingTaskPlaceholder)
    {
        isSpecializedTask = false;
        isPendingTaskPlaceholder = false;
        if (canonicalId == "task")
        {
            if (TryCreateTaskBody(facts, task, out var taskBody))
            {
                isSpecializedTask = true;
                return taskBody;
            }

            if (status == OpenCodeToolStatus.Pending)
            {
                isPendingTaskPlaceholder = true;
                return "Delegating…";
            }

            return CreateGenericBody(fallbackToolName, fallbackTitle);
        }

        return canonicalId switch
        {
            "bash" => AppendAfterName("Bash", FirstNonBlank(facts.Description, facts.Command)),
            "glob" => CreatePatternBody("Glob", facts),
            "read" => CreateReadBody(facts),
            "grep" => CreatePatternBody("Grep", facts),
            "webfetch" => AppendSpace("WebFetch", facts.Url),
            "websearch" => CreateWebSearchBody(facts),
            "write" => AppendSpace("Write", facts.FilePath),
            "edit" => CreateEditBody(facts),
            "apply_patch" => "Patch",
            "todowrite" => todoDetails is null
                ? "Todos"
                : $"Todos — {FormatTodoSummary(todoDetails.Items)}",
            "question" => facts.QuestionCount is { } questionCount and >= 0
                ? $"Asked {questionCount.ToString(CultureInfo.InvariantCulture)} {(questionCount == 1 ? "question" : "questions")}"
                : "Questions",
            "skill" => string.IsNullOrEmpty(BoundText(facts.Name, MaxFieldTextElements))
                ? "Skill"
                : $"Skill \"{BoundText(facts.Name, MaxFieldTextElements)}\"",
            _ when KnownDisplayNames.TryGetValue(canonicalId, out var knownName) => knownName,
            _ => CreateGenericBody(fallbackToolName, fallbackTitle),
        };
    }

    private static bool TryCreateTaskBody(OpenCodeToolPresentationFacts facts, OpenCodeSessionBoundTask? task, out string body)
    {
        body = string.Empty;
        if (task is null
            || task.Authority is not (OpenCodeTaskBindingAuthority.ExactLiveOrigin or OpenCodeTaskBindingAuthority.VerifiedCompletedReceipt)
            || string.IsNullOrWhiteSpace(task.OriginAgent))
        {
            return false;
        }

        var originAgent = NormalizeAgent(task.OriginAgent);
        if (string.IsNullOrEmpty(originAgent)
            || task.OriginAgentProvenance == OpenCodeTaskOriginAgentProvenance.Malformed
            || task.InputAgentProvenance == OpenCodeTaskInputAgentProvenance.Malformed)
        {
            return false;
        }

        var agent = BoundText(TitlecaseWordStarts(originAgent), MaxFieldTextElements) ?? "General";
        var description = task.Authority == OpenCodeTaskBindingAuthority.VerifiedCompletedReceipt
            ? FirstNonBlank(task.VerifiedDescription, facts.Description, task.Title, "task")
            : FirstNonBlank(facts.Description, task.Title, "task");
        description = BoundText(description, MaxFieldTextElements) ?? "task";
        body = $"{agent} Task — {description}";
        return true;
    }

    private static string CreatePatternBody(string name, OpenCodeToolPresentationFacts facts)
    {
        var pattern = BoundText(facts.Pattern, MaxFieldTextElements);
        if (string.IsNullOrEmpty(pattern))
        {
            return name;
        }

        var builder = new StringBuilder(name).Append(" \"").Append(pattern).Append('"');
        var path = BoundText(facts.Path, MaxFieldTextElements);
        if (!string.IsNullOrEmpty(path))
        {
            builder.Append(" in ").Append(path);
        }

        if (facts.MatchCount is { } count and >= 0)
        {
            builder.Append(" (")
                .Append(count.ToString(CultureInfo.InvariantCulture))
                .Append(count == 1 ? " match)" : " matches)");
        }

        return builder.ToString();
    }

    private static string CreateReadBody(OpenCodeToolPresentationFacts facts)
    {
        var filePath = BoundText(facts.FilePath, MaxFieldTextElements);
        if (string.IsNullOrEmpty(filePath))
        {
            return "Read";
        }

        var body = $"Read {filePath}";
        var offsets = new List<string>(2);
        if (facts.Offset is { } offset and >= 0)
        {
            offsets.Add($"offset={offset.ToString(CultureInfo.InvariantCulture)}");
        }

        if (facts.Limit is { } limit and >= 0)
        {
            offsets.Add($"limit={limit.ToString(CultureInfo.InvariantCulture)}");
        }

        return offsets.Count == 0 ? body : $"{body} [{string.Join(", ", offsets)}]";
    }

    private static string CreateWebSearchBody(OpenCodeToolPresentationFacts facts)
    {
        var query = BoundText(facts.Query, MaxFieldTextElements);
        if (string.IsNullOrEmpty(query))
        {
            return "Web Search";
        }

        var provider = facts.SearchProvider switch
        {
            "Exa Web Search" => "Exa Web Search",
            "Parallel Web Search" => "Parallel Web Search",
            _ => "Web Search",
        };
        return $"{provider} \"{query}\"";
    }

    private static string CreateEditBody(OpenCodeToolPresentationFacts facts)
    {
        var filePath = BoundText(facts.FilePath, MaxFieldTextElements);
        if (string.IsNullOrEmpty(filePath))
        {
            return "Edit";
        }

        var body = $"Edit {filePath}";
        return facts.ReplaceAll is { } replaceAll
            ? $"{body} [replaceAll={replaceAll.ToString().ToLowerInvariant()}]"
            : body;
    }

    private static string CreateGenericBody(string? toolName, string? title)
    {
        var safeTool = BoundText(toolName, MaxFieldTextElements);
        var safeTitle = BoundText(title, MaxFieldTextElements);
        if (string.IsNullOrEmpty(safeTool))
        {
            return "Tool";
        }

        if (string.IsNullOrEmpty(safeTitle) || string.Equals(safeTool, safeTitle, StringComparison.OrdinalIgnoreCase))
        {
            return $"Tool — {safeTool}";
        }

        return $"Tool — {safeTool}: {safeTitle}";
    }

    private static string AppendAfterName(string name, string? value)
    {
        value = BoundText(value, MaxFieldTextElements);
        return string.IsNullOrEmpty(value) ? name : $"{name} — {value}";
    }

    private static string AppendSpace(string name, string? value)
    {
        value = BoundText(value, MaxFieldTextElements);
        return string.IsNullOrEmpty(value) ? name : $"{name} {value}";
    }

    private static string ResolveKnownDisplayName(string canonicalId, string fallbackToolName)
    {
        return KnownDisplayNames.TryGetValue(canonicalId, out var display)
            ? display
            : BoundText(fallbackToolName, MaxFieldTextElements) ?? "Tool";
    }

    private static string FormatTodoSummary(IReadOnlyList<OpenCodeTranscriptTodoLineViewItem> items)
    {
        var completed = items.Count(static item => item.IsCompleted);
        return $"{completed.ToString(CultureInfo.InvariantCulture)}/{items.Count.ToString(CultureInfo.InvariantCulture)} complete";
    }

    internal static string FormatStatus(OpenCodeToolStatus status)
    {
        return status switch
        {
            OpenCodeToolStatus.Pending => "Pending",
            OpenCodeToolStatus.Running => "Running",
            OpenCodeToolStatus.Completed => "Completed",
            OpenCodeToolStatus.Error => "Error",
            _ => "Error",
        };
    }

    internal static string NormalizeToolId(string? toolName)
    {
        return OpenCodeToolIdentity.Canonicalize(toolName);
    }

    internal static string? BoundText(string? value, int maxTextElements)
    {
        return OpenCodeTextNormalization.NormalizeSingleLine(value, maxTextElements);
    }

    internal static OpenCodeToolPresentationFacts ResolveFacts(OpenCodeToolMessagePart part)
    {
        return part.PresentationFacts ?? new OpenCodeToolPresentationFacts();
    }

    private static string? NormalizeAgent(string? value)
    {
        return BoundText(value, MaxFieldTextElements);
    }

    private static string TitlecaseWordStarts(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "General";
        }

        var builder = new StringBuilder(value.Length);
        var wordStart = true;
        foreach (var rune in value.EnumerateRunes())
        {
            if (wordStart && Rune.IsLetter(rune))
            {
                builder.Append(Rune.ToUpperInvariant(rune).ToString());
                wordStart = false;
                continue;
            }

            builder.Append(rune.ToString());
            wordStart = !Rune.IsLetterOrDigit(rune);
        }

        return builder.ToString();
    }

    private static string? FirstNonBlank(params string?[] values)
    {
        foreach (var value in values)
        {
            var bounded = BoundText(value, MaxFieldTextElements);
            if (!string.IsNullOrEmpty(bounded))
            {
                return bounded;
            }
        }

        return null;
    }
}
