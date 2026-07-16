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
