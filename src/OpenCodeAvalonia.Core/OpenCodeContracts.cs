using System.ComponentModel;
using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;

namespace OpenCodeAvalonia.Core;

public sealed record OpenCodeRuntimeConfiguration
{
    public required string WorkspacePath { get; init; }

    public string? ExistingSessionId { get; init; }

    public bool CreateSessionOnStart { get; init; }

    public bool RestoreLatestAutosaveOnStart { get; init; } = true;

    public string? SessionTitle { get; init; }

    public Uri? ServerEndpoint { get; init; }

    public string? ServerWorkspacePath { get; init; }

    public OpenCodeRuntimeAcquisitionKind AcquisitionKind { get; init; } = OpenCodeRuntimeAcquisitionKind.BuiltInCurrentRid;

    public OpenCodeRuntimeExecutionTarget? ExecutionTarget { get; init; }

    public string Hostname { get; init; } = "127.0.0.1";

    public int Port { get; init; }

    public bool PureMode { get; init; }

    public string? PreferredAgent { get; init; }

    public OpenCodeModelSelection? PreferredModel { get; init; }

    public string? CompactionIncidentDiagnosticsRoot { get; init; }
}

public enum OpenCodeRuntimeAcquisitionKind
{
    BuiltInCurrentRid,
    ManagedWsl,
    ExternalEndpoint,
}

public enum OpenCodeRuntimeTargetKind
{
    CurrentProcess,
    WslDistro,
}

public sealed record OpenCodeRuntimeExecutionTarget(
    OpenCodeRuntimeTargetKind Kind,
    string? Authority = null,
    string? WorkspacePath = null);

public sealed record OpenCodePersistenceOptions
{
    public bool Enabled { get; init; }

    public bool AutosaveEnabled { get; init; }

    public int MaxAutosaveSnapshots { get; init; } = 1;

    public static OpenCodePersistenceOptions Disabled { get; } = new();
}

public sealed record OpenCodeFeatureToggles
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

    public static OpenCodeFeatureToggles Default { get; } = new();
}

public enum OpenCodeSessionState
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
public enum OpenCodeSessionChangeKind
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

public enum OpenCodeMessageRole
{
    User,
    Assistant,
    System,
    Tool,
}

public enum OpenCodeToolStatus
{
    Pending,
    Running,
    Completed,
    Error,
}

public enum OpenCodeApprovalReply
{
    Once,
    Always,
    Reject,
}

public enum OpenCodeApprovalRecordStatus
{
    Pending,
    AllowedOnce,
    AlwaysAllowed,
    Rejected,
}

public enum OpenCodeExternalOpenKind
{
    File,
    Url,
}

public enum OpenCodeTextFormat
{
    PlainText,
    Markdown,
}

[Flags]
public enum OpenCodeMessageActionAvailability
{
    None = 0,
    Copy = 1,
    Retry = 2,
    OpenExternal = 4,
}

public sealed record OpenCodeModelSelection(string ProviderId, string ModelId, string? Variant = null)
{
    public override string ToString()
    {
        return string.IsNullOrWhiteSpace(Variant)
            ? $"{ProviderId}/{ModelId}"
            : $"{ProviderId}/{ModelId} ({Variant})";
    }
}

public sealed record OpenCodeRunTarget(OpenCodeModelSelection Model, string? Agent = null);

