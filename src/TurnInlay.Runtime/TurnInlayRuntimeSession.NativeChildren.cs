using System.Text.Json;
using System.Text.Json.Nodes;
using TurnInlay.Core;
using static TurnInlay.Runtime.NativeJson;

namespace TurnInlay.Runtime;

public sealed partial class TurnInlayRuntimeSession
{
    // Only invocation facts and pending requests are retained here, never child transcript bodies.
    private sealed record NativeChildTask(TurnInlaySessionBoundTaskKey Key, JsonObject Origin, DateTimeOffset Timestamp);
    private sealed record NativeChildReceipt(JsonObject Data, JsonObject[] Permissions, JsonObject[] Forms, TurnInlayApprovalHistoryRecord[] History);
    private readonly Dictionary<TurnInlaySessionBoundTaskKey, NativeChildReceipt> _childReceipts = [];
    private readonly SemaphoreSlim _childReads = new(1, 1);

    public IReadOnlyList<TurnInlayChildTaskLifecycle> ChildTaskLifecycles { get; private set; } = [];
    public IReadOnlyDictionary<TurnInlaySessionBoundTaskKey, TurnInlayTaskActivitySummary> ChildTaskActivitySummaries { get; private set; }
        = new Dictionary<TurnInlaySessionBoundTaskKey, TurnInlayTaskActivitySummary>();
    public TurnInlayApprovalRequest? RoutedPendingApproval { get; private set; }
    public TurnInlayQuestionRequest? RoutedPendingQuestion { get; private set; }
    public IReadOnlyList<TurnInlayTodoItem> TodoItems { get; private set; } = [];

    private void ClearChildTasks()
    {
        _childReceipts.Clear();
        _backgroundTasks.Clear();
        _backgroundJobs = [];
        BackgroundActivities = [];
        _events?.SetRelatedSessions([]);
        ChildTaskLifecycles = [];
        ChildTaskActivitySummaries = new Dictionary<TurnInlaySessionBoundTaskKey, TurnInlayTaskActivitySummary>();
        RoutedPendingApproval = null; RoutedPendingQuestion = null;
        ApprovalHistory = _native.ApprovalHistory.Values.ToArray();
    }

    // The selected body shares the same projection owner as the current window.
    private NativeChildTask[] NativeChildTasks()
    {
        var messages = _native.OrderedMessages().Concat(_selectedNative?.OrderedMessages() ?? []).ToArray();
        var visible = messages
        .Where(message => String(message, "type") == "assistant")
        .SelectMany(message => Objects(message["content"]).Where(tool => String(tool, "name") == "subagent")
            .Select(tool => (Message: message, Tool: tool, Origin: tool["state"]?["metadata"]?["experimental"]?["subagent"] as JsonObject)))
        .GroupBy(item => (String(item.Message, "id"), String(item.Tool, "id")))
        .Where(group => group.Count() == 1).Select(group => group.Single())
        .Where(item => item.Origin is { } origin && ValidSubagentOrigin(origin, SessionId)
            && String(origin, "parentMessageID") == String(item.Message, "id") && String(origin, "toolCallID") == String(item.Tool, "id")
            && !_retiredTranscriptOwners.Contains(String(item.Message, "id")!) && !_stagedRetiredOwners.Contains(String(item.Message, "id")!))
        .Select(item => new NativeChildTask(new(SessionId, String(item.Message, "id")!, String(item.Tool, "id")!), Copy(item.Origin!),
            Time(item.Tool["time"])))
        .ToArray();
        return visible.Concat(_backgroundTasks.Values.Where(task => !_retiredTranscriptOwners.Contains(task.Key.SourceMessageId)
            && !_stagedRetiredOwners.Contains(task.Key.SourceMessageId)
            && (!messages.Any(message => String(message, "id") == task.Key.SourceMessageId)
                || visible.Any(source => source.Key == task.Key && SameInvocation(source.Origin, task.Origin)))))
        .GroupBy(task => task.Key).Where(group => group.All(task => SameInvocation(group.First().Origin, task.Origin)))
        .Select(group => group.Last()).ToArray();
    }

