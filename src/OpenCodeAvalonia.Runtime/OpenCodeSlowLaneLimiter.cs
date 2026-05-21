namespace OpenCodeAvalonia.Runtime;

internal sealed class OpenCodeSlowLaneLimiter
{
    internal const int DefaultLimit = 2;

    private readonly SemaphoreSlim _semaphore;
    private readonly object _sync = new();
    private int _queuedCount;
    private int _inFlightCount;

    public OpenCodeSlowLaneLimiter(int limit = DefaultLimit)
    {
        if (limit <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(limit), "Slow-lane limit must be greater than zero.");
        }

        Limit = limit;
        _semaphore = new SemaphoreSlim(limit, limit);
    }

    public int Limit { get; }

    public async Task<Lease> AcquireAsync(CancellationToken cancellationToken)
    {
        int queuedBeforeWait;
        lock (_sync)
        {
            _queuedCount++;
            queuedBeforeWait = _queuedCount;
        }

        try
        {
            await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            lock (_sync)
            {
                _queuedCount = Math.Max(0, _queuedCount - 1);
            }

            throw;
        }

        int inFlightAfterAcquire;
        int queuedAfterAcquire;
        lock (_sync)
        {
            _queuedCount = Math.Max(0, _queuedCount - 1);
            _inFlightCount++;
            queuedAfterAcquire = _queuedCount;
            inFlightAfterAcquire = _inFlightCount;
        }

        return new Lease(this, queuedBeforeWait, queuedAfterAcquire, inFlightAfterAcquire);
    }

    private void Release()
    {
        lock (_sync)
        {
            _inFlightCount = Math.Max(0, _inFlightCount - 1);
        }

        _semaphore.Release();
    }

    internal readonly struct Lease : IDisposable
    {
        private readonly OpenCodeSlowLaneLimiter? _owner;

        internal Lease(
            OpenCodeSlowLaneLimiter owner,
            int queuedBeforeWait,
            int queuedAfterAcquire,
            int inFlightAfterAcquire)
        {
            _owner = owner;
            QueuedBeforeWait = queuedBeforeWait;
            QueuedAfterAcquire = queuedAfterAcquire;
            InFlightAfterAcquire = inFlightAfterAcquire;
            Limit = owner.Limit;
        }

        public int QueuedBeforeWait { get; }

        public int QueuedAfterAcquire { get; }

        public int InFlightAfterAcquire { get; }

        public int Limit { get; }

        public void Dispose()
        {
            _owner?.Release();
        }
    }
}
