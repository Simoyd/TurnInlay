using System.Text;
using OpenCodeAvalonia.DumpMcp;
using Xunit;

namespace OpenCodeAvalonia.DumpMcp.Tests;

public sealed class ResultsTests
{
    [Theory]
    [InlineData(null, "missing", null)]
    [InlineData("", "invalid_utf16le_or_bom", "")]
    [InlineData("fffe4100", "utf16le-bom", "A")] // Shorter but still valid text.
    [InlineData("fffe41004200430044004500", "utf16le-bom", "ABCDE")] // Unexpected growth.
    [InlineData("fffe410000dc42004300", "invalid_utf16le_or_bom", "fffe410000dc42004300")] // Same length, corrupt surrogate.
    [InlineData("fffe41003dd8", "invalid_utf16le_or_bom", "fffe41003dd8")]
    [InlineData("fffe4100ff", "invalid_utf16le_or_bom", "fffe4100ff")]
    public void Terminal_recovery_revalidates_current_log_and_never_claims_changed_evidence_complete(
        string? hex, string encoding, string? expected)
    {
        using var workspace = new TestWorkspace();
        string id, path;
        using (var store = new ResultStore(workspace.Configuration))
        {
            var result = store.Create("terminal");
            id = result.Receipt.JobId;
            path = result.LogPath;
            File.WriteAllText(path, "ABCD", Encoding.Unicode);
            Assert.True(result.FinalizeLog());
            result.Receipt.State = "completed_invocation";
            result.Receipt.OutputComplete = true;
            result.Save();
        }
        if (hex is null) File.Delete(path);
        else File.WriteAllBytes(path, Convert.FromHexString(hex));
        using var restarted = new ResultStore(workspace.Configuration);
        var recovered = restarted.Get(id);
        // Status/inventory must not depend on a first read to invalidate stale completeness.
        Assert.False(recovered.Snapshot().OutputComplete);
        Assert.Equal(encoding, recovered.Snapshot().LogEncoding);
        Assert.Equal("retained_log_changed_or_invalid", recovered.Snapshot().Failure);
        Assert.Equal("completed_invocation", recovered.Snapshot().State); // Historical process fact.
        string? cursor = null;
        var text = new StringBuilder();
        int pages = 0;
        do
        {
            var page = recovered.Read(cursor, 2); // Force odd raw cursors for malformed logs.
            foreach (var chunk in page.Output)
            {
                Assert.Equal(encoding == "utf16le-bom" ? "cdb-log/utf16le-bom" : "cdb-log/invalid-encoding-raw-hex", chunk.Stream);
                text.Append(chunk.Text);
            }
            cursor = page.NextCursor;
            Assert.True(++pages < 32);
        } while (cursor is not null);
        Assert.Equal(expected ?? "", text.ToString());
        if (hex is not null) Assert.Equal(hex, Convert.ToHexStringLower(File.ReadAllBytes(path)));
        else Assert.False(File.Exists(path));
        restarted.Forget(id);
        Assert.Empty(restarted.Inventory());
    }

    [Fact]
    public void Terminal_recovery_preserves_valid_complete_log_and_existing_failure_facts()
    {
        using var workspace = new TestWorkspace();
        string id;
        using (var store = new ResultStore(workspace.Configuration))
        {
            var result = store.Create("terminal");
            id = result.Receipt.JobId;
            File.WriteAllText(result.LogPath, "é漢字😀", Encoding.Unicode);
            Assert.True(result.FinalizeLog());
            result.Receipt.State = "failed_process_or_start";
            result.Receipt.Failure = "analyzer_process_failed";
            result.Receipt.OutputComplete = true; // Complete capture does not imply process success.
            result.Save();
        }
        using var restarted = new ResultStore(workspace.Configuration);
        var page = restarted.Get(id).Read(null, 2048);
        Assert.True(page.Result.OutputComplete);
        Assert.Equal("analyzer_process_failed", page.Result.Failure);
        Assert.Equal("utf16le-bom", page.Result.LogEncoding);
        Assert.Equal("é漢字😀", Assert.Single(page.Output).Text);
        Assert.Null(page.NextCursor);
    }