    private static TurnInlayToolStatus ToolStatus(string? status) => status switch
    {
        "streaming" or "pending" => TurnInlayToolStatus.Pending, "running" => TurnInlayToolStatus.Running,
        // A checkpoint ends the invocation successfully, not the child's assignment.
        // Only a native "completed" receipt below authorizes the final-summary projection.
        "completed" or "compacted" => TurnInlayToolStatus.Completed, _ => TurnInlayToolStatus.Error,
    };
    private static string ChildPath(string id, string suffix = "") => "/api/session/" + Uri.EscapeDataString(id) + suffix;
    private static string ChildReceiptPath(TurnInlaySessionBoundTaskKey key) => "/api/experimental/session/"
        + Uri.EscapeDataString(key.ParentSessionId) + "/subagent/" + Uri.EscapeDataString(key.SourceMessageId) + "/" + Uri.EscapeDataString(key.ToolCallId);
    private static bool SameInvocation(JsonNode? a, JsonNode? b) => ValidSubagentOrigin(a, String(a, "parentSessionID"))
        && ValidSubagentOrigin(b, String(a, "parentSessionID"))
        && new[] { "parentSessionID", "parentMessageID", "toolCallID", "childSessionID", "promptID", "agent", "description" }
         .All(field => String(a, field) is { } value && value == String(b, field)) && Bool(a, "resumed") == Bool(b, "resumed");
    private static bool CanRoute(NativeChildTask task, JsonObject receipt) => Bool(receipt, "current") && Bool(receipt, "routing")
        && String(receipt, "status") == "running" && SameInvocation(task.Origin, receipt["origin"]);
    private static bool OwnsRequest(JsonObject receipt, JsonObject request, bool form)
    {
        var source = form ? request["metadata"]?["tool"] : request["source"];
        return (form || String(source, "type") == "tool") && String(request, "sessionID") == String(receipt["origin"], "childSessionID")
            && Objects(receipt["tools"]).Any(tool => String(tool, "messageID") == String(source, "messageID")
                && String(tool, "id") == String(source, "id") && String(tool, "status") == "running");
    }

    private async Task HandleChildEventAsync(long generation, string? childId, JsonObject envelope, CancellationToken token)
    {
        var type = String(envelope, "type")!;
        lock (_sync)
        {
            if (_disposed || generation != _generation || _baselineEvents is not null || childId is null
                || !NativeChildTasks().Any(task => String(task.Origin, "childSessionID") == childId)) return;
            // Text/reasoning bodies stay with the child session. Only canonical activity boundaries trigger reads.
            if (type.Contains(".delta", StringComparison.Ordinal) || type.StartsWith("session.text.", StringComparison.Ordinal)
                || type.StartsWith("session.reasoning.", StringComparison.Ordinal)) return;
        }
        await RefreshChildTasksAsync(generation, token, refreshBackground: false, childId: childId).ConfigureAwait(false);
    }

    // A parent tool update can change only its exact invocation. Ordinary tools must
    // never turn into background discovery or a scan of every unrelated child's requests.
    private TurnInlaySessionBoundTaskKey? EventChildTask(JsonObject envelope)
    {
        var type = String(envelope, "type");
        if (type is not ("session.tool.subagent.bound" or "session.tool.progress" or "session.tool.success" or "session.tool.failed")) return null;
        var message = String(envelope["data"], "assistantMessageID");
        var call = String(envelope["data"], "id");
        if (message is null || call is null) return null;
        var key = new TurnInlaySessionBoundTaskKey(SessionId, message, call);
        return String(EventTool(envelope), "name") == "subagent" || _backgroundTasks.ContainsKey(key) ? key : null;
    }

