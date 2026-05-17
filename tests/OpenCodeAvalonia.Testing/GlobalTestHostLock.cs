using System.Runtime.CompilerServices;

namespace OpenCodeAvalonia.Testing;

internal static class GlobalTestHostLock
{
    private const string MutexName = "OpenCodeAvalonia.Tests.GlobalState.Lock.v1";

    private static readonly Mutex Mutex = new(false, MutexName);
    private static int _released;

    [ModuleInitializer]
    internal static void Initialize()
    {
        try
        {
            Mutex.WaitOne();
        }
        catch (AbandonedMutexException)
        {
            // A crashed testhost releases ownership; continuing preserves serialization.
        }

        AppDomain.CurrentDomain.ProcessExit += Release;
        AppDomain.CurrentDomain.DomainUnload += Release;
    }

    private static void Release(object? sender, EventArgs e)
    {
        if (Interlocked.Exchange(ref _released, 1) != 0)
        {
            return;
        }

        Mutex.ReleaseMutex();
        Mutex.Dispose();
    }
}
