using System.Text;
using OpenCodeAvalonia.SidecarEnsure;
using Xunit;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class SidecarEnsureWindowsBunWorkspaceTests : IDisposable
{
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
        Assert.Contains("Bun install/build failed after refreshing reused Windows-local Bun build workspace", message, StringComparison.Ordinal);
        Assert.Contains("The refresh was attempted once", message, StringComparison.Ordinal);
        Assert.Contains("vite", message, StringComparison.OrdinalIgnoreCase);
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
        Assert.DoesNotContain("after refreshing reused Windows-local Bun build workspace", error.ToString(), StringComparison.Ordinal);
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

    private static string GetOnlyBuildRoot(string tempRoot)
    {
        var ocaRoot = Path.Combine(tempRoot, "oca-b");
        var workspaceRoot = Assert.Single(Directory.GetDirectories(ocaRoot));
        return Path.Combine(workspaceRoot, "s");
    }

    private static void InstallProgramTestHooks(RecordingSidecarEnsureProcessRunner fakeRunner, string tempRoot)
    {
        Program.ProcessRunnerForTesting = fakeRunner.RunAsync;
        Program.CurrentRuntimeIdentifierForTesting = () => "win-x64";
        Program.IsWindowsHostForTesting = () => true;
        Program.TempPathForTesting = () => tempRoot;
    }

    private static void ResetProgramTestHooks()
    {
        Program.ProcessRunnerForTesting = null;
        Program.CurrentRuntimeIdentifierForTesting = null;
        Program.IsWindowsHostForTesting = null;
        Program.TempPathForTesting = null;
    }

    private static void DeleteDirectoryIfExists(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }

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
        private FakeSidecarEnsureRepo(string root)
        {
            Root = root;
        }

        public string Root { get; }

        public string UpstreamRoot => Path.Combine(Root, "upstream", "opencode");

        public static FakeSidecarEnsureRepo Create(string parent)
        {
            var repo = new FakeSidecarEnsureRepo(Path.Combine(parent, "repo"));
            Directory.CreateDirectory(repo.Root);
            File.WriteAllText(Path.Combine(repo.Root, "OpenCodeAvalonia.sln"), string.Empty);
            WriteText(Path.Combine(repo.Root, "tools", "OpenCodeAvalonia.SidecarEnsure", "Program.cs"), "sidecar ensure source");
            WriteText(Path.Combine(repo.Root, "tools", "OpenCodeAvalonia.SidecarEnsure", "OpenCodeAvalonia.SidecarEnsure.csproj"), "<Project />");
            WriteText(Path.Combine(repo.UpstreamRoot, "package.json"), "{\"packageManager\":\"bun@1.2.3\"}");
            WriteText(Path.Combine(repo.UpstreamRoot, "bun.lock"), "lock");
            WriteText(Path.Combine(repo.UpstreamRoot, "packages", "opencode", "package.json"), "{\"version\":\"1.16.2\",\"scripts\":{\"build\":\"bun run script/build.ts\"}}");
            WriteText(Path.Combine(repo.UpstreamRoot, "packages", "opencode", "script", "build.ts"), "Bun.spawnSync([\"bun\",\"--version\"]);");
            return repo;
        }

        public void Dispose()
        {
        }

        private static void WriteText(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text, Encoding.UTF8);
        }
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

        private int buildFailuresRemaining;

        private bool buildFailureCounterInitialized;

        public Task<ProcessResult> RunAsync(ProcessRequest request)
        {
            if (!buildFailureCounterInitialized)
            {
                buildFailuresRemaining = BuildFailuresBeforeSuccess;
                buildFailureCounterInitialized = true;
            }

            if (Path.GetFileNameWithoutExtension(request.FilePath).Equals("git", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(HandleGit(request));
            }

            if (request.Arguments.SequenceEqual(["--version"], StringComparer.Ordinal))
            {
                return Task.FromResult(Success(OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion + "\n"));
            }

            if (Path.GetFileNameWithoutExtension(request.FilePath).Equals("bun", StringComparison.OrdinalIgnoreCase)
                && request.Arguments.Contains("install", StringComparer.Ordinal))
            {
                InstallCommandCount++;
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

            return Success(string.Empty);
        }

        private static ProcessResult Success(string output)
        {
            return new ProcessResult(0, output, string.Empty);
        }
    }
}
