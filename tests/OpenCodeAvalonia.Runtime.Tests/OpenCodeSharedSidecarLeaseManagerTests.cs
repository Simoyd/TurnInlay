using System.Diagnostics;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class OpenCodeSharedSidecarLeaseManagerTests
{
    [Fact]
    public async Task ConcurrentSameKeyAcquireCoalescesStartup()
    {
        var factory = new FakeSidecarProcessFactory { StartGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) };
        var manager = new OpenCodeSharedSidecarLeaseManager(factory);
        var request = CreateRequest("workspace-a");

        var first = manager.AcquireAsync(request, CancellationToken.None);
        var second = manager.AcquireAsync(request, CancellationToken.None);

        await WaitUntilAsync(() => factory.StartCount == 1, TimeSpan.FromSeconds(3));
        factory.StartGate.SetResult();

        await using var firstLease = await first;
        await using var secondLease = await second;

        Assert.Equal(firstLease.Endpoint, secondLease.Endpoint);
        Assert.Equal(1, factory.StartCount);
        Assert.Equal(1, manager.ActiveEntryCount);
    }

    [Fact]
    public async Task LeaseDisposalKeepsProcessAliveUntilLastReference()
    {
        var factory = new FakeSidecarProcessFactory();
        var manager = new OpenCodeSharedSidecarLeaseManager(factory);
        var request = CreateRequest("workspace-a");

        var firstLease = await manager.AcquireAsync(request, CancellationToken.None);
        var secondLease = await manager.AcquireAsync(request, CancellationToken.None);
        var process = Assert.Single(factory.Processes);

        await firstLease.DisposeAsync();

        Assert.Equal(0, process.DisposeCount);
        Assert.True(process.IsRunning);
        Assert.Equal(1, manager.ActiveEntryCount);

        await secondLease.DisposeAsync();

        Assert.Equal(1, process.DisposeCount);
        Assert.False(process.IsRunning);
        Assert.Equal(0, manager.ActiveEntryCount);
    }

    [Fact]
    public async Task StartupFailureRemovesEntryAndAllowsRetry()
    {
        var factory = new FakeSidecarProcessFactory { FailNextStart = true };
        var manager = new OpenCodeSharedSidecarLeaseManager(factory);
        var request = CreateRequest("workspace-a");

        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.AcquireAsync(request, CancellationToken.None));
        Assert.Equal(0, manager.ActiveEntryCount);

        await using var lease = await manager.AcquireAsync(request, CancellationToken.None);

        Assert.Equal(2, factory.StartCount);
        Assert.Equal(new Uri("http://127.0.0.1:10002/"), lease.Endpoint);
        Assert.Equal(1, manager.ActiveEntryCount);
    }

    [Fact]
    public async Task CancelledAcquireReleasesPendingStartupEntry()
    {
        var factory = new FakeSidecarProcessFactory { StartGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) };
        var manager = new OpenCodeSharedSidecarLeaseManager(factory);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => manager.AcquireAsync(CreateRequest("workspace-a"), cancellation.Token));

        await WaitUntilAsync(() => manager.ActiveEntryCount == 0, TimeSpan.FromSeconds(3));
        Assert.Equal(1, factory.StartCount);
        Assert.Empty(factory.Processes);
    }

    [Fact]
    public async Task DifferentWorkspacesShareOneProcessWithSeparateWorkspaceCaches()
    {
        var factory = new FakeSidecarProcessFactory();
        var manager = new OpenCodeSharedSidecarLeaseManager(factory);

        await using var firstLease = await manager.AcquireAsync(CreateRequest("workspace-a"), CancellationToken.None);
        await using var secondLease = await manager.AcquireAsync(CreateRequest("workspace-b"), CancellationToken.None);

        Assert.Equal(firstLease.Endpoint, secondLease.Endpoint);
        Assert.Equal(1, factory.StartCount);
        Assert.Equal(1, manager.ActiveEntryCount);
        Assert.NotNull(firstLease.BootstrapCache);
        Assert.NotNull(secondLease.BootstrapCache);
        Assert.NotSame(firstLease.BootstrapCache, secondLease.BootstrapCache);
        Assert.Same(firstLease.GlobalEventHub, secondLease.GlobalEventHub);
    }

    [Fact]
    public async Task DifferentLaunchOptionsStartSeparateProcesses()
    {
        var factory = new FakeSidecarProcessFactory();
        var manager = new OpenCodeSharedSidecarLeaseManager(factory);

        await using var firstLease = await manager.AcquireAsync(CreateRequest("workspace-a"), CancellationToken.None);
        await using var secondLease = await manager.AcquireAsync(CreateRequest("workspace-b", port: 12345), CancellationToken.None);

        Assert.NotEqual(firstLease.Endpoint, secondLease.Endpoint);
        Assert.Equal(2, factory.StartCount);
        Assert.Equal(2, manager.ActiveEntryCount);
    }

    [Fact]
    public async Task ExitedProcessIsNotReusedForNewAcquire()
    {
        var factory = new FakeSidecarProcessFactory();
        var manager = new OpenCodeSharedSidecarLeaseManager(factory);
        var request = CreateRequest("workspace-a");

        var firstLease = await manager.AcquireAsync(request, CancellationToken.None);
        var firstProcess = Assert.Single(factory.Processes);
        firstProcess.Exit();

        var secondLease = await manager.AcquireAsync(request, CancellationToken.None);

        Assert.Equal(2, factory.StartCount);
        Assert.NotEqual(firstLease.Endpoint, secondLease.Endpoint);

        await firstLease.DisposeAsync();
        await secondLease.DisposeAsync();
    }

    private static OpenCodeSidecarLeaseRequest CreateRequest(string workspace, int port = 0)
    {
        return new OpenCodeSidecarLeaseRequest(
            Path.Combine(Path.GetTempPath(), workspace),
            "127.0.0.1",
            port,
            PureMode: false);
    }

    private static async Task WaitUntilAsync(Func<bool> predicate, TimeSpan timeout)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (predicate())
            {
                return;
            }

            await Task.Delay(20);
        }

        Assert.True(predicate(), "Condition was not satisfied before timeout.");
    }

    private sealed class FakeSidecarProcessFactory : IOpenCodeSidecarProcessFactory
    {
        private readonly object _sync = new();

        public TaskCompletionSource? StartGate { get; init; }

        public bool FailNextStart { get; set; }

        public int StartCount { get; private set; }

        public List<FakeServerProcess> Processes { get; } = [];

        public Task<OpenCodeSidecarLaunch> CreateLaunchAsync(OpenCodeSidecarLeaseRequest request, CancellationToken cancellationToken)
        {
            var key = new OpenCodeSidecarLeaseKey(
                request.Hostname,
                request.Port,
                request.PureMode,
                "fake-selected-sidecar",
                OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
                OpenCodeRuntimeSidecarIdentityKind.Dev,
                OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit,
                "fake-launch-environment");
            return Task.FromResult(new OpenCodeSidecarLaunch(new ProcessStartInfo("fake-opencode"), "fake sidecar", key));
        }

        public async Task<IOpenCodeServerProcess> StartAsync(OpenCodeSidecarLaunch launch, CancellationToken cancellationToken)
        {
            int startNumber;
            lock (_sync)
            {
                startNumber = ++StartCount;
            }

            if (StartGate is not null)
            {
                await StartGate.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            }

            if (FailNextStart)
            {
                FailNextStart = false;
                throw new InvalidOperationException("fake startup failure");
            }

            var process = new FakeServerProcess(new Uri($"http://127.0.0.1:{10000 + startNumber}/"));
            lock (_sync)
            {
                Processes.Add(process);
            }

            return process;
        }
    }

    private sealed class FakeServerProcess(Uri endpoint) : IOpenCodeServerProcess
    {
        private int _disposed;
        private int _exited;

        public Uri Endpoint { get; } = endpoint;

        public bool IsRunning => Volatile.Read(ref _disposed) == 0 && Volatile.Read(ref _exited) == 0;

        public int DisposeCount => Volatile.Read(ref _disposed);

        public void Exit()
        {
            Interlocked.Exchange(ref _exited, 1);
        }

        public ValueTask DisposeAsync()
        {
            Interlocked.Increment(ref _disposed);
            return ValueTask.CompletedTask;
        }
    }
}
