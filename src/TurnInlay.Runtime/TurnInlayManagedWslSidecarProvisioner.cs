using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TurnInlay.Runtime;

internal interface ITurnInlayManagedWslCommandRunner
{
    Task<TurnInlayManagedWslCommandResult> RunHostAsync(
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<TurnInlayManagedWslCommandResult> RunDistroAsync(
        string distro,
        IReadOnlyList<string> command,
        TimeSpan timeout,
        CancellationToken cancellationToken);
}

internal sealed record TurnInlayManagedWslCommandResult(int ExitCode, string Output, string Error);

internal sealed record TurnInlayProvisionedManagedWslSidecar(
    string Distro,
    string LinuxExecutablePath,
    string Description,
    TurnInlayManagedWslBuildProvenance BuildProvenance,
    string TrustedAuthorityRoot);

internal sealed record TurnInlayManagedWslBuildProvenance(
    string Kind,
    string CanonicalJson,
    string Digest);

internal sealed record TurnInlayManagedWslPackageAsset(
    TurnInlayRuntimeSidecarAsset Asset,
    string ManifestPath,
    string ArchivePath,
    string Version,
    TurnInlayRuntimeSidecarIdentityKind IdentityKind,
    string ArchiveSha256,
    string ExecutableRelativePath,
    string ExecutableSha256,
    string StampJson,
    TurnInlayManagedWslBuildProvenance BuildProvenance);

internal static class TurnInlayManagedWslProbeIsolation
{
    internal static void ValidateStateEnvironmentLabel(TurnInlayManagedWslStateScope? stateScope)
    {
        if (stateScope is null
            || string.IsNullOrWhiteSpace(stateScope.EnvironmentLabel)
            || stateScope.EnvironmentLabel is "." or ".."
            || stateScope.EnvironmentLabel.Any(static character => !(char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or '-')))
        {
            throw new InvalidOperationException("Managed WSL sidecar resolution requires a valid state label before running OpenCode probes; refusing to fall back to the distro user's default OpenCode config/state.");
        }
    }

    internal static string CreateIsolatedExecScript()
    {
        return string.Join(
            "\n",
            "set -eu",
            CreateIsolatedEnvironmentSetupScript(),
            "activate_isolated_opencode_environment",
            "exec \"$@\"");
    }

    internal static string CreateIsolatedEnvironmentSetupScript()
    {
        return string.Join(
            "\n",
            "state_environment_label=$1",
            "shift",
            "fail() { printf '%s\\n' \"$1\" >&2; exit 1; }",
            "case \"$state_environment_label\" in ''|.|..|*[!A-Za-z0-9._-]*) fail 'Managed WSL OpenCode probe state environment label is invalid.' ;; esac",
            "command -v realpath >/dev/null 2>&1 || fail 'Managed WSL OpenCode probe requires realpath to validate native Linux state storage.'",
            "command -v stat >/dev/null 2>&1 || fail 'Managed WSL OpenCode probe requires stat to validate native Linux state storage.'",
            "clear_unsupported_opencode_environment() { unset OPENCODE_AUTH_CONTENT OPENCODE_AUTO_SHARE TURNINLAY_BUN_PATH TURNINLAY_DISABLE_WORKSPACE_ROUTING TURNINLAY_ENABLE_DEV_SOURCE_LAUNCH TURNINLAY_ENVIRONMENT_ROOT TURNINLAY_MANAGED_WSL_ENVIRONMENT_ROOT TURNINLAY_MANAGED_WSL_PARENT_GRACE_MS TURNINLAY_MANAGED_WSL_STATE_ENVIRONMENT_LABEL TURNINLAY_MANAGED_WSL_STATE_ENVIRONMENT_ROOT_HASH TURNINLAY_MANAGED_WSL_STATE_LAYOUT_VERSION TURNINLAY_RUNTIME_ASSET_ROOT TURNINLAY_UPSTREAM_ROOT TURNINLAY_WSL_LINUX_SIDECAR_PATH TURNINLAY_WSL_PACKAGE_ASSET_ROOT OPENCODE_CLIENT OPENCODE_CONFIG OPENCODE_CONFIG_CONTENT OPENCODE_CLI_CONFIG_CONTENT OPENCODE_FLAGS OPENCODE_CONFIG_DIR OPENCODE_DB OPENCODE_DISABLE_CHANNEL_DB OPENCODE_EXPERIMENTAL OPENCODE_PERMISSION OPENCODE_PLUGIN_META_FILE OPENCODE_PURE OPENCODE_PASSWORD OPENCODE_SERVER_PASSWORD OPENCODE_SERVER_USERNAME OPENCODE_TUI_CONFIG OPENCODE_WORKSPACE_ID; }",
            "verify_native_state_path() { state_path=$1; state_description=$2; [ -d \"$state_path\" ] || fail \"Managed WSL OpenCode probe requires $state_description to name an existing native Linux directory.\"; resolved_state_path=$(realpath \"$state_path\" 2>/dev/null) || fail \"Managed WSL OpenCode probe could not resolve $state_description.\"; [ -n \"$resolved_state_path\" ] || fail \"Managed WSL OpenCode probe could not resolve $state_description.\"; case \"$resolved_state_path\" in /mnt|/mnt/*) fail \"Managed WSL OpenCode probe refuses mutable state under /mnt or DrvFs. Path: $state_description.\" ;; esac; state_path_fs=$(stat -f -c %T \"$resolved_state_path\" 2>/dev/null) || fail \"Managed WSL OpenCode probe could not inspect $state_description filesystem.\"; [ -n \"$state_path_fs\" ] || fail \"Managed WSL OpenCode probe could not inspect $state_description filesystem.\"; case \"$state_path_fs\" in drvfs|9p) fail \"Managed WSL OpenCode probe refuses mutable state on DrvFs/9p filesystems. Path: $state_description.\" ;; esac; }",
            "verify_existing_state_ancestors() { target_path=$1; current_path=$target_path; while [ ! -e \"$current_path\" ]; do parent_path=${current_path%/*}; [ -n \"$parent_path\" ] && [ \"$parent_path\" != \"$current_path\" ] || fail 'Managed WSL OpenCode probe could not find an existing native state root ancestor.'; current_path=$parent_path; done; verify_native_state_path \"$current_path\" 'native state root ancestor'; }",
            "activate_isolated_opencode_environment() { clear_unsupported_opencode_environment; umask 077; native_home=${HOME:-}; [ -n \"$native_home\" ] || fail 'Managed WSL OpenCode probe requires HOME to resolve native Linux state storage.'; case \"$native_home\" in /*) ;; *) fail 'Managed WSL OpenCode probe requires HOME to be an absolute native Linux path.' ;; esac; case \"$native_home\" in /mnt|/mnt/*) fail 'Managed WSL OpenCode probe refuses to place mutable state under /mnt or DrvFs.' ;; esac; verify_native_state_path \"$native_home\" 'HOME'; sidecar_environment_root=$native_home/.local/state/turninlay/$state_environment_label/sidecar-state; case \"$sidecar_environment_root\" in /mnt|/mnt/*) fail 'Managed WSL OpenCode probe refuses to place mutable state under /mnt or DrvFs.' ;; esac; verify_existing_state_ancestors \"$sidecar_environment_root\"; sidecar_config_root=$sidecar_environment_root/config; sidecar_data_root=$sidecar_environment_root/data; sidecar_cache_root=$sidecar_environment_root/cache; sidecar_state_root=$sidecar_environment_root/state; sidecar_locks_root=$sidecar_environment_root/locks; mkdir -p \"$sidecar_config_root\" \"$sidecar_data_root\" \"$sidecar_cache_root\" \"$sidecar_state_root\" \"$sidecar_locks_root\"; verify_native_state_path \"$sidecar_environment_root\" 'managed WSL OpenCode probe state root'; verify_native_state_path \"$sidecar_config_root\" 'managed WSL OpenCode probe config root'; verify_native_state_path \"$sidecar_data_root\" 'managed WSL OpenCode probe data root'; verify_native_state_path \"$sidecar_cache_root\" 'managed WSL OpenCode probe cache root'; verify_native_state_path \"$sidecar_state_root\" 'managed WSL OpenCode probe state child root'; verify_native_state_path \"$sidecar_locks_root\" 'managed WSL OpenCode probe locks root'; chmod 700 \"$sidecar_environment_root\" \"$sidecar_config_root\" \"$sidecar_data_root\" \"$sidecar_cache_root\" \"$sidecar_state_root\" \"$sidecar_locks_root\" 2>/dev/null || true; export TURNINLAY_ENVIRONMENT_ROOT=\"$sidecar_environment_root\"; export OPENCODE_DISABLE_AUTOUPDATE=1; }");
    }
}

internal sealed class TurnInlayManagedWslProcessCommandRunner : ITurnInlayManagedWslCommandRunner
{
    private const int MaximumLineEndingCharacters = 2;
    internal static readonly int MaximumProvenanceEnvelopeCharacters =
        "__TURNINLAY_STAMP_PRESENT__".Length
        + MaximumLineEndingCharacters
        + 4 * ((TurnInlayRuntimeSidecarResolver.MaxStampBytes + 2) / 3)
        + MaximumLineEndingCharacters
        + "__TURNINLAY_SHA256__".Length
        + MaximumLineEndingCharacters
        + 64
        + MaximumLineEndingCharacters;
    internal static readonly int MaximumStandardOutputCharacters =
        MaximumProvenanceEnvelopeCharacters
        + BoundedProcessOutput.TruncationReservationCharacters;
    internal const int MaximumStandardErrorCharacters = 64 * 1024;