public sealed record OpenCodeModelOption(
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

public enum OpenCodeAgentMode
{
    Primary,
    Subagent,
    All,
}

public sealed record OpenCodeAgentOption(
    string Name,
    string? Description,
    OpenCodeAgentMode Mode,
    bool IsNative,
    bool IsHidden)
{
    public string? Color { get; init; }

    public OpenCodeModelSelection? DefaultModel { get; init; }

    public string? DefaultVariant { get; init; }

    public bool IsPrimarySelectable => !IsHidden && Mode != OpenCodeAgentMode.Subagent;

    public bool IsMentionable => !IsHidden && Mode != OpenCodeAgentMode.Primary;
}

public enum OpenCodeCommandSource
{
    RuntimeCommand,
    Mcp,
    Skill,
}

public sealed record OpenCodeCommandOption(
    string Name,
    string? Description,
    OpenCodeCommandSource Source)
{
    public string? Agent { get; init; }

    public string? Model { get; init; }

    public bool? RunsAsSubtask { get; init; }

    public IReadOnlyList<string> Hints { get; init; } = Array.Empty<string>();

    public string? DisabledReason { get; init; }

    public bool IsDisabled => !string.IsNullOrWhiteSpace(DisabledReason);
}

public enum OpenCodeSessionNavigationDirection
{
    Specific,
    Parent,
    FirstChild,
    NextChild,
    PreviousChild,
}

public sealed record OpenCodeSessionReference(
    string SessionId,
    string? ParentSessionId,
    string? Title,
    string? Description,
    string? Agent,
    OpenCodeModelSelection? Model,
    string? SourceMessageId,
    string? SourceToolCallId)
{
    public string DisplayTitle => string.IsNullOrWhiteSpace(Title) ? SessionId : Title.Trim();

    [JsonIgnore]
    [EditorBrowsable(EditorBrowsableState.Never)]
    public OpenCodeTaskOrigin? TaskOrigin { get; init; }

    [JsonIgnore]
    [EditorBrowsable(EditorBrowsableState.Never)]
    public bool TaskOriginAmbiguous { get; init; }
}

public enum OpenCodeTaskBindingAuthority
{
    Inferred,
    ExactLiveOrigin,
    VerifiedCompletedReceipt,
}

public enum OpenCodeTaskInputClassification
{
    Unknown,
    Fresh,
    Supplied,
    Malformed,
    Ambiguous,
}

public enum OpenCodeTaskOriginAgentProvenance
{
    Absent,
    Valid,
    Malformed,
}

public enum OpenCodeTaskInputAgentProvenance
{
    Absent,
    Valid,
    Malformed,
}

public sealed record OpenCodeTaskOrigin(
    string ParentSessionId,
    string SourceMessageId,
    string ToolCallId,
    string ChildSessionId,
    string? Agent,
    bool Background)
{
    internal string? ChildTurnMessageId { get; init; }

    public OpenCodeTaskOriginAgentProvenance AgentProvenance { get; init; } = string.IsNullOrWhiteSpace(Agent)
        ? OpenCodeTaskOriginAgentProvenance.Absent
        : OpenCodeTaskOriginAgentProvenance.Valid;
}

public sealed record OpenCodeChildTaskLifecycle(
    OpenCodeSessionReference ChildSession,
    string ParentSessionId,
    string SourceMessageId,
    string ToolCallId,
    OpenCodeToolStatus Status,
    DateTimeOffset Timestamp)
{
    internal string? ChildTurnMessageId { get; init; }

    internal bool InvocationActivityAuthorized { get; init; }

    public OpenCodeTaskBindingAuthority Authority { get; init; } = OpenCodeTaskBindingAuthority.Inferred;

    public string? OriginAgent { get; init; }

    public OpenCodeTaskOriginAgentProvenance OriginAgentProvenance { get; init; } = OpenCodeTaskOriginAgentProvenance.Absent;

    public bool? OriginBackground { get; init; }

    public string? VerifiedDescription { get; init; }

    public OpenCodeTaskInputClassification InputClassification { get; init; } = OpenCodeTaskInputClassification.Unknown;

    public OpenCodeTaskInputAgentProvenance InputAgentProvenance { get; init; } = OpenCodeTaskInputAgentProvenance.Absent;

    public bool IsActive => Status is OpenCodeToolStatus.Pending or OpenCodeToolStatus.Running;

    public bool IsFinished => Status is OpenCodeToolStatus.Completed or OpenCodeToolStatus.Error;

    public bool IsExactLiveOrigin => Authority == OpenCodeTaskBindingAuthority.ExactLiveOrigin;

    public bool IsVerifiedCompletedReceipt => Authority == OpenCodeTaskBindingAuthority.VerifiedCompletedReceipt;

    public bool IsFreshForegroundInvocation => IsExactLiveOrigin
        && !string.IsNullOrWhiteSpace(OriginAgent)
        && OriginBackground == false
        && InputClassification == OpenCodeTaskInputClassification.Fresh;
}

public enum OpenCodeTaskActivitySummaryKind
{
    Tool,
    Retry,
    ToolCallCount,
    FinalSummary,
}

public sealed record OpenCodeTaskActivitySummary(
    string ToolName,
    OpenCodeToolStatus Status,
    string? Title,
    DateTimeOffset Timestamp)
{
    private const int MaxSingleLineTextLength = 160;

    private readonly string _toolName = NormalizeSingleLineText(ToolName) ?? string.Empty;

    private readonly string? _title = NormalizeSingleLineText(Title);

    public string ToolName
    {
        get => _toolName;
        init => _toolName = NormalizeSingleLineText(value) ?? string.Empty;
    }

    public string? Title
    {
        get => _title;
        init => _title = NormalizeSingleLineText(value);
    }

    public OpenCodeTaskActivitySummaryKind Kind { get; init; } = OpenCodeTaskActivitySummaryKind.Tool;

    public int? ToolCallCount { get; init; }

    public TimeSpan? Duration { get; init; }

    public int? RetryAttempt { get; init; }

    private static string? NormalizeSingleLineText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var builder = new StringBuilder(value.Length);
        var pendingSpace = false;
        foreach (var rune in value.EnumerateRunes())
        {
            if (Rune.IsWhiteSpace(rune))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            var category = Rune.GetUnicodeCategory(rune);
            if (category == UnicodeCategory.Control)
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (category == UnicodeCategory.Format)
            {
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(rune.ToString());
        }

        var normalized = builder.ToString().Trim();
        if (normalized.Length == 0)
        {
            return null;
        }

        var indexes = StringInfo.ParseCombiningCharacters(normalized);
        if (indexes.Length <= MaxSingleLineTextLength)
        {
            return normalized;
        }

        var end = indexes[MaxSingleLineTextLength - 1];
        return normalized[..end].TrimEnd() + "…";
    }
}

public sealed record OpenCodeSessionBoundTaskKey(
    string ParentSessionId,
    string SourceMessageId,
    string ToolCallId)
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public string StableId => $"v2:{EncodeComponent(ParentSessionId)}.{EncodeComponent(SourceMessageId)}.{EncodeComponent(ToolCallId)}";

    [EditorBrowsable(EditorBrowsableState.Never)]
    public string LegacyStableId => $"{ParentSessionId}\u001f{SourceMessageId}\u001f{ToolCallId}";

    public static bool TryParseStableId(string? value, out OpenCodeSessionBoundTaskKey key)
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

        key = new OpenCodeSessionBoundTaskKey(parentSessionId, sourceMessageId, toolCallId);
        return true;
    }

    [EditorBrowsable(EditorBrowsableState.Never)]
    public static bool TryParseLegacyStableId(string? value, out OpenCodeSessionBoundTaskKey key)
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

        key = new OpenCodeSessionBoundTaskKey(components[0], components[1], components[2]);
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

