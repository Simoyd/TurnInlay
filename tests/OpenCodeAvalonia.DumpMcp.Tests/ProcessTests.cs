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
    }

    private sealed class BlockingInput : TextReader
    {
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<string?> Released { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override string? ReadLine()
        {
            Entered.TrySetResult();
            return Released.Task.GetAwaiter().GetResult();
        }
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task Synchronous_console_style_owner_input_does_not_block_analyzer_exit_or_owner_loss(bool ownerLoss)
    {
        if (OperatingSystem.IsWindows()) return; // Native Linux child, actual BCL synchronized reader.
        using var workspace = new TestWorkspace();
        var executable = Path.Combine(workspace.Root, "console-input-fixture.sh");
        File.WriteAllText(executable, "#!/bin/bash\nprintf 'finished'\n" +
            (ownerLoss ? "while :; do :; done\n" : "exit 7\n"));
        File.SetUnixFileMode(executable, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        using var events = new Events();
        using var input = new BlockingInput();
        using var synchronized = TextReader.Synchronized(input); // Like Console.In, even ReadLineAsync blocks synchronously.
        var running = Task.Run(() => AnalyzerWorker.RunAnalyzer(new(executable,
            Path.Combine(workspace.Root, "fixture.dmp"), workspace.Root,
            Path.Combine(workspace.Root, "empty.ini"), Path.Combine(workspace.Root, "cdb.log"), 5), new(events), synchronized));
        Process? process = null;
        try
        {
            var started = await events.Until(e => e.Kind == "analyzer_started");
            process = ownerLoss ? Process.GetProcessById(started.Pid!.Value) : null;
            if (process is not null) _ = process.SafeHandle;
            await input.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            if (ownerLoss) input.Released.TrySetResult(null);
            Assert.Equal(0, await running.WaitAsync(TimeSpan.FromSeconds(5)));
            var exit = await events.Until(e => e.Kind == "analyzer_exit");
            if (!ownerLoss)
            {
                Assert.Equal(7, exit.ExitCode);
                Assert.False(input.Released.Task.IsCompleted); // Live owner need not close stdin for normal completion.
            }
            if (process is not null) Assert.True(process.HasExited);
        }
        finally
        {
            input.Released.TrySetResult(null);
            try
            {
                if (process is not null)
                {
                    if (!process.HasExited) process.Kill(true);
                    await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
                }
                await running.WaitAsync(TimeSpan.FromSeconds(5));
            }
            finally { process?.Dispose(); }
        }
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task Owned_batch_fixture_drains_exit_or_terminates_on_owner_eof(bool ownerLoss)
    {
        if (OperatingSystem.IsWindows()) return; // Native Linux fixture; no Windows containment claim.
        using var workspace = new TestWorkspace();
        var executable = Path.Combine(workspace.Root, "analyzer-fixture.sh");
        File.WriteAllText(executable, "#!/bin/bash\nprintf '😀output<END_COMMAND_OUTPUT>'; printf 'stderr' >&2\n" +
            (ownerLoss ? "while :; do :; done\n" : "exit 7\n"));
        File.SetUnixFileMode(executable, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        using var events = new Events();
        using var controls = new Controls();
        var running = AnalyzerWorker.RunAnalyzer(new(executable, Path.Combine(workspace.Root, "fixture.dmp"), workspace.Root,
            Path.Combine(workspace.Root, "empty.ini"), Path.Combine(workspace.Root, "cdb.log"), 5), new(events), controls);
        Process? process = null;
        try
        {
            var started = await events.Until(e => e.Kind == "analyzer_started");
            // A normal one-shot child may already be reaped when its started event is consumed.
            process = ownerLoss ? Process.GetProcessById(started.Pid!.Value) : null;
            if (process is not null) _ = process.SafeHandle;
            if (ownerLoss) controls.Lines.Writer.TryComplete();
            Assert.Equal(0, await running.WaitAsync(TimeSpan.FromSeconds(5)));
            var exit = await events.Until(e => e.Kind == "analyzer_exit");
            if (!ownerLoss) Assert.Equal(7, exit.ExitCode);
            if (process is not null) Assert.True(process.HasExited);
        }
        finally
        {
            controls.Lines.Writer.TryComplete();
            try
            {
                if (process is not null)
                {
                    if (!process.HasExited) process.Kill(true);
                    await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
                }
                try { await running.WaitAsync(TimeSpan.FromSeconds(5)); } catch (BoundaryException) { }
            }
            finally { process?.Dispose(); }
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
        await AnalyzerWorker.Pump(stream, "stdout", new(events));
        var output = new List<byte>();
        var markers = new List<string>();
        while (events.Values.Reader.TryRead(out var item))
        {
            if (item.Kind == "output") output.AddRange(Convert.FromBase64String(item.Data!));
            if (item.Kind == "marker") markers.Add(item.Data!);
        }
        Assert.Equal(raw, output);
        Assert.Empty(markers); // No REPL markers or completion protocol remain.
    }

    private sealed class ShortReads(byte[] bytes) : MemoryStream(bytes)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => base.ReadAsync(buffer[..Math.Min(3, buffer.Length)], cancellationToken);
    }

    [Theory]
    [InlineData("--worker", 0)]
    [InlineData("--fixture-capture-worker", 0)]
    [InlineData("--known-value-child", 1)]
    public async Task Delivered_worker_waits_for_handshake_and_eof_does_not_launch_analyzer(string mode, int expectedExit)
    {
        var start = new ProcessStartInfo("dotnet") { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        start.ArgumentList.Add(typeof(Program).Assembly.Location);
        start.ArgumentList.Add(mode);
        using var process = Process.Start(start)!;
        try
        {
            process.StandardInput.Close();
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            await Task.WhenAll(process.WaitForExitAsync(), output, error).WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal(expectedExit, process.ExitCode);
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
    public void Cdb_opens_without_domain_commands_or_automatic_quit()
    {
        using var workspace = new TestWorkspace();
        var dump = Path.Combine(workspace.Root, "dump with spaces.dmp");
        var ini = Path.Combine(workspace.Root, "empty.ini");
        var log = Path.Combine(workspace.Root, "cdb.log");
        var start = AnalyzerWorker.CdbStart(new(typeof(Program).Assembly.Location, dump, workspace.Root, ini, log, 5));
        Assert.Equal(new[] { "-noshell", "-nosqm", "-sins", "-cf", ini, "-logou", log, "-z", dump }, start.ArgumentList);
        Assert.DoesNotContain("INIT", start.Environment.Keys);
        Assert.DoesNotContain(start.Environment.Keys, key => key.StartsWith("_NT_", StringComparison.Ordinal));
        Assert.Equal(workspace.Root, start.WorkingDirectory);
        Assert.DoesNotContain(start.ArgumentList, arg => arg is "-p" or "-remote" or "-server" or "-cfr");
    }

    [Fact]
    public async Task Interactive_input_preserves_state_and_emits_output_before_exit()
    {
        if (OperatingSystem.IsWindows()) return;
        using var workspace = new TestWorkspace();
        var executable = Path.Combine(workspace.Root, "interactive.sh");
        File.WriteAllText(executable, "#!/bin/bash\nvalue=''\nwhile IFS= read -r line; do\ncase \"$line\" in\nset*) value=\"${line:4}\"; printf 'stored\\n';;\nget) printf '%s\\n' \"$value\";;\nquit) exit 0;;\n*) printf 'invalid\\n' >&2;;\nesac\ndone\n");
        File.SetUnixFileMode(executable, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        using var events = new Events();
        using var input = new Controls();
        var running = AnalyzerWorker.RunAnalyzer(new(executable, Path.Combine(workspace.Root, "a.dmp"), workspace.Root,
            Path.Combine(workspace.Root, "empty.ini"), Path.Combine(workspace.Root, "cdb.log"), 5), new(events), input);
        try
        {
            await events.Until(e => e.Kind == "analyzer_started");
            input.Lines.Writer.TryWrite("set café漢字e\u0301😀");
            await events.Until(e => e.Kind == "output" && Encoding.UTF8.GetString(Convert.FromBase64String(e.Data!)).Contains("stored"));
            Assert.False(running.IsCompleted);
            input.Lines.Writer.TryWrite("invalid");
            await events.Until(e => e.Kind == "output" && e.Stream == "stderr");
            input.Lines.Writer.TryWrite("get");
            var output = await events.Until(e => e.Kind == "output" && e.Stream == "stdout");
            Assert.Equal("café漢字e\u0301😀\n", Encoding.UTF8.GetString(Convert.FromBase64String(output.Data!)));
            input.Lines.Writer.TryWrite("quit");
            Assert.Equal(0, await running.WaitAsync(TimeSpan.FromSeconds(5)));
        }
        finally
        {
            input.Lines.Writer.TryComplete();
            await running.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }

    [Fact]
    public void Known_values_include_long_unicode_marker_and_exception_cases_without_user_data()
    {
        var values = new KnownValues();
        Assert.Contains("café", values.Latin);
        Assert.Contains("漢字", values.Cjk);
        Assert.Contains("e\u0301", values.Combining);
        Assert.Contains("😀", values.Supplementary);
        Assert.Contains("<END_COMMAND_OUTPUT>", values.Markers);
        Assert.True(Encoding.UTF8.GetByteCount(values.Long) > 8192);
        Assert.EndsWith("|LONG-END", values.Long);
        Assert.Contains("😀", values.ExceptionMessage);
    }

    [Fact]
    public void Minimal_child_environment_does_not_inherit_secrets_hooks_or_extensions()
    {
        using var workspace = new TestWorkspace();
        var start = AnalyzerWorker.MinimalStart(typeof(Program).Assembly.Location, workspace.Root);
        Assert.False(start.UseShellExecute);
        Assert.True(start.CreateNoWindow);
        Assert.DoesNotContain("DOTNET_STARTUP_HOOKS", start.Environment.Keys);
        Assert.DoesNotContain("DOTNET_DIAGNOSTIC_EXTENSIONS", start.Environment.Keys);
        Assert.DoesNotContain("Authorization", start.Environment.Keys);
        Assert.Equal("0", start.Environment["DOTNET_EnableDiagnostics"]);
        Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), start.Environment["PROGRAMFILES"]);
        Assert.DoesNotContain("INIT", start.Environment.Keys);
        Assert.DoesNotContain("_NT_DEBUGGER_EXTENSION_PATH", start.Environment.Keys);
    }
}
