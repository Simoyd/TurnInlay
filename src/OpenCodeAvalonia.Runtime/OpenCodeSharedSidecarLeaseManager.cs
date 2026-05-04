using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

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
    bool PureMode);

internal sealed record OpenCodeSidecarLeaseKey(
    string Hostname,
    int Port,
    bool PureMode,
    string SelectedExecutableIdentity,
    string SelectedVersion,
    OpenCodeRuntimeSidecarIdentityKind SelectedIdentityKind,
    string ExpectedForkSourceCommit,
    string LaunchEnvironmentFingerprint);

internal sealed record OpenCodeSidecarLaunch(
    ProcessStartInfo StartInfo,
    string Description,
    OpenCodeSidecarLeaseKey LeaseKey);

internal sealed class OpenCodeSidecarLease : IAsyncDisposable
{
    private readonly Func<ValueTask> _release;
    private int _released;

    internal OpenCodeSidecarLease(
        Uri endpoint,
        Func<ValueTask> release,
        OpenCodeGlobalEventHub? globalEventHub = null,
        OpenCodeRuntimeBootstrapCache? bootstrapCache = null)
    {
        Endpoint = endpoint;
        _release = release;
        GlobalEventHub = globalEventHub;
        BootstrapCache = bootstrapCache;
    }

    public Uri Endpoint { get; }

    internal OpenCodeGlobalEventHub? GlobalEventHub { get; }

    internal OpenCodeRuntimeBootstrapCache? BootstrapCache { get; }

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
    private readonly IOpenCodeSidecarProcessFactory _processFactory;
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

        var launch = await _processFactory.CreateLaunchAsync(request, cancellationToken).ConfigureAwait(false);
        var normalizedWorkspacePath = NormalizeWorkspacePath(request.NormalizedWorkspacePath);
        LeaseEntry entry;
        lock (_sync)
        {
            if (_entries.TryGetValue(launch.LeaseKey, out var existing) && existing.CanAcquire)
            {
                entry = existing;
                entry.RefCount++;
            }
            else
            {
                entry = new LeaseEntry(launch.LeaseKey);
                entry.RefCount = 1;
                entry.StartupTask = StartAndTrackAsync(launch, entry.Cancellation.Token);
                _entries[launch.LeaseKey] = entry;
            }

            entry.AddWorkspaceReference(normalizedWorkspacePath);
        }

        IOpenCodeServerProcess process;
        try
        {
            process = await entry.StartupTask.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await ReleaseAsync(entry, normalizedWorkspacePath).ConfigureAwait(false);
            throw;
        }

        if (!process.IsRunning)
        {
            await ReleaseAsync(entry, normalizedWorkspacePath).ConfigureAwait(false);
            throw new InvalidOperationException("The shared OpenCode sidecar process exited before it could be leased.");
        }

        OpenCodeGlobalEventHub globalEventHub;
        OpenCodeRuntimeBootstrapCache bootstrapCache;
        lock (_sync)
        {
            globalEventHub = entry.GetOrCreateGlobalEventHub(process.Endpoint);
            bootstrapCache = entry.GetOrCreateBootstrapCache(normalizedWorkspacePath);
        }

        return new OpenCodeSidecarLease(process.Endpoint, () => ReleaseAsync(entry, normalizedWorkspacePath), globalEventHub, bootstrapCache);
    }

    private async Task<IOpenCodeServerProcess> StartAndTrackAsync(OpenCodeSidecarLaunch launch, CancellationToken cancellationToken)
    {
        var process = await _processFactory.StartAsync(launch, cancellationToken).ConfigureAwait(false);
        Interlocked.Increment(ref _startedProcessCount);
        return process;
    }

    private async ValueTask ReleaseAsync(LeaseEntry entry, string normalizedWorkspacePath)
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

            entry.ReleaseWorkspaceReference(normalizedWorkspacePath);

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

    private sealed class LeaseEntry(OpenCodeSidecarLeaseKey key)
    {
        private readonly Dictionary<string, int> _workspaceRefCounts = new(CreatePathComparer());
        private readonly Dictionary<string, OpenCodeRuntimeBootstrapCache> _bootstrapCaches = new(CreatePathComparer());

        public OpenCodeSidecarLeaseKey Key { get; } = key;

        public CancellationTokenSource Cancellation { get; } = new();

        public Task<IOpenCodeServerProcess> StartupTask { get; set; } = Task.FromCanceled<IOpenCodeServerProcess>(new CancellationToken(true));

        public int RefCount { get; set; }

        public OpenCodeGlobalEventHub? GlobalEventHub { get; set; }

        public OpenCodeGlobalEventHub GetOrCreateGlobalEventHub(Uri endpoint)
        {
            return GlobalEventHub ??= new OpenCodeGlobalEventHub(endpoint);
        }

        public OpenCodeRuntimeBootstrapCache GetOrCreateBootstrapCache(string normalizedWorkspacePath)
        {
            if (!_bootstrapCaches.TryGetValue(normalizedWorkspacePath, out var cache))
            {
                cache = new OpenCodeRuntimeBootstrapCache();
                _bootstrapCaches[normalizedWorkspacePath] = cache;
            }

            return cache;
        }

        public void AddWorkspaceReference(string normalizedWorkspacePath)
        {
            _workspaceRefCounts.TryGetValue(normalizedWorkspacePath, out var count);
            _workspaceRefCounts[normalizedWorkspacePath] = count + 1;
        }

        public void ReleaseWorkspaceReference(string normalizedWorkspacePath)
        {
            if (!_workspaceRefCounts.TryGetValue(normalizedWorkspacePath, out var count))
            {
                return;
            }

            if (count <= 1)
            {
                _workspaceRefCounts.Remove(normalizedWorkspacePath);
                _bootstrapCaches.Remove(normalizedWorkspacePath);
                return;
            }

            _workspaceRefCounts[normalizedWorkspacePath] = count - 1;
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

    private static string NormalizeWorkspacePath(string path)
    {
        return Path.GetFullPath(path)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private static StringComparer CreatePathComparer()
    {
        return OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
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
        "OPENCODE_CONFIG",
        "OPENCODE_CONFIG_CONTENT",
        "OPENCODE_DISABLE_PROJECT_CONFIG",
    ];

    public static OpenCodeSidecarLeaseKey Create(
        OpenCodeSidecarLeaseRequest request,
        string selectedExecutableIdentity,
        string selectedVersion,
        OpenCodeRuntimeSidecarIdentityKind selectedIdentityKind,
        string expectedForkSourceCommit)
    {
        return new OpenCodeSidecarLeaseKey(
            request.Hostname.Trim().ToLowerInvariant(),
            request.Port,
            request.PureMode,
            selectedExecutableIdentity,
            selectedVersion,
            selectedIdentityKind,
            expectedForkSourceCommit,
            CreateLaunchEnvironmentFingerprint());
    }

    private static string CreateLaunchEnvironmentFingerprint()
    {
        var builder = new StringBuilder();
        foreach (var key in LaunchEnvironmentKeys.Order(StringComparer.Ordinal))
        {
            builder.Append(key).Append('\0').Append(Environment.GetEnvironmentVariable(key) ?? string.Empty).Append('\0');
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
    }
}
