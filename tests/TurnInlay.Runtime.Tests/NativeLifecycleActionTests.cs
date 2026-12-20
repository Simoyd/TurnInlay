using System.Text.Json.Nodes;

namespace TurnInlay.Runtime.Tests;

public sealed class NativeLifecycleActionTests
{
    [Theory]
    [InlineData(TurnInlayRuntimeAcquisitionKind.BuiltInCurrentRid)]
    [InlineData(TurnInlayRuntimeAcquisitionKind.ManagedWsl)]
    [InlineData(TurnInlayRuntimeAcquisitionKind.ExternalEndpoint)]
    public async Task LocationShutdownPreservesSessionAndAllowsAgentSelectionAndPromptWithoutReconnect(TurnInlayRuntimeAcquisitionKind kind)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        fixture.Transcript = NativeWire.Transcript(1, NativeWire.Entry(1, NativeWire.Assistant("msg_existing", "retained history")));
        fixture.Override = (path, body) => Task.FromResult<JsonNode?>(path.EndsWith("/prompt")
            ? new JsonObject { ["data"] = new JsonObject
            {
                ["id"] = body!["id"]!.DeepClone(), ["sessionID"] = NativeWire.Session, ["type"] = "user",
                ["delivery"] = body["delivery"]!.DeepClone(), ["payload"] = new JsonObject { ["text"] = body["text"]!.DeepClone() },
                ["time"] = new JsonObject { ["created"] = 1 },
            } } : null);
        var endpoint = new Uri("http://127.0.0.1:1234");
        await using var session = new TurnInlayRuntimeSession(new()
        {
            WorkspacePath = NativeWire.Directory, AcquisitionKind = kind, ExistingSessionId = NativeWire.Session,
            ServerEndpoint = kind == TurnInlayRuntimeAcquisitionKind.ExternalEndpoint ? endpoint : null,
            ExecutionTarget = kind == TurnInlayRuntimeAcquisitionKind.ManagedWsl ? new(TurnInlayRuntimeTargetKind.WslDistro, "Ubuntu", NativeWire.Directory) : null,
        }, new HttpClient(fixture, false) { BaseAddress = endpoint }, httpClientFactory: uri => new(fixture, false) { BaseAddress = uri });
        await session.InitializeAsync(deadline.Token);
        var requests = fixture.Requests.Count;
        await NativeArtifactTests.UntilAsync(session,
            () => session.ExportDiagnosticSnapshot().Events.Any(e => e.EventType == "location.shutdown"), () =>
            {
                fixture.Events.Send(NativeWire.Event("location.shutdown", new()));
                return Task.CompletedTask;
            }, deadline.Token);
        Assert.Equal(TurnInlaySessionState.Ready, session.State);
        Assert.Null(session.LastError);
        Assert.Equal(NativeWire.Session, session.SessionId);
        Assert.Equal("retained history", Assert.Single(NativeArtifactTests.Texts(session.Messages)));
        Assert.Equal(requests, fixture.Requests.Count); // No eager reattach or wake while the location is idle.