public sealed record OpenCodeSessionBoundTask(
    OpenCodeSessionBoundTaskKey TaskKey,
    OpenCodeSessionReference ChildSession,
    OpenCodeToolStatus Status,
    string? Title,
    string? Input,
    string? Output,
    string? ErrorText,
    DateTimeOffset Timestamp,
    OpenCodeTaskActivitySummary? ActivitySummary = null)
{
    internal string? ChildTurnMessageId { get; init; }

    internal bool InvocationActivityAuthorized { get; init; }

    public OpenCodeTaskBindingAuthority Authority { get; init; } = OpenCodeTaskBindingAuthority.Inferred;

    public string? OriginAgent { get; init; }

    public OpenCodeTaskOriginAgentProvenance OriginAgentProvenance { get; init; } = OpenCodeTaskOriginAgentProvenance.Absent;

    public OpenCodeTaskInputAgentProvenance InputAgentProvenance { get; init; } = OpenCodeTaskInputAgentProvenance.Absent;

    public bool? OriginBackground { get; init; }

    public string? VerifiedDescription { get; init; }

    public OpenCodeTaskInputClassification InputClassification { get; init; } = OpenCodeTaskInputClassification.Unknown;

    public string ParentSessionId => TaskKey.ParentSessionId;

    public string SourceMessageId => TaskKey.SourceMessageId;

    public string ToolCallId => TaskKey.ToolCallId;

    public bool IsActive => Status is OpenCodeToolStatus.Pending or OpenCodeToolStatus.Running;

    public bool IsFinished => Status is OpenCodeToolStatus.Completed or OpenCodeToolStatus.Error;

    public bool CanNavigate => Authority == OpenCodeTaskBindingAuthority.ExactLiveOrigin
        && !string.IsNullOrWhiteSpace(OriginAgent)
        && OriginBackground == false;

    internal bool CanPublishInvocationActivity => Authority is OpenCodeTaskBindingAuthority.ExactLiveOrigin or OpenCodeTaskBindingAuthority.VerifiedCompletedReceipt
        && !string.IsNullOrWhiteSpace(OriginAgent)
        && OriginBackground == false
        && (InputClassification == OpenCodeTaskInputClassification.Fresh
            || InputClassification == OpenCodeTaskInputClassification.Supplied && InvocationActivityAuthorized);

    public bool CanPublishTaskEvents => Authority is OpenCodeTaskBindingAuthority.ExactLiveOrigin or OpenCodeTaskBindingAuthority.VerifiedCompletedReceipt
        && !string.IsNullOrWhiteSpace(OriginAgent)
        && OriginBackground == false
        && InputClassification == OpenCodeTaskInputClassification.Fresh;
}

public sealed record OpenCodeSessionNavigationRequest(
    OpenCodeSessionReference Target,
    OpenCodeSessionNavigationDirection Direction,
    string? Source = null);

public sealed record OpenCodeSessionCatalogQuery(string? SearchText = null, int? Limit = null);

public sealed record OpenCodeSessionCatalogItem(
    OpenCodeSessionReference Reference,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? UpdatedAt)
{
    public bool IsShared { get; init; }

    public Uri? ShareUri { get; init; }

    public string? WorkspacePath { get; init; }
}

public enum OpenCodeSessionCatalogInvalidationKind
{
    Unknown,
    SessionsChanged,
    ServerConnected,
}

public sealed class OpenCodeSessionCatalogInvalidatedEventArgs : EventArgs
{
    public OpenCodeSessionCatalogInvalidatedEventArgs(OpenCodeSessionCatalogInvalidationKind kind, string? sessionId = null)
    {
        Kind = kind;
        SessionId = sessionId;
    }

    public OpenCodeSessionCatalogInvalidationKind Kind { get; }

    public string? SessionId { get; }
}

public sealed record OpenCodeCompactionRangeReference(
    string MarkerId,
    string? TailStartMessageId = null,
    string? SourceMessageId = null);

public enum OpenCodeTranscriptWindowStatus
{
    Complete,
    IndexRequired,
    Indexing,
    IndexFailed,
    Stale,
    RevertUnrepresentable,
    TooLarge,
}

public enum OpenCodeCompactedTranscriptRangeStatus
{
    Complete,
    Stale,
    Unavailable,
    TooLarge,
}

public sealed record OpenCodeTranscriptWindowCounts(
    int DescriptorCount,
    int MessageCount,
    int PartCount,
    int TextCodeUnits,
    int DecodedBytes)
{
    public int TurnCount { get; init; }

    public int TurnIdentityCount { get; init; }

    public int TurnTextCodeUnits { get; init; }

    public int TurnDecodedBytes { get; init; }
}

public sealed record OpenCodeCompactionArchiveDescriptor(
    string ArchiveId,
    string ArchiveRevision,
    string MarkerId,
    string? TailStartMessageId,
    string SourceMessageId,
    string SummaryMessageId,
    string SummaryPreview,
    int MessageCount,
    int PartCount,
    int TextCodeUnits,
    int DecodedBytes)
{
    public string? PrecedingSummaryMessageId { get; init; }

    public string? PrecedingSummaryMarkerId { get; init; }
}

public sealed record OpenCodeTranscriptWindow(
    OpenCodeTranscriptWindowStatus Status,
    string SessionId,
    string? SourceGeneration,
    string? WindowRevision,
    string? TailStartMessageId,
    IReadOnlyList<OpenCodeCompactionArchiveDescriptor> ArchiveDescriptors,
    IReadOnlyList<OpenCodeMessage> Tail,
    OpenCodeTranscriptWindowCounts Counts)
{
    public static OpenCodeTranscriptWindow Empty(string sessionId, OpenCodeTranscriptWindowStatus status = OpenCodeTranscriptWindowStatus.Stale)
    {
        return new OpenCodeTranscriptWindow(
            status,
            sessionId,
            null,
            null,
            null,
            Array.Empty<OpenCodeCompactionArchiveDescriptor>(),
            Array.Empty<OpenCodeMessage>(),
            new OpenCodeTranscriptWindowCounts(0, 0, 0, 0, 0));
    }

    public bool IsArchiveEligible => Status == OpenCodeTranscriptWindowStatus.Complete
                                     && !string.IsNullOrWhiteSpace(SourceGeneration)
                                     && !string.IsNullOrWhiteSpace(WindowRevision);
}

public sealed record OpenCodeCompactedTranscriptRange(
    OpenCodeCompactionRangeReference Reference,
    IReadOnlyList<OpenCodeMessage> Messages,
    bool IsComplete,
    string? Notice = null)
{
    public OpenCodeCompactedTranscriptRangeStatus Status { get; init; } = IsComplete
        ? OpenCodeCompactedTranscriptRangeStatus.Complete
        : OpenCodeCompactedTranscriptRangeStatus.Unavailable;

    public string? SourceGeneration { get; init; }

    public string? ArchiveId { get; init; }

    public string? ArchiveRevision { get; init; }

    public OpenCodeMessage? PrecedingSummaryMessage { get; init; }

    public IReadOnlyList<OpenCodeTranscriptWorkBoundary> WorkBoundaries { get; init; } = Array.Empty<OpenCodeTranscriptWorkBoundary>();
}


