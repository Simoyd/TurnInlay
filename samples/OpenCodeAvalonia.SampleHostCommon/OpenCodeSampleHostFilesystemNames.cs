namespace OpenCodeAvalonia.SampleHostCommon;

public static class OpenCodeSampleHostFilesystemNames
{
    public static string AppDataDirectoryName => OperatingSystem.IsWindows()
        ? "OpenCodeAvalonia"
        : "opencodeavalonia";

    public static string DebugHostTempDirectoryName => OperatingSystem.IsWindows()
        ? "OpenCodeAvalonia.DebugHost"
        : "opencodeavalonia.debughost";
}
