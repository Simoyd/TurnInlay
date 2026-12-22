using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using TurnInlay.SidecarEnsure;
using Xunit;
using SidecarWslDistroInfo = TurnInlay.SidecarEnsure.WslDistroInfo;

namespace TurnInlay.Runtime.Tests;

public sealed class SidecarEnsureManagedWslPackageTests : IDisposable
{
    private static readonly UnixFileMode RealGitGlobalHeaderMode =
        UnixFileMode.UserRead | UnixFileMode.UserWrite |
        UnixFileMode.GroupRead | UnixFileMode.GroupWrite |
        UnixFileMode.OtherRead | UnixFileMode.OtherWrite;
    private static readonly DateTimeOffset RealGitGlobalHeaderModificationTime =
        DateTimeOffset.FromUnixTimeSeconds(1_749_739_995);
    private readonly string root;

    public SidecarEnsureManagedWslPackageTests()
    {
        root = Path.Combine(Path.GetTempPath(), "TurnInlay", "sidecar-ensure-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
    }

    [Fact]
    public void AppLocalCandidateRequiresMatchingDetachedAuthorityBeforeWarmReuse()
    {
        var output = Path.Combine(root, "authority-output");
        var executable = Path.Combine(output, "runtimes", "linux-x64", "native", "opencode");
        Directory.CreateDirectory(Path.GetDirectoryName(executable)!);
        File.WriteAllText(executable, "forged candidate");

        Assert.False(Program.IsTrustedAuthorityCurrent(
            output,
            "linux-x64",
            "1.19.5-turninlay.dev",
            TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit,
            executable));

        var executableSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(executable)));
        File.WriteAllText(
            Path.Combine(output, "turninlay-dev-sidecar.linux-x64.authority.json"),
            JsonSerializer.Serialize(new
            {
                schemaVersion = 1,
                devVersion = "1.19.5-turninlay.dev",
                runtimeIdentifier = "linux-x64",
                sourceCommit = TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit,
                executableSha256,
            }));

        Assert.True(Program.IsTrustedAuthorityCurrent(
            output,
            "linux-x64",
            "1.19.5-turninlay.dev",
            TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit,
            executable));

        File.WriteAllText(executable, "mutated candidate");
        Assert.False(Program.IsTrustedAuthorityCurrent(
            output,
            "linux-x64",
            "1.19.5-turninlay.dev",
            TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit,
            executable));

        var source = File.ReadAllText(Path.Combine(ResolveRepoRoot(), "tools", "TurnInlay.SidecarEnsure", "Program.cs"));
        Assert.Contains("IsAppLocalStampCurrent(appLocalStampPath, appLocalExecutable, cheapIdentity)\n                    && IsTrustedAuthorityCurrent", source, StringComparison.Ordinal);
        Assert.Contains("IsAppLocalStampCurrent(appLocalStampPath, appLocalExecutable, identity)\n            && IsTrustedAuthorityCurrent", source, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ManagedWslPackageOnlyEmitsProvisionerReadableArchiveAndManifest()
    {
        var source = Path.Combine(root, "source", "opencode");
        Directory.CreateDirectory(Path.GetDirectoryName(source)!);
        var sourceBytes = "#!/bin/sh\nprintf '1.19.5-turninlay.dev\\n'\n"u8.ToArray();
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
        var assetRoot = Path.Combine(output, "runtimes", "linux-x64", "native");
        var archivePath = Path.Combine(assetRoot, "opencode-linux-x64-baseline.tar.gz");
        var manifestPath = Path.Combine(assetRoot, "turninlay-wsl-sidecar.manifest.json");
        Assert.True(File.Exists(archivePath), archivePath);
        Assert.True(File.Exists(manifestPath), manifestPath);

        using (var document = JsonDocument.Parse(File.ReadAllText(manifestPath)))
        {
            var rootElement = document.RootElement;
            Assert.Equal(2, rootElement.GetProperty("schemaVersion").GetInt32());
            var identity = rootElement.GetProperty("identity");
            Assert.Equal(TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion, identity.GetProperty("version").GetString());
            Assert.Equal("linux-x64", identity.GetProperty("runtimeIdentifier").GetString());
            Assert.Equal(TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit, identity.GetProperty("expectedForkSourceCommit").GetString());
            Assert.Equal(
                ["version", "runtimeIdentifier", "expectedForkSourceCommit"],
                identity.EnumerateObject().Select(static property => property.Name).ToArray());
            Assert.Equal("opencode-linux-x64-baseline.tar.gz", rootElement.GetProperty("archive").GetProperty("fileName").GetString());
            Assert.Equal("opencode", rootElement.GetProperty("executable").GetProperty("path").GetString());
            Assert.Equal(Convert.ToHexString(SHA256.HashData(sourceBytes)), rootElement.GetProperty("executable").GetProperty("sha256").GetString());
            var provenance = rootElement.GetProperty("buildProvenance");
            Assert.Equal("explicit-prebuilt", provenance.GetProperty("kind").GetString());
            Assert.Equal(["kind"], provenance.EnumerateObject().Select(static property => property.Name).ToArray());
        }

        TurnInlayManagedWslSidecarProvisioner.ValidatePackageAsset(
            manifestPath,
            archivePath,
            TurnInlayRuntimeSidecarResolver.ManagedWslPackageAsset);
        AssertArchiveContainsOnlyExecutable(archivePath, sourceBytes);
    }

    [Fact]
    public async Task ManagedWslPackageOnlyRejectsLinkedSourceWithoutPublishingAuthority()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        var sourceDirectory = Path.Combine(root, "linked-source");
        Directory.CreateDirectory(sourceDirectory);
        var target = Path.Combine(sourceDirectory, "target");
        var source = Path.Combine(sourceDirectory, "opencode");
        File.WriteAllText(target, "#!/bin/sh\nprintf '1.19.5-turninlay.dev\\n'\n", Encoding.UTF8);
        File.CreateSymbolicLink(source, target);

        var output = Path.Combine(root, "linked-output");
        var error = new StringWriter();
        var originalError = Console.Error;
        try
        {
            Console.SetError(error);
            var exitCode = await Program.Main(
            [
                "--target-dir", output,
                "--repo-root", ResolveRepoRoot(),
                "--managed-wsl-package-only",
                "--managed-wsl-package-source", source,
            ]).ConfigureAwait(false);

            Assert.Equal(1, exitCode);
        }
        finally
        {
            Console.SetError(originalError);
        }

        Assert.Contains("package-creation-failure", error.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(Path.Combine(output, "turninlay-dev-sidecar.linux-x64.authority.json")));
        Assert.False(File.Exists(Path.Combine(output, "runtimes", "linux-x64", "native", "turninlay-wsl-sidecar.manifest.json")));
    }

