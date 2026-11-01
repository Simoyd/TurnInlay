using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using OpenCodeAvalonia.DumpMcp;
using Xunit;

namespace OpenCodeAvalonia.DumpMcp.Tests;

internal sealed class FixtureExecution : IAnalyzerExecution
{
    internal sealed class Invocation(TextWriter writer, Action limit)
    {
        public TextWriter Writer { get; } = writer;
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public volatile bool Alive = true;
        public string? Failure;
        public Action Limit { get; } = limit;
    }
    public AnalyzerIdentity Identity => new("installed_not_verified", "fixture", null, null);
    public ConcurrentDictionary<string, Invocation> Runs { get; } = new();
    public Func<TextWriter> Writer { get; init; } = () => new StringWriter();
    public TaskCompletionSource? InputBarrier { get; init; }
    public Task InitializeAsync(CancellationToken cancellation) => Task.CompletedTask;
    public async Task RunAsync(DumpLease dump, StoredResult result, Action<AnalyzerInput> inputConnected,
        CancellationToken cancellation, Action outputLimitReached)
    {
        var run = new Invocation(Writer(), outputLimitReached);
        Runs[result.Receipt.JobId] = run;
        File.WriteAllText(result.LogPath, "fixture café漢字😀\n", Encoding.Unicode);
        try
        {
            if (InputBarrier is not null) await InputBarrier.Task.WaitAsync(cancellation);
            inputConnected(new(run.Writer, () => run.Alive));
            await run.Release.Task.WaitAsync(cancellation);
            if (run.Failure is not null) throw new BoundaryException(run.Failure);
        }
        finally
        {
            run.Alive = false;
            if (!result.FinalizeLog()) outputLimitReached();
            lock (result.Sync) result.Receipt.Invocations.Add(new("fixture", 0, 0, true, true));
        }
    }
}

