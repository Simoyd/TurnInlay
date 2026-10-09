using System.ComponentModel;
using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace OpenCodeAvalonia.SidecarEnsure;

internal static class Program
{
    private const string AuthoritativeSidecarWorkspacePath = "packages/opencode";
    private const string DefaultDevVersion = "1.18.31-avalonia.dev";
    private const string ExpectedForkSourceCommit = "86706faf99be0d88087172eb833a4a652208ee80";
    private const string StampFileName = "opencode-dev-sidecar.stamp.json";
    private const string AuthorityFilePrefix = "opencode-dev-sidecar.";
    private const string AuthorityFileSuffix = ".authority.json";
    private const string ManagedWslPackageManifestFileName = "opencode-wsl-sidecar.manifest.json";
    private const string ManagedWslRuntimeIdentifier = "linux-x64";
    private const int ManagedWslPackageManifestSchemaVersion = 2;
    private const int StampSchemaVersion = 1;
    private const int CapturedProcessStreamOutputLimit = 32 * 1024;
    private const int CapturedProcessTotalOutputLimit = 64 * 1024;
    private const int DiagnosticProcessOutputLimit = 4 * 1024;
    private const int DiagnosticProcessLineLimit = 512;
    private const string TruncatedOutputMarker = "[output truncated]";
    private const int EnsureLockTimeoutSeconds = 300;
    private const int MaxManagedWslArchiveEntryCount = 32;
    private const long MaxManagedWslArchiveUncompressedBytes = 512L * 1024L * 1024L;
    private const int ToolProbeTimeoutSeconds = 30;
    private const int WslSourceExportTimeoutSeconds = 180;
    private const int WslBuildTimeoutSeconds = 1200;
    private const int WslValidationTimeoutSeconds = 60;
    private const int ManagedWslBuildTransientRetryCount = 2;

    private static readonly JsonSerializerOptions CompactJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    internal static Func<ProcessRequest, Task<ProcessResult>>? ProcessRunnerForTesting { get; set; }

    internal static Func<ProcessRequest, string, Task<byte[]>>? ExactGitObjectReaderForTesting { get; set; }

    internal static Action<string>? BeforeWindowsInstallStateCleanupForTesting { get; set; }

    internal static Action<string>? AfterTrackedArchiveValidationForTesting { get; set; }

    internal static Action<string>? BeforeNormalizedArchiveValidationForTesting { get; set; }

    internal static Action<string>? AfterNormalizedArchiveValidationForTesting { get; set; }

    internal static Func<string>? CurrentRuntimeIdentifierForTesting { get; set; }

    internal static Func<bool>? IsWindowsHostForTesting { get; set; }

    internal static Func<string>? TempPathForTesting { get; set; }

    internal static Func<string?>? WindowsRootForTesting { get; set; }

    internal static Func<string, bool>? WslExecutableExistsForTesting { get; set; }

