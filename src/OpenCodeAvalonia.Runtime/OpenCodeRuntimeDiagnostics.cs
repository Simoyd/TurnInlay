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
    bool HasBaseline,
    string[] PendingRequestIds,
    int CandidateCount,
    int RoutableCount,
    string? SelectedSessionId,
    string? SelectedRequestId);

internal sealed record OpenCodeRuntimeDiagnosticSidecarProvenance(
    string ArtifactKind,
    string CurrentRuntimeIdentifier,
    string ExpectedForkSourceCommit,
    bool StampSourceMatched,
    bool ExecutableHashMatched,
    string VersionLabel,
    string? LaunchLabel)
{
    public static OpenCodeRuntimeDiagnosticSidecarProvenance Unknown(string expectedForkSourceCommit) =>
        new(
            "unknown",
            OpenCodeRuntimeSidecarResolver.CurrentRuntimeIdentifierLabel,
            expectedForkSourceCommit,
            StampSourceMatched: false,
            ExecutableHashMatched: false,
            "unknown",
            null);
}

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
