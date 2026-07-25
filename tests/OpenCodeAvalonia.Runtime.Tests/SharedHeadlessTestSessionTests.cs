using OpenCodeAvalonia.Testing;

namespace OpenCodeAvalonia.Runtime.Tests;

[Collection(RuntimeHeadlessCollection.Name)]
public sealed class SharedHeadlessTestSessionTests
{
    private readonly SharedHeadlessTestSession _session;

    public SharedHeadlessTestSessionTests(RuntimeHeadlessFixture fixture)
    {
        _session = fixture.Headless;
    }

    [Fact]
    public async Task CancellationAfterDispatchStartsDoesNotReleaseOrReuseSessionUntilActionSettles()
    {
        var actionStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseAction = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancellation = new CancellationTokenSource();

        var dispatch = _session.Dispatch(async () =>
        {
            actionStarted.TrySetResult();
            await releaseAction.Task;
        }, cancellation.Token);
        await actionStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));

        cancellation.Cancel();
        await Task.Delay(100);
        Assert.False(dispatch.IsCompleted, $"Cancellation must not report completion while dispatched Avalonia work is still active. Status={dispatch.Status}, Exception={dispatch.Exception}");

        releaseAction.TrySetResult();
        await dispatch.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.True(await _session.Dispatch(() => true, CancellationToken.None));
    }

    [Fact]
    public async Task CancellationBeforeDispatchFailsWithoutRunningAction()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var ran = false;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _session.Dispatch(() => ran = true, cancellation.Token));

        Assert.False(ran);
        Assert.True(await _session.Dispatch(() => true, CancellationToken.None));
    }
}

public sealed class SharedHeadlessTestSessionOwnershipTests
{
    [Fact]
    public void AcquisitionTimeoutFailsClosedWithoutStartingSession()
    {
        using var semaphore = new SemaphoreSlim(0, 1);
        var startCalled = false;

        var exception = Assert.Throws<TimeoutException>(() => new SharedHeadlessTestSession(
            semaphore,
            TimeSpan.FromMilliseconds(100),
            () =>
            {
                startCalled = true;
                return new RecordingDisposable();
            }));

        Assert.Contains("Avalonia.Headless session lease", exception.Message, StringComparison.Ordinal);
        Assert.False(startCalled);
        Assert.Equal(0, semaphore.CurrentCount);
    }

    [Fact]
    public void StartupFailureReleasesLeaseForNextFixture()
    {
        using var semaphore = new SemaphoreSlim(1, 1);
        Assert.Throws<InvalidOperationException>(() => new SharedHeadlessTestSession(
            semaphore,
            TimeSpan.FromSeconds(1),
            static () => throw new InvalidOperationException("startup failed")));
        Assert.Equal(1, semaphore.CurrentCount);

        using var second = new SharedHeadlessTestSession(
            semaphore,
            TimeSpan.FromSeconds(1),
            static () => new RecordingDisposable());
        Assert.Equal(0, semaphore.CurrentCount);
    }

    [Fact]
    public async Task SecondFixtureAcquiresOnlyAfterFirstSessionDisposalCompletes()
    {
        using var semaphore = new SemaphoreSlim(1, 1);
        var firstLifetime = new RecordingDisposable(() => Assert.Equal(0, semaphore.CurrentCount));
        using var first = new SharedHeadlessTestSession(
            semaphore,
            TimeSpan.FromSeconds(1),
            () => firstLifetime);

        var secondStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondAcquired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondTask = Task.Run(() =>
        {
            secondStarted.TrySetResult();
            using var second = new SharedHeadlessTestSession(
                semaphore,
                TimeSpan.FromSeconds(2),
                static () => new RecordingDisposable());
            secondAcquired.TrySetResult();
        });

        await secondStarted.Task.WaitAsync(TimeSpan.FromSeconds(1));
        await Task.Delay(100);
        Assert.False(secondAcquired.Task.IsCompleted);

        first.Dispose();
        await secondAcquired.Task.WaitAsync(TimeSpan.FromSeconds(1));
        await secondTask.WaitAsync(TimeSpan.FromSeconds(1));
        Assert.True(firstLifetime.Disposed);
        Assert.Equal(1, semaphore.CurrentCount);
    }

    private sealed class RecordingDisposable(Action? onDispose = null) : IDisposable
    {
        public bool Disposed { get; private set; }

        public void Dispose()
        {
            onDispose?.Invoke();
            Disposed = true;
        }
    }
}
