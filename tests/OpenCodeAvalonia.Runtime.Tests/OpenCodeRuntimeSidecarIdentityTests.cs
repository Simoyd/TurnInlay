using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace OpenCodeAvalonia.Runtime.Tests;

// Artifact behavior belongs to NativeArtifactTests. The outstanding A-H families are
// tracked in current-state; these identity guards are not a replacement for live proof.
public sealed class OpenCodeRuntimeSidecarIdentityTests
{
    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void CurrentRidUsesExactLocalAssetMetadata()
    {
        Assert.True(OpenCodeRuntimeSidecarResolver.TryGetCurrentAsset(out var asset));
        Assert.False(string.IsNullOrWhiteSpace(asset.RuntimeIdentifier));
        Assert.False(string.IsNullOrWhiteSpace(asset.ExecutableName));
        Assert.Equal(OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion, OpenCodeRuntimeSidecarResolver.SelectedSidecarIdentity.DevVersion);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void SelectedSidecarIdentityIsExplicitAndExact()
    {
        var identity = OpenCodeRuntimeSidecarResolver.SelectedSidecarIdentity;
        Assert.Equal(OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion, identity.DevVersion);
        Assert.Equal(OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit, identity.ExpectedForkSourceCommit);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void OfficialAndArbitraryCustomVersionsAreRejectedByIdentityGate()
    {
        foreach (var version in new[] { "2.5.1", "v2.5.1", "2.5.1-avalonia.local-test", "2.2.5-avalonia.dev", "1.19.5-avalonia.dev", "1.16.2-avalonia.20260608.1" })
        {
            Assert.False(OpenCodeRuntimeSidecarResolver.IsCustomSidecarVersion(version));
            Assert.Equal(OpenCodeRuntimeSidecarIdentityKind.Unsupported, OpenCodeRuntimeSidecarResolver.GetSelectedSidecarIdentityKind(version));
        }
        Assert.True(OpenCodeRuntimeSidecarResolver.IsCustomSidecarVersion(OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion));
        Assert.Equal(OpenCodeRuntimeSidecarIdentityKind.Dev,
            OpenCodeRuntimeSidecarResolver.GetSelectedSidecarIdentityKind(OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion));
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void ReleaseSidecarIdentityIsRejectedWithoutExecution()
    {
        using var directory = SidecarProvenanceTestDirectory.Create();
        Assert.True(OpenCodeRuntimeSidecarResolver.TryGetCurrentAsset(out var asset));
        Assert.Throws<InvalidOperationException>(() => OpenCodeRuntimeSidecarResolver.ValidateSelectedSidecarProvenance(
            asset, directory.ExecutablePath, "1.16.2-avalonia.20260608.1", OpenCodeRuntimeSidecarIdentityKind.Unsupported));
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void DevSidecarIdentityRequiresMatchingProvenanceStamp()
    {
        using var directory = SidecarProvenanceTestDirectory.Create();
        Assert.True(OpenCodeRuntimeSidecarResolver.TryGetCurrentAsset(out var asset));
        var missing = Assert.Throws<InvalidOperationException>(() => OpenCodeRuntimeSidecarResolver.ValidateSelectedSidecarProvenance(
            asset, directory.ExecutablePath, OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion, OpenCodeRuntimeSidecarIdentityKind.Dev));
        Assert.Contains("required provenance stamp", missing.Message, StringComparison.OrdinalIgnoreCase);
        directory.WriteStamp(asset, "stale");
        var stale = Assert.Throws<InvalidOperationException>(() => OpenCodeRuntimeSidecarResolver.ValidateSelectedSidecarProvenance(
            asset, directory.ExecutablePath, OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion, OpenCodeRuntimeSidecarIdentityKind.Dev));
        Assert.Contains("does not match", stale.Message, StringComparison.OrdinalIgnoreCase);
        directory.WriteStamp(asset, directory.ExecutableSha256);
        OpenCodeRuntimeSidecarResolver.ValidateSelectedSidecarProvenance(
            asset, directory.ExecutablePath, OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion, OpenCodeRuntimeSidecarIdentityKind.Dev);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void ManagedWslDevSidecarRequiresStampAndHashProvenanceOutput()
    {
        var asset = new OpenCodeRuntimeSidecarAsset("linux-x64", "opencode-linux-x64-baseline.tar.gz", "opencode");
        var error = Assert.Throws<InvalidOperationException>(() => OpenCodeRuntimeSidecarResolver.ValidateManagedWslProvenanceOutput(
            asset, "Ubuntu", "/home/operator/opencode", "/home/operator/opencode-dev-sidecar.stamp.json",
            OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion, "__OCA_STAMP_MISSING__", OpenCodeRuntimeSidecarIdentityKind.Dev));
        Assert.Contains("required provenance stamp", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("version string validation alone is not accepted", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void ManagedWslProvenanceOutputRequiresActualExecutableHash()
    {
        var asset = new OpenCodeRuntimeSidecarAsset("linux-x64", "opencode-linux-x64-baseline.tar.gz", "opencode");
        var stamp = CreateExactProvenanceStamp(asset, "ABC123");
        var error = Assert.Throws<InvalidOperationException>(() => OpenCodeRuntimeSidecarResolver.ValidateManagedWslProvenanceOutput(
            asset, "Ubuntu", "/home/operator/opencode", "/home/operator/opencode-dev-sidecar.stamp.json",
            OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
            $"__OCA_STAMP_PRESENT__\n{Convert.ToBase64String(Encoding.UTF8.GetBytes(stamp))}\n__OCA_SHA256__\nDEF456\n", OpenCodeRuntimeSidecarIdentityKind.Dev));
        Assert.Contains("does not match", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public void ManagedWslProvenanceOutputAcceptsMatchingStampAndHash()
    {
        var asset = new OpenCodeRuntimeSidecarAsset("linux-x64", "opencode-linux-x64-baseline.tar.gz", "opencode");
        var bytes = Encoding.UTF8.GetBytes(CreateExactProvenanceStamp(asset, "ABC123") + "\n");
        var provenance = OpenCodeRuntimeSidecarResolver.ValidateManagedWslProvenanceOutput(
            asset, "Ubuntu", "/home/operator/opencode", "/home/operator/opencode-dev-sidecar.stamp.json",
            OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
            $"__OCA_STAMP_PRESENT__\n{Convert.ToBase64String(bytes)}\n__OCA_SHA256__\nabc123\n", OpenCodeRuntimeSidecarIdentityKind.Dev);
        Assert.True(provenance.StampSourceMatched);
        Assert.True(provenance.ExecutableHashMatched);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes)), provenance.StampSha256);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task SidecarGitlinkMatchesResolverExpectedCommit()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "OpenCodeAvalonia.sln"))) root = root.Parent;
        Assert.NotNull(root);
        var start = new ProcessStartInfo("git")
        {
            WorkingDirectory = root!.FullName, UseShellExecute = false,
            RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
        };
        start.ArgumentList.Add("rev-parse");
        start.ArgumentList.Add("HEAD:upstream/opencode");
        var result = await BoundedTestProcess.RunAsync(start, TimeSpan.FromSeconds(10), "sidecar gitlink guard");
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit, result.StandardOutput.Trim());
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task ResolverFailsClosedWhenNoCustomSidecarIsAvailable()
    {
        var originalDevLaunch = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        var originalAssetRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        try
        {
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", null);
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => OpenCodeRuntimeSidecarResolver.ResolveAsync(CancellationToken.None));
            Assert.Contains("No exact stamped OpenCodeAvalonia dev sidecar", error.Message, StringComparison.Ordinal);
            Assert.Contains(OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion, error.Message, StringComparison.Ordinal);
            Assert.Contains(OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit, error.Message, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", originalDevLaunch);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", originalAssetRoot);
        }
    }

    private static string CreateExactProvenanceStamp(OpenCodeRuntimeSidecarAsset asset, string executableHash)
    {
        var sha = new string('a', 64);
        var identity = new
        {
            schemaVersion = 1, devVersion = OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
            runtimeIdentifier = asset.RuntimeIdentifier, configuration = "Debug",
            parentGitlink = OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit,
            upstreamCommit = OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit,
            upstreamPackageVersion = "2.5.1", distName = "cli-test", executableName = asset.ExecutableName,
            installCommand = "test install", buildCommand = "test build",
            normalization = new
            {
                sourceLockSha256 = sha, planFingerprint = sha, pins = Array.Empty<object>(),
                sourceManifests = Array.Empty<object>(), changedFiles = Array.Empty<object>(), normalizerSourceSha256 = sha,
            },
            inputs = new
            {
                rootPackageJsonSha256 = sha, cliPackageJsonSha256 = sha, bunLockSha256 = sha,
                upstreamBuildScriptSha256 = sha, ensureScriptSha256 = sha, ensureToolProjectSha256 = sha,
            },
        };
        return JsonSerializer.Serialize(new
        {
            schemaVersion = 1, identity,
            identityHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(identity)))),
            appLocal = new { executableSha256 = executableHash },
        });
    }

    private sealed class SidecarProvenanceTestDirectory : IDisposable
    {
        private readonly string _directory = Path.Combine(AppContext.BaseDirectory, "sidecar-provenance-tests", Guid.NewGuid().ToString("N"));
        public string ExecutablePath => Path.Combine(_directory, OperatingSystem.IsWindows() ? "opencode.exe" : "opencode");
        public string ExecutableSha256 => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ExecutablePath)));
        public static SidecarProvenanceTestDirectory Create()
        {
            var result = new SidecarProvenanceTestDirectory();
            Directory.CreateDirectory(result._directory);
            File.WriteAllText(result.ExecutablePath, "selected sidecar provenance test executable");
            return result;
        }
        public void WriteStamp(OpenCodeRuntimeSidecarAsset asset, string hash) => File.WriteAllText(
            Path.Combine(_directory, "opencode-dev-sidecar.stamp.json"), CreateExactProvenanceStamp(asset, hash));
        public void Dispose() => Directory.Delete(_directory, recursive: true);
    }
}
