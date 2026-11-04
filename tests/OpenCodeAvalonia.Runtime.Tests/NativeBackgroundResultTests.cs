using System.Text.Json.Nodes;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class NativeBackgroundResultTests
{
    private static JsonObject Notice(string source = "subagent")
    {
        var notice = NativeWire.Json("""
        {"id":"msg_prompt_completion","type":"synthetic","description":"Fixture result","text":"  complete\nunchanged 😀 body  ","time":{"created":1000},
         "metadata":{"source":"subagent","state":"completed","childID":"ses_child","agent":"fixture","experimental":{"subagent":{
           "parentSessionID":"ses_fixture","parentMessageID":"msg_parent","toolCallID":"call_parent","childSessionID":"ses_child","promptID":"msg_prompt",
           "agent":"fixture","description":"Fixture","resumed":false,"background":true}}}}
        """);
        notice["metadata"]!["source"] = source;
        return notice;
    }

    [Theory]
    [InlineData("shell", OpenCodeBackgroundActivityKind.Shell)]
    [InlineData("subagent", OpenCodeBackgroundActivityKind.Subagent)]
    [InlineData("experimental_image_generate", OpenCodeBackgroundActivityKind.Image)]
    public void NativeNoticeIsPendingUntilDeliveryAndRetainsExactBodyOnReload(string source, OpenCodeBackgroundActivityKind kind)
    {
        var state = new OpenCodeNativeSessionState();
        state.LoadTranscript(NativeWire.Transcript());
        var notice = Notice(source);
        var payload = notice.DeepClone().AsObject(); payload.Remove("id"); payload.Remove("type"); payload.Remove("time");
        var data = NativeWire.Data(); data["inboxID"] = notice["id"]!.DeepClone();
        data["item"] = new JsonObject { ["type"] = "synthetic", ["delivery"] = "steer", ["payload"] = payload };
        state.Apply(NativeWire.Event("session.inbox.enqueued", data, 1));
        var pending = Assert.Single(state.ProjectMessages());
        Assert.NotNull(pending.Metadata.PendingInput);
        Assert.Equal(kind, pending.Metadata.BackgroundResult?.Kind);
        Assert.Equal(notice["text"]!.ToString(), Assert.Single(pending.Parts.OfType<OpenCodeTextMessagePart>()).Text);
        data.Remove("item");
        state.Apply(NativeWire.Event("session.inbox.delivered", data, 2));
        state.Apply(NativeWire.Event("session.inbox.delivered", data, 2));
        Assert.Null(Assert.Single(state.ProjectMessages()).Metadata.PendingInput);
        state.LoadTranscript(NativeWire.Transcript(2, NativeWire.Entry(2, notice)));
        var reloaded = Assert.Single(state.ProjectMessages());
        Assert.Equal(pending.Metadata.BackgroundResult, reloaded.Metadata.BackgroundResult);
        Assert.Null(reloaded.Metadata.PendingInput);
        Assert.Equal(notice["text"]!.ToString(), Assert.Single(reloaded.Parts.OfType<OpenCodeTextMessagePart>()).Text);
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
        var message = OpenCodeNativeSessionState.NormalizeMessage(notice, NativeWire.Session);
        Assert.NotNull(message.Metadata.BackgroundResult);
        Assert.Null(message.Metadata.BackgroundResult.ChildSession);
        Assert.Equal(notice["text"]!.ToString(), Assert.Single(message.Parts.OfType<OpenCodeTextMessagePart>()).Text);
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
        Assert.Equal(notice["text"]!.ToString(), Assert.Single(archived.Parts.OfType<OpenCodeTextMessagePart>()).Text);
    }
}
