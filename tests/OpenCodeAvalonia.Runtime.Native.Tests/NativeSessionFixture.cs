using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace OpenCodeAvalonia.Runtime.Native.Tests;

internal sealed class NativeSessionFixture : HttpMessageHandler
{
    public NativeEventStream Events { get; } = new();
    public JsonObject Transcript { get; set; } = NativeWire.Transcript();
    public JsonObject? SelectedBody { get; set; }
    public JsonArray Inbox { get; } = new();
    public ConcurrentQueue<(string Method, string Path, JsonObject? Body, string Query)> Requests { get; } = new();
    public Func<string, JsonObject?, Task<JsonNode?>>? Override { get; set; }
    public NativeSessionFixture() => Events.Send(NativeWire.Event("server.connected", new(), directory: null));
    public OpenCodeRuntimeSession Session() => new(new()
    {
        WorkspacePath = NativeWire.Directory, ServerEndpoint = new("http://127.0.0.1:1234"),
        ExistingSessionId = NativeWire.Session, RestoreLatestAutosaveOnStart = false,
    }, null, httpClientFactory: endpoint => new(this, false) { BaseAddress = endpoint });

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;
        var body = request.Content is null ? null : NativeWire.Json(await request.Content.ReadAsStringAsync(cancellationToken));
        Requests.Enqueue((request.Method.Method, path, body, request.RequestUri.Query));
        if (path == "/api/event") return new(HttpStatusCode.OK)
        {
            RequestMessage = request, Content = new StreamContent(Events) { Headers = { ContentType = new("text/event-stream") } },
        };
        var result = Override is null ? null : await Override(path, body);
        if (result is null)
        {
            var location = new JsonObject { ["directory"] = NativeWire.Directory };
            result = path switch
            {
                "/api/info" => NativeWire.Json("""{"version":"2.2.5-avalonia.dev"}"""),
                "/api/location" => NativeWire.Json("""{"directory":"/native-fixture","project":{"id":"global","directory":"/native-fixture","canonical":"/native-fixture"}}"""),
                "/api/provider" => new JsonObject { ["location"] = location, ["data"] = new JsonArray(NativeWire.Json("""{"id":"fixture","name":"Fixture","activation":"auto","package":"@opencode/ai/providers/openai-compatible","settings":{"apiKey":"PRIVATE_FIXTURE"}}""")) },
                "/api/model" => new JsonObject { ["location"] = location, ["data"] = new JsonArray(NativeWire.Json("""{"providerID":"fixture","id":"model","modelID":"model","name":"Model","enabled":true,"variants":[],"capabilities":{"tools":true,"input":["text"],"output":["text"]},"time":{"released":0},"cost":[],"status":"active","limit":{"context":64000,"output":4096}}""")) },
                "/api/model/default" => new JsonObject { ["location"] = location, ["data"] = NativeWire.Model() },
                "/api/agent" => new JsonObject { ["location"] = location, ["data"] = new JsonArray(NativeWire.Json("""{"id":"build","name":"build","mode":"primary","description":"Fixture","hidden":false,"permissions":[],"request":{"settings":{},"headers":{},"body":{}}}""")) },
                "/api/command" => new JsonObject { ["location"] = location, ["data"] = new JsonArray() },
                "/api/session/active" => new JsonObject { ["data"] = new JsonObject() },
                "/api/session/ses_fixture/permission" or "/api/session/ses_fixture/form" => new JsonObject { ["data"] = new JsonArray() },
                "/api/experimental/session/ses_fixture/transcript" => new JsonObject { ["data"] = Transcript.DeepClone() },
                "/api/session/ses_fixture/inbox" => new JsonObject { ["data"] = Inbox.DeepClone() },
                "/api/session/ses_fixture/interrupt" => NativeWire.Json("""{"interrupted":true}"""),
                _ when path.StartsWith("/api/experimental/session/ses_fixture/transcript/", StringComparison.Ordinal) => new JsonObject { ["data"] = SelectedBody!.DeepClone() },
                _ when request.Method == HttpMethod.Delete || path.EndsWith("/model") || path.EndsWith("/agent") => null,
                _ => throw new InvalidOperationException($"Unscripted native fixture request: {request.Method} {path}"),
            };
        }
        return new(result is null ? HttpStatusCode.NoContent : HttpStatusCode.OK)
        {
            RequestMessage = request,
            Content = result is null ? null : new StringContent(result.ToJsonString(), Encoding.UTF8, "application/json"),
        };
    }
    protected override void Dispose(bool disposing) { Events.Dispose(); base.Dispose(disposing); }
}
