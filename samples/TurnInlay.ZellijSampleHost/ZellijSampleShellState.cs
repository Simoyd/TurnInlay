using TurnInlay.Core;
using System.Text.Json.Serialization;

namespace TurnInlay.ZellijSampleHost;

public sealed record ZellijSampleShellState(
    int SchemaVersion,
    string ActiveTabId,
    string? PrimaryWorkspaceId,
    bool WorkspaceHeadersOnLeft,
    int NextWorkspaceOrdinal,
    IReadOnlyList<ZellijSampleShellTabState> Tabs)
{
    public const int CurrentSchemaVersion = 1;
    public IReadOnlyList<TurnInlayEditablePrompt> PromptHistory { get; init; } = Array.Empty<TurnInlayEditablePrompt>();

    public ZellijSampleShellState()
        : this(0, string.Empty, null, false, 0, Array.Empty<ZellijSampleShellTabState>())
    {
    }

    public ZellijSampleShellState(
        int SchemaVersion,
        string ActiveTabId,
        bool WorkspaceHeadersOnLeft,
        int NextWorkspaceOrdinal,
        IReadOnlyList<ZellijSampleShellTabState> Tabs)
        : this(SchemaVersion, ActiveTabId, null, WorkspaceHeadersOnLeft, NextWorkspaceOrdinal, Tabs)
    {
    }
}

public sealed record ZellijSampleRunTargetState(
    string ProviderId,
    string ModelId,
    string? Variant = null,
    string? Agent = null);

public enum ZellijSampleWorkspaceTargetKind
{
    LocalCurrentRid,
    WslDistro,
}

public sealed record ZellijSampleWorkspaceTargetState(
    ZellijSampleWorkspaceTargetKind Kind = ZellijSampleWorkspaceTargetKind.LocalCurrentRid,
    string? Authority = null,
    string? EndpointUrl = null,
    string? ServerPath = null,
    TurnInlayRuntimeAcquisitionKind AcquisitionKind = TurnInlayRuntimeAcquisitionKind.BuiltInCurrentRid);

public sealed record ZellijSampleSessionBindingState(
    ZellijSampleWorkspaceTargetKind TargetKind,
    string? Authority,
    string ServerPath,
    string? EndpointUrl = null,
    TurnInlayRuntimeAcquisitionKind AcquisitionKind = TurnInlayRuntimeAcquisitionKind.BuiltInCurrentRid);

public sealed record ZellijSampleShellTabState(
    string Id,
    string Title,
    string WorkspacePath,
    string? SelectedLayoutName,
    int NextPaneOrdinal,
    IReadOnlyDictionary<string, string> SelectedStackedPaneIds,
    IReadOnlyList<ZellijSampleShellPaneState> Panes)
{
    public TurnInlayModelSelection? WorkspaceDefaultModel { get; init; }

    public ZellijSampleWorkspaceTargetState? WorkspaceTarget { get; init; }

    public string? WorkspaceIconId { get; init; }
}

public sealed record ZellijSampleShellPaneState(
    string Id,
    string Title,
    string? WorkspaceOverride,
    string? ExistingSessionId)
{
    public TurnInlayModelSelection? PreferredModel { get; init; }

    public ZellijSampleRunTargetState? SessionRunTarget { get; init; }

    public string? CustomTitleOverride { get; init; }

    public ZellijSampleWorkspaceTargetState? WorkspaceOverrideTarget { get; init; }

    public ZellijSampleSessionBindingState? SessionBinding { get; init; }

    public int SubagentPanelsFixedRecentCount { get; init; }

    public ZellijSampleSubagentPanelsMode SubagentPanelsMode { get; init; }

    public IReadOnlyList<ZellijSampleSubagentActivationState> SubagentActivationRegistry { get; init; } = Array.Empty<ZellijSampleSubagentActivationState>();

    public string? SubagentSourcePaneId { get; init; }

    public int? SubagentSlotIndex { get; init; }

    public TurnInlaySessionReference? SubagentSessionReference { get; init; }

    public long? SubagentActivationOrdinal { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TurnInlayEditablePrompt? PromptDraft { get; init; }
}

public sealed record ZellijSampleSubagentActivationState(TurnInlaySessionReference Reference, long ActivationOrdinal);