public sealed record OpenCodeCompactionRegionDescriptor(
    string StartMessageId,
    string MarkerId,
    string EndExclusiveCursor,
    int PhysicalMessageCount,
    int SemanticMessageCount,
    int PartCount,
    string SummaryMessageId,
    string SummaryPreview)
{
    public string? PrecedingSummaryMessageId { get; init; }
}

public sealed record OpenCodeTranscriptBaseline(
    IReadOnlyList<OpenCodeCompactionRegionDescriptor> Regions,
    IReadOnlyList<OpenCodeMessage> CurrentMessages)
{
    public static OpenCodeTranscriptBaseline Empty { get; } = new(
        Array.Empty<OpenCodeCompactionRegionDescriptor>(),
        Array.Empty<OpenCodeMessage>());
}

public enum OpenCodeCompactionRegionBodyStatus
{
    None,
    Loading,
    Complete,
    Error,
}

public sealed record OpenCodeCompactionRegionBody(
    OpenCodeCompactionRegionDescriptor? Descriptor,
    OpenCodeCompactionRegionBodyStatus Status,
    IReadOnlyList<OpenCodeMessage> Messages,
    string? Error = null)
{
    public OpenCodeMessage? PrecedingSummaryMessage { get; init; }

    public IReadOnlyList<OpenCodeTranscriptWorkBoundary> WorkBoundaries { get; init; } = Array.Empty<OpenCodeTranscriptWorkBoundary>();

    public static OpenCodeCompactionRegionBody Empty { get; } = new(
        null,
        OpenCodeCompactionRegionBodyStatus.None,
        Array.Empty<OpenCodeMessage>());
}

public enum OpenCodeTodoStatus
{
    Unknown,
    Pending,
    InProgress,
    Completed,
    Cancelled,
    Failed,
}

public enum OpenCodeTodoPriority
{
    Unknown,
    Low,
    Medium,
    High,
}

public sealed record OpenCodeTodoItem(string Content, OpenCodeTodoStatus Status, OpenCodeTodoPriority Priority)
{
    public string? RawStatus { get; init; }

    public string? RawPriority { get; init; }
}

public enum OpenCodeRuntimeActionKind
{
    Compact,
    Undo,
    Redo,
    Fork,
    Share,
    Unshare,
}

public sealed record OpenCodeRuntimeActionOption(OpenCodeRuntimeActionKind Kind, string DisplayName, bool RequiresHostPolicy = false)
{
    public string? Description { get; init; }

    public string? DisabledReason { get; init; }

    public Uri? ShareUri { get; init; }

    public IReadOnlyList<string> SupportedSourceMessageIds { get; init; } = Array.Empty<string>();

    public bool SupportsSourceMessage => SupportedSourceMessageIds.Count > 0;

    public bool IsDisabled => !string.IsNullOrWhiteSpace(DisabledReason);
}

public sealed record OpenCodeRuntimeActionResult(OpenCodeRuntimeActionKind Kind, string StatusText)
{
    public OpenCodeSessionReference? SessionReference { get; init; }

    public Uri? ShareUri { get; init; }
}

public sealed record OpenCodeRuntimeActionInvocation(OpenCodeRuntimeActionKind Kind)
{
    public string? SourceMessageId { get; init; }
}

public sealed record OpenCodeDiagnosticItem(string Key, string Value);

public sealed record OpenCodeToolActivity(
    string CallId,
    string ToolName,
    OpenCodeToolStatus Status,
    string? Title,
    string? Summary,
    DateTimeOffset Timestamp)
{
    public string? SourceMessageId { get; init; }
}

public sealed record OpenCodeApprovalRequest(
    string RequestId,
    string SessionId,
    string Permission,
    IReadOnlyList<string> Patterns,
    string? ToolCallId,
    string? MessageId,
    IReadOnlyDictionary<string, string> Metadata);

public sealed record OpenCodeApprovalDecision(
    string RequestId,
    OpenCodeApprovalReply Reply,
    string? Message = null);

public sealed record OpenCodeApprovalHistoryRecord(
    string RequestId,
    string SessionId,
    string Permission,
    IReadOnlyList<string> Patterns,
    string? ToolCallId,
    string? MessageId,
    OpenCodeApprovalRecordStatus Status,
    DateTimeOffset RecordedAtUtc)
{
    public OpenCodeApprovalReply? Reply { get; init; }

    public string? DecisionMessage { get; init; }

    public DateTimeOffset? ResolvedAtUtc { get; init; }
}

public sealed record OpenCodeQuestionOption(string Label, string Description);

public sealed record OpenCodeQuestionPrompt(
    string Header,
    string Question,
    IReadOnlyList<OpenCodeQuestionOption> Options,
    bool AllowsMultiple,
    bool AllowsCustomAnswer);

public sealed record OpenCodeQuestionRequest(
    string RequestId,
    string SessionId,
    IReadOnlyList<OpenCodeQuestionPrompt> Questions,
    string? ToolCallId,
    string? MessageId);

public sealed record OpenCodeQuestionResponse(
    string RequestId,
    IReadOnlyList<IReadOnlyList<string>> Answers);

public sealed record OpenCodeExternalOpenRequest(
    OpenCodeExternalOpenKind Kind,
    string Target,
    string? Title = null)
{
    public string? SessionId { get; init; }

    public string? MessageId { get; init; }

    public string? MessagePartId { get; init; }

    public string? ToolCallId { get; init; }

    public string? SourceSurface { get; init; }

    public string? DisplayContext { get; init; }
}

public enum OpenCodeSnapshotCheckpointKind
{
    Workspace,
    File,
}

public sealed record OpenCodeSnapshotCheckpointReference(
    OpenCodeSnapshotCheckpointKind Kind,
    string Target,
    bool IsRelativeToWorkspace,
    string? MessageId);

