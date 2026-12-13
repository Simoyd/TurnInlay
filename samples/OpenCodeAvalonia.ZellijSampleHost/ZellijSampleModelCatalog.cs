using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.ZellijSampleHost;

internal enum ZellijSampleModelCatalogStatus
{
    Loading,
    Loaded,
    Empty,
    BuiltInSidecarStartupFailed,
    ExternalRuntimeStartupFailed,
    Failed,
}

internal sealed record ZellijSampleModelCatalog(
    ZellijSampleModelCatalogStatus Status,
    IReadOnlyList<ZellijSampleModelCatalogProvider> Providers,
    OpenCodeModelSelection? CurrentModel,
    string? ErrorMessage = null)
{
    public static ZellijSampleModelCatalog Loading { get; } = new(ZellijSampleModelCatalogStatus.Loading, Array.Empty<ZellijSampleModelCatalogProvider>(), null);

    public bool HasRows => Providers.Any(provider => provider.Models.Count > 0);

    public IEnumerable<ZellijSampleModelCatalogModel> Models => Providers.SelectMany(provider => provider.Models);

    public static ZellijSampleModelCatalog FromCapabilities(OpenCodeSessionCapabilities capabilities)
    {
        if (capabilities.ProviderCatalogRouteState != OpenCodeRuntimeRouteSupport.Supported)
        {
            var message = capabilities.ProviderCatalogRouteState == OpenCodeRuntimeRouteSupport.Unsupported
                ? "The OpenCode provider catalog route is unavailable for this runtime."
                : "The OpenCode provider catalog response was unavailable or incompatible.";
            return Failed(message);
        }

        var providers = capabilities.AvailableModels
            .Where(static model => !string.IsNullOrWhiteSpace(model.ProviderId) && !string.IsNullOrWhiteSpace(model.ModelId))
            .GroupBy(static model => model.ProviderId, StringComparer.Ordinal)
            .Select(static group => new ZellijSampleModelCatalogProvider(
                group.Key,
                group.Select(static model => model.ProviderDisplayName).FirstOrDefault(static name => !string.IsNullOrWhiteSpace(name)) ?? group.Key,
                group.Select(static model => new ZellijSampleModelCatalogModel(
                    model.ProviderId,
                    model.ModelId,
                    string.IsNullOrWhiteSpace(model.DisplayName) ? model.ModelId : model.DisplayName,
                    model.Variants.Where(static variant => !string.IsNullOrWhiteSpace(variant)).Distinct(StringComparer.Ordinal).Order(StringComparer.OrdinalIgnoreCase).ToArray()))
                    .OrderBy(static model => model.DisplayName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(static model => model.ModelId, StringComparer.Ordinal)
                    .ToArray()))
            .OrderBy(static provider => provider.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(static provider => provider.ProviderId, StringComparer.Ordinal)
            .ToArray();

        var currentModel = NormalizeSelection(capabilities.CurrentModel);
        return providers.Length == 0
            ? new ZellijSampleModelCatalog(ZellijSampleModelCatalogStatus.Empty, providers, currentModel)
            : new ZellijSampleModelCatalog(ZellijSampleModelCatalogStatus.Loaded, providers, currentModel);
    }

    public static ZellijSampleModelCatalog Failed(string errorMessage) =>
        new(ZellijSampleModelCatalogStatus.Failed, Array.Empty<ZellijSampleModelCatalogProvider>(), null, errorMessage);

    public static ZellijSampleModelCatalog BuiltInSidecarStartupFailed(string errorMessage) =>
        new(ZellijSampleModelCatalogStatus.BuiltInSidecarStartupFailed, Array.Empty<ZellijSampleModelCatalogProvider>(), null, errorMessage);

    public static ZellijSampleModelCatalog ExternalRuntimeStartupFailed(string errorMessage) =>
        new(ZellijSampleModelCatalogStatus.ExternalRuntimeStartupFailed, Array.Empty<ZellijSampleModelCatalogProvider>(), null, errorMessage);

    public OpenCodeModelSelection? ResolveStartupDefault(out bool usedFirstRowFallback)
    {
        usedFirstRowFallback = false;
        if (CurrentModel is not null && TryResolveSelection(CurrentModel, out var currentSelection))
        {
            return currentSelection;
        }

        var first = Models.FirstOrDefault();
        if (first is null)
        {
            return null;
        }

        usedFirstRowFallback = true;
        return new OpenCodeModelSelection(first.ProviderId, first.ModelId);
    }

    public bool TryResolveSelection(OpenCodeModelSelection selection, out OpenCodeModelSelection resolved)
    {
        var candidate = selection with { Variant = NormalizeVariant(selection.Variant) };
        var model = Models.FirstOrDefault(model =>
            string.Equals(model.ProviderId, candidate.ProviderId, StringComparison.Ordinal)
            && string.Equals(model.ModelId, candidate.ModelId, StringComparison.Ordinal));
        if (model is null)
        {
            resolved = candidate;
            return false;
        }

        if (string.IsNullOrWhiteSpace(candidate.Variant))
        {
            resolved = candidate with { Variant = null };
            return true;
        }

        resolved = candidate;
        return model.Variants.Contains(candidate.Variant, StringComparer.Ordinal);
    }

    private static OpenCodeModelSelection? NormalizeSelection(OpenCodeModelSelection? selection)
    {
        return string.IsNullOrWhiteSpace(selection?.ProviderId) || string.IsNullOrWhiteSpace(selection.ModelId)
            ? null
            : new OpenCodeModelSelection(selection.ProviderId, selection.ModelId, NormalizeVariant(selection.Variant));
    }

    private static string? NormalizeVariant(string? variant) => string.IsNullOrWhiteSpace(variant) ? null : variant;
}

internal sealed record ZellijSampleModelCatalogProvider(
    string ProviderId,
    string DisplayName,
    IReadOnlyList<ZellijSampleModelCatalogModel> Models);

internal sealed record ZellijSampleModelCatalogModel(
    string ProviderId,
    string ModelId,
    string DisplayName,
    IReadOnlyList<string> Variants);

internal static class ZellijSampleModelCatalogLoader
{
    public static async Task<ZellijSampleModelCatalog> LoadAsync(
        ZellijSampleWorkspaceReference workspace,
        string? storageRoot,
        string? privateSidecarStateRoot,
        Func<OpenCodeRuntimeConfiguration, string?, CancellationToken, Task<OpenCodeSessionCapabilities>>? capabilityLoader,
        CancellationToken cancellationToken)
    {
        var configuration = CreateCatalogBootstrapConfiguration(workspace, privateSidecarStateRoot);
        try
        {
            var capabilities = capabilityLoader is null
                ? await LoadCapabilitiesFromRuntimeAsync(configuration, storageRoot, cancellationToken).ConfigureAwait(false)
                : await capabilityLoader(configuration, storageRoot, cancellationToken).ConfigureAwait(false);
            return ZellijSampleModelCatalog.FromCapabilities(capabilities);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (configuration.ServerEndpoint is not null)
            {
                return ZellijSampleModelCatalog.ExternalRuntimeStartupFailed(CreateExternalRuntimeStartupFailureMessage(configuration, ex));
            }

            if (IsBuiltInSidecarStartupFailure(ex))
            {
                return ZellijSampleModelCatalog.BuiltInSidecarStartupFailed(CreateExceptionMessage(ex));
            }

            return ZellijSampleModelCatalog.Failed(CreateExceptionMessage(ex));
        }
    }

    private static string CreateExternalRuntimeStartupFailureMessage(OpenCodeRuntimeConfiguration configuration, Exception exception)
    {
        return string.Join(
            " ",
            "External OpenCode server catalog bootstrap failed.",
            "Check the external OpenCode server endpoint/path, then try startup again.",
            $"Runtime external endpoint URL: {configuration.ServerEndpoint}.",
            $"Runtime external server path: {configuration.ServerWorkspacePath ?? "(none)"}.",
            $"Message: {CreateExceptionMessage(exception)}");
    }

    private static OpenCodeRuntimeConfiguration CreateCatalogBootstrapConfiguration(
        ZellijSampleWorkspaceReference workspace,
        string? privateSidecarStateRoot) => new()
    {
        WorkspacePath = workspace.DisplayPath,
        ServerEndpoint = workspace.ServerEndpoint,
        ServerWorkspacePath = workspace.ServerEndpoint is null ? null : workspace.ServerPath,
        AcquisitionKind = workspace.AcquisitionKind,
        ExecutionTarget = workspace.TargetKind == ZellijSampleWorkspaceTargetKind.WslDistro
            ? new OpenCodeRuntimeExecutionTarget(OpenCodeRuntimeTargetKind.WslDistro, workspace.Authority, workspace.ServerPath)
            : null,
        PrivateSidecarStateRoot = privateSidecarStateRoot,
        ExistingSessionId = null,
        CreateSessionOnStart = false,
        RestoreLatestAutosaveOnStart = false,
        PreferredModel = null,
        PreferredAgent = null,
    };

    private static async Task<OpenCodeSessionCapabilities> LoadCapabilitiesFromRuntimeAsync(
        OpenCodeRuntimeConfiguration configuration,
        string? storageRoot,
        CancellationToken cancellationToken)
    {
        await using var session = new OpenCodeRuntimeSession(configuration, storageRoot, OpenCodePersistenceOptions.Disabled);
        await session.InitializeAsync(cancellationToken).ConfigureAwait(false);
        return await ReadStartupCatalogAsync(session, cancellationToken).ConfigureAwait(false);
    }

    internal static async Task<OpenCodeSessionCapabilities> ReadStartupCatalogAsync(
        IOpenCodeSession session, CancellationToken cancellationToken)
    {
        // The one-shot session would otherwise dispose its event subscription before cold plugins load.
        // Use the CLI's five-second activation allowance, but wait for native updates, never poll.
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Observe()
        {
            var catalog = session.Capabilities;
            if (catalog.ProviderCatalogRouteState != OpenCodeRuntimeRouteSupport.Supported
                || catalog.AvailableModels.Count > 0 || session.State == OpenCodeSessionState.Faulted)
                ready.TrySetResult();
        }
        void Changed(object? sender, OpenCodeSessionChangedEventArgs args) => Observe();

        session.Changed += Changed;
        try
        {
            Observe(); // Subscribe before checking so that an update cannot slip between them.
            try { await ready.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken).ConfigureAwait(false); }
            catch (TimeoutException) { /* A genuinely empty catalog uses normal setup/retry handling. */ }
            cancellationToken.ThrowIfCancellationRequested();
            if (session.State == OpenCodeSessionState.Faulted)
                throw new InvalidOperationException("Native catalog discovery stopped before activation.");
            return session.Capabilities;
        }
        finally { session.Changed -= Changed; }
    }

    private static bool IsBuiltInSidecarStartupFailure(Exception exception)
    {
        return EnumerateExceptionChain(exception).Any(static current =>
            current.GetType().FullName == "OpenCodeAvalonia.Runtime.OpenCodeBuiltInSidecarStartupException"
            || current.Message.Contains("Built-in OpenCode sidecar", StringComparison.OrdinalIgnoreCase)
            || current.Message.Contains("Further built-in sidecar startup attempts are disabled", StringComparison.OrdinalIgnoreCase));
    }

    private static string CreateExceptionMessage(Exception exception)
    {
        var messages = EnumerateExceptionChain(exception)
            .Select(static current => current.Message)
            .Where(static message => !string.IsNullOrWhiteSpace(message))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return messages.Length == 0 ? exception.GetType().Name : string.Join(" Inner failure: ", messages);
    }

    private static IEnumerable<Exception> EnumerateExceptionChain(Exception exception)
    {
        yield return exception;
        if (exception is AggregateException aggregateException)
        {
            foreach (var inner in aggregateException.Flatten().InnerExceptions)
            {
                foreach (var current in EnumerateExceptionChain(inner))
                {
                    yield return current;
                }
            }

            yield break;
        }

        if (exception.InnerException is not null)
        {
            foreach (var current in EnumerateExceptionChain(exception.InnerException))
            {
                yield return current;
            }
        }
    }
}
