using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

internal sealed record OpenCodeRuntimeDiagnosticSnapshot(
    string SessionId,
    OpenCodeSessionState State,
    string StatusText,
    DateTimeOffset CapturedAtUtc,
    IReadOnlyList<OpenCodeRuntimeDiagnosticEvent> Events,
    IReadOnlyList<OpenCodeRuntimeDiagnosticRefresh> Refreshes);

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
    int DroppedWindowCountBeforeCapture,
    OpenCodeRuntimeDiagnosticTraceCounters Counters,
    IReadOnlyList<OpenCodeRuntimeDiagnosticTraceEvent> Events);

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
    int? WorkBoundariesAfter);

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
    double? MillisecondsSincePreviousStreamingDeltaNotification = null);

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
