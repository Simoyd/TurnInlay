using System.Globalization;
using TurnInlay.Core;
using TurnInlay.Runtime;

namespace TurnInlay.Controls;

internal sealed class TurnInlayTaskTruthDiagnosticTokenMap
{
    private readonly object _gate = new();
    private readonly Dictionary<TurnInlayTaskTruthDiagnosticTokenKey, string> _tokens = [];
    private long _next;

    public string? Get(string kind, string? rawValue)
    {
        return string.IsNullOrWhiteSpace(rawValue)
            ? null
            : Get(new TurnInlayTaskTruthDiagnosticTokenKey(kind, rawValue.Trim(), null, null));
    }

    public string GetTaskKey(TurnInlaySessionBoundTaskKey taskKey)
    {
        return Get(new TurnInlayTaskTruthDiagnosticTokenKey(
            "taskKey",
            taskKey.ParentSessionId,
            taskKey.SourceMessageId,
            taskKey.ToolCallId));
    }

    private string Get(TurnInlayTaskTruthDiagnosticTokenKey key)
    {
        lock (_gate)
        {
            if (_tokens.TryGetValue(key, out var token))
            {
                return token;
            }

            token = $"{key.Kind}:{(++_next).ToString(CultureInfo.InvariantCulture)}";
            _tokens[key] = token;
            return token;
        }
    }
}

internal readonly record struct TurnInlayTaskTruthDiagnosticTokenKey(
    string Kind,
    string First,
    string? Second,
    string? Third);

internal readonly record struct TurnInlayTaskTruthDiagnosticJoinKey(
    string MessageToken,
    string ToolCallToken);

internal sealed record TurnInlayTaskTruthDiagnosticCaptureContext(
    string Trigger,
    string Surface,
    int HistoryLimit,
    TurnInlayTaskTruthDiagnosticTokenMap Tokens);

internal sealed record TurnInlayTaskTruthDiagnosticSnapshot(
    TurnInlayTaskTruthDiagnosticEnvelope Envelope,
    TurnInlayTaskTruthHostSessionContext HostSession,
    TurnInlayTaskTruthRuntimeSourceFacts RuntimeSources,
    TurnInlayTaskTruthRuntimeLifecycleFacts RuntimeLifecycle,
    TurnInlayTaskTruthControlProjectionFacts ControlProjection,
    TurnInlayTaskTruthViewProjectionFacts ViewProjection,
    IReadOnlyList<TurnInlayTaskTruthJoinRow> JoinMatrix,
    IReadOnlyList<TurnInlayTaskTruthMetadataTransitionFact> TransitionLog,
    IReadOnlyList<string> Limitations);

internal sealed record TurnInlayTaskTruthDiagnosticEnvelope(
    string SchemaVersion,
    string CaptureToken,
    DateTimeOffset CapturedAtUtc,
    string Trigger,
    string Surface,
    TurnInlayTaskTruthRedaction Redaction,
    int HistoryLimit,
    TurnInlayTaskTruthWatermarks Watermarks,
    TurnInlayTaskTruthRuntimeProvenance RuntimeProvenance);

internal sealed record TurnInlayTaskTruthRedaction(
    bool IncludeText,
    bool IncludeToolInputs,
    bool IncludePaths,
    bool IncludeRawPayload,
    string IdentifierMode,
    bool TokenMapSerialized);

internal sealed record TurnInlayTaskTruthWatermarks(
    long ControlSyncSequence,
    int MessageCount,
    int ToolActivityCount,
    int CapabilityChildSessionCount,
    int ChildTaskLifecycleCount,
    int PublishedSessionBoundTaskCount,
    int ActiveChipCount,
    int TranscriptTaskDetailCount);

internal sealed record TurnInlayTaskTruthRuntimeProvenance(
    bool RuntimeSessionAvailable,
    string RuntimeKind,
    string SidecarProvenanceState,
    string DetailLimitation);

internal sealed record TurnInlayTaskTruthHostSessionContext(
    string? ActiveSessionToken,
    string SessionState,
    bool IsBusy,
    bool CanCancel,
    bool SupportsChildSessions,
    bool SupportsTaskProgress,
    int MessageCount,
    int ToolActivityCount,
    int CapabilityChildSessionCount,
    int ChildTaskLifecycleCount,
    int PublishedSessionBoundTaskCount,
    int ActiveChipCount,
    int TranscriptTaskDetailCount);

internal sealed record TurnInlayTaskTruthRuntimeSourceFacts(
    IReadOnlyList<TurnInlayTaskTruthToolPartFact> TaskToolParts,
    IReadOnlyList<TurnInlayTaskTruthToolActivityFact> ToolActivities,
    IReadOnlyList<TurnInlayTaskTruthCapabilityChildFact> CapabilityChildSessions);

