using TurnInlay.Core;
using TurnInlay.Runtime;

namespace TurnInlay.Runtime.Tests;

public sealed class TurnInlayRuntimeSessionRunnerTests
{
    [Fact]
    public async Task RunnerStartUsesConfiguredSessionFactoryAndExposesOwnedSession()
    {
        var configuration = new TurnInlayRuntimeConfiguration
        {
            WorkspacePath = Path.GetTempPath(),
            CreateSessionOnStart = false,
        };
        var persistenceOptions = TurnInlayPersistenceOptions.Disabled;
        var expectedSession = new FakeSession();
        var factoryCalls = 0;
        var runner = new TurnInlayRuntimeSessionRunner(
            configuration,
            storageRoot: "runner-storage",
            persistenceOptions,
            (actualConfiguration, actualStorageRoot, actualPersistenceOptions, _) =>
            {
                factoryCalls++;
                Assert.Same(configuration, actualConfiguration);
                Assert.Equal("runner-storage", actualStorageRoot);
                Assert.Same(persistenceOptions, actualPersistenceOptions);
                return Task.FromResult<ITurnInlaySession>(expectedSession);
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
        var notifications = new System.Collections.Concurrent.ConcurrentQueue<TurnInlayRuntimeSessionRunnerNotificationEventArgs>();
        runner.NotificationRaised += (_, args) => notifications.Enqueue(args);
        await runner.StartAsync();

        session.SetState(TurnInlaySessionState.Running, "Running");
        runner.Detach();
        session.RaiseChanged(TurnInlaySessionChangeKind.State);

        Assert.Empty(notifications);

        session.SetState(TurnInlaySessionState.Ready, "Ready");
        session.RaiseChanged(TurnInlaySessionChangeKind.State);
        session.RaiseChanged(TurnInlaySessionChangeKind.State);

        await WaitUntilAsync(() => notifications.Count == 1, TimeSpan.FromSeconds(3));

        var notification = Assert.Single(notifications);
        Assert.Equal(TurnInlayRuntimeSessionRunnerNotificationKind.BusyBecameReady, notification.Kind);
        Assert.Equal(session.SessionId, notification.SessionId);

        runner.Attach();
        session.SetState(TurnInlaySessionState.Running, "Running again");
        session.RaiseChanged(TurnInlaySessionChangeKind.State);
        session.SetState(TurnInlaySessionState.Ready, "Ready again");
        session.RaiseChanged(TurnInlaySessionChangeKind.State);

        Assert.Single(notifications);
    }

    [Fact]
    public async Task HiddenBusyToFaultedOrErrorNotificationIsDeduplicatedByError()
    {
        var session = new FakeSession();
        await using var runner = CreateStartedRunner(session);
        var notifications = new System.Collections.Concurrent.ConcurrentQueue<TurnInlayRuntimeSessionRunnerNotificationEventArgs>();
        runner.NotificationRaised += (_, args) => notifications.Enqueue(args);
        await runner.StartAsync();

        session.SetState(TurnInlaySessionState.Running, "Running");
        runner.Detach();
        session.RaiseChanged(TurnInlaySessionChangeKind.State);
        session.SetState(TurnInlaySessionState.Faulted, "Provider failed", "Provider failed");
        session.RaiseChanged(TurnInlaySessionChangeKind.Error | TurnInlaySessionChangeKind.State);
        session.RaiseChanged(TurnInlaySessionChangeKind.Error | TurnInlaySessionChangeKind.State);

        await WaitUntilAsync(() => notifications.Count == 1, TimeSpan.FromSeconds(3));

        var notification = Assert.Single(notifications);
        Assert.Equal(TurnInlayRuntimeSessionRunnerNotificationKind.BusyBecameFaultedOrErrored, notification.Kind);
        Assert.Equal("Provider failed", notification.Error);
    }

    [Fact]
    public async Task HiddenBusyToFaultedOrErrorNotificationAllowsSameErrorInSeparateBusyCycles()
    {
        var session = new FakeSession();
        await using var runner = CreateStartedRunner(session);
        var notifications = new System.Collections.Concurrent.ConcurrentQueue<TurnInlayRuntimeSessionRunnerNotificationEventArgs>();
        runner.NotificationRaised += (_, args) => notifications.Enqueue(args);
        await runner.StartAsync();

        session.SetState(TurnInlaySessionState.Running, "Running");
        runner.Detach();
        session.RaiseChanged(TurnInlaySessionChangeKind.State);
        session.SetState(TurnInlaySessionState.Faulted, "Provider failed", "Provider failed");
        session.RaiseChanged(TurnInlaySessionChangeKind.Error | TurnInlaySessionChangeKind.State);
        session.RaiseChanged(TurnInlaySessionChangeKind.Error | TurnInlaySessionChangeKind.State);

        session.SetState(TurnInlaySessionState.Running, "Running retry");
        session.RaiseChanged(TurnInlaySessionChangeKind.State);
        session.SetState(TurnInlaySessionState.Faulted, "Provider failed", "Provider failed");
        session.RaiseChanged(TurnInlaySessionChangeKind.Error | TurnInlaySessionChangeKind.State);
        session.RaiseChanged(TurnInlaySessionChangeKind.Error | TurnInlaySessionChangeKind.State);

        await WaitUntilAsync(() => notifications.Count == 2, TimeSpan.FromSeconds(3));

        var errorNotifications = notifications
            .Where(notification => notification.Kind == TurnInlayRuntimeSessionRunnerNotificationKind.BusyBecameFaultedOrErrored)
            .ToArray();
        Assert.Equal(2, errorNotifications.Length);
        Assert.All(errorNotifications, notification => Assert.Equal("Provider failed", notification.Error));
    }

    [Fact]
    public async Task HiddenPendingApprovalAndQuestionNotificationsAreDeduplicated()
    {
        var session = new FakeSession();
        await using var runner = CreateStartedRunner(session);
        var notifications = new System.Collections.Concurrent.ConcurrentQueue<TurnInlayRuntimeSessionRunnerNotificationEventArgs>();
        runner.NotificationRaised += (_, args) => notifications.Enqueue(args);
        await runner.StartAsync();
        runner.Detach();

        session.PendingApproval = new TurnInlayApprovalRequest(
            "approval-1",
            session.SessionId,
            "tool.execute",
            Array.Empty<string>(),
            null,
            null,
            new Dictionary<string, string>());
        session.RaiseChanged(TurnInlaySessionChangeKind.Approval | TurnInlaySessionChangeKind.State);
        session.RaiseChanged(TurnInlaySessionChangeKind.Approval | TurnInlaySessionChangeKind.State);

        session.PendingQuestion = new TurnInlayQuestionRequest(
            "question-1",
            session.SessionId,
            Array.Empty<TurnInlayQuestionPrompt>(),
            null,
            null);
        session.RaiseChanged(TurnInlaySessionChangeKind.Question | TurnInlaySessionChangeKind.State);
        session.RaiseChanged(TurnInlaySessionChangeKind.Question | TurnInlaySessionChangeKind.State);

        await WaitUntilAsync(() => notifications.Count == 2, TimeSpan.FromSeconds(3));

        Assert.Equal(
            [
                TurnInlayRuntimeSessionRunnerNotificationKind.PendingApproval,
                TurnInlayRuntimeSessionRunnerNotificationKind.PendingQuestion,
            ],
            notifications.Select(notification => notification.Kind).ToArray());
        var notificationArray = notifications.ToArray();
        Assert.Same(session.PendingApproval, notificationArray[0].ApprovalRequest);
        Assert.Same(session.PendingQuestion, notificationArray[1].QuestionRequest);
    }

    [Fact]
    public async Task HiddenCatalogInvalidationNotificationIsDeduplicatedWhileDetached()
    {
        var session = new FakeSession();
        await using var runner = CreateStartedRunner(session);
        var notifications = new System.Collections.Concurrent.ConcurrentQueue<TurnInlayRuntimeSessionRunnerNotificationEventArgs>();
        runner.NotificationRaised += (_, args) => notifications.Enqueue(args);
        await runner.StartAsync();

        session.RaiseCatalogInvalidated(new TurnInlaySessionCatalogInvalidatedEventArgs(
            TurnInlaySessionCatalogInvalidationKind.SessionsChanged,
            "ses-hidden"));
        Assert.Empty(notifications);

        runner.Detach();
        var invalidation = new TurnInlaySessionCatalogInvalidatedEventArgs(
            TurnInlaySessionCatalogInvalidationKind.SessionsChanged,
            "ses-hidden");
        session.RaiseCatalogInvalidated(invalidation);
        session.RaiseCatalogInvalidated(invalidation);

        await WaitUntilAsync(() => notifications.Count == 1, TimeSpan.FromSeconds(3));

        var notification = Assert.Single(notifications);
        Assert.Equal(TurnInlayRuntimeSessionRunnerNotificationKind.SessionCatalogInvalidated, notification.Kind);
        Assert.Same(invalidation, notification.CatalogInvalidation);
    }

    [Fact]
    public async Task ThrowingNotificationObserverDoesNotSuppressLaterObserver()
    {
        var session = new FakeSession();
        await using var runner = CreateStartedRunner(session);
        var observed = new TaskCompletionSource<TurnInlayRuntimeSessionRunnerNotificationEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        runner.NotificationRaised += (_, _) => throw new InvalidOperationException("observer failure");
        runner.NotificationRaised += (_, args) => observed.TrySetResult(args);
        await runner.StartAsync();

        session.SetState(TurnInlaySessionState.Running, "Running");
        runner.Detach();
        session.RaiseChanged(TurnInlaySessionChangeKind.State);
        session.SetState(TurnInlaySessionState.Ready, "Ready");
        session.RaiseChanged(TurnInlaySessionChangeKind.State);

        var notification = await observed.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(TurnInlayRuntimeSessionRunnerNotificationKind.BusyBecameReady, notification.Kind);
    }

    [Fact]
    public async Task BlockedNotificationObserverDoesNotBlockSessionStateProducerOrDispose()
    {
        var session = new FakeSession();
        var runner = CreateStartedRunner(session);
        var observerEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseObserver = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var siblingObserved = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        runner.NotificationRaised += (_, _) =>
        {
            observerEntered.TrySetResult();
            releaseObserver.Task.GetAwaiter().GetResult();
        };
        runner.NotificationRaised += (_, _) => siblingObserved.TrySetResult();
        await runner.StartAsync();

        try
        {
            session.SetState(TurnInlaySessionState.Running, "Running");
            runner.Detach();
            session.RaiseChanged(TurnInlaySessionChangeKind.State);
            session.SetState(TurnInlaySessionState.Ready, "Ready");
            session.RaiseChanged(TurnInlaySessionChangeKind.State);
            await observerEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            await siblingObserved.Task.WaitAsync(TimeSpan.FromSeconds(3));

            await Task.Run(() =>
            {
                session.SetState(TurnInlaySessionState.Running, "Running again");
                session.RaiseChanged(TurnInlaySessionChangeKind.State);
                session.SetState(TurnInlaySessionState.Ready, "Ready again");
                session.RaiseChanged(TurnInlaySessionChangeKind.State);
            }).WaitAsync(TimeSpan.FromSeconds(1));
            await runner.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(1));
            Assert.False(runner.IsStarted);
        }
        finally
        {
            releaseObserver.TrySetResult();
            await runner.DisposeAsync();
        }
    }

    private static TurnInlayRuntimeSessionRunner CreateStartedRunner(FakeSession session)
    {
        return new TurnInlayRuntimeSessionRunner(
            new TurnInlayRuntimeConfiguration { WorkspacePath = Path.GetTempPath() },
            null,
            null,
            (_, _, _, _) => Task.FromResult<ITurnInlaySession>(session));
    }

    private static async Task WaitUntilAsync(Func<bool> predicate, TimeSpan timeout)
    {
        using var cts = new CancellationTokenSource(timeout);
        while (!predicate())
        {
            await Task.Delay(10, cts.Token);
        }
    }

    private sealed class FakeSession : ITurnInlaySession, ITurnInlaySessionCatalogSession
    {
        public TurnInlayTranscriptInput CaptureTranscriptInput() => new(SessionId, Messages, State, Capabilities);
        public string SessionId { get; } = "ses-runner";
        public string? ExecutionDirectory => null;

        public string? Title => "Runner test";

        public TurnInlaySessionState State { get; private set; } = TurnInlaySessionState.Ready;

        public string StatusText { get; private set; } = "Ready";

        public bool IsBusy => State is TurnInlaySessionState.Initializing
            or TurnInlaySessionState.Running
            or TurnInlaySessionState.WaitingForApproval
            or TurnInlaySessionState.WaitingForTool
            or TurnInlaySessionState.Cancelling;

        public bool CanCancel => IsBusy;

        public string? LastError { get; private set; }

        public IReadOnlyList<TurnInlayMessage> Messages { get; } = Array.Empty<TurnInlayMessage>();

        public IReadOnlyList<TurnInlayToolActivity> ToolActivities { get; } = Array.Empty<TurnInlayToolActivity>();

        public TurnInlayApprovalRequest? PendingApproval { get; set; }

        public TurnInlayQuestionRequest? PendingQuestion { get; set; }

        public TurnInlaySessionCapabilities Capabilities { get; } = TurnInlaySessionCapabilities.Empty;

        public bool DisposeCalled { get; private set; }

        public event EventHandler<TurnInlaySessionChangedEventArgs>? Changed;

        public event EventHandler<TurnInlaySessionCatalogInvalidatedEventArgs>? SessionCatalogInvalidated;

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SubmitAsync(string text, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task CancelAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RetryLastTurnAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetModelAsync(TurnInlayModelSelection selection, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RespondToApprovalAsync(TurnInlayApprovalDecision decision, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RespondToQuestionAsync(TurnInlayQuestionResponse response, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RejectQuestionAsync(string requestId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<TurnInlaySessionCatalogItem>> ListSessionsAsync(
            TurnInlaySessionCatalogQuery? query = null,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<TurnInlaySessionCatalogItem>>(Array.Empty<TurnInlaySessionCatalogItem>());
        }

        public Task<TurnInlaySessionCatalogItem?> GetSessionAsync(string sessionId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<TurnInlaySessionCatalogItem?>(null);
        }

        public Task<IReadOnlyList<TurnInlaySessionReference>> ListChildSessionsAsync(string sessionId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<TurnInlaySessionReference>>(Array.Empty<TurnInlaySessionReference>());
        }

        public ValueTask DisposeAsync()
        {
            DisposeCalled = true;
            return ValueTask.CompletedTask;
        }

        public void SetState(TurnInlaySessionState state, string statusText, string? lastError = null)
        {
            State = state;
            StatusText = statusText;
            LastError = lastError;
        }

        public void RaiseChanged(TurnInlaySessionChangeKind kind)
        {
            Changed?.Invoke(this, new TurnInlaySessionChangedEventArgs(kind));
        }

        public void RaiseCatalogInvalidated(TurnInlaySessionCatalogInvalidatedEventArgs args)
        {
            SessionCatalogInvalidated?.Invoke(this, args);
        }
    }
}
