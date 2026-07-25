using Avalonia.Headless;
using Avalonia.Threading;

namespace OpenCodeAvalonia.Testing;

internal sealed class SharedHeadlessTestSession : IDisposable
{
    private const string HeadlessSessionSemaphoreKey = "OpenCodeAvalonia.Tests.HeadlessSession.Lock.v1";
    private static readonly TimeSpan HeadlessSessionAcquisitionTimeout = TimeSpan.FromSeconds(30);

    private readonly SemaphoreSlim _headlessSessionSemaphore;
    private readonly IDisposable _sessionLifetime;
    private readonly HeadlessUnitTestSession? _session;
    private bool _headlessSessionSemaphoreHeld;
    private bool _disposed;

    public SharedHeadlessTestSession(Type applicationType)
        : this(applicationType, AvaloniaTestIsolationLevel.PerTest)
    {
    }

    public SharedHeadlessTestSession(Type applicationType, AvaloniaTestIsolationLevel isolationLevel)
        : this(
            GetInProcessHeadlessSessionSemaphore(),
            HeadlessSessionAcquisitionTimeout,
            () => HeadlessUnitTestSession.StartNew(applicationType, isolationLevel))
    {
    }

    internal SharedHeadlessTestSession(
        SemaphoreSlim headlessSessionSemaphore,
        TimeSpan acquisitionTimeout,
        Func<IDisposable> startSession)
    {
        ArgumentNullException.ThrowIfNull(headlessSessionSemaphore);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(acquisitionTimeout, TimeSpan.Zero);
        ArgumentNullException.ThrowIfNull(startSession);
        _headlessSessionSemaphore = headlessSessionSemaphore;
        if (!_headlessSessionSemaphore.Wait(acquisitionTimeout))
        {
            throw new TimeoutException(
                $"Timed out after {acquisitionTimeout} waiting for the process-global Avalonia.Headless session lease.");
        }

        _headlessSessionSemaphoreHeld = true;
        try
        {
            _sessionLifetime = startSession();
            _session = _sessionLifetime as HeadlessUnitTestSession;
        }
        catch
        {
            ReleaseHeadlessSessionSemaphore();
            throw;
        }
    }

    private HeadlessUnitTestSession Session => _session
        ?? throw new InvalidOperationException("This lease-only headless test session does not expose dispatcher operations.");

    public Task Dispatch(Action action, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Session.Dispatch<bool>(
            async () =>
            {
                try
                {
                    action();
                    return true;
                }
                finally
                {
                    await DrainDispatcherAsync();
                }
            },
            CancellationToken.None);
    }

    public Task Dispatch(Func<Task> action, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Session.Dispatch<bool>(
            async () =>
            {
                try
                {
                    await action();
                    return true;
                }
                finally
                {
                    await DrainDispatcherAsync();
                }
            },
            CancellationToken.None);
    }

    public Task<T> Dispatch<T>(Func<T> action, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Session.Dispatch<T>(
            async () =>
            {
                try
                {
                    return action();
                }
                finally
                {
                    await DrainDispatcherAsync();
                }
            },
            CancellationToken.None);
    }

    public Task<T> Dispatch<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Session.Dispatch<T>(
            async () =>
            {
                try
                {
                    return await action();
                }
                finally
                {
                    await DrainDispatcherAsync();
                }
            },
            CancellationToken.None);
    }

    // Once Avalonia accepts a dispatch, caller cancellation cannot safely isolate a non-cooperative
    // delegate from process-global dispatcher/platform state. Cancellation is therefore a request-time
    // check only. The dispatch, its dispatcher drain, and session disposal run to completion; if they do
    // not, VSTest terminates the test host at the per-test deadline and the route watchdog bounds fixture
    // disposal/host shutdown. The process-global lease is released only after session disposal returns.

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            _sessionLifetime.Dispose();
        }
        finally
        {
            ReleaseHeadlessSessionSemaphore();
        }
    }

    private void ReleaseHeadlessSessionSemaphore()
    {
        if (!_headlessSessionSemaphoreHeld)
        {
            return;
        }

        _headlessSessionSemaphoreHeld = false;
        _headlessSessionSemaphore.Release();
    }

    private static SemaphoreSlim GetInProcessHeadlessSessionSemaphore()
    {
        // VSTest can host multiple test assemblies in the same process. Avalonia.Headless
        // owns process-global dispatcher/platform state, so linked helper statics are not
        // sufficient; store the lease in the AppDomain shared data bag.
        lock (AppDomain.CurrentDomain)
        {
            if (AppDomain.CurrentDomain.GetData(HeadlessSessionSemaphoreKey) is SemaphoreSlim existing)
            {
                return existing;
            }

            var created = new SemaphoreSlim(1, 1);
            AppDomain.CurrentDomain.SetData(HeadlessSessionSemaphoreKey, created);
            return created;
        }
    }

    private static async Task DrainDispatcherAsync()
    {
        // UI thread required: publish the headless render tick and drain both sides of it before explicit render/background barriers allow the next PerTest application/dispatcher boundary.
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
        await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Render);
        await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
        Dispatcher.UIThread.RunJobs();
    }
}
