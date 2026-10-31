using System.Text;
using OpenCodeAvalonia.DumpMcp;
using Xunit;

namespace OpenCodeAvalonia.DumpMcp.Tests;

public sealed class ResultsTests
{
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
            result.Append("stdout", Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat(scalar, 8192))));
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
        Assert.True(result.Append("stdout", Encoding.UTF8.GetBytes(text)));
        Assert.True(result.Append("stderr", Encoding.UTF8.GetBytes("error😀")));
        result.Receipt.State = "completed_invocation";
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
            foreach (var chunk in page.Output) (chunk.Stream == "stdout" ? stdout : stderr).Append(chunk.Text);
            cursor = page.NextCursor;
            Assert.True(++pages < 100);
        } while (cursor is not null);
        Assert.True(pages > 20);
        Assert.Equal(text, stdout.ToString());
        Assert.Equal("error😀", stderr.ToString());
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
        var bytes = Encoding.UTF8.GetBytes("😀");
        result.Append("stdout", bytes[..2]);
        var first = result.Read(null, 1);
        Assert.Empty(first.Output);
        result.Append("stdout", bytes[2..]);
        Assert.Equal("😀", Assert.Single(result.Read(first.NextCursor, 1).Output).Text);
        result.Append("stderr", bytes[..2]);
        result.Receipt.State = "cancelled";
        Assert.Contains(result.Read(null, 10).Output, c => c.Stream == "stderr" && c.Text.Contains('�'));
    }

    [Theory]
    [InlineData("")] [InlineData("other:0:0")] [InlineData("{id}:-1:0")]
    [InlineData("{id}:999:0")] [InlineData("{id}:0:1")]
    [InlineData("{id}:9223372036854775808:0")] [InlineData("{id}:0:0:0")]
    public void Invalid_cursors_are_explicit_errors(string cursor)
    {
        using var workspace = new TestWorkspace();
        using var store = new ResultStore(workspace.Configuration);
        var result = store.Create("cursor");
        Assert.Equal("invalid_result_cursor", Assert.Throws<BoundaryException>(() => result.Read(cursor.Replace("{id}", result.Receipt.JobId), 1)).Code);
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
        Assert.NotNull(store.Get(result.Receipt.JobId).Read(null, 1));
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
