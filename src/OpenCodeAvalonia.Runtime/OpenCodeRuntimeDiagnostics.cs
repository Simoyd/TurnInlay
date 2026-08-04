using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

internal sealed record OpenCodeRuntimeDiagnosticSnapshot(
    string SessionId,
    OpenCodeSessionState State,
    string StatusText,
    DateTimeOffset CapturedAtUtc,
    IReadOnlyList<OpenCodeRuntimeDiagnosticEvent> Events,
    IReadOnlyList<OpenCodeRuntimeDiagnosticRefresh> Refreshes);

internal sealed record OpenCodeRuntimeChildMessageDiagnostic(
    int ChildIndex,
    bool ExactLiveOrigin,
    bool FreshForegroundInvocation,
    bool OriginAgentPresent,
    bool? OriginBackground,
    OpenCodeTaskInputClassification InputClassification,
    string TaskIdInputShape,
    bool ActiveAtCapture,
    int MessageCount,
    int PartCount,
    IReadOnlyList<OpenCodeRuntimeChildToolPartDiagnostic> ToolParts);

internal sealed record OpenCodeRuntimeChildToolPartDiagnostic(
    string ToolName,
    string Status,
    bool TitlePresent,
    bool HasPartId,
    bool HasMessageId,
    bool HasCallId,
    bool HasSessionId);

internal sealed record OpenCodeRuntimePermissionDebugProjection(
    int RecentRelevantEventCount,
    string? LastRelevantEventType,
    string? LastRelevantEventAction,
    bool ChildOperatorEventObserved,
    bool ChildOperatorRepairQueued,
    bool SameDirectoryGlobalHubCandidateObserved,
    bool PermissionRouteObserved,
    bool? PermissionRouteContainedTarget,
    int? PermissionRouteTargetPresenceCount,
    int? PermissionRouteRequestCount,
    int? RoutedSelectedRequestCount,
    bool? RoutedSelectedContainedTarget,
    string? LatestPermissionRouteApplyStatus,
    int? TargetSessionRequestCount,
    IReadOnlyList<OpenCodeRuntimePermissionDebugIdCount> TargetSessionRequestIdCounts,
    IReadOnlyList<OpenCodeRuntimePermissionDebugIdCount> DuplicateRequestIdCounts,
    IReadOnlyList<OpenCodeRuntimePermissionDebugIdCount> DuplicateSessionIdCounts,
    OpenCodeRuntimePermissionDebugSafeTaskProjection TargetSafeTask,
    OpenCodeRuntimePermissionDebugChildOperatorRepairProjection ChildOperatorRepair,
    IReadOnlyList<OpenCodeRuntimePermissionDebugRefreshProjection> RecentRefreshes);

internal sealed record OpenCodeRuntimePermissionDebugIdCount(string Id, int Count);

internal sealed record OpenCodeRuntimePermissionDebugSafeTaskProjection(
    string? TargetSessionId,
    int CandidateCount,
    int SafeCandidateCount,
    int SelectedSafeTaskCount,
    IReadOnlyList<OpenCodeRuntimePermissionDebugIdCount> RejectionReasonCounts);

internal sealed record OpenCodeRuntimePermissionDebugChildOperatorRepairProjection(
    string State,
    string? LatestSource,
    string? LatestRoutePlan,
    string? LatestSelectedRoutes,
    string? LatestStatus,
    bool LatestSelectedRoutesIncludedChildren,
    int LatestCoalescedCount);

internal sealed record OpenCodeRuntimePermissionDebugRefreshProjection(
    string Source,
    string RoutePlan,
    string SelectedRoutes,
    string Status,
    double? DurationMs,
    int? PermissionRouteItemCount);

internal sealed record OpenCodeRuntimePermissionRouteDiagnostic(
    long RefreshSequence,
    DateTimeOffset CapturedAtUtc,
    string Source,
    string RoutePlan,
    string SelectedRoutes,
    string ApplyStatus,
    IReadOnlyList<string> RequestIds,
    IReadOnlyList<string> RequestSessionIds,
    IReadOnlyList<string> RoutedSelectedRequestIds,
    IReadOnlyList<string> RoutedSelectedSessionIds,
    IReadOnlyList<OpenCodeRuntimePermissionRouteTarget> RequestTargets,
    IReadOnlyList<OpenCodeRuntimePermissionRouteTarget> RoutedSelectedTargets);

