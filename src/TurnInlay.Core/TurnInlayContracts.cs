using System.ComponentModel;
using System.Text;
using System.Text.Json.Serialization;

namespace TurnInlay.Core;

public sealed record TurnInlayRuntimeConfiguration
{
    public required string WorkspacePath { get; init; }

    public string? ExistingSessionId { get; init; }

    public bool CreateSessionOnStart { get; init; }

    public bool RestoreLatestAutosaveOnStart { get; init; } = true;

    public string? SessionTitle { get; init; }

    public Uri? ServerEndpoint { get; init; }

    public string? ServerWorkspacePath { get; init; }

    public TurnInlayRuntimeAcquisitionKind AcquisitionKind { get; init; } = TurnInlayRuntimeAcquisitionKind.BuiltInCurrentRid;

    public TurnInlayRuntimeExecutionTarget? ExecutionTarget { get; init; }

    public string Hostname { get; init; } = "127.0.0.1";

    public int Port { get; init; }

    public bool PureMode { get; init; }

    public string? PrivateSidecarStateRoot { get; init; }

    public string? ExpectedManagedWslInstallId { get; init; }

    public string? PreferredAgent { get; init; }

    public TurnInlayModelSelection? PreferredModel { get; init; }

}

public enum TurnInlayRuntimeAcquisitionKind
{
    BuiltInCurrentRid,
    ManagedWsl,
    ExternalEndpoint,
}

public enum TurnInlayRuntimeTargetKind
{
    CurrentProcess,
    WslDistro,
}

public sealed record TurnInlayRuntimeExecutionTarget(
    TurnInlayRuntimeTargetKind Kind,
    string? Authority = null,
    string? WorkspacePath = null);

public sealed record TurnInlayPersistenceOptions
{
    public bool Enabled { get; init; }

    public bool AutosaveEnabled { get; init; }

    public int MaxAutosaveSnapshots { get; init; } = 1;

    public static TurnInlayPersistenceOptions Disabled { get; } = new();
}

public sealed record TurnInlayFeatureToggles
{
    public bool ShowAgentPicker { get; init; } = true;

    public bool ShowModelPicker { get; init; } = true;

    public bool ShowVariantPicker { get; init; } = true;

    public bool ShowSlashCommands { get; init; } = true;

    public bool ShowAgentMentions { get; init; } = true;

    public bool ShowFileMentions { get; init; } = true;

    public bool ShowShellCommands { get; init; } = true;

    public bool ShowChildSessions { get; init; } = true;

    public bool ShowRuntimeActions { get; init; } = true;

    public bool ShowTaskProgress { get; init; } = true;

    public bool ShowMarkdown { get; init; } = true;

    public bool ShowReasoning { get; init; } = true;

    public bool ShowCompactionMarkers { get; init; } = true;

    public bool ShowCompactionRecall { get; init; } = true;

    public bool ShowDiagnostics { get; init; } = true;

    public bool ShowMessageActions { get; init; } = true;

    public static TurnInlayFeatureToggles Default { get; } = new();
}

public enum TurnInlaySessionState
{
    Uninitialized,
    Initializing,
    Ready,
    Running,
    WaitingForTool,
    WaitingForApproval,
    Cancelling,
    Faulted,
    Disposed,
}

[Flags]
[EditorBrowsable(EditorBrowsableState.Advanced)]
public enum TurnInlaySessionChangeKind
{
    None = 0,
    State = 1,
    Transcript = 2,
    Approval = 4,
    Question = 8,
    ToolActivity = 16,
    Capabilities = 32,
    Error = 64,
    Title = 128,
    Children = 256,
    TaskProgress = 512,
    SessionCatalog = 1024,
    All = State | Transcript | Approval | Question | ToolActivity | Capabilities | Error | Title | Children | TaskProgress | SessionCatalog,
}

public enum TurnInlayMessageRole
{
    User,
    Assistant,
    System,
    Tool,
}

public enum TurnInlayToolStatus
{
    Pending,
    Running,
    Completed,
    Error,
}

public enum TurnInlayApprovalReply
{
    Once,
    Always,
    Reject,
}

public enum TurnInlayApprovalRecordStatus
{
    Pending,
    AllowedOnce,
    AlwaysAllowed,
    Rejected,
}

public enum TurnInlayExternalOpenKind
{
    File,
    Url,
}

public enum TurnInlayTextFormat
{
    PlainText,
    Markdown,
}

[Flags]
public enum TurnInlayMessageActionAvailability
{
    None = 0,
    Copy = 1,
    Retry = 2,
    OpenExternal = 4,
}

public sealed record TurnInlayModelSelection(string ProviderId, string ModelId, string? Variant = null)
{
    public override string ToString()
    {
        return string.IsNullOrWhiteSpace(Variant)
            ? $"{ProviderId}/{ModelId}"
            : $"{ProviderId}/{ModelId} ({Variant})";
    }
}

public sealed record TurnInlayRunTarget(TurnInlayModelSelection Model, string? Agent = null);

public sealed record TurnInlayModelOption(
    string ProviderId,
    string ModelId,
    string DisplayName,
    IReadOnlyList<string> Variants,
    bool SupportsReasoning)
{
    public string ProviderName { get; init; } = ProviderId;

    public long? ContextWindowTokens { get; init; }

    public string ProviderDisplayName => string.IsNullOrWhiteSpace(ProviderName) ? ProviderId : ProviderName;
}

public enum TurnInlayAgentMode
{
    Primary,
    Subagent,
    All,
}

public sealed record TurnInlayAgentOption(
    string Name,
    string? Description,
    TurnInlayAgentMode Mode,
    bool IsNative,
    bool IsHidden)
{
    public string? Color { get; init; }

    public TurnInlayModelSelection? DefaultModel { get; init; }

    public string? DefaultVariant { get; init; }

    public bool IsPrimarySelectable => !IsHidden && Mode != TurnInlayAgentMode.Subagent;

    public bool IsMentionable => !IsHidden && Mode != TurnInlayAgentMode.Primary;
}

public enum TurnInlayCommandSource
{
    RuntimeCommand,
    Mcp,
    Skill,
}

public sealed record TurnInlayCommandOption(
    string Name,
    string? Description,
    TurnInlayCommandSource Source)
{
    public string? Agent { get; init; }

    public string? Model { get; init; }

    public bool? RunsAsSubtask { get; init; }

    public IReadOnlyList<string> Hints { get; init; } = Array.Empty<string>();

    public string? DisabledReason { get; init; }

    public bool IsDisabled => !string.IsNullOrWhiteSpace(DisabledReason);
}

public enum TurnInlaySessionNavigationDirection
{
    Specific,
    Parent,
    FirstChild,
    NextChild,
    PreviousChild,
}

