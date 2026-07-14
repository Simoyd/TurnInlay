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

internal sealed record OpenCodeRuntimeDiagnosticTraceSnapshot(
    DateTimeOffset CapturedAtUtc,
    int RetentionLimit,
    int EventLimitPerWindow,
    int DroppedWindowCount,
    OpenCodeRuntimeDiagnosticTraceWindow? Current,
    IReadOnlyList<OpenCodeRuntimeDiagnosticTraceWindow> Completed);

internal sealed record OpenCodeRuntimeDiagnosticTraceWindow(
    string SchemaVersion,
    string WindowId,
    long Sequence,
    string RuntimeInstanceId,
    string? SessionId,
    string Status,
    string Trigger,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    DateTimeOffset? SettledAtUtc,
    double? DurationMs,
    double? SettledAfterMs,
    int DroppedEventCount,
    int DroppedRefreshSummaryCount,
    int DroppedWindowCountBeforeCapture,
    OpenCodeRuntimeDiagnosticTraceCounters Counters,
    OpenCodeRuntimeDiagnosticTraceClassifications Classifications,
    OpenCodeRuntimeDiagnosticTextGrowthSummary TextGrowth,
    OpenCodeRuntimeDiagnosticStreamingDeltaSummary StreamingDeltas,
    OpenCodeRuntimeDiagnosticRefreshInterferenceSummary RefreshInterference,
    OpenCodeRuntimeDiagnosticSseReceiveSummary SseReceive,
    OpenCodeRuntimeDiagnosticSidecarProvenance SidecarProvenance,
    OpenCodeRuntimeDiagnosticUpstreamChain UpstreamChain,
    OpenCodeRuntimeDiagnosticProtocolProbe ProtocolProbe,
    OpenCodeRuntimeDiagnosticRouteCorrelation RouteCorrelation,
    OpenCodeRuntimeDiagnosticEventLossTree EventLossTree,
    IReadOnlyList<OpenCodeRuntimeDiagnosticRefreshSummary> RefreshSummaries,
    IReadOnlyList<OpenCodeRuntimeDiagnosticTraceEvent> Events);

internal sealed record OpenCodeRuntimeDiagnosticTraceClassifications(
    string OutputSource,
    string DeltaReceiveState,
    string Limiter);

internal sealed record OpenCodeRuntimeDiagnosticTraceCounters(
    int PromptPostStarts,
    int PromptPostCompletes,
    int PromptPostFailures,
    int SseEventsReceived,
    int SseEventsMatched,
    int SseEventsIgnored,
    int StreamingDeltasApplied,
    int StreamingDeltasRejected,
    int TranscriptNotificationsEmitted,
    int RefreshesQueued,
    int RefreshesStarted,
    int RefreshesCompleted,
    int RefreshesFailed,
    int StateChanges);

internal sealed record OpenCodeRuntimeDiagnosticTextGrowthSummary(
    bool AssistantAnswerTextGrew,
    int FirstAssistantAnswerGrowthAfterSubmitMs,
    int MaxNoGrowthIntervalWhileRunningMs,
    int AssistantAnswerLength,
    int AssistantAnswerGrowthTotal,
    int ReasoningGrowthTotal,
    IReadOnlyList<int> AssistantAnswerChunkSizes,
    int DroppedAssistantAnswerChunkSizeCount,
    string LastGrowthSource,
    long? LastGrowthRefreshSequence,
    long? LastGrowthSseSequence,
    bool AppliedDeltaVisibleGrowth,
    bool AppliedSnapshotSseVisibleGrowth,
    bool LoadedSnapshotGrowth,
    bool PostMergeGrowth,
    bool LiveSseGrowth);

internal sealed record OpenCodeRuntimeDiagnosticStreamingDeltaSummary(
    int AppliedCount,
    int RejectedCount,
    int NotifyEmittedCount,
    int NotifySuppressedCount,
    int ActiveRefreshOverlapCount,
    int DeltaLengthTotal,
    int MinDeltaLength,
    int MaxDeltaLength,
    double? AverageDeltaLength,
    double? MaxReceiveToApplyMs,
    double? AverageReceiveToApplyMs,
    double? MaxStateLockWaitMs,
    double? AverageStateLockWaitMs,
    double? MaxStateLockDurationMs,
    double? AverageStateLockDurationMs,
    double? MaxApplyToNotifyMs,
    double? AverageApplyToNotifyMs,
    double? MaxInterAppliedDeltaGapMs,
    double? AverageInterAppliedDeltaGapMs);

internal sealed record OpenCodeRuntimeDiagnosticRefreshInterferenceSummary(
    int RefreshCount,
    int LiveRevisionOverlapCount,
    int PendingLiveStateBeforeMergeCount,
    int PendingLiveStateAfterMergeCount,
    int LiveTextPreservedCount,
    int PendingLiveStateCaughtUpCount,
    int SnapshotReplacedLiveCount,
    int MaxPendingLiveMessageCountBeforeMerge,
    int MaxPendingLivePartCountBeforeMerge,
    long MaxLiveRevisionDeltaDuringRefresh);

