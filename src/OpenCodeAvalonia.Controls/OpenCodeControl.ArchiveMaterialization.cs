using Avalonia.Threading;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl
{
    private Task? _archivePreSyncDrainTask;
    private long _archiveTransitionGeneration;

    private void RequestArchiveMaterializationTransition(OpenCodeCompactionSummaryViewItem summary)
    {
        var generation = Interlocked.Increment(ref _archiveTransitionGeneration);
        RunUiAction(() => TransitionArchiveMaterializationAsync(summary, generation));
    }

    private async Task TransitionArchiveMaterializationAsync(
        OpenCodeCompactionSummaryViewItem summary,
        long generation)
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

        var recallGeneration = await Dispatcher.UIThread.InvokeAsync(summary.BeginFallbackRecall);
        if (generation != Interlocked.Read(ref _archiveTransitionGeneration)
            || summary.Descriptor is not { } descriptor
            || !history.TranscriptBaseline.Regions.Contains(descriptor))
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
                summary.ApplyFallbackRecallFailure(recallGeneration, "This compacted range is stale or unavailable."));
            return;
        }

        try
        {
            await history.SelectCompactionRegionAsync(descriptor).ConfigureAwait(false);
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (generation != Interlocked.Read(ref _archiveTransitionGeneration)
                    || !summary.ApplyFallbackRecall(recallGeneration, history.SelectedCompactionRegion))
                {
                    summary.ApplyFallbackRecallFailure(recallGeneration, "This compacted range is stale or unavailable.");
                }
            });
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
                summary.ApplyFallbackRecallFailure(recallGeneration, "This compacted range is stale or unavailable."));
        }
    }

    private void CancelActiveArchiveMaterialization()
    {
        Interlocked.Increment(ref _archiveTransitionGeneration);
        foreach (var summary in EnumerateCompactionSummaries())
        {
            summary.ResetVolatileState();
        }

    }

    private void RevalidateActiveArchiveMaterialization()
    {
        var drain = BeginArchiveDrainIfInvalid(out _);
        if (drain is not null)
        {
            RunUiAction(() => CompleteStandaloneArchiveDrainAsync(drain));
        }
    }

    private async Task CompleteStandaloneArchiveDrainAsync(Task drain)
    {
        try
        {
            await drain.ConfigureAwait(false);
        }
        finally
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (ReferenceEquals(_archivePreSyncDrainTask, drain))
                {
                    _archivePreSyncDrainTask = null;
                }
            });
        }
    }

    private Task? BeginArchiveDrainIfInvalid(out bool started)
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

        Interlocked.Increment(ref _archiveTransitionGeneration);
        if (_archivePreSyncDrainTask is not null)
        {
            return _archivePreSyncDrainTask;
        }

        started = true;
        return _archivePreSyncDrainTask = DrainPresentationAsync();
    }

    public async Task DrainPresentationAsync()
    {
        Interlocked.Increment(ref _archiveTransitionGeneration);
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
