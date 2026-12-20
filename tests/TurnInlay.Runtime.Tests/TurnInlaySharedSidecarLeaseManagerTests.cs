using System.Diagnostics;
using TurnInlay.Core;
using TurnInlay.Runtime;

namespace TurnInlay.Runtime.Tests;

public sealed class TurnInlaySharedSidecarLeaseManagerTests
{
    [Fact]
    public async Task ConcurrentSameKeyAcquireCoalescesStartup()
    {
        var factory = new FakeSidecarProcessFactory { StartGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) };
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);
        var request = CreateRequest("workspace-a");

        var first = manager.AcquireAsync(request, CancellationToken.None);
        var second = manager.AcquireAsync(request, CancellationToken.None);

        await WaitUntilAsync(() => factory.StartCount == 1, TimeSpan.FromSeconds(3));
        factory.StartGate.SetResult();

        await using var firstLease = await first;
        await using var secondLease = await second;

        Assert.Equal(firstLease.Endpoint, secondLease.Endpoint);
        Assert.Same(firstLease.Credentials, secondLease.Credentials);
        Assert.NotNull(firstLease.GlobalEventHub);
        Assert.Same(firstLease.GlobalEventHub, secondLease.GlobalEventHub);
        Assert.Equal(1, factory.StartCount);
        Assert.Equal(1, manager.ActiveEntryCount);
    }

    [Fact]
    public async Task ManyConcurrentFixedPortSameKeyAcquiresShareOneProcessAndHub()
    {
        var factory = new FakeSidecarProcessFactory { StartGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) };
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);
        var request = CreateRequest("workspace-a", port: 18080);

        var acquireTasks = Enumerable.Range(0, 8)
            .Select(_ => manager.AcquireAsync(request, CancellationToken.None))
            .ToArray();

        await WaitUntilAsync(() => factory.StartCount == 1, TimeSpan.FromSeconds(3));
        factory.StartGate.SetResult();

        var leases = await Task.WhenAll(acquireTasks);
        try
        {
            Assert.All(leases, lease => Assert.Equal(new Uri("http://127.0.0.1:18080/"), lease.Endpoint));
            Assert.All(leases, lease => Assert.Same(leases[0].Credentials, lease.Credentials));
            Assert.All(leases, lease => Assert.Same(leases[0].GlobalEventHub, lease.GlobalEventHub));
            Assert.Equal(1, factory.StartCount);
            Assert.Equal(1, manager.ActiveEntryCount);
        }
        finally
        {
            foreach (var lease in leases)
            {
                await lease.DisposeAsync();
            }
        }

        Assert.Equal(0, manager.ActiveEntryCount);
    }

    [Fact]
    public async Task CancelledConcurrentAcquireDoesNotCancelSharedStartupForRemainingWaiters()
    {
        var factory = new FakeSidecarProcessFactory { StartGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) };
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);
        var request = CreateRequest("workspace-a");
        using var cancelledWaiter = new CancellationTokenSource();

        var cancelledAcquire = manager.AcquireAsync(request, cancelledWaiter.Token);
        var remainingAcquire = manager.AcquireAsync(request, CancellationToken.None);
        var otherRemainingAcquire = manager.AcquireAsync(request, CancellationToken.None);

        await WaitUntilAsync(() => factory.StartCount == 1, TimeSpan.FromSeconds(3));
        cancelledWaiter.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelledAcquire);

        factory.StartGate.SetResult();
        await using var remainingLease = await remainingAcquire;
        await using var otherRemainingLease = await otherRemainingAcquire;

        Assert.Equal(1, factory.StartCount);
        Assert.Equal(remainingLease.Endpoint, otherRemainingLease.Endpoint);
        Assert.Same(remainingLease.GlobalEventHub, otherRemainingLease.GlobalEventHub);
        Assert.True(Assert.Single(factory.Processes).IsRunning);
        Assert.Equal(1, manager.ActiveEntryCount);
    }

    [Fact]
    public async Task ConcurrentSameResolutionAcquireCoalescesLaunchCreationBeforeStartup()
    {
        var factory = new FakeSidecarProcessFactory
        {
            CreateGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously),
            StartGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously),
        };
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);

        var first = manager.AcquireAsync(CreateRequest("workspace-a"), CancellationToken.None);
        var second = manager.AcquireAsync(CreateRequest("workspace-b"), CancellationToken.None);

        await WaitUntilAsync(() => factory.CreateCount == 1, TimeSpan.FromSeconds(3));
        Assert.Equal(0, factory.StartCount);

        factory.CreateGate.SetResult();
        await WaitUntilAsync(() => factory.StartCount == 1, TimeSpan.FromSeconds(3));
        factory.StartGate.SetResult();

        await using var firstLease = await first;
        await using var secondLease = await second;

        Assert.Equal(firstLease.Endpoint, secondLease.Endpoint);
        Assert.Equal(1, factory.CreateCount);
        Assert.Equal(1, factory.StartCount);
    }

    [Fact]
    public async Task CancelledLaunchResolutionWaiterDoesNotCancelRemainingWaiters()
    {
        var factory = new FakeSidecarProcessFactory { CreateGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) };
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);
        using var cancelledWaiter = new CancellationTokenSource();

        var cancelledAcquire = manager.AcquireAsync(CreateRequest("workspace-a"), cancelledWaiter.Token);
        var remainingAcquire = manager.AcquireAsync(CreateRequest("workspace-b"), CancellationToken.None);

        await WaitUntilAsync(() => factory.CreateCount == 1, TimeSpan.FromSeconds(3));
        cancelledWaiter.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelledAcquire);

        factory.CreateGate.SetResult();
        await using var remainingLease = await remainingAcquire;

        Assert.Equal(1, factory.CreateCount);
        Assert.Equal(1, factory.StartCount);
        Assert.True(Assert.Single(factory.Processes).IsRunning);
    }

    [Fact]
    public async Task AllCancelledLaunchResolutionWaitersAbandonEntryBeforeFreshAcquire()
    {
        var factory = new FakeSidecarProcessFactory
        {
            CreateGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously),
            IgnoreCreateGateCancellation = true,
        };
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);
        using var firstWaiter = new CancellationTokenSource();
        using var secondWaiter = new CancellationTokenSource();

        var firstAcquire = manager.AcquireAsync(CreateRequest("workspace-a"), firstWaiter.Token);
        var secondAcquire = manager.AcquireAsync(CreateRequest("workspace-b"), secondWaiter.Token);

        await WaitUntilAsync(() => factory.CreateCount == 1, TimeSpan.FromSeconds(3));
        firstWaiter.Cancel();
        secondWaiter.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => firstAcquire);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => secondAcquire);

        var freshAcquire = manager.AcquireAsync(CreateRequest("workspace-c"), CancellationToken.None);
        await WaitUntilAsync(() => factory.CreateCount == 2, TimeSpan.FromSeconds(3));

        Assert.Equal(0, factory.StartCount);

        factory.CreateGate.SetResult();
        await using var freshLease = await freshAcquire;

        Assert.Equal(2, factory.CreateCount);
        Assert.Equal(1, factory.StartCount);
        Assert.True(Assert.Single(factory.Processes).IsRunning);
    }

    [Fact]
    public async Task WrappedLaunchResolutionCancellationDoesNotLatchStartupFailure()
    {
        var factory = new FakeSidecarProcessFactory
        {
            CreateGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously),
            WrapCreateGateCancellation = true,
        };
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);
        using var cancellation = new CancellationTokenSource();

        var cancelledAcquire = manager.AcquireAsync(CreateRequest("workspace-a"), cancellation.Token);
        await WaitUntilAsync(() => factory.CreateCount == 1, TimeSpan.FromSeconds(3));

        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelledAcquire);
        await WaitUntilAsync(() => factory.WrappedCreateCancellationCount == 1, TimeSpan.FromSeconds(3));

        factory.CreateGate.SetResult();
        await using var lease = await manager.AcquireAsync(CreateRequest("workspace-a"), CancellationToken.None);

        Assert.Equal(2, factory.CreateCount);
        Assert.Equal(1, factory.StartCount);
        Assert.True(Assert.Single(factory.Processes).IsRunning);
    }

    [Fact]
    public async Task WrappedStartupCancellationDoesNotLatchStartupFailure()
    {
        var factory = new FakeSidecarProcessFactory
        {
            StartGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously),
            WrapStartGateCancellation = true,
        };
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);
        using var cancellation = new CancellationTokenSource();

        var cancelledAcquire = manager.AcquireAsync(CreateRequest("workspace-a"), cancellation.Token);
        await WaitUntilAsync(() => factory.StartCount == 1, TimeSpan.FromSeconds(3));

        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelledAcquire);
        await WaitUntilAsync(() => factory.WrappedStartCancellationCount == 1, TimeSpan.FromSeconds(3));

        factory.StartGate.SetResult();
        await using var lease = await manager.AcquireAsync(CreateRequest("workspace-a"), CancellationToken.None);

        Assert.Equal(2, factory.StartCount);
        Assert.Equal(new Uri("http://127.0.0.1:10002/"), lease.Endpoint);
    }

    [Fact]
    public async Task DirectLaunchResolutionCancellationWithoutManagerCancellationLatchesStartupFailure()
    {
        var factory = new FakeSidecarProcessFactory { ThrowCreateOperationCanceled = true };
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);

        var firstFailure = await Assert.ThrowsAsync<TurnInlayBuiltInSidecarStartupException>(() => manager.AcquireAsync(CreateRequest("workspace-a"), CancellationToken.None));

        var latchedFailure = await Assert.ThrowsAsync<InvalidOperationException>(() => manager.AcquireAsync(CreateRequest("workspace-a"), CancellationToken.None));

        Assert.Contains("launch resolution was canceled before manager-owned cancellation", firstFailure.Message, StringComparison.Ordinal);
        Assert.IsType<OperationCanceledException>(firstFailure.InnerException);
        Assert.Contains("Further built-in sidecar startup attempts are disabled", latchedFailure.Message, StringComparison.Ordinal);
        Assert.Same(firstFailure, latchedFailure.InnerException);
        Assert.Equal(1, factory.CreateCount);
        Assert.Equal(0, factory.StartCount);
    }

    [Fact]
    public async Task ExitedProcessBeforeLeaseLatchesStartupFailure()
    {
        var factory = new FakeSidecarProcessFactory { ReturnExitedProcess = true };
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);
        var request = CreateRequest("workspace-a");

        var firstFailure = await Assert.ThrowsAsync<TurnInlayBuiltInSidecarStartupException>(() => manager.AcquireAsync(request, CancellationToken.None));

        var latchedFailure = await Assert.ThrowsAsync<InvalidOperationException>(() => manager.AcquireAsync(request, CancellationToken.None));

        Assert.Contains("exited before it could be leased", firstFailure.Message, StringComparison.Ordinal);
        Assert.Contains("Further built-in sidecar startup attempts are disabled", latchedFailure.Message, StringComparison.Ordinal);
        Assert.Same(firstFailure, latchedFailure.InnerException);
        Assert.Equal(1, factory.CreateCount);
        Assert.Equal(1, factory.StartCount);
        Assert.Equal(0, manager.ActiveEntryCount);
        var process = Assert.Single(factory.Processes);
        Assert.False(process.IsRunning);
        Assert.Equal(1, process.DisposeCount);
    }

    [Fact]
    public async Task StartupFailureLatchIsScopedByAcquisitionTarget()
    {
        var factory = new FakeSidecarProcessFactory { FailManagedWslCreate = true };
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);
        var managedRequest = CreateManagedWslRequest("/home/operator/repo", "Ubuntu");
        var builtInRequest = CreateRequest("workspace-a");

        var managedFailure = await Assert.ThrowsAsync<TurnInlayBuiltInSidecarStartupException>(() => manager.AcquireAsync(managedRequest, CancellationToken.None));
        await using var builtInLease = await manager.AcquireAsync(builtInRequest, CancellationToken.None);
        var latchedManagedFailure = await Assert.ThrowsAsync<InvalidOperationException>(() => manager.AcquireAsync(managedRequest, CancellationToken.None));

        Assert.Contains("managed WSL launch creation failure", managedFailure.Message, StringComparison.Ordinal);
        Assert.Contains("same acquisition target", latchedManagedFailure.Message, StringComparison.Ordinal);
        Assert.Same(managedFailure, latchedManagedFailure.InnerException);
        Assert.Equal(new Uri("http://127.0.0.1:10001/"), builtInLease.Endpoint);
        Assert.Equal(2, factory.CreateCount);
        Assert.Equal(1, factory.StartCount);
    }

    [Fact]
    public async Task BuiltInAndManagedWslRequestsUseSeparateLeaseBuckets()
    {
        var factory = new FakeSidecarProcessFactory();
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);

        await using var builtInLease = await manager.AcquireAsync(CreateRequest("workspace-a"), CancellationToken.None);
        await using var managedLease = await manager.AcquireAsync(CreateManagedWslRequest("/home/operator/repo", "Ubuntu"), CancellationToken.None);

        Assert.NotEqual(builtInLease.Endpoint, managedLease.Endpoint);
        Assert.Equal(2, factory.CreateCount);
        Assert.Equal(2, factory.StartCount);
        Assert.Equal(2, manager.ActiveEntryCount);
    }

    [Fact]
    public async Task ManagedWslWorkspacesShareTheProcessAndEventHub()
    {
        var originalDevSourceLaunch = Environment.GetEnvironmentVariable("TURNINLAY_ENABLE_DEV_SOURCE_LAUNCH");
        var factory = new FakeSidecarProcessFactory();
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);
        TurnInlaySidecarLease? upperCaseLease = null;
        TurnInlaySidecarLease? lowerCaseLease = null;

        try
        {
            Environment.SetEnvironmentVariable("TURNINLAY_ENABLE_DEV_SOURCE_LAUNCH", null);
            upperCaseLease = await manager.AcquireAsync(CreateManagedWslRequest("/home/User/repo", "Ubuntu"), CancellationToken.None);
            lowerCaseLease = await manager.AcquireAsync(CreateManagedWslRequest("/home/user/repo", "Ubuntu"), CancellationToken.None);

            Assert.Equal(1, factory.StartCount);
            Assert.Equal(1, manager.ActiveEntryCount);
            Assert.NotNull(upperCaseLease.GlobalEventHub);
            Assert.Same(upperCaseLease.GlobalEventHub, lowerCaseLease.GlobalEventHub);
        }
        finally
        {
            if (lowerCaseLease is not null)
            {
                await lowerCaseLease.DisposeAsync();
            }

            if (upperCaseLease is not null)
            {
                await upperCaseLease.DisposeAsync();
            }

            Environment.SetEnvironmentVariable("TURNINLAY_ENABLE_DEV_SOURCE_LAUNCH", originalDevSourceLaunch);
        }
    }

    [Fact]
    public async Task LaunchResolutionFailureLatchesUntilExplicitReset()
    {
        var factory = new FakeSidecarProcessFactory { FailNextCreate = true };
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);

        var firstFailure = await Assert.ThrowsAsync<TurnInlayBuiltInSidecarStartupException>(() => manager.AcquireAsync(CreateRequest("workspace-a"), CancellationToken.None));

        var latchedFailure = await Assert.ThrowsAsync<InvalidOperationException>(() => manager.AcquireAsync(CreateRequest("workspace-a"), CancellationToken.None));

        Assert.Contains("fake launch creation failure", firstFailure.Message, StringComparison.Ordinal);
        Assert.Contains("Further built-in sidecar startup attempts are disabled", latchedFailure.Message, StringComparison.Ordinal);
        Assert.Same(firstFailure, latchedFailure.InnerException);
        Assert.Equal(1, factory.CreateCount);
        Assert.Equal(0, factory.StartCount);

        Assert.True(manager.ResetBuiltInSidecarStartupFailure());
        await using var lease = await manager.AcquireAsync(CreateRequest("workspace-a"), CancellationToken.None);

        Assert.Equal(2, factory.CreateCount);
        Assert.Equal(1, factory.StartCount);
        Assert.Equal(new Uri("http://127.0.0.1:10001/"), lease.Endpoint);
    }

    [Fact]
    public async Task CompletedLaunchResolutionIsRemovedBeforeLaterAcquire()
    {
        var factory = new FakeSidecarProcessFactory();
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);
        var request = CreateRequest("workspace-a");

        var firstLease = await manager.AcquireAsync(request, CancellationToken.None);
        await firstLease.DisposeAsync();

        await using var secondLease = await manager.AcquireAsync(request, CancellationToken.None);

        Assert.Equal(2, factory.CreateCount);
        Assert.Equal(2, factory.StartCount);
    }

    [Fact]
    public async Task LeaseDisposalKeepsProcessAliveUntilLastReference()
    {
        var factory = new FakeSidecarProcessFactory();
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);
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
    public async Task StartupFailureLatchesUntilExplicitReset()
    {
        var factory = new FakeSidecarProcessFactory { FailNextStart = true };
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);
        var request = CreateRequest("workspace-a");

        var firstFailure = await Assert.ThrowsAsync<TurnInlayBuiltInSidecarStartupException>(() => manager.AcquireAsync(request, CancellationToken.None));
        Assert.Equal(0, manager.ActiveEntryCount);

        var latchedFailure = await Assert.ThrowsAsync<InvalidOperationException>(() => manager.AcquireAsync(request, CancellationToken.None));

        Assert.Contains("fake startup failure", firstFailure.Message, StringComparison.Ordinal);
        Assert.Contains("Further built-in sidecar startup attempts are disabled", latchedFailure.Message, StringComparison.Ordinal);
        Assert.Same(firstFailure, latchedFailure.InnerException);
        Assert.Equal(1, factory.StartCount);

        Assert.True(manager.ResetBuiltInSidecarStartupFailure());
        await using var lease = await manager.AcquireAsync(request, CancellationToken.None);

        Assert.Equal(2, factory.StartCount);
        Assert.Equal(new Uri("http://127.0.0.1:10002/"), lease.Endpoint);
        Assert.Equal(1, manager.ActiveEntryCount);
    }

    [Fact]
    public async Task ConcurrentLaunchResolutionFailureWaveDoesNotCreateFreshAttemptsAfterLatch()
    {
        var factory = new FakeSidecarProcessFactory { FailNextCreate = true };
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);

        var acquireTasks = Enumerable.Range(0, 8)
            .Select(index => manager.AcquireAsync(CreateRequest($"workspace-{index}"), CancellationToken.None))
            .ToArray();

        await Task.WhenAll(acquireTasks.Select(task => Assert.ThrowsAnyAsync<InvalidOperationException>(() => task)));

        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.AcquireAsync(CreateRequest("workspace-after-failure"), CancellationToken.None));
        Assert.Equal(1, factory.CreateCount);
        Assert.Equal(0, factory.StartCount);
    }

    [Fact]
    public async Task ConcurrentStartupFailureWaveDoesNotStartFreshAttemptsAfterLatch()
    {
        var factory = new FakeSidecarProcessFactory { FailNextStart = true };
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);
        var request = CreateRequest("workspace-a");

        var acquireTasks = Enumerable.Range(0, 8)
            .Select(_ => manager.AcquireAsync(request, CancellationToken.None))
            .ToArray();

        await Task.WhenAll(acquireTasks.Select(task => Assert.ThrowsAnyAsync<InvalidOperationException>(() => task)));

        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.AcquireAsync(request, CancellationToken.None));
        Assert.Equal(1, factory.CreateCount);
        Assert.Equal(1, factory.StartCount);
    }

    [Fact]
    public async Task ParallelDistinctKeyStartupFailureRejectsSuccessfulInFlightLeaseAfterLatch()
    {
        var factory = new FakeSidecarProcessFactory();
        var failingGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var successfulGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        factory.StartGatesByPort[18080] = failingGate;
        factory.StartGatesByPort[18081] = successfulGate;
        factory.FailStartPorts.Add(18080);
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);

        var failingAcquire = manager.AcquireAsync(CreateRequest("workspace-a", port: 18080), CancellationToken.None);
        var successfulAcquire = manager.AcquireAsync(CreateRequest("workspace-b", port: 18081), CancellationToken.None);

        await WaitUntilAsync(() => factory.StartCount == 2, TimeSpan.FromSeconds(3));

        failingGate.SetResult();
        var firstFailure = await Assert.ThrowsAsync<TurnInlayBuiltInSidecarStartupException>(() => failingAcquire);

        successfulGate.SetResult();
        var latchedFailure = await Assert.ThrowsAsync<InvalidOperationException>(() => successfulAcquire);

        Assert.Contains("fake startup failure", firstFailure.Message, StringComparison.Ordinal);
        Assert.Contains("Further built-in sidecar startup attempts are disabled", latchedFailure.Message, StringComparison.Ordinal);
        Assert.Same(firstFailure, latchedFailure.InnerException);
        var process = Assert.Single(factory.Processes);
        Assert.Equal(1, process.DisposeCount);
        Assert.False(process.IsRunning);
        Assert.Equal(0, manager.ActiveEntryCount);
    }

    [Fact]
    public async Task CancelledAcquireReleasesPendingStartupEntry()
    {
        var factory = new FakeSidecarProcessFactory { StartGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) };
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => manager.AcquireAsync(CreateRequest("workspace-a"), cancellation.Token));

        await WaitUntilAsync(() => manager.ActiveEntryCount == 0, TimeSpan.FromSeconds(3));
        Assert.Equal(1, factory.StartCount);
        Assert.Empty(factory.Processes);

        factory.StartGate.SetResult();
        await using var lease = await manager.AcquireAsync(CreateRequest("workspace-a"), CancellationToken.None);

        Assert.Equal(2, factory.StartCount);
        Assert.Equal(new Uri("http://127.0.0.1:10002/"), lease.Endpoint);
    }

    [Fact]
    public async Task DifferentWorkspacesShareOneProcessWithIndependentLeases()
    {
        var factory = new FakeSidecarProcessFactory();
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);

        await using var firstLease = await manager.AcquireAsync(CreateRequest("workspace-a"), CancellationToken.None);
        await using var secondLease = await manager.AcquireAsync(CreateRequest("workspace-b"), CancellationToken.None);

        Assert.Equal(firstLease.Endpoint, secondLease.Endpoint);
        Assert.Equal(1, factory.StartCount);
        Assert.Equal(1, manager.ActiveEntryCount);
    }

    [Fact]
    public async Task DistinctPrivateStateRootsUseSeparateProcessesAndLeases()
    {
        var factory = new FakeSidecarProcessFactory();
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);
        var firstRequest = CreateRequest("workspace-a") with
        {
            SidecarEnvironmentRoot = Path.Combine(Path.GetTempPath(), "turninlay-private-root-a"),
        };
        var secondRequest = firstRequest with
        {
            SidecarEnvironmentRoot = Path.Combine(Path.GetTempPath(), "turninlay-private-root-b"),
        };

        await using var firstLease = await manager.AcquireAsync(firstRequest, CancellationToken.None);
        await using var secondLease = await manager.AcquireAsync(secondRequest, CancellationToken.None);

        Assert.NotEqual(firstLease.Endpoint, secondLease.Endpoint);
        Assert.Equal(2, factory.StartCount);
        Assert.Equal(2, manager.ActiveEntryCount);
        Assert.Equal(2, factory.Launches.Select(launch => launch.LeaseKey.SidecarEnvironmentRoot).Distinct().Count());
    }

    [Fact]
    public async Task EquivalentPrivateStateRootsShareOneProcessAndLeaseIdentity()
    {
        var factory = new FakeSidecarProcessFactory();
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);
        var canonicalRoot = Path.Combine(Path.GetTempPath(), "turninlay-private-shared-root");
        var firstRequest = CreateRequest("workspace-a") with
        {
            SidecarEnvironmentRoot = Path.Combine(canonicalRoot, "child", ".."),
        };
        var secondRequest = CreateRequest("workspace-b") with
        {
            SidecarEnvironmentRoot = canonicalRoot + Path.DirectorySeparatorChar,
        };

        await using var firstLease = await manager.AcquireAsync(firstRequest, CancellationToken.None);
        await using var secondLease = await manager.AcquireAsync(secondRequest, CancellationToken.None);

        Assert.Equal(firstLease.Endpoint, secondLease.Endpoint);
        Assert.Same(firstLease.GlobalEventHub, secondLease.GlobalEventHub);
        Assert.Equal(1, factory.StartCount);
        Assert.Equal(1, manager.ActiveEntryCount);
        Assert.All(
            factory.Launches,
            launch => Assert.Equal(Path.GetFullPath(canonicalRoot), launch.LeaseKey.SidecarEnvironmentRoot));
    }

    [Fact]
    public async Task DifferentPortsStartSeparateProcesses()
    {
        var factory = new FakeSidecarProcessFactory();
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);

        await using var firstLease = await manager.AcquireAsync(CreateRequest("workspace-a", port: 0), CancellationToken.None);
        await using var secondLease = await manager.AcquireAsync(CreateRequest("workspace-a", port: 18080), CancellationToken.None);

        Assert.NotEqual(firstLease.Endpoint, secondLease.Endpoint);
        Assert.Equal(2, factory.StartCount);
        Assert.Equal(2, manager.ActiveEntryCount);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0.0.0.0")]
    [InlineData("*")]
    [InlineData("example.test")]
    public async Task BuiltInLeaseRejectsNonLoopbackHostnames(string hostname)
    {
        var factory = new FakeSidecarProcessFactory();
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);

        await Assert.ThrowsAnyAsync<ArgumentException>(() => manager.AcquireAsync(CreateRequest("workspace-a", hostname: hostname), CancellationToken.None));

        Assert.Equal(0, factory.StartCount);
        Assert.Equal(0, manager.ActiveEntryCount);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(65536)]
    public async Task BuiltInLeaseRejectsInvalidPorts(int port)
    {
        var factory = new FakeSidecarProcessFactory();
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);

        await Assert.ThrowsAnyAsync<ArgumentOutOfRangeException>(() => manager.AcquireAsync(CreateRequest("workspace-a", port: port), CancellationToken.None));

        Assert.Equal(0, factory.StartCount);
        Assert.Equal(0, manager.ActiveEntryCount);
    }

    [Fact]
    public async Task BuiltInLeaseRejectsNonLoopbackReportedEndpoint()
    {
        var factory = new FakeSidecarProcessFactory { NextEndpoint = new Uri("http://192.0.2.10:18080/") };
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);

        var failure = await Assert.ThrowsAsync<TurnInlayBuiltInSidecarStartupException>(() => manager.AcquireAsync(CreateRequest("workspace-a"), CancellationToken.None));
        Assert.IsAssignableFrom<ArgumentException>(failure.InnerException);

        Assert.Equal(1, factory.StartCount);
        Assert.Equal(0, manager.ActiveEntryCount);
        Assert.Equal(1, Assert.Single(factory.Processes).DisposeCount);
    }

    [Fact]
    public async Task BuiltInLeaseAcceptsReportedIpv6LoopbackEndpoint()
    {
        var endpoint = new Uri("http://[::1]:18080/");
        var factory = new FakeSidecarProcessFactory { NextEndpoint = endpoint };
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);

        await using var lease = await manager.AcquireAsync(CreateRequest("workspace-a"), CancellationToken.None);

        Assert.Equal(endpoint, lease.Endpoint);
        Assert.Equal(1, factory.StartCount);
        Assert.Equal(1, manager.ActiveEntryCount);
    }

    [Fact]
    public async Task BuiltInLeaseRejectsReportedEndpointPortMismatchForFixedPort()
    {
        var factory = new FakeSidecarProcessFactory { NextEndpoint = new Uri("http://127.0.0.1:18081/") };
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);

        await Assert.ThrowsAsync<TurnInlayBuiltInSidecarStartupException>(() => manager.AcquireAsync(CreateRequest("workspace-a", port: 18080), CancellationToken.None));

        Assert.Equal(1, factory.StartCount);
        Assert.Equal(0, manager.ActiveEntryCount);
        Assert.Equal(1, Assert.Single(factory.Processes).DisposeCount);
    }

    [Fact]
    public async Task GeneratedCredentialsAreNotPartOfLeaseKey()
    {
        var factory = new FakeSidecarProcessFactory();
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);

        await using var lease = await manager.AcquireAsync(CreateRequest("workspace-a"), CancellationToken.None);
        var launch = Assert.Single(factory.Launches);

        Assert.NotNull(lease.Credentials);
        Assert.DoesNotContain(lease.Credentials!.Password, launch.LeaseKey.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(lease.Credentials.Authorization.ToString(), launch.LeaseKey.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("OPENCODE_DISABLE_PROJECT_CONFIG")]
    [InlineData("OPENCODE_CONFIG_PROJECT_DISABLE")]
    public void LeaseEnvironmentFingerprintIncludesAllowedInheritedSidecarInputs(string key)
    {
        var original = Environment.GetEnvironmentVariable(key);
        try
        {
            var request = CreateRequest("workspace-a");
            Environment.SetEnvironmentVariable(key, null);
            var baseline = CreateLeaseKey(request);

            Environment.SetEnvironmentVariable(key, "1");
            var changed = CreateLeaseKey(request);

            Assert.NotEqual(baseline.LaunchEnvironmentFingerprint, changed.LaunchEnvironmentFingerprint);
        }
        finally
        {
            Environment.SetEnvironmentVariable(key, original);
        }
    }

    [Fact]
    public async Task ExitedProcessIsNotReusedForNewAcquire()
    {
        var factory = new FakeSidecarProcessFactory();
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);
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

    [Fact]
    public async Task ManagedWslPostReadinessRunnerExitLatchesFailClosedInsteadOfRelaunching()
    {
        var factory = new FakeSidecarProcessFactory();
        var manager = new TurnInlaySharedSidecarLeaseManager(factory);
        var request = CreateManagedWslRequest("/home/operator/repo", "Ubuntu");

        var firstLease = await manager.AcquireAsync(request, CancellationToken.None);
        var firstProcess = Assert.Single(factory.Processes);
        Assert.True(firstLease.IsRunning());

        firstProcess.Exit();
        factory.FailManagedWslCreate = true;

        var failure = await Assert.ThrowsAsync<TurnInlayBuiltInSidecarStartupException>(() => manager.AcquireAsync(request, CancellationToken.None));
        var latchedFailure = await Assert.ThrowsAsync<InvalidOperationException>(() => manager.AcquireAsync(request, CancellationToken.None));

        Assert.False(firstLease.IsRunning());
        Assert.Contains("post-readiness runner liveness", failure.Message, StringComparison.Ordinal);
        Assert.Contains("no longer supervised", failure.Message, StringComparison.Ordinal);
        Assert.Contains("Further built-in sidecar startup attempts are disabled", latchedFailure.Message, StringComparison.Ordinal);
        Assert.Same(failure, latchedFailure.InnerException);
        Assert.Equal(1, factory.CreateCount);
        Assert.Equal(1, factory.StartCount);

        await firstLease.DisposeAsync();
    }

    private static TurnInlaySidecarLeaseRequest CreateRequest(string workspace, int port = 0, string hostname = "127.0.0.1")
    {
        return new TurnInlaySidecarLeaseRequest(
            Path.Combine(Path.GetTempPath(), workspace),
            hostname,
            port,
            PureMode: false);
    }

    private static TurnInlaySidecarLeaseRequest CreateManagedWslRequest(string linuxWorkspace, string distro)
    {
        return new TurnInlaySidecarLeaseRequest(
            linuxWorkspace,
            "127.0.0.1",
            0,
            PureMode: false,
            TurnInlayRuntimeAcquisitionKind.ManagedWsl,
            TurnInlayRuntimeTargetKind.WslDistro,
            distro,
            ManagedWslStateScope: new TurnInlayManagedWslStateScope("source-dev"));
    }

    private static TurnInlaySidecarLeaseKey CreateLeaseKey(TurnInlaySidecarLeaseRequest request)
    {
        return TurnInlaySidecarLeaseKeyFactory.Create(
            request,
            "fake-selected-sidecar",
            TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion,
            TurnInlayRuntimeSidecarIdentityKind.Dev,
            TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit);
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

    private sealed class FakeSidecarProcessFactory : ITurnInlaySidecarProcessFactory
    {
        private readonly object _sync = new();

        public TaskCompletionSource? StartGate { get; init; }

        public TaskCompletionSource? CreateGate { get; init; }

        public bool IgnoreCreateGateCancellation { get; init; }

        public bool WrapCreateGateCancellation { get; init; }

        public bool WrapStartGateCancellation { get; init; }

        public bool ThrowCreateOperationCanceled { get; set; }

        public bool ReturnExitedProcess { get; init; }

        public bool FailNextStart { get; set; }

        public bool FailNextCreate { get; set; }

        public bool FailManagedWslCreate { get; set; }

        public HashSet<int> FailStartPorts { get; } = [];

        public Dictionary<int, TaskCompletionSource> StartGatesByPort { get; } = [];

        public int CreateCount { get; private set; }

        public int StartCount { get; private set; }

        public int WrappedCreateCancellationCount { get; private set; }

        public int WrappedStartCancellationCount { get; private set; }

        public List<FakeServerProcess> Processes { get; } = [];

        public List<TurnInlaySidecarLaunch> Launches { get; } = [];

        public Uri? NextEndpoint { get; init; }

        public async Task<TurnInlaySidecarLaunch> CreateLaunchAsync(TurnInlaySidecarLeaseRequest request, CancellationToken cancellationToken)
        {
            lock (_sync)
            {
                CreateCount++;
            }

            if (CreateGate is not null)
            {
                try
                {
                    await CreateGate.Task.WaitAsync(IgnoreCreateGateCancellation ? CancellationToken.None : cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException ex) when (WrapCreateGateCancellation)
                {
                    lock (_sync)
                    {
                        WrappedCreateCancellationCount++;
                    }

                    throw new InvalidOperationException("fake wrapped launch creation cancellation", ex);
                }
            }

            if (FailNextCreate)
            {
                FailNextCreate = false;
                throw new InvalidOperationException("fake launch creation failure");
            }

            if (FailManagedWslCreate && request.AcquisitionKind == TurnInlayRuntimeAcquisitionKind.ManagedWsl)
            {
                throw new InvalidOperationException("managed WSL launch creation failure");
            }

            if (ThrowCreateOperationCanceled)
            {
                ThrowCreateOperationCanceled = false;
                throw new OperationCanceledException("fake launch resolution cancellation");
            }

            var key = new TurnInlaySidecarLeaseKey(
                TurnInlaySharedSidecarLeaseManager.CreateTargetBucket(request),
                request.Hostname,
                request.Port,
                request.PureMode,
                "fake-selected-sidecar",
                TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion,
                TurnInlayRuntimeSidecarIdentityKind.Dev,
                TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit,
                "fake-launch-environment",
                TurnInlaySharedSidecarLeaseManager.NormalizeSidecarEnvironmentRoot(request));
            var launch = new TurnInlaySidecarLaunch(
                new ProcessStartInfo("fake-opencode"),
                "fake sidecar",
                key,
                TurnInlayRuntimeDiagnosticSidecarProvenance.Unknown(TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit),
                TurnInlaySidecarConnectionCredentials.CreateForTesting("fake-user", "fake-password"));
            lock (_sync)
            {
                Launches.Add(launch);
            }

            return launch;
        }

        public async Task<ITurnInlayServerProcess> StartAsync(TurnInlaySidecarLaunch launch, CancellationToken cancellationToken)
        {
            int startNumber;
            TaskCompletionSource? startGate;
            lock (_sync)
            {
                startNumber = ++StartCount;
                startGate = StartGatesByPort.GetValueOrDefault(launch.LeaseKey.Port) ?? StartGate;
            }

            if (startGate is not null)
            {
                try
                {
                    await startGate.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException ex) when (WrapStartGateCancellation)
                {
                    lock (_sync)
                    {
                        WrappedStartCancellationCount++;
                    }

                    throw new InvalidOperationException("fake wrapped startup cancellation", ex);
                }
            }

            var failStart = false;
            lock (_sync)
            {
                failStart = FailStartPorts.Remove(launch.LeaseKey.Port) || FailNextStart;
                if (FailNextStart)
                {
                    FailNextStart = false;
                }
            }

            if (failStart)
            {
                throw new InvalidOperationException("fake startup failure");
            }

            var port = launch.LeaseKey.Port == 0 ? 10000 + startNumber : launch.LeaseKey.Port;
            var process = new FakeServerProcess(NextEndpoint ?? new Uri($"http://127.0.0.1:{port}/"));
            if (ReturnExitedProcess)
            {
                process.Exit();
            }

            lock (_sync)
            {
                Processes.Add(process);
            }

            return process;
        }
    }

    private sealed class FakeServerProcess(Uri endpoint) : ITurnInlayServerProcess
    {
        private int _disposed;
        private int _exited;

        public Uri Endpoint { get; } = endpoint;

        public bool IsRunning => Volatile.Read(ref _disposed) == 0 && Volatile.Read(ref _exited) == 0;

        public int? ExitCode => IsRunning ? null : 0;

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
