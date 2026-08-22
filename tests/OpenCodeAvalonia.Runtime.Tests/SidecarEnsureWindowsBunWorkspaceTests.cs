using System.Text;
using System.Text.Json.Nodes;
using System.Formats.Tar;
using OpenCodeAvalonia.SidecarEnsure;
using Xunit;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class SidecarEnsureWindowsBunWorkspaceTests : IDisposable
{
    private const string SourceRequest = "github:anomalyco/ghostty-web#main";
    private const string SelectedRequest = "github:anomalyco/ghostty-web#20bd361";
    private readonly string root;

    public SidecarEnsureWindowsBunWorkspaceTests()
    {
        root = Path.Combine(Path.GetTempPath(), "OpenCodeAvalonia", "sidecar-ensure-windows-bun-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
    }

    [Fact]
    public async Task CorruptReusedWindowsLocalBunWorkspaceRefreshesAndRetriesOnce()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        await CreateReusableWorkspaceAndRemoveCacheAsync(repo, environment).ConfigureAwait(false);
        var buildRoot = GetOnlyBuildRoot(environment.TempRoot);
        var staleMarker = Path.Combine(buildRoot, "node_modules", ".bun", "vite", "missing-client-marker.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(staleMarker)!);
        File.WriteAllText(staleMarker, "stale", Encoding.UTF8);

        var retryRunner = new RecordingSidecarEnsureProcessRunner(repo) { BuildFailuresBeforeSuccess = 1 };
        InstallProgramTestHooks(retryRunner, environment.TempRoot);
        try
        {
            var exitCode = await Program.Main(["--target-dir", Path.Combine(root, "app"), "--repo-root", repo.Root]).ConfigureAwait(false);

            Assert.Equal(0, exitCode);
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.Equal(2, retryRunner.InstallCommandCount);
        Assert.Equal(2, retryRunner.BuildCommandCount);
        Assert.False(File.Exists(staleMarker), staleMarker);
        Assert.True(File.Exists(Path.Combine(root, "app", "runtimes", "win-x64", "native", "opencode.exe")));
    }

    [Fact]
    public async Task ReusedWindowsLocalBunWorkspaceFailureStopsAfterOneRefreshAttempt()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        await CreateReusableWorkspaceAndRemoveCacheAsync(repo, environment).ConfigureAwait(false);
        var retryRunner = new RecordingSidecarEnsureProcessRunner(repo) { BuildFailuresBeforeSuccess = int.MaxValue };
        var error = new StringWriter();
        var originalError = Console.Error;
        InstallProgramTestHooks(retryRunner, environment.TempRoot);
        try
        {
            Console.SetError(error);
            var exitCode = await Program.Main(["--target-dir", Path.Combine(root, "app"), "--repo-root", repo.Root]).ConfigureAwait(false);

            Assert.Equal(1, exitCode);
        }
        finally
        {
            Console.SetError(originalError);
            ResetProgramTestHooks();
        }

        var message = error.ToString();
        Assert.Equal(2, retryRunner.InstallCommandCount);
        Assert.Equal(2, retryRunner.BuildCommandCount);
        Assert.Contains("Bun install or build failed after refreshing the reused Windows-local Bun build workspace", message, StringComparison.Ordinal);
        Assert.Contains("The refresh was attempted once", message, StringComparison.Ordinal);
        Assert.Contains("Error: <path> was not found", message, StringComparison.Ordinal);
        Assert.Contains("stage=child-process", message, StringComparison.Ordinal);
        Assert.Contains("category=child-process-failure", message, StringComparison.Ordinal);
        Assert.Contains("exitCode=1", message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FreshWindowsLocalBunWorkspaceFailureIsNotRetried()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        var runner = new RecordingSidecarEnsureProcessRunner(repo) { BuildFailuresBeforeSuccess = int.MaxValue };
        var error = new StringWriter();
        var originalError = Console.Error;
        InstallProgramTestHooks(runner, environment.TempRoot);
        try
        {
            Console.SetError(error);
            var exitCode = await Program.Main(["--target-dir", Path.Combine(root, "app"), "--repo-root", repo.Root]).ConfigureAwait(false);

            Assert.Equal(1, exitCode);
        }
        finally
        {
            Console.SetError(originalError);
            ResetProgramTestHooks();
        }

        Assert.Equal(1, runner.InstallCommandCount);
        Assert.Equal(1, runner.BuildCommandCount);
        Assert.DoesNotContain("after refreshing the reused Windows-local Bun build workspace", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task WslGitlinkArchiveWorkspaceIsNormalizedBeforeExactFrozenInstallAndCheckoutStaysUnchanged()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        var before = repo.SnapshotSelectedCheckout();
        var runner = new RecordingSidecarEnsureProcessRunner(repo);
        InstallProgramTestHooks(runner, environment.TempRoot, useWslCheckout: true);
        try
        {
            Assert.Equal(0, await Program.Main(["--target-dir", Path.Combine(root, "app"), "--repo-root", repo.Root]));
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.Equal(1, runner.InstallCommandCount);
        Assert.Equal(0, runner.InvalidInstallWorkspaceCount);
        Assert.True(runner.ArchiveObserved);
        Assert.All(runner.Requests.Where(static request => request.ClearEnvironment), static request => Assert.True(request.RedactDisplay));
        Assert.Equal(OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit, runner.ArchiveObject);
        Assert.True(runner.MaterializedFileLinkObserved);
        Assert.True(runner.MaterializedDirectoryLinkObserved);
        Assert.All(runner.ExactObjectRequests, static request =>
        {
            Assert.Contains("cat-file", request.Arguments);
            Assert.DoesNotContain("HEAD", request.Arguments);
        });
        Assert.Equal(before, repo.SnapshotSelectedCheckout());
    }

    [Fact]
    public async Task WslGitFailureUsesUniversalSafeBoundaryWithoutCommandOrPathDisclosure()
    {
        const string sentinel = "PRIVATE_WSL_GIT_SENTINEL";
        using var repo = FakeSidecarEnsureRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        var runner = new RecordingSidecarEnsureProcessRunner(repo)
        {
            FailWslGitOutput = $"[ERROR] EACCES git failed at /home/{sentinel}/repo",
        };
        var error = new StringWriter();
        var originalError = Console.Error;
        InstallProgramTestHooks(runner, environment.TempRoot, useWslCheckout: true);
        try
        {
            Console.SetError(error);
            Assert.Equal(1, await Program.Main(["--target-dir", Path.Combine(root, "app"), "--repo-root", repo.Root]));
        }
        finally
        {
            Console.SetError(originalError);
            ResetProgramTestHooks();
        }

        Assert.Contains("stage=wsl-git-process", error.ToString(), StringComparison.Ordinal);
        Assert.Contains("category=child-process-failure", error.ToString(), StringComparison.Ordinal);
        Assert.Contains("exitCode=41", error.ToString(), StringComparison.Ordinal);
        Assert.Contains("[ERROR] EACCES <sensitive> failed at <path>", error.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(sentinel, error.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("--distribution", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExactObjectProofIgnoresWorkingTreeCrlfFilterBytesAndDrivesIdentity()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        repo.RewriteWorkingTreeWithCrlf("packages/opencode/package.json");
        var objectBytes = repo.ReadTrackedObject("packages/opencode/package.json");
        var workingBytes = File.ReadAllBytes(Path.Combine(repo.UpstreamRoot, "packages", "opencode", "package.json"));
        Assert.False(objectBytes.AsSpan().SequenceEqual(workingBytes));

        var runner = new RecordingSidecarEnsureProcessRunner(repo);
        InstallProgramTestHooks(runner, environment.TempRoot);
        try
        {
            Assert.Equal(0, await Program.Main(["--target-dir", Path.Combine(root, "app"), "--repo-root", repo.Root]));
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.Equal(0, runner.InvalidInstallWorkspaceCount);
        var stampPath = Directory.GetFiles(Path.Combine(repo.Root, "artifacts"), "opencode-dev-sidecar.stamp.json", SearchOption.AllDirectories).Single();
        var stamp = JsonNode.Parse(File.ReadAllText(stampPath))!.AsObject();
        var stampedHash = stamp["identity"]!["inputs"]!["opencodePackageJsonSha256"]!.GetValue<string>();
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(objectBytes)), stampedHash);
        Assert.NotEqual(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(workingBytes)), stampedHash);
    }

    [Theory]
    [InlineData(WorkspaceDrift.Source)]
    [InlineData(WorkspaceDrift.Mixed)]
    [InlineData(WorkspaceDrift.Drifted)]
    [InlineData(WorkspaceDrift.Missing)]
    [InlineData(WorkspaceDrift.BuildScript)]
    [InlineData(WorkspaceDrift.RootPackage)]
    public async Task ReuseVerifiesActualNormalizedContentsAndRefreshesStaleWorkspace(WorkspaceDrift drift)
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        await CreateReusableWorkspaceAndRemoveCacheAsync(repo, environment);
        var buildRoot = GetOnlyBuildRoot(environment.TempRoot);
        var staleMarker = Path.Combine(buildRoot, "stale-workspace-marker.txt");
        File.WriteAllText(staleMarker, "stale", Encoding.UTF8);
        DriftWorkspace(buildRoot, drift);

        var runner = new RecordingSidecarEnsureProcessRunner(repo);
        InstallProgramTestHooks(runner, environment.TempRoot);
        try
        {
            Assert.Equal(0, await Program.Main(["--target-dir", Path.Combine(root, "app"), "--repo-root", repo.Root]));
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.False(File.Exists(staleMarker));
        Assert.Equal(1, runner.InstallCommandCount);
        Assert.Equal(0, runner.InvalidInstallWorkspaceCount);
    }

    [Fact]
    public async Task SameIdentityInDifferentCheckoutsUsesIsolatedTempWorkspaces()
    {
        using var repoA = FakeSidecarEnsureRepo.Create(root, "repo-a");
        using var repoB = FakeSidecarEnsureRepo.Create(root, "repo-b");
        using var environment = TestEnvironment.Create(root);

        await RunSuccessfulAsync(repoA, environment, Path.Combine(root, "app-a"));
        var firstWorkspace = Assert.Single(Directory.GetDirectories(Path.Combine(environment.TempRoot, "oca-b")));
        var marker = Path.Combine(firstWorkspace, "s", "keep-a.txt");
        File.WriteAllText(marker, "keep", Encoding.UTF8);
        DeleteDirectoryIfExists(Path.Combine(repoA.Root, "artifacts"));

        await RunSuccessfulAsync(repoB, environment, Path.Combine(root, "app-b"));

        Assert.Equal(2, Directory.GetDirectories(Path.Combine(environment.TempRoot, "oca-b")).Length);
        Assert.True(File.Exists(marker));
    }

    [Fact]
    public async Task FullStampCheckoutDiscriminatorMismatchForcesSafeRefresh()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        await CreateReusableWorkspaceAndRemoveCacheAsync(repo, environment);
        var workspaceRoot = Assert.Single(Directory.GetDirectories(Path.Combine(environment.TempRoot, "oca-b")));
        var stampPath = Path.Combine(workspaceRoot, "workspace.stamp.json");
        var stamp = JsonNode.Parse(File.ReadAllText(stampPath))!.AsObject();
        var discriminator = stamp["checkoutDiscriminator"]!.GetValue<string>();
        stamp["checkoutDiscriminator"] = discriminator[..^1] + (discriminator[^1] == '0' ? "1" : "0");
        File.WriteAllText(stampPath, stamp.ToJsonString(), Encoding.UTF8);
        var marker = Path.Combine(workspaceRoot, "s", "stale.txt");
        File.WriteAllText(marker, "stale", Encoding.UTF8);

        await RunSuccessfulAsync(repo, environment, Path.Combine(root, "app"));

        Assert.False(File.Exists(marker));
    }

    [Fact]
    public async Task WorkspaceStampUsesFullOpaqueCheckoutDiscriminatorWithoutRawSourcePath()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        await CreateReusableWorkspaceAndRemoveCacheAsync(repo, environment);
        var workspaceRoot = Assert.Single(Directory.GetDirectories(Path.Combine(environment.TempRoot, "oca-b")));
        var stamp = JsonNode.Parse(File.ReadAllText(Path.Combine(workspaceRoot, "workspace.stamp.json")))!.AsObject();

        Assert.Null(stamp["sourceRoot"]);
        Assert.Equal(64, stamp["checkoutDiscriminator"]!.GetValue<string>().Length);
        Assert.Equal(16, Path.GetFileName(workspaceRoot).Length);
    }

    [Theory]
    [InlineData(StampNormalizationDrift.MissingInput)]
    [InlineData(StampNormalizationDrift.ExtraInput)]
    [InlineData(StampNormalizationDrift.WrongFingerprint)]
    public async Task StampNormalizationEvidenceMismatchForcesRefresh(StampNormalizationDrift drift)
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        await CreateReusableWorkspaceAndRemoveCacheAsync(repo, environment);
        var workspaceRoot = Assert.Single(Directory.GetDirectories(Path.Combine(environment.TempRoot, "oca-b")));
        var stampPath = Path.Combine(workspaceRoot, "workspace.stamp.json");
        var stamp = JsonNode.Parse(File.ReadAllText(stampPath))!.AsObject();
        var inputs = stamp["normalizationInputPaths"]!.AsArray();
        switch (drift)
        {
            case StampNormalizationDrift.MissingInput:
                inputs.RemoveAt(inputs.Count - 1);
                break;
            case StampNormalizationDrift.ExtraInput:
                inputs.Add("extra/package.json");
                break;
            case StampNormalizationDrift.WrongFingerprint:
                stamp["normalizationPlanFingerprint"] = "wrong";
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(drift));
        }

        File.WriteAllText(stampPath, stamp.ToJsonString(), Encoding.UTF8);
        var marker = Path.Combine(workspaceRoot, "s", "stale.txt");
        File.WriteAllText(marker, "stale", Encoding.UTF8);

        await RunSuccessfulAsync(repo, environment, Path.Combine(root, "app"));

        Assert.False(File.Exists(marker));
    }

    [Fact]
    public async Task LinkedOwnedTempAncestorIsRejectedBeforeDeleteOrBun()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        var external = Path.Combine(root, "external-workspace");
        Directory.CreateDirectory(external);
        var marker = Path.Combine(external, "keep.txt");
        File.WriteAllText(marker, "keep", Encoding.UTF8);
        if (!TryCreateDirectorySymbolicLink(Path.Combine(environment.TempRoot, "oca-b"), external))
        {
            return;
        }

        var runner = new RecordingSidecarEnsureProcessRunner(repo);
        InstallProgramTestHooks(runner, environment.TempRoot);
        try
        {
            Assert.Equal(1, await Program.Main(["--target-dir", Path.Combine(root, "app"), "--repo-root", repo.Root]));
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.True(File.Exists(marker));
        Assert.Equal(0, runner.InstallCommandCount);
        Assert.Equal(0, runner.BuildCommandCount);
    }

    [Fact]
    public async Task LinkedWorkspaceComponentIsRejectedBeforeExternalDeleteOrBun()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        await CreateReusableWorkspaceAndRemoveCacheAsync(repo, environment);
        var workspaceRoot = Assert.Single(Directory.GetDirectories(Path.Combine(environment.TempRoot, "oca-b")));
        Directory.Delete(workspaceRoot, recursive: true);
        var external = Path.Combine(root, "external-selected-workspace");
        var externalBuildRoot = Path.Combine(external, "s");
        Directory.CreateDirectory(externalBuildRoot);
        var marker = Path.Combine(externalBuildRoot, "keep.txt");
        File.WriteAllText(marker, "keep", Encoding.UTF8);
        if (!TryCreateDirectorySymbolicLink(workspaceRoot, external))
        {
            return;
        }

        var runner = new RecordingSidecarEnsureProcessRunner(repo);
        InstallProgramTestHooks(runner, environment.TempRoot);
        try
        {
            Assert.Equal(1, await Program.Main(["--target-dir", Path.Combine(root, "app"), "--repo-root", repo.Root]));
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.True(File.Exists(marker));
        Assert.Equal(0, runner.InstallCommandCount);
        Assert.Equal(0, runner.BuildCommandCount);
    }

    [Fact]
    public async Task ExportedSourceDriftFailsBeforeBunAndDoesNotWriteWorkspaceStamp()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        var runner = new RecordingSidecarEnsureProcessRunner(repo) { ArchiveDriftPath = "bun.lock" };
        InstallProgramTestHooks(runner, environment.TempRoot, useWslCheckout: true);
        try
        {
            Assert.Equal(1, await Program.Main(["--target-dir", Path.Combine(root, "app"), "--repo-root", repo.Root]));
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.Equal(0, runner.InstallCommandCount);
        Assert.Empty(Directory.GetFiles(Path.Combine(environment.TempRoot, "oca-b"), "workspace.stamp.json", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task EscapingTrackedArchiveLinkIsRejectedBeforeWindowsBun()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        var runner = new RecordingSidecarEnsureProcessRunner(repo) { ArchiveHasEscapingSymlink = true };
        InstallProgramTestHooks(runner, environment.TempRoot);
        try
        {
            Assert.Equal(1, await Program.Main(["--target-dir", Path.Combine(root, "app"), "--repo-root", repo.Root]));
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.Equal(OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit, runner.ArchiveObject);
        Assert.Equal(0, runner.InstallCommandCount);
        Assert.Equal(0, runner.BuildCommandCount);
    }

    [Fact]
    public async Task CyclicTrackedArchiveLinkIsRejectedBeforeWindowsBun()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        var runner = new RecordingSidecarEnsureProcessRunner(repo) { ArchiveHasCyclicSymlink = true };
        InstallProgramTestHooks(runner, environment.TempRoot);
        try
        {
            Assert.Equal(1, await Program.Main(["--target-dir", Path.Combine(root, "cycle-app"), "--repo-root", repo.Root]));
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.Equal(0, runner.InstallCommandCount);
        Assert.Equal(0, runner.BuildCommandCount);
    }

    [Theory]
    [InlineData("packages/opencode/script/build.ts")]
    [InlineData("package.json")]
    public async Task MaterializedNonPlanSourceMutationImmediatelyBeforeBunFailsClosed(string relativePath)
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        var runner = new RecordingSidecarEnsureProcessRunner(repo) { PreInstallMutationPath = relativePath };
        InstallProgramTestHooks(runner, environment.TempRoot);
        try
        {
            Assert.Equal(1, await Program.Main(["--target-dir", Path.Combine(root, "app"), "--repo-root", repo.Root]));
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.Equal(0, runner.InstallCommandCount);
        Assert.Equal(0, runner.BuildCommandCount);
    }

    [Fact]
    public async Task AncestorSwapImmediatelyBeforeNodeModulesCleanupDoesNotTouchExternalTargetOrRunBun()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        using var environment = TestEnvironment.Create(root);
        var external = Path.Combine(root, "external-pre-clean-swap");
        var externalNodeModules = Path.Combine(external, "s", "node_modules");
        Directory.CreateDirectory(externalNodeModules);
        var sentinel = Path.Combine(externalNodeModules, "keep.txt");
        File.WriteAllText(sentinel, "keep", Encoding.UTF8);

        var runner = new RecordingSidecarEnsureProcessRunner(repo);
        InstallProgramTestHooks(runner, environment.TempRoot);
        Program.BeforeWindowsInstallStateCleanupForTesting = buildRoot =>
        {
            var workspaceRoot = Directory.GetParent(buildRoot)!.FullName;
            Directory.Delete(workspaceRoot, recursive: true);
            Directory.CreateSymbolicLink(workspaceRoot, external);
        };
        try
        {
            Assert.Equal(1, await Program.Main(["--target-dir", Path.Combine(root, "app"), "--repo-root", repo.Root]));
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.True(File.Exists(sentinel));
        Assert.Equal("keep", File.ReadAllText(sentinel));
        Assert.Equal(0, runner.InstallCommandCount);
        Assert.Equal(0, runner.BuildCommandCount);
    }

    [Fact]
    public void ClearWindowsBunInstallStateRemovesReadOnlyNestedNodeModulesTree()
    {
        var buildRoot = Path.Combine(root, "build");
        var packageRoot = Path.Combine(buildRoot, "packages", "opencode");
        var nodeModulesRoot = Path.Combine(packageRoot, "node_modules");
        var lockedPackageRoot = Path.Combine(nodeModulesRoot, "@opencode", "core");
        var packageFile = Path.Combine(lockedPackageRoot, "package.json");
        Directory.CreateDirectory(lockedPackageRoot);
        File.WriteAllText(packageFile, "{}", Encoding.UTF8);
        File.SetAttributes(packageFile, File.GetAttributes(packageFile) | FileAttributes.ReadOnly);
        File.SetAttributes(lockedPackageRoot, File.GetAttributes(lockedPackageRoot) | FileAttributes.ReadOnly);

        Program.ClearWindowsBunInstallState(buildRoot);

        Assert.False(Directory.Exists(nodeModulesRoot), nodeModulesRoot);
        Assert.True(Directory.Exists(packageRoot), packageRoot);
    }

    [Fact]
    public void ClearWindowsBunInstallStateDeletesDirectoryLinksWithoutFollowingTargets()
    {
        var buildRoot = Path.Combine(root, "linked-build");
        var nodeModulesRoot = Path.Combine(buildRoot, "node_modules");
        var targetRoot = Path.Combine(root, "external-core");
        var targetMarker = Path.Combine(targetRoot, "package.json");
        Directory.CreateDirectory(nodeModulesRoot);
        Directory.CreateDirectory(targetRoot);
        File.WriteAllText(targetMarker, "{}", Encoding.UTF8);
        if (!TryCreateDirectorySymbolicLink(Path.Combine(nodeModulesRoot, "core"), targetRoot))
        {
            return;
        }

        Program.ClearWindowsBunInstallState(buildRoot);

        Assert.False(Directory.Exists(nodeModulesRoot), nodeModulesRoot);
        Assert.True(File.Exists(targetMarker), targetMarker);
    }

    [Fact]
    public void ClearWindowsBunInstallStateUnlinksLinkedNodeModulesRootWithoutFollowingTarget()
    {
        var buildRoot = Path.Combine(root, "linked-node-modules-root");
        var external = Path.Combine(root, "external-node-modules-root");
        Directory.CreateDirectory(buildRoot);
        Directory.CreateDirectory(external);
        var marker = Path.Combine(external, "keep.txt");
        File.WriteAllText(marker, "keep", Encoding.UTF8);
        if (!TryCreateDirectorySymbolicLink(Path.Combine(buildRoot, "node_modules"), external))
        {
            return;
        }

        Program.ClearWindowsBunInstallState(buildRoot);

        Assert.False(Directory.Exists(Path.Combine(buildRoot, "node_modules")));
        Assert.True(File.Exists(marker));
    }

    [WindowsFact]
    public async Task ClearWindowsBunInstallStateUnlinksWindowsJunctionRootWithoutFollowingTarget()
    {
        var buildRoot = Path.Combine(root, "junction-node-modules-root");
        var external = Path.Combine(root, "external-junction-root");
        Directory.CreateDirectory(buildRoot);
        Directory.CreateDirectory(external);
        var marker = Path.Combine(external, "keep.txt");
        File.WriteAllText(marker, "keep", Encoding.UTF8);
        var junction = Path.Combine(buildRoot, "node_modules");
        var startInfo = new System.Diagnostics.ProcessStartInfo("cmd.exe")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("/d");
        startInfo.ArgumentList.Add("/c");
        startInfo.ArgumentList.Add("mklink");
        startInfo.ArgumentList.Add("/J");
        startInfo.ArgumentList.Add(junction);
        startInfo.ArgumentList.Add(external);
        var result = await BoundedTestProcess.RunAsync(
            startInfo,
            TimeSpan.FromSeconds(10),
            "Windows junction creation");
        Assert.Equal(0, result.ExitCode);

        Program.ClearWindowsBunInstallState(buildRoot);

        Assert.False(Directory.Exists(junction));
        Assert.True(File.Exists(marker));
    }

    [Fact]
    public void WindowsBunInstallStateCleanupDeletesReadOnlyNodeModulesEntries()
    {
        var buildRoot = Path.Combine(root, "windows-bun-readonly", "source");
        var readOnlyShim = Path.Combine(buildRoot, "node_modules", ".bin", "check");
        Directory.CreateDirectory(Path.GetDirectoryName(readOnlyShim)!);
        File.WriteAllText(readOnlyShim, "shim", Encoding.UTF8);
        File.SetAttributes(readOnlyShim, File.GetAttributes(readOnlyShim) | FileAttributes.ReadOnly);

        Program.ClearWindowsBunInstallState(buildRoot);

        Assert.False(Directory.Exists(Path.Combine(buildRoot, "node_modules")));
        Assert.True(Directory.Exists(buildRoot));
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(root, recursive: true);
        }
        catch
        {
        }
    }

    private static bool TryCreateDirectorySymbolicLink(string linkPath, string targetPath)
    {
        try
        {
            Directory.CreateSymbolicLink(linkPath, targetPath);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            return false;
        }
    }

    private static async Task CreateReusableWorkspaceAndRemoveCacheAsync(FakeSidecarEnsureRepo repo, TestEnvironment environment)
    {
        var warmRunner = new RecordingSidecarEnsureProcessRunner(repo);
        InstallProgramTestHooks(warmRunner, environment.TempRoot);
        try
        {
            var exitCode = await Program.Main(["--target-dir", Path.Combine(environment.Root, "warm"), "--repo-root", repo.Root]).ConfigureAwait(false);
            Assert.Equal(0, exitCode);
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.Equal(1, warmRunner.InstallCommandCount);
        Assert.Equal(1, warmRunner.BuildCommandCount);
        DeleteDirectoryIfExists(Path.Combine(repo.Root, "artifacts"));
    }

    private static async Task RunSuccessfulAsync(FakeSidecarEnsureRepo repo, TestEnvironment environment, string target)
    {
        var runner = new RecordingSidecarEnsureProcessRunner(repo);
        InstallProgramTestHooks(runner, environment.TempRoot);
        try
        {
            Assert.Equal(0, await Program.Main(["--target-dir", target, "--repo-root", repo.Root]));
            Assert.Equal(0, runner.InvalidInstallWorkspaceCount);
        }
        finally
        {
            ResetProgramTestHooks();
        }
    }

    private static void DriftWorkspace(string buildRoot, WorkspaceDrift drift)
    {
        var manifestPath = Path.Combine(buildRoot, "packages", "opencode", "package.json");
        var lockPath = Path.Combine(buildRoot, "bun.lock");
        switch (drift)
        {
            case WorkspaceDrift.Source:
                File.WriteAllText(manifestPath, File.ReadAllText(manifestPath).Replace(SelectedRequest, SourceRequest, StringComparison.Ordinal), new UTF8Encoding(false));
                File.WriteAllText(lockPath, ReplaceFirst(File.ReadAllText(lockPath), SelectedRequest, SourceRequest), new UTF8Encoding(false));
                break;
            case WorkspaceDrift.Mixed:
                File.WriteAllText(manifestPath, File.ReadAllText(manifestPath).Replace(SelectedRequest, SourceRequest, StringComparison.Ordinal), new UTF8Encoding(false));
                break;
            case WorkspaceDrift.Drifted:
                File.AppendAllText(lockPath, "\n", new UTF8Encoding(false));
                break;
            case WorkspaceDrift.Missing:
                File.Delete(manifestPath);
                break;
            case WorkspaceDrift.BuildScript:
                File.AppendAllText(Path.Combine(buildRoot, "packages", "opencode", "script", "build.ts"), "\n", new UTF8Encoding(false));
                break;
            case WorkspaceDrift.RootPackage:
                File.AppendAllText(Path.Combine(buildRoot, "package.json"), "\n", new UTF8Encoding(false));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(drift));
        }
    }

    private static string ReplaceFirst(string value, string oldValue, string newValue)
    {
        var index = value.IndexOf(oldValue, StringComparison.Ordinal);
        return index < 0 ? value : string.Concat(value.AsSpan(0, index), newValue, value.AsSpan(index + oldValue.Length));
    }

    private static string GetOnlyBuildRoot(string tempRoot)
    {
        var ocaRoot = Path.Combine(tempRoot, "oca-b");
        var workspaceRoot = Assert.Single(Directory.GetDirectories(ocaRoot));
        return Path.Combine(workspaceRoot, "s");
    }

    private static void InstallProgramTestHooks(RecordingSidecarEnsureProcessRunner fakeRunner, string tempRoot, bool useWslCheckout = false)
    {
        Program.ProcessRunnerForTesting = fakeRunner.RunAsync;
        Program.ExactGitObjectReaderForTesting = fakeRunner.ReadExactGitObjectAsync;
        Program.CurrentRuntimeIdentifierForTesting = () => "win-x64";
        Program.IsWindowsHostForTesting = () => true;
        Program.TempPathForTesting = () => tempRoot;
        if (useWslCheckout)
        {
            Program.WindowsRootForTesting = () => Path.Combine(tempRoot, "windows");
            Program.WslExecutableExistsForTesting = _ => true;
            Program.WslCheckoutForTesting = _ => ("Ubuntu-Test", "/source/repo");
        }
    }

    private static void ResetProgramTestHooks()
    {
        Program.ProcessRunnerForTesting = null;
        Program.ExactGitObjectReaderForTesting = null;
        Program.BeforeWindowsInstallStateCleanupForTesting = null;
        Program.AfterTrackedArchiveValidationForTesting = null;
        Program.BeforeNormalizedArchiveValidationForTesting = null;
        Program.CurrentRuntimeIdentifierForTesting = null;
        Program.IsWindowsHostForTesting = null;
        Program.TempPathForTesting = null;
        Program.WindowsRootForTesting = null;
        Program.WslExecutableExistsForTesting = null;
        Program.WslCheckoutForTesting = null;
    }

    private static void DeleteDirectoryIfExists(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    public enum WorkspaceDrift { Source, Mixed, Drifted, Missing, BuildScript, RootPackage }

    public enum StampNormalizationDrift { MissingInput, ExtraInput, WrongFingerprint }

    private sealed class TestEnvironment : IDisposable
    {
        private readonly string? originalPath;

        private TestEnvironment(string root, string tempRoot, string? originalPath)
        {
            Root = root;
            TempRoot = tempRoot;
            this.originalPath = originalPath;
        }

        public string Root { get; }

        public string TempRoot { get; }

        public static TestEnvironment Create(string root)
        {
            var tempRoot = Path.Combine(root, "temp");
            var toolRoot = Path.Combine(root, "tools-bin");
            Directory.CreateDirectory(tempRoot);
            Directory.CreateDirectory(toolRoot);
            File.WriteAllText(Path.Combine(toolRoot, "bun"), string.Empty);
            File.WriteAllText(Path.Combine(toolRoot, "git"), string.Empty);
            var originalPath = Environment.GetEnvironmentVariable("PATH");
            Environment.SetEnvironmentVariable("PATH", toolRoot + Path.PathSeparator + originalPath);
            return new TestEnvironment(root, tempRoot, originalPath);
        }

        public void Dispose()
        {
            Environment.SetEnvironmentVariable("PATH", originalPath);
        }
    }

    private sealed class FakeSidecarEnsureRepo : IDisposable
    {
        private readonly Dictionary<string, byte[]> trackedObjectFiles = new(StringComparer.Ordinal);

        private FakeSidecarEnsureRepo(string root)
        {
            Root = root;
        }

        public string Root { get; }

        public string UpstreamRoot => Path.Combine(Root, "upstream", "opencode");

        public static FakeSidecarEnsureRepo Create(string parent, string name = "repo")
        {
            var repo = new FakeSidecarEnsureRepo(Path.Combine(parent, name));
            Directory.CreateDirectory(repo.Root);
            File.WriteAllText(Path.Combine(repo.Root, "OpenCodeAvalonia.sln"), string.Empty);
            WriteText(Path.Combine(repo.Root, "tools", "OpenCodeAvalonia.SidecarEnsure", "Program.cs"), "sidecar ensure source");
            WriteText(Path.Combine(repo.Root, "tools", "OpenCodeAvalonia.SidecarEnsure", "BunBuildInputNormalizer.cs"), "normalizer source");
            WriteText(Path.Combine(repo.Root, "tools", "OpenCodeAvalonia.SidecarEnsure", "OpenCodeAvalonia.SidecarEnsure.csproj"), "<Project />");
            WriteText(Path.Combine(repo.UpstreamRoot, "package.json"), "{\"name\":\"root\",\"packageManager\":\"bun@1.2.3\"}");
            WriteText(Path.Combine(repo.UpstreamRoot, "bun.lock"), CreateBunLock());
            WriteText(Path.Combine(repo.UpstreamRoot, "packages", "opencode", "package.json"), "{\"name\":\"opencode\",\"version\":\"1.18.13\",\"scripts\":{\"build\":\"bun run script/build.ts\"},\"dependencies\":{\"ghostty-web\":\"github:anomalyco/ghostty-web#main\"}}");
            WriteText(Path.Combine(repo.UpstreamRoot, "packages", "opencode", "script", "build.ts"), "Bun.spawnSync([\"bun\",\"--version\"]);");
            var imagePath = Path.Combine(repo.UpstreamRoot, "packages", "app", "src", "assets", "icon.png");
            Directory.CreateDirectory(Path.GetDirectoryName(imagePath)!);
            File.WriteAllBytes(imagePath, [0x00, 0x11, 0x7f, 0x80, 0xff]);
            var emailAssetPath = Path.Combine(repo.UpstreamRoot, "packages", "console", "mail", "emails", "templates", "static", "logo.bin");
            Directory.CreateDirectory(Path.GetDirectoryName(emailAssetPath)!);
            File.WriteAllBytes(emailAssetPath, [0xde, 0xad, 0xbe, 0xef]);
            WriteText(Path.Combine(repo.UpstreamRoot, "UNTRACKED-SENTINEL.txt"), "must not export");
            foreach (var relativePath in new[] { "package.json", "bun.lock", "packages/opencode/package.json", "packages/opencode/script/build.ts", "packages/app/src/assets/icon.png", "packages/console/mail/emails/templates/static/logo.bin" })
            {
                repo.trackedObjectFiles.Add(relativePath, File.ReadAllBytes(Combine(repo.UpstreamRoot, relativePath)));
            }
            return repo;
        }

        public byte[] ReadTrackedObject(string relativePath) => (byte[])trackedObjectFiles[relativePath].Clone();

        public void RewriteWorkingTreeWithCrlf(string relativePath)
        {
            var path = Combine(UpstreamRoot, relativePath);
            var text = Encoding.UTF8.GetString(trackedObjectFiles[relativePath]);
            var filtered = text.Contains('\n')
                ? text.Replace("\n", "\r\n", StringComparison.Ordinal)
                : text + "\r\n";
            File.WriteAllText(path, filtered, new UTF8Encoding(false));
        }

        public void WriteTrackedArchive(string archivePath, string objectName, string? driftPath, bool addEscapingSymlink, bool addCyclicSymlink)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(archivePath)!);
            using var output = File.Create(archivePath);
            WritePaxGlobalHeader(output, objectName);
            using var writer = new TarWriter(output, TarEntryFormat.Ustar, leaveOpen: false);
            foreach (var relativePath in new[] { "package.json", "bun.lock", "packages/opencode/package.json", "packages/opencode/script/build.ts", "packages/app/src/assets/icon.png", "packages/console/mail/emails/templates/static/logo.bin" })
            {
                var bytes = ReadTrackedObject(relativePath);
                if (string.Equals(relativePath, driftPath, StringComparison.Ordinal))
                {
                    bytes = bytes.Concat("\n"u8.ToArray()).ToArray();
                }

                using var data = new MemoryStream(bytes);
                writer.WriteEntry(new UstarTarEntry(TarEntryType.RegularFile, relativePath) { DataStream = data });
            }

            if (addEscapingSymlink)
            {
                writer.WriteEntry(new UstarTarEntry(TarEntryType.SymbolicLink, "escape-link") { LinkName = "../outside" });
            }
            else if (addCyclicSymlink)
            {
                writer.WriteEntry(new UstarTarEntry(TarEntryType.SymbolicLink, "cycle-a") { LinkName = "cycle-b" });
                writer.WriteEntry(new UstarTarEntry(TarEntryType.SymbolicLink, "cycle-b") { LinkName = "cycle-a" });
            }
            else
            {
                writer.WriteEntry(new UstarTarEntry(TarEntryType.SymbolicLink, "packages/app/src/assets/icon-dark.png") { LinkName = "icon.png" });
                writer.WriteEntry(new UstarTarEntry(TarEntryType.SymbolicLink, "packages/console/app/public/email") { LinkName = "../../mail/emails/templates/static" });
            }
        }

        public IReadOnlyDictionary<string, string> SnapshotSelectedCheckout() =>
            Directory.EnumerateFiles(UpstreamRoot, "*", SearchOption.AllDirectories)
                .OrderBy(static path => path, StringComparer.Ordinal)
                .ToDictionary(
                    path => Path.GetRelativePath(UpstreamRoot, path),
                    path => Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path))),
                    StringComparer.Ordinal);

        public void Dispose()
        {
        }

        private static void WriteText(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }

        private static string Combine(string basePath, string relativePath) =>
            relativePath.Split('/').Aggregate(basePath, static (current, segment) => Path.Combine(current, segment));

        private static string CreateBunLock() => """
            {
              "lockfileVersion": 1,
              "workspaces": {
                "": { "name": "root" },
                "packages/opencode": {
                  "name": "opencode",
                  "dependencies": { "ghostty-web": "github:anomalyco/ghostty-web#main" }
                }
              },
              "packages": {
                "opencode/ghostty-web": [
                  "ghostty-web@github:anomalyco/ghostty-web#20bd361",
                  {},
                  "anomalyco-ghostty-web-20bd361",
                  "sha256-AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA="
                ]
              }
            }
            """;
    }

    private sealed class RecordingSidecarEnsureProcessRunner
    {
        public RecordingSidecarEnsureProcessRunner(FakeSidecarEnsureRepo repo)
        {
            Repo = repo;
        }

        public FakeSidecarEnsureRepo Repo { get; }

        public int BuildFailuresBeforeSuccess { get; init; }

        public int InstallCommandCount { get; private set; }

        public int BuildCommandCount { get; private set; }

        public int InvalidInstallWorkspaceCount { get; private set; }

        public bool ArchiveObserved { get; private set; }

        public string? ArchiveDriftPath { get; init; }

        public string? PreInstallMutationPath { get; init; }

        public bool ArchiveHasEscapingSymlink { get; init; }

        public bool ArchiveHasCyclicSymlink { get; init; }

        public string? ArchiveObject { get; private set; }

        public string? FailWslGitOutput { get; init; }

        public List<ProcessRequest> ExactObjectRequests { get; } = [];

        public List<ProcessRequest> Requests { get; } = [];

        public bool MaterializedFileLinkObserved { get; private set; }

        public bool MaterializedDirectoryLinkObserved { get; private set; }

        private int buildFailuresRemaining;

        private bool buildFailureCounterInitialized;

        public Task<ProcessResult> RunAsync(ProcessRequest request)
        {
            Requests.Add(request);
            if (!buildFailureCounterInitialized)
            {
                buildFailuresRemaining = BuildFailuresBeforeSuccess;
                buildFailureCounterInitialized = true;
            }

            if (request.Arguments.Contains("--exec", StringComparer.Ordinal)
                && request.Arguments.Contains("git", StringComparer.Ordinal))
            {
                return Task.FromResult(HandleWslGit(request));
            }

            if (Path.GetFileNameWithoutExtension(request.FilePath).Equals("git", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(HandleGit(request));
            }

            if (request.Arguments.SequenceEqual(["--version"], StringComparer.Ordinal))
            {
                if (Path.GetFileNameWithoutExtension(request.FilePath).Equals("bun", StringComparison.OrdinalIgnoreCase)
                    && PreInstallMutationPath is not null)
                {
                    var workspace = Directory.GetDirectories(Path.Combine(Path.GetDirectoryName(Repo.Root)!, "temp", "oca-b"), "s", SearchOption.AllDirectories).Single();
                    File.AppendAllText(PreInstallMutationPath.Split('/').Aggregate(workspace, static (current, segment) => Path.Combine(current, segment)), "\n", new UTF8Encoding(false));
                }

                return Task.FromResult(Success(OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion + "\n"));
            }

            if (Path.GetFileNameWithoutExtension(request.FilePath).Equals("bun", StringComparison.OrdinalIgnoreCase)
                && request.Arguments.Contains("install", StringComparer.Ordinal))
            {
                InstallCommandCount++;
                var materializedLink = Path.Combine(request.WorkingDirectory, "packages", "app", "src", "assets", "icon-dark.png");
                MaterializedFileLinkObserved = File.Exists(materializedLink)
                    && !File.GetAttributes(materializedLink).HasFlag(FileAttributes.ReparsePoint)
                    && File.ReadAllBytes(materializedLink).AsSpan().SequenceEqual(new byte[] { 0x00, 0x11, 0x7f, 0x80, 0xff });
                var materializedDirectoryAsset = Path.Combine(request.WorkingDirectory, "packages", "console", "app", "public", "email", "logo.bin");
                MaterializedDirectoryLinkObserved = File.Exists(materializedDirectoryAsset)
                    && !File.GetAttributes(materializedDirectoryAsset).HasFlag(FileAttributes.ReparsePoint)
                    && File.ReadAllBytes(materializedDirectoryAsset).AsSpan().SequenceEqual(new byte[] { 0xde, 0xad, 0xbe, 0xef });
                if (!request.Arguments.SequenceEqual(["install", "--offline", "--frozen-lockfile", "--ignore-scripts"], StringComparer.Ordinal)
                    || !WorkspaceIsExactlyNormalized(request.WorkingDirectory))
                {
                    InvalidInstallWorkspaceCount++;
                    return Task.FromResult(new ProcessResult(1, string.Empty, "fake install rejected non-normalized workspace"));
                }

                return Task.FromResult(Success(string.Empty));
            }

            if (Path.GetFileNameWithoutExtension(request.FilePath).Equals("bun", StringComparison.OrdinalIgnoreCase)
                && request.Arguments.Contains("build", StringComparer.Ordinal))
            {
                BuildCommandCount++;
                if (buildFailuresRemaining > 0)
                {
                    buildFailuresRemaining--;
                    return Task.FromResult(new ProcessResult(1, string.Empty, "Error: node_modules/.bun/vite/vite/dist/client/client.mjs was not found\n"));
                }

                var builtExecutable = Path.Combine(request.WorkingDirectory, "dist", "opencode-windows-x64-baseline", "bin", "opencode.exe");
                Directory.CreateDirectory(Path.GetDirectoryName(builtExecutable)!);
                File.WriteAllText(builtExecutable, "fake opencode", Encoding.UTF8);
                return Task.FromResult(Success(string.Empty));
            }

            return Task.FromResult(Success(string.Empty));
        }

        public Task<byte[]> ReadExactGitObjectAsync(ProcessRequest request, string relativePath)
        {
            ExactObjectRequests.Add(request);
            var objectArgument = request.Arguments.Last();
            Assert.Equal($"{OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit}:{relativePath}", objectArgument);
            return Task.FromResult(Repo.ReadTrackedObject(relativePath));
        }

        private ProcessResult HandleGit(ProcessRequest request)
        {
            if (request.Arguments.SequenceEqual(["rev-parse", "--show-toplevel"], StringComparer.Ordinal))
            {
                return Success(Repo.Root);
            }

            if (request.Arguments.SequenceEqual(["rev-parse", "HEAD:upstream/opencode"], StringComparer.Ordinal)
                || request.Arguments.SequenceEqual(["rev-parse", "HEAD"], StringComparer.Ordinal))
            {
                return Success(OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit);
            }

            if (request.Arguments.SequenceEqual(["status", "--porcelain", "--untracked-files=no"], StringComparer.Ordinal)
                || request.Arguments.Contains("submodule", StringComparer.Ordinal))
            {
                return Success(string.Empty);
            }

            if (request.Arguments.Count > 0 && request.Arguments[0] == "archive")
            {
                WriteArchiveFromRequest(request.Arguments, static path => path);
                return Success(string.Empty);
            }

            return Success(string.Empty);
        }

        private ProcessResult HandleWslGit(ProcessRequest request)
        {
            if (FailWslGitOutput is not null)
            {
                return new ProcessResult(41, string.Empty, FailWslGitOutput);
            }

            var gitIndex = request.Arguments.ToList().IndexOf("git");
            var arguments = request.Arguments.Skip(gitIndex + 1).ToArray();
            if (arguments.SequenceEqual(["rev-parse", "--show-toplevel"], StringComparer.Ordinal))
            {
                return Success("/source/repo\n");
            }

            if (arguments.SequenceEqual(["rev-parse", "HEAD:upstream/opencode"], StringComparer.Ordinal)
                || arguments.SequenceEqual(["rev-parse", "HEAD"], StringComparer.Ordinal))
            {
                return Success(OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit + "\n");
            }

            if (arguments.SequenceEqual(["status", "--porcelain", "--untracked-files=no"], StringComparer.Ordinal)
                || arguments.Contains("submodule", StringComparer.Ordinal))
            {
                return Success(string.Empty);
            }

            if (arguments.Length > 0 && arguments[0] == "archive")
            {
                WriteArchiveFromRequest(arguments, path => path.Replace("/source/repo", Repo.Root, StringComparison.Ordinal));
                return Success(string.Empty);
            }

            return Success(string.Empty);
        }

        private static bool WorkspaceIsExactlyNormalized(string workspaceRoot)
        {
            var manifest = File.ReadAllText(Path.Combine(workspaceRoot, "packages", "opencode", "package.json"));
            var bunLock = File.ReadAllText(Path.Combine(workspaceRoot, "bun.lock"));
            var materializedLink = Path.Combine(workspaceRoot, "packages", "app", "src", "assets", "icon-dark.png");
            var linkIsRegularCopy = File.Exists(materializedLink)
                && !File.GetAttributes(materializedLink).HasFlag(FileAttributes.ReparsePoint)
                && File.ReadAllBytes(materializedLink).AsSpan().SequenceEqual(new byte[] { 0x00, 0x11, 0x7f, 0x80, 0xff });
            return manifest.Contains(SelectedRequest, StringComparison.Ordinal)
                && !manifest.Contains(SourceRequest, StringComparison.Ordinal)
                && bunLock.Contains(SelectedRequest, StringComparison.Ordinal)
                && !bunLock.Contains(SourceRequest, StringComparison.Ordinal)
                && !File.Exists(Path.Combine(workspaceRoot, "UNTRACKED-SENTINEL.txt"))
                && linkIsRegularCopy;
        }

        private void WriteArchiveFromRequest(IReadOnlyList<string> arguments, Func<string, string> mapPath)
        {
            var outputIndex = arguments.ToList().IndexOf("--output");
            ArchiveObject = arguments[^1];
            ArchiveObserved = true;
            Repo.WriteTrackedArchive(mapPath(arguments[outputIndex + 1]), ArchiveObject, ArchiveDriftPath, ArchiveHasEscapingSymlink, ArchiveHasCyclicSymlink);
        }

        private static ProcessResult Success(string output) => new(0, output, string.Empty);
    }

    private static void WritePaxGlobalHeader(Stream output, string comment)
    {
        var body = $" comment={comment}\n";
        var length = Encoding.UTF8.GetByteCount(body) + 1;
        while (Encoding.UTF8.GetByteCount(length.ToString(System.Globalization.CultureInfo.InvariantCulture) + body) != length)
        {
            length = Encoding.UTF8.GetByteCount(length.ToString(System.Globalization.CultureInfo.InvariantCulture) + body);
        }

        var data = Encoding.UTF8.GetBytes(length.ToString(System.Globalization.CultureInfo.InvariantCulture) + body);
        var header = new byte[512];
        WriteAscii(header, 0, 100, "pax_global_header");
        WriteOctal(header, 100, 8, 0x1A4);
        WriteOctal(header, 124, 12, data.Length);
        Array.Fill(header, (byte)' ', 148, 8);
        header[156] = (byte)TarEntryType.GlobalExtendedAttributes;
        WriteAscii(header, 257, 6, "ustar");
        WriteAscii(header, 263, 2, "00");
        WriteOctal(header, 148, 8, header.Sum(static value => value));
        output.Write(header);
        output.Write(data);
        output.Write(new byte[(512 - data.Length % 512) % 512]);
    }

    private static void WriteAscii(byte[] destination, int offset, int length, string value)
    {
        var bytes = Encoding.ASCII.GetBytes(value);
        Array.Copy(bytes, 0, destination, offset, Math.Min(bytes.Length, length));
    }

    private static void WriteOctal(byte[] destination, int offset, int length, int value)
    {
        WriteAscii(destination, offset, length - 1, Convert.ToString(value, 8)!.PadLeft(length - 2, '0'));
        destination[offset + length - 1] = (byte)' ';
    }
}

public sealed class WindowsFactAttribute : FactAttribute
{
    public WindowsFactAttribute()
    {
        if (!OperatingSystem.IsWindows())
        {
            Skip = "Requires Windows junction semantics; cross-platform root-symlink coverage runs separately.";
        }
    }
}
