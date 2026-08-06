using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

public enum OpenCodeRuntimeSessionRunnerNotificationKind
{
    BusyBecameReady,
    BusyBecameFaultedOrErrored,
    PendingApproval,
    PendingQuestion,
    SessionCatalogInvalidated,
}

public sealed class OpenCodeRuntimeSessionRunnerNotificationEventArgs : EventArgs
{
    public OpenCodeRuntimeSessionRunnerNotificationEventArgs(
        OpenCodeRuntimeSessionRunnerNotificationKind kind,
        string? sessionId,
        string message)
    {
        Kind = kind;
        SessionId = sessionId;
        Message = message;
        TimestampUtc = DateTimeOffset.UtcNow;
    }

    public OpenCodeRuntimeSessionRunnerNotificationKind Kind { get; }

    public string? SessionId { get; }

    public string Message { get; }

    public DateTimeOffset TimestampUtc { get; }

    public string? Error { get; init; }

    public OpenCodeApprovalRequest? ApprovalRequest { get; init; }

    public OpenCodeQuestionRequest? QuestionRequest { get; init; }

    public OpenCodeSessionCatalogInvalidatedEventArgs? CatalogInvalidation { get; init; }
}

public sealed class OpenCodeRuntimeSessionRunner : IAsyncDisposable
{
    private readonly OpenCodeRuntimeConfiguration _configuration;
    private readonly string? _storageRoot;
    private readonly OpenCodePersistenceOptions? _persistenceOptions;
    private readonly Func<OpenCodeRuntimeConfiguration, string?, OpenCodePersistenceOptions?, CancellationToken, Task<IOpenCodeSession>> _sessionFactory;
    private readonly SemaphoreSlim _lifecycleLock = new(1, 1);
    private readonly object _sync = new();
    private readonly object _observerSync = new();
    private readonly List<NotificationObserverRegistration> _observers = [];
    private bool _observerRegistrationClosed;
    private IOpenCodeSession? _session;
    private bool _disposed;
    private bool _detached;
    private bool _busyCycleHadBusy;
    private bool _busyCycleHadErrorNotification;
    private string? _lastErrorNotificationKey;
    private string? _lastApprovalNotificationKey;
    private string? _lastQuestionNotificationKey;
    private string? _lastCatalogNotificationKey;

    public OpenCodeRuntimeSessionRunner(
        OpenCodeRuntimeConfiguration configuration,
        string? storageRoot = null,
        OpenCodePersistenceOptions? persistenceOptions = null)
        : this(configuration, storageRoot, persistenceOptions, OpenCodeRuntime.StartSessionAsync)
    {
    }

    internal OpenCodeRuntimeSessionRunner(
        OpenCodeRuntimeConfiguration configuration,
        string? storageRoot,
        OpenCodePersistenceOptions? persistenceOptions,
        Func<OpenCodeRuntimeConfiguration, string?, OpenCodePersistenceOptions?, CancellationToken, Task<IOpenCodeSession>> sessionFactory)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(sessionFactory);

