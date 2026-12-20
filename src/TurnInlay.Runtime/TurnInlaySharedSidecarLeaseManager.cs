using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using TurnInlay.Core;

namespace TurnInlay.Runtime;

internal interface ITurnInlaySidecarLeaseProvider
{
    Task<TurnInlaySidecarLease> AcquireAsync(TurnInlaySidecarLeaseRequest request, CancellationToken cancellationToken);
}

internal interface ITurnInlaySidecarProcessFactory
{
    Task<TurnInlaySidecarLaunch> CreateLaunchAsync(TurnInlaySidecarLeaseRequest request, CancellationToken cancellationToken);

    Task<ITurnInlayServerProcess> StartAsync(TurnInlaySidecarLaunch launch, CancellationToken cancellationToken);
}

internal sealed record TurnInlaySidecarLeaseRequest(
    string NormalizedWorkspacePath,
    string Hostname,
    int Port,
    bool PureMode,
    TurnInlayRuntimeAcquisitionKind AcquisitionKind = TurnInlayRuntimeAcquisitionKind.BuiltInCurrentRid,
    TurnInlayRuntimeTargetKind TargetKind = TurnInlayRuntimeTargetKind.CurrentProcess,
    string? TargetAuthority = null,
    string? SidecarEnvironmentRoot = null,
    TurnInlayManagedWslStateScope? ManagedWslStateScope = null,
    bool NativeApiConnect = false);

internal sealed record TurnInlayManagedWslStateScope(
    string EnvironmentLabel)
{
    public string Identity => EnvironmentLabel;
}

internal sealed record TurnInlaySidecarTargetLeaseBucket(
    TurnInlayRuntimeAcquisitionKind AcquisitionKind,
    TurnInlayRuntimeTargetKind TargetKind,
    string TargetAuthority,
    string ManagedWslStateScope = "");

internal sealed record TurnInlaySidecarLeaseKey(
    TurnInlaySidecarTargetLeaseBucket TargetBucket,
    string Hostname,
    int Port,
    bool PureMode,
    string SelectedExecutableIdentity,
    string SelectedVersion,
    TurnInlayRuntimeSidecarIdentityKind SelectedIdentityKind,
    string ExpectedForkSourceCommit,
    string LaunchEnvironmentFingerprint,
    string SidecarEnvironmentRoot = "",
    string ManagedWslStateScope = "",
    bool NativeApiConnect = false);

internal sealed record TurnInlaySidecarLaunchResolutionKey(
    TurnInlaySidecarTargetLeaseBucket TargetBucket,
    string Hostname,
    int Port,
    bool PureMode,
    string RuntimeAssetRoot,
    string LaunchEnvironmentFingerprint,
    string SidecarEnvironmentRoot = "",
    string ManagedWslStateScope = "",
    bool NativeApiConnect = false);

internal sealed record TurnInlaySidecarLaunch(
    ProcessStartInfo StartInfo,
    string Description,
    TurnInlaySidecarLeaseKey LeaseKey,
    TurnInlayRuntimeDiagnosticSidecarProvenance Provenance,
    TurnInlaySidecarConnectionCredentials? Credentials,
    int? StartupPort = null,
    Func<VerifiedSidecarLaunchTicket>? LaunchTicketFactory = null);

internal sealed class TurnInlaySidecarLease : IAsyncDisposable
{
    private readonly Func<ValueTask> _release;
    private int _released;

    internal TurnInlaySidecarLease(
        Uri endpoint,
        Func<ValueTask> release,
        TurnInlayGlobalEventHub? globalEventHub = null,
        TurnInlaySidecarConnectionCredentials? credentials = null,
        TurnInlayRuntimeDiagnosticSidecarProvenance? provenance = null,
        Func<bool>? isRunning = null)
    {
        Endpoint = endpoint;
        _release = release;
        GlobalEventHub = globalEventHub;
        Credentials = credentials;
        Provenance = provenance;
        IsRunning = isRunning ?? (() => true);
    }

    public Uri Endpoint { get; }