    private JsonObject? EventTool(JsonObject envelope)
    {
        var id = String(envelope["data"], "assistantMessageID") ?? "";
        var message = _native.Messages.GetValueOrDefault(id) ?? _selectedNative?.Messages.GetValueOrDefault(id);
        return Objects(message?["content"]).LastOrDefault(tool => String(tool, "type") == "tool" && String(tool, "id") == String(envelope["data"], "id"));
    }

    private async Task RefreshChildTasksAsync(long generation, CancellationToken token, bool refreshBackground = true,
        string? childId = null, TurnInlaySessionBoundTaskKey? invocation = null, bool changedBackgroundOnly = false)
    {
        await _childReads.WaitAsync(token).ConfigureAwait(false);
        try
        {
            var tasks = new List<(NativeChildTask Task, JsonObject? Snapshot)>();
            string parentId;
            long selection;
            Dictionary<TurnInlaySessionBoundTaskKey, NativeChildReceipt>? previous;
            lock (_sync)
            {
                if (_disposed || generation != _generation || _baselineEvents is not null) return;
                parentId = SessionId;
                previous = changedBackgroundOnly ? new(_childReceipts) : null;
                selection = _selection;
            }
            var background = refreshBackground
                ? await RequestAsync(HttpMethod.Get, "/api/experimental/session/" + Uri.EscapeDataString(parentId) + "/background", null, token).ConfigureAwait(false) : null;
            lock (_sync)
            {
                if (_disposed || generation != _generation || _baselineEvents is not null) return;
                if (background is not null) LoadBackgroundSnapshot(background, parentId);
                if (selection != _selection) previous = null;
                selection = _selection;
                var allTasks = NativeChildTasks();
                foreach (var task in allTasks)
                {
                    if (childId is not null && String(task.Origin, "childSessionID") != childId
                        || invocation is not null && task.Key != invocation) continue;
                    JsonObject? facts = null;
                    if (previous is not null && previous.TryGetValue(task.Key, out var old) && SameInvocation(task.Origin, old.Data["origin"])
                        && _childReceipts.TryGetValue(task.Key, out var current))
                    {
                        // Permissions and forms can settle without advancing the receipt.
                        if (ReferenceEquals(old.Data, current.Data) && !CanRoute(task, current.Data)) continue;
                        if (_backgroundTasks.ContainsKey(task.Key)) facts = current.Data;
                    }
                    // Cold discoveries need a fresh receipt after subscribing below.
                    tasks.Add((task, facts));
                }
                PublishChildTasks(allTasks);
            }
            foreach (var (task, snapshot) in tasks)
            {
                var receipt = snapshot;
                if (receipt is null)
                {
                    var response = await RequestAsync(HttpMethod.Get, ChildReceiptPath(task.Key), null, token).ConfigureAwait(false);
                    receipt = response["data"] as JsonObject;
                    receipt?.Remove("output");
                }
                JsonObject[] permissions = [], forms = [];
                TurnInlayApprovalHistoryRecord[] history = [];
                if (receipt is not null && SameInvocation(task.Origin, receipt["origin"]))
                {
                    var id = String(task.Origin, "childSessionID")!;
                    var info = await RequestAsync(HttpMethod.Get, ChildPath(id), null, token).ConfigureAwait(false);
                    _ = ReadDirectory(info["data"]?["location"]);
                    if (String(info["data"], "id") != id || String(info["data"], "parentID") != task.Key.ParentSessionId)
                        throw new InvalidDataException("Child identity or parent changed.");
                    history = Objects(info["data"]?["metadata"]?["turnInlayApprovalHistory"])
                        .Select(node => node.Deserialize<TurnInlayApprovalHistoryRecord>()!)
                        .Where(record => record.SessionId == id && Objects(receipt["tools"]).Any(tool =>
                            String(tool, "messageID") == record.MessageId && String(tool, "id") == record.ToolCallId)).ToArray();
                    if (CanRoute(task, receipt))
                    {
                        var permissionResponse = await RequestAsync(HttpMethod.Get, ChildPath(id, "/permission"), null, token).ConfigureAwait(false);
                        var formResponse = await RequestAsync(HttpMethod.Get, ChildPath(id, "/form"), null, token).ConfigureAwait(false);
                        permissions = Objects(permissionResponse["data"]).Where(request => OwnsRequest(receipt, request, false)).Select(Copy).ToArray();
                        forms = Objects(formResponse["data"]).Where(request => OwnsRequest(receipt, request, true)).Select(Copy).ToArray();
                    }
                }
                lock (_sync)
                {
                    if (_disposed || generation != _generation) return;
                    if (selection != _selection && !_backgroundTasks.ContainsKey(task.Key) && !_native.Messages.ContainsKey(task.Key.SourceMessageId)) continue;
                    var currentTasks = NativeChildTasks();
                    var current = currentTasks.FirstOrDefault(candidate => candidate.Key == task.Key);
                    if (current is null || !SameInvocation(current.Origin, task.Origin)) continue;
                    if (receipt is null || !SameInvocation(task.Origin, receipt["origin"])) _childReceipts.Remove(task.Key);
                    else if (!_childReceipts.TryGetValue(task.Key, out var prior) || Number(receipt, "through") >= Number(prior.Data, "through"))
                    {
                        _childReceipts[task.Key] = new(receipt, permissions, forms, history);
                    }
                    PublishChildTasks(currentTasks);
                }
            }
        }
        finally { _childReads.Release(); }
        Notify(TurnInlaySessionChangeKind.Children | TurnInlaySessionChangeKind.ToolActivity | TurnInlaySessionChangeKind.Approval | TurnInlaySessionChangeKind.Question);
    }