public sealed record OpenCodeSnapshotNotice(string Code, string Message);

public sealed record OpenCodeTranscriptPresentationState(
    IReadOnlyList<OpenCodeTranscriptDetailExpansionState> DetailExpansionStates);

public sealed record OpenCodeTranscriptDetailExpansionState(
    string DetailKey,
    bool IsExpanded,
    DateTimeOffset UpdatedAtUtc);

public enum OpenCodeTranscriptWorkBoundaryStatus
{
    Incomplete,
    Complete,
}

public sealed record OpenCodeTranscriptWorkBoundary(
    string WorkId,
    string StartMessageId,
    IReadOnlyList<string> IntermediateMessageIds,
    IReadOnlyList<string> CompactionBoundaryMessageIds,
    string? FinalOutputMessageId,
    OpenCodeTranscriptWorkBoundaryStatus Status)
{
    public OpenCodeTranscriptCompactionCollapse? CompactionCollapse { get; init; }

    public bool IsComplete => Status == OpenCodeTranscriptWorkBoundaryStatus.Complete
                              && !string.IsNullOrWhiteSpace(FinalOutputMessageId);
}

[method: JsonConstructor]
public sealed record OpenCodeTranscriptCompactionCollapse(
    string CompactionMessageId,
    string SummaryMessageId,
    string SummaryPreview,
    IReadOnlyList<string> PreCompactionMessageIds,
    IReadOnlyList<string> PostCompactionMessageIds,
    IReadOnlyList<string> SyntheticPromptMessageIds,
    IReadOnlyList<string> ReplayPromptMessageIds,
    string? RecallMarkerId,
    string? RecallTailStartMessageId)
{
    public OpenCodeTranscriptCompactionCollapse(
        string compactionMessageId,
        string summaryMessageId,
        string summaryPreview,
        string fullSummary,
        IReadOnlyList<string> preCompactionMessageIds,
        IReadOnlyList<string> postCompactionMessageIds,
        IReadOnlyList<string> syntheticPromptMessageIds,
        IReadOnlyList<string> replayPromptMessageIds,
        string? recallMarkerId,
        string? recallTailStartMessageId)
        : this(
            compactionMessageId,
            summaryMessageId,
            summaryPreview,
            preCompactionMessageIds,
            postCompactionMessageIds,
            syntheticPromptMessageIds,
            replayPromptMessageIds,
            recallMarkerId,
            recallTailStartMessageId)
    {
        _ = fullSummary;
    }

    public bool IsComplete => !string.IsNullOrWhiteSpace(CompactionMessageId)
                              && !string.IsNullOrWhiteSpace(SummaryMessageId)
                              && !string.IsNullOrWhiteSpace(SummaryPreview);
}

public sealed record OpenCodeSessionSnapshot(
    int SchemaVersion,
    string SessionId,
    DateTimeOffset CapturedAtUtc,
    string WorkspacePath,
    OpenCodeSessionState CapturedState,
    OpenCodeSessionState RestoredState,
    string StatusText,
    string? LastError,
    [property: JsonIgnore] IReadOnlyList<OpenCodeMessage> Messages,
    [property: JsonIgnore] IReadOnlyList<OpenCodeToolActivity> ToolActivities,
    [property: JsonIgnore] OpenCodeSessionCapabilities Capabilities,
    OpenCodeModelSelection? PreferredModel,
    string? PreferredVariant,
    string? PreferredAgent,
    [property: JsonIgnore] OpenCodeApprovalRequest? PendingApproval,
    [property: JsonIgnore] OpenCodeQuestionRequest? PendingQuestion,
    IReadOnlyList<OpenCodeSnapshotCheckpointReference> CheckpointReferences,
    IReadOnlyList<OpenCodeSnapshotNotice> RestoreNotices,
    string? Title = null)
{
    public const int CurrentSchemaVersion = 2;

    public string? SourceGeneration { get; init; }

    public OpenCodeTranscriptPresentationState? TranscriptPresentationState { get; init; }

    [JsonIgnore]
    public IReadOnlyList<OpenCodeTranscriptWorkBoundary> WorkBoundaries { get; init; } = Array.Empty<OpenCodeTranscriptWorkBoundary>();
}

public sealed record OpenCodeSessionCapabilities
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

    public bool SupportsAuthoritativeWorkBoundaries { get; init; }

    public bool SupportsRuntimeActions { get; init; }

    public bool SupportsTaskProgress { get; init; }

    public bool SupportsStagedContext { get; init; }

    public bool SupportsVisibleContextHistory { get; init; }

    public bool SupportsSessionCatalog { get; init; }

    public bool SupportsActiveRunPromptFollowUp { get; init; }

    public OpenCodeRuntimeRouteSupport VisibleContextHistoryRouteState { get; init; } = OpenCodeRuntimeRouteSupport.Unknown;

    public OpenCodeRuntimeRouteSupport StagedContextRouteState { get; init; } = OpenCodeRuntimeRouteSupport.Unknown;

    public OpenCodeRuntimeRouteSupport CompactionRecallRouteState { get; init; } = OpenCodeRuntimeRouteSupport.Unknown;

    public OpenCodeRuntimeRouteSupport AuthoritativeWorkBoundariesRouteState { get; init; } = OpenCodeRuntimeRouteSupport.Unknown;

    public OpenCodeRuntimeRouteSupport TaskProgressRouteState { get; init; } = OpenCodeRuntimeRouteSupport.Unknown;

    public OpenCodeRuntimeRouteSupport SessionCatalogRouteState { get; init; } = OpenCodeRuntimeRouteSupport.Unknown;

    public IReadOnlyList<OpenCodeModelOption> AvailableModels { get; init; } = Array.Empty<OpenCodeModelOption>();

    public OpenCodeModelSelection? CurrentModel { get; init; }

    public IReadOnlyList<string> AvailableVariants { get; init; } = Array.Empty<string>();

    public string? CurrentVariant { get; init; }

    public IReadOnlyList<OpenCodeAgentOption> AvailableAgents { get; init; } = Array.Empty<OpenCodeAgentOption>();

    public string? CurrentAgent { get; init; }

    public IReadOnlyList<OpenCodeCommandOption> AvailableCommands { get; init; } = Array.Empty<OpenCodeCommandOption>();

    public IReadOnlyList<OpenCodeSessionReference> ChildSessions { get; init; } = Array.Empty<OpenCodeSessionReference>();

    public IReadOnlyList<OpenCodeRuntimeActionOption> RuntimeActions { get; init; } = Array.Empty<OpenCodeRuntimeActionOption>();

    public IReadOnlyList<OpenCodeTodoItem> TodoItems { get; init; } = Array.Empty<OpenCodeTodoItem>();

    public static OpenCodeSessionCapabilities Empty { get; } = new();
}

