using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace OpenCodeAvalonia.DumpMcp;

// Caller-owned input is not service-owned state: no inbox, copying, manifest or ACL rewrite.
public sealed class DumpLease : IDisposable
{
    public FileStream Stream { get; }
    public string RequestedPath { get; }
    public string Path { get; }
    public FileIdentity Identity { get; }

    private DumpLease(FileStream stream, string requested, string path, FileIdentity identity)
    { Stream = stream; RequestedPath = requested; Path = path; Identity = identity; }

    public static DumpLease Open(string path, FileIdentity? expected = null)
    {
        FileStream? stream = null;
        try
        {
            var requested = Normalize(path);
            if (OperatingSystem.IsWindows()) RequireLocalDrive(requested);
            if ((File.GetAttributes(requested) & FileAttributes.Directory) != 0)
                throw new BoundaryException("dump_must_be_file");
            stream = new FileStream(requested, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (OperatingSystem.IsWindows() && GetFileType(stream.SafeFileHandle) != 1)
                throw new BoundaryException("dump_must_be_disk_file");
            var identity = FileIdentity.Read(stream);
            if (expected is not null && expected != identity) throw new BoundaryException("dump_changed");
            var final = OperatingSystem.IsWindows() ? FinalPath(stream.SafeFileHandle) : requested;
            final = Normalize(final);
            if (OperatingSystem.IsWindows()) RequireLocalDrive(final);
            // Resolve aliases once for CDB, and prove that spelling still names our leased file.
            using (var check = new FileStream(final, FileMode.Open, FileAccess.Read, FileShare.Read))
                if (FileIdentity.Read(check) != identity) throw new BoundaryException("dump_changed");
            return new(stream, requested, final, identity);
        }
        catch (Exception ex)
        {
            stream?.Dispose();
            if (ex is BoundaryException) throw;
            if (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                throw new BoundaryException("dump_missing_changed_or_in_use");
            throw;
        }
    }

    internal static string Normalize(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Any(char.IsControl) || path.Contains('"'))
            throw new BoundaryException("invalid_dump_path");
        if (OperatingSystem.IsWindows())
        {
            path = path.Replace('/', '\\');
            CheckWindowsLocalPath(path);
        }
        if (!System.IO.Path.IsPathFullyQualified(path)) throw new BoundaryException("absolute_dump_path_required");
        return System.IO.Path.GetFullPath(path);
    }

    internal static void CheckWindowsLocalPath(string path)
    {
        var extended = path.StartsWith(@"\\?\", StringComparison.Ordinal);
        var dos = extended ? path[4..] : path;
        if (dos.Length < 3 || !char.IsAsciiLetter(dos[0]) || dos[1] != ':' || dos[2] != '\\' || dos[2..].Contains(':'))
            throw new BoundaryException("local_dump_path_required");
        // Ordinary DOS spelling can resolve reserved names to devices rather than files.
        // Extended DOS spelling bypasses that translation; its opened handle is checked below.
        if (!extended)
        {
            var name = dos.Split('\\')[^1].TrimEnd(' ', '.').Split('.')[0].ToUpperInvariant();
            if (name is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$" ||
                (name.Length == 4 && (name.StartsWith("COM") || name.StartsWith("LPT")) && char.IsAsciiDigit(name[3])))
                throw new BoundaryException("dump_must_be_disk_file");
        }
    }

    private static void RequireLocalDrive(string path)
    {
        var dos = path.StartsWith(@"\\?\", StringComparison.Ordinal) ? path[4..] : path;
        if (new DriveInfo(dos[..3]).DriveType is DriveType.Network or DriveType.NoRootDirectory or DriveType.Unknown)
            throw new BoundaryException("local_dump_path_required");
    }

    private static string FinalPath(SafeFileHandle handle)
    {
        var buffer = new StringBuilder(512);
        var length = GetFinalPathNameByHandleW(handle, buffer, (uint)buffer.Capacity, 0);
        if (length == 0) throw new BoundaryException("dump_path_resolution_failed");
        if (length >= buffer.Capacity)
        {
            buffer = new StringBuilder(checked((int)length + 1));
            length = GetFinalPathNameByHandleW(handle, buffer, (uint)buffer.Capacity, 0);
            if (length == 0 || length >= buffer.Capacity) throw new BoundaryException("dump_path_resolution_failed");
        }
        return buffer.ToString();
    }

    public void Dispose() => Stream.Dispose();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetFinalPathNameByHandleW(SafeFileHandle handle, StringBuilder path, uint size, uint flags);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint GetFileType(SafeFileHandle handle);
}
