using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TurnInlay.Runtime;

internal static class TurnInlayRuntimeSidecarResolver
{
    private const string CustomDevVersion = "2.5.1-turninlay.dev";
    private const string ExpectedForkCommit = "c4cb8d880e8496db1538621e4a5f2d30f73cfdd3";
    internal const string DevSidecarStampFileName = "turninlay-dev-sidecar.stamp.json";
    internal const string DevSidecarAuthorityFilePrefix = "turninlay-dev-sidecar.";
    internal const string DevSidecarAuthorityFileSuffix = ".authority.json";
    internal const int MaxStampBytes = 1024 * 1024;
    private const int MaxStampScalarCharacters = 4096;

    private static readonly ReadOnlyCollection<TurnInlayRuntimeSidecarAsset> SupportedAssets =
        new(
        [
            new("win-x64", "opencode-windows-x64-baseline.zip", "opencode.exe"),
            new("win-arm64", "opencode-windows-arm64.zip", "opencode.exe"),
            new("linux-x64", "opencode-linux-x64-baseline.tar.gz", "opencode"),
            new("linux-arm64", "opencode-linux-arm64.tar.gz", "opencode"),
            new("osx-x64", "opencode-darwin-x64-baseline.zip", "opencode"),
            new("osx-arm64", "opencode-darwin-arm64.zip", "opencode"),
        ]);

    private static readonly TurnInlaySelectedRuntimeSidecarIdentity SelectedIdentity =
        new(
            CustomDevVersion,
            ExpectedForkCommit);

    public static string ExpectedCustomDevVersion => CustomDevVersion;

    public static string ExpectedForkSourceCommit => ExpectedForkCommit;

    public static string CurrentRuntimeIdentifierLabel => TryGetCurrentRuntimeIdentifier() ?? RuntimeInformation.RuntimeIdentifier;

    internal static TurnInlaySelectedRuntimeSidecarIdentity SelectedSidecarIdentity => SelectedIdentity;

    internal static TurnInlayRuntimeSidecarAsset ManagedWslPackageAsset => SupportedAssets.Single(static asset => asset.RuntimeIdentifier == "linux-x64");

    public static bool TryGetCurrentAsset(out TurnInlayRuntimeSidecarAsset asset)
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

    public static async Task<TurnInlayResolvedRuntimeSidecar> ResolveAsync(CancellationToken cancellationToken)
    {
        return await ResolveAsync(sidecarEnvironmentRoot: null, cancellationToken).ConfigureAwait(false);
    }

    internal static async Task<TurnInlayResolvedRuntimeSidecar> ResolveAsync(
        string? sidecarEnvironmentRoot,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentAsset(out var asset))
        {
            throw new PlatformNotSupportedException(
                $"The custom TurnInlay sidecar metadata does not yet include an asset for current RID '{RuntimeInformation.RuntimeIdentifier}'. Known RIDs: {string.Join(", ", SupportedAssets.Select(item => item.RuntimeIdentifier))}.");
        }

        if (TryResolveFromOverride(asset, out var overridePath))
        {
            return await ValidateResolvedSidecarAsync(asset, overridePath, "override custom sidecar", sidecarEnvironmentRoot, cancellationToken).ConfigureAwait(false);
        }

        if (TryResolveAppLocal(asset, out var appLocalPath))
        {
            return await ValidateResolvedSidecarAsync(asset, appLocalPath, "app-local custom sidecar", sidecarEnvironmentRoot, cancellationToken).ConfigureAwait(false);
        }

