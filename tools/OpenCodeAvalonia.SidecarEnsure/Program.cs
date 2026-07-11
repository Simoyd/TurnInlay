using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenCodeAvalonia.SidecarEnsure;

internal static class Program
{
    private const string DefaultDevVersion = "1.16.2-avalonia.dev";
    private const string CustomReleaseVersion = "1.16.2-avalonia.20260608.1";
    private const string CustomReleaseRepository = "Simoyd/opencode";
    private const string ExpectedForkSourceCommit = "1057d1e051942c572d5c329af5eeb1aa1a86ba02";
    private const string StampFileName = "opencode-dev-sidecar.stamp.json";
    private const string ManagedWslPackageManifestFileName = "opencode-wsl-sidecar.manifest.json";
    private const string ManagedWslRuntimeIdentifier = "linux-x64";
    private const int StampSchemaVersion = 1;
    private const int CapturedProcessOutputLimit = 64 * 1024;
    private const int EnsureLockTimeoutSeconds = 300;
    private const int MaxManagedWslArchiveEntryCount = 32;
    private const long MaxManagedWslArchiveUncompressedBytes = 512L * 1024L * 1024L;
    private const string WindowsBuildWorkspaceExcludedNamesVersion = "2";
    private const int ToolProbeTimeoutSeconds = 30;
    private const int WslSourceExportTimeoutSeconds = 180;
    private const int WslBuildTimeoutSeconds = 1200;
    private const int WslValidationTimeoutSeconds = 60;
    private const int ManagedWslBuildTransientRetryCount = 2;