    internal TurnInlayGlobalEventHub? GlobalEventHub { get; }

    internal TurnInlaySidecarConnectionCredentials? Credentials { get; }

    internal TurnInlayRuntimeDiagnosticSidecarProvenance? Provenance { get; }

    internal Func<bool> IsRunning { get; }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _released, 1) == 1)
        {
            return;
        }

        await _release().ConfigureAwait(false);
    }
}

internal sealed class TurnInlaySharedSidecarLeaseManager : ITurnInlaySidecarLeaseProvider
{
    private static readonly TurnInlaySharedSidecarLeaseManager SharedInstance = new(new TurnInlayServerProcessFactory());
    private readonly object _sync = new();
    private readonly Dictionary<TurnInlaySidecarLeaseKey, LeaseEntry> _entries = new();
    private readonly Dictionary<TurnInlaySidecarLaunchResolutionKey, LaunchResolutionEntry> _launchResolutions = new();
    private readonly ITurnInlaySidecarProcessFactory _processFactory;
    private readonly Dictionary<TurnInlaySidecarTargetLeaseBucket, StartupFailureLatch> _startupFailureLatches = new();
    private long _startedProcessCount;

    public TurnInlaySharedSidecarLeaseManager(ITurnInlaySidecarProcessFactory processFactory)
    {
        _processFactory = processFactory;
    }

    public static TurnInlaySharedSidecarLeaseManager Shared => SharedInstance;

    internal long StartedProcessCount => Interlocked.Read(ref _startedProcessCount);

    internal int ActiveEntryCount
    {
        get
        {
            lock (_sync)
            {
                return _entries.Count;
            }
        }
    }

    public async Task<TurnInlaySidecarLease> AcquireAsync(TurnInlaySidecarLeaseRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var normalizedRequest = TurnInlaySidecarConnectionSecurity.NormalizeBuiltInRequest(request);
        var failureBucket = CreateTargetBucket(normalizedRequest);
        ThrowIfStartupFailureLatched(failureBucket);
        ThrowIfDeadManagedWslEntryLatchedBeforeLaunchResolution(failureBucket);
        var launch = await AcquireLaunchAsync(normalizedRequest, cancellationToken).ConfigureAwait(false);
        LeaseEntry? entry = null;
        InvalidOperationException? postReadinessRunnerFailure = null;
        lock (_sync)
        {
            ThrowIfStartupFailureLatchedLocked(failureBucket);
            if (_entries.TryGetValue(launch.LeaseKey, out var existing))
            {
                if (existing.CanAcquire)
                {
                    entry = existing;
                }
                else if (launch.LeaseKey.TargetBucket.AcquisitionKind == TurnInlayRuntimeAcquisitionKind.ManagedWsl)
                {
                    if (_entries.TryGetValue(launch.LeaseKey, out var current) && ReferenceEquals(current, existing))
                    {
                        _entries.Remove(launch.LeaseKey);
                    }

                    postReadinessRunnerFailure = new InvalidOperationException(
                        "The managed WSL sidecar runner exited after readiness; the endpoint is no longer supervised and will not be reused or relaunched automatically.");
                }
            }

            if (entry is null && postReadinessRunnerFailure is null)
            {
                entry = new LeaseEntry(launch.LeaseKey, launch.Credentials, launch.Provenance);
                entry.StartupTask = StartAndTrackAsync(launch, entry.Cancellation.Token);
                _entries[launch.LeaseKey] = entry;
            }

            if (entry is not null) entry.RefCount++;
        }

        if (postReadinessRunnerFailure is not null)
        {
            var latchedStartupFailure = TryLatchStartupFailure(failureBucket, "post-readiness runner liveness", postReadinessRunnerFailure);
            throw latchedStartupFailure ?? postReadinessRunnerFailure;
        }

        if (entry is null)
        {
            throw new InvalidOperationException("Failed to acquire an OpenCode sidecar lease entry.");
        }

        ITurnInlayServerProcess process;
        try
        {
            process = await entry.StartupTask.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await ReleaseAsync(entry).ConfigureAwait(false);
            throw;
        }

        InvalidOperationException? latchedFailure = null;
        lock (_sync)
        {
            if (_startupFailureLatches.TryGetValue(failureBucket, out var latch))
            {
                latchedFailure = latch.CreateException();
            }
        }

        if (latchedFailure is not null)
        {
            await ReleaseAsync(entry).ConfigureAwait(false);
            throw latchedFailure;
        }

        if (!process.IsRunning)
        {
            var startupFailure = new InvalidOperationException("The shared OpenCode sidecar process exited before it could be leased.");
            var latchedStartupFailure = TryLatchStartupFailure(failureBucket, "process readiness", startupFailure);
            await ReleaseAsync(entry).ConfigureAwait(false);
            throw latchedStartupFailure ?? startupFailure;
        }

        TurnInlayGlobalEventHub globalEventHub;
        lock (_sync)
        {
            globalEventHub = entry.GetOrCreateGlobalEventHub(process.Endpoint, () => process.IsRunning);
        }

        return new TurnInlaySidecarLease(
            process.Endpoint,
            () => ReleaseAsync(entry),
            globalEventHub,
            entry.Credentials,
            entry.Provenance,
            () => process.IsRunning);
    }

