namespace OpenCodeAvalonia.Runtime;

internal static class OpenCodeRuntimeFilesystemNames
{
    public static string AppDataDirectoryName => OperatingSystem.IsWindows()
        ? "OpenCodeAvalonia"
        : "opencodeavalonia";
}
