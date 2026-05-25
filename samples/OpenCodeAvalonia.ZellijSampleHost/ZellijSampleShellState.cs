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

public sealed record ZellijSampleShellTabState(
    string Id,
    string Title,
    string WorkspacePath,
    string? SelectedLayoutName,
    int NextPaneOrdinal,
    IReadOnlyDictionary<string, string> SelectedStackedPaneIds,
    IReadOnlyList<ZellijSampleShellPaneState> Panes)
{
    public object? WorkspaceDefaultModel { get; init; }
}

public sealed record ZellijSampleShellPaneState(
    string Id,
    string Title,
    string? WorkspaceOverride,
    string? ExistingSessionId)
{
    public object? PreferredModel { get; init; }
}
