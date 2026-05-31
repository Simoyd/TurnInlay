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
    private const string DefaultDevVersion = "1.15.10-avalonia.dev";
    private const string CustomReleaseVersion = "1.15.10-avalonia.20260524.1";
    private const string CustomReleaseRepository = "Simoyd/opencode";
    private const string ExpectedForkSourceCommit = "6b9b5b22d3cca9c119188f7fb1ce02bff22f523b";
    private const string StampFileName = "opencode-dev-sidecar.stamp.json";
    private const string ManagedWslPackageManifestFileName = "opencode-wsl-sidecar.manifest.json";
    private const string ManagedWslRuntimeIdentifier = "linux-x64";
    private const int StampSchemaVersion = 1;
    private const int CapturedProcessOutputLimit = 64 * 1024;
    private const int EnsureLockTimeoutSeconds = 300;
    private const string WindowsBuildWorkspaceExcludedNamesVersion = "1";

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

        var bunBuildRoot = await CopyUpstreamForWindowsBunBuildAsync(upstreamRoot, identity.Identity, identity.IdentityHash, options.Force, git).ConfigureAwait(false);
        var bunPackageRoot = Path.Combine(bunBuildRoot, "packages", "opencode");
        var bunPath = ResolveCommandPath("bun");
        var bunVersion = await InvokeToolTextAsync(bunPath, ["--version"], repoRoot, "Unable to run bun --version.").ConfigureAwait(false);
        WriteStep($"Building dev sidecar for {rid} from upstream commit {upstreamCommit} with Bun {bunVersion}.");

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

        var packageSource = ResolveManagedWslPackageSource(options.ManagedWslPackageSource, repoRoot, devVersion, layout);
        var packageDirectory = Path.Combine(targetDirectory, "opencode-runtime", ManagedWslRuntimeIdentifier);
        Directory.CreateDirectory(packageDirectory);

        var archivePath = Path.Combine(packageDirectory, layout.AssetName);
        var executableSha256 = PackageManagedWslArchive(packageSource, archivePath, layout);
        var archiveSha256 = GetFileSha256(archivePath);
        var manifestPath = Path.Combine(packageDirectory, ManagedWslPackageManifestFileName);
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

    private static string ResolveManagedWslPackageSource(string? explicitSource, string repoRoot, string devVersion, SidecarLayout layout)
    {
        var source = string.IsNullOrWhiteSpace(explicitSource)
            ? Path.Combine(repoRoot, "artifacts", "opencode-sidecars", "dev", devVersion, ManagedWslRuntimeIdentifier, "runtimes", ManagedWslRuntimeIdentifier, "native", layout.ExecutableName)
            : explicitSource.Trim().Trim('"');
        source = Path.GetFullPath(source);
        if (!File.Exists(source))
        {
            Fail($"Managed WSL {ManagedWslRuntimeIdentifier} sidecar source was not found at '{source}'. Provide --managed-wsl-package-source pointing at the repo-selected Linux executable, or build the repo-selected Linux sidecar before Windows packaging.");
        }

        if (IsTarGzipPath(source))
        {
            Fail($"Managed WSL {ManagedWslRuntimeIdentifier} archive package sources are not accepted by this packaging slice. Provide --managed-wsl-package-source pointing at the raw repo-selected Linux opencode executable so the tool can repack a runtime-compatible archive.");
        }

        return source;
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

    private static async Task<string> CopyUpstreamForWindowsBunBuildAsync(string sourceRoot, SidecarIdentity identity, string identityHash, bool force, GitTool git)
    {
        if (!OperatingSystem.IsWindows())
        {
            return sourceRoot;
        }

        var shortHash = identityHash[..Math.Min(16, identityHash.Length)];
        var workspaceRoot = Path.Combine(Path.GetTempPath(), "oca-b", shortHash);
        var buildRoot = Path.Combine(workspaceRoot, "s");
        var workspaceStampPath = Path.Combine(workspaceRoot, "workspace.stamp.json");
        if (!force && IsWindowsBuildWorkspaceCurrent(workspaceStampPath, buildRoot, identity, identityHash))
        {
            WriteStep($"Reusing Windows-local Bun build workspace: {buildRoot}");
            return buildRoot;
        }

        WriteStep(force
            ? $"Refreshing Windows-local Bun build workspace because --force was specified: {buildRoot}"
            : $"Refreshing Windows-local Bun build workspace: {buildRoot}");

        Directory.CreateDirectory(workspaceRoot);
        if (File.Exists(workspaceStampPath))
        {
            File.Delete(workspaceStampPath);
        }

        if (Directory.Exists(buildRoot))
        {
            Directory.Delete(buildRoot, recursive: true);
        }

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
        return buildRoot;
    }

    private static async Task CopyWslUpstreamForWindowsBunBuildAsync(GitTool git, string sourceRoot, string buildRoot)
    {
        var linuxSourceRoot = GetGitWorkingDirectory(git, sourceRoot);
        var linuxBuildRoot = await InvokeToolTextAsync(
            git.FilePath,
            ["--distribution", git.WslDistroName!, "--exec", "wslpath", "-u", buildRoot],
            GetWindowsToolWorkingDirectory(),
            "Unable to map the Windows-local Bun build workspace into WSL.").ConfigureAwait(false);
        var excludeArguments = string.Join(
            " ",
            WindowsBuildWorkspaceExcludedNames.Select(static name => $"--exclude='./{name}' --exclude='*/{name}'"));
        var script = $"set -euo pipefail; dest=$1; tar --dereference {excludeArguments} -cf - . | tar -xf - -C \"$dest\"";

        await InvokeToolAsync(
            git.FilePath,
            ["--distribution", git.WslDistroName!, "--cd", linuxSourceRoot, "--exec", "bash", "-lc", script, "bash", linuxBuildRoot],
            GetWindowsToolWorkingDirectory(),
            failureMessage: "Unable to copy WSL upstream/opencode into the Windows-local Bun build workspace.").ConfigureAwait(false);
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

    private static GitTool ResolveGitTool(string repoRoot)
    {
        if (OperatingSystem.IsWindows()
            && TryResolveWslCheckout(repoRoot, out var distroName, out var linuxRepoRoot))
        {
            var wslPath = ResolveCommandPath("wsl");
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
        string failureMessage = "Command failed.")
    {
        var result = await RunProcessAsync(filePath, arguments, workingDirectory, environment, streamOutput: true).ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            FailTool(failureMessage, filePath, arguments, workingDirectory, result);
        }
    }

    private static async Task<string> InvokeToolTextAsync(
        string filePath,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        string failureMessage)
    {
        var result = await RunProcessAsync(filePath, arguments, workingDirectory, environment: null, streamOutput: false).ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            FailTool(failureMessage, filePath, arguments, workingDirectory, result);
        }

        return result.CombinedOutput.Trim();
    }

    private static async Task<string?> TryInvokeToolTextAsync(
        string filePath,
        IReadOnlyList<string> arguments,
        string workingDirectory)
    {
        var result = await RunProcessAsync(filePath, arguments, workingDirectory, environment: null, streamOutput: false).ConfigureAwait(false);
        return result.ExitCode == 0 ? result.CombinedOutput.Trim() : null;
    }

    private static Task InvokeGitAsync(
        GitTool git,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        string failureMessage = "Git command failed.")
    {
        var invocation = CreateGitInvocation(git, arguments, workingDirectory);
        return InvokeToolAsync(invocation.FilePath, invocation.Arguments, invocation.WorkingDirectory, failureMessage: failureMessage);
    }

    private static Task<string> InvokeGitTextAsync(
        GitTool git,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        string failureMessage)
    {
        var invocation = CreateGitInvocation(git, arguments, workingDirectory);
        return InvokeToolTextAsync(invocation.FilePath, invocation.Arguments, invocation.WorkingDirectory, failureMessage);
    }

    private static async Task<string?> TryInvokeGitTextAsync(
        GitTool git,
        IReadOnlyList<string> arguments,
        string workingDirectory)
    {
        var invocation = CreateGitInvocation(git, arguments, workingDirectory);
        return await TryInvokeToolTextAsync(invocation.FilePath, invocation.Arguments, invocation.WorkingDirectory).ConfigureAwait(false);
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

        return Environment.CurrentDirectory;
    }

    private static async Task<ProcessResult> RunProcessAsync(
        string filePath,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        IReadOnlyDictionary<string, string>? environment,
        bool streamOutput)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = filePath,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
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
        }
        catch (Exception exception)
        {
            throw new ToolFailureException($"Unable to start command: {FormatCommand(filePath, arguments)}", exception);
        }

        var stdoutTask = CaptureProcessOutputAsync(process.StandardOutput, streamOutput ? Console.Out : null);
        var stderrTask = CaptureProcessOutputAsync(process.StandardError, streamOutput ? Console.Error : null);
        await process.WaitForExitAsync().ConfigureAwait(false);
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
  dotnet OpenCodeAvalonia.SidecarEnsure.dll --target-dir <app-output-dir> --managed-wsl-package-only --managed-wsl-package-source <linux-opencode-executable> [--repo-root <path>] [--dev-version <version>]