internal sealed record TurnInlayTaskTruthToolPartFact(
    int MessageIndex,
    int PartIndex,
    string? MessageToken,
    string? ToolCallToken,
    string ToolKind,
    string Status,
    bool HasMessageId,
    bool HasToolCallId,
    bool IsActive,
    string TerminalReason);

internal sealed record TurnInlayTaskTruthToolActivityFact(
    int Index,
    string? ToolCallToken,
    string ToolKind,
    string Status,
    bool HasToolCallId,
    bool IsActive,
    string TerminalReason);

internal sealed record TurnInlayTaskTruthCapabilityChildFact(
    int Index,
    string? ChildSessionToken,
    string? ParentSessionToken,
    string? SourceMessageToken,
    string? SourceToolCallToken,
    bool HasChildSessionId,
    bool HasParentSessionId,
    bool HasSourceMessageId,
    bool HasSourceToolCallId,
    string TerminalReason);

internal sealed record TurnInlayTaskTruthRuntimeLifecycleFacts(
    IReadOnlyList<TurnInlayTaskTruthLifecycleCandidate> LifecycleCandidates,
    IReadOnlyList<TurnInlayTaskTruthCandidateGroup> CandidateGroups);

internal sealed record TurnInlayTaskTruthLifecycleCandidate(
    int Index,
    string? TaskKeyToken,
    string? ParentSessionToken,
    string? SourceMessageToken,
    string? SourceToolCallToken,
    string? ChildSessionToken,
    string Status,
    bool Accepted,
    string TerminalReason);

internal sealed record TurnInlayTaskTruthCandidateGroup(
    string GroupKind,
    string? GroupToken,
    int CandidateCount,
    bool Accepted,
    string TerminalReason);

internal sealed record TurnInlayTaskTruthControlProjectionFacts(
    IReadOnlyList<TurnInlayTaskTruthProjectionDecision> ProjectSessionBoundTaskDecisions,
    IReadOnlyList<TurnInlayTaskTruthCandidateGroup> NormalizationGroups,
    IReadOnlyList<TurnInlayTaskTruthPublishedTaskFact> PublishedSessionBoundTasks);

internal sealed record TurnInlayTaskTruthProjectionDecision(
    int Index,
    string? TaskKeyToken,
    string? ParentSessionToken,
    string? SourceMessageToken,
    string? SourceToolCallToken,
    string? ChildSessionToken,
    string Status,
    bool Accepted,
    string TerminalReason);

internal sealed record TurnInlayTaskTruthPublishedTaskFact(
    int Index,
    string? TaskKeyToken,
    string? ParentSessionToken,
    string? SourceMessageToken,
    string? SourceToolCallToken,
    string? ChildSessionToken,
    string Status,
    bool IsActive,
    string TerminalReason);

internal sealed record TurnInlayTaskTruthViewProjectionFacts(
    IReadOnlyList<TurnInlayTaskTruthActiveChipFact> ActiveChips,
    IReadOnlyList<TurnInlayTaskTruthTaskDetailFact> TranscriptTaskDetails);

internal sealed record TurnInlayTaskTruthActiveChipFact(
    int Index,
    string Origin,
    string? SourceMessageToken,
    string? ToolCallToken,
    string ToolKind,
    string Status,
    bool CanOpenChildSession,
    string? ChildSessionToken,
    string TerminalReason);

internal sealed record TurnInlayTaskTruthTaskDetailFact(
    int Index,
    string? SourceMessageToken,
    string? ToolCallToken,
    string ToolKind,
    string Status,
    bool IsExpanded,
    bool CanOpenChildSession,
    string? ChildSessionToken,
    string TerminalReason);

internal sealed record TurnInlayTaskTruthJoinRow(
    int Index,
    string RowKind,
    string? TaskKeyToken,
    string? ParentSessionToken,
    string? SourceMessageToken,
    string? SourceToolCallToken,
    string? ChildSessionToken,
    bool TranscriptTaskToolPresent,
    bool ToolActivityPresent,
    bool CapabilityChildPresent,
    bool LifecycleAccepted,
    bool SessionBoundTaskProjected,
    bool PublishedSessionBoundTaskPresent,
    bool ActiveChipPresent,
    bool ActiveChipNavigable,
    bool TranscriptDetailPresent,
    bool TranscriptDetailActionVisible,
    string FirstDropLayer,
    IReadOnlyList<string> DropReasons);

internal sealed record TurnInlayTaskTruthMetadataTransitionFact(
    int Index,
    long Sequence,
    DateTimeOffset TimestampUtc,
    string Source,
    string Action,
    string? MessageToken,
    string? PartToken,
    string? ToolCallToken,
    string? Status,
    bool IsTaskTool,
    bool StateMetadataPresent,
    bool TopLevelMetadataPresent,
    bool StateMetadataChildSessionPresent,
    bool TopLevelMetadataChildSessionPresent,
    bool AuthoritativeChildSessionPresent,
    string? ChildSessionToken,
    string? ParentSessionToken,
    string TerminalReason);

