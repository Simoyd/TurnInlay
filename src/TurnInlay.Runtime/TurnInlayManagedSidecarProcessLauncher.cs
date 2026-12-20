using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace TurnInlay.Runtime;

internal interface ITurnInlayManagedSidecarProcessHandle : IAsyncDisposable
{
    bool HasExited { get; }

    int? ExitCode { get; }

    StreamReader StandardOutput { get; }

    StreamReader StandardError { get; }

    void Kill();

    Task WaitForExitAsync(CancellationToken cancellationToken);
}

internal static class TurnInlayManagedSidecarProcessLauncher
{
    public static ITurnInlayManagedSidecarProcessHandle Start(
        ProcessStartInfo startInfo,
        string description,
        VerifiedSidecarLaunchTicket? launchTicket = null)
    {
        return OperatingSystem.IsWindows()
            ? WindowsJobContainedProcessHandle.Start(startInfo, description, launchTicket)
            : SystemDiagnosticsProcessHandle.Start(startInfo, launchTicket);
    }

    internal static Process StartInteractive(
        ProcessStartInfo startInfo,
        VerifiedSidecarLaunchTicket launchTicket)
    {
        ArgumentNullException.ThrowIfNull(startInfo);
        ArgumentNullException.ThrowIfNull(launchTicket);
        if (startInfo.UseShellExecute
            || startInfo.RedirectStandardInput
            || startInfo.RedirectStandardOutput
            || startInfo.RedirectStandardError)
        {
            throw new InvalidOperationException("Interactive sidecar launch requires inherited console input and output with UseShellExecute=false.");
        }

        return OperatingSystem.IsWindows()
            ? WindowsJobContainedProcessHandle.StartInteractive(startInfo, launchTicket)
            : StartInteractiveWithSystemDiagnostics(startInfo, launchTicket);
    }

    private static Process StartInteractiveWithSystemDiagnostics(
        ProcessStartInfo startInfo,
        VerifiedSidecarLaunchTicket launchTicket)
    {
        startInfo.FileName = launchTicket.ConsumeApplicationName();
        try
        {
            return Process.Start(startInfo)
                ?? throw new InvalidOperationException("Failed to start the verified interactive OpenCode process.");
        }
        finally
        {
            launchTicket.CompleteProcessCreation();
        }
    }
}

internal sealed class SystemDiagnosticsProcessHandle : ITurnInlayManagedSidecarProcessHandle
{
    private readonly Process _process;

    private SystemDiagnosticsProcessHandle(Process process)
    {
        _process = process;
        StandardOutput = process.StandardOutput;
        StandardError = process.StandardError;
    }

    public bool HasExited => _process.HasExited;

    public int? ExitCode => _process.HasExited ? _process.ExitCode : null;

    public StreamReader StandardOutput { get; }

    public StreamReader StandardError { get; }

    public static SystemDiagnosticsProcessHandle Start(
        ProcessStartInfo startInfo,
        VerifiedSidecarLaunchTicket? launchTicket = null)
    {
        if (launchTicket is not null)
        {
            startInfo.FileName = launchTicket.ConsumeApplicationName();
        }

        var process = new Process
        {
            StartInfo = startInfo,
            EnableRaisingEvents = true,
        };

        try
        {
            if (!process.Start())
            {
                process.Dispose();
                throw new InvalidOperationException("Failed to start the OpenCode server process.");
            }
        }
        finally
        {
            launchTicket?.CompleteProcessCreation();
        }

        return new SystemDiagnosticsProcessHandle(process);
    }

    public void Kill()
    {
        if (!_process.HasExited)
        {
            _process.Kill(entireProcessTree: true);
        }
    }

    public Task WaitForExitAsync(CancellationToken cancellationToken)
    {
        return _process.WaitForExitAsync(cancellationToken);
    }

    public ValueTask DisposeAsync()
    {
        try
        {
            if (!_process.HasExited)
            {
                Kill();
            }
        }
        catch
        {
        }

        _process.Dispose();
        return ValueTask.CompletedTask;
    }
}