public enum OpenCodeRuntimeRouteSupport
{
    Unknown = 0,
    Supported = 1,
    Unsupported = 2,
}

public sealed record OpenCodeMessageMetadata(OpenCodeModelSelection? Model, string? Agent)
{
    public string? ParentMessageId { get; init; }

    public string? FinishReason { get; init; }

    public DateTimeOffset? CompletedAt { get; init; }

    public bool IsSummaryMessage { get; init; }
}

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(OpenCodeTextMessagePart), "text")]
[JsonDerivedType(typeof(OpenCodeReasoningMessagePart), "reasoning")]
[JsonDerivedType(typeof(OpenCodeCompactionMessagePart), "compaction")]
[JsonDerivedType(typeof(OpenCodeFileMessagePart), "file")]
[JsonDerivedType(typeof(OpenCodeToolMessagePart), "tool")]
[JsonDerivedType(typeof(OpenCodeChildSessionMessagePart), "child-session")]
public abstract record OpenCodeMessagePart;

public sealed record OpenCodeTextMessagePart(string Text, OpenCodeTextFormat Format = OpenCodeTextFormat.PlainText) : OpenCodeMessagePart
{
    public bool IsSynthetic { get; init; }

    public IReadOnlyDictionary<string, string> Metadata { get; init; } = new Dictionary<string, string>();

    public bool IsCompactionContinue => HasMetadataFlag("compaction_continue");

    public bool IsCompactionReplay => HasMetadataFlag("compaction_replay");

    public string? CompactionReplaySourceMessageId => TryGetMetadataValue("compaction_replay_source_message_id")
                                                       ?? TryGetMetadataValue("source_message_id");

    private bool HasMetadataFlag(string key)
    {
        return Metadata.TryGetValue(key, out var value)
               && (string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(value, "1", StringComparison.Ordinal));
    }

    private string? TryGetMetadataValue(string key)
    {
        return Metadata.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : null;
    }
}

public sealed record OpenCodeReasoningMessagePart(string Text, OpenCodeTextFormat Format = OpenCodeTextFormat.PlainText) : OpenCodeMessagePart
{
    public DateTimeOffset? StartedAt { get; init; }

    public DateTimeOffset? CompletedAt { get; init; }
}

public sealed record OpenCodeCompactionMessagePart(bool IsAutomatic, bool IsOverflow) : OpenCodeMessagePart
{
    public string? MarkerId { get; init; }

    public string? TailStartMessageId { get; init; }
}

public sealed record OpenCodeFileMessagePart(string Target, string MimeType, string? FileName) : OpenCodeMessagePart;

public sealed record OpenCodeToolDisplayDescriptor(string? Header, string? Title, string? StatusText)
{
    public IReadOnlyList<OpenCodeToolDisplayDetailDescriptor> Details { get; init; } = Array.Empty<OpenCodeToolDisplayDetailDescriptor>();

    public OpenCodeToolPatchProgressDescriptor? PatchProgress { get; init; }
}

public sealed record OpenCodeToolDisplayDetailDescriptor(string Label, string Value);

public sealed record OpenCodeToolPatchProgressDescriptor(string? PhaseText, string? SummaryText)
{
    public IReadOnlyList<OpenCodeToolPatchProgressFileDescriptor> Files { get; init; } = Array.Empty<OpenCodeToolPatchProgressFileDescriptor>();
}

public sealed record OpenCodeToolPatchProgressFileDescriptor(string Path, string? Action, int? Additions, int? Deletions);

public sealed record OpenCodeToolPresentationFacts
{
    /// <summary>Maximum UTF-16 source code units inspected for each typed presentation string.</summary>
    public const int MaxStringSourceCodeUnits = OpenCodeTextNormalization.DefaultMaxSourceCodeUnits;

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
    private string? _taskSuppliedSessionId;
    private string? _taskChildTurnMessageId;
    private string? _taskMetadataTitle;
    private string? _taskMetadataDescription;
    private string? _taskMetadataAgent;
    private OpenCodeModelSelection? _taskMetadataModel;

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

    public OpenCodeTaskInputAgentProvenance InputAgentProvenance { get; init; } = OpenCodeTaskInputAgentProvenance.Absent;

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

    internal string? TaskSuppliedSessionId
    {
        get => _taskSuppliedSessionId;
        init => _taskSuppliedSessionId = NormalizeString(value);
    }

