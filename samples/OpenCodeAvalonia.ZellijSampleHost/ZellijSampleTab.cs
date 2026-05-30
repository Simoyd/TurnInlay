using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.ZellijSampleHost;

public sealed class ZellijSampleTab
{
    public ZellijSampleTab(string id, string title, string workspacePath, IEnumerable<ZellijSamplePane> panes)
    {
        Id = id;
        Title = title;
        WorkspacePath = workspacePath;
        Panes = panes.ToList();
        NextPaneOrdinal = Panes.Count + 1;
    }

    public string Id { get; }

    public string Title { get; set; }

    public string WorkspacePath { get; set; }

    public string? SelectedLayoutName { get; set; }

    public OpenCodeModelSelection? WorkspaceDefaultModel { get; set; }

    public string WorkspaceIconId { get; set; } = ZellijWorkspaceIconCatalog.DefaultIconId;

    public List<ZellijSamplePane> Panes { get; }

    internal long RemovalGeneration { get; set; }

    internal Dictionary<string, string> SelectedStackedPaneIds { get; } = new(StringComparer.Ordinal);

    public int NextPaneOrdinal { get; private set; }

    internal void RestoreNextPaneOrdinal(int nextPaneOrdinal)
    {
        if (nextPaneOrdinal > NextPaneOrdinal)
        {
            NextPaneOrdinal = nextPaneOrdinal;
        }
    }

    public ZellijSamplePane CreateNextPane()
    {
        var ordinal = NextPaneOrdinal++;
        return new ZellijSamplePane($"{Id}-dynamic-{ordinal}", $"Pane {ordinal}")
        {
            PreferredModel = WorkspaceDefaultModel,
        };
    }
}
