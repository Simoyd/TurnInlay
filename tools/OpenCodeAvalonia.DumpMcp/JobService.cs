using System.Reflection;
using System.Runtime.InteropServices;

namespace OpenCodeAvalonia.DumpMcp;

public sealed record Admission(string SessionId, string JobId, string State, int IdleSeconds, string Disclosure);
public sealed record SessionSummary(string SessionId, string Name, string State, string? JobId,
    double? IdleSecondsRemaining, string? LastRunState);
public sealed record SessionPage(SessionSummary[] Entries, string? NextCursor);
public sealed record ResultSummary(string JobId, string Recipe, string State, long CapturedBytes);
public sealed record ServerStatus(string ServerVersion, string ServerRuntime, AnalyzerIdentity Analyzer,
    string SupportedTarget, Limits Limits, string Admission, int ActiveSessions, int CachedSessions,
    ResultSummary[] Results, string OutputPolicy, string DeploymentBoundary, UnicodeSmokeReport? UnicodeTest);

public sealed class JobService : IHostedService, IDisposable
{
    private sealed class Session(string path, FileIdentity identity, string name)
    {
        public string Id { get; } = Guid.NewGuid().ToString("N");
        public string Path { get; } = path;
        public FileIdentity Identity { get; } = identity;
        public string Name { get; } = name;
        public Run? Current;
        public bool Closing;
        public string? LastRunState;
    }