    internal static Func<string, (string DistroName, string LinuxRepoRoot)?>? WslCheckoutForTesting { get; set; }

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
            WriteTopLevelFailure(
                exception.DiagnosticStage,
                exception.Category,
                exception.GetType().Name,
                exception.ExitCode,
                SanitizeDiagnosticText(exception.Message, exception.SensitiveValues));
            return 1;
        }
        catch (Exception exception)
        {
            var safeMessage = SanitizeDiagnosticText(exception.Message);
            WriteTopLevelFailure("sidecar-ensure", "unexpected-failure", exception.GetType().Name, null, safeMessage);
            return 1;
        }
    }

    private static void WriteTopLevelFailure(string stage, string category, string type, int? exitCode, string message)
    {
        var exitCodeText = exitCode is null ? string.Empty : $" exitCode={exitCode.Value}";
        Console.Error.WriteLine($"[OpenCode dev sidecar] stage={SanitizeMetadata(stage, "sidecar-ensure")} category={SanitizeMetadata(category, "failure")} type={SanitizeMetadata(type, "Exception")}{exitCodeText}: {message}");
    }

    private static string SanitizeMetadata(string value, string fallback) =>
        !string.IsNullOrWhiteSpace(value) && value.All(static character => char.IsAsciiLetterOrDigit(character) || character is '-' or '.' or '_')
            ? value
            : fallback;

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
                if (IsAppLocalStampCurrent(appLocalStampPath, appLocalExecutable, cheapIdentity)
                    && IsTrustedAuthorityCurrent(targetDirectory, rid, devVersion, ExpectedForkSourceCommit, appLocalExecutable))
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
            Fail($"upstream/opencode HEAD '{upstreamCommit}' does not match the gitlink recorded by parent HEAD '{parentGitlink}'. If the upstream commit is the intended clean local candidate, commit the updated parent gitlink locally before building; remote publication is not required. Otherwise run git submodule update --init upstream/opencode.");
        }

        var buildInputProof = await CreateStrictSidecarBuildInputProofAsync(
            git,
            repoRoot,
            upstreamRoot,
            rid,
            layout,
            devVersion,
            options.Configuration,
            parentGitlink,
            upstreamCommit).ConfigureAwait(false);
        var identity = buildInputProof.IdentityState;

        if (!options.Force
            && IsAppLocalStampCurrent(appLocalStampPath, appLocalExecutable, identity)
            && IsTrustedAuthorityCurrent(targetDirectory, rid, devVersion, identity.Identity.ParentGitlink, appLocalExecutable))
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

        var bunWorkspace = await CopyUpstreamForWindowsBunBuildAsync(repoRoot, upstreamRoot, buildInputProof, options.Force, git).ConfigureAwait(false);
        var bunBuildRoot = bunWorkspace.BuildRoot;
        var bunPackageRoot = Path.Combine(bunBuildRoot, "packages", "opencode");
        var bunPath = ResolveBunCommandPath();
        var bunVersion = await InvokeToolTextAsync(bunPath, ["--version"], repoRoot, "Unable to run bun --version.").ConfigureAwait(false);
        WriteStep($"Building dev sidecar for {rid} from upstream commit {upstreamCommit} with Bun {bunVersion}.");

        try
        {
            await RunCurrentRidBunBuildAsync(bunPath, bunWorkspace, bunPackageRoot, devVersion, buildInputProof).ConfigureAwait(false);
        }
        catch (ToolFailureException failure) when (bunWorkspace.WasReusedWindowsLocalWorkspace)
        {
            WriteStep($"Reused Windows-local Bun build workspace may be stale or corrupt after Bun install/build failed; refreshing once and retrying: {bunBuildRoot}");
            var firstFailure = failure;
            bunWorkspace = await RefreshWindowsBunBuildWorkspaceAsync(
                repoRoot,
                upstreamRoot,
                buildInputProof,
                git,
                "after a reused workspace install/build failure").ConfigureAwait(false);
            bunBuildRoot = bunWorkspace.BuildRoot;
            bunPackageRoot = Path.Combine(bunBuildRoot, "packages", "opencode");

            try
            {
                await RunCurrentRidBunBuildAsync(bunPath, bunWorkspace, bunPackageRoot, devVersion, buildInputProof).ConfigureAwait(false);
            }
            catch (ToolFailureException retryFailure)
            {
                throw new ToolFailureException(
                    $"Bun install or build failed after refreshing the reused Windows-local Bun build workspace. The refresh was attempted once. First failure: {firstFailure.Message} Retry failure: {retryFailure.Message}",
                    retryFailure.DiagnosticStage,
                    retryFailure.Category,
                    retryFailure.ExitCode,
                    retryFailure,
                    firstFailure.SensitiveValues.Concat(retryFailure.SensitiveValues));
            }
        }

        var builtExecutable = Path.Combine(bunPackageRoot, "dist", layout.DistName, "bin", layout.ExecutableName);
        if (!File.Exists(builtExecutable))
        {
            Fail($"The OpenCode build completed but did not produce the exact expected current-RID custom sidecar executable '{builtExecutable}'. Official or wrong-RID sidecars are not accepted as fallbacks.");
        }

        EnsureExecutablePermission(builtExecutable);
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
            Cache: new CacheStamp(Root: cacheRoot, ExecutablePath: cacheExecutable, ExecutableSha256: cacheHash, Version: devVersion));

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

        PinnedPackageSource pinnedPackageSource;
        try
        {
            pinnedPackageSource = PinnedPackageSource.Open(packageSource.ExecutablePath);
        }
        catch (Exception exception) when (exception is not ToolFailureException)
        {
            throw new ToolFailureException(
                "Unable to pin the managed WSL sidecar package source.",
                "managed-wsl-package-creation",
                "package-creation-failure",
                innerException: exception);
        }

        using (pinnedPackageSource)
        {
            if (!options.Force
                && IsManagedWslAppOutputPackageCurrent(
                    manifestPath,
                    archivePath,
                    pinnedPackageSource,
                    packageSource,
                    layout,
                    devVersion,
                    parentGitlink,
                    out var validatedExecutableSha256))
            {
                WriteTrustedAuthority(
                    targetDirectory,
                    ManagedWslRuntimeIdentifier,
                    devVersion,
                    parentGitlink,
                    validatedExecutableSha256);
                WriteStep($"Managed Ubuntu WSL {ManagedWslRuntimeIdentifier} package is current: {archivePath}");
                return;
            }

            Directory.CreateDirectory(packageDirectory);

            string executableSha256;
            try
            {
                executableSha256 = PackageManagedWslArchive(pinnedPackageSource, archivePath, layout);
            }
            catch (Exception exception) when (exception is not ToolFailureException)
            {
                throw new ToolFailureException(
                    "Unable to create the managed WSL sidecar package archive.",
                    "managed-wsl-package-creation",
                    "package-creation-failure",
                    innerException: exception);
            }
            var archiveSha256 = GetFileSha256(archivePath);
            WriteManagedWslPackageManifest(manifestPath, layout, devVersion, parentGitlink, archiveSha256, executableSha256, packageSource.Provenance);
            WriteTrustedAuthority(targetDirectory, ManagedWslRuntimeIdentifier, devVersion, parentGitlink, executableSha256);
            WriteStep($"Packaged managed Ubuntu WSL {ManagedWslRuntimeIdentifier} sidecar: {archivePath}");
            WriteStep($"Wrote managed Ubuntu WSL sidecar manifest: {manifestPath}");
        }
    }

    private static void ValidateManagedWslPackageVersion(string version)
    {
        if (string.Equals(version, DefaultDevVersion, StringComparison.Ordinal))
        {
            return;
        }

        Fail($"Managed WSL sidecar package version '{version}' is not the repo-selected exact dev sidecar version '{DefaultDevVersion}'.");
    }

    private static async Task<ManagedWslPackageSource> ResolveManagedWslPackageSourceAsync(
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

    private static ManagedWslPackageSource ResolveExplicitManagedWslPackageSource(string explicitSource)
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

        return new ManagedWslPackageSource(source, ManagedWslPackageBuildProvenance.ExplicitPrebuilt());
    }

    private static async Task<ManagedWslPackageSource> EnsureDefaultManagedWslPackageSourceAsync(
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
                return CreateNormalizedManagedWslPackageSource(cacheExecutable, cheapIdentity);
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

        var buildInputProof = await CreateStrictSidecarBuildInputProofAsync(
            git,
            repoRoot,
            upstreamRoot,
            ManagedWslRuntimeIdentifier,
            layout,
            devVersion,
            options.Configuration,
            parentGitlink,
            parentGitlink).ConfigureAwait(false);
        var identity = buildInputProof.IdentityState;

        if (!options.Force && IsCacheStampCurrent(stampPath, cacheExecutable, identity))
        {
            WriteStep($"Stamped managed WSL sidecar cache is current for {ManagedWslRuntimeIdentifier}: {cacheExecutable}");
            return CreateNormalizedManagedWslPackageSource(cacheExecutable, identity);
        }

        if (!IsWindowsHost())
        {
            Fail($"Managed WSL {ManagedWslRuntimeIdentifier} default sidecar cache is missing or stale at '{cacheExecutable}', and automatic WSL Linux sidecar builds are available only from the Windows launcher host. Run run-windows.cmd/debug-windows.cmd on Windows with WSL build tools installed, or provide --managed-wsl-package-source for source tests.");
        }

        await BuildDefaultManagedWslPackageSourceAsync(options, repoRoot, git, upstreamRoot, layout, buildInputProof, cacheRoot, cacheNativeDirectory, cacheExecutable, stampPath).ConfigureAwait(false);
        if (!IsCacheStampCurrent(stampPath, cacheExecutable, identity))
        {
            Fail($"The managed WSL {ManagedWslRuntimeIdentifier} auto-build completed, but the default cache stamp or executable hash is not current at '{cacheExecutable}'.");
        }

        return CreateNormalizedManagedWslPackageSource(cacheExecutable, identity);
    }

    private static ManagedWslPackageSource CreateNormalizedManagedWslPackageSource(string executablePath, SidecarIdentityState identity) =>
        new(executablePath, ManagedWslPackageBuildProvenance.NormalizedSelectedSource(identity.IdentityHash, identity.Identity.Normalization));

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
            Fail($"upstream/opencode HEAD '{upstreamCommit}' does not match the gitlink recorded by parent HEAD '{parentGitlink}'. If the upstream commit is the intended clean local candidate, commit the updated parent gitlink locally before building; remote publication is not required. Otherwise run git submodule update --init upstream/opencode.");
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
            return CreateSidecarBuildInputProof(
                repoRoot,
                upstreamRoot,
                ManagedWslRuntimeIdentifier,
                layout,
                devVersion,
                configuration,
                parentGitlink,
                parentGitlink).IdentityState;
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
        SidecarBuildInputProof buildInputProof,
        string cacheRoot,
        string cacheNativeDirectory,
        string cacheExecutable,
        string stampPath)
    {
        var identity = buildInputProof.IdentityState;
        var wslPath = ResolveWslExecutablePath();
        var distros = await ListWslDistrosAsync(wslPath).ConfigureAwait(false);
        var selectedDistro = await SelectManagedWslBuildDistroAsync(wslPath, distros, options.ManagedWslBuildDistro, git.WslDistroName).ConfigureAwait(false);
        var cacheHome = await ResolveWslCacheHomeAsync(wslPath, selectedDistro).ConfigureAwait(false);
        var checkoutIdentity = await CreateWindowsBuildWorkspaceIdentityAsync(repoRoot, git).ConfigureAwait(false);
        var workspaceKey = GetStringSha256(LengthDelimited("managed-wsl-workspace-v1", checkoutIdentity.Discriminator, identity.IdentityHash));
        var workspaceRoot = CombineLinuxPath(CombineLinuxPath(cacheHome, "opencodeavalonia"), $"dev-builds/{workspaceKey[..32]}");
        workspaceRoot = await ValidateCanonicalWslLinuxPathAsync(wslPath, selectedDistro, workspaceRoot).ConfigureAwait(false);
        var sourceRoot = CombineLinuxPath(workspaceRoot, "source");
        var packageRoot = CombineLinuxPath(sourceRoot, "packages/opencode");
        var outputRoot = CombineLinuxPath(workspaceRoot, "output");
        var builtExecutable = CombineLinuxPath(CombineLinuxPath(packageRoot, "dist"), $"{layout.DistName}/bin/{layout.ExecutableName}");

        var sourceArchive = await ExportAndNormalizeTrackedUpstreamSourceArchiveAsync(
            repoRoot,
            git,
            upstreamRoot,
            buildInputProof,
            checkoutIdentity.Discriminator).ConfigureAwait(false);
        try
        {
            var linuxSourceArchive = await MapWindowsPathForWslAsync(wslPath, selectedDistro, git, sourceArchive.Path).ConfigureAwait(false);
            await PrepareWslBuildWorkspaceAsync(wslPath, selectedDistro, workspaceRoot, sourceRoot, outputRoot, linuxSourceArchive, sourceArchive.Sha256, buildInputProof).ConfigureAwait(false);
        }
        finally
        {
            File.Delete(sourceArchive.Path);
        }

        // Tool probing is deliberately after exact-object archive normalization and
        // WSL-local materialized-byte verification. No Bun process may cross that gate.
        var bunTool = await ResolveWslBunToolAsync(wslPath, selectedDistro, upstreamRoot).ConfigureAwait(false);

        WriteStep($"Building managed WSL {ManagedWslRuntimeIdentifier} sidecar in distro '{selectedDistro}' under a validated WSL-local cache.");
        await InvokeWslAsync(
            wslPath,
            selectedDistro,
            ["--cd", sourceRoot, "--exec", bunTool.Path, "install", "--frozen-lockfile", "--ignore-scripts"],
            TimeSpan.FromSeconds(WslBuildTimeoutSeconds),
            "Bun dependency install failed inside the managed WSL build workspace.",
            redactDisplay: true,
            diagnosticStage: "managed-wsl-bun-install").ConfigureAwait(false);
        await InvokeManagedWslBuildWithTransientRetryAsync(
            wslPath,
            selectedDistro,
            ["--cd", packageRoot, "--exec", "/bin/sh", "-lc", "set -eu; bun_dir=${2%/*}; if [ -z \"$bun_dir\" ]; then bun_dir=/; elif [ \"$bun_dir\" = \"$2\" ]; then bun_dir=.; fi; PATH=\"$bun_dir${PATH:+:$PATH}\"; export PATH; OPENCODE_VERSION=\"$1\" \"$2\" run build --single --baseline --skip-install", "oca-managed-wsl-build", identity.Identity.DevVersion, bunTool.Path],
            TimeSpan.FromSeconds(WslBuildTimeoutSeconds)).ConfigureAwait(false);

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
            Cache: new CacheStamp(Root: cacheRoot, ExecutablePath: cacheExecutable, ExecutableSha256: cacheHash, Version: identity.Identity.DevVersion));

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
                    "OpenCode managed WSL linux-x64 sidecar build failed.",
                    redactDisplay: true,
                    diagnosticStage: "managed-wsl-bun-build").ConfigureAwait(false);
                return;
            }
            catch (ToolFailureException exception) when (IsTransientManagedWslBuildFailure(exception.Message) && attempt < ManagedWslBuildTransientRetryCount)
            {
                firstTransientFailure ??= exception;
                WriteStep($"OpenCode managed WSL sidecar build hit a transient package or network failure; retrying attempt {attempt + 2} of {ManagedWslBuildTransientRetryCount + 1}.");
            }
            catch (ToolFailureException exception) when (firstTransientFailure is not null)
            {
                throw new ToolFailureException(
                    $"OpenCode managed WSL linux-x64 sidecar build failed after retrying transient package or network failures. First failure: {firstTransientFailure.Message} Final failure: {exception.Message}",
                    exception.DiagnosticStage,
                    exception.Category,
                    exception.ExitCode,
                    exception,
                    firstTransientFailure.SensitiveValues.Concat(exception.SensitiveValues));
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
        if (explicitDistro is not null)
        {
            if (!IsUbuntuDistroName(explicitDistro))
            {
                Fail("Explicit managed WSL build distro is not supported. This slice accepts only Ubuntu or Ubuntu-* distro names matching the exact ASCII suffix grammar.");
            }

            var normalized = await ValidateManagedWslBuildDistroAsync(wslPath, explicitDistro, distros, requireInstalled: true).ConfigureAwait(false);
            WriteStep($"Using explicit managed WSL build distro: {normalized}");
            return normalized;
        }

        if (checkoutDistro is not null)
        {
            if (!IsUbuntuDistroName(checkoutDistro))
            {
                Fail("WSL checkout distro must match exactly Ubuntu or Ubuntu-* with only ASCII letters, digits, dot, underscore, or hyphen in the non-empty suffix.");
            }

            var normalizedCheckoutDistro = checkoutDistro;
            try
            {
                var validCheckoutDistro = await ValidateManagedWslBuildDistroAsync(wslPath, normalizedCheckoutDistro, distros, requireInstalled: false).ConfigureAwait(false);
                WriteStep($"Using WSL checkout distro for managed WSL build: {validCheckoutDistro}");
                return validCheckoutDistro;
            }
            catch (ToolFailureException exception)
            {
                throw new ToolFailureException(
                    $"The WSL checkout distro cannot be used for managed WSL sidecar auto-build. {exception.Message}",
                    exception.DiagnosticStage,
                    exception.Category,
                    exception.ExitCode,
                    exception,
                    exception.SensitiveValues.Append(normalizedCheckoutDistro));
            }
        }

        ToolFailureException? finalValidationFailure = null;
        var defaultDistro = distros.SingleOrDefault(static distro => distro.IsDefault);
        var defaultValidation = defaultDistro is null
            ? new WslDistroValidation(null, null)
            : await TryValidateManagedWslBuildDistroAsync(wslPath, defaultDistro.Name, distros).ConfigureAwait(false);
        if (defaultValidation.DistroName is { } validDefaultDistro)
        {
            WriteStep($"Using default Ubuntu WSL distro for managed WSL build: {validDefaultDistro}");
            return validDefaultDistro;
        }
        finalValidationFailure = defaultValidation.Failure;

        var installedUbuntu = new List<string>();
        foreach (var distro in distros.Where(static distro => IsUbuntuDistroName(distro.Name) && distro.Version == 2))
        {
            var validation = await TryValidateManagedWslBuildDistroAsync(wslPath, distro.Name, distros).ConfigureAwait(false);
            if (validation.DistroName is { } validDistro)
            {
                installedUbuntu.Add(validDistro);
            }
            else if (validation.Failure is not null)
            {
                finalValidationFailure = validation.Failure;
            }
        }

        if (installedUbuntu.Count == 1)
        {
            WriteStep($"Using sole installed Ubuntu WSL 2 distro for managed WSL build: {installedUbuntu[0]}");
            return installedUbuntu[0];
        }

        const string selectionFailure = "Unable to select a managed WSL build distro. Provide --managed-wsl-build-distro <UbuntuName>, or configure one existing Ubuntu WSL 2 distro with a non-root default user. Debian/non-Ubuntu, WSL 1, root-default, and ambiguous multiple-Ubuntu selections are rejected.";
        if (finalValidationFailure is not null)
        {
            throw new ToolFailureException(
                $"{selectionFailure} Final validation failure: {finalValidationFailure.Message}",
                finalValidationFailure.DiagnosticStage,
                finalValidationFailure.Category,
                finalValidationFailure.ExitCode,
                finalValidationFailure,
                finalValidationFailure.SensitiveValues);
        }

        Fail(selectionFailure);
        return string.Empty;
    }

    private static async Task<WslDistroValidation> TryValidateManagedWslBuildDistroAsync(string wslPath, string distroName, IReadOnlyList<WslDistroInfo> distros)
    {
        try
        {
            return new WslDistroValidation(
                await ValidateManagedWslBuildDistroAsync(wslPath, distroName, distros, requireInstalled: false).ConfigureAwait(false),
                null);
        }
        catch (ToolFailureException exception)
        {
            return new WslDistroValidation(null, exception);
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
            $"Unable to resolve WSL-local cache home in distro '{distro}'.",
            redactDisplay: true,
            trimOuterWhitespace: false,
            diagnosticStage: "managed-wsl-path-validation").ConfigureAwait(false);
        return await ValidateCanonicalWslLinuxPathAsync(wslPath, distro, cacheHome).ConfigureAwait(false);
    }

    private static async Task<string> ValidateCanonicalWslLinuxPathAsync(string wslPath, string distro, string path)
    {
        if (!IsCanonicalAbsolutePosixPath(path))
        {
            Fail("Managed WSL sidecar auto-build requires a control-free canonical absolute POSIX path on a Linux filesystem.");
        }

        const string script = "set -eu; p=$1; canonical=$(realpath -m -- \"$p\") || exit 2; [ \"$canonical\" = \"$p\" ] || exit 3; probe=$canonical; while [ ! -e \"$probe\" ]; do next=${probe%/*}; [ -n \"$next\" ] || next=/; [ \"$next\" != \"$probe\" ] || exit 4; probe=$next; done; type=$(stat -f -c %T -- \"$probe\") || exit 5; case \"$type\" in drvfs|9p|fuse*|ntfs*|exfat|vfat) exit 6 ;; esac; printf '%s\\n%s' \"$canonical\" \"$type\"";
        var output = await InvokeWslTextAsync(
            wslPath,
            distro,
            ["--exec", "/bin/sh", "-lc", script, "oca-managed-wsl-path-proof", path],
            TimeSpan.FromSeconds(ToolProbeTimeoutSeconds),
            "Unable to prove that the managed WSL build path is canonical and backed by a Linux filesystem.",
            redactDisplay: true,
            diagnosticStage: "managed-wsl-path-validation").ConfigureAwait(false);
        var lines = output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length != 2 || !string.Equals(lines[0], path, StringComparison.Ordinal) || !IsCanonicalAbsolutePosixPath(lines[0]))
        {
            Fail("Managed WSL sidecar build path proof returned an invalid canonical path result.");
        }

        return lines[0];
    }

    private static bool IsCanonicalAbsolutePosixPath(string path)
    {
        if (string.IsNullOrEmpty(path)
            || path[0] != '/'
            || path.Contains('\\')
            || path.Contains('\0')
            || path.Any(char.IsControl)
            || (path.Length > 1 && path[^1] == '/'))
        {
            return false;
        }

        return path.Split('/').Skip(1).All(static segment => segment.Length > 0 && segment is not "." and not "..");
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
            $"Managed WSL sidecar auto-build requires Bun inside Ubuntu distro '{distro}'. Install the repo-selected WSL-side build tools there; this tool does not download or bootstrap Bun.",
            redactDisplay: true,
            diagnosticStage: "managed-wsl-bun-discovery").ConfigureAwait(false);
        var lines = output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var bunPath = lines.FirstOrDefault() ?? string.Empty;
        var actualBunVersion = lines.LastOrDefault() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(bunPath) || !bunPath.StartsWith("/", StringComparison.Ordinal))
        {
            Fail($"Managed WSL sidecar auto-build resolved an invalid Bun path in distro '{distro}'. Install Bun in PATH, $BUN_INSTALL/bin/bun, ~/.bun/bin/bun, /usr/local/bin/bun, or /usr/bin/bun.");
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

    private static async Task<ValidatedSourceArchive> ExportAndNormalizeTrackedUpstreamSourceArchiveAsync(
        string repoRoot,
        GitTool git,
        string upstreamRoot,
        SidecarBuildInputProof proof,
        string checkoutDiscriminator)
    {
        var archiveOwner = GetStringSha256(LengthDelimited("managed-wsl-source-archive-v1", checkoutDiscriminator));
        var archiveDirectory = Path.Combine(repoRoot, "artifacts", "opencode-sidecars", "dev", "source-archives", archiveOwner[..32]);
        EnsureOwnedDirectory(repoRoot, archiveDirectory);
        var nonce = Guid.NewGuid().ToString("N");
        var sourceArchivePath = Path.Combine(archiveDirectory, $"tracked-{nonce}.tar");
        var normalizedArchivePath = Path.Combine(archiveDirectory, $"normalized-{nonce}.tar");
        var gitArchivePath = git.WslDistroName is null ? sourceArchivePath : GetGitWorkingDirectory(git, sourceArchivePath);

        try
        {
            await InvokeGitAsync(
                git,
                ["archive", "--format=tar", "--output", gitArchivePath, proof.ParentGitlink],
                upstreamRoot,
                "Unable to export exact parent-gitlink tracked upstream/opencode source for managed WSL sidecar auto-build.",
                redactDisplay: true,
                diagnosticStage: "managed-wsl-archive-preparation").ConfigureAwait(false);
            if (!File.Exists(sourceArchivePath))
            {
                Fail("Git archive did not produce the exact parent-gitlink tracked-source export for managed WSL sidecar auto-build.");
            }

            var archiveSha256 = NormalizeTrackedSourceArchive(sourceArchivePath, normalizedArchivePath, proof);
            return new ValidatedSourceArchive(normalizedArchivePath, archiveSha256);
        }
        finally
        {
            File.Delete(sourceArchivePath);
            if (!File.Exists(normalizedArchivePath))
            {
                File.Delete(normalizedArchivePath + ".tmp");
            }
        }
    }

    private static string NormalizeTrackedSourceArchive(string sourceArchivePath, string normalizedArchivePath, SidecarBuildInputProof proof)
    {
        var temporaryPath = normalizedArchivePath + ".tmp";
        File.Delete(temporaryPath);
        try
        {
            using var source = new FileStream(sourceArchivePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var sourceLayout = ReadAndValidateTrackedSourceArchive(source, proof.ParentGitlink);
            source.Position = 0;
            var selectedFiles = ReadSelectedProofArchiveFiles(source, sourceLayout, proof, expectNormalized: false);

            var normalizationInputs = proof.NormalizationPlan.InputFilePaths.ToDictionary(
                static path => path,
                path => selectedFiles[path],
                StringComparer.Ordinal);
            BunBuildInputNormalizationResult normalized;
            try
            {
                normalized = BunBuildInputNormalizer.Apply(proof.NormalizationPlan, normalizationInputs);
            }
            catch (InvalidDataException exception)
            {
                throw new ToolFailureException(exception.Message, exception);
            }

            source.Position = 0;
            using (var output = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var reader = new TarReader(source, leaveOpen: true))
            {
                WriteGitArchiveGlobalHeader(output, proof.ParentGitlink, sourceLayout.GlobalHeader);
                using var writer = new TarWriter(output, TarEntryFormat.Ustar, leaveOpen: true);
                TarEntry? entry;
                while ((entry = reader.GetNextEntry(copyData: true)) is not null)
                {
                    if (entry.EntryType == TarEntryType.GlobalExtendedAttributes)
                    {
                        continue;
                    }

                    var name = NormalizeArchiveEntryName(entry.Name);
                    var replacement = normalized.Files.GetValueOrDefault(name);
                    var copy = new UstarTarEntry(entry);
                    if (replacement is not null)
                    {
                        copy.DataStream = new MemoryStream(replacement, writable: false);
                    }

                    writer.WriteEntry(copy);
                    copy.DataStream?.Dispose();
                }
            }

            BeforeNormalizedArchiveValidationForTesting?.Invoke(temporaryPath);

            string archiveSha256;
            using (var normalizedArchive = new FileStream(temporaryPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var normalizedLayout = ReadAndValidateTrackedSourceArchive(normalizedArchive, proof.ParentGitlink);
                if (!ArchiveLayoutsAndPayloadsMatch(sourceLayout, normalizedLayout, proof))
                {
                    Fail("Normalized tracked source archive changed an unplanned payload, entry metadata, path, type, PAX provenance, or link semantic.");
                }

                normalizedArchive.Position = 0;
                _ = ReadSelectedProofArchiveFiles(normalizedArchive, normalizedLayout, proof, expectNormalized: true);
                normalizedArchive.Position = 0;
                archiveSha256 = Convert.ToHexString(SHA256.HashData(normalizedArchive));
            }

            AfterNormalizedArchiveValidationForTesting?.Invoke(temporaryPath);

            File.Move(temporaryPath, normalizedArchivePath, overwrite: false);
            return archiveSha256;
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    internal static void WriteGitArchiveGlobalHeader(
        Stream output,
        string parentGitlink,
        ArchivePaxHeader? sourceMetadata = null)
    {
        var metadata = sourceMetadata ?? new ArchivePaxHeader(
            "pax_global_header",
            TarEntryType.GlobalExtendedAttributes,
            TarEntryFormat.Pax,
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead,
            DateTimeOffset.UnixEpoch,
            0,
            0,
            string.Empty,
            string.Empty,
            string.Empty,
            0,
            0,
            [new KeyValuePair<string, string>("comment", parentGitlink)]);
        if (metadata.EntryType != TarEntryType.GlobalExtendedAttributes ||
            metadata.Format != TarEntryFormat.Pax ||
            metadata.Attributes.Count != 1 ||
            !string.Equals(metadata.Attributes[0].Key, "comment", StringComparison.Ordinal) ||
            !string.Equals(metadata.Attributes[0].Value, parentGitlink, StringComparison.Ordinal))
        {
            Fail("Validated tracked source archive global metadata lost its exact parent-gitlink provenance.");
        }

        var data = metadata.Attributes
            .Select(static attribute => CreatePaxRecord(attribute.Key, attribute.Value))
            .SelectMany(static record => Encoding.UTF8.GetBytes(record))
            .ToArray();
        var header = new byte[512];
        WriteTarAscii(header, 0, 100, metadata.Name);
        WriteTarOctal(header, 100, 8, (long)metadata.Mode);
        WriteTarOctal(header, 108, 8, metadata.Uid);
        WriteTarOctal(header, 116, 8, metadata.Gid);
        WriteTarOctal(header, 124, 12, data.Length);
        WriteTarOctal(header, 136, 12, metadata.ModificationTime.ToUnixTimeSeconds());
        Array.Fill(header, (byte)' ', 148, 8);
        header[156] = (byte)metadata.EntryType;
        WriteTarAscii(header, 157, 100, metadata.LinkName ?? string.Empty);
        WriteTarAscii(header, 257, 6, "ustar");
        WriteTarAscii(header, 263, 2, "00");
        WriteTarAscii(header, 265, 32, metadata.UserName ?? string.Empty);
        WriteTarAscii(header, 297, 32, metadata.GroupName ?? string.Empty);
        WriteTarOctal(header, 329, 8, metadata.DeviceMajor);
        WriteTarOctal(header, 337, 8, metadata.DeviceMinor);
        WriteTarOctal(header, 148, 8, header.Sum(static value => value));
        output.Write(header);
        output.Write(data);
        output.Write(new byte[(512 - (data.Length % 512)) % 512]);
    }

    private static string CreatePaxRecord(string key, string value)
    {
        var body = $" {key}={value}\n";
        var length = Encoding.UTF8.GetByteCount(body) + 1;
        while (true)
        {
            var record = length.ToString(System.Globalization.CultureInfo.InvariantCulture) + body;
            var actual = Encoding.UTF8.GetByteCount(record);
            if (actual == length)
            {
                return record;
            }

            length = actual;
        }
    }

    private static void WriteTarAscii(byte[] destination, int offset, int length, string value)
    {
        var bytes = Encoding.ASCII.GetBytes(value);
        Array.Copy(bytes, 0, destination, offset, Math.Min(bytes.Length, length));
    }

    private static void WriteTarOctal(byte[] destination, int offset, int length, long value)
    {
        var text = Convert.ToString(value, 8)!.PadLeft(length - 1, '0');
        WriteTarAscii(destination, offset, length - 1, text);
        destination[offset + length - 1] = 0;
    }

    private static Dictionary<string, byte[]> ReadSelectedProofArchiveFiles(
        Stream archive,
        ValidatedTrackedSourceArchive layout,
        SidecarBuildInputProof proof,
        bool expectNormalized)
    {
        foreach (var relativePath in proof.SelectedSourceFilePaths)
        {
            if (!layout.Entries.TryGetValue(relativePath, out var descriptor)
                || descriptor.Kind != NativeArchiveEntryKind.RegularFile)
            {
                Fail($"Tracked source archive is missing required regular selected-source entry '{relativePath}'.");
            }
        }

        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        using var reader = new TarReader(archive, leaveOpen: true);
        TarEntry? entry;
        while ((entry = reader.GetNextEntry(copyData: true)) is not null)
        {
            if (entry.EntryType == TarEntryType.GlobalExtendedAttributes)
            {
                continue;
            }

            var name = NormalizeArchiveEntryName(entry.Name);
            if (!proof.SelectedSourceFilePaths.Contains(name, StringComparer.Ordinal))
            {
                continue;
            }

            using var bytes = new MemoryStream();
            entry.DataStream?.CopyTo(bytes);
            if (!files.TryAdd(name, bytes.ToArray()))
            {
                Fail($"Tracked source archive contains duplicate selected-source entry '{name}'.");
            }
        }

        foreach (var relativePath in proof.SelectedSourceFilePaths)
        {
            var actual = files[relativePath];
            var matches = expectNormalized
                ? actual.AsSpan().SequenceEqual(proof.CopyExpectedMaterializedSource(relativePath))
                : proof.MatchesSelectedSource(relativePath, actual);
            if (!matches)
            {
                Fail(expectNormalized
                    ? $"Normalized tracked source archive contains source, mixed, or drifted bytes for '{relativePath}'."
                    : $"Exact parent-gitlink archive entry '{relativePath}' does not match immutable selected-source proof.");
            }
        }

        if (expectNormalized)
        {
            var normalizedInputs = proof.NormalizationPlan.InputFilePaths.ToDictionary(
                static path => path,
                path => files[path],
                StringComparer.Ordinal);
            try
            {
                BunBuildInputNormalizer.VerifyNormalized(proof.NormalizationPlan, normalizedInputs);
            }
            catch (InvalidDataException exception)
            {
                throw new ToolFailureException(exception.Message, exception);
            }
        }

        return files;
    }

    private static bool ArchiveLayoutsAndPayloadsMatch(
        ValidatedTrackedSourceArchive source,
        ValidatedTrackedSourceArchive normalized,
        SidecarBuildInputProof proof)
    {
        if (!ArchivePaxHeadersMatch(source.GlobalHeader, normalized.GlobalHeader)
            || source.Entries.Count != normalized.Entries.Count
            || source.ResolvedSymlinkTargets.Count != normalized.ResolvedSymlinkTargets.Count
            || !source.ResolvedSymlinkTargets.All(pair => normalized.ResolvedSymlinkTargets.TryGetValue(pair.Key, out var target) && string.Equals(target, pair.Value, StringComparison.Ordinal)))
        {
            return false;
        }

        var plannedPaths = proof.NormalizationPlan.InputFilePaths.ToHashSet(StringComparer.Ordinal);
        foreach (var (name, sourceEntry) in source.Entries)
        {
            if (!normalized.Entries.TryGetValue(name, out var candidate)
                || !ArchiveEntryMetadataMatches(sourceEntry, candidate))
            {
                return false;
            }

            if (sourceEntry.Kind != NativeArchiveEntryKind.RegularFile)
            {
                continue;
            }

            var expectedDigest = plannedPaths.Contains(name)
                ? Sha256Hex(proof.CopyExpectedMaterializedSource(name))
                : sourceEntry.PayloadSha256;
            if (!string.Equals(candidate.PayloadSha256, expectedDigest, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static bool ArchivePaxHeadersMatch(ArchivePaxHeader left, ArchivePaxHeader right) =>
        string.Equals(left.Name, right.Name, StringComparison.Ordinal)
        && left.EntryType == right.EntryType
        && left.Format == right.Format
        && left.Mode == right.Mode
        && left.ModificationTime == right.ModificationTime
        && left.Uid == right.Uid
        && left.Gid == right.Gid
        && string.Equals(left.UserName, right.UserName, StringComparison.Ordinal)
        && string.Equals(left.GroupName, right.GroupName, StringComparison.Ordinal)
        && string.Equals(left.LinkName, right.LinkName, StringComparison.Ordinal)
        && left.DeviceMajor == right.DeviceMajor
        && left.DeviceMinor == right.DeviceMinor
        && left.Attributes.SequenceEqual(right.Attributes);

    private static bool ArchiveEntryMetadataMatches(NativeArchiveEntry left, NativeArchiveEntry right) =>
        string.Equals(left.Name, right.Name, StringComparison.Ordinal)
        && left.Kind == right.Kind
        && left.EntryType == right.EntryType
        && string.Equals(left.LinkName, right.LinkName, StringComparison.Ordinal)
        && left.Mode == right.Mode
        && left.ModificationTime == right.ModificationTime
        && left.Uid == right.Uid
        && left.Gid == right.Gid;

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
            $"Unable to map a Windows archive/cache path into managed WSL build distro '{distro}'.",
            redactDisplay: true,
            diagnosticStage: "managed-wsl-path-validation").ConfigureAwait(false);
    }

    private static async Task PrepareWslBuildWorkspaceAsync(
        string wslPath,
        string distro,
        string workspaceRoot,
        string sourceRoot,
        string outputRoot,
        string linuxSourceArchive,
        string expectedArchiveSha256,
        SidecarBuildInputProof proof)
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
            "expected_archive_hash=$5",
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
            "archive_copy=$workspace/.tracked-source.$$.tar",
            "check_no_symlink_prefix \"$archive_copy\"",
            "rm -f -- \"$archive_copy\"",
            "/usr/bin/python3 -I -S - \"$archive\" \"$archive_copy\" \"$expected_archive_hash\" <<'__OCA_IMMUTABLE_ARCHIVE_COPY__'",
            "import hashlib, os, stat, sys",
            "source_path, destination_path, expected_hash = sys.argv[1:4]",
            "source_fd = os.open(source_path, os.O_RDONLY | os.O_NONBLOCK | os.O_NOFOLLOW | os.O_CLOEXEC)",
            "destination_fd = -1",
            "try:",
            "    source_stat = os.fstat(source_fd)",
            "    if not stat.S_ISREG(source_stat.st_mode) or source_stat.st_size <= 0:",
            "        raise RuntimeError('tracked source archive is not a nonempty regular file')",
            "    destination_fd = os.open(destination_path, os.O_WRONLY | os.O_CREAT | os.O_EXCL | os.O_NOFOLLOW | os.O_CLOEXEC, 0o600)",
            "    digest = hashlib.sha256()",
            "    copied = 0",
            "    while True:",
            "        chunk = os.read(source_fd, 65536)",
            "        if not chunk:",
            "            break",
            "        digest.update(chunk)",
            "        view = memoryview(chunk)",
            "        while view:",
            "            written = os.write(destination_fd, view)",
            "            if written <= 0:",
            "                raise RuntimeError('tracked source archive immutable copy failed')",
            "            view = view[written:]",
            "        copied += len(chunk)",
            "    if copied != source_stat.st_size or digest.hexdigest().lower() != expected_hash.lower():",
            "        raise RuntimeError('tracked source archive hash mismatch after validation')",
            "    os.fsync(destination_fd)",
            "except:",
            "    if destination_fd >= 0:",
            "        os.close(destination_fd)",
            "        destination_fd = -1",
            "    try:",
            "        os.unlink(destination_path)",
            "    except FileNotFoundError:",
            "        pass",
            "    raise",
            "finally:",
            "    if destination_fd >= 0:",
            "        os.close(destination_fd)",
            "    os.close(source_fd)",
            "__OCA_IMMUTABLE_ARCHIVE_COPY__",
            "tar --no-same-owner --no-same-permissions -xf \"$archive_copy\" -C \"$source.tmp\"",
            "rm -f -- \"$archive_copy\"",
            "materialize_archive_symlinks \"$source.tmp\"",
            "if find \"$source.tmp\" -type l -print -quit | grep -q .; then fail 'Tracked source archive contains symlinks; refusing managed WSL sidecar auto-build input.'; fi",
            "shift 5",
            "while [ \"$#\" -gt 0 ]; do [ \"$#\" -ge 2 ] || fail 'Managed WSL selected-source verification arguments are incomplete.'; relative=$1; expected=$2; shift 2; case \"$relative\" in /*|*\\\\*|''|*//* ) fail 'Managed WSL selected-source verification path is unsafe.' ;; esac; case \"/$relative/\" in */../*|*/./*) fail 'Managed WSL selected-source verification path is unsafe.' ;; esac; materialized=\"$source.tmp/$relative\"; [ -f \"$materialized\" ] && [ ! -L \"$materialized\" ] || fail 'Managed WSL selected-source materialization is missing a required regular file.'; actual=$(sha256sum -- \"$materialized\") || fail 'Unable to hash managed WSL selected-source materialization.'; actual=${actual%% *}; [ \"$actual\" = \"$expected\" ] || fail 'Managed WSL selected-source materialization does not match normalized exact-object proof.'; done",
            "check_no_symlink_prefix \"$source\"",
            "check_no_symlink_prefix \"$source.old\"",
            "had_source=0",
            "if [ -d \"$source\" ]; then mv -- \"$source\" \"$source.old\"; had_source=1; fi",
            "check_no_symlink_prefix \"$source.tmp\"",
            "check_no_symlink_prefix \"$source\"",
            "if ! mv -- \"$source.tmp\" \"$source\"; then if [ \"$had_source\" -eq 1 ]; then mv -- \"$source.old\" \"$source\" || fail 'Managed WSL source promotion failed and rollback could not restore the prior source.'; fi; fail 'Managed WSL source promotion failed; the prior source was restored when present.'; fi",
            "check_no_symlink_prefix \"$source.old\"",
            "rm -rf -- \"$source.old\"",
        });

        var arguments = new List<string>
        {
            "--exec", "/bin/bash", "-lc", script, "oca-managed-wsl-prepare", workspaceRoot, sourceRoot, outputRoot, linuxSourceArchive, expectedArchiveSha256,
        };
        foreach (var relativePath in proof.SelectedSourceFilePaths)
        {
            ValidatePosixRelativeProofPath(relativePath);
            arguments.Add(relativePath);
            arguments.Add(Sha256Hex(proof.CopyExpectedMaterializedSource(relativePath)));
        }

        await InvokeWslAsync(
            wslPath,
            distro,
            arguments,
            TimeSpan.FromSeconds(WslSourceExportTimeoutSeconds),
            "Unable to prepare WSL-local managed sidecar build workspace from tracked source.",
            redactDisplay: true,
            diagnosticStage: "managed-wsl-extraction-verification").ConfigureAwait(false);
    }

    private static void ValidatePosixRelativeProofPath(string relativePath)
    {
        if (string.IsNullOrEmpty(relativePath)
            || relativePath[0] == '/'
            || relativePath.Contains('\\')
            || relativePath.Contains('\0')
            || relativePath.Any(char.IsControl)
            || relativePath.Split('/').Any(static segment => segment.Length == 0 || segment is "." or ".."))
        {
            Fail("Selected-source proof contains an unsafe materialized path.");
        }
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
            "Unable to copy managed WSL built sidecar into the repo-local default Linux cache.",
            redactDisplay: true,
            diagnosticStage: "managed-wsl-package-preparation").ConfigureAwait(false);
    }

    private static string PackageManagedWslArchive(PinnedPackageSource source, string archivePath, SidecarLayout layout)
    {
        var tempArchivePath = archivePath + ".tmp";
        var sourceSnapshotPath = archivePath + ".source-" + Guid.NewGuid().ToString("N") + ".tmp";
        if (File.Exists(tempArchivePath))
        {
            File.Delete(tempArchivePath);
        }

        try
        {
            string sourceSha256;
            using (var snapshot = new FileStream(sourceSnapshotPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                sourceSha256 = source.ComputeSha256(snapshot);
                snapshot.Flush(flushToDisk: true);
                snapshot.Position = 0;
                using var output = File.Create(tempArchivePath);
                using var gzip = new GZipStream(output, CompressionLevel.SmallestSize);
                using var writer = new TarWriter(gzip, leaveOpen: false);
                writer.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, layout.ExecutableName)
                {
                    DataStream = snapshot,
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
            return sourceSha256;
        }
        finally
        {
            if (File.Exists(tempArchivePath))
            {
                File.Delete(tempArchivePath);
            }

            if (File.Exists(sourceSnapshotPath))
            {
                File.Delete(sourceSnapshotPath);
            }
        }
    }

    private sealed class PinnedPackageSource : IDisposable
    {
        private const int O_RDONLY = 0;
        private const int O_CLOEXEC = 0x80000;
        private const int O_NOFOLLOW = 0x20000;
        private const int O_DIRECTORY = 0x10000;
        private const int O_PATH = 0x200000;
        private const int O_NONBLOCK = 0x800;
        private const uint GenericRead = 0x80000000;
        private const uint FileShareRead = 0x00000001;
        private const uint OpenExisting = 3;
        private const uint FileFlagBackupSemantics = 0x02000000;
        private const uint FileFlagOpenReparsePoint = 0x00200000;

        private readonly List<SafeFileHandle> _namespaceHandles;
        private SafeFileHandle? _handle;

        private PinnedPackageSource(SafeFileHandle handle, List<SafeFileHandle>? namespaceHandles = null)
        {
            _handle = handle;
            _namespaceHandles = namespaceHandles ?? [];
        }

        internal SafeFileHandle Handle => _handle ?? throw new ObjectDisposedException(nameof(PinnedPackageSource));

        internal long Length => RandomAccess.GetLength(Handle);

        internal static PinnedPackageSource Open(string sourcePath)
        {
            var fullPath = Path.GetFullPath(sourcePath);
            PinnedPackageSource source;
            if (OperatingSystem.IsLinux())
            {
                source = OpenLinux(fullPath);
            }
            else if (OperatingSystem.IsWindows())
            {
                source = OpenWindows(fullPath);
            }
            else
            {
                throw new PlatformNotSupportedException(
                    "Managed WSL package source pinning is currently supported only on Windows and Linux hosts.");
            }

            if (source.Length > 0)
            {
                return source;
            }

            source.Dispose();
            throw new InvalidOperationException("Managed WSL sidecar package source must be nonempty.");
        }

        internal string ComputeSha256(Stream? snapshot = null)
        {
            var sourceLength = Length;
            var buffer = new byte[64 * 1024];
            long offset = 0;
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            while (offset < sourceLength)
            {
                var read = RandomAccess.Read(Handle, buffer, offset);
                if (read == 0)
                {
                    throw new EndOfStreamException("Managed WSL package source changed while its pinned bytes were read.");
                }

                hash.AppendData(buffer, 0, read);
                snapshot?.Write(buffer, 0, read);
                offset += read;
            }

            if (Length != sourceLength)
            {
                throw new InvalidOperationException("Managed WSL package source changed while its pinned bytes were read.");
            }

            return Convert.ToHexString(hash.GetHashAndReset());
        }

        private static PinnedPackageSource OpenLinux(string sourcePath)
        {
            if (!sourcePath.StartsWith("/", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Managed WSL package source must be an absolute Linux path.");
            }

            var directoryPath = Path.GetDirectoryName(sourcePath) ?? "/";
            var fileName = Path.GetFileName(sourcePath);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                throw new InvalidOperationException("Managed WSL package source has no file name.");
            }

            var currentFd = open("/", O_PATH | O_DIRECTORY | O_NOFOLLOW | O_CLOEXEC, 0);
            if (currentFd < 0)
            {
                throw CreateLinuxException("open", "Unable to pin the Linux filesystem root for managed WSL packaging");
            }

            var current = new SafeFileHandle((IntPtr)currentFd, ownsHandle: true);
            try
            {
                foreach (var component in directoryPath.Split('/', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (component is "." or "..")
                    {
                        throw new InvalidOperationException("Managed WSL package source may not contain dot path components.");
                    }

                    var nextFd = openat(
                        current.DangerousGetHandle().ToInt32(),
                        component,
                        O_PATH | O_DIRECTORY | O_NOFOLLOW | O_CLOEXEC,
                        0);
                    if (nextFd < 0)
                    {
                        throw CreateLinuxException(
                            "openat",
                            $"Managed WSL package source component '{component}' is missing, not a directory, or a link");
                    }

                    var next = new SafeFileHandle((IntPtr)nextFd, ownsHandle: true);
                    current.Dispose();
                    current = next;
                }

                var sourceFd = openat(
                    current.DangerousGetHandle().ToInt32(),
                    fileName,
                    O_RDONLY | O_NOFOLLOW | O_CLOEXEC | O_NONBLOCK,
                    0);
                if (sourceFd < 0)
                {
                    throw CreateLinuxException(
                        "openat",
                        "Managed WSL sidecar package source must be a readable non-link regular file");
                }

                if (statx(sourceFd, string.Empty, 0x1000, 0x0001, out var status) != 0
                    || (status.Mode & 0xF000) != 0x8000)
                {
                    _ = close(sourceFd);
                    throw new InvalidOperationException("Managed WSL sidecar package source must be a non-link regular file.");
                }

                return new PinnedPackageSource(new SafeFileHandle((IntPtr)sourceFd, ownsHandle: true));
            }
            finally
            {
                current.Dispose();
            }
        }

        private static PinnedPackageSource OpenWindows(string sourcePath)
        {
            var directory = Path.GetDirectoryName(sourcePath)
                ?? throw new InvalidOperationException("Managed WSL package source has no parent directory.");
            var namespaceHandles = new List<SafeFileHandle>();
            SafeFileHandle? source = null;
            try
            {
                foreach (var componentPath in EnumerateWindowsNamespacePaths(directory))
                {
                    var handle = OpenWindowsPath(
                        componentPath,
                        GenericRead,
                        FileShareRead,
                        FileFlagBackupSemantics | FileFlagOpenReparsePoint);
                    RejectWindowsReparseOrWrongKind(handle, componentPath, requireDirectory: true);
                    namespaceHandles.Add(handle);
                }

                source = OpenWindowsPath(
                    sourcePath,
                    GenericRead,
                    FileShareRead,
                    FileFlagOpenReparsePoint);
                RejectWindowsReparseOrWrongKind(source, sourcePath, requireDirectory: false);
                var result = new PinnedPackageSource(source, namespaceHandles);
                source = null;
                namespaceHandles = null!;
                return result;
            }
            finally
            {
                source?.Dispose();
                if (namespaceHandles is not null)
                {
                    foreach (var handle in namespaceHandles)
                    {
                        handle.Dispose();
                    }
                }
            }
        }

        private static IEnumerable<string> EnumerateWindowsNamespacePaths(string directory)
        {
            var root = Path.GetPathRoot(directory)
                ?? throw new InvalidOperationException("Managed WSL package source has no rooted Windows namespace.");
            yield return root;

            var current = root;
            foreach (var component in directory[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
            {
                if (component is "." or "..")
                {
                    throw new InvalidOperationException("Managed WSL package source may not contain dot path components.");
                }

                current = Path.Combine(current, component);
                yield return current;
            }
        }

        private static SafeFileHandle OpenWindowsPath(string path, uint desiredAccess, uint shareMode, uint flags)
        {
            var handle = CreateFileW(path, desiredAccess, shareMode, IntPtr.Zero, OpenExisting, flags, IntPtr.Zero);
            if (!handle.IsInvalid)
            {
                return handle;
            }

            var error = Marshal.GetLastWin32Error();
            handle.Dispose();
            throw new Win32Exception(error, $"Unable to pin managed WSL package source path '{path}'.");
        }

        private static void RejectWindowsReparseOrWrongKind(
            SafeFileHandle handle,
            string path,
            bool requireDirectory)
        {
            if (!GetFileInformationByHandleEx(
                    handle,
                    FILE_INFO_BY_HANDLE_CLASS.FileAttributeTagInfo,
                    out var info,
                    (uint)Marshal.SizeOf<FILE_ATTRIBUTE_TAG_INFO>()))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), $"Unable to inspect managed WSL package source path '{path}'.");
            }

            var isDirectory = (info.FileAttributes & (uint)FileAttributes.Directory) != 0;
            if ((info.FileAttributes & (uint)FileAttributes.ReparsePoint) != 0
                || isDirectory != requireDirectory)
            {
                throw new InvalidOperationException(
                    requireDirectory
                        ? $"Managed WSL package source component '{path}' must be a non-link directory."
                        : "Managed WSL sidecar package source must be a non-link regular file.");
            }
        }

        public void Dispose()
        {
            Interlocked.Exchange(ref _handle, null)?.Dispose();
            foreach (var handle in _namespaceHandles)
            {
                handle.Dispose();
            }

            _namespaceHandles.Clear();
        }

        private static Exception CreateLinuxException(string operation, string message)
        {
            return new IOException($"{message}: {operation} failed with errno {Marshal.GetLastWin32Error()}.");
        }

        [StructLayout(LayoutKind.Explicit, Size = 256)]
        private struct LinuxStatx
        {
            [FieldOffset(28)]
            public ushort Mode;
        }

        [DllImport("libc", SetLastError = true)]
        private static extern int open(string pathname, int flags, uint mode);

        [DllImport("libc", SetLastError = true)]
        private static extern int openat(int dirfd, string pathname, int flags, uint mode);

        [DllImport("libc", SetLastError = true)]
        private static extern int statx(int dirfd, string pathname, int flags, uint mask, out LinuxStatx status);

        [DllImport("libc", SetLastError = true)]
        private static extern int close(int fd);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFileW(
            string fileName,
            uint desiredAccess,
            uint shareMode,
            IntPtr securityAttributes,
            uint creationDisposition,
            uint flagsAndAttributes,
            IntPtr templateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetFileInformationByHandleEx(
            SafeFileHandle file,
            FILE_INFO_BY_HANDLE_CLASS fileInformationClass,
            out FILE_ATTRIBUTE_TAG_INFO fileInformation,
            uint bufferSize);

        private enum FILE_INFO_BY_HANDLE_CLASS
        {
            FileAttributeTagInfo = 9,
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FILE_ATTRIBUTE_TAG_INFO
        {
            public uint FileAttributes;
            public uint ReparseTag;
        }
    }

    private static bool IsManagedWslAppOutputPackageCurrent(
        string manifestPath,
        string archivePath,
        PinnedPackageSource pinnedSource,
        ManagedWslPackageSource source,
        SidecarLayout layout,
        string version,
        string expectedForkSourceCommit,
        out string validatedExecutableSha256)
    {
        validatedExecutableSha256 = string.Empty;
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

            var sourceExecutableSha256 = pinnedSource.ComputeSha256();
            using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
            var root = document.RootElement;
            if (!HasIntProperty(root, "schemaVersion", ManagedWslPackageManifestSchemaVersion)
                || !root.TryGetProperty("identity", out var identity)
                || !HasStringProperty(identity, "version", version)
                || !HasStringProperty(identity, "runtimeIdentifier", ManagedWslRuntimeIdentifier)
                || !HasStringProperty(identity, "expectedForkSourceCommit", expectedForkSourceCommit)
                || !root.TryGetProperty("archive", out var archive)
                || !HasStringProperty(archive, "fileName", layout.AssetName)
                || !TryGetStringProperty(archive, "sha256", out var expectedArchiveSha256)
                || !root.TryGetProperty("executable", out var executable)
                || !TryGetStringProperty(executable, "path", out var executablePath)
                || !TryGetStringProperty(executable, "sha256", out var expectedExecutableSha256)
                || !root.TryGetProperty("buildProvenance", out var buildProvenance)
                || !JsonElement.DeepEquals(buildProvenance, source.Provenance.ToJsonElement()))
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

            if (!IsManagedWslArchiveCurrent(archivePath, executableRelativePath, expectedExecutableSha256))
            {
                return false;
            }

            validatedExecutableSha256 = sourceExecutableSha256;
            return true;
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
        string executableSha256,
        ManagedWslPackageBuildProvenance provenance)
    {
        var manifest = new Dictionary<string, object?>
        {
            ["schemaVersion"] = ManagedWslPackageManifestSchemaVersion,
            ["identity"] = new Dictionary<string, object?>
            {
                ["version"] = version,
                ["runtimeIdentifier"] = ManagedWslRuntimeIdentifier,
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
            ["buildProvenance"] = provenance.ToSerializableObject(),
        };
        File.WriteAllText(manifestPath, JsonSerializer.Serialize(manifest, CompactJsonOptions), Encoding.UTF8);
    }

    private static FileStream AcquireEnsureLock(string repoRoot)
    {
        var lockDirectory = Path.Combine(repoRoot, "artifacts", "opencode-sidecars", "dev");
        EnsureOwnedDirectory(repoRoot, lockDirectory);
        var lockPath = Path.Combine(lockDirectory, ".ensure.lock");
        var deadline = DateTime.UtcNow.AddSeconds(EnsureLockTimeoutSeconds);
        var reportedWait = false;

        while (true)
        {
            try
            {
                EnsureNoLinkedExistingPathComponents(lockDirectory);
                EnsureNoLinkedExistingPathComponents(lockPath);
                var stream = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                try
                {
                    EnsureNoLinkedExistingPathComponents(lockDirectory);
                    EnsureNoLinkedExistingPathComponents(lockPath);
                }
                catch
                {
                    stream.Dispose();
                    throw;
                }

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

        try
        {
            return CreateSidecarBuildInputProof(
                repoRoot,
                upstreamRoot,
                rid,
                layout,
                devVersion,
                configuration,
                parentGitlink,
                upstreamCommit: parentGitlink).IdentityState;
        }
        catch
        {
            return null;
        }
    }

    private static bool HasRequiredIdentityInputs(string repoRoot, string upstreamRoot)
    {
        return File.Exists(Path.Combine(upstreamRoot, "package.json"))
            && File.Exists(Path.Combine(upstreamRoot, "packages", "opencode", "package.json"))
            && File.Exists(Path.Combine(upstreamRoot, "bun.lock"))
            && File.Exists(Path.Combine(upstreamRoot, "packages", "opencode", "script", "build.ts"))
            && File.Exists(Path.Combine(repoRoot, "tools", "OpenCodeAvalonia.SidecarEnsure", "Program.cs"))
            && File.Exists(Path.Combine(repoRoot, "tools", "OpenCodeAvalonia.SidecarEnsure", "BunBuildInputNormalizer.cs"))
            && File.Exists(Path.Combine(repoRoot, "tools", "OpenCodeAvalonia.SidecarEnsure", "OpenCodeAvalonia.SidecarEnsure.csproj"));
    }

    internal static SidecarBuildInputProof CreateSidecarBuildInputProof(
        string repoRoot,
        string upstreamRoot,
        string rid,
        SidecarLayout layout,
        string devVersion,
        string configuration,
        string parentGitlink,
        string upstreamCommit)
    {
        var sourceFiles = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var toolFiles = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var lockBytes = ReadBuildInputOnce(upstreamRoot, "bun.lock", sourceFiles);
        var lockAnalysis = BunBuildInputNormalizer.AnalyzeLock(lockBytes, AuthoritativeSidecarWorkspacePath);
        var manifests = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var relativePath in lockAnalysis.RequiredManifestRelativePaths)
        {
            var bytes = ReadBuildInputOnce(upstreamRoot, relativePath, sourceFiles);
            manifests.Add(relativePath, bytes);
        }

        var plan = BunBuildInputNormalizer.CreatePlan(lockAnalysis, manifests);
        var buildScriptBytes = ReadBuildInputOnce(upstreamRoot, "packages/opencode/script/build.ts", sourceFiles);
        return CreateSidecarBuildInputProofFromSnapshot(
            repoRoot,
            rid,
            layout,
            devVersion,
            configuration,
            parentGitlink,
            upstreamCommit,
            sourceFiles,
            toolFiles,
            lockBytes,
            manifests,
            plan,
            buildScriptBytes);
    }

    private static async Task<SidecarBuildInputProof> CreateStrictSidecarBuildInputProofAsync(
        GitTool git,
        string repoRoot,
        string upstreamRoot,
        string rid,
        SidecarLayout layout,
        string devVersion,
        string configuration,
        string parentGitlink,
        string upstreamCommit)
    {
        var sourceFiles = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var toolFiles = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var lockBytes = await ReadExactGitObjectOnceAsync(git, upstreamRoot, parentGitlink, "bun.lock", sourceFiles).ConfigureAwait(false);
        var lockAnalysis = BunBuildInputNormalizer.AnalyzeLock(lockBytes, AuthoritativeSidecarWorkspacePath);
        var manifests = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var relativePath in lockAnalysis.RequiredManifestRelativePaths)
        {
            var bytes = await ReadExactGitObjectOnceAsync(git, upstreamRoot, parentGitlink, relativePath, sourceFiles).ConfigureAwait(false);
            manifests.Add(relativePath, bytes);
        }

        var plan = BunBuildInputNormalizer.CreatePlan(lockAnalysis, manifests);
        var buildScriptBytes = await ReadExactGitObjectOnceAsync(
            git,
            upstreamRoot,
            parentGitlink,
            "packages/opencode/script/build.ts",
            sourceFiles).ConfigureAwait(false);
        return CreateSidecarBuildInputProofFromSnapshot(
            repoRoot,
            rid,
            layout,
            devVersion,
            configuration,
            parentGitlink,
            upstreamCommit,
            sourceFiles,
            toolFiles,
            lockBytes,
            manifests,
            plan,
            buildScriptBytes);
    }

    private static SidecarBuildInputProof CreateSidecarBuildInputProofFromSnapshot(
        string repoRoot,
        string rid,
        SidecarLayout layout,
        string devVersion,
        string configuration,
        string parentGitlink,
        string upstreamCommit,
        Dictionary<string, byte[]> sourceFiles,
        Dictionary<string, byte[]> toolFiles,
        byte[] lockBytes,
        Dictionary<string, byte[]> manifests,
        BunBuildInputNormalizationPlan plan,
        byte[] buildScriptBytes)
    {
        var programBytes = ReadBuildInputOnce(repoRoot, "tools/OpenCodeAvalonia.SidecarEnsure/Program.cs", toolFiles);
        var normalizerBytes = ReadBuildInputOnce(repoRoot, "tools/OpenCodeAvalonia.SidecarEnsure/BunBuildInputNormalizer.cs", toolFiles);
        var projectBytes = ReadBuildInputOnce(repoRoot, "tools/OpenCodeAvalonia.SidecarEnsure/OpenCodeAvalonia.SidecarEnsure.csproj", toolFiles);
        var opencodePackageBytes = manifests["packages/opencode/package.json"];
        var upstreamPackageVersion = ReadPackageVersion(opencodePackageBytes, "packages/opencode/package.json");
        var normalization = CreateNormalizationIdentity(plan, manifests, normalizerBytes);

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
            Normalization: normalization,
            Inputs: new SidecarIdentityInputs(
                RootPackageJsonSha256: Sha256Hex(manifests["package.json"]),
                OpencodePackageJsonSha256: Sha256Hex(opencodePackageBytes),
                BunLockSha256: Sha256Hex(lockBytes),
                UpstreamBuildScriptSha256: Sha256Hex(buildScriptBytes),
                EnsureScriptSha256: Sha256Hex(programBytes),
                EnsureToolProjectSha256: Sha256Hex(projectBytes)));
        var identityJson = JsonSerializer.Serialize(identity, CompactJsonOptions);
        var state = new SidecarIdentityState(identity, GetStringSha256(identityJson));
        return new SidecarBuildInputProof(state, plan, sourceFiles, toolFiles);
    }

    private static async Task<byte[]> ReadExactGitObjectOnceAsync(
        GitTool git,
        string upstreamRoot,
        string parentGitlink,
        string relativePath,
        IDictionary<string, byte[]> snapshot)
    {
        var invocation = CreateGitInvocation(git, ["cat-file", "blob", $"{parentGitlink}:{relativePath}"], upstreamRoot);
        var environment = GetWslGitHostEnvironment(git);
        var request = new ProcessRequest(
            invocation.FilePath,
            invocation.Arguments.ToArray(),
            invocation.WorkingDirectory,
            environment is null ? null : new Dictionary<string, string>(environment),
            StreamOutput: false,
            Timeout: TimeSpan.FromSeconds(ToolProbeTimeoutSeconds),
            ClearEnvironment: git.WslDistroName is not null,
            RedirectStandardInput: git.WslDistroName is not null,
            RedactDisplay: git.WslDistroName is not null,
            DiagnosticStage: "exact-object-preparation");
        var bytes = ExactGitObjectReaderForTesting is not null
            ? await ExactGitObjectReaderForTesting(request, relativePath).ConfigureAwait(false)
            : await RunBinaryProcessAsync(request, relativePath).ConfigureAwait(false);
        var retained = (byte[])bytes.Clone();
        snapshot.Add(relativePath, retained);
        return retained;
    }

    private static async Task<byte[]> RunBinaryProcessAsync(ProcessRequest request, string relativePath)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = request.FilePath,
            WorkingDirectory = request.WorkingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = request.RedirectStandardInput,
            CreateNoWindow = true,
        };
        foreach (var argument in request.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        if (request.ClearEnvironment)
        {
            startInfo.Environment.Clear();
        }

        if (request.Environment is not null)
        {
            foreach (var pair in request.Environment)
            {
                startInfo.Environment[pair.Key] = pair.Value;
            }
        }

        using var process = new Process { StartInfo = startInfo };
        try
        {
            process.Start();
            if (request.RedirectStandardInput)
            {
                process.StandardInput.Close();
            }
        }
        catch (Exception exception)
        {
            throw new ToolFailureException(
                request.RedactDisplay ? "Unable to read an exact selected Git object through managed WSL." : $"Unable to read exact selected Git object for '{relativePath}'.",
                request.DiagnosticStage,
                "process-start-failure",
                innerException: exception,
                sensitiveValues: request.GetSensitiveValues());
        }

        using var output = new MemoryStream();
        var outputTask = process.StandardOutput.BaseStream.CopyToAsync(output);
        var errorTask = CaptureProcessOutputAsync(process.StandardError);
        using var cancellation = new CancellationTokenSource(request.Timeout ?? TimeSpan.FromSeconds(ToolProbeTimeoutSeconds));
        try
        {
            await process.WaitForExitAsync(cancellation.Token).ConfigureAwait(false);
            await outputTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            TryKillProcess(process);
            throw new ToolFailureException(
                request.RedactDisplay ? "Timed out reading an exact selected Git object through managed WSL." : $"Timed out reading exact selected Git object for '{relativePath}'.",
                request.DiagnosticStage,
                "process-timeout",
                sensitiveValues: request.GetSensitiveValues());
        }

        var error = await errorTask.ConfigureAwait(false);
        if (process.ExitCode != 0)
        {
            var message = request.RedactDisplay
                ? $"Unable to read an exact selected Git object through managed WSL. Child output (sanitized): {CreateSanitizedProcessFailureDetail(new ProcessResult(process.ExitCode, string.Empty, error.Text, StandardErrorTruncated: error.WasTruncated), request.GetSensitiveValues())}"
                : $"Unable to read exact selected Git object for '{relativePath}'. {error.Text.Trim()}";
            throw new ToolFailureException(
                message,
                request.DiagnosticStage,
                "child-process-failure",
                process.ExitCode,
                sensitiveValues: request.GetSensitiveValues().Append(relativePath));
        }

        return output.ToArray();
    }

    internal static SidecarIdentityState CreateSidecarIdentity(
        string repoRoot,
        string upstreamRoot,
        string rid,
        SidecarLayout layout,
        string devVersion,
        string configuration,
        string parentGitlink,
        string upstreamCommit) =>
        CreateSidecarBuildInputProof(repoRoot, upstreamRoot, rid, layout, devVersion, configuration, parentGitlink, upstreamCommit).IdentityState;

    private static byte[] ReadBuildInputOnce(string root, string relativePath, IDictionary<string, byte[]> snapshot)
    {
        var path = relativePath.Split('/').Aggregate(root, static (current, segment) => Path.Combine(current, segment));
        try
        {
            var bytes = File.ReadAllBytes(path);
            snapshot.Add(relativePath, bytes);
            return bytes;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new InvalidDataException($"Unable to read required sidecar build input '{relativePath}'.", exception);
        }
    }

    private static SidecarNormalizationIdentity CreateNormalizationIdentity(
        BunBuildInputNormalizationPlan plan,
        IReadOnlyDictionary<string, byte[]> manifests,
        byte[] normalizerSource)
    {
        return new SidecarNormalizationIdentity(
            SchemaVersion: plan.SchemaVersion,
            AuthoritativeWorkspacePath: plan.AuthoritativeWorkspacePath,
            SourceLockSha256: plan.SourceLockSha256,
            PlanFingerprint: plan.Fingerprint,
            Pins: Array.AsReadOnly(plan.Pins.Select(static pin => new SidecarNormalizationPin(
                pin.WorkspacePath,
                pin.WorkspaceName,
                pin.DependencyGroup,
                pin.DependencyKey,
                pin.SelectedPackageKey,
                pin.SourceRequest,
                pin.LockSelectedRequest)).ToArray()),
            SourceManifests: Array.AsReadOnly(manifests
                .OrderBy(static pair => pair.Key, StringComparer.Ordinal)
                .Select(static pair => new SidecarNormalizationManifest(pair.Key, Convert.ToHexStringLower(SHA256.HashData(pair.Value))))
                .ToArray()),
            ChangedFiles: Array.AsReadOnly(plan.ChangedFiles.Select(static file => new SidecarNormalizationFile(
                file.RelativePath,
                file.SourceSha256,
                file.NormalizedSha256)).ToArray()),
            NormalizerSourceSha256: Sha256Hex(normalizerSource));
    }

    private static string ReadPackageVersion(byte[] packageJson, string relativePath)
    {
        using var document = JsonDocument.Parse(packageJson);
        if (!document.RootElement.TryGetProperty("version", out var version)
            || version.ValueKind != JsonValueKind.String
            || string.IsNullOrWhiteSpace(version.GetString()))
        {
            Fail($"Unable to read package version from selected source input '{relativePath}'.");
        }

        return version.GetString()!;
    }

    private static string Sha256Hex(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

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

    internal static bool IsStampedIdentityCurrent(JsonElement identity, SidecarIdentity expected)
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
            || !identity.TryGetProperty("normalization", out var normalization)
            || !identity.TryGetProperty("inputs", out var inputs))
        {
            return false;
        }

        return IsStampedNormalizationCurrent(normalization, expected.Normalization)
            && HasStringProperty(inputs, "rootPackageJsonSha256", expected.Inputs.RootPackageJsonSha256)
            && HasStringProperty(inputs, "opencodePackageJsonSha256", expected.Inputs.OpencodePackageJsonSha256)
            && HasStringProperty(inputs, "bunLockSha256", expected.Inputs.BunLockSha256)
            && HasStringProperty(inputs, "upstreamBuildScriptSha256", expected.Inputs.UpstreamBuildScriptSha256)
            && HasStringProperty(inputs, "ensureScriptSha256", expected.Inputs.EnsureScriptSha256)
            && HasStringProperty(inputs, "ensureToolProjectSha256", expected.Inputs.EnsureToolProjectSha256);
    }

    private static bool IsStampedNormalizationCurrent(JsonElement normalization, SidecarNormalizationIdentity expected)
    {
        if (!HasIntProperty(normalization, "schemaVersion", expected.SchemaVersion)
            || !HasStringProperty(normalization, "authoritativeWorkspacePath", expected.AuthoritativeWorkspacePath)
            || !HasStringProperty(normalization, "sourceLockSha256", expected.SourceLockSha256)
            || !HasStringProperty(normalization, "planFingerprint", expected.PlanFingerprint)
            || !HasStringProperty(normalization, "normalizerSourceSha256", expected.NormalizerSourceSha256)
            || !normalization.TryGetProperty("pins", out var pins)
            || pins.ValueKind != JsonValueKind.Array
            || pins.GetArrayLength() != expected.Pins.Count
            || !normalization.TryGetProperty("sourceManifests", out var sourceManifests)
            || sourceManifests.ValueKind != JsonValueKind.Array
            || sourceManifests.GetArrayLength() != expected.SourceManifests.Count
            || !normalization.TryGetProperty("changedFiles", out var changedFiles)
            || changedFiles.ValueKind != JsonValueKind.Array
            || changedFiles.GetArrayLength() != expected.ChangedFiles.Count)
        {
            return false;
        }

        for (var index = 0; index < expected.Pins.Count; index++)
        {
            var actual = pins[index];
            var pin = expected.Pins[index];
            if (!HasStringProperty(actual, "workspacePath", pin.WorkspacePath, allowEmpty: true)
                || !HasStringProperty(actual, "workspaceName", pin.WorkspaceName)
                || !HasStringProperty(actual, "dependencyGroup", pin.DependencyGroup)
                || !HasStringProperty(actual, "dependencyKey", pin.DependencyKey)
                || !HasStringProperty(actual, "selectedPackageKey", pin.SelectedPackageKey)
                || !HasStringProperty(actual, "sourceRequest", pin.SourceRequest)
                || !HasStringProperty(actual, "lockSelectedRequest", pin.LockSelectedRequest))
            {
                return false;
            }
        }

        for (var index = 0; index < expected.SourceManifests.Count; index++)
        {
            var actual = sourceManifests[index];
            var manifest = expected.SourceManifests[index];
            if (!HasStringProperty(actual, "relativePath", manifest.RelativePath)
                || !HasStringProperty(actual, "sourceSha256", manifest.SourceSha256))
            {
                return false;
            }
        }

        for (var index = 0; index < expected.ChangedFiles.Count; index++)
        {
            var actual = changedFiles[index];
            var file = expected.ChangedFiles[index];
            if (!HasStringProperty(actual, "relativePath", file.RelativePath)
                || !HasStringProperty(actual, "sourceSha256", file.SourceSha256)
                || !HasStringProperty(actual, "normalizedSha256", file.NormalizedSha256))
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasIntProperty(JsonElement element, string propertyName, int expectedValue)
    {
        return element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(propertyName, out var value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt32(out var actualValue)
            && actualValue == expectedValue;
    }

    private static bool HasStringProperty(JsonElement element, string propertyName, string expectedValue, bool allowEmpty = false)
    {
        return TryGetStringProperty(element, propertyName, out var actualValue, allowEmpty)
            && string.Equals(actualValue, expectedValue, StringComparison.Ordinal);
    }

    private static bool TryGetStringProperty(JsonElement element, string propertyName, out string value, bool allowEmpty = false)
    {
        value = string.Empty;
        if (element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty(propertyName, out var property)
            || property.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = property.GetString() ?? string.Empty;
        return allowEmpty || !string.IsNullOrEmpty(value);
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
        var targetDirectory = Path.GetFullPath(Path.Combine(appLocalDirectory, "..", "..", ".."));
        var identity = document.RootElement.GetProperty("identity");
        WriteTrustedAuthority(
            targetDirectory,
            identity.GetProperty("runtimeIdentifier").GetString() ?? throw new ToolFailureException("Sidecar identity is missing runtimeIdentifier."),
            identity.GetProperty("devVersion").GetString() ?? throw new ToolFailureException("Sidecar identity is missing devVersion."),
            identity.GetProperty("parentGitlink").GetString() ?? throw new ToolFailureException("Sidecar identity is missing parentGitlink."),
            GetFileSha256(appLocalExecutable));
    }

    private static void WriteTrustedAuthority(
        string targetDirectory,
        string runtimeIdentifier,
        string devVersion,
        string sourceCommit,
        string executableSha256)
    {
        Directory.CreateDirectory(targetDirectory);
        var authorityPath = Path.Combine(targetDirectory, AuthorityFilePrefix + runtimeIdentifier + AuthorityFileSuffix);
        var temporaryPath = authorityPath + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllText(
                temporaryPath,
                JsonSerializer.Serialize(
                    new
                    {
                        schemaVersion = 1,
                        devVersion,
                        runtimeIdentifier,
                        sourceCommit,
                        executableSha256,
                    },
                    CompactJsonOptions),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(temporaryPath, authorityPath, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    internal static bool IsTrustedAuthorityCurrent(
        string targetDirectory,
        string runtimeIdentifier,
        string devVersion,
        string sourceCommit,
        string executablePath)
    {
        var authorityPath = Path.Combine(targetDirectory, AuthorityFilePrefix + runtimeIdentifier + AuthorityFileSuffix);
        if (!File.Exists(authorityPath)
            || File.GetAttributes(authorityPath).HasFlag(FileAttributes.ReparsePoint))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(authorityPath));
            var root = document.RootElement;
            return HasIntProperty(root, "schemaVersion", 1)
                && HasStringProperty(root, "devVersion", devVersion)
                && HasStringProperty(root, "runtimeIdentifier", runtimeIdentifier)
                && HasStringProperty(root, "sourceCommit", sourceCommit)
                && HasStringProperty(root, "executableSha256", GetFileSha256(executablePath));
        }
        catch
        {
            return false;
        }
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

    private static async Task RunCurrentRidBunBuildAsync(
        string bunPath,
        WindowsBunBuildWorkspace bunWorkspace,
        string bunPackageRoot,
        string devVersion,
        SidecarBuildInputProof buildInputProof)
    {
        var bunBuildRoot = bunWorkspace.BuildRoot;
        if (IsWindowsHost())
        {
            BeforeWindowsInstallStateCleanupForTesting?.Invoke(bunBuildRoot);
            if (bunWorkspace.WindowsValidation is null
                || !IsWindowsBuildWorkspaceCurrent(
                    bunWorkspace.WindowsValidation.Paths,
                    buildInputProof,
                    bunWorkspace.WindowsValidation.Identity))
            {
                Fail("Windows-local Bun build workspace ownership or identity changed immediately before dependency cleanup.");
            }

            ClearWindowsBunInstallState(bunBuildRoot);
        }

        VerifyMaterializedSelectedSource(bunBuildRoot, buildInputProof);

        var bunDirectory = Path.GetDirectoryName(Path.GetFullPath(bunPath));
        if (string.IsNullOrWhiteSpace(bunDirectory))
        {
            Fail("Resolved Bun executable does not have a usable parent directory.");
        }

        var resolvedBunDirectory = bunDirectory!;
        var currentPath = Environment.GetEnvironmentVariable("PATH");
        var bunChildPath = string.IsNullOrWhiteSpace(currentPath)
            ? resolvedBunDirectory
            : resolvedBunDirectory + Path.PathSeparator + currentPath;
        var bunEnvironment = new Dictionary<string, string>
        {
            ["PATH"] = bunChildPath,
        };
        await InvokeToolAsync(
            bunPath,
            ["install", "--frozen-lockfile", "--ignore-scripts"],
            bunBuildRoot,
            bunEnvironment,
            failureMessage: "Bun dependency install failed.").ConfigureAwait(false);
        bunEnvironment["OPENCODE_VERSION"] = devVersion;
        await InvokeToolAsync(
            bunPath,
            ["run", "build", "--single", "--baseline", "--skip-install"],
            bunPackageRoot,
            bunEnvironment,
            "OpenCode sidecar build failed.").ConfigureAwait(false);
    }

    private static async Task<WindowsBunBuildWorkspace> CopyUpstreamForWindowsBunBuildAsync(
        string repoRoot,
        string sourceRoot,
        SidecarBuildInputProof buildInputProof,
        bool force,
        GitTool git)
    {
        if (!IsWindowsHost())
        {
            var nativeBuildRoot = await MaterializeNativeBunBuildWorkspaceAsync(repoRoot, sourceRoot, buildInputProof, git).ConfigureAwait(false);
            return new WindowsBunBuildWorkspace(nativeBuildRoot, WasReusedWindowsLocalWorkspace: false, WindowsValidation: null);
        }

        var identityHash = buildInputProof.IdentityState.IdentityHash;
        var workspaceIdentity = await CreateWindowsBuildWorkspaceIdentityAsync(repoRoot, git).ConfigureAwait(false);
        var paths = GetWindowsBunBuildWorkspacePaths(workspaceIdentity.Discriminator, identityHash);
        if (!force && IsWindowsBuildWorkspaceCurrent(paths, buildInputProof, workspaceIdentity))
        {
            WriteStep($"Reusing Windows-local Bun build workspace: {paths.BuildRoot}");
            return new WindowsBunBuildWorkspace(
                paths.BuildRoot,
                WasReusedWindowsLocalWorkspace: true,
                new WindowsBuildWorkspaceValidation(paths, workspaceIdentity));
        }

        return await RefreshWindowsBunBuildWorkspaceAsync(
            repoRoot,
            sourceRoot,
            buildInputProof,
            git,
            force ? "because --force was specified" : null).ConfigureAwait(false);
    }

    internal static async Task<string> MaterializeNativeBunBuildWorkspaceAsync(
        string repoRoot,
        string sourceRoot,
        SidecarBuildInputProof buildInputProof,
        GitTool git)
    {
        ArgumentNullException.ThrowIfNull(buildInputProof);
        var identity = buildInputProof.IdentityState;
        var worktreeHash = GetStringSha256(Path.TrimEndingDirectorySeparator(Path.GetFullPath(repoRoot)));
        var ownedRoot = Path.Combine(repoRoot, "artifacts", "opencode-sidecars", "dev", "native-build-inputs", worktreeHash[..16]);
        EnsureOwnedDirectory(repoRoot, ownedRoot);

        var workspaceName = identity.IdentityHash;
        var buildRoot = Path.Combine(ownedRoot, workspaceName);
        EnsureContainedPath(ownedRoot, buildRoot, "Native Bun build workspace escaped its owned root.");
        EnsureNoLinkedExistingPathComponents(buildRoot);

        var temporaryRoot = Path.Combine(ownedRoot, $".{workspaceName}.tmp-{Guid.NewGuid():N}");
        var temporarySource = Path.Combine(temporaryRoot, "source");
        var archivePath = Path.Combine(temporaryRoot, "tracked-source.tar");
        EnsureContainedPath(ownedRoot, temporaryRoot, "Native Bun temporary workspace escaped its owned root.");
        EnsureNoLinkedExistingPathComponents(temporaryRoot);
        Directory.CreateDirectory(temporaryRoot);

        try
        {
            await InvokeGitAsync(
                git,
                ["archive", "--format=tar", "--output", GetGitWorkingDirectory(git, archivePath), identity.Identity.ParentGitlink],
                sourceRoot,
                "Unable to export exact parent-gitlink tracked source for the native Bun build workspace.").ConfigureAwait(false);
            if (!File.Exists(archivePath))
            {
                Fail("Git archive did not produce the exact parent-gitlink tracked source export for the native Bun build workspace.");
            }

            ExtractTrackedSourceArchive(archivePath, temporarySource, buildInputProof.ParentGitlink);
            NormalizeAndVerifyMaterializedBuildInput(temporarySource, buildInputProof);
            PromoteNativeBuildWorkspace(ownedRoot, temporarySource, buildRoot);
            return buildRoot;
        }
        finally
        {
            if (Directory.Exists(temporaryRoot))
            {
                EnsureContainedPath(ownedRoot, temporaryRoot, "Native Bun temporary cleanup escaped its owned root.");
                EnsureNoLinkedExistingPathComponents(temporaryRoot);
                DeleteDirectoryTreeIfExists(temporaryRoot);
            }
        }
    }

    private static void EnsureOwnedDirectory(string repoRoot, string ownedRoot)
    {
        var fullRepoRoot = Path.GetFullPath(repoRoot);
        var fullOwnedRoot = Path.GetFullPath(ownedRoot);
        EnsureContainedPath(fullRepoRoot, fullOwnedRoot, "Owned sidecar path escaped the verified repository root.");
        EnsureNoLinkedExistingPathComponents(fullRepoRoot);

        var current = fullRepoRoot;
        var relative = Path.GetRelativePath(fullRepoRoot, fullOwnedRoot);
        foreach (var component in relative.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, component);
            EnsureNoLinkedExistingPathComponents(current);
            if (!Directory.Exists(current))
            {
                Directory.CreateDirectory(current);
            }

            EnsureNoLinkedExistingPathComponents(current);
        }
    }

    private static void EnsureContainedPath(string root, string candidate, string message)
    {
        var fullRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        var fullCandidate = Path.TrimEndingDirectorySeparator(Path.GetFullPath(candidate));
        if (string.Equals(fullRoot, fullCandidate, StringComparison.Ordinal)
            || !fullCandidate.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            Fail(message);
        }
    }

    private static void EnsureNoLinkedExistingPathComponents(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var root = Path.GetPathRoot(fullPath) ?? throw new ToolFailureException("Unable to resolve native Bun workspace path root.");
        var current = root;
        foreach (var component in fullPath[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, component);
            if (new FileInfo(current).LinkTarget is not null
                || new DirectoryInfo(current).LinkTarget is not null)
            {
                Fail($"Owned sidecar path contains a linked or reparse-point component: '{current}'.");
            }

            if (!File.Exists(current) && !Directory.Exists(current))
            {
                break;
            }

            if (File.GetAttributes(current).HasFlag(FileAttributes.ReparsePoint))
            {
                Fail($"Owned sidecar path contains a linked or reparse-point component: '{current}'.");
            }
        }
    }

    private static void ExtractTrackedSourceArchive(string archivePath, string destinationRoot, string expectedParentGitlink)
    {
        using var archive = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var validated = ReadAndValidateTrackedSourceArchive(archive, expectedParentGitlink);
        var entries = validated.Entries;
        AfterTrackedArchiveValidationForTesting?.Invoke(archivePath);
        Directory.CreateDirectory(destinationRoot);
        EnsureNoLinkedExistingPathComponents(destinationRoot);

        archive.Position = 0;
        using var reader = new TarReader(archive, leaveOpen: true);
        var sawGlobalHeader = false;
        var sawMaterialEntry = false;
        TarEntry? entry;
        while ((entry = reader.GetNextEntry(copyData: false)) is not null)
        {
            if (entry.EntryType == TarEntryType.GlobalExtendedAttributes)
            {
                ValidateGitArchiveGlobalHeader(entry, expectedParentGitlink, ref sawGlobalHeader, sawMaterialEntry);
                continue;
            }

            if (!sawGlobalHeader)
            {
                Fail("Tracked source archive material entries must follow the Git provenance global header.");
            }

            RejectLocalExtendedHeader(entry);
            sawMaterialEntry = true;
            var name = NormalizeArchiveEntryName(entry.Name);
            var descriptor = entries[name];
            if (descriptor.Kind == NativeArchiveEntryKind.SymbolicLink)
            {
                continue;
            }

            var destination = CombineArchivePath(destinationRoot, name);
            EnsureNoLinkedExistingPathComponents(Path.GetDirectoryName(destination)!);
            if (descriptor.Kind == NativeArchiveEntryKind.Directory)
            {
                Directory.CreateDirectory(destination);
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                entry.DataStream?.CopyTo(output);
            }

            SetExtractedUnixMode(destination, descriptor.Mode);
        }

        foreach (var descriptor in entries.Values.Where(static item => item.Kind == NativeArchiveEntryKind.SymbolicLink))
        {
            var destination = CombineArchivePath(destinationRoot, descriptor.Name);
            EnsureNoLinkedExistingPathComponents(Path.GetDirectoryName(destination)!);
            if (!IsWindowsHost())
            {
                File.CreateSymbolicLink(destination, descriptor.LinkName!);
                continue;
            }

            var targetName = validated.ResolvedSymlinkTargets[descriptor.Name];
            MaterializeValidatedArchiveTarget(destinationRoot, destination, targetName, validated);
        }

        foreach (var descriptor in entries.Values
                     .Where(static item => item.Kind == NativeArchiveEntryKind.Directory)
                     .OrderByDescending(static item => item.Name.Length))
        {
            SetExtractedUnixMode(CombineArchivePath(destinationRoot, descriptor.Name), descriptor.Mode);
        }

        if (!sawGlobalHeader)
        {
            Fail("Tracked source archive is missing the Git provenance global header.");
        }
    }

    private static void MaterializeValidatedArchiveTarget(
        string extractedRoot,
        string destination,
        string targetName,
        ValidatedTrackedSourceArchive validated)
    {
        if (validated.Entries.TryGetValue(targetName, out var target)
            && target.Kind == NativeArchiveEntryKind.RegularFile)
        {
            var source = CombineArchivePath(extractedRoot, targetName);
            EnsureNoLinkedExistingPathComponents(source);
            if (!File.Exists(source) || File.GetAttributes(source).HasFlag(FileAttributes.ReparsePoint))
            {
                Fail("Validated tracked source regular-file link target was not safely materialized.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                input.CopyTo(output);
            }

            SetExtractedUnixMode(destination, target.Mode);
            return;
        }

        var prefix = targetName + "/";
        var children = validated.Entries.Keys
            .Where(path => path.StartsWith(prefix, StringComparison.Ordinal))
            .Select(path => path[prefix.Length..].Split('/')[0])
            .Distinct(StringComparer.Ordinal)
            .OrderBy(static name => name, StringComparer.Ordinal)
            .ToArray();
        if (children.Length == 0)
        {
            Fail("Validated tracked source directory-link target has no tracked materialization entries.");
        }

        Directory.CreateDirectory(destination);
        foreach (var child in children)
        {
            var childTarget = targetName + "/" + child;
            var childDestination = Path.Combine(destination, child);
            if (validated.Entries.TryGetValue(childTarget, out var childEntry)
                && childEntry.Kind == NativeArchiveEntryKind.SymbolicLink)
            {
                MaterializeValidatedArchiveTarget(extractedRoot, childDestination, validated.ResolvedSymlinkTargets[childTarget], validated);
            }
            else
            {
                MaterializeValidatedArchiveTarget(extractedRoot, childDestination, childTarget, validated);
            }
        }

        if (target is not null && target.Kind == NativeArchiveEntryKind.Directory)
        {
            SetExtractedUnixMode(destination, target.Mode);
        }
    }

    private static ValidatedTrackedSourceArchive ReadAndValidateTrackedSourceArchive(
        Stream archive,
        string expectedParentGitlink)
    {
        var entries = new Dictionary<string, NativeArchiveEntry>(StringComparer.Ordinal);
        ArchivePaxHeader? globalHeaderProof = null;
        using var reader = new TarReader(archive, leaveOpen: true);
        var sawGlobalHeader = false;
        var sawMaterialEntry = false;
        TarEntry? entry;
        while ((entry = reader.GetNextEntry(copyData: false)) is not null)
        {
            if (entry.EntryType == TarEntryType.GlobalExtendedAttributes)
            {
                ValidateGitArchiveGlobalHeader(entry, expectedParentGitlink, ref sawGlobalHeader, sawMaterialEntry);
                globalHeaderProof = CaptureArchivePaxHeader(entry);
                continue;
            }

            if (!sawGlobalHeader)
            {
                Fail("Tracked source archive material entries must follow the Git provenance global header.");
            }

            RejectLocalExtendedHeader(entry);
            sawMaterialEntry = true;
            var name = NormalizeArchiveEntryName(entry.Name);
            var kind = entry.EntryType switch
            {
                TarEntryType.Directory => NativeArchiveEntryKind.Directory,
                TarEntryType.RegularFile or TarEntryType.V7RegularFile or TarEntryType.ContiguousFile => NativeArchiveEntryKind.RegularFile,
                TarEntryType.SymbolicLink => NativeArchiveEntryKind.SymbolicLink,
                _ => throw new ToolFailureException($"Tracked source archive contains unsupported entry type for '{name}'."),
            };
            var linkName = kind == NativeArchiveEntryKind.SymbolicLink
                ? NormalizeArchiveLinkTarget(name, entry.LinkName ?? string.Empty)
                : null;
            var payloadSha256 = kind == NativeArchiveEntryKind.RegularFile
                ? GetStreamSha256(entry.DataStream ?? Stream.Null)
                : null;
            if (!entries.TryAdd(name, new NativeArchiveEntry(
                    name,
                    kind,
                    entry.EntryType,
                    linkName,
                    entry.Mode,
                    entry.ModificationTime,
                    entry.Uid,
                    entry.Gid,
                    payloadSha256)))
            {
                Fail($"Tracked source archive contains duplicate entry '{name}'.");
            }
        }

        if (!sawGlobalHeader)
        {
            Fail("Tracked source archive is missing the Git provenance global header.");
        }

        foreach (var descriptor in entries.Values)
        {
            foreach (var ancestor in EnumerateArchiveAncestors(descriptor.Name))
            {
                if (entries.TryGetValue(ancestor, out var ancestorEntry)
                    && ancestorEntry.Kind != NativeArchiveEntryKind.Directory)
                {
                    Fail($"Tracked source archive entry '{descriptor.Name}' descends through a non-directory entry.");
                }
            }
        }

        var resolvedSymlinkTargets = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var descriptor in entries.Values.Where(static item => item.Kind == NativeArchiveEntryKind.SymbolicLink))
        {
            resolvedSymlinkTargets.Add(descriptor.Name, ResolveArchiveSymlinkTarget(descriptor, entries));
        }

        return new ValidatedTrackedSourceArchive(
            entries,
            resolvedSymlinkTargets,
            globalHeaderProof ?? throw new ToolFailureException("Tracked source archive is missing the Git provenance global header."));
    }

    private static ArchivePaxHeader CaptureArchivePaxHeader(TarEntry entry)
    {
        var global = (PaxGlobalExtendedAttributesTarEntry)entry;
        return new ArchivePaxHeader(
            entry.Name,
            entry.EntryType,
            entry.Format,
            entry.Mode,
            entry.ModificationTime,
            entry.Uid,
            entry.Gid,
            global.UserName,
            global.GroupName,
            entry.LinkName,
            global.DeviceMajor,
            global.DeviceMinor,
            global.GlobalExtendedAttributes.OrderBy(static pair => pair.Key, StringComparer.Ordinal)
                .Select(static pair => new KeyValuePair<string, string>(pair.Key, pair.Value))
                .ToArray());
    }

    private static string GetStreamSha256(Stream stream) =>
        Convert.ToHexStringLower(SHA256.HashData(stream));

    private static void ValidateGitArchiveGlobalHeader(
        TarEntry entry,
        string expectedParentGitlink,
        ref bool sawGlobalHeader,
        bool sawMaterialEntry)
    {
        if (sawGlobalHeader || sawMaterialEntry)
        {
            Fail("Tracked source archive contains a duplicate or out-of-order Git provenance global header.");
        }

        if (entry is not PaxGlobalExtendedAttributesTarEntry globalHeader
            || !string.Equals(entry.Name, "pax_global_header", StringComparison.Ordinal)
            || globalHeader.GlobalExtendedAttributes.Count != 1
            || !globalHeader.GlobalExtendedAttributes.TryGetValue("comment", out var comment)
            || !string.Equals(comment, expectedParentGitlink, StringComparison.Ordinal))
        {
            Fail("Tracked source archive Git provenance global header does not exactly match the parent gitlink.");
        }

        sawGlobalHeader = true;
    }

    private static void RejectLocalExtendedHeader(TarEntry entry)
    {
        if (entry is PaxTarEntry)
        {
            Fail("Tracked source archive contains a local extended header.");
        }
    }

    private static string NormalizeArchiveEntryName(string name)
    {
        var normalized = name.TrimEnd('/');
        if (normalized.Length == 0
            || normalized[0] == '/'
            || normalized.Contains('\\')
            || normalized.Contains('\0')
            || Path.IsPathRooted(normalized))
        {
            Fail("Tracked source archive contains an unsafe or absolute entry path.");
        }

        var segments = normalized.Split('/');
        if (segments.Any(static segment => segment.Length == 0 || segment is "." or ".."))
        {
            Fail("Tracked source archive contains an unsafe traversal entry path.");
        }

        return normalized;
    }

    private static string NormalizeArchiveLinkTarget(string entryName, string? linkName)
    {
        if (string.IsNullOrEmpty(linkName)
            || linkName[0] == '/'
            || linkName.Contains('\\')
            || linkName.Contains('\0')
            || Path.IsPathRooted(linkName))
        {
            Fail($"Tracked source archive symlink '{entryName}' has an unsafe or absolute target.");
        }

        var safeLinkName = linkName!;
        _ = ResolveRelativeArchivePath(GetArchiveParent(entryName), safeLinkName, entryName);
        return safeLinkName;
    }

    private static string ResolveArchiveSymlinkTarget(
        NativeArchiveEntry descriptor,
        IReadOnlyDictionary<string, NativeArchiveEntry> entries)
    {
        var current = ResolveRelativeArchivePath(GetArchiveParent(descriptor.Name), descriptor.LinkName!, descriptor.Name);
        var visited = new HashSet<string>(StringComparer.Ordinal) { descriptor.Name };
        while (true)
        {
            var symlinkPath = FindArchiveSymlinkPrefix(current, entries);
            if (symlinkPath is null)
            {
                if (!entries.ContainsKey(current)
                    && !entries.Keys.Any(path => path.StartsWith(current + "/", StringComparison.Ordinal)))
                {
                    Fail($"Tracked source archive symlink '{descriptor.Name}' targets a missing in-tree entry.");
                }

                return current;
            }

            if (!visited.Add(symlinkPath))
            {
                Fail($"Tracked source archive symlink '{descriptor.Name}' forms a link cycle.");
            }

            var linked = entries[symlinkPath];
            var remainder = current.Length == symlinkPath.Length ? string.Empty : current[(symlinkPath.Length + 1)..];
            current = ResolveRelativeArchivePath(GetArchiveParent(symlinkPath), linked.LinkName!, descriptor.Name);
            if (remainder.Length > 0)
            {
                current = ResolveRelativeArchivePath(current, remainder, descriptor.Name);
            }
        }
    }

    private static string? FindArchiveSymlinkPrefix(string path, IReadOnlyDictionary<string, NativeArchiveEntry> entries)
    {
        var current = string.Empty;
        foreach (var segment in path.Split('/'))
        {
            current = current.Length == 0 ? segment : $"{current}/{segment}";
            if (entries.TryGetValue(current, out var entry) && entry.Kind == NativeArchiveEntryKind.SymbolicLink)
            {
                return current;
            }
        }

        return null;
    }

    private static string ResolveRelativeArchivePath(string basePath, string relativePath, string linkName)
    {
        var segments = new List<string>();
        if (basePath.Length > 0)
        {
            segments.AddRange(basePath.Split('/'));
        }

        foreach (var segment in relativePath.Split('/'))
        {
            if (segment.Length == 0 || segment == ".")
            {
                continue;
            }

            if (segment == "..")
            {
                if (segments.Count == 0)
                {
                    Fail($"Tracked source archive symlink '{linkName}' escapes the source root.");
                }

                segments.RemoveAt(segments.Count - 1);
                continue;
            }

            segments.Add(segment);
        }

        if (segments.Count == 0)
        {
            Fail($"Tracked source archive symlink '{linkName}' does not select an in-tree target.");
        }

        return string.Join('/', segments);
    }

    private static IEnumerable<string> EnumerateArchiveAncestors(string name)
    {
        var separator = name.IndexOf('/');
        while (separator >= 0)
        {
            yield return name[..separator];
            separator = name.IndexOf('/', separator + 1);
        }
    }

    private static string GetArchiveParent(string name)
    {
        var separator = name.LastIndexOf('/');
        return separator < 0 ? string.Empty : name[..separator];
    }

    private static string CombineArchivePath(string root, string relativePath)
    {
        var result = relativePath.Split('/').Aggregate(root, static (current, segment) => Path.Combine(current, segment));
        EnsureContainedPath(root, result, "Tracked source archive entry escaped the native Bun workspace.");
        return result;
    }

    private static void SetExtractedUnixMode(string path, UnixFileMode mode)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, mode);
        }
    }

    private static void NormalizeAndVerifyMaterializedBuildInput(string buildRoot, SidecarBuildInputProof proof)
    {
        var exportedProofFiles = ReadPlannedWorkspaceFiles(buildRoot, proof.SelectedSourceFilePaths);
        foreach (var (relativePath, bytes) in exportedProofFiles)
        {
            if (!proof.MatchesSelectedSource(relativePath, bytes))
            {
                Fail($"Exact parent-gitlink export input '{relativePath}' does not match the immutable selected-source normalization proof.");
            }
        }

        var sourceFiles = proof.NormalizationPlan.InputFilePaths.ToDictionary(
            static path => path,
            path => exportedProofFiles[path],
            StringComparer.Ordinal);

        BunBuildInputNormalizationResult normalized;
        try
        {
            normalized = BunBuildInputNormalizer.Apply(proof.NormalizationPlan, sourceFiles);
        }
        catch (InvalidDataException exception)
        {
            throw new ToolFailureException(exception.Message, exception);
        }

        foreach (var (relativePath, bytes) in normalized.Files)
        {
            WriteWorkspaceFileAtomically(buildRoot, relativePath, bytes);
        }

        VerifyMaterializedSelectedSource(buildRoot, proof);
    }

    private static void VerifyMaterializedSelectedSource(string buildRoot, SidecarBuildInputProof proof)
    {
        var materializedFiles = ReadPlannedWorkspaceFiles(buildRoot, proof.SelectedSourceFilePaths);
        foreach (var (relativePath, actualBytes) in materializedFiles)
        {
            var expectedBytes = proof.CopyExpectedMaterializedSource(relativePath);
            if (!actualBytes.AsSpan().SequenceEqual(expectedBytes))
            {
                Fail($"Bun build workspace source proof does not match selected source for '{relativePath}'.");
            }
        }
    }

    private static Dictionary<string, byte[]> ReadPlannedWorkspaceFiles(string buildRoot, IReadOnlyList<string> relativePaths)
    {
        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var relativePath in relativePaths)
        {
            var path = CombineArchivePath(buildRoot, relativePath);
            if (!File.Exists(path) || File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
            {
                Fail($"Bun build workspace is missing required regular normalization input '{relativePath}'.");
            }

            EnsureNoLinkedExistingPathComponents(path);
            files.Add(relativePath, File.ReadAllBytes(path));
        }

        return files;
    }

    private static void WriteWorkspaceFileAtomically(string buildRoot, string relativePath, byte[] bytes)
    {
        var path = CombineArchivePath(buildRoot, relativePath);
        EnsureNoLinkedExistingPathComponents(path);
        var mode = OperatingSystem.IsWindows() ? default : File.GetUnixFileMode(path);
        var temporaryPath = path + $".oca-normalize-{Guid.NewGuid():N}";
        EnsureContainedPath(buildRoot, temporaryPath, "Native Bun normalization temporary file escaped the workspace.");
        try
        {
            File.WriteAllBytes(temporaryPath, bytes);
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(temporaryPath, mode);
            }

            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private static void PromoteNativeBuildWorkspace(string ownedRoot, string temporarySource, string buildRoot)
    {
        var backupRoot = Path.Combine(ownedRoot, $".{Path.GetFileName(buildRoot)}.old-{Guid.NewGuid():N}");
        EnsureContainedPath(ownedRoot, backupRoot, "Native Bun workspace backup escaped its owned root.");
        EnsureNoLinkedExistingPathComponents(buildRoot);
        var hadExisting = Directory.Exists(buildRoot);
        if (hadExisting)
        {
            Directory.Move(buildRoot, backupRoot);
        }

        try
        {
            Directory.Move(temporarySource, buildRoot);
        }
        catch
        {
            if (hadExisting && Directory.Exists(backupRoot) && !Directory.Exists(buildRoot))
            {
                Directory.Move(backupRoot, buildRoot);
            }

            throw;
        }

        if (hadExisting)
        {
            EnsureContainedPath(ownedRoot, backupRoot, "Native Bun workspace backup cleanup escaped its owned root.");
            EnsureNoLinkedExistingPathComponents(backupRoot);
            DeleteDirectoryTreeIfExists(backupRoot);
        }
    }

    private static async Task<WindowsBunBuildWorkspace> RefreshWindowsBunBuildWorkspaceAsync(
        string repoRoot,
        string sourceRoot,
        SidecarBuildInputProof buildInputProof,
        GitTool git,
        string? reason)
    {
        var identity = buildInputProof.IdentityState.Identity;
        var identityHash = buildInputProof.IdentityState.IdentityHash;
        var workspaceIdentity = await CreateWindowsBuildWorkspaceIdentityAsync(repoRoot, git).ConfigureAwait(false);
        var paths = GetWindowsBunBuildWorkspacePaths(workspaceIdentity.Discriminator, identityHash);
        EnsureWindowsBuildWorkspaceOwned(paths);
        WriteStep(string.IsNullOrWhiteSpace(reason)
            ? $"Refreshing Windows-local Bun build workspace: {paths.BuildRoot}"
            : $"Refreshing Windows-local Bun build workspace {reason}: {paths.BuildRoot}");

        EnsureOwnedTemporaryDirectory(paths.OwnedRoot, paths.WorkspaceRoot);
        EnsureWindowsBuildWorkspaceOwned(paths);
        if (File.Exists(paths.StampPath))
        {
            EnsureWindowsBuildWorkspaceOwned(paths);
            File.Delete(paths.StampPath);
        }

        EnsureWindowsBuildWorkspaceOwned(paths);
        DeleteDirectoryTreeIfExists(paths.BuildRoot);

        EnsureWindowsBuildWorkspaceOwned(paths);
        Directory.CreateDirectory(paths.BuildRoot);
        await ExtractExactGitlinkTrackedSourceAsync(
            repoRoot,
            sourceRoot,
            paths.BuildRoot,
            buildInputProof,
            git,
            "Windows-local Bun build workspace").ConfigureAwait(false);

        NormalizeAndVerifyMaterializedBuildInput(paths.BuildRoot, buildInputProof);
        EnsureWindowsBuildWorkspaceOwned(paths);

        var stamp = new WindowsBuildWorkspaceStamp(
            SchemaVersion: StampSchemaVersion,
            WrittenAtUtc: DateTimeOffset.UtcNow.ToString("O"),
            IdentityHash: identityHash,
            ParentGitlink: identity.ParentGitlink,
            UpstreamCommit: identity.UpstreamCommit,
            CheckoutDiscriminator: workspaceIdentity.Discriminator,
            NormalizationPlanFingerprint: buildInputProof.NormalizationPlan.Fingerprint,
            NormalizationInputPaths: buildInputProof.NormalizationPlan.InputFilePaths.ToArray());
        File.WriteAllText(paths.StampPath, JsonSerializer.Serialize(stamp, CompactJsonOptions), Encoding.UTF8);
        return new WindowsBunBuildWorkspace(
            paths.BuildRoot,
            WasReusedWindowsLocalWorkspace: false,
            new WindowsBuildWorkspaceValidation(paths, workspaceIdentity));
    }

    private static async Task<WindowsBuildWorkspaceIdentity> CreateWindowsBuildWorkspaceIdentityAsync(string repoRoot, GitTool git)
    {
        var gitReportedRoot = await InvokeGitTextAsync(
            git,
            ["rev-parse", "--show-toplevel"],
            repoRoot,
            "Unable to derive the canonical Git worktree identity for the Windows Bun workspace.").ConfigureAwait(false);
        var canonicalIdentity = CanonicalizeGitWorktreeIdentity(gitReportedRoot, git.WslDistroName);
        return new WindowsBuildWorkspaceIdentity(GetStringSha256(LengthDelimited("windows-bun-workspace-v2", canonicalIdentity)));
    }

    internal static string CanonicalizeGitWorktreeIdentity(string gitReportedRoot, string? wslDistroName)
    {
        if (string.IsNullOrWhiteSpace(gitReportedRoot))
        {
            Fail("Git reported an empty worktree identity.");
        }

        var value = gitReportedRoot.Trim().Replace('/', '\\').TrimEnd('\\');
        foreach (var prefix in new[] { @"\\wsl.localhost\", @"\\wsl$\" })
        {
            if (!value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var remainder = value[prefix.Length..];
            var separator = remainder.IndexOf('\\');
            if (separator <= 0)
            {
                Fail("Git reported an invalid WSL UNC worktree identity.");
            }

            return CanonicalWslIdentity(remainder[..separator], "/" + remainder[(separator + 1)..].Replace('\\', '/'));
        }

        if (!string.IsNullOrWhiteSpace(wslDistroName))
        {
            return CanonicalWslIdentity(wslDistroName!, gitReportedRoot);
        }

        if (OperatingSystem.IsWindows())
        {
            value = TryConvertMappedDriveToUnc(value).Replace('/', '\\').TrimEnd('\\');
        }

        return "windows:" + value.ToUpperInvariant();
    }

    private static string CanonicalWslIdentity(string distro, string linuxPath)
    {
        var normalizedPath = "/" + string.Join('/', linuxPath.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries));
        return $"wsl:{distro.Trim().ToUpperInvariant()}:{normalizedPath}";
    }

    private static string LengthDelimited(params string[] values) =>
        string.Concat(values.Select(static value => $"{Encoding.UTF8.GetByteCount(value)}:{value}"));

    private static WindowsBuildWorkspacePaths GetWindowsBunBuildWorkspacePaths(string checkoutDiscriminator, string identityHash)
    {
        var workspaceKey = GetStringSha256(LengthDelimited("windows-bun-workspace-path-v1", checkoutDiscriminator, identityHash));
        var ownedRoot = Path.Combine(GetTempPath(), "oca-b");
        var workspaceRoot = Path.Combine(ownedRoot, workspaceKey[..16]);
        var buildRoot = Path.Combine(workspaceRoot, "s");
        var workspaceStampPath = Path.Combine(workspaceRoot, "workspace.stamp.json");
        return new WindowsBuildWorkspacePaths(ownedRoot, workspaceRoot, buildRoot, workspaceStampPath);
    }

    private static void EnsureOwnedTemporaryDirectory(string temporaryRoot, string ownedRoot)
    {
        var fullTemporaryRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(temporaryRoot));
        var fullOwnedRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(ownedRoot));
        EnsureContainedPath(fullTemporaryRoot, fullOwnedRoot, "Windows Bun workspace escaped its owned temporary root.");
        EnsureNoLinkedExistingPathComponents(fullTemporaryRoot);
        EnsureNoLinkedExistingPathComponents(fullOwnedRoot);
        Directory.CreateDirectory(fullTemporaryRoot);
        EnsureNoLinkedExistingPathComponents(fullTemporaryRoot);
        Directory.CreateDirectory(fullOwnedRoot);
        EnsureNoLinkedExistingPathComponents(fullOwnedRoot);
    }

    private static void EnsureWindowsBuildWorkspaceOwned(WindowsBuildWorkspacePaths paths)
    {
        EnsureContainedPath(paths.OwnedRoot, paths.WorkspaceRoot, "Windows Bun workspace escaped its owned temporary root.");
        EnsureContainedPath(paths.WorkspaceRoot, paths.BuildRoot, "Windows Bun build root escaped its workspace root.");
        EnsureContainedPath(paths.WorkspaceRoot, paths.StampPath, "Windows Bun workspace stamp escaped its workspace root.");
        EnsureNoLinkedExistingPathComponents(paths.OwnedRoot);
        EnsureNoLinkedExistingPathComponents(paths.WorkspaceRoot);
        EnsureNoLinkedExistingPathComponents(paths.BuildRoot);
        EnsureNoLinkedExistingPathComponents(paths.StampPath);
    }

    private static async Task ExtractExactGitlinkTrackedSourceAsync(
        string repoRoot,
        string sourceRoot,
        string destinationRoot,
        SidecarBuildInputProof buildInputProof,
        GitTool git,
        string routeName)
    {
        var archiveRoot = Path.Combine(repoRoot, "artifacts", "opencode-sidecars", "dev", "source-archives", "windows");
        EnsureOwnedDirectory(repoRoot, archiveRoot);
        var archivePath = Path.Combine(archiveRoot, $"{Guid.NewGuid():N}.tar");
        EnsureContainedPath(archiveRoot, archivePath, "Tracked source archive escaped its task-owned root.");
        try
        {
            await InvokeGitAsync(
                git,
                ["archive", "--format=tar", "--output", GetGitWorkingDirectory(git, archivePath), buildInputProof.ParentGitlink],
                sourceRoot,
                $"Unable to export exact parent-gitlink tracked source for the {routeName}.").ConfigureAwait(false);
            if (!File.Exists(archivePath))
            {
                Fail($"Git archive did not produce the exact parent-gitlink tracked source export for the {routeName}.");
            }

            ExtractTrackedSourceArchive(archivePath, destinationRoot, buildInputProof.ParentGitlink);
        }
        finally
        {
            if (File.Exists(archivePath))
            {
                File.Delete(archivePath);
            }
        }
    }

    private static bool IsWindowsBuildWorkspaceCurrent(
        WindowsBuildWorkspacePaths paths,
        SidecarBuildInputProof buildInputProof,
        WindowsBuildWorkspaceIdentity workspaceIdentity)
    {
        var identity = buildInputProof.IdentityState.Identity;
        var identityHash = buildInputProof.IdentityState.IdentityHash;
        if (!Directory.Exists(paths.BuildRoot) || !File.Exists(paths.StampPath) || !HasRequiredWindowsBuildWorkspaceInputs(paths.BuildRoot))
        {
            return false;
        }

        try
        {
            EnsureWindowsBuildWorkspaceOwned(paths);
            using var document = JsonDocument.Parse(File.ReadAllText(paths.StampPath));
            var root = document.RootElement;
            if (!HasIntProperty(root, "schemaVersion", StampSchemaVersion)
                || !HasStringProperty(root, "identityHash", identityHash)
                || !HasStringProperty(root, "parentGitlink", identity.ParentGitlink)
                || !HasStringProperty(root, "upstreamCommit", identity.UpstreamCommit)
                || !HasStringProperty(root, "checkoutDiscriminator", workspaceIdentity.Discriminator)
                || !HasStringProperty(root, "normalizationPlanFingerprint", buildInputProof.NormalizationPlan.Fingerprint)
                || !root.TryGetProperty("normalizationInputPaths", out var normalizationInputPaths)
                || normalizationInputPaths.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            if (!JsonStringArrayEquals(normalizationInputPaths, buildInputProof.NormalizationPlan.InputFilePaths))
            {
                return false;
            }

            VerifyMaterializedSelectedSource(paths.BuildRoot, buildInputProof);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool JsonStringArrayEquals(JsonElement actual, IReadOnlyList<string> expected)
    {
        if (actual.GetArrayLength() != expected.Count)
        {
            return false;
        }

        for (var index = 0; index < expected.Count; index++)
        {
            if (actual[index].ValueKind != JsonValueKind.String
                || !string.Equals(actual[index].GetString(), expected[index], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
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
        if (!TryGetFileAttributes(path, out var attributes))
        {
            return;
        }

        if (attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            DeleteFileSystemEntry(path);
            return;
        }

        if (!attributes.HasFlag(FileAttributes.Directory))
        {
            Fail($"Expected directory tree cleanup root '{path}' is not a directory.");
        }

        DeleteDirectoryTree(path);
    }

    private static bool TryGetFileAttributes(string path, out FileAttributes attributes)
    {
        try
        {
            attributes = File.GetAttributes(path);
            return true;
        }
        catch (FileNotFoundException)
        {
            attributes = default;
            return false;
        }
        catch (DirectoryNotFoundException)
        {
            attributes = default;
            return false;
        }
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
            var currentAttributes = File.GetAttributes(current);
            if (currentAttributes.HasFlag(FileAttributes.ReparsePoint))
            {
                continue;
            }

            foreach (var child in Directory.EnumerateDirectories(current))
            {
                if (string.Equals(Path.GetFileName(child), directoryName, StringComparison.OrdinalIgnoreCase))
                {
                    matches.Add(child);
                    continue;
                }

                if (File.GetAttributes(child).HasFlag(FileAttributes.ReparsePoint))
                {
                    continue;
                }

                pending.Push(child);
            }
        }

        return matches;
    }

    private static string ResolveBunCommandPath()
    {
        var resolved = ResolveExistingBunPath(
            Environment.GetEnvironmentVariable("PATH"),
            Environment.GetEnvironmentVariable("BUN_INSTALL"),
            [
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                Environment.GetEnvironmentVariable("HOME"),
                Environment.GetEnvironmentVariable("USERPROFILE"),
            ],
            IsRunnableBunExecutable);
        if (!string.IsNullOrWhiteSpace(resolved))
        {
            return resolved;
        }

        Fail("Required tool 'bun' was not found in PATH, $BUN_INSTALL/bin, the user Bun install directories, or the supported system install locations. Install Bun before building the repo-recorded OpenCode dev sidecar.");
        return "bun";
    }

    internal static string? ResolveExistingBunPath(
        string? pathValue,
        string? bunInstall,
        IEnumerable<string?> userHomePaths,
        Func<string, bool> isRunnableExecutable,
        IEnumerable<string?>? systemDirectories = null,
        bool? isWindowsOverride = null)
    {
        ArgumentNullException.ThrowIfNull(userHomePaths);
        ArgumentNullException.ThrowIfNull(isRunnableExecutable);

        var isWindows = isWindowsOverride ?? OperatingSystem.IsWindows();
        var executableName = isWindows ? "bun.exe" : "bun";
        var comparer = isWindows ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var candidateDirectories = new List<string>();

        if (!string.IsNullOrWhiteSpace(pathValue))
        {
            foreach (var pathEntry in pathValue.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                AddNormalizedDirectory(pathEntry);
            }
        }

        var normalizedBunInstall = TryNormalizeAbsoluteBunDirectory(bunInstall);
        if (normalizedBunInstall is not null)
        {
            AddNormalizedDirectory(Path.Combine(normalizedBunInstall, "bin"));
        }

        foreach (var homePath in userHomePaths)
        {
            var home = TryNormalizeAbsoluteBunDirectory(homePath);
            if (home is null)
            {
                continue;
            }

            AddNormalizedDirectory(Path.Combine(home, ".bun", "bin"));
            AddNormalizedDirectory(Path.Combine(home, ".local", "share", "bun", "bin"));
        }

        foreach (var systemDirectory in systemDirectories ?? GetSupportedBunSystemDirectories(
                     isWindows,
                     OperatingSystem.IsMacOS(),
                     OperatingSystem.IsLinux()))
        {
            AddNormalizedDirectory(systemDirectory);
        }

        foreach (var directory in candidateDirectories.Distinct(comparer))
        {
            var match = TryResolveExistingFile(Path.Combine(directory, executableName), isRunnableExecutable);
            if (!string.IsNullOrWhiteSpace(match))
            {
                return match;
            }
        }

        return null;

        void AddNormalizedDirectory(string? directory)
        {
            var normalized = TryNormalizeAbsoluteBunDirectory(directory);
            if (normalized is not null)
            {
                candidateDirectories.Add(normalized);
            }
        }
    }

    internal static IEnumerable<string> GetSupportedBunSystemDirectories(bool isWindows, bool isMacOS, bool isLinux)
    {
        if (isWindows)
        {
            yield break;
        }

        yield return "/usr/local/bin";
        yield return "/usr/bin";
        yield return "/opt/bun/bin";
        if (isMacOS)
        {
            yield return "/opt/homebrew/bin";
        }
        else if (isLinux)
        {
            yield return "/home/linuxbrew/.linuxbrew/bin";
        }
    }

    private static string? TryNormalizeAbsoluteBunDirectory(string? value)
    {
        var normalized = value?.Trim();
        while (!string.IsNullOrEmpty(normalized)
               && normalized.Length >= 2
               && normalized[0] == '"'
               && normalized[^1] == '"')
        {
            normalized = normalized[1..^1].Trim();
        }

        if (string.IsNullOrWhiteSpace(normalized)
            || normalized.Contains('"')
            || normalized.Any(char.IsControl)
            || normalized.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries).Any(static segment => segment == "..")
            || !Path.IsPathFullyQualified(normalized))
        {
            return null;
        }

        try
        {
            return Path.GetFullPath(normalized);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    internal static bool IsRunnableBunExecutable(string path)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        if (OperatingSystem.IsWindows())
        {
            return string.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase);
        }

        try
        {
            const int executeAccessMode = 1;
            return CheckUnixAccess(path, executeAccessMode) == 0;
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            return false;
        }
    }

    [DllImport("libc", EntryPoint = "access", SetLastError = true)]
    private static extern int CheckUnixAccess(string path, int mode);

    private static string ResolveCommandPath(string name)
    {
        if (Path.IsPathFullyQualified(name) && File.Exists(name))
        {
            return Path.GetFullPath(name);
        }

        var resolved = TryResolveCommandPath(name, Environment.GetEnvironmentVariable("PATH"), File.Exists);
        if (!string.IsNullOrWhiteSpace(resolved))
        {
            return resolved;
        }

        Fail($"Required tool '{name}' was not found. Install it or set PATH so the DebugHost can build the repo-recorded OpenCode dev sidecar.");
        return name;
    }

    private static string? TryResolveCommandPath(string name, string? pathValue, Func<string, bool> fileExists)
    {
        if (!string.IsNullOrWhiteSpace(pathValue))
        {
            var extensions = GetExecutableExtensions(name);
            foreach (var directory in pathValue.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                foreach (var extension in extensions)
                {
                    var candidate = Path.Combine(directory.Trim().Trim('"'), name + extension);
                    var match = TryResolveExistingFile(candidate, fileExists);
                    if (!string.IsNullOrWhiteSpace(match))
                    {
                        return match;
                    }
                }
            }
        }

        return null;
    }

    private static string? TryResolveExistingFile(string candidate, Func<string, bool> fileExists)
    {
        try
        {
            var fullPath = Path.GetFullPath(candidate);
            return fileExists(fullPath) ? fullPath : null;
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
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
        if (IsWindowsHost()
            && TryResolveWslCheckout(repoRoot, out var distroName, out var linuxRepoRoot))
        {
            if (!IsUbuntuDistroName(distroName))
            {
                Fail("The inferred WSL checkout distro must be Ubuntu or Ubuntu-* exactly, with a non-empty suffix containing only ASCII letters, digits, dot, underscore, or hyphen.");
            }

            var wslPath = ResolveWslExecutablePath();
            var displayPath = $"{wslPath} --distribution {distroName} --exec git";
            WriteStep("Using WSL git for WSL checkout checks.");
            return new GitTool(wslPath, displayPath, distroName, Path.GetFullPath(repoRoot), linuxRepoRoot);
        }

        var gitPath = ResolveCommandPath("git");
        return new GitTool(gitPath, gitPath, WslDistroName: null, WindowsRepoRoot: null, LinuxRepoRoot: null);
    }

    private static bool TryResolveWslCheckout(string repoRoot, out string distroName, out string linuxRepoRoot)
    {
        var testResolution = WslCheckoutForTesting?.Invoke(repoRoot);
        if (testResolution is not null)
        {
            distroName = testResolution.Value.DistroName;
            linuxRepoRoot = testResolution.Value.LinuxRepoRoot;
            return true;
        }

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
        bool redirectStandardInput = false,
        bool redactDisplay = false,
        string diagnosticStage = "child-process")
    {
        var request = CreateProcessRequest(filePath, arguments, workingDirectory, environment, streamOutput: false, timeout, clearEnvironment, redirectStandardInput, redactDisplay, diagnosticStage);
        var result = await RunProcessAsync(request).ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            FailTool(failureMessage, request, result);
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
        bool redirectStandardInput = false,
        bool redactDisplay = false,
        bool trimOuterWhitespace = true,
        string diagnosticStage = "child-process")
    {
        var request = CreateProcessRequest(filePath, arguments, workingDirectory, environment, streamOutput: false, timeout, clearEnvironment, redirectStandardInput, redactDisplay, diagnosticStage);
        var result = await RunProcessAsync(request).ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            FailTool(failureMessage, request, result);
        }

        return trimOuterWhitespace
            ? result.CombinedOutput.Trim()
            : result.CombinedOutput.TrimEnd('\r', '\n');
    }

    private static async Task<string?> TryInvokeToolTextAsync(
        string filePath,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        IReadOnlyDictionary<string, string>? environment = null,
        bool clearEnvironment = false,
        bool redirectStandardInput = false)
    {
        var request = CreateProcessRequest(filePath, arguments, workingDirectory, environment, streamOutput: false, timeout: null, clearEnvironment, redirectStandardInput, redactDisplay: clearEnvironment, diagnosticStage: "child-process-probe");
        var result = await RunProcessAsync(request).ConfigureAwait(false);
        return result.ExitCode == 0 ? result.CombinedOutput.Trim() : null;
    }

    private static Task InvokeWslAsync(
        string wslPath,
        string distro,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        string failureMessage,
        bool redactDisplay = false,
        string diagnosticStage = "managed-wsl-process")
    {
        var invocation = CreateWslInvocation(wslPath, distro, arguments);
        return InvokeToolAsync(invocation.FilePath, invocation.Arguments, invocation.WorkingDirectory, CreateWslHostEnvironment(), failureMessage, timeout, clearEnvironment: true, redirectStandardInput: true, redactDisplay: true, diagnosticStage: diagnosticStage);
    }

    private static Task<string> InvokeWslTextAsync(
        string wslPath,
        string distro,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        string failureMessage,
        bool redactDisplay = false,
        bool trimOuterWhitespace = true,
        string diagnosticStage = "managed-wsl-process")
    {
        var invocation = CreateWslInvocation(wslPath, distro, arguments);
        return InvokeToolTextAsync(invocation.FilePath, invocation.Arguments, invocation.WorkingDirectory, failureMessage, CreateWslHostEnvironment(), timeout, clearEnvironment: true, redirectStandardInput: true, redactDisplay: true, trimOuterWhitespace: trimOuterWhitespace, diagnosticStage: diagnosticStage);
    }

    private static Task<string> InvokeWslHostTextAsync(
        string wslPath,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        string failureMessage)
    {
        return InvokeToolTextAsync(wslPath, arguments, GetWindowsToolWorkingDirectory(), failureMessage, CreateWslHostEnvironment(), timeout, clearEnvironment: true, redirectStandardInput: true, redactDisplay: true, diagnosticStage: "managed-wsl-distro-discovery");
    }

    private static ToolInvocation CreateWslInvocation(string wslPath, string distro, IReadOnlyList<string> arguments)
    {
        if (!IsUbuntuDistroName(distro))
        {
            Fail("Refusing to invoke WSL with a distro name outside the exact managed Ubuntu grammar.");
        }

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
        string failureMessage = "Git command failed.",
        bool redactDisplay = false,
        string diagnosticStage = "git-process")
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
            redirectStandardInput: git.WslDistroName is not null,
            redactDisplay: redactDisplay || git.WslDistroName is not null,
            diagnosticStage: diagnosticStage);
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
            redirectStandardInput: git.WslDistroName is not null,
            redactDisplay: git.WslDistroName is not null,
            diagnosticStage: git.WslDistroName is null ? "git-process" : "wsl-git-process");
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

        if (!IsUbuntuDistroName(git.WslDistroName))
        {
            Fail("Refusing to invoke WSL Git with a distro name outside the exact managed Ubuntu grammar.");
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

    private static ProcessRequest CreateProcessRequest(
        string filePath,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        IReadOnlyDictionary<string, string>? environment,
        bool streamOutput,
        TimeSpan? timeout,
        bool clearEnvironment,
        bool redirectStandardInput,
        bool redactDisplay,
        string diagnosticStage) =>
        new(
            filePath,
            arguments.ToArray(),
            workingDirectory,
            environment is null ? null : new Dictionary<string, string>(environment),
            streamOutput,
            timeout,
            clearEnvironment,
            redirectStandardInput,
            redactDisplay,
            diagnosticStage);

    private static async Task<ProcessResult> RunProcessAsync(ProcessRequest request)
    {
        if (ProcessRunnerForTesting is not null)
        {
            return await ProcessRunnerForTesting(request).ConfigureAwait(false);
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = request.FilePath,
            WorkingDirectory = request.WorkingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = request.RedirectStandardInput,
            CreateNoWindow = true,
        };

        foreach (var argument in request.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        if (request.ClearEnvironment)
        {
            startInfo.Environment.Clear();
        }

        if (request.Environment is not null)
        {
            foreach (var pair in request.Environment)
            {
                startInfo.Environment[pair.Key] = pair.Value;
            }
        }

        using var process = new Process { StartInfo = startInfo };
        try
        {
            process.Start();
            if (request.RedirectStandardInput)
            {
                process.StandardInput.Close();
            }
        }
        catch (Exception exception)
        {
            throw new ToolFailureException(
                request.RedactDisplay ? "Unable to start the redacted child process." : $"Unable to start command: {FormatCommand(request.FilePath, request.Arguments)}",
                request.DiagnosticStage,
                "process-start-failure",
                innerException: exception,
                sensitiveValues: request.GetSensitiveValues());
        }

        var stdoutTask = CaptureProcessOutputAsync(process.StandardOutput, request.StreamOutput ? Console.Out : null);
        var stderrTask = CaptureProcessOutputAsync(process.StandardError, request.StreamOutput ? Console.Error : null);
        using var cancellation = request.Timeout is null ? null : new CancellationTokenSource(request.Timeout.Value);
        try
        {
            await process.WaitForExitAsync(cancellation?.Token ?? CancellationToken.None).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            TryKillProcess(process);
            throw new ToolFailureException(
                request.RedactDisplay ? $"Timed out after {request.Timeout} waiting for the redacted child process." : $"Timed out after {request.Timeout} waiting for command: {FormatCommand(request.FilePath, request.Arguments)}",
                request.DiagnosticStage,
                "process-timeout",
                sensitiveValues: request.GetSensitiveValues());
        }
        var stdout = await stdoutTask.ConfigureAwait(false);
        var stderr = await stderrTask.ConfigureAwait(false);
        return BoundProcessResult(process.ExitCode, stdout, stderr);
    }

    internal static async Task<CapturedProcessOutput> CaptureProcessOutputAsync(TextReader reader, TextWriter? streamTo = null)
    {
        var builder = new StringBuilder();
        var wasTruncated = false;
        var buffer = new char[4096];
        int read;
        while ((read = await reader.ReadAsync(buffer.AsMemory()).ConfigureAwait(false)) > 0)
        {
            if (streamTo is not null)
            {
                await streamTo.WriteAsync(buffer.AsMemory(0, read)).ConfigureAwait(false);
            }

            if (!AppendLimited(builder, buffer.AsSpan(0, read), CapturedProcessStreamOutputLimit))
            {
                wasTruncated = true;
            }
        }

        if (wasTruncated)
        {
            var retainedLength = Math.Max(0, CapturedProcessStreamOutputLimit - TruncatedOutputMarker.Length - Environment.NewLine.Length);
            builder.Length = Math.Min(builder.Length, retainedLength);
            builder.Append(Environment.NewLine).Append(TruncatedOutputMarker);
        }

        return new CapturedProcessOutput(builder.ToString(), wasTruncated);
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

    private static bool AppendLimited(StringBuilder builder, ReadOnlySpan<char> value, int limit)
    {
        if (builder.Length >= limit)
        {
            return false;
        }

        var remaining = limit - builder.Length;
        builder.Append(value[..Math.Min(value.Length, remaining)]);
        return value.Length <= remaining;
    }

    private static ProcessResult BoundProcessResult(int exitCode, CapturedProcessOutput stdout, CapturedProcessOutput stderr)
    {
        var stdoutText = stdout.Text;
        var stderrText = stderr.Text;
        var stdoutTruncated = stdout.WasTruncated;
        var stderrTruncated = stderr.WasTruncated;
        var totalLength = stdoutText.Length + stderrText.Length;
        if (totalLength > CapturedProcessTotalOutputLimit)
        {
            var stderrBudget = Math.Min(stderrText.Length, CapturedProcessTotalOutputLimit / 2);
            var stdoutBudget = CapturedProcessTotalOutputLimit - stderrBudget;
            stdoutTruncated |= stdoutText.Length > stdoutBudget;
            stderrTruncated |= stderrText.Length > stderrBudget;
            stdoutText = TruncateCapturedText(stdoutText, stdoutBudget);
            stderrText = TruncateCapturedText(stderrText, stderrBudget);
        }

        return new ProcessResult(exitCode, stdoutText, stderrText, stdoutTruncated, stderrTruncated);
    }

    private static string TruncateCapturedText(string text, int limit)
    {
        if (text.Length <= limit)
        {
            return text;
        }

        var retainedLength = Math.Max(0, limit - TruncatedOutputMarker.Length - Environment.NewLine.Length);
        return string.Concat(text.AsSpan(0, retainedLength), Environment.NewLine, TruncatedOutputMarker);
    }

    private static void FailTool(
        string failureMessage,
        ProcessRequest request,
        ProcessResult result)
    {
        if (request.RedactDisplay)
        {
            var transient = IsTransientManagedWslBuildFailure(result.CombinedOutput)
                ? " Classified as a transient package or network failure."
                : string.Empty;
            throw new ToolFailureException(
                $"{failureMessage} Child output (sanitized): {CreateSanitizedProcessFailureDetail(result, request.GetSensitiveValues())}{transient}",
                request.DiagnosticStage,
                "child-process-failure",
                result.ExitCode,
                sensitiveValues: request.GetSensitiveValues());
        }

        var hint = string.Equals(Path.GetFileNameWithoutExtension(request.FilePath), "git", StringComparison.OrdinalIgnoreCase)
            ? GetGitFailureHint(result.CombinedOutput, request.WorkingDirectory)
            : string.Empty;
        throw new ToolFailureException(
            $"{failureMessage} Command: {FormatCommand(request.FilePath, request.Arguments)}. Output: {result.CombinedOutput.Trim()}{hint}",
            request.DiagnosticStage,
            "child-process-failure",
            result.ExitCode,
            sensitiveValues: request.GetSensitiveValues());
    }

    internal static string CreateSanitizedProcessFailureDetail(ProcessResult result, IEnumerable<string>? sensitiveValues = null)
    {
        var stderrLines = SplitDiagnosticLines(result.StandardError, out var stderrInputTruncated);
        var stdoutLines = SplitDiagnosticLines(result.StandardOutput, out var stdoutInputTruncated);
        var candidates = stderrLines.Where(IsLikelyErrorLine)
            .Concat(stdoutLines.Where(IsLikelyErrorLine))
            .Concat(stderrLines.Where(static line => !IsLikelyErrorLine(line)))
            .Concat(stdoutLines.Where(static line => !IsLikelyErrorLine(line)));
        var wasTruncated = result.StandardErrorTruncated
            || result.StandardOutputTruncated
            || stderrInputTruncated
            || stdoutInputTruncated;
        var safeLines = new List<string>();
        foreach (var candidate in candidates)
        {
            var line = SanitizeDiagnosticLine(candidate, sensitiveValues, out var lineWasTruncated);
            wasTruncated |= lineWasTruncated;
            if (HasUsefulDiagnosticText(line) && !safeLines.Contains(line, StringComparer.Ordinal))
            {
                safeLines.Add(line);
            }
        }

        if (safeLines.Count == 0)
        {
            return $"Child process failed with exit code {result.ExitCode}; output contained no safely reportable text."
                + (wasTruncated ? $"{Environment.NewLine}{TruncatedOutputMarker}" : string.Empty);
        }

        var builder = new StringBuilder();
        foreach (var line in safeLines)
        {
            var separatorLength = builder.Length == 0 ? 0 : Environment.NewLine.Length;
            if (builder.Length + separatorLength + line.Length > DiagnosticProcessOutputLimit - TruncatedOutputMarker.Length - Environment.NewLine.Length)
            {
                wasTruncated = true;
                break;
            }

            if (builder.Length > 0)
            {
                builder.AppendLine();
            }
            builder.Append(line);
        }

        if (wasTruncated)
        {
            builder.AppendLine().Append(TruncatedOutputMarker);
        }

        return builder.ToString();
    }

    private static string[] SplitDiagnosticLines(string output, out bool wasTruncated)
    {
        const int diagnosticInputLimit = CapturedProcessTotalOutputLimit;
        wasTruncated = output.Length > diagnosticInputLimit;
        var bounded = wasTruncated ? output[..diagnosticInputLimit] : output;
        return bounded.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static bool IsLikelyErrorLine(string line) =>
        Regex.IsMatch(line, @"\b(error|fail(?:ed|ure)?|fatal|invalid|missing|not found|denied|timeout|unable|exception)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static string SanitizeDiagnosticLine(string line, IEnumerable<string>? sensitiveValues, out bool wasTruncated)
    {
        wasTruncated = false;
        if (string.IsNullOrWhiteSpace(line))
        {
            return string.Empty;
        }

        var sanitized = new string(line.Select(static character => char.IsControl(character) && character != '\t' ? ' ' : character).ToArray());
        if (sanitized.Contains(TruncatedOutputMarker, StringComparison.Ordinal))
        {
            wasTruncated = true;
            sanitized = sanitized.Replace(TruncatedOutputMarker, string.Empty, StringComparison.Ordinal);
        }

        if (sensitiveValues is not null)
        {
            foreach (var value in sensitiveValues.Where(static value => !string.IsNullOrWhiteSpace(value) && value.Length >= 3).Distinct(StringComparer.Ordinal).OrderByDescending(static value => value.Length))
            {
                sanitized = sanitized.Replace(value, "<sensitive>", StringComparison.Ordinal);
            }
        }

        var diagnosticCodes = new List<string>();
        sanitized = Regex.Replace(
            sanitized,
            @"\[(?:ERR|E|WSL_E)_[A-Z0-9_]{2,60}\]|\bWsl/Service/WSL_E_[A-Z0-9_]{2,60}\b",
            match => ProtectDiagnosticCode(diagnosticCodes, match.Value),
            RegexOptions.CultureInvariant);
        sanitized = RedactJsonBodies(sanitized);
        sanitized = Regex.Replace(sanitized, """(?i)\b(?:https?|ssh|git)://[^\s"']+|\bgit@[^\s:]+:[^\s"']+|\bgithub:[^\s"']+""", "<url>", RegexOptions.CultureInvariant);
        sanitized = Regex.Replace(sanitized, """(?:"|')(?:(?:[A-Za-z]:[\\/]|\\\\|/|~[\\/]|\.{1,2}[\\/]))[^"']+(?:"|')""", "<path>", RegexOptions.CultureInvariant);
        sanitized = Regex.Replace(sanitized, """(?<![A-Za-z0-9])(?:"|')?(?:(?:[A-Za-z]:[\\/]|\\\\|/|~[\\/]|\.{1,2}[\\/])[^\s"']+|[A-Za-z0-9_.-]+[\\/](?:[A-Za-z0-9_.-]+[\\/])*[A-Za-z0-9_.-]+)(?:"|')?""", "<path>", RegexOptions.CultureInvariant);
        sanitized = Regex.Replace(sanitized, @"(?i)\bauthorization\s*:\s*[A-Za-z][A-Za-z0-9._~-]*\s+[^\s,;]+", "<credential>", RegexOptions.CultureInvariant);
        sanitized = Regex.Replace(sanitized, @"(?i)(?<!<)\b(?:password|passwd|token|secret|credential|authorization|cookie|api[-_]?key|bearer|basic)\b\s*[:=]?\s*[^\s,;]+", "<credential>", RegexOptions.CultureInvariant);
        sanitized = Regex.Replace(sanitized, @"(?i)\b(?:sha1|sha256|sha384|sha512)[-:=][A-Za-z0-9+/=_-]+", "<integrity>", RegexOptions.CultureInvariant);
        sanitized = Regex.Replace(sanitized, @"(?i)\b(?:[0-9a-f]{32,}|[A-Za-z0-9+/]{40,}={0,2})\b", "<hash>", RegexOptions.CultureInvariant);
        sanitized = Regex.Replace(sanitized, @"\b(?=[A-Z0-9_]{16,}\b)(?=[A-Z0-9_]*[_0-9])[A-Z][A-Z0-9_]+\b", "<token>", RegexOptions.CultureInvariant);
        sanitized = Regex.Replace(sanitized, """\b[A-Za-z_][A-Za-z0-9_]*\s*=\s*(?:"[^"]*"|'[^']*'|[^\s,;]+)""", "<environment>", RegexOptions.CultureInvariant);
        for (var index = 0; index < diagnosticCodes.Count; index++)
        {
            sanitized = sanitized.Replace($"\uE000{index}\uE001", diagnosticCodes[index], StringComparison.Ordinal);
        }

        var trimmed = Regex.Replace(sanitized, @"[ \t]+", " ", RegexOptions.CultureInvariant).Trim();
        if (trimmed.Length <= DiagnosticProcessLineLimit)
        {
            return trimmed;
        }

        wasTruncated = true;
        return trimmed[..DiagnosticProcessLineLimit];
    }

    private static string ProtectDiagnosticCode(List<string> diagnosticCodes, string value)
    {
        var placeholder = $"\uE000{diagnosticCodes.Count}\uE001";
        diagnosticCodes.Add(value);
        return placeholder;
    }

    private static string RedactJsonBodies(string text)
    {
        if (TryParseJson(text.Trim()))
        {
            return "<json>";
        }

        var builder = new StringBuilder(text.Length);
        for (var index = 0; index < text.Length; index++)
        {
            if (text[index] is not ('{' or '[') || !TryFindJsonContainerEnd(text, index, out var end))
            {
                builder.Append(text[index]);
                continue;
            }

            var candidate = text[index..(end + 1)];
            if (!TryParseJson(candidate))
            {
                builder.Append(text[index]);
                continue;
            }

            builder.Append("<json>");
            index = end;
        }

        return builder.ToString();
    }

    private static bool TryParseJson(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        try
        {
            using var _ = JsonDocument.Parse(value);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryFindJsonContainerEnd(string text, int start, out int end)
    {
        var stack = new Stack<char>();
        var inString = false;
        var escaped = false;
        for (var index = start; index < text.Length; index++)
        {
            var character = text[index];
            if (inString)
            {
                if (escaped)
                {
                    escaped = false;
                }
                else if (character == '\\')
                {
                    escaped = true;
                }
                else if (character == '"')
                {
                    inString = false;
                }
                continue;
            }

            if (character == '"')
            {
                inString = true;
            }
            else if (character is '{' or '[')
            {
                stack.Push(character);
            }
            else if (character is '}' or ']')
            {
                if (stack.Count == 0)
                {
                    break;
                }

                var opening = stack.Pop();
                if ((opening == '{' && character != '}') || (opening == '[' && character != ']'))
                {
                    break;
                }

                if (stack.Count == 0)
                {
                    end = index;
                    return true;
                }
            }
        }

        end = -1;
        return false;
    }

    private static bool HasUsefulDiagnosticText(string line)
    {
        var withoutPlaceholders = Regex.Replace(line, @"<[^>]+>", string.Empty, RegexOptions.CultureInvariant);
        return withoutPlaceholders.Any(char.IsLetterOrDigit);
    }

    private static string SanitizeDiagnosticText(string text, IEnumerable<string>? sensitiveValues = null)
    {
        const int sourceLimit = 16 * 1024;
        var truncated = text.Length > sourceLimit || text.Contains(TruncatedOutputMarker, StringComparison.Ordinal);
        var bounded = text.Length > sourceLimit ? text[..sourceLimit] : text;
        var lines = new List<string>();
        foreach (var sourceLine in bounded.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var line = SanitizeDiagnosticLine(sourceLine, sensitiveValues, out var lineWasTruncated);
            truncated |= lineWasTruncated;
            if (HasUsefulDiagnosticText(line))
            {
                lines.Add(line);
            }
        }

        if (lines.Count == 0)
        {
            return "Failure details contained no safely reportable text."
                + (truncated ? $"{Environment.NewLine}{TruncatedOutputMarker}" : string.Empty);
        }

        var builder = new StringBuilder();
        foreach (var line in lines)
        {
            var separatorLength = builder.Length == 0 ? 0 : Environment.NewLine.Length;
            if (builder.Length + separatorLength + line.Length > DiagnosticProcessOutputLimit - TruncatedOutputMarker.Length - Environment.NewLine.Length)
            {
                truncated = true;
                break;
            }

            if (builder.Length > 0)
            {
                builder.AppendLine();
            }
            builder.Append(line);
        }

        if (truncated)
        {
            builder.AppendLine().Append(TruncatedOutputMarker);
        }
        return builder.ToString();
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
        Console.WriteLine($"[OpenCode dev sidecar] {SanitizeDiagnosticText(message)}");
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
  --dev-version                  Custom sidecar version. Defaults to OPENCODE_AVALONIA_DEV_SIDECAR_VERSION or 1.18.31-avalonia.dev.
  --force                        Rebuild even when cache stamp and executable hash are current.
  --include-managed-wsl-package  Also emit runtimes/linux-x64/native archive/manifest for packaged Ubuntu WSL use.
  --managed-wsl-package-only     Emit only the packaged Ubuntu WSL linux-x64 archive/manifest.
  --managed-wsl-package-source   Trusted raw Linux-x64 opencode executable source to package. Archive sources are rejected. If omitted, the stamped repo-local linux-x64 dev cache is reused or auto-built from WSL build tools.
  --managed-wsl-build-distro     Ubuntu WSL 2 distro to use for auto-building the default linux-x64 package source. If omitted, the WSL checkout distro, default Ubuntu, or sole Ubuntu distro is selected conservatively.
""");
    }

    private sealed record ManagedWslPackageSource(
        string ExecutablePath,
        ManagedWslPackageBuildProvenance Provenance);

    private sealed record ValidatedSourceArchive(string Path, string Sha256);

    private sealed record ManagedWslPackageBuildProvenance(
        string Kind,
        string? SidecarIdentityHash,
        SidecarNormalizationIdentity? Normalization)
    {
        internal static ManagedWslPackageBuildProvenance NormalizedSelectedSource(
            string sidecarIdentityHash,
            SidecarNormalizationIdentity normalization) =>
            new("normalized-selected-source", sidecarIdentityHash, normalization);

        internal static ManagedWslPackageBuildProvenance ExplicitPrebuilt() =>
            new("explicit-prebuilt", null, null);

        internal object ToSerializableObject() => Kind switch
        {
            "normalized-selected-source" => new Dictionary<string, object?>
            {
                ["kind"] = Kind,
                ["sidecarIdentityHash"] = SidecarIdentityHash,
                ["normalization"] = Normalization,
            },
            "explicit-prebuilt" => new Dictionary<string, object?>
            {
                ["kind"] = Kind,
            },
            _ => throw new InvalidOperationException("Unsupported managed WSL package build provenance kind."),
        };

        internal JsonElement ToJsonElement() =>
            JsonSerializer.SerializeToElement(ToSerializableObject(), new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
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

        if (managedWslBuildDistro is null && includeManagedWslPackage)
        {
            var environmentDistro = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_MANAGED_WSL_BUILD_DISTRO");
            if (environmentDistro is not null)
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
        if (distroName is null)
        {
            return null;
        }

        if (!Program.IsUbuntuDistroName(distroName))
        {
            throw new ToolFailureException($"{sourceName} must be Ubuntu or Ubuntu-* exactly, with a non-empty suffix containing only ASCII letters, digits, dot, underscore, or hyphen.");
        }

        return distroName;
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

internal sealed class SidecarBuildInputProof
{
    private readonly IReadOnlyDictionary<string, byte[]> selectedSourceFiles;
    private readonly IReadOnlyDictionary<string, byte[]> expectedMaterializedSourceFiles;
    private readonly IReadOnlyDictionary<string, byte[]> toolSourceFiles;

    internal SidecarBuildInputProof(
        SidecarIdentityState identityState,
        BunBuildInputNormalizationPlan normalizationPlan,
        IReadOnlyDictionary<string, byte[]> selectedSourceFiles,
        IReadOnlyDictionary<string, byte[]> toolSourceFiles)
    {
        IdentityState = identityState;
        NormalizationPlan = normalizationPlan;
        this.selectedSourceFiles = CloneFiles(selectedSourceFiles);
        var normalizationInputs = normalizationPlan.InputFilePaths.ToDictionary(
            static path => path,
            path => this.selectedSourceFiles[path],
            StringComparer.Ordinal);
        var normalized = BunBuildInputNormalizer.Apply(normalizationPlan, normalizationInputs);
        expectedMaterializedSourceFiles = CloneFiles(this.selectedSourceFiles.ToDictionary(
            static pair => pair.Key,
            pair => normalized.Files.TryGetValue(pair.Key, out var bytes) ? bytes : pair.Value,
            StringComparer.Ordinal));
        this.toolSourceFiles = CloneFiles(toolSourceFiles);
        SelectedSourceFilePaths = Array.AsReadOnly(this.selectedSourceFiles.Keys.OrderBy(static path => path, StringComparer.Ordinal).ToArray());
    }

    internal SidecarIdentityState IdentityState { get; }
    internal string ParentGitlink => IdentityState.Identity.ParentGitlink;
    internal BunBuildInputNormalizationPlan NormalizationPlan { get; }
    internal IReadOnlyList<string> SelectedSourceFilePaths { get; }

    internal bool MatchesSelectedSource(string relativePath, byte[] bytes) =>
        selectedSourceFiles.TryGetValue(relativePath, out var expected) && bytes.AsSpan().SequenceEqual(expected);

    internal byte[] CopyToolSource(string relativePath) =>
        toolSourceFiles.TryGetValue(relativePath, out var bytes)
            ? (byte[])bytes.Clone()
            : throw new KeyNotFoundException(relativePath);

    internal byte[] CopyExpectedMaterializedSource(string relativePath) =>
        expectedMaterializedSourceFiles.TryGetValue(relativePath, out var bytes)
            ? (byte[])bytes.Clone()
            : throw new KeyNotFoundException(relativePath);

    private static IReadOnlyDictionary<string, byte[]> CloneFiles(IReadOnlyDictionary<string, byte[]> files) =>
        new System.Collections.ObjectModel.ReadOnlyDictionary<string, byte[]>(
            files.ToDictionary(static pair => pair.Key, static pair => (byte[])pair.Value.Clone(), StringComparer.Ordinal));
}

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
    SidecarNormalizationIdentity Normalization,
    SidecarIdentityInputs Inputs);

internal sealed record SidecarNormalizationIdentity(
    int SchemaVersion,
    string AuthoritativeWorkspacePath,
    string SourceLockSha256,
    string PlanFingerprint,
    IReadOnlyList<SidecarNormalizationPin> Pins,
    IReadOnlyList<SidecarNormalizationManifest> SourceManifests,
    IReadOnlyList<SidecarNormalizationFile> ChangedFiles,
    string NormalizerSourceSha256);

internal sealed record SidecarNormalizationPin(
    string WorkspacePath,
    string WorkspaceName,
    string DependencyGroup,
    string DependencyKey,
    string SelectedPackageKey,
    string SourceRequest,
    string LockSelectedRequest);

internal sealed record SidecarNormalizationManifest(string RelativePath, string SourceSha256);

internal sealed record SidecarNormalizationFile(
    string RelativePath,
    string SourceSha256,
    string NormalizedSha256);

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
    string CheckoutDiscriminator,
    string NormalizationPlanFingerprint,
    string[] NormalizationInputPaths);

internal sealed record WindowsBuildWorkspaceIdentity(string Discriminator);

internal sealed record WindowsBuildWorkspacePaths(
    string OwnedRoot,
    string WorkspaceRoot,
    string BuildRoot,
    string StampPath);

internal sealed record WslDistroInfo(string Name, bool IsDefault, int Version);

internal sealed record WslDistroValidation(string? DistroName, ToolFailureException? Failure);

internal sealed record GitTool(
    string FilePath,
    string DisplayPath,
    string? WslDistroName,
    string? WindowsRepoRoot,
    string? LinuxRepoRoot);

internal sealed record ToolInvocation(string FilePath, IReadOnlyList<string> Arguments, string WorkingDirectory);

internal sealed record WslBunTool(string Path, string Version);

internal sealed record WindowsBunBuildWorkspace(
    string BuildRoot,
    bool WasReusedWindowsLocalWorkspace,
    WindowsBuildWorkspaceValidation? WindowsValidation);

internal sealed record WindowsBuildWorkspaceValidation(
    WindowsBuildWorkspacePaths Paths,
    WindowsBuildWorkspaceIdentity Identity);

internal enum NativeArchiveEntryKind { Directory, RegularFile, SymbolicLink }

internal sealed record NativeArchiveEntry(
    string Name,
    NativeArchiveEntryKind Kind,
    TarEntryType EntryType,
    string? LinkName,
    UnixFileMode Mode,
    DateTimeOffset ModificationTime,
    int Uid,
    int Gid,
    string? PayloadSha256);

internal sealed record ValidatedTrackedSourceArchive(
    IReadOnlyDictionary<string, NativeArchiveEntry> Entries,
    IReadOnlyDictionary<string, string> ResolvedSymlinkTargets,
    ArchivePaxHeader GlobalHeader);

internal sealed record ArchivePaxHeader(
    string Name,
    TarEntryType EntryType,
    TarEntryFormat Format,
    UnixFileMode Mode,
    DateTimeOffset ModificationTime,
    int Uid,
    int Gid,
    string? UserName,
    string? GroupName,
    string? LinkName,
    int DeviceMajor,
    int DeviceMinor,
    IReadOnlyList<KeyValuePair<string, string>> Attributes);

internal sealed record ProcessRequest(
    string FilePath,
    IReadOnlyList<string> Arguments,
    string WorkingDirectory,
    IReadOnlyDictionary<string, string>? Environment,
    bool StreamOutput,
    TimeSpan? Timeout,
    bool ClearEnvironment,
    bool RedirectStandardInput,
    bool RedactDisplay,
    string DiagnosticStage)
{
    internal IReadOnlyList<string> GetSensitiveValues()
    {
        var invocationValues = RedactDisplay
            ? Arguments.Concat([FilePath, WorkingDirectory])
            : [];
        return invocationValues
            .Concat(Environment?.Values ?? [])
            .Where(static value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }
}

internal sealed record ProcessResult(
    int ExitCode,
    string StandardOutput,
    string StandardError,
    bool StandardOutputTruncated = false,
    bool StandardErrorTruncated = false)
{
    public string CombinedOutput => string.Concat(StandardOutput, StandardError);
}

internal sealed record CapturedProcessOutput(string Text, bool WasTruncated);

internal sealed class ToolFailureException : Exception
{
    public string DiagnosticStage { get; }
    public string Category { get; }
    public int? ExitCode { get; }
    public IReadOnlyList<string> SensitiveValues { get; }

    public ToolFailureException(string message)
        : base(message)
    {
        DiagnosticStage = "sidecar-ensure";
        Category = "tool-failure";
        SensitiveValues = [];
    }

    public ToolFailureException(string message, Exception innerException)
        : base(message, innerException)
    {
        DiagnosticStage = "sidecar-ensure";
        Category = "tool-failure";
        SensitiveValues = innerException is ToolFailureException failure ? failure.SensitiveValues : [];
    }

    public ToolFailureException(
        string message,
        string diagnosticStage,
        string category,
        int? exitCode = null,
        Exception? innerException = null,
        IEnumerable<string>? sensitiveValues = null)
        : base(message, innerException)
    {
        DiagnosticStage = diagnosticStage;
        Category = category;
        ExitCode = exitCode;
        SensitiveValues = (sensitiveValues ?? (innerException as ToolFailureException)?.SensitiveValues ?? [])
            .Where(static value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }
}