    [Theory]
    [InlineData("fffe41003dd8")] // Unpaired high surrogate.
    [InlineData("fffe410000dc4200")] // Lone low surrogate followed by valid text.
    [InlineData("fffe4100ff")] // Odd byte tail.
    [InlineData("feff0041")] // Wrong endian BOM.
    [InlineData("636166e9")] // ANSI is never guessed as UTF-8.
    [InlineData("ff")]
    public void Interrupted_pending_log_pages_every_raw_byte_without_stuck_or_odd_cursor(string hex)
    {
        using var workspace = new TestWorkspace();
        string id;
        var bytes = Convert.FromHexString(hex);
        using (var store = new ResultStore(workspace.Configuration))
        {
            var result = store.Create("interrupted");
            id = result.Receipt.JobId;
            File.WriteAllBytes(result.LogPath, bytes);
        }
        using var restarted = new ResultStore(workspace.Configuration);
        var recovered = restarted.Get(id);
        string? cursor = null;
        var text = new StringBuilder();
        int pages = 0;
        do
        {
            var page = recovered.Read(cursor, 2); // One raw byte per page: odd cursors must work.
            Assert.Equal("interrupted_unknown", page.Result.State);
            Assert.Equal("invalid_utf16le_or_bom", page.Result.LogEncoding);
            Assert.False(page.Result.OutputComplete);
            foreach (var chunk in page.Output)
            {
                Assert.Equal("cdb-log/invalid-encoding-raw-hex", chunk.Stream);
                text.Append(chunk.Text);
            }
            cursor = page.NextCursor;
            Assert.True(++pages <= bytes.Length);
        } while (cursor is not null);
        Assert.Equal(hex, text.ToString());
        Assert.Equal(bytes, File.ReadAllBytes(recovered.LogPath));
        restarted.Forget(id);
        Assert.Empty(restarted.Inventory());
    }

