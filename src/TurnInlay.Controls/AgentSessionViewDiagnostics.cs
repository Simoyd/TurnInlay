using TurnInlay.Core;
using TurnInlay.Runtime;

namespace TurnInlay.Controls;

internal sealed record TurnInlayDiagnosticCaptureOptions(
    bool IncludeText = false,
    int MaxTextChars = 240,
    bool IncludeToolInputs = false,
    int HistoryLimit = 200,
    bool IncludePaths = false,
    bool IncludeRawPayload = false,
    int MaxPayloadChars = 1000);

internal sealed record AgentSessionViewDiagnosticSnapshot(
    DateTimeOffset CapturedAtUtc,
    TurnInlaySessionDiagnosticSummary Session,
    IReadOnlyList<TurnInlayMessageDiagnosticView> Messages,
    TurnInlayProjectionDiagnosticSnapshot Projection,
    TurnInlayRuntimeDiagnosticView Runtime,
    IReadOnlyList<AgentSessionViewSyncDiagnosticEvent> SyncEvents,
    IReadOnlyList<AgentSessionViewPresentationDiagnosticEvent> PresentationEvents,
    IReadOnlyList<AgentSessionViewTranscriptScrollDiagnosticEvent> TranscriptScrollEvents);

internal sealed record AgentSessionViewSyncDiagnosticEvent(
    long Sequence,
    DateTimeOffset TimestampUtc,
    string Phase,
    string Scope,
    string? ChangeKind,
    bool IsOnUiThread,
    bool? StartedDispatcherQueue,
    int? MessageCount,
    double? MillisecondsSinceSessionChanged,
    double? MillisecondsSinceSyncQueued);

internal sealed record AgentSessionViewPresentationDiagnosticEvent(
    long Sequence,
    DateTimeOffset TimestampUtc,
    string Phase,
    string? Scope,
    bool IsOnUiThread,
    int ProjectedRowCount,
    string? TailMessageId,
    string? TailRole,
    int TailTextLength,
    double? MillisecondsSinceSyncApplied,
    double? MillisecondsSincePresentationQueued,
    int? RowsApplied = null,
    int? RowsChanged = null,
    int? RowsNoOp = null,
    string? TailKind = null,
    int? TailRenderFingerprintBefore = null,
    int? TailRenderFingerprintAfter = null,
    bool? TailRenderCacheHit = null,
    double? ApplyDurationMs = null,
    bool? TailRealizedVisual = null,
    AgentSessionViewRenderBoundsDiagnostic? TailBounds = null);

internal sealed record AgentSessionViewRenderBoundsDiagnostic(
    double X,
    double Y,
    double Width,
    double Height);

internal sealed record AgentSessionViewRenderApplyDiagnostic(
    int ProjectedRowCount,
    int RowsApplied,
    int RowsChanged,
    int RowsNoOp,
    string? TailMessageId,
    string? TailRole,
    string? TailKind,
    int TailTextLength,
    int? TailRenderFingerprintBefore,
    int? TailRenderFingerprintAfter,
    bool TailRenderCacheHit,
    double ApplyDurationMs);

internal sealed record AgentSessionViewTranscriptScrollDiagnosticEvent(
    long Sequence,
    DateTimeOffset TimestampUtc,
    string Phase,
    bool IsOnUiThread,
    bool BottomLocked,
    bool UserScrollActive,
    bool ProgrammaticScroll,
    bool FollowQueued,
    bool? GeometryChanged,
    double ExtentHeight,
    double ViewportHeight,
    double OffsetY,
    double BottomOffsetY,
    bool AtBottom,
    int ProjectedRowCount);

internal sealed record TurnInlaySessionDiagnosticSummary(
    string? SessionId,
    string? Title,
    TurnInlaySessionState State,
    string StatusText,
    bool IsBusy,
    bool CanCancel,
    string? LastError,
    int MessageCount,
    int ToolActivityCount,
    bool SupportsDiagnostics,
    bool SupportsRuntimeActions,
    bool SupportsTaskProgress,
    string? PendingApprovalId,
    string? PendingQuestionId,
    TurnInlayModelSelection? CurrentModel,
    string? CurrentVariant,
    string? CurrentAgent);