internal sealed record OpenCodeRuntimeDiagnosticSseReceiveSummary(
    string RouteMode,
    string ConnectState,
    bool EventSourceActive,
    bool DirectoryHeaderPresent,
    bool? DirectoryHeaderMatched,
    int RawEventsRead,
    int ParsedEvents,
    int DeliveredEvents,
    int IgnoredHeartbeats,
    int IgnoredMissingDirectory,
    int IgnoredMissingSessionId,
    int IgnoredUnsupportedEvent,
    int DirectoryMismatches,
    int NoSubscriberDrops,
    int ParseOrEnvelopeErrors,
    int DiagnosticOnlySyncEvents,
    int Reconnects,
    int FailClosedCount,
    int SessionIdFromUpperField,
    int SessionIdFromLowerField,
    int SessionIdMatches,
    int SessionIdMismatches,
    int ActiveSubscriptionMatches,
    int ActiveSubscriptionMismatches,
    double? FirstEventAfterConnectMs,
    double? MaxDispatchDurationMs,
    int MaxSubscriberCount,
    IReadOnlyList<OpenCodeRuntimeDiagnosticEventTypeCount> EventTypeSummaries);

internal sealed record OpenCodeRuntimeDiagnosticEventTypeCount(
    string EventType,
    string Action,
    int Count);

internal sealed record OpenCodeRuntimeDiagnosticSidecarProvenance(
    string ArtifactKind,
    string CurrentRuntimeIdentifier,
    string ExpectedForkSourceCommit,
    bool StampSourceMatched,
    bool ExecutableHashMatched,
    string DiagnosticSchemaMarker,
    bool DiagnosticEnabled,
    bool SourceLaunchDisabled,
    string VersionLabel,
    string? LaunchLabel)
{
    public static OpenCodeRuntimeDiagnosticSidecarProvenance Unknown(string expectedForkSourceCommit, string diagnosticSchemaMarker, bool diagnosticEnabled)
    {
        return new OpenCodeRuntimeDiagnosticSidecarProvenance(
            "unknown",
            OpenCodeRuntimeSidecarResolver.CurrentRuntimeIdentifierLabel,
            expectedForkSourceCommit,
            StampSourceMatched: false,
            ExecutableHashMatched: false,
            diagnosticSchemaMarker,
            diagnosticEnabled,
            SourceLaunchDisabled: !OpenCodeRuntimeStreamDiagnostics.IsDevSourceLaunchEnabled(),
            "unknown",
            null);
    }
}

internal sealed record OpenCodeRuntimeDiagnosticUpstreamChain(
    string SchemaMarker,
    bool Enabled,
    int EventCount,
    int DroppedEventCount,
    bool Overflow,
    bool CorrelationMatched,
    IReadOnlyList<OpenCodeRuntimeDiagnosticUpstreamStageSummary> StageSummaries,
    IReadOnlyList<OpenCodeRuntimeDiagnosticUpstreamEvent> Events,
    int DroppedStageSummaryCount = 0,
    bool StageSummaryOverflow = false);

internal sealed record OpenCodeRuntimeDiagnosticUpstreamStageSummary(
    string Stage,
    string Action,
    string EventType,
    int Count,
    bool CorrelationMatched,
    string Shape = "unknown",
    string RouteMode = "unknown",
    double FirstRelativeMs = 0,
    double LastRelativeMs = 0,
    double MinRelativeMs = 0,
    double MaxRelativeMs = 0,
    int? MinCount = null,
    int? MaxCount = null,
    int? MinLength = null,
    int? MaxLength = null,
    int LengthTotal = 0);

internal sealed record OpenCodeRuntimeDiagnosticUpstreamEvent(
    long Sequence,
    double RelativeMs,
    string Stage,
    string? Action,
    string? EventType,
    int? Count,
    int? Length,
    string? Readiness,
    bool? Overflow,
    string? RouteMode,
    string? Shape,
    bool? CorrelationMatched,
    bool? Match);

internal sealed record OpenCodeRuntimeDiagnosticProtocolProbe(
    bool Enabled,
    bool StartedBeforePromptPost,
    string Readiness,
    int DroppedEventCount,
    IReadOnlyList<OpenCodeRuntimeDiagnosticProtocolProbeRoute> Routes,
    int DroppedRequiredEvidenceCount = 0);