    private void PublishChildTasks(NativeChildTask[]? currentTasks = null)
    {
        if (_disposed || _streamFailure is not null) { ClearChildTasks(); return; }
        var tasks = currentTasks ?? NativeChildTasks();
        _events?.SetRelatedSessions(tasks.Select(task => String(task.Origin, "childSessionID")!));
        foreach (var key in _childReceipts.Keys.Except(tasks.Select(task => task.Key)).ToArray()) _childReceipts.Remove(key);
        var lifecycles = new List<TurnInlayChildTaskLifecycle>();
        var summaries = new Dictionary<TurnInlaySessionBoundTaskKey, TurnInlayTaskActivitySummary>();
        TurnInlayApprovalRequest? routedApproval = null;
        TurnInlayQuestionRequest? routedQuestion = null;
        foreach (var task in tasks)
        {
            if (!_childReceipts.TryGetValue(task.Key, out var cached) || !SameInvocation(task.Origin, cached.Data["origin"])) continue;
            var receipt = cached.Data;
            var origin = new TurnInlayTaskOrigin(task.Key.ParentSessionId, task.Key.SourceMessageId, task.Key.ToolCallId,
                String(task.Origin, "childSessionID")!, String(task.Origin, "agent"), Bool(task.Origin, "background") || Bool(receipt["origin"], "background"))
                { ChildTurnMessageId = String(task.Origin, "promptID") };
            // A completed launch is not completion of the child invocation.
            var status = ToolStatus(String(receipt, "status"));
            var reference = new TurnInlaySessionReference(origin.ChildSessionId, origin.ParentSessionId, String(task.Origin, "description"),
                String(task.Origin, "description"), origin.Agent, null, origin.SourceMessageId, origin.ToolCallId) { TaskOrigin = origin };
            var lifecycle = new TurnInlayChildTaskLifecycle(reference, origin.ParentSessionId, origin.SourceMessageId, origin.ToolCallId, status, task.Timestamp)
            {
                Authority = TurnInlayTaskBindingAuthority.ExactLiveOrigin, OriginAgent = origin.Agent,
                OriginAgentProvenance = TurnInlayTaskOriginAgentProvenance.Valid, OriginBackground = origin.Background,
                InputAgentProvenance = TurnInlayTaskInputAgentProvenance.Valid,
                InputClassification = Bool(task.Origin, "resumed") ? TurnInlayTaskInputClassification.Supplied : TurnInlayTaskInputClassification.Fresh,
                VerifiedDescription = String(task.Origin, "description"), ChildTurnMessageId = origin.ChildTurnMessageId,
                InvocationActivityAuthorized = true,
                IsCompacted = String(receipt, "status") == "compacted",
            };
            lifecycles.Add(lifecycle);
            var tools = Objects(receipt["tools"]).ToArray();
            var last = tools.LastOrDefault();
            var at = Number(receipt, "completed") is { } completed ? DateTimeOffset.FromUnixTimeMilliseconds(completed) : task.Timestamp;
            if (status == TurnInlayToolStatus.Completed && String(receipt, "status") == "completed")
                summaries[task.Key] = new("task", status, null, at) { Kind = TurnInlayTaskActivitySummaryKind.FinalSummary,
                    // Native completion/count facts remain valid when wall-clock timing is
                    // missing or moves backwards. Omit only the unmeasurable duration.
                    ToolCallCount = (int?)Number(receipt, "toolCount"),
                    Duration = Number(receipt, "started") is { } start && Number(receipt, "completed") is { } end && end >= start
                        ? TimeSpan.FromMilliseconds(end - start) : null };
            else if (lifecycle.IsActive && Bool(receipt, "current") && String(receipt, "status") == "running")
            {
                if (Number(receipt, "retry") is { } retry) summaries[task.Key] = new("task", TurnInlayToolStatus.Running, null, at)
                    { Kind = TurnInlayTaskActivitySummaryKind.Retry, RetryAttempt = (int)retry };
                else if (last is not null && String(last, "title") is { Length: > 0 } && String(last, "status") is "running" or "completed") summaries[task.Key] = new(TurnInlayNativeSessionState.ToolIdentity(String(last, "name")),
                    ToolStatus(String(last, "status")), String(last, "title"), at) { ToolCallCount = (int?)Number(receipt, "toolCount") };
                else summaries[task.Key] = new("task", TurnInlayToolStatus.Running, null, at)
                    { Kind = TurnInlayTaskActivitySummaryKind.ToolCallCount, ToolCallCount = (int?)Number(receipt, "toolCount") };
            }
            if (!CanRoute(task, receipt)) continue;
            if (routedApproval is null && cached.Permissions.FirstOrDefault() is { } permission)
                routedApproval = TurnInlayNativeSessionState.NormalizePermission(permission) with { RoutedTaskKey = task.Key, ChildPromptId = origin.ChildTurnMessageId, IsChildOwned = true };
            if (routedQuestion is null && cached.Forms.FirstOrDefault() is { } form)
                routedQuestion = NormalizeForm(form) with { RoutedTaskKey = task.Key, ChildPromptId = origin.ChildTurnMessageId };
        }
        ChildTaskLifecycles = lifecycles.ToArray();
        ChildTaskActivitySummaries = summaries;
        RoutedPendingApproval = routedApproval;
        RoutedPendingQuestion = routedQuestion;
        PublishBackgroundActivities();
        ApprovalHistory = _native.ApprovalHistory.Values.Concat(_childReceipts.Values.SelectMany(receipt => receipt.History))
            .DistinctBy(record => (record.SessionId, record.RequestId)).ToArray();
    }

