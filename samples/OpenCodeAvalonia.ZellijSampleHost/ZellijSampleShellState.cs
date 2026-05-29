using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.ZellijSampleHost;

public sealed record ZellijSampleShellState(
    int SchemaVersion,
    string ActiveTabId,
    string? PrimaryWorkspaceId,
    bool WorkspaceHeadersOnLeft,
    int NextWorkspaceOrdinal,
    IReadOnlyList<ZellijSampleShellTabState> Tabs)
{
    public const int CurrentSchemaVersion = 1;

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

public sealed record ZellijSampleShellTabState(
    string Id,
    string Title,
    string WorkspacePath,
    string? SelectedLayoutName,
    int NextPaneOrdinal,
    IReadOnlyDictionary<string, string> SelectedStackedPaneIds,
    IReadOnlyList<ZellijSampleShellPaneState> Panes)
{
    public OpenCodeModelSelection? WorkspaceDefaultModel { get; init; }

    public string? WorkspaceIconId { get; init; }
}

public sealed record ZellijSampleShellPaneState(
    string Id,
    string Title,
    string? WorkspaceOverride,
    string? ExistingSessionId)
{
    public OpenCodeModelSelection? PreferredModel { get; init; }

    public ZellijSampleRunTargetState? SessionRunTarget { get; init; }
}
