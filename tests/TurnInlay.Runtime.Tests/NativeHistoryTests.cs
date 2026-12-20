using System.Text.Json.Nodes;

namespace TurnInlay.Runtime.Tests;

public sealed class NativeHistoryTests
{
    [Theory]
    [InlineData("missing")]
    [InlineData("identity")]
    [InlineData("sequence")]
    [InlineData("incomplete")]
    [InlineData("duplicate")]
    [InlineData("older")]
    public void CurrentSummaryMustMatchLatestCanonicalBoundaryExactly(string defect)
    {
        var view = NativeWire.Transcript(30, NativeWire.Entry(10, Summary("msg_compact")));
        view["regions"] = new JsonArray(Region());
        var current = view["current"]!.AsArray();
        switch (defect)
        {
            case "missing": current.Clear(); break;
            case "identity": current[0]!["message"]!["id"] = "msg_foreign"; break;
            case "sequence": current[0]!["seq"] = 11; break;
            case "incomplete": current[0]!["message"]!["status"] = "running"; break;
            case "duplicate": current.Add(current[0]!.DeepClone()); break;
            case "older": current.Add(NativeWire.Entry(9, NativeWire.Assistant("msg_old", "archived"))); break;
        }
        var state = new TurnInlayNativeSessionState();
        Assert.Throws<InvalidDataException>(() => state.LoadTranscript(view));
        Assert.Empty(state.Messages); Assert.Empty(state.Regions);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompactionBoundaryDuringBaselinePublishesOnlyCoherentCurrentAndCatalog(bool baselineCoversBoundary)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        var authoritative = NativeWire.Transcript(20, NativeWire.Entry(10, Summary("msg_compact")));
        authoritative["regions"]!.AsArray().Add(Region());
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reads = 0;
        fixture.Override = async (path, _) =>
        {
            if (!path.EndsWith("/transcript")) return null;
            if (++reads == 1)
            {
                entered.TrySetResult(); await release.Task.WaitAsync(deadline.Token);
                if (!baselineCoversBoundary) return new JsonObject { ["data"] = NativeWire.Transcript(9, NativeWire.Entry(1, NativeWire.Assistant("msg_old", "old"))) };
            }
            return new JsonObject { ["data"] = authoritative.DeepClone() };
        };
        await using var session = fixture.Session();
        var initialize = session.InitializeAsync(deadline.Token);
        await entered.Task.WaitAsync(deadline.Token);
        await UntilEvent(session, fixture, NativeWire.Event("session.compaction.ended", new()
        {
            ["sessionID"] = NativeWire.Session, ["reason"] = "manual", ["text"] = "full summary",
        }, 10), deadline.Token);
        Assert.Empty(session.Messages);
        var heldInput = session.CaptureTranscriptInput();
        Assert.Empty(heldInput.Messages);
        Assert.Empty(heldInput.Baseline!.CurrentRows);
        Assert.Empty(heldInput.Baseline.Regions);
        release.TrySetResult(); await initialize;
        var committedInput = session.CaptureTranscriptInput();
        Assert.Equal(session.SessionId, committedInput.SessionId);
        Assert.Same(session.Capabilities, committedInput.Capabilities);
        Assert.Equal(session.State, committedInput.State);
        Assert.Equal(new[] { "msg_compact" }, committedInput.Messages.Select(message => message.Id));
        Assert.Equal(committedInput.Messages.Select(message => message.Id), committedInput.Baseline!.CurrentRows.Select(row => row.Message.Id));
        Assert.Single(committedInput.Baseline.Regions);
        Assert.Empty(heldInput.Messages);
        Assert.Empty(heldInput.Baseline.Regions);
        Assert.Equal("full summary", Assert.Single(NativeArtifactTests.Texts(session.Messages)));
        Assert.Single(session.TranscriptBaseline.Regions);
        Assert.Equal(baselineCoversBoundary ? 1 : 2, reads);
        Assert.DoesNotContain(fixture.Requests, r => r.Path.Contains("/transcript/"));
    }

