using System.Globalization;
using System.Text.Json.Nodes;
using OpenCodeAvalonia.Core;
using static OpenCodeAvalonia.Runtime.NativeJson;

namespace OpenCodeAvalonia.Runtime;

// Mutated only under the RuntimeSession state gate. Native data stays native until projection to Core.
internal sealed class OpenCodeNativeSessionState
{
    public JsonObject Info { get; set; } = new();
    public Dictionary<string, JsonObject> Messages { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, JsonObject> Inbox { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, JsonObject> Permissions { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, JsonObject> Forms { get; } = new(StringComparer.Ordinal);
    public HashSet<string> SettledInbox { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, OpenCodeApprovalHistoryRecord> ApprovalHistory { get; } = new(StringComparer.Ordinal);
    private readonly HashSet<JsonObject> _completeText = [];
    private readonly HashSet<JsonObject> _completeToolInput = [];
    private string? _compactionId;
    public long Through { get; private set; } = -1;
    public JsonObject[] Regions { get; private set; } = [];
    public bool Running { get; set; }
    public string? LastError { get; set; }
    public IReadOnlyList<OpenCodeTodoItem> Todos { get; private set; } = [];
    public OpenCodeStagedContextStatus StagedContextStatus { get; private set; } = OpenCodeStagedContextStatus.Empty;
    private long _contextThrough = -1;

    public void ApplyContextStatus(JsonNode status)
    {
        var (through, value) = ReadContextStatus(status);
        if (through < _contextThrough) return;
        _contextThrough = through;
        StagedContextStatus = value;
    }

    internal static (long Through, OpenCodeStagedContextStatus Status) ReadContextStatus(JsonNode status)
    {
        var through = Number(status, "through") ?? throw new InvalidDataException("Native context status sequence missing.");
        var count = Number(status, "count") ?? throw new InvalidDataException("Native context count missing.");
        var bytes = Number(status, "byteCount") ?? throw new InvalidDataException("Native context byte count missing.");
        var tokens = Number(status, "estimatedTokenCount") ?? throw new InvalidDataException("Native context estimate missing.");
        if (count < 0 || count > int.MaxValue || bytes < 0 || tokens < 0) throw new InvalidDataException("Invalid native context status.");
        return (through, new((int)count, bytes, tokens));
    }
    public string? RevertMessageId => String(Info["revert"], "messageID");

    public void LoadTranscript(JsonObject view)
    {
        // Validate the complete seam before replacing any published state. Dictionary assignment
        // and OfType must never turn malformed canonical rows into silent deduplication/loss.
        var through = ReadThrough(view);
        var regions = RequiredObjects(view["regions"]);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var sequences = new HashSet<long>();
        long lower = -1;
        string? preceding = null;
        foreach (var region in regions)
        {
            ValidateRegion(region, through);
            var seq = Number(region, "seq")!.Value;
            if (!ids.Add(String(region, "id")!) || !sequences.Add(seq) || seq <= lower || String(region, "precedingID") != preceding)
                throw new InvalidDataException("Invalid native region ordering or identity.");
            lower = seq; preceding = String(region, "id");
        }
        if (regions.LastOrDefault() is { } latest)
        {
            var summary = RequiredObjects(view["current"]).FirstOrDefault();
            if (summary is null || Number(summary, "seq") != lower
                || String(summary["message"], "id") != String(latest, "id") || !CompletedSummary(summary["message"]))
                throw new InvalidDataException("Native current rows must start with the latest canonical completed summary.");
            // Only this exact identity/sequence may cross the current/archive boundary.
            ids.Remove(String(latest, "id")!); sequences.Remove(lower);
        }
        ValidateEntries(view["current"], through, ids, sequences, regions.Length == 0 ? -1 : lower - 1);
        foreach (var entry in RequiredObjects(view["inbox"]))
        {
            var item = entry["item"] as JsonObject ?? throw new InvalidDataException("Native inbox item missing.");
            ValidateIdentity(entry, item, through, ids, sequences);
            if (String(item, "sessionID") != String(view["session"], "id")) throw new InvalidDataException("Native inbox session mismatch.");
        }
        _ = RequiredObjects(view["todos"]);
        _ = ReadContextStatus(view["stagedContext"] ?? throw new InvalidDataException("Native staged context status missing."));
        Info = Copy(view["session"]!);
        Through = through;
        Regions = regions.Select(Copy).ToArray();
        Todos = NormalizeTodos(view["todos"]);
        ApplyContextStatus(view["stagedContext"] ?? throw new InvalidDataException("Native staged context status missing."));
        Messages.Clear(); Inbox.Clear(); SettledInbox.Clear(); _completeText.Clear(); _completeToolInput.Clear();
        _compactionId = null;
        foreach (var entry in Objects(view["inbox"]))
        {
            var item = Copy(entry["item"]!);
            item["seq"] = Number(entry, "seq");
            Admit(item);
        }
        LoadEntries(view["current"]);
        LastError = Messages.Values.LastOrDefault(m => String(m, "type") == "idle") is { } idle ? ErrorOrNull(idle["error"]) : null;
    }

    private static string? ErrorOrNull(JsonNode? error) => error is null ? null : Error(error);

    public void LoadEntries(JsonNode? entries)
    {
        foreach (var entry in Objects(entries))
        {
            var message = Copy(entry["message"]!);
            var id = String(message, "id")!;
            message["seq"] = Number(entry, "seq");
            Messages[id] = message;
            SettledInbox.Add(id); Inbox.Remove(id);
        }
        MarkBaselineText();
    }

    public void LoadBody(JsonObject body, string sessionId)
    {
        var through = ReadThrough(body);
        var region = body["region"] as JsonObject ?? throw new InvalidDataException("Native region missing.");
        ValidateRegion(region, through);
        var entries = ValidateEntries(body["entries"], through, new(StringComparer.Ordinal), [], -1)
            .OrderBy(entry => Number(entry, "seq")).ToArray();
        var preceding = String(region, "precedingID");
        var offset = preceding is null ? 0 : 1;
        if (entries.Length != Number(region, "count") + offset
            || String(entries[offset]["message"], "id") != String(region, "startID")
            || String(entries[^1]["message"], "id") != String(region, "id")
            || Number(entries[^1], "seq") != Number(region, "seq")
            || !CompletedSummary(entries[^1]["message"])
            || preceding is not null && (String(entries[0]["message"], "id") != preceding || !CompletedSummary(entries[0]["message"])))
            throw new InvalidDataException("Native region body does not match its canonical descriptor.");
        Info["id"] = sessionId;
        Through = through;
        LoadEntries(body["entries"]);
    }

    private static bool CompletedSummary(JsonNode? message) => String(message, "type") == "compaction" && String(message, "status") == "completed";

    private static JsonObject[] RequiredObjects(JsonNode? node)
    {
        if (node is not JsonArray array || array.Any(item => item is not JsonObject))
            throw new InvalidDataException("Native transcript requires an array of objects.");
        return array.Cast<JsonObject>().ToArray();
    }

    private static long ReadThrough(JsonObject view) => Number(view, "through") is >= 0 and var through
        ? through : throw new InvalidDataException("Invalid native transcript sequence.");

    private static void ValidateRegion(JsonObject region, long through)
    {
        if (string.IsNullOrWhiteSpace(String(region, "id")) || string.IsNullOrWhiteSpace(String(region, "startID"))
            || Number(region, "seq") is not (>= 0) || Number(region, "seq") > through
            || Number(region, "count") is not (>= 1 and <= int.MaxValue)
            || Number(region, "created") is null || Number(region, "startCreated") is null
            || String(region, "summaryPreview") is not { Length: <= 80 })
            throw new InvalidDataException("Invalid native region descriptor.");
        try { _ = Time(region); _ = Time(region, "startCreated"); }
        catch (ArgumentOutOfRangeException error) { throw new InvalidDataException("Invalid native region timestamp.", error); }
    }

    private static JsonObject[] ValidateEntries(JsonNode? node, long through, HashSet<string> ids, HashSet<long> sequences, long lower)
    {
        var entries = RequiredObjects(node);
        foreach (var entry in entries)
        {
            var message = entry["message"] as JsonObject ?? throw new InvalidDataException("Native message missing.");
            ValidateIdentity(entry, message, through, ids, sequences);
            if (Number(entry, "seq") <= lower) throw new InvalidDataException("Native current row overlaps archived history.");
        }
        return entries;
    }

    private static void ValidateIdentity(JsonObject entry, JsonObject message, long through, HashSet<string> ids, HashSet<long> sequences)
    {
        if (String(message, "id") is not { Length: > 0 } id || string.IsNullOrWhiteSpace(id)
            || String(message, "type") is not { Length: > 0 }
            || Number(entry, "seq") is not (>= 0 and var seq) || seq > through
            || !ids.Add(id) || !sequences.Add(seq))
            throw new InvalidDataException("Invalid or duplicate native transcript identity/sequence.");
    }

    private void MarkBaselineText()
    {
        foreach (var message in Messages.Values)
        foreach (var part in Objects(message["content"]))
        {
            if (String(part, "type") is "text" or "reasoning" && !string.IsNullOrEmpty(String(part, "text"))) _completeText.Add(part);
            if (String(part, "type") == "tool" && !string.IsNullOrEmpty(String(part["state"], "input"))) _completeToolInput.Add(part);
        }
    }

    public void Admit(JsonObject item)
    {
        var id = String(item, "id")!;
        if (SettledInbox.Contains(id) || Inbox.ContainsKey(id)) return;
        Inbox[id] = Copy(item);
        if (String(item, "type") is not ("user" or "synthetic")) return;
        var message = Copy(item["payload"]!);
        message["id"] = id;
        message["type"] = String(item, "type");
        message["time"] = item["time"]?.DeepClone();
        Messages[id] = message;
    }

    public void AskPermission(JsonObject request)
    {
        var id = String(request, "id")!;
        if (JsonNode.DeepEquals(Permissions.GetValueOrDefault(id), request)) return;
        Permissions[id] = Copy(request);
        var core = NormalizePermission(request);
        ApprovalHistory[id] = new(id, core.SessionId, core.Permission, core.Patterns, core.ToolCallId,
            core.MessageId, OpenCodeApprovalRecordStatus.Pending, DateTimeOffset.UtcNow);
    }

    public void ResolvePermission(string id, string reply)
    {
        Permissions.Remove(id);
        if (!ApprovalHistory.TryGetValue(id, out var record)) return;
        var decision = reply switch { "always" => OpenCodeApprovalReply.Always, "reject" => OpenCodeApprovalReply.Reject, _ => OpenCodeApprovalReply.Once };
        ApprovalHistory[id] = record with
        {
            Reply = decision, ResolvedAtUtc = DateTimeOffset.UtcNow,
            Status = decision switch { OpenCodeApprovalReply.Always => OpenCodeApprovalRecordStatus.AlwaysAllowed,
                OpenCodeApprovalReply.Reject => OpenCodeApprovalRecordStatus.Rejected, _ => OpenCodeApprovalRecordStatus.AllowedOnce },
        };
    }

    public void Apply(JsonObject envelope)
    {
        var sequence = String(envelope["durable"], "aggregateID") == String(Info, "id") ? Number(envelope["durable"], "seq") : null;
        if (sequence is not null)
        {
            if (sequence <= Through) return;
            Through = sequence.Value;
        }
        var type = String(envelope, "type")!;
        var data = (JsonObject)envelope["data"]!;
        var created = Number(envelope, "created") ?? 0;
        var eventId = String(envelope, "id") ?? throw new InvalidDataException("Native event ID missing.");
        var messageId = eventId.StartsWith("evt_", StringComparison.Ordinal) ? "msg_" + eventId[4..] : eventId;
        JsonObject NewMessage(string kind, string? id = null) => new()
        {
            ["id"] = id ?? messageId, ["type"] = kind, ["seq"] = sequence, ["time"] = new JsonObject { ["created"] = created },
        };
        switch (type)
        {
            case "session.context.status": ApplyContextStatus(data["status"]!); return;
            case "session.context.visible":
                var visible = NewMessage("user", String(data, "id"));
                visible["text"] = data["text"]?.DeepClone();
                visible["metadata"] = data["metadata"]?.DeepClone();
                Messages.TryAdd(String(data, "id")!, visible);
                return;
            case "session.renamed": Info["title"] = data["title"]?.DeepClone(); return;
            case "session.metadata.updated": Info["metadata"] = data["metadata"]?.DeepClone(); return;
            case "session.permissions": Info["permissions"] = data["permissions"]?.DeepClone(); return;
            case "session.agent.selected":
            case "session.model.selected":
                var field = type == "session.agent.selected" ? "agent" : "model";
                var previous = data["previous"]?.DeepClone() ?? Info[field]?.DeepClone();
                Info[field] = data[field]?.DeepClone();
                var selected = NewMessage(field + "-switched");
                selected[field] = data[field]?.DeepClone();
                selected["previous"] = previous;
                Messages.TryAdd(messageId, selected);
                return;
            case "session.moved":
                if (sequence is null || String(data["location"], "directory") is not { Length: > 0 }
                    || String(data, "projectID") is not { Length: > 0 })
                    throw new InvalidDataException("Native session move requires durable placement facts.");
                var moved = NewMessage("location-switched");
                moved["previous"] = new JsonObject { ["location"] = Info["location"]?.DeepClone(),
                    ["projectID"] = Info["projectID"]?.DeepClone(), ["subpath"] = Info["subpath"]?.DeepClone() };
                foreach (var key in new[] { "location", "projectID", "subpath" }) moved[key] = data[key]?.DeepClone();
                Messages.TryAdd(messageId, moved);
                Info["location"] = data["location"]?.DeepClone();
                Info["projectID"] = data["projectID"]?.DeepClone();
                if (data["subpath"] is { } subpath) Info["subpath"] = subpath.DeepClone();
                else Info.Remove("subpath");
                return;
            case "session.deleted": throw new InvalidOperationException("The active native session was deleted.");
            // Native idle eviction/reload closes location services, not the persisted session
            // or the global event feed. Native requests acquire fresh services when needed;
            // keep consuming session events without eagerly waking an idle location.
            case "location.shutdown": return;
            case "session.inbox.enqueued":
                var item = Copy(data["item"]!);
                item["id"] = String(data, "inboxID");
                item["sessionID"] = String(data, "sessionID");
                item["seq"] = sequence;
                item["time"] = new JsonObject { ["created"] = created };
                Admit(item);
                return;
            case "session.inbox.delivered":
            case "session.inbox.cancelled":
                var inboxId = String(data, "inboxID")!;
                SettledInbox.Add(inboxId);
                Inbox.Remove(inboxId);
                if (type.EndsWith("cancelled", StringComparison.Ordinal)) Messages.Remove(inboxId);
                else if (Messages.TryGetValue(inboxId, out var delivered))
                {
                    delivered["time"] = new JsonObject { ["created"] = created };
                    delivered["seq"] = sequence;
                }
                return;
            case "session.inbox.delivery.changed":
                if (Inbox.TryGetValue(String(data, "inboxID")!, out var pending)) pending["delivery"] = data["delivery"]?.DeepClone();
                return;
            case "permission.asked": AskPermission(data); return;
            case "permission.replied": ResolvePermission(String(data, "requestID")!, String(data, "reply")!); return;
            case "form.created":
                var form = (JsonObject)data["form"]!;
                Forms[String(form, "id")!] = Copy(form);
                return;
            case "form.replied":
            case "form.cancelled": Forms.Remove(String(data, "id")!); return;
            case "session.execution.started": Running = true; LastError = null; return;
            case "session.execution.succeeded":
            case "session.execution.failed":
            case "session.execution.interrupted":
                Running = false;
                foreach (var current in Messages.Values.Where(m => String(m, "type") == "assistant")) current.Remove("retry");
                if (type.EndsWith("failed", StringComparison.Ordinal)) LastError = Error(data["error"]);
                if (String(data, "reason") == "shutdown") return;
                var idle = NewMessage("idle");
                idle["outcome"] = type.Split('.')[2];
                idle["error"] = data["error"]?.DeepClone();
                Messages.TryAdd(messageId, idle);
                Info["outcome"] = idle["outcome"]?.DeepClone();
                return;
            case "session.revert.staged": Info["revert"] = data["revert"]?.DeepClone(); return;
            case "session.revert.cleared": Info.Remove("revert"); return;
            case "session.revert.committed":
                Info.Remove("revert");
                // Runtime reloads the canonical read model on every revert boundary, including archived boundaries.
                return;
            case "session.synthetic":
            case "session.instructions.updated":
            case "session.skill.activated":
                if (String(data, "text") is not { } text) return;
                var system = NewMessage(type == "session.synthetic" ? "synthetic" : type == "session.skill.activated" ? "skill" : "system");
                system["text"] = text;
                system["description"] = data["description"]?.DeepClone();
                system["metadata"] = (type == "session.synthetic" ? data["metadata"] : envelope["metadata"])?.DeepClone();
                if (type == "session.instructions.updated")
                {
                    var sources = (data["delta"] as JsonObject)?.Select(pair => pair.Key).ToArray() ?? [];
                    system["description"] = "Instructions updated: " + string.Join(", ", sources);
                    system["metadata"] ??= new JsonObject();
                    system["metadata"]!["notice"] = "instructions";
                    system["metadata"]!["instructionSources"] = new JsonArray(sources.Select(source => (JsonNode?)JsonValue.Create(source)).ToArray());
                }
                if (type == "session.skill.activated")
                {
                    system["skill"] = data["id"]?.DeepClone();
                    system["name"] = data["name"]?.DeepClone();
                }
                Messages.TryAdd(messageId, system);
                return;
            case "session.shell.started":
            case "session.shell.ended":
                var shell = data["shell"]!;
                var shellMessage = Messages.Values.LastOrDefault(m => String(m, "shellID") == String(shell, "id"));
                if (shellMessage is null)
                {
                    // Completion can arrive after compaction moved its physical owner out of
                    // the current window. Only the selected body may update that existing row.
                    if (type == "session.shell.ended") return;
                    shellMessage = NewMessage("shell");
                    shellMessage["shellID"] = String(shell, "id");
                    Messages[messageId] = shellMessage;
                }
                shellMessage["command"] = shell["command"]?.DeepClone();
                shellMessage["status"] = shell["status"]?.DeepClone();
                if (type == "session.shell.ended")
                {
                    shellMessage["output"] = data["output"]?.DeepClone();
                    shellMessage["exit"] = shell["exit"]?.DeepClone();
                    shellMessage["time"]!["completed"] = created;
                }
                return;
        }

        if (type.StartsWith("session.compaction.", StringComparison.Ordinal))
        {
            var id = String(data, "inputID") ?? messageId;
            var compact = Messages.GetValueOrDefault(id) ?? (_compactionId is null ? null : Messages.GetValueOrDefault(_compactionId))
                ?? Messages.Values.LastOrDefault(m => String(m, "type") == "compaction" && String(m, "status") == "running");
            if (type == "session.compaction.started")
            {
                if (String(data, "inputID") is { } input) { SettledInbox.Add(input); Inbox.Remove(input); }
                compact = NewMessage("compaction", id);
                compact["status"] = "running"; compact["reason"] = data["reason"]?.DeepClone(); compact["summary"] = "";
                Messages[id] = compact;
                _compactionId = id;
            }
            else if (type == "session.compaction.delta")
            {
                if (compact is not null && String(compact, "status") == "running") compact["summary"] = (String(compact, "summary") ?? "") + String(data, "text");
            }
            else
            {
                compact ??= NewMessage("compaction", id);
                compact["status"] = type == "session.compaction.failed" ? "failed" : "completed";
                foreach (var field in new[] { "reason", "error", "model", "cost", "tokens" }) compact[field] = data[field]?.DeepClone();
                compact["summary"] = String(data, "text");
                Messages[String(compact, "id")!] = compact;
            }
            return;
        }

        if (String(data, "assistantMessageID") is not { } assistantId) return;
        if (!Messages.TryGetValue(assistantId, out var assistant))
        {
            // Old-window changes belong only to an explicitly selected body, never resurrect archived rows.
            if (type != "session.step.started") return;
            assistant = NewMessage("assistant", assistantId);
            assistant["content"] = new JsonArray();
            Messages[assistantId] = assistant;
        }
        var content = (JsonArray)assistant["content"]!;
        if (type == "session.step.started")
        {
            assistant["agent"] = data["agent"]?.DeepClone(); assistant["model"] = data["model"]?.DeepClone();
            assistant.Remove("retry"); assistant.Remove("error"); assistant.Remove("finish");
            assistant["time"] = new JsonObject { ["created"] = Number(data, "started") ?? created };
            return;
        }
        if (type is "session.step.ended" or "session.step.failed" or "session.step.streamed")
        {
            assistant["time"]![type == "session.step.streamed" ? "streamed" : "completed"] = created;
            if (type != "session.step.streamed")
            {
                foreach (var field in new[] { "finish", "error", "cost", "tokens" }) assistant[field] = data[field]?.DeepClone();
                assistant.Remove("retry");
            }
            return;
        }
        if (type == "session.retry.scheduled")
        {
            assistant["retry"] = new JsonObject { ["attempt"] = data["attempt"]?.DeepClone(), ["at"] = data["at"]?.DeepClone(), ["error"] = data["error"]?.DeepClone() };
            if (data["experimental"] is { } facts)
            {
                assistant["experimental"] ??= new JsonObject();
                assistant["experimental"]!["retryHistory"] ??= new JsonArray();
                ((JsonArray)assistant["experimental"]!["retryHistory"]!).Add(new JsonObject
                {
                    ["id"] = eventId, ["contentIndex"] = content.Count, ["attempt"] = data["attempt"]?.DeepClone(),
                    ["budget"] = facts["budget"]?.DeepClone(), ["scheduled"] = created,
                    ["windowMs"] = facts["windowMs"]?.DeepClone(),
                    ["at"] = data["at"]?.DeepClone(), ["error"] = data["error"]?.DeepClone(),
                });
            }
            return;
        }
        if (type == "session.retry.changed")
        {
            var retry = Objects(assistant["experimental"]?["retryHistory"]).LastOrDefault(r => Number(r, "attempt") == Number(data, "attempt"));
            if (retry is null) return;
            foreach (var field in new[] { "started", "disposition", "nextMessageID" }) if (data[field] is { } value) retry[field] = value.DeepClone();
            if (data["disposition"] is not null) assistant.Remove("retry");
            return;
        }
        if (type.StartsWith("session.text.", StringComparison.Ordinal) || type.StartsWith("session.reasoning.", StringComparison.Ordinal))
        {
            var kind = type.Split('.')[1];
            var ordinal = (int)(Number(data, "ordinal") ?? 0);
            // Ordinals are per fragment kind; the native content array interleaves kinds.
            var part = Objects(content).Where(p => String(p, "type") == kind).ElementAtOrDefault(ordinal);
            if (part is null)
            {
                part = new JsonObject { ["type"] = kind, ["text"] = "" };
                if (kind == "reasoning") part["time"] = new JsonObject { ["created"] = created };
                content.Add(part);
            }
            if (type.EndsWith(".delta", StringComparison.Ordinal))
            {
                // HTTP stores full text only at the durable end boundary, never ephemeral deltas.
                if (!_completeText.Contains(part)) part["text"] = (String(part, "text") ?? "") + String(data, "delta");
            }
            else if (type.EndsWith(".ended", StringComparison.Ordinal))
            {
                part["text"] = String(data, "text");
                _completeText.Add(part);
                if (kind == "reasoning") part["time"]!["completed"] = created;
            }
            return;
        }
        if (!type.StartsWith("session.tool.", StringComparison.Ordinal)) return;
        var toolId = String(data, "id")!;
        var tool = Objects(content).LastOrDefault(p => String(p, "type") == "tool" && String(p, "id") == toolId);
        if (tool is null)
        {
            tool = new JsonObject { ["type"] = "tool", ["id"] = toolId, ["name"] = String(data, "name"),
                ["time"] = new JsonObject { ["created"] = created }, ["state"] = new JsonObject { ["status"] = "streaming", ["input"] = "" } };
            content.Add(tool);
        }
        var state = (JsonObject)tool["state"]!;
        switch (type)
        {
            case "session.tool.subagent.bound":
                state["metadata"] ??= new JsonObject();
                state["metadata"]!["experimental"] = data["experimental"]?.DeepClone();
                break;
            case "session.tool.input.delta":
                if (String(state, "status") == "streaming" && !_completeToolInput.Contains(tool)) state["input"] = (String(state, "input") ?? "") + String(data, "delta");
                break;
            case "session.tool.input.ended":
                if (String(state, "status") == "streaming") state["input"] = String(data, "text");
                _completeToolInput.Add(tool);
                break;
            case "session.tool.called":
                state["status"] = "running"; state["input"] = data["input"]?.DeepClone(); tool["time"]!["ran"] = created; break;
            case "session.tool.progress": if (String(state, "status") == "running") state["metadata"] = data["metadata"]?.DeepClone(); break;
            case "session.tool.success":
            case "session.tool.failed":
                state["status"] = type == "session.tool.success" ? "completed" : "error";
                foreach (var field in new[] { "content", "error", "metadata" }) state[field] = data[field]?.DeepClone();
                tool["time"]!["completed"] = created;
                if (type == "session.tool.success" && String(tool, "name") == "todowrite") Todos = NormalizeTodos(state["metadata"]?["todos"]);
                break;
        }
    }

    public IEnumerable<JsonObject> OrderedMessages() => Messages.Values.OrderBy(m => Number(m, "seq") ?? long.MaxValue);

    public IReadOnlyList<OpenCodeMessage> ProjectMessages(IReadOnlyList<OpenCodePendingInput>? pendingInputs = null)
    {
        var ordered = OrderedMessages().ToArray();
        var pending = (pendingInputs ?? ProjectPendingInputs()).ToDictionary(item => item.Id, StringComparer.Ordinal);
        var user = Array.FindLastIndex(ordered, message => String(message, "type") == "user");
        var idle = Array.FindLastIndex(ordered, message => String(message, "type") == "idle");
        var retry = !Running && Inbox.Count == 0 && user >= 0 && idle > user
            && String(ordered[idle], "outcome") is "failed" or "interrupted";
        var retryPromptId = retry ? String(ordered[user], "id") : null;
        // Successful idle is a turn boundary, not visible content. Retain the canonical
        // row for lifecycle/inbox/retry facts, but do not give it an empty message rail.
        return VisibleMessages(ordered).Select(message =>
        {
            var normalized = NormalizeMessage(message, String(Info, "id"));
            normalized = normalized with { Metadata = normalized.Metadata with { PendingInput = pending.GetValueOrDefault(normalized.Id) } };
            return normalized.Id == retryPromptId ? normalized with { AvailableActions = normalized.AvailableActions | OpenCodeMessageActionAvailability.Retry } : normalized;
        }).ToArray();
    }

    internal static IEnumerable<JsonObject> VisibleMessages(IEnumerable<JsonObject> messages)
    {
        JsonObject? lastStep = null;
        foreach (var message in messages)
        {
            var type = String(message, "type");
            if (type == "idle")
            {
                var duplicate = String(message, "outcome") == "failed" && message["error"] is not null
                    && lastStep?["error"] is not null && JsonNode.DeepEquals(message["error"], lastStep["error"]);
                lastStep = null;
                if (duplicate || String(message, "outcome") == "succeeded" && message["error"] is null) continue;
            }
            if (type is "assistant" or "compaction") lastStep = message;
            yield return message;
        }
    }

    public IReadOnlyList<OpenCodePendingInput> ProjectPendingInputs()
    {
        var ordered = OrderedMessages().ToArray();
        var boundary = Array.FindLastIndex(ordered, message => String(message, "type") == "idle");
        var idleSequence = boundary < 0 ? (long?)null : Number(ordered[boundary], "seq");
        var deliveredInTurn = ordered.Skip(boundary + 1).Any(message => String(message, "type") == "user" && !Inbox.ContainsKey(String(message, "id")!));
        return Inbox.Values.Select(item => new OpenCodePendingInput(String(item, "id")!,
            String(item, "delivery") == "queue" ? OpenCodePromptDelivery.Queue : OpenCodePromptDelivery.Steer,
            String(item, "delivery") == "queue" ? OpenCodePendingInputStatus.Queued
                : Running ? deliveredInTurn ? OpenCodePendingInputStatus.Steering : OpenCodePendingInputStatus.Starting
                : idleSequence is not null && Number(item, "seq") <= idleSequence ? OpenCodePendingInputStatus.Stranded : OpenCodePendingInputStatus.Starting,
            String(item, "type")!)).ToArray();
    }

    public static OpenCodeApprovalRequest NormalizePermission(JsonObject request) => new(
        String(request, "id")!, String(request, "sessionID")!, String(request, "action")!,
        request["resources"] is JsonArray resources ? resources.Select(v => v!.GetValue<string>()).ToArray() : [],
        String(request["source"], "id"), String(request["source"], "messageID"),
        request["metadata"] is JsonObject metadata ? metadata.ToDictionary(p => p.Key, p => p.Value?.ToString() ?? "") : new Dictionary<string, string>())
    {
        SavePatterns = request["save"] is JsonArray save ? save.Select(value => value!.GetValue<string>()).ToArray() : [],
        Explanation = String(request, "message"),
    };

    public static OpenCodeMessage NormalizeMessage(JsonObject message, string? sessionId)
    {
        var id = String(message, "id")!;
        var type = String(message, "type");
        var parts = new List<OpenCodeMessagePart>();
        var role = type == "user" ? OpenCodeMessageRole.User : type == "assistant" ? OpenCodeMessageRole.Assistant : OpenCodeMessageRole.System;
        if (type is "user" or "synthetic" or "system" or "skill")
        {
            if (String(message, "text") is { } text) parts.Add(new OpenCodeTextMessagePart(text, OpenCodeTextFormat.Markdown)
            {
                IsSynthetic = type != "user",
                Metadata = new[] { "source", "label" }.Where(key => String(message["metadata"], key) is not null)
                    .ToDictionary(key => key, key => String(message["metadata"], key)!),
            });
            foreach (var file in Objects(message["files"])) parts.Add(NormalizeFile(file, true));
            foreach (var skill in Objects(message["skills"])) parts.Add(new OpenCodeSkillMessagePart(String(skill, "id")!, String(skill, "name") ?? String(skill, "id")!,
                skill["mention"] is { } mention ? new(String(mention, "text") ?? "", (int)(Number(mention, "start") ?? 0), (int)(Number(mention, "end") ?? 0)) : null));
        }
        var content = Objects(message["content"]).ToArray();
        var retries = Objects(message["experimental"]?["retryHistory"]).ToArray();
        for (var index = 0; index <= content.Length; index++)
        {
            foreach (var retry in retries.Where(r => Number(r, "contentIndex") == index))
                parts.Add(new OpenCodeRetryMessagePart(String(retry, "id")!, (int)(Number(retry, "attempt") ?? 1) - 1,
                    (int?)Number(retry, "budget"), Failure(retry["error"])!,
                    Number(retry, "at") is { } at ? DateTimeOffset.FromUnixTimeMilliseconds(at) : null,
                    Number(retry, "started") is { } started ? DateTimeOffset.FromUnixTimeMilliseconds(started) : null,
                    Enum.TryParse<OpenCodeRetryDisposition>(String(retry, "disposition"), true, out var disposition) ? disposition : null)
                { RecordedAt = Number(retry, "scheduled") is { } scheduled ? DateTimeOffset.FromUnixTimeMilliseconds(scheduled) : null,
                    RetryWindow = Number(retry, "windowMs") is { } window ? TimeSpan.FromMilliseconds(window) : null,
                    NextAttemptMessageId = String(retry, "nextMessageID") });
            if (index == content.Length) break;
            var part = content[index];
            switch (String(part, "type"))
            {
                case "text": parts.Add(new OpenCodeTextMessagePart(String(part, "text") ?? "", OpenCodeTextFormat.Markdown)); break;
                case "reasoning": parts.Add(new OpenCodeReasoningMessagePart(String(part, "text") ?? "", OpenCodeTextFormat.Markdown)
                    { StartedAt = Time(part["time"]), CompletedAt = Number(part["time"], "completed") is { } completed ? DateTimeOffset.FromUnixTimeMilliseconds(completed) : null }); break;
                case "tool": parts.Add(NormalizeTool(part)); break;
            }
        }
        if (type == "compaction")
        {
            parts.Add(new OpenCodeCompactionMessagePart(String(message, "reason") == "auto", false) { MarkerId = id });
            if (String(message, "summary") is { Length: > 0 } summary) parts.Add(new OpenCodeTextMessagePart(summary, OpenCodeTextFormat.Markdown));
        }
        if (type == "shell") parts.Add(new OpenCodeToolMessagePart(String(message, "shellID") ?? id, ToolIdentity("shell"),
            String(message, "status") == "running" ? OpenCodeToolStatus.Running : String(message, "status") == "exited" && Number(message, "exit") == 0 ? OpenCodeToolStatus.Completed : OpenCodeToolStatus.Error,
            String(message, "command"), String(message["output"], "output"), null) { Input = String(message, "command") });
        var failure = Failure(message["error"]);
        if (type == "idle" && String(message, "outcome") == "interrupted") failure = new("interrupted", "Execution interrupted.", true);
        return new(id, role, Time(message["time"]), parts, new(Model(message["model"]), String(message, "agent"))
        {
            CompletedAt = Number(message["time"], "completed") is { } end ? DateTimeOffset.FromUnixTimeMilliseconds(end) : null,
            FinishReason = String(message, "finish") ?? (type == "idle" ? String(message, "outcome") : null),
            Failure = failure, IsSummaryMessage = type == "compaction",
            BackgroundResult = NormalizeBackgroundResult(message, sessionId),
            Notice = NormalizeNotice(message),
        }, NormalizeDiagnostics(type, message["tokens"]), parts.Count > 0 ? OpenCodeMessageActionAvailability.Copy : OpenCodeMessageActionAvailability.None);
    }

    private static OpenCodeNativeNotice? NormalizeNotice(JsonObject message)
    {
        var type = String(message, "type");
        var description = String(message, "description");
        var sources = (message["metadata"]?["instructionSources"] ?? message["metadata"]?["instruction"]?["paths"]) is JsonArray files
            ? files.Select(file => file!.GetValue<string>()).ToArray() : [];
        var kind = type switch
        {
            "skill" => OpenCodeNativeNoticeKind.Skill,
            "system" when String(message["metadata"], "notice") == "instructions" => OpenCodeNativeNoticeKind.InstructionUpdate,
            "system" => OpenCodeNativeNoticeKind.System,
            "synthetic" when message["metadata"]?["instruction"]?["paths"] is JsonArray => OpenCodeNativeNoticeKind.InstructionLoad,
            "synthetic" => OpenCodeNativeNoticeKind.Synthetic,
            "agent-switched" => OpenCodeNativeNoticeKind.AgentSwitch,
            "model-switched" => OpenCodeNativeNoticeKind.ModelSwitch,
            "location-switched" => OpenCodeNativeNoticeKind.LocationSwitch,
            _ => (OpenCodeNativeNoticeKind?)null,
        };
        if (kind is null) return null;
        var label = description ?? type switch
        {
            "skill" => "Skill " + (String(message, "name") ?? String(message, "skill")),
            "agent-switched" => "Agent: " + String(message, "agent"),
            "model-switched" => "Model: " + Model(message["model"]),
            "location-switched" => "Moved to " + String(message["location"], "directory"),
            _ => "System message",
        };
        return new(kind.Value, label) { InstructionSources = sources, SkillId = String(message, "skill"),
            PreviousAgent = type == "agent-switched" ? String(message, "previous") : null,
            PreviousModel = type == "model-switched" ? Model(message["previous"]) : null,
            Directory = type == "location-switched" ? String(message["location"], "directory") : null,
            PreviousDirectory = type == "location-switched" ? String(message["previous"]?["location"], "directory") : null };
    }

    private static OpenCodeBackgroundResult? NormalizeBackgroundResult(JsonObject message, string? sessionId)
    {
        if (String(message, "type") != "synthetic" || BackgroundOutcome(String(message["metadata"], "state")) is not { } outcome) return null;
        OpenCodeBackgroundActivityKind? kind = String(message["metadata"], "source") switch
        {
            "shell" => OpenCodeBackgroundActivityKind.Shell, "subagent" => OpenCodeBackgroundActivityKind.Subagent,
            // Older persisted image results retain the original tool name.
            "experimental_image_generate" or "generate_image" => OpenCodeBackgroundActivityKind.Image,
            "generate_video" => OpenCodeBackgroundActivityKind.Video,
            "codemode" => OpenCodeBackgroundActivityKind.CodeMode,
            _ => null,
        };
        if (kind is null) return null;
        var origin = message["metadata"]?["experimental"]?["subagent"];
        var reference = kind == OpenCodeBackgroundActivityKind.Subagent && ValidSubagentOrigin(origin, sessionId)
            && String(message["metadata"], "childID") == String(origin, "childSessionID")
            // metadata.agent is the producer's display name; origin.agent is its ID.
            && String(message, "id") == String(origin, "promptID") + "_completion"
            ? SubagentReference(origin!) : null;
        return new(kind.Value, String(message, "description"), outcome, reference);
    }

    private static IReadOnlyList<OpenCodeDiagnosticItem> NormalizeDiagnostics(string? type, JsonNode? usage)
    {
        var diagnostics = new List<OpenCodeDiagnosticItem> { new("native.type", type ?? "unknown") };
        // Compaction usage measures the summary request, not the replacement context window.
        if (type != "assistant" || usage is not JsonObject tokens || tokens["cache"] is not JsonObject cache)
            return diagnostics;

        var total = 0d;
        // Match native TokenUsage.total: output excludes the separately reported reasoning.
        foreach (var node in new[] { tokens["input"], tokens["output"], tokens["reasoning"], cache["read"], cache["write"] })
        {
            if (node is not JsonValue value || !value.TryGetValue<double>(out var count) || !double.IsFinite(count) || count < 0)
                return diagnostics;
            total += count;
        }

        if (double.IsFinite(total)) diagnostics.Add(new("tokens.total", total.ToString(CultureInfo.InvariantCulture)));
        return diagnostics;
    }

    internal static string ToolIdentity(string? name) => name switch { "subagent" => "task", "shell" => "bash", "patch" => "apply_patch", _ => name ?? "tool" };

    private static IReadOnlyList<OpenCodeTodoItem> NormalizeTodos(JsonNode? node) => Objects(node).Select(item => new OpenCodeTodoItem(
        String(item, "content") ?? "", String(item, "status") switch
        { "pending" => OpenCodeTodoStatus.Pending, "in_progress" => OpenCodeTodoStatus.InProgress, "completed" => OpenCodeTodoStatus.Completed,
            "cancelled" => OpenCodeTodoStatus.Cancelled, _ => OpenCodeTodoStatus.Unknown }, OpenCodeTodoPriority.Unknown)
        { RawStatus = String(item, "status") }).ToArray();

    private static OpenCodeToolMessagePart NormalizeTool(JsonObject part)
    {
        var state = part["state"]!;
        var metadata = state["metadata"];
        var input = state["input"] as JsonObject;
        var name = String(part, "name");
        var fileTool = name is "read" or "write" or "edit";
        var path = String(input, "path");
        var agent = String(input, "agent");
        var query = OpenCodeToolPresentationFacts.NormalizeString(String(input, "query"));
        bool? background = input?["background"] is JsonValue backgroundValue && backgroundValue.TryGetValue<bool>(out var backgroundFlag) ? backgroundFlag : null;
        bool? replaceAll = input?["replaceAll"] is JsonValue replaceValue && replaceValue.TryGetValue<bool>(out var replaceFlag) ? replaceFlag : null;
        var status = String(state, "status") switch { "streaming" => OpenCodeToolStatus.Pending, "running" => OpenCodeToolStatus.Running,
            "completed" => OpenCodeToolStatus.Completed, _ => OpenCodeToolStatus.Error };
        var output = string.Join("\n", Objects(state["content"]).Where(p => String(p, "type") == "text").Select(p => String(p, "text")));
        return new(String(part, "id")!, ToolIdentity(String(part, "name")), status, String(metadata, "title"), output,
            state["error"] is null ? null : Error(state["error"]))
        {
            ResultContent = Objects(state["content"]).Select<JsonObject, OpenCodeMessagePart>(item => String(item, "type") == "file"
                ? NormalizeFile(item, false) : new OpenCodeTextMessagePart(String(item, "text") ?? "")).ToArray(),
            Input = state["input"]?.ToString(),
            DisplayDescriptor = name == "patch" ? new(null, null, null) { PatchProgress = ProjectPatch(input, metadata, status) } : null,
            Details = metadata is JsonObject obj ? obj.ToDictionary(p => p.Key, p => p.Value?.ToString() ?? "") : new Dictionary<string, string>(),
            PresentationFacts = new() { Description = String(input, "description"), Command = String(input, "command"),
                SubagentType = agent, Background = background,
                InputAgentProvenance = input is not JsonObject agentInput || !agentInput.ContainsKey("agent") ? OpenCodeTaskInputAgentProvenance.Absent
                    : string.IsNullOrWhiteSpace(agent) ? OpenCodeTaskInputAgentProvenance.Malformed : OpenCodeTaskInputAgentProvenance.Valid,
                BackgroundMalformed = input is JsonObject backgroundInput && backgroundInput.ContainsKey("background") && background is null,
                TaskInputClassification = input is not JsonObject ? OpenCodeTaskInputClassification.Unknown
                    : !((JsonObject)input).ContainsKey("sessionID") ? OpenCodeTaskInputClassification.Fresh
                    : string.IsNullOrWhiteSpace(String(input, "sessionID")) ? OpenCodeTaskInputClassification.Malformed : OpenCodeTaskInputClassification.Supplied,
                FilePath = fileTool ? path : null, Path = fileTool ? null : path, Pattern = String(input, "pattern"),
                Offset = path is null ? null : Number(input, "offset"), Limit = path is null ? null : Number(input, "limit"), ReplaceAll = path is null ? null : replaceAll,
                MatchCount = name is "glob" or "grep" && Number(metadata, name == "glob" ? "count" : "matches") is >= 0 and <= int.MaxValue
                    ? (int?)Number(metadata, name == "glob" ? "count" : "matches") : null,
                QuestionCount = input is JsonObject inputObject && inputObject["questions"] is JsonArray questions ? questions.Count : null,
                Url = String(input, "url"), Query = query, Name = String(input, "name"),
                SearchProvider = name == "websearch" && query is not null ? String(metadata, "provider") switch
                    { "exa" => "Exa Web Search", "parallel" => "Parallel Web Search", _ => null } : null },
        };
    }

    private static OpenCodeFileMessagePart NormalizeFile(JsonObject file, bool prompt)
    {
        var uri = String(file, "uri");
        var data = String(file, "data");
        var mime = String(file, "mime") ?? "application/octet-stream";
        var retained = prompt || uri?.StartsWith("data:", StringComparison.OrdinalIgnoreCase) == true;
        if (uri?.StartsWith("data:", StringComparison.OrdinalIgnoreCase) == true)
        {
            var comma = uri.IndexOf(',');
            if (comma > 0 && uri[..comma].EndsWith(";base64", StringComparison.OrdinalIgnoreCase)) data = uri[(comma + 1)..];
        }
        return new(retained ? string.Empty : uri ?? string.Empty, mime, String(file, "name"))
        {
            RetainedFile = retained ? new(data, mime, String(file, "name"))
            {
                SourceUri = String(file["source"], "type") == "uri" ? String(file["source"], "uri") : null,
                Description = String(file, "description"),
                Mention = file["mention"] is { } mention ? new(String(mention, "text") ?? "", (int)(Number(mention, "start") ?? 0), (int)(Number(mention, "end") ?? 0)) : null,
            } : null,
        };
    }

    private static OpenCodeToolPatchProgressDescriptor ProjectPatch(JsonNode? input, JsonNode? metadata, OpenCodeToolStatus status)
    {
        var phase = status switch { OpenCodeToolStatus.Pending => "Preparing patch", OpenCodeToolStatus.Running => "Applying patch",
            OpenCodeToolStatus.Completed => "Applied patch", _ => "Patch failed" };
        var files = Objects(metadata?["files"]).Where(file => String(file, "file") is not null).Select(file =>
            new OpenCodeToolPatchProgressFileDescriptor(String(file, "file")!, String(file, "status"),
                (int?)Number(file, "additions"), (int?)Number(file, "deletions"))).ToList();
        // While the tool runs, native input owns the preview; completed native FileDiff
        // metadata owns the actual result. Neither is a second transcript body store.
        if (files.Count == 0 && String(input, "patchText") is { } patch)
        {
            using var reader = new StringReader(patch);
            while (reader.ReadLine() is { } line)
            {
                var action = line.StartsWith("*** Add File: ", StringComparison.Ordinal) ? "added"
                    : line.StartsWith("*** Update File: ", StringComparison.Ordinal) ? "modified"
                    : line.StartsWith("*** Delete File: ", StringComparison.Ordinal) ? "deleted" : null;
                if (action is not null)
                {
                    files.Add(new(line[(line.IndexOf(": ", StringComparison.Ordinal) + 2)..], action, 0, 0));
                }
                else if (files.Count > 0)
                {
                    var current = files[^1];
                    if (line.StartsWith("*** Move to: ", StringComparison.Ordinal)) files[^1] = current with { Path = line[13..] };
                    else if (line.StartsWith('+')) files[^1] = current with { Additions = current.Additions + 1 };
                    else if (line.StartsWith('-')) files[^1] = current with { Deletions = current.Deletions + 1 };
                }
            }
        }
        return new(phase, files.Count == 0 ? "waiting for patch text"
            : FormattableString.Invariant($"{files.Count} {(files.Count == 1 ? "file" : "files")}, +{files.Sum(file => file.Additions ?? 0)}/-{files.Sum(file => file.Deletions ?? 0)}")) { Files = files };
    }
}
