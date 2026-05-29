using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace OpenCodeAvalonia.Runtime;

internal static class OpenCodeRuntimeSidecarResolver
{
    private const string CustomSidecarVersionFamilyPrefix = "1.15.10-avalonia.";
    private const string CustomReleaseVersion = "1.15.10-avalonia.20260524.1";
    private const string CustomDevVersion = "1.15.10-avalonia.dev";
    private const string CustomReleaseRepository = "Simoyd/opencode";
    private const string ExpectedForkCommit = "6b9b5b22d3cca9c119188f7fb1ce02bff22f523b";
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
        if (!TryGetCurrentAsset(out var asset))
        {
            throw new PlatformNotSupportedException(
                $"The custom OpenCodeAvalonia sidecar metadata does not yet include an asset for current RID '{RuntimeInformation.RuntimeIdentifier}'. Known RIDs: {string.Join(", ", SupportedAssets.Select(item => item.RuntimeIdentifier))}.");
        }

        if (TryResolveFromOverride(asset, out var overridePath))
        {
            return await ValidateResolvedSidecarAsync(asset, overridePath, "override custom sidecar", cancellationToken).ConfigureAwait(false);
        }

        if (TryResolveAppLocal(asset, out var appLocalPath))
        {
            return await ValidateResolvedSidecarAsync(asset, appLocalPath, "app-local custom sidecar", cancellationToken).ConfigureAwait(false);
        }