    public static TurnInlayManagedWslProcessCommandRunner Shared { get; } = new();

    public Task<TurnInlayManagedWslCommandResult> RunHostAsync(
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        return RunProcessAsync(TurnInlayRuntimeSidecarResolver.ResolveWslExecutablePath(), arguments, timeout, cancellationToken);
    }

    public Task<TurnInlayManagedWslCommandResult> RunDistroAsync(
        string distro,
        IReadOnlyList<string> command,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var arguments = CreateDistroArguments(distro, command);
        return RunProcessAsync(
            TurnInlayRuntimeSidecarResolver.ResolveWslExecutablePath(),
            arguments,
            timeout,
            cancellationToken);
    }

    internal static IReadOnlyList<string> CreateDistroArguments(
        string distro,
        IReadOnlyList<string> command)
    {
        if (!TurnInlayManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(distro))
        {
            throw new ArgumentException("Managed WSL distro must be exactly 'Ubuntu' or 'Ubuntu-' followed by ASCII letters, digits, dot, underscore, or hyphen.", nameof(distro));
        }

        var arguments = new List<string>
        {
            "--distribution",
            distro,
            "--exec",
        };
        arguments.AddRange(command);
        return arguments;
    }

    private static async Task<TurnInlayManagedWslCommandResult> RunProcessAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            WorkingDirectory = TurnInlayRuntimeSidecarResolver.ResolveWslHostWorkingDirectory(fileName),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        TurnInlaySidecarConnectionSecurity.ApplyWslHostEnvironmentAllowlist(startInfo);
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = startInfo };
        if (!process.Start())
        {
            throw new InvalidOperationException($"Failed to start WSL command '{fileName}'.");
        }

        using var timeoutSource = new CancellationTokenSource(timeout);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutSource.Token);
        var outputTask = new BoundedProcessOutput(MaximumStandardOutputCharacters)
            .ReadAsync(process.StandardOutput, linked.Token);
        var errorTask = new BoundedProcessOutput(MaximumStandardErrorCharacters)
            .ReadAsync(process.StandardError, linked.Token);
        try
        {
            await process.WaitForExitAsync(linked.Token).ConfigureAwait(false);
        }
        catch
        {
            TryKillProcess(process);
            throw;
        }

        return new TurnInlayManagedWslCommandResult(
            process.ExitCode,
            await outputTask.ConfigureAwait(false),
            await errorTask.ConfigureAwait(false));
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
}

internal static class TurnInlayManagedWslSidecarProvisioner
{
    private const int ManifestSchemaVersion = 2;
    private const int MaxManifestBytes = 1024 * 1024;
    private const int MaxArchiveEntryCount = 32;
    private const long MaxArchiveUncompressedBytes = 512L * 1024L * 1024L;
    private const string ManifestEnvironmentOverride = "TURNINLAY_WSL_PACKAGE_ASSET_ROOT";