    [Fact]
    public async Task ManagedWslPackageOnlySkipsCurrentAppOutputPackage()
    {
        var source = Path.Combine(root, "source", "opencode");
        Directory.CreateDirectory(Path.GetDirectoryName(source)!);
        var sourceBytes = "#!/bin/sh\nprintf '1.19.5-turninlay.dev\\n'\n"u8.ToArray();
        File.WriteAllBytes(source, sourceBytes);

        var output = Path.Combine(root, "app");
        var arguments = new[]
        {
            "--target-dir",
            output,
            "--repo-root",
            ResolveRepoRoot(),
            "--managed-wsl-package-only",
            "--managed-wsl-package-source",
            source,
        };
        Assert.Equal(0, await Program.Main(arguments).ConfigureAwait(false));

        var assetRoot = Path.Combine(output, "runtimes", "linux-x64", "native");
        var archivePath = Path.Combine(assetRoot, "opencode-linux-x64-baseline.tar.gz");
        var oldArchiveWriteTime = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(archivePath, oldArchiveWriteTime);

        Assert.Equal(0, await Program.Main(arguments).ConfigureAwait(false));

        Assert.Equal(oldArchiveWriteTime, File.GetLastWriteTimeUtc(archivePath));
        AssertArchiveContainsOnlyExecutable(archivePath, sourceBytes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ManagedWslWarmPackageRejectsLinkedSourceWithoutRepublishingAuthority(bool linkAncestor)
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        var sourceDirectory = Path.Combine(root, $"warm-linked-{linkAncestor}", "source");
        Directory.CreateDirectory(sourceDirectory);
        var source = Path.Combine(sourceDirectory, "opencode");
        File.WriteAllText(source, "#!/bin/sh\nprintf '1.19.5-turninlay.dev\\n'\n", Encoding.UTF8);
        var output = Path.Combine(root, $"warm-linked-{linkAncestor}", "app");
        var arguments = new[]
        {
            "--target-dir", output,
            "--repo-root", ResolveRepoRoot(),
            "--managed-wsl-package-only",
            "--managed-wsl-package-source", source,
        };
        Assert.Equal(0, await Program.Main(arguments).ConfigureAwait(false));

        var authorityPath = Path.Combine(output, "turninlay-dev-sidecar.linux-x64.authority.json");
        File.Delete(authorityPath);
        if (linkAncestor)
        {
            var targetDirectory = sourceDirectory + "-target";
            Directory.Move(sourceDirectory, targetDirectory);
            Directory.CreateSymbolicLink(sourceDirectory, targetDirectory);
        }
        else
        {
            var target = source + "-target";
            File.Move(source, target);
            File.CreateSymbolicLink(source, target);
        }

        var error = new StringWriter();
        var originalError = Console.Error;
        try
        {
            Console.SetError(error);
            Assert.Equal(1, await Program.Main(arguments).ConfigureAwait(false));
        }
        finally
        {
            Console.SetError(originalError);
        }

        Assert.Contains("package-creation-failure", error.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(authorityPath));
    }

    [Fact]
    public async Task ManagedWslPackageOnlyRepackagesWhenSourceExecutableHashChanges()
    {
        var source = Path.Combine(root, "source", "opencode");
        Directory.CreateDirectory(Path.GetDirectoryName(source)!);
        File.WriteAllText(source, "#!/bin/sh\nprintf '1.19.5-turninlay.dev\\n'\n", Encoding.UTF8);

        var output = Path.Combine(root, "app");
        var arguments = new[]
        {
            "--target-dir",
            output,
            "--repo-root",
            ResolveRepoRoot(),
            "--managed-wsl-package-only",
            "--managed-wsl-package-source",
            source,
        };
        Assert.Equal(0, await Program.Main(arguments).ConfigureAwait(false));

        var assetRoot = Path.Combine(output, "runtimes", "linux-x64", "native");
        var archivePath = Path.Combine(assetRoot, "opencode-linux-x64-baseline.tar.gz");
        var manifestPath = Path.Combine(assetRoot, "turninlay-wsl-sidecar.manifest.json");
        var oldArchiveWriteTime = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(archivePath, oldArchiveWriteTime);
        var changedBytes = "#!/bin/sh\nprintf '1.19.5-turninlay.dev changed\\n'\n"u8.ToArray();
        File.WriteAllBytes(source, changedBytes);

        Assert.Equal(0, await Program.Main(arguments).ConfigureAwait(false));

        Assert.NotEqual(oldArchiveWriteTime, File.GetLastWriteTimeUtc(archivePath));
        Assert.Equal(Convert.ToHexString(SHA256.HashData(changedBytes)), ReadManifestExecutableSha256(manifestPath));
        AssertArchiveContainsOnlyExecutable(archivePath, changedBytes);
    }

    [Fact]
    public async Task ManagedWslPackageOnlyRepackagesWhenArchiveHashIsStale()
    {
        var source = Path.Combine(root, "source", "opencode");
        Directory.CreateDirectory(Path.GetDirectoryName(source)!);
        var sourceBytes = "#!/bin/sh\nprintf '1.19.5-turninlay.dev\\n'\n"u8.ToArray();
        File.WriteAllBytes(source, sourceBytes);

        var output = Path.Combine(root, "app");
        var arguments = new[]
        {
            "--target-dir",
            output,
            "--repo-root",
            ResolveRepoRoot(),
            "--managed-wsl-package-only",
            "--managed-wsl-package-source",
            source,
        };
        Assert.Equal(0, await Program.Main(arguments).ConfigureAwait(false));

        var assetRoot = Path.Combine(output, "runtimes", "linux-x64", "native");
        var archivePath = Path.Combine(assetRoot, "opencode-linux-x64-baseline.tar.gz");
        File.WriteAllText(archivePath, "not a valid archive", Encoding.UTF8);

        Assert.Equal(0, await Program.Main(arguments).ConfigureAwait(false));

        TurnInlayManagedWslSidecarProvisioner.ValidatePackageAsset(
            Path.Combine(assetRoot, "turninlay-wsl-sidecar.manifest.json"),
            archivePath,
            TurnInlayRuntimeSidecarResolver.ManagedWslPackageAsset);
        AssertArchiveContainsOnlyExecutable(archivePath, sourceBytes);
    }

    [Fact]
    public async Task ManagedWslPackageOnlyRepackagesWhenManifestIdentityIsWrong()
    {
        var source = Path.Combine(root, "source", "opencode");
        Directory.CreateDirectory(Path.GetDirectoryName(source)!);
        var sourceBytes = "#!/bin/sh\nprintf '1.19.5-turninlay.dev\\n'\n"u8.ToArray();
        File.WriteAllBytes(source, sourceBytes);

        var output = Path.Combine(root, "app");
        var arguments = new[]
        {
            "--target-dir",
            output,
            "--repo-root",
            ResolveRepoRoot(),
            "--managed-wsl-package-only",
            "--managed-wsl-package-source",
            source,
        };
        Assert.Equal(0, await Program.Main(arguments).ConfigureAwait(false));

        var assetRoot = Path.Combine(output, "runtimes", "linux-x64", "native");
        var archivePath = Path.Combine(assetRoot, "opencode-linux-x64-baseline.tar.gz");
        var manifestPath = Path.Combine(assetRoot, "turninlay-wsl-sidecar.manifest.json");
        var oldArchiveWriteTime = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(archivePath, oldArchiveWriteTime);
        File.WriteAllText(
            manifestPath,
            File.ReadAllText(manifestPath).Replace(
                TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit,
                "wrong-fork-source-commit",
                StringComparison.Ordinal),
            Encoding.UTF8);

        Assert.Equal(0, await Program.Main(arguments).ConfigureAwait(false));

        Assert.NotEqual(oldArchiveWriteTime, File.GetLastWriteTimeUtc(archivePath));
        Assert.Equal(TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit, ReadManifestIdentityProperty(manifestPath, "expectedForkSourceCommit"));
        AssertArchiveContainsOnlyExecutable(archivePath, sourceBytes);
    }

    [Theory]
    [InlineData("legacy")]
    [InlineData("missing")]
    [InlineData("mismatched")]
    public async Task ManagedWslPackageOnlyRepackagesIdenticalExecutableWhenProvenanceIsStale(string mutation)
    {
        var source = Path.Combine(root, "source", "opencode");
        Directory.CreateDirectory(Path.GetDirectoryName(source)!);
        File.WriteAllText(source, "#!/bin/sh\nprintf '1.19.5-turninlay.dev\\n'\n", Encoding.UTF8);
        var output = Path.Combine(root, "app");
        var arguments = new[]
        {
            "--target-dir", output, "--repo-root", ResolveRepoRoot(), "--managed-wsl-package-only", "--managed-wsl-package-source", source,
        };
        Assert.Equal(0, await Program.Main(arguments).ConfigureAwait(false));

        var assetRoot = Path.Combine(output, "runtimes", "linux-x64", "native");
        var archivePath = Path.Combine(assetRoot, "opencode-linux-x64-baseline.tar.gz");
        var manifestPath = Path.Combine(assetRoot, "turninlay-wsl-sidecar.manifest.json");
        var manifest = JsonNode.Parse(File.ReadAllText(manifestPath))!.AsObject();
        if (mutation == "legacy")
        {
            manifest["schemaVersion"] = 1;
        }
        else if (mutation == "missing")
        {
            manifest.Remove("buildProvenance");
        }
        else
        {
            manifest["buildProvenance"] = new JsonObject { ["kind"] = "normalized-selected-source" };
        }

        File.WriteAllText(manifestPath, manifest.ToJsonString(), Encoding.UTF8);
        var oldArchiveWriteTime = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(archivePath, oldArchiveWriteTime);

        Assert.Equal(0, await Program.Main(arguments).ConfigureAwait(false));

        Assert.NotEqual(oldArchiveWriteTime, File.GetLastWriteTimeUtc(archivePath));
        using var repaired = JsonDocument.Parse(File.ReadAllText(manifestPath));
        Assert.Equal(2, repaired.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("explicit-prebuilt", repaired.RootElement.GetProperty("buildProvenance").GetProperty("kind").GetString());
    }

    [Fact]
    public async Task ManagedWslPackageOnlyForceBypassesCurrentAppOutputPackage()
    {
        var source = Path.Combine(root, "source", "opencode");
        Directory.CreateDirectory(Path.GetDirectoryName(source)!);
        var sourceBytes = "#!/bin/sh\nprintf '1.19.5-turninlay.dev\\n'\n"u8.ToArray();
        File.WriteAllBytes(source, sourceBytes);

        var output = Path.Combine(root, "app");
        var arguments = new[]
        {
            "--target-dir",
            output,
            "--repo-root",
            ResolveRepoRoot(),
            "--managed-wsl-package-only",
            "--managed-wsl-package-source",
            source,
        };
        Assert.Equal(0, await Program.Main(arguments).ConfigureAwait(false));

        var archivePath = Path.Combine(output, "runtimes", "linux-x64", "native", "opencode-linux-x64-baseline.tar.gz");
        var oldArchiveWriteTime = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(archivePath, oldArchiveWriteTime);

        Assert.Equal(0, await Program.Main(arguments.Concat(["--force"]).ToArray()).ConfigureAwait(false));

        Assert.NotEqual(oldArchiveWriteTime, File.GetLastWriteTimeUtc(archivePath));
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
        WriteArchiveWithExecutable(sourceArchive, "#!/bin/sh\nprintf '1.19.5-turninlay.dev\\n'\n"u8.ToArray());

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
        Assert.False(File.Exists(Path.Combine(output, "runtimes", "linux-x64", "native", "turninlay-wsl-sidecar.manifest.json")));
    }

    [Fact]
    public void WindowsBunInstallStateCleanupDeletesNodeModulesWithoutDeletingSourceWorkspace()
    {
        var buildRoot = Path.Combine(root, "windows-bun", "source");
        var packageRoot = Path.Combine(buildRoot, "packages", "cli");
        var nestedSourceRoot = Path.Combine(packageRoot, "src");
        Directory.CreateDirectory(nestedSourceRoot);
        File.WriteAllText(Path.Combine(buildRoot, "package.json"), "{}", Encoding.UTF8);
        File.WriteAllText(Path.Combine(packageRoot, "package.json"), "{}", Encoding.UTF8);
        File.WriteAllText(Path.Combine(nestedSourceRoot, "index.ts"), "export {};", Encoding.UTF8);

        var rootClientEntry = Path.Combine(buildRoot, "node_modules", ".bun", "vite", "node_modules", "vite", "dist", "client", "client.mjs");
        var packageClientEntry = Path.Combine(packageRoot, "node_modules", ".bun", "vite", "node_modules", "vite", "dist", "client", "client.mjs");
        Directory.CreateDirectory(Path.GetDirectoryName(rootClientEntry)!);
        Directory.CreateDirectory(Path.GetDirectoryName(packageClientEntry)!);
        File.WriteAllText(rootClientEntry, "root", Encoding.UTF8);
        File.WriteAllText(packageClientEntry, "package", Encoding.UTF8);

        Program.ClearWindowsBunInstallState(buildRoot);

        Assert.False(Directory.Exists(Path.Combine(buildRoot, "node_modules")));
        Assert.False(Directory.Exists(Path.Combine(packageRoot, "node_modules")));
        Assert.True(File.Exists(Path.Combine(buildRoot, "package.json")));
        Assert.True(File.Exists(Path.Combine(packageRoot, "package.json")));
        Assert.True(File.Exists(Path.Combine(nestedSourceRoot, "index.ts")));
    }

    [Fact]
    public async Task ManagedWslPackageOnlyAutoBuildsColdDefaultCacheAndEmitsPackage()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        var output = Path.Combine(root, "app output");
        var fakeRunner = new RecordingSidecarEnsureProcessRunner(repo);
        InstallProgramTestHooks(fakeRunner);
        try
        {
            var exitCode = await Program.Main(
                [
                    "--target-dir",
                    output,
                    "--repo-root",
                    repo.Root,
                    "--managed-wsl-package-only",
                    "--managed-wsl-build-distro",
                    "Ubuntu",
                ]).ConfigureAwait(false);

            Assert.Equal(0, exitCode);
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.Equal(1, fakeRunner.BuildCopyCount);
        Assert.Equal(RealGitGlobalHeaderMode, fakeRunner.PreparedGlobalHeaderMode);
        Assert.Equal(RealGitGlobalHeaderModificationTime, fakeRunner.PreparedGlobalHeaderModificationTime);
        Assert.Equal("source-user", fakeRunner.PreparedGlobalHeaderUserName);
        Assert.Equal("source-group", fakeRunner.PreparedGlobalHeaderGroupName);
        var archiveRequest = Assert.Single(fakeRunner.Requests.Where(IsGitArchiveCommand));
        Assert.Equal(TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit, archiveRequest.Arguments[^1]);
        Assert.All(fakeRunner.WslRequests, request =>
        {
            Assert.Equal(repo.WslPath, request.FilePath);
            Assert.NotNull(request.Timeout);
            AssertWslHostEnvironment(request);
        });

        var scripts = fakeRunner.WslRequests.SelectMany(static request => ExtractShellScripts(request.Arguments)).ToArray();
        var shellInvocations = fakeRunner.WslRequests.SelectMany(static request => ExtractShellInvocations(request.Arguments)).ToArray();
        var wslArguments = fakeRunner.WslRequests.SelectMany(static request => request.Arguments).ToArray();
        Assert.All(
            shellInvocations.Where(static invocation => invocation.Script.Contains("pipefail", StringComparison.Ordinal)),
            static invocation => Assert.Equal("/bin/bash", invocation.Shell));
        Assert.Contains(scripts, script => script.Contains("/etc/os-release", StringComparison.Ordinal));
        Assert.Contains(scripts, script => script.Contains("$HOME/.cache", StringComparison.Ordinal));
        Assert.Contains(wslArguments, argument => argument.Contains("/turninlay/dev-builds/", StringComparison.Ordinal));
        Assert.DoesNotContain(wslArguments, argument => argument.Contains("/turn-inlay/", StringComparison.Ordinal));
        Assert.Contains(scripts, script => script.Contains("tar --no-same-owner --no-same-permissions -xf", StringComparison.Ordinal));
        var prepareScript = Assert.Single(scripts.Where(static script => script.Contains("tar --no-same-owner --no-same-permissions -xf \"$archive_copy\" -C \"$source.tmp\"", StringComparison.Ordinal)));
        Assert.Contains("os.O_NOFOLLOW", prepareScript, StringComparison.Ordinal);
        Assert.Contains("os.O_NONBLOCK", prepareScript, StringComparison.Ordinal);
        Assert.Contains("os.fstat(source_fd)", prepareScript, StringComparison.Ordinal);
        Assert.Contains("stat.S_ISREG", prepareScript, StringComparison.Ordinal);
        Assert.Contains("digest.hexdigest().lower() != expected_hash.lower()", prepareScript, StringComparison.Ordinal);
        Assert.Contains("materialize_archive_symlinks()", prepareScript, StringComparison.Ordinal);
        Assert.Contains("readlink -- \"$link\"", prepareScript, StringComparison.Ordinal);
        Assert.Contains("realpath -m", prepareScript, StringComparison.Ordinal);
        Assert.Contains("[ -f \"$resolved\" ] || [ -d \"$resolved\" ]", prepareScript, StringComparison.Ordinal);
        Assert.Contains("cp -a -- \"$resolved\" \"$tmp\"", prepareScript, StringComparison.Ordinal);
        Assert.Contains("done < \"$list\"", prepareScript, StringComparison.Ordinal);
        Assert.DoesNotContain("< <(", prepareScript, StringComparison.Ordinal);
        Assert.True(
            prepareScript.IndexOf("tar --no-same-owner --no-same-permissions -xf \"$archive_copy\" -C \"$source.tmp\"", StringComparison.Ordinal) < prepareScript.IndexOf("materialize_archive_symlinks \"$source.tmp\"", StringComparison.Ordinal),
            prepareScript);
        Assert.True(
            prepareScript.IndexOf("materialize_archive_symlinks \"$source.tmp\"", StringComparison.Ordinal) < prepareScript.IndexOf("Tracked source archive contains symlinks", StringComparison.Ordinal),
            prepareScript);
        AssertScriptOrder(prepareScript, "mv -- \"$source\" \"$source.old\"", "mv -- \"$source.tmp\" \"$source\"");
        Assert.Contains("mv -- \"$source.old\" \"$source\" || fail 'Managed WSL source promotion failed and rollback could not restore the prior source.'", prepareScript, StringComparison.Ordinal);
        AssertScriptOrder(prepareScript, "mv -- \"$source.old\" \"$source\" || fail", "the prior source was restored when present");
        Assert.Contains(scripts, script => script.Contains("install -m 755", StringComparison.Ordinal));
        Assert.Contains(scripts, script => script.Contains("check_no_symlink_prefix()", StringComparison.Ordinal) && script.Contains("source.tmp", StringComparison.Ordinal));
        Assert.Contains(scripts, script => script.Contains("check_no_symlink_prefix()", StringComparison.Ordinal) && script.Contains("dest.tmp", StringComparison.Ordinal));
        Assert.DoesNotContain(scripts, script => script.Contains("sudo", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(scripts, script => script.Contains(".bashrc", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(scripts, script => script.Contains(".profile", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(scripts, script => script.Contains("wsl --shutdown", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(scripts, script => script.Contains("wsl --terminate", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(scripts, script => script.Contains("pkill", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(scripts, script => script.Contains("rm -rf -- /", StringComparison.Ordinal));
        Assert.Equal(1, fakeRunner.PrepareVerificationCount);
        Assert.Contains("github:anomalyco/ghostty-web#20bd361", Encoding.UTF8.GetString(fakeRunner.PreparedSourceFiles["bun.lock"]), StringComparison.Ordinal);
        Assert.Contains("github:anomalyco/ghostty-web#20bd361", Encoding.UTF8.GetString(fakeRunner.PreparedSourceFiles["packages/cli/package.json"]), StringComparison.Ordinal);
        Assert.DoesNotContain("#main", Encoding.UTF8.GetString(fakeRunner.PreparedSourceFiles["bun.lock"]), StringComparison.Ordinal);
        Assert.DoesNotContain("#main", Encoding.UTF8.GetString(fakeRunner.PreparedSourceFiles["packages/cli/package.json"]), StringComparison.Ordinal);
        Assert.Contains("#main", File.ReadAllText(Path.Combine(repo.UpstreamRoot, "bun.lock")), StringComparison.Ordinal);
        Assert.Contains("#main", File.ReadAllText(Path.Combine(repo.UpstreamRoot, "packages", "cli", "package.json")), StringComparison.Ordinal);

        var assetRoot = Path.Combine(output, "runtimes", "linux-x64", "native");
        var archivePath = Path.Combine(assetRoot, "opencode-linux-x64-baseline.tar.gz");
        var manifestPath = Path.Combine(assetRoot, "turninlay-wsl-sidecar.manifest.json");
        Assert.True(File.Exists(archivePath), archivePath);
        Assert.True(File.Exists(manifestPath), manifestPath);
        TurnInlayManagedWslSidecarProvisioner.ValidatePackageAsset(
            manifestPath,
            archivePath,
            TurnInlayRuntimeSidecarResolver.ManagedWslPackageAsset);

        var cacheStamp = Path.Combine(repo.Root, "artifacts", "turninlay-sidecars", "dev", TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion, "linux-x64", "turninlay-dev-sidecar.stamp.json");
        using var document = JsonDocument.Parse(File.ReadAllText(cacheStamp));
        Assert.Equal("linux-x64", document.RootElement.GetProperty("identity").GetProperty("runtimeIdentifier").GetString());
        Assert.Equal(TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit, document.RootElement.GetProperty("identity").GetProperty("parentGitlink").GetString());
        Assert.Equal("Ubuntu", document.RootElement.GetProperty("tools").GetProperty("wslDistro").GetString());
        using var packageManifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
        var packagedProvenance = packageManifest.RootElement.GetProperty("buildProvenance");
        Assert.Equal("normalized-selected-source", packagedProvenance.GetProperty("kind").GetString());
        Assert.Equal(document.RootElement.GetProperty("identityHash").GetString(), packagedProvenance.GetProperty("sidecarIdentityHash").GetString());
        Assert.True(JsonElement.DeepEquals(
            document.RootElement.GetProperty("identity").GetProperty("normalization"),
            packagedProvenance.GetProperty("normalization")));
    }

    [Fact]
    public async Task ManagedWslPackageOnlyRejectsInvalidTrackedArchivesBeforeAnyBunProcess()
    {
        foreach (var variant in new[]
                 {
                     TrackedArchiveVariant.SourceDrift,
                     TrackedArchiveVariant.DuplicateProofEntry,
                     TrackedArchiveVariant.MissingProofEntry,
                     TrackedArchiveVariant.NonRegularProofEntry,
                 })
        {
            using var repo = FakeSidecarEnsureRepo.Create(root, variant.ToString());
            var selectedBefore = SnapshotSelectedSource(repo);
            var runner = new RecordingSidecarEnsureProcessRunner(repo) { ArchiveVariant = variant };
            InstallProgramTestHooks(runner);
            try
            {
                var exitCode = await Program.Main(
                    ["--target-dir", Path.Combine(root, "invalid", variant.ToString()), "--repo-root", repo.Root, "--managed-wsl-package-only"]).ConfigureAwait(false);
                Assert.Equal(1, exitCode);
            }
            finally
            {
                ResetProgramTestHooks();
            }

            Assert.Equal(0, runner.BunProbeCount);
            Assert.Equal(0, runner.InstallCommandCount);
            Assert.Equal(0, runner.BuildCommandCount);
            Assert.Equal(selectedBefore, SnapshotSelectedSource(repo));
        }
    }

    [Fact]
    public async Task ManagedWslArchiveRewriteRejectsUnrelatedPayloadReplacementBeforeAnyBunProcess()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root, "unrelated-replacement");
        var runner = new RecordingSidecarEnsureProcessRunner(repo);
        InstallProgramTestHooks(runner);
        Program.BeforeNormalizedArchiveValidationForTesting = ReplaceUnrelatedArchivePayload;
        try
        {
            Assert.Equal(1, await Program.Main(
                ["--target-dir", Path.Combine(root, "replacement-app"), "--repo-root", repo.Root, "--managed-wsl-package-only"]));
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.Equal(0, runner.BunProbeCount);
        Assert.Equal(0, runner.InstallCommandCount);
        Assert.Equal(0, runner.BuildCommandCount);
    }

    [Fact]
    public async Task ManagedWslArchiveHandoffRejectsReplacementAfterValidationBeforeAnyBunProcess()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root, "post-validation-replacement");
        var runner = new RecordingSidecarEnsureProcessRunner(repo);
        InstallProgramTestHooks(runner);
        Program.AfterNormalizedArchiveValidationForTesting = ReplaceUnrelatedArchivePayload;
        try
        {
            Assert.Equal(1, await Program.Main(
                ["--target-dir", Path.Combine(root, "post-validation-replacement-app"), "--repo-root", repo.Root, "--managed-wsl-package-only"]));
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.Equal(0, runner.PrepareVerificationCount);
        Assert.Equal(0, runner.BunProbeCount);
        Assert.Equal(0, runner.InstallCommandCount);
        Assert.Equal(0, runner.BuildCommandCount);
    }

    [Theory]
    [InlineData("/home/test/../hostile-cache", "ext2")]
    [InlineData("/home/test/\ncontrol-cache", "ext2")]
    [InlineData("/home/test/.cache", "9p")]
    [InlineData("/srv/cache", "fuseblk")]
    public async Task ManagedWslPackageOnlyRejectsUntrustedCachePathsBeforeWorkspaceMutationOrBun(string cacheHome, string fileSystemType)
    {
        using var repo = FakeSidecarEnsureRepo.Create(root, "untrusted-path-" + Guid.NewGuid().ToString("N"));
        var runner = new RecordingSidecarEnsureProcessRunner(repo) { CacheHome = cacheHome, PathFileSystemType = fileSystemType };
        InstallProgramTestHooks(runner);
        try
        {
            Assert.Equal(1, await Program.Main(
                ["--target-dir", Path.Combine(repo.Root, "app"), "--repo-root", repo.Root, "--managed-wsl-package-only"]));
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.Equal(0, runner.PrepareVerificationCount);
        Assert.Equal(0, runner.BunProbeCount);
        Assert.Equal(0, runner.InstallCommandCount);
    }

    [Fact]
    public async Task ManagedWslSensitiveFailuresAndLogsRedactPathsArgumentsOutputAndJson()
    {
        const string sentinel = "TURNINLAY_HOSTILE_PATH_SENTINEL";
        const string hashSentinel = "A0A1A2A3A4A5A6A7";
        const string credentialSentinel = "TURNINLAY_CREDENTIAL_SENTINEL";
        using var repo = FakeSidecarEnsureRepo.Create(root, "redaction");
        var runner = new RecordingSidecarEnsureProcessRunner(repo)
        {
            CacheHome = $"/home/{sentinel}/.cache",
            FailPathProofOutput = $"error: canonical path validation failed{Environment.NewLine}{sentinel} {hashSentinel} github:owner/repo#main sha256-sentinel {{\"value\":true}}{Environment.NewLine}error: token {credentialSentinel}",
        };
        var output = new StringWriter();
        var error = new StringWriter();
        var originalOutput = Console.Out;
        var originalError = Console.Error;
        InstallProgramTestHooks(runner);
        try
        {
            Console.SetOut(output);
            Console.SetError(error);
            Assert.Equal(1, await Program.Main(
                ["--target-dir", Path.Combine(repo.Root, "app"), "--repo-root", repo.Root, "--managed-wsl-package-only"]));
        }
        finally
        {
            Console.SetOut(originalOutput);
            Console.SetError(originalError);
            ResetProgramTestHooks();
        }

        var displayed = output.ToString() + error.ToString();
        Assert.DoesNotContain(sentinel, displayed, StringComparison.Ordinal);
        Assert.DoesNotContain(hashSentinel, displayed, StringComparison.Ordinal);
        Assert.DoesNotContain(credentialSentinel, displayed, StringComparison.Ordinal);
        Assert.DoesNotContain("github:owner/repo#main", displayed, StringComparison.Ordinal);
        Assert.DoesNotContain("sha256-sentinel", displayed, StringComparison.Ordinal);
        Assert.DoesNotContain("{\"value\":true}", displayed, StringComparison.Ordinal);
        Assert.Contains("stage=managed-wsl-path-validation", displayed, StringComparison.Ordinal);
        Assert.Contains("category=child-process-failure", displayed, StringComparison.Ordinal);
        Assert.Contains("exitCode=7", displayed, StringComparison.Ordinal);
        Assert.Contains("error: canonical path validation failed", displayed, StringComparison.Ordinal);
        Assert.All(runner.WslRequests.Where(static request => request.Arguments.Contains("turninlay-managed-wsl-path-proof", StringComparer.Ordinal)), static request => Assert.True(request.RedactDisplay));
    }

    [Fact]
    public void SanitizedManagedProcessFailurePrefersErrorsAndTruncatesDeterministically()
    {
        var stdout = string.Join(Environment.NewLine, Enumerable.Range(0, 300).Select(index => $"status item {index:D3}"));
        var stderr = string.Join(Environment.NewLine, Enumerable.Range(0, 300).Select(index => $"error item {index:D3} failed"));
        var result = new ProcessResult(23, stdout, stderr);

        var first = Program.CreateSanitizedProcessFailureDetail(result);
        var second = Program.CreateSanitizedProcessFailureDetail(result);

        Assert.Equal(first, second);
        Assert.StartsWith("error item 000 failed", first, StringComparison.Ordinal);
        Assert.Contains("[output truncated]", first, StringComparison.Ordinal);
        Assert.True(first.Length <= 4096);
    }

    public static TheoryData<string, string> ProhibitedDiagnosticValues => new()
    {
        { "\"C:\\Users\\private-user\\secret.txt\"", "private-user" },
        { "\"C:\\Users\\name with private-spaced-path\\secret.txt\"", "private-spaced-path" },
        { "../private-relative/file.txt", "private-relative" },
        { "github:private-owner/private-repo#private-ref", "private-owner" },
        { "https://private-host.example/repository", "private-host" },
        { "token=lowercaseprivatevalue", "lowercaseprivatevalue" },
        { "Authorization: Bearer short-private-bearer", "short-private-bearer" },
        { "Authorization: Basic abc123", "abc123" },
        { "sha256-lowercaseintegrityvalue", "lowercaseintegrityvalue" },
        { "PRIVATE_ENV=privateenvironmentvalue", "privateenvironmentvalue" },
        { "{\"name\":\"privatejsonscalar\"}", "privatejsonscalar" },
        { "response body [\"privatejsonarray\",17,true] after request failed", "privatejsonarray" },
        { "QWxhZGRpbjpPcGVuU2VzYW1lUHJpdmF0ZUJhc2U2NEJvZHk=", "UHJpdmF0" },
    };

    [Theory]
    [MemberData(nameof(ProhibitedDiagnosticValues))]
    public void SanitizedProcessFailureRedactsEachProhibitedValueClassIndependently(string unsafeValue, string sentinel)
    {
        var detail = Program.CreateSanitizedProcessFailureDetail(
            new ProcessResult(17, string.Empty, $"[ERROR] ETIMEDOUT request failed: {unsafeValue}"));

        Assert.Contains("[ERROR]", detail, StringComparison.Ordinal);
        Assert.Contains("ETIMEDOUT", detail, StringComparison.Ordinal);
        Assert.Contains("request failed", detail, StringComparison.Ordinal);
        Assert.DoesNotContain(sentinel, detail, StringComparison.OrdinalIgnoreCase);
        Assert.Contains('<', detail);
    }

    [Theory]
    [InlineData("\"private-json-string-body\"")]
    [InlineData("92847")]
    [InlineData("true")]
    [InlineData("null")]
    public void SanitizedProcessFailureRedactsValidJsonScalarBodies(string jsonBody)
    {
        var detail = Program.CreateSanitizedProcessFailureDetail(new ProcessResult(17, string.Empty, jsonBody));

        Assert.DoesNotContain(jsonBody, detail, StringComparison.Ordinal);
        Assert.Contains("no safely reportable text", detail, StringComparison.Ordinal);
    }

    [Fact]
    public void SanitizedProcessFailureUsesExactRequestValuesWithoutDroppingSafeCausalText()
    {
        const string exactValue = "opaque-known-process-value";
        var detail = Program.CreateSanitizedProcessFailureDetail(
            new ProcessResult(19, string.Empty, $"[ERROR] ECONNRESET child failed while reading {exactValue}"),
            [exactValue]);

        Assert.Contains("[ERROR] ECONNRESET child failed while reading", detail, StringComparison.Ordinal);
        Assert.Contains("<sensitive>", detail, StringComparison.Ordinal);
        Assert.DoesNotContain(exactValue, detail, StringComparison.Ordinal);
    }

    [Fact]
    public void AllUnsafeTruncatedProcessOutputStillReportsCategoryExitAndTruncation()
    {
        const string exactValue = "only-private-process-value";
        var detail = Program.CreateSanitizedProcessFailureDetail(
            new ProcessResult(31, exactValue, exactValue, StandardOutputTruncated: true, StandardErrorTruncated: true),
            [exactValue]);

        Assert.Contains("Child process failed with exit code 31", detail, StringComparison.Ordinal);
        Assert.Contains("no safely reportable text", detail, StringComparison.Ordinal);
        Assert.Contains("[output truncated]", detail, StringComparison.Ordinal);
        Assert.DoesNotContain(exactValue, detail, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProcessDiagnosticReaderBoundsGiantNewlineFreeStreams(bool exactObjectStderr)
    {
        var giant = new string(exactObjectStderr ? 'E' : 'O', 1024 * 1024);

        var captured = await Program.CaptureProcessOutputAsync(new StringReader(giant));

        Assert.True(captured.WasTruncated);
        Assert.True(captured.Text.Length <= 32 * 1024);
        Assert.EndsWith("[output truncated]", captured.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ProcessDiagnosticReadersEnforceDeterministicCombinedRetentionCap()
    {
        var stdout = await Program.CaptureProcessOutputAsync(new StringReader(new string('O', 1024 * 1024)));
        var stderr = await Program.CaptureProcessOutputAsync(new StringReader(new string('E', 1024 * 1024)));

        Assert.True(stdout.WasTruncated);
        Assert.True(stderr.WasTruncated);
        Assert.True(stdout.Text.Length + stderr.Text.Length <= 64 * 1024);
    }

    [Fact]
    public void ExactObjectStderrAndTextStreamsUseChunkedBoundedCapture()
    {
        var source = File.ReadAllText(Path.Combine(ResolveRepoRoot(), "tools", "TurnInlay.SidecarEnsure", "Program.cs"));

        Assert.Contains("var errorTask = CaptureProcessOutputAsync(process.StandardError);", source, StringComparison.Ordinal);
        Assert.Contains("ReadAsync(buffer.AsMemory())", source, StringComparison.Ordinal);
        Assert.DoesNotContain("ReadLineAsync", source, StringComparison.Ordinal);
        Assert.DoesNotContain("ReadToEndAsync", source, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GenericTopLevelToolFailureRedactsUnknownArgumentValue()
    {
        const string sentinel = "private-unknown-token-value";
        var error = new StringWriter();
        var originalError = Console.Error;
        try
        {
            Console.SetError(error);
            Assert.Equal(1, await Program.Main([$"--token={sentinel}"]));
        }
        finally
        {
            Console.SetError(originalError);
        }

        Assert.Contains("stage=sidecar-ensure", error.ToString(), StringComparison.Ordinal);
        Assert.Contains("category=tool-failure", error.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(sentinel, error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TopLevelProcessFailurePreservesExactlyOneTruncationMarkerForAllSensitiveOutput()
    {
        const string credential = "short-private-bearer";
        using var repo = FakeSidecarEnsureRepo.Create(root, "truncated-sensitive");
        var runner = new RecordingSidecarEnsureProcessRunner(repo)
        {
            FailPathProofOutput = $"Authorization: Bearer {credential}",
            FailPathProofOutputTruncated = true,
        };
        var output = new StringWriter();
        var error = new StringWriter();
        var originalOutput = Console.Out;
        var originalError = Console.Error;
        InstallProgramTestHooks(runner);
        try
        {
            Console.SetOut(output);
            Console.SetError(error);
            Assert.Equal(1, await Program.Main(
                ["--target-dir", Path.Combine(repo.Root, "app"), "--repo-root", repo.Root, "--managed-wsl-package-only"]));
        }
        finally
        {
            Console.SetOut(originalOutput);
            Console.SetError(originalError);
            ResetProgramTestHooks();
        }

        var displayed = output.ToString() + error.ToString();
        Assert.Equal(1, CountOccurrences(displayed, "[output truncated]"));
        Assert.Contains("no safely reportable text", displayed, StringComparison.Ordinal);
        Assert.DoesNotContain(credential, displayed, StringComparison.Ordinal);
        AssertPersistedFilesExclude(repo.Root, credential);
    }

    [Fact]
    public async Task TopLevelProcessFailureRedactsAuthorizationAndJsonArrayWhilePreservingCause()
    {
        const string credential = "tiny-credential";
        const string jsonSentinel = "private-json-array-value";
        using var repo = FakeSidecarEnsureRepo.Create(root, "credential-json");
        var runner = new RecordingSidecarEnsureProcessRunner(repo)
        {
            FailPathProofOutput = $"error: request rejected Authorization: Bearer {credential}; response body [\"{jsonSentinel}\",true] after validation failed",
        };
        var output = new StringWriter();
        var error = new StringWriter();
        var originalOutput = Console.Out;
        var originalError = Console.Error;
        InstallProgramTestHooks(runner);
        try
        {
            Console.SetOut(output);
            Console.SetError(error);
            Assert.Equal(1, await Program.Main(
                ["--target-dir", Path.Combine(repo.Root, "app"), "--repo-root", repo.Root, "--managed-wsl-package-only"]));
        }
        finally
        {
            Console.SetOut(originalOutput);
            Console.SetError(originalError);
            ResetProgramTestHooks();
        }

        var displayed = output.ToString() + error.ToString();
        Assert.Contains("error: request rejected", displayed, StringComparison.Ordinal);
        Assert.Contains("after validation failed", displayed, StringComparison.Ordinal);
        Assert.DoesNotContain(credential, displayed, StringComparison.Ordinal);
        Assert.DoesNotContain(jsonSentinel, displayed, StringComparison.Ordinal);
        AssertPersistedFilesExclude(repo.Root, credential, jsonSentinel);
    }

    [Fact]
    public async Task TopLevelProcessFailureRedactsBareExtensionlessRelativePath()
    {
        const string relativePath = "private-root/secret-directory";
        using var repo = FakeSidecarEnsureRepo.Create(root, "extensionless-relative-path");
        var runner = new RecordingSidecarEnsureProcessRunner(repo)
        {
            FailPathProofOutput = $"error: unable to inspect {relativePath}",
        };
        var output = new StringWriter();
        var error = new StringWriter();
        var originalOutput = Console.Out;
        var originalError = Console.Error;
        InstallProgramTestHooks(runner);
        try
        {
            Console.SetOut(output);
            Console.SetError(error);
            Assert.Equal(1, await Program.Main(
                ["--target-dir", Path.Combine(repo.Root, "app"), "--repo-root", repo.Root, "--managed-wsl-package-only"]));
        }
        finally
        {
            Console.SetOut(originalOutput);
            Console.SetError(originalError);
            ResetProgramTestHooks();
        }

        var displayed = output.ToString() + error.ToString();
        Assert.Contains("error: unable to inspect <path>", displayed, StringComparison.Ordinal);
        Assert.DoesNotContain(relativePath, displayed, StringComparison.Ordinal);
        AssertPersistedFilesExclude(repo.Root, relativePath);
    }

    [Theory]
    [InlineData("[ERR_MODULE_NOT_FOUND]")]
    [InlineData("Wsl/Service/WSL_E_DISTRO_NOT_FOUND")]
    public async Task TopLevelProcessFailurePreservesActionableDiagnosticCodes(string diagnosticCode)
    {
        using var repo = FakeSidecarEnsureRepo.Create(root, "diagnostic-code-" + Guid.NewGuid().ToString("N"));
        var runner = new RecordingSidecarEnsureProcessRunner(repo)
        {
            FailPathProofOutput = diagnosticCode,
        };
        var error = new StringWriter();
        var originalError = Console.Error;
        InstallProgramTestHooks(runner);
        try
        {
            Console.SetError(error);
            Assert.Equal(1, await Program.Main(
                ["--target-dir", Path.Combine(repo.Root, "app"), "--repo-root", repo.Root, "--managed-wsl-package-only"]));
        }
        finally
        {
            Console.SetError(originalError);
            ResetProgramTestHooks();
        }

        Assert.Contains(diagnosticCode, error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TopLevelSidecarEnsureFailureAlwaysReachesStandardError()
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var originalOutput = Console.Out;
        var originalError = Console.Error;
        try
        {
            Console.SetOut(output);
            Console.SetError(error);
            Assert.Equal(1, await Program.Main(["--unknown-option"]));
        }
        finally
        {
            Console.SetOut(originalOutput);
            Console.SetError(originalError);
        }

        Assert.Equal(string.Empty, output.ToString());
        Assert.Contains("[Dev sidecar]", error.ToString(), StringComparison.Ordinal);
        Assert.Contains("stage=sidecar-ensure", error.ToString(), StringComparison.Ordinal);
        Assert.Contains("category=tool-failure", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ManagedWslPackageOnlyExcludesUntrackedSourceAndRefreshesStaleMaterialization()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root, "stale");
        File.WriteAllText(Path.Combine(repo.UpstreamRoot, "untracked-secret-sentinel.txt"), "must-not-export", Encoding.UTF8);
        var selectedBefore = SnapshotSelectedSource(repo);
        var runner = new RecordingSidecarEnsureProcessRunner(repo);
        InstallProgramTestHooks(runner);
        try
        {
            Assert.Equal(0, await Program.Main(
                ["--target-dir", Path.Combine(root, "stale-one"), "--repo-root", repo.Root, "--managed-wsl-package-only", "--force"]).ConfigureAwait(false));
            runner.SeedStalePreparedSource();
            Assert.Equal(0, await Program.Main(
                ["--target-dir", Path.Combine(root, "stale-two"), "--repo-root", repo.Root, "--managed-wsl-package-only", "--force"]).ConfigureAwait(false));
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.Equal(2, runner.PrepareVerificationCount);
        Assert.DoesNotContain("untracked-secret-sentinel.txt", runner.PreparedSourceFiles.Keys);
        Assert.DoesNotContain(runner.PreparedSourceFiles, pair => Encoding.UTF8.GetString(pair.Value).Contains("stale-mixed-bytes", StringComparison.Ordinal));
        Assert.Equal(selectedBefore, SnapshotSelectedSource(repo));
    }

    [Fact]
    public async Task ManagedWslPackageOnlyIsolatesSharedWslWorkspaceByCanonicalCheckout()
    {
        using var firstRepo = FakeSidecarEnsureRepo.Create(root, "worktree-one");
        using var secondRepo = FakeSidecarEnsureRepo.Create(root, "worktree-two");
        var workspaceRoots = new List<string>();
        foreach (var repo in new[] { firstRepo, secondRepo })
        {
            var runner = new RecordingSidecarEnsureProcessRunner(repo);
            InstallProgramTestHooks(runner);
            try
            {
                Assert.Equal(0, await Program.Main(
                    ["--target-dir", Path.Combine(repo.Root, "app"), "--repo-root", repo.Root, "--managed-wsl-package-only", "--force"]).ConfigureAwait(false));
            }
            finally
            {
                ResetProgramTestHooks();
            }

            workspaceRoots.Add(Assert.Single(runner.PreparedWorkspaceRoots));
        }

        Assert.NotEqual(workspaceRoots[0], workspaceRoots[1]);
        Assert.All(workspaceRoots, path => Assert.Matches(@"/turninlay/dev-builds/[0-9A-F]{32}$", path));
        Assert.DoesNotContain(firstRepo.Root, workspaceRoots[0], StringComparison.Ordinal);
        Assert.DoesNotContain(secondRepo.Root, workspaceRoots[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task ManagedWslPackageOnlyRetriesTransientGithubBuildFailure()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        var output = Path.Combine(root, "app output");
        var fakeRunner = new RecordingSidecarEnsureProcessRunner(repo)
        {
            TransientBuildFailuresBeforeSuccess = 1,
        };
        InstallProgramTestHooks(fakeRunner);
        try
        {
            var exitCode = await Program.Main(
                [
                    "--target-dir",
                    output,
                    "--repo-root",
                    repo.Root,
                    "--managed-wsl-package-only",
                    "--managed-wsl-build-distro",
                    "Ubuntu",
                ]).ConfigureAwait(false);

            Assert.Equal(0, exitCode);
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.Equal(2, fakeRunner.BuildCommandCount);
        Assert.Equal(1, fakeRunner.BuildCopyCount);
        Assert.True(File.Exists(Path.Combine(output, "runtimes", "linux-x64", "native", "turninlay-wsl-sidecar.manifest.json")));
    }

    [Fact]
    public async Task ManagedWslPackageOnlyFailsAfterTransientGithubBuildRetryBudget()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        var fakeRunner = new RecordingSidecarEnsureProcessRunner(repo)
        {
            TransientBuildFailuresBeforeSuccess = int.MaxValue,
        };
        InstallProgramTestHooks(fakeRunner);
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
                    repo.Root,
                    "--managed-wsl-package-only",
                    "--managed-wsl-build-distro",
                    "Ubuntu",
                ]).ConfigureAwait(false);

            Assert.Equal(1, exitCode);
        }
        finally
        {
            Console.SetError(originalError);
            ResetProgramTestHooks();
        }

        Assert.Equal(3, fakeRunner.BuildCommandCount);
        Assert.Equal(0, fakeRunner.BuildCopyCount);
        Assert.Contains("failed after retrying transient package or network failures", error.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("stage=managed-wsl-bun-build", error.ToString(), StringComparison.Ordinal);
        Assert.Contains("category=child-process-failure", error.ToString(), StringComparison.Ordinal);
        Assert.Contains("exitCode=1", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ManagedWslPackageOnlyRunsWslTextProbesWithAllowedHostEnvironment()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        var output = Path.Combine(root, "app output");
        var fakeRunner = new RecordingSidecarEnsureProcessRunner(repo);
        var environment = new Dictionary<string, string?>
        {
            ["SystemRoot"] = @"C:\Windows",
            ["WINDIR"] = @"C:\Windows",
            ["ComSpec"] = @"C:\Windows\System32\cmd.exe",
            ["TEMP"] = @"C:\Users\test\AppData\Local\Temp",
            ["TMP"] = @"C:\Users\test\AppData\Local\Temp",
            ["WSLENV"] = "SHOULD_NOT_FLOW",
            ["TURNINLAY_TEST_SECRET"] = "SHOULD_NOT_FLOW",
        };
        var originalEnvironment = environment.Keys.ToDictionary(static name => name, Environment.GetEnvironmentVariable, StringComparer.OrdinalIgnoreCase);
        var error = new StringWriter();
        var originalError = Console.Error;
        InstallProgramTestHooks(fakeRunner);
        try
        {
            Console.SetError(error);
            foreach (var pair in environment)
            {
                Environment.SetEnvironmentVariable(pair.Key, pair.Value);
            }

            var exitCode = await Program.Main(
                [
                    "--target-dir",
                    output,
                    "--repo-root",
                    repo.Root,
                    "--managed-wsl-package-only",
                    "--managed-wsl-build-distro",
                    "Ubuntu",
                ]).ConfigureAwait(false);

            Assert.True(exitCode == 0, error.ToString());
        }
        finally
        {
            Console.SetError(originalError);
            ResetProgramTestHooks();
            foreach (var pair in originalEnvironment)
            {
                Environment.SetEnvironmentVariable(pair.Key, pair.Value);
            }
        }

        var expectedWorkingDirectory = Path.Combine(repo.WindowsRoot, "System32");
        var listRequest = Assert.Single(fakeRunner.WslRequests.Where(static request => request.Arguments.SequenceEqual(["--list", "--verbose"], StringComparer.Ordinal)));
        var osReleaseRequest = Assert.Single(fakeRunner.WslRequests.Where(static request => ExtractShellScripts(request.Arguments).Any(static script => script.Contains("/etc/os-release", StringComparison.Ordinal))));
        var userProbeRequest = Assert.Single(fakeRunner.WslRequests.Where(static request => request.Arguments.Contains("id", StringComparer.Ordinal) && request.Arguments.Contains("-u", StringComparer.Ordinal)));

        AssertAllowedHostEnvironment(listRequest, expectedWorkingDirectory, environment);
        AssertAllowedHostEnvironment(osReleaseRequest, expectedWorkingDirectory, environment);
        AssertAllowedHostEnvironment(userProbeRequest, expectedWorkingDirectory, environment);
    }

    [Fact]
    public async Task ManagedWslPackageOnlyReusesWarmStampedDefaultCacheWithoutWslBuild()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        var coldRunner = new RecordingSidecarEnsureProcessRunner(repo);
        InstallProgramTestHooks(coldRunner);
        try
        {
            var coldExit = await Program.Main(
                ["--target-dir", Path.Combine(root, "cold"), "--repo-root", repo.Root, "--managed-wsl-package-only"]).ConfigureAwait(false);
            Assert.Equal(0, coldExit);
        }
        finally
        {
            ResetProgramTestHooks();
        }

        var warmRunner = new RecordingSidecarEnsureProcessRunner(repo);
        InstallProgramTestHooks(warmRunner);
        try
        {
            var warmExit = await Program.Main(
                ["--target-dir", Path.Combine(root, "warm"), "--repo-root", repo.Root, "--managed-wsl-package-only"]).ConfigureAwait(false);
            Assert.Equal(0, warmExit);
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.Equal(1, coldRunner.BuildCopyCount);
        Assert.Empty(warmRunner.WslRequests);
        Assert.DoesNotContain(warmRunner.Requests, IsGitSubmoduleOrStatusCommand);
        Assert.Equal(0, warmRunner.BuildCopyCount);
    }

    [Fact]
    public async Task ManagedWslPackageOnlyForceBypassesWarmStampedDefaultCache()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        var coldRunner = new RecordingSidecarEnsureProcessRunner(repo);
        InstallProgramTestHooks(coldRunner);
        try
        {
            var coldExit = await Program.Main(
                ["--target-dir", Path.Combine(root, "cold"), "--repo-root", repo.Root, "--managed-wsl-package-only"]).ConfigureAwait(false);
            Assert.Equal(0, coldExit);
        }
        finally
        {
            ResetProgramTestHooks();
        }

        var forceRunner = new RecordingSidecarEnsureProcessRunner(repo);
        InstallProgramTestHooks(forceRunner);
        try
        {
            var forceExit = await Program.Main(
                ["--target-dir", Path.Combine(root, "force"), "--repo-root", repo.Root, "--managed-wsl-package-only", "--force"]).ConfigureAwait(false);
            Assert.Equal(0, forceExit);
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.Equal(1, coldRunner.BuildCopyCount);
        Assert.Contains(forceRunner.Requests, IsGitSubmoduleOrStatusCommand);
        Assert.NotEmpty(forceRunner.WslRequests);
        Assert.Equal(1, forceRunner.BuildCopyCount);
    }

    [Fact]
    public async Task ManagedWslPackageOnlyFallsBackToStrictValidationWhenCheapIdentityInputIsMissing()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        var coldRunner = new RecordingSidecarEnsureProcessRunner(repo);
        InstallProgramTestHooks(coldRunner);
        try
        {
            var coldExit = await Program.Main(
                ["--target-dir", Path.Combine(root, "cold"), "--repo-root", repo.Root, "--managed-wsl-package-only"]).ConfigureAwait(false);
            Assert.Equal(0, coldExit);
        }
        finally
        {
            ResetProgramTestHooks();
        }

        File.Delete(Path.Combine(repo.UpstreamRoot, "package.json"));

        var strictRunner = new RecordingSidecarEnsureProcessRunner(repo);
        var error = new StringWriter();
        var originalError = Console.Error;
        InstallProgramTestHooks(strictRunner);
        try
        {
            Console.SetError(error);
            var exitCode = await Program.Main(
                ["--target-dir", Path.Combine(root, "strict"), "--repo-root", repo.Root, "--managed-wsl-package-only"]).ConfigureAwait(false);
            Assert.Equal(1, exitCode);
        }
        finally
        {
            Console.SetError(originalError);
            ResetProgramTestHooks();
        }

        Assert.Contains(strictRunner.Requests, IsGitSubmoduleOrStatusCommand);
        Assert.Contains("checkout is missing package.json or bun.lock after submodule initialization", error.ToString(), StringComparison.Ordinal);
        Assert.Equal(0, strictRunner.BuildCopyCount);
    }

    [Fact]
    public async Task ManagedWslPackageOnlyFallsBackToStrictValidationWhenCheapIdentityInputIsMalformed()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        var coldRunner = new RecordingSidecarEnsureProcessRunner(repo);
        InstallProgramTestHooks(coldRunner);
        try
        {
            var coldExit = await Program.Main(
                ["--target-dir", Path.Combine(root, "cold"), "--repo-root", repo.Root, "--managed-wsl-package-only"]).ConfigureAwait(false);
            Assert.Equal(0, coldExit);
        }
        finally
        {
            ResetProgramTestHooks();
        }

        File.WriteAllText(Path.Combine(repo.UpstreamRoot, "packages", "cli", "package.json"), "{ not-json", Encoding.UTF8);

        var strictRunner = new RecordingSidecarEnsureProcessRunner(repo);
        var error = new StringWriter();
        var originalError = Console.Error;
        InstallProgramTestHooks(strictRunner);
        try
        {
            Console.SetError(error);
            var exitCode = await Program.Main(
                ["--target-dir", Path.Combine(root, "strict"), "--repo-root", repo.Root, "--managed-wsl-package-only"]).ConfigureAwait(false);
            Assert.Equal(1, exitCode);
        }
        finally
        {
            Console.SetError(originalError);
            ResetProgramTestHooks();
        }

        Assert.Contains(strictRunner.Requests, IsGitSubmoduleOrStatusCommand);
        Assert.Contains("workspace manifest must be strict UTF-8 without a byte-order mark", error.ToString(), StringComparison.Ordinal);
        Assert.Equal(0, strictRunner.BuildCopyCount);
    }

    [Fact]
    public async Task ManagedWslPackageOnlyFailsClearlyWhenWslBunToolIsMissing()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        var fakeRunner = new RecordingSidecarEnsureProcessRunner(repo) { BunAvailable = false };
        InstallProgramTestHooks(fakeRunner);
        var error = new StringWriter();
        var originalError = Console.Error;
        try
        {
            Console.SetError(error);
            var exitCode = await Program.Main(
                ["--target-dir", Path.Combine(root, "app"), "--repo-root", repo.Root, "--managed-wsl-package-only"]).ConfigureAwait(false);

            Assert.Equal(1, exitCode);
        }
        finally
        {
            Console.SetError(originalError);
            ResetProgramTestHooks();
        }

        var message = error.ToString();
        Assert.Contains("requires Bun", message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("does not download or bootstrap", message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, fakeRunner.InstallCommandCount);
        Assert.Equal(0, fakeRunner.BuildCommandCount);
        Assert.False(File.Exists(Path.Combine(root, "app", "runtimes", "linux-x64", "native", "turninlay-wsl-sidecar.manifest.json")));
    }

    [Fact]
    public async Task ManagedWslPackageOnlyUsesResolvedHomeBunPathWhenBareBunIsNotVisible()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        var fakeRunner = new RecordingSidecarEnsureProcessRunner(repo) { BunPath = "/home/test/.bun/bin/bun" };
        InstallProgramTestHooks(fakeRunner);
        try
        {
            var exitCode = await Program.Main(
                ["--target-dir", Path.Combine(root, "app"), "--repo-root", repo.Root, "--managed-wsl-package-only"]).ConfigureAwait(false);

            Assert.Equal(0, exitCode);
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.Contains(fakeRunner.WslRequests, request => request.Arguments.Contains(fakeRunner.BunPath, StringComparer.Ordinal) && request.Arguments.Contains("install", StringComparer.Ordinal));
        var buildScript = Assert.Single(fakeRunner.WslRequests
            .Where(request => request.Arguments.Contains(fakeRunner.BunPath, StringComparer.Ordinal))
            .SelectMany(static request => ExtractShellScripts(request.Arguments))
            .Where(static script => script.Contains("\"$2\" run build", StringComparison.Ordinal)));
        AssertBuildScriptPrependsResolvedBunDirectoryToPath(buildScript);
        Assert.Contains("OPENCODE_TARGET=\"$3\"", buildScript);
        Assert.Contains(fakeRunner.WslRequests, request => request.Arguments.Contains(buildScript)
            && request.Arguments[^1] == "linux-x64-baseline");
        Assert.DoesNotContain(fakeRunner.WslRequests, request => request.Arguments.Contains("bun", StringComparer.Ordinal) && request.Arguments.Contains("install", StringComparer.Ordinal));
    }

    [Fact]
    public async Task ManagedWslPackageOnlyRejectsUbuntuNamedNonUbuntuDistro()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        var fakeRunner = new RecordingSidecarEnsureProcessRunner(repo) { OsReleaseId = "debian" };
        InstallProgramTestHooks(fakeRunner);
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
                    repo.Root,
                    "--managed-wsl-package-only",
                    "--managed-wsl-build-distro",
                    "Ubuntu",
                ]).ConfigureAwait(false);

            Assert.Equal(1, exitCode);
        }
        finally
        {
            Console.SetError(originalError);
            ResetProgramTestHooks();
        }

        var message = error.ToString();
        Assert.Contains("reports ID 'debian'", message, StringComparison.Ordinal);
        Assert.Equal(0, fakeRunner.InstallCommandCount);
        Assert.Equal(0, fakeRunner.BuildCommandCount);
        Assert.Equal(0, fakeRunner.BuildCopyCount);
        Assert.False(File.Exists(Path.Combine(root, "app", "runtimes", "linux-x64", "native", "turninlay-wsl-sidecar.manifest.json")));
    }

    [Fact]
    public async Task ManagedWslBuildSelectionPrefersInferredCheckoutDistro()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        var fakeRunner = new RecordingSidecarEnsureProcessRunner(repo);
        InstallProgramTestHooks(fakeRunner);
        string selected;
        try
        {
            selected = await Program.SelectManagedWslBuildDistroAsync(
                repo.WslPath,
                [new SidecarWslDistroInfo("Ubuntu", IsDefault: true, Version: 2), new SidecarWslDistroInfo("Ubuntu-24.04", IsDefault: false, Version: 2)],
                explicitDistro: null,
                checkoutDistro: "Ubuntu-24.04").ConfigureAwait(false);
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.Equal("Ubuntu-24.04", selected);
        Assert.NotEmpty(fakeRunner.WslRequests);
        Assert.All(fakeRunner.WslRequests, request => Assert.Equal("Ubuntu-24.04", request.Arguments[1]));
    }

    [Fact]
    public async Task ManagedWslBuildSelectionFailsClearlyForRejectedInferredCheckoutDistro()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        var fakeRunner = new RecordingSidecarEnsureProcessRunner(repo);
        InstallProgramTestHooks(fakeRunner);
        ToolFailureException failure;
        try
        {
            failure = await Assert.ThrowsAsync<ToolFailureException>(() => Program.SelectManagedWslBuildDistroAsync(
                repo.WslPath,
                [new SidecarWslDistroInfo("Ubuntu", IsDefault: true, Version: 2), new SidecarWslDistroInfo("Ubuntu-24.04", IsDefault: false, Version: 1)],
                explicitDistro: null,
                checkoutDistro: "Ubuntu-24.04")).ConfigureAwait(false);
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.Contains("WSL checkout distro cannot be used", failure.Message, StringComparison.Ordinal);
        Assert.Contains("WSL 1; WSL 2 is required", failure.Message, StringComparison.Ordinal);
        Assert.Equal("sidecar-ensure", failure.DiagnosticStage);
        Assert.Equal("tool-failure", failure.Category);
        Assert.Empty(fakeRunner.WslRequests);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ManagedWslBuildSelectionPreservesProbeMetadataForCheckoutAndDefaultFailures(bool useCheckoutDistro)
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        var fakeRunner = new RecordingSidecarEnsureProcessRunner(repo) { FailOsReleaseOutput = "[ERROR] EACCES identity probe failed" };
        InstallProgramTestHooks(fakeRunner);
        ToolFailureException failure;
        try
        {
            failure = await Assert.ThrowsAsync<ToolFailureException>(() => Program.SelectManagedWslBuildDistroAsync(
                repo.WslPath,
                [new SidecarWslDistroInfo("Ubuntu", IsDefault: true, Version: 2)],
                explicitDistro: null,
                checkoutDistro: useCheckoutDistro ? "Ubuntu" : null)).ConfigureAwait(false);
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.Equal("managed-wsl-process", failure.DiagnosticStage);
        Assert.Equal("child-process-failure", failure.Category);
        Assert.Equal(29, failure.ExitCode);
        Assert.Contains("identity probe failed", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ManagedWslBuildSelectionLetsExplicitDistroOverrideCheckoutDistro()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        var fakeRunner = new RecordingSidecarEnsureProcessRunner(repo);
        InstallProgramTestHooks(fakeRunner);
        string selected;
        try
        {
            selected = await Program.SelectManagedWslBuildDistroAsync(
                repo.WslPath,
                [new SidecarWslDistroInfo("Ubuntu", IsDefault: true, Version: 2), new SidecarWslDistroInfo("Ubuntu-24.04", IsDefault: false, Version: 2)],
                explicitDistro: "Ubuntu",
                checkoutDistro: "Ubuntu-24.04").ConfigureAwait(false);
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.Equal("Ubuntu", selected);
        Assert.NotEmpty(fakeRunner.WslRequests);
        Assert.All(fakeRunner.WslRequests, request => Assert.Equal("Ubuntu", request.Arguments[1]));
    }

    [Fact]
    public async Task ManagedWslBuildSelectionKeepsAmbiguousFallbackRejected()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        var fakeRunner = new RecordingSidecarEnsureProcessRunner(repo);
        InstallProgramTestHooks(fakeRunner);
        ToolFailureException failure;
        try
        {
            failure = await Assert.ThrowsAsync<ToolFailureException>(() => Program.SelectManagedWslBuildDistroAsync(
                repo.WslPath,
                [new SidecarWslDistroInfo("Ubuntu", IsDefault: false, Version: 2), new SidecarWslDistroInfo("Ubuntu-24.04", IsDefault: false, Version: 2)],
                explicitDistro: null,
                checkoutDistro: null)).ConfigureAwait(false);
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.Contains("Unable to select a managed WSL build distro", failure.Message, StringComparison.Ordinal);
        Assert.Contains("ambiguous multiple-Ubuntu selections are rejected", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ManagedWslBuildSelectionRejectsUbuntuPrefixDrift()
    {
        using var repo = FakeSidecarEnsureRepo.Create(root);
        var fakeRunner = new RecordingSidecarEnsureProcessRunner(repo);
        InstallProgramTestHooks(fakeRunner);
        ToolFailureException failure;
        try
        {
            failure = await Assert.ThrowsAsync<ToolFailureException>(() => Program.SelectManagedWslBuildDistroAsync(
                repo.WslPath,
                [new SidecarWslDistroInfo("UbuntuPreview", IsDefault: true, Version: 2)],
                explicitDistro: "UbuntuPreview",
                checkoutDistro: null)).ConfigureAwait(false);
        }
        finally
        {
            ResetProgramTestHooks();
        }

        Assert.True(Program.IsUbuntuDistroName("Ubuntu"));
        Assert.True(Program.IsUbuntuDistroName("Ubuntu-24.04"));
        Assert.False(Program.IsUbuntuDistroName("UbuntuPreview"));
        Assert.False(Program.IsUbuntuDistroName("ubuntu-24.04"));
        Assert.Contains("only Ubuntu or Ubuntu-* distro names", failure.Message, StringComparison.Ordinal);
        Assert.Empty(fakeRunner.WslRequests);
    }

    [Theory]
    [MemberData(nameof(ManagedWslDistroNameTestCases.All), MemberType = typeof(ManagedWslDistroNameTestCases))]
    public void ManagedWslBuildDistroPredicateAndCommandLineUseSharedExactGrammar(string distroName, bool expected)
    {
        Assert.Equal(expected, Program.IsUbuntuDistroName(distroName));

        var args = new[]
        {
            "--target-dir",
            Path.Combine(root, "app"),
            "--managed-wsl-package-only",
            "--managed-wsl-build-distro",
            distroName,
        };
        if (expected)
        {
            Assert.Equal(distroName, CommandLineOptions.Parse(args).ManagedWslBuildDistro);
        }
        else
        {
            Assert.Throws<ToolFailureException>(() => CommandLineOptions.Parse(args));
        }
    }

    [Theory]
    [InlineData("Ubuntu-24.04\"")]
    [InlineData("Ubuntu-24.04&whoami")]
    [InlineData("Ubuntu-24 04")]
    [InlineData("Ubuntu-24/04")]
    public async Task ManagedWslPackageOnlyRejectsUnsafeExplicitBuildDistroEvenWithPackageSource(string distroName)
    {
        var source = Path.Combine(root, "source", "opencode");
        Directory.CreateDirectory(Path.GetDirectoryName(source)!);
        File.WriteAllText(source, "#!/bin/sh\n", Encoding.UTF8);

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
                    source,
                    "--managed-wsl-build-distro",
                    distroName,
                ]).ConfigureAwait(false);

            Assert.Equal(1, exitCode);
        }
        finally
        {
            Console.SetError(originalError);
        }

        Assert.Contains("--managed-wsl-build-distro must be Ubuntu or Ubuntu-*", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ManagedWslPackageOnlyRejectsUnsafeEnvironmentBuildDistroEvenWithPackageSource()
    {
        var source = Path.Combine(root, "source", "opencode");
        Directory.CreateDirectory(Path.GetDirectoryName(source)!);
        File.WriteAllText(source, "#!/bin/sh\n", Encoding.UTF8);

        var originalDistro = Environment.GetEnvironmentVariable("TURNINLAY_MANAGED_WSL_BUILD_DISTRO");
        var error = new StringWriter();
        var originalError = Console.Error;
        try
        {
            Environment.SetEnvironmentVariable("TURNINLAY_MANAGED_WSL_BUILD_DISTRO", "Ubuntu-24.04&whoami");
            Console.SetError(error);
            var exitCode = await Program.Main(
                [
                    "--target-dir",
                    Path.Combine(root, "app"),
                    "--repo-root",
                    ResolveRepoRoot(),
                    "--managed-wsl-package-only",
                    "--managed-wsl-package-source",
                    source,
                ]).ConfigureAwait(false);

            Assert.Equal(1, exitCode);
        }
        finally
        {
            Console.SetError(originalError);
            Environment.SetEnvironmentVariable("TURNINLAY_MANAGED_WSL_BUILD_DISTRO", originalDistro);
        }

        Assert.Contains("must be Ubuntu or Ubuntu-*", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ManagedWslBuildDistroOptionFallsBackToEnvironmentUnlessExplicit()
    {
        var original = Environment.GetEnvironmentVariable("TURNINLAY_MANAGED_WSL_BUILD_DISTRO");
        try
        {
            Environment.SetEnvironmentVariable("TURNINLAY_MANAGED_WSL_BUILD_DISTRO", "Ubuntu-24.04");

            var fromEnvironment = CommandLineOptions.Parse(["--target-dir", Path.Combine(root, "app"), "--managed-wsl-package-only"]);
            var explicitOverride = CommandLineOptions.Parse(["--target-dir", Path.Combine(root, "app"), "--managed-wsl-package-only", "--managed-wsl-build-distro", "Ubuntu"]);

            Assert.Equal("Ubuntu-24.04", fromEnvironment.ManagedWslBuildDistro);
            Assert.Equal("Ubuntu", explicitOverride.ManagedWslBuildDistro);
        }
        finally
        {
            Environment.SetEnvironmentVariable("TURNINLAY_MANAGED_WSL_BUILD_DISTRO", original);
        }
    }

    [Fact]
    public void SampleHostProjectsWireManagedWslPackagingForBuildAndPublish()
    {
        foreach (var relativePath in new[]
                 {
                     Path.Combine("samples", "TurnInlay.DebugHost", "TurnInlay.DebugHost.csproj"),
                     Path.Combine("samples", "TurnInlay.ZellijSampleHost", "TurnInlay.ZellijSampleHost.csproj"),
                 })
        {
            var host = File.ReadAllText(Path.Combine(ResolveRepoRoot(), relativePath));
            Assert.Contains(@"<Import Project=""..\TurnInlay.Sidecar.targets"" />", host);
        }

        var project = File.ReadAllText(Path.Combine(ResolveRepoRoot(), "samples", "TurnInlay.Sidecar.targets"));
        Assert.Contains("TurnInlayPackageManagedWslSidecar", project, StringComparison.Ordinal);
        Assert.Contains("'$(RuntimeIdentifier)' == 'win-x64'", project, StringComparison.Ordinal);
        Assert.Contains("PackageTurnInlayManagedWslSidecar", project, StringComparison.Ordinal);
        Assert.Contains("PackagePublishedTurnInlayManagedWslSidecar", project, StringComparison.Ordinal);
        Assert.Contains("--managed-wsl-package-only", project, StringComparison.Ordinal);
        Assert.Contains("TURNINLAY_MANAGED_WSL_BUILD_DISTRO", project, StringComparison.Ordinal);
        Assert.Contains("TurnInlayManagedWslBuildDistroEnvironment", project, StringComparison.Ordinal);
        Assert.Contains("EnvironmentVariables", project, StringComparison.Ordinal);
        Assert.Equal(1, project.Split("\\AUbuntu(?:-[A-Za-z0-9._-]+)?\\z", StringSplitOptions.None).Length - 1);
        Assert.DoesNotContain("^Ubuntu-[A-Za-z0-9._-]+$", project, StringComparison.Ordinal);
        Assert.DoesNotContain("'$(TurnInlayManagedWslBuildDistro)' == 'Ubuntu'", project, StringComparison.Ordinal);
        Assert.Contains("ValidateTurnInlayManagedWslBuildDistroForBuild", project, StringComparison.Ordinal);
        Assert.Contains("ValidateTurnInlayManagedWslBuildDistroForPublish", project, StringComparison.Ordinal);
        Assert.DoesNotContain("TurnInlayManagedWslBuildDistroArg", project, StringComparison.Ordinal);
        Assert.DoesNotContain("--managed-wsl-build-distro", project, StringComparison.Ordinal);
        Assert.DoesNotContain("StartsWith('Ubuntu-')", project, StringComparison.Ordinal);
        Assert.Contains("$(PublishDir).", project, StringComparison.Ordinal);
        Assert.Contains("$(TargetDir).", project, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("run-windows.cmd")]
    [InlineData("debug-windows.cmd")]
    public void BatchLabelLookupRequiresCrLfInTheCheckout(string fileName)
    {
        // CMD can miss a CALL/GOTO label across a 512-byte scan boundary without CRLF.
        var script = File.ReadAllText(Path.Combine(ResolveRepoRoot(), fileName));
        Assert.True(script == script.ReplaceLineEndings("\r\n"), $"{fileName} must be checked out with CRLF.");
    }

    [Fact]
    public void WindowsLaunchersExplicitlyRequestManagedWslPackageAsset()
    {
        var runScript = File.ReadAllText(Path.Combine(ResolveRepoRoot(), "run-windows.cmd")).ReplaceLineEndings("\n");
        Assert.Contains("set \"STAGE_WSL=true\"", runScript, StringComparison.Ordinal);
        Assert.Contains("set \"STAGE_WINDOWS=true\"", runScript, StringComparison.Ordinal);
        Assert.Equal(2, CountOccurrences(runScript, "-p:TurnInlayPackageManagedWslSidecar=%STAGE_WSL%"));
        Assert.Equal(2, CountOccurrences(runScript, "-p:TurnInlayEnsureDevSidecar=%STAGE_WINDOWS%"));
        Assert.Contains("dotnet build", runScript, StringComparison.Ordinal);
        Assert.Contains("dotnet publish \"tools\\TurnInlay.SidecarLauncher\\TurnInlay.SidecarLauncher.csproj\"", runScript, StringComparison.Ordinal);
        Assert.Contains("--artifacts-path \"%ARTIFACT_ROOT%\"", runScript, StringComparison.Ordinal);
        Assert.Contains("resolve-windows-dev-artifact-root.ps1", runScript, StringComparison.Ordinal);
        Assert.Contains("-RepoSourceRoot \"%~dp0.\" -Route run-windows -Ensure", runScript, StringComparison.Ordinal);
        Assert.DoesNotContain("set \"ARTIFACT_ROOT=%ARTIFACT_BASE%\\TurnInlay\\dotnet-artifacts\\run-windows\"", runScript, StringComparison.Ordinal);
        Assert.Contains("diagnostics\\%DIAGNOSTIC_TIMESTAMP%", runScript, StringComparison.Ordinal);
        Assert.Contains("set \"DIAGNOSTIC_TIMESTAMP=\"", runScript, StringComparison.Ordinal);
        Assert.Contains("set \"DIAGNOSTIC_TIMESTAMP=timestamp-unavailable-%RANDOM%-%RANDOM%-%RANDOM%-%RANDOM%\"", runScript, StringComparison.Ordinal);
        var timestampFallbackLine = runScript.Split('\n', StringSplitOptions.TrimEntries)
            .Single(static line => line.Contains("DIAGNOSTIC_TIMESTAMP=timestamp-unavailable-", StringComparison.Ordinal));
        Assert.Equal(4, CountOccurrences(timestampFallbackLine, "%RANDOM%"));
        Assert.DoesNotContain("set \"DIAGNOSTIC_TIMESTAMP=timestamp-unavailable\"\n", runScript, StringComparison.Ordinal);
        Assert.Contains("if exist \"%LAUNCHER_DIAGNOSTIC_ROOT%\" goto :launcher_directory_collision", runScript, StringComparison.Ordinal);
        Assert.Contains("Refusing to reuse an existing launcher diagnostic directory", runScript, StringComparison.Ordinal);
        Assert.Contains("launcher.log", runScript, StringComparison.Ordinal);
        Assert.Contains("TURNINLAY_ENABLE_SENSITIVE_BUILD_DIAGNOSTICS", runScript, StringComparison.Ordinal);
        Assert.Contains("WARNING: Sensitive MSBuild diagnostics are enabled", runScript, StringComparison.Ordinal);
        Assert.Contains("review for secrets before sharing", runScript, StringComparison.Ordinal);
        Assert.Contains("delete securely when no longer needed", runScript, StringComparison.Ordinal);
        Assert.Contains("artifacts\\run-windows-sensitive-diagnostics", runScript, StringComparison.Ordinal);
        Assert.Contains("set \"MSBUILDLOGALLENVIRONMENTVARIABLES=\"", runScript, StringComparison.Ordinal);
        Assert.Contains("samplehost-build.log", runScript, StringComparison.Ordinal);
        Assert.Contains("samplehost-build.binlog", runScript, StringComparison.Ordinal);
        Assert.Contains("launcher-publish.log", runScript, StringComparison.Ordinal);
        Assert.Contains("launcher-publish.binlog", runScript, StringComparison.Ordinal);
        Assert.Contains("Verbosity=detailed", runScript, StringComparison.Ordinal);
        Assert.Equal(4, runScript.Split("--tl:off", StringSplitOptions.None).Length - 1);
        Assert.Contains("-bl:LogFile=%BUILD_BIN_LOG%;ProjectImports=None", runScript, StringComparison.Ordinal);
        Assert.Contains("-bl:LogFile=%PUBLISH_BIN_LOG%;ProjectImports=None", runScript, StringComparison.Ordinal);
        Assert.Contains("Launcher diagnostics:", runScript, StringComparison.Ordinal);
        Assert.Contains("setlocal EnableExtensions DisableDelayedExpansion", runScript, StringComparison.Ordinal);
        Assert.DoesNotContain("EnableDelayedExpansion", runScript, StringComparison.Ordinal);
        Assert.DoesNotContain("!ERRORLEVEL!", runScript, StringComparison.Ordinal);
        Assert.DoesNotContain("!EXIT_CODE!", runScript, StringComparison.Ordinal);
        Assert.Contains("set \"EXIT_CODE=%ERRORLEVEL%\"", runScript, StringComparison.Ordinal);
        Assert.Contains("exit /b %EXIT_CODE%", runScript, StringComparison.Ordinal);
        Assert.Contains("pushd \"%~dp0\"", runScript, StringComparison.Ordinal);
        AssertScriptOrder(runScript, "set \"DIAGNOSTIC_TIMESTAMP=\"", "powershell -NoProfile -Command \"Get-Date -Format yyyyMMdd-HHmmss-fff\"");
        AssertScriptOrder(runScript, "> \"%LAUNCHER_TEXT_LOG%\" echo run-windows launcher diagnostics started.", "pushd \"%~dp0\"");
        AssertScriptOrder(runScript, "START stage=samplehost-build", "dotnet build");
        AssertScriptOrder(runScript, "START stage=launcher-publish", "dotnet publish");
        Assert.Contains("if not \"%EXIT_CODE%\"==\"0\"", runScript, StringComparison.Ordinal);
        Assert.DoesNotContain("> \"%BUILD_TEXT_LOG%\"", runScript, StringComparison.Ordinal);
        Assert.DoesNotContain("cd /d", runScript, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("start \"TurnInlay.ZellijSampleHost\" /wait \"%ZELLIJ_EXE%\" %*", runScript, StringComparison.Ordinal);
        Assert.DoesNotContain("call :launch", runScript, StringComparison.OrdinalIgnoreCase);
        var safeBuildStart = runScript.IndexOf("\n:run_samplehost_build\n", StringComparison.Ordinal);
        var safeBuildEnd = runScript.IndexOf("\n:run_samplehost_build_sensitive\n", StringComparison.Ordinal);
        var safePublishStart = runScript.IndexOf("\n:run_launcher_publish\n", StringComparison.Ordinal);
        var safePublishEnd = runScript.IndexOf("\n:run_launcher_publish_sensitive\n", StringComparison.Ordinal);
        Assert.True(safeBuildStart >= 0 && safeBuildEnd > safeBuildStart);
        Assert.True(safePublishStart >= 0 && safePublishEnd > safePublishStart);
        var safeBuild = runScript[safeBuildStart..safeBuildEnd];
        var safePublish = runScript[safePublishStart..safePublishEnd];
        Assert.DoesNotContain("-flp:", safeBuild, StringComparison.Ordinal);
        Assert.DoesNotContain("-bl:", safeBuild, StringComparison.Ordinal);
        Assert.DoesNotContain("-flp:", safePublish, StringComparison.Ordinal);
        Assert.DoesNotContain("-bl:", safePublish, StringComparison.Ordinal);
        var preBuild = runScript[..runScript.IndexOf("dotnet build", StringComparison.Ordinal)];
        Assert.DoesNotContain("Build text log:", preBuild, StringComparison.Ordinal);
        Assert.DoesNotContain("Publish text log:", preBuild, StringComparison.Ordinal);
        Assert.Contains("-r win-x64", runScript, StringComparison.Ordinal);
        Assert.Contains("--self-contained false", runScript, StringComparison.Ordinal);
        Assert.Contains("-o \"%SIDECAR_TARGET_DIR%\"", runScript, StringComparison.Ordinal);
        Assert.Contains("Sidecar launcher publish failed", runScript, StringComparison.Ordinal);
        Assert.Contains("TurnInlay.SidecarLauncher.exe", runScript, StringComparison.Ordinal);
        Assert.Contains("TurnInlay.SidecarLauncher.dll", runScript, StringComparison.Ordinal);
        Assert.Contains("TurnInlay.SidecarLauncher.deps.json", runScript, StringComparison.Ordinal);
        Assert.Contains("TurnInlay.SidecarLauncher.runtimeconfig.json", runScript, StringComparison.Ordinal);
        Assert.Contains("ZELLIJ_EXE", runScript, StringComparison.Ordinal);
        Assert.Contains("LAUNCHER_HELPER_EXE", runScript, StringComparison.Ordinal);
        Assert.Contains("%ARTIFACT_ROOT%", runScript, StringComparison.Ordinal);
        Assert.Contains("%SIDECAR_TARGET_DIR%", runScript, StringComparison.Ordinal);
        Assert.Contains("start \"TurnInlay.ZellijSampleHost\" /wait", runScript, StringComparison.Ordinal);
        Assert.Contains("TURNINLAY_MANAGED_WSL_BUILD_DISTRO", runScript, StringComparison.Ordinal);
        Assert.Contains("must be Ubuntu or Ubuntu-*", runScript, StringComparison.Ordinal);
        Assert.Contains("\\AUbuntu-[A-Za-z0-9._-]+\\z", runScript, StringComparison.Ordinal);
        Assert.DoesNotContain("^Ubuntu-[A-Za-z0-9._-]+$", runScript, StringComparison.Ordinal);
        Assert.Contains("powershell -NoProfile", runScript, StringComparison.Ordinal);
        Assert.Contains("managed WSL package asset", runScript, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("--include-managed-wsl-package", runScript, StringComparison.Ordinal);
        Assert.DoesNotContain("dotnet run --project \"samples\\TurnInlay.ZellijSampleHost", runScript, StringComparison.Ordinal);
        Assert.DoesNotContain("tools\\TurnInlay.SidecarLauncher\\bin", runScript, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("tools\\TurnInlay.SidecarLauncher\\obj", runScript, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(" -- %*", runScript, StringComparison.Ordinal);

        var debugScript = File.ReadAllText(Path.Combine(ResolveRepoRoot(), "debug-windows.cmd")).ReplaceLineEndings("\n");
        Assert.Contains("TurnInlayPackageManagedWslSidecar=true", debugScript, StringComparison.Ordinal);
        Assert.Contains("--include-managed-wsl-package", debugScript, StringComparison.Ordinal);
        Assert.Contains("resolve-windows-dev-artifact-root.ps1", debugScript, StringComparison.Ordinal);
        Assert.Contains("-RepoSourceRoot \"%~dp0.\" -Route debug-windows -Ensure", debugScript, StringComparison.Ordinal);
        Assert.DoesNotContain("set \"ARTIFACT_ROOT=%ARTIFACT_BASE%\\TurnInlay\\dotnet-artifacts\\debug-windows\"", debugScript, StringComparison.Ordinal);
        Assert.Contains("TURNINLAY_MANAGED_WSL_BUILD_DISTRO", debugScript, StringComparison.Ordinal);
        Assert.Contains("must be Ubuntu or Ubuntu-*", debugScript, StringComparison.Ordinal);
        Assert.Contains("powershell -NoProfile", debugScript, StringComparison.Ordinal);
        Assert.DoesNotContain("--managed-wsl-build-distro", debugScript, StringComparison.Ordinal);
        Assert.DoesNotContain("TurnInlayManagedWslBuildDistro", debugScript, StringComparison.Ordinal);
        Assert.DoesNotContain(":~0,7", debugScript, StringComparison.Ordinal);
        Assert.Contains("managed WSL package asset", debugScript, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("setlocal EnableExtensions DisableDelayedExpansion", debugScript, StringComparison.Ordinal);
        Assert.DoesNotContain("EnableDelayedExpansion", debugScript, StringComparison.Ordinal);
        Assert.DoesNotContain("if errorlevel 1", debugScript, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("!ERRORLEVEL!", debugScript, StringComparison.Ordinal);
        Assert.DoesNotContain("!EXIT_CODE!", debugScript, StringComparison.Ordinal);
        Assert.Contains("if not \"%EXIT_CODE%\"==\"0\"", debugScript, StringComparison.Ordinal);
        Assert.Contains("start \"TurnInlay.DebugHost\" /wait \"%DEBUGHOST_EXE%\" --workspace \"%DEFAULT_WORKSPACE%\" --diagnostics-http true --diagnostics-port 51234 --diagnostics-token local-debug %*", debugScript, StringComparison.Ordinal);
        Assert.Contains("exit /b %EXIT_CODE%", debugScript, StringComparison.Ordinal);
        AssertScriptOrder(debugScript, "dotnet run --project", "set \"EXIT_CODE=%ERRORLEVEL%\"\nif not \"%EXIT_CODE%\"==\"0\" goto :sidecar_setup_failed");
        AssertScriptOrder(debugScript, "dotnet build", "set \"EXIT_CODE=%ERRORLEVEL%\"\nif not \"%EXIT_CODE%\"==\"0\" goto :debughost_build_failed");
        AssertScriptOrder(debugScript, "start \"TurnInlay.DebugHost\" /wait", "set \"EXIT_CODE=%ERRORLEVEL%\"\nif not \"%EXIT_CODE%\"==\"0\" goto :debughost_launch_failed");
        Assert.Contains("\\AUbuntu-[A-Za-z0-9._-]+\\z", debugScript, StringComparison.Ordinal);
        Assert.DoesNotContain("^Ubuntu-[A-Za-z0-9._-]+$", debugScript, StringComparison.Ordinal);
        Assert.Contains("if exist \"%ARTIFACT_ROOT%\\\" goto :artifact_root_ready", debugScript, StringComparison.Ordinal);
        Assert.Contains("if exist \"%ARTIFACT_ROOT%\" goto :artifact_root_not_directory", debugScript, StringComparison.Ordinal);
        AssertScriptOrder(debugScript, "if exist \"%ARTIFACT_ROOT%\\\" goto :artifact_root_ready", "mkdir \"%ARTIFACT_ROOT%\"");
        AssertScriptOrder(debugScript, "mkdir \"%ARTIFACT_ROOT%\"", "if not exist \"%ARTIFACT_ROOT%\\\" goto :artifact_root_creation_validation_failed");
        Assert.Contains("Artifact root exists but is not a directory", debugScript, StringComparison.Ordinal);
        Assert.Contains("Artifact root creation did not produce a directory", debugScript, StringComparison.Ordinal);
    }

    [Fact]
    public void SourceDevLaunchersStageMissingTargetWithoutStartingSampleHost()
    {
        var repo = ResolveRepoRoot();
        var dev = File.ReadAllText(Path.Combine(repo, "scripts", "open-sidecar-dev.ps1"));
        var run = File.ReadAllText(Path.Combine(repo, "run-windows.cmd"));

        // The mapped script directory is not the checkout identity. Only the target goes to staging.
        const string stage = "& (Join-Path $RepoSourceRoot \"run-windows.cmd\") \"--stage-$Target\"";
        AssertScriptOrder(dev, "if ($OpenCodeArgs.Count -gt 0 -and -not $Cli)", stage);
        AssertScriptOrder(dev, "if ($missing)", stage);
        AssertScriptOrder(dev, stage, "$profilePaths = Initialize-WindowsProfilePaths");
        AssertScriptOrder(dev, stage, "& $launcherHelper @launchArgs");
        var afterStage = dev[dev.IndexOf(stage, StringComparison.Ordinal)..];
        AssertScriptOrder(afterStage, "exit $LASTEXITCODE", "Get-MissingDevArtifact");
        AssertScriptOrder(afterStage, "Get-MissingDevArtifact", "$launcherHelper =");
        Assert.Contains("runtimes/win-x64/native/opencode.exe", dev, StringComparison.Ordinal);
        Assert.Contains("runtimes/linux-x64/native/opencode-linux-x64-baseline.tar.gz", dev, StringComparison.Ordinal);

        Assert.Contains("if /i \"%~1\"==\"--stage-windows\" set \"STAGE_WSL=false\"", run, StringComparison.Ordinal);
        Assert.Contains("if /i \"%~1\"==\"--stage-wsl\" set \"STAGE_WINDOWS=false\"", run, StringComparison.Ordinal);
        foreach (var flag in new[] { "STAGE_WINDOWS", "STAGE_WSL" })
        {
            var stop = $"if \"%{flag}%\"==\"false\" goto :finish";
            AssertScriptOrder(run, "call :require_launcher_file \"TurnInlay.SidecarLauncher.runtimeconfig.json\"", stop);
            AssertScriptOrder(run, stop, "START stage=samplehost-launch");
        }
    }

    [Fact]
    public void WindowsDevArtifactRootsAreCheckoutScopedAndSharedByConsumers()
    {
        var repoRoot = ResolveRepoRoot();
        var resolver = File.ReadAllText(Path.Combine(repoRoot, "scripts", "resolve-windows-dev-artifact-root.ps1"));
        var runScript = File.ReadAllText(Path.Combine(repoRoot, "run-windows.cmd"));
        var debugScript = File.ReadAllText(Path.Combine(repoRoot, "debug-windows.cmd"));
        var devWindows = File.ReadAllText(Path.Combine(repoRoot, "sidecar-dev-windows.cmd"));
        var devWsl = File.ReadAllText(Path.Combine(repoRoot, "sidecar-dev-wsl.cmd"));
        var devScript = File.ReadAllText(Path.Combine(repoRoot, "scripts", "open-sidecar-dev.ps1"));

        Assert.Contains("[System.Security.Cryptography.SHA256]::Create()", resolver, StringComparison.Ordinal);
        Assert.Contains("ConvertTo-CheckoutIdentity", resolver, StringComparison.Ordinal);
        Assert.Contains("(?:wsl\\$|wsl\\.localhost)", resolver, StringComparison.Ordinal);
        Assert.Contains("return \"wsl:${distro}:${linuxPath}\"", resolver, StringComparison.Ordinal);
        Assert.Contains("Mapped-drive checkout paths are unsupported", resolver, StringComparison.Ordinal);
        Assert.Contains("$sha256.ComputeHash($identityBytes)", resolver, StringComparison.Ordinal);
        Assert.Contains("ToString($identityHash, 0, 8)", resolver, StringComparison.Ordinal);
        Assert.Contains("dotnet-artifacts/$checkoutKey/$Route", resolver, StringComparison.Ordinal);
        Assert.Contains(".checkout-root", resolver, StringComparison.Ordinal);
        Assert.Contains("$temporaryStamp", resolver, StringComparison.Ordinal);
        Assert.Contains("[System.IO.File]::Move($temporaryStamp, $identityStamp)", resolver, StringComparison.Ordinal);
        Assert.Contains("[System.StringComparison]::Ordinal", resolver, StringComparison.Ordinal);
        Assert.DoesNotContain("[System.StringComparison]::OrdinalIgnoreCase", resolver, StringComparison.Ordinal);
        Assert.Contains("$artifactRoot\n", resolver, StringComparison.Ordinal);
        Assert.DoesNotContain("[Console]::Out.WriteLine($artifactRoot)", resolver, StringComparison.Ordinal);
        Assert.Contains("Refusing to reuse", resolver, StringComparison.Ordinal);
        Assert.Contains("$env:TEMP", resolver, StringComparison.Ordinal);
        Assert.Contains("$env:TMP", resolver, StringComparison.Ordinal);
        Assert.Contains("$env:USERPROFILE", resolver, StringComparison.Ordinal);

        Assert.Contains("resolve-windows-dev-artifact-root.ps1", runScript, StringComparison.Ordinal);
        Assert.Contains("-Route run-windows -Ensure", runScript, StringComparison.Ordinal);
        Assert.Contains("resolve-windows-dev-artifact-root.ps1", debugScript, StringComparison.Ordinal);
        Assert.Contains("-Route debug-windows -Ensure", debugScript, StringComparison.Ordinal);
        Assert.DoesNotContain("dotnet-artifacts\\run-windows", runScript, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("dotnet-artifacts\\debug-windows", debugScript, StringComparison.OrdinalIgnoreCase);

        foreach (var wrapper in new[] { devWindows, devWsl })
        {
            Assert.Contains("-RepoSourceRoot \"%~dp0.\"", wrapper, StringComparison.Ordinal);
        }

        Assert.Contains("[Parameter(Mandatory = $true)]\n    [string]$RepoSourceRoot", devScript, StringComparison.Ordinal);
        Assert.Contains("resolve-windows-dev-artifact-root.ps1", devScript, StringComparison.Ordinal);
        Assert.Contains("-RepoSourceRoot $RepoSourceRoot -Route \"run-windows\" -Ensure", devScript, StringComparison.Ordinal);
        Assert.DoesNotContain("TurnInlay/dotnet-artifacts/run-windows", devScript, StringComparison.Ordinal);
    }

    [Fact]
    public void WindowsLaunchersPreserveLiteralBangArgumentsAndSignedNonzeroExitCodesByStructure()
    {
        foreach (var fileName in new[] { "run-windows.cmd", "debug-windows.cmd" })
        {
            var source = File.ReadAllText(Path.Combine(ResolveRepoRoot(), fileName));

            Assert.Contains("setlocal EnableExtensions DisableDelayedExpansion", source, StringComparison.Ordinal);
            Assert.DoesNotContain("EnableDelayedExpansion", source, StringComparison.Ordinal);
            Assert.Contains("%USERPROFILE%", source, StringComparison.Ordinal);
            Assert.Contains("pushd \"%~dp0\"", source, StringComparison.Ordinal);
            Assert.Contains("%*", source, StringComparison.Ordinal);
            Assert.DoesNotContain("if errorlevel 1", source, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("set \"EXIT_CODE=%ERRORLEVEL%\"", source, StringComparison.Ordinal);
            Assert.Contains("if not \"%EXIT_CODE%\"==\"0\"", source, StringComparison.Ordinal);
            Assert.Contains("exit /b %EXIT_CODE%", source, StringComparison.Ordinal);
            Assert.DoesNotContain("!EXIT_CODE!", source, StringComparison.Ordinal);
        }
    }

    [Theory]
    [MemberData(nameof(ManagedWslDistroNameTestCases.All), MemberType = typeof(ManagedWslDistroNameTestCases))]
    public void OuterDistroValidatorsUseAbsoluteCaseSensitiveDotNetRegexSemantics(string distro, bool expected)
    {
        var absoluteSuffix = new Regex(@"\AUbuntu-[A-Za-z0-9._-]+\z", RegexOptions.CultureInvariant);
        var accepted = string.Equals(distro, "Ubuntu", StringComparison.Ordinal) || absoluteSuffix.IsMatch(distro);

        Assert.Equal(expected, accepted);

        var repoRoot = ResolveRepoRoot();
        foreach (var path in new[]
                 {
                     Path.Combine(repoRoot, "run-windows.cmd"),
                     Path.Combine(repoRoot, "debug-windows.cmd"),
                 })
        {
            var source = File.ReadAllText(path);
            Assert.Contains("\\AUbuntu-[A-Za-z0-9._-]+\\z", source, StringComparison.Ordinal);
            Assert.DoesNotContain("^Ubuntu-[A-Za-z0-9._-]+$", source, StringComparison.Ordinal);
        }

    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "BuildIntegration")]
    public async Task SampleHostBuildAndPublishDistroValidationTargetsUseActualMsBuildEvaluation()
    {
        using var deadline = new TestAggregateDeadline(
            nameof(SampleHostBuildAndPublishDistroValidationTargetsUseActualMsBuildEvaluation),
            TimeSpan.FromSeconds(45));
        var repoRoot = ResolveRepoRoot();
        var projects = new[]
        {
            Path.Combine(repoRoot, "samples", "TurnInlay.DebugHost", "TurnInlay.DebugHost.csproj"),
            Path.Combine(repoRoot, "samples", "TurnInlay.ZellijSampleHost", "TurnInlay.ZellijSampleHost.csproj"),
        };
        var targets = new[]
        {
            "ValidateTurnInlayManagedWslBuildDistroForBuild",
            "ValidateTurnInlayManagedWslBuildDistroForPublish",
        };
        var validationCases = ManagedWslDistroNameTestCases.Cases
            .Where(static testCase => testCase.DistroName is
                "Ubuntu" or
                "Ubuntu-24.04" or
                "Ubuntu-a-b.c_9" or
                "Ubuntu-" or
                "ubuntu" or
                "UBUNTU" or
                "uBuntu" or
                "ubuntu-24.04" or
                "UBUNTU-24.04" or
                "uBuntu-24.04")
            .ToArray();
        Assert.Equal(10, validationCases.Length);

        foreach (var project in projects)
        {
            foreach (var target in targets)
            {
                foreach (var (distroName, expected) in validationCases)
                {
                    var stage = $"nested MSBuild {Path.GetFileName(project)}:{target}:{distroName}";
                    var result = await RunMsBuildDistroValidationAsync(repoRoot, project, target, distroName, deadline, stage).ConfigureAwait(false);
                    if (expected)
                    {
                        Assert.True(result.ExitCode == 0, $"MSBuild rejected '{distroName}' for {Path.GetFileName(project)} target {target}:{Environment.NewLine}{result.Output}");
                    }
                    else
                    {
                        Assert.NotEqual(0, result.ExitCode);
                        Assert.Contains("TurnInlayManagedWslBuildDistro must be Ubuntu or Ubuntu-*", result.Output, StringComparison.Ordinal);
                    }
                }
            }
        }
    }

    [Fact]
    public void InteractiveSidecarLaunchersUseDirectExecAndProfileIsolation()
    {
        var repoRoot = ResolveRepoRoot();
        var devWindows = File.ReadAllText(Path.Combine(repoRoot, "sidecar-dev-windows.cmd"));
        var devWsl = File.ReadAllText(Path.Combine(repoRoot, "sidecar-dev-wsl.cmd"));
        var devScript = File.ReadAllText(Path.Combine(repoRoot, "scripts", "open-sidecar-dev.ps1"));
        var packageWindows = File.ReadAllText(Path.Combine(repoRoot, "scripts", "package-launchers", "sidecar-package-windows.cmd"));
        var packageWsl = File.ReadAllText(Path.Combine(repoRoot, "scripts", "package-launchers", "sidecar-package-wsl.cmd"));
        var packageScript = File.ReadAllText(Path.Combine(repoRoot, "scripts", "open-sidecar-package.ps1"));
        var helper = File.ReadAllText(Path.Combine(repoRoot, "tools", "TurnInlay.SidecarLauncher", "Program.cs"));

        Assert.Contains("open-sidecar-dev.ps1\" -Target Windows", devWindows, StringComparison.Ordinal);
        Assert.Contains("open-sidecar-dev.ps1\" -Target Wsl", devWsl, StringComparison.Ordinal);
        Assert.Contains("open-sidecar-package.ps1\" -Target Windows", packageWindows, StringComparison.Ordinal);
        Assert.Contains("open-sidecar-package.ps1\" -Target Wsl", packageWsl, StringComparison.Ordinal);

        foreach (var cmd in new[] { devWindows, devWsl, packageWindows, packageWsl })
        {
            Assert.Contains("DisableDelayedExpansion", cmd, StringComparison.Ordinal);
            Assert.Contains("powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass", cmd, StringComparison.Ordinal);
            Assert.DoesNotContain("start \"", cmd, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("opencode.exe", cmd, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(" command -v opencode", cmd, StringComparison.OrdinalIgnoreCase);
        }

        foreach (var script in new[] { devScript, packageScript })
        {
            Assert.StartsWith("[CmdletBinding(PositionalBinding = $false)]", script, StringComparison.Ordinal);
            Assert.Contains("[Parameter(ValueFromRemainingArguments = $true)]", script, StringComparison.Ordinal);
            AssertScriptOrder(script, "$PSBoundParameters.ContainsKey(\"Distro\")", "\nClear-OpenCodeEnvironment");
            Assert.Contains("Get-ChildItem Env:", script, StringComparison.Ordinal);
            Assert.Contains("$unsupportedNames", script, StringComparison.Ordinal);
            Assert.Contains("OPENCODE_AUTH_CONTENT", script, StringComparison.Ordinal);
            Assert.Contains("OPENCODE_FLAGS", script, StringComparison.Ordinal);
            Assert.Contains("OPENCODE_DISABLE_AUTOUPDATE", script, StringComparison.Ordinal);
            Assert.Contains("OPENCODE_CONFIG_DIR", script, StringComparison.Ordinal);
            Assert.Contains("OPENCODE_CLI_CONFIG_CONTENT", script, StringComparison.Ordinal);
            Assert.Contains("OPENCODE_DB", script, StringComparison.Ordinal);
            Assert.Contains("OPENCODE_PLUGIN_META_FILE", script, StringComparison.Ordinal);
            Assert.Contains("TURNINLAY_ENVIRONMENT_ROOT", script, StringComparison.Ordinal);
            Assert.Contains("OPENCODE_SERVER_USERNAME", script, StringComparison.Ordinal);
            Assert.Contains("OPENCODE_PASSWORD", script, StringComparison.Ordinal);
            Assert.Contains("TURNINLAY_DISABLE_WORKSPACE_ROUTING", script, StringComparison.Ordinal);
            Assert.Contains("TURNINLAY_MANAGED_WSL_STATE_ENVIRONMENT_LABEL", script, StringComparison.Ordinal);
            Assert.Contains("TURNINLAY_RUNTIME_ASSET_ROOT", script, StringComparison.Ordinal);
            Assert.Contains("TURNINLAY_WSL_LINUX_SIDECAR_PATH", script, StringComparison.Ordinal);
            Assert.Contains("TURNINLAY_WSL_PACKAGE_ASSET_ROOT", script, StringComparison.Ordinal);
            Assert.Contains("OPENCODE_EXPERIMENTAL_", script, StringComparison.Ordinal);
            Assert.DoesNotContain("$env:XDG_CONFIG_HOME", script, StringComparison.Ordinal);
            Assert.DoesNotContain("$env:XDG_DATA_HOME", script, StringComparison.Ordinal);
            Assert.DoesNotContain("$env:XDG_CACHE_HOME", script, StringComparison.Ordinal);
            Assert.DoesNotContain("$env:XDG_STATE_HOME", script, StringComparison.Ordinal);
            Assert.DoesNotContain("$env:HOME =", script, StringComparison.Ordinal);
            Assert.DoesNotContain("$env:USERPROFILE =", script, StringComparison.Ordinal);
            Assert.Contains("launch-current", script, StringComparison.Ordinal);
            Assert.Contains("launch-managed-wsl", script, StringComparison.Ordinal);
            Assert.DoesNotContain("resolve-current", script, StringComparison.Ordinal);
            Assert.DoesNotContain("resolve-managed-wsl", script, StringComparison.Ordinal);
            Assert.DoesNotContain("--resolved-distro", script, StringComparison.Ordinal);
            Assert.DoesNotContain("--linux-executable-path", script, StringComparison.Ordinal);
            Assert.DoesNotContain("executablePath", script, StringComparison.Ordinal);
            Assert.DoesNotContain("linuxExecutablePath", script, StringComparison.Ordinal);
            Assert.Contains("-Cli", script, StringComparison.Ordinal);
            Assert.DoesNotContain("param([string]$Home)", script, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("$home =", script, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Resolve-WslExe", script, StringComparison.Ordinal);
            Assert.DoesNotContain("& $wsl --distribution", script, StringComparison.Ordinal);
            Assert.DoesNotContain("/bin/sh -lc", script, StringComparison.Ordinal);
            Assert.DoesNotContain(" serve", script, StringComparison.Ordinal);
            Assert.DoesNotContain("--print-logs", script, StringComparison.Ordinal);
            Assert.DoesNotContain("ReadyMarker", script, StringComparison.Ordinal);
            Assert.DoesNotContain("command -v opencode", script, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Start-Process", script, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains("ProcessStartInfo", helper, StringComparison.Ordinal);
        Assert.Contains("ArgumentList.Add", helper, StringComparison.Ordinal);
        Assert.Contains("UseShellExecute = false", helper, StringComparison.Ordinal);
        Assert.Contains("RedirectStandardInput = false", helper, StringComparison.Ordinal);
        Assert.Contains("RedirectStandardOutput = false", helper, StringComparison.Ordinal);
        Assert.Contains("RedirectStandardError = false", helper, StringComparison.Ordinal);
        Assert.Contains("WorkingDirectory = wslWorkingDirectory", helper, StringComparison.Ordinal);
        Assert.Contains("wslWorkingDirectory", helper, StringComparison.Ordinal);
        Assert.Contains("launch-managed-wsl", helper, StringComparison.Ordinal);
        Assert.Contains("ResolveWslExe", helper, StringComparison.Ordinal);
        Assert.Contains("verified WSL launch context", helper, StringComparison.Ordinal);
        Assert.Contains("ValidateResolvedManagedWslDistro(resolved.Distro)", helper, StringComparison.Ordinal);
        Assert.True(helper.Contains("ApplyWslLaunchEnvironment(startInfo, server.NativeConnection!.Credentials)", StringComparison.Ordinal),
            "The managed client must use the acquired owner's credentials, including when borrowed.");
        Assert.Contains("launch.LaunchTicketFactory!()", helper, StringComparison.Ordinal);
        Assert.Contains("TurnInlayServerProcess.StartAsync(launch", helper, StringComparison.Ordinal);
        Assert.Contains("launch.StartInfo.ArgumentList.Add(\"--stdio\")", helper, StringComparison.Ordinal);
        Assert.Contains("launch.StartInfo.RedirectStandardInput = true", helper, StringComparison.Ordinal);
        Assert.Contains("export OPENCODE_PASSWORD=\"$owned_password\"", helper, StringComparison.Ordinal);
        Assert.Contains("\"$sidecar\" --server \"$endpoint\"", helper, StringComparison.Ordinal);
        Assert.Contains("StartInteractive(startInfo, ticket)", helper, StringComparison.Ordinal);
        Assert.DoesNotContain("resolve-current", helper, StringComparison.Ordinal);
        Assert.DoesNotContain("resolve-managed-wsl", helper, StringComparison.Ordinal);
        Assert.Contains("openCodeArgCount", helper, StringComparison.Ordinal);
        Assert.Contains("clear_unsupported_opencode_environment", helper, StringComparison.Ordinal);
        Assert.Contains("OPENCODE_FLAGS", helper, StringComparison.Ordinal);
        Assert.Contains("OPENCODE_AUTH_CONTENT", helper, StringComparison.Ordinal);
        Assert.Contains("OPENCODE_SERVER_USERNAME", helper, StringComparison.Ordinal);
        Assert.Contains("OPENCODE_PASSWORD", helper, StringComparison.Ordinal);
        Assert.Contains("TURNINLAY_RUNTIME_ASSET_ROOT", helper, StringComparison.Ordinal);
        Assert.Contains("verify_existing_state_ancestors \"$sidecar_environment_root\"", helper, StringComparison.Ordinal);
        Assert.Contains("verify_native_state_path \"$sidecar_config_root\"", helper, StringComparison.Ordinal);
        Assert.Contains("verify_native_state_path \"$sidecar_data_root\"", helper, StringComparison.Ordinal);
        Assert.Contains("verify_native_state_path \"$sidecar_cache_root\"", helper, StringComparison.Ordinal);
        Assert.Contains("verify_native_state_path \"$sidecar_state_root\"", helper, StringComparison.Ordinal);
        Assert.Contains("verify_native_state_path \"$sidecar_locks_root\"", helper, StringComparison.Ordinal);
        Assert.DoesNotContain("export HOME=", helper, StringComparison.Ordinal);
        Assert.DoesNotContain("export XDG_CONFIG_HOME", helper, StringComparison.Ordinal);
        Assert.DoesNotContain("export OPENCODE_CONFIG_DIR", helper, StringComparison.Ordinal);
        Assert.Contains("exec /usr/bin/python3 -I -S -c", helper, StringComparison.Ordinal);
        Assert.DoesNotContain("exec \"$sidecar\" \"$@\"", helper, StringComparison.Ordinal);
        Assert.DoesNotContain("Start-Process", helper, StringComparison.OrdinalIgnoreCase);
        AssertScriptOrder(helper, "ValidateResolvedManagedWslDistro(resolved.Distro)", "var wslExe = ResolveWslExe()");
        AssertScriptOrder(helper, "ApplyWslLaunchEnvironment(startInfo, server.NativeConnection!.Credentials)", "startInfo.ArgumentList.Add(\"--distribution\")");

        AssertScriptOrder(
            devScript,
            "$profileHome = Set-WindowsProfileEnvironment -ProfilePaths $profilePaths",
            "& $launcherHelper launch-current --root $targetDirectory");
        AssertScriptOrder(
            devScript,
            "$launcherHelper = Join-Path $targetDirectory",
            "& $launcherHelper launch-current --root $targetDirectory");
        AssertScriptOrder(
            packageScript,
            "$profileHome = Set-WindowsProfileEnvironment -Label $profileLabel",
            "& $launcherHelper launch-current --root $packageRoot");

        Assert.DoesNotContain("resolve-current", devScript, StringComparison.Ordinal);
        Assert.DoesNotContain("resolve-managed-wsl", devScript, StringComparison.Ordinal);
        Assert.Contains("run-windows.cmd", devScript, StringComparison.Ordinal);
        Assert.Contains("source-dev", devScript, StringComparison.Ordinal);
        Assert.Contains("resolve-windows-dev-artifact-root.ps1", devScript, StringComparison.Ordinal);
        Assert.Contains("-RepoSourceRoot $RepoSourceRoot -Route \"run-windows\" -Ensure", devScript, StringComparison.Ordinal);
        Assert.Contains("TurnInlay.SidecarLauncher.exe", devScript, StringComparison.Ordinal);
        Assert.Contains("TurnInlay.SidecarLauncher.dll", devScript, StringComparison.Ordinal);
        Assert.Contains("TurnInlay.SidecarLauncher.deps.json", devScript, StringComparison.Ordinal);
        Assert.Contains("TurnInlay.SidecarLauncher.runtimeconfig.json", devScript, StringComparison.Ordinal);
        Assert.Contains("& $launcherHelper @launchArgs", devScript, StringComparison.Ordinal);
        Assert.DoesNotContain("dotnet run --project", devScript, StringComparison.Ordinal);
        Assert.DoesNotContain("TurnInlay.SidecarLauncher.csproj", devScript, StringComparison.Ordinal);

        Assert.Contains("turninlay-package.json", packageScript, StringComparison.Ordinal);
        Assert.Contains("will not fall back to source-dev", packageScript, StringComparison.Ordinal);
        Assert.Contains("TurnInlay.SidecarLauncher.exe", packageScript, StringComparison.Ordinal);
        Assert.Contains("\"--package-root\", $packageRoot", packageScript, StringComparison.Ordinal);
    }

    [Fact]
    public void PackageScriptsSeparateVerifiedPortableAndWslAppOnlyOutputs()
    {
        var repoRoot = ResolveRepoRoot();
        var packagePs1 = File.ReadAllText(Path.Combine(repoRoot, "scripts", "package-zellij-samplehost-portable.ps1"));
        var packageSh = File.ReadAllText(Path.Combine(repoRoot, "scripts", "package-zellij-samplehost-portable.sh"));
        var solution = File.ReadAllText(Path.Combine(repoRoot, "TurnInlay.sln"));

        foreach (var script in new[] { packagePs1, packageSh })
        {
            Assert.Contains("self-contained", script, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("--self-contained true", script, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("\"--self-contained\", \"true\"", script, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("runtimepack", script, StringComparison.Ordinal);
            Assert.Contains("includedFrameworks", script, StringComparison.Ordinal);
            Assert.Contains("hostfxr.dll", script, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("System.Private.CoreLib.dll", script, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("opencode-runtime", script, StringComparison.Ordinal);
            Assert.DoesNotContain("TurnInlay.ZellijSampleHost-", script, StringComparison.Ordinal);
            Assert.Contains(".opencode", script, StringComparison.Ordinal);
            Assert.Contains("opencode.db", script, StringComparison.Ordinal);
            Assert.Contains("plugin-meta.json", script, StringComparison.Ordinal);
            Assert.Contains("auth.json", script, StringComparison.Ordinal);
            Assert.DoesNotContain("start /wait", script, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains("--self-contained false", packageSh, StringComparison.Ordinal);
        Assert.Contains("Input is normalized to lowercase before validation/use", packageSh, StringComparison.Ordinal);
        Assert.Contains("install_id=\"${1,,}\"", packageSh, StringComparison.Ordinal);
        Assert.Contains("runtime_identifier=\"$(printf '%s' \"$runtime_identifier\" | tr '[:upper:]' '[:lower:]')\"", packageSh, StringComparison.Ordinal);
        Assert.Contains("README-APP-ONLY.md", packageSh, StringComparison.Ordinal);
        Assert.Contains("no portable ZIP", packageSh, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("turninlay-package.json\" <<", packageSh, StringComparison.Ordinal);
        Assert.DoesNotContain("launcher_helper_project", packageSh, StringComparison.Ordinal);
        Assert.DoesNotContain("dotnet publish \"$launcher_helper_project\"", packageSh, StringComparison.Ordinal);
        Assert.DoesNotContain("zipfile", packageSh, StringComparison.Ordinal);
        Assert.Contains("\"--self-contained\", \"false\"", packagePs1, StringComparison.Ordinal);
        Assert.Contains("Input is normalized to lowercase before validation/use", packagePs1, StringComparison.Ordinal);
        Assert.Contains("$normalizedReleaseId = if ($null -eq $ReleaseId) { $null } else { $ReleaseId.ToLowerInvariant() }", packagePs1, StringComparison.Ordinal);
        Assert.Contains("$RuntimeIdentifier = if ($null -eq $RuntimeIdentifier) { $null } else { $RuntimeIdentifier.ToLowerInvariant() }", packagePs1, StringComparison.Ordinal);
        Assert.Contains("$zipName = \"turninlay-$InstallId.$RuntimeIdentifier.zip\"", packagePs1, StringComparison.Ordinal);
        Assert.Contains("$zipChecksumPath = Join-Path $artifactsRoot \"$zipName.sha256\"", packagePs1, StringComparison.Ordinal);
        Assert.Contains("SkipSidecarEnsure cannot produce a portable package", packagePs1, StringComparison.Ordinal);
        foreach (var launcher in new[] { "sidecar-package-windows.cmd", "sidecar-package-wsl.cmd", "open-sidecar-package.ps1" })
        {
            Assert.Contains($"\"{launcher}\"", packagePs1, StringComparison.Ordinal);
            Assert.Contains($"\"$publish_root/{launcher}\"", packageSh, StringComparison.Ordinal);
        }
        Assert.Contains("runtimes/linux-x64/native", packagePs1, StringComparison.Ordinal);
        Assert.Contains("OPENCODE_DISABLE_AUTOUPDATE=1", packagePs1, StringComparison.Ordinal);
        Assert.Contains("close the SampleHost", packagePs1, StringComparison.Ordinal);
        Assert.DoesNotContain("TurnInlay.SidecarLauncher.csproj", packageSh, StringComparison.Ordinal);
        Assert.DoesNotContain("launcher_publish_status", packageSh, StringComparison.Ordinal);
        Assert.Contains(@"@(""restore"", $launcherHelperProject, ""-r"", $RuntimeIdentifier)", packagePs1, StringComparison.Ordinal);
        Assert.Contains(@"@(""clean"", $launcherHelperProject, ""-c"", $Configuration, ""-r"", $RuntimeIdentifier, ""-p:DebugType=none"", ""-p:DebugSymbols=false"")", packagePs1, StringComparison.Ordinal);
        Assert.Contains(@"@(""publish"", $launcherHelperProject", packagePs1, StringComparison.Ordinal);
        AssertScriptOrder(packagePs1, @"@(""restore"", $launcherHelperProject", @"@(""clean"", $launcherHelperProject");
        AssertScriptOrder(packagePs1, @"@(""clean"", $launcherHelperProject", @"@(""publish"", $launcherHelperProject");
        AssertScriptContainsAfter(packagePs1, @"@(""publish"", $launcherHelperProject", @"""--self-contained"", ""false""");
        AssertScriptContainsAfter(packagePs1, @"@(""publish"", $launcherHelperProject", "Write-LauncherPublishFailureContext");

        Assert.Contains("tools\\TurnInlay.SidecarLauncher\\TurnInlay.SidecarLauncher.csproj", solution, StringComparison.Ordinal);
    }

    [Fact]
    public void LauncherHelperScrubsManagedWslOverridesAndUsesRuntimeProvisioner()
    {
        var repoRoot = ResolveRepoRoot();
        var helper = File.ReadAllText(Path.Combine(repoRoot, "tools", "TurnInlay.SidecarLauncher", "Program.cs"));
        var processBoundary = File.ReadAllText(Path.Combine(repoRoot, "src", "TurnInlay.Runtime", "TurnInlayManagedWslSidecarProvisioner.cs"));

        var serverProcess = File.ReadAllText(Path.Combine(repoRoot, "src", "TurnInlay.Runtime", "TurnInlayServerProcess.cs"));
        Assert.Contains("TurnInlayServerProcess.CreateLaunchAsync", helper, StringComparison.Ordinal);
        Assert.Contains("ResolveFromRootAsync(runtimeAssetRoot", serverProcess, StringComparison.Ordinal);
        Assert.Contains("ResolveManagedWslAsync", helper, StringComparison.Ordinal);
        Assert.Contains("launch-managed-wsl", helper, StringComparison.Ordinal);
        Assert.Contains("--state-label", helper, StringComparison.Ordinal);
        Assert.DoesNotContain("--resolved-distro", helper, StringComparison.Ordinal);
        Assert.DoesNotContain("--linux-executable-path", helper, StringComparison.Ordinal);
        Assert.Contains("TURNINLAY_ENVIRONMENT_ROOT", helper, StringComparison.Ordinal);
        Assert.Contains("TurnInlayManagedWslProcessCommandRunner.Shared", helper, StringComparison.Ordinal);
        Assert.Contains("TURNINLAY_WSL_LINUX_SIDECAR_PATH", helper, StringComparison.Ordinal);
        Assert.Contains("TURNINLAY_WSL_PACKAGE_ASSET_ROOT", helper, StringComparison.Ordinal);
        Assert.Contains("ProcessStartInfo", helper, StringComparison.Ordinal);
        Assert.Contains("ArgumentList", helper, StringComparison.Ordinal);
        Assert.Contains("WorkingDirectory = wslWorkingDirectory", helper, StringComparison.Ordinal);
        Assert.Contains("wsl.exe", helper, StringComparison.Ordinal);
        Assert.Contains("ambient PATH lookup is not used", helper, StringComparison.Ordinal);
        Assert.Contains("ValidateResolvedManagedWslDistro(resolved.Distro)", helper, StringComparison.Ordinal);
        Assert.Contains("IsSupportedManagedUbuntuDistroName(resolvedDistro)", helper, StringComparison.Ordinal);
        AssertScriptOrder(helper, "ValidateResolvedManagedWslDistro(resolved.Distro)", "var wslExe = ResolveWslExe()");
        AssertScriptContainsAfter(processBoundary, "var arguments = CreateDistroArguments(distro, command)", "TurnInlayRuntimeSidecarResolver.ResolveWslExecutablePath()");
        Assert.DoesNotContain("ArgumentList.Add(\"serve\")", helper, StringComparison.Ordinal);
        Assert.DoesNotContain("ArgumentList.Add(\"--standalone\")", helper, StringComparison.Ordinal);
        Assert.DoesNotContain("ArgumentList.Add(\"--service\")", helper, StringComparison.Ordinal);
        Assert.DoesNotContain("--print-logs", helper, StringComparison.Ordinal);
    }

    private static string ReadManifestExecutableSha256(string manifestPath)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
        return document.RootElement.GetProperty("executable").GetProperty("sha256").GetString() ?? string.Empty;
    }

    private static void AssertScriptOrder(string script, string first, string second)
    {
        var firstIndex = script.IndexOf(first, StringComparison.Ordinal);
        var secondIndex = script.IndexOf(second, StringComparison.Ordinal);
        Assert.True(firstIndex >= 0, $"Script did not contain '{first}'.");
        Assert.True(secondIndex >= 0, $"Script did not contain '{second}'.");
        Assert.True(firstIndex < secondIndex, $"Script should contain '{first}' before '{second}'.");
    }

    private static async Task<(int ExitCode, string Output)> RunMsBuildDistroValidationAsync(
        string repoRoot,
        string project,
        string target,
        string distroName,
        TestAggregateDeadline deadline,
        string stage)
    {
        var startInfo = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = repoRoot,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("msbuild");
        startInfo.ArgumentList.Add(project);
        startInfo.ArgumentList.Add("-nologo");
        startInfo.ArgumentList.Add("-v:minimal");
        startInfo.ArgumentList.Add($"-t:{target}");
        startInfo.ArgumentList.Add("-p:TurnInlayPackageManagedWslSidecar=true");
        startInfo.ArgumentList.Add("-p:TurnInlayEnsureDevSidecar=false");
        startInfo.ArgumentList.Add("-p:DesignTimeBuild=false");
        startInfo.ArgumentList.Add($"-p:PublishDir={Path.Combine(repoRoot, "artifacts", "msbuild-distro-validation")}{Path.DirectorySeparatorChar}");
        startInfo.Environment["TURNINLAY_MANAGED_WSL_BUILD_DISTRO"] = distroName;

        var result = await BoundedTestProcess.RunAsync(
            startInfo,
            deadline.Remaining(stage, TimeSpan.FromSeconds(5)),
            stage,
            deadline.Token).ConfigureAwait(false);
        return (result.ExitCode, string.Concat(result.StandardOutput, result.StandardError));
    }

    private static void AssertScriptContainsAfter(string script, string marker, string expected)
    {
        var markerIndex = script.IndexOf(marker, StringComparison.Ordinal);
        Assert.True(markerIndex >= 0, $"Script did not contain marker '{marker}'.");
        var expectedIndex = script.IndexOf(expected, markerIndex, StringComparison.Ordinal);
        Assert.True(expectedIndex >= 0, $"Script should contain '{expected}' after '{marker}'.");
    }

    private static string ReadManifestIdentityProperty(string manifestPath, string propertyName)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
        return document.RootElement.GetProperty("identity").GetProperty(propertyName).GetString() ?? string.Empty;
    }

    private static bool IsGitSubmoduleOrStatusCommand(ProcessRequest request)
    {
        if (!Path.GetFileNameWithoutExtension(request.FilePath).Equals("git", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return request.Arguments.Contains("submodule", StringComparer.Ordinal)
            || request.Arguments.Contains("status", StringComparer.Ordinal);
    }

    private static string SnapshotSelectedSource(FakeSidecarEnsureRepo repo)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var relativePath in new[] { "package.json", "bun.lock", "packages/cli/package.json", "packages/cli/script/build.ts" })
        {
            hash.AppendData(Encoding.UTF8.GetBytes(relativePath));
            hash.AppendData(File.ReadAllBytes(Path.Combine(repo.UpstreamRoot, relativePath.Replace('/', Path.DirectorySeparatorChar))));
        }

        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private static void ReplaceUnrelatedArchivePayload(string archivePath)
    {
        var bytes = File.ReadAllBytes(archivePath);
        var source = "archive-unrelated-original"u8;
        var replacement = "archive-unrelated-replaced"u8;
        Assert.Equal(source.Length, replacement.Length);
        var index = bytes.AsSpan().IndexOf(source);
        Assert.True(index >= 0);
        replacement.CopyTo(bytes.AsSpan(index));
        File.WriteAllBytes(archivePath, bytes);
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

    private static void InstallProgramTestHooks(RecordingSidecarEnsureProcessRunner fakeRunner)
    {
        Program.ProcessRunnerForTesting = fakeRunner.RunAsync;
        Program.ExactGitObjectReaderForTesting = fakeRunner.ReadExactGitObjectAsync;
        Program.IsWindowsHostForTesting = () => true;
        Program.WindowsRootForTesting = () => fakeRunner.Repo.WindowsRoot;
        Program.WslExecutableExistsForTesting = path => string.Equals(path, fakeRunner.Repo.WslPath, StringComparison.OrdinalIgnoreCase);
    }

    private static void ResetProgramTestHooks()
    {
        Program.ProcessRunnerForTesting = null;
        Program.ExactGitObjectReaderForTesting = null;
        Program.BeforeNormalizedArchiveValidationForTesting = null;
        Program.AfterNormalizedArchiveValidationForTesting = null;
        Program.CurrentRuntimeIdentifierForTesting = null;
        Program.IsWindowsHostForTesting = null;
        Program.TempPathForTesting = null;
        Program.WindowsRootForTesting = null;
        Program.WslExecutableExistsForTesting = null;
    }

    private static void AssertWslHostEnvironment(ProcessRequest request)
    {
        Assert.True(request.ClearEnvironment);
        Assert.True(request.RedirectStandardInput);
        var environment = Assert.IsAssignableFrom<IReadOnlyDictionary<string, string>>(request.Environment);
        Assert.DoesNotContain(environment, pair => pair.Key.StartsWith("OPENCODE_", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(environment, pair => string.Equals(pair.Key, "WSLENV", StringComparison.OrdinalIgnoreCase));
    }

    private static void AssertAllowedHostEnvironment(ProcessRequest request, string expectedWorkingDirectory, IReadOnlyDictionary<string, string?> expectedEnvironment)
    {
        AssertWslHostEnvironment(request);
        Assert.Equal(expectedWorkingDirectory, request.WorkingDirectory);
        var environment = request.Environment!;
        foreach (var name in new[] { "SystemRoot", "WINDIR", "ComSpec", "TEMP", "TMP" })
        {
            Assert.True(environment.TryGetValue(name, out var value), $"Missing WSL host environment variable '{name}'.");
            Assert.Equal(expectedEnvironment[name], value);
        }
    }

    private static bool IsGitArchiveCommand(ProcessRequest request)
    {
        return Path.GetFileNameWithoutExtension(request.FilePath).Equals("git", StringComparison.OrdinalIgnoreCase)
            && request.Arguments.Contains("archive", StringComparer.Ordinal);
    }

    private static IEnumerable<string> ExtractShellScripts(IReadOnlyList<string> arguments)
    {
        return ExtractShellInvocations(arguments).Select(static invocation => invocation.Script);
    }

    private static IEnumerable<(string Shell, string Script)> ExtractShellInvocations(IReadOnlyList<string> arguments)
    {
        for (var index = 0; index < arguments.Count - 1; index++)
        {
            if (string.Equals(arguments[index], "-lc", StringComparison.Ordinal))
            {
                yield return (index > 0 ? arguments[index - 1] : string.Empty, arguments[index + 1]);
            }
        }
    }

    private static void AssertBuildScriptPrependsResolvedBunDirectoryToPath(string script)
    {
        var bunDirIndex = script.IndexOf("bun_dir=${2%/*}", StringComparison.Ordinal);
        var pathIndex = script.IndexOf("PATH=\"$bun_dir${PATH:+:$PATH}\"", StringComparison.Ordinal);
        var exportIndex = script.IndexOf("export PATH", StringComparison.Ordinal);
        var buildIndex = script.IndexOf("\"$2\" run build", StringComparison.Ordinal);

        Assert.True(bunDirIndex >= 0, script);
        Assert.True(pathIndex > bunDirIndex, script);
        Assert.True(exportIndex > pathIndex, script);
        Assert.True(buildIndex > exportIndex, script);
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        var offset = 0;
        while ((offset = text.IndexOf(value, offset, StringComparison.Ordinal)) >= 0)
        {
            count++;
            offset += value.Length;
        }

        return count;
    }

    private static void AssertPersistedFilesExclude(string directory, params string[] sentinels)
    {
        foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
        {
            var content = File.ReadAllText(file);
            Assert.All(sentinels, sentinel => Assert.DoesNotContain(sentinel, content, StringComparison.Ordinal));
        }
    }

    private static string ResolveRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "TurnInlay.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Unable to resolve repository root for sidecar ensure tests.");
    }

    private sealed class FakeSidecarEnsureRepo : IDisposable
    {
        private FakeSidecarEnsureRepo(string root)
        {
            Root = root;
            WindowsRoot = Path.Combine(root, "Windows");
            WslPath = Path.Combine(WindowsRoot, "System32", "wsl.exe");
        }

        public string Root { get; }

        public string WindowsRoot { get; }

        public string WslPath { get; }

        public string UpstreamRoot => Path.Combine(Root, "upstream", "opencode");

        public string CacheExecutable => Path.Combine(Root, "artifacts", "turninlay-sidecars", "dev", TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion, "linux-x64", "runtimes", "linux-x64", "native", "opencode");

        public byte[] BuiltExecutableBytes { get; } = "#!/bin/sh\nprintf '1.19.5-turninlay.dev\\n'\n"u8.ToArray();

        public static FakeSidecarEnsureRepo Create(string parent, string suffix = "repo")
        {
            var repo = new FakeSidecarEnsureRepo(Path.Combine(parent, suffix));
            Directory.CreateDirectory(repo.Root);
            Directory.CreateDirectory(Path.GetDirectoryName(repo.WslPath)!);
            File.WriteAllText(repo.WslPath, string.Empty);
            File.WriteAllText(Path.Combine(repo.Root, "TurnInlay.sln"), string.Empty);
            WriteText(Path.Combine(repo.Root, "tools", "TurnInlay.SidecarEnsure", "Program.cs"), "sidecar ensure source");
            WriteText(Path.Combine(repo.Root, "tools", "TurnInlay.SidecarEnsure", "BunBuildInputNormalizer.cs"), "normalizer source");
            WriteText(Path.Combine(repo.Root, "tools", "TurnInlay.SidecarEnsure", "TurnInlay.SidecarEnsure.csproj"), "<Project />");
            WriteText(Path.Combine(repo.UpstreamRoot, "package.json"), "{\"name\":\"root\",\"packageManager\":\"bun@1.2.3\"}");
            WriteText(Path.Combine(repo.UpstreamRoot, "bun.lock"), CreateBunLock());
            WriteText(Path.Combine(repo.UpstreamRoot, "packages", "cli", "package.json"), "{\"name\":\"opencode\",\"version\":\"2.5.1\",\"scripts\":{\"build\":\"bun run script/build.ts\"},\"dependencies\":{\"ghostty-web\":\"github:anomalyco/ghostty-web#main\"}}");
            WriteText(Path.Combine(repo.UpstreamRoot, "packages", "cli", "script", "build.ts"), "Bun.spawnSync([\"bun\",\"--version\"]);");
            return repo;
        }

        public void Dispose()
        {
        }

        private static void WriteText(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }

        private static string CreateBunLock() => """
            {
              "lockfileVersion": 1,
              "workspaces": {
                "": { "name": "root" },
                "packages/cli": {
                  "name": "opencode",
                  "dependencies": { "ghostty-web": "github:anomalyco/ghostty-web#main" }
                }
              },
              "packages": {
                "opencode/ghostty-web": [
                  "ghostty-web@github:anomalyco/ghostty-web#20bd361",
                  {},
                  "anomalyco-ghostty-web-20bd361",
                  "sha256-AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA="
                ]
              }
            }
            """;
    }

    private sealed class RecordingSidecarEnsureProcessRunner
    {
        public RecordingSidecarEnsureProcessRunner(FakeSidecarEnsureRepo repo)
        {
            Repo = repo;
        }

        public FakeSidecarEnsureRepo Repo { get; }

        public bool BunAvailable { get; init; } = true;

        public string BunPath { get; init; } = "/usr/local/bin/bun";

        public string OsReleaseId { get; init; } = "ubuntu";

        public string? FailOsReleaseOutput { get; init; }

        public string CacheHome { get; init; } = "/home/test/.cache";

        public string PathFileSystemType { get; init; } = "ext2";

        public string? FailPathProofOutput { get; init; }

        public bool FailPathProofOutputTruncated { get; init; }

        public List<ProcessRequest> Requests { get; } = [];

        public List<ProcessRequest> WslRequests { get; } = [];

        public int InstallCommandCount { get; private set; }

        public int BuildCommandCount { get; private set; }

        public int BuildCopyCount { get; private set; }

        public int TransientBuildFailuresBeforeSuccess { get; init; }

        public TrackedArchiveVariant ArchiveVariant { get; init; }

        public int PrepareVerificationCount { get; private set; }

        public int BunProbeCount { get; private set; }

        public List<string> PreparedWorkspaceRoots { get; } = [];

        public IReadOnlyDictionary<string, byte[]> PreparedSourceFiles => preparedSourceFiles;

        public UnixFileMode PreparedGlobalHeaderMode { get; private set; }

        public DateTimeOffset PreparedGlobalHeaderModificationTime { get; private set; }

        public string? PreparedGlobalHeaderUserName { get; private set; }

        public string? PreparedGlobalHeaderGroupName { get; private set; }

        private readonly Dictionary<string, byte[]> preparedSourceFiles = new(StringComparer.Ordinal);

        public void SeedStalePreparedSource()
        {
            preparedSourceFiles["bun.lock"] = "stale-mixed-bytes"u8.ToArray();
        }

        public Task<byte[]> ReadExactGitObjectAsync(ProcessRequest request, string relativePath)
        {
            Assert.Equal("cat-file", request.Arguments[0]);
            Assert.Equal("blob", request.Arguments[1]);
            Assert.Equal($"{TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit}:{relativePath}", request.Arguments[2]);
            return Task.FromResult(File.ReadAllBytes(Path.Combine(Repo.UpstreamRoot, relativePath.Replace('/', Path.DirectorySeparatorChar))));
        }

        public Task<ProcessResult> RunAsync(ProcessRequest request)
        {
            Requests.Add(request);
            if (string.Equals(request.FilePath, Repo.WslPath, StringComparison.OrdinalIgnoreCase))
            {
                WslRequests.Add(request);
                return Task.FromResult(HandleWsl(request));
            }

            if (Path.GetFileNameWithoutExtension(request.FilePath).Equals("git", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(HandleGit(request));
            }

            return Task.FromResult(new ProcessResult(0, string.Empty, string.Empty));
        }

        private ProcessResult HandleGit(ProcessRequest request)
        {
            if (request.Arguments.SequenceEqual(["rev-parse", "--show-toplevel"], StringComparer.Ordinal))
            {
                return Success(Repo.Root);
            }

            if (request.Arguments.SequenceEqual(["rev-parse", "HEAD:upstream/opencode"], StringComparer.Ordinal)
                || request.Arguments.SequenceEqual(["rev-parse", "HEAD"], StringComparer.Ordinal))
            {
                return Success(TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit);
            }

            if (request.Arguments.SequenceEqual(["status", "--porcelain", "--untracked-files=no"], StringComparer.Ordinal)
                || request.Arguments.Contains("submodule", StringComparer.Ordinal))
            {
                return Success(string.Empty);
            }

            if (request.Arguments.Contains("archive", StringComparer.Ordinal))
            {
                var outputIndex = Array.IndexOf(request.Arguments.ToArray(), "--output");
                var archivePath = request.Arguments[outputIndex + 1];
                WriteTrackedSourceArchive(archivePath);
                return Success(string.Empty);
            }

            return Success(string.Empty);
        }

        private ProcessResult HandleWsl(ProcessRequest request)
        {
            AssertWslHostEnvironment(request);

            if (request.Arguments.SequenceEqual(["--list", "--verbose"], StringComparer.Ordinal))
            {
                return Success("  NAME STATE VERSION\n* Ubuntu Running 2\n");
            }

            if (request.Arguments.Contains("id", StringComparer.Ordinal) && request.Arguments.Contains("-u", StringComparer.Ordinal))
            {
                return Success("1000\n");
            }

            var script = ExtractShellScripts(request.Arguments).FirstOrDefault() ?? string.Empty;
            if (script.Contains("/etc/os-release", StringComparison.Ordinal))
            {
                if (FailOsReleaseOutput is not null)
                {
                    return new ProcessResult(29, string.Empty, FailOsReleaseOutput);
                }
                return Success(OsReleaseId + "\n");
            }

            if (script.Contains("XDG_CACHE_HOME", StringComparison.Ordinal) && script.Contains("printf '%s'", StringComparison.Ordinal))
            {
                return Success(CacheHome + "\n");
            }

            if (script.Contains("stat -f -c %T", StringComparison.Ordinal))
            {
                if (FailPathProofOutput is not null)
                {
                    return new ProcessResult(7, string.Empty, FailPathProofOutput, StandardErrorTruncated: FailPathProofOutputTruncated);
                }

                var marker = Array.IndexOf(request.Arguments.ToArray(), "turninlay-managed-wsl-path-proof");
                Assert.True(marker >= 0);
                var path = request.Arguments[marker + 1];
                if (PathFileSystemType is "9p" or "fuseblk")
                {
                    return new ProcessResult(6, string.Empty, $"rejected {path} on {PathFileSystemType}");
                }

                return Success(path + "\n" + PathFileSystemType);
            }

            if (script.Contains("command -v bun", StringComparison.Ordinal))
            {
                Assert.True(PrepareVerificationCount > 0, "Bun was probed before normalized WSL materialization verification.");
                BunProbeCount++;
                return BunAvailable ? Success(BunPath + "\n1.2.3\n") : new ProcessResult(127, string.Empty, "missing required WSL-side build tool: bun\n");
            }

            if (request.Arguments.Contains("wslpath", StringComparer.Ordinal))
            {
                return Success(request.Arguments[^1] + "\n");
            }

            if (script.Contains("tar --no-same-owner --no-same-permissions -xf \"$archive_copy\" -C \"$source.tmp\"", StringComparison.Ordinal))
            {
                if (!ValidatePreparedArchive(request))
                {
                    return new ProcessResult(7, string.Empty, "tracked source archive hash mismatch after validation");
                }
                PrepareVerificationCount++;
                return Success(string.Empty);
            }

            if (request.Arguments.Any(static argument => string.Equals(argument, "bun", StringComparison.Ordinal) || argument.EndsWith("/bun", StringComparison.Ordinal))
                && request.Arguments.Contains("install", StringComparer.Ordinal))
            {
                Assert.True(PrepareVerificationCount > 0, "Bun install ran before normalized WSL materialization verification.");
                Assert.Equal(["install", "--frozen-lockfile", "--ignore-scripts"], request.Arguments.TakeLast(3));
                InstallCommandCount++;
                return Success(string.Empty);
            }

            if (script.Contains("run build", StringComparison.Ordinal))
            {
                BuildCommandCount++;
                if (BuildCommandCount <= TransientBuildFailuresBeforeSuccess)
                {
                    return new ProcessResult(1, string.Empty, "error GET https://api.github.com/repos/anomalyco/ghostty-web/tarball/main - 504\nerror ghostty-web@github:anomalyco/ghostty-web#main failed to resolve\n");
                }

                if (!BuildScriptPrependsResolvedBunDirectoryToPath(script))
                {
                    return new ProcessResult(127, string.Empty, "/usr/bin/bash: line 1: bun: command not found\n");
                }

                return Success(string.Empty);
            }

            if (request.Arguments.Contains("--version", StringComparer.Ordinal))
            {
                return Success(TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion + "\n");
            }

            if (script.Contains("install -m 755", StringComparison.Ordinal))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Repo.CacheExecutable)!);
                File.WriteAllBytes(Repo.CacheExecutable, Repo.BuiltExecutableBytes);
                BuildCopyCount++;
                return Success(string.Empty);
            }

            return Success(string.Empty);
        }

        private static ProcessResult Success(string output)
        {
            return new ProcessResult(0, output, string.Empty);
        }

        private static bool BuildScriptPrependsResolvedBunDirectoryToPath(string script)
        {
            var bunDirIndex = script.IndexOf("bun_dir=${2%/*}", StringComparison.Ordinal);
            var pathIndex = script.IndexOf("PATH=\"$bun_dir${PATH:+:$PATH}\"", StringComparison.Ordinal);
            var exportIndex = script.IndexOf("export PATH", StringComparison.Ordinal);
            var buildIndex = script.IndexOf("\"$2\" run build", StringComparison.Ordinal);

            return bunDirIndex >= 0 && pathIndex > bunDirIndex && exportIndex > pathIndex && buildIndex > exportIndex;
        }

        private void WriteTrackedSourceArchive(string archivePath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(archivePath)!);
            using var output = File.Create(archivePath);
            Program.WriteGitArchiveGlobalHeader(
                output,
                TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit,
                new ArchivePaxHeader(
                    "pax_global_header",
                    TarEntryType.GlobalExtendedAttributes,
                    TarEntryFormat.Pax,
                    RealGitGlobalHeaderMode,
                    RealGitGlobalHeaderModificationTime,
                    123,
                    456,
                    "source-user",
                    "source-group",
                    string.Empty,
                    7,
                    8,
                    [new KeyValuePair<string, string>("comment", TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit)]));
            using var writer = new TarWriter(output, leaveOpen: false);
            WriteTarEntry(writer, "package.json", File.ReadAllBytes(Path.Combine(Repo.UpstreamRoot, "package.json")));
            if (ArchiveVariant == TrackedArchiveVariant.NonRegularProofEntry)
            {
                writer.WriteEntry(new UstarTarEntry(TarEntryType.Directory, "bun.lock"));
            }
            else if (ArchiveVariant != TrackedArchiveVariant.MissingProofEntry)
            {
                var lockBytes = ArchiveVariant == TrackedArchiveVariant.SourceDrift
                    ? "source-drift"u8.ToArray()
                    : File.ReadAllBytes(Path.Combine(Repo.UpstreamRoot, "bun.lock"));
                WriteTarEntry(writer, "bun.lock", lockBytes);
                if (ArchiveVariant == TrackedArchiveVariant.DuplicateProofEntry)
                {
                    WriteTarEntry(writer, "bun.lock", lockBytes);
                }
            }
            WriteTarEntry(writer, "packages/cli/package.json", File.ReadAllBytes(Path.Combine(Repo.UpstreamRoot, "packages", "cli", "package.json")));
            WriteTarEntry(writer, "packages/cli/script/build.ts", File.ReadAllBytes(Path.Combine(Repo.UpstreamRoot, "packages", "cli", "script", "build.ts")));
            WriteTarEntry(writer, "packages/console/README.txt", "archive-unrelated-original"u8.ToArray());
        }

        private static void WriteTarEntry(TarWriter writer, string name, byte[] bytes)
        {
            using var input = new MemoryStream(bytes);
            writer.WriteEntry(new UstarTarEntry(TarEntryType.RegularFile, name)
            {
                DataStream = input,
                Mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead,
            });
        }

        private bool ValidatePreparedArchive(ProcessRequest request)
        {
            var marker = Array.IndexOf(request.Arguments.ToArray(), "turninlay-managed-wsl-prepare");
            Assert.True(marker >= 0);
            PreparedWorkspaceRoots.Add(request.Arguments[marker + 1]);
            var archivePath = request.Arguments[marker + 4];
            if (!string.Equals(
                    request.Arguments[marker + 5],
                    Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(archivePath))),
                    StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            var expectedHashes = new Dictionary<string, string>(StringComparer.Ordinal);
            for (var index = marker + 6; index < request.Arguments.Count; index += 2)
            {
                expectedHashes.Add(request.Arguments[index], request.Arguments[index + 1]);
            }

            preparedSourceFiles.Clear();
            using var archive = File.OpenRead(archivePath);
            using var reader = new TarReader(archive, leaveOpen: false);
            TarEntry? entry;
            while ((entry = reader.GetNextEntry(copyData: true)) is not null)
            {
                if (entry.EntryType == TarEntryType.GlobalExtendedAttributes)
                {
                    var global = Assert.IsType<PaxGlobalExtendedAttributesTarEntry>(entry);
                    PreparedGlobalHeaderMode = entry.Mode;
                    PreparedGlobalHeaderModificationTime = entry.ModificationTime;
                    PreparedGlobalHeaderUserName = global.UserName;
                    PreparedGlobalHeaderGroupName = global.GroupName;
                    continue;
                }

                if (!expectedHashes.ContainsKey(entry.Name))
                {
                    continue;
                }

                Assert.True(entry.EntryType is TarEntryType.RegularFile or TarEntryType.V7RegularFile or TarEntryType.ContiguousFile);
                using var bytes = new MemoryStream();
                entry.DataStream!.CopyTo(bytes);
                var content = bytes.ToArray();
                Assert.Equal(expectedHashes[entry.Name], Convert.ToHexStringLower(SHA256.HashData(content)));
                preparedSourceFiles.Add(entry.Name, content);
            }

            Assert.Equal(expectedHashes.Keys.OrderBy(static path => path), preparedSourceFiles.Keys.OrderBy(static path => path));
            return true;
        }
    }

    private enum TrackedArchiveVariant
    {
        Normal,
        SourceDrift,
        DuplicateProofEntry,
        MissingProofEntry,
        NonRegularProofEntry,
    }
}
