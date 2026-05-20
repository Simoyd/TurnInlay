namespace OpenCodeAvalonia.Runtime;

internal static class OpenCodeRuntimeStreamDiagnostics
{
    public const string EnvironmentVariableName = "OPENCODE_AVALONIA_STREAM_DIAGNOSTICS";
    public const string CorrelationHeaderName = "x-opencode-avalonia-stream-diagnostic";
    public const string SchemaMarker = "opencode.avalonia.stream.diagnostics.v1";

    public static bool IsEnabled()
    {
        return IsTruthy(Environment.GetEnvironmentVariable(EnvironmentVariableName));
    }

    public static bool IsDevSourceLaunchEnabled()
    {
        return IsTruthy(Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH"));
    }

    public static string CreateCorrelationLabel()
    {
        return "ocav-" + Guid.NewGuid().ToString("N")[..24];
    }

    private static bool IsTruthy(string? value)
    {
        return string.Equals(value, "1", StringComparison.Ordinal)
               || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
               || string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase);
    }
}
