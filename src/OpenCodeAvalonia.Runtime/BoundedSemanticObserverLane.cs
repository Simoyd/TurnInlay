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
    private bool _stopped;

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
        _ = PublishCore(notification, waitForDequeue: false);
    }

    public Task PublishAndWaitForDequeueAsync(T notification)
    {
        return PublishCore(notification, waitForDequeue: true);
    }

    private Task PublishCore(T notification, bool waitForDequeue)
    {
        var release = false;
        var dequeued = waitForDequeue
            ? new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
            : null;
        lock (_sync)
        {
            if (_stopped)
            {
                dequeued?.TrySetResult();
                return dequeued?.Task ?? Task.CompletedTask;
            }

            var key = _keySelector(notification);
            if (_pending.Count >= _capacity)
            {
                for (var node = _pending.Last; node is not null; node = node.Previous)
                {
                    if (!string.Equals(node.Value.Key, key, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    node.Value.Notification = _merge(node.Value.Notification, notification);
                    if (dequeued is not null)
                    {
                        node.Value.Dequeued.Add(dequeued);
                    }
                    return dequeued?.Task ?? Task.CompletedTask;
                }

                if (_replaceWhenFullWithDifferentKey is not null
                    && !_replaceWhenFullWithDifferentKey(_pending.First!.Value.Notification, notification))
                {
                    dequeued?.TrySetResult();
                    return dequeued?.Task ?? Task.CompletedTask;
                }

                CompleteDequeued(_pending.First!.Value);
                _pending.RemoveFirst();
                _pending.AddLast(new PendingNotification(key, notification, dequeued));
                return dequeued?.Task ?? Task.CompletedTask;
            }

            _pending.AddLast(new PendingNotification(key, notification, dequeued));
            release = true;
        }

        if (release)
        {
            _signal.Release();
        }

        return dequeued?.Task ?? Task.CompletedTask;
    }

    public void Stop()
    {
        lock (_sync)
        {
            if (_stopped)
            {
                return;
            }

            _stopped = true;
            foreach (var pending in _pending)
            {
                CompleteDequeued(pending);
            }
            _pending.Clear();
        }

        _stop.Cancel();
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
                }

                CompleteDequeued(pending);

                try
                {
                    _dispatch(pending.Notification);
                }
                catch
                {
                }
            }
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
        }
    }

    private static void CompleteDequeued(PendingNotification pending)
    {
        foreach (var completion in pending.Dequeued)
        {
            completion.TrySetResult();
        }
    }

    private sealed class PendingNotification
    {
        public PendingNotification(string key, T notification, TaskCompletionSource? dequeued)
        {
            Key = key;
            Notification = notification;
            Dequeued = dequeued is null ? [] : [dequeued];
        }

        public string Key { get; }

        public T Notification { get; set; }

        public List<TaskCompletionSource> Dequeued { get; }
    }
}
