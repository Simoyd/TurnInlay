using System.Reflection;
using System.Runtime.InteropServices;

namespace OpenCodeAvalonia.DumpMcp;

public sealed record Admission(string JobId, string State, int LifetimeSeconds, string Disclosure);
public sealed record ResultSummary(string JobId, string Recipe, string State, long CapturedBytes);
public sealed record ServerStatus(string ServerVersion, string ServerRuntime, AnalyzerIdentity Analyzer,
    string SupportedTarget, Limits Limits, string Admission,
    ResultSummary[] Results, string OutputPolicy, string DeploymentBoundary, UnicodeSmokeReport? UnicodeTest);

public sealed class JobService : IHostedService, IDisposable
{
    private readonly object gate = new();
    private readonly ServerConfiguration config;
    private readonly DumpInbox inbox;
    private readonly ResultStore results;
    private readonly IAnalyzerExecution runner;
    private bool stopping;
    private bool cleanupFailed;
    private string? activeId;
    private Task? activeTask;
    private CancellationTokenSource? activeStop;
    private TaskCompletionSource<TextWriter?>? activeInput;
    private readonly SemaphoreSlim inputGate = new(1);
    private string? stopReason;

    public JobService(ServerConfiguration config) : this(config, new AnalyzerRunner(config)) { }

    internal JobService(ServerConfiguration config, IAnalyzerExecution runner)
    {
        this.config = config;
        inbox = new(config);
        results = new(config);
        cleanupFailed = results.Inventory().Any(r => r.State == "cleanup_failed");
        this.runner = runner;
    }

    public Task StartAsync(CancellationToken cancellationToken) => runner.InitializeAsync(cancellationToken);

    public ServerStatus Status()
    {
        lock (gate)
            return new(Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown",
                RuntimeInformation.FrameworkDescription, runner.Identity, "Saved dumps supported by the installed CDB; runtime and command support belong to the debugger", config.Limits,
                stopping ? "stopping" : cleanupFailed ? "cleanup_failed" : results.UnclassifiedRetainedFiles ? "retention_review_required" : activeId is null ? "idle" : "busy",
                results.Inventory().Select(r => new ResultSummary(r.JobId, r.Recipe, r.State, r.CapturedBytes)).ToArray(),
                StoredResult.Disclosure,
                "Single trusted user; powerful debugger command transport, not a read-only or malicious-dump sandbox. Offline dump analysis only; no RAM ceiling or air-gap claim.",
                UnicodeSmoke.ReadReport(config));
    }

    public DumpPage ListDumps(string? cursor) => inbox.List(cursor);

    public Admission Open(string dumpId)
    {
        lock (gate)
        {
            if (stopping) throw new BoundaryException("server_stopping");
            if (cleanupFailed) throw new BoundaryException("cleanup_failed_admission_closed");
            if (runner.Identity.Readiness != "installed_not_verified") throw new BoundaryException(runner.Identity.Failure ?? "backend_not_ready");
            if (activeId is not null) throw new BoundaryException("busy");
            var lease = inbox.Acquire(dumpId);
            StoredResult result;
            try { result = results.Create("debugger-session"); }
            catch { lease.Dispose(); throw; }
            activeId = result.Receipt.JobId;
            activeStop = new();
            var input = new TaskCompletionSource<TextWriter?>(TaskCreationOptions.RunContinuationsAsynchronously);
            activeInput = input;
            stopReason = null;
            // Admission owns the task, never the HTTP request's cancellation token.
            activeTask = Task.Run(() => Execute(lease, result, input, activeStop.Token));
            return new(result.Receipt.JobId, "running", config.Limits.DeadlineSeconds, StoredResult.Disclosure);
        }
    }