    private async Task<JsonObject> RecheckRoutedRequestAsync(TurnInlaySessionBoundTaskKey? key, string? promptId,
        string sessionId, string requestId, bool form, object displayed, CancellationToken token)
    {
        await _childReads.WaitAsync(token).ConfigureAwait(false);
        try
        {
            NativeChildTask task;
            long generation;
            long selection;
            lock (_sync)
            {
                EnsureTransport(); generation = _generation; selection = _selection;
                task = NativeChildTasks().FirstOrDefault(candidate => candidate.Key == key && String(candidate.Origin, "promptID") == promptId
                    && String(candidate.Origin, "childSessionID") == sessionId) ?? throw new InvalidOperationException("Child invocation is no longer current.");
            }
            var response = await RequestAsync(HttpMethod.Get, ChildReceiptPath(task.Key), null, token).ConfigureAwait(false);
            if (response["data"] is not JsonObject receipt || !CanRoute(task, receipt)) throw new InvalidOperationException("Child invocation no longer authorizes parent routing.");
            receipt.Remove("output");
            var pending = await RequestAsync(HttpMethod.Get, ChildPath(sessionId, form ? "/form" : "/permission"), null, token).ConfigureAwait(false);
            var request = Objects(pending["data"]).SingleOrDefault(request => String(request, "id") == requestId && OwnsRequest(receipt, request, form))
                ?? throw new InvalidOperationException("Child request is no longer pending for this invocation.");
            object normalized = form ? NormalizeForm(request) : TurnInlayNativeSessionState.NormalizePermission(request) with { IsChildOwned = true };
            // Internal routing identity is not serialized; all displayed question/approval facts must still match.
            if (!JsonNode.DeepEquals(JsonSerializer.SerializeToNode(displayed, displayed.GetType()), JsonSerializer.SerializeToNode(normalized, normalized.GetType())))
                throw new InvalidOperationException("Child request changed; review the current request.");
            lock (_sync)
            {
                EnsureTransport();
                var current = NativeChildTasks().FirstOrDefault(candidate => candidate.Key == task.Key);
                if (generation != _generation || current is null || !SameInvocation(task.Origin, current.Origin) || !CanRoute(current, receipt)
                    || selection != _selection && !_backgroundTasks.ContainsKey(task.Key) && !_native.Messages.ContainsKey(task.Key.SourceMessageId))
                    throw new InvalidOperationException("Child invocation changed before response.");
            }
            return Copy(request);
        }
        finally { _childReads.Release(); }
    }

