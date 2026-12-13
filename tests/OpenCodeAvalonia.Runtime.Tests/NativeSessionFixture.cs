using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace OpenCodeAvalonia.Runtime.Tests;

internal sealed class NativeSessionFixture : HttpMessageHandler
{
    public NativeEventStream Events { get; set; } = new();
    public JsonObject Transcript { get; set; } = NativeWire.Transcript();
    public JsonObject? SelectedBody { get; set; }
    public JsonArray Inbox { get; } = new();
    public JsonArray Permissions { get; } = new();
    public JsonArray Forms { get; } = new();
    public JsonObject Background { get; set; } = NativeWire.Json("""{"sessionID":"ses_fixture","jobs":[],"subagents":[]}""");
    public System.Net.HttpStatusCode EventStatus { get; set; } = HttpStatusCode.OK;
    public HttpStatusCode? MediaStatus { get; set; }
    public Stream? MediaStream { get; set; }
    public ConcurrentQueue<(string Method, string Path, JsonObject? Body, string Query, string? Directory)> Requests { get; } = new();
    public Func<string, JsonObject?, Task<JsonNode?>>? Override { get; set; }
    public NativeSessionFixture() => Events.Send(NativeWire.Event("server.connected", new(), directory: null));
    public OpenCodeRuntimeSession Session(OpenCodeRuntimeConfiguration? configuration = null, string? storageRoot = null, OpenCodePersistenceOptions? persistence = null) => new(configuration ?? new()
    {
        WorkspacePath = NativeWire.Directory, ServerEndpoint = new("http://127.0.0.1:1234"),
        ExistingSessionId = NativeWire.Session, RestoreLatestAutosaveOnStart = false,
    }, null, storageRoot, persistence, httpClientFactory: endpoint => new(this, false) { BaseAddress = endpoint });

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;
        var body = request.Content is null ? null : NativeWire.Json(await request.Content.ReadAsStringAsync(cancellationToken));
        var directoryHeader = request.Headers.TryGetValues("x-opencode-directory", out var values) ? Uri.UnescapeDataString(values.Single()) : null;
        Requests.Enqueue((request.Method.Method, path, body, request.RequestUri.Query, directoryHeader));
        if (MediaStatus is { } mediaStatus && path.StartsWith("/api/experimental/media/", StringComparison.Ordinal))
            return new(mediaStatus) { RequestMessage = request, Content = MediaStream is { } media
                ? new StreamContent(media) : new ByteArrayContent([1, 2, 3]) };
        if (path == "/api/event") return new(EventStatus)
        {
            RequestMessage = request, Content = new StreamContent(Events) { Headers = { ContentType = new("text/event-stream") } },
        };
        var result = Override is null ? null : await Override(path, body);
        if (result is null)
        {
            var query = System.Web.HttpUtility.ParseQueryString(request.RequestUri.Query);
            var directory = query["location[directory]"] ?? directoryHeader ?? NativeWire.Directory;
            var location = new JsonObject { ["directory"] = directory };
            result = path switch
            {
                "/api/info" => NativeWire.Json("""{"version":"2.5.1-avalonia.dev"}"""),
                "/api/location" => new JsonObject { ["directory"] = directory, ["project"] = new JsonObject { ["id"] = "global", ["directory"] = directory, ["canonical"] = directory } },
                "/api/provider" => new JsonObject { ["location"] = location, ["data"] = new JsonArray(NativeWire.Json("""{"id":"fixture","name":"Fixture","activation":"auto","package":"@opencode/ai/providers/openai-compatible","settings":{"apiKey":"PRIVATE_FIXTURE"}}""")) },
                "/api/model" => new JsonObject { ["location"] = location, ["data"] = new JsonArray(NativeWire.Json("""{"providerID":"fixture","id":"model","modelID":"model","name":"Model","enabled":true,"variants":[],"capabilities":{"tools":true,"input":["text"],"output":["text"]},"time":{"released":0},"cost":[],"status":"active","limit":{"context":64000,"output":4096}}""")) },
                "/api/model/default" => new JsonObject { ["location"] = location, ["data"] = NativeWire.Json("""{"providerID":"fixture","id":"model","modelID":"model","name":"Model","enabled":true,"variants":[],"capabilities":{"tools":true,"input":["text"],"output":["text"]},"time":{"released":0},"cost":[],"status":"active","limit":{"context":64000,"output":4096}}""") },
                "/api/agent" => new JsonObject { ["location"] = location, ["data"] = new JsonArray(NativeWire.Json("""{"id":"build","name":"build","mode":"primary","description":"Fixture","hidden":false,"permissions":[],"request":{"settings":{},"headers":{},"body":{}}}""")) },
                "/api/command" => new JsonObject { ["location"] = location, ["data"] = new JsonArray() },
                "/api/skill" => new JsonObject { ["location"] = location, ["data"] = new JsonArray() },
                "/api/fs/find" => new JsonObject { ["location"] = location, ["data"] = new JsonArray() },
                "/api/session/active" => new JsonObject { ["data"] = new JsonObject() },
                "/api/session/ses_fixture" when request.Method == HttpMethod.Get => new JsonObject { ["data"] = Transcript["session"]!.DeepClone() },
                "/api/session/ses_fixture/permission" => new JsonObject { ["data"] = Permissions.DeepClone() },
                "/api/session/ses_fixture/form" => new JsonObject { ["data"] = Forms.DeepClone() },
                "/api/experimental/session/ses_fixture/transcript" => new JsonObject { ["data"] = Transcript.DeepClone() },
                "/api/experimental/session/ses_fixture/background" => new JsonObject { ["data"] = Background.DeepClone() },
                "/api/session/ses_fixture/inbox" => new JsonObject { ["data"] = Inbox.DeepClone() },
                "/api/session/ses_fixture/interrupt" => NativeWire.Json("""{"interrupted":true}"""),
                _ when path.StartsWith("/api/experimental/session/ses_fixture/transcript/", StringComparison.Ordinal) => new JsonObject { ["data"] = SelectedBody!.DeepClone() },
                _ when request.Method == HttpMethod.Delete || path.EndsWith("/model") || path.EndsWith("/agent") || path.EndsWith("/reply")
                    || request.Method == HttpMethod.Patch && (path == "/api/session/ses_fixture" || path.StartsWith("/api/session/ses_fixture/inbox/"))
                    || request.Method == HttpMethod.Post && (path.EndsWith("/command") || path.EndsWith("/shell")) => null,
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
