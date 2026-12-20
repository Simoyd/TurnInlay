namespace TurnInlay.SampleHostCommon;

public static class TurnInlaySampleHostFilesystemNames
{
    public static string AppDataDirectoryName => OperatingSystem.IsWindows()
        ? "TurnInlay"
        : "turninlay";

    public static string DebugHostTempDirectoryName => OperatingSystem.IsWindows()
        ? "TurnInlay.DebugHost"
        : "turninlay.debughost";
}
