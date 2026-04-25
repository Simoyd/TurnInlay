using System.Collections.ObjectModel;
using System.Text.Json.Serialization;

namespace OpenCodeAvalonia.Core;

public sealed record OpenCodeRuntimeConfiguration
{
    public required string WorkspacePath { get; init; }

    public string? SessionTitle { get; init; }

    public Uri? ServerEndpoint { get; init; }

    public string Hostname { get; init; } = "127.0.0.1";

    public int Port { get; init; }

    public bool PureMode { get; init; }

    public string? PreferredAgent { get; init; }

    public OpenCodeModelSelection? PreferredModel { get; init; }
}

public sealed record OpenCodePersistenceOptions
{
    public bool Enabled { get; init; }

    public bool AutosaveEnabled { get; init; }

    public int MaxAutosaveSnapshots { get; init; } = 1;

    public static OpenCodePersistenceOptions Disabled { get; } = new();
}

public sealed record OpenCodeFeatureToggles
{
    public bool ShowModelPicker { get; init; } = true;

    public bool ShowVariantPicker { get; init; } = true;

    public bool ShowMarkdown { get; init; } = true;

    public bool ShowReasoning { get; init; } = true;

    public bool ShowCompactionMarkers { get; init; } = true;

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
    All = State | Transcript | Approval | Question | ToolActivity | Capabilities | Error | Title,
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

public sealed record OpenCodeModelOption(
    string ProviderId,
    string ModelId,
    string DisplayName,
    IReadOnlyList<string> Variants,
    bool SupportsReasoning,
    bool SupportsToolCalls)
{
    public string ProviderName { get; init; } = ProviderId;

    public long? ContextWindowTokens { get; init; }

    public string ProviderDisplayName => string.IsNullOrWhiteSpace(ProviderName) ? ProviderId : ProviderName;
}

public sealed record OpenCodeDiagnosticItem(string Key, string Value);

public sealed record OpenCodeToolActivity(
    string CallId,
    string ToolName,
    OpenCodeToolStatus Status,
    string? Title,
    string? Summary,
    DateTimeOffset Timestamp);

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
    string? Title = null);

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

public sealed record OpenCodeSessionSnapshot(
    int SchemaVersion,
    string SessionId,
    DateTimeOffset CapturedAtUtc,
    string WorkspacePath,
    OpenCodeSessionState CapturedState,
    OpenCodeSessionState RestoredState,
    string StatusText,
    string? LastError,
    IReadOnlyList<OpenCodeMessage> Messages,
    IReadOnlyList<OpenCodeToolActivity> ToolActivities,
    OpenCodeSessionCapabilities Capabilities,
    OpenCodeModelSelection? PreferredModel,
    string? PreferredVariant,
    string? PreferredAgent,
    OpenCodeApprovalRequest? PendingApproval,
    OpenCodeQuestionRequest? PendingQuestion,
    IReadOnlyList<OpenCodeSnapshotCheckpointReference> CheckpointReferences,
    IReadOnlyList<OpenCodeSnapshotNotice> RestoreNotices,
    string? Title = null)
{
    public const int CurrentSchemaVersion = 1;

    public OpenCodeTranscriptPresentationState? TranscriptPresentationState { get; init; }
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

    public IReadOnlyList<OpenCodeModelOption> AvailableModels { get; init; } = Array.Empty<OpenCodeModelOption>();

    public OpenCodeModelSelection? CurrentModel { get; init; }

    public IReadOnlyList<string> AvailableVariants { get; init; } = Array.Empty<string>();

    public string? CurrentVariant { get; init; }

    public static OpenCodeSessionCapabilities Empty { get; } = new();
}

public sealed record OpenCodeMessageMetadata(OpenCodeModelSelection? Model, string? Agent);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(OpenCodeTextMessagePart), "text")]
[JsonDerivedType(typeof(OpenCodeReasoningMessagePart), "reasoning")]
[JsonDerivedType(typeof(OpenCodeCompactionMessagePart), "compaction")]
[JsonDerivedType(typeof(OpenCodeFileMessagePart), "file")]
[JsonDerivedType(typeof(OpenCodeToolMessagePart), "tool")]
public abstract record OpenCodeMessagePart;

public sealed record OpenCodeTextMessagePart(string Text, OpenCodeTextFormat Format = OpenCodeTextFormat.PlainText) : OpenCodeMessagePart;

public sealed record OpenCodeReasoningMessagePart(string Text, OpenCodeTextFormat Format = OpenCodeTextFormat.PlainText) : OpenCodeMessagePart;

public sealed record OpenCodeCompactionMessagePart(bool IsAutomatic, bool IsOverflow) : OpenCodeMessagePart;

public sealed record OpenCodeFileMessagePart(string Target, string MimeType, string? FileName) : OpenCodeMessagePart;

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
}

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

public sealed record OpenCodePromptSubmission(string Text, IReadOnlyList<OpenCodePromptAttachment> Attachments)
{
    public bool HasContent => !string.IsNullOrWhiteSpace(Text) || Attachments is { Count: > 0 };
}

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

public interface IOpenCodePromptSubmissionSession
{
    Task SubmitAsync(OpenCodePromptSubmission submission, CancellationToken cancellationToken = default);
}

public interface IOpenCodeSnapshotSession
{
    Task<OpenCodeSessionSnapshot> ExportSnapshotAsync(CancellationToken cancellationToken = default);

    Task ImportSnapshotAsync(OpenCodeSessionSnapshot snapshot, CancellationToken cancellationToken = default);
}

public static class OpenCodeCollections
{
    public static ReadOnlyCollection<T> ToReadOnly<T>(this IEnumerable<T> items)
    {
        return new ReadOnlyCollection<T>(items.ToList());
    }
}
