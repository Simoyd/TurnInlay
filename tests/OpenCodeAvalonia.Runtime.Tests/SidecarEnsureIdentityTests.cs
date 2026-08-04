using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenCodeAvalonia.SidecarEnsure;
using Xunit;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class SidecarEnsureIdentityTests : IDisposable
{
    private const string SyntheticParentGitlink = "1111111111111111111111111111111111111111";
    private const string SourceRequest = "github:anomalyco/ghostty-web#main";
    private const string SelectedRequest = "github:anomalyco/ghostty-web#20bd361";
    private readonly string root;

    public SidecarEnsureIdentityTests()
    {
        root = Path.Combine(Path.GetTempPath(), "OpenCodeAvalonia", "sidecar-ensure-identity-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
    }

    [Fact]
    public void IdentityContainsCanonicalNormalizationProvenance()
    {
        using var repo = FakeRepo.Create(root);

        var state = CreateIdentity(repo);
        var normalization = state.Identity.Normalization;

        Assert.Equal(BunBuildInputNormalizer.SchemaVersion, normalization.SchemaVersion);
        Assert.Equal("packages/opencode", normalization.AuthoritativeWorkspacePath);
        Assert.Equal(state.Identity.Inputs.BunLockSha256, normalization.SourceLockSha256, ignoreCase: true);
        var pin = Assert.Single(normalization.Pins);
        Assert.Equal("packages/opencode", pin.WorkspacePath);
        Assert.Equal("opencode", pin.WorkspaceName);
        Assert.Equal("dependencies", pin.DependencyGroup);
        Assert.Equal("ghostty-web", pin.DependencyKey);
        Assert.Equal("opencode/ghostty-web", pin.SelectedPackageKey);
        Assert.Equal(SourceRequest, pin.SourceRequest);
        Assert.Equal(SelectedRequest, pin.LockSelectedRequest);
        Assert.Equal(
            new[] { "package.json", "packages/opencode/package.json" },
            normalization.SourceManifests.Select(static manifest => manifest.RelativePath));
        Assert.Equal(new[] { "bun.lock", "packages/opencode/package.json" }, normalization.ChangedFiles.Select(static file => file.RelativePath));
        Assert.All(normalization.ChangedFiles, static file => Assert.NotEqual(file.SourceSha256, file.NormalizedSha256));
        Assert.Equal(Sha256(repo.NormalizerPath), normalization.NormalizerSourceSha256, ignoreCase: true);
    }

    [Fact]
    public void IdentityInvalidatesForCommitIntegritySourceRequestNormalizerAndNormalizedOutputChanges()
    {
        using var repo = FakeRepo.Create(root);
        var baseline = CreateIdentity(repo);

        Assert.NotEqual(baseline.IdentityHash, CreateIdentity(repo, parentGitlink: "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa").IdentityHash);

        repo.WriteLock(commit: "20bd361", integrity: "sha256-AQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQE=");
        var integrityChanged = CreateIdentity(repo);
        Assert.NotEqual(baseline.IdentityHash, integrityChanged.IdentityHash);
        Assert.NotEqual(baseline.Identity.Normalization.SourceLockSha256, integrityChanged.Identity.Normalization.SourceLockSha256);

        repo.WriteManifest("github:anomalyco/ghostty-web#stable");
        repo.WriteLock(sourceRequest: "github:anomalyco/ghostty-web#stable");
        var sourceRequestChanged = CreateIdentity(repo);
        Assert.NotEqual(baseline.IdentityHash, sourceRequestChanged.IdentityHash);
        Assert.NotEqual(baseline.Identity.Normalization.Pins[0].SourceRequest, sourceRequestChanged.Identity.Normalization.Pins[0].SourceRequest);

        repo.ResetInputs();
        File.AppendAllText(repo.NormalizerPath, "\nchanged", Encoding.UTF8);
        var normalizerChanged = CreateIdentity(repo);
        Assert.NotEqual(baseline.IdentityHash, normalizerChanged.IdentityHash);
        Assert.NotEqual(baseline.Identity.Normalization.NormalizerSourceSha256, normalizerChanged.Identity.Normalization.NormalizerSourceSha256);

        repo.ResetInputs();
        File.AppendAllText(repo.HelperManifestPath, "\n", new UTF8Encoding(false));
        var unrelatedManifestChanged = CreateIdentity(repo);
        Assert.Equal(baseline.IdentityHash, unrelatedManifestChanged.IdentityHash);
        Assert.DoesNotContain(
            unrelatedManifestChanged.Identity.Normalization.SourceManifests,
            static file => file.RelativePath == "packages/helper/package.json");

        repo.ResetInputs();
        repo.WriteLock(commit: "513463a");
        var normalizedOutputChanged = CreateIdentity(repo);
        Assert.NotEqual(baseline.IdentityHash, normalizedOutputChanged.IdentityHash);
        Assert.NotEqual(
            baseline.Identity.Normalization.ChangedFiles.Single(static file => file.RelativePath == "packages/opencode/package.json").NormalizedSha256,
            normalizedOutputChanged.Identity.Normalization.ChangedFiles.Single(static file => file.RelativePath == "packages/opencode/package.json").NormalizedSha256);
    }

    [Fact]
    public void MissingNullOldOrMalformedNormalizationStampEvidenceIsStale()
    {
        using var repo = FakeRepo.Create(root);
        var identity = CreateIdentity(repo).Identity;

        AssertStampCurrent(identity);
        AssertStampStale(identity, root => root.Remove("normalization"));
        AssertStampStale(identity, root => root["normalization"] = null);
        AssertStampStale(identity, root => root["normalization"]!["schemaVersion"] = identity.Normalization.SchemaVersion + 1);
        AssertStampStale(identity, root => root["normalization"]!.AsObject().Remove("authoritativeWorkspacePath"));
        AssertStampStale(identity, root => root["normalization"]!["pins"] = "malformed");
        AssertStampStale(identity, root => root["normalization"]!["sourceManifests"]![0]!["sourceSha256"] = "old");
        AssertStampStale(identity, root => root["normalization"]!["normalizerSourceSha256"] = "old");
        AssertStampStale(identity, root => root["normalization"]!["changedFiles"]![0]!["normalizedSha256"] = "old");
    }

    [Fact]
    public void StrictIdentityCreationRejectsMalformedSelectedLockEvidence()
    {
        using var repo = FakeRepo.Create(root);
        File.WriteAllText(repo.LockPath, "{ not-json", new UTF8Encoding(false));

        var failure = Assert.Throws<InvalidDataException>(() => CreateIdentity(repo));

        Assert.Contains("malformed JSONC", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildInputProofRetainsImmutablePlanAndDefensiveSourceSnapshots()
    {
        using var repo = FakeRepo.Create(root);
        var proof = Program.CreateSidecarBuildInputProof(
            repo.Root,
            repo.UpstreamRoot,
            "linux-x64",
            new SidecarLayout("opencode-linux-x64-baseline", "asset.tar.gz", "opencode"),
            "1.18.11-avalonia.dev",
            "Debug",
            SyntheticParentGitlink,
            SyntheticParentGitlink);
        var originalLock = File.ReadAllBytes(repo.LockPath);
        var firstToolCopy = proof.CopyToolSource("tools/OpenCodeAvalonia.SidecarEnsure/BunBuildInputNormalizer.cs");

        firstToolCopy[0] ^= 0xff;
        File.AppendAllText(repo.LockPath, "\n", new UTF8Encoding(false));

        Assert.True(proof.MatchesSelectedSource("bun.lock", originalLock));
        Assert.False(proof.MatchesSelectedSource("bun.lock", File.ReadAllBytes(repo.LockPath)));
        Assert.NotEqual(firstToolCopy[0], proof.CopyToolSource("tools/OpenCodeAvalonia.SidecarEnsure/BunBuildInputNormalizer.cs")[0]);
        Assert.Equal(proof.IdentityState.Identity.Normalization.PlanFingerprint, proof.NormalizationPlan.Fingerprint);
    }

    [Theory]
    [InlineData(@"\\wsl$\Ubuntu-Test\home\dev\repo", @"\\wsl.localhost\ubuntu-test\home\dev\repo")]
    [InlineData(@"C:\Source\Repo", @"c:\source\repo\")]
    public void CanonicalGitWorktreeIdentityTreatsWindowsAliasesAndCaseAsEquivalent(string first, string second)
    {
        Assert.Equal(
            Program.CanonicalizeGitWorktreeIdentity(first, null),
            Program.CanonicalizeGitWorktreeIdentity(second, null));
    }

    [Fact]
    public void CanonicalGitWorktreeIdentityUnifiesWslGitAndUncFormsButSeparatesCheckouts()
    {
        var wslGit = Program.CanonicalizeGitWorktreeIdentity("/home/dev/repo", "Ubuntu-Test");
        var unc = Program.CanonicalizeGitWorktreeIdentity(@"\\wsl$\ubuntu-test\home\dev\repo", null);
        var other = Program.CanonicalizeGitWorktreeIdentity("/home/dev/repo-copy", "Ubuntu-Test");

        Assert.Equal(wslGit, unc);
        Assert.NotEqual(wslGit, other);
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

    private static SidecarIdentityState CreateIdentity(FakeRepo repo, string parentGitlink = SyntheticParentGitlink) =>
        Program.CreateSidecarIdentity(
            repo.Root,
            repo.UpstreamRoot,
            "linux-x64",
            new SidecarLayout("opencode-linux-x64-baseline", "asset.tar.gz", "opencode"),
            "1.18.11-avalonia.dev",
            "Debug",
            parentGitlink,
            parentGitlink);

    private static void AssertStampCurrent(SidecarIdentity identity)
    {
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(identity, JsonOptions));
        Assert.True(Program.IsStampedIdentityCurrent(document.RootElement, identity));
    }

    private static void AssertStampStale(SidecarIdentity identity, Action<JsonObject> mutate)
    {
        var root = JsonNode.Parse(JsonSerializer.Serialize(identity, JsonOptions))!.AsObject();
        mutate(root);
        using var document = JsonDocument.Parse(root.ToJsonString());
        Assert.False(Program.IsStampedIdentityCurrent(document.RootElement, identity));
    }

    private static string Sha256(string path) => Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)));

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private sealed class FakeRepo : IDisposable
    {
        private FakeRepo(string root) => Root = root;

        internal string Root { get; }
        internal string UpstreamRoot => Path.Combine(Root, "upstream", "opencode");
        internal string LockPath => Path.Combine(UpstreamRoot, "bun.lock");
        internal string NormalizerPath => Path.Combine(Root, "tools", "OpenCodeAvalonia.SidecarEnsure", "BunBuildInputNormalizer.cs");
        internal string HelperManifestPath => Path.Combine(UpstreamRoot, "packages", "helper", "package.json");

        internal static FakeRepo Create(string parent)
        {
            var repo = new FakeRepo(Path.Combine(parent, "repo"));
            repo.ResetInputs();
            return repo;
        }

        internal void ResetInputs()
        {
            Write(Path.Combine(Root, "tools", "OpenCodeAvalonia.SidecarEnsure", "Program.cs"), "ensure source");
            Write(NormalizerPath, "normalizer source");
            Write(Path.Combine(Root, "tools", "OpenCodeAvalonia.SidecarEnsure", "OpenCodeAvalonia.SidecarEnsure.csproj"), "<Project />");
            Write(Path.Combine(UpstreamRoot, "package.json"), "{\"name\":\"root\",\"packageManager\":\"bun@1.3.14\"}");
            Write(HelperManifestPath, "{\"name\":\"helper\",\"dependencies\":{\"example\":\"1.0.0\"}}");
            WriteManifest(SourceRequest);
            WriteLock();
            Write(Path.Combine(UpstreamRoot, "packages", "opencode", "script", "build.ts"), "build source");
        }

        internal void WriteManifest(string sourceRequest) =>
            Write(Path.Combine(UpstreamRoot, "packages", "opencode", "package.json"), $"{{\"name\":\"opencode\",\"version\":\"1.18.11\",\"dependencies\":{{\"ghostty-web\":\"{sourceRequest}\"}}}}");

        internal void WriteLock(
            string sourceRequest = SourceRequest,
            string commit = "20bd361",
            string integrity = "sha256-AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=") =>
            Write(LockPath, $$"""
                {
                  "lockfileVersion": 1,
                  "workspaces": {
                    "": { "name": "root" },
                    "packages/helper": {
                      "name": "helper",
                      "dependencies": { "example": "1.0.0" }
                    },
                    "packages/opencode": {
                      "name": "opencode",
                      "dependencies": { "ghostty-web": "{{sourceRequest}}" }
                    }
                  },
                  "packages": {
                    "opencode/ghostty-web": [
                      "ghostty-web@github:anomalyco/ghostty-web#{{commit}}",
                      {},
                      "anomalyco-ghostty-web-{{commit}}",
                      "{{integrity}}"
                    ]
                  }
                }
                """);

        public void Dispose()
        {
        }

        private static void Write(string path, string content)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content, new UTF8Encoding(false));
        }
    }
}