    [Theory]
    [InlineData("failed")]
    [InlineData("interrupted")]
    public async Task FailedCompactionRetainsFailureWithoutDescriptorOrSuccessfulFinal(string failure)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        await using var session = fixture.Session();
        await session.InitializeAsync(deadline.Token);
        await UntilEvent(session, fixture, NativeWire.Event("session.compaction.started", new()
        {
            ["sessionID"] = NativeWire.Session, ["inputID"] = "msg_compact", ["reason"] = "manual",
        }, 1), deadline.Token);
        Assert.Single(session.Messages);
        Assert.Empty(session.TranscriptBaseline.Regions);
        await UntilEvent(session, fixture, NativeWire.Event("session.compaction.delta", new()
        {
            ["sessionID"] = NativeWire.Session, ["text"] = "partial summary",
        }), deadline.Token);
        Assert.Equal("partial summary", Assert.Single(NativeArtifactTests.Texts(session.Messages)));
        await UntilEvent(session, fixture, NativeWire.Event("session.compaction.failed", new()
        {
            ["sessionID"] = NativeWire.Session, ["reason"] = "manual",
            ["error"] = new JsonObject { ["type"] = failure, ["message"] = "summary did not complete" },
        }, 2), deadline.Token);
        Assert.Equal("summary did not complete", Assert.Single(session.Messages).Metadata.Failure!.Reason);
        Assert.Empty(session.TranscriptBaseline.Regions);
        Assert.DoesNotContain(session.TranscriptBaseline.CurrentRows, r => r.Kind == TurnInlayTranscriptSemanticRowKind.Final);
        Assert.DoesNotContain("partial summary", NativeArtifactTests.Texts(session.Messages));
    }

    [Theory]
    [InlineData(29, "baseline tool")]
    [InlineData(31, "late tool")]
    public async Task HeldSelectedBodyReconcilesOnlyNewerToolCompletionWithoutCurrentResurrection(long sequence, string expected)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        var region = Region();
        fixture.Transcript = NativeWire.Transcript(30, NativeWire.Entry(10, Summary("msg_compact"))); fixture.Transcript["regions"]!.AsArray().Add(region.DeepClone());
        var message = NativeWire.Assistant("msg_old", "old text");
        message["content"]!.AsArray().Add(NativeWire.Json("""{"type":"tool","id":"call_old","name":"shell","time":{"created":1},"state":{"status":"completed","input":{},"content":[{"type":"text","text":"baseline tool"}]}}"""));
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Override = async (path, _) =>
        {
            if (!path.Contains("/transcript/")) return null;
            entered.TrySetResult(); await release.Task.WaitAsync(deadline.Token);
            return new JsonObject { ["data"] = Body(region, NativeWire.Entry(1, message), NativeWire.Entry(10, Summary("msg_compact"))) };
        };
        await using var session = fixture.Session(); await session.InitializeAsync(deadline.Token);
        session.AttachTranscriptPresentation(this);
        var selected = session.SelectCompactionRegionAsync(Assert.Single(session.TranscriptBaseline.Regions), deadline.Token);
        await entered.Task.WaitAsync(deadline.Token);
        var heldSelection = session.CaptureTranscriptInput();
        Assert.Equal(TurnInlayCompactionRegionBodyStatus.Loading, heldSelection.SelectedRegion.Status);
        Assert.Empty(heldSelection.SelectedRegion.Rows);
        Assert.Equal("msg_compact", Assert.Single(heldSelection.Messages).Id);
        var data = NativeWire.Data("msg_old"); data["id"] = "call_old";
        data["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = "late tool" });
        await UntilEvent(session, fixture, NativeWire.Event("session.tool.success", data, sequence), deadline.Token);
        release.TrySetResult(); await selected;
        var completeSelection = session.CaptureTranscriptInput();
        Assert.Equal(TurnInlayCompactionRegionBodyStatus.Complete, completeSelection.SelectedRegion.Status);
        Assert.Equal(heldSelection.SelectedRegion.Descriptor, completeSelection.SelectedRegion.Descriptor);
        Assert.Equal("msg_compact", Assert.Single(completeSelection.Messages).Id);
        Assert.Empty(heldSelection.SelectedRegion.Rows);
        Assert.Equal("msg_compact", Assert.Single(session.Messages).Id);
        Assert.Equal(expected, Assert.Single(session.SelectedCompactionRegion.Messages.SelectMany(m => m.Parts.OfType<TurnInlayToolMessagePart>())).Summary);
    }

    [Fact]
    public async Task UndoRedoCommitRetireSelectedAndCurrentOwnersEvenWhenCommitIsCovered()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        var region = Region();
        var full = NativeWire.Transcript(30, NativeWire.Entry(10, Summary("msg_compact")), NativeWire.Entry(20, NativeWire.Assistant("msg_current", "current")));
        full["regions"]!.AsArray().Add(region.DeepClone()); fixture.Transcript = full;
        fixture.SelectedBody = Body(region, NativeWire.Entry(1, NativeWire.Assistant("msg_old", "old")), NativeWire.Entry(10, Summary("msg_compact")));
        await using var session = fixture.Session(); await session.InitializeAsync(deadline.Token);
        session.AttachTranscriptPresentation(this);
        await session.SelectCompactionRegionAsync(Assert.Single(session.TranscriptBaseline.Regions), deadline.Token);
        var beforeRevert = session.CaptureTranscriptInput();
        async Task Stage(long seq)
        {
            fixture.Transcript = NativeWire.Transcript(seq + 1);
            await UntilEvent(session, fixture, NativeWire.Event("session.revert.staged", new()
            { ["sessionID"] = NativeWire.Session, ["revert"] = new JsonObject { ["messageID"] = "msg_old", ["files"] = new JsonArray() } }, seq), deadline.Token);
            Assert.Empty(session.Messages); Assert.Empty(session.SelectedCompactionRegion.Messages);
            var staged = session.CaptureTranscriptInput();
            Assert.Empty(staged.Messages);
            Assert.Empty(staged.Baseline!.CurrentRows);
            Assert.Empty(staged.Baseline.Regions);
            Assert.Empty(staged.SelectedRegion.Messages);
        }
        await Stage(31);
        Assert.Empty(session.PhysicallyRetiredTranscriptOwnerIds);
        fixture.Transcript = (JsonObject)full.DeepClone(); fixture.Transcript["through"] = 33;
        await UntilEvent(session, fixture, NativeWire.Event("session.revert.cleared", NativeWire.Data(), 33), deadline.Token);
        Assert.Equal(new[] { "msg_compact", "msg_current" }, session.Messages.Select(m => m.Id));
        Assert.Empty(session.PhysicallyRetiredTranscriptOwnerIds);
        await session.SelectCompactionRegionAsync(Assert.Single(session.TranscriptBaseline.Regions), deadline.Token);
        await Stage(34);
        await UntilEvent(session, fixture, NativeWire.Event("session.revert.committed", new() { ["sessionID"] = NativeWire.Session, ["to"] = "msg_old" }, 35), deadline.Token);
        Assert.True(session.PhysicallyRetiredTranscriptOwnerIds.SetEquals(new[] { "msg_old", "msg_compact", "msg_current" }));
        var retired = session.CaptureTranscriptInput();
        Assert.Empty(retired.Messages);
        Assert.Empty(retired.SelectedRegion.Messages);
        Assert.True(retired.RetiredOwnerIds.SetEquals(["msg_old", "msg_compact", "msg_current"]));
        Assert.Empty(beforeRevert.RetiredOwnerIds);
        Assert.Equal(new[] { "msg_compact", "msg_current" }, beforeRevert.Messages.Select(message => message.Id));
        Assert.Equal(TurnInlayCompactionRegionBodyStatus.Complete, beforeRevert.SelectedRegion.Status);
        await session.StartNewConversationAsync(deadline.Token);
        Assert.Empty(session.PhysicallyRetiredTranscriptOwnerIds);
    }

    private static Task UntilEvent(TurnInlayRuntimeSession session, NativeSessionFixture fixture, JsonObject envelope, CancellationToken token)
    {
        var type = envelope["type"]!.GetValue<string>();
        var count = session.ExportDiagnosticSnapshot().Events.Count(e => e.EventType == type);
        return NativeArtifactTests.UntilAsync(session, () => session.ExportDiagnosticSnapshot().Events.Count(e => e.EventType == type) > count,
            () => { fixture.Events.Send(envelope); return Task.CompletedTask; }, token);
    }

    internal static JsonObject Summary(string id, string text = "full summary") => new()
    {
        ["id"] = id, ["type"] = "compaction", ["status"] = "completed", ["reason"] = "manual",
        ["summary"] = text, ["time"] = new JsonObject { ["created"] = 10 },
    };

    internal static JsonObject Region(string id = "msg_compact", long seq = 10, string start = "msg_old", int count = 2) => new()
    {
        ["id"] = id, ["seq"] = seq, ["created"] = 10, ["startID"] = start,
        ["startCreated"] = 1, ["count"] = count, ["summaryPreview"] = "full summary",
    };

    internal static JsonObject Body(JsonObject region, params JsonObject[] entries) => new()
    {
        ["through"] = 30, ["region"] = region.DeepClone(), ["entries"] = new JsonArray(entries.Select(e => e.DeepClone()).ToArray()),
    };

    [Theory]
    [InlineData("duplicate-id")]
    [InlineData("conflicting-id")]
    [InlineData("duplicate-sequence")]
    [InlineData("missing-id")]
    [InlineData("missing-sequence")]
    [InlineData("future-sequence")]
    [InlineData("nonobject-entry")]
    [InlineData("not-array")]
    [InlineData("duplicate-region")]
    [InlineData("overflow-count")]
    [InlineData("negative-count")]
    public async Task MalformedTranscriptFailsBeforeAnyPublication(string defect)
    {
        using var fixture = new NativeSessionFixture();
        fixture.Transcript = NativeWire.Transcript(30, NativeWire.Entry(20, NativeWire.Assistant("msg_a", "original")));
        var entries = fixture.Transcript["current"]!.AsArray();
        switch (defect)
        {
            case "duplicate-id": entries.Add(entries[0]!.DeepClone()); break;
            case "conflicting-id": entries.Add(NativeWire.Entry(21, NativeWire.Assistant("msg_a", "conflict"))); break;
            case "duplicate-sequence": entries.Add(NativeWire.Entry(20, NativeWire.Assistant("msg_b", "other"))); break;
            case "missing-id": entries[0]!["message"]!.AsObject().Remove("id"); break;
            case "missing-sequence": entries[0]!.AsObject().Remove("seq"); break;
            case "future-sequence": entries[0]!["seq"] = 31; break;
            case "nonobject-entry": entries.Add(42); break;
            case "not-array": fixture.Transcript["current"] = new JsonObject(); break;
            case "duplicate-region": fixture.Transcript["regions"] = new JsonArray(Region(), Region()); break;
            default:
                var region = Region(); region["count"] = defect == "overflow-count" ? (long)int.MaxValue + 1 : -1;
                fixture.Transcript["regions"] = new JsonArray(region); break;
        }
        await using var session = fixture.Session();
        await Assert.ThrowsAsync<InvalidDataException>(() => session.InitializeAsync());
        Assert.Empty(session.Messages);
        Assert.Empty(session.TranscriptBaseline.Regions);
        Assert.Equal(TurnInlaySessionState.Faulted, session.State);
    }

    [Theory]
    [InlineData("duplicate")]
    [InlineData("count")]
    [InlineData("missing-summary")]
    [InlineData("failed-summary")]
    [InlineData("wrong-start")]
    [InlineData("future")]
    [InlineData("changed-sequence")]
    public async Task MalformedSelectedBodyNeverPublishesPartialHistory(string defect)
    {
        using var fixture = new NativeSessionFixture();
        var region = Region();
        fixture.Transcript = NativeWire.Transcript(30, NativeWire.Entry(10, Summary("msg_compact")));
        fixture.Transcript["regions"]!.AsArray().Add(region.DeepClone());
        fixture.SelectedBody = Body(region, NativeWire.Entry(1, NativeWire.Assistant("msg_old", "archived")), NativeWire.Entry(10, Summary("msg_compact")));
        var entries = fixture.SelectedBody["entries"]!.AsArray();
        switch (defect)
        {
            case "duplicate": entries.Add(entries[0]!.DeepClone()); break;
            case "count": entries.Insert(1, NativeWire.Entry(2, NativeWire.Assistant("msg_extra", "extra"))); break;
            case "missing-summary": entries.RemoveAt(1); break;
            case "failed-summary": entries[1]!["message"]!["status"] = "failed"; break;
            case "wrong-start": entries[0]!["message"]!["id"] = "msg_wrong"; break;
            case "future": fixture.SelectedBody["through"] = 9; break;
            case "changed-sequence": fixture.SelectedBody["region"]!["seq"] = 11; entries[1]!["seq"] = 11; break;
        }
        await using var session = fixture.Session();
        await session.InitializeAsync();
        session.AttachTranscriptPresentation(this);
        await session.SelectCompactionRegionAsync(Assert.Single(session.TranscriptBaseline.Regions));
        Assert.Equal(TurnInlayCompactionRegionBodyStatus.Error, session.SelectedCompactionRegion.Status);
        Assert.Empty(session.SelectedCompactionRegion.Messages);
        Assert.Equal("msg_compact", Assert.Single(session.Messages).Id);
    }

    [Theory]
    [InlineData("select")]
    [InlineData("collapse")]
    [InlineData("detach")]
    [InlineData("reset")]
    [InlineData("dispose")]
    public async Task HeldBodyCannotRestoreRetiredSelectionAndResetDisposeDrain(string operation)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        var a = Region();
        var b = Region("msg_second", 20, "msg_next"); b["precedingID"] = "msg_compact";
        fixture.Transcript = NativeWire.Transcript(30, NativeWire.Entry(20, Summary("msg_second", "second summary")));
        fixture.Transcript["regions"] = new JsonArray(a.DeepClone(), b.DeepClone());
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Override = async (path, _) =>
        {
            if (path.EndsWith("/transcript/msg_compact"))
            {
                entered.TrySetResult(); await release.Task.WaitAsync(deadline.Token);
                return new JsonObject { ["data"] = Body(a, NativeWire.Entry(1, NativeWire.Assistant("msg_old", "old")), NativeWire.Entry(10, Summary("msg_compact"))) };
            }
            if (path.EndsWith("/transcript/msg_second")) return new JsonObject { ["data"] = Body(b,
                NativeWire.Entry(10, Summary("msg_compact")), NativeWire.Entry(11, NativeWire.Assistant("msg_next", "new")), NativeWire.Entry(20, Summary("msg_second", "second summary"))) };
            return null;
        };
        await using var session = fixture.Session();
        await session.InitializeAsync(deadline.Token);
        Assert.DoesNotContain(fixture.Requests, r => r.Path.Contains("/transcript/"));
        session.AttachTranscriptPresentation(this);
        Assert.Throws<InvalidOperationException>(() => session.AttachTranscriptPresentation(new object()));
        var read = session.SelectCompactionRegionAsync(session.TranscriptBaseline.Regions[0], deadline.Token);
        await entered.Task.WaitAsync(deadline.Token);
        Task retire = operation switch
        {
            "select" => session.SelectCompactionRegionAsync(session.TranscriptBaseline.Regions[1], deadline.Token),
            "reset" => session.StartNewConversationAsync(deadline.Token),
            "dispose" => session.DisposeAsync().AsTask(),
            "detach" => Task.CompletedTask,
            _ => session.SelectCompactionRegionAsync(null, deadline.Token),
        };
        if (operation == "detach") session.DetachTranscriptPresentation(this);
        if (operation is "reset" or "dispose") Assert.False(retire.IsCompleted);
        release.TrySetResult();
        await Task.WhenAll(read, retire).WaitAsync(deadline.Token);
        await session.DrainPresentationAsync(deadline.Token);
        if (operation == "select")
        {
            Assert.Equal("msg_second", session.SelectedCompactionRegion.Descriptor!.MarkerId);
            Assert.Equal(new[] { "msg_next", "msg_second" }, session.SelectedCompactionRegion.Messages.Select(m => m.Id));
            Assert.Equal("msg_compact", session.SelectedCompactionRegion.PrecedingSummaryRow!.Message.Id);
            Assert.All(session.SelectedCompactionRegion.Messages, m => Assert.Equal(TurnInlayMessageActionAvailability.Copy, m.AvailableActions));
        }
        else Assert.Equal(TurnInlayCompactionRegionBodyStatus.None, session.SelectedCompactionRegion.Status);
        if (operation == "reset") Assert.Empty(session.Messages);
        else Assert.Equal("msg_second", Assert.Single(session.Messages).Id);
    }
}