    internal static async Task<TurnInlayProvisionedManagedWslSidecar> ProvisionPackagedSidecarAsync(
        string? requestedDistro,
        string? packageRoot,
        TurnInlayRuntimeSidecarAsset asset,
        ITurnInlayManagedWslCommandRunner commandRunner,
        TurnInlayManagedWslStateScope stateScope,
        CancellationToken cancellationToken,
        bool verifyTrustedAuthority = true)
    {
        TurnInlayManagedWslProbeIsolation.ValidateStateEnvironmentLabel(stateScope);
        var packageAsset = LocateAndValidatePackageAsset(packageRoot, asset);
        var trustedAuthorityRoot = GetPackageAuthorityRoot(packageAsset.ManifestPath);
        if (verifyTrustedAuthority)
        {
            TurnInlayRuntimeSidecarResolver.ValidateTrustedExecutableAuthority(
                asset,
                packageAsset.ExecutableSha256,
                trustedAuthorityRoot);
        }

        var distro = await SelectAndPreflightUbuntuDistroAsync(requestedDistro, commandRunner, cancellationToken).ConfigureAwait(false);
        var linuxArchivePath = await ResolveWindowsPathForWslAsync(distro, packageAsset.ArchivePath, commandRunner, cancellationToken).ConfigureAwait(false);
        var installScript = CreateInstallScript(packageAsset);
        var installResult = await commandRunner.RunDistroAsync(
            distro,
            ["/bin/sh", "-lc", installScript, "turninlay-install", stateScope.EnvironmentLabel, linuxArchivePath],
            TimeSpan.FromSeconds(60),
            cancellationToken).ConfigureAwait(false);
        if (installResult.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"Managed WSL packaged sidecar provisioning failed in Ubuntu distro '{distro}' with exit code {installResult.ExitCode}. Output: {installResult.Output} {installResult.Error}".Trim());
        }

        var linuxExecutablePath = ParseMarkerValue(installResult.Output, "__TURNINLAY_EXECUTABLE_PATH__");
        if (string.IsNullOrWhiteSpace(linuxExecutablePath) || !linuxExecutablePath.StartsWith("/", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Managed WSL packaged sidecar provisioning in distro '{distro}' did not report an absolute executable path.");
        }

        return new TurnInlayProvisionedManagedWslSidecar(
            distro,
            linuxExecutablePath,
            $"managed WSL packaged custom sidecar '{linuxExecutablePath}' in Ubuntu distro '{distro}' from package asset '{Path.GetFileName(packageAsset.ArchivePath)}'",
            packageAsset.BuildProvenance,
            trustedAuthorityRoot);
    }

    private static string GetPackageAuthorityRoot(string manifestPath)
    {
        var manifestDirectory = new DirectoryInfo(
            Path.GetDirectoryName(Path.GetFullPath(manifestPath))
            ?? throw new InvalidOperationException("Unable to resolve the managed WSL package manifest directory."));
        if (string.Equals(manifestDirectory.Name, "native", StringComparison.OrdinalIgnoreCase)
            && manifestDirectory.Parent?.Parent is { } runtimesDirectory
            && string.Equals(runtimesDirectory.Name, "runtimes", StringComparison.OrdinalIgnoreCase)
            && runtimesDirectory.Parent is { } appOutputDirectory)
        {
            return appOutputDirectory.FullName;
        }

        if (manifestDirectory.Parent is { } legacyDirectory
            && string.Equals(legacyDirectory.Name, "opencode-runtime", StringComparison.OrdinalIgnoreCase)
            && legacyDirectory.Parent is { } legacyRoot)
        {
            return legacyRoot.FullName;
        }

        throw new InvalidOperationException(
            $"Managed WSL sidecar manifest '{manifestPath}' is not under a supported app-output asset layout.");
    }

