using Avalonia.Platform.Storage;

namespace OpenCodeAvalonia.Controls;

internal static class OpenCodeStoragePickerStartLocations
{
    internal static string? ResolveExistingDirectoryStartPath(string? preferredPath)
    {
        return EnumerateExistingDirectoryStartPaths(preferredPath).FirstOrDefault();
    }

    internal static async Task<IStorageFolder?> ResolveExistingDirectoryStartLocationAsync(IStorageProvider storageProvider, string? preferredPath)
    {
        return await ResolveExistingDirectoryStartLocationAsync(preferredPath, path => storageProvider.TryGetFolderFromPathAsync(path)).ConfigureAwait(true);
    }

    internal static async Task<IStorageFolder?> ResolveExistingDirectoryStartLocationAsync(string? preferredPath, Func<string, Task<IStorageFolder?>> resolveFolderAsync)
    {
        foreach (var path in EnumerateExistingDirectoryStartPaths(preferredPath))
        {
            try
            {
                var folder = await resolveFolderAsync(path).ConfigureAwait(true);
                if (folder is not null)
                {
                    return folder;
                }
            }
            catch
            {
            }
        }

        return null;
    }

    private static IEnumerable<string> EnumerateExistingDirectoryStartPaths(string? preferredPath)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var candidate in new[] { preferredPath, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) })
        {
            var path = TryResolveExistingDirectoryPath(candidate);
            if (path is not null && seen.Add(path))
            {
                yield return path;
            }
        }
    }

    private static string? TryResolveExistingDirectoryPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        try
        {
            return Directory.Exists(path) ? Path.GetFullPath(path) : null;
        }
        catch
        {
            return null;
        }
    }
}