internal static class TurnInlayTaskTruthDiagnosticSnapshotBuilder
{
    private const string SchemaVersion = "turninlay.task-truth.v1";

    internal static TurnInlayTaskTruthDiagnosticSnapshot Build(
        ITurnInlaySession session,
        IReadOnlyList<TurnInlayChildTaskLifecycle> childTaskLifecycles,
        IReadOnlyList<TurnInlaySessionBoundTask> publishedSessionBoundTasks,
        TurnInlayTaskTruthViewProjectionFacts viewProjection,
        TurnInlayTaskTruthDiagnosticCaptureContext context,
        long controlSyncSequence)
    {
        var tokens = context.Tokens;
        var boundedHistoryLimit = Math.Clamp(context.HistoryLimit, 0, 300);
        var messages = session.Messages;
        var taskToolParts = BuildTaskToolParts(messages, tokens);
        var toolActivities = BuildToolActivities(session.ToolActivities, tokens);
        var capabilityChildren = BuildCapabilityChildren(session.Capabilities.ChildSessions, tokens);
        var lifecycleCandidates = BuildLifecycleCandidates(childTaskLifecycles, tokens);
        var projectionDecisions = BuildProjectionDecisions(session, childTaskLifecycles, tokens);
        var projected = projectionDecisions.Where(static decision => decision.Accepted).ToArray();
        var normalizationGroups = BuildNormalizationGroups(projected);
        var published = BuildPublishedTasks(publishedSessionBoundTasks, tokens);
        var joinMatrix = BuildJoinMatrix(taskToolParts, toolActivities, capabilityChildren, lifecycleCandidates, projectionDecisions, normalizationGroups, published, viewProjection);
        var lifecycleGroups = BuildLifecycleGroups(lifecycleCandidates);
        var runtimeAvailable = session is TurnInlayRuntimeSession;
        var transitionLog = BuildTransitionLog(session, tokens, boundedHistoryLimit);
        var activeChipCount = viewProjection.ActiveChips.Count;
        var transcriptTaskDetailCount = viewProjection.TranscriptTaskDetails.Count;
        var limitations = new List<string>
        {
            "capture-current-state-only; no /children refresh is triggered by task-truth diagnostics",
            "task metadata transition log is bounded and redacted; it records metadata presence/timing but not prompts, paths, raw payloads, or tool input/output",
        };

        taskToolParts = LimitRows(
            taskToolParts,
            boundedHistoryLimit,
            static row => !IsAcceptedTerminalReason(row.TerminalReason),
            nameof(TurnInlayTaskTruthRuntimeSourceFacts.TaskToolParts),
            limitations);
        toolActivities = LimitRows(
            toolActivities,
            boundedHistoryLimit,
            static row => !IsAcceptedTerminalReason(row.TerminalReason),
            nameof(TurnInlayTaskTruthRuntimeSourceFacts.ToolActivities),
            limitations);
        capabilityChildren = LimitRows(
            capabilityChildren,
            boundedHistoryLimit,
            static row => !IsAcceptedTerminalReason(row.TerminalReason),
            nameof(TurnInlayTaskTruthRuntimeSourceFacts.CapabilityChildSessions),
            limitations);
        lifecycleCandidates = LimitRows(
            lifecycleCandidates,
            boundedHistoryLimit,
            static row => !row.Accepted,
            nameof(TurnInlayTaskTruthRuntimeLifecycleFacts.LifecycleCandidates),
            limitations);
        normalizationGroups = LimitRows(
            normalizationGroups,
            boundedHistoryLimit,
            static row => !row.Accepted,
            nameof(TurnInlayTaskTruthControlProjectionFacts.NormalizationGroups),
            limitations);
        lifecycleGroups = LimitRows(
            lifecycleGroups,
            boundedHistoryLimit,
            static row => !row.Accepted,
            nameof(TurnInlayTaskTruthRuntimeLifecycleFacts.CandidateGroups),
            limitations);
        projectionDecisions = LimitRows(
            projectionDecisions,
            boundedHistoryLimit,
            static row => !row.Accepted,
            nameof(TurnInlayTaskTruthControlProjectionFacts.ProjectSessionBoundTaskDecisions),
            limitations);
        published = LimitRows(
            published,
            boundedHistoryLimit,
            static row => !IsAcceptedTerminalReason(row.TerminalReason),
            nameof(TurnInlayTaskTruthControlProjectionFacts.PublishedSessionBoundTasks),
            limitations);
        viewProjection = new TurnInlayTaskTruthViewProjectionFacts(
            LimitRows(
                viewProjection.ActiveChips,
                boundedHistoryLimit,
                static row => !IsAcceptedTerminalReason(row.TerminalReason),
                nameof(TurnInlayTaskTruthViewProjectionFacts.ActiveChips),
                limitations),
            LimitRows(
                viewProjection.TranscriptTaskDetails,
                boundedHistoryLimit,
                static row => !IsAcceptedTerminalReason(row.TerminalReason),
                nameof(TurnInlayTaskTruthViewProjectionFacts.TranscriptTaskDetails),
                limitations));
        joinMatrix = LimitRows(
            joinMatrix,
            boundedHistoryLimit,
            static row => !string.Equals(row.FirstDropLayer, "none", StringComparison.Ordinal),
            nameof(TurnInlayTaskTruthDiagnosticSnapshot.JoinMatrix),
            limitations);
        transitionLog = LimitRows(
            transitionLog,
            boundedHistoryLimit,
            static row => !row.AuthoritativeChildSessionPresent,
            nameof(TurnInlayTaskTruthDiagnosticSnapshot.TransitionLog),
            limitations);

        if (!runtimeAvailable)
        {
            limitations.Add("runtime sidecar provenance unavailable because active session is not TurnInlayRuntimeSession");
        }
        else
        {
            limitations.Add("sidecar provenance is limited to runtime-session presence");
        }

        return new TurnInlayTaskTruthDiagnosticSnapshot(
            new TurnInlayTaskTruthDiagnosticEnvelope(
                SchemaVersion,
                tokens.Get("capture", Guid.NewGuid().ToString("N"))!,
                DateTimeOffset.UtcNow,
                NormalizeTrigger(context.Trigger),
                string.IsNullOrWhiteSpace(context.Surface) ? "debug-host.task-truth" : context.Surface.Trim(),
                new TurnInlayTaskTruthRedaction(false, false, false, false, "pass-scoped-opaque-tokens", false),
                boundedHistoryLimit,
                new TurnInlayTaskTruthWatermarks(
                    controlSyncSequence,
                    messages.Count,
                    session.ToolActivities.Count,
                    session.Capabilities.ChildSessions.Count,
                    childTaskLifecycles.Count,
                    publishedSessionBoundTasks.Count,
                    activeChipCount,
                    transcriptTaskDetailCount),
                new TurnInlayTaskTruthRuntimeProvenance(
                    runtimeAvailable,
                    runtimeAvailable ? "TurnInlayRuntimeSession" : "non-runtime-session",
                    runtimeAvailable ? "limited" : "unavailable",
                    runtimeAvailable
                        ? "Task-truth export does not serialize general diagnostic windows or raw runtime snapshots."
                        : "No runtime adapter provenance exists for non-runtime or test sessions.")),
            new TurnInlayTaskTruthHostSessionContext(
                tokens.Get("session", session.SessionId),
                session.State.ToString(),
                session.IsBusy,
                session.CanCancel,
                session.Capabilities.SupportsChildSessions,
                session.Capabilities.SupportsTaskProgress,
                messages.Count,
                session.ToolActivities.Count,
                session.Capabilities.ChildSessions.Count,
                childTaskLifecycles.Count,
                publishedSessionBoundTasks.Count,
                activeChipCount,
                transcriptTaskDetailCount),
            new TurnInlayTaskTruthRuntimeSourceFacts(taskToolParts, toolActivities, capabilityChildren),
            new TurnInlayTaskTruthRuntimeLifecycleFacts(lifecycleCandidates, lifecycleGroups),
            new TurnInlayTaskTruthControlProjectionFacts(projectionDecisions, normalizationGroups, published),
            viewProjection,
            joinMatrix,
            transitionLog,
            limitations);
    }

