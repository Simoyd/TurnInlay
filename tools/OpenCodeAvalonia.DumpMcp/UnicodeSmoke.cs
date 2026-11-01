using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace OpenCodeAvalonia.DumpMcp;

// Operator-only smoke check, not a debugger API or a formatter workaround.
public sealed record UnicodeObservation(string State, bool OutputComplete, bool AsciiPresent,
    bool UnicodePresent, string[] StringLines, bool NativeUnicodePresent)
{
    // Literal test-output evidence, not a command-success verdict. Older reports lack it.
    public string[] SosDiagnostics { get; init; } = [];
}
public sealed record UnicodeSmokeReport(string State, UnicodeObservation? Direct = null,
    UnicodeObservation? Bridge = null, bool? SameStringRendering = null, string? Failure = null,
    string? FixturePath = null, SessionSmokeReport? Sessions = null);

internal static class UnicodeSmoke
{
    internal static UnicodeSmokeReport? ReadReport(ServerConfiguration config)
    {
        var path = SafePaths.Child(config.StateRoot, "unicode-test.json");
        if (!File.Exists(path)) return null;
        try
        {
            PrivateFiles.RequirePrivate(path);
            if (new FileInfo(path).Length > 16 * 1024) return new("unreadable");
            return JsonSerializer.Deserialize<UnicodeSmokeReport>(File.ReadAllText(path), JsonDefaults.Options);
        }
        catch { return new("unreadable"); }
    }

    internal static async Task Run(ServerConfiguration config)
    {
        var reportPath = SafePaths.Child(config.StateRoot, "unicode-test.json");
        if (File.Exists(reportPath)) PrivateFiles.RequirePrivate(reportPath);
        Save(new("running"));
        try
        {
            AnalyzerRunner.ValidateInstallationFiles(config.AnalyzerPath);
            var root = SafePaths.Child(config.StateRoot, "unicode-tests");
            SafePaths.Check(root);
            var run = SafePaths.Child(root, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(run);
            PrivateFiles.RequirePrivate(run);
            // Separate test output: never consume or evict the user's retained results.
            var state = Directory.CreateDirectory(SafePaths.Child(run, "state")).FullName;
            var test = config with { StateRoot = state };
            var bundle = await KnownValueFixture.Prepare(test);
            var dump = SafePaths.Child(bundle, "dump café 漢字 😀.dmp");
            File.Move(SafePaths.Child(bundle, "dump.dmp"), dump); // Test-owned path exercises native argument fidelity.
            var addresses = JsonSerializer.Deserialize<KnownValueFixture.StringAddress[]>(
                File.ReadAllText(SafePaths.Child(bundle, "unicode-addresses.json")), JsonDefaults.Options)!;
            var commands = Commands(config.SosPath, addresses);
            var script = SafePaths.Child(run, "commands.txt");
            File.WriteAllLines(script, commands, new UTF8Encoding(false));

            var directLog = SafePaths.Child(run, "direct.log");
            await Direct(config, dump, script, directLog, run);
            var directText = File.ReadAllText(directLog, Encoding.Unicode);
            var direct = Observe("exited", true, directText);

            using var jobs = new JobService(test);
            await jobs.StartAsync(default);
            var opened = jobs.Open(dump);
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(KnownValueFixture.OperationSeconds));
            var text = new StringBuilder();
            ResultPage page;
            try
            {
                foreach (var command in commands) await jobs.Send(opened.SessionId, command, deadline.Token);
                string? cursor = null;
                do
                {
                    page = jobs.Read(opened.JobId, cursor);
                    foreach (var chunk in page.Output.Where(c => c.Stream == "cdb-log/utf16le-bom")) text.Append(chunk.Text);
                    cursor = page.NextCursor;
                    // This is test-client polling of incremental output, not command completion detection.
                    if (page.Result.State == "running") await Task.Delay(100, deadline.Token);
                } while (page.Result.State == "running" || cursor is not null);
            }
            finally { await jobs.StopAsync(default); }
            var bridge = Observe(page.Result.State, page.Result.OutputComplete, text.ToString());
            var sessions = await SessionSmoke.Run(test, dump);
            Save(new("completed", direct, bridge, direct.StringLines.SequenceEqual(bridge.StringLines), FixturePath: dump, Sessions: sessions));
            Console.WriteLine("unicode_test_completed; report available through server_status; no Unicode success inferred from exit zero");
        }
        catch (Exception ex)
        {
            Save(new("failed", Failure: ex is BoundaryException b ? b.Code : ex.GetType().Name));
            Console.WriteLine("unicode_test_failed; report available through server_status");
        }

        void Save(UnicodeSmokeReport report) => File.WriteAllText(reportPath, JsonSerializer.Serialize(report, JsonDefaults.Options));
    }