    private sealed class Run(StoredResult result, DumpLease lease)
    {
        public StoredResult Result { get; } = result;
        public DumpLease Lease { get; } = lease;
        public CancellationTokenSource Stop { get; } = new();
        public SemaphoreSlim InputGate { get; } = new(1);
        public TaskCompletionSource<AnalyzerInput?> Input { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Done { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public ITimer? Timer;
        public long LastActivity;
        public string? StopReason;
        public bool Finished;
    }

    // Serializes registry/retention lifetime, never analyzer I/O or reap/drain.
    private readonly object gate = new();
    private readonly Dictionary<string, Session> sessions = new(StringComparer.Ordinal);
    private readonly ServerConfiguration config;
    private readonly ResultStore results;
    private readonly IAnalyzerExecution runner;
    private readonly TimeProvider clock;
    private bool stopping, cleanupFailed, disposed;

    public JobService(ServerConfiguration config) : this(config, new AnalyzerRunner(config), TimeProvider.System) { }
    internal JobService(ServerConfiguration config, IAnalyzerExecution runner, TimeProvider? clock = null)
    {
        config.Validate();
        this.config = config;
        this.runner = runner;
        this.clock = clock ?? TimeProvider.System;
        results = new(config);
        cleanupFailed = results.Inventory().Any(r => r.State == "cleanup_failed");
    }

    public Task StartAsync(CancellationToken cancellationToken) => runner.InitializeAsync(cancellationToken);

    public ServerStatus Status()
    {
        lock (gate)
        {
            var active = sessions.Values.Count(s => s.Current is { Finished: false });
            var cached = sessions.Values.Count(s => !s.Closing && (s.Current is null ||
                (s.Current.Finished && s.Current.Result.Receipt.State != "cleanup_failed")));
            var admission = stopping ? "stopping" : cleanupFailed ? "cleanup_failed" :
                results.UnclassifiedRetainedFiles ? "retention_review_required" :
                sessions.Count >= config.Limits.MaxSessions ? "session_capacity" : "available";
            return new(Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown",
                RuntimeInformation.FrameworkDescription, runner.Identity,
                "Saved dumps supported by installed CDB; command/runtime support belongs to the debugger", config.Limits,
                admission, active, cached,
                results.Inventory().Select(r => new ResultSummary(r.JobId, r.Recipe, r.State, r.CapturedBytes)).ToArray(),
                StoredResult.Disclosure,
                "Single trusted user; independent sessions, not separate security tenants or a read-only sandbox. Offline local-file analysis only; no RAM ceiling or air-gap claim.",
                UnicodeSmoke.ReadReport(config));
        }
    }

    public SessionPage ListSessions(string? cursor)
    {
        lock (gate)
        {
            if (cursor is not null) SafePaths.Id(cursor);
            var page = sessions.Values.OrderBy(s => s.Id, StringComparer.Ordinal)
                .Where(s => cursor is null || string.CompareOrdinal(s.Id, cursor) > 0)
                .Take(config.Limits.DiscoveryEntries + 1).ToArray();
            var entries = page.Take(config.Limits.DiscoveryEntries).Select(Summary).ToArray();
            return new(entries, page.Length > entries.Length ? entries[^1].SessionId : null);
        }
    }

    public Admission Open(string path, string? name = null)
    {
        name ??= "Dump session";
        if (name.Length > 80 || name.Any(char.IsControl) || name.Contains('\\') || name.Contains('/'))
            throw new BoundaryException("invalid_session_name");
        lock (gate) CheckAdmission(newSession: true);
        var lease = DumpLease.Open(path);
        try
        {
            lock (gate)
            {
                CheckAdmission(newSession: true);
                var session = new Session(lease.RequestedPath, lease.Identity, name);
                var result = results.Create("debugger-session");
                StartRun(session, result, lease);
                sessions.Add(session.Id, session);
                return Reply(session, "opened");
            }
        }
        catch { lease.Dispose(); throw; }
    }

    public async Task<Admission> Refresh(string id, CancellationToken cancellation = default)
    {
        Session session;
        Run? observed;
        lock (gate)
        {
            session = GetSession(id);
            if (session.Closing || stopping) throw new BoundaryException("session_closing");
            observed = session.Current;
        }
        if (observed is { Finished: false })
        {
            await observed.Input.Task.WaitAsync(cancellation).ConfigureAwait(false);
            lock (gate)
            {
                RequireSameSession(session);
                if (ReferenceEquals(session.Current, observed) && Live(observed))
                {
                    Renew(observed);
                    return Reply(session, "preserved");
                }
            }
            await observed.Done.Task.WaitAsync(cancellation).ConfigureAwait(false);
        }

        var lease = DumpLease.Open(session.Path, session.Identity);
        bool transferred = false;
        try
        {
            lock (gate)
            {
                RequireSameSession(session);
                CheckAdmission(newSession: false);
                // A competing refresh already replaced this run. Never launch a duplicate.
                if (!ReferenceEquals(session.Current, observed) && session.Current is not null)
                {
                    if (Live(session.Current)) { Renew(session.Current); return Reply(session, "preserved"); }
                    return Reply(session, "reopened");
                }
                var result = results.Create("debugger-session");
                StartRun(session, result, lease);
                transferred = true;
                return Reply(session, "reopened");
            }
        }
        finally { if (!transferred) lease.Dispose(); }
    }

    public async Task<object> Send(string id, string text, CancellationToken cancellation)
    {
        Session session;
        Run run;
        CancellationToken runToken;
        lock (gate)
        {
            session = GetSession(id);
            run = session.Current ?? throw new BoundaryException("session_inactive_refresh_required");
            RequireWritable(session, run);
            runToken = run.Stop.Token;
        }
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellation, runToken);
        bool entered = false, writing = false;
        try
        {
            await run.InputGate.WaitAsync(linked.Token).ConfigureAwait(false);
            entered = true;
            var input = await run.Input.Task.WaitAsync(linked.Token).ConfigureAwait(false)
                ?? throw new BoundaryException("debugger_input_closed");
            lock (gate)
            {
                RequireSameSession(session);
                RequireWritable(session, run);
                if (!input.IsAlive()) throw new BoundaryException("debugger_input_closed");
            }
            writing = true;
            await input.Writer.WriteLineAsync(text.AsMemory(), linked.Token).ConfigureAwait(false);
            await input.Writer.FlushAsync(linked.Token).ConfigureAwait(false);
            lock (gate)
                if (!session.Closing && ReferenceEquals(session.Current, run) && Live(run)) Renew(run);
            return new { sessionId = id, jobId = run.Result.Receipt.JobId, state = "written", semanticStatus = "not_assessed" };
        }
        catch (OperationCanceledException)
        {
            // A cancelled write may leave half a line in the worker/CDB pipe. Do not let
            // a later command complete that prefix. Cancellation before writing is harmless.
            if (writing) { lock (gate) StopRun(run, "input_failed"); }
            if (runToken.IsCancellationRequested && !cancellation.IsCancellationRequested)
                throw new BoundaryException("session_inactive_refresh_required");
            throw;
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException)
        {
            if (writing) { lock (gate) StopRun(run, "input_failed"); }
            throw new BoundaryException("debugger_input_closed_or_failed");
        }
        finally { if (entered) run.InputGate.Release(); }
    }

