using System.Text.Json.Nodes;

namespace TurnInlay.Runtime.Tests;

public sealed class NativeProjectionTests
{
    [Fact]
    public void RetainedPromptAndOrderedToolFilesKeepBytesSeparateFromReferencesAndDiagnostics()
    {
        var user = NativeWire.Json("""{"id":"msg_files","type":"user","text":"files","time":{"created":1000},"files":[{"name":"../../fixture.exe","mime":"application/pdf","data":"AAEC/w==","source":{"type":"uri","uri":"file:///original.pdf"}},{"name":"missing","mime":"text/plain","uri":"file:///not-retained"}]}""");
        var assistant = NativeWire.Json("""{"id":"msg_tool","type":"assistant","time":{"created":1000},"content":[{"type":"tool","id":"call_files","name":"read","state":{"status":"completed","content":[{"type":"text","text":"before"},{"type":"file","name":"image.png","mime":"image/png","uri":"data:image/png;base64,AAEC/w=="},{"type":"text","text":"after"},{"type":"file","name":"reference","mime":"text/plain","uri":"file:///ordinary-reference"}]}}]}""");
        var messages = State(2, NativeWire.Entry(1, user), NativeWire.Entry(2, assistant)).ProjectMessages();
        var files = messages[0].Parts.OfType<TurnInlayFileMessagePart>().ToArray();
        Assert.Equal("AAEC/w==", files[0].RetainedFile!.Base64);
        Assert.Equal("file:///original.pdf", files[0].RetainedFile!.SourceUri);
        Assert.Equal("", files[0].Target);
        Assert.False(files[1].RetainedFile!.IsAvailable);
        var content = Assert.Single(messages[1].Parts.OfType<TurnInlayToolMessagePart>()).ResultContent;
        Assert.Equal("before", Assert.IsType<TurnInlayTextMessagePart>(content[0]).Text);
        Assert.Equal("AAEC/w==", Assert.IsType<TurnInlayFileMessagePart>(content[1]).RetainedFile!.Base64);
        Assert.Equal("after", Assert.IsType<TurnInlayTextMessagePart>(content[2]).Text);
        var reference = Assert.IsType<TurnInlayFileMessagePart>(content[3]);
        Assert.Null(reference.RetainedFile); Assert.Equal("file:///ordinary-reference", reference.Target);
        Assert.DoesNotContain("AAEC/w==", System.Text.Json.JsonSerializer.Serialize(messages.Select(m => m.Diagnostics)));
    }