internal sealed class WindowsJobContainedProcessHandle : ITurnInlayManagedSidecarProcessHandle
{
    private const uint CreateSuspended = 0x00000004;
    private const uint CreateNoWindow = 0x08000000;
    private const uint CreateUnicodeEnvironment = 0x00000400;
    private const uint ExtendedStartupInfoPresent = 0x00080000;
    private const int StartupInfoUseStdHandles = 0x00000100;
    private const uint HandleFlagInherit = 0x00000001;
    private const uint FileTypeUnknown = 0x0000;
    private const uint FileTypeDisk = 0x0001;
    private const uint FileTypeCharacter = 0x0002;
    private const uint FileTypePipe = 0x0003;
    private const uint FileTypeRemote = 0x8000;
    private const int JobObjectExtendedLimitInformation = 9;
    private const uint JobObjectLimitKillOnJobClose = 0x00002000;
    private const int ProcThreadAttributeHandleList = 0x00020002;
    private readonly Process _process;
    private readonly SafeFileHandle _jobHandle;
    private readonly AnonymousPipeServerStream _standardInputLiveness;
    private readonly AnonymousPipeServerStream _standardOutput;
    private readonly AnonymousPipeServerStream _standardError;
    private readonly TimeSpan _gracefulShutdownTimeout;

    private WindowsJobContainedProcessHandle(
        Process process,
        SafeFileHandle jobHandle,
        AnonymousPipeServerStream standardInputLiveness,
        AnonymousPipeServerStream standardOutput,
        AnonymousPipeServerStream standardError,
        TimeSpan gracefulShutdownTimeout)
    {
        _process = process;
        _jobHandle = jobHandle;
        _standardInputLiveness = standardInputLiveness;
        _standardOutput = standardOutput;
        _standardError = standardError;
        _gracefulShutdownTimeout = gracefulShutdownTimeout;
        StandardOutput = new StreamReader(standardOutput);
        StandardError = new StreamReader(standardError);
    }

    public bool HasExited => _process.HasExited;

    public int? ExitCode => _process.HasExited ? _process.ExitCode : null;

    public StreamReader StandardOutput { get; }

    public StreamReader StandardError { get; }

