using Avalonia.Controls;
using Avalonia.Interactivity;
using TurnInlay.Core;

namespace TurnInlay.Controls;

public partial class AgentSessionView
{
    private void OnBackgroundShellToggleClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { CommandParameter: TurnInlayBackgroundActivityViewItem row } button
            || _activeSession is not ITurnInlayBackgroundActivitySession session
            || !_viewModel.BackgroundActivities.Contains(row)) return;
        BeginTranscriptDetailInteraction(button);
        _viewModel.ToggleBackgroundShell(row, session);
        QueueTranscriptDetailAnchorRestore(button, _transcriptDetailAnchorGeneration, 0);
        _pendingTranscriptDetailInteraction = null;
    }
}
