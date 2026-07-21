using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Headless;
using OpenCodeAvalonia.Controls;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;
using Xunit;

namespace OpenCodeAvalonia.LiveSmoke.Tests;

public sealed class LiveSmokeTests
{
    [Fact]
    public void RepeatedCompactionEvidenceRequiresAllCausalLayersAndProjectionRegression()
    {
        var root = Directory.CreateTempSubdirectory("oca-live-smoke-incidents-");
        try
        {
            const string layers = """
                {"layer":"compact.action","action":"armed"}
                {"layer":"sidecar.summarize.route","action":"returned"}
                {"layer":"hub.subscriber","action":"watermark-applied"}
                {"layer":"runtime.state","action":"applied"}
                {"layer":"runtime.window","action":"attempt-accepted"}
                {"layer":"control.sync","action":"applied"}
                {"layer":"control.projection","action":"applied"}
                """;
            const string manifest = """
                {"persistenceFailed":false,"persistedThroughSequence":7,"coverage":{"A":true,"B":true,"C":true,"D":true,"E":true,"F":true,"G":true}}
                """;
            File.WriteAllText(Path.Combine(root.FullName, "ocac-000000000000000000000001.host.jsonl"), layers);
            File.WriteAllText(Path.Combine(root.FullName, "ocac-000000000000000000000001.manifest.json"), manifest);
            File.WriteAllText(
                Path.Combine(root.FullName, "ocac-000000000000000000000002.host.jsonl"),
                layers + "\n{\"layer\":\"control.projection\",\"action\":\"row-removed\"}\n{\"layer\":\"control.projection\",\"action\":\"row-restored\"}");
            File.WriteAllText(Path.Combine(root.FullName, "ocac-000000000000000000000002.manifest.json"), manifest);

            Assert.True(Program.HasCompactionIncidentEvidence(root.FullName, 2, true, out var reason), reason);
            File.WriteAllText(
                Path.Combine(root.FullName, "ocac-000000000000000000000002.host.jsonl"),
                layers);
            Assert.False(Program.HasCompactionIncidentEvidence(root.FullName, 2, true, out reason));
            Assert.Equal("projection-regression-not-observed", reason);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void PromptIsRequired()
    {
        Assert.False(LiveSmokeOptions.TryParse([], out _, out var missingError));
        Assert.Contains("--prompt is required", missingError, StringComparison.Ordinal);
        Assert.False(LiveSmokeOptions.TryParse(["--prompt", "   "], out _, out var blankError));
        Assert.Contains("--prompt is required", blankError, StringComparison.Ordinal);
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
        Assert.False(options.VerifyRepeatedCompactionArchives);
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
    public void RepeatedCompactionArchiveVerificationRequiresSetupAndOwnsItsSequence()
    {
        Assert.True(LiveSmokeOptions.TryParse(
            ["--prompt", "Read README", "--setup-prompt", "output pong", "--verify-repeated-compaction-archives"],
            out var options,
            out var error), error);
        Assert.True(options.VerifyRepeatedCompactionArchives);

        Assert.False(LiveSmokeOptions.TryParse(
            ["--prompt", "Read README", "--verify-repeated-compaction-archives"],
            out _,
            out var setupError));
        Assert.Contains("requires --setup-prompt", setupError, StringComparison.Ordinal);

        Assert.False(LiveSmokeOptions.TryParse(
            ["--prompt", "Read README", "--setup-prompt", "output pong", "--compact-after-setup", "--verify-repeated-compaction-archives"],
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
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("live-smoke", "private-password");
        var provenance = new OpenCodeRuntimeDiagnosticSidecarProvenance(
            "dev-artifact",
            "linux-x64",
            "source-commit",
            StampSourceMatched: true,
            ExecutableHashMatched: true,
            OpenCodeRuntimeStreamDiagnostics.SchemaMarker,
            DiagnosticEnabled: true,
            "version",
            "launch");
        var running = true;
        var provider = new LiveSmokeDedicatedSidecarLeaseProvider(
            new Uri("http://127.0.0.1:54321"),
            credentials,
            provenance,
            () => running);

        await using var lease = await provider.AcquireAsync(
            new OpenCodeSidecarLeaseRequest("/workspace", "127.0.0.1", 0, PureMode: false),
            CancellationToken.None);
        Assert.Same(credentials, lease.Credentials);
        Assert.Same(provenance, lease.Provenance);
        Assert.True(lease.IsRunning());
        Assert.DoesNotContain("private-password", credentials.Redact("private-password"), StringComparison.Ordinal);

        running = false;
        Assert.False(lease.IsRunning());
        await Assert.ThrowsAsync<InvalidOperationException>(() => provider.AcquireAsync(
            new OpenCodeSidecarLeaseRequest("/workspace", "127.0.0.1", 0, PureMode: false),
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
    public void HelpDoesNotRequirePrompt()
    {
        Assert.True(LiveSmokeOptions.TryParse(["--help"], out var options, out var error), error);
        Assert.True(options.ShowHelp);
    }

    [Fact]
    public void ExactSelectionRequiresPrimaryAgentModelAndVariantWithoutFallback()
    {
        var capabilities = new OpenCodeSessionCapabilities
        {
            AvailableAgents = [new OpenCodeAgentOption("build", null, OpenCodeAgentMode.Primary, false, false)],
            CurrentAgent = "build",
            AvailableModels = [new OpenCodeModelOption("openai", "gpt-5.6-luna", "GPT 5.6 Luna", ["low", "max"], true)],
            CurrentModel = new OpenCodeModelSelection("openai", "gpt-5.6-luna", "low"),
            AvailableVariants = ["low", "max"],
            CurrentVariant = "low",
        };

        var selection = LiveSmokeValidation.RequireExactSelection(
            capabilities,
            "build",
            "openai",
            "gpt-5.6-luna",
            "low");

        Assert.Equal(new OpenCodeModelSelection("openai", "gpt-5.6-luna", "low"), selection);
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
            var target = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged };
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
            Assert.IsType<OpenCodeControl>(idleHost.Child);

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
    public void ProfileCopyUsesRunLocalMetadataAndPreservesAuthContent()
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
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        internal TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "oca-live-smoke-tests", Guid.NewGuid().ToString("N"));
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
