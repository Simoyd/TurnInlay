using System.Diagnostics;
using System.Reflection.PortableExecutable;
using System.Text.Json;

namespace OpenCodeAvalonia.DumpMcp;

public sealed record AnalyzerIdentity(string Readiness, string? InstalledVersion, string? ActualRuntime, string? Failure)
{
    public string Backend { get; init; } = "cdb-stock-sos";
    public string SosPackage { get; init; } = ServerConfiguration.AnalyzerVersion;
    public string? DbgEngVersion { get; init; }
    public string? SosFileVersion { get; init; }
    public string AnalysisVerification { get; init; } = "not_run; file identity is not invocation or SOS target-support proof";
}

internal interface IAnalyzerExecution
{
    AnalyzerIdentity Identity { get; }
    Task InitializeAsync(CancellationToken cancellation);
    Task RunAsync(DumpLease dump, InspectionRecipe? recipe, StoredResult result, CancellationToken cancellation, Action outputLimitReached);
}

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
                SosFileVersion = Version(config.SosPath)
            };
        }
        catch (Exception ex)
        {
            identity = new("unavailable", null, null, ex is BoundaryException boundary ? boundary.Code : "analyzer_prerequisite_failed");
        }
        return Task.CompletedTask;
    }

    public async Task RunAsync(DumpLease dump, InspectionRecipe? recipe, StoredResult result,
        CancellationToken cancellation, Action outputLimitReached)
    {
        ValidateInstallation();
        var work = SafePaths.Child(Path.Combine(config.StateRoot, "scratch"), result.Receipt.JobId);
        Directory.CreateDirectory(work);
        PrivateFiles.RequirePrivate(work);
        var initialization = SafePaths.Child(work, "empty.ini");
        using (File.Open(initialization, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { }
        var symbols = Path.Combine(config.StateRoot, "symbols");
        SafePaths.Check(symbols);
        Directory.CreateDirectory(symbols);
        var commands = Setup(config.SosPath, symbols, Path.GetDirectoryName(dump.Path)!);
        commands.AddRange(recipe?.Commands ?? FixedProbe);
        commands.Add(".chain");
        result.Fact("backend", $"CDB={Identity.InstalledVersion}; DbgEng={Identity.DbgEngVersion}; SOS-file={Identity.SosFileVersion}; SOS-package={ServerConfiguration.AnalyzerVersion}; target/runtime/loaded-extension evidence is in cdb-log; semanticStatus=not_assessed");
        result.Fact("capture", "CDB -logou UTF-16LE BOM required; stdout/stderr are unknown-encoding raw diagnostics, paged as hex; 100ms growth observation can temporarily overshoot disk ceiling; retained prefixes only");
        result.Fact("commands", "threadIndex is the CDB debugger thread ID from ~ / clrthreads, not managed ID or an array index; all translations are trial/not_run until Windows proof; Modules uses native CDB lm; Help(Modules) explicitly unavailable");
        var request = new WorkerRequest(config.AnalyzerPath, dump.Path, commands.ToArray(), work,
            initialization, result.LogPath, config.Limits.CleanupSeconds);
        await Invoke(request, result, cancellation, outputLimitReached);
    }

    // Each probe observation is independent: one unsupported command or intentional error
    // must not suppress the subsequent valid observation. Ordinary inspections do not split
    // their context selection from the dependent command this way.
    internal static readonly string[] FixedProbe = new[]
    {
        "!sos.runtimes", "!sos.eeversion", "lm", "lmvm coreclr", "~", "!sos.clrthreads",
        "!sos.clrstack", "!sos.eeheap -gc", "!sos.dumpheap -stat",
        "!sos.help dumpobj", "!sos.help printexception", "!sos.help gcroot", "!sos.help dumpasync",
        "!sos.oca_phase1b_invalid_command", "!sos.dumpobj 0", "!sos.clrthreads",
        "!sos.dumpheap -type OpenCodeAvalonia.DumpMcp.KnownValues"
    }.Select(command => ".catch { " + command + " }").ToArray();

    internal static List<string> Setup(string sos, string symbols, string bundle)
    {
        // SafePaths alone protects filesystem traversal, not the CDB command interpreter.
        // Only these fixed commands and narrowly validated literals enter its language.
        var extension = Path.GetDirectoryName(sos)!;
        return [".prefer_dml 0", ".extpath " + QuotePath(extension), ".unloadall",
            ".load " + QuotePath(sos), ".chain", "version",
            ".sympath \"" + PathToken(bundle) + ";srv*" + PathToken(symbols) + "*https://msdl.microsoft.com/download/symbols\"",
            "!sos.eeversion", "!sos.sosstatus"];
    }

    internal static string QuotePath(string path) => "\"" + PathToken(path) + "\"";
    private static string PathToken(string path)
    {
        SafePaths.Check(path);
        // Deliberately no aliases, expansion, separators, escapes or non-ASCII command text.
        // Unicode dump VALUES are unrestricted; unproved Unicode command-path parsing is not.
        if (path.Any(c => !(char.IsAsciiLetterOrDigit(c) || "\\/: ._()-".Contains(c))))
            throw new BoundaryException("unsupported_cdb_command_path_characters");
        return path;
    }

    private async Task Invoke(WorkerRequest request, StoredResult result, CancellationToken cancellation, Action outputLimitReached)
    {
        using var worker = await OwnedWorker.Start(request, cancellation);
        Process? analyzer = null;
        var processGate = new object();
        int? analyzerExit = null;
        bool workerError = false, cleanupFailed = false, privateSosObserved = false;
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
            // File existence, .load command echo, and exit zero cannot certify what was loaded.
            // If a fast process evades observation, retain its .chain output but fail closed.
            if (!privateSosObserved) throw new BoundaryException("private_sos_load_not_observed_review_chain");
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
                }
            }
            lock (result.Sync) result.Receipt.Invocations.Add(new("cdb-batch", analyzerExit,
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
        result.Fact("cdb-batch", "process-exited; redirected-streams-drained; Unicode-log-finalized; semanticStatus=not_assessed; .chain and version output require review");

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
                            Volatile.Write(ref identity, Identity with { ActualRuntime = version });
                        }
                        if (!string.Equals(module.ModuleName, "sos.dll", StringComparison.OrdinalIgnoreCase)) continue;
                        if (!string.Equals(Path.GetFullPath(module.FileName), Path.GetFullPath(config.SosPath), StringComparison.OrdinalIgnoreCase))
                            throw new BoundaryException("unexpected_sos_loaded");
                        privateSosObserved = true;
                        lock (result.Sync) result.Receipt.ExtensionIdentity = "observed_exact_private_sos_module; version=" + module.FileVersionInfo.FileVersion + "; .chain evidence retained; analysis not assessed";
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException) { }
            }
        }
    }

    private static async Task IgnoreFailure(Task task) { try { await task; } catch { } }
    private static string? Version(string path) => FileVersionInfo.GetVersionInfo(path).FileVersion;

    private void ValidateInstallation()
    {
        if (!OperatingSystem.IsWindows() || System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture != System.Runtime.InteropServices.Architecture.X64)
            throw new BoundaryException("windows_x64_required");
        foreach (var path in new[] { config.AnalyzerPath, Path.Combine(Path.GetDirectoryName(config.AnalyzerPath)!, "dbgeng.dll"), config.SosPath })
        {
            SafePaths.Check(path);
            if (!File.Exists(path)) throw new BoundaryException("cdb_or_private_sos_missing");
            using var file = File.OpenRead(path);
            using var pe = new PEReader(file);
            if (pe.PEHeaders.CoffHeader.Machine != Machine.Amd64) throw new BoundaryException("backend_x64_required");
        }
        CheckTree(Path.GetDirectoryName(config.SosPath)!);
        var stamp = SafePaths.Child(Path.GetDirectoryName(config.SosPath)!, "payload-version");
        if (!File.Exists(stamp) || new FileInfo(stamp).Length > 128 || File.ReadAllText(stamp) != ServerConfiguration.AnalyzerVersion)
            throw new BoundaryException("private_sos_payload_incomplete");
        var package = Path.Combine(config.StateRoot, "sos-package", ".store", "dotnet-sos", ServerConfiguration.AnalyzerVersion);
        SafePaths.Check(package);
        if (!Directory.Exists(package)) throw new BoundaryException("pinned_sos_package_missing");
        static void CheckTree(string directory)
        {
            PrivateFiles.RequirePrivate(directory);
            foreach (var path in Directory.EnumerateFileSystemEntries(directory))
            {
                SafePaths.Check(path);
                if (Directory.Exists(path)) CheckTree(path);
                else PrivateFiles.RequirePrivate(path);
            }
        }
    }
}
