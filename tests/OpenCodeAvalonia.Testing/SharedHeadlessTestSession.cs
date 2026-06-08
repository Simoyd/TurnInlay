using Avalonia.Headless;
using Avalonia.Threading;

namespace OpenCodeAvalonia.Testing;

internal sealed class SharedHeadlessTestSession : IDisposable
{
    private const string HeadlessSessionSemaphoreKey = "OpenCodeAvalonia.Tests.HeadlessSession.Lock.v1";

    private readonly SemaphoreSlim _headlessSessionSemaphore;
    private readonly HeadlessUnitTestSession _session;
    private bool _headlessSessionSemaphoreHeld;

    public SharedHeadlessTestSession(Type applicationType)
        : this(applicationType, AvaloniaTestIsolationLevel.PerTest)
    {
    }

    public SharedHeadlessTestSession(Type applicationType, AvaloniaTestIsolationLevel isolationLevel)
    {
        _headlessSessionSemaphore = GetInProcessHeadlessSessionSemaphore();
        _headlessSessionSemaphore.Wait();
        _headlessSessionSemaphoreHeld = true;
        try
        {
            _session = HeadlessUnitTestSession.StartNew(applicationType, isolationLevel);
        }
        catch
        {
            ReleaseHeadlessSessionSemaphore();
            throw;
        }
    }

    public async Task Dispatch(Action action, CancellationToken cancellationToken)
    {
        await _session.Dispatch(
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
            cancellationToken);
    }

    public async Task Dispatch(Func<Task> action, CancellationToken cancellationToken)
    {
        await _session.Dispatch(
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
            cancellationToken);
    }

    public Task<T> Dispatch<T>(Func<T> action, CancellationToken cancellationToken)
    {
        return _session.Dispatch(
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
            cancellationToken);
    }

    public Task<T> Dispatch<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        return _session.Dispatch(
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
            cancellationToken);
    }

    public void Dispose()
    {
        try
        {
            _session.Dispose();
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
        // UI thread required: drain queued render/layout continuations before PerTest isolation tears down
        // the headless dispatcher. Leaving those jobs queued can bind the next compositor to stale state.
        await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
    }
}
