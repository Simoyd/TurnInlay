using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class OpenCodeRuntimeSessionSharedSidecarTests
{
    [Fact]
    public async Task BuiltInRuntimeStartupAcquiresSidecarLease()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            CreateSessionOnStart = false,
        });

        await session.InitializeAsync();

        Assert.Equal(1, leaseProvider.AcquireCount);
        Assert.Equal(1, leaseProvider.ActiveLeaseCount);
        Assert.Equal(OpenCodeSessionState.Ready, session.State);
    }

    [Fact]
    public async Task ExternalServerEndpointBypassesSidecarLeaseProvider()
    {
        using var server = new MultiSessionOpenCodeServer(new Uri("http://external.test/"));
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient) { ThrowOnAcquire = true };
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            ServerEndpoint = server.Endpoint,
            CreateSessionOnStart = false,
        });

        await session.InitializeAsync();

        Assert.Equal(0, leaseProvider.AcquireCount);
        Assert.Equal(OpenCodeSessionState.Ready, session.State);
    }

    [Fact]
    public async Task SharedLeaseUsesOneGlobalEventStreamAndSurvivesOtherSessionDisposal()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var first = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            CreateSessionOnStart = true,
        });
        var second = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            CreateSessionOnStart = true,
        });

        await first.InitializeAsync();
        await second.InitializeAsync();

        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        Assert.Equal(2, leaseProvider.AcquireCount);
        Assert.Equal(2, leaseProvider.ActiveLeaseCount);
        Assert.Equal(["/global/event"], server.GlobalEventRequestPaths);
        Assert.Empty(server.EventRequestPaths);

        await first.DisposeAsync();

        Assert.Equal(1, leaseProvider.ReleaseCount);
        Assert.Equal(1, leaseProvider.ActiveLeaseCount);

        await second.SubmitAsync("prove second session still uses shared endpoint");

        Assert.Contains(second.SessionId, server.PromptSessionIds);

        await second.DisposeAsync();

        Assert.Equal(2, leaseProvider.ReleaseCount);
        Assert.Equal(0, leaseProvider.ActiveLeaseCount);
    }

    [Fact]
    public async Task SharedManagedSessionsShareBootstrapFactsAndKeepSessionOverlaysIsolated()
    {
        using var server = new MultiSessionOpenCodeServer();
        server.SetProviderPayload(new
        {
            connected = new[] { "openai" },
            @default = new Dictionary<string, string> { ["openai"] = "gpt-shared" },
            all = new object[]
            {
                new
                {
                    id = "openai",
                    name = "OpenAI",
                    models = new Dictionary<string, object>
                    {
                        ["gpt-shared"] = new { id = "gpt-shared", providerID = "openai", name = "GPT Shared" },
                    },
                },
            },
        });
        server.SetAgentsPayload(new object[] { new { name = "build", description = "Build", mode = "primary", native = true } });
        server.SetCommandsPayload(new object[] { new { name = "fresh", description = "Fresh command", source = "command", hints = Array.Empty<string>() } });
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.GetTempPath();
        await using var first = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });
        await using var second = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });

        await first.InitializeAsync();
        server.SetProviderPayload(new { all = Array.Empty<object>() });
        server.SetAgentsPayload(Array.Empty<object>());
        server.SetCommandsPayload(Array.Empty<object>());
        await second.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        Assert.Equal(1, server.ProviderRequestCount);
        Assert.Equal(1, server.AgentRequestCount);
        Assert.Equal(1, server.CommandRequestCount);
        Assert.Equal(new OpenCodeModelSelection("openai", "gpt-shared"), first.Capabilities.CurrentModel);
        Assert.Equal(new OpenCodeModelSelection("openai", "gpt-shared"), second.Capabilities.CurrentModel);
        Assert.Equal("build", first.Capabilities.CurrentAgent);
        Assert.Equal("build", second.Capabilities.CurrentAgent);
        Assert.Equal("fresh", Assert.Single(first.Capabilities.AvailableCommands).Name);
        Assert.Equal("fresh", Assert.Single(second.Capabilities.AvailableCommands).Name);

        server.SetMessages(second.SessionId, [new
        {
            info = new
            {
                id = "msg-second-user",
                role = "user",
                time = new { created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() },
            },
            parts = new object[] { new { type = "text", text = "second prompt" } },
        }]);
        server.PushGlobalEvent(workspace, "message.updated", new { sessionID = second.SessionId });

        await WaitUntilAsync(
            () => second.Capabilities.RuntimeActions.Any(action => action.Kind == OpenCodeRuntimeActionKind.Compact && !action.IsDisabled),
            TimeSpan.FromSeconds(3));
        Assert.Contains(first.Capabilities.RuntimeActions, action => action.Kind == OpenCodeRuntimeActionKind.Compact && action.IsDisabled);
    }

    [Fact]
    public async Task CrossWorkspaceManagedSessionsShareOneGlobalStreamAndKeepWorkspaceStateIsolated()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var firstWorkspace = CreateWorkspacePath("cross-first");
        var secondWorkspace = CreateWorkspacePath("cross-second");
        server.SetProviderPayload(firstWorkspace, CreateProviderPayload("gpt-first"));
        server.SetProviderPayload(secondWorkspace, CreateProviderPayload("gpt-second"));
        server.SetSessionCatalogPayload(firstWorkspace, new object[]
        {
            new { id = "ses-first-catalog", title = "First catalog", directory = firstWorkspace },
            new { id = "ses-second-catalog", title = "Second catalog", directory = secondWorkspace },
        });
        server.SetSessionCatalogPayload(secondWorkspace, new object[]
        {
            new { id = "ses-second-catalog", title = "Second catalog", directory = secondWorkspace },
            new { id = "ses-first-catalog", title = "First catalog", directory = firstWorkspace },
        });
        await using var first = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = firstWorkspace,
            CreateSessionOnStart = true,
        });
        await using var second = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = secondWorkspace,
            CreateSessionOnStart = true,
        });

        await first.InitializeAsync();
        await second.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        Assert.Equal(2, leaseProvider.AcquireCount);
        Assert.Equal(2, leaseProvider.ActiveLeaseCount);
        Assert.Equal(["/global/event"], server.GlobalEventRequestPaths);
        Assert.DoesNotContain(server.Requests, request => request.Path == "/global/event" && !string.IsNullOrWhiteSpace(request.DirectoryHeader));
        Assert.Equal(new OpenCodeModelSelection("openai", "gpt-first"), first.Capabilities.CurrentModel);
        Assert.Equal(new OpenCodeModelSelection("openai", "gpt-second"), second.Capabilities.CurrentModel);
        Assert.Equal(2, server.ProviderRequestCount);

        var firstCatalog = await ((IOpenCodeSessionCatalogSession)first).ListSessionsAsync();
        var secondCatalog = await ((IOpenCodeSessionCatalogSession)second).ListSessionsAsync();

        Assert.Contains(firstCatalog, item => item.Reference.SessionId == "ses-first-catalog");
        Assert.DoesNotContain(firstCatalog, item => item.Reference.SessionId == "ses-second-catalog");
        Assert.Contains(secondCatalog, item => item.Reference.SessionId == "ses-second-catalog");
        Assert.DoesNotContain(secondCatalog, item => item.Reference.SessionId == "ses-first-catalog");
        Assert.Contains(server.Requests, request => request.Path == "/session" && PathsEqual(request.DirectoryQuery, firstWorkspace));
        Assert.Contains(server.Requests, request => request.Path == "/session" && PathsEqual(request.DirectoryQuery, secondWorkspace));

        server.SetMessages(first.SessionId, [server.CreateAssistantMessage("msg_first_workspace", "FIRST WORKSPACE")]);
        server.PushGlobalEvent(firstWorkspace, "message.updated", new { sessionID = first.SessionId, info = new { id = "msg_first_workspace", sessionID = first.SessionId } });
        await WaitUntilAsync(() => HasText(first, "FIRST WORKSPACE"), TimeSpan.FromSeconds(3));
        Assert.DoesNotContain(second.Messages, message => HasText(message, "FIRST WORKSPACE"));

        server.SetMessages(second.SessionId, [server.CreateAssistantMessage("msg_second_workspace", "SECOND WORKSPACE")]);
        server.PushGlobalEvent(secondWorkspace, "message.updated", new { sessionID = second.SessionId, info = new { id = "msg_second_workspace", sessionID = second.SessionId } });
        await WaitUntilAsync(() => HasText(second, "SECOND WORKSPACE"), TimeSpan.FromSeconds(3));
        Assert.DoesNotContain(first.Messages, message => HasText(message, "SECOND WORKSPACE"));

        server.SetMessages(first.SessionId, [server.CreateAssistantMessage("msg_wrong_workspace", "WRONG WORKSPACE")]);
        server.PushGlobalEvent(secondWorkspace, "message.updated", new { sessionID = first.SessionId, info = new { id = "msg_wrong_workspace", sessionID = first.SessionId } });
        await Task.Delay(300);
        Assert.DoesNotContain(first.Messages, message => HasText(message, "WRONG WORKSPACE"));
    }

    [Fact]
    public async Task CrossWorkspaceRequestsCarryDirectoryAndPendingDecisionsAreSessionScoped()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var firstWorkspace = CreateWorkspacePath("guard-first");
        var secondWorkspace = CreateWorkspacePath("guard-second");
        await using var first = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = firstWorkspace,
            CreateSessionOnStart = true,
        });
        await using var second = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = secondWorkspace,
            CreateSessionOnStart = true,
        });

        await first.InitializeAsync();
        await second.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        await ((IOpenCodeFileMentionSession)first).SearchFilesAsync("readme");
        await ((IOpenCodeShellCommandSession)first).ExecuteShellCommandAsync(new OpenCodeShellCommandInvocation("pwd"));
        await first.CancelAsync();
        await WaitUntilAsync(() => first.State == OpenCodeSessionState.Ready, TimeSpan.FromSeconds(3));

        Assert.Contains(server.Requests, request => request.Path == "/find/file" && PathsEqual(request.DirectoryHeader, firstWorkspace));
        Assert.Contains(server.Requests, request => request.Path == $"/session/{first.SessionId}/shell" && PathsEqual(request.DirectoryHeader, firstWorkspace));
        Assert.Contains(server.Requests, request => request.Path == $"/session/{first.SessionId}/abort" && PathsEqual(request.DirectoryHeader, firstWorkspace));
        Assert.DoesNotContain(server.Requests, request => (request.Path == $"/session/{first.SessionId}/shell" || request.Path == $"/session/{first.SessionId}/abort") && PathsEqual(request.DirectoryHeader, secondWorkspace));

        server.SetPermissionPayload(new object[]
        {
            new { id = "perm-first", sessionID = first.SessionId, permission = "bash", patterns = Array.Empty<string>() },
            new { id = "perm-second", sessionID = second.SessionId, permission = "bash", patterns = Array.Empty<string>() },
        });
        server.SetQuestionPayload(new object[]
        {
            CreateQuestionPayload("question-first", first.SessionId),
            CreateQuestionPayload("question-second", second.SessionId),
        });

        server.PushGlobalEvent(firstWorkspace, "permission.asked", new { sessionID = first.SessionId });
        server.PushGlobalEvent(secondWorkspace, "permission.asked", new { sessionID = second.SessionId });
        server.PushGlobalEvent(firstWorkspace, "question.asked", new { sessionID = first.SessionId });
        server.PushGlobalEvent(secondWorkspace, "question.asked", new { sessionID = second.SessionId });

        await WaitUntilAsync(
            () => first.PendingApproval?.RequestId == "perm-first"
                && second.PendingApproval?.RequestId == "perm-second"
                && first.PendingQuestion?.RequestId == "question-first"
                && second.PendingQuestion?.RequestId == "question-second",
            TimeSpan.FromSeconds(3));

        await Assert.ThrowsAsync<InvalidOperationException>(() => first.RespondToApprovalAsync(new OpenCodeApprovalDecision("perm-second", OpenCodeApprovalReply.Once)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => first.RespondToQuestionAsync(new OpenCodeQuestionResponse("question-second", [new[] { "yes" }] )));
        await Assert.ThrowsAsync<InvalidOperationException>(() => first.RejectQuestionAsync("question-second"));

        await first.RespondToApprovalAsync(new OpenCodeApprovalDecision("perm-first", OpenCodeApprovalReply.Once));
        await first.RespondToQuestionAsync(new OpenCodeQuestionResponse("question-first", [new[] { "yes" }]));

        Assert.DoesNotContain(server.Requests, request => request.Path == "/permission/perm-second/reply" && PathsEqual(request.DirectoryHeader, firstWorkspace));
        Assert.DoesNotContain(server.Requests, request => request.Path == "/question/question-second/reply" && PathsEqual(request.DirectoryHeader, firstWorkspace));
        Assert.DoesNotContain(server.Requests, request => request.Path == "/question/question-second/reject" && PathsEqual(request.DirectoryHeader, firstWorkspace));
        Assert.Contains(server.Requests, request => request.Path == "/permission/perm-first/reply" && PathsEqual(request.DirectoryHeader, firstWorkspace));
        Assert.Contains(server.Requests, request => request.Path == "/question/question-first/reply" && PathsEqual(request.DirectoryHeader, firstWorkspace));
    }

    [Fact]
    public async Task GlobalEventFanoutRoutesOnlySameDirectoryMatchingSessionEvents()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.GetTempPath();
        await using var first = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });
        await using var second = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });

        await first.InitializeAsync();
        await second.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.SetMessages(first.SessionId, [server.CreateAssistantMessage("msg_first", "FIRST")]);
        server.PushGlobalEvent(workspace, "message.updated", new
        {
            sessionID = first.SessionId,
            info = new { id = "msg_first", sessionID = first.SessionId },
        });

        await WaitUntilAsync(() => HasText(first, "FIRST"), TimeSpan.FromSeconds(3));
        Assert.DoesNotContain(second.Messages, message => HasText(message, "FIRST"));

        server.SetMessages(first.SessionId, [server.CreateAssistantMessage("msg_other_dir", "OTHER DIRECTORY")]);
        server.PushGlobalEvent(Path.Combine(workspace, "other"), "message.updated", new
        {
            sessionID = first.SessionId,
            info = new { id = "msg_other_dir", sessionID = first.SessionId },
        });
        await Task.Delay(300);
        Assert.DoesNotContain(first.Messages, message => HasText(message, "OTHER DIRECTORY"));

        server.SetMessages(second.SessionId, [server.CreateAssistantMessage("msg_second", "SECOND")]);
        server.PushGlobalEvent(workspace, "message.updated", new
        {
            sessionID = second.SessionId,
            info = new { id = "msg_second", sessionID = second.SessionId },
        });

        await WaitUntilAsync(() => HasText(second, "SECOND"), TimeSpan.FromSeconds(3));
        Assert.DoesNotContain(first.Messages, message => HasText(message, "SECOND"));

        server.PushGlobalEvent(workspace, "message.updated", new { info = new { id = "no-session" } });
        await Task.Delay(300);
        Assert.Empty(server.EventRequestPaths);
    }

    [Fact]
    public async Task GlobalConnectedReconcilesHeartbeatUpdatesLivenessAndSyncVariantsStayDiagnosticOnly()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.GetTempPath();
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });

        await session.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.SetMessages(session.SessionId, [server.CreateAssistantMessage("msg_connected", "CONNECTED REFRESH")]);
        server.PushGlobalServerConnected();
        await WaitUntilAsync(() => HasText(session, "CONNECTED REFRESH"), TimeSpan.FromSeconds(3));

        server.PushGlobalHeartbeat();
        await WaitUntilAsync(() => leaseProvider.GetGlobalEventHub(workspace)?.LastHeartbeatUtc is not null, TimeSpan.FromSeconds(3));

        server.SetMessages(session.SessionId, [server.CreateAssistantMessage("msg_sync", "SYNC SHOULD NOT APPLY")]);
        server.PushGlobalEnvelope(workspace, new
        {
            type = "storage.sync",
            properties = new { sessions = new[] { session.SessionId } },
        });

        await WaitUntilAsync(
            () => session.ExportDiagnosticSnapshot(includeRawPayload: true).Events.Any(entry =>
                entry.Kind == "global-sse" && entry.Action == "ignored-sync"),
            TimeSpan.FromSeconds(3));
        Assert.DoesNotContain(session.Messages, message => HasText(message, "SYNC SHOULD NOT APPLY"));
    }

    [Fact]
    public async Task GlobalSessionEventsInvalidateWorkspaceCatalogWithoutReplayCursorClaim()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.GetTempPath();
        await using var first = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });
        await using var second = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });
        var firstInvalidations = new ConcurrentQueue<OpenCodeSessionCatalogInvalidatedEventArgs>();
        var secondInvalidations = new ConcurrentQueue<OpenCodeSessionCatalogInvalidatedEventArgs>();
        ((IOpenCodeSessionCatalogSession)first).SessionCatalogInvalidated += (_, args) => firstInvalidations.Enqueue(args);
        ((IOpenCodeSessionCatalogSession)second).SessionCatalogInvalidated += (_, args) => secondInvalidations.Enqueue(args);

        await first.InitializeAsync();
        await second.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.PushGlobalEvent(workspace, "session.created", new { sessionID = "ses-created" });
        await WaitUntilAsync(
            () => firstInvalidations.Any(item => item.Kind == OpenCodeSessionCatalogInvalidationKind.SessionsChanged && item.SessionId == "ses-created")
                && secondInvalidations.Any(item => item.Kind == OpenCodeSessionCatalogInvalidationKind.SessionsChanged && item.SessionId == "ses-created"),
            TimeSpan.FromSeconds(3));
        var firstCount = firstInvalidations.Count;

        server.PushGlobalEvent(Path.Combine(workspace, "other"), "session.updated", new { sessionID = "ses-other-directory" });
        await Task.Delay(300);
        Assert.Equal(firstCount, firstInvalidations.Count);

        server.PushGlobalServerConnected();
        await WaitUntilAsync(
            () => firstInvalidations.Any(item => item.Kind == OpenCodeSessionCatalogInvalidationKind.ServerConnected)
                && secondInvalidations.Any(item => item.Kind == OpenCodeSessionCatalogInvalidationKind.ServerConnected),
            TimeSpan.FromSeconds(3));
        Assert.Equal(0, server.LastEventIdRequestCount);
    }

    [Fact]
    public async Task ListSessionsWithoutActiveSessionStartsGlobalInvalidationSubscription()
    {
        using var server = new MultiSessionOpenCodeServer();
        server.SetSessionCatalogPayload(new object[]
        {
            new { id = "ses-catalog", title = "Catalog row" },
        });
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.GetTempPath();
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = false,
        });
        var invalidations = new ConcurrentQueue<OpenCodeSessionCatalogInvalidatedEventArgs>();
        ((IOpenCodeSessionCatalogSession)session).SessionCatalogInvalidated += (_, args) => invalidations.Enqueue(args);

        await session.InitializeAsync();
        Assert.Equal(string.Empty, session.SessionId);
        Assert.Empty(server.GlobalEventRequestPaths);

        var rows = await ((IOpenCodeSessionCatalogSession)session).ListSessionsAsync();

        Assert.Single(rows);
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.PushGlobalEvent(workspace, "session.created", new { sessionID = "ses-created" });
        await WaitUntilAsync(
            () => invalidations.Any(item => item.Kind == OpenCodeSessionCatalogInvalidationKind.SessionsChanged && item.SessionId == "ses-created"),
            TimeSpan.FromSeconds(3));
        Assert.Equal(string.Empty, session.SessionId);
        Assert.Equal(0, server.CreateSessionRequestCount);
    }

    [Fact]
    public async Task GetSessionWithoutActiveSessionStartsGlobalInvalidationSubscription()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.GetTempPath();
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = false,
        });
        var invalidations = new ConcurrentQueue<OpenCodeSessionCatalogInvalidatedEventArgs>();
        ((IOpenCodeSessionCatalogSession)session).SessionCatalogInvalidated += (_, args) => invalidations.Enqueue(args);

        await session.InitializeAsync();
        Assert.Equal(string.Empty, session.SessionId);
        Assert.Empty(server.GlobalEventRequestPaths);

        var item = await ((IOpenCodeSessionCatalogSession)session).GetSessionAsync("ses-catalog");

        Assert.NotNull(item);
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.PushGlobalEvent(workspace, "session.updated", new { sessionID = "ses-catalog" });
        await WaitUntilAsync(
            () => invalidations.Any(item => item.Kind == OpenCodeSessionCatalogInvalidationKind.SessionsChanged && item.SessionId == "ses-catalog"),
            TimeSpan.FromSeconds(3));
        Assert.Equal(string.Empty, session.SessionId);
        Assert.Equal(0, server.CreateSessionRequestCount);
    }

    [Fact]
    public async Task DirectChildListWithoutActiveSessionStartsGlobalInvalidationSubscription()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.GetTempPath();
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = false,
        });
        var invalidations = new ConcurrentQueue<OpenCodeSessionCatalogInvalidatedEventArgs>();
        ((IOpenCodeSessionCatalogSession)session).SessionCatalogInvalidated += (_, args) => invalidations.Enqueue(args);

        await session.InitializeAsync();
        Assert.Equal(string.Empty, session.SessionId);
        Assert.Empty(server.GlobalEventRequestPaths);

        var children = await ((IOpenCodeSessionCatalogSession)session).ListChildSessionsAsync("ses-parent");

        Assert.Empty(children);
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.PushGlobalEvent(workspace, "session.created", new { sessionID = "ses-child" });
        await WaitUntilAsync(
            () => invalidations.Any(item => item.Kind == OpenCodeSessionCatalogInvalidationKind.SessionsChanged && item.SessionId == "ses-child"),
            TimeSpan.FromSeconds(3));
        Assert.Equal(string.Empty, session.SessionId);
        Assert.Equal(0, server.CreateSessionRequestCount);
    }

    [Fact]
    public async Task StartNewConversationClearsActiveSessionWithoutRestartingSharedSidecar()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.GetTempPath();
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });

        await session.InitializeAsync();
        var originalSessionId = session.SessionId;
        var invalidations = new ConcurrentQueue<OpenCodeSessionCatalogInvalidatedEventArgs>();
        ((IOpenCodeSessionCatalogSession)session).SessionCatalogInvalidated += (_, args) => invalidations.Enqueue(args);
        await ((IOpenCodeSessionCatalogSession)session).ListSessionsAsync();
        Assert.Equal(1, leaseProvider.AcquireCount);
        Assert.Equal(1, server.CreateSessionRequestCount);
        server.PushGlobalEvent(workspace, "session.created", new { sessionID = "ses-before-new" });
        await WaitUntilAsync(() => invalidations.Count == 1, TimeSpan.FromSeconds(3));

        await session.StartNewConversationAsync();

        Assert.Equal(string.Empty, session.SessionId);
        Assert.Equal(OpenCodeSessionState.Ready, session.State);
        Assert.Equal(1, leaseProvider.AcquireCount);
        Assert.Equal(1, leaseProvider.ActiveLeaseCount);
        Assert.Equal(1, server.CreateSessionRequestCount);
        server.PushGlobalEvent(workspace, "session.updated", new { sessionID = "ses-after-new" });
        await WaitUntilAsync(() => invalidations.Count == 2, TimeSpan.FromSeconds(3));

        await session.SubmitAsync("start replacement session");

        Assert.NotEqual(string.Empty, session.SessionId);
        Assert.NotEqual(originalSessionId, session.SessionId);
        Assert.Equal(1, leaseProvider.AcquireCount);
        Assert.Equal(2, server.CreateSessionRequestCount);
        Assert.Contains(session.SessionId, server.PromptSessionIds);
    }

    [Fact]
    public async Task GlobalMalformedEnvelopeDoesNotFallbackToPerSessionEventStream()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            CreateSessionOnStart = true,
        });

        await session.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.PushGlobalRaw("{\"type\":\"message.updated\"}");
        await Task.Delay(300);

        Assert.Empty(server.EventRequestPaths);
        Assert.Equal(OpenCodeSessionState.Ready, session.State);
    }

    [Fact]
    public async Task ManagedGlobalEvent404FailsClosedWithoutPerSessionFallback()
    {
        using var server = new MultiSessionOpenCodeServer
        {
            GlobalEventStatusCode = HttpStatusCode.NotFound,
        };
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            CreateSessionOnStart = true,
        });

        await Assert.ThrowsAsync<HttpRequestException>(() => session.InitializeAsync());

        Assert.Equal(["/global/event"], server.GlobalEventRequestPaths);
        Assert.Empty(server.EventRequestPaths);
    }

    [Fact]
    public async Task ManagedRawGlobalEventDataFailsClosedWithoutPerSessionFallback()
    {
        using var server = new MultiSessionOpenCodeServer
        {
            EmitRawGlobalFirstEvent = true,
        };
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            CreateSessionOnStart = true,
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() => session.InitializeAsync());

        Assert.Equal(["/global/event"], server.GlobalEventRequestPaths);
        Assert.Empty(server.EventRequestPaths);
    }

    [Fact]
    public async Task GlobalReconnectUsesReconciliationWithoutReplayHeaders()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.GetTempPath();
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });

        await session.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.SetMessages(session.SessionId, [server.CreateAssistantMessage("msg_reconnect", "RECONNECTED")]);
        server.CloseGlobalEventStreams();

        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count >= 2, TimeSpan.FromSeconds(5));
        await WaitUntilAsync(() => HasText(session, "RECONNECTED"), TimeSpan.FromSeconds(3));

        Assert.Equal(0, server.LastEventIdRequestCount);
        Assert.Empty(server.EventRequestPaths);
    }

    [Fact]
    public async Task ExternalServerEndpointKeepsPerSessionEventStreamFallback()
    {
        using var server = new MultiSessionOpenCodeServer(new Uri("http://external-events.test/"));
        server.RejectFilteredEventStreams = true;
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient) { ThrowOnAcquire = true };
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            ServerEndpoint = server.Endpoint,
            CreateSessionOnStart = true,
        });

        await session.InitializeAsync();

        await WaitUntilAsync(
            () => server.EventRequestPaths.Contains($"/event?sessionID={Uri.EscapeDataString(session.SessionId)}")
                && server.EventRequestPaths.Contains("/event"),
            TimeSpan.FromSeconds(3));

        Assert.Contains($"/event?sessionID={Uri.EscapeDataString(session.SessionId)}", server.EventRequestPaths);
        Assert.Contains("/event", server.EventRequestPaths);
        Assert.Empty(server.GlobalEventRequestPaths);
    }

    private static OpenCodeRuntimeSession CreateSession(
        MultiSessionOpenCodeServer server,
        IOpenCodeSidecarLeaseProvider leaseProvider,
        OpenCodeRuntimeConfiguration configuration)
    {
        return new OpenCodeRuntimeSession(
            configuration,
            httpClient: null,
            sidecarLeaseProvider: leaseProvider,
            httpClientFactory: server.CreateClient);
    }

    private static async Task WaitUntilAsync(Func<bool> predicate, TimeSpan timeout)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (predicate())
            {
                return;
            }

            await Task.Delay(20);
        }

        Assert.True(predicate(), "Condition was not satisfied before timeout.");
    }

    private static bool HasText(OpenCodeRuntimeSession session, string text)
    {
        return session.Messages.Any(message => HasText(message, text));
    }

    private static bool HasText(OpenCodeMessage message, string text)
    {
        return message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == text);
    }

    private static string CreateWorkspacePath(string prefix)
    {
        return Path.Combine(Path.GetTempPath(), $"opencode-avalonia-{prefix}-{Guid.NewGuid():N}");
    }

    private static object CreateProviderPayload(string modelId)
    {
        return new
        {
            connected = new[] { "openai" },
            @default = new Dictionary<string, string> { ["openai"] = modelId },
            all = new object[]
            {
                new
                {
                    id = "openai",
                    name = "OpenAI",
                    models = new Dictionary<string, object>
                    {
                        [modelId] = new { id = modelId, providerID = "openai", name = modelId },
                    },
                },
            },
        };
    }

    private static object CreateQuestionPayload(string requestId, string sessionId)
    {
        return new
        {
            id = requestId,
            sessionID = sessionId,
            questions = new object[]
            {
                new
                {
                    header = "Confirm",
                    question = "Continue?",
                    options = new object[] { new { label = "yes", description = "Yes" } },
                    multiple = false,
                    custom = true,
                },
            },
        };
    }

    private static bool PathsEqual(string? left, string? right)
    {
        if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right))
        {
            return false;
        }

        return string.Equals(
            Path.GetFullPath(left).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            Path.GetFullPath(right).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    private sealed class FakeSidecarLeaseProvider(Uri endpoint, Func<Uri, HttpClient> httpClientFactory) : IOpenCodeSidecarLeaseProvider
    {
        private int _activeLeaseCount;
        private OpenCodeGlobalEventHub? _globalEventHub;
        private readonly Dictionary<string, OpenCodeRuntimeBootstrapCache> _bootstrapCaches = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _workspaceRefCounts = new(StringComparer.OrdinalIgnoreCase);

        public bool ThrowOnAcquire { get; init; }

        public int AcquireCount { get; private set; }

        public int ReleaseCount { get; private set; }

        public int ActiveLeaseCount => Volatile.Read(ref _activeLeaseCount);

        public OpenCodeGlobalEventHub? GetGlobalEventHub(string workspace)
        {
            lock (_bootstrapCaches)
            {
                return _globalEventHub;
            }
        }

        public Task<OpenCodeSidecarLease> AcquireAsync(OpenCodeSidecarLeaseRequest request, CancellationToken cancellationToken)
        {
            AcquireCount++;
            if (ThrowOnAcquire)
            {
                throw new InvalidOperationException("Lease provider should not be called.");
            }

            Interlocked.Increment(ref _activeLeaseCount);
            var normalizedWorkspace = Path.GetFullPath(request.NormalizedWorkspacePath)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            OpenCodeGlobalEventHub hub;
            OpenCodeRuntimeBootstrapCache bootstrapCache;
            lock (_bootstrapCaches)
            {
                hub = _globalEventHub ??= new OpenCodeGlobalEventHub(endpoint, httpClientFactory);

                if (!_bootstrapCaches.TryGetValue(normalizedWorkspace, out bootstrapCache!))
                {
                    bootstrapCache = new OpenCodeRuntimeBootstrapCache();
                    _bootstrapCaches[normalizedWorkspace] = bootstrapCache;
                }

                _workspaceRefCounts.TryGetValue(normalizedWorkspace, out var workspaceRefCount);
                _workspaceRefCounts[normalizedWorkspace] = workspaceRefCount + 1;
            }

            return Task.FromResult(new OpenCodeSidecarLease(endpoint, async () =>
            {
                ReleaseCount++;
                lock (_bootstrapCaches)
                {
                    if (_workspaceRefCounts.TryGetValue(normalizedWorkspace, out var workspaceRefCount))
                    {
                        if (workspaceRefCount <= 1)
                        {
                            _workspaceRefCounts.Remove(normalizedWorkspace);
                            _bootstrapCaches.Remove(normalizedWorkspace);
                        }
                        else
                        {
                            _workspaceRefCounts[normalizedWorkspace] = workspaceRefCount - 1;
                        }
                    }
                }

                if (Interlocked.Decrement(ref _activeLeaseCount) == 0)
                {
                    lock (_bootstrapCaches)
                    {
                        _globalEventHub = null;
                        _bootstrapCaches.Clear();
                        _workspaceRefCounts.Clear();
                    }

                    await hub.DisposeAsync().ConfigureAwait(false);
                }
            }, hub, bootstrapCache));
        }
    }

    private sealed class MultiSessionOpenCodeServer : IDisposable
    {
        private readonly object _sync = new();
        private readonly List<string> _eventRequestPaths = [];
        private readonly List<string> _globalEventRequestPaths = [];
        private readonly List<string> _promptSessionIds = [];
        private readonly List<ObservedRequest> _requests = [];
        private readonly List<SseStream> _globalEventStreams = [];
        private readonly HashSet<string> _sessionIds = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _sessionDirectories = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _messagesBySession = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _providerPayloadJsonByDirectory = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> _sessionCatalogPayloadJsonByDirectory = new(StringComparer.OrdinalIgnoreCase);
        private string _providerPayloadJson = JsonSerializer.Serialize(new { all = Array.Empty<object>() });
        private string _agentsPayloadJson = JsonSerializer.Serialize(Array.Empty<object>());
        private string _commandsPayloadJson = JsonSerializer.Serialize(Array.Empty<object>());
        private string _sessionCatalogPayloadJson = JsonSerializer.Serialize(Array.Empty<object>());
        private string _permissionPayloadJson = JsonSerializer.Serialize(Array.Empty<object>());
        private string _questionPayloadJson = JsonSerializer.Serialize(Array.Empty<object>());
        private int _sessionCounter;
        private int _lastEventIdRequestCount;
        private int _providerRequestCount;
        private int _agentRequestCount;
        private int _commandRequestCount;
        private int _createSessionRequestCount;

        public MultiSessionOpenCodeServer(Uri? endpoint = null)
        {
            Endpoint = endpoint ?? new Uri("http://shared-sidecar.test/");
        }

        public Uri Endpoint { get; }

        public HttpStatusCode GlobalEventStatusCode { get; init; } = HttpStatusCode.OK;

        public bool EmitRawGlobalFirstEvent { get; init; }

        public bool RejectFilteredEventStreams { get; set; }

        public int LastEventIdRequestCount => Volatile.Read(ref _lastEventIdRequestCount);

        public int ProviderRequestCount => Volatile.Read(ref _providerRequestCount);

        public int AgentRequestCount => Volatile.Read(ref _agentRequestCount);

        public int CommandRequestCount => Volatile.Read(ref _commandRequestCount);

        public int CreateSessionRequestCount => Volatile.Read(ref _createSessionRequestCount);

        public IReadOnlyList<string> EventRequestPaths
        {
            get
            {
                lock (_sync)
                {
                    return _eventRequestPaths.ToArray();
                }
            }
        }

        public IReadOnlyList<string> GlobalEventRequestPaths
        {
            get
            {
                lock (_sync)
                {
                    return _globalEventRequestPaths.ToArray();
                }
            }
        }

        public IReadOnlyList<string> PromptSessionIds
        {
            get
            {
                lock (_sync)
                {
                    return _promptSessionIds.ToArray();
                }
            }
        }

        public IReadOnlyList<ObservedRequest> Requests
        {
            get
            {
                lock (_sync)
                {
                    return _requests.ToArray();
                }
            }
        }

        public HttpClient CreateClient(Uri endpoint)
        {
            return new HttpClient(new Handler(this))
            {
                BaseAddress = endpoint,
                Timeout = Timeout.InfiniteTimeSpan,
            };
        }

        public object CreateAssistantMessage(string id, string text)
        {
            return new
            {
                info = new
                {
                    id,
                    role = "assistant",
                    time = new
                    {
                        created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    },
                },
                parts = new object[]
                {
                    new
                    {
                        type = "text",
                        text,
                    },
                },
            };
        }

        public void SetMessages(string sessionId, IReadOnlyList<object> messages)
        {
            lock (_sync)
            {
                _messagesBySession[sessionId] = JsonSerializer.Serialize(messages);
            }
        }

        public void SetProviderPayload(object payload)
        {
            lock (_sync)
            {
                _providerPayloadJson = JsonSerializer.Serialize(payload);
            }
        }

        public void SetProviderPayload(string workspace, object payload)
        {
            lock (_sync)
            {
                _providerPayloadJsonByDirectory[NormalizeDirectory(workspace)] = JsonSerializer.Serialize(payload);
            }
        }

        public void SetAgentsPayload(object payload)
        {
            lock (_sync)
            {
                _agentsPayloadJson = JsonSerializer.Serialize(payload);
            }
        }

        public void SetCommandsPayload(object payload)
        {
            lock (_sync)
            {
                _commandsPayloadJson = JsonSerializer.Serialize(payload);
            }
        }

        public void SetSessionCatalogPayload(object payload)
        {
            lock (_sync)
            {
                _sessionCatalogPayloadJson = JsonSerializer.Serialize(payload);
            }
        }

        public void SetSessionCatalogPayload(string workspace, object payload)
        {
            lock (_sync)
            {
                _sessionCatalogPayloadJsonByDirectory[NormalizeDirectory(workspace)] = JsonSerializer.Serialize(payload);
            }
        }

        public void SetPermissionPayload(object payload)
        {
            lock (_sync)
            {
                _permissionPayloadJson = JsonSerializer.Serialize(payload);
            }
        }

        public void SetQuestionPayload(object payload)
        {
            lock (_sync)
            {
                _questionPayloadJson = JsonSerializer.Serialize(payload);
            }
        }

        public void PushGlobalEvent(string? directory, string type, object properties)
        {
            PushGlobalEnvelope(directory, new
            {
                type,
                properties,
            });
        }

        public void PushGlobalEnvelope(string? directory, object payload)
        {
            PushGlobalRaw(JsonSerializer.Serialize(directory is null
                ? new Dictionary<string, object?> { ["payload"] = payload }
                : new Dictionary<string, object?> { ["directory"] = directory, ["payload"] = payload }));
        }

        public void PushGlobalServerConnected()
        {
            PushGlobalEnvelope(null, new
            {
                type = "server.connected",
                properties = new { },
            });
        }

        public void PushGlobalHeartbeat()
        {
            PushGlobalEnvelope(null, new
            {
                type = "server.heartbeat",
                properties = new { },
            });
        }

        public void PushGlobalRaw(string json)
        {
            SseStream[] streams;
            lock (_sync)
            {
                streams = _globalEventStreams.ToArray();
            }

            foreach (var stream in streams)
            {
                stream.WriteEvent(json);
            }
        }

        public void CloseGlobalEventStreams()
        {
            SseStream[] streams;
            lock (_sync)
            {
                streams = _globalEventStreams.ToArray();
                _globalEventStreams.Clear();
            }

            foreach (var stream in streams)
            {
                stream.Complete();
            }
        }

        public void Dispose()
        {
            CloseGlobalEventStreams();
        }

        private HttpResponseMessage Handle(HttpRequestMessage request)
        {
            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            var observation = RecordRequest(request, path);
            if (request.Method == HttpMethod.Get && path == "/global/health")
            {
                return JsonResponse(new { ok = true });
            }

            if (request.Method == HttpMethod.Get && path == "/provider")
            {
                Interlocked.Increment(ref _providerRequestCount);
                lock (_sync)
                {
                    return RawJsonResponse(GetDirectoryPayload(_providerPayloadJsonByDirectory, _providerPayloadJson, observation.EffectiveDirectory));
                }
            }

            if (request.Method == HttpMethod.Get && path == "/agent")
            {
                Interlocked.Increment(ref _agentRequestCount);
                lock (_sync)
                {
                    return RawJsonResponse(_agentsPayloadJson);
                }
            }

            if (request.Method == HttpMethod.Get && path == "/command")
            {
                Interlocked.Increment(ref _commandRequestCount);
                lock (_sync)
                {
                    return RawJsonResponse(_commandsPayloadJson);
                }
            }

            if (request.Method == HttpMethod.Post && path == "/session")
            {
                Interlocked.Increment(ref _createSessionRequestCount);
                var createdSessionId = $"ses_{Interlocked.Increment(ref _sessionCounter)}";
                lock (_sync)
                {
                    _sessionIds.Add(createdSessionId);
                    if (!string.IsNullOrWhiteSpace(observation.EffectiveDirectory))
                    {
                        _sessionDirectories[createdSessionId] = observation.EffectiveDirectory!;
                    }
                }

                return JsonResponse(CreateSessionInfo(createdSessionId, observation.EffectiveDirectory));
            }

            if (request.Method == HttpMethod.Get && path == "/session")
            {
                lock (_sync)
                {
                    return RawJsonResponse(GetDirectoryPayload(_sessionCatalogPayloadJsonByDirectory, _sessionCatalogPayloadJson, observation.EffectiveDirectory));
                }
            }

            if (request.Method == HttpMethod.Get && path == "/event")
            {
                lock (_sync)
                {
                    _eventRequestPaths.Add(request.RequestUri?.PathAndQuery ?? path);
                }

                if (RejectFilteredEventStreams && !string.IsNullOrWhiteSpace(request.RequestUri?.Query))
                {
                    return new HttpResponseMessage(HttpStatusCode.NotFound);
                }

                var stream = new SseStream();
                stream.WriteEvent(JsonSerializer.Serialize(new
                {
                    type = "server.connected",
                    properties = new { },
                }));

                var response = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(stream),
                };
                response.Content.Headers.ContentType = MediaTypeHeaderValue.Parse("text/event-stream");
                return response;
            }

            if (request.Method == HttpMethod.Get && path == "/global/event")
            {
                lock (_sync)
                {
                    _globalEventRequestPaths.Add(request.RequestUri?.PathAndQuery ?? path);
                }

                if (request.Headers.TryGetValues("Last-Event-ID", out _))
                {
                    Interlocked.Increment(ref _lastEventIdRequestCount);
                }

                if (GlobalEventStatusCode != HttpStatusCode.OK)
                {
                    return new HttpResponseMessage(GlobalEventStatusCode)
                    {
                        Content = new StringContent("global event unavailable"),
                    };
                }

                var stream = new SseStream();
                lock (_sync)
                {
                    _globalEventStreams.Add(stream);
                }

                if (EmitRawGlobalFirstEvent)
                {
                    stream.WriteEvent(JsonSerializer.Serialize(new
                    {
                        type = "server.connected",
                    }));
                }
                else
                {
                    stream.WriteEvent(JsonSerializer.Serialize(new
                    {
                        payload = new
                        {
                            type = "server.connected",
                            properties = new { },
                        },
                    }));
                }

                var response = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(stream),
                };
                response.Content.Headers.ContentType = MediaTypeHeaderValue.Parse("text/event-stream");
                return response;
            }

            if (request.Method == HttpMethod.Get && path == "/session/status")
            {
                Dictionary<string, object> statuses;
                lock (_sync)
                {
                    statuses = _sessionIds.ToDictionary(static id => id, static _ => (object)new { type = "idle" }, StringComparer.Ordinal);
                }

                return JsonResponse(statuses);
            }

            if (TryGetSessionPath(path, out var sessionId, out var suffix))
            {
                if (request.Method == HttpMethod.Get && string.IsNullOrEmpty(suffix))
                {
                    string? directory;
                    lock (_sync)
                    {
                        _sessionDirectories.TryGetValue(sessionId, out directory);
                    }

                    return JsonResponse(CreateSessionInfo(sessionId, directory ?? observation.EffectiveDirectory));
                }

                if (request.Method == HttpMethod.Get && suffix == "/message")
                {
                    lock (_sync)
                    {
                        return RawJsonResponse(_messagesBySession.TryGetValue(sessionId, out var messages)
                            ? messages
                            : "[]");
                    }
                }

                if (request.Method == HttpMethod.Get && suffix == "/todo")
                {
                    return JsonResponse(Array.Empty<object>());
                }

                if (request.Method == HttpMethod.Get && suffix == "/turns")
                {
                    return JsonResponse(new { turns = Array.Empty<object>() });
                }

                if (request.Method == HttpMethod.Get && suffix == "/children")
                {
                    return JsonResponse(Array.Empty<object>());
                }

                if (request.Method == HttpMethod.Post && suffix == "/abort")
                {
                    return JsonResponse(new { ok = true });
                }

                if (request.Method == HttpMethod.Post && suffix == "/shell")
                {
                    return JsonResponse(new { ok = true });
                }

                if (request.Method == HttpMethod.Post && suffix == "/prompt_async")
                {
                    lock (_sync)
                    {
                        _promptSessionIds.Add(sessionId);
                    }

                    return JsonResponse(new { ok = true });
                }
            }

            if (request.Method == HttpMethod.Get && path == "/permission")
            {
                lock (_sync)
                {
                    return RawJsonResponse(_permissionPayloadJson);
                }
            }

            if (request.Method == HttpMethod.Post && path.StartsWith("/permission/", StringComparison.Ordinal) && path.EndsWith("/reply", StringComparison.Ordinal))
            {
                return JsonResponse(new { ok = true });
            }

            if (request.Method == HttpMethod.Get && path == "/question")
            {
                lock (_sync)
                {
                    return RawJsonResponse(_questionPayloadJson);
                }
            }

            if (request.Method == HttpMethod.Post && path.StartsWith("/question/", StringComparison.Ordinal) && (path.EndsWith("/reply", StringComparison.Ordinal) || path.EndsWith("/reject", StringComparison.Ordinal)))
            {
                return JsonResponse(new { ok = true });
            }

            if (request.Method == HttpMethod.Get && path == "/find/file")
            {
                return JsonResponse(Array.Empty<object>());
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound)
            {
                Content = new StringContent(path),
            };
        }

        private ObservedRequest RecordRequest(HttpRequestMessage request, string path)
        {
            var pathAndQuery = request.RequestUri?.PathAndQuery ?? path;
            var directoryHeader = GetDirectoryHeader(request);
            var directoryQuery = GetQueryParameter(request.RequestUri, "directory");
            var effectiveDirectory = NormalizeOptionalDirectory(directoryQuery) ?? NormalizeOptionalDirectory(directoryHeader);
            var observation = new ObservedRequest(request.Method.Method, pathAndQuery, path, directoryHeader, directoryQuery, effectiveDirectory);
            lock (_sync)
            {
                _requests.Add(observation);
            }

            return observation;
        }

        private static object CreateSessionInfo(string sessionId, string? directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                return new { id = sessionId, title = "New session" };
            }

            return new { id = sessionId, title = "New session", directory };
        }

        private static string GetDirectoryPayload(IReadOnlyDictionary<string, string> payloads, string fallback, string? directory)
        {
            return !string.IsNullOrWhiteSpace(directory) && payloads.TryGetValue(NormalizeDirectory(directory), out var payload)
                ? payload
                : fallback;
        }

        private static string? GetDirectoryHeader(HttpRequestMessage request)
        {
            return request.Headers.TryGetValues("x-opencode-directory", out var values)
                ? Uri.UnescapeDataString(values.FirstOrDefault() ?? string.Empty)
                : null;
        }

        private static string? GetQueryParameter(Uri? uri, string name)
        {
            var query = uri?.Query;
            if (string.IsNullOrWhiteSpace(query))
            {
                return null;
            }

            foreach (var segment in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var equalsIndex = segment.IndexOf('=', StringComparison.Ordinal);
                var key = equalsIndex < 0 ? segment : segment[..equalsIndex];
                if (!string.Equals(Uri.UnescapeDataString(key), name, StringComparison.Ordinal))
                {
                    continue;
                }

                var value = equalsIndex < 0 ? string.Empty : segment[(equalsIndex + 1)..];
                return Uri.UnescapeDataString(value.Replace("+", " ", StringComparison.Ordinal));
            }

            return null;
        }

        private static string? NormalizeOptionalDirectory(string? directory)
        {
            return string.IsNullOrWhiteSpace(directory) ? null : NormalizeDirectory(directory);
        }

        private static string NormalizeDirectory(string directory)
        {
            return Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }

        private static bool TryGetSessionPath(string path, out string sessionId, out string suffix)
        {
            sessionId = string.Empty;
            suffix = string.Empty;
            const string prefix = "/session/";
            if (!path.StartsWith(prefix, StringComparison.Ordinal))
            {
                return false;
            }

            var rest = path[prefix.Length..];
            var slashIndex = rest.IndexOf('/', StringComparison.Ordinal);
            if (slashIndex < 0)
            {
                sessionId = Uri.UnescapeDataString(rest);
                return !string.IsNullOrWhiteSpace(sessionId);
            }

            sessionId = Uri.UnescapeDataString(rest[..slashIndex]);
            suffix = rest[slashIndex..];
            return !string.IsNullOrWhiteSpace(sessionId);
        }

        private static HttpResponseMessage JsonResponse(object payload)
        {
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"),
            };
        }

        private static HttpResponseMessage RawJsonResponse(string json)
        {
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            };
        }

        private sealed class Handler(MultiSessionOpenCodeServer server) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                return Task.FromResult(server.Handle(request));
            }
        }

        public sealed record ObservedRequest(
            string Method,
            string PathAndQuery,
            string Path,
            string? DirectoryHeader,
            string? DirectoryQuery,
            string? EffectiveDirectory);
    }

    private sealed class SseStream : Stream
    {
        private readonly Channel<byte[]> _chunks = Channel.CreateUnbounded<byte[]>();
        private byte[]? _currentChunk;
        private int _currentOffset;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public void WriteEvent(string json)
        {
            _chunks.Writer.TryWrite(Encoding.UTF8.GetBytes($"data: {json}\n\n"));
        }

        public void Complete()
        {
            _chunks.Writer.TryComplete();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            return ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (TryCopyCurrentChunk(buffer.Span, out var copied))
            {
                return copied;
            }

            while (await _chunks.Reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false))
            {
                if (!_chunks.Reader.TryRead(out var chunk))
                {
                    continue;
                }

                _currentChunk = chunk;
                _currentOffset = 0;
                if (TryCopyCurrentChunk(buffer.Span, out copied))
                {
                    return copied;
                }
            }

            return 0;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _chunks.Writer.TryComplete();
            }

            base.Dispose(disposing);
        }

        private bool TryCopyCurrentChunk(Span<byte> buffer, out int copied)
        {
            copied = 0;
            if (_currentChunk is null)
            {
                return false;
            }

            var remaining = _currentChunk.Length - _currentOffset;
            if (remaining <= 0)
            {
                _currentChunk = null;
                _currentOffset = 0;
                return false;
            }

            copied = Math.Min(buffer.Length, remaining);
            _currentChunk.AsSpan(_currentOffset, copied).CopyTo(buffer);
            _currentOffset += copied;
            if (_currentOffset >= _currentChunk.Length)
            {
                _currentChunk = null;
                _currentOffset = 0;
            }

            return true;
        }
    }
}
