using TurnInlay.Core;

namespace TurnInlay.Runtime;

public enum TurnInlayRuntimeSessionRunnerNotificationKind
{
    BusyBecameReady,
    BusyBecameFaultedOrErrored,
    PendingApproval,
    PendingQuestion,
    SessionCatalogInvalidated,
}

public sealed class TurnInlayRuntimeSessionRunnerNotificationEventArgs : EventArgs
{
    public TurnInlayRuntimeSessionRunnerNotificationEventArgs(
        TurnInlayRuntimeSessionRunnerNotificationKind kind,
        string? sessionId,
        string message)
    {
        Kind = kind;
        SessionId = sessionId;
        Message = message;
        TimestampUtc = DateTimeOffset.UtcNow;
    }

    public TurnInlayRuntimeSessionRunnerNotificationKind Kind { get; }

    public string? SessionId { get; }

    public string Message { get; }

    public DateTimeOffset TimestampUtc { get; }

    public string? Error { get; init; }

    public TurnInlayApprovalRequest? ApprovalRequest { get; init; }

    public TurnInlayQuestionRequest? QuestionRequest { get; init; }

    public TurnInlaySessionCatalogInvalidatedEventArgs? CatalogInvalidation { get; init; }
}

public sealed class TurnInlayRuntimeSessionRunner : IAsyncDisposable
{
    private readonly TurnInlayRuntimeConfiguration _configuration;
    private readonly string? _storageRoot;
    private readonly TurnInlayPersistenceOptions? _persistenceOptions;
    private readonly Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions?, CancellationToken, Task<ITurnInlaySession>> _sessionFactory;
    private readonly SemaphoreSlim _lifecycleLock = new(1, 1);
    private readonly object _sync = new();
    private readonly object _observerSync = new();
    private readonly List<NotificationObserverRegistration> _observers = [];
    private bool _observerRegistrationClosed;
    private ITurnInlaySession? _session;
    private bool _disposed;
    private bool _detached;
    private bool _busyCycleHadBusy;
    private bool _busyCycleHadErrorNotification;
    private string? _lastErrorNotificationKey;
    private string? _lastApprovalNotificationKey;
    private string? _lastQuestionNotificationKey;
    private string? _lastCatalogNotificationKey;

    public TurnInlayRuntimeSessionRunner(
        TurnInlayRuntimeConfiguration configuration,
        string? storageRoot = null,
        TurnInlayPersistenceOptions? persistenceOptions = null)
        : this(configuration, storageRoot, persistenceOptions, TurnInlayRuntime.StartSessionAsync)
    {
    }

    internal TurnInlayRuntimeSessionRunner(
        TurnInlayRuntimeConfiguration configuration,
        string? storageRoot,
        TurnInlayPersistenceOptions? persistenceOptions,
        Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions?, CancellationToken, Task<ITurnInlaySession>> sessionFactory)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(sessionFactory);