    [Fact]
    public void Running_partial_bom_and_surrogate_wait_then_terminal_validation_preserves_tail()
    {
        using var workspace = new TestWorkspace();
        using var store = new ResultStore(workspace.Configuration);
        var result = store.Create("partial");
        File.WriteAllBytes(result.LogPath, [0xff]);
        var page = result.Read(null, 2);
        Assert.Empty(page.Output);
        File.WriteAllBytes(result.LogPath, [0xff, 0xfe, 0x41, 0, 0x3d, 0xd8]);
        page = result.Read(page.NextCursor, 2);
        Assert.Equal("A", Assert.Single(page.Output).Text);
        result.Receipt.State = "cancelled";
        Assert.True(result.FinalizeLog());
        var tail = result.Read(page.NextCursor, 4);
        Assert.Equal("3dd8", Assert.Single(tail.Output).Text);
        Assert.Null(tail.NextCursor);
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void Combined_log_and_pipe_cap_observes_overshoot_and_trims_only_when_finalized(bool logFirst)
    {
        using var workspace = new TestWorkspace(new() { OutputBytes = 11, RetainedBytes = 11 });
        using var store = new ResultStore(workspace.Configuration);
        var result = store.Create("limit");
        byte[] log = [0xff, 0xfe, .. Encoding.Unicode.GetBytes("ABCDE")];
        if (logFirst) File.WriteAllBytes(result.LogPath, log);
        if (!logFirst) Assert.True(result.Append("stdout", [1, 2, 3]));
        else Assert.False(result.Append("stdout", [1, 2, 3]));
        if (!logFirst) File.WriteAllBytes(result.LogPath, log);
        Assert.False(result.ObserveLog());
        Assert.Equal(log.Length, new FileInfo(result.LogPath).Length); // Running writer never truncated.
        Assert.False(result.Append("stderr", [4]));
        Assert.False(result.FinalizeLog()); // Only the owner calls this after reap/drain.
        result.Receipt.State = "output_limited";
        Assert.Equal(11, result.Receipt.CapturedBytes);
        Assert.True(result.Receipt.ObservedRawBytes > 11);
        Assert.Equal(log[..(logFirst ? 11 : 8)], File.ReadAllBytes(result.LogPath));
        Assert.False(result.Receipt.OutputComplete);
        Assert.Null(result.Read(null, 2048).NextCursor);
    }

    [Fact]
    public void Interrupted_overshoot_is_not_trimmed_and_closes_admission_after_restart()
    {
        using var workspace = new TestWorkspace(new() { OutputBytes = 4, RetainedBytes = 4 });
        string id;
        using (var store = new ResultStore(workspace.Configuration))
        {
            var result = store.Create("overshoot");
            id = result.Receipt.JobId;
            File.WriteAllBytes(result.LogPath, [0xff, 0xfe, 0x41, 0, 0x42, 0]);
        }
        using var jobs = new JobService(workspace.Configuration);
        Assert.Equal("cleanup_failed", jobs.Status().Admission);
        var page = jobs.Read(id, null);
        Assert.Equal("cleanup_failed", page.Result.State);
        Assert.Equal("A", Assert.Single(page.Output).Text);
        Assert.Equal(6, new FileInfo(Path.Combine(workspace.Configuration.ResultsRoot, id, "cdb.log")).Length);
        Assert.Throws<BoundaryException>(() => jobs.Forget(id));
    }

    [Fact]
    public void Missing_log_is_explicit_and_diagnostic_bytes_are_not_text_fallback()
    {
        using var workspace = new TestWorkspace();
        using var store = new ResultStore(workspace.Configuration);
        var result = store.Create("missing");
        result.Append("stdout", [0xe9, 0xff]);
        result.FinalizeLog();
        result.Receipt.State = "failed_process_or_start";
        var page = result.Read(null, 2048);
        Assert.Equal("missing", page.Result.LogEncoding);
        Assert.Equal(new OutputChunk("stdout/raw-hex-encoding-unknown", "e9ff"), Assert.Single(page.Output));
        Assert.False(page.Result.OutputComplete);
    }

    [Fact]
    public void Legacy_p1_receipt_without_new_fields_keeps_original_decoder_and_known_file_set()
    {
        using var workspace = new TestWorkspace();
        var id = Guid.NewGuid().ToString("N");
        var directory = Directory.CreateDirectory(Path.Combine(workspace.Configuration.ResultsRoot, id)).FullName;
        File.WriteAllText(Path.Combine(directory, "receipt.json"),
            "{\"jobId\":\"" + id + "\",\"recipe\":\"phase1\",\"state\":\"completed_invocation\"}");
        File.WriteAllBytes(Path.Combine(directory, "stdout.bin"), Encoding.UTF8.GetBytes("legacy😀"));
        File.WriteAllBytes(Path.Combine(directory, "stderr.bin"), [0xf0, 0x9f]);
        using var store = new ResultStore(workspace.Configuration);
        var result = store.Get(id);
        var page = result.Read(null, 2048);
        Assert.Equal("dotnet-dump/10.0.750501", page.Result.Backend);
        Assert.Equal("p1-utf8-pipes-lossy-upstream", page.Result.CaptureFormat);
        Assert.Equal(new OutputChunk("stdout", "legacy😀"), page.Output[0]);
        Assert.Contains('�', page.Output[1].Text);
        File.WriteAllText(Path.Combine(directory, "cdb.log"), "not owned by P1");
        Assert.Throws<BoundaryException>(() => store.Forget(id));
        File.Delete(Path.Combine(directory, "cdb.log"));
        store.Forget(id);
        Assert.False(Directory.Exists(directory));
    }

    [Theory]
    [InlineData("😀")] [InlineData("\n")] [InlineData("\u0001")]
    public void Tool_text_preserves_cursor_below_current_client_default_byte_and_line_limits(string scalar)
    {
        using var workspace = new TestWorkspace();
        string id;
        using (var store = new ResultStore(workspace.Configuration))
        {
            var result = store.Create("capability-probe/fixed-v1");
            id = result.Receipt.JobId;
            File.WriteAllText(result.LogPath, string.Concat(Enumerable.Repeat(scalar, 8192)), Encoding.Unicode);
            result.FinalizeLog();
            // Fixed probe recipe metadata accompanies every page, not just the raw output.
            for (int i = 0; i < 50; i++) result.Fact("stdin-sequence", "observed-only-not-trusted-framing; unescaped-marker-collisions-cannot-be-excluded; per-command-semantics-not-assessed");
            result.Receipt.State = "completed_invocation";
            result.Save();
        }
        using var jobs = new JobService(workspace.Configuration);
        string? cursor = null;
        var reconstructed = new StringBuilder();
        int pages = 0;
        do
        {
            var reply = new DumpTools(jobs).ReadResult(id, cursor);
            var text = Assert.IsType<ModelContextProtocol.Protocol.TextContentBlock>(Assert.Single(reply.Content)).Text;
            Assert.True(Encoding.UTF8.GetByteCount(text) <= 50 * 1024, $"Tool text is {Encoding.UTF8.GetByteCount(text)} bytes");
            Assert.True(text.Split('\n').Length <= 2000);
            using var parsed = System.Text.Json.JsonDocument.Parse(text);
            foreach (var chunk in parsed.RootElement.GetProperty("output").EnumerateArray()) reconstructed.Append(chunk.GetProperty("text").GetString());
            cursor = parsed.RootElement.GetProperty("nextCursor").GetString();
            Assert.True(++pages < 10);
        } while (cursor is not null);
        Assert.Equal(string.Concat(Enumerable.Repeat(scalar, 8192)), reconstructed.ToString());
        Assert.Equal(4, pages);
    }

    [Fact]
    public void Large_unicode_output_round_trips_by_scalar_with_stream_provenance()
    {
        using var workspace = new TestWorkspace();
        using var store = new ResultStore(workspace.Configuration);
        var result = store.Create("unicode");
        var text = string.Concat(Enumerable.Repeat("😀\"\n漢字é", 20000));
        File.WriteAllText(result.LogPath, text, Encoding.Unicode);
        Assert.True(result.Append("stderr", Encoding.UTF8.GetBytes("error😀")));
        result.Receipt.State = "completed_invocation";
        result.FinalizeLog();
        result.Receipt.OutputComplete = true;
        string? cursor = null;
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();
        int pages = 0;
        do
        {
            var page = result.Read(cursor, 4096);
            Assert.True(page.Output.Sum(c => c.Text.EnumerateRunes().Count()) <= 4096);
            Assert.Equal("not_assessed", page.SemanticStatus);
            foreach (var chunk in page.Output) (chunk.Stream == "cdb-log/utf16le-bom" ? stdout : stderr).Append(chunk.Text);
            cursor = page.NextCursor;
            Assert.True(++pages < 100);
        } while (cursor is not null);
        Assert.True(pages > 20);
        Assert.Equal(text, stdout.ToString());
        Assert.Equal(Convert.ToHexStringLower(Encoding.UTF8.GetBytes("error😀")), stderr.ToString());
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)] [InlineData(6)]
    public void Combined_raw_byte_limit_preserves_exact_prefix_even_inside_utf8(int limit)
    {
        using var workspace = new TestWorkspace(new() { OutputBytes = limit, RetainedBytes = limit });
        using var store = new ResultStore(workspace.Configuration);
        var result = store.Create("limit");
        Assert.True(result.Append("stderr", "x"u8));
        var raw = Encoding.UTF8.GetBytes("😀é!");
        Assert.False(result.Append("stdout", raw));
        Assert.Equal(limit, result.Snapshot().CapturedBytes);
        Assert.Equal(raw[..(limit - 1)], File.ReadAllBytes(Path.Combine(result.DirectoryPath, "stdout.bin")));
        Assert.False(result.Append("stderr", "!"u8));
        result.Receipt.State = "output_limited";
        var page = result.Read(null, 4096);
        Assert.Null(page.NextCursor);
        Assert.False(page.Result.OutputComplete);
    }