    private static IReadOnlyList<TurnInlayTaskTruthMetadataTransitionFact> BuildTransitionLog(
        ITurnInlaySession session,
        TurnInlayTaskTruthDiagnosticTokenMap tokens,
        int historyLimit)
    {
        if (session is not TurnInlayRuntimeSession runtime)
        {
            return Array.Empty<TurnInlayTaskTruthMetadataTransitionFact>();
        }

        return runtime.ExportTaskMetadataTransitions(historyLimit)
            .Select((transition, index) => new TurnInlayTaskTruthMetadataTransitionFact(
                index,
                transition.Sequence,
                transition.TimestampUtc,
                transition.Source,
                transition.Action,
                tokens.Get("message", transition.MessageId),
                tokens.Get("part", transition.PartId),
                tokens.Get("toolCall", transition.ToolCallId),
                transition.Status,
                transition.IsTaskTool,
                transition.StateMetadataPresent,
                transition.TopLevelMetadataPresent,
                transition.StateMetadataChildSessionPresent,
                transition.TopLevelMetadataChildSessionPresent,
                transition.AuthoritativeChildSessionPresent,
                tokens.Get("childSession", transition.ChildSessionId),
                tokens.Get("session", transition.ParentSessionId),
                transition.TerminalReason))
            .ToArray();
    }

