using System.Diagnostics;

namespace OpenCodeAvalonia.Runtime.Tests;

internal sealed class TestAggregateDeadline : IDisposable
{
    private readonly string _operation;
    private readonly TimeSpan _limit;
    private readonly Stopwatch _elapsed = Stopwatch.StartNew();
    private readonly CancellationTokenSource _cancellation = new();
    private string _stage;

    public TestAggregateDeadline(string operation, TimeSpan limit)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operation);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(limit, TimeSpan.Zero);
        _operation = operation;
        _stage = operation;
        _limit = limit;
        _cancellation.CancelAfter(limit);
    }

    public CancellationToken Token => _cancellation.Token;

    public TimeSpan Remaining(string stage, TimeSpan operationLimit)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stage);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(operationLimit, TimeSpan.Zero);
        _stage = stage;
        var remaining = _limit - _elapsed.Elapsed;
        if (remaining <= TimeSpan.Zero || _cancellation.IsCancellationRequested)
        {
            throw CreateTimeout();
        }

        return remaining < operationLimit ? remaining : operationLimit;
    }

    public async Task RunStageAsync(string stage, Func<CancellationToken, Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        _stage = stage;
        try
        {
            await action(Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception) when (_cancellation.IsCancellationRequested)
        {
            throw CreateTimeout(exception);
        }
        catch (TimeoutException exception)
        {
            // A stage capped to Remaining can win the same deadline race before the CTS callback runs.
            throw CreateTimeout(exception);
        }
    }

    public TimeoutException CreateTimeout(Exception? innerException = null)
    {
        return new TimeoutException(
            $"{_operation} exceeded its aggregate deadline {_limit} during stage '{_stage}' after {_elapsed.Elapsed}.",
            innerException);
    }

    public void Dispose()
    {
        _cancellation.Dispose();
    }
}
