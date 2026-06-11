using System.Globalization;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Controls;

internal sealed class OpenCodeTaskTruthDiagnosticTokenMap
{
    private readonly object _gate = new();
    private readonly Dictionary<string, string> _tokens = new(StringComparer.Ordinal);
    private long _next;

    public string? Get(string kind, string? rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return null;
        }

        var key = $"{kind}\u001f{rawValue.Trim()}";
        lock (_gate)
        {
            if (_tokens.TryGetValue(key, out var token))
            {
                return token;
            }

            token = $"{kind}:{(++_next).ToString(CultureInfo.InvariantCulture)}";
            _tokens[key] = token;
            return token;
        }
    }
}

internal sealed record OpenCodeTaskTruthDiagnosticCaptureContext(
    string Trigger,
    string Surface,
    string PassToken,
    int HistoryLimit,
    OpenCodeTaskTruthDiagnosticTokenMap Tokens);

internal sealed record OpenCodeTaskTruthDiagnosticSnapshot(
    OpenCodeTaskTruthDiagnosticEnvelope Envelope,
    OpenCodeTaskTruthHostSessionContext HostSession,
    OpenCodeTaskTruthRuntimeSourceFacts RuntimeSources,
    OpenCodeTaskTruthRuntimeLifecycleFacts RuntimeLifecycle,
    OpenCodeTaskTruthControlProjectionFacts ControlProjection,
    OpenCodeTaskTruthViewProjectionFacts ViewProjection,
    IReadOnlyList<OpenCodeTaskTruthJoinRow> JoinMatrix,
    IReadOnlyList<OpenCodeTaskTruthMetadataTransitionFact> TransitionLog,
    OpenCodeTaskTruthUpstreamTaskMetadataTrace UpstreamTaskMetadataTrace,
    IReadOnlyList<string> Limitations);

internal sealed record OpenCodeTaskTruthDiagnosticEnvelope(
    string SchemaVersion,
    string CaptureToken,
    DateTimeOffset CapturedAtUtc,
    string Trigger,
    string Surface,
    OpenCodeTaskTruthRedaction Redaction,
    int HistoryLimit,
    OpenCodeTaskTruthWatermarks Watermarks,
    OpenCodeTaskTruthRuntimeProvenance RuntimeProvenance);

internal sealed record OpenCodeTaskTruthRedaction(
    bool IncludeText,
    bool IncludeToolInputs,
    bool IncludePaths,
    bool IncludeRawPayload,
    string IdentifierMode,
    bool TokenMapSerialized);

internal sealed record OpenCodeTaskTruthWatermarks(
    long ControlSyncSequence,
    long PublishedSessionBoundTaskGeneration,
    int MessageCount,
    int ToolActivityCount,
    int CapabilityChildSessionCount,
    int ChildTaskLifecycleCount,
    int PublishedSessionBoundTaskCount,
    int ActiveChipCount,
    int TranscriptTaskDetailCount);

internal sealed record OpenCodeTaskTruthRuntimeProvenance(
    bool RuntimeSessionAvailable,
    string RuntimeKind,
    string SidecarProvenanceState,
    string DetailLimitation);

