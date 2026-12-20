using System.Globalization;
using System.Text.Json.Nodes;
using TurnInlay.Core;
using static TurnInlay.Runtime.NativeJson;

namespace TurnInlay.Runtime;

public sealed partial class TurnInlayRuntimeSession
{
    private JsonObject[] _backgroundJobs = [];
    private readonly Dictionary<TurnInlaySessionBoundTaskKey, NativeChildTask> _backgroundTasks = [];
    private sealed record ShellReadIdentity(long Generation, string ActivityId, string JobId, long Started, string ShellId, string Directory);

    public IReadOnlyList<TurnInlayBackgroundActivity> BackgroundActivities { get; private set; } = [];

    // Called under the state gate by the serialized child reader. This is a body-free
    // native boundary, not a second transcript or scheduler.
    private void LoadBackgroundSnapshot(JsonObject response, string parentId)
    {
        if (response["data"] is not JsonObject view || String(view, "sessionID") != parentId
            || view["jobs"] is not JsonArray jobs || view["subagents"] is not JsonArray receipts
            || jobs.Any(node => node is not JsonObject) || receipts.Any(node => node is not JsonObject))
            throw new InvalidDataException("Invalid native background snapshot.");
        var nextJobs = jobs.Cast<JsonObject>().Select(Copy).ToArray();
        if (nextJobs.Any(job => String(job, "id") is not { Length: > 0 }
            || String(job, "notificationID") is not { Length: > 0 } || String(job, "completionID") is not { Length: > 0 }
            || String(job, "kind") is not ("shell" or "subagent" or "image" or "video" or "codemode")
            || String(job, "status") is not ("running" or "completed" or "error" or "cancelled") || Number(job, "started") is null)
            || nextJobs.Select(job => String(job, "notificationID")).Distinct(StringComparer.Ordinal).Count() != nextJobs.Length)
            throw new InvalidDataException("Invalid native background job identity.");
        var next = new Dictionary<TurnInlaySessionBoundTaskKey, NativeChildTask>();
        var nextReceipts = new Dictionary<TurnInlaySessionBoundTaskKey, JsonObject>();
        foreach (var receipt in receipts.Cast<JsonObject>())
        {
            if (!ValidSubagentOrigin(receipt["origin"], parentId) || Number(receipt, "through") is not (>= 0)
                || String(receipt, "status") is not ("pending" or "running" or "completed" or "compacted" or "error" or "interrupted" or "superseded")
                || receipt["current"] is not JsonValue current || !current.TryGetValue<bool>(out _)
                || receipt["routing"] is not JsonValue routing || !routing.TryGetValue<bool>(out _)
                || receipt["tools"] is not JsonArray tools || tools.Any(tool => tool is not JsonObject))
                throw new InvalidDataException("Invalid native background invocation.");
            var origin = (JsonObject)receipt["origin"]!;
            var key = new TurnInlaySessionBoundTaskKey(parentId, String(origin, "parentMessageID")!, String(origin, "toolCallID")!);
            var job = nextJobs.FirstOrDefault(job => SameInvocation(origin, job["origin"]));
            var started = Number(receipt, "started") ?? Number(job, "started");
            if (!next.TryAdd(key, new(key, Copy(origin), DateTimeOffset.FromUnixTimeMilliseconds(started ?? 0))))
                throw new InvalidDataException("Duplicate native background invocation.");
            var facts = Copy(receipt);
            facts.Remove("output");
            nextReceipts.Add(key, facts);
        }
        foreach (var job in nextJobs.Where(job => job["origin"] is not null))
        {
            var origin = job["origin"]!;
            if (!ValidSubagentOrigin(origin, parentId) || String(job, "kind") != "subagent"
                || String(job, "completionID") != String(origin, "promptID") + "_completion"
                || !next.Values.Any(task => SameInvocation(task.Origin, origin)))
                throw new InvalidDataException("Unverified native background job origin.");
        }
        _backgroundJobs = nextJobs;
        _backgroundTasks.Clear();
        foreach (var item in next) _backgroundTasks.Add(item.Key, item.Value);
        foreach (var (key, facts) in nextReceipts)
        {
            _childReceipts.TryGetValue(key, out var previous);
            if (previous is not null && SameInvocation(previous.Data["origin"], facts["origin"])
                && Number(previous.Data, "through") >= Number(facts, "through")) continue;
            // The independent snapshot is lifecycle authority even if a historical
            // selection's subsequent interaction read is cancelled. Pending facts are
            // refetched after subscription, never inferred from a running tool.
            var retained = previous is not null && SameInvocation(previous.Data["origin"], facts["origin"])
                && CanRoute(next[key], facts) ? previous : null;
            _childReceipts[key] = new(facts,
                retained?.Permissions.Where(request => OwnsRequest(facts, request, false)).ToArray() ?? [],
                retained?.Forms.Where(request => OwnsRequest(facts, request, true)).ToArray() ?? [],
                previous is not null && SameInvocation(previous.Data["origin"], facts["origin"]) ? previous.History : []);
        }
    }