    internal string? TaskChildTurnMessageId
    {
        get => _taskChildTurnMessageId;
        init => _taskChildTurnMessageId = NormalizeString(value);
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

    public OpenCodeModelSelection? TaskMetadataModel
    {
        get => _taskMetadataModel;
        init => _taskMetadataModel = NormalizeModel(value);
    }

    public bool? TaskMetadataBackground { get; init; }

    public bool TaskMetadataMalformed { get; init; }

    public OpenCodeTaskInputClassification TaskInputClassification { get; init; } = OpenCodeTaskInputClassification.Unknown;

    internal static string? NormalizeString(string? value)
    {
        return OpenCodeTextNormalization.NormalizeSingleLine(
            value,
            MaxStringTextElements,
            MaxStringSourceCodeUnits);
    }

    private static OpenCodeModelSelection? NormalizeModel(OpenCodeModelSelection? model)
    {
        return model is null
            ? null
            : new OpenCodeModelSelection(
                NormalizeString(model.ProviderId) ?? string.Empty,
                NormalizeString(model.ModelId) ?? string.Empty,
                NormalizeString(model.Variant));
    }
}

public sealed record OpenCodeToolMessagePart(
    string CallId,
    string ToolName,
    OpenCodeToolStatus Status,
    string? Title,
    string? Summary,
    string? ErrorText) : OpenCodeMessagePart
{
    public string? Input { get; init; }

    public IReadOnlyDictionary<string, string> Details { get; init; } = new Dictionary<string, string>();

    public OpenCodeToolDisplayDescriptor? DisplayDescriptor { get; init; }

    [JsonIgnore]
    public OpenCodeToolPresentationFacts? PresentationFacts { get; init; }
}

public sealed record OpenCodeChildSessionMessagePart(OpenCodeSessionReference Reference) : OpenCodeMessagePart;

public sealed record OpenCodeMessage(
    string Id,
    OpenCodeMessageRole Role,
    DateTimeOffset CreatedAt,
    IReadOnlyList<OpenCodeMessagePart> Parts,
    OpenCodeMessageMetadata Metadata,
    IReadOnlyList<OpenCodeDiagnosticItem> Diagnostics,
    OpenCodeMessageActionAvailability AvailableActions)
{
    public bool HasMarkdownContent => Parts.Any(part => part switch
    {
        OpenCodeTextMessagePart text => text.Format == OpenCodeTextFormat.Markdown,
        OpenCodeReasoningMessagePart reasoning => reasoning.Format == OpenCodeTextFormat.Markdown,
        _ => false,
    });

    public bool HasReasoning => Parts.OfType<OpenCodeReasoningMessagePart>().Any();

    public bool HasCompactionMarker => Parts.OfType<OpenCodeCompactionMessagePart>().Any();
}

public sealed record OpenCodePromptAttachment(string Url, string MimeType, string? FileName);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(OpenCodePromptTextPart), "text")]
[JsonDerivedType(typeof(OpenCodePromptFilePart), "file")]
[JsonDerivedType(typeof(OpenCodePromptAgentMentionPart), "agent")]
public abstract record OpenCodePromptPart;

public sealed record OpenCodePromptTextPart(string Text) : OpenCodePromptPart;

public sealed record OpenCodePromptFilePart(string Url, string MimeType, string? FileName) : OpenCodePromptPart
{
    public string? SourceText { get; init; }

    public string? SourcePath { get; init; }
}

public sealed record OpenCodePromptAgentMentionPart(string AgentName, string SourceText, int Start, int End) : OpenCodePromptPart;

public sealed record OpenCodePromptSubmission(string Text, IReadOnlyList<OpenCodePromptAttachment> Attachments)
{
    public IReadOnlyList<OpenCodePromptPart> Parts { get; init; } = Array.Empty<OpenCodePromptPart>();

    public string? Agent { get; init; }

    public OpenCodeModelSelection? Model { get; init; }

    public string? Variant { get; init; }

    public bool HasContent => !string.IsNullOrWhiteSpace(Text)
                              || Attachments is { Count: > 0 }
                              || Parts is { Count: > 0 };
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public sealed record OpenCodeStagedContext(string Text)
{
    public string? Id { get; init; }

    public string? Label { get; init; }
}

public sealed record OpenCodeVisibleContext(string Text)
{
    public string? Label { get; init; }

    public string? Agent { get; init; }

    public OpenCodeModelSelection? Model { get; init; }

    public string? Variant { get; init; }
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public sealed record OpenCodeStagedContextStatus(int Count, long ByteCount, long EstimatedTokenCount)
{
    public static OpenCodeStagedContextStatus Empty { get; } = new(0, 0, 0);

    public bool HasPendingContext => Count > 0 && (ByteCount > 0 || EstimatedTokenCount > 0);
}

public sealed record OpenCodeFileMentionOption(string Path, string Display, bool IsDirectory);

public sealed record OpenCodeCommandInvocation(string Name, string Arguments)
{
    public string? Agent { get; init; }

    public OpenCodeModelSelection? Model { get; init; }

    public string? Variant { get; init; }

    public IReadOnlyList<OpenCodePromptFilePart> FileParts { get; init; } = Array.Empty<OpenCodePromptFilePart>();
}

public sealed record OpenCodeShellCommandInvocation(string Command)
{
    public string? Agent { get; init; }

    public OpenCodeModelSelection? Model { get; init; }
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public sealed class OpenCodeSessionChangedEventArgs : EventArgs
{
    public OpenCodeSessionChangedEventArgs(OpenCodeSessionChangeKind kind)
    {
        Kind = kind;
    }

    public OpenCodeSessionChangeKind Kind { get; }

    public bool HasChange(OpenCodeSessionChangeKind kind)
    {
        return kind != OpenCodeSessionChangeKind.None && Kind.HasFlag(kind);
    }
}

public interface IOpenCodeHostBridge
{
    Task<OpenCodeApprovalDecision> RequestApprovalAsync(
        OpenCodeApprovalRequest request,
        CancellationToken cancellationToken = default);

    Task<OpenCodeQuestionResponse> RequestQuestionAsync(
        OpenCodeQuestionRequest request,
        CancellationToken cancellationToken = default);

