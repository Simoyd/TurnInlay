using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.SampleHostCommon;

namespace OpenCodeAvalonia.DebugHost;

public sealed record DebugHostSettings(string WorkspacePath, string StorageRoot, bool AutosaveEnabled)
{
    public static OpenCodeModelSelection DefaultPreferredModel { get; } = new("openai", "gpt-5.5", "low");

    public OpenCodeModelSelection? PreferredModel { get; init; } = DefaultPreferredModel;

    public bool AutoStartEnabled { get; init; } = true;

    public DebugHostDiagnosticsSettings Diagnostics { get; init; } = DebugHostDiagnosticsSettings.Disabled;

    public static DebugHostSettings CreateDefault()
    {
        return new DebugHostSettings(
            ResolveDefaultWorkspacePath(),
            Path.Combine(Path.GetTempPath(), OpenCodeSampleHostFilesystemNames.DebugHostTempDirectoryName),
            AutosaveEnabled: false)
        {
            AutoStartEnabled = false,
        };
    }

    public static DebugHostSettings FromArgs(IReadOnlyList<string> args)
    {
        var settings = CreateDefault();
        var workspaceSet = false;
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (string.Equals(arg, "--workspace", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count)
            {
                settings = settings with { WorkspacePath = args[++i], AutoStartEnabled = true };
                workspaceSet = true;
            }
            else if (string.Equals(arg, "--storage-root", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count)
            {
                settings = settings with { StorageRoot = args[++i] };
            }
            else if (string.Equals(arg, "--autosave", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count)
            {
                settings = settings with { AutosaveEnabled = bool.TryParse(args[++i], out var enabled) && enabled };
            }
            else if (string.Equals(arg, "--diagnostics-http", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count)
            {
                settings = settings with
                {
                    Diagnostics = settings.Diagnostics with { HttpEnabled = bool.TryParse(args[++i], out var enabled) && enabled },
                };
            }
            else if (string.Equals(arg, "--diagnostics-port", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count)
            {
                settings = settings with
                {
                    Diagnostics = settings.Diagnostics with { Port = int.TryParse(args[++i], out var port) && port > 0 ? port : 0 },
                };
            }
            else if (string.Equals(arg, "--diagnostics-token", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count)
            {
                settings = settings with
                {
                    Diagnostics = settings.Diagnostics with { Token = string.IsNullOrWhiteSpace(args[++i]) ? null : args[i] },
                };
            }
            else if (!arg.StartsWith("--", StringComparison.Ordinal) && !workspaceSet)
            {
                settings = settings with { WorkspacePath = arg, AutoStartEnabled = true };
                workspaceSet = true;
            }
        }

        return settings;
    }

    private static string ResolveDefaultWorkspacePath()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(home))
        {
            return home;
        }

        try
        {
            var currentDirectory = Directory.GetCurrentDirectory();
            return string.IsNullOrWhiteSpace(currentDirectory) ? string.Empty : currentDirectory;
        }
        catch
        {
            return string.Empty;
        }
    }
}

public sealed record DebugHostDiagnosticsSettings(bool HttpEnabled, int Port, string? Token)
{
    public static DebugHostDiagnosticsSettings Disabled { get; } = new(false, 0, null);
}