        _configuration = configuration;
        _storageRoot = storageRoot;
        _persistenceOptions = persistenceOptions;
        _sessionFactory = sessionFactory;
    }

    public IOpenCodeSession? Session
    {
        get
        {
            lock (_sync)
            {
                return _session;
            }
        }
    }

    public bool IsStarted
    {
        get
        {
            lock (_sync)
            {
                return _session is not null && !_disposed;
            }
        }
    }

    public bool IsDetached
    {
        get
        {
            lock (_sync)
            {
                return _detached;
            }
        }
    }

    public event EventHandler<OpenCodeRuntimeSessionRunnerNotificationEventArgs>? NotificationRaised
    {
        add
        {
            if (value is null)
            {
                return;
            }

            lock (_observerSync)
            {
                if (_observerRegistrationClosed)
                {
                    return;
                }

                _observers.Add(new NotificationObserverRegistration(
                    value,
                    new BoundedSemanticObserverLane<OpenCodeRuntimeSessionRunnerNotificationEventArgs>(
                        32,
                        static notification => notification.Kind.ToString(),
                        static (_, next) => next,
                        args => value(this, args))));
            }
        }
        remove
        {
            if (value is null)
            {
                return;
            }

            NotificationObserverRegistration? removed = null;
            lock (_observerSync)
            {
                for (var index = _observers.Count - 1; index >= 0; index--)
                {
                    if (!Equals(_observers[index].Handler, value))
                    {
                        continue;
                    }

                    removed = _observers[index];
                    _observers.RemoveAt(index);
                    break;
                }
            }

            removed?.Lane.Stop();
        }
    }

    public async Task<IOpenCodeSession> StartAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        await _lifecycleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ThrowIfDisposed();
            if (_session is not null)
            {
                return _session;
            }

            var session = await _sessionFactory(_configuration, _storageRoot, _persistenceOptions, cancellationToken).ConfigureAwait(false);
            session.Changed += OnSessionChanged;
            if (session is IOpenCodeSessionCatalogSession catalogSession)
            {
                catalogSession.SessionCatalogInvalidated += OnSessionCatalogInvalidated;
            }

            lock (_sync)
            {
                _session = session;
                _busyCycleHadBusy = session.IsBusy;
            }

            return session;
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    public void Detach()
    {
        OpenCodeRuntimeSessionRunnerNotificationEventArgs[] notifications;
        lock (_sync)
        {
            ThrowIfDisposed();
            _detached = true;
            _busyCycleHadBusy = _session?.IsBusy ?? false;
            notifications = _session is null
                ? []
                : CollectDetachedNotificationsLocked(_session, OpenCodeSessionChangeKind.All);
        }

        RaiseNotifications(notifications);
    }

    public void Attach()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            _detached = false;
            ResetNotificationDedupeLocked();
            _busyCycleHadBusy = _session?.IsBusy ?? false;
        }
    }

    public async ValueTask DisposeAsync()
    {
        IOpenCodeSession? session;
        await _lifecycleLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            CompleteObservers();
            lock (_sync)
            {
                session = _session;
            }
        }
        finally
        {
            _lifecycleLock.Release();
        }

        if (session is not null)
        {
            session.Changed -= OnSessionChanged;
            if (session is IOpenCodeSessionCatalogSession catalogSession)
            {
                catalogSession.SessionCatalogInvalidated -= OnSessionCatalogInvalidated;
            }

            await session.DisposeAsync().ConfigureAwait(false);
        }

    }

    private void OnSessionChanged(object? sender, OpenCodeSessionChangedEventArgs args)
    {
        if (sender is not IOpenCodeSession session)
        {
            return;
        }

        OpenCodeRuntimeSessionRunnerNotificationEventArgs[] notifications;
        lock (_sync)
        {
            if (_disposed || !_detached || !ReferenceEquals(session, _session))
            {
                if (ReferenceEquals(session, _session))
                {
                    _busyCycleHadBusy = session.IsBusy;
                }

                return;
            }

            notifications = CollectDetachedNotificationsLocked(session, args.Kind);
        }

        RaiseNotifications(notifications);
    }

    private void OnSessionCatalogInvalidated(object? sender, OpenCodeSessionCatalogInvalidatedEventArgs args)
    {
        if (sender is not IOpenCodeSession session)
        {
            return;
        }

        OpenCodeRuntimeSessionRunnerNotificationEventArgs? notification = null;
        lock (_sync)
        {
            if (_disposed || !_detached || !ReferenceEquals(session, _session))
            {
                return;
            }

            var key = $"{args.Kind}|{args.SessionId}";
            if (!string.Equals(_lastCatalogNotificationKey, key, StringComparison.Ordinal))
            {
                _lastCatalogNotificationKey = key;
                notification = new OpenCodeRuntimeSessionRunnerNotificationEventArgs(
                    OpenCodeRuntimeSessionRunnerNotificationKind.SessionCatalogInvalidated,
                    session.SessionId,
                    string.IsNullOrWhiteSpace(args.SessionId)
                        ? "Session catalog changed while hidden."
                        : $"Session catalog changed for '{args.SessionId}' while hidden.")
                {
                    CatalogInvalidation = args,
                };
            }
        }

        if (notification is not null)
        {
            PublishNotification(notification);
        }
    }

    private OpenCodeRuntimeSessionRunnerNotificationEventArgs[] CollectDetachedNotificationsLocked(
        IOpenCodeSession session,
        OpenCodeSessionChangeKind changeKind)
    {
        var notifications = new List<OpenCodeRuntimeSessionRunnerNotificationEventArgs>();
        if (session.IsBusy)
        {
            if (!_busyCycleHadBusy)
            {
                _busyCycleHadErrorNotification = false;
                _lastErrorNotificationKey = null;
            }

            _busyCycleHadBusy = true;
        }

        var hasCurrentError = session.State == OpenCodeSessionState.Faulted
            || (changeKind.HasFlag(OpenCodeSessionChangeKind.Error) && !string.IsNullOrWhiteSpace(session.LastError));
        if (_busyCycleHadBusy
            && hasCurrentError)
        {
            var error = string.IsNullOrWhiteSpace(session.LastError) ? session.StatusText : session.LastError;
            var key = $"{session.State}|{error}";
            if (!string.Equals(_lastErrorNotificationKey, key, StringComparison.Ordinal))
            {
                _lastErrorNotificationKey = key;
                _busyCycleHadErrorNotification = true;
                notifications.Add(new OpenCodeRuntimeSessionRunnerNotificationEventArgs(
                    OpenCodeRuntimeSessionRunnerNotificationKind.BusyBecameFaultedOrErrored,
                    session.SessionId,
                    string.IsNullOrWhiteSpace(error)
                        ? "Hidden session encountered an error."
                        : $"Hidden session encountered an error: {error}")
                {
                    Error = error,
                });
            }

            if (!session.IsBusy)
            {
                _busyCycleHadBusy = false;
            }
        }
        else if (_busyCycleHadBusy && !session.IsBusy)
        {
            if (session.State == OpenCodeSessionState.Ready && !_busyCycleHadErrorNotification)
            {
                notifications.Add(new OpenCodeRuntimeSessionRunnerNotificationEventArgs(
                    OpenCodeRuntimeSessionRunnerNotificationKind.BusyBecameReady,
                    session.SessionId,
                    "Hidden session is ready."));
                _busyCycleHadBusy = false;
                _busyCycleHadErrorNotification = false;
                _lastErrorNotificationKey = null;
            }
            else
            {
                _busyCycleHadBusy = false;
                _busyCycleHadErrorNotification = false;
            }
        }

        if (changeKind.HasFlag(OpenCodeSessionChangeKind.Approval) || changeKind.HasFlag(OpenCodeSessionChangeKind.State))
        {
            AddApprovalNotificationIfNeeded(session, notifications);
        }

        if (changeKind.HasFlag(OpenCodeSessionChangeKind.Question) || changeKind.HasFlag(OpenCodeSessionChangeKind.State))
        {
            AddQuestionNotificationIfNeeded(session, notifications);
        }

        if (session.PendingApproval is null)
        {
            _lastApprovalNotificationKey = null;
        }

        if (session.PendingQuestion is null)
        {
            _lastQuestionNotificationKey = null;
        }

        return notifications.ToArray();
    }

    private void AddApprovalNotificationIfNeeded(
        IOpenCodeSession session,
        List<OpenCodeRuntimeSessionRunnerNotificationEventArgs> notifications)
    {
        if (session.PendingApproval is not { } approval)
        {
            return;
        }

        var key = approval.RequestId;
        if (string.Equals(_lastApprovalNotificationKey, key, StringComparison.Ordinal))
        {
            return;
        }

        _lastApprovalNotificationKey = key;
        notifications.Add(new OpenCodeRuntimeSessionRunnerNotificationEventArgs(
            OpenCodeRuntimeSessionRunnerNotificationKind.PendingApproval,
            session.SessionId,
            "Hidden session is waiting for approval.")
        {
            ApprovalRequest = approval,
        });
    }

    private void AddQuestionNotificationIfNeeded(
        IOpenCodeSession session,
        List<OpenCodeRuntimeSessionRunnerNotificationEventArgs> notifications)
    {
        if (session.PendingQuestion is not { } question)
        {
            return;
        }

        var key = question.RequestId;
        if (string.Equals(_lastQuestionNotificationKey, key, StringComparison.Ordinal))
        {
            return;
        }

        _lastQuestionNotificationKey = key;
        notifications.Add(new OpenCodeRuntimeSessionRunnerNotificationEventArgs(
            OpenCodeRuntimeSessionRunnerNotificationKind.PendingQuestion,
            session.SessionId,
            "Hidden session is waiting for a question response.")
        {
            QuestionRequest = question,
        });
    }

    private void RaiseNotifications(IEnumerable<OpenCodeRuntimeSessionRunnerNotificationEventArgs> notifications)
    {
        foreach (var notification in notifications)
        {
            PublishNotification(notification);
        }
    }

    private void PublishNotification(OpenCodeRuntimeSessionRunnerNotificationEventArgs args)
    {
        lock (_observerSync)
        {
            foreach (var registration in _observers)
            {
                registration.Lane.Publish(args);
            }
        }
    }

    private void CompleteObservers()
    {
        NotificationObserverRegistration[] snapshot;
        lock (_observerSync)
        {
            _observerRegistrationClosed = true;
            snapshot = _observers.ToArray();
            _observers.Clear();
        }

        foreach (var registration in snapshot)
        {
            registration.Lane.Complete();
        }
    }

    private sealed record NotificationObserverRegistration(
        EventHandler<OpenCodeRuntimeSessionRunnerNotificationEventArgs> Handler,
        BoundedSemanticObserverLane<OpenCodeRuntimeSessionRunnerNotificationEventArgs> Lane);

    private void ResetNotificationDedupeLocked()
    {
        _busyCycleHadBusy = false;
        _busyCycleHadErrorNotification = false;
        _lastErrorNotificationKey = null;
        _lastApprovalNotificationKey = null;
        _lastQuestionNotificationKey = null;
        _lastCatalogNotificationKey = null;
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(OpenCodeRuntimeSessionRunner));
        }
    }
}