    private async Task<TurnInlaySidecarLaunch> AcquireLaunchAsync(
        TurnInlaySidecarLeaseRequest request,
        CancellationToken cancellationToken)
    {
        var key = new TurnInlaySidecarLaunchResolutionKey(
            CreateTargetBucket(request),
            request.Hostname.Trim().ToLowerInvariant(),
            request.Port,
            request.PureMode,
            Environment.GetEnvironmentVariable("TURNINLAY_RUNTIME_ASSET_ROOT") ?? string.Empty,
            TurnInlaySidecarLeaseKeyFactory.CreateLaunchEnvironmentFingerprint(),
            NormalizeSidecarEnvironmentRoot(request),
            NormalizeManagedWslStateScope(request.ManagedWslStateScope),
            request.NativeApiConnect);
        LaunchResolutionEntry entry;
        lock (_sync)
        {
            ThrowIfStartupFailureLatchedLocked(key.TargetBucket);
            if (!_launchResolutions.TryGetValue(key, out entry!) || entry.IsAbandoned)
            {
                entry = new LaunchResolutionEntry(key);
                _launchResolutions[key] = entry;
                entry.Task = CreateAndTrackLaunchAsync(request, entry);
            }

            entry.WaiterCount++;
        }

        try
        {
            return await entry.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            ReleaseLaunchResolutionWaiter(entry);
        }
    }

    private void ThrowIfDeadManagedWslEntryLatchedBeforeLaunchResolution(TurnInlaySidecarTargetLeaseBucket failureBucket)
    {
        Exception? latchedStartupFailure = null;
        lock (_sync)
        {
            ThrowIfStartupFailureLatchedLocked(failureBucket);
            if (failureBucket.AcquisitionKind != TurnInlayRuntimeAcquisitionKind.ManagedWsl)
            {
                return;
            }

            var deadEntry = _entries.FirstOrDefault(entry => entry.Key.TargetBucket == failureBucket && !entry.Value.CanAcquire);
            if (deadEntry.Value is null)
            {
                return;
            }

            if (_entries.TryGetValue(deadEntry.Key, out var current) && ReferenceEquals(current, deadEntry.Value))
            {
                _entries.Remove(deadEntry.Key);
            }

            var postReadinessRunnerFailure = new InvalidOperationException(
                "The managed WSL sidecar runner exited after readiness; the endpoint is no longer supervised and will not be reused or relaunched automatically.");
            latchedStartupFailure = TryLatchStartupFailureLocked(failureBucket, "post-readiness runner liveness", postReadinessRunnerFailure);
        }

        if (latchedStartupFailure is not null)
        {
            throw latchedStartupFailure;
        }
    }

