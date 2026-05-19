using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

internal sealed record OpenCodeRuntimeBootstrapFacts(
    OpenCodeRuntimeRouteSupport ProviderRouteState,
    OpenCodeRuntimeRouteSupport AgentRouteState,
    OpenCodeRuntimeRouteSupport CommandRouteState,
    IReadOnlyList<OpenCodeModelOption> Models,
    IReadOnlyDictionary<string, string> ProviderDefaults,
    IReadOnlyList<OpenCodeAgentOption> Agents,
    IReadOnlyList<OpenCodeCommandOption> Commands)
{
    public bool HasUnknownRouteState => ProviderRouteState == OpenCodeRuntimeRouteSupport.Unknown
                                        || AgentRouteState == OpenCodeRuntimeRouteSupport.Unknown
                                        || CommandRouteState == OpenCodeRuntimeRouteSupport.Unknown;

    public static OpenCodeRuntimeBootstrapFacts Empty { get; } = new(
        OpenCodeRuntimeRouteSupport.Unknown,
        OpenCodeRuntimeRouteSupport.Unknown,
        OpenCodeRuntimeRouteSupport.Unknown,
        Array.Empty<OpenCodeModelOption>(),
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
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
            task = _bootstrapTask ??= loader(CancellationToken.None);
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