internal sealed record OpenCodeRuntimePermissionRouteTarget(string RequestId, string SessionId);

internal sealed record OpenCodeRuntimeDiagnosticSidecarProvenance(
    string ArtifactKind,
    string CurrentRuntimeIdentifier,
    string ExpectedForkSourceCommit,
    bool StampSourceMatched,
    bool ExecutableHashMatched,
    string DiagnosticSchemaMarker,
    bool DiagnosticEnabled,
    string VersionLabel,
    string? LaunchLabel)
{
    public static OpenCodeRuntimeDiagnosticSidecarProvenance Unknown(string expectedForkSourceCommit, string diagnosticSchemaMarker, bool diagnosticEnabled) =>
        new(
            "unknown",
            OpenCodeRuntimeSidecarResolver.CurrentRuntimeIdentifierLabel,
            expectedForkSourceCommit,
            StampSourceMatched: false,
            ExecutableHashMatched: false,
            diagnosticSchemaMarker,
            diagnosticEnabled,
            "unknown",
            null);
}

internal sealed record OpenCodeRuntimeDiagnosticRouteSummary(
    string Label,
    string Status,
    double DurationMs,
    int? ItemCount,
    long? ContentLength);

internal sealed record OpenCodeRuntimeDiagnosticEvent(
    long Sequence,
    DateTimeOffset TimestampUtc,
    string Kind,
    string? EventType,
    bool? SessionMatched,
    string Action,
    string? MessageId,
    string? PartId,
    string? QueuedRefreshKind,
    string? RawPayload,
    int? DeltaLength = null,
    bool? DeltaApplied = null,
    string? DeltaRejectReason = null,
    int? PendingStreamingCharactersBefore = null,
    int? PendingStreamingCharactersAfter = null,
    bool? TranscriptNotifyEmitted = null,
    double? MillisecondsSincePreviousStreamingDeltaNotification = null,
    string? ReceiveState = null,
    string? RouteMode = null,
    string? SessionIdSource = null,
    bool? PropertiesSessionUpperFieldPresent = null,
    bool? PropertiesSessionLowerFieldPresent = null,
    bool? ActiveSubscriptionMatched = null,
    bool? DirectoryHeaderPresent = null,
    bool? DirectoryMatched = null,
    int? PromptPartCount = null,
    int? PromptAttachmentCount = null,
    bool? PromptModelPresent = null,
    bool? PromptVariantPresent = null,
    bool? PromptAgentPresent = null,
    int? PromptResponseStatus = null,
    double? PromptDurationMs = null,
    bool? QueuedRefresh = null,
    double? ReceiveToApplyMs = null,
    double? StateLockWaitMs = null,
    double? StateLockDurationMs = null,
    double? ApplyToNotifyMs = null,
    bool? ActiveRefreshOverlap = null,
    long? GlobalEventLogicalByteCount = null,
    long? GlobalEventPhysicalLineByteCount = null,
    string? GlobalEventType = null,
    string? GlobalEventAcquisitionMode = null,
    string? GlobalEventOutcome = null,
    string? GlobalEventTerminalClassification = null);

internal sealed record OpenCodeRuntimeGlobalHubDiagnosticFact(
    long? LogicalByteCount,
    long? PhysicalLineByteCount,
    string EventType,
    string AcquisitionMode,
    string Outcome,
    string? TerminalClassification);

internal sealed record OpenCodeRuntimeTaskMetadataTransition(
    long Sequence,
    DateTimeOffset TimestampUtc,
    string Source,
    string Action,
    string? MessageId,
    string? PartId,
    string? ToolCallId,
    string? Status,
    bool IsTaskTool,
    bool StateMetadataPresent,
    bool TopLevelMetadataPresent,
    bool StateMetadataChildSessionPresent,
    bool TopLevelMetadataChildSessionPresent,
    bool AuthoritativeChildSessionPresent,
    string? ChildSessionId,
    string? ParentSessionId,
    string TerminalReason);

internal sealed record OpenCodeRuntimeDiagnosticRefresh(
    long Sequence,
    DateTimeOffset TimestampUtc,
    string Phase,
    string RequestedKind,
    int MessagesBefore,
    int MessagesAfter,
    string? Error);