    public ResultPage Read(string id, string? cursor)
    {
        lock (gate)
        {
            // The same gate excludes Forget while files are in use by this bounded read.
            var page = results.Get(id).Read(cursor, config.Limits.PageScalars);
            var session = sessions.Values.FirstOrDefault(s => s.Current?.Result.Receipt.JobId == id);
            if (session is { Closing: false, Current: { } run } && !stopping &&
                !run.Finished && run.StopReason is null && (!run.Input.Task.IsCompleted || Live(run))) Renew(run);
            return page;
        }
    }

    public async Task<object> Close(string id)
    {
        Session session;
        Run? run;
        lock (gate)
        {
            session = GetSession(id);
            session.Closing = true;
            run = session.Current;
            if (run is { Finished: false }) StopRun(run, "cancelled");
        }
        if (run is not null) await run.Done.Task.ConfigureAwait(false);
        lock (gate)
        {
            if (run?.Result.Receipt.State == "cleanup_failed") throw new BoundaryException("cleanup_failed");
            sessions.Remove(id);
            return new { sessionId = id, jobId = run?.Result.Receipt.JobId, state = "closed" };
        }
    }

    public object Forget(string id)
    {
        lock (gate)
        {
            if (sessions.Values.Any(s => s.Current is { Finished: false } run && run.Result.Receipt.JobId == id))
                throw new BoundaryException("result_active");
            results.Forget(id);
            foreach (var session in sessions.Values)
                if (session.Current?.Result.Receipt.JobId == id) session.Current = null;
            return new { jobId = id, state = "forgotten", disclosure = StoredResult.Disclosure };
        }
    }

    private void StartRun(Session session, StoredResult result, DumpLease lease)
    {
        var run = new Run(result, lease) { LastActivity = clock.GetTimestamp() };
        try
        {
            run.Timer = clock.CreateTimer(_ => Expire(session, run), null,
                TimeSpan.FromSeconds(config.Limits.IdleSeconds), Timeout.InfiniteTimeSpan);
        }
        catch
        {
            run.Stop.Dispose();
            lock (result.Sync)
            {
                result.Receipt.State = "failed_process_or_start";
                result.Receipt.Failure = "idle_timer_start_failed";
                result.Receipt.Ended = DateTimeOffset.UtcNow;
            }
            try { result.Save(); } catch { cleanupFailed = true; }
            throw;
        }
        session.Current = run;
        _ = Task.Run(() => Execute(session, run));
    }

    private async Task Execute(Session session, Run run)
    {
        string state = "completed_invocation";
        string? failure = null;
        try
        {
            await runner.RunAsync(run.Lease, run.Result, input => run.Input.TrySetResult(input), run.Stop.Token,
                () => { lock (gate) StopRun(run, "output_limited"); }).ConfigureAwait(false);
        }
        catch (OperationCanceledException) { lock (gate) state = run.StopReason ?? "cancelled"; }
        catch (Exception ex)
        {
            failure = ex is BoundaryException boundary ? boundary.Code : "analysis_failed";
            state = failure == "cleanup_failed" ? "cleanup_failed" : "failed_process_or_start";
        }
        lock (gate)
        {
            run.Timer!.Dispose();
            // Also releases queued sends on native exit; never applies to a replacement run.
            run.Stop.Cancel();
            run.Input.TrySetResult(null);
            if (state == "completed_invocation" && run.StopReason is not null) state = run.StopReason;
            lock (run.Result.Sync)
            {
                var receipt = run.Result.Receipt;
                receipt.State = state;
                receipt.Ended = DateTimeOffset.UtcNow;
                receipt.Failure = failure;
                receipt.OutputComplete = !receipt.OutputLimitExceeded && receipt.LogEncoding == "utf16le-bom" &&
                    (state == "completed_invocation" ||
                     (failure == "analyzer_process_failed" && receipt.Invocations.All(i => i.StreamsDrained && i.OwnedJobEmpty)));
            }
            try
            {
                if (state != "cleanup_failed") run.Lease.Dispose();
                run.Result.Save();
            }
            catch
            {
                state = "cleanup_failed";
                lock (run.Result.Sync)
                {
                    run.Result.Receipt.State = state;
                    run.Result.Receipt.Failure = "result_persistence_failed";
                    run.Result.Receipt.OutputComplete = false;
                }
            }
            cleanupFailed |= state == "cleanup_failed";
            if (ReferenceEquals(session.Current, run)) session.LastRunState = state;
            run.Finished = true;
            run.Stop.Dispose();
            run.Done.TrySetResult();
        }
    }

