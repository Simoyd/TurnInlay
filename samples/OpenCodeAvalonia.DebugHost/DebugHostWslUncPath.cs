namespace OpenCodeAvalonia.DebugHost;

internal sealed record DebugHostWslUncPath(string Distro, string LinuxPath)
{
    private const string ExtendedUncPrefix = @"\\?\UNC\";
    private const string UncPrefix = @"\\";

    internal static bool TryParse(string? path, out DebugHostWslUncPath parsed, out string? errorMessage)
    {
        parsed = new DebugHostWslUncPath(string.Empty, string.Empty);
        errorMessage = null;

        if (string.IsNullOrWhiteSpace(path))
        {
            errorMessage = "The folder picker did not return a path.";
            return false;
        }

        if (DebugHostManagedWslInput.ContainsControlCharacter(path))
        {
            errorMessage = "WSL UNC paths cannot contain control characters.";
            return false;
        }

        if (LooksLikeDrivePath(path) || LooksLikeUri(path))
        {
            errorMessage = "Select a WSL UNC path such as \\\\wsl.localhost\\Ubuntu\\home\\user\\repo.";
            return false;
        }

        var remaining = path;
        if (remaining.StartsWith(ExtendedUncPrefix, StringComparison.OrdinalIgnoreCase))
        {
            remaining = remaining[ExtendedUncPrefix.Length..];
        }
        else if (remaining.StartsWith(UncPrefix, StringComparison.Ordinal))
        {
            remaining = remaining[UncPrefix.Length..];
        }
        else
        {
            errorMessage = "Select a WSL UNC path such as \\\\wsl.localhost\\Ubuntu\\home\\user\\repo.";
            return false;
        }

        var providerEnd = remaining.IndexOf('\\', StringComparison.Ordinal);
        if (providerEnd <= 0)
        {
            errorMessage = "WSL UNC path must include a distro share.";
            return false;
        }

        var provider = remaining[..providerEnd];
        if (!string.Equals(provider, "wsl.localhost", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(provider, "wsl$", StringComparison.OrdinalIgnoreCase))
        {
            errorMessage = "Only WSL UNC paths under \\\\wsl.localhost or \\\\wsl$ are supported.";
            return false;
        }

        remaining = remaining[(providerEnd + 1)..];
        var distroEnd = remaining.IndexOf('\\', StringComparison.Ordinal);
        var distro = distroEnd < 0 ? remaining : remaining[..distroEnd];
        if (string.IsNullOrWhiteSpace(distro))
        {
            errorMessage = "WSL UNC path must include a non-empty distro share.";
            return false;
        }

        var pathPart = distroEnd < 0 ? string.Empty : remaining[(distroEnd + 1)..];
        if (pathPart.StartsWith('\\'))
        {
            errorMessage = "WSL UNC path contains an empty or malformed path segment.";
            return false;
        }

        while (pathPart.EndsWith('\\') && pathPart.Length > 0)
        {
            pathPart = pathPart[..^1];
        }

        if (pathPart.Contains(@"\\", StringComparison.Ordinal))
        {
            errorMessage = "WSL UNC path contains an empty or malformed path segment.";
            return false;
        }

        var linuxPath = pathPart.Length == 0 ? "/" : "/" + pathPart.Replace('\\', '/');
        parsed = new DebugHostWslUncPath(distro, linuxPath);
        return true;
    }

    internal static string? TryCreateSuggestedUnc(string? distro, string? linuxPath)
    {
        var rawDistro = distro ?? string.Empty;
        if (!DebugHostManagedWslInput.IsSupportedManagedUbuntuDistroName(rawDistro))
        {
            return null;
        }

        distro = rawDistro.Trim();

        if (!DebugHostManagedWslInput.TryNormalizeLinuxWorkspacePath(linuxPath, out var normalized))
        {
            normalized = "/home";
        }

        if (string.Equals(normalized, "/", StringComparison.Ordinal))
        {
            return $@"\\wsl.localhost\{distro}";
        }

        return $@"\\wsl.localhost\{distro}\{normalized.TrimStart('/').Replace('/', '\\')}";
    }

    private static bool LooksLikeDrivePath(string path)
    {
        return path.Length >= 2 && char.IsLetter(path[0]) && path[1] == ':';
    }

    private static bool LooksLikeUri(string path)
    {
        return path.Contains("://", StringComparison.Ordinal) || path.StartsWith("file:", StringComparison.OrdinalIgnoreCase);
    }
}
