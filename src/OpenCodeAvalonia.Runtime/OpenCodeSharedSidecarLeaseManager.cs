using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

internal interface IOpenCodeSidecarLeaseProvider
{
    Task<OpenCodeSidecarLease> AcquireAsync(OpenCodeSidecarLeaseRequest request, CancellationToken cancellationToken);
}

internal interface IOpenCodeSidecarProcessFactory
{
    Task<OpenCodeSidecarLaunch> CreateLaunchAsync(OpenCodeSidecarLeaseRequest request, CancellationToken cancellationToken);

    Task<IOpenCodeServerProcess> StartAsync(OpenCodeSidecarLaunch launch, CancellationToken cancellationToken);
}

internal sealed record OpenCodeSidecarLeaseRequest(
    string NormalizedWorkspacePath,
    string Hostname,
    int Port,
    bool PureMode,
    OpenCodeRuntimeAcquisitionKind AcquisitionKind = OpenCodeRuntimeAcquisitionKind.BuiltInCurrentRid,
    OpenCodeRuntimeTargetKind TargetKind = OpenCodeRuntimeTargetKind.CurrentProcess,
    string? TargetAuthority = null,
    bool StreamDiagnosticsEnabled = false,
    string StreamDiagnosticsSchemaMarker = OpenCodeRuntimeStreamDiagnostics.SchemaMarker,
    string? SidecarEnvironmentRoot = null,
    OpenCodeManagedWslStateScope? ManagedWslStateScope = null);

internal sealed record OpenCodeManagedWslStateScope(
    string EnvironmentLabel)
{
    public string Identity => EnvironmentLabel;
}

internal sealed record OpenCodeSidecarTargetLeaseBucket(
    OpenCodeRuntimeAcquisitionKind AcquisitionKind,
    OpenCodeRuntimeTargetKind TargetKind,
    string TargetAuthority,
    string ManagedWslStateScope = "");

internal sealed record OpenCodeSidecarLeaseKey(
    OpenCodeSidecarTargetLeaseBucket TargetBucket,
    string Hostname,
    int Port,
    bool PureMode,
    string SelectedExecutableIdentity,
    string SelectedVersion,
    OpenCodeRuntimeSidecarIdentityKind SelectedIdentityKind,
    string ExpectedForkSourceCommit,
    bool StreamDiagnosticsEnabled,
    string StreamDiagnosticsSchemaMarker,
    string LaunchEnvironmentFingerprint,
    string SidecarEnvironmentRoot = "",
    string ManagedWslStateScope = "");

internal sealed record OpenCodeSidecarLaunchResolutionKey(
    OpenCodeSidecarTargetLeaseBucket TargetBucket,
    string Hostname,
    int Port,
    bool PureMode,
    bool StreamDiagnosticsEnabled,
    string StreamDiagnosticsSchemaMarker,
    string DevSourceWorkspacePath,
    string RuntimeAssetRoot,
    string LaunchEnvironmentFingerprint,
    string SidecarEnvironmentRoot = "",
    string ManagedWslStateScope = "");

internal sealed record OpenCodeSidecarLaunch(
    ProcessStartInfo StartInfo,
    string Description,
    OpenCodeSidecarLeaseKey LeaseKey,
    OpenCodeRuntimeDiagnosticSidecarProvenance Provenance,
    OpenCodeSidecarConnectionCredentials? Credentials,
    int? StartupPort = null);

internal sealed class OpenCodeSidecarLease : IAsyncDisposable
{
    private readonly Func<ValueTask> _release;
    private int _released;

    internal OpenCodeSidecarLease(
        Uri endpoint,
        Func<ValueTask> release,
        OpenCodeGlobalEventHub? globalEventHub = null,
        OpenCodeRuntimeBootstrapCache? bootstrapCache = null,
        OpenCodeSlowLaneLimiter? slowLaneLimiter = null,
        OpenCodeSidecarConnectionCredentials? credentials = null,
        OpenCodeRuntimeDiagnosticSidecarProvenance? provenance = null,
        Func<bool>? isRunning = null)
    {
        Endpoint = endpoint;
        _release = release;
        GlobalEventHub = globalEventHub;
        BootstrapCache = bootstrapCache;
        SlowLaneLimiter = slowLaneLimiter ?? new OpenCodeSlowLaneLimiter();
        Credentials = credentials;
        Provenance = provenance;
        IsRunning = isRunning ?? (() => true);
    }