    private void Expire(Session session, Run run)
    {
        lock (gate)
        {
            if (session.Closing || !ReferenceEquals(session.Current, run) || run.Finished || run.StopReason is not null) return;
            var remaining = TimeSpan.FromSeconds(config.Limits.IdleSeconds) - clock.GetElapsedTime(run.LastActivity);
            if (remaining > TimeSpan.Zero) run.Timer!.Change(remaining, Timeout.InfiniteTimeSpan);
            else StopRun(run, "idle_expired");
        }
    }

    private void Renew(Run run)
    {
        run.LastActivity = clock.GetTimestamp();
        run.Timer!.Change(TimeSpan.FromSeconds(config.Limits.IdleSeconds), Timeout.InfiniteTimeSpan);
    }

    private static bool Live(Run run) => !run.Finished && run.StopReason is null &&
        run.Input.Task.IsCompletedSuccessfully && run.Input.Task.Result?.IsAlive() == true;

    private static void StopRun(Run run, string reason)
    {
        if (run.Finished) return;
        run.StopReason ??= reason;
        run.Stop.Cancel();
    }

    private Session GetSession(string id) => sessions.TryGetValue(SafePaths.Id(id), out var session)
        ? session : throw new BoundaryException("unknown_session");
    private void RequireSameSession(Session session)
    {
        if (!ReferenceEquals(GetSession(session.Id), session) || session.Closing || stopping)
            throw new BoundaryException("session_closing");
    }
    private void RequireWritable(Session session, Run run)
    {
        if (stopping || session.Closing || !ReferenceEquals(session.Current, run) || run.Finished || run.StopReason is not null)
            throw new BoundaryException("session_inactive_refresh_required");
    }
    private void CheckAdmission(bool newSession)
    {
        if (stopping) throw new BoundaryException("server_stopping");
        if (cleanupFailed) throw new BoundaryException("cleanup_failed_admission_closed");
        if (runner.Identity.Readiness != "installed_not_verified") throw new BoundaryException(runner.Identity.Failure ?? "backend_not_ready");
        if (newSession && sessions.Count >= config.Limits.MaxSessions) throw new BoundaryException("session_capacity_close_session");
    }
    private Admission Reply(Session session, string state) =>
        new(session.Id, session.Current!.Result.Receipt.JobId, state, config.Limits.IdleSeconds, StoredResult.Disclosure);
    private SessionSummary Summary(Session session)
    {
        var run = session.Current;
        var state = run?.Result.Receipt.State == "cleanup_failed" ? "cleanup_failed" : session.Closing ? "closing" :
            run is null || run.Finished ? "cached" : run.StopReason is not null ? "stopping" : Live(run) ? "active" :
            run.Input.Task.IsCompleted ? "draining" : "opening";
        return new(session.Id, session.Name, state, run?.Result.Receipt.JobId,
            state is "active" or "opening" ? Math.Max(0, config.Limits.IdleSeconds - clock.GetElapsedTime(run!.LastActivity).TotalSeconds) : null,
            session.LastRunState);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        Task[] pending;
        lock (gate)
        {
            stopping = true;
            var runs = sessions.Values.Select(s => s.Current).OfType<Run>().ToArray();
            foreach (var run in runs) StopRun(run, "cancelled");
            pending = runs.Select(r => r.Done.Task).ToArray();
        }
        // Signal all first. Each existing run owner supplies its fixed cleanup budget.
        await Task.WhenAll(pending).ConfigureAwait(false);
    }

    public void Dispose()
    {
        if (disposed) return;
        StopAsync(default).GetAwaiter().GetResult();
        lock (gate)
        {
            foreach (var session in sessions.Values) session.Current?.Lease.Dispose();
            sessions.Clear();
            results.Dispose();
            disposed = true;
        }
    }
}
