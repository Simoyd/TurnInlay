using System.Text.Json.Nodes;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class NativeSessionTests
{
    [Fact]
    public async Task RetiredSharingActionsAreRejectedBeforeHttp()
    {
        using var fixture = new NativeSessionFixture();
        await using var session = fixture.Session();
        await session.InitializeAsync();
        var requests = fixture.Requests.Count;
        foreach (var action in new[] { OpenCodeRuntimeActionKind.Share, OpenCodeRuntimeActionKind.Unshare })
        {
            Assert.DoesNotContain(session.Capabilities.RuntimeActions, option => option.Kind == action);
            await Assert.ThrowsAsync<NotSupportedException>(() => session.ExecuteRuntimeActionAsync(action));
            Assert.Equal(requests, fixture.Requests.Count);
        }
    }

    [Fact]
    public async Task SubscribeBeforeBaselineReconcilesCoveredAndNewerEventsAtomically()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        fixture.Transcript = NativeWire.Transcript(5, NativeWire.Entry(1, NativeWire.Assistant("msg_a", "canonical")));
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Override = async (path, _) =>
        {
            if (!path.EndsWith("/transcript", StringComparison.Ordinal)) return null;
            entered.TrySetResult();
            await release.Task.WaitAsync(deadline.Token);
            return new JsonObject { ["data"] = fixture.Transcript.DeepClone() };
        };
        await using var session = fixture.Session();
        var initialize = session.InitializeAsync(deadline.Token);
        await entered.Task.WaitAsync(deadline.Token);
        var data = NativeWire.Data("msg_a"); data["ordinal"] = 0; data["text"] = "canonical";
        fixture.Events.Send(NativeWire.Event("session.text.ended", data, 5));
        data.Remove("text"); data["delta"] = "covered fragment";
        fixture.Events.Send(NativeWire.Event("session.text.delta", data));
        await NativeArtifactTests.UntilAsync(session, () => session.Title == "after baseline", async () =>
        {
            fixture.Events.Send(NativeWire.Event("session.renamed", new() { ["sessionID"] = NativeWire.Session, ["title"] = "after baseline" }, 6));
            release.TrySetResult();
            await initialize;
        }, deadline.Token);
        Assert.Equal("canonical", Assert.Single(NativeArtifactTests.Texts(session.Messages)));
        Assert.Equal(OpenCodeSessionState.Ready, session.State);
    }

    [Theory]
    [InlineData("stage")]
    [InlineData("clear")]
    [InlineData("visible")]
    public async Task MalformedSuccessfulContextResponseFailsClosed(string operation)
    {
        using var fixture = new NativeSessionFixture();
        fixture.Override = (path, _) => Task.FromResult<JsonNode?>(path.EndsWith("-context", StringComparison.Ordinal)
            ? new JsonObject { ["data"] = new JsonObject() } : null);
        await using var session = fixture.Session();
        await session.InitializeAsync();
        await Assert.ThrowsAsync<IOException>(() => operation switch
        {
            "stage" => session.StageContextAsync(new("private")),
            "clear" => session.ClearStagedContextAsync(),
            _ => session.AppendVisibleContextAsync(new("visible")),
        });
        Assert.Equal(OpenCodeSessionState.Faulted, session.State);
        Assert.Empty(session.Messages);
        Assert.Single(fixture.Requests, r => r.Path.EndsWith("-context", StringComparison.Ordinal));
    }

    [Fact]
    public async Task SnapshotImportRejectsLegacySchemaBeforeAnyNativeRequest()
    {
        using var fixture = new NativeSessionFixture();
        await using var session = fixture.Session();
        await session.InitializeAsync();
        var snapshot = await session.ExportSnapshotAsync();
        var requests = fixture.Requests.Count;
        await Assert.ThrowsAsync<InvalidDataException>(() => session.ImportSnapshotAsync(snapshot with { SchemaVersion = 2 }));
        Assert.Equal(requests, fixture.Requests.Count);
    }

    [Fact]
    public async Task NativeCatalogSelectsDefaultWithoutRetainingProviderSettings()
    {
        using var fixture = new NativeSessionFixture();
        await using var session = fixture.Session();
        await session.InitializeAsync();
        Assert.Equal(new OpenCodeModelSelection("fixture", "model"), session.Capabilities.CurrentModel);
        Assert.Equal("build", Assert.Single(session.Capabilities.AvailableAgents).Name);
        Assert.DoesNotContain("PRIVATE_FIXTURE", System.Text.Json.JsonSerializer.Serialize(session.Capabilities));
        await session.SetModelAsync(new("fixture", "model"));
        await session.SetAgentAsync("build");
        Assert.Equal("build", session.Capabilities.CurrentAgent);
        Assert.Contains(fixture.Requests, r => r.Path.EndsWith("/model") && r.Method == "POST" && r.Body?["model"]?["id"]?.ToString() == "model");
        await Assert.ThrowsAsync<ArgumentException>(() => session.SetModelAsync(new("unknown", "model")));
    }

    [Fact]
    public async Task NativeStopInterruptsWithoutResumeThenCancelsEveryPendingInboxItem()
    {
        using var fixture = new NativeSessionFixture();
        fixture.Inbox.Add(NativeWire.Json("""{"id":"msg_one","sessionID":"ses_fixture","type":"user","delivery":"queue","payload":{"text":"one"},"time":{"created":1}}"""));
        fixture.Inbox.Add(NativeWire.Json("""{"id":"msg_two","sessionID":"ses_fixture","type":"user","delivery":"steer","payload":{"text":"two"},"time":{"created":2}}"""));
        await using var session = fixture.Session();
        await session.InitializeAsync();
        await session.CancelAsync();
        var calls = fixture.Requests.Where(r => r.Path.Contains("/interrupt") || r.Path.Contains("/inbox")).ToArray();
        Assert.Equal(new[] { "POST", "GET", "DELETE", "DELETE" }, calls.Select(r => r.Method));
        Assert.Equal("?resume=false", calls[0].Query);
        Assert.Equal(new[] { "/api/session/ses_fixture/inbox/msg_one", "/api/session/ses_fixture/inbox/msg_two" }, calls.Skip(2).Select(r => r.Path));
    }

    [Fact]
    public async Task MalformedSuccessfulPromptAdmissionFailsClosedWithoutRetry()
    {
        using var fixture = new NativeSessionFixture();
        fixture.Override = (path, _) => Task.FromResult<JsonNode?>(path.EndsWith("/prompt") ? new JsonObject() : null);
        await using var session = fixture.Session();
        await session.InitializeAsync();
        await Assert.ThrowsAsync<IOException>(() => session.SubmitAsync("fixture prompt"));
        Assert.Equal(OpenCodeSessionState.Faulted, session.State);
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.SubmitAsync("do not retry"));
        Assert.Single(fixture.Requests, r => r.Path.EndsWith("/prompt"));
    }

    [Fact]
    public async Task BaselineMustBelongToExactAttachedSessionEvenInSameWorkspace()
    {
        using var fixture = new NativeSessionFixture();
        fixture.Transcript["session"]!["id"] = "ses_other";
        await using var session = fixture.Session();
        await Assert.ThrowsAsync<InvalidDataException>(() => session.InitializeAsync());
        Assert.Equal(OpenCodeSessionState.Faulted, session.State);
        Assert.Empty(session.Messages);
    }

    [Fact]
    public async Task RevertCommitCoveredByRefreshedWatermarkStillPhysicallyRetiresOwners()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        fixture.Transcript = NativeWire.Transcript(3,
            NativeWire.Entry(1, NativeWire.Json("""{"id":"msg_user","type":"user","text":"fixture","time":{"created":1}}""")),
            NativeWire.Entry(2, NativeWire.Assistant("msg_answer", "answer")));
        await using var session = fixture.Session();
        await session.InitializeAsync(deadline.Token);
        // The staged-boundary refresh already observes the later committed sequence.
        fixture.Transcript = NativeWire.Transcript(5);
        await NativeArtifactTests.UntilAsync(session, () => session.Messages.Count == 0, () =>
        {
            fixture.Events.Send(NativeWire.Event("session.revert.staged", new() { ["sessionID"] = NativeWire.Session,
                ["revert"] = new JsonObject { ["messageID"] = "msg_user", ["files"] = new JsonArray() } }, 4));
            return Task.CompletedTask;
        }, deadline.Token);
        await NativeArtifactTests.UntilAsync(session, () => session.ExportDiagnosticSnapshot().Events.Any(e => e.EventType == "session.revert.committed"), () =>
        {
            fixture.Events.Send(NativeWire.Event("session.revert.committed", new() { ["sessionID"] = NativeWire.Session, ["to"] = "msg_user" }, 5));
            return Task.CompletedTask;
        }, deadline.Token);
        Assert.Contains("msg_user", session.PhysicallyRetiredTranscriptOwnerIds);
        Assert.Contains("msg_answer", session.PhysicallyRetiredTranscriptOwnerIds);
    }

    [Fact]
    public async Task DelayedShellCompletionUpdatesSelectedOwnerWithoutResurrectingCurrentRow()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        var region = NativeWire.Json("""{"id":"msg_compact","seq":10,"created":10,"startID":"msg_shell","startCreated":1,"count":2,"summaryPreview":"summary"}""");
        fixture.Transcript = NativeWire.Transcript(10, NativeWire.Entry(10, NativeHistoryTests.Summary("msg_compact")));
        ((JsonArray)fixture.Transcript["regions"]!).Add(region.DeepClone());
        fixture.SelectedBody = new JsonObject { ["through"] = 10, ["region"] = region, ["entries"] = new JsonArray(
            NativeWire.Entry(1, NativeWire.Json("""{"id":"msg_shell","type":"shell","shellID":"sh_old","command":"fixture","status":"running","time":{"created":1}}""")),
            NativeWire.Entry(10, NativeHistoryTests.Summary("msg_compact"))) };
        await using var session = fixture.Session();
        await session.InitializeAsync(deadline.Token);
        var owner = new object(); session.AttachTranscriptPresentation(owner);
        await session.SelectCompactionRegionAsync(Assert.Single(session.TranscriptBaseline.Regions), deadline.Token);
        await NativeArtifactTests.UntilAsync(session, () => session.ExportDiagnosticSnapshot().Events.Any(e => e.EventType == "session.shell.ended"), () =>
        {
            var data = NativeWire.Data();
            data["shell"] = NativeWire.Json("""{"id":"sh_old","command":"fixture","status":"exited","exit":0,"cwd":"/native-fixture","shell":"/bin/sh","file":"/native-fixture/output","metadata":{},"time":{"started":1,"completed":2}}""");
            data["output"] = NativeWire.Json("""{"output":"finished archived shell","cursor":23,"size":23,"truncated":false}""");
            fixture.Events.Send(NativeWire.Event("session.shell.ended", data, 11));
            return Task.CompletedTask;
        }, deadline.Token);
        Assert.Equal("msg_compact", Assert.Single(session.Messages).Id);
        var shell = Assert.Single(session.SelectedCompactionRegion.Messages.SelectMany(m => m.Parts.OfType<OpenCodeToolMessagePart>()));
        Assert.Equal("finished archived shell", shell.Summary);
        Assert.Equal(OpenCodeToolStatus.Completed, shell.Status);
        session.DetachTranscriptPresentation(owner);
    }
}