public sealed record TurnInlaySessionReference(
    string SessionId,
    string? ParentSessionId,
    string? Title,
    string? Description,
    string? Agent,
    TurnInlayModelSelection? Model,
    string? SourceMessageId,
    string? SourceToolCallId)
{
    public string DisplayTitle => string.IsNullOrWhiteSpace(Title) ? SessionId : Title.Trim();

    [JsonIgnore]
    [EditorBrowsable(EditorBrowsableState.Never)]
    public TurnInlayTaskOrigin? TaskOrigin { get; init; }

    [JsonIgnore]
    [EditorBrowsable(EditorBrowsableState.Never)]
    public bool TaskOriginAmbiguous { get; init; }
}

public enum TurnInlayTaskBindingAuthority
{
    Inferred,
    ExactLiveOrigin,
    VerifiedCompletedReceipt,
}

public enum TurnInlayTaskInputClassification
{
    Unknown,
    Fresh,
    Supplied,
    Malformed,
    Ambiguous,
}

public enum TurnInlayTaskOriginAgentProvenance
{
    Absent,
    Valid,
    Malformed,
}

public enum TurnInlayTaskInputAgentProvenance
{
    Absent,
    Valid,
    Malformed,
}

public sealed record TurnInlayTaskOrigin(
    string ParentSessionId,
    string SourceMessageId,
    string ToolCallId,
    string ChildSessionId,
    string? Agent,
    bool Background)
{
    internal string? ChildTurnMessageId { get; init; }

    public TurnInlayTaskOriginAgentProvenance AgentProvenance { get; init; } = string.IsNullOrWhiteSpace(Agent)
        ? TurnInlayTaskOriginAgentProvenance.Absent
        : TurnInlayTaskOriginAgentProvenance.Valid;
}

public sealed record TurnInlayChildTaskLifecycle(
    TurnInlaySessionReference ChildSession,
    string ParentSessionId,
    string SourceMessageId,
    string ToolCallId,
    TurnInlayToolStatus Status,
    DateTimeOffset Timestamp)
{
    public bool IsCompacted { get; init; }

    internal string? ChildTurnMessageId { get; init; }

    internal bool InvocationActivityAuthorized { get; init; }

    public TurnInlayTaskBindingAuthority Authority { get; init; } = TurnInlayTaskBindingAuthority.Inferred;

    public string? OriginAgent { get; init; }

    public TurnInlayTaskOriginAgentProvenance OriginAgentProvenance { get; init; } = TurnInlayTaskOriginAgentProvenance.Absent;

    public bool? OriginBackground { get; init; }

    public string? VerifiedDescription { get; init; }

    public TurnInlayTaskInputClassification InputClassification { get; init; } = TurnInlayTaskInputClassification.Unknown;

    public TurnInlayTaskInputAgentProvenance InputAgentProvenance { get; init; } = TurnInlayTaskInputAgentProvenance.Absent;

    public bool IsActive => Status is TurnInlayToolStatus.Pending or TurnInlayToolStatus.Running;

    // Invocation settlement is separate from assignment completion (IsCompacted).
    public bool IsFinished => Status is TurnInlayToolStatus.Completed or TurnInlayToolStatus.Error;

    public bool IsExactLiveOrigin => Authority == TurnInlayTaskBindingAuthority.ExactLiveOrigin;

    public bool IsVerifiedCompletedReceipt => Authority == TurnInlayTaskBindingAuthority.VerifiedCompletedReceipt;

    public bool IsFreshInvocation => IsExactLiveOrigin
        && !string.IsNullOrWhiteSpace(OriginAgent)
        && InputClassification == TurnInlayTaskInputClassification.Fresh;
}

public enum TurnInlayTaskActivitySummaryKind
{
    Tool,
    Retry,
    ToolCallCount,
    FinalSummary,
}

public sealed record TurnInlayTaskActivitySummary(
    string ToolName,
    TurnInlayToolStatus Status,
    string? Title,
    DateTimeOffset Timestamp)
{
    private const int MaxToolNameTextElements = 160;

    private readonly string _toolName = TurnInlayTextNormalization.NormalizeSingleLine(ToolName, MaxToolNameTextElements, treatControlsAsWhitespace: true) ?? string.Empty;

    private readonly string? _title = TurnInlayTextNormalization.NormalizeSingleLine(Title, treatControlsAsWhitespace: true);

    public string ToolName
    {
        get => _toolName;
        init => _toolName = TurnInlayTextNormalization.NormalizeSingleLine(value, MaxToolNameTextElements, treatControlsAsWhitespace: true) ?? string.Empty;
    }

    public string? Title
    {
        get => _title;
        init => _title = TurnInlayTextNormalization.NormalizeSingleLine(value, treatControlsAsWhitespace: true);
    }

    public TurnInlayTaskActivitySummaryKind Kind { get; init; } = TurnInlayTaskActivitySummaryKind.Tool;

    public int? ToolCallCount { get; init; }

    public TimeSpan? Duration { get; init; }

    public int? RetryAttempt { get; init; }

}

public sealed record TurnInlaySessionBoundTaskKey(
    string ParentSessionId,
    string SourceMessageId,
    string ToolCallId)
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public string StableId => $"v2:{EncodeComponent(ParentSessionId)}.{EncodeComponent(SourceMessageId)}.{EncodeComponent(ToolCallId)}";

    [EditorBrowsable(EditorBrowsableState.Never)]
    public string LegacyStableId => $"{ParentSessionId}\u001f{SourceMessageId}\u001f{ToolCallId}";

    public static bool TryParseStableId(string? value, out TurnInlaySessionBoundTaskKey key)
    {
        key = null!;
        if (string.IsNullOrEmpty(value) || !value.StartsWith("v2:", StringComparison.Ordinal))
        {
            return false;
        }

        var components = value.AsSpan(3).ToString().Split('.', StringSplitOptions.None);
        if (components.Length != 3
            || !TryDecodeComponent(components[0], out var parentSessionId)
            || !TryDecodeComponent(components[1], out var sourceMessageId)
            || !TryDecodeComponent(components[2], out var toolCallId))
        {
            return false;
        }

        key = new TurnInlaySessionBoundTaskKey(parentSessionId, sourceMessageId, toolCallId);
        return true;
    }

    [EditorBrowsable(EditorBrowsableState.Never)]
    public static bool TryParseLegacyStableId(string? value, out TurnInlaySessionBoundTaskKey key)
    {
        key = null!;
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        var components = value.Split('\u001f', StringSplitOptions.None);
        if (components.Length != 3 || components.Any(string.IsNullOrEmpty))
        {
            return false;
        }

        key = new TurnInlaySessionBoundTaskKey(components[0], components[1], components[2]);
        return true;
    }

    private static string EncodeComponent(string value)
    {
        var encoded = Convert.ToBase64String(StrictUtf8.GetBytes(value ?? string.Empty));
        return encoded.TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    private static bool TryDecodeComponent(string encoded, out string value)
    {
        value = string.Empty;
        if (encoded.Length == 0
            || encoded.Length % 4 == 1
            || encoded.Any(static character => !((character >= 'A' && character <= 'Z')
                || (character >= 'a' && character <= 'z')
                || (character >= '0' && character <= '9')
                || character is '-' or '_')))
        {
            return false;
        }

        try
        {
            var base64 = encoded.Replace('-', '+').Replace('_', '/');
            base64 = base64.PadRight(base64.Length + ((4 - base64.Length % 4) % 4), '=');
            value = StrictUtf8.GetString(Convert.FromBase64String(base64));
            return value.Length > 0 && string.Equals(EncodeComponent(value), encoded, StringComparison.Ordinal);
        }
        catch (Exception exception) when (exception is FormatException or DecoderFallbackException)
        {
            value = string.Empty;
            return false;
        }
    }
}

