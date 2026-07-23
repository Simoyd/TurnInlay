using System.Net.Sockets;

namespace OpenCodeAvalonia.Runtime;

internal enum TranscriptAcquisitionScopeKind
{
    Baseline,
    CatalogRefresh,
    ExactMessage,
    Region,
    NoReply,
}

internal sealed record TranscriptAcquisitionScope(
    TranscriptAcquisitionScopeKind Kind,
    string SessionId,
    string? Identity = null)
{
    public static TranscriptAcquisitionScope Baseline(string sessionId) => new(TranscriptAcquisitionScopeKind.Baseline, sessionId);
    public static TranscriptAcquisitionScope CatalogRefresh(string sessionId) => new(TranscriptAcquisitionScopeKind.CatalogRefresh, sessionId);
    public static TranscriptAcquisitionScope ExactMessage(string sessionId, string messageId) => new(TranscriptAcquisitionScopeKind.ExactMessage, sessionId, messageId);
    public static TranscriptAcquisitionScope Region(string sessionId, string markerId) => new(TranscriptAcquisitionScopeKind.Region, sessionId, markerId);
    public static TranscriptAcquisitionScope NoReply(string sessionId, string messageId) => new(TranscriptAcquisitionScopeKind.NoReply, sessionId, messageId);
}

internal static class TranscriptGetRetryPolicy
{
    private static readonly string[] TransientMessages =
    [
        "load failed",
        "network connection was lost",
        "network request failed",
        "failed to fetch",
        "econnreset",
        "econnrefused",
        "etimedout",
        "socket hang up",
    ];

    public const int MaximumAttempts = 3;
    public static TimeSpan AggregateDeadline { get; } = TimeSpan.FromSeconds(30);
    public static IReadOnlyList<TimeSpan> Delays { get; } = [TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(1)];

    public static bool ShouldRetry(HttpMethod method, Exception exception, int completedAttempt) =>
        method == HttpMethod.Get && completedAttempt < MaximumAttempts && IsTransient(exception);

    public static bool IsTransient(Exception exception)
    {
        if (EnumerateExceptionChain(exception).Any(static current => current is HttpRequestException { StatusCode: not null }))
        {
            return false;
        }

        foreach (var current in EnumerateExceptionChain(exception))
        {
            if (current is SocketException socket
                && socket.SocketErrorCode is SocketError.ConnectionReset
                    or SocketError.ConnectionRefused
                    or SocketError.TimedOut)
            {
                return true;
            }

            if (TransientMessages.Any(candidate => current.Message.Contains(candidate, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<Exception> EnumerateExceptionChain(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            yield return current;
        }
    }
}