        // Intentional guardrail: do not download official anomalyco/opencode assets or reuse
        // old official caches. Agents must use the repo-recorded fork sidecar
        // produced by the DebugHost ensure script or an explicitly supplied custom artifact.
        throw new InvalidOperationException(
            $"No exact stamped TurnInlay dev sidecar was found. Run the DebugHost build to create the app-local fork sidecar, or set TURNINLAY_RUNTIME_ASSET_ROOT to an exact stamped '{CustomDevVersion}' artifact matching source commit '{ExpectedForkCommit}'.");
    }

    internal static async Task<TurnInlayResolvedRuntimeSidecar> ResolveFromRootAsync(
        string root,
        CancellationToken cancellationToken)
    {
        return await ResolveFromRootAsync(root, sidecarEnvironmentRoot: null, cancellationToken).ConfigureAwait(false);
    }

    internal static async Task<TurnInlayResolvedRuntimeSidecar> ResolveFromRootAsync(
        string root,
        string? sidecarEnvironmentRoot,
        CancellationToken cancellationToken,
        bool verifyTrustedAuthority = true)
    {
        if (!TryGetCurrentAsset(out var asset))
        {
            throw new PlatformNotSupportedException(
                $"The custom TurnInlay sidecar metadata does not yet include an asset for current RID '{RuntimeInformation.RuntimeIdentifier}'. Known RIDs: {string.Join(", ", SupportedAssets.Select(item => item.RuntimeIdentifier))}.");
        }

        if (!TryResolveFromRoot(root, asset, out var executablePath))
        {
            throw new InvalidOperationException(
                $"No valid app-local custom TurnInlay sidecar was found under '{root}'. Interactive launchers never use ambient PATH opencode executables or official sidecars as fallbacks; run the repo/package staging route that writes runtimes/{asset.RuntimeIdentifier}/native/{asset.ExecutableName}.");
        }

        return await ValidateResolvedSidecarAsync(
            asset,
            executablePath,
            $"app-local custom sidecar under '{Path.GetFullPath(root)}'",
            sidecarEnvironmentRoot,
            cancellationToken,
            verifyTrustedAuthority).ConfigureAwait(false);
    }

    internal static async Task<TurnInlayResolvedManagedWslSidecar> ResolveManagedWslAsync(
        string? distro,
        TurnInlayManagedWslStateScope stateScope,
        CancellationToken cancellationToken)
    {
        return await ResolveManagedWslAsync(
            distro,
            packageRoot: null,
            TurnInlayManagedWslProcessCommandRunner.Shared,
            requireWindowsHost: true,
            stateScope,
            cancellationToken).ConfigureAwait(false);
    }

    internal static async Task<TurnInlayResolvedManagedWslSidecar> ResolveManagedWslAsync(
        string? distro,
        string? packageRoot,
        ITurnInlayManagedWslCommandRunner commandRunner,
        bool requireWindowsHost,
        TurnInlayManagedWslStateScope stateScope,
        CancellationToken cancellationToken,
        bool verifyTrustedAuthority = true)
    {
        if (requireWindowsHost && !OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Managed WSL sidecar acquisition is available only from a Windows host process.");
        }

        ArgumentNullException.ThrowIfNull(commandRunner);
        TurnInlayManagedWslProbeIsolation.ValidateStateEnvironmentLabel(stateScope);

        var asset = ManagedWslPackageAsset;
        var normalizedDistro = string.Empty;
        var linuxExecutablePath = string.Empty;
        var sourceDescription = string.Empty;
        string? trustedAuthorityRoot = null;
        TurnInlayManagedWslBuildProvenance? expectedBuildProvenance = null;

        var overrideExecutablePath = Environment.GetEnvironmentVariable("TURNINLAY_WSL_LINUX_SIDECAR_PATH")?.Trim() ?? string.Empty;
        if (overrideExecutablePath.Length > 0)
        {
            if (!overrideExecutablePath.StartsWith("/", StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "The development-only TURNINLAY_WSL_LINUX_SIDECAR_PATH override must name an absolute Linux path inside the selected Ubuntu WSL distro. Normal packaged managed WSL use does not require this variable.");
            }

            normalizedDistro = await TurnInlayManagedWslSidecarProvisioner.SelectAndPreflightUbuntuDistroAsync(
                distro,
                commandRunner,
                cancellationToken).ConfigureAwait(false);
            linuxExecutablePath = overrideExecutablePath;
            sourceDescription = $"managed WSL development override sidecar '{linuxExecutablePath}' in distro '{normalizedDistro}'";
            trustedAuthorityRoot = AppContext.BaseDirectory;
        }
        else
        {
            var provisioned = await TurnInlayManagedWslSidecarProvisioner.ProvisionPackagedSidecarAsync(
                distro,
                packageRoot,
                asset,
                commandRunner,
                stateScope,
                cancellationToken,
                verifyTrustedAuthority).ConfigureAwait(false);
            normalizedDistro = provisioned.Distro;
            linuxExecutablePath = provisioned.LinuxExecutablePath;
            sourceDescription = provisioned.Description;
            expectedBuildProvenance = provisioned.BuildProvenance;
            trustedAuthorityRoot = provisioned.TrustedAuthorityRoot;
        }

        var provenance = await ValidateManagedWslProvenanceAsync(
            asset,
            normalizedDistro,
            linuxExecutablePath,
            CustomDevVersion,
            TurnInlayRuntimeSidecarIdentityKind.Dev,
            commandRunner,
            cancellationToken,
            expectedBuildProvenance).ConfigureAwait(false);
        if (verifyTrustedAuthority)
        {
            ValidateTrustedExecutableAuthority(asset, provenance.ExecutableSha256, trustedAuthorityRoot);
        }

        return new TurnInlayResolvedManagedWslSidecar(
            normalizedDistro,
            linuxExecutablePath,
            asset,
            $"{sourceDescription} (exact stamped version {CustomDevVersion})",
            CustomDevVersion,
            TurnInlayRuntimeSidecarIdentityKind.Dev,
            SelectedIdentity,
            provenance.StampSourceMatched,
            provenance.ExecutableHashMatched,
            expectedBuildProvenance,
            provenance.ExecutableSha256,
            provenance.StampSha256,
            expectedBuildProvenance is null ? 1 : 2);
    }

    private static Task<TurnInlayResolvedRuntimeSidecar> ValidateResolvedSidecarAsync(
        TurnInlayRuntimeSidecarAsset asset,
        string executablePath,
        string sourceDescription,
        string? sidecarEnvironmentRoot,
        CancellationToken cancellationToken,
        bool verifyTrustedAuthority = true)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsureExecutablePermissions(executablePath);
        var provenance = ValidateProvenance(asset, executablePath, CustomDevVersion, TurnInlayRuntimeSidecarIdentityKind.Dev);
        var executableSha256 = GetFileSha256(executablePath);
        if (verifyTrustedAuthority)
        {
            ValidateTrustedExecutableAuthority(asset, executableSha256, GetAppOutputRoot(executablePath));
        }
        return Task.FromResult(new TurnInlayResolvedRuntimeSidecar(
            asset,
            executablePath,
            $"{sourceDescription} '{executablePath}' (exact stamped version {CustomDevVersion})",
            CustomDevVersion,
            TurnInlayRuntimeSidecarIdentityKind.Dev,
            SelectedIdentity,
            provenance.StampSourceMatched,
            provenance.ExecutableHashMatched,
            executableSha256));
    }

    internal static void ValidateTrustedExecutableAuthority(
        TurnInlayRuntimeSidecarAsset asset,
        string executableSha256,
        string? trustedAuthorityRoot)
    {
        if (string.IsNullOrWhiteSpace(trustedAuthorityRoot))
        {
            throw new InvalidOperationException(
                $"No detached trusted sidecar authority is available for exact sidecar RID '{asset.RuntimeIdentifier}'.");
        }

        var authorityPath = Path.Combine(
            Path.GetFullPath(trustedAuthorityRoot),
            DevSidecarAuthorityFilePrefix + asset.RuntimeIdentifier + DevSidecarAuthorityFileSuffix);
        var authorityInfo = new FileInfo(authorityPath);
        if (!authorityInfo.Exists || authorityInfo.LinkTarget is not null)
        {
            throw new InvalidOperationException(
                $"No detached trusted sidecar authority is available for exact sidecar RID '{asset.RuntimeIdentifier}'.");
        }

        using var authority = ReadBoundedStamp(authorityPath);
        var root = authority.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || !TryGetInt32(root, "schemaVersion", out var schemaVersion)
            || schemaVersion != 1
            || !TryGetString(root, "devVersion", out var authorityVersion)
            || !string.Equals(authorityVersion, CustomDevVersion, StringComparison.Ordinal)
            || !TryGetString(root, "runtimeIdentifier", out var authorityRid)
            || !string.Equals(authorityRid, asset.RuntimeIdentifier, StringComparison.Ordinal)
            || !TryGetString(root, "sourceCommit", out var authorityCommit)
            || !string.Equals(authorityCommit, ExpectedForkCommit, StringComparison.Ordinal)
            || !TryGetString(root, "executableSha256", out var trustedHash)
            || trustedHash.Length != 64
            || trustedHash.Any(static character => !Uri.IsHexDigit(character)))
        {
            throw new InvalidOperationException(
                $"Detached trusted sidecar authority '{authorityPath}' does not describe the exact selected build for RID '{asset.RuntimeIdentifier}'.");
        }

        if (!string.Equals(executableSha256, trustedHash, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Rejected exact sidecar RID '{asset.RuntimeIdentifier}' because its executable digest does not match the detached trusted build authority.");
        }
    }

    private static string GetAppOutputRoot(string executablePath)
    {
        var nativeDirectory = Path.GetDirectoryName(Path.GetFullPath(executablePath))
            ?? throw new InvalidOperationException("Unable to resolve the sidecar native directory.");
        return Path.GetFullPath(Path.Combine(nativeDirectory, "..", "..", ".."));
    }

    private static bool TryGetString(JsonElement root, string propertyName, out string value)
    {
        value = string.Empty;
        if (!root.TryGetProperty(propertyName, out var property)
            || property.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = property.GetString() ?? string.Empty;
        return value.Length <= MaxStampScalarCharacters;
    }

    private static bool TryGetInt32(JsonElement root, string propertyName, out int value)
    {
        value = default;
        return root.TryGetProperty(propertyName, out var property)
            && property.ValueKind == JsonValueKind.Number
            && property.TryGetInt32(out value);
    }

    internal static bool IsCustomSidecarVersion(string version)
    {
        return string.Equals(version.Trim(), CustomDevVersion, StringComparison.Ordinal);
    }

    internal static TurnInlayRuntimeSidecarIdentityKind GetSelectedSidecarIdentityKind(string version)
    {
        return string.Equals(version.Trim(), CustomDevVersion, StringComparison.Ordinal)
            ? TurnInlayRuntimeSidecarIdentityKind.Dev
            : TurnInlayRuntimeSidecarIdentityKind.Unsupported;
    }

    internal static void ValidateSelectedSidecarProvenance(
        TurnInlayRuntimeSidecarAsset asset,
        string executablePath,
        string version,
        TurnInlayRuntimeSidecarIdentityKind identityKind)
    {
        if (identityKind != TurnInlayRuntimeSidecarIdentityKind.Dev
            || !string.Equals(version.Trim(), CustomDevVersion, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Only the exact stamped TurnInlay dev sidecar identity is accepted.");
        }

        _ = ValidateProvenance(asset, executablePath, version, identityKind);
    }

    private static async Task<TurnInlayManagedWslProvenanceValidation> ValidateManagedWslProvenanceAsync(
        TurnInlayRuntimeSidecarAsset asset,
        string distro,
        string linuxExecutablePath,
        string version,
        TurnInlayRuntimeSidecarIdentityKind identityKind,
        ITurnInlayManagedWslCommandRunner commandRunner,
        CancellationToken cancellationToken,
        TurnInlayManagedWslBuildProvenance? expectedBuildProvenance)
    {
        var stampPath = CombineLinuxPath(GetLinuxDirectoryName(linuxExecutablePath), DevSidecarStampFileName);
        var script = string.Join(
            "\n",
            "set -eu",
            $"stamp={ShellQuote(stampPath)}",
            $"exe={ShellQuote(linuxExecutablePath)}",
            "if [ ! -f \"$stamp\" ] || [ -L \"$stamp\" ]; then",
            "  printf '%s\\n' '__TURNINLAY_STAMP_MISSING__'",
            "  exit 0",
            "fi",
            "[ -f \"$exe\" ] && [ ! -L \"$exe\" ] || { printf '%s\\n' '__TURNINLAY_EXECUTABLE_INVALID__'; exit 0; }",
            $"stamp_size=$(wc -c < \"$stamp\"); [ \"$stamp_size\" -gt 0 ] && [ \"$stamp_size\" -le {MaxStampBytes} ] || {{ printf '%s\\n' '__TURNINLAY_STAMP_OVERSIZED__'; exit 0; }}",
            "printf '%s\\n' '__TURNINLAY_STAMP_PRESENT__'",
            "base64 < \"$stamp\" | tr -d '\\n'",
            "printf '\\n%s\\n' '__TURNINLAY_SHA256__'",
            "sha256sum -- \"$exe\" | cut -d ' ' -f 1");

        var result = await commandRunner.RunDistroAsync(distro, ["/bin/sh", "-lc", script], TimeSpan.FromSeconds(15), cancellationToken).ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"Managed WSL sidecar '{linuxExecutablePath}' in distro '{distro}' failed provenance validation with exit code {result.ExitCode}. Output: {result.Output} {result.Error}".Trim());
        }

        return ValidateManagedWslProvenanceOutput(
            asset,
            distro,
            linuxExecutablePath,
            stampPath,
            version,
            result.Output,
            identityKind,
            expectedBuildProvenance);
    }

    internal static TurnInlayManagedWslProvenanceValidation ValidateManagedWslProvenanceOutput(
        TurnInlayRuntimeSidecarAsset asset,
        string distro,
        string linuxExecutablePath,
        string stampPath,
        string version,
        string commandOutput,
        TurnInlayRuntimeSidecarIdentityKind identityKind,
        TurnInlayManagedWslBuildProvenance? expectedBuildProvenance = null)
    {
        var output = commandOutput.Trim();
        if (string.Equals(output, "__TURNINLAY_STAMP_MISSING__", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Rejected managed WSL custom sidecar '{linuxExecutablePath}' in distro '{distro}' because required provenance stamp '{stampPath}' is missing. Managed WSL sidecars must have WSL-side provenance and executable-hash proof; version string validation alone is not accepted.");
        }

        if (output is "__TURNINLAY_STAMP_OVERSIZED__" or "__TURNINLAY_EXECUTABLE_INVALID__")
        {
            throw new InvalidOperationException(
                $"Rejected managed WSL custom sidecar '{linuxExecutablePath}' in distro '{distro}' because its provenance stamp or executable is not a bounded regular non-link file.");
        }

        const string presentMarker = "__TURNINLAY_STAMP_PRESENT__";
        const string shaMarker = "__TURNINLAY_SHA256__";
        if (!output.StartsWith(presentMarker, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Managed WSL sidecar provenance validation for '{linuxExecutablePath}' in distro '{distro}' returned an invalid stamp envelope.");
        }

        var shaMarkerIndex = output.LastIndexOf(shaMarker, StringComparison.Ordinal);
        if (shaMarkerIndex < 0)
        {
            throw new InvalidOperationException($"Managed WSL sidecar provenance validation for '{linuxExecutablePath}' in distro '{distro}' did not return an executable hash.");
        }

        var stampBase64 = output[presentMarker.Length..shaMarkerIndex].Trim();
        var actualHash = output[(shaMarkerIndex + shaMarker.Length)..]
            .Trim()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(stampBase64) || string.IsNullOrWhiteSpace(actualHash))
        {
            throw new InvalidOperationException($"Managed WSL sidecar provenance validation for '{linuxExecutablePath}' in distro '{distro}' returned incomplete provenance data.");
        }

        byte[] stampBytes;
        try
        {
            stampBytes = Convert.FromBase64String(stampBase64);
        }
        catch (FormatException exception)
        {
            throw new InvalidOperationException(
                $"Managed WSL sidecar provenance validation for '{linuxExecutablePath}' in distro '{distro}' returned an invalid stamp encoding.",
                exception);
        }

        if (stampBytes.Length == 0 || stampBytes.Length > MaxStampBytes)
        {
            throw new InvalidOperationException($"Managed WSL sidecar provenance stamp '{stampPath}' exceeds its safe size limit.");
        }

        using var document = JsonDocument.Parse(stampBytes, new JsonDocumentOptions { MaxDepth = 16 });
        ValidateNoDuplicateStampProperties(document.RootElement, stampPath);
        ValidateProvenanceStampFields(document.RootElement, actualHash, asset, stampPath, version, expectedBuildProvenance);
        return new TurnInlayManagedWslProvenanceValidation(
            StampSourceMatched: true,
            ExecutableHashMatched: true,
            ExecutableSha256: actualHash.ToUpperInvariant(),
            StampSha256: Convert.ToHexString(SHA256.HashData(stampBytes)));
    }

    internal static string ResolveWslExecutablePath()
    {
        return ResolveWslExecutablePath(
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            File.Exists,
            Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess);
    }

    internal static string ResolveWslExecutablePath(
        string? windowsRoot,
        Func<string, bool> fileExists,
        bool preferSysnative = false)
    {
        ArgumentNullException.ThrowIfNull(fileExists);

        if (string.IsNullOrWhiteSpace(windowsRoot))
        {
            throw new FileNotFoundException(
                "Could not resolve managed WSL host executable because the Windows directory is unavailable. Managed WSL requires %SystemRoot%\\System32\\wsl.exe or %SystemRoot%\\Sysnative\\wsl.exe; ambient PATH lookup is not used.");
        }

        var system32 = Path.Combine(windowsRoot.Trim(), "System32", "wsl.exe");
        var sysnative = Path.Combine(windowsRoot.Trim(), "Sysnative", "wsl.exe");
        var candidates = preferSysnative
            ? new[] { sysnative, system32 }
            : new[] { system32, sysnative };
        foreach (var candidate in candidates)
        {
            if (fileExists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException(
            $"Could not resolve managed WSL host executable. Expected '{system32}' or '{sysnative}'; ambient PATH lookup is not used.");
    }

    internal static string ResolveWslHostWorkingDirectory(string wslExecutablePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(wslExecutablePath);

        var directory = Path.GetDirectoryName(wslExecutablePath);
        if (!string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory))
        {
            return directory;
        }

        return TurnInlayServerProcess.ResolveNeutralSidecarStartupDirectory();
    }

    private static (bool StampSourceMatched, bool ExecutableHashMatched) ValidateProvenance(
        TurnInlayRuntimeSidecarAsset asset,
        string executablePath,
        string version,
        TurnInlayRuntimeSidecarIdentityKind identityKind)
    {
        var stampPath = Path.Combine(Path.GetDirectoryName(executablePath) ?? string.Empty, DevSidecarStampFileName);
        if (!File.Exists(stampPath))
        {
            throw new InvalidOperationException(
                $"Rejected custom dev sidecar '{executablePath}' because required provenance stamp '{stampPath}' is missing. Version-only sidecars are not accepted.");
        }

        using var document = ReadBoundedStamp(stampPath);
        var actualHash = GetFileSha256(executablePath);
        ValidateProvenanceStampFields(document.RootElement, actualHash, asset, stampPath, version);

        return (StampSourceMatched: true, ExecutableHashMatched: true);
    }

    internal static void ValidateBoundProvenance(
        TurnInlayRuntimeSidecarAsset asset,
        ReadOnlySpan<byte> stampBytes,
        string actualHash,
        string stampDescription,
        string version,
        TurnInlayManagedWslBuildProvenance? expectedBuildProvenance = null)
    {
        if (stampBytes.IsEmpty || stampBytes.Length > MaxStampBytes)
        {
            throw new InvalidOperationException($"Sidecar provenance stamp '{stampDescription}' exceeds its safe size limit.");
        }

        try
        {
            _ = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(stampBytes);
        }
        catch (DecoderFallbackException ex)
        {
            throw new InvalidOperationException($"Sidecar provenance stamp '{stampDescription}' is not strict UTF-8.", ex);
        }

        using var document = JsonDocument.Parse(stampBytes.ToArray(), new JsonDocumentOptions
        {
            AllowTrailingCommas = false,
            CommentHandling = JsonCommentHandling.Disallow,
            MaxDepth = 32,
        });
        ValidateNoDuplicateStampProperties(document.RootElement, stampDescription);
        ValidateStampScalarBounds(document.RootElement, stampDescription);
        ValidateProvenanceStampFields(document.RootElement, actualHash, asset, stampDescription, version, expectedBuildProvenance);
    }

    private static void ValidateProvenanceStampFields(
        JsonElement root,
        string actualHash,
        TurnInlayRuntimeSidecarAsset asset,
        string stampPath,
        string version,
        TurnInlayManagedWslBuildProvenance? expectedBuildProvenance = null)
    {
        var identity = root.GetProperty("identity");
        var stampedVersion = GetRequiredString(identity, "devVersion", stampPath);
        var rid = GetRequiredString(identity, "runtimeIdentifier", stampPath);
        var parentGitlink = GetRequiredString(identity, "parentGitlink", stampPath);
        var upstreamCommit = GetRequiredString(identity, "upstreamCommit", stampPath);
        var executableName = GetRequiredString(identity, "executableName", stampPath);
        var executableHash = GetStampedExecutableHash(root, stampPath);

        var requiredSchemaVersion = expectedBuildProvenance is null ? 1 : 2;

        if (!root.TryGetProperty("schemaVersion", out var schemaVersion)
            || schemaVersion.ValueKind != JsonValueKind.Number
            || !schemaVersion.TryGetInt32(out var actualSchemaVersion)
            || actualSchemaVersion != requiredSchemaVersion
            || !string.Equals(stampedVersion, version, StringComparison.Ordinal)
            || !string.Equals(rid, asset.RuntimeIdentifier, StringComparison.Ordinal)
            || !string.Equals(parentGitlink, ExpectedForkCommit, StringComparison.Ordinal)
            || !string.Equals(upstreamCommit, ExpectedForkCommit, StringComparison.Ordinal)
            || !string.Equals(executableName, asset.ExecutableName, StringComparison.Ordinal)
            || !string.Equals(executableHash, actualHash, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Rejected custom sidecar because provenance stamp '{stampPath}' does not match the required fork identity, RID, version, or executable hash.");
        }

        if (expectedBuildProvenance is null)
        {
            ValidateExactBuildIdentity(root, identity, stampPath, version);
        }
        else
        {
            if (!root.TryGetProperty("buildProvenance", out var actualBuildProvenance)
                || !string.Equals(JsonSerializer.Serialize(actualBuildProvenance), expectedBuildProvenance.CanonicalJson, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Rejected managed WSL packaged sidecar because provenance stamp '{stampPath}' does not exactly match the validated package build provenance.");
            }
        }
    }

    private static string GetLinuxDirectoryName(string path)
    {
        var index = path.LastIndexOf('/');
        return index <= 0 ? "/" : path[..index];
    }

    private static string CombineLinuxPath(string directory, string fileName)
    {
        return directory == "/" ? "/" + fileName : directory.TrimEnd('/') + "/" + fileName;
    }

    private static string ShellQuote(string value)
    {
        return "'" + value.Replace("'", "'\\''", StringComparison.Ordinal) + "'";
    }

    private static string GetStampedExecutableHash(JsonElement root, string stampPath)
    {
        string? selected = null;
        if (root.TryGetProperty("appLocal", out var appLocal)
            && appLocal.TryGetProperty("executableSha256", out var appLocalHash)
            && appLocalHash.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(appLocalHash.GetString()))
        {
            selected = appLocalHash.GetString()!;
        }

        if (root.TryGetProperty("cache", out var cache)
            && cache.TryGetProperty("executableSha256", out var cacheHash)
            && cacheHash.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(cacheHash.GetString()))
        {
            var cacheValue = cacheHash.GetString()!;
            if (selected is not null && !string.Equals(selected, cacheValue, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Sidecar provenance stamp '{stampPath}' contains conflicting cache and app-local executable hashes.");
            }

            selected ??= cacheValue;
        }

        return selected
               ?? throw new InvalidOperationException($"Sidecar provenance stamp '{stampPath}' does not include an executable hash.");
    }

    private static void ValidateExactBuildIdentity(
        JsonElement root,
        JsonElement identity,
        string stampPath,
        string version)
    {
        if (!identity.TryGetProperty("schemaVersion", out var identitySchema)
            || !identitySchema.TryGetInt32(out var identitySchemaValue)
            || identitySchemaValue != 1)
        {
            throw new InvalidOperationException($"Sidecar provenance stamp '{stampPath}' is missing the exact build identity schema.");
        }

        foreach (var property in new[]
                 {
                     "configuration",
                     "upstreamPackageVersion",
                     "distName",
                     "installCommand",
                     "buildCommand",
                 })
        {
            _ = GetRequiredString(identity, property, stampPath);
        }

        if (!identity.TryGetProperty("normalization", out var normalization)
            || normalization.ValueKind != JsonValueKind.Object
            || !identity.TryGetProperty("inputs", out var inputs)
            || inputs.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException($"Sidecar provenance stamp '{stampPath}' is missing normalization or build-input identity.");
        }

        RequireSha256(normalization, "sourceLockSha256", stampPath);
        RequireSha256(normalization, "planFingerprint", stampPath);
        RequireSha256(normalization, "normalizerSourceSha256", stampPath);
        foreach (var property in new[] { "pins", "sourceManifests", "changedFiles" })
        {
            if (!normalization.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidOperationException($"Sidecar provenance stamp '{stampPath}' is missing normalization field '{property}'.");
            }
        }

        foreach (var property in new[]
                 {
                     "rootPackageJsonSha256",
                     "cliPackageJsonSha256",
                     "bunLockSha256",
                     "upstreamBuildScriptSha256",
                     "ensureScriptSha256",
                     "ensureToolProjectSha256",
                 })
        {
            RequireSha256(inputs, property, stampPath);
        }

        var identityHash = GetRequiredString(root, "identityHash", stampPath);
        if (identityHash.Length != 64 || identityHash.Any(static character => !Uri.IsHexDigit(character)))
        {
            throw new InvalidOperationException($"Sidecar provenance stamp '{stampPath}' contains an invalid identity hash.");
        }

        var canonicalIdentity = JsonSerializer.Serialize(identity);
        var actualIdentityHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonicalIdentity)));
        if (!string.Equals(identityHash, actualIdentityHash, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Sidecar provenance stamp '{stampPath}' identity hash does not bind its complete build identity.");
        }

        if (root.TryGetProperty("cache", out var cache)
            && (!cache.TryGetProperty("version", out var cacheVersion)
                || cacheVersion.ValueKind != JsonValueKind.String
                || !string.Equals(cacheVersion.GetString(), version, StringComparison.Ordinal)))
        {
            throw new InvalidOperationException($"Sidecar provenance stamp '{stampPath}' cache identity does not match the exact development version.");
        }
    }

    private static void RequireSha256(JsonElement owner, string propertyName, string stampPath)
    {
        var value = GetRequiredString(owner, propertyName, stampPath);
        if (value.Length != 64 || value.Any(static character => !Uri.IsHexDigit(character)))
        {
            throw new InvalidOperationException($"Sidecar provenance stamp '{stampPath}' field '{propertyName}' is not an exact SHA-256 value.");
        }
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

    private static JsonDocument ReadBoundedStamp(string stampPath)
    {
        using var stream = new FileStream(
            stampPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read | FileShare.Delete,
            bufferSize: 4096,
            FileOptions.SequentialScan);
        var length = stream.Length;
        if (length <= 0 || length > MaxStampBytes)
        {
            throw new InvalidOperationException($"Sidecar provenance stamp '{stampPath}' exceeds its safe size limit.");
        }

        var bytes = new byte[checked((int)length)];
        stream.ReadExactly(bytes);
        if (stream.Length != length || stream.ReadByte() != -1)
        {
            throw new InvalidOperationException($"Sidecar provenance stamp '{stampPath}' changed while it was read.");
        }
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(bytes, new JsonDocumentOptions
            {
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow,
                MaxDepth = 16,
            });
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"Sidecar provenance stamp '{stampPath}' is malformed.", ex);
        }

        try
        {
            ValidateNoDuplicateStampProperties(document.RootElement, stampPath);
            return document;
        }
        catch
        {
            document.Dispose();
            throw;
        }
    }

    private static void ValidateNoDuplicateStampProperties(JsonElement element, string stampPath)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            {
                if (!names.Add(property.Name))
                {
                    throw new InvalidOperationException($"Sidecar provenance stamp '{stampPath}' contains duplicate property '{property.Name}'.");
                }

                ValidateNoDuplicateStampProperties(property.Value, stampPath);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                ValidateNoDuplicateStampProperties(item, stampPath);
            }
        }
    }

    private static void ValidateStampScalarBounds(JsonElement element, string stampPath)
    {
        if (element.ValueKind == JsonValueKind.String
            && (element.GetString()?.Length ?? 0) > MaxStampScalarCharacters)
        {
            throw new InvalidOperationException($"Sidecar provenance stamp '{stampPath}' contains a string exceeding {MaxStampScalarCharacters} characters.");
        }

        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (property.Name.Length > MaxStampScalarCharacters)
                {
                    throw new InvalidOperationException($"Sidecar provenance stamp '{stampPath}' contains an oversized property name.");
                }

                ValidateStampScalarBounds(property.Value, stampPath);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                ValidateStampScalarBounds(item, stampPath);
            }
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

    private static bool TryResolveFromOverride(TurnInlayRuntimeSidecarAsset asset, out string executablePath)
    {
        var overridePath = Environment.GetEnvironmentVariable("TURNINLAY_RUNTIME_ASSET_ROOT");
        return TryResolveFromRoot(overridePath, asset, out executablePath);
    }

    private static bool TryResolveAppLocal(TurnInlayRuntimeSidecarAsset asset, out string executablePath)
    {
        foreach (var root in new[]
                 {
                     AppContext.BaseDirectory,
                     Path.GetDirectoryName(typeof(TurnInlayRuntimeSidecarResolver).Assembly.Location),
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

    private static bool TryResolveFromRoot(string? root, TurnInlayRuntimeSidecarAsset asset, out string executablePath)
    {
        executablePath = string.Empty;
        if (string.IsNullOrWhiteSpace(root))
        {
            return false;
        }

        var fullRoot = Path.GetFullPath(root);
        var candidates = GetExecutableCandidates(fullRoot, asset)
            .Where(File.Exists)
            .Select(Path.GetFullPath)
            .Distinct(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)
            .ToArray();
        if (candidates.Length > 1)
        {
            throw new InvalidOperationException($"Sidecar root '{fullRoot}' is ambiguous because it contains multiple executable candidates for RID '{asset.RuntimeIdentifier}'.");
        }

        executablePath = candidates.FirstOrDefault() ?? string.Empty;
        return executablePath.Length > 0;
    }

    private static IEnumerable<string> GetExecutableCandidates(string root, TurnInlayRuntimeSidecarAsset asset)
    {
        if (File.Exists(root))
        {
            yield return root;
            yield break;
        }

        yield return Path.Combine(root, asset.ExecutableName);
        yield return Path.Combine(root, asset.RuntimeIdentifier, asset.ExecutableName);
        yield return Path.Combine(root, "runtimes", asset.RuntimeIdentifier, "native", asset.ExecutableName);
    }

    private static void EnsureExecutablePermissions(string executablePath)
    {
        var attributes = File.GetAttributes(executablePath);
        if ((attributes & FileAttributes.ReparsePoint) != 0)
        {
            throw new InvalidOperationException($"Rejected sidecar executable '{executablePath}' because links and reparse points are not accepted.");
        }

        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var mode = File.GetUnixFileMode(executablePath);
        if ((mode & (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) == 0)
        {
            throw new InvalidOperationException($"Rejected sidecar executable '{executablePath}' because it is not already executable.");
        }
    }
}

internal enum TurnInlayRuntimeSidecarIdentityKind
{
    Unsupported,
    Dev,
}

internal sealed record TurnInlayResolvedRuntimeSidecar(
    TurnInlayRuntimeSidecarAsset Asset,
    string ExecutablePath,
    string Description,
    string Version,
    TurnInlayRuntimeSidecarIdentityKind IdentityKind,
    TurnInlaySelectedRuntimeSidecarIdentity SelectedIdentity,
    bool StampSourceMatched,
    bool ExecutableHashMatched,
    string ExecutableSha256);

internal sealed record TurnInlayResolvedManagedWslSidecar(
    string Distro,
    string LinuxExecutablePath,
    TurnInlayRuntimeSidecarAsset Asset,
    string Description,
    string Version,
    TurnInlayRuntimeSidecarIdentityKind IdentityKind,
    TurnInlaySelectedRuntimeSidecarIdentity SelectedIdentity,
    bool StampSourceMatched,
    bool ExecutableHashMatched,
    TurnInlayManagedWslBuildProvenance? BuildProvenance,
    string ExecutableSha256,
    string StampSha256,
    int StampSchemaVersion);

internal readonly record struct TurnInlayManagedWslProvenanceValidation(
    bool StampSourceMatched,
    bool ExecutableHashMatched,
    string ExecutableSha256,
    string StampSha256);

internal sealed record TurnInlaySelectedRuntimeSidecarIdentity(
    string DevVersion,
    string ExpectedForkSourceCommit);

internal sealed record TurnInlayRuntimeSidecarAsset(
    string RuntimeIdentifier,
    string AssetName,
    string ExecutableName);
