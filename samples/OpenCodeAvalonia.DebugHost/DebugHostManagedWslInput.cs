namespace OpenCodeAvalonia.DebugHost;

internal static class DebugHostManagedWslInput
{
    internal static bool IsSupportedManagedUbuntuDistroName(string? distro)
    {
        var rawDistro = distro ?? string.Empty;
        if (ContainsControlCharacter(rawDistro))
        {
            return false;
        }

        distro = rawDistro.Trim();
        return distro.Length > 0
            && (string.Equals(distro, "Ubuntu", StringComparison.Ordinal) || distro.StartsWith("Ubuntu-", StringComparison.Ordinal));
    }

    internal static bool TryNormalizeLinuxWorkspacePath(string? path, out string normalized)
    {
        var rawPath = path ?? string.Empty;
        if (ContainsControlCharacter(rawPath))
        {
            normalized = string.Empty;
            return false;
        }

        normalized = rawPath.Trim();
        if (normalized.Length == 0 || !normalized.StartsWith("/", StringComparison.Ordinal))
        {
            return false;
        }

        if (normalized.Length > 1)
        {
            normalized = normalized.TrimEnd('/');
        }

        return normalized.Length > 0;
    }

    internal static bool ContainsControlCharacter(string value)
    {
        return value.Any(char.IsControl);
    }
}
