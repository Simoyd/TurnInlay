using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

internal sealed record OpenCodeRuntimeBootstrapFacts(
    OpenCodeRuntimeRouteSupport ProviderRouteState,
    OpenCodeRuntimeRouteSupport AgentRouteState,
    OpenCodeRuntimeRouteSupport CommandRouteState,
    IReadOnlyList<OpenCodeModelOption> Models,
    OpenCodeModelSelection? DefaultModel,
    IReadOnlyList<OpenCodeAgentOption> Agents,
    IReadOnlyList<OpenCodeCommandOption> Commands)
{
    public IReadOnlyList<OpenCodeSkillOption> Skills { get; init; } = Array.Empty<OpenCodeSkillOption>();
    public bool HasUnknownRouteState => ProviderRouteState == OpenCodeRuntimeRouteSupport.Unknown
                                        || AgentRouteState == OpenCodeRuntimeRouteSupport.Unknown
                                        || CommandRouteState == OpenCodeRuntimeRouteSupport.Unknown;

    public static OpenCodeRuntimeBootstrapFacts Empty { get; } = new(
        OpenCodeRuntimeRouteSupport.Unknown,
        OpenCodeRuntimeRouteSupport.Unknown,
        OpenCodeRuntimeRouteSupport.Unknown,
        Array.Empty<OpenCodeModelOption>(),
        null,
        Array.Empty<OpenCodeAgentOption>(),
        Array.Empty<OpenCodeCommandOption>());
}

internal sealed class OpenCodeRuntimeBootstrapCache
{
    private readonly object _sync = new();
    private Task<OpenCodeRuntimeBootstrapFacts>? _bootstrapTask;

    public async Task<OpenCodeRuntimeBootstrapFacts> GetOrLoadAsync(
        Func<CancellationToken, Task<OpenCodeRuntimeBootstrapFacts>> loader,
        CancellationToken cancellationToken)
    {
        Task<OpenCodeRuntimeBootstrapFacts> task;
        lock (_sync)
        {
            if (_bootstrapTask is null)
            {
                var sourceTask = loader(CancellationToken.None);
                var completion = new TaskCompletionSource<OpenCodeRuntimeBootstrapFacts>(TaskCreationOptions.RunContinuationsAsynchronously);
                task = _bootstrapTask = completion.Task;
                _ = sourceTask.ContinueWith(
                    completed => CompleteCachedTask(completed, completion, task),
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }
            else
            {
                task = _bootstrapTask;
            }
        }

        try
        {
            var result = await task.WaitAsync(cancellationToken).ConfigureAwait(false);
            if (result.HasUnknownRouteState)
            {
                ClearIfCurrent(task);
            }

            return result;
        }
        catch
        {
            if (task.IsFaulted || task.IsCanceled)
            {
                ClearIfCurrent(task);
            }

            throw;
        }
    }

    private void CompleteCachedTask(
        Task<OpenCodeRuntimeBootstrapFacts> sourceTask,
        TaskCompletionSource<OpenCodeRuntimeBootstrapFacts> completion,
        Task<OpenCodeRuntimeBootstrapFacts> cacheTask)
    {
        if (sourceTask.IsCanceled)
        {
            ClearIfCurrent(cacheTask);
            completion.TrySetCanceled();
            return;
        }

        if (sourceTask.IsFaulted)
        {
            ClearIfCurrent(cacheTask);
            completion.TrySetException(sourceTask.Exception!.InnerExceptions);
            _ = completion.Task.Exception;
            return;
        }

        var result = sourceTask.Result;
        if (result.HasUnknownRouteState)
        {
            ClearIfCurrent(cacheTask);
        }

        completion.TrySetResult(result);
    }

    private void ClearIfCurrent(Task<OpenCodeRuntimeBootstrapFacts> task)
    {
        lock (_sync)
        {
            if (ReferenceEquals(_bootstrapTask, task))
            {
                _bootstrapTask = null;
            }
        }
    }
}
