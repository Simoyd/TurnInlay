using System.Diagnostics;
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
    public void NeutralStartupDirectoryResolvesToExistingNonWorkspaceDirectory()
    {
        var neutralStartupDirectory = OpenCodeServerProcess.ResolveNeutralSidecarStartupDirectory();

        Assert.False(string.IsNullOrWhiteSpace(neutralStartupDirectory));
        Assert.True(Directory.Exists(neutralStartupDirectory));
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
        var key = new OpenCodeSidecarLeaseKey(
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
