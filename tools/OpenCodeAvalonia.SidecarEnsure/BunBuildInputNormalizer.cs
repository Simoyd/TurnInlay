using System.Buffers.Text;
using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace OpenCodeAvalonia.SidecarEnsure;

internal static partial class BunBuildInputNormalizer
{
    internal const int SchemaVersion = 2;

    private static readonly string[] DependencyGroups =
    [
        "dependencies",
        "devDependencies",
        "optionalDependencies",
        "peerDependencies",
    ];

    internal static BunBuildInputLockAnalysis AnalyzeLock(byte[] bunLock, string authoritativeWorkspacePath)
    {
        ArgumentNullException.ThrowIfNull(bunLock);
        ValidateWorkspacePath(authoritativeWorkspacePath);
        var sourceLock = (byte[])bunLock.Clone();
        var lockRoot = ParseObject(sourceLock, "Bun lockfile");
        var version = RequireUnique(lockRoot, "lockfileVersion", "Bun lockfile");
        if (version.Kind != JsonNodeKind.Number || !version.TryGetInt32(out var lockfileVersion) || lockfileVersion != 1)
        {
            throw SafeFailure("Only Bun text lockfile version 1 is supported.");
        }

        var workspaces = RequireObject(RequireUnique(lockRoot, "workspaces", "Bun lockfile"), "Bun lockfile workspaces");
        var packages = RequireObject(RequireUnique(lockRoot, "packages", "Bun lockfile"), "Bun lockfile packages");
        RejectDuplicateProperties(workspaces, "Bun lockfile workspaces");

        var workspaceEntries = new Dictionary<string, WorkspaceEvidence>(StringComparer.Ordinal);
        foreach (var property in workspaces.Properties)
        {
            var workspacePath = property.Name;
            ValidateWorkspacePath(workspacePath);
            var lockWorkspace = RequireObject(property.Value, "Bun lockfile workspace");
            var name = RequireSafePackageName(RequireString(RequireUnique(lockWorkspace, "name", "Bun lockfile workspace"), "Bun lockfile workspace name"), "workspace name");
            workspaceEntries.Add(workspacePath, new WorkspaceEvidence(workspacePath, name, lockWorkspace));
        }

        if (!workspaceEntries.ContainsKey(authoritativeWorkspacePath))
        {
            throw SafeFailure("The authoritative Bun build workspace path is missing from the lockfile.");
        }

        var requiredWorkspacePaths = authoritativeWorkspacePath.Length == 0
            ? new[] { string.Empty }
            : workspaceEntries.ContainsKey(string.Empty)
                ? new[] { string.Empty, authoritativeWorkspacePath }
                : new[] { authoritativeWorkspacePath };
        var descriptors = requiredWorkspacePaths
            .Select(path => workspaceEntries[path])
            .OrderBy(static workspace => workspace.Path, StringComparer.Ordinal)
            .Select(static workspace => new BunBuildInputWorkspaceDescriptor(workspace.Path, workspace.Name, ManifestFilePath(workspace.Path)))
            .ToArray();
        return new BunBuildInputLockAnalysis(
            sourceLock,
            lockRoot,
            packages,
            workspaceEntries,
            descriptors,
            authoritativeWorkspacePath,
            Sha256Hex(sourceLock));
    }

    internal static BunBuildInputNormalizationPlan CreatePlan(
        BunBuildInputLockAnalysis lockAnalysis,
        IReadOnlyDictionary<string, byte[]> manifestFiles)
    {
        ArgumentNullException.ThrowIfNull(lockAnalysis);
        ArgumentNullException.ThrowIfNull(manifestFiles);

        var sourceManifests = CloneFiles(manifestFiles, "Workspace manifest inputs are invalid or ambiguous.");
        var requiredPaths = lockAnalysis.RequiredManifestRelativePaths;
        if (sourceManifests.Count != requiredPaths.Count ||
            sourceManifests.Keys.Any(path => !requiredPaths.Contains(path, StringComparer.Ordinal)))
        {
            throw SafeFailure("The exact manifest files required by the Bun lock analysis were not supplied.");
        }

        return Analyze(lockAnalysis, sourceManifests);
    }

    internal static BunBuildInputNormalizationResult Apply(
        BunBuildInputNormalizationPlan plan,
        IReadOnlyDictionary<string, byte[]> inputFiles)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(inputFiles);

        var currentFiles = CloneFiles(inputFiles, "Bun normalization file inputs are invalid or ambiguous.");
        if (!plan.HasExactInputPaths(currentFiles.Keys))
        {
            throw SafeFailure("Bun normalization requires the complete exact planned file set.");
        }

