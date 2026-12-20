using System.Collections.ObjectModel;
using TurnInlay.Core;

namespace TurnInlay.Controls;

internal sealed partial class AgentSessionViewViewModel
{
    private ITurnInlaySession? _backgroundActivitySession;
    private readonly HashSet<Task> _backgroundReads = [];
    public ObservableCollection<TurnInlayBackgroundActivityViewItem> BackgroundActivities { get; } = [];

    private void SyncBackgroundActivities(ITurnInlaySession session, IReadOnlyList<TurnInlaySessionBoundTask> tasks, bool showChildren)
    {
        if (!ReferenceEquals(_backgroundActivitySession, session))
        {
            _ = RetireBackgroundActivities();
            _backgroundActivitySession = session;
        }
        TurnInlayBackgroundActivityPresentation.Sync(BackgroundActivities, session, tasks, showChildren);
    }

    internal void ToggleBackgroundShell(TurnInlayBackgroundActivityViewItem row, ITurnInlayBackgroundActivitySession session)
    {
        var operation = TurnInlayBackgroundActivityPresentation.Toggle(row, session);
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
        foreach (var row in BackgroundActivities) TurnInlayBackgroundActivityPresentation.Collapse(row);
        BackgroundActivities.Clear();
        _backgroundActivitySession = null;
        return Task.WhenAll(_backgroundReads.ToArray());
    }
}
