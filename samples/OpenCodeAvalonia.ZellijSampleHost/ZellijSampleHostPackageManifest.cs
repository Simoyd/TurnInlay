using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace OpenCodeAvalonia.ZellijSampleHost;

public sealed record ZellijSampleHostPackageManifest(
    int SchemaVersion,
    string InstallId,
    string AppVersion,
    string Commit,
    string Channel,
    string RuntimeIdentifier,
    string SidecarIdentity,
    bool AllowDevOverrides = false,
    string ValidationCaveats = "local/manual alpha; CI not run unless separately recorded")
{
    public const string FileName = "opencodeavalonia-package.json";
    public const int CurrentSchemaVersion = 1;

    public static readonly string[] ReleaseBlockedDevOverrideEnvironmentVariables =
    [
        "OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT",
        "OPENCODE_AVALONIA_WSL_LINUX_SIDECAR_PATH",
        "OPENCODE_AVALONIA_WSL_PACKAGE_ASSET_ROOT",
        "OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH",
        "OPENCODE_AVALONIA_UPSTREAM_ROOT",
        "OPENCODE_AVALONIA_BUN_PATH",
    ];

    private static readonly Regex SafeInstallIdPattern = new("^[a-z0-9][a-z0-9._-]{0,63}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly HashSet<string> WindowsReservedDeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "con",
        "prn",
        "aux",
        "nul",
        "com1",
        "com2",
        "com3",
        "com4",
        "com5",
        "com6",
        "com7",
        "com8",
        "com9",
        "lpt1",
        "lpt2",
        "lpt3",
        "lpt4",
        "lpt5",
        "lpt6",
        "lpt7",
        "lpt8",
        "lpt9",
    };
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static ZellijSampleHostPackageManifestLoadResult TryLoadFromAppBase(string? appBaseDirectory)
    {
        if (string.IsNullOrWhiteSpace(appBaseDirectory))
        {
            appBaseDirectory = AppContext.BaseDirectory;
        }

        var markerPath = Path.Combine(appBaseDirectory, FileName);
        if (!File.Exists(markerPath))
        {
            return ZellijSampleHostPackageManifestLoadResult.NotFound;
        }

        try
        {
            var json = File.ReadAllText(markerPath);
            var manifest = JsonSerializer.Deserialize<ZellijSampleHostPackageManifest>(json, JsonOptions);
            if (manifest is null)
            {
                return ZellijSampleHostPackageManifestLoadResult.Invalid($"Package marker '{FileName}' is empty or invalid JSON.");
            }

            if (manifest.SchemaVersion != CurrentSchemaVersion)
            {
                return ZellijSampleHostPackageManifestLoadResult.Invalid($"Package marker '{FileName}' has unsupported schemaVersion '{manifest.SchemaVersion}'.");
            }

            var installId = manifest.InstallId;
            if (!IsSafeInstallId(installId))
            {
                return ZellijSampleHostPackageManifestLoadResult.Invalid(
                    $"Package marker '{FileName}' installId must be a valid release ID: required, 1..64 chars, lowercase ASCII letters/digits/'.'/'_'/'-' only, starts with a letter/digit, does not end with '.', is not 'source-dev', and is not a Windows reserved device name including extensions.");
            }

            manifest = manifest with
            {
                InstallId = installId,
                AppVersion = NormalizeManifestText(manifest.AppVersion, "unknown"),
                Commit = NormalizeManifestText(manifest.Commit, "unknown"),
                Channel = NormalizeManifestText(manifest.Channel, "local-alpha"),
                RuntimeIdentifier = NormalizeManifestText(manifest.RuntimeIdentifier, "unknown"),
                SidecarIdentity = NormalizeManifestText(manifest.SidecarIdentity, "unproven"),
                ValidationCaveats = NormalizeManifestText(manifest.ValidationCaveats, "local/manual alpha; CI not run unless separately recorded"),
            };
            return ZellijSampleHostPackageManifestLoadResult.Valid(manifest);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            return ZellijSampleHostPackageManifestLoadResult.Invalid($"Package marker '{FileName}' could not be read safely. {ex.Message}");
        }
    }

    public static void Write(string path, ZellijSampleHostPackageManifest manifest)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, JsonSerializer.Serialize(manifest, JsonOptions));
    }

    internal static bool IsSafeInstallId(string? value)
    {
        if (string.IsNullOrEmpty(value)
            || !SafeInstallIdPattern.IsMatch(value)
            || value.EndsWith(".", StringComparison.Ordinal)
            || string.Equals(value, ZellijSampleHostSettings.SourceDevInstallId, StringComparison.Ordinal))
        {
            return false;
        }

        var dotIndex = value.IndexOf(".", StringComparison.Ordinal);
        var baseName = dotIndex < 0 ? value : value[..dotIndex];
        return !WindowsReservedDeviceNames.Contains(baseName);
    }

    private static string NormalizeManifestText(string? value, string fallback)
    {
        value = value?.Trim();
        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }
}

public sealed record ZellijSampleHostPackageManifestLoadResult(
    ZellijSampleHostPackageManifest? Manifest,
    bool HasInvalidMarker,
    string? ErrorMessage)
{
    public static ZellijSampleHostPackageManifestLoadResult NotFound { get; } = new(null, false, null);

    public static ZellijSampleHostPackageManifestLoadResult Valid(ZellijSampleHostPackageManifest manifest) => new(manifest, false, null);

    public static ZellijSampleHostPackageManifestLoadResult Invalid(string errorMessage) => new(null, true, errorMessage);
}
