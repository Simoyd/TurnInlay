using System.Diagnostics;
using System.Reflection.PortableExecutable;
using System.Text.Json;

namespace OpenCodeAvalonia.DumpMcp;

public sealed record AnalyzerIdentity(string Readiness, string? InstalledVersion, string? ActualRuntime, string? Failure)
{
    public string Backend { get; init; } = "cdb-command-transport";
    public string? DbgEngVersion { get; init; }
    public string? DefaultSosPath { get; init; }
    public string AnalysisVerification { get; init; } = "not_run; file identity is not invocation or SOS target-support proof";
}

internal interface IAnalyzerExecution
{
    AnalyzerIdentity Identity { get; }
    Task InitializeAsync(CancellationToken cancellation);
    Task RunAsync(DumpLease dump, StoredResult result, Action<AnalyzerInput> inputConnected, CancellationToken cancellation, Action outputLimitReached);
}

internal sealed record AnalyzerInput(TextWriter Writer, Func<bool> IsAlive);

internal sealed class AnalyzerRunner(ServerConfiguration config) : IAnalyzerExecution
{
    private AnalyzerIdentity identity = new("not_checked", null, null, null);
    public AnalyzerIdentity Identity => Volatile.Read(ref identity);

    public Task InitializeAsync(CancellationToken cancellation)
    {
        try
        {
            cancellation.ThrowIfCancellationRequested();
            ValidateInstallation();
            identity = new("installed_not_verified", Version(config.AnalyzerPath), null, null)
            {
                DbgEngVersion = Version(Path.Combine(Path.GetDirectoryName(config.AnalyzerPath)!, "dbgeng.dll")),
                DefaultSosPath = config.SosPath
            };
        }
        catch (Exception ex)
        {
            identity = new("unavailable", null, null, ex is BoundaryException boundary ? boundary.Code : "analyzer_prerequisite_failed");
        }
        return Task.CompletedTask;
    }

