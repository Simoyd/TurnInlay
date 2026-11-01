using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace OpenCodeAvalonia.DumpMcp;

internal sealed record WorkerRequest(string AnalyzerPath, string DumpPath, string[] Commands,
    string WorkingDirectory, string InitializationFile, string LogPath, int CleanupSeconds);
internal sealed record WorkerEvent(string Kind, string? Stream = null, string? Data = null,
    int? Pid = null, int? ExitCode = null, long PeakBytes = 0);

internal sealed class EventWriter(TextWriter output)
{
    private readonly SemaphoreSlim gate = new(1);
    public async Task Write(WorkerEvent value)
    {
        await gate.WaitAsync();
        try
        {
            await output.WriteLineAsync(JsonSerializer.Serialize(value, JsonDefaults.Options));
            await output.FlushAsync();
        }
        finally { gate.Release(); }
    }
}

internal sealed class OwnedWorker : IDisposable
{
    public WindowsJob Job { get; }
    public Process Process { get; }
    private OwnedWorker(WindowsJob job, Process process) { Job = job; Process = process; }

    public static async Task<OwnedWorker> Start(WorkerRequest request, CancellationToken cancellation)
    {
        var job = new WindowsJob();
        var start = AnalyzerWorker.ManagedChildStart(request.WorkingDirectory, "--worker");
        var process = new Process { StartInfo = start };
        bool started = false, assigned = false;
        try
        {
            cancellation.ThrowIfCancellationRequested();
            started = process.Start();
            if (!started) throw new BoundaryException("worker_start_failed");
            job.Assign(process);
            assigned = true;
            // No request is sent until containment succeeds. EOF before admission only exits.
            await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(request, JsonDefaults.Options).AsMemory(), cancellation);
            await process.StandardInput.FlushAsync(cancellation);
            return new(job, process);
        }
        catch
        {
            bool cleanupFailed = false;
            try
            {
                if (started)
                {
                    process.StandardInput.Close();
                    if (assigned) job.Terminate();
                    else if (!process.HasExited) process.Kill();
                    using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(request.CleanupSeconds));
                    await Task.WhenAll(process.WaitForExitAsync(cleanup.Token),
                        process.StandardOutput.BaseStream.CopyToAsync(Stream.Null, cleanup.Token),
                        process.StandardError.BaseStream.CopyToAsync(Stream.Null, cleanup.Token),
                        job.WaitEmptyAsync(cleanup.Token)).WaitAsync(cleanup.Token);
                }
            }
            catch { cleanupFailed = true; }
            finally { job.Dispose(); process.Dispose(); }
            if (cleanupFailed) throw new BoundaryException("cleanup_failed");
            throw;
        }
    }

    public void Dispose() { Job.Dispose(); Process.Dispose(); }
}

internal static class AnalyzerWorker
{
    internal static ProcessStartInfo ManagedChildStart(string workingDirectory, string mode)
    {
        var start = MinimalStart(Environment.ProcessPath ?? throw new BoundaryException("dotnet_host_unavailable"), workingDirectory);
        start.ArgumentList.Add(Assembly.GetExecutingAssembly().Location);
        start.ArgumentList.Add(mode);
        return start;
    }

    public static ProcessStartInfo MinimalStart(string executable, string workingDirectory)
    {
        SafePaths.Check(executable);
        SafePaths.Check(workingDirectory);
        var home = Path.Combine(workingDirectory, "home");
        var temp = Path.Combine(workingDirectory, "temp");
        foreach (var directory in new[] { home, temp, Path.Combine(home, "AppData"), Path.Combine(home, "LocalAppData") })
        {
            SafePaths.Check(directory);
            Directory.CreateDirectory(directory);
        }
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = workingDirectory,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            // This encoding is for the managed helper protocol only. CDB streams are read as bytes.
            StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        // No INIT, _NT_*, extension/gallery, profiler, startup hook or credential inheritance.
        start.Environment.Clear();
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var dotnet = Path.GetDirectoryName(Environment.ProcessPath)!;
        start.Environment["SystemRoot"] = windows;
        start.Environment["WINDIR"] = windows;
        // SOS hostcoreclr checks this before trying even an explicit DOTNET_ROOT.
        // Construct the x64 Windows known folder, never inherit arbitrary parent values.
        start.Environment["PROGRAMFILES"] = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        start.Environment["PATH"] = dotnet + ";" + Path.Combine(windows, "System32");
        start.Environment["DOTNET_ROOT"] = dotnet;
        start.Environment["DOTNET_ROOT_X64"] = dotnet;
        start.Environment["DOTNET_EnableDiagnostics"] = "0";
        start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        start.Environment["DOTNET_CLI_HOME"] = home;
        start.Environment["USERPROFILE"] = home;
        start.Environment["HOME"] = home;
        start.Environment["APPDATA"] = Path.Combine(home, "AppData");
        start.Environment["LOCALAPPDATA"] = Path.Combine(home, "LocalAppData");
        start.Environment["TEMP"] = temp;
        start.Environment["TMP"] = temp;
        return start;
    }