public sealed record TurnInlaySessionBoundTask(
    TurnInlaySessionBoundTaskKey TaskKey,
    TurnInlaySessionReference ChildSession,
    TurnInlayToolStatus Status,
    string? Title,
    string? Input,
    string? Output,
    string? ErrorText,
    DateTimeOffset Timestamp,
    TurnInlayTaskActivitySummary? ActivitySummary = null)
{
    public bool IsCompacted { get; init; }

    public TurnInlayTaskBindingAuthority Authority { get; init; } = TurnInlayTaskBindingAuthority.Inferred;

    public string? OriginAgent { get; init; }

    public TurnInlayTaskOriginAgentProvenance OriginAgentProvenance { get; init; } = TurnInlayTaskOriginAgentProvenance.Absent;

    public TurnInlayTaskInputAgentProvenance InputAgentProvenance { get; init; } = TurnInlayTaskInputAgentProvenance.Absent;

    public bool? OriginBackground { get; init; }

    public string? VerifiedDescription { get; init; }

    public TurnInlayTaskInputClassification InputClassification { get; init; } = TurnInlayTaskInputClassification.Unknown;

    public string ParentSessionId => TaskKey.ParentSessionId;

    public string SourceMessageId => TaskKey.SourceMessageId;

    public string ToolCallId => TaskKey.ToolCallId;

    public bool IsActive => Status is TurnInlayToolStatus.Pending or TurnInlayToolStatus.Running;

    public bool IsFinished => Status is TurnInlayToolStatus.Completed or TurnInlayToolStatus.Error;

    public bool CanNavigate => Authority == TurnInlayTaskBindingAuthority.ExactLiveOrigin
        && !string.IsNullOrWhiteSpace(OriginAgent);

    public bool CanPublishTaskEvents => Authority is TurnInlayTaskBindingAuthority.ExactLiveOrigin or TurnInlayTaskBindingAuthority.VerifiedCompletedReceipt
        && !string.IsNullOrWhiteSpace(OriginAgent)
        && InputClassification == TurnInlayTaskInputClassification.Fresh;
}

public sealed record TurnInlaySessionNavigationRequest(
    TurnInlaySessionReference Target,
    TurnInlaySessionNavigationDirection Direction,
    string? Source = null)
{
    public TurnInlayEditablePrompt? DraftSeed { get; init; }
}

public sealed record TurnInlaySessionCatalogQuery(string? SearchText = null, int? Limit = null);

public sealed record TurnInlaySessionCatalogItem(
    TurnInlaySessionReference Reference,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? UpdatedAt)
{
    public bool IsShared { get; init; }

    public Uri? ShareUri { get; init; }

    public string? WorkspacePath { get; init; }
}

public enum TurnInlaySessionCatalogInvalidationKind
{
    Unknown,
    SessionsChanged,
    ServerConnected,
}

public sealed class TurnInlaySessionCatalogInvalidatedEventArgs : EventArgs
{
    public TurnInlaySessionCatalogInvalidatedEventArgs(TurnInlaySessionCatalogInvalidationKind kind, string? sessionId = null)
    {
        Kind = kind;
        SessionId = sessionId;
    }

    public TurnInlaySessionCatalogInvalidationKind Kind { get; }

    public string? SessionId { get; }
}

public sealed record TurnInlayCompactionRegionDescriptor(
    string StartMessageId,
    DateTimeOffset StartCreatedAt,
    string MarkerId,
    DateTimeOffset MarkerCreatedAt,
    int PhysicalMessageCount,
    int SemanticMessageCount,
    string SummaryMessageId,
    string SummaryPreview)
{
    public string? PrecedingSummaryMessageId { get; init; }
}

public sealed record TurnInlayTranscriptBaseline(
    IReadOnlyList<TurnInlayCompactionRegionDescriptor> Regions)
{
    public IReadOnlyList<TurnInlayTranscriptSemanticRow> CurrentRows { get; init; } = Array.Empty<TurnInlayTranscriptSemanticRow>();

    public static TurnInlayTranscriptBaseline Empty { get; } = new(Array.Empty<TurnInlayCompactionRegionDescriptor>());
}

public enum TurnInlayCompactionRegionBodyStatus
{
    None,
    Loading,
    Complete,
    Error,
}

public sealed record TurnInlayCompactionRegionBody(
    TurnInlayCompactionRegionDescriptor? Descriptor,
    TurnInlayCompactionRegionBodyStatus Status,
    IReadOnlyList<TurnInlayMessage> Messages,
    string? Error = null)
{
    public IReadOnlyList<TurnInlayTranscriptSemanticRow> Rows { get; init; } = Array.Empty<TurnInlayTranscriptSemanticRow>();

    public TurnInlayTranscriptSemanticRow? PrecedingSummaryRow { get; init; }

    public static TurnInlayCompactionRegionBody Empty { get; } = new(
        null,
        TurnInlayCompactionRegionBodyStatus.None,
        Array.Empty<TurnInlayMessage>());
}

public enum TurnInlayTranscriptSemanticRowKind
{
    Ordinary,
    Replay,
    Working,
    Final,
    PrecedingSummary,
}

public sealed record TurnInlayTranscriptSemanticRow(
    string StableId,
    TurnInlayTranscriptSemanticRowKind Kind,
    TurnInlayMessage Message)
{
    public string? OwnerMarkerId { get; init; }

    public string? SourceMessageId { get; init; }
}

public enum TurnInlayTodoStatus
{
    Unknown,
    Pending,
    InProgress,
    Completed,
    Cancelled,
    Failed,
}

public enum TurnInlayTodoPriority
{
    Unknown,
    Low,
    Medium,
    High,
}

public sealed record TurnInlayTodoItem(string Content, TurnInlayTodoStatus Status, TurnInlayTodoPriority Priority)
{
    public string? RawStatus { get; init; }

