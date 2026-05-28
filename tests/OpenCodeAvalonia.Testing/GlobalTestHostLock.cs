using System.Runtime.CompilerServices;

namespace OpenCodeAvalonia.Testing;

internal static class GlobalTestHostLock
{
    private static readonly string LockPath = Path.Combine(Path.GetTempPath(), "OpenCodeAvalonia.Tests.GlobalState.Lock.v2");

    private static FileStream? _lockStream;
    private static int _released;

    [ModuleInitializer]
    internal static void Initialize()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(LockPath)!);

        while (true)
        {
            try
            {
                _lockStream = new FileStream(LockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                break;
            }
            catch (IOException)
            {
                Thread.Sleep(100);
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
