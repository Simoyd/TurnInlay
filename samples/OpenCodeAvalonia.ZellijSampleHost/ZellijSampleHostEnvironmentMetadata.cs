using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenCodeAvalonia.ZellijSampleHost;

internal sealed record ZellijSampleHostEnvironmentMetadata(
    int SchemaVersion,
    string Profile,
    string EnvironmentRootKind,
    string InstallId,
    string AppVersion,
    string Commit,
    string Channel,
    string RuntimeIdentifier,
    string SidecarIdentity,
    string ValidationCaveats,
    DateTimeOffset LastObservedUtc)
{
    public const string FileName = "environment-metadata.json";
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static void WriteIfEnvironmentRootOwned(ZellijSampleHostSettings settings, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(settings.EnvironmentRoot) || !settings.IsDefaultShellStatePath)
        {
            return;
        }

        var manifest = settings.PackageManifest;
        var metadata = new ZellijSampleHostEnvironmentMetadata(
            CurrentSchemaVersion,
            settings.PackageProfile.ToString(),
            settings.PackageManifest is null ? "source-dev" : "package-marker",
            manifest?.InstallId ?? ZellijSampleHostSettings.SourceDevInstallId,
            manifest?.AppVersion ?? ThisAssemblyInfo.InformationalVersion,
            manifest?.Commit ?? "source-dev",
            manifest?.Channel ?? "source-dev",
            manifest?.RuntimeIdentifier ?? System.Runtime.InteropServices.RuntimeInformation.RuntimeIdentifier,
            manifest?.SidecarIdentity ?? "source-dev current resolver",
            manifest?.ValidationCaveats ?? "source/dev profile; not a packaged release artifact",
            now);

        Directory.CreateDirectory(settings.EnvironmentRoot);
        File.WriteAllText(
            Path.Combine(settings.EnvironmentRoot, FileName),
            JsonSerializer.Serialize(metadata, JsonOptions));
    }
}

internal static class ThisAssemblyInfo
{
    public static string InformationalVersion =>
        typeof(ThisAssemblyInfo).Assembly
            .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), inherit: false)
            .OfType<System.Reflection.AssemblyInformationalVersionAttribute>()
            .FirstOrDefault()?.InformationalVersion
        ?? typeof(ThisAssemblyInfo).Assembly.GetName().Version?.ToString()
        ?? "unknown";
}
