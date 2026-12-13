using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.ZellijSampleHost;

public sealed record ZellijSampleWorkspaceReference
{
    private ZellijSampleWorkspaceReference(string displayPath, string executionPath, string? authority)
    {
        DisplayPath = displayPath;
        ExecutionPath = executionPath;
        Authority = authority;
    }

    public string DisplayPath { get; }
    public string ExecutionPath { get; }
    public string? Authority { get; }
    public ZellijSampleWorkspaceTargetKind TargetKind => Authority is null
        ? ZellijSampleWorkspaceTargetKind.LocalCurrentRid
        : ZellijSampleWorkspaceTargetKind.WslDistro;
    public OpenCodeRuntimeAcquisitionKind AcquisitionKind => Authority is null
        ? OpenCodeRuntimeAcquisitionKind.BuiltInCurrentRid
        : OpenCodeRuntimeAcquisitionKind.ManagedWsl;

    public static ZellijSampleWorkspaceReference Local(string displayPath)
    {
        var normalized = NormalizeDisplayPath(displayPath);
        return new ZellijSampleWorkspaceReference(normalized, normalized, null);
    }

    internal static ZellijSampleWorkspaceReference ManagedWsl(string authority, string displayPath, string linuxPath) =>
        new(displayPath, linuxPath, authority.Trim());

    public string TargetLabel => Authority is null ? "Windows/local" : $"Managed Ubuntu WSL: {Authority}";

    public string DisplayLabel => $"{TargetLabel} · {ExecutionPath}";

    public ZellijSampleWorkspaceTargetState ToState()
    {
        return new ZellijSampleWorkspaceTargetState(
            TargetKind,
            string.IsNullOrWhiteSpace(Authority) ? null : Authority.Trim(),
            ServerPath: string.IsNullOrWhiteSpace(ExecutionPath) ? null : ExecutionPath.Trim(),
            AcquisitionKind: AcquisitionKind);
    }

    public ZellijSampleSessionBindingState ToSessionBinding()
    {
        return new ZellijSampleSessionBindingState(
            TargetKind,
            string.IsNullOrWhiteSpace(Authority) ? null : Authority.Trim(),
            ExecutionPath.Trim(),
            AcquisitionKind: AcquisitionKind);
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
