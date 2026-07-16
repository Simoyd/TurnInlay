using Avalonia.Threading;
using System.Collections.Concurrent;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl
{
    private const long MaxSourceArchiveReservationBytes = 192L * 1024 * 1024;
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
    private static readonly object SourceArchiveCoordinatorSync = new();
    private static readonly Dictionary<string, SourceArchiveCoordinator> SourceArchiveCoordinators = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, WeakReference<OpenCodeControl>> SourceArchiveOwners = new(StringComparer.Ordinal);
    private ArchiveMaterializationScope? _activeArchiveScope;
    private Task? _archivePreSyncDrainTask;
    private long _archiveTransitionGeneration;

    private sealed class SourceArchiveCoordinator
    {
        public SemaphoreSlim Gate { get; } = new(1, 1);

        public int LeaseCount { get; set; }

        public long ReservedBytes { get; set; }
    }

    private sealed class SourceArchiveCoordinatorLease : IDisposable
    {
        private readonly string _sourceGeneration;
        private readonly long _reservationBytes;
        private SourceArchiveCoordinator? _coordinator;

        public SourceArchiveCoordinatorLease(string sourceGeneration, SourceArchiveCoordinator coordinator, long reservationBytes)
        {
            _sourceGeneration = sourceGeneration;
            _reservationBytes = reservationBytes;
            _coordinator = coordinator;
        }

        public void Dispose()
        {
            var coordinator = Interlocked.Exchange(ref _coordinator, null);
            if (coordinator is null)
            {
                return;
            }

            coordinator.Gate.Release();
            lock (SourceArchiveCoordinatorSync)
            {
                coordinator.LeaseCount--;
                coordinator.ReservedBytes -= _reservationBytes;
                if (coordinator.LeaseCount == 0
                    && SourceArchiveCoordinators.TryGetValue(_sourceGeneration, out var current)
                    && ReferenceEquals(current, coordinator))
                {
                    SourceArchiveCoordinators.Remove(_sourceGeneration);
                    coordinator.Gate.Dispose();
                }
            }
        }
    }

    private static async Task<SourceArchiveCoordinatorLease> AcquireSourceArchiveCoordinatorAsync(string sourceGeneration, long reservationBytes = 0)
    {
        SourceArchiveCoordinator coordinator;
        lock (SourceArchiveCoordinatorSync)
        {
            if (!SourceArchiveCoordinators.TryGetValue(sourceGeneration, out coordinator!))
            {
                coordinator = new SourceArchiveCoordinator();
                SourceArchiveCoordinators.Add(sourceGeneration, coordinator);
            }

            coordinator.LeaseCount++;
        }

        var gateAcquired = false;
        try
        {
            await coordinator.Gate.WaitAsync().ConfigureAwait(false);
            gateAcquired = true;
            lock (SourceArchiveCoordinatorSync)
            {
                if (reservationBytes < 0
                    || reservationBytes > MaxSourceArchiveReservationBytes - coordinator.ReservedBytes)
                {
                    throw new InvalidDataException("The compacted range exceeds the safe per-source presentation reservation.");
                }

                coordinator.ReservedBytes += reservationBytes;
            }

            return new SourceArchiveCoordinatorLease(sourceGeneration, coordinator, reservationBytes);
        }
        catch
        {
            if (gateAcquired)
            {
                coordinator.Gate.Release();
            }

            lock (SourceArchiveCoordinatorSync)
            {
                coordinator.LeaseCount--;
                if (coordinator.LeaseCount == 0
                    && SourceArchiveCoordinators.TryGetValue(sourceGeneration, out var current)
                    && ReferenceEquals(current, coordinator))
                {
                    SourceArchiveCoordinators.Remove(sourceGeneration);
                    coordinator.Gate.Dispose();
                }
            }

            throw;
        }
    }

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
        if (string.IsNullOrWhiteSpace(summary.SourceGeneration))
        {
            return;
        }

        if (summary.Descriptor is not { } requestedDescriptor)
        {
            return;
        }

        var reservationBytes = checked(
            requestedDescriptor.DecodedBytes * 4L
            + requestedDescriptor.TextCodeUnits * 2L
            + requestedDescriptor.MessageCount * 512L
            + requestedDescriptor.PartCount * 256L);

        {
            using var sourceLease = await AcquireSourceArchiveCoordinatorAsync(summary.SourceGeneration, reservationBytes).ConfigureAwait(false);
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
            SourceArchiveOwners.TryRemove(scope.SourceGeneration, out _);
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
            && _activeSession is IOpenCodeTranscriptWindowSession currentSession
            && ReferenceEquals(currentSession, scope.Session)
            && IsCurrentDescriptor(currentSession.TranscriptWindow, scope.SourceGeneration, scope.WindowRevision, scope.Descriptor))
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
        var sourceGeneration = Volatile.Read(ref _activeArchiveScope)?.SourceGeneration;
        if (string.IsNullOrWhiteSpace(sourceGeneration))
        {
            await DrainArchiveMaterializationCoreAsync().ConfigureAwait(false);
            return;
        }

        using var sourceLease = await AcquireSourceArchiveCoordinatorAsync(sourceGeneration).ConfigureAwait(false);
        await DrainArchiveMaterializationCoreAsync().ConfigureAwait(false);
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