    [Fact]
    public void Partial_running_scalar_waits_for_remaining_bytes_and_terminal_incomplete_scalar_is_visible()
    {
        using var workspace = new TestWorkspace();
        using var store = new ResultStore(workspace.Configuration);
        var result = store.Create("split");
        var bytes = Encoding.Unicode.GetBytes("😀");
        File.WriteAllBytes(result.LogPath, [0xff, 0xfe, .. bytes[..2]]);
        var first = result.Read(null, 2);
        Assert.Empty(first.Output);
        File.WriteAllBytes(result.LogPath, [0xff, 0xfe, .. bytes]);
        Assert.Equal("😀", Assert.Single(result.Read(first.NextCursor, 2).Output).Text);
        result.Append("stderr", bytes[..2]);
        result.Receipt.State = "cancelled";
        Assert.Contains(result.Read(null, 10).Output, c => c.Stream == "stderr/raw-hex-encoding-unknown" && c.Text == "3dd8");
    }

    [Theory]
    [InlineData("")] [InlineData("other:0:0")] [InlineData("{id}:-1:0")]
    [InlineData("{id}:999:0")] [InlineData("{id}:0:1")]
    [InlineData("{id}:9223372036854775808:0")] [InlineData("{id}:0:0:1")]
    public void Invalid_cursors_are_explicit_errors(string cursor)
    {
        using var workspace = new TestWorkspace();
        using var store = new ResultStore(workspace.Configuration);
        var result = store.Create("cursor");
        Assert.Equal("invalid_result_cursor", Assert.Throws<BoundaryException>(() => result.Read(cursor.Replace("{id}", result.Receipt.JobId), 2)).Code);
    }

