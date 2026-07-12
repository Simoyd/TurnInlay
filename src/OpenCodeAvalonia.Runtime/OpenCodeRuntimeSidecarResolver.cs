using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace OpenCodeAvalonia.Runtime;

internal static class OpenCodeRuntimeSidecarResolver
{
    private const string CustomSidecarVersionFamilyPrefix = "1.16.2-avalonia.";
    private const string CustomReleaseVersion = "1.16.2-avalonia.20260608.1";
    private const string CustomDevVersion = "1.16.2-avalonia.dev";
    private const string CustomReleaseRepository = "Simoyd/opencode";
    private const string ExpectedForkCommit = "737a16a012f4c08a5234e00b2d77ac1fd883fccf";
    private const string DevSidecarStampFileName = "opencode-dev-sidecar.stamp.json";

    private static readonly ReadOnlyCollection<OpenCodeRuntimeSidecarAsset> SupportedAssets =
        new(
        [
            new("win-x64", "opencode-windows-x64-baseline.zip", "opencode.exe"),
            new("win-arm64", "opencode-windows-arm64.zip", "opencode.exe"),
            new("linux-x64", "opencode-linux-x64-baseline.tar.gz", "opencode"),
            new("linux-arm64", "opencode-linux-arm64.tar.gz", "opencode"),
            new("osx-x64", "opencode-darwin-x64-baseline.zip", "opencode"),
            new("osx-arm64", "opencode-darwin-arm64.zip", "opencode"),
        ]);

    private static readonly OpenCodeSelectedRuntimeSidecarIdentity SelectedIdentity =
        new(
            CustomSidecarVersionFamilyPrefix,
            CustomReleaseVersion,
            CustomDevVersion,
            CustomReleaseRepository,
            ExpectedForkCommit);

    public static string ReleaseTag => $"v{CustomReleaseVersion}";

    public static string ExpectedCustomVersionPrefix => CustomSidecarVersionFamilyPrefix;

    public static string ExpectedCustomReleaseVersion => CustomReleaseVersion;

    public static string ExpectedCustomDevVersion => CustomDevVersion;

    public static string ExpectedForkSourceCommit => ExpectedForkCommit;

    public static string CurrentRuntimeIdentifierLabel => TryGetCurrentRuntimeIdentifier() ?? RuntimeInformation.RuntimeIdentifier;

    internal static OpenCodeSelectedRuntimeSidecarIdentity SelectedSidecarIdentity => SelectedIdentity;

    internal static OpenCodeRuntimeSidecarAsset ManagedWslPackageAsset => SupportedAssets.Single(static asset => asset.RuntimeIdentifier == "linux-x64");

    public static bool TryGetCurrentAsset(out OpenCodeRuntimeSidecarAsset asset)
    {
        var rid = TryGetCurrentRuntimeIdentifier();
        var match = SupportedAssets.FirstOrDefault(candidate => string.Equals(candidate.RuntimeIdentifier, rid, StringComparison.Ordinal));
        if (match is null)
        {
            asset = default!;
            return false;
        }

        asset = match;
        return true;
    }

    public static Uri GetAssetDownloadUri(OpenCodeRuntimeSidecarAsset asset)
    {
        return new Uri($"https://github.com/{CustomReleaseRepository}/releases/download/{ReleaseTag}/{asset.AssetName}");
    }

    public static async Task<OpenCodeResolvedRuntimeSidecar> ResolveAsync(CancellationToken cancellationToken)
    {
        return await ResolveAsync(sidecarEnvironmentRoot: null, cancellationToken).ConfigureAwait(false);
    }

    internal static async Task<OpenCodeResolvedRuntimeSidecar> ResolveAsync(
        string? sidecarEnvironmentRoot,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentAsset(out var asset))
        {
            throw new PlatformNotSupportedException(
                $"The custom OpenCodeAvalonia sidecar metadata does not yet include an asset for current RID '{RuntimeInformation.RuntimeIdentifier}'. Known RIDs: {string.Join(", ", SupportedAssets.Select(item => item.RuntimeIdentifier))}.");
        }

        if (TryResolveFromOverride(asset, out var overridePath))
        {
            return await ValidateResolvedSidecarAsync(asset, overridePath, "override custom sidecar", sidecarEnvironmentRoot, cancellationToken).ConfigureAwait(false);
        }

