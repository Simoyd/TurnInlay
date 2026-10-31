using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace OpenCodeAvalonia.DumpMcp;

// The analyzer inherits this console's code pages, including when its standard handles are
// redirected. A detached/no-console process would otherwise fall back to a Windows ANSI page.
internal sealed class WindowsConsoleEncoding(uint input, uint output) : IDisposable
{
    public static WindowsConsoleEncoding UseUtf8()
    {
        var input = GetConsoleCP();
        var output = GetConsoleOutputCP();
        if (input == 0 || output == 0) throw new BoundaryException("foreground_console_required_for_utf8");
        var lease = new WindowsConsoleEncoding(input, output);
        try
        {
            Console.InputEncoding = new UTF8Encoding(false);
            Console.OutputEncoding = new UTF8Encoding(false);
            RequireUtf8();
            return lease;
        }
        catch { lease.Dispose(); throw; }
    }

    public static void RequireUtf8()
    {
        if (GetConsoleCP() != 65001 || GetConsoleOutputCP() != 65001)
            throw new BoundaryException("foreground_utf8_console_required");
    }

    public void Dispose()
    {
        // Restore the borrowed foreground console on normal exit; don't mask another failure
        // if its owner has already closed that console.
        SetConsoleCP(input);
        SetConsoleOutputCP(output);
    }

    [DllImport("kernel32.dll")] private static extern uint GetConsoleCP();
    [DllImport("kernel32.dll")] private static extern uint GetConsoleOutputCP();
    [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetConsoleCP(uint codePage);
    [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetConsoleOutputCP(uint codePage);
}

public sealed record FileIdentity(uint Volume, ulong Index, long Length, long LastWrite)
{
    public static FileIdentity Read(FileStream stream)
    {
        if (!OperatingSystem.IsWindows())
            return new(0, 0, stream.Length, File.GetLastWriteTimeUtc(stream.Name).Ticks);
        if (!GetFileInformationByHandle(stream.SafeFileHandle, out var info)) throw new IOException("file_identity_unavailable");
        return new(info.VolumeSerialNumber, ((ulong)info.FileIndexHigh << 32) | info.FileIndexLow,
            ((long)info.FileSizeHigh << 32) | info.FileSizeLow, ((long)info.LastWriteHigh << 32) | info.LastWriteLow);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Information
    {
        public uint Attributes, CreationLow, CreationHigh, AccessLow, AccessHigh, LastWriteLow, LastWriteHigh,
            VolumeSerialNumber, FileSizeHigh, FileSizeLow, Links, FileIndexHigh, FileIndexLow;
    }
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle file, out Information info);
}

// The only owner of the native handle is the parent. Children never inherit it. Assign the
// waiting managed worker before sending its launch payload; no analyzer can race assignment.
public sealed class WindowsJob : IDisposable
{
    private readonly SafeFileHandle handle;
    public WindowsJob()
    {
        if (!OperatingSystem.IsWindows()) throw new BoundaryException("windows_required");
        handle = CreateJobObjectW(IntPtr.Zero, null);
        if (handle.IsInvalid) throw new Win32Exception();
        var limits = new ExtendedLimits { Basic = new BasicLimits { Flags = 0x2000 } };
        if (!SetInformationJobObject(handle, 9, ref limits, (uint)Marshal.SizeOf<ExtendedLimits>()))
        {
            handle.Dispose();
            throw new Win32Exception();
        }
    }

    public void Assign(Process process)
    {
        if (!AssignProcessToJobObject(handle, process.SafeHandle)) throw new Win32Exception();
    }
    public void Terminate()
    {
        if (!TerminateJobObject(handle, 1)) throw new Win32Exception();
    }
    public uint ActiveProcesses
    {
        get
        {
            if (!QueryInformationJobObject(handle, 1, out var accounting, (uint)Marshal.SizeOf<Accounting>(), IntPtr.Zero)) throw new Win32Exception();
            return accounting.Active;
        }
    }
    public async Task WaitEmptyAsync(CancellationToken cancellation)
    {
        while (ActiveProcesses != 0) await Task.Delay(20, cancellation);
    }
    public void Dispose() => handle.Dispose();

    [StructLayout(LayoutKind.Sequential)]
    private struct BasicLimits
    {
        public long ProcessTime, JobTime;
        public uint Flags;
        public UIntPtr MinWorkingSet, MaxWorkingSet;
        public uint ActiveLimit;
        public UIntPtr Affinity;
        public uint Priority, Scheduling;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters { public ulong ReadOperations, WriteOperations, OtherOperations, ReadBytes, WriteBytes, OtherBytes; }
    [StructLayout(LayoutKind.Sequential)]
    private struct ExtendedLimits
    {
        public BasicLimits Basic;
        public IoCounters Io;
        public UIntPtr ProcessMemory, JobMemory, PeakProcessMemory, PeakJobMemory;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct Accounting
    {
        public long UserTime, KernelTime, PeriodUserTime, PeriodKernelTime;
        public uint PageFaults, Total, Active, Terminated;
    }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateJobObjectW(IntPtr attributes, string? name);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetInformationJobObject(SafeFileHandle job, int kind, ref ExtendedLimits info, uint length);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AssignProcessToJobObject(SafeFileHandle job, SafeProcessHandle process);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool TerminateJobObject(SafeFileHandle job, uint exitCode);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryInformationJobObject(SafeFileHandle job, int kind, out Accounting info, uint length, IntPtr returnedLength);
}
