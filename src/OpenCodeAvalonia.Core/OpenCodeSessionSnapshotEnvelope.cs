using System.Text.Json;

namespace OpenCodeAvalonia.Core;

internal static class OpenCodeSessionSnapshotEnvelope
{
    public const int MaxSerializedBytes = 8 * 1024 * 1024;

    public static JsonSerializerOptions SerializerOptions { get; } = new(JsonSerializerDefaults.Web)
    {
        MaxDepth = 64,
        WriteIndented = true,
    };

    public static void EnsureWithinSizeLimit(OpenCodeSessionSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        using var stream = new SizeLimitedWriteStream(MaxSerializedBytes);
        try
        {
            JsonSerializer.Serialize(stream, snapshot, SerializerOptions);
        }
        catch (SnapshotSizeLimitExceededException)
        {
            throw new InvalidDataException("Snapshot exceeds the safe 8 MiB serialized limit.");
        }
    }

    private sealed class SnapshotSizeLimitExceededException : Exception;

    private sealed class SizeLimitedWriteStream(int maxBytes) : Stream
    {
        private long _length;

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => _length;
        public override long Position { get => _length; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => Add(count);

        public override void Write(ReadOnlySpan<byte> buffer) => Add(buffer.Length);

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Add(buffer.Length);
            return ValueTask.CompletedTask;
        }

        private void Add(int count)
        {
            if (_length + count > maxBytes)
            {
                throw new SnapshotSizeLimitExceededException();
            }

            _length += count;
        }
    }
}
