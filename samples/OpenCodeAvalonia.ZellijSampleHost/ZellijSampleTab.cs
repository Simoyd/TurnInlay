namespace OpenCodeAvalonia.ZellijSampleHost;

public sealed class ZellijSampleTab
{
    public ZellijSampleTab(string id, string title, string workspacePath, IEnumerable<ZellijSamplePane> panes)
    {
        Id = id;
        Title = title;
        WorkspacePath = workspacePath;
        Panes = panes.ToList();
    }

    public string Id { get; }

    public string Title { get; }

    public string WorkspacePath { get; set; }

    public string? SelectedLayoutName { get; set; }

    public List<ZellijSamplePane> Panes { get; }
}
