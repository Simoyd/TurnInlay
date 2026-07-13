namespace OpenCodeAvalonia.Core;

internal static class OpenCodeToolIdentity
{
    public static string Canonicalize(string? toolName)
    {
        return string.IsNullOrWhiteSpace(toolName)
            ? string.Empty
            : toolName.Trim().ToLowerInvariant();
    }

    public static bool Is(string? toolName, string canonicalToolId)
    {
        return string.Equals(Canonicalize(toolName), canonicalToolId, StringComparison.Ordinal);
    }
}
