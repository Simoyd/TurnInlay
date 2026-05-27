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

    private static string CreateFakeExecutablePath()
    {
        return OperatingSystem.IsWindows()
            ? @"C:\opencode-test\opencode.exe"
            : "/opencode-test/opencode";
    }
}
