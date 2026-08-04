using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace OpenCodeAvalonia.Runtime.Tests;

internal static class TranscriptSizeParityTestContent
{
    internal const int FormerFactsLimitBytes = 8 * 1024 * 1024;
    internal const int FormerLargeBodyLimitBytes = 80 * 1024 * 1024;
    internal const int FormerFactsMaxTokens = 1_000_000;
    internal const int FormerFactsMaxPropertiesAndContainers = 250_000;
    internal const string PayloadSentinel = "OCA_TRANSCRIPT_SIZE_PARITY_";

    internal static RepeatedUtf8JsonContent CreateTextMessageContent(
        string sessionId,
        string messageId,
        int repeatedCharacters,
        bool page,
        bool declareContentLength,
        string role = "user",
        string? parentMessageId = null,
        bool summary = false,
        string? finish = null,
        ContentSerializationGate? gate = null)
    {
        var partId = $"part-{messageId}";
        var info = new StringBuilder()
            .Append("{\"id\":").Append(JsonSerializer.Serialize(messageId))
            .Append(",\"sessionID\":").Append(JsonSerializer.Serialize(sessionId))
            .Append(",\"role\":").Append(JsonSerializer.Serialize(role));
        if (parentMessageId is not null)
        {
            info.Append(",\"parentID\":").Append(JsonSerializer.Serialize(parentMessageId));
        }
        if (summary)
        {
            info.Append(",\"summary\":true");
        }
        if (finish is not null)
        {
            info.Append(",\"finish\":").Append(JsonSerializer.Serialize(finish));
        }
        info.Append(",\"time\":{\"created\":1700000000000}}");

        var prefix = (page ? "[" : string.Empty)
            + "{\"info\":" + info
            + ",\"parts\":[{\"id\":" + JsonSerializer.Serialize(partId)
            + ",\"messageID\":" + JsonSerializer.Serialize(messageId)
            + ",\"sessionID\":" + JsonSerializer.Serialize(sessionId)
            + ",\"type\":\"text\",\"text\":" + JsonSerializer.Serialize(PayloadSentinel)[..^1];
        var suffix = "\"}]}" + (page ? "]" : string.Empty);
        return new RepeatedUtf8JsonContent(
            prefix,
            "A",
            repeatedCharacters,
            suffix,
            declareContentLength,
            gate);
    }

    internal static RepeatedUtf8JsonContent CreateComplexityPageContent(
        string sessionId,
        string messageId,
        int repeatedValues)
    {
        var prefix = "[{\"info\":{\"id\":" + JsonSerializer.Serialize(messageId)
            + ",\"sessionID\":" + JsonSerializer.Serialize(sessionId)
            + ",\"role\":\"user\",\"time\":{\"created\":1700000000000}},\"parts\":[{\"id\":\"part-complexity\""
            + ",\"messageID\":" + JsonSerializer.Serialize(messageId)
            + ",\"sessionID\":" + JsonSerializer.Serialize(sessionId)
            + ",\"type\":\"text\",\"ignored\":[";
        const string suffix = "0],\"text\":\"complexity accepted\"}]}]";
        return new RepeatedUtf8JsonContent(prefix, "0,", repeatedValues, suffix, declareContentLength: true);
    }

    internal static string CreatePropertyContainerPageJson(
        string sessionId,
        string messageId,
        int emptyObjectCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(emptyObjectCount, 1);
        var prefix = "[{\"info\":{\"id\":" + JsonSerializer.Serialize(messageId)
            + ",\"sessionID\":" + JsonSerializer.Serialize(sessionId)
            + ",\"role\":\"user\",\"time\":{\"created\":1700000000000}},\"parts\":[{\"id\":\"part-properties\""
            + ",\"messageID\":" + JsonSerializer.Serialize(messageId)
            + ",\"sessionID\":" + JsonSerializer.Serialize(sessionId)
            + ",\"type\":\"text\",\"ignored\":[";
        var body = new StringBuilder(prefix.Length + emptyObjectCount * 3 + 64).Append(prefix);
        for (var index = 0; index < emptyObjectCount; index++)
        {
            if (index > 0)
            {
                body.Append(',');
            }
            body.Append("{}");
        }
        return body.Append("],\"text\":\"properties accepted\"}]}]").ToString();
    }

    internal static string CreateDepthPageJson(string sessionId, string messageId, int nestedArrayDepth)
    {
        return "[{\"info\":{\"id\":" + JsonSerializer.Serialize(messageId)
            + ",\"sessionID\":" + JsonSerializer.Serialize(sessionId)
            + ",\"role\":\"user\",\"ignored\":" + new string('[', nestedArrayDepth) + "0" + new string(']', nestedArrayDepth)
            + ",\"time\":{\"created\":1700000000000}},\"parts\":[{\"id\":\"part-depth\""
            + ",\"messageID\":" + JsonSerializer.Serialize(messageId)
            + ",\"sessionID\":" + JsonSerializer.Serialize(sessionId)
            + ",\"type\":\"text\",\"text\":\"depth accepted\"}]}]";
    }

    internal static RepeatedUtf8JsonContent CreateNoReplySeedContent(
        string messageId,
        int repeatedCharacters)
    {
        var prefix = "{\"model\":{\"providerID\":\"test\",\"modelID\":\"test-model\"},\"agent\":\"build\",\"noReply\":true"
            + ",\"messageID\":" + JsonSerializer.Serialize(messageId)
            + ",\"parts\":[{\"type\":\"text\",\"text\":" + JsonSerializer.Serialize(PayloadSentinel)[..^1];
        return new RepeatedUtf8JsonContent(prefix, "A", repeatedCharacters, "\"}]}", declareContentLength: true);
    }

