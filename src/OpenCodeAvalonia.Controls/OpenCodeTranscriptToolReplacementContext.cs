using System.Globalization;
using System.Text;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal sealed class OpenCodeTranscriptToolReplacementContext
{
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<OpenCodeTodoItem>> EmptyTodoMap =
        new Dictionary<string, IReadOnlyList<OpenCodeTodoItem>>(StringComparer.Ordinal);

    private static readonly IReadOnlyDictionary<string, OpenCodeSessionBoundTask> EmptyTaskMap =
        new Dictionary<string, OpenCodeSessionBoundTask>(StringComparer.Ordinal);

    private static readonly IReadOnlyDictionary<string, string> EmptyFingerprintMap =
        new Dictionary<string, string>(StringComparer.Ordinal);

    private OpenCodeTranscriptToolReplacementContext(
        IReadOnlyDictionary<string, IReadOnlyList<OpenCodeTodoItem>> todoItemsByToolKey,
        IReadOnlyDictionary<string, OpenCodeSessionBoundTask> tasksByToolKey,
        IReadOnlyDictionary<string, string> fingerprintsByToolKey)
    {
        TodoItemsByToolKey = todoItemsByToolKey;
        TasksByToolKey = tasksByToolKey;
        FingerprintsByToolKey = fingerprintsByToolKey;
    }

    public static OpenCodeTranscriptToolReplacementContext Empty { get; } = new(EmptyTodoMap, EmptyTaskMap, EmptyFingerprintMap);

    private IReadOnlyDictionary<string, IReadOnlyList<OpenCodeTodoItem>> TodoItemsByToolKey { get; }

    private IReadOnlyDictionary<string, OpenCodeSessionBoundTask> TasksByToolKey { get; }

    private IReadOnlyDictionary<string, string> FingerprintsByToolKey { get; }

    public static OpenCodeTranscriptToolReplacementContext Create(
        IOpenCodeSession session,
        IReadOnlyList<OpenCodeMessage> projectedMessages,
        bool canShowTaskProgress)
    {
        var todoItems = canShowTaskProgress ? GetTaskProgressItems(session) : Array.Empty<OpenCodeTodoItem>();
        var todoItemsByToolKey = CreateTodoItemsByToolKey(projectedMessages, todoItems);
        var tasksByToolKey = CreateTasksByToolKey(session, projectedMessages);
        if (todoItemsByToolKey.Count == 0 && tasksByToolKey.Count == 0)
        {
            return Empty;
        }

        return new OpenCodeTranscriptToolReplacementContext(
            todoItemsByToolKey,
            tasksByToolKey,
            CreateFingerprintsByToolKey(todoItemsByToolKey, tasksByToolKey));
    }

    public string GetMessageFingerprint(OpenCodeMessage message)
    {
        StringBuilder? builder = null;
        foreach (var candidate in EnumerateMessageDepthFirst(message))
        {
            if (string.IsNullOrWhiteSpace(candidate.Id))
            {
                continue;
            }

            foreach (var tool in candidate.Parts.OfType<OpenCodeToolMessagePart>())
            {
                if (string.IsNullOrWhiteSpace(tool.CallId)
                    || (!IsTodoWriteToolName(tool.ToolName) && !IsTaskToolName(tool.ToolName)))
                {
                    continue;
                }

                builder ??= new StringBuilder();
                var key = CreateToolKey(candidate.Id, tool.CallId);
                AppendFingerprintValue(builder, key);
                AppendFingerprintValue(builder, FingerprintsByToolKey.TryGetValue(key, out var fingerprint) ? fingerprint : null);
            }
        }

        return builder?.ToString() ?? string.Empty;
    }

    public bool TryGetTodoItems(string messageId, string callId, out IReadOnlyList<OpenCodeTodoItem> items)
    {
        return TodoItemsByToolKey.TryGetValue(CreateToolKey(messageId, callId), out items!);
    }

    public bool TryGetTask(string messageId, string callId, out OpenCodeSessionBoundTask task)
    {
        return TasksByToolKey.TryGetValue(CreateToolKey(messageId, callId), out task!);
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<OpenCodeTodoItem>> CreateTodoItemsByToolKey(
        IReadOnlyList<OpenCodeMessage> projectedMessages,
        IReadOnlyList<OpenCodeTodoItem> todoItems)
    {
        if (todoItems.Count == 0)
        {
            return EmptyTodoMap;
        }

        var visibleMessages = EnumerateMessagesDepthFirst(projectedMessages).ToArray();
        var currentTurnStartIndex = ResolveCurrentTurnStartIndex(visibleMessages);
        var latestTodoTool = visibleMessages
            .Skip(currentTurnStartIndex)
            .SelectMany(message => message.Parts
                .OfType<OpenCodeToolMessagePart>()
                .Select(tool => (MessageId: message.Id, Tool: tool)))
            .Where(item => IsTodoWriteToolName(item.Tool.ToolName) && !string.IsNullOrWhiteSpace(item.Tool.CallId))
            .LastOrDefault();
        if (latestTodoTool.Tool is null)
        {
            return EmptyTodoMap;
        }

        return new Dictionary<string, IReadOnlyList<OpenCodeTodoItem>>(StringComparer.Ordinal)
        {
            [CreateToolKey(latestTodoTool.MessageId, latestTodoTool.Tool.CallId)] = todoItems.ToArray(),
        };
    }

    private static IReadOnlyDictionary<string, OpenCodeSessionBoundTask> CreateTasksByToolKey(
        IOpenCodeSession session,
        IReadOnlyList<OpenCodeMessage> projectedMessages)
    {
        if (session is not IOpenCodeChildTaskLifecycleSession lifecycleSession
            || lifecycleSession.ChildTaskLifecycles.Count == 0
            || string.IsNullOrWhiteSpace(session.SessionId))
        {
            return EmptyTaskMap;
        }

        var activitySummariesByChildSessionId = session is IOpenCodeChildTaskActivitySession activitySession
            ? activitySession.ChildTaskActivitySummaries
            : new Dictionary<string, OpenCodeTaskActivitySummary>(StringComparer.Ordinal);
        var taskTools = EnumerateMessagesDepthFirst(projectedMessages)
            .SelectMany(message => message.Parts
                .OfType<OpenCodeToolMessagePart>()
                .Where(static tool => IsTaskToolName(tool.ToolName) && !string.IsNullOrWhiteSpace(tool.CallId))
                .Select(tool => (Message: message, Tool: tool)))
            .GroupBy(item => CreateToolKey(item.Message.Id, item.Tool.CallId), StringComparer.Ordinal)
            .Where(static group => group.Count() == 1)
            .ToDictionary(static group => group.Key, static group => group.Single(), StringComparer.Ordinal);

        var candidates = new List<OpenCodeSessionBoundTask>();
        foreach (var lifecycle in lifecycleSession.ChildTaskLifecycles)
        {
            if (TryCreateSessionBoundTask(session.SessionId, lifecycle, taskTools, activitySummariesByChildSessionId, out var task))
            {
                candidates.Add(task);
            }
        }

        var mapped = candidates
            .GroupBy(static task => CreateToolKey(task.SourceMessageId, task.ToolCallId), StringComparer.Ordinal)
            .Where(static group => group.Select(task => task.ChildSession.SessionId).Distinct(StringComparer.Ordinal).Count() == 1)
            .Select(static group => group.OrderBy(task => task.Timestamp).Last())
            .ToDictionary(static task => CreateToolKey(task.SourceMessageId, task.ToolCallId), static task => task, StringComparer.Ordinal);

        return mapped.Count == 0 ? EmptyTaskMap : mapped;
    }

    private static int ResolveCurrentTurnStartIndex(IReadOnlyList<OpenCodeMessage> messages)
    {
        for (var index = messages.Count - 1; index >= 0; index--)
        {
            if (messages[index].Role == OpenCodeMessageRole.User && IsRealPromptMessage(messages[index]))
            {
                return index;
            }
        }

        return 0;
    }

    private static bool IsRealPromptMessage(OpenCodeMessage message)
    {
        return message.Parts.OfType<OpenCodeFileMessagePart>().Any()
               || message.Parts.OfType<OpenCodeTextMessagePart>().Any(static part =>
                   !string.IsNullOrWhiteSpace(part.Text)
                   && !part.IsSynthetic
                   && !part.IsCompactionContinue
                   && !part.IsCompactionReplay);
    }

    private static bool TryCreateSessionBoundTask(
        string activeSessionId,
        OpenCodeChildTaskLifecycle lifecycle,
        IReadOnlyDictionary<string, (OpenCodeMessage Message, OpenCodeToolMessagePart Tool)> taskTools,
        IReadOnlyDictionary<string, OpenCodeTaskActivitySummary> activitySummariesByChildSessionId,
        out OpenCodeSessionBoundTask task)
    {
        task = null!;
        if (string.IsNullOrWhiteSpace(lifecycle.ParentSessionId)
            || string.IsNullOrWhiteSpace(lifecycle.SourceMessageId)
            || string.IsNullOrWhiteSpace(lifecycle.ToolCallId)
            || string.IsNullOrWhiteSpace(lifecycle.ChildSession.SessionId)
            || string.IsNullOrWhiteSpace(lifecycle.ChildSession.ParentSessionId)
            || !string.Equals(lifecycle.ParentSessionId.Trim(), activeSessionId.Trim(), StringComparison.Ordinal)
            || !string.Equals(lifecycle.ChildSession.ParentSessionId.Trim(), lifecycle.ParentSessionId.Trim(), StringComparison.Ordinal)
            || (!string.IsNullOrWhiteSpace(lifecycle.ChildSession.SourceMessageId)
                && !string.Equals(lifecycle.ChildSession.SourceMessageId.Trim(), lifecycle.SourceMessageId.Trim(), StringComparison.Ordinal))
            || (!string.IsNullOrWhiteSpace(lifecycle.ChildSession.SourceToolCallId)
                && !string.Equals(lifecycle.ChildSession.SourceToolCallId.Trim(), lifecycle.ToolCallId.Trim(), StringComparison.Ordinal)))
        {
            return false;
        }

        if (!taskTools.TryGetValue(CreateToolKey(lifecycle.SourceMessageId, lifecycle.ToolCallId), out var source)
            || source.Tool.Status != lifecycle.Status)
        {
            return false;
        }

        var key = new OpenCodeSessionBoundTaskKey(lifecycle.ParentSessionId.Trim(), lifecycle.SourceMessageId.Trim(), lifecycle.ToolCallId.Trim());
        var child = lifecycle.ChildSession with
        {
            SessionId = lifecycle.ChildSession.SessionId.Trim(),
            ParentSessionId = key.ParentSessionId,
            SourceMessageId = key.SourceMessageId,
            SourceToolCallId = key.ToolCallId,
        };
        task = new OpenCodeSessionBoundTask(
            key,
            child,
            source.Tool.Status,
            source.Tool.Title,
            source.Tool.Input,
            source.Tool.Summary,
            source.Tool.ErrorText,
            lifecycle.Timestamp,
            OpenCodeTaskActivitySummaryProjection.SelectForTask(
                lifecycle,
                child.SessionId,
                source.Tool,
                activitySummariesByChildSessionId));
        return true;
    }

    private static IEnumerable<OpenCodeMessage> EnumerateMessagesDepthFirst(IReadOnlyList<OpenCodeMessage> messages)
    {
        foreach (var message in messages)
        {
            foreach (var nestedMessage in EnumerateMessageDepthFirst(message))
            {
                yield return nestedMessage;
            }
        }
    }

    private static IEnumerable<OpenCodeMessage> EnumerateMessageDepthFirst(OpenCodeMessage message)
    {
        yield return message;
        foreach (var part in message.Parts)
        {
            var nested = part switch
            {
                OpenCodeWorkingSpanMessagePart working => working.Messages,
                OpenCodeCompactionSummaryMessagePart summary => summary.Messages,
                _ => Array.Empty<OpenCodeMessage>(),
            };

            foreach (var nestedMessage in EnumerateMessagesDepthFirst(nested))
            {
                yield return nestedMessage;
            }
        }
    }

    private static IReadOnlyList<OpenCodeTodoItem> GetTaskProgressItems(IOpenCodeSession session)
    {
        return session is IOpenCodeTaskProgressSession taskProgressSession
            ? taskProgressSession.TodoItems
            : session.Capabilities.TodoItems;
    }

    private static IReadOnlyDictionary<string, string> CreateFingerprintsByToolKey(
        IReadOnlyDictionary<string, IReadOnlyList<OpenCodeTodoItem>> todoItemsByToolKey,
        IReadOnlyDictionary<string, OpenCodeSessionBoundTask> tasksByToolKey)
    {
        if (todoItemsByToolKey.Count == 0 && tasksByToolKey.Count == 0)
        {
            return EmptyFingerprintMap;
        }

        var fingerprints = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in todoItemsByToolKey)
        {
            fingerprints[pair.Key] = CreateTodoFingerprint(pair.Value);
        }

        foreach (var pair in tasksByToolKey)
        {
            fingerprints[pair.Key] = CreateTaskFingerprint(pair.Value);
        }

        return fingerprints;
    }

    private static string CreateTodoFingerprint(IReadOnlyList<OpenCodeTodoItem> todoItems)
    {
        var builder = new StringBuilder();
        builder.Append('|').Append(todoItems.Count.ToString(CultureInfo.InvariantCulture));
        foreach (var item in todoItems)
        {
            AppendFingerprintValue(builder, item.Content);
            AppendFingerprintValue(builder, ((int)item.Status).ToString(CultureInfo.InvariantCulture));
            AppendFingerprintValue(builder, item.RawStatus);
        }

        return builder.ToString();
    }

    private static string CreateTaskFingerprint(OpenCodeSessionBoundTask task)
    {
        var builder = new StringBuilder();
        AppendFingerprintValue(builder, task.ChildSession.SessionId);
        AppendFingerprintValue(builder, task.ChildSession.DisplayTitle);
        AppendFingerprintValue(builder, task.Input);
        AppendFingerprintValue(builder, ((int)task.Status).ToString(CultureInfo.InvariantCulture));
        AppendActivitySummaryFingerprint(builder, task.ActivitySummary);
        return builder.ToString();
    }

    private static void AppendActivitySummaryFingerprint(StringBuilder builder, OpenCodeTaskActivitySummary? summary)
    {
        if (summary is null)
        {
            AppendFingerprintValue(builder, null);
            return;
        }

        AppendFingerprintValue(builder, ((int)summary.Kind).ToString(CultureInfo.InvariantCulture));
        AppendFingerprintValue(builder, summary.ToolName);
        AppendFingerprintValue(builder, summary.Title);
        AppendFingerprintValue(builder, ((int)summary.Status).ToString(CultureInfo.InvariantCulture));
        AppendFingerprintValue(builder, summary.ToolCallCount?.ToString(CultureInfo.InvariantCulture));
        AppendFingerprintValue(builder, summary.RetryAttempt?.ToString(CultureInfo.InvariantCulture));
        AppendFingerprintValue(builder, summary.Duration?.Ticks.ToString(CultureInfo.InvariantCulture));
    }

    private static void AppendFingerprintValue(StringBuilder builder, string? value)
    {
        value ??= string.Empty;
        builder.Append('|');
        builder.Append(value.Length.ToString(CultureInfo.InvariantCulture));
        builder.Append(':');
        builder.Append(value);
    }

    private static string CreateToolKey(string messageId, string callId)
    {
        return $"{messageId.Trim()}\u001f{callId.Trim()}";
    }

    private static bool IsTodoWriteToolName(string? toolName)
    {
        if (string.IsNullOrWhiteSpace(toolName))
        {
            return false;
        }

        var normalized = new string(toolName.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
        return string.Equals(normalized, "todowrite", StringComparison.Ordinal)
               || string.Equals(normalized, "todo", StringComparison.Ordinal);
    }

    private static bool IsTaskToolName(string? toolName)
    {
        return string.Equals(toolName, "task", StringComparison.OrdinalIgnoreCase);
    }
}
