using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Headless;
using TurnInlay.Controls;
using TurnInlay.Core;
using TurnInlay.Runtime;
using Xunit;

namespace TurnInlay.LiveSmoke.Tests;

public sealed class LiveSmokeTests
{
    [Fact]
    public void PromptIsRequired()
    {
        Assert.False(LiveSmokeOptions.TryParse([], out _, out var missingError));
        Assert.Contains("--prompt is required", missingError, StringComparison.Ordinal);
        Assert.False(LiveSmokeOptions.TryParse(["--prompt", "   "], out _, out var blankError));
        Assert.Contains("--prompt is required", blankError, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("profile ")]
    [InlineData(" profile")]
    public void SourceProfileCannotBeRedirectedByTrimming(string value)
    {
        Assert.False(LiveSmokeOptions.TryParse(["--prompt", "fixture", "--source-profile", value], out _, out var error));
        Assert.Contains("--source-profile", error, StringComparison.Ordinal);
    }

    [Fact]
    public void ExplicitPromptRetainsRequestedRunTargetDefaults()
    {
        Assert.True(LiveSmokeOptions.TryParse(["--prompt", "Inspect the current behavior"], out var options, out var error), error);

        Assert.Equal("build", options.Agent);
        Assert.Equal("openai", options.ProviderId);
        Assert.Equal("gpt-5.6-luna", options.ModelId);
        Assert.Equal("low", options.Variant);
        Assert.Equal("Inspect the current behavior", options.Prompt);
        Assert.Null(options.InactiveWorkspacePrompt);
        Assert.Null(options.SetupPrompt);
        Assert.False(options.CompactAfterSetup);
        Assert.False(options.VerifyTranscriptRegions);
        Assert.False(options.VerifyRepeatedCompactionRegions);
        Assert.False(options.StopOnGenericTask);
        Assert.False(options.DetachControlDuringTask);
        Assert.Equal(0, options.TaskRemountCycles);
        Assert.False(options.EnableBackgroundSubagents);
    }

    [Fact]
    public void StopOnGenericTaskFlagIsExplicitAndMayAppearWithoutAValue()
    {
        Assert.True(LiveSmokeOptions.TryParse(
            ["--stop-on-generic-task", "--prompt", "Inspect the current behavior"],
            out var options,
            out var error), error);

        Assert.True(options.StopOnGenericTask);
        Assert.False(LiveSmokeOptions.TryParse(
            ["--prompt", "Inspect", "--stop-on-generic-task", "--stop-on-generic-task"],
            out _,
            out var duplicateError));
        Assert.Contains("may be supplied only once", duplicateError, StringComparison.Ordinal);
    }

    [Fact]
    public void DetachControlDuringTaskFlagIsExplicitAndMayAppearWithoutAValue()
    {
        Assert.True(LiveSmokeOptions.TryParse(
            ["--prompt", "Inspect the current behavior", "--detach-control-during-task"],
            out var options,
            out var error), error);

        Assert.True(options.DetachControlDuringTask);
        Assert.False(LiveSmokeOptions.TryParse(
            ["--detach-control-during-task", "--prompt", "Inspect", "--detach-control-during-task"],
            out _,
            out var duplicateError));
        Assert.Contains("may be supplied only once", duplicateError, StringComparison.Ordinal);
    }

    [Fact]
    public void TaskRemountCyclesAreBoundedAndRequireDetachMode()
    {
        Assert.True(LiveSmokeOptions.TryParse(
            ["--prompt", "Inspect", "--detach-control-during-task", "--task-remount-cycles", "6"],
            out var options,
            out var error), error);
        Assert.Equal(6, options.TaskRemountCycles);

        Assert.False(LiveSmokeOptions.TryParse(
            ["--prompt", "Inspect", "--task-remount-cycles", "6"],
            out _,
            out var dependencyError));
        Assert.Contains("requires --detach-control-during-task", dependencyError, StringComparison.Ordinal);
        Assert.False(LiveSmokeOptions.TryParse(
            ["--prompt", "Inspect", "--detach-control-during-task", "--task-remount-cycles", "21"],
            out _,
            out var boundError));
        Assert.Contains("0 through 20", boundError, StringComparison.Ordinal);
    }

    [Fact]
    public void InactiveWorkspacePromptRequiresDetachMode()
    {
        Assert.True(LiveSmokeOptions.TryParse(
            ["--prompt", "Inspect target", "--detach-control-during-task", "--inactive-workspace-prompt", "Inspect alternate"],
            out var options,
            out var error), error);
        Assert.Equal("Inspect alternate", options.InactiveWorkspacePrompt);

        Assert.False(LiveSmokeOptions.TryParse(
            ["--prompt", "Inspect target", "--inactive-workspace-prompt", "Inspect alternate"],
            out _,
            out var dependencyError));
        Assert.Contains("requires --detach-control-during-task", dependencyError, StringComparison.Ordinal);
    }

    [Fact]
    public void CompactAfterSetupRequiresExplicitSetupPrompt()
    {
        Assert.True(LiveSmokeOptions.TryParse(
            ["--prompt", "Observe", "--setup-prompt", "Prepare context", "--compact-after-setup"],
            out var options,
            out var error), error);
        Assert.Equal("Prepare context", options.SetupPrompt);
        Assert.True(options.CompactAfterSetup);

        Assert.False(LiveSmokeOptions.TryParse(
            ["--prompt", "Observe", "--compact-after-setup"],
            out _,
            out var dependencyError));
        Assert.Contains("requires --setup-prompt", dependencyError, StringComparison.Ordinal);
    }

    [Fact]
    public void TranscriptRegionVerificationRequiresCompactSetupMode()
    {
        Assert.True(LiveSmokeOptions.TryParse(
            ["--prompt", "Observe", "--setup-prompt", "Prepare context", "--compact-after-setup", "--verify-transcript-regions"],
            out var options,
            out var error), error);
        Assert.True(options.VerifyTranscriptRegions);

        Assert.False(LiveSmokeOptions.TryParse(
            ["--prompt", "Observe", "--verify-transcript-regions"],
            out _,
            out var dependencyError));
        Assert.Contains("requires --compact-after-setup", dependencyError, StringComparison.Ordinal);
    }

    [Fact]
    public void RepeatedCompactionRegionVerificationRequiresSetupAndOwnsItsSequence()
    {
        Assert.True(LiveSmokeOptions.TryParse(
            ["--prompt", "Read README", "--setup-prompt", "output pong", "--verify-repeated-compaction-regions"],
            out var options,
            out var error), error);
        Assert.True(options.VerifyRepeatedCompactionRegions);

        Assert.False(LiveSmokeOptions.TryParse(
            ["--prompt", "Read README", "--verify-repeated-compaction-regions"],
            out _,
            out var setupError));
        Assert.Contains("requires --setup-prompt", setupError, StringComparison.Ordinal);

        Assert.False(LiveSmokeOptions.TryParse(
            ["--prompt", "Read README", "--setup-prompt", "output pong", "--compact-after-setup", "--verify-repeated-compaction-regions"],
            out _,
            out var ownershipError));
        Assert.Contains("cannot be combined", ownershipError, StringComparison.Ordinal);
    }

    [Fact]
    public void BackgroundSubagentFlagIsExplicitAndAppliedOnlyToTheDedicatedLaunch()
    {
        Assert.True(LiveSmokeOptions.TryParse(
            ["--prompt", "Inspect", "--enable-background-subagents"],
            out var options,
            out var error), error);
        Assert.True(options.EnableBackgroundSubagents);

        var startInfo = new ProcessStartInfo();
        Assert.False(startInfo.Environment.ContainsKey(Program.BackgroundSubagentsEnvironmentVariable));
        Program.EnableBackgroundSubagents(startInfo);
        Assert.Equal("true", startInfo.Environment[Program.BackgroundSubagentsEnvironmentVariable]);

        Assert.False(LiveSmokeOptions.TryParse(
            ["--enable-background-subagents", "--prompt", "Inspect", "--enable-background-subagents"],
            out _,
            out var duplicateError));
        Assert.Contains("may be supplied only once", duplicateError, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DedicatedLeasePublishesCredentialsProvenanceAndLiveProcessAuthority()
    {
        var credentials = TurnInlaySidecarConnectionCredentials.CreateForTesting("live-smoke", "private-password");
        var provenance = new TurnInlayRuntimeDiagnosticSidecarProvenance(
            "dev-artifact",
            "linux-x64",
            "source-commit",
            StampSourceMatched: true,
            ExecutableHashMatched: true,
            "version",
            "launch");
        var running = true;
        var provider = new LiveSmokeDedicatedSidecarLeaseProvider(
            new Uri("http://127.0.0.1:54321"),
            credentials,
            provenance,
            () => running);

        await using var lease = await provider.AcquireAsync(
            new TurnInlaySidecarLeaseRequest("/workspace", "127.0.0.1", 0, PureMode: false),
            CancellationToken.None);
        Assert.Same(credentials, lease.Credentials);
        Assert.Same(provenance, lease.Provenance);
        Assert.True(lease.IsRunning());
        Assert.DoesNotContain("private-password", credentials.Redact("private-password"), StringComparison.Ordinal);

        running = false;
        Assert.False(lease.IsRunning());
        await Assert.ThrowsAsync<InvalidOperationException>(() => provider.AcquireAsync(
            new TurnInlaySidecarLeaseRequest("/workspace", "127.0.0.1", 0, PureMode: false),
            CancellationToken.None));
    }

    [Fact]
    public async Task ReproductionAbortIsBoundedWhenCancellationNeverCompletes()
    {
        var stopwatch = Stopwatch.StartNew();
        var neverCompletes = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var aborted = await LiveSmokeReproductionStop.TryAbortAsync(
            _ => neverCompletes.Task,
            CancellationToken.None,
            TimeSpan.FromMilliseconds(20));

        Assert.False(aborted);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task ReproductionCleanupTerminatesProcessFirstAndRetainsLaterFailures()
    {
        var order = new List<string>();
        var neverCompletes = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var failures = await LiveSmokeReproductionStop.CleanupAsync(
            () =>
            {
                order.Add("sidecar");
                return Task.CompletedTask;
            },
            () =>
            {
                order.Add("reset");
                return neverCompletes.Task;
            },
            () =>
            {
                order.Add("session");
                throw new InvalidOperationException("dispose failed");
            },
            () =>
            {
                order.Add("close");
                return Task.CompletedTask;
            },
            TimeSpan.FromMilliseconds(20));

        Assert.Equal(["sidecar", "reset", "session", "close"], order);
        Assert.Equal(["control-reset", "session-dispose"], failures);
    }

    [Fact]
    public void CompactionCompletionRejectsStaleReadyAndRepeatedBaselineIdentities()
    {
        var baseline = new Program.LiveSmokeCompactionBaseline(
            new HashSet<string>(["marker-1"], StringComparer.Ordinal),
            new HashSet<string>(["region-1"], StringComparer.Ordinal));

        var observation = Program.LiveSmokeCompactionCompletion.Observe(
            baseline,
            Program.LiveSmokeCompactionObservation.Empty,
            TurnInlaySessionState.Ready,
            isBusy: false,
            new HashSet<string>(["marker-1"], StringComparer.Ordinal),
            new HashSet<string>(["region-1"], StringComparer.Ordinal),
            lastError: null);

        Assert.False(observation.ObservedMarker);
        Assert.False(observation.ObservedRegion);
        Assert.False(observation.IsComplete);

        var staleReadyWithNewMarker = Program.LiveSmokeCompactionCompletion.Observe(
            baseline,
            observation,
            TurnInlaySessionState.Ready,
            isBusy: false,
            new HashSet<string>(["marker-1", "marker-2"], StringComparer.Ordinal),
            new HashSet<string>(["region-1"], StringComparer.Ordinal),
            lastError: null);

        Assert.True(staleReadyWithNewMarker.ObservedMarker);
        Assert.False(staleReadyWithNewMarker.ObservedRunActivity);
        Assert.False(staleReadyWithNewMarker.IsComplete);
    }

    [Fact]
    public void CompactionCompletionAcceptsNewMarkerAtTerminalReadyWithoutTransientActivity()
    {
        var baseline = new Program.LiveSmokeCompactionBaseline(
            new HashSet<string>(StringComparer.Ordinal),
            new HashSet<string>(StringComparer.Ordinal));
        var markerIds = new HashSet<string>(["marker-2"], StringComparer.Ordinal);

        var running = Program.LiveSmokeCompactionCompletion.Observe(
            baseline,
            Program.LiveSmokeCompactionObservation.Empty,
            TurnInlaySessionState.Running,
            isBusy: true,
            markerIds,
            new HashSet<string>(StringComparer.Ordinal),
            lastError: null);
        var ready = Program.LiveSmokeCompactionCompletion.Observe(
            baseline,
            running,
            TurnInlaySessionState.Ready,
            isBusy: false,
            markerIds,
            new HashSet<string>(StringComparer.Ordinal),
            lastError: null);

        Assert.True(running.ObservedMarker);
        Assert.True(running.ObservedRunActivity);
        Assert.False(running.IsComplete);
        Assert.True(ready.IsComplete);
    }

    [Fact]
    public async Task CompactionWaitSubscribesBeforeStartAndRequiresActivityAfterCoalescedMarkerReadyThenUnsubscribes()
    {
        EventHandler<TurnInlaySessionChangedEventArgs>? changed = null;
        var subscriptions = 0;
        var unsubscriptions = 0;
        var sampledActivity = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var state = new Program.LiveSmokeCompactionSnapshot(
            TurnInlaySessionState.Ready,
            false,
            new HashSet<string>(["marker-1"], StringComparer.Ordinal),
            new HashSet<string>(["region-1"], StringComparer.Ordinal),
            null);

        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var wait = Program.LiveSmokeCompactionCompletion.WaitAsync(
            new Program.LiveSmokeCompactionBaseline(state.MarkerIds, state.RegionIds),
            () =>
            {
                var snapshot = state;
                if (snapshot.State == TurnInlaySessionState.Running && snapshot.IsBusy)
                {
                    sampledActivity.TrySetResult(true);
                }

                return snapshot;
            },
            _ =>
            {
                Assert.NotNull(changed);
                state = state with
                {
                    MarkerIds = new HashSet<string>(["marker-1", "marker-2"], StringComparer.Ordinal),
                };
                changed?.Invoke(this, new TurnInlaySessionChangedEventArgs(TurnInlaySessionChangeKind.Transcript));
                started.SetResult(true);
                return Task.CompletedTask;
            },
            handler =>
            {
                subscriptions++;
                changed += handler;
            },
            handler =>
            {
                unsubscriptions++;
                changed -= handler;
            },
            CancellationToken.None);

        await started.Task.WaitAsync(TimeSpan.FromSeconds(1));
        await Task.Yield();
        Assert.False(wait.IsCompleted);
        state = state with { State = TurnInlaySessionState.Running, IsBusy = true };
        changed?.Invoke(this, new TurnInlaySessionChangedEventArgs(TurnInlaySessionChangeKind.State));
        await sampledActivity.Task.WaitAsync(TimeSpan.FromSeconds(1));
        Assert.False(wait.IsCompleted);
        state = state with { State = TurnInlaySessionState.Ready, IsBusy = false };
        changed?.Invoke(this, new TurnInlaySessionChangedEventArgs(TurnInlaySessionChangeKind.State));
        await wait.WaitAsync(TimeSpan.FromSeconds(1));

        Assert.Equal(1, subscriptions);
        Assert.Equal(1, unsubscriptions);
        Assert.Null(changed);
    }

    [Fact]
    public void CompactionCompletionAcceptsNewAuthoritativeRegionAndPropagatesFault()
    {
        var baseline = new Program.LiveSmokeCompactionBaseline(
            new HashSet<string>(["marker-1"], StringComparer.Ordinal),
            new HashSet<string>(["region-1"], StringComparer.Ordinal));
        var completed = Program.LiveSmokeCompactionCompletion.Observe(
            baseline,
            Program.LiveSmokeCompactionObservation.Empty,
            TurnInlaySessionState.Ready,
            isBusy: false,
            new HashSet<string>(["marker-1"], StringComparer.Ordinal),
            new HashSet<string>(["region-1", "region-2"], StringComparer.Ordinal),
            lastError: null);

        Assert.True(completed.ObservedRegion);
        Assert.True(completed.IsComplete);
        var error = Assert.Throws<InvalidOperationException>(() => Program.LiveSmokeCompactionCompletion.Observe(
            baseline,
            completed,
            TurnInlaySessionState.Faulted,
            isBusy: false,
            baseline.MarkerIds,
            baseline.RegionIds,
            "compaction failed"));
        Assert.Equal("compaction failed", error.Message);
    }

    [Fact]
    public async Task CompactionWaitUsesChangedNotificationsForMarkerActivityThenReady()
    {
        EventHandler<TurnInlaySessionChangedEventArgs>? changed = null;
        var sampledActivity = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var state = new Program.LiveSmokeCompactionSnapshot(
            TurnInlaySessionState.Ready,
            false,
            new HashSet<string>(["marker-1"], StringComparer.Ordinal),
            new HashSet<string>(["region-1"], StringComparer.Ordinal),
            null);
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var wait = Program.LiveSmokeCompactionCompletion.WaitAsync(
            new Program.LiveSmokeCompactionBaseline(state.MarkerIds, state.RegionIds),
            () =>
            {
                var snapshot = state;
                if (snapshot.State == TurnInlaySessionState.Running && snapshot.IsBusy)
                {
                    sampledActivity.TrySetResult(true);
                }

                return snapshot;
            },
            _ =>
            {
                started.SetResult(true);
                return Task.CompletedTask;
            },
            handler => changed += handler,
            handler => changed -= handler,
            CancellationToken.None);

        await started.Task;
        Assert.False(wait.IsCompleted);
        state = state with
        {
            State = TurnInlaySessionState.Running,
            IsBusy = true,
            MarkerIds = new HashSet<string>(["marker-1", "marker-2"], StringComparer.Ordinal),
        };
        changed?.Invoke(this, new TurnInlaySessionChangedEventArgs(TurnInlaySessionChangeKind.State));
        await sampledActivity.Task.WaitAsync(TimeSpan.FromSeconds(1));
        Assert.False(wait.IsCompleted);
        state = state with { State = TurnInlaySessionState.Ready, IsBusy = false };
        changed?.Invoke(this, new TurnInlaySessionChangedEventArgs(TurnInlaySessionChangeKind.State));

        await wait.WaitAsync(TimeSpan.FromSeconds(1));
        Assert.Null(changed);
    }

    [Fact]
    public async Task CompactionWaitAcceptsNewRegionButExcludesRepeatedBaselineAndPropagatesFault()
    {
        EventHandler<TurnInlaySessionChangedEventArgs>? changed = null;
        var baseline = new Program.LiveSmokeCompactionBaseline(
            new HashSet<string>(["marker-1"], StringComparer.Ordinal),
            new HashSet<string>(["region-1"], StringComparer.Ordinal));
        var state = new Program.LiveSmokeCompactionSnapshot(
            TurnInlaySessionState.Ready,
            false,
            new HashSet<string>(["marker-1"], StringComparer.Ordinal),
            new HashSet<string>(["region-1"], StringComparer.Ordinal),
            null);
        var wait = Program.LiveSmokeCompactionCompletion.WaitAsync(
            baseline,
            () => state,
            _ => Task.CompletedTask,
            handler => changed += handler,
            handler => changed -= handler,
            CancellationToken.None);

        Assert.False(wait.IsCompleted);
        changed?.Invoke(this, new TurnInlaySessionChangedEventArgs(TurnInlaySessionChangeKind.Transcript));
        await Task.Yield();
        Assert.False(wait.IsCompleted);
        state = state with { RegionIds = new HashSet<string>(["region-1", "region-2"], StringComparer.Ordinal) };
        changed?.Invoke(this, new TurnInlaySessionChangedEventArgs(TurnInlaySessionChangeKind.Transcript));
        await wait.WaitAsync(TimeSpan.FromSeconds(1));
        Assert.Null(changed);

        EventHandler<TurnInlaySessionChangedEventArgs>? faultChanged = null;
        state = state with
        {
            State = TurnInlaySessionState.Faulted,
            RegionIds = baseline.RegionIds,
            LastError = "compaction fault",
        };
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Program.LiveSmokeCompactionCompletion.WaitAsync(
                baseline,
                () => state,
                _ => Task.CompletedTask,
                handler => faultChanged += handler,
                handler => faultChanged -= handler,
                CancellationToken.None));
        Assert.Equal("compaction fault", error.Message);
        Assert.Null(faultChanged);
    }

    [Fact]
    public void HelpDoesNotRequirePrompt()
    {
        Assert.True(LiveSmokeOptions.TryParse(["--help"], out var options, out var error), error);
        Assert.True(options.ShowHelp);
    }

    [Fact]
    public void ExactSelectionRequiresPrimaryAgentModelAndVariantWithoutFallback()
    {
        var capabilities = new TurnInlaySessionCapabilities
        {
            AvailableAgents = [new TurnInlayAgentOption("build", null, TurnInlayAgentMode.Primary, false, false)],
            CurrentAgent = "build",
            AvailableModels = [new TurnInlayModelOption("openai", "gpt-5.6-luna", "GPT 5.6 Luna", ["low", "max"], true)],
            CurrentModel = new TurnInlayModelSelection("openai", "gpt-5.6-luna", "low"),
            AvailableVariants = ["low", "max"],
            CurrentVariant = "low",
        };

        var selection = LiveSmokeValidation.RequireExactSelection(
            capabilities,
            "build",
            "openai",
            "gpt-5.6-luna",
            "low");

        Assert.Equal(new TurnInlayModelSelection("openai", "gpt-5.6-luna", "low"), selection);
        Assert.Throws<InvalidOperationException>(() => LiveSmokeValidation.RequireExactSelection(
            capabilities,
            "build",
            "openai",
            "gpt-5.6-luna",
            "medium"));
    }

    [Theory]
    [InlineData("Tool — task: Check workspace", " — Completed", false, true)]
    [InlineData("Tool — task", "— Completed", false, true)]
    [InlineData("Tool — task: Check workspace", " — Running", false, false)]
    [InlineData("Tool — task: Check workspace", " — Completed", true, false)]
    [InlineData("Scout Task — Check workspace", " — Completed", false, false)]
    [InlineData("Tool — tasker: Check workspace", " — Completed", false, false)]
    public void GenericTaskStopConditionMatchesOnlyCompletedRowsWithoutSummary(
        string body,
        string status,
        bool hasActivitySummary,
        bool expected)
    {
        Assert.Equal(
            expected,
            LiveSmokeValidation.IsCompletedGenericTaskWithoutActivitySummary(body, status, hasActivitySummary));
    }

    [Fact]
    public async Task UiHostPrunesPaneHostThenHydratesSameTargetControlInNewHost()
    {
        using var headless = HeadlessUnitTestSession.StartNew(typeof(LiveSmokeApp), AvaloniaTestIsolationLevel.PerTest);
        await headless.Dispatch(async () =>
        {
            var target = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged };
            var window = new Window { Width = 900, Height = 700 };
            var host = new LiveSmokeUiHost(window, target);
            window.Show();

            Assert.True(host.IsTargetControlMounted);
            var root = Assert.IsType<Grid>(window.Content);
            var firstTargetHost = Assert.IsType<Border>(target.Parent);
            Assert.Same(root, firstTargetHost.Parent);

            await host.ShowInactiveWorkspaceAsync(CancellationToken.None);
            Assert.False(host.IsTargetControlMounted);
            Assert.True(host.DetachedDuringTask);
            Assert.Equal(1, host.ControlSwitchCount);
            Assert.Null(target.Parent);
            Assert.Null(firstTargetHost.Parent);
            var idleHost = Assert.IsType<Border>(Assert.Single(root.Children));
            Assert.IsType<AgentSessionView>(idleHost.Child);

            await host.ShowTargetWorkspaceAsync(CancellationToken.None);
            Assert.True(host.IsTargetControlMounted);
            Assert.Equal(2, host.ControlSwitchCount);
            Assert.Null(idleHost.Parent);
            var secondTargetHost = Assert.IsType<Border>(target.Parent);
            Assert.NotSame(firstTargetHost, secondTargetHost);
            Assert.Same(root, secondTargetHost.Parent);
            Assert.Same(target, secondTargetHost.Child);

            await host.CloseAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public void DiagnosticTokensAreStableAndDoNotExposeIdentifiers()
    {
        var tokens = new LiveSmokeDiagnosticTokenMap();

        var first = tokens.Get("message", "msg-secret-value");
        var repeated = tokens.Get("message", "msg-secret-value");
        var distinct = tokens.Get("part", "msg-secret-value");

        Assert.Equal(first, repeated);
        Assert.NotEqual(first, distinct);
        Assert.DoesNotContain("secret", first, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ProfileCopyUsesRunLocalMetadataAndPreservesAuthContent()
    {
        using var temporary = new TemporaryDirectory();
        var sourceProfile = Path.Combine(temporary.Path, "source-profile");
        var sourceConfig = Path.Combine(sourceProfile, "sidecar-state", "config");
        var sourceData = Path.Combine(sourceProfile, "sidecar-state", "data");
        Directory.CreateDirectory(Path.Combine(sourceConfig, "agents"));
        Directory.CreateDirectory(sourceData);
        File.WriteAllText(Path.Combine(sourceConfig, "opencode.json"), "{\"default_agent\":\"build\"}");
        File.WriteAllText(Path.Combine(sourceConfig, "agents", "build.md"), "# Build");
        var auth = Path.Combine(sourceData, "auth.json");
        File.WriteAllText(auth, "{\"provider\":{\"type\":\"oauth\"}}");

        var runRoot = Path.Combine(temporary.Path, "run");
        Directory.CreateDirectory(runRoot);
        var prepared = LiveSmokeProfile.Prepare(sourceProfile, runRoot);

        Assert.Equal(2, prepared.ConfigFileCount);
        Assert.True(File.Exists(Path.Combine(prepared.EnvironmentRoot, "environment-metadata.json")));
        Assert.Equal(
            File.ReadAllBytes(auth),
            File.ReadAllBytes(Path.Combine(prepared.EnvironmentRoot, "sidecar-state", "data", "auth.json")));
        Assert.True(Directory.Exists(prepared.RuntimeStorageRoot));
        Assert.True(LiveSmokeOptions.TryParse(["--prompt", "fixture"], out var options, out var error), error);
        var configuration = Program.CreateRuntimeConfiguration(options, prepared, "fixture");
        var leases = new CaptureLeaseRequest();
        await using var session = new TurnInlayRuntimeSession(configuration, null, prepared.RuntimeStorageRoot, sidecarLeaseProvider: leases);
        await Assert.ThrowsAsync<OperationCanceledException>(() => session.InitializeAsync());
        Assert.Equal(Path.Combine(prepared.EnvironmentRoot, "sidecar-state"), leases.Request?.SidecarEnvironmentRoot);
    }

    private sealed class CaptureLeaseRequest : ITurnInlaySidecarLeaseProvider
    {
        public TurnInlaySidecarLeaseRequest? Request;

        public Task<TurnInlaySidecarLease> AcquireAsync(TurnInlaySidecarLeaseRequest request, CancellationToken cancellationToken)
        {
            Request = request;
            throw new OperationCanceledException();
        }
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        internal TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "turninlay-live-smoke-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        internal string Path { get; }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch
            {
            }
        }
    }
}