    public async Task RunAsync(DumpLease dump, StoredResult result, Action<AnalyzerInput> inputConnected,
        CancellationToken cancellation, Action outputLimitReached)
    {
        ValidateInstallation();
        var work = SafePaths.Child(Path.Combine(config.StateRoot, "scratch"), result.Receipt.JobId);
        Directory.CreateDirectory(work);
        PrivateFiles.RequirePrivate(work);
        var initialization = SafePaths.Child(work, "empty.ini");
        using (File.Open(initialization, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { }
        var request = new WorkerRequest(config.AnalyzerPath, dump.Path, work,
            initialization, result.LogPath, config.Limits.CleanupSeconds, dump.Identity);
        await Invoke(request, result, inputConnected, cancellation, outputLimitReached);
    }

    private async Task Invoke(WorkerRequest request, StoredResult result, Action<AnalyzerInput> inputConnected,
        CancellationToken cancellation, Action outputLimitReached)
    {
        using var worker = await OwnedWorker.Start(request, cancellation);
        Process? analyzer = null;
        var processGate = new object();
        int? analyzerExit = null;
        bool workerError = false, cleanupFailed = false;
        using var monitorStop = new CancellationTokenSource();
        var pump = Task.Run(async () =>
        {
            while (await worker.Process.StandardOutput.ReadLineAsync() is { } line)
            {
                var value = JsonSerializer.Deserialize<WorkerEvent>(line, JsonDefaults.Options) ?? throw new BoundaryException("worker_protocol");
                if (value.Kind == "analyzer_started")
                {
                    lock (processGate)
                    {
                        try { analyzer = Process.GetProcessById(value.Pid!.Value); _ = analyzer.SafeHandle; }
                        catch (ArgumentException) { /* Fast failed startup may already be gone. */ }
                    }
                    inputConnected(new(worker.Process.StandardInput, IsAlive));
                }
                else if (value.Kind == "output")
                {
                    if (!result.Append(value.Stream!, Convert.FromBase64String(value.Data!))) outputLimitReached();
                }
                else if (value.Kind == "analyzer_exit")
                {
                    analyzerExit = value.ExitCode;
                    lock (result.Sync) result.Receipt.PeakAnalyzerWorkingSetBytes = Math.Max(result.Receipt.PeakAnalyzerWorkingSetBytes, value.PeakBytes);
                }
                else if (value.Kind == "worker_error") workerError = true;
                SampleAnalyzer();
            }
        });
        // Bootstrap stderr is metadata-only worker failure output, not the CDB stderr stream.
        var stderr = worker.Process.StandardError.BaseStream.CopyToAsync(Stream.Null);
        var exit = worker.Process.WaitForExitAsync();
        var monitor = Monitor();
        Exception? failure = null;
        try
        {
            var pending = new List<Task> { exit, pump, stderr };
            while (pending.Count != 0)
            {
                var finished = await Task.WhenAny(pending.Append(monitor)).WaitAsync(cancellation);
                await finished;
                if (finished == monitor) throw new BoundaryException("capture_monitor_stopped");
                pending.Remove(finished);
            }
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(config.Limits.CleanupSeconds));
            await worker.Job.WaitEmptyAsync(cleanup.Token);
            SampleAnalyzer();
            if (workerError) throw new BoundaryException("worker_failed");
            if (worker.Process.ExitCode != 0 || analyzerExit != 0) throw new BoundaryException("analyzer_process_failed");
        }
        catch (Exception ex)
        {
            failure = ex;
            try
            {
                worker.Job.Terminate();
                using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(config.Limits.CleanupSeconds));
                await Task.WhenAll(exit, IgnoreFailure(pump), IgnoreFailure(stderr), worker.Job.WaitEmptyAsync(cleanup.Token)).WaitAsync(cleanup.Token);
            }
            catch { cleanupFailed = true; }
        }
        finally
        {
            monitorStop.Cancel();
            try { await monitor; }
            catch (OperationCanceledException) when (monitorStop.IsCancellationRequested) { }
            catch (Exception ex) { failure ??= ex; }
            bool empty;
            try { empty = worker.Job.ActiveProcesses == 0; } catch { empty = false; }
            cleanupFailed |= !empty;
            lock (processGate)
            {
                if (analyzer is not null)
                {
                    try
                    {
                        if (!analyzer.HasExited) cleanupFailed = true;
                        else analyzerExit ??= analyzer.ExitCode;
                    }
                    catch { cleanupFailed = true; }
                    analyzer.Dispose();
                    analyzer = null;
                }
            }
            lock (result.Sync) result.Receipt.Invocations.Add(new("cdb-session", analyzerExit,
                worker.Process.HasExited ? worker.Process.ExitCode : null,
                pump.IsCompletedSuccessfully && stderr.IsCompletedSuccessfully, empty));
            // Never truncate an externally written file until all owned writers are gone.
            if (!cleanupFailed)
            {
                try
                {
                    if (!result.FinalizeLog()) outputLimitReached();
                    if (result.Receipt.LogEncoding != "utf16le-bom") failure ??= new BoundaryException("unicode_log_missing_or_invalid");
                }
                catch { cleanupFailed = true; }
            }
        }
        if (cleanupFailed) throw new BoundaryException("cleanup_failed");
        if (cancellation.IsCancellationRequested) cancellation.ThrowIfCancellationRequested();
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        result.Fact("cdb-session", "process-exited; redirected-streams-drained; Unicode-log-finalized; command semantics not assessed");

        async Task Monitor()
        {
            while (true)
            {
                if (!result.ObserveLog()) outputLimitReached();
                SampleAnalyzer();
                await Task.Delay(100, monitorStop.Token);
            }
        }
        void SampleAnalyzer()
        {
            // A mapped SOS DLL during startup is not CDB's selected extension chain. Do not
            // gate the batch on timing-sensitive SOS samples; review actual .chain output.
            lock (processGate)
            {
                if (analyzer is null) return;
                try
                {
                    analyzer.Refresh();
                    lock (result.Sync) result.Receipt.PeakAnalyzerWorkingSetBytes = Math.Max(result.Receipt.PeakAnalyzerWorkingSetBytes, analyzer.PeakWorkingSet64);
                    if (analyzer.HasExited) return;
                    foreach (ProcessModule module in analyzer.Modules)
                    {
                        if (string.Equals(module.ModuleName, "dbgeng.dll", StringComparison.OrdinalIgnoreCase))
                        {
                            var expected = Path.Combine(Path.GetDirectoryName(config.AnalyzerPath)!, "dbgeng.dll");
                            if (!string.Equals(Path.GetFullPath(module.FileName), Path.GetFullPath(expected), StringComparison.OrdinalIgnoreCase))
                                throw new BoundaryException("unexpected_dbgeng_loaded");
                            lock (result.Sync) result.Receipt.DebuggerEngineIdentity = "observed_selected_toolset_dbgeng; version=" + module.FileVersionInfo.FileVersion;
                        }
                        if (string.Equals(module.ModuleName, "coreclr.dll", StringComparison.OrdinalIgnoreCase))
                        {
                            // This is SOS's HOST runtime, not the dump's runtime. Target facts
                            // come only from SOS eeversion / CDB lmvm output retained in the log.
                            var version = module.FileVersionInfo.ProductVersion;
                            lock (result.Sync) result.Receipt.AnalyzerRuntime = version;
                        }
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException) { }
            }
        }
        bool IsAlive()
        {
            lock (processGate)
            {
                try { return analyzer is not null && !analyzer.HasExited && !worker.Process.HasExited; }
                catch (InvalidOperationException) { return false; }
            }
        }
    }

    private static async Task IgnoreFailure(Task task) { try { await task; } catch { } }
    private static string? Version(string path) => FileVersionInfo.GetVersionInfo(path).FileVersion;

    private void ValidateInstallation()
    {
        if (!OperatingSystem.IsWindows() || System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture != System.Runtime.InteropServices.Architecture.X64)
            throw new BoundaryException("windows_x64_required");
        ValidateInstallationFiles(config.AnalyzerPath);
    }

    internal static void ValidateInstallationFiles(string cdb)
    {
        // Read installed binaries in place. Neither their version nor their package-cache
        // layout is an admission requirement; command/target compatibility is trial evidence.
        foreach (var (path, missing) in new[]
        {
            (cdb, "cdb_missing_install_debugging_tools_x64"),
            (Path.Combine(Path.GetDirectoryName(cdb)!, "dbgeng.dll"), "dbgeng_missing_selected_cdb_toolset")
        })
        {
            SafePaths.Check(path);
            if (!File.Exists(path)) throw new BoundaryException(missing);
            using var file = File.OpenRead(path);
            using var pe = new PEReader(file);
            if (pe.PEHeaders.CoffHeader.Machine != Machine.Amd64) throw new BoundaryException("backend_x64_required");
        }
    }
}