    public Uri Endpoint { get; }

    internal OpenCodeGlobalEventHub? GlobalEventHub { get; }

    internal OpenCodeRuntimeBootstrapCache? BootstrapCache { get; }

    internal OpenCodeSlowLaneLimiter SlowLaneLimiter { get; }

    internal OpenCodeSidecarConnectionCredentials? Credentials { get; }

    internal OpenCodeRuntimeDiagnosticSidecarProvenance? Provenance { get; }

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

internal sealed class OpenCodeSharedSidecarLeaseManager : IOpenCodeSidecarLeaseProvider
{
    private static readonly OpenCodeSharedSidecarLeaseManager SharedInstance = new(new OpenCodeServerProcessFactory());
    private readonly object _sync = new();
    private readonly Dictionary<OpenCodeSidecarLeaseKey, LeaseEntry> _entries = new();
    private readonly Dictionary<OpenCodeSidecarLaunchResolutionKey, LaunchResolutionEntry> _launchResolutions = new();
    private readonly IOpenCodeSidecarProcessFactory _processFactory;
    private readonly Dictionary<OpenCodeSidecarTargetLeaseBucket, StartupFailureLatch> _startupFailureLatches = new();
    private long _startedProcessCount;

    public OpenCodeSharedSidecarLeaseManager(IOpenCodeSidecarProcessFactory processFactory)
    {
        _processFactory = processFactory;
    }

    public static OpenCodeSharedSidecarLeaseManager Shared => SharedInstance;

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

    public async Task<OpenCodeSidecarLease> AcquireAsync(OpenCodeSidecarLeaseRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var normalizedRequest = OpenCodeSidecarConnectionSecurity.NormalizeBuiltInRequest(request);
        var failureBucket = CreateTargetBucket(normalizedRequest);
        ThrowIfStartupFailureLatched(failureBucket);
        var normalizedWorkspacePath = NormalizeWorkspacePath(normalizedRequest.NormalizedWorkspacePath);
        ThrowIfDeadManagedWslEntryLatchedBeforeLaunchResolution(failureBucket);
        var launch = await AcquireLaunchAsync(normalizedRequest, normalizedWorkspacePath, cancellationToken).ConfigureAwait(false);
        LeaseEntry? entry = null;
        WorkspaceLeaseState? workspaceState = null;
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
                else if (launch.LeaseKey.TargetBucket.AcquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl)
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

            if (postReadinessRunnerFailure is not null)
            {
                workspaceState = null!;
            }
            else
            {
                entry!.RefCount++;
                workspaceState = entry.AcquireWorkspace(normalizedWorkspacePath);
            }
        }

        if (postReadinessRunnerFailure is not null)
        {
            var latchedStartupFailure = TryLatchStartupFailure(failureBucket, "post-readiness runner liveness", postReadinessRunnerFailure);
            throw latchedStartupFailure ?? postReadinessRunnerFailure;
        }

        if (entry is null || workspaceState is null)
        {
            throw new InvalidOperationException("Failed to acquire an OpenCode sidecar lease entry.");
        }

        IOpenCodeServerProcess process;
        try
        {
            process = await entry.StartupTask.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await ReleaseAsync(entry, workspaceState).ConfigureAwait(false);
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
            await ReleaseAsync(entry, workspaceState).ConfigureAwait(false);
            throw latchedFailure;
        }

        if (!process.IsRunning)
        {
            var startupFailure = new InvalidOperationException("The shared OpenCode sidecar process exited before it could be leased.");
            var latchedStartupFailure = TryLatchStartupFailure(failureBucket, "process readiness", startupFailure);
            await ReleaseAsync(entry, workspaceState).ConfigureAwait(false);
            throw latchedStartupFailure ?? startupFailure;
        }