    internal static string[] Commands(string sos, KnownValueFixture.StringAddress[] strings)
    {
        SafePaths.Check(sos);
        if (sos.IndexOfAny([';', '\r', '\n', '"']) >= 0) throw new BoundaryException("unsupported_smoke_path");
        // This same-host fixture needs no symbol server. CDB's default srv* caused SOS
        // initialization to fail in the isolated worker; configure both test clients alike.
        // Ordinary MCP sessions still leave symbol policy entirely to the caller.
        var commands = new List<string> { ".unloadall", ".load " + sos, ".sympath .", ".chain", "r @$t0 = 0n41", "? @$t0 + 1" };
        foreach (var value in strings)
        {
            if (!value.Object.All(char.IsAsciiHexDigit) || !value.Characters.All(char.IsAsciiHexDigit))
                throw new BoundaryException("invalid_fixture_address");
            commands.Add("!sos.dumpobj " + value.Object);
            commands.Add("du " + value.Characters + " L0n" + value.Length);
            commands.Add(".printf \"NATIVE: %mu\\n\", " + value.Characters);
        }
        commands.Add("q");
        return commands.ToArray();
    }

    internal static UnicodeObservation Observe(string state, bool complete, string text)
    {
        var values = new KnownValues();
        var lines = text.Split('\n').Select(l => l.TrimEnd('\r')).ToArray();
        return new(state, complete, text.Contains(values.Ascii, StringComparison.Ordinal),
            text.Contains(values.ExceptionMessage, StringComparison.Ordinal),
            lines.Where(l => l.StartsWith("String:", StringComparison.Ordinal)).ToArray(),
            text.Contains("NATIVE: " + values.ExceptionMessage, StringComparison.Ordinal))
        {
            SosDiagnostics = lines.Where(l => l.Contains("sos.dll: image ", StringComparison.OrdinalIgnoreCase) ||
                l.StartsWith("SOS_HOSTING:", StringComparison.Ordinal)).ToArray()
        };
    }

    private static async Task Direct(ServerConfiguration config, string dump, string script, string log, string work)
    {
        // Deliberately normal Windows environment/console association for the comparison.
        // Only fixed commands against this test's own dump run here, never MCP input.
        var start = new ProcessStartInfo(config.AnalyzerPath)
        {
            UseShellExecute = false, WorkingDirectory = work,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var value in new[] { "-noshell", "-nosqm", "-logou", log, "-cf", script, "-z", dump }) start.ArgumentList.Add(value);
        using var process = new Process { StartInfo = start };
        using var job = new WindowsJob();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(KnownValueFixture.OperationSeconds));
        bool started = false, assigned = false;
        Task output = Task.CompletedTask, error = Task.CompletedTask;
        try
        {
            started = process.Start();
            if (!started) throw new BoundaryException("direct_cdb_start_failed");
            job.Assign(process);
            assigned = true;
            output = process.StandardOutput.BaseStream.CopyToAsync(Stream.Null);
            error = process.StandardError.BaseStream.CopyToAsync(Stream.Null);
            var finished = Task.WhenAll(process.WaitForExitAsync(), output, error);
            while (!finished.IsCompleted)
            {
                deadline.Token.ThrowIfCancellationRequested();
                if (File.Exists(log) && new FileInfo(log).Length > config.Limits.OutputBytes)
                    throw new BoundaryException("direct_test_output_limit");
                await Task.WhenAny(finished, Task.Delay(100, deadline.Token));
            }
            await finished;
            if (process.ExitCode != 0) throw new BoundaryException("direct_cdb_process_failed");
        }
        finally
        {
            if (started)
            {
                if (assigned) job.Terminate();
                else if (!process.HasExited) process.Kill(true);
                using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(config.Limits.CleanupSeconds));
                await Task.WhenAll(process.WaitForExitAsync(cleanup.Token), output, error,
                    job.WaitEmptyAsync(cleanup.Token)).WaitAsync(cleanup.Token);
            }
        }
    }
}
