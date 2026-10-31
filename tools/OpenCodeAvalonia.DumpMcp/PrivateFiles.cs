using System.Security.AccessControl;
using System.Security.Principal;

namespace OpenCodeAvalonia.DumpMcp;

public static class PrivateFiles
{
    public static void RequirePrivate(string path)
    {
        SafePaths.Check(path);
        if (!OperatingSystem.IsWindows()) return;
        using var user = WindowsIdentity.GetCurrent();
        FileSystemSecurity acl = Directory.Exists(path)
            ? new DirectoryInfo(path).GetAccessControl()
            : new FileInfo(path).GetAccessControl();
        foreach (FileSystemAccessRule rule in acl.GetAccessRules(true, true, typeof(SecurityIdentifier)))
        {
            var sid = rule.IdentityReference.Value;
            if (rule.AccessControlType == AccessControlType.Allow && sid != user.User?.Value && sid is not "S-1-5-18" and not "S-1-5-32-544")
                throw new BoundaryException("private_acl_required");
        }
    }
}