    private static IReadOnlyList<TurnInlayTaskTruthToolPartFact> BuildTaskToolParts(IReadOnlyList<TurnInlayMessage> messages, TurnInlayTaskTruthDiagnosticTokenMap tokens)
    {
        var rows = new List<TurnInlayTaskTruthToolPartFact>();
        for (var messageIndex = 0; messageIndex < messages.Count; messageIndex++)
        {
            var message = messages[messageIndex];
            for (var partIndex = 0; partIndex < message.Parts.Count; partIndex++)
            {
                if (message.Parts[partIndex] is not TurnInlayToolMessagePart toolPart)
                {
                    continue;
                }

                var toolKind = ClassifyToolName(toolPart.ToolName);
                if (toolKind != "task")
                {
                    continue;
                }

                var hasMessageId = !string.IsNullOrWhiteSpace(message.Id);
                var hasCallId = !string.IsNullOrWhiteSpace(toolPart.CallId);
                rows.Add(new TurnInlayTaskTruthToolPartFact(
                    messageIndex,
                    partIndex,
                    tokens.Get("message", message.Id),
                    tokens.Get("toolCall", toolPart.CallId),
                    toolKind,
                    toolPart.Status.ToString(),
                    hasMessageId,
                    hasCallId,
                    IsActive(toolPart.Status),
                    hasCallId ? "raw.accepted-task-tool" : "raw.tool-missing-call-id"));
            }
        }

        return rows;
    }

    private static IReadOnlyList<TurnInlayTaskTruthToolActivityFact> BuildToolActivities(IReadOnlyList<TurnInlayToolActivity> activities, TurnInlayTaskTruthDiagnosticTokenMap tokens)
    {
        return activities.Select((activity, index) =>
        {
            var hasCallId = !string.IsNullOrWhiteSpace(activity.CallId);
            var isActive = IsActive(activity.Status);
            var terminal = isActive
                ? hasCallId ? "chip.fallback-no-source-message" : "chip.fallback-status-only"
                : "chip.transcript-tool-not-active";
            return new TurnInlayTaskTruthToolActivityFact(
                index,
                tokens.Get("toolCall", activity.CallId),
                ClassifyToolName(activity.ToolName),
                activity.Status.ToString(),
                hasCallId,
                isActive,
                terminal);
        }).ToArray();
    }

    private static IReadOnlyList<TurnInlayTaskTruthCapabilityChildFact> BuildCapabilityChildren(IReadOnlyList<TurnInlaySessionReference> children, TurnInlayTaskTruthDiagnosticTokenMap tokens)
    {
        return children.Select((child, index) =>
        {
            var hasChild = !string.IsNullOrWhiteSpace(child.SessionId);
            var hasParent = !string.IsNullOrWhiteSpace(child.ParentSessionId);
            var hasMessage = !string.IsNullOrWhiteSpace(child.SourceMessageId);
            var hasTool = !string.IsNullOrWhiteSpace(child.SourceToolCallId);
            var reason = !hasChild ? "raw.child-reference-missing-id"
                : !hasMessage ? "capability.reference-missing-source-message"
                : !hasTool ? "capability.reference-missing-source-tool"
                : "capability.child-reference-present";
            return new TurnInlayTaskTruthCapabilityChildFact(
                index,
                tokens.Get("childSession", child.SessionId),
                tokens.Get("session", child.ParentSessionId),
                tokens.Get("message", child.SourceMessageId),
                tokens.Get("toolCall", child.SourceToolCallId),
                hasChild,
                hasParent,
                hasMessage,
                hasTool,
                reason);
        }).ToArray();
    }

    private static IReadOnlyList<TurnInlayTaskTruthLifecycleCandidate> BuildLifecycleCandidates(IReadOnlyList<TurnInlayChildTaskLifecycle> lifecycles, TurnInlayTaskTruthDiagnosticTokenMap tokens)
    {
        return lifecycles.Select((lifecycle, index) =>
        {
            var taskKey = CreateTaskKeyToken(tokens, lifecycle.ParentSessionId, lifecycle.SourceMessageId, lifecycle.ToolCallId);
            var reason = lifecycle.Authority == TurnInlayTaskBindingAuthority.VerifiedCompletedReceipt
                && lifecycle.Status == TurnInlayToolStatus.Completed
                && string.IsNullOrWhiteSpace(lifecycle.ChildSession.SessionId)
                && taskKey is not null
                    ? "lifecycle.accepted-verified-receipt"
                : string.IsNullOrWhiteSpace(lifecycle.ChildSession.SessionId) ? "raw.child-reference-missing-id"
                : string.IsNullOrWhiteSpace(lifecycle.ParentSessionId) ? "lifecycle.expected-parent-mismatch"
                : string.IsNullOrWhiteSpace(lifecycle.SourceMessageId) ? "lifecycle.no-task-tool"
                : string.IsNullOrWhiteSpace(lifecycle.ToolCallId) ? "raw.tool-missing-call-id"
                : !string.IsNullOrWhiteSpace(lifecycle.ChildSession.SourceMessageId) || !string.IsNullOrWhiteSpace(lifecycle.ChildSession.SourceToolCallId)
                    ? "lifecycle.accepted-explicit"
                    : "lifecycle.accepted-inferred";
            var accepted = reason.StartsWith("lifecycle.accepted", StringComparison.Ordinal);
            return new TurnInlayTaskTruthLifecycleCandidate(
                index,
                taskKey,
                tokens.Get("session", lifecycle.ParentSessionId),
                tokens.Get("message", lifecycle.SourceMessageId),
                tokens.Get("toolCall", lifecycle.ToolCallId),
                tokens.Get("childSession", lifecycle.ChildSession.SessionId),
                lifecycle.Status.ToString(),
                accepted,
                reason);
        }).ToArray();
    }

