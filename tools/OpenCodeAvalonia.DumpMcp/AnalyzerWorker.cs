using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace OpenCodeAvalonia.DumpMcp;

internal sealed record WorkerRequest(string AnalyzerPath, string? DumpPath, string[] Commands, bool Interactive, string WorkingDirectory, int CleanupSeconds);
internal sealed record WorkerControl(string Action, string? Command = null);
internal sealed record WorkerEvent(string Kind, string? Stream = null, string? Data = null,
    int? Pid = null, int? ExitCode = null, long PeakBytes = 0, string? Runtime = null);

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

    public static async Task<OwnedWorker> Start(WorkerRequest request, bool ownerProbe, CancellationToken cancellation)
    {
        var job = new WindowsJob();
        var start = AnalyzerWorker.MinimalStart(Environment.ProcessPath ?? throw new BoundaryException("dotnet_host_unavailable"), request.WorkingDirectory);
        // Portable delivery is invoked as dotnet <assembly>. No apphost or shell resolution.
        start.ArgumentList.Add(Assembly.GetExecutingAssembly().Location);
        start.ArgumentList.Add(ownerProbe ? "--owner-probe" : "--worker");
        var process = new Process { StartInfo = start };
        bool started = false;
        bool assigned = false;
        try
        {
            cancellation.ThrowIfCancellationRequested();
            started = process.Start();
            if (!started) throw new BoundaryException("worker_start_failed");
            job.Assign(process);
            assigned = true;
            // An unassigned worker has no request and can only wait/exit on stdin EOF.
            await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(request, JsonDefaults.Options).AsMemory(), cancellation);
            await process.StandardInput.FlushAsync(cancellation);
            return new(job, process);
        }
        catch
        {
            // Assignment failure cannot have started an analyzer. Close the admission pipe first.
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

    public async Task Send(string action, string? command, CancellationToken cancellation)
    {
        await Process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new WorkerControl(action, command), JsonDefaults.Options).AsMemory(), cancellation);
        await Process.StandardInput.FlushAsync(cancellation);
    }
    public void Dispose() { Job.Dispose(); Process.Dispose(); }
}

