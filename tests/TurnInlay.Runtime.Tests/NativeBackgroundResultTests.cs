using System.Text.Json.Nodes;

namespace TurnInlay.Runtime.Tests;

public sealed class NativeBackgroundResultTests
{
    private static JsonObject Notice(string source = "subagent")
    {
        var notice = NativeWire.Json("""
        {"id":"msg_prompt_completion","type":"synthetic","description":"Fixture result","text":"  complete\nunchanged 😀 body  ","time":{"created":1000},
         "metadata":{"source":"subagent","state":"completed","childID":"ses_child","agent":"General","experimental":{"subagent":{
           "parentSessionID":"ses_fixture","parentMessageID":"msg_parent","toolCallID":"call_parent","childSessionID":"ses_child","promptID":"msg_prompt",
            "agent":"general","description":"Fixture","resumed":false,"background":true}}}}
        """);
        notice["metadata"]!["source"] = source;
        return notice;
    }

    [Theory]
    [InlineData("shell", TurnInlayBackgroundActivityKind.Shell)]
    [InlineData("subagent", TurnInlayBackgroundActivityKind.Subagent)]
    [InlineData("experimental_image_generate", TurnInlayBackgroundActivityKind.Image)]
    [InlineData("generate_image", TurnInlayBackgroundActivityKind.Image)]
    [InlineData("generate_video", TurnInlayBackgroundActivityKind.Video)]
    [InlineData("codemode", TurnInlayBackgroundActivityKind.CodeMode)]
    public void NativeNoticeIsPendingUntilDeliveryAndRetainsExactBodyOnReload(string source, TurnInlayBackgroundActivityKind kind)
    {
        var state = new TurnInlayNativeSessionState();
        state.LoadTranscript(NativeWire.Transcript());
        var notice = Notice(source);
        var payload = notice.DeepClone().AsObject(); payload.Remove("id"); payload.Remove("type"); payload.Remove("time");
        var data = NativeWire.Data(); data["inboxID"] = notice["id"]!.DeepClone();
        data["item"] = new JsonObject { ["type"] = "synthetic", ["delivery"] = "steer", ["payload"] = payload };
        state.Apply(NativeWire.Event("session.inbox.enqueued", data, 1));
        var pending = Assert.Single(state.ProjectMessages());
        Assert.NotNull(pending.Metadata.PendingInput);
        Assert.Equal(kind, pending.Metadata.BackgroundResult?.Kind);
        Assert.Equal(notice["text"]!.ToString(), Assert.Single(pending.Parts.OfType<TurnInlayTextMessagePart>()).Text);
        data.Remove("item");
        state.Apply(NativeWire.Event("session.inbox.delivered", data, 2));
        state.Apply(NativeWire.Event("session.inbox.delivered", data, 2));
        Assert.Null(Assert.Single(state.ProjectMessages()).Metadata.PendingInput);
        state.LoadTranscript(NativeWire.Transcript(2, NativeWire.Entry(2, notice)));
        var reloaded = Assert.Single(state.ProjectMessages());
        Assert.Equal(pending.Metadata.BackgroundResult, reloaded.Metadata.BackgroundResult);
        Assert.Null(reloaded.Metadata.PendingInput);
        Assert.Equal(notice["text"]!.ToString(), Assert.Single(reloaded.Parts.OfType<TurnInlayTextMessagePart>()).Text);
    }

    [Theory]
    [InlineData("parentSessionID")]
    [InlineData("childSessionID")]
    [InlineData("agent")]
    [InlineData("promptID")]
    [InlineData("background")]
    [InlineData("resumed")]
    [InlineData("parentMessageID")]
    [InlineData("toolCallID")]
    public void MalformedNoticeCannotAuthorizeChildNavigation(string field)
    {
        var notice = Notice();
        notice["metadata"]!["experimental"]!["subagent"]![field] = null;
        var message = TurnInlayNativeSessionState.NormalizeMessage(notice, NativeWire.Session);
        Assert.NotNull(message.Metadata.BackgroundResult);
        Assert.Null(message.Metadata.BackgroundResult.ChildSession);
        Assert.Equal(notice["text"]!.ToString(), Assert.Single(message.Parts.OfType<TurnInlayTextMessagePart>()).Text);
    }

    [Fact]
    public void ProducerDisplayNameDoesNotReplaceExactOriginAgentId()
    {
        var message = TurnInlayNativeSessionState.NormalizeMessage(Notice(), NativeWire.Session);
        var child = Assert.IsType<TurnInlaySessionReference>(message.Metadata.BackgroundResult?.ChildSession);
        Assert.Equal("general", child.Agent);
        Assert.Equal("ses_fixture", child.ParentSessionId);
        Assert.Equal("ses_child", child.SessionId);
        Assert.Equal("msg_parent", child.SourceMessageId);
        Assert.Equal("call_parent", child.SourceToolCallId);
        Assert.Equal("msg_prompt", typeof(TurnInlayTaskOrigin).GetProperty("ChildTurnMessageId", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(child.TaskOrigin));
    }

    [Theory]
    [InlineData("parent")]
    [InlineData("child")]
    [InlineData("prompt")]
    [InlineData("completion")]
    public void ConflictingNoticeIdentityCannotAuthorizeChildNavigation(string defect)
    {
        var notice = Notice();
        var origin = notice["metadata"]!["experimental"]!["subagent"]!;
        if (defect == "parent") origin["parentSessionID"] = "ses_other";
        if (defect == "child") notice["metadata"]!["childID"] = "ses_other";
        if (defect == "prompt") origin["promptID"] = "msg_other";
        if (defect == "completion") notice["id"] = "msg_other_completion";
        Assert.Null(TurnInlayNativeSessionState.NormalizeMessage(notice, NativeWire.Session).Metadata.BackgroundResult?.ChildSession);
    }

    [Fact]
    public async Task ArchivedResultRetainsTypedMetadataAndUnmodifiedBody()
    {
        using var wire = new NativeSessionFixture();
        var notice = Notice();
        var region = NativeWire.Json("""{"id":"msg_compact","seq":10,"created":10,"startID":"msg_prompt_completion","startCreated":1,"count":2,"summaryPreview":"summary"}""");
        wire.Transcript = NativeWire.Transcript(10, NativeWire.Entry(10, NativeHistoryTests.Summary("msg_compact")));
        wire.Transcript["regions"]!.AsArray().Add(region.DeepClone());
        wire.SelectedBody = new() { ["through"] = 10, ["region"] = region,
            ["entries"] = new JsonArray(NativeWire.Entry(1, notice), NativeWire.Entry(10, NativeHistoryTests.Summary("msg_compact"))) };
        await using var session = wire.Session();
        await session.InitializeAsync();
        session.AttachTranscriptPresentation(new object());
        await session.SelectCompactionRegionAsync(Assert.Single(session.TranscriptBaseline.Regions));
        var archived = session.SelectedCompactionRegion.Messages.Single(message => message.Id == "msg_prompt_completion");
        Assert.Equal("ses_child", archived.Metadata.BackgroundResult?.ChildSession?.SessionId);
        Assert.Null(archived.Metadata.PendingInput);
        Assert.Equal(notice["text"]!.ToString(), Assert.Single(archived.Parts.OfType<TurnInlayTextMessagePart>()).Text);
    }
}
