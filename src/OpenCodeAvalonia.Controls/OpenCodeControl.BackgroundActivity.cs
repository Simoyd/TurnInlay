using Avalonia.Controls;
using Avalonia.Interactivity;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl
{
    private void OnBackgroundShellToggleClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { CommandParameter: OpenCodeBackgroundActivityViewItem row } button
            || _activeSession is not IOpenCodeBackgroundActivitySession session
            || !_viewModel.BackgroundActivities.Contains(row)) return;
        BeginTranscriptDetailInteraction(button);
        _viewModel.ToggleBackgroundShell(row, session);
        QueueTranscriptDetailAnchorRestore(button, _transcriptDetailAnchorGeneration, 0);
        _pendingTranscriptDetailExpanderInteraction = null;
    }
}
