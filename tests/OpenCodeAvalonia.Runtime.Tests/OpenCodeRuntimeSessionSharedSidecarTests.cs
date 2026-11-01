using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed partial class OpenCodeRuntimeSessionSharedSidecarTests
{
    private const string ActiveSessionDeletedErrorForTest = "The active OpenCode session was deleted. Retained transcript state remains inspectable, but this Runtime cannot recreate the deleted session.";

    [Fact]
    public async Task BuiltInNullPersistenceLeaseUsesPrivateStateRootIndependentOfTranscriptAndAmbientRoots()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var transcriptRoot = Path.Combine(Path.GetTempPath(), "oca-transcript-state-" + Guid.NewGuid().ToString("N"));
        var ambientRoot = Path.Combine(Path.GetTempPath(), "oca-ambient-state-" + Guid.NewGuid().ToString("N"));
        var original = Environment.GetEnvironmentVariable(OpenCodeSidecarConnectionSecurity.SidecarEnvironmentRootEnvironmentVariable);
        try
        {
            Environment.SetEnvironmentVariable(OpenCodeSidecarConnectionSecurity.SidecarEnvironmentRootEnvironmentVariable, ambientRoot);
            await using var session = CreateSession(
                server,
                leaseProvider,
                new OpenCodeRuntimeConfiguration
                {
                    WorkspacePath = Path.GetTempPath(),
                    CreateSessionOnStart = false,
                },
                storageRoot: transcriptRoot,
                persistenceOptions: null);

            await session.InitializeAsync();

            var request = Assert.Single(leaseProvider.Requests);
            Assert.Equal(
                OpenCodeSidecarConnectionSecurity.ResolvePrivateSidecarStateRoot(null),
                request.SidecarEnvironmentRoot);
            Assert.NotEqual(Path.GetFullPath(transcriptRoot), request.SidecarEnvironmentRoot);
            Assert.NotEqual(Path.GetFullPath(ambientRoot), request.SidecarEnvironmentRoot);
            Assert.Equal(OpenCodeSessionState.Ready, session.State);
        }
        finally
        {
            Environment.SetEnvironmentVariable(OpenCodeSidecarConnectionSecurity.SidecarEnvironmentRootEnvironmentVariable, original);
        }
    }

    [Fact]
    public async Task BuiltInApprovedPrivateStateOverrideIsNormalizedAndPropagatedToLease()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var overrideRoot = Path.Combine(
            Path.GetTempPath(),
            "oca-approved-sidecar-state",
            "profile",
            "..",
            "profile");
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            CreateSessionOnStart = false,
            PrivateSidecarStateRoot = $"  {overrideRoot}  ",
        });

        await session.InitializeAsync();

        var request = Assert.Single(leaseProvider.Requests);
        Assert.Equal(Path.GetFullPath(overrideRoot), request.SidecarEnvironmentRoot);
        Assert.Equal(OpenCodeSessionState.Ready, session.State);
    }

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
    public async Task ExternalServerEndpointUsesServerWorkspacePathHeaderAndWorkspaceMatching()
    {
        using var server = new MultiSessionOpenCodeServer(new Uri("http://external.test/"));
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient) { ThrowOnAcquire = true };
        server.SetSessionInfo("ses-wsl", "/home/operator/repo");
        server.SetSessionInfo("ses-local", Path.GetTempPath());
        server.SetSessionCatalogPayload(new object[]
        {
            new { id = "ses-wsl", title = "WSL", directory = "/home/operator/repo" },
            new { id = "ses-local", title = "Local", directory = Path.GetTempPath() },
        });
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            ServerEndpoint = server.Endpoint,
            ServerWorkspacePath = "/home/operator/repo",
            CreateSessionOnStart = false,
        });

        await session.InitializeAsync();

        Assert.Contains("/home/operator/repo", server.WorkspaceHeaders);
        Assert.DoesNotContain(Path.GetTempPath(), server.WorkspaceHeaders);
        Assert.NotNull(await ((IOpenCodeSessionCatalogSession)session).GetSessionAsync("ses-wsl"));
        Assert.Null(await ((IOpenCodeSessionCatalogSession)session).GetSessionAsync("ses-local"));
        var catalog = await ((IOpenCodeSessionCatalogSession)session).ListSessionsAsync();
        Assert.Contains(catalog, item => item.Reference.SessionId == "ses-wsl");
        Assert.DoesNotContain(catalog, item => item.Reference.SessionId == "ses-local");
    }

    [Fact]
    public async Task ManagedWslRuntimeUsesTargetPathHeaderAndTargetLeaseIdentity()
    {
        var managedWslStorage = CreateManagedWslEnvironmentStorageRoot();
        try
        {
            using var server = new MultiSessionOpenCodeServer();
            var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
            server.SetSessionInfo("ses-wsl", "/home/operator/repo");
            await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = @"\\wsl.localhost\Ubuntu\home\operator\repo",
                AcquisitionKind = OpenCodeRuntimeAcquisitionKind.ManagedWsl,
                ExecutionTarget = new OpenCodeRuntimeExecutionTarget(OpenCodeRuntimeTargetKind.WslDistro, "Ubuntu", "/home/operator/repo"),
                CreateSessionOnStart = false,
            }, managedWslStorage.StorageRoot);

            await session.InitializeAsync();

            var request = Assert.Single(leaseProvider.Requests);
            Assert.Equal(OpenCodeRuntimeAcquisitionKind.ManagedWsl, request.AcquisitionKind);
            Assert.Equal(OpenCodeRuntimeTargetKind.WslDistro, request.TargetKind);
            Assert.Equal("Ubuntu", request.TargetAuthority);
            Assert.Equal("/home/operator/repo", request.NormalizedWorkspacePath);
            Assert.NotNull(request.ManagedWslStateScope);
            Assert.Equal("source-dev", request.ManagedWslStateScope!.EnvironmentLabel);
            Assert.Contains("/home/operator/repo", server.WorkspaceHeaders);
            Assert.DoesNotContain(@"\\wsl.localhost\Ubuntu\home\operator\repo", server.WorkspaceHeaders);
            Assert.Equal(OpenCodeRuntimeAcquisitionKind.ManagedWsl, session.AcquisitionKind);
        }
        finally
        {
            Directory.Delete(managedWslStorage.EnvironmentRoot, recursive: true);
        }
    }

    [Fact]
    public async Task ExternalServerEndpointPreservesRootServerWorkspacePath()
    {
        using var server = new MultiSessionOpenCodeServer(new Uri("http://external.test/"));
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient) { ThrowOnAcquire = true };
        server.SetSessionInfo("ses-root", "/");
        server.SetSessionCatalogPayload(new object[]
        {
            new { id = "ses-root", title = "Root", directory = "/" },
        });
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            ServerEndpoint = server.Endpoint,
            ServerWorkspacePath = "/",
            CreateSessionOnStart = false,
        });

        await session.InitializeAsync();

        Assert.Contains("/", server.WorkspaceHeaders);
        Assert.NotNull(await ((IOpenCodeSessionCatalogSession)session).GetSessionAsync("ses-root"));
        var catalog = await ((IOpenCodeSessionCatalogSession)session).ListSessionsAsync();
        Assert.Contains(catalog, item => item.Reference.SessionId == "ses-root");
    }

    [Fact]
    public void ExternalServerEndpointRejectsServerWorkspacePathThatNormalizesEmpty()
    {
        using var server = new MultiSessionOpenCodeServer(new Uri("http://external.test/"));
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient) { ThrowOnAcquire = true };

        Assert.Throws<ArgumentException>(() => CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            ServerEndpoint = server.Endpoint,
            ServerWorkspacePath = "///",
            CreateSessionOnStart = false,
        }));

        Assert.Equal(0, leaseProvider.AcquireCount);
    }

    [Fact]
    public async Task BuiltInRuntimeIgnoresServerWorkspacePathByFailingClosedBeforeLeaseAcquire()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient) { ThrowOnAcquire = true };

        await Assert.ThrowsAsync<ArgumentException>(async () =>
        {
            await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = Path.GetTempPath(),
                ServerWorkspacePath = "/home/operator/repo",
                CreateSessionOnStart = false,
            });
            await session.InitializeAsync();
        });

        Assert.Equal(0, leaseProvider.AcquireCount);
    }

    [Fact]
    public void ExternalEndpointAcquisitionWithoutEndpointFailsClosedBeforeLeaseAcquire()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient) { ThrowOnAcquire = true };

        var exception = Assert.Throws<ArgumentException>(() => CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            AcquisitionKind = OpenCodeRuntimeAcquisitionKind.ExternalEndpoint,
            CreateSessionOnStart = false,
        }));

        Assert.Contains("External endpoint acquisition requires ServerEndpoint", exception.Message, StringComparison.Ordinal);
        Assert.Equal(0, leaseProvider.AcquireCount);
    }

    [Fact]
    public void BuiltInRuntimeRejectsWslExecutionTargetWithoutManagedAcquisitionOrEndpoint()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient) { ThrowOnAcquire = true };

        var exception = Assert.Throws<ArgumentException>(() => CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            ExecutionTarget = new OpenCodeRuntimeExecutionTarget(OpenCodeRuntimeTargetKind.WslDistro, "Ubuntu", "/home/operator/repo"),
            CreateSessionOnStart = false,
        }));

        Assert.Contains("WSL distro execution target requires managed WSL acquisition or an external ServerEndpoint", exception.Message, StringComparison.Ordinal);
        Assert.Equal(0, leaseProvider.AcquireCount);
    }

    [Fact]
    public void ManagedWslAcquisitionRejectsServerEndpointBeforeLeaseAcquire()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient) { ThrowOnAcquire = true };

        var exception = Assert.Throws<ArgumentException>(() => CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = @"\\wsl.localhost\Ubuntu\home\operator\repo",
            ServerEndpoint = server.Endpoint,
            AcquisitionKind = OpenCodeRuntimeAcquisitionKind.ManagedWsl,
            ExecutionTarget = new OpenCodeRuntimeExecutionTarget(OpenCodeRuntimeTargetKind.WslDistro, "Ubuntu", "/home/operator/repo"),
            CreateSessionOnStart = false,
        }));

        Assert.Contains("Managed WSL acquisition must not specify ServerEndpoint", exception.Message, StringComparison.Ordinal);
        Assert.Equal(0, leaseProvider.AcquireCount);
    }

    [Fact]
    public void ManagedWslAcquisitionRequiresWslExecutionTargetBeforeLeaseAcquire()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient) { ThrowOnAcquire = true };

        var exception = Assert.Throws<ArgumentException>(() => CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = @"\\wsl.localhost\Ubuntu\home\operator\repo",
            AcquisitionKind = OpenCodeRuntimeAcquisitionKind.ManagedWsl,
            CreateSessionOnStart = false,
        }));

        Assert.Contains("Managed WSL acquisition requires a WSL distro execution target", exception.Message, StringComparison.Ordinal);
        Assert.Equal(0, leaseProvider.AcquireCount);
    }

    [Fact]
    public void ManagedWslAcquisitionRequiresAuthorityBeforeLeaseAcquire()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient) { ThrowOnAcquire = true };

        var exception = Assert.Throws<ArgumentException>(() => CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = @"\\wsl.localhost\Ubuntu\home\operator\repo",
            AcquisitionKind = OpenCodeRuntimeAcquisitionKind.ManagedWsl,
            ExecutionTarget = new OpenCodeRuntimeExecutionTarget(OpenCodeRuntimeTargetKind.WslDistro, " ", "/home/operator/repo"),
            CreateSessionOnStart = false,
        }));

        Assert.Contains("Managed WSL acquisition requires an explicit WSL distro/authority", exception.Message, StringComparison.Ordinal);
        Assert.Contains("matching exactly 'Ubuntu' or 'Ubuntu-' followed by ASCII letters, digits, dot, underscore, or hyphen", exception.Message, StringComparison.Ordinal);
        Assert.Equal(0, leaseProvider.AcquireCount);
    }

    [Fact]
    public void ManagedWslAcquisitionRequiresAbsoluteLinuxPathBeforeLeaseAcquire()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient) { ThrowOnAcquire = true };

        var exception = Assert.Throws<ArgumentException>(() => CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = @"\\wsl.localhost\Ubuntu\home\operator\repo",
            AcquisitionKind = OpenCodeRuntimeAcquisitionKind.ManagedWsl,
            ExecutionTarget = new OpenCodeRuntimeExecutionTarget(OpenCodeRuntimeTargetKind.WslDistro, "Ubuntu", "home/simoy/repo"),
            CreateSessionOnStart = false,
        }));

        Assert.Contains("Managed WSL acquisition requires an absolute Linux workspace path", exception.Message, StringComparison.Ordinal);
        Assert.Equal(0, leaseProvider.AcquireCount);
    }

    [Fact]
    public async Task AdvancedServerEndpointRejectsUnsafeUriShapeWithoutSidecarLease()
    {
        using var server = new MultiSessionOpenCodeServer(new Uri("http://external.test/"));
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient) { ThrowOnAcquire = true };
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            ServerEndpoint = new Uri("http://external.test/api?auth_token=unsafe"),
            CreateSessionOnStart = false,
        });

        await Assert.ThrowsAsync<ArgumentException>(() => session.InitializeAsync());

        Assert.Equal(0, leaseProvider.AcquireCount);
    }

    [Fact]
    public async Task BuiltInRuntimeRequestsUseGeneratedAuthorizationAndWorkspaceHeader()
    {
        using var server = new MultiSessionOpenCodeServer();
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient)
        {
            Credentials = credentials,
        };
        var workspace = Path.Combine(Path.GetTempPath(), "auth-workspace");
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });

        await session.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        Assert.All(server.AuthorizationHeaders, header => Assert.Equal(credentials.Authorization.ToString(), header));
        Assert.Contains(workspace, server.WorkspaceHeaders);
        Assert.DoesNotContain(server.GlobalEventRequests, request => !string.IsNullOrWhiteSpace(request.WorkspaceHeader));
    }

    [Fact]
    public async Task BuiltInRuntimeFailsClosedOnUnauthorizedWithoutUnauthenticatedRetry()
    {
        using var server = new MultiSessionOpenCodeServer
        {
            ExpectedAuthorization = "Basic wrong",
        };
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");
        var encodedAuthorization = LowercasePercentHex(Uri.EscapeDataString(credentials.Authorization.ToString()));
        var formAuthorization = "Basic+" + LowercasePercentHex(Uri.EscapeDataString(credentials.Authorization.Parameter!));
        server.UnauthorizedBody = $"Unauthorized {credentials.Password} {credentials.Authorization} {credentials.Authorization.Parameter} {encodedAuthorization} {formAuthorization}";
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient)
        {
            Credentials = credentials,
        };
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            CreateSessionOnStart = false,
        });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => session.InitializeAsync());

        Assert.Contains("status 401", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(credentials.Password, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(credentials.Authorization.ToString(), error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(credentials.Authorization.Parameter!, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(encodedAuthorization, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(formAuthorization, error.Message, StringComparison.Ordinal);
        Assert.Contains("Basic <redacted>", error.Message, StringComparison.Ordinal);
        Assert.Contains("Basic+<redacted>", error.Message, StringComparison.Ordinal);
        Assert.Equal(1, server.UnauthorizedRequestCount);
        Assert.Single(server.AuthorizationHeaders);
        Assert.Equal(credentials.Authorization.ToString(), Assert.Single(server.AuthorizationHeaders));
        Assert.Equal(OpenCodeSessionState.Faulted, session.State);
        Assert.Equal(error.Message, session.LastError);
        Assert.Equal(1, leaseProvider.ReleaseCount);
        Assert.Equal(0, leaseProvider.ActiveLeaseCount);
        Assert.Empty(server.EventRequestPaths);
    }

    [Fact]
    public async Task BuiltInRuntimeFailsClosedOnForbiddenWithoutUnauthenticatedRetry()
    {
        using var server = new MultiSessionOpenCodeServer
        {
            ExpectedAuthorization = "Basic wrong",
            AuthenticationFailureStatusCode = HttpStatusCode.Forbidden,
        };
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient)
        {
            Credentials = credentials,
        };
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            CreateSessionOnStart = false,
        });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => session.InitializeAsync());

        Assert.Contains("status 403", error.Message, StringComparison.Ordinal);
        Assert.Equal(1, server.UnauthorizedRequestCount);
        Assert.Single(server.AuthorizationHeaders);
        Assert.Equal(credentials.Authorization.ToString(), Assert.Single(server.AuthorizationHeaders));
        Assert.Equal(OpenCodeSessionState.Faulted, session.State);
        Assert.Equal(error.Message, session.LastError);
        Assert.Equal(1, leaseProvider.ReleaseCount);
        Assert.Equal(0, leaseProvider.ActiveLeaseCount);
        Assert.Empty(server.EventRequestPaths);
        Assert.Empty(server.GlobalEventRequestPaths);
    }

    private static string LowercasePercentHex(string value)
    {
        return value
            .Replace("%2B", "%2b", StringComparison.Ordinal)
            .Replace("%2F", "%2f", StringComparison.Ordinal)
            .Replace("%3D", "%3d", StringComparison.Ordinal);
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

        server.SetMessages(second.SessionId, [server.CreateAssistantMessage(second.SessionId, "msg_second_after_dispose", "SECOND AFTER DISPOSE")]);
        server.PushGlobalEvent(Path.GetTempPath(), "message.updated", new { sessionID = second.SessionId });
        await WaitUntilAsync(() => HasText(second, "SECOND AFTER DISPOSE"), TimeSpan.FromSeconds(3));

        await second.SubmitAsync("prove second session still uses shared endpoint");

        Assert.Contains(second.SessionId, server.PromptSessionIds);

        await second.DisposeAsync();

        Assert.Equal(2, leaseProvider.ReleaseCount);
        Assert.Equal(0, leaseProvider.ActiveLeaseCount);
    }

    [Fact]
    public async Task ManagedGlobalHubUsesOnlyGlobalEventStreamAfterSubmit()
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
        var transcriptRequestsAfterBaseline = server.CompactionCatalogRequestCount;
        await session.SubmitAsync("managed topology must remain event driven");

        Assert.Equal(transcriptRequestsAfterBaseline, server.CompactionCatalogRequestCount);
        Assert.Empty(server.EventRequestPaths);
        Assert.DoesNotContain(
            session.ExportDiagnosticSnapshot().Events,
            entry => string.Equals(entry.Kind, "advanced-polling", StringComparison.Ordinal)
                || string.Equals(entry.Action, "fast-transcript-repair", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Parity", "DesktopSynchronization")]
    public async Task ManagedReconnectBaselineFailureKeepsWritesClosedWhileReducingAcceptedEvents()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-baseline-failure");
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });

        await session.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        var baselineEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseBaseline = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        server.GateCompactionCatalogRoute(session.SessionId, baselineEntered, releaseBaseline);
        server.CloseGlobalEventStreams();
        await baselineEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count >= 2, TimeSpan.FromSeconds(3));

        var promptRequests = server.PromptSessionIds.Count;
        var submitError = await Assert.ThrowsAsync<InvalidOperationException>(() => session.SubmitAsync("must remain closed"));
        Assert.Contains("no longer owns write admission", submitError.Message, StringComparison.Ordinal);
        Assert.Equal(promptRequests, server.PromptSessionIds.Count);

        server.SetMessages(session.SessionId, [server.CreateAssistantMessage(session.SessionId, "msg-discarded-baseline", "MUST NOT PROJECT")]);
        server.PushGlobalEvent(workspace, "message.updated", new
        {
            sessionID = session.SessionId,
            info = new
            {
                id = "msg-accepted-event",
                sessionID = session.SessionId,
                role = "assistant",
                time = new { created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() },
            },
        });
        server.PushGlobalEvent(workspace, "message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = "part-accepted-event",
                messageID = "msg-accepted-event",
                sessionID = session.SessionId,
                type = "text",
                text = "EVENT PROJECTED",
            },
        });
        await WaitUntilAsync(
            () => session.Messages.Any(message => HasText(message, "EVENT PROJECTED")),
            TimeSpan.FromSeconds(3));
        Assert.DoesNotContain(session.Messages, message => HasText(message, "MUST NOT PROJECT"));

        server.CompactionCatalogStatusCode = HttpStatusCode.InternalServerError;
        releaseBaseline.TrySetResult(true);

        await WaitUntilAsync(() => session.State == OpenCodeSessionState.Faulted, TimeSpan.FromSeconds(3));
        Assert.Contains(session.Messages, message => HasText(message, "EVENT PROJECTED"));
        Assert.DoesNotContain(session.Messages, message => HasText(message, "MUST NOT PROJECT"));
    }

    [Fact]
    public async Task SharedManagedSessionsShareBootstrapFactsAndKeepSessionOverlaysIsolated()
    {
        using var server = new MultiSessionOpenCodeServer();
        server.SetProviderPayload(new
        {
            connected = new[] { "openai" },
            @default = new { providerID = "openai", modelID = "gpt-shared" },
            all = new object[]
            {
                new
                {
                    id = "openai",
                    name = "OpenAI",
                    models = new Dictionary<string, object>
                    {
                        ["gpt-shared"] = new
                        {
                            id = "gpt-shared",
                            providerID = "openai",
                            name = "GPT Shared",
                            capabilities = new { reasoning = false },
                            limit = new { context = 128_000 },
                            variants = new Dictionary<string, object?> { ["low"] = null, ["high"] = null },
                        },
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
        Assert.Equal(["low", "high"], Assert.Single(first.Capabilities.AvailableModels).Variants);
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
    public async Task ManagedBootstrapRetainsUnknownContextAndUsesSingularEffectiveDefault()
    {
        using var server = new MultiSessionOpenCodeServer();
        server.SetProviderPayload(new
        {
            connected = new[] { "openai" },
            @default = new { providerID = "openai", modelID = "no-context" },
            all = new object[]
            {
                new
                {
                    id = "openai",
                    name = "OpenAI",
                    models = new Dictionary<string, object>
                    {
                        ["known-context"] = new
                        {
                            id = "known-context",
                            providerID = "openai",
                            name = "Known Context",
                            capabilities = new { reasoning = false },
                            limit = new { context = 64_000 },
                        },
                        ["no-context"] = new
                        {
                            id = "no-context",
                            providerID = "openai",
                            name = "No Context",
                            capabilities = new { reasoning = true },
                            limit = new { },
                            variants = new Dictionary<string, object?> { ["careful"] = null },
                        },
                    },
                },
            },
        });
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.Combine(Path.GetTempPath(), "opencodeavalonia-optional-provider-context"),
            CreateSessionOnStart = false,
        });

        await session.InitializeAsync();

        Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, session.RuntimeBootstrapFacts.ProviderRouteState);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, session.Capabilities.ProviderCatalogRouteState);
        Assert.Equal(2, session.Capabilities.AvailableModels.Count);
        Assert.Equal(64_000, session.Capabilities.AvailableModels.Single(model => model.ModelId == "known-context").ContextWindowTokens);
        var noContext = session.Capabilities.AvailableModels.Single(model => model.ModelId == "no-context");
        Assert.Null(noContext.ContextWindowTokens);
        Assert.Equal(["careful"], noContext.Variants);
        Assert.Equal(new OpenCodeModelSelection("openai", "no-context"), session.Capabilities.CurrentModel);
    }

    [Fact]
    public async Task SharedManagedSessionsCacheSupportedEmptyProviderFacts()
    {
        using var server = new MultiSessionOpenCodeServer();
        server.SetProviderPayload(new
        {
            connected = Array.Empty<string>(),
            @default = (object?)null,
            all = Array.Empty<object>(),
        });
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-supported-empty-provider");
        await using var first = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = false,
        });
        await using var second = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = false,
        });

        await first.InitializeAsync();
        await second.InitializeAsync();

        Assert.Equal(1, server.ProviderRequestCount);
        Assert.All(new[] { first, second }, session =>
        {
            Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, session.RuntimeBootstrapFacts.ProviderRouteState);
            Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, session.Capabilities.ProviderCatalogRouteState);
            Assert.Empty(session.Capabilities.AvailableModels);
            Assert.Null(session.Capabilities.CurrentModel);
        });
    }

    [Fact]
    public async Task SharedManagedSessionReloadsProviderFactsAfterUnknownResult()
    {
        using var server = new MultiSessionOpenCodeServer();
        server.SetProviderPayload(new { all = Array.Empty<object>() });
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-provider-recovery");
        await using var first = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = false,
        });

        await first.InitializeAsync();
        Assert.Equal(OpenCodeRuntimeRouteSupport.Unknown, first.Capabilities.ProviderCatalogRouteState);

        server.SetProviderPayload(new
        {
            connected = new[] { "openai" },
            @default = new { providerID = "openai", modelID = "recovered" },
            all = new object[]
            {
                new
                {
                    id = "openai",
                    name = "OpenAI",
                    models = new Dictionary<string, object>
                    {
                        ["recovered"] = new
                        {
                            id = "recovered",
                            providerID = "openai",
                            name = "Recovered",
                            capabilities = new { reasoning = false },
                            limit = new { },
                        },
                    },
                },
            },
        });
        await using var second = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = false,
        });

        await second.InitializeAsync();

        Assert.Equal(2, server.ProviderRequestCount);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, second.Capabilities.ProviderCatalogRouteState);
        Assert.Equal(new OpenCodeModelSelection("openai", "recovered"), second.Capabilities.CurrentModel);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData("64000")]
    public async Task ManagedBootstrapRejectsMalformedPresentCompactContext(object context)
    {
        using var server = new MultiSessionOpenCodeServer();
        server.SetProviderPayload(new
        {
            connected = new[] { "openai" },
            @default = new { providerID = "openai", modelID = "malformed-context" },
            all = new object[]
            {
                new
                {
                    id = "openai",
                    name = "OpenAI",
                    models = new Dictionary<string, object>
                    {
                        ["malformed-context"] = new
                        {
                            id = "malformed-context",
                            providerID = "openai",
                            name = "Malformed Context",
                            capabilities = new { reasoning = false },
                            limit = new { context },
                        },
                    },
                },
            },
        });
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.Combine(Path.GetTempPath(), $"opencodeavalonia-malformed-context-{Guid.NewGuid():N}"),
            CreateSessionOnStart = false,
        });

        await session.InitializeAsync();

        Assert.Equal(OpenCodeRuntimeRouteSupport.Unknown, session.Capabilities.ProviderCatalogRouteState);
        Assert.Empty(session.Capabilities.AvailableModels);
    }

    [Fact]
    public async Task ManagedBootstrapRejectsInconsistentDefaultSetAndCaseAmbiguousProviderRows()
    {
        var model = new
        {
            id = "model",
            providerID = "openai",
            name = "Model",
            capabilities = new { reasoning = false },
            limit = new { },
        };
        var provider = new
        {
            id = "openai",
            name = "OpenAI",
            models = new Dictionary<string, object> { ["model"] = model },
        };
        var payloads = new object[]
        {
            new
            {
                connected = new[] { "openai" },
                @default = new { providerID = "openai", modelID = "missing" },
                all = new object[] { provider },
            },
            new
            {
                connected = new[] { "openai", "ghost" },
                @default = new { providerID = "openai", modelID = "model" },
                all = new object[] { provider },
            },
            new
            {
                connected = new[] { "openai" },
                @default = new { providerID = "openai", modelID = "model" },
                all = new object[]
                {
                    provider,
                    new
                    {
                        id = "OpenAI",
                        name = "Case Ambiguous",
                        models = new Dictionary<string, object>
                        {
                            ["other"] = new
                            {
                                id = "other",
                                providerID = "OpenAI",
                                name = "Other",
                                capabilities = new { reasoning = false },
                                limit = new { },
                            },
                        },
                    },
                },
            },
        };

        foreach (var payload in payloads)
        {
            using var server = new MultiSessionOpenCodeServer();
            server.SetProviderPayload(payload);
            var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
            await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = Path.Combine(Path.GetTempPath(), $"opencodeavalonia-inconsistent-provider-{Guid.NewGuid():N}"),
                CreateSessionOnStart = false,
            });

            await session.InitializeAsync();

            Assert.Equal(OpenCodeRuntimeRouteSupport.Unknown, session.Capabilities.ProviderCatalogRouteState);
            Assert.Empty(session.Capabilities.AvailableModels);
        }
    }

    [Fact]
    public async Task ManagedBootstrapRejectsDuplicateCompactEnvelopeProperties()
    {
        using var server = new MultiSessionOpenCodeServer();
        server.SetProviderRawJson(
            """
            {
              "connected": ["openai"],
              "default": { "providerID": "openai", "modelID": "model" },
              "default": { "providerID": "openai", "modelID": "model" },
              "all": [
                {
                  "id": "openai",
                  "name": "OpenAI",
                  "models": {
                    "model": {
                      "id": "model",
                      "providerID": "openai",
                      "name": "Model",
                      "capabilities": { "reasoning": false },
                      "limit": {}
                    }
                  }
                }
              ]
            }
            """);
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.Combine(Path.GetTempPath(), "opencodeavalonia-duplicate-provider-envelope"),
            CreateSessionOnStart = false,
        });

        await session.InitializeAsync();

        Assert.Equal(OpenCodeRuntimeRouteSupport.Unknown, session.Capabilities.ProviderCatalogRouteState);
        Assert.Empty(session.Capabilities.AvailableModels);
    }

    [Fact]
    public async Task ManagedBootstrapRejectsMalformedCompactProviderEnvelope()
    {
        using var server = new MultiSessionOpenCodeServer();
        server.SetProviderPayload(new
        {
            connected = new[] { "openai" },
            @default = new { providerID = "openai", modelID = "gpt-malformed" },
            all = new object[]
            {
                new
                {
                    id = "openai",
                    name = "OpenAI",
                    models = new Dictionary<string, object>
                    {
                        ["gpt-malformed"] = new
                        {
                            id = "gpt-malformed",
                            providerID = "openai",
                            name = "GPT Malformed",
                            capabilities = new { reasoning = false },
                            options = new { secret = "must-not-cross" },
                        },
                    },
                },
            },
        });
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.Combine(Path.GetTempPath(), "opencodeavalonia-malformed-compact-provider"),
            CreateSessionOnStart = false,
        });

        await session.InitializeAsync();

        Assert.Equal(OpenCodeRuntimeRouteSupport.Unknown, session.RuntimeBootstrapFacts.ProviderRouteState);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Unknown, session.Capabilities.ProviderCatalogRouteState);
        Assert.Empty(session.Capabilities.AvailableModels);
        Assert.DoesNotContain(
            "must-not-cross",
            JsonSerializer.Serialize(session.ExportDiagnosticSnapshot(includeRawPayload: true)),
            StringComparison.Ordinal);
        Assert.Contains(
            session.ExportDiagnosticSnapshot().Events,
            entry => entry.Kind == "bootstrap"
                && entry.EventType == "provider"
                && entry.Action == "unknown");
    }

    [Fact]
    public async Task ManagedBootstrapRejectsCompactProviderBodyOverRouteLimit()
    {
        using var server = new MultiSessionOpenCodeServer();
        server.SetProviderPayload(new
        {
            connected = new[] { "openai" },
            @default = new { providerID = "openai", modelID = "gpt-large" },
            all = new object[]
            {
                new
                {
                    id = "openai",
                    name = new string('N', 8 * 1024 * 1024),
                    models = new Dictionary<string, object>
                    {
                        ["gpt-large"] = new
                        {
                            id = "gpt-large",
                            providerID = "openai",
                            name = "GPT Large",
                            capabilities = new { reasoning = false },
                            limit = new { context = 128_000 },
                        },
                    },
                },
            },
        });
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.Combine(Path.GetTempPath(), "opencodeavalonia-oversized-compact-provider"),
            CreateSessionOnStart = false,
        });

        await session.InitializeAsync();

        Assert.Equal(OpenCodeRuntimeRouteSupport.Unknown, session.RuntimeBootstrapFacts.ProviderRouteState);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Unknown, session.Capabilities.ProviderCatalogRouteState);
        Assert.Empty(session.Capabilities.AvailableModels);
        Assert.Contains(
            session.ExportDiagnosticSnapshot().Events,
            entry => entry.Kind == "bootstrap"
                && entry.EventType == "provider"
                && entry.Action == "unknown");
    }

    [Fact]
    public async Task ManagedBootstrapRejectsCaseAmbiguousCompactVariants()
    {
        using var server = new MultiSessionOpenCodeServer();
        server.SetProviderPayload(new
        {
            connected = new[] { "openai" },
            @default = new { providerID = "openai", modelID = "gpt-variants" },
            all = new object[]
            {
                new
                {
                    id = "openai",
                    name = "OpenAI",
                    models = new Dictionary<string, object>
                    {
                        ["gpt-variants"] = new
                        {
                            id = "gpt-variants",
                            providerID = "openai",
                            name = "GPT Variants",
                            capabilities = new { reasoning = false },
                            limit = new { context = 128_000 },
                            variants = new Dictionary<string, object?> { ["High"] = null, ["high"] = null },
                        },
                    },
                },
            },
        });
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.Combine(Path.GetTempPath(), "opencodeavalonia-ambiguous-provider-variants"),
            CreateSessionOnStart = false,
        });

        await session.InitializeAsync();

        Assert.Equal(OpenCodeRuntimeRouteSupport.Unknown, session.RuntimeBootstrapFacts.ProviderRouteState);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Unknown, session.Capabilities.ProviderCatalogRouteState);
        Assert.Empty(session.Capabilities.AvailableModels);
    }

    [Fact]
    public async Task SharedManagedSessionsWriteIndependentBodyFreeAutosavesUnderOneStorageRoot()
    {
        var storageRoot = CreateTemporaryDirectory();
        var workspace = CreateTemporaryDirectory();

        try
        {
            using var server = new MultiSessionOpenCodeServer();
            var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
            await using var first = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = workspace,
                CreateSessionOnStart = true,
                RestoreLatestAutosaveOnStart = false,
            }, storageRoot, CreateEnabledPersistenceOptions(1));
            await using var second = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = workspace,
                CreateSessionOnStart = true,
                RestoreLatestAutosaveOnStart = false,
            }, storageRoot, CreateEnabledPersistenceOptions(1));

            await first.InitializeAsync();
            await second.InitializeAsync();
            await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
            Assert.NotEqual(first.SessionId, second.SessionId);

            server.SetMessages(first.SessionId, [server.CreateAssistantMessage(first.SessionId, "msg-first", "FIRST AUTOSAVE")]);
            server.SetMessages(second.SessionId, [server.CreateAssistantMessage(second.SessionId, "msg-second", "SECOND AUTOSAVE")]);
            server.PushGlobalEvent(workspace, "message.updated", new { sessionID = first.SessionId });
            server.PushGlobalEvent(workspace, "message.updated", new { sessionID = second.SessionId });
            await WaitUntilAsync(() => HasText(first, "FIRST AUTOSAVE"), TimeSpan.FromSeconds(3));
            await WaitUntilAsync(() => HasText(second, "SECOND AUTOSAVE"), TimeSpan.FromSeconds(3));
            await first.DrainEventPersistenceForTestingAsync();
            await second.DrainEventPersistenceForTestingAsync();
            Assert.NotNull(ReadLatestAutosaveJson(storageRoot, workspace, first.SessionId));
            Assert.NotNull(ReadLatestAutosaveJson(storageRoot, workspace, second.SessionId));

            var firstJson = Assert.Single(Directory.GetFiles(GetSessionAutosaveDirectory(storageRoot, workspace, first.SessionId), "snapshot-*.json"));
            var secondJson = Assert.Single(Directory.GetFiles(GetSessionAutosaveDirectory(storageRoot, workspace, second.SessionId), "snapshot-*.json"));
            using var firstSnapshot = JsonDocument.Parse(File.ReadAllText(firstJson));
            using var secondSnapshot = JsonDocument.Parse(File.ReadAllText(secondJson));
            Assert.Equal(2, firstSnapshot.RootElement.GetProperty("schemaVersion").GetInt32());
            Assert.Equal(first.SessionId, firstSnapshot.RootElement.GetProperty("sessionId").GetString());
            Assert.Equal(second.SessionId, secondSnapshot.RootElement.GetProperty("sessionId").GetString());
            Assert.DoesNotContain("FIRST AUTOSAVE", firstSnapshot.RootElement.GetRawText(), StringComparison.Ordinal);
            Assert.DoesNotContain("SECOND AUTOSAVE", secondSnapshot.RootElement.GetRawText(), StringComparison.Ordinal);
            Assert.Equal(2, leaseProvider.ActiveLeaseCount);
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
            Directory.Delete(workspace, recursive: true);
        }
    }

    [Fact]
    public async Task SharedManagedExistingSessionIdWinsOverLatestAutosaveRecovery()
    {
        var storageRoot = CreateTemporaryDirectory();
        var workspace = CreateTemporaryDirectory();

        try
        {
            using (var autosaveServer = new MultiSessionOpenCodeServer())
            {
                var autosaveLeaseProvider = new FakeSidecarLeaseProvider(autosaveServer.Endpoint, autosaveServer.CreateClient);
                await using var autosaveSession = CreateSession(autosaveServer, autosaveLeaseProvider, new OpenCodeRuntimeConfiguration
                {
                    WorkspacePath = workspace,
                    CreateSessionOnStart = true,
                }, storageRoot, CreateEnabledPersistenceOptions(4));
                await autosaveSession.InitializeAsync();
                autosaveServer.SetMessages(autosaveSession.SessionId, [autosaveServer.CreateAssistantMessage(autosaveSession.SessionId, "msg-other", "OTHER AUTOSAVE")]);
                autosaveServer.PushGlobalEvent(workspace, "message.updated", new { sessionID = autosaveSession.SessionId });
                await WaitUntilAsync(() => HasText(autosaveSession, "OTHER AUTOSAVE"), TimeSpan.FromSeconds(3));
                await autosaveSession.DrainEventPersistenceForTestingAsync();
                Assert.NotEmpty(Directory.GetFiles(storageRoot, "snapshot-*.json", SearchOption.AllDirectories));
            }

            using var attachServer = new MultiSessionOpenCodeServer();
            var attachLeaseProvider = new FakeSidecarLeaseProvider(attachServer.Endpoint, attachServer.CreateClient);
            await using var attached = CreateSession(attachServer, attachLeaseProvider, new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = workspace,
                ExistingSessionId = "ses-explicit",
                CreateSessionOnStart = false,
            }, storageRoot, CreateEnabledPersistenceOptions(4));

            await attached.InitializeAsync();

            Assert.Equal("ses-explicit", attached.SessionId);
            Assert.Equal(0, attachServer.CreateSessionRequestCount);
            Assert.DoesNotContain(attached.Messages, message => HasText(message, "OTHER AUTOSAVE"));
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
            Directory.Delete(workspace, recursive: true);
        }
    }

    [Fact]
    public async Task ColdParallelManagedSessionStartupSharesBootstrapAndGlobalEventStream()
    {
        using var server = new MultiSessionOpenCodeServer();
        server.SetProviderPayload(new
        {
            connected = new[] { "openai" },
            @default = new { providerID = "openai", modelID = "gpt-parallel" },
            all = new object[]
            {
                new
                {
                    id = "openai",
                    name = "OpenAI",
                    models = new Dictionary<string, object>
                    {
                        ["gpt-parallel"] = new
                        {
                            id = "gpt-parallel",
                            providerID = "openai",
                            name = "GPT Parallel",
                            capabilities = new { reasoning = false },
                            limit = new { context = 128_000 },
                        },
                    },
                },
            },
        });
        server.SetAgentsPayload(new object[] { new { name = "build", description = "Build", mode = "primary", native = true } });
        server.SetCommandsPayload(new object[] { new { name = "parallel", description = "Parallel command", source = "command", hints = Array.Empty<string>() } });
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-parallel-startup");
        var sessions = Enumerable.Range(0, 4)
            .Select(_ => CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = workspace,
                CreateSessionOnStart = true,
            }))
            .ToArray();

        try
        {
            await Task.WhenAll(sessions.Select(session => session.InitializeAsync()));
            await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

            Assert.Equal(4, server.CreateSessionRequestCount);
            Assert.Equal(1, server.ProviderRequestCount);
            Assert.Equal(1, server.AgentRequestCount);
            Assert.Equal(1, server.CommandRequestCount);
            Assert.Equal(["/global/event"], server.GlobalEventRequestPaths);
            Assert.Equal(4, sessions.Select(session => session.SessionId).Distinct(StringComparer.Ordinal).Count());
            Assert.All(sessions, session =>
            {
                Assert.Equal(new OpenCodeModelSelection("openai", "gpt-parallel"), session.Capabilities.CurrentModel);
                Assert.Equal("build", session.Capabilities.CurrentAgent);
                Assert.Equal("parallel", Assert.Single(session.Capabilities.AvailableCommands).Name);
            });
        }
        finally
        {
            foreach (var session in sessions)
            {
                await session.DisposeAsync();
            }
        }
    }

    [Fact]
    public async Task SharedSlowLaneLimitsAncillaryRouteConcurrencyAcrossManagedSessions()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-slow-lane");
        var sessions = Enumerable.Range(0, 4)
            .Select(_ => CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = workspace,
                CreateSessionOnStart = true,
            }))
            .ToArray();

        try
        {
            await Task.WhenAll(sessions.Select(session => session.InitializeAsync()));
            await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
            var sharedLimiter = GetSlowLaneLimiter(sessions[0]);
            Assert.All(sessions, session => Assert.Same(sharedLimiter, GetSlowLaneLimiter(session)));

            server.DelaySlowRoutes(TimeSpan.FromMilliseconds(100));

            await Task.WhenAll(sessions.Select(session =>
                InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.All, "reconciliation", direct: false))).WaitAsync(TimeSpan.FromSeconds(8));

            Assert.True(server.SlowRouteRequestCount >= sessions.Length * 3);
            Assert.InRange(server.MaxConcurrentSlowRouteRequests, 1, OpenCodeSlowLaneLimiter.DefaultLimit);
        }
        finally
        {
            foreach (var session in sessions)
            {
                await session.DisposeAsync();
            }
        }
    }

    [Fact]
    public async Task OperatorSafetyRefreshBypassesSharedSlowLaneWhenAncillaryRoutesAreSaturated()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-fast-lane");
        var sessions = Enumerable.Range(0, 3)
            .Select(_ => CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = workspace,
                CreateSessionOnStart = true,
            }))
            .ToArray();

        try
        {
            await Task.WhenAll(sessions.Select(session => session.InitializeAsync()));
            await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
            var sharedLimiter = GetSlowLaneLimiter(sessions[0]);
            Assert.All(sessions, session => Assert.Same(sharedLimiter, GetSlowLaneLimiter(session)));

            var slowRoutesEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseSlowRoutes = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            server.GateSlowRoutes(OpenCodeSlowLaneLimiter.DefaultLimit, slowRoutesEntered, releaseSlowRoutes);

            var slowRefreshes = Task.WhenAll(sessions.Take(2).Select(session =>
                InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.All, "reconciliation", direct: false)));
            await slowRoutesEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));

            server.SetPermissions(sessions[2].SessionId, [server.CreateApproval(sessions[2].SessionId, "perm-fast-lane", "edit")]);

            await InvokeRefreshAllAsync(
                sessions[2],
                OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.Question,
                "sse-event",
                direct: false).WaitAsync(TimeSpan.FromSeconds(1));

            Assert.Equal("perm-fast-lane", sessions[2].PendingApproval?.RequestId);
            Assert.Equal(OpenCodeSlowLaneLimiter.DefaultLimit, server.ActiveSlowRouteRequestCount);

            releaseSlowRoutes.SetResult();
            await slowRefreshes.WaitAsync(TimeSpan.FromSeconds(8));
        }
        finally
        {
            foreach (var session in sessions)
            {
                await session.DisposeAsync();
            }
        }
    }

    [Fact]
    public async Task ChildrenRefreshPublishesThreeRefsBeforeSaturatedAncillarySlowRoutesRelease()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-priority");
        server.SetSessionInfo("ses-parent", workspace);
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = "ses-parent",
            CreateSessionOnStart = false,
        });

        await session.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        Assert.Empty(session.Capabilities.ChildSessions);

        server.SetChildSessions("ses-parent", new object[]
        {
            new { id = "ses-child-1", parentID = "ses-parent", title = "Child 1", directory = workspace },
            new { id = "ses-child-2", parentID = "ses-parent", title = "Child 2", directory = workspace },
            new { id = "ses-child-3", parentID = "ses-parent", title = "Child 3", directory = workspace },
        });
        var slowRoutesEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSlowRoutes = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        server.GateSlowRoutes(OpenCodeSlowLaneLimiter.DefaultLimit, slowRoutesEntered, releaseSlowRoutes, string.Empty, "/todo");

        var refresh = InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.All, "reconciliation", direct: false);
        try
        {
            await slowRoutesEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            await WaitUntilAsync(
                () => server.ActiveSlowRouteRequestCount == OpenCodeSlowLaneLimiter.DefaultLimit
                    && session.Capabilities.ChildSessions.Count == 3,
                TimeSpan.FromSeconds(3));

            Assert.False(refresh.IsCompleted);
            Assert.Equal(OpenCodeSlowLaneLimiter.DefaultLimit, server.ActiveSlowRouteRequestCount);
            Assert.Contains(session.Capabilities.ChildSessions, child => child.SessionId == "ses-child-1");
            Assert.Contains(session.Capabilities.ChildSessions, child => child.SessionId == "ses-child-2");
            Assert.Contains(session.Capabilities.ChildSessions, child => child.SessionId == "ses-child-3");
        }
        finally
        {
            releaseSlowRoutes.TrySetResult();
        }

        await refresh.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal(3, session.Capabilities.ChildSessions.Count);
    }

    [Fact]
    public async Task ChildSessionLifecycleEventWithParentInfoRefreshesActiveParentChildren()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-parent-child-event");
        server.SetSessionInfo("ses-parent", workspace);
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = "ses-parent",
            CreateSessionOnStart = false,
        });

        await session.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        Assert.Empty(session.Capabilities.ChildSessions);

        server.SetChildSessions("ses-parent", new object[]
        {
            new { id = "ses-child", parentID = "ses-parent", title = "Child", directory = workspace },
        });
        server.PushGlobalEvent(workspace, "session.created", new
        {
            sessionID = "ses-child",
            info = new { id = "ses-child", parentID = "ses-parent" },
        });

        await WaitUntilAsync(
            () => session.Capabilities.ChildSessions.Any(child => child.SessionId == "ses-child"),
            TimeSpan.FromSeconds(3));
    }

    [Theory]
    [InlineData("ses-other-parent", true)]
    [InlineData(null, true)]
    [InlineData("ses-parent", false)]
    public async Task ChildSessionLifecycleEventDoesNotRefreshParentChildrenWithoutDeterministicSameDirectoryParent(string? parentSessionId, bool sameDirectory)
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-parent-child-negative");
        server.SetSessionInfo("ses-parent", workspace);
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = "ses-parent",
            CreateSessionOnStart = false,
        });

        await session.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        server.SetChildSessions("ses-parent", new object[]
        {
            new { id = "ses-child", parentID = "ses-parent", title = "Child", directory = workspace },
        });

        object properties = parentSessionId is null
            ? new { sessionID = "ses-child", info = new { id = "ses-child" } }
            : new { sessionID = "ses-child", info = new { id = "ses-child", parentID = parentSessionId } };
        server.PushGlobalEvent(sameDirectory ? workspace : Path.Combine(workspace, "other"), "session.created", properties);

        await Task.Delay(300);
        Assert.Empty(session.Capabilities.ChildSessions);
    }

    [Fact]
    public async Task SharedGlobalChildActivityFanoutReachesSameDirectoryExactParentOnly()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-a");
        var otherWorkspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-b");
        server.SetSessionInfo("ses-parent", workspace);
        server.SetSessionInfo("ses-unbound", workspace);
        server.SetSessionInfo("ses-cross", otherWorkspace);
        server.SetSessionInfo("child-live", workspace);
        server.SetMessages("ses-parent", [server.CreateTaskMessage("msg-task-parent", "call-task-parent", "child-live", "ses-parent")]);
        server.SetExactTaskChildSession("ses-parent", "msg-task-parent", "call-task-parent", "child-live", workspace);
        server.SetMessages("ses-unbound", [server.CreateAssistantMessage("ses-unbound", "msg-unbound", "UNBOUND")]);
        server.SetMessages("ses-cross", [server.CreateTaskMessage("msg-task-cross", "call-task-cross", "child-live", "ses-cross")]);
        server.SetExactTaskChildSession("ses-cross", "msg-task-cross", "call-task-cross", "child-live", otherWorkspace);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = "ses-parent",
            CreateSessionOnStart = false,
        });
        await using var unbound = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = "ses-unbound",
            CreateSessionOnStart = false,
        });
        await using var crossWorkspaceParent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = otherWorkspace,
            ExistingSessionId = "ses-cross",
            CreateSessionOnStart = false,
        });
        await using var child = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = "child-live",
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        await unbound.InitializeAsync();
        await crossWorkspaceParent.InitializeAsync();
        await child.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        await WaitUntilAsync(
            () => parent.ChildTaskLifecycles.Count == 1 && crossWorkspaceParent.ChildTaskLifecycles.Count == 1,
            TimeSpan.FromSeconds(3));

        var rawLongPathTitle = "/workspace\u0001root/" + new string('p', 300) + "/ending/ActivityFile.cs";
        var longPathTitle = "/workspace root/" + new string('p', 300) + "/ending/ActivityFile.cs";
        server.PushGlobalEvent(workspace, "message.part.updated", new
        {
            sessionID = "child-live",
            part = new
            {
                id = "part-child-bash",
                messageID = "child-msg-1",
                sessionID = "child-live",
                type = "tool",
                callID = "call-child-bash",
                tool = "ba\u0001sh",
                state = new
                {
                    status = "running",
                    title = rawLongPathTitle,
                },
            },
        });

        await WaitUntilAsync(
            () => parent.ChildTaskActivitySummaries.TryGetValue(
                    new OpenCodeSessionBoundTaskKey("ses-parent", "msg-task-parent", "call-task-parent"),
                    out var summary)
                && summary.ToolName == "ba sh"
                && summary.Status == OpenCodeToolStatus.Running
                && summary.Title == longPathTitle
                && child.ExportDiagnosticSnapshot().Events.Count(entry =>
                    entry.Kind == "sse"
                    && entry.EventType == "message.part.updated"
                    && entry.Action == "received") == 1,
            TimeSpan.FromSeconds(3));
        await Task.Delay(150);

        Assert.Empty(unbound.ChildTaskActivitySummaries);
        Assert.Empty(crossWorkspaceParent.ChildTaskActivitySummaries);
        Assert.Equal(1, child.ExportDiagnosticSnapshot().Events.Count(entry =>
            entry.Kind == "sse"
            && entry.EventType == "message.part.updated"
            && entry.Action == "received"));
        Assert.Empty(server.EventRequestPaths);
    }

    [Fact]
    public async Task SharedGlobalChildActivityInitializesFromAuthoritativeStateAndReinitializesOnReconnect()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-state-stream");
        const string parentSessionId = "ses-parent-state-stream";
        const string childSessionId = "child-state-stream";
        const string messageId = "msg-task-state-stream";
        const string callId = "call-task-state-stream";
        var key = new OpenCodeSessionBoundTaskKey(parentSessionId, messageId, callId);
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetSessionInfo(childSessionId, workspace);
        server.SetMessages(parentSessionId, [server.CreateTaskMessage(messageId, callId, childSessionId, parentSessionId, taskId: " ")]);
        server.SetMessages(childSessionId, [CreateChildToolMessage(childSessionId, "child-message-initial", "child-part-initial", "child-call-initial", "glob", "Inventory from state")]);
        server.SetExactTaskChildSession(parentSessionId, messageId, callId, childSessionId, workspace);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        await WaitUntilAsync(
            () => parent.ChildTaskLifecycles.Any(static lifecycle => lifecycle.IsFreshForegroundInvocation),
            TimeSpan.FromSeconds(3));
        await WaitUntilAsync(
            () => parent.ChildTaskActivitySummaries.TryGetValue(key, out var summary)
                && summary.ToolName == "glob"
                && summary.Title == "Inventory from state"
                && summary.Status == OpenCodeToolStatus.Completed,
            TimeSpan.FromSeconds(3));

        Assert.Contains(parent.ChildTaskLifecycles, static lifecycle =>
            lifecycle.InputClassification == OpenCodeTaskInputClassification.Fresh);
        Assert.Contains(server.MessageRequestPaths, path => path.StartsWith($"/session/{childSessionId}/message?limit=80", StringComparison.Ordinal));

        // Snapshot initialization can finish before the global stream subscribes.
        await WaitUntilAsync(
            () => parent.ExportDiagnosticSnapshot().Events.Any(entry =>
                entry.Kind == "global-hub"
                && entry.EventType == "server.connected"
                && entry.Action == "delivered"),
            TimeSpan.FromSeconds(3));
        server.SetMessages(childSessionId, [CreateChildToolMessage(childSessionId, "child-message-reconnected", "child-part-reconnected", "child-call-reconnected", "read", "Recovered after reconnect")]);
        server.CloseGlobalEventStreams();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count >= 2, TimeSpan.FromSeconds(3));

        await WaitUntilAsync(
            () => parent.ChildTaskActivitySummaries.TryGetValue(key, out var summary)
                && summary.ToolName == "read"
                && summary.Title == "Recovered after reconnect",
            TimeSpan.FromSeconds(3));
        Assert.True(server.MessageRequestPaths.Count(path => path.StartsWith($"/session/{childSessionId}/message?limit=80", StringComparison.Ordinal)) >= 2);
    }

    [Fact]
    public async Task SharedGlobalChildActivityMergesLiveEdgeAfterInFlightStateInitialization()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-state-merge");
        const string parentSessionId = "ses-parent-state-merge";
        const string childSessionId = "child-state-merge";
        const string messageId = "msg-task-state-merge";
        const string callId = "call-task-state-merge";
        var key = new OpenCodeSessionBoundTaskKey(parentSessionId, messageId, callId);
        var requestEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseRequest = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetSessionInfo(childSessionId, workspace);
        server.SetMessages(parentSessionId, [server.CreateTaskMessage(messageId, callId, childSessionId, parentSessionId)]);
        SetProvisionalChildRoute(server, parentSessionId, childSessionId, workspace);
        server.SetMessages(childSessionId, [CreateChildToolMessage(childSessionId, "child-message-merge", "child-part-merge", "child-call-merge", "glob", "Snapshot title")]);
        server.SetExactTaskChildSession(parentSessionId, messageId, callId, childSessionId, workspace);
        server.GateMessageRoute(childSessionId, requestEntered, releaseRequest);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        await requestEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
        server.PushGlobalEvent(workspace, "message.part.updated", new
        {
            sessionID = childSessionId,
            part = new
            {
                id = "child-part-merge",
                messageID = "child-message-merge",
                sessionID = childSessionId,
                type = "tool",
                callID = "child-call-merge",
                tool = "glob",
                state = new { status = "running", title = "Live title wins" },
            },
        });
        await WaitUntilAsync(
            () => parent.ExportDiagnosticSnapshot().Events.Any(static entry =>
                entry.Kind == "child-task-activity"
                && entry.Action == "exact-bound:buffered:state-init-in-flight"),
            TimeSpan.FromSeconds(3));
        Assert.Empty(parent.ChildTaskActivitySummaries);

        releaseRequest.TrySetResult(true);
        await WaitUntilAsync(
            () => parent.ChildTaskActivitySummaries.TryGetValue(key, out var summary)
                && summary.Title == "Live title wins"
                && summary.Status == OpenCodeToolStatus.Running,
            TimeSpan.FromSeconds(3));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SharedGlobalChildActivityPreservesCanonicalOrderWhenOlderPartUpdates(bool updateDuringInitialization)
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), $"opencodeavalonia-child-activity-order-{updateDuringInitialization}");
        var parentSessionId = $"ses-parent-order-{updateDuringInitialization}";
        var childSessionId = $"child-order-{updateDuringInitialization}";
        var messageId = $"msg-task-order-{updateDuringInitialization}";
        var callId = $"call-task-order-{updateDuringInitialization}";
        var key = new OpenCodeSessionBoundTaskKey(parentSessionId, messageId, callId);
        var requestEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseRequest = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetSessionInfo(childSessionId, workspace);
        server.SetMessages(parentSessionId, [server.CreateTaskMessage(messageId, callId, childSessionId, parentSessionId)]);
        server.SetMessages(childSessionId,
        [
            CreateChildToolMessage(childSessionId, "child-message-older", "child-part-older", "child-call-older", "glob", "Older snapshot", 1_000),
            CreateChildToolMessage(childSessionId, "child-message-newer", "child-part-newer", "child-call-newer", "read", "Newer snapshot", 2_000),
        ]);
        server.SetExactTaskChildSession(parentSessionId, messageId, callId, childSessionId, workspace);
        if (updateDuringInitialization)
        {
            server.GateMessageRoute(childSessionId, requestEntered, releaseRequest);
        }

        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        if (updateDuringInitialization)
        {
            await requestEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
        }
        else
        {
            await WaitUntilAsync(
                () => parent.ChildTaskActivitySummaries.TryGetValue(key, out var summary)
                    && summary.Title == "Newer snapshot",
                TimeSpan.FromSeconds(3));
        }

        server.PushGlobalEvent(workspace, "message.part.updated", new
        {
            sessionID = childSessionId,
            part = new
            {
                id = "child-part-older",
                messageID = "child-message-older",
                sessionID = childSessionId,
                type = "tool",
                callID = "child-call-older",
                tool = "glob",
                state = new { status = "completed", title = "Older live update" },
            },
        });
        await WaitUntilAsync(
            () => parent.ExportDiagnosticSnapshot().Events.Any(entry =>
                entry.Kind == "child-task-activity"
                && entry.Action.Contains(updateDuringInitialization ? "buffered:state-init-in-flight" : "observed:tool-no-change", StringComparison.Ordinal)),
            TimeSpan.FromSeconds(3));
        releaseRequest.TrySetResult(true);

        await WaitUntilAsync(
            () => parent.ChildTaskActivitySummaries.TryGetValue(key, out var summary)
                && summary.ToolName == "read"
                && summary.Title == "Newer snapshot",
            TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task SharedGlobalChildActivityDoesNotUseLiveEdgeWhenMandatoryStateInitializationFails()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-state-failure");
        const string parentSessionId = "ses-parent-state-failure";
        const string childSessionId = "child-state-failure";
        const string messageId = "msg-task-state-failure";
        const string callId = "call-task-state-failure";
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetSessionInfo(childSessionId, workspace);
        server.SetMessages(parentSessionId, [server.CreateTaskMessage(messageId, callId, childSessionId, parentSessionId)]);
        server.SetMessagesWithoutOwnershipNormalization(childSessionId,
        [
            new
            {
                info = new
                {
                    id = "child-message-state-failure",
                    role = "assistant",
                    sessionID = "different-child",
                    time = new { created = server.NextMessageCreatedAtMilliseconds() },
                },
                parts = new object[]
                {
                    new
                    {
                        id = "child-part-state-failure",
                        messageID = "child-message-state-failure",
                        sessionID = childSessionId,
                        type = "tool",
                        callID = "child-call-state-failure",
                        tool = "glob",
                        state = new { status = "completed", title = "Must fail ownership" },
                    },
                },
            },
        ]);
        server.SetExactTaskChildSession(parentSessionId, messageId, callId, childSessionId, workspace);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        await WaitUntilAsync(
            () => parent.ExportDiagnosticSnapshot().Events.Any(static entry =>
                entry.Kind == "child-task-activity"
                && entry.Action.StartsWith("state-init:failed:", StringComparison.Ordinal)),
            TimeSpan.FromSeconds(3));
        server.PushGlobalEvent(workspace, "message.part.updated", new
        {
            sessionID = childSessionId,
            part = new
            {
                id = "child-part-state-failure",
                messageID = "child-message-state-failure",
                sessionID = childSessionId,
                type = "tool",
                callID = "child-call-state-failure",
                tool = "glob",
                state = new { status = "running", title = "Must not bypass state initialization" },
            },
        });
        await WaitUntilAsync(
            () => parent.ExportDiagnosticSnapshot().Events.Any(static entry =>
                entry.Kind == "child-task-activity"
                && entry.Action == "exact-bound:rejected:state-init-failed"),
            TimeSpan.FromSeconds(3));

        Assert.Empty(parent.ChildTaskActivitySummaries);
    }

    [Fact]
    public async Task PendingBlankTaskThatBecomesSuppliedNeverInitializesChildActivity()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-pending-supplied");
        const string parentSessionId = "ses-parent-pending-supplied";
        const string childSessionId = "child-pending-supplied";
        const string messageId = "msg-task-pending-supplied";
        const string callId = "call-task-pending-supplied";
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetSessionInfo(childSessionId, workspace);
        server.SetMessages(parentSessionId, [server.CreateTaskMessage(messageId, callId, childSessionId, parentSessionId, status: "pending", taskId: "")]);
        server.SetMessages(childSessionId, [CreateChildToolMessage(childSessionId, "child-message-pending-supplied", "child-part-pending-supplied", "child-call-pending-supplied", "glob", "Must not initialize")]);
        server.SetExactTaskChildSession(parentSessionId, messageId, callId, childSessionId, workspace);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        await WaitUntilAsync(
            () => parent.ChildTaskLifecycles.Any(static lifecycle =>
                lifecycle.Status == OpenCodeToolStatus.Pending
                && lifecycle.InputClassification == OpenCodeTaskInputClassification.Fresh),
            TimeSpan.FromSeconds(3));
        server.PushGlobalEvent(workspace, "message.part.updated", new
        {
            sessionID = childSessionId,
            part = new
            {
                id = "child-part-pending-edge",
                messageID = "child-message-pending-edge",
                sessionID = childSessionId,
                type = "tool",
                callID = "child-call-pending-edge",
                tool = "glob",
                state = new { status = "running", title = "Must remain unpublished" },
            },
        });
        await WaitUntilAsync(() => GetPendingChildTaskActivityCount(parent) == 1, TimeSpan.FromSeconds(3));
        Assert.DoesNotContain(server.MessageRequestPaths, path => path.StartsWith($"/session/{childSessionId}/message?limit=80", StringComparison.Ordinal));

        server.SetMessages(parentSessionId, [server.CreateTaskMessage(messageId, callId, childSessionId, parentSessionId, taskId: childSessionId)]);
        await InvokeRefreshAllAsync(parent, OpenCodeSessionChangeKind.All, "supplied-reconciliation", direct: false);
        await WaitUntilAsync(
            () => parent.ChildTaskLifecycles.Any(static lifecycle =>
                lifecycle.Status == OpenCodeToolStatus.Running
                && lifecycle.InputClassification == OpenCodeTaskInputClassification.Supplied),
            TimeSpan.FromSeconds(3));

        Assert.Empty(parent.ChildTaskActivitySummaries);
        Assert.Equal(0, GetPendingChildTaskActivityCount(parent));
        Assert.DoesNotContain(server.MessageRequestPaths, path => path.StartsWith($"/session/{childSessionId}/message?limit=80", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AcceptedUndoCancelsInFlightChildActivityStateInitialization()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-state-reset");
        const string parentSessionId = "ses-parent-state-reset";
        const string childSessionId = "child-state-reset";
        const string messageId = "msg-task-state-reset";
        const string callId = "call-task-state-reset";
        var requestEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseRequest = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetSessionInfo(childSessionId, workspace);
        server.SetMessages(parentSessionId, [server.CreateTaskMessage(messageId, callId, childSessionId, parentSessionId)]);
        server.SetMessages(childSessionId, [CreateChildToolMessage(childSessionId, "child-message-reset", "child-part-reset", "child-call-reset", "glob", "Must be discarded")]);
        server.SetExactTaskChildSession(parentSessionId, messageId, callId, childSessionId, workspace);
        server.GateMessageRoute(childSessionId, requestEntered, releaseRequest);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        await requestEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
        await WaitUntilAsync(() => parent.ChildTaskLifecycles.Count > 0, TimeSpan.FromSeconds(3));
        var acceptedSessionUpdates = parent.ExportDiagnosticSnapshot().Events.Count(entry =>
            entry.EventType == "session.updated" && entry.Action == "received");
        server.PushGlobalEvent(workspace, "session.updated", new
        {
            sessionID = parentSessionId,
            info = new { id = parentSessionId, title = "New session", directory = workspace, revert = new { messageID = messageId } },
        });
        releaseRequest.TrySetResult(true);
        await WaitUntilAsync(
            () => parent.ExportDiagnosticSnapshot().Events.Count(entry =>
                entry.EventType == "session.updated" && entry.Action == "received") > acceptedSessionUpdates,
            TimeSpan.FromSeconds(3));
        await WaitUntilAsync(() => parent.ChildTaskLifecycles.Count == 0, TimeSpan.FromSeconds(3));

        Assert.Empty(parent.ChildTaskActivitySummaries);
        Assert.Empty(parent.ChildTaskLifecycles);
    }

    [Fact]
    public async Task DisposalDrainsInFlightChildActivityStateInitialization()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-state-dispose");
        const string parentSessionId = "ses-parent-state-dispose";
        const string childSessionId = "child-state-dispose";
        const string messageId = "msg-task-state-dispose";
        const string callId = "call-task-state-dispose";
        var requestEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseRequest = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetSessionInfo(childSessionId, workspace);
        server.SetMessages(parentSessionId, [server.CreateTaskMessage(messageId, callId, childSessionId, parentSessionId)]);
        server.SetMessages(childSessionId, [CreateChildToolMessage(childSessionId, "child-message-dispose", "child-part-dispose", "child-call-dispose", "glob", "Must be discarded")]);
        server.SetExactTaskChildSession(parentSessionId, messageId, callId, childSessionId, workspace);
        server.GateMessageRoute(childSessionId, requestEntered, releaseRequest);
        var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });

        try
        {
            await parent.InitializeAsync();
            await requestEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            await parent.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(3));
            releaseRequest.TrySetResult(true);

            Assert.Empty(parent.ChildTaskActivitySummaries);
        }
        finally
        {
            releaseRequest.TrySetResult(true);
            await parent.DisposeAsync();
        }
    }

    private static object CreateChildToolMessage(
        string childSessionId,
        string messageId,
        string partId,
        string callId,
        string tool,
        string title,
        long? createdAtMilliseconds = null,
        string? parentMessageId = null)
    {
        var info = new Dictionary<string, object?>
        {
            ["id"] = messageId,
            ["role"] = "assistant",
            ["sessionID"] = childSessionId,
            ["time"] = new { created = createdAtMilliseconds ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() },
        };
        if (parentMessageId is not null)
        {
            info["parentID"] = parentMessageId;
        }

        return new
        {
            info,
            parts = new object[]
            {
                new
                {
                    id = partId,
                    messageID = messageId,
                    sessionID = childSessionId,
                    type = "tool",
                    callID = callId,
                    tool,
                    state = new { status = "completed", title },
                },
            },
        };
    }

    private static object CreateChildUserMessage(
        string childSessionId,
        string messageId,
        long? createdAtMilliseconds = null)
    {
        return new
        {
            info = new
            {
                id = messageId,
                role = "user",
                sessionID = childSessionId,
                time = new { created = createdAtMilliseconds ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() },
            },
            parts = new object[]
            {
                new
                {
                    id = $"part-{messageId}",
                    messageID = messageId,
                    sessionID = childSessionId,
                    type = "text",
                    text = "bounded test prompt",
                },
            },
        };
    }

    [Fact]
    public async Task SharedGlobalChildActivityBeforeExactBindingPromotesAfterReconciliation()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-prebinding");
        const string parentSessionId = "ses-parent-prebinding";
        const string childSessionId = "child-prebinding";
        const string messageId = "msg-task-prebinding";
        const string callId = "call-task-prebinding";
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetSessionInfo(childSessionId, workspace);
        server.SetMessages(parentSessionId, [server.CreateTaskMessage(messageId, callId, childSessionId, parentSessionId)]);
        SetProvisionalChildRoute(server, parentSessionId, childSessionId, workspace);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        Assert.DoesNotContain(parent.ChildTaskLifecycles, static lifecycle => lifecycle.Authority == OpenCodeTaskBindingAuthority.ExactLiveOrigin);

        server.PushGlobalEvent(workspace, "message.part.updated", new
        {
            sessionID = childSessionId,
            part = new
            {
                id = "part-child-prebinding",
                messageID = "child-msg-prebinding",
                sessionID = childSessionId,
                type = "tool",
                callID = "call-child-prebinding",
                tool = "glo\u0001b",
                state = new
                {
                    status = "running",
                    title = "Inventory\u0001before binding",
                },
            },
        });
        await WaitUntilAsync(
            () => parent.ExportDiagnosticSnapshot().Events.Any(entry =>
                entry.Kind == "sse"
                && entry.EventType == "message.part.updated"
                && entry.Action is "received" or "ignored-session-mismatch"),
            TimeSpan.FromSeconds(3));
        Assert.Empty(parent.ChildTaskActivitySummaries);

        server.SetExactTaskChildSession(parentSessionId, messageId, callId, childSessionId, workspace);
        await InvokeRefreshAllAsync(parent, OpenCodeSessionChangeKind.All, "reconciliation", direct: false);
        await WaitUntilAsync(
            () => parent.ChildTaskLifecycles.Any(static lifecycle => lifecycle.Authority == OpenCodeTaskBindingAuthority.ExactLiveOrigin),
            TimeSpan.FromSeconds(3));

        var key = new OpenCodeSessionBoundTaskKey(parentSessionId, messageId, callId);
        await WaitUntilAsync(
            () => parent.ChildTaskActivitySummaries.TryGetValue(key, out var summary)
                && summary.Kind == OpenCodeTaskActivitySummaryKind.Tool
                && summary.ToolName == "glo b"
                && summary.Title == "Inventory before binding",
            TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task SharedGlobalChildActivitySurvivesExactUnknownUntilFreshReconciliation()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-unknown-fresh");
        const string parentSessionId = "ses-parent-unknown-fresh";
        const string childSessionId = "child-unknown-fresh";
        const string messageId = "msg-task-unknown-fresh";
        const string callId = "call-task-unknown-fresh";
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetMessages(parentSessionId, [server.CreateTaskMessage(messageId, callId, childSessionId, parentSessionId, includeInput: false)]);
        server.SetExactTaskChildSession(parentSessionId, messageId, callId, childSessionId, workspace);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        Assert.Contains(parent.ChildTaskLifecycles, static lifecycle =>
            lifecycle.Authority == OpenCodeTaskBindingAuthority.ExactLiveOrigin
            && lifecycle.InputClassification == OpenCodeTaskInputClassification.Unknown);

        server.PushGlobalEvent(workspace, "message.part.updated", new
        {
            sessionID = childSessionId,
            part = new
            {
                id = "part-child-unknown-fresh",
                messageID = "child-msg-unknown-fresh",
                sessionID = childSessionId,
                type = "tool",
                callID = "call-child-unknown-fresh",
                tool = "glob",
                state = new { status = "running", title = "Wait for fresh" },
            },
        });
        await WaitUntilAsync(() => GetPendingChildTaskActivityCount(parent) == 1, TimeSpan.FromSeconds(3));
        Assert.Empty(parent.ChildTaskActivitySummaries);

        server.SetMessages(parentSessionId, [server.CreateTaskMessage(messageId, callId, childSessionId, parentSessionId)]);
        await InvokeRefreshAllAsync(parent, OpenCodeSessionChangeKind.All, "fresh-reconciliation", direct: false);
        var key = new OpenCodeSessionBoundTaskKey(parentSessionId, messageId, callId);
        await WaitUntilAsync(
            () => parent.ChildTaskActivitySummaries.TryGetValue(key, out var summary)
                && summary.Title == "Wait for fresh",
            TimeSpan.FromSeconds(3));
        Assert.Equal(0, GetPendingChildTaskActivityCount(parent));
    }

    [Fact]
    public async Task SharedGlobalChildActivityBeforeExactBindingExpiresWithoutPublication()
    {
        using var server = new MultiSessionOpenCodeServer();
        var clock = new AdjustableTimeProvider(long.MaxValue - TimeSpan.FromSeconds(5).Ticks);
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-expiry");
        const string parentSessionId = "ses-parent-expiry";
        const string childSessionId = "child-expiry";
        const string messageId = "msg-task-expiry";
        const string callId = "call-task-expiry";
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetMessages(parentSessionId, [server.CreateTaskMessage(messageId, callId, childSessionId, parentSessionId)]);
        SetProvisionalChildRoute(server, parentSessionId, childSessionId, workspace);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        }, timeProvider: clock);

        await parent.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        server.PushGlobalEvent(workspace, "message.part.updated", new
        {
            sessionID = childSessionId,
            part = new
            {
                id = "part-child-expiry",
                messageID = "child-msg-expiry",
                sessionID = childSessionId,
                type = "tool",
                callID = "call-child-expiry",
                tool = "glob",
                state = new { status = "running", title = "Must expire" },
            },
        });
        await WaitUntilAsync(() => GetPendingChildTaskActivityCount(parent) == 1, TimeSpan.FromSeconds(3));

        clock.Advance(TimeSpan.FromSeconds(9));
        Assert.Equal(1, GetPendingChildTaskActivityCount(parent));
        clock.Advance(TimeSpan.FromSeconds(2));
        await WaitUntilAsync(() => GetPendingChildTaskActivityCount(parent) == 0, TimeSpan.FromSeconds(3));

        server.SetExactTaskChildSession(parentSessionId, messageId, callId, childSessionId, workspace);
        await InvokeRefreshAllAsync(parent, OpenCodeSessionChangeKind.All, "reconciliation", direct: false);
        await WaitUntilAsync(
            () => parent.ChildTaskLifecycles.Any(static lifecycle => lifecycle.Authority == OpenCodeTaskBindingAuthority.ExactLiveOrigin),
            TimeSpan.FromSeconds(3));
        Assert.Empty(parent.ChildTaskActivitySummaries);
    }

    [Fact]
    public async Task StartingNewConversationDrainsQueuedPendingActivityTimerAndClearsState()
    {
        using var server = new MultiSessionOpenCodeServer();
        var clock = new QueuedCallbackTimeProvider();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-reset-drain");
        const string parentSessionId = "ses-parent-reset-drain";
        const string childSessionId = "child-reset-drain";
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetMessages(parentSessionId, [server.CreateAssistantMessage(parentSessionId, "msg-reset-drain", "RESET")]);
        SetProvisionalChildRoute(server, parentSessionId, childSessionId, workspace);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        }, timeProvider: clock);

        await parent.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        PushPendingChildToolActivity(server, workspace, childSessionId, "reset-drain");
        await WaitUntilAsync(() => GetPendingChildTaskActivityCount(parent) == 1, TimeSpan.FromSeconds(3));

        await WaitUntilAsync(() => clock.HasTimer, TimeSpan.FromSeconds(3));
        var queuedCallback = clock.QueueCallback();
        await queuedCallback.Queued.WaitAsync(TimeSpan.FromSeconds(3));
        var reset = parent.StartNewConversationAsync();
        await clock.DisposeEntered.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.False(reset.IsCompleted);

        queuedCallback.Release();
        await reset.WaitAsync(TimeSpan.FromSeconds(3));
        await queuedCallback.Completed.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(0, GetPendingChildTaskActivityCount(parent));
        Assert.Empty(parent.ChildTaskActivitySummaries);
    }

    [Fact]
    public async Task DisposalDrainsQueuedPendingActivityTimerAndClearsState()
    {
        using var server = new MultiSessionOpenCodeServer();
        var clock = new QueuedCallbackTimeProvider();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-dispose-drain");
        const string parentSessionId = "ses-parent-dispose-drain";
        const string childSessionId = "child-dispose-drain";
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetMessages(parentSessionId, [server.CreateAssistantMessage(parentSessionId, "msg-dispose-drain", "DISPOSE")]);
        SetProvisionalChildRoute(server, parentSessionId, childSessionId, workspace);
        var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        }, timeProvider: clock);

        try
        {
            await parent.InitializeAsync();
            await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
            PushPendingChildToolActivity(server, workspace, childSessionId, "dispose-drain");
            await WaitUntilAsync(() => GetPendingChildTaskActivityCount(parent) == 1, TimeSpan.FromSeconds(3));

            await WaitUntilAsync(() => clock.HasTimer, TimeSpan.FromSeconds(3));
        var queuedCallback = clock.QueueCallback();
            await queuedCallback.Queued.WaitAsync(TimeSpan.FromSeconds(3));
            var disposal = parent.DisposeAsync().AsTask();
            await clock.DisposeEntered.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.False(disposal.IsCompleted);

            queuedCallback.Release();
            await disposal.WaitAsync(TimeSpan.FromSeconds(3));
            await queuedCallback.Completed.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal(0, GetPendingChildTaskActivityCount(parent));
            Assert.Empty(parent.ChildTaskActivitySummaries);
        }
        finally
        {
            await parent.DisposeAsync();
        }
    }

    [Fact]
    public async Task StartingNewConversationRejectsActivityEventAlreadyWaitingForStateLock()
    {
        using var server = new MultiSessionOpenCodeServer();
        var clock = new AdjustableTimeProvider();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-reset-writer");
        const string parentSessionId = "ses-parent-reset-writer";
        const string childSessionId = "child-reset-writer";
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetMessages(parentSessionId, [server.CreateAssistantMessage(parentSessionId, "msg-reset-writer", "RESET")]);
        SetProvisionalChildRoute(server, parentSessionId, childSessionId, workspace);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        }, timeProvider: clock);

        await parent.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        var initialTimerCount = clock.CreatedTimerCount;
        var stateLock = GetStateLock(parent);
        await stateLock.WaitAsync();
        Task reset;
        try
        {
            reset = parent.StartNewConversationAsync();
            await Task.Delay(100);
            PushPendingChildToolActivity(server, workspace, childSessionId, "reset-writer");
            await WaitUntilAsync(
                () => parent.ExportDiagnosticSnapshot().Events.Any(entry =>
                    entry.Kind == "sse"
                    && entry.EventType == "message.part.updated"
                    && entry.Action == "received"),
                TimeSpan.FromSeconds(3));
        }
        finally
        {
            stateLock.Release();
        }

        await reset.WaitAsync(TimeSpan.FromSeconds(3));
        await Task.Delay(100);
        Assert.Equal(0, GetPendingChildTaskActivityCount(parent));
        Assert.Empty(parent.ChildTaskActivitySummaries);
        Assert.Equal(initialTimerCount, clock.CreatedTimerCount);
    }

    [Fact]
    public async Task DisposalClearsActivityEventAlreadyWaitingForStateLock()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-dispose-writer");
        const string parentSessionId = "ses-parent-dispose-writer";
        const string childSessionId = "child-dispose-writer";
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetMessages(parentSessionId, [server.CreateAssistantMessage(parentSessionId, "msg-dispose-writer", "DISPOSE")]);
        SetProvisionalChildRoute(server, parentSessionId, childSessionId, workspace);
        var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });

        try
        {
            await parent.InitializeAsync();
            await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
            var stateLock = GetStateLock(parent);
            await stateLock.WaitAsync();
            Task disposal;
            try
            {
                PushPendingChildToolActivity(server, workspace, childSessionId, "dispose-writer");
                await WaitUntilAsync(
                    () => parent.ExportDiagnosticSnapshot().Events.Any(entry =>
                        entry.Kind == "sse"
                        && entry.EventType == "message.part.updated"
                        && entry.Action == "received"),
                    TimeSpan.FromSeconds(3));
                disposal = parent.DisposeAsync().AsTask();
            }
            finally
            {
                stateLock.Release();
            }

            await disposal.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal(0, GetPendingChildTaskActivityCount(parent));
            Assert.Empty(parent.ChildTaskActivitySummaries);
        }
        finally
        {
            await parent.DisposeAsync();
        }
    }

    private static void PushPendingChildToolActivity(
        MultiSessionOpenCodeServer server,
        string workspace,
        string childSessionId,
        string suffix)
    {
        server.PushGlobalEvent(workspace, "message.part.updated", new
        {
            sessionID = childSessionId,
            part = new
            {
                id = $"part-child-{suffix}",
                messageID = $"child-msg-{suffix}",
                sessionID = childSessionId,
                type = "tool",
                callID = $"call-child-{suffix}",
                tool = "glob",
                state = new { status = "running", title = "Pending callback" },
            },
        });
    }

    private static void SetProvisionalChildRoute(
        MultiSessionOpenCodeServer server,
        string parentSessionId,
        string childSessionId,
        string workspace)
    {
        server.SetChildSessions(parentSessionId,
        new object[]
        {
            new
            {
                id = childSessionId,
                parentID = parentSessionId,
                directory = workspace,
            },
        });
    }

    [Fact]
    public async Task SharedGlobalChildActivityForExactSuppliedTaskUsesOnlyItsTurnBoundary()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-exact-supplied");
        const string parentSessionId = "ses-parent-exact-supplied";
        const string childSessionId = "child-exact-supplied";
        const string messageId = "msg-task-exact-supplied";
        const string callId = "call-task-exact-supplied";
        const string turnMessageId = "child-turn-exact-supplied";
        const string oldTurnMessageId = "child-turn-old";
        var key = new OpenCodeSessionBoundTaskKey(parentSessionId, messageId, callId);
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetSessionInfo(childSessionId, workspace);
        server.SetMessages(parentSessionId,
        [
            server.CreateTaskMessage(
                messageId,
                callId,
                childSessionId,
                parentSessionId,
                taskId: childSessionId,
                childTurnMessageId: turnMessageId),
        ]);
        server.SetMessages(childSessionId,
        [
            CreateChildUserMessage(childSessionId, oldTurnMessageId, 1_000),
            CreateChildToolMessage(
                childSessionId,
                "child-message-old-tool",
                "child-part-old-tool",
                "child-call-old-tool",
                "read",
                "Must not inherit",
                2_000,
                oldTurnMessageId),
            CreateChildUserMessage(childSessionId, turnMessageId, 3_000),
        ]);
        server.SetExactTaskChildSession(
            parentSessionId,
            messageId,
            callId,
            childSessionId,
            workspace,
            childTurnMessageId: turnMessageId);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        await WaitUntilAsync(
            () => parent.ChildTaskLifecycles.Any(static lifecycle =>
                lifecycle.Authority == OpenCodeTaskBindingAuthority.ExactLiveOrigin
                && lifecycle.InputClassification == OpenCodeTaskInputClassification.Supplied),
            TimeSpan.FromSeconds(3));
        Assert.Empty(parent.ChildTaskActivitySummaries);
        Assert.DoesNotContain(server.MessageRequestPaths, path => path.StartsWith($"/session/{childSessionId}/message?limit=80", StringComparison.Ordinal));

        server.PushGlobalEvent(workspace, "message.part.updated", new
        {
            sessionID = childSessionId,
            part = new
            {
                id = "child-part-current-tool",
                messageID = "child-message-current-tool",
                sessionID = childSessionId,
                type = "tool",
                callID = "child-call-current-tool",
                tool = "glob",
                state = new { status = "running", title = "Current resumed turn" },
            },
        });
        await WaitUntilAsync(
            () => parent.ExportDiagnosticSnapshot().Events.Any(static entry =>
                entry.Kind == "child-task-activity"
                && entry.Action == "state-init:completed:tools0"),
            TimeSpan.FromSeconds(3));
        await WaitUntilAsync(
            () => parent.ExportDiagnosticSnapshot().Events.Any(static entry =>
                entry.Kind == "child-task-activity"
                && entry.Action == "exact-bound:buffered:state-init-in-flight"),
            TimeSpan.FromSeconds(3));
        Assert.Empty(parent.ChildTaskActivitySummaries);

        server.PushGlobalEvent(workspace, "message.updated", new
        {
            sessionID = childSessionId,
            info = new
            {
                id = "child-message-delayed-old-tool",
                role = "assistant",
                parentID = oldTurnMessageId,
                sessionID = childSessionId,
            },
        });
        server.PushGlobalEvent(workspace, "message.part.updated", new
        {
            sessionID = childSessionId,
            part = new
            {
                id = "child-part-delayed-old-tool",
                messageID = "child-message-delayed-old-tool",
                sessionID = childSessionId,
                type = "tool",
                callID = "child-call-delayed-old-tool",
                tool = "read",
                state = new { status = "running", title = "Delayed old turn" },
            },
        });
        await WaitUntilAsync(
            () => parent.ExportDiagnosticSnapshot().Events.Any(static entry =>
                entry.Kind == "child-task-activity"
                && entry.Action == "exact-bound:rejected:tool-outside-exact-turn"),
            TimeSpan.FromSeconds(3));
        Assert.Empty(parent.ChildTaskActivitySummaries);

        server.PushGlobalEvent(workspace, "message.updated", new
        {
            sessionID = childSessionId,
            info = new
            {
                id = "child-message-current-tool",
                role = "assistant",
                parentID = turnMessageId,
                sessionID = childSessionId,
            },
        });

        await WaitUntilAsync(
            () => parent.ChildTaskActivitySummaries.TryGetValue(key, out var summary)
                && summary.ToolName == "glob"
                && summary.Title == "Current resumed turn",
            TimeSpan.FromSeconds(3));
        Assert.DoesNotContain(parent.ChildTaskActivitySummaries.Values, summary => summary.Title == "Must not inherit");

        var exactTurnSummary = parent.ChildTaskActivitySummaries[key];
        server.PushGlobalEvent(workspace, "session.status", new
        {
            sessionID = childSessionId,
            status = new { type = "retry", attempt = 2, message = "Delayed prior-turn retry" },
        });
        await WaitUntilAsync(
            () => parent.ExportDiagnosticSnapshot().Events.Any(static entry =>
                entry.Kind == "child-task-activity"
                && entry.Action == "exact-bound:rejected:retry-outside-exact-turn"),
            TimeSpan.FromSeconds(3));
        Assert.Equal(exactTurnSummary, parent.ChildTaskActivitySummaries[key]);

        server.PushGlobalEvent(workspace, "session.status", new
        {
            sessionID = childSessionId,
            status = new { type = "idle" },
        });
        await Task.Delay(50);
        Assert.Equal(exactTurnSummary, parent.ChildTaskActivitySummaries[key]);

        server.PushGlobalEvent(workspace, "message.updated", new
        {
            sessionID = childSessionId,
            info = new
            {
                id = "child-message-current-tool",
                role = "assistant",
                parentID = oldTurnMessageId,
                sessionID = childSessionId,
            },
        });
        await WaitUntilAsync(
            () => !parent.ChildTaskActivitySummaries.ContainsKey(key)
                && parent.ExportDiagnosticSnapshot().Events.Any(static entry =>
                    entry.Kind == "child-task-activity"
                    && entry.Action == "exact-bound:rejected:conflicting-exact-turn-facts"),
            TimeSpan.FromSeconds(3));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PendingExactSuppliedToolStartsBoundaryValidatedBootstrapAfterPromotion(bool waitsForRunning)
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var suffix = waitsForRunning ? "pending" : "prebinding";
        var workspace = Path.Combine(Path.GetTempPath(), $"opencodeavalonia-child-activity-bootstrap-{suffix}");
        var parentSessionId = $"ses-parent-bootstrap-{suffix}";
        var childSessionId = $"child-bootstrap-{suffix}";
        var messageId = $"msg-task-bootstrap-{suffix}";
        var callId = $"call-task-bootstrap-{suffix}";
        var turnMessageId = $"child-turn-bootstrap-{suffix}";
        var assistantMessageId = $"child-message-bootstrap-{suffix}";
        var key = new OpenCodeSessionBoundTaskKey(parentSessionId, messageId, callId);
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetSessionInfo(childSessionId, workspace);
        server.SetMessages(parentSessionId,
        [
            server.CreateTaskMessage(
                messageId,
                callId,
                childSessionId,
                parentSessionId,
                status: waitsForRunning ? "pending" : "running",
                taskId: childSessionId,
                childTurnMessageId: turnMessageId),
        ]);
        server.SetMessages(childSessionId, [CreateChildUserMessage(childSessionId, turnMessageId, 1_000)]);
        SetProvisionalChildRoute(server, parentSessionId, childSessionId, workspace);
        if (waitsForRunning)
        {
            server.SetExactTaskChildSession(
                parentSessionId,
                messageId,
                callId,
                childSessionId,
                workspace,
                childTurnMessageId: turnMessageId);
        }

        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });
        await parent.InitializeAsync();

        server.PushGlobalEvent(workspace, "message.part.updated", new
        {
            sessionID = childSessionId,
            part = new
            {
                id = $"child-part-bootstrap-{suffix}",
                messageID = assistantMessageId,
                sessionID = childSessionId,
                type = "tool",
                callID = $"child-call-bootstrap-{suffix}",
                tool = "glob",
                state = new { status = "running", title = $"Promoted {suffix}" },
            },
        });
        await WaitUntilAsync(() => GetPendingChildTaskActivityCount(parent) == 1, TimeSpan.FromSeconds(3));
        server.PushGlobalEvent(workspace, "message.updated", new
        {
            sessionID = childSessionId,
            info = new
            {
                id = assistantMessageId,
                role = "assistant",
                parentID = turnMessageId,
                sessionID = childSessionId,
            },
        });

        if (waitsForRunning)
        {
            server.SetMessages(parentSessionId,
            [
                server.CreateTaskMessage(
                    messageId,
                    callId,
                    childSessionId,
                    parentSessionId,
                    taskId: childSessionId,
                    childTurnMessageId: turnMessageId),
            ]);
        }
        else
        {
            server.SetExactTaskChildSession(
                parentSessionId,
                messageId,
                callId,
                childSessionId,
                workspace,
                childTurnMessageId: turnMessageId);
        }

        await InvokeRefreshAllAsync(parent, OpenCodeSessionChangeKind.All, $"bootstrap-{suffix}", direct: false);
        await WaitUntilAsync(
            () => parent.ChildTaskActivitySummaries.TryGetValue(key, out var summary)
                && summary.ToolName == "glob"
                && summary.Title == $"Promoted {suffix}",
            TimeSpan.FromSeconds(3));
        Assert.Equal(0, GetPendingChildTaskActivityCount(parent));
    }

    [Theory]
    [InlineData("missing-state")]
    [InlineData("scalar-state")]
    [InlineData("missing-status")]
    [InlineData("non-string-status")]
    [InlineData("duplicate-status")]
    [InlineData("unknown-status")]
    public async Task ExactSuppliedActivityRejectsMalformedToolStateWithoutBootstrap(string shape)
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), $"opencodeavalonia-child-activity-state-{shape}");
        var parentSessionId = $"ses-parent-state-{shape}";
        var childSessionId = $"child-state-{shape}";
        var messageId = $"msg-task-state-{shape}";
        var callId = $"call-task-state-{shape}";
        var turnMessageId = $"child-turn-state-{shape}";
        var assistantMessageId = $"child-message-state-{shape}";
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetSessionInfo(childSessionId, workspace);
        server.SetMessages(parentSessionId,
        [
            server.CreateTaskMessage(
                messageId,
                callId,
                childSessionId,
                parentSessionId,
                taskId: childSessionId,
                childTurnMessageId: turnMessageId),
        ]);
        server.SetMessages(childSessionId, [CreateChildUserMessage(childSessionId, turnMessageId, 1_000)]);
        SetProvisionalChildRoute(server, parentSessionId, childSessionId, workspace);
        server.SetExactTaskChildSession(
            parentSessionId,
            messageId,
            callId,
            childSessionId,
            workspace,
            childTurnMessageId: turnMessageId);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });
        await parent.InitializeAsync();
        server.PushGlobalEvent(workspace, "message.updated", new
        {
            sessionID = childSessionId,
            info = new
            {
                id = assistantMessageId,
                role = "assistant",
                parentID = turnMessageId,
                sessionID = childSessionId,
            },
        });

        var stateFragment = shape switch
        {
            "missing-state" => string.Empty,
            "scalar-state" => ", \"state\": \"running\"",
            "missing-status" => ", \"state\": { \"title\": \"Malformed\" }",
            "non-string-status" => ", \"state\": { \"status\": 1 }",
            "duplicate-status" => ", \"state\": { \"status\": \"running\", \"status\": \"completed\" }",
            "unknown-status" => ", \"state\": { \"status\": \"queued\" }",
            _ => throw new ArgumentOutOfRangeException(nameof(shape)),
        };
        using var malformed = JsonDocument.Parse($$"""
            {
              "sessionID": "{{childSessionId}}",
              "part": {
                "id": "child-part-state-{{shape}}",
                "messageID": "{{assistantMessageId}}",
                "sessionID": "{{childSessionId}}",
                "type": "tool",
                "callID": "child-call-state-{{shape}}",
                "tool": "glob"{{stateFragment}}
              }
            }
            """);
        server.PushGlobalEvent(workspace, "message.part.updated", malformed.RootElement.Clone());

        if (shape == "duplicate-status")
        {
            await WaitUntilAsync(() => parent.State == OpenCodeSessionState.Faulted, TimeSpan.FromSeconds(3));
        }
        else if (shape is "missing-state" or "scalar-state")
        {
            await Task.Delay(100);
            Assert.NotEqual(OpenCodeSessionState.Faulted, parent.State);
        }
        else
        {
            await WaitUntilAsync(
                () => parent.ExportDiagnosticSnapshot().Events.Any(static entry =>
                    entry.Kind == "child-task-activity"
                    && entry.Action.Contains("rejected:no-complete-activity-fact", StringComparison.Ordinal)),
                TimeSpan.FromSeconds(3));
        }
        Assert.DoesNotContain(parent.ExportDiagnosticSnapshot().Events, static entry =>
            entry.Kind == "child-task-activity" && entry.Action == "state-init:started");
        Assert.Empty(parent.ChildTaskActivitySummaries);
    }

    [Theory]
    [InlineData("part")]
    [InlineData("call")]
    public async Task ExactSuppliedActivityFailsClosedWhenUnownedBufferIsFull(string collision)
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), $"opencodeavalonia-child-activity-buffer-{collision}");
        var parentSessionId = $"ses-parent-buffer-{collision}";
        var childSessionId = $"child-buffer-{collision}";
        var messageId = $"msg-task-buffer-{collision}";
        var callId = $"call-task-buffer-{collision}";
        var turnMessageId = $"child-turn-buffer-{collision}";
        var key = new OpenCodeSessionBoundTaskKey(parentSessionId, messageId, callId);
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetSessionInfo(childSessionId, workspace);
        server.SetMessages(parentSessionId,
        [
            server.CreateTaskMessage(
                messageId,
                callId,
                childSessionId,
                parentSessionId,
                taskId: childSessionId,
                childTurnMessageId: turnMessageId),
        ]);
        server.SetMessages(childSessionId, [CreateChildUserMessage(childSessionId, turnMessageId, 1_000)]);
        server.SetExactTaskChildSession(
            parentSessionId,
            messageId,
            callId,
            childSessionId,
            workspace,
            childTurnMessageId: turnMessageId);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });
        await parent.InitializeAsync();

        for (var index = 0; index < 64; index++)
        {
            server.PushGlobalEvent(workspace, "message.part.updated", new
            {
                sessionID = childSessionId,
                part = new
                {
                    id = $"child-part-buffer-{index}",
                    messageID = $"child-message-buffer-{index}",
                    sessionID = childSessionId,
                    type = "tool",
                    callID = $"child-call-buffer-{index}",
                    tool = "glob",
                    state = new { status = "running" },
                },
            });
        }

        server.PushGlobalEvent(workspace, "message.part.updated", new
        {
            sessionID = childSessionId,
            part = new
            {
                id = collision == "part" ? "child-part-buffer-0" : "child-part-buffer-overflow",
                messageID = collision == "call" ? "child-message-buffer-0" : "child-message-buffer-overflow",
                sessionID = childSessionId,
                type = "tool",
                callID = collision == "call" ? "child-call-buffer-0" : "child-call-buffer-overflow",
                tool = "glob",
                state = new { status = "running" },
            },
        });

        await WaitUntilAsync(
            () => parent.ExportDiagnosticSnapshot().Events.Any(static entry =>
                entry.Kind == "child-task-activity"
                && entry.Action == "exact-bound:rejected:conflicting-tool-identity"),
            TimeSpan.FromSeconds(3));
        server.PushGlobalEvent(workspace, "message.updated", new
        {
            sessionID = childSessionId,
            info = new
            {
                id = "child-message-buffer-0",
                role = "assistant",
                parentID = turnMessageId,
                sessionID = childSessionId,
            },
        });
        await Task.Delay(50);
        Assert.False(parent.ChildTaskActivitySummaries.ContainsKey(key));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PendingExactSuppliedActivityRequiresConflictFreeTurnAuthority(bool conflictingOwnershipFirst)
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-pending-exact-supplied");
        const string parentSessionId = "ses-parent-pending-exact-supplied";
        const string childSessionId = "child-pending-exact-supplied";
        const string messageId = "msg-task-pending-exact-supplied";
        const string callId = "call-task-pending-exact-supplied";
        const string turnMessageId = "child-turn-pending-exact-supplied";
        var key = new OpenCodeSessionBoundTaskKey(parentSessionId, messageId, callId);
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetSessionInfo(childSessionId, workspace);
        server.SetMessages(parentSessionId,
        [
            server.CreateTaskMessage(
                messageId,
                callId,
                childSessionId,
                parentSessionId,
                taskId: childSessionId,
                childTurnMessageId: turnMessageId),
        ]);
        server.SetMessages(childSessionId, [CreateChildUserMessage(childSessionId, turnMessageId, 1_000)]);
        SetProvisionalChildRoute(server, parentSessionId, childSessionId, workspace);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        server.PushGlobalEvent(workspace, "message.updated", new
        {
            sessionID = childSessionId,
            info = new { id = turnMessageId, role = "user", sessionID = childSessionId },
        });
        if (conflictingOwnershipFirst)
        {
            server.PushGlobalEvent(workspace, "message.updated", new
            {
                sessionID = childSessionId,
                info = new { id = "child-message-pending-exact", role = "assistant", parentID = "child-turn-other", sessionID = childSessionId },
            });
        }

        server.PushGlobalEvent(workspace, "message.updated", new
        {
            sessionID = childSessionId,
            info = new { id = "child-message-pending-exact", role = "assistant", parentID = turnMessageId, sessionID = childSessionId },
        });
        server.PushGlobalEvent(workspace, "message.part.updated", new
        {
            sessionID = childSessionId,
            part = new
            {
                id = "child-part-pending-exact",
                messageID = "child-message-pending-exact",
                sessionID = childSessionId,
                type = "tool",
                callID = "child-call-pending-exact",
                tool = "glob",
                state = new { status = "running", title = "Promoted current turn" },
            },
        });
        await WaitUntilAsync(() => GetPendingChildTaskActivityCount(parent) == 1, TimeSpan.FromSeconds(3));
        Assert.Empty(parent.ChildTaskActivitySummaries);

        server.SetExactTaskChildSession(
            parentSessionId,
            messageId,
            callId,
            childSessionId,
            workspace,
            childTurnMessageId: turnMessageId);
        await InvokeRefreshAllAsync(parent, OpenCodeSessionChangeKind.All, "exact-supplied-reconciliation", direct: false);

        if (conflictingOwnershipFirst)
        {
            await WaitUntilAsync(
                () => GetPendingChildTaskActivityCount(parent) == 0,
                TimeSpan.FromSeconds(3));
            Assert.Empty(parent.ChildTaskActivitySummaries);
        }
        else
        {
            await WaitUntilAsync(
                () => parent.ChildTaskActivitySummaries.TryGetValue(key, out var summary)
                    && summary.ToolName == "glob"
                    && summary.Title == "Promoted current turn",
                TimeSpan.FromSeconds(3));
        }

        Assert.Equal(0, GetPendingChildTaskActivityCount(parent));
    }

    [Fact]
    public async Task PendingResumedActivitySurvivesHistoricalCompletedInvocationUntilExactPromotion()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-resume-after-completed");
        const string parentSessionId = "ses-parent-resume-after-completed";
        const string childSessionId = "child-resume-after-completed";
        const string completedMessageId = "msg-task-completed-before-resume";
        const string completedCallId = "call-task-completed-before-resume";
        const string resumedMessageId = "msg-task-resumed-after-completed";
        const string resumedCallId = "call-task-resumed-after-completed";
        const string resumedTurnMessageId = "child-turn-resumed-after-completed";
        const string childMessageId = "child-message-resumed-after-completed";
        var completedKey = new OpenCodeSessionBoundTaskKey(parentSessionId, completedMessageId, completedCallId);
        var resumedKey = new OpenCodeSessionBoundTaskKey(parentSessionId, resumedMessageId, resumedCallId);
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetSessionInfo(childSessionId, workspace);
        server.SetMessages(parentSessionId,
        [
            server.CreateTaskMessage(
                completedMessageId,
                completedCallId,
                childSessionId,
                parentSessionId,
                status: "completed"),
            server.CreateTaskMessage(
                resumedMessageId,
                resumedCallId,
                childSessionId,
                parentSessionId,
                taskId: childSessionId,
                childTurnMessageId: resumedTurnMessageId),
        ]);
        server.SetMessages(childSessionId, [CreateChildUserMessage(childSessionId, resumedTurnMessageId, 1_000)]);
        SetProvisionalChildRoute(server, parentSessionId, childSessionId, workspace);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        server.PushGlobalEvent(workspace, "message.updated", new
        {
            sessionID = childSessionId,
            info = new { id = childMessageId, role = "assistant", parentID = resumedTurnMessageId, sessionID = childSessionId },
        });
        server.PushGlobalEvent(workspace, "message.part.updated", new
        {
            sessionID = childSessionId,
            part = new
            {
                id = "child-part-resumed-after-completed",
                messageID = childMessageId,
                sessionID = childSessionId,
                type = "tool",
                callID = "child-call-resumed-after-completed",
                tool = "glob",
                state = new { status = "running", title = "Resumed current turn" },
            },
        });
        await WaitUntilAsync(() => GetPendingChildTaskActivityCount(parent) == 1, TimeSpan.FromSeconds(3));
        Assert.False(parent.ChildTaskActivitySummaries.ContainsKey(completedKey));
        Assert.False(parent.ChildTaskActivitySummaries.ContainsKey(resumedKey));

        server.SetExactTaskChildSession(
            parentSessionId,
            resumedMessageId,
            resumedCallId,
            childSessionId,
            workspace,
            childTurnMessageId: resumedTurnMessageId);
        await InvokeRefreshAllAsync(parent, OpenCodeSessionChangeKind.All, "exact-resumed-reconciliation", direct: false);

        await WaitUntilAsync(
            () => parent.ChildTaskActivitySummaries.TryGetValue(resumedKey, out var summary)
                && summary.ToolName == "glob"
                && summary.Title == "Resumed current turn",
            TimeSpan.FromSeconds(3));
        Assert.False(parent.ChildTaskActivitySummaries.ContainsKey(completedKey));
        Assert.Equal(0, GetPendingChildTaskActivityCount(parent));
    }

    [Theory]
    [InlineData("part", false)]
    [InlineData("part", true)]
    [InlineData("call", false)]
    [InlineData("call", true)]
    public async Task ExactSuppliedActivityRejectsToolIdentityCollisionsInEitherOrder(string collision, bool reverse)
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), $"opencodeavalonia-child-activity-{collision}-collision-{reverse}");
        const string parentSessionId = "ses-parent-exact-supplied-collision";
        const string childSessionId = "child-exact-supplied-collision";
        const string messageId = "msg-task-exact-supplied-collision";
        const string callId = "call-task-exact-supplied-collision";
        const string turnMessageId = "child-turn-exact-supplied-collision";
        const string assistantMessageId = "child-message-exact-supplied-collision";
        var key = new OpenCodeSessionBoundTaskKey(parentSessionId, messageId, callId);
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetSessionInfo(childSessionId, workspace);
        server.SetMessages(parentSessionId,
        [
            server.CreateTaskMessage(
                messageId,
                callId,
                childSessionId,
                parentSessionId,
                taskId: childSessionId,
                childTurnMessageId: turnMessageId),
        ]);
        server.SetMessages(childSessionId, [CreateChildUserMessage(childSessionId, turnMessageId, 1_000)]);
        server.SetExactTaskChildSession(
            parentSessionId,
            messageId,
            callId,
            childSessionId,
            workspace,
            childTurnMessageId: turnMessageId);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        server.PushGlobalEvent(workspace, "message.updated", new
        {
            sessionID = childSessionId,
            info = new { id = turnMessageId, role = "user", sessionID = childSessionId },
        });
        await WaitUntilAsync(
            () => parent.ExportDiagnosticSnapshot().Events.Any(static entry =>
                entry.Kind == "child-task-activity"
                && entry.Action == "state-init:completed:tools0"),
            TimeSpan.FromSeconds(3));
        server.PushGlobalEvent(workspace, "message.updated", new
        {
            sessionID = childSessionId,
            info = new { id = assistantMessageId, role = "assistant", parentID = turnMessageId, sessionID = childSessionId },
        });

        var firstPartId = collision == "part" ? "part-shared" : reverse ? "part-b" : "part-a";
        var secondPartId = collision == "part" ? "part-shared" : reverse ? "part-a" : "part-b";
        var firstCallId = collision == "call" ? "call-shared" : reverse ? "call-b" : "call-a";
        var secondCallId = collision == "call" ? "call-shared" : reverse ? "call-a" : "call-b";
        var firstTitle = reverse ? "Second identity first" : "First identity first";
        var secondTitle = reverse ? "First identity second" : "Second identity second";
        PushChildTool(firstPartId, firstCallId, firstTitle);
        await WaitUntilAsync(
            () => parent.ChildTaskActivitySummaries.TryGetValue(key, out var summary)
                && summary.Title == firstTitle,
            TimeSpan.FromSeconds(3));

        PushChildTool(secondPartId, secondCallId, secondTitle);
        await WaitUntilAsync(
            () => !parent.ChildTaskActivitySummaries.ContainsKey(key)
                && parent.ExportDiagnosticSnapshot().Events.Any(static entry =>
                    entry.Kind == "child-task-activity"
                    && entry.Action == "exact-bound:rejected:conflicting-tool-identity"),
            TimeSpan.FromSeconds(3));

        void PushChildTool(string partId, string childCallId, string title)
        {
            server.PushGlobalEvent(workspace, "message.part.updated", new
            {
                sessionID = childSessionId,
                part = new
                {
                    id = partId,
                    messageID = assistantMessageId,
                    sessionID = childSessionId,
                    type = "tool",
                    callID = childCallId,
                    tool = "glob",
                    state = new { status = "running", title },
                },
            });
        }
    }

    [Fact]
    public async Task ExactSuppliedActivityRejectsConflictingSnapshotBoundaryIdentity()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-snapshot-boundary-conflict");
        const string parentSessionId = "ses-parent-snapshot-boundary-conflict";
        const string childSessionId = "child-snapshot-boundary-conflict";
        const string messageId = "msg-task-snapshot-boundary-conflict";
        const string callId = "call-task-snapshot-boundary-conflict";
        const string turnMessageId = "child-turn-snapshot-boundary-conflict";
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetSessionInfo(childSessionId, workspace);
        server.SetMessages(parentSessionId,
        [
            server.CreateTaskMessage(
                messageId,
                callId,
                childSessionId,
                parentSessionId,
                taskId: childSessionId,
                childTurnMessageId: turnMessageId),
        ]);
        server.SetMessages(childSessionId,
        [
            CreateChildUserMessage(childSessionId, turnMessageId, 1_000),
            new
            {
                info = new
                {
                    id = turnMessageId,
                    role = "assistant",
                    parentID = "different-turn",
                    sessionID = childSessionId,
                    time = new { created = 2_000L },
                },
                parts = Array.Empty<object>(),
            },
        ]);
        server.SetExactTaskChildSession(
            parentSessionId,
            messageId,
            callId,
            childSessionId,
            workspace,
            childTurnMessageId: turnMessageId);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        server.PushGlobalEvent(workspace, "message.updated", new
        {
            sessionID = childSessionId,
            info = new { id = turnMessageId, role = "user", sessionID = childSessionId },
        });

        await WaitUntilAsync(
            () => parent.ExportDiagnosticSnapshot().Events.Any(static entry =>
                entry.Kind == "child-task-activity"
                && entry.Action == "state-init:failed:activity-message-conflict"),
            TimeSpan.FromSeconds(3));
        Assert.Empty(parent.ChildTaskActivitySummaries);
    }

    [Fact]
    public async Task ExactSuppliedChildActivityReinitializesOnlyItsTurnAfterReconnect()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-exact-supplied-reconnect");
        const string parentSessionId = "ses-parent-exact-supplied-reconnect";
        const string childSessionId = "child-exact-supplied-reconnect";
        const string messageId = "msg-task-exact-supplied-reconnect";
        const string callId = "call-task-exact-supplied-reconnect";
        const string turnMessageId = "child-turn-exact-supplied-reconnect";
        const string oldTurnMessageId = "child-turn-old-reconnect";
        var key = new OpenCodeSessionBoundTaskKey(parentSessionId, messageId, callId);
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetSessionInfo(childSessionId, workspace);
        server.SetMessages(parentSessionId,
        [
            server.CreateTaskMessage(
                messageId,
                callId,
                childSessionId,
                parentSessionId,
                taskId: childSessionId,
                childTurnMessageId: turnMessageId),
        ]);
        server.SetMessages(childSessionId,
        [
            CreateChildUserMessage(childSessionId, oldTurnMessageId, 1_000),
            CreateChildToolMessage(childSessionId, "child-message-old-reconnect", "child-part-old-reconnect", "child-call-old-reconnect", "read", "Must not reappear", 2_000, oldTurnMessageId),
            CreateChildUserMessage(childSessionId, turnMessageId, 3_000),
            CreateChildToolMessage(childSessionId, "child-message-initial-reconnect", "child-part-initial-reconnect", "child-call-initial-reconnect", "glob", "Initial resumed state", 4_000, turnMessageId),
        ]);
        server.SetExactTaskChildSession(
            parentSessionId,
            messageId,
            callId,
            childSessionId,
            workspace,
            childTurnMessageId: turnMessageId);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        server.PushGlobalEvent(workspace, "message.updated", new
        {
            sessionID = childSessionId,
            info = new { id = turnMessageId, role = "user", sessionID = childSessionId },
        });
        await WaitUntilAsync(
            () => parent.ChildTaskActivitySummaries.TryGetValue(key, out var summary)
                && summary.Title == "Initial resumed state",
            TimeSpan.FromSeconds(3));

        await WaitUntilAsync(
            () => parent.ExportDiagnosticSnapshot().Events.Any(entry =>
                entry.Kind == "global-hub"
                && entry.EventType == "server.connected"
                && entry.Action == "delivered"),
            TimeSpan.FromSeconds(3));
        server.SetMessages(childSessionId,
        [
            CreateChildUserMessage(childSessionId, oldTurnMessageId, 1_000),
            CreateChildToolMessage(childSessionId, "child-message-old-reconnect", "child-part-old-reconnect", "child-call-old-reconnect", "read", "Must not reappear", 2_000, oldTurnMessageId),
            CreateChildUserMessage(childSessionId, turnMessageId, 3_000),
            CreateChildToolMessage(childSessionId, "child-message-recovered-reconnect", "child-part-recovered-reconnect", "child-call-recovered-reconnect", "bash", "Recovered resumed state", 5_000, turnMessageId),
        ]);
        server.CloseGlobalEventStreams();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count >= 2, TimeSpan.FromSeconds(3));

        await WaitUntilAsync(
            () => parent.ChildTaskActivitySummaries.TryGetValue(key, out var summary)
                && summary.ToolName == "bash"
                && summary.Title == "Recovered resumed state",
            TimeSpan.FromSeconds(3));
        Assert.DoesNotContain(parent.ChildTaskActivitySummaries.Values, summary => summary.Title == "Must not reappear");
        Assert.True(server.MessageRequestPaths.Count(path => path.StartsWith($"/session/{childSessionId}/message?limit=80", StringComparison.Ordinal)) >= 2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SharedGlobalChildActivityForSuppliedTaskWithoutMatchingTurnBoundaryIsNotPublished(bool mismatchedBoundary)
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-supplied");
        const string parentSessionId = "ses-parent-supplied";
        const string childSessionId = "child-supplied";
        const string messageId = "msg-task-supplied";
        const string callId = "call-task-supplied";
        var metadataTurnMessageId = mismatchedBoundary ? "turn-metadata" : null;
        var originTurnMessageId = mismatchedBoundary ? "turn-origin" : null;
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetMessages(parentSessionId,
        [
            server.CreateTaskMessage(
                messageId,
                callId,
                childSessionId,
                parentSessionId,
                taskId: childSessionId,
                childTurnMessageId: metadataTurnMessageId),
        ]);
        SetProvisionalChildRoute(server, parentSessionId, childSessionId, workspace);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        server.PushGlobalEvent(workspace, "message.part.updated", new
        {
            sessionID = childSessionId,
            part = new
            {
                id = "part-child-supplied",
                messageID = "child-msg-supplied",
                sessionID = childSessionId,
                type = "tool",
                callID = "call-child-supplied",
                tool = "glob",
                state = new { status = "running", title = "Must not promote" },
            },
        });
        await WaitUntilAsync(
            () => parent.ExportDiagnosticSnapshot().Events.Any(entry =>
                entry.Kind == "sse"
                && entry.EventType == "message.part.updated"
                && entry.Action == "received"),
            TimeSpan.FromSeconds(3));
        await WaitUntilAsync(() => GetPendingChildTaskActivityCount(parent) == 1, TimeSpan.FromSeconds(3));

        server.SetExactTaskChildSession(
            parentSessionId,
            messageId,
            callId,
            childSessionId,
            workspace,
            childTurnMessageId: originTurnMessageId);
        await InvokeRefreshAllAsync(parent, OpenCodeSessionChangeKind.All, "reconciliation", direct: false);
        await WaitUntilAsync(
            () => parent.ChildTaskLifecycles.Any(static lifecycle =>
                lifecycle.Authority == OpenCodeTaskBindingAuthority.ExactLiveOrigin
                && lifecycle.InputClassification == OpenCodeTaskInputClassification.Supplied),
            TimeSpan.FromSeconds(3));

        Assert.Equal(0, GetPendingChildTaskActivityCount(parent));
        Assert.Empty(parent.ChildTaskActivitySummaries);
        Assert.DoesNotContain(server.MessageRequestPaths, path => path.StartsWith($"/session/{childSessionId}/message?limit=80", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("malformed")]
    [InlineData("background")]
    [InlineData("terminal")]
    public async Task SharedGlobalChildActivityBeforeDisqualifiedBindingIsDroppedWithoutPublication(string disqualification)
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), $"opencodeavalonia-child-activity-{disqualification}");
        var parentSessionId = $"ses-parent-{disqualification}";
        var childSessionId = $"child-{disqualification}";
        var messageId = $"msg-task-{disqualification}";
        var callId = $"call-task-{disqualification}";
        object? inputOverride = disqualification switch
        {
            "malformed" => JsonDocument.Parse("{\"task_id\":42}").RootElement.Clone(),
            "ambiguous" => JsonDocument.Parse("{\"task_id\":\"one\",\"task_id\":\"two\"}").RootElement.Clone(),
            _ => null,
        };
        var background = disqualification == "background";
        var status = disqualification == "terminal" ? "completed" : "running";
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetMessages(parentSessionId,
        [
            server.CreateTaskMessage(messageId, callId, childSessionId, parentSessionId, includeInput: false),
        ]);
        SetProvisionalChildRoute(server, parentSessionId, childSessionId, workspace);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        server.PushGlobalEvent(workspace, "message.part.updated", new
        {
            sessionID = childSessionId,
            part = new
            {
                id = $"part-child-{disqualification}",
                messageID = $"child-msg-{disqualification}",
                sessionID = childSessionId,
                type = "tool",
                callID = $"call-child-{disqualification}",
                tool = "glob",
                state = new { status = "running", title = "Must not promote" },
            },
        });
        await WaitUntilAsync(() => GetPendingChildTaskActivityCount(parent) == 1, TimeSpan.FromSeconds(3));

        server.SetMessages(parentSessionId,
        [
            server.CreateTaskMessage(
                messageId,
                callId,
                childSessionId,
                parentSessionId,
                status,
                inputOverride: inputOverride,
                background: background),
        ]);
        server.SetExactTaskChildSession(parentSessionId, messageId, callId, childSessionId, workspace, background);
        await InvokeRefreshAllAsync(parent, OpenCodeSessionChangeKind.All, "disqualified-reconciliation", direct: false);
        await WaitUntilAsync(() => GetPendingChildTaskActivityCount(parent) == 0, TimeSpan.FromSeconds(3));
        Assert.Empty(parent.ChildTaskActivitySummaries);
    }

    [Fact]
    public async Task SharedGlobalChildActivityBeforeConflictingBindingsIsDroppedWithoutPublication()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-conflict");
        const string parentSessionId = "ses-parent-conflict";
        const string childSessionId = "child-conflict";
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetMessages(parentSessionId,
        [
            server.CreateTaskMessage("msg-task-conflict-a", "call-task-conflict-a", childSessionId, parentSessionId, includeInput: false),
        ]);
        SetProvisionalChildRoute(server, parentSessionId, childSessionId, workspace);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        PushPendingChildToolActivity(server, workspace, childSessionId, "conflict");
        await WaitUntilAsync(() => GetPendingChildTaskActivityCount(parent) == 1, TimeSpan.FromSeconds(3));

        server.SetMessages(parentSessionId,
        [
            server.CreateTaskMessage("msg-task-conflict-a", "call-task-conflict-a", childSessionId, parentSessionId),
            server.CreateTaskMessage("msg-task-conflict-b", "call-task-conflict-b", childSessionId, parentSessionId),
        ]);
        await InvokeRefreshAllAsync(parent, OpenCodeSessionChangeKind.All, "conflicting-reconciliation", direct: false);
        await WaitUntilAsync(() => GetPendingChildTaskActivityCount(parent) == 0, TimeSpan.FromSeconds(3));
        Assert.Empty(parent.ChildTaskActivitySummaries);
    }

    [Theory]
    [InlineData("malformed")]
    [InlineData("background")]
    [InlineData("terminal")]
    [InlineData("conflict")]
    public async Task SharedGlobalActivityAfterDefinitiveDisqualificationIsNeverRetained(string disqualification)
    {
        using var server = new MultiSessionOpenCodeServer();
        var clock = new AdjustableTimeProvider();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), $"opencodeavalonia-child-activity-state-first-{disqualification}");
        var parentSessionId = $"ses-parent-state-first-{disqualification}";
        var childSessionId = $"child-state-first-{disqualification}";
        object? inputOverride = disqualification switch
        {
            "malformed" => JsonDocument.Parse("{\"task_id\":42}").RootElement.Clone(),
            "ambiguous" => JsonDocument.Parse("{\"task_id\":\"one\",\"task_id\":\"two\"}").RootElement.Clone(),
            _ => null,
        };
        var taskId = disqualification == "supplied" ? childSessionId : null;
        var background = disqualification == "background";
        var status = disqualification == "terminal" ? "completed" : "running";
        server.SetSessionInfo(parentSessionId, workspace);
        var messages = disqualification == "conflict"
            ? new[]
            {
                server.CreateTaskMessage("msg-state-first-a", "call-state-first-a", childSessionId, parentSessionId),
                server.CreateTaskMessage("msg-state-first-b", "call-state-first-b", childSessionId, parentSessionId),
            }
            :
            [
                server.CreateTaskMessage(
                    "msg-state-first",
                    "call-state-first",
                    childSessionId,
                    parentSessionId,
                    status,
                    taskId,
                    inputOverride: inputOverride,
                    background: background),
            ];
        server.SetMessages(parentSessionId, messages);
        SetProvisionalChildRoute(server, parentSessionId, childSessionId, workspace);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        }, timeProvider: clock);

        await parent.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        var initialTimerCount = clock.CreatedTimerCount;
        PushPendingChildToolActivity(server, workspace, childSessionId, $"state-first-{disqualification}");
        await WaitUntilAsync(
            () => parent.ExportDiagnosticSnapshot().Events.Any(entry =>
                entry.Kind == "sse"
                && entry.EventType == "message.part.updated"
                && entry.Action == "received"),
            TimeSpan.FromSeconds(3));
        server.PushGlobalEvent(workspace, "session.status", new
        {
            sessionID = parentSessionId,
            status = new { type = "idle" },
        });
        await WaitUntilAsync(
            () => parent.ExportDiagnosticSnapshot().Events.Any(entry =>
                entry.Kind == "sse"
                && entry.EventType == "session.status"
                && entry.SessionMatched == true),
            TimeSpan.FromSeconds(3));

        Assert.Equal(0, GetPendingChildTaskActivityCount(parent));
        Assert.Empty(parent.ChildTaskActivitySummaries);
        Assert.Equal(initialTimerCount, clock.CreatedTimerCount);
    }

    [Fact]
    public async Task UndoRejectsHiddenChildActivityAndRedoAllowsCurrentActivity()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-revert");
        const string parentSessionId = "ses-parent-revert";
        const string childSessionId = "child-revert";
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetMessages(parentSessionId, [server.CreateAssistantMessage(parentSessionId, "msg-revert", "REVERT")]);
        SetProvisionalChildRoute(server, parentSessionId, childSessionId, workspace);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        PushPendingChildToolActivity(server, workspace, childSessionId, "undo");
        await WaitUntilAsync(() => GetPendingChildTaskActivityCount(parent) == 1, TimeSpan.FromSeconds(3));
        var acceptedSessionUpdates = parent.ExportDiagnosticSnapshot().Events.Count(entry =>
            entry.EventType == "session.updated" && entry.Action == "received");
        server.PushGlobalEvent(workspace, "session.updated", new
        {
            sessionID = parentSessionId,
            info = new { id = parentSessionId, title = "New session", directory = workspace, revert = new { messageID = "msg-revert" } },
        });
        await WaitUntilAsync(
            () => GetPendingChildTaskActivityCount(parent) == 0
                && parent.ExportDiagnosticSnapshot().Events.Count(entry =>
                    entry.EventType == "session.updated" && entry.Action == "received") > acceptedSessionUpdates,
            TimeSpan.FromSeconds(3));

        PushPendingChildToolActivity(server, workspace, childSessionId, "redo");
        await Task.Delay(100);
        Assert.Equal(0, GetPendingChildTaskActivityCount(parent));
        acceptedSessionUpdates = parent.ExportDiagnosticSnapshot().Events.Count(entry =>
            entry.EventType == "session.updated" && entry.Action == "received");
        server.PushGlobalEvent(workspace, "session.updated", new
        {
            sessionID = parentSessionId,
            info = new { id = parentSessionId, title = "New session", directory = workspace },
        });
        await WaitUntilAsync(
            () => parent.ExportDiagnosticSnapshot().Events.Count(entry =>
                entry.EventType == "session.updated" && entry.Action == "received") > acceptedSessionUpdates,
            TimeSpan.FromSeconds(3));
        PushPendingChildToolActivity(server, workspace, childSessionId, "after-redo");
        await WaitUntilAsync(() => GetPendingChildTaskActivityCount(parent) == 1, TimeSpan.FromSeconds(3));
        Assert.Empty(parent.ChildTaskActivitySummaries);
    }

    [Fact]
    public async Task AcceptedUndoRejectsActivityEventAlreadyWaitingForStateLock()
    {
        using var server = new MultiSessionOpenCodeServer();
        var clock = new AdjustableTimeProvider();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-undo-writer");
        const string parentSessionId = "ses-parent-undo-writer";
        const string childSessionId = "child-undo-writer";
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetMessages(parentSessionId, [server.CreateAssistantMessage(parentSessionId, "msg-undo-writer", "UNDO")]);
        SetProvisionalChildRoute(server, parentSessionId, childSessionId, workspace);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        }, timeProvider: clock);

        await parent.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        var initialTimerCount = clock.CreatedTimerCount;
        var stateLock = GetStateLock(parent);
        await stateLock.WaitAsync();
        var acceptedSessionUpdates = parent.ExportDiagnosticSnapshot().Events.Count(entry =>
            entry.EventType == "session.updated" && entry.Action == "received");
        try
        {
            server.PushGlobalEvent(workspace, "session.updated", new
            {
                sessionID = parentSessionId,
                info = new { id = parentSessionId, title = "New session", directory = workspace, revert = new { messageID = "msg-undo-writer" } },
            });
            await Task.Delay(100);
            PushPendingChildToolActivity(server, workspace, childSessionId, "undo-writer");
        }
        finally
        {
            stateLock.Release();
        }

        await WaitUntilAsync(
            () => parent.ExportDiagnosticSnapshot().Events.Count(entry =>
                entry.EventType == "session.updated" && entry.Action == "received") > acceptedSessionUpdates,
            TimeSpan.FromSeconds(3));
        server.PushGlobalEvent(workspace, "session.status", new
        {
            sessionID = parentSessionId,
            status = new { type = "idle" },
        });
        await WaitUntilAsync(
            () => parent.ExportDiagnosticSnapshot().Events.Any(entry =>
                entry.Kind == "sse"
                && entry.EventType == "session.status"
                && entry.SessionMatched == true),
            TimeSpan.FromSeconds(3));
        Assert.Equal(0, GetPendingChildTaskActivityCount(parent));
        Assert.Empty(parent.ChildTaskActivitySummaries);
        Assert.Equal(initialTimerCount, clock.CreatedTimerCount);
    }

    [Fact]
    public async Task SharedGlobalPrebindingChildActivityEnforcesCapacityAndIdentityBounds()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-bounds");
        const string parentSessionId = "ses-parent-bounds";
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetMessages(parentSessionId, [server.CreateAssistantMessage(parentSessionId, "msg-bounds", "BOUNDS")]);
        server.SetChildSessions(parentSessionId, Enumerable.Range(0, 65).Select(index => new
        {
            id = $"child-bounds-{index}",
            parentID = parentSessionId,
            directory = workspace,
        }).ToArray());
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        for (var index = 0; index < 65; index++)
        {
            server.PushGlobalEvent(workspace, "message.part.updated", new
            {
                sessionID = $"child-bounds-{index}",
                part = new
                {
                    id = $"part-bounds-{index}",
                    messageID = $"message-bounds-{index}",
                    sessionID = $"child-bounds-{index}",
                    type = "tool",
                    callID = $"call-bounds-{index}",
                    tool = "glob",
                    state = new { status = "running", title = "Bounded" },
                },
            });
        }

        await WaitUntilAsync(() => GetPendingChildTaskActivityCount(parent) == 64, TimeSpan.FromSeconds(3));
        Assert.Equal(64, GetPendingChildTaskActivityCount(parent));

        server.PushGlobalEvent(workspace, "message.part.updated", new
        {
            sessionID = new string('x', 513),
            part = new
            {
                id = "part-oversized-child",
                messageID = "message-oversized-child",
                type = "tool",
                callID = "call-oversized-child",
                tool = "glob",
                state = new { status = "running", title = "Must reject" },
            },
        });
        await Task.Delay(100);
        Assert.Equal(64, GetPendingChildTaskActivityCount(parent));
        Assert.Empty(parent.ChildTaskActivitySummaries);
    }

    [Fact]
    public async Task SharedGlobalPrebindingChildActivityBoundsPartsAndEveryRetainedIdentity()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-part-bounds");
        const string parentSessionId = "ses-parent-part-bounds";
        const string childSessionId = "child-part-bounds";
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetMessages(parentSessionId, [server.CreateAssistantMessage(parentSessionId, "msg-part-bounds", "BOUNDS")]);
        SetProvisionalChildRoute(server, parentSessionId, childSessionId, workspace);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        for (var index = 0; index < 65; index++)
        {
            server.PushGlobalEvent(workspace, "message.part.updated", new
            {
                sessionID = childSessionId,
                part = new
                {
                    id = $"part-bounds-{index}",
                    messageID = $"message-bounds-{index}",
                    sessionID = childSessionId,
                    type = "tool",
                    callID = $"call-bounds-{index}",
                    tool = "glob",
                    state = new { status = "running", title = "Bounded" },
                },
            });
        }

        await WaitUntilAsync(() => GetPendingChildTaskActivityPartCount(parent, childSessionId) == 64, TimeSpan.FromSeconds(3));
        Assert.Equal(64, GetPendingChildTaskActivityPartCount(parent, childSessionId));

        foreach (var oversizedPart in new object[]
                 {
                     new { id = new string('p', 513), messageID = "message-oversized-part", sessionID = childSessionId, type = "tool", callID = "call-oversized-part", tool = "glob", state = new { status = "running", title = "Reject" } },
                     new { id = "part-oversized-message", messageID = new string('m', 513), sessionID = childSessionId, type = "tool", callID = "call-oversized-message", tool = "glob", state = new { status = "running", title = "Reject" } },
                     new { id = "part-oversized-call", messageID = "message-oversized-call", sessionID = childSessionId, type = "tool", callID = new string('c', 513), tool = "glob", state = new { status = "running", title = "Reject" } },
                 })
        {
            server.PushGlobalEvent(workspace, "message.part.updated", new { sessionID = childSessionId, part = oversizedPart });
        }

        await Task.Delay(100);
        Assert.Equal(64, GetPendingChildTaskActivityPartCount(parent, childSessionId));
    }

    [Fact]
    public async Task SharedGlobalPrebindingChildRetryPromotesOnlyLatestRetry()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-retry");
        const string parentSessionId = "ses-parent-retry";
        const string childSessionId = "child-retry";
        const string messageId = "msg-task-retry";
        const string callId = "call-task-retry";
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetMessages(parentSessionId, [server.CreateTaskMessage(messageId, callId, childSessionId, parentSessionId)]);
        SetProvisionalChildRoute(server, parentSessionId, childSessionId, workspace);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        server.PushGlobalEvent(workspace, "session.status", new
        {
            sessionID = childSessionId,
            status = new { type = "retry", attempt = 2, message = "first retry" },
        });
        var rawRetryMessage = "retrying\u0001" + new string('r', 300) + "\u0001final detail";
        var completeRetryMessage = "retrying " + new string('r', 300) + " final detail";
        server.PushGlobalEvent(workspace, "session.status", new
        {
            sessionID = childSessionId,
            status = new { type = "retry", attempt = 3, message = rawRetryMessage },
        });
        server.PushGlobalEvent(workspace, "message.part.updated", new
        {
            sessionID = childSessionId,
            part = new
            {
                id = "part-child-retry",
                messageID = "message-child-retry",
                sessionID = childSessionId,
                type = "tool",
                callID = "call-child-retry",
                tool = "glob",
                state = new { status = "running" },
            },
        });
        await WaitUntilAsync(() => GetPendingChildTaskActivityCount(parent) == 1, TimeSpan.FromSeconds(3));

        server.SetExactTaskChildSession(parentSessionId, messageId, callId, childSessionId, workspace);
        await InvokeRefreshAllAsync(parent, OpenCodeSessionChangeKind.All, "reconciliation", direct: false);
        var key = new OpenCodeSessionBoundTaskKey(parentSessionId, messageId, callId);
        await WaitUntilAsync(
            () => parent.ChildTaskActivitySummaries.TryGetValue(key, out var summary)
                && summary.Kind == OpenCodeTaskActivitySummaryKind.Retry
                && summary.RetryAttempt == 3
                && summary.Title == completeRetryMessage,
            TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task SharedGlobalPrebindingChildIdleClearsOnlyPendingRetry()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-activity-retry-clear");
        const string parentSessionId = "ses-parent-retry-clear";
        const string childSessionId = "child-retry-clear";
        const string messageId = "msg-task-retry-clear";
        const string callId = "call-task-retry-clear";
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetMessages(parentSessionId, [server.CreateTaskMessage(messageId, callId, childSessionId, parentSessionId)]);
        SetProvisionalChildRoute(server, parentSessionId, childSessionId, workspace);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        server.PushGlobalEvent(workspace, "session.status", new
        {
            sessionID = childSessionId,
            status = new { type = "retry", attempt = 2, message = "temporary" },
        });
        await WaitUntilAsync(() => GetPendingChildTaskActivityCount(parent) == 1, TimeSpan.FromSeconds(3));

        server.PushGlobalEvent(workspace, "session.status", new
        {
            sessionID = childSessionId,
            status = new { type = "idle" },
        });
        await WaitUntilAsync(() => GetPendingChildTaskActivityCount(parent) == 0, TimeSpan.FromSeconds(3));

        server.SetExactTaskChildSession(parentSessionId, messageId, callId, childSessionId, workspace);
        await InvokeRefreshAllAsync(parent, OpenCodeSessionChangeKind.All, "retry-clear-reconciliation", direct: false);
        Assert.Empty(parent.ChildTaskActivitySummaries);
    }

    [Theory]
    [InlineData("permission.asked", true)]
    [InlineData("question.asked", false)]
    public async Task SharedGlobalChildOperatorFanoutReachesSameDirectorySafeParentOnly(string eventType, bool permissionEvent)
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-operator-a");
        var otherWorkspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-operator-b");
        const string childSessionId = "child-operator-live";
        server.SetSessionInfo("ses-parent", workspace);
        server.SetSessionInfo("ses-unbound", workspace);
        server.SetSessionInfo("ses-cross", otherWorkspace);
        server.SetSessionInfo(childSessionId, workspace);
        server.SetMessages("ses-parent", [server.CreateTaskMessage("msg-task-parent-operator", "call-task-parent-operator", childSessionId, "ses-parent")]);
        server.SetExactTaskChildSession("ses-parent", "msg-task-parent-operator", "call-task-parent-operator", childSessionId, workspace);
        server.SetMessages("ses-unbound", [server.CreateAssistantMessage("ses-unbound", "msg-unbound-operator", "UNBOUND")]);
        server.SetMessages("ses-cross", [server.CreateTaskMessage("msg-task-cross-operator", "call-task-cross-operator", childSessionId, "ses-cross")]);
        server.SetExactTaskChildSession("ses-cross", "msg-task-cross-operator", "call-task-cross-operator", childSessionId, otherWorkspace);
        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = "ses-parent",
            CreateSessionOnStart = false,
        });
        await using var unbound = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = "ses-unbound",
            CreateSessionOnStart = false,
        });
        await using var crossWorkspaceParent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = otherWorkspace,
            ExistingSessionId = "ses-cross",
            CreateSessionOnStart = false,
        });
        await using var child = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = childSessionId,
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        await unbound.InitializeAsync();
        await crossWorkspaceParent.InitializeAsync();
        await child.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        await WaitUntilAsync(
            () => parent.ChildTaskLifecycles.Count == 1 && crossWorkspaceParent.ChildTaskLifecycles.Count == 1,
            TimeSpan.FromSeconds(3));

        var parentRouted = Assert.IsAssignableFrom<IOpenCodeRoutedPendingInteractionSession>(parent);
        var unboundRouted = Assert.IsAssignableFrom<IOpenCodeRoutedPendingInteractionSession>(unbound);
        var crossRouted = Assert.IsAssignableFrom<IOpenCodeRoutedPendingInteractionSession>(crossWorkspaceParent);
        if (permissionEvent)
        {
            server.SetPermissions(childSessionId, [server.CreateApproval(childSessionId, "perm-child-global", "edit")]);
        }
        else
        {
            server.SetQuestions(childSessionId, [server.CreateQuestion(childSessionId, "question-child-global")]);
        }

        server.PushGlobalEvent(workspace, eventType, new { sessionID = childSessionId });

        if (permissionEvent)
        {
            await WaitUntilAsync(
                () => parentRouted.RoutedPendingApproval?.RequestId == "perm-child-global"
                    && child.PendingApproval?.RequestId == "perm-child-global",
                TimeSpan.FromSeconds(3));
            Assert.Null(parent.PendingApproval);
        }
        else
        {
            await WaitUntilAsync(
                () => parentRouted.RoutedPendingQuestion?.RequestId == "question-child-global"
                    && child.PendingQuestion?.RequestId == "question-child-global",
                TimeSpan.FromSeconds(3));
            Assert.Null(parent.PendingQuestion);
        }

        await Task.Delay(150);
        Assert.Null(unbound.PendingApproval);
        Assert.Null(unbound.PendingQuestion);
        Assert.Null(unboundRouted.RoutedPendingApproval);
        Assert.Null(unboundRouted.RoutedPendingQuestion);
        Assert.Null(crossWorkspaceParent.PendingApproval);
        Assert.Null(crossWorkspaceParent.PendingQuestion);
        Assert.Null(crossRouted.RoutedPendingApproval);
        Assert.Null(crossRouted.RoutedPendingQuestion);
        Assert.Empty(server.EventRequestPaths);
    }

    [Theory]
    [InlineData("permission.asked", true)]
    [InlineData("question.asked", false)]
    public async Task SharedGlobalChildOperatorFanoutRefreshesSafeParentTaskTruthBeforeSelectingRoutedPending(string eventType, bool permissionEvent)
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-child-operator-refresh");
        const string parentSessionId = "ses-parent-refresh-child-operator";
        const string childSessionId = "child-operator-refresh";
        server.SetSessionInfo(parentSessionId, workspace);
        server.SetSessionInfo(childSessionId, workspace);
        SetProvisionalChildRoute(server, parentSessionId, childSessionId, workspace);

        await using var parent = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = parentSessionId,
            CreateSessionOnStart = false,
        });
        await using var child = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = childSessionId,
            CreateSessionOnStart = false,
        });

        await parent.InitializeAsync();
        await child.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        Assert.Empty(parent.ChildTaskLifecycles);

        server.SetMessages(parentSessionId, [server.CreateTaskMessage("msg-task-refresh-operator", "call-task-refresh-operator", childSessionId, parentSessionId)]);
        server.SetExactTaskChildSession(parentSessionId, "msg-task-refresh-operator", "call-task-refresh-operator", childSessionId, workspace);
        var parentRouted = Assert.IsAssignableFrom<IOpenCodeRoutedPendingInteractionSession>(parent);
        if (permissionEvent)
        {
            server.SetPermissions(childSessionId, [server.CreateApproval(childSessionId, "perm-child-refresh-global", "edit")]);
        }
        else
        {
            server.SetQuestions(childSessionId, [server.CreateQuestion(childSessionId, "question-child-refresh-global")]);
        }

        server.PushGlobalEvent(workspace, eventType, new { sessionID = childSessionId });

        if (permissionEvent)
        {
            await WaitUntilAsync(
                () => parent.ChildTaskLifecycles.Count == 1
                    && parentRouted.RoutedPendingApproval?.RequestId == "perm-child-refresh-global"
                    && child.PendingApproval?.RequestId == "perm-child-refresh-global",
                TimeSpan.FromSeconds(3));
            Assert.Null(parent.PendingApproval);
        }
        else
        {
            await WaitUntilAsync(
                () => parent.ChildTaskLifecycles.Count == 1
                    && parentRouted.RoutedPendingQuestion?.RequestId == "question-child-refresh-global"
                    && child.PendingQuestion?.RequestId == "question-child-refresh-global",
                TimeSpan.FromSeconds(3));
            Assert.Null(parent.PendingQuestion);
        }

        Assert.Empty(server.EventRequestPaths);
    }

    [Fact]
    public async Task SharedGlobalChildPermissionRepairDoesNotAutoReuseAlwaysGrantAgainstStaleSafeParentTruth()
    {
        var storageRoot = CreateTemporaryDirectory();
        var workspace = CreateTemporaryDirectory();
        try
        {
            using var server = new MultiSessionOpenCodeServer();
            var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
            const string parentSessionId = "ses-parent-stale-child-approval-reuse";
            const string childSessionId = "child-stale-approval-reuse";
            server.SetSessionInfo(parentSessionId, workspace);
            server.SetSessionInfo(childSessionId, workspace);
            server.SetMessages(parentSessionId, [server.CreateTaskMessage("msg-task-stale-approval-safe", "call-task-stale-approval-safe", childSessionId, parentSessionId)]);
            server.SetExactTaskChildSession(parentSessionId, "msg-task-stale-approval-safe", "call-task-stale-approval-safe", childSessionId, workspace);
            server.SetPermissions(childSessionId, [server.CreateApproval(childSessionId, "perm-child-stale-seed", "edit")]);

            await using var parent = CreateSession(
                server,
                leaseProvider,
                new OpenCodeRuntimeConfiguration
                {
                    WorkspacePath = workspace,
                    ExistingSessionId = parentSessionId,
                    CreateSessionOnStart = false,
                },
                storageRoot,
                new OpenCodePersistenceOptions { Enabled = true, AutosaveEnabled = false });

            await parent.InitializeAsync();
            await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
            var parentRouted = Assert.IsAssignableFrom<IOpenCodeRoutedPendingInteractionSession>(parent);
            await WaitUntilAsync(
                () => parentRouted.RoutedPendingApproval?.RequestId == "perm-child-stale-seed",
                TimeSpan.FromSeconds(3));

            var permissionRequestsBeforeSeedReply = server.PermissionRequestCount;
            server.SetPermissions(childSessionId, []);
            await parentRouted.RespondToRoutedApprovalAsync(
                parentRouted.RoutedPendingApproval!,
                new OpenCodeApprovalDecision("perm-child-stale-seed", OpenCodeApprovalReply.Always));
            Assert.Null(parentRouted.RoutedPendingApproval);
            Assert.Equal(permissionRequestsBeforeSeedReply + 1, server.PermissionRequestCount);

            var replyIdsAfterSeed = server.PermissionReplyIds.ToArray();
            Assert.Contains("perm-child-stale-seed", replyIdsAfterSeed);

            server.SetMessages(parentSessionId, [server.CreateTaskMessage("msg-task-stale-approval-safe", "call-task-stale-approval-safe", childSessionId, parentSessionId, status: "completed")]);
            server.SetPermissions(childSessionId, [server.CreateApproval(childSessionId, "perm-child-stale-reuse", "edit")]);
            var permissionRequestsBeforeEvent = server.PermissionRequestCount;

            server.PushGlobalEvent(workspace, "permission.asked", new { sessionID = childSessionId });

            await WaitUntilAsync(
                () => server.PermissionRequestCount > permissionRequestsBeforeEvent
                    && parent.ChildTaskLifecycles.Count == 1
                    && parent.ChildTaskLifecycles.All(static lifecycle => !lifecycle.IsActive),
                TimeSpan.FromSeconds(3));

            Assert.Null(parent.PendingApproval);
            Assert.Null(parentRouted.RoutedPendingApproval);
            Assert.Equal(replyIdsAfterSeed, server.PermissionReplyIds);
            Assert.DoesNotContain("perm-child-stale-reuse", server.PermissionReplyIds);
            Assert.Empty(server.EventRequestPaths);
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
            Directory.Delete(workspace, recursive: true);
        }
    }

    [Fact]
    public async Task SameSessionOperatorEventBecomesVisibleBeforeSlowRefreshCompletes()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-same-session-fast-lane");
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });

        await session.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        var slowRoutesEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSlowRoutes = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        server.GateSlowRoutes(OpenCodeSlowLaneLimiter.DefaultLimit, slowRoutesEntered, releaseSlowRoutes);

        var slowRefresh = InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.All, "reconciliation", direct: false);
        try
        {
            await slowRoutesEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            server.SetPermissions(session.SessionId, [server.CreateApproval(session.SessionId, "perm-same-session", "edit")]);
            server.SetQuestions(session.SessionId, [server.CreateQuestion(session.SessionId, "question-same-session")]);
            server.PushGlobalEvent(workspace, "permission.asked", new { sessionID = session.SessionId });
            server.PushGlobalEvent(workspace, "question.asked", new { sessionID = session.SessionId });

            await WaitUntilAsync(
                () => session.PendingApproval?.RequestId == "perm-same-session"
                    && session.PendingQuestion?.RequestId == "question-same-session"
                    && session.State == OpenCodeSessionState.WaitingForApproval,
                TimeSpan.FromSeconds(3));
            Assert.Equal(OpenCodeSlowLaneLimiter.DefaultLimit, server.ActiveSlowRouteRequestCount);
        }
        finally
        {
            releaseSlowRoutes.SetResult();
        }

        await slowRefresh.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal("perm-same-session", session.PendingApproval?.RequestId);
        Assert.Equal("question-same-session", session.PendingQuestion?.RequestId);
    }

    [Fact]
    public async Task SameSessionStaleSlowRefreshDoesNotRestoreOlderOperatorState()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-stale-operator-state");
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });

        await session.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.SetPermissions(session.SessionId, [server.CreateApproval(session.SessionId, "perm-old", "edit")]);
        server.SetQuestions(session.SessionId, [server.CreateQuestion(session.SessionId, "question-old")]);
        var permissionRequests = server.PermissionRequestCount;
        var questionRequests = server.QuestionRequestCount;
        var slowRoutesEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSlowRoutes = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        server.GateSlowRoutes(OpenCodeSlowLaneLimiter.DefaultLimit, slowRoutesEntered, releaseSlowRoutes);

        var slowRefresh = InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.All, "reconciliation", direct: false);
        try
        {
            await slowRoutesEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            await WaitUntilAsync(
                () => server.PermissionRequestCount > permissionRequests && server.QuestionRequestCount > questionRequests,
                TimeSpan.FromSeconds(3));

            server.SetPermissions(session.SessionId, [server.CreateApproval(session.SessionId, "perm-new", "edit")]);
            server.SetQuestions(session.SessionId, [server.CreateQuestion(session.SessionId, "question-new")]);
            server.PushGlobalEvent(workspace, "permission.asked", new { sessionID = session.SessionId });
            await WaitUntilAsync(() => session.PendingApproval?.RequestId == "perm-new", TimeSpan.FromSeconds(3));
            server.PushGlobalEvent(workspace, "question.asked", new { sessionID = session.SessionId });

            await WaitUntilAsync(
                () => session.PendingApproval?.RequestId == "perm-new"
                    && session.PendingQuestion?.RequestId == "question-new",
                TimeSpan.FromSeconds(3));
        }
        finally
        {
            releaseSlowRoutes.SetResult();
        }

        await slowRefresh.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal("perm-new", session.PendingApproval?.RequestId);
        Assert.Equal("question-new", session.PendingQuestion?.RequestId);
    }

    [Fact]
    public async Task ApprovalReplyPreventsStaleSlowRefreshFromRestoringResolvedApproval()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-stale-approval-reply");
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });

        await session.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        server.SetPermissions(session.SessionId, [server.CreateApproval(session.SessionId, "perm-replied", "edit")]);
        server.PushGlobalEvent(workspace, "permission.asked", new { sessionID = session.SessionId });
        await WaitUntilAsync(() => session.PendingApproval?.RequestId == "perm-replied", TimeSpan.FromSeconds(3));

        var permissionRequests = server.PermissionRequestCount;
        var slowRoutesEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSlowRoutes = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var queuedRepairEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseQueuedRepair = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        server.GateSlowRoutes(OpenCodeSlowLaneLimiter.DefaultLimit, slowRoutesEntered, releaseSlowRoutes);

        var slowRefresh = InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.All, "reconciliation", direct: false);
        try
        {
            await slowRoutesEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            await WaitUntilAsync(() => server.PermissionRequestCount > permissionRequests, TimeSpan.FromSeconds(3));
            server.GatePermissionRoute(queuedRepairEntered, releaseQueuedRepair);

            var response = session.RespondToApprovalAsync(new OpenCodeApprovalDecision("perm-replied", OpenCodeApprovalReply.Once));
            releaseSlowRoutes.SetResult();
            await queuedRepairEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            server.SetPermissions(session.SessionId, []);
            releaseQueuedRepair.SetResult(true);
            await response.WaitAsync(TimeSpan.FromSeconds(3));
            await WaitUntilAsync(() => session.PendingApproval is null, TimeSpan.FromSeconds(3));

            await slowRefresh.WaitAsync(TimeSpan.FromSeconds(8));
            Assert.Null(session.PendingApproval);
        }
        finally
        {
            releaseSlowRoutes.TrySetResult();
            releaseQueuedRepair.TrySetResult(true);
        }
    }

    [Fact]
    public async Task QuestionReplyPreventsStaleSlowRefreshFromRestoringResolvedQuestion()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-stale-question-reply");
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });

        await session.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        server.SetQuestions(session.SessionId, [server.CreateQuestion(session.SessionId, "question-replied")]);
        server.PushGlobalEvent(workspace, "question.asked", new { sessionID = session.SessionId });
        await WaitUntilAsync(() => session.PendingQuestion?.RequestId == "question-replied", TimeSpan.FromSeconds(3));

        var questionRequests = server.QuestionRequestCount;
        var slowRoutesEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSlowRoutes = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var queuedRepairEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseQueuedRepair = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        server.GateSlowRoutes(OpenCodeSlowLaneLimiter.DefaultLimit, slowRoutesEntered, releaseSlowRoutes);

        var slowRefresh = InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.All, "reconciliation", direct: false);
        try
        {
            await slowRoutesEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            await WaitUntilAsync(() => server.QuestionRequestCount > questionRequests, TimeSpan.FromSeconds(3));
            server.GateQuestionRoute(queuedRepairEntered, releaseQueuedRepair);

            var response = session.RespondToQuestionAsync(new OpenCodeQuestionResponse("question-replied", [["continue"]]));
            releaseSlowRoutes.SetResult();
            await queuedRepairEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            server.SetQuestions(session.SessionId, []);
            releaseQueuedRepair.SetResult(true);
            await response.WaitAsync(TimeSpan.FromSeconds(3));
            await WaitUntilAsync(() => session.PendingQuestion is null, TimeSpan.FromSeconds(3));

            await slowRefresh.WaitAsync(TimeSpan.FromSeconds(8));
            Assert.Null(session.PendingQuestion);
        }
        finally
        {
            releaseSlowRoutes.TrySetResult();
            releaseQueuedRepair.TrySetResult(true);
        }
    }

    [Fact]
    public async Task QuestionRejectPreventsStaleSlowRefreshFromRestoringResolvedQuestion()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-stale-question-reject");
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });

        await session.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        server.SetQuestions(session.SessionId, [server.CreateQuestion(session.SessionId, "question-rejected")]);
        server.PushGlobalEvent(workspace, "question.asked", new { sessionID = session.SessionId });
        await WaitUntilAsync(() => session.PendingQuestion?.RequestId == "question-rejected", TimeSpan.FromSeconds(3));

        var questionRequests = server.QuestionRequestCount;
        var slowRoutesEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSlowRoutes = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var queuedRepairEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseQueuedRepair = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        server.GateSlowRoutes(OpenCodeSlowLaneLimiter.DefaultLimit, slowRoutesEntered, releaseSlowRoutes);

        var slowRefresh = InvokeRefreshAllAsync(session, OpenCodeSessionChangeKind.All, "reconciliation", direct: false);
        try
        {
            await slowRoutesEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            await WaitUntilAsync(() => server.QuestionRequestCount > questionRequests, TimeSpan.FromSeconds(3));
            server.GateQuestionRoute(queuedRepairEntered, releaseQueuedRepair);

            var response = session.RejectQuestionAsync("question-rejected");
            releaseSlowRoutes.SetResult();
            await queuedRepairEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            server.SetQuestions(session.SessionId, []);
            releaseQueuedRepair.SetResult(true);
            await response.WaitAsync(TimeSpan.FromSeconds(3));
            await WaitUntilAsync(() => session.PendingQuestion is null, TimeSpan.FromSeconds(3));

            await slowRefresh.WaitAsync(TimeSpan.FromSeconds(8));
            Assert.Null(session.PendingQuestion);
        }
        finally
        {
            releaseSlowRoutes.TrySetResult();
            releaseQueuedRepair.TrySetResult(true);
        }
    }

    [Fact]
    public async Task CancelledStartupAfterLeaseDuringBootstrapDoesNotPoisonRemainingSharedStartup()
    {
        using var server = new MultiSessionOpenCodeServer();
        server.SetProviderPayload(new
        {
            connected = new[] { "openai" },
            @default = new { providerID = "openai", modelID = "gpt-bootstrap" },
            all = new object[]
            {
                new
                {
                    id = "openai",
                    name = "OpenAI",
                    models = new Dictionary<string, object>
                    {
                        ["gpt-bootstrap"] = new
                        {
                            id = "gpt-bootstrap",
                            providerID = "openai",
                            name = "GPT Bootstrap",
                            capabilities = new { reasoning = false },
                            limit = new { context = 128_000 },
                        },
                    },
                },
            },
        });
        server.SetAgentsPayload(new object[] { new { name = "build", description = "Build", mode = "primary", native = true } });
        server.SetCommandsPayload(new object[] { new { name = "safe", description = "Safe command", source = "command", hints = Array.Empty<string>() } });
        var providerEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseProvider = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        server.GateProviderRoute(providerEntered, releaseProvider);
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-bootstrap-cancel");
        var first = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });
        var second = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });
        using var firstStartupCts = new CancellationTokenSource();

        try
        {
            var firstStartup = first.InitializeAsync(firstStartupCts.Token);
            await providerEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            var secondStartup = second.InitializeAsync();
            await WaitUntilAsync(() => leaseProvider.ActiveLeaseCount == 2, TimeSpan.FromSeconds(3));

            firstStartupCts.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => firstStartup);

            releaseProvider.SetResult(true);
            await secondStartup.WaitAsync(TimeSpan.FromSeconds(3));
            await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

            Assert.Equal(OpenCodeSessionState.Ready, second.State);
            Assert.Equal(new OpenCodeModelSelection("openai", "gpt-bootstrap"), second.Capabilities.CurrentModel);
            Assert.Equal("build", second.Capabilities.CurrentAgent);
            Assert.Equal("safe", Assert.Single(second.Capabilities.AvailableCommands).Name);
            Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, second.RuntimeBootstrapFacts.ProviderRouteState);
            Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, second.RuntimeBootstrapFacts.AgentRouteState);
            Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, second.RuntimeBootstrapFacts.CommandRouteState);
            Assert.Equal(1, server.ProviderRequestCount);
            Assert.Equal(1, server.AgentRequestCount);
            Assert.Equal(1, server.CommandRequestCount);
            Assert.Equal(["/global/event"], server.GlobalEventRequestPaths);
            Assert.Equal(1, leaseProvider.ReleaseCount);
            Assert.Equal(1, leaseProvider.ActiveLeaseCount);
        }
        finally
        {
            releaseProvider.TrySetResult(true);
            await first.DisposeAsync();
            await second.DisposeAsync();
        }
    }

    [Fact]
    public async Task BootstrapCacheRetriesAfterUnknownRouteFactsAndCachesCoherentFacts()
    {
        var cache = new OpenCodeRuntimeBootstrapCache();
        var loadCount = 0;
        var unknownFacts = OpenCodeRuntimeBootstrapFacts.Empty;
        var coherentFacts = new OpenCodeRuntimeBootstrapFacts(
            OpenCodeRuntimeRouteSupport.Supported,
            OpenCodeRuntimeRouteSupport.Supported,
            OpenCodeRuntimeRouteSupport.Supported,
            Array.Empty<OpenCodeModelOption>(),
            null,
            Array.Empty<OpenCodeAgentOption>(),
            Array.Empty<OpenCodeCommandOption>());

        var first = await cache.GetOrLoadAsync(_ =>
        {
            loadCount++;
            return Task.FromResult(unknownFacts);
        }, CancellationToken.None);
        var second = await cache.GetOrLoadAsync(_ =>
        {
            loadCount++;
            return Task.FromResult(coherentFacts);
        }, CancellationToken.None);
        var third = await cache.GetOrLoadAsync(_ => throw new InvalidOperationException("Coherent facts should stay cached."), CancellationToken.None);

        Assert.True(first.HasUnknownRouteState);
        Assert.False(second.HasUnknownRouteState);
        Assert.Same(second, third);
        Assert.Equal(2, loadCount);
    }

    [Fact]
    public async Task BootstrapCacheEvictsUnknownCompletionAfterSoleWaiterCancels()
    {
        var cache = new OpenCodeRuntimeBootstrapCache();
        var releaseFirstLoad = new TaskCompletionSource<OpenCodeRuntimeBootstrapFacts>();
        var secondLoadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var loadCount = 0;
        using var waiterCancellation = new CancellationTokenSource();

        var first = cache.GetOrLoadAsync(_ =>
        {
            loadCount++;
            return releaseFirstLoad.Task;
        }, waiterCancellation.Token);

        waiterCancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        releaseFirstLoad.SetResult(OpenCodeRuntimeBootstrapFacts.Empty);

        var coherentFacts = new OpenCodeRuntimeBootstrapFacts(
            OpenCodeRuntimeRouteSupport.Supported,
            OpenCodeRuntimeRouteSupport.Supported,
            OpenCodeRuntimeRouteSupport.Supported,
            Array.Empty<OpenCodeModelOption>(),
            null,
            Array.Empty<OpenCodeAgentOption>(),
            Array.Empty<OpenCodeCommandOption>());
        var second = await cache.GetOrLoadAsync(_ =>
        {
            loadCount++;
            Assert.True(releaseFirstLoad.Task.IsCompletedSuccessfully);
            secondLoadStarted.SetResult();
            return Task.FromResult(coherentFacts);
        }, CancellationToken.None);

        Assert.True(secondLoadStarted.Task.IsCompletedSuccessfully);
        Assert.Same(coherentFacts, second);
        Assert.Equal(2, loadCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BootstrapCacheEvictsFaultedAndCanceledCompletionsAfterSoleWaiterCancels(bool cancelSource)
    {
        var cache = new OpenCodeRuntimeBootstrapCache();
        var releaseFirstLoad = new TaskCompletionSource<OpenCodeRuntimeBootstrapFacts>();
        var loadCount = 0;
        using var waiterCancellation = new CancellationTokenSource();

        var first = cache.GetOrLoadAsync(_ =>
        {
            loadCount++;
            return releaseFirstLoad.Task;
        }, waiterCancellation.Token);

        waiterCancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        if (cancelSource)
        {
            releaseFirstLoad.SetCanceled();
        }
        else
        {
            releaseFirstLoad.SetException(new InvalidOperationException("Controlled bootstrap failure."));
        }

        var coherentFacts = new OpenCodeRuntimeBootstrapFacts(
            OpenCodeRuntimeRouteSupport.Supported,
            OpenCodeRuntimeRouteSupport.Supported,
            OpenCodeRuntimeRouteSupport.Supported,
            Array.Empty<OpenCodeModelOption>(),
            null,
            Array.Empty<OpenCodeAgentOption>(),
            Array.Empty<OpenCodeCommandOption>());
        var second = await cache.GetOrLoadAsync(_ =>
        {
            loadCount++;
            return Task.FromResult(coherentFacts);
        }, CancellationToken.None);

        Assert.Same(coherentFacts, second);
        Assert.Equal(2, loadCount);
    }

    [Fact]
    public async Task GlobalEventFanoutUsesAuthoritativeSessionIdFallbackForSameSessionDirectoryMismatch()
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
        var globalEventHub = leaseProvider.GetGlobalEventHub(workspace);
        Assert.NotNull(globalEventHub);
        using var globalHubDiagnostics = new GlobalHubDiagnosticProbe(globalEventHub);

        var firstDelivered = globalHubDiagnostics.WaitForAsync(
            entry => entry.EventType == "session.compacted"
                && entry.DeliverySessionId == first.SessionId
                && entry.Action == "delivered",
            TimeSpan.FromSeconds(3));
        server.PushGlobalEvent(workspace, "session.compacted", new
        {
            sessionID = first.SessionId,
        });

        var firstDeliveredDiagnostic = await firstDelivered;
        Assert.Equal(1, firstDeliveredDiagnostic.SubscriberCount);

        var mismatchDelivered = globalHubDiagnostics.WaitForAsync(
            entry => entry.EventType == "session.compacted"
                && entry.DeliverySessionId == first.SessionId
                && entry.Action == "delivered-session-id-directory-mismatch"
                && entry.DirectoryMatched == false,
            TimeSpan.FromSeconds(3));
        server.PushGlobalEvent(Path.Combine(workspace, "other"), "session.compacted", new
        {
            sessionID = first.SessionId,
        });
        var mismatchDeliveredDiagnostic = await mismatchDelivered;
        Assert.Equal(1, mismatchDeliveredDiagnostic.SubscriberCount);
        await WaitUntilAsync(
            () => first.ExportDiagnosticSnapshot().Events.Any(entry =>
                entry.Kind == "sse"
                && entry.EventType == "session.compacted"
                && entry.Action == "received"
                && entry.DirectoryMatched == false),
            TimeSpan.FromSeconds(3));

        var secondDelivered = globalHubDiagnostics.WaitForAsync(
            entry => entry.EventType == "session.compacted"
                && entry.DeliverySessionId == second.SessionId
                && entry.Action == "delivered",
            TimeSpan.FromSeconds(3));
        server.PushGlobalEvent(workspace, "session.compacted", new
        {
            sessionID = second.SessionId,
        });

        var secondDeliveredDiagnostic = await secondDelivered;
        Assert.Equal(1, secondDeliveredDiagnostic.SubscriberCount);

        server.PushGlobalEvent(workspace, "session.compacted", new { compacted = true });
        await WaitUntilAsync(() => first.State == OpenCodeSessionState.Faulted, TimeSpan.FromSeconds(3));
        Assert.Contains(first.ExportDiagnosticSnapshot().Events, entry =>
            entry.Kind == "global-hub"
            && entry.Action == "envelope-error"
            && entry.ReceiveState == "parse-or-envelope-error"
            && entry.GlobalEventOutcome == "rejected"
            && entry.GlobalEventTerminalClassification == "protocol-or-transport-terminal");
        Assert.Empty(server.EventRequestPaths);
    }

    [Fact]
    public async Task GlobalEventFanoutDoesNotUseLowercaseSessionIdForDirectoryMismatchFallback()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-lower-session-a");
        var otherWorkspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-lower-session-b");
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });

        await session.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.SetMessages(session.SessionId, [server.CreateAssistantMessage(session.SessionId, "msg_lowercase_mismatch", "LOWERCASE MISMATCH")]);
        server.PushGlobalEvent(otherWorkspace, "message.updated", new { sessionId = session.SessionId });

        await Task.Delay(300);

        Assert.DoesNotContain(session.Messages, message => HasText(message, "LOWERCASE MISMATCH"));
        Assert.DoesNotContain(session.ExportDiagnosticSnapshot().Events, entry =>
            entry.Kind == "global-hub"
            && entry.EventType == "message.updated"
            && entry.Action == "delivered-session-id-directory-mismatch");
    }

    [Fact]
    public async Task CrossWorkspaceManagedSessionsShareOneGlobalStreamAndKeepDifferentSessionEventsIsolated()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var firstWorkspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-cross-a");
        var secondWorkspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-cross-b");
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

        server.SetMessages(first.SessionId, [server.CreateAssistantMessage(first.SessionId, "msg_first_cross", "FIRST CROSS")]);
        server.PushGlobalEvent(firstWorkspace, "message.updated", new { sessionID = first.SessionId });
        await WaitUntilAsync(() => HasText(first, "FIRST CROSS"), TimeSpan.FromSeconds(3));
        Assert.DoesNotContain(second.Messages, message => HasText(message, "FIRST CROSS"));

        server.SetMessages(first.SessionId, [server.CreateAssistantMessage(first.SessionId, "msg_wrong_dir", "WRONG DIRECTORY")]);
        server.PushGlobalEvent(secondWorkspace, "message.updated", new { sessionID = first.SessionId });
        await WaitUntilAsync(() => HasText(first, "WRONG DIRECTORY"), TimeSpan.FromSeconds(3));
        Assert.DoesNotContain(second.Messages, message => HasText(message, "WRONG DIRECTORY"));

        server.SetMessages(second.SessionId, [server.CreateAssistantMessage(second.SessionId, "msg_wrong_session", "WRONG SESSION")]);
        server.PushGlobalEvent(firstWorkspace, "message.updated", new { sessionID = second.SessionId });
        await Task.Delay(300);
        Assert.DoesNotContain(first.Messages, message => HasText(message, "WRONG SESSION"));

        server.SetMessages(second.SessionId, [server.CreateAssistantMessage(second.SessionId, "msg_second_cross", "SECOND CROSS")]);
        server.PushGlobalEvent(secondWorkspace, "message.updated", new { sessionID = second.SessionId });
        await WaitUntilAsync(() => HasText(second, "SECOND CROSS"), TimeSpan.FromSeconds(3));
        Assert.DoesNotContain(first.Messages, message => HasText(message, "SECOND CROSS"));
        Assert.Empty(server.EventRequestPaths);
    }

    [Fact]
    public async Task ManagedSessionErrorWithAuthoritativeSessionIdAndDirectoryMismatchUnblocksPrompt()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-prompt-error-a");
        var equivalentDirectory = Path.Combine(Path.GetTempPath(), "opencodeavalonia-prompt-error-alias");
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });
        var errorChanges = 0;
        session.Changed += (_, args) =>
        {
            if (args.Kind.HasFlag(OpenCodeSessionChangeKind.Error))
            {
                errorChanges++;
            }
        };

        await session.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        await session.SubmitAsync("use unsupported model through mapped path");

        server.PushGlobalEvent(equivalentDirectory, "session.error", new
        {
            sessionID = session.SessionId,
            error = "Bad Request",
            detail = "The 'gpt-5.5-pro' model is not supported. Authorization: Bearer SECRET_token api_key=SECRET_key",
        });

        await WaitUntilAsync(
            () => session.State == OpenCodeSessionState.Ready
                && session.Messages.Any(message => message.Role == OpenCodeMessageRole.Assistant
                    && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Metadata.TryGetValue("source", out var source)
                        && string.Equals(source, "opencodeavalonia_runtime_prompt_error", StringComparison.Ordinal))),
            TimeSpan.FromSeconds(3));
        await WaitUntilAsync(
            () => session.ExportDiagnosticSnapshot().Events.Any(entry =>
                entry.Kind == "global-hub"
                && entry.EventType == "session.error"
                && entry.Action == "delivered-session-id-directory-mismatch"
                && entry.ReceiveState == "session-id-directory-mismatch-tolerated"
                && entry.DirectoryMatched == false
                && entry.ActiveSubscriptionMatched == true),
            TimeSpan.FromSeconds(3));

        Assert.True(errorChanges > 0);
        Assert.Equal("Ready", session.StatusText);
        Assert.Contains("Bad Request", session.LastError, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_token", session.LastError, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_key", session.LastError, StringComparison.Ordinal);
        var terminal = Assert.Single(session.Messages.Where(message => message.Role == OpenCodeMessageRole.Assistant
            && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Metadata.TryGetValue("source", out var source)
                && string.Equals(source, "opencodeavalonia_runtime_prompt_error", StringComparison.Ordinal))));
        var terminalText = terminal.Parts.OfType<OpenCodeTextMessagePart>().Single().Text;
        Assert.Contains("gpt-5.5-pro", terminalText, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_token", terminalText, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_key", terminalText, StringComparison.Ordinal);
        Assert.Equal("error", terminal.Metadata.FinishReason);
        Assert.Contains(session.ExportDiagnosticSnapshot().Events, entry =>
            entry.Kind == "sse"
            && entry.EventType == "session.error"
            && entry.Action == "received"
            && entry.DirectoryMatched == false);
        await session.SubmitAsync("next prompt after mapped-path error");
        Assert.Contains(session.Messages, message => message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == "next prompt after mapped-path error"));
    }

    [Fact]
    public async Task CrossWorkspaceManagedSessionCancellationPostsOnlyTheActiveSessionAbortRoute()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var firstWorkspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-cancel-a");
        var secondWorkspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-cancel-b");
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

        await first.CancelAsync();

        Assert.Equal([first.SessionId], server.AbortSessionIds);

        await second.CancelAsync();

        Assert.Equal([first.SessionId, second.SessionId], server.AbortSessionIds);
        Assert.NotEqual(first.SessionId, second.SessionId);
    }

    [Fact]
    public async Task CrossWorkspaceManagedApprovalsStaySessionScoped()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var firstWorkspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-approval-a");
        var secondWorkspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-approval-b");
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

        server.SetPermissions(first.SessionId, [server.CreateApproval(first.SessionId, "perm-first", "read")]);
        server.SetPermissions(second.SessionId, [server.CreateApproval(second.SessionId, "perm-second", "write")]);
        server.PushGlobalEvent(secondWorkspace, "permission.asked", new { sessionID = second.SessionId });
        await Task.Delay(300);
        Assert.Null(first.PendingApproval);
        Assert.Equal("perm-second", second.PendingApproval?.RequestId);

        server.PushGlobalEvent(firstWorkspace, "permission.asked", new { sessionID = first.SessionId });
        await WaitUntilAsync(() => first.PendingApproval?.RequestId == "perm-first", TimeSpan.FromSeconds(3));
        Assert.Equal("perm-second", second.PendingApproval?.RequestId);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            first.RespondToApprovalAsync(new OpenCodeApprovalDecision("perm-second", OpenCodeApprovalReply.Once)));
        Assert.Contains("not pending", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(server.PermissionReplyIds);

        await first.RespondToApprovalAsync(new OpenCodeApprovalDecision("perm-first", OpenCodeApprovalReply.Once));

        Assert.Equal(["perm-first"], server.PermissionReplyIds);
        Assert.Empty(server.EventRequestPaths);
    }

    [Fact]
    public async Task CrossWorkspaceManagedQuestionsStaySessionScoped()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var firstWorkspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-question-a");
        var secondWorkspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-question-b");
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

        server.SetQuestions(first.SessionId, [server.CreateQuestion(first.SessionId, "question-first")]);
        server.SetQuestions(second.SessionId, [server.CreateQuestion(second.SessionId, "question-second")]);
        server.PushGlobalEvent(secondWorkspace, "question.asked", new { sessionID = second.SessionId });
        await Task.Delay(300);
        Assert.Null(first.PendingQuestion);
        Assert.Equal("question-second", second.PendingQuestion?.RequestId);

        server.PushGlobalEvent(firstWorkspace, "question.asked", new { sessionID = first.SessionId });
        await WaitUntilAsync(() => first.PendingQuestion?.RequestId == "question-first", TimeSpan.FromSeconds(3));
        Assert.Equal("question-second", second.PendingQuestion?.RequestId);

        var replyError = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            first.RespondToQuestionAsync(new OpenCodeQuestionResponse("question-second", [["continue"]])));
        var rejectError = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            first.RejectQuestionAsync("question-second"));
        Assert.Contains("not pending", replyError.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("not pending", rejectError.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(server.QuestionReplyIds);
        Assert.Empty(server.QuestionRejectIds);

        await first.RespondToQuestionAsync(new OpenCodeQuestionResponse("question-first", [["continue"]]));

        Assert.Equal(["question-first"], server.QuestionReplyIds);
        Assert.Empty(server.QuestionRejectIds);
        Assert.Empty(server.EventRequestPaths);
    }

    [Fact]
    public async Task CatalogRoutesFilterExplicitMismatchedWorkspaceRows()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var firstWorkspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-catalog-a");
        var secondWorkspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-catalog-b");
        server.SetSessionCatalogPayload(new object[]
        {
            new { id = "ses-a", title = "A", directory = firstWorkspace },
            new { id = "ses-b", title = "B", directory = secondWorkspace },
            new { id = "ses-legacy", title = "Legacy no directory" },
        });
        server.SetSessionInfo("ses-a", firstWorkspace);
        server.SetSessionInfo("ses-b", secondWorkspace);
        server.SetChildSessions("ses-a", new object[]
        {
            new { id = "ses-child-a", parentID = "ses-a", directory = firstWorkspace },
            new { id = "ses-child-b", parentID = "ses-a", directory = secondWorkspace },
        });
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = firstWorkspace,
            CreateSessionOnStart = false,
        });

        await session.InitializeAsync();

        var catalog = await ((IOpenCodeSessionCatalogSession)session).ListSessionsAsync();
        Assert.Contains(catalog, item => item.Reference.SessionId == "ses-a");
        Assert.Contains(catalog, item => item.Reference.SessionId == "ses-legacy");
        Assert.DoesNotContain(catalog, item => item.Reference.SessionId == "ses-b");

        var own = await ((IOpenCodeSessionCatalogSession)session).GetSessionAsync("ses-a");
        var other = await ((IOpenCodeSessionCatalogSession)session).GetSessionAsync("ses-b");
        Assert.NotNull(own);
        Assert.Null(other);

        var children = await ((IOpenCodeSessionCatalogSession)session).ListChildSessionsAsync("ses-a");
        Assert.Contains(children, child => child.SessionId == "ses-child-a");
        Assert.DoesNotContain(children, child => child.SessionId == "ses-child-b");
    }

    [Fact]
    public void WorkspaceIdentityComparerMatchesMappedDriveToResolvedUncOnly()
    {
        var comparer = CreateMappedDriveWorkspaceIdentityComparer();

        Assert.True(comparer.AreEquivalent(@"Z:\home\operator", @"\\wsl.localhost\Ubuntu-24.04\home\operator"));
        Assert.True(comparer.AreEquivalent(@"Z:\home\.\simoy\\", @"\\wsl.localhost\Ubuntu-24.04\home\other\..\simoy"));
        Assert.False(comparer.AreEquivalent(@"Z:\home\operator", @"\\wsl.localhost\Ubuntu-24.04\home\other"));
        Assert.False(comparer.AreEquivalent(@"Y:\home\operator", @"\\wsl.localhost\Ubuntu-24.04\home\operator"));
    }

    [Fact]
    public async Task ExistingSessionIdAcceptsMappedDriveAliasAndPreservesSelectedWorkspaceHeader()
    {
        var storageRoot = CreateTemporaryDirectory();
        try
        {
            using var server = new MultiSessionOpenCodeServer();
            var comparer = CreateMappedDriveWorkspaceIdentityComparer();
            var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient, comparer);
            const string selectedWorkspace = @"z:\home\operator";
            const string sidecarWorkspace = @"\\wsl.localhost\Ubuntu-24.04\home\operator";
            server.SetSessionInfo("ses-alias", sidecarWorkspace);
            server.SetMessages("ses-alias", [server.CreateAssistantMessage("ses-alias", "msg-alias-autosave", "ALIAS AUTOSAVE")]);
            await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = selectedWorkspace,
                ExistingSessionId = "ses-alias",
                CreateSessionOnStart = false,
            }, storageRoot, CreateEnabledPersistenceOptions(1), comparer);

            await session.InitializeAsync();

            Assert.Equal("ses-alias", session.SessionId);
            Assert.Equal(0, server.CreateSessionRequestCount);
            Assert.Contains(selectedWorkspace, server.WorkspaceHeaders);
            Assert.DoesNotContain(@"Z:\home\operator", server.WorkspaceHeaders);

            var selectedAutosaveDirectory = GetSessionAutosaveDirectoryForNormalizedWorkspace(
                storageRoot,
                comparer.NormalizePath(selectedWorkspace),
                "ses-alias");
            await WaitUntilAsync(
                () => Directory.Exists(selectedAutosaveDirectory)
                      && Directory.GetFiles(selectedAutosaveDirectory, "snapshot-*.json").Length == 1,
                TimeSpan.FromSeconds(3));

            var upperAutosaveDirectory = GetSessionAutosaveDirectoryForNormalizedWorkspace(
                storageRoot,
                comparer.NormalizePath(@"Z:\home\operator"),
                "ses-alias");
            Assert.False(Directory.Exists(upperAutosaveDirectory));
            var autosaveJson = File.ReadAllText(Assert.Single(Directory.GetFiles(selectedAutosaveDirectory, "snapshot-*.json")));
            Assert.DoesNotContain("ALIAS AUTOSAVE", autosaveJson, StringComparison.Ordinal);
            Assert.Contains("\"schemaVersion\": 2", autosaveJson, StringComparison.Ordinal);
            Assert.Contains("z:\\\\home\\\\operator", autosaveJson, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(storageRoot, recursive: true);
        }
    }

    [Fact]
    public async Task CatalogRoutesAcceptMappedDriveAliasAndRejectTrueForeignWorkspace()
    {
        using var server = new MultiSessionOpenCodeServer();
        var comparer = CreateMappedDriveWorkspaceIdentityComparer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient, comparer);
        const string selectedWorkspace = @"Z:\home\operator";
        const string sidecarWorkspace = @"\\wsl.localhost\Ubuntu-24.04\home\operator";
        const string foreignWorkspace = @"\\wsl.localhost\Ubuntu-24.04\home\other";
        server.SetSessionCatalogPayload(new object[]
        {
            new { id = "ses-alias", title = "Alias", directory = sidecarWorkspace },
            new { id = "ses-foreign", title = "Foreign", directory = foreignWorkspace },
        });
        server.SetSessionInfo("ses-alias", sidecarWorkspace);
        server.SetSessionInfo("ses-foreign", foreignWorkspace);
        server.SetChildSessions("ses-alias", new object[]
        {
            new { id = "ses-child-alias", parentID = "ses-alias", directory = sidecarWorkspace },
            new { id = "ses-child-foreign", parentID = "ses-alias", directory = foreignWorkspace },
        });
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = selectedWorkspace,
            CreateSessionOnStart = false,
        }, workspaceIdentityComparer: comparer);

        await session.InitializeAsync();

        var catalog = await ((IOpenCodeSessionCatalogSession)session).ListSessionsAsync();
        Assert.Contains(catalog, item => item.Reference.SessionId == "ses-alias");
        Assert.DoesNotContain(catalog, item => item.Reference.SessionId == "ses-foreign");

        var alias = await ((IOpenCodeSessionCatalogSession)session).GetSessionAsync("ses-alias");
        var foreign = await ((IOpenCodeSessionCatalogSession)session).GetSessionAsync("ses-foreign");
        Assert.NotNull(alias);
        Assert.Null(foreign);

        var children = await ((IOpenCodeSessionCatalogSession)session).ListChildSessionsAsync("ses-alias");
        Assert.Contains(children, child => child.SessionId == "ses-child-alias");
        Assert.DoesNotContain(children, child => child.SessionId == "ses-child-foreign");
    }

    [Fact]
    public async Task GlobalCatalogInvalidationMatchesMappedDriveAliasByDirectory()
    {
        using var server = new MultiSessionOpenCodeServer();
        var comparer = CreateMappedDriveWorkspaceIdentityComparer();
        server.SetSessionCatalogPayload(Array.Empty<object>());
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient, comparer);
        const string selectedWorkspace = @"Z:\home\operator";
        const string sidecarWorkspace = @"\\wsl.localhost\Ubuntu-24.04\home\operator";
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = selectedWorkspace,
            CreateSessionOnStart = false,
        }, workspaceIdentityComparer: comparer);
        var invalidations = new ConcurrentQueue<OpenCodeSessionCatalogInvalidatedEventArgs>();
        ((IOpenCodeSessionCatalogSession)session).SessionCatalogInvalidated += (_, args) => invalidations.Enqueue(args);

        await session.InitializeAsync();
        _ = await ((IOpenCodeSessionCatalogSession)session).ListSessionsAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.PushGlobalEvent(sidecarWorkspace, "session.created", new { sessionID = "ses-created" });

        await WaitUntilAsync(
            () => invalidations.Any(item => item.Kind == OpenCodeSessionCatalogInvalidationKind.SessionsChanged && item.SessionId == "ses-created"),
            TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task BlockedChangedObserverDoesNotStallManagedGlobalEventProcessing()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-blocked-changed-observer");
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });
        await session.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        await Task.Delay(50);

        var observerEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseObserver = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var siblingObserved = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        session.Changed += (_, args) =>
        {
            if (args.HasChange(OpenCodeSessionChangeKind.Transcript))
            {
                observerEntered.TrySetResult();
                releaseObserver.Task.GetAwaiter().GetResult();
            }
        };
        session.Changed += (_, args) =>
        {
            if (args.HasChange(OpenCodeSessionChangeKind.Transcript))
            {
                siblingObserved.TrySetResult();
            }
        };

        try
        {
            server.SetMessages(session.SessionId, [server.CreateAssistantMessage(session.SessionId, "msg_block_observer_1", "BLOCK OBSERVER FIRST")]);
            server.PushGlobalEvent(workspace, "message.updated", new { sessionID = session.SessionId });
            await observerEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            await siblingObserved.Task.WaitAsync(TimeSpan.FromSeconds(3));

            server.SetMessages(session.SessionId, [server.CreateAssistantMessage(session.SessionId, "msg_block_observer_2", "BLOCK OBSERVER SECOND")]);
            server.PushGlobalEvent(workspace, "message.updated", new { sessionID = session.SessionId });

            await WaitUntilAsync(() => HasText(session, "BLOCK OBSERVER SECOND"), TimeSpan.FromSeconds(3));
        }
        finally
        {
            releaseObserver.TrySetResult();
        }
    }

    [Fact]
    public async Task BlockedChangedObserverSeesFinalTranscriptBeforeIdleAfterRuntimeReachesReady()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-blocked-final-observer");
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });
        await session.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.PushGlobalEvent(workspace, "session.status", new
        {
            sessionID = session.SessionId,
            status = new { type = "busy" },
        });
        await WaitUntilAsync(() => session.State == OpenCodeSessionState.Running, TimeSpan.FromSeconds(3));

        var observerEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseObserver = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var siblingReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var observerDrained = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var observed = new ConcurrentQueue<OpenCodeSessionChangeKind>();
        var observerCalls = 0;
        session.Changed += (_, args) =>
        {
            observed.Enqueue(args.Kind);
            var call = Interlocked.Increment(ref observerCalls);
            if (call == 1)
            {
                observerEntered.TrySetResult();
                releaseObserver.Task.GetAwaiter().GetResult();
            }
            if (call == 3)
            {
                observerDrained.TrySetResult();
            }
        };
        session.Changed += (_, args) =>
        {
            if (args.HasChange(OpenCodeSessionChangeKind.State)
                && session.State == OpenCodeSessionState.Ready)
            {
                siblingReady.TrySetResult();
            }
        };

        try
        {
            server.PushGlobalEvent(workspace, "message.updated", new
            {
                sessionID = session.SessionId,
                info = new
                {
                    id = "msg-final-observer",
                    sessionID = session.SessionId,
                    role = "assistant",
                    time = new { created = 1_000L },
                },
            });
            await observerEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));

            server.PushGlobalEvent(workspace, "message.part.updated", new
            {
                sessionID = session.SessionId,
                part = new
                {
                    id = "part-final-observer",
                    messageID = "msg-final-observer",
                    sessionID = session.SessionId,
                    type = "text",
                    text = "final",
                },
            });
            await WaitUntilAsync(() => HasText(session, "final"), TimeSpan.FromSeconds(3));
            typeof(OpenCodeRuntimeSession)
                .GetField("_lastStreamingDeltaNotificationUtc", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(session, DateTimeOffset.UtcNow.AddMinutes(1));
            server.PushGlobalEvent(workspace, "message.part.delta", new
            {
                sessionID = session.SessionId,
                messageID = "msg-final-observer",
                partID = "part-final-observer",
                field = "text",
                delta = " answer",
            });
            await WaitUntilAsync(() => HasText(session, "final answer"), TimeSpan.FromSeconds(3));
            Assert.Equal(OpenCodeSessionState.Running, session.State);
            server.PushGlobalEvent(workspace, "session.status", new
            {
                sessionID = session.SessionId,
                status = new { type = "idle" },
            });

            await siblingReady.Task.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal(OpenCodeSessionState.Ready, session.State);
            Assert.Equal(1, Volatile.Read(ref observerCalls));

            releaseObserver.TrySetResult();
            try
            {
                await observerDrained.Task.WaitAsync(TimeSpan.FromSeconds(3));
            }
            catch (TimeoutException)
            {
                Assert.Fail(
                    $"Expected three ordered observer calls but saw {Volatile.Read(ref observerCalls)}: "
                    + string.Join(", ", observed.Select(static kind => kind.ToString())));
            }

            var notifications = observed.ToArray();
            Assert.Equal(3, notifications.Length);
            Assert.True((notifications[1] & OpenCodeSessionChangeKind.Transcript) != 0);
            Assert.True((notifications[2] & OpenCodeSessionChangeKind.State) != 0);
        }
        finally
        {
            releaseObserver.TrySetResult();
        }
    }

    [Fact]
    public async Task BlockedCatalogObserverDoesNotStallManagedSessionDelivery()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-blocked-catalog-observer");
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });
        await session.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        var observerEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseObserver = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var siblingObserved = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ((IOpenCodeSessionCatalogSession)session).SessionCatalogInvalidated += (_, _) =>
        {
            observerEntered.TrySetResult();
            releaseObserver.Task.GetAwaiter().GetResult();
        };
        ((IOpenCodeSessionCatalogSession)session).SessionCatalogInvalidated += (_, _) => siblingObserved.TrySetResult();

        try
        {
            server.PushGlobalEvent(workspace, "session.created", new { sessionID = "ses-catalog-blocked" });
            await observerEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            await siblingObserved.Task.WaitAsync(TimeSpan.FromSeconds(3));

            server.SetMessages(session.SessionId, [server.CreateAssistantMessage(session.SessionId, "msg_catalog_observer", "CATALOG OBSERVER DELIVERY")]);
            server.PushGlobalEvent(workspace, "message.updated", new { sessionID = session.SessionId });

            await WaitUntilAsync(() => HasText(session, "CATALOG OBSERVER DELIVERY"), TimeSpan.FromSeconds(3));
        }
        finally
        {
            releaseObserver.TrySetResult();
        }
    }

    [Fact]
    public async Task ActiveSessionGlobalEventMatchesMappedDriveAliasByDirectory()
    {
        using var server = new MultiSessionOpenCodeServer();
        var comparer = CreateMappedDriveWorkspaceIdentityComparer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient, comparer);
        const string selectedWorkspace = @"Z:\home\operator";
        const string sidecarWorkspace = @"\\wsl.localhost\Ubuntu-24.04\home\operator";
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = selectedWorkspace,
            CreateSessionOnStart = true,
        }, workspaceIdentityComparer: comparer);

        await session.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.SetMessages(session.SessionId, [server.CreateAssistantMessage(session.SessionId, "msg_alias_active", "ALIAS ACTIVE")]);
        server.PushGlobalEvent(sidecarWorkspace, "message.updated", new { sessionID = session.SessionId });

        await WaitUntilAsync(() => HasText(session, "ALIAS ACTIVE"), TimeSpan.FromSeconds(3));
        await WaitUntilAsync(
            () => session.ExportDiagnosticSnapshot().Events.Any(entry =>
                entry.Kind == "global-hub"
                && entry.EventType == "message.updated"
                && entry.Action == "delivered"
                && entry.DirectoryMatched == true),
            TimeSpan.FromSeconds(3));
        Assert.DoesNotContain(session.ExportDiagnosticSnapshot().Events, entry =>
            entry.Kind == "global-hub"
            && entry.EventType == "message.updated"
            && entry.Action == "delivered-session-id-directory-mismatch");
    }

    [Fact]
    public async Task ExistingSessionIdFailsClosedWhenSessionDirectoryConflictsWithWorkspace()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-attach-a");
        var otherWorkspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-attach-b");
        server.SetSessionInfo("ses-foreign", otherWorkspace);
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            ExistingSessionId = "ses-foreign",
            CreateSessionOnStart = false,
        });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => session.InitializeAsync());

        Assert.Contains("different workspace", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(OpenCodeSessionState.Faulted, session.State);
        Assert.Equal(error.Message, session.LastError);
        Assert.Equal(0, server.CreateSessionRequestCount);
        Assert.Equal(1, leaseProvider.ReleaseCount);
        Assert.Equal(0, leaseProvider.ActiveLeaseCount);
        Assert.Empty(session.SessionId);
        Assert.Empty(server.EventRequestPaths);
        Assert.Empty(server.GlobalEventRequestPaths);
    }

    [Fact]
    public async Task GlobalConnectedReconcilesHeartbeatUpdatesLivenessAndUnsupportedSyncFailsClosed()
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

        server.SetMessages(session.SessionId, [server.CreateAssistantMessage(session.SessionId, "msg_connected", "CONNECTED REFRESH")]);
        server.CloseGlobalEventStreams();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count >= 2, TimeSpan.FromSeconds(3));
        await WaitUntilAsync(() => HasText(session, "CONNECTED REFRESH"), TimeSpan.FromSeconds(3));
        await WaitUntilAsync(
            () => session.ExportDiagnosticSnapshot().Events.Any(entry =>
                entry.Kind == "global-hub"
                && entry.EventType == "server.connected"
                && entry.Action == "delivered"),
            TimeSpan.FromSeconds(3));

        server.PushGlobalHeartbeat();
        await WaitUntilAsync(() => leaseProvider.GetGlobalEventHub(workspace)?.LastHeartbeatUtc is not null, TimeSpan.FromSeconds(3));

        server.SetMessages(session.SessionId, [server.CreateAssistantMessage(session.SessionId, "msg_sync", "SYNC SHOULD NOT APPLY")]);
        server.PushGlobalEnvelope(workspace, new
        {
            type = "storage.sync",
            properties = new { sessions = new[] { session.SessionId } },
        });

        await WaitUntilAsync(
            () => session.ExportDiagnosticSnapshot().Events.Any(entry =>
                    entry.Kind == "global-hub"
                    && entry.Action == "envelope-error"
                    && entry.GlobalEventOutcome == "rejected"
                    && entry.GlobalEventTerminalClassification == "protocol-or-transport-terminal")
                && session.State == OpenCodeSessionState.Faulted,
            TimeSpan.FromSeconds(3));
        Assert.DoesNotContain(session.Messages, message => HasText(message, "SYNC SHOULD NOT APPLY"));
    }

    [Fact]
    public async Task GlobalHubDiagnosticsKeepReceiveMetadataWithoutCrossSessionAttribution()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-diagnostics-filter");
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
        server.PushGlobalEnvelope(workspace, new
        {
            type = "todo.updated",
            properties = new
            {
                sessionID = first.SessionId,
                info = new { id = "msg_lower_session", sessionID = first.SessionId },
            },
        });

        await WaitUntilAsync(
            () => first.ExportDiagnosticSnapshot().Events.Any(entry =>
                entry.Kind == "global-hub"
                && entry.EventType == "todo.updated"
                && entry.SessionIdSource == "properties.sessionID"
                && entry.PropertiesSessionUpperFieldPresent == true
                && entry.PropertiesSessionLowerFieldPresent == false
                && entry.SessionMatched == true
                && entry.ReceiveState == "parsed")
                && first.ExportDiagnosticSnapshot().Events.Any(entry =>
                    entry.Kind == "sse"
                    && entry.EventType == "todo.updated"
                    && entry.Action == "received"),
            TimeSpan.FromSeconds(3));
        Assert.Contains(first.ExportDiagnosticSnapshot().Events, entry =>
            entry.Kind == "sse"
            && entry.EventType == "todo.updated"
            && entry.Action == "received");
        Assert.Contains(second.ExportDiagnosticSnapshot().Events, entry =>
            entry.Kind == "global-hub"
            && entry.EventType == "todo.updated"
            && entry.ReceiveState == "session-mismatch"
            && entry.ActiveSubscriptionMatched == false);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeLifecycle")]
    public async Task SelectedSharedHubPublishesOversizedPartOnlyAfterTerminatorAndRemainsReusable()
    {
        const int repeatedCharacters = TranscriptSizeParityTestContent.FormerLargeBodyLimitBytes + 4096;
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-selected-live-event-parity");
        await using var first = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });
        await using var sibling = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });

        await first.InitializeAsync();
        await sibling.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        const string largeMessageId = "msg-selected-large";
        const string largePartId = "part-selected-large";
        var oversizedTargetApplyCount = 0;
        first.SelectedEventBeforeApplyForTestingAsync = (payload, _) =>
        {
            if (payload.Contains($"\"id\":\"{largePartId}\"", StringComparison.Ordinal)
                && payload.Contains($"\"messageID\":\"{largeMessageId}\"", StringComparison.Ordinal)
                && payload.Contains("\"type\":\"text\"", StringComparison.Ordinal))
            {
                Interlocked.Increment(ref oversizedTargetApplyCount);
            }

            return Task.CompletedTask;
        };
        server.PushGlobalEvent(workspace, "message.updated", new
        {
            sessionID = first.SessionId,
            info = new
            {
                id = largeMessageId,
                sessionID = first.SessionId,
                role = "assistant",
                time = new { created = server.NextMessageCreatedAtMilliseconds() },
            },
        });
        await WaitUntilAsync(
            () => first.Messages.Any(message => message.Id == largeMessageId),
            TimeSpan.FromSeconds(3));

        var oversizedEnvelope = CreateOversizedTextPartEnvelope(
            workspace,
            first.SessionId,
            largeMessageId,
            largePartId,
            repeatedCharacters);
        Assert.True(Encoding.UTF8.GetByteCount(oversizedEnvelope) > TranscriptSizeParityTestContent.FormerLargeBodyLimitBytes);
        var terminatorGate = server.BeginGlobalRawWithoutEventTerminator(oversizedEnvelope);
        oversizedEnvelope = string.Empty;

        await terminatorGate.WaitingForTerminator.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(OpenCodeSessionState.Ready, first.State);
        Assert.Empty(Assert.Single(first.Messages, message => message.Id == largeMessageId).Parts);
        Assert.Equal(0, Volatile.Read(ref oversizedTargetApplyCount));

        terminatorGate.Release();

        await WaitUntilAsync(
            () => first.Messages
                .Where(message => message.Id == largeMessageId)
                .SelectMany(static message => message.Parts)
                .OfType<OpenCodeTextMessagePart>()
                .Any(part => part.Text.Length == TranscriptSizeParityTestContent.PayloadSentinel.Length + repeatedCharacters),
            TimeSpan.FromSeconds(30));
        var largePart = Assert.Single(
            Assert.Single(first.Messages, message => message.Id == largeMessageId)
                .Parts.OfType<OpenCodeTextMessagePart>());
        TranscriptSizeParityTestContent.AssertPayload(largePart.Text, repeatedCharacters);

        const string toolMessageId = "msg-selected-deep-tool";
        const string toolPartId = "part-selected-deep-tool";
        const string toolCallId = "call-selected-deep-tool";
        server.PushGlobalEvent(workspace, "message.updated", new
        {
            sessionID = first.SessionId,
            info = new
            {
                id = toolMessageId,
                sessionID = first.SessionId,
                role = "assistant",
                time = new { created = server.NextMessageCreatedAtMilliseconds() },
            },
        });
        var deepInput = CreateNestedObjectJson(80, "input-leaf");
        var deepMetadata = CreateNestedObjectJson(80, "metadata-leaf");
        server.PushGlobalRaw(CreateDeepToolPartEnvelope(
            workspace,
            first.SessionId,
            toolMessageId,
            toolPartId,
            toolCallId,
            deepInput,
            deepMetadata));

        await WaitUntilAsync(
            () => first.Messages
                .Where(message => message.Id == toolMessageId)
                .SelectMany(static message => message.Parts)
                .OfType<OpenCodeToolMessagePart>()
                .Any(part => part.CallId == toolCallId),
            TimeSpan.FromSeconds(5));
        var toolPart = Assert.Single(first.Messages
            .Where(message => message.Id == toolMessageId)
            .SelectMany(static message => message.Parts)
            .OfType<OpenCodeToolMessagePart>(), part => part.CallId == toolCallId);
        AssertJsonValueEquivalent(deepInput, toolPart.Input);
        Assert.True(toolPart.Details.TryGetValue("metadata", out var actualMetadata));
        AssertJsonValueEquivalent(deepMetadata, actualMetadata);

        const string siblingText = "SIBLING AFTER OVERSIZED EVENT";
        server.SetMessages(sibling.SessionId, [server.CreateAssistantMessage(sibling.SessionId, "msg-sibling-after-large", siblingText)]);
        server.PushGlobalEvent(workspace, "message.updated", new { sessionID = sibling.SessionId });
        await WaitUntilAsync(() => HasText(sibling, siblingText), TimeSpan.FromSeconds(5));

        await using var later = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });
        await later.InitializeAsync();
        const string laterText = "LATER SUBSCRIBER AFTER OVERSIZED EVENT";
        server.SetMessages(later.SessionId, [server.CreateAssistantMessage(later.SessionId, "msg-later-after-large", laterText)]);
        server.PushGlobalEvent(workspace, "message.updated", new { sessionID = later.SessionId });
        await WaitUntilAsync(() => HasText(later, laterText), TimeSpan.FromSeconds(5));

        Assert.Equal(OpenCodeSessionState.Ready, first.State);
        Assert.Equal(OpenCodeSessionState.Ready, sibling.State);
        Assert.Equal(OpenCodeSessionState.Ready, later.State);
        Assert.Equal(["/global/event"], server.GlobalEventRequestPaths);
        Assert.Empty(server.EventRequestPaths);

        var largeFacts = first.ExportGlobalHubDiagnosticHistory()
            .Where(fact => fact.EventType == "message.part.updated")
            .ToArray();
        Assert.Contains(largeFacts, fact =>
            fact.AcquisitionMode == nameof(OpenCodeRuntimeAcquisitionKind.BuiltInCurrentRid)
            && fact.LogicalByteCount > TranscriptSizeParityTestContent.FormerLargeBodyLimitBytes
            && fact.PhysicalLineByteCount > TranscriptSizeParityTestContent.FormerLargeBodyLimitBytes
            && fact.Outcome is "accepted" or "delivered"
            && fact.TerminalClassification is null);
        Assert.Single(
            Assert.Single(first.Messages, message => message.Id == largeMessageId)
                .Parts.OfType<OpenCodeTextMessagePart>());
        Assert.Equal(1, Volatile.Read(ref oversizedTargetApplyCount));
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeLifecycle")]
    public async Task SelectedSharedHubMalformedUtf8FailsClosedWithoutPublicationOrFallback()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-selected-live-invalid-utf8");
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });

        await session.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        const string messageId = "msg-selected-invalid-utf8";
        server.PushGlobalEvent(workspace, "message.updated", new
        {
            sessionID = session.SessionId,
            info = new
            {
                id = messageId,
                sessionID = session.SessionId,
                role = "assistant",
                time = new { created = server.NextMessageCreatedAtMilliseconds() },
            },
        });
        await WaitUntilAsync(
            () => session.Messages.Any(message => message.Id == messageId),
            TimeSpan.FromSeconds(3));
        Assert.Equal(OpenCodeSessionState.Ready, session.State);
        Assert.Empty(Assert.Single(session.Messages, message => message.Id == messageId).Parts);

        server.PushGlobalRawBytes(CreateMalformedUtf8TextPartEnvelope(
            workspace,
            session.SessionId,
            messageId,
            "part-selected-invalid-utf8"));

        await WaitUntilAsync(() => session.State == OpenCodeSessionState.Faulted, TimeSpan.FromSeconds(3));
        Assert.Equal(OpenCodeSessionState.Faulted, session.State);
        Assert.Contains("Unable to translate bytes", session.LastError, StringComparison.Ordinal);
        Assert.Empty(Assert.Single(session.Messages, message => message.Id == messageId).Parts);
        Assert.Empty(server.EventRequestPaths);

        await using var later = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });
        await Assert.ThrowsAnyAsync<Exception>(() => later.InitializeAsync());
        Assert.Equal(OpenCodeSessionState.Faulted, later.State);
        Assert.Equal(["/global/event"], server.GlobalEventRequestPaths);
        Assert.Empty(server.EventRequestPaths);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeLifecycle")]
    public async Task SelectedSharedHubMalformedJsonFailsClosedWithoutPublicationReconnectOrFallback()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-selected-live-invalid-json");
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });

        await session.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        const string messageId = "msg-selected-invalid-json";
        const string partId = "part-selected-invalid-json";
        server.PushGlobalEvent(workspace, "message.updated", new
        {
            sessionID = session.SessionId,
            info = new
            {
                id = messageId,
                sessionID = session.SessionId,
                role = "assistant",
                time = new { created = server.NextMessageCreatedAtMilliseconds() },
            },
        });
        await WaitUntilAsync(
            () => session.Messages.Any(message => message.Id == messageId),
            TimeSpan.FromSeconds(3));
        Assert.Equal(OpenCodeSessionState.Ready, session.State);
        Assert.Empty(Assert.Single(session.Messages, message => message.Id == messageId).Parts);

        server.PushGlobalRawBytes(CreateMalformedJsonTextPartEnvelope(
            workspace,
            session.SessionId,
            messageId,
            partId));

        await WaitUntilAsync(() => session.State == OpenCodeSessionState.Faulted, TimeSpan.FromSeconds(3));
        Assert.Equal(OpenCodeSessionState.Faulted, session.State);
        Assert.Empty(Assert.Single(session.Messages, message => message.Id == messageId).Parts);
        Assert.Empty(server.EventRequestPaths);

        await using var later = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });
        await Assert.ThrowsAnyAsync<Exception>(() => later.InitializeAsync());
        Assert.Equal(OpenCodeSessionState.Faulted, later.State);
        Assert.Equal(["/global/event"], server.GlobalEventRequestPaths);
        Assert.Empty(server.EventRequestPaths);
    }

    private static string CreateOversizedTextPartEnvelope(
        string workspace,
        string sessionId,
        string messageId,
        string partId,
        int repeatedCharacters)
    {
        return "{\"directory\":" + JsonSerializer.Serialize(workspace)
            + ",\"payload\":{\"type\":\"message.part.updated\",\"properties\":{\"sessionID\":" + JsonSerializer.Serialize(sessionId)
            + ",\"part\":{\"id\":" + JsonSerializer.Serialize(partId)
            + ",\"messageID\":" + JsonSerializer.Serialize(messageId)
            + ",\"sessionID\":" + JsonSerializer.Serialize(sessionId)
            + ",\"type\":\"text\",\"text\":\"" + TranscriptSizeParityTestContent.PayloadSentinel
            + new string('A', repeatedCharacters) + "\"}}}}";
    }

    private static byte[] CreateMalformedUtf8TextPartEnvelope(
        string workspace,
        string sessionId,
        string messageId,
        string partId)
    {
        var before = Encoding.UTF8.GetBytes(
            "{\"directory\":" + JsonSerializer.Serialize(workspace)
            + ",\"payload\":{\"type\":\"message.part.updated\",\"properties\":{\"sessionID\":" + JsonSerializer.Serialize(sessionId)
            + ",\"part\":{\"id\":" + JsonSerializer.Serialize(partId)
            + ",\"messageID\":" + JsonSerializer.Serialize(messageId)
            + ",\"sessionID\":" + JsonSerializer.Serialize(sessionId)
            + ",\"type\":\"text\",\"text\":\"");
        var after = Encoding.UTF8.GetBytes("\"}}}}");
        var bytes = new byte[before.Length + 1 + after.Length];
        before.CopyTo(bytes, 0);
        bytes[before.Length] = 0xff;
        after.CopyTo(bytes, before.Length + 1);
        return bytes;
    }

    private static byte[] CreateMalformedJsonTextPartEnvelope(
        string workspace,
        string sessionId,
        string messageId,
        string partId)
    {
        return Encoding.UTF8.GetBytes(
            "{\"directory\":" + JsonSerializer.Serialize(workspace)
            + ",\"payload\":{\"type\":\"message.part.updated\",\"properties\":{\"sessionID\":" + JsonSerializer.Serialize(sessionId)
            + ",\"part\":{\"id\":" + JsonSerializer.Serialize(partId)
            + ",\"messageID\":" + JsonSerializer.Serialize(messageId)
            + ",\"sessionID\":" + JsonSerializer.Serialize(sessionId)
            + ",\"type\":\"text\",\"text\":]}}}}");
    }

    private static string CreateDeepToolPartEnvelope(
        string workspace,
        string sessionId,
        string messageId,
        string partId,
        string callId,
        string input,
        string metadata)
    {
        return "{\"directory\":" + JsonSerializer.Serialize(workspace)
            + ",\"payload\":{\"type\":\"message.part.updated\",\"properties\":{\"sessionID\":" + JsonSerializer.Serialize(sessionId)
            + ",\"part\":{\"id\":" + JsonSerializer.Serialize(partId)
            + ",\"messageID\":" + JsonSerializer.Serialize(messageId)
            + ",\"sessionID\":" + JsonSerializer.Serialize(sessionId)
            + ",\"type\":\"tool\",\"callID\":" + JsonSerializer.Serialize(callId)
            + ",\"tool\":\"bash\",\"state\":{\"status\":\"completed\",\"title\":\"Deep tool\",\"output\":\"done\",\"input\":" + input
            + ",\"metadata\":" + metadata + "}}}}}";
    }

    private static string CreateNestedObjectJson(int depth, string leaf)
    {
        var result = new StringBuilder(depth * 12 + leaf.Length + 16);
        for (var index = 0; index < depth; index++)
        {
            result.Append("{\"level\":");
        }
        result.Append(JsonSerializer.Serialize(leaf));
        return result.Append('}', depth).ToString();
    }

    private static void AssertJsonValueEquivalent(string expected, string? actual)
    {
        Assert.NotNull(actual);
        var options = new JsonDocumentOptions { MaxDepth = int.MaxValue };
        using var expectedDocument = JsonDocument.Parse(expected, options);
        using var actualDocument = JsonDocument.Parse(actual!, options);
        Assert.True(JsonElement.DeepEquals(expectedDocument.RootElement, actualDocument.RootElement));
    }

    [Theory]
    [InlineData(OpenCodeRuntimeAcquisitionKind.ManagedWsl)]
    [InlineData(OpenCodeRuntimeAcquisitionKind.ExternalEndpoint)]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeLifecycle")]
    public async Task NonSelectedSharedHubModesRetainOversizedPhysicalEventBoundary(
        OpenCodeRuntimeAcquisitionKind acquisitionKind)
    {
        const int repeatedCharacters = TranscriptSizeParityTestContent.FormerLargeBodyLimitBytes + 4096;
        using var server = new MultiSessionOpenCodeServer();
        var workspace = Path.Combine(Path.GetTempPath(), $"opencodeavalonia-retained-live-bound-{acquisitionKind}");
        await using var hub = new OpenCodeGlobalEventHub(
            server.Endpoint,
            server.CreateClient,
            acquisitionKind: acquisitionKind);
        await using var subscription = await hub.SubscribeAsync(
            workspace,
            "ses-retained-bound",
            (_, _) => Task.CompletedTask,
            CancellationToken.None);
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        var oversizedEnvelope = CreateOversizedTextPartEnvelope(
            workspace,
            "ses-retained-bound",
            "msg-retained-bound",
            "part-retained-bound",
            repeatedCharacters);
        server.PushGlobalRaw(oversizedEnvelope);
        oversizedEnvelope = string.Empty;

        var failure = await Assert.ThrowsAnyAsync<Exception>(
            () => subscription.Completion.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Contains("line exceeds the safe byte limit", failure.ToString(), StringComparison.Ordinal);
        await Assert.ThrowsAsync<InvalidOperationException>(() => hub.SubscribeAsync(
            workspace,
            "ses-retained-late",
            (_, _) => Task.CompletedTask,
            CancellationToken.None));
        Assert.Equal(["/global/event"], server.GlobalEventRequestPaths);
    }

    [Fact]
    public async Task GlobalHubDiagnosticProjectionAllowlistsMetadataAndMapsUnknownValuesToOther()
    {
        const string eventTypeCanary = "private.event.CANARY_EVENT_TYPE";
        const string payloadCanary = "CANARY_PRIVATE_EVENT_PAYLOAD";
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-diagnostic-allowlist-private-path");
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });

        await session.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        server.PushGlobalEvent(workspace, eventTypeCanary, new
        {
            sessionID = session.SessionId,
            arbitrary = payloadCanary,
        });

        await WaitUntilAsync(
            () => session.ExportGlobalHubDiagnosticHistory().Any(fact =>
                fact.EventType == "other"
                && fact.AcquisitionMode == nameof(OpenCodeRuntimeAcquisitionKind.BuiltInCurrentRid)
                && fact.Outcome == "rejected"
                && fact.TerminalClassification == "protocol-or-transport-terminal"),
            TimeSpan.FromSeconds(3));
        Assert.Equal(OpenCodeSessionState.Faulted, session.State);
        var facts = session.ExportGlobalHubDiagnosticHistory();
        Assert.InRange(facts.Count, 1, 200);
        var serialized = JsonSerializer.Serialize(facts);
        Assert.DoesNotContain(eventTypeCanary, serialized, StringComparison.Ordinal);
        Assert.DoesNotContain(payloadCanary, serialized, StringComparison.Ordinal);
        Assert.DoesNotContain(workspace, serialized, StringComparison.Ordinal);
        Assert.DoesNotContain(session.SessionId, serialized, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("unsupported-event")]
    [InlineData("missing-directory")]
    public async Task GlobalHubProtocolViolationsTerminateWithoutRetainingPayload(string violation)
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-diagnostics-errors");
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });

        await session.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        var properties = new
        {
            sessionID = session.SessionId,
            privateValue = "must-not-retain",
        };
        if (violation == "unsupported-event")
        {
            server.PushGlobalEvent(workspace, "message.unknown", properties);
        }
        else
        {
            server.PushGlobalEnvelope(null, new
            {
                type = "message.updated",
                properties,
            });
        }

        await WaitUntilAsync(
            () => session.ExportDiagnosticSnapshot().Events.Any(entry =>
                    entry.Kind == "global-hub"
                    && entry.Action == "envelope-error"
                    && entry.GlobalEventOutcome == "rejected"
                    && entry.GlobalEventTerminalClassification == "protocol-or-transport-terminal")
                && session.State == OpenCodeSessionState.Faulted,
            TimeSpan.FromSeconds(3));

        Assert.Equal(OpenCodeSessionState.Faulted, session.State);

        var json = JsonSerializer.Serialize(session.ExportDiagnosticSnapshot(includeRawPayload: true));
        Assert.DoesNotContain("must-not-retain", json, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"sessionID\":\"ses-target\",\"sessionID\":\"ses-other\"")]
    [InlineData("\"sessionID\":\"ses-other\",\"sessionID\":\"ses-target\"")]
    [InlineData("\"sessionID\":\"ses-target\",\"sessionId\":\"ses-other\"")]
    [InlineData("\"sessionId\":\"ses-other\",\"sessionID\":\"ses-target\"")]
    [InlineData("\"sessionID\":42")]
    [InlineData("\"sessionID\":\"   \"")]
    public async Task GlobalHubRejectsAmbiguousOrNonStringOuterSessionAuthority(string sessionProperties)
    {
        using var server = new MultiSessionOpenCodeServer();
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-ambiguous-global-session");
        await using var hub = new OpenCodeGlobalEventHub(server.Endpoint, server.CreateClient);
        var deliveries = 0;
        await using var subscription = await hub.SubscribeAsync(
            workspace,
            "ses-target",
            (_, _) =>
            {
                Interlocked.Increment(ref deliveries);
                return Task.CompletedTask;
            },
            CancellationToken.None);
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        await Task.Delay(50);
        var deliveryCountBeforeAmbiguousEvent = Volatile.Read(ref deliveries);

        server.PushGlobalRaw(
            $"{{\"directory\":{JsonSerializer.Serialize(workspace)},\"payload\":{{\"type\":\"message.part.updated\",\"properties\":{{{sessionProperties},\"part\":{{\"id\":\"part-ambiguous\",\"messageID\":\"message-ambiguous\",\"sessionID\":\"ses-target\",\"type\":\"tool\",\"callID\":\"call-ambiguous\",\"tool\":\"glob\",\"state\":{{\"status\":\"running\",\"title\":\"Must not route\"}}}}}}}}}}");
        await Task.Delay(100);

        Assert.Equal(deliveryCountBeforeAmbiguousEvent, Volatile.Read(ref deliveries));
    }

    [Fact]
    public async Task GlobalHubRejectsOversizedTypedSessionAuthority()
    {
        using var server = new MultiSessionOpenCodeServer();
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-oversized-global-session");
        await using var hub = new OpenCodeGlobalEventHub(server.Endpoint, server.CreateClient);
        var deliveries = 0;
        await using var subscription = await hub.SubscribeAsync(
            workspace,
            "ses-target",
            (_, _) =>
            {
                Interlocked.Increment(ref deliveries);
                return Task.CompletedTask;
            },
            CancellationToken.None);
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        await Task.Delay(50);
        var deliveryCountBeforeEvent = Volatile.Read(ref deliveries);

        server.PushGlobalEvent(
            workspace,
            "message.updated",
            new { sessionID = new string('s', 4_097), info = new { sessionID = new string('s', 4_097) } });
        await Task.Delay(100);

        Assert.Equal(deliveryCountBeforeEvent, Volatile.Read(ref deliveries));
    }

    [Fact]
    public async Task GlobalHubSignalsAcceptedConnectionClosureBeforeReconnectAdmission()
    {
        using var server = new MultiSessionOpenCodeServer();
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-global-disconnect-edge");
        await using var hub = new OpenCodeGlobalEventHub(server.Endpoint, server.CreateClient);
        var closed = new TaskCompletionSource<(long Epoch, int RequestCount)>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var subscription = await hub.SubscribeAsync(
            workspace,
            "ses-target",
            (_, _) => Task.CompletedTask,
            CancellationToken.None,
            epoch => closed.TrySetResult((epoch, server.GlobalEventRequestPaths.Count)));
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.CloseGlobalEventStreams();

        var signal = await closed.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.True(signal.Epoch > 0);
        Assert.Equal(1, signal.RequestCount);
    }

    [Fact]
    public async Task GlobalHubCancelsActiveEpochHandlerBeforeConnectionClosureCallback()
    {
        using var server = new MultiSessionOpenCodeServer();
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-global-disconnect-cancellation");
        await using var hub = new OpenCodeGlobalEventHub(server.Endpoint, server.CreateClient);
        var handlerEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handlerCanceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var closureObservedCancellation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var handlerToken = CancellationToken.None;
        await using var subscription = await hub.SubscribeAsync(
            workspace,
            "ses-target",
            async (delivery, cancellationToken) =>
            {
                if (!string.Equals(delivery.EventType, "message.removed", StringComparison.Ordinal))
                {
                    return;
                }

                handlerEntered.TrySetResult();
                handlerToken = cancellationToken;
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    handlerCanceled.TrySetResult();
                    throw;
                }
            },
            CancellationToken.None,
            _ => closureObservedCancellation.TrySetResult(handlerToken.IsCancellationRequested));
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.PushGlobalEvent(workspace, "message.removed", new
        {
            sessionID = "ses-target",
            messageID = "msg-blocked-epoch",
        });
        await handlerEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
        server.CloseGlobalEventStreams();

        Assert.True(await closureObservedCancellation.Task.WaitAsync(TimeSpan.FromSeconds(3)));
        await handlerCanceled.Task.WaitAsync(TimeSpan.FromSeconds(3));
    }

    [Theory]
    [InlineData("message.updated", "{\"sessionID\":\"ses-target\",\"info\":{\"sessionID\":42}}")]
    [InlineData("session.updated", "{\"sessionID\":\"ses-target\",\"info\":{\"id\":\"ses-target\",\"parentID\":42}}")]
    [InlineData("session.updated", "{\"sessionID\":\"ses-target\",\"info\":{\"id\":\"ses-target\",\"directory\":42}}")]
    [InlineData("message.part.updated", "{\"sessionID\":\"ses-target\",\"part\":{\"id\":\"   \",\"messageID\":\"message-invalid\",\"sessionID\":\"ses-target\",\"type\":\"tool\",\"callID\":\"call-invalid\",\"state\":{\"status\":\"running\"}}}")]
    public async Task GlobalHubRejectsMalformedPresentNestedRoutingIdentity(string eventType, string propertiesJson)
    {
        using var server = new MultiSessionOpenCodeServer();
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-malformed-nested-identity");
        await using var hub = new OpenCodeGlobalEventHub(server.Endpoint, server.CreateClient);
        var deliveries = 0;
        await using var subscription = await hub.SubscribeAsync(
            workspace,
            "ses-target",
            (_, _) =>
            {
                Interlocked.Increment(ref deliveries);
                return Task.CompletedTask;
            },
            CancellationToken.None);
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        await Task.Delay(50);
        var deliveryCountBeforeEvent = Volatile.Read(ref deliveries);

        server.PushGlobalRaw(
            $"{{\"directory\":{JsonSerializer.Serialize(workspace)},\"payload\":{{\"type\":{JsonSerializer.Serialize(eventType)},\"properties\":{propertiesJson}}}}}");
        await Task.Delay(100);

        Assert.Equal(deliveryCountBeforeEvent, Volatile.Read(ref deliveries));
    }

    [Fact]
    public async Task GlobalHubAcceptsProducerValidApprovalPatternCollections()
    {
        using var server = new MultiSessionOpenCodeServer();
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-approval-patterns");
        await using var hub = new OpenCodeGlobalEventHub(server.Endpoint, server.CreateClient);
        var delivered = new TaskCompletionSource<OpenCodeGlobalEventDelivery>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var subscription = await hub.SubscribeAsync(
            workspace,
            "ses-patterns",
            (delivery, _) =>
            {
                if (string.Equals(delivery.EventType, "permission.asked", StringComparison.Ordinal))
                {
                    delivered.TrySetResult(delivery);
                }

                return Task.CompletedTask;
            },
            CancellationToken.None);
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.PushGlobalEnvelope(workspace, new
        {
            type = "permission.asked",
            properties = new
            {
                sessionID = "ses-patterns",
                request = new
                {
                    id = "permission-patterns",
                    sessionID = "ses-patterns",
                    permission = "edit",
                    patterns = Enumerable.Range(0, 33).Select(static index => $"file-{index}.txt").ToArray(),
                },
            },
        });

        var delivery = await delivered.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal("permission.asked", delivery.EventType);
    }

    [Fact]
    public async Task GlobalHubDiagnosticsRecordNoSubscriberDropsWithoutPayloadValues()
    {
        using var server = new MultiSessionOpenCodeServer();
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-no-subscriber");
        await using var hub = new OpenCodeGlobalEventHub(server.Endpoint, server.CreateClient);
        var diagnostics = new ConcurrentQueue<OpenCodeGlobalEventHubDiagnosticEvent>();
        hub.DiagnosticRecorded += diagnostics.Enqueue;
        await using var subscription = await hub.SubscribeAsync(
            workspace,
            "ses-subscribed",
            (_, _) => Task.CompletedTask,
            CancellationToken.None);
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.PushGlobalEvent(workspace, "message.removed", new { sessionID = "ses-without-subscriber" });

        await WaitUntilAsync(
            () => diagnostics.Any(entry => entry.Phase == "dispatch" && entry.Action == "drop-no-subscriber" && entry.ReceiveState == "no-subscriber"),
            TimeSpan.FromSeconds(3));
        Assert.DoesNotContain(diagnostics, entry => string.Equals(entry.DeliverySessionId, "ses-subscribed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task GlobalHubBlockedSubscriberRetains512InOrderWithoutDelayingSibling()
    {
        using var server = new MultiSessionOpenCodeServer();
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-blocked-subscriber");
        await using var hub = new OpenCodeGlobalEventHub(server.Endpoint, server.CreateClient);
        var blockedEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseBlocked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var blockedDeliveries = new ConcurrentQueue<int>();
        var fastDeliveries = 0;
        await using var blocked = await hub.SubscribeAsync(
            workspace,
            "ses-shared",
            async (delivery, cancellationToken) =>
            {
                if (!string.Equals(delivery.EventType, "message.removed", StringComparison.Ordinal))
                {
                    return;
                }

                blockedEntered.TrySetResult();
                await releaseBlocked.Task.WaitAsync(cancellationToken);
                using var document = JsonDocument.Parse(delivery.PayloadJson);
                if (document.RootElement.GetProperty("properties").TryGetProperty("index", out var index)
                    && index.GetInt32() >= 0)
                {
                    blockedDeliveries.Enqueue(index.GetInt32());
                }
            },
            CancellationToken.None);
        await using var fast = await hub.SubscribeAsync(
            workspace,
            "ses-shared",
            (delivery, _) =>
            {
                if (string.Equals(delivery.EventType, "message.removed", StringComparison.Ordinal))
                {
                    Interlocked.Increment(ref fastDeliveries);
                }

                return Task.CompletedTask;
            },
            CancellationToken.None);
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.PushGlobalEvent(workspace, "message.removed", new { sessionID = "ses-shared", messageID = "msg--1", index = -1 });
        await blockedEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
        await WaitUntilAsync(() => Volatile.Read(ref fastDeliveries) == 1, TimeSpan.FromSeconds(3));
        for (var index = 0; index < 512; index++)
        {
            server.PushGlobalEvent(workspace, "message.removed", new { sessionID = "ses-shared", messageID = $"msg-{index}", index });
        }

        await WaitUntilAsync(() => Volatile.Read(ref fastDeliveries) >= 513, TimeSpan.FromSeconds(5));
        var queueSnapshot = hub.GetQueueSnapshot();
        Assert.True(queueSnapshot.ItemHighWater >= 512);
        Assert.Contains(queueSnapshot.Subscribers, subscriber => subscriber.Processing && subscriber.PendingItems >= 512);
        Assert.False(blocked.Completion.IsCompleted);
        releaseBlocked.TrySetResult();
        await WaitUntilAsync(() => blockedDeliveries.Count == 512, TimeSpan.FromSeconds(5));
        Assert.Equal(Enumerable.Range(0, 512), blockedDeliveries);
        Assert.False(blocked.Completion.IsCompleted);
    }

    [Fact]
    [Trait("Parity", "DesktopSynchronization")]
    public async Task GlobalHubCoalescesQueuedAdjacentPartUpdatesBeforeReducerApplication()
    {
        using var server = new MultiSessionOpenCodeServer();
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-part-coalescing");
        await using var hub = new OpenCodeGlobalEventHub(server.Endpoint, server.CreateClient);
        var blockerEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseBlocker = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var appliedParts = new ConcurrentQueue<string>();
        await using var subscription = await hub.SubscribeAsync(
            workspace,
            "ses-coalesce",
            async (delivery, cancellationToken) =>
            {
                if (string.Equals(delivery.EventType, "message.updated", StringComparison.Ordinal))
                {
                    blockerEntered.TrySetResult();
                    await releaseBlocker.Task.WaitAsync(cancellationToken);
                    return;
                }

                if (string.Equals(delivery.EventType, "message.part.updated", StringComparison.Ordinal))
                {
                    using var document = JsonDocument.Parse(delivery.PayloadJson);
                    appliedParts.Enqueue(document.RootElement
                        .GetProperty("properties")
                        .GetProperty("part")
                        .GetProperty("text")
                        .GetString()!);
                }
            },
            CancellationToken.None);
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.PushGlobalEvent(workspace, "message.updated", new
        {
            sessionID = "ses-coalesce",
            info = new { id = "msg-blocker", sessionID = "ses-coalesce" },
        });
        await blockerEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
        server.PushGlobalEvent(workspace, "message.part.updated", new
        {
            sessionID = "ses-coalesce",
            part = new { id = "part-1", messageID = "msg-1", sessionID = "ses-coalesce", type = "text", text = "first" },
        });
        server.PushGlobalEvent(workspace, "message.part.updated", new
        {
            sessionID = "ses-coalesce",
            part = new { id = "part-1", messageID = "msg-1", sessionID = "ses-coalesce", type = "text", text = "second" },
        });

        await WaitUntilAsync(
            () => hub.GetQueueSnapshot().Subscribers.Any(item => item.SessionId == "ses-coalesce" && item.PendingItems >= 2),
            TimeSpan.FromSeconds(3));
        var watermark = subscription.CaptureEnqueuedWatermark();
        releaseBlocker.TrySetResult();
        await subscription.WaitForAppliedWatermarkAsync(watermark, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(3));

        Assert.Equal("second", Assert.Single(appliedParts));
    }

    [Fact]
    [Trait("Parity", "DesktopSynchronization")]
    public async Task GlobalHubDoesNotCoalesceAdjacentParentAndChildPartUpdates()
    {
        using var server = new MultiSessionOpenCodeServer();
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-cross-session-part-coalescing");
        await using var hub = new OpenCodeGlobalEventHub(server.Endpoint, server.CreateClient);
        var routeEstablished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var blockerEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseBlocker = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var appliedParts = new ConcurrentQueue<(string SessionId, string Text)>();
        await using var subscription = await hub.SubscribeAsync(
            workspace,
            "ses-parent",
            async (delivery, cancellationToken) =>
            {
                if (string.Equals(delivery.EventType, "session.updated", StringComparison.Ordinal))
                {
                    routeEstablished.TrySetResult();
                    return;
                }

                if (string.Equals(delivery.EventType, "message.updated", StringComparison.Ordinal))
                {
                    blockerEntered.TrySetResult();
                    await releaseBlocker.Task.WaitAsync(cancellationToken);
                    return;
                }

                if (string.Equals(delivery.EventType, "message.part.updated", StringComparison.Ordinal))
                {
                    using var document = JsonDocument.Parse(delivery.PayloadJson);
                    var properties = document.RootElement.GetProperty("properties");
                    appliedParts.Enqueue((
                        properties.GetProperty("sessionID").GetString()!,
                        properties.GetProperty("part").GetProperty("text").GetString()!));
                }
            },
            CancellationToken.None);
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        server.PushGlobalEvent(workspace, "session.updated", new
        {
            sessionID = "ses-child",
            info = new { id = "ses-child", parentID = "ses-parent", directory = workspace },
        });
        await routeEstablished.Task.WaitAsync(TimeSpan.FromSeconds(3));

        server.PushGlobalEvent(workspace, "message.updated", new
        {
            sessionID = "ses-parent",
            info = new { id = "msg-blocker", sessionID = "ses-parent" },
        });
        await blockerEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
        server.PushGlobalEvent(workspace, "message.part.updated", new
        {
            sessionID = "ses-child",
            part = new
            {
                id = "part-1",
                messageID = "msg-1",
                sessionID = "ses-child",
                type = "tool",
                callID = "call-1",
                tool = "glob",
                text = "child",
                state = new { status = "running" },
            },
        });
        server.PushGlobalEvent(workspace, "message.part.updated", new
        {
            sessionID = "ses-parent",
            part = new
            {
                id = "part-1",
                messageID = "msg-1",
                sessionID = "ses-parent",
                type = "tool",
                callID = "call-1",
                tool = "glob",
                text = "parent",
                state = new { status = "running" },
            },
        });

        await WaitUntilAsync(
            () => hub.GetQueueSnapshot().Subscribers.Any(item => item.SessionId == "ses-parent" && item.PendingItems >= 2),
            TimeSpan.FromSeconds(3));
        var watermark = subscription.CaptureEnqueuedWatermark();
        releaseBlocker.TrySetResult();
        await subscription.WaitForAppliedWatermarkAsync(watermark, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(3));

        Assert.Equal(
            [("ses-child", "child"), ("ses-parent", "parent")],
            appliedParts.ToArray());
    }

    [Fact]
    public async Task GlobalHubCatalogSaturationCoalescesWorkspaceInvalidations()
    {
        using var server = new MultiSessionOpenCodeServer();
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-catalog-saturation");
        await using var hub = new OpenCodeGlobalEventHub(server.Endpoint, server.CreateClient);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var observed = new ConcurrentQueue<OpenCodeGlobalEventCatalogSignal>();
        await using var subscription = await hub.SubscribeCatalogAsync(
            workspace,
            (signal, cancellationToken) =>
            {
                if (string.Equals(signal.EventType, "server.connected", StringComparison.Ordinal))
                {
                    return Task.CompletedTask;
                }

                observed.Enqueue(signal);
                entered.TrySetResult();
                return release.Task.WaitAsync(cancellationToken);
            },
            CancellationToken.None);
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        try
        {
            server.PushGlobalEvent(workspace, "session.created", new { sessionID = "ses-catalog-0" });
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            for (var index = 1; index <= 32; index++)
            {
                server.PushGlobalEvent(workspace, "session.updated", new { sessionID = $"ses-catalog-{index}" });
            }

            await Task.Delay(100);
            release.TrySetResult();
            await WaitUntilAsync(() => observed.Count == 5, TimeSpan.FromSeconds(3));

            Assert.Equal(5, observed.Count);
            Assert.Contains(observed, signal => signal.EventType == "session.updated" && signal.SessionId is null);
        }
        finally
        {
            release.TrySetResult();
        }
    }

    [Fact]
    public async Task GlobalHubCountsDroppedDiagnosticsFromBlockedObserver()
    {
        using var server = new MultiSessionOpenCodeServer();
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-diagnostic-overflow");
        await using var hub = new OpenCodeGlobalEventHub(server.Endpoint, server.CreateClient);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        hub.DiagnosticRecorded += _ =>
        {
            entered.TrySetResult();
            release.Task.GetAwaiter().GetResult();
        };
        await using var subscription = await hub.SubscribeAsync(
            workspace,
            "ses-diagnostic-overflow",
            (_, _) => Task.CompletedTask,
            CancellationToken.None);
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        try
        {
            server.PushGlobalHeartbeat();
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            for (var index = 0; index < 400; index++)
            {
                server.PushGlobalHeartbeat();
            }

            await WaitUntilAsync(() => hub.GetQueueSnapshot().DiagnosticDropCount > 0, TimeSpan.FromSeconds(5));
            Assert.True(hub.GetQueueSnapshot().DiagnosticDropCount > 0);
        }
        finally
        {
            release.TrySetResult();
        }
    }

    [Fact]
    public async Task GlobalHubHandlerFailureDrainsAcceptedPrefixWithoutProjection()
    {
        using var server = new MultiSessionOpenCodeServer();
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-terminal-accounting");
        await using var hub = new OpenCodeGlobalEventHub(server.Endpoint, server.CreateClient);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handlerCalls = 0;
        await using var subscription = await hub.SubscribeAsync(
            workspace,
            "ses-terminal-accounting",
            async (delivery, cancellationToken) =>
            {
                if (!string.Equals(delivery.EventType, "message.removed", StringComparison.Ordinal))
                {
                    return;
                }

                Interlocked.Increment(ref handlerCalls);
                entered.TrySetResult();
                await release.Task.WaitAsync(cancellationToken);
                throw new InvalidOperationException("baseline failed");
            },
            CancellationToken.None);
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.PushGlobalEvent(workspace, "message.removed", new { sessionID = "ses-terminal-accounting", messageID = "msg--1", index = -1 });
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
        for (var index = 0; index < 16; index++)
        {
            server.PushGlobalEvent(workspace, "message.removed", new { sessionID = "ses-terminal-accounting", messageID = $"msg-{index}", index });
        }

        await WaitUntilAsync(
            () => hub.GetQueueSnapshot().Subscribers.Any(item => item.SessionId == "ses-terminal-accounting" && item.PendingItems >= 16),
            TimeSpan.FromSeconds(3));
        var unappliedWatermark = subscription.CaptureEnqueuedWatermark();
        var waiterStartedBeforeTermination = subscription.WaitForAppliedWatermarkAsync(unappliedWatermark, CancellationToken.None);
        release.TrySetResult();

        await Assert.ThrowsAnyAsync<Exception>(() => subscription.Completion.WaitAsync(TimeSpan.FromSeconds(3)));
        await Assert.ThrowsAnyAsync<Exception>(() => waiterStartedBeforeTermination.WaitAsync(TimeSpan.FromSeconds(3)));
        await Assert.ThrowsAnyAsync<Exception>(() => subscription.WaitForAppliedWatermarkAsync(unappliedWatermark, CancellationToken.None));
        await WaitUntilAsync(
            () => hub.GetQueueSnapshot().Subscribers.Any(item =>
                item.SessionId == "ses-terminal-accounting"
                && item.TerminalReason is not null
                && item.UnreadAtTerminal >= 16),
            TimeSpan.FromSeconds(3));
        var terminal = Assert.Single(hub.GetQueueSnapshot().Subscribers, item => item.SessionId == "ses-terminal-accounting");
        Assert.Equal(0, terminal.PendingItems);
        Assert.Equal(0, terminal.PendingLogicalBytes);
        Assert.True(terminal.UnreadAtTerminal >= 16);
        Assert.Equal(1, Volatile.Read(ref handlerCalls));
    }

    [Fact]
    public async Task GlobalHubUnsubscribeCancelsAcceptedPrefixAndClosesAdmission()
    {
        using var server = new MultiSessionOpenCodeServer();
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-unsubscribe-drain");
        await using var hub = new OpenCodeGlobalEventHub(server.Endpoint, server.CreateClient);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var deliveries = new ConcurrentQueue<int>();
        var subscription = await hub.SubscribeAsync(
            workspace,
            "ses-unsubscribe-drain",
            async (delivery, cancellationToken) =>
            {
                if (!string.Equals(delivery.EventType, "message.removed", StringComparison.Ordinal))
                {
                    return;
                }

                using var document = JsonDocument.Parse(delivery.PayloadJson);
                var index = document.RootElement.GetProperty("properties").GetProperty("index").GetInt32();
                if (index == -1)
                {
                    entered.TrySetResult();
                    await release.Task.WaitAsync(cancellationToken);
                }

                deliveries.Enqueue(index);
            },
            CancellationToken.None);
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.PushGlobalEvent(workspace, "message.removed", new { sessionID = "ses-unsubscribe-drain", messageID = "msg--1", index = -1 });
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
        for (var index = 0; index < 16; index++)
        {
            server.PushGlobalEvent(workspace, "message.removed", new { sessionID = "ses-unsubscribe-drain", messageID = $"msg-{index}", index });
        }

        await WaitUntilAsync(
            () => hub.GetQueueSnapshot().Subscribers.Any(item => item.SessionId == "ses-unsubscribe-drain" && item.PendingItems >= 16),
            TimeSpan.FromSeconds(3));
        var disposal = subscription.DisposeAsync().AsTask();
        await Task.Delay(50);
        Assert.True(disposal.IsCompleted);

        server.PushGlobalEvent(workspace, "message.removed", new { sessionID = "ses-unsubscribe-drain", messageID = "msg-99", index = 99 });
        release.TrySetResult();
        await disposal.WaitAsync(TimeSpan.FromSeconds(3));

        Assert.Empty(deliveries);
        Assert.DoesNotContain(99, deliveries);
    }

    [Fact]
    public async Task GlobalHubConflictingSnapshotsFailClosedAndStaleSnapshotCannotOverrideLifecycle()
    {
        using var server = new MultiSessionOpenCodeServer();
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-route-conflict");
        await using var hub = new OpenCodeGlobalEventHub(server.Endpoint, server.CreateClient);
        var firstParentDeliveries = new ConcurrentQueue<string>();
        var secondParentDeliveries = new ConcurrentQueue<string>();
        await using var firstParent = await hub.SubscribeAsync(
            workspace,
            "ses-parent-first",
            (delivery, _) =>
            {
                if (delivery.EventType is not null)
                {
                    firstParentDeliveries.Enqueue(delivery.EventType);
                }

                return Task.CompletedTask;
            },
            CancellationToken.None);
        await using var secondParent = await hub.SubscribeAsync(
            workspace,
            "ses-parent-second",
            (delivery, _) =>
            {
                if (delivery.EventType is not null)
                {
                    secondParentDeliveries.Enqueue(delivery.EventType);
                }

                return Task.CompletedTask;
            },
            CancellationToken.None);
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        await Task.Delay(50);
        firstParentDeliveries.Clear();
        secondParentDeliveries.Clear();

        var staleObservation = hub.CaptureRouteObservation();
        hub.ReplaceChildRoutes(workspace, "ses-parent-first", ["ses-child"], staleObservation);
        hub.ReplaceChildRoutes(workspace, "ses-parent-second", ["ses-child"], staleObservation);
        PushTool("conflicted");
        await Task.Delay(100);
        Assert.Empty(firstParentDeliveries);
        Assert.Empty(secondParentDeliveries);

        server.PushGlobalEvent(workspace, "session.updated", new
        {
            sessionID = "ses-child",
            info = new { id = "ses-child", parentID = "ses-parent-first", directory = workspace },
        });
        await WaitUntilAsync(() => firstParentDeliveries.Contains("session.updated"), TimeSpan.FromSeconds(3));
        Assert.Empty(secondParentDeliveries);
        firstParentDeliveries.Clear();

        hub.ReplaceChildRoutes(workspace, "ses-parent-second", ["ses-child"], staleObservation);
        PushTool("lifecycle-wins");
        await WaitUntilAsync(() => firstParentDeliveries.Contains("message.part.updated"), TimeSpan.FromSeconds(3));
        Assert.Empty(secondParentDeliveries);

        void PushTool(string suffix)
        {
            server.PushGlobalEvent(workspace, "message.part.updated", new
            {
                sessionID = "ses-child",
                part = new
                {
                    id = $"part-{suffix}",
                    messageID = $"message-{suffix}",
                    sessionID = "ses-child",
                    type = "tool",
                    callID = $"call-{suffix}",
                    tool = "glob",
                    state = new { status = "running" },
                },
            });
        }
    }

    [Fact]
    [Trait("Parity", "DesktopSynchronization")]
    public async Task GlobalHubLifecycleTombstonesRejectStaleSnapshotRouteResurrection()
    {
        using var server = new MultiSessionOpenCodeServer();
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-route-tombstones");
        await using var hub = new OpenCodeGlobalEventHub(server.Endpoint, server.CreateClient);
        var parentDeliveries = new ConcurrentQueue<string>();
        await using var parent = await hub.SubscribeAsync(
            workspace,
            "ses-parent",
            (delivery, _) =>
            {
                if (delivery.EventType is not null)
                {
                    parentDeliveries.Enqueue(delivery.EventType);
                }

                return Task.CompletedTask;
            },
            CancellationToken.None);
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        await Task.Delay(50);
        parentDeliveries.Clear();

        var staleObservation = hub.CaptureRouteObservation();
        hub.ReplaceChildRoutes(workspace, "ses-parent", ["ses-child"], staleObservation);
        server.PushGlobalEvent(workspace, "session.updated", new
        {
            sessionID = "ses-child",
            info = new { id = "ses-child", directory = workspace },
        });
        await WaitUntilAsync(() => parentDeliveries.Contains("session.updated"), TimeSpan.FromSeconds(3));
        parentDeliveries.Clear();

        hub.ReplaceChildRoutes(workspace, "ses-parent", ["ses-child"], staleObservation);
        PushChildTool("after-root-transition");
        await Task.Delay(150);
        Assert.Empty(parentDeliveries);

        server.PushGlobalEvent(workspace, "session.updated", new
        {
            sessionID = "ses-child",
            info = new { id = "ses-child", parentID = "ses-parent", directory = workspace },
        });
        await WaitUntilAsync(() => parentDeliveries.Contains("session.updated"), TimeSpan.FromSeconds(3));
        parentDeliveries.Clear();
        var beforeDelete = hub.CaptureRouteObservation();
        server.PushGlobalEvent(workspace, "session.deleted", new
        {
            sessionID = "ses-child",
            info = new { id = "ses-child", parentID = "ses-parent", directory = workspace },
        });
        await WaitUntilAsync(() => parentDeliveries.Contains("session.deleted"), TimeSpan.FromSeconds(3));
        parentDeliveries.Clear();

        hub.ReplaceChildRoutes(workspace, "ses-parent", ["ses-child"], beforeDelete);
        PushChildTool("after-delete");
        await Task.Delay(150);
        Assert.Empty(parentDeliveries);

        void PushChildTool(string suffix)
        {
            server.PushGlobalEvent(workspace, "message.part.updated", new
            {
                sessionID = "ses-child",
                part = new
                {
                    id = $"part-{suffix}",
                    messageID = $"message-{suffix}",
                    sessionID = "ses-child",
                    type = "tool",
                    callID = $"call-{suffix}",
                    tool = "glob",
                    state = new { status = "running" },
                },
            });
        }
    }

    [Fact]
    public async Task GlobalDisposedLatchesCurrentAndLateProductAndCatalogSubscribers()
    {
        using var server = new MultiSessionOpenCodeServer();
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-global-disposed");
        await using var hub = new OpenCodeGlobalEventHub(server.Endpoint, server.CreateClient);
        await using var product = await hub.SubscribeAsync(workspace, "ses-global-disposed", (_, _) => Task.CompletedTask, CancellationToken.None);
        await using var catalog = await hub.SubscribeCatalogAsync(workspace, (_, _) => Task.CompletedTask, CancellationToken.None);
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.PushGlobalEnvelope(workspace, new { type = "global.disposed", properties = new { } });

        await Assert.ThrowsAnyAsync<Exception>(() => product.Completion.WaitAsync(TimeSpan.FromSeconds(3)));
        await Assert.ThrowsAnyAsync<Exception>(() => catalog.Completion.WaitAsync(TimeSpan.FromSeconds(3)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => hub.SubscribeAsync(workspace, "ses-late", (_, _) => Task.CompletedTask, CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(() => hub.SubscribeCatalogAsync(workspace, (_, _) => Task.CompletedTask, CancellationToken.None));
        Assert.Equal(1, server.GlobalEventRequestPaths.Count);
    }

    [Fact]
    public async Task WorkspaceDisposedFailsOnlyMatchingCurrentAndLateSubscribers()
    {
        using var server = new MultiSessionOpenCodeServer();
        var firstWorkspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-workspace-disposed-first");
        var secondWorkspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-workspace-disposed-second");
        await using var hub = new OpenCodeGlobalEventHub(server.Endpoint, server.CreateClient);
        var secondDeliveries = new ConcurrentQueue<string>();
        await using var first = await hub.SubscribeAsync(firstWorkspace, "ses-first", (_, _) => Task.CompletedTask, CancellationToken.None);
        await using var second = await hub.SubscribeAsync(
            secondWorkspace,
            "ses-second",
            (delivery, _) =>
            {
                if (delivery.EventType is not null)
                {
                    secondDeliveries.Enqueue(delivery.EventType);
                }

                return Task.CompletedTask;
            },
            CancellationToken.None);
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.PushGlobalEnvelope(firstWorkspace, new { type = "server.instance.disposed", properties = new { } });

        await Assert.ThrowsAnyAsync<Exception>(() => first.Completion.WaitAsync(TimeSpan.FromSeconds(3)));
        Assert.False(second.Completion.IsCompleted);
        await Assert.ThrowsAsync<InvalidOperationException>(() => hub.SubscribeAsync(
            firstWorkspace,
            "ses-first-late",
            (_, _) => Task.CompletedTask,
            CancellationToken.None));
        await using var secondLate = await hub.SubscribeAsync(
            secondWorkspace,
            "ses-second-late",
            (_, _) => Task.CompletedTask,
            CancellationToken.None);

        server.PushGlobalEvent(secondWorkspace, "session.updated", new
        {
            sessionID = "ses-second",
            info = new { id = "ses-second", directory = secondWorkspace },
        });
        await WaitUntilAsync(() => secondDeliveries.Contains("session.updated"), TimeSpan.FromSeconds(3));
        Assert.Equal(1, server.GlobalEventRequestPaths.Count);
    }

    [Fact]
    public async Task LifecycleReparentNotifiesFormerParentWithRetraction()
    {
        using var server = new MultiSessionOpenCodeServer();
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-parent-retraction");
        await using var hub = new OpenCodeGlobalEventHub(server.Endpoint, server.CreateClient);
        var formerParentDeliveries = new ConcurrentQueue<OpenCodeGlobalEventDelivery>();
        var currentParentDeliveries = new ConcurrentQueue<OpenCodeGlobalEventDelivery>();
        await using var formerParent = await hub.SubscribeAsync(
            workspace,
            "ses-parent-first",
            (delivery, _) =>
            {
                formerParentDeliveries.Enqueue(delivery);
                return Task.CompletedTask;
            },
            CancellationToken.None);
        await using var currentParent = await hub.SubscribeAsync(
            workspace,
            "ses-parent-second",
            (delivery, _) =>
            {
                currentParentDeliveries.Enqueue(delivery);
                return Task.CompletedTask;
            },
            CancellationToken.None);
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.PushGlobalEvent(workspace, "session.updated", new
        {
            sessionID = "ses-child",
            info = new { id = "ses-child", parentID = "ses-parent-first", directory = workspace },
        });
        await WaitUntilAsync(() => formerParentDeliveries.Any(delivery => delivery.EventType == "session.updated"), TimeSpan.FromSeconds(3));
        formerParentDeliveries.Clear();

        server.PushGlobalEvent(workspace, "session.updated", new
        {
            sessionID = "ses-child",
            info = new { id = "ses-child", parentID = "ses-parent-second", directory = workspace },
        });

        await WaitUntilAsync(
            () => formerParentDeliveries.Any(delivery => delivery.ParentRouteRetraction)
                && currentParentDeliveries.Any(delivery => delivery.EventType == "session.updated"),
            TimeSpan.FromSeconds(3));
        Assert.Contains(formerParentDeliveries, delivery =>
            delivery.EventType == "session.updated" && delivery.ParentRouteRetraction);
        Assert.Contains(currentParentDeliveries, delivery =>
            delivery.EventType == "session.updated" && !delivery.ParentRouteRetraction);
    }

    [Fact]
    public async Task GlobalHubTreatsSessionlessSessionErrorWithPropertiesAsDiagnosticOnly()
    {
        using var server = new MultiSessionOpenCodeServer();
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-session-error-properties");
        await using var hub = new OpenCodeGlobalEventHub(server.Endpoint, server.CreateClient);
        using var diagnostics = new GlobalHubDiagnosticProbe(hub);
        await using var subscription = await hub.SubscribeAsync(
            workspace,
            "ses-session-error-properties",
            (_, _) => Task.CompletedTask,
            CancellationToken.None);
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.PushGlobalEnvelope(workspace, new { type = "session.error", properties = new { } });

        var diagnostic = await diagnostics.WaitForAsync(
            entry => entry.EventType == "session.error"
                && entry.Action == "ignored"
                && entry.ReceiveState == "diagnostic-only-sessionless-error",
            TimeSpan.FromSeconds(3));
        Assert.Equal("diagnostic-only-sessionless-error", diagnostic.ReceiveState);
        Assert.False(subscription.Completion.IsCompleted);
        await using var late = await hub.SubscribeAsync(
            workspace,
            "ses-late",
            (_, _) => Task.CompletedTask,
            CancellationToken.None);
    }

    [Fact]
    public async Task GlobalHubRejectsSessionErrorEnvelopeWithoutProperties()
    {
        using var server = new MultiSessionOpenCodeServer();
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-session-error-missing-properties");
        await using var hub = new OpenCodeGlobalEventHub(server.Endpoint, server.CreateClient);
        await using var subscription = await hub.SubscribeAsync(
            workspace,
            "ses-session-error-missing-properties",
            (_, _) => Task.CompletedTask,
            CancellationToken.None);
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

        server.PushGlobalEnvelope(workspace, new { type = "session.error" });

        await Assert.ThrowsAnyAsync<Exception>(() => subscription.Completion.WaitAsync(TimeSpan.FromSeconds(3)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => hub.SubscribeAsync(
            workspace,
            "ses-late",
            (_, _) => Task.CompletedTask,
            CancellationToken.None));
    }

    [Fact]
    public async Task ActiveSessionDeletionRetainsTranscriptAndClearsActionableState()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-active-delete");
        await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace,
            CreateSessionOnStart = true,
        });
        await session.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        server.SetMessages(session.SessionId, [server.CreateAssistantMessage(session.SessionId, "msg-before-delete", "RETAIN AFTER DELETE")]);
        server.PushGlobalEvent(workspace, "message.updated", new { sessionID = session.SessionId });
        await WaitUntilAsync(() => HasText(session, "RETAIN AFTER DELETE"), TimeSpan.FromSeconds(3));
        var retainedSessionId = session.SessionId;

        server.PushGlobalEvent(workspace, "session.deleted", new
        {
            sessionID = session.SessionId,
            info = new { id = session.SessionId, directory = workspace },
        });

        await WaitUntilAsync(() => session.State == OpenCodeSessionState.Faulted, TimeSpan.FromSeconds(3));
        Assert.Equal(retainedSessionId, session.SessionId);
        Assert.True(HasText(session, "RETAIN AFTER DELETE"));
        Assert.Null(session.PendingApproval);
        Assert.Null(session.PendingQuestion);
        Assert.Empty(session.ToolActivities);
        Assert.Empty(session.TodoItems);
        Assert.Empty(session.Capabilities.ChildSessions);
        Assert.All(session.Messages, message => Assert.Equal(OpenCodeMessageActionAvailability.None, message.AvailableActions));
        Assert.Equal(ActiveSessionDeletedErrorForTest, session.LastError);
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

        server.PushGlobalEvent(workspace, "session.created", new { sessionID = "ses-created", info = new { id = "ses-created" } });
        await WaitUntilAsync(
            () => firstInvalidations.Any(item => item.Kind == OpenCodeSessionCatalogInvalidationKind.SessionsChanged && item.SessionId == "ses-created")
                && secondInvalidations.Any(item => item.Kind == OpenCodeSessionCatalogInvalidationKind.SessionsChanged && item.SessionId == "ses-created"),
            TimeSpan.FromSeconds(3));
        var firstCount = firstInvalidations.Count;

        server.PushGlobalEvent(Path.Combine(workspace, "other"), "session.updated", new { sessionID = "ses-other-directory" });
        await Task.Delay(300);
        Assert.Equal(firstCount, firstInvalidations.Count);

        server.CloseGlobalEventStreams();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count >= 2, TimeSpan.FromSeconds(3));
        await WaitUntilAsync(
            () => firstInvalidations.Any(item => item.Kind == OpenCodeSessionCatalogInvalidationKind.ServerConnected)
                && secondInvalidations.Any(item => item.Kind == OpenCodeSessionCatalogInvalidationKind.ServerConnected),
            TimeSpan.FromSeconds(3));
        Assert.Equal(0, server.LastEventIdRequestCount);
    }

    [Fact]
    public async Task DuplicateServerConnectedFailsAllManagedSubscribers()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var firstWorkspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-connected-a");
        var secondWorkspace = Path.Combine(Path.GetTempPath(), "opencodeavalonia-connected-b");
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
        var firstInvalidations = new ConcurrentQueue<OpenCodeSessionCatalogInvalidatedEventArgs>();
        var secondInvalidations = new ConcurrentQueue<OpenCodeSessionCatalogInvalidatedEventArgs>();
        ((IOpenCodeSessionCatalogSession)first).SessionCatalogInvalidated += (_, args) => firstInvalidations.Enqueue(args);
        ((IOpenCodeSessionCatalogSession)second).SessionCatalogInvalidated += (_, args) => secondInvalidations.Enqueue(args);

        await first.InitializeAsync();
        await second.InitializeAsync();
        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));
        await WaitUntilAsync(
            () => firstInvalidations.Any(item => item.Kind == OpenCodeSessionCatalogInvalidationKind.ServerConnected)
                && secondInvalidations.Any(item => item.Kind == OpenCodeSessionCatalogInvalidationKind.ServerConnected),
            TimeSpan.FromSeconds(3));
        var firstConnectedCount = firstInvalidations.Count(item => item.Kind == OpenCodeSessionCatalogInvalidationKind.ServerConnected);
        var secondConnectedCount = secondInvalidations.Count(item => item.Kind == OpenCodeSessionCatalogInvalidationKind.ServerConnected);

        server.PushGlobalEnvelope(firstWorkspace, new
        {
            type = "server.connected",
            properties = new { },
        });
        await WaitUntilAsync(
            () => first.State == OpenCodeSessionState.Faulted
                && second.State == OpenCodeSessionState.Faulted,
            TimeSpan.FromSeconds(3));
        Assert.Equal(firstConnectedCount, firstInvalidations.Count(item => item.Kind == OpenCodeSessionCatalogInvalidationKind.ServerConnected));
        Assert.Equal(secondConnectedCount, secondInvalidations.Count(item => item.Kind == OpenCodeSessionCatalogInvalidationKind.ServerConnected));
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
    public async Task StartNewConversationOnOneSharedSessionKeepsOtherSessionGlobalFanoutAlive()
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

        await first.StartNewConversationAsync();

        Assert.Equal(2, leaseProvider.ActiveLeaseCount);
        Assert.Equal(["/global/event"], server.GlobalEventRequestPaths);
        server.SetMessages(second.SessionId, [server.CreateAssistantMessage(second.SessionId, "msg_second_after_new", "SECOND AFTER NEW")]);
        server.PushGlobalEvent(workspace, "message.updated", new { sessionID = second.SessionId });
        await WaitUntilAsync(() => HasText(second, "SECOND AFTER NEW"), TimeSpan.FromSeconds(3));
        Assert.Empty(server.EventRequestPaths);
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
        await WaitUntilAsync(() => session.State == OpenCodeSessionState.Faulted, TimeSpan.FromSeconds(3));

        Assert.Empty(server.EventRequestPaths);
        Assert.Equal(OpenCodeSessionState.Faulted, session.State);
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

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => session.InitializeAsync());

        Assert.Equal(OpenCodeSessionState.Faulted, session.State);
        Assert.Equal(error.Message, session.LastError);
        Assert.Equal(1, leaseProvider.ReleaseCount);
        Assert.Equal(0, leaseProvider.ActiveLeaseCount);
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

        var error = await Assert.ThrowsAsync<OpenCodeGlobalEventEnvelopeException>(() => session.InitializeAsync());

        Assert.Equal(OpenCodeSessionState.Faulted, session.State);
        Assert.Equal(error.Message, session.LastError);
        Assert.Equal(1, leaseProvider.ReleaseCount);
        Assert.Equal(0, leaseProvider.ActiveLeaseCount);
        Assert.Equal(["/global/event"], server.GlobalEventRequestPaths);
        Assert.Empty(server.EventRequestPaths);
    }

    [Fact]
    [Trait("Parity", "DesktopSynchronization")]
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
        Assert.Equal(1, server.CompactionCatalogRequestCount);

        server.SetMessages(session.SessionId, [server.CreateAssistantMessage(session.SessionId, "msg_reconnect", "RECONNECTED")]);
        server.CloseGlobalEventStreams();

        await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count >= 2, TimeSpan.FromSeconds(5));
        await WaitUntilAsync(() => HasText(session, "RECONNECTED"), TimeSpan.FromSeconds(3));
        await Task.Delay(150);

        Assert.Equal(0, server.LastEventIdRequestCount);
        Assert.Equal(2, server.CompactionCatalogRequestCount);
        Assert.Empty(server.EventRequestPaths);
    }

    [Fact]
    public async Task ManagedWslGlobalEventRunnerLossFailsClosedWithoutReconnectOrPerSessionFallback()
    {
        var managedWslStorage = CreateManagedWslEnvironmentStorageRoot();
        try
        {
            using var server = new MultiSessionOpenCodeServer();
            var runnerRunning = 1;
            var leaseProvider = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient)
            {
                IsRunning = () => Volatile.Read(ref runnerRunning) == 1,
            };
            await using var session = CreateSession(server, leaseProvider, new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = @"\\wsl.localhost\Ubuntu\home\operator\repo",
                AcquisitionKind = OpenCodeRuntimeAcquisitionKind.ManagedWsl,
                ExecutionTarget = new OpenCodeRuntimeExecutionTarget(OpenCodeRuntimeTargetKind.WslDistro, "Ubuntu", "/home/operator/repo"),
                CreateSessionOnStart = true,
            }, managedWslStorage.StorageRoot);

            await session.InitializeAsync();
            await WaitUntilAsync(() => server.GlobalEventRequestPaths.Count == 1, TimeSpan.FromSeconds(3));

            Volatile.Write(ref runnerRunning, 0);
            server.CloseGlobalEventStreams();

            await WaitUntilAsync(
                () => session.ExportDiagnosticSnapshot().Events.Any(entry =>
                    entry.Kind == "global-hub"
                    && entry.Action == "endpoint-liveness-failed"
                    && entry.ReceiveState == "fail-closed"),
                TimeSpan.FromSeconds(3));
            var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => session.SubmitAsync("runner loss should fail closed"));

            Assert.Contains("managed OpenCode sidecar process exited after readiness", failure.Message, StringComparison.Ordinal);
            Assert.Equal(1, server.GlobalEventRequestPaths.Count);
            Assert.Empty(server.EventRequestPaths);
        }
        finally
        {
            Directory.Delete(managedWslStorage.EnvironmentRoot, recursive: true);
        }
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task PostStartupGlobalEventAuthorizationFailureStopsReconnectLoopWithoutPerSessionFallback(HttpStatusCode statusCode)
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

        server.GlobalEventStatusCode = statusCode;
        server.CloseGlobalEventStreams();

        await WaitUntilAsync(() => session.State == OpenCodeSessionState.Faulted, TimeSpan.FromSeconds(3));

        Assert.Equal(2, server.GlobalEventRequestPaths.Count);
        Assert.Empty(server.EventRequestPaths);
        Assert.Equal(OpenCodeSessionState.Faulted, session.State);
        Assert.Contains(((int)statusCode).ToString(), session.LastError, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExternalFilteredEventFailureDoesNotSubstituteUnfilteredStream()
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

        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(400));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => session.InitializeAsync(cancellation.Token));

        Assert.NotEmpty(server.EventRequestPaths);

        Assert.All(server.EventRequestPaths, path =>
            Assert.Equal($"/event?sessionID={Uri.EscapeDataString(session.SessionId)}", path));
        Assert.DoesNotContain("/event", server.EventRequestPaths);
        Assert.Empty(server.GlobalEventRequestPaths);
    }

    private static OpenCodeRuntimeSession CreateSession(
        MultiSessionOpenCodeServer server,
        IOpenCodeSidecarLeaseProvider leaseProvider,
        OpenCodeRuntimeConfiguration configuration,
        string? storageRoot = null,
        OpenCodePersistenceOptions? persistenceOptions = null,
        OpenCodeWorkspaceIdentityComparer? workspaceIdentityComparer = null,
        TimeProvider? timeProvider = null)
    {
        return new OpenCodeRuntimeSession(
            configuration,
            httpClient: null,
            storageRoot: storageRoot,
            persistenceOptions: persistenceOptions,
            sidecarLeaseProvider: leaseProvider,
            httpClientFactory: server.CreateClient,
            workspaceIdentityComparer: workspaceIdentityComparer,
            timeProvider: timeProvider);
    }

    private static OpenCodeWorkspaceIdentityComparer CreateMappedDriveWorkspaceIdentityComparer()
    {
        return new OpenCodeWorkspaceIdentityComparer(
            enableWindowsMappedDriveAliases: true,
            mappedDriveRootResolver: drive => string.Equals(drive, "Z:", StringComparison.OrdinalIgnoreCase)
                ? @"\\wsl.localhost\Ubuntu-24.04"
                : null);
    }

    private static OpenCodePersistenceOptions CreateEnabledPersistenceOptions(int maxSnapshots)
    {
        return new OpenCodePersistenceOptions
        {
            Enabled = true,
            AutosaveEnabled = true,
            MaxAutosaveSnapshots = maxSnapshots,
        };
    }

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"opencodeavalonia-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    private static (string EnvironmentRoot, string StorageRoot) CreateManagedWslEnvironmentStorageRoot()
    {
        var environmentRoot = CreateTemporaryDirectory();
        File.WriteAllText(
            Path.Combine(environmentRoot, "environment-metadata.json"),
            "{\"schemaVersion\":1,\"installId\":\"source-dev\"}");
        var storageRoot = Path.Combine(environmentRoot, "runtime-storage");
        Directory.CreateDirectory(storageRoot);
        return (environmentRoot, storageRoot);
    }

    private static string GetSessionAutosaveDirectory(string storageRoot, string workspacePath, string sessionId)
    {
        var normalizedWorkspace = Path.GetFullPath(workspacePath)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return GetSessionAutosaveDirectoryForNormalizedWorkspace(storageRoot, normalizedWorkspace, sessionId);
    }

    private static string GetSessionAutosaveDirectoryForNormalizedWorkspace(
        string storageRoot,
        string normalizedWorkspace,
        string sessionId)
    {
        var workspaceHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalizedWorkspace))).ToLowerInvariant();
        return Path.Combine(storageRoot, ExpectedRuntimeAppDataDirectoryName, "stable-resume", workspaceHash, sessionId);
    }

    private static string ExpectedRuntimeAppDataDirectoryName => OperatingSystem.IsWindows()
        ? "OpenCodeAvalonia"
        : "opencodeavalonia";

    private static string? ReadLatestAutosaveJson(string storageRoot, string workspacePath, string sessionId)
    {
        var directory = GetSessionAutosaveDirectory(storageRoot, workspacePath, sessionId);
        if (!Directory.Exists(directory))
        {
            return null;
        }

        var latest = Directory
            .GetFiles(directory, "snapshot-*.json")
            .OrderByDescending(Path.GetFileName, StringComparer.Ordinal)
            .FirstOrDefault();
        return latest is null ? null : File.ReadAllText(latest);
    }

    private static Task InvokeRefreshAllAsync(OpenCodeRuntimeSession session, OpenCodeSessionChangeKind kind, string source, bool direct)
    {
        var method = Assert.Single(typeof(OpenCodeRuntimeSession)
            .GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Where(candidate =>
                candidate.Name == "RefreshAllAsync"
                && candidate.ReturnType == typeof(Task)
                && candidate.GetParameters().Length == 10));
        return (Task)method.Invoke(
            session,
            [kind, CancellationToken.None, source, direct, Type.Missing, Type.Missing, Type.Missing,
                Type.Missing, Type.Missing, Type.Missing])!;
    }

    private static OpenCodeSlowLaneLimiter GetSlowLaneLimiter(OpenCodeRuntimeSession session)
    {
        var field = typeof(OpenCodeRuntimeSession).GetField(
            "_serverLease",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(field);
        var lease = Assert.IsType<OpenCodeSidecarLease>(field!.GetValue(session));
        return lease.SlowLaneLimiter;
    }

    private static int GetPendingChildTaskActivityCount(OpenCodeRuntimeSession session)
    {
        var field = typeof(OpenCodeRuntimeSession).GetField(
            "_pendingChildTaskActivity",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(field);
        return Assert.IsAssignableFrom<System.Collections.ICollection>(field!.GetValue(session)).Count;
    }

    private static SemaphoreSlim GetStateLock(OpenCodeRuntimeSession session)
    {
        var field = typeof(OpenCodeRuntimeSession).GetField(
            "_stateLock",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(field);
        return Assert.IsType<SemaphoreSlim>(field!.GetValue(session));
    }

    private static int GetPendingChildTaskActivityPartCount(OpenCodeRuntimeSession session, string childSessionId)
    {
        var field = typeof(OpenCodeRuntimeSession).GetField(
            "_pendingChildTaskActivity",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(field);
        var pendingByChild = Assert.IsAssignableFrom<System.Collections.IDictionary>(field!.GetValue(session));
        var pending = pendingByChild[childSessionId];
        if (pending is null)
        {
            return -1;
        }

        var observedActivity = pending!.GetType().GetProperty("ObservedActivity")?.GetValue(pending);
        Assert.NotNull(observedActivity);
        var tools = observedActivity!.GetType().GetProperty("Tools")?.GetValue(observedActivity);
        return Assert.IsAssignableFrom<System.Collections.ICollection>(tools).Count;
    }

    private static async Task WaitUntilAsync(Func<bool> predicate, TimeSpan timeout)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        while (System.Diagnostics.Stopwatch.GetElapsedTime(started) < timeout)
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

    private sealed class AdjustableTimeProvider : TimeProvider
    {
        private readonly object _gate = new();
        private readonly List<AdjustableTimer> _timers = [];
        private long _timestamp;
        private int _createdTimerCount;

        public AdjustableTimeProvider(long initialTimestamp = 0)
        {
            _timestamp = initialTimestamp;
        }

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public int CreatedTimerCount => Volatile.Read(ref _createdTimerCount);

        public override long GetTimestamp()
        {
            lock (_gate)
            {
                return _timestamp;
            }
        }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Interlocked.Increment(ref _createdTimerCount);
            var timer = new AdjustableTimer(this, callback, state, dueTime, period);
            lock (_gate)
            {
                _timers.Add(timer);
            }

            return timer;
        }

        public void Advance(TimeSpan delta)
        {
            AdjustableTimer[] due;
            lock (_gate)
            {
                _timestamp = unchecked(_timestamp + delta.Ticks);
                due = _timers.Where(timer => timer.IsDue(_timestamp)).ToArray();
            }

            foreach (var timer in due)
            {
                timer.Fire();
            }
        }

        private void Remove(AdjustableTimer timer)
        {
            lock (_gate)
            {
                _timers.Remove(timer);
            }
        }

        private sealed class AdjustableTimer : ITimer
        {
            private readonly AdjustableTimeProvider _owner;
            private readonly TimerCallback _callback;
            private readonly object? _state;
            private long _scheduledAtTimestamp;
            private TimeSpan _dueTime;
            private TimeSpan _period;
            private bool _disposed;

            public AdjustableTimer(AdjustableTimeProvider owner, TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
            {
                _owner = owner;
                _callback = callback;
                _state = state;
                Change(dueTime, period);
            }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                if (_disposed)
                {
                    return false;
                }

                _period = period;
                _scheduledAtTimestamp = _owner.GetTimestamp();
                _dueTime = dueTime;
                return true;
            }

            public bool IsDue(long timestamp) => !_disposed
                && _dueTime != Timeout.InfiniteTimeSpan
                && _owner.GetElapsedTime(_scheduledAtTimestamp, timestamp) >= _dueTime;

            public void Fire()
            {
                if (_disposed)
                {
                    return;
                }

                _scheduledAtTimestamp = _owner.GetTimestamp();
                _dueTime = _period;
                _callback(_state);
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _owner.Remove(this);
            }

            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }

    private sealed class QueuedCallbackTimeProvider : TimeProvider
    {
        private QueuedCallbackTimer? _timer;

        public Task DisposeEntered => Volatile.Read(ref _timer)?.DisposeEntered ?? Task.CompletedTask;

        public bool HasTimer => Volatile.Read(ref _timer) is not null;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Assert.Null(_timer);
            _timer = new QueuedCallbackTimer(callback, state);
            _timer.Change(dueTime, period);
            return _timer;
        }

        public QueuedTimerCallback QueueCallback()
        {
            Assert.NotNull(_timer);
            return _timer!.QueueCallback();
        }

        private sealed class QueuedCallbackTimer : ITimer
        {
            private readonly TimerCallback _callback;
            private readonly object? _state;
            private readonly TaskCompletionSource _disposeEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
            private Task? _queuedCallback;
            private bool _disposed;

            public QueuedCallbackTimer(TimerCallback callback, object? state)
            {
                _callback = callback;
                _state = state;
            }

            public Task DisposeEntered => _disposeEntered.Task;

            public bool Change(TimeSpan dueTime, TimeSpan period) => !_disposed;

            public QueuedTimerCallback QueueCallback()
            {
                Assert.Null(_queuedCallback);
                var queued = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                _queuedCallback = Task.Run(async () =>
                {
                    queued.TrySetResult();
                    await release.Task.ConfigureAwait(false);
                    _callback(_state);
                });
                return new QueuedTimerCallback(queued.Task, release, _queuedCallback);
            }

            public void Dispose()
            {
                _disposed = true;
                _disposeEntered.TrySetResult();
            }

            public async ValueTask DisposeAsync()
            {
                Dispose();
                if (_queuedCallback is not null)
                {
                    await _queuedCallback.ConfigureAwait(false);
                }
            }
        }
    }

    private readonly record struct QueuedTimerCallback(
        Task Queued,
        TaskCompletionSource ReleaseSource,
        Task Completed)
    {
        public void Release() => ReleaseSource.TrySetResult();
    }

    private sealed class GlobalHubDiagnosticProbe : IDisposable
    {
        private readonly OpenCodeGlobalEventHub _hub;
        private readonly object _sync = new();
        private readonly List<OpenCodeGlobalEventHubDiagnosticEvent> _events = [];
        private readonly List<Waiter> _waiters = [];

        public GlobalHubDiagnosticProbe(OpenCodeGlobalEventHub hub)
        {
            _hub = hub;
            _hub.DiagnosticRecorded += OnDiagnosticRecorded;
        }

        public Task<OpenCodeGlobalEventHubDiagnosticEvent> WaitForAsync(
            Func<OpenCodeGlobalEventHubDiagnosticEvent, bool> predicate,
            TimeSpan timeout)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            Waiter waiter;
            lock (_sync)
            {
                var existing = _events.FirstOrDefault(predicate);
                if (existing is not null)
                {
                    return Task.FromResult(existing);
                }

                waiter = new Waiter(predicate);
                _waiters.Add(waiter);
            }

            return WaitForAsync(waiter, timeout);
        }

        public void Dispose()
        {
            _hub.DiagnosticRecorded -= OnDiagnosticRecorded;
        }

        private async Task<OpenCodeGlobalEventHubDiagnosticEvent> WaitForAsync(Waiter waiter, TimeSpan timeout)
        {
            try
            {
                return await waiter.Completion.Task.WaitAsync(timeout).ConfigureAwait(false);
            }
            catch (TimeoutException ex)
            {
                string[] observed;
                lock (_sync)
                {
                    observed = _events
                        .Select(static entry => $"phase={entry.Phase}; type={entry.EventType}; action={entry.Action}; session={entry.DeliverySessionId}; state={entry.ReceiveState}; directoryMatched={entry.DirectoryMatched}; subscribers={entry.SubscriberCount}")
                        .ToArray();
                }

                throw new TimeoutException(
                    "Timed out waiting for a matching global event hub diagnostic. Observed diagnostics: "
                    + string.Join(" | ", observed),
                    ex);
            }
            finally
            {
                lock (_sync)
                {
                    _waiters.Remove(waiter);
                }
            }
        }

        private void OnDiagnosticRecorded(OpenCodeGlobalEventHubDiagnosticEvent diagnostic)
        {
            lock (_sync)
            {
                _events.Add(diagnostic);
                for (var index = _waiters.Count - 1; index >= 0; index--)
                {
                    var waiter = _waiters[index];
                    if (!waiter.Predicate(diagnostic))
                    {
                        continue;
                    }

                    _waiters.RemoveAt(index);
                    waiter.Completion.TrySetResult(diagnostic);
                }
            }
        }

        private sealed record Waiter(
            Func<OpenCodeGlobalEventHubDiagnosticEvent, bool> Predicate,
            TaskCompletionSource<OpenCodeGlobalEventHubDiagnosticEvent> Completion)
        {
            public Waiter(Func<OpenCodeGlobalEventHubDiagnosticEvent, bool> predicate)
                : this(predicate, new TaskCompletionSource<OpenCodeGlobalEventHubDiagnosticEvent>(TaskCreationOptions.RunContinuationsAsynchronously))
            {
            }
        }
    }

    private sealed class FakeSidecarLeaseProvider(
        Uri endpoint,
        Func<Uri, HttpClient> httpClientFactory,
        OpenCodeWorkspaceIdentityComparer? workspaceIdentityComparer = null) : IOpenCodeSidecarLeaseProvider
    {
        private readonly OpenCodeWorkspaceIdentityComparer _workspaceIdentityComparer = workspaceIdentityComparer ?? OpenCodeWorkspaceIdentityComparer.Default;
        private int _activeLeaseCount;
        private readonly object _sync = new();
        private readonly Dictionary<string, OpenCodeRuntimeBootstrapCache> _bootstrapCaches = new(StringComparer.OrdinalIgnoreCase);
        private readonly OpenCodeSlowLaneLimiter _slowLaneLimiter = new();
        private OpenCodeGlobalEventHub? _globalEventHub;

        public bool ThrowOnAcquire { get; init; }

        public int AcquireCount { get; private set; }

        public int ReleaseCount { get; private set; }

        public int ActiveLeaseCount => Volatile.Read(ref _activeLeaseCount);

        public OpenCodeSidecarConnectionCredentials? Credentials { get; init; }

        public Func<bool>? IsRunning { get; init; }

        public List<OpenCodeSidecarLeaseRequest> Requests { get; } = [];

        public OpenCodeGlobalEventHub? GetGlobalEventHub(string workspace)
        {
            lock (_sync)
            {
                return _globalEventHub;
            }
        }

        public Task<OpenCodeSidecarLease> AcquireAsync(OpenCodeSidecarLeaseRequest request, CancellationToken cancellationToken)
        {
            AcquireCount++;
            Requests.Add(request);
            if (ThrowOnAcquire)
            {
                throw new InvalidOperationException("Lease provider should not be called.");
            }

            Interlocked.Increment(ref _activeLeaseCount);
            var normalizedWorkspace = _workspaceIdentityComparer.NormalizePath(request.NormalizedWorkspacePath);
            OpenCodeGlobalEventHub hub;
            OpenCodeRuntimeBootstrapCache bootstrapCache;
            lock (_sync)
            {
                hub = _globalEventHub ??= new OpenCodeGlobalEventHub(
                    endpoint,
                    httpClientFactory,
                    Credentials,
                    _workspaceIdentityComparer,
                    IsRunning,
                    acquisitionKind: request.AcquisitionKind);

                if (!_bootstrapCaches.TryGetValue(normalizedWorkspace, out bootstrapCache!))
                {
                    bootstrapCache = new OpenCodeRuntimeBootstrapCache();
                    _bootstrapCaches[normalizedWorkspace] = bootstrapCache;
                }
            }

            return Task.FromResult(new OpenCodeSidecarLease(endpoint, async () =>
            {
                ReleaseCount++;
                if (Interlocked.Decrement(ref _activeLeaseCount) == 0)
                {
                    lock (_sync)
                    {
                        _globalEventHub = null;
                        _bootstrapCaches.Clear();
                    }

                    await hub.DisposeAsync().ConfigureAwait(false);
                }
            }, hub, bootstrapCache, _slowLaneLimiter, Credentials, isRunning: IsRunning));
        }
    }

    private sealed record CapturedRequest(string Path, string? Authorization, string? WorkspaceHeader);

    private sealed class MultiSessionOpenCodeServer : IDisposable
    {
        public Task PendingGlobalRead
        {
            get { lock (_sync) return _globalEventStreams.Single().PendingRead!; }
        }

        public Task PushGlobalBytesAndWaitForReadAsync(byte[] bytes)
        {
            lock (_sync)
            {
                return Task.WhenAll(_globalEventStreams.Select(stream => stream.WriteBytesAndWaitForNextRead(bytes)));
            }
        }

        private readonly object _sync = new();
        private readonly List<string> _eventRequestPaths = [];
        private readonly List<string> _globalEventRequestPaths = [];
        private readonly List<string?> _authorizationHeaders = [];
        private readonly List<string> _workspaceHeaders = [];
        private readonly List<CapturedRequest> _globalEventRequests = [];
        private readonly List<string> _promptSessionIds = [];
        private readonly List<SseStream> _globalEventStreams = [];
        private readonly HashSet<string> _sessionIds = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _sessionDirectories = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _childSessionsByParent = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _messagesBySession = new(StringComparer.Ordinal);
        private readonly Dictionary<string, JsonElement> _permissionsBySession = new(StringComparer.Ordinal);
        private readonly Dictionary<string, JsonElement> _questionsBySession = new(StringComparer.Ordinal);
        private readonly List<string> _abortSessionIds = [];
        private readonly List<string> _permissionReplyIds = [];
        private readonly List<string> _questionReplyIds = [];
        private readonly List<string> _questionRejectIds = [];
        private string _providerPayloadJson = JsonSerializer.Serialize(new { all = Array.Empty<object>() });
        private string _agentsPayloadJson = JsonSerializer.Serialize(Array.Empty<object>());
        private string _commandsPayloadJson = JsonSerializer.Serialize(Array.Empty<object>());
        private string _sessionCatalogPayloadJson = JsonSerializer.Serialize(Array.Empty<object>());
        private int _sessionCounter;
        private int _lastEventIdRequestCount;
        private int _providerRequestCount;
        private int _agentRequestCount;
        private int _commandRequestCount;
        private int _createSessionRequestCount;
        private int _unauthorizedRequestCount;
        private int _permissionRequestCount;
        private int _questionRequestCount;
        private int _compactionCatalogRequestCount;
        private int _activeSlowRouteRequestCount;
        private int _maxConcurrentSlowRouteRequests;
        private int _slowRouteRequestCount;
        private long _nextMessageCreatedAtMilliseconds = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        private TimeSpan _slowRouteDelay;
        private string? _gatedMessageSessionId;
        private RouteGate? _messageRouteGate;
        private string? _gatedCompactionCatalogSessionId;
        private RouteGate? _compactionCatalogRouteGate;
        private readonly List<string> _messageRequestPaths = [];

        public MultiSessionOpenCodeServer(Uri? endpoint = null)
        {
            Endpoint = endpoint ?? new Uri("http://127.0.0.1:19080/");
        }

        public Uri Endpoint { get; }

        public HttpStatusCode GlobalEventStatusCode { get; set; } = HttpStatusCode.OK;

        public HttpStatusCode AuthenticationFailureStatusCode { get; init; } = HttpStatusCode.Unauthorized;

        public string? ExpectedAuthorization { get; init; }

        public string UnauthorizedBody { get; set; } = "Unauthorized";

        public bool EmitRawGlobalFirstEvent { get; init; }

        public bool RejectFilteredEventStreams { get; set; }

        public HttpStatusCode CompactionCatalogStatusCode { get; set; } = HttpStatusCode.OK;

        private RouteGate? ProviderRouteGate { get; set; }

        private RouteGate? PermissionRouteGate { get; set; }

        private RouteGate? QuestionRouteGate { get; set; }

        private SlowRouteGate? SlowRouteGateState { get; set; }

        public int LastEventIdRequestCount => Volatile.Read(ref _lastEventIdRequestCount);

        public int ProviderRequestCount => Volatile.Read(ref _providerRequestCount);

        public int AgentRequestCount => Volatile.Read(ref _agentRequestCount);

        public int CommandRequestCount => Volatile.Read(ref _commandRequestCount);

        public int CreateSessionRequestCount => Volatile.Read(ref _createSessionRequestCount);

        public int UnauthorizedRequestCount => Volatile.Read(ref _unauthorizedRequestCount);

        public int PermissionRequestCount => Volatile.Read(ref _permissionRequestCount);

        public int QuestionRequestCount => Volatile.Read(ref _questionRequestCount);

        public int CompactionCatalogRequestCount => Volatile.Read(ref _compactionCatalogRequestCount);

        public int ActiveSlowRouteRequestCount => Volatile.Read(ref _activeSlowRouteRequestCount);

        public int MaxConcurrentSlowRouteRequests => Volatile.Read(ref _maxConcurrentSlowRouteRequests);

        public int SlowRouteRequestCount => Volatile.Read(ref _slowRouteRequestCount);

        public IReadOnlyList<string?> AuthorizationHeaders
        {
            get
            {
                lock (_sync)
                {
                    return _authorizationHeaders.ToArray();
                }
            }
        }

        public IReadOnlyList<string> WorkspaceHeaders
        {
            get
            {
                lock (_sync)
                {
                    return _workspaceHeaders.ToArray();
                }
            }
        }

        public IReadOnlyList<CapturedRequest> GlobalEventRequests
        {
            get
            {
                lock (_sync)
                {
                    return _globalEventRequests.ToArray();
                }
            }
        }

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

        public IReadOnlyList<string> MessageRequestPaths
        {
            get
            {
                lock (_sync)
                {
                    return _messageRequestPaths.ToArray();
                }
            }
        }

        public IReadOnlyList<string> AbortSessionIds
        {
            get
            {
                lock (_sync)
                {
                    return _abortSessionIds.ToArray();
                }
            }
        }

        public IReadOnlyList<string> PermissionReplyIds
        {
            get
            {
                lock (_sync)
                {
                    return _permissionReplyIds.ToArray();
                }
            }
        }

        public IReadOnlyList<string> QuestionReplyIds
        {
            get
            {
                lock (_sync)
                {
                    return _questionReplyIds.ToArray();
                }
            }
        }

        public IReadOnlyList<string> QuestionRejectIds
        {
            get
            {
                lock (_sync)
                {
                    return _questionRejectIds.ToArray();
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

        public void GateProviderRoute(TaskCompletionSource<bool> requestEntered, TaskCompletionSource<bool> releaseRequest)
        {
            lock (_sync)
            {
                ProviderRouteGate = new RouteGate(requestEntered, releaseRequest);
            }
        }

        public void DelaySlowRoutes(TimeSpan delay)
        {
            lock (_sync)
            {
                _slowRouteDelay = delay;
            }
        }

        public void GateSlowRoutes(int targetActiveCount, TaskCompletionSource requestEntered, TaskCompletionSource releaseRequest)
        {
            lock (_sync)
            {
                SlowRouteGateState = new SlowRouteGate(targetActiveCount, requestEntered, releaseRequest, null);
            }
        }

        public void GateSlowRoutes(int targetActiveCount, TaskCompletionSource requestEntered, TaskCompletionSource releaseRequest, params string[] suffixes)
        {
            lock (_sync)
            {
                SlowRouteGateState = new SlowRouteGate(targetActiveCount, requestEntered, releaseRequest, suffixes.ToHashSet(StringComparer.Ordinal));
            }
        }

        public void GatePermissionRoute(TaskCompletionSource<bool> requestEntered, TaskCompletionSource<bool> releaseRequest)
        {
            lock (_sync)
            {
                PermissionRouteGate = new RouteGate(requestEntered, releaseRequest);
            }
        }

        public void GateQuestionRoute(TaskCompletionSource<bool> requestEntered, TaskCompletionSource<bool> releaseRequest)
        {
            lock (_sync)
            {
                QuestionRouteGate = new RouteGate(requestEntered, releaseRequest);
            }
        }

        public void GateMessageRoute(string sessionId, TaskCompletionSource<bool> requestEntered, TaskCompletionSource<bool> releaseRequest)
        {
            lock (_sync)
            {
                _gatedMessageSessionId = sessionId;
                _messageRouteGate = new RouteGate(requestEntered, releaseRequest);
            }
        }

        public void GateCompactionCatalogRoute(string sessionId, TaskCompletionSource<bool> requestEntered, TaskCompletionSource<bool> releaseRequest)
        {
            lock (_sync)
            {
                _gatedCompactionCatalogSessionId = sessionId;
                _compactionCatalogRouteGate = new RouteGate(requestEntered, releaseRequest);
            }
        }

        public long NextMessageCreatedAtMilliseconds() =>
            Interlocked.Increment(ref _nextMessageCreatedAtMilliseconds);

        public object CreateAssistantMessage(string sessionId, string id, string text)
        {
            return new
            {
                info = new
                {
                    id,
                    sessionID = sessionId,
                    role = "assistant",
                    time = new
                    {
                        created = NextMessageCreatedAtMilliseconds(),
                    },
                },
                parts = new object[]
                {
                    new
                    {
                        id = $"{id}-text",
                        messageID = id,
                        sessionID = sessionId,
                        type = "text",
                        text,
                    },
                },
            };
        }

        public void SetExactTaskChildSession(
            string parentSessionId,
            string sourceMessageId,
            string toolCallId,
            string childSessionId,
            string directory,
            bool background = false,
            string? childTurnMessageId = null)
        {
            var taskOrigin = new Dictionary<string, object?>
            {
                ["parentSessionId"] = parentSessionId,
                ["sourceMessageId"] = sourceMessageId,
                ["toolCallId"] = toolCallId,
                ["childSessionId"] = childSessionId,
                ["agent"] = "general",
                ["background"] = background,
            };
            if (childTurnMessageId is not null)
            {
                taskOrigin["childTurnMessageId"] = childTurnMessageId;
            }

            SetChildSessions(parentSessionId,
            new object[]
            {
                new
                {
                    id = childSessionId,
                    parentID = parentSessionId,
                    title = "Task child",
                    directory,
                    metadata = new
                    {
                        taskOrigin,
                    },
                },
            });
        }

        public object CreateTaskMessage(
            string id,
            string callId,
            string childSessionId,
            string parentSessionId,
            string status = "running",
            string? taskId = null,
            bool includeInput = true,
            object? inputOverride = null,
            bool background = false,
            string? childTurnMessageId = null)
        {
            var input = inputOverride ?? new Dictionary<string, object?>
            {
                ["description"] = "Task",
                ["subagent_type"] = "general",
            };
            if (input is Dictionary<string, object?> inputDictionary && taskId is not null)
            {
                inputDictionary["task_id"] = taskId;
            }

            var metadata = new Dictionary<string, object?>
            {
                ["sessionID"] = childSessionId,
                ["parentSessionID"] = parentSessionId,
                ["background"] = background,
            };
            if (childTurnMessageId is not null)
            {
                metadata["childTurnMessageId"] = childTurnMessageId;
            }

            var state = new Dictionary<string, object?>
            {
                ["status"] = status,
                ["title"] = "Task",
                ["output"] = status == "completed" ? "done" : null,
                ["metadata"] = metadata,
            };
            if (includeInput)
            {
                state["input"] = input;
            }

            return new
            {
                info = new
                {
                    id,
                    sessionID = parentSessionId,
                    role = "assistant",
                    agent = "assistant",
                    time = new
                    {
                        created = NextMessageCreatedAtMilliseconds(),
                    },
                    model = new
                    {
                        providerID = "opencode",
                        modelID = "gpt-5-nano",
                    },
                },
                parts = new object[]
                {
                    new
                    {
                        id = $"{id}-part",
                        messageID = id,
                        sessionID = parentSessionId,
                        type = "tool",
                        callID = callId,
                        tool = "task",
                        state,
                    },
                },
            };
        }

        public object CreateApproval(string sessionId, string id, string permission)
        {
            return new
            {
                id,
                sessionID = sessionId,
                permission,
                patterns = new[] { "**/*" },
                tool = new
                {
                    callID = $"call-{id}",
                    messageID = $"msg-{id}",
                },
                metadata = new Dictionary<string, string>
                {
                    ["source"] = "shared-test",
                },
            };
        }

        public object CreateQuestion(string sessionId, string id)
        {
            return new
            {
                id,
                sessionID = sessionId,
                questions = new object[]
                {
                    new
                    {
                        header = "Continue",
                        question = "How should I continue?",
                        options = new[]
                        {
                            new
                            {
                                label = "continue",
                                description = "Proceed with the task",
                            },
                        },
                        multiple = false,
                        custom = false,
                    },
                },
                tool = new
                {
                    callID = $"call-{id}",
                    messageID = $"msg-{id}",
                },
            };
        }

        public void SetMessages(string sessionId, IReadOnlyList<object> messages)
        {
            lock (_sync)
            {
                _messagesBySession[sessionId] = AddMissingMessageOwnership(sessionId, messages).ToJsonString();
            }
        }

        public void SetMessagesWithoutOwnershipNormalization(string sessionId, IReadOnlyList<object> messages)
        {
            lock (_sync)
            {
                _messagesBySession[sessionId] = JsonSerializer.Serialize(messages);
            }
        }

        private static JsonArray AddMissingMessageOwnership(string sessionId, IReadOnlyList<object> messages)
        {
            var result = JsonSerializer.SerializeToNode(messages)?.AsArray() ?? [];
            foreach (var messageNode in result)
            {
                if (messageNode is not JsonObject message
                    || message["info"] is not JsonObject info)
                {
                    continue;
                }

                info["sessionID"] = sessionId;
                var messageId = info["id"]?.GetValue<string>();
                if (messageId is null || message["parts"] is not JsonArray parts)
                {
                    continue;
                }

                var ordinal = 0;
                foreach (var partNode in parts)
                {
                    if (partNode is JsonObject part)
                    {
                        part["id"] ??= ordinal.ToString(CultureInfo.InvariantCulture);
                        part["messageID"] = messageId;
                        part["sessionID"] = sessionId;
                    }
                    ordinal++;
                }
            }
            return result;
        }

        public void SetPermissions(string sessionId, IReadOnlyList<object> permissions)
        {
            lock (_sync)
            {
                _permissionsBySession[sessionId] = JsonSerializer.SerializeToElement(permissions);
            }
        }

        public void SetQuestions(string sessionId, IReadOnlyList<object> questions)
        {
            lock (_sync)
            {
                _questionsBySession[sessionId] = JsonSerializer.SerializeToElement(questions);
            }
        }

        public void SetProviderPayload(object payload)
        {
            lock (_sync)
            {
                _providerPayloadJson = JsonSerializer.Serialize(payload);
            }
        }

        public void SetProviderRawJson(string payload)
        {
            lock (_sync)
            {
                _providerPayloadJson = payload;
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

        public void SetSessionInfo(string sessionId, string directory)
        {
            lock (_sync)
            {
                _sessionIds.Add(sessionId);
                _sessionDirectories[sessionId] = directory;
            }
        }

        public void SetChildSessions(string parentSessionId, object payload)
        {
            lock (_sync)
            {
                _childSessionsByParent[parentSessionId] = JsonSerializer.Serialize(payload);
            }
        }

        public void PushGlobalEvent(string? directory, string type, object properties)
        {
            if (string.Equals(type, "message.updated", StringComparison.Ordinal)
                && TryCreateCompleteMessageUpdate(properties, out var completeProperties, out var sessionId))
            {
                string sessionDirectory;
                lock (_sync)
                {
                    sessionDirectory = _sessionDirectories.TryGetValue(sessionId, out var configuredDirectory)
                        ? configuredDirectory
                        : directory ?? string.Empty;
                }
                PushGlobalEnvelope(directory, new
                {
                    type,
                    properties = completeProperties,
                });
                PushConfiguredPartsForMessage(directory, sessionId, completeProperties);
                PushGlobalEnvelope(sessionDirectory, new
                {
                    type = "session.updated",
                    properties = new
                    {
                        sessionID = sessionId,
                        info = CreateSessionInfo(sessionId, sessionDirectory),
                    },
                });
                return;
            }

            properties = AddCanonicalGlobalEventOwnership(type, properties);
            PushGlobalEnvelope(directory, new
            {
                type,
                properties,
            });
        }

        private void PushConfiguredPartsForMessage(string? directory, string sessionId, object completeProperties)
        {
            static string? ReadString(JsonElement value, string name) =>
                value.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String
                    ? property.GetString()
                    : null;

            using var propertiesDocument = JsonDocument.Parse(JsonSerializer.Serialize(completeProperties));
            if (!propertiesDocument.RootElement.TryGetProperty("info", out var info)
                || info.ValueKind != JsonValueKind.Object
                || ReadString(info, "id") is not { Length: > 0 } messageId)
            {
                return;
            }

            JsonElement message;
            lock (_sync)
            {
                if (!_messagesBySession.TryGetValue(sessionId, out var messagesJson))
                {
                    return;
                }

                using var messagesDocument = JsonDocument.Parse(messagesJson);
                var match = messagesDocument.RootElement.ValueKind == JsonValueKind.Array
                    ? messagesDocument.RootElement.EnumerateArray().FirstOrDefault(candidate =>
                        candidate.ValueKind == JsonValueKind.Object
                        && candidate.TryGetProperty("info", out var candidateInfo)
                        && string.Equals(ReadString(candidateInfo, "id"), messageId, StringComparison.Ordinal))
                    : default;
                message = match.ValueKind == JsonValueKind.Object ? match.Clone() : default;
            }

            if (message.ValueKind != JsonValueKind.Object
                || !message.TryGetProperty("parts", out var parts)
                || parts.ValueKind != JsonValueKind.Array)
            {
                return;
            }

            var ordinal = 0;
            foreach (var part in parts.EnumerateArray())
            {
                if (part.ValueKind != JsonValueKind.Object
                    || JsonNode.Parse(part.GetRawText()) is not JsonObject completePart)
                {
                    ordinal++;
                    continue;
                }

                completePart["id"] ??= ordinal.ToString(CultureInfo.InvariantCulture);
                completePart["messageID"] = messageId;
                completePart["sessionID"] = sessionId;
                PushGlobalEnvelope(directory, new
                {
                    type = "message.part.updated",
                    properties = new Dictionary<string, object?>
                    {
                        ["sessionID"] = sessionId,
                        ["part"] = completePart,
                    },
                });
                ordinal++;
            }
        }

        private bool TryCreateCompleteMessageUpdate(object properties, out object completeProperties, out string sessionId)
        {
            using var propertiesDocument = JsonDocument.Parse(JsonSerializer.Serialize(properties));
            var root = propertiesDocument.RootElement;
            sessionId = root.TryGetProperty("sessionID", out var sessionProperty) && sessionProperty.ValueKind == JsonValueKind.String
                ? sessionProperty.GetString() ?? string.Empty
                : string.Empty;
            if (root.TryGetProperty("info", out _)
                || string.IsNullOrWhiteSpace(sessionId))
            {
                completeProperties = properties;
                return false;
            }

            lock (_sync)
            {
                if (!_messagesBySession.TryGetValue(sessionId, out var messagesJson))
                {
                    completeProperties = properties;
                    return false;
                }

                using var messagesDocument = JsonDocument.Parse(messagesJson);
                var latest = messagesDocument.RootElement.ValueKind == JsonValueKind.Array
                    ? messagesDocument.RootElement.EnumerateArray().LastOrDefault()
                    : default;
                if (latest.ValueKind != JsonValueKind.Object
                    || !latest.TryGetProperty("info", out var info)
                    || info.ValueKind != JsonValueKind.Object)
                {
                    completeProperties = properties;
                    return false;
                }

                completeProperties = new Dictionary<string, object?>
                {
                    ["sessionID"] = sessionId,
                    ["info"] = WithSessionOwnership(info, sessionId),
                };
                return true;
            }
        }

        private static object AddCanonicalGlobalEventOwnership(string type, object properties)
        {
            if (type is not ("message.updated" or "message.part.updated"))
            {
                return properties;
            }

            using var document = JsonDocument.Parse(JsonSerializer.Serialize(properties));
            var root = document.RootElement;
            var sessionId = root.TryGetProperty("sessionID", out var sessionProperty)
                && sessionProperty.ValueKind == JsonValueKind.String
                    ? sessionProperty.GetString()
                    : null;
            var nestedProperty = type == "message.updated" ? "info" : "part";
            if (string.IsNullOrWhiteSpace(sessionId)
                || !root.TryGetProperty(nestedProperty, out var nested)
                || nested.ValueKind != JsonValueKind.Object)
            {
                return properties;
            }

            return new Dictionary<string, object?>
            {
                ["sessionID"] = sessionId,
                [nestedProperty] = WithSessionOwnership(nested, sessionId),
            };
        }

        private static JsonObject WithSessionOwnership(JsonElement source, string sessionId)
        {
            var owned = JsonNode.Parse(source.GetRawText()) as JsonObject
                        ?? throw new InvalidOperationException("Expected an object-shaped event fact.");
            owned["sessionID"] ??= sessionId;
            return owned;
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
            PushGlobalRawBytes(Encoding.UTF8.GetBytes(json));
        }

        public void PushGlobalRawBytes(byte[] jsonUtf8)
        {
            SseStream[] streams;
            lock (_sync)
            {
                streams = _globalEventStreams.ToArray();
            }

            foreach (var stream in streams)
            {
                stream.WriteEvent(jsonUtf8);
            }
        }

        public GlobalEventTerminatorGate BeginGlobalRawWithoutEventTerminator(string json)
        {
            SseStream[] streams;
            lock (_sync)
            {
                streams = _globalEventStreams.ToArray();
            }

            var bytes = Encoding.UTF8.GetBytes($"data: {json}\n");
            var nextReads = streams.Select(stream => stream.WriteBytesAndWaitForNextRead(bytes)).ToArray();
            return new GlobalEventTerminatorGate(streams, nextReads);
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

        private async Task<HttpResponseMessage> HandleAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            var authorization = request.Headers.Authorization?.ToString();
            var workspaceHeader = GetRequestDirectoryHeader(request);
            lock (_sync)
            {
                _authorizationHeaders.Add(authorization);
                if (!string.IsNullOrWhiteSpace(workspaceHeader))
                {
                    _workspaceHeaders.Add(Uri.UnescapeDataString(workspaceHeader));
                }
            }

            if (!string.IsNullOrWhiteSpace(ExpectedAuthorization)
                && !string.Equals(authorization, ExpectedAuthorization, StringComparison.Ordinal))
            {
                Interlocked.Increment(ref _unauthorizedRequestCount);
                return new HttpResponseMessage(AuthenticationFailureStatusCode)
                {
                    Content = new StringContent(UnauthorizedBody),
                };
            }

            await WaitForSlowRouteDelayAsync(request, cancellationToken).ConfigureAwait(false);

            if (request.Method == HttpMethod.Get && path == "/global/health")
            {
                return JsonResponse(new { ok = true });
            }

            if (request.Method == HttpMethod.Get && path == "/provider/runtime")
            {
                Interlocked.Increment(ref _providerRequestCount);
                lock (_sync)
                {
                    return RawJsonResponse(_providerPayloadJson);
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
                var directory = GetRequestDirectory(request);
                lock (_sync)
                {
                    _sessionIds.Add(createdSessionId);
                    _sessionDirectories[createdSessionId] = directory;
                }

                return JsonResponse(CreateSessionInfo(createdSessionId, directory));
            }

            if (request.Method == HttpMethod.Get && path == "/session")
            {
                lock (_sync)
                {
                    return RawJsonResponse(_sessionCatalogPayloadJson);
                }
            }

            if (request.Method == HttpMethod.Get && path == "/event")
            {
                lock (_sync)
                {
                    _eventRequestPaths.Add((request.RequestUri?.PathAndQuery ?? path)
                        .Replace("&oca_event_projection=transcript-history-v1", string.Empty, StringComparison.Ordinal)
                        .Replace("?oca_event_projection=transcript-history-v1", string.Empty, StringComparison.Ordinal));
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
                response.Headers.Add("X-OpenCode-Avalonia-Event-Projection", "transcript-history-v1");
                return response;
            }

            if (request.Method == HttpMethod.Get && path == "/global/event")
            {
                lock (_sync)
                {
                    _globalEventRequestPaths.Add((request.RequestUri?.PathAndQuery ?? path)
                        .Replace("?oca_event_projection=transcript-history-v1", string.Empty, StringComparison.Ordinal));
                    _globalEventRequests.Add(new CapturedRequest(path, authorization, workspaceHeader));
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
                response.Headers.Add("X-OpenCode-Avalonia-Event-Projection", "transcript-history-v1");
                return response;
            }

            if (request.Method == HttpMethod.Get
                && path.StartsWith("/session/", StringComparison.Ordinal)
                && path.EndsWith("/compaction", StringComparison.Ordinal))
            {
                Interlocked.Increment(ref _compactionCatalogRequestCount);
                if (CompactionCatalogStatusCode != HttpStatusCode.OK)
                {
                    return new HttpResponseMessage(CompactionCatalogStatusCode)
                    {
                        Content = new StringContent("compaction catalog failed"),
                    };
                }

                return JsonResponse(new { items = Array.Empty<object>() });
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
                    lock (_sync)
                    {
                        _sessionDirectories.TryGetValue(sessionId, out var directory);
                        return JsonResponse(CreateSessionInfo(sessionId, directory ?? GetRequestDirectory(request)));
                    }
                }

                if (request.Method == HttpMethod.Get && suffix == "/message")
                {
                    lock (_sync)
                    {
                        _messageRequestPaths.Add(request.RequestUri?.PathAndQuery ?? path);
                        return RawJsonResponse(_messagesBySession.TryGetValue(sessionId, out var messages)
                            ? messages
                            : "[]");
                    }
                }

                if (request.Method == HttpMethod.Get && suffix == "/todo")
                {
                    return JsonResponse(Array.Empty<object>());
                }

                if (request.Method == HttpMethod.Get && suffix == "/children")
                {
                    lock (_sync)
                    {
                        return RawJsonResponse(_childSessionsByParent.TryGetValue(sessionId, out var children)
                            ? children
                            : "[]");
                    }
                }

                if (request.Method == HttpMethod.Post && suffix == "/prompt_async")
                {
                    lock (_sync)
                    {
                        _promptSessionIds.Add(sessionId);
                    }

                    return new HttpResponseMessage(HttpStatusCode.NoContent);
                }

                if (request.Method == HttpMethod.Post && suffix == "/abort")
                {
                    lock (_sync)
                    {
                        _abortSessionIds.Add(sessionId);
                    }

                    return JsonResponse(new { ok = true });
                }
            }

            if (request.Method == HttpMethod.Get && path == "/permission")
            {
                Interlocked.Increment(ref _permissionRequestCount);
                lock (_sync)
                {
                    return JsonResponse(_permissionsBySession.Values
                        .SelectMany(static payload => payload.EnumerateArray().Select(static item => item.Clone()))
                        .ToArray());
                }
            }

            if (request.Method == HttpMethod.Get && path == "/question")
            {
                Interlocked.Increment(ref _questionRequestCount);
                lock (_sync)
                {
                    return JsonResponse(_questionsBySession.Values
                        .SelectMany(static payload => payload.EnumerateArray().Select(static item => item.Clone()))
                        .ToArray());
                }
            }

            if (request.Method == HttpMethod.Post && path.StartsWith("/permission/", StringComparison.Ordinal))
            {
                var requestId = path["/permission/".Length..].Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(requestId))
                {
                    lock (_sync)
                    {
                        _permissionReplyIds.Add(Uri.UnescapeDataString(requestId));
                    }
                }

                return JsonResponse(new { ok = true });
            }

            if (request.Method == HttpMethod.Post && path.StartsWith("/question/", StringComparison.Ordinal))
            {
                var segments = path["/question/".Length..].Split('/', StringSplitOptions.RemoveEmptyEntries);
                if (segments.Length > 0)
                {
                    lock (_sync)
                    {
                        if (segments.Length > 1 && string.Equals(segments[1], "reject", StringComparison.Ordinal))
                        {
                            _questionRejectIds.Add(Uri.UnescapeDataString(segments[0]));
                        }
                        else
                        {
                            _questionReplyIds.Add(Uri.UnescapeDataString(segments[0]));
                        }
                    }
                }

                return JsonResponse(new { ok = true });
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound)
            {
                Content = new StringContent(path),
            };
        }

        private async Task WaitForRouteGateAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            RouteGate? gate;
            lock (_sync)
            {
                gate = path switch
                {
                    "/provider/runtime" => ProviderRouteGate,
                    "/permission" => PermissionRouteGate,
                    "/question" => QuestionRouteGate,
                    _ => null,
                };
                if (gate is null
                    && TryGetSessionPath(path, out var sessionId, out var suffix)
                    && string.Equals(suffix, "/message", StringComparison.Ordinal)
                    && string.Equals(sessionId, _gatedMessageSessionId, StringComparison.Ordinal))
                {
                    gate = _messageRouteGate;
                }
                else if (gate is null
                         && TryGetSessionPath(path, out sessionId, out suffix)
                          && string.Equals(suffix, "/compaction", StringComparison.Ordinal)
                          && string.Equals(sessionId, _gatedCompactionCatalogSessionId, StringComparison.Ordinal))
                {
                    gate = _compactionCatalogRouteGate;
                }
            }

            if (gate is null)
            {
                return;
            }

            gate.RequestEntered.TrySetResult(true);
            await gate.ReleaseRequest.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        private async Task WaitForSlowRouteDelayAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (!IsSlowRouteRequest(request))
            {
                return;
            }

            SlowRouteGate? gate;
            TimeSpan delay;
            lock (_sync)
            {
                gate = SlowRouteGateState;
                delay = _slowRouteDelay;
            }

            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (gate is not null && !gate.Matches(path))
            {
                gate = null;
            }

            if (gate is null && delay <= TimeSpan.Zero)
            {
                return;
            }

            var active = Interlocked.Increment(ref _activeSlowRouteRequestCount);
            Interlocked.Increment(ref _slowRouteRequestCount);
            UpdateMaxConcurrentSlowRouteRequests(active);
            if (gate is not null && active >= gate.TargetActiveCount)
            {
                gate.RequestEntered.TrySetResult();
            }

            try
            {
                if (gate is not null)
                {
                    await gate.ReleaseRequest.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
                }
            }
            finally
            {
                Interlocked.Decrement(ref _activeSlowRouteRequestCount);
            }
        }

        private void UpdateMaxConcurrentSlowRouteRequests(int active)
        {
            while (true)
            {
                var current = Volatile.Read(ref _maxConcurrentSlowRouteRequests);
                if (active <= current || Interlocked.CompareExchange(ref _maxConcurrentSlowRouteRequests, active, current) == current)
                {
                    return;
                }
            }
        }

        private static bool IsSlowRouteRequest(HttpRequestMessage request)
        {
            if (request.Method != HttpMethod.Get)
            {
                return false;
            }

            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            return !string.Equals(path, "/session/status", StringComparison.Ordinal)
                && TryGetSessionPath(path, out _, out var suffix)
                && (string.IsNullOrEmpty(suffix)
                    || string.Equals(suffix, "/todo", StringComparison.Ordinal)
                    || string.Equals(suffix, "/children", StringComparison.Ordinal));
        }

        private static string GetRequestDirectory(HttpRequestMessage request)
        {
            var raw = GetRequestDirectoryHeader(request);
            if (!string.IsNullOrWhiteSpace(raw))
            {
                return Uri.UnescapeDataString(raw);
            }

            return Path.GetTempPath();
        }

        private static string? GetRequestDirectoryHeader(HttpRequestMessage request)
        {
            if (request.Headers.TryGetValues("x-opencode-directory", out var values))
            {
                return values.FirstOrDefault();
            }

            return null;
        }

        private static object CreateSessionInfo(string sessionId, string directory)
        {
            return new { id = sessionId, title = "New session", directory };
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
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                await server.WaitForRouteGateAsync(request, cancellationToken).ConfigureAwait(false);
                var response = await server.HandleAsync(request, cancellationToken).ConfigureAwait(false);
                response.RequestMessage ??= request;
                return response;
            }
        }

        private sealed record RouteGate(TaskCompletionSource<bool> RequestEntered, TaskCompletionSource<bool> ReleaseRequest);

        private sealed record SlowRouteGate(
            int TargetActiveCount,
            TaskCompletionSource RequestEntered,
            TaskCompletionSource ReleaseRequest,
            IReadOnlySet<string>? Suffixes)
        {
            public bool Matches(string path)
            {
                if (Suffixes is null || Suffixes.Count == 0)
                {
                    return true;
                }

                return TryGetSessionPath(path, out _, out var suffix) && Suffixes.Contains(suffix);
            }
        }
    }

    private sealed class SseStream : Stream
    {
        public Task? PendingRead { get; private set; }
        private readonly Channel<SseChunk> _chunks = Channel.CreateUnbounded<SseChunk>();
        private SseChunk? _currentChunk;
        private TaskCompletionSource? _readAfterCurrentChunkStarted;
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
            WriteEvent(Encoding.UTF8.GetBytes(json));
        }

        public void WriteEvent(byte[] jsonUtf8)
        {
            var bytes = new byte["data: "u8.Length + jsonUtf8.Length + "\n\n"u8.Length];
            "data: "u8.CopyTo(bytes);
            jsonUtf8.CopyTo(bytes, "data: "u8.Length);
            "\n\n"u8.CopyTo(bytes.AsSpan("data: "u8.Length + jsonUtf8.Length));
            _chunks.Writer.TryWrite(new SseChunk(bytes, null));
        }

        public Task WriteBytesAndWaitForNextRead(byte[] bytes)
        {
            var readAfterConsumedStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            if (!_chunks.Writer.TryWrite(new SseChunk(bytes, readAfterConsumedStarted)))
            {
                readAfterConsumedStarted.TrySetException(new InvalidOperationException("The fake SSE stream is closed."));
            }
            return readAfterConsumedStarted.Task;
        }

        public void WriteBytes(byte[] bytes)
        {
            _chunks.Writer.TryWrite(new SseChunk(bytes, null));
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

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var task = ReadCoreAsync(buffer, cancellationToken);
            PendingRead = task;
            return new ValueTask<int>(task);
        }

        private async Task<int> ReadCoreAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (TryCopyCurrentChunk(buffer.Span, out var copied))
            {
                return copied;
            }

            _readAfterCurrentChunkStarted?.TrySetResult();
            _readAfterCurrentChunkStarted = null;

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

            var remaining = _currentChunk.Bytes.Length - _currentOffset;
            if (remaining <= 0)
            {
                _readAfterCurrentChunkStarted = _currentChunk.ReadAfterConsumedStarted;
                _currentChunk = null;
                _currentOffset = 0;
                return false;
            }

            copied = Math.Min(buffer.Length, remaining);
            _currentChunk.Bytes.AsSpan(_currentOffset, copied).CopyTo(buffer);
            _currentOffset += copied;
            if (_currentOffset >= _currentChunk.Bytes.Length)
            {
                _readAfterCurrentChunkStarted = _currentChunk.ReadAfterConsumedStarted;
                _currentChunk = null;
                _currentOffset = 0;
            }

            return true;
        }

        private sealed record SseChunk(byte[] Bytes, TaskCompletionSource? ReadAfterConsumedStarted);
    }

    private sealed class GlobalEventTerminatorGate(
        IReadOnlyList<SseStream> streams,
        IReadOnlyList<Task> nextReads)
    {
        private int _released;

        public Task WaitingForTerminator { get; } = Task.WhenAll(nextReads);

        public void Release()
        {
            if (Interlocked.Exchange(ref _released, 1) != 0)
            {
                return;
            }

            foreach (var stream in streams)
            {
                stream.WriteBytes("\n"u8.ToArray());
            }
        }
    }
}
