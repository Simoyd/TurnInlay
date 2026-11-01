namespace OpenCodeAvalonia.Runtime;

internal sealed class BoundedSemanticObserverLane<T>
{
    private readonly object _sync = new();
    private readonly int _capacity;
    private readonly Func<T, string> _keySelector;
    private readonly Func<T, T, T> _merge;
    private readonly Action<T> _dispatch;
    private readonly Func<T, T, bool>? _replaceWhenFullWithDifferentKey;
    private readonly LinkedList<PendingNotification> _pending = new();
    private readonly SemaphoreSlim _signal = new(0);
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _worker;
    private bool _admissionClosed;
    private bool _stopped;
    private int _reservations;

    public BoundedSemanticObserverLane(
        int capacity,
        Func<T, string> keySelector,
        Func<T, T, T> merge,
        Action<T> dispatch,
        Func<T, T, bool>? replaceWhenFullWithDifferentKey = null)
    {
        if (capacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity));
        }

        _capacity = capacity;
        _keySelector = keySelector;
        _merge = merge;
        _dispatch = dispatch;
        _replaceWhenFullWithDifferentKey = replaceWhenFullWithDifferentKey;
        _worker = Task.Run(RunAsync);
        _ = _worker.ContinueWith(
            static task => _ = task.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    public void Publish(T notification)
    {
        PublishCore(notification);
    }

    public AfterDequeueReservation? PublishAndReserveAfterDequeue(T notification)
    {
        Task dequeued;
        var release = false;
        lock (_sync)
        {
            if (_admissionClosed || _stopped)
            {
                return null;
            }

            _reservations++;
            var pending = EnqueueLocked(notification, out release);
            dequeued = pending?.GetDequeueReadiness() ?? Task.CompletedTask;
        }

        if (release)
        {
            _signal.Release();
        }

        return new AfterDequeueReservation(this, dequeued);
    }

    public AfterDequeueReservation? ReserveAfterPendingDequeue()
    {
        lock (_sync)
        {
            if (_admissionClosed || _stopped)
            {
                return null;
            }

            _reservations++;
            return new AfterDequeueReservation(this,
                _pending.Last?.Value.GetDequeueReadiness() ?? Task.CompletedTask);
        }
    }

    private void PublishCore(T notification)
    {
        var release = false;
        lock (_sync)
        {
            if (_admissionClosed || _stopped)
            {
                return;
            }

            EnqueueLocked(notification, out release);
        }

        if (release)
        {
            _signal.Release();
        }
    }

    public void Stop()
    {
        lock (_sync)
        {
            if (_stopped)
            {
                return;
            }

            _admissionClosed = true;
            _stopped = true;
            foreach (var pending in _pending)
            {
                CompleteDequeued(pending);
            }
            _pending.Clear();
        }

        _stop.Cancel();
    }

    public void Complete()
    {
        var stopNow = false;
        lock (_sync)
        {
            if (_admissionClosed || _stopped)
            {
                return;
            }

            _admissionClosed = true;
            stopNow = _pending.Count == 0 && _reservations == 0;
        }

        if (stopNow)
        {
            _stop.Cancel();
        }
    }

    private async Task RunAsync()
    {
        try
        {
            while (true)
            {
                await _signal.WaitAsync(_stop.Token).ConfigureAwait(false);
                PendingNotification pending;
                lock (_sync)
                {
                    if (_pending.First is not { } first)
                    {
                        continue;
                    }

                    pending = first.Value;
                    _pending.RemoveFirst();
                    CompleteDequeued(pending);
                }

                try
                {
                    _dispatch(pending.Notification);
                }
                catch
                {
                }

                lock (_sync)
                {
                    if (_admissionClosed && _pending.Count == 0 && _reservations == 0)
                    {
                        _stopped = true;
                        return;
                    }
                }
            }
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
        }
    }

    private PendingNotification? EnqueueLocked(T notification, out bool release)
    {
        release = false;
        var key = _keySelector(notification);
        if (_pending.Count >= _capacity)
        {
            for (var node = _pending.Last; node is not null; node = node.Previous)
            {
                if (node.Value.IsReserved || !string.Equals(node.Value.Key, key, StringComparison.Ordinal))
                {
                    continue;
                }

                node.Value.Notification = _merge(node.Value.Notification, notification);
                return node.Value;
            }

            // Reserved suffixes are genuine accepted obligations, not ordinary
            // capacity slots. Neither merge nor eviction may erase them.
            var replaceable = _pending.First;
            while (replaceable is not null && replaceable.Value.IsReserved)
            {
                replaceable = replaceable.Next;
            }
            if (replaceable is not null)
            {
                if (_replaceWhenFullWithDifferentKey is not null
                    && !_replaceWhenFullWithDifferentKey(replaceable.Value.Notification, notification))
                {
                    return null;
                }
                CompleteDequeued(replaceable.Value);
                _pending.Remove(replaceable);
                var replacement = new PendingNotification(key, notification);
                _pending.AddLast(replacement);
                return replacement;
            }
        }

        var pending = new PendingNotification(key, notification);
        _pending.AddLast(pending);
        release = true;
        return pending;
    }

    private void FulfillReservation(T notification)
    {
        var release = false;
        var stopNow = false;
        lock (_sync)
        {
            if (_reservations > 0)
            {
                _reservations--;
            }

            if (_stopped)
            {
                return;
            }

            _pending.AddLast(new PendingNotification(
                _keySelector(notification),
                notification,
                isReserved: true));
            release = true;
            stopNow = _admissionClosed && _pending.Count == 0 && _reservations == 0;
        }

        if (release)
        {
            _signal.Release();
        }
        if (stopNow)
        {
            _stop.Cancel();
        }
    }

    private void ReleaseReservation()
    {
        var stopNow = false;
        lock (_sync)
        {
            if (_reservations > 0)
            {
                _reservations--;
            }
            stopNow = _admissionClosed && _pending.Count == 0 && _reservations == 0;
        }

        if (stopNow)
        {
            _stop.Cancel();
        }
    }

    private static void CompleteDequeued(PendingNotification pending)
    {
        pending.Dequeued?.TrySetResult();
    }

    private sealed class PendingNotification
    {
        public PendingNotification(string key, T notification, bool isReserved = false)
        {
            Key = key;
            Notification = notification;
            IsReserved = isReserved;
        }

        public string Key { get; }

        public T Notification { get; set; }

        public bool IsReserved { get; }

        public TaskCompletionSource? Dequeued { get; private set; }

        public Task GetDequeueReadiness() =>
            (Dequeued ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
    }

    internal sealed class AfterDequeueReservation
    {
        private readonly BoundedSemanticObserverLane<T> _owner;
        private int _settled;

        internal AfterDequeueReservation(BoundedSemanticObserverLane<T> owner, Task dequeued)
        {
            _owner = owner;
            Dequeued = dequeued;
        }

        public Task Dequeued { get; }

        public void Fulfill(T notification)
        {
            if (Interlocked.Exchange(ref _settled, 1) == 0)
            {
                _owner.FulfillReservation(notification);
            }
        }

        public void Release()
        {
            if (Interlocked.Exchange(ref _settled, 1) == 0)
            {
                _owner.ReleaseReservation();
            }
        }
    }
}
