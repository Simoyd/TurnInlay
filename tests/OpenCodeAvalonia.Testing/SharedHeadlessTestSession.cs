using Avalonia.Headless;
using Avalonia.Threading;

namespace OpenCodeAvalonia.Testing;

internal sealed class SharedHeadlessTestSession : IDisposable
{
    private readonly HeadlessUnitTestSession _session;

    public SharedHeadlessTestSession(Type applicationType)
        : this(applicationType, AvaloniaTestIsolationLevel.PerTest)
    {
    }

    public SharedHeadlessTestSession(Type applicationType, AvaloniaTestIsolationLevel isolationLevel)
    {
        _session = HeadlessUnitTestSession.StartNew(applicationType, isolationLevel);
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
        _session.Dispose();
    }

    private static async Task DrainDispatcherAsync()
    {
        // UI thread required: drain queued render/layout continuations before PerTest isolation tears down
        // the headless dispatcher. Leaving those jobs queued can bind the next compositor to stale state.
        await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
    }
}
