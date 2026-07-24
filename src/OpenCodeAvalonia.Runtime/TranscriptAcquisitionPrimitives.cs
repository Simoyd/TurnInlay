using System.Net.Sockets;
using System.Text.Json;

namespace OpenCodeAvalonia.Runtime;

internal enum TranscriptAcquisitionScopeKind
{
    Baseline,
    CatalogRefresh,
    Region,
}

internal sealed record TranscriptAcquisitionScope(
    TranscriptAcquisitionScopeKind Kind,
    string SessionId,
    string? Identity = null)
{
    public static TranscriptAcquisitionScope Baseline(string sessionId) => new(TranscriptAcquisitionScopeKind.Baseline, sessionId);
    public static TranscriptAcquisitionScope CatalogRefresh(string sessionId) => new(TranscriptAcquisitionScopeKind.CatalogRefresh, sessionId);
    public static TranscriptAcquisitionScope Region(string sessionId, string markerId) => new(TranscriptAcquisitionScopeKind.Region, sessionId, markerId);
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

    public static bool ShouldRetry(Exception exception, int completedAttempt) =>
        completedAttempt < MaximumAttempts && IsTransient(exception);

    public static bool IsTransient(Exception exception)
    {
        var chain = EnumerateExceptionChain(exception).ToArray();
        if (chain.Any(static current => current is OperationCanceledException
                or ObjectDisposedException
                or InvalidDataException
                or InvalidOperationException
                or JsonException
                or FormatException
                or TimeoutException
                or HttpRequestException { StatusCode: not null }))
        {
            return false;
        }

        var hasTypedTransportOwner = chain.Any(static current => current is HttpRequestException or SocketException);
        if (!hasTypedTransportOwner)
        {
            return false;
        }

        foreach (var current in chain)
        {
            if (current is SocketException socket
                && socket.SocketErrorCode is SocketError.ConnectionReset
                    or SocketError.ConnectionRefused
                    or SocketError.TimedOut)
            {
                return true;
            }

            if (current is (HttpRequestException or IOException or SocketException)
                && TransientMessages.Any(candidate => current.Message.Contains(candidate, StringComparison.OrdinalIgnoreCase)))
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
