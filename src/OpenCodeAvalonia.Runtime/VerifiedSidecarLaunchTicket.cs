using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;

namespace OpenCodeAvalonia.Runtime;

internal sealed class VerifiedSidecarLaunchTicket : IDisposable
{
    private readonly IVerifiedExecutableBinding _binding;
    private int _state;

    private VerifiedSidecarLaunchTicket(
        IVerifiedExecutableBinding binding,
        string diagnosticExecutablePath,
        string executableSha256)
    {
        _binding = binding;
        DiagnosticExecutablePath = diagnosticExecutablePath;
        ExecutableSha256 = executableSha256;
    }

    internal string DiagnosticExecutablePath { get; }

    internal string ExecutableSha256 { get; }

    internal static string NormalizeWindowsProcessApplicationName(string handleDerivedPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(handleDerivedPath);

        const string extendedPathPrefix = @"\\?\";
        if (!handleDerivedPath.StartsWith(extendedPathPrefix, StringComparison.Ordinal)
            || handleDerivedPath.Length < 7
            || !char.IsAsciiLetter(handleDerivedPath[4])
            || handleDerivedPath[5] != ':'
            || handleDerivedPath[6] != '\\')
        {
            throw new PlatformNotSupportedException(
                "Windows immutable sidecar launch requires a handle-derived local DOS drive path.");
        }

        var applicationName = handleDerivedPath[extendedPathPrefix.Length..];
        if (applicationName.Length >= 260 || applicationName.Contains('\0'))
        {
            throw new PlatformNotSupportedException(
                "Windows immutable sidecar launch requires a process-compatible local DOS path shorter than MAX_PATH.");
        }

        return applicationName;
    }