    private static IReadOnlyList<TurnInlayTaskTruthProjectionDecision> BuildProjectionDecisions(ITurnInlaySession session, IReadOnlyList<TurnInlayChildTaskLifecycle> lifecycles, TurnInlayTaskTruthDiagnosticTokenMap tokens)
    {
        var toolParts = TurnInlayTaskToolPartIndex.Create(session.Messages);
        return lifecycles.Select((lifecycle, index) =>
        {
            var eligibility = TurnInlaySessionBoundTaskEligibilityEvaluator.Evaluate(session.SessionId, lifecycle, toolParts);
            return new TurnInlayTaskTruthProjectionDecision(
                index,
                CreateTaskKeyToken(tokens, lifecycle.ParentSessionId, lifecycle.SourceMessageId, lifecycle.ToolCallId),
                tokens.Get("session", lifecycle.ParentSessionId),
                tokens.Get("message", lifecycle.SourceMessageId),
                tokens.Get("toolCall", lifecycle.ToolCallId),
                tokens.Get("childSession", lifecycle.ChildSession.SessionId),
                lifecycle.Status.ToString(),
                eligibility.IsEligible,
                eligibility.Reason);
        }).ToArray();
    }

    private static IReadOnlyList<TurnInlayTaskTruthCandidateGroup> BuildLifecycleGroups(IReadOnlyList<TurnInlayTaskTruthLifecycleCandidate> candidates)
    {
        return candidates
            .GroupBy(static candidate => candidate.TaskKeyToken ?? "orphan:lifecycle", StringComparer.Ordinal)
            .Select(static group => new TurnInlayTaskTruthCandidateGroup(
                "lifecycle.task-key",
                group.Key,
                group.Count(),
                group.All(candidate => candidate.Accepted),
                group.All(candidate => candidate.Accepted) ? "lifecycle.accepted-explicit" : group.First(candidate => !candidate.Accepted).TerminalReason))
            .ToArray();
    }

    private static IReadOnlyList<TurnInlayTaskTruthCandidateGroup> BuildNormalizationGroups(IReadOnlyList<TurnInlayTaskTruthProjectionDecision> projected)
    {
        return projected
            .GroupBy(static decision => decision.TaskKeyToken ?? "orphan:projection", StringComparer.Ordinal)
            .Select(static group =>
            {
                var childCount = group.Select(static decision => decision.ChildSessionToken).Distinct(StringComparer.Ordinal).Count();
                var accepted = childCount == 1;
                return new TurnInlayTaskTruthCandidateGroup(
                    "control.normalization.task-key",
                    group.Key,
                    group.Count(),
                    accepted,
                    accepted ? "control.published" : "control.normalized-ambiguous-child");
            })
            .ToArray();
    }

    private static IReadOnlyList<TurnInlayTaskTruthPublishedTaskFact> BuildPublishedTasks(IReadOnlyList<TurnInlaySessionBoundTask> tasks, TurnInlayTaskTruthDiagnosticTokenMap tokens)
    {
        return tasks.Select((task, index) => new TurnInlayTaskTruthPublishedTaskFact(
            index,
            CreateTaskKeyToken(tokens, task.ParentSessionId, task.SourceMessageId, task.ToolCallId),
            tokens.Get("session", task.ParentSessionId),
            tokens.Get("message", task.SourceMessageId),
            tokens.Get("toolCall", task.ToolCallId),
            tokens.Get("childSession", task.ChildSession.SessionId),
            task.Status.ToString(),
            task.IsActive,
            "control.published")).ToArray();
    }

