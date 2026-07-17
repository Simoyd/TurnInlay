using System.ComponentModel;
using System.Runtime.InteropServices;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class WindowsProcessLaunchDiagnosticsTests
{
    [Theory]
    [InlineData(@"\\?\Volume{4f41e808-4d7c-4c3a-b099-18f5990e3b0d}\runtime\opencode.exe", "volume-guid")]
    [InlineData(@"\\?\C:\runtime\opencode.exe", "extended-drive")]
    [InlineData(@"C:\runtime\opencode.exe", "drive-letter")]
    [InlineData(@"\\server\share\runtime\opencode.exe", "unc")]
    [InlineData(@"\\?\UNC\server\share\runtime\opencode.exe", "unc")]
    [InlineData(@"\\?\Volume{not-a-guid}\runtime\opencode.exe", "other")]
    [InlineData(@"relative\runtime\opencode.exe", "other")]
    [InlineData(null, "none")]
    public void PathClassifierReturnsOnlyBoundedShape(string? path, string expected)
    {
        Assert.Equal(expected, WindowsProcessLaunchDiagnostics.ClassifyPath(path));
    }

    [Fact]
    public void FormatterReportsNativeCallShapeWithoutRawPathsOrHandles()
    {
        const string applicationName = @"\\?\Volume{4f41e808-4d7c-4c3a-b099-18f5990e3b0d}\Users\alice\secret-repo\runtimes\win-x64\native\opencode.exe";
        const string currentDirectory = @"C:\Users\alice\private-workspace";
        var pipe = new WindowsProcessLaunchDiagnostics.HandleSnapshot(
            IsValid: true,
            IsInheritable: true,
            WindowsProcessLaunchDiagnostics.HandleType.Pipe,
            InspectionError: null);
        var invalid = new WindowsProcessLaunchDiagnostics.HandleSnapshot(
            IsValid: false,
            IsInheritable: null,
            WindowsProcessLaunchDiagnostics.HandleType.Unknown,
            InspectionError: 6);
        var diagnostics = WindowsProcessLaunchDiagnostics.Create(
            verifiedLaunchTicket: true,
            applicationName,
            argumentCount: 8,
            commandLineLength: 512,
            currentDirectory,
            currentDirectoryExists: true,
            inheritHandles: true,
            creationFlags: 0x08080404,
            startupInfoSize: 112,
            expectedStartupInfoSize: 112,
            startupFlags: 0x00000100,
            attributeListPresent: true,
            handleListCount: 3,
            handleListBytes: 24,
            standardInput: pipe,
            standardOutput: pipe,
            standardError: invalid,
            environmentEntries: 42,
            environmentBytes: 4096,
            environmentDoubleNull: true,
            processArchitecture: Architecture.X64,
            osVersion: new Version(10, 0, 26100, 0));

        var formatted = diagnostics.Format(nativeError: 87);

        Assert.Equal(
            $"CreateProcess diagnostics: applicationSource=verified-ticket; applicationKind=volume-guid; applicationLength={applicationName.Length}; "
            + "applicationSuffix=opencode.exe; argumentCount=8; commandLineLength=512; currentDirectoryKind=drive-letter; "
            + $"currentDirectoryLength={currentDirectory.Length}; currentDirectoryExists=true; inheritHandles=true; "
            + "creationFlags=0x08080404; startupInfoSize=112; expectedStartupInfoSize=112; startupFlags=0x00000100; "
            + "attributeListPresent=true; handleListCount=3; handleListBytes=24; "
            + "stdin={valid=true,inherit=true,type=pipe,inspectionError=none}; "
            + "stdout={valid=true,inherit=true,type=pipe,inspectionError=none}; "
            + "stderr={valid=false,inherit=unknown,type=unknown,inspectionError=6}; "
            + "environmentEntries=42; environmentBytes=4096; environmentDoubleNull=true; "
            + "processArchitecture=x64; osBuild=10.0.26100.0; nativeError=87.",
            formatted);
        Assert.DoesNotContain(applicationName, formatted, StringComparison.Ordinal);
        Assert.DoesNotContain(currentDirectory, formatted, StringComparison.Ordinal);
        Assert.DoesNotContain("alice", formatted, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-repo", formatted, StringComparison.Ordinal);
        Assert.DoesNotContain("private-workspace", formatted, StringComparison.Ordinal);
        Assert.True(formatted.Length < 1200);
    }

    [Fact]
    public void FormatterOmitsUnexpectedExecutableSuffix()
    {
        var unknownHandle = new WindowsProcessLaunchDiagnostics.HandleSnapshot(
            IsValid: false,
            IsInheritable: null,
            WindowsProcessLaunchDiagnostics.HandleType.Unknown,
            InspectionError: 6);
        var diagnostics = WindowsProcessLaunchDiagnostics.Create(
            verifiedLaunchTicket: false,
            @"C:\sensitive\unexpected executable name.exe",
            argumentCount: 0,
            commandLineLength: 42,
            currentDirectory: null,
            currentDirectoryExists: false,
            inheritHandles: true,
            creationFlags: 0,
            startupInfoSize: 0,
            expectedStartupInfoSize: 0,
            startupFlags: 0,
            attributeListPresent: false,
            handleListCount: 0,
            handleListBytes: 0,
            standardInput: unknownHandle,
            standardOutput: unknownHandle,
            standardError: unknownHandle,
            environmentEntries: 0,
            environmentBytes: 4,
            environmentDoubleNull: true,
            processArchitecture: Architecture.X86,
            osVersion: new Version(10, 0));

        var formatted = diagnostics.Format(nativeError: 87);

        Assert.Contains("applicationSource=ordinary-path", formatted, StringComparison.Ordinal);
        Assert.Contains("applicationSuffix=omitted", formatted, StringComparison.Ordinal);
        Assert.Contains("currentDirectoryKind=none", formatted, StringComparison.Ordinal);
        Assert.DoesNotContain("unexpected executable name.exe", formatted, StringComparison.Ordinal);
        Assert.DoesNotContain("sensitive", formatted, StringComparison.Ordinal);
    }

    [Fact]
    public void StartupExceptionUsesCapturedNativeErrorAndBoundedSnapshot()
    {
        var pipe = new WindowsProcessLaunchDiagnostics.HandleSnapshot(
            IsValid: true,
            IsInheritable: true,
            WindowsProcessLaunchDiagnostics.HandleType.Pipe,
            InspectionError: null);
        var diagnostics = WindowsProcessLaunchDiagnostics.Create(
            verifiedLaunchTicket: true,
            @"\\?\Volume{4f41e808-4d7c-4c3a-b099-18f5990e3b0d}\private\opencode.exe",
            argumentCount: 1,
            commandLineLength: 100,
            currentDirectory: @"C:\private",
            currentDirectoryExists: true,
            inheritHandles: true,
            creationFlags: 0x08080404,
            startupInfoSize: 112,
            expectedStartupInfoSize: 112,
            startupFlags: 0x00000100,
            attributeListPresent: true,
            handleListCount: 3,
            handleListBytes: 24,
            standardInput: pipe,
            standardOutput: pipe,
            standardError: pipe,
            environmentEntries: 12,
            environmentBytes: 1024,
            environmentDoubleNull: true,
            processArchitecture: Architecture.X64,
            osVersion: new Version(10, 0, 26100, 0));

        var exception = WindowsJobContainedProcessHandle.CreateStartupException(
            "CreateProcessW",
            "Failed to create process",
            "test sidecar",
            error: 87,
            diagnostics);

        var native = Assert.IsType<Win32Exception>(exception.InnerException);
        Assert.Equal(87, native.NativeErrorCode);
        Assert.Contains("stage 'CreateProcessW'", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Native error 87", exception.Message, StringComparison.Ordinal);
        Assert.Contains("CreateProcess diagnostics:", exception.Message, StringComparison.Ordinal);
        Assert.Contains("nativeError=87", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("private\\opencode.exe", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(@"C:\private", exception.Message, StringComparison.Ordinal);
    }
}
