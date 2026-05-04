using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class OpenCodeRuntimeSessionRunnerTests
{
    [Fact]
    public async Task RunnerStartUsesConfiguredSessionFactoryAndExposesOwnedSession()
    {
        var configuration = new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            CreateSessionOnStart = false,
        };
        var persistenceOptions = OpenCodePersistenceOptions.Disabled;
        var expectedSession = new FakeSession();
        var factoryCalls = 0;
        var runner = new OpenCodeRuntimeSessionRunner(
            configuration,
            storageRoot: "runner-storage",
            persistenceOptions,
            (actualConfiguration, actualStorageRoot, actualPersistenceOptions, _) =>
            {
                factoryCalls++;
                Assert.Same(configuration, actualConfiguration);
                Assert.Equal("runner-storage", actualStorageRoot);
                Assert.Same(persistenceOptions, actualPersistenceOptions);
                return Task.FromResult<IOpenCodeSession>(expectedSession);
            });

        await using (runner)
        {
            var session = await runner.StartAsync();
            var secondStart = await runner.StartAsync();

            Assert.Same(expectedSession, session);
            Assert.Same(expectedSession, secondStart);
            Assert.Same(expectedSession, runner.Session);
            Assert.True(runner.IsStarted);
            Assert.Equal(1, factoryCalls);
        }
    }

    [Fact]
    public async Task DetachDoesNotDisposeSessionButRunnerDisposeDoes()
    {
        var session = new FakeSession();
        var runner = CreateStartedRunner(session);

        await runner.StartAsync();
        runner.Detach();

        Assert.True(runner.IsDetached);
        Assert.False(session.DisposeCalled);

        runner.Attach();
        Assert.False(runner.IsDetached);
        Assert.False(session.DisposeCalled);

        await runner.DisposeAsync();

        Assert.True(session.DisposeCalled);
    }

    [Fact]
    public async Task HiddenBusyToReadyNotificationIsEdgeTriggeredAndDeduplicated()
    {
        var session = new FakeSession();
        await using var runner = CreateStartedRunner(session);
        var notifications = new List<OpenCodeRuntimeSessionRunnerNotificationEventArgs>();
        runner.NotificationRaised += (_, args) => notifications.Add(args);
        await runner.StartAsync();

        session.SetState(OpenCodeSessionState.Running, "Running");
        runner.Detach();
        session.RaiseChanged(OpenCodeSessionChangeKind.State);

        Assert.Empty(notifications);

        session.SetState(OpenCodeSessionState.Ready, "Ready");
        session.RaiseChanged(OpenCodeSessionChangeKind.State);
        session.RaiseChanged(OpenCodeSessionChangeKind.State);

        var notification = Assert.Single(notifications);
        Assert.Equal(OpenCodeRuntimeSessionRunnerNotificationKind.BusyBecameReady, notification.Kind);
        Assert.Equal(session.SessionId, notification.SessionId);

        runner.Attach();
        session.SetState(OpenCodeSessionState.Running, "Running again");
        session.RaiseChanged(OpenCodeSessionChangeKind.State);
        session.SetState(OpenCodeSessionState.Ready, "Ready again");
        session.RaiseChanged(OpenCodeSessionChangeKind.State);

        Assert.Single(notifications);
    }

    [Fact]
    public async Task HiddenBusyToFaultedOrErrorNotificationIsDeduplicatedByError()
    {
        var session = new FakeSession();
        await using var runner = CreateStartedRunner(session);
        var notifications = new List<OpenCodeRuntimeSessionRunnerNotificationEventArgs>();
        runner.NotificationRaised += (_, args) => notifications.Add(args);
        await runner.StartAsync();

        session.SetState(OpenCodeSessionState.Running, "Running");
        runner.Detach();
        session.RaiseChanged(OpenCodeSessionChangeKind.State);
        session.SetState(OpenCodeSessionState.Faulted, "Provider failed", "Provider failed");
        session.RaiseChanged(OpenCodeSessionChangeKind.Error | OpenCodeSessionChangeKind.State);
        session.RaiseChanged(OpenCodeSessionChangeKind.Error | OpenCodeSessionChangeKind.State);

        var notification = Assert.Single(notifications);
        Assert.Equal(OpenCodeRuntimeSessionRunnerNotificationKind.BusyBecameFaultedOrErrored, notification.Kind);
        Assert.Equal("Provider failed", notification.Error);
    }

    [Fact]
    public async Task HiddenBusyToFaultedOrErrorNotificationAllowsSameErrorInSeparateBusyCycles()
    {
        var session = new FakeSession();
        await using var runner = CreateStartedRunner(session);
        var notifications = new List<OpenCodeRuntimeSessionRunnerNotificationEventArgs>();
        runner.NotificationRaised += (_, args) => notifications.Add(args);
        await runner.StartAsync();

        session.SetState(OpenCodeSessionState.Running, "Running");
        runner.Detach();
        session.RaiseChanged(OpenCodeSessionChangeKind.State);
        session.SetState(OpenCodeSessionState.Faulted, "Provider failed", "Provider failed");
        session.RaiseChanged(OpenCodeSessionChangeKind.Error | OpenCodeSessionChangeKind.State);
        session.RaiseChanged(OpenCodeSessionChangeKind.Error | OpenCodeSessionChangeKind.State);

        session.SetState(OpenCodeSessionState.Running, "Running retry");
        session.RaiseChanged(OpenCodeSessionChangeKind.State);
        session.SetState(OpenCodeSessionState.Faulted, "Provider failed", "Provider failed");
        session.RaiseChanged(OpenCodeSessionChangeKind.Error | OpenCodeSessionChangeKind.State);
        session.RaiseChanged(OpenCodeSessionChangeKind.Error | OpenCodeSessionChangeKind.State);

        var errorNotifications = notifications
            .Where(notification => notification.Kind == OpenCodeRuntimeSessionRunnerNotificationKind.BusyBecameFaultedOrErrored)
            .ToArray();
        Assert.Equal(2, errorNotifications.Length);
        Assert.All(errorNotifications, notification => Assert.Equal("Provider failed", notification.Error));
    }

    [Fact]
    public async Task HiddenPendingApprovalAndQuestionNotificationsAreDeduplicated()
    {
        var session = new FakeSession();
        await using var runner = CreateStartedRunner(session);
        var notifications = new List<OpenCodeRuntimeSessionRunnerNotificationEventArgs>();
        runner.NotificationRaised += (_, args) => notifications.Add(args);
        await runner.StartAsync();
        runner.Detach();

        session.PendingApproval = new OpenCodeApprovalRequest(
            "approval-1",
            session.SessionId,
            "tool.execute",
            Array.Empty<string>(),
            null,
            null,
            new Dictionary<string, string>());
        session.RaiseChanged(OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.State);
        session.RaiseChanged(OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.State);

        session.PendingQuestion = new OpenCodeQuestionRequest(
            "question-1",
            session.SessionId,
            Array.Empty<OpenCodeQuestionPrompt>(),
            null,
            null);
        session.RaiseChanged(OpenCodeSessionChangeKind.Question | OpenCodeSessionChangeKind.State);
        session.RaiseChanged(OpenCodeSessionChangeKind.Question | OpenCodeSessionChangeKind.State);

        Assert.Equal(
            [
                OpenCodeRuntimeSessionRunnerNotificationKind.PendingApproval,
                OpenCodeRuntimeSessionRunnerNotificationKind.PendingQuestion,
            ],
            notifications.Select(notification => notification.Kind).ToArray());
        Assert.Same(session.PendingApproval, notifications[0].ApprovalRequest);
        Assert.Same(session.PendingQuestion, notifications[1].QuestionRequest);
    }

    [Fact]
    public async Task HiddenCatalogInvalidationNotificationIsDeduplicatedWhileDetached()
    {
        var session = new FakeSession();
        await using var runner = CreateStartedRunner(session);
        var notifications = new List<OpenCodeRuntimeSessionRunnerNotificationEventArgs>();
        runner.NotificationRaised += (_, args) => notifications.Add(args);
        await runner.StartAsync();

        session.RaiseCatalogInvalidated(new OpenCodeSessionCatalogInvalidatedEventArgs(
            OpenCodeSessionCatalogInvalidationKind.SessionsChanged,
            "ses-hidden"));
        Assert.Empty(notifications);

        runner.Detach();
        var invalidation = new OpenCodeSessionCatalogInvalidatedEventArgs(
            OpenCodeSessionCatalogInvalidationKind.SessionsChanged,
            "ses-hidden");
        session.RaiseCatalogInvalidated(invalidation);
        session.RaiseCatalogInvalidated(invalidation);

        var notification = Assert.Single(notifications);
        Assert.Equal(OpenCodeRuntimeSessionRunnerNotificationKind.SessionCatalogInvalidated, notification.Kind);
        Assert.Same(invalidation, notification.CatalogInvalidation);
    }

    private static OpenCodeRuntimeSessionRunner CreateStartedRunner(FakeSession session)
    {
        return new OpenCodeRuntimeSessionRunner(
            new OpenCodeRuntimeConfiguration { WorkspacePath = Path.GetTempPath() },
            null,
            null,
            (_, _, _, _) => Task.FromResult<IOpenCodeSession>(session));
    }

    private sealed class FakeSession : IOpenCodeSession, IOpenCodeSessionCatalogSession
    {
        public string SessionId { get; } = "ses-runner";

        public string? Title => "Runner test";

        public OpenCodeSessionState State { get; private set; } = OpenCodeSessionState.Ready;

        public string StatusText { get; private set; } = "Ready";

        public bool IsBusy => State is OpenCodeSessionState.Initializing
            or OpenCodeSessionState.Running
            or OpenCodeSessionState.WaitingForApproval
            or OpenCodeSessionState.WaitingForTool
            or OpenCodeSessionState.Cancelling;

        public bool CanCancel => IsBusy;

        public string? LastError { get; private set; }

        public IReadOnlyList<OpenCodeMessage> Messages { get; } = Array.Empty<OpenCodeMessage>();

        public IReadOnlyList<OpenCodeToolActivity> ToolActivities { get; } = Array.Empty<OpenCodeToolActivity>();

        public OpenCodeApprovalRequest? PendingApproval { get; set; }

        public OpenCodeQuestionRequest? PendingQuestion { get; set; }

        public OpenCodeSessionCapabilities Capabilities { get; } = OpenCodeSessionCapabilities.Empty;

        public bool DisposeCalled { get; private set; }

        public event EventHandler<OpenCodeSessionChangedEventArgs>? Changed;

        public event EventHandler<OpenCodeSessionCatalogInvalidatedEventArgs>? SessionCatalogInvalidated;

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SubmitAsync(string text, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task CancelAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RetryLastTurnAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetModelAsync(OpenCodeModelSelection selection, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RespondToApprovalAsync(OpenCodeApprovalDecision decision, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RespondToQuestionAsync(OpenCodeQuestionResponse response, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RejectQuestionAsync(string requestId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<OpenCodeSessionCatalogItem>> ListSessionsAsync(
            OpenCodeSessionCatalogQuery? query = null,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<OpenCodeSessionCatalogItem>>(Array.Empty<OpenCodeSessionCatalogItem>());
        }

        public Task<OpenCodeSessionCatalogItem?> GetSessionAsync(string sessionId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<OpenCodeSessionCatalogItem?>(null);
        }

        public Task<IReadOnlyList<OpenCodeSessionReference>> ListChildSessionsAsync(string sessionId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<OpenCodeSessionReference>>(Array.Empty<OpenCodeSessionReference>());
        }

        public ValueTask DisposeAsync()
        {
            DisposeCalled = true;
            return ValueTask.CompletedTask;
        }

        public void SetState(OpenCodeSessionState state, string statusText, string? lastError = null)
        {
            State = state;
            StatusText = statusText;
            LastError = lastError;
        }

        public void RaiseChanged(OpenCodeSessionChangeKind kind)
        {
            Changed?.Invoke(this, new OpenCodeSessionChangedEventArgs(kind));
        }

        public void RaiseCatalogInvalidated(OpenCodeSessionCatalogInvalidatedEventArgs args)
        {
            SessionCatalogInvalidated?.Invoke(this, args);
        }
    }
}
