using System.Text.Json.Nodes;

namespace TurnInlay.Runtime.Tests;

public sealed class NativeRetryTests
{
    [Theory]
    [InlineData("cancel")]
    [InlineData("reject")]
    [InlineData("transport")]
    public async Task RetryPreAdmissionFailureNeverCommitsOrRepeatsWrites(string failure)
    {
        using var cancellation = new CancellationTokenSource();
        using var fixture = new NativeSessionFixture();
        fixture.Transcript = NativeWire.Transcript(2,
            NativeWire.Entry(1, NativeWire.Json("""{"id":"msg_original","type":"user","text":"original","time":{"created":1}}""")),
            NativeWire.Entry(2, NativeWire.Json("""{"id":"msg_failed","type":"idle","outcome":"failed","time":{"created":2}}""")));
        fixture.Override = (path, _) =>
        {
            if (path.EndsWith("/revert/stage"))
            {
                if (failure == "cancel") cancellation.Cancel();
                return Task.FromResult<JsonNode?>(new JsonObject());
            }
            if (path.EndsWith("/prompt")) throw new HttpRequestException("fixture preparation/transport failure", null,
                failure == "reject" ? System.Net.HttpStatusCode.BadRequest : null);
            return Task.FromResult<JsonNode?>(null);
        };
        await using var session = fixture.Session(); await session.InitializeAsync();
        if (failure == "cancel") await Assert.ThrowsAnyAsync<OperationCanceledException>(() => session.RetryLastTurnAsync(cancellation.Token));
        else if (failure == "reject") await Assert.ThrowsAsync<HttpRequestException>(() => session.RetryLastTurnAsync());
        else await Assert.ThrowsAsync<IOException>(() => session.RetryLastTurnAsync());
        Assert.Single(fixture.Requests.Where(r => r.Path.EndsWith("/revert/stage")));
        Assert.Equal(failure == "cancel" ? 0 : 1, fixture.Requests.Count(r => r.Path.EndsWith("/prompt")));
        Assert.DoesNotContain(fixture.Requests, r => r.Path.EndsWith("/revert/commit"));
    }