        await session.SetAgentAsync("build", deadline.Token);
        await session.SubmitAsync("continue after eviction", deadline.Token);
        await NativeArtifactTests.UntilAsync(session, () => session.Title == "still subscribed", () =>
        {
            fixture.Events.Send(NativeWire.Event("session.renamed", new() { ["sessionID"] = NativeWire.Session, ["title"] = "still subscribed" }, 2));
            return Task.CompletedTask;
        }, deadline.Token);
        Assert.Equal("build", session.Capabilities.CurrentAgent);
        Assert.Single(fixture.Requests, r => r.Method == "POST" && r.Path.EndsWith("/agent"));
        Assert.Single(fixture.Requests, r => r.Path.EndsWith("/prompt"));
        Assert.Single(fixture.Requests, r => r.Path == "/api/event");
        Assert.Single(fixture.Requests, r => r.Path.EndsWith("/transcript"));
        Assert.Equal("msg_existing", Assert.Single(session.Messages).Id);
        await session.StartNewConversationAsync(deadline.Token);
        Assert.Empty(session.SessionId);
        Assert.Equal(TurnInlaySessionState.Ready, session.State);
    }

    [Fact]
    public async Task StreamLossDuringModelSelectionPreventsTheFollowingPromptWrite()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        await using var session = fixture.Session();
        await session.InitializeAsync(deadline.Token);
        var faulted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        session.Changed += (_, _) => { if (session.State == TurnInlaySessionState.Faulted) faulted.TrySetResult(); };
        fixture.Override = async (path, body) =>
        {
            if (path != "/api/session/ses_fixture/model") return null;
            fixture.Events.End();
            await faulted.Task.WaitAsync(deadline.Token);
            return null;
        };
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.SubmitAsync(new TurnInlayPromptSubmission("not admitted", []) { Model = new("fixture", "model") }, deadline.Token));
        Assert.DoesNotContain(fixture.Requests, request => request.Path.EndsWith("/prompt"));
        Assert.Empty(session.Messages);
    }

    [Fact]
    public async Task BaselineWithoutNativeLocationIsRejectedBeforePublication()
    {
        using var fixture = new NativeSessionFixture();
        fixture.Transcript["session"]!.AsObject().Remove("location");
        await using var session = fixture.Session();
        await Assert.ThrowsAsync<InvalidDataException>(() => session.InitializeAsync());
        Assert.Empty(session.Messages);
        Assert.Equal(TurnInlaySessionState.Faulted, session.State);
    }

    [Fact]
    public async Task RedoWithoutStagedRevertRejectsBeforeHttp()
    {
        using var fixture = new NativeSessionFixture();
        await using var session = fixture.Session();
        await session.InitializeAsync();
        var count = fixture.Requests.Count;
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Redo));
        Assert.Equal(count, fixture.Requests.Count);
    }

    [Theory]
    [InlineData(TurnInlayRuntimeAcquisitionKind.BuiltInCurrentRid)]
    [InlineData(TurnInlayRuntimeAcquisitionKind.ManagedWsl)]
    public async Task OwnedAcquisitionDisconnectRemainsTerminal(TurnInlayRuntimeAcquisitionKind kind)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        var endpoint = new Uri("http://127.0.0.1:1234");
        await using var session = new TurnInlayRuntimeSession(new()
        {
            WorkspacePath = NativeWire.Directory, AcquisitionKind = kind, ExistingSessionId = NativeWire.Session,
            ExecutionTarget = kind == TurnInlayRuntimeAcquisitionKind.ManagedWsl ? new(TurnInlayRuntimeTargetKind.WslDistro, "Ubuntu", NativeWire.Directory) : null,
        }, new HttpClient(fixture, false) { BaseAddress = endpoint }, httpClientFactory: uri => new(fixture, false) { BaseAddress = uri });
        await session.InitializeAsync(deadline.Token);
        var faulted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        session.Changed += (_, _) => { if (session.State == TurnInlaySessionState.Faulted) faulted.TrySetResult(); };
        fixture.Events.End();
        await faulted.Task.WaitAsync(deadline.Token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.SubmitAsync("closed", deadline.Token));
        // Cross the external reconnect cadence; owned acquisitions must not use it.
        await Task.Delay(TimeSpan.FromMilliseconds(1100), deadline.Token);
        Assert.Single(fixture.Requests, r => r.Path == "/api/event");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExternalMalformedProtocolAndAuthenticationFailureAreTerminal(bool authentication)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        await using var session = fixture.Session();
        if (authentication)
        {
            fixture.EventStatus = System.Net.HttpStatusCode.Unauthorized;
            await Assert.ThrowsAsync<IOException>(() => session.InitializeAsync(deadline.Token));
        }
        else
        {
            await session.InitializeAsync(deadline.Token);
            var faulted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            session.Changed += (_, _) => { if (session.State == TurnInlaySessionState.Faulted) faulted.TrySetResult(); };
            fixture.Events.SendRaw("data: malformed\n\n");
            await faulted.Task.WaitAsync(deadline.Token);
        }
        Assert.Equal(TurnInlaySessionState.Faulted, session.State);
        await Task.Delay(TimeSpan.FromMilliseconds(1100), deadline.Token);
        Assert.Single(fixture.Requests, r => r.Path == "/api/event");
    }

    [Fact]
    public async Task BlockedObserverDoesNotStallPeerAndResetRetiresOldEvents()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        await using var session = fixture.Session();
        await session.InitializeAsync(deadline.Token);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        session.Changed += (_, _) => { entered.TrySetResult(); release.Wait(deadline.Token); };
        try
        {
            await NativeArtifactTests.UntilAsync(session, () => session.Title == "peer survives", () =>
            {
                fixture.Events.Send(NativeWire.Event("session.renamed", new() { ["sessionID"] = NativeWire.Session, ["title"] = "peer survives" }, 1));
                return Task.CompletedTask;
            }, deadline.Token);
            await entered.Task.WaitAsync(deadline.Token);
            await session.StartNewConversationAsync(deadline.Token);
            fixture.Events.Send(NativeWire.Event("session.renamed", new() { ["sessionID"] = NativeWire.Session, ["title"] = "stale title" }, 2));
            Assert.Empty(session.SessionId);
            Assert.Null(session.Title);
            Assert.Empty(session.Messages);
        }
        finally { release.Set(); }
    }

    [Fact]
    public async Task StartupFailureReleasesOwnedLeaseExactlyOnce()
    {
        using var fixture = new NativeSessionFixture();
        fixture.Override = (path, _) => path == "/api/info" ? throw new HttpRequestException("startup fixture failure") : Task.FromResult<JsonNode?>(null);
        var leases = new FixtureLeaseProvider();
        await using var session = new TurnInlayRuntimeSession(new() { WorkspacePath = NativeWire.Directory }, null,
            sidecarLeaseProvider: leases, httpClientFactory: endpoint => new(fixture, false) { BaseAddress = endpoint });
        await Assert.ThrowsAsync<HttpRequestException>(() => session.InitializeAsync());
        Assert.Equal(1, leases.Released);
        await session.DisposeAsync();
        Assert.Equal(1, leases.Released);
    }

    [Theory]
    [InlineData("source-dev", true, "source-dev")]
    [InlineData("source-dev-", true, "source-dev-")]
    [InlineData("source-dev", false, "source-dev-")]
    [InlineData("preview._", true)]
    [InlineData("source dev", false)]
    [InlineData("SOURCE-DEV", false)]
    [InlineData("abc\n", false)]
    [InlineData(null, false)]
    public async Task ManagedWslRequiresExactProfileLabelBeforeAcquiringLease(string? label, bool valid, string? expected = null)
    {
        var environment = Directory.CreateTempSubdirectory();
        try
        {
            var metadata = label is null ? new JsonObject() : new JsonObject { ["installId"] = label };
            File.WriteAllText(Path.Combine(environment.FullName, "environment-metadata.json"), metadata.ToJsonString());
            using var fixture = new NativeSessionFixture();
            var leases = new FixtureLeaseProvider();
            await using var session = new TurnInlayRuntimeSession(new()
            {
                WorkspacePath = NativeWire.Directory, AcquisitionKind = TurnInlayRuntimeAcquisitionKind.ManagedWsl,
                ExecutionTarget = new(TurnInlayRuntimeTargetKind.WslDistro, "Ubuntu", NativeWire.Directory),
                ExpectedManagedWslInstallId = expected,
            }, null, Path.Combine(environment.FullName, "runtime-storage"),
                sidecarLeaseProvider: leases, httpClientFactory: endpoint => new(fixture, false) { BaseAddress = endpoint });
            if (valid)
            {
                await session.InitializeAsync();
                Assert.Equal(label, leases.Request?.ManagedWslStateScope?.EnvironmentLabel);
            }
            else
            {
                await Assert.ThrowsAsync<InvalidDataException>(() => session.InitializeAsync());
                Assert.Null(leases.Request);
            }
        }
        finally { environment.Delete(true); }
    }

    private sealed class FixtureLeaseProvider : ITurnInlaySidecarLeaseProvider
    {
        public int Released;
        public TurnInlaySidecarLeaseRequest? Request;
        public Task<TurnInlaySidecarLease> AcquireAsync(TurnInlaySidecarLeaseRequest request, CancellationToken token)
        {
            Request = request;
            return Task.FromResult(new TurnInlaySidecarLease(new("http://127.0.0.1:1234"), () => { Released++; return ValueTask.CompletedTask; }));
        }
    }

    [Fact]
    public async Task ExternalReconnectUsesSameRouteAndClosesWritesUntilFreshBaseline()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        fixture.Transcript = NativeWire.Transcript(1, NativeWire.Entry(1, NativeWire.Assistant("msg_old", "pre-gap body")));
        await using var session = fixture.Session();
        await session.InitializeAsync(deadline.Token);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Transcript = NativeWire.Transcript(10, NativeWire.Entry(9, NativeWire.Assistant("msg_recovered", "authoritative after gap")));
        fixture.Override = async (path, body) =>
        {
            if (path.EndsWith("/prompt")) return new JsonObject { ["data"] = new JsonObject { ["id"] = body!["id"]!.DeepClone(), ["sessionID"] = NativeWire.Session,
                ["type"] = "user", ["delivery"] = body["delivery"]!.DeepClone(), ["payload"] = new JsonObject { ["text"] = body["text"]!.DeepClone() }, ["time"] = new JsonObject { ["created"] = 1 } } };
            if (!path.EndsWith("/transcript")) return null;
            entered.TrySetResult();
            await release.Task.WaitAsync(deadline.Token);
            return new JsonObject { ["data"] = fixture.Transcript.DeepClone() };
        };
        var old = fixture.Events;
        fixture.Events = new();
        fixture.Events.Send(NativeWire.Event("server.connected", new(), directory: null));
        old.End();
        await entered.Task.WaitAsync(deadline.Token);
        try
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => session.SubmitAsync("must not dispatch", deadline.Token));
            Assert.DoesNotContain(fixture.Requests, r => r.Path.EndsWith("/prompt"));
        }
        finally { release.TrySetResult(); }
        await NativeArtifactTests.UntilAsync(session,
            () => session.State == TurnInlaySessionState.Ready && NativeArtifactTests.Texts(session.Messages).Contains("authoritative after gap"),
            () => Task.CompletedTask, deadline.Token);
        Assert.Equal(2, fixture.Requests.Count(r => r.Path == "/api/event"));
        Assert.Equal(2, fixture.Requests.Count(r => r.Path.EndsWith("/transcript")));
        Assert.DoesNotContain(fixture.Requests, r => r.Path.Contains("/global/event"));
        Assert.DoesNotContain("pre-gap body", NativeArtifactTests.Texts(session.Messages));
        var fragment = NativeWire.Data("msg_recovered");
        fragment["ordinal"] = 0;
        fragment["delta"] = "gap";
        await NativeArtifactTests.UntilAsync(session, () => session.Title == "post-reconnect", () =>
        {
            fixture.Events.Send(NativeWire.Event("session.text.delta", fragment));
            fixture.Events.Send(NativeWire.Event("session.renamed", new() { ["sessionID"] = NativeWire.Session, ["title"] = "post-reconnect" }, 11));
            return Task.CompletedTask;
        }, deadline.Token);
        Assert.Equal("authoritative after gap", Assert.Single(NativeArtifactTests.Texts(session.Messages)));
        await session.SubmitAsync("writes reopen only after reconciliation", deadline.Token);
        Assert.Single(fixture.Requests, r => r.Path.EndsWith("/prompt"));
    }

    [Fact]
    public async Task NewConversationClearsSelectionWithoutCreatingAnEmptySession()
    {
        using var fixture = new NativeSessionFixture();
        await using var session = fixture.Session();
        await session.InitializeAsync();
        var requests = fixture.Requests.Count;
        await session.StartNewConversationAsync();
        Assert.Empty(session.SessionId);
        Assert.Empty(session.Messages);
        Assert.Equal(TurnInlaySessionState.Ready, session.State);
        Assert.Equal(requests, fixture.Requests.Count);
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.ExportSnapshotAsync());
    }

    [Theory]
    [InlineData(TurnInlayRuntimeActionKind.Undo)]
    [InlineData(TurnInlayRuntimeActionKind.Fork)]
    public async Task ActionsRejectForeignSourceBeforeHttp(TurnInlayRuntimeActionKind action)
    {
        using var fixture = new NativeSessionFixture();
        await using var session = fixture.Session();
        await session.InitializeAsync();
        var requests = fixture.Requests.Count;
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.ExecuteRuntimeActionAsync(new TurnInlayRuntimeActionInvocation(action) { SourceMessageId = "msg_foreign" }));
        Assert.Equal(requests, fixture.Requests.Count);
    }

    [Fact]
    public async Task ExactSessionLookupRejectsMismatchedIdentity()
    {
        using var fixture = new NativeSessionFixture();
        fixture.Override = (path, _) => Task.FromResult<JsonNode?>(path == "/api/session/ses_requested"
            ? new JsonObject { ["data"] = NativeWire.Info() } : null);
        await using var session = fixture.Session();
        await session.InitializeAsync();
        await Assert.ThrowsAsync<InvalidDataException>(() => session.GetSessionAsync("ses_requested"));
    }
}
