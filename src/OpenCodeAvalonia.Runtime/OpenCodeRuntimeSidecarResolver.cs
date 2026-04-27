using System.Collections.ObjectModel;
using System.Formats.Tar;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace OpenCodeAvalonia.Runtime;

internal static class OpenCodeRuntimeSidecarResolver
{
    private const string ReleaseVersion = "1.14.24";
    private const string ReleaseRepository = "anomalyco/opencode";
    private static readonly SemaphoreSlim InstallLock = new(1, 1);
    private static readonly ReadOnlyCollection<OpenCodeRuntimeSidecarAsset> SupportedAssets =
        new(
        [
            new("win-x64", "opencode-windows-x64-baseline.zip", "opencode.exe", OpenCodeRuntimeArchiveKind.Zip),
            new("win-arm64", "opencode-windows-arm64.zip", "opencode.exe", OpenCodeRuntimeArchiveKind.Zip),
            new("linux-x64", "opencode-linux-x64-baseline.tar.gz", "opencode", OpenCodeRuntimeArchiveKind.TarGz),
            new("linux-arm64", "opencode-linux-arm64.tar.gz", "opencode", OpenCodeRuntimeArchiveKind.TarGz),
            new("osx-x64", "opencode-darwin-x64-baseline.zip", "opencode", OpenCodeRuntimeArchiveKind.Zip),
            new("osx-arm64", "opencode-darwin-arm64.zip", "opencode", OpenCodeRuntimeArchiveKind.Zip),
        ]);

