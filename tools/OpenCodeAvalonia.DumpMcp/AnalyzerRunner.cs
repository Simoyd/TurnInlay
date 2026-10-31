using System.Diagnostics;
using System.Text;
using System.Threading.Channels;

namespace OpenCodeAvalonia.DumpMcp;

public sealed record AnalyzerIdentity(string Readiness, string? InstalledVersion, string? ActualRuntime, string? Failure);
internal sealed record InvocationOutcome(int WorkerExit, int? AnalyzerExit, bool CleanupFailed);

internal interface IAnalyzerExecution
{
    AnalyzerIdentity Identity { get; }
    Task InitializeAsync(CancellationToken cancellation);
    Task RunAsync(DumpLease dump, InspectionRecipe? recipe, StoredResult result, CancellationToken cancellation, Action outputLimitReached);
}

internal sealed class AnalyzerRunner(ServerConfiguration config) : IAnalyzerExecution
{
    private AnalyzerIdentity identity = new("not_probed", null, null, null);
    public AnalyzerIdentity Identity => Volatile.Read(ref identity);
    private string Scratch => Path.Combine(config.StateRoot, "scratch");

    public async Task InitializeAsync(CancellationToken cancellation)
    {
        if (!OperatingSystem.IsWindows() || System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture != System.Runtime.InteropServices.Architecture.X64)
        {
            identity = new("unavailable", null, null, "windows_x64_required");
            return;
        }
        try
        {
            ValidateInstallation();
            PrepareDirectories();
            var version = new StringBuilder();
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            deadline.CancelAfter(TimeSpan.FromSeconds(config.Limits.DeadlineSeconds));
            var result = await Invoke(new(config.AnalyzerPath, null, [], false, Scratch, config.Limits.CleanupSeconds), "version", null,
                null, deadline.Token, value =>
                {
                    if (value.Kind == "output")
                    {
                        var bytes = Convert.FromBase64String(value.Data!);
                        if (version.Length + bytes.Length > 65536) throw new BoundaryException("version_output_exceeded");
                        version.Append(Encoding.UTF8.GetString(bytes));
                    }
                });
            var text = version.ToString().Trim();
            if (result.CleanupFailed || result.WorkerExit != 0 || result.AnalyzerExit != 0 ||
                !(text == ServerConfiguration.AnalyzerVersion || text.StartsWith(ServerConfiguration.AnalyzerVersion + "+", StringComparison.Ordinal)))
                throw new BoundaryException("analyzer_version_or_launch_failed");
            identity = new("ready", ServerConfiguration.AnalyzerVersion, Identity.ActualRuntime, null);
        }
        catch (Exception ex)
        {
            identity = new("unavailable", null, null, ex is BoundaryException boundary ? boundary.Code : "analyzer_prerequisite_failed");
        }
    }

    public async Task RunAsync(DumpLease dump, InspectionRecipe? recipe, StoredResult result,
        CancellationToken cancellation, Action outputLimitReached)
    {
        ValidateInstallation();
        var setup = Setup(Path.GetDirectoryName(dump.Path)!);
        if (recipe is not null)
        {
            await Stage("batch", setup.Concat(recipe.Commands).ToArray(), false, null);
            return;
        }

        result.Fact("probe", "fixed-v1; raw markers are unescaped, may collide with dump text, and do not establish semantic success; output has no automatic redaction");
        await Stage("batch-runtime-heap", [.. setup, "runtimes", "eeversion", "clrthreads", "clrstack", "dumpheap -stat"], false, null);
        await Stage("stdin-sequence", setup, true, async (worker, markers, token) =>
        {
            await Marker("startup", markers, token);
            foreach (var command in new[] { "runtimes", "threads", "threads 0", "threads", "clrstack", "dumpheap -stat", "oca_probe_invalid_é漢字😀", "threads", "dumpobj 0", "threads" })
            {
                result.Fact("stdin-sequence", "send:" + command);
                await worker.Send("command", command, token);
                await Marker("after:" + command, markers, token);
            }
            result.Fact("stdin-sequence", "selection uses fixed numeric index 0; inspect raw threads output for retained selection; compare raw invalid-command output with the Unicode sentinel é漢字😀 to check analyzer encoding; invalid command and dumpobj 0 are semantic-failure observations, not phrase-classified");
            await worker.Send("command", "exit", token);
        });
        await Stage("stdin-eof", setup, true, async (worker, markers, token) =>
        {
            await Marker("startup-before-eof", markers, token);
            await worker.Send("eof", null, token);
        });
        await Stage("cancel-at-ready", setup, true, async (worker, markers, token) =>
        {
            await Marker("ready-before-cancel", markers, token);
            result.Fact("cancel-at-ready", "terminate-owned-job-requested");
            worker.Job.Terminate();
        });
        await Stage("owner-loss-at-ready", setup, true, async (worker, markers, token) =>
        {
            await Marker("ready-before-owner-loss", markers, token);
            result.Fact("owner-loss-at-ready", "private-helper-owner-exit-requested; server remains running");
            await worker.Send("lose_owner", null, token);
        }, ownerProbe: true);

        async Task Marker(string point, ChannelReader<string> markers, CancellationToken token)
        {
            var marker = await markers.ReadAsync(token);
            result.Fact("stdin-marker", point + ":" + marker + "; observed-only-not-trusted-framing");
        }

        async Task Stage(string name, string[] commands, bool interactive,
            Func<OwnedWorker, ChannelReader<string>, CancellationToken, Task>? conversation, bool ownerProbe = false)
        {
            cancellation.ThrowIfCancellationRequested();
            result.Fact(name, "invocation-start; aggregate setup/context/inspection output");
            var outcome = await Invoke(new(config.AnalyzerPath, dump.Path, commands, interactive, Scratch, config.Limits.CleanupSeconds), name, result,
                conversation, cancellation, value =>
                {
                    if (value.Kind == "output" && !result.Append(value.Stream!, Convert.FromBase64String(value.Data!)))
                        outputLimitReached();
                }, ownerProbe);
            if (outcome.CleanupFailed) throw new BoundaryException("cleanup_failed");
            if (name == "cancel-at-ready")
                result.Fact(name, "owned-job-empty; analyzer-handle-signaled; worker-reaped; streams-drained");
            else if (ownerProbe)
            {
                if (outcome.WorkerExit != 73) throw new BoundaryException("owner_loss_probe_failed");
                result.Fact(name, "owner-exit-73; nested-kill-on-close-contained-analyzer; outer-job-empty; streams-drained");
            }
            else if (outcome.WorkerExit != 0 || outcome.AnalyzerExit != 0)
                throw new BoundaryException("analyzer_process_failed");
            result.Fact(name, "invocation-end; semanticStatus=not_assessed");
        }
    }

