using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

internal sealed class OpenCodeWorkspaceIdentityComparer
{
    private static readonly OpenCodeWorkspaceIdentityComparer Default = new(
        OperatingSystem.IsWindows(),
        OpenCodeWindowsMappedDriveResolver.TryResolveMappedDriveRoot);
    private static readonly OpenCodeWorkspaceIdentityComparer Linux = new(OperatingSystem.IsWindows()) { LinuxPaths = true };
    private bool LinuxPaths { get; init; }

    public static OpenCodeWorkspaceIdentityComparer For(OpenCodeRuntimeAcquisitionKind acquisitionKind) =>
        acquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl ? Linux : Default;

    private readonly bool _enableWindowsMappedDriveAliases;
    private readonly Func<string, string?> _mappedDriveRootResolver;

    public OpenCodeWorkspaceIdentityComparer(
        bool enableWindowsMappedDriveAliases,
        Func<string, string?>? mappedDriveRootResolver = null)
    {
        _enableWindowsMappedDriveAliases = enableWindowsMappedDriveAliases;
        _mappedDriveRootResolver = mappedDriveRootResolver ?? OpenCodeWindowsMappedDriveResolver.TryResolveMappedDriveRoot;
    }

    public string NormalizePath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var fullPath = Path.GetFullPath(path)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        if (_enableWindowsMappedDriveAliases && IsWindowsAbsolutePath(path))
        {
            return OperatingSystem.IsWindows()
                ? NormalizeWindowsPathSyntax(fullPath)
                : NormalizeWindowsAbsolutePathLexically(path);
        }

        return fullPath;
    }

    public bool AreEquivalent(string left, string right)
    {
        // Managed execution directories are POSIX, even on a Windows host.
        // Snapshot workspace identities can instead be host paths (drive or UNC).
        if (LinuxPaths && (left.StartsWith('/') || right.StartsWith('/')))
            return left.StartsWith('/') && right.StartsWith('/')
                && string.Equals(left.TrimEnd('/'), right.TrimEnd('/'), StringComparison.Ordinal);
        var normalizedLeft = NormalizePath(left);
        var normalizedRight = NormalizePath(right);
        var comparison = _enableWindowsMappedDriveAliases
            ? StringComparison.OrdinalIgnoreCase
            : OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        if (string.Equals(normalizedLeft, normalizedRight, comparison))
        {
            return true;
        }

        if (!_enableWindowsMappedDriveAliases)
        {
            return false;
        }

        var leftUnc = TryResolveMappedDrivePathToUnc(normalizedLeft);
        var rightUnc = TryResolveMappedDrivePathToUnc(normalizedRight);
        return (leftUnc is not null && string.Equals(leftUnc, normalizedRight, StringComparison.OrdinalIgnoreCase))
               || (rightUnc is not null && string.Equals(normalizedLeft, rightUnc, StringComparison.OrdinalIgnoreCase))
               || (leftUnc is not null && rightUnc is not null && string.Equals(leftUnc, rightUnc, StringComparison.OrdinalIgnoreCase));
    }

    private string? TryResolveMappedDrivePathToUnc(string normalizedPath)
    {
        if (!IsWindowsDrivePath(normalizedPath))
        {
            return null;
        }

        var drive = char.ToUpperInvariant(normalizedPath[0]) + ":";
        var uncRoot = _mappedDriveRootResolver(drive);
        if (string.IsNullOrWhiteSpace(uncRoot) || !IsUncPath(uncRoot))
        {
            return null;
        }

        var normalizedUncRoot = NormalizeWindowsPathSyntax(uncRoot);
        var remainder = normalizedPath.Length > 2
            ? normalizedPath[2..].TrimStart('\\')
            : string.Empty;
        return string.IsNullOrEmpty(remainder)
            ? normalizedUncRoot
            : normalizedUncRoot + "\\" + remainder;
    }

    private static bool IsWindowsAbsolutePath(string path)
    {
        return IsWindowsDrivePath(path) || IsUncPath(path);
    }

    private static bool IsWindowsDrivePath(string path)
    {
        return path.Length >= 2
               && char.IsLetter(path[0])
               && path[1] == ':'
               && (path.Length == 2 || path[2] is '\\' or '/');
    }

    private static bool IsUncPath(string path)
    {
        return path.StartsWith(@"\\", StringComparison.Ordinal)
               || path.StartsWith("//", StringComparison.Ordinal);
    }

    private static string NormalizeWindowsPathSyntax(string path)
    {
        return path.Replace('/', '\\').TrimEnd('\\', '/');
    }

    private static string NormalizeWindowsAbsolutePathLexically(string path)
    {
        var normalized = path.Replace('/', '\\');
        if (normalized.Length >= 2 && char.IsLetter(normalized[0]) && normalized[1] == ':')
        {
            var root = normalized[..2];
            var segments = NormalizeWindowsSegments(normalized.Length > 2 ? normalized[2..] : string.Empty);
            return segments.Count == 0 ? root : root + "\\" + string.Join('\\', segments);
        }

        var uncParts = normalized.TrimStart('\\').Split('\\', StringSplitOptions.RemoveEmptyEntries);
        if (uncParts.Length < 2)
        {
            return NormalizeWindowsPathSyntax(path);
        }

        var uncRoot = @"\\" + uncParts[0] + "\\" + uncParts[1];
        var uncSegments = NormalizeWindowsSegments(uncParts.Skip(2));
        return uncSegments.Count == 0 ? uncRoot : uncRoot + "\\" + string.Join('\\', uncSegments);
    }

    private static List<string> NormalizeWindowsSegments(string path)
    {
        return NormalizeWindowsSegments(path.Split('\\', StringSplitOptions.RemoveEmptyEntries));
    }

    private static List<string> NormalizeWindowsSegments(IEnumerable<string> segments)
    {
        var normalized = new List<string>();
        foreach (var segment in segments)
        {
            if (segment == ".")
            {
                continue;
            }

            if (segment == "..")
            {
                if (normalized.Count > 0)
                {
                    normalized.RemoveAt(normalized.Count - 1);
                }

                continue;
            }

            normalized.Add(segment);
        }

        return normalized;
    }
}

internal static partial class OpenCodeWindowsMappedDriveResolver
{
    public static string? TryResolveMappedDriveRoot(string drive)
    {
        if (!OperatingSystem.IsWindows()
            || string.IsNullOrWhiteSpace(drive)
            || drive.Length != 2
            || !char.IsLetter(drive[0])
            || drive[1] != ':')
        {
            return null;
        }

        return TryResolveMappedDriveRootWindows(drive.ToUpperInvariant());
    }

    [SupportedOSPlatform("windows")]
    private static string? TryResolveMappedDriveRootWindows(string drive)
    {
        var length = 512;
        var builder = new StringBuilder(length);
        var result = WNetGetConnection(drive, builder, ref length);
        if (result == ErrorMoreData)
        {
            builder = new StringBuilder(length);
            result = WNetGetConnection(drive, builder, ref length);
        }

        return result == NoError ? builder.ToString() : null;
    }

    private const int NoError = 0;
    private const int ErrorMoreData = 234;

    [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
    private static extern int WNetGetConnection(string localName, StringBuilder remoteName, ref int length);
}
