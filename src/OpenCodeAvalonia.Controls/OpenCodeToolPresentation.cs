using System.Globalization;
using System.Text;
using System.Text.Json;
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
    string? SecondaryText,
    string AutomationName,
    string AutomationHelpText,
    string ToolTipText)
{
    private const int MaxInputBytes = 64 * 1024;
    private const int MaxJsonDepth = 16;
    internal const int MaxFieldTextElements = 160;
    internal const int MaxBodyTextElements = 320;
    internal const int MaxSecondaryTextElements = 240;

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
        var status = FormatStatus(part.Status);
        var statusText = $" — {status}";
        var body = CreateBody(canonicalId, fallbackToolName, fallbackTitle, facts, task, todoDetails);
        body = BoundText(body, MaxBodyTextElements) ?? ResolveKnownDisplayName(canonicalId, fallbackToolName);
        var secondary = OpenCodeTaskActivitySummaryProjection.IsDisplayableActivitySummary(activitySummary)
            ? BoundText(OpenCodeTaskActivitySummaryProjection.FormatSummaryLine(activitySummary), MaxSecondaryTextElements)
            : null;
        var visibleText = body + statusText;
        var automationName = $"{visibleText}; collapsed";
        var help = todoDetails is not null
            ? "Read-only todo list is visible. Press Enter or Space to show or hide original tool details."
            : "Press Enter or Space to show or hide original tool details.";
        if (!string.IsNullOrEmpty(secondary))
        {
            help = $"{help} Current child activity: {secondary}.";
        }

        return new OpenCodeToolPresentation(
            body,
            statusText,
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
        string fallbackToolName,
        string? fallbackTitle,
        OpenCodeToolPresentationFacts facts,
        OpenCodeSessionBoundTask? task,
        OpenCodeTranscriptTodoBlockViewItem? todoDetails)
    {
        if (canonicalId == "task")
        {
            return TryCreateTaskBody(facts, task, out var taskBody)
                ? taskBody
                : CreateGenericBody(fallbackToolName, fallbackTitle);
        }

        return canonicalId switch
        {
            "bash" => AppendAfterName("Bash", FirstNonBlank(facts.Description, facts.Command)),
            "glob" => CreatePatternBody("Glob", facts),
            "read" => CreateReadBody(facts),
            "grep" => CreatePatternBody("Grep", facts),
            "webfetch" => AppendSpace("WebFetch", facts.Url),
            "websearch" => CreateWebSearchBody(facts),
            "write" => AppendSpace("Write", facts.Path),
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
            || string.IsNullOrWhiteSpace(task.OriginAgent)
            || task.OriginBackground != false)
        {
            return false;
        }

        var originAgent = NormalizeAgent(task.OriginAgent);
        var inputAgent = task.Authority == OpenCodeTaskBindingAuthority.ExactLiveOrigin
            ? NormalizeAgent(facts.SubagentType)
            : null;
        if (string.IsNullOrEmpty(originAgent)
            || !string.IsNullOrEmpty(inputAgent)
                && !string.Equals(inputAgent, originAgent, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var agent = BoundText(TitlecaseWordStarts(inputAgent ?? originAgent), MaxFieldTextElements) ?? "General";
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
        var body = AppendSpace("Read", facts.Path);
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
        var provider = facts.SearchProvider switch
        {
            "Exa Web Search" => "Exa Web Search",
            "Parallel Web Search" => "Parallel Web Search",
            _ => "Web Search",
        };
        var query = BoundText(facts.Query, MaxFieldTextElements);
        return string.IsNullOrEmpty(query) ? provider : $"{provider} \"{query}\"";
    }

    private static string CreateEditBody(OpenCodeToolPresentationFacts facts)
    {
        var body = AppendSpace("Edit", facts.Path);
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
        var noun = items.Count == 1 ? "todo" : "todos";
        return $"{completed.ToString(CultureInfo.InvariantCulture)}/{items.Count.ToString(CultureInfo.InvariantCulture)} {noun}";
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
        return string.IsNullOrWhiteSpace(toolName) ? string.Empty : toolName.Trim().ToLowerInvariant();
    }

    internal static string? BoundText(string? value, int maxTextElements)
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

        var indexes = StringInfo.ParseCombiningCharacters(normalized);
        if (indexes.Length <= maxTextElements)
        {
            return normalized;
        }

        var contentCount = Math.Max(0, maxTextElements - 1);
        var end = contentCount == 0 ? 0 : indexes[contentCount];
        return normalized[..end].TrimEnd() + "…";
    }

    internal static OpenCodeToolPresentationFacts ResolveFacts(OpenCodeToolMessagePart part)
    {
        return part.PresentationFacts ?? ParseInputFallback(part.Input, NormalizeToolId(part.ToolName));
    }

    private static OpenCodeToolPresentationFacts ParseInputFallback(string? input, string canonicalId)
    {
        if (string.IsNullOrWhiteSpace(input) || Encoding.UTF8.GetByteCount(input) > MaxInputBytes)
        {
            return new OpenCodeToolPresentationFacts();
        }

        try
        {
            using var document = JsonDocument.Parse(input, new JsonDocumentOptions
            {
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow,
                MaxDepth = MaxJsonDepth,
            });
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return new OpenCodeToolPresentationFacts
                {
                    TaskInputClassification = canonicalId == "task"
                        ? OpenCodeTaskInputClassification.Malformed
                        : OpenCodeTaskInputClassification.Unknown,
                };
            }

            var root = document.RootElement;
            return new OpenCodeToolPresentationFacts
            {
                Description = ReadString(root, "description"),
                Command = ReadString(root, "command"),
                Pattern = ReadString(root, "pattern"),
                Path = ReadString(root, "path"),
                Url = ReadString(root, "url"),
                Query = ReadString(root, "query"),
                Name = ReadString(root, "name"),
                SubagentType = ReadString(root, "subagent_type"),
                Offset = ReadInt64(root, "offset"),
                Limit = ReadInt64(root, "limit"),
                ReplaceAll = ReadBoolean(root, "replaceAll"),
                Background = ReadBoolean(root, "background"),
                BackgroundMalformed = HasMalformedBoolean(root, "background"),
                QuestionCount = canonicalId == "question" ? ReadArrayLength(root, "questions") : null,
                TaskInputClassification = canonicalId == "task"
                    ? ClassifyTaskId(root)
                    : OpenCodeTaskInputClassification.Unknown,
            };
        }
        catch (JsonException)
        {
            return new OpenCodeToolPresentationFacts
            {
                TaskInputClassification = canonicalId == "task"
                    ? OpenCodeTaskInputClassification.Malformed
                    : OpenCodeTaskInputClassification.Unknown,
            };
        }
    }

    private static OpenCodeTaskInputClassification ClassifyTaskId(JsonElement root)
    {
        var matches = root.EnumerateObject()
            .Where(static property => string.Equals(property.Name, "task_id", StringComparison.OrdinalIgnoreCase))
            .Select(static property => property.Value)
            .ToArray();
        if (matches.Length == 0)
        {
            return OpenCodeTaskInputClassification.Fresh;
        }

        if (matches.Length != 1)
        {
            return OpenCodeTaskInputClassification.Ambiguous;
        }

        return matches[0].ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(matches[0].GetString())
            ? OpenCodeTaskInputClassification.Supplied
            : OpenCodeTaskInputClassification.Malformed;
    }

    private static string? ReadString(JsonElement root, string name)
    {
        return TryGetSingleProperty(root, name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static long? ReadInt64(JsonElement root, string name)
    {
        return TryGetSingleProperty(root, name, out var value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt64(out var result)
            ? result
            : null;
    }

    private static bool? ReadBoolean(JsonElement root, string name)
    {
        if (!TryGetSingleProperty(root, name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null,
        };
    }

    private static bool HasMalformedBoolean(JsonElement root, string name)
    {
        var matches = root.EnumerateObject()
            .Where(property => string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            .Select(static property => property.Value)
            .ToArray();
        return matches.Length > 1
            || (matches.Length == 1 && matches[0].ValueKind is not (JsonValueKind.True or JsonValueKind.False));
    }

    private static int? ReadArrayLength(JsonElement root, string name)
    {
        if (!TryGetSingleProperty(root, name, out var value) || value.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var count = 0;
        foreach (var _ in value.EnumerateArray())
        {
            count++;
        }

        return count;
    }

    private static bool TryGetSingleProperty(JsonElement root, string name, out JsonElement value)
    {
        value = default;
        var found = false;
        foreach (var property in root.EnumerateObject())
        {
            if (!string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (found)
            {
                value = default;
                return false;
            }

            found = true;
            value = property.Value;
        }

        return found;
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
