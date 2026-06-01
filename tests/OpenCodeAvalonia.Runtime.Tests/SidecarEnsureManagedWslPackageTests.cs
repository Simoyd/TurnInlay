using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using OpenCodeAvalonia.SidecarEnsure;
using Xunit;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class SidecarEnsureManagedWslPackageTests : IDisposable
{
    private readonly string root;

    public SidecarEnsureManagedWslPackageTests()
    {
        root = Path.Combine(Path.GetTempPath(), "OpenCodeAvalonia", "sidecar-ensure-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
    }

    [Fact]
    public async Task ManagedWslPackageOnlyEmitsProvisionerReadableArchiveAndManifest()
    {
        var source = Path.Combine(root, "source", "opencode");
        Directory.CreateDirectory(Path.GetDirectoryName(source)!);
        var sourceBytes = "#!/bin/sh\nprintf '1.15.10-avalonia.dev\\n'\n"u8.ToArray();
        File.WriteAllBytes(source, sourceBytes);

        var output = Path.Combine(root, "app output");
        var exitCode = await Program.Main(
            [
                "--target-dir",
                output,
                "--repo-root",
                ResolveRepoRoot(),
                "--managed-wsl-package-only",
                "--managed-wsl-package-source",
                source,
            ]).ConfigureAwait(false);

        Assert.Equal(0, exitCode);
        var assetRoot = Path.Combine(output, "opencode-runtime", "linux-x64");
        var archivePath = Path.Combine(assetRoot, "opencode-linux-x64-baseline.tar.gz");
        var manifestPath = Path.Combine(assetRoot, "opencode-wsl-sidecar.manifest.json");
        Assert.True(File.Exists(archivePath), archivePath);
        Assert.True(File.Exists(manifestPath), manifestPath);

        using (var document = JsonDocument.Parse(File.ReadAllText(manifestPath)))
        {
            var rootElement = document.RootElement;
            Assert.Equal(1, rootElement.GetProperty("schemaVersion").GetInt32());
            var identity = rootElement.GetProperty("identity");
            Assert.Equal(OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion, identity.GetProperty("version").GetString());
            Assert.Equal("linux-x64", identity.GetProperty("runtimeIdentifier").GetString());
            Assert.Equal("Simoyd/opencode", identity.GetProperty("releaseRepository").GetString());
            Assert.Equal(OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit, identity.GetProperty("expectedForkSourceCommit").GetString());
            Assert.Equal("opencode-linux-x64-baseline.tar.gz", rootElement.GetProperty("archive").GetProperty("fileName").GetString());
            Assert.Equal("opencode", rootElement.GetProperty("executable").GetProperty("path").GetString());
            Assert.Equal(Convert.ToHexString(SHA256.HashData(sourceBytes)), rootElement.GetProperty("executable").GetProperty("sha256").GetString());
        }

        OpenCodeManagedWslSidecarProvisioner.ValidatePackageAsset(
            manifestPath,
            archivePath,
            OpenCodeRuntimeSidecarResolver.ManagedWslPackageAsset);
        AssertArchiveContainsOnlyExecutable(archivePath, sourceBytes);
    }

    [Fact]
    public async Task ManagedWslPackageOnlyFailsClearlyWhenSourceIsMissing()
    {
        var error = new StringWriter();
        var originalError = Console.Error;
        try
        {
            Console.SetError(error);
            var exitCode = await Program.Main(
                [
                    "--target-dir",
                    Path.Combine(root, "app"),
                    "--repo-root",
                    ResolveRepoRoot(),
                    "--managed-wsl-package-only",
                    "--managed-wsl-package-source",
                    Path.Combine(root, "missing", "opencode"),
                ]).ConfigureAwait(false);

            Assert.Equal(1, exitCode);
        }
        finally
        {
            Console.SetError(originalError);
        }

        var message = error.ToString();
        Assert.Contains("Managed WSL linux-x64 sidecar source was not found", message, StringComparison.Ordinal);
        Assert.Contains("--managed-wsl-package-source", message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ManagedWslPackageOnlyRejectsArchiveSourceClearly()
    {
        var sourceArchive = Path.Combine(root, "source", "opencode-linux-x64-baseline.tar.gz");
        Directory.CreateDirectory(Path.GetDirectoryName(sourceArchive)!);
        WriteArchiveWithExecutable(sourceArchive, "#!/bin/sh\nprintf '1.15.10-avalonia.dev\\n'\n"u8.ToArray());

        var output = Path.Combine(root, "app");
        var error = new StringWriter();
        var originalError = Console.Error;
        try
        {
            Console.SetError(error);
            var exitCode = await Program.Main(
                [
                    "--target-dir",
                    output,
                    "--repo-root",
                    ResolveRepoRoot(),
                    "--managed-wsl-package-only",
                    "--managed-wsl-package-source",
                    sourceArchive,
                ]).ConfigureAwait(false);

            Assert.Equal(1, exitCode);
        }
        finally
        {
            Console.SetError(originalError);
        }

        var message = error.ToString();
        Assert.Contains("archive package sources are not accepted", message, StringComparison.Ordinal);
        Assert.Contains("raw repo-selected Linux opencode executable", message, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(output, "opencode-runtime", "linux-x64", "opencode-wsl-sidecar.manifest.json")));
    }

    [Fact]
    public void SampleHostProjectsWireManagedWslPackagingForBuildAndPublish()
    {
        foreach (var relativePath in new[]
                 {
                     Path.Combine("samples", "OpenCodeAvalonia.DebugHost", "OpenCodeAvalonia.DebugHost.csproj"),
                     Path.Combine("samples", "OpenCodeAvalonia.ZellijSampleHost", "OpenCodeAvalonia.ZellijSampleHost.csproj"),
                 })
        {
            var project = File.ReadAllText(Path.Combine(ResolveRepoRoot(), relativePath));
            Assert.Contains("OpenCodeAvaloniaPackageManagedWslSidecar", project, StringComparison.Ordinal);
            Assert.Contains("'$(RuntimeIdentifier)' == 'win-x64'", project, StringComparison.Ordinal);
            Assert.Contains("PackageOpenCodeManagedWslSidecar", project, StringComparison.Ordinal);
            Assert.Contains("PackagePublishedOpenCodeManagedWslSidecar", project, StringComparison.Ordinal);
            Assert.Contains("--managed-wsl-package-only", project, StringComparison.Ordinal);
            Assert.Contains("$(PublishDir).", project, StringComparison.Ordinal);
            Assert.Contains("$(TargetDir).", project, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void WindowsLaunchersExplicitlyRequestManagedWslPackageAsset()
    {
        foreach (var relativePath in new[] { "run-windows.cmd", "debug-windows.cmd" })
        {
            var script = File.ReadAllText(Path.Combine(ResolveRepoRoot(), relativePath));
            Assert.Contains("OpenCodeAvaloniaPackageManagedWslSidecar=true", script, StringComparison.Ordinal);
            Assert.Contains("managed WSL package asset", script, StringComparison.OrdinalIgnoreCase);
        }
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

    private static void AssertArchiveContainsOnlyExecutable(string archivePath, byte[] expectedBytes)
    {
        using var file = File.OpenRead(archivePath);
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        using var reader = new TarReader(gzip, leaveOpen: false);
        var entry = Assert.IsType<PaxTarEntry>(reader.GetNextEntry(copyData: true));
        Assert.Equal("opencode", entry.Name);
        Assert.NotNull(entry.DataStream);
        using var memory = new MemoryStream();
        entry.DataStream!.CopyTo(memory);
        Assert.Equal(expectedBytes, memory.ToArray());
        Assert.Null(reader.GetNextEntry(copyData: false));
    }

    private static void WriteArchiveWithExecutable(string archivePath, byte[] executableBytes)
    {
        using var output = File.Create(archivePath);
        using var gzip = new GZipStream(output, CompressionLevel.SmallestSize);
        using var writer = new TarWriter(gzip, leaveOpen: false);
        using var input = new MemoryStream(executableBytes);
        writer.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, "opencode")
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

    private static string ResolveRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "OpenCodeAvalonia.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Unable to resolve repository root for sidecar ensure tests.");
    }
}