internal static class AnalyzerWorker
{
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
            // Retain the foreground server's UTF-8 console association even though the handles
            // are pipes. StandardOutputEncoding only controls our reader, not the analyzer.
            UseShellExecute = false, CreateNoWindow = false, WorkingDirectory = workingDirectory,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        start.Environment.Clear();
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var dotnet = Path.GetDirectoryName(Environment.ProcessPath)!;
        start.Environment["SystemRoot"] = windows;
        start.Environment["WINDIR"] = windows;
        start.Environment["PATH"] = dotnet + ";" + Path.Combine(windows, "System32");
        start.Environment["DOTNET_ROOT"] = dotnet;
        start.Environment["DOTNET_ROOT_X64"] = dotnet;
        start.Environment["DOTNET_ROLL_FORWARD"] = "Major";
        start.Environment["DOTNET_EnableDiagnostics"] = "0";
        start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        start.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en-US";
        start.Environment["DOTNET_CLI_HOME"] = home;
        start.Environment["USERPROFILE"] = home;
        start.Environment["HOME"] = home;
        start.Environment["APPDATA"] = Path.Combine(home, "AppData");
        start.Environment["LOCALAPPDATA"] = Path.Combine(home, "LocalAppData");
        start.Environment["TEMP"] = temp;
        start.Environment["TMP"] = temp;
        return start;
    }

    public static async Task<int> Run(bool ownerProbe)
    {
        Console.InputEncoding = new UTF8Encoding(false);
        Console.OutputEncoding = new UTF8Encoding(false);
        // This is the startup handshake. EOF before admission must never launch a child.
        var first = await Console.In.ReadLineAsync();
        if (first is null) return 0;
        var writer = new EventWriter(Console.Out);
        try
        {
            if (!OperatingSystem.IsWindows() || System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture != System.Runtime.InteropServices.Architecture.X64) throw new BoundaryException("windows_x64_required");
            var request = JsonSerializer.Deserialize<WorkerRequest>(first, JsonDefaults.Options) ?? throw new BoundaryException("worker_protocol");
            if (ownerProbe) return await RunOwnerProbe(request, writer);
            return await RunAnalyzer(request, writer, Console.In);
        }
        catch
        {
            await writer.Write(new("worker_error", Data: "worker_failed"));
            return 1;
        }
    }

    private static async Task<int> RunOwnerProbe(WorkerRequest request, EventWriter writer)
    {
        // This private helper owns the SAME production kill-on-close implementation. Its parent
        // also contains it as a last-resort cleanup owner. No job handle is inherited by descendants.
        using var child = await OwnedWorker.Start(request, false, CancellationToken.None);
        var relay = Task.Run(async () =>
        {
            while (await child.Process.StandardOutput.ReadLineAsync() is { } line)
            {
                var value = JsonSerializer.Deserialize<WorkerEvent>(line, JsonDefaults.Options) ?? throw new BoundaryException("worker_protocol");
                await writer.Write(value);
            }
        });
        var drain = child.Process.StandardError.BaseStream.CopyToAsync(Stream.Null);
        var control = Task.Run(async () =>
        {
            while (await Console.In.ReadLineAsync() is { } line)
            {
                var message = JsonSerializer.Deserialize<WorkerControl>(line, JsonDefaults.Options)!;
                if (message.Action == "lose_owner")
                {
                    await writer.Write(new("owner_exiting", Data: "unexpected_owner_exit_without_dispose"));
                    // Intentionally bypass finally/Dispose. OS handle closure, not graceful code,
                    // must terminate the ready analyzer and inner worker. Only this helper exits.
                    Environment.Exit(73);
                }
                await child.Send(message.Action, message.Command, CancellationToken.None);
            }
            child.Job.Terminate();
        });
        var exit = child.Process.WaitForExitAsync();
        await Task.WhenAny(exit, control);
        if (!exit.IsCompleted) child.Job.Terminate();
        await exit;
        await Task.WhenAll(relay, drain);
        return child.Process.ExitCode;
    }

    internal static async Task<int> RunAnalyzer(WorkerRequest request, EventWriter writer, TextReader controlInput)
    {
        if (OperatingSystem.IsWindows()) WindowsConsoleEncoding.RequireUtf8();
        var start = MinimalStart(request.AnalyzerPath, request.WorkingDirectory);
        if (request.DumpPath is null) start.ArgumentList.Add("--version");
        else
        {
            start.ArgumentList.Add("analyze");
            start.ArgumentList.Add(request.DumpPath);
            foreach (var command in request.Commands)
            {
                start.ArgumentList.Add("-c");
                start.ArgumentList.Add(command);
            }
            if (!request.Interactive)
            {
                start.ArgumentList.Add("-c");
                start.ArgumentList.Add("exit");
            }
        }
        using var analyzer = new Process { StartInfo = start };
        if (!analyzer.Start()) throw new BoundaryException("analyzer_start_failed");
        await writer.Write(new("analyzer_started", Pid: analyzer.Id));
        var stdout = Pump(analyzer.StandardOutput.BaseStream, "stdout", writer, request.Interactive);
        var stderr = Pump(analyzer.StandardError.BaseStream, "stderr", writer, false);
        var controls = Task.Run(async () =>
        {
            while (await controlInput.ReadLineAsync() is { } line)
            {
                var control = JsonSerializer.Deserialize<WorkerControl>(line, JsonDefaults.Options)!;
                switch (control.Action)
                {
                    case "command" when request.Interactive && control.Command is not null:
                        await analyzer.StandardInput.WriteLineAsync(control.Command);
                        await analyzer.StandardInput.FlushAsync();
                        break;
                    case "eof": analyzer.StandardInput.Close(); break;
                    default: throw new BoundaryException("worker_control");
                }
            }
            // Extra cooperative containment for pipe loss; production owner-loss correctness is
            // the parent Job Object, including while the analyzer is busy and cannot consume EOF.
            if (!analyzer.HasExited) analyzer.Kill(true);
        });
        var exit = analyzer.WaitForExitAsync();
        await Task.WhenAny(exit, controls);
        if (controls.IsFaulted)
        {
            if (!analyzer.HasExited) analyzer.Kill(true);
            await exit;
            throw new BoundaryException("worker_control_failed");
        }
        await exit;
        await Task.WhenAll(stdout, stderr);
        long peak = 0;
        try { peak = analyzer.PeakWorkingSet64; } catch (InvalidOperationException) { }
        await writer.Write(new("analyzer_exit", ExitCode: analyzer.ExitCode, PeakBytes: peak));
        return 0;
    }

    internal static async Task Pump(Stream stream, string name, EventWriter writer, bool observeMarkers)
    {
        byte[] buffer = new byte[4096];
        string tail = "";
        int count;
        while ((count = await stream.ReadAsync(buffer)) != 0)
        {
            await writer.Write(new("output", name, Convert.ToBase64String(buffer, 0, count)));
            if (!observeMarkers) continue;
            // Fixed unescaped markers are observations only, never trusted semantic framing.
            var text = tail + Encoding.ASCII.GetString(buffer, 0, count);
            var observations = new List<(int Offset, string Marker)>();
            foreach (var marker in new[] { "<END_COMMAND_OUTPUT>", "<END_COMMAND_ERROR>" })
            {
                var offset = 0;
                while ((offset = text.IndexOf(marker, offset, StringComparison.Ordinal)) >= 0)
                {
                    if (offset + marker.Length > tail.Length) observations.Add((offset, marker));
                    offset += marker.Length;
                }
            }
            foreach (var observation in observations.OrderBy(o => o.Offset))
                await writer.Write(new("marker", name, observation.Marker));
            tail = text.Length > 20 ? text[^20..] : text;
        }
    }
}