    public Task RespondToRoutedApprovalAsync(TurnInlayApprovalRequest request, TurnInlayApprovalDecision decision, CancellationToken cancellationToken = default)
        => RunOperationAsync(async token =>
        {
            if (decision.RequestId != request.RequestId) throw new ArgumentException("Permission identity mismatch.");
            var pending = await RecheckRoutedRequestAsync(request.RoutedTaskKey, request.ChildPromptId, request.SessionId, request.RequestId, false, request, token).ConfigureAwait(false);
            var interaction = new JsonObject { ["kind"] = "permission", ["id"] = request.RequestId, ["request"] = pending, ["decision"] = decision.Reply.ToString().ToLowerInvariant() };
            if (decision.Message is { } message) interaction["message"] = message;
            await RequestAsync(HttpMethod.Post, ChildReceiptPath(request.RoutedTaskKey!) + "/interaction",
                new JsonObject { ["promptID"] = request.ChildPromptId, ["interaction"] = interaction }, token).ConfigureAwait(false);
            // Persist only the selected confirmed response, never attribute native batch settlement to it.
            var info = await RequestAsync(HttpMethod.Get, ChildPath(request.SessionId), null, token).ConfigureAwait(false);
            _ = ReadDirectory(info["data"]?["location"]);
            if (String(info["data"], "id") != request.SessionId) throw new InvalidDataException("Child identity changed.");
            var metadata = info["data"]?["metadata"]?.DeepClone() as JsonObject ?? new();
            var history = metadata["turnInlayApprovalHistory"] as JsonArray ?? new();
            if (history.Parent is null) metadata["turnInlayApprovalHistory"] = history;
            var now = DateTimeOffset.UtcNow;
            history.Add(JsonSerializer.SerializeToNode(new TurnInlayApprovalHistoryRecord(request.RequestId, request.SessionId,
                request.Permission, request.Patterns, request.ToolCallId, request.MessageId,
                decision.Reply == TurnInlayApprovalReply.Always ? TurnInlayApprovalRecordStatus.AlwaysAllowed
                    : decision.Reply == TurnInlayApprovalReply.Reject ? TurnInlayApprovalRecordStatus.Rejected : TurnInlayApprovalRecordStatus.AllowedOnce,
                now) { Reply = decision.Reply, DecisionMessage = decision.Message, ResolvedAtUtc = now }));
            await RequestAsync(HttpMethod.Patch, ChildPath(request.SessionId), new JsonObject { ["metadata"] = metadata }, token).ConfigureAwait(false);
            await RefreshChildTasksAsync(_generation, token).ConfigureAwait(false);
        }, cancellationToken);

