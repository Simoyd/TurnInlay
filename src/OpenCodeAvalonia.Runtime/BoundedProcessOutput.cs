using System.Text;

namespace OpenCodeAvalonia.Runtime;

internal sealed class BoundedProcessOutput(int maximumCharacters)
{
    private const string TruncationMarker = "\n[process output truncated]";
    internal static readonly int TruncationReservationCharacters = 2 * TruncationMarker.Length;
    private readonly object _sync = new();
    private int _remaining = Math.Max(0, maximumCharacters - TruncationReservationCharacters);

    public async Task<string> ReadAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        var result = new StringBuilder();
        var buffer = new char[4096];
        var truncated = false;
        while (true)
        {
            var read = await reader.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            var retained = 0;
            lock (_sync)
            {
                retained = Math.Min(read, _remaining);
                _remaining -= retained;
            }

            if (retained > 0)
            {
                result.Append(buffer, 0, retained);
            }

            truncated |= retained != read;
        }

        if (truncated)
        {
            result.Append(TruncationMarker);
        }

        return result.ToString().Trim();
    }
}