        if (TryResolveAppLocal(asset, out var appLocalPath))
        {
            return await ValidateResolvedSidecarAsync(asset, appLocalPath, "app-local custom sidecar", sidecarEnvironmentRoot, cancellationToken).ConfigureAwait(false);
        }

        // Intentional guardrail: do not download official anomalyco/opencode assets or reuse
        // old official caches. Agents must use the repo-recorded fork sidecar
        // produced by the DebugHost ensure script or an explicitly supplied custom artifact.
        throw new InvalidOperationException(
            $"No valid custom OpenCodeAvalonia sidecar was found. Official anomalyco/opencode sidecars are unsupported for this repo. Run the DebugHost build to create the app-local fork sidecar, or set OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT to the selected custom fork sidecar reporting '{CustomReleaseVersion}' or '{CustomDevVersion}'.");
    }

    internal static async Task<OpenCodeResolvedRuntimeSidecar> ResolveFromRootAsync(
        string root,
        CancellationToken cancellationToken)
    {
        return await ResolveFromRootAsync(root, sidecarEnvironmentRoot: null, cancellationToken).ConfigureAwait(false);
    }

    internal static async Task<OpenCodeResolvedRuntimeSidecar> ResolveFromRootAsync(
        string root,
        string? sidecarEnvironmentRoot,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentAsset(out var asset))
        {
            throw new PlatformNotSupportedException(
                $"The custom OpenCodeAvalonia sidecar metadata does not yet include an asset for current RID '{RuntimeInformation.RuntimeIdentifier}'. Known RIDs: {string.Join(", ", SupportedAssets.Select(item => item.RuntimeIdentifier))}.");
        }

        if (!TryResolveFromRoot(root, asset, out var executablePath))
        {
            throw new InvalidOperationException(
                $"No valid app-local custom OpenCodeAvalonia sidecar was found under '{root}'. Interactive launchers never use ambient PATH opencode executables or official sidecars as fallbacks; run the repo/package staging route that writes runtimes/{asset.RuntimeIdentifier}/native/{asset.ExecutableName}.");
        }

        return await ValidateResolvedSidecarAsync(
            asset,
            executablePath,
            $"app-local custom sidecar under '{Path.GetFullPath(root)}'",
            sidecarEnvironmentRoot,
            cancellationToken).ConfigureAwait(false);
    }

    internal static async Task<OpenCodeResolvedManagedWslSidecar> ResolveManagedWslAsync(
        string? distro,
        OpenCodeManagedWslStateScope stateScope,
        CancellationToken cancellationToken)
    {
        return await ResolveManagedWslAsync(
            distro,
            packageRoot: null,
            OpenCodeManagedWslProcessCommandRunner.Shared,
            requireWindowsHost: true,
            stateScope,
            cancellationToken).ConfigureAwait(false);
    }

    internal static async Task<OpenCodeResolvedManagedWslSidecar> ResolveManagedWslAsync(
        string? distro,
        string? packageRoot,
        IOpenCodeManagedWslCommandRunner commandRunner,
        bool requireWindowsHost,
        OpenCodeManagedWslStateScope stateScope,
        CancellationToken cancellationToken)
    {
        if (requireWindowsHost && !OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Managed WSL sidecar acquisition is available only from a Windows host process.");
        }

        ArgumentNullException.ThrowIfNull(commandRunner);
        OpenCodeManagedWslProbeIsolation.ValidateStateEnvironmentLabel(stateScope);

        var asset = ManagedWslPackageAsset;
        var normalizedDistro = string.Empty;
        var linuxExecutablePath = string.Empty;
        var sourceDescription = string.Empty;
        OpenCodeManagedWslBuildProvenance? expectedBuildProvenance = null;

        var overrideExecutablePath = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_WSL_LINUX_SIDECAR_PATH")?.Trim() ?? string.Empty;
        if (overrideExecutablePath.Length > 0)
        {
            if (!overrideExecutablePath.StartsWith("/", StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "The development-only OPENCODE_AVALONIA_WSL_LINUX_SIDECAR_PATH override must name an absolute Linux path inside the selected Ubuntu WSL distro. Normal packaged managed WSL use does not require this variable.");
            }

            normalizedDistro = await OpenCodeManagedWslSidecarProvisioner.SelectAndPreflightUbuntuDistroAsync(
                distro,
                commandRunner,
                cancellationToken).ConfigureAwait(false);
            linuxExecutablePath = overrideExecutablePath;
            sourceDescription = $"managed WSL development override sidecar '{linuxExecutablePath}' in distro '{normalizedDistro}'";
        }
        else
        {
            var provisioned = await OpenCodeManagedWslSidecarProvisioner.ProvisionPackagedSidecarAsync(
                distro,
                packageRoot,
                asset,
                commandRunner,
                stateScope,
                cancellationToken).ConfigureAwait(false);
            normalizedDistro = provisioned.Distro;
            linuxExecutablePath = provisioned.LinuxExecutablePath;
            sourceDescription = provisioned.Description;
            expectedBuildProvenance = provisioned.BuildProvenance;
        }

        var version = await ReadManagedWslSidecarVersionAsync(normalizedDistro, linuxExecutablePath, commandRunner, stateScope, cancellationToken).ConfigureAwait(false);
        var identityKind = GetSelectedSidecarIdentityKind(version);
        if (identityKind == OpenCodeRuntimeSidecarIdentityKind.Unsupported)
        {
            throw new InvalidOperationException(
                $"Rejected managed WSL OpenCode sidecar '{linuxExecutablePath}' in distro '{normalizedDistro}' because it reported version '{version}'. This repo supports only the selected custom fork sidecar versions '{CustomReleaseVersion}' and '{CustomDevVersion}'.");
        }

        var provenance = await ValidateManagedWslProvenanceAsync(
            asset,
            normalizedDistro,
            linuxExecutablePath,
            version,
            identityKind,
            commandRunner,
            cancellationToken,
            expectedBuildProvenance).ConfigureAwait(false);

        return new OpenCodeResolvedManagedWslSidecar(
            normalizedDistro,
            linuxExecutablePath,
            asset,
            $"{sourceDescription} (version {version})",
            version,
            identityKind,
            SelectedIdentity,
            provenance.StampSourceMatched,
            provenance.ExecutableHashMatched,
            expectedBuildProvenance);
    }

    private static async Task<OpenCodeResolvedRuntimeSidecar> ValidateResolvedSidecarAsync(
        OpenCodeRuntimeSidecarAsset asset,
        string executablePath,
        string sourceDescription,
        string? sidecarEnvironmentRoot,
        CancellationToken cancellationToken)
    {
        EnsureExecutablePermissions(executablePath);
        var version = await ReadSidecarVersionAsync(executablePath, sidecarEnvironmentRoot, cancellationToken).ConfigureAwait(false);
        var identityKind = GetSelectedSidecarIdentityKind(version);
        if (identityKind == OpenCodeRuntimeSidecarIdentityKind.Unsupported)
        {
            throw new InvalidOperationException(
                $"Rejected OpenCode sidecar '{executablePath}' because it reported version '{version}'. This repo supports only the selected custom fork sidecar versions '{CustomReleaseVersion}' and '{CustomDevVersion}'; official sidecars and arbitrary '{CustomSidecarVersionFamilyPrefix}*' suffixes are not fallbacks.");
        }

        var provenance = ValidateProvenance(asset, executablePath, version, identityKind);
        return new OpenCodeResolvedRuntimeSidecar(
            asset,
            executablePath,
            $"{sourceDescription} '{executablePath}' (version {version})",
            version,
            identityKind,
            SelectedIdentity,
            provenance.StampSourceMatched,
            provenance.ExecutableHashMatched);
    }

    internal static bool IsCustomSidecarVersion(string version)
    {
        return GetSelectedSidecarIdentityKind(version) != OpenCodeRuntimeSidecarIdentityKind.Unsupported;
    }

    internal static OpenCodeRuntimeSidecarIdentityKind GetSelectedSidecarIdentityKind(string version)
    {
        var normalizedVersion = version.Trim();
        if (string.Equals(normalizedVersion, CustomReleaseVersion, StringComparison.Ordinal))
        {
            return OpenCodeRuntimeSidecarIdentityKind.Release;
        }

        return string.Equals(normalizedVersion, CustomDevVersion, StringComparison.Ordinal)
            ? OpenCodeRuntimeSidecarIdentityKind.Dev
            : OpenCodeRuntimeSidecarIdentityKind.Unsupported;
    }

    internal static void ValidateSelectedSidecarProvenance(
        OpenCodeRuntimeSidecarAsset asset,
        string executablePath,
        string version,
        OpenCodeRuntimeSidecarIdentityKind identityKind)
    {
        _ = ValidateProvenance(asset, executablePath, version, identityKind);
    }

    private static async Task<string> ReadSidecarVersionAsync(
        string executablePath,
        string? sidecarEnvironmentRoot,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        ApplyCurrentRidVersionProbeEnvironment(startInfo, sidecarEnvironmentRoot);
        startInfo.ArgumentList.Add("--version");

        using var process = new Process { StartInfo = startInfo };
        if (!process.Start())
        {
            throw new InvalidOperationException($"Failed to start OpenCode sidecar '{executablePath}' for version validation.");
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        var outputTask = process.StandardOutput.ReadToEndAsync(linked.Token);
        var errorTask = process.StandardError.ReadToEndAsync(linked.Token);
        try
        {
            await process.WaitForExitAsync(linked.Token).ConfigureAwait(false);
        }
        catch
        {
            TryKillProcess(process);
            throw;
        }

        var output = (await outputTask.ConfigureAwait(false)).Trim();
        var error = (await errorTask.ConfigureAwait(false)).Trim();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"OpenCode sidecar '{executablePath}' failed version validation with exit code {process.ExitCode}. Output: {output} {error}".Trim());
        }

        var version = string.IsNullOrWhiteSpace(output) ? error : output;
        if (string.IsNullOrWhiteSpace(version))
        {
            throw new InvalidOperationException($"OpenCode sidecar '{executablePath}' did not report a version.");
        }

        return version.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)[0];
    }

    private static async Task<string> ReadManagedWslSidecarVersionAsync(
        string distro,
        string linuxExecutablePath,
        IOpenCodeManagedWslCommandRunner commandRunner,
        OpenCodeManagedWslStateScope stateScope,
        CancellationToken cancellationToken)
    {
        var result = await commandRunner.RunDistroAsync(
            distro,
            [
                "/bin/sh",
                "-lc",
                OpenCodeManagedWslProbeIsolation.CreateIsolatedExecScript(),
                "oca-managed-wsl-version",
                stateScope.EnvironmentLabel,
                linuxExecutablePath,
                "--version",
            ],
            TimeSpan.FromSeconds(15),
            cancellationToken).ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"Managed WSL sidecar '{linuxExecutablePath}' in distro '{distro}' failed version validation with exit code {result.ExitCode}. Output: {result.Output} {result.Error}".Trim());
        }

        var version = string.IsNullOrWhiteSpace(result.Output) ? result.Error : result.Output;
        if (string.IsNullOrWhiteSpace(version))
        {
            throw new InvalidOperationException($"Managed WSL sidecar '{linuxExecutablePath}' in distro '{distro}' did not report a version.");
        }

        return version.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)[0];
    }

    private static async Task<(bool StampSourceMatched, bool ExecutableHashMatched)> ValidateManagedWslProvenanceAsync(
        OpenCodeRuntimeSidecarAsset asset,
        string distro,
        string linuxExecutablePath,
        string version,
        OpenCodeRuntimeSidecarIdentityKind identityKind,
        IOpenCodeManagedWslCommandRunner commandRunner,
        CancellationToken cancellationToken,
        OpenCodeManagedWslBuildProvenance? expectedBuildProvenance)
    {
        var stampPath = CombineLinuxPath(GetLinuxDirectoryName(linuxExecutablePath), DevSidecarStampFileName);
        var script = string.Join(
            "\n",
            "set -eu",
            $"stamp={ShellQuote(stampPath)}",
            $"exe={ShellQuote(linuxExecutablePath)}",
            "if [ ! -f \"$stamp\" ]; then",
            "  printf '%s\\n' '__OCA_STAMP_MISSING__'",
            "  exit 0",
            "fi",
            "printf '%s\\n' '__OCA_STAMP_PRESENT__'",
            "cat -- \"$stamp\"",
            "printf '\\n%s\\n' '__OCA_SHA256__'",
            "sha256sum -- \"$exe\" | cut -d ' ' -f 1");

        var result = await commandRunner.RunDistroAsync(distro, ["/bin/sh", "-lc", script], TimeSpan.FromSeconds(15), cancellationToken).ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"Managed WSL sidecar '{linuxExecutablePath}' in distro '{distro}' failed provenance validation with exit code {result.ExitCode}. Output: {result.Output} {result.Error}".Trim());
        }

        return ValidateManagedWslProvenanceOutput(
            asset,
            distro,
            linuxExecutablePath,
            stampPath,
            version,
            result.Output,
            identityKind,
            expectedBuildProvenance);
    }

    internal static (bool StampSourceMatched, bool ExecutableHashMatched) ValidateManagedWslProvenanceOutput(
        OpenCodeRuntimeSidecarAsset asset,
        string distro,
        string linuxExecutablePath,
        string stampPath,
        string version,
        string commandOutput,
        OpenCodeRuntimeSidecarIdentityKind identityKind,
        OpenCodeManagedWslBuildProvenance? expectedBuildProvenance = null)
    {
        var output = commandOutput.Trim();
        if (string.Equals(output, "__OCA_STAMP_MISSING__", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Rejected managed WSL custom sidecar '{linuxExecutablePath}' in distro '{distro}' because required provenance stamp '{stampPath}' is missing. Managed WSL sidecars must have WSL-side provenance and executable-hash proof; version string validation alone is not accepted.");
        }

        const string presentMarker = "__OCA_STAMP_PRESENT__";
        const string shaMarker = "__OCA_SHA256__";
        if (!output.StartsWith(presentMarker, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Managed WSL sidecar provenance validation for '{linuxExecutablePath}' in distro '{distro}' returned an invalid stamp envelope.");
        }

        var shaMarkerIndex = output.LastIndexOf(shaMarker, StringComparison.Ordinal);
        if (shaMarkerIndex < 0)
        {
            throw new InvalidOperationException($"Managed WSL sidecar provenance validation for '{linuxExecutablePath}' in distro '{distro}' did not return an executable hash.");
        }

        var stampJson = output[presentMarker.Length..shaMarkerIndex].Trim();
        var actualHash = output[(shaMarkerIndex + shaMarker.Length)..]
            .Trim()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(stampJson) || string.IsNullOrWhiteSpace(actualHash))
        {
            throw new InvalidOperationException($"Managed WSL sidecar provenance validation for '{linuxExecutablePath}' in distro '{distro}' returned incomplete provenance data.");
        }

        using var document = JsonDocument.Parse(stampJson);
        ValidateProvenanceStampFields(document.RootElement, actualHash, asset, stampPath, version, expectedBuildProvenance);
        return (StampSourceMatched: true, ExecutableHashMatched: true);
    }

    internal static string ResolveWslExecutablePath()
    {
        return ResolveWslExecutablePath(
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            File.Exists,
            Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess);
    }

    internal static string ResolveWslExecutablePath(
        string? windowsRoot,
        Func<string, bool> fileExists,
        bool preferSysnative = false)
    {
        ArgumentNullException.ThrowIfNull(fileExists);

        if (string.IsNullOrWhiteSpace(windowsRoot))
        {
            throw new FileNotFoundException(
                "Could not resolve managed WSL host executable because the Windows directory is unavailable. Managed WSL requires %SystemRoot%\\System32\\wsl.exe or %SystemRoot%\\Sysnative\\wsl.exe; ambient PATH lookup is not used.");
        }

        var system32 = Path.Combine(windowsRoot.Trim(), "System32", "wsl.exe");
        var sysnative = Path.Combine(windowsRoot.Trim(), "Sysnative", "wsl.exe");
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

        throw new FileNotFoundException(
            $"Could not resolve managed WSL host executable. Expected '{system32}' or '{sysnative}'; ambient PATH lookup is not used.");
    }

    internal static string ResolveWslHostWorkingDirectory(string wslExecutablePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(wslExecutablePath);

        var directory = Path.GetDirectoryName(wslExecutablePath);
        if (!string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory))
        {
            return directory;
        }

        return OpenCodeServerProcess.ResolveNeutralSidecarStartupDirectory();
    }

    private static (bool StampSourceMatched, bool ExecutableHashMatched) ValidateProvenance(
        OpenCodeRuntimeSidecarAsset asset,
        string executablePath,
        string version,
        OpenCodeRuntimeSidecarIdentityKind identityKind)
    {
        var stampPath = Path.Combine(Path.GetDirectoryName(executablePath) ?? string.Empty, DevSidecarStampFileName);
        if (!File.Exists(stampPath))
        {
            if (identityKind == OpenCodeRuntimeSidecarIdentityKind.Dev)
            {
                throw new InvalidOperationException(
                    $"Rejected custom dev sidecar '{executablePath}' because required provenance stamp '{stampPath}' is missing. The selected dev sidecar identity must be produced by the repo DebugHost sidecar workflow.");
            }

            return (StampSourceMatched: true, ExecutableHashMatched: true);
        }

        using var document = JsonDocument.Parse(File.ReadAllText(stampPath));
        var actualHash = GetFileSha256(executablePath);
        ValidateProvenanceStampFields(document.RootElement, actualHash, asset, stampPath, version);

        return (StampSourceMatched: true, ExecutableHashMatched: true);
    }

    private static void ValidateProvenanceStampFields(
        JsonElement root,
        string actualHash,
        OpenCodeRuntimeSidecarAsset asset,
        string stampPath,
        string version,
        OpenCodeManagedWslBuildProvenance? expectedBuildProvenance = null)
    {
        var identity = root.GetProperty("identity");
        var stampedVersion = GetRequiredString(identity, "devVersion", stampPath);
        var rid = GetRequiredString(identity, "runtimeIdentifier", stampPath);
        var parentGitlink = GetRequiredString(identity, "parentGitlink", stampPath);
        var upstreamCommit = GetRequiredString(identity, "upstreamCommit", stampPath);
        var executableHash = GetStampedExecutableHash(root, stampPath);

        if (!string.Equals(stampedVersion, version, StringComparison.Ordinal)
            || !string.Equals(rid, asset.RuntimeIdentifier, StringComparison.Ordinal)
            || !string.Equals(parentGitlink, ExpectedForkCommit, StringComparison.Ordinal)
            || !string.Equals(upstreamCommit, ExpectedForkCommit, StringComparison.Ordinal)
            || !string.Equals(executableHash, actualHash, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Rejected custom sidecar because provenance stamp '{stampPath}' does not match the required fork identity, RID, version, or executable hash.");
        }

        if (expectedBuildProvenance is not null)
        {
            if (!root.TryGetProperty("schemaVersion", out var schemaVersion)
                || schemaVersion.ValueKind != JsonValueKind.Number
                || !schemaVersion.TryGetInt32(out var actualSchemaVersion)
                || actualSchemaVersion != 2
                || !root.TryGetProperty("buildProvenance", out var actualBuildProvenance)
                || !string.Equals(JsonSerializer.Serialize(actualBuildProvenance), expectedBuildProvenance.CanonicalJson, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Rejected managed WSL packaged sidecar because provenance stamp '{stampPath}' does not exactly match the validated package build provenance.");
            }
        }
    }

    private static string GetLinuxDirectoryName(string path)
    {
        var index = path.LastIndexOf('/');
        return index <= 0 ? "/" : path[..index];
    }

    private static string CombineLinuxPath(string directory, string fileName)
    {
        return directory == "/" ? "/" + fileName : directory.TrimEnd('/') + "/" + fileName;
    }

    private static string ShellQuote(string value)
    {
        return "'" + value.Replace("'", "'\\''", StringComparison.Ordinal) + "'";
    }

    private static string GetStampedExecutableHash(JsonElement root, string stampPath)
    {
        if (root.TryGetProperty("appLocal", out var appLocal)
            && appLocal.TryGetProperty("executableSha256", out var appLocalHash)
            && appLocalHash.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(appLocalHash.GetString()))
        {
            return appLocalHash.GetString()!;
        }

        if (root.TryGetProperty("cache", out var cache)
            && cache.TryGetProperty("executableSha256", out var cacheHash)
            && cacheHash.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(cacheHash.GetString()))
        {
            return cacheHash.GetString()!;
        }

        throw new InvalidOperationException($"Sidecar provenance stamp '{stampPath}' does not include an executable hash.");
    }

    private static string GetRequiredString(JsonElement element, string propertyName, string stampPath)
    {
        if (!element.TryGetProperty(propertyName, out var property)
            || property.ValueKind != JsonValueKind.String
            || string.IsNullOrWhiteSpace(property.GetString()))
        {
            throw new InvalidOperationException($"Sidecar provenance stamp '{stampPath}' is missing required field '{propertyName}'.");
        }

        return property.GetString()!;
    }

    private static string GetFileSha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static void ApplyCurrentRidVersionProbeEnvironment(ProcessStartInfo startInfo, string? sidecarEnvironmentRoot)
    {
        if (string.IsNullOrWhiteSpace(sidecarEnvironmentRoot))
        {
            return;
        }

        var root = Path.GetFullPath(sidecarEnvironmentRoot);
        OpenCodeSidecarConnectionSecurity.ScrubUnsupportedInheritedEnvironment(startInfo);
        OpenCodeServerProcess.ApplySidecarStateEnvironment(startInfo, root);
        startInfo.Environment["OPENCODE_DISABLE_AUTOUPDATE"] = "1";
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

    private static string? TryGetCurrentRuntimeIdentifier()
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

        return os is null || architecture is null ? null : $"{os}-{architecture}";
    }

    private static bool TryResolveFromOverride(OpenCodeRuntimeSidecarAsset asset, out string executablePath)
    {
        var overridePath = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        return TryResolveFromRoot(overridePath, asset, out executablePath);
    }

    private static bool TryResolveAppLocal(OpenCodeRuntimeSidecarAsset asset, out string executablePath)
    {
        foreach (var root in new[]
                 {
                     AppContext.BaseDirectory,
                     Path.GetDirectoryName(typeof(OpenCodeRuntimeSidecarResolver).Assembly.Location),
                 })
        {
            if (TryResolveFromRoot(root, asset, out executablePath))
            {
                return true;
            }
        }

        executablePath = string.Empty;
        return false;
    }

    private static bool TryResolveFromRoot(string? root, OpenCodeRuntimeSidecarAsset asset, out string executablePath)
    {
        executablePath = string.Empty;
        if (string.IsNullOrWhiteSpace(root))
        {
            return false;
        }

        var fullRoot = Path.GetFullPath(root);
        foreach (var candidate in GetExecutableCandidates(fullRoot, asset))
        {
            if (!File.Exists(candidate))
            {
                continue;
            }

            executablePath = candidate;
            return true;
        }

        return false;
    }

    private static IEnumerable<string> GetExecutableCandidates(string root, OpenCodeRuntimeSidecarAsset asset)
    {
        if (File.Exists(root))
        {
            yield return root;
            yield break;
        }

        yield return Path.Combine(root, asset.ExecutableName);
        yield return Path.Combine(root, asset.RuntimeIdentifier, asset.ExecutableName);
        yield return Path.Combine(root, "runtimes", asset.RuntimeIdentifier, "native", asset.ExecutableName);
    }

    private static void EnsureExecutablePermissions(string executablePath)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        File.SetUnixFileMode(
            executablePath,
            UnixFileMode.UserRead
            | UnixFileMode.UserWrite
            | UnixFileMode.UserExecute
            | UnixFileMode.GroupRead
            | UnixFileMode.GroupExecute
            | UnixFileMode.OtherRead
            | UnixFileMode.OtherExecute);
    }
}