internal sealed record OpenCodeTaskTruthHostSessionContext(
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

internal sealed record OpenCodeTaskTruthRuntimeSourceFacts(
    IReadOnlyList<OpenCodeTaskTruthToolPartFact> TaskToolParts,
    IReadOnlyList<OpenCodeTaskTruthToolActivityFact> ToolActivities,
    IReadOnlyList<OpenCodeTaskTruthCapabilityChildFact> CapabilityChildSessions);

internal sealed record OpenCodeTaskTruthToolPartFact(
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

internal sealed record OpenCodeTaskTruthToolActivityFact(
    int Index,
    string? ToolCallToken,
    string ToolKind,
    string Status,
    bool HasToolCallId,
    bool IsActive,
    string TerminalReason);

internal sealed record OpenCodeTaskTruthCapabilityChildFact(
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

internal sealed record OpenCodeTaskTruthRuntimeLifecycleFacts(
    IReadOnlyList<OpenCodeTaskTruthLifecycleCandidate> LifecycleCandidates,
    IReadOnlyList<OpenCodeTaskTruthCandidateGroup> CandidateGroups);

internal sealed record OpenCodeTaskTruthLifecycleCandidate(
    int Index,
    string? TaskKeyToken,
    string? ParentSessionToken,
    string? SourceMessageToken,
    string? SourceToolCallToken,
    string? ChildSessionToken,
    string Status,
    bool Accepted,
    string TerminalReason);

internal sealed record OpenCodeTaskTruthCandidateGroup(
    string GroupKind,
    string? GroupToken,
    int CandidateCount,
    bool Accepted,
    string TerminalReason);

internal sealed record OpenCodeTaskTruthControlProjectionFacts(
    IReadOnlyList<OpenCodeTaskTruthProjectionDecision> ProjectSessionBoundTaskDecisions,
    IReadOnlyList<OpenCodeTaskTruthCandidateGroup> NormalizationGroups,
    IReadOnlyList<OpenCodeTaskTruthPublishedTaskFact> PublishedSessionBoundTasks);

internal sealed record OpenCodeTaskTruthProjectionDecision(
    int Index,
    string? TaskKeyToken,
    string? ParentSessionToken,
    string? SourceMessageToken,
    string? SourceToolCallToken,
    string? ChildSessionToken,
    string Status,
    bool Accepted,
    string TerminalReason);

internal sealed record OpenCodeTaskTruthPublishedTaskFact(
    int Index,
    string? TaskKeyToken,
    string? ParentSessionToken,
    string? SourceMessageToken,
    string? SourceToolCallToken,
    string? ChildSessionToken,
    string Status,
    bool IsActive,
    string TerminalReason);

internal sealed record OpenCodeTaskTruthViewProjectionFacts(
    IReadOnlyList<OpenCodeTaskTruthActiveChipFact> ActiveChips,
    IReadOnlyList<OpenCodeTaskTruthTaskDetailFact> TranscriptTaskDetails);

internal sealed record OpenCodeTaskTruthActiveChipFact(
    int Index,
    string Origin,
    string? SourceMessageToken,
    string? ToolCallToken,
    string ToolKind,
    string Status,
    bool CanOpenChildSession,
    string? ChildSessionToken,
    string TerminalReason);

internal sealed record OpenCodeTaskTruthTaskDetailFact(
    int Index,
    string? SourceMessageToken,
    string? ToolCallToken,
    string ToolKind,
    string Status,
    bool IsExpanded,
    bool CanOpenChildSession,
    string? ChildSessionToken,
    string TerminalReason);

internal sealed record OpenCodeTaskTruthJoinRow(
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

internal sealed record OpenCodeTaskTruthMetadataTransitionFact(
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

internal sealed record OpenCodeTaskTruthUpstreamTaskMetadataTrace(
    string SchemaMarker,
    bool Enabled,
    int Limit,
    int DroppedEventCount,
    bool Overflow,
    IReadOnlyList<OpenCodeTaskTruthUpstreamTaskMetadataTraceEvent> Events);

internal sealed record OpenCodeTaskTruthUpstreamTaskMetadataTraceEvent(
    int Index,
    long Sequence,
    double RelativeMs,
    string Action,
    string? EventSource,
    string? ToolCallToken,
    string? SessionToken,
    string? ParentSessionToken,
    string? SourceMessageToken,
    string? ChildSessionToken,
    bool? HasTaskMetadataChildSession,
    bool? ChildSessionOriginPresent,
    bool? ChildSessionReused,
    bool? OriginParentSessionPresent,
    bool? OriginSourceMessagePresent,
    bool? OriginToolCallPresent,
    bool? OriginChildSessionPresent,
    bool? UpdateMatched,
    int? RegisteredToolCallCount,
    bool? StateMetadataChildSessionPresent,
    bool? TopLevelProviderMetadataPresent,
    string TerminalReason);

internal static class OpenCodeTaskTruthDiagnosticSnapshotBuilder
{
    private const string SchemaVersion = "opencode-avalonia.task-truth.v1";

    internal static OpenCodeTaskTruthDiagnosticSnapshot Build(
        IOpenCodeSession session,
        IReadOnlyList<OpenCodeChildTaskLifecycle> childTaskLifecycles,
        IReadOnlyList<OpenCodeSessionBoundTask> publishedSessionBoundTasks,
        OpenCodeTaskTruthViewProjectionFacts viewProjection,
        OpenCodeTaskTruthDiagnosticCaptureContext context,
        long controlSyncSequence,
        OpenCodeRuntimeUpstreamTaskMetadataTraceSnapshot? upstreamTaskMetadataTrace = null)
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
        var runtimeAvailable = session is OpenCodeRuntimeSession;
        var transitionLog = BuildTransitionLog(session, tokens, boundedHistoryLimit);
        var activeChipCount = viewProjection.ActiveChips.Count;
        var transcriptTaskDetailCount = viewProjection.TranscriptTaskDetails.Count;
        var limitations = new List<string>
        {
            "capture-current-state-only; no /children refresh is triggered by task-truth diagnostics",
            "task metadata transition log is bounded and redacted; it records metadata presence/timing but not prompts, paths, raw payloads, or tool input/output",
            "upstream task metadata trace is bounded and redacted; it records sidecar timing tokens/booleans only when stream diagnostics are enabled",
        };
        var upstreamTrace = BuildUpstreamTaskMetadataTrace(
            upstreamTaskMetadataTrace ?? OpenCodeRuntimeUpstreamTaskMetadataTraceSnapshot.Unavailable("not-captured"),
            tokens,
            boundedHistoryLimit,
            limitations);

        taskToolParts = LimitRows(
            taskToolParts,
            boundedHistoryLimit,
            static row => !IsAcceptedTerminalReason(row.TerminalReason),
            nameof(OpenCodeTaskTruthRuntimeSourceFacts.TaskToolParts),
            limitations);
        toolActivities = LimitRows(
            toolActivities,
            boundedHistoryLimit,
            static row => !IsAcceptedTerminalReason(row.TerminalReason),
            nameof(OpenCodeTaskTruthRuntimeSourceFacts.ToolActivities),
            limitations);
        capabilityChildren = LimitRows(
            capabilityChildren,
            boundedHistoryLimit,
            static row => !IsAcceptedTerminalReason(row.TerminalReason),
            nameof(OpenCodeTaskTruthRuntimeSourceFacts.CapabilityChildSessions),
            limitations);
        lifecycleCandidates = LimitRows(
            lifecycleCandidates,
            boundedHistoryLimit,
            static row => !row.Accepted,
            nameof(OpenCodeTaskTruthRuntimeLifecycleFacts.LifecycleCandidates),
            limitations);
        normalizationGroups = LimitRows(
            normalizationGroups,
            boundedHistoryLimit,
            static row => !row.Accepted,
            nameof(OpenCodeTaskTruthControlProjectionFacts.NormalizationGroups),
            limitations);
        lifecycleGroups = LimitRows(
            lifecycleGroups,
            boundedHistoryLimit,
            static row => !row.Accepted,
            nameof(OpenCodeTaskTruthRuntimeLifecycleFacts.CandidateGroups),
            limitations);
        projectionDecisions = LimitRows(
            projectionDecisions,
            boundedHistoryLimit,
            static row => !row.Accepted,
            nameof(OpenCodeTaskTruthControlProjectionFacts.ProjectSessionBoundTaskDecisions),
            limitations);
        published = LimitRows(
            published,
            boundedHistoryLimit,
            static row => !IsAcceptedTerminalReason(row.TerminalReason),
            nameof(OpenCodeTaskTruthControlProjectionFacts.PublishedSessionBoundTasks),
            limitations);
        viewProjection = new OpenCodeTaskTruthViewProjectionFacts(
            LimitRows(
                viewProjection.ActiveChips,
                boundedHistoryLimit,
                static row => !IsAcceptedTerminalReason(row.TerminalReason),
                nameof(OpenCodeTaskTruthViewProjectionFacts.ActiveChips),
                limitations),
            LimitRows(
                viewProjection.TranscriptTaskDetails,
                boundedHistoryLimit,
                static row => !IsAcceptedTerminalReason(row.TerminalReason),
                nameof(OpenCodeTaskTruthViewProjectionFacts.TranscriptTaskDetails),
                limitations));
        joinMatrix = LimitRows(
            joinMatrix,
            boundedHistoryLimit,
            static row => !string.Equals(row.FirstDropLayer, "none", StringComparison.Ordinal),
            nameof(OpenCodeTaskTruthDiagnosticSnapshot.JoinMatrix),
            limitations);
        transitionLog = LimitRows(
            transitionLog,
            boundedHistoryLimit,
            static row => !row.AuthoritativeChildSessionPresent,
            nameof(OpenCodeTaskTruthDiagnosticSnapshot.TransitionLog),
            limitations);

        if (!runtimeAvailable)
        {
            limitations.Add("runtime sidecar provenance unavailable because active session is not OpenCodeRuntimeSession");
        }
        else
        {
            limitations.Add("sidecar provenance is limited to runtime-session presence; detailed provenance remains available only in retained diagnostic-window summaries");
        }

        return new OpenCodeTaskTruthDiagnosticSnapshot(
            new OpenCodeTaskTruthDiagnosticEnvelope(
                SchemaVersion,
                tokens.Get("capture", Guid.NewGuid().ToString("N"))!,
                DateTimeOffset.UtcNow,
                NormalizeTrigger(context.Trigger),
                string.IsNullOrWhiteSpace(context.Surface) ? "debug-host.task-truth" : context.Surface.Trim(),
                new OpenCodeTaskTruthRedaction(false, false, false, false, "pass-scoped-opaque-tokens", false),
                boundedHistoryLimit,
                new OpenCodeTaskTruthWatermarks(
                    controlSyncSequence,
                    controlSyncSequence,
                    messages.Count,
                    session.ToolActivities.Count,
                    session.Capabilities.ChildSessions.Count,
                    childTaskLifecycles.Count,
                    publishedSessionBoundTasks.Count,
                    activeChipCount,
                    transcriptTaskDetailCount),
                new OpenCodeTaskTruthRuntimeProvenance(
                    runtimeAvailable,
                    runtimeAvailable ? "OpenCodeRuntimeSession" : "non-runtime-session",
                    runtimeAvailable ? "limited" : "unavailable",
                    runtimeAvailable
                        ? "Task-truth export does not serialize general diagnostic windows or raw runtime snapshots."
                        : "No runtime adapter provenance exists for non-runtime or test sessions.")),
            new OpenCodeTaskTruthHostSessionContext(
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
            new OpenCodeTaskTruthRuntimeSourceFacts(taskToolParts, toolActivities, capabilityChildren),
            new OpenCodeTaskTruthRuntimeLifecycleFacts(lifecycleCandidates, lifecycleGroups),
            new OpenCodeTaskTruthControlProjectionFacts(projectionDecisions, normalizationGroups, published),
            viewProjection,
            joinMatrix,
            transitionLog,
            upstreamTrace,
            limitations);
    }

    private static OpenCodeTaskTruthUpstreamTaskMetadataTrace BuildUpstreamTaskMetadataTrace(
        OpenCodeRuntimeUpstreamTaskMetadataTraceSnapshot trace,
        OpenCodeTaskTruthDiagnosticTokenMap tokens,
        int historyLimit,
        ICollection<string> limitations)
    {
        var events = trace.Events.Select((entry, index) => new OpenCodeTaskTruthUpstreamTaskMetadataTraceEvent(
            index,
            entry.Sequence,
            entry.RelativeMs,
            NormalizeDiagnosticLabel(entry.Action) ?? "unknown",
            NormalizeDiagnosticLabel(entry.EventSource),
            tokens.Get("upstreamToolCall", entry.ToolCallToken),
            tokens.Get("upstreamSession", entry.SessionToken),
            tokens.Get("upstreamSession", entry.ParentSessionToken),
            tokens.Get("upstreamMessage", entry.SourceMessageToken),
            tokens.Get("upstreamChildSession", entry.ChildSessionToken),
            entry.HasTaskMetadataChildSession,
            entry.ChildSessionOriginPresent,
            entry.ChildSessionReused,
            entry.OriginParentSessionPresent,
            entry.OriginSourceMessagePresent,
            entry.OriginToolCallPresent,
            entry.OriginChildSessionPresent,
            entry.UpdateMatched,
            entry.RegisteredToolCallCount,
            entry.StateMetadataChildSessionPresent,
            entry.TopLevelProviderMetadataPresent,
            ClassifyUpstreamTaskMetadataTrace(entry))).ToArray();

        events = LimitRows(
            events,
            historyLimit,
            static row => IsUpstreamTaskMetadataProofAction(row.Action),
            nameof(OpenCodeTaskTruthDiagnosticSnapshot.UpstreamTaskMetadataTrace),
            limitations).ToArray();

        if (!trace.Enabled)
        {
            limitations.Add($"upstream task metadata trace unavailable: {NormalizeDiagnosticLabel(trace.SchemaMarker) ?? "unknown"}");
        }

        if (trace.Overflow || trace.DroppedEventCount > 0)
        {
            limitations.Add("upstream task metadata trace overflowed before task-truth capture; decisive events may have been dropped");
        }

        return new OpenCodeTaskTruthUpstreamTaskMetadataTrace(
            NormalizeDiagnosticLabel(trace.SchemaMarker) ?? "unknown",
            trace.Enabled,
            trace.Limit,
            trace.DroppedEventCount,
            trace.Overflow,
            events);
    }

    private static string ClassifyUpstreamTaskMetadataTrace(OpenCodeRuntimeUpstreamTaskMetadataTraceEvent entry)
    {
        return entry.Action switch
        {
            "processor.tool-call.registered-before-execute" => "upstream.processor-tool-call-registered-before-execute",
            "task.child-session.created-or-reused" when entry.ChildSessionOriginPresent == true => "upstream.task-child-session-origin-persisted",
            "task.child-session.created-or-reused" => "upstream.task-child-session-origin-missing",
            "processor.updateToolCall.miss" => "upstream.processor-updateToolCall-miss",
            "task.metadata.update.no-registered-toolcall" => "upstream.task-metadata-update-no-registered-toolcall",
            "processor.ensureToolCall.created" => "upstream.processor-ensureToolCall-created",
            "processor.tool-call.running-update" when entry.StateMetadataChildSessionPresent == false && entry.TopLevelProviderMetadataPresent == true => "upstream.provider-only-running-update",
            "processor.tool-call.running-update" => "upstream.tool-call-running-update",
            "task.metadata.publish.attempted" => "upstream.task-metadata-publish-attempted",
            "task.metadata.publish.completed" => "upstream.task-metadata-publish-completed",
            "task.metadata.update.applied" => "upstream.task-metadata-update-applied",
            "processor.updateToolCall.success" => "upstream.processor-updateToolCall-success",
            "processor.ensureToolCall.existing" => "upstream.processor-ensureToolCall-existing",
            _ => "upstream.unknown",
        };
    }

    private static bool IsUpstreamTaskMetadataProofAction(string? action)
    {
        return action is "processor.updateToolCall.miss"
            or "task.metadata.update.no-registered-toolcall"
            or "processor.tool-call.registered-before-execute"
            or "task.child-session.created-or-reused"
            or "processor.ensureToolCall.created"
            or "processor.ensureToolCall.existing"
            or "processor.tool-call.running-update"
            or "task.metadata.publish.attempted"
            or "task.metadata.publish.completed"
            or "task.metadata.update.applied"
            or "processor.updateToolCall.success";
    }

    private static string? NormalizeDiagnosticLabel(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= 96 ? trimmed : trimmed[..96];
    }

    private static IReadOnlyList<OpenCodeTaskTruthMetadataTransitionFact> BuildTransitionLog(
        IOpenCodeSession session,
        OpenCodeTaskTruthDiagnosticTokenMap tokens,
        int historyLimit)
    {
        if (session is not OpenCodeRuntimeSession runtime)
        {
            return Array.Empty<OpenCodeTaskTruthMetadataTransitionFact>();
        }

        return runtime.ExportTaskMetadataTransitions(historyLimit)
            .Select((transition, index) => new OpenCodeTaskTruthMetadataTransitionFact(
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

    private static IReadOnlyList<OpenCodeTaskTruthToolPartFact> BuildTaskToolParts(IReadOnlyList<OpenCodeMessage> messages, OpenCodeTaskTruthDiagnosticTokenMap tokens)
    {
        var rows = new List<OpenCodeTaskTruthToolPartFact>();
        for (var messageIndex = 0; messageIndex < messages.Count; messageIndex++)
        {
            var message = messages[messageIndex];
            for (var partIndex = 0; partIndex < message.Parts.Count; partIndex++)
            {
                if (message.Parts[partIndex] is not OpenCodeToolMessagePart toolPart)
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
                rows.Add(new OpenCodeTaskTruthToolPartFact(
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

    private static IReadOnlyList<OpenCodeTaskTruthToolActivityFact> BuildToolActivities(IReadOnlyList<OpenCodeToolActivity> activities, OpenCodeTaskTruthDiagnosticTokenMap tokens)
    {
        return activities.Select((activity, index) =>
        {
            var hasCallId = !string.IsNullOrWhiteSpace(activity.CallId);
            var isActive = IsActive(activity.Status);
            var terminal = isActive
                ? hasCallId ? "chip.fallback-no-source-message" : "chip.fallback-status-only"
                : "chip.transcript-tool-not-active";
            return new OpenCodeTaskTruthToolActivityFact(
                index,
                tokens.Get("toolCall", activity.CallId),
                ClassifyToolName(activity.ToolName),
                activity.Status.ToString(),
                hasCallId,
                isActive,
                terminal);
        }).ToArray();
    }

    private static IReadOnlyList<OpenCodeTaskTruthCapabilityChildFact> BuildCapabilityChildren(IReadOnlyList<OpenCodeSessionReference> children, OpenCodeTaskTruthDiagnosticTokenMap tokens)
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
            return new OpenCodeTaskTruthCapabilityChildFact(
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

    private static IReadOnlyList<OpenCodeTaskTruthLifecycleCandidate> BuildLifecycleCandidates(IReadOnlyList<OpenCodeChildTaskLifecycle> lifecycles, OpenCodeTaskTruthDiagnosticTokenMap tokens)
    {
        return lifecycles.Select((lifecycle, index) =>
        {
            var taskKey = CreateTaskKeyToken(tokens, lifecycle.ParentSessionId, lifecycle.SourceMessageId, lifecycle.ToolCallId);
            var reason = string.IsNullOrWhiteSpace(lifecycle.ChildSession.SessionId) ? "raw.child-reference-missing-id"
                : string.IsNullOrWhiteSpace(lifecycle.ParentSessionId) ? "lifecycle.expected-parent-mismatch"
                : string.IsNullOrWhiteSpace(lifecycle.SourceMessageId) ? "lifecycle.no-task-tool"
                : string.IsNullOrWhiteSpace(lifecycle.ToolCallId) ? "raw.tool-missing-call-id"
                : !string.IsNullOrWhiteSpace(lifecycle.ChildSession.SourceMessageId) || !string.IsNullOrWhiteSpace(lifecycle.ChildSession.SourceToolCallId)
                    ? "lifecycle.accepted-explicit"
                    : "lifecycle.accepted-inferred";
            var accepted = reason.StartsWith("lifecycle.accepted", StringComparison.Ordinal);
            return new OpenCodeTaskTruthLifecycleCandidate(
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

    private static IReadOnlyList<OpenCodeTaskTruthProjectionDecision> BuildProjectionDecisions(IOpenCodeSession session, IReadOnlyList<OpenCodeChildTaskLifecycle> lifecycles, OpenCodeTaskTruthDiagnosticTokenMap tokens)
    {
        var toolPartsByKey = new Dictionary<string, OpenCodeToolMessagePart>(StringComparer.Ordinal);
        foreach (var message in session.Messages)
        {
            if (string.IsNullOrWhiteSpace(message.Id))
            {
                continue;
            }

            foreach (var toolPart in message.Parts.OfType<OpenCodeToolMessagePart>())
            {
                if (ClassifyToolName(toolPart.ToolName) == "task" && !string.IsNullOrWhiteSpace(toolPart.CallId))
                {
                    toolPartsByKey[$"{message.Id.Trim()}\u001f{toolPart.CallId.Trim()}"] = toolPart;
                }
            }
        }

        return lifecycles.Select((lifecycle, index) =>
        {
            var reason = GetProjectionTerminalReason(session.SessionId, lifecycle, toolPartsByKey);
            return new OpenCodeTaskTruthProjectionDecision(
                index,
                CreateTaskKeyToken(tokens, lifecycle.ParentSessionId, lifecycle.SourceMessageId, lifecycle.ToolCallId),
                tokens.Get("session", lifecycle.ParentSessionId),
                tokens.Get("message", lifecycle.SourceMessageId),
                tokens.Get("toolCall", lifecycle.ToolCallId),
                tokens.Get("childSession", lifecycle.ChildSession.SessionId),
                lifecycle.Status.ToString(),
                string.Equals(reason, "control.published", StringComparison.Ordinal),
                reason);
        }).ToArray();
    }

    private static string GetProjectionTerminalReason(string? activeSessionId, OpenCodeChildTaskLifecycle lifecycle, IReadOnlyDictionary<string, OpenCodeToolMessagePart> toolPartsByKey)
    {
        if (string.IsNullOrWhiteSpace(activeSessionId))
        {
            return "control.no-active-session-id";
        }

        if (string.IsNullOrWhiteSpace(lifecycle.ParentSessionId)
            || !string.Equals(lifecycle.ParentSessionId.Trim(), activeSessionId.Trim(), StringComparison.Ordinal))
        {
            return "control.lifecycle-parent-not-active";
        }

        if (string.IsNullOrWhiteSpace(lifecycle.SourceMessageId) || string.IsNullOrWhiteSpace(lifecycle.ToolCallId))
        {
            return "control.transcript-tool-not-found";
        }

        if (string.IsNullOrWhiteSpace(lifecycle.ChildSession.SessionId) || string.IsNullOrWhiteSpace(lifecycle.ChildSession.ParentSessionId))
        {
            return "control.invalid-session-bound-task";
        }

        if (!string.Equals(lifecycle.ChildSession.ParentSessionId.Trim(), lifecycle.ParentSessionId.Trim(), StringComparison.Ordinal)
            || (!string.IsNullOrWhiteSpace(lifecycle.ChildSession.SourceMessageId)
                && !string.Equals(lifecycle.ChildSession.SourceMessageId.Trim(), lifecycle.SourceMessageId.Trim(), StringComparison.Ordinal))
            || (!string.IsNullOrWhiteSpace(lifecycle.ChildSession.SourceToolCallId)
                && !string.Equals(lifecycle.ChildSession.SourceToolCallId.Trim(), lifecycle.ToolCallId.Trim(), StringComparison.Ordinal)))
        {
            return "control.child-parent-source-mismatch";
        }

        if (!toolPartsByKey.TryGetValue($"{lifecycle.SourceMessageId.Trim()}\u001f{lifecycle.ToolCallId.Trim()}", out var toolPart))
        {
            return "control.transcript-tool-not-found";
        }

        return toolPart.Status == lifecycle.Status ? "control.published" : "control.status-mismatch";
    }

    private static IReadOnlyList<OpenCodeTaskTruthCandidateGroup> BuildLifecycleGroups(IReadOnlyList<OpenCodeTaskTruthLifecycleCandidate> candidates)
    {
        return candidates
            .GroupBy(static candidate => candidate.TaskKeyToken ?? "orphan:lifecycle", StringComparer.Ordinal)
            .Select(static group => new OpenCodeTaskTruthCandidateGroup(
                "lifecycle.task-key",
                group.Key,
                group.Count(),
                group.All(candidate => candidate.Accepted),
                group.All(candidate => candidate.Accepted) ? "lifecycle.accepted-explicit" : group.First(candidate => !candidate.Accepted).TerminalReason))
            .ToArray();
    }

    private static IReadOnlyList<OpenCodeTaskTruthCandidateGroup> BuildNormalizationGroups(IReadOnlyList<OpenCodeTaskTruthProjectionDecision> projected)
    {
        return projected
            .GroupBy(static decision => decision.TaskKeyToken ?? "orphan:projection", StringComparer.Ordinal)
            .Select(static group =>
            {
                var childCount = group.Select(static decision => decision.ChildSessionToken).Distinct(StringComparer.Ordinal).Count();
                var accepted = childCount == 1;
                return new OpenCodeTaskTruthCandidateGroup(
                    "control.normalization.task-key",
                    group.Key,
                    group.Count(),
                    accepted,
                    accepted ? "control.published" : "control.normalized-ambiguous-child");
            })
            .ToArray();
    }

    private static IReadOnlyList<OpenCodeTaskTruthPublishedTaskFact> BuildPublishedTasks(IReadOnlyList<OpenCodeSessionBoundTask> tasks, OpenCodeTaskTruthDiagnosticTokenMap tokens)
    {
        return tasks.Select((task, index) => new OpenCodeTaskTruthPublishedTaskFact(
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

    private static IReadOnlyList<OpenCodeTaskTruthJoinRow> BuildJoinMatrix(
        IReadOnlyList<OpenCodeTaskTruthToolPartFact> taskToolParts,
        IReadOnlyList<OpenCodeTaskTruthToolActivityFact> toolActivities,
        IReadOnlyList<OpenCodeTaskTruthCapabilityChildFact> capabilityChildren,
        IReadOnlyList<OpenCodeTaskTruthLifecycleCandidate> lifecycleCandidates,
        IReadOnlyList<OpenCodeTaskTruthProjectionDecision> projectionDecisions,
        IReadOnlyList<OpenCodeTaskTruthCandidateGroup> normalizationGroups,
        IReadOnlyList<OpenCodeTaskTruthPublishedTaskFact> published,
        OpenCodeTaskTruthViewProjectionFacts view)
    {
        var keys = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var row in taskToolParts.Where(static row => row.MessageToken is not null && row.ToolCallToken is not null))
        {
            keys.Add($"task\u001f{row.MessageToken}\u001f{row.ToolCallToken}");
        }

        foreach (var row in capabilityChildren.Where(static row => row.SourceMessageToken is not null && row.SourceToolCallToken is not null))
        {
            keys.Add($"task\u001f{row.SourceMessageToken}\u001f{row.SourceToolCallToken}");
        }

        foreach (var row in lifecycleCandidates.Where(static row => row.SourceMessageToken is not null && row.SourceToolCallToken is not null))
        {
            keys.Add($"task\u001f{row.SourceMessageToken}\u001f{row.SourceToolCallToken}");
        }

        foreach (var row in view.TranscriptTaskDetails.Where(static row => row.SourceMessageToken is not null && row.ToolCallToken is not null))
        {
            keys.Add($"task\u001f{row.SourceMessageToken}\u001f{row.ToolCallToken}");
        }

        var rows = new List<OpenCodeTaskTruthJoinRow>();
        foreach (var key in keys)
        {
            var parts = key.Split('\u001f');
            var messageToken = parts[1];
            var toolCallToken = parts[2];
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
            rows.Add(new OpenCodeTaskTruthJoinRow(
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
            rows.Add(new OpenCodeTaskTruthJoinRow(rows.Count, "orphan-capability-child", null, child.ParentSessionToken, child.SourceMessageToken, child.SourceToolCallToken, child.ChildSessionToken, false, false, true, false, false, false, false, false, false, false, "capability", [child.TerminalReason]));
        }

        foreach (var activity in toolActivities.Where(row => row.IsActive && !view.ActiveChips.Any(chip => chip.ToolCallToken == row.ToolCallToken && chip.Origin == "transcript-tool")))
        {
            rows.Add(new OpenCodeTaskTruthJoinRow(rows.Count, "orphan-tool-activity", null, null, null, activity.ToolCallToken, null, false, true, false, false, false, false, view.ActiveChips.Any(chip => chip.ToolCallToken == activity.ToolCallToken), false, false, false, "chip", [activity.TerminalReason]));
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

        return string.Equals(toolName.Trim(), "task", StringComparison.OrdinalIgnoreCase) ? "task" : "non-task";
    }

    internal static string NormalizeToolStatusText(string? statusText)
    {
        return statusText?.Trim() switch
        {
            "Pending" => nameof(OpenCodeToolStatus.Pending),
            "Running" => nameof(OpenCodeToolStatus.Running),
            "Completed" => nameof(OpenCodeToolStatus.Completed),
            "Error" => nameof(OpenCodeToolStatus.Error),
            _ => "unknown",
        };
    }

    private static bool IsActive(OpenCodeToolStatus status)
    {
        return status is OpenCodeToolStatus.Pending or OpenCodeToolStatus.Running;
    }

    private static string? CreateTaskKeyToken(OpenCodeTaskTruthDiagnosticTokenMap tokens, string? parentSessionId, string? sourceMessageId, string? sourceToolCallId)
    {
        return string.IsNullOrWhiteSpace(parentSessionId) || string.IsNullOrWhiteSpace(sourceMessageId) || string.IsNullOrWhiteSpace(sourceToolCallId)
            ? null
            : tokens.Get("taskKey", $"{parentSessionId.Trim()}\u001f{sourceMessageId.Trim()}\u001f{sourceToolCallId.Trim()}");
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