public sealed class SessionTests
{
    internal static async Task Until(Func<bool> condition)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!condition()) await Task.Delay(5, deadline.Token);
    }

    [Fact]
    public async Task Two_sessions_on_one_path_are_independent_and_closing_one_keeps_the_other_usable()
    {
        using var workspace = new TestWorkspace();
        var path = workspace.Dump("direct café 漢字 😀.dmp");
        var original = File.ReadAllBytes(path);
        var execution = new FixtureExecution();
        using var jobs = new JobService(workspace.Configuration, execution);
        var first = jobs.Open(path, "same name");
        var second = jobs.Open(path, "same name");
        Assert.NotEqual(first.SessionId, second.SessionId);
        Assert.NotEqual(first.JobId, second.JobId);
        await jobs.Send(first.SessionId, "first\nline two", default);
        await jobs.Send(second.SessionId, "second", default);
        Assert.Equal("first\nline two" + Environment.NewLine, execution.Runs[first.JobId].Writer.ToString());
        Assert.Equal("second" + Environment.NewLine, execution.Runs[second.JobId].Writer.ToString());
        Assert.Equal(2, jobs.Status().ActiveSessions);
        await jobs.Close(first.SessionId);
        Assert.Equal("cancelled", jobs.Read(first.JobId, null).Result.State);
        await jobs.Send(second.SessionId, "still here", default);
        Assert.Contains("still here", execution.Runs[second.JobId].Writer.ToString());
        Assert.Single(jobs.ListSessions(null).Entries);
        Assert.Equal("preserved", (await jobs.Refresh(second.SessionId)).State);
        Assert.Equal(original, File.ReadAllBytes(path));
    }

    [Fact]
    public async Task Live_activity_outlives_old_absolute_deadline_and_idle_refresh_fences_old_output()
    {
        using var workspace = new TestWorkspace();
        var clock = new ManualClock();
        var execution = new FixtureExecution();
        using var jobs = new JobService(workspace.Configuration, execution, clock);
        var opened = jobs.Open(workspace.Dump());
        await jobs.Send(opened.SessionId, "old state", default);
        clock.Advance(TimeSpan.FromSeconds(601));
        Assert.Equal("active", Assert.Single(jobs.ListSessions(null).Entries).State);
        var firstPage = jobs.Read(opened.JobId, null); // Renewal, not status polling.
        clock.Advance(TimeSpan.FromSeconds(899));
        Assert.Equal("preserved", (await jobs.Refresh(opened.SessionId)).State);
        clock.Advance(TimeSpan.FromSeconds(899));
        Assert.Equal("active", Assert.Single(jobs.ListSessions(null).Entries).State);
        clock.Advance(TimeSpan.FromSeconds(1));
        await Until(() => Assert.Single(jobs.ListSessions(null).Entries).State == "cached");
        Assert.Equal("idle_expired", jobs.Read(opened.JobId, firstPage.NextCursor).Result.State);
        await Assert.ThrowsAsync<BoundaryException>(() => jobs.Send(opened.SessionId, "not replayed", default));

        var refreshed = await jobs.Refresh(opened.SessionId);
        Assert.Equal("reopened", refreshed.State);
        Assert.Equal(opened.SessionId, refreshed.SessionId);
        Assert.NotEqual(opened.JobId, refreshed.JobId);
        await jobs.Send(refreshed.SessionId, "new state", default);
        Assert.Equal("new state" + Environment.NewLine, execution.Runs[refreshed.JobId].Writer.ToString());
        Assert.Equal("old state" + Environment.NewLine, execution.Runs[opened.JobId].Writer.ToString());
        clock.Advance(TimeSpan.FromSeconds(899));
        jobs.Read(opened.JobId, null); // History must not keep the replacement alive.
        clock.Advance(TimeSpan.FromSeconds(1));
        await Until(() => Assert.Single(jobs.ListSessions(null).Entries).State == "cached");
        Assert.Equal("idle_expired", jobs.Read(refreshed.JobId, null).Result.State);
        Assert.Throws<BoundaryException>(() => jobs.Read(refreshed.JobId, firstPage.NextCursor));
    }

    [Fact]
    public async Task Send_and_current_read_renew_but_status_and_list_do_not()
    {
        using var workspace = new TestWorkspace(new() { IdleSeconds = 2 });
        var clock = new ManualClock();
        using var jobs = new JobService(workspace.Configuration, new FixtureExecution(), clock);
        var session = jobs.Open(workspace.Dump());
        await jobs.Send(session.SessionId, "ready", default);
        clock.Advance(TimeSpan.FromSeconds(1));
        await jobs.Send(session.SessionId, "renew", default);
        clock.Advance(TimeSpan.FromSeconds(1));
        jobs.Read(session.JobId, null);
        clock.Advance(TimeSpan.FromSeconds(1));
        jobs.Status(); jobs.ListSessions(null);
        Assert.Equal("active", Assert.Single(jobs.ListSessions(null).Entries).State);
        clock.Advance(TimeSpan.FromSeconds(1));
        await Until(() => Assert.Single(jobs.ListSessions(null).Entries).State == "cached");
    }

    [Theory]
    [InlineData("changed")] [InlineData("missing")]
    public async Task Cached_refresh_rejects_changed_or_missing_sources_without_consuming_capacity(string mode)
    {
        using var workspace = new TestWorkspace();
        var path = workspace.Dump();
        var execution = new FixtureExecution();
        using var jobs = new JobService(workspace.Configuration, execution);
        var session = jobs.Open(path);
        await jobs.Send(session.SessionId, "ready", default);
        execution.Runs[session.JobId].Release.SetResult();
        await Until(() => Assert.Single(jobs.ListSessions(null).Entries).State == "cached");
        if (mode == "changed") File.AppendAllText(path, "changed");
        else File.Delete(path);
        var error = await Assert.ThrowsAsync<BoundaryException>(() => jobs.Refresh(session.SessionId));
        Assert.Equal(mode == "changed" ? "dump_changed" : "dump_missing_changed_or_in_use", error.Code);
        Assert.Single(jobs.Status().Results);
        Assert.Equal("cached", Assert.Single(jobs.ListSessions(null).Entries).State);
    }

    [Fact]
    public async Task Concurrent_refreshes_share_one_new_run_and_forgetting_old_output_preserves_cache()
    {
        using var workspace = new TestWorkspace();
        var execution = new FixtureExecution();
        using var jobs = new JobService(workspace.Configuration, execution);
        var session = jobs.Open(workspace.Dump());
        await jobs.Send(session.SessionId, "ready", default);
        execution.Runs[session.JobId].Alive = false;
        var duringDrain = jobs.Refresh(session.SessionId);
        Assert.False(duringDrain.IsCompleted); // Actual exit is not preserved just because receipt is running.
        execution.Runs[session.JobId].Release.SetResult();
        var reopened = await duringDrain;
        Assert.Equal("reopened", reopened.State);
        await jobs.Send(session.SessionId, "ready again", default);
        execution.Runs[reopened.JobId].Release.SetResult();
        await Until(() => Assert.Single(jobs.ListSessions(null).Entries).State == "cached");
        jobs.Forget(reopened.JobId);
        var calls = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => jobs.Refresh(session.SessionId))));
        Assert.Single(calls.Select(c => c.JobId).Distinct());
        await jobs.Send(session.SessionId, "third", default);
        Assert.Equal(3, execution.Runs.Count);
        Assert.Equal(2, jobs.Status().Results.Length); // Original and current only.
    }

    private sealed class BlockedWriter : TextWriter
    {
        public override Encoding Encoding => Encoding.UTF8;
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async Task WriteLineAsync(ReadOnlyMemory<char> buffer, CancellationToken cancellationToken = default)
        {
            Entered.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }
    }

    [Fact]
    public async Task Close_interrupts_blocked_and_queued_writes_without_waiting_on_the_input_gate()
    {
        using var workspace = new TestWorkspace();
        var blocked = new BlockedWriter();
        var number = 0;
        var execution = new FixtureExecution { Writer = () => Interlocked.Increment(ref number) == 1 ? blocked : new StringWriter() };
        using var jobs = new JobService(workspace.Configuration, execution);
        var first = jobs.Open(workspace.Dump());
        var sending = jobs.Send(first.SessionId, "blocked", default);
        await blocked.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var queued = jobs.Send(first.SessionId, "queued", default);
        var second = jobs.Open(workspace.Dump("second.dmp"));
        await jobs.Send(second.SessionId, "unrelated", default);
        await jobs.Close(first.SessionId).WaitAsync(TimeSpan.FromSeconds(5));
        await Assert.ThrowsAsync<BoundaryException>(() => sending);
        await Assert.ThrowsAsync<BoundaryException>(() => queued);
        await jobs.Send(second.SessionId, "still usable", default);
        Assert.Equal("preserved", (await jobs.Refresh(second.SessionId)).State);
    }

    [Fact]
    public async Task Request_cancellation_after_writing_stops_partial_input_but_queued_cancellation_does_not()
    {
        using var workspace = new TestWorkspace();
        var writer = new BlockedWriter();
        var execution = new FixtureExecution { Writer = () => writer };
        using var jobs = new JobService(workspace.Configuration, execution);
        var opened = jobs.Open(workspace.Dump());
        using var delivery = new CancellationTokenSource();
        var writing = jobs.Send(opened.SessionId, "partial", delivery.Token);
        await writer.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        using var queue = new CancellationTokenSource();
        var queued = jobs.Send(opened.SessionId, "not written", queue.Token);
        queue.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queued);
        Assert.Equal("active", Assert.Single(jobs.ListSessions(null).Entries).State);
        delivery.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => writing);
        await Until(() => Assert.Single(jobs.ListSessions(null).Entries).State == "cached");
        Assert.Equal("input_failed", jobs.Read(opened.JobId, null).Result.State);
        await Assert.ThrowsAsync<BoundaryException>(() => jobs.Send(opened.SessionId, "must not append", default));
    }

    [Fact]
    public async Task Close_during_startup_releases_pending_send_and_refresh_without_reopening()
    {
        using var workspace = new TestWorkspace();
        var execution = new FixtureExecution { InputBarrier = new(TaskCreationOptions.RunContinuationsAsynchronously) };
        using var jobs = new JobService(workspace.Configuration, execution);
        var opened = jobs.Open(workspace.Dump());
        var sending = jobs.Send(opened.SessionId, "pending", default);
        var refreshing = jobs.Refresh(opened.SessionId);
        await jobs.Close(opened.SessionId).WaitAsync(TimeSpan.FromSeconds(5));
        await Assert.ThrowsAsync<BoundaryException>(() => sending);
        await Assert.ThrowsAsync<BoundaryException>(() => refreshing);
        Assert.Empty(jobs.ListSessions(null).Entries);
        Assert.Single(jobs.Status().Results);
    }

    [Fact]
    public async Task Concurrent_admission_reserves_full_output_allowances_and_refresh_failure_keeps_cache()
    {
        using var workspace = new TestWorkspace(new() { OutputBytes = 1024, RetainedBytes = 2048, RetainedResults = 16 });
        var path = workspace.Dump();
        var execution = new FixtureExecution();
        using var jobs = new JobService(workspace.Configuration, execution);
        var attempts = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
        {
            try { return jobs.Open(path); } catch (BoundaryException ex) { Assert.Equal("result_capacity_forget_completed_result", ex.Code); return null; }
        })));
        var admitted = attempts.OfType<Admission>().ToArray();
        Assert.Equal(2, admitted.Length);
        foreach (var session in admitted) await jobs.Send(session.SessionId, "ready", default);
        execution.Runs[admitted[0].JobId].Release.SetResult();
        await Until(() => jobs.ListSessions(null).Entries.Single(s => s.SessionId == admitted[0].SessionId).State == "cached");
        var failure = await Assert.ThrowsAsync<BoundaryException>(() => jobs.Refresh(admitted[0].SessionId));
        Assert.Equal("result_capacity_forget_completed_result", failure.Code);
        Assert.Equal(2, jobs.ListSessions(null).Entries.Length);
        jobs.Forget(admitted[0].JobId);
        Assert.Equal("reopened", (await jobs.Refresh(admitted[0].SessionId)).State);
    }

    [Fact]
    public async Task Session_capacity_and_cursor_pages_do_not_replace_duplicate_labels()
    {
        using var workspace = new TestWorkspace(new() { MaxSessions = 3, DiscoveryEntries = 1 });
        using var jobs = new JobService(workspace.Configuration, new FixtureExecution());
        var path = workspace.Dump();
        var opened = Enumerable.Range(0, 3).Select(_ => jobs.Open(path, "same")).ToArray();
        Assert.Equal("session_capacity_close_session", Assert.Throws<BoundaryException>(() => jobs.Open(path)).Code);
        var ids = new List<string>();
        string? cursor = null;
        do
        {
            var page = jobs.ListSessions(cursor);
            ids.Add(Assert.Single(page.Entries).SessionId);
            cursor = page.NextCursor;
        } while (cursor is not null);
        Assert.Equal(3, ids.Distinct().Count());
        await jobs.Close(opened[0].SessionId);
        Assert.NotNull(jobs.Open(path));
    }

    [Fact]
    public async Task Cleanup_failure_blocks_new_admission_but_does_not_cancel_another_session()
    {
        using var workspace = new TestWorkspace();
        var execution = new FixtureExecution();
        using var jobs = new JobService(workspace.Configuration, execution);
        var path = workspace.Dump();
        var first = jobs.Open(path);
        var second = jobs.Open(path);
        await jobs.Send(first.SessionId, "first", default);
        await jobs.Send(second.SessionId, "second", default);
        execution.Runs[first.JobId].Failure = "cleanup_failed";
        execution.Runs[first.JobId].Release.SetResult();
        await Until(() => jobs.Status().Admission == "cleanup_failed");
        Assert.Equal(0, jobs.Status().CachedSessions); // Uncertain cleanup is never advertised as cached.
        Assert.Equal(1, jobs.Status().ActiveSessions);
        Assert.Equal("cleanup_failed_admission_closed", Assert.Throws<BoundaryException>(() => jobs.Open(path)).Code);
        await jobs.Send(second.SessionId, "not cancelled", default);
        await Assert.ThrowsAsync<BoundaryException>(() => jobs.Close(first.SessionId));
        await jobs.Close(second.SessionId);
    }

    [Fact]
    public async Task Invalid_paths_do_not_leak_session_slots_and_shutdown_signals_all_runs()
    {
        using var workspace = new TestWorkspace(new() { MaxSessions = 2 });
        var execution = new FixtureExecution();
        using var jobs = new JobService(workspace.Configuration, execution);
        Assert.Throws<BoundaryException>(() => jobs.Open(Path.Combine(workspace.Root, "missing.dmp")));
        Assert.Empty(jobs.ListSessions(null).Entries);
        Assert.Empty(jobs.Status().Results);
        var path = workspace.Dump();
        var first = jobs.Open(path); var second = jobs.Open(path);
        await jobs.Send(first.SessionId, "first", default);
        await jobs.Send(second.SessionId, "second", default);
        await jobs.StopAsync(new CancellationToken(true)).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.All(execution.Runs.Values, run => Assert.False(run.Alive));
        Assert.All(jobs.Status().Results, r => Assert.Equal("cancelled", r.State));
        Assert.Equal("server_stopping", Assert.Throws<BoundaryException>(() => jobs.Open(path)).Code);
    }

    [Fact]
    public async Task One_output_limit_cancels_only_its_run_and_explicit_refresh_starts_empty_state()
    {
        using var workspace = new TestWorkspace();
        var execution = new FixtureExecution();
        using var jobs = new JobService(workspace.Configuration, execution);
        var path = workspace.Dump();
        var limited = jobs.Open(path);
        var other = jobs.Open(path);
        await jobs.Send(limited.SessionId, "not replayed", default);
        await jobs.Send(other.SessionId, "other", default);
        execution.Runs[limited.JobId].Limit();
        await Until(() => jobs.ListSessions(null).Entries.Single(s => s.SessionId == limited.SessionId).State == "cached");
        Assert.Equal("output_limited", jobs.Read(limited.JobId, null).Result.State);
        Assert.False(jobs.Read(limited.JobId, null).Result.OutputComplete);
        await jobs.Send(other.SessionId, "unaffected", default);
        var reopened = await jobs.Refresh(limited.SessionId);
        await jobs.Send(reopened.SessionId, "new", default);
        Assert.Equal("new" + Environment.NewLine, execution.Runs[reopened.JobId].Writer.ToString());
    }

    [Fact]
    public async Task Closing_cached_sessions_forgets_only_the_reference_and_restart_has_no_sessions()
    {
        using var workspace = new TestWorkspace();
        string job;
        var path = workspace.Dump();
        var execution = new FixtureExecution();
        using (var jobs = new JobService(workspace.Configuration, execution, new ManualClock()))
        {
            var opened = jobs.Open(path);
            job = opened.JobId;
            await jobs.Send(opened.SessionId, "ready", default);
            execution.Runs[job].Release.SetResult();
            await Until(() => Assert.Single(jobs.ListSessions(null).Entries).State == "cached");
            await jobs.Close(opened.SessionId);
            await Assert.ThrowsAsync<BoundaryException>(() => jobs.Refresh(opened.SessionId));
            Assert.NotEmpty(jobs.Read(job, null).Output);
            Assert.True(File.Exists(path));
        }
        using var restarted = new JobService(workspace.Configuration, new FixtureExecution());
        Assert.Empty(restarted.ListSessions(null).Entries);
        Assert.Equal(job, Assert.Single(restarted.Status().Results).JobId);
        Assert.Equal("completed_invocation", restarted.Read(job, null).Result.State);
    }

    [Fact]
    public async Task Read_and_forget_race_returns_a_page_or_unknown_result_not_disposed_streams()
    {
        using var workspace = new TestWorkspace();
        using var jobs = new JobService(workspace.Configuration, new FixtureExecution());
        var opened = jobs.Open(workspace.Dump());
        await jobs.Send(opened.SessionId, "ready", default);
        await jobs.Close(opened.SessionId);
        await Task.WhenAll(Task.Run(() => jobs.Forget(opened.JobId)), Task.Run(() =>
        {
            try { jobs.Read(opened.JobId, null); }
            catch (BoundaryException ex) { Assert.Equal("unknown_result", ex.Code); }
        }));
    }

    [Fact]
    public async Task Failed_timer_admission_rolls_back_the_session_and_output_reservation()
    {
        using var workspace = new TestWorkspace(new() { MaxSessions = 1, RetainedBytes = 64L * 1024 * 1024 });
        var clock = new FailingClock();
        using var jobs = new JobService(workspace.Configuration, new FixtureExecution(), clock);
        var path = workspace.Dump();
        Assert.Throws<InvalidOperationException>(() => jobs.Open(path));
        Assert.Empty(jobs.ListSessions(null).Entries);
        Assert.Equal("failed_process_or_start", Assert.Single(jobs.Status().Results).State);
        var opened = jobs.Open(path);
        await jobs.Send(opened.SessionId, "ready", default);
    }

    private sealed class FailingClock : TimeProvider
    {
        private bool fail = true;
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            if (fail) { fail = false; throw new InvalidOperationException("fixture timer failure"); }
            return System.CreateTimer(callback, state, dueTime, period);
        }
    }

    [Fact]
    public async Task Tool_replies_expose_session_and_run_ids_and_route_each_to_the_correct_owner()
    {
        using var workspace = new TestWorkspace();
        using var jobs = new JobService(workspace.Configuration, new FixtureExecution());
        var tools = new DumpTools(jobs);
        var reply = tools.OpenDump(workspace.Dump(), "MCP fixture");
        var opened = JsonSerializer.Deserialize<Admission>(Assert.IsType<TextContentBlock>(Assert.Single(reply.Content)).Text, JsonDefaults.Options)!;
        Assert.NotEqual(opened.SessionId, opened.JobId);
        Assert.NotEqual(true, (await tools.SendCommand(opened.SessionId, "native command text", default)).IsError);
        Assert.Equal(true, (await tools.SendCommand(opened.JobId, "wrong ID", default)).IsError);
        Assert.NotEqual(true, tools.ReadOutput(opened.JobId).IsError);
        Assert.Equal(true, tools.ReadOutput(opened.SessionId).IsError);
        var refreshed = await tools.RefreshSession(opened.SessionId, default);
        var admission = JsonSerializer.Deserialize<Admission>(Assert.IsType<TextContentBlock>(Assert.Single(refreshed.Content)).Text, JsonDefaults.Options)!;
        Assert.Equal("preserved", admission.State);
        Assert.Equal(opened.JobId, admission.JobId);
        Assert.NotEqual(true, (await tools.CloseDump(opened.SessionId)).IsError);
        Assert.NotEqual(true, tools.Forget(opened.JobId).IsError);
    }
}