    public static WindowsJobContainedProcessHandle Start(
        ProcessStartInfo startInfo,
        string description,
        VerifiedSidecarLaunchTicket? launchTicket = null)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Windows Job Object sidecar containment is only available on Windows.");
        }

        ValidateStartInfo(startInfo);

        SafeFileHandle? jobHandle = null;
        AnonymousPipeServerStream? standardInput = null;
        AnonymousPipeServerStream? standardOutput = null;
        AnonymousPipeServerStream? standardError = null;
        SafeHGlobalHandle? inheritedHandleList = null;
        SafeProcThreadAttributeListHandle? attributeList = null;
        SafeHGlobalHandle? environmentHandle = null;
        SafeProcessHandle? processHandle = null;
        SafeFileHandle? threadHandle = null;
        Process? process = null;
        PROCESS_INFORMATION processInformation = default;
        var processCreated = false;

        try
        {
            jobHandle = CreateConfiguredJobObject(description);
            standardInput = new AnonymousPipeServerStream(PipeDirection.Out, HandleInheritability.Inheritable);
            standardOutput = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.Inheritable);
            standardError = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.Inheritable);
            environmentHandle = CreateEnvironmentBlock(startInfo, out var environmentDiagnostics);
            var verifiedLaunchTicket = launchTicket is not null;
            var applicationName = launchTicket?.ConsumeApplicationName() ?? ResolveWindowsApplicationName(startInfo);
            var childHandles = new[]
            {
                standardInput.ClientSafePipeHandle.DangerousGetHandle(),
                standardOutput.ClientSafePipeHandle.DangerousGetHandle(),
                standardError.ClientSafePipeHandle.DangerousGetHandle(),
            };
            inheritedHandleList = CreateInheritedHandleList(childHandles);
            attributeList = CreateHandleAllowListAttributeList(inheritedHandleList, childHandles.Length, description);

            var startupInfo = new STARTUPINFOEX
            {
                StartupInfo = new STARTUPINFO
                {
                    cb = Marshal.SizeOf<STARTUPINFOEX>(),
                    dwFlags = StartupInfoUseStdHandles,
                    hStdInput = childHandles[0],
                    hStdOutput = childHandles[1],
                    hStdError = childHandles[2],
                },
                lpAttributeList = attributeList.DangerousGetHandle(),
            };

            var creationFlags = CreateSuspended | CreateUnicodeEnvironment | ExtendedStartupInfoPresent;
            if (startInfo.CreateNoWindow)
            {
                creationFlags |= CreateNoWindow;
            }

            var commandLine = new StringBuilder(CreateWindowsCommandLine(applicationName, startInfo.ArgumentList));
            var currentDirectory = string.IsNullOrWhiteSpace(startInfo.WorkingDirectory) ? null : startInfo.WorkingDirectory;
            var launchDiagnostics = WindowsProcessLaunchDiagnostics.Create(
                verifiedLaunchTicket,
                applicationName,
                startInfo.ArgumentList.Count,
                commandLine.Length,
                currentDirectory,
                currentDirectory is not null && Directory.Exists(currentDirectory),
                inheritHandles: true,
                creationFlags,
                startupInfo.StartupInfo.cb,
                Marshal.SizeOf<STARTUPINFOEX>(),
                startupInfo.StartupInfo.dwFlags,
                attributeList.DangerousGetHandle() != IntPtr.Zero,
                childHandles.Length,
                checked(childHandles.Length * IntPtr.Size),
                InspectInheritedHandle(childHandles[0]),
                InspectInheritedHandle(childHandles[1]),
                InspectInheritedHandle(childHandles[2]),
                environmentDiagnostics.EntryCount,
                environmentDiagnostics.ByteCount,
                environmentDiagnostics.HasTerminalDoubleNull,
                RuntimeInformation.ProcessArchitecture,
                Environment.OSVersion.Version);
            if (!CreateProcessW(
                    applicationName,
                    commandLine,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    inheritHandles: true,
                    creationFlags,
                    environmentHandle.DangerousGetHandle(),
                    currentDirectory,
                    ref startupInfo,
                    out processInformation))
            {
                var error = Marshal.GetLastPInvokeError();
                throw CreateStartupException(
                    "CreateProcessW",
                    "Failed to create the OpenCode server process for Windows Job Object containment",
                    description,
                    error,
                    launchDiagnostics);
            }

            processCreated = true;
            processHandle = TakeProcessHandle(ref processInformation.hProcess);
            threadHandle = TakeThreadHandle(ref processInformation.hThread);
            launchTicket?.ValidateCreatedWindowsProcess(processHandle);

            if (!AssignProcessToJobObject(jobHandle, processHandle))
            {
                var error = Marshal.GetLastWin32Error();
                TerminateProcess(processHandle, 1);
                throw CreateStartupException("AssignProcessToJobObject", "Failed to assign the OpenCode server process to a Windows Job Object", description, error);
            }

            if (ResumeThread(threadHandle) == uint.MaxValue)
            {
                var error = Marshal.GetLastWin32Error();
                TerminateJobObject(jobHandle, 1);
                TerminateProcess(processHandle, 1);
                throw CreateStartupException("ResumeThread", "Failed to resume the contained OpenCode server process", description, error);
            }

            standardInput.DisposeLocalCopyOfClientHandle();
            standardOutput.DisposeLocalCopyOfClientHandle();
            standardError.DisposeLocalCopyOfClientHandle();

            process = Process.GetProcessById(unchecked((int)processInformation.dwProcessId));
            var gracefulShutdownTimeout = ResolveGracefulShutdownTimeout(startInfo);
            var handle = new WindowsJobContainedProcessHandle(process, jobHandle, standardInput, standardOutput, standardError, gracefulShutdownTimeout);
            process = null;
            jobHandle = null;
            standardInput = null;
            standardOutput = null;
            standardError = null;
            return handle;
        }
        catch
        {
            if (processCreated)
            {
                if (jobHandle is not null)
                {
                    TerminateJobObject(jobHandle, 1);
                }

                if (processHandle is not null && !processHandle.IsInvalid)
                {
                    TerminateProcess(processHandle, 1);
                    WaitForSingleObject(processHandle, 5000);
                }
                else if (IsValidKernelHandle(processInformation.hProcess))
                {
                    using var cleanupHandle = TakeProcessHandle(ref processInformation.hProcess);
                    TerminateProcess(cleanupHandle, 1);
                    WaitForSingleObject(cleanupHandle, 5000);
                }
            }

            process?.Dispose();
            standardInput?.Dispose();
            standardOutput?.Dispose();
            standardError?.Dispose();
            jobHandle?.Dispose();
            throw;
        }
        finally
        {
            launchTicket?.CompleteProcessCreation();
            attributeList?.Dispose();
            inheritedHandleList?.Dispose();
            environmentHandle?.Dispose();
            threadHandle?.Dispose();
            processHandle?.Dispose();
            CloseRawProcessInformationHandles(ref processInformation);
        }
    }

    internal static Process StartInteractive(
        ProcessStartInfo startInfo,
        VerifiedSidecarLaunchTicket launchTicket)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Verified interactive Windows process launch is only available on Windows.");
        }

        SafeHGlobalHandle? environmentHandle = null;
        SafeProcessHandle? processHandle = null;
        SafeFileHandle? threadHandle = null;
        Process? process = null;
        PROCESS_INFORMATION processInformation = default;
        var processCreated = false;

        try
        {
            environmentHandle = CreateEnvironmentBlock(startInfo, out _);
            var applicationName = launchTicket.ConsumeApplicationName();
            var commandLine = new StringBuilder(CreateWindowsCommandLine(applicationName, startInfo.ArgumentList));
            var currentDirectory = string.IsNullOrWhiteSpace(startInfo.WorkingDirectory) ? null : startInfo.WorkingDirectory;
            var startupInfo = new STARTUPINFOEX
            {
                StartupInfo = new STARTUPINFO
                {
                    cb = Marshal.SizeOf<STARTUPINFO>(),
                },
            };

            if (!CreateProcessW(
                    applicationName,
                    commandLine,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    inheritHandles: false,
                    CreateSuspended | CreateUnicodeEnvironment,
                    environmentHandle.DangerousGetHandle(),
                    currentDirectory,
                    ref startupInfo,
                    out processInformation))
            {
                var error = Marshal.GetLastPInvokeError();
                throw CreateStartupException(
                    "CreateProcessW(interactive)",
                    "Failed to create the verified interactive OpenCode process",
                    "the selected immutable sidecar",
                    error);
            }

            processCreated = true;
            processHandle = TakeProcessHandle(ref processInformation.hProcess);
            threadHandle = TakeThreadHandle(ref processInformation.hThread);
            launchTicket.ValidateCreatedWindowsProcess(processHandle);

            if (ResumeThread(threadHandle) == uint.MaxValue)
            {
                var error = Marshal.GetLastPInvokeError();
                TerminateProcess(processHandle, 1);
                throw CreateStartupException(
                    "ResumeThread(interactive)",
                    "Failed to resume the verified interactive OpenCode process",
                    "the selected immutable sidecar",
                    error);
            }

            process = Process.GetProcessById(unchecked((int)processInformation.dwProcessId));
            var result = process;
            process = null;
            return result;
        }
        catch
        {
            if (processCreated)
            {
                if (processHandle is not null && !processHandle.IsInvalid)
                {
                    TerminateProcess(processHandle, 1);
                    WaitForSingleObject(processHandle, 5000);
                }
                else if (IsValidKernelHandle(processInformation.hProcess))
                {
                    using var cleanupHandle = TakeProcessHandle(ref processInformation.hProcess);
                    TerminateProcess(cleanupHandle, 1);
                    WaitForSingleObject(cleanupHandle, 5000);
                }
            }

            process?.Dispose();
            throw;
        }
        finally
        {
            launchTicket.CompleteProcessCreation();
            environmentHandle?.Dispose();
            threadHandle?.Dispose();
            processHandle?.Dispose();
            CloseRawProcessInformationHandles(ref processInformation);
        }
    }

    public void Kill()
    {
        if (_jobHandle.IsInvalid || _jobHandle.IsClosed)
        {
            if (!_process.HasExited)
            {
                _process.Kill(entireProcessTree: true);
            }

            return;
        }

        TerminateJobObject(_jobHandle, 1);
        if (!_process.HasExited)
        {
            try
            {
                _process.Kill(entireProcessTree: true);
            }
            catch
            {
            }
        }
    }

    public Task WaitForExitAsync(CancellationToken cancellationToken)
    {
        return _process.WaitForExitAsync(cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (_gracefulShutdownTimeout > TimeSpan.Zero)
        {
            try
            {
                if (!_process.HasExited)
                {
                    _standardInputLiveness.Dispose();
                    using var gracefulTimeout = new CancellationTokenSource(_gracefulShutdownTimeout);
                    await _process.WaitForExitAsync(gracefulTimeout.Token).ConfigureAwait(false);
                }
            }
            catch
            {
            }
        }

        try
        {
            if (!_process.HasExited)
            {
                Kill();
                using var exitTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                await _process.WaitForExitAsync(exitTimeout.Token).ConfigureAwait(false);
            }
        }
        catch
        {
        }

        try
        {
            _standardInputLiveness.Dispose();
            StandardOutput.Dispose();
            StandardError.Dispose();
        }
        finally
        {
            _standardInputLiveness.Dispose();
            _standardOutput.Dispose();
            _standardError.Dispose();
            _jobHandle.Dispose();
            _process.Dispose();
        }
    }

    private static void ValidateStartInfo(ProcessStartInfo startInfo)
    {
        if (startInfo.UseShellExecute)
        {
            throw new InvalidOperationException("Managed OpenCode sidecar startup requires UseShellExecute=false for containment.");
        }

        if (!startInfo.RedirectStandardOutput || !startInfo.RedirectStandardError)
        {
            throw new InvalidOperationException("Managed OpenCode sidecar startup requires redirected standard output and error for readiness parsing.");
        }

        // This adapter implements stdin redirection itself and retains the write
        // end as the owner's liveness lease. Both ordinary launches and native
        // serve --stdio use that same pipe; Process.Start must not create another.
    }

    internal static TimeSpan ResolveGracefulShutdownTimeout(ProcessStartInfo startInfo)
    {
        if (!TurnInlayManagedWslRunnerSupervisor.IsRunnerLaunch(startInfo))
        {
            return TimeSpan.Zero;
        }

        if (!startInfo.Environment.TryGetValue(TurnInlayManagedWslRunnerSupervisor.ParentGracefulShutdownTimeoutMillisecondsEnvironmentVariable, out var value)
            || string.IsNullOrWhiteSpace(value))
        {
            return TimeSpan.Zero;
        }

        if (!int.TryParse(value, out var milliseconds) || milliseconds <= 0)
        {
            throw new InvalidOperationException("Managed WSL parent graceful shutdown timeout must be a positive integer number of milliseconds.");
        }

        return TimeSpan.FromMilliseconds(milliseconds);
    }

    private static SafeFileHandle CreateConfiguredJobObject(string description)
    {
        var jobHandle = CreateJobObjectW(IntPtr.Zero, null);
        if (jobHandle.IsInvalid)
        {
            throw CreateStartupException("CreateJobObjectW", "Failed to create a Windows Job Object for OpenCode sidecar containment", description);
        }

        var limits = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        {
            BasicLimitInformation = new JOBOBJECT_BASIC_LIMIT_INFORMATION
            {
                LimitFlags = JobObjectLimitKillOnJobClose,
            },
        };

        if (!SetInformationJobObject(
                jobHandle,
                JobObjectExtendedLimitInformation,
                ref limits,
                (uint)Marshal.SizeOf<JOBOBJECT_EXTENDED_LIMIT_INFORMATION>()))
        {
            var exception = CreateStartupException("SetInformationJobObject", "Failed to configure kill-on-close for the OpenCode sidecar Windows Job Object", description);
            jobHandle.Dispose();
            throw exception;
        }

        return jobHandle;
    }

    private static SafeHGlobalHandle CreateEnvironmentBlock(
        ProcessStartInfo startInfo,
        out EnvironmentBlockDiagnostics diagnostics)
    {
        var entries = startInfo.Environment
            .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .Select(pair => pair.Key + "=" + pair.Value)
            .ToArray();
        var block = string.Join('\0', entries) + "\0\0";
        var buffer = Encoding.Unicode.GetBytes(block);
        diagnostics = new EnvironmentBlockDiagnostics(
            entries.Length,
            buffer.Length,
            block.Length >= 2 && block[^2] == '\0' && block[^1] == '\0');
        var handle = IntPtr.Zero;

        try
        {
            handle = Marshal.AllocHGlobal(buffer.Length);
            Marshal.Copy(buffer, 0, handle, buffer.Length);
        }
        catch
        {
            if (handle != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(handle);
            }

            throw;
        }

        return new SafeHGlobalHandle(handle);
    }

    private static WindowsProcessLaunchDiagnostics.HandleSnapshot InspectInheritedHandle(IntPtr handle)
    {
        if (!GetHandleInformation(handle, out var flags))
        {
            var error = Marshal.GetLastPInvokeError();
            return new WindowsProcessLaunchDiagnostics.HandleSnapshot(
                IsValid: false,
                IsInheritable: null,
                WindowsProcessLaunchDiagnostics.HandleType.Unknown,
                error);
        }

        Marshal.SetLastPInvokeError(0);
        var rawType = GetFileType(handle);
        var typeError = rawType == FileTypeUnknown ? Marshal.GetLastPInvokeError() : 0;
        return new WindowsProcessLaunchDiagnostics.HandleSnapshot(
            IsValid: true,
            IsInheritable: (flags & HandleFlagInherit) != 0,
            ClassifyHandleType(rawType),
            typeError == 0 ? null : typeError);
    }

    private static WindowsProcessLaunchDiagnostics.HandleType ClassifyHandleType(uint rawType)
    {
        return rawType switch
        {
            FileTypeDisk => WindowsProcessLaunchDiagnostics.HandleType.Disk,
            FileTypeCharacter => WindowsProcessLaunchDiagnostics.HandleType.Character,
            FileTypePipe => WindowsProcessLaunchDiagnostics.HandleType.Pipe,
            FileTypeRemote => WindowsProcessLaunchDiagnostics.HandleType.Remote,
            _ => WindowsProcessLaunchDiagnostics.HandleType.Unknown,
        };
    }

    private static string ResolveWindowsApplicationName(ProcessStartInfo startInfo)
    {
        if (string.IsNullOrWhiteSpace(startInfo.FileName))
        {
            throw new InvalidOperationException("Managed OpenCode sidecar startup requires an executable path.");
        }

        if (!Path.IsPathFullyQualified(startInfo.FileName))
        {
            throw new InvalidOperationException(
                "Windows managed OpenCode sidecar startup requires a fully qualified executable path; ambient PATH resolution is not supported for built-in sidecars.");
        }

        var executablePath = Path.GetFullPath(startInfo.FileName);
        if (!File.Exists(executablePath))
        {
            throw new FileNotFoundException("Windows managed OpenCode sidecar executable was not found.", executablePath);
        }

        return executablePath;
    }

    private static SafeHGlobalHandle CreateInheritedHandleList(IReadOnlyList<IntPtr> handles)
    {
        var bytes = checked(handles.Count * IntPtr.Size);
        var buffer = IntPtr.Zero;

        try
        {
            buffer = Marshal.AllocHGlobal(bytes);
            for (var index = 0; index < handles.Count; index++)
            {
                Marshal.WriteIntPtr(buffer, index * IntPtr.Size, handles[index]);
            }
        }
        catch
        {
            if (buffer != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(buffer);
            }

            throw;
        }

        return new SafeHGlobalHandle(buffer);
    }

    private static SafeProcThreadAttributeListHandle CreateHandleAllowListAttributeList(
        SafeHGlobalHandle inheritedHandleList,
        int handleCount,
        string description)
    {
        var attributeList = SafeProcThreadAttributeListHandle.Create(attributeCount: 1, description);
        try
        {
            if (!UpdateProcThreadAttribute(
                    attributeList.DangerousGetHandle(),
                    dwFlags: 0,
                    attribute: (IntPtr)ProcThreadAttributeHandleList,
                    lpValue: inheritedHandleList.DangerousGetHandle(),
                    cbSize: (UIntPtr)checked(handleCount * IntPtr.Size),
                    lpPreviousValue: IntPtr.Zero,
                    lpReturnSize: IntPtr.Zero))
            {
                throw CreateStartupException("UpdateProcThreadAttribute", "Failed to configure the Windows sidecar inherited-handle allow-list", description);
            }

            return attributeList;
        }
        catch
        {
            attributeList.Dispose();
            throw;
        }
    }

    private static string CreateWindowsCommandLine(string applicationName, IEnumerable<string> arguments)
    {
        return string.Join(" ", new[] { applicationName }.Concat(arguments).Select(QuoteWindowsArgument));
    }

    private static string QuoteWindowsArgument(string argument)
    {
        if (argument.Length == 0)
        {
            return "\"\"";
        }

        var needsQuotes = argument.Any(char.IsWhiteSpace) || argument.Contains('"', StringComparison.Ordinal);
        if (!needsQuotes)
        {
            return argument;
        }

        var builder = new StringBuilder();
        builder.Append('"');
        var backslashes = 0;
        foreach (var character in argument)
        {
            if (character == '\\')
            {
                backslashes++;
                continue;
            }

            if (character == '"')
            {
                builder.Append('\\', backslashes * 2 + 1);
                builder.Append('"');
                backslashes = 0;
                continue;
            }

            builder.Append('\\', backslashes);
            backslashes = 0;
            builder.Append(character);
        }

        builder.Append('\\', backslashes * 2);
        builder.Append('"');
        return builder.ToString();
    }

    private static SafeProcessHandle TakeProcessHandle(ref IntPtr rawHandle)
    {
        var handle = new SafeProcessHandle(rawHandle, ownsHandle: true);
        rawHandle = IntPtr.Zero;
        return handle;
    }

    private static SafeFileHandle TakeThreadHandle(ref IntPtr rawHandle)
    {
        var handle = new SafeFileHandle(rawHandle, ownsHandle: true);
        rawHandle = IntPtr.Zero;
        return handle;
    }

    private static void CloseRawProcessInformationHandles(ref PROCESS_INFORMATION processInformation)
    {
        CloseRawKernelHandle(ref processInformation.hThread);
        CloseRawKernelHandle(ref processInformation.hProcess);
    }

    private static void CloseRawKernelHandle(ref IntPtr rawHandle)
    {
        if (!IsValidKernelHandle(rawHandle))
        {
            rawHandle = IntPtr.Zero;
            return;
        }

        CloseHandle(rawHandle);
        rawHandle = IntPtr.Zero;
    }

    private static bool IsValidKernelHandle(IntPtr rawHandle)
    {
        return rawHandle != IntPtr.Zero && rawHandle != new IntPtr(-1);
    }

    private static InvalidOperationException CreateStartupException(string stage, string message, string description)
    {
        return CreateStartupException(stage, message, description, Marshal.GetLastWin32Error());
    }

    internal static InvalidOperationException CreateStartupException(
        string stage,
        string message,
        string description,
        int error,
        WindowsProcessLaunchDiagnostics? launchDiagnostics = null)
    {
        var native = new Win32Exception(error);
        var diagnostics = launchDiagnostics is null ? string.Empty : " " + launchDiagnostics.Format(error);
        return new InvalidOperationException(
            $"OpenCode sidecar Windows containment startup failed at stage '{stage}' using {description}. {message}. Native error {error}: {native.Message}{diagnostics}",
            native);
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CreateProcessW(
        string? lpApplicationName,
        StringBuilder lpCommandLine,
        IntPtr lpProcessAttributes,
        IntPtr lpThreadAttributes,
        bool inheritHandles,
        uint creationFlags,
        IntPtr lpEnvironment,
        string? lpCurrentDirectory,
        ref STARTUPINFOEX lpStartupInfo,
        out PROCESS_INFORMATION lpProcessInformation);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool InitializeProcThreadAttributeList(
        IntPtr lpAttributeList,
        int dwAttributeCount,
        uint dwFlags,
        ref UIntPtr lpSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool UpdateProcThreadAttribute(
        IntPtr lpAttributeList,
        uint dwFlags,
        IntPtr attribute,
        IntPtr lpValue,
        UIntPtr cbSize,
        IntPtr lpPreviousValue,
        IntPtr lpReturnSize);

    [DllImport("kernel32.dll")]
    private static extern void DeleteProcThreadAttributeList(IntPtr lpAttributeList);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateJobObjectW(IntPtr lpJobAttributes, string? lpName);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetInformationJobObject(
        SafeFileHandle hJob,
        int jobObjectInformationClass,
        ref JOBOBJECT_EXTENDED_LIMIT_INFORMATION lpJobObjectInformation,
        uint cbJobObjectInformationLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AssignProcessToJobObject(SafeFileHandle hJob, SafeProcessHandle hProcess);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool TerminateJobObject(SafeFileHandle hJob, uint uExitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool TerminateProcess(SafeProcessHandle hProcess, uint uExitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint ResumeThread(SafeFileHandle hThread);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(SafeProcessHandle hHandle, uint dwMilliseconds);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetHandleInformation(IntPtr hObject, out uint lpdwFlags);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint GetFileType(IntPtr hFile);

    private readonly record struct EnvironmentBlockDiagnostics(
        int EntryCount,
        int ByteCount,
        bool HasTerminalDoubleNull);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct STARTUPINFO
    {
        public int cb;
        public string? lpReserved;
        public string? lpDesktop;
        public string? lpTitle;
        public uint dwX;
        public uint dwY;
        public uint dwXSize;
        public uint dwYSize;
        public uint dwXCountChars;
        public uint dwYCountChars;
        public uint dwFillAttribute;
        public int dwFlags;
        public ushort wShowWindow;
        public ushort cbReserved2;
        public IntPtr lpReserved2;
        public IntPtr hStdInput;
        public IntPtr hStdOutput;
        public IntPtr hStdError;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct STARTUPINFOEX
    {
        public STARTUPINFO StartupInfo;
        public IntPtr lpAttributeList;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_INFORMATION
    {
        public IntPtr hProcess;
        public IntPtr hThread;
        public uint dwProcessId;
        public uint dwThreadId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
    {
        public long PerProcessUserTimeLimit;
        public long PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize;
        public UIntPtr MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass;
        public uint SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IO_COUNTERS
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
    {
        public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
        public IO_COUNTERS IoInfo;
        public UIntPtr ProcessMemoryLimit;
        public UIntPtr JobMemoryLimit;
        public UIntPtr PeakProcessMemoryUsed;
        public UIntPtr PeakJobMemoryUsed;
    }

    private sealed class SafeHGlobalHandle : SafeHandle
    {
        public SafeHGlobalHandle(IntPtr handle)
            : base(IntPtr.Zero, ownsHandle: true)
        {
            SetHandle(handle);
        }

        public override bool IsInvalid => handle == IntPtr.Zero;

        protected override bool ReleaseHandle()
        {
            Marshal.FreeHGlobal(handle);
            return true;
        }
    }

    private sealed class SafeProcThreadAttributeListHandle : SafeHandle
    {
        private bool _initialized;

        private SafeProcThreadAttributeListHandle()
            : base(IntPtr.Zero, ownsHandle: true)
        {
        }

        public override bool IsInvalid => handle == IntPtr.Zero;

        public static SafeProcThreadAttributeListHandle Create(int attributeCount, string description)
        {
            var bytes = UIntPtr.Zero;
            _ = InitializeProcThreadAttributeList(IntPtr.Zero, attributeCount, dwFlags: 0, ref bytes);
            if (bytes == UIntPtr.Zero)
            {
                throw CreateStartupException("InitializeProcThreadAttributeList(size)", "Failed to size the Windows sidecar process attribute list", description);
            }

            var attributeList = new SafeProcThreadAttributeListHandle();
            attributeList.SetHandle(Marshal.AllocHGlobal(checked((int)bytes.ToUInt64())));
            if (!InitializeProcThreadAttributeList(attributeList.handle, attributeCount, dwFlags: 0, ref bytes))
            {
                var exception = CreateStartupException("InitializeProcThreadAttributeList", "Failed to initialize the Windows sidecar process attribute list", description);
                attributeList.Dispose();
                throw exception;
            }

            attributeList._initialized = true;
            return attributeList;
        }

        protected override bool ReleaseHandle()
        {
            if (_initialized)
            {
                DeleteProcThreadAttributeList(handle);
            }

            Marshal.FreeHGlobal(handle);
            return true;
        }
    }
}