Options:
  --target-dir                   Required app output directory.
  --configuration                Build configuration recorded in the sidecar identity. Defaults to Debug.
  --repo-root                    Repository root. If omitted, the tool searches upward for OpenCodeAvalonia.sln.
  --dev-version                  Custom sidecar version. Defaults to OPENCODE_AVALONIA_DEV_SIDECAR_VERSION or 1.15.10-avalonia.dev.
  --force                        Rebuild even when cache stamp and executable hash are current.
  --include-managed-wsl-package  Also emit opencode-runtime/linux-x64 archive/manifest for packaged Ubuntu WSL use.
  --managed-wsl-package-only     Emit only the packaged Ubuntu WSL linux-x64 archive/manifest.
  --managed-wsl-package-source   Raw Linux-x64 opencode executable source to package. Archive sources are rejected for this slice. If omitted, the repo-local linux-x64 dev cache is used.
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
        string? repoRoot = null;
        string? devVersion = null;

        for (var index = 0; index < args.Count; index++)
        {
            var arg = args[index];
            switch (arg)
            {
                case "--help":
                case "-h":
                    return new CommandLineOptions(string.Empty, configuration, force, includeManagedWslPackage, managedWslPackageOnly, managedWslPackageSource, repoRoot, devVersion, ShowHelp: true);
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

        return new CommandLineOptions(targetDir, configuration, force, includeManagedWslPackage, managedWslPackageOnly, managedWslPackageSource, repoRoot, devVersion, ShowHelp: false);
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

internal sealed record ToolStamp(string GitPath, string BunPath, string BunVersion);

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

internal sealed record GitTool(
    string FilePath,
    string DisplayPath,
    string? WslDistroName,
    string? WindowsRepoRoot,
    string? LinuxRepoRoot);

internal sealed record ToolInvocation(string FilePath, IReadOnlyList<string> Arguments, string WorkingDirectory);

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