        // Intentional guardrail: do not download official anomalyco/opencode assets or reuse
        // old official caches. Agents must use the repo-recorded fork sidecar
        // produced by the DebugHost ensure script or an explicitly supplied custom artifact.
        throw new InvalidOperationException(
            $"No valid custom OpenCodeAvalonia sidecar was found. Official anomalyco/opencode sidecars are unsupported for this repo. Run the DebugHost build to create the app-local fork sidecar, or set OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT to the selected custom fork sidecar reporting '{CustomReleaseVersion}' or '{CustomDevVersion}'.");
    }

    internal static async Task<OpenCodeResolvedManagedWslSidecar> ResolveManagedWslAsync(
        string? distro,
        CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Managed WSL sidecar acquisition is available only from a Windows host process.");
        }

        var normalizedDistro = distro?.Trim() ?? string.Empty;
        if (normalizedDistro.Length == 0)
        {
            throw new InvalidOperationException("Managed WSL sidecar acquisition requires an explicit WSL distro/authority.");
        }

        var linuxExecutablePath = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_WSL_LINUX_SIDECAR_PATH")?.Trim() ?? string.Empty;
        if (linuxExecutablePath.Length == 0 || !linuxExecutablePath.StartsWith("/", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Managed WSL sidecar acquisition requires OPENCODE_AVALONIA_WSL_LINUX_SIDECAR_PATH to name an absolute Linux path to the repo-selected custom OpenCode sidecar inside the selected distro. Linux sidecar ensure/provenance is not automatic in this source-only slice.");
        }

        var rid = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_WSL_RUNTIME_IDENTIFIER")?.Trim();
        if (string.IsNullOrWhiteSpace(rid))
        {
            rid = "linux-x64";
        }

        var asset = SupportedAssets.FirstOrDefault(candidate => string.Equals(candidate.RuntimeIdentifier, rid, StringComparison.Ordinal));
        if (asset is null || !asset.RuntimeIdentifier.StartsWith("linux-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Managed WSL sidecar acquisition requires a supported Linux runtime identifier. Requested '{rid}'. Known Linux RIDs: {string.Join(", ", SupportedAssets.Where(static item => item.RuntimeIdentifier.StartsWith("linux-", StringComparison.Ordinal)).Select(static item => item.RuntimeIdentifier))}.");
        }

        var version = await ReadManagedWslSidecarVersionAsync(normalizedDistro, linuxExecutablePath, cancellationToken).ConfigureAwait(false);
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
            cancellationToken).ConfigureAwait(false);

        return new OpenCodeResolvedManagedWslSidecar(
            normalizedDistro,
            linuxExecutablePath,
            asset,
            $"managed WSL custom sidecar '{linuxExecutablePath}' in distro '{normalizedDistro}' (version {version})",
            version,
            identityKind,
            SelectedIdentity,
            provenance.StampSourceMatched,
            provenance.ExecutableHashMatched);
    }

    private static async Task<OpenCodeResolvedRuntimeSidecar> ValidateResolvedSidecarAsync(
        OpenCodeRuntimeSidecarAsset asset,
        string executablePath,
        string sourceDescription,
        CancellationToken cancellationToken)
    {
        EnsureExecutablePermissions(executablePath);
        var version = await ReadSidecarVersionAsync(executablePath, cancellationToken).ConfigureAwait(false);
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

    private static async Task<string> ReadSidecarVersionAsync(string executablePath, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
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
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = ResolveWslExecutablePath(),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        OpenCodeSidecarConnectionSecurity.ApplyWslHostEnvironmentAllowlist(startInfo);
        startInfo.ArgumentList.Add("--distribution");
        startInfo.ArgumentList.Add(distro);
        startInfo.ArgumentList.Add("--exec");
        startInfo.ArgumentList.Add(linuxExecutablePath);
        startInfo.ArgumentList.Add("--version");

        using var process = new Process { StartInfo = startInfo };
        if (!process.Start())
        {
            throw new InvalidOperationException($"Failed to start WSL distro '{distro}' for managed sidecar version validation.");
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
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
                $"Managed WSL sidecar '{linuxExecutablePath}' in distro '{distro}' failed version validation with exit code {process.ExitCode}. Output: {output} {error}".Trim());
        }

        var version = string.IsNullOrWhiteSpace(output) ? error : output;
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
        CancellationToken cancellationToken)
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

        var result = await RunManagedWslCommandAsync(distro, ["/bin/sh", "-lc", script], cancellationToken).ConfigureAwait(false);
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
            identityKind);
    }

    internal static (bool StampSourceMatched, bool ExecutableHashMatched) ValidateManagedWslProvenanceOutput(
        OpenCodeRuntimeSidecarAsset asset,
        string distro,
        string linuxExecutablePath,
        string stampPath,
        string version,
        string commandOutput,
        OpenCodeRuntimeSidecarIdentityKind identityKind)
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
        ValidateProvenanceStampFields(document.RootElement, actualHash, asset, stampPath, version);
        return (StampSourceMatched: true, ExecutableHashMatched: true);
    }

    private static async Task<(int ExitCode, string Output, string Error)> RunManagedWslCommandAsync(
        string distro,
        IReadOnlyList<string> command,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = ResolveWslExecutablePath(),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        OpenCodeSidecarConnectionSecurity.ApplyWslHostEnvironmentAllowlist(startInfo);
        startInfo.ArgumentList.Add("--distribution");
        startInfo.ArgumentList.Add(distro);
        startInfo.ArgumentList.Add("--exec");
        foreach (var argument in command)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = startInfo };
        if (!process.Start())
        {
            throw new InvalidOperationException($"Failed to start WSL distro '{distro}' for managed sidecar validation.");
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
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

        return (process.ExitCode, (await outputTask.ConfigureAwait(false)).Trim(), (await errorTask.ConfigureAwait(false)).Trim());
    }

    private static string ResolveWslExecutablePath()
    {
        var windowsRoot = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var candidate = string.IsNullOrWhiteSpace(windowsRoot)
            ? null
            : Path.Combine(windowsRoot, "System32", "wsl.exe");
        return !string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate)
            ? candidate
            : "wsl.exe";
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
        string version)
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
        yield return Path.Combine(root, "opencode-runtime", asset.RuntimeIdentifier, asset.ExecutableName);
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
    bool ExecutableHashMatched);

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