    public async Task<object> Send(string id, string text, CancellationToken cancellation)
    {
        Task<TextWriter?> ready;
        lock (gate)
        {
            _ = results.Get(id);
            if (activeId != id || stopping) throw new BoundaryException("debugger_not_running");
            ready = activeInput!.Task;
        }
        await inputGate.WaitAsync(cancellation);
        try
        {
            var writer = await ready.WaitAsync(cancellation) ?? throw new BoundaryException("debugger_input_closed");
            lock (gate)
                if (activeId != id || stopping) throw new BoundaryException("debugger_not_running");
            // The only addition is Enter. No command parsing, rewriting, success detection or retry.
            await writer.WriteLineAsync(text.AsMemory(), cancellation);
            await writer.FlushAsync(cancellation);
            return new { jobId = id, state = "written", semanticStatus = "not_assessed" };
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException)
        { throw new BoundaryException("debugger_input_closed_or_failed"); }
        finally { inputGate.Release(); }
    }

    public ResultPage Read(string id, string? cursor)
    {
        lock (gate) return results.Get(id).Read(cursor, config.Limits.PageScalars);
    }

    public async Task<ResultPage> Cancel(string id)
    {
        Task? task;
        lock (gate)
        {
            var result = results.Get(id);
            if (result.Snapshot().State != "running") return result.Read(null, config.Limits.PageScalars);
            if (activeId != id) throw new BoundaryException("job_not_owned");
            stopReason ??= "cancelled";
            activeStop!.Cancel();
            task = activeTask;
        }
        if (task is not null) await task;
        return Read(id, null);
    }

    public object Forget(string id)
    {
        lock (gate)
        {
            if (id == activeId) throw new BoundaryException("result_active");
            results.Forget(id);
            return new { jobId = id, state = "forgotten", disclosure = StoredResult.Disclosure };
        }
    }

    private async Task Execute(DumpLease lease, StoredResult result, TaskCompletionSource<TextWriter?> input, CancellationToken cancellation)
    {
        using (lease)
        using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
        {
            deadline.CancelAfter(TimeSpan.FromSeconds(config.Limits.DeadlineSeconds));
            string state = "completed_invocation";
            string? failure = null;
            try
            {
                await runner.RunAsync(lease, result, writer => input.TrySetResult(writer), deadline.Token, () =>
                {
                    lock (gate) stopReason ??= "output_limited";
                    deadline.Cancel();
                });
            }
            catch (OperationCanceledException)
            {
                lock (gate) state = stopReason ?? "timed_out";
            }
            catch (Exception ex)
            {
                failure = ex is BoundaryException boundary ? boundary.Code : "analysis_failed";
                state = failure == "cleanup_failed" ? "cleanup_failed" : "failed_process_or_start";
            }
            lock (gate)
            {
                // A limit/cancel arriving at the final drain must not become a completed result.
                if (state == "completed_invocation" && deadline.IsCancellationRequested) state = stopReason ?? "timed_out";
                lock (result.Sync)
                {
                    result.Receipt.State = state;
                    result.Receipt.Ended = DateTimeOffset.UtcNow;
                    result.Receipt.Failure = failure;
                    result.Receipt.OutputComplete = !result.Receipt.OutputLimitExceeded &&
                        result.Receipt.LogEncoding == "utf16le-bom" &&
                        (state == "completed_invocation" ||
                        (failure == "analyzer_process_failed" && result.Receipt.Invocations.All(i => i.StreamsDrained && i.OwnedJobEmpty)));
                }
                try { result.Save(); }
                catch
                {
                    lock (result.Sync)
                    {
                        result.Receipt.State = "cleanup_failed";
                        result.Receipt.Failure = "result_persistence_failed";
                        result.Receipt.OutputComplete = false;
                    }
                    state = "cleanup_failed";
                }
                cleanupFailed |= state == "cleanup_failed";
                input.TrySetResult(null); // Release writes waiting on a failed/cancelled startup.
                activeInput = null;
                activeId = null;
                activeStop?.Dispose();
                activeStop = null;
            }
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        Task? task;
        lock (gate)
        {
            stopping = true;
            stopReason ??= "cancelled";
            activeStop?.Cancel();
            task = activeTask;
        }
        // Cleanup owns its fixed five-second budget, independently of an already-cancelled host token.
        if (task is not null) await task;
    }

    public void Dispose() { results.Dispose(); activeStop?.Dispose(); }
}
