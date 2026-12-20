using System.Text.Json;
using System.Text.Json.Nodes;

namespace TurnInlay.Runtime.Tests;

public sealed class NativeCatalogActionTests
{
    private static JsonObject Located(JsonNode? data) => new() { ["location"] = new JsonObject { ["directory"] = NativeWire.Directory }, ["data"] = data };
    private static JsonObject Model(string id = "variant-model", bool enabled = true) => NativeWire.Json($$$"""{"providerID":"fixture","id":"{{{id}}}","modelID":"{{{id}}}","name":"Variant model","enabled":{{{enabled.ToString().ToLowerInvariant()}}},"variants":[{"id":"deep","settings":{"private":"PRIVATE_MODEL"},"headers":{"secret":"PRIVATE_HEADER"},"body":{"private":"PRIVATE_BODY"}}],"capabilities":{"tools":true,"input":["text"],"output":["text","reasoning"]},"time":{"released":0},"cost":[],"status":"active","limit":{"context":0,"output":0}}""");

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task DuplicateSkillNamesKeepExactIdsUnicodeRangesAndCapturedFilesOnPromptAndCommand(bool command, bool active)
    {
        using var fixture = new NativeSessionFixture();
        fixture.Override = (path, body) => Task.FromResult<JsonNode?>(path switch
        {
            "/api/skill" => Located(new JsonArray(NativeWire.Json("""{"id":"one","name":"same"}"""), NativeWire.Json("""{"id":"two","name":"same"}"""))),
            "/api/command" => Located(new JsonArray(NativeWire.Json("""{"name":"review","description":"Fixture"}"""))),
            "/api/session/ses_fixture/prompt" => new JsonObject { ["data"] = new JsonObject { ["id"] = body!["id"]!.DeepClone(), ["sessionID"] = NativeWire.Session,
                ["type"] = "user", ["delivery"] = body["delivery"]!.DeepClone(), ["payload"] = new JsonObject { ["text"] = body["text"]!.DeepClone() }, ["time"] = new JsonObject { ["created"] = 1 } } },
            _ => null,
        });
        await using var session = fixture.Session();
        await session.InitializeAsync();
        Assert.Equal(new[] { "one", "two" }, session.Capabilities.AvailableSkills.Select(skill => skill.Id));
        var draft = new TurnInlayEditablePrompt("😀 @same @same", [
            new TurnInlayPromptSkillPart("one", new("@same", 3, 8)), new TurnInlayPromptSkillPart("two", new("@same", 9, 14)),
            new TurnInlayPromptAgentMentionPart("build"),
            new TurnInlayPromptFilePart("data:text/plain;base64,Y2FwdHVyZWQ=", "text/plain", "capture.txt")
            { SourceUri = "file:///fixture/original.txt", Description = "Captured fixture", Mention = new("😀", 0, 2) },
        ]);
        if (active)
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await NativeArtifactTests.UntilAsync(session, () => session.CanSubmitActiveRunPrompt, () =>
            { fixture.Events.Send(NativeWire.Event("session.execution.started", NativeWire.Data(), directory: null)); return Task.CompletedTask; }, deadline.Token);
            await session.SubmitActiveRunPromptAsync(new(draft.Text, []) { Parts = draft.Parts }, deadline.Token);
        }
        else if (command) await session.ExecuteCommandAsync(new("review", draft.Text) { Parts = draft.Parts });
        else await session.SubmitAsync(new TurnInlayPromptSubmission(draft.Text, []) { Parts = draft.Parts });
        var sent = Assert.Single(fixture.Requests, request => request.Method == "POST" && request.Path.EndsWith(command ? "/command" : "/prompt")).Body!;
        Assert.Equal(draft.Text, sent["text"]!.GetValue<string>());
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""[{"id":"one","mention":{"text":"@same","start":3,"end":8}},{"id":"two","mention":{"text":"@same","start":9,"end":14}}]"""), sent["skills"]));
        Assert.Equal("build", sent["agents"]![0]!["name"]!.GetValue<string>());
        Assert.Equal("data:text/plain;base64,Y2FwdHVyZWQ=", sent["files"]![0]!["uri"]!.GetValue<string>());
        Assert.Equal("file:///fixture/original.txt", sent["files"]![0]!["source"]!["uri"]!.GetValue<string>());
        Assert.Equal(2, sent["files"]![0]!["mention"]!["end"]!.GetValue<int>());
    }

    [Fact]
    public async Task RemoteAdmissionKeepsCapturedBytesButNeverMislabelsHostLocalProvenance()
    {
        using var fixture = new NativeSessionFixture();
        fixture.Override = (path, body) => Task.FromResult<JsonNode?>(path.EndsWith("/prompt") ? new JsonObject
        { ["data"] = new JsonObject { ["id"] = body!["id"]!.DeepClone(), ["sessionID"] = NativeWire.Session, ["type"] = "user", ["delivery"] = "steer", ["payload"] = new JsonObject { ["text"] = "" }, ["time"] = new JsonObject { ["created"] = 1 } } } : null);
        await using var session = fixture.Session(); await session.InitializeAsync();
        var file = new TurnInlayPromptFilePart("data:text/plain;base64,Y2FwdHVyZWQ=", "text/plain", "same.txt")
        { SourceUri = "file:///host/original.txt", IsHostLocal = true };
        await session.SubmitAsync(new TurnInlayPromptSubmission("", []) { Parts = [file] });
        var sent = Assert.Single(fixture.Requests, request => request.Path.EndsWith("/prompt")).Body!["files"]![0]!;
        Assert.Equal(file.Url, sent["uri"]!.GetValue<string>());
        Assert.Null(sent["source"]);
        await Assert.ThrowsAsync<NotSupportedException>(() => session.SubmitAsync(new TurnInlayPromptSubmission("", [])
        { Parts = [file with { Url = "file:///host/directory", MimeType = "application/x-directory" }] }));
        Assert.Single(fixture.Requests, request => request.Path.EndsWith("/prompt"));
    }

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
    [InlineData(NativeWire.Directory)]
    [InlineData(null)]
    public async Task ColdEmptyCatalogRefreshesFromNativeUpdatesWithoutReinitializingSession(string? directory)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        var loaded = false;
        fixture.Override = (path, _) => Task.FromResult<JsonNode?>(path switch
        {
            "/api/model" => Located(loaded ? new JsonArray(Model()) : new JsonArray()),
            "/api/model/default" => Located(loaded ? Model() : null),
            _ => null,
        });
        await using var session = fixture.Session();
        await session.InitializeAsync(deadline.Token);
        Assert.Equal(TurnInlaySessionState.Ready, session.State);
        Assert.Empty(session.Capabilities.AvailableModels);
        loaded = true;
        await NativeArtifactTests.UntilAsync(session, () => session.Capabilities.AvailableModels.Any(model => model.ModelId == "variant-model"), () =>
        {
            fixture.Events.Send(NativeWire.Event("model.updated", new(), directory: directory));
            return Task.CompletedTask;
        }, deadline.Token);
        Assert.Equal(NativeWire.Session, session.SessionId);
        Assert.Equal(TurnInlaySessionState.Ready, session.State);
        Assert.Single(fixture.Requests.Where(request => request.Path.EndsWith("/transcript")));
        Assert.All(fixture.Requests.Where(request => request.Path == "/api/model"),
            request => Assert.Contains("location[directory]=%2Fnative-fixture", request.Query));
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
        await session.SubmitAsync(new TurnInlayPromptSubmission("@build fixture", []) { Parts = [
            new TurnInlayPromptTextPart("@build fixture"), new TurnInlayPromptFilePart("data:text/plain;base64,Zml4dHVyZQ==", "text/plain", "fixture.txt"),
            new TurnInlayPromptAgentMentionPart("build", new("@build", 0, 6))] });
        var prompt = Assert.Single(fixture.Requests, r => r.Path.EndsWith("/prompt")).Body!;
        Assert.True(JsonNode.DeepEquals(NativeWire.Json("""{"uri":"data:text/plain;base64,Zml4dHVyZQ==","name":"fixture.txt"}"""), prompt["files"]![0]));
        Assert.True(JsonNode.DeepEquals(NativeWire.Json("""{"name":"build","mention":{"start":0,"end":6,"text":"@build"}}"""), prompt["agents"]![0]));
    }
}
