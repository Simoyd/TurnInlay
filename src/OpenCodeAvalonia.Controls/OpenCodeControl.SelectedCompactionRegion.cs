using Avalonia.Threading;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl
{
    private Task? _presentationPreSyncDrainTask;

    private void RequestSelectedCompactionRegionTransition(OpenCodeCompactionSummaryViewItem summary)
    {
        RunUiAction(() => TransitionSelectedCompactionRegionAsync(summary));
    }

    private async Task TransitionSelectedCompactionRegionAsync(OpenCodeCompactionSummaryViewItem summary)
    {
        if (_activeSession is not IOpenCodeTranscriptHistorySession history)
        {
            return;
        }

        if (!summary.IsExpanded)
        {
            await history.SelectCompactionRegionAsync(null).ConfigureAwait(false);
            await history.DrainPresentationAsync().ConfigureAwait(false);
            return;
        }

        if (summary.Descriptor is not { } descriptor
            || !history.TranscriptBaseline.Regions.Contains(descriptor))
        {
            return;
        }

        try
        {
            var selection = history.SelectCompactionRegionAsync(descriptor);
            await Dispatcher.UIThread.InvokeAsync(() => summary.ApplySelectedRegion(history.SelectedCompactionRegion));
            await selection.ConfigureAwait(false);
            await Dispatcher.UIThread.InvokeAsync(() => summary.ApplySelectedRegion(history.SelectedCompactionRegion));
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void ResetSelectedCompactionPresentation()
    {
        foreach (var summary in EnumerateCompactionSummaries())
        {
            _viewModel.DiscardNestedTranscriptExpansionState(summary.Messages);
            summary.ResetVolatileState();
        }

    }

    private void RevalidateSelectedCompactionPresentation()
    {
        var drain = BeginPresentationDrainIfInvalid(out _);
        if (drain is not null)
        {
            RunUiAction(() => CompleteStandalonePresentationDrainAsync(drain));
        }
    }

    private async Task CompleteStandalonePresentationDrainAsync(Task drain)
    {
        try
        {
            await drain.ConfigureAwait(false);
        }
        finally
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (ReferenceEquals(_presentationPreSyncDrainTask, drain))
                {
                    _presentationPreSyncDrainTask = null;
                }
            });
        }
    }

    private Task? BeginPresentationDrainIfInvalid(out bool started)
    {
        started = false;
        var hasExpandedSummary = EnumerateCompactionSummaries().Any(static summary => summary.IsExpanded);
        if (!hasExpandedSummary
            || _isAttachedToVisualTree
            && IsEffectivelyVisible
            && EffectiveFeatureToggles().ShowCompactionRecall
            && _activeSession?.Capabilities.SupportsCompactionRecall == true)
        {
            return null;
        }

        if (_presentationPreSyncDrainTask is not null)
        {
            return _presentationPreSyncDrainTask;
        }

        started = true;
        return _presentationPreSyncDrainTask = DrainPresentationAsync();
    }

    public async Task DrainPresentationAsync()
    {
        if (_activeSession is IOpenCodeTranscriptHistorySession history)
        {
            await history.SelectCompactionRegionAsync(null).ConfigureAwait(false);
            await history.DrainPresentationAsync().ConfigureAwait(false);
        }

        Task renderDrain = Task.CompletedTask;
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            var summaries = EnumerateCompactionSummaries().ToArray();
            renderDrain = _viewModel.RetireMessageRenderStatesAsync(
                summaries.SelectMany(static summary => summary.Messages).Select(static message => message.Id));
            foreach (var summary in summaries)
            {
                _viewModel.DiscardNestedTranscriptExpansionState(summary.Messages);
                summary.ResetVolatileState();
            }
        });
        await renderDrain.ConfigureAwait(false);
    }

    private IEnumerable<OpenCodeCompactionSummaryViewItem> EnumerateCompactionSummaries() =>
        _viewModel.Messages
            .SelectMany(static message => message.Blocks)
            .Select(static block => block.CompactionSummary)
            .Where(static summary => summary is not null)
            .Select(static summary => summary!);
}
