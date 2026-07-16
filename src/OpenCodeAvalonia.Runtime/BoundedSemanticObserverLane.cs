namespace OpenCodeAvalonia.Runtime;

internal sealed class BoundedSemanticObserverLane<T>
{
    private readonly object _sync = new();
    private readonly int _capacity;
    private readonly Func<T, string> _keySelector;
    private readonly Func<T, T, T> _merge;
    private readonly Action<T> _dispatch;
    private readonly LinkedList<PendingNotification> _pending = new();
    private readonly SemaphoreSlim _signal = new(0);
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _worker;
    private bool _stopped;

    public BoundedSemanticObserverLane(
        int capacity,
        Func<T, string> keySelector,
        Func<T, T, T> merge,
        Action<T> dispatch)
    {
        if (capacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity));
        }

        _capacity = capacity;
        _keySelector = keySelector;
        _merge = merge;
        _dispatch = dispatch;
        _worker = Task.Run(RunAsync);
        _ = _worker.ContinueWith(
            static task => _ = task.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    public void Publish(T notification)
    {
        var release = false;
        lock (_sync)
        {
            if (_stopped)
            {
                return;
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

                    node.Value = new PendingNotification(key, _merge(node.Value.Notification, notification));
                    return;
                }

                _pending.RemoveFirst();
                _pending.AddLast(new PendingNotification(key, notification));
                return;
            }

            _pending.AddLast(new PendingNotification(key, notification));
            release = true;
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

            _stopped = true;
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
                T notification;
                lock (_sync)
                {
                    if (_pending.First is not { } first)
                    {
                        continue;
                    }

                    notification = first.Value.Notification;
                    _pending.RemoveFirst();
                }

                try
                {
                    _dispatch(notification);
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

    private readonly record struct PendingNotification(string Key, T Notification);
}
