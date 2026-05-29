using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

public static class OpenCodeRuntime
{
    public static void ResetBuiltInSidecarStartupFailure()
    {
        OpenCodeSharedSidecarLeaseManager.Shared.ResetBuiltInSidecarStartupFailure();
    }

    public static async Task<IOpenCodeSession> StartSessionAsync(
        OpenCodeRuntimeConfiguration configuration,
        string? storageRoot = null,
        OpenCodePersistenceOptions? persistenceOptions = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var session = new OpenCodeRuntimeSession(configuration, storageRoot, persistenceOptions);
        await session.InitializeAsync(cancellationToken).ConfigureAwait(false);
        return session;
    }

    public static async Task<OpenCodeRuntimeSessionRunner> StartSessionRunnerAsync(
        OpenCodeRuntimeConfiguration configuration,
        string? storageRoot = null,
        OpenCodePersistenceOptions? persistenceOptions = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var runner = new OpenCodeRuntimeSessionRunner(configuration, storageRoot, persistenceOptions);
        await runner.StartAsync(cancellationToken).ConfigureAwait(false);
        return runner;
    }
}
