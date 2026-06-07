using OpenCodeAvalonia.SampleHostCommon;

namespace OpenCodeAvalonia.ZellijSampleHost;

public sealed record ZellijSampleHostSettings(
    string WorkspacePath,
    string? ShellStatePath = null,
    bool RecoverShellState = false,
    bool ShellStateEnabled = true,
    bool ResetShellState = false,
    bool IsDefaultShellStatePath = false,
    string? EnvironmentRoot = null,
    ZellijSampleHostPackageProfile PackageProfile = ZellijSampleHostPackageProfile.SourceDev,
    ZellijSampleHostPackageManifest? PackageManifest = null,
    string? StartupErrorMessage = null)
{
    internal const string SourceDevInstallId = "source-dev";

    public static ZellijSampleHostSettings CreateDefault()
    {
        return FromArgs(Array.Empty<string>());
    }

    public static ZellijSampleHostSettings FromArgs(IReadOnlyList<string> args)
    {
        return FromArgs(args, ResolveDefaultWorkspacePath(Directory.GetCurrentDirectory()), null);
    }

    internal static ZellijSampleHostSettings FromArgs(IReadOnlyList<string> args, string defaultWorkspacePath, string? localAppDataRoot)
    {
        return FromArgs(args, defaultWorkspacePath, localAppDataRoot, null);
    }

    internal static ZellijSampleHostSettings FromArgs(
        IReadOnlyList<string> args,
        string defaultWorkspacePath,
        string? localAppDataRoot,
        string? appBaseDirectory)
    {
        var environment = ResolveEnvironment(localAppDataRoot, appBaseDirectory);
        var settings = new ZellijSampleHostSettings(
            defaultWorkspacePath,
            Path.Combine(environment.EnvironmentRoot, "shell-state.json"),
            RecoverShellState: true,
            ShellStateEnabled: true,
            IsDefaultShellStatePath: true,
            EnvironmentRoot: environment.EnvironmentRoot,
            PackageProfile: environment.Profile,
            PackageManifest: environment.Manifest);
        var workspaceSet = false;
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (string.Equals(arg, "--workspace", StringComparison.OrdinalIgnoreCase))
            {
                settings = settings with { WorkspacePath = ReadRequiredValue(args, ref i, "--workspace") };
                workspaceSet = true;
            }
            else if (string.Equals(arg, "--shell-state", StringComparison.OrdinalIgnoreCase))
            {
                settings = settings with
                {
                    ShellStatePath = ReadRequiredValue(args, ref i, "--shell-state"),
                    ShellStateEnabled = true,
                    IsDefaultShellStatePath = false,
                };
            }
            else if (string.Equals(arg, "--recover-shell-state", StringComparison.OrdinalIgnoreCase))
            {
                settings = settings with { RecoverShellState = true };
            }
            else if (string.Equals(arg, "--no-recover-shell-state", StringComparison.OrdinalIgnoreCase))
            {
                settings = settings with { RecoverShellState = false };
            }
            else if (string.Equals(arg, "--no-shell-state", StringComparison.OrdinalIgnoreCase))
            {
                settings = settings with
                {
                    ShellStatePath = null,
                    ShellStateEnabled = false,
                    RecoverShellState = false,
                    ResetShellState = false,
                    IsDefaultShellStatePath = false,
                };
            }
            else if (string.Equals(arg, "--reset-shell-state", StringComparison.OrdinalIgnoreCase))
            {
                settings = settings with { ResetShellState = true, RecoverShellState = false };
            }
            else if (arg.StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException($"Unknown Zellij SampleHost option '{arg}'.", nameof(args));
            }
            else if (!arg.StartsWith("--", StringComparison.Ordinal) && !workspaceSet)
            {
                settings = settings with { WorkspacePath = arg };
                workspaceSet = true;
            }
        }

        return settings;
    }

    internal static string ResolveDefaultWorkspacePath(string currentDirectory, string? userProfileRoot = null)
    {
        var home = userProfileRoot is null
            ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
            : userProfileRoot;
        if (!string.IsNullOrWhiteSpace(home))
        {
            return home;
        }

        if (IsWindowsDirectoryFallback(currentDirectory))
        {
            throw new InvalidOperationException("User home directory could not be resolved for the Zellij SampleHost default workspace.");
        }

        if (!string.IsNullOrWhiteSpace(currentDirectory))
        {
            return currentDirectory;
        }

        throw new InvalidOperationException("Default workspace directory could not be resolved for Zellij SampleHost.");
    }

    internal static ZellijSampleHostSettings CreateStartupError(string workspacePath, string message)
    {
        return new ZellijSampleHostSettings(
            workspacePath,
            ShellStateEnabled: false,
            RecoverShellState: false,
            StartupErrorMessage: message);
    }

    internal static string ResolveDefaultShellStatePath(string? localAppDataRoot)
    {
        return Path.Combine(ResolveEnvironment(localAppDataRoot, null).EnvironmentRoot, "shell-state.json");
    }

    internal static ZellijSampleHostEnvironment ResolveEnvironment(string? localAppDataRoot, string? appBaseDirectory)
    {
        var root = localAppDataRoot is null
            ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            : localAppDataRoot;
        if (string.IsNullOrWhiteSpace(root))
        {
            throw new InvalidOperationException("Local app-data directory could not be resolved for Zellij SampleHost shell state.");
        }

        var marker = ZellijSampleHostPackageManifest.TryLoadFromAppBase(appBaseDirectory);
        if (marker.HasInvalidMarker)
        {
            throw new InvalidOperationException(marker.ErrorMessage ?? "The Zellij SampleHost package marker is invalid.");
        }

        if (marker.Manifest is { } manifest)
        {
            RejectReleaseAmbientDevOverridesUnlessAllowed(manifest);
            return new ZellijSampleHostEnvironment(
                Path.Combine(root, OpenCodeSampleHostFilesystemNames.AppDataDirectoryName, manifest.InstallId),
                manifest.AllowDevOverrides ? ZellijSampleHostPackageProfile.DevSnapshotPackage : ZellijSampleHostPackageProfile.ReleasePackage,
                manifest);
        }

        return new ZellijSampleHostEnvironment(
            Path.Combine(root, OpenCodeSampleHostFilesystemNames.AppDataDirectoryName, SourceDevInstallId),
            ZellijSampleHostPackageProfile.SourceDev,
            null);
    }

    private static void RejectReleaseAmbientDevOverridesUnlessAllowed(ZellijSampleHostPackageManifest manifest)
    {
        if (manifest.AllowDevOverrides)
        {
            return;
        }

        var blocked = ZellijSampleHostPackageManifest.ReleaseBlockedDevOverrideEnvironmentVariables
            .Where(static key => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(key)))
            .ToArray();
        if (blocked.Length == 0)
        {
            return;
        }

        throw new InvalidOperationException(
            "Packaged Zellij SampleHost release profile rejects ambient development sidecar overrides. "
            + "Clear these variables or build a dev-snapshot package that explicitly allows them: "
            + string.Join(", ", blocked));
    }

    private static bool IsWindowsDirectoryFallback(string currentDirectory)
    {
        var normalized = currentDirectory.Replace('/', '\\').TrimEnd('\\');
        return string.Equals(normalized, "C:\\Windows", StringComparison.OrdinalIgnoreCase)
            || normalized.StartsWith("C:\\Windows\\", StringComparison.OrdinalIgnoreCase);
    }

    private static string ReadRequiredValue(IReadOnlyList<string> args, ref int index, string optionName)
    {
        if (index + 1 >= args.Count || args[index + 1].StartsWith("--", StringComparison.Ordinal))
        {
            throw new ArgumentException($"{optionName} requires a value.", nameof(args));
        }

        return args[++index];
    }
}

public enum ZellijSampleHostPackageProfile
{
    SourceDev,
    ReleasePackage,
    DevSnapshotPackage,
}

public sealed record ZellijSampleHostEnvironment(
    string EnvironmentRoot,
    ZellijSampleHostPackageProfile Profile,
    ZellijSampleHostPackageManifest? Manifest);
