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
            Path.Combine(workspace.Root, "fixture.dmp"), [], workspace.Root,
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
            (ownerLoss ? "while :; do :; done\n" : "if IFS= read -r line; then exit 9; fi\nexit 7\n"));
        File.SetUnixFileMode(executable, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        using var events = new Events();
        using var controls = new Controls();
        var running = AnalyzerWorker.RunAnalyzer(new(executable, Path.Combine(workspace.Root, "fixture.dmp"), [], workspace.Root,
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
    public void Cdb_batch_arguments_are_separate_and_initialization_and_extension_paths_are_controlled()
    {
        using var workspace = new TestWorkspace();
        var dump = Path.Combine(workspace.Root, "dump with spaces.dmp");
        var ini = Path.Combine(workspace.Root, "empty.ini");
        var log = Path.Combine(workspace.Root, "cdb.log");
        var sos = Path.Combine(workspace.Root, "installed sos", "sos.dll");
        var commands = AnalyzerRunner.Setup(sos, workspace.Root, workspace.Root);
        commands.Add("lm");
        var start = AnalyzerWorker.CdbStart(new(typeof(Program).Assembly.Location, dump, commands.ToArray(), workspace.Root, ini, log, 5));
        Assert.Equal(new[] { "-noshell", "-nosqm", "-sins", "-cf", ini, "-logou", log, "-z", dump,
            "-c", ".catch { " + string.Join("; ", commands) + " }; .catch { .chain }; .catch { version }; q" }, start.ArgumentList);
        Assert.Contains(".load " + sos, commands);
        Assert.Contains(".unloadall", commands);
        Assert.Contains(".chain", commands);
        Assert.DoesNotContain("INIT", start.Environment.Keys);
        Assert.DoesNotContain(start.Environment.Keys, key => key.StartsWith("_NT_", StringComparison.Ordinal));
        Assert.Equal(workspace.Root, start.WorkingDirectory);
        Assert.DoesNotContain(start.ArgumentList, arg => arg is "-p" or "-remote" or "-server" or "-cfr");
    }

    [Theory]
    [InlineData("Probe User")]
    [InlineData(@"Probe User\.dotnet\sos")]
    public void Cdb_load_uses_a_validated_unquoted_path_without_changing_other_path_grammars(string directory)
    {
        using var workspace = new TestWorkspace();
        var sos = Path.Combine(workspace.Root, directory, "sos.dll");
        var commands = AnalyzerRunner.Setup(sos, workspace.Root, workspace.Root);
        Assert.Contains(".load " + sos, commands);
        Assert.Contains(".extpath \"" + Path.GetDirectoryName(sos) + "\"", commands);
        Assert.Contains(".sympath \"" + workspace.Root + ";srv*" + workspace.Root + "*https://msdl.microsoft.com/download/symbols\"", commands);
        Assert.Contains(".load " + sos + "; .chain", string.Join("; ", commands));
    }

    [Fact]
    public void Cdb_context_error_skips_dependent_inspection_but_not_final_quit()
    {
        using var workspace = new TestWorkspace();
        var recipe = Inspection.Create(InspectionOperation.ManagedStacks,
            JsonDocument.Parse("{\"threadIndex\":2147483647}").RootElement);
        var start = AnalyzerWorker.CdbStart(new(typeof(Program).Assembly.Location,
            Path.Combine(workspace.Root, "dump.dmp"), recipe.Commands, workspace.Root,
            Path.Combine(workspace.Root, "empty.ini"), Path.Combine(workspace.Root, "cdb.log"), 5));
        // Both context selection and inspection share the block. An invalid context must not
        // fall through to a stack for the wrong thread; quit is outside the error boundary.
        Assert.Equal(".catch { ~2147483647s; !sos.clrstack }; .catch { .chain }; .catch { version }; q", start.ArgumentList[^1]);
    }

    [Fact]
    public void Cdb_probe_isolates_errors_so_later_observations_and_quit_remain_reachable()
    {
        using var workspace = new TestWorkspace();
        Assert.All(AnalyzerRunner.FixedProbe, command =>
        {
            Assert.StartsWith(".catch { ", command);
            Assert.EndsWith(" }", command);
        });
        var start = AnalyzerWorker.CdbStart(new(typeof(Program).Assembly.Location,
            Path.Combine(workspace.Root, "dump.dmp"), AnalyzerRunner.FixedProbe, workspace.Root,
            Path.Combine(workspace.Root, "empty.ini"), Path.Combine(workspace.Root, "cdb.log"), 5));
        var batch = start.ArgumentList[^1];
        Assert.Contains(".catch { !sos.oca_phase1b_invalid_command }; .catch { !sos.dumpobj 0 }; .catch { !sos.clrthreads }", batch);
        Assert.EndsWith(".catch { !sos.dumpheap -type OpenCodeAvalonia.DumpMcp.KnownValues } }; .catch { .chain }; .catch { version }; q", batch);
        // These are command-construction assertions, not execution by a CDB interpreter.
    }

    [Theory]
    [InlineData(".load \"missing-sos.dll\"")]
    [InlineData("!sos.oca_invalid_inspection")]
    public void Cdb_final_extension_evidence_and_quit_survive_primary_batch_errors(string command)
    {
        using var workspace = new TestWorkspace();
        var start = AnalyzerWorker.CdbStart(new(typeof(Program).Assembly.Location,
            Path.Combine(workspace.Root, "dump.dmp"), [command], workspace.Root,
            Path.Combine(workspace.Root, "empty.ini"), Path.Combine(workspace.Root, "cdb.log"), 5));
        Assert.Equal(".catch { " + command + " }; .catch { .chain }; .catch { version }; q", start.ArgumentList[^1]);
        // Source-level CDB program construction, not Windows execution or selected-SOS proof.
    }

    [Theory]
    [InlineData("bad;path")] [InlineData("$alias")] [InlineData("bad\"path")]
    [InlineData("bad\npath")] [InlineData("漢字")] [InlineData("bad*path")]
    public void Cdb_interpreter_paths_reject_expansion_separators_and_unproved_unicode(string name)
    {
        using var workspace = new TestWorkspace();
        Assert.Throws<BoundaryException>(() => AnalyzerRunner.QuotePath(Path.Combine(workspace.Root, name)));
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