    public string? RawPriority { get; init; }
}

public enum TurnInlayRuntimeActionKind
{
    Compact,
    Undo,
    Redo,
    Fork,
    Share,
    Unshare,
}

public sealed record TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind Kind, string DisplayName, bool RequiresHostPolicy = false)
{
    public string? Description { get; init; }

    public string? DisabledReason { get; init; }

    public Uri? ShareUri { get; init; }

    public IReadOnlyList<string> SupportedSourceMessageIds { get; init; } = Array.Empty<string>();

    public bool SupportsSourceMessage => SupportedSourceMessageIds.Count > 0;

    public bool IsDisabled => !string.IsNullOrWhiteSpace(DisabledReason);
}

public sealed record TurnInlayRuntimeActionResult(TurnInlayRuntimeActionKind Kind, string StatusText)
{
    public TurnInlayEditablePrompt? RestoredPrompt { get; init; }
    public string? Warning { get; init; }
    public TurnInlaySessionReference? SessionReference { get; init; }

    public Uri? ShareUri { get; init; }
}

public sealed record TurnInlayRuntimeActionInvocation(TurnInlayRuntimeActionKind Kind)
{
    public string? SourceSessionId { get; init; }
    public string? SourceMessageId { get; init; }
}

public sealed record TurnInlayDiagnosticItem(string Key, string Value);

public sealed record TurnInlayToolActivity(
    string CallId,
    string ToolName,
    TurnInlayToolStatus Status,
    string? Title,
    string? Summary,
    DateTimeOffset Timestamp)
{
    public string? SourceMessageId { get; init; }
}

public sealed record TurnInlayApprovalRequest(
    string RequestId,
    string SessionId,
    string Permission,
    IReadOnlyList<string> Patterns,
    string? ToolCallId,
    string? MessageId,
    IReadOnlyDictionary<string, string> Metadata)
{
    public IReadOnlyList<string> SavePatterns { get; init; } = Array.Empty<string>();
    public string? Explanation { get; init; }
    public string? ProjectId { get; init; }
    public bool IsChildOwned { get; init; }
    public bool CanAlwaysAllow => SavePatterns.Count > 0;
    internal TurnInlaySessionBoundTaskKey? RoutedTaskKey { get; init; }
    internal string? ChildPromptId { get; init; }
}

public sealed record TurnInlayApprovalDecision(
    string RequestId,
    TurnInlayApprovalReply Reply,
    string? Message = null);

public sealed record TurnInlayApprovalHistoryRecord(
    string RequestId,
    string SessionId,
    string Permission,
    IReadOnlyList<string> Patterns,
    string? ToolCallId,
    string? MessageId,
    TurnInlayApprovalRecordStatus Status,
    DateTimeOffset RecordedAtUtc)
{
    public TurnInlayApprovalReply? Reply { get; init; }

    public string? DecisionMessage { get; init; }

    public DateTimeOffset? ResolvedAtUtc { get; init; }
}

public sealed record TurnInlayQuestionOption(string Label, string Description)
{
    public string Value { get; init; } = Label;
}

public sealed record TurnInlayQuestionPrompt(
    string Header,
    string Question,
    IReadOnlyList<TurnInlayQuestionOption> Options,
    bool AllowsMultiple,
    bool AllowsCustomAnswer);

public sealed record TurnInlayQuestionRequest(
    string RequestId,
    string SessionId,
    IReadOnlyList<TurnInlayQuestionPrompt> Questions,
    string? ToolCallId,
    string? MessageId)
{
    internal TurnInlaySessionBoundTaskKey? RoutedTaskKey { get; init; }
    internal string? ChildPromptId { get; init; }
}

public sealed record TurnInlayQuestionResponse(
    string RequestId,
    IReadOnlyList<IReadOnlyList<string>> Answers);

public sealed record TurnInlayExternalOpenRequest(
    TurnInlayExternalOpenKind Kind,
    string Target,
    string? Title = null)
{
    public bool IsHostLocalRetainedCopy { get; init; }
    public string? SessionId { get; init; }

    /// <summary>Session execution directory captured at activation, or the configured workspace when unavailable. Host mapping may be required.</summary>
    public string? ExecutionDirectory { get; init; }

    public string? MessageId { get; init; }

    public string? MessagePartId { get; init; }

    public string? ToolCallId { get; init; }

    public string? SourceSurface { get; init; }

    public string? DisplayContext { get; init; }
}

public enum TurnInlaySnapshotCheckpointKind
{
    Workspace,
    File,
}

public sealed record TurnInlaySnapshotCheckpointReference(
    TurnInlaySnapshotCheckpointKind Kind,
    string Target,
    bool IsRelativeToWorkspace,
    string? MessageId);

public sealed record TurnInlaySnapshotNotice(string Code, string Message);

public sealed record TurnInlayTranscriptPresentationState(
    IReadOnlyList<TurnInlayTranscriptDetailExpansionState> DetailExpansionStates);

public sealed record TurnInlayTranscriptDetailExpansionState(
    string DetailKey,
    bool IsExpanded,
    DateTimeOffset UpdatedAtUtc);

public sealed record TurnInlaySessionSnapshot(
    int SchemaVersion,
    string SessionId,
    DateTimeOffset CapturedAtUtc,
    string WorkspacePath,
    TurnInlaySessionState CapturedState,
    TurnInlaySessionState RestoredState,
    string StatusText,
    string? LastError,
    TurnInlayModelSelection? PreferredModel,
    string? PreferredVariant,
    string? PreferredAgent,
    IReadOnlyList<TurnInlaySnapshotCheckpointReference> CheckpointReferences,
    IReadOnlyList<TurnInlaySnapshotNotice> RestoreNotices,
    string? Title = null)
{
    public const int CurrentSchemaVersion = 3;

    public TurnInlayTranscriptPresentationState? TranscriptPresentationState { get; init; }
}

public sealed record TurnInlaySessionCapabilities
{
    public bool SupportsModelSelection { get; init; }

    public bool SupportsVariantSelection { get; init; }

    public bool SupportsMarkdown { get; init; }

    public bool SupportsReasoning { get; init; }

    public bool SupportsCompactionMarkers { get; init; }

    public bool SupportsApprovalHandling { get; init; }

    public bool SupportsDiagnostics { get; init; }

    public bool SupportsMessageActions { get; init; }

    public bool SupportsAgentSelection { get; init; }

    public bool SupportsAgentMentions { get; init; }

    public bool SupportsFileMentions { get; init; }

    public bool SupportsSlashCommands { get; init; }

    public bool SupportsShellCommands { get; init; }

    public bool SupportsChildSessions { get; init; }

    public bool SupportsCompactionRecall { get; init; }

    public bool SupportsRuntimeActions { get; init; }

    public bool SupportsTaskProgress { get; init; }

