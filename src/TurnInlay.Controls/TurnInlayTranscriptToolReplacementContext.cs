using System.Globalization;
using System.Text;
using TurnInlay.Core;

namespace TurnInlay.Controls;

internal sealed class TurnInlayTranscriptToolReplacementContext
{
    private static readonly IReadOnlyDictionary<TurnInlayToolKey, IReadOnlyList<TurnInlayTodoItem>> EmptyTodoMap =
        new Dictionary<TurnInlayToolKey, IReadOnlyList<TurnInlayTodoItem>>();

    private static readonly IReadOnlyDictionary<TurnInlayToolKey, TurnInlaySessionBoundTask> EmptyTaskMap =
        new Dictionary<TurnInlayToolKey, TurnInlaySessionBoundTask>();

    private static readonly IReadOnlyDictionary<TurnInlayToolKey, string> EmptyFingerprintMap =
        new Dictionary<TurnInlayToolKey, string>();

    private TurnInlayTranscriptToolReplacementContext(
        IReadOnlyDictionary<TurnInlayToolKey, IReadOnlyList<TurnInlayTodoItem>> todoItemsByToolKey,
        IReadOnlyDictionary<TurnInlayToolKey, TurnInlaySessionBoundTask> tasksByToolKey,
        IReadOnlyDictionary<TurnInlayToolKey, string> fingerprintsByToolKey)
    {
        TodoItemsByToolKey = todoItemsByToolKey;
        TasksByToolKey = tasksByToolKey;
        FingerprintsByToolKey = fingerprintsByToolKey;
    }

    public static TurnInlayTranscriptToolReplacementContext Empty { get; } = new(EmptyTodoMap, EmptyTaskMap, EmptyFingerprintMap);

    private IReadOnlyDictionary<TurnInlayToolKey, IReadOnlyList<TurnInlayTodoItem>> TodoItemsByToolKey { get; }

    private IReadOnlyDictionary<TurnInlayToolKey, TurnInlaySessionBoundTask> TasksByToolKey { get; }

    private IReadOnlyDictionary<TurnInlayToolKey, string> FingerprintsByToolKey { get; }

    internal static TurnInlayTranscriptToolReplacementContext Create(
        TurnInlayTranscriptInput input,
        IReadOnlyList<TurnInlayMessage> projectedMessages,
        bool canShowTaskProgress,
        IReadOnlyList<TurnInlaySessionBoundTask> canonicalTasks)
    {
        var todoItems = canShowTaskProgress ? input.TodoItems : Array.Empty<TurnInlayTodoItem>();
        var todoItemsByToolKey = CreateTodoItemsByToolKey(projectedMessages, todoItems);
        var tasksByToolKey = CreateTasksByToolKey(input.SessionId, projectedMessages, canonicalTasks);
        if (todoItemsByToolKey.Count == 0 && tasksByToolKey.Count == 0)
        {
            return Empty;
        }

        return new TurnInlayTranscriptToolReplacementContext(
            todoItemsByToolKey,
            tasksByToolKey,
            CreateFingerprintsByToolKey(todoItemsByToolKey, tasksByToolKey));
    }

    public string GetMessageFingerprint(TurnInlayMessage message)
    {
        StringBuilder? builder = null;
        foreach (var candidate in EnumerateMessageDepthFirst(message))
        {
            if (string.IsNullOrWhiteSpace(candidate.Id))
            {
                continue;
            }

            foreach (var tool in candidate.Parts.OfType<TurnInlayToolMessagePart>())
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

    public bool TryGetTodoItems(string messageId, string callId, out IReadOnlyList<TurnInlayTodoItem> items)
    {
        return TodoItemsByToolKey.TryGetValue(CreateToolKey(messageId, callId), out items!);
    }

    public bool TryGetTask(string messageId, string callId, out TurnInlaySessionBoundTask task)
    {
        return TasksByToolKey.TryGetValue(CreateToolKey(messageId, callId), out task!);
    }

    private static IReadOnlyDictionary<TurnInlayToolKey, IReadOnlyList<TurnInlayTodoItem>> CreateTodoItemsByToolKey(
        IReadOnlyList<TurnInlayMessage> projectedMessages,
        IReadOnlyList<TurnInlayTodoItem> todoItems)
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
                .OfType<TurnInlayToolMessagePart>()
                .Select(tool => (MessageId: message.Id, Tool: tool)))
            .Where(item => IsTodoWriteToolName(item.Tool.ToolName) && !string.IsNullOrWhiteSpace(item.Tool.CallId))
            .LastOrDefault();
        if (latestTodoTool.Tool is null)
        {
            return EmptyTodoMap;
        }

        return new Dictionary<TurnInlayToolKey, IReadOnlyList<TurnInlayTodoItem>>()
        {
            [CreateToolKey(latestTodoTool.MessageId, latestTodoTool.Tool.CallId)] = todoItems.ToArray(),
        };
    }

