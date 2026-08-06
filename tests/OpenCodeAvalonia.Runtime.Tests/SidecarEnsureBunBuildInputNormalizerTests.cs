using System.Text;
using System.Security.Cryptography;
using OpenCodeAvalonia.SidecarEnsure;
using Xunit;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class SidecarEnsureBunBuildInputNormalizerTests
{
    private const string MutableRequest = "github:anomalyco/ghostty-web#main";
    private const string PinnedRequest = "github:anomalyco/ghostty-web#20bd361";

    [Fact]
    public void CurrentBunV1ShapePlansAndSurgicallyAppliesLockSelectedCommit()
    {
        var fixture = Fixture.Single();
        var sourceLock = fixture.Lock.ToArray();
        var sourceManifest = fixture.Manifests["packages/app"].ToArray();

        var plan = Plan(fixture);

        var pin = Assert.Single(plan.Pins);
        Assert.Equal(BunBuildInputNormalizer.SchemaVersion, plan.SchemaVersion);
        Assert.Equal("packages/app", pin.WorkspacePath);
        Assert.Equal("@opencode-ai/app", pin.WorkspaceName);
        Assert.Equal("dependencies", pin.DependencyGroup);
        Assert.Equal("ghostty-web", pin.DependencyKey);
        Assert.Equal("ghostty-web", pin.SelectedPackageKey);
        Assert.Equal(MutableRequest, pin.SourceRequest);
        Assert.Equal(PinnedRequest, pin.LockSelectedRequest);
        Assert.Equal(new[] { "bun.lock", "packages/app/package.json" }, plan.ChangedFiles.Select(static file => file.RelativePath));

        var result = Apply(plan, fixture);

        Assert.Equal(sourceLock, fixture.Lock);
        Assert.Equal(sourceManifest, fixture.Manifests["packages/app"]);
        Assert.Equal(ReplaceOnly(sourceLock, MutableRequest, PinnedRequest), result.Files["bun.lock"]);
        Assert.Equal(ReplaceOnly(sourceManifest, MutableRequest, PinnedRequest), result.Files["packages/app/package.json"]);
        Assert.Contains(Tuple("ghostty-web", "anomalyco", "ghostty-web", "20bd361", "sha512"), Utf8(result.Files["bun.lock"]), StringComparison.Ordinal);
        Assert.All(plan.ChangedFiles, static file =>
        {
            Assert.Matches("^[0-9a-f]{64}$", file.SourceSha256);
            Assert.Matches("^[0-9a-f]{64}$", file.NormalizedSha256);
            Assert.NotEqual(file.SourceSha256, file.NormalizedSha256);
        });
        Assert.Matches("^[0-9a-f]{64}$", plan.Fingerprint);
    }

    [Fact]
    public void CommentsTrailingCommasAndEscapedUnrelatedTextPreserveEveryByteOutsideTargets()
    {
        const string manifest = "{ /* before */ \"name\": \"@opencode-ai/app\", \"dependencies\": { \"ghostty-web\": \"github:anomalyco/ghostty-web#main\", \"note\": \"main\\u0020text\", }, }\n";
        var fixture = Fixture.Single(manifestOverride: manifest);
        var plan = Plan(fixture);

        var result = Apply(plan, fixture);

        Assert.Equal(ReplaceOnly(fixture.Lock, MutableRequest, PinnedRequest), result.Files["bun.lock"]);
        Assert.Equal(ReplaceOnly(fixture.Manifests["packages/app"], MutableRequest, PinnedRequest), result.Files["packages/app/package.json"]);
        Assert.Contains("\"note\": \"main\\u0020text\"", Utf8(result.Files["packages/app/package.json"]), StringComparison.Ordinal);
    }

    [Fact]
    public void OnlyAuthoritativeWorkspaceGroupsAreSortedDeterministically()
    {
        var workspaces = new[]
        {
            new Workspace("packages/b", "@scope/b", new[]
            {
                new Dependency("peerDependencies", "peer-alias", "github:org/peer-repo#next", "@scope/b/peer-alias", "org", "peer-repo", "ddddddd"),
            }),
            new Workspace("packages/a", "@scope/a", new[]
            {
                new Dependency("devDependencies", "alias-two", "github:org/repo-two#dev", "alias-two", "org", "repo-two", "ccccccc"),
                new Dependency("dependencies", "alias-one", "github:org/repo-one#stable", "@scope/a/alias-one", "org", "repo-one", "bbbbbbb", "real-package"),
            }),
            new Workspace("", "root", new[] { new Dependency("optionalDependencies", "root-alias", "github:org/root-repo#main", "root-alias", "org", "root-repo", "aaaaaaa") }),
        };
        var forward = Fixture.From(workspaces);
        var reversed = new Fixture(forward.Lock.ToArray(), forward.Manifests.Reverse().ToDictionary(static pair => pair.Key, static pair => pair.Value.ToArray(), StringComparer.Ordinal));

        var first = Plan(forward, "packages/a");
        var second = Plan(reversed, "packages/a");

        Assert.Equal(first.Fingerprint, second.Fingerprint);
        Assert.Equal(first.Pins, second.Pins);
        Assert.Equal(2, first.Pins.Count);
        Assert.All(first.Pins, static pin => Assert.Equal("packages/a", pin.WorkspacePath));
        Assert.Contains(first.Pins, static pin => pin.DependencyKey == "alias-one" && pin.SelectedPackageKey == "@scope/a/alias-one");
        Assert.Contains(first.Pins, static pin => pin.DependencyKey == "alias-two" && pin.SelectedPackageKey == "alias-two");
        Assert.Equal(new[] { "dependencies", "devDependencies" }, first.Pins.Select(static pin => pin.DependencyGroup));

        var result = Apply(first, forward);
        Assert.Contains("#main\"", Utf8(result.Files["bun.lock"]), StringComparison.Ordinal);
        Assert.DoesNotContain("#stable\"", Utf8(result.Files["bun.lock"]), StringComparison.Ordinal);
        Assert.DoesNotContain("#dev\"", Utf8(result.Files["bun.lock"]), StringComparison.Ordinal);
        Assert.Contains("#next\"", Utf8(result.Files["bun.lock"]), StringComparison.Ordinal);
    }

    [Fact]
    public void NestedWorkspacePackageKeyTakesPrecedenceOverRootFallback()
    {
        var dependency = new Dependency("dependencies", "alias", "github:org/repo#main", "@scope/app/alias", "org", "repo", "abcdef0");
        var fixture = Fixture.From(
            [new Workspace("packages/app", "@scope/app", [dependency])],
            additionalPackages: "\"alias\": [\"alias@github:wrong/repo#1234567\", {}, \"wrong-repo-1234567\", \"sha256-" + Digest("sha256") + "\"],");

        var plan = Plan(fixture);

        Assert.Equal("@scope/app/alias", Assert.Single(plan.Pins).SelectedPackageKey);
    }

    [Fact]
    public void SameDependencyKeyInTargetAndSiblingSelectsTargetOnly()
    {
        var fixture = Fixture.From(
        [
            new Workspace("packages/a", "a", [new Dependency("dependencies", "alias", "github:org/one#main", "a/alias", "org", "one", "aaaaaaa")]),
            new Workspace("packages/b", "b", [new Dependency("dependencies", "alias", "github:org/two#main", "b/alias", "org", "two", "bbbbbbb")]),
        ]);

        var plan = Plan(fixture, "packages/a");

        var pin = Assert.Single(plan.Pins);
        Assert.Equal("packages/a", pin.WorkspacePath);
        Assert.Equal("github:org/one#aaaaaaa", pin.LockSelectedRequest);
        var result = Apply(plan, fixture);
        Assert.Contains("github:org/one#aaaaaaa", Utf8(result.Files["packages/a/package.json"]), StringComparison.Ordinal);
        Assert.DoesNotContain("packages/b/package.json", result.Files.Keys);
        Assert.Contains("github:org/two#main", Utf8(result.Files["bun.lock"]), StringComparison.Ordinal);
    }

    [Fact]
    public void SiblingOnlyMutableGitRequestDoesNotCreateTargetPinOrMismatch()
    {
        var sibling = new Workspace(
            "packages/app",
            "opencode",
            [new Dependency("dependencies", "ghostty-web", MutableRequest, "opencode/ghostty-web", "anomalyco", "ghostty-web", "20bd361")]);
        var target = new Workspace("packages/opencode", "opencode", []);
        var fixture = Fixture.From([new Workspace("", "opencode", []), sibling, target]);

        var plan = Plan(fixture, "packages/opencode");

        Assert.Empty(plan.Pins);
        Assert.Empty(plan.ChangedFiles);
        Assert.Equal(new[] { "bun.lock", "package.json", "packages/opencode/package.json" }, plan.InputFilePaths);
        Assert.Equal(fixture.Lock, Apply(plan, fixture).Files["bun.lock"]);
    }

    [Fact]
    public void MissingAuthoritativePathDoesNotFallBackToRootOrSameNamedSibling()
    {
        var fixture = Fixture.From([
            new Workspace("", "opencode", []),
            new Workspace("packages/app", "opencode", [new Dependency("dependencies", "ghostty-web", MutableRequest, "opencode/ghostty-web", "anomalyco", "ghostty-web", "20bd361")]),
        ]);

        var error = Assert.Throws<InvalidDataException>(() => Plan(fixture, "packages/opencode"));

        Assert.Contains("authoritative", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("missing", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DuplicateWorkspaceNamesStillSelectExactAuthoritativePath()
    {
        var dependency = new Dependency("dependencies", "ghostty-web", MutableRequest, "opencode/ghostty-web", "anomalyco", "ghostty-web", "20bd361");
        var fixture = Fixture.From([
            new Workspace("", "opencode", []),
            new Workspace("packages/opencode", "opencode", [dependency]),
            new Workspace("packages/sibling", "opencode", []),
        ]);

        var plan = Plan(fixture, "packages/opencode");

        Assert.Equal("packages/opencode", Assert.Single(plan.Pins).WorkspacePath);
        Assert.Equal(new[] { "bun.lock", "package.json", "packages/opencode/package.json" }, plan.InputFilePaths);
    }

    [Fact]
    public void AuthoritativeManifestNameMismatchFailsClosedByPath()
    {
        var fixture = Fixture.From([new Workspace("packages/opencode", "opencode", [])]);
        fixture = fixture with
        {
            Manifests = ManifestMap(("packages/opencode", "{ \"name\": \"different\" }")),
        };

        var error = Assert.Throws<InvalidDataException>(() => Plan(fixture, "packages/opencode"));

        Assert.Contains("does not agree", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CurrentSelectedSourceIsDeterministicNoOpAndPreservesRootMcpPatchMetadata()
    {
        var repoRoot = ResolveRepoRoot();
        var upstreamRoot = Path.Combine(repoRoot, "upstream", "opencode");
        var lockBytes = File.ReadAllBytes(Path.Combine(upstreamRoot, "bun.lock"));
        var rootManifest = File.ReadAllBytes(Path.Combine(upstreamRoot, "package.json"));
        var targetManifest = File.ReadAllBytes(Path.Combine(upstreamRoot, "packages", "opencode", "package.json"));
        var rootText = Utf8(rootManifest);
        Assert.Contains("\"@modelcontextprotocol/sdk@1.29.0\"", rootText, StringComparison.Ordinal);

        var analysis = BunBuildInputNormalizer.AnalyzeLock(lockBytes, "packages/opencode");
        var plan = BunBuildInputNormalizer.CreatePlan(analysis, new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            ["package.json"] = rootManifest,
            ["packages/opencode/package.json"] = targetManifest,
        });
        var result = BunBuildInputNormalizer.Apply(plan, new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            ["bun.lock"] = lockBytes,
            ["package.json"] = rootManifest,
            ["packages/opencode/package.json"] = targetManifest,
        });

        Assert.Equal(2, plan.SchemaVersion);
        Assert.Equal("packages/opencode", plan.AuthoritativeWorkspacePath);
        Assert.Empty(plan.Pins);
        Assert.Empty(plan.ChangedFiles);
        Assert.Equal(lockBytes, result.Files["bun.lock"]);
        Assert.Equal(rootManifest, result.Files["package.json"]);
        Assert.Equal(targetManifest, result.Files["packages/opencode/package.json"]);
    }

    [Fact]
    public void AlreadyPinnedCanonicalRequestIsValidatedAndProducesDeterministicNoOp()
    {
        var fixture = Fixture.Single(request: PinnedRequest);

        var first = Plan(fixture);
        var second = Plan(fixture);

        Assert.Empty(first.Pins);
        Assert.Empty(first.ChangedFiles);
        Assert.Equal(first.Fingerprint, second.Fingerprint);
        var result = Apply(first, fixture);
        Assert.Equal(fixture.Lock, result.Files["bun.lock"]);
        Assert.Equal(fixture.Manifests["packages/app"], result.Files["packages/app/package.json"]);
    }

    [Theory]
    [InlineData("release/1.2")]
    [InlineData("feature.one")]
    public void OrdinarySlashAndDottedMutableRefsAreNormalized(string gitRef)
    {
        var request = "github:anomalyco/ghostty-web#" + gitRef;
        var pin = Assert.Single(Plan(Fixture.Single(request: request, manifestRequest: request)).Pins);

        Assert.Equal(request, pin.SourceRequest);
        Assert.Equal(PinnedRequest, pin.LockSelectedRequest);
    }

    [Theory]
    [InlineData("20bd361")]
    [InlineData("0123456789abcdef0123456789abcdef01234567")]
    public void SevenAndFortyCharacterLowercaseCommitsAreAccepted(string commit)
    {
        var request = "github:anomalyco/ghostty-web#" + commit;
        var plan = Plan(Fixture.Single(request: request, manifestRequest: request, commit: commit));

        Assert.Empty(plan.Pins);
        Assert.Empty(plan.ChangedFiles);
    }

    [Fact]
    public void NoDirectGitDependencyIsNoOpAndMetadataKeysAreIgnored()
    {
        const string lockText = """
            {
              "lockfileVersion": 1,
              "workspaces": {
                "": {
                  "name": "root",
                  "dependencies": { "ordinary": "1.0.0" },
                  "peerDependenciesMeta": { "not-a-declaration": { "optional": true } },
                  "optionalPeers": ["ignored"]
                }
              },
              "packages": {}
            }
            """;
        const string manifest = "{ \"name\": \"root\", \"dependencies\": { \"ordinary\": \"2.0.0\" }, \"peerDependenciesMeta\": { \"x\": { \"optional\": true } } }";
        var plan = Plan(new Fixture(Bytes(lockText), ManifestMap(("", manifest))));

        Assert.Empty(plan.Pins);
        Assert.Empty(plan.ChangedFiles);
    }

    [Fact]
    public void ApplicationAcceptsExactAlreadyNormalizedBytesAndIsIdempotent()
    {
        var fixture = Fixture.Single();
        var plan = Plan(fixture);
        var first = Apply(plan, fixture);

        var second = BunBuildInputNormalizer.Apply(plan, first.Files);

        Assert.Equal(first.Files["bun.lock"], second.Files["bun.lock"]);
        Assert.Equal(first.Files["packages/app/package.json"], second.Files["packages/app/package.json"]);
    }

    [Fact]
    public void ApplicationRejectsAnySourceDriftWithoutMutatingInputs()
    {
        var fixture = Fixture.Single();
        var plan = Plan(fixture);
        var drifted = fixture.Lock.ToArray();
        drifted[^1] ^= 1;
        var before = drifted.ToArray();

        var files = InputFiles(fixture);
        files["bun.lock"] = drifted;
        var error = Assert.Throws<InvalidDataException>(() => BunBuildInputNormalizer.Apply(plan, files));

        Assert.Contains("drift", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(before, drifted);
    }

    [Fact]
    public void PlanFromOneValidLockRejectsApplicationAgainstAnotherValidLock()
    {
        var lockA = Fixture.Single(commit: "20bd361");
        var lockB = Fixture.Single(commit: "513463a");
        var planA = Plan(lockA);

        var error = Assert.Throws<InvalidDataException>(() => BunBuildInputNormalizer.Apply(planA, InputFiles(lockB)));

        Assert.Contains("drift", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SameWorkspaceCrossGroupCandidateIsRejected()
    {
        var dependency = new Dependency("dependencies", "alias", "github:org/repo#main", "alias", "org", "repo", "abcdef0");
        var duplicate = dependency with { Group = "devDependencies" };
        var fixture = Fixture.From([new Workspace("", "root", [dependency, duplicate])]);

        var error = Assert.Throws<InvalidDataException>(() => Plan(fixture));

        Assert.Contains("multiple dependency groups", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ManifestAndLockRequestMismatchIsRejected()
    {
        var fixture = Fixture.Single(manifestRequest: "github:anomalyco/ghostty-web#master");

        var error = Assert.Throws<InvalidDataException>(() => Plan(fixture));

        Assert.Contains("does not agree", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("master", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/absolute")]
    [InlineData("../escape")]
    [InlineData("packages/../escape")]
    [InlineData("packages\\app")]
    [InlineData("C:/packages/app")]
    [InlineData("./packages")]
    [InlineData("packages//app")]
    public void UnsafeWorkspacePathIsRejected(string workspacePath)
    {
        var fixture = Fixture.From([new Workspace(workspacePath, "app", [])]);

        var error = Assert.Throws<InvalidDataException>(() => Plan(fixture));

        Assert.Contains("unsafe", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(workspacePath, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("git+https://github.com/org/repo.git#main")]
    [InlineData("git@github.com:org/repo.git#main")]
    [InlineData("github:org/repo")]
    [InlineData("org/repo#main")]
    [InlineData("https://github.com/org/repo.git#main")]
    [InlineData("https://git.example.invalid/org/repo.git#main")]
    [InlineData("gitlab:org/repo#main")]
    public void UnsupportedMutableDirectGitSyntaxFailsClearlyWithoutEchoingInput(string request)
    {
        var fixture = Fixture.Single(request: request, manifestRequest: request);

        var error = Assert.Throws<InvalidDataException>(() => Plan(fixture));

        Assert.Contains("unsupported mutable direct Git", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(request, error.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("sha1")]
    [InlineData("sha256")]
    [InlineData("sha384")]
    [InlineData("sha512")]
    public void EverySupportedSriAlgorithmAndExactDigestLengthIsAccepted(string algorithm)
    {
        var fixture = Fixture.Single(integrityAlgorithm: algorithm);

        Assert.Single(Plan(fixture).Pins);
    }

    [Theory]
    [InlineData("missing-package")]
    [InlineData("repository-mismatch")]
    [InlineData("non-commit-resolution")]
    [InlineData("descriptor-tag-mismatch")]
    [InlineData("invalid-sri-algorithm")]
    [InlineData("invalid-sri-length")]
    [InlineData("invalid-sri-base64")]
    [InlineData("invalid-tuple-shape")]
    [InlineData("duplicate-package")]
    public void InvalidResolutionEvidenceFailsClosed(string fault)
    {
        var fixture = Fixture.Single(fault: fault);

        var error = Assert.Throws<InvalidDataException>(() => Plan(fixture));

        Assert.True(
            error.Message.Contains("missing", StringComparison.OrdinalIgnoreCase) ||
            error.Message.Contains("resolution", StringComparison.OrdinalIgnoreCase) ||
            error.Message.Contains("descriptor", StringComparison.OrdinalIgnoreCase) ||
            error.Message.Contains("integrity", StringComparison.OrdinalIgnoreCase) ||
            error.Message.Contains("algorithm", StringComparison.OrdinalIgnoreCase) ||
            error.Message.Contains("tuple", StringComparison.OrdinalIgnoreCase) ||
            error.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase),
            error.Message);
        Assert.DoesNotContain(Digest("sha512"), error.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("lockfileVersion", "\"lockfileVersion\": 1, \"lockfileVersion\": 1")]
    [InlineData("workspace path", "\"packages/app\": { \"name\": \"@opencode-ai/app\" }, \"packages/app\": { \"name\": \"@opencode-ai/app\" }")]
    [InlineData("workspace name", "\"name\": \"@opencode-ai/app\", \"name\": \"@opencode-ai/app\"")]
    [InlineData("dependency group", "\"dependencies\": {}, \"dependencies\": {}")]
    [InlineData("dependency key", "\"ghostty-web\": \"github:anomalyco/ghostty-web#main\", \"ghostty-web\": \"github:anomalyco/ghostty-web#main\"")]
    public void DuplicateSecurityRelevantPropertiesAreRejected(string caseName, string duplicateFragment)
    {
        Assert.NotEmpty(caseName);
        var fixture = Fixture.WithDuplicate(duplicateFragment);

        var error = Assert.Throws<InvalidDataException>(() => Plan(fixture));

        Assert.Contains("duplicate", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void UnsupportedVersionMalformedJsonAndMissingManifestFailBeforePlanning()
    {
        var unsupported = Fixture.Single(lockVersion: 2);
        Assert.Contains("version 1", Assert.Throws<InvalidDataException>(() => Plan(unsupported)).Message, StringComparison.Ordinal);

        var malformed = Fixture.Single();
        Assert.Contains("malformed", Assert.Throws<InvalidDataException>(() => BunBuildInputNormalizer.AnalyzeLock(Bytes("{ secret-token"), "packages/app")).Message, StringComparison.OrdinalIgnoreCase);

        var analysis = BunBuildInputNormalizer.AnalyzeLock(malformed.Lock, "packages/app");
        Assert.Contains("manifest", Assert.Throws<InvalidDataException>(() => BunBuildInputNormalizer.CreatePlan(analysis, new Dictionary<string, byte[]>())).Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DuplicateRelevantManifestPropertyIsRejectedEvenWhenLockIsUnambiguous()
    {
        var fixture = Fixture.Single();
        var duplicateManifest = "{ \"name\": \"@opencode-ai/app\", \"dependencies\": { \"ghostty-web\": \"" + MutableRequest + "\", \"ghostty-web\": \"" + MutableRequest + "\" } }";

        var analysis = BunBuildInputNormalizer.AnalyzeLock(fixture.Lock, "packages/app");
        var error = Assert.Throws<InvalidDataException>(() => BunBuildInputNormalizer.CreatePlan(
            analysis,
            ManifestMap(("packages/app/package.json", duplicateManifest))));

        Assert.Contains("duplicate", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("{ \"name\": \"@opencode-ai/app\", \"name\": \"@opencode-ai/app\", \"dependencies\": { \"ghostty-web\": \"github:anomalyco/ghostty-web#main\" } }")]
    [InlineData("{ \"name\": \"@opencode-ai/app\", \"dependencies\": { \"ghostty-web\": \"github:anomalyco/ghostty-web#main\" }, \"dependencies\": { \"ghostty-web\": \"github:anomalyco/ghostty-web#main\" } }")]
    public void IsolatedManifestNameOrGroupDuplicateIsRejected(string manifest)
    {
        var fixture = Fixture.Single(manifestOverride: manifest);
        Assert.Contains("duplicate", Assert.Throws<InvalidDataException>(() => Plan(fixture)).Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("manifest-missing-group")]
    [InlineData("lock-missing-group")]
    public void OneSidedDirectGitDeclarationOrGroupIsRejected(string fault)
    {
        Fixture fixture;
        if (fault == "manifest-missing-group")
        {
            fixture = Fixture.Single(manifestOverride: "{ \"name\": \"@opencode-ai/app\" }");
        }
        else
        {
            fixture = Fixture.From([new Workspace("packages/app", "@opencode-ai/app", [])]);
            fixture = fixture with
            {
                Manifests = ManifestMap(("packages/app", "{ \"name\": \"@opencode-ai/app\", \"dependencies\": { \"ghostty-web\": \"" + MutableRequest + "\" } }")),
            };
        }

        var error = Assert.Throws<InvalidDataException>(() => Plan(fixture));
        Assert.Contains("does not agree", error.Message, StringComparison.Ordinal);
        Assert.Contains("packages/app", error.Message, StringComparison.Ordinal);
        Assert.Contains("dependencies", error.Message, StringComparison.Ordinal);
        Assert.Contains("ghostty-web", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AliasKeyMayDifferFromTuplePackageName()
    {
        var fixture = Fixture.From([
            new Workspace("packages/app", "app", [new Dependency("dependencies", "install-alias", "github:org/repository#main", "app/install-alias", "org", "repository", "abcdef0", "actual-package")]),
        ]);

        var pin = Assert.Single(Plan(fixture).Pins);
        Assert.Equal("install-alias", pin.DependencyKey);
        Assert.Equal("app/install-alias", pin.SelectedPackageKey);
    }

    [Theory]
    [InlineData("missing-package", "missing its mapped Bun direct Git package resolution")]
    [InlineData("repository-mismatch", "does not agree with the requested repository")]
    [InlineData("non-commit-resolution", "does not select a supported commit")]
    [InlineData("descriptor-tag-mismatch", "descriptor and tag do not agree")]
    [InlineData("invalid-sri-algorithm", "unsupported SRI algorithm")]
    [InlineData("invalid-sri-length", "invalid SRI integrity")]
    [InlineData("invalid-sri-base64", "invalid SRI integrity")]
    [InlineData("invalid-tuple-shape", "supported four-item tuple")]
    public void ResolutionFaultDiagnosticsArePreciseAndUseOnlyValidatedContext(string fault, string expected)
    {
        var error = Assert.Throws<InvalidDataException>(() => Plan(Fixture.Single(fault: fault)));
        Assert.Contains("Workspace 'packages/app', group 'dependencies', dependency 'ghostty-web'", error.Message, StringComparison.Ordinal);
        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(MutableRequest, error.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Digest("sha512"), error.ToString(), StringComparison.Ordinal);
        if (fault == "non-commit-resolution")
        {
            Assert.DoesNotContain("requested repository", error.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void PinnedRequestThatDisagreesWithResolutionFailsClosed()
    {
        var fixture = Fixture.Single(request: "github:anomalyco/ghostty-web#abcdef0", commit: "20bd361");

        var error = Assert.Throws<InvalidDataException>(() => Plan(fixture));

        Assert.Contains("pinned", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("abcdef0", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DiagnosticsAndProvenanceNeverContainMalformedSecretBearingSpecifications()
    {
        const string secret = "SECRET-SENTINEL-credential@example.invalid";
        var fixture = Fixture.Single(request: "git+https://" + secret + "/repo.git#main", manifestRequest: "git+https://" + secret + "/repo.git#main");

        var error = Assert.Throws<InvalidDataException>(() => Plan(fixture));

        Assert.DoesNotContain(secret, error.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("example.invalid", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void CanonicalLookingRequestWithCredentialLikeMalformedRefIsRedacted()
    {
        const string secret = "SECRET-SENTINEL@example.invalid";
        var request = "github:org/repo#" + secret;
        var fixture = Fixture.Single(request: request, manifestRequest: request);

        var error = Assert.Throws<InvalidDataException>(() => Plan(fixture));

        Assert.Contains("unsupported", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(secret, error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void FingerprintChangesWithLockSelectedCommitAndUsesCanonicalHostIndependentText()
    {
        var first = Fixture.Single(commit: "20bd361");
        var later = Fixture.Single(commit: "513463a");

        var firstPlan = Plan(first);
        var laterPlan = Plan(later);

        Assert.NotEqual(firstPlan.Fingerprint, laterPlan.Fingerprint);
        Assert.NotEqual(firstPlan.Pins[0].LockSelectedRequest, laterPlan.Pins[0].LockSelectedRequest);
        Assert.Equal(firstPlan.Fingerprint, Plan(first).Fingerprint);
    }

    [Fact]
    public void LockAnalysisSelectsOnlyRootAndAuthoritativeManifestPathsAndBindsPlanToSnapshot()
    {
        var fixture = Fixture.From([
            new Workspace("packages/z", "z", []),
            new Workspace("", "root", []),
            new Workspace("packages/a", "a", []),
        ]);
        var originalLock = fixture.Lock.ToArray();
        var analysis = BunBuildInputNormalizer.AnalyzeLock(fixture.Lock, "packages/a");
        fixture.Lock[0] ^= 1;

        Assert.Equal(new[] { "", "packages/a" }, analysis.Workspaces.Select(static workspace => workspace.WorkspacePath));
        Assert.Equal(new[] { "package.json", "packages/a/package.json" }, analysis.RequiredManifestRelativePaths);
        Assert.Equal(HexSha256(originalLock), analysis.SourceLockSha256);

        var plan = BunBuildInputNormalizer.CreatePlan(analysis, ManifestFiles(fixture, analysis.RequiredManifestRelativePaths));
        Assert.Equal(HexSha256(originalLock), plan.SourceLockSha256);
        Assert.Empty(plan.Pins);
        Assert.Equal("packages/a", plan.AuthoritativeWorkspacePath);
        Assert.Equal(new[] { "bun.lock", "package.json", "packages/a/package.json" }, plan.InputFilePaths);
    }

    [Fact]
    public void NoOpPlansWithEqualEmptyFingerprintsRemainBoundToSourceLockHash()
    {
        var first = Fixture.From([new Workspace("", "root", [])]);
        var second = first with { Lock = Bytes(Utf8(first.Lock).Replace("\"packages\": {", "\"configVersion\": 1, \"packages\": {", StringComparison.Ordinal)) };

        var firstPlan = Plan(first);
        var secondPlan = Plan(second);

        Assert.Empty(firstPlan.Pins);
        Assert.Empty(secondPlan.Pins);
        Assert.Equal(firstPlan.Fingerprint, secondPlan.Fingerprint);
        Assert.NotEqual(firstPlan.SourceLockSha256, secondPlan.SourceLockSha256);
    }

    [Fact]
    public void RouteFacingApplyAndVerifyRequireExactRelativePathFileSet()
    {
        var fixture = Fixture.Single();
        var plan = Plan(fixture);
        var source = InputFiles(fixture);
        var normalized = BunBuildInputNormalizer.Apply(plan, source).Files;

        BunBuildInputNormalizer.VerifyNormalized(plan, normalized);
        Assert.Equal(normalized["bun.lock"], BunBuildInputNormalizer.Apply(plan, normalized).Files["bun.lock"]);

        Assert.Throws<InvalidDataException>(() => BunBuildInputNormalizer.VerifyNormalized(plan, source));
        Assert.Throws<InvalidDataException>(() => BunBuildInputNormalizer.Apply(plan, source.Where(static pair => pair.Key != "bun.lock").ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal)));
        var applyExtra = source.ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);
        applyExtra.Add("extra.json", []);
        Assert.Throws<InvalidDataException>(() => BunBuildInputNormalizer.Apply(plan, applyExtra));
        var mixed = normalized.ToDictionary(static pair => pair.Key, static pair => pair.Value.ToArray(), StringComparer.Ordinal);
        mixed["packages/app/package.json"] = source["packages/app/package.json"];
        Assert.Throws<InvalidDataException>(() => BunBuildInputNormalizer.VerifyNormalized(plan, mixed));

        var missing = normalized.Where(static pair => pair.Key != "bun.lock").ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);
        Assert.Throws<InvalidDataException>(() => BunBuildInputNormalizer.VerifyNormalized(plan, missing));
        var extra = normalized.ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);
        extra.Add("extra.json", []);
        Assert.Throws<InvalidDataException>(() => BunBuildInputNormalizer.VerifyNormalized(plan, extra));
        var drifted = normalized.ToDictionary(static pair => pair.Key, static pair => pair.Value.ToArray(), StringComparer.Ordinal);
        drifted["bun.lock"][0] ^= 1;
        Assert.Throws<InvalidDataException>(() => BunBuildInputNormalizer.VerifyNormalized(plan, drifted));
    }

    [Fact]
    public void VerificationSemanticallyRejectsByteEqualUnnormalizedExpectedContent()
    {
        var fixture = Fixture.Single();
        var files = InputFiles(fixture);
        var forgedExpectedPlan = new BunBuildInputNormalizationPlan(
            [],
            [],
            "not-security-evidence",
            HexSha256(fixture.Lock),
            "packages/app",
            files,
            files);

        var error = Assert.Throws<InvalidDataException>(() => BunBuildInputNormalizer.VerifyNormalized(forgedExpectedPlan, files));

        Assert.Contains("remaining mutable", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReferencedDefaultOrNamedCatalogMutableGitFailsBeforePlanning(bool named)
    {
        var fixture = Fixture.Catalog(named, "github:org/repo#main", "github:org/repo#main");

        var error = Assert.Throws<InvalidDataException>(() => Plan(fixture));

        Assert.Contains("catalog", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("unsupported Git", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("github:org/repo#main", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void WhitespaceCatalogNameUsesDefaultCatalogAndRejectsMutableGit()
    {
        var fixture = Fixture.Catalog(false, "github:org/repo#main", "github:org/repo#main", requestOverride: "catalog: \t\r\n ");

        var error = Assert.Throws<InvalidDataException>(() => Plan(fixture));

        Assert.Contains("unsupported Git", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("github:org/repo#main", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void UnsupportedSentinelBearingCatalogNameIsRecognizedAndRedacted()
    {
        const string sentinel = "SECRET-SENTINEL@example.invalid";
        var fixture = Fixture.Catalog(true, "1.2.3", "1.2.3", requestOverride: "catalog:" + sentinel);

        var error = Assert.Throws<InvalidDataException>(() => Plan(fixture));

        Assert.Contains("catalog", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(sentinel, error.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("example.invalid", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void CatalogToCatalogIndirectionIsRejectedGenerically()
    {
        var error = Assert.Throws<InvalidDataException>(() => Plan(Fixture.Catalog(false, "catalog:other", "catalog:other")));

        Assert.Contains("catalog indirection", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("other", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void SupportedCatalogNamesAreNotLocallyRestricted()
    {
        const string catalogName = "team / @ catalog";
        var plan = Plan(Fixture.Catalog(true, "1.2.3", "1.2.3", catalogName: catalogName));

        Assert.Empty(plan.Pins);
        Assert.Empty(plan.ChangedFiles);
    }

    [Fact]
    public void HostedGitCatalogValueOutsideCanonicalSyntaxFailsRedacted()
    {
        const string value = "https://gitlab.com/SECRET-SENTINEL/repo#main";
        var error = Assert.Throws<InvalidDataException>(() => Plan(Fixture.Catalog(false, value, value)));

        Assert.Contains("unsupported dependency request", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET-SENTINEL", error.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("gitlab.com", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void CatalogUnsupportedGitIsRedactedAndOrdinaryCatalogIsNoOp()
    {
        const string secret = "SECRET-SENTINEL@example.invalid";
        var unsupported = Fixture.Catalog(false, "git+https://" + secret + "/repo.git#main", "git+https://" + secret + "/repo.git#main");
        var error = Assert.Throws<InvalidDataException>(() => Plan(unsupported));
        Assert.DoesNotContain(secret, error.ToString(), StringComparison.Ordinal);

        var ordinary = Plan(Fixture.Catalog(false, "1.2.3", "1.2.3"));
        Assert.Empty(ordinary.Pins);
        Assert.Empty(ordinary.ChangedFiles);
        Assert.Empty(Plan(Fixture.Catalog(true, "2.3.4", "2.3.4")).Pins);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CurrentSelectedSourcePackageUrlCatalogIsNoOp(bool named)
    {
        const string packageUrl = "https://pkg.pr.new/@solidjs/start@dfb2020";

        var plan = Plan(Fixture.Catalog(named, packageUrl, packageUrl));

        Assert.Empty(plan.Pins);
        Assert.Empty(plan.ChangedFiles);
    }

    [Theory]
    [InlineData("https://github.com/org/repo.git#main")]
    [InlineData("https://gitlab.com/org/repo/-/archive/main/repo.tar.gz")]
    [InlineData("https://bitbucket.org/org/repo/get/main.tar.gz")]
    [InlineData("https://example.invalid/repo.git")]
    public void KnownHttpsGitCatalogFormsFailClosedAndRedacted(string value)
    {
        var error = Assert.Throws<InvalidDataException>(() => Plan(Fixture.Catalog(false, value, value)));

        Assert.Contains("unsupported", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(value, error.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://SECRET-SENTINEL@example.invalid/package.tgz")]
    [InlineData("https://example.invalid")]
    [InlineData("https://example.invalid/package.tgz#main")]
    [InlineData("https://example.invalid/bad path.tgz")]
    public void CredentialBearingOrMalformedPackageUrlsFailClosedAndRedacted(string value)
    {
        var error = Assert.Throws<InvalidDataException>(() => Plan(Fixture.Catalog(false, value, value)));

        Assert.Contains("unsupported", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(value, error.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET-SENTINEL", error.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void RootCatalogDefinitionsWorkAtTopLevelOrUnderWorkspaces(bool named, bool topLevel)
    {
        var plan = Plan(Fixture.Catalog(named, "1.2.3", "1.2.3", topLevel: topLevel));

        Assert.Empty(plan.Pins);
        Assert.Empty(plan.ChangedFiles);
    }

    [Fact]
    public void TopLevelCatalogDependencyWithMutableGitFailsRedacted()
    {
        const string mutable = "github:org/repo#main";
        var error = Assert.Throws<InvalidDataException>(() => Plan(Fixture.Catalog(false, mutable, mutable, topLevel: true)));

        Assert.Contains("unsupported Git", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(mutable, error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void SimultaneousTopLevelAndWorkspaceCatalogDefinitionsAreRejectedAsAmbiguous()
    {
        var error = Assert.Throws<InvalidDataException>(() => Plan(Fixture.Catalog(false, "1.2.3", "1.2.3", bothLocations: true)));

        Assert.Contains("ambiguous catalog definitions", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false, "mismatch")]
    [InlineData(true, "mismatch")]
    [InlineData(false, "duplicate-lock-entry")]
    [InlineData(true, "duplicate-lock-entry")]
    [InlineData(false, "duplicate-manifest-entry")]
    [InlineData(false, "duplicate-lock-catalog")]
    [InlineData(true, "duplicate-manifest-catalog")]
    public void CatalogEvidenceMustAgreeExactlyAndBeDuplicateSafe(bool named, string fault)
    {
        var fixture = Fixture.Catalog(named, "1.2.3", fault == "mismatch" ? "2.0.0" : "1.2.3", fault);

        var error = Assert.Throws<InvalidDataException>(() => Plan(fixture));

        Assert.True(error.Message.Contains("agree", StringComparison.OrdinalIgnoreCase) || error.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase), error.Message);
    }

    [Theory]
    [InlineData(".")]
    [InlineData("feature/.hidden")]
    [InlineData("feature/name.lock")]
    [InlineData("feature/a..b")]
    [InlineData("feature//name")]
    [InlineData("feature/name.")]
    [InlineData("feature/@{name")]
    [InlineData("@")]
    [InlineData("feature name")]
    [InlineData("feature~name")]
    [InlineData("feature^name")]
    [InlineData("feature:name")]
    [InlineData("feature?name")]
    [InlineData("feature*name")]
    [InlineData("feature[name")]
    [InlineData("feature\\name")]
    public void InvalidGitRefFormsAreRejectedGenerically(string gitRef)
    {
        var request = "github:org/repo#" + gitRef;
        var fixture = Fixture.Single(request: request, manifestRequest: request);
        var error = Assert.Throws<InvalidDataException>(() => Plan(fixture));
        Assert.Contains("unsupported mutable direct Git", error.Message, StringComparison.Ordinal);
        if (gitRef.Length > 2)
        {
            Assert.DoesNotContain(gitRef, error.ToString(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void InvalidGitRefSentinelIsRedacted()
    {
        const string sentinel = "SECRET-SENTINEL";
        var request = "github:org/repo#feature/@{" + sentinel;
        var error = Assert.Throws<InvalidDataException>(() => Plan(Fixture.Single(request: request, manifestRequest: request)));
        Assert.DoesNotContain(sentinel, error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void StrictUtf8RejectsInvalidBytesInNamesStringsAndComments()
    {
        var fixture = Fixture.Single();
        var invalidLockName = ReplaceAscii(fixture.Lock, "packages/app", [0xff]);
        Assert.Throws<InvalidDataException>(() => BunBuildInputNormalizer.AnalyzeLock(invalidLockName, "packages/app"));

        var analysis = BunBuildInputNormalizer.AnalyzeLock(fixture.Lock, "packages/app");
        var invalidManifestString = ReplaceAscii(fixture.Manifests["packages/app"], "@opencode-ai/app", [0xff]);
        Assert.Throws<InvalidDataException>(() => BunBuildInputNormalizer.CreatePlan(analysis, new Dictionary<string, byte[]> { ["packages/app/package.json"] = invalidManifestString }));

        var invalidComment = ReplaceAscii(fixture.Lock, "Bun text lock v1 fixture", [0xff]);
        Assert.Throws<InvalidDataException>(() => BunBuildInputNormalizer.AnalyzeLock(invalidComment, "packages/app"));
    }

    [Fact]
    public void UnpairedEscapedSurrogateIsRejectedAsGenericInvalidData()
    {
        var fixture = Fixture.Single(manifestOverride: "{ \"name\": \"@opencode-ai/app\", \"note\": \"\\uD800\", \"dependencies\": { \"ghostty-web\": \"" + MutableRequest + "\" } }");
        var error = Assert.Throws<InvalidDataException>(() => Plan(fixture));
        Assert.DoesNotContain("D800", error.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CommentsBetweenPropertyNameAndColonEscapedTargetAndMultibyteOffsetsAreSupported()
    {
        const string escapedRequest = "github:anomalyco/ghostty-web#ma\\u0069n";
        var manifest = "{ \"name\" /* 名 */ : \"@opencode-ai/app\", \"note\": \"" + MutableRequest + "\", /* " + MutableRequest + " */ \"dependencies\" /* between */ : { \"ghostty-web\" : \"" + escapedRequest + "\" } }";
        var fixture = Fixture.Single(manifestOverride: manifest);

        var result = Apply(Plan(fixture), fixture);
        var output = Utf8(result.Files["packages/app/package.json"]);

        Assert.Contains("/* 名 */", output, StringComparison.Ordinal);
        Assert.Contains("\"note\": \"" + MutableRequest + "\"", output, StringComparison.Ordinal);
        Assert.Contains("/* " + MutableRequest + " */", output, StringComparison.Ordinal);
        Assert.Contains("\"ghostty-web\" : \"" + PinnedRequest + "\"", output, StringComparison.Ordinal);
        Assert.DoesNotContain(escapedRequest, output, StringComparison.Ordinal);
    }

    [Fact]
    public void HashesAndFingerprintMatchIndependentFixedLfConstruction()
    {
        var fixture = Fixture.Single();
        var plan = Plan(fixture);
        var normalized = Apply(plan, fixture).Files;

        Assert.Equal(HexSha256(fixture.Lock), plan.SourceLockSha256);
        foreach (var change in plan.ChangedFiles)
        {
            Assert.Equal(HexSha256(InputFiles(fixture)[change.RelativePath]), change.SourceSha256);
            Assert.Equal(HexSha256(normalized[change.RelativePath]), change.NormalizedSha256);
        }

        var canonical = new StringBuilder("bun-text-lock-normalization\nschema\t2\nworkspace\tcGFja2FnZXMvYXBw\n");
        foreach (var pin in plan.Pins)
        {
            canonical.Append("pin");
            foreach (var field in new[] { pin.WorkspacePath, pin.WorkspaceName, pin.DependencyGroup, pin.DependencyKey, pin.SelectedPackageKey, pin.SourceRequest, pin.LockSelectedRequest })
            {
                canonical.Append('\t').Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(field)));
            }
            canonical.Append('\n');
        }
        foreach (var file in plan.ChangedFiles.OrderBy(static file => file.RelativePath, StringComparer.Ordinal))
        {
            canonical.Append("file");
            foreach (var field in new[] { file.RelativePath, file.SourceSha256, file.NormalizedSha256 })
            {
                canonical.Append('\t').Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(field)));
            }
            canonical.Append('\n');
        }

        Assert.Equal(HexSha256(Encoding.UTF8.GetBytes(canonical.ToString())), plan.Fingerprint);
    }

    [Fact]
    public void FingerprintMutatesForEveryIdentityBearingValidFixtureField()
    {
        var baseline = Plan(Fixture.Single()).Fingerprint;
        var variants = new[]
        {
            Plan(Fixture.Single(request: "github:anomalyco/ghostty-web#stable", manifestRequest: "github:anomalyco/ghostty-web#stable")).Fingerprint,
            Plan(Fixture.Single(commit: "513463a")).Fingerprint,
            Plan(Fixture.Single(integritySeed: 1)).Fingerprint,
            Plan(Fixture.From([new Workspace("packages/other", "@opencode-ai/app", [new Dependency("dependencies", "ghostty-web", MutableRequest, "ghostty-web", "anomalyco", "ghostty-web", "20bd361")])]), "packages/other").Fingerprint,
            Plan(Fixture.From([new Workspace("packages/app", "@opencode-ai/renamed", [new Dependency("dependencies", "ghostty-web", MutableRequest, "ghostty-web", "anomalyco", "ghostty-web", "20bd361")])])).Fingerprint,
            Plan(Fixture.From([new Workspace("packages/app", "@opencode-ai/app", [new Dependency("devDependencies", "ghostty-web", MutableRequest, "ghostty-web", "anomalyco", "ghostty-web", "20bd361")])])).Fingerprint,
            Plan(Fixture.From([new Workspace("packages/app", "@opencode-ai/app", [new Dependency("dependencies", "alias", MutableRequest, "alias", "anomalyco", "ghostty-web", "20bd361", "ghostty-web")])])).Fingerprint,
            Plan(Fixture.From([new Workspace("packages/app", "@opencode-ai/app", [new Dependency("dependencies", "ghostty-web", MutableRequest, "@opencode-ai/app/ghostty-web", "anomalyco", "ghostty-web", "20bd361")])])).Fingerprint,
            Plan(Fixture.Single(manifestOverride: "{\n  \"name\": \"@opencode-ai/app\",\n  \"dependencies\": { \"ghostty-web\": \"" + MutableRequest + "\" }\n}\n")).Fingerprint,
        };
        Assert.All(variants, fingerprint => Assert.NotEqual(baseline, fingerprint));
        Assert.Equal(variants.Length, variants.Distinct(StringComparer.Ordinal).Count());
    }

    private static BunBuildInputNormalizationPlan Plan(Fixture fixture, string? authoritativeWorkspacePath = null)
    {
        authoritativeWorkspacePath ??= fixture.Manifests.ContainsKey("packages/app") ? "packages/app" : string.Empty;
        var analysis = BunBuildInputNormalizer.AnalyzeLock(fixture.Lock, authoritativeWorkspacePath);
        return BunBuildInputNormalizer.CreatePlan(analysis, ManifestFiles(fixture, analysis.RequiredManifestRelativePaths));
    }

    private static BunBuildInputNormalizationResult Apply(BunBuildInputNormalizationPlan plan, Fixture fixture) =>
        BunBuildInputNormalizer.Apply(plan, InputFiles(plan, fixture));

    private static Dictionary<string, byte[]> ManifestFiles(Fixture fixture) =>
        fixture.Manifests.ToDictionary(
            static pair => pair.Key.Length == 0 ? "package.json" : pair.Key + "/package.json",
            static pair => pair.Value.ToArray(),
            StringComparer.Ordinal);

    private static Dictionary<string, byte[]> ManifestFiles(Fixture fixture, IReadOnlyList<string> requiredPaths)
    {
        var manifests = ManifestFiles(fixture);
        return requiredPaths.ToDictionary(static path => path, path => manifests[path], StringComparer.Ordinal);
    }

    private static Dictionary<string, byte[]> InputFiles(Fixture fixture)
    {
        var files = ManifestFiles(fixture);
        files.Add("bun.lock", fixture.Lock.ToArray());
        return files;
    }

    private static Dictionary<string, byte[]> InputFiles(BunBuildInputNormalizationPlan plan, Fixture fixture)
    {
        var files = InputFiles(fixture);
        return plan.InputFilePaths.ToDictionary(static path => path, path => files[path], StringComparer.Ordinal);
    }

    private static byte[] ReplaceOnly(byte[] source, string oldValue, string newValue)
    {
        var text = Utf8(source);
        var oldToken = "\"" + oldValue + "\"";
        Assert.Equal(1, Count(text, oldToken));
        return Bytes(text.Replace(oldToken, "\"" + newValue + "\"", StringComparison.Ordinal));
    }

    private static int Count(string text, string value)
    {
        var count = 0;
        for (var index = 0; (index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0; index += value.Length) count++;
        return count;
    }

    private static byte[] ReplaceAscii(byte[] source, string marker, byte[] replacement)
    {
        var markerBytes = Encoding.ASCII.GetBytes(marker);
        var index = source.AsSpan().IndexOf(markerBytes);
        Assert.True(index >= 0);
        return source[..index].Concat(replacement).Concat(source[(index + markerBytes.Length)..]).ToArray();
    }

    private static string HexSha256(byte[] value) => Convert.ToHexStringLower(SHA256.HashData(value));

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

        throw new InvalidOperationException("Unable to resolve repository root for Bun normalizer tests.");
    }

    private static string Tuple(string descriptorName, string owner, string repository, string commit, string algorithm, string? tag = null) =>
        $"[\"{descriptorName}@github:{owner}/{repository}#{commit}\", {{}}, \"{tag ?? $"{owner}-{repository}-{commit}"}\", \"{algorithm}-{Digest(algorithm)}\"]";

    private static string Digest(string algorithm)
    {
        var length = algorithm switch { "sha1" => 20, "sha256" => 32, "sha384" => 48, _ => 64 };
        return Convert.ToBase64String(new byte[length]);
    }

    private static byte[] Bytes(string value) => new UTF8Encoding(false, true).GetBytes(value);
    private static string Utf8(byte[] value) => new UTF8Encoding(false, true).GetString(value);

    private static IReadOnlyDictionary<string, byte[]> ManifestMap(params (string Path, string Content)[] values) =>
        values.ToDictionary(static value => value.Path, static value => Bytes(value.Content), StringComparer.Ordinal);

    private sealed record Dependency(string Group, string Key, string Request, string PackageKey, string Owner, string Repository, string Commit, string? TuplePackageName = null);
    private sealed record Workspace(string Path, string Name, IReadOnlyList<Dependency> Dependencies);

    private sealed record Fixture(byte[] Lock, IReadOnlyDictionary<string, byte[]> Manifests)
    {
        internal static Fixture Single(
            string request = MutableRequest,
            string? manifestRequest = null,
            string commit = "20bd361",
            string integrityAlgorithm = "sha512",
            string? fault = null,
            int lockVersion = 1,
            string? manifestOverride = null,
            byte integritySeed = 0)
        {
            var owner = fault == "repository-mismatch" ? "different" : "anomalyco";
            var resolvedCommit = fault == "non-commit-resolution" ? "main" : commit;
            var tag = fault == "descriptor-tag-mismatch" ? "anomalyco-ghostty-web-deadbee" : null;
            var algorithm = fault == "invalid-sri-algorithm" ? "md5" : integrityAlgorithm;
            var dependency = new Dependency("dependencies", "ghostty-web", request, "ghostty-web", owner, "ghostty-web", resolvedCommit);
            var tuple = fault == "invalid-tuple-shape"
                ? "[\"bad\", {}]"
                : Tuple("ghostty-web", owner, "ghostty-web", resolvedCommit, algorithm, tag);
            if (fault == "invalid-sri-length")
            {
                tuple = tuple.Replace(Digest(algorithm), Convert.ToBase64String(new byte[3]), StringComparison.Ordinal);
            }
            else if (fault == "invalid-sri-base64")
            {
                tuple = tuple.Replace(Digest(algorithm), "not+canonical===", StringComparison.Ordinal);
            }
            else if (integritySeed != 0)
            {
                var digest = Convert.FromBase64String(Digest(algorithm));
                digest[0] = integritySeed;
                tuple = tuple.Replace(Digest(algorithm), Convert.ToBase64String(digest), StringComparison.Ordinal);
            }

            var packageEntries = fault == "missing-package" ? string.Empty : $"\"ghostty-web\": {tuple},";
            if (fault == "duplicate-package") packageEntries += $"\"ghostty-web\": {tuple},";
            var workspace = new Workspace("packages/app", "@opencode-ai/app", [dependency]);
            var fixture = From([workspace], packageEntriesOverride: packageEntries, lockVersion: lockVersion);
            var manifest = manifestOverride ?? Manifest(workspace, new Dictionary<string, string>(StringComparer.Ordinal) { ["ghostty-web"] = manifestRequest ?? request });
            return fixture with { Manifests = ManifestMap(("packages/app", manifest)) };
        }

        internal static Fixture Catalog(
            bool named,
            string lockValue,
            string manifestValue,
            string? fault = null,
            bool topLevel = false,
            bool bothLocations = false,
            string? requestOverride = null,
            string catalogName = "shared")
        {
            var request = requestOverride ?? (named ? "catalog:" + catalogName : "catalog:");
            var lockEntry = $"\"catalog-dep\": {Quote(lockValue)}";
            var manifestEntry = $"\"catalog-dep\": {Quote(manifestValue)}";
            if (fault == "duplicate-lock-entry") lockEntry += ", " + lockEntry;
            if (fault == "duplicate-manifest-entry") manifestEntry += ", " + manifestEntry;
            var lockCatalog = named ? $"\"catalogs\": {{ {Quote(catalogName)}: {{ {lockEntry} }} }}" : $"\"catalog\": {{ {lockEntry} }}";
            var manifestCatalog = named ? $"\"catalogs\": {{ {Quote(catalogName)}: {{ {manifestEntry} }} }}" : $"\"catalog\": {{ {manifestEntry} }}";
            if (fault == "duplicate-lock-catalog") lockCatalog += ", " + lockCatalog;
            if (fault == "duplicate-manifest-catalog") manifestCatalog += ", " + manifestCatalog;
            var lockText = $"{{ \"lockfileVersion\": 1, \"workspaces\": {{ \"\": {{ \"name\": \"root\", \"dependencies\": {{ \"catalog-dep\": {Quote(request)} }} }} }}, \"packages\": {{}}, {lockCatalog} }}";
            var workspaceCatalog = topLevel && !bothLocations ? string.Empty : manifestCatalog;
            var topLevelCatalog = topLevel || bothLocations ? ", " + manifestCatalog : string.Empty;
            var manifest = $"{{ \"name\": \"root\", \"workspaces\": {{ {workspaceCatalog} }}, \"dependencies\": {{ \"catalog-dep\": {Quote(request)} }}{topLevelCatalog} }}";
            return new Fixture(Bytes(lockText), ManifestMap(("", manifest)));
        }

        internal static Fixture From(
            IReadOnlyList<Workspace> workspaces,
            string additionalPackages = "",
            string? packageEntriesOverride = null,
            int lockVersion = 1)
        {
            var workspaceText = string.Join(",\n", workspaces.Select(LockWorkspace));
            var packages = packageEntriesOverride ?? string.Join("\n", workspaces.SelectMany(static workspace => workspace.Dependencies)
                .GroupBy(static dependency => dependency.PackageKey, StringComparer.Ordinal)
                .Select(static group => group.First())
                .Select(static dependency =>
                $"\"{dependency.PackageKey}\": {Tuple(dependency.TuplePackageName ?? dependency.Key, dependency.Owner, dependency.Repository, dependency.Commit, "sha256")},"));
            var lockText = $$"""
                {
                  // Bun text lock v1 fixture
                  "lockfileVersion": {{lockVersion}},
                  "workspaces": {
                    {{workspaceText}},
                  },
                  "packages": {
                    {{additionalPackages}}
                    {{packages}}
                  },
                }
                """;
            return new Fixture(
                Bytes(lockText),
                workspaces.ToDictionary(static workspace => workspace.Path, static workspace => Bytes(Manifest(workspace)), StringComparer.Ordinal));
        }

        internal static Fixture WithDuplicate(string fragment)
        {
            string lockText;
            string manifest;
            if (fragment.StartsWith("\"lockfileVersion\"", StringComparison.Ordinal))
            {
                lockText = "{ " + fragment + ", \"workspaces\": {}, \"packages\": {} }";
                return new Fixture(Bytes(lockText), new Dictionary<string, byte[]>());
            }

            if (fragment.StartsWith("\"packages/app\"", StringComparison.Ordinal))
            {
                lockText = "{ \"lockfileVersion\": 1, \"workspaces\": { " + fragment + " }, \"packages\": {} }";
                manifest = "{ \"name\": \"@opencode-ai/app\" }";
                return new Fixture(Bytes(lockText), ManifestMap(("packages/app", manifest)));
            }

            var workspaceBody = fragment.StartsWith("\"name\"", StringComparison.Ordinal)
                ? fragment
                : "\"name\": \"@opencode-ai/app\", " + fragment;
            lockText = "{ \"lockfileVersion\": 1, \"workspaces\": { \"packages/app\": { " + workspaceBody + " } }, \"packages\": {} }";
            manifest = "{ \"name\": \"@opencode-ai/app\", " + (fragment.StartsWith("\"dependencies\"", StringComparison.Ordinal) ? fragment : "\"dependencies\": { " + fragment + " }") + " }";
            return new Fixture(Bytes(lockText), ManifestMap(("packages/app", manifest)));
        }

        private static string LockWorkspace(Workspace workspace)
        {
            var groups = workspace.Dependencies
                .GroupBy(static dependency => dependency.Group, StringComparer.Ordinal)
                .Select(group => $"\"{group.Key}\": {{ {string.Join(", ", group.Select(static dependency => $"\"{dependency.Key}\": \"{dependency.Request}\""))} }}");
            return $"{Quote(workspace.Path)}: {{ \"name\": {Quote(workspace.Name)}, {string.Join(", ", groups)} }}";
        }

        private static string Manifest(Workspace workspace, IReadOnlyDictionary<string, string>? requestOverrides = null)
        {
            var groups = workspace.Dependencies
                .GroupBy(static dependency => dependency.Group, StringComparer.Ordinal)
                .Select(group => $"\"{group.Key}\": {{ {string.Join(", ", group.Select(dependency => $"\"{dependency.Key}\": \"{(requestOverrides is not null && requestOverrides.TryGetValue(dependency.Key, out var request) ? request : dependency.Request)}\""))} }}");
            return $"{{ \"name\": \"{workspace.Name}\", {string.Join(", ", groups)} }}";
        }

        private static string Quote(string value) => System.Text.Json.JsonSerializer.Serialize(value);
    }
}