    public bool SupportsStagedContext { get; init; }

    public bool SupportsVisibleContextHistory { get; init; }

    public bool SupportsSessionCatalog { get; init; }

    public bool SupportsActiveRunPromptFollowUp { get; init; }

    public TurnInlayRuntimeRouteSupport VisibleContextHistoryRouteState { get; init; } = TurnInlayRuntimeRouteSupport.Unknown;

    public TurnInlayRuntimeRouteSupport StagedContextRouteState { get; init; } = TurnInlayRuntimeRouteSupport.Unknown;

    public TurnInlayRuntimeRouteSupport CompactionRecallRouteState { get; init; } = TurnInlayRuntimeRouteSupport.Unknown;

    public TurnInlayRuntimeRouteSupport TaskProgressRouteState { get; init; } = TurnInlayRuntimeRouteSupport.Unknown;

    public TurnInlayRuntimeRouteSupport SessionCatalogRouteState { get; init; } = TurnInlayRuntimeRouteSupport.Unknown;

    public TurnInlayRuntimeRouteSupport ProviderCatalogRouteState { get; init; } = TurnInlayRuntimeRouteSupport.Unknown;

    public IReadOnlyList<TurnInlayModelOption> AvailableModels { get; init; } = Array.Empty<TurnInlayModelOption>();

    public TurnInlayModelSelection? CurrentModel { get; init; }

    public IReadOnlyList<string> AvailableVariants { get; init; } = Array.Empty<string>();

    public string? CurrentVariant { get; init; }

    public IReadOnlyList<TurnInlayAgentOption> AvailableAgents { get; init; } = Array.Empty<TurnInlayAgentOption>();

    public string? CurrentAgent { get; init; }

    public IReadOnlyList<TurnInlayCommandOption> AvailableCommands { get; init; } = Array.Empty<TurnInlayCommandOption>();
    public IReadOnlyList<TurnInlaySkillOption> AvailableSkills { get; init; } = Array.Empty<TurnInlaySkillOption>();

    public IReadOnlyList<TurnInlaySessionReference> ChildSessions { get; init; } = Array.Empty<TurnInlaySessionReference>();

    public IReadOnlyList<TurnInlayRuntimeActionOption> RuntimeActions { get; init; } = Array.Empty<TurnInlayRuntimeActionOption>();

    public IReadOnlyList<TurnInlayTodoItem> TodoItems { get; init; } = Array.Empty<TurnInlayTodoItem>();

    public static TurnInlaySessionCapabilities Empty { get; } = new();
}

public enum TurnInlayRuntimeRouteSupport
{
    Unknown = 0,
    Supported = 1,
    Unsupported = 2,
}

public sealed record TurnInlayMessageMetadata(TurnInlayModelSelection? Model, string? Agent)
{
    public TurnInlayNativeNotice? Notice { get; init; }
    public TurnInlayBackgroundResult? BackgroundResult { get; init; }

    // Set only from native inbox membership, including synthetic completion notices.
    public TurnInlayPendingInput? PendingInput { get; init; }

    public string? ParentMessageId { get; init; }

    public string? FinishReason { get; init; }

    public DateTimeOffset? CompletedAt { get; init; }

    public bool IsSummaryMessage { get; init; }

    public TurnInlayMessageFailure? Failure { get; init; }
}

public enum TurnInlayNativeNoticeKind { System, Synthetic, InstructionLoad, InstructionUpdate, Skill, AgentSwitch, ModelSwitch, LocationSwitch }

public sealed record TurnInlayNativeNotice(TurnInlayNativeNoticeKind Kind, string Label)
{
    public IReadOnlyList<string> InstructionSources { get; init; } = Array.Empty<string>();
    public string? SkillId { get; init; }
    public string? PreviousAgent { get; init; }
    public TurnInlayModelSelection? PreviousModel { get; init; }
    public string? Directory { get; init; }
    public string? PreviousDirectory { get; init; }
}

public sealed record TurnInlayMessageFailure(string Category, string Reason, bool IsInterrupted, int? StatusCode = null);

public enum TurnInlayRetryDisposition { Completed, Exhausted, Stopped, Interrupted, Failed }

public sealed record TurnInlayRetryMessagePart(
    string SourcePartId,
    int Attempt,
    int? MaxRetries,
    TurnInlayMessageFailure Failure,
    DateTimeOffset? ScheduledAt,
    DateTimeOffset? StartedAt,
    TurnInlayRetryDisposition? Disposition) : TurnInlayMessagePart
{
    public DateTimeOffset? RecordedAt { get; init; }
    public string? NextAttemptMessageId { get; init; }
    public TimeSpan? RetryWindow { get; init; }
}

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(TurnInlayTextMessagePart), "text")]
[JsonDerivedType(typeof(TurnInlayReasoningMessagePart), "reasoning")]
[JsonDerivedType(typeof(TurnInlayRetryMessagePart), "retry")]
[JsonDerivedType(typeof(TurnInlayCompactionMessagePart), "compaction")]
[JsonDerivedType(typeof(TurnInlayFileMessagePart), "file")]
[JsonDerivedType(typeof(TurnInlayToolMessagePart), "tool")]
[JsonDerivedType(typeof(TurnInlayChildSessionMessagePart), "child-session")]
[JsonDerivedType(typeof(TurnInlaySkillMessagePart), "skill")]
public abstract record TurnInlayMessagePart
{
    public TurnInlayContinuityProvenance? ServerProvenance { get; init; }
}

public enum TurnInlayContinuityProvenanceKind
{
    CompactionReplay = 0,
    CompactionContinuation = 1,
    SubtaskOutput = 2,
    SubtaskContinuation = 3,
}

public sealed record TurnInlayContinuityProvenance(
    TurnInlayContinuityProvenanceKind Kind,
    string OwnerMessageId)
{
    public string? SourceMessageId { get; init; }

    public string? TaskPartId { get; init; }
}

public sealed record TurnInlayTextMessagePart(string Text, TurnInlayTextFormat Format = TurnInlayTextFormat.PlainText) : TurnInlayMessagePart
{
    public bool IsSynthetic { get; init; }

    public IReadOnlyDictionary<string, string> Metadata { get; init; } = new Dictionary<string, string>();

    public bool IsCompactionContinue => ServerProvenance?.Kind == TurnInlayContinuityProvenanceKind.CompactionContinuation;

    public bool IsCompactionReplay => ServerProvenance?.Kind == TurnInlayContinuityProvenanceKind.CompactionReplay;

    public string? CompactionReplaySourceMessageId => IsCompactionReplay ? ServerProvenance?.SourceMessageId : null;

    public string? CompactionOwnerMarkerId => IsCompactionContinue || IsCompactionReplay
        ? ServerProvenance?.OwnerMessageId
        : null;
}

