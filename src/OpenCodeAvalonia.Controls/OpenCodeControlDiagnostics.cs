using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Controls;

internal sealed record OpenCodeDiagnosticCaptureOptions(
    bool IncludeText = false,
    int MaxTextChars = 240,
    bool IncludeToolInputs = false,
    int HistoryLimit = 200,
    bool IncludePaths = false,
    bool IncludeRawPayload = false,
    int MaxPayloadChars = 1000);

internal sealed record OpenCodeControlDiagnosticSnapshot(
    DateTimeOffset CapturedAtUtc,
    OpenCodeSessionDiagnosticSummary Session,
    IReadOnlyList<OpenCodeMessageDiagnosticView> Messages,
    IReadOnlyList<OpenCodeWorkBoundaryDiagnosticView> WorkBoundaries,
    OpenCodeProjectionDiagnosticSnapshot Projection,
    OpenCodeRuntimeDiagnosticView Runtime,
    IReadOnlyList<OpenCodeControlSyncDiagnosticEvent> SyncEvents,
    IReadOnlyList<OpenCodeControlPresentationDiagnosticEvent> PresentationEvents,
    IReadOnlyList<OpenCodeControlTranscriptScrollDiagnosticEvent> TranscriptScrollEvents);

internal sealed record OpenCodeControlSyncDiagnosticEvent(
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

internal sealed record OpenCodeControlPresentationDiagnosticEvent(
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
    OpenCodeControlRenderBoundsDiagnostic? TailBounds = null);

internal sealed record OpenCodeControlRenderBoundsDiagnostic(
    double X,
    double Y,
    double Width,
    double Height);

internal sealed record OpenCodeControlRenderApplyDiagnostic(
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

internal sealed record OpenCodeControlTranscriptScrollDiagnosticEvent(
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

internal sealed record OpenCodeSessionDiagnosticSummary(
    string? SessionId,
    string? Title,
    OpenCodeSessionState State,
    string StatusText,
    bool IsBusy,
    bool CanCancel,
    string? LastError,
    int MessageCount,
    int ToolActivityCount,
    int WorkBoundaryCount,
    bool SupportsAuthoritativeWorkBoundaries,
    bool SupportsDiagnostics,
    bool SupportsRuntimeActions,
    bool SupportsTaskProgress,
    string? PendingApprovalId,
    string? PendingQuestionId,
    OpenCodeModelSelection? CurrentModel,
    string? CurrentVariant,
    string? CurrentAgent);

internal sealed record OpenCodeMessageDiagnosticView(
    int Index,
    string Id,
    OpenCodeMessageRole Role,
    DateTimeOffset CreatedAt,
    string? ParentMessageId,
    string? FinishReason,
    bool IsSummaryMessage,
    IReadOnlyList<OpenCodeMessagePartDiagnosticView> Parts,
    int DiagnosticsCount,
    IReadOnlyList<OpenCodeDiagnosticItem> Diagnostics);

internal sealed record OpenCodeMessagePartDiagnosticView(int Index, string Kind)
{
    public OpenCodeRedactedTextDiagnosticView? Text { get; init; }

    public string? Format { get; init; }

    public DateTimeOffset? ReasoningStartedAt { get; init; }

    public DateTimeOffset? ReasoningCompletedAt { get; init; }

    public bool? IsSynthetic { get; init; }

    public bool? IsCompactionContinue { get; init; }

    public bool? IsCompactionReplay { get; init; }

    public string? ToolCallId { get; init; }

    public string? ToolName { get; init; }

    public OpenCodeToolStatus? ToolStatus { get; init; }

    public string? ToolTitle { get; init; }

    public OpenCodeRedactedTextDiagnosticView? ToolSummary { get; init; }

    public bool? HasToolInput { get; init; }

    public OpenCodeRedactedTextDiagnosticView? ToolInput { get; init; }

    public bool? HasToolOutput { get; init; }

    public bool? HasToolError { get; init; }

    public string? CompactionMarkerId { get; init; }

    public bool? IsAutomaticCompaction { get; init; }

    public bool? IsOverflowCompaction { get; init; }

    public string? FileName { get; init; }

    public string? FileTarget { get; init; }

    public string? ChildSessionId { get; init; }
}

internal sealed record OpenCodeRedactedTextDiagnosticView(
    int Length,
    string Hash,
    string? Preview,
    bool Truncated);

internal sealed record OpenCodeWorkBoundaryDiagnosticView(
    int Index,
    string WorkId,
    OpenCodeTranscriptWorkBoundaryStatus Status,
    string StartMessageId,
    IReadOnlyList<string> IntermediateMessageIds,
    IReadOnlyList<string> CompactionBoundaryMessageIds,
    string? FinalOutputMessageId,
    bool StartMessagePresent,
    bool FinalOutputMessagePresent,
    int? StartMessageIndex,
    int? FinalOutputMessageIndex,
    OpenCodeCompactionCollapseDiagnosticView? CompactionCollapse);

internal sealed record OpenCodeCompactionCollapseDiagnosticView(
    string CompactionMessageId,
    string SummaryMessageId,
    OpenCodeRedactedTextDiagnosticView SummaryPreview,
    OpenCodeRedactedTextDiagnosticView FullSummary,
    IReadOnlyList<string> PreCompactionMessageIds,
    IReadOnlyList<string> PostCompactionMessageIds,
    IReadOnlyList<string> SyntheticPromptMessageIds,
    IReadOnlyList<string> ReplayPromptMessageIds,
    string? RecallMarkerId,
    string? RecallTailStartMessageId,
    bool IsComplete);

internal sealed record OpenCodeProjectionDiagnosticSnapshot(
    DateTimeOffset CapturedAtUtc,
    IReadOnlyList<string> RawMessageIds,
    IReadOnlyList<string> WorkBoundaryIds,
    IReadOnlyList<string> ProjectedRowIds,
    IReadOnlyList<OpenCodeProjectionRowDiagnosticView> Rows,
    IReadOnlyList<string> Decisions)
{
    public static OpenCodeProjectionDiagnosticSnapshot Empty { get; } = new(
        DateTimeOffset.MinValue,
        Array.Empty<string>(),
        Array.Empty<string>(),
        Array.Empty<string>(),
        Array.Empty<OpenCodeProjectionRowDiagnosticView>(),
        Array.Empty<string>());
}

internal sealed record OpenCodeProjectionRowDiagnosticView(
    int Index,
    string Id,
    string Role,
    bool ShowHeader,
    IReadOnlyList<string> BlockKinds,
    IReadOnlyList<OpenCodeProjectionBlockDiagnosticView> Blocks,
    IReadOnlyList<string> ToolCallIds,
    int TextLength,
    string TextHash,
    string? TextPreview);

internal sealed record OpenCodeProjectionBlockDiagnosticView(
    int Index,
    string Kind,
    string Key,
    IReadOnlyList<string> NestedMessageIds,
    string? SummaryPreview,
    bool? IsExpanded,
    int ToolCount);

internal sealed record OpenCodeRuntimeDiagnosticView(
    bool Available,
    IReadOnlyList<OpenCodeRuntimeDiagnosticEvent> Events,
    IReadOnlyList<OpenCodeRuntimeDiagnosticRefresh> Refreshes)
{
    public static OpenCodeRuntimeDiagnosticView Empty { get; } = new(false, Array.Empty<OpenCodeRuntimeDiagnosticEvent>(), Array.Empty<OpenCodeRuntimeDiagnosticRefresh>());
}
