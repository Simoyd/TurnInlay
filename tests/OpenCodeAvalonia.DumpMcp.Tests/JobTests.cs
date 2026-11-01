using System.Text.Json;
using OpenCodeAvalonia.DumpMcp;
using Xunit;

namespace OpenCodeAvalonia.DumpMcp.Tests;

public sealed class JobTests
{
    // The execution boundary owns nondeterministic child lifetime; the job owner must not know
    // Windows APIs. This fixture exercises that boundary without disabling production guards.
    private sealed class Execution : IAnalyzerExecution
    {
        public AnalyzerIdentity Identity => new("installed_not_verified", "fixture", null, null);
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool Limited { get; init; }
        public StringWriter Input { get; } = new();
        public string? Failure { get; init; }
        public Task InitializeAsync(CancellationToken cancellation) => Task.CompletedTask;
        public async Task RunAsync(DumpLease dump, StoredResult result, Action<TextWriter> inputConnected, CancellationToken cancellation, Action outputLimitReached)
        {
            inputConnected(Input);
            result.Append("stdout", "start"u8);
            Started.SetResult();
            if (Limited && !result.Append("stderr", new byte[20])) outputLimitReached();
            await Release.Task.WaitAsync(cancellation);
            if (Failure is not null) throw new BoundaryException(Failure);
            File.WriteAllBytes(result.LogPath, [0xff, 0xfe]);
            result.FinalizeLog();
            result.Receipt.Invocations.Add(new("fixture", 0, 0, true, true));
        }
    }

    [Fact]
    public async Task Single_admission_cancel_and_shutdown_own_job_independent_of_request()
    {
        using var workspace = new TestWorkspace();
        InboxTests.Bundle(workspace);
        var execution = new Execution();
        using var jobs = new JobService(workspace.Configuration, execution);
        await jobs.StartAsync(default);
        var dump = Assert.Single(jobs.ListDumps(null).Entries).DumpId;
        var job = jobs.Open(dump);
        await execution.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("busy", Assert.Throws<BoundaryException>(() => jobs.Open(dump)).Code);
        await jobs.Send(job.JobId, "r @$t0 = 42", default);
        await jobs.Send(job.JobId, ".echo café 漢字 😀\n? @$t0", default);
        Assert.Equal("r @$t0 = 42" + Environment.NewLine + ".echo café 漢字 😀\n? @$t0" + Environment.NewLine, execution.Input.ToString());
        Assert.Equal("result_active", Assert.Throws<BoundaryException>(() => jobs.Forget(job.JobId)).Code);
        Assert.Equal("running", jobs.Read(job.JobId, null).Result.State);
        Assert.Equal("cancelled", (await jobs.Cancel(job.JobId)).Result.State);
        Assert.Equal("idle", jobs.Status().Admission);
        jobs.Forget(job.JobId);
        Assert.Empty(jobs.Status().Results);
        await jobs.StopAsync(new CancellationToken(true));
        Assert.Equal("server_stopping", Assert.Throws<BoundaryException>(() => jobs.Open(dump)).Code);
    }

    [Theory]
    [InlineData("timeout", "timed_out")]
    [InlineData("limit", "output_limited")]
    [InlineData("shutdown", "cancelled")]
    [InlineData("cleanup", "cleanup_failed")]
    [InlineData("normal", "completed_invocation")]
    public async Task Terminal_state_retains_evidence_and_cleanup_failure_closes_admission(string mode, string state)
    {
        using var workspace = new TestWorkspace(new() { DeadlineSeconds = 1, OutputBytes = 10, RetainedBytes = 80 });
        InboxTests.Bundle(workspace);
        var execution = new Execution { Limited = mode == "limit", Failure = mode == "cleanup" ? "cleanup_failed" : null };
        using var jobs = new JobService(workspace.Configuration, execution);
        var dump = Assert.Single(jobs.ListDumps(null).Entries).DumpId;
        var job = jobs.Open(dump);
        await execution.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        if (mode == "shutdown") await jobs.StopAsync(new CancellationToken(true));
        if (mode is "normal" or "cleanup") execution.Release.SetResult();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (jobs.Read(job.JobId, null).Result.State == "running") await Task.Delay(10, deadline.Token);
        var page = jobs.Read(job.JobId, null);
        Assert.Equal(state, page.Result.State);
        Assert.Equal("not_assessed", page.SemanticStatus);
        Assert.Equal(mode == "normal", page.Result.OutputComplete);
        if (mode == "limit") Assert.Equal(10, page.Result.CapturedBytes);
        if (mode == "cleanup") Assert.Equal("cleanup_failed_admission_closed", Assert.Throws<BoundaryException>(() => jobs.Open(dump)).Code);
        await jobs.StopAsync(default);
    }
}