    private void PublishBackgroundActivities()
    {
        var result = new List<TurnInlayBackgroundActivity>();
        var represented = new HashSet<TurnInlaySessionBoundTaskKey>();
        foreach (var job in _backgroundJobs)
        {
            var kind = String(job, "kind") switch
            {
                "shell" => TurnInlayBackgroundActivityKind.Shell, "subagent" => TurnInlayBackgroundActivityKind.Subagent,
                "image" => TurnInlayBackgroundActivityKind.Image,
                "video" => TurnInlayBackgroundActivityKind.Video,
                "codemode" => TurnInlayBackgroundActivityKind.CodeMode,
                _ => throw new InvalidDataException("Invalid native background job kind."),
            };
            if (kind == TurnInlayBackgroundActivityKind.Subagent && job["origin"] is JsonObject origin)
            {
                var key = new TurnInlaySessionBoundTaskKey(SessionId, String(origin, "parentMessageID")!, String(origin, "toolCallID")!);
                if (_childReceipts.TryGetValue(key, out var receipt) && SameInvocation(origin, receipt.Data["origin"])
                    && ChildTaskLifecycles.FirstOrDefault(child => child.SourceMessageId == key.SourceMessageId && child.ToolCallId == key.ToolCallId) is { } child)
                {
                    result.Add(SubagentActivity(key, child, receipt, job));
                    represented.Add(key);
                }
                continue;
            }
            var id = String(job, "notificationID")!;
            ShellReadIdentity? identity = null;
            if (kind == TurnInlayBackgroundActivityKind.Shell && String(job["shell"], "id") is { Length: > 0 } shellId
                && String(job["shell"]?["location"], "directory") is { Length: > 0 } directory)
            {
                var expected = new ShellReadIdentity(_generation, id, String(job, "id")!, Number(job, "started")!.Value, shellId, directory);
                // Reuse only this exact live identity. Old activities cannot acquire a new
                // shell, directory, generation or recycled job by retaining a string ID.
                identity = BackgroundActivities.FirstOrDefault(activity => activity.Id == id)?.ShellReadIdentity is ShellReadIdentity previous
                    && previous == expected ? previous : expected;
            }
            result.Add(new(id, kind, String(job, "title"), String(job, "status") == "running"
                ? TurnInlayBackgroundActivityState.Running : TurnInlayBackgroundActivityState.Settled, Time(job, "started"))
            {
                CompletionMessageId = String(job, "completionID"), ShellReadIdentity = identity,
                Outcome = BackgroundOutcome(String(job, "taskStatus") ?? String(job, "status")),
            });
        }
        // A queued follow-up may own the job row while the delivered invocation still
        // owns a pending child tool. Keep both exact invocations visible and routable.
        foreach (var child in ChildTaskLifecycles.Where(child => child.OriginBackground == true))
        {
            var key = new TurnInlaySessionBoundTaskKey(child.ParentSessionId, child.SourceMessageId, child.ToolCallId);
            if (!represented.Contains(key) && _backgroundTasks.ContainsKey(key) && _childReceipts.TryGetValue(key, out var receipt))
                result.Add(SubagentActivity(key, child, receipt, null));
        }
        BackgroundActivities = result.ToArray();
    }

