using System.Text.Json.Nodes;

namespace TurnInlay.Runtime.Tests;

public sealed class NativePhaseOnePromptTests
{
    [Fact]
    public async Task SelectedUndoRetirementDuringNativeWaitPreventsStaging()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        var region = NativeHistoryTests.Region();
        fixture.Transcript = NativeWire.Transcript(30, NativeWire.Entry(10, NativeHistoryTests.Summary("msg_compact")));
        fixture.Transcript["regions"]!.AsArray().Add(region.DeepClone());
        fixture.SelectedBody = NativeHistoryTests.Body(region,
            NativeWire.Entry(1, NativeWire.Json("""{"id":"msg_old","type":"user","text":"retained","time":{"created":1}}""")),
            NativeWire.Entry(10, NativeHistoryTests.Summary("msg_compact")));
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Override = async (path, _) =>
        {
            if (!path.EndsWith("/wait")) return null;
            entered.SetResult(); await release.Task.WaitAsync(deadline.Token); return new JsonObject();
        };
        await using var session = fixture.Session(); await session.InitializeAsync(deadline.Token);
        session.AttachTranscriptPresentation(this);
        await session.SelectCompactionRegionAsync(Assert.Single(session.TranscriptBaseline.Regions), deadline.Token);
        var action = session.ExecuteRuntimeActionAsync(new TurnInlayRuntimeActionInvocation(TurnInlayRuntimeActionKind.Undo)
        { SourceSessionId = NativeWire.Session, SourceMessageId = "msg_old" }, deadline.Token);
        await entered.Task.WaitAsync(deadline.Token);
        await session.SelectCompactionRegionAsync(null, deadline.Token);
        release.SetResult();
        await Assert.ThrowsAsync<InvalidOperationException>(() => action);
        Assert.DoesNotContain(fixture.Requests, request => request.Path.EndsWith("/revert/stage"));
    }

    [Theory]
    [InlineData(TurnInlayRuntimeActionKind.Undo, 404, true)]
    [InlineData(TurnInlayRuntimeActionKind.Fork, 404, false)]
    [InlineData(TurnInlayRuntimeActionKind.Undo, 500, false)]
    [InlineData(TurnInlayRuntimeActionKind.Fork, 500, false)]
    public async Task MissingStoredMediaMayBeOmittedOnlyForUndoNotOtherReadErrors(TurnInlayRuntimeActionKind action, int status, bool omit)
    {
        using var fixture = new NativeSessionFixture { MediaStatus = (System.Net.HttpStatusCode)status };
        var source = NativeWire.Json("""{"id":"msg_media","type":"user","text":"restored","time":{"created":1},"files":[]} """);
        source["files"]!.AsArray().Add(new JsonObject { ["mime"] = "image/png", ["name"] = "retained.png", ["uri"] = "media:" + new string('a', 64) });
        fixture.Transcript = NativeWire.Transcript(10, NativeWire.Entry(1, source));
        fixture.Override = (path, _) => Task.FromResult<JsonNode?>(path.EndsWith("/wait") || path.EndsWith("/revert/stage") ? new JsonObject() : null);
        await using var session = fixture.Session(); await session.InitializeAsync();
        var invocation = new TurnInlayRuntimeActionInvocation(action) { SourceMessageId = "msg_media", SourceSessionId = NativeWire.Session };
        if (omit)
        {
            var result = await session.ExecuteRuntimeActionAsync(invocation);
            Assert.NotNull(result.Warning);
            Assert.Equal("restored", result.RestoredPrompt!.Text);
            Assert.Empty(result.RestoredPrompt.Parts);
            Assert.Contains(fixture.Requests, request => request.Path.EndsWith("/revert/stage"));
        }
        else
        {
            var error = await Assert.ThrowsAsync<HttpRequestException>(() => session.ExecuteRuntimeActionAsync(invocation));
            Assert.Equal((System.Net.HttpStatusCode)status, error.StatusCode);
            Assert.DoesNotContain(fixture.Requests, request => request.Method == "POST");
        }
    }

    [Theory]
    [InlineData("pending")]
    [InlineData("foreign")]
    [InlineData("stale")]
    [InlineData("retired")]
    public async Task SelectedActionRejectsUnavailableIdentityBeforeNativeMutation(string reason)
    {
        using var fixture = new NativeSessionFixture();
        var region = NativeHistoryTests.Region();
        fixture.Transcript = NativeWire.Transcript(30, NativeWire.Entry(10, NativeHistoryTests.Summary("msg_compact")));
        fixture.Transcript["regions"]!.AsArray().Add(region.DeepClone());
        var source = NativeWire.Json("""{"id":"msg_old","type":"user","text":"retained","time":{"created":1}}""");
        fixture.SelectedBody = NativeHistoryTests.Body(region, NativeWire.Entry(1, source), NativeWire.Entry(10, NativeHistoryTests.Summary("msg_compact")));
        if (reason == "pending") fixture.Inbox.Add(NativeWire.Json("""{"id":"msg_pending","sessionID":"ses_fixture","type":"user","delivery":"queue","payload":{"text":"pending"},"time":{"created":1}}"""));
        await using var session = fixture.Session(); await session.InitializeAsync();
        var owner = new object(); session.AttachTranscriptPresentation(owner);
        await session.SelectCompactionRegionAsync(Assert.Single(session.TranscriptBaseline.Regions));
        if (reason == "stale") await session.SelectCompactionRegionAsync(null);
        if (reason == "retired") { session.DetachTranscriptPresentation(owner); await session.DrainPresentationAsync(); }
        var count = fixture.Requests.Count;
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.ExecuteRuntimeActionAsync(new TurnInlayRuntimeActionInvocation(TurnInlayRuntimeActionKind.Fork)
        { SourceSessionId = reason == "foreign" ? "ses_foreign" : NativeWire.Session, SourceMessageId = reason == "pending" ? "msg_pending" : "msg_old" }));
        Assert.Equal(count, fixture.Requests.Count);
    }

    [Theory]
    [InlineData(TurnInlayRuntimeActionKind.Undo)]
    [InlineData(TurnInlayRuntimeActionKind.Fork)]
    public async Task PublicSelectedActionRestoresTypedPromptFromExactRetainedSource(TurnInlayRuntimeActionKind action)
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
        var result = await session.ExecuteRuntimeActionAsync(new TurnInlayRuntimeActionInvocation(action)
        { SourceSessionId = NativeWire.Session, SourceMessageId = "msg_old" });
        var prompt = Assert.IsType<TurnInlayEditablePrompt>(result.RestoredPrompt);
        Assert.Equal("😀 @same @same", prompt.Text);
        Assert.Equal("file:///fixture/source.txt?start=2&end=4", Assert.IsType<TurnInlayPromptFilePart>(prompt.Parts[0]).Url);
        Assert.Equal("data:text/plain;base64,aW5saW5l", Assert.IsType<TurnInlayPromptFilePart>(prompt.Parts[1]).Url);
        Assert.Equal(new TurnInlayPromptAgentMentionPart("agent-id", new("@same", 3, 8)), prompt.Parts[2]);
        Assert.Equal(new TurnInlayPromptSkillPart("skill-id", new("@same", 9, 14)), prompt.Parts[3]);
        if (action == TurnInlayRuntimeActionKind.Fork)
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
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.ExecuteRuntimeActionAsync(new TurnInlayRuntimeActionInvocation(action)
        { SourceSessionId = NativeWire.Session, SourceMessageId = "msg_old" }));
        Assert.Equal(requests, fixture.Requests.Count);
    }
}
