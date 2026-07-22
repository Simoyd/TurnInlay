using Avalonia.Threading;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl
{
    private sealed class TranscriptPresentationScope(
        IOpenCodeTranscriptHistorySession session,
        OpenCodeCompactionSummaryViewItem summary,
        OpenCodeCompactionRegionDescriptor descriptor) : IDisposable
    {
        public IOpenCodeTranscriptHistorySession Session { get; } = session;
        public OpenCodeCompactionSummaryViewItem Summary { get; } = summary;
        public OpenCodeCompactionRegionDescriptor Descriptor { get; } = descriptor;
        public CancellationTokenSource Cancellation { get; } = new();
        public Task Operation { get; set; } = Task.CompletedTask;

        public void Cancel()
        {
            try
            {
                Cancellation.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
        }

        public void Dispose() => Cancellation.Dispose();
    }

    private readonly SemaphoreSlim _archiveTransitionGate = new(1, 1);
    private TranscriptPresentationScope? _activeArchiveScope;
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
        await _archiveTransitionGate.WaitAsync().ConfigureAwait(false);
        Task operation = Task.CompletedTask;
        try
        {
            await EvictActiveArchiveScopeAsync().ConfigureAwait(false);
            if (generation != Interlocked.Read(ref _archiveTransitionGeneration) || !summary.IsExpanded)
            {
                return;
            }

            var recallGeneration = await Dispatcher.UIThread.InvokeAsync(summary.BeginFallbackRecall);
            if (_activeSession is not IOpenCodeTranscriptHistorySession history
                || summary.Descriptor is not { } descriptor
                || !history.TranscriptBaseline.Regions.Contains(descriptor))
            {
                await Dispatcher.UIThread.InvokeAsync(() =>
                    summary.ApplyFallbackRecallFailure(recallGeneration, "This compacted range is stale or unavailable."));
                return;
            }

            var scope = new TranscriptPresentationScope(history, summary, descriptor);
            _activeArchiveScope = scope;
            scope.Operation = LoadAndApplyRegionAsync(scope, recallGeneration);
            operation = scope.Operation;
        }
        finally
        {
            _archiveTransitionGate.Release();
        }

        await operation.ConfigureAwait(false);
    }

    private async Task LoadAndApplyRegionAsync(TranscriptPresentationScope scope, int generation)
    {
        try
        {
            await scope.Session.SelectCompactionRegionAsync(scope.Descriptor, scope.Cancellation.Token).ConfigureAwait(false);
            var body = scope.Session.SelectedCompactionRegion;
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (ReferenceEquals(Volatile.Read(ref _activeArchiveScope), scope))
                {
                    scope.Summary.ApplyFallbackRecall(generation, body);
                    _viewModel.RefreshMaterializedToolChildSessionNavigationTargets(
                        _lastPublishedSessionBoundTasks,
                        EffectiveFeatureToggles().ShowChildSessions);
                }
            });
        }
        catch (OperationCanceledException) when (scope.Cancellation.IsCancellationRequested)
        {
        }
        catch
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (ReferenceEquals(Volatile.Read(ref _activeArchiveScope), scope))
                {
                    scope.Summary.ApplyFallbackRecallFailure(generation, "This compacted range is stale or unavailable.");
                }
            });
        }
    }

    private async Task EvictActiveArchiveScopeAsync()
    {
        var scope = _activeArchiveScope;
        _activeArchiveScope = null;
        if (scope is null)
        {
            return;
        }

        scope.Cancel();
        try
        {
            await scope.Operation.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (scope.Cancellation.IsCancellationRequested)
        {
        }
        finally
        {
            await scope.Session.SelectCompactionRegionAsync(null).ConfigureAwait(false);
            await scope.Session.DrainPresentationAsync().ConfigureAwait(false);
            Task renderDrain = Task.CompletedTask;
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                renderDrain = _viewModel.RetireMessageRenderStatesAsync(scope.Summary.Messages.Select(static message => message.Id));
                scope.Summary.ResetVolatileState();
            });
            await renderDrain.ConfigureAwait(false);
            scope.Dispose();
        }
    }

    private void CancelActiveArchiveMaterialization()
    {
        var scope = Volatile.Read(ref _activeArchiveScope);
        if (scope is null)
        {
            return;
        }

        scope.Summary.ResetVolatileState();
        scope.Cancel();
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
        var scope = Volatile.Read(ref _activeArchiveScope);
        if (scope is null
            || _isAttachedToVisualTree
            && IsEffectivelyVisible
            && EffectiveFeatureToggles().ShowCompactionRecall
            && _activeSession?.Capabilities.SupportsCompactionRecall == true
            && _activeSession is IOpenCodeTranscriptHistorySession currentSession
            && ReferenceEquals(currentSession, scope.Session)
            && currentSession.TranscriptBaseline.Regions.Contains(scope.Descriptor))
        {
            return null;
        }

        scope.Summary.ResetVolatileState();
        Interlocked.Increment(ref _archiveTransitionGeneration);
        scope.Cancel();
        if (_archivePreSyncDrainTask is not null)
        {
            return _archivePreSyncDrainTask;
        }

        started = true;
        return _archivePreSyncDrainTask = DrainArchiveMaterializationAsync();
    }

    public async Task DrainArchiveMaterializationAsync()
    {
        Interlocked.Increment(ref _archiveTransitionGeneration);
        await _archiveTransitionGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await EvictActiveArchiveScopeAsync().ConfigureAwait(false);
        }
        finally
        {
            _archiveTransitionGate.Release();
        }
    }
}
