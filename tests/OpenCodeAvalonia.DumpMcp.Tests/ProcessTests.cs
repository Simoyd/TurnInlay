using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using OpenCodeAvalonia.DumpMcp;
using Xunit;

namespace OpenCodeAvalonia.DumpMcp.Tests;

public sealed class ProcessTests
{
    private sealed class Events : TextWriter
    {
        public override Encoding Encoding => Encoding.UTF8;
        public Channel<WorkerEvent> Values { get; } = Channel.CreateUnbounded<WorkerEvent>();
        public override Task WriteLineAsync(string? value)
        {
            Values.Writer.TryWrite(JsonSerializer.Deserialize<WorkerEvent>(value!, JsonDefaults.Options)!);
            return Task.CompletedTask;
        }
        public async Task<WorkerEvent> Until(Func<WorkerEvent, bool> predicate)
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while (true)
            {
                var value = await Values.Reader.ReadAsync(deadline.Token);
                if (predicate(value)) return value;
            }
        }
    }

    private sealed class Controls : TextReader
    {
        public Channel<string> Lines { get; } = Channel.CreateUnbounded<string>();
        public override async Task<string?> ReadLineAsync()
        {
            try { return await Lines.Reader.ReadAsync(); }
            catch (ChannelClosedException) { return null; }
        }
        public void Send(string action, string? command = null) => Lines.Writer.TryWrite(JsonSerializer.Serialize(new WorkerControl(action, command), JsonDefaults.Options));
    }

    [Theory]
    [InlineData("exit", 7)] [InlineData("eof", 0)] [InlineData("invalid-control", null)]
    public async Task Owned_fixture_process_obeys_worker_stdin_eof_exit_and_failed_control(string ending, int? expectedExit)
    {
        if (OperatingSystem.IsWindows()) return; // Native Linux fixture; no Windows containment claim.
        using var workspace = new TestWorkspace();
        var executable = Path.Combine(workspace.Root, "analyzer-fixture.sh");
        File.WriteAllText(executable, "#!/bin/bash\nprintf '<END_COMMAND_OUTPUT>'\nwhile IFS= read -r line; do\ncase \"$line\" in\ninspect) printf '😀output<END_COMMAND_OUTPUT>'; printf 'stderr' >&2;;\nexit) exit 7;;\nesac\ndone\n");
        File.SetUnixFileMode(executable, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        using var events = new Events();
        using var controls = new Controls();
        var running = AnalyzerWorker.RunAnalyzer(new(executable, "fixture.dmp", [], true, workspace.Root, 5), new(events), controls);
        var started = await events.Until(e => e.Kind == "analyzer_started");
        using var process = Process.GetProcessById(started.Pid!.Value);
        _ = process.SafeHandle;
        try
        {
            await events.Until(e => e.Kind == "marker");
            controls.Send("command", "inspect");
            await events.Until(e => e.Kind == "marker");
            controls.Send(ending == "exit" ? "command" : ending, ending == "exit" ? "exit" : null);
            if (ending == "invalid-control")
                Assert.Equal("worker_control_failed", (await Assert.ThrowsAsync<BoundaryException>(() => running.WaitAsync(TimeSpan.FromSeconds(5)))).Code);
            else
            {
                Assert.Equal(0, await running.WaitAsync(TimeSpan.FromSeconds(5)));
                var exit = await events.Until(e => e.Kind == "analyzer_exit");
                Assert.Equal(expectedExit, exit.ExitCode);
            }
            Assert.True(process.HasExited);
        }
        finally
        {
            controls.Lines.Writer.TryComplete();
            if (!process.HasExited) process.Kill(true);
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
            try { await running.WaitAsync(TimeSpan.FromSeconds(5)); } catch (BoundaryException) { }
        }
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public async Task Marker_collision_is_observed_as_raw_data_not_semantic_success(bool split)
    {
        // Split every marker across reads, including marker-looking application data and error
        // before output. Both remain observations; no private token/framing guarantee is claimed.
        using var events = new Events();
        var raw = Encoding.UTF8.GetBytes("dump text <END_COMMAND_ERROR><END_COMMAND_OUTPUT>😀");
        using var stream = split ? new ShortReads(raw) : new MemoryStream(raw);
        await AnalyzerWorker.Pump(stream, "stdout", new(events), true);
        var output = new List<byte>();
        var markers = new List<string>();
        while (events.Values.Reader.TryRead(out var item))
        {
            if (item.Kind == "output") output.AddRange(Convert.FromBase64String(item.Data!));
            if (item.Kind == "marker") markers.Add(item.Data!);
        }
        Assert.Equal(raw, output);
        Assert.Equal(new[] { "<END_COMMAND_ERROR>", "<END_COMMAND_OUTPUT>" }, markers);
    }

    private sealed class ShortReads(byte[] bytes) : MemoryStream(bytes)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => base.ReadAsync(buffer[..Math.Min(3, buffer.Length)], cancellationToken);
    }

    [Fact]
    public async Task Delivered_worker_waits_for_handshake_and_eof_does_not_launch_analyzer()
    {
        var start = new ProcessStartInfo("dotnet") { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        start.ArgumentList.Add(typeof(Program).Assembly.Location);
        start.ArgumentList.Add("--worker");
        using var process = Process.Start(start)!;
        try
        {
            process.StandardInput.Close();
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            await Task.WhenAll(process.WaitForExitAsync(), output, error).WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal(0, process.ExitCode);
            Assert.Empty(await output);
            Assert.Empty(await error);
        }
        finally
        {
            if (!process.HasExited) process.Kill(true);
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
        }
    }

    [Fact]
    public void Minimal_child_environment_does_not_inherit_secrets_hooks_or_extensions()
    {
        using var workspace = new TestWorkspace();
        var start = AnalyzerWorker.MinimalStart(typeof(Program).Assembly.Location, workspace.Root);
        Assert.False(start.UseShellExecute);
        // Analyzer Console encoding follows the inherited Windows console code page, not
        // the parent's StreamReader settings. Do not detach it from that UTF-8 console.
        Assert.False(start.CreateNoWindow);
        Assert.DoesNotContain("DOTNET_STARTUP_HOOKS", start.Environment.Keys);
        Assert.DoesNotContain("DOTNET_DIAGNOSTIC_EXTENSIONS", start.Environment.Keys);
        Assert.DoesNotContain("Authorization", start.Environment.Keys);
        Assert.Equal("0", start.Environment["DOTNET_EnableDiagnostics"]);
        Assert.Equal("Major", start.Environment["DOTNET_ROLL_FORWARD"]);
    }
}