public sealed record TurnInlayReasoningMessagePart(string Text, TurnInlayTextFormat Format = TurnInlayTextFormat.PlainText) : TurnInlayMessagePart
{
    public DateTimeOffset? StartedAt { get; init; }

    public DateTimeOffset? CompletedAt { get; init; }
}

public sealed record TurnInlayCompactionMessagePart(bool IsAutomatic, bool IsOverflow) : TurnInlayMessagePart
{
    public string? MarkerId { get; init; }

    public string? TailStartMessageId { get; init; }
}

public sealed record TurnInlayFileMessagePart(string Target, string MimeType, string? FileName) : TurnInlayMessagePart
{
    public TurnInlayRetainedFile? RetainedFile { get; init; }
}

// Contents are native retained bytes, never an instruction to fetch the source again.
public sealed record TurnInlayRetainedFile(string? Base64, string MimeType, string? FileName)
{
    public string? SourceUri { get; init; }
    public string? Description { get; init; }
    public TurnInlayPromptMention? Mention { get; init; }
    public bool IsAvailable => Base64 is not null;
}

public sealed record TurnInlayPromptMention(string Text, int Start, int End);

public sealed record TurnInlayToolDisplayDescriptor(string? Header, string? Title, string? StatusText)
{
    public IReadOnlyList<TurnInlayToolDisplayDetailDescriptor> Details { get; init; } = Array.Empty<TurnInlayToolDisplayDetailDescriptor>();

    public TurnInlayToolPatchProgressDescriptor? PatchProgress { get; init; }
}

public sealed record TurnInlayToolDisplayDetailDescriptor(string Label, string Value);

public sealed record TurnInlayToolPatchProgressDescriptor(string? PhaseText, string? SummaryText)
{
    public IReadOnlyList<TurnInlayToolPatchProgressFileDescriptor> Files { get; init; } = Array.Empty<TurnInlayToolPatchProgressFileDescriptor>();
}

public sealed record TurnInlayToolPatchProgressFileDescriptor(string Path, string? Action, int? Additions, int? Deletions);

public sealed record TurnInlayToolPresentationFacts
{
    /// <summary>Maximum UTF-16 source code units inspected for each typed presentation string.</summary>
    public const int MaxStringSourceCodeUnits = TurnInlayTextNormalization.DefaultMaxSourceCodeUnits;

    /// <summary>Maximum normalized text elements retained for each typed presentation string.</summary>
    public const int MaxStringTextElements = 160;

    private string? _description;
    private string? _command;
    private string? _pattern;
    private string? _path;
    private string? _filePath;
    private string? _url;
    private string? _query;
    private string? _searchProvider;
    private string? _name;
    private string? _subagentType;
    private string? _taskChildSessionId;
    private string? _taskParentSessionId;
    private string? _taskMetadataTitle;
    private string? _taskMetadataDescription;
    private string? _taskMetadataAgent;
    private TurnInlayModelSelection? _taskMetadataModel;

    public string? Description
    {
        get => _description;
        init => _description = NormalizeString(value);
    }

    public string? Command
    {
        get => _command;
        init => _command = NormalizeString(value);
    }

    public string? Pattern
    {
        get => _pattern;
        init => _pattern = NormalizeString(value);
    }

    public string? Path
    {
        get => _path;
        init => _path = NormalizeString(value);
    }

    public string? FilePath
    {
        get => _filePath;
        init => _filePath = NormalizeString(value);
    }

    public string? Url
    {
        get => _url;
        init => _url = NormalizeString(value);
    }

    public string? Query
    {
        get => _query;
        init => _query = NormalizeString(value);
    }

    public string? SearchProvider
    {
        get => _searchProvider;
        init => _searchProvider = NormalizeString(value);
    }

    public string? Name
    {
        get => _name;
        init => _name = NormalizeString(value);
    }

    public string? SubagentType
    {
        get => _subagentType;
        init => _subagentType = NormalizeString(value);
    }

    public TurnInlayTaskInputAgentProvenance InputAgentProvenance { get; init; } = TurnInlayTaskInputAgentProvenance.Absent;

    public long? Offset { get; init; }

    public long? Limit { get; init; }

    public int? MatchCount { get; init; }

    public int? QuestionCount { get; init; }

    public bool? ReplaceAll { get; init; }

    public bool? Background { get; init; }

    public bool BackgroundMalformed { get; init; }

    public string? TaskChildSessionId
    {
        get => _taskChildSessionId;
        init => _taskChildSessionId = NormalizeString(value);
    }

    public string? TaskParentSessionId
    {
        get => _taskParentSessionId;
        init => _taskParentSessionId = NormalizeString(value);
    }

    public string? TaskMetadataTitle
    {
        get => _taskMetadataTitle;
        init => _taskMetadataTitle = NormalizeString(value);
    }

    public string? TaskMetadataDescription
    {
        get => _taskMetadataDescription;
        init => _taskMetadataDescription = NormalizeString(value);
    }

    public string? TaskMetadataAgent
    {
        get => _taskMetadataAgent;
        init => _taskMetadataAgent = NormalizeString(value);
    }

    public TurnInlayModelSelection? TaskMetadataModel
    {
        get => _taskMetadataModel;
        init => _taskMetadataModel = NormalizeModel(value);
    }

    public bool? TaskMetadataBackground { get; init; }

    public bool TaskMetadataMalformed { get; init; }

    public TurnInlayTaskInputClassification TaskInputClassification { get; init; } = TurnInlayTaskInputClassification.Unknown;

    internal static string? NormalizeString(string? value)
    {
        return TurnInlayTextNormalization.NormalizeSingleLine(
            value,
            MaxStringTextElements,
            MaxStringSourceCodeUnits);
    }

    private static TurnInlayModelSelection? NormalizeModel(TurnInlayModelSelection? model)
    {
        return model is null
            ? null
            : new TurnInlayModelSelection(
                NormalizeString(model.ProviderId) ?? string.Empty,
                NormalizeString(model.ModelId) ?? string.Empty,
                NormalizeString(model.Variant));
    }
}

public sealed record TurnInlayToolMessagePart(
    string CallId,
    string ToolName,
    TurnInlayToolStatus Status,
    string? Title,
    string? Summary,
    string? ErrorText) : TurnInlayMessagePart
{
    public IReadOnlyList<TurnInlayMessagePart> ResultContent { get; init; } = Array.Empty<TurnInlayMessagePart>();
    public string? Input { get; init; }

    public IReadOnlyDictionary<string, string> Details { get; init; } = new Dictionary<string, string>();

    public TurnInlayToolDisplayDescriptor? DisplayDescriptor { get; init; }

    [JsonIgnore]
    public TurnInlayToolPresentationFacts? PresentationFacts { get; init; }
}