    Task OpenExternalAsync(
        OpenCodeExternalOpenRequest request,
        CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface IOpenCodeSession : IAsyncDisposable
{
    string SessionId { get; }

    string? Title { get; }

    OpenCodeSessionState State { get; }

    string StatusText { get; }

    bool IsBusy { get; }

    bool CanCancel { get; }

    string? LastError { get; }

    IReadOnlyList<OpenCodeMessage> Messages { get; }

    IReadOnlyList<OpenCodeToolActivity> ToolActivities { get; }

    OpenCodeApprovalRequest? PendingApproval { get; }

    OpenCodeQuestionRequest? PendingQuestion { get; }

    OpenCodeSessionCapabilities Capabilities { get; }

    event EventHandler<OpenCodeSessionChangedEventArgs>? Changed;

    Task InitializeAsync(CancellationToken cancellationToken = default);

    Task SubmitAsync(string text, CancellationToken cancellationToken = default);

    Task CancelAsync(CancellationToken cancellationToken = default);

    Task RetryLastTurnAsync(CancellationToken cancellationToken = default);

    Task SetModelAsync(OpenCodeModelSelection selection, CancellationToken cancellationToken = default);

    Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default);

    Task RespondToApprovalAsync(OpenCodeApprovalDecision decision, CancellationToken cancellationToken = default);

    Task RespondToQuestionAsync(OpenCodeQuestionResponse response, CancellationToken cancellationToken = default);

    Task RejectQuestionAsync(string requestId, CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface IOpenCodeApprovalHistorySession
{
    IReadOnlyList<OpenCodeApprovalHistoryRecord> ApprovalHistory { get; }

    Task<IReadOnlyList<OpenCodeApprovalHistoryRecord>> LoadApprovalHistoryAsync(CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface IOpenCodeRoutedPendingInteractionSession
{
    OpenCodeApprovalRequest? RoutedPendingApproval { get; }

    OpenCodeQuestionRequest? RoutedPendingQuestion { get; }

    Task RespondToRoutedApprovalAsync(
        OpenCodeApprovalRequest request,
        OpenCodeApprovalDecision decision,
        CancellationToken cancellationToken = default);

    Task RespondToRoutedQuestionAsync(
        OpenCodeQuestionRequest request,
        OpenCodeQuestionResponse response,
        CancellationToken cancellationToken = default);

    Task RejectRoutedQuestionAsync(
        OpenCodeQuestionRequest request,
        CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface IOpenCodePromptSubmissionSession
{
    Task SubmitAsync(OpenCodePromptSubmission submission, CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface IOpenCodeActiveRunPromptSession
{
    Task SubmitActiveRunPromptAsync(OpenCodePromptSubmission submission, CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface IOpenCodeStagedContextSession
{
    Task StageContextAsync(OpenCodeStagedContext context, CancellationToken cancellationToken = default);

    Task ClearStagedContextAsync(string? contextId = null, CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface IOpenCodeStagedContextStatusSession
{
    OpenCodeStagedContextStatus StagedContextStatus { get; }
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface IOpenCodeVisibleContextSession
{
    Task AppendVisibleContextAsync(OpenCodeVisibleContext context, CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface IOpenCodeAgentSession
{
    Task SetAgentAsync(string agentName, CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface IOpenCodeCommandSession
{
    Task ExecuteCommandAsync(OpenCodeCommandInvocation invocation, CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface IOpenCodeShellCommandSession
{
    Task ExecuteShellCommandAsync(OpenCodeShellCommandInvocation invocation, CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface IOpenCodeFileMentionSession
{
    Task<IReadOnlyList<OpenCodeFileMentionOption>> SearchFilesAsync(
        string query,
        bool includeDirectories = true,
        int limit = 50,
        CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface IOpenCodeConversationLifecycleSession
{
    Task StartNewConversationAsync(CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface IOpenCodeSessionCatalogSession
{
    event EventHandler<OpenCodeSessionCatalogInvalidatedEventArgs>? SessionCatalogInvalidated;

    Task<IReadOnlyList<OpenCodeSessionCatalogItem>> ListSessionsAsync(
        OpenCodeSessionCatalogQuery? query = null,
        CancellationToken cancellationToken = default);

    Task<OpenCodeSessionCatalogItem?> GetSessionAsync(
        string sessionId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<OpenCodeSessionReference>> ListChildSessionsAsync(
        string sessionId,
        CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface IOpenCodeChildTaskLifecycleSession
{
    IReadOnlyList<OpenCodeChildTaskLifecycle> ChildTaskLifecycles { get; }
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface IOpenCodeChildTaskActivitySession
{
    IReadOnlyDictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary> ChildTaskActivitySummaries { get; }
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface IOpenCodeTranscriptWindowSession
{
    OpenCodeTranscriptWindow TranscriptWindow { get; }

    Task<OpenCodeCompactedTranscriptRange> RecallCompactedRangeAsync(
        OpenCodeCompactionArchiveDescriptor descriptor,
        CancellationToken cancellationToken = default);
}


[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface IOpenCodeTranscriptHistorySession
{
    OpenCodeTranscriptBaseline TranscriptBaseline { get; }

    OpenCodeCompactionRegionBody SelectedCompactionRegion { get; }

    void AttachTranscriptPresentation(object owner);

    void DetachTranscriptPresentation(object owner);

    Task SelectCompactionRegionAsync(
        OpenCodeCompactionRegionDescriptor? descriptor,
        CancellationToken cancellationToken = default);

    Task DrainPresentationAsync(CancellationToken cancellationToken = default);
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface IOpenCodeRuntimeActionSession
{
    Task<OpenCodeRuntimeActionResult> ExecuteRuntimeActionAsync(
        OpenCodeRuntimeActionKind action,
        CancellationToken cancellationToken = default);

    Task<OpenCodeRuntimeActionResult> ExecuteRuntimeActionAsync(
        OpenCodeRuntimeActionInvocation invocation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        return ExecuteRuntimeActionAsync(invocation.Kind, cancellationToken);
    }
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface IOpenCodeTaskProgressSession
{
    IReadOnlyList<OpenCodeTodoItem> TodoItems { get; }
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface IOpenCodeTranscriptWorkBoundarySession
{
    IReadOnlyList<OpenCodeTranscriptWorkBoundary> WorkBoundaries { get; }
}

[EditorBrowsable(EditorBrowsableState.Advanced)]
public interface IOpenCodeSnapshotSession
{
    Task<OpenCodeSessionSnapshot> ExportSnapshotAsync(CancellationToken cancellationToken = default);

    Task ImportSnapshotAsync(OpenCodeSessionSnapshot snapshot, CancellationToken cancellationToken = default);
}
