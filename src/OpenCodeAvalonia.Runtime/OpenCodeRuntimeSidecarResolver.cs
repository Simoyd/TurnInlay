using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace OpenCodeAvalonia.Runtime;

internal static class OpenCodeRuntimeSidecarResolver
{
    private const string CustomSidecarVersionPrefix = "1.14.24-avalonia.";
    private const string CustomReleaseVersion = "1.14.24-avalonia.20260427.1";
    private const string CustomReleaseRepository = "Simoyd/opencode";
    private const string ExpectedForkCommit = "22e515ae8b2b64d766ae2fd198aa0b68eb50c71b";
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

    public static string ReleaseTag => $"v{CustomReleaseVersion}";

    public static string ExpectedCustomVersionPrefix => CustomSidecarVersionPrefix;

    public static string ExpectedForkSourceCommit => ExpectedForkCommit;

    public static IReadOnlyList<OpenCodeRuntimeSidecarAsset> SupportedRuntimeMatrix => SupportedAssets;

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
                $"The custom OpenCodeAvalonia sidecar matrix does not yet include an asset for '{RuntimeInformation.RuntimeIdentifier}'. Supported RIDs: {string.Join(", ", SupportedAssets.Select(item => item.RuntimeIdentifier))}.");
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
        // the old official 1.14.24 cache. Agents must use the repo-recorded fork sidecar
        // produced by the sample-host ensure script or an explicitly supplied custom artifact.
        throw new InvalidOperationException(
            "No valid custom OpenCodeAvalonia sidecar was found. Official anomalyco/opencode sidecars are unsupported for this repo. Run the Debug sample-host build to create the app-local fork sidecar, or set OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT to a custom fork sidecar whose --version starts with '1.14.24-avalonia.'.");
    }

    private static async Task<OpenCodeResolvedRuntimeSidecar> ValidateResolvedSidecarAsync(
        OpenCodeRuntimeSidecarAsset asset,
        string executablePath,
        string sourceDescription,
        CancellationToken cancellationToken)
    {
        EnsureExecutablePermissions(executablePath);
        var version = await ReadSidecarVersionAsync(executablePath, cancellationToken).ConfigureAwait(false);
        if (!IsCustomSidecarVersion(version))
        {
            throw new InvalidOperationException(
                $"Rejected OpenCode sidecar '{executablePath}' because it reported version '{version}'. This repo only supports custom fork sidecars whose version starts with '{CustomSidecarVersionPrefix}'; official anomalyco/opencode sidecars are not a fallback.");
        }

        ValidateDevStampIfPresent(asset, executablePath, version);
        return new OpenCodeResolvedRuntimeSidecar(
            asset,
            executablePath,
            $"{sourceDescription} '{executablePath}' (version {version})",
            version);
    }

    internal static bool IsCustomSidecarVersion(string version)
    {
        return version.Trim().StartsWith(CustomSidecarVersionPrefix, StringComparison.Ordinal);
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

    private static void ValidateDevStampIfPresent(OpenCodeRuntimeSidecarAsset asset, string executablePath, string version)
    {
        var stampPath = Path.Combine(Path.GetDirectoryName(executablePath) ?? string.Empty, DevSidecarStampFileName);
        if (!File.Exists(stampPath))
        {
            return;
        }

        using var document = JsonDocument.Parse(File.ReadAllText(stampPath));
        var root = document.RootElement;
        var identity = root.GetProperty("identity");
        var stampedVersion = GetRequiredString(identity, "devVersion", stampPath);
        var rid = GetRequiredString(identity, "runtimeIdentifier", stampPath);
        var parentGitlink = GetRequiredString(identity, "parentGitlink", stampPath);
        var upstreamCommit = GetRequiredString(identity, "upstreamCommit", stampPath);
        var executableHash = GetStampedExecutableHash(root, stampPath);
        var actualHash = GetFileSha256(executablePath);

        if (!string.Equals(stampedVersion, version, StringComparison.Ordinal)
            || !string.Equals(rid, asset.RuntimeIdentifier, StringComparison.Ordinal)
            || !string.Equals(parentGitlink, ExpectedForkCommit, StringComparison.Ordinal)
            || !string.Equals(upstreamCommit, ExpectedForkCommit, StringComparison.Ordinal)
            || !string.Equals(executableHash, actualHash, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Rejected custom sidecar '{executablePath}' because provenance stamp '{stampPath}' does not match the required fork identity, RID, version, or executable hash.");
        }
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

internal sealed record OpenCodeResolvedRuntimeSidecar(
    OpenCodeRuntimeSidecarAsset Asset,
    string ExecutablePath,
    string Description,
    string Version);

internal sealed record OpenCodeRuntimeSidecarAsset(
    string RuntimeIdentifier,
    string AssetName,
    string ExecutableName);