    public Task RespondToRoutedQuestionAsync(TurnInlayQuestionRequest request, TurnInlayQuestionResponse response, CancellationToken cancellationToken = default)
        => RunOperationAsync(async token =>
        {
            if (response.RequestId != request.RequestId) throw new ArgumentException("Form identity mismatch.");
            var form = await RecheckRoutedRequestAsync(request.RoutedTaskKey, request.ChildPromptId, request.SessionId, request.RequestId, true, request, token).ConfigureAwait(false);
            var answer = FormAnswer(form, response);
            await RequestAsync(HttpMethod.Post, ChildReceiptPath(request.RoutedTaskKey!) + "/interaction",
                new JsonObject { ["promptID"] = request.ChildPromptId,
                    ["interaction"] = new JsonObject { ["kind"] = "form", ["id"] = request.RequestId, ["request"] = form, ["answer"] = answer } }, token).ConfigureAwait(false);
            await RefreshChildTasksAsync(_generation, token).ConfigureAwait(false);
        }, cancellationToken);

    public Task RejectRoutedQuestionAsync(TurnInlayQuestionRequest request, CancellationToken cancellationToken = default)
        => RunOperationAsync(async token =>
        {
            var form = await RecheckRoutedRequestAsync(request.RoutedTaskKey, request.ChildPromptId, request.SessionId, request.RequestId, true, request, token).ConfigureAwait(false);
            await RequestAsync(HttpMethod.Post, ChildReceiptPath(request.RoutedTaskKey!) + "/interaction",
                new { promptID = request.ChildPromptId, interaction = new { kind = "dismiss", id = request.RequestId, request = form } }, token).ConfigureAwait(false);
            await RefreshChildTasksAsync(_generation, token).ConfigureAwait(false);
        }, cancellationToken);

    internal async Task<IReadOnlyList<TurnInlayRuntimeChildMessageDiagnostic>> ExportChildMessageDiagnosticsAsync(CancellationToken cancellationToken = default)
    {
        long generation;
        lock (_sync) { EnsureTransport(); generation = _generation; }
        await RefreshChildTasksAsync(generation, cancellationToken).ConfigureAwait(false);
        lock (_sync)
        {
            if (generation != _generation || _disposed) return [];
            return ChildTaskLifecycles.Select((child, index) =>
            {
                var receipt = _childReceipts[new(child.ParentSessionId, child.SourceMessageId, child.ToolCallId)].Data;
                return new TurnInlayRuntimeChildMessageDiagnostic(index, child.IsExactLiveOrigin, child.IsFreshInvocation && child.OriginBackground == false,
                    child.OriginAgent is not null, child.OriginBackground, child.InputClassification,
                    child.InputClassification == TurnInlayTaskInputClassification.Fresh ? "absent" : "string", child.IsActive,
                    (int)(Number(receipt, "messageCount") ?? 0), (int)(Number(receipt, "partCount") ?? 0),
                    Objects(receipt["tools"]).Select(tool => new TurnInlayRuntimeChildToolPartDiagnostic(
                        SafeDiagnosticToolName(String(tool, "name")), String(tool, "status") ?? "unknown", String(tool, "title") is { Length: > 0 },
                        false, String(tool, "messageID") is not null, String(tool, "id") is not null, true)).ToArray());
            }).ToArray();
        }
    }

    private static string SafeDiagnosticToolName(string? name) => name is "subagent" or "shell" or "todowrite" or "question" or "read" or "write" or "edit" or "patch" or "glob" or "grep"
        ? name : "other";
}
