using System.Collections.Concurrent;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class BoundedSemanticObserverLaneTests
{
    [Fact]
    public async Task SaturatedChangedLaneRetainsAllPendingChangeKinds()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var observed = new ConcurrentQueue<OpenCodeSessionChangedEventArgs>();
        var dispatchCount = 0;
        var lane = new BoundedSemanticObserverLane<OpenCodeSessionChangedEventArgs>(
            1,
            static _ => "changed",
            static (existing, next) => new OpenCodeSessionChangedEventArgs(existing.Kind | next.Kind),
            args =>
            {
                observed.Enqueue(args);
                if (Interlocked.Increment(ref dispatchCount) == 1)
                {
                    entered.TrySetResult();
                    release.Task.GetAwaiter().GetResult();
                }
            });

        try
        {
            lane.Publish(new OpenCodeSessionChangedEventArgs(OpenCodeSessionChangeKind.State));
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));

            lane.Publish(new OpenCodeSessionChangedEventArgs(OpenCodeSessionChangeKind.Transcript));
            lane.Publish(new OpenCodeSessionChangedEventArgs(OpenCodeSessionChangeKind.Error));
            lane.Publish(new OpenCodeSessionChangedEventArgs(OpenCodeSessionChangeKind.Capabilities));
            release.TrySetResult();

            await WaitUntilAsync(() => observed.Count == 2, TimeSpan.FromSeconds(3));
            var merged = observed.ToArray()[1];
            Assert.True(merged.HasChange(OpenCodeSessionChangeKind.Transcript));
            Assert.True(merged.HasChange(OpenCodeSessionChangeKind.Error));
            Assert.True(merged.HasChange(OpenCodeSessionChangeKind.Capabilities));
        }
        finally
        {
            release.TrySetResult();
            lane.Stop();
        }
    }

    [Fact]
    public async Task SaturatedLaneMergesMatchingKeyWithoutDiscardingOtherPendingKey()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var observed = new ConcurrentQueue<Notification>();
        var dispatchCount = 0;
        var lane = new BoundedSemanticObserverLane<Notification>(
            2,
            static item => item.Key,
            static (_, next) => next,
            item =>
            {
                observed.Enqueue(item);
                if (Interlocked.Increment(ref dispatchCount) == 1)
                {
                    entered.TrySetResult();
                    release.Task.GetAwaiter().GetResult();
                }
            });

        try
        {
            lane.Publish(new Notification("executing", 0));
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));

            lane.Publish(new Notification("fault", 1));
            lane.Publish(new Notification("approval", 1));
            lane.Publish(new Notification("fault", 2));
            release.TrySetResult();

            await WaitUntilAsync(() => observed.Count == 3, TimeSpan.FromSeconds(3));
            Assert.Equal(
                [new Notification("executing", 0), new Notification("fault", 2), new Notification("approval", 1)],
                observed);
        }
        finally
        {
            release.TrySetResult();
            lane.Stop();
        }
    }

    [Fact]
    public async Task DequeueSettlementCompletesBeforeDispatchAndSurvivesHandlerFailure()
    {
        var firstEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var allDispatched = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var observed = new ConcurrentQueue<Notification>();
        var lane = new BoundedSemanticObserverLane<Notification>(
            2,
            static item => item.Key,
            static (_, next) => next,
            item =>
            {
                observed.Enqueue(item);
                if (item.Revision == 1)
                {
                    firstEntered.TrySetResult();
                    releaseFirst.Task.GetAwaiter().GetResult();
                    throw new InvalidOperationException("observer failure");
                }

                if (observed.Count == 3)
                {
                    allDispatched.TrySetResult();
                }
            });

        try
        {
            lane.Publish(new Notification("first", 1));
            await firstEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));

            lane.Publish(new Notification("second", 2));
            var reservation = lane.ReserveAfterPendingDequeue();
            Assert.NotNull(reservation);
            Assert.False(reservation.Dequeued.IsCompleted);
            releaseFirst.TrySetResult();

            await reservation!.Dequeued.WaitAsync(TimeSpan.FromSeconds(3));
            reservation.Fulfill(new Notification("after-second", 3));
            await allDispatched.Task.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal(
                [new Notification("second", 2), new Notification("after-second", 3)],
                observed.Skip(1));
        }
        finally
        {
            releaseFirst.TrySetResult();
            lane.Stop();
        }
    }

    [Fact]
    public async Task StopSettlesPendingDequeueWithoutDispatchingIt()
    {
        var firstEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var observed = new ConcurrentQueue<Notification>();
        var lane = new BoundedSemanticObserverLane<Notification>(
            1,
            static item => item.Key,
            static (_, next) => next,
            item =>
            {
                observed.Enqueue(item);
                if (item.Revision == 1)
                {
                    firstEntered.TrySetResult();
                    releaseFirst.Task.GetAwaiter().GetResult();
                }
            });

        try
        {
            lane.Publish(new Notification("first", 1));
            await firstEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            var reservation = lane.PublishAndReserveAfterDequeue(new Notification("second", 2));
            Assert.NotNull(reservation);

            lane.Stop();

            await reservation!.Dequeued.WaitAsync(TimeSpan.FromSeconds(3));
            reservation.Release();
            releaseFirst.TrySetResult();
            await Task.Delay(50);
            Assert.Equal([new Notification("first", 1)], observed);
        }
        finally
        {
            releaseFirst.TrySetResult();
            lane.Stop();
        }
    }

    [Fact]
    public async Task CompleteDrainsAcceptedSequenceAndRejectsLatePublication()
    {
        var observed = new ConcurrentQueue<Notification>();
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var lane = new BoundedSemanticObserverLane<Notification>(
            4,
            static item => item.Key,
            static (_, next) => next,
            item =>
            {
                observed.Enqueue(item);
                if (observed.Count == 2)
                {
                    completed.TrySetResult();
                }
            });

        lane.Publish(new Notification("first", 1));
        lane.Publish(new Notification("second", 2));
        lane.Complete();
        lane.Publish(new Notification("late", 3));

        await completed.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal([new Notification("first", 1), new Notification("second", 2)], observed);
        lane.Stop();
    }

    [Fact]
    public async Task ReservationSettlesExactlyOnceAcrossFulfillReleaseAndComplete()
    {
        var firstEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reservationSequenceDispatched = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var observed = new ConcurrentQueue<Notification>();
        var lane = new BoundedSemanticObserverLane<Notification>(
            2,
            static item => item.Key,
            static (_, next) => next,
            item =>
            {
                if (item.Revision == 1)
                {
                    firstEntered.TrySetResult();
                    releaseFirst.Task.GetAwaiter().GetResult();
                    return;
                }

                observed.Enqueue(item);
                if (observed.Count == 2)
                {
                    reservationSequenceDispatched.TrySetResult();
                }
            });

        try
        {
            lane.Publish(new Notification("first", 1));
            await firstEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            var reservation = lane.PublishAndReserveAfterDequeue(new Notification("reserved", 2));
            Assert.NotNull(reservation);
            lane.Complete();
            releaseFirst.TrySetResult();
            await reservation!.Dequeued.WaitAsync(TimeSpan.FromSeconds(3));

            reservation.Fulfill(new Notification("after", 3));
            reservation.Release();
            reservation.Fulfill(new Notification("duplicate", 4));

            await reservationSequenceDispatched.Task.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal(
                [new Notification("reserved", 2), new Notification("after", 3)],
                observed);
        }
        finally
        {
            releaseFirst.TrySetResult();
            lane.Stop();
        }
    }

    private static async Task WaitUntilAsync(Func<bool> predicate, TimeSpan timeout)
    {
        using var cts = new CancellationTokenSource(timeout);
        while (!predicate())
        {
            await Task.Delay(10, cts.Token);
        }
    }

    private sealed record Notification(string Key, int Revision);
}