    public static string ReleaseTag => $"v{ReleaseVersion}";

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
        return new Uri($"https://github.com/{ReleaseRepository}/releases/download/{ReleaseTag}/{asset.AssetName}");
    }

    public static async Task<OpenCodeResolvedRuntimeSidecar> ResolveAsync(CancellationToken cancellationToken)
    {
        if (!TryGetCurrentAsset(out var asset))
        {
            throw new PlatformNotSupportedException(
                $"The supported OpenCode runtime path does not yet include a sidecar asset for '{RuntimeInformation.RuntimeIdentifier}'. Supported RIDs: {string.Join(", ", SupportedAssets.Select(item => item.RuntimeIdentifier))}.");
        }

        if (TryResolveFromOverride(asset, out var overridePath))
        {
            EnsureExecutablePermissions(overridePath);
            return new OpenCodeResolvedRuntimeSidecar(asset, overridePath, $"override sidecar '{overridePath}'");
        }

        if (TryResolveAppLocal(asset, out var appLocalPath))
        {
            EnsureExecutablePermissions(appLocalPath);
            return new OpenCodeResolvedRuntimeSidecar(asset, appLocalPath, $"app-local packaged sidecar '{appLocalPath}'");
        }

        if (TryResolveAppLocalArchive(asset, out var appLocalArchivePath))
        {
            var installedPath = await EnsureAppLocalArchiveInstallAsync(asset, appLocalArchivePath, cancellationToken).ConfigureAwait(false);
            return new OpenCodeResolvedRuntimeSidecar(asset, installedPath, $"app-local packaged archive '{appLocalArchivePath}' extracted to '{installedPath}'");
        }

        var cachedPath = await EnsureCachedInstallAsync(asset, cancellationToken).ConfigureAwait(false);
        return new OpenCodeResolvedRuntimeSidecar(asset, cachedPath, $"runtime-owned cached sidecar '{cachedPath}'");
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

    private static bool TryResolveAppLocalArchive(OpenCodeRuntimeSidecarAsset asset, out string archivePath)
    {
        foreach (var root in new[]
                 {
                     AppContext.BaseDirectory,
                     Path.GetDirectoryName(typeof(OpenCodeRuntimeSidecarResolver).Assembly.Location),
                 })
        {
            if (TryResolveArchiveFromRoot(root, asset, out archivePath))
            {
                return true;
            }
        }

        archivePath = string.Empty;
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

    private static bool TryResolveArchiveFromRoot(string? root, OpenCodeRuntimeSidecarAsset asset, out string archivePath)
    {
        archivePath = string.Empty;
        if (string.IsNullOrWhiteSpace(root))
        {
            return false;
        }

        var fullRoot = Path.GetFullPath(root);
        foreach (var candidate in GetArchiveCandidates(fullRoot, asset))
        {
            if (!File.Exists(candidate))
            {
                continue;
            }

            archivePath = candidate;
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

    private static IEnumerable<string> GetArchiveCandidates(string root, OpenCodeRuntimeSidecarAsset asset)
    {
        if (File.Exists(root))
        {
            yield return root;
            yield break;
        }

        yield return Path.Combine(root, asset.AssetName);
        yield return Path.Combine(root, asset.RuntimeIdentifier, asset.AssetName);
        yield return Path.Combine(root, "runtimes", asset.RuntimeIdentifier, "native", asset.AssetName);
        yield return Path.Combine(root, "opencode-runtime", asset.RuntimeIdentifier, asset.AssetName);
    }

    private static async Task<string> EnsureAppLocalArchiveInstallAsync(
        OpenCodeRuntimeSidecarAsset asset,
        string archivePath,
        CancellationToken cancellationToken)
    {
        var archiveHash = await ComputeFileSha256HexAsync(archivePath, cancellationToken).ConfigureAwait(false);
        var installDirectory = GetAppLocalArchiveInstallDirectory(asset, archiveHash);
        var installedBinary = Path.Combine(installDirectory, asset.ExecutableName);
        if (File.Exists(installedBinary))
        {
            EnsureExecutablePermissions(installedBinary);
            return installedBinary;
        }

        await InstallLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (File.Exists(installedBinary))
            {
                EnsureExecutablePermissions(installedBinary);
                return installedBinary;
            }

            var parentDirectory = Directory.GetParent(installDirectory)?.FullName
                ?? throw new InvalidOperationException("Unable to determine the runtime sidecar app-local archive install root.");
            Directory.CreateDirectory(parentDirectory);

            var tempRoot = Path.Combine(parentDirectory, $"tmp-app-local-{Guid.NewGuid():N}");
            try
            {
                Directory.CreateDirectory(tempRoot);
                ExtractAssetArchive(asset, archivePath, tempRoot);

                var extractedBinary = FindExtractedBinary(tempRoot, asset.ExecutableName);
                if (extractedBinary is null)
                {
                    throw new InvalidOperationException(
                        $"The app-local OpenCode asset '{archivePath}' did not contain '{asset.ExecutableName}'.");
                }

                EnsureExecutablePermissions(extractedBinary);
                if (Directory.Exists(installDirectory))
                {
                    Directory.Delete(installDirectory, recursive: true);
                }

                Directory.Move(tempRoot, installDirectory);
            }
            finally
            {
                if (Directory.Exists(tempRoot))
                {
                    Directory.Delete(tempRoot, recursive: true);
                }
            }

            EnsureExecutablePermissions(installedBinary);
            return installedBinary;
        }
        finally
        {
            InstallLock.Release();
        }
    }

    private static async Task<string> EnsureCachedInstallAsync(OpenCodeRuntimeSidecarAsset asset, CancellationToken cancellationToken)
    {
        var installDirectory = GetInstallDirectory(asset);
        var installedBinary = Path.Combine(installDirectory, asset.ExecutableName);
        if (File.Exists(installedBinary))
        {
            EnsureExecutablePermissions(installedBinary);
            return installedBinary;
        }

        await InstallLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (File.Exists(installedBinary))
            {
                EnsureExecutablePermissions(installedBinary);
                return installedBinary;
            }

            var parentDirectory = Directory.GetParent(installDirectory)?.FullName
                ?? throw new InvalidOperationException("Unable to determine the runtime sidecar install root.");
            Directory.CreateDirectory(parentDirectory);

            var tempRoot = Path.Combine(parentDirectory, $"tmp-{Guid.NewGuid():N}");
            var archivePath = Path.Combine(parentDirectory, $"{asset.RuntimeIdentifier}-{Guid.NewGuid():N}{GetArchiveExtension(asset)}");

            try
            {
                await DownloadAssetAsync(asset, archivePath, cancellationToken).ConfigureAwait(false);
                Directory.CreateDirectory(tempRoot);
                ExtractAssetArchive(asset, archivePath, tempRoot);

                var extractedBinary = FindExtractedBinary(tempRoot, asset.ExecutableName);
                if (extractedBinary is null)
                {
                    throw new InvalidOperationException(
                        $"The downloaded OpenCode asset '{asset.AssetName}' did not contain '{asset.ExecutableName}'.");
                }

                EnsureExecutablePermissions(extractedBinary);
                if (Directory.Exists(installDirectory))
                {
                    Directory.Delete(installDirectory, recursive: true);
                }

                Directory.Move(tempRoot, installDirectory);
            }
            finally
            {
                if (File.Exists(archivePath))
                {
                    File.Delete(archivePath);
                }

                if (Directory.Exists(tempRoot))
                {
                    Directory.Delete(tempRoot, recursive: true);
                }
            }

            EnsureExecutablePermissions(installedBinary);
            return installedBinary;
        }
        finally
        {
            InstallLock.Release();
        }
    }

    private static string GetInstallDirectory(OpenCodeRuntimeSidecarAsset asset)
    {
        return Path.Combine(GetCacheRoot(), ReleaseVersion, asset.RuntimeIdentifier);
    }

    private static string GetAppLocalArchiveInstallDirectory(OpenCodeRuntimeSidecarAsset asset, string archiveHash)
    {
        return Path.Combine(GetCacheRoot(), "app-local", ReleaseVersion, asset.RuntimeIdentifier, archiveHash[..16]);
    }

    private static string GetCacheRoot()
    {
        var overrideRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_CACHE_ROOT");
        if (!string.IsNullOrWhiteSpace(overrideRoot))
        {
            return Path.GetFullPath(overrideRoot);
        }

        var localApplicationData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localApplicationData))
        {
            localApplicationData = Path.GetTempPath();
        }

        return Path.Combine(localApplicationData, "OpenCodeAvalonia", "runtime-sidecars");
    }

    private static string GetArchiveExtension(OpenCodeRuntimeSidecarAsset asset)
    {
        return asset.ArchiveKind == OpenCodeRuntimeArchiveKind.Zip ? ".zip" : ".tar.gz";
    }

    private static async Task DownloadAssetAsync(OpenCodeRuntimeSidecarAsset asset, string archivePath, CancellationToken cancellationToken)
    {
        using var client = new HttpClient();
        using var response = await client.GetAsync(GetAssetDownloadUri(asset), HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        await using var sourceStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using var destinationStream = File.Create(archivePath);
        await sourceStream.CopyToAsync(destinationStream, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<string> ComputeFileSha256HexAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static void ExtractAssetArchive(OpenCodeRuntimeSidecarAsset asset, string archivePath, string destinationDirectory)
    {
        if (asset.ArchiveKind == OpenCodeRuntimeArchiveKind.Zip)
        {
            ZipFile.ExtractToDirectory(archivePath, destinationDirectory, overwriteFiles: true);
            return;
        }

        using var archiveStream = File.OpenRead(archivePath);
        using var gzipStream = new GZipStream(archiveStream, CompressionMode.Decompress);
        TarFile.ExtractToDirectory(gzipStream, destinationDirectory, overwriteFiles: true);
    }

    private static string? FindExtractedBinary(string directory, string executableName)
    {
        var directPath = Path.Combine(directory, executableName);
        if (File.Exists(directPath))
        {
            return directPath;
        }

        return Directory
            .EnumerateFiles(directory, executableName, SearchOption.AllDirectories)
            .FirstOrDefault();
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
    string Description);

internal sealed record OpenCodeRuntimeSidecarAsset(
    string RuntimeIdentifier,
    string AssetName,
    string ExecutableName,
    OpenCodeRuntimeArchiveKind ArchiveKind);

internal enum OpenCodeRuntimeArchiveKind
{
    Zip,
    TarGz,
}
