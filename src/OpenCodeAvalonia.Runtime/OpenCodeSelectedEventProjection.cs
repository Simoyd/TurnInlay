namespace OpenCodeAvalonia.Runtime;

internal static class OpenCodeSelectedEventProjection
{
    public const string SelectorQueryName = "oca_event_projection";
    public const string Selector = "transcript-history-v1";
    public const string AcknowledgementHeaderName = "X-OpenCode-Avalonia-Event-Projection";
    private static readonly HashSet<string> SupportedEventTypes = new(StringComparer.Ordinal)
    {
        "server.connected",
        "server.heartbeat",
        "server.instance.disposed",
        "global.disposed",
        "session.status",
        "permission.asked",
        "permission.replied",
        "question.asked",
        "question.replied",
        "question.rejected",
        "message.updated",
        "message.removed",
        "message.part.updated",
        "message.part.delta",
        "message.part.removed",
        "session.updated",
        "todo.updated",
        "session.created",
        "session.deleted",
        "session.compacted",
        "compaction.catalog.changed",
        "session.error",
    };

    public static bool SupportsAcknowledgedEventType(string type) => SupportedEventTypes.Contains(type);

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