    private static IReadOnlyDictionary<TurnInlayToolKey, TurnInlaySessionBoundTask> CreateTasksByToolKey(
        string activeSessionId,
        IReadOnlyList<TurnInlayMessage> projectedMessages,
        IReadOnlyList<TurnInlaySessionBoundTask> canonicalTasks)
    {
        if (canonicalTasks.Count == 0 || string.IsNullOrWhiteSpace(activeSessionId))
        {
            return EmptyTaskMap;
        }

        var taskTools = EnumerateMessagesDepthFirst(projectedMessages)
            .SelectMany(message => message.Parts
                .OfType<TurnInlayToolMessagePart>()
                .Where(static tool => IsTaskToolName(tool.ToolName))
                .Select(tool => (Message: message, Tool: tool)))
            .Where(static item => TurnInlayToolKey.TryCreate(item.Message.Id, item.Tool.CallId, out _))
            .GroupBy(item => new TurnInlayToolKey(item.Message.Id.Trim(), item.Tool.CallId.Trim()))
            .Where(static group => group.Count() == 1)
            .ToDictionary(static group => group.Key, static group => group.Single());

        var candidates = canonicalTasks
            .Where(task => task.Authority is TurnInlayTaskBindingAuthority.ExactLiveOrigin or TurnInlayTaskBindingAuthority.VerifiedCompletedReceipt)
            .Where(task => string.Equals(task.ParentSessionId, activeSessionId.Trim(), StringComparison.Ordinal))
            .Where(task => TurnInlayToolKey.TryCreate(task.SourceMessageId, task.ToolCallId, out _))
            .Where(task => taskTools.ContainsKey(new TurnInlayToolKey(task.SourceMessageId.Trim(), task.ToolCallId.Trim())))
            .ToArray();

        var mapped = candidates
            .GroupBy(static task => new TurnInlayToolKey(task.SourceMessageId.Trim(), task.ToolCallId.Trim()))
            .Where(static group => group.Select(task => task.ChildSession.SessionId).Distinct(StringComparer.Ordinal).Count() == 1)
            .Select(static group => group.OrderBy(task => task.Timestamp).Last())
            .ToDictionary(static task => new TurnInlayToolKey(task.SourceMessageId.Trim(), task.ToolCallId.Trim()), static task => task);

        return mapped.Count == 0 ? EmptyTaskMap : mapped;
    }

    private static int ResolveCurrentTurnStartIndex(IReadOnlyList<TurnInlayMessage> messages)
    {
        for (var index = messages.Count - 1; index >= 0; index--)
        {
            if (messages[index].Role == TurnInlayMessageRole.User && IsRealPromptMessage(messages[index]))
            {
                return index;
            }
        }

        return 0;
    }

    private static bool IsRealPromptMessage(TurnInlayMessage message)
    {
        return message.Parts.OfType<TurnInlayFileMessagePart>().Any()
               || message.Parts.OfType<TurnInlayTextMessagePart>().Any(static part =>
                   !string.IsNullOrWhiteSpace(part.Text)
                   && !part.IsSynthetic
                   && !part.IsCompactionContinue
                   && !part.IsCompactionReplay);
    }

    private static IEnumerable<TurnInlayMessage> EnumerateMessagesDepthFirst(IReadOnlyList<TurnInlayMessage> messages)
    {
        foreach (var message in messages)
        {
            foreach (var nestedMessage in EnumerateMessageDepthFirst(message))
            {
                yield return nestedMessage;
            }
        }
    }

    private static IEnumerable<TurnInlayMessage> EnumerateMessageDepthFirst(TurnInlayMessage message)
    {
        if (message.Parts.FirstOrDefault() is TurnInlayRetrySegmentMessagePart segment)
        {
            yield return segment.Source with { Parts = segment.Source.Parts.Skip(segment.Start).Take(segment.End - segment.Start).ToArray() };
            yield break;
        }
        yield return message;
        foreach (var part in message.Parts)
        {
            var nested = part switch
            {
                TurnInlayWorkingSpanMessagePart working => working.Messages,
                _ => Array.Empty<TurnInlayMessage>(),
            };

            foreach (var nestedMessage in EnumerateMessagesDepthFirst(nested))
            {
                yield return nestedMessage;
            }
        }
    }

    private static IReadOnlyDictionary<TurnInlayToolKey, string> CreateFingerprintsByToolKey(
        IReadOnlyDictionary<TurnInlayToolKey, IReadOnlyList<TurnInlayTodoItem>> todoItemsByToolKey,
        IReadOnlyDictionary<TurnInlayToolKey, TurnInlaySessionBoundTask> tasksByToolKey)
    {
        if (todoItemsByToolKey.Count == 0 && tasksByToolKey.Count == 0)
        {
            return EmptyFingerprintMap;
        }

        var fingerprints = new Dictionary<TurnInlayToolKey, string>();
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

    private static string CreateTodoFingerprint(IReadOnlyList<TurnInlayTodoItem> todoItems)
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

    private static string CreateTaskFingerprint(TurnInlaySessionBoundTask task)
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

    private static void AppendActivitySummaryFingerprint(StringBuilder builder, TurnInlayTaskActivitySummary? summary)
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

    private static TurnInlayToolKey CreateToolKey(string messageId, string callId)
    {
        return new TurnInlayToolKey(messageId.Trim(), callId.Trim());
    }

    private static bool IsTodoWriteToolName(string? toolName)
    {
        if (string.IsNullOrWhiteSpace(toolName))
        {
            return false;
        }

        return TurnInlayToolIdentity.Is(toolName, "todowrite");
    }

    private static bool IsTaskToolName(string? toolName)
    {
        return TurnInlayToolIdentity.Is(toolName, "task");
    }
}