internal sealed class ManualClock : TimeProvider
{
    private readonly object gate = new();
    private long ticks;
    private readonly List<ManualTimer> timers = [];
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    public override long GetTimestamp() { lock (gate) return ticks; }
    public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddTicks(GetTimestamp());
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        lock (gate)
        {
            var timer = new ManualTimer(this, callback, state);
            timers.Add(timer);
            timer.Change(dueTime, period);
            return timer;
        }
    }
    public void Advance(TimeSpan elapsed)
    {
        ManualTimer[] due;
        lock (gate)
        {
            ticks += elapsed.Ticks;
            due = timers.Where(t => t.Due <= ticks).ToArray();
            foreach (var timer in due) timer.Due = long.MaxValue;
        }
        foreach (var timer in due) timer.Fire();
    }
    private sealed class ManualTimer(ManualClock clock, TimerCallback callback, object? state) : ITimer
    {
        public long Due = long.MaxValue;
        private bool disposed;
        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            lock (clock.gate)
            {
                Assert.Equal(Timeout.InfiniteTimeSpan, period);
                if (disposed) return false;
                Due = dueTime == Timeout.InfiniteTimeSpan ? long.MaxValue : clock.ticks + dueTime.Ticks;
                return true;
            }
        }
        public void Fire() { if (!disposed) callback(state); }
        public void Dispose() { lock (clock.gate) { disposed = true; clock.timers.Remove(this); } }
        public ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
    }
}
