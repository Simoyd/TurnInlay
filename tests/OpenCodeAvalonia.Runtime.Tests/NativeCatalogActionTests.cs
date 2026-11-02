using System.Text.Json;
using System.Text.Json.Nodes;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class NativeCatalogActionTests
{
    private static JsonObject Located(JsonNode? data) => new() { ["location"] = new JsonObject { ["directory"] = NativeWire.Directory }, ["data"] = data };
    private static JsonObject Model(string id = "variant-model", bool enabled = true) => NativeWire.Json($$$"""{"providerID":"fixture","id":"{{{id}}}","modelID":"{{{id}}}","name":"Variant model","enabled":{{{enabled.ToString().ToLowerInvariant()}}},"variants":[{"id":"deep","settings":{"private":"PRIVATE_MODEL"},"headers":{"secret":"PRIVATE_HEADER"},"body":{"private":"PRIVATE_BODY"}}],"capabilities":{"tools":true,"input":["text"],"output":["text","reasoning"]},"time":{"released":0},"cost":[],"status":"active","limit":{"context":0,"output":0}}""");

    [Fact]
    public async Task CatalogVariantsEnabledDefaultAndUnknownLimitsKeepOnlyDisplayFacts()
    {
        using var fixture = new NativeSessionFixture();
        var missing = Model("unknown-limits"); missing.Remove("limit");
        fixture.Override = (path, _) => Task.FromResult<JsonNode?>(path switch
        {
            "/api/model" => Located(new JsonArray(Model(), Model("disabled", false), missing.DeepClone())),
            "/api/model/default" => Located(Model()),
            _ => null,
        });
        await using var session = fixture.Session();
        await session.InitializeAsync();
        Assert.Equal(2, session.Capabilities.AvailableModels.Count);
        Assert.Equal("variant-model", session.Capabilities.CurrentModel?.ModelId);
        Assert.Null(session.Capabilities.AvailableModels.Single(m => m.ModelId == "unknown-limits").ContextWindowTokens);
        Assert.Equal(new[] { "deep" }, session.Capabilities.AvailableVariants);
        await session.SetVariantAsync("deep");
        Assert.Equal("deep", Assert.Single(fixture.Requests, r => r.Method == "POST" && r.Path.EndsWith("/model")).Body!["model"]!["variant"]!.GetValue<string>());
        await Assert.ThrowsAsync<ArgumentException>(() => session.SetVariantAsync("not-present"));
        await Assert.ThrowsAsync<ArgumentException>(() => session.SetModelAsync(new("fixture", "disabled")));
        var visible = JsonSerializer.Serialize(session.Capabilities) + JsonSerializer.Serialize(session.RuntimeBootstrapFacts);
        Assert.DoesNotContain("PRIVATE_", visible);
    }

    [Theory]
    [InlineData("duplicate-model")]
    [InlineData("missing-id")]
    [InlineData("not-array")]
    [InlineData("duplicate-variant")]
    public async Task MalformedCatalogFailsBeforePublishingCapabilities(string invalid)
    {
        using var fixture = new NativeSessionFixture();
        var model = Model();
        if (invalid == "missing-id") model.Remove("id");
        if (invalid == "duplicate-variant") ((JsonArray)model["variants"]!).Add(model["variants"]![0]!.DeepClone());
        fixture.Override = (path, _) => Task.FromResult<JsonNode?>(path == "/api/model"
            ? Located(invalid == "not-array" ? new JsonObject() : invalid == "duplicate-model" ? new JsonArray(model, model.DeepClone()) : new JsonArray(model)) : null);
        await using var session = fixture.Session();
        await Assert.ThrowsAsync<InvalidDataException>(() => session.InitializeAsync());
        Assert.Empty(session.Capabilities.AvailableModels);
        Assert.True(fixture.Events.IsDisposed);
    }

    [Fact]
    public async Task CatalogUsesOpaqueCursorWithoutReapplyingFiltersAndHonorsLimit()
    {
        using var fixture = new NativeSessionFixture();
        var page = 0;
        fixture.Override = (path, _) =>
        {
            if (path != "/api/session") return Task.FromResult<JsonNode?>(null);
            page++;
            var item = NativeWire.Info(); item["id"] = "ses_page" + page;
            return Task.FromResult<JsonNode?>(new JsonObject { ["data"] = new JsonArray(item), ["cursor"] = new JsonObject { ["next"] = "opaque /?&=" + page } });
        };
        await using var session = fixture.Session();
        await session.InitializeAsync();
        var items = await session.ListSessionsAsync(new() { SearchText = "words & more", Limit = 2 });
        Assert.Equal(new[] { "ses_page1", "ses_page2" }, items.Select(i => i.Reference.SessionId));
        var calls = fixture.Requests.Where(r => r.Path == "/api/session").ToArray();
        Assert.Equal(2, calls.Length);
        Assert.Contains("search=words%20%26%20more", calls[0].Query);
        Assert.Contains("directory=%2Fnative-fixture", calls[0].Query);
        Assert.Equal("?cursor=opaque%20%2F%3F%26%3D1", calls[1].Query);
    }

    [Fact]
    public async Task CommandsShellFilesAttachmentsAndAgentMentionsUseNativePayloads()
    {
        using var fixture = new NativeSessionFixture();
        fixture.Override = (path, body) => Task.FromResult<JsonNode?>(path switch
        {
            "/api/command" => Located(new JsonArray(NativeWire.Json("""{"name":"fixture-command","description":"fixture command"}"""))),
            "/api/fs/find" => Located(new JsonArray(NativeWire.Json("""{"path":"src/test.cs","type":"file"}"""))),
            "/api/session/ses_fixture/prompt" => new JsonObject { ["data"] = new JsonObject { ["id"] = body!["id"]!.DeepClone(), ["sessionID"] = NativeWire.Session,
                ["type"] = "user", ["delivery"] = body["delivery"]!.DeepClone(), ["payload"] = new JsonObject { ["text"] = body["text"]!.DeepClone() }, ["time"] = new JsonObject { ["created"] = 1 } } },
            _ => null,
        });
        await using var session = fixture.Session();
        await session.InitializeAsync();
        await session.ExecuteCommandAsync(new("fixture-command", "args"));
        await session.ExecuteShellCommandAsync(new("printf fixture"));
        Assert.Equal("args", Assert.Single(fixture.Requests, r => r.Method == "POST" && r.Path.EndsWith("/command")).Body!["text"]!.GetValue<string>());
        Assert.Equal("printf fixture", Assert.Single(fixture.Requests, r => r.Path.EndsWith("/shell")).Body!["command"]!.GetValue<string>());
        var files = await session.SearchFilesAsync("test &", false, 7);
        Assert.Equal("src/test.cs", Assert.Single(files).Path);
        Assert.Contains("query=test%20%26&limit=7&type=file", Assert.Single(fixture.Requests, r => r.Path == "/api/fs/find").Query);
        await session.SubmitAsync(new OpenCodePromptSubmission("@build fixture", []) { Parts = [
            new OpenCodePromptTextPart("@build fixture"), new OpenCodePromptFilePart("data:text/plain;base64,Zml4dHVyZQ==", "text/plain", "fixture.txt"),
            new OpenCodePromptAgentMentionPart("build", "@build", 0, 6)] });
        var prompt = Assert.Single(fixture.Requests, r => r.Path.EndsWith("/prompt")).Body!;
        Assert.True(JsonNode.DeepEquals(NativeWire.Json("""{"uri":"data:text/plain;base64,Zml4dHVyZQ==","name":"fixture.txt"}"""), prompt["files"]![0]));
        Assert.True(JsonNode.DeepEquals(NativeWire.Json("""{"name":"build","mention":{"start":0,"end":6,"text":"@build"}}"""), prompt["agents"]![0]));
    }
}