public sealed record TurnInlayChildSessionMessagePart(TurnInlaySessionReference Reference) : TurnInlayMessagePart;

public sealed record TurnInlaySkillMessagePart(string Id, string Name, TurnInlayPromptMention? Mention) : TurnInlayMessagePart;

public sealed record TurnInlayMessage(
    string Id,
    TurnInlayMessageRole Role,
    DateTimeOffset CreatedAt,
    IReadOnlyList<TurnInlayMessagePart> Parts,
    TurnInlayMessageMetadata Metadata,
    IReadOnlyList<TurnInlayDiagnosticItem> Diagnostics,
    TurnInlayMessageActionAvailability AvailableActions)
{
    public bool HasMarkdownContent => Parts.Any(part => part switch
    {
        TurnInlayTextMessagePart text => text.Format == TurnInlayTextFormat.Markdown,
        TurnInlayReasoningMessagePart reasoning => reasoning.Format == TurnInlayTextFormat.Markdown,
        _ => false,
    });

    public bool HasReasoning => Parts.OfType<TurnInlayReasoningMessagePart>().Any();

    public bool HasCompactionMarker => Parts.OfType<TurnInlayCompactionMessagePart>().Any();
}

public sealed record TurnInlayPromptAttachment(string Url, string MimeType, string? FileName)
{
    public string? SourceUri { get; init; }
    public bool IsHostLocal { get; init; }
    public string? Description { get; init; }
}

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(TurnInlayPromptTextPart), "text")]
[JsonDerivedType(typeof(TurnInlayPromptFilePart), "file")]
[JsonDerivedType(typeof(TurnInlayPromptAgentMentionPart), "agent")]
[JsonDerivedType(typeof(TurnInlayPromptSkillPart), "skill")]
public abstract record TurnInlayPromptPart;

public sealed record TurnInlayPromptTextPart(string Text) : TurnInlayPromptPart;

public sealed record TurnInlayPromptFilePart(string Url, string MimeType, string? FileName) : TurnInlayPromptPart
{
    public string? SourceUri { get; init; }
    public bool IsHostLocal { get; init; }
    public string? Description { get; init; }
    public TurnInlayPromptMention? Mention { get; init; }
}

public sealed record TurnInlayPromptAgentMentionPart(string AgentName, TurnInlayPromptMention? Mention = null) : TurnInlayPromptPart;

public sealed record TurnInlayPromptSkillPart(string Id, TurnInlayPromptMention? Mention = null) : TurnInlayPromptPart;
public sealed record TurnInlaySkillOption(string Id, string Name, string? Description);

public sealed record TurnInlayPromptSubmission(string Text, IReadOnlyList<TurnInlayPromptAttachment> Attachments)
{
    public TurnInlayPromptDelivery Delivery { get; init; } = TurnInlayPromptDelivery.Steer;

    public IReadOnlyList<TurnInlayPromptPart> Parts { get; init; } = Array.Empty<TurnInlayPromptPart>();

    public string? Agent { get; init; }

    public TurnInlayModelSelection? Model { get; init; }

    public string? Variant { get; init; }

    public bool HasContent => !string.IsNullOrWhiteSpace(Text)
                              || Attachments is { Count: > 0 }
                              || Parts is { Count: > 0 };
}

public enum TurnInlayPromptDelivery { Steer, Queue }

public enum TurnInlayPendingInputStatus { Starting, Steering, Stranded, Queued }

