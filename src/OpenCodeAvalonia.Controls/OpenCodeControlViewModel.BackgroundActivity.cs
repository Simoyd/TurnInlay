using System.Collections.ObjectModel;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal sealed partial class OpenCodeControlViewModel
{
    private IOpenCodeSession? _backgroundActivitySession;
    private readonly HashSet<Task> _backgroundReads = [];
    public ObservableCollection<OpenCodeBackgroundActivityViewItem> BackgroundActivities { get; } = [];

    private void SyncBackgroundActivities(IOpenCodeSession session, IReadOnlyList<OpenCodeSessionBoundTask> tasks, bool showChildren)
    {
        if (!ReferenceEquals(_backgroundActivitySession, session))
        {
            _ = RetireBackgroundActivities();
            _backgroundActivitySession = session;
        }
        OpenCodeBackgroundActivityPresentation.Sync(BackgroundActivities, session, tasks, showChildren);
    }

    internal void ToggleBackgroundShell(OpenCodeBackgroundActivityViewItem row, IOpenCodeBackgroundActivitySession session)
    {
        var operation = OpenCodeBackgroundActivityPresentation.Toggle(row, session);
        _backgroundReads.Add(operation);
        _ = ObserveReadAsync(operation);
    }

    private async Task ObserveReadAsync(Task operation)
    {
        try { await operation; }
        finally { _backgroundReads.Remove(operation); }
    }

    internal Task RetireBackgroundActivities()
    {
        foreach (var row in BackgroundActivities) OpenCodeBackgroundActivityPresentation.Collapse(row);
        BackgroundActivities.Clear();
        _backgroundActivitySession = null;
        return Task.WhenAll(_backgroundReads.ToArray());
    }
}
