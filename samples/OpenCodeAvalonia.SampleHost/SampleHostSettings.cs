using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.SampleHost;

public sealed record SampleHostSettings(string WorkspacePath, string StorageRoot, bool AutosaveEnabled)
{
    public const string DefaultWorkspacePath = @"C:\Users\operator\source\repos\chat";

    public static OpenCodeModelSelection DefaultPreferredModel { get; } = new("openai", "gpt-5.5", "low");

    public OpenCodeModelSelection? PreferredModel { get; init; } = DefaultPreferredModel;

    public bool AutoStartEnabled { get; init; } = true;

    public static SampleHostSettings CreateDefault()
    {
        return new SampleHostSettings(
            DefaultWorkspacePath,
            Path.Combine(Path.GetTempPath(), "OpenCodeAvalonia.SampleHost"),
            AutosaveEnabled: false);
    }

    public static SampleHostSettings FromArgs(IReadOnlyList<string> args)
    {
        var settings = CreateDefault();
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (string.Equals(arg, "--workspace", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count)
            {
                settings = settings with { WorkspacePath = args[++i] };
            }
            else if (string.Equals(arg, "--storage-root", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count)
            {
                settings = settings with { StorageRoot = args[++i] };
            }
            else if (string.Equals(arg, "--autosave", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count)
            {
                settings = settings with { AutosaveEnabled = bool.TryParse(args[++i], out var enabled) && enabled };
            }
            else if (!arg.StartsWith("--", StringComparison.Ordinal) && string.Equals(settings.WorkspacePath, DefaultWorkspacePath, StringComparison.OrdinalIgnoreCase))
            {
                settings = settings with { WorkspacePath = arg };
            }
        }

        return settings;
    }
}
