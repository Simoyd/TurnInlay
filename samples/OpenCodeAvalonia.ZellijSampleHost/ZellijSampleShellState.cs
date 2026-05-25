namespace OpenCodeAvalonia.ZellijSampleHost;

public sealed record ZellijSampleShellState(
    int SchemaVersion,
    string ActiveTabId,
    bool WorkspaceHeadersOnLeft,
    int NextWorkspaceOrdinal,
    IReadOnlyList<ZellijSampleShellTabState> Tabs)
{
    public const int CurrentSchemaVersion = 1;
}

public sealed record ZellijSampleModelDefaultState(
    string ProviderId,
    string ModelId,
    string? Variant = null,
    string? PreferredAgent = null);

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
    IReadOnlyList<ZellijSampleShellPaneState> Panes,
    ZellijSampleModelDefaultState? ModelDefault = null,
    bool ModelDefaultCleared = false);

public sealed record ZellijSampleShellPaneState(
    string Id,
    string Title,
    string? WorkspaceOverride,
    string? ExistingSessionId,
    ZellijSampleModelDefaultState? ModelDefault = null,
    bool ModelDefaultCleared = false,
    ZellijSampleRunTargetState? SessionRunTarget = null);
