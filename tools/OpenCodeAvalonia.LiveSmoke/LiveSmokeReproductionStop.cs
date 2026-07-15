namespace OpenCodeAvalonia.LiveSmoke;

internal static class LiveSmokeReproductionStop
{
    internal static readonly TimeSpan AbortTimeout = TimeSpan.FromSeconds(2);
    internal static readonly TimeSpan CleanupStepTimeout = TimeSpan.FromSeconds(5);

    internal static async Task<bool> TryAbortAsync(
        Func<CancellationToken, Task> abort,
        CancellationToken cancellationToken,
        TimeSpan? timeout = null)
    {
        using var abortCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        abortCts.CancelAfter(timeout ?? AbortTimeout);
        Task? abortTask = null;
        try
        {
            abortTask = abort(abortCts.Token);
            await abortTask.WaitAsync(abortCts.Token);
            return true;
        }
        catch
        {
            if (abortTask is { IsCompleted: false })
            {
                _ = ObserveLateCompletionAsync(abortTask);
            }

            return false;
        }
    }

    internal static async Task<IReadOnlyList<string>> CleanupAsync(
        Func<Task>? terminateDedicatedSidecar,
        Func<Task> resetControl,
        Func<Task> disposeSession,
        Func<Task> closeUi,
        TimeSpan? stepTimeout = null)
    {
        var failures = new List<string>();
        var timeout = stepTimeout ?? CleanupStepTimeout;
        if (terminateDedicatedSidecar is not null)
        {
            await RunStepAsync("dedicated-sidecar", terminateDedicatedSidecar, timeout, failures);
        }

        await RunStepAsync("control-reset", resetControl, timeout, failures);
        await RunStepAsync("session-dispose", disposeSession, timeout, failures);
        await RunStepAsync("ui-close", closeUi, timeout, failures);
        return failures;
    }

    private static async Task RunStepAsync(
        string name,
        Func<Task> action,
        TimeSpan timeout,
        List<string> failures)
    {
        try
        {
            await action().WaitAsync(timeout);
        }
        catch
        {
            failures.Add(name);
        }
    }

    private static async Task ObserveLateCompletionAsync(Task task)
    {
        try
        {
            await task;
        }
        catch
        {
        }
    }
}