    internal static ProcessStartInfo CdbStart(WorkerRequest request)
    {
        var start = MinimalStart(request.AnalyzerPath, request.WorkingDirectory);
        foreach (var path in new[] { request.DumpPath, request.InitializationFile, request.LogPath }) SafePaths.Check(path);
        // CDB errors abort the enclosing debugger program, not just the failing command.
        // Keep dependent setup/context/inspection commands together. Final native identity
        // evidence and quit remain reachable even if setup, inspection or .chain errors.
        var batch = ".catch { " + string.Join("; ", request.Commands) + " }; .catch { .chain }; .catch { version }; q";
        foreach (var value in new[] { "-noshell", "-nosqm", "-sins", "-cf", request.InitializationFile,
                     "-logou", request.LogPath, "-z", request.DumpPath, "-c", batch })
            start.ArgumentList.Add(value);
        return start;
    }

    public static async Task<int> Run()
    {
        Console.InputEncoding = new UTF8Encoding(false);
        Console.OutputEncoding = new UTF8Encoding(false);
        var first = await Console.In.ReadLineAsync();
        if (first is null) return 0;
        var writer = new EventWriter(Console.Out);
        try
        {
            if (!OperatingSystem.IsWindows() || System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture != System.Runtime.InteropServices.Architecture.X64)
                throw new BoundaryException("windows_x64_required");
            var request = JsonSerializer.Deserialize<WorkerRequest>(first, JsonDefaults.Options) ?? throw new BoundaryException("worker_protocol");
            return await RunAnalyzer(request, writer, Console.In);
        }
        catch
        {
            await writer.Write(new("worker_error", Data: "worker_failed"));
            return 1;
        }
    }

    internal static async Task<int> RunAnalyzer(WorkerRequest request, EventWriter writer, TextReader ownerInput)
    {
        using var analyzer = new Process { StartInfo = CdbStart(request) };
        if (!analyzer.Start()) throw new BoundaryException("analyzer_start_failed");
        analyzer.StandardInput.Close(); // No REPL, prompt detection, commands, or continuation input.
        await writer.Write(new("analyzer_started", Pid: analyzer.Id));
        var stdout = Pump(analyzer.StandardOutput.BaseStream, "stdout", writer);
        var stderr = Pump(analyzer.StandardError.BaseStream, "stderr", writer);
        // Console.In is synchronized: its "async" read can block before returning a Task.
        // Isolate that blocking wait so a live owner cannot prevent normal analyzer exit.
        // The background wait ends on owner EOF or when this one-shot helper exits.
        var ownerLost = Task.Run(() => ownerInput.ReadLineAsync());
        var exit = analyzer.WaitForExitAsync();
        if (await Task.WhenAny(exit, ownerLost) == ownerLost && !analyzer.HasExited) analyzer.Kill(true);
        await exit;
        await Task.WhenAll(stdout, stderr);
        long peak = 0;
        try { peak = analyzer.PeakWorkingSet64; } catch (InvalidOperationException) { }
        await writer.Write(new("analyzer_exit", ExitCode: analyzer.ExitCode, PeakBytes: peak));
        return 0;
    }

    internal static async Task Pump(Stream stream, string name, EventWriter writer)
    {
        byte[] buffer = new byte[4096];
        int count;
        while ((count = await stream.ReadAsync(buffer)) != 0)
            await writer.Write(new("output", name, Convert.ToBase64String(buffer, 0, count)));
    }
}
