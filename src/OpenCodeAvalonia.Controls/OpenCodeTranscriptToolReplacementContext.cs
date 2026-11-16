using System.Globalization;
using System.Text;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal sealed class OpenCodeTranscriptToolReplacementContext
{
    private static readonly IReadOnlyDictionary<OpenCodeToolKey, IReadOnlyList<OpenCodeTodoItem>> EmptyTodoMap =
        new Dictionary<OpenCodeToolKey, IReadOnlyList<OpenCodeTodoItem>>();

    private static readonly IReadOnlyDictionary<OpenCodeToolKey, OpenCodeSessionBoundTask> EmptyTaskMap =
        new Dictionary<OpenCodeToolKey, OpenCodeSessionBoundTask>();

    private static readonly IReadOnlyDictionary<OpenCodeToolKey, string> EmptyFingerprintMap =
        new Dictionary<OpenCodeToolKey, string>();

    private OpenCodeTranscriptToolReplacementContext(
        IReadOnlyDictionary<OpenCodeToolKey, IReadOnlyList<OpenCodeTodoItem>> todoItemsByToolKey,
        IReadOnlyDictionary<OpenCodeToolKey, OpenCodeSessionBoundTask> tasksByToolKey,
        IReadOnlyDictionary<OpenCodeToolKey, string> fingerprintsByToolKey)
    {
        TodoItemsByToolKey = todoItemsByToolKey;
        TasksByToolKey = tasksByToolKey;
        FingerprintsByToolKey = fingerprintsByToolKey;
    }

    public static OpenCodeTranscriptToolReplacementContext Empty { get; } = new(EmptyTodoMap, EmptyTaskMap, EmptyFingerprintMap);

    private IReadOnlyDictionary<OpenCodeToolKey, IReadOnlyList<OpenCodeTodoItem>> TodoItemsByToolKey { get; }

    private IReadOnlyDictionary<OpenCodeToolKey, OpenCodeSessionBoundTask> TasksByToolKey { get; }

    private IReadOnlyDictionary<OpenCodeToolKey, string> FingerprintsByToolKey { get; }

    public static OpenCodeTranscriptToolReplacementContext Create(
        IOpenCodeSession session,
        IReadOnlyList<OpenCodeMessage> projectedMessages,
        bool canShowTaskProgress,
        IReadOnlyList<OpenCodeSessionBoundTask> canonicalTasks)
    {
        return Create(session.CaptureTranscriptInput(), projectedMessages, canShowTaskProgress, canonicalTasks);
    }

    internal static OpenCodeTranscriptToolReplacementContext Create(
        OpenCodeTranscriptInput input,
        IReadOnlyList<OpenCodeMessage> projectedMessages,
        bool canShowTaskProgress,
        IReadOnlyList<OpenCodeSessionBoundTask> canonicalTasks)
    {
        var todoItems = canShowTaskProgress ? input.TodoItems : Array.Empty<OpenCodeTodoItem>();
        var todoItemsByToolKey = CreateTodoItemsByToolKey(projectedMessages, todoItems);
        var tasksByToolKey = CreateTasksByToolKey(input.SessionId, projectedMessages, canonicalTasks);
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
                AppendFingerprintValue(builder, key.MessageId);
                AppendFingerprintValue(builder, key.CallId);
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

    private static IReadOnlyDictionary<OpenCodeToolKey, IReadOnlyList<OpenCodeTodoItem>> CreateTodoItemsByToolKey(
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

        return new Dictionary<OpenCodeToolKey, IReadOnlyList<OpenCodeTodoItem>>()
        {
            [CreateToolKey(latestTodoTool.MessageId, latestTodoTool.Tool.CallId)] = todoItems.ToArray(),
        };
    }

    private static IReadOnlyDictionary<OpenCodeToolKey, OpenCodeSessionBoundTask> CreateTasksByToolKey(
        string activeSessionId,
        IReadOnlyList<OpenCodeMessage> projectedMessages,
        IReadOnlyList<OpenCodeSessionBoundTask> canonicalTasks)
    {
        if (canonicalTasks.Count == 0 || string.IsNullOrWhiteSpace(activeSessionId))
        {
            return EmptyTaskMap;
        }

        var taskTools = EnumerateMessagesDepthFirst(projectedMessages)
            .SelectMany(message => message.Parts
                .OfType<OpenCodeToolMessagePart>()
                .Where(static tool => IsTaskToolName(tool.ToolName))
                .Select(tool => (Message: message, Tool: tool)))
            .Where(static item => OpenCodeToolKey.TryCreate(item.Message.Id, item.Tool.CallId, out _))
            .GroupBy(item => new OpenCodeToolKey(item.Message.Id.Trim(), item.Tool.CallId.Trim()))
            .Where(static group => group.Count() == 1)
            .ToDictionary(static group => group.Key, static group => group.Single());

        var candidates = canonicalTasks
            .Where(task => task.Authority is OpenCodeTaskBindingAuthority.ExactLiveOrigin or OpenCodeTaskBindingAuthority.VerifiedCompletedReceipt)
            .Where(task => string.Equals(task.ParentSessionId, activeSessionId.Trim(), StringComparison.Ordinal))
            .Where(task => OpenCodeToolKey.TryCreate(task.SourceMessageId, task.ToolCallId, out _))
            .Where(task => taskTools.ContainsKey(new OpenCodeToolKey(task.SourceMessageId.Trim(), task.ToolCallId.Trim())))
            .ToArray();

        var mapped = candidates
            .GroupBy(static task => new OpenCodeToolKey(task.SourceMessageId.Trim(), task.ToolCallId.Trim()))
            .Where(static group => group.Select(task => task.ChildSession.SessionId).Distinct(StringComparer.Ordinal).Count() == 1)
            .Select(static group => group.OrderBy(task => task.Timestamp).Last())
            .ToDictionary(static task => new OpenCodeToolKey(task.SourceMessageId.Trim(), task.ToolCallId.Trim()), static task => task);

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
        if (message.Parts.FirstOrDefault() is OpenCodeRetrySegmentMessagePart segment)
        {
            yield return segment.Source with { Parts = segment.Source.Parts.Skip(segment.Start).Take(segment.End - segment.Start).ToArray() };
            yield break;
        }
        yield return message;
        foreach (var part in message.Parts)
        {
            var nested = part switch
            {
                OpenCodeWorkingSpanMessagePart working => working.Messages,
                _ => Array.Empty<OpenCodeMessage>(),
            };

            foreach (var nestedMessage in EnumerateMessagesDepthFirst(nested))
            {
                yield return nestedMessage;
            }
        }
    }

    private static IReadOnlyDictionary<OpenCodeToolKey, string> CreateFingerprintsByToolKey(
        IReadOnlyDictionary<OpenCodeToolKey, IReadOnlyList<OpenCodeTodoItem>> todoItemsByToolKey,
        IReadOnlyDictionary<OpenCodeToolKey, OpenCodeSessionBoundTask> tasksByToolKey)
    {
        if (todoItemsByToolKey.Count == 0 && tasksByToolKey.Count == 0)
        {
            return EmptyFingerprintMap;
        }

        var fingerprints = new Dictionary<OpenCodeToolKey, string>();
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
        AppendFingerprintValue(builder, task.ParentSessionId);
        AppendFingerprintValue(builder, task.SourceMessageId);
        AppendFingerprintValue(builder, task.ToolCallId);
        AppendFingerprintValue(builder, task.ChildSession.SessionId);
        AppendFingerprintValue(builder, task.ChildSession.ParentSessionId);
        AppendFingerprintValue(builder, task.ChildSession.SourceMessageId);
        AppendFingerprintValue(builder, task.ChildSession.SourceToolCallId);
        AppendFingerprintValue(builder, task.ChildSession.DisplayTitle);
        AppendFingerprintValue(builder, task.Title);
        AppendFingerprintValue(builder, task.Input);
        AppendFingerprintValue(builder, task.Output);
        AppendFingerprintValue(builder, task.ErrorText);
        AppendFingerprintValue(builder, ((int)task.Status).ToString(CultureInfo.InvariantCulture));
        AppendFingerprintValue(builder, ((int)task.Authority).ToString(CultureInfo.InvariantCulture));
        AppendFingerprintValue(builder, task.OriginAgent);
        AppendFingerprintValue(builder, ((int)task.OriginAgentProvenance).ToString(CultureInfo.InvariantCulture));
        AppendFingerprintValue(builder, ((int)task.InputAgentProvenance).ToString(CultureInfo.InvariantCulture));
        AppendFingerprintValue(builder, task.OriginBackground?.ToString(CultureInfo.InvariantCulture));
        AppendFingerprintValue(builder, task.IsCompacted.ToString());
        AppendFingerprintValue(builder, task.VerifiedDescription);
        AppendFingerprintValue(builder, ((int)task.InputClassification).ToString(CultureInfo.InvariantCulture));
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

    private static OpenCodeToolKey CreateToolKey(string messageId, string callId)
    {
        return new OpenCodeToolKey(messageId.Trim(), callId.Trim());
    }

    private static bool IsTodoWriteToolName(string? toolName)
    {
        if (string.IsNullOrWhiteSpace(toolName))
        {
            return false;
        }

        return OpenCodeToolIdentity.Is(toolName, "todowrite");
    }

    private static bool IsTaskToolName(string? toolName)
    {
        return OpenCodeToolIdentity.Is(toolName, "task");
    }
}