    internal static VerifiedSidecarLaunchTicket Create(
        OpenCodeRuntimeSidecarAsset asset,
        string executablePath,
        string version,
        string expectedExecutableSha256,
        OpenCodeManagedWslBuildProvenance? expectedBuildProvenance = null)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);

        var fullPath = Path.GetFullPath(executablePath);
        IVerifiedExecutableBinding? binding = null;
        try
        {
            binding = OperatingSystem.IsWindows()
                ? WindowsVerifiedExecutableBinding.Create(fullPath)
                : OperatingSystem.IsLinux()
                    ? LinuxVerifiedExecutableBinding.Create(fullPath)
                    : throw new PlatformNotSupportedException(
                        "Exact immutable sidecar launch tickets are currently supported only on Windows and Linux current-RID hosts.");

            OpenCodeRuntimeSidecarResolver.ValidateBoundProvenance(
                asset,
                binding.StampBytes,
                binding.ExecutableSha256,
                binding.StampDescription,
                version,
                expectedBuildProvenance);
            if (!string.Equals(binding.ExecutableSha256, expectedExecutableSha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "The immutable sidecar launch bytes do not match the detached trusted build authority.");
            }

            var ticket = new VerifiedSidecarLaunchTicket(binding, fullPath, binding.ExecutableSha256);
            binding = null;
            return ticket;
        }
        finally
        {
            binding?.Dispose();
        }
    }

    internal string ConsumeApplicationName()
    {
        if (Interlocked.CompareExchange(ref _state, 1, 0) != 0)
        {
            throw new InvalidOperationException("A verified sidecar launch ticket can be consumed only once.");
        }

        try
        {
            return _binding.PrepareApplicationName();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal void CompleteProcessCreation()
    {
        if (Interlocked.CompareExchange(ref _state, 2, 1) == 1)
        {
            _binding.Dispose();
        }
    }

    internal void ValidateCreatedWindowsProcess(SafeProcessHandle processHandle)
    {
        ArgumentNullException.ThrowIfNull(processHandle);
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Created-image validation is available only for Windows launch tickets.");
        }

        if (Volatile.Read(ref _state) != 1)
        {
            throw new InvalidOperationException("A verified sidecar launch ticket must be consumed before process-image validation.");
        }

        _binding.ValidateCreatedWindowsProcess(processHandle);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _state, 2) != 2)
        {
            _binding.Dispose();
        }
    }

    private interface IVerifiedExecutableBinding : IDisposable
    {
        byte[] StampBytes { get; }

        string StampDescription { get; }

        string ExecutableSha256 { get; }

        string PrepareApplicationName();

        void ValidateCreatedWindowsProcess(SafeProcessHandle processHandle);
    }

    private sealed class LinuxVerifiedExecutableBinding : IVerifiedExecutableBinding
    {
        private const int O_RDONLY = 0;
        private const int O_CLOEXEC = 0x80000;
        private const int O_NOFOLLOW = 0x20000;
        private const int O_DIRECTORY = 0x10000;
        private const int O_PATH = 0x200000;
        private const int O_NONBLOCK = 0x800;
        private const uint MFD_CLOEXEC = 0x0001;
        private const uint MFD_ALLOW_SEALING = 0x0002;
        private const int F_SETFD = 2;
        private const int F_ADD_SEALS = 1033;
        private const int F_GET_SEALS = 1034;
        private const int F_SEAL_SEAL = 0x0001;
        private const int F_SEAL_SHRINK = 0x0002;
        private const int F_SEAL_GROW = 0x0004;
        private const int F_SEAL_WRITE = 0x0008;
        private const int F_SEAL_FUTURE_WRITE = 0x0010;
        private const int RequiredSeals = F_SEAL_SEAL | F_SEAL_SHRINK | F_SEAL_GROW | F_SEAL_WRITE | F_SEAL_FUTURE_WRITE;

        private SafeFileHandle? _sealedExecutable;

        private LinuxVerifiedExecutableBinding(
            SafeFileHandle sealedExecutable,
            byte[] stampBytes,
            string stampDescription,
            string executableSha256)
        {
            _sealedExecutable = sealedExecutable;
            StampBytes = stampBytes;
            StampDescription = stampDescription;
            ExecutableSha256 = executableSha256;
        }

        public byte[] StampBytes { get; }

        public string StampDescription { get; }

        public string ExecutableSha256 { get; }

        [SupportedOSPlatform("linux")]
        internal static LinuxVerifiedExecutableBinding Create(string executablePath)
        {
            if (!executablePath.StartsWith("/", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Linux sidecar launch tickets require an absolute executable path.");
            }

            using var directory = OpenDirectoryNoFollow(Path.GetDirectoryName(executablePath) ?? "/");
            var executableName = Path.GetFileName(executablePath);
            if (string.IsNullOrWhiteSpace(executableName))
            {
                throw new InvalidOperationException("Linux sidecar launch ticket received an invalid executable name.");
            }

            using var stamp = OpenRegularFileAt(directory, OpenCodeRuntimeSidecarResolver.DevSidecarStampFileName);
            var stampBytes = ReadBoundedHandle(
                stamp,
                OpenCodeRuntimeSidecarResolver.MaxStampBytes,
                Path.Combine(Path.GetDirectoryName(executablePath) ?? "/", OpenCodeRuntimeSidecarResolver.DevSidecarStampFileName));

            using var source = OpenRegularFileAt(directory, executableName);
            var sourceDescriptorPath = $"/proc/self/fd/{source.DangerousGetHandle().ToInt32()}";
            if (!File.Exists(sourceDescriptorPath))
            {
                throw new InvalidOperationException($"Rejected sidecar executable '{executablePath}' because it is not a regular file.");
            }

            var mode = File.GetUnixFileMode(sourceDescriptorPath);
            if ((mode & (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) == 0)
            {
                throw new InvalidOperationException($"Rejected sidecar executable '{executablePath}' because it is not already executable.");
            }

            var memfd = memfd_create("opencodeavalonia-sidecar", MFD_CLOEXEC | MFD_ALLOW_SEALING);
            if (memfd < 0)
            {
                throw CreateLinuxException("memfd_create", "Linux sidecar launch requires executable sealed-memory support");
            }

            var sealedHandle = new SafeFileHandle((IntPtr)memfd, ownsHandle: true);
            try
            {
                string hash;
                using (var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
                {
                    var buffer = new byte[64 * 1024];
                    var sourceLength = RandomAccess.GetLength(source);
                    if (sourceLength <= 0)
                    {
                        throw new InvalidOperationException($"Rejected sidecar executable '{executablePath}' because it is empty.");
                    }

                    long offset = 0;
                    while (offset < sourceLength)
                    {
                        var read = RandomAccess.Read(source, buffer, offset);
                        if (read == 0)
                        {
                            throw new EndOfStreamException("Sidecar executable changed while it was copied into sealed memory.");
                        }

                        RandomAccess.Write(sealedHandle, buffer.AsSpan(0, read), offset);
                        hasher.AppendData(buffer, 0, read);
                        offset += read;
                    }

                    if (RandomAccess.GetLength(source) != sourceLength || RandomAccess.GetLength(sealedHandle) != sourceLength)
                    {
                        throw new InvalidOperationException("Sidecar executable changed while it was copied into sealed memory.");
                    }

                    hash = Convert.ToHexString(hasher.GetHashAndReset());
                }

                if (fchmod(memfd, Convert.ToUInt32("500", 8)) != 0)
                {
                    throw CreateLinuxException("fchmod", "Failed to mark the sealed sidecar copy executable");
                }

                if (fcntl(memfd, F_ADD_SEALS, RequiredSeals) < 0)
                {
                    throw CreateLinuxException("fcntl(F_ADD_SEALS)", "Linux sidecar launch requires write/grow/shrink/future-write sealing");
                }

                var actualSeals = fcntl(memfd, F_GET_SEALS, 0);
                if (actualSeals < 0 || (actualSeals & RequiredSeals) != RequiredSeals)
                {
                    throw new InvalidOperationException("Linux sidecar launch could not verify all required executable-memory seals.");
                }

                var binding = new LinuxVerifiedExecutableBinding(
                    sealedHandle,
                    stampBytes,
                    Path.Combine(Path.GetDirectoryName(executablePath) ?? "/", OpenCodeRuntimeSidecarResolver.DevSidecarStampFileName),
                    hash);
                sealedHandle = null!;
                return binding;
            }
            finally
            {
                sealedHandle?.Dispose();
            }
        }

        public string PrepareApplicationName()
        {
            var handle = _sealedExecutable ?? throw new ObjectDisposedException(nameof(VerifiedSidecarLaunchTicket));
            var fd = handle.DangerousGetHandle().ToInt32();
            if (fcntl(fd, F_SETFD, 0) < 0)
            {
                throw CreateLinuxException("fcntl(F_SETFD)", "Failed to make the sealed sidecar descriptor inheritable for process creation");
            }

            var applicationName = $"/proc/self/fd/{fd}";
            if (!File.Exists(applicationName))
            {
                throw new PlatformNotSupportedException("Linux sidecar launch requires an available /proc/self/fd namespace.");
            }

            return applicationName;
        }

        public void ValidateCreatedWindowsProcess(SafeProcessHandle processHandle)
        {
            throw new PlatformNotSupportedException("Linux sidecar launch tickets do not use Windows process-image validation.");
        }

        public void Dispose()
        {
            Interlocked.Exchange(ref _sealedExecutable, null)?.Dispose();
        }

        private static SafeFileHandle OpenDirectoryNoFollow(string directoryPath)
        {
            var components = directoryPath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            var currentFd = open("/", O_PATH | O_DIRECTORY | O_NOFOLLOW | O_CLOEXEC, 0);
            if (currentFd < 0)
            {
                throw CreateLinuxException("open", "Failed to open the Linux filesystem root for sidecar verification");
            }

            var current = new SafeFileHandle((IntPtr)currentFd, ownsHandle: true);
            try
            {
                foreach (var component in components)
                {
                    if (component is "." or "..")
                    {
                        throw new InvalidOperationException("Linux sidecar paths may not contain dot path components.");
                    }

                    var nextFd = openat(
                        current.DangerousGetHandle().ToInt32(),
                        component,
                        O_PATH | O_DIRECTORY | O_NOFOLLOW | O_CLOEXEC,
                        0);
                    if (nextFd < 0)
                    {
                        throw CreateLinuxException("openat", $"Rejected Linux sidecar path component '{component}' because it is unavailable, not a directory, or a link");
                    }

                    var next = new SafeFileHandle((IntPtr)nextFd, ownsHandle: true);
                    current.Dispose();
                    current = next;
                }

                var result = current;
                current = null!;
                return result;
            }
            finally
            {
                current?.Dispose();
            }
        }

        private static SafeFileHandle OpenRegularFileAt(SafeFileHandle directory, string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Contains('/'))
            {
                throw new InvalidOperationException("Linux sidecar verification received an invalid file name.");
            }

            var fd = openat(directory.DangerousGetHandle().ToInt32(), name, O_RDONLY | O_NOFOLLOW | O_CLOEXEC | O_NONBLOCK, 0);
            if (fd < 0)
            {
                throw CreateLinuxException("openat", $"Rejected Linux sidecar file '{name}' because it is missing, unreadable, or a link");
            }

            if (statx(fd, string.Empty, 0x1000, 0x0001, out var status) != 0 || (status.Mode & 0xF000) != 0x8000)
            {
                _ = close(fd);
                throw new InvalidOperationException($"Rejected Linux sidecar file '{name}' because it is not a regular file.");
            }

            return new SafeFileHandle((IntPtr)fd, ownsHandle: true);
        }

        [StructLayout(LayoutKind.Explicit, Size = 256)]
        private struct LinuxStatx
        {
            [FieldOffset(28)]
            public ushort Mode;
        }

        [DllImport("libc", SetLastError = true)]
        private static extern int open(string pathname, int flags, uint mode);

        [DllImport("libc", SetLastError = true)]
        private static extern int openat(int dirfd, string pathname, int flags, uint mode);

        [DllImport("libc", SetLastError = true)]
        private static extern int statx(int dirfd, string pathname, int flags, uint mask, out LinuxStatx status);

        [DllImport("libc", SetLastError = true)]
        private static extern int close(int fd);

        [DllImport("libc", SetLastError = true)]
        private static extern int memfd_create(string name, uint flags);

        [DllImport("libc", SetLastError = true)]
        private static extern int fchmod(int fd, uint mode);

        [DllImport("libc", SetLastError = true)]
        private static extern int fcntl(int fd, int command, int argument);
    }

    private sealed class WindowsVerifiedExecutableBinding : IVerifiedExecutableBinding
    {
        private const uint GenericRead = 0x80000000;
        private const uint GenericExecute = 0x20000000;
        private const uint FileShareRead = 0x00000001;
        private const uint FileShareWrite = 0x00000002;
        private const uint OpenExisting = 3;
        private const uint FileFlagBackupSemantics = 0x02000000;
        private const uint FileFlagOpenReparsePoint = 0x00200000;
        private const uint FileNameNormalized = 0x0;
        private const uint VolumeNameDos = 0x0;
        private const int ProcessImageFileMapping = 44;

        private readonly List<SafeFileHandle> _namespaceHandles;
        private SafeFileHandle? _stampHandle;
        private SafeFileHandle? _executableHandle;
        private string? _applicationName;

        private WindowsVerifiedExecutableBinding(
            List<SafeFileHandle> namespaceHandles,
            SafeFileHandle stampHandle,
            SafeFileHandle executableHandle,
            string applicationName,
            byte[] stampBytes,
            string stampDescription,
            string executableSha256)
        {
            _namespaceHandles = namespaceHandles;
            _stampHandle = stampHandle;
            _executableHandle = executableHandle;
            _applicationName = applicationName;
            StampBytes = stampBytes;
            StampDescription = stampDescription;
            ExecutableSha256 = executableSha256;
        }

        public byte[] StampBytes { get; }

        public string StampDescription { get; }

        public string ExecutableSha256 { get; }

        internal static WindowsVerifiedExecutableBinding Create(string executablePath)
        {
            var namespaceHandles = new List<SafeFileHandle>();
            SafeFileHandle? stamp = null;
            SafeFileHandle? verificationExecutable = null;
            SafeFileHandle? launchExecutable = null;
            try
            {
                var directory = Path.GetDirectoryName(executablePath)
                    ?? throw new InvalidOperationException("Windows sidecar executable path has no parent directory.");
                foreach (var componentPath in EnumerateWindowsNamespacePaths(directory))
                {
                    PinWindowsNamespacePath(namespaceHandles, componentPath);
                }

                var stampPath = Path.Combine(directory, OpenCodeRuntimeSidecarResolver.DevSidecarStampFileName);
                stamp = OpenWindowsPath(stampPath, GenericRead, FileShareRead, FileFlagOpenReparsePoint);
                RejectWindowsReparsePoint(stamp, stampPath);
                var stampBytes = ReadBoundedHandle(stamp, OpenCodeRuntimeSidecarResolver.MaxStampBytes, stampPath);

                verificationExecutable = OpenWindowsPath(
                    executablePath,
                    GenericRead | GenericExecute,
                    FileShareRead,
                    FileFlagOpenReparsePoint);
                RejectWindowsReparsePoint(verificationExecutable, executablePath);
                var hash = HashHandle(verificationExecutable);
                var applicationName = NormalizeWindowsProcessApplicationName(GetFinalWindowsPath(verificationExecutable));

                var launchDirectory = Path.GetDirectoryName(applicationName)
                    ?? throw new InvalidOperationException("Windows sidecar launch path has no parent directory.");
                foreach (var componentPath in EnumerateWindowsNamespacePaths(launchDirectory))
                {
                    PinWindowsNamespacePath(namespaceHandles, componentPath);
                }

                launchExecutable = OpenWindowsPath(
                    applicationName,
                    GenericRead | GenericExecute,
                    FileShareRead,
                    FileFlagOpenReparsePoint);
                RejectWindowsReparsePoint(launchExecutable, applicationName);
                RequireSameWindowsFileIdentity(verificationExecutable, launchExecutable);
                verificationExecutable.Dispose();
                verificationExecutable = null;

                var binding = new WindowsVerifiedExecutableBinding(
                    namespaceHandles,
                    stamp,
                    launchExecutable,
                    applicationName,
                    stampBytes,
                    stampPath,
                    hash);
                namespaceHandles = null!;
                stamp = null;
                launchExecutable = null;
                return binding;
            }
            finally
            {
                if (namespaceHandles is not null)
                {
                    foreach (var handle in namespaceHandles)
                    {
                        handle.Dispose();
                    }
                }

                stamp?.Dispose();
                verificationExecutable?.Dispose();
                launchExecutable?.Dispose();
            }
        }

        public string PrepareApplicationName()
        {
            return _applicationName ?? throw new ObjectDisposedException(nameof(VerifiedSidecarLaunchTicket));
        }

        public void ValidateCreatedWindowsProcess(SafeProcessHandle processHandle)
        {
            var executableHandle = _executableHandle ?? throw new ObjectDisposedException(nameof(VerifiedSidecarLaunchTicket));
            var expectedImageFile = executableHandle.DangerousGetHandle();
            var status = NtQueryInformationProcess(
                processHandle,
                ProcessImageFileMapping,
                ref expectedImageFile,
                (uint)IntPtr.Size,
                out _);
            if (status != 0)
            {
                throw new InvalidOperationException(
                    $"The suspended Windows sidecar image does not match the verified executable (NTSTATUS 0x{unchecked((uint)status):X8}).");
            }
        }

        public void Dispose()
        {
            _applicationName = null;
            Interlocked.Exchange(ref _stampHandle, null)?.Dispose();
            Interlocked.Exchange(ref _executableHandle, null)?.Dispose();
            foreach (var handle in _namespaceHandles)
            {
                handle.Dispose();
            }

            _namespaceHandles.Clear();
        }

        private static IEnumerable<string> EnumerateWindowsNamespacePaths(string directory)
        {
            var root = Path.GetPathRoot(directory)
                ?? throw new InvalidOperationException("Windows sidecar path has no rooted namespace.");
            yield return root;

            var relative = directory[root.Length..];
            var current = root;
            foreach (var component in relative.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
            {
                if (component is "." or "..")
                {
                    throw new InvalidOperationException("Windows sidecar paths may not contain dot path components.");
                }

                current = Path.Combine(current, component);
                yield return current;
            }
        }

        private static SafeFileHandle OpenWindowsPath(string path, uint desiredAccess, uint shareMode, uint flags)
        {
            var handle = CreateFileW(path, desiredAccess, shareMode, IntPtr.Zero, OpenExisting, flags, IntPtr.Zero);
            if (handle.IsInvalid)
            {
                var error = Marshal.GetLastWin32Error();
                handle.Dispose();
                throw new Win32Exception(error, $"Failed to pin exact sidecar path '{path}'.");
            }

            return handle;
        }

        private static void PinWindowsNamespacePath(List<SafeFileHandle> namespaceHandles, string path)
        {
            SafeFileHandle? handle = OpenWindowsPath(
                path,
                desiredAccess: GenericRead,
                shareMode: FileShareRead | FileShareWrite,
                flags: FileFlagBackupSemantics | FileFlagOpenReparsePoint);
            try
            {
                RejectWindowsReparsePoint(handle, path);
                namespaceHandles.Add(handle);
                handle = null;
            }
            finally
            {
                handle?.Dispose();
            }
        }

        private static void RejectWindowsReparsePoint(SafeFileHandle handle, string path)
        {
            if (!GetFileInformationByHandleEx(
                    handle,
                    FILE_INFO_BY_HANDLE_CLASS.FileAttributeTagInfo,
                    out var info,
                    (uint)Marshal.SizeOf<FILE_ATTRIBUTE_TAG_INFO>()))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), $"Failed to inspect exact sidecar path '{path}'.");
            }

            if ((info.FileAttributes & (uint)FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidOperationException($"Rejected sidecar path '{path}' because links and reparse points are not accepted.");
            }
        }

        private static string GetFinalWindowsPath(SafeFileHandle handle)
        {
            var capacity = 1024;
            while (capacity <= 32768)
            {
                var buffer = new char[capacity];
                var length = GetFinalPathNameByHandleW(handle, buffer, (uint)buffer.Length, FileNameNormalized | VolumeNameDos);
                if (length == 0)
                {
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to derive the pinned sidecar local DOS path.");
                }

                if (length < buffer.Length)
                {
                    return new string(buffer, 0, (int)length);
                }

                capacity = checked((int)length + 1);
            }

            throw new InvalidOperationException("Pinned Windows sidecar path exceeds the supported namespace length.");
        }

        private static void RequireSameWindowsFileIdentity(SafeFileHandle verificationHandle, SafeFileHandle launchHandle)
        {
            var verificationIdentity = GetWindowsFileIdentity(verificationHandle);
            var launchIdentity = GetWindowsFileIdentity(launchHandle);
            if (verificationIdentity.VolumeSerialNumber != launchIdentity.VolumeSerialNumber
                || verificationIdentity.FileId.Low != launchIdentity.FileId.Low
                || verificationIdentity.FileId.High != launchIdentity.FileId.High)
            {
                throw new InvalidOperationException(
                    "The handle-derived Windows launch path does not identify the verified sidecar executable.");
            }
        }

        private static FILE_ID_INFO GetWindowsFileIdentity(SafeFileHandle handle)
        {
            if (!GetFileIdentityByHandleEx(
                    handle,
                    FILE_INFO_BY_HANDLE_CLASS.FileIdInfo,
                    out FILE_ID_INFO info,
                    (uint)Marshal.SizeOf<FILE_ID_INFO>()))
            {
                throw new Win32Exception(
                    Marshal.GetLastWin32Error(),
                    "Failed to confirm the handle-derived Windows sidecar launch identity.");
            }

            return info;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFileW(
            string fileName,
            uint desiredAccess,
            uint shareMode,
            IntPtr securityAttributes,
            uint creationDisposition,
            uint flagsAndAttributes,
            IntPtr templateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetFileInformationByHandleEx(
            SafeFileHandle file,
            FILE_INFO_BY_HANDLE_CLASS fileInformationClass,
            out FILE_ATTRIBUTE_TAG_INFO fileInformation,
            uint bufferSize);

        [DllImport("kernel32.dll", EntryPoint = "GetFileInformationByHandleEx", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetFileIdentityByHandleEx(
            SafeFileHandle file,
            FILE_INFO_BY_HANDLE_CLASS fileInformationClass,
            out FILE_ID_INFO fileInformation,
            uint bufferSize);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFinalPathNameByHandleW(
            SafeFileHandle file,
            [Out] char[] path,
            uint pathLength,
            uint flags);

        [DllImport("ntdll.dll")]
        private static extern int NtQueryInformationProcess(
            SafeProcessHandle processHandle,
            int processInformationClass,
            ref IntPtr processInformation,
            uint processInformationLength,
            out uint returnLength);

        private enum FILE_INFO_BY_HANDLE_CLASS
        {
            FileAttributeTagInfo = 9,
            FileIdInfo = 18,
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FILE_ATTRIBUTE_TAG_INFO
        {
            public uint FileAttributes;
            public uint ReparseTag;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FILE_ID_128
        {
            public ulong Low;
            public ulong High;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FILE_ID_INFO
        {
            public ulong VolumeSerialNumber;
            public FILE_ID_128 FileId;
        }
    }

    private static byte[] ReadBoundedHandle(SafeFileHandle handle, int maxBytes, string description)
    {
        var length = RandomAccess.GetLength(handle);
        if (length <= 0 || length > maxBytes)
        {
            throw new InvalidOperationException($"Sidecar provenance stamp '{description}' exceeds its safe size limit.");
        }

        var bytes = new byte[checked((int)length)];
        var offset = 0;
        while (offset < bytes.Length)
        {
            var read = RandomAccess.Read(handle, bytes.AsSpan(offset), offset);
            if (read == 0)
            {
                throw new EndOfStreamException($"Sidecar provenance stamp '{description}' changed while it was being read.");
            }

            offset += read;
        }

        if (RandomAccess.GetLength(handle) != length)
        {
            throw new InvalidOperationException($"Sidecar provenance stamp '{description}' changed while it was being verified.");
        }

        return bytes;
    }

    private static string HashHandle(SafeFileHandle handle)
    {
        var length = RandomAccess.GetLength(handle);
        if (length <= 0)
        {
            throw new InvalidOperationException("Rejected sidecar executable because it is empty.");
        }

        using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[64 * 1024];
        long offset = 0;
        while (offset < length)
        {
            var read = RandomAccess.Read(handle, buffer, offset);
            if (read == 0)
            {
                throw new EndOfStreamException("Sidecar executable changed while it was being hashed.");
            }

            hasher.AppendData(buffer, 0, read);
            offset += read;
        }

        if (RandomAccess.GetLength(handle) != length)
        {
            throw new InvalidOperationException("Sidecar executable changed while it was being verified.");
        }

        return Convert.ToHexString(hasher.GetHashAndReset());
    }

    private static Exception CreateLinuxException(string operation, string message)
    {
        return new Win32Exception(Marshal.GetLastPInvokeError(), $"{message} ({operation}).");
    }
}