    [Theory]
    [InlineData("completed", TurnInlayRetryDisposition.Completed)]
    [InlineData("exhausted", TurnInlayRetryDisposition.Exhausted)]
    [InlineData("failed", TurnInlayRetryDisposition.Failed)]
    [InlineData("interrupted", TurnInlayRetryDisposition.Interrupted)]
    public void RetrySettlementRetainsProducerOrdinalBudgetAndSameMessageAttemptBreak(string disposition, TurnInlayRetryDisposition expected)
    {
        var state = new TurnInlayNativeSessionState();
        var assistant = NativeWire.Assistant("msg_attempt", ""); assistant["content"] = new JsonArray();
        state.LoadTranscript(NativeWire.Json(NativeWire.Transcript(1, NativeWire.Entry(1, assistant)).ToJsonString()));
        var retry = NativeWire.Data("msg_attempt"); retry["attempt"] = 11; retry["at"] = 4000;
        retry["experimental"] = new JsonObject { ["budget"] = 10 };
        retry["error"] = new JsonObject { ["type"] = "provider.internal", ["message"] = "safe fixture failure", ["status"] = 503,
            ["response"] = new JsonObject { ["body"] = "PRIVATE_BODY" } };
        state.Apply(NativeWire.Event("session.retry.scheduled", retry, 2));
        var dispatch = NativeWire.Data("msg_attempt"); dispatch["attempt"] = 11;
        dispatch["started"] = 4000; dispatch["nextMessageID"] = "msg_attempt";
        state.Apply(NativeWire.Event("session.retry.changed", dispatch, 3));
        var start = NativeWire.Data("msg_attempt"); start["started"] = 4000; start["agent"] = "build"; start["model"] = NativeWire.Model();
        state.Apply(NativeWire.Event("session.step.started", start, 4));
        var text = NativeWire.Data("msg_attempt"); text["ordinal"] = 0; text["text"] = "continued content";
        state.Apply(NativeWire.Event("session.text.ended", text, 5));
        dispatch["disposition"] = disposition;
        state.Apply(NativeWire.Event("session.retry.changed", dispatch, 6));
        var projected = Assert.Single(state.ProjectMessages());
        var part = Assert.IsType<TurnInlayRetryMessagePart>(projected.Parts[0]);
        Assert.Equal(expected, part.Disposition); Assert.Equal(10, part.Attempt); Assert.Equal(10, part.MaxRetries);
        Assert.Null(part.RetryWindow);
        Assert.Equal("msg_attempt", part.NextAttemptMessageId);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(4000), part.StartedAt);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(1000), part.RecordedAt);
        Assert.Equal("continued content", Assert.IsType<TurnInlayTextMessagePart>(projected.Parts[1]).Text);
        Assert.DoesNotContain("PRIVATE_BODY", System.Text.Json.JsonSerializer.Serialize(projected));
        Assert.Null(projected.Metadata.FinishReason);
        var reloaded = new TurnInlayNativeSessionState();
        reloaded.LoadTranscript(NativeWire.Json(NativeWire.Transcript(6, NativeWire.Entry(1, state.Messages["msg_attempt"])).ToJsonString()));
        var saved = Assert.Single(reloaded.ProjectMessages());
        Assert.Equal(2, saved.Parts.Count);
        Assert.Equal(part, Assert.IsType<TurnInlayRetryMessagePart>(saved.Parts[0]));
        Assert.Equal("continued content", Assert.IsType<TurnInlayTextMessagePart>(saved.Parts[1]).Text);
    }

    [Theory]
    [InlineData(10, null)]
    [InlineData(3, null)]
    [InlineData(null, 3600000)]
    public void RetryAllowanceKeepsGlobalOrdinalSeparateFromCountAndOfflineWindow(int? budget, int? windowMs)
    {
        var state = new TurnInlayNativeSessionState();
        var assistant = NativeWire.Assistant("msg_attempt", ""); assistant["content"] = new JsonArray();
        state.LoadTranscript(NativeWire.Transcript(1, NativeWire.Entry(1, assistant)));
        var retry = NativeWire.Data("msg_attempt"); retry["attempt"] = 42; retry["at"] = 4000;
        retry["experimental"] = new JsonObject { ["budget"] = budget, ["windowMs"] = windowMs };
        retry["error"] = new JsonObject { ["type"] = "provider.network", ["message"] = "fixture transport failure" };
        state.Apply(NativeWire.Event("session.retry.scheduled", retry, 2));
        var projected = Assert.Single(state.ProjectMessages().Single().Parts.OfType<TurnInlayRetryMessagePart>());
        Assert.Equal(41, projected.Attempt);
        Assert.Equal(budget, projected.MaxRetries);
        Assert.Equal(windowMs is { } window ? TimeSpan.FromMilliseconds(window) : (TimeSpan?)null, projected.RetryWindow);
        var reloaded = new TurnInlayNativeSessionState();
        reloaded.LoadTranscript(NativeWire.Transcript(2, NativeWire.Entry(1, state.Messages["msg_attempt"])));
        Assert.Equal(projected, Assert.Single(reloaded.ProjectMessages().Single().Parts.OfType<TurnInlayRetryMessagePart>()));
    }

    [Theory]
    [InlineData("failed")]
    [InlineData("succeeded")]
    [InlineData("active")]
    [InlineData("pending")]
    public async Task RetryLastTurnUsesOnlyActualFailedPromptAndRejectsOlderOrBusyFailure(string last)
    {
        using var fixture = new NativeSessionFixture();
        JsonObject Prompt(string id, string text) => new() { ["id"] = id, ["type"] = "user", ["text"] = text, ["time"] = new JsonObject { ["created"] = 1 } };
        JsonObject Idle(string id, string outcome) => new() { ["id"] = id, ["type"] = "idle", ["outcome"] = outcome, ["time"] = new JsonObject { ["created"] = 1 } };
        fixture.Transcript = NativeWire.Transcript(10, NativeWire.Entry(1, Prompt("msg_older", "older failure")),
            NativeWire.Entry(2, Idle("msg_old_idle", "failed")), NativeWire.Entry(3, Prompt("msg_latest", "actual latest prompt")),
            NativeWire.Entry(4, Idle("msg_latest_idle", last == "succeeded" ? "succeeded" : "failed")));
        if (last == "pending") fixture.Transcript["inbox"]!.AsArray().Add(new JsonObject
        {
            ["seq"] = 5, ["item"] = new JsonObject { ["id"] = "msg_pending", ["type"] = "user", ["sessionID"] = NativeWire.Session,
                ["delivery"] = "queue", ["payload"] = new JsonObject { ["text"] = "pending" }, ["time"] = new JsonObject { ["created"] = 1 } },
        });
        fixture.Override = (path, body) => Task.FromResult<JsonNode?>(path.EndsWith("/active") && last == "active"
            ? new JsonObject { ["data"] = new JsonObject { [NativeWire.Session] = new JsonObject { ["type"] = "running" } } }
            : path.EndsWith("/revert/stage") || path.EndsWith("/revert/commit") ? new JsonObject()
            : path.EndsWith("/prompt") ? new JsonObject { ["data"] = new JsonObject { ["id"] = body!["id"]!.DeepClone(), ["sessionID"] = NativeWire.Session,
                ["type"] = "user", ["delivery"] = "steer", ["payload"] = new JsonObject { ["text"] = body["text"]!.DeepClone() },
                ["time"] = new JsonObject { ["created"] = 1 } } } : null);
        await using var session = fixture.Session(); await session.InitializeAsync();
        if (last == "failed")
        {
            Assert.Equal("msg_latest", Assert.Single(session.Messages.Where(m => m.AvailableActions.HasFlag(TurnInlayMessageActionAvailability.Retry))).Id);
            await session.RetryLastTurnAsync();
            Assert.DoesNotContain(fixture.Requests, r => r.Path.EndsWith("/revert/commit"));
            Assert.Equal("msg_latest", fixture.Requests.Single(r => r.Path.EndsWith("/revert/stage")).Body!["messageID"]!.GetValue<string>());
            Assert.Equal("actual latest prompt", fixture.Requests.Single(r => r.Path.EndsWith("/prompt")).Body!["text"]!.GetValue<string>());
        }
        else
        {
            Assert.DoesNotContain(session.Messages, m => m.AvailableActions.HasFlag(TurnInlayMessageActionAvailability.Retry));
            await Assert.ThrowsAsync<InvalidOperationException>(() => session.RetryLastTurnAsync());
            Assert.DoesNotContain(fixture.Requests, r => r.Method == "POST");
        }
    }
}