    private async Task<TurnInlaySidecarLaunch> CreateAndTrackLaunchAsync(TurnInlaySidecarLeaseRequest request, LaunchResolutionEntry entry)
    {
        try
        {
            return await _processFactory.CreateLaunchAsync(request, entry.Cancellation.Token).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            var startupFailure = TryLatchStartupFailure(entry.Key.TargetBucket, "launch resolution", ex, entry.Cancellation.Token);
            if (startupFailure is not null && !ReferenceEquals(startupFailure, ex))
            {
                throw startupFailure;
            }

            throw;
        }
        finally
        {
            var disposeCancellation = false;
            lock (_sync)
            {
                if (_launchResolutions.TryGetValue(entry.Key, out var current) && ReferenceEquals(current, entry))
                {
                    _launchResolutions.Remove(entry.Key);
                }

                disposeCancellation = entry.WaiterCount == 0 && entry.TryMarkCancellationDisposed();
            }

            if (disposeCancellation)
            {
                entry.Cancellation.Dispose();
            }
        }
    }

    private void ReleaseLaunchResolutionWaiter(LaunchResolutionEntry entry)
    {
        var disposeCancellation = false;
        lock (_sync)
        {
            if (entry.WaiterCount > 0)
            {
                entry.WaiterCount--;
            }

            if (entry.WaiterCount == 0)
            {
                if (!entry.Task.IsCompleted)
                {
                    entry.IsAbandoned = true;
                    if (_launchResolutions.TryGetValue(entry.Key, out var current) && ReferenceEquals(current, entry))
                    {
                        _launchResolutions.Remove(entry.Key);
                    }

                    entry.TryCancelCancellation();
                }
                else
                {
                    disposeCancellation = entry.TryMarkCancellationDisposed();
                }
            }
        }

        if (disposeCancellation)
        {
            entry.Cancellation.Dispose();
        }
    }