internal sealed record OpenCodeRuntimeDiagnosticProtocolProbeRoute(
    string RouteMode,
    string ConnectState,
    bool ReadyBeforePromptPost,
    int RawEventsRead,
    int ParsedEvents,
    int MessagePartDeltaCount,
    int MessagePartUpdatedCount,
    int MessageUpdatedCount,
    int SessionStatusCount,
    int SessionErrorCount,
    int HeartbeatCount,
    int MalformedCount,
    int DroppedEventCount,
    double? FirstEventAfterConnectMs,
    double? FirstUsefulEventAfterPromptStartMs,
    string EndState,
    string EventShapeCategory,
    int UsefulEventCount = 0,
    double? LastUsefulEventAfterPromptStartMs = null,
    double? MaxUsefulInterEventGapMs = null,
    double? AverageUsefulInterEventGapMs = null,
    int UsefulGapOver250MsCount = 0,
    int UsefulGapOver500MsCount = 0,
    int UsefulGapOver1000MsCount = 0,
    int UsefulGapOver1500MsCount = 0,
    int BurstCount = 0,
    int MaxUsefulEventsPerBurst = 0,
    int DeltaLengthMin = 0,
    int DeltaLengthMax = 0,
    int DeltaLengthTotal = 0);

internal sealed record OpenCodeRuntimeDiagnosticRouteCorrelation(
    bool PromptCorrelationLabelSent,
    bool SidecarCorrelationObserved,
    bool UpstreamRouteCorrelationMatched,
    bool GlobalEventObservedUsefulMessageEvent,
    bool FilteredEventObservedUsefulMessageEvent,
    bool UnfilteredEventObservedUsefulMessageEvent,
    bool RouteProbeReadyBeforePromptPost,
    bool SubscriptionRaceSuspected);

internal sealed record OpenCodeRuntimeDiagnosticEventLossTree(
    string Classification,
    string FirstMissingStage,
    string EvidenceState,
    bool Insufficient,
    string Reason);

internal sealed record OpenCodeRuntimeDiagnosticRefreshSummary(
    long Sequence,
    DateTimeOffset QueuedAtUtc,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string Source,
    string RequestedKind,
    string RoutePlan,
    string SelectedRoutes,
    string SkippedRoutes,
    bool Direct,
    int CoalescedRefreshCount,
    string Status,
    double? DurationMs,
    double? DebounceWaitMs,
    double? PreviousCompletionGapMs,
    double RefreshLockWaitMs,
    double PreflightStateLockWaitMs,
    double PreflightStateLockDurationMs,
    double? RouteFanOutDurationMs,
    double? MaxRouteDurationMs,
    int SlowLaneMaxQueuedCount,
    int SlowLaneMaxInFlightCount,
    int SlowLaneLimit,
    IReadOnlyList<OpenCodeRuntimeDiagnosticRouteSummary> Routes,
    int LoadedSnapshotAssistantAnswerLength,
    int PostMergeAssistantAnswerLength,
    int AssistantAnswerDelta,
    int ReasoningDelta,
    int WorkBoundaryDelta,
    double? MergeStateLockWaitMs,
    double? MergeStateLockDurationMs,
    double? RecoverableSnapshotDurationMs,
    double? NotifyDurationMs,
    double? CatalogSubscriptionDurationMs,
    string Limiter,
    long RefreshStartedLiveRevision = 0,
    long RefreshCompletedLiveRevision = 0,
    int PendingLiveMessageCountBeforeMerge = 0,
    int PendingLivePartCountBeforeMerge = 0,
    int PendingLiveMessageCountAfterMerge = 0,
    int PendingLivePartCountAfterMerge = 0,
    string MergeOutcome = "unknown");

internal sealed record OpenCodeRuntimeDiagnosticRouteSummary(
    string Label,
    string Status,
    double DurationMs,
    int? ItemCount,
    long? ContentLength);

internal sealed record OpenCodeRuntimeDiagnosticTraceEvent(
    long Sequence,
    DateTimeOffset TimestampUtc,
    double ElapsedMs,
    string Phase,
    string Action,
    string? EventType,
    string? MessageId,
    string? PartId,
    int? DeltaLength,
    bool? Applied,
    string? RejectReason,
    string? RefreshKind,
    string? Status,
    double? DurationMs,
    int? MessagesBefore,
    int? MessagesAfter,
    int? WorkBoundariesBefore,
    int? WorkBoundariesAfter,
    string? ReceiveState,
    string? HubPhase,
    string? SessionIdSource,
    bool? PropertiesSessionUpperFieldPresent,
    bool? PropertiesSessionLowerFieldPresent,
    bool? ActiveSubscriptionMatched,
    bool? DirectoryHeaderPresent,
    bool? DirectoryMatched,
    int? SubscriberCount,
    double? ReceiveToApplyMs = null,
    double? StateLockWaitMs = null,
    double? StateLockDurationMs = null,
    double? ApplyToNotifyMs = null,
    bool? ActiveRefreshOverlap = null);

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
    bool? ActiveRefreshOverlap = null);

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
    int WorkBoundariesBefore,
    int WorkBoundariesAfter,
    string? TurnsRouteState,
    string? Error);
