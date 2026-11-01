using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace OpenCodeAvalonia.DumpMcp;

public sealed record SessionSmokeReport(string State, int IdleSeconds, string[] PassedChecks, string? Failure = null);

// Only the existing operator-owned test route calls this. No extra MCP analysis/control API.
internal static class SessionSmoke
{
    private const int TestIdleSeconds = 5;

    internal static async Task<SessionSmokeReport> Run(ServerConfiguration configuration, string dump)
    {
        var passed = new List<string>();
        try
        {
            var root = Directory.CreateDirectory(SafePaths.Child(configuration.StateRoot, "session-checks")).FullName;
            var config = configuration with { StateRoot = root, Limits = configuration.Limits with { IdleSeconds = TestIdleSeconds } };
            using var jobs = new JobService(config);
            await jobs.StartAsync(default);
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(KnownValueFixture.OperationSeconds));
            var pages = new Dictionary<string, (string? Cursor, StringBuilder Text)>();
            var hash = Hash(dump);
            var first = jobs.Open(dump, "first");
            var second = jobs.Open(dump, "second");
            await Send(first, "r @$t0 = 0n41\n.printf \"FIRST:%d\\n\", @$t0");
            await Send(second, "r @$t0 = 0n99\n.printf \"SECOND:%d\\n\", @$t0");
            await Text(first, "FIRST:41", second);
            await Text(second, "SECOND:99", first);
            passed.Add("direct_unicode_path_and_independent_same_file_sessions");
            bool denied = false;
            try { using var write = new FileStream(dump, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete); }
            catch (IOException) { denied = true; }
            Check(denied, "source_write_was_not_denied");
            denied = false;
            try { File.Delete(dump); } // Only this invocation's newly captured disposable fixture.
            catch (IOException) { denied = true; }
            Check(denied, "source_delete_was_not_denied");
            passed.Add("active_source_write_and_delete_denied");
            await jobs.Close(first.SessionId);
            await Send(second, ".printf \"AFTER_CLOSE:%d\\n\", @$t0");
            await Text(second, "AFTER_CLOSE:99");
            Check((await jobs.Refresh(second.SessionId, deadline.Token)).JobId == second.JobId, "preserved_run_changed");
            passed.Add("close_isolation_and_preserved_refresh");

            var alias = SafePaths.Child(root, "local-alias");
            CreateJunction(alias, Path.GetDirectoryName(dump)!);
            var idle = jobs.Open(Path.Combine(alias, Path.GetFileName(dump)), "idle-alias");
            await Send(idle, "r @$t0 = 0n17\n.printf \"IDLE_STATE:%d\\n\", @$t0");
            await Text(idle, "IDLE_STATE:17", second);
            passed.Add("local_junction_resolution");
            // Only the OTHER session is read. Status/list do not renew the expiring lease.
            while (Sessions().Single(s => s.SessionId == idle.SessionId).State != "cached")
            {
                Read(second);
                await Task.Delay(100, deadline.Token);
            }
            Check(jobs.Read(idle.JobId, null).Result.State == "idle_expired", "idle_expiry_not_observed");
            var reopened = await jobs.Refresh(idle.SessionId, deadline.Token);
            Check(reopened.State == "reopened" && reopened.JobId != idle.JobId, "cached_refresh_not_reopened");
            await Send(reopened, ".printf \"REOPENED_STATE:%d\\n\", @$t0");
            await Text(reopened, "REOPENED_STATE:0", second);
            Check(jobs.Read(idle.JobId, null).Result.State == "idle_expired", "old_output_was_redirected");
            passed.Add("native_idle_reap_reopen_and_old_output_identity");

            await Send(reopened, ".echo BLOCKING\n.sleep 0n60000");
            await Text(reopened, ".sleep 0n60000", second);
            Task<object>? pending = null;
            var chunk = new string(' ', 16 * 1024);
            long written = 0;
            while (written < config.Limits.OutputBytes)
            {
                pending = jobs.Send(reopened.SessionId, chunk, deadline.Token);
                if (await Task.WhenAny(pending, Task.Delay(100, deadline.Token)) != pending) break;
                await pending;
                written += chunk.Length;
                Read(second);
            }
            Check(pending is { IsCompleted: false }, "native_input_did_not_block");
            await jobs.Close(reopened.SessionId).WaitAsync(deadline.Token);
            bool cancelled = false;
            try { await pending!; }
            catch (BoundaryException) { cancelled = true; }
            Check(cancelled, "blocked_input_not_cancelled");
            var closed = jobs.Read(reopened.JobId, null).Result;
            Check(closed.State == "cancelled" && closed.Invocations.All(i => i.StreamsDrained && i.OwnedJobEmpty), "native_close_not_reaped");
            await Send(second, ".printf \"SURVIVOR:%d\\n\", @$t0");
            await Text(second, "SURVIVOR:99");
            passed.Add("native_blocked_write_cancel_and_other_session_survival");
            await jobs.Close(second.SessionId);
            Check(hash.SequenceEqual(Hash(dump)), "source_dump_changed");
            passed.Add("source_bytes_unchanged");
            return new("completed", TestIdleSeconds, passed.ToArray());

            async Task Send(Admission session, string command)
            {
                var sending = jobs.Send(session.SessionId, command, deadline.Token);
                while (!sending.IsCompleted)
                {
                    // Keep all intended live peers alive during startup/delivery, not during
                    // the explicit idle observation above. No prompt-completion inference.
                    foreach (var live in Sessions().Where(s => s.State is "active" or "opening"))
                        ReadJob(live.JobId!);
                    await Task.WhenAny(sending, Task.Delay(100, deadline.Token));
                    deadline.Token.ThrowIfCancellationRequested();
                }
                await sending;
            }
            ResultPage Read(Admission session) => ReadJob(session.JobId);
            ResultPage ReadJob(string jobId)
            {
                if (!pages.TryGetValue(jobId, out var collected)) collected = (null, new());
                var page = jobs.Read(jobId, collected.Cursor);
                foreach (var part in page.Output.Where(p => p.Stream == "cdb-log/utf16le-bom")) collected.Text.Append(part.Text);
                pages[jobId] = (page.NextCursor, collected.Text);
                return page;
            }
            async Task Text(Admission session, string expected, Admission? keepAlive = null)
            {
                while (true)
                {
                    var page = Read(session);
                    if (keepAlive is not null) Read(keepAlive);
                    if (pages[session.JobId].Text.ToString().Contains(expected, StringComparison.Ordinal)) return;
                    Check(page.Result.State == "running" || page.NextCursor is not null, "native_expected_output_missing");
                    await Task.Delay(100, deadline.Token);
                }
            }
            IEnumerable<SessionSummary> Sessions()
            {
                string? cursor = null;
                do
                {
                    var page = jobs.ListSessions(cursor);
                    foreach (var session in page.Entries) yield return session;
                    cursor = page.NextCursor;
                } while (cursor is not null);
            }
        }
        catch (Exception ex)
        { return new("failed", TestIdleSeconds, passed.ToArray(), ex is BoundaryException b ? b.Code : ex.GetType().Name); }
    }

    private static void Check(bool condition, string failure)
    { if (!condition) throw new BoundaryException(failure); }
    private static byte[] Hash(string path)
    { using var file = File.OpenRead(path); return SHA256.HashData(file); }

    // Ordinary-user, test-owned junction; no shell, developer-mode change or symlink privilege.
    private static void CreateJunction(string alias, string target)
    {
        SafePaths.Check(alias);
        SafePaths.Check(target);
        Directory.CreateDirectory(alias);
        using var handle = CreateFileW(alias, 0x40000000, 0, IntPtr.Zero, 3, 0x02200000, IntPtr.Zero);
        Check(!handle.IsInvalid, "test_junction_open_failed");
        var substitute = Encoding.Unicode.GetBytes(@"\??\" + Path.GetFullPath(target));
        var display = Encoding.Unicode.GetBytes(Path.GetFullPath(target));
        var data = new byte[16 + substitute.Length + 2 + display.Length + 2];
        BinaryPrimitives.WriteUInt32LittleEndian(data, 0xa0000003);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(4), checked((ushort)(data.Length - 8)));
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(10), checked((ushort)substitute.Length));
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(12), checked((ushort)(substitute.Length + 2)));
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(14), checked((ushort)display.Length));
        substitute.CopyTo(data, 16);
        display.CopyTo(data, 18 + substitute.Length);
        Check(DeviceIoControl(handle, 0x900a4, data, data.Length, IntPtr.Zero, 0, out _, IntPtr.Zero), "test_junction_create_failed");
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(SafeFileHandle handle, uint code, byte[] input, int inputSize,
        IntPtr output, int outputSize, out int returned, IntPtr overlapped);
}