        var normalizedFiles = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var path in plan.InputFilePaths)
        {
            if (!plan.TryGetExpectedContent(path, currentFiles[path], out var normalized))
            {
                throw SafeFailure("Bun normalization input drifted after the plan was created.");
            }

            normalizedFiles.Add(path, normalized);
        }

        VerifyNormalized(plan, normalizedFiles);
        return new BunBuildInputNormalizationResult(normalizedFiles);
    }

    internal static void VerifyNormalized(
        BunBuildInputNormalizationPlan plan,
        IReadOnlyDictionary<string, byte[]> normalizedFiles)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(normalizedFiles);
        var files = CloneFiles(normalizedFiles, "Bun normalization verification inputs are invalid or ambiguous.");
        if (!plan.HasExactInputPaths(files.Keys))
        {
            throw SafeFailure("Bun normalization verification requires the complete exact planned file set.");
        }

        foreach (var path in plan.InputFilePaths)
        {
            if (!plan.MatchesNormalizedContent(path, files[path]))
            {
                throw SafeFailure("Bun normalization verification rejected source, mixed, or drifted inputs.");
            }
        }

        var normalizedLockAnalysis = AnalyzeLock(files["bun.lock"], plan.AuthoritativeWorkspacePath);
        var normalizedManifests = files
            .Where(static pair => !string.Equals(pair.Key, "bun.lock", StringComparison.Ordinal))
            .ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);
        var remainingPlan = CreatePlan(normalizedLockAnalysis, normalizedManifests);
        if (remainingPlan.Pins.Count != 0 || remainingPlan.ChangedFiles.Count != 0)
        {
            throw SafeFailure("Bun normalization verification found remaining mutable dependency declarations.");
        }
    }

    private static BunBuildInputNormalizationPlan Analyze(
        BunBuildInputLockAnalysis lockAnalysis,
        IReadOnlyDictionary<string, byte[]> sourceManifestFiles)
    {
        var sourceLock = lockAnalysis.CopySourceLock();
        var lockRoot = (JsonNode)lockAnalysis.LockRoot;
        var packages = (JsonNode)lockAnalysis.Packages;
        var workspaceEntries = (IReadOnlyDictionary<string, WorkspaceEvidence>)lockAnalysis.WorkspaceEntries;

        var parsedManifests = new Dictionary<string, JsonNode>(StringComparer.Ordinal);
        foreach (var workspace in lockAnalysis.Workspaces)
        {
            var workspacePath = workspace.WorkspacePath;
            var manifestBytes = sourceManifestFiles[workspace.ManifestRelativePath];
            var manifest = ParseObject(manifestBytes, "workspace manifest");
            var manifestName = RequireSafePackageName(RequireString(RequireUnique(manifest, "name", "workspace manifest"), "workspace manifest name"), "workspace name");
            if (!string.Equals(manifestName, workspaceEntries[workspacePath].Name, StringComparison.Ordinal))
            {
                throw SafeFailure("A workspace manifest name does not agree with the Bun lock workspace.");
            }

            parsedManifests.Add(workspacePath, manifest);
        }

        var rootManifest = parsedManifests.GetValueOrDefault(string.Empty);
        var pins = new List<PlannedPin>();
        var authoritativeWorkspace = workspaceEntries[lockAnalysis.AuthoritativeWorkspacePath];
        var authoritativeManifest = parsedManifests[authoritativeWorkspace.Path];
        var candidateGroupsByKey = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        foreach (var groupName in DependencyGroups)
        {
                var lockGroup = OptionalUniqueObject(authoritativeWorkspace.LockNode, groupName, "Bun lock workspace");
                var manifestGroup = OptionalUniqueObject(authoritativeManifest, groupName, "workspace manifest");
                if (lockGroup is not null)
                {
                    RejectDuplicateProperties(lockGroup, "Bun lock dependency group");
                }

                if (manifestGroup is not null)
                {
                    RejectDuplicateProperties(manifestGroup, "workspace manifest dependency group");
                }

                var dependencyKeys = (lockGroup?.Properties.Select(static property => property.Name) ?? [])
                    .Concat(manifestGroup?.Properties.Select(static property => property.Name) ?? [])
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(static key => key, StringComparer.Ordinal);

                foreach (var dependencyKey in dependencyKeys)
                {
                    RequireSafePackageName(dependencyKey, "dependency key");
                    var lockDeclaration = lockGroup?.FindUnique(dependencyKey);
                    var manifestDeclaration = manifestGroup?.FindUnique(dependencyKey);
                    var lockRequest = lockDeclaration is null ? null : RequireString(lockDeclaration, "Bun lock dependency request");
                    var manifestRequest = manifestDeclaration is null ? null : RequireString(manifestDeclaration, "workspace manifest dependency request");
                    var context = DependencyContext(authoritativeWorkspace.Path, groupName, dependencyKey);
                    var lockKind = ClassifyRequest(lockRequest);
                    var manifestKind = ClassifyRequest(manifestRequest);

                    if (lockKind == RequestKind.Catalog || manifestKind == RequestKind.Catalog)
                    {
                        if (lockDeclaration is null || manifestDeclaration is null ||
                            !string.Equals(lockRequest, manifestRequest, StringComparison.Ordinal))
                        {
                            throw SafeFailure($"{context} catalog request does not agree between the manifest and Bun lock workspace.");
                        }

                        ValidateCatalogRequest(lockRoot, rootManifest, dependencyKey, lockRequest!, context);
                        continue;
                    }

                    if (lockKind == RequestKind.Unrelated && manifestKind == RequestKind.Unrelated)
                    {
                        continue;
                    }

                    if (lockKind == RequestKind.Unsupported || manifestKind == RequestKind.Unsupported)
                    {
                        throw SafeFailure($"{context} uses an unsupported mutable direct Git request.");
                    }

                    if (lockDeclaration is null || manifestDeclaration is null ||
                        !string.Equals(lockRequest, manifestRequest, StringComparison.Ordinal))
                    {
                        throw SafeFailure($"{context} direct Git request does not agree between the manifest and Bun lock workspace.");
                    }

                    if (!candidateGroupsByKey.TryGetValue(dependencyKey, out var groups))
                    {
                        groups = new HashSet<string>(StringComparer.Ordinal);
                        candidateGroupsByKey.Add(dependencyKey, groups);
                    }

                    groups.Add(groupName);
                    if (groups.Count > 1)
                    {
                        throw SafeFailure($"{context} direct Git dependency key appears in multiple dependency groups in one workspace.");
                    }

                    var request = ParseCanonicalRequest(lockRequest!);
                    var packageKey = SelectPackageKey(packages, authoritativeWorkspace, dependencyKey);
                    var tuple = ValidateResolutionTuple(packages, packageKey, request, context);
                    if (request.IsCommit)
                    {
                        if (!string.Equals(request.Ref, tuple.Commit, StringComparison.Ordinal))
                        {
                            throw SafeFailure($"{context} pinned direct Git request does not agree with its Bun lock resolution.");
                        }

                        continue;
                    }

                    var selectedRequest = $"github:{request.Owner}/{request.Repository}#{tuple.Commit}";
                    pins.Add(new PlannedPin(
                        authoritativeWorkspace.Path,
                        authoritativeWorkspace.Name,
                        groupName,
                        dependencyKey,
                        packageKey,
                        lockRequest!,
                        selectedRequest,
                        lockDeclaration!.StringTokenSpan,
                        manifestDeclaration!.StringTokenSpan));
                }
        }

        pins.Sort(PlannedPinComparer.Instance);
        var lockReplacements = pins.Select(static pin => new Replacement(pin.LockSpan, pin.LockSelectedRequest)).ToArray();
        var normalizedLock = ReplaceStringTokens(sourceLock, lockReplacements);
        var normalizedManifestFiles = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var workspace in lockAnalysis.Workspaces)
        {
            var workspacePath = workspace.WorkspacePath;
            var sourceManifest = sourceManifestFiles[workspace.ManifestRelativePath];
            var replacements = pins
                .Where(pin => string.Equals(pin.WorkspacePath, workspacePath, StringComparison.Ordinal))
                .Select(static pin => new Replacement(pin.ManifestSpan, pin.LockSelectedRequest))
                .ToArray();
            normalizedManifestFiles.Add(workspace.ManifestRelativePath, ReplaceStringTokens(sourceManifest, replacements));
        }

        var changedFiles = new List<BunBuildInputFileChange>();
        if (!sourceLock.AsSpan().SequenceEqual(normalizedLock))
        {
            changedFiles.Add(CreateFileChange("bun.lock", sourceLock, normalizedLock));
        }

        foreach (var workspace in lockAnalysis.Workspaces)
        {
            var source = sourceManifestFiles[workspace.ManifestRelativePath];
            var normalized = normalizedManifestFiles[workspace.ManifestRelativePath];
            if (!source.AsSpan().SequenceEqual(normalized))
            {
                changedFiles.Add(CreateFileChange(workspace.ManifestRelativePath, source, normalized));
            }
        }

        var descriptors = pins.Select(static pin => pin.ToDescriptor()).ToArray();
        var fingerprint = ComputeFingerprint(descriptors, changedFiles, lockAnalysis.AuthoritativeWorkspacePath);
        var allSourceFiles = new Dictionary<string, byte[]>(StringComparer.Ordinal) { ["bun.lock"] = (byte[])sourceLock.Clone() };
        var allNormalizedFiles = new Dictionary<string, byte[]>(StringComparer.Ordinal) { ["bun.lock"] = normalizedLock };
        foreach (var workspace in lockAnalysis.Workspaces)
        {
            allSourceFiles.Add(workspace.ManifestRelativePath, (byte[])sourceManifestFiles[workspace.ManifestRelativePath].Clone());
            allNormalizedFiles.Add(workspace.ManifestRelativePath, normalizedManifestFiles[workspace.ManifestRelativePath]);
        }

        return new BunBuildInputNormalizationPlan(
            descriptors,
            changedFiles,
            fingerprint,
            lockAnalysis.SourceLockSha256,
            lockAnalysis.AuthoritativeWorkspacePath,
            allSourceFiles,
            allNormalizedFiles);
    }

    private static ResolutionTuple ValidateResolutionTuple(JsonNode packages, string packageKey, CanonicalRequest request, string context)
    {
        var packageProperty = packages.FindUnique(packageKey)
            ?? throw SafeFailure($"{context} is missing its mapped Bun direct Git package resolution.");
        var tuple = packageProperty;
        if (tuple.Kind != JsonNodeKind.Array || tuple.Items.Count != 4 ||
            tuple.Items[0].Kind != JsonNodeKind.String || tuple.Items[1].Kind != JsonNodeKind.Object ||
            tuple.Items[2].Kind != JsonNodeKind.String || tuple.Items[3].Kind != JsonNodeKind.String)
        {
            throw SafeFailure($"{context} mapped Bun direct Git package resolution is not a supported four-item tuple.");
        }

        var descriptor = tuple.Items[0].StringValue!;
        var marker = descriptor.LastIndexOf("@github:", StringComparison.Ordinal);
        if (marker <= 0)
        {
            throw SafeFailure($"{context} mapped Bun direct Git package descriptor is unsupported.");
        }

        RequireSafePackageName(descriptor[..marker], "package descriptor name");

        CanonicalRequest resolved;
        try
        {
            resolved = ParseCanonicalRequest(descriptor[(marker + 1)..]);
        }
        catch (InvalidDataException)
        {
            throw SafeFailure($"{context} mapped Bun direct Git package descriptor is unsupported.");
        }

        if (!resolved.IsCommit)
        {
            throw SafeFailure($"{context} mapped Bun direct Git package resolution does not select a supported commit.");
        }

        if (!string.Equals(request.Owner, resolved.Owner, StringComparison.Ordinal) ||
            !string.Equals(request.Repository, resolved.Repository, StringComparison.Ordinal))
        {
            throw SafeFailure($"{context} mapped Bun direct Git package resolution does not agree with the requested repository.");
        }

        var expectedTag = $"{resolved.Owner}-{resolved.Repository}-{resolved.Ref}";
        if (!string.Equals(tuple.Items[2].StringValue, expectedTag, StringComparison.Ordinal))
        {
            throw SafeFailure($"{context} mapped Bun direct Git descriptor and tag do not agree.");
        }

        ValidateIntegrity(tuple.Items[3].StringValue!, context);
        return new ResolutionTuple(resolved.Ref);
    }

    private static string SelectPackageKey(JsonNode packages, WorkspaceEvidence workspace, string dependencyKey)
    {
        if (workspace.Path.Length > 0)
        {
            var nested = $"{workspace.Name}/{dependencyKey}";
            if (packages.CountProperties(nested) > 0)
            {
                packages.RequireAtMostOne(nested, "Bun lock packages");
                return nested;
            }
        }

        packages.RequireAtMostOne(dependencyKey, "Bun lock packages");
        return dependencyKey;
    }

    private static void ValidateCatalogRequest(
        JsonNode lockRoot,
        JsonNode? rootManifest,
        string dependencyKey,
        string catalogRequest,
        string context)
    {
        if (rootManifest is null)
        {
            throw SafeFailure($"{context} requires the root workspace manifest for catalog resolution.");
        }

        var catalogName = catalogRequest["catalog:".Length..].Trim(' ', '\t', '\r', '\n', '\v', '\f');
        var lockContainerName = catalogName.Length == 0 ? "catalog" : "catalogs";
        var lockContainer = RequireObject(
            RequireUnique(lockRoot, lockContainerName, "Bun lockfile catalog evidence"),
            "Bun lockfile catalog evidence");
        var manifestContainer = ResolveManifestCatalogContainer(rootManifest, lockContainerName);

        JsonNode lockCatalog = lockContainer;
        JsonNode manifestCatalog = manifestContainer;
        if (catalogName.Length > 0)
        {
            lockCatalog = RequireObject(RequireUnique(lockContainer, catalogName, "Bun lockfile named catalog"), "Bun lockfile named catalog");
            manifestCatalog = RequireObject(RequireUnique(manifestContainer, catalogName, "root workspace manifest named catalog"), "root workspace manifest named catalog");
        }

        var lockValue = RequireString(RequireUnique(lockCatalog, dependencyKey, "Bun lockfile catalog"), "Bun lockfile catalog dependency");
        var manifestValue = RequireString(RequireUnique(manifestCatalog, dependencyKey, "root workspace manifest catalog"), "root workspace manifest catalog dependency");
        if (!string.Equals(lockValue, manifestValue, StringComparison.Ordinal))
        {
            throw SafeFailure($"{context} catalog entry does not agree between the root manifest and Bun lock.");
        }

        var resolvedKind = ClassifyRequest(lockValue);
        if (resolvedKind is RequestKind.Unsupported or RequestKind.Canonical)
        {
            throw SafeFailure($"{context} resolves through a catalog to an unsupported Git request.");
        }

        if (resolvedKind == RequestKind.Catalog)
        {
            throw SafeFailure($"{context} uses unsupported catalog indirection.");
        }

        if (!IsProvenNonGitCatalogValue(lockValue))
        {
            throw SafeFailure($"{context} resolves through a catalog to an unsupported dependency request.");
        }
    }

    private static bool IsProvenNonGitCatalogValue(string value)
    {
        if (value.Length == 0 || value.Any(char.IsControl))
        {
            return false;
        }

        // Native CLI catalogs alias TypeScript packages to exact registry versions.
        // These are not Git requests and need no rewriting; frozen Bun install owns resolution.
        if (value.StartsWith("npm:", StringComparison.Ordinal))
        {
            return PinnedNpmAliasRegex().IsMatch(value);
        }

        if (value.StartsWith("workspace:", StringComparison.Ordinal) ||
            value.StartsWith("file:", StringComparison.Ordinal) ||
            value.StartsWith("link:", StringComparison.Ordinal) ||
            value.StartsWith("patch:", StringComparison.Ordinal))
        {
            return true;
        }

        if (value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return IsProvenNonGitPackageUrl(value);
        }

        // Bun's protocol-free values can otherwise become hosted Git shorthand
        // or SCP-like Git locations. Keep only registry version/range/tag forms.
        return value.IndexOfAny(['/', '\\', ':', '@']) < 0;
    }

    private static bool IsProvenNonGitPackageUrl(string value)
    {
        if (value.Any(char.IsWhiteSpace) || value.Contains('\\') ||
            !Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            string.IsNullOrEmpty(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo) ||
            uri.AbsolutePath.Length <= 1 || !string.IsNullOrEmpty(uri.Fragment))
        {
            return false;
        }

        // Bun treats HTTP(S) package/tarball URLs as non-Git specs, but retain
        // fail-closed handling for recognizable hosted-Git and .git URL forms.
        var host = uri.IdnHost;
        if (host.Equals("github.com", StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith(".github.com", StringComparison.OrdinalIgnoreCase) ||
            host.Equals("gitlab.com", StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith(".gitlab.com", StringComparison.OrdinalIgnoreCase) ||
            host.Equals("bitbucket.org", StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith(".bitbucket.org", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return !uri.AbsolutePath.EndsWith(".git", StringComparison.OrdinalIgnoreCase);
    }

    private static JsonNode ResolveManifestCatalogContainer(JsonNode rootManifest, string containerName)
    {
        rootManifest.RequireAtMostOne(containerName, "root workspace manifest");
        rootManifest.RequireAtMostOne("workspaces", "root workspace manifest");

        var topLevel = rootManifest.FindUnique(containerName);
        JsonNode? underWorkspaces = null;
        var workspaces = rootManifest.FindUnique("workspaces");
        if (workspaces?.Kind == JsonNodeKind.Object)
        {
            workspaces.RequireAtMostOne(containerName, "root workspace manifest workspaces");
            underWorkspaces = workspaces.FindUnique(containerName);
        }

        if (topLevel is not null && underWorkspaces is not null)
        {
            throw SafeFailure("The root workspace manifest contains ambiguous catalog definitions.");
        }

        var selected = topLevel ?? underWorkspaces
            ?? throw SafeFailure("The root workspace manifest is missing required catalog evidence.");
        return RequireObject(selected, "root workspace manifest catalog evidence");
    }

    private static void ValidateIntegrity(string integrity, string context)
    {
        var separator = integrity.IndexOf('-');
        if (separator <= 0 || separator == integrity.Length - 1 || integrity.IndexOf('-', separator + 1) >= 0)
        {
            throw SafeFailure($"{context} mapped Bun direct Git package has invalid SRI integrity.");
        }

        var expectedLength = integrity[..separator] switch
        {
            "sha1" => 20,
            "sha256" => 32,
            "sha384" => 48,
            "sha512" => 64,
            _ => 0,
        };
        if (expectedLength == 0)
        {
            throw SafeFailure($"{context} mapped Bun direct Git package uses an unsupported SRI algorithm.");
        }

        var encoded = Encoding.ASCII.GetBytes(integrity[(separator + 1)..]);
        Span<byte> digest = stackalloc byte[64];
        if (Base64.DecodeFromUtf8(encoded, digest, out var consumed, out var written) != System.Buffers.OperationStatus.Done ||
            consumed != encoded.Length || written != expectedLength ||
            !string.Equals(Convert.ToBase64String(digest[..written]), integrity[(separator + 1)..], StringComparison.Ordinal))
        {
            throw SafeFailure($"{context} mapped Bun direct Git package has invalid SRI integrity.");
        }
    }

    private static RequestKind ClassifyRequest(string? request)
    {
        if (request is null)
        {
            return RequestKind.Unrelated;
        }

        // Bun classifies every exact, case-sensitive catalog: prefix as the
        // catalog protocol, then trims the catalog name during parsing.
        if (request.StartsWith("catalog:", StringComparison.Ordinal))
        {
            return RequestKind.Catalog;
        }

        if (CanonicalRequestRegex().IsMatch(request))
        {
            var gitRef = CanonicalRequestRegex().Match(request).Groups["ref"].Value;
            return IsValidGitRef(gitRef) ? RequestKind.Canonical : RequestKind.Unsupported;
        }

        if (request.StartsWith("github:", StringComparison.OrdinalIgnoreCase) ||
            request.StartsWith("git:", StringComparison.OrdinalIgnoreCase) ||
            request.StartsWith("git+", StringComparison.OrdinalIgnoreCase) ||
            request.StartsWith("git@", StringComparison.OrdinalIgnoreCase) ||
            request.StartsWith("ssh:", StringComparison.OrdinalIgnoreCase) ||
            request.StartsWith("gitlab:", StringComparison.OrdinalIgnoreCase) ||
            request.StartsWith("bitbucket:", StringComparison.OrdinalIgnoreCase) ||
            request.Contains("github.com", StringComparison.OrdinalIgnoreCase) ||
            HttpGitUrlRegex().IsMatch(request) ||
            GitHubShorthandRegex().IsMatch(request))
        {
            return RequestKind.Unsupported;
        }

        return RequestKind.Unrelated;
    }

    private static CanonicalRequest ParseCanonicalRequest(string request)
    {
        var match = CanonicalRequestRegex().Match(request);
        if (!match.Success)
        {
            throw SafeFailure("A canonical GitHub dependency request is malformed.");
        }

        var owner = match.Groups["owner"].Value;
        var repository = match.Groups["repo"].Value;
        var gitRef = match.Groups["ref"].Value;
        if (!IsValidGitRef(gitRef))
        {
            throw SafeFailure("A canonical GitHub dependency request has an unsupported Git ref.");
        }

        return new CanonicalRequest(owner, repository, gitRef, CommitRegex().IsMatch(gitRef));
    }

    private static bool IsValidGitRef(string gitRef)
    {
        if (gitRef.Length == 0 || gitRef == "@" || gitRef.EndsWith('/') ||
            gitRef.EndsWith('.') || gitRef.Contains("..", StringComparison.Ordinal) ||
            gitRef.Contains("//", StringComparison.Ordinal) || gitRef.Contains("@{", StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var character in gitRef)
        {
            if (character < 0x20 || character == 0x7f || character is ' ' or '~' or '^' or ':' or '?' or '*' or '[' or '\\')
            {
                return false;
            }
        }

        return gitRef.Split('/').All(static component =>
            component.Length > 0 &&
            !component.StartsWith(".", StringComparison.Ordinal) &&
            !component.EndsWith(".lock", StringComparison.Ordinal));
    }

    private static byte[] ReplaceStringTokens(byte[] source, IReadOnlyList<Replacement> replacements)
    {
        if (replacements.Count == 0)
        {
            return (byte[])source.Clone();
        }

        var ordered = replacements.OrderBy(static replacement => replacement.Span.Start).ToArray();
        for (var index = 1; index < ordered.Length; index++)
        {
            if (ordered[index - 1].Span.End > ordered[index].Span.Start)
            {
                throw SafeFailure("Bun normalization token spans overlap.");
            }
        }

        using var output = new MemoryStream(source.Length + (ordered.Length * 32));
        var position = 0;
        foreach (var replacement in ordered)
        {
            output.Write(source, position, replacement.Span.Start - position);
            var token = JsonSerializer.SerializeToUtf8Bytes(replacement.Value);
            output.Write(token);
            position = replacement.Span.End;
        }

        output.Write(source, position, source.Length - position);
        return output.ToArray();
    }

    private static string ComputeFingerprint(
        IReadOnlyList<BunBuildInputPinDescriptor> pins,
        IReadOnlyList<BunBuildInputFileChange> files,
        string authoritativeWorkspacePath)
    {
        var canonical = new StringBuilder();
        canonical.Append("bun-text-lock-normalization\n");
        canonical.Append("schema\t").Append(SchemaVersion).Append('\n');
        canonical.Append("workspace");
        AppendField(canonical, authoritativeWorkspacePath);
        canonical.Append('\n');
        foreach (var pin in pins)
        {
            canonical.Append("pin");
            AppendField(canonical, pin.WorkspacePath);
            AppendField(canonical, pin.WorkspaceName);
            AppendField(canonical, pin.DependencyGroup);
            AppendField(canonical, pin.DependencyKey);
            AppendField(canonical, pin.SelectedPackageKey);
            AppendField(canonical, pin.SourceRequest);
            AppendField(canonical, pin.LockSelectedRequest);
            canonical.Append('\n');
        }

        foreach (var file in files.OrderBy(static file => file.RelativePath, StringComparer.Ordinal))
        {
            canonical.Append("file");
            AppendField(canonical, file.RelativePath);
            AppendField(canonical, file.SourceSha256);
            AppendField(canonical, file.NormalizedSha256);
            canonical.Append('\n');
        }

        return Sha256Hex(Encoding.UTF8.GetBytes(canonical.ToString()));
    }

    private static void AppendField(StringBuilder builder, string value)
    {
        builder.Append('\t').Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(value)));
    }

    private static BunBuildInputFileChange CreateFileChange(string path, byte[] source, byte[] normalized) =>
        new(path, Sha256Hex(source), Sha256Hex(normalized));

    private static string Sha256Hex(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));

    private static Dictionary<string, byte[]> CloneFiles(IReadOnlyDictionary<string, byte[]> files, string failureMessage)
    {
        var clone = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var (path, content) in files)
        {
            if (path is null || content is null || !clone.TryAdd(path, (byte[])content.Clone()))
            {
                throw SafeFailure(failureMessage);
            }
        }

        return clone;
    }

    private static JsonNode ParseObject(byte[] utf8, string context)
    {
        if (utf8.AsSpan().StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }))
        {
            throw SafeFailure($"{context} must be strict UTF-8 without a byte-order mark.");
        }

        try
        {
            _ = new UTF8Encoding(false, true).GetCharCount(utf8);
            var tokenInput = MaskJsonComments(utf8);
            var reader = new Utf8JsonReader(tokenInput, new JsonReaderOptions
            {
                AllowTrailingCommas = true,
                MaxDepth = 128,
            });
            if (!reader.Read())
            {
                throw SafeFailure($"{context} is empty.");
            }

            var root = JsonNode.Parse(ref reader);
            if (reader.Read() || root.Kind != JsonNodeKind.Object)
            {
                throw SafeFailure($"{context} must contain one JSON object.");
            }

            return root;
        }
        catch (JsonException)
        {
            throw SafeFailure($"{context} is malformed JSONC.");
        }
        catch (InvalidOperationException)
        {
            throw SafeFailure($"{context} is malformed JSONC.");
        }
        catch (DecoderFallbackException)
        {
            throw SafeFailure($"{context} is not valid UTF-8.");
        }
    }

    private static byte[] MaskJsonComments(byte[] source)
    {
        var masked = (byte[])source.Clone();
        var inString = false;
        var escaped = false;
        for (var index = 0; index < source.Length; index++)
        {
            var current = source[index];
            if (inString)
            {
                if (escaped)
                {
                    escaped = false;
                }
                else if (current == (byte)'\\')
                {
                    escaped = true;
                }
                else if (current == (byte)'"')
                {
                    inString = false;
                }

                continue;
            }

            if (current == (byte)'"')
            {
                inString = true;
                continue;
            }

            if (current != (byte)'/' || index + 1 >= source.Length)
            {
                continue;
            }

            if (source[index + 1] == (byte)'/')
            {
                masked[index++] = (byte)' ';
                masked[index] = (byte)' ';
                while (++index < source.Length && source[index] is not (byte)'\r' and not (byte)'\n')
                {
                    masked[index] = (byte)' ';
                }

                index--;
            }
            else if (source[index + 1] == (byte)'*')
            {
                masked[index++] = (byte)' ';
                masked[index] = (byte)' ';
                var closed = false;
                while (++index < source.Length)
                {
                    if (source[index] == (byte)'*' && index + 1 < source.Length && source[index + 1] == (byte)'/')
                    {
                        masked[index++] = (byte)' ';
                        masked[index] = (byte)' ';
                        closed = true;
                        break;
                    }

                    if (source[index] is not (byte)'\r' and not (byte)'\n')
                    {
                        masked[index] = (byte)' ';
                    }
                }

                if (!closed)
                {
                    throw new JsonException();
                }
            }
        }

        return masked;
    }

    private static JsonNode RequireUnique(JsonNode node, string propertyName, string context)
    {
        var matches = node.Properties.Where(property => string.Equals(property.Name, propertyName, StringComparison.Ordinal)).ToArray();
        if (matches.Length != 1)
        {
            throw SafeFailure(matches.Length == 0
                ? $"{context} is missing a required property."
                : $"{context} contains a duplicate security-relevant property.");
        }

        return matches[0].Value;
    }

    private static JsonNode? OptionalUniqueObject(JsonNode node, string propertyName, string context)
    {
        var count = node.CountProperties(propertyName);
        if (count == 0)
        {
            return null;
        }

        if (count > 1)
        {
            throw SafeFailure($"{context} contains a duplicate security-relevant property.");
        }

        return RequireObject(node.FindUnique(propertyName)!, context);
    }

    private static JsonNode RequireObject(JsonNode node, string context)
    {
        if (node.Kind != JsonNodeKind.Object)
        {
            throw SafeFailure($"{context} has an unsupported shape.");
        }

        return node;
    }

    private static string RequireString(JsonNode node, string context)
    {
        if (node.Kind != JsonNodeKind.String)
        {
            throw SafeFailure($"{context} must be a string.");
        }

        return node.StringValue!;
    }

    private static void RejectDuplicateProperties(JsonNode node, string context)
    {
        if (node.Properties.GroupBy(static property => property.Name, StringComparer.Ordinal).Any(static group => group.Skip(1).Any()))
        {
            throw SafeFailure($"{context} contains a duplicate security-relevant property.");
        }
    }

    private static void ValidateWorkspacePath(string path)
    {
        if (path.Length == 0)
        {
            return;
        }

        if (path.StartsWith("/", StringComparison.Ordinal) || path.EndsWith("/", StringComparison.Ordinal) ||
            path.Contains('\\') || path.Contains(':') || path.Contains('\0') ||
            path.Any(char.IsControl))
        {
            throw SafeFailure("A Bun workspace path is unsafe.");
        }

        var segments = path.Split('/');
        if (segments.Any(static segment => segment.Length == 0 || segment is "." or ".."))
        {
            throw SafeFailure("A Bun workspace path is unsafe.");
        }
    }

    private static string RequireSafePackageName(string value, string context)
    {
        if (!PackageNameRegex().IsMatch(value))
        {
            throw SafeFailure($"A {context} is invalid.");
        }

        return value;
    }

    private static string DependencyContext(string workspacePath, string groupName, string dependencyKey) =>
        $"Workspace '{(workspacePath.Length == 0 ? "<root>" : workspacePath)}', group '{groupName}', dependency '{dependencyKey}'";

    private static string ManifestFilePath(string workspacePath) => workspacePath.Length == 0 ? "package.json" : $"{workspacePath}/package.json";

    private static InvalidDataException SafeFailure(string message) => new(message);

    [GeneratedRegex("^github:(?<owner>[A-Za-z0-9](?:[A-Za-z0-9-]{0,38}[A-Za-z0-9])?)/(?<repo>[A-Za-z0-9._-]+)#(?<ref>[A-Za-z0-9][A-Za-z0-9._/-]*)$", RegexOptions.CultureInvariant)]
    private static partial Regex CanonicalRequestRegex();

    [GeneratedRegex("^[0-9a-f]{7,40}$", RegexOptions.CultureInvariant)]
    private static partial Regex CommitRegex();

    [GeneratedRegex("^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+(?:#[^\\s]*)?$", RegexOptions.CultureInvariant)]
    private static partial Regex GitHubShorthandRegex();

    [GeneratedRegex("^https?://[^\\s]+\\.git(?:#.*)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HttpGitUrlRegex();

    [GeneratedRegex("^(?:@[A-Za-z0-9._-]+/)?[A-Za-z0-9._-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex PackageNameRegex();

    [GeneratedRegex(@"\Anpm:(?:@[A-Za-z0-9._-]+/)?[A-Za-z0-9._-]+@[0-9]+\.[0-9]+\.[0-9]+(?:-[A-Za-z0-9.-]+)?(?:\+[A-Za-z0-9.-]+)?\z", RegexOptions.CultureInvariant)]
    private static partial Regex PinnedNpmAliasRegex();

    private enum RequestKind { Unrelated, Canonical, Catalog, Unsupported }

    private readonly record struct CanonicalRequest(string Owner, string Repository, string Ref, bool IsCommit);
    private readonly record struct ResolutionTuple(string Commit);
    private readonly record struct WorkspaceEvidence(string Path, string Name, JsonNode LockNode);
    private readonly record struct Replacement(TokenSpan Span, string Value);
    private readonly record struct TokenSpan(int Start, int End);

    private sealed record PlannedPin(
        string WorkspacePath,
        string WorkspaceName,
        string DependencyGroup,
        string DependencyKey,
        string SelectedPackageKey,
        string SourceRequest,
        string LockSelectedRequest,
        TokenSpan LockSpan,
        TokenSpan ManifestSpan)
    {
        internal BunBuildInputPinDescriptor ToDescriptor() => new(
            WorkspacePath,
            WorkspaceName,
            DependencyGroup,
            DependencyKey,
            SelectedPackageKey,
            SourceRequest,
            LockSelectedRequest);
    }

    private sealed class PlannedPinComparer : IComparer<PlannedPin>
    {
        internal static PlannedPinComparer Instance { get; } = new();

        public int Compare(PlannedPin? left, PlannedPin? right)
        {
            if (ReferenceEquals(left, right)) return 0;
            if (left is null) return -1;
            if (right is null) return 1;
            var result = StringComparer.Ordinal.Compare(left.WorkspacePath, right.WorkspacePath);
            if (result != 0) return result;
            result = StringComparer.Ordinal.Compare(left.DependencyGroup, right.DependencyGroup);
            if (result != 0) return result;
            return StringComparer.Ordinal.Compare(left.DependencyKey, right.DependencyKey);
        }
    }

    internal sealed class BunBuildInputLockAnalysis
    {
        internal BunBuildInputLockAnalysis(
            byte[] sourceLock,
            object lockRoot,
            object packages,
            object workspaceEntries,
            IReadOnlyList<BunBuildInputWorkspaceDescriptor> workspaces,
            string authoritativeWorkspacePath,
            string sourceLockSha256)
        {
            this.sourceLock = (byte[])sourceLock.Clone();
            LockRoot = lockRoot;
            Packages = packages;
            WorkspaceEntries = workspaceEntries;
            Workspaces = Array.AsReadOnly(workspaces.ToArray());
            RequiredManifestRelativePaths = Array.AsReadOnly(Workspaces.Select(static workspace => workspace.ManifestRelativePath).ToArray());
            AuthoritativeWorkspacePath = authoritativeWorkspacePath;
            SourceLockSha256 = sourceLockSha256;
        }

        internal IReadOnlyList<BunBuildInputWorkspaceDescriptor> Workspaces { get; }
        internal IReadOnlyList<string> RequiredManifestRelativePaths { get; }
        internal string AuthoritativeWorkspacePath { get; }
        internal string SourceLockSha256 { get; }
        internal object LockRoot { get; }
        internal object Packages { get; }
        internal object WorkspaceEntries { get; }
        private readonly byte[] sourceLock;

        internal byte[] CopySourceLock() => (byte[])sourceLock.Clone();
    }

    private enum JsonNodeKind { Object, Array, String, Number, Other }

    private sealed class JsonNode
    {
        private JsonNode(JsonNodeKind kind, TokenSpan span, string? stringValue = null, string? numberValue = null)
        {
            Kind = kind;
            Span = span;
            StringValue = stringValue;
            NumberValue = numberValue;
        }

        internal JsonNodeKind Kind { get; }
        internal TokenSpan Span { get; private set; }
        internal string? StringValue { get; }
        internal string? NumberValue { get; }
        internal List<JsonProperty> Properties { get; } = [];
        internal List<JsonNode> Items { get; } = [];
        internal TokenSpan StringTokenSpan => Kind == JsonNodeKind.String ? Span : throw SafeFailure("A normalization target is not a JSON string token.");

        internal static JsonNode Parse(ref Utf8JsonReader reader)
        {
            var start = checked((int)reader.TokenStartIndex);
            switch (reader.TokenType)
            {
                case JsonTokenType.StartObject:
                {
                    var node = new JsonNode(JsonNodeKind.Object, default);
                    while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
                    {
                        if (reader.TokenType != JsonTokenType.PropertyName)
                        {
                            throw new JsonException();
                        }

                        var name = reader.GetString() ?? throw new JsonException();
                        if (!reader.Read()) throw new JsonException();
                        node.Properties.Add(new JsonProperty(name, Parse(ref reader)));
                    }

                    if (reader.TokenType != JsonTokenType.EndObject) throw new JsonException();
                    node.Span = new TokenSpan(start, checked((int)reader.BytesConsumed));
                    return node;
                }
                case JsonTokenType.StartArray:
                {
                    var node = new JsonNode(JsonNodeKind.Array, default);
                    while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                    {
                        node.Items.Add(Parse(ref reader));
                    }

                    if (reader.TokenType != JsonTokenType.EndArray) throw new JsonException();
                    node.Span = new TokenSpan(start, checked((int)reader.BytesConsumed));
                    return node;
                }
                case JsonTokenType.String:
                    return new JsonNode(JsonNodeKind.String, new TokenSpan(start, checked((int)reader.BytesConsumed)), reader.GetString());
                case JsonTokenType.Number:
                    return new JsonNode(JsonNodeKind.Number, new TokenSpan(start, checked((int)reader.BytesConsumed)), numberValue: Encoding.UTF8.GetString(reader.ValueSpan));
                case JsonTokenType.True:
                case JsonTokenType.False:
                case JsonTokenType.Null:
                    return new JsonNode(JsonNodeKind.Other, new TokenSpan(start, checked((int)reader.BytesConsumed)));
                default:
                    throw new JsonException();
            }
        }

        internal bool TryGetInt32(out int value) => int.TryParse(NumberValue, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out value);

        internal int CountProperties(string name) => Properties.Count(property => string.Equals(property.Name, name, StringComparison.Ordinal));

        internal JsonNode? FindUnique(string name)
        {
            var matches = Properties.Where(property => string.Equals(property.Name, name, StringComparison.Ordinal)).ToArray();
            return matches.Length switch
            {
                0 => null,
                1 => matches[0].Value,
                _ => throw SafeFailure("A security-relevant JSON property is duplicated."),
            };
        }

        internal void RequireAtMostOne(string name, string context)
        {
            if (CountProperties(name) > 1)
            {
                throw SafeFailure($"{context} contains a duplicate security-relevant property.");
            }
        }
    }

    private sealed record JsonProperty(string Name, JsonNode Value);
}

internal sealed record BunBuildInputPinDescriptor(
    string WorkspacePath,
    string WorkspaceName,
    string DependencyGroup,
    string DependencyKey,
    string SelectedPackageKey,
    string SourceRequest,
    string LockSelectedRequest);

internal sealed record BunBuildInputWorkspaceDescriptor(
    string WorkspacePath,
    string WorkspaceName,
    string ManifestRelativePath);

internal sealed record BunBuildInputFileChange(string RelativePath, string SourceSha256, string NormalizedSha256);

internal sealed class BunBuildInputNormalizationPlan
{
    private readonly IReadOnlyDictionary<string, byte[]> sourceFiles;
    private readonly IReadOnlyDictionary<string, byte[]> normalizedFiles;

    internal BunBuildInputNormalizationPlan(
        IReadOnlyList<BunBuildInputPinDescriptor> pins,
        IReadOnlyList<BunBuildInputFileChange> changedFiles,
        string fingerprint,
        string sourceLockSha256,
        string authoritativeWorkspacePath,
        IReadOnlyDictionary<string, byte[]> sourceFiles,
        IReadOnlyDictionary<string, byte[]> normalizedFiles)
    {
        Pins = Array.AsReadOnly(pins.ToArray());
        ChangedFiles = Array.AsReadOnly(changedFiles.ToArray());
        Fingerprint = fingerprint;
        SourceLockSha256 = sourceLockSha256;
        AuthoritativeWorkspacePath = authoritativeWorkspacePath;
        this.sourceFiles = Clone(sourceFiles);
        this.normalizedFiles = Clone(normalizedFiles);
        InputFilePaths = Array.AsReadOnly(this.sourceFiles.Keys.OrderBy(static path => path, StringComparer.Ordinal).ToArray());
    }

    internal int SchemaVersion => BunBuildInputNormalizer.SchemaVersion;
    internal IReadOnlyList<BunBuildInputPinDescriptor> Pins { get; }
    internal IReadOnlyList<BunBuildInputFileChange> ChangedFiles { get; }
    internal string Fingerprint { get; }
    internal string SourceLockSha256 { get; }
    internal string AuthoritativeWorkspacePath { get; }
    internal IReadOnlyList<string> InputFilePaths { get; }

    internal bool HasExactInputPaths(IEnumerable<string> paths)
    {
        var supplied = paths.OrderBy(static path => path, StringComparer.Ordinal).ToArray();
        return supplied.SequenceEqual(InputFilePaths, StringComparer.Ordinal);
    }

    internal bool TryGetExpectedContent(string path, byte[] current, out byte[] normalized)
    {
        normalized = [];
        if (!sourceFiles.TryGetValue(path, out var source) || !normalizedFiles.TryGetValue(path, out var expectedNormalized))
        {
            return false;
        }

        if (!current.AsSpan().SequenceEqual(source) && !current.AsSpan().SequenceEqual(expectedNormalized))
        {
            return false;
        }

        normalized = (byte[])expectedNormalized.Clone();
        return true;
    }

    internal bool MatchesNormalizedContent(string path, byte[] content) =>
        normalizedFiles.TryGetValue(path, out var expected) && content.AsSpan().SequenceEqual(expected);

    private static IReadOnlyDictionary<string, byte[]> Clone(IReadOnlyDictionary<string, byte[]> source) =>
        new ReadOnlyDictionary<string, byte[]>(source.ToDictionary(static pair => pair.Key, static pair => (byte[])pair.Value.Clone(), StringComparer.Ordinal));
}

internal sealed class BunBuildInputNormalizationResult
{
    internal BunBuildInputNormalizationResult(IReadOnlyDictionary<string, byte[]> files)
    {
        Files = new ReadOnlyDictionary<string, byte[]>(
            files.ToDictionary(static pair => pair.Key, static pair => (byte[])pair.Value.Clone(), StringComparer.Ordinal));
    }

    internal IReadOnlyDictionary<string, byte[]> Files { get; }
}
