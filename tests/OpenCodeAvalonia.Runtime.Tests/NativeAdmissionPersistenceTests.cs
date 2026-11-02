using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class NativeAdmissionPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StopRejectsMalformedInterruptOrForeignInboxWithoutBlindCancellation(bool malformedInterrupt)
    {
        using var fixture = new NativeSessionFixture();
        fixture.Override = (path, _) => Task.FromResult<JsonNode?>(malformedInterrupt && path.EndsWith("/interrupt") ? new JsonObject() : null);
        fixture.Inbox.Add(NativeWire.Json("""{"id":"msg_other","sessionID":"ses_other","type":"user","delivery":"queue","payload":{"text":"other"},"time":{"created":1}}"""));
        await using var session = fixture.Session();
        await session.InitializeAsync();
        await Assert.ThrowsAsync<InvalidDataException>(() => session.CancelAsync());
        Assert.DoesNotContain(fixture.Requests, request => request.Method == "DELETE");
        Assert.Single(fixture.Requests, request => request.Path.EndsWith("/interrupt"));
    }

    [Fact]
    public async Task StorageFailureIsReportedWithoutTemporaryReferenceOrBodyLeak()
    {
        var root = Path.Combine(Path.GetTempPath(), "native-storage-failure-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var file = Path.Combine(root, "not-a-directory");
        await File.WriteAllTextAsync(file, "test-owned storage obstruction");
        try
        {
            using var fixture = new NativeSessionFixture();
            fixture.Transcript = NativeWire.Transcript(2, NativeWire.Entry(1, NativeWire.Assistant("msg_a", "private body")));
            await using var session = fixture.Session(Configuration(), file, new() { Enabled = true, AutosaveEnabled = true });
            await Assert.ThrowsAnyAsync<IOException>(() => session.InitializeAsync());
            Assert.Equal(OpenCodeSessionState.Faulted, session.State);
            Assert.DoesNotContain("private body", session.LastError ?? "");
            Assert.Equal(new[] { file }, Directory.GetFiles(root, "*", SearchOption.AllDirectories));
            await session.DisposeAsync();
            Assert.Equal(OpenCodeSessionState.Disposed, session.State);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task DisposeCancelsInFlightImportWithoutPublishingItsStaleBaseline()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        await using var session = fixture.Session();
        await session.InitializeAsync(deadline.Token);
        var snapshot = await session.ExportSnapshotAsync(deadline.Token);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Override = async (path, _) =>
        {
            if (!path.EndsWith("/transcript")) return null;
            entered.TrySetResult(); await release.Task.WaitAsync(deadline.Token);
            return new JsonObject { ["data"] = NativeWire.Transcript(3, NativeWire.Entry(2, NativeWire.Assistant("msg_stale", "stale private body"))) };
        };
        var import = session.ImportSnapshotAsync(snapshot, deadline.Token);
        await entered.Task.WaitAsync(deadline.Token);
        var dispose = session.DisposeAsync().AsTask();
        release.TrySetResult();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => import);
        await dispose.WaitAsync(deadline.Token);
        Assert.Equal(OpenCodeSessionState.Disposed, session.State);
        Assert.True(fixture.Events.IsDisposed);
        Assert.DoesNotContain("stale private body", NativeArtifactTests.Texts(session.Messages));
    }

    private static OpenCodeRuntimeConfiguration Configuration(string? id = NativeWire.Session) => new()
    {
        WorkspacePath = NativeWire.Directory, ServerEndpoint = new("http://127.0.0.1:1234"),
        ExistingSessionId = id, RestoreLatestAutosaveOnStart = true, CreateSessionOnStart = false,
    };

    [Fact]
    public async Task SameTextAdmissionsHaveDistinctIdsAndSpecificDeliveryAndCancellation()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        long sequence = 0;
        fixture.Override = (path, body) =>
        {
            if (path.EndsWith("/prompt"))
            {
                var item = new JsonObject { ["id"] = body!["id"]!.DeepClone(), ["sessionID"] = NativeWire.Session, ["type"] = "user",
                    ["delivery"] = body["delivery"]!.DeepClone(), ["payload"] = new JsonObject { ["text"] = body["text"]!.DeepClone() }, ["time"] = new JsonObject { ["created"] = 1 } };
                fixture.Events.Send(NativeWire.Event("session.inbox.enqueued", new() { ["sessionID"] = NativeWire.Session, ["inboxID"] = item["id"]!.DeepClone(), ["item"] = item.DeepClone() }, ++sequence));
                return Task.FromResult<JsonNode?>(new JsonObject { ["data"] = item });
            }
            if (path.Contains("/inbox/"))
            {
                fixture.Events.Send(NativeWire.Event(body is null ? "session.inbox.cancelled" : "session.inbox.delivery.changed", new()
                { ["sessionID"] = NativeWire.Session, ["inboxID"] = path.Split('/')[^1], ["delivery"] = body?["delivery"]?.DeepClone() }, ++sequence));
                return Task.FromResult<JsonNode?>(null);
            }
            return Task.FromResult<JsonNode?>(null);
        };
        await using var session = fixture.Session();
        await session.InitializeAsync(deadline.Token);
        await NativeArtifactTests.UntilAsync(session, () => session.PendingInputs.Count == 2, async () =>
        {
            await session.SubmitAsync(new OpenCodePromptSubmission("identical", []) { Delivery = OpenCodePromptDelivery.Queue }, deadline.Token);
            await session.SubmitActiveRunPromptAsync(new("identical", []) { Delivery = OpenCodePromptDelivery.Steer }, deadline.Token);
        }, deadline.Token);
        var ids = session.PendingInputs.Select(p => p.Id).ToArray();
        Assert.NotEqual(ids[0], ids[1]);
        Assert.Equal(OpenCodePromptDelivery.Queue, session.PendingInputs[0].Delivery);
        Assert.Equal(OpenCodePromptDelivery.Steer, session.PendingInputs[1].Delivery);
        await NativeArtifactTests.UntilAsync(session, () => session.PendingInputs.All(p => p.Delivery == OpenCodePromptDelivery.Steer),
            () => session.SetPendingInputDeliveryAsync(ids[0], OpenCodePromptDelivery.Steer, deadline.Token), deadline.Token);
        await NativeArtifactTests.UntilAsync(session, () => session.PendingInputs.Count == 1,
            () => session.CancelPendingInputAsync(ids[1], deadline.Token), deadline.Token);
        Assert.Equal(ids[0], Assert.Single(session.PendingInputs).Id);
        Assert.Equal(ids[0], Assert.Single(session.Messages).Id);
        Assert.Equal(2, fixture.Requests.Count(r => r.Path.EndsWith("/prompt")));
        Assert.Empty(session.Messages.Where(m => m.Role == OpenCodeMessageRole.Assistant));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RejectedOrUncertainAdmissionIsNotRetriedOrPublishedAsSuccess(bool uncertain)
    {
        using var fixture = new NativeSessionFixture();
        fixture.Override = (path, _) => path.EndsWith("/prompt")
            ? throw new HttpRequestException("synthetic transport failure", null, uncertain ? null : HttpStatusCode.BadRequest)
            : Task.FromResult<JsonNode?>(null);
        await using var session = fixture.Session();
        await session.InitializeAsync();
        if (uncertain) await Assert.ThrowsAsync<IOException>(() => session.SubmitAsync("private failed prompt"));
        else await Assert.ThrowsAsync<HttpRequestException>(() => session.SubmitAsync("private failed prompt"));
        Assert.Empty(session.Messages);
        Assert.Empty(session.PendingInputs);
        Assert.Single(fixture.Requests, r => r.Path.EndsWith("/prompt"));
        Assert.Equal(uncertain ? OpenCodeSessionState.Faulted : OpenCodeSessionState.Ready, session.State);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task AutosaveRequiresBothHostOptInsAndRemainsBodyFree(bool enabled, bool autosave)
    {
        var root = Path.Combine(Path.GetTempPath(), "native-reference-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var fixture = new NativeSessionFixture();
            fixture.Transcript = NativeWire.Transcript(2, NativeWire.Entry(1, NativeWire.Assistant("msg_a", "private transcript body")));
            await using var session = fixture.Session(Configuration(), root, new() { Enabled = enabled, AutosaveEnabled = autosave });
            await session.InitializeAsync();
            var snapshot = await session.ExportSnapshotAsync();
            Assert.Equal(3, snapshot.SchemaVersion);
            Assert.Empty(snapshot.CheckpointReferences);
            Assert.Null(snapshot.TranscriptPresentationState);
            Assert.DoesNotContain("private transcript body", JsonSerializer.Serialize(snapshot));
            if (enabled && autosave)
            {
                var path = Assert.Single(Directory.GetFiles(root, "*.json", SearchOption.AllDirectories));
                Assert.DoesNotContain("private transcript body", await File.ReadAllTextAsync(path));
                using var restoredFixture = new NativeSessionFixture();
                await using var restored = restoredFixture.Session(Configuration(null), root, new() { Enabled = true, AutosaveEnabled = true });
                await restored.InitializeAsync();
                Assert.Equal(NativeWire.Session, restored.SessionId);
                // Explicit identity is authoritative even when the reference file is unreadable.
                await File.WriteAllTextAsync(path, "invalid autosave");
                using var explicitFixture = new NativeSessionFixture();
                await using var explicitSession = explicitFixture.Session(Configuration(), root, new() { Enabled = true, AutosaveEnabled = true });
                await explicitSession.InitializeAsync();
                Assert.Equal(NativeWire.Session, explicitSession.SessionId);
                await explicitSession.StartNewConversationAsync();
                Assert.False(File.Exists(path));
            }
            else Assert.False(Directory.Exists(root));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public async Task SchemaThreeImportLoadsAuthorityAndRejectsForeignWorkspaceBeforeHttp()
    {
        using var fixture = new NativeSessionFixture();
        await using var session = fixture.Session();
        await session.InitializeAsync();
        var snapshot = await session.ExportSnapshotAsync();
        fixture.Transcript = NativeWire.Transcript(2, NativeWire.Entry(1, NativeWire.Assistant("msg_fresh", "fresh authority")));
        await session.StartNewConversationAsync();
        await session.ImportSnapshotAsync(snapshot);
        Assert.Equal("fresh authority", Assert.Single(NativeArtifactTests.Texts(session.Messages)));
        var requests = fixture.Requests.Count;
        await Assert.ThrowsAsync<InvalidDataException>(() => session.ImportSnapshotAsync(snapshot with { WorkspacePath = "/foreign" }));
        Assert.Equal(requests, fixture.Requests.Count);
        await session.DisposeAsync();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => session.ExportSnapshotAsync());
        await Assert.ThrowsAsync<ObjectDisposedException>(() => session.ImportSnapshotAsync(snapshot));
    }

    [Fact]
    public async Task RetryIsAvailableOnlyOnLastFailedUserTurnAndRetiresOnNewExecution()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        fixture.Transcript = NativeWire.Transcript(3,
            NativeWire.Entry(1, NativeWire.Json("""{"id":"msg_user","type":"user","text":"fixture","time":{"created":1}}""")),
            NativeWire.Entry(2, NativeWire.Assistant("msg_answer", "partial")),
            NativeWire.Entry(3, NativeWire.Json("""{"id":"msg_idle","type":"idle","outcome":"failed","time":{"created":2},"error":{"type":"unknown","message":"fixture failure"}}""")));
        await using var session = fixture.Session();
        await session.InitializeAsync(deadline.Token);
        Assert.Equal("msg_user", Assert.Single(session.Messages.Where(m => m.AvailableActions.HasFlag(OpenCodeMessageActionAvailability.Retry))).Id);
        Assert.Equal("fixture failure", session.Messages.Single(message => message.Id == "msg_idle").Metadata.Failure?.Reason);
        await NativeArtifactTests.UntilAsync(session, () => session.State == OpenCodeSessionState.Running, () =>
        { fixture.Events.Send(NativeWire.Event("session.execution.started", NativeWire.Data(), directory: null)); return Task.CompletedTask; }, deadline.Token);
        Assert.DoesNotContain(session.Messages, m => m.AvailableActions.HasFlag(OpenCodeMessageActionAvailability.Retry));
    }
}