    private async Task<ITurnInlayServerProcess> StartAndTrackAsync(TurnInlaySidecarLaunch launch, CancellationToken cancellationToken)
    {
        ITurnInlayServerProcess process;
        try
        {
            process = await _processFactory.StartAsync(launch, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            var startupFailure = TryLatchStartupFailure(launch.LeaseKey.TargetBucket, "process startup", ex, cancellationToken);
            if (startupFailure is not null && !ReferenceEquals(startupFailure, ex))
            {
                throw startupFailure;
            }

            throw;
        }

        try
        {
            _ = TurnInlaySidecarConnectionSecurity.ValidateBuiltInEndpoint(
                process.Endpoint,
                launch.LeaseKey.Hostname,
                launch.StartupPort ?? launch.LeaseKey.Port);
            Interlocked.Increment(ref _startedProcessCount);
            return process;
        }
        catch (Exception ex)
        {
            await process.DisposeAsync().ConfigureAwait(false);
            var startupFailure = TryLatchStartupFailure(launch.LeaseKey.TargetBucket, "endpoint validation", ex, cancellationToken);
            if (startupFailure is not null && !ReferenceEquals(startupFailure, ex))
            {
                throw startupFailure;
            }

            throw;
        }
    }

    internal bool ResetBuiltInSidecarStartupFailure()
    {
        lock (_sync)
        {
            var hadFailure = _startupFailureLatches.Count > 0;
            _startupFailureLatches.Clear();
            return hadFailure;
        }
    }

    private void ThrowIfStartupFailureLatched(TurnInlaySidecarTargetLeaseBucket bucket)
    {
        lock (_sync)
        {
            ThrowIfStartupFailureLatchedLocked(bucket);
        }
    }

    private void ThrowIfStartupFailureLatchedLocked(TurnInlaySidecarTargetLeaseBucket bucket)
    {
        if (_startupFailureLatches.TryGetValue(bucket, out var latch))
        {
            throw latch.CreateException();
        }
    }

    private Exception? TryLatchStartupFailure(
        TurnInlaySidecarTargetLeaseBucket bucket,
        string stage,
        Exception exception,
        CancellationToken managerOwnedCancellationToken = default)
    {
        lock (_sync)
        {
            return TryLatchStartupFailureLocked(bucket, stage, exception, managerOwnedCancellationToken);
        }
    }

    private Exception? TryLatchStartupFailureLocked(
        TurnInlaySidecarTargetLeaseBucket bucket,
        string stage,
        Exception exception,
        CancellationToken managerOwnedCancellationToken = default)
    {
        var startupFailure = CreateStartupFailureException(stage, exception, managerOwnedCancellationToken);
        if (startupFailure is null)
        {
            return null;
        }

        _startupFailureLatches.TryAdd(bucket, new StartupFailureLatch(DateTimeOffset.UtcNow, stage, startupFailure));
        return startupFailure;
    }

    private static Exception? CreateStartupFailureException(string stage, Exception exception, CancellationToken managerOwnedCancellationToken)
    {
        // Contention is an expected profile-local outcome, not a corrupt artifact
        // or broken containment route. Do not poison other profiles in this target.
        if (exception is TurnInlayNativeProfileBusyException) return null;
        if (IsManagerOwnedCancellationFailure(exception, managerOwnedCancellationToken))
        {
            return null;
        }

        if (exception is OperationCanceledException)
        {
            return new TurnInlayBuiltInSidecarStartupException(
                $"OpenCode sidecar {stage} was canceled before manager-owned cancellation was requested.",
                exception);
        }

        return new TurnInlayBuiltInSidecarStartupException(
            $"OpenCode sidecar {stage} failed. {exception.Message}",
            exception);
    }

    private static bool IsManagerOwnedCancellationFailure(Exception exception, CancellationToken managerOwnedCancellationToken)
    {
        if (!managerOwnedCancellationToken.IsCancellationRequested)
        {
            return false;
        }

        return ContainsOperationCanceledException(exception);
    }

    private static bool ContainsOperationCanceledException(Exception exception)
    {
        if (exception is OperationCanceledException)
        {
            return true;
        }

        if (exception is AggregateException aggregate)
        {
            return aggregate.InnerExceptions.Any(ContainsOperationCanceledException);
        }

        return exception.InnerException is not null && ContainsOperationCanceledException(exception.InnerException);
    }

    private async ValueTask ReleaseAsync(LeaseEntry entry)
    {
        ITurnInlayServerProcess? processToDispose = null;
        TurnInlayGlobalEventHub? hubToDispose = null;
        var disposeCancellation = true;
        lock (_sync)
        {
            if (entry.RefCount > 0)
            {
                entry.RefCount--;
            }

            if (entry.RefCount != 0)
            {
                return;
            }

            if (_entries.TryGetValue(entry.Key, out var current) && ReferenceEquals(current, entry))
            {
                _entries.Remove(entry.Key);
            }

            if (!entry.StartupTask.IsCompleted)
            {
                entry.Cancellation.Cancel();
                disposeCancellation = false;
                _ = DisposeWhenCompletedAsync(entry);
            }

            if (entry.StartupTask.IsCompletedSuccessfully)
            {
                processToDispose = entry.StartupTask.Result;
            }

            hubToDispose = entry.GlobalEventHub;
            entry.GlobalEventHub = null;
        }

        if (hubToDispose is not null)
        {
            await hubToDispose.DisposeAsync().ConfigureAwait(false);
        }

        if (processToDispose is not null)
        {
            await processToDispose.DisposeAsync().ConfigureAwait(false);
        }

        if (disposeCancellation)
        {
            entry.Cancellation.Dispose();
        }
    }

    private static async Task DisposeWhenCompletedAsync(LeaseEntry entry)
    {
        try
        {
            var process = await entry.StartupTask.ConfigureAwait(false);
            await process.DisposeAsync().ConfigureAwait(false);
        }
        catch
        {
        }
        finally
        {
            entry.Cancellation.Dispose();
        }
    }

    internal static TurnInlaySidecarTargetLeaseBucket CreateTargetBucket(TurnInlaySidecarLeaseRequest request)
    {
        if (request.TargetKind == TurnInlayRuntimeTargetKind.WslDistro
            && ((request.AcquisitionKind == TurnInlayRuntimeAcquisitionKind.ManagedWsl
                 && !TurnInlayManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(request.TargetAuthority))
                || (request.TargetAuthority is not null
                    && !TurnInlayManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(request.TargetAuthority))))
        {
            throw new InvalidOperationException("WSL target authority must be exactly 'Ubuntu' or 'Ubuntu-' followed by ASCII letters, digits, dot, underscore, or hyphen.");
        }

        return new TurnInlaySidecarTargetLeaseBucket(
            request.AcquisitionKind,
            request.TargetKind,
            request.TargetAuthority ?? string.Empty,
            request.AcquisitionKind == TurnInlayRuntimeAcquisitionKind.ManagedWsl
                ? NormalizeManagedWslStateScope(request.ManagedWslStateScope)
                : string.Empty);
    }

    internal static string NormalizeSidecarEnvironmentRoot(TurnInlaySidecarLeaseRequest request)
    {
        if (request.AcquisitionKind == TurnInlayRuntimeAcquisitionKind.ManagedWsl)
        {
            return string.Empty;
        }

        return NormalizeSidecarEnvironmentRoot(request.SidecarEnvironmentRoot);
    }

    internal static string NormalizeSidecarEnvironmentRoot(string? sidecarEnvironmentRoot)
    {
        return string.IsNullOrWhiteSpace(sidecarEnvironmentRoot)
            ? string.Empty
            : Path.GetFullPath(sidecarEnvironmentRoot)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    internal static string NormalizeManagedWslStateScope(TurnInlayManagedWslStateScope? stateScope)
    {
        return stateScope is null
            ? string.Empty
            : stateScope.Identity;
    }

    private sealed class LaunchResolutionEntry(TurnInlaySidecarLaunchResolutionKey key)
    {
        private bool _cancellationCancelRequested;
        private bool _cancellationDisposed;

        public TurnInlaySidecarLaunchResolutionKey Key { get; } = key;

        public CancellationTokenSource Cancellation { get; } = new();

        public Task<TurnInlaySidecarLaunch> Task { get; set; } = System.Threading.Tasks.Task.FromCanceled<TurnInlaySidecarLaunch>(new CancellationToken(true));

        public int WaiterCount { get; set; }

        public bool IsAbandoned { get; set; }

        public void TryCancelCancellation()
        {
            if (_cancellationCancelRequested || _cancellationDisposed)
            {
                return;
            }

            _cancellationCancelRequested = true;
            Cancellation.Cancel();
        }

        public bool TryMarkCancellationDisposed()
        {
            if (_cancellationDisposed)
            {
                return false;
            }

            _cancellationDisposed = true;
            return true;
        }
    }

    private sealed record StartupFailureLatch(DateTimeOffset FailedAtUtc, string Stage, Exception Exception)
    {
        public InvalidOperationException CreateException()
        {
            return new InvalidOperationException(
                $"OpenCode sidecar startup failed at {FailedAtUtc:O} during {Stage}. "
                + "Further built-in sidecar startup attempts are disabled for the same acquisition target until TurnInlayRuntime.ResetBuiltInSidecarStartupFailure() is called or the app restarts.",
                Exception);
        }
    }

    private sealed class LeaseEntry(TurnInlaySidecarLeaseKey key, TurnInlaySidecarConnectionCredentials? credentials, TurnInlayRuntimeDiagnosticSidecarProvenance provenance)
    {
        public TurnInlaySidecarLeaseKey Key { get; } = key;

        public TurnInlaySidecarConnectionCredentials? Credentials { get; } = credentials;

        public TurnInlayRuntimeDiagnosticSidecarProvenance Provenance { get; } = provenance;

        public CancellationTokenSource Cancellation { get; } = new();

        public Task<ITurnInlayServerProcess> StartupTask { get; set; } = Task.FromCanceled<ITurnInlayServerProcess>(new CancellationToken(true));

        public int RefCount { get; set; }

        public TurnInlayGlobalEventHub? GlobalEventHub { get; set; }

        public TurnInlayGlobalEventHub GetOrCreateGlobalEventHub(Uri endpoint, Func<bool> processIsRunning)
        {
            return GlobalEventHub ??= new TurnInlayGlobalEventHub(
                endpoint,
                credentials: Credentials,
                isEndpointRunning: processIsRunning,
                acquisitionKind: Key.TargetBucket.AcquisitionKind);
        }

        public bool CanAcquire
        {
            get
            {
                if (!StartupTask.IsCompleted)
                {
                    return true;
                }

                return StartupTask.Status == TaskStatus.RanToCompletion && StartupTask.Result.IsRunning;
            }
        }

    }
}

internal sealed class TurnInlayServerProcessFactory : ITurnInlaySidecarProcessFactory
{
    public Task<TurnInlaySidecarLaunch> CreateLaunchAsync(TurnInlaySidecarLeaseRequest request, CancellationToken cancellationToken)
    {
        return TurnInlayServerProcess.CreateLaunchAsync(request, cancellationToken);
    }

    public async Task<ITurnInlayServerProcess> StartAsync(TurnInlaySidecarLaunch launch, CancellationToken cancellationToken)
    {
        return await TurnInlayServerProcess.StartAsync(launch, cancellationToken).ConfigureAwait(false);
    }
}

internal static class TurnInlaySidecarLeaseKeyFactory
{
    private static readonly string[] LaunchEnvironmentKeys =
    [
        "OPENCODE_API_KEY",
        "OPENCODE_CONFIG_PROJECT_DISABLE",
        "OPENCODE_DISABLE_AUTOCOMPACT",
        "OPENCODE_DISABLE_CLAUDE_CODE",
        "OPENCODE_DISABLE_CLAUDE_CODE_PROMPT",
        "OPENCODE_DISABLE_CLAUDE_CODE_SKILLS",
        "OPENCODE_DISABLE_DEFAULT_PLUGINS",
        "OPENCODE_DISABLE_EMBEDDED_WEB_UI",
        "OPENCODE_DISABLE_EXTERNAL_SKILLS",
        "OPENCODE_DISABLE_LSP_DOWNLOAD",
        "OPENCODE_DISABLE_MODELS_FETCH",
        "OPENCODE_DISABLE_PROJECT_CONFIG",
        "OPENCODE_ENABLE_EXA",
        "OPENCODE_ENABLE_EXPERIMENTAL_MODELS",
        "OPENCODE_ENABLE_PARALLEL",
        "OPENCODE_ENABLE_QUESTION_TOOL",
        "OPENCODE_MODELS_PATH",
        "OPENCODE_MODELS_URL",
        "OPENCODE_SKIP_MIGRATIONS",
        "OPENCODE_WEBSEARCH_PROVIDER",
    ];

    public static TurnInlaySidecarLeaseKey Create(
        TurnInlaySidecarLeaseRequest request,
        string selectedExecutableIdentity,
        string selectedVersion,
        TurnInlayRuntimeSidecarIdentityKind selectedIdentityKind,
        string expectedForkSourceCommit)
    {
        return new TurnInlaySidecarLeaseKey(
            TurnInlaySharedSidecarLeaseManager.CreateTargetBucket(request),
            request.Hostname.Trim().ToLowerInvariant(),
            request.Port,
            request.PureMode,
            selectedExecutableIdentity,
            selectedVersion,
            selectedIdentityKind,
            expectedForkSourceCommit,
            CreateLaunchEnvironmentFingerprint(),
            TurnInlaySharedSidecarLeaseManager.NormalizeSidecarEnvironmentRoot(request),
            TurnInlaySharedSidecarLeaseManager.NormalizeManagedWslStateScope(request.ManagedWslStateScope),
            request.NativeApiConnect);
    }

    internal static string CreateLaunchEnvironmentFingerprint()
    {
        var builder = new StringBuilder();
        foreach (var key in LaunchEnvironmentKeys.Order(StringComparer.Ordinal))
        {
            builder.Append(key).Append('\0').Append(Environment.GetEnvironmentVariable(key) ?? string.Empty).Append('\0');
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
    }
}
