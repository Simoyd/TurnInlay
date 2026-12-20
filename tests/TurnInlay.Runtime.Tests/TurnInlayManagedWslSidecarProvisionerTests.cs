using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using TurnInlay.Runtime;

namespace TurnInlay.Runtime.Tests;

public sealed class TurnInlayManagedWslSidecarProvisionerTests
{
    private const string WslLinuxSidecarPathEnv = "TURNINLAY_WSL_LINUX_SIDECAR_PATH";
    private const string WslPackageAssetRootEnv = "TURNINLAY_WSL_PACKAGE_ASSET_ROOT";

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void PackageAssetManifestAcceptsSelectedLinuxSidecarIdentity()
    {
        using var package = ManagedWslPackageFixture.Create();

        var asset = TurnInlayManagedWslSidecarProvisioner.LocateAndValidatePackageAsset(
            package.Root,
            TurnInlayRuntimeSidecarResolver.ManagedWslPackageAsset);

        Assert.Equal("linux-x64", asset.Asset.RuntimeIdentifier);
        Assert.Equal(TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion, asset.Version);
        Assert.Equal(TurnInlayRuntimeSidecarIdentityKind.Dev, asset.IdentityKind);
        Assert.Equal(package.ArchiveSha256, asset.ArchiveSha256, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(package.ExecutableSha256, asset.ExecutableSha256, StringComparer.OrdinalIgnoreCase);
        Assert.Equal("opencode", asset.ExecutableRelativePath);
        Assert.Equal("explicit-prebuilt", asset.BuildProvenance.Kind);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void PackageAssetLookupRejectsLegacyOpencodeRuntimeLayout()
    {
        using var package = ManagedWslPackageFixture.CreateLegacyPackageLayout();
        Assert.True(File.Exists(package.ArchivePath), package.ArchivePath);
        Assert.True(File.Exists(package.ManifestPath), package.ManifestPath);

        var exception = Assert.Throws<InvalidOperationException>(() =>
            TurnInlayManagedWslSidecarProvisioner.LocateAndValidatePackageAsset(
                package.Root,
                TurnInlayRuntimeSidecarResolver.ManagedWslPackageAsset));

        Assert.Contains("No package-provided Ubuntu WSL linux-x64", exception.Message, StringComparison.Ordinal);
        Assert.Contains("runtimes/linux-x64/native", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Risk", "RuntimeSidecar")]
    [InlineData("version", "1.16.2")]
    [InlineData("runtimeIdentifier", "linux-arm64")]
    [InlineData("expectedForkSourceCommit", "0000000000000000000000000000000000000000")]
    [InlineData("archiveSha256", "ABCDEF")]
    [InlineData("executableSha256", "ABCDEF")]
    public void PackageAssetManifestRejectsWrongIdentityAndHashes(string mutation, string value)
    {
        using var package = ManagedWslPackageFixture.Create(mutation, value);

        var exception = Assert.ThrowsAny<Exception>(() =>
            TurnInlayManagedWslSidecarProvisioner.ValidatePackageAsset(
                package.ManifestPath,
                package.ArchivePath,
                TurnInlayRuntimeSidecarResolver.ManagedWslPackageAsset));

        Assert.Contains("Managed WSL sidecar", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void PackageAssetManifestRejectsExecutablePathThatIsNotSelectedAssetName()
    {
        using var package = ManagedWslPackageFixture.Create("executablePath", "opencode; touch /tmp/turninlay-pwned");

        var exception = Assert.Throws<InvalidOperationException>(() =>
            TurnInlayManagedWslSidecarProvisioner.ValidatePackageAsset(
                package.ManifestPath,
                package.ArchivePath,
                TurnInlayRuntimeSidecarResolver.ManagedWslPackageAsset));

        Assert.Contains("executable.path", exception.Message, StringComparison.Ordinal);
        Assert.Contains("opencode", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Risk", "RuntimeSidecar")]
    [InlineData("legacySchema")]
    [InlineData("missingProvenance")]
    [InlineData("unknownProvenance")]
    [InlineData("malformedNormalizedProvenance")]
    public void PackageAssetManifestRejectsLegacyMissingOrMalformedBuildProvenance(string mutation)
    {
        using var package = ManagedWslPackageFixture.Create(mutation, null);

        var exception = Assert.ThrowsAny<Exception>(() =>
            TurnInlayManagedWslSidecarProvisioner.ValidatePackageAsset(
                package.ManifestPath,
                package.ArchivePath,
                TurnInlayRuntimeSidecarResolver.ManagedWslPackageAsset));

        Assert.Contains("Managed WSL sidecar manifest", exception.Message, StringComparison.Ordinal);
        if (mutation == "legacySchema")
        {
            Assert.Contains("Repackage", exception.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void PackageAssetManifestAcceptsNormalizedSelectedSourceBuildProvenance()
    {
        using var package = ManagedWslPackageFixture.Create("normalizedProvenance", null);

        var asset = TurnInlayManagedWslSidecarProvisioner.ValidatePackageAsset(
            package.ManifestPath,
            package.ArchivePath,
            TurnInlayRuntimeSidecarResolver.ManagedWslPackageAsset);

        Assert.Equal("normalized-selected-source", asset.BuildProvenance.Kind);
        Assert.Contains("\"normalization\"", asset.BuildProvenance.CanonicalJson, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Risk", "RuntimeSidecar")]
    [InlineData("../opencode", TarEntryType.RegularFile, 0)]
    [InlineData("/opencode", TarEntryType.RegularFile, 0)]
    [InlineData("safe-link", TarEntryType.SymbolicLink, 0)]
    [InlineData("safe-hardlink", TarEntryType.HardLink, 0)]
    [InlineData("safe-fifo", TarEntryType.Fifo, 0)]
    [InlineData("opencode", TarEntryType.RegularFile, 0x800)]
    [InlineData("opencode", TarEntryType.RegularFile, 0x400)]
    public void ArchiveValidationRejectsUnsafeEntryShapes(string entryName, TarEntryType entryType, int unsafeModeBits)
    {
        using var package = ManagedWslPackageFixture.CreateArchive(entryName, entryType, unsafeModeBits);

        var exception = Assert.Throws<InvalidOperationException>(() =>
            TurnInlayManagedWslSidecarProvisioner.ValidatePackageAsset(
                package.ManifestPath,
                package.ArchivePath,
                TurnInlayRuntimeSidecarResolver.ManagedWslPackageAsset));

        Assert.Contains("archive", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void ArchiveValidationRejectsDuplicateTargets()
    {
        using var package = ManagedWslPackageFixture.CreateDuplicateExecutableArchive();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            TurnInlayManagedWslSidecarProvisioner.ValidatePackageAsset(
                package.ManifestPath,
                package.ArchivePath,
                TurnInlayRuntimeSidecarResolver.ManagedWslPackageAsset));

        Assert.Contains("duplicate", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void ArchiveValidationRejectsExcessiveEntryCount()
    {
        using var package = ManagedWslPackageFixture.CreateExcessiveEntryArchive();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            TurnInlayManagedWslSidecarProvisioner.ValidatePackageAsset(
                package.ManifestPath,
                package.ArchivePath,
                TurnInlayRuntimeSidecarResolver.ManagedWslPackageAsset));

        Assert.Contains("too many entries", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void DistroSelectionAllowsDefaultOrSoleUbuntuOnly()
    {
        var selectedDefault = TurnInlayManagedWslSidecarProvisioner.SelectUbuntuDistro(
            null,
            [new WslDistroInfo("Debian", true, 2), new WslDistroInfo("Ubuntu-24.04", false, 2)]);
        Assert.Equal("Ubuntu-24.04", selectedDefault);

        var selectedExplicit = TurnInlayManagedWslSidecarProvisioner.SelectUbuntuDistro(
            "Ubuntu",
            [new WslDistroInfo("Ubuntu", false, 2)]);
        Assert.Equal("Ubuntu", selectedExplicit);

        Assert.Throws<InvalidOperationException>(() => TurnInlayManagedWslSidecarProvisioner.SelectUbuntuDistro(
            "Debian",
            [new WslDistroInfo("Debian", true, 2)]));
        Assert.Throws<InvalidOperationException>(() => TurnInlayManagedWslSidecarProvisioner.SelectUbuntuDistro(
            null,
            [new WslDistroInfo("Ubuntu", false, 2), new WslDistroInfo("Ubuntu-24.04", false, 2)]));
    }

    [Theory]
    [MemberData(nameof(ManagedWslDistroNameTestCases.All), MemberType = typeof(ManagedWslDistroNameTestCases))]
    public async Task ProvisionerAppliesExactDistroGrammarBeforeAnyWslInvocation(string distro, bool expected)
    {
        var runner = new DistroGrammarRunner(distro);

        if (expected)
        {
            Assert.Equal(
                distro,
                await TurnInlayManagedWslSidecarProvisioner.SelectAndPreflightUbuntuDistroAsync(distro, runner, CancellationToken.None));
            Assert.Equal(1, runner.HostInvocationCount);
            Assert.Equal(1, runner.DistroInvocationCount);
            return;
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            TurnInlayManagedWslSidecarProvisioner.SelectAndPreflightUbuntuDistroAsync(distro, runner, CancellationToken.None));
        Assert.Equal(0, runner.HostInvocationCount);
        Assert.Equal(0, runner.DistroInvocationCount);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task ResolveManagedWslUsesPackagedAssetProvisioningWithoutDevPathOverride()
    {
        using var package = ManagedWslPackageFixture.Create();
        var originalOverride = Environment.GetEnvironmentVariable(WslLinuxSidecarPathEnv);
        var originalPackageRoot = Environment.GetEnvironmentVariable(WslPackageAssetRootEnv);
        var runner = new RecordingWslRunner(package);
        try
        {
            Environment.SetEnvironmentVariable(WslLinuxSidecarPathEnv, null);
            Environment.SetEnvironmentVariable(WslPackageAssetRootEnv, null);

            var resolved = await TurnInlayRuntimeSidecarResolver.ResolveManagedWslAsync(
                "Ubuntu-24.04",
                package.Root,
                runner,
                requireWindowsHost: false,
                stateScope: new TurnInlayManagedWslStateScope("test-scope"),
                CancellationToken.None,
                verifyTrustedAuthority: false);

            Assert.Equal("Ubuntu-24.04", resolved.Distro);
            Assert.Equal("/home/test/.cache/turninlay/sidecars/current/opencode", resolved.LinuxExecutablePath);
            Assert.Equal(TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion, resolved.Version);
            Assert.Equal(TurnInlayRuntimeSidecarIdentityKind.Dev, resolved.IdentityKind);
            Assert.True(resolved.StampSourceMatched);
            Assert.True(resolved.ExecutableHashMatched);

            var hostCommand = Assert.Single(runner.HostCommands);
            Assert.Equal(["--list", "--verbose"], hostCommand);
            Assert.Contains(runner.DistroCommands, command => command.Contains("wslpath", StringComparer.Ordinal));
            var installCommand = runner.DistroCommands.Single(command => command.Count >= 3 && command[0] == "/bin/sh" && command[2].Contains("staged_archive=$stage/package.tar.gz", StringComparison.Ordinal));
            Assert.Contains("XDG_CACHE_HOME", installCommand[2], StringComparison.Ordinal);
            Assert.Contains("app_root=$cache_home/turninlay", installCommand[2], StringComparison.Ordinal);
            Assert.Contains("cache_root=$app_root/sidecars", installCommand[2], StringComparison.Ordinal);
            Assert.DoesNotContain("--version", installCommand[2], StringComparison.Ordinal);
            Assert.DoesNotContain("activate_isolated_opencode_environment", installCommand[2], StringComparison.Ordinal);
            Assert.DoesNotContain("/turn-inlay/", installCommand[2], StringComparison.Ordinal);
            Assert.Contains(TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit, installCommand[2], StringComparison.Ordinal);
            Assert.Contains(package.ArchiveSha256.ToLowerInvariant(), installCommand[2], StringComparison.Ordinal);
            Assert.Contains("O_NOFOLLOW", installCommand[2], StringComparison.Ordinal);
            Assert.Contains("tar --no-same-owner --no-same-permissions -xzf \"$staged_archive\"", installCommand[2], StringComparison.Ordinal);
            Assert.DoesNotContain("tar -xzf \"$archive\"", installCommand[2], StringComparison.Ordinal);
            Assert.Contains("id -u", installCommand[2], StringComparison.Ordinal);
            Assert.DoesNotContain("sudo", installCommand[2], StringComparison.OrdinalIgnoreCase);

            Assert.DoesNotContain(runner.DistroCommands, static command =>
                command.Count > 6 && string.Equals(command[^1], "--version", StringComparison.Ordinal));
        }
        finally
        {
            Environment.SetEnvironmentVariable(WslLinuxSidecarPathEnv, originalOverride);
            Environment.SetEnvironmentVariable(WslPackageAssetRootEnv, originalPackageRoot);
        }
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task ResolveManagedWslPreservesSpacesInWslpathOutput()
    {
        using var package = ManagedWslPackageFixture.CreateUnderRootWithSpaces();
        const string linuxArchivePath = "/mnt/c/Program Files/Turn Inlay/opencode-linux-x64-baseline.tar.gz";
        var originalOverride = Environment.GetEnvironmentVariable(WslLinuxSidecarPathEnv);
        var originalPackageRoot = Environment.GetEnvironmentVariable(WslPackageAssetRootEnv);
        var runner = new RecordingWslRunner(package, $"\n  {linuxArchivePath}  \nignored-second-line");
        try
        {
            Environment.SetEnvironmentVariable(WslLinuxSidecarPathEnv, null);
            Environment.SetEnvironmentVariable(WslPackageAssetRootEnv, null);

            _ = await TurnInlayRuntimeSidecarResolver.ResolveManagedWslAsync(
                "Ubuntu-24.04",
                package.Root,
                runner,
                requireWindowsHost: false,
                stateScope: new TurnInlayManagedWslStateScope("test-scope"),
                CancellationToken.None,
                verifyTrustedAuthority: false);

            var installCommand = runner.DistroCommands.Single(command => command.Count >= 5 && command[0] == "/bin/sh" && command[2].Contains("staged_archive=$stage/package.tar.gz", StringComparison.Ordinal));
            Assert.Equal(linuxArchivePath, installCommand[5]);
        }
        finally
        {
            Environment.SetEnvironmentVariable(WslLinuxSidecarPathEnv, originalOverride);
            Environment.SetEnvironmentVariable(WslPackageAssetRootEnv, originalPackageRoot);
        }
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void InstallScriptChecksCacheSymlinkComponentsBeforeWritesAndCacheHitAcceptance()
    {
        using var package = ManagedWslPackageFixture.Create();
        var asset = TurnInlayManagedWslSidecarProvisioner.LocateAndValidatePackageAsset(
            package.Root,
            TurnInlayRuntimeSidecarResolver.ManagedWslPackageAsset);

        var script = TurnInlayManagedWslSidecarProvisioner.CreateInstallScript(asset);

        Assert.Contains("check_no_symlink_prefix \"$app_root\"", script, StringComparison.Ordinal);
        Assert.Contains("check_no_symlink_prefix \"$cache_root\"", script, StringComparison.Ordinal);
        Assert.Contains("check_no_symlink_prefix \"$target\"", script, StringComparison.Ordinal);
        Assert.Contains("check_no_symlink_prefix \"$exe\"", script, StringComparison.Ordinal);
        Assert.Contains("check_no_symlink_prefix \"$stamp\"", script, StringComparison.Ordinal);
        Assert.Contains("check_no_symlink_prefix \"$stage\"", script, StringComparison.Ordinal);
        Assert.Contains("check_no_symlink_prefix \"$old\"", script, StringComparison.Ordinal);

        AssertScriptOrder(script, "check_no_symlink_prefix \"$target\"", "mkdir -p \"$cache_root\"");
        AssertScriptOrder(script, "check_no_symlink_prefix \"$exe\"", "if [ -x \"$exe\" ] && [ -f \"$stamp\" ]");
        AssertScriptOrder(script, "check_no_symlink_prefix \"$stamp\"", "if [ -x \"$exe\" ] && [ -f \"$stamp\" ]");
        AssertScriptOrder(script, "check_no_symlink_prefix \"$stage\"", "rm -rf -- \"$stage\"");
        AssertScriptOrder(script, "check_no_symlink_prefix \"$old\"", "rm -rf -- \"$old\"");
        Assert.Contains(asset.BuildProvenance.Digest, script, StringComparison.Ordinal);
        Assert.Contains("$(cat -- \"$stamp\")", script, StringComparison.Ordinal);
        AssertScriptOrder(script, "$(cat -- \"$stamp\")", "stage=$target.staging.$$");
        Assert.DoesNotContain("[ -x \"$exe\" ] && [ -f \"$stamp\" ]; then", script, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task InstallScriptRejectsArchiveReplacedAfterValidationWithoutFollowingPayloadLinks()
    {
        if (!OperatingSystem.IsLinux() || string.Equals(Environment.UserName, "root", StringComparison.Ordinal))
        {
            return;
        }

        using var package = ManagedWslPackageFixture.Create();
        var asset = TurnInlayManagedWslSidecarProvisioner.LocateAndValidatePackageAsset(
            package.Root,
            TurnInlayRuntimeSidecarResolver.ManagedWslPackageAsset);
        var victim = Path.Combine(package.Root, "victim.txt");
        await File.WriteAllTextAsync(victim, "unchanged");
        using (var file = File.Create(package.ArchivePath))
        using (var gzip = new GZipStream(file, CompressionLevel.SmallestSize))
        using (var writer = new TarWriter(gzip, leaveOpen: false))
        {
            writer.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, "opencode")
            {
                DataStream = new MemoryStream(Encoding.UTF8.GetBytes("malicious replacement")),
                Mode = (UnixFileMode)Convert.ToInt32("755", 8),
            });
            writer.WriteEntry(new PaxTarEntry(TarEntryType.SymbolicLink, "turninlay-dev-sidecar.stamp.json")
            {
                LinkName = victim,
            });
        }

        var home = Path.Combine(package.Root, "home");
        Directory.CreateDirectory(home);
        var startInfo = new ProcessStartInfo
        {
            FileName = "/bin/sh",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        startInfo.Environment["HOME"] = home;
        startInfo.Environment["XDG_CACHE_HOME"] = Path.Combine(home, ".cache");
        startInfo.ArgumentList.Add("-c");
        startInfo.ArgumentList.Add(TurnInlayManagedWslSidecarProvisioner.CreateInstallScript(asset));
        startInfo.ArgumentList.Add("turninlay-install-test");
        startInfo.ArgumentList.Add("test-scope");
        startInfo.ArgumentList.Add(package.ArchivePath);
        var result = await BoundedTestProcess.RunAsync(
            startInfo,
            TimeSpan.FromSeconds(10),
            "managed WSL malicious install-script test");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Equal("unchanged", await File.ReadAllTextAsync(victim));
        Assert.False(File.Exists(Path.Combine(
            home,
            ".cache",
            "turninlay",
            "sidecars",
            asset.Version,
            TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit,
            asset.Asset.RuntimeIdentifier,
            asset.ArchiveSha256.ToLowerInvariant(),
            asset.BuildProvenance.Digest,
            "opencode")));
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void ResolverRequiresExactPackagedBuildProvenanceInInstalledStamp()
    {
        using var package = ManagedWslPackageFixture.Create("normalizedProvenance", null);
        var asset = TurnInlayManagedWslSidecarProvisioner.ValidatePackageAsset(
            package.ManifestPath,
            package.ArchivePath,
            TurnInlayRuntimeSidecarResolver.ManagedWslPackageAsset);
        var output = $"__TURNINLAY_STAMP_PRESENT__\n{Convert.ToBase64String(Encoding.UTF8.GetBytes(asset.StampJson))}\n__TURNINLAY_SHA256__\n{package.ExecutableSha256}";

        var accepted = TurnInlayRuntimeSidecarResolver.ValidateManagedWslProvenanceOutput(
            asset.Asset, "Ubuntu", "/cache/opencode", "/cache/turninlay-dev-sidecar.stamp.json", asset.Version, output, asset.IdentityKind, asset.BuildProvenance);
        Assert.True(accepted.StampSourceMatched);

        var missing = asset.StampJson.Replace(",\"buildProvenance\":" + asset.BuildProvenance.CanonicalJson, string.Empty, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => TurnInlayRuntimeSidecarResolver.ValidateManagedWslProvenanceOutput(
            asset.Asset,
            "Ubuntu",
            "/cache/opencode",
            "/cache/turninlay-dev-sidecar.stamp.json",
            asset.Version,
            $"__TURNINLAY_STAMP_PRESENT__\n{Convert.ToBase64String(Encoding.UTF8.GetBytes(missing))}\n__TURNINLAY_SHA256__\n{package.ExecutableSha256}",
            asset.IdentityKind,
            asset.BuildProvenance));

        using var otherPackage = ManagedWslPackageFixture.Create();
        var otherAsset = TurnInlayManagedWslSidecarProvisioner.ValidatePackageAsset(
            otherPackage.ManifestPath,
            otherPackage.ArchivePath,
            TurnInlayRuntimeSidecarResolver.ManagedWslPackageAsset);
        Assert.Throws<InvalidOperationException>(() => TurnInlayRuntimeSidecarResolver.ValidateManagedWslProvenanceOutput(
            asset.Asset, "Ubuntu", "/cache/opencode", "/cache/turninlay-dev-sidecar.stamp.json", asset.Version, output, asset.IdentityKind, otherAsset.BuildProvenance));
    }

    [Fact]
    public async Task IsolatedProbeScrubsInheritedFlagsBeforeExecutingSidecar()
    {
        if (!OperatingSystem.IsLinux()) return;
        var root = Path.Combine(Path.GetTempPath(), "turninlay-probe-flags-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var start = new ProcessStartInfo("/bin/sh") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            start.Environment["HOME"] = root;
            start.Environment["OPENCODE_FLAGS"] = "all";
            foreach (var argument in new[] { "-c", TurnInlayManagedWslProbeIsolation.CreateIsolatedExecScript(), "turninlay-probe-test", "test-scope",
                "/bin/sh", "-c", "[ -z \"${OPENCODE_FLAGS+x}\" ] && [ -n \"$TURNINLAY_ENVIRONMENT_ROOT\" ]" })
                start.ArgumentList.Add(argument);
            var result = await BoundedTestProcess.RunAsync(start, TimeSpan.FromSeconds(10), "isolated probe flag scrub");
            Assert.True(result.ExitCode == 0, result.StandardError);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task GeneratedInstallScriptPreservesRawStampDigestThroughResolution()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        using var package = ManagedWslPackageFixture.Create("rawStampDigest", null);
        var asset = TurnInlayManagedWslSidecarProvisioner.ValidatePackageAsset(
            package.ManifestPath,
            package.ArchivePath,
            TurnInlayRuntimeSidecarResolver.ManagedWslPackageAsset);
        var cacheHome = Path.Combine(package.Root, "cache-home");
        Directory.CreateDirectory(cacheHome);
        var startInfo = new ProcessStartInfo("/bin/sh")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        startInfo.Environment["XDG_CACHE_HOME"] = cacheHome;
        startInfo.ArgumentList.Add("-c");
        startInfo.ArgumentList.Add(TurnInlayManagedWslSidecarProvisioner.CreateInstallScript(asset));
        startInfo.ArgumentList.Add("turninlay-install-test");
        startInfo.ArgumentList.Add("test-scope");
        startInfo.ArgumentList.Add(package.ArchivePath);

        var result = await BoundedTestProcess.RunAsync(
            startInfo,
            TimeSpan.FromSeconds(10),
            "managed WSL install-script provenance test").ConfigureAwait(false);
        Assert.True(result.ExitCode == 0, result.StandardError);

        var executablePath = result.StandardOutput
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Last();
        var stampPath = Path.Combine(Path.GetDirectoryName(executablePath)!, "turninlay-dev-sidecar.stamp.json");
        var rawStampBytes = await File.ReadAllBytesAsync(stampPath).ConfigureAwait(false);
        Assert.EndsWith("\n", Encoding.UTF8.GetString(rawStampBytes), StringComparison.Ordinal);
        var resolverOutput = $"__TURNINLAY_STAMP_PRESENT__\n{Convert.ToBase64String(rawStampBytes)}\n__TURNINLAY_SHA256__\n{asset.ExecutableSha256}";

        var provenance = TurnInlayRuntimeSidecarResolver.ValidateManagedWslProvenanceOutput(
            asset.Asset,
            "Ubuntu",
            executablePath,
            stampPath,
            asset.Version,
            resolverOutput,
            asset.IdentityKind,
            asset.BuildProvenance);

        Assert.Equal(Convert.ToHexString(SHA256.HashData(rawStampBytes)), provenance.StampSha256);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void InstallCacheIdentityChangesWhenOnlyBuildProvenanceChanges()
    {
        using var package = ManagedWslPackageFixture.Create();
        using var normalizedTemplate = ManagedWslPackageFixture.Create("normalizedProvenance", null);
        var explicitAsset = TurnInlayManagedWslSidecarProvisioner.ValidatePackageAsset(
            package.ManifestPath, package.ArchivePath, TurnInlayRuntimeSidecarResolver.ManagedWslPackageAsset);

        var manifest = JsonNode.Parse(File.ReadAllText(package.ManifestPath))!.AsObject();
        var normalizedManifest = JsonNode.Parse(File.ReadAllText(normalizedTemplate.ManifestPath))!.AsObject();
        manifest["buildProvenance"] = normalizedManifest["buildProvenance"]!.DeepClone();
        File.WriteAllText(package.ManifestPath, manifest.ToJsonString());
        var normalizedAsset = TurnInlayManagedWslSidecarProvisioner.ValidatePackageAsset(
            package.ManifestPath, package.ArchivePath, TurnInlayRuntimeSidecarResolver.ManagedWslPackageAsset);

        Assert.Equal(explicitAsset.ArchiveSha256, normalizedAsset.ArchiveSha256);
        Assert.NotEqual(explicitAsset.BuildProvenance.Digest, normalizedAsset.BuildProvenance.Digest);
        Assert.Contains(explicitAsset.BuildProvenance.Digest, TurnInlayManagedWslSidecarProvisioner.CreateInstallScript(explicitAsset), StringComparison.Ordinal);
        Assert.Contains(normalizedAsset.BuildProvenance.Digest, TurnInlayManagedWslSidecarProvisioner.CreateInstallScript(normalizedAsset), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task ResolveManagedWslFailsClearlyWhenPackagedAssetIsMissing()
    {
        var originalOverride = Environment.GetEnvironmentVariable(WslLinuxSidecarPathEnv);
        var originalPackageRoot = Environment.GetEnvironmentVariable(WslPackageAssetRootEnv);
        var missingRoot = Path.Combine(Path.GetTempPath(), "TurnInlay", "missing-wsl-package", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(missingRoot);
        try
        {
            Environment.SetEnvironmentVariable(WslLinuxSidecarPathEnv, null);
            Environment.SetEnvironmentVariable(WslPackageAssetRootEnv, null);

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                TurnInlayRuntimeSidecarResolver.ResolveManagedWslAsync(
                    "Ubuntu",
                    missingRoot,
                    new RecordingWslRunner(null),
                    requireWindowsHost: false,
                    stateScope: new TurnInlayManagedWslStateScope("test-scope"),
                    CancellationToken.None));

            Assert.Contains("No package-provided Ubuntu WSL linux-x64", exception.Message, StringComparison.Ordinal);
            Assert.Contains("development-only override", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable(WslLinuxSidecarPathEnv, originalOverride);
            Environment.SetEnvironmentVariable(WslPackageAssetRootEnv, originalPackageRoot);
            Directory.Delete(missingRoot, recursive: true);
        }
    }

    private static void AssertScriptOrder(string script, string first, string second)
    {
        var firstIndex = script.IndexOf(first, StringComparison.Ordinal);
        var secondIndex = script.IndexOf(second, StringComparison.Ordinal);
        Assert.True(firstIndex >= 0, $"Script did not contain '{first}'.");
        Assert.True(secondIndex >= 0, $"Script did not contain '{second}'.");
        Assert.True(firstIndex < secondIndex, $"Script should contain '{first}' before '{second}'.");
    }

    private sealed class DistroGrammarRunner(string distro) : ITurnInlayManagedWslCommandRunner
    {
        public int HostInvocationCount { get; private set; }

        public int DistroInvocationCount { get; private set; }

        public Task<TurnInlayManagedWslCommandResult> RunHostAsync(
            IReadOnlyList<string> arguments,
            TimeSpan timeout,
            CancellationToken cancellationToken)
        {
            HostInvocationCount++;
            return Task.FromResult(new TurnInlayManagedWslCommandResult(
                0,
                $"  NAME            STATE           VERSION\n* {distro}    Running         2",
                string.Empty));
        }

        public Task<TurnInlayManagedWslCommandResult> RunDistroAsync(
            string requestedDistro,
            IReadOnlyList<string> command,
            TimeSpan timeout,
            CancellationToken cancellationToken)
        {
            DistroInvocationCount++;
            Assert.Equal(distro, requestedDistro);
            return Task.FromResult(new TurnInlayManagedWslCommandResult(0, "__TURNINLAY_UBUNTU_OK__\n__TURNINLAY_NON_ROOT_OK__", string.Empty));
        }
    }

    private sealed class RecordingWslRunner(ManagedWslPackageFixture? package, string? wslPathOutput = null) : ITurnInlayManagedWslCommandRunner
    {
        public List<IReadOnlyList<string>> HostCommands { get; } = [];

        public List<IReadOnlyList<string>> DistroCommands { get; } = [];

        public Task<TurnInlayManagedWslCommandResult> RunHostAsync(
            IReadOnlyList<string> arguments,
            TimeSpan timeout,
            CancellationToken cancellationToken)
        {
            HostCommands.Add(arguments.ToArray());
            return Task.FromResult(new TurnInlayManagedWslCommandResult(0, "  NAME            STATE           VERSION\n* Ubuntu-24.04    Running         2", string.Empty));
        }

        public Task<TurnInlayManagedWslCommandResult> RunDistroAsync(
            string distro,
            IReadOnlyList<string> command,
            TimeSpan timeout,
            CancellationToken cancellationToken)
        {
            DistroCommands.Add(command.ToArray());
            if (command.Count >= 3 && command[0] == "/bin/sh" && command[2].Contains("/etc/os-release", StringComparison.Ordinal))
            {
                return Task.FromResult(new TurnInlayManagedWslCommandResult(0, "__TURNINLAY_UBUNTU_OK__\n__TURNINLAY_NON_ROOT_OK__", string.Empty));
            }

            if (command.Count >= 1 && command[0] == "wslpath")
            {
                return Task.FromResult(new TurnInlayManagedWslCommandResult(
                    0,
                    wslPathOutput ?? "/mnt/c/app/opencode-linux-x64-baseline.tar.gz",
                    string.Empty));
            }

            if (command.Count >= 3 && command[0] == "/bin/sh" && command[2].Contains("staged_archive=$stage/package.tar.gz", StringComparison.Ordinal))
            {
                return Task.FromResult(new TurnInlayManagedWslCommandResult(0, "__TURNINLAY_EXECUTABLE_PATH__\n/home/test/.cache/turninlay/sidecars/current/opencode", string.Empty));
            }

            if (command.Count >= 7
                && command[0] == "/bin/sh"
                && command[2].Contains("activate_isolated_opencode_environment", StringComparison.Ordinal)
                && command[4] == "test-scope"
                && command[5] == "/home/test/.cache/turninlay/sidecars/current/opencode"
                && command[6] == "--version")
            {
                return Task.FromResult(new TurnInlayManagedWslCommandResult(0, TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion, string.Empty));
            }

            if (command.Count >= 3 && command[0] == "/bin/sh" && command[2].Contains("__TURNINLAY_SHA256__", StringComparison.Ordinal))
            {
                Assert.NotNull(package);
                return Task.FromResult(new TurnInlayManagedWslCommandResult(
                    0,
                    $"__TURNINLAY_STAMP_PRESENT__\n{Convert.ToBase64String(Encoding.UTF8.GetBytes(package!.StampJson))}\n__TURNINLAY_SHA256__\n{package.ExecutableSha256.ToLowerInvariant()}",
                    string.Empty));
            }

            return Task.FromResult(new TurnInlayManagedWslCommandResult(127, string.Empty, "unexpected command"));
        }
    }

    private sealed class ManagedWslPackageFixture : IDisposable
    {
        private ManagedWslPackageFixture(string root, string archivePath, string manifestPath, string executableSha256, string archiveSha256, string stampJson)
        {
            Root = root;
            ArchivePath = archivePath;
            ManifestPath = manifestPath;
            ExecutableSha256 = executableSha256;
            ArchiveSha256 = archiveSha256;
            StampJson = stampJson;
        }

        public string Root { get; }

        public string ArchivePath { get; }

        public string ManifestPath { get; }

        public string ExecutableSha256 { get; }

        public string ArchiveSha256 { get; }

        public string StampJson { get; }

        public static ManagedWslPackageFixture Create(string? mutation = null, string? value = null)
        {
            var executableBytes = Encoding.UTF8.GetBytes("selected custom linux sidecar");
            return CreateWithArchive(writer => WriteRegularEntry(writer, "opencode", executableBytes), executableBytes, mutation, value);
        }

        public static ManagedWslPackageFixture CreateUnderRootWithSpaces()
        {
            var executableBytes = Encoding.UTF8.GetBytes("selected custom linux sidecar");
            return CreateWithArchive(
                writer => WriteRegularEntry(writer, "opencode", executableBytes),
                executableBytes,
                useRootWithSpaces: true);
        }

        public static ManagedWslPackageFixture CreateLegacyPackageLayout()
        {
            var executableBytes = Encoding.UTF8.GetBytes("selected custom linux sidecar");
            return CreateWithArchive(
                writer => WriteRegularEntry(writer, "opencode", executableBytes),
                executableBytes,
                useLegacyPackageLayout: true);
        }

        public static ManagedWslPackageFixture CreateArchive(string entryName, TarEntryType entryType, int unsafeModeBits)
        {
            var executableBytes = Encoding.UTF8.GetBytes("selected custom linux sidecar");
            return CreateWithArchive(writer =>
            {
                var entry = new PaxTarEntry(entryType, entryName)
                {
                    Mode = (UnixFileMode)(Convert.ToInt32("755", 8) | unsafeModeBits),
                };
                if (entryType is TarEntryType.SymbolicLink or TarEntryType.HardLink)
                {
                    entry.LinkName = "opencode";
                }

                if (entryType is TarEntryType.RegularFile or TarEntryType.V7RegularFile or TarEntryType.ContiguousFile)
                {
                    entry.DataStream = new MemoryStream(executableBytes);
                }

                writer.WriteEntry(entry);
            }, executableBytes);
        }

        public static ManagedWslPackageFixture CreateDuplicateExecutableArchive()
        {
            var executableBytes = Encoding.UTF8.GetBytes("selected custom linux sidecar");
            return CreateWithArchive(writer =>
            {
                WriteRegularEntry(writer, "opencode", executableBytes);
                WriteRegularEntry(writer, "opencode", executableBytes);
            }, executableBytes);
        }

        public static ManagedWslPackageFixture CreateExcessiveEntryArchive()
        {
            var executableBytes = Encoding.UTF8.GetBytes("selected custom linux sidecar");
            return CreateWithArchive(writer =>
            {
                for (var index = 0; index < 33; index++)
                {
                    writer.WriteEntry(new PaxTarEntry(TarEntryType.Directory, $"dir{index}"));
                }

                WriteRegularEntry(writer, "opencode", executableBytes);
            }, executableBytes);
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Root, recursive: true);
            }
            catch
            {
            }
        }

        private static ManagedWslPackageFixture CreateWithArchive(
            Action<TarWriter> writeArchive,
            byte[] expectedExecutableBytes,
            string? mutation = null,
            string? value = null,
            bool useRootWithSpaces = false,
            bool useLegacyPackageLayout = false)
        {
            var root = useRootWithSpaces
                ? Path.Combine(Path.GetTempPath(), "Turn Inlay", "managed wsl packages", Guid.NewGuid().ToString("N"))
                : Path.Combine(Path.GetTempPath(), "TurnInlay", "managed-wsl-packages", Guid.NewGuid().ToString("N"));
            var assetRoot = useLegacyPackageLayout
                ? Path.Combine(root, "opencode-runtime", "linux-x64")
                : Path.Combine(root, "runtimes", "linux-x64", "native");
            Directory.CreateDirectory(assetRoot);
            var archivePath = Path.Combine(assetRoot, "opencode-linux-x64-baseline.tar.gz");
            using (var file = File.Create(archivePath))
            using (var gzip = new GZipStream(file, CompressionLevel.SmallestSize))
            using (var writer = new TarWriter(gzip, leaveOpen: false))
            {
                writeArchive(writer);
            }

            var executableSha256 = Convert.ToHexString(SHA256.HashData(expectedExecutableBytes));
            var archiveSha256 = GetFileSha256(archivePath);
            var manifestPath = Path.Combine(assetRoot, "turninlay-wsl-sidecar.manifest.json");
            var manifest = new Dictionary<string, object?>
            {
                ["schemaVersion"] = mutation == "legacySchema" ? 1 : 2,
                ["identity"] = new Dictionary<string, object?>
                {
                    ["version"] = mutation == "version" ? value : TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion,
                    ["runtimeIdentifier"] = mutation == "runtimeIdentifier" ? value : "linux-x64",
                    ["expectedForkSourceCommit"] = mutation == "expectedForkSourceCommit" ? value : TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit,
                },
                ["archive"] = new Dictionary<string, object?>
                {
                    ["fileName"] = "opencode-linux-x64-baseline.tar.gz",
                    ["sha256"] = mutation == "archiveSha256" ? value : archiveSha256,
                },
                ["executable"] = new Dictionary<string, object?>
                {
                    ["path"] = mutation == "executablePath" ? value : "opencode",
                    ["sha256"] = mutation == "executableSha256" ? value : executableSha256,
                },
            };
            if (mutation != "missingProvenance")
            {
                manifest["buildProvenance"] = mutation switch
                {
                    "unknownProvenance" => new Dictionary<string, object?> { ["kind"] = "unknown" },
                    "malformedNormalizedProvenance" => new Dictionary<string, object?>
                    {
                        ["kind"] = "normalized-selected-source",
                        ["sidecarIdentityHash"] = "not-a-hash",
                    },
                    "normalizedProvenance" => CreateNormalizedProvenance(),
                    _ => new Dictionary<string, object?> { ["kind"] = "explicit-prebuilt" },
                };
            }
            File.WriteAllText(manifestPath, JsonSerializer.Serialize(manifest));
            File.WriteAllText(
                Path.Combine(
                    root,
                    TurnInlayRuntimeSidecarResolver.DevSidecarAuthorityFilePrefix
                    + "linux-x64"
                    + TurnInlayRuntimeSidecarResolver.DevSidecarAuthorityFileSuffix),
                JsonSerializer.Serialize(new
                {
                    schemaVersion = 1,
                    devVersion = TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion,
                    runtimeIdentifier = "linux-x64",
                    sourceCommit = TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit,
                    executableSha256,
                }));

            var stampJson = JsonSerializer.Serialize(new Dictionary<string, object?>
            {
                ["schemaVersion"] = 2,
                ["identity"] = new Dictionary<string, object?>
                {
                    ["devVersion"] = TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion,
                    ["runtimeIdentifier"] = "linux-x64",
                    ["parentGitlink"] = TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit,
                    ["upstreamCommit"] = TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit,
                    ["executableName"] = "opencode",
                },
                ["appLocal"] = new Dictionary<string, object?>
                {
                    ["executableSha256"] = executableSha256,
                },
                ["buildProvenance"] = manifest.TryGetValue("buildProvenance", out var buildProvenance)
                    ? buildProvenance
                    : new Dictionary<string, object?> { ["kind"] = "explicit-prebuilt" },
            });
            return new ManagedWslPackageFixture(root, archivePath, manifestPath, executableSha256, archiveSha256, stampJson);
        }

        private static Dictionary<string, object?> CreateNormalizedProvenance() => new()
        {
            ["kind"] = "normalized-selected-source",
            ["sidecarIdentityHash"] = new string('a', 64),
            ["normalization"] = new Dictionary<string, object?>
            {
                ["schemaVersion"] = 2,
                ["authoritativeWorkspacePath"] = "packages/cli",
                ["sourceLockSha256"] = new string('b', 64),
                ["planFingerprint"] = new string('c', 64),
                ["pins"] = new[]
                {
                    new Dictionary<string, object?>
                    {
                        ["workspacePath"] = "packages/cli",
                        ["workspaceName"] = "opencode",
                        ["dependencyGroup"] = "dependencies",
                        ["dependencyKey"] = "example",
                        ["selectedPackageKey"] = "opencode/example",
                        ["sourceRequest"] = "github:owner/repo#main",
                        ["lockSelectedRequest"] = "github:owner/repo#abcdef0",
                    },
                },
                ["sourceManifests"] = new[]
                {
                    new Dictionary<string, object?> { ["relativePath"] = "package.json", ["sourceSha256"] = new string('d', 64) },
                },
                ["changedFiles"] = new[]
                {
                    new Dictionary<string, object?> { ["relativePath"] = "package.json", ["sourceSha256"] = new string('d', 64), ["normalizedSha256"] = new string('e', 64) },
                },
                ["normalizerSourceSha256"] = new string('f', 64),
            },
        };

        private static void WriteRegularEntry(TarWriter writer, string name, byte[] bytes)
        {
            writer.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, name)
            {
                DataStream = new MemoryStream(bytes),
                Mode = (UnixFileMode)Convert.ToInt32("755", 8),
            });
        }

        private static string GetFileSha256(string path)
        {
            using var stream = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(stream));
        }
    }
}
