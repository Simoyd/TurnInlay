using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;
using LauncherProgram = OpenCodeAvalonia.OpenCodeLauncher.Program;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class ManagedWslDistroBoundaryTests
{
    [Theory]
    [MemberData(nameof(ManagedWslDistroNameTestCases.All), MemberType = typeof(ManagedWslDistroNameTestCases))]
    public void FinalOpenCodeLauncherAppliesExactDistroGrammar(string distro, bool expected)
    {
        if (expected)
        {
            LauncherProgram.ValidateResolvedManagedWslDistro(distro);
        }
        else
        {
            Assert.Throws<InvalidOperationException>(() => LauncherProgram.ValidateResolvedManagedWslDistro(distro));
        }
    }

    [Theory]
    [MemberData(nameof(ManagedWslDistroNameTestCases.All), MemberType = typeof(ManagedWslDistroNameTestCases))]
    public void ManagedWslProcessArgumentBoundaryAppliesExactDistroGrammar(string distro, bool expected)
    {
        if (expected)
        {
            var arguments = OpenCodeManagedWslProcessCommandRunner.CreateDistroArguments(distro, ["true"]);
            Assert.Equal(["--distribution", distro, "--exec", "true"], arguments);
        }
        else
        {
            Assert.Throws<ArgumentException>(() =>
                OpenCodeManagedWslProcessCommandRunner.CreateDistroArguments(distro, ["true"]));
        }
    }

    [Theory]
    [MemberData(nameof(ManagedWslDistroNameTestCases.All), MemberType = typeof(ManagedWslDistroNameTestCases))]
    public void ManagedWslRunnerLaunchBoundaryAppliesExactDistroGrammar(string distro, bool expected)
    {
        if (expected)
        {
            var launch = OpenCodeManagedWslRunnerSupervisor.CreateLaunch(
                distro,
                "/home/test/opencode",
                "test sidecar",
                "127.0.0.1",
                18080,
                pureMode: false,
                OpenCodeSidecarConnectionCredentials.CreateForTesting("test-user", "test-password"),
                streamDiagnosticsEnabled: false,
                wslExecutablePath: "wsl.exe",
                managedWslStateScope: new OpenCodeManagedWslStateScope("test-profile"));
            Assert.Contains(distro, launch.StartInfo.ArgumentList);
        }
        else
        {
            Assert.Throws<ArgumentException>(() => OpenCodeManagedWslRunnerSupervisor.CreateLaunch(
                distro,
                "/home/test/opencode",
                "test sidecar",
                "127.0.0.1",
                18080,
                pureMode: false,
                OpenCodeSidecarConnectionCredentials.CreateForTesting("test-user", "test-password"),
                streamDiagnosticsEnabled: false,
                wslExecutablePath: "wsl.exe",
                managedWslStateScope: new OpenCodeManagedWslStateScope("test-profile")));
        }
    }

    [Theory]
    [MemberData(nameof(ManagedWslDistroNameTestCases.All), MemberType = typeof(ManagedWslDistroNameTestCases))]
    public void SharedLeaseTargetBoundaryAppliesExactDistroGrammar(string distro, bool expected)
    {
        var request = new OpenCodeSidecarLeaseRequest(
            "/home/test/workspace",
            "127.0.0.1",
            18080,
            PureMode: false,
            OpenCodeRuntimeAcquisitionKind.ManagedWsl,
            OpenCodeRuntimeTargetKind.WslDistro,
            distro,
            ManagedWslStateScope: new OpenCodeManagedWslStateScope("test-profile"));

        if (expected)
        {
            Assert.Equal(distro, OpenCodeSharedSidecarLeaseManager.CreateTargetBucket(request).TargetAuthority);
        }
        else
        {
            Assert.Throws<InvalidOperationException>(() =>
                OpenCodeSharedSidecarLeaseManager.CreateTargetBucket(request));
        }
    }
}