    private async Task<InvocationOutcome> Invoke(WorkerRequest request, string stage, StoredResult? result,
        Func<OwnedWorker, ChannelReader<string>, CancellationToken, Task>? conversation,
        CancellationToken cancellation, Action<WorkerEvent> onEvent, bool ownerProbe = false)
    {
        using var worker = await OwnedWorker.Start(request, ownerProbe, cancellation);
        var analyzers = new List<Process>();
        var processGate = new object();
        var markers = Channel.CreateBounded<string>(32);
        int? analyzerExit = null;
        int markerCount = 0;
        bool workerError = false;
        using var conversationStop = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        var pump = Task.Run(async () =>
        {
            while (await worker.Process.StandardOutput.ReadLineAsync() is { } line)
            {
                var value = System.Text.Json.JsonSerializer.Deserialize<WorkerEvent>(line, JsonDefaults.Options)
                    ?? throw new BoundaryException("worker_protocol");
                if (value.Kind == "analyzer_started")
                {
                    // Open and retain the process handle before the readiness barrier / owner-loss.
                    try
                    {
                        var analyzer = Process.GetProcessById(value.Pid!.Value);
                        _ = analyzer.SafeHandle;
                        lock (processGate) analyzers.Add(analyzer);
                    }
                    catch (ArgumentException) when (!request.Interactive) { /* Fast --version may already have exited. */ }
                }
                if (value.Kind is "output" or "marker" or "analyzer_exit") SampleAnalyzers();
                if (value.Kind == "marker")
                {
                    markerCount++;
                    if (!markers.Writer.TryWrite(value.Data!)) throw new BoundaryException("probe_marker_flood_or_collision");
                }
                if (value.Kind == "analyzer_exit")
                {
                    analyzerExit = value.ExitCode;
                    if (result is not null)
                        lock (result.Sync) result.Receipt.PeakAnalyzerWorkingSetBytes = Math.Max(result.Receipt.PeakAnalyzerWorkingSetBytes, value.PeakBytes);
                }
                if (value.Kind == "worker_error") workerError = true;
                onEvent(value);
            }
            markers.Writer.TryComplete();
        });
        // Worker stderr contains no dump stream; analyzers' stderr is framed separately. Still
        // drain it so a runtime/bootstrap failure cannot deadlock. Never log its raw contents.
        var stderr = worker.Process.StandardError.BaseStream.CopyToAsync(Stream.Null);
        var exit = worker.Process.WaitForExitAsync();
        var talk = conversation?.Invoke(worker, markers.Reader, conversationStop.Token) ?? Task.CompletedTask;
        var complete = Complete();
        Exception? failure = null;
        bool cleanupFailed = false;
        try
        {
            if (stage is "cancel-at-ready" or "owner-loss-at-ready")
            {
                await talk.WaitAsync(cancellation);
                try { await complete.WaitAsync(TimeSpan.FromSeconds(config.Limits.CleanupSeconds), cancellation); }
                catch (TimeoutException) { throw new BoundaryException("lifetime_probe_did_not_reap_within_cleanup_deadline"); }
            }
            await complete.WaitAsync(cancellation);
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(config.Limits.CleanupSeconds));
            await worker.Job.WaitEmptyAsync(cleanup.Token);
            SampleAnalyzers();
            lock (processGate)
                if (analyzers.Any(p => !p.HasExited)) throw new BoundaryException("cleanup_failed");
            if (workerError) throw new BoundaryException("worker_failed");
            if (request.Interactive)
                result?.Fact(stage, $"markers-observed={markerCount}; unconsumed={markers.Reader.Count}; unescaped-marker-collisions-cannot-be-excluded; per-command-semantics-not-assessed");
        }
        catch (Exception ex)
        {
            failure = ex;
            conversationStop.Cancel();
            try
            {
                SampleAnalyzers();
                worker.Job.Terminate();
                using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(config.Limits.CleanupSeconds));
                await Task.WhenAll(exit, DrainAfterFailure(pump), DrainAfterFailure(stderr), DrainAfterFailure(talk), worker.Job.WaitEmptyAsync(cleanup.Token)).WaitAsync(cleanup.Token);
                lock (processGate)
                    if (analyzers.Any(p => !p.HasExited)) cleanupFailed = true;
            }
            catch { cleanupFailed = true; }
        }
        finally
        {
            conversationStop.Cancel();
            lock (processGate)
            {
                if (analyzerExit is null && analyzers.Count == 1 && analyzers[0].HasExited)
                    analyzerExit = analyzers[0].ExitCode;
                foreach (var analyzer in analyzers) analyzer.Dispose();
            }
            if (result is not null)
            {
                bool empty;
                try { empty = worker.Job.ActiveProcesses == 0; } catch { empty = false; }
                lock (result.Sync) result.Receipt.Invocations.Add(new(stage, analyzerExit,
                    worker.Process.HasExited ? worker.Process.ExitCode : null,
                    pump.IsCompletedSuccessfully && stderr.IsCompletedSuccessfully, empty));
            }
        }
        if (cleanupFailed || failure is BoundaryException { Code: "cleanup_failed" }) throw new BoundaryException("cleanup_failed");
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        return new(worker.Process.ExitCode, analyzerExit, false);

        async Task Complete()
        {
            // A faulted pump or conversation must terminate a busy child immediately, not wait
            // for Task.WhenAll to hide that failure until the analysis deadline.
            var pending = new List<Task> { exit, pump, stderr, talk };
            while (pending.Count != 0)
            {
                var finished = await Task.WhenAny(pending);
                await finished;
                pending.Remove(finished);
            }
        }
        void SampleAnalyzers()
        {
            lock (processGate)
            foreach (var analyzer in analyzers)
            {
                try
                {
                    analyzer.Refresh();
                    var peak = analyzer.PeakWorkingSet64;
                    if (result is not null)
                        lock (result.Sync) result.Receipt.PeakAnalyzerWorkingSetBytes = Math.Max(result.Receipt.PeakAnalyzerWorkingSetBytes, peak);
                    if (!analyzer.HasExited && (result is null ? Identity.ActualRuntime is null : result.Receipt.AnalyzerRuntime is null))
                    {
                        foreach (ProcessModule module in analyzer.Modules)
                        {
                            if (!string.Equals(module.ModuleName, "coreclr.dll", StringComparison.OrdinalIgnoreCase)) continue;
                            var version = module.FileVersionInfo.ProductVersion;
                            if (version is not null && version.Length <= 128)
                            {
                                Volatile.Write(ref identity, Identity with { ActualRuntime = version });
                                if (result is not null) lock (result.Sync) result.Receipt.AnalyzerRuntime = version;
                            }
                        }
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException) { }
            }
        }
    }

    private static async Task DrainAfterFailure(Task task) { try { await task; } catch { } }

    private string[] Setup(string bundleDirectory)
    {
        // Paths are operator-owned, validated local paths. Double quotes are rejected by SafePaths.
        return ["setsymbolserver -disable", "setsymbolserver -ms -cache \"" + Path.Combine(config.StateRoot, "symbols") + "\"",
            "setsymbolserver -directory \"" + bundleDirectory + "\""];
    }

    private void PrepareDirectories()
    {
        foreach (var directory in new[] { Scratch, Path.Combine(config.StateRoot, "symbols") })
        {
            SafePaths.Check(directory);
            Directory.CreateDirectory(directory);
        }
    }

    private void ValidateInstallation()
    {
        SafePaths.Check(config.AnalyzerPath);
        if (!File.Exists(config.AnalyzerPath)) throw new BoundaryException("pinned_private_analyzer_missing");
        var package = Path.Combine(config.StateRoot, "analyzer", ".store", "dotnet-dump", ServerConfiguration.AnalyzerVersion);
        SafePaths.Check(package);
        if (!Directory.Exists(package)) throw new BoundaryException("pinned_private_analyzer_missing");
        CheckTree(Path.Combine(config.StateRoot, "analyzer"));
        CheckTree(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
        static void CheckTree(string root)
        {
            SafePaths.Check(root);
            foreach (var path in Directory.EnumerateFileSystemEntries(root))
            {
                SafePaths.Check(path);
                if (Directory.Exists(path))
                {
                    if (string.Equals(Path.GetFileName(path), "extensions", StringComparison.OrdinalIgnoreCase) && Directory.EnumerateFiles(path, "*.dll", SearchOption.TopDirectoryOnly).Any())
                        throw new BoundaryException("diagnostic_extensions_prohibited");
                    CheckTree(path);
                }
            }
        }
    }
}