        OpenCodeGlobalEventHub globalEventHub;
        lock (_sync)
        {
            globalEventHub = entry.GetOrCreateGlobalEventHub(process.Endpoint, () => process.IsRunning);
        }

        return new OpenCodeSidecarLease(
            process.Endpoint,
            () => ReleaseAsync(entry, workspaceState),
            globalEventHub,
            workspaceState.BootstrapCache,
            entry.SlowLaneLimiter,
            entry.Credentials,
            entry.Provenance,
            () => process.IsRunning);
    }

    private async Task<OpenCodeSidecarLaunch> AcquireLaunchAsync(
        OpenCodeSidecarLeaseRequest request,
        string normalizedWorkspacePath,
        CancellationToken cancellationToken)
    {
        var key = CreateLaunchResolutionKey(request, normalizedWorkspacePath);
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

    private void ThrowIfDeadManagedWslEntryLatchedBeforeLaunchResolution(OpenCodeSidecarTargetLeaseBucket failureBucket)
    {
        Exception? latchedStartupFailure = null;
        lock (_sync)
        {
            ThrowIfStartupFailureLatchedLocked(failureBucket);
            if (failureBucket.AcquisitionKind != OpenCodeRuntimeAcquisitionKind.ManagedWsl)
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

    private async Task<OpenCodeSidecarLaunch> CreateAndTrackLaunchAsync(OpenCodeSidecarLeaseRequest request, LaunchResolutionEntry entry)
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

    private async Task<IOpenCodeServerProcess> StartAndTrackAsync(OpenCodeSidecarLaunch launch, CancellationToken cancellationToken)
    {
        IOpenCodeServerProcess process;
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
            _ = OpenCodeSidecarConnectionSecurity.ValidateBuiltInEndpoint(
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

    private void ThrowIfStartupFailureLatched(OpenCodeSidecarTargetLeaseBucket bucket)
    {
        lock (_sync)
        {
            ThrowIfStartupFailureLatchedLocked(bucket);
        }
    }

    private void ThrowIfStartupFailureLatchedLocked(OpenCodeSidecarTargetLeaseBucket bucket)
    {
        if (_startupFailureLatches.TryGetValue(bucket, out var latch))
        {
            throw latch.CreateException();
        }
    }

    private Exception? TryLatchStartupFailure(
        OpenCodeSidecarTargetLeaseBucket bucket,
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
        OpenCodeSidecarTargetLeaseBucket bucket,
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
        if (IsManagerOwnedCancellationFailure(exception, managerOwnedCancellationToken))
        {
            return null;
        }

        if (exception is OperationCanceledException)
        {
            return new OpenCodeBuiltInSidecarStartupException(
                $"OpenCode sidecar {stage} was canceled before manager-owned cancellation was requested.",
                exception);
        }

        return new OpenCodeBuiltInSidecarStartupException(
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

    private async ValueTask ReleaseAsync(LeaseEntry entry, WorkspaceLeaseState workspaceState)
    {
        IOpenCodeServerProcess? processToDispose = null;
        OpenCodeGlobalEventHub? hubToDispose = null;
        var disposeCancellation = true;
        lock (_sync)
        {
            if (entry.RefCount > 0)
            {
                entry.RefCount--;
            }

            entry.ReleaseWorkspace(workspaceState);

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

    private static string NormalizeWorkspacePath(string path)
    {
        if (path.StartsWith('/'))
        {
            return NormalizeLinuxWorkspacePath(path);
        }

        return Path.GetFullPath(path)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private static string NormalizeLinuxWorkspacePath(string path)
    {
        var normalized = path.Trim();
        return normalized == "/" ? normalized : normalized.TrimEnd('/');
    }

    private static OpenCodeSidecarLaunchResolutionKey CreateLaunchResolutionKey(OpenCodeSidecarLeaseRequest request, string normalizedWorkspacePath)
    {
        var devSourceEnabled = IsDevSourceLaunchEnabled();
        return new OpenCodeSidecarLaunchResolutionKey(
            CreateTargetBucket(request),
            request.Hostname.Trim().ToLowerInvariant(),
            request.Port,
            request.PureMode,
            request.StreamDiagnosticsEnabled,
            request.StreamDiagnosticsSchemaMarker,
            devSourceEnabled ? normalizedWorkspacePath : string.Empty,
            Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT") ?? string.Empty,
            OpenCodeSidecarLeaseKeyFactory.CreateLaunchEnvironmentFingerprint(),
            NormalizeSidecarEnvironmentRoot(request),
            NormalizeManagedWslStateScope(request.ManagedWslStateScope));
    }

    internal static OpenCodeSidecarTargetLeaseBucket CreateTargetBucket(OpenCodeSidecarLeaseRequest request)
    {
        if (request.TargetKind == OpenCodeRuntimeTargetKind.WslDistro
            && ((request.AcquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl
                 && !OpenCodeManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(request.TargetAuthority))
                || (request.TargetAuthority is not null
                    && !OpenCodeManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(request.TargetAuthority))))
        {
            throw new InvalidOperationException("WSL target authority must be exactly 'Ubuntu' or 'Ubuntu-' followed by ASCII letters, digits, dot, underscore, or hyphen.");
        }

        return new OpenCodeSidecarTargetLeaseBucket(
            request.AcquisitionKind,
            request.TargetKind,
            request.TargetAuthority ?? string.Empty,
            request.AcquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl
                ? NormalizeManagedWslStateScope(request.ManagedWslStateScope)
                : string.Empty);
    }

    private static bool IsDevSourceLaunchEnabled()
    {
        var value = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        return string.Equals(value, "1", StringComparison.Ordinal)
               || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
               || string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase);
    }

    internal static string NormalizeSidecarEnvironmentRoot(OpenCodeSidecarLeaseRequest request)
    {
        if (request.AcquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl)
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

    internal static string NormalizeManagedWslStateScope(OpenCodeManagedWslStateScope? stateScope)
    {
        return stateScope is null
            ? string.Empty
            : stateScope.Identity;
    }

    private sealed class LaunchResolutionEntry(OpenCodeSidecarLaunchResolutionKey key)
    {
        private bool _cancellationCancelRequested;
        private bool _cancellationDisposed;

        public OpenCodeSidecarLaunchResolutionKey Key { get; } = key;

        public CancellationTokenSource Cancellation { get; } = new();

        public Task<OpenCodeSidecarLaunch> Task { get; set; } = System.Threading.Tasks.Task.FromCanceled<OpenCodeSidecarLaunch>(new CancellationToken(true));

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
                + "Further built-in sidecar startup attempts are disabled for the same acquisition target until OpenCodeRuntime.ResetBuiltInSidecarStartupFailure() is called or the app restarts.",
                Exception);
        }
    }

    private sealed class LeaseEntry(OpenCodeSidecarLeaseKey key, OpenCodeSidecarConnectionCredentials? credentials, OpenCodeRuntimeDiagnosticSidecarProvenance provenance)
    {
        private readonly Dictionary<string, WorkspaceLeaseState> _workspaces = new(CreateWorkspaceStateComparer(key.TargetBucket));

        public OpenCodeSidecarLeaseKey Key { get; } = key;

        public OpenCodeSidecarConnectionCredentials? Credentials { get; } = credentials;

        public OpenCodeRuntimeDiagnosticSidecarProvenance Provenance { get; } = provenance;

        public CancellationTokenSource Cancellation { get; } = new();

        public Task<IOpenCodeServerProcess> StartupTask { get; set; } = Task.FromCanceled<IOpenCodeServerProcess>(new CancellationToken(true));

        public int RefCount { get; set; }

        public OpenCodeGlobalEventHub? GlobalEventHub { get; set; }

        public OpenCodeSlowLaneLimiter SlowLaneLimiter { get; } = new();

        public OpenCodeGlobalEventHub GetOrCreateGlobalEventHub(Uri endpoint, Func<bool> processIsRunning)
        {
            var isManagedWsl = Key.TargetBucket.AcquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl;
            return GlobalEventHub ??= new OpenCodeGlobalEventHub(
                endpoint,
                credentials: Credentials,
                isEndpointRunning: isManagedWsl ? processIsRunning : null);
        }

        public WorkspaceLeaseState AcquireWorkspace(string normalizedWorkspacePath)
        {
            if (!_workspaces.TryGetValue(normalizedWorkspacePath, out var workspaceState))
            {
                workspaceState = new WorkspaceLeaseState(normalizedWorkspacePath);
                _workspaces[normalizedWorkspacePath] = workspaceState;
            }

            workspaceState.RefCount++;
            return workspaceState;
        }

        public void ReleaseWorkspace(WorkspaceLeaseState workspaceState)
        {
            if (workspaceState.RefCount > 0)
            {
                workspaceState.RefCount--;
            }

            if (workspaceState.RefCount == 0)
            {
                _workspaces.Remove(workspaceState.NormalizedWorkspacePath);
            }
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

        private static StringComparer CreateWorkspaceStateComparer(OpenCodeSidecarTargetLeaseBucket targetBucket)
        {
            return targetBucket.AcquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl
                   || targetBucket.TargetKind == OpenCodeRuntimeTargetKind.WslDistro
                ? StringComparer.Ordinal
                : OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        }
    }

    private sealed class WorkspaceLeaseState(string normalizedWorkspacePath)
    {
        public string NormalizedWorkspacePath { get; } = normalizedWorkspacePath;

        public int RefCount { get; set; }

        public OpenCodeRuntimeBootstrapCache BootstrapCache { get; } = new();
    }
}

internal sealed class OpenCodeServerProcessFactory : IOpenCodeSidecarProcessFactory
{
    public Task<OpenCodeSidecarLaunch> CreateLaunchAsync(OpenCodeSidecarLeaseRequest request, CancellationToken cancellationToken)
    {
        return OpenCodeServerProcess.CreateLaunchAsync(request, cancellationToken);
    }

    public async Task<IOpenCodeServerProcess> StartAsync(OpenCodeSidecarLaunch launch, CancellationToken cancellationToken)
    {
        return await OpenCodeServerProcess.StartAsync(launch, cancellationToken).ConfigureAwait(false);
    }
}

internal static class OpenCodeSidecarLeaseKeyFactory
{
    private static readonly string[] LaunchEnvironmentKeys =
    [
        "OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH",
        "OPENCODE_AVALONIA_UPSTREAM_ROOT",
        "OPENCODE_AVALONIA_BUN_PATH",
        "OPENCODE_API_KEY",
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
        OpenCodeRuntimeStreamDiagnostics.EnvironmentVariableName,
    ];

    public static OpenCodeSidecarLeaseKey Create(
        OpenCodeSidecarLeaseRequest request,
        string selectedExecutableIdentity,
        string selectedVersion,
        OpenCodeRuntimeSidecarIdentityKind selectedIdentityKind,
        string expectedForkSourceCommit)
    {
        return new OpenCodeSidecarLeaseKey(
            OpenCodeSharedSidecarLeaseManager.CreateTargetBucket(request),
            request.Hostname.Trim().ToLowerInvariant(),
            request.Port,
            request.PureMode,
            selectedExecutableIdentity,
            selectedVersion,
            selectedIdentityKind,
            expectedForkSourceCommit,
            request.StreamDiagnosticsEnabled,
            request.StreamDiagnosticsSchemaMarker,
            CreateLaunchEnvironmentFingerprint(),
            OpenCodeSharedSidecarLeaseManager.NormalizeSidecarEnvironmentRoot(request),
            OpenCodeSharedSidecarLeaseManager.NormalizeManagedWslStateScope(request.ManagedWslStateScope));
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
