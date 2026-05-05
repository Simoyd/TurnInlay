namespace OpenCodeAvalonia.ZellijSampleHost;

public sealed record ZellijSampleHostSettings(string WorkspacePath)
{
    public static ZellijSampleHostSettings CreateDefault()
    {
        return new ZellijSampleHostSettings(Directory.GetCurrentDirectory());
    }

    public static ZellijSampleHostSettings FromArgs(IReadOnlyList<string> args)
    {
        var settings = CreateDefault();
        var workspaceSet = false;
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (string.Equals(arg, "--workspace", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count)
            {
                settings = settings with { WorkspacePath = args[++i] };
                workspaceSet = true;
            }
            else if (!arg.StartsWith("--", StringComparison.Ordinal) && !workspaceSet)
            {
                settings = settings with { WorkspacePath = arg };
                workspaceSet = true;
            }
        }

        return settings;
    }
}
