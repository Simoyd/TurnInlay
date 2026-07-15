using Avalonia.Threading;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl
{
    private sealed class ArchiveMaterializationScope : IDisposable
    {
        public ArchiveMaterializationScope(
            IOpenCodeTranscriptWindowSession session,
            OpenCodeCompactionSummaryViewItem summary,
            OpenCodeCompactionArchiveDescriptor descriptor,
            string sourceGeneration,
            string windowRevision)
        {
            Session = session;
            Summary = summary;
            Descriptor = descriptor;
            SourceGeneration = sourceGeneration;
            WindowRevision = windowRevision;
        }

        public IOpenCodeTranscriptWindowSession Session { get; }

        public OpenCodeCompactionSummaryViewItem Summary { get; }

        public OpenCodeCompactionArchiveDescriptor Descriptor { get; }

        public string SourceGeneration { get; }

        public string WindowRevision { get; }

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

        public void Dispose()
        {
            Cancellation.Dispose();
        }
    }

    private readonly SemaphoreSlim _archiveTransitionGate = new(1, 1);
    private static readonly SemaphoreSlim SourceArchiveCoordinatorGate = new(1, 1);
    private static readonly Dictionary<string, WeakReference<OpenCodeControl>> SourceArchiveOwners = new(StringComparer.Ordinal);
    private ArchiveMaterializationScope? _activeArchiveScope;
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
        Task operation = Task.CompletedTask;
        await SourceArchiveCoordinatorGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await _archiveTransitionGate.WaitAsync().ConfigureAwait(false);
            try
            {
                await EvictActiveArchiveScopeAsync().ConfigureAwait(false);
                if (generation != Interlocked.Read(ref _archiveTransitionGeneration)
                    || !summary.IsExpanded)
                {
                    return;
                }

                var generationToken = await Dispatcher.UIThread.InvokeAsync(summary.BeginFallbackRecall);
                if (_activeSession is not IOpenCodeTranscriptWindowSession windowSession
                    || summary.Descriptor is not { } descriptor
                    || string.IsNullOrWhiteSpace(summary.SourceGeneration)
                    || string.IsNullOrWhiteSpace(windowSession.TranscriptWindow.WindowRevision)
                    || !IsCurrentDescriptor(windowSession.TranscriptWindow, summary.SourceGeneration, windowSession.TranscriptWindow.WindowRevision, descriptor))
                {
                    await Dispatcher.UIThread.InvokeAsync(() =>
                        summary.ApplyFallbackRecallFailure(generationToken, "This compacted range is stale or unavailable."));
                    return;
                }

                if (SourceArchiveOwners.TryGetValue(summary.SourceGeneration, out var priorOwnerReference)
                    && priorOwnerReference.TryGetTarget(out var priorOwner)
                    && !ReferenceEquals(priorOwner, this))
                {
                    await priorOwner.DrainArchiveMaterializationCoreAsync().ConfigureAwait(false);
                }

                var scope = new ArchiveMaterializationScope(
                    windowSession,
                    summary,
                    descriptor,
                    summary.SourceGeneration,
                    windowSession.TranscriptWindow.WindowRevision);
                _activeArchiveScope = scope;
                SourceArchiveOwners[summary.SourceGeneration] = new WeakReference<OpenCodeControl>(this);
                scope.Operation = RecallAndApplyArchiveAsync(scope, generationToken);
                operation = scope.Operation;
            }
            finally
            {
                _archiveTransitionGate.Release();
            }
        }
        finally
        {
            SourceArchiveCoordinatorGate.Release();
        }

        await operation.ConfigureAwait(false);
    }

    private async Task RecallAndApplyArchiveAsync(ArchiveMaterializationScope scope, int generation)
    {
        await Task.Yield();
        try
        {
            var range = await scope.Session
                .RecallCompactedRangeAsync(scope.Descriptor, scope.Cancellation.Token)
                .ConfigureAwait(false);
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (ReferenceEquals(Volatile.Read(ref _activeArchiveScope), scope))
                {
                    scope.Summary.ApplyFallbackRecall(generation, range);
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

    private static bool IsCurrentDescriptor(
        OpenCodeTranscriptWindow window,
        string sourceGeneration,
        string windowRevision,
        OpenCodeCompactionArchiveDescriptor descriptor)
    {
        return window.IsArchiveEligible
               && string.Equals(window.SourceGeneration, sourceGeneration, StringComparison.Ordinal)
               && string.Equals(window.WindowRevision, windowRevision, StringComparison.Ordinal)
               && window.ArchiveDescriptors.Any(candidate =>
                   string.Equals(candidate.ArchiveId, descriptor.ArchiveId, StringComparison.Ordinal)
                   && string.Equals(candidate.ArchiveRevision, descriptor.ArchiveRevision, StringComparison.Ordinal)
                   && candidate == descriptor);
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
        if (SourceArchiveOwners.TryGetValue(scope.SourceGeneration, out var ownerReference)
            && ownerReference.TryGetTarget(out var owner)
            && ReferenceEquals(owner, this))
        {
            SourceArchiveOwners.Remove(scope.SourceGeneration);
        }

        try
        {
            await scope.Operation.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (scope.Cancellation.IsCancellationRequested)
        {
        }
        finally
        {
            await Dispatcher.UIThread.InvokeAsync(scope.Summary.ResetVolatileState);
            scope.Dispose();
        }
    }

    private void CancelActiveArchiveMaterialization()
    {
        Volatile.Read(ref _activeArchiveScope)?.Cancel();
    }

    private void RevalidateActiveArchiveMaterialization()
    {
        var scope = Volatile.Read(ref _activeArchiveScope);
        if (scope is null
            || _activeSession is IOpenCodeTranscriptWindowSession currentSession
            && ReferenceEquals(currentSession, scope.Session)
            && IsCurrentDescriptor(currentSession.TranscriptWindow, scope.SourceGeneration, scope.WindowRevision, scope.Descriptor))
        {
            return;
        }

        Interlocked.Increment(ref _archiveTransitionGeneration);
        scope.Cancel();
        RunUiAction(DrainArchiveMaterializationAsync);
    }

    public async Task DrainArchiveMaterializationAsync()
    {
        Interlocked.Increment(ref _archiveTransitionGeneration);
        await SourceArchiveCoordinatorGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await DrainArchiveMaterializationCoreAsync().ConfigureAwait(false);
        }
        finally
        {
            SourceArchiveCoordinatorGate.Release();
        }
    }

    private async Task DrainArchiveMaterializationCoreAsync()
    {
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
