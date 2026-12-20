using TurnInlay.Core;

namespace TurnInlay.Runtime;

public static class TurnInlayRuntime
{
    public static void ResetBuiltInSidecarStartupFailure()
    {
        TurnInlaySharedSidecarLeaseManager.Shared.ResetBuiltInSidecarStartupFailure();
    }

    public static async Task<ITurnInlaySession> StartSessionAsync(
        TurnInlayRuntimeConfiguration configuration,
        string? storageRoot = null,
        TurnInlayPersistenceOptions? persistenceOptions = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var session = new TurnInlayRuntimeSession(configuration, storageRoot, persistenceOptions);
        await session.InitializeAsync(cancellationToken).ConfigureAwait(false);
        return session;
    }

    public static async Task<TurnInlayRuntimeSessionRunner> StartSessionRunnerAsync(
        TurnInlayRuntimeConfiguration configuration,
        string? storageRoot = null,
        TurnInlayPersistenceOptions? persistenceOptions = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var runner = new TurnInlayRuntimeSessionRunner(configuration, storageRoot, persistenceOptions);
        await runner.StartAsync(cancellationToken).ConfigureAwait(false);
        return runner;
    }
}