    private static TurnInlayBackgroundActivity SubagentActivity(TurnInlaySessionBoundTaskKey key, TurnInlayChildTaskLifecycle child,
        NativeChildReceipt receipt, JsonObject? job)
    {
        var started = Number(receipt.Data, "started") ?? Number(job, "started");
        return new(String(receipt.Data["origin"], "promptID")!, TurnInlayBackgroundActivityKind.Subagent,
            child.VerifiedDescription ?? String(job, "title"), !child.IsActive ? TurnInlayBackgroundActivityState.Settled
                : receipt.Permissions.Length > 0 ? TurnInlayBackgroundActivityState.WaitingForApproval
                : receipt.Forms.Length > 0 ? TurnInlayBackgroundActivityState.WaitingForQuestion : TurnInlayBackgroundActivityState.Running,
            started is { } time ? DateTimeOffset.FromUnixTimeMilliseconds(time) : null, child.ChildSession)
        {
            TaskKey = key, CompletionMessageId = child.ChildTurnMessageId + "_completion",
            Outcome = BackgroundOutcome(String(receipt.Data, "status")),
        };
    }

    public async Task<TurnInlayBackgroundShellOutputPage> ReadBackgroundShellOutputAsync(TurnInlayBackgroundActivity activity,
        long cursor, int limit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(activity);
        ArgumentOutOfRangeException.ThrowIfNegative(cursor);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
        ShellReadIdentity identity;
        lock (_sync)
        {
            EnsureTransport();
            identity = activity.ShellReadIdentity as ShellReadIdentity ?? throw new InvalidOperationException("Exact shell launch location is unavailable.");
            CheckOwner();
        }
        string? command = null;
        if (cursor == 0)
        {
            var info = await RequestAsync(HttpMethod.Get, LocationPath("/api/shell/" + Uri.EscapeDataString(identity.ShellId),
                identity.Directory), null, linked.Token).ConfigureAwait(false);
            lock (_sync) { EnsureTransport(); CheckOwner(); }
            if (String(info["data"], "id") != identity.ShellId || String(info["data"], "command") is not { } recordedCommand)
                throw new InvalidDataException("Invalid native shell command identity.");
            command = recordedCommand;
        }
        var response = await RequestAsync(HttpMethod.Get, LocationPath("/api/shell/" + Uri.EscapeDataString(identity.ShellId)
            + "/output?cursor=" + cursor.ToString(CultureInfo.InvariantCulture) + "&limit=" + limit.ToString(CultureInfo.InvariantCulture),
            identity.Directory), null, linked.Token).ConfigureAwait(false);
        lock (_sync) { EnsureTransport(); CheckOwner(); }
        var data = response["data"];
        if (String(data?["experimental"], "bytes") is not { } encoded || Number(data, "cursor") is not { } next || Number(data, "size") is not { } size
            || next < 0 || size < next || data?["truncated"] is not JsonValue truncated || !truncated.TryGetValue<bool>(out var loss))
            throw new InvalidDataException("Invalid native shell output page.");
        byte[] output;
        try { output = Convert.FromBase64String(encoded); }
        catch (FormatException error) { throw new InvalidDataException("Invalid native shell output bytes.", error); }
        if (next < cursor || next - cursor != output.Length || output.Length > limit)
            throw new InvalidDataException("Invalid native shell output byte range.");
        return new(output, next, size, loss) { Command = command };

        void CheckOwner()
        {
            if (identity.Generation != _generation || !BackgroundActivities.Any(current => current.Id == activity.Id
                && ReferenceEquals(current.ShellReadIdentity, identity)))
                throw new InvalidOperationException("Background shell activity is no longer owned by this session.");
        }
    }
}