internal sealed record TurnInlayMessageDiagnosticView(
    int Index,
    string Id,
    TurnInlayMessageRole Role,
    DateTimeOffset CreatedAt,
    string? ParentMessageId,
    string? FinishReason,
    bool IsSummaryMessage,
    IReadOnlyList<TurnInlayMessagePartDiagnosticView> Parts,
    int DiagnosticsCount,
    IReadOnlyList<TurnInlayDiagnosticItem> Diagnostics);

internal sealed record TurnInlayMessagePartDiagnosticView(int Index, string Kind)
{
    public TurnInlayRedactedTextDiagnosticView? Text { get; init; }

    public string? Format { get; init; }

    public DateTimeOffset? ReasoningStartedAt { get; init; }

    public DateTimeOffset? ReasoningCompletedAt { get; init; }

    public bool? IsSynthetic { get; init; }

    public bool? IsCompactionContinue { get; init; }

    public bool? IsCompactionReplay { get; init; }

    public string? ToolCallId { get; init; }

    public string? ToolName { get; init; }

    public TurnInlayToolStatus? ToolStatus { get; init; }

    public string? ToolTitle { get; init; }

    public TurnInlayRedactedTextDiagnosticView? ToolSummary { get; init; }

    public bool? HasToolInput { get; init; }

    public TurnInlayRedactedTextDiagnosticView? ToolInput { get; init; }

    public bool? HasToolOutput { get; init; }

    public bool? HasToolError { get; init; }

    public string? CompactionMarkerId { get; init; }

    public bool? IsAutomaticCompaction { get; init; }

    public bool? IsOverflowCompaction { get; init; }

    public string? FileName { get; init; }

    public string? FileTarget { get; init; }

    public string? ChildSessionId { get; init; }
}

internal sealed record TurnInlayRedactedTextDiagnosticView(
    int Length,
    string Hash,
    string? Preview,
    bool Truncated);

internal sealed record TurnInlayProjectionDiagnosticSnapshot(
    DateTimeOffset CapturedAtUtc,
    IReadOnlyList<string> RawMessageIds,
    IReadOnlyList<string> ProjectedRowIds,
    IReadOnlyList<TurnInlayProjectionRowDiagnosticView> Rows,
    IReadOnlyList<string> Decisions)
{
    public static TurnInlayProjectionDiagnosticSnapshot Empty { get; } = new(
        DateTimeOffset.MinValue,
        Array.Empty<string>(),
        Array.Empty<string>(),
        Array.Empty<TurnInlayProjectionRowDiagnosticView>(),
        Array.Empty<string>());
}

internal sealed record TurnInlayProjectionRowDiagnosticView(
    int Index,
    string Id,
    string Role,
    bool ShowHeader,
    IReadOnlyList<string> BlockKinds,
    IReadOnlyList<TurnInlayProjectionBlockDiagnosticView> Blocks,
    IReadOnlyList<string> ToolCallIds,
    int TextLength,
    string TextHash,
    string? TextPreview);

internal sealed record TurnInlayProjectionBlockDiagnosticView(
    int Index,
    string Kind,
    string Key,
    IReadOnlyList<string> NestedMessageIds,
    string? SummaryPreview,
    bool? IsExpanded,
    int ToolCount);

internal sealed record TurnInlayRuntimeDiagnosticView(
    bool Available,
    IReadOnlyList<TurnInlayRuntimeDiagnosticEvent> Events,
    IReadOnlyList<TurnInlayRuntimeDiagnosticRefresh> Refreshes)
{
    public static TurnInlayRuntimeDiagnosticView Empty { get; } = new(false, Array.Empty<TurnInlayRuntimeDiagnosticEvent>(), Array.Empty<TurnInlayRuntimeDiagnosticRefresh>());
}

internal sealed record TurnInlayLiveEventDiagnosticSummary(
    bool HasObservations,
    long MaxLogicalByteCount,
    long MaxPhysicalLineByteCount,
    IReadOnlyList<string> EventTypes,
    IReadOnlyList<string> AcquisitionModes,
    IReadOnlyList<string> Outcomes,
    IReadOnlyList<string> TerminalClassifications)
{
    public static TurnInlayLiveEventDiagnosticSummary Empty { get; } = new(
        false,
        0,
        0,
        Array.Empty<string>(),
        Array.Empty<string>(),
        Array.Empty<string>(),
        Array.Empty<string>());
}