    [Fact]
    public void Restart_preserves_terminal_receipts_and_marks_incomplete_jobs_unknown_without_resume()
    {
        using var workspace = new TestWorkspace();
        string runningId, completedId;
        using (var store = new ResultStore(workspace.Configuration))
        {
            var running = store.Create("running");
            runningId = running.Receipt.JobId;
            running.Append("stdout", "partial"u8);
            var complete = store.Create("done");
            completedId = complete.Receipt.JobId;
            complete.Receipt.State = "completed_invocation";
            complete.Receipt.OutputComplete = true;
            complete.Save();
        }
        using var restarted = new ResultStore(workspace.Configuration);
        var receipt = restarted.Get(runningId).Snapshot();
        Assert.Equal("interrupted_unknown", receipt.State);
        Assert.Equal("server_restarted_no_resume", receipt.Failure);
        Assert.Equal(7, receipt.CapturedBytes);
        Assert.False(receipt.OutputComplete);
        Assert.Equal("completed_invocation", restarted.Get(completedId).Snapshot().State);
        restarted.Forget(runningId);
        Assert.Throws<BoundaryException>(() => restarted.Get(runningId));
        Assert.Single(restarted.Inventory());
    }

    [Fact]
    public void Retention_refuses_admission_and_forget_never_deletes_unknown_files_or_active_results()
    {
        using var workspace = new TestWorkspace(new() { RetainedResults = 1 });
        using var store = new ResultStore(workspace.Configuration);
        var result = store.Create("one");
        Assert.Equal("result_capacity_forget_completed_result", Assert.Throws<BoundaryException>(() => store.Create("two")).Code);
        Assert.Equal("result_not_forgettable", Assert.Throws<BoundaryException>(() => store.Forget(result.Receipt.JobId)).Code);
        result.Receipt.State = "cancelled";
        var unknown = Path.Combine(result.DirectoryPath, "operator-file");
        File.WriteAllText(unknown, "owned fixture");
        Assert.Equal("unclassified_result_files", Assert.Throws<BoundaryException>(() => store.Forget(result.Receipt.JobId)).Code);
        Assert.True(File.Exists(unknown));
        Assert.NotNull(store.Get(result.Receipt.JobId).Read(null, 2));
        File.Delete(unknown);
        store.Forget(result.Receipt.JobId);
        Assert.NotNull(store.Create("two"));
    }

    [Fact]
    public void Partial_forget_failure_removes_disposed_entry_closes_admission_and_survives_restart()
    {
        if (OperatingSystem.IsWindows()) return; // Linux permission fault, not Windows ACL proof.
        using var workspace = new TestWorkspace();
        using (var store = new ResultStore(workspace.Configuration))
        {
            var result = store.Create("forget");
            File.WriteAllBytes(result.LogPath, [0xff, 0xfe]);
            result.Append("stdout", "evidence"u8);
            result.Receipt.State = "cancelled";
            var mode = File.GetUnixFileMode(workspace.Configuration.ResultsRoot);
            // Child contents remain deletable; removing the now-empty child from its parent fails.
            File.SetUnixFileMode(workspace.Configuration.ResultsRoot, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            try
            {
                Assert.Equal("forget_incomplete_retained_files_operator_review_required", Assert.Throws<BoundaryException>(() => store.Forget(result.Receipt.JobId)).Code);
                Assert.True(Directory.Exists(result.DirectoryPath));
                Assert.False(File.Exists(Path.Combine(result.DirectoryPath, "stdout.bin")));
                Assert.False(File.Exists(result.LogPath));
                Assert.Empty(store.Inventory());
                Assert.Equal("unknown_result", Assert.Throws<BoundaryException>(() => store.Get(result.Receipt.JobId)).Code);
                Assert.Equal("unclassified_retained_results_operator_review_required", Assert.Throws<BoundaryException>(() => store.Create("blocked")).Code);
            }
            finally { File.SetUnixFileMode(workspace.Configuration.ResultsRoot, mode); }
        }
        using var restarted = new ResultStore(workspace.Configuration);
        Assert.True(restarted.UnclassifiedRetainedFiles);
        using var jobs = new JobService(workspace.Configuration);
        Assert.Equal("retention_review_required", jobs.Status().Admission);
    }
}
