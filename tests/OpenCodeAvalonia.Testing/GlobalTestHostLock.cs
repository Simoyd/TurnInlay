using System.Runtime.CompilerServices;

namespace OpenCodeAvalonia.Testing;

internal static class GlobalTestHostLock
{
    private static readonly string LockPath = Path.Combine(Path.GetTempPath(), "OpenCodeAvalonia.Tests.GlobalState.Lock.v2");
    private static readonly TimeSpan LockAcquisitionTimeout = TimeSpan.FromMinutes(2);

    private static FileStream? _lockStream;
    private static int _released;

    [ModuleInitializer]
    internal static void Initialize()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(LockPath)!);

        var acquisitionStarted = System.Diagnostics.Stopwatch.StartNew();
        var attemptCount = 0;
        while (true)
        {
            try
            {
                _lockStream = new FileStream(LockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                break;
            }
            catch (IOException)
            {
                attemptCount++;
                if (acquisitionStarted.Elapsed >= LockAcquisitionTimeout)
                {
                    throw new TimeoutException(
                        $"Timed out after {LockAcquisitionTimeout} waiting for the OpenCodeAvalonia test global-state lock '{LockPath}'. Attempts={attemptCount}. Another test host may be hung or still shutting down.");
                }

                Thread.Sleep(50);
            }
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

        _lockStream?.Dispose();
        _lockStream = null;
    }
}