    private static IReadOnlyList<TurnInlayTaskTruthJoinRow> BuildJoinMatrix(
        IReadOnlyList<TurnInlayTaskTruthToolPartFact> taskToolParts,
        IReadOnlyList<TurnInlayTaskTruthToolActivityFact> toolActivities,
        IReadOnlyList<TurnInlayTaskTruthCapabilityChildFact> capabilityChildren,
        IReadOnlyList<TurnInlayTaskTruthLifecycleCandidate> lifecycleCandidates,
        IReadOnlyList<TurnInlayTaskTruthProjectionDecision> projectionDecisions,
        IReadOnlyList<TurnInlayTaskTruthCandidateGroup> normalizationGroups,
        IReadOnlyList<TurnInlayTaskTruthPublishedTaskFact> published,
        TurnInlayTaskTruthViewProjectionFacts view)
    {
        var keys = new HashSet<TurnInlayTaskTruthDiagnosticJoinKey>();
        foreach (var row in taskToolParts.Where(static row => row.MessageToken is not null && row.ToolCallToken is not null))
        {
            keys.Add(new TurnInlayTaskTruthDiagnosticJoinKey(row.MessageToken!, row.ToolCallToken!));
        }

        foreach (var row in capabilityChildren.Where(static row => row.SourceMessageToken is not null && row.SourceToolCallToken is not null))
        {
            keys.Add(new TurnInlayTaskTruthDiagnosticJoinKey(row.SourceMessageToken!, row.SourceToolCallToken!));
        }

        foreach (var row in lifecycleCandidates.Where(static row => row.SourceMessageToken is not null && row.SourceToolCallToken is not null))
        {
            keys.Add(new TurnInlayTaskTruthDiagnosticJoinKey(row.SourceMessageToken!, row.SourceToolCallToken!));
        }

        foreach (var row in view.TranscriptTaskDetails.Where(static row => row.SourceMessageToken is not null && row.ToolCallToken is not null))
        {
            keys.Add(new TurnInlayTaskTruthDiagnosticJoinKey(row.SourceMessageToken!, row.ToolCallToken!));
        }

        var rows = new List<TurnInlayTaskTruthJoinRow>();
        foreach (var key in keys
                     .OrderBy(static key => key.MessageToken, StringComparer.Ordinal)
                     .ThenBy(static key => key.ToolCallToken, StringComparer.Ordinal))
        {
            var messageToken = key.MessageToken;
            var toolCallToken = key.ToolCallToken;
            var transcript = taskToolParts.FirstOrDefault(row => row.MessageToken == messageToken && row.ToolCallToken == toolCallToken);
            var activity = toolActivities.FirstOrDefault(row => row.ToolCallToken == toolCallToken);
            var capability = capabilityChildren.FirstOrDefault(row => row.SourceMessageToken == messageToken && row.SourceToolCallToken == toolCallToken);
            var lifecycle = lifecycleCandidates.FirstOrDefault(row => row.SourceMessageToken == messageToken && row.SourceToolCallToken == toolCallToken);
            var projectionDecision = projectionDecisions.FirstOrDefault(row => row.SourceMessageToken == messageToken && row.SourceToolCallToken == toolCallToken);
            var projected = projectionDecision?.Accepted == true ? projectionDecision : null;
            var publishedRow = published.FirstOrDefault(row => row.SourceMessageToken == messageToken && row.SourceToolCallToken == toolCallToken);
            var taskKeyToken = publishedRow?.TaskKeyToken ?? projectionDecision?.TaskKeyToken ?? lifecycle?.TaskKeyToken;
            var normalization = taskKeyToken is null
                ? null
                : normalizationGroups.FirstOrDefault(row => string.Equals(row.GroupToken, taskKeyToken, StringComparison.Ordinal) && !row.Accepted);
            var chip = view.ActiveChips.FirstOrDefault(row => row.SourceMessageToken == messageToken && row.ToolCallToken == toolCallToken);
            var detail = view.TranscriptTaskDetails.FirstOrDefault(row => row.SourceMessageToken == messageToken && row.ToolCallToken == toolCallToken);
            var reasons = new[]
                {
                    transcript?.TerminalReason,
                    transcript is null ? activity?.TerminalReason : null,
                    capability?.TerminalReason,
                    lifecycle?.TerminalReason,
                    projectionDecision?.TerminalReason,
                    normalization?.TerminalReason,
                    publishedRow?.TerminalReason,
                    chip?.TerminalReason,
                    detail?.TerminalReason,
                }
                .Where(static reason => !string.IsNullOrWhiteSpace(reason))
                .Cast<string>()
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            rows.Add(new TurnInlayTaskTruthJoinRow(
                rows.Count,
                "task-key",
                taskKeyToken,
                publishedRow?.ParentSessionToken ?? projectionDecision?.ParentSessionToken ?? lifecycle?.ParentSessionToken,
                messageToken,
                toolCallToken,
                publishedRow?.ChildSessionToken ?? projected?.ChildSessionToken ?? lifecycle?.ChildSessionToken ?? capability?.ChildSessionToken ?? chip?.ChildSessionToken ?? detail?.ChildSessionToken,
                transcript is not null,
                activity is not null,
                capability is not null,
                lifecycle?.Accepted == true,
                projected is not null,
                publishedRow is not null,
                chip is not null,
                chip?.CanOpenChildSession == true,
                detail is not null,
                detail?.CanOpenChildSession == true,
                FirstDropLayer(reasons),
                reasons));
        }

        foreach (var child in capabilityChildren.Where(static row => row.SourceMessageToken is null || row.SourceToolCallToken is null))
        {
            rows.Add(new TurnInlayTaskTruthJoinRow(rows.Count, "orphan-capability-child", null, child.ParentSessionToken, child.SourceMessageToken, child.SourceToolCallToken, child.ChildSessionToken, false, false, true, false, false, false, false, false, false, false, "capability", [child.TerminalReason]));
        }

        foreach (var activity in toolActivities.Where(row => row.IsActive && !view.ActiveChips.Any(chip => chip.ToolCallToken == row.ToolCallToken && chip.Origin == "transcript-tool")))
        {
            rows.Add(new TurnInlayTaskTruthJoinRow(rows.Count, "orphan-tool-activity", null, null, null, activity.ToolCallToken, null, false, true, false, false, false, false, view.ActiveChips.Any(chip => chip.ToolCallToken == activity.ToolCallToken), false, false, false, "chip", [activity.TerminalReason]));
        }

        return rows;
    }