    private static readonly HashSet<string> WindowsBuildWorkspaceExcludedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git",
        "node_modules",
        "dist",
        ".turbo",
        ".sst",
        ".artifacts",
    };

    private static readonly JsonSerializerOptions CompactJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    internal static Func<ProcessRequest, Task<ProcessResult>>? ProcessRunnerForTesting { get; set; }

    internal static Func<string>? CurrentRuntimeIdentifierForTesting { get; set; }

    internal static Func<bool>? IsWindowsHostForTesting { get; set; }

    internal static Func<string>? TempPathForTesting { get; set; }

    internal static Func<string?>? WindowsRootForTesting { get; set; }

    internal static Func<string, bool>? WslExecutableExistsForTesting { get; set; }

    public static async Task<int> Main(string[] args)
    {
        try
        {
            var options = CommandLineOptions.Parse(args);
            if (options.ShowHelp)
            {
                PrintUsage();
                return 0;
            }

            await EnsureAsync(options).ConfigureAwait(false);
            return 0;
        }
        catch (ToolFailureException exception)
        {
            Console.Error.WriteLine($"[OpenCode dev sidecar] {exception.Message}");
            return 1;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"[OpenCode dev sidecar] {exception.Message}");
            return 1;
        }
    }

    private static async Task EnsureAsync(CommandLineOptions options)
    {
        var targetDirectory = Path.GetFullPath(options.TargetDir.Trim().Trim('"'));
        var repoRoot = ResolveRepoRoot(options.RepoRoot);
        var git = ResolveGitTool(repoRoot);

        var actualRepoRoot = await InvokeGitTextAsync(
            git,
            ["rev-parse", "--show-toplevel"],
            repoRoot,
            "Unable to verify the OpenCodeAvalonia repository root.").ConfigureAwait(false);
        var expectedGitRepoRoot = GetGitWorkingDirectory(git, repoRoot);
        if (!GitPathsEquivalent(git, actualRepoRoot, expectedGitRepoRoot))
        {
            Fail($"Tool resolved repo root '{expectedGitRepoRoot}', but git reported '{actualRepoRoot}'.");
        }

        using var ensureLock = AcquireEnsureLock(repoRoot);

        var upstreamRoot = Path.Combine(repoRoot, "upstream", "opencode");
        var devVersion = ResolveDevVersion(options.DevVersion);

        if (options.ManagedWslPackageOnly)
        {
            await EnsureManagedWslPackageAsync(options, repoRoot, git, upstreamRoot, devVersion, targetDirectory).ConfigureAwait(false);
            return;
        }

        var rid = GetCurrentRid();
        var layout = GetSidecarLayout(rid);
        var cacheRoot = Path.Combine(repoRoot, "artifacts", "opencode-sidecars", "dev", devVersion, rid);
        var cacheNativeDirectory = Path.Combine(cacheRoot, "runtimes", rid, "native");
        var cacheExecutable = Path.Combine(cacheNativeDirectory, layout.ExecutableName);
        var stampPath = Path.Combine(cacheRoot, StampFileName);
        var appLocalExecutable = Path.Combine(targetDirectory, "runtimes", rid, "native", layout.ExecutableName);
        var appLocalStampPath = GetAppLocalStampPath(appLocalExecutable);

        if (!options.Force)
        {
            var cheapIdentity = await TryCreateCheapExpectedIdentityAsync(
                git,
                repoRoot,
                upstreamRoot,
                rid,
                layout,
                devVersion,
                options.Configuration).ConfigureAwait(false);
            if (cheapIdentity is not null)
            {
                if (IsAppLocalStampCurrent(appLocalStampPath, appLocalExecutable, cheapIdentity))
                {
                    WriteStep($"App-local sidecar is current for {rid}: {appLocalExecutable}");
                    await EnsureManagedWslPackageIfRequestedAsync(options, repoRoot, git, upstreamRoot, devVersion, targetDirectory).ConfigureAwait(false);
                    return;
                }

                if (IsCacheStampCurrent(stampPath, cacheExecutable, cheapIdentity))
                {
                    WriteStep($"Cached sidecar is current for {rid} at {cacheExecutable}");
                    CopySidecarToAppLocal(cacheExecutable, appLocalExecutable, stampPath);
                    await EnsureManagedWslPackageIfRequestedAsync(options, repoRoot, git, upstreamRoot, devVersion, targetDirectory).ConfigureAwait(false);
                    return;
                }
            }
            else
            {
                WriteStep("Fast sidecar identity check could not read all expected inputs; falling back to strict ensure.");
            }
        }
        else
        {
            WriteStep("--force specified; skipping app-local/cache fast paths.");
        }

        WriteStep("Ensuring upstream/opencode submodule is initialized at the parent-recorded gitlink.");
        await InvokeGitAsync(
            git,
            ["submodule", "update", "--init", "--", "upstream/opencode"],
            repoRoot,
            failureMessage: "Unable to initialize or update upstream/opencode.").ConfigureAwait(false);

        if (!File.Exists(Path.Combine(upstreamRoot, "package.json"))
            || !File.Exists(Path.Combine(upstreamRoot, "bun.lock")))
        {
            Fail("The upstream/opencode checkout is missing package.json or bun.lock after submodule initialization.");
        }

        var trackedChanges = await InvokeGitTextAsync(
            git,
            ["status", "--porcelain", "--untracked-files=no"],
            upstreamRoot,
            "Unable to inspect upstream/opencode status.").ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(trackedChanges))
        {
            Fail("upstream/opencode has tracked local changes. Commit/revert them or use the explicit dev-source launch path before building a repo-recorded dev sidecar.");
        }

        var parentGitlink = await InvokeGitTextAsync(
            git,
            ["rev-parse", "HEAD:upstream/opencode"],
            repoRoot,
            "Unable to read the parent-recorded upstream/opencode gitlink.").ConfigureAwait(false);
        var upstreamCommit = await InvokeGitTextAsync(
            git,
            ["rev-parse", "HEAD"],
            upstreamRoot,
            "Unable to read upstream/opencode HEAD.").ConfigureAwait(false);
        if (!string.Equals(parentGitlink, upstreamCommit, StringComparison.Ordinal))
        {
            Fail($"upstream/opencode HEAD '{upstreamCommit}' does not match parent gitlink '{parentGitlink}'. Run git submodule update --init upstream/opencode.");
        }

        var identity = CreateSidecarIdentity(
            repoRoot,
            upstreamRoot,
            rid,
            layout,
            devVersion,
            options.Configuration,
            parentGitlink,
            upstreamCommit);

        if (!options.Force && IsAppLocalStampCurrent(appLocalStampPath, appLocalExecutable, identity))
        {
            WriteStep($"App-local sidecar is current for {rid}: {appLocalExecutable}");
            await EnsureManagedWslPackageIfRequestedAsync(options, repoRoot, git, upstreamRoot, devVersion, targetDirectory).ConfigureAwait(false);
            return;
        }

        if (!options.Force && IsCacheStampCurrent(stampPath, cacheExecutable, identity))
        {
            WriteStep($"Cached sidecar is current for {rid} at {cacheExecutable}");
            CopySidecarToAppLocal(cacheExecutable, appLocalExecutable, stampPath);
            await EnsureManagedWslPackageIfRequestedAsync(options, repoRoot, git, upstreamRoot, devVersion, targetDirectory).ConfigureAwait(false);
            return;
        }

        var bunWorkspace = await CopyUpstreamForWindowsBunBuildAsync(upstreamRoot, identity.Identity, identity.IdentityHash, options.Force, git).ConfigureAwait(false);
        var bunBuildRoot = bunWorkspace.BuildRoot;
        var bunPackageRoot = Path.Combine(bunBuildRoot, "packages", "opencode");
        var bunPath = ResolveCommandPath("bun");
        var bunVersion = await InvokeToolTextAsync(bunPath, ["--version"], repoRoot, "Unable to run bun --version.").ConfigureAwait(false);
        WriteStep($"Building dev sidecar for {rid} from upstream commit {upstreamCommit} with Bun {bunVersion}.");

        try
        {
            await RunCurrentRidBunBuildAsync(bunPath, bunBuildRoot, bunPackageRoot, devVersion).ConfigureAwait(false);
        }
        catch (ToolFailureException failure) when (bunWorkspace.WasReusedWindowsLocalWorkspace)
        {
            WriteStep($"Reused Windows-local Bun build workspace may be stale or corrupt after Bun install/build failed; refreshing once and retrying: {bunBuildRoot}");
            var firstFailureMessage = failure.Message;
            bunWorkspace = await RefreshWindowsBunBuildWorkspaceAsync(
                upstreamRoot,
                identity.Identity,
                identity.IdentityHash,
                git,
                "after a reused workspace install/build failure").ConfigureAwait(false);
            bunBuildRoot = bunWorkspace.BuildRoot;
            bunPackageRoot = Path.Combine(bunBuildRoot, "packages", "opencode");

            try
            {
                await RunCurrentRidBunBuildAsync(bunPath, bunBuildRoot, bunPackageRoot, devVersion).ConfigureAwait(false);
            }
            catch (ToolFailureException retryFailure)
            {
                throw new ToolFailureException(
                    $"Bun install/build failed after refreshing reused Windows-local Bun build workspace '{bunBuildRoot}'. The refresh was attempted once. First failure: {firstFailureMessage} Retry failure: {retryFailure.Message}",
                    retryFailure);
            }
        }

        var builtExecutable = Path.Combine(bunPackageRoot, "dist", layout.DistName, "bin", layout.ExecutableName);
        if (!File.Exists(builtExecutable))
        {
            Fail($"The OpenCode build completed but did not produce the exact expected current-RID custom sidecar executable '{builtExecutable}'. Official or wrong-RID sidecars are not accepted as fallbacks.");
        }

        EnsureExecutablePermission(builtExecutable);
        var builtVersion = await InvokeToolTextAsync(builtExecutable, ["--version"], repoRoot, "Unable to run the built custom sidecar for version validation.").ConfigureAwait(false);
        if (!string.Equals(builtVersion, devVersion, StringComparison.Ordinal))
        {
            Fail($"The built sidecar reported version '{builtVersion}', but the custom sidecar workflow requires '{devVersion}'.");
        }

        Directory.CreateDirectory(cacheNativeDirectory);
        File.Copy(builtExecutable, cacheExecutable, overwrite: true);
        EnsureExecutablePermission(cacheExecutable);
        var cacheHash = GetFileSha256(cacheExecutable);
        var cacheStamp = new CacheSidecarStamp(
            SchemaVersion: StampSchemaVersion,
            GeneratedAtUtc: DateTimeOffset.UtcNow.ToString("O"),
            IdentityHash: identity.IdentityHash,
            Identity: identity.Identity,
            Tools: new ToolStamp(GitPath: git.DisplayPath, BunPath: bunPath, BunVersion: bunVersion),
            Cache: new CacheStamp(Root: cacheRoot, ExecutablePath: cacheExecutable, ExecutableSha256: cacheHash, Version: builtVersion));

        Directory.CreateDirectory(cacheRoot);
        File.WriteAllText(stampPath, JsonSerializer.Serialize(cacheStamp, CompactJsonOptions), Encoding.UTF8);
        WriteStep($"Wrote dev sidecar stamp: {stampPath}");
        CopySidecarToAppLocal(cacheExecutable, appLocalExecutable, stampPath);
        await EnsureManagedWslPackageIfRequestedAsync(options, repoRoot, git, upstreamRoot, devVersion, targetDirectory).ConfigureAwait(false);
    }

    private static Task EnsureManagedWslPackageIfRequestedAsync(
        CommandLineOptions options,
        string repoRoot,
        GitTool git,
        string upstreamRoot,
        string devVersion,
        string targetDirectory)
    {
        return options.IncludeManagedWslPackage
            ? EnsureManagedWslPackageAsync(options, repoRoot, git, upstreamRoot, devVersion, targetDirectory)
            : Task.CompletedTask;
    }

    private static async Task EnsureManagedWslPackageAsync(
        CommandLineOptions options,
        string repoRoot,
        GitTool git,
        string upstreamRoot,
        string devVersion,
        string targetDirectory)
    {
        ValidateManagedWslPackageVersion(devVersion);

        var layout = GetSidecarLayout(ManagedWslRuntimeIdentifier);
        var parentGitlink = await InvokeGitTextAsync(
            git,
            ["rev-parse", "HEAD:upstream/opencode"],
            repoRoot,
            "Unable to read the parent-recorded upstream/opencode gitlink for managed WSL package manifest production.").ConfigureAwait(false);
        if (!string.Equals(parentGitlink, ExpectedForkSourceCommit, StringComparison.Ordinal))
        {
            Fail($"The parent-recorded upstream/opencode gitlink '{parentGitlink}' does not match the repo-selected fork source commit '{ExpectedForkSourceCommit}'. Refusing to package a managed WSL sidecar with mismatched provenance.");
        }

        var packageSource = await ResolveManagedWslPackageSourceAsync(options, repoRoot, git, upstreamRoot, devVersion, layout, parentGitlink).ConfigureAwait(false);
        var packageDirectory = Path.Combine(targetDirectory, "runtimes", ManagedWslRuntimeIdentifier, "native");
        var archivePath = Path.Combine(packageDirectory, layout.AssetName);
        var manifestPath = Path.Combine(packageDirectory, ManagedWslPackageManifestFileName);

        if (!options.Force && IsManagedWslAppOutputPackageCurrent(manifestPath, archivePath, packageSource, layout, devVersion, parentGitlink))
        {
            WriteStep($"Managed Ubuntu WSL {ManagedWslRuntimeIdentifier} package is current: {archivePath}");
            return;
        }

        Directory.CreateDirectory(packageDirectory);

        var executableSha256 = PackageManagedWslArchive(packageSource, archivePath, layout);
        var archiveSha256 = GetFileSha256(archivePath);
        WriteManagedWslPackageManifest(manifestPath, layout, devVersion, parentGitlink, archiveSha256, executableSha256);
        WriteStep($"Packaged managed Ubuntu WSL {ManagedWslRuntimeIdentifier} sidecar: {archivePath}");
        WriteStep($"Wrote managed Ubuntu WSL sidecar manifest: {manifestPath}");
    }

    private static void ValidateManagedWslPackageVersion(string version)
    {
        if (string.Equals(version, DefaultDevVersion, StringComparison.Ordinal)
            || string.Equals(version, CustomReleaseVersion, StringComparison.Ordinal))
        {
            return;
        }

        Fail($"Managed WSL sidecar package version '{version}' is not one of the repo-selected custom sidecar versions '{CustomReleaseVersion}' or '{DefaultDevVersion}'.");
    }

    private static async Task<string> ResolveManagedWslPackageSourceAsync(
        CommandLineOptions options,
        string repoRoot,
        GitTool git,
        string upstreamRoot,
        string devVersion,
        SidecarLayout layout,
        string parentGitlink)
    {
        if (!string.IsNullOrWhiteSpace(options.ManagedWslPackageSource))
        {
            return ResolveExplicitManagedWslPackageSource(options.ManagedWslPackageSource);
        }

        return await EnsureDefaultManagedWslPackageSourceAsync(options, repoRoot, git, upstreamRoot, devVersion, layout, parentGitlink).ConfigureAwait(false);
    }

    private static string ResolveExplicitManagedWslPackageSource(string explicitSource)
    {
        var source = explicitSource.Trim().Trim('"');
        source = Path.GetFullPath(source);
        if (!File.Exists(source))
        {
            Fail($"Managed WSL {ManagedWslRuntimeIdentifier} sidecar source was not found at '{source}'. Provide --managed-wsl-package-source pointing at the repo-selected Linux executable, or omit the option so the Windows launcher can auto-build the repo-selected Linux sidecar from WSL build tools.");
        }

        if (IsTarGzipPath(source))
        {
            Fail($"Managed WSL {ManagedWslRuntimeIdentifier} archive package sources are not accepted by this packaging slice. Provide --managed-wsl-package-source pointing at the raw repo-selected Linux opencode executable so the tool can repack a runtime-compatible archive.");
        }

        return source;
    }

    private static async Task<string> EnsureDefaultManagedWslPackageSourceAsync(
        CommandLineOptions options,
        string repoRoot,
        GitTool git,
        string upstreamRoot,
        string devVersion,
        SidecarLayout layout,
        string parentGitlink)
    {
        var cacheRoot = Path.Combine(repoRoot, "artifacts", "opencode-sidecars", "dev", devVersion, ManagedWslRuntimeIdentifier);
        var cacheNativeDirectory = Path.Combine(cacheRoot, "runtimes", ManagedWslRuntimeIdentifier, "native");
        var cacheExecutable = Path.Combine(cacheNativeDirectory, layout.ExecutableName);
        var stampPath = Path.Combine(cacheRoot, StampFileName);

        if (!options.Force)
        {
            var cheapIdentity = TryCreateManagedWslDefaultCacheFastPathIdentity(
                repoRoot,
                upstreamRoot,
                layout,
                devVersion,
                options.Configuration,
                parentGitlink);
            if (cheapIdentity is not null && IsCacheStampCurrent(stampPath, cacheExecutable, cheapIdentity))
            {
                WriteStep($"Stamped managed WSL sidecar cache is current for {ManagedWslRuntimeIdentifier}: {cacheExecutable}");
                return cacheExecutable;
            }

            if (cheapIdentity is null)
            {
                WriteStep("Fast managed WSL package source identity check could not produce current identity proof; falling back to strict source validation.");
            }
        }
        else if (options.Force)
        {
            WriteStep("--force specified; skipping managed WSL default cache fast path.");
        }

        WriteStep("Ensuring upstream/opencode submodule is initialized at the parent-recorded gitlink for managed WSL package source validation.");
        await EnsureUpstreamCheckoutMatchesParentGitlinkAsync(git, repoRoot, upstreamRoot, parentGitlink).ConfigureAwait(false);

        var identity = CreateSidecarIdentity(
            repoRoot,
            upstreamRoot,
            ManagedWslRuntimeIdentifier,
            layout,
            devVersion,
            options.Configuration,
            parentGitlink,
            parentGitlink);

        if (!options.Force && IsCacheStampCurrent(stampPath, cacheExecutable, identity))
        {
            WriteStep($"Stamped managed WSL sidecar cache is current for {ManagedWslRuntimeIdentifier}: {cacheExecutable}");
            return cacheExecutable;
        }

        if (!IsWindowsHost())
        {
            Fail($"Managed WSL {ManagedWslRuntimeIdentifier} default sidecar cache is missing or stale at '{cacheExecutable}', and automatic WSL Linux sidecar builds are available only from the Windows launcher host. Run run-windows.cmd/debug-windows.cmd on Windows with WSL build tools installed, or provide --managed-wsl-package-source for source tests.");
        }

        await BuildDefaultManagedWslPackageSourceAsync(options, repoRoot, git, upstreamRoot, layout, identity, cacheRoot, cacheNativeDirectory, cacheExecutable, stampPath).ConfigureAwait(false);
        if (!IsCacheStampCurrent(stampPath, cacheExecutable, identity))
        {
            Fail($"The managed WSL {ManagedWslRuntimeIdentifier} auto-build completed, but the default cache stamp or executable hash is not current at '{cacheExecutable}'.");
        }

        return cacheExecutable;
    }

    private static async Task EnsureUpstreamCheckoutMatchesParentGitlinkAsync(GitTool git, string repoRoot, string upstreamRoot, string parentGitlink)
    {
        await InvokeGitAsync(
            git,
            ["submodule", "update", "--init", "--", "upstream/opencode"],
            repoRoot,
            failureMessage: "Unable to initialize or update upstream/opencode for managed WSL sidecar auto-build.").ConfigureAwait(false);

        if (!File.Exists(Path.Combine(upstreamRoot, "package.json"))
            || !File.Exists(Path.Combine(upstreamRoot, "bun.lock")))
        {
            Fail("The upstream/opencode checkout is missing package.json or bun.lock after submodule initialization.");
        }

        var trackedChanges = await InvokeGitTextAsync(
            git,
            ["status", "--porcelain", "--untracked-files=no"],
            upstreamRoot,
            "Unable to inspect upstream/opencode status for managed WSL sidecar auto-build.").ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(trackedChanges))
        {
            Fail("upstream/opencode has tracked local changes. Commit/revert them before auto-building the repo-recorded managed WSL sidecar; unrecorded source is not packaged.");
        }

        var upstreamCommit = await InvokeGitTextAsync(
            git,
            ["rev-parse", "HEAD"],
            upstreamRoot,
            "Unable to read upstream/opencode HEAD for managed WSL sidecar auto-build.").ConfigureAwait(false);
        if (!string.Equals(parentGitlink, upstreamCommit, StringComparison.Ordinal))
        {
            Fail($"upstream/opencode HEAD '{upstreamCommit}' does not match parent gitlink '{parentGitlink}'. Run git submodule update --init upstream/opencode.");
        }
    }

    private static SidecarIdentityState? TryCreateManagedWslDefaultCacheFastPathIdentity(
        string repoRoot,
        string upstreamRoot,
        SidecarLayout layout,
        string devVersion,
        string configuration,
        string parentGitlink)
    {
        if (!HasRequiredIdentityInputs(repoRoot, upstreamRoot))
        {
            return null;
        }

        try
        {
            return CreateSidecarIdentity(
                repoRoot,
                upstreamRoot,
                ManagedWslRuntimeIdentifier,
                layout,
                devVersion,
                configuration,
                parentGitlink,
                parentGitlink);
        }
        catch
        {
            return null;
        }
    }

    private static async Task BuildDefaultManagedWslPackageSourceAsync(
        CommandLineOptions options,
        string repoRoot,
        GitTool git,
        string upstreamRoot,
        SidecarLayout layout,
        SidecarIdentityState identity,
        string cacheRoot,
        string cacheNativeDirectory,
        string cacheExecutable,
        string stampPath)
    {
        var wslPath = ResolveWslExecutablePath();
        var distros = await ListWslDistrosAsync(wslPath).ConfigureAwait(false);
        var selectedDistro = await SelectManagedWslBuildDistroAsync(wslPath, distros, options.ManagedWslBuildDistro, git.WslDistroName).ConfigureAwait(false);
        var cacheHome = await ResolveWslCacheHomeAsync(wslPath, selectedDistro).ConfigureAwait(false);
        var workspaceRoot = CombineLinuxPath(CombineLinuxPath(cacheHome, "opencodeavalonia"), $"dev-builds/{identity.IdentityHash[..Math.Min(16, identity.IdentityHash.Length)]}");
        var sourceRoot = CombineLinuxPath(workspaceRoot, "source");
        var packageRoot = CombineLinuxPath(sourceRoot, "packages/opencode");
        var outputRoot = CombineLinuxPath(workspaceRoot, "output");
        var builtExecutable = CombineLinuxPath(CombineLinuxPath(packageRoot, "dist"), $"{layout.DistName}/bin/{layout.ExecutableName}");

        var bunTool = await ResolveWslBunToolAsync(wslPath, selectedDistro, upstreamRoot).ConfigureAwait(false);
        var sourceArchive = await ExportTrackedUpstreamSourceArchiveAsync(repoRoot, git, upstreamRoot, identity.IdentityHash).ConfigureAwait(false);
        var linuxSourceArchive = await MapWindowsPathForWslAsync(wslPath, selectedDistro, git, sourceArchive).ConfigureAwait(false);
        await PrepareWslBuildWorkspaceAsync(wslPath, selectedDistro, workspaceRoot, sourceRoot, outputRoot, linuxSourceArchive).ConfigureAwait(false);

        WriteStep($"Building managed WSL {ManagedWslRuntimeIdentifier} sidecar in distro '{selectedDistro}' under WSL-local cache '{workspaceRoot}'.");
        await InvokeWslAsync(
            wslPath,
            selectedDistro,
            ["--cd", sourceRoot, "--exec", bunTool.Path, "install", "--frozen-lockfile", "--ignore-scripts"],
            TimeSpan.FromSeconds(WslBuildTimeoutSeconds),
            "Bun dependency install failed inside the managed WSL build workspace.").ConfigureAwait(false);
        await InvokeManagedWslBuildWithTransientRetryAsync(
            wslPath,
            selectedDistro,
            ["--cd", packageRoot, "--exec", "/bin/sh", "-lc", "set -eu; bun_dir=${2%/*}; if [ -z \"$bun_dir\" ]; then bun_dir=/; elif [ \"$bun_dir\" = \"$2\" ]; then bun_dir=.; fi; PATH=\"$bun_dir${PATH:+:$PATH}\"; export PATH; OPENCODE_VERSION=\"$1\" \"$2\" run build --single --baseline --skip-install", "oca-managed-wsl-build", identity.Identity.DevVersion, bunTool.Path],
            TimeSpan.FromSeconds(WslBuildTimeoutSeconds)).ConfigureAwait(false);

        var builtVersion = await InvokeWslTextAsync(
            wslPath,
            selectedDistro,
            ["--exec", builtExecutable, "--version"],
            TimeSpan.FromSeconds(WslValidationTimeoutSeconds),
            "Unable to run the built managed WSL sidecar for version validation.").ConfigureAwait(false);
        if (!string.Equals(builtVersion, identity.Identity.DevVersion, StringComparison.Ordinal))
        {
            Fail($"The managed WSL sidecar build reported version '{builtVersion}', but the custom sidecar workflow requires '{identity.Identity.DevVersion}'.");
        }

        Directory.CreateDirectory(cacheNativeDirectory);
        var linuxCacheExecutable = await MapWindowsPathForWslAsync(wslPath, selectedDistro, git, cacheExecutable).ConfigureAwait(false);
        await CopyWslBuiltExecutableToDefaultCacheAsync(wslPath, selectedDistro, builtExecutable, linuxCacheExecutable).ConfigureAwait(false);
        if (!File.Exists(cacheExecutable))
        {
            Fail($"The managed WSL sidecar build completed but did not write the expected default cache executable '{cacheExecutable}'.");
        }

        EnsureExecutablePermission(cacheExecutable);
        var cacheHash = GetFileSha256(cacheExecutable);
        var cacheStamp = new CacheSidecarStamp(
            SchemaVersion: StampSchemaVersion,
            GeneratedAtUtc: DateTimeOffset.UtcNow.ToString("O"),
            IdentityHash: identity.IdentityHash,
            Identity: identity.Identity,
            Tools: new ToolStamp(GitPath: git.DisplayPath, BunPath: bunTool.Path, BunVersion: bunTool.Version, WslExecutablePath: wslPath, WslDistro: selectedDistro),
            Cache: new CacheStamp(Root: cacheRoot, ExecutablePath: cacheExecutable, ExecutableSha256: cacheHash, Version: builtVersion));

        Directory.CreateDirectory(cacheRoot);
        File.WriteAllText(stampPath, JsonSerializer.Serialize(cacheStamp, CompactJsonOptions), Encoding.UTF8);
        WriteStep($"Wrote managed WSL dev sidecar stamp: {stampPath}");
    }

    private static async Task InvokeManagedWslBuildWithTransientRetryAsync(
        string wslPath,
        string selectedDistro,
        IReadOnlyList<string> arguments,
        TimeSpan timeout)
    {
        ToolFailureException? firstTransientFailure = null;
        for (var attempt = 0; attempt <= ManagedWslBuildTransientRetryCount; attempt++)
        {
            try
            {
                await InvokeWslAsync(
                    wslPath,
                    selectedDistro,
                    arguments,
                    timeout,
                    "OpenCode managed WSL linux-x64 sidecar build failed.").ConfigureAwait(false);
                return;
            }
            catch (ToolFailureException exception) when (IsTransientManagedWslBuildFailure(exception.Message) && attempt < ManagedWslBuildTransientRetryCount)
            {
                firstTransientFailure ??= exception;
                WriteStep($"OpenCode managed WSL sidecar build hit a transient package/network failure; retrying attempt {attempt + 2} of {ManagedWslBuildTransientRetryCount + 1}.");
            }
            catch (ToolFailureException exception) when (firstTransientFailure is not null)
            {
                throw new ToolFailureException(
                    $"OpenCode managed WSL linux-x64 sidecar build failed after retrying transient package/network failures. First failure: {firstTransientFailure.Message} Final failure: {exception.Message}",
                    exception);
            }
        }
    }

    private static bool IsTransientManagedWslBuildFailure(string message)
    {
        return (message.Contains("github.com", StringComparison.OrdinalIgnoreCase) && message.Contains("failed to resolve", StringComparison.OrdinalIgnoreCase))
            || message.Contains(" 500", StringComparison.OrdinalIgnoreCase)
            || message.Contains(" 502", StringComparison.OrdinalIgnoreCase)
            || message.Contains(" 503", StringComparison.OrdinalIgnoreCase)
            || message.Contains(" 504", StringComparison.OrdinalIgnoreCase)
            || message.Contains("ETIMEDOUT", StringComparison.OrdinalIgnoreCase)
            || message.Contains("ECONNRESET", StringComparison.OrdinalIgnoreCase)
            || message.Contains("network", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<IReadOnlyList<WslDistroInfo>> ListWslDistrosAsync(string wslPath)
    {
        var output = await InvokeWslHostTextAsync(
            wslPath,
            ["--list", "--verbose"],
            TimeSpan.FromSeconds(ToolProbeTimeoutSeconds),
            "Unable to list WSL distros for managed WSL sidecar auto-build.").ConfigureAwait(false);
        var distros = ParseWslDistroList(output);
        if (distros.Count == 0)
        {
            Fail("No installed WSL distros were reported by wsl.exe. Managed WSL sidecar auto-build requires an existing Ubuntu WSL 2 distro with a non-root default user.");
        }

        return distros;
    }

    internal static IReadOnlyList<WslDistroInfo> ParseWslDistroList(string output)
    {
        var distros = new List<WslDistroInfo>();
        foreach (var rawLine in output.Replace("\0", string.Empty, StringComparison.Ordinal).Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith("NAME", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var isDefault = false;
            if (line[0] == '*')
            {
                isDefault = true;
                line = line[1..].TrimStart();
            }

            var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3 || !int.TryParse(parts[^1], out var version))
            {
                continue;
            }

            distros.Add(new WslDistroInfo(parts[0], isDefault, version));
        }

        return distros;
    }

    internal static async Task<string> SelectManagedWslBuildDistroAsync(string wslPath, IReadOnlyList<WslDistroInfo> distros, string? explicitDistro, string? checkoutDistro)
    {
        if (!string.IsNullOrWhiteSpace(explicitDistro))
        {
            var normalized = await ValidateManagedWslBuildDistroAsync(wslPath, explicitDistro.Trim(), distros, requireInstalled: true).ConfigureAwait(false);
            WriteStep($"Using explicit managed WSL build distro: {normalized}");
            return normalized;
        }

        if (!string.IsNullOrWhiteSpace(checkoutDistro))
        {
            var normalizedCheckoutDistro = checkoutDistro.Trim();
            try
            {
                var validCheckoutDistro = await ValidateManagedWslBuildDistroAsync(wslPath, normalizedCheckoutDistro, distros, requireInstalled: false).ConfigureAwait(false);
                WriteStep($"Using WSL checkout distro for managed WSL build: {validCheckoutDistro}");
                return validCheckoutDistro;
            }
            catch (ToolFailureException exception)
            {
                Fail($"WSL checkout distro '{normalizedCheckoutDistro}' cannot be used for managed WSL sidecar auto-build. {exception.Message}");
            }
        }

        var defaultDistro = distros.SingleOrDefault(static distro => distro.IsDefault);
        if (defaultDistro is not null
            && await TryValidateManagedWslBuildDistroAsync(wslPath, defaultDistro.Name, distros).ConfigureAwait(false) is { } validDefaultDistro)
        {
            WriteStep($"Using default Ubuntu WSL distro for managed WSL build: {validDefaultDistro}");
            return validDefaultDistro;
        }

        var installedUbuntu = new List<string>();
        foreach (var distro in distros.Where(static distro => IsUbuntuDistroName(distro.Name) && distro.Version == 2))
        {
            if (await TryValidateManagedWslBuildDistroAsync(wslPath, distro.Name, distros).ConfigureAwait(false) is { } validDistro)
            {
                installedUbuntu.Add(validDistro);
            }
        }

        if (installedUbuntu.Count == 1)
        {
            WriteStep($"Using sole installed Ubuntu WSL 2 distro for managed WSL build: {installedUbuntu[0]}");
            return installedUbuntu[0];
        }

        Fail("Unable to select a managed WSL build distro. Provide --managed-wsl-build-distro <UbuntuName>, or configure one existing Ubuntu WSL 2 distro with a non-root default user. Debian/non-Ubuntu, WSL 1, root-default, and ambiguous multiple-Ubuntu selections are rejected.");
        return string.Empty;
    }

    private static async Task<string?> TryValidateManagedWslBuildDistroAsync(string wslPath, string distroName, IReadOnlyList<WslDistroInfo> distros)
    {
        try
        {
            return await ValidateManagedWslBuildDistroAsync(wslPath, distroName, distros, requireInstalled: false).ConfigureAwait(false);
        }
        catch
        {
            return null;
        }
    }

    private static async Task<string> ValidateManagedWslBuildDistroAsync(string wslPath, string distroName, IReadOnlyList<WslDistroInfo> distros, bool requireInstalled)
    {
        var distro = distros.FirstOrDefault(candidate => string.Equals(candidate.Name, distroName, StringComparison.Ordinal));
        if (distro is null)
        {
            if (requireInstalled)
            {
                Fail($"Managed WSL build distro '{distroName}' is not installed. Install/configure an Ubuntu WSL 2 distro or choose another --managed-wsl-build-distro value.");
            }

            throw new ToolFailureException($"Managed WSL build distro '{distroName}' is not installed.");
        }

        if (!IsUbuntuDistroName(distro.Name))
        {
            throw new ToolFailureException($"Managed WSL build distro '{distro.Name}' is not supported. This slice accepts only Ubuntu or Ubuntu-* distro names.");
        }

        if (distro.Version != 2)
        {
            throw new ToolFailureException($"Managed WSL build distro '{distro.Name}' is WSL {distro.Version}; WSL 2 is required.");
        }

        var osReleaseId = await InvokeWslTextAsync(
            wslPath,
            distro.Name,
            ["--exec", "/bin/sh", "-lc", "set -eu; [ -r /etc/os-release ] || { printf '%s\\n' '__OCA_OS_RELEASE_MISSING__'; exit 2; }; . /etc/os-release; printf '%s' \"${ID:-}\""],
            TimeSpan.FromSeconds(ToolProbeTimeoutSeconds),
            $"Unable to verify Ubuntu identity for managed WSL build distro '{distro.Name}'.").ConfigureAwait(false);
        if (!string.Equals(osReleaseId.Trim(), "ubuntu", StringComparison.OrdinalIgnoreCase))
        {
            throw new ToolFailureException($"Managed WSL build distro '{distro.Name}' is named like Ubuntu but /etc/os-release reports ID '{osReleaseId.Trim()}'; Ubuntu is required.");
        }

        var userId = await InvokeWslTextAsync(
            wslPath,
            distro.Name,
            ["--exec", "id", "-u"],
            TimeSpan.FromSeconds(ToolProbeTimeoutSeconds),
            $"Unable to verify default user for managed WSL build distro '{distro.Name}'.").ConfigureAwait(false);
        if (string.Equals(userId.Trim(), "0", StringComparison.Ordinal))
        {
            throw new ToolFailureException($"Managed WSL build distro '{distro.Name}' has root as the default user. Configure a non-root default user before auto-building the Linux sidecar.");
        }

        return distro.Name;
    }

    internal static bool IsUbuntuDistroName(string distroName)
    {
        if (string.Equals(distroName, "Ubuntu", StringComparison.Ordinal))
        {
            return true;
        }

        if (!distroName.StartsWith("Ubuntu-", StringComparison.Ordinal) || distroName.Length == "Ubuntu-".Length)
        {
            return false;
        }

        for (var index = "Ubuntu-".Length; index < distroName.Length; index++)
        {
            var character = distroName[index];
            if (!((character >= 'A' && character <= 'Z')
                  || (character >= 'a' && character <= 'z')
                  || (character >= '0' && character <= '9')
                  || character == '.'
                  || character == '_'
                  || character == '-'))
            {
                return false;
            }
        }

        return true;
    }

    private static async Task<string> ResolveWslCacheHomeAsync(string wslPath, string distro)
    {
        var cacheHome = await InvokeWslTextAsync(
            wslPath,
            distro,
            ["--exec", "/bin/sh", "-lc", "printf '%s' \"${XDG_CACHE_HOME:-$HOME/.cache}\""],
            TimeSpan.FromSeconds(ToolProbeTimeoutSeconds),
            $"Unable to resolve WSL-local cache home in distro '{distro}'.").ConfigureAwait(false);
        cacheHome = cacheHome.Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(cacheHome)
            || !cacheHome.StartsWith("/", StringComparison.Ordinal)
            || cacheHome.StartsWith("/mnt/", StringComparison.Ordinal)
            || string.Equals(cacheHome, "/mnt", StringComparison.Ordinal))
        {
            Fail($"Managed WSL sidecar auto-build requires a WSL-local cache directory, but distro '{distro}' reported XDG cache home '{cacheHome}'. Do not build in /mnt/<drive>, source checkouts, system locations, or shell profiles.");
        }

        return cacheHome;
    }

    private static async Task<WslBunTool> ResolveWslBunToolAsync(string wslPath, string distro, string upstreamRoot)
    {
        var expectedBunVersion = TryReadExpectedBunVersion(upstreamRoot);
        var script = "set -eu; resolve_bun() { if command -v bun >/dev/null 2>&1; then command -v bun; return 0; fi; if [ -n \"${BUN_INSTALL:-}\" ] && [ -x \"${BUN_INSTALL}/bin/bun\" ]; then printf '%s\\n' \"${BUN_INSTALL}/bin/bun\"; return 0; fi; if [ -x \"${HOME}/.bun/bin/bun\" ]; then printf '%s\\n' \"${HOME}/.bun/bin/bun\"; return 0; fi; for candidate in /usr/local/bin/bun /usr/bin/bun; do if [ -x \"$candidate\" ]; then printf '%s\\n' \"$candidate\"; return 0; fi; done; printf '%s\\n' 'missing required WSL-side build tool: bun'; return 127; }; bun_path=$(resolve_bun); printf '%s\\n' \"$bun_path\"; \"$bun_path\" --version";
        var output = await InvokeWslTextAsync(
            wslPath,
            distro,
            ["--exec", "/bin/sh", "-lc", script],
            TimeSpan.FromSeconds(ToolProbeTimeoutSeconds),
            $"Managed WSL sidecar auto-build requires Bun inside Ubuntu distro '{distro}'. Install the repo-selected WSL-side build tools there; this tool does not download/bootstrap Bun.").ConfigureAwait(false);
        var lines = output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var bunPath = lines.FirstOrDefault() ?? string.Empty;
        var actualBunVersion = lines.LastOrDefault() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(bunPath) || !bunPath.StartsWith("/", StringComparison.Ordinal))
        {
            Fail($"Managed WSL sidecar auto-build resolved an invalid Bun path '{bunPath}' in distro '{distro}'. Install Bun in PATH, $BUN_INSTALL/bin/bun, ~/.bun/bin/bun, /usr/local/bin/bun, or /usr/bin/bun.");
        }

        if (!string.IsNullOrWhiteSpace(expectedBunVersion)
            && !string.Equals(actualBunVersion, expectedBunVersion, StringComparison.Ordinal))
        {
            Fail($"Managed WSL sidecar auto-build found Bun {actualBunVersion} in distro '{distro}', but upstream packageManager requests Bun {expectedBunVersion}. Install the matching WSL-side build toolchain; this tool does not bootstrap/download tools.");
        }

        return new WslBunTool(bunPath, actualBunVersion);
    }

    private static string? TryReadExpectedBunVersion(string upstreamRoot)
    {
        var packageJsonPath = Path.Combine(upstreamRoot, "package.json");
        if (!File.Exists(packageJsonPath))
        {
            return null;
        }

        using var document = JsonDocument.Parse(File.ReadAllText(packageJsonPath));
        if (!document.RootElement.TryGetProperty("packageManager", out var packageManager)
            || packageManager.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var value = packageManager.GetString() ?? string.Empty;
        const string prefix = "bun@";
        return value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? value[prefix.Length..].Trim() : null;
    }

    private static async Task<string> ExportTrackedUpstreamSourceArchiveAsync(string repoRoot, GitTool git, string upstreamRoot, string identityHash)
    {
        var archiveDirectory = Path.Combine(repoRoot, "artifacts", "opencode-sidecars", "dev", "source-archives");
        Directory.CreateDirectory(archiveDirectory);
        var archivePath = Path.Combine(archiveDirectory, $"upstream-opencode-{identityHash}.tar");
        var gitArchivePath = git.WslDistroName is null ? archivePath : GetGitWorkingDirectory(git, archivePath);

        await InvokeGitAsync(
            git,
            ["archive", "--format=tar", "--output", gitArchivePath, "HEAD"],
            upstreamRoot,
            "Unable to export tracked upstream/opencode source for managed WSL sidecar auto-build.").ConfigureAwait(false);
        if (!File.Exists(archivePath))
        {
            Fail($"Git archive did not produce the expected tracked-source export '{archivePath}'.");
        }

        return archivePath;
    }

    private static async Task<string> MapWindowsPathForWslAsync(string wslPath, string distro, GitTool git, string path)
    {
        if (git.WslDistroName is not null && string.Equals(git.WslDistroName, distro, StringComparison.Ordinal))
        {
            return GetGitWorkingDirectory(git, path);
        }

        return await InvokeWslTextAsync(
            wslPath,
            distro,
            ["--exec", "wslpath", "-u", path],
            TimeSpan.FromSeconds(ToolProbeTimeoutSeconds),
            $"Unable to map Windows path '{path}' into managed WSL build distro '{distro}'.").ConfigureAwait(false);
    }

    private static async Task PrepareWslBuildWorkspaceAsync(string wslPath, string distro, string workspaceRoot, string sourceRoot, string outputRoot, string linuxSourceArchive)
    {
        var script = string.Join("\n", new[]
        {
            "set -euo pipefail",
            "fail() { printf '%s\\n' \"$1\" >&2; exit 1; }",
            "set -f",
            "check_no_symlink_prefix() { p=$1; probe=/; old_ifs=$IFS; IFS=/; set -- $p; IFS=$old_ifs; for part do [ -n \"$part\" ] || continue; probe=${probe%/}/$part; [ ! -L \"$probe\" ] || fail \"Managed WSL sidecar build path component is a symlink: $probe\"; done; }",
            "materialize_archive_symlinks() { root=$1; root_real=$(realpath -m -- \"$root\") || fail \"Unable to resolve managed WSL source root: $root\"; list=$(mktemp \"${TMPDIR:-/tmp}/oca-source-symlinks.XXXXXX\") || fail 'Unable to create managed WSL source symlink list.'; find \"$root\" -type l -print0 > \"$list\"; while IFS= read -r -d '' link; do target=$(readlink -- \"$link\") || fail \"Unable to read managed WSL source symlink: $link\"; case \"$target\" in /*) fail \"Tracked source archive contains absolute symlink: $link -> $target\" ;; esac; link_dir=$(dirname -- \"$link\"); resolved=$(realpath -m -- \"$link_dir/$target\") || fail \"Unable to resolve managed WSL source symlink target: $link -> $target\"; case \"$resolved\" in \"$root_real\"/*) ;; *) fail \"Tracked source archive contains escaping symlink: $link -> $target\" ;; esac; if [ -f \"$resolved\" ] || [ -d \"$resolved\" ]; then :; else fail \"Tracked source archive symlink target is not a regular file or directory: $link -> $target\"; fi; tmp=\"$link.oca-deref.$$\"; rm -rf -- \"$tmp\"; cp -a -- \"$resolved\" \"$tmp\" || fail \"Unable to materialize managed WSL source symlink: $link\"; rm -- \"$link\" || fail \"Unable to replace managed WSL source symlink: $link\"; mv -- \"$tmp\" \"$link\" || fail \"Unable to promote materialized managed WSL source symlink: $link\"; done < \"$list\"; rm -f -- \"$list\"; }",
            "workspace=$1",
            "source=$2",
            "output=$3",
            "archive=$4",
            "case \"$workspace\" in /mnt|/mnt/*|'') fail 'Managed WSL sidecar build workspace must be WSL-local, not /mnt/<drive>.' ;; esac",
            "case \"$source\" in \"$workspace\"/*) ;; *) fail 'Managed WSL sidecar source path escaped workspace.' ;; esac",
            "case \"$output\" in \"$workspace\"/*) ;; *) fail 'Managed WSL sidecar output path escaped workspace.' ;; esac",
            "[ -f \"$archive\" ] || fail 'Tracked source archive for managed WSL sidecar build is missing.'",
            "check_no_symlink_prefix \"$workspace\"",
            "check_no_symlink_prefix \"$source\"",
            "check_no_symlink_prefix \"$source.tmp\"",
            "check_no_symlink_prefix \"$source.old\"",
            "check_no_symlink_prefix \"$output\"",
            "mkdir -p -- \"$workspace\"",
            "check_no_symlink_prefix \"$workspace\"",
            "check_no_symlink_prefix \"$source.tmp\"",
            "check_no_symlink_prefix \"$source.old\"",
            "rm -rf -- \"$source.tmp\" \"$source.old\"",
            "check_no_symlink_prefix \"$source.tmp\"",
            "check_no_symlink_prefix \"$output\"",
            "mkdir -p -- \"$source.tmp\" \"$output\"",
            "check_no_symlink_prefix \"$source.tmp\"",
            "check_no_symlink_prefix \"$output\"",
            "tar -xf \"$archive\" -C \"$source.tmp\"",
            "materialize_archive_symlinks \"$source.tmp\"",
            "if find \"$source.tmp\" -type l -print -quit | grep -q .; then fail 'Tracked source archive contains symlinks; refusing managed WSL sidecar auto-build input.'; fi",
            "check_no_symlink_prefix \"$source\"",
            "check_no_symlink_prefix \"$source.old\"",
            "if [ -d \"$source\" ]; then mv -- \"$source\" \"$source.old\"; fi",
            "check_no_symlink_prefix \"$source.tmp\"",
            "check_no_symlink_prefix \"$source\"",
            "mv -- \"$source.tmp\" \"$source\"",
            "check_no_symlink_prefix \"$source.old\"",
            "rm -rf -- \"$source.old\"",
        });

        await InvokeWslAsync(
            wslPath,
            distro,
            ["--exec", "/bin/bash", "-lc", script, "oca-managed-wsl-prepare", workspaceRoot, sourceRoot, outputRoot, linuxSourceArchive],
            TimeSpan.FromSeconds(WslSourceExportTimeoutSeconds),
            "Unable to prepare WSL-local managed sidecar build workspace from tracked source.").ConfigureAwait(false);
    }

    private static async Task CopyWslBuiltExecutableToDefaultCacheAsync(string wslPath, string distro, string builtExecutable, string linuxCacheExecutable)
    {
        var script = string.Join("\n", new[]
        {
            "set -euo pipefail",
            "fail() { printf '%s\\n' \"$1\" >&2; exit 1; }",
            "set -f",
            "check_no_symlink_prefix() { local p=$1; local probe=/; local old_ifs=$IFS; IFS=/; set -- $p; IFS=$old_ifs; for part do [ -n \"$part\" ] || continue; probe=${probe%/}/$part; [ ! -L \"$probe\" ] || fail \"Managed WSL sidecar build cache path component is a symlink: $probe\"; done; }",
            "src=$1",
            "dest=$2",
            "[ -x \"$src\" ] || fail 'Managed WSL build output is missing or not executable.'",
            "case \"$dest\" in /*) ;; *) fail 'Managed WSL cache destination must be absolute.' ;; esac",
            "dest_dir=$(dirname -- \"$dest\")",
            "check_no_symlink_prefix \"$src\"",
            "check_no_symlink_prefix \"$dest_dir\"",
            "check_no_symlink_prefix \"$dest\"",
            "check_no_symlink_prefix \"$dest.tmp\"",
            "mkdir -p -- \"$dest_dir\"",
            "check_no_symlink_prefix \"$dest_dir\"",
            "check_no_symlink_prefix \"$dest.tmp\"",
            "install -m 755 -- \"$src\" \"$dest.tmp\"",
            "check_no_symlink_prefix \"$dest.tmp\"",
            "check_no_symlink_prefix \"$dest\"",
            "mv -- \"$dest.tmp\" \"$dest\"",
            "check_no_symlink_prefix \"$dest\"",
        });
        await InvokeWslAsync(
            wslPath,
            distro,
            ["--exec", "/bin/bash", "-lc", script, "oca-managed-wsl-cache", builtExecutable, linuxCacheExecutable],
            TimeSpan.FromSeconds(WslSourceExportTimeoutSeconds),
            "Unable to copy managed WSL built sidecar into the repo-local default Linux cache.").ConfigureAwait(false);
    }

    private static string PackageManagedWslArchive(string sourcePath, string archivePath, SidecarLayout layout)
    {
        var tempArchivePath = archivePath + ".tmp";
        if (File.Exists(tempArchivePath))
        {
            File.Delete(tempArchivePath);
        }

        try
        {
            using (var output = File.Create(tempArchivePath))
            using (var gzip = new GZipStream(output, CompressionLevel.SmallestSize))
            using (var writer = new TarWriter(gzip, leaveOpen: false))
            using (var input = File.OpenRead(sourcePath))
            {
                writer.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, layout.ExecutableName)
                {
                    DataStream = input,
                    Mode = UnixFileMode.UserRead
                        | UnixFileMode.UserWrite
                        | UnixFileMode.UserExecute
                        | UnixFileMode.GroupRead
                        | UnixFileMode.GroupExecute
                        | UnixFileMode.OtherRead
                        | UnixFileMode.OtherExecute,
                });
            }

            File.Move(tempArchivePath, archivePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempArchivePath))
            {
                File.Delete(tempArchivePath);
            }
        }

        return GetFileSha256(sourcePath);
    }

    private static bool IsManagedWslAppOutputPackageCurrent(
        string manifestPath,
        string archivePath,
        string sourcePath,
        SidecarLayout layout,
        string version,
        string expectedForkSourceCommit)
    {
        if (!File.Exists(manifestPath) || !File.Exists(archivePath))
        {
            return false;
        }

        try
        {
            if (!string.Equals(Path.GetFileName(archivePath), layout.AssetName, StringComparison.Ordinal))
            {
                return false;
            }

            var sourceExecutableSha256 = GetFileSha256(sourcePath);
            using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
            var root = document.RootElement;
            if (!HasIntProperty(root, "schemaVersion", 1)
                || !root.TryGetProperty("identity", out var identity)
                || !HasStringProperty(identity, "version", version)
                || !HasStringProperty(identity, "runtimeIdentifier", ManagedWslRuntimeIdentifier)
                || !HasStringProperty(identity, "releaseRepository", CustomReleaseRepository)
                || !HasStringProperty(identity, "expectedForkSourceCommit", expectedForkSourceCommit)
                || !root.TryGetProperty("archive", out var archive)
                || !HasStringProperty(archive, "fileName", layout.AssetName)
                || !TryGetStringProperty(archive, "sha256", out var expectedArchiveSha256)
                || !root.TryGetProperty("executable", out var executable)
                || !TryGetStringProperty(executable, "path", out var executablePath)
                || !TryGetStringProperty(executable, "sha256", out var expectedExecutableSha256))
            {
                return false;
            }

            var executableRelativePath = NormalizeManagedWslArchivePath(executablePath);
            if (!string.Equals(executableRelativePath, layout.ExecutableName, StringComparison.Ordinal)
                || !string.Equals(expectedExecutableSha256, sourceExecutableSha256, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(expectedArchiveSha256, GetFileSha256(archivePath), StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return IsManagedWslArchiveCurrent(archivePath, executableRelativePath, expectedExecutableSha256);
        }
        catch
        {
            return false;
        }
    }

    private static bool IsManagedWslArchiveCurrent(string archivePath, string executableRelativePath, string expectedExecutableSha256)
    {
        var seenTargets = new HashSet<string>(StringComparer.Ordinal);
        var fileTargets = new HashSet<string>(StringComparer.Ordinal);
        var entryCount = 0;
        long totalBytes = 0;
        using var file = File.OpenRead(archivePath);
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        using var reader = new TarReader(gzip, leaveOpen: false);
        TarEntry? entry;
        while ((entry = reader.GetNextEntry(copyData: false)) is not null)
        {
            entryCount++;
            if (entryCount > MaxManagedWslArchiveEntryCount)
            {
                return false;
            }

            var normalizedName = NormalizeManagedWslArchivePath(entry.Name);
            if (!seenTargets.Add(normalizedName))
            {
                return false;
            }

            if ((Convert.ToInt32(entry.Mode) & Convert.ToInt32("6000", 8)) != 0)
            {
                return false;
            }

            switch (entry.EntryType)
            {
                case TarEntryType.Directory:
                    break;
                case TarEntryType.RegularFile:
                case TarEntryType.V7RegularFile:
                case TarEntryType.ContiguousFile:
                    if (!string.Equals(normalizedName, executableRelativePath, StringComparison.Ordinal))
                    {
                        return false;
                    }

                    fileTargets.Add(normalizedName);
                    var executableHash = HashManagedWslArchiveEntryData(entry, ref totalBytes);
                    if (!string.Equals(executableHash, expectedExecutableSha256, StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }

                    break;
                default:
                    return false;
            }
        }

        return fileTargets.Contains(executableRelativePath);
    }

    private static string NormalizeManagedWslArchivePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Contains('\\') || path.StartsWith("/", StringComparison.Ordinal) || path.Contains(':'))
        {
            throw new ToolFailureException($"Managed WSL sidecar archive path '{path}' is not a safe relative Linux path.");
        }

        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (segments.Length == 0 || segments.Any(static segment => segment is "." or ".."))
        {
            throw new ToolFailureException($"Managed WSL sidecar archive path '{path}' is not a safe relative Linux path.");
        }

        return string.Join('/', segments);
    }

    private static string HashManagedWslArchiveEntryData(TarEntry entry, ref long totalBytes)
    {
        if (entry.DataStream is null)
        {
            throw new ToolFailureException("Managed WSL sidecar archive executable entry has no data stream.");
        }

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[81920];
        int read;
        while ((read = entry.DataStream.Read(buffer, 0, buffer.Length)) > 0)
        {
            totalBytes += read;
            if (totalBytes > MaxManagedWslArchiveUncompressedBytes)
            {
                throw new ToolFailureException("Managed WSL sidecar archive exceeds the maximum uncompressed size.");
            }

            hash.AppendData(buffer, 0, read);
        }

        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private static bool IsTarGzipPath(string path)
    {
        var fileName = Path.GetFileName(path);
        return fileName.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase)
            || fileName.EndsWith(".tgz", StringComparison.OrdinalIgnoreCase);
    }

    private static void WriteManagedWslPackageManifest(
        string manifestPath,
        SidecarLayout layout,
        string version,
        string expectedForkSourceCommit,
        string archiveSha256,
        string executableSha256)
    {
        var manifest = new Dictionary<string, object?>
        {
            ["schemaVersion"] = 1,
            ["identity"] = new Dictionary<string, object?>
            {
                ["version"] = version,
                ["runtimeIdentifier"] = ManagedWslRuntimeIdentifier,
                ["releaseRepository"] = CustomReleaseRepository,
                ["expectedForkSourceCommit"] = expectedForkSourceCommit,
            },
            ["archive"] = new Dictionary<string, object?>
            {
                ["fileName"] = layout.AssetName,
                ["sha256"] = archiveSha256,
            },
            ["executable"] = new Dictionary<string, object?>
            {
                ["path"] = layout.ExecutableName,
                ["sha256"] = executableSha256,
            },
        };
        File.WriteAllText(manifestPath, JsonSerializer.Serialize(manifest, CompactJsonOptions), Encoding.UTF8);
    }

    private static FileStream AcquireEnsureLock(string repoRoot)
    {
        var lockDirectory = Path.Combine(repoRoot, "artifacts", "opencode-sidecars", "dev");
        Directory.CreateDirectory(lockDirectory);
        var lockPath = Path.Combine(lockDirectory, ".ensure.lock");
        var deadline = DateTime.UtcNow.AddSeconds(EnsureLockTimeoutSeconds);
        var reportedWait = false;

        while (true)
        {
            try
            {
                var stream = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                stream.SetLength(0);
                using var writer = new StreamWriter(stream, Encoding.UTF8, leaveOpen: true);
                writer.WriteLine($"pid={Environment.ProcessId}");
                writer.WriteLine($"startedUtc={DateTimeOffset.UtcNow:O}");
                writer.Flush();
                stream.Position = 0;
                return stream;
            }
            catch (IOException exception)
            {
                if (DateTime.UtcNow >= deadline)
                {
                    throw new ToolFailureException(
                        $"Timed out after {EnsureLockTimeoutSeconds} seconds waiting for another sidecar ensure process to release '{lockPath}'.",
                        exception);
                }

                if (!reportedWait)
                {
                    WriteStep($"Waiting for another sidecar ensure process to release {lockPath}");
                    reportedWait = true;
                }

                Thread.Sleep(250);
            }
        }
    }

    private static string ResolveRepoRoot(string? explicitRepoRoot)
    {
        if (!string.IsNullOrWhiteSpace(explicitRepoRoot))
        {
            return Path.GetFullPath(explicitRepoRoot.Trim().Trim('"'));
        }

        foreach (var startPath in new[]
                 {
                     Environment.CurrentDirectory,
                     AppContext.BaseDirectory,
                     Path.GetDirectoryName(Environment.ProcessPath),
                 })
        {
            if (string.IsNullOrWhiteSpace(startPath))
            {
                continue;
            }

            var directory = new DirectoryInfo(Path.GetFullPath(startPath));
            while (directory is not null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "OpenCodeAvalonia.sln")))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }
        }

        Fail("Unable to resolve the OpenCodeAvalonia repository root. Pass --repo-root <path> from the invoking build or launcher.");
        return string.Empty;
    }

    private static string ResolveDevVersion(string? explicitDevVersion)
    {
        if (!string.IsNullOrWhiteSpace(explicitDevVersion))
        {
            return explicitDevVersion.Trim();
        }

        var environmentVersion = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_DEV_SIDECAR_VERSION");
        return string.IsNullOrWhiteSpace(environmentVersion) ? DefaultDevVersion : environmentVersion.Trim();
    }

    private static string GetCurrentRid()
    {
        if (CurrentRuntimeIdentifierForTesting is not null)
        {
            return CurrentRuntimeIdentifierForTesting();
        }

        var os = OperatingSystem.IsWindows()
            ? "win"
            : OperatingSystem.IsLinux()
                ? "linux"
                : OperatingSystem.IsMacOS()
                    ? "osx"
                    : null;
        var architecture = RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.X64 => "x64",
            Architecture.Arm64 => "arm64",
            _ => null,
        };

        if (os is null || architecture is null)
        {
            Fail($"The current platform '{RuntimeInformation.RuntimeIdentifier}' does not have known dev sidecar metadata.");
        }

        return $"{os}-{architecture}";
    }

    private static bool IsWindowsHost()
    {
        return IsWindowsHostForTesting?.Invoke() ?? OperatingSystem.IsWindows();
    }

    private static string GetTempPath()
    {
        return TempPathForTesting?.Invoke() ?? Path.GetTempPath();
    }

    private static SidecarLayout GetSidecarLayout(string rid)
    {
        return rid switch
        {
            "win-x64" => new SidecarLayout("opencode-windows-x64-baseline", "opencode-windows-x64-baseline.zip", "opencode.exe"),
            "win-arm64" => new SidecarLayout("opencode-windows-arm64", "opencode-windows-arm64.zip", "opencode.exe"),
            "linux-x64" => new SidecarLayout("opencode-linux-x64-baseline", "opencode-linux-x64-baseline.tar.gz", "opencode"),
            "linux-arm64" => new SidecarLayout("opencode-linux-arm64", "opencode-linux-arm64.tar.gz", "opencode"),
            "osx-x64" => new SidecarLayout("opencode-darwin-x64-baseline", "opencode-darwin-x64-baseline.zip", "opencode"),
            "osx-arm64" => new SidecarLayout("opencode-darwin-arm64", "opencode-darwin-arm64.zip", "opencode"),
            _ => throw new ToolFailureException($"Unsupported dev sidecar RID '{rid}'."),
        };
    }

    private static string ReadPackageVersion(string packageJsonPath)
    {
        if (!File.Exists(packageJsonPath))
        {
            Fail($"Expected file does not exist: '{packageJsonPath}'.");
        }

        using var document = JsonDocument.Parse(File.ReadAllText(packageJsonPath));
        if (!document.RootElement.TryGetProperty("version", out var version)
            || version.ValueKind != JsonValueKind.String
            || string.IsNullOrWhiteSpace(version.GetString()))
        {
            Fail($"Unable to read package version from '{packageJsonPath}'.");
        }

        return version.GetString()!;
    }

    private static async Task<SidecarIdentityState?> TryCreateCheapExpectedIdentityAsync(
        GitTool git,
        string repoRoot,
        string upstreamRoot,
        string rid,
        SidecarLayout layout,
        string devVersion,
        string configuration)
    {
        var parentGitlink = await TryInvokeGitTextAsync(
            git,
            ["rev-parse", "HEAD:upstream/opencode"],
            repoRoot).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(parentGitlink) || !HasRequiredIdentityInputs(repoRoot, upstreamRoot))
        {
            return null;
        }

        return CreateSidecarIdentity(
            repoRoot,
            upstreamRoot,
            rid,
            layout,
            devVersion,
            configuration,
            parentGitlink,
            upstreamCommit: parentGitlink);
    }

    private static bool HasRequiredIdentityInputs(string repoRoot, string upstreamRoot)
    {
        return File.Exists(Path.Combine(upstreamRoot, "package.json"))
            && File.Exists(Path.Combine(upstreamRoot, "packages", "opencode", "package.json"))
            && File.Exists(Path.Combine(upstreamRoot, "bun.lock"))
            && File.Exists(Path.Combine(upstreamRoot, "packages", "opencode", "script", "build.ts"))
            && File.Exists(Path.Combine(repoRoot, "tools", "OpenCodeAvalonia.SidecarEnsure", "Program.cs"))
            && File.Exists(Path.Combine(repoRoot, "tools", "OpenCodeAvalonia.SidecarEnsure", "OpenCodeAvalonia.SidecarEnsure.csproj"));
    }

    private static SidecarIdentityState CreateSidecarIdentity(
        string repoRoot,
        string upstreamRoot,
        string rid,
        SidecarLayout layout,
        string devVersion,
        string configuration,
        string parentGitlink,
        string upstreamCommit)
    {
        var packageJsonPath = Path.Combine(upstreamRoot, "packages", "opencode", "package.json");
        var upstreamPackageVersion = ReadPackageVersion(packageJsonPath);
        var buildScriptPath = Path.Combine(upstreamRoot, "packages", "opencode", "script", "build.ts");
        var toolProgramPath = Path.Combine(repoRoot, "tools", "OpenCodeAvalonia.SidecarEnsure", "Program.cs");
        var toolProjectPath = Path.Combine(repoRoot, "tools", "OpenCodeAvalonia.SidecarEnsure", "OpenCodeAvalonia.SidecarEnsure.csproj");

        var identity = new SidecarIdentity(
            SchemaVersion: StampSchemaVersion,
            DevVersion: devVersion,
            RuntimeIdentifier: rid,
            Configuration: configuration,
            ParentGitlink: parentGitlink,
            UpstreamCommit: upstreamCommit,
            UpstreamPackageVersion: upstreamPackageVersion,
            DistName: layout.DistName,
            ExecutableName: layout.ExecutableName,
            InstallCommand: GetInstallCommand(),
            BuildCommand: GetBuildCommand(devVersion),
            Inputs: new SidecarIdentityInputs(
                RootPackageJsonSha256: GetFileSha256(Path.Combine(upstreamRoot, "package.json")),
                OpencodePackageJsonSha256: GetFileSha256(packageJsonPath),
                BunLockSha256: GetFileSha256(Path.Combine(upstreamRoot, "bun.lock")),
                UpstreamBuildScriptSha256: GetFileSha256(buildScriptPath),
                EnsureScriptSha256: GetFileSha256(toolProgramPath),
                EnsureToolProjectSha256: GetFileSha256(toolProjectPath)));
        var identityJson = JsonSerializer.Serialize(identity, CompactJsonOptions);
        return new SidecarIdentityState(identity, GetStringSha256(identityJson));
    }

    private static string GetInstallCommand()
    {
        return "bun install --frozen-lockfile --ignore-scripts";
    }

    private static string GetBuildCommand(string devVersion)
    {
        return $"OPENCODE_VERSION={devVersion} bun run build --single --baseline --skip-install";
    }

    private static string GetAppLocalStampPath(string appLocalExecutable)
    {
        var appLocalDirectory = Path.GetDirectoryName(appLocalExecutable)
            ?? throw new ToolFailureException($"Unable to resolve parent directory for app-local sidecar '{appLocalExecutable}'.");
        return Path.Combine(appLocalDirectory, StampFileName);
    }

    private static bool IsCacheStampCurrent(string stampPath, string executablePath, SidecarIdentityState expected)
    {
        if (!File.Exists(stampPath) || !File.Exists(executablePath))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(stampPath));
            var root = document.RootElement;
            if (!IsStampIdentityCurrent(root, expected))
            {
                return false;
            }

            if (!root.TryGetProperty("cache", out var cache)
                || !HasStringProperty(cache, "version", expected.Identity.DevVersion)
                || !TryGetStringProperty(cache, "executableSha256", out var stampedHash))
            {
                return false;
            }

            return string.Equals(stampedHash, GetFileSha256(executablePath), StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static bool IsAppLocalStampCurrent(string stampPath, string executablePath, SidecarIdentityState expected)
    {
        if (!File.Exists(stampPath) || !File.Exists(executablePath))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(stampPath));
            var root = document.RootElement;
            if (!IsStampIdentityCurrent(root, expected)
                || !root.TryGetProperty("cache", out var cache)
                || !HasStringProperty(cache, "version", expected.Identity.DevVersion)
                || !root.TryGetProperty("appLocal", out var appLocal)
                || !TryGetStringProperty(appLocal, "executableSha256", out var stampedHash))
            {
                return false;
            }

            return string.Equals(stampedHash, GetFileSha256(executablePath), StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static bool IsStampIdentityCurrent(JsonElement root, SidecarIdentityState expected)
    {
        if (!HasIntProperty(root, "schemaVersion", StampSchemaVersion)
            || !HasStringProperty(root, "identityHash", expected.IdentityHash)
            || !root.TryGetProperty("identity", out var identity))
        {
            return false;
        }

        return IsStampedIdentityCurrent(identity, expected.Identity);
    }

    private static bool IsStampedIdentityCurrent(JsonElement identity, SidecarIdentity expected)
    {
        if (!HasIntProperty(identity, "schemaVersion", expected.SchemaVersion)
            || !HasStringProperty(identity, "devVersion", expected.DevVersion)
            || !HasStringProperty(identity, "runtimeIdentifier", expected.RuntimeIdentifier)
            || !HasStringProperty(identity, "configuration", expected.Configuration)
            || !HasStringProperty(identity, "parentGitlink", expected.ParentGitlink)
            || !HasStringProperty(identity, "upstreamCommit", expected.UpstreamCommit)
            || !HasStringProperty(identity, "upstreamPackageVersion", expected.UpstreamPackageVersion)
            || !HasStringProperty(identity, "distName", expected.DistName)
            || !HasStringProperty(identity, "executableName", expected.ExecutableName)
            || !HasStringProperty(identity, "installCommand", expected.InstallCommand)
            || !HasStringProperty(identity, "buildCommand", expected.BuildCommand)
            || !identity.TryGetProperty("inputs", out var inputs))
        {
            return false;
        }

        return HasStringProperty(inputs, "rootPackageJsonSha256", expected.Inputs.RootPackageJsonSha256)
            && HasStringProperty(inputs, "opencodePackageJsonSha256", expected.Inputs.OpencodePackageJsonSha256)
            && HasStringProperty(inputs, "bunLockSha256", expected.Inputs.BunLockSha256)
            && HasStringProperty(inputs, "upstreamBuildScriptSha256", expected.Inputs.UpstreamBuildScriptSha256)
            && HasStringProperty(inputs, "ensureScriptSha256", expected.Inputs.EnsureScriptSha256)
            && HasStringProperty(inputs, "ensureToolProjectSha256", expected.Inputs.EnsureToolProjectSha256);
    }

    private static bool HasIntProperty(JsonElement element, string propertyName, int expectedValue)
    {
        return element.TryGetProperty(propertyName, out var value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt32(out var actualValue)
            && actualValue == expectedValue;
    }

    private static bool HasStringProperty(JsonElement element, string propertyName, string expectedValue)
    {
        return TryGetStringProperty(element, propertyName, out var actualValue)
            && string.Equals(actualValue, expectedValue, StringComparison.Ordinal);
    }

    private static bool TryGetStringProperty(JsonElement element, string propertyName, out string value)
    {
        value = string.Empty;
        if (!element.TryGetProperty(propertyName, out var property) || property.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = property.GetString() ?? string.Empty;
        return !string.IsNullOrEmpty(value);
    }

    private static void CopySidecarToAppLocal(string cacheExecutable, string appLocalExecutable, string cacheStampPath)
    {
        var copyRequired = true;
        if (File.Exists(appLocalExecutable))
        {
            copyRequired = !string.Equals(GetFileSha256(cacheExecutable), GetFileSha256(appLocalExecutable), StringComparison.OrdinalIgnoreCase);
        }

        var appLocalDirectory = Path.GetDirectoryName(appLocalExecutable)
            ?? throw new ToolFailureException($"Unable to resolve parent directory for app-local sidecar '{appLocalExecutable}'.");
        Directory.CreateDirectory(appLocalDirectory);
        if (copyRequired)
        {
            File.Copy(cacheExecutable, appLocalExecutable, overwrite: true);
            WriteStep($"Refreshed app-local sidecar: {appLocalExecutable}");
        }
        else
        {
            WriteStep($"App-local sidecar is current: {appLocalExecutable}");
        }

        EnsureExecutablePermission(appLocalExecutable);
        using var document = JsonDocument.Parse(File.ReadAllText(cacheStampPath));
        WriteAppLocalStamp(Path.Combine(appLocalDirectory, StampFileName), document.RootElement, appLocalExecutable);
    }

    private static void WriteAppLocalStamp(string stampPath, JsonElement cacheStampRoot, string appLocalExecutable)
    {
        using var stream = File.Create(stampPath);
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = false });
        writer.WriteStartObject();
        writer.WriteNumber("schemaVersion", TryReadSchemaVersion(cacheStampRoot));
        writer.WriteString("copiedAtUtc", DateTimeOffset.UtcNow.ToString("O"));
        writer.WriteString("identityHash", cacheStampRoot.GetProperty("identityHash").GetString());
        writer.WritePropertyName("identity");
        cacheStampRoot.GetProperty("identity").WriteTo(writer);
        writer.WritePropertyName("cache");
        cacheStampRoot.GetProperty("cache").WriteTo(writer);
        writer.WritePropertyName("appLocal");
        writer.WriteStartObject();
        writer.WriteString("executablePath", appLocalExecutable);
        writer.WriteString("executableSha256", GetFileSha256(appLocalExecutable));
        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    private static int TryReadSchemaVersion(JsonElement root)
    {
        return root.TryGetProperty("schemaVersion", out var schemaVersion) && schemaVersion.TryGetInt32(out var value)
            ? value
            : 1;
    }

    private static void EnsureExecutablePermission(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            File.SetUnixFileMode(
                path,
                UnixFileMode.UserRead
                | UnixFileMode.UserWrite
                | UnixFileMode.UserExecute
                | UnixFileMode.GroupRead
                | UnixFileMode.GroupExecute
                | UnixFileMode.OtherRead
                | UnixFileMode.OtherExecute);
        }
        catch (Exception exception)
        {
            throw new ToolFailureException($"Unable to mark the dev sidecar executable '{path}' as executable.", exception);
        }
    }

    private static async Task RunCurrentRidBunBuildAsync(string bunPath, string bunBuildRoot, string bunPackageRoot, string devVersion)
    {
        if (IsWindowsHost())
        {
            ClearWindowsBunInstallState(bunBuildRoot);
        }

        await InvokeToolAsync(
            bunPath,
            ["install", "--frozen-lockfile", "--ignore-scripts"],
            bunBuildRoot,
            failureMessage: "Bun dependency install failed.").ConfigureAwait(false);
        await InvokeToolAsync(
            bunPath,
            ["run", "build", "--single", "--baseline", "--skip-install"],
            bunPackageRoot,
            new Dictionary<string, string> { ["OPENCODE_VERSION"] = devVersion },
            "OpenCode sidecar build failed.").ConfigureAwait(false);
    }

    private static async Task<WindowsBunBuildWorkspace> CopyUpstreamForWindowsBunBuildAsync(string sourceRoot, SidecarIdentity identity, string identityHash, bool force, GitTool git)
    {
        if (!IsWindowsHost())
        {
            return new WindowsBunBuildWorkspace(sourceRoot, WasReusedWindowsLocalWorkspace: false);
        }

        var (workspaceRoot, buildRoot, workspaceStampPath) = GetWindowsBunBuildWorkspacePaths(identityHash);
        if (!force && IsWindowsBuildWorkspaceCurrent(workspaceStampPath, buildRoot, identity, identityHash))
        {
            WriteStep($"Reusing Windows-local Bun build workspace: {buildRoot}");
            return new WindowsBunBuildWorkspace(buildRoot, WasReusedWindowsLocalWorkspace: true);
        }

        return await RefreshWindowsBunBuildWorkspaceAsync(
            sourceRoot,
            identity,
            identityHash,
            git,
            force ? "because --force was specified" : null).ConfigureAwait(false);
    }

    private static async Task<WindowsBunBuildWorkspace> RefreshWindowsBunBuildWorkspaceAsync(
        string sourceRoot,
        SidecarIdentity identity,
        string identityHash,
        GitTool git,
        string? reason)
    {
        var (workspaceRoot, buildRoot, workspaceStampPath) = GetWindowsBunBuildWorkspacePaths(identityHash);
        WriteStep(string.IsNullOrWhiteSpace(reason)
            ? $"Refreshing Windows-local Bun build workspace: {buildRoot}"
            : $"Refreshing Windows-local Bun build workspace {reason}: {buildRoot}");

        Directory.CreateDirectory(workspaceRoot);
        if (File.Exists(workspaceStampPath))
        {
            File.Delete(workspaceStampPath);
        }

        DeleteDirectoryTreeIfExists(buildRoot);

        Directory.CreateDirectory(buildRoot);
        if (git.WslDistroName is not null)
        {
            await CopyWslUpstreamForWindowsBunBuildAsync(git, sourceRoot, buildRoot).ConfigureAwait(false);
        }
        else
        {
            CopyDirectoryContents(sourceRoot, buildRoot, WindowsBuildWorkspaceExcludedNames);
        }

        var stamp = new WindowsBuildWorkspaceStamp(
            SchemaVersion: StampSchemaVersion,
            WrittenAtUtc: DateTimeOffset.UtcNow.ToString("O"),
            IdentityHash: identityHash,
            ParentGitlink: identity.ParentGitlink,
            UpstreamCommit: identity.UpstreamCommit,
            SourceRoot: sourceRoot,
            ExcludedNamesVersion: WindowsBuildWorkspaceExcludedNamesVersion,
            ExcludedNames: WindowsBuildWorkspaceExcludedNames.OrderBy(static name => name, StringComparer.Ordinal).ToArray());
        File.WriteAllText(workspaceStampPath, JsonSerializer.Serialize(stamp, CompactJsonOptions), Encoding.UTF8);
        return new WindowsBunBuildWorkspace(buildRoot, WasReusedWindowsLocalWorkspace: false);
    }

    private static (string WorkspaceRoot, string BuildRoot, string StampPath) GetWindowsBunBuildWorkspacePaths(string identityHash)
    {
        var shortHash = identityHash[..Math.Min(16, identityHash.Length)];
        var workspaceRoot = Path.Combine(GetTempPath(), "oca-b", shortHash);
        var buildRoot = Path.Combine(workspaceRoot, "s");
        var workspaceStampPath = Path.Combine(workspaceRoot, "workspace.stamp.json");
        return (workspaceRoot, buildRoot, workspaceStampPath);
    }

    private static async Task CopyWslUpstreamForWindowsBunBuildAsync(GitTool git, string sourceRoot, string buildRoot)
    {
        var linuxSourceRoot = GetGitWorkingDirectory(git, sourceRoot);
        var linuxBuildRoot = await InvokeToolTextAsync(
            git.FilePath,
            ["--distribution", git.WslDistroName!, "--exec", "wslpath", "-u", buildRoot],
            GetWindowsToolWorkingDirectory(),
            "Unable to map the Windows-local Bun build workspace into WSL.",
            CreateWslHostEnvironment(),
            clearEnvironment: true,
            redirectStandardInput: true).ConfigureAwait(false);
        var excludeArguments = string.Join(
            " ",
            WindowsBuildWorkspaceExcludedNames.Select(static name => $"--exclude='./{name}' --exclude='*/{name}'"));
        var script = $"set -euo pipefail; dest=$1; tar --dereference {excludeArguments} -cf - . | tar -xf - -C \"$dest\"";

        await InvokeToolAsync(
            git.FilePath,
            ["--distribution", git.WslDistroName!, "--cd", linuxSourceRoot, "--exec", "bash", "-lc", script, "bash", linuxBuildRoot],
            GetWindowsToolWorkingDirectory(),
            CreateWslHostEnvironment(),
            failureMessage: "Unable to copy WSL upstream/opencode into the Windows-local Bun build workspace.",
            clearEnvironment: true,
            redirectStandardInput: true).ConfigureAwait(false);
    }

    private static bool IsWindowsBuildWorkspaceCurrent(
        string stampPath,
        string buildRoot,
        SidecarIdentity identity,
        string identityHash)
    {
        if (!Directory.Exists(buildRoot) || !File.Exists(stampPath) || !HasRequiredWindowsBuildWorkspaceInputs(buildRoot))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(stampPath));
            var root = document.RootElement;
            if (!HasIntProperty(root, "schemaVersion", StampSchemaVersion)
                || !HasStringProperty(root, "identityHash", identityHash)
                || !HasStringProperty(root, "parentGitlink", identity.ParentGitlink)
                || !HasStringProperty(root, "upstreamCommit", identity.UpstreamCommit)
                || !HasStringProperty(root, "excludedNamesVersion", WindowsBuildWorkspaceExcludedNamesVersion)
                || !root.TryGetProperty("excludedNames", out var excludedNames)
                || excludedNames.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            var expectedExcludedNames = WindowsBuildWorkspaceExcludedNames.OrderBy(static name => name, StringComparer.Ordinal).ToArray();
            if (excludedNames.GetArrayLength() != expectedExcludedNames.Length)
            {
                return false;
            }

            for (var index = 0; index < expectedExcludedNames.Length; index++)
            {
                var value = excludedNames[index];
                if (value.ValueKind != JsonValueKind.String
                    || !string.Equals(value.GetString(), expectedExcludedNames[index], StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool HasRequiredWindowsBuildWorkspaceInputs(string buildRoot)
    {
        return File.Exists(Path.Combine(buildRoot, "package.json"))
            && File.Exists(Path.Combine(buildRoot, "packages", "opencode", "package.json"))
            && File.Exists(Path.Combine(buildRoot, "bun.lock"))
            && File.Exists(Path.Combine(buildRoot, "packages", "opencode", "script", "build.ts"));
    }

    internal static void ClearWindowsBunInstallState(string buildRoot)
    {
        if (!Directory.Exists(buildRoot))
        {
            return;
        }

        foreach (var nodeModulesPath in EnumerateNamedDirectoriesWithoutDescending(buildRoot, "node_modules"))
        {
            try
            {
                DeleteDirectoryTreeIfExists(nodeModulesPath);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                throw new ToolFailureException(
                    $"Unable to clear Windows-local Bun install state '{nodeModulesPath}'. The copied workspace may contain stale, locked, or permission-blocking dependency entries.",
                    exception);
            }
        }
    }

    internal static void DeleteDirectoryTreeIfExists(string path)
    {
        if (!Directory.Exists(path))
        {
            return;
        }

        DeleteDirectoryTree(path);
    }

    private static void DeleteDirectoryTree(string path)
    {
        ClearDeleteBlockingAttributes(path);
        foreach (var entry in Directory.EnumerateFileSystemEntries(path))
        {
            DeleteFileSystemEntry(entry);
        }

        Directory.Delete(path, recursive: false);
    }

    private static void DeleteFileSystemEntry(string path)
    {
        var attributes = File.GetAttributes(path);
        if (attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            ClearDeleteBlockingAttributes(path);
            if (attributes.HasFlag(FileAttributes.Directory))
            {
                Directory.Delete(path, recursive: false);
                return;
            }

            File.Delete(path);
            return;
        }

        if (attributes.HasFlag(FileAttributes.Directory))
        {
            DeleteDirectoryTree(path);
            return;
        }

        ClearDeleteBlockingAttributes(path);
        File.Delete(path);
    }

    private static void ClearDeleteBlockingAttributes(string path)
    {
        var attributes = File.GetAttributes(path);
        var cleared = attributes & ~(FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System);
        if (cleared != attributes)
        {
            File.SetAttributes(path, cleared);
        }
    }

    private static IReadOnlyList<string> EnumerateNamedDirectoriesWithoutDescending(string root, string directoryName)
    {
        var matches = new List<string>();
        var pending = new Stack<string>();
        pending.Push(root);

        while (pending.Count > 0)
        {
            var current = pending.Pop();
            foreach (var child in Directory.EnumerateDirectories(current))
            {
                if (string.Equals(Path.GetFileName(child), directoryName, StringComparison.OrdinalIgnoreCase))
                {
                    matches.Add(child);
                    continue;
                }

                pending.Push(child);
            }
        }

        return matches;
    }

    private static void CopyDirectoryContents(string sourceRoot, string destinationRoot, HashSet<string> excludedNames)
    {
        foreach (var sourcePath in Directory.EnumerateFileSystemEntries(sourceRoot))
        {
            var name = Path.GetFileName(sourcePath);
            if (excludedNames.Contains(name))
            {
                continue;
            }

            var destinationPath = Path.Combine(destinationRoot, name);
            var attributes = File.GetAttributes(sourcePath);
            if (attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                var target = ResolveLinkTarget(sourcePath, attributes);
                var targetAttributes = File.GetAttributes(target.FullName);
                if (targetAttributes.HasFlag(FileAttributes.Directory))
                {
                    Directory.CreateDirectory(destinationPath);
                    CopyDirectoryContents(target.FullName, destinationPath, excludedNames);
                    continue;
                }

                File.Copy(target.FullName, destinationPath, overwrite: true);
                continue;
            }

            if (attributes.HasFlag(FileAttributes.Directory))
            {
                Directory.CreateDirectory(destinationPath);
                CopyDirectoryContents(sourcePath, destinationPath, excludedNames);
                continue;
            }

            File.Copy(sourcePath, destinationPath, overwrite: true);
        }
    }

    private static FileSystemInfo ResolveLinkTarget(string path, FileAttributes attributes)
    {
        FileSystemInfo sourceInfo = attributes.HasFlag(FileAttributes.Directory)
            ? new DirectoryInfo(path)
            : new FileInfo(path);

        return sourceInfo.ResolveLinkTarget(returnFinalTarget: true)
            ?? throw new ToolFailureException($"Unable to resolve linked upstream path '{path}' while preparing the Windows-local Bun build workspace.");
    }

    private static string ResolveCommandPath(string name)
    {
        if (Path.IsPathFullyQualified(name) && File.Exists(name))
        {
            return Path.GetFullPath(name);
        }

        var pathValue = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrWhiteSpace(pathValue))
        {
            var extensions = GetExecutableExtensions(name);
            foreach (var directory in pathValue.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                foreach (var extension in extensions)
                {
                    var candidate = Path.Combine(directory.Trim(), name + extension);
                    if (File.Exists(candidate))
                    {
                        return Path.GetFullPath(candidate);
                    }
                }
            }
        }

        Fail($"Required tool '{name}' was not found. Install it or set PATH so the DebugHost can build the repo-recorded OpenCode dev sidecar.");
        return name;
    }

    internal static string ResolveWslExecutablePath()
    {
        return ResolveWslExecutablePath(
            WindowsRootForTesting?.Invoke() ?? Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            WslExecutableExistsForTesting ?? File.Exists,
            Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess);
    }

    internal static string ResolveWslExecutablePath(string? windowsRoot, Func<string, bool> fileExists, bool preferSysnative = false)
    {
        ArgumentNullException.ThrowIfNull(fileExists);

        if (string.IsNullOrWhiteSpace(windowsRoot))
        {
            Fail("Could not resolve WSL host executable because the Windows directory is unavailable. Managed WSL sidecar auto-build requires %SystemRoot%\\System32\\wsl.exe or %SystemRoot%\\Sysnative\\wsl.exe; ambient PATH lookup is not used.");
        }

        var root = windowsRoot!.Trim();
        var system32 = Path.Combine(root, "System32", "wsl.exe");
        var sysnative = Path.Combine(root, "Sysnative", "wsl.exe");
        var candidates = preferSysnative
            ? new[] { sysnative, system32 }
            : new[] { system32, sysnative };
        foreach (var candidate in candidates)
        {
            if (fileExists(candidate))
            {
                return candidate;
            }
        }

        Fail($"Could not resolve WSL host executable. Expected '{system32}' or '{sysnative}'; ambient PATH lookup is not used.");
        return string.Empty;
    }

    private static GitTool ResolveGitTool(string repoRoot)
    {
        if (OperatingSystem.IsWindows()
            && TryResolveWslCheckout(repoRoot, out var distroName, out var linuxRepoRoot))
        {
            var wslPath = ResolveWslExecutablePath();
            var displayPath = $"{wslPath} --distribution {distroName} --exec git";
            WriteStep($"Using WSL git for WSL checkout checks: {distroName}:{linuxRepoRoot}");
            return new GitTool(wslPath, displayPath, distroName, Path.GetFullPath(repoRoot), linuxRepoRoot);
        }

        var gitPath = ResolveCommandPath("git");
        return new GitTool(gitPath, gitPath, WslDistroName: null, WindowsRepoRoot: null, LinuxRepoRoot: null);
    }

    private static bool TryResolveWslCheckout(string repoRoot, out string distroName, out string linuxRepoRoot)
    {
        distroName = string.Empty;
        linuxRepoRoot = string.Empty;

        var fullPath = Path.GetFullPath(repoRoot.Trim());
        var uncPath = TryConvertMappedDriveToUnc(fullPath).Replace('/', '\\').TrimEnd('\\');
        foreach (var prefix in new[] { @"\\wsl.localhost\", @"\\wsl$\" })
        {
            if (!uncPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var remainder = uncPath[prefix.Length..];
            var separator = remainder.IndexOf('\\', StringComparison.Ordinal);
            if (separator <= 0)
            {
                return false;
            }

            distroName = remainder[..separator];
            var relativeLinuxPath = remainder[(separator + 1)..].Replace('\\', '/').Trim('/');
            linuxRepoRoot = string.IsNullOrEmpty(relativeLinuxPath) ? "/" : $"/{relativeLinuxPath}";
            return true;
        }

        return false;
    }

    private static IEnumerable<string> GetExecutableExtensions(string name)
    {
        if (!OperatingSystem.IsWindows() || Path.HasExtension(name))
        {
            yield return string.Empty;
            yield break;
        }

        var pathExt = Environment.GetEnvironmentVariable("PATHEXT");
        var extensions = string.IsNullOrWhiteSpace(pathExt)
            ? [".com", ".exe", ".bat", ".cmd"]
            : pathExt.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var extension in extensions.Prepend(string.Empty).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            yield return extension;
        }
    }

    private static async Task InvokeToolAsync(
        string filePath,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        IReadOnlyDictionary<string, string>? environment = null,
        string failureMessage = "Command failed.",
        TimeSpan? timeout = null,
        bool clearEnvironment = false,
        bool redirectStandardInput = false)
    {
        var result = await RunProcessAsync(filePath, arguments, workingDirectory, environment, streamOutput: true, timeout, clearEnvironment, redirectStandardInput).ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            FailTool(failureMessage, filePath, arguments, workingDirectory, result);
        }
    }

    private static async Task<string> InvokeToolTextAsync(
        string filePath,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        string failureMessage,
        IReadOnlyDictionary<string, string>? environment = null,
        TimeSpan? timeout = null,
        bool clearEnvironment = false,
        bool redirectStandardInput = false)
    {
        var result = await RunProcessAsync(filePath, arguments, workingDirectory, environment, streamOutput: false, timeout, clearEnvironment, redirectStandardInput).ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            FailTool(failureMessage, filePath, arguments, workingDirectory, result);
        }

        return result.CombinedOutput.Trim();
    }

    private static async Task<string?> TryInvokeToolTextAsync(
        string filePath,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        IReadOnlyDictionary<string, string>? environment = null,
        bool clearEnvironment = false,
        bool redirectStandardInput = false)
    {
        var result = await RunProcessAsync(filePath, arguments, workingDirectory, environment, streamOutput: false, timeout: null, clearEnvironment: clearEnvironment, redirectStandardInput: redirectStandardInput).ConfigureAwait(false);
        return result.ExitCode == 0 ? result.CombinedOutput.Trim() : null;
    }

    private static Task InvokeWslAsync(
        string wslPath,
        string distro,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        string failureMessage)
    {
        var invocation = CreateWslInvocation(wslPath, distro, arguments);
        return InvokeToolAsync(invocation.FilePath, invocation.Arguments, invocation.WorkingDirectory, CreateWslHostEnvironment(), failureMessage, timeout, clearEnvironment: true, redirectStandardInput: true);
    }

    private static Task<string> InvokeWslTextAsync(
        string wslPath,
        string distro,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        string failureMessage)
    {
        var invocation = CreateWslInvocation(wslPath, distro, arguments);
        return InvokeToolTextAsync(invocation.FilePath, invocation.Arguments, invocation.WorkingDirectory, failureMessage, CreateWslHostEnvironment(), timeout, clearEnvironment: true, redirectStandardInput: true);
    }

    private static Task<string> InvokeWslHostTextAsync(
        string wslPath,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        string failureMessage)
    {
        return InvokeToolTextAsync(wslPath, arguments, GetWindowsToolWorkingDirectory(), failureMessage, CreateWslHostEnvironment(), timeout, clearEnvironment: true, redirectStandardInput: true);
    }

    private static ToolInvocation CreateWslInvocation(string wslPath, string distro, IReadOnlyList<string> arguments)
    {
        var wslArguments = new List<string> { "--distribution", distro };
        wslArguments.AddRange(arguments);
        return new ToolInvocation(wslPath, wslArguments, GetWindowsToolWorkingDirectory());
    }

    private static Dictionary<string, string> CreateWslHostEnvironment()
    {
        var environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        AddAllowedHostEnvironment(environment, "SystemRoot");
        AddAllowedHostEnvironment(environment, "WINDIR");
        AddAllowedHostEnvironment(environment, "ComSpec");
        AddAllowedHostEnvironment(environment, "TEMP");
        AddAllowedHostEnvironment(environment, "TMP");
        return environment;
    }

    private static void AddAllowedHostEnvironment(Dictionary<string, string> environment, string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        if (!string.IsNullOrWhiteSpace(value))
        {
            environment[name] = value;
        }
    }

    private static Task InvokeGitAsync(
        GitTool git,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        string failureMessage = "Git command failed.")
    {
        var invocation = CreateGitInvocation(git, arguments, workingDirectory);
        return InvokeToolAsync(
            invocation.FilePath,
            invocation.Arguments,
            invocation.WorkingDirectory,
            GetWslGitHostEnvironment(git),
            failureMessage,
            timeout: null,
            clearEnvironment: git.WslDistroName is not null,
            redirectStandardInput: git.WslDistroName is not null);
    }

    private static Task<string> InvokeGitTextAsync(
        GitTool git,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        string failureMessage)
    {
        var invocation = CreateGitInvocation(git, arguments, workingDirectory);
        return InvokeToolTextAsync(
            invocation.FilePath,
            invocation.Arguments,
            invocation.WorkingDirectory,
            failureMessage,
            GetWslGitHostEnvironment(git),
            clearEnvironment: git.WslDistroName is not null,
            redirectStandardInput: git.WslDistroName is not null);
    }

    private static async Task<string?> TryInvokeGitTextAsync(
        GitTool git,
        IReadOnlyList<string> arguments,
        string workingDirectory)
    {
        var invocation = CreateGitInvocation(git, arguments, workingDirectory);
        return await TryInvokeToolTextAsync(
            invocation.FilePath,
            invocation.Arguments,
            invocation.WorkingDirectory,
            GetWslGitHostEnvironment(git),
            clearEnvironment: git.WslDistroName is not null,
            redirectStandardInput: git.WslDistroName is not null).ConfigureAwait(false);
    }

    private static IReadOnlyDictionary<string, string>? GetWslGitHostEnvironment(GitTool git)
    {
        return git.WslDistroName is null ? null : CreateWslHostEnvironment();
    }

    private static ToolInvocation CreateGitInvocation(GitTool git, IReadOnlyList<string> arguments, string workingDirectory)
    {
        if (git.WslDistroName is null)
        {
            return new ToolInvocation(git.FilePath, arguments, workingDirectory);
        }

        var gitArguments = new List<string>
        {
            "--distribution",
            git.WslDistroName,
            "--cd",
            GetGitWorkingDirectory(git, workingDirectory),
            "--exec",
            "git",
        };
        gitArguments.AddRange(arguments);

        return new ToolInvocation(git.FilePath, gitArguments, GetWindowsToolWorkingDirectory());
    }

    private static string GetGitWorkingDirectory(GitTool git, string workingDirectory)
    {
        if (git.WslDistroName is null)
        {
            return workingDirectory;
        }

        var windowsRepoRoot = git.WindowsRepoRoot
            ?? throw new ToolFailureException("WSL git invocation is missing the Windows repository root.");
        var linuxRepoRoot = git.LinuxRepoRoot
            ?? throw new ToolFailureException("WSL git invocation is missing the Linux repository root.");

        var relativePath = Path.GetRelativePath(windowsRepoRoot, Path.GetFullPath(workingDirectory));
        if (relativePath == ".")
        {
            return linuxRepoRoot;
        }

        if (Path.IsPathRooted(relativePath)
            || relativePath == ".."
            || relativePath.StartsWith(@"..\", StringComparison.Ordinal)
            || relativePath.StartsWith("../", StringComparison.Ordinal))
        {
            throw new ToolFailureException($"Unable to map git working directory '{workingDirectory}' under WSL repo root '{windowsRepoRoot}'.");
        }

        return CombineLinuxPath(linuxRepoRoot, relativePath.Replace('\\', '/'));
    }

    private static string CombineLinuxPath(string root, string relativePath)
    {
        var trimmedRoot = root.TrimEnd('/');
        var trimmedRelative = relativePath.Trim('/');
        if (string.IsNullOrEmpty(trimmedRoot))
        {
            return $"/{trimmedRelative}";
        }

        return string.IsNullOrEmpty(trimmedRelative) ? trimmedRoot : $"{trimmedRoot}/{trimmedRelative}";
    }

    private static string GetWindowsToolWorkingDirectory()
    {
        var systemDirectory = Environment.GetFolderPath(Environment.SpecialFolder.System);
        if (!string.IsNullOrWhiteSpace(systemDirectory) && Directory.Exists(systemDirectory))
        {
            return systemDirectory;
        }

        var windowsDirectory = WindowsRootForTesting?.Invoke() ?? Environment.GetEnvironmentVariable("WINDIR") ?? Environment.GetEnvironmentVariable("SystemRoot");
        if (!string.IsNullOrWhiteSpace(windowsDirectory))
        {
            var fallbackSystemDirectory = Path.Combine(windowsDirectory, "System32");
            if (Directory.Exists(fallbackSystemDirectory))
            {
                return fallbackSystemDirectory;
            }

            if (Directory.Exists(windowsDirectory))
            {
                return windowsDirectory;
            }
        }

        return Path.GetTempPath();
    }

    private static async Task<ProcessResult> RunProcessAsync(
        string filePath,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        IReadOnlyDictionary<string, string>? environment,
        bool streamOutput,
        TimeSpan? timeout,
        bool clearEnvironment,
        bool redirectStandardInput)
    {
        var request = new ProcessRequest(filePath, arguments.ToArray(), workingDirectory, environment is null ? null : new Dictionary<string, string>(environment), streamOutput, timeout, clearEnvironment, redirectStandardInput);
        if (ProcessRunnerForTesting is not null)
        {
            return await ProcessRunnerForTesting(request).ConfigureAwait(false);
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = filePath,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = redirectStandardInput,
            CreateNoWindow = true,
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        if (clearEnvironment)
        {
            startInfo.Environment.Clear();
        }

        if (environment is not null)
        {
            foreach (var pair in environment)
            {
                startInfo.Environment[pair.Key] = pair.Value;
            }
        }

        using var process = new Process { StartInfo = startInfo };
        try
        {
            process.Start();
            if (redirectStandardInput)
            {
                process.StandardInput.Close();
            }
        }
        catch (Exception exception)
        {
            throw new ToolFailureException($"Unable to start command: {FormatCommand(filePath, arguments)}", exception);
        }

        var stdoutTask = CaptureProcessOutputAsync(process.StandardOutput, streamOutput ? Console.Out : null);
        var stderrTask = CaptureProcessOutputAsync(process.StandardError, streamOutput ? Console.Error : null);
        using var cancellation = timeout is null ? null : new CancellationTokenSource(timeout.Value);
        try
        {
            await process.WaitForExitAsync(cancellation?.Token ?? CancellationToken.None).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            TryKillProcess(process);
            throw new ToolFailureException($"Timed out after {timeout} waiting for command: {FormatCommand(filePath, arguments)}");
        }
        var stdout = await stdoutTask.ConfigureAwait(false);
        var stderr = await stderrTask.ConfigureAwait(false);
        return new ProcessResult(process.ExitCode, stdout, stderr);
    }

    private static async Task<string> CaptureProcessOutputAsync(StreamReader reader, TextWriter? streamTo)
    {
        var builder = new StringBuilder();
        while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
        {
            if (streamTo is not null)
            {
                await streamTo.WriteLineAsync(line).ConfigureAwait(false);
            }

            AppendLimited(builder, line);
            AppendLimited(builder, Environment.NewLine);
        }

        return builder.ToString();
    }

    private static void TryKillProcess(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
        }
    }

    private static void AppendLimited(StringBuilder builder, string value)
    {
        if (builder.Length >= CapturedProcessOutputLimit)
        {
            return;
        }

        var remaining = CapturedProcessOutputLimit - builder.Length;
        builder.Append(value.AsSpan(0, Math.Min(value.Length, remaining)));
    }

    private static void FailTool(
        string failureMessage,
        string filePath,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        ProcessResult result)
    {
        var hint = string.Equals(Path.GetFileNameWithoutExtension(filePath), "git", StringComparison.OrdinalIgnoreCase)
            ? GetGitFailureHint(result.CombinedOutput, workingDirectory)
            : string.Empty;
        Fail($"{failureMessage} Exit code: {result.ExitCode}. Command: {FormatCommand(filePath, arguments)}. Output: {result.CombinedOutput.Trim()}{hint}");
    }

    private static string GetGitFailureHint(string output, string workingDirectory)
    {
        if (!output.Contains("detected dubious ownership", StringComparison.OrdinalIgnoreCase))
        {
            return string.Empty;
        }

        return $"{Environment.NewLine}Git rejected this checkout as dubious ownership from the current host. If you trust this checkout, run:{Environment.NewLine}  git config --global --add safe.directory \"{NormalizeForGitHint(workingDirectory)}\"";
    }

    private static string NormalizeForGitHint(string path)
    {
        return Path.GetFullPath(path).Replace('\\', '/');
    }

    private static string FormatCommand(string filePath, IEnumerable<string> arguments)
    {
        return string.Join(" ", new[] { QuoteArgument(filePath) }.Concat(arguments.Select(QuoteArgument)));
    }

    private static string QuoteArgument(string argument)
    {
        return argument.Any(char.IsWhiteSpace) || argument.Contains('"', StringComparison.Ordinal)
            ? $"\"{argument.Replace("\"", "\\\"")}\""
            : argument;
    }

    private static string GetFileSha256(string path)
    {
        if (!File.Exists(path))
        {
            Fail($"Expected file does not exist: '{path}'.");
        }

        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static string GetStringSha256(string text)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    private static bool PathsEquivalent(string left, string right)
    {
        return string.Equals(ConvertToComparablePath(left), ConvertToComparablePath(right), StringComparison.Ordinal);
    }

    private static bool GitPathsEquivalent(GitTool git, string left, string right)
    {
        if (git.WslDistroName is not null)
        {
            return string.Equals(ConvertToComparableLinuxPath(left), ConvertToComparableLinuxPath(right), StringComparison.Ordinal);
        }

        return PathsEquivalent(left, right);
    }

    private static string ConvertToComparableLinuxPath(string path)
    {
        return path.Trim().Replace('\\', '/').TrimEnd('/');
    }

    private static string ConvertToComparablePath(string path)
    {
        var fullPath = Path.GetFullPath(path.Trim());
        if (OperatingSystem.IsWindows())
        {
            fullPath = TryConvertMappedDriveToUnc(fullPath);
        }

        return fullPath.Replace('\\', '/').TrimEnd('/').ToLowerInvariant();
    }

    private static string TryConvertMappedDriveToUnc(string fullPath)
    {
        var root = Path.GetPathRoot(fullPath);
        if (string.IsNullOrWhiteSpace(root) || root.Length < 2 || root[1] != ':')
        {
            return fullPath;
        }

        var drive = root[..2];
        var buffer = new StringBuilder(512);
        var length = buffer.Capacity;
        if (WNetGetConnection(drive, buffer, ref length) != 0)
        {
            return fullPath;
        }

        var relative = fullPath[root.Length..].TrimStart('\\', '/');
        return Path.Combine(buffer.ToString(), relative);
    }

    private static void WriteStep(string message)
    {
        Console.WriteLine($"[OpenCode dev sidecar] {message}");
    }

    private static void Fail(string message)
    {
        throw new ToolFailureException(message);
    }

    private static void PrintUsage()
    {
        Console.WriteLine("""
OpenCodeAvalonia.SidecarEnsure

Ensures the repo-recorded current-RID OpenCode dev sidecar is built, cached, provenance-stamped, and copied app-local.

Usage:
  dotnet OpenCodeAvalonia.SidecarEnsure.dll --target-dir <sample-output-dir> [--configuration Debug] [--repo-root <path>] [--dev-version <version>] [--force]
  dotnet OpenCodeAvalonia.SidecarEnsure.dll --target-dir <app-output-dir> --managed-wsl-package-only [--managed-wsl-package-source <linux-opencode-executable>] [--managed-wsl-build-distro <UbuntuName>] [--repo-root <path>] [--dev-version <version>]

Options:
  --target-dir                   Required app output directory.
  --configuration                Build configuration recorded in the sidecar identity. Defaults to Debug.
  --repo-root                    Repository root. If omitted, the tool searches upward for OpenCodeAvalonia.sln.
  --dev-version                  Custom sidecar version. Defaults to OPENCODE_AVALONIA_DEV_SIDECAR_VERSION or 1.16.2-avalonia.dev.
  --force                        Rebuild even when cache stamp and executable hash are current.
  --include-managed-wsl-package  Also emit runtimes/linux-x64/native archive/manifest for packaged Ubuntu WSL use.
  --managed-wsl-package-only     Emit only the packaged Ubuntu WSL linux-x64 archive/manifest.
  --managed-wsl-package-source   Trusted raw Linux-x64 opencode executable source to package. Archive sources are rejected. If omitted, the stamped repo-local linux-x64 dev cache is reused or auto-built from WSL build tools.
  --managed-wsl-build-distro     Ubuntu WSL 2 distro to use for auto-building the default linux-x64 package source. If omitted, the WSL checkout distro, default Ubuntu, or sole Ubuntu distro is selected conservatively.
""");
    }

    [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
    private static extern int WNetGetConnection(string localName, StringBuilder remoteName, ref int length);
}

internal sealed record CommandLineOptions(
    string TargetDir,
    string Configuration,
    bool Force,
    bool IncludeManagedWslPackage,
    bool ManagedWslPackageOnly,
    string? ManagedWslPackageSource,
    string? ManagedWslBuildDistro,
    string? RepoRoot,
    string? DevVersion,
    bool ShowHelp)
{
    public static CommandLineOptions Parse(IReadOnlyList<string> args)
    {
        string? targetDir = null;
        var configuration = "Debug";
        var force = false;
        var includeManagedWslPackage = false;
        var managedWslPackageOnly = false;
        string? managedWslPackageSource = null;
        string? managedWslBuildDistro = null;
        var managedWslBuildDistroSource = "--managed-wsl-build-distro";
        string? repoRoot = null;
        string? devVersion = null;

        for (var index = 0; index < args.Count; index++)
        {
            var arg = args[index];
            switch (arg)
            {
                case "--help":
                case "-h":
                    return new CommandLineOptions(string.Empty, configuration, force, includeManagedWslPackage, managedWslPackageOnly, managedWslPackageSource, managedWslBuildDistro, repoRoot, devVersion, ShowHelp: true);
                case "--target-dir":
                    targetDir = ReadRequiredValue(args, ref index, arg);
                    break;
                case "--configuration":
                    configuration = ReadRequiredValue(args, ref index, arg);
                    break;
                case "--repo-root":
                    repoRoot = ReadRequiredValue(args, ref index, arg);
                    break;
                case "--dev-version":
                    devVersion = ReadRequiredValue(args, ref index, arg);
                    break;
                case "--force":
                    force = true;
                    break;
                case "--include-managed-wsl-package":
                    includeManagedWslPackage = true;
                    break;
                case "--managed-wsl-package-only":
                    managedWslPackageOnly = true;
                    break;
                case "--managed-wsl-package-source":
                    managedWslPackageSource = ReadRequiredValue(args, ref index, arg);
                    break;
                case "--managed-wsl-build-distro":
                    managedWslBuildDistro = ReadRequiredValue(args, ref index, arg);
                    managedWslBuildDistroSource = arg;
                    break;
                default:
                    throw new ToolFailureException($"Unknown argument '{arg}'. Use --help for usage.");
            }
        }

        if (string.IsNullOrWhiteSpace(targetDir))
        {
            throw new ToolFailureException("Missing required argument --target-dir <path>. Use --help for usage.");
        }

        if (string.IsNullOrWhiteSpace(configuration))
        {
            throw new ToolFailureException("--configuration must not be empty.");
        }

        if (managedWslPackageOnly)
        {
            includeManagedWslPackage = true;
        }

        if (string.IsNullOrWhiteSpace(managedWslBuildDistro) && includeManagedWslPackage)
        {
            var environmentDistro = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_MANAGED_WSL_BUILD_DISTRO");
            if (!string.IsNullOrWhiteSpace(environmentDistro))
            {
                managedWslBuildDistro = environmentDistro;
                managedWslBuildDistroSource = "OPENCODE_AVALONIA_MANAGED_WSL_BUILD_DISTRO";
            }
        }

        managedWslBuildDistro = NormalizeManagedWslBuildDistroName(managedWslBuildDistro, managedWslBuildDistroSource);

        return new CommandLineOptions(targetDir, configuration, force, includeManagedWslPackage, managedWslPackageOnly, managedWslPackageSource, managedWslBuildDistro, repoRoot, devVersion, ShowHelp: false);
    }

    private static string? NormalizeManagedWslBuildDistroName(string? distroName, string sourceName)
    {
        if (string.IsNullOrWhiteSpace(distroName))
        {
            return null;
        }

        var normalized = distroName.Trim();
        if (!Program.IsUbuntuDistroName(normalized))
        {
            throw new ToolFailureException($"{sourceName} must be Ubuntu or Ubuntu-* with an optional suffix containing only ASCII letters, digits, dot, underscore, or hyphen.");
        }

        return normalized;
    }

    private static string ReadRequiredValue(IReadOnlyList<string> args, ref int index, string optionName)
    {
        if (index + 1 >= args.Count || args[index + 1].StartsWith("--", StringComparison.Ordinal))
        {
            throw new ToolFailureException($"{optionName} requires a value.");
        }

        index++;
        return args[index];
    }
}

internal sealed record SidecarLayout(string DistName, string AssetName, string ExecutableName);

internal sealed record SidecarIdentityState(SidecarIdentity Identity, string IdentityHash);

internal sealed record SidecarIdentity(
    int SchemaVersion,
    string DevVersion,
    string RuntimeIdentifier,
    string Configuration,
    string ParentGitlink,
    string UpstreamCommit,
    string UpstreamPackageVersion,
    string DistName,
    string ExecutableName,
    string InstallCommand,
    string BuildCommand,
    SidecarIdentityInputs Inputs);

internal sealed record SidecarIdentityInputs(
    string RootPackageJsonSha256,
    string OpencodePackageJsonSha256,
    string BunLockSha256,
    string UpstreamBuildScriptSha256,
    string EnsureScriptSha256,
    string EnsureToolProjectSha256);

internal sealed record ToolStamp(string GitPath, string BunPath, string BunVersion, string? WslExecutablePath = null, string? WslDistro = null);

internal sealed record CacheStamp(string Root, string ExecutablePath, string ExecutableSha256, string Version);

internal sealed record CacheSidecarStamp(
    int SchemaVersion,
    string GeneratedAtUtc,
    string IdentityHash,
    SidecarIdentity Identity,
    ToolStamp Tools,
    CacheStamp Cache);

internal sealed record WindowsBuildWorkspaceStamp(
    int SchemaVersion,
    string WrittenAtUtc,
    string IdentityHash,
    string ParentGitlink,
    string UpstreamCommit,
    string SourceRoot,
    string ExcludedNamesVersion,
    string[] ExcludedNames);

internal sealed record WslDistroInfo(string Name, bool IsDefault, int Version);

internal sealed record GitTool(
    string FilePath,
    string DisplayPath,
    string? WslDistroName,
    string? WindowsRepoRoot,
    string? LinuxRepoRoot);

internal sealed record ToolInvocation(string FilePath, IReadOnlyList<string> Arguments, string WorkingDirectory);

internal sealed record WslBunTool(string Path, string Version);

internal sealed record WindowsBunBuildWorkspace(string BuildRoot, bool WasReusedWindowsLocalWorkspace);

internal sealed record ProcessRequest(
    string FilePath,
    IReadOnlyList<string> Arguments,
    string WorkingDirectory,
    IReadOnlyDictionary<string, string>? Environment,
    bool StreamOutput,
    TimeSpan? Timeout,
    bool ClearEnvironment,
    bool RedirectStandardInput);

internal sealed record ProcessResult(int ExitCode, string StandardOutput, string StandardError)
{
    public string CombinedOutput => string.Concat(StandardOutput, StandardError);
}

internal sealed class ToolFailureException : Exception
{
    public ToolFailureException(string message)
        : base(message)
    {
    }

    public ToolFailureException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
