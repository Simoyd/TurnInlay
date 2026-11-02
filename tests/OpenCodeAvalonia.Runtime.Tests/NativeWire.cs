using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Channels;

namespace OpenCodeAvalonia.Runtime.Tests;

// Wire fixtures follow upstream packages/schema/src/{event,session-event,session-transcript}.ts
// and packages/protocol/src/groups/session.ts. These are native envelopes, never V1 adapters.
internal static class NativeWire
{
    public const string Session = "ses_fixture";
    public const string Directory = "/native-fixture";
    public static JsonObject Json(string json) => (JsonObject)JsonNode.Parse(json)!;
    public static JsonObject Model() => Json("""{"providerID":"fixture","id":"model"}""");
    public static JsonObject Tokens() => Json("""{"input":0,"output":0,"reasoning":0,"cache":{"read":0,"write":0}}""");
    public static JsonObject Event(string type, JsonObject data, long? seq = null, string? directory = Directory)
    {
        var result = new JsonObject
        {
            ["id"] = "evt_" + Guid.NewGuid().ToString("N"), ["type"] = type, ["created"] = 1000,
            ["data"] = data.DeepClone(),
        };
        if (directory is not null) result["location"] = new JsonObject { ["directory"] = directory };
        // The raw HTTP connection frame is narrower than Schema.ServerEvent.Connected.
        if (type == "server.connected") result.Remove("created");
        if (seq is not null) result["durable"] = new JsonObject
        {
            ["aggregateID"] = data["sessionID"]!.DeepClone(), ["seq"] = seq,
            ["version"] = type is "session.tool.success" or "session.tool.failed" or "session.deleted" ? 2 : 1,
        };
        return Json(result.ToJsonString());
    }
    public static JsonObject Data(string? message = null) => message is null
        ? new() { ["sessionID"] = Session }
        : new() { ["sessionID"] = Session, ["assistantMessageID"] = message };
    public static JsonObject Info() => new()
    {
        ["id"] = Session, ["projectID"] = "global", ["cost"] = 0, ["tokens"] = Tokens(),
        ["time"] = new JsonObject { ["created"] = 1000, ["updated"] = 1000 },
        ["location"] = new JsonObject { ["directory"] = Directory },
    };
    public static JsonObject Transcript(long through = 0, params JsonObject[] entries) => new()
    {
        ["session"] = Info(), ["through"] = through, ["inbox"] = new JsonArray(), ["regions"] = new JsonArray(),
        ["current"] = new JsonArray(entries.Select(e => e.DeepClone()).ToArray()), ["todos"] = new JsonArray(),
        ["stagedContext"] = new JsonObject { ["through"] = through, ["count"] = 0, ["byteCount"] = 0, ["estimatedTokenCount"] = 0 },
    };
    public static JsonObject Entry(long seq, JsonObject message) => new() { ["seq"] = seq, ["message"] = message.DeepClone() };
    public static JsonObject Assistant(string id, string text) => new()
    {
        ["id"] = id, ["type"] = "assistant", ["agent"] = "build", ["model"] = Model(),
        ["time"] = new JsonObject { ["created"] = 1000 }, ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = text }),
    };
}

internal sealed class NativeEventStream : Stream
{
    private readonly Channel<byte[]> _chunks = Channel.CreateUnbounded<byte[]>();
    private ReadOnlyMemory<byte> _pending;
    public bool IsDisposed { get; private set; }
    public void Send(JsonObject envelope) => SendRaw("data: " + envelope.ToJsonString() + "\n\n");
    public void SendRaw(string text) => _chunks.Writer.TryWrite(Encoding.UTF8.GetBytes(text));
    public void End() => _chunks.Writer.TryComplete();
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        while (_pending.IsEmpty)
        {
            if (!await _chunks.Reader.WaitToReadAsync(cancellationToken)) return 0;
            if (_chunks.Reader.TryRead(out var chunk)) _pending = chunk;
        }
        var count = Math.Min(buffer.Length, _pending.Length);
        _pending[..count].CopyTo(buffer); _pending = _pending[count..];
        return count;
    }
    protected override void Dispose(bool disposing) { IsDisposed = true; End(); _pending = default; base.Dispose(disposing); }
    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override int Read(byte[] buffer, int offset, int count) => ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();
    public override void Flush() => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}

internal sealed class NativeStreamHandler(NativeEventStream stream) : HttpMessageHandler
{
    public int Requests { get; private set; }
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Assert.Equal("/api/event", request.RequestUri!.AbsolutePath);
        Requests++;
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            RequestMessage = request, Content = new StreamContent(stream)
            { Headers = { ContentType = new("text/event-stream") } },
        });
    }
}