    internal static RepeatedUtf8JsonContent CreateTextPartUpdateContent(
        string sessionId,
        string messageId,
        string partId,
        int repeatedCharacters)
    {
        var prefix = "{\"id\":" + JsonSerializer.Serialize(partId)
            + ",\"messageID\":" + JsonSerializer.Serialize(messageId)
            + ",\"sessionID\":" + JsonSerializer.Serialize(sessionId)
            + ",\"type\":\"text\",\"text\":" + JsonSerializer.Serialize(PayloadSentinel)[..^1];
        return new RepeatedUtf8JsonContent(prefix, "A", repeatedCharacters, "\"}", declareContentLength: true);
    }

    internal static HttpResponseMessage JsonResponse(HttpContent content)
    {
        content.Headers.ContentType ??= MediaTypeHeaderValue.Parse("application/json");
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    internal static HttpResponseMessage JsonResponse(byte[] bytes, string mediaType = "application/json")
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse(mediaType);
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    internal static byte[] CreateMalformedUtf8Page(string sessionId, bool nestedPartValue)
    {
        var location = nestedPartValue
            ? "\"ignored\":{\"nested\":\""
            : "\"ignored\":\"";
        var locationSuffix = nestedPartValue ? "\"}," : "\",";
        var prefix = "[{\"info\":{\"id\":\"msg-invalid-utf8\",\"sessionID\":" + JsonSerializer.Serialize(sessionId)
            + ",\"role\":\"user\"," + (nestedPartValue ? string.Empty : location)
            + (nestedPartValue ? string.Empty : string.Empty);
        var middle = nestedPartValue
            ? "\"time\":{\"created\":1700000000000}},\"parts\":[{\"id\":\"part-invalid\",\"messageID\":\"msg-invalid-utf8\",\"sessionID\":"
                + JsonSerializer.Serialize(sessionId) + ",\"type\":\"text\"," + location
            : string.Empty;
        var suffix = locationSuffix
            + (nestedPartValue
                ? "\"text\":\"valid\"}]}]"
                : "\"time\":{\"created\":1700000000000}},\"parts\":[{\"id\":\"part-invalid\",\"messageID\":\"msg-invalid-utf8\",\"sessionID\":"
                    + JsonSerializer.Serialize(sessionId) + ",\"type\":\"text\",\"text\":\"valid\"}]}]");
        var before = Encoding.ASCII.GetBytes(prefix + middle);
        var after = Encoding.ASCII.GetBytes(suffix);
        var bytes = new byte[before.Length + 1 + after.Length];
        before.CopyTo(bytes, 0);
        bytes[before.Length] = 0xff;
        after.CopyTo(bytes, before.Length + 1);
        return bytes;
    }

    internal static void AssertPayload(string text, int repeatedCharacters)
    {
        Assert.Equal(PayloadSentinel.Length + repeatedCharacters, text.Length);
        Assert.StartsWith(PayloadSentinel, text, StringComparison.Ordinal);
        Assert.Equal(-1, text.AsSpan(PayloadSentinel.Length).IndexOfAnyExcept('A'));
    }
}

internal sealed class ContentSerializationGate
{
    private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal Task Started => _started.Task;

    internal void Release() => _released.TrySetResult();

    internal void MarkStarted() => _started.TrySetResult();

    internal Task WaitForReleaseAsync(CancellationToken cancellationToken) => _released.Task.WaitAsync(cancellationToken);
}

internal sealed class RepeatedUtf8JsonContent : HttpContent
{
    private const int BlockSize = 64 * 1024;
    private readonly byte[] _prefix;
    private readonly byte[] _unit;
    private readonly int _repeatCount;
    private readonly byte[] _suffix;
    private readonly bool _declareContentLength;
    private readonly ContentSerializationGate? _gate;

    internal RepeatedUtf8JsonContent(
        string prefix,
        string unit,
        int repeatCount,
        string suffix,
        bool declareContentLength,
        ContentSerializationGate? gate = null)
    {
        _prefix = Encoding.UTF8.GetBytes(prefix);
        _unit = Encoding.UTF8.GetBytes(unit);
        _repeatCount = repeatCount;
        _suffix = Encoding.UTF8.GetBytes(suffix);
        _declareContentLength = declareContentLength;
        _gate = gate;
        Headers.ContentType = MediaTypeHeaderValue.Parse("application/json");
    }

    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
        SerializeToStreamAsync(stream, context, CancellationToken.None);

    protected override async Task SerializeToStreamAsync(
        Stream stream,
        TransportContext? context,
        CancellationToken cancellationToken)
    {
        await stream.WriteAsync(_prefix, cancellationToken).ConfigureAwait(false);
        if (_gate is not null)
        {
            _gate.MarkStarted();
            await _gate.WaitForReleaseAsync(cancellationToken).ConfigureAwait(false);
        }

        var unitsPerBlock = Math.Max(1, BlockSize / _unit.Length);
        var block = new byte[unitsPerBlock * _unit.Length];
        for (var index = 0; index < unitsPerBlock; index++)
        {
            _unit.CopyTo(block, index * _unit.Length);
        }

        var remaining = _repeatCount;
        while (remaining >= unitsPerBlock)
        {
            await stream.WriteAsync(block, cancellationToken).ConfigureAwait(false);
            remaining -= unitsPerBlock;
        }
        if (remaining > 0)
        {
            await stream.WriteAsync(block.AsMemory(0, remaining * _unit.Length), cancellationToken).ConfigureAwait(false);
        }
        await stream.WriteAsync(_suffix, cancellationToken).ConfigureAwait(false);
    }

    protected override bool TryComputeLength(out long length)
    {
        length = _prefix.LongLength + (long)_unit.Length * _repeatCount + _suffix.LongLength;
        return _declareContentLength;
    }
}