    internal static async Task<string> SelectAndPreflightUbuntuDistroAsync(
        string? requestedDistro,
        ITurnInlayManagedWslCommandRunner commandRunner,
        CancellationToken cancellationToken)
    {
        if (requestedDistro is not null
            && !TurnInlayManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(requestedDistro))
        {
            throw new InvalidOperationException("Managed WSL supports only distro names matching 'Ubuntu' or 'Ubuntu-' followed by ASCII letters, digits, dot, underscore, or hyphen.");
        }

        var distros = await GetInstalledWslDistrosAsync(commandRunner, cancellationToken).ConfigureAwait(false);
        var distro = SelectUbuntuDistro(requestedDistro, distros);
        var version = distros.FirstOrDefault(item => string.Equals(item.Name, distro, StringComparison.Ordinal)).Version;
        if (version != 2)
        {
            throw new InvalidOperationException($"Managed WSL requires Ubuntu running as WSL 2. Distro '{distro}' reported WSL version {(version == 0 ? "unknown" : version.ToString())}.");
        }

        var preflightScript = CreatePreflightScript();
        var result = await commandRunner.RunDistroAsync(
            distro,
            ["/bin/sh", "-lc", preflightScript],
            TimeSpan.FromSeconds(15),
            cancellationToken).ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"Managed WSL Ubuntu preflight failed for distro '{distro}' with exit code {result.ExitCode}. Output: {result.Output} {result.Error}".Trim());
        }

        var output = result.Output.Trim();
        if (!output.Contains("__TURNINLAY_UBUNTU_OK__", StringComparison.Ordinal)
            || !output.Contains("__TURNINLAY_NON_ROOT_OK__", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Managed WSL Ubuntu preflight for distro '{distro}' returned an invalid proof envelope.");
        }

        return distro;
    }

    internal static TurnInlayManagedWslPackageAsset LocateAndValidatePackageAsset(string? packageRoot, TurnInlayRuntimeSidecarAsset asset)
    {
        if (!string.Equals(asset.RuntimeIdentifier, "linux-x64", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Managed Ubuntu WSL packaged provisioning supports only the selected linux-x64 custom sidecar asset in this release candidate slice.");
        }

        foreach (var candidateRoot in GetPackageAssetRoots(packageRoot))
        {
            if (TryLocateManifest(candidateRoot, asset, out var manifestPath, out var archivePath))
            {
                return ValidatePackageAsset(manifestPath, archivePath, asset);
            }
        }

        throw new InvalidOperationException(
            $"No package-provided Ubuntu WSL linux-x64 TurnInlay sidecar asset was found. Expected '{asset.AssetName}' plus a manifest under app output paths such as 'runtimes/linux-x64/native'. Normal packaged use must include this asset; TURNINLAY_WSL_LINUX_SIDECAR_PATH is a development-only override for a preinstalled validated Linux sidecar.");
    }

    internal static TurnInlayManagedWslPackageAsset ValidatePackageAsset(
        string manifestPath,
        string archivePath,
        TurnInlayRuntimeSidecarAsset asset)
    {
        if (!File.Exists(manifestPath))
        {
            throw new FileNotFoundException("The managed WSL sidecar package manifest was not found.", manifestPath);
        }

        if (!File.Exists(archivePath))
        {
            throw new FileNotFoundException("The managed WSL sidecar package archive was not found.", archivePath);
        }

        using var manifestStream = new FileStream(
            manifestPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read | FileShare.Delete,
            bufferSize: 4096,
            FileOptions.SequentialScan);
        if (manifestStream.Length <= 0 || manifestStream.Length > MaxManifestBytes)
        {
            throw new InvalidOperationException($"Managed WSL sidecar manifest '{manifestPath}' exceeds its safe size limit.");
        }

        using var document = JsonDocument.Parse(manifestStream, new JsonDocumentOptions
        {
            AllowTrailingCommas = false,
            CommentHandling = JsonCommentHandling.Disallow,
            MaxDepth = 32,
        });
        var root = document.RootElement;
        if (HasIntProperty(root, "schemaVersion", 1))
        {
            throw new InvalidOperationException($"Managed WSL sidecar manifest '{manifestPath}' uses legacy schemaVersion 1 without build provenance. Repackage the selected sidecar with the current SidecarEnsure tool.");
        }

        if (!HasIntProperty(root, "schemaVersion", ManifestSchemaVersion))
        {
            throw new InvalidOperationException($"Managed WSL sidecar manifest '{manifestPath}' has an unsupported or missing schemaVersion.");
        }

        var identity = root.GetProperty("identity");
        var version = GetRequiredString(identity, "version", manifestPath);
        var identityKind = TurnInlayRuntimeSidecarResolver.GetSelectedSidecarIdentityKind(version);
        if (identityKind == TurnInlayRuntimeSidecarIdentityKind.Unsupported)
        {
            throw new InvalidOperationException($"Managed WSL sidecar manifest '{manifestPath}' requested unsupported version '{version}'.");
        }

        RequireString(identity, "runtimeIdentifier", asset.RuntimeIdentifier, manifestPath);
        RequireString(identity, "expectedForkSourceCommit", TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit, manifestPath);

        var archive = root.GetProperty("archive");
        RequireString(archive, "fileName", Path.GetFileName(archivePath), manifestPath);
        var expectedArchiveHash = GetRequiredString(archive, "sha256", manifestPath);
        using var archiveStream = new FileStream(
            archivePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read | FileShare.Delete,
            bufferSize: 64 * 1024,
            FileOptions.SequentialScan);
        var actualArchiveHash = Convert.ToHexString(SHA256.HashData(archiveStream));
        if (!string.Equals(expectedArchiveHash, actualArchiveHash, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Managed WSL sidecar archive '{archivePath}' does not match manifest SHA-256.");
        }

        var executable = root.GetProperty("executable");
        var executableRelativePath = NormalizeArchivePath(GetRequiredString(executable, "path", manifestPath));
        if (!string.Equals(executableRelativePath, asset.ExecutableName, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Managed WSL sidecar manifest '{manifestPath}' executable.path must be the selected asset executable name '{asset.ExecutableName}'.");
        }

        var expectedExecutableHash = GetRequiredString(executable, "sha256", manifestPath);
        archiveStream.Position = 0;
        ValidateArchiveEntries(archiveStream, archivePath, executableRelativePath, expectedExecutableHash);

        var buildProvenance = ValidateBuildProvenance(root, manifestPath);
        var stampJson = CreateStampJson(asset, version, expectedExecutableHash, buildProvenance);
        return new TurnInlayManagedWslPackageAsset(
            asset,
            Path.GetFullPath(manifestPath),
            Path.GetFullPath(archivePath),
            version,
            identityKind,
            actualArchiveHash,
            executableRelativePath,
            expectedExecutableHash,
            stampJson,
            buildProvenance);
    }

    internal static void ValidateArchiveEntries(string archivePath, string executableRelativePath, string expectedExecutableSha256)
    {
        using var file = File.OpenRead(archivePath);
        ValidateArchiveEntries(file, archivePath, executableRelativePath, expectedExecutableSha256);
    }

    private static void ValidateArchiveEntries(
        Stream archiveStream,
        string archivePath,
        string executableRelativePath,
        string expectedExecutableSha256)
    {
        var seenTargets = new HashSet<string>(StringComparer.Ordinal);
        var directoryTargets = new HashSet<string>(StringComparer.Ordinal);
        var fileTargets = new HashSet<string>(StringComparer.Ordinal);
        var entryCount = 0;
        long totalBytes = 0;
        using var gzip = new GZipStream(archiveStream, CompressionMode.Decompress, leaveOpen: true);
        using var reader = new TarReader(gzip, leaveOpen: false);
        TarEntry? entry;
        while ((entry = reader.GetNextEntry(copyData: false)) is not null)
        {
            entryCount++;
            if (entryCount > MaxArchiveEntryCount)
            {
                throw new InvalidOperationException($"Managed WSL sidecar archive '{archivePath}' has too many entries.");
            }

            var normalizedName = NormalizeArchivePath(entry.Name);
            if (!seenTargets.Add(normalizedName))
            {
                throw new InvalidOperationException($"Managed WSL sidecar archive '{archivePath}' contains duplicate target path '{normalizedName}'.");
            }

            if ((Convert.ToInt32(entry.Mode) & Convert.ToInt32("6000", 8)) != 0)
            {
                throw new InvalidOperationException($"Managed WSL sidecar archive '{archivePath}' contains setuid/setgid permissions on '{normalizedName}'.");
            }

            switch (entry.EntryType)
            {
                case TarEntryType.Directory:
                    directoryTargets.Add(normalizedName.TrimEnd('/'));
                    break;
                case TarEntryType.RegularFile:
                case TarEntryType.V7RegularFile:
                case TarEntryType.ContiguousFile:
                    if (!string.Equals(normalizedName, executableRelativePath, StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException($"Managed WSL sidecar archive '{archivePath}' contains unexpected file '{normalizedName}'.");
                    }

                    fileTargets.Add(normalizedName);
                    var executableHash = HashArchiveEntryData(entry, archivePath, normalizedName, ref totalBytes);
                    if (!string.Equals(executableHash, expectedExecutableSha256, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException($"Managed WSL sidecar archive '{archivePath}' executable '{normalizedName}' does not match manifest SHA-256.");
                    }

                    break;
                default:
                    throw new InvalidOperationException($"Managed WSL sidecar archive '{archivePath}' contains unsupported tar entry type '{entry.EntryType}' at '{normalizedName}'.");
            }
        }

        if (!fileTargets.Contains(executableRelativePath))
        {
            throw new InvalidOperationException($"Managed WSL sidecar archive '{archivePath}' does not contain expected executable '{executableRelativePath}'.");
        }
    }

    internal static string CreateInstallScript(TurnInlayManagedWslPackageAsset packageAsset)
    {
        var cacheKey = string.Join(
            "/",
            ShellPathSegment(packageAsset.Version),
            ShellPathSegment(TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit),
            ShellPathSegment(packageAsset.Asset.RuntimeIdentifier),
            ShellPathSegment(packageAsset.ArchiveSha256.ToLowerInvariant()),
            ShellPathSegment(packageAsset.BuildProvenance.Digest));
        var stamp = packageAsset.StampJson.Replace("'", "'\\''", StringComparison.Ordinal);
        var archiveCopyVerifier = TurnInlayManagedWslRunnerSupervisor.ShellQuote(ImmutableArchiveCopyPython);
        return string.Join(
            "\n",
            "set -eu",
            "state_environment_label=$1",
            "shift",
            "case \"$state_environment_label\" in ''|.|..|*[!A-Za-z0-9._-]*) printf '%s\\n' 'Managed WSL sidecar state environment label is invalid.' >&2; exit 1 ;; esac",
            "archive=$1",
            "fail() { printf '%s\\n' \"$1\" >&2; exit 1; }",
            "[ \"$(id -u)\" != \"0\" ] || fail 'Managed WSL sidecar provisioning refuses to run as root.'",
            "case \"$archive\" in /*) ;; *) fail 'Managed WSL sidecar archive path is not absolute inside WSL.' ;; esac",
            "cache_home=${XDG_CACHE_HOME:-$HOME/.cache}",
            "case \"$cache_home\" in /*) ;; *) fail 'Managed WSL cache home is not absolute.' ;; esac",
            "app_root=$cache_home/turninlay",
            "cache_root=$app_root/sidecars",
            "target=$cache_root/" + cacheKey,
            "exe=$target/" + packageAsset.ExecutableRelativePath,
            "stamp=$target/turninlay-dev-sidecar.stamp.json",
            "set -f",
            "check_no_symlink_prefix() { p=$1; probe=/; IFS=/; set -- $p; unset IFS; for part do [ -n \"$part\" ] || continue; probe=${probe%/}/$part; [ ! -L \"$probe\" ] || fail \"Managed WSL cache path component is a symlink: $probe\"; done; }",
            "check_no_symlink_prefix \"$cache_home\"",
            "check_no_symlink_prefix \"$app_root\"",
            "check_no_symlink_prefix \"$cache_root\"",
            "check_no_symlink_prefix \"$target\"",
            "check_no_symlink_prefix \"$exe\"",
            "check_no_symlink_prefix \"$stamp\"",
            "mkdir -p \"$cache_root\"",
            "check_no_symlink_prefix \"$cache_root\"",
            "chmod 700 \"$cache_root\"",
            "check_no_symlink_prefix \"$target\"",
            "check_no_symlink_prefix \"$exe\"",
            "check_no_symlink_prefix \"$stamp\"",
            "if [ -x \"$exe\" ] && [ -f \"$stamp\" ] && [ \"$(cat -- \"$stamp\")\" = '" + stamp + "' ]; then actual_hash=$(sha256sum -- \"$exe\" | cut -d ' ' -f 1); if [ \"$actual_hash\" = '" + packageAsset.ExecutableSha256.ToLowerInvariant() + "' ] || [ \"$actual_hash\" = '" + packageAsset.ExecutableSha256.ToUpperInvariant() + "' ]; then printf '%s\\n%s\\n' '__TURNINLAY_EXECUTABLE_PATH__' \"$exe\"; exit 0; fi; fi",
            "stage=$target.staging.$$",
            "old=$target.old.$$",
            "check_no_symlink_prefix \"$stage\"",
            "check_no_symlink_prefix \"$old\"",
            "rm -rf -- \"$stage\"",
            "mkdir -p \"$stage\"",
            "chmod 700 \"$stage\"",
            "archive_copy_verifier=" + archiveCopyVerifier,
            "staged_archive=$stage/package.tar.gz",
            "/usr/bin/python3 -I -S -c \"$archive_copy_verifier\" \"$archive\" \"$staged_archive\" '" + packageAsset.ArchiveSha256.ToLowerInvariant() + "'",
            "tar --no-same-owner --no-same-permissions -xzf \"$staged_archive\" -C \"$stage\"",
            "rm -f -- \"$staged_archive\"",
            "[ -f \"$stage/" + packageAsset.ExecutableRelativePath + "\" ] || fail 'Managed WSL sidecar archive did not extract the expected executable.'",
            "actual_hash=$(sha256sum -- \"$stage/" + packageAsset.ExecutableRelativePath + "\" | cut -d ' ' -f 1)",
            "[ \"$actual_hash\" = '" + packageAsset.ExecutableSha256.ToLowerInvariant() + "' ] || [ \"$actual_hash\" = '" + packageAsset.ExecutableSha256.ToUpperInvariant() + "' ] || fail 'Managed WSL sidecar executable hash mismatch after extraction.'",
            "chmod -R go-rwx \"$stage\"",
            "chmod 755 \"$stage/" + packageAsset.ExecutableRelativePath + "\"",
            "cat > \"$stage/turninlay-dev-sidecar.stamp.json\" <<'__TURNINLAY_STAMP__'",
            stamp,
            "__TURNINLAY_STAMP__",
            "check_no_symlink_prefix \"$target\"",
            "check_no_symlink_prefix \"$exe\"",
            "check_no_symlink_prefix \"$stamp\"",
            "rm -rf -- \"$old\"",
            "if [ -e \"$target\" ]; then mv -- \"$target\" \"$old\"; fi",
            "mv -- \"$stage\" \"$target\"",
            "check_no_symlink_prefix \"$target\"",
            "check_no_symlink_prefix \"$exe\"",
            "check_no_symlink_prefix \"$stamp\"",
            "rm -rf -- \"$old\"",
            "printf '%s\\n%s\\n' '__TURNINLAY_EXECUTABLE_PATH__' \"$exe\"");
    }

    private const string ImmutableArchiveCopyPython = """
import hashlib, os, stat, sys

source_path, destination_path, expected_hash = sys.argv[1:4]
source = os.open(source_path, os.O_RDONLY | os.O_NONBLOCK | os.O_NOFOLLOW | os.O_CLOEXEC)
destination = -1
try:
    source_stat = os.fstat(source)
    if not stat.S_ISREG(source_stat.st_mode) or source_stat.st_size <= 0:
        raise RuntimeError("package archive is not a nonempty regular file")
    destination = os.open(destination_path, os.O_WRONLY | os.O_CREAT | os.O_EXCL | os.O_NOFOLLOW | os.O_CLOEXEC, 0o600)
    digest = hashlib.sha256()
    copied = 0
    while True:
        chunk = os.read(source, 65536)
        if not chunk:
            break
        digest.update(chunk)
        view = memoryview(chunk)
        while view:
            written = os.write(destination, view)
            if written <= 0:
                raise RuntimeError("package archive immutable copy failed")
            view = view[written:]
        copied += len(chunk)
    if copied != source_stat.st_size or digest.hexdigest().lower() != expected_hash.lower():
        raise RuntimeError("package archive hash mismatch inside WSL")
    os.fsync(destination)
except:
    if destination >= 0:
        os.close(destination)
        destination = -1
    try:
        os.unlink(destination_path)
    except FileNotFoundError:
        pass
    raise
finally:
    if destination >= 0:
        os.close(destination)
    os.close(source)
""";

    internal static string CreatePreflightScript()
    {
        return string.Join(
            "\n",
            "set -eu",
            "if [ ! -r /etc/os-release ]; then printf '%s\\n' '__TURNINLAY_OS_RELEASE_MISSING__'; exit 2; fi",
            ". /etc/os-release",
            "if [ \"${ID:-}\" != \"ubuntu\" ]; then printf '%s\\n' '__TURNINLAY_NOT_UBUNTU__'; exit 3; fi",
            "printf '%s\\n' '__TURNINLAY_UBUNTU_OK__'",
            "if [ \"$(id -u)\" = \"0\" ]; then printf '%s\\n' '__TURNINLAY_ROOT_USER__'; exit 4; fi",
            "printf '%s\\n' '__TURNINLAY_NON_ROOT_OK__'");
    }

    private static async Task<string> ResolveWindowsPathForWslAsync(
        string distro,
        string windowsPath,
        ITurnInlayManagedWslCommandRunner commandRunner,
        CancellationToken cancellationToken)
    {
        var result = await commandRunner.RunDistroAsync(
            distro,
            ["wslpath", "-a", "-u", windowsPath],
            TimeSpan.FromSeconds(15),
            cancellationToken).ConfigureAwait(false);
        if (result.ExitCode != 0 || string.IsNullOrWhiteSpace(result.Output))
        {
            throw new InvalidOperationException($"Unable to map managed WSL package archive '{windowsPath}' into distro '{distro}'. Output: {result.Output} {result.Error}".Trim());
        }

        foreach (var line in result.Output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (line.Length == 0)
            {
                continue;
            }

            if (line.StartsWith("/", StringComparison.Ordinal))
            {
                return line;
            }

            break;
        }

        throw new InvalidOperationException(
            $"Unable to map managed WSL package archive '{windowsPath}' into an absolute Linux path in distro '{distro}'. Output: {result.Output} {result.Error}".Trim());
    }

    private static async Task<IReadOnlyList<WslDistroInfo>> GetInstalledWslDistrosAsync(
        ITurnInlayManagedWslCommandRunner commandRunner,
        CancellationToken cancellationToken)
    {
        var result = await commandRunner.RunHostAsync(["--list", "--verbose"], TimeSpan.FromSeconds(15), cancellationToken).ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"Unable to list WSL distributions for managed Ubuntu sidecar provisioning. Output: {result.Output} {result.Error}".Trim());
        }

        var distros = ParseWslListVerbose(result.Output).ToArray();
        if (distros.Length == 0)
        {
            throw new InvalidOperationException("Managed WSL requires an installed Ubuntu WSL 2 distro, but no WSL distributions were reported.");
        }

        return distros;
    }

    internal static string SelectUbuntuDistro(string? requestedDistro, IReadOnlyList<WslDistroInfo> distros)
    {
        if (requestedDistro is not null)
        {
            if (!TurnInlayManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(requestedDistro))
            {
                throw new InvalidOperationException("Managed WSL supports only distro names matching 'Ubuntu' or 'Ubuntu-' followed by ASCII letters, digits, dot, underscore, or hyphen.");
            }

            var exact = distros.FirstOrDefault(item => string.Equals(item.Name, requestedDistro, StringComparison.Ordinal));
            if (exact.Name is null)
            {
                throw new InvalidOperationException($"Requested managed WSL distro '{requestedDistro}' was not reported by WSL. Installed distros: {string.Join(", ", distros.Select(static item => item.Name))}.");
            }

            return requestedDistro;
        }

        var defaultUbuntu = distros.FirstOrDefault(static item => item.IsDefault && IsUbuntuDistroName(item.Name));
        if (defaultUbuntu.Name is not null)
        {
            return defaultUbuntu.Name;
        }

        var ubuntuDistros = distros.Where(static item => IsUbuntuDistroName(item.Name)).ToArray();
        return ubuntuDistros.Length switch
        {
            1 => ubuntuDistros[0].Name,
            0 => throw new InvalidOperationException("Managed WSL requires an installed Ubuntu distro named 'Ubuntu' or 'Ubuntu-*'."),
            _ => throw new InvalidOperationException($"Managed WSL found multiple Ubuntu distros ({string.Join(", ", ubuntuDistros.Select(static item => item.Name))}); configure an explicit Ubuntu distro authority."),
        };
    }

    internal static IEnumerable<WslDistroInfo> ParseWslListVerbose(string output)
    {
        foreach (var rawLine in output.Replace("\0", string.Empty, StringComparison.Ordinal).Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith("NAME", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var isDefault = line.StartsWith("*", StringComparison.Ordinal);
            if (isDefault)
            {
                line = line[1..].TrimStart();
            }

            var segments = line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (segments.Length == 0)
            {
                continue;
            }

            var version = 0;
            if (segments.Length > 0 && int.TryParse(segments[^1], out var parsedVersion))
            {
                version = parsedVersion;
            }

            yield return new WslDistroInfo(segments[0], isDefault, version);
        }
    }

    private static bool IsUbuntuDistroName(string name)
    {
        return TurnInlayManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(name);
    }

    private static IEnumerable<string> GetPackageAssetRoots(string? explicitRoot)
    {
        if (!string.IsNullOrWhiteSpace(explicitRoot))
        {
            yield return explicitRoot;
        }

        var overrideRoot = Environment.GetEnvironmentVariable(ManifestEnvironmentOverride);
        if (!string.IsNullOrWhiteSpace(overrideRoot))
        {
            yield return overrideRoot;
        }

        yield return AppContext.BaseDirectory;
        var assemblyDirectory = Path.GetDirectoryName(typeof(TurnInlayManagedWslSidecarProvisioner).Assembly.Location);
        if (!string.IsNullOrWhiteSpace(assemblyDirectory))
        {
            yield return assemblyDirectory;
        }
    }

    private static bool TryLocateManifest(
        string root,
        TurnInlayRuntimeSidecarAsset asset,
        out string manifestPath,
        out string archivePath)
    {
        manifestPath = string.Empty;
        archivePath = string.Empty;
        if (string.IsNullOrWhiteSpace(root))
        {
            return false;
        }

        var fullRoot = Path.GetFullPath(root);
        var candidateDirectories = new[]
        {
            fullRoot,
            Path.Combine(fullRoot, asset.RuntimeIdentifier),
            Path.Combine(fullRoot, "runtimes", asset.RuntimeIdentifier, "native"),
        };
        foreach (var directory in candidateDirectories)
        {
            var candidateArchive = Path.Combine(directory, asset.AssetName);
            var candidateManifests = new[]
            {
                Path.Combine(directory, asset.AssetName + ".manifest.json"),
                Path.Combine(directory, Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(asset.AssetName)) + ".manifest.json"),
                Path.Combine(directory, "turninlay-wsl-sidecar.manifest.json"),
            };
            foreach (var candidateManifest in candidateManifests)
            {
                if (File.Exists(candidateArchive) && File.Exists(candidateManifest))
                {
                    archivePath = candidateArchive;
                    manifestPath = candidateManifest;
                    return true;
                }
            }
        }

        return false;
    }

    private static string NormalizeArchivePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Contains('\\', StringComparison.Ordinal) || path.StartsWith("/", StringComparison.Ordinal) || path.Contains(':', StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Managed WSL sidecar archive path '{path}' is not a safe relative Linux path.");
        }

        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (segments.Length == 0 || segments.Any(static segment => segment is "." or ".."))
        {
            throw new InvalidOperationException($"Managed WSL sidecar archive path '{path}' is not a safe relative Linux path.");
        }

        return string.Join('/', segments);
    }

    private static string HashArchiveEntryData(TarEntry entry, string archivePath, string name, ref long totalBytes)
    {
        if (entry.DataStream is null)
        {
            throw new InvalidOperationException($"Managed WSL sidecar archive '{archivePath}' file '{name}' has no data stream.");
        }

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[81920];
        int read;
        while ((read = entry.DataStream.Read(buffer, 0, buffer.Length)) > 0)
        {
            totalBytes += read;
            if (totalBytes > MaxArchiveUncompressedBytes)
            {
                throw new InvalidOperationException($"Managed WSL sidecar archive '{archivePath}' exceeds the maximum uncompressed size.");
            }

            hash.AppendData(buffer, 0, read);
        }

        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private static string CreateStampJson(
        TurnInlayRuntimeSidecarAsset asset,
        string version,
        string executableHash,
        TurnInlayManagedWslBuildProvenance buildProvenance)
    {
        var stamp = new Dictionary<string, object?>
        {
            ["schemaVersion"] = ManifestSchemaVersion,
            ["identity"] = new Dictionary<string, object?>
            {
                ["devVersion"] = version,
                ["runtimeIdentifier"] = asset.RuntimeIdentifier,
                ["parentGitlink"] = TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit,
                ["upstreamCommit"] = TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit,
                ["executableName"] = asset.ExecutableName,
            },
            ["appLocal"] = new Dictionary<string, object?>
            {
                ["executableSha256"] = executableHash,
            },
            ["buildProvenance"] = JsonSerializer.Deserialize<JsonElement>(buildProvenance.CanonicalJson),
        };

        return JsonSerializer.Serialize(stamp);
    }

    private static TurnInlayManagedWslBuildProvenance ValidateBuildProvenance(JsonElement root, string manifestPath)
    {
        if (!root.TryGetProperty("buildProvenance", out var provenance) || provenance.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException($"Managed WSL sidecar manifest '{manifestPath}' is missing required buildProvenance.");
        }

        var kind = GetRequiredString(provenance, "kind", manifestPath);
        if (string.Equals(kind, "explicit-prebuilt", StringComparison.Ordinal))
        {
            RequireExactProperties(provenance, manifestPath, "buildProvenance", "kind");
        }
        else if (string.Equals(kind, "normalized-selected-source", StringComparison.Ordinal))
        {
            RequireExactProperties(provenance, manifestPath, "buildProvenance", "kind", "sidecarIdentityHash", "normalization");
            RequireSha256(GetRequiredString(provenance, "sidecarIdentityHash", manifestPath), manifestPath, "sidecarIdentityHash");
            if (!provenance.TryGetProperty("normalization", out var normalization) || normalization.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidOperationException($"Managed WSL sidecar manifest '{manifestPath}' has malformed normalized build provenance.");
            }

            ValidateNormalizationIdentity(normalization, manifestPath);
        }
        else
        {
            throw new InvalidOperationException($"Managed WSL sidecar manifest '{manifestPath}' has an unknown build provenance kind.");
        }

        var canonicalJson = JsonSerializer.Serialize(provenance);
        var digest = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonicalJson)));
        return new TurnInlayManagedWslBuildProvenance(kind, canonicalJson, digest);
    }

    private static void ValidateNormalizationIdentity(JsonElement normalization, string manifestPath)
    {
        RequireExactProperties(
            normalization,
            manifestPath,
            "normalization",
            "schemaVersion",
            "authoritativeWorkspacePath",
            "sourceLockSha256",
            "planFingerprint",
            "pins",
            "sourceManifests",
            "changedFiles",
            "normalizerSourceSha256");
        if (!HasIntProperty(normalization, "schemaVersion", 2)
            || !string.Equals(
                GetRequiredString(normalization, "authoritativeWorkspacePath", manifestPath),
                "packages/cli",
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Managed WSL sidecar manifest '{manifestPath}' has unsupported normalization ownership or schemaVersion.");
        }

        RequireSha256(GetRequiredString(normalization, "sourceLockSha256", manifestPath), manifestPath, "sourceLockSha256");
        RequireSha256(GetRequiredString(normalization, "planFingerprint", manifestPath), manifestPath, "planFingerprint");
        RequireSha256(GetRequiredString(normalization, "normalizerSourceSha256", manifestPath), manifestPath, "normalizerSourceSha256");
        ValidateObjectArray(normalization, "pins", manifestPath, ["workspacePath", "workspaceName", "dependencyGroup", "dependencyKey", "selectedPackageKey", "sourceRequest", "lockSelectedRequest"], hashes: false);
        ValidateObjectArray(normalization, "sourceManifests", manifestPath, ["relativePath", "sourceSha256"], hashes: true);
        ValidateObjectArray(normalization, "changedFiles", manifestPath, ["relativePath", "sourceSha256", "normalizedSha256"], hashes: true);
    }

    private static void ValidateObjectArray(
        JsonElement parent,
        string propertyName,
        string manifestPath,
        string[] properties,
        bool hashes)
    {
        if (!parent.TryGetProperty(propertyName, out var array) || array.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException($"Managed WSL sidecar manifest '{manifestPath}' has malformed build provenance array '{propertyName}'.");
        }

        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidOperationException($"Managed WSL sidecar manifest '{manifestPath}' has malformed build provenance array '{propertyName}'.");
            }

            RequireExactProperties(item, manifestPath, propertyName, properties);
            foreach (var property in properties)
            {
                var value = GetRequiredString(item, property, manifestPath, allowEmpty: property == "workspacePath");
                if (hashes && property.EndsWith("Sha256", StringComparison.Ordinal))
                {
                    RequireSha256(value, manifestPath, property);
                }
            }
        }
    }

    private static void RequireExactProperties(JsonElement element, string manifestPath, string description, params string[] expected)
    {
        var actual = element.EnumerateObject().Select(static property => property.Name).OrderBy(static name => name, StringComparer.Ordinal).ToArray();
        var orderedExpected = expected.OrderBy(static name => name, StringComparer.Ordinal).ToArray();
        if (!actual.SequenceEqual(orderedExpected, StringComparer.Ordinal))
        {
            throw new InvalidOperationException($"Managed WSL sidecar manifest '{manifestPath}' has malformed {description} fields.");
        }
    }

    private static void RequireSha256(string value, string manifestPath, string propertyName)
    {
        if (value.Length != 64 || value.Any(static character => !Uri.IsHexDigit(character)))
        {
            throw new InvalidOperationException($"Managed WSL sidecar manifest '{manifestPath}' has malformed build provenance hash '{propertyName}'.");
        }
    }

    private static string ParseMarkerValue(string output, string marker)
    {
        var lines = output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        for (var index = 0; index < lines.Length - 1; index++)
        {
            if (string.Equals(lines[index], marker, StringComparison.Ordinal))
            {
                return lines[index + 1];
            }
        }

        return string.Empty;
    }

    private static void RequireString(JsonElement element, string propertyName, string expectedValue, string manifestPath)
    {
        var actualValue = GetRequiredString(element, propertyName, manifestPath);
        if (!string.Equals(actualValue, expectedValue, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Managed WSL sidecar manifest '{manifestPath}' has invalid '{propertyName}'. Expected '{expectedValue}', actual '{actualValue}'.");
        }
    }

    private static string GetRequiredString(JsonElement element, string propertyName, string manifestPath, bool allowEmpty = false)
    {
        if (!element.TryGetProperty(propertyName, out var property)
            || property.ValueKind != JsonValueKind.String
            || (!allowEmpty && string.IsNullOrWhiteSpace(property.GetString()))
            || property.GetString() is null)
        {
            throw new InvalidOperationException($"Managed WSL sidecar manifest '{manifestPath}' is missing required string '{propertyName}'.");
        }

        return property.GetString()!;
    }

    private static bool HasIntProperty(JsonElement element, string propertyName, int expectedValue)
    {
        return element.TryGetProperty(propertyName, out var value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt32(out var actualValue)
            && actualValue == expectedValue;
    }

    private static string GetFileSha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static string ShellPathSegment(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var ch in value)
        {
            builder.Append(char.IsLetterOrDigit(ch) || ch is '.' or '-' or '_' ? ch : '_');
        }

        return builder.ToString();
    }
}

internal readonly record struct WslDistroInfo(string Name, bool IsDefault, int Version);
