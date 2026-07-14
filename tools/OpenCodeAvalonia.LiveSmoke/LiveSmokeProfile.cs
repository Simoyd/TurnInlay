using System.Security.Cryptography;
using System.Text.Json;

namespace OpenCodeAvalonia.LiveSmoke;

internal sealed record PreparedLiveSmokeProfile(
    string EnvironmentRoot,
    string RuntimeStorageRoot,
    int ConfigFileCount);

internal static class LiveSmokeProfile
{
    internal static PreparedLiveSmokeProfile Prepare(string sourceProfileRoot, string runRoot)
    {
        var sourceRoot = Path.GetFullPath(sourceProfileRoot);
        var sourceConfigRoot = Path.Combine(sourceRoot, "sidecar-state", "config");
        var sourceAuthPath = Path.Combine(sourceRoot, "sidecar-state", "data", "auth.json");
        if (!Directory.Exists(sourceConfigRoot) || !File.Exists(Path.Combine(sourceConfigRoot, "opencode.json")))
        {
            throw new InvalidOperationException("The source profile does not contain sidecar-state/config/opencode.json.");
        }

        if (!File.Exists(sourceAuthPath))
        {
            throw new InvalidOperationException("The source profile does not contain sidecar-state/data/auth.json.");
        }

        var environmentRoot = Path.Combine(Path.GetFullPath(runRoot), "environment");
        if (Directory.Exists(environmentRoot))
        {
            throw new InvalidOperationException("The Live Smoke run environment already exists; refusing to merge profile state.");
        }

        var sidecarStateRoot = Path.Combine(environmentRoot, "sidecar-state");
        var targetConfigRoot = Path.Combine(sidecarStateRoot, "config");
        var targetDataRoot = Path.Combine(sidecarStateRoot, "data");
        var runtimeStorageRoot = Path.Combine(environmentRoot, "runtime-storage");
        foreach (var directory in new[]
                 {
                     environmentRoot,
                     sidecarStateRoot,
                     targetConfigRoot,
                     targetDataRoot,
                     Path.Combine(sidecarStateRoot, "cache"),
                     Path.Combine(sidecarStateRoot, "state"),
                     Path.Combine(sidecarStateRoot, "locks"),
                     runtimeStorageRoot,
                 })
        {
            Directory.CreateDirectory(directory);
            SetPrivateDirectoryMode(directory);
        }

        var configFileCount = CopyConfigTree(sourceConfigRoot, targetConfigRoot);
        var targetAuthPath = Path.Combine(targetDataRoot, "auth.json");
        File.Copy(sourceAuthPath, targetAuthPath, overwrite: false);
        SetPrivateFileMode(targetAuthPath);
        EnsureFilesMatch(sourceAuthPath, targetAuthPath, "auth");

        var metadata = new
        {
            schemaVersion = 1,
            profile = "LiveSmoke",
            environmentRootKind = "run-local",
            installId = "live-smoke",
            validationCaveats = "Ignored manual real-provider evidence; not a packaged release environment",
            createdUtc = DateTimeOffset.UtcNow,
        };
        var metadataPath = Path.Combine(environmentRoot, "environment-metadata.json");
        File.WriteAllText(
            metadataPath,
            JsonSerializer.Serialize(metadata, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
        SetPrivateFileMode(metadataPath);

        return new PreparedLiveSmokeProfile(environmentRoot, runtimeStorageRoot, configFileCount);
    }

    private static int CopyConfigTree(string sourceRoot, string targetRoot)
    {
        var count = 0;
        foreach (var entry in new DirectoryInfo(sourceRoot).EnumerateFileSystemInfos())
        {
            if (string.Equals(entry.Name, ".git", StringComparison.Ordinal))
            {
                continue;
            }

            if (entry.LinkTarget is not null)
            {
                throw new InvalidOperationException("The source config contains a symbolic link; Live Smoke refuses to copy link targets.");
            }

            var targetPath = Path.Combine(targetRoot, entry.Name);
            if (entry is DirectoryInfo sourceDirectory)
            {
                Directory.CreateDirectory(targetPath);
                SetPrivateDirectoryMode(targetPath);
                count += CopyConfigTree(sourceDirectory.FullName, targetPath);
                continue;
            }

            if (entry is not FileInfo sourceFile)
            {
                throw new InvalidOperationException("The source config contains an unsupported filesystem entry.");
            }

            sourceFile.CopyTo(targetPath, overwrite: false);
            EnsureFilesMatch(sourceFile.FullName, targetPath, "config");
            count++;
        }

        return count;
    }

    private static void EnsureFilesMatch(string sourcePath, string targetPath, string label)
    {
        using var source = File.OpenRead(sourcePath);
        using var target = File.OpenRead(targetPath);
        var sourceHash = SHA256.HashData(source);
        var targetHash = SHA256.HashData(target);
        if (!CryptographicOperations.FixedTimeEquals(sourceHash, targetHash))
        {
            throw new InvalidOperationException($"The copied {label} content did not match its source.");
        }
    }

    private static void SetPrivateDirectoryMode(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(
                path,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    private static void SetPrivateFileMode(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
    }
}
