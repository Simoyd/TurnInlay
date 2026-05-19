using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

internal sealed record OpenCodeRuntimeDiagnosticSnapshot(
    string SessionId,
    OpenCodeSessionState State,
    string StatusText,
    DateTimeOffset CapturedAtUtc,
    IReadOnlyList<OpenCodeRuntimeDiagnosticEvent> Events,
    IReadOnlyList<OpenCodeRuntimeDiagnosticRefresh> Refreshes);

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