public sealed record TurnInlayPendingInput(string Id, TurnInlayPromptDelivery Delivery, TurnInlayPendingInputStatus Status, string Kind);

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface ITurnInlayPendingInputSession
{
    IReadOnlyList<TurnInlayPendingInput> PendingInputs { get; }
    Task CancelPendingInputAsync(string id, CancellationToken cancellationToken = default);
    Task SetPendingInputDeliveryAsync(string id, TurnInlayPromptDelivery delivery, CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public sealed record TurnInlayStagedContext(string Text)
{
    public string? Id { get; init; }

    public string? Label { get; init; }
}

public sealed record TurnInlayVisibleContext(string Text)
{
    public string? Label { get; init; }

    public string? Agent { get; init; }

    public TurnInlayModelSelection? Model { get; init; }

    public string? Variant { get; init; }
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public sealed record TurnInlayStagedContextStatus(int Count, long ByteCount, long EstimatedTokenCount)
{
    public static TurnInlayStagedContextStatus Empty { get; } = new(0, 0, 0);

    public bool HasPendingContext => Count > 0 && (ByteCount > 0 || EstimatedTokenCount > 0);
}

public sealed record TurnInlayFileMentionOption(string Path, string Display, bool IsDirectory);

public sealed record TurnInlayCommandInvocation(string Name, string Arguments)
{
    public string? Agent { get; init; }

    public TurnInlayModelSelection? Model { get; init; }

    public string? Variant { get; init; }

    public IReadOnlyList<TurnInlayPromptPart> Parts { get; init; } = Array.Empty<TurnInlayPromptPart>();
}

public sealed record TurnInlayShellCommandInvocation(string Command)
{
    public string? Agent { get; init; }

    public TurnInlayModelSelection? Model { get; init; }
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public sealed class TurnInlaySessionChangedEventArgs : EventArgs
{
    public TurnInlaySessionChangedEventArgs(TurnInlaySessionChangeKind kind)
    {
        Kind = kind;
    }

    public TurnInlaySessionChangeKind Kind { get; }

    public bool HasChange(TurnInlaySessionChangeKind kind)
    {
        return kind != TurnInlaySessionChangeKind.None && Kind.HasFlag(kind);
    }
}

public interface ITurnInlayHostBridge
{
    Task<TurnInlayApprovalDecision> RequestApprovalAsync(
        TurnInlayApprovalRequest request,
        CancellationToken cancellationToken = default);

    Task<TurnInlayQuestionResponse> RequestQuestionAsync(
        TurnInlayQuestionRequest request,
        CancellationToken cancellationToken = default);

    Task OpenExternalAsync(
        TurnInlayExternalOpenRequest request,
        CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public sealed record TurnInlayTranscriptInput(
    string SessionId,
    IReadOnlyList<TurnInlayMessage> Messages,
    TurnInlaySessionState State,
    TurnInlaySessionCapabilities Capabilities)
{
    public TurnInlayTranscriptBaseline? Baseline { get; init; }
    public TurnInlayCompactionRegionBody SelectedRegion { get; init; } = TurnInlayCompactionRegionBody.Empty;
    public IReadOnlySet<string> RetiredOwnerIds { get; init; } = new HashSet<string>(StringComparer.Ordinal);
    public IReadOnlyList<TurnInlayTodoItem> TodoItems { get; init; } = [];
    public IReadOnlyList<TurnInlayChildTaskLifecycle> ChildTasks { get; init; } = [];
    public IReadOnlyDictionary<TurnInlaySessionBoundTaskKey, TurnInlayTaskActivitySummary> ChildTaskActivity { get; init; }
        = new Dictionary<TurnInlaySessionBoundTaskKey, TurnInlayTaskActivitySummary>();
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface ITurnInlaySession : IAsyncDisposable
{
    string SessionId { get; }

    /// <summary>Current absolute execution directory in the runtime's filesystem, independent of the host workspace; null when unavailable.</summary>
    string? ExecutionDirectory { get; }

    string? Title { get; }

    TurnInlaySessionState State { get; }

    string StatusText { get; }

    bool IsBusy { get; }

    bool CanCancel { get; }

    string? LastError { get; }

    IReadOnlyList<TurnInlayMessage> Messages { get; }

    /// <summary>Captures transcript dependencies together under the producer's synchronization. Returned source collections must not be mutated.</summary>
    TurnInlayTranscriptInput CaptureTranscriptInput();

    IReadOnlyList<TurnInlayToolActivity> ToolActivities { get; }

    TurnInlayApprovalRequest? PendingApproval { get; }

    TurnInlayQuestionRequest? PendingQuestion { get; }

    TurnInlaySessionCapabilities Capabilities { get; }

    event EventHandler<TurnInlaySessionChangedEventArgs>? Changed;

    Task InitializeAsync(CancellationToken cancellationToken = default);

    Task SubmitAsync(string text, CancellationToken cancellationToken = default);

    Task CancelAsync(CancellationToken cancellationToken = default);

    Task RetryLastTurnAsync(CancellationToken cancellationToken = default);

    Task SetModelAsync(TurnInlayModelSelection selection, CancellationToken cancellationToken = default);

    Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default);

    Task RespondToApprovalAsync(TurnInlayApprovalDecision decision, CancellationToken cancellationToken = default);

    Task RespondToQuestionAsync(TurnInlayQuestionResponse response, CancellationToken cancellationToken = default);

    Task RejectQuestionAsync(string requestId, CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface ITurnInlayApprovalHistorySession
{
    IReadOnlyList<TurnInlayApprovalHistoryRecord> ApprovalHistory { get; }

    Task<IReadOnlyList<TurnInlayApprovalHistoryRecord>> LoadApprovalHistoryAsync(CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface ITurnInlayRoutedPendingInteractionSession
{
    TurnInlayApprovalRequest? RoutedPendingApproval { get; }

    TurnInlayQuestionRequest? RoutedPendingQuestion { get; }

    Task RespondToRoutedApprovalAsync(
        TurnInlayApprovalRequest request,
        TurnInlayApprovalDecision decision,
        CancellationToken cancellationToken = default);

    Task RespondToRoutedQuestionAsync(
        TurnInlayQuestionRequest request,
        TurnInlayQuestionResponse response,
        CancellationToken cancellationToken = default);

    Task RejectRoutedQuestionAsync(
        TurnInlayQuestionRequest request,
        CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface ITurnInlayPromptSubmissionSession
{
    Task SubmitAsync(TurnInlayPromptSubmission submission, CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface ITurnInlayActiveRunPromptSession
{
    bool CanSubmitActiveRunPrompt { get; }

    Task SubmitActiveRunPromptAsync(TurnInlayPromptSubmission submission, CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface ITurnInlayStagedContextSession
{
    Task StageContextAsync(TurnInlayStagedContext context, CancellationToken cancellationToken = default);

    Task ClearStagedContextAsync(string? contextId = null, CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface ITurnInlayStagedContextStatusSession
{
    TurnInlayStagedContextStatus StagedContextStatus { get; }
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface ITurnInlayVisibleContextSession
{
    Task AppendVisibleContextAsync(TurnInlayVisibleContext context, CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface ITurnInlayAgentSession
{
    Task SetAgentAsync(string agentName, CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface ITurnInlayCommandSession
{
    Task ExecuteCommandAsync(TurnInlayCommandInvocation invocation, CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface ITurnInlayShellCommandSession
{
    Task ExecuteShellCommandAsync(TurnInlayShellCommandInvocation invocation, CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface ITurnInlayFileMentionSession
{
    Task<IReadOnlyList<TurnInlayFileMentionOption>> SearchFilesAsync(
        string query,
        bool includeDirectories = true,
        int limit = 50,
        CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface ITurnInlayConversationLifecycleSession
{
    Task StartNewConversationAsync(CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface ITurnInlaySessionCatalogSession
{
    event EventHandler<TurnInlaySessionCatalogInvalidatedEventArgs>? SessionCatalogInvalidated;

    Task<IReadOnlyList<TurnInlaySessionCatalogItem>> ListSessionsAsync(
        TurnInlaySessionCatalogQuery? query = null,
        CancellationToken cancellationToken = default);

    Task<TurnInlaySessionCatalogItem?> GetSessionAsync(
        string sessionId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TurnInlaySessionReference>> ListChildSessionsAsync(
        string sessionId,
        CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface ITurnInlayChildTaskLifecycleSession
{
    IReadOnlyList<TurnInlayChildTaskLifecycle> ChildTaskLifecycles { get; }
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface ITurnInlayChildTaskActivitySession
{
    IReadOnlyDictionary<TurnInlaySessionBoundTaskKey, TurnInlayTaskActivitySummary> ChildTaskActivitySummaries { get; }
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface ITurnInlayTranscriptHistorySession
{
    TurnInlayTranscriptBaseline TranscriptBaseline { get; }

    TurnInlayCompactionRegionBody SelectedCompactionRegion { get; }

    IReadOnlySet<string> PhysicallyRetiredTranscriptOwnerIds { get; }

    void AttachTranscriptPresentation(object owner);

    void DetachTranscriptPresentation(object owner);

    Task SelectCompactionRegionAsync(
        TurnInlayCompactionRegionDescriptor? descriptor,
        CancellationToken cancellationToken = default);

    Task DrainPresentationAsync(CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface ITurnInlayRuntimeActionSession
{
    Task<TurnInlayRuntimeActionResult> ExecuteRuntimeActionAsync(
        TurnInlayRuntimeActionKind action,
        CancellationToken cancellationToken = default);

    Task<TurnInlayRuntimeActionResult> ExecuteRuntimeActionAsync(
        TurnInlayRuntimeActionInvocation invocation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        return ExecuteRuntimeActionAsync(invocation.Kind, cancellationToken);
    }
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface ITurnInlayTaskProgressSession
{
    IReadOnlyList<TurnInlayTodoItem> TodoItems { get; }
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface ITurnInlaySnapshotSession
{
    Task<TurnInlaySessionSnapshot> ExportSnapshotAsync(CancellationToken cancellationToken = default);

    Task ImportSnapshotAsync(TurnInlaySessionSnapshot snapshot, CancellationToken cancellationToken = default);
}
