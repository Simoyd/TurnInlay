using TurnInlay.Core;
using TurnInlay.Runtime;
using LauncherProgram = TurnInlay.SidecarLauncher.Program;

namespace TurnInlay.Runtime.Tests;

public sealed class ManagedWslDistroBoundaryTests
{
    [Theory]
    [MemberData(nameof(ManagedWslDistroNameTestCases.All), MemberType = typeof(ManagedWslDistroNameTestCases))]
    public void FinalSidecarLauncherAppliesExactDistroGrammar(string distro, bool expected)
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
            var arguments = TurnInlayManagedWslProcessCommandRunner.CreateDistroArguments(distro, ["true"]);
            Assert.Equal(["--distribution", distro, "--exec", "true"], arguments);
        }
        else
        {
            Assert.Throws<ArgumentException>(() =>
                TurnInlayManagedWslProcessCommandRunner.CreateDistroArguments(distro, ["true"]));
        }
    }

    [Theory]
    [MemberData(nameof(ManagedWslDistroNameTestCases.All), MemberType = typeof(ManagedWslDistroNameTestCases))]
    public void ManagedWslRunnerLaunchBoundaryAppliesExactDistroGrammar(string distro, bool expected)
    {
        if (expected)
        {
            var launch = TurnInlayManagedWslRunnerSupervisor.CreateLaunch(
                distro,
                "/home/test/opencode",
                "test sidecar",
                "127.0.0.1",
                18080,
                pureMode: false,
                TurnInlaySidecarConnectionCredentials.CreateForTesting("test-user", "test-password"),
                wslExecutablePath: "wsl.exe",
                managedWslStateScope: new TurnInlayManagedWslStateScope("test-profile"));
            Assert.Contains(distro, launch.StartInfo.ArgumentList);
        }
        else
        {
            Assert.Throws<ArgumentException>(() => TurnInlayManagedWslRunnerSupervisor.CreateLaunch(
                distro,
                "/home/test/opencode",
                "test sidecar",
                "127.0.0.1",
                18080,
                pureMode: false,
                TurnInlaySidecarConnectionCredentials.CreateForTesting("test-user", "test-password"),
                wslExecutablePath: "wsl.exe",
                managedWslStateScope: new TurnInlayManagedWslStateScope("test-profile")));
        }
    }

    [Theory]
    [MemberData(nameof(ManagedWslDistroNameTestCases.All), MemberType = typeof(ManagedWslDistroNameTestCases))]
    public void SharedLeaseTargetBoundaryAppliesExactDistroGrammar(string distro, bool expected)
    {
        var request = new TurnInlaySidecarLeaseRequest(
            "/home/test/workspace",
            "127.0.0.1",
            18080,
            PureMode: false,
            TurnInlayRuntimeAcquisitionKind.ManagedWsl,
            TurnInlayRuntimeTargetKind.WslDistro,
            distro,
            ManagedWslStateScope: new TurnInlayManagedWslStateScope("test-profile"));

        if (expected)
        {
            Assert.Equal(distro, TurnInlaySharedSidecarLeaseManager.CreateTargetBucket(request).TargetAuthority);
        }
        else
        {
            Assert.Throws<InvalidOperationException>(() =>
                TurnInlaySharedSidecarLeaseManager.CreateTargetBucket(request));
        }
    }
}
