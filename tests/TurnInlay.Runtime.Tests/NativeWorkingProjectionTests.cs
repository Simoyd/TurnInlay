using System.Text.Json.Nodes;

namespace TurnInlay.Runtime.Tests;

public sealed class NativeWorkingProjectionTests
{
    internal static JsonObject Prompt(string id) => new()
    {
        ["id"] = id, ["type"] = "user", ["text"] = "Fixture prompt", ["time"] = new JsonObject { ["created"] = 1 },
    };

    internal static JsonObject Work(string id)
    {
        var message = NativeWire.Assistant(id, "Live work remains visible");
        message["finish"] = "tool-calls";
        message["time"]!["completed"] = 2;
        return message;
    }

    private static JsonObject Final(string id)
    {
        var message = NativeWire.Assistant(id, "Final answer");
        message["finish"] = "stop";
        message["time"]!["completed"] = 3;
        return message;
    }

    private static JsonObject Idle(string id, string outcome) => new()
    {
        ["id"] = id, ["type"] = "idle", ["outcome"] = outcome, ["time"] = new JsonObject { ["created"] = 4 },
    };

    internal static NativeSessionFixture ActiveFixture()
    {
        var fixture = new NativeSessionFixture
        {
            Transcript = NativeWire.Transcript(2, NativeWire.Entry(1, Prompt("msg_user")), NativeWire.Entry(2, Work("msg_work"))),
        };
        fixture.Override = (path, _) => Task.FromResult<JsonNode?>(path == "/api/session/active"
            ? new JsonObject { ["data"] = new JsonObject { [NativeWire.Session] = new JsonObject { ["type"] = "running" } } } : null);
        return fixture;
    }

    internal static Task ApplyEventAsync(TurnInlayRuntimeSession session, NativeSessionFixture fixture, JsonObject envelope, CancellationToken token)
    {
        var type = envelope["type"]!.GetValue<string>();
        var count = session.ExportDiagnosticSnapshot().Events.Count(item => item.EventType == type);
        return NativeArtifactTests.UntilAsync(session, () => session.ExportDiagnosticSnapshot().Events.Count(item => item.EventType == type) > count,
            () => { fixture.Events.Send(envelope); return Task.CompletedTask; }, token);
    }

    internal static async Task EndProviderStepAsync(TurnInlayRuntimeSession session, NativeSessionFixture fixture, CancellationToken token)
    {
        var data = NativeWire.Data("msg_final");
        data["agent"] = "build"; data["model"] = NativeWire.Model(); data["started"] = 3;
        await ApplyEventAsync(session, fixture, NativeWire.Event("session.step.started", data, 3), token);
        data = NativeWire.Data("msg_final"); data["ordinal"] = 0; data["text"] = "Final answer";
        await ApplyEventAsync(session, fixture, NativeWire.Event("session.text.ended", data, 4), token);
        data = NativeWire.Data("msg_final"); data["finish"] = "stop"; data["tokens"] = NativeWire.Tokens(); data["cost"] = 0;
        await ApplyEventAsync(session, fixture, NativeWire.Event("session.step.ended", data, 5), token);
    }

    [Fact]
    public async Task CurrentWorkingWaitsForNativeTurnCompletionRatherThanProviderStepFinish()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = ActiveFixture();
        await using var session = fixture.Session();
        await session.InitializeAsync(deadline.Token);
        Assert.Equal(TurnInlaySessionState.Running, session.State);
        Assert.All(session.TranscriptBaseline.CurrentRows, row => Assert.Equal(TurnInlayTranscriptSemanticRowKind.Ordinary, row.Kind));

        await EndProviderStepAsync(session, fixture, deadline.Token);
        Assert.Equal(TurnInlaySessionState.Running, session.State);
        Assert.All(session.TranscriptBaseline.CurrentRows, row => Assert.Equal(TurnInlayTranscriptSemanticRowKind.Ordinary, row.Kind));

        await ApplyEventAsync(session, fixture, NativeWire.Event("session.execution.succeeded", NativeWire.Data(), 6, directory: null), deadline.Token);
        Assert.Equal(TurnInlaySessionState.Ready, session.State);
        Assert.Equal(new[] { TurnInlayTranscriptSemanticRowKind.Ordinary, TurnInlayTranscriptSemanticRowKind.Working, TurnInlayTranscriptSemanticRowKind.Final },
            session.TranscriptBaseline.CurrentRows.Select(row => row.Kind));
        Assert.Equal(new[] { "msg_user", "msg_work", "msg_final" }, session.TranscriptBaseline.CurrentRows.Select(row => row.Message.Id));
    }

    [Fact]
    public async Task CompletedIntervalsRemainGroupableWhileLaterWorkingSuffixStaysRaw()
    {
        using var fixture = ActiveFixture();
        fixture.Transcript = NativeWire.Transcript(6,
            NativeWire.Entry(1, Prompt("msg_old_user")), NativeWire.Entry(2, Work("msg_old_work")),
            NativeWire.Entry(3, Final("msg_old_final")), NativeWire.Entry(4, Idle("msg_old_idle", "succeeded")),
            NativeWire.Entry(5, Prompt("msg_new_user")), NativeWire.Entry(6, Work("msg_new_work")));
        await using var session = fixture.Session();
        await session.InitializeAsync();
        Assert.Equal(TurnInlaySessionState.Running, session.State);
        Assert.Equal(new[] { TurnInlayTranscriptSemanticRowKind.Ordinary, TurnInlayTranscriptSemanticRowKind.Working,
                TurnInlayTranscriptSemanticRowKind.Final, TurnInlayTranscriptSemanticRowKind.Ordinary, TurnInlayTranscriptSemanticRowKind.Ordinary },
            session.TranscriptBaseline.CurrentRows.Select(row => row.Kind));
    }

    [Fact]
    public async Task ReattachedSuffixWithoutRecordedTurnCompletionStaysRawEvenWhenIdle()
    {
        using var fixture = new NativeSessionFixture
        {
            Transcript = NativeWire.Transcript(3, NativeWire.Entry(1, Prompt("msg_user")), NativeWire.Entry(2, Work("msg_work")),
                NativeWire.Entry(3, Final("msg_final"))),
        };
        await using var session = fixture.Session();
        await session.InitializeAsync();
        Assert.Equal(TurnInlaySessionState.Ready, session.State);
        Assert.All(session.TranscriptBaseline.CurrentRows, row => Assert.Equal(TurnInlayTranscriptSemanticRowKind.Ordinary, row.Kind));
    }

    [Theory]
    [InlineData("failed")]
    [InlineData("interrupted")]
    public async Task NegativeCompletionDoesNotInventSuccessfulFinalToCollapseWork(string outcome)
    {
        using var fixture = new NativeSessionFixture
        {
            Transcript = NativeWire.Transcript(3, NativeWire.Entry(1, Prompt("msg_user")), NativeWire.Entry(2, Work("msg_work")),
                NativeWire.Entry(3, Idle("msg_idle", outcome))),
        };
        await using var session = fixture.Session();
        await session.InitializeAsync();
        Assert.DoesNotContain(session.TranscriptBaseline.CurrentRows, row => row.Kind is TurnInlayTranscriptSemanticRowKind.Working or TurnInlayTranscriptSemanticRowKind.Final);
        Assert.Contains(session.Messages, message => message.Id == "msg_work");
        Assert.Contains(session.Messages, message => message.Id == "msg_idle");
    }
}
