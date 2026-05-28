namespace OpenCodeAvalonia.ZellijSampleHost;

public sealed record ZellijSampleWorkspaceReference(
    ZellijSampleWorkspaceTargetKind TargetKind,
    string? Authority,
    string DisplayPath,
    string ServerPath,
    Uri? ServerEndpoint)
{
    public static ZellijSampleWorkspaceReference Local(string displayPath)
    {
        var normalized = NormalizeDisplayPath(displayPath);
        return new ZellijSampleWorkspaceReference(
            ZellijSampleWorkspaceTargetKind.LocalCurrentRid,
            null,
            normalized,
            normalized,
            null);
    }

    public string TargetLabel => TargetKind == ZellijSampleWorkspaceTargetKind.WslDistro
        ? string.IsNullOrWhiteSpace(Authority) ? "WSL" : $"WSL: {Authority}"
        : "Windows/local";

    public string DisplayLabel => $"{TargetLabel} · {ServerPath}";

    public ZellijSampleWorkspaceTargetState ToState()
    {
        return new ZellijSampleWorkspaceTargetState(
            TargetKind,
            string.IsNullOrWhiteSpace(Authority) ? null : Authority.Trim(),
            ServerEndpoint?.ToString(),
            string.IsNullOrWhiteSpace(ServerPath) ? null : ServerPath.Trim());
    }

    public ZellijSampleSessionBindingState ToSessionBinding()
    {
        return new ZellijSampleSessionBindingState(
            TargetKind,
            string.IsNullOrWhiteSpace(Authority) ? null : Authority.Trim(),
            ServerPath.Trim(),
            ServerEndpoint?.ToString());
    }

    private static string NormalizeDisplayPath(string displayPath)
    {
        if (string.IsNullOrWhiteSpace(displayPath))
        {
            return string.Empty;
        }

        try
        {
            return Path.GetFullPath(displayPath);
        }
        catch
        {
            return displayPath;
        }
    }
}