    private static string FirstDropLayer(IReadOnlyList<string> reasons)
    {
        if (reasons.Count == 0 || reasons.All(IsAcceptedTerminalReason))
        {
            return "none";
        }

        var firstDrop = reasons.First(static reason => !IsAcceptedTerminalReason(reason));
        var dot = firstDrop.IndexOf('.', StringComparison.Ordinal);
        return dot <= 0 ? "unknown" : firstDrop[..dot];
    }

    private static IReadOnlyList<T> LimitRows<T>(
        IReadOnlyList<T> rows,
        int limit,
        Func<T, bool> isDropRow,
        string collectionName,
        ICollection<string> limitations)
    {
        if (rows.Count <= limit)
        {
            return rows;
        }

        limitations.Add($"historyLimit applied to {collectionName}; terminal/drop rows are prioritized when truncating current-state diagnostics");
        if (limit <= 0)
        {
            return Array.Empty<T>();
        }

        var selected = new HashSet<T>();
        foreach (var row in rows.Where(isDropRow).TakeLast(limit))
        {
            selected.Add(row);
        }

        if (selected.Count < limit)
        {
            foreach (var row in rows.Where(row => !selected.Contains(row)).TakeLast(limit - selected.Count))
            {
                selected.Add(row);
            }
        }

        return rows.Where(selected.Contains).ToArray();
    }

    private static bool IsAcceptedTerminalReason(string? reason)
    {
        return reason is "control.published"
            or "chip.target-found"
            or "decoration.target-set"
            or "raw.accepted-task-tool"
            or "capability.child-reference-present"
            || (reason?.StartsWith("lifecycle.accepted", StringComparison.Ordinal) == true);
    }

    internal static string ClassifyToolName(string? toolName)
    {
        if (string.IsNullOrWhiteSpace(toolName))
        {
            return "unknown";
        }

        return TurnInlayToolIdentity.Is(toolName, "task") ? "task" : "non-task";
    }

    internal static string NormalizeToolStatusText(string? statusText)
    {
        return statusText?.Trim() switch
        {
            "Pending" => nameof(TurnInlayToolStatus.Pending),
            "Running" => nameof(TurnInlayToolStatus.Running),
            "Completed" => nameof(TurnInlayToolStatus.Completed),
            "Error" => nameof(TurnInlayToolStatus.Error),
            _ => "unknown",
        };
    }

    internal static string NormalizeToolStatus(TurnInlayToolStatus status)
    {
        return status switch
        {
            TurnInlayToolStatus.Pending => nameof(TurnInlayToolStatus.Pending),
            TurnInlayToolStatus.Running => nameof(TurnInlayToolStatus.Running),
            TurnInlayToolStatus.Completed => nameof(TurnInlayToolStatus.Completed),
            TurnInlayToolStatus.Error => nameof(TurnInlayToolStatus.Error),
            _ => "unknown",
        };
    }

    private static bool IsActive(TurnInlayToolStatus status)
    {
        return status is TurnInlayToolStatus.Pending or TurnInlayToolStatus.Running;
    }

    private static string? CreateTaskKeyToken(TurnInlayTaskTruthDiagnosticTokenMap tokens, string? parentSessionId, string? sourceMessageId, string? sourceToolCallId)
    {
        return string.IsNullOrWhiteSpace(parentSessionId) || string.IsNullOrWhiteSpace(sourceMessageId) || string.IsNullOrWhiteSpace(sourceToolCallId)
            ? null
            : tokens.GetTaskKey(new TurnInlaySessionBoundTaskKey(
                parentSessionId.Trim(),
                sourceMessageId.Trim(),
                sourceToolCallId.Trim()));
    }

    private static string NormalizeTrigger(string? trigger)
    {
        return trigger switch
        {
            "latest" or "export" or "copy" or "manual" => trigger,
            _ => "manual",
        };
    }
}