internal enum OpenCodeRuntimeSidecarIdentityKind
{
    Unsupported,
    Release,
    Dev,
}

internal sealed record OpenCodeResolvedRuntimeSidecar(
    OpenCodeRuntimeSidecarAsset Asset,
    string ExecutablePath,
    string Description,
    string Version,
    OpenCodeRuntimeSidecarIdentityKind IdentityKind,
    OpenCodeSelectedRuntimeSidecarIdentity SelectedIdentity,
    bool StampSourceMatched,
    bool ExecutableHashMatched);

internal sealed record OpenCodeResolvedManagedWslSidecar(
    string Distro,
    string LinuxExecutablePath,
    OpenCodeRuntimeSidecarAsset Asset,
    string Description,
    string Version,
    OpenCodeRuntimeSidecarIdentityKind IdentityKind,
    OpenCodeSelectedRuntimeSidecarIdentity SelectedIdentity,
    bool StampSourceMatched,
    bool ExecutableHashMatched,
    OpenCodeManagedWslBuildProvenance? BuildProvenance);

internal sealed record OpenCodeSelectedRuntimeSidecarIdentity(
    string VersionFamilyPrefix,
    string ReleaseVersion,
    string DevVersion,
    string ReleaseRepository,
    string ExpectedForkSourceCommit)
{
    public IReadOnlyCollection<string> AcceptedVersions { get; } = [ReleaseVersion, DevVersion];
}

internal sealed record OpenCodeRuntimeSidecarAsset(
    string RuntimeIdentifier,
    string AssetName,
    string ExecutableName);
