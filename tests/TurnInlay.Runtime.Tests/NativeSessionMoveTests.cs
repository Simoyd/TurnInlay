using System.Text.Json.Nodes;

namespace TurnInlay.Runtime.Tests;

public sealed class NativeSessionMoveTests
{
    [Fact]
    public async Task MoveTriggeredCatalogReadCannotBlockReturnMoveOrFaultItsSuccessor()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        await using var session = fixture.Session();
        await session.InitializeAsync(deadline.Token);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Override = async (path, body) =>
        {
            if (path == "/api/provider" && !entered.Task.IsCompleted)
            {
                entered.TrySetResult();
                await release.Task.WaitAsync(deadline.Token);
                throw new HttpRequestException("Retired worktree catalog failed.");
            }
            return path.EndsWith("/prompt") ? new JsonObject { ["data"] = new JsonObject
            {
                ["id"] = body!["id"]!.DeepClone(), ["sessionID"] = NativeWire.Session, ["type"] = "user",
                ["delivery"] = body["delivery"]!.DeepClone(), ["payload"] = new JsonObject { ["text"] = body["text"]!.DeepClone() },
                ["time"] = new JsonObject { ["created"] = 1 },
            } } : null;
        };
        fixture.Events.Send(Move("/retired-worktree", 1));
        await entered.Task.WaitAsync(deadline.Token);
        try
        {
            await NativeArtifactTests.UntilAsync(session, () => session.Title == "returned to root", () =>
            {
                fixture.Events.Send(Move(NativeWire.Directory, 2));
                fixture.Events.Send(NativeWire.Event("session.renamed", new() { ["sessionID"] = NativeWire.Session, ["title"] = "returned to root" }, 3));
                return Task.CompletedTask;
            }, deadline.Token);
        }
        finally { release.TrySetResult(); }
        await NativeArtifactTests.UntilAsync(session, () => fixture.Requests.Count(r => r.Path == "/api/command"
            && System.Web.HttpUtility.ParseQueryString(r.Query)["location[directory]"] == NativeWire.Directory) == 2,
            () => Task.CompletedTask, deadline.Token);
        await session.SubmitAsync("continue at root", deadline.Token);
        Assert.Equal(TurnInlaySessionState.Ready, session.State);
        Assert.Null(session.LastError);
    }

    private static JsonObject Move(string directory, long sequence) => NativeWire.Event("session.moved", new()
    {
        ["sessionID"] = NativeWire.Session, ["location"] = new JsonObject { ["directory"] = directory },
        ["projectID"] = "global", ["subpath"] = "",
    }, sequence, directory: null);

    [Fact]
    public async Task ConversationFollowsWorktreeMovesAndReturnsWhileKeepingItsRootWorkspace()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        await using var session = fixture.Session();
        await session.InitializeAsync(deadline.Token);
        Assert.Equal(NativeWire.Directory, ((ITurnInlaySession)session).ExecutionDirectory);
        long sequence = 0;
        foreach (var destination in new[] { "/native-worktree-one", NativeWire.Directory, "/native-worktree-two" })
        {
            fixture.Transcript["session"]!["location"]!["directory"] = destination;
            await NativeArtifactTests.UntilAsync(session, () => session.Title == destination && fixture.Requests.Any(r => r.Path == "/api/command"
                && System.Web.HttpUtility.ParseQueryString(r.Query)["location[directory]"] == destination), () =>
            {
                fixture.Events.Send(Move(destination, ++sequence));
                // Queue immediately: a slow consumer must not lose the first destination event.
                fixture.Events.Send(NativeWire.Event("session.renamed", new()
                {
                    ["sessionID"] = NativeWire.Session, ["title"] = destination,
                }, ++sequence, directory: destination));
                return Task.CompletedTask;
            }, deadline.Token);
            Assert.Equal(NativeWire.Session, session.SessionId);
            Assert.Equal(destination, ((ITurnInlaySession)session).ExecutionDirectory);
            Assert.Equal(TurnInlaySessionState.Ready, session.State);
            Assert.Null(session.LastError);
            Assert.Equal(NativeWire.Directory, (await session.ExportSnapshotAsync(deadline.Token)).WorkspacePath);
            Assert.Contains(fixture.Requests, r => r.Path == "/api/command"
                && System.Web.HttpUtility.ParseQueryString(r.Query)["location[directory]"] == destination);
            await session.SearchFilesAsync("fixture", cancellationToken: deadline.Token);
            Assert.Equal(destination, System.Web.HttpUtility.ParseQueryString(fixture.Requests.Last(r => r.Path == "/api/fs/find").Query)["location[directory]"]);
        }
        await session.StartNewConversationAsync(deadline.Token);
        await session.SearchFilesAsync("fresh root", cancellationToken: deadline.Token);
        Assert.Empty(session.SessionId);
        Assert.Equal(NativeWire.Directory, session.ExecutionDirectory);
        Assert.Equal(NativeWire.Directory, System.Web.HttpUtility.ParseQueryString(fixture.Requests.Last(r => r.Path == "/api/fs/find").Query)["location[directory]"]);
        Assert.All(fixture.Requests, request => Assert.Null(request.Directory));
    }

    [Fact]
    public async Task NewerBaselinePlacementSurvivesBufferedMovesAndLocationShutdowns()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        fixture.Transcript = NativeWire.Transcript(10);
        fixture.Transcript["session"]!["location"]!["directory"] = "/latest-worktree";
        fixture.Override = (path, _) =>
        {
            if (path.EndsWith("/transcript"))
            {
                fixture.Events.Send(Move("/earlier-worktree", 5));
                fixture.Events.Send(NativeWire.Event("location.shutdown", new(), directory: NativeWire.Directory));
                fixture.Events.Send(NativeWire.Event("location.shutdown", new(), directory: "/latest-worktree"));
                return Task.FromResult<JsonNode?>(new JsonObject { ["data"] = fixture.Transcript.DeepClone() });
            }
            return Task.FromResult<JsonNode?>(null);
        };
        await using var session = fixture.Session();
        await session.InitializeAsync(deadline.Token);
        await session.SearchFilesAsync("where", cancellationToken: deadline.Token);
        Assert.Equal("/latest-worktree", session.ExecutionDirectory);
        Assert.Equal("/latest-worktree", System.Web.HttpUtility.ParseQueryString(fixture.Requests.Last(r => r.Path == "/api/fs/find").Query)["location[directory]"]);
        Assert.Equal(TurnInlaySessionState.Ready, session.State);
        var before = session.ExportDiagnosticSnapshot().Events.Last().Sequence;
        await NativeArtifactTests.UntilAsync(session,
            () => session.ExportDiagnosticSnapshot().Events.Any(e => e.Sequence > before && e.EventType == "location.shutdown"), () =>
            {
                fixture.Events.Send(NativeWire.Event("location.shutdown", new(), directory: "/latest-worktree"));
                return Task.CompletedTask;
            }, deadline.Token);
        await session.SearchFilesAsync("after eviction", cancellationToken: deadline.Token);
        Assert.Equal("/latest-worktree", System.Web.HttpUtility.ParseQueryString(fixture.Requests.Last(r => r.Path == "/api/fs/find").Query)["location[directory]"]);
        Assert.Equal(TurnInlaySessionState.Ready, session.State);
        Assert.Null(session.LastError);
    }

    [Theory]
    [InlineData("missing-durable")]
    [InlineData("missing-location")]
    [InlineData("missing-project")]
    public async Task MalformedMoveFailsClosed(string malformed)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        await using var session = fixture.Session();
        await session.InitializeAsync(deadline.Token);
        var move = Move("/worktree", 1);
        if (malformed == "missing-durable") move.Remove("durable");
        if (malformed == "missing-location") move["data"]!.AsObject().Remove("location");
        if (malformed == "missing-project") move["data"]!.AsObject().Remove("projectID");
        var faulted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        session.Changed += (_, _) => { if (session.State == TurnInlaySessionState.Faulted) faulted.TrySetResult(); };
        fixture.Events.Send(move);
        await faulted.Task.WaitAsync(deadline.Token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.SubmitAsync("must not dispatch", deadline.Token));
        Assert.DoesNotContain(fixture.Requests, request => request.Path.EndsWith("/prompt"));
    }

    [Fact]
    public async Task AutosaveAndImportReopenMovedIdentityAndNewClearsTheRootReference()
    {
        var root = Path.Combine(Path.GetTempPath(), "native-moved-reference-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var fixture = new NativeSessionFixture();
            fixture.Transcript["session"]!["location"]!["directory"] = "/moved-while-detached";
            await using var session = fixture.Session(storageRoot: root, persistence: new() { Enabled = true, AutosaveEnabled = true });
            await session.InitializeAsync();
            var snapshot = await session.ExportSnapshotAsync();
            Assert.Equal("/moved-while-detached", session.ExecutionDirectory);
            Assert.Equal(NativeWire.Directory, snapshot.WorkspacePath);
            var reference = Assert.Single(Directory.GetFiles(root, "*.json", SearchOption.AllDirectories));
            Assert.DoesNotContain("/moved-while-detached", await File.ReadAllTextAsync(reference));
            using var restoredFixture = new NativeSessionFixture();
            restoredFixture.Transcript = fixture.Transcript.DeepClone().AsObject();
            await using var restored = restoredFixture.Session(new()
            {
                WorkspacePath = NativeWire.Directory, ServerEndpoint = new("http://127.0.0.1:1234"),
                RestoreLatestAutosaveOnStart = true, CreateSessionOnStart = false,
            }, root, new() { Enabled = true, AutosaveEnabled = true });
            await restored.InitializeAsync();
            Assert.Equal(NativeWire.Session, restored.SessionId);
            Assert.Equal("/moved-while-detached", restored.ExecutionDirectory);
            await restored.SearchFilesAsync("after reopen");
            Assert.Equal("/moved-while-detached", System.Web.HttpUtility.ParseQueryString(restoredFixture.Requests.Last(r => r.Path == "/api/fs/find").Query)["location[directory]"]);
            await restored.StartNewConversationAsync();
            Assert.Equal(NativeWire.Directory, restored.ExecutionDirectory);
            Assert.False(File.Exists(reference));
            await restored.ImportSnapshotAsync(snapshot);
            Assert.Equal("/moved-while-detached", restored.ExecutionDirectory);
            Assert.Equal(reference, Assert.Single(Directory.GetFiles(root, "*.json", SearchOption.AllDirectories)));
            await restored.SearchFilesAsync("after import");
            Assert.Equal("/moved-while-detached", System.Web.HttpUtility.ParseQueryString(restoredFixture.Requests.Last(r => r.Path == "/api/fs/find").Query)["location[directory]"]);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HeldCatalogReadCannotMixOrPublishOldLocationAfterMove(bool removedOldDirectory)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        await using var session = fixture.Session();
        await session.InitializeAsync(deadline.Token);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Override = async (path, _) =>
        {
            if (path == "/api/provider" && !entered.Task.IsCompleted)
            {
                entered.TrySetResult();
                await release.Task.WaitAsync(deadline.Token);
                if (removedOldDirectory) throw new HttpRequestException("Former fixture directory was removed.");
            }
            return null;
        };
        fixture.Events.Send(NativeWire.Event("provider.updated", new()));
        await entered.Task.WaitAsync(deadline.Token);
        var previousRequests = fixture.Requests.Count;
        try
        {
            await NativeArtifactTests.UntilAsync(session, () => session.ExportDiagnosticSnapshot().Events.Any(e => e.EventType == "session.moved"), () =>
            {
                fixture.Events.Send(Move("/new-catalog", 1));
                return Task.CompletedTask;
            }, deadline.Token);
        }
        finally { release.TrySetResult(); }
        await NativeArtifactTests.UntilAsync(session, () => fixture.Requests.Skip(previousRequests).Any(r => r.Path == "/api/command"
                && System.Web.HttpUtility.ParseQueryString(r.Query)["location[directory]"] == "/new-catalog"), () => Task.CompletedTask, deadline.Token);
        Assert.Equal(TurnInlaySessionState.Ready, session.State);
        var catalogCalls = fixture.Requests.Where(r => r.Path is "/api/provider" or "/api/model" or "/api/model/default" or "/api/agent" or "/api/command").TakeLast(10).ToArray();
        Assert.All(catalogCalls.Take(5), r => Assert.Equal(NativeWire.Directory, System.Web.HttpUtility.ParseQueryString(r.Query)["location[directory]"]));
        Assert.All(catalogCalls.Skip(5), r => Assert.Equal("/new-catalog", System.Web.HttpUtility.ParseQueryString(r.Query)["location[directory]"]));
    }
}
