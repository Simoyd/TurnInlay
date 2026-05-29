using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class OpenCodeServerProcessLaunchTests
{
    [Fact]
    public void BinaryLaunchUsesNeutralStartupDirectoryInsteadOfWorkspace()
    {
        var selectedWorkspace = Path.Combine(Path.GetTempPath(), "selected-workspace", Guid.NewGuid().ToString("N"));
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");

        var launch = OpenCodeServerProcess.CreateBinaryLaunch(
            CreateFakeExecutablePath(),
            "fake sidecar",
            "127.0.0.1",
            0,
            pureMode: false,
            credentials,
            streamDiagnosticsEnabled: false);

        var neutralStartupDirectory = OpenCodeServerProcess.ResolveNeutralSidecarStartupDirectory();
        Assert.Equal(neutralStartupDirectory, launch.StartInfo.WorkingDirectory);
        Assert.NotEqual(selectedWorkspace, launch.StartInfo.WorkingDirectory);
        Assert.DoesNotContain(selectedWorkspace, launch.StartInfo.ArgumentList);
    }

    [Theory]
    [InlineData("\\\\server\\share\\repo")]
    [InlineData("Z:\\repo")]
    public void BinaryLaunchDoesNotRejectOrCanonicalizeWindowsWorkspaceAliases(string selectedWorkspace)
    {
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");

        var launch = OpenCodeServerProcess.CreateBinaryLaunch(
            CreateFakeExecutablePath(),
            "fake sidecar",
            "127.0.0.1",
            0,
            pureMode: false,
            credentials,
            streamDiagnosticsEnabled: false);

        Assert.NotEqual(selectedWorkspace, launch.StartInfo.WorkingDirectory);
        Assert.DoesNotContain(selectedWorkspace, launch.StartInfo.ArgumentList);
    }

    [Fact]
    public void ManagedWslLaunchUsesExplicitDistroAndDoesNotPutSecretsOnCommandLine()
    {
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");
        var originalWslEnv = Environment.GetEnvironmentVariable("WSLENV");
        var originalConfigDir = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_DIR");
        try
        {
            Environment.SetEnvironmentVariable("WSLENV", "HOST_SECRET/p");
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_DIR", "/tmp/host-config");

            var launch = OpenCodeServerProcess.CreateManagedWslBinaryLaunch(
                "Ubuntu",
                "/home/operator/.opencode/bin/opencode",
                "managed WSL test sidecar",
                "127.0.0.1",
                0,
                pureMode: true,
                credentials,
                streamDiagnosticsEnabled: true);

            Assert.Contains("--distribution", launch.StartInfo.ArgumentList);
            Assert.Contains("Ubuntu", launch.StartInfo.ArgumentList);
            Assert.Contains("--exec", launch.StartInfo.ArgumentList);
            Assert.Contains("/home/operator/.opencode/bin/opencode", launch.StartInfo.ArgumentList);
            Assert.DoesNotContain(credentials.Password, launch.StartInfo.ArgumentList);
            Assert.DoesNotContain(credentials.Authorization.ToString(), launch.StartInfo.ArgumentList);
            Assert.Equal(credentials.Password, launch.StartInfo.Environment[OpenCodeSidecarConnectionSecurity.PasswordEnvironmentVariable]);
            Assert.Contains(OpenCodeSidecarConnectionSecurity.PasswordEnvironmentVariable + "/u", launch.StartInfo.Environment["WSLENV"], StringComparison.Ordinal);
            Assert.Contains(OpenCodeRuntimeStreamDiagnostics.EnvironmentVariableName + "/u", launch.StartInfo.Environment["WSLENV"], StringComparison.Ordinal);
            Assert.DoesNotContain("HOST_SECRET", launch.StartInfo.Environment["WSLENV"], StringComparison.Ordinal);
            Assert.False(launch.StartInfo.Environment.ContainsKey("OPENCODE_CONFIG_DIR"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("WSLENV", originalWslEnv);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_DIR", originalConfigDir);
        }
    }

    [Fact]
    public void NeutralStartupDirectoryResolvesToExistingNonWorkspaceDirectory()
    {
        var neutralStartupDirectory = OpenCodeServerProcess.ResolveNeutralSidecarStartupDirectory();

        Assert.False(string.IsNullOrWhiteSpace(neutralStartupDirectory));
        Assert.True(Directory.Exists(neutralStartupDirectory));
    }

    [Fact]
    public async Task CreateLaunchAsyncCancelledBeforeResolutionDoesNotWrapCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var request = new OpenCodeSidecarLeaseRequest(
            Path.Combine(Path.GetTempPath(), "cancelled-launch", Guid.NewGuid().ToString("N")),
            "127.0.0.1",
            0,
            PureMode: false);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => OpenCodeServerProcess.CreateLaunchAsync(request, cancellation.Token));
    }

    [Fact]
    public void WindowsProcessInformationUsesRawHandlesForCreateProcessMarshalling()
    {
        var launcherType = typeof(OpenCodeManagedSidecarProcessLauncher).Assembly.GetType("OpenCodeAvalonia.Runtime.WindowsJobContainedProcessHandle");
        Assert.NotNull(launcherType);
        var processInformationType = launcherType!.GetNestedType("PROCESS_INFORMATION", BindingFlags.NonPublic);
        Assert.NotNull(processInformationType);

        var handleFields = processInformationType!
            .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(static field => field.Name is "hProcess" or "hThread")
            .ToArray();

        Assert.Equal(2, handleFields.Length);
        Assert.All(handleFields, field =>
        {
            Assert.Equal(typeof(IntPtr), field.FieldType);
            Assert.False(typeof(SafeHandle).IsAssignableFrom(field.FieldType));
        });
    }

    [Fact]
    public async Task StartAsyncReadsEndpointAndDisposeStopsFakeSidecarProcess()
    {
        var launch = CreateFakeServerLaunch(new Uri("http://127.0.0.1:18080/"), expectedPort: 18080);

        var process = await OpenCodeServerProcess.StartAsync(launch, CancellationToken.None);

        Assert.True(process.IsRunning);

        await process.DisposeAsync();

        Assert.False(process.IsRunning);
    }

    [Fact]
    public async Task StartAsyncDisposesPartialProcessWhenEndpointValidationFails()
    {
        var launch = CreateFakeServerLaunch(new Uri("http://127.0.0.1:18081/"), expectedPort: 18080);

        await Assert.ThrowsAsync<InvalidOperationException>(() => OpenCodeServerProcess.StartAsync(launch, CancellationToken.None));
    }

    [Fact]
    public async Task StartAsyncEarlyExitIncludesExitCodeAndRedactedOutput()
    {
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");
        var launch = CreateFakeServerLaunch(CreateEarlyExitStartInfo(credentials.Password), credentials, expectedPort: 18080);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => OpenCodeServerProcess.StartAsync(launch, CancellationToken.None));

        Assert.Contains("exited before startup completed", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Exit code:", exception.Message, StringComparison.Ordinal);
        Assert.Contains("<redacted>", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(credentials.Password, exception.Message, StringComparison.Ordinal);
    }

    private static string CreateFakeExecutablePath()
    {
        return OperatingSystem.IsWindows()
            ? @"C:\opencode-test\opencode.exe"
            : "/opencode-test/opencode";
    }

    private static OpenCodeSidecarLaunch CreateFakeServerLaunch(Uri reportedEndpoint, int expectedPort)
    {
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");
        var startInfo = CreateFakeServerStartInfo(reportedEndpoint);
        return CreateFakeServerLaunch(startInfo, credentials, expectedPort);
    }

    private static OpenCodeSidecarLaunch CreateFakeServerLaunch(
        ProcessStartInfo startInfo,
        OpenCodeSidecarConnectionCredentials credentials,
        int expectedPort)
    {
        var key = new OpenCodeSidecarLeaseKey(
            OpenCodeSharedSidecarLeaseManager.CreateTargetBucket(new OpenCodeSidecarLeaseRequest(Path.GetTempPath(), "127.0.0.1", expectedPort, PureMode: false)),
            "127.0.0.1",
            expectedPort,
            PureMode: false,
            "fake-contained-sidecar",
            OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
            OpenCodeRuntimeSidecarIdentityKind.Dev,
            OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit,
            StreamDiagnosticsEnabled: false,
            StreamDiagnosticsSchemaMarker: OpenCodeRuntimeStreamDiagnostics.SchemaMarker,
            "fake-launch-environment");
        return new OpenCodeSidecarLaunch(
            startInfo,
            "fake contained sidecar test process",
            key,
            OpenCodeRuntimeDiagnosticSidecarProvenance.Unknown(OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit, OpenCodeRuntimeStreamDiagnostics.SchemaMarker, false),
            credentials);
    }

    private static ProcessStartInfo CreateEarlyExitStartInfo(string secret)
    {
        if (OperatingSystem.IsWindows())
        {
            var startInfo = CreateCommonStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe"));
            startInfo.ArgumentList.Add("/c");
            startInfo.ArgumentList.Add($"echo startup failed {secret} 1>&2 & exit /b 7");
            return startInfo;
        }

        var shellStartInfo = CreateCommonStartInfo("/bin/sh");
        shellStartInfo.ArgumentList.Add("-c");
        shellStartInfo.ArgumentList.Add($"printf '%s\n' 'startup failed {secret}' >&2; exit 7");
        return shellStartInfo;
    }

    private static ProcessStartInfo CreateFakeServerStartInfo(Uri reportedEndpoint)
    {
        if (OperatingSystem.IsWindows())
        {
            var startInfo = CreateCommonStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe"));
            startInfo.ArgumentList.Add("/c");
            startInfo.ArgumentList.Add($"echo opencode server listening on {reportedEndpoint} & ping -n 30 127.0.0.1 > nul");
            return startInfo;
        }

        var shellStartInfo = CreateCommonStartInfo("/bin/sh");
        shellStartInfo.ArgumentList.Add("-c");
        shellStartInfo.ArgumentList.Add($"printf '%s\n' 'opencode server listening on {reportedEndpoint}'; sleep 30");
        return shellStartInfo;
    }

    private static ProcessStartInfo CreateCommonStartInfo(string fileName)
    {
        return new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
    }
}