        _configuration = configuration;
        _storageRoot = storageRoot;
        _persistenceOptions = persistenceOptions;
        _sessionFactory = sessionFactory;
    }

    public ITurnInlaySession? Session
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

    public event EventHandler<TurnInlayRuntimeSessionRunnerNotificationEventArgs>? NotificationRaised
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
                    new BoundedSemanticObserverLane<TurnInlayRuntimeSessionRunnerNotificationEventArgs>(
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

    public async Task<ITurnInlaySession> StartAsync(CancellationToken cancellationToken = default)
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
            if (session is ITurnInlaySessionCatalogSession catalogSession)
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
        TurnInlayRuntimeSessionRunnerNotificationEventArgs[] notifications;
        lock (_sync)
        {
            ThrowIfDisposed();
            _detached = true;
            _busyCycleHadBusy = _session?.IsBusy ?? false;
            notifications = _session is null
                ? []
                : CollectDetachedNotificationsLocked(_session, TurnInlaySessionChangeKind.All);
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
        ITurnInlaySession? session;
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
            if (session is ITurnInlaySessionCatalogSession catalogSession)
            {
                catalogSession.SessionCatalogInvalidated -= OnSessionCatalogInvalidated;
            }

            await session.DisposeAsync().ConfigureAwait(false);
        }

    }

    private void OnSessionChanged(object? sender, TurnInlaySessionChangedEventArgs args)
    {
        if (sender is not ITurnInlaySession session)
        {
            return;
        }

        TurnInlayRuntimeSessionRunnerNotificationEventArgs[] notifications;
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

    private void OnSessionCatalogInvalidated(object? sender, TurnInlaySessionCatalogInvalidatedEventArgs args)
    {
        if (sender is not ITurnInlaySession session)
        {
            return;
        }

        TurnInlayRuntimeSessionRunnerNotificationEventArgs? notification = null;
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
                notification = new TurnInlayRuntimeSessionRunnerNotificationEventArgs(
                    TurnInlayRuntimeSessionRunnerNotificationKind.SessionCatalogInvalidated,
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

    private TurnInlayRuntimeSessionRunnerNotificationEventArgs[] CollectDetachedNotificationsLocked(
        ITurnInlaySession session,
        TurnInlaySessionChangeKind changeKind)
    {
        var notifications = new List<TurnInlayRuntimeSessionRunnerNotificationEventArgs>();
        if (session.IsBusy)
        {
            if (!_busyCycleHadBusy)
            {
                _busyCycleHadErrorNotification = false;
                _lastErrorNotificationKey = null;
            }

            _busyCycleHadBusy = true;
        }

        var hasCurrentError = session.State == TurnInlaySessionState.Faulted
            || (changeKind.HasFlag(TurnInlaySessionChangeKind.Error) && !string.IsNullOrWhiteSpace(session.LastError));
        if (_busyCycleHadBusy
            && hasCurrentError)
        {
            var error = string.IsNullOrWhiteSpace(session.LastError) ? session.StatusText : session.LastError;
            var key = $"{session.State}|{error}";
            if (!string.Equals(_lastErrorNotificationKey, key, StringComparison.Ordinal))
            {
                _lastErrorNotificationKey = key;
                _busyCycleHadErrorNotification = true;
                notifications.Add(new TurnInlayRuntimeSessionRunnerNotificationEventArgs(
                    TurnInlayRuntimeSessionRunnerNotificationKind.BusyBecameFaultedOrErrored,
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
            if (session.State == TurnInlaySessionState.Ready && !_busyCycleHadErrorNotification)
            {
                notifications.Add(new TurnInlayRuntimeSessionRunnerNotificationEventArgs(
                    TurnInlayRuntimeSessionRunnerNotificationKind.BusyBecameReady,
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

        if (changeKind.HasFlag(TurnInlaySessionChangeKind.Approval) || changeKind.HasFlag(TurnInlaySessionChangeKind.State))
        {
            AddApprovalNotificationIfNeeded(session, notifications);
        }

        if (changeKind.HasFlag(TurnInlaySessionChangeKind.Question) || changeKind.HasFlag(TurnInlaySessionChangeKind.State))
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
        ITurnInlaySession session,
        List<TurnInlayRuntimeSessionRunnerNotificationEventArgs> notifications)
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
        notifications.Add(new TurnInlayRuntimeSessionRunnerNotificationEventArgs(
            TurnInlayRuntimeSessionRunnerNotificationKind.PendingApproval,
            session.SessionId,
            "Hidden session is waiting for approval.")
        {
            ApprovalRequest = approval,
        });
    }

    private void AddQuestionNotificationIfNeeded(
        ITurnInlaySession session,
        List<TurnInlayRuntimeSessionRunnerNotificationEventArgs> notifications)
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
        notifications.Add(new TurnInlayRuntimeSessionRunnerNotificationEventArgs(
            TurnInlayRuntimeSessionRunnerNotificationKind.PendingQuestion,
            session.SessionId,
            "Hidden session is waiting for a question response.")
        {
            QuestionRequest = question,
        });
    }

    private void RaiseNotifications(IEnumerable<TurnInlayRuntimeSessionRunnerNotificationEventArgs> notifications)
    {
        foreach (var notification in notifications)
        {
            PublishNotification(notification);
        }
    }

    private void PublishNotification(TurnInlayRuntimeSessionRunnerNotificationEventArgs args)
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
        EventHandler<TurnInlayRuntimeSessionRunnerNotificationEventArgs> Handler,
        BoundedSemanticObserverLane<TurnInlayRuntimeSessionRunnerNotificationEventArgs> Lane);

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
            throw new ObjectDisposedException(nameof(TurnInlayRuntimeSessionRunner));
        }
    }
}