    [Theory]
    [InlineData("load")]
    [InlineData("update")]
    [InlineData("remove")]
    [InlineData("skill")]
    [InlineData("described")]
    [InlineData("internal")]
    [InlineData("move")]
    public void NativeNoticeLiveHttpAndSelectedBodiesHaveEquivalentSemantics(string scenario)
    {
        var data = NativeWire.Data();
        data["text"] = "Full native body\nsecond line\n終";
        var type = "session.synthetic";
        var canonical = NativeWire.Json("""{"id":"msg_notice","type":"synthetic","text":"Full native body\nsecond line\n終","time":{"created":1000}}""");
        switch (scenario)
        {
            case "load":
                data["description"] = "Loaded instructions"; canonical["description"] = "Loaded instructions";
                data["metadata"] = NativeWire.Json("""{"instruction":{"paths":["AGENTS.md","nested/AGENTS.md"]}}""");
                canonical["metadata"] = data["metadata"]!.DeepClone();
                break;
            case "update":
            case "remove":
                type = "session.instructions.updated";
                data["delta"] = NativeWire.Json(scenario == "remove" ? """{"AGENTS.md":null}""" : """{"AGENTS.md":"new instructions"}""");
                canonical["type"] = "system";
                canonical["description"] = "Instructions updated: AGENTS.md";
                canonical["metadata"] = NativeWire.Json("""{"notice":"instructions","instructionSources":["AGENTS.md"]}""");
                break;
            case "skill":
                type = "session.skill.activated";
                data["id"] = "skill_exact"; canonical["skill"] = "skill_exact";
                data["name"] = "Review"; canonical["name"] = "Review";
                canonical["type"] = "skill";
                break;
            case "described": data["description"] = "Continuing after restart"; canonical["description"] = "Continuing after restart"; break;
            case "move":
                type = "session.moved";
                data.Remove("text"); canonical.Remove("text");
                data["location"] = NativeWire.Json("""{"directory":"/moved-fixture"}""");
                data["projectID"] = "project_new";
                canonical["type"] = "location-switched";
                canonical["location"] = data["location"]!.DeepClone(); canonical["projectID"] = "project_new";
                canonical["previous"] = new JsonObject { ["location"] = NativeWire.Info()["location"]!.DeepClone(), ["projectID"] = "global" };
                break;
        }
        var envelope = NativeWire.Event(type, data, 1); envelope["id"] = "evt_notice";
        var live = State(); live.Apply(envelope);
        var entries = new[] { NativeWire.Entry(1, canonical) };
        var http = State(1, entries);
        var selected = SelectedNoticeState(entries);
        var expected = Assert.Single(http.ProjectMessages());
        foreach (var actual in new[] { Assert.Single(live.ProjectMessages()), Assert.Single(selected.ProjectMessages(), m => m.Id == "msg_notice") })
        {
            Assert.Equal(System.Text.Json.JsonSerializer.Serialize(expected), System.Text.Json.JsonSerializer.Serialize(actual));
            Assert.Equal(scenario == "move" ? "" : "Full native body\nsecond line\n終", string.Concat(actual.Parts.OfType<TurnInlayTextMessagePart>().Select(p => p.Text)));
        }
        Assert.Equal(scenario == "internal" ? "System message" : expected.Metadata.Notice!.Label, expected.Metadata.Notice!.Label);
        if (scenario == "load") Assert.Equal(TurnInlayNativeNoticeKind.InstructionLoad, expected.Metadata.Notice.Kind);
        if (scenario is "update" or "remove") Assert.Equal(TurnInlayNativeNoticeKind.InstructionUpdate, expected.Metadata.Notice.Kind);
        if (scenario == "skill") Assert.Equal("skill_exact", expected.Metadata.Notice.SkillId);
        if (scenario == "move") { Assert.Empty(expected.Parts); Assert.Equal(NativeWire.Directory, expected.Metadata.Notice.PreviousDirectory); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PairedTerminalFailureSuppressionIsIntervalLocalInLiveHttpAndSelectedHistory(bool compaction)
    {
        var live = State();
        var error = NativeWire.Json("""{"type":"provider","message":"same failure"}""");
        var step = NativeWire.Data("msg_failed"); step["error"] = error.DeepClone();
        if (compaction)
        {
            step["inputID"] = "msg_failed";
            live.Apply(NativeWire.Event("session.compaction.started", step, 1));
            live.Apply(NativeWire.Event("session.compaction.failed", step, 2));
        }
        else
        {
            live.Apply(NativeWire.Event("session.step.started", NativeWire.Data("msg_failed"), 1));
            live.Apply(NativeWire.Event("session.step.failed", step, 2));
        }
        var failed = NativeWire.Data(); failed["error"] = error.DeepClone();
        live.Apply(NativeWire.Event("session.execution.failed", failed, 3));
        // Same text in the next interval has no matching step and must remain visible.
        live.Apply(NativeWire.Event("session.execution.failed", failed, 4));
        live.Apply(NativeWire.Event("session.execution.succeeded", NativeWire.Data(), 5));
        var entries = live.OrderedMessages().Select((m, i) => NativeWire.Entry(i + 1, m)).ToArray();
        var selected = SelectedNoticeState(entries);
        foreach (var state in new[] { live, State(4, entries), selected })
        {
            Assert.Equal(4, state.Messages.Values.Count(m => m["id"]!.GetValue<string>() != "msg_summary"));
            var rows = state.ProjectMessages().Where(m => m.Id != "msg_summary").ToArray();
            Assert.Equal(2, rows.Length);
            Assert.All(rows, row => Assert.Equal("same failure", row.Metadata.Failure!.Reason));
        }
    }

    private static TurnInlayNativeSessionState SelectedNoticeState(JsonObject[] entries)
    {
        var seq = entries.Length + 1;
        var summary = NativeWire.Json("""{"id":"msg_summary","type":"compaction","status":"completed","reason":"manual","summary":"Retained summary","time":{"created":1000}}""");
        var state = new TurnInlayNativeSessionState();
        state.LoadBody(new JsonObject
        {
            ["through"] = seq,
            ["region"] = new JsonObject { ["id"] = "msg_summary", ["seq"] = seq, ["created"] = 1000, ["startID"] = entries[0]["message"]!["id"]!.DeepClone(), ["startCreated"] = 1000, ["count"] = seq, ["summaryPreview"] = "Retained summary" },
            ["entries"] = new JsonArray(entries.Select(x => x.DeepClone()).Append(NativeWire.Entry(seq, summary)).ToArray()),
        }, NativeWire.Session);
        return state;
    }

    private static TurnInlayNativeSessionState State(long through = 0, params JsonObject[] entries)
    {
        var state = new TurnInlayNativeSessionState();
        state.LoadTranscript(NativeWire.Json(NativeWire.Transcript(through, entries).ToJsonString()));
        return state;
    }

    [Theory]
    [InlineData("agent", "\"plan\"", "\"build\"", TurnInlayNativeNoticeKind.AgentSwitch)]
    [InlineData("model", "{\"providerID\":\"fixture\",\"id\":\"next\"}", "{\"providerID\":\"fixture\",\"id\":\"old\"}", TurnInlayNativeNoticeKind.ModelSwitch)]
    public void LiveAndHydratedSelectionNoticesKeepTypedPreviousValues(string field, string next, string previous, TurnInlayNativeNoticeKind expected)
    {
        var state = State();
        var data = NativeWire.Data();
        data[field] = JsonNode.Parse(next);
        data["previous"] = JsonNode.Parse(previous);
        state.Apply(NativeWire.Event("session." + field + ".selected", data, 1));
        var live = Assert.Single(state.ProjectMessages());
        var hydrated = Assert.Single(State(1, NativeWire.Entry(1, Assert.Single(state.Messages.Values))).ProjectMessages());
        var selected = SelectedNoticeState([NativeWire.Entry(1, Assert.Single(state.Messages.Values))]).ProjectMessages().Single(m => m.Id == live.Id);
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(hydrated), System.Text.Json.JsonSerializer.Serialize(selected));
        Assert.Equal(expected, live.Metadata.Notice?.Kind);
        Assert.Equal(live.Metadata.Notice!.Label, hydrated.Metadata.Notice!.Label);
        Assert.Equal(live.Metadata.Notice.PreviousAgent, hydrated.Metadata.Notice.PreviousAgent);
        Assert.Equal(live.Metadata.Notice.PreviousModel, hydrated.Metadata.Notice.PreviousModel);
        Assert.Null(live.Metadata.Notice.PreviousDirectory);
    }

    [Theory]
    [InlineData("""{"input":125,"output":197,"reasoning":0,"cache":{"read":584192,"write":0}}""", "584514")]
    [InlineData("""{"input":5,"output":7,"reasoning":11,"cache":{"read":13,"write":17}}""", "53")]
    [InlineData("""{"input":0,"output":0,"reasoning":0,"cache":{"read":0,"write":0}}""", "0")]
    [InlineData("""{"input":1.25,"output":2.5,"reasoning":3.75,"cache":{"read":4,"write":5}}""", "16.5")]
    public void AssistantTokenUsageIncludesAllNativeComponents(string usage, string expected)
    {
        var assistant = NativeWire.Assistant("msg_usage", "answer");
        assistant["tokens"] = NativeWire.Json(usage);
        var message = Assert.Single(State(1, NativeWire.Entry(1, assistant)).ProjectMessages());

        Assert.Contains(new TurnInlayDiagnosticItem("native.type", "assistant"), message.Diagnostics);
        Assert.Equal(expected, Assert.Single(message.Diagnostics, diagnostic => diagnostic.Key == "tokens.total").Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("""{"input":125}""")]
    [InlineData("""{"input":-1,"output":2,"reasoning":0,"cache":{"read":0,"write":0}}""")]
    [InlineData("""{"input":"125","output":2,"reasoning":0,"cache":{"read":0,"write":0}}""")]
    public void MissingOrInvalidAssistantUsageDoesNotInventAContextCount(string? usage)
    {
        var assistant = NativeWire.Assistant("msg_usage", "answer");
        if (usage is not null) assistant["tokens"] = NativeWire.Json(usage);
        var message = Assert.Single(State(1, NativeWire.Entry(1, assistant)).ProjectMessages());

        Assert.Equal(new TurnInlayDiagnosticItem("native.type", "assistant"), Assert.Single(message.Diagnostics));
    }

    [Theory]
    [InlineData("session.step.ended")]
    [InlineData("session.step.failed")]
    public void AssistantTokenUsageSurvivesStepSettlementAndReload(string eventType)
    {
        var state = State(1, NativeWire.Entry(1, NativeWire.Assistant("msg_usage", "answer")));
        var data = NativeWire.Data("msg_usage");
        data["tokens"] = NativeWire.Json("""{"input":5,"output":7,"reasoning":11,"cache":{"read":13,"write":17}}""");
        state.Apply(NativeWire.Event(eventType, data, 2));
        var projected = Assert.Single(state.ProjectMessages());
        Assert.Equal("53", Assert.Single(projected.Diagnostics, diagnostic => diagnostic.Key == "tokens.total").Value);

        var reloaded = State(2, NativeWire.Entry(1, state.Messages["msg_usage"]));
        Assert.Equal(projected.Diagnostics, Assert.Single(reloaded.ProjectMessages()).Diagnostics);
    }

    [Fact]
    public void CompactionRequestUsageIsNotProjectedAsContextSize()
    {
        var summary = NativeWire.Json("""
            {"id":"msg_summary","type":"compaction","status":"completed","reason":"manual","summary":"Summary",
             "tokens":{"input":5,"output":7,"reasoning":11,"cache":{"read":13,"write":17}},"time":{"created":1}}
            """);
        var message = Assert.Single(State(1, NativeWire.Entry(1, summary)).ProjectMessages());

        Assert.Equal(new TurnInlayDiagnosticItem("native.type", "compaction"), Assert.Single(message.Diagnostics));
    }

    [Fact]
    public void SuccessfulIdleStaysInNativeStateWithoutCreatingAnEmptyTranscriptMessage()
    {
        var state = State(2,
            NativeWire.Entry(1, NativeWire.Json("""{"id":"msg_user","type":"user","text":"prompt","time":{"created":1}}""")),
            NativeWire.Entry(2, NativeWire.Assistant("msg_answer", "answer")));
        state.Apply(NativeWire.Event("session.execution.started", NativeWire.Data(), directory: null));
        state.Apply(NativeWire.Event("session.execution.succeeded", NativeWire.Data(), 3, directory: null));

        Assert.False(state.Running);
        Assert.Equal(3, state.Through);
        Assert.Single(state.Messages.Values, message => message["type"]!.GetValue<string>() == "idle");
        Assert.Equal(new[] { "msg_user", "msg_answer" }, state.ProjectMessages().Select(message => message.Id));
        Assert.DoesNotContain(state.ProjectMessages(), message => message.AvailableActions.HasFlag(TurnInlayMessageActionAvailability.Retry));

        var data = NativeWire.Data(); data["inboxID"] = "msg_next";
        data["item"] = NativeWire.Json("""{"type":"user","delivery":"steer","payload":{"text":"next prompt"}}""");
        state.Apply(NativeWire.Event("session.inbox.enqueued", data, 4));
        Assert.Equal(TurnInlayPendingInputStatus.Starting, Assert.Single(state.ProjectPendingInputs()).Status);
    }

    [Theory]
    [InlineData("queue", false, false, TurnInlayPendingInputStatus.Queued)]
    [InlineData("steer", false, false, TurnInlayPendingInputStatus.Starting)]
    [InlineData("steer", true, false, TurnInlayPendingInputStatus.Steering)]
    [InlineData("steer", true, true, TurnInlayPendingInputStatus.Stranded)]
    public void PendingStatusUsesNativeDeliveryAndExecutionBoundary(string delivery, bool delivered, bool stopped, TurnInlayPendingInputStatus expected)
    {
        var state = delivered
            ? State(1, NativeWire.Entry(1, NativeWire.Json("""{"id":"msg_user","type":"user","text":"delivered","time":{"created":1}}""")))
            : State(1);
        state.Apply(NativeWire.Event("session.execution.started", NativeWire.Data(), directory: null));
        var data = NativeWire.Data(); data["inboxID"] = "msg_pending";
        data["item"] = new JsonObject { ["type"] = "user", ["delivery"] = delivery, ["payload"] = new JsonObject { ["text"] = "pending" } };
        state.Apply(NativeWire.Event("session.inbox.enqueued", data, 2));
        if (stopped) state.Apply(NativeWire.Event("session.execution.succeeded", NativeWire.Data(), 3, directory: null));
        Assert.Equal(expected, Assert.Single(state.ProjectPendingInputs()).Status);
        Assert.Equal(expected, Assert.Single(state.ProjectMessages(), message => message.Metadata.PendingInput is not null).Metadata.PendingInput!.Status);
    }

    [Fact]
    public void HydratedAndSelectedHistoryDoNotPublishSuccessfulIdleRows()
    {
        var entries = new[]
        {
            NativeWire.Entry(1, NativeWire.Json("""{"id":"msg_user","type":"user","text":"prompt","time":{"created":1}}""")),
            NativeWire.Entry(2, NativeWire.Assistant("msg_answer", "answer")),
            NativeWire.Entry(3, NativeWire.Json("""{"id":"msg_idle","type":"idle","outcome":"succeeded","time":{"created":3}}""")),
        };
        var current = State(3, entries);
        Assert.Equal(new[] { "msg_user", "msg_answer" }, current.ProjectMessages().Select(message => message.Id));
        Assert.Equal(3, current.Messages.Count);

        var summary = NativeWire.Json("""{"id":"msg_summary","type":"compaction","status":"completed","reason":"manual","summary":"Full summary","time":{"created":4}}""");
        var body = new JsonObject
        {
            ["through"] = 4,
            ["region"] = NativeWire.Json("""{"id":"msg_summary","seq":4,"created":4,"startID":"msg_user","startCreated":1,"count":4,"summaryPreview":"Full summary"}"""),
            ["entries"] = new JsonArray(entries.Select(entry => entry.DeepClone()).Append(NativeWire.Entry(4, summary)).ToArray()),
        };
        var selected = new TurnInlayNativeSessionState();
        selected.LoadBody(NativeWire.Json(body.ToJsonString()), NativeWire.Session);
        Assert.Equal(new[] { "msg_user", "msg_answer", "msg_summary" }, selected.ProjectMessages().Select(message => message.Id));
        Assert.Equal(4, selected.Messages.Count);
    }

    [Fact]
    public void LifecycleFilteringPreservesEmptyOrdinaryMessagesAndExplicitFailures()
    {
        var emptyAssistant = NativeWire.Assistant("msg_empty", "");
        emptyAssistant["content"] = new JsonArray();
        var state = State(2, NativeWire.Entry(1, emptyAssistant), NativeWire.Entry(2, NativeWire.Json("""
            {"id":"msg_error","type":"idle","outcome":"succeeded","error":{"type":"provider.error","message":"Recorded failure"},"time":{"created":2}}
            """)));
        var messages = state.ProjectMessages();
        Assert.Equal(2, messages.Count);
        Assert.Empty(messages[0].Parts);
        Assert.Equal("Recorded failure", messages[1].Metadata.Failure!.Reason);
    }

    [Fact]
    public void MidStreamAttachWaitsForCompletePartRatherThanShowingOnlyItsTail()
    {
        var message = NativeWire.Assistant("msg_live", "");
        message["content"]!.AsArray().Add(NativeWire.Json("""{"type":"reasoning","text":"","time":{"created":1}}"""));
        var state = State(2, NativeWire.Entry(1, message));
        var data = NativeWire.Data("msg_live");
        data["ordinal"] = 0;
        data["delta"] = "tail";
        foreach (var kind in new[] { "text", "reasoning" })
            state.Apply(NativeWire.Event($"session.{kind}.delta", data));
        Assert.All(state.Messages["msg_live"]["content"]!.AsArray(), part => Assert.Equal("", part!["text"]!.GetValue<string>()));
        data.Remove("delta");
        data["text"] = "prefix and tail";
        state.Apply(NativeWire.Event("session.text.ended", data, 3));
        state.Apply(NativeWire.Event("session.reasoning.ended", data, 4));
        Assert.All(state.Messages["msg_live"]["content"]!.AsArray(), part => Assert.Equal("prefix and tail", part!["text"]!.GetValue<string>()));
    }

    [Fact]
    public void BaselineCoveredEventsAndLateDeltasDoNotDuplicateCompleteTextAndSequenceOwnsOrder()
    {
        var state = State(12, NativeWire.Entry(10, NativeWire.Assistant("msg_a", "complete")),
            NativeWire.Entry(2, NativeWire.Json("""{"id":"msg_z","type":"user","text":"first","time":{"created":2000}}""")));
        var data = NativeWire.Data("msg_a"); data["ordinal"] = 0; data["text"] = "stale";
        state.Apply(NativeWire.Event("session.text.ended", data, 11));
        data.Remove("text"); data["delta"] = "late fragment";
        state.Apply(NativeWire.Event("session.text.delta", data));
        Assert.Equal(new[] { "msg_z", "msg_a" }, state.ProjectMessages().Select(m => m.Id));
        Assert.Equal("complete", Assert.Single(state.ProjectMessages()[1].Parts.OfType<TurnInlayTextMessagePart>()).Text);
        Assert.Equal(12, state.Through);
    }

    [Fact]
    public void TypedTextReasoningToolAndExecutionFailureProjectWithoutRawResponseBody()
    {
        var state = State();
        var step = NativeWire.Data("msg_a"); step["agent"] = "build"; step["model"] = NativeWire.Model(); step["started"] = 1;
        state.Apply(NativeWire.Event("session.step.started", step, 1));
        var fragment = NativeWire.Data("msg_a"); fragment["ordinal"] = 0;
        state.Apply(NativeWire.Event("session.reasoning.started", fragment, 2));
        fragment["delta"] = "thinking"; state.Apply(NativeWire.Event("session.reasoning.delta", fragment));
        fragment.Remove("delta"); fragment["text"] = "thought"; state.Apply(NativeWire.Event("session.reasoning.ended", fragment, 3));
        fragment["text"] = "answer"; state.Apply(NativeWire.Event("session.text.ended", fragment, 4));
        var tool = NativeWire.Data("msg_a"); tool["id"] = "call_1"; tool["name"] = "shell";
        state.Apply(NativeWire.Event("session.tool.input.started", tool, 5));
        tool.Remove("name"); tool["input"] = new JsonObject { ["command"] = "fixture command" }; tool["executed"] = false;
        state.Apply(NativeWire.Event("session.tool.called", tool, 6));
        tool.Remove("input"); tool["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = "fixture output" });
        state.Apply(NativeWire.Event("session.tool.success", tool, 7));
        var failure = NativeWire.Data(); failure["error"] = NativeWire.Json("""{"type":"provider","message":"safe failure","status":503,"response":{"body":"PRIVATE_RESPONSE"}}""");
        state.Apply(NativeWire.Event("session.execution.failed", failure, 8, directory: null));
        var messages = state.ProjectMessages();
        var assistant = Assert.Single(messages, m => m.Role == TurnInlayMessageRole.Assistant);
        Assert.Equal("thought", Assert.Single(assistant.Parts.OfType<TurnInlayReasoningMessagePart>()).Text);
        Assert.Equal("answer", Assert.Single(assistant.Parts.OfType<TurnInlayTextMessagePart>()).Text);
        var projectedTool = Assert.Single(assistant.Parts.OfType<TurnInlayToolMessagePart>());
        Assert.Equal("bash", projectedTool.ToolName);
        Assert.Equal(TurnInlayToolStatus.Completed, projectedTool.Status);
        Assert.Equal("fixture output", projectedTool.Summary);
        Assert.False(state.Running);
        Assert.DoesNotContain("PRIVATE_RESPONSE", System.Text.Json.JsonSerializer.Serialize(messages));
        Assert.NotNull(messages.Last().Metadata.Failure);
    }

    [Fact]
    public void InboxAdmissionDeliveryCancellationAndIdleNeverCreateOptimisticAssistant()
    {
        var state = State();
        var data = NativeWire.Data(); data["inboxID"] = "msg_prompt";
        data["item"] = NativeWire.Json("""{"type":"user","delivery":"steer","payload":{"text":"prompt"}}""");
        state.Apply(NativeWire.Event("session.inbox.enqueued", data, 1));
        Assert.Equal(TurnInlayMessageRole.User, Assert.Single(state.ProjectMessages()).Role);
        Assert.Single(state.ProjectPendingInputs());
        state.Apply(NativeWire.Event("session.execution.started", NativeWire.Data(), directory: null));
        data.Remove("item"); state.Apply(NativeWire.Event("session.inbox.delivered", data, 2));
        state.Apply(NativeWire.Event("session.inbox.delivered", data, 2));
        Assert.Empty(state.ProjectPendingInputs());
        Assert.Single(state.ProjectMessages());
        data["inboxID"] = "msg_followup";
        data["item"] = NativeWire.Json("""{"type":"user","delivery":"queue","payload":{"text":"followup"}}""");
        state.Apply(NativeWire.Event("session.inbox.enqueued", data, 3));
        Assert.Equal(TurnInlayPendingInputStatus.Queued, Assert.Single(state.ProjectPendingInputs()).Status);
        data.Remove("item"); state.Apply(NativeWire.Event("session.inbox.cancelled", data, 4));
        var stop = NativeWire.Data(); stop["reason"] = "user";
        state.Apply(NativeWire.Event("session.execution.interrupted", stop, 5, directory: null));
        Assert.Empty(state.ProjectPendingInputs());
        Assert.DoesNotContain(state.ProjectMessages(), m => m.Id == "msg_followup" || m.Role == TurnInlayMessageRole.Assistant);
        Assert.False(state.Running);
        Assert.True(state.ProjectMessages().Last().Metadata.Failure!.IsInterrupted);
    }

    [Fact]
    public void RetryFactsSurviveSettlementAndBaselineReloadAtOriginalContentPosition()
    {
        var state = State(1, NativeWire.Entry(1, NativeWire.Assistant("msg_a", "partial")));
        var retry = NativeWire.Data("msg_a"); retry["attempt"] = 2; retry["at"] = 2000;
        retry["error"] = NativeWire.Json("""{"type":"provider","message":"retryable","status":503}""");
        retry["experimental"] = new JsonObject { ["budget"] = 10 };
        state.Apply(NativeWire.Event("session.retry.scheduled", retry, 2));
        var changed = NativeWire.Data("msg_a"); changed["attempt"] = 2; changed["started"] = 2000;
        changed["disposition"] = "completed"; changed["nextMessageID"] = "msg_next";
        state.Apply(NativeWire.Event("session.retry.changed", changed, 3));
        state.Apply(NativeWire.Event("session.execution.succeeded", NativeWire.Data(), 4, directory: null));
        var fact = Assert.Single(state.ProjectMessages()[0].Parts.OfType<TurnInlayRetryMessagePart>());
        Assert.Equal(1, fact.Attempt); Assert.Equal(10, fact.MaxRetries);
        Assert.Equal(TurnInlayRetryDisposition.Completed, fact.Disposition);
        Assert.Equal("msg_next", fact.NextAttemptMessageId);
        Assert.NotNull(fact.StartedAt);
        Assert.Null(state.Messages["msg_a"]["retry"]);
        var reloaded = State(4, NativeWire.Entry(1, state.Messages["msg_a"]));
        Assert.Equal(fact, Assert.Single(reloaded.ProjectMessages()[0].Parts.OfType<TurnInlayRetryMessagePart>()));
    }

    [Fact]
    public void NativeReplyFactsReplacePriorDisplayDecisionWithoutSessionGrantEmulation()
    {
        var state = State();
        state.AskPermission(NativeWire.Json("""{"id":"per_fixture","sessionID":"ses_fixture","action":"shell","resources":["fixture"],"save":["fixture"],"metadata":{}}"""));
        state.ResolvePermission("per_fixture", "always");
        state.ResolvePermission("per_fixture", "once");
        Assert.Equal(TurnInlayApprovalRecordStatus.AllowedOnce, state.ApprovalHistory["per_fixture"].Status);
        Assert.Empty(state.Permissions);
    }

    [Fact]
    public void StaleContextStatusCannotRestoreConsumedItems()
    {
        var state = State();
        state.ApplyContextStatus(NativeWire.Json("""{"through":2,"count":1,"byteCount":12,"estimatedTokenCount":3}"""));
        state.ApplyContextStatus(NativeWire.Json("""{"through":3,"count":0,"byteCount":0,"estimatedTokenCount":0}"""));
        state.ApplyContextStatus(NativeWire.Json("""{"through":2,"count":1,"byteCount":12,"estimatedTokenCount":3}"""));
        Assert.Equal(0, state.StagedContextStatus.Count);
    }

    [Fact]
    public void ArchivedShellCompletionDoesNotResurrectInCurrentWindow()
    {
        var state = State(10);
        var data = NativeWire.Data();
        data["shell"] = NativeWire.Json("""{"id":"sh_old","command":"fixture","status":"exited","exit":0,"cwd":"/native-fixture","shell":"/bin/sh","file":"/native-fixture/output","metadata":{},"time":{"started":1,"completed":2}}""");
        data["output"] = NativeWire.Json("""{"output":"archived output","cursor":15,"size":15,"truncated":false}""");
        state.Apply(NativeWire.Event("session.shell.ended", data, 11));
        Assert.Empty(state.ProjectMessages());
    }
}
