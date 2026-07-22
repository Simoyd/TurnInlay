namespace OpenCodeAvalonia.Runtime;

internal static class OpenCodeSelectedEventProjection
{
    public const string SelectorQueryName = "oca_event_projection";
    public const string Selector = "transcript-history-v1";
    public const string AcknowledgementHeaderName = "X-OpenCode-Avalonia-Event-Projection";

    public static string AddToPath(string path)
    {
        var separator = path.Contains('?', StringComparison.Ordinal) ? '&' : '?';
        return $"{path}{separator}{SelectorQueryName}={Uri.EscapeDataString(Selector)}";
    }

    public static void RequireAcknowledgement(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues(AcknowledgementHeaderName, out var values)
            || values.ToArray() is not [var acknowledgement]
            || !string.Equals(acknowledgement, Selector, StringComparison.Ordinal))
        {
            throw new InvalidDataException("The selected OpenCode event projection was not acknowledged exactly.");
        }
    }
}
