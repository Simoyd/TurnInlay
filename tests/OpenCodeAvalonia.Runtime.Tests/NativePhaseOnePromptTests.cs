using System.Text.Json.Nodes;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class NativePhaseOnePromptTests
{
    [Theory]
    [InlineData(OpenCodeRuntimeActionKind.Undo)]
    [InlineData(OpenCodeRuntimeActionKind.Fork)]
    public async Task PublicSelectedActionRestoresTypedPromptFromExactRetainedSource(OpenCodeRuntimeActionKind action)
    {
        using var fixture = new NativeSessionFixture();
        var region = NativeHistoryTests.Region();
        fixture.Transcript = NativeWire.Transcript(30, NativeWire.Entry(10, NativeHistoryTests.Summary("msg_compact")));
        fixture.Transcript["regions"]!.AsArray().Add(region.DeepClone());
        var user = NativeWire.Json("""
            {"id":"msg_old","type":"user","text":"😀 @same @same","time":{"created":1},
             "files":[{"mime":"text/plain","name":"source.txt","data":"Y2FwdHVyZWQ=","source":{"type":"uri","uri":"file:///fixture/source.txt?start=2&end=4"}},
                      {"mime":"text/plain","name":"inline.txt","data":"aW5saW5l"}],
             "agents":[{"name":"agent-id","mention":{"text":"@same","start":3,"end":8}}],
             "skills":[{"id":"skill-id","mention":{"text":"@same","start":9,"end":14}}]}
            """);
        fixture.SelectedBody = NativeHistoryTests.Body(region, NativeWire.Entry(1, user), NativeWire.Entry(10, NativeHistoryTests.Summary("msg_compact")));
        fixture.Override = (path, _) =>
        {
            if (path.EndsWith("/wait") || path.EndsWith("/revert/stage")) return Task.FromResult<JsonNode?>(new JsonObject());
            if (!path.EndsWith("/fork")) return Task.FromResult<JsonNode?>(null);
            var fork = NativeWire.Info(); fork["id"] = "ses_fork";
            fork["fork"] = new JsonObject { ["sessionID"] = NativeWire.Session, ["messageID"] = "msg_old" };
            return Task.FromResult<JsonNode?>(new JsonObject { ["data"] = fork });
        };
        await using var session = fixture.Session();
        await session.InitializeAsync();
        session.AttachTranscriptPresentation(this);
        await session.SelectCompactionRegionAsync(Assert.Single(session.TranscriptBaseline.Regions));
        var result = await session.ExecuteRuntimeActionAsync(new OpenCodeRuntimeActionInvocation(action)
        { SourceSessionId = NativeWire.Session, SourceMessageId = "msg_old" });
        var prompt = Assert.IsType<OpenCodeEditablePrompt>(result.RestoredPrompt);
        Assert.Equal("😀 @same @same", prompt.Text);
        Assert.Equal("file:///fixture/source.txt?start=2&end=4", Assert.IsType<OpenCodePromptFilePart>(prompt.Parts[0]).Url);
        Assert.Equal("data:text/plain;base64,aW5saW5l", Assert.IsType<OpenCodePromptFilePart>(prompt.Parts[1]).Url);
        Assert.Equal(new OpenCodePromptAgentMentionPart("agent-id", new("@same", 3, 8)), prompt.Parts[2]);
        Assert.Equal(new OpenCodePromptSkillPart("skill-id", new("@same", 9, 14)), prompt.Parts[3]);
        if (action == OpenCodeRuntimeActionKind.Fork)
        {
            Assert.Equal("ses_fork", result.SessionReference?.SessionId);
            Assert.Equal("msg_old", Assert.Single(fixture.Requests, request => request.Path.EndsWith("/fork")).Body!["before"]!.GetValue<string>());
        }
        else
        {
            Assert.Equal(new[] { "/api/session/ses_fixture/interrupt", "/api/experimental/session/ses_fixture/wait", "/api/session/ses_fixture/revert/stage" },
                fixture.Requests.Where(request => request.Method == "POST").Select(request => request.Path));
            Assert.Equal("msg_old", Assert.Single(fixture.Requests, request => request.Path.EndsWith("/revert/stage")).Body!["messageID"]!.GetValue<string>());
        }
        await session.SelectCompactionRegionAsync(null);
        var requests = fixture.Requests.Count;
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.ExecuteRuntimeActionAsync(new OpenCodeRuntimeActionInvocation(action)
        { SourceSessionId = NativeWire.Session, SourceMessageId = "msg_old" }));
        Assert.Equal(requests, fixture.Requests.Count);
    }
}
