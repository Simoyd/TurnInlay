using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenCodeAvalonia.Controls;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.SampleHostCommon;
using OpenCodeAvalonia.Testing;
using System.Reflection;
using System.Text.Json;

namespace OpenCodeAvalonia.ZellijSampleHost.Tests;

[Collection(ZellijHeadlessCollection.Name)]
public sealed partial class ZellijSampleHostTests
{
    [Fact]
    public async Task ColdCatalogUsesNativeUpdateAndHonorsCancellation()
    {
        var model = new OpenCodeModelSelection("fixture", "loaded");
        await using var session = new ZellijTestSession("cold", CreateCapabilities(model, []));
        var loading = ZellijSampleModelCatalogLoader.ReadStartupCatalogAsync(session, CancellationToken.None);
        session.RaiseChanged(OpenCodeSessionChangeKind.Capabilities);
        Assert.False(loading.IsCompleted);
        session.SetCapabilities(CreateCapabilities(model, [model]));
        session.RaiseChanged(OpenCodeSessionChangeKind.Capabilities);
        Assert.Equal(model.ModelId, Assert.Single((await loading).AvailableModels).ModelId);

        session.SetCapabilities(CreateCapabilities(model, []));
        using var cancel = new CancellationTokenSource();
        var cancelled = ZellijSampleModelCatalogLoader.ReadStartupCatalogAsync(session, cancel.Token);
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled);
    }

    private const double ThinPaneGap = 1;
    private static readonly Thickness ZeroControlChromePadding = new(0);
    private static readonly Thickness ThinPaneThickness = new(ThinPaneGap);
    private static string ExpectedSampleHostAppDataDirectoryName => OperatingSystem.IsWindows()
        ? "OpenCodeAvalonia"
        : "opencodeavalonia";

    private readonly SharedHeadlessTestSession _session;

    public ZellijSampleHostTests(ZellijHeadlessFixture fixture)
    {
        _session = fixture.Headless;
    }

    [Fact]
    public void SettingsAcceptWorkspaceFlagAndFirstPositionalWorkspace()
    {
        using var appData = TemporaryDirectory.Create();
        var positional = ZellijSampleHostSettings.FromArgs(["C:\\sample-a"], "C:\\current", appData.Path);
        var flagged = ZellijSampleHostSettings.FromArgs(["C:\\ignored", "--workspace", "C:\\sample-b", "--shell-state", "C:\\state.json", "--recover-shell-state"], "C:\\current", appData.Path);

        Assert.Equal("C:\\sample-a", positional.WorkspacePath);
        Assert.Equal(Path.Combine(appData.Path, ExpectedSampleHostAppDataDirectoryName, "source-dev", "shell-state.json"), positional.ShellStatePath);
        Assert.Equal(Path.Combine(appData.Path, ExpectedSampleHostAppDataDirectoryName, "source-dev"), positional.EnvironmentRoot);
        Assert.Equal(ZellijSampleHostPackageProfile.SourceDev, positional.PackageProfile);
        Assert.True(positional.RecoverShellState);
        Assert.True(positional.IsDefaultShellStatePath);
        Assert.Equal("C:\\sample-b", flagged.WorkspacePath);
        Assert.Equal("C:\\state.json", flagged.ShellStatePath);
        Assert.True(flagged.RecoverShellState);
        Assert.False(flagged.IsDefaultShellStatePath);
    }

    [Fact]
    public void SettingsUsePackageMarkerInstallIdForReleaseEnvironmentRoot()
    {
        using var appData = TemporaryDirectory.Create();
        using var appBase = TemporaryDirectory.Create();
        const string releaseId = "demo.2026_06-rc1";
        var manifest = new ZellijSampleHostPackageManifest(
            ZellijSampleHostPackageManifest.CurrentSchemaVersion,
            releaseId,
            "0.1.0-preview.1",
            "abcdef1234567890",
            "local-alpha",
            "win-x64",
            "1.19.5-avalonia.dev");
        ZellijSampleHostPackageManifest.Write(Path.Combine(appBase.Path, ZellijSampleHostPackageManifest.FileName), manifest);

        var settings = ZellijSampleHostSettings.FromArgs([], "C:\\current", appData.Path, appBase.Path);

        Assert.Equal(Path.Combine(appData.Path, ExpectedSampleHostAppDataDirectoryName, releaseId), settings.EnvironmentRoot);
        Assert.Equal(Path.Combine(appData.Path, ExpectedSampleHostAppDataDirectoryName, releaseId, "shell-state.json"), settings.ShellStatePath);
        Assert.True(settings.IsDefaultShellStatePath);
        Assert.Equal(ZellijSampleHostPackageProfile.ReleasePackage, settings.PackageProfile);
        Assert.Equal(releaseId, settings.PackageManifest?.InstallId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("Main")]
    [InlineData("source-dev")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("release.")]
    [InlineData("-release")]
    [InlineData("release id")]
    [InlineData("release/id")]
    [InlineData("release:id")]
    [InlineData("release%id")]
    [InlineData("release*id")]
    [InlineData("con")]
    [InlineData("con.txt")]
    [InlineData("prn")]
    [InlineData("aux.log")]
    [InlineData("nul")]
    [InlineData("com1")]
    [InlineData("com9.zip")]
    [InlineData("lpt1")]
    [InlineData("lpt9.package")]
    public void SettingsRejectInvalidPackageMarkerInstallIdWithoutMainFallback(string? installId)
    {
        using var appData = TemporaryDirectory.Create();
        using var appBase = TemporaryDirectory.Create();
        ZellijSampleHostPackageManifest.Write(
            Path.Combine(appBase.Path, ZellijSampleHostPackageManifest.FileName),
            new ZellijSampleHostPackageManifest(
                ZellijSampleHostPackageManifest.CurrentSchemaVersion,
                installId!,
                "0.1.0-preview.1",
                "abcdef1234567890",
                "local-alpha",
                "win-x64",
                "unproven"));

        var exception = Assert.Throws<InvalidOperationException>(() => ZellijSampleHostSettings.FromArgs([], "C:\\current", appData.Path, appBase.Path));

        Assert.Contains("installId", exception.Message, StringComparison.Ordinal);
        Assert.Contains("release ID", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SettingsRejectPackageMarkerMissingInstallIdWithoutMainFallback()
    {
        using var appData = TemporaryDirectory.Create();
        using var appBase = TemporaryDirectory.Create();
        File.WriteAllText(
            Path.Combine(appBase.Path, ZellijSampleHostPackageManifest.FileName),
            """
            {
              "schemaVersion": 1,
              "appVersion": "0.1.0-preview.1",
              "commit": "abcdef1234567890",
              "channel": "local-alpha",
              "runtimeIdentifier": "win-x64",
              "sidecarIdentity": "unproven"
            }
            """);

        var exception = Assert.Throws<InvalidOperationException>(() => ZellijSampleHostSettings.FromArgs([], "C:\\current", appData.Path, appBase.Path));

        Assert.Contains("installId", exception.Message, StringComparison.Ordinal);
        Assert.Contains("release ID", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SettingsRejectPackageMarkerInstallIdLongerThan64WithoutMainFallback()
    {
        using var appData = TemporaryDirectory.Create();
        using var appBase = TemporaryDirectory.Create();
        ZellijSampleHostPackageManifest.Write(
            Path.Combine(appBase.Path, ZellijSampleHostPackageManifest.FileName),
            new ZellijSampleHostPackageManifest(
                ZellijSampleHostPackageManifest.CurrentSchemaVersion,
                new string('a', 65),
                "0.1.0-preview.1",
                "abcdef1234567890",
                "local-alpha",
                "win-x64",
                "unproven"));

        var exception = Assert.Throws<InvalidOperationException>(() => ZellijSampleHostSettings.FromArgs([], "C:\\current", appData.Path, appBase.Path));

        Assert.Contains("installId", exception.Message, StringComparison.Ordinal);
        Assert.Contains("release ID", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SettingsKeepExplicitShellStateOverrideAuthoritativeWithPackageMarker()
    {
        using var appData = TemporaryDirectory.Create();
        using var appBase = TemporaryDirectory.Create();
        var overridePath = Path.Combine(appData.Path, "explicit", "shell-state.json");
        ZellijSampleHostPackageManifest.Write(
            Path.Combine(appBase.Path, ZellijSampleHostPackageManifest.FileName),
            new ZellijSampleHostPackageManifest(
                ZellijSampleHostPackageManifest.CurrentSchemaVersion,
                "override-demo",
                "0.1.0-preview.1",
                "abcdef1234567890",
                "local-alpha",
                "win-x64",
                "unproven"));

        var settings = ZellijSampleHostSettings.FromArgs(["--shell-state", overridePath], "C:\\current", appData.Path, appBase.Path);

        Assert.Equal(Path.Combine(appData.Path, ExpectedSampleHostAppDataDirectoryName, "override-demo"), settings.EnvironmentRoot);
        Assert.Equal(overridePath, settings.ShellStatePath);
        Assert.False(settings.IsDefaultShellStatePath);
        Assert.Equal(ZellijSampleHostPackageProfile.ReleasePackage, settings.PackageProfile);
    }

    [Fact]
    public void ReleasePackageRejectsAmbientDevSidecarOverrides()
    {
        using var appData = TemporaryDirectory.Create();
        using var appBase = TemporaryDirectory.Create();
        ZellijSampleHostPackageManifest.Write(
            Path.Combine(appBase.Path, ZellijSampleHostPackageManifest.FileName),
            new ZellijSampleHostPackageManifest(
                ZellijSampleHostPackageManifest.CurrentSchemaVersion,
                "main",
                "0.1.0-preview.1",
                "abcdef1234567890",
                "local-alpha",
                "win-x64",
                "1.19.5-avalonia.dev"));
        var original = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        try
        {
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", "/tmp/dev-sidecar");

            var exception = Assert.Throws<InvalidOperationException>(() => ZellijSampleHostSettings.FromArgs([], "C:\\current", appData.Path, appBase.Path));
            Assert.Contains("rejects ambient development sidecar overrides", exception.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", original);
        }
    }

    [Fact]
    public void SettingsResolveDefaultWorkspaceFromUserProfileInsteadOfCurrentDirectory()
    {
        Assert.Equal("C:\\Users\\sample", ZellijSampleHostSettings.ResolveDefaultWorkspacePath("C:\\Windows", "C:\\Users\\sample"));
        Assert.Throws<InvalidOperationException>(() => ZellijSampleHostSettings.ResolveDefaultWorkspacePath("C:\\Windows\\System32", string.Empty));
        Assert.Equal("/tmp/current", ZellijSampleHostSettings.ResolveDefaultWorkspacePath("/tmp/current", string.Empty));
    }

    [Fact]
    public void SettingsRejectMissingValuesAndUnknownOptions()
    {
        using var appData = TemporaryDirectory.Create();

        Assert.Throws<ArgumentException>(() => ZellijSampleHostSettings.FromArgs(["--workspace"], "/tmp/current", appData.Path));
        Assert.Throws<ArgumentException>(() => ZellijSampleHostSettings.FromArgs(["--shell-state", "--workspace"], "/tmp/current", appData.Path));
        Assert.Throws<ArgumentException>(() => ZellijSampleHostSettings.FromArgs(["--unknown"], "/tmp/current", appData.Path));
        Assert.Throws<InvalidOperationException>(() => ZellijSampleHostSettings.FromArgs([], "/tmp/current", string.Empty));
        Assert.False(Program.StartupSettings.ShellStateEnabled);
    }

    [Fact]
    public async Task MainWindowDefaultsToEightyPercentOfHardCoded1080pWorkAreaAndCenteredStartup()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));

            Assert.Equal(1536, window.Width);
            Assert.Equal(832, window.Height);
            Assert.Equal(WindowStartupLocation.CenterScreen, window.WindowStartupLocation);
            Assert.All(window.Tabs.SelectMany(tab => tab.Panes), pane => Assert.Equal(OpenCodeControlStartupMode.HostManaged, pane.Control.StartupMode));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MissingDefaultStateFileCreatesDefaultStateRootBeforeFreshStartup()
    {
        using var workspace = TemporaryDirectory.Create();
        using var appData = TemporaryDirectory.Create();
        var settings = ZellijSampleHostSettings.FromArgs([], workspace.Path, appData.Path);
        var stateRoot = Path.GetDirectoryName(settings.ShellStatePath!)!;

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(settings);

            Assert.True(Directory.Exists(stateRoot));
            Assert.Empty(window.ModalMessagesForTesting);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DefaultStateRootCreationFailureBecomesFatalStartupModal()
    {
        using var workspace = TemporaryDirectory.Create();
        using var appData = TemporaryDirectory.Create();
        await File.WriteAllTextAsync(Path.Combine(appData.Path, ExpectedSampleHostAppDataDirectoryName), "blocks default state root");
        var settings = ZellijSampleHostSettings.FromArgs([], workspace.Path, appData.Path);

        await _session.Dispatch(async () =>
        {
            var messages = new List<ZellijSampleModalMessage>();
            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var window = new MainWindow(settings)
            {
                ModalDialogForTesting = (_, message) =>
                {
                    messages.Add(message);
                    return Task.CompletedTask;
                },
            };
            window.Closed += (_, _) => closed.SetResult();
            StubSeededPaneLifecycle(window);

            window.Show();
            await closed.Task.WaitAsync(TimeSpan.FromSeconds(2));

            var message = Assert.Single(messages);
            Assert.Contains("startup failed", message.Title, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("could not be created", message.Message, StringComparison.OrdinalIgnoreCase);
            Assert.True(File.Exists(Path.Combine(appData.Path, ExpectedSampleHostAppDataDirectoryName)));
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData("stacked:slot.2", "b-1")]
    [InlineData("", "a-1")]
    public async Task AmbiguousSelectedStackedPaneStateIsQuarantinedWithoutRestore(string selectedStackKey, string selectedPaneId)
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "ambiguous-state.json");
        var ambiguousState = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-a",
            WorkspaceHeadersOnLeft: true,
            NextWorkspaceOrdinal: 10,
            [
                new ZellijSampleShellTabState(
                    "tab-a",
                    "Recovered A",
                    workspace.Path,
                    "stacked",
                    2,
                    new Dictionary<string, string> { [selectedStackKey] = selectedPaneId },
                    [new ZellijSampleShellPaneState("a-1", "Recovered Pane A", null, "ses-a")]),
                new ZellijSampleShellTabState(
                    "tab-b",
                    "Recovered B",
                    workspace.Path,
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [new ZellijSampleShellPaneState("b-1", "Recovered Pane B", null, "ses-b")]),
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(ambiguousState, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));

            Assert.Single(window.ModalMessagesForTesting);
            Assert.False(File.Exists(statePath));
            var backupRoot = Assert.Single(Directory.EnumerateDirectories(Path.Combine(stateDirectory.Path, "corruption")));
            Assert.True(File.Exists(Path.Combine(backupRoot, "ambiguous-state.json")));
            Assert.Equal("Workspace A", window.Tabs[0].Title);
            Assert.DoesNotContain(window.Tabs.SelectMany(tab => tab.Panes), pane => pane.RestoredSessionId is not null);

            await CloseShownWindowAndDrainAsync(window);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DefaultShellStatePersistsAndRecoveredStateWinsOverLaterDefaultWorkspace()
    {
        using var firstWorkspace = TemporaryDirectory.Create();
        using var laterWorkspace = TemporaryDirectory.Create();
        using var appData = TemporaryDirectory.Create();
        var firstSettings = ZellijSampleHostSettings.FromArgs([], firstWorkspace.Path, appData.Path);
        var statePath = Assert.IsType<string>(firstSettings.ShellStatePath);

        await _session.Dispatch(async () =>
        {
            var first = new MainWindow(firstSettings);
            first.ToggleWorkspaceHeaderPlacement();
            first.Tabs[0].Panes[0].Control.Session = new ZellijTestSession("ses-default-persisted");
            Assert.All(first.Tabs, tab => Assert.Equal(Path.GetFullPath(firstWorkspace.Path), Path.GetFullPath(tab.WorkspacePath)));
            await first.FlushShellStateAutosaveForTestingAsync();
            await CloseShownWindowAndDrainAsync(first);

            var second = new MainWindow(ZellijSampleHostSettings.FromArgs([], laterWorkspace.Path, appData.Path));

            Assert.True(second.WorkspaceHeadersOnLeft);
            Assert.Equal(Path.GetFullPath(firstWorkspace.Path), Path.GetFullPath(second.Tabs[0].WorkspacePath));
            Assert.Equal("ses-default-persisted", second.Tabs[0].Panes[0].RestoredSessionId);
            Assert.DoesNotContain(second.Tabs, tab => string.Equals(Path.GetFullPath(laterWorkspace.Path), Path.GetFullPath(tab.WorkspacePath), StringComparison.Ordinal));
            await CloseShownWindowAndDrainAsync(second);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PromptDraftIdleAutosaveCoalescesAndRestoresExactTextAfterStartup()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "draft-state.json");
        var now = new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);
        const string draft = "  first line\nsecond line  ";

        await _session.Dispatch(async () =>
        {
            var first = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath))
            {
                PromptDraftClockForTesting = () => now,
            };
            first.PromptDraftPollIntervalForTesting = TimeSpan.FromHours(1);
            var pane = first.Tabs[0].Panes[0];
            pane.Control.SetDraftText(draft);

            first.PollPromptDraftPersistenceForTesting();
            Assert.Equal(0, first.ShellStateSaveAttemptCountForTesting);

            now += TimeSpan.FromSeconds(1);
            first.PollPromptDraftPersistenceForTesting();
            Assert.Equal(0, first.ShellStateSaveAttemptCountForTesting);

            now += TimeSpan.FromSeconds(2);
            first.PollPromptDraftPersistenceForTesting();
            await first.FlushShellStateAutosaveForTestingAsync();

            var saved = await ReadShellStateAsync(statePath);
            Assert.Equal(draft, saved.Tabs[0].Panes[0].PromptDraft?.Text);
            Assert.Equal(1, first.ShellStateSaveAttemptCountForTesting);
            await CloseShownWindowAndDrainAsync(first);

            var second = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            StubSeededPaneLifecycle(second);
            Assert.Equal(draft, second.Tabs[0].Panes[0].Control.GetDraftText());
            second.Show();
            await WaitForDefaultStartupAsync(second);
            Assert.Equal(draft, second.Tabs[0].Panes[0].Control.GetDraftText());
            await CloseShownWindowAndDrainAsync(second);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PromptDraftMaxAgePersistsContinuousEditsToLatestValue()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "draft-max-age-state.json");
        var now = new DateTimeOffset(2026, 6, 15, 13, 0, 0, TimeSpan.Zero);

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath))
            {
                PromptDraftClockForTesting = () => now,
            };
            window.PromptDraftPollIntervalForTesting = TimeSpan.FromHours(1);
            var pane = window.Tabs[0].Panes[0];

            for (var edit = 0; edit < 12; edit++)
            {
                pane.Control.SetDraftText($"draft {edit}");
                window.PollPromptDraftPersistenceForTesting();
                now += TimeSpan.FromSeconds(1);
            }

            Assert.Equal(0, window.ShellStateSaveAttemptCountForTesting);

            pane.Control.SetDraftText("draft final");
            window.PollPromptDraftPersistenceForTesting();
            await window.FlushShellStateAutosaveForTestingAsync();

            var saved = await ReadShellStateAsync(statePath);
            Assert.Equal("draft final", saved.Tabs[0].Panes[0].PromptDraft?.Text);
            Assert.Equal(1, window.ShellStateSaveAttemptCountForTesting);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PromptSubmittedClearsStaleDraftButPreservesNewerLiveDraft()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "draft-submit-state.json");

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath));
            window.PromptDraftPollIntervalForTesting = TimeSpan.FromHours(1);
            var pane = window.Tabs[0].Panes[0];

            pane.PromptDraft = new("stale draft", []);
            pane.Control.SetDraftText(string.Empty);
            RaisePromptSubmitted(pane.Control, "submitted");
            await window.FlushShellStateAutosaveForTestingAsync();
            var cleared = await ReadShellStateAsync(statePath);
            Assert.Null(cleared.Tabs[0].Panes[0].PromptDraft);

            pane.PromptDraft = new("submitted draft", []);
            pane.Control.SetDraftText("newer unsent draft");
            RaisePromptSubmitted(pane.Control, "submitted");
            await window.FlushShellStateAutosaveForTestingAsync();
            var preserved = await ReadShellStateAsync(statePath);
            Assert.Equal("newer unsent draft", preserved.Tabs[0].Panes[0].PromptDraft?.Text);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PromptDraftNormalCloseCapturesLatestLiveDraftWithoutWaitingForIdle()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "draft-close-state.json");

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath));
            window.PromptDraftPollIntervalForTesting = TimeSpan.FromHours(1);
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            window.Tabs[0].Panes[0].Control.SetDraftText("close-time draft");

            await CloseShownWindowAndDrainAsync(window);

            var saved = await ReadShellStateAsync(statePath);
            Assert.Equal("close-time draft", saved.Tabs[0].Panes[0].PromptDraft?.Text);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PromptDraftCloseDuringInFlightSaveSchedulesFreshSnapshot()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "draft-close-inflight-state.json");
        var saveBlocked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSave = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var blockedOnce = false;

        await _session.Dispatch(async () =>
        {
            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath));
            window.PromptDraftPollIntervalForTesting = TimeSpan.FromHours(1);
            StubSeededPaneLifecycle(window);
            window.Closed += (_, _) => closed.SetResult();

            try
            {
                window.Show();
                await WaitForDefaultStartupAsync(window);
                await window.FlushShellStateAutosaveForTestingAsync();

                ZellijSampleShellStateStore.FaultInjectorForTesting = point =>
                {
                    if (point == ZellijSampleShellStateStoreFaultPoint.BeforeReplaceExistingTarget && !blockedOnce)
                    {
                        blockedOnce = true;
                        saveBlocked.SetResult();
                        releaseSave.Task.GetAwaiter().GetResult();
                    }
                };

                window.ToggleWorkspaceHeaderPlacement();
                var saveTask = window.FlushShellStateAutosaveForTestingAsync();
                await saveBlocked.Task.WaitAsync(TimeSpan.FromSeconds(5));

                Assert.False(saveTask.IsCompleted);
                window.Tabs[0].Panes[0].Control.SetDraftText("close typed after save captured state");
                window.Close();
                await Task.Delay(50);

                Assert.False(closed.Task.IsCompleted);

                ZellijSampleShellStateStore.FaultInjectorForTesting = null;
                releaseSave.SetResult();
                await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));
                await saveTask.WaitAsync(TimeSpan.FromSeconds(5));

                var saved = await ReadShellStateAsync(statePath);
                Assert.True(saved.WorkspaceHeadersOnLeft);
                Assert.Equal("close typed after save captured state", saved.Tabs[0].Panes[0].PromptDraft?.Text);
            }
            finally
            {
                ZellijSampleShellStateStore.FaultInjectorForTesting = null;
                releaseSave.TrySetResult();
                if (!closed.Task.IsCompleted)
                {
                    window.Close();
                }
            }

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WrongTypePromptDraftFieldLoadsAsAbsentWithoutQuarantine()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "wrong-type-draft-state.json");
        await File.WriteAllTextAsync(statePath,
            $$"""
            {
              "schemaVersion": 1,
              "activeTabId": "tab-a",
              "workspaceHeadersOnLeft": false,
              "nextWorkspaceOrdinal": 2,
              "tabs": [
                {
                  "id": "tab-a",
                  "title": "Workspace A",
                  "workspacePath": {{JsonSerializer.Serialize(workspace.Path)}},
                  "selectedLayoutName": "test1",
                  "nextPaneOrdinal": 2,
                  "selectedStackedPaneIds": {},
                  "panes": [
                    {
                      "id": "a-1",
                      "title": "Operator",
                      "workspaceOverride": null,
                      "existingSessionId": null,
                      "promptDraftText": { "text": "not accepted" }
                    }
                  ]
                }
              ]
            }
            """);

        await _session.Dispatch(() =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));

            Assert.Empty(window.ModalMessagesForTesting);
            Assert.True(File.Exists(statePath));
            Assert.Null(window.Tabs[0].Panes[0].PromptDraft);
            Assert.Equal(string.Empty, window.Tabs[0].Panes[0].Control.GetDraftText());

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task NoRecoverShellStateStartsFreshAndDoesNotOverwriteIgnoredExistingStateOnClose()
    {
        using var persistedWorkspace = TemporaryDirectory.Create();
        using var freshWorkspace = TemporaryDirectory.Create();
        using var appData = TemporaryDirectory.Create();
        var statePath = ZellijSampleHostSettings.FromArgs([], persistedWorkspace.Path, appData.Path).ShellStatePath!;
        var modelDefault = new OpenCodeModelSelection("persisted-provider", "persisted-model", "slow");

        await _session.Dispatch(async () =>
        {
            var persisted = new MainWindow(new ZellijSampleHostSettings(persistedWorkspace.Path, statePath));
            persisted.Tabs[0].WorkspaceDefaultModel = modelDefault;
            persisted.Tabs[0].Panes[0].PreferredModel = modelDefault;
            persisted.Tabs[0].Panes[0].Control.Session = new ZellijTestSession("ses-ignored-existing");
            persisted.SaveShellStateForTesting(statePath);
            await CloseShownWindowAndDrainAsync(persisted);

            var fresh = new MainWindow(ZellijSampleHostSettings.FromArgs(["--no-recover-shell-state"], freshWorkspace.Path, appData.Path));
            StubSeededPaneLifecycle(fresh);
            fresh.Show();
            await WaitForDefaultStartupAsync(fresh);
            await CloseShownWindowAndDrainAsync(fresh);

            var state = JsonSerializer.Deserialize<ZellijSampleShellState>(
                await File.ReadAllTextAsync(statePath),
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Assert.NotNull(state);
            Assert.Equal("ses-ignored-existing", state!.Tabs[0].Panes[0].ExistingSessionId);
            Assert.Equal(Path.GetFullPath(persistedWorkspace.Path), Path.GetFullPath(state.Tabs[0].WorkspacePath));
            Assert.Equal(modelDefault, state.Tabs[0].WorkspaceDefaultModel);
            Assert.Equal(modelDefault, state.Tabs[0].Panes[0].PreferredModel);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task NoShellStateDisablesRecoveryQuarantineResetAndSave()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "disabled-state.json");
        await File.WriteAllTextAsync(statePath, "not-json");

        await _session.Dispatch(async () =>
        {
            var settings = ZellijSampleHostSettings.FromArgs(["--shell-state", statePath, "--reset-shell-state", "--no-shell-state"], workspace.Path, stateDirectory.Path);
            var window = new MainWindow(settings);
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            window.Close();

            Assert.Empty(window.ModalMessagesForTesting);
            Assert.True(File.Exists(statePath));
            Assert.Equal("not-json", await File.ReadAllTextAsync(statePath));
            Assert.False(Directory.Exists(Path.Combine(stateDirectory.Path, "corruption")));
            Assert.False(Directory.Exists(Path.Combine(stateDirectory.Path, "reset")));
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task NoShellStateLeavesExistingWorkspaceDefaultStateUntouched()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "disabled-model-state.json");
        var modelDefault = new OpenCodeModelSelection("disabled-provider", "disabled-model", "max");
        var existingState = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-a",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 3,
            [
                new ZellijSampleShellTabState(
                    "tab-a",
                    "Recovered A",
                    workspace.Path,
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [new ZellijSampleShellPaneState("a-1", "Operator", null, "ses-disabled") { PreferredModel = modelDefault }])
                {
                    WorkspaceDefaultModel = modelDefault,
                },
            ]);
        var originalJson = JsonSerializer.Serialize(existingState, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        await File.WriteAllTextAsync(statePath, originalJson);

        await _session.Dispatch(async () =>
        {
            var settings = ZellijSampleHostSettings.FromArgs(["--shell-state", statePath, "--reset-shell-state", "--no-shell-state"], workspace.Path, stateDirectory.Path);
            var window = new MainWindow(settings);
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            window.Close();

            Assert.Empty(window.ModalMessagesForTesting);
            Assert.Equal(originalJson, await File.ReadAllTextAsync(statePath));
            Assert.False(Directory.Exists(Path.Combine(stateDirectory.Path, "corruption")));
            Assert.False(Directory.Exists(Path.Combine(stateDirectory.Path, "reset")));
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ResetShellStateMovesExistingStateAsideBeforeSavingFreshState()
    {
        using var oldWorkspace = TemporaryDirectory.Create();
        using var freshWorkspace = TemporaryDirectory.Create();
        using var appData = TemporaryDirectory.Create();
        var statePath = ZellijSampleHostSettings.FromArgs([], oldWorkspace.Path, appData.Path).ShellStatePath!;
        var modelDefault = new OpenCodeModelSelection("reset-provider", "reset-model");

        await _session.Dispatch(async () =>
        {
            var old = new MainWindow(new ZellijSampleHostSettings(oldWorkspace.Path, statePath));
            old.Tabs[0].WorkspaceDefaultModel = modelDefault;
            old.Tabs[0].Panes[0].PreferredModel = modelDefault;
            old.Tabs[0].Panes[0].Control.Session = new ZellijTestSession("ses-before-reset");
            old.SaveShellStateForTesting(statePath);
            await CloseShownWindowAndDrainAsync(old);

            var reset = new MainWindow(ZellijSampleHostSettings.FromArgs(["--reset-shell-state"], freshWorkspace.Path, appData.Path))
            {
                ModalDialogForTesting = (_, _) => Task.CompletedTask,
            };
            StubSeededPaneLifecycle(reset);
            reset.Show();
            await WaitForDefaultStartupAsync(reset);
            await CloseShownWindowAndDrainAsync(reset);

            var stateRoot = Path.GetDirectoryName(statePath)!;
            var backupRoot = Assert.Single(Directory.EnumerateDirectories(Path.Combine(stateRoot, "reset")));
            var movedState = JsonSerializer.Deserialize<ZellijSampleShellState>(
                await File.ReadAllTextAsync(Path.Combine(backupRoot, "shell-state.json")),
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Assert.NotNull(movedState);
            Assert.Equal("ses-before-reset", movedState!.Tabs[0].Panes[0].ExistingSessionId);
            Assert.Equal(modelDefault, movedState.Tabs[0].WorkspaceDefaultModel);
            Assert.Equal(modelDefault, movedState.Tabs[0].Panes[0].PreferredModel);

            var freshState = JsonSerializer.Deserialize<ZellijSampleShellState>(
                await File.ReadAllTextAsync(statePath),
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Assert.NotNull(freshState);
            var startupDefault = new OpenCodeModelSelection("test-provider", "test-model", "max");
            Assert.Equal(Path.GetFullPath(freshWorkspace.Path), Path.GetFullPath(freshState!.Tabs[0].WorkspacePath));
            Assert.Null(freshState.Tabs[0].Panes[0].ExistingSessionId);
            Assert.Equal(startupDefault, freshState.Tabs[0].WorkspaceDefaultModel);
            Assert.Equal(startupDefault, freshState.Tabs[0].Panes[0].PreferredModel);
            Assert.True(File.Exists(Path.Combine(stateRoot, ZellijSampleHostEnvironmentMetadata.FileName)));
            Assert.False(File.Exists(Path.Combine(backupRoot, ZellijSampleHostEnvironmentMetadata.FileName)));
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public void ModelCatalogMapsProviderRouteStateBeforeRows()
    {
        var model = new OpenCodeModelSelection("provider", "model");
        var loaded = ZellijSampleModelCatalog.FromCapabilities(CreateCapabilities(model));
        var empty = ZellijSampleModelCatalog.FromCapabilities(new OpenCodeSessionCapabilities
        {
            ProviderCatalogRouteState = OpenCodeRuntimeRouteSupport.Supported,
        });
        var unknown = ZellijSampleModelCatalog.FromCapabilities(new OpenCodeSessionCapabilities
        {
            ProviderCatalogRouteState = OpenCodeRuntimeRouteSupport.Unknown,
            AvailableModels = [new OpenCodeModelOption("private-provider", "private-model", "Private", [], false)],
        });
        var unsupported = ZellijSampleModelCatalog.FromCapabilities(new OpenCodeSessionCapabilities
        {
            ProviderCatalogRouteState = OpenCodeRuntimeRouteSupport.Unsupported,
        });

        Assert.Equal(ZellijSampleModelCatalogStatus.Loaded, loaded.Status);
        Assert.Equal(ZellijSampleModelCatalogStatus.Empty, empty.Status);
        Assert.Equal(ZellijSampleModelCatalogStatus.Failed, unknown.Status);
        Assert.Equal(ZellijSampleModelCatalogStatus.Failed, unsupported.Status);
        Assert.Empty(unknown.Providers);
        Assert.Contains("unavailable or incompatible", unknown.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("route is unavailable", unsupported.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("private-provider", unknown.ErrorMessage, StringComparison.Ordinal);
        Assert.DoesNotContain("private-model", unknown.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CurrentRidCatalogAndPanesUseMetadataOwnedSidecarRootDespiteShellStateOverride()
    {
        using var workspace = TemporaryDirectory.Create();
        using var appData = TemporaryDirectory.Create();
        using var shellState = TemporaryDirectory.Create();
        var shellStatePath = Path.Combine(shellState.Path, "custom-shell-state.json");
        var settings = ZellijSampleHostSettings.FromArgs(["--shell-state", shellStatePath], workspace.Path, appData.Path);
        var expectedPrivateRoot = Path.Combine(settings.EnvironmentRoot!, "sidecar-state");
        var expectedStorageRoot = Path.Combine(Path.GetDirectoryName(shellStatePath)!, "runtime-storage");

        await _session.Dispatch(async () =>
        {
            var paneConfigurations = new List<OpenCodeRuntimeConfiguration>();
            var catalogConfigurationCount = 0;
            var window = new MainWindow(settings)
            {
                ModelCatalogLoaderWithStorageForTesting = (configuration, storageRoot, _) =>
                {
                    catalogConfigurationCount++;
                    Assert.Equal(expectedStorageRoot, storageRoot);
                    Assert.Equal(OpenCodeRuntimeAcquisitionKind.BuiltInCurrentRid, configuration.AcquisitionKind);
                    Assert.Equal(expectedPrivateRoot, configuration.PrivateSidecarStateRoot);
                    return Task.FromResult(CreateCapabilities(new OpenCodeModelSelection("provider", "model")));
                },
            };
            StubSeededPaneLifecycle(window, startOverride: (_, control, _) =>
            {
                paneConfigurations.Add(control.RuntimeConfiguration!);
                return Task.CompletedTask;
            });

            window.Show();
            await WaitForDefaultStartupAsync(window);

            Assert.Equal(1, catalogConfigurationCount);
            Assert.NotEmpty(paneConfigurations);
            Assert.All(paneConfigurations, configuration =>
            {
                Assert.Equal(OpenCodeRuntimeAcquisitionKind.BuiltInCurrentRid, configuration.AcquisitionKind);
                Assert.Equal(expectedPrivateRoot, configuration.PrivateSidecarStateRoot);
            });

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StartupCatalogFailureBlocksFreshPaneStartupWithoutGhostDefaults()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var startAttempts = 0;
            var catalogLoadAttempts = 0;
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path))
            {
                ModelCatalogLoaderForTesting = (_, _) =>
                {
                    catalogLoadAttempts++;
                    throw new InvalidOperationException("provider unavailable");
                },
            };
            StubSeededPaneLifecycle(window, startOverride: (_, _, _) =>
            {
                startAttempts++;
                return Task.CompletedTask;
            });

            window.Show();
            await WaitForDefaultStartupAsync(window);

            Assert.True(window.Tabs.SelectMany(tab => tab.Panes).Count() > 1);
            Assert.Equal(1, catalogLoadAttempts);
            Assert.Equal(0, startAttempts);
            Assert.All(window.Tabs.SelectMany(tab => tab.Panes), pane => Assert.True(pane.StartupFailed));
            Assert.All(window.Tabs.SelectMany(tab => tab.Panes), pane => Assert.Equal(ZellijSampleStartupFailureKind.ConfigurationBlocked, pane.StartupFailureKind));
            Assert.Equal(ZellijSampleModelCatalogStatus.Failed, window.ModelCatalogForTesting.Status);
            Assert.All(window.Tabs, tab => Assert.Null(tab.WorkspaceDefaultModel));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task BuiltInSidecarCatalogBootstrapFailureUsesFailStopStatusInsteadOfProviderFailure()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var catalogLoadAttempts = 0;
            var startAttempts = 0;
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path))
            {
                ModelCatalogLoaderForTesting = (_, _) =>
                {
                    catalogLoadAttempts++;
                    throw new InvalidOperationException("Built-in OpenCode sidecar process startup failed. catalog fake sidecar failure");
                },
            };
            StubSeededPaneLifecycle(window, startOverride: (_, _, _) =>
            {
                startAttempts++;
                return Task.CompletedTask;
            });

            window.Show();
            await WaitForDefaultStartupAsync(window);
            var pane = window.Tabs[0].Panes[0];

            Assert.Equal(ZellijSampleModelCatalogStatus.BuiltInSidecarStartupFailed, window.ModelCatalogForTesting.Status);
            Assert.Contains("built-in OpenCode sidecar", window.StatusText, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("host-level runtime reset", window.StatusText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("provider configuration", window.StatusText, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(1, catalogLoadAttempts);
            Assert.Equal(0, startAttempts);
            Assert.All(window.Tabs.SelectMany(tab => tab.Panes), failedPane =>
            {
                Assert.True(failedPane.StartupFailed);
                Assert.Equal(ZellijSampleStartupFailureKind.RuntimeStartupFailed, failedPane.StartupFailureKind);
            });

            var startupRequested = Assert.IsType<EventHandler>(typeof(OpenCodeControl)
                .GetField("StartupRequested", BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(pane.Control));
            startupRequested.Invoke(pane.Control, EventArgs.Empty);

            Assert.Equal(1, catalogLoadAttempts);
            Assert.Equal(0, startAttempts);
            Assert.Contains("startup already failed", window.StatusText, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("host-level runtime reset", window.StatusText, StringComparison.OrdinalIgnoreCase);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ManagedWslCatalogBootstrapFailureUsesFailStopRuntimeStatus()
    {
        using var workspace = TemporaryDirectory.Create();
        using var appData = TemporaryDirectory.Create();
        var settings = ZellijSampleHostSettings.FromArgs([], workspace.Path, appData.Path);
        var expectedStorageRoot = Path.Combine(settings.EnvironmentRoot!, "runtime-storage");
        await _session.Dispatch(async () =>
        {
            var catalogLoadAttempts = 0;
            var startAttempts = 0;
            var window = new MainWindow(settings)
            {
                ModelCatalogLoaderWithStorageForTesting = (configuration, storageRoot, _) =>
                {
                    catalogLoadAttempts++;
                    Assert.Equal(expectedStorageRoot, storageRoot);
                    Assert.Equal(OpenCodeRuntimeAcquisitionKind.ManagedWsl, configuration.AcquisitionKind);
                    Assert.Null(configuration.PrivateSidecarStateRoot);
                    Assert.Null(configuration.ServerEndpoint);
                    Assert.Null(configuration.ServerWorkspacePath);
                    Assert.Equal(OpenCodeRuntimeTargetKind.WslDistro, configuration.ExecutionTarget?.Kind);
                    Assert.Equal("Ubuntu", configuration.ExecutionTarget?.Authority);
                    Assert.Equal("/home/operator/repo", configuration.ExecutionTarget?.WorkspacePath);
                    throw new InvalidOperationException("Built-in OpenCode sidecar process startup failed. managed WSL sidecar unavailable");
                },
            };
            var managedWslWorkspace = new ZellijSampleWorkspaceReference(
                ZellijSampleWorkspaceTargetKind.WslDistro,
                "Ubuntu",
                @"\\wsl.localhost\Ubuntu\home\operator\repo",
                "/home/operator/repo",
                null,
                OpenCodeRuntimeAcquisitionKind.ManagedWsl);
            foreach (var tab in window.Tabs)
            {
                tab.Workspace = managedWslWorkspace;
            }
            StubSeededPaneLifecycle(window, startOverride: (_, _, _) =>
            {
                startAttempts++;
                return Task.CompletedTask;
            });

            window.Show();
            await WaitForDefaultStartupAsync(window);
            var pane = window.Tabs[0].Panes[0];

            Assert.Equal(ZellijSampleModelCatalogStatus.BuiltInSidecarStartupFailed, window.ModelCatalogForTesting.Status);
            Assert.Equal(1, catalogLoadAttempts);
            Assert.Equal(0, startAttempts);
            Assert.True(pane.StartupFailed);
            Assert.Equal(ZellijSampleStartupFailureKind.RuntimeStartupFailed, pane.StartupFailureKind);
            Assert.Contains("built-in OpenCode sidecar", window.StatusText, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("host-level runtime reset", window.StatusText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("provider configuration", window.StatusText, StringComparison.OrdinalIgnoreCase);
            Assert.Contains($"Pane storage root: {expectedStorageRoot}", pane.LastStartupErrorDetails, StringComparison.Ordinal);
            Assert.Contains("Desired/effective catalog acquisition: ManagedWsl", pane.LastStartupErrorDetails, StringComparison.Ordinal);
            Assert.Contains("Desired/effective catalog authority: Ubuntu", pane.LastStartupErrorDetails, StringComparison.Ordinal);
            Assert.Contains("Desired/effective catalog server path: /home/operator/repo", pane.LastStartupErrorDetails, StringComparison.Ordinal);
            Assert.Contains("Previously applied runtime configuration", pane.LastStartupErrorDetails, StringComparison.Ordinal);
            Assert.DoesNotContain("Runtime external endpoint URL", pane.LastStartupErrorDetails, StringComparison.Ordinal);

            var startupRequested = Assert.IsType<EventHandler>(typeof(OpenCodeControl)
                .GetField("StartupRequested", BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(pane.Control));
            startupRequested.Invoke(pane.Control, EventArgs.Empty);
            await Task.Delay(50);

            Assert.Equal(1, catalogLoadAttempts);
            Assert.Equal(0, startAttempts);
            Assert.True(pane.StartupFailed);
            Assert.Contains("host-level runtime reset", window.StatusText, StringComparison.OrdinalIgnoreCase);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ManagedWslCatalogFailureDoesNotBlockLocalCurrentRidPanes()
    {
        using var workspace = TemporaryDirectory.Create();
        using var appData = TemporaryDirectory.Create();
        var settings = ZellijSampleHostSettings.FromArgs([], workspace.Path, appData.Path);

        await _session.Dispatch(async () =>
        {
            var startAttempts = new List<string>();
            var loadCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            var managedWslWorkspace = new ZellijSampleWorkspaceReference(
                ZellijSampleWorkspaceTargetKind.WslDistro,
                "Ubuntu-24.04",
                @"\\wsl.localhost\Ubuntu-24.04\home\operator\repo",
                "/home/operator/repo",
                null,
                OpenCodeRuntimeAcquisitionKind.ManagedWsl);
            var window = new MainWindow(settings)
            {
                ModelCatalogLoaderWithStorageForTesting = (configuration, storageRoot, _) =>
                {
                    Assert.Equal(Path.Combine(settings.EnvironmentRoot!, "runtime-storage"), storageRoot);
                    var key = configuration.AcquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl
                        ? configuration.ExecutionTarget?.Authority ?? "managed-wsl"
                        : "local";
                    loadCounts[key] = loadCounts.GetValueOrDefault(key) + 1;
                    if (configuration.AcquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl)
                    {
                        throw new InvalidOperationException(
                            "Managed WSL catalog bootstrap failed.",
                            new InvalidOperationException("Missing environment-metadata.json under the versioned storage root."));
                    }

                    return Task.FromResult(CreateCapabilities(new OpenCodeModelSelection("provider", "local-model")));
                },
            };
            window.Tabs[1].Workspace = managedWslWorkspace;
            StubSeededPaneLifecycle(window, startOverride: (pane, _, _) =>
            {
                startAttempts.Add(pane.Id);
                return Task.CompletedTask;
            });

            window.Show();
            await WaitForDefaultStartupAsync(window);

            Assert.Equal(1, loadCounts["local"]);
            Assert.Equal(1, loadCounts["Ubuntu-24.04"]);
            Assert.All(window.Tabs[0].Panes, pane => Assert.True(pane.IsStarted));
            Assert.All(window.Tabs[1].Panes, pane =>
            {
                Assert.False(pane.IsStarted);
                Assert.True(pane.StartupFailed);
                Assert.Equal(ZellijSampleStartupFailureKind.ConfigurationBlocked, pane.StartupFailureKind);
                Assert.Contains("Desired/effective catalog acquisition: ManagedWsl", pane.LastStartupErrorDetails, StringComparison.Ordinal);
                Assert.Contains("Desired/effective catalog authority: Ubuntu-24.04", pane.LastStartupErrorDetails, StringComparison.Ordinal);
                Assert.Contains("Desired/effective catalog server path: /home/operator/repo", pane.LastStartupErrorDetails, StringComparison.Ordinal);
                Assert.Contains("Managed WSL catalog bootstrap failed", pane.LastStartupErrorDetails, StringComparison.Ordinal);
                Assert.Contains("environment-metadata.json", pane.LastStartupErrorDetails, StringComparison.Ordinal);
                Assert.Contains("versioned storage root", pane.LastStartupErrorDetails, StringComparison.Ordinal);
                Assert.Contains("Previously applied runtime configuration", pane.LastStartupErrorDetails, StringComparison.Ordinal);
            });
            Assert.Equal(window.Tabs[0].Panes.Select(pane => pane.Id), startAttempts);
            Assert.Equal(ZellijSampleModelCatalogStatus.Loaded, window.GetModelCatalogForTesting(ZellijSampleWorkspaceReference.Local(workspace.Path)).Status);
            Assert.Equal(ZellijSampleModelCatalogStatus.Failed, window.GetModelCatalogForTesting(managedWslWorkspace).Status);
            Assert.Contains("Workspace B", window.StatusText, StringComparison.Ordinal);
            Assert.Contains("failed before applying runtime configuration", window.StatusText, StringComparison.Ordinal);
            Assert.Contains("Managed WSL catalog bootstrap failed", window.StatusText, StringComparison.Ordinal);
            Assert.Contains("environment-metadata.json", window.StatusText, StringComparison.Ordinal);
            Assert.Contains("versioned storage root", window.StatusText, StringComparison.Ordinal);
            Assert.Contains("host runtime configuration", window.StatusText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("provider configuration", window.StatusText, StringComparison.OrdinalIgnoreCase);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StartupRequestedAfterCatalogBlockRefreshesCatalogAndStartsPane()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var catalogLoadAttempts = 0;
            var startAttempts = 0;
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path))
            {
                ModelCatalogLoaderForTesting = (_, _) =>
                {
                    catalogLoadAttempts++;
                    return catalogLoadAttempts == 1
                        ? throw new InvalidOperationException("provider unavailable")
                        : Task.FromResult(CreateCapabilities(new OpenCodeModelSelection("test-provider", "test-model")));
                },
            };
            StubSeededPaneLifecycle(window, startOverride: (_, _, _) =>
            {
                startAttempts++;
                return Task.CompletedTask;
            });

            window.Show();
            await WaitForDefaultStartupAsync(window);
            var pane = window.Tabs[0].Panes[0];

            Assert.True(pane.StartupFailed);
            Assert.Equal(ZellijSampleStartupFailureKind.ConfigurationBlocked, pane.StartupFailureKind);
            Assert.Equal(0, startAttempts);

            var startupRequested = Assert.IsType<EventHandler>(typeof(OpenCodeControl)
                .GetField("StartupRequested", BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(pane.Control));
            startupRequested.Invoke(pane.Control, EventArgs.Empty);
            await WaitUntilAsync(() => pane.IsStarted && !pane.IsOperationInProgress);

            Assert.Equal(2, catalogLoadAttempts);
            Assert.Equal(1, startAttempts);
            Assert.False(pane.StartupFailed);
            Assert.Equal(ZellijSampleStartupFailureKind.None, pane.StartupFailureKind);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task InvalidPersistedPrimaryWorkspaceIdRepairsToFirstTabWithoutQuarantine()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "invalid-primary-state.json");
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-b",
            "missing-primary",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 3,
            [
                new ZellijSampleShellTabState(
                    "tab-a",
                    "Recovered A",
                    workspace.Path,
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [new ZellijSampleShellPaneState("a-1", "Operator", null, null)]),
                new ZellijSampleShellTabState(
                    "tab-b",
                    "Recovered B",
                    workspace.Path,
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [new ZellijSampleShellPaneState("b-1", "Reviewer", null, null)]),
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await _session.Dispatch(() =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            var exported = window.ExportShellStateForTesting();

            Assert.Empty(window.ModalMessagesForTesting);
            Assert.Equal("tab-a", exported.PrimaryWorkspaceId);
            Assert.Equal("tab-b", exported.ActiveTabId);
            Assert.True(File.Exists(statePath));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DefaultCorruptShellStateQuarantinesStateRootEntriesAndPreservesBackupDirectories()
    {
        using var workspace = TemporaryDirectory.Create();
        using var appData = TemporaryDirectory.Create();
        var settings = ZellijSampleHostSettings.FromArgs([], workspace.Path, appData.Path);
        var stateRoot = Path.GetDirectoryName(settings.ShellStatePath!)!;
        Directory.CreateDirectory(stateRoot);
        await File.WriteAllTextAsync(settings.ShellStatePath!, "not-json");
        await File.WriteAllTextAsync(Path.Combine(stateRoot, "sample-owned.txt"), "sample-owned");
        Directory.CreateDirectory(Path.Combine(stateRoot, "corruption", "reserved"));
        Directory.CreateDirectory(Path.Combine(stateRoot, "reset", "reserved"));

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(settings);

            var message = Assert.Single(window.ModalMessagesForTesting);
            Assert.Contains("corrupt", message.Title, StringComparison.OrdinalIgnoreCase);
            Assert.False(File.Exists(settings.ShellStatePath!));
            Assert.True(Directory.Exists(Path.Combine(stateRoot, "corruption", "reserved")));
            Assert.True(Directory.Exists(Path.Combine(stateRoot, "reset", "reserved")));
            var backupRoot = Directory.EnumerateDirectories(Path.Combine(stateRoot, "corruption"))
                .Single(path => !string.Equals(Path.GetFileName(path), "reserved", StringComparison.Ordinal));
            Assert.True(File.Exists(Path.Combine(backupRoot, "shell-state.json")));
            Assert.True(File.Exists(Path.Combine(backupRoot, "sample-owned.txt")));
            Assert.Equal(Path.GetFullPath(workspace.Path), Path.GetFullPath(window.Tabs[0].WorkspacePath));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CustomCorruptShellStateQuarantineMovesOnlyExplicitStateFile()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "custom-state.json");
        var siblingPath = Path.Combine(stateDirectory.Path, "sibling.txt");
        await File.WriteAllTextAsync(statePath, "not-json");
        await File.WriteAllTextAsync(siblingPath, "keep");

        await _session.Dispatch(() =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));

            Assert.Single(window.ModalMessagesForTesting);
            Assert.False(File.Exists(statePath));
            Assert.True(File.Exists(siblingPath));
            var backupRoot = Assert.Single(Directory.EnumerateDirectories(Path.Combine(stateDirectory.Path, "corruption")));
            Assert.True(File.Exists(Path.Combine(backupRoot, "custom-state.json")));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task QuarantineMoveFailureShowsFatalModalAndDoesNotOverwriteState()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "custom-state.json");
        await File.WriteAllTextAsync(statePath, "not-json");
        await File.WriteAllTextAsync(Path.Combine(stateDirectory.Path, "corruption"), "backup path blocked");

        await _session.Dispatch(async () =>
        {
            var messages = new List<ZellijSampleModalMessage>();
            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true))
            {
                ModalDialogForTesting = (_, message) =>
                {
                    messages.Add(message);
                    return Task.CompletedTask;
                },
            };
            window.Closed += (_, _) => closed.SetResult();
            StubSeededPaneLifecycle(window);

            window.Show();
            await closed.Task.WaitAsync(TimeSpan.FromSeconds(2));

            var message = Assert.Single(messages);
            Assert.Contains("failed", message.Title, StringComparison.OrdinalIgnoreCase);
            Assert.True(File.Exists(statePath));
            Assert.Equal("not-json", await File.ReadAllTextAsync(statePath));
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CloseSaveFailureShowsModalAndKeepsWindowOpenWithoutOverwriting()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var blockedParent = Path.Combine(stateDirectory.Path, "blocked-parent");
        await File.WriteAllTextAsync(blockedParent, "not a directory");
        var statePath = Path.Combine(blockedParent, "shell-state.json");

        await _session.Dispatch(async () =>
        {
            var messages = new List<ZellijSampleModalMessage>();
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath))
            {
                ModalDialogForTesting = (_, message) =>
                {
                    messages.Add(message);
                    return Task.CompletedTask;
                },
            };
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);

            window.Close();
            await WaitUntilAsync(() => messages.Count == 1);

            Assert.True(window.IsVisible);
            Assert.Contains("not saved", messages[0].Title, StringComparison.OrdinalIgnoreCase);
            Assert.True(File.Exists(blockedParent));
            Assert.Equal("not a directory", await File.ReadAllTextAsync(blockedParent));

            File.Delete(blockedParent);
            Directory.CreateDirectory(blockedParent);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CloseSaveFailureDoesNotCancelInFlightRenderHydration()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var blockedParent = Path.Combine(stateDirectory.Path, "blocked-render-parent");
        await File.WriteAllTextAsync(blockedParent, "not a directory");
        var statePath = Path.Combine(blockedParent, "shell-state.json");

        await _session.Dispatch(async () =>
        {
            var messages = new List<ZellijSampleModalMessage>();
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var gateEntered = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath))
            {
                ModalDialogForTesting = (_, message) =>
                {
                    messages.Add(message);
                    return Task.CompletedTask;
                },
            };
            StubSeededPaneLifecycle(window);
            window.Show();

            try
            {
                await WaitForDefaultStartupAsync(window);
                await WaitForRenderHydrationAsync(window);
                window.RenderHydrationGateForTesting = context =>
                {
                    gateEntered.TrySetResult(context.CancellationToken);
                    return gate.Task;
                };

                window.SelectLayout("stacked");
                var hydrationToken = await gateEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));
                Assert.NotEmpty(window.PlaceholderPaneIdsForTesting);

                window.Close();
                await WaitUntilAsync(() => messages.Count == 1);

                Assert.True(window.IsVisible);
                Assert.Contains("not saved", messages[0].Title, StringComparison.OrdinalIgnoreCase);
                Assert.False(hydrationToken.IsCancellationRequested);

                gate.SetResult();
                window.RenderHydrationGateForTesting = null;
                await WaitForRenderHydrationAsync(window);

                Assert.Empty(window.PlaceholderPaneIdsForTesting);
            }
            finally
            {
                gate.TrySetResult();
                window.RenderHydrationGateForTesting = null;
                if (File.Exists(blockedParent))
                {
                    File.Delete(blockedParent);
                }

                Directory.CreateDirectory(blockedParent);
                if (window.IsVisible)
                {
                    window.Close();
                }
            }

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CloseCleanupFailureRestartsRenderHydrationAfterCancel()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "close-cleanup-render-state.json");

        await _session.Dispatch(async () =>
        {
            var messages = new List<ZellijSampleModalMessage>();
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var gateEntered = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
            ZellijSamplePane? pane = null;
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath))
            {
                ModalDialogForTesting = (_, message) =>
                {
                    messages.Add(message);
                    return Task.CompletedTask;
                },
            };
            StubSeededPaneLifecycle(window);
            window.Show();

            try
            {
                await WaitForDefaultStartupAsync(window);
                await WaitForRenderHydrationAsync(window);
                window.RenderHydrationGateForTesting = context =>
                {
                    if (string.Equals(context.Reason, "layout changed", StringComparison.Ordinal))
                    {
                        gateEntered.TrySetResult(context.CancellationToken);
                        return gate.Task;
                    }

                    return Task.CompletedTask;
                };
                pane = window.Tabs[0].Panes[0];
                pane.IsStarted = true;
                pane.ShutdownControlAsync = (_, _) => throw new InvalidOperationException("fake close cleanup failure");

                window.SelectLayout("stacked");
                var hydrationToken = await gateEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));
                Assert.NotEmpty(window.PlaceholderPaneIdsForTesting);

                window.Close();
                await WaitUntilAsync(() => messages.Count == 1);

                Assert.True(window.IsVisible);
                Assert.True(hydrationToken.IsCancellationRequested);
                Assert.Contains("close cleanup failed", messages[0].Title, StringComparison.OrdinalIgnoreCase);

                window.RenderHydrationGateForTesting = null;
                await WaitForRenderHydrationAsync(window);

                Assert.Empty(window.PlaceholderPaneIdsForTesting);
            }
            finally
            {
                gate.TrySetResult();
                window.RenderHydrationGateForTesting = null;
                if (pane is not null)
                {
                    pane.IsStarted = false;
                    pane.IsOperationInProgress = false;
                    pane.ShutdownControlAsync = (_, _) => Task.CompletedTask;
                }

                if (window.IsVisible)
                {
                    window.Close();
                }
            }

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DebouncedShellStateAutosavePersistsFinalStateWithoutClose()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "autosave-state.json");

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath));
            window.ToggleWorkspaceHeaderPlacement();
            window.ToggleWorkspaceHeaderPlacement();
            window.SelectTab(1);

            await window.FlushShellStateAutosaveForTestingAsync();

            var state = await ReadShellStateAsync(statePath);
            Assert.Equal("tab-b", state.ActiveTabId);
            Assert.False(state.WorkspaceHeadersOnLeft);
            Assert.Equal(1, window.ShellStateSaveAttemptCountForTesting);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PaneStartupAutosavePersistsExactSessionBindingWithoutClose()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "session-autosave-state.json");

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath));
            StubSeededPaneLifecycle(window, createVisibleSessions: true);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            await window.FlushShellStateAutosaveForTestingAsync();

            var state = await ReadShellStateAsync(statePath);
            Assert.Equal("fake-a-1", state.Tabs[0].Panes[0].ExistingSessionId);
            Assert.Equal("fake-b-1", state.Tabs[1].Panes[0].ExistingSessionId);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PaneResetAutosaveClearsRestoredSessionBindingAfterActiveSessionClears()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "reset-session-autosave-state.json");

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath));
            StubSeededPaneLifecycle(window, createVisibleSessions: true);
            foreach (var pane in window.Tabs.SelectMany(tab => tab.Panes))
            {
                pane.ResetControlAsync = static (control, cancellationToken) => control.ResetAsync(cancellationToken);
            }

            window.Show();
            await WaitForDefaultStartupAsync(window);
            await window.FlushShellStateAutosaveForTestingAsync();
            Assert.Equal("fake-a-1", (await ReadShellStateAsync(statePath)).Tabs[0].Panes[0].ExistingSessionId);

            await window.ResetPaneAsync("a-1");
            await window.FlushShellStateAutosaveForTestingAsync();

            var state = await ReadShellStateAsync(statePath);
            Assert.Null(state.Tabs[0].Panes[0].ExistingSessionId);
            Assert.Null(state.Tabs[0].Panes[0].SessionRunTarget);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task BackgroundAutosaveFailureKeepsDirtyStateForRetry()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "autosave-retry-state.json");

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath));
            window.SaveShellStateForTesting(statePath);
            ZellijSampleShellStateStore.FaultInjectorForTesting = point =>
            {
                if (point == ZellijSampleShellStateStoreFaultPoint.AfterTempFileFlushed)
                {
                    throw new IOException("injected autosave failure");
                }
            };

            try
            {
                window.ToggleWorkspaceHeaderPlacement();
                await window.FlushShellStateAutosaveForTestingAsync();

                var failedState = await ReadShellStateAsync(statePath);
                Assert.False(failedState.WorkspaceHeadersOnLeft);
                Assert.Contains("Background shell-state save failed", window.StatusText, StringComparison.OrdinalIgnoreCase);

                ZellijSampleShellStateStore.FaultInjectorForTesting = null;
                await window.FlushShellStateAutosaveForTestingAsync();

                var retriedState = await ReadShellStateAsync(statePath);
                Assert.True(retriedState.WorkspaceHeadersOnLeft);
                Assert.Equal(2, window.ShellStateSaveAttemptCountForTesting);
            }
            finally
            {
                ZellijSampleShellStateStore.FaultInjectorForTesting = null;
                window.Close();
            }

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SlowShellStateSaveDoesNotBlockNavigationAndCoalescesFollowUpState()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "autosave-coalesce-state.json");
        var saveBlocked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSave = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var blockedOnce = false;

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath));
            StubSeededPaneLifecycle(window);
            ZellijSampleShellStateStore.FaultInjectorForTesting = point =>
            {
                if (point == ZellijSampleShellStateStoreFaultPoint.BeforeMoveNewTarget && !blockedOnce)
                {
                    blockedOnce = true;
                    saveBlocked.SetResult();
                    releaseSave.Task.GetAwaiter().GetResult();
                }
            };

            try
            {
                window.Show();
                await WaitForDefaultStartupAsync(window);
                window.ToggleWorkspaceHeaderPlacement();
                var saveTask = window.FlushShellStateAutosaveForTestingAsync();
                await saveBlocked.Task.WaitAsync(TimeSpan.FromSeconds(5));

                Assert.False(saveTask.IsCompleted);

                window.SelectTab(1);
                await WaitForRenderHydrationAsync(window);

                Assert.Equal("tab-b", window.ActiveTab.Id);
                Assert.True(window.WorkspaceHeadersOnLeft);

                ZellijSampleShellStateStore.FaultInjectorForTesting = null;
                releaseSave.SetResult();
                await saveTask.WaitAsync(TimeSpan.FromSeconds(5));

                var state = await ReadShellStateAsync(statePath);
                Assert.Equal("tab-b", state.ActiveTabId);
                Assert.True(state.WorkspaceHeadersOnLeft);
                Assert.Equal(2, window.ShellStateSaveAttemptCountForTesting);
            }
            finally
            {
                ZellijSampleShellStateStore.FaultInjectorForTesting = null;
                releaseSave.TrySetResult();
                window.Close();
            }

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CloseWaitsForPendingBackgroundShellStateSaveBeforeShutdown()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "close-save-barrier-state.json");
        var saveBlocked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSave = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var blockedOnce = false;

        await _session.Dispatch(async () =>
        {
            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath));
            StubSeededPaneLifecycle(window);
            window.Closed += (_, _) => closed.SetResult();
            ZellijSampleShellStateStore.FaultInjectorForTesting = point =>
            {
                if (point == ZellijSampleShellStateStoreFaultPoint.BeforeMoveNewTarget && !blockedOnce)
                {
                    blockedOnce = true;
                    saveBlocked.SetResult();
                    releaseSave.Task.GetAwaiter().GetResult();
                }
            };

            try
            {
                window.Show();
                await WaitForDefaultStartupAsync(window);
                window.ToggleWorkspaceHeaderPlacement();
                var saveTask = window.FlushShellStateAutosaveForTestingAsync();
                await saveBlocked.Task.WaitAsync(TimeSpan.FromSeconds(5));

                window.Close();
                await Task.Delay(50);

                Assert.False(closed.Task.IsCompleted);
                Assert.False(saveTask.IsCompleted);

                ZellijSampleShellStateStore.FaultInjectorForTesting = null;
                releaseSave.SetResult();
                await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));
                await saveTask.WaitAsync(TimeSpan.FromSeconds(5));

                var state = await ReadShellStateAsync(statePath);
                Assert.True(state.WorkspaceHeadersOnLeft);
                Assert.True(window.ShellStateSaveAttemptCountForTesting >= 1);
            }
            finally
            {
                ZellijSampleShellStateStore.FaultInjectorForTesting = null;
                releaseSave.TrySetResult();
                if (!closed.Task.IsCompleted)
                {
                    window.Close();
                }
            }

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CloseBlocksShellMutationsWhileCloseTimeSaveIsPending()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "close-mutation-block-state.json");
        var saveBlocked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSave = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var blockedOnce = false;

        await _session.Dispatch(async () =>
        {
            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath));
            StubSeededPaneLifecycle(window);
            window.Closed += (_, _) => closed.SetResult();
            ZellijSampleShellStateStore.FaultInjectorForTesting = point =>
            {
                if (point == ZellijSampleShellStateStoreFaultPoint.BeforeMoveNewTarget && !blockedOnce)
                {
                    blockedOnce = true;
                    saveBlocked.SetResult();
                    releaseSave.Task.GetAwaiter().GetResult();
                }
            };

            try
            {
                window.Show();
                await WaitForDefaultStartupAsync(window);
                window.ToggleWorkspaceHeaderPlacement();
                Assert.True(window.WorkspaceHeadersOnLeft);

                window.Close();
                await saveBlocked.Task.WaitAsync(TimeSpan.FromSeconds(5));

                window.ToggleWorkspaceHeaderPlacement();
                window.SelectTab(1);
                Assert.True(window.WorkspaceHeadersOnLeft);
                Assert.Equal("tab-a", window.ActiveTab.Id);
                Assert.Contains("blocked because sample host shutdown has started", window.StatusText, StringComparison.Ordinal);
                Assert.False(closed.Task.IsCompleted);

                ZellijSampleShellStateStore.FaultInjectorForTesting = null;
                releaseSave.SetResult();
                await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));

                var state = await ReadShellStateAsync(statePath);
                Assert.True(state.WorkspaceHeadersOnLeft);
                Assert.Equal("tab-a", state.ActiveTabId);
            }
            finally
            {
                ZellijSampleShellStateStore.FaultInjectorForTesting = null;
                releaseSave.TrySetResult();
                if (!closed.Task.IsCompleted)
                {
                    window.Close();
                }
            }

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CloseBlocksStackedSubTabSelectionWhileCloseTimeSaveIsPending()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "close-stacked-mutation-block-state.json");
        var saveBlocked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSave = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var blockedOnce = false;

        await _session.Dispatch(async () =>
        {
            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath));
            StubSeededPaneLifecycle(window);
            window.Closed += (_, _) => closed.SetResult();
            ZellijSampleShellStateStore.FaultInjectorForTesting = point =>
            {
                if (point == ZellijSampleShellStateStoreFaultPoint.BeforeMoveNewTarget && !blockedOnce)
                {
                    blockedOnce = true;
                    saveBlocked.SetResult();
                    releaseSave.Task.GetAwaiter().GetResult();
                }
            };

            try
            {
                window.Show();
                await WaitForDefaultStartupAsync(window);
                window.SelectLayout("stacked");
                await WaitForRenderHydrationAsync(window);
                Assert.Equal("a-2", window.Tabs[0].SelectedStackedPaneIds["stacked:slot.2"]);

                window.Close();
                await saveBlocked.Task.WaitAsync(TimeSpan.FromSeconds(5));

                FindButton(window, "Select stacked pane Planner").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                Assert.Equal("a-2", window.Tabs[0].SelectedStackedPaneIds["stacked:slot.2"]);
                Assert.Contains("blocked because sample host shutdown has started", window.StatusText, StringComparison.Ordinal);
                Assert.False(closed.Task.IsCompleted);

                ZellijSampleShellStateStore.FaultInjectorForTesting = null;
                releaseSave.SetResult();
                await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));

                var state = await ReadShellStateAsync(statePath);
                Assert.Equal("a-2", state.Tabs[0].SelectedStackedPaneIds["stacked:slot.2"]);
            }
            finally
            {
                ZellijSampleShellStateStore.FaultInjectorForTesting = null;
                releaseSave.TrySetResult();
                if (!closed.Task.IsCompleted)
                {
                    window.Close();
                }
            }

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StartupCleansOnlyStaleSampleOwnedTempFilesUnderLock()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "shell-state.json");
        var staleTemp = Path.Combine(stateDirectory.Path, ".shell-state.json.stale.tmp");
        var freshTemp = Path.Combine(stateDirectory.Path, ".shell-state.json.fresh.tmp");
        await File.WriteAllTextAsync(staleTemp, "stale");
        await File.WriteAllTextAsync(freshTemp, "fresh");
        File.SetLastWriteTimeUtc(staleTemp, DateTime.UtcNow.AddHours(-8));
        File.SetLastWriteTimeUtc(freshTemp, DateTime.UtcNow);

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath));

            Assert.False(File.Exists(staleTemp));
            Assert.True(File.Exists(freshTemp));

            window.Close();
            await Task.CompletedTask;
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SecondInstanceSuppressesShellStateWritesWhenLockIsHeld()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "locked-state.json");

        await _session.Dispatch(async () =>
        {
            var first = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath));
            first.SaveShellStateForTesting(statePath);
            var second = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath));

            second.ToggleWorkspaceHeaderPlacement();
            await second.FlushShellStateAutosaveForTestingAsync();

            var state = await ReadShellStateAsync(statePath);
            Assert.False(state.WorkspaceHeadersOnLeft);
            Assert.Equal(0, second.ShellStateSaveAttemptCountForTesting);
            Assert.Contains("suppressed", second.StatusText, StringComparison.OrdinalIgnoreCase);

            first.Close();
            second.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ResetShellStateDoesNotMoveOrOverwriteStateWhenLockIsHeld()
    {
        using var oldWorkspace = TemporaryDirectory.Create();
        using var freshWorkspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "locked-reset-state.json");

        await _session.Dispatch(async () =>
        {
            var first = new MainWindow(new ZellijSampleHostSettings(oldWorkspace.Path, statePath));
            first.Tabs[0].Panes[0].Control.Session = new ZellijTestSession("ses-locked-reset");
            first.SaveShellStateForTesting(statePath);
            var originalJson = await File.ReadAllTextAsync(statePath);

            var second = new MainWindow(new ZellijSampleHostSettings(
                freshWorkspace.Path,
                statePath,
                RecoverShellState: false,
                ResetShellState: true));

            Assert.Equal(originalJson, await File.ReadAllTextAsync(statePath));
            Assert.False(Directory.Exists(Path.Combine(stateDirectory.Path, "reset")));
            Assert.Contains("lock could not be acquired", second.StatusText, StringComparison.OrdinalIgnoreCase);
            Assert.Single(second.ModalMessagesForTesting);

            first.Close();
            second.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CorruptShellStateDoesNotQuarantineOrOverwriteStateWhenLockIsHeld()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "locked-corrupt-state.json");
        await File.WriteAllTextAsync(statePath, "not-json");

        await _session.Dispatch(async () =>
        {
            var first = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath));
            var second = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));

            Assert.True(File.Exists(statePath));
            Assert.Equal("not-json", await File.ReadAllTextAsync(statePath));
            Assert.False(Directory.Exists(Path.Combine(stateDirectory.Path, "corruption")));
            Assert.Contains("lock could not be acquired", second.StatusText, StringComparison.OrdinalIgnoreCase);
            Assert.Single(second.ModalMessagesForTesting);

            first.Close();
            second.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StoreFailureAfterTempFlushPreservesPreviousTarget()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "store-failure-state.json");
        var original = CreateSinglePaneState(workspace.Path, headersOnLeft: false);
        var replacement = CreateSinglePaneState(workspace.Path, headersOnLeft: true);
        ZellijSampleShellStateStore.Save(statePath, original);
        ZellijSampleShellStateStore.FaultInjectorForTesting = point =>
        {
            if (point == ZellijSampleShellStateStoreFaultPoint.AfterTempFileFlushed)
            {
                throw new IOException("injected temp failure");
            }
        };

        try
        {
            Assert.Throws<IOException>(() => ZellijSampleShellStateStore.Save(statePath, replacement));
        }
        finally
        {
            ZellijSampleShellStateStore.FaultInjectorForTesting = null;
        }

        var state = await ReadShellStateAsync(statePath);
        Assert.False(state.WorkspaceHeadersOnLeft);
        Assert.Empty(Directory.EnumerateFiles(stateDirectory.Path, ".store-failure-state.json.*.tmp"));
    }

    [Fact]
    public async Task ShellStatePersistenceRecoversExactPaneSessionBindingsConservatively()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "zellij-shell-state.json");

        await _session.Dispatch(async () =>
        {
            var layoutProbe = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            layoutProbe.SelectLayout("stacked");
            var stackedGroupId = FindStackGroupIdContainingPane(layoutProbe.CurrentArrangement.Root, layoutProbe.Tabs[0].Panes[2].Id);
            layoutProbe.Close();

            ZellijSampleShellStateStore.Save(statePath, new ZellijSampleShellState(
                ZellijSampleShellState.CurrentSchemaVersion,
                "tab-a",
                WorkspaceHeadersOnLeft: true,
                NextWorkspaceOrdinal: 3,
                [
                    new ZellijSampleShellTabState(
                        "tab-a",
                        "Workspace A",
                        workspace.Path,
                        "stacked",
                        2,
                        new Dictionary<string, string> { [stackedGroupId] = "a-3" },
                        [
                            new ZellijSampleShellPaneState("a-1", "Operator", null, "ses-restored-primary"),
                            new ZellijSampleShellPaneState("a-2", "Reviewer", null, null),
                            new ZellijSampleShellPaneState("a-3", "Planner", null, null),
                            new ZellijSampleShellPaneState("a-4", "Verifier", null, null),
                            new ZellijSampleShellPaneState("a-5", "Notes", null, null),
                        ]),
                    new ZellijSampleShellTabState(
                        "tab-b",
                        "Workspace B",
                        workspace.Path,
                        "test1",
                        2,
                        new Dictionary<string, string>(),
                        [
                            new ZellijSampleShellPaneState("b-1", "Primary", null, null),
                            new ZellijSampleShellPaneState("b-2", "Parallel", null, null),
                            new ZellijSampleShellPaneState("b-3", "Follow-up", null, null),
                        ]),
                ]));

            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            var startupConfigurations = new Dictionary<string, OpenCodeRuntimeConfiguration>();
            StubSeededPaneLifecycle(recovered, startOverride: (pane, control, _) =>
            {
                startupConfigurations[pane.Id] = control.RuntimeConfiguration!;
                return Task.CompletedTask;
            });

            Assert.Equal("tab-a", recovered.ActiveTab.Id);
            Assert.True(recovered.WorkspaceHeadersOnLeft);
            Assert.Equal("ses-restored-primary", recovered.Tabs[0].Panes[0].RestoredSessionId);
            Assert.Equal("a-3", recovered.Tabs[0].SelectedStackedPaneIds[stackedGroupId]);

            recovered.SaveShellStateForTesting(statePath);
            var quickCloseState = JsonSerializer.Deserialize<ZellijSampleShellState>(
                await File.ReadAllTextAsync(statePath),
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Assert.NotNull(quickCloseState);
            Assert.Equal("ses-restored-primary", quickCloseState!.Tabs[0].Panes[0].ExistingSessionId);

            recovered.Show();
            await WaitForDefaultStartupAsync(recovered);

            Assert.Equal("ses-restored-primary", startupConfigurations["a-1"].ExistingSessionId);
            Assert.False(startupConfigurations["a-1"].RestoreLatestAutosaveOnStart);
            Assert.Null(startupConfigurations["a-2"].ExistingSessionId);
            Assert.False(startupConfigurations["a-2"].RestoreLatestAutosaveOnStart);
            recovered.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ShellStateRecoveryConfiguresPaneRuntimePersistenceWithoutLatestAutosaveRestore()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "runtime-persistence-state.json");
        var paneDefault = new OpenCodeModelSelection("pane-provider", "pane-model");
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-a",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 3,
            [
                new ZellijSampleShellTabState(
                    "tab-a",
                    "Recovered A",
                    workspace.Path,
                    "test1",
                    3,
                    new Dictionary<string, string>(),
                    [
                        new ZellijSampleShellPaneState("a-1", "Exact", null, "ses-exact") { PreferredModel = paneDefault },
                        new ZellijSampleShellPaneState("a-2", "Fresh", null, null) { PreferredModel = paneDefault },
                    ])
                {
                    WorkspaceDefaultModel = paneDefault,
                },
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await _session.Dispatch(async () =>
        {
            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            var startedPanes = new Dictionary<string, (string? StorageRoot, OpenCodePersistenceOptions PersistenceOptions, OpenCodeRuntimeConfiguration Configuration)>(StringComparer.Ordinal);
            StubSeededPaneLifecycle(recovered, startOverride: (pane, control, _) =>
            {
                startedPanes[pane.Id] = (control.StorageRoot, control.PersistenceOptions, control.RuntimeConfiguration!);
                return Task.CompletedTask;
            });

            recovered.Show();
            await WaitForDefaultStartupAsync(recovered);

            var expectedStorageRoot = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(statePath))!, "runtime-storage");
            AssertPaneRuntimePersistence(startedPanes["a-1"], expectedStorageRoot);
            AssertPaneRuntimePersistence(startedPanes["a-2"], expectedStorageRoot);
            Assert.Equal("ses-exact", startedPanes["a-1"].Configuration.ExistingSessionId);
            Assert.Null(startedPanes["a-2"].Configuration.ExistingSessionId);
            Assert.False(startedPanes["a-1"].Configuration.RestoreLatestAutosaveOnStart);
            Assert.False(startedPanes["a-2"].Configuration.RestoreLatestAutosaveOnStart);

            recovered.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ShellStateWithoutModelDefaultsLoadsWithoutQuarantine()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "schema-one-state.json");
        await File.WriteAllTextAsync(statePath,
            $$"""
            {
              "schemaVersion": 1,
              "activeTabId": "tab-a",
              "workspaceHeadersOnLeft": false,
              "nextWorkspaceOrdinal": 3,
              "tabs": [
                {
                  "id": "tab-a",
                  "title": "Recovered A",
                  "workspacePath": {{JsonSerializer.Serialize(workspace.Path)}},
                  "selectedLayoutName": "test1",
                  "nextPaneOrdinal": 2,
                  "selectedStackedPaneIds": {},
                  "panes": [
                    {
                      "id": "a-1",
                      "title": "Operator",
                      "workspaceOverride": null,
                      "existingSessionId": "ses-a"
                    }
                  ]
                }
              ]
            }
            """);

        await _session.Dispatch(() =>
        {
            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));

            Assert.Empty(recovered.ModalMessagesForTesting);
            Assert.True(File.Exists(statePath));
            Assert.Equal("Recovered A", recovered.ActiveTab.Title);
            Assert.Equal("ses-a", recovered.Tabs[0].Panes[0].RestoredSessionId);
            Assert.Null(recovered.Tabs[0].WorkspaceDefaultModel);
            Assert.Null(recovered.Tabs[0].Panes[0].PreferredModel);
            Assert.Null(recovered.Tabs[0].Panes[0].SessionRunTarget);

            recovered.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MalformedWorkspaceDefaultMetadataIsDroppedWithoutQuarantiningValidShellState()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "bad-default-state.json");
        await File.WriteAllTextAsync(statePath,
            $$"""
            {
              "schemaVersion": 1,
              "activeTabId": "tab-a",
              "workspaceHeadersOnLeft": true,
              "nextWorkspaceOrdinal": 3,
              "tabs": [
                {
                  "id": "tab-a",
                  "title": "Recovered A",
                  "workspacePath": {{JsonSerializer.Serialize(workspace.Path)}},
                  "selectedLayoutName": "test1",
                  "nextPaneOrdinal": 2,
                  "selectedStackedPaneIds": {},
                  "workspaceDefaultModel": 42,
                  "panes": [
                    {
                      "id": "a-1",
                      "title": "Operator",
                      "workspaceOverride": null,
                      "existingSessionId": null,
                      "preferredModel": { "providerId": " ", "modelId": "gpt-test", "variant": 5 },
                      "sessionRunTarget": { "providerId": "provider-restored", "modelId": " ", "variant": 5 }
                    }
                  ]
                }
              ]
            }
            """);

        await _session.Dispatch(() =>
        {
            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));

            Assert.Empty(recovered.ModalMessagesForTesting);
            Assert.True(File.Exists(statePath));
            Assert.False(Directory.Exists(Path.Combine(stateDirectory.Path, "corruption")));
            Assert.True(recovered.WorkspaceHeadersOnLeft);
            Assert.Null(recovered.Tabs[0].WorkspaceDefaultModel);
            Assert.Null(recovered.Tabs[0].Panes[0].PreferredModel);
            Assert.Null(recovered.Tabs[0].Panes[0].SessionRunTarget);

            recovered.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ShellStatePersistsSessionRunTargetSeparatelyFromWorkspaceDefaults()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "session-target-state.json");
        var workspaceDefault = new OpenCodeModelSelection("workspace-provider", "workspace-model", "high");
        var paneDefault = new OpenCodeModelSelection("pane-provider", "pane-model", "medium");
        var currentTarget = new OpenCodeModelSelection("current-provider", "current-model", "low");

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath));
            var pane = window.Tabs[0].Panes[0];
            window.Tabs[0].WorkspaceDefaultModel = workspaceDefault;
            pane.PreferredModel = paneDefault;
            pane.Control.Session = new ZellijTestSession("ses-current", CreateCapabilities(currentTarget, "current-agent"));

            window.SaveShellStateForTesting(statePath);

            var state = JsonSerializer.Deserialize<ZellijSampleShellState>(
                await File.ReadAllTextAsync(statePath),
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Assert.NotNull(state);
            var savedPane = state!.Tabs[0].Panes[0];
            Assert.Equal("ses-current", savedPane.ExistingSessionId);
            Assert.Equal(workspaceDefault, state.Tabs[0].WorkspaceDefaultModel);
            Assert.Equal(paneDefault, savedPane.PreferredModel);
            Assert.Equal(new ZellijSampleRunTargetState("current-provider", "current-model", "low", "current-agent"), savedPane.SessionRunTarget);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ExactSessionRestoreUsesSessionRunTargetAndFreshPanesIgnoreIt()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "exact-session-target-state.json");
        var workspaceDefault = new OpenCodeModelSelection("workspace-provider", "workspace-model");
        var paneDefault = new OpenCodeModelSelection("pane-provider", "pane-model", "max");
        var sessionRunTarget = new ZellijSampleRunTargetState("session-provider", "session-model", "low", "session-agent");

        await _session.Dispatch(async () =>
        {
            var state = new ZellijSampleShellState(
                ZellijSampleShellState.CurrentSchemaVersion,
                "tab-a",
                WorkspaceHeadersOnLeft: false,
                NextWorkspaceOrdinal: 3,
                [
                    new ZellijSampleShellTabState(
                        "tab-a",
                        "Recovered A",
                        workspace.Path,
                        "test1",
                        3,
                        new Dictionary<string, string>(),
                        [
                            new ZellijSampleShellPaneState("a-1", "Exact", null, "ses-exact") { PreferredModel = paneDefault, SessionRunTarget = sessionRunTarget },
                            new ZellijSampleShellPaneState("a-2", "Fresh", null, null) { PreferredModel = paneDefault, SessionRunTarget = sessionRunTarget },
                        ])
                    {
                        WorkspaceDefaultModel = workspaceDefault,
                    },
                ]);
            await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true))
            {
                ModelCatalogLoaderForTesting = (_, _) => Task.FromResult(CreateCapabilities(paneDefault, [paneDefault, workspaceDefault])),
            };
            var configurations = new Dictionary<string, OpenCodeRuntimeConfiguration>(StringComparer.Ordinal);
            StubSeededPaneLifecycle(recovered, startOverride: (pane, control, _) =>
            {
                configurations[pane.Id] = control.RuntimeConfiguration!;
                return Task.CompletedTask;
            });

            recovered.Show();
            await WaitForDefaultStartupAsync(recovered);

            Assert.Equal("ses-exact", configurations["a-1"].ExistingSessionId);
            Assert.Equal(new OpenCodeModelSelection("session-provider", "session-model", "low"), configurations["a-1"].PreferredModel);
            Assert.Equal("session-agent", configurations["a-1"].PreferredAgent);
            Assert.Null(recovered.Tabs[0].Panes[1].SessionRunTarget);
            Assert.Null(configurations["a-2"].ExistingSessionId);
            Assert.Equal(new OpenCodeModelSelection("pane-provider", "pane-model", "max"), configurations["a-2"].PreferredModel);
            Assert.Null(configurations["a-2"].PreferredAgent);

            recovered.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ShellStateDropsManualWslTargetToLocalAndDropsExactSession()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "stale-manual-wsl-target-state.json");
        var preferredModel = new OpenCodeModelSelection("provider", "model");
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-a",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 2,
            [
                new ZellijSampleShellTabState(
                    "tab-a",
                    "Recovered stale WSL",
                    workspace.Path,
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [
                        new ZellijSampleShellPaneState("a-1", "Operator", null, "ses-stale-manual-wsl")
                        {
                            PreferredModel = preferredModel,
                            SessionRunTarget = new ZellijSampleRunTargetState("provider", "model"),
                            SessionBinding = new ZellijSampleSessionBindingState(
                                ZellijSampleWorkspaceTargetKind.WslDistro,
                                "Ubuntu",
                                "/home/operator/repo",
                                "http://localhost:4096/"),
                        },
                    ])
                {
                    WorkspaceDefaultModel = preferredModel,
                    WorkspaceTarget = new ZellijSampleWorkspaceTargetState(
                        ZellijSampleWorkspaceTargetKind.WslDistro,
                        "Ubuntu",
                        "http://localhost:4096/",
                        "/home/operator/repo"),
                },
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await _session.Dispatch(async () =>
        {
            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            var configurations = new Dictionary<string, OpenCodeRuntimeConfiguration>(StringComparer.Ordinal);
            StubSeededPaneLifecycle(recovered, startOverride: (pane, control, _) =>
            {
                configurations[pane.Id] = control.RuntimeConfiguration!;
                return Task.CompletedTask;
            });

            Assert.Equal(ZellijSampleWorkspaceTargetKind.LocalCurrentRid, recovered.Tabs[0].Workspace.TargetKind);
            Assert.Null(recovered.Tabs[0].Workspace.ServerEndpoint);
            Assert.Null(recovered.Tabs[0].Panes[0].RestoredSessionId);
            Assert.Null(recovered.Tabs[0].Panes[0].SessionRunTarget);
            Assert.Null(recovered.Tabs[0].Panes[0].RestoredSessionBinding);

            recovered.Show();
            await WaitForDefaultStartupAsync(recovered);

            var configuration = configurations["a-1"];
            Assert.Equal(Path.GetFullPath(workspace.Path), configuration.WorkspacePath);
            Assert.Null(configuration.ServerEndpoint);
            Assert.Null(configuration.ServerWorkspacePath);
            Assert.Null(configuration.ExecutionTarget);
            Assert.Null(configuration.ExistingSessionId);

            var exported = recovered.ExportShellStateForTesting();
            Assert.Equal(ZellijSampleWorkspaceTargetKind.LocalCurrentRid, exported.Tabs[0].WorkspaceTarget?.Kind);
            Assert.Null(exported.Tabs[0].WorkspaceTarget?.Authority);
            Assert.Null(exported.Tabs[0].WorkspaceTarget?.EndpointUrl);
            Assert.Null(exported.Tabs[0].Panes[0].ExistingSessionId);
            Assert.Null(exported.Tabs[0].Panes[0].SessionBinding);

            recovered.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ShellStatePersistsManagedWslTargetWithoutEndpointOrSecrets()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "managed-wsl-target-state.json");
        var preferredModel = new OpenCodeModelSelection("provider", "model");
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-a",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 2,
            [
                new ZellijSampleShellTabState(
                    "tab-a",
                    "Managed WSL",
                    @"\\wsl.localhost\Ubuntu\home\operator\repo",
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [new ZellijSampleShellPaneState("a-1", "Operator", null, null) { PreferredModel = preferredModel }])
                {
                    WorkspaceDefaultModel = preferredModel,
                    WorkspaceTarget = new ZellijSampleWorkspaceTargetState(
                        ZellijSampleWorkspaceTargetKind.WslDistro,
                        "Ubuntu",
                        EndpointUrl: null,
                        ServerPath: "/home/operator/repo",
                        AcquisitionKind: OpenCodeRuntimeAcquisitionKind.ManagedWsl),
                },
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await _session.Dispatch(async () =>
        {
            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            var configurations = new Dictionary<string, OpenCodeRuntimeConfiguration>(StringComparer.Ordinal);
            StubSeededPaneLifecycle(recovered, startOverride: (pane, control, _) =>
            {
                configurations[pane.Id] = control.RuntimeConfiguration!;
                return Task.CompletedTask;
            });

            recovered.Show();
            await WaitForDefaultStartupAsync(recovered);

            var configuration = configurations["a-1"];
            Assert.Equal(OpenCodeRuntimeAcquisitionKind.ManagedWsl, configuration.AcquisitionKind);
            Assert.Null(configuration.PrivateSidecarStateRoot);
            Assert.Null(configuration.ServerEndpoint);
            Assert.Null(configuration.ServerWorkspacePath);
            Assert.Equal(OpenCodeRuntimeTargetKind.WslDistro, configuration.ExecutionTarget?.Kind);
            Assert.Equal("Ubuntu", configuration.ExecutionTarget?.Authority);
            Assert.Equal("/home/operator/repo", configuration.ExecutionTarget?.WorkspacePath);

            var exported = recovered.ExportShellStateForTesting();
            Assert.Equal(OpenCodeRuntimeAcquisitionKind.ManagedWsl, exported.Tabs[0].WorkspaceTarget?.AcquisitionKind);
            Assert.Null(exported.Tabs[0].WorkspaceTarget?.EndpointUrl);
            Assert.DoesNotContain("password", JsonSerializer.Serialize(exported, new JsonSerializerOptions(JsonSerializerDefaults.Web)), StringComparison.OrdinalIgnoreCase);

            recovered.Tabs[0].Panes[0].Control.Session = new ZellijTestSession("ses-managed-wsl");
            var sessionState = recovered.ExportShellStateForTesting();
            Assert.Equal(OpenCodeRuntimeAcquisitionKind.ManagedWsl, sessionState.Tabs[0].Panes[0].SessionBinding?.AcquisitionKind);
            Assert.Null(sessionState.Tabs[0].Panes[0].SessionBinding?.EndpointUrl);

            recovered.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StartupCatalogLoadsManagedWslDefaultFromManagedWslTargetCatalog()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "mixed-target-default-state.json");
        var catalogModel = new OpenCodeModelSelection("provider", "local-model");
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-local",
            "tab-local",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 3,
            [
                new ZellijSampleShellTabState(
                    "tab-local",
                    "Local",
                    workspace.Path,
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [new ZellijSampleShellPaneState("local-1", "Operator", null, null)]),
                new ZellijSampleShellTabState(
                    "tab-wsl",
                    "Managed WSL",
                    @"\\wsl.localhost\Ubuntu\home\operator\repo",
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [new ZellijSampleShellPaneState("wsl-1", "Operator", null, null)])
                {
                    WorkspaceTarget = new ZellijSampleWorkspaceTargetState(
                        ZellijSampleWorkspaceTargetKind.WslDistro,
                        "Ubuntu",
                        EndpointUrl: null,
                        ServerPath: "/home/operator/repo",
                        AcquisitionKind: OpenCodeRuntimeAcquisitionKind.ManagedWsl),
                },
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await _session.Dispatch(async () =>
        {
            var startAttempts = 0;
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true))
            {
                ModelCatalogLoaderForTesting = (configuration, _) => Task.FromResult(CreateCapabilities(
                    configuration.AcquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl
                        ? new OpenCodeModelSelection("provider", "wsl-model")
                        : catalogModel)),
            };
            StubSeededPaneLifecycle(window, startOverride: (_, _, _) =>
            {
                startAttempts++;
                return Task.CompletedTask;
            });

            window.Show();
            await WaitForDefaultStartupAsync(window);

            var local = window.Tabs.Single(tab => tab.Id == "tab-local");
            var wsl = window.Tabs.Single(tab => tab.Id == "tab-wsl");
            var wslPane = Assert.Single(wsl.Panes);
            Assert.Equal(catalogModel, local.WorkspaceDefaultModel);
            Assert.Equal(catalogModel, local.Panes[0].PreferredModel);
            Assert.Equal(new OpenCodeModelSelection("provider", "wsl-model"), wsl.WorkspaceDefaultModel);
            Assert.Equal(new OpenCodeModelSelection("provider", "wsl-model"), wslPane.PreferredModel);
            Assert.False(wslPane.StartupFailed);
            Assert.Equal(2, startAttempts);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FreshPaneStartupResolvesPersistedPreferredModelAgainstTargetCatalogBeforeStart()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "stale-fresh-preferred-model-state.json");
        var staleSelection = new OpenCodeModelSelection("provider", "local-model", "thinking");
        var targetDefault = new OpenCodeModelSelection("provider", "wsl-default");
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-wsl",
            "tab-wsl",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 2,
            [
                new ZellijSampleShellTabState(
                    "tab-wsl",
                    "Managed WSL",
                    @"\\wsl.localhost\Ubuntu\home\operator\repo",
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [new ZellijSampleShellPaneState("wsl-1", "Operator", null, null) { PreferredModel = staleSelection }])
                {
                    WorkspaceDefaultModel = staleSelection,
                    WorkspaceTarget = new ZellijSampleWorkspaceTargetState(
                        ZellijSampleWorkspaceTargetKind.WslDistro,
                        "Ubuntu",
                        EndpointUrl: null,
                        ServerPath: "/home/operator/repo",
                        AcquisitionKind: OpenCodeRuntimeAcquisitionKind.ManagedWsl),
                },
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await _session.Dispatch(async () =>
        {
            var configurations = new Dictionary<string, OpenCodeRuntimeConfiguration>(StringComparer.Ordinal);
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true))
            {
                ModelCatalogLoaderForTesting = (_, _) => Task.FromResult(CreateCapabilities(targetDefault)),
            };
            StubSeededPaneLifecycle(window, startOverride: (pane, control, _) =>
            {
                configurations[pane.Id] = control.RuntimeConfiguration!;
                return Task.CompletedTask;
            });

            window.Show();
            await WaitForDefaultStartupAsync(window);

            Assert.Equal(targetDefault, window.Tabs[0].WorkspaceDefaultModel);
            Assert.Equal(targetDefault, window.Tabs[0].Panes[0].PreferredModel);
            Assert.Equal(targetDefault, configurations["wsl-1"].PreferredModel);
            Assert.NotEqual(staleSelection, configurations["wsl-1"].PreferredModel);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StartupCatalogSharesSameManagedWslDistroAndSeparatesDifferentDistros()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "target-catalog-sharing-state.json");
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-local",
            "tab-local",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 5,
            [
                CreateSinglePaneTabState("tab-local", "Local", workspace.Path, null),
                CreateSinglePaneTabState("tab-ubuntu-a", "Ubuntu A", @"\\wsl.localhost\Ubuntu\home\operator\repo-a", new ZellijSampleWorkspaceTargetState(
                    ZellijSampleWorkspaceTargetKind.WslDistro,
                    "Ubuntu",
                    EndpointUrl: null,
                    ServerPath: "/home/operator/repo-a",
                    AcquisitionKind: OpenCodeRuntimeAcquisitionKind.ManagedWsl)),
                CreateSinglePaneTabState("tab-ubuntu-b", "Ubuntu B", @"\\wsl.localhost\Ubuntu\home\operator\repo-b", new ZellijSampleWorkspaceTargetState(
                    ZellijSampleWorkspaceTargetKind.WslDistro,
                    "Ubuntu",
                    EndpointUrl: null,
                    ServerPath: "/home/operator/repo-b",
                    AcquisitionKind: OpenCodeRuntimeAcquisitionKind.ManagedWsl)),
                CreateSinglePaneTabState("tab-ubuntu-24", "Ubuntu 24", @"\\wsl.localhost\Ubuntu-24.04\home\operator\repo", new ZellijSampleWorkspaceTargetState(
                    ZellijSampleWorkspaceTargetKind.WslDistro,
                    "Ubuntu-24.04",
                    EndpointUrl: null,
                    ServerPath: "/home/operator/repo",
                    AcquisitionKind: OpenCodeRuntimeAcquisitionKind.ManagedWsl)),
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await _session.Dispatch(async () =>
        {
            var loadCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true))
            {
                ModelCatalogLoaderForTesting = (configuration, _) =>
                {
                    var key = configuration.ExecutionTarget?.Authority ?? "local";
                    loadCounts[key] = loadCounts.GetValueOrDefault(key) + 1;
                    return Task.FromResult(CreateCapabilities(new OpenCodeModelSelection("provider", $"{key}-model")));
                },
            };
            StubSeededPaneLifecycle(window);

            window.Show();
            await WaitForDefaultStartupAsync(window);

            Assert.Equal(1, loadCounts["local"]);
            Assert.Equal(1, loadCounts["Ubuntu"]);
            Assert.Equal(1, loadCounts["Ubuntu-24.04"]);
            Assert.Equal(new OpenCodeModelSelection("provider", "Ubuntu-model"), window.Tabs.Single(tab => tab.Id == "tab-ubuntu-a").WorkspaceDefaultModel);
            Assert.Equal(new OpenCodeModelSelection("provider", "Ubuntu-model"), window.Tabs.Single(tab => tab.Id == "tab-ubuntu-b").WorkspaceDefaultModel);
            Assert.Equal(new OpenCodeModelSelection("provider", "Ubuntu-24.04-model"), window.Tabs.Single(tab => tab.Id == "tab-ubuntu-24").WorkspaceDefaultModel);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PaneWorkspaceTargetChangeFallsBackToTargetDefaultWhenOldVariantIsMissing()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var oldSelection = new OpenCodeModelSelection("provider", "shared-model", "thinking");
            var targetDefault = new OpenCodeModelSelection("provider", "wsl-default");
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path))
            {
                ModelCatalogLoaderForTesting = (_, _) => Task.FromResult(CreateCapabilities(
                    targetDefault,
                    [targetDefault, new OpenCodeModelSelection("provider", "shared-model")])),
            };
            var pane = window.Tabs[0].Panes[0];
            pane.PreferredModel = oldSelection;
            pane.StartupFailed = true;
            pane.StartupFailureKind = ZellijSampleStartupFailureKind.ConfigurationBlocked;
            StubPaneLifecycle(pane);

            var managedWslWorkspace = new ZellijSampleWorkspaceReference(
                ZellijSampleWorkspaceTargetKind.WslDistro,
                "Ubuntu",
                "/home/operator/repo",
                "/home/operator/repo",
                null,
                OpenCodeRuntimeAcquisitionKind.ManagedWsl);

            Assert.True(await window.ChangePaneWorkspaceAsync(pane, managedWslWorkspace));

            Assert.False(pane.IsStarted);
            Assert.Equal(targetDefault, pane.PreferredModel);
            Assert.Equal(targetDefault, pane.Control.RuntimeConfiguration!.PreferredModel);
            Assert.False(pane.StartupFailed);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task InactivePaneRetargetIgnoresStaleCatalogCompletionAfterNewerRetarget()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var modelA = new OpenCodeModelSelection("provider", "target-a-model");
            var modelB = new OpenCodeModelSelection("provider", "target-b-model");
            var targetAEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseTargetA = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path))
            {
                ModelCatalogLoaderForTesting = async (configuration, _) =>
                {
                    var authority = configuration.ExecutionTarget?.Authority;
                    if (string.Equals(authority, "Ubuntu-A", StringComparison.Ordinal))
                    {
                        targetAEntered.SetResult();
                        await releaseTargetA.Task.ConfigureAwait(false);
                        return CreateCapabilities(modelA);
                    }

                    return string.Equals(authority, "Ubuntu-B", StringComparison.Ordinal)
                        ? CreateCapabilities(modelB)
                        : CreateCapabilities(new OpenCodeModelSelection("provider", "local-model"));
                },
            };
            var pane = window.Tabs[0].Panes[0];
            pane.PreferredModel = new OpenCodeModelSelection("provider", "old-model", "thinking");
            pane.StartupFailed = true;
            pane.StartupFailureKind = ZellijSampleStartupFailureKind.ConfigurationBlocked;

            var targetA = new ZellijSampleWorkspaceReference(
                ZellijSampleWorkspaceTargetKind.WslDistro,
                "Ubuntu-A",
                @"\\wsl.localhost\Ubuntu-A\home\operator\repo-a",
                "/home/operator/repo-a",
                null,
                OpenCodeRuntimeAcquisitionKind.ManagedWsl);
            var targetB = new ZellijSampleWorkspaceReference(
                ZellijSampleWorkspaceTargetKind.WslDistro,
                "Ubuntu-B",
                @"\\wsl.localhost\Ubuntu-B\home\operator\repo-b",
                "/home/operator/repo-b",
                null,
                OpenCodeRuntimeAcquisitionKind.ManagedWsl);

            var targetATask = window.ChangePaneWorkspaceAsync(pane, targetA);
            await targetAEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));

            Assert.True(pane.IsOperationInProgress);
            Assert.Equal("Ubuntu-A", pane.WorkspaceOverrideReference?.Authority);

            var targetBTask = window.ChangePaneWorkspaceAsync(pane, targetB);

            Assert.True(await targetBTask.WaitAsync(TimeSpan.FromSeconds(2)));
            Assert.False(pane.IsOperationInProgress);
            Assert.Equal("Ubuntu-B", pane.WorkspaceOverrideReference?.Authority);
            Assert.Equal(modelB, pane.PreferredModel);
            Assert.Equal(modelB, pane.Control.RuntimeConfiguration!.PreferredModel);
            Assert.Equal("Ubuntu-B", pane.Control.RuntimeConfiguration.ExecutionTarget?.Authority);
            Assert.Equal("/home/operator/repo-b", pane.Control.RuntimeConfiguration.ExecutionTarget?.WorkspacePath);
            Assert.Equal(targetB.DisplayPath, pane.AppliedWorkspacePath);
            Assert.Equal(targetB, pane.AppliedWorkspace);
            Assert.False(pane.StartupFailed);
            Assert.Contains("Ubuntu-B", window.StatusText, StringComparison.Ordinal);

            releaseTargetA.SetResult();

            Assert.False(await targetATask.WaitAsync(TimeSpan.FromSeconds(2)));
            Assert.False(pane.IsOperationInProgress);
            Assert.Equal("Ubuntu-B", pane.WorkspaceOverrideReference?.Authority);
            Assert.Equal(modelB, pane.PreferredModel);
            Assert.Equal(modelB, pane.Control.RuntimeConfiguration!.PreferredModel);
            Assert.Equal("Ubuntu-B", pane.Control.RuntimeConfiguration.ExecutionTarget?.Authority);
            Assert.Equal("/home/operator/repo-b", pane.Control.RuntimeConfiguration.ExecutionTarget?.WorkspacePath);
            Assert.Equal(targetB.DisplayPath, pane.AppliedWorkspacePath);
            Assert.Equal(targetB, pane.AppliedWorkspace);
            Assert.False(pane.StartupFailed);
            Assert.Contains("Ubuntu-B", window.StatusText, StringComparison.Ordinal);
            Assert.DoesNotContain("Ubuntu-A", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StartedPaneWorkspaceSwitchIgnoresStaleCatalogCompletionAfterNewerRetarget()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var modelA = new OpenCodeModelSelection("provider", "target-a-model");
            var modelB = new OpenCodeModelSelection("provider", "target-b-model");
            var targetAEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseTargetA = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var startedConfigurations = new List<OpenCodeRuntimeConfiguration>();
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path))
            {
                ModelCatalogLoaderForTesting = async (configuration, _) =>
                {
                    var authority = configuration.ExecutionTarget?.Authority;
                    if (string.Equals(authority, "Ubuntu-A", StringComparison.Ordinal))
                    {
                        targetAEntered.SetResult();
                        await releaseTargetA.Task.ConfigureAwait(false);
                        return CreateCapabilities(modelA);
                    }

                    return string.Equals(authority, "Ubuntu-B", StringComparison.Ordinal)
                        ? CreateCapabilities(modelB)
                        : CreateCapabilities(new OpenCodeModelSelection("provider", "local-model"));
                },
            };
            var pane = window.Tabs[0].Panes[0];
            pane.IsStarted = true;
            pane.PreferredModel = new OpenCodeModelSelection("provider", "old-model", "thinking");
            StubPaneLifecycle(pane, startOverride: (_, control, _) =>
            {
                startedConfigurations.Add(control.RuntimeConfiguration!);
                return Task.CompletedTask;
            });

            var targetA = new ZellijSampleWorkspaceReference(
                ZellijSampleWorkspaceTargetKind.WslDistro,
                "Ubuntu-A",
                @"\\wsl.localhost\Ubuntu-A\home\operator\repo-a",
                "/home/operator/repo-a",
                null,
                OpenCodeRuntimeAcquisitionKind.ManagedWsl);
            var targetB = new ZellijSampleWorkspaceReference(
                ZellijSampleWorkspaceTargetKind.WslDistro,
                "Ubuntu-B",
                @"\\wsl.localhost\Ubuntu-B\home\operator\repo-b",
                "/home/operator/repo-b",
                null,
                OpenCodeRuntimeAcquisitionKind.ManagedWsl);

            try
            {
                var targetATask = window.ChangePaneWorkspaceAsync(pane, targetA);
                await targetAEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));

                Assert.True(pane.IsOperationInProgress);
                Assert.False(pane.IsStarted);
                Assert.Equal("Ubuntu-A", pane.WorkspaceOverrideReference?.Authority);

                var targetBTask = window.ChangePaneWorkspaceAsync(pane, targetB);

                Assert.True(await targetBTask.WaitAsync(TimeSpan.FromSeconds(2)));
                Assert.False(pane.IsOperationInProgress);
                Assert.False(pane.IsStarted);
                Assert.Empty(startedConfigurations);
                Assert.Equal("Ubuntu-B", pane.WorkspaceOverrideReference?.Authority);
                Assert.Equal(modelB, pane.PreferredModel);
                Assert.Equal(modelB, pane.Control.RuntimeConfiguration!.PreferredModel);
                Assert.Equal("Ubuntu-B", pane.Control.RuntimeConfiguration.ExecutionTarget?.Authority);
                Assert.Equal("/home/operator/repo-b", pane.Control.RuntimeConfiguration.ExecutionTarget?.WorkspacePath);
                Assert.Equal(targetB.DisplayPath, pane.AppliedWorkspacePath);
                Assert.Equal(targetB, pane.AppliedWorkspace);
                Assert.False(pane.StartupFailed);
                Assert.Contains("Ubuntu-B", window.StatusText, StringComparison.Ordinal);

                releaseTargetA.SetResult();

                Assert.False(await targetATask.WaitAsync(TimeSpan.FromSeconds(2)));
                Assert.False(pane.IsOperationInProgress);
                Assert.False(pane.IsStarted);
                Assert.Empty(startedConfigurations);
                Assert.Equal("Ubuntu-B", pane.WorkspaceOverrideReference?.Authority);
                Assert.Equal(modelB, pane.PreferredModel);
                Assert.Equal(modelB, pane.Control.RuntimeConfiguration!.PreferredModel);
                Assert.Equal("Ubuntu-B", pane.Control.RuntimeConfiguration.ExecutionTarget?.Authority);
                Assert.Equal("/home/operator/repo-b", pane.Control.RuntimeConfiguration.ExecutionTarget?.WorkspacePath);
                Assert.Equal(targetB.DisplayPath, pane.AppliedWorkspacePath);
                Assert.Equal(targetB, pane.AppliedWorkspace);
                Assert.False(pane.StartupFailed);
                Assert.Contains("Ubuntu-B", window.StatusText, StringComparison.Ordinal);
                Assert.DoesNotContain("Ubuntu-A", window.StatusText, StringComparison.Ordinal);
            }
            finally
            {
                releaseTargetA.TrySetResult();
                window.Close();
            }

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceTargetChangeIgnoresStalePaneOverrideCatalogCompletionAfterPaneRetarget()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "stale-workspace-change-pane-override-state.json");

        await _session.Dispatch(async () =>
        {
            var modelA = new OpenCodeModelSelection("provider", "target-a-model");
            var modelB = new OpenCodeModelSelection("provider", "target-b-model");
            var modelC = new OpenCodeModelSelection("provider", "target-c-model");
            var targetAEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseTargetA = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath))
            {
                ModelCatalogLoaderForTesting = async (configuration, _) =>
                {
                    var authority = configuration.ExecutionTarget?.Authority;
                    if (string.Equals(authority, "Ubuntu-A", StringComparison.Ordinal))
                    {
                        targetAEntered.SetResult();
                        await releaseTargetA.Task.ConfigureAwait(false);
                        return CreateCapabilities(modelA);
                    }

                    return string.Equals(authority, "Ubuntu-B", StringComparison.Ordinal)
                        ? CreateCapabilities(modelB)
                        : string.Equals(authority, "Ubuntu-C", StringComparison.Ordinal)
                        ? CreateCapabilities(modelC)
                        : CreateCapabilities(new OpenCodeModelSelection("provider", "local-model"));
                },
            };
            var pane = window.Tabs[0].Panes[0];
            pane.PreferredModel = new OpenCodeModelSelection("provider", "old-model", "thinking");

            var targetA = new ZellijSampleWorkspaceReference(
                ZellijSampleWorkspaceTargetKind.WslDistro,
                "Ubuntu-A",
                @"\\wsl.localhost\Ubuntu-A\home\operator\repo-a",
                "/home/operator/repo-a",
                null,
                OpenCodeRuntimeAcquisitionKind.ManagedWsl);
            var targetB = new ZellijSampleWorkspaceReference(
                ZellijSampleWorkspaceTargetKind.WslDistro,
                "Ubuntu-B",
                @"\\wsl.localhost\Ubuntu-B\home\operator\repo-b",
                "/home/operator/repo-b",
                null,
                OpenCodeRuntimeAcquisitionKind.ManagedWsl);
            var targetC = new ZellijSampleWorkspaceReference(
                ZellijSampleWorkspaceTargetKind.WslDistro,
                "Ubuntu-C",
                @"\\wsl.localhost\Ubuntu-C\home\operator\repo-c",
                "/home/operator/repo-c",
                null,
                OpenCodeRuntimeAcquisitionKind.ManagedWsl);

            pane.WorkspaceOverride = targetA.DisplayPath;
            pane.WorkspaceOverrideReference = targetA;

            var workspaceChangeTask = window.ChangeWorkspaceAsync(window.Tabs[0].Id, targetC);
            await targetAEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));

            Assert.Equal("Ubuntu-C", window.Tabs[0].Workspace.Authority);
            Assert.Equal(modelC, window.Tabs[0].WorkspaceDefaultModel);
            Assert.Equal("Ubuntu-A", pane.WorkspaceOverrideReference?.Authority);

            Assert.True(await window.ChangePaneWorkspaceAsync(pane, targetB).WaitAsync(TimeSpan.FromSeconds(2)));
            await window.FlushShellStateAutosaveForTestingAsync();
            var statusAfterPaneRetarget = window.StatusText;
            var saveAttemptsAfterPaneRetarget = window.ShellStateSaveAttemptCountForTesting;

            Assert.Equal("Ubuntu-B", pane.WorkspaceOverrideReference?.Authority);
            Assert.Equal(modelB, pane.PreferredModel);
            Assert.Equal(modelB, pane.Control.RuntimeConfiguration!.PreferredModel);
            Assert.Equal("Ubuntu-B", pane.Control.RuntimeConfiguration.ExecutionTarget?.Authority);
            Assert.Equal("/home/operator/repo-b", pane.Control.RuntimeConfiguration.ExecutionTarget?.WorkspacePath);
            Assert.Contains("Ubuntu-B", statusAfterPaneRetarget, StringComparison.Ordinal);

            releaseTargetA.SetResult();

            Assert.False(await workspaceChangeTask.WaitAsync(TimeSpan.FromSeconds(2)));
            await window.FlushShellStateAutosaveForTestingAsync();

            Assert.Equal("Ubuntu-C", window.Tabs[0].Workspace.Authority);
            Assert.Equal(modelC, window.Tabs[0].WorkspaceDefaultModel);
            Assert.Equal("Ubuntu-B", pane.WorkspaceOverrideReference?.Authority);
            Assert.Equal(modelB, pane.PreferredModel);
            Assert.Equal(modelB, pane.Control.RuntimeConfiguration!.PreferredModel);
            Assert.Equal("Ubuntu-B", pane.Control.RuntimeConfiguration.ExecutionTarget?.Authority);
            Assert.Equal("/home/operator/repo-b", pane.Control.RuntimeConfiguration.ExecutionTarget?.WorkspacePath);
            Assert.Equal(statusAfterPaneRetarget, window.StatusText);
            Assert.Equal(saveAttemptsAfterPaneRetarget, window.ShellStateSaveAttemptCountForTesting);
            Assert.DoesNotContain("Ubuntu-A", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceTargetChangeLoadsTargetCatalogAndResolvesExistingPreferences()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var oldSelection = new OpenCodeModelSelection("provider", "local-model", "thinking");
            var targetDefault = new OpenCodeModelSelection("provider", "wsl-default");
            var loadAttempts = new List<OpenCodeRuntimeConfiguration>();
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path))
            {
                ModelCatalogLoaderForTesting = (configuration, _) =>
                {
                    loadAttempts.Add(configuration);
                    return Task.FromResult(CreateCapabilities(
                        targetDefault,
                        [targetDefault, new OpenCodeModelSelection("provider", "local-model")]));
                },
            };
            window.Tabs[0].WorkspaceDefaultModel = oldSelection;
            foreach (var pane in window.Tabs[0].Panes)
            {
                pane.PreferredModel = oldSelection;
            }

            var managedWslWorkspace = new ZellijSampleWorkspaceReference(
                ZellijSampleWorkspaceTargetKind.WslDistro,
                "Ubuntu",
                "/home/operator/repo",
                "/home/operator/repo",
                null,
                OpenCodeRuntimeAcquisitionKind.ManagedWsl);

            Assert.True(await window.ChangeWorkspaceAsync(window.Tabs[0].Id, managedWslWorkspace));

            var loadAttempt = Assert.Single(loadAttempts);
            Assert.Equal(OpenCodeRuntimeAcquisitionKind.ManagedWsl, loadAttempt.AcquisitionKind);
            Assert.Equal(OpenCodeRuntimeTargetKind.WslDistro, loadAttempt.ExecutionTarget?.Kind);
            Assert.Equal("Ubuntu", loadAttempt.ExecutionTarget?.Authority);
            Assert.Equal(targetDefault, window.Tabs[0].WorkspaceDefaultModel);
            Assert.All(window.Tabs[0].Panes, pane => Assert.Equal(targetDefault, pane.PreferredModel));
            Assert.Contains("Workspace path for Workspace A updated", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ManagedWslStartupFailureEntersRuntimeFailStopWithoutExternalEndpointRetry()
    {
        using var workspace = TemporaryDirectory.Create();
        var model = new OpenCodeModelSelection("test-provider", "test-model");

        await _session.Dispatch(async () =>
        {
            var messages = new List<ZellijSampleModalMessage>();
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path))
            {
                ModelCatalogLoaderForTesting = (_, _) => Task.FromResult(CreateCapabilities(model)),
                ModalDialogForTesting = (_, message) =>
                {
                    messages.Add(message);
                    return Task.CompletedTask;
                },
            };
            window.Tabs[0].Workspace = new ZellijSampleWorkspaceReference(
                ZellijSampleWorkspaceTargetKind.WslDistro,
                "Ubuntu",
                @"\\wsl.localhost\Ubuntu\home\operator\repo",
                "/home/operator/repo",
                null,
                OpenCodeRuntimeAcquisitionKind.ManagedWsl);
            window.Tabs[0].WorkspaceDefaultModel = model;
            foreach (var existingPane in window.Tabs[0].Panes)
            {
                existingPane.PreferredModel = model;
            }

            var startAttempts = 0;
            StubSeededPaneLifecycle(window, startOverride: (pane, _, _) =>
            {
                if (pane.Id == "a-1")
                {
                    startAttempts++;
                    return startAttempts == 1
                        ? throw new InvalidOperationException("managed WSL sidecar unavailable")
                        : Task.CompletedTask;
                }

                return Task.CompletedTask;
            });

            window.Show();
            await WaitForDefaultStartupAsync(window);
            var failedPane = window.Tabs[0].Panes[0];

            Assert.True(failedPane.StartupFailed);
            Assert.Equal(ZellijSampleStartupFailureKind.RuntimeStartupFailed, failedPane.StartupFailureKind);
            Assert.Contains("managed WSL sidecar unavailable", failedPane.LastStartupErrorDetails, StringComparison.Ordinal);
            Assert.DoesNotContain("Runtime external endpoint URL", failedPane.LastStartupErrorDetails, StringComparison.Ordinal);
            var message = Assert.Single(messages);
            Assert.Contains("host-level runtime reset", message.Message, StringComparison.OrdinalIgnoreCase);

            var startupRequested = Assert.IsType<EventHandler>(typeof(OpenCodeControl)
                .GetField("StartupRequested", BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(failedPane.Control));
            startupRequested.Invoke(failedPane.Control, EventArgs.Empty);
            await Task.Delay(50);

            Assert.Equal(1, startAttempts);
            Assert.True(failedPane.StartupFailed);
            Assert.Equal(ZellijSampleStartupFailureKind.RuntimeStartupFailed, failedPane.StartupFailureKind);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ShellStatePersistsManagedWslRootServerPath()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "managed-wsl-root-target-state.json");
        var model = new OpenCodeModelSelection("provider", "model");
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-a",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 2,
            [
                new ZellijSampleShellTabState(
                    "tab-a",
                    "Recovered WSL Root",
                    @"\\wsl.localhost\Ubuntu",
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [new ZellijSampleShellPaneState("a-1", "Operator", null, null) { PreferredModel = model }])
                {
                    WorkspaceDefaultModel = model,
                    WorkspaceTarget = new ZellijSampleWorkspaceTargetState(
                        ZellijSampleWorkspaceTargetKind.WslDistro,
                        "Ubuntu",
                        EndpointUrl: null,
                        ServerPath: "/",
                        AcquisitionKind: OpenCodeRuntimeAcquisitionKind.ManagedWsl),
                },
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await _session.Dispatch(async () =>
        {
            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            var configurations = new Dictionary<string, OpenCodeRuntimeConfiguration>(StringComparer.Ordinal);
            StubSeededPaneLifecycle(recovered, startOverride: (pane, control, _) =>
            {
                configurations[pane.Id] = control.RuntimeConfiguration!;
                return Task.CompletedTask;
            });

            recovered.Show();
            await WaitForDefaultStartupAsync(recovered);

            Assert.Equal(OpenCodeRuntimeAcquisitionKind.ManagedWsl, configurations["a-1"].AcquisitionKind);
            Assert.Null(configurations["a-1"].ServerEndpoint);
            Assert.Null(configurations["a-1"].ServerWorkspacePath);
            Assert.Equal("/", configurations["a-1"].ExecutionTarget?.WorkspacePath);
            Assert.Equal("/", recovered.ExportShellStateForTesting().Tabs[0].WorkspaceTarget?.ServerPath);

            recovered.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ShellStateWithBlankManualWslAuthorityFallsBackToLocalAndDropsExactSession()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "blank-wsl-authority-state.json");
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-a",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 2,
            [
                new ZellijSampleShellTabState(
                    "tab-a",
                    "Recovered Invalid WSL",
                    workspace.Path,
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [
                        new ZellijSampleShellPaneState("a-1", "Operator", null, "ses-invalid-wsl-authority")
                        {
                            SessionRunTarget = new ZellijSampleRunTargetState("provider", "model"),
                            SessionBinding = new ZellijSampleSessionBindingState(
                                ZellijSampleWorkspaceTargetKind.WslDistro,
                                " ",
                                "/home/operator/repo",
                                "http://localhost:4096/"),
                        },
                    ])
                {
                    WorkspaceTarget = new ZellijSampleWorkspaceTargetState(
                        ZellijSampleWorkspaceTargetKind.WslDistro,
                        " ",
                        "http://localhost:4096/",
                        "/home/operator/repo"),
                },
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await _session.Dispatch(async () =>
        {
            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            var configurations = new Dictionary<string, OpenCodeRuntimeConfiguration>(StringComparer.Ordinal);
            StubSeededPaneLifecycle(recovered, startOverride: (pane, control, _) =>
            {
                configurations[pane.Id] = control.RuntimeConfiguration!;
                return Task.CompletedTask;
            });

            Assert.Equal(ZellijSampleWorkspaceTargetKind.LocalCurrentRid, recovered.Tabs[0].Workspace.TargetKind);
            Assert.Null(recovered.Tabs[0].Panes[0].RestoredSessionId);
            Assert.Null(recovered.Tabs[0].Panes[0].SessionRunTarget);
            Assert.Null(recovered.Tabs[0].Panes[0].RestoredSessionBinding);

            recovered.Show();
            await WaitForDefaultStartupAsync(recovered);

            Assert.Equal(workspace.Path, configurations["a-1"].WorkspacePath);
            Assert.Null(configurations["a-1"].ServerEndpoint);
            Assert.Null(configurations["a-1"].ServerWorkspacePath);
            Assert.Null(configurations["a-1"].ExistingSessionId);

            var exported = recovered.ExportShellStateForTesting();
            Assert.Equal(ZellijSampleWorkspaceTargetKind.LocalCurrentRid, exported.Tabs[0].WorkspaceTarget?.Kind);
            Assert.Null(exported.Tabs[0].WorkspaceTarget?.Authority);

            recovered.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PaneOverrideWithBlankManualWslAuthorityFallsBackToLocalAndDropsExactSession()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "blank-wsl-override-authority-state.json");
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-a",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 2,
            [
                new ZellijSampleShellTabState(
                    "tab-a",
                    "Recovered Local",
                    workspace.Path,
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [
                        new ZellijSampleShellPaneState("a-1", "Operator", workspace.Path, "ses-invalid-wsl-override-authority")
                        {
                            SessionRunTarget = new ZellijSampleRunTargetState("provider", "model"),
                            WorkspaceOverrideTarget = new ZellijSampleWorkspaceTargetState(
                                ZellijSampleWorkspaceTargetKind.WslDistro,
                                null,
                                "http://localhost:4096/",
                                "/home/operator/repo"),
                            SessionBinding = new ZellijSampleSessionBindingState(
                                ZellijSampleWorkspaceTargetKind.WslDistro,
                                null,
                                "/home/operator/repo",
                                "http://localhost:4096/"),
                        },
                    ]),
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await _session.Dispatch(async () =>
        {
            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            var configurations = new Dictionary<string, OpenCodeRuntimeConfiguration>(StringComparer.Ordinal);
            StubSeededPaneLifecycle(recovered, startOverride: (pane, control, _) =>
            {
                configurations[pane.Id] = control.RuntimeConfiguration!;
                return Task.CompletedTask;
            });

            Assert.Equal(ZellijSampleWorkspaceTargetKind.LocalCurrentRid, recovered.Tabs[0].Panes[0].WorkspaceOverrideReference?.TargetKind);
            Assert.Null(recovered.Tabs[0].Panes[0].RestoredSessionId);
            Assert.Null(recovered.Tabs[0].Panes[0].SessionRunTarget);
            Assert.Null(recovered.Tabs[0].Panes[0].RestoredSessionBinding);

            recovered.Show();
            await WaitForDefaultStartupAsync(recovered);

            Assert.Equal(workspace.Path, configurations["a-1"].WorkspacePath);
            Assert.Null(configurations["a-1"].ServerEndpoint);
            Assert.Null(configurations["a-1"].ServerWorkspacePath);
            Assert.Null(configurations["a-1"].ExistingSessionId);

            var exported = recovered.ExportShellStateForTesting();
            Assert.Equal(ZellijSampleWorkspaceTargetKind.LocalCurrentRid, exported.Tabs[0].Panes[0].WorkspaceOverrideTarget?.Kind);
            Assert.Null(exported.Tabs[0].Panes[0].WorkspaceOverrideTarget?.Authority);

            recovered.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ExactSessionRestoreDropsBindingWhenTargetOrServerPathDiffers()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "mismatched-target-state.json");
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-a",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 2,
            [
                new ZellijSampleShellTabState(
                    "tab-a",
                    "Recovered WSL",
                    "/home/operator/new",
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [
                        new ZellijSampleShellPaneState("a-1", "Operator", null, "ses-wrong-target")
                        {
                            SessionRunTarget = new ZellijSampleRunTargetState("provider", "model"),
                            SessionBinding = new ZellijSampleSessionBindingState(ZellijSampleWorkspaceTargetKind.WslDistro, "Ubuntu", "/home/operator/old"),
                        },
                    ])
                {
                    WorkspaceTarget = new ZellijSampleWorkspaceTargetState(
                        ZellijSampleWorkspaceTargetKind.WslDistro,
                        "Ubuntu",
                        "http://localhost:4096/",
                        "/home/operator/new"),
                },
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await _session.Dispatch(() =>
        {
            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));

            Assert.Null(recovered.Tabs[0].Panes[0].RestoredSessionId);
            Assert.Null(recovered.Tabs[0].Panes[0].SessionRunTarget);
            Assert.Null(recovered.Tabs[0].Panes[0].RestoredSessionBinding);

            recovered.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ExactSessionRestoreDropsBindingWhenEndpointDiffers()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "mismatched-endpoint-state.json");
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-a",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 2,
            [
                new ZellijSampleShellTabState(
                    "tab-a",
                    "Recovered stale WSL",
                    workspace.Path,
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [
                        new ZellijSampleShellPaneState("a-1", "Operator", null, "ses-wrong-endpoint")
                        {
                            SessionRunTarget = new ZellijSampleRunTargetState("provider", "model"),
                            SessionBinding = new ZellijSampleSessionBindingState(
                                ZellijSampleWorkspaceTargetKind.WslDistro,
                                "Ubuntu",
                                "/home/operator/repo",
                                "http://localhost:4096/"),
                        },
                    ])
                {
                    WorkspaceTarget = new ZellijSampleWorkspaceTargetState(
                        ZellijSampleWorkspaceTargetKind.WslDistro,
                        "Ubuntu",
                        "http://localhost:4097/",
                        "/home/operator/repo"),
                },
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await _session.Dispatch(() =>
        {
            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));

            Assert.Null(recovered.Tabs[0].Panes[0].RestoredSessionId);
            Assert.Null(recovered.Tabs[0].Panes[0].SessionRunTarget);
            Assert.Null(recovered.Tabs[0].Panes[0].RestoredSessionBinding);

            recovered.Close();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData("acquisition")]
    [InlineData("authority")]
    [InlineData("server-path")]
    public async Task ExactSessionRestoreDropsManagedWslBindingWhenTargetIdentityDiffers(string mismatch)
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, $"managed-wsl-mismatched-{mismatch}-state.json");
        var bindingAcquisitionKind = mismatch == "acquisition"
            ? OpenCodeRuntimeAcquisitionKind.ExternalEndpoint
            : OpenCodeRuntimeAcquisitionKind.ManagedWsl;
        var bindingAuthority = mismatch == "authority" ? "Debian" : "Ubuntu";
        var bindingServerPath = mismatch == "server-path" ? "/home/operator/old" : "/home/operator/repo";
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-a",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 2,
            [
                new ZellijSampleShellTabState(
                    "tab-a",
                    "Managed WSL",
                    @"\\wsl.localhost\Ubuntu\home\operator\repo",
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [
                        new ZellijSampleShellPaneState("a-1", "Operator", null, "ses-managed-mismatch")
                        {
                            SessionRunTarget = new ZellijSampleRunTargetState("provider", "model"),
                            SessionBinding = new ZellijSampleSessionBindingState(
                                ZellijSampleWorkspaceTargetKind.WslDistro,
                                bindingAuthority,
                                bindingServerPath,
                                EndpointUrl: null,
                                AcquisitionKind: bindingAcquisitionKind),
                        },
                    ])
                {
                    WorkspaceTarget = new ZellijSampleWorkspaceTargetState(
                        ZellijSampleWorkspaceTargetKind.WslDistro,
                        "Ubuntu",
                        EndpointUrl: null,
                        ServerPath: "/home/operator/repo",
                        AcquisitionKind: OpenCodeRuntimeAcquisitionKind.ManagedWsl),
                },
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await _session.Dispatch(() =>
        {
            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));

            Assert.Null(recovered.Tabs[0].Panes[0].RestoredSessionId);
            Assert.Null(recovered.Tabs[0].Panes[0].SessionRunTarget);
            Assert.Null(recovered.Tabs[0].Panes[0].RestoredSessionBinding);

            recovered.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ExactSessionRestoreClearsManagedWslBindingEndpointOnQuickExport()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "managed-wsl-stale-endpoint-binding-state.json");
        const string staleEndpoint = "http://user:secret@localhost:4096/?token=secret";
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-a",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 2,
            [
                new ZellijSampleShellTabState(
                    "tab-a",
                    "Managed WSL",
                    @"\\wsl.localhost\Ubuntu\home\operator\repo",
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [
                        new ZellijSampleShellPaneState("a-1", "Operator", null, "ses-managed-stale-endpoint")
                        {
                            SessionRunTarget = new ZellijSampleRunTargetState("provider", "model"),
                            SessionBinding = new ZellijSampleSessionBindingState(
                                ZellijSampleWorkspaceTargetKind.WslDistro,
                                "Ubuntu",
                                "/home/operator/repo",
                                EndpointUrl: staleEndpoint,
                                AcquisitionKind: OpenCodeRuntimeAcquisitionKind.ManagedWsl),
                        },
                    ])
                {
                    WorkspaceTarget = new ZellijSampleWorkspaceTargetState(
                        ZellijSampleWorkspaceTargetKind.WslDistro,
                        "Ubuntu",
                        EndpointUrl: null,
                        ServerPath: "/home/operator/repo",
                        AcquisitionKind: OpenCodeRuntimeAcquisitionKind.ManagedWsl),
                },
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await _session.Dispatch(() =>
        {
            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));

            Assert.Equal("ses-managed-stale-endpoint", recovered.Tabs[0].Panes[0].RestoredSessionId);
            Assert.Null(recovered.Tabs[0].Panes[0].RestoredSessionBinding?.EndpointUrl);
            var exported = recovered.ExportShellStateForTesting();
            var binding = Assert.IsType<ZellijSampleSessionBindingState>(exported.Tabs[0].Panes[0].SessionBinding);
            Assert.Equal(OpenCodeRuntimeAcquisitionKind.ManagedWsl, binding.AcquisitionKind);
            Assert.Null(binding.EndpointUrl);
            var exportedJson = JsonSerializer.Serialize(exported, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Assert.DoesNotContain(staleEndpoint, exportedJson, StringComparison.Ordinal);
            Assert.DoesNotContain("secret", exportedJson, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("token", exportedJson, StringComparison.OrdinalIgnoreCase);

            recovered.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ExactSessionRestoreDropsManualWslSessionWhenBindingIsMissing()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "missing-wsl-binding-state.json");
        var model = new OpenCodeModelSelection("provider", "model");
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-a",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 2,
            [
                new ZellijSampleShellTabState(
                    "tab-a",
                    "Recovered WSL",
                    "/home/operator/repo",
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [
                        new ZellijSampleShellPaneState("a-1", "Operator", null, "ses-missing-binding")
                        {
                            PreferredModel = model,
                            SessionRunTarget = new ZellijSampleRunTargetState("provider", "model"),
                        },
                    ])
                {
                    WorkspaceDefaultModel = model,
                    WorkspaceTarget = new ZellijSampleWorkspaceTargetState(
                        ZellijSampleWorkspaceTargetKind.WslDistro,
                        "Ubuntu",
                        "http://localhost:4096/",
                        "/home/operator/repo"),
                },
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await _session.Dispatch(async () =>
        {
            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));

            Assert.Null(recovered.Tabs[0].Panes[0].RestoredSessionId);
            Assert.Null(recovered.Tabs[0].Panes[0].SessionRunTarget);
            Assert.Null(recovered.Tabs[0].Panes[0].RestoredSessionBinding);
            Assert.Equal(ZellijSampleWorkspaceTargetKind.LocalCurrentRid, recovered.Tabs[0].Workspace.TargetKind);

            var exported = recovered.ExportShellStateForTesting();
            Assert.Equal(ZellijSampleWorkspaceTargetKind.LocalCurrentRid, exported.Tabs[0].WorkspaceTarget?.Kind);
            Assert.Null(exported.Tabs[0].Panes[0].ExistingSessionId);
            Assert.Null(exported.Tabs[0].Panes[0].SessionBinding);

            recovered.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceAndPaneMenusDropStaleManualWslTargetToLocal()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "stale-manual-target-menu-state.json");
        var model = new OpenCodeModelSelection("provider", "model");
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-a",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 2,
            [
                new ZellijSampleShellTabState(
                    "tab-a",
                    "Recovered stale WSL",
                    workspace.Path,
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [new ZellijSampleShellPaneState("a-1", "Operator", null, null) { PreferredModel = model }])
                {
                    WorkspaceDefaultModel = model,
                    WorkspaceTarget = new ZellijSampleWorkspaceTargetState(
                        ZellijSampleWorkspaceTargetKind.WslDistro,
                        "Ubuntu",
                        "http://localhost:4096/",
                        "/home/operator/repo"),
                },
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);

            var selectButton = FindButton(window, "Select workspace Recovered stale WSL");
            Assert.Contains("Windows/local", AutomationProperties.GetHelpText(selectButton), StringComparison.Ordinal);
            Assert.Contains(Path.GetFullPath(workspace.Path), AutomationProperties.GetHelpText(selectButton), StringComparison.Ordinal);
            Assert.Equal($"Windows/local · {Path.GetFullPath(workspace.Path)}", GetWorkspaceMenuItems(selectButton).First().Header);

            var detailGrid = Assert.IsType<Grid>(window.Tabs[0].Panes[0].Control.ToolbarDetailContent);
            var pathText = detailGrid.Children.OfType<TextBlock>().Single(block => AutomationProperties.GetName(block) == "Workspace path for Operator");
            Assert.Contains("Windows/local", pathText.Text, StringComparison.Ordinal);
            Assert.Contains(Path.GetFullPath(workspace.Path), pathText.Text, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceAndPaneMenusShowManagedWslTargetAuthorityAndServerPath()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "managed-wsl-target-menu-state.json");
        var model = new OpenCodeModelSelection("provider", "model");
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-a",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 2,
            [
                new ZellijSampleShellTabState(
                    "tab-a",
                    "Managed WSL",
                    @"\\wsl.localhost\Ubuntu\home\operator\repo",
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [new ZellijSampleShellPaneState("a-1", "Operator", null, null) { PreferredModel = model }])
                {
                    WorkspaceDefaultModel = model,
                    WorkspaceTarget = new ZellijSampleWorkspaceTargetState(
                        ZellijSampleWorkspaceTargetKind.WslDistro,
                        "Ubuntu",
                        EndpointUrl: null,
                        ServerPath: "/home/operator/repo",
                        AcquisitionKind: OpenCodeRuntimeAcquisitionKind.ManagedWsl),
                },
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            await WaitUntilAsync(() => window.Tabs[0].Panes[0].Control.ToolbarDetailContent is Grid);

            var selectButton = FindButton(window, "Select workspace Managed WSL");
            Assert.Contains("Managed Ubuntu WSL: Ubuntu", AutomationProperties.GetHelpText(selectButton), StringComparison.Ordinal);
            Assert.Contains("/home/operator/repo", AutomationProperties.GetHelpText(selectButton), StringComparison.Ordinal);
            Assert.Equal("Managed Ubuntu WSL: Ubuntu · /home/operator/repo", GetWorkspaceMenuItems(selectButton).First().Header);

            var detailGrid = Assert.IsType<Grid>(window.Tabs[0].Panes[0].Control.ToolbarDetailContent);
            var pathText = detailGrid.Children.OfType<TextBlock>().Single(block => AutomationProperties.GetName(block) == "Workspace path for Operator");
            Assert.Contains("Managed Ubuntu WSL: Ubuntu", pathText.Text, StringComparison.Ordinal);
            Assert.Contains("/home/operator/repo", pathText.Text, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task QuickCloseAfterExactRestorePreservesSessionRunTargetBeforeControlTargetIsAvailable()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "quick-close-target-state.json");
        var sessionRunTarget = new ZellijSampleRunTargetState("session-provider", "session-model", "low", "session-agent");

        await _session.Dispatch(async () =>
        {
            var state = new ZellijSampleShellState(
                ZellijSampleShellState.CurrentSchemaVersion,
                "tab-a",
                WorkspaceHeadersOnLeft: false,
                NextWorkspaceOrdinal: 3,
                [
                    new ZellijSampleShellTabState(
                        "tab-a",
                        "Recovered A",
                        workspace.Path,
                        "test1",
                        2,
                        new Dictionary<string, string>(),
                        [new ZellijSampleShellPaneState("a-1", "Exact", null, "ses-exact") { SessionRunTarget = sessionRunTarget }]),
                ]);
            await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            recovered.SaveShellStateForTesting(statePath);

            var quickCloseState = JsonSerializer.Deserialize<ZellijSampleShellState>(
                await File.ReadAllTextAsync(statePath),
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Assert.NotNull(quickCloseState);
            Assert.Equal("ses-exact", quickCloseState!.Tabs[0].Panes[0].ExistingSessionId);
            Assert.Equal(sessionRunTarget, quickCloseState.Tabs[0].Panes[0].SessionRunTarget);

            recovered.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceDefaultMutationDoesNotOverwriteExactSessionRunTarget()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "workspace-default-session-target-state.json");
        var oldSessionRunTarget = new ZellijSampleRunTargetState("session-provider", "session-model", "low", "session-agent");
        var newDefault = new OpenCodeModelSelection("provider-new", "model-new", "high");

        await _session.Dispatch(async () =>
        {
            var state = new ZellijSampleShellState(
                ZellijSampleShellState.CurrentSchemaVersion,
                "tab-a",
                WorkspaceHeadersOnLeft: false,
                NextWorkspaceOrdinal: 3,
                [
                    new ZellijSampleShellTabState(
                        "tab-a",
                        "Recovered A",
                        workspace.Path,
                        "test1",
                        3,
                        new Dictionary<string, string>(),
                        [
                            new ZellijSampleShellPaneState("a-1", "Exact", null, "ses-exact") { SessionRunTarget = oldSessionRunTarget },
                            new ZellijSampleShellPaneState("a-2", "Source", null, null),
                        ]),
                ]);
            await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);

            window.Tabs[0].WorkspaceDefaultModel = newDefault;

            var exported = window.ExportShellStateForTesting();
            Assert.Equal(newDefault, exported.Tabs[0].WorkspaceDefaultModel);
            Assert.Equal(oldSessionRunTarget, exported.Tabs[0].Panes[0].SessionRunTarget);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ClosePathSavesShellStateBeforeShutdownWithoutOverwritingExactSessionBindings()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "zellij-shell-state.json");

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath));
            StubSeededPaneLifecycle(window, createVisibleSessions: true);
            foreach (var pane in window.Tabs.SelectMany(tab => tab.Panes))
            {
                pane.ShutdownControlAsync = (control, cancellationToken) => control.ResetAsync(cancellationToken);
            }

            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            window.Closed += (_, _) => closed.SetResult();
            window.Show();
            await WaitForDefaultStartupAsync(window);
            var expectedBindings = window.Tabs
                .SelectMany(tab => tab.Panes)
                .ToDictionary(pane => pane.Id, pane => pane.Control.ActiveSessionId, StringComparer.Ordinal);

            window.Close();
            await closed.Task.WaitAsync(TimeSpan.FromSeconds(2));

            var state = JsonSerializer.Deserialize<ZellijSampleShellState>(
                await File.ReadAllTextAsync(statePath),
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Assert.NotNull(state);
            var savedBindings = state!.Tabs
                .SelectMany(tab => tab.Panes)
                .ToDictionary(pane => pane.Id, pane => pane.ExistingSessionId, StringComparer.Ordinal);

            Assert.Equal(expectedBindings, savedBindings);
            Assert.All(window.Tabs.SelectMany(tab => tab.Panes), pane => Assert.Null(pane.Control.ActiveSessionId));
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AmbiguousShellStateIsRejectedWithoutRecoveringOrphanPanes()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "zellij-shell-state.json");
        var ambiguousState = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "duplicate-tab",
            WorkspaceHeadersOnLeft: true,
            NextWorkspaceOrdinal: 99,
            [
                new ZellijSampleShellTabState("duplicate-tab", "Recovered A", workspace.Path, "test1", 2, new Dictionary<string, string>(), [new ZellijSampleShellPaneState("pane-a", "Pane A", null, "ses-a")]),
                new ZellijSampleShellTabState("duplicate-tab", "Recovered B", workspace.Path, "test1", 2, new Dictionary<string, string>(), [new ZellijSampleShellPaneState("pane-b", "Pane B", null, "ses-b")]),
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(ambiguousState));

        await _session.Dispatch(() =>
        {
            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));

            Assert.Equal("tab-a", recovered.ActiveTab.Id);
            Assert.False(recovered.WorkspaceHeadersOnLeft);
            Assert.Equal(["tab-a", "tab-b"], recovered.Tabs.Select(tab => tab.Id).ToArray());
            Assert.DoesNotContain(recovered.Tabs.SelectMany(tab => tab.Panes), pane => pane.RestoredSessionId is not null);

            recovered.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MainWindowComposesHostOwnedTabsAndStartsSeededPanesWithFakeLifecycle()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window, createVisibleSessions: true);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            await WaitForRenderHydrationAsync(window);
            await WaitUntilAsync(() => GetStartupOverlays(window).All(overlay => !overlay.IsEffectivelyVisible));

            Assert.Equal(2, window.Tabs.Count);
            Assert.Equal("test2", window.CurrentArrangement.LayoutName);
            Assert.Equal(5, window.VisibleControls.Count);
            Assert.Empty(window.CurrentArrangement.HiddenPanes);
            Assert.Equal(5, window.GetVisualDescendants().OfType<OpenCodeControl>().Count());
            Assert.All(window.Tabs.SelectMany(tab => tab.Panes), pane => Assert.True(pane.IsStarted));
            Assert.All(window.VisibleControls, control =>
            {
                Assert.NotNull(control.Session);
                Assert.NotNull(control.RuntimeConfiguration);
                Assert.Equal(Path.GetFullPath(workspace.Path), control.RuntimeConfiguration!.WorkspacePath);
                Assert.Null(control.RuntimeConfiguration.ServerEndpoint);
            });
            var root = Assert.IsType<Grid>(window.Content);
            Assert.Equal(ThinPaneThickness, root.Margin);
            Assert.Equal(0, root.RowSpacing);
            Assert.Equal(0, root.ColumnSpacing);
            var paneLayoutHost = FindControl<Grid>(window, "Sample pane layout host");
            Assert.Equal(ThinPaneGap, paneLayoutHost.RowSpacing);
            Assert.Equal(ThinPaneGap, paneLayoutHost.ColumnSpacing);
            var operatorPane = window.Tabs[0].Panes[0];
            var operatorPaneSlot = Assert.IsType<Border>(operatorPane.Control.Parent);
            var operatorPaneHost = Assert.IsType<Grid>(operatorPaneSlot.Parent);
            Assert.Equal(ThinPaneGap, operatorPaneHost.RowSpacing);
            Assert.Equal(ThinPaneGap, operatorPaneHost.ColumnSpacing);
            Assert.Equal(0, Grid.GetRow(operatorPaneSlot));
            Assert.Equal(0, Grid.GetColumn(operatorPaneSlot));
            Assert.Equal("Sample pane Operator", AutomationProperties.GetName(operatorPane.Control));
            Assert.Equal(ZeroControlChromePadding, operatorPane.Control.Resources["OpenCodeControlChromePadding"]);
            Assert.Contains(window.GetVisualDescendants().OfType<Border>(), border => ReferenceEquals(border, operatorPaneSlot));
            Assert.DoesNotContain(
                window.GetVisualDescendants().OfType<Border>(),
                border => AutomationProperties.GetName(border)?.StartsWith("Pane chrome ", StringComparison.Ordinal) == true);
            Assert.Equal("Lead", window.Tabs[0].Panes[0].Control.HeaderTitle);
            Assert.Empty(FindButtons(window, "Start Operator"));
            Assert.Empty(FindButtons(window, "Reset Operator"));
            Assert.Contains("Default pane startup finished", window.StatusText, StringComparison.Ordinal);

            Assert.DoesNotContain(
                window.GetVisualDescendants().OfType<ListBox>(),
                listBox => AutomationProperties.GetName(listBox) == "Overflow hidden panes");

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PaneHeaderTitleUsesOnlyExplicitLayoutPaneNames()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);

            Assert.Equal("test2", window.CurrentArrangement.LayoutName);
            Assert.Equal("Lead", window.Tabs[0].Panes[0].Control.HeaderTitle);
            Assert.Null(window.Tabs[0].Panes[1].Control.HeaderTitle);
            Assert.Null(window.Tabs[0].Panes[4].Control.HeaderTitle);
            Assert.Equal(window.Tabs[0].Panes[4].Title, window.CurrentArrangement.VisiblePanes[4].DisplayTitle);
            Assert.Null(window.CurrentArrangement.VisiblePanes[4].ExplicitLayoutPaneTitle);
            Assert.DoesNotContain(
                $"{window.Tabs[0].Panes[4].Title} - {window.Tabs[0].Panes[4].Title}",
                window.Tabs[0].Panes.Select(pane => pane.Control.HeaderTitle),
                StringComparer.Ordinal);

            window.SelectLayout("vertical3");
            await WaitForRenderHydrationAsync(window);

            Assert.Equal("vertical3", window.CurrentArrangement.LayoutName);
            Assert.All(window.Tabs[0].Panes, pane => Assert.Null(pane.Control.HeaderTitle));
            Assert.Equal(window.Tabs[0].Panes[4].Title, window.CurrentArrangement.VisiblePanes[4].DisplayTitle);
            Assert.Null(window.CurrentArrangement.VisiblePanes[4].ExplicitLayoutPaneTitle);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DefaultSeededStartupUsesOwningTabWorkspaceForInactivePanes()
    {
        using var workspaceA = TemporaryDirectory.Create();
        using var workspaceB = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspaceA.Path));
            window.Tabs[1].WorkspacePath = workspaceB.Path;
            var startedWorkspaces = new Dictionary<string, string>();
            StubSeededPaneLifecycle(window, startOverride: (pane, control, _) =>
            {
                startedWorkspaces.Add(pane.Id, control.RuntimeConfiguration!.WorkspacePath);
                return Task.CompletedTask;
            });

            window.Show();
            await WaitForDefaultStartupAsync(window);

            Assert.All(window.Tabs[0].Panes, pane => Assert.Equal(Path.GetFullPath(workspaceA.Path), startedWorkspaces[pane.Id]));
            Assert.All(window.Tabs[1].Panes, pane => Assert.Equal(Path.GetFullPath(workspaceB.Path), startedWorkspaces[pane.Id]));
            Assert.Equal("Workspace A", window.ActiveTab.Title);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DefaultSeededStartupStartsEligiblePanesInParallel()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            var expectedPaneIds = window.Tabs.SelectMany(tab => tab.Panes).Select(pane => pane.Id).ToArray();
            var attempts = new List<string>();
            var allEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseStartup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            StubSeededPaneLifecycle(window, startOverride: (pane, _, cancellationToken) =>
            {
                attempts.Add(pane.Id);
                if (attempts.Count == expectedPaneIds.Length)
                {
                    allEntered.SetResult();
                }

                return releaseStartup.Task.WaitAsync(cancellationToken);
            });

            window.Show();
            await allEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));

            Assert.Equal(expectedPaneIds.Order(StringComparer.Ordinal), attempts.Order(StringComparer.Ordinal));
            Assert.All(window.Tabs.SelectMany(tab => tab.Panes), pane => Assert.True(pane.IsOperationInProgress));

            releaseStartup.SetResult();
            await WaitForDefaultStartupAsync(window);

            Assert.All(window.Tabs.SelectMany(tab => tab.Panes), pane => Assert.True(pane.IsStarted));
            Assert.Contains("Default pane startup finished with 8 started and 0 skipped", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DefaultSeededStartupStartsRestoredPanesWhileFreshPanesAwaitCatalog()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var catalogEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var catalogRelease = new TaskCompletionSource<OpenCodeSessionCapabilities>(TaskCreationOptions.RunContinuationsAsynchronously);
            var attempts = new List<string>();
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path))
            {
                ModelCatalogLoaderForTesting = (_, cancellationToken) =>
                {
                    catalogEntered.SetResult();
                    return catalogRelease.Task.WaitAsync(cancellationToken);
                },
            };
            window.Tabs[0].Panes[0].RestoredSessionId = "ses-restored-a-1";
            window.Tabs[0].Panes[1].PreferredModel = new OpenCodeModelSelection("test-provider", "test-model", "max");
            StubSeededPaneLifecycle(window, startOverride: (pane, _, _) =>
            {
                attempts.Add(pane.Id);
                return Task.CompletedTask;
            });

            window.Show();
            await catalogEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => attempts.Contains("a-1", StringComparer.Ordinal));

            Assert.Equal(["a-1"], attempts);
            Assert.True(window.Tabs[0].Panes[0].IsStarted);
            Assert.All(window.Tabs.SelectMany(tab => tab.Panes).Skip(1), pane =>
            {
                Assert.False(pane.IsStarted);
                Assert.False(pane.StartupFailed);
            });

            catalogRelease.SetResult(CreateCapabilities(new OpenCodeModelSelection("test-provider", "test-model", "max")));
            await WaitForDefaultStartupAsync(window);

            Assert.Equal(window.Tabs.SelectMany(tab => tab.Panes).Select(pane => pane.Id), attempts);
            Assert.All(window.Tabs.SelectMany(tab => tab.Panes), pane => Assert.True(pane.IsStarted));
            Assert.Contains("Default pane startup finished with 8 started and 0 skipped", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DefaultSeededStartupContinuesAfterPaneFailureAndReportsAggregateStatus()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            var attempts = new List<string>();
            var messages = new List<ZellijSampleModalMessage>();
            window.ModalDialogForTesting = (_, message) =>
            {
                messages.Add(message);
                return Task.CompletedTask;
            };
            StubSeededPaneLifecycle(window, startOverride: (pane, _, _) =>
            {
                attempts.Add(pane.Id);
                return pane.Id == "a-1"
                    ? throw new InvalidOperationException("seeded failure")
                    : Task.CompletedTask;
            });

            window.Show();
            await WaitForDefaultStartupAsync(window);

            Assert.Equal(window.Tabs.SelectMany(tab => tab.Panes).Select(pane => pane.Id), attempts);
            Assert.True(window.Tabs[0].Panes[0].StartupFailed);
            Assert.Equal(ZellijSampleStartupFailureKind.RuntimeStartupFailed, window.Tabs[0].Panes[0].StartupFailureKind);
            Assert.All(window.Tabs.SelectMany(tab => tab.Panes).Skip(1), pane => Assert.True(pane.IsStarted));
            Assert.Contains("7 started, 1 failed (Operator)", window.StatusText, StringComparison.Ordinal);
            var message = Assert.Single(messages);
            Assert.Contains("Default pane startup failures", message.Title, StringComparison.Ordinal);
            Assert.Contains("Operator", message.Message, StringComparison.Ordinal);
            Assert.Contains("Pane: Operator (a-1)", message.Details, StringComparison.Ordinal);
            Assert.Contains("seeded failure", message.Details, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DefaultSeededStartupReportsActualFailureWhenFreshPanesAreModelBlocked()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var messages = new List<ZellijSampleModalMessage>();
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path))
            {
                ModelCatalogLoaderForTesting = (_, _) => throw new InvalidOperationException("catalog unavailable"),
                ModalDialogForTesting = (_, message) =>
                {
                    messages.Add(message);
                    return Task.CompletedTask;
                },
            };
            window.Tabs[0].Panes[0].RestoredSessionId = "ses-restored-failing";
            StubSeededPaneLifecycle(window, startOverride: (pane, _, _) => pane.Id == "a-1"
                ? throw new InvalidOperationException("restored seeded failure")
                : Task.CompletedTask);

            window.Show();
            await WaitForDefaultStartupAsync(window);

            Assert.True(window.Tabs[0].Panes[0].StartupFailed);
            Assert.Equal(ZellijSampleStartupFailureKind.RuntimeStartupFailed, window.Tabs[0].Panes[0].StartupFailureKind);
            Assert.All(window.Tabs.SelectMany(tab => tab.Panes).Skip(1), pane => Assert.Equal(ZellijSampleStartupFailureKind.ConfigurationBlocked, pane.StartupFailureKind));
            Assert.Contains("1 failed (Operator)", window.StatusText, StringComparison.Ordinal);
            Assert.Contains("configuration-blocked", window.StatusText, StringComparison.Ordinal);
            var message = Assert.Single(messages);
            Assert.Contains("Default pane startup failures", message.Title, StringComparison.Ordinal);
            Assert.Contains("Pane: Operator (a-1)", message.Details, StringComparison.Ordinal);
            Assert.Contains("restored seeded failure", message.Details, StringComparison.Ordinal);
            Assert.DoesNotContain("Reviewer", message.Message, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WindowCloseAbsorbsParallelDefaultSeededStartupOperations()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            var expectedPaneIds = window.Tabs.SelectMany(tab => tab.Panes).Select(pane => pane.Id).ToArray();
            var attempts = new List<string>();
            var releaseStartup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var messages = new List<ZellijSampleModalMessage>();
            window.ModalDialogForTesting = (_, message) =>
            {
                messages.Add(message);
                return Task.CompletedTask;
            };
            StubSeededPaneLifecycle(window, startOverride: (pane, _, cancellationToken) =>
            {
                attempts.Add(pane.Id);
                return releaseStartup.Task.WaitAsync(cancellationToken);
            });

            window.Show();
            await WaitUntilAsync(() => attempts.Count == expectedPaneIds.Length
                && window.Tabs.SelectMany(tab => tab.Panes).All(pane => pane.IsOperationInProgress));

            window.Close();
            await WaitUntilAsync(() => !window.IsVisible
                && window.Tabs.SelectMany(tab => tab.Panes).All(pane => !pane.IsOperationInProgress));
            releaseStartup.TrySetResult();

            Assert.False(window.IsVisible);
            Assert.Empty(messages);
            Assert.All(window.Tabs.SelectMany(tab => tab.Panes), pane => Assert.False(pane.IsOperationInProgress));
            Assert.Equal(expectedPaneIds.Order(StringComparer.Ordinal), attempts.Order(StringComparer.Ordinal));

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            await WaitForRenderHydrationAsync(window);

            Assert.False(window.WorkspaceHeadersOnLeft);
            var workspaceCard = Assert.Single(FindControls<Border>(window, "Workspace header card"));
            var workspaceContent = FindControl<Grid>(window, "Workspace header content");
            var workspaceScroller = FindControl<ScrollViewer>(window, "Workspace header scroll viewer");
            var workspaceControls = FindControl<WrapPanel>(window, "Workspace header controls");
            var workspaceControlsSeparator = FindControl<Border>(window, "Workspace controls separator");
            var workspaceButtons = FindControl<StackPanel>(window, "Workspace header buttons");
            Assert.Empty(FindControls<Border>(window, "Fixed workspace bar controls"));
            Assert.Empty(FindControls<Border>(window, "Top workspace tabs"));
            Assert.Empty(FindControls<Border>(window, "Left workspace list"));
            Assert.Equal(Orientation.Horizontal, workspaceButtons.Orientation);
            Assert.Single(workspaceContent.RowDefinitions);
            Assert.Equal(3, workspaceContent.ColumnDefinitions.Count);
            Assert.Equal(GridLength.Star, workspaceContent.ColumnDefinitions[2].Width);
            Assert.Same(workspaceButtons, workspaceScroller.Content);
            Assert.Equal(ScrollBarVisibility.Auto, workspaceScroller.HorizontalScrollBarVisibility);
            Assert.Equal(ScrollBarVisibility.Disabled, workspaceScroller.VerticalScrollBarVisibility);
            Assert.Equal(new Thickness(2, 2, 2, 0), workspaceCard.Padding);
            Assert.Equal(new Thickness(0), workspaceCard.BorderThickness);
            Assert.Equal(new CornerRadius(0), workspaceCard.CornerRadius);
            Assert.False(workspaceCard.ClipToBounds);
            Assert.False(workspaceCard.Focusable);
            Assert.False(workspaceContent.Focusable);
            Assert.Equal(0, workspaceButtons.Spacing);
            Assert.False(workspaceButtons.Focusable);
            Assert.False(workspaceControls.Focusable);
            Assert.Contains("zellijWorkspaceControls", workspaceControls.Classes);
            Assert.Equal(24, workspaceControls.Height);
            Assert.Equal(new Thickness(0, 1), workspaceControls.Margin);
            AssertAligned(24, workspaceControls.Bounds.Height);
            AssertAligned(26, workspaceControls.Bounds.Height + workspaceControls.Margin.Top + workspaceControls.Margin.Bottom);
            Assert.True(workspaceControlsSeparator.IsVisible);
            Assert.Equal(1, workspaceControlsSeparator.Width);
            Assert.Equal(26, workspaceControlsSeparator.Height);
            AssertAligned(26, workspaceControlsSeparator.Bounds.Height);
            Assert.False(workspaceControlsSeparator.Focusable);
            Assert.False(workspaceControlsSeparator.IsHitTestVisible);
            AssertDescendantOf(workspaceControls, workspaceCard);
            AssertDescendantOf(workspaceControlsSeparator, workspaceCard);
            AssertDescendantOf(workspaceButtons, workspaceCard);
            Assert.Same(workspaceContent, workspaceControls.Parent);
            Assert.Same(workspaceContent, workspaceControlsSeparator.Parent);
            Assert.Same(workspaceContent, workspaceScroller.Parent);
            var placementButton = FindButton(window, "Toggle workspace headers top or left");
            var addPaneButton = FindButton(window, "Add pane to active sample tab");
            var layoutSelector = FindControl<ComboBox>(window, "Zellij swap layout selector");
            Assert.Contains("zellijChromeButton", placementButton.Classes);
            Assert.Contains("zellijWorkspaceAction", placementButton.Classes);
            Assert.Equal(24, placementButton.Width);
            Assert.Equal(24, placementButton.Height);
            Assert.Equal(24, placementButton.MinWidth);
            Assert.Equal(24, placementButton.MinHeight);
            Assert.Equal(new Thickness(0), placementButton.Padding);
            AssertAligned(24, placementButton.Bounds.Height);
            Assert.NotNull(ToolTip.GetTip(placementButton));
            Assert.Contains("zellijChromeButton", addPaneButton.Classes);
            Assert.Equal(new Thickness(5, 0), addPaneButton.Padding);
            Assert.Equal(24, addPaneButton.Height);
            Assert.Equal(24, addPaneButton.MinHeight);
            AssertAligned(24, addPaneButton.Bounds.Height);
            Assert.NotNull(ToolTip.GetTip(addPaneButton));
            Assert.Contains("zellijChromeCombo", layoutSelector.Classes);
            Assert.Equal(new Thickness(4, 0), layoutSelector.Padding);
            Assert.Equal(134, layoutSelector.MinWidth);
            Assert.Equal(150, layoutSelector.MaxWidth);
            Assert.True(double.IsNaN(layoutSelector.Width));
            Assert.Equal(24, layoutSelector.Height);
            Assert.Equal(24, layoutSelector.MinHeight);
            AssertAligned(24, layoutSelector.Bounds.Height);
            Assert.NotNull(ToolTip.GetTip(layoutSelector));
            Assert.Empty(FindButtons(window, "Edit active workspace path"));
            Assert.Empty(FindButtons(window, "Edit workspace path for Workspace A"));
            var selectWorkspaceA = FindButton(window, "Select workspace Workspace A");
            var removeWorkspaceA = FindButton(window, "Hold to remove workspace Workspace A");
            var selectWorkspaceB = FindButton(window, "Select workspace Workspace B");
            var removeWorkspaceB = FindButton(window, "Hold to remove workspace Workspace B");
            var addWorkspace = FindButton(window, "Add workspace");
            Assert.Empty(FindButtons(window, "Open workspace menu for Workspace A"));
            Assert.Empty(FindButtons(window, "Open workspace menu for Workspace B"));
            Assert.DoesNotContain(workspaceButtons.GetVisualDescendants().OfType<Button>(), button => string.Equals(button.Content as string, "⋮", StringComparison.Ordinal));
            Assert.Contains("zellijChromeButton", selectWorkspaceA.Classes);
            Assert.Contains("zellijWorkspaceSelect", selectWorkspaceA.Classes);
            Assert.Contains("zellijChromeActive", selectWorkspaceA.Classes);
            Assert.Equal(new Thickness(10, 2), selectWorkspaceA.Padding);
            Assert.Equal(FontWeight.Normal, selectWorkspaceA.FontWeight);
            Assert.Equal(26, selectWorkspaceA.MinHeight);
            AssertAligned(26, selectWorkspaceA.Bounds.Height);
            Assert.NotNull(ToolTip.GetTip(selectWorkspaceA));
            Assert.Contains("zellijChromeButton", selectWorkspaceB.Classes);
            Assert.Contains("zellijWorkspaceSelect", selectWorkspaceB.Classes);
            Assert.DoesNotContain("zellijChromeActive", selectWorkspaceB.Classes);
            Assert.Equal(new Thickness(10, 2), selectWorkspaceB.Padding);
            Assert.Equal(FontWeight.Normal, selectWorkspaceB.FontWeight);
            Assert.Equal(26, selectWorkspaceB.MinHeight);
            var localWorkspaceLabel = $"Windows/local · {Path.GetFullPath(workspace.Path)}";
            AssertAligned(26, selectWorkspaceB.Bounds.Height);
            Assert.Equal(new[] { localWorkspaceLabel, "Rename workspace", "Change workspace path", "Change default model...", "Workspace icon" }, GetWorkspaceMenuItems(selectWorkspaceA).Select(item => item.Header).Cast<string>().ToArray());
            Assert.Equal(new[] { localWorkspaceLabel, "Rename workspace", "Change workspace path", "Change default model...", "Workspace icon" }, GetWorkspaceMenuItems(selectWorkspaceB).Select(item => item.Header).Cast<string>().ToArray());
            Assert.Contains("zellijWorkspaceHoldClose", removeWorkspaceA.Classes);
            Assert.True(removeWorkspaceA.IsEnabled);
            Assert.Equal(HoldToCloseButton.CompactSize, removeWorkspaceA.Width);
            Assert.Equal(HoldToCloseButton.CompactSize, removeWorkspaceA.Height);
            Assert.NotNull(ToolTip.GetTip(removeWorkspaceA));
            Assert.Contains("zellijWorkspaceHoldClose", removeWorkspaceB.Classes);
            Assert.Contains("zellijChromeButton", addWorkspace.Classes);
            Assert.Contains("zellijWorkspaceAdd", addWorkspace.Classes);
            Assert.Equal("+", addWorkspace.Content);
            Assert.Equal("Add workspace", AutomationProperties.GetName(addWorkspace));
            Assert.Equal(new Thickness(7, 2), addWorkspace.Padding);
            Assert.Equal(24, addWorkspace.MinWidth);
            Assert.Equal(26, addWorkspace.MinHeight);
            AssertAligned(26, addWorkspace.Bounds.Height);
            Assert.NotNull(ToolTip.GetTip(addWorkspace));
            var headerButtons = FindControl<StackPanel>(window, "Workspace header buttons");
            Assert.Equal(3, headerButtons.Children.Count);
            Assert.Equal("Workspace header item Workspace A", AutomationProperties.GetName(headerButtons.Children[0]));
            Assert.Equal("Workspace header item Workspace B", AutomationProperties.GetName(headerButtons.Children[1]));
            Assert.Equal("Add workspace", AutomationProperties.GetName(headerButtons.Children[2]));
            var workspaceItemA = Assert.IsType<Border>(headerButtons.Children[0]);
            var workspaceItemB = Assert.IsType<Border>(headerButtons.Children[1]);
            Assert.Contains("zellijWorkspaceRow", workspaceItemA.Classes);
            Assert.Contains("zellijWorkspaceTab", workspaceItemA.Classes);
            Assert.Contains("zellijWorkspaceHorizontalTab", workspaceItemA.Classes);
            Assert.Contains("zellijWorkspaceTabActive", workspaceItemA.Classes);
            Assert.Contains("zellijChromeActive", workspaceItemA.Classes);
            Assert.DoesNotContain("zellijWorkspaceTabBubble", workspaceItemA.Classes);
            Assert.DoesNotContain("zellijWorkspaceDividerAfter", workspaceItemA.Classes);
            AssertWorkspaceHeaderItemHasNoActivityBadge(workspaceItemA);
            Assert.False(workspaceItemA.Focusable);
            Assert.Equal(26, workspaceItemA.MinHeight);
            Assert.Equal(new Thickness(2, 0), workspaceItemA.Padding);
            Assert.NotNull(ToolTip.GetTip(workspaceItemA));
            Assert.Contains("zellijWorkspaceRow", workspaceItemB.Classes);
            Assert.Contains("zellijWorkspaceTab", workspaceItemB.Classes);
            Assert.Contains("zellijWorkspaceHorizontalTab", workspaceItemB.Classes);
            Assert.Contains("zellijWorkspaceTabInactive", workspaceItemB.Classes);
            Assert.DoesNotContain("zellijWorkspaceDividerAfter", workspaceItemB.Classes);
            Assert.DoesNotContain("zellijWorkspaceTabBubble", workspaceItemB.Classes);
            Assert.DoesNotContain("zellijChromeActive", workspaceItemB.Classes);
            AssertWorkspaceHeaderItemHasNoActivityBadge(workspaceItemB);
            Assert.False(workspaceItemB.Focusable);
            Assert.Equal(26, workspaceItemB.MinHeight);
            Assert.Equal(new Thickness(2, 0), workspaceItemB.Padding);
            Assert.Same(workspaceControls, placementButton.Parent);
            Assert.Same(workspaceControls, addPaneButton.Parent);
            Assert.Same(workspaceControls, layoutSelector.Parent);
            Assert.Empty(FindControls<Border>(window, "Sample pane layout frame"));

            var root = Assert.IsType<Grid>(window.Content);
            Assert.Equal(ThinPaneThickness, root.Margin);
            Assert.Equal(0, root.RowSpacing);
            Assert.Equal(0, root.ColumnSpacing);
            var paneLayoutHost = FindControl<Grid>(window, "Sample pane layout host");
            Assert.Same(root, paneLayoutHost.Parent);
            Assert.Same(root, workspaceCard.Parent);
            Assert.Equal(0, Grid.GetRow(workspaceCard));
            Assert.Equal(1, Grid.GetRowSpan(workspaceCard));
            Assert.Equal(0, Grid.GetColumn(workspaceCard));
            Assert.Equal(2, Grid.GetColumnSpan(workspaceCard));
            Assert.Equal(ThinPaneGap, paneLayoutHost.RowSpacing);
            Assert.Equal(ThinPaneGap, paneLayoutHost.ColumnSpacing);
            Assert.Equal(1, Grid.GetRow(paneLayoutHost));
            Assert.Equal(1, Grid.GetRowSpan(paneLayoutHost));
            Assert.Equal(0, Grid.GetColumn(paneLayoutHost));
            Assert.Equal(2, Grid.GetColumnSpan(paneLayoutHost));

            var firstPane = FindControl<OpenCodeControl>(window, "Sample pane Operator");
            var workspaceCardTopLeft = GetTopLeft(workspaceCard, root);
            var paneLayoutHostTopLeft = GetTopLeft(paneLayoutHost, root);
            var firstPaneTopLeft = GetTopLeft(firstPane, root);
            AssertAligned(workspaceCardTopLeft.X, paneLayoutHostTopLeft.X);
            AssertAligned(paneLayoutHostTopLeft.X, firstPaneTopLeft.X);
            AssertAligned(paneLayoutHostTopLeft.Y, firstPaneTopLeft.Y);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => AutomationProperties.GetName(button) == "Previous Zellij layout");
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => AutomationProperties.GetName(button) == "Next Zellij layout");
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Zellij sample host");
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), text => text.Text?.StartsWith("Host-owned tabs", StringComparison.Ordinal) == true);

            removeWorkspaceB.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.Equal("Workspace A", window.ActiveTab.Title);

            selectWorkspaceB.Focus();
            Assert.True(selectWorkspaceB.IsFocused);
            selectWorkspaceB.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForRenderHydrationAsync(window);

            Assert.Equal("Workspace B", window.ActiveTab.Title);
            Assert.DoesNotContain("zellijChromeActive", FindButton(window, "Select workspace Workspace A").Classes);
            var activeWorkspaceB = FindButton(window, "Select workspace Workspace B");
            Assert.Contains("zellijChromeActive", activeWorkspaceB.Classes);
            Assert.True(activeWorkspaceB.IsFocused);
            Assert.DoesNotContain("zellijWorkspaceDividerAfter", Assert.IsType<Border>(headerButtons.Children[0]).Classes);
            Assert.DoesNotContain("zellijWorkspaceDividerAfter", Assert.IsType<Border>(headerButtons.Children[1]).Classes);

            await CloseShownWindowAndDrainAsync(window);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceFocusRestoreUsesWorkspaceIdWhenAutomationNamesAreDuplicated()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            await WaitForRenderHydrationAsync(window);

            window.Tabs[1].Title = window.Tabs[0].Title;
            window.ToggleWorkspaceHeaderPlacement();
            await WaitForRenderHydrationAsync(window);

            var duplicateWorkspaceButtons = FindButtons(window, "Select workspace Workspace A");
            Assert.Equal(2, duplicateWorkspaceButtons.Length);

            var workspaceBButton = duplicateWorkspaceButtons[1];
            workspaceBButton.Focus();
            Assert.True(workspaceBButton.IsFocused);
            workspaceBButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForRenderHydrationAsync(window);

            Assert.Equal("tab-b", window.ActiveTab.Id);
            duplicateWorkspaceButtons = FindButtons(window, "Select workspace Workspace A");
            var activeWorkspaceButton = Assert.Single(duplicateWorkspaceButtons.Where(button => button.Classes.Contains("zellijChromeActive")));
            Assert.True(activeWorkspaceButton.IsFocused);
            Assert.All(duplicateWorkspaceButtons.Where(button => !ReferenceEquals(button, activeWorkspaceButton)), button => Assert.False(button.IsFocused));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceHeaderUnreadDotAggregatesOperatorInputPaneStateIncludingUnmountedStackedPanesWithoutPersistence()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Width = 420;
            window.SelectLayout("stacked");
            window.Show();
            await WaitForRenderHydrationAsync(window);

            var mountedPaneIds = GetMountedPaneIds(window).ToHashSet(StringComparer.Ordinal);
            var unreadPane = window.Tabs[0].Panes.FirstOrDefault(pane => !mountedPaneIds.Contains(pane.Id));
            Assert.NotNull(unreadPane);
            unreadPane.HasUnreadOperatorInput = true;
            window.SelectTab(1);
            window.SelectTab(0);
            await WaitForRenderHydrationAsync(window);

            Assert.DoesNotContain(unreadPane.Id, GetMountedPaneIds(window));
            var workspaceAUnreadDot = Assert.Single(FindControls<Border>(window, "Unread operator input in Workspace A"));
            Assert.Contains("zellijUnreadDot", workspaceAUnreadDot.Classes);
            Assert.Equal(6, workspaceAUnreadDot.Width);
            Assert.Equal(6, workspaceAUnreadDot.Height);
            Assert.False(workspaceAUnreadDot.Focusable);
            Assert.False(workspaceAUnreadDot.IsHitTestVisible);
            AssertBrushColor(workspaceAUnreadDot.Background, "#7AA2F7", "Workspace unread dot background");
            Assert.Equal("Contains unread operator input pane.", AutomationProperties.GetHelpText(workspaceAUnreadDot));
            Assert.Equal("Contains unread operator input pane", ToolTip.GetTip(workspaceAUnreadDot));
            Assert.Empty(FindControls<Border>(window, "Unread operator input in Workspace B"));
            Assert.Contains("Contains unread operator input pane", AutomationProperties.GetHelpText(FindButton(window, "Select workspace Workspace A")) ?? string.Empty, StringComparison.Ordinal);
            Assert.DoesNotContain("Contains unread operator input pane", AutomationProperties.GetHelpText(FindButton(window, "Select workspace Workspace B")) ?? string.Empty, StringComparison.Ordinal);
            Assert.DoesNotContain("Unread", JsonSerializer.Serialize(window.ExportShellStateForTesting(), new JsonSerializerOptions(JsonSerializerDefaults.Web)), StringComparison.OrdinalIgnoreCase);

            FindButton(window, "Toggle workspace headers top or left").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForRenderHydrationAsync(window);
            Assert.True(window.WorkspaceHeadersOnLeft);
            var leftUnreadDot = Assert.Single(FindControls<Border>(window, "Unread operator input in Workspace A"));
            Assert.Equal(6, leftUnreadDot.Width);
            Assert.Equal(6, leftUnreadDot.Height);
            AssertBrushColor(leftUnreadDot.Background, "#7AA2F7", "Left workspace unread dot background");
            Assert.Contains("Contains unread operator input pane", AutomationProperties.GetHelpText(FindButton(window, "Select workspace Workspace A")) ?? string.Empty, StringComparison.Ordinal);

            unreadPane.HasUnreadOperatorInput = false;
            window.SelectTab(1);
            window.SelectTab(0);
            await WaitForRenderHydrationAsync(window);

            Assert.Empty(FindControls<Border>(window, "Unread operator input in Workspace A"));
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceHeaderUnreadDotUpdatesFromOpenCodeControlPendingApprovalUnreadEvent()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            await WaitForRenderHydrationAsync(window);

            var pane = window.Tabs[0].Panes[0];
            var session = new ZellijTestSession("ses-unread");
            pane.Control.Session = session;

            session.SetPendingApproval("approval-unread");
            await WaitUntilAsync(() => pane.HasUnreadOperatorInput);
            await WaitForRenderHydrationAsync(window);

            Assert.True(pane.Control.HasUnreadOperatorInput);
            Assert.Single(FindControls<Border>(window, "Unread operator input in Workspace A"));
            Assert.Contains("Contains unread operator input pane", ToolTip.GetTip(FindButton(window, "Select workspace Workspace A"))?.ToString() ?? string.Empty, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceTabShellClickSelectsBlankTabSurfaceAndRestoresSelectFocus()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Width = 420;
            window.Show();
            await Task.Delay(50);

            FindButton(window, "Toggle workspace headers top or left").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(50);
            var workspaceItemB = FindWorkspaceHeaderItem(window, "Workspace B");
            var selectWorkspaceB = FindButton(window, "Select workspace Workspace B");
            var closeWorkspaceB = FindButton(window, "Hold to remove workspace Workspace B");
            var shellClickPoint = BlankWorkspaceShellPoint(workspaceItemB, selectWorkspaceB, closeWorkspaceB, window);

            window.MouseDown(shellClickPoint, MouseButton.Left, RawInputModifiers.LeftMouseButton);
            await Task.Delay(50);

            Assert.Equal("Workspace B", window.ActiveTab.Title);
            var restoredSelectWorkspaceB = FindButton(window, "Select workspace Workspace B");
            Assert.True(restoredSelectWorkspaceB.IsFocused);
            Assert.False(workspaceItemB.Focusable);
            Assert.DoesNotContain("zellijChromeActive", selectWorkspaceB.Classes);
            window.MouseUp(shellClickPoint, MouseButton.Left, RawInputModifiers.None);
            await Task.Delay(50);
            Assert.Equal("Workspace B", window.ActiveTab.Title);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceTabShellClickExcludesCloseTargetEvenWhenCloseIsDisabled()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);

            var closeWorkspaceB = Assert.IsType<HoldToCloseButton>(FindButton(window, "Hold to remove workspace Workspace B"));
            var closePoint = CenterOf(closeWorkspaceB, window);

            window.MouseDown(closePoint, MouseButton.Left, RawInputModifiers.LeftMouseButton);
            window.MouseUp(closePoint, MouseButton.Left, RawInputModifiers.None);
            await Task.Delay(50);

            Assert.Equal("Workspace A", window.ActiveTab.Title);
            Assert.Equal(2, window.Tabs.Count);

            closeWorkspaceB.IsEnabled = false;
            window.MouseDown(closePoint, MouseButton.Left, RawInputModifiers.LeftMouseButton);
            window.MouseUp(closePoint, MouseButton.Left, RawInputModifiers.None);
            await Task.Delay(50);

            Assert.Equal("Workspace A", window.ActiveTab.Title);
            Assert.Equal(2, window.Tabs.Count);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceHeaderSelectHoverIsNeutralizedWhileCloseHoverStaysDistinct()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);

            var workspaceItemB = FindWorkspaceHeaderItem(window, "Workspace B");
            var selectWorkspaceB = FindButton(window, "Select workspace Workspace B");
            var selectPresenter = FindTemplatePresenter(selectWorkspaceB);

            window.MouseMove(CenterOf(selectWorkspaceB, window), RawInputModifiers.None);
            await Task.Delay(50);
            selectWorkspaceB.Focus();
            Assert.True(selectWorkspaceB.IsFocused);

            AssertBrushColor(workspaceItemB.Background, "#111A27", "Inactive workspace tab hover background");
            Assert.Equal(new CornerRadius(8, 8, 0, 0), workspaceItemB.CornerRadius);
            Assert.Equal(Colors.Transparent, BrushColor(workspaceItemB.BorderBrush));
            Assert.Equal(Colors.Transparent, BrushColor(selectWorkspaceB.Background));
            Assert.Equal(Colors.Transparent, BrushColor(selectPresenter.Background));
            Assert.Equal(Colors.Transparent, BrushColor(selectWorkspaceB.BorderBrush));
            Assert.Equal(Colors.Transparent, BrushColor(selectPresenter.BorderBrush));
            Assert.DoesNotContain("zellijWorkspaceFocus", selectWorkspaceB.Classes);

            AssertStyleTextContains("Button.zellijWorkspaceHoldClose:pointerover", "#FCA5A5");
            Assert.Equal("Workspace A", window.ActiveTab.Title);

            FindButton(window, "Toggle workspace headers top or left").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(50);

            var leftWorkspaceItemB = FindWorkspaceHeaderItem(window, "Workspace B");
            var leftSelectWorkspaceB = FindButton(window, "Select workspace Workspace B");
            var leftSelectPresenter = FindTemplatePresenter(leftSelectWorkspaceB);
            window.MouseMove(CenterOf(leftSelectWorkspaceB, window), RawInputModifiers.None);
            await Task.Delay(50);

            Assert.Contains("zellijWorkspaceVerticalTab", leftWorkspaceItemB.Classes);
            Assert.Contains("zellijWorkspaceTabInactive", leftWorkspaceItemB.Classes);
            AssertBrushColor(leftWorkspaceItemB.Background, "#111A27", "Inactive left workspace tab hover background");
            Assert.Equal(new CornerRadius(8, 0, 0, 8), leftWorkspaceItemB.CornerRadius);
            Assert.Equal(Colors.Transparent, BrushColor(leftWorkspaceItemB.BorderBrush));
            Assert.Equal(Colors.Transparent, BrushColor(leftSelectWorkspaceB.Background));
            Assert.Equal(Colors.Transparent, BrushColor(leftSelectPresenter.Background));
            Assert.Equal(Colors.Transparent, BrushColor(leftSelectWorkspaceB.BorderBrush));
            Assert.Equal(Colors.Transparent, BrushColor(leftSelectPresenter.BorderBrush));
            Assert.Equal("Workspace A", window.ActiveTab.Title);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceHeaderSelectionDoesNotShiftTabBounds()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            var tabs = Assert.IsType<List<ZellijSampleTab>>(window.Tabs);
            tabs.Add(new ZellijSampleTab("tab-c", "Workspace C", workspace.Path, [new ZellijSamplePane("c-1", "Operator")])
            {
                SelectedLayoutName = "test1",
            });
            StubSeededPaneLifecycle(window);
            window.SelectTab(0);
            window.Show();
            await WaitUntilAsync(() => window.Tabs
                .Take(2)
                .SelectMany(tab => tab.Panes)
                .All(pane => !pane.IsOperationInProgress && (pane.IsStarted || pane.StartupFailed)));
            await WaitForRenderHydrationAsync(window);

            var root = Assert.IsType<Grid>(window.Content);
            var topBefore = GetWorkspaceHeaderBounds(window, root, "Workspace A", "Workspace B", "Workspace C");
            window.SelectTab(1);
            await WaitForRenderHydrationAsync(window);
            var topAfter = GetWorkspaceHeaderBounds(window, root, "Workspace A", "Workspace B", "Workspace C");

            AssertStableBounds(topBefore, topAfter);
            Assert.All(topAfter.Values, bounds => Assert.InRange(bounds.Height, 26, 28));

            FindButton(window, "Toggle workspace headers top or left").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForRenderHydrationAsync(window);
            var leftBefore = GetWorkspaceHeaderBounds(window, root, "Workspace A", "Workspace B", "Workspace C");
            window.SelectTab(0);
            await WaitForRenderHydrationAsync(window);
            var leftAfter = GetWorkspaceHeaderBounds(window, root, "Workspace A", "Workspace B", "Workspace C");

            AssertStableBounds(leftBefore, leftAfter);
            Assert.All(leftAfter.Values, bounds => Assert.InRange(bounds.Height, 26, 28));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task OpenCodeControlDuplicateAutomationNameDoesNotRestoreSampleChromeFocus()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);

            var operatorPane = FindControl<OpenCodeControl>(window, "Sample pane Operator");
            operatorPane.Focusable = true;
            AutomationProperties.SetName(operatorPane, "Select workspace Workspace B");
            operatorPane.Focus();
            Assert.True(operatorPane.IsFocused);

            window.SelectTab(1);

            Assert.Equal("tab-b", window.ActiveTab.Id);
            Assert.False(FindButton(window, "Select workspace Workspace B").IsFocused);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceHeaderToggleMovesHeadersToLeftRailAndPreservesPaneState()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);

            var root = Assert.IsType<Grid>(window.Content);
            var workspaceCard = FindControl<Border>(window, "Workspace header card");
            var workspaceContent = FindControl<Grid>(window, "Workspace header content");
            var workspaceScroller = FindControl<ScrollViewer>(window, "Workspace header scroll viewer");
            var workspaceControls = FindControl<WrapPanel>(window, "Workspace header controls");
            var workspaceControlsSeparator = FindControl<Border>(window, "Workspace controls separator");
            var workspaceButtons = FindControl<StackPanel>(window, "Workspace header buttons");
            var paneLayoutHost = FindControl<Grid>(window, "Sample pane layout host");
            Assert.Empty(FindControls<Border>(window, "Sample pane layout frame"));
            Assert.Same(root, paneLayoutHost.Parent);
            Assert.Same(root, workspaceCard.Parent);
            AssertDescendantOf(workspaceControls, workspaceCard);
            AssertDescendantOf(workspaceButtons, workspaceCard);
            const string longWorkspaceTitle = "Workspace With A Very Long Review Lane Name";
            Assert.True(window.RenameWorkspace("tab-b", longWorkspaceTitle));

            FindButton(window, "Toggle workspace headers top or left").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.True(window.WorkspaceHeadersOnLeft);
            Assert.Empty(FindControls<Border>(window, "Top workspace tabs"));
            Assert.Empty(FindControls<Border>(window, "Left workspace list"));
            Assert.Same(workspaceCard, FindControl<Border>(window, "Workspace header card"));
            Assert.Equal(Orientation.Vertical, workspaceButtons.Orientation);
            Assert.Equal(3, workspaceContent.RowDefinitions.Count);
            Assert.Single(workspaceContent.ColumnDefinitions);
            Assert.Equal(GridLength.Star, workspaceContent.RowDefinitions[2].Height);
            Assert.Same(workspaceButtons, workspaceScroller.Content);
            Assert.Equal(ScrollBarVisibility.Disabled, workspaceScroller.HorizontalScrollBarVisibility);
            Assert.Equal(ScrollBarVisibility.Auto, workspaceScroller.VerticalScrollBarVisibility);
            Assert.Equal(206, workspaceCard.Width);
            Assert.Equal(new Thickness(4, 4, 0, 4), workspaceCard.Padding);
            Assert.Equal(new Thickness(0), workspaceCard.BorderThickness);
            Assert.Equal(24, workspaceControls.Height);
            Assert.Equal(new Thickness(0, 1), workspaceControls.Margin);
            AssertAligned(24, workspaceControls.Bounds.Height);
            AssertAligned(26, workspaceControls.Bounds.Height + workspaceControls.Margin.Top + workspaceControls.Margin.Bottom);
            Assert.Equal(24, FindButton(window, "Toggle workspace headers top or left").Height);
            Assert.Equal(24, FindButton(window, "Toggle workspace headers top or left").MinHeight);
            AssertAligned(24, FindButton(window, "Toggle workspace headers top or left").Bounds.Height);
            Assert.Equal(24, FindButton(window, "Add pane to active sample tab").Height);
            Assert.Equal(24, FindButton(window, "Add pane to active sample tab").MinHeight);
            AssertAligned(24, FindButton(window, "Add pane to active sample tab").Bounds.Height);
            Assert.Equal(24, FindControl<ComboBox>(window, "Zellij swap layout selector").Height);
            Assert.Equal(24, FindControl<ComboBox>(window, "Zellij swap layout selector").MinHeight);
            AssertAligned(24, FindControl<ComboBox>(window, "Zellij swap layout selector").Bounds.Height);
            Assert.Equal(62, FindButton(window, "Add pane to active sample tab").Width);
            Assert.Equal(62, FindButton(window, "Add pane to active sample tab").MinWidth);
            Assert.Equal(62, FindButton(window, "Add pane to active sample tab").MaxWidth);
            Assert.Equal(96, FindControl<ComboBox>(window, "Zellij swap layout selector").Width);
            Assert.Equal(96, FindControl<ComboBox>(window, "Zellij swap layout selector").MinWidth);
            Assert.Equal(96, FindControl<ComboBox>(window, "Zellij swap layout selector").MaxWidth);
            Assert.True(
                FindButton(window, "Toggle workspace headers top or left").Width
                + FindButton(window, "Add pane to active sample tab").Width
                + FindControl<ComboBox>(window, "Zellij swap layout selector").Width
                <= workspaceCard.Width - workspaceCard.Padding.Left - workspaceCard.Padding.Right);
            Assert.False(workspaceCard.Focusable);
            Assert.False(workspaceContent.Focusable);
            Assert.False(workspaceControls.Focusable);
            Assert.False(workspaceControlsSeparator.IsVisible);
            Assert.Equal(0, workspaceControlsSeparator.Width);
            Assert.Equal(0, workspaceControlsSeparator.Height);
            Assert.False(workspaceButtons.Focusable);
            Assert.Same(workspaceContent, workspaceControls.Parent);
            Assert.Same(workspaceContent, workspaceControlsSeparator.Parent);
            Assert.Same(workspaceContent, workspaceScroller.Parent);
            Assert.Equal(0, Grid.GetRow(workspaceCard));
            Assert.Equal(2, Grid.GetRowSpan(workspaceCard));
            Assert.Equal(0, Grid.GetColumn(workspaceCard));
            Assert.Equal(1, Grid.GetColumnSpan(workspaceCard));
            Assert.Equal(0, Grid.GetRow(paneLayoutHost));
            Assert.Equal(2, Grid.GetRowSpan(paneLayoutHost));
            Assert.Equal(1, Grid.GetColumn(paneLayoutHost));
            Assert.Equal(1, Grid.GetColumnSpan(paneLayoutHost));
            var leftHeaderButtons = FindControl<StackPanel>(window, "Workspace header buttons");
            Assert.Equal(3, leftHeaderButtons.Children.Count);
            Assert.Equal("Workspace header item Workspace A", AutomationProperties.GetName(leftHeaderButtons.Children[0]));
            Assert.Equal($"Workspace header item {longWorkspaceTitle}", AutomationProperties.GetName(leftHeaderButtons.Children[1]));
            Assert.Equal("Add workspace", AutomationProperties.GetName(leftHeaderButtons.Children[2]));
            var leftWorkspaceItemA = Assert.IsType<Border>(leftHeaderButtons.Children[0]);
            var leftWorkspaceItemB = Assert.IsType<Border>(leftHeaderButtons.Children[1]);
            Assert.Contains("zellijWorkspaceRow", leftWorkspaceItemA.Classes);
            Assert.Contains("zellijWorkspaceTab", leftWorkspaceItemA.Classes);
            Assert.Contains("zellijWorkspaceVerticalTab", leftWorkspaceItemA.Classes);
            Assert.Contains("zellijWorkspaceTabActive", leftWorkspaceItemA.Classes);
            Assert.DoesNotContain("zellijWorkspaceTabBubble", leftWorkspaceItemA.Classes);
            Assert.DoesNotContain("zellijWorkspaceDividerAfter", leftWorkspaceItemA.Classes);
            Assert.Contains("zellijChromeActive", leftWorkspaceItemA.Classes);
            AssertWorkspaceHeaderItemHasNoActivityBadge(leftWorkspaceItemA);
            Assert.False(leftWorkspaceItemA.Focusable);
            Assert.Equal(26, leftWorkspaceItemA.MinHeight);
            Assert.Contains("zellijChromeButton", FindButton(window, "Select workspace Workspace A").Classes);
            Assert.Contains("zellijWorkspaceSelect", FindButton(window, "Select workspace Workspace A").Classes);
            Assert.Empty(FindButtons(window, "Open workspace menu for Workspace A"));
            Assert.Contains("zellijWorkspaceHoldClose", FindButton(window, "Hold to remove workspace Workspace A").Classes);
            var longSelectButton = FindButton(window, $"Select workspace {longWorkspaceTitle}");
            var longRemoveButton = FindButton(window, $"Hold to remove workspace {longWorkspaceTitle}");
            var longTitleText = Assert.IsType<TextBlock>(longSelectButton.Content);
            Assert.Contains("zellijWorkspaceRow", leftWorkspaceItemB.Classes);
            Assert.Contains("zellijWorkspaceTab", leftWorkspaceItemB.Classes);
            Assert.Contains("zellijWorkspaceVerticalTab", leftWorkspaceItemB.Classes);
            Assert.Contains("zellijWorkspaceTabInactive", leftWorkspaceItemB.Classes);
            Assert.DoesNotContain("zellijWorkspaceDividerAfter", leftWorkspaceItemB.Classes);
            Assert.DoesNotContain("zellijWorkspaceTabBubble", leftWorkspaceItemB.Classes);
            AssertWorkspaceHeaderItemHasNoActivityBadge(leftWorkspaceItemB);
            Assert.False(leftWorkspaceItemB.Focusable);
            Assert.Equal(new Thickness(2, 0), leftWorkspaceItemB.Padding);
            Assert.All(leftHeaderButtons.Children.OfType<Border>(), item => Assert.DoesNotContain("zellijWorkspaceDividerAfter", item.Classes));
            Assert.Equal(144, longSelectButton.MaxWidth);
            Assert.Equal(126, longTitleText.MaxWidth);
            Assert.Equal(HoldToCloseButton.CompactSize, longRemoveButton.Width);
            Assert.True(longSelectButton.MaxWidth + longRemoveButton.Width + longRemoveButton.Margin.Left + longRemoveButton.Margin.Right <= workspaceCard.Width - workspaceCard.Padding.Left - workspaceCard.Padding.Right);
            Assert.Equal("Workspace A", window.ActiveTab.Title);
            Assert.Equal("test2", window.CurrentArrangement.LayoutName);
            Assert.Equal(5, window.VisibleControls.Count);
            Assert.All(window.VisibleControls, control => Assert.Null(control.Session));

            FindButton(window, "Toggle workspace headers top or left").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.False(window.WorkspaceHeadersOnLeft);
            Assert.Same(workspaceCard, FindControl<Border>(window, "Workspace header card"));
            Assert.Equal(Orientation.Horizontal, workspaceButtons.Orientation);
            Assert.Single(workspaceContent.RowDefinitions);
            Assert.Equal(3, workspaceContent.ColumnDefinitions.Count);
            Assert.Equal(GridLength.Star, workspaceContent.ColumnDefinitions[2].Width);
            Assert.Equal(ScrollBarVisibility.Auto, workspaceScroller.HorizontalScrollBarVisibility);
            Assert.Equal(ScrollBarVisibility.Disabled, workspaceScroller.VerticalScrollBarVisibility);
            Assert.True(workspaceControlsSeparator.IsVisible);
            Assert.Equal(1, workspaceControlsSeparator.Width);
            Assert.Equal(26, workspaceControlsSeparator.Height);
            AssertAligned(26, workspaceControlsSeparator.Bounds.Height);
            Assert.True(double.IsNaN(workspaceCard.Width));
            Assert.Equal(new Thickness(2, 2, 2, 0), workspaceCard.Padding);
            Assert.Equal(new Thickness(0), workspaceCard.BorderThickness);
            Assert.Equal(24, workspaceControls.Height);
            Assert.Equal(new Thickness(0, 1), workspaceControls.Margin);
            AssertAligned(24, workspaceControls.Bounds.Height);
            AssertAligned(26, workspaceControls.Bounds.Height + workspaceControls.Margin.Top + workspaceControls.Margin.Bottom);
            Assert.True(double.IsNaN(FindButton(window, "Add pane to active sample tab").Width));
            Assert.Equal(0, FindButton(window, "Add pane to active sample tab").MinWidth);
            Assert.True(double.IsPositiveInfinity(FindButton(window, "Add pane to active sample tab").MaxWidth));
            Assert.True(double.IsNaN(FindControl<ComboBox>(window, "Zellij swap layout selector").Width));
            Assert.Equal(134, FindControl<ComboBox>(window, "Zellij swap layout selector").MinWidth);
            Assert.Equal(150, FindControl<ComboBox>(window, "Zellij swap layout selector").MaxWidth);
            Assert.Equal(0, Grid.GetRow(workspaceCard));
            Assert.Equal(1, Grid.GetRowSpan(workspaceCard));
            Assert.Equal(0, Grid.GetColumn(workspaceCard));
            Assert.Equal(2, Grid.GetColumnSpan(workspaceCard));
            Assert.Equal(1, Grid.GetRow(paneLayoutHost));
            Assert.Equal(1, Grid.GetRowSpan(paneLayoutHost));
            Assert.Equal(0, Grid.GetColumn(paneLayoutHost));
            Assert.Equal(2, Grid.GetColumnSpan(paneLayoutHost));

            await CloseShownWindowAndDrainAsync(window);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceEditorDialogContainsTypablePathAndBrowseAffordance()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            var dialog = window.CreateWorkspaceEditorDialogForTesting(0);
            dialog.Show();
            await Task.Delay(50);

            Assert.True(dialog.CanResize);
            Assert.Equal(520, dialog.Height);
            var dialogShell = Assert.IsType<Border>(dialog.Content);
            var scroller = Assert.IsType<ScrollViewer>(dialogShell.Child);
            Assert.Equal(ScrollBarVisibility.Auto, scroller.VerticalScrollBarVisibility);
            Assert.Equal(ScrollBarVisibility.Disabled, scroller.HorizontalScrollBarVisibility);
            var pathBox = FindControl<TextBox>(dialog, "Workspace path editor for Workspace A");
            Assert.Equal(workspace.Path, pathBox.Text);
            Assert.NotNull(FindButton(dialog, "Browse workspace folder for Workspace A"));
            Assert.NotNull(FindButton(dialog, "Apply workspace path for Workspace A"));
            Assert.NotNull(FindButton(dialog, "Cancel workspace path edit for Workspace A"));
            Assert.NotNull(FindControl<TextBlock>(dialog, "Workspace browse status for Workspace A"));
            AssertWorkspaceTargetChoices(FindControl<ComboBox>(dialog, "Workspace execution target"));

            dialog.Close();
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ManagedUbuntuWslWorkspaceDialogsUseCommonPickerAndKeepNativeBrowseLocalOnly()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "managed-wsl-dialog-state.json");
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-a",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 2,
            [
                new ZellijSampleShellTabState(
                    "tab-a",
                    "Managed WSL",
                    "/home/operator/repo",
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [new ZellijSampleShellPaneState("a-1", "Operator", null, null)])
                {
                    WorkspaceTarget = new ZellijSampleWorkspaceTargetState(
                        ZellijSampleWorkspaceTargetKind.WslDistro,
                        "Ubuntu",
                        EndpointUrl: null,
                        ServerPath: "/home/operator/repo",
                        AcquisitionKind: OpenCodeRuntimeAcquisitionKind.ManagedWsl),
                },
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            StubSeededPaneLifecycle(window);
            window.Show();

            var workspaceDialog = window.CreateWorkspaceEditorDialogForTesting(0);
            workspaceDialog.Show();
            await Task.Delay(50);

            AssertWorkspaceTargetChoices(FindControl<ComboBox>(workspaceDialog, "Workspace execution target"));
            Assert.False(FindButton(workspaceDialog, "Browse workspace folder for Managed WSL").IsEnabled);
            Assert.False(FindControl<TextBox>(workspaceDialog, "Workspace path editor for Managed WSL").IsEnabled);
            AssertManagedWslPickerVisibleAndEnabled(workspaceDialog, "Managed WSL picker for Managed WSL", "Ubuntu", "/home/operator/repo");
            var copy = workspaceDialog.GetVisualDescendants().OfType<TextBlock>().Select(textBlock => textBlock.Text ?? string.Empty).ToArray();
            Assert.Contains(copy, text => text.Contains("app-owned OpenCode sidecar cache", StringComparison.Ordinal));
            Assert.Contains(copy, text => text.Contains("without sudo", StringComparison.Ordinal));
            Assert.Contains(copy, text => text.Contains("Windows credential copying", StringComparison.Ordinal));
            Assert.Contains(copy, text => text.Contains("provider configuration stays separate", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(copy, text => text.Contains("remove the app-owned OpenCodeAvalonia cache directory", StringComparison.Ordinal));
            Assert.Contains(copy, text => text == "Ubuntu WSL distro");
            Assert.Contains(copy, text => text == "Linux workspace path");
            workspaceDialog.Close();

            var paneDialog = window.CreatePaneWorkspaceDialogForTesting("a-1");
            paneDialog.Show();
            await Task.Delay(50);
            Assert.False(FindButton(paneDialog, "Browse workspace for Operator").IsEnabled);
            AssertManagedWslPickerVisibleAndEnabled(paneDialog, "Managed WSL picker for Operator", "Ubuntu", "/home/operator/repo");
            paneDialog.Close();

            var addDialog = window.CreateAddWorkspaceDialogForTesting();
            addDialog.Show();
            await Task.Delay(50);
            var targetSelector = FindControl<ComboBox>(addDialog, "Workspace execution target");
            targetSelector.SelectedIndex = 1;
            Assert.False(FindButton(addDialog, "Browse new workspace folder").IsEnabled);
            AssertManagedWslPickerVisibleAndEnabled(addDialog, "Managed WSL picker for new workspace", "Ubuntu", "/home/user/repo");
            addDialog.Close();

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AddWorkspaceManagedWslApplyValidatesManualPickerFieldsBeforeClosing()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var validationAttempts = 0;
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path))
            {
                ManagedWslWorkspacePickerServiceFactoryForTesting = () => new FakeManagedWslWorkspacePickerService(
                    validatePath: (distro, linuxPath) =>
                    {
                        validationAttempts++;
                        Assert.Equal("Ubuntu-24.04", distro);
                        Assert.Equal("/home/operator/manual", linuxPath);
                        return ManagedWslWorkspacePickerPathValidationResult.Valid("/home/operator/manual-canonical", "canonicalized by fake WSL check");
                    }),
            };
            StubSeededPaneLifecycle(window);
            window.Show();
            var dialog = window.CreateAddWorkspaceDialogForTesting();
            var resultTask = dialog.ShowDialog<object?>(window);
            await Task.Delay(50);

            FindControl<ComboBox>(dialog, "Workspace execution target").SelectedIndex = 1;
            var picker = FindControl<ManagedWslWorkspacePicker>(dialog, "Managed WSL picker for new workspace");
            picker.Distro = "Ubuntu-24.04";
            picker.LinuxWorkspacePath = "/home/operator/manual";
            FindButton(dialog, "Add workspace from dialog").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var result = await resultTask.WaitAsync(TimeSpan.FromSeconds(2));

            Assert.Equal(1, validationAttempts);
            Assert.NotNull(result);
            var resultType = result!.GetType();
            var resultWorkspace = Assert.IsType<ZellijSampleWorkspaceReference>(resultType.GetProperty("Workspace")!.GetValue(result));
            Assert.Equal(ZellijSampleWorkspaceTargetKind.WslDistro, resultWorkspace.TargetKind);
            Assert.Equal(OpenCodeRuntimeAcquisitionKind.ManagedWsl, resultWorkspace.AcquisitionKind);
            Assert.Equal("Ubuntu-24.04", resultWorkspace.Authority);
            Assert.Equal("/home/operator/manual-canonical", resultWorkspace.ServerPath);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ManagedWslMountedWindowsPathWarningSurvivesSuccessfulWorkspaceAndPaneChanges()
    {
        using var workspace = TemporaryDirectory.Create();
        var model = new OpenCodeModelSelection("test-provider", "test-model", "max");
        const string warningText = "Managed Ubuntu WSL workspace uses /mnt/<drive>";

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Tabs[0].WorkspaceDefaultModel = model;
            foreach (var existingPane in window.Tabs[0].Panes)
            {
                existingPane.PreferredModel = model;
            }

            var workspaceTarget = new ZellijSampleWorkspaceReference(
                ZellijSampleWorkspaceTargetKind.WslDistro,
                "Ubuntu",
                "/mnt/c/source/repo",
                "/mnt/c/source/repo",
                null,
                OpenCodeRuntimeAcquisitionKind.ManagedWsl);
            Assert.True(await window.ChangeWorkspaceAsync(window.Tabs[0].Id, workspaceTarget));
            Assert.Contains(warningText, window.StatusText, StringComparison.Ordinal);
            Assert.Contains("updated", window.StatusText, StringComparison.Ordinal);

            var paneTarget = new ZellijSampleWorkspaceReference(
                ZellijSampleWorkspaceTargetKind.WslDistro,
                "Ubuntu",
                "/mnt/d/source/pane-repo",
                "/mnt/d/source/pane-repo",
                null,
                OpenCodeRuntimeAcquisitionKind.ManagedWsl);
            var pane = window.Tabs[0].Panes[0];
            pane.IsStarted = true;
            Assert.True(await window.ChangePaneWorkspaceAsync(pane, paneTarget));
            Assert.Contains(warningText, window.StatusText, StringComparison.Ordinal);
            Assert.Contains("Switched", window.StatusText, StringComparison.Ordinal);

            var addedTarget = new ZellijSampleWorkspaceReference(
                ZellijSampleWorkspaceTargetKind.WslDistro,
                "Ubuntu",
                "/mnt/e/source/added-repo",
                "/mnt/e/source/added-repo",
                null,
                OpenCodeRuntimeAcquisitionKind.ManagedWsl);
            var added = Assert.IsType<ZellijSampleTab>(window.AddWorkspace("Mounted workspace", addedTarget));
            Assert.Contains(warningText, window.StatusText, StringComparison.Ordinal);
            Assert.Contains("Added workspace", window.StatusText, StringComparison.Ordinal);
            var addedPane = Assert.Single(added.Panes);
            StubPaneLifecycle(addedPane);

            await WaitUntilAsync(() => window.StatusText.Contains("Added and started", StringComparison.Ordinal));
            Assert.Contains(warningText, window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceEditorBrowseFailureKeepsDialogUsableAndReportsStatus()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.WorkspaceFolderPickerForTesting = (_, _, _) => throw new InvalidOperationException("picker unavailable");
            StubSeededPaneLifecycle(window);
            window.Show();
            var dialog = window.CreateWorkspaceEditorDialogForTesting(0);
            dialog.Show();
            await Task.Delay(50);

            FindButton(dialog, "Browse workspace folder for Workspace A").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            var browseStatus = FindControl<TextBlock>(dialog, "Workspace browse status for Workspace A");
            await WaitUntilAsync(() => browseStatus.Text?.Contains("picker unavailable", StringComparison.Ordinal) == true);
            Assert.True(dialog.IsVisible);
            Assert.Equal(workspace.Path, FindControl<TextBox>(dialog, "Workspace path editor for Workspace A").Text);

            dialog.Close();
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceEditorBrowseStartsFromEditedExistingPathAndFallsBackToHome()
    {
        using var workspace = TemporaryDirectory.Create();
        using var editedWorkspace = TemporaryDirectory.Create();
        var userHome = GetExistingUserHome();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            string? capturedExistingStart = null;
            string? capturedFallbackStart = null;
            window.WorkspaceFolderPickerForTesting = (_, _, initialFolderPath) =>
            {
                if (capturedExistingStart is null)
                {
                    capturedExistingStart = initialFolderPath;
                }
                else
                {
                    capturedFallbackStart = initialFolderPath;
                }

                return Task.FromResult<string?>(null);
            };
            StubSeededPaneLifecycle(window);
            window.Show();
            var dialog = window.CreateWorkspaceEditorDialogForTesting(0);
            dialog.Show();
            await Task.Delay(50);

            var pathBox = FindControl<TextBox>(dialog, "Workspace path editor for Workspace A");
            pathBox.Text = editedWorkspace.Path;
            FindButton(dialog, "Browse workspace folder for Workspace A").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => capturedExistingStart is not null);

            pathBox.Text = Path.Combine(workspace.Path, "missing");
            FindButton(dialog, "Browse workspace folder for Workspace A").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => capturedFallbackStart is not null);

            Assert.Equal(Path.GetFullPath(editedWorkspace.Path), capturedExistingStart);
            Assert.Equal(Path.GetFullPath(userHome), capturedFallbackStart);

            dialog.Close();
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceEditorStartLocationRetriesHomeWhenEditedFolderCannotResolve()
    {
        using var editedWorkspace = TemporaryDirectory.Create();
        var userHome = GetExistingUserHome();
        var requestedPaths = new List<string>();

        var startLocation = await MainWindow.ResolveSuggestedStartLocationAsync(editedWorkspace.Path, ResolveFolderAsync);

        Assert.Null(startLocation);
        Assert.Equal(new[] { Path.GetFullPath(editedWorkspace.Path), Path.GetFullPath(userHome) }, requestedPaths);

        Task<IStorageFolder?> ResolveFolderAsync(string path)
        {
            requestedPaths.Add(Path.GetFullPath(path));
            if (requestedPaths.Count == 1)
            {
                throw new InvalidOperationException("edited folder cannot be resolved by storage provider");
            }

            return Task.FromResult<IStorageFolder?>(null);
        }
    }

    [Fact]
    public async Task WorkspaceContextMenuPathActionTargetsClickedWorkspaceWithoutSelecting()
    {
        using var workspace = TemporaryDirectory.Create();
        using var nextWorkspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);

            window.WorkspaceEditorOpenedForTesting = dialog =>
            {
                FindControl<TextBox>(dialog, "Workspace path editor for Workspace B").Text = nextWorkspace.Path;
                FindButton(dialog, "Apply workspace path for Workspace B").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                return Task.CompletedTask;
            };

            InvokeWorkspaceMenuItem(window, "Workspace B", "Change workspace path");

            await WaitUntilAsync(() => string.Equals(window.Tabs[1].WorkspacePath, Path.GetFullPath(nextWorkspace.Path), StringComparison.Ordinal));
            Assert.Equal("Workspace A", window.ActiveTab.Title);
            Assert.Contains("Workspace path for Workspace B updated", window.StatusText, StringComparison.Ordinal);
            Assert.All(window.VisibleControls, control => Assert.Null(control.Session));

            Assert.False(window.ChangeWorkspacePath(window.Tabs[1].Id, Path.Combine(nextWorkspace.Path, "missing")));
            Assert.Equal(Path.GetFullPath(nextWorkspace.Path), window.Tabs[1].WorkspacePath);
            Assert.Contains("Workspace path must be an existing directory", window.StatusText, StringComparison.Ordinal);

            window.WorkspaceEditorOpenedForTesting = dialog =>
            {
                FindControl<TextBox>(dialog, "Workspace path editor for Workspace A").Text = Path.Combine(nextWorkspace.Path, "cancelled");
                FindButton(dialog, "Cancel workspace path edit for Workspace A").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                return Task.CompletedTask;
            };

            InvokeWorkspaceMenuItem(window, "Workspace A", "Change workspace path");

            await Task.Delay(50);
            Assert.Equal("Workspace A", window.ActiveTab.Title);
            Assert.Equal(workspace.Path, window.Tabs[0].WorkspacePath);
            Assert.All(window.VisibleControls, control => Assert.Null(control.Session));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceSelectSurfaceContextMenuExposesWorkspaceActionsInOrderWithoutRejectedRows()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);

            var selectButton = FindButton(window, "Select workspace Workspace B");
            var shellItem = FindWorkspaceHeaderItem(window, "Workspace B");
            var closeButton = FindButton(window, "Hold to remove workspace Workspace B");
            var shellMenu = Assert.IsType<ContextMenu>(shellItem.ContextMenu);
            var shellMenuItems = Assert.IsAssignableFrom<IEnumerable<MenuItem>>(shellMenu.ItemsSource).ToArray();
            var menuItems = GetWorkspaceMenuItems(selectButton);
            var selectMenu = Assert.IsType<ContextMenu>(selectButton.ContextMenu);
            var contextKey = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.F10, KeyModifiers = KeyModifiers.Shift };
            var shellContextPoint = BlankWorkspaceShellPoint(shellItem, selectButton, closeButton, window);

            window.MouseDown(shellContextPoint, MouseButton.Right, RawInputModifiers.RightMouseButton);
            window.MouseUp(shellContextPoint, MouseButton.Right, RawInputModifiers.None);
            await WaitUntilAsync(() => shellMenu.IsOpen);
            Assert.Equal("Workspace A", window.ActiveTab.Title);
            shellMenu.Close();
            await WaitUntilAsync(() => !shellMenu.IsOpen);

            selectButton.RaiseEvent(contextKey);

            var headers = menuItems.Select(item => item.Header).Cast<string>().ToArray();
            Assert.Equal(new[] { $"Windows/local · {Path.GetFullPath(workspace.Path)}", "Rename workspace", "Change workspace path", "Change default model...", "Workspace icon" }, headers);
            Assert.NotSame(selectMenu, shellMenu);
            Assert.Equal(headers, shellMenuItems.Select(item => item.Header).Cast<string>().ToArray());
            Assert.Equal(
                new[] { "Default", "Folder", "Repo", "Code", "App", "Frontend", "Backend", "Mobile", "Desktop", "CLI", "Library", "Platform", "Infra", "Automation", "Tools", "Connectors", "Data", "Analytics", "Docs", "Research", "Design", "Security", "Quality", "Admin" },
                GetWorkspaceIconMenuItems(selectButton).Select(item => item.Header).Cast<string>().ToArray());
            Assert.DoesNotContain(headers, header => header.StartsWith("Workspace default:", StringComparison.Ordinal));
            Assert.DoesNotContain("Set workspace default from current pane", headers);
            Assert.DoesNotContain("Clear workspace default", headers);
            Assert.True(contextKey.Handled);
            Assert.Equal("Workspace A", window.ActiveTab.Title);
            Assert.Empty(FindButtons(window, "Open workspace menu for Workspace B"));
            var renameOpened = false;
            window.WorkspaceRenameOpenedForTesting = dialog =>
            {
                renameOpened = true;
                Assert.NotNull(FindControl<TextBox>(dialog, "Workspace title editor for Workspace B"));
                dialog.Close();
                return Task.CompletedTask;
            };
            shellMenuItems.Single(item => string.Equals(item.Header as string, "Rename workspace", StringComparison.Ordinal))
                .RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            await WaitUntilAsync(() => renameOpened);
            Assert.Equal("Workspace A", window.ActiveTab.Title);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceTabShellContextRequestExcludesCloseTarget()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);

            var workspaceItemB = FindWorkspaceHeaderItem(window, "Workspace B");
            var closeWorkspaceB = FindButton(window, "Hold to remove workspace Workspace B");
            var closeRequest = new ContextRequestedEventArgs
            {
                RoutedEvent = InputElement.ContextRequestedEvent,
                Source = closeWorkspaceB,
            };

            closeWorkspaceB.RaiseEvent(closeRequest);

            Assert.True(closeRequest.Handled);
            Assert.Equal("Workspace A", window.ActiveTab.Title);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceIconMenuTargetsClickedWorkspaceWithoutSelectingAndPersists()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "workspace-icon-state.json");

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath));
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);

            InvokeWorkspaceIconMenuItem(window, "Workspace B", "Frontend");

            Assert.Equal("Workspace A", window.ActiveTab.Title);
            Assert.Equal("default", window.Tabs[0].WorkspaceIconId);
            Assert.Equal("frontend", window.Tabs[1].WorkspaceIconId);
            Assert.Contains("Workspace icon for Workspace B set to Frontend", window.StatusText, StringComparison.Ordinal);
            var iconContent = Assert.IsType<StackPanel>(FindButton(window, "Select workspace Workspace B").Content);
            var renderedIcon = Assert.IsType<PathIcon>(iconContent.Children[0]);
            Assert.Equal("Frontend workspace icon for Workspace B", AutomationProperties.GetName(renderedIcon));
            await window.FlushShellStateAutosaveForTestingAsync();
            window.Close();

            var state = await ReadShellStateAsync(statePath);
            Assert.Equal("default", state.Tabs[0].WorkspaceIconId);
            Assert.Equal("frontend", state.Tabs[1].WorkspaceIconId);

            var restored = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            Assert.Equal("frontend", restored.Tabs[1].WorkspaceIconId);
            restored.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task UnknownWorkspaceIconStateFallsBackWithoutQuarantine()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "unknown-workspace-icon-state.json");
        await File.WriteAllTextAsync(statePath,
            $$"""
            {
              "schemaVersion": 1,
              "activeTabId": "tab-a",
              "workspaceHeadersOnLeft": false,
              "nextWorkspaceOrdinal": 3,
              "tabs": [
                {
                  "id": "tab-a",
                  "title": "Recovered A",
                  "workspacePath": {{JsonSerializer.Serialize(workspace.Path)}},
                  "selectedLayoutName": "test1",
                  "nextPaneOrdinal": 2,
                  "selectedStackedPaneIds": {},
                  "workspaceIconId": "sparkles",
                  "panes": [
                    {
                      "id": "a-1",
                      "title": "Operator",
                      "workspaceOverride": null,
                      "existingSessionId": null
                    }
                  ]
                }
              ]
            }
            """);

        await _session.Dispatch(() =>
        {
            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));

            Assert.Empty(recovered.ModalMessagesForTesting);
            Assert.True(File.Exists(statePath));
            Assert.Equal("default", recovered.Tabs[0].WorkspaceIconId);
            Assert.Empty(FindControls<PathIcon>(recovered, "Polish workspace icon for Recovered A"));
            recovered.SaveShellStateForTesting(statePath);
            Assert.Equal("default", recovered.ExportShellStateForTesting().Tabs[0].WorkspaceIconId);
            recovered.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceDefaultModelDialogUsesStartupCatalogAndNoRuntimeDefaultsInsideDialog()
    {
        using var workspace = TemporaryDirectory.Create();
        var capabilities = new OpenCodeSessionCapabilities
        {
            ProviderCatalogRouteState = OpenCodeRuntimeRouteSupport.Supported,
            AvailableModels =
            [
                new OpenCodeModelOption("anthropic", "claude-3-5-sonnet", "Claude 3.5 Sonnet", ["standard", "thinking"], SupportsReasoning: true)
                {
                    ProviderName = "Anthropic",
                },
            ],
        };

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.ModelCatalogLoaderForTesting = (_, _) => Task.FromResult(capabilities);
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);

            var dialog = window.CreateWorkspaceDefaultModelDialogForTesting(0);
            dialog.Show();

            var providerSelector = FindControl<ComboBox>(dialog, "Workspace default provider selector for Workspace A");
            var selector = FindControl<ComboBox>(dialog, "Workspace default model selector for Workspace A");
            var variantSelector = FindControl<ComboBox>(dialog, "Workspace default variant selector for Workspace A");
            Assert.Equal(new[] { "Anthropic" }, Assert.IsAssignableFrom<IEnumerable<ComboBoxItem>>(providerSelector.ItemsSource).Select(item => item.Content).Cast<string>().ToArray());
            Assert.Equal(new[] { "Claude 3.5 Sonnet" }, Assert.IsAssignableFrom<IEnumerable<ComboBoxItem>>(selector.ItemsSource).Select(item => item.Content).Cast<string>().ToArray());
            Assert.Equal(new[] { "Default", "standard", "thinking" }, Assert.IsAssignableFrom<IEnumerable<ComboBoxItem>>(variantSelector.ItemsSource).Select(item => item.Content).Cast<string>().ToArray());
            Assert.Contains("Workspace default:", FindControl<TextBlock>(dialog, "Workspace default model status for Workspace A").Text, StringComparison.Ordinal);
            Assert.Contains("future fresh panes", FindControl<TextBlock>(dialog, "Workspace default model help for Workspace A").Text, StringComparison.Ordinal);
            Assert.Empty(FindButtons(dialog, "Use runtime defaults for Workspace A"));

            dialog.Close();
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceDefaultModelNoVariantRestoresAsNullAndPreselectsCatalogOption()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "no-variant-model-default-state.json");
        var selectedModel = new OpenCodeModelSelection("openai", "gpt-5", null);
        var capabilities = new OpenCodeSessionCapabilities
        {
            ProviderCatalogRouteState = OpenCodeRuntimeRouteSupport.Supported,
            AvailableModels =
            [
                new OpenCodeModelOption("openai", "gpt-5", "GPT-5", [], SupportsReasoning: true)
                {
                    ProviderName = "OpenAI",
                },
            ],
        };

        await _session.Dispatch(async () =>
        {
            var first = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath));
            first.Tabs[0].WorkspaceDefaultModel = selectedModel;
            first.Tabs[0].Panes[0].PreferredModel = selectedModel;
            first.SaveShellStateForTesting(statePath);
            await CloseShownWindowAndDrainAsync(first);

            var restored = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            Assert.Equal(selectedModel, restored.Tabs[0].WorkspaceDefaultModel);
            Assert.Null(restored.Tabs[0].WorkspaceDefaultModel!.Variant);
            Assert.Equal(selectedModel, restored.Tabs[0].Panes[0].PreferredModel);
            Assert.Null(restored.Tabs[0].Panes[0].PreferredModel!.Variant);
            Assert.Empty(restored.ModalMessagesForTesting);

            restored.ModelCatalogLoaderForTesting = (_, _) => Task.FromResult(capabilities);
            StubSeededPaneLifecycle(restored);
            restored.Show();
            await WaitForDefaultStartupAsync(restored);
            var dialog = restored.CreateWorkspaceDefaultModelDialogForTesting(0);
            dialog.Show();

            var selector = FindControl<ComboBox>(dialog, "Workspace default model selector for Workspace A");
            Assert.Same(FindModelSelectorItem(selector, selectedModel), selector.SelectedItem);
            var variantSelector = FindControl<ComboBox>(dialog, "Workspace default variant selector for Workspace A");
            Assert.Equal("Default", Assert.IsType<ComboBoxItem>(variantSelector.SelectedItem).Content);

            dialog.Close();
            await CloseShownWindowAndDrainAsync(restored);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceDefaultModelMenuTargetsClickedWorkspaceWithoutSelecting()
    {
        using var workspace = TemporaryDirectory.Create();
        var selectedModel = new OpenCodeModelSelection("anthropic", "claude-3-5-sonnet", "thinking");
        var capabilities = new OpenCodeSessionCapabilities
        {
            ProviderCatalogRouteState = OpenCodeRuntimeRouteSupport.Supported,
            AvailableModels = [new OpenCodeModelOption("anthropic", "claude-3-5-sonnet", "Claude 3.5 Sonnet", ["thinking"], SupportsReasoning: true)],
        };

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.ModelCatalogLoaderForTesting = (_, _) => Task.FromResult(capabilities);
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);

            window.WorkspaceDefaultModelDialogOpenedForTesting = (dialog, tab) =>
            {
                Assert.Equal("Workspace B", tab.Title);
                SelectWorkspaceDefaultModel(dialog, "Workspace B", selectedModel);
                FindButton(dialog, "Apply default model for Workspace B").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                return Task.CompletedTask;
            };

            InvokeWorkspaceMenuItem(window, "Workspace B", "Change default model...");

            await WaitUntilAsync(() => Equals(selectedModel, window.Tabs[1].WorkspaceDefaultModel));
            Assert.Equal("Workspace A", window.ActiveTab.Title);
            Assert.Equal(new OpenCodeModelSelection("anthropic", "claude-3-5-sonnet"), window.Tabs[0].WorkspaceDefaultModel);
            Assert.Equal(selectedModel, window.Tabs[1].WorkspaceDefaultModel);
            Assert.Contains("Existing panes were not changed", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceDefaultModelAppliesOnlyToFutureFreshPanesAndNewWorkspacesCopyPrimaryDefault()
    {
        using var workspace = TemporaryDirectory.Create();
        using var addedWorkspace = TemporaryDirectory.Create();
        var firstModel = new OpenCodeModelSelection("anthropic", "claude-3-5-sonnet", "standard");
        var secondModel = new OpenCodeModelSelection("openai", "gpt-5", null);

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path))
            {
                ModelCatalogLoaderForTesting = (_, _) => Task.FromResult(CreateCapabilities(firstModel, [firstModel, secondModel])),
            };
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);
            var existingPane = window.ActiveTab.Panes[0];
            var startupModel = existingPane.PreferredModel;

            window.ActiveTab.WorkspaceDefaultModel = firstModel;
            var firstAddedPane = window.AddPaneToActiveTab();
            Assert.NotNull(firstAddedPane);
            StubPaneLifecycle(firstAddedPane);
            await WaitUntilAsync(() => firstAddedPane.IsStarted);

            window.ActiveTab.WorkspaceDefaultModel = secondModel;
            Assert.Equal(startupModel, existingPane.PreferredModel);
            Assert.Equal(firstModel, firstAddedPane.PreferredModel);
            Assert.Equal(firstModel, firstAddedPane.Control.RuntimeConfiguration!.PreferredModel);

            var secondAddedPane = window.AddPaneToActiveTab();
            Assert.NotNull(secondAddedPane);
            StubPaneLifecycle(secondAddedPane);
            await WaitUntilAsync(() => secondAddedPane.IsStarted);

            var addedTab = window.AddWorkspace("Workspace 3", addedWorkspace.Path);
            Assert.NotNull(addedTab);
            var addedWorkspacePane = Assert.Single(addedTab.Panes);
            StubPaneLifecycle(addedWorkspacePane);
            await WaitUntilAsync(() => addedWorkspacePane.IsStarted);

            Assert.Equal(secondModel, secondAddedPane.PreferredModel);
            Assert.Equal(secondModel, secondAddedPane.Control.RuntimeConfiguration!.PreferredModel);
            Assert.Equal(secondModel, addedTab.WorkspaceDefaultModel);
            Assert.Equal(secondModel, addedWorkspacePane.PreferredModel);
            Assert.Equal(secondModel, addedWorkspacePane.Control.RuntimeConfiguration!.PreferredModel);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceDefaultModelPersistsClearsAndToleratesMalformedOptionalState()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "model-default-state.json");
        var selectedModel = new OpenCodeModelSelection("anthropic", "claude-3-5-sonnet", "thinking");

        await _session.Dispatch(async () =>
        {
            var first = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath));
            first.Tabs[0].WorkspaceDefaultModel = selectedModel;
            first.Tabs[0].Panes[0].PreferredModel = selectedModel;
            first.SaveShellStateForTesting(statePath);
            await CloseShownWindowAndDrainAsync(first);

            var restored = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            Assert.Equal(selectedModel, restored.Tabs[0].WorkspaceDefaultModel);
            Assert.Equal(selectedModel, restored.Tabs[0].Panes[0].PreferredModel);
            restored.Tabs[0].WorkspaceDefaultModel = null;
            restored.SaveShellStateForTesting(statePath);
            await CloseShownWindowAndDrainAsync(restored);

            var cleared = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            Assert.Null(cleared.Tabs[0].WorkspaceDefaultModel);
            await CloseShownWindowAndDrainAsync(cleared);

            File.WriteAllText(statePath,
                $$"""
                {
                  "schemaVersion": 1,
                  "activeTabId": "tab-a",
                  "workspaceHeadersOnLeft": false,
                  "nextWorkspaceOrdinal": 3,
                  "tabs": [
                    {
                      "id": "tab-a",
                      "title": "Workspace A",
                      "workspacePath": {{JsonSerializer.Serialize(workspace.Path)}},
                      "selectedLayoutName": "test1",
                      "nextPaneOrdinal": 2,
                      "selectedStackedPaneIds": {},
                      "workspaceDefaultModel": { "providerId": "", "modelId": 42 },
                      "panes": [
                        {
                          "id": "a-1",
                          "title": "Operator",
                          "workspaceOverride": null,
                          "existingSessionId": null,
                          "preferredModel": { "providerId": 42, "modelId": "claude" }
                        }
                      ]
                    }
                  ]
                }
                """);

            var tolerated = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            Assert.Empty(tolerated.ModalMessagesForTesting);
            Assert.Null(tolerated.Tabs[0].WorkspaceDefaultModel);
            Assert.Null(tolerated.Tabs[0].Panes[0].PreferredModel);
            await CloseShownWindowAndDrainAsync(tolerated);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RenameWorkspaceUpdatesOnlyWorkspaceChromeAndRejectsInvalidTitles()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);
            var paneHeader = window.Tabs[0].Panes[0].Control.HeaderTitle;

            Assert.False(window.RenameWorkspace(window.Tabs[1].Id, " workspace a "));
            Assert.Contains("Workspace title must be unique", window.StatusText, StringComparison.Ordinal);
            Assert.False(window.RenameWorkspace(window.Tabs[1].Id, "   "));
            Assert.Contains("Workspace title is required", window.StatusText, StringComparison.Ordinal);

            Assert.True(window.RenameWorkspace(window.Tabs[1].Id, " Research Space "));

            Assert.Equal("Workspace A", window.ActiveTab.Title);
            Assert.Equal("Research Space", window.Tabs[1].Title);
            Assert.NotNull(FindButton(window, "Select workspace Research Space"));
            Assert.Equal(paneHeader, window.Tabs[0].Panes[0].Control.HeaderTitle);
            Assert.Contains("Pane titles and runtime sessions were not renamed", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task LayoutSelectorSelectionChangesActiveLayoutWithoutRealSidecar()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);

            var selector = FindControl<ComboBox>(window, "Zellij swap layout selector");
            var targetLayout = string.Equals(window.ActiveTab.SelectedLayoutName, "vertical3", StringComparison.Ordinal)
                ? "test2"
                : "vertical3";
            selector.SelectedItem = FindLayoutSelectorItem(selector, targetLayout);

            await WaitUntilAsync(() => string.Equals(window.ActiveTab.SelectedLayoutName, targetLayout, StringComparison.Ordinal));
            Assert.Same(FindLayoutSelectorItem(selector, targetLayout), selector.SelectedItem);
            Assert.NotNull(window.CurrentArrangement);
            Assert.All(window.VisibleControls, control => Assert.Null(control.Session));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task LayoutSelectorShowsImportedLayoutsAndDisabledInvalidOptionsWithReasons()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);

            var selector = FindControl<ComboBox>(window, "Zellij swap layout selector");
            var items = Assert.IsAssignableFrom<IEnumerable<ComboBoxItem>>(selector.ItemsSource).ToArray();

            Assert.Equal(
                new[] { "test1", "test2", "vertical3", "vertical4", "vertical", "horizontal", "stacked", "staggered", "enlarged", "spread" },
                items.Select(item => Assert.IsType<ZellijLayoutOption>(item.Tag).Name));
            Assert.False(FindLayoutSelectorItem(selector, "test1").IsEnabled);
            Assert.Contains("Would hide", Assert.IsType<ZellijLayoutOption>(FindLayoutSelectorItem(selector, "test1").Tag).DisabledReason, StringComparison.Ordinal);
            Assert.False(FindLayoutSelectorItem(selector, "staggered").IsEnabled);
            Assert.Equal(ZellijSampleLayouts.UnsupportedFloatingReason, Assert.IsType<ZellijLayoutOption>(FindLayoutSelectorItem(selector, "staggered").Tag).DisabledReason);
            Assert.Contains("unavailable", AutomationProperties.GetName(FindLayoutSelectorItem(selector, "staggered")), StringComparison.OrdinalIgnoreCase);
            Assert.Equal(ZellijSampleLayouts.UnsupportedFloatingReason, AutomationProperties.GetHelpText(FindLayoutSelectorItem(selector, "staggered")));
            Assert.True(FindLayoutSelectorItem(selector, "vertical3").IsEnabled);
            Assert.Equal("test2", window.ActiveTab.SelectedLayoutName);
            Assert.Same(FindLayoutSelectorItem(selector, "test2"), selector.SelectedItem);

            window.SelectTab(1);

            selector = FindControl<ComboBox>(window, "Zellij swap layout selector");
            Assert.True(FindLayoutSelectorItem(selector, "test1").IsEnabled);
            Assert.True(FindLayoutSelectorItem(selector, "horizontal").IsEnabled);
            Assert.True(FindLayoutSelectorItem(selector, "stacked").IsEnabled);
            Assert.False(FindLayoutSelectorItem(selector, "staggered").IsEnabled);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RenderTransactionCommitsPlaceholdersBeforeHydratingControls()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var gateEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            window.RenderHydrationGateForTesting = context =>
            {
                gateEntered.TrySetResult();
                return gate.Task;
            };

            window.SelectLayout("stacked");
            await gateEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));

            Assert.Equal(window.RenderGenerationForTesting, window.PlaceholderCommittedRenderGenerationForTesting);
            Assert.Contains("a-1", window.PlaceholderPaneIdsForTesting);
            Assert.Contains("a-2", window.PlaceholderPaneIdsForTesting);
            var placeholder = FindControl<Border>(window, "Sample pane placeholder Operator");
            Assert.Contains("zellijPanePlaceholder", placeholder.Classes);
            Assert.Contains("Hydrating", AutomationProperties.GetHelpText(placeholder), StringComparison.OrdinalIgnoreCase);
            Assert.Empty(GetMountedPaneIds(window));

            gate.SetResult();
            await WaitForRenderHydrationAsync(window);

            Assert.Equal(new[] { "a-1", "a-2" }, GetMountedPaneIds(window));
            Assert.Empty(window.PlaceholderPaneIdsForTesting);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StaleHydrationDropsWhenNewRenderGenerationWins()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var firstGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var firstGateEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var blockedGeneration = 0L;
            window.RenderHydrationGateForTesting = context =>
            {
                if (blockedGeneration == 0)
                {
                    blockedGeneration = context.Generation;
                    firstGateEntered.TrySetResult();
                    return firstGate.Task;
                }

                return Task.CompletedTask;
            };

            window.SelectLayout("stacked");
            await firstGateEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));
            window.SelectTab(1);
            firstGate.SetResult();
            await WaitForRenderHydrationAsync(window);

            Assert.Equal("tab-b", window.ActiveTab.Id);
            Assert.True(window.RenderGenerationForTesting > blockedGeneration);
            Assert.Equal(window.RenderGenerationForTesting, window.HydratedRenderGenerationForTesting);
            Assert.True(window.StaleHydrationDropCountForTesting >= 1);
            Assert.Equal(new[] { "b-1", "b-2", "b-3" }, GetMountedPaneIds(window));
            Assert.DoesNotContain(GetMountedPaneIds(window), id => id.StartsWith("a-", StringComparison.Ordinal));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RenderRequestDuringPlaceholderCommitQueuesLatestGeneration()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var blockedGeneration = 0L;
            var hookInvoked = false;
            var hookEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            window.RenderPlaceholderCommitGateForTesting = context =>
            {
                if (hookInvoked || !string.Equals(context.Reason, "layout changed", StringComparison.Ordinal))
                {
                    return;
                }

                hookInvoked = true;
                blockedGeneration = context.Generation;
                window.SelectTab(1);
                hookEntered.TrySetResult();
            };

            window.SelectLayout("stacked");
            await hookEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));
            window.RenderPlaceholderCommitGateForTesting = null;
            await WaitForRenderHydrationAsync(window);

            Assert.True(hookInvoked);
            Assert.Equal("tab-b", window.ActiveTab.Id);
            Assert.True(window.RenderGenerationForTesting > blockedGeneration);
            Assert.Equal(window.RenderGenerationForTesting, window.PlaceholderCommittedRenderGenerationForTesting);
            Assert.Equal(window.RenderGenerationForTesting, window.HydratedRenderGenerationForTesting);
            Assert.Equal(new[] { "b-1", "b-2", "b-3" }, GetMountedPaneIds(window));
            Assert.DoesNotContain(GetMountedPaneIds(window), id => id.StartsWith("a-", StringComparison.Ordinal));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AddAndRemovePaneReuseMountedHostsForUnchangedVisibleControls()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            try
            {
                StubSeededPaneLifecycle(window);
                window.Show();
                await WaitForDefaultStartupAsync(window);
                await WaitForRenderHydrationAsync(window);

                var operatorPane = window.Tabs[0].Panes.Single(pane => pane.Id == "a-1");
                var reviewerPane = window.Tabs[0].Panes.Single(pane => pane.Id == "a-2");
                var operatorHost = Assert.IsType<Border>(operatorPane.Control.Parent);
                var reviewerHost = Assert.IsType<Border>(reviewerPane.Control.Parent);
                var operatorAttached = 0;
                var operatorDetached = 0;
                var reviewerAttached = 0;
                var reviewerDetached = 0;
                operatorPane.Control.AttachedToVisualTree += (_, _) => operatorAttached++;
                operatorPane.Control.DetachedFromVisualTree += (_, _) => operatorDetached++;
                reviewerPane.Control.AttachedToVisualTree += (_, _) => reviewerAttached++;
                reviewerPane.Control.DetachedFromVisualTree += (_, _) => reviewerDetached++;

                var addedPane = Assert.IsType<ZellijSamplePane>(window.AddPaneToActiveTab());
                StubPaneLifecycle(addedPane);
                await WaitForRenderHydrationAsync(window);
                await WaitUntilAsync(() => window.GetVisualDescendants().OfType<OpenCodeControl>().Contains(addedPane.Control));

                Assert.Same(operatorHost, operatorPane.Control.Parent);
                Assert.Same(reviewerHost, reviewerPane.Control.Parent);
                Assert.Equal(0, operatorDetached);
                Assert.Equal(0, operatorAttached);
                Assert.Equal(0, reviewerDetached);
                Assert.Equal(0, reviewerAttached);
                Assert.Contains(operatorPane.Control, window.GetVisualDescendants().OfType<OpenCodeControl>());
                Assert.Contains(reviewerPane.Control, window.GetVisualDescendants().OfType<OpenCodeControl>());
                Assert.Contains(addedPane.Control, window.GetVisualDescendants().OfType<OpenCodeControl>());

                await window.ClosePaneAsync(addedPane.Id);
                await WaitForRenderHydrationAsync(window);

                Assert.Same(operatorHost, operatorPane.Control.Parent);
                Assert.Same(reviewerHost, reviewerPane.Control.Parent);
                Assert.Equal(0, operatorDetached);
                Assert.Equal(0, operatorAttached);
                Assert.Equal(0, reviewerDetached);
                Assert.Equal(0, reviewerAttached);
                Assert.Contains(operatorPane.Control, window.GetVisualDescendants().OfType<OpenCodeControl>());
                Assert.Contains(reviewerPane.Control, window.GetVisualDescendants().OfType<OpenCodeControl>());
                Assert.DoesNotContain(addedPane.Control, window.GetVisualDescendants().OfType<OpenCodeControl>());
            }
            finally
            {
                if (window.IsVisible)
                {
                    window.Close();
                }
            }

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HiddenWorkspaceSessionActivityDoesNotRenderWorkspaceBadgeOrHydratePane()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var hiddenPane = window.Tabs[1].Panes[0];
            var session = new ZellijTestSession("ses-hidden-running");
            hiddenPane.Control.Session = session;

            session.SetState(OpenCodeSessionState.Running, "Thinking in hidden workspace");
            await Task.Delay(50);

            Assert.Empty(FindControls<TextBlock>(window, "Workspace activity for Workspace B"));
            Assert.Empty(FindControls<Border>(window, "Workspace activity for Workspace B"));
            AssertWorkspaceHeaderItemHasNoActivityBadge(FindWorkspaceHeaderItem(window, "Workspace B"));
            Assert.DoesNotContain("b-1", GetMountedPaneIds(window));

            window.Close();
            await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PlaceholderPaneActivityUpdatesBadgesWhileHydrationIsGated()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var gateEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            window.RenderHydrationGateForTesting = _ =>
            {
                gateEntered.TrySetResult();
                return gate.Task;
            };

            window.SelectLayout("stacked");
            await gateEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));
            var placeholderPane = window.Tabs[0].Panes[1];
            var session = new ZellijTestSession("ses-placeholder-approval");
            placeholderPane.Control.Session = session;

            session.SetPendingApproval("approval-placeholder");
            await WaitUntilAsync(() => FindControl<TextBlock>(window, "Pane activity badges for Reviewer").Text == "Approval");

            Assert.Equal("Approval", FindControl<TextBlock>(window, "Pane activity badges for Reviewer").Text);
            Assert.Equal("Approval", FindControl<TextBlock>(window, "Stacked pane activity for Reviewer").Text);
            Assert.Contains("Reviewer: Approval", FindControl<TextBlock>(window, "Pane placeholder status for Reviewer").Text, StringComparison.Ordinal);
            Assert.Empty(GetMountedPaneIds(window));

            window.SelectTab(1);
            gate.SetResult();
            await WaitForRenderHydrationAsync(window);
            Assert.DoesNotContain("a-2", GetMountedPaneIds(window));

            window.Close();
            await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SelectLayoutRejectsInvalidOptionsAndCycleSkipsThem()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);

            Assert.Equal("test2", window.ActiveTab.SelectedLayoutName);

            window.SelectLayout("test1");

            Assert.Equal("test2", window.ActiveTab.SelectedLayoutName);
            Assert.Contains("Would hide", window.StatusText, StringComparison.Ordinal);

            window.SelectLayout("staggered");

            Assert.Equal("test2", window.ActiveTab.SelectedLayoutName);
            Assert.Contains("Floating layouts are not supported", window.StatusText, StringComparison.Ordinal);

            window.SelectLayout("missing-layout");

            Assert.Equal("test2", window.ActiveTab.SelectedLayoutName);
            Assert.Contains("not in the sample layout catalog", window.StatusText, StringComparison.Ordinal);

            window.CycleLayout(1);

            Assert.Equal("vertical3", window.ActiveTab.SelectedLayoutName);
            Assert.Equal("vertical3", window.CurrentArrangement.LayoutName);

            window.CycleLayout(-1);

            Assert.Equal("test2", window.ActiveTab.SelectedLayoutName);

            window.CycleLayout(99);

            Assert.Equal("vertical", window.ActiveTab.SelectedLayoutName);
            Assert.Equal("vertical", window.CurrentArrangement.LayoutName);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AddPaneButtonAutoStartsNewPaneWithFakeLifecycle()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);

            FindButton(window, "Add pane to active sample tab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            var pane = window.ActiveTab.Panes.Last();
            StubPaneLifecycle(pane, createVisibleSession: true);
            await WaitUntilAsync(() => pane.IsStarted);
            await WaitForRenderHydrationAsync(window);

            Assert.Equal(6, window.ActiveTab.Panes.Count);
            Assert.Equal("tab-a-dynamic-6", pane.Id);
            Assert.False(pane.IsOperationInProgress);
            Assert.NotNull(pane.Control.Session);
            Assert.Equal(Path.GetFullPath(workspace.Path), pane.Control.RuntimeConfiguration!.WorkspacePath);
            Assert.Contains(pane.Control, window.VisibleControls);
            Assert.Contains("Added and started Pane 6", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SameTabPaneSwapPreservesPaneControlAndSessionIdentity()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var first = window.ActiveTab.Panes[0];
            var second = window.ActiveTab.Panes[1];
            var firstControl = first.Control;
            first.RestoredSessionId = "ses-first";
            first.SessionRunTarget = new ZellijSampleRunTargetState("provider", "model", null, "agent");

            Assert.True(window.SwapPanesForTesting(first.Id, second.Id));
            await WaitForRenderHydrationAsync(window);

            Assert.Same(second, window.ActiveTab.Panes[0]);
            Assert.Same(first, window.ActiveTab.Panes[1]);
            Assert.Same(firstControl, first.Control);
            Assert.Equal("ses-first", first.RestoredSessionId);
            Assert.Equal("agent", first.SessionRunTarget!.Agent);
            Assert.Equal(new[] { second.Id, first.Id }, window.ExportShellStateForTesting().Tabs[0].Panes.Take(2).Select(pane => pane.Id).ToArray());
            Assert.Contains("swapping", window.StatusText, StringComparison.OrdinalIgnoreCase);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PaneHeaderTitleSurfaceStartsRealDragDropAndKeyboardSwapMenuUsesSameTabSwap()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var dragDropCalls = 0;
            window.PaneDragDropForTesting = (_, _, effects) =>
            {
                dragDropCalls++;
                Assert.Equal(DragDropEffects.Move, effects);
                return Task.FromResult(DragDropEffects.None);
            };

            var operatorPane = window.ActiveTab.Panes[0].Control;
            Assert.Null(operatorPane.HeaderContent);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => string.Equals(button.Content as string, "⇅", StringComparison.Ordinal));
            Assert.Empty(FindButtons(window, "Drag pane Operator"));

            var headerSurface = FindControl<Grid>(operatorPane, "Pane header drag surface Operator");
            var titleText = operatorPane.FindControl<TextBlock>("HeaderTitleTextBlock")!;
            Assert.Contains("zellijPaneDragSurface", headerSurface.Classes);
            AssertDescendantOf(titleText, headerSurface);
            window.MouseDown(CenterOf(headerSurface, window), MouseButton.Left, RawInputModifiers.LeftMouseButton);
            await WaitUntilAsync(() => dragDropCalls == 1);
            window.MouseUp(CenterOf(headerSurface, window), MouseButton.Left, RawInputModifiers.None);

            var sessionMenuButton = operatorPane.FindControl<Button>("SessionMenuButton")!;
            window.MouseDown(CenterOf(sessionMenuButton, window), MouseButton.Left, RawInputModifiers.LeftMouseButton);
            await Task.Delay(50);
            Assert.Equal(1, dragDropCalls);
            window.MouseUp(CenterOf(sessionMenuButton, window), MouseButton.Left, RawInputModifiers.None);

            var moveMenu = Assert.IsType<ContextMenu>(headerSurface.ContextMenu);
            headerSurface.Focus();
            Assert.True(headerSurface.IsFocused);
            var staleFocusLossDown = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.F10, KeyModifiers = KeyModifiers.Shift };
            headerSurface.RaiseEvent(staleFocusLossDown);
            Assert.True(staleFocusLossDown.Handled);
            sessionMenuButton.Focus();
            Assert.True(sessionMenuButton.IsFocused);
            var staleFocusLossUp = new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.F10, KeyModifiers = KeyModifiers.Shift };
            headerSurface.RaiseEvent(staleFocusLossUp);
            Assert.False(staleFocusLossUp.Handled);
            await Task.Delay(50);
            Assert.False(moveMenu.IsOpen);

            var staleMismatchedDown = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.F10, KeyModifiers = KeyModifiers.Shift };
            headerSurface.RaiseEvent(staleMismatchedDown);
            Assert.True(staleMismatchedDown.Handled);
            var mismatchedDown = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.A };
            headerSurface.RaiseEvent(mismatchedDown);
            Assert.False(mismatchedDown.Handled);
            var staleMismatchedUp = new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.F10, KeyModifiers = KeyModifiers.Shift };
            headerSurface.RaiseEvent(staleMismatchedUp);
            Assert.False(staleMismatchedUp.Handled);
            await Task.Delay(50);
            Assert.False(moveMenu.IsOpen);

            var shiftF10Down = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.F10, KeyModifiers = KeyModifiers.Shift };
            headerSurface.RaiseEvent(shiftF10Down);
            Assert.True(shiftF10Down.Handled);
            Assert.False(moveMenu.IsOpen);

            var shiftF10Up = new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.F10, KeyModifiers = KeyModifiers.Shift };
            headerSurface.RaiseEvent(shiftF10Up);
            Assert.True(shiftF10Up.Handled);
            await WaitUntilAsync(() => moveMenu.IsOpen);
            Assert.True(moveMenu.IsOpen);
            var moveItems = Assert.IsAssignableFrom<IEnumerable<MenuItem>>(moveMenu.ItemsSource).ToArray();
            var swapWithReviewer = moveItems.Single(item => string.Equals(AutomationProperties.GetName(item), "Swap Operator with Reviewer", StringComparison.Ordinal));
            Assert.Equal("Swap with Reviewer", swapWithReviewer.Header);
            Assert.True(swapWithReviewer.IsEnabled);
            moveMenu.Close();
            await WaitUntilAsync(() => !moveMenu.IsOpen);

            var appsDown = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Apps };
            headerSurface.RaiseEvent(appsDown);
            Assert.True(appsDown.Handled);
            Assert.False(moveMenu.IsOpen);

            var appsUp = new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Apps };
            headerSurface.RaiseEvent(appsUp);
            Assert.True(appsUp.Handled);
            await WaitUntilAsync(() => moveMenu.IsOpen);
            moveMenu.Close();
            await WaitUntilAsync(() => !moveMenu.IsOpen);

            var directContextRequest = new ContextRequestedEventArgs
            {
                RoutedEvent = InputElement.ContextRequestedEvent,
                Source = headerSurface,
            };
            headerSurface.RaiseEvent(directContextRequest);
            Assert.True(directContextRequest.Handled);
            await WaitUntilAsync(() => moveMenu.IsOpen);

            swapWithReviewer.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            await WaitForRenderHydrationAsync(window);

            Assert.Equal(new[] { "a-2", "a-1" }, window.ActiveTab.Panes.Take(2).Select(pane => pane.Id).ToArray());
            Assert.Contains("swapping", window.StatusText, StringComparison.OrdinalIgnoreCase);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task UnsafePaneSwapFailsClosedWhenPaneOperationIsPending()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var first = window.ActiveTab.Panes[0];
            var second = window.ActiveTab.Panes[1];
            first.IsOperationInProgress = true;

            Assert.False(window.SwapPanesForTesting(first.Id, second.Id));

            Assert.Same(first, window.ActiveTab.Panes[0]);
            Assert.Same(second, window.ActiveTab.Panes[1]);
            Assert.Contains("operation in progress", window.StatusText, StringComparison.OrdinalIgnoreCase);

            first.IsOperationInProgress = false;
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PersistedPaneSwapOrderRestoresFromShellState()
    {
        using var workspace = TemporaryDirectory.Create();
        using var appData = TemporaryDirectory.Create();
        var statePath = Path.Combine(appData.Path, "shell-state.json");

        await _session.Dispatch(async () =>
        {
            var firstWindow = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            StubSeededPaneLifecycle(firstWindow);
            firstWindow.Show();
            await WaitForRenderHydrationAsync(firstWindow);

            Assert.True(firstWindow.SwapPanesForTesting("a-1", "a-2"));
            firstWindow.SaveShellStateForTesting(statePath);
            await CloseShownWindowAndDrainAsync(firstWindow);

            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            StubSeededPaneLifecycle(recovered);
            recovered.Show();
            await WaitForRenderHydrationAsync(recovered);

            Assert.Equal(new[] { "a-2", "a-1", "a-3" }, recovered.Tabs[0].Panes.Take(3).Select(pane => pane.Id).ToArray());

            await CloseShownWindowAndDrainAsync(recovered);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SessionNavigationRequestCreatesAttachedSiblingOrFocusesExistingPane()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionBinding = new ZellijSampleSessionBindingState(ZellijSampleWorkspaceTargetKind.LocalCurrentRid, null, Path.GetFullPath(workspace.Path));
            var target = new OpenCodeSessionReference("fork-1", source.RestoredSessionId, "Fork 1", null, "fork-agent", new OpenCodeModelSelection("fork-provider", "fork-model"), "msg-1", null);

            RaiseSessionNavigationRequested(source.Control, target);
            var forkPane = window.ActiveTab.Panes.Single(pane => string.Equals(pane.RestoredSessionId, "fork-1", StringComparison.Ordinal));
            StubPaneLifecycle(forkPane);
            await WaitUntilAsync(() => forkPane.IsStarted);

            Assert.Equal("fork-agent", forkPane.SessionRunTarget!.Agent);
            Assert.Equal("fork-provider", forkPane.SessionRunTarget.ProviderId);
            Assert.Equal("fork-model", forkPane.SessionRunTarget.ModelId);
            Assert.Equal("fork-1", forkPane.Control.RuntimeConfiguration!.ExistingSessionId);
            var paneCount = window.ActiveTab.Panes.Count;

            RaiseSessionNavigationRequested(source.Control, target);

            Assert.Equal(paneCount, window.ActiveTab.Panes.Count);
            Assert.Contains("Focused existing pane", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SessionNavigationForSafeControlledSubagentCreatesMonitorOnlyPane()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            var parentSessionId = "parent-controlled";
            var sourceSession = new ZellijTestSession(parentSessionId);
            source.Control.Session = sourceSession;
            var child = new OpenCodeSessionReference("child-controlled", parentSessionId, "Child Controlled", null, "agent", null, "msg-1", "tool-1");
            var running = CreateExactTaskLifecycle(child, parentSessionId, "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            sourceSession.SetMessages(CreateAssistantTaskMessage("msg-1", "tool-1", OpenCodeToolStatus.Running));

            sourceSession.ChildTaskLifecycles = [running];
            sourceSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitUntilAsync(() => source.Control.SessionBoundTasks.Count == 1);

            RaiseSessionNavigationRequested(source.Control, child);
            var childPane = window.ActiveTab.Panes.Single(pane => string.Equals(pane.RestoredSessionId, child.SessionId, StringComparison.Ordinal));
            StubPaneLifecycle(childPane);
            await WaitUntilAsync(() => childPane.IsStarted);

            Assert.True(childPane.IsControlledSubagentNavigationPane);
            Assert.False(childPane.IsSubagentSlot);
            Assert.Equal(OpenCodeControlInteractionMode.Monitor, childPane.Control.InteractionMode);
            Assert.False(childPane.Control.AllowUserInput);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task NormalMountedPaneShowsReusableRetryAndStoppedNotices()
    {
        using var workspace = TemporaryDirectory.Create();
        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            try
            {
                window.Show();
                await WaitForRenderHydrationAsync(window);
                var pane = window.ActiveTab.Panes[0];
                var session = new ZellijTestSession("retry-mounted");
                var now = DateTimeOffset.UtcNow;
                var failure = new OpenCodeMessageFailure("APIError", "Connection interrupted", false);
                session.SetMessages(new OpenCodeMessage("mounted-retry", OpenCodeMessageRole.Assistant, now,
                    [new OpenCodeTextMessagePart("partial first attempt"),
                     new OpenCodeRetryMessagePart("boundary", 1, 5, failure, now, now, OpenCodeRetryDisposition.Stopped),
                     new OpenCodeTextMessagePart("partial second attempt")],
                    new(null, null) { Failure = failure, CompletedAt = now }, [], OpenCodeMessageActionAvailability.Copy));
                pane.Control.Session = session;
                await WaitForRenderHydrationAsync(window);
                await WaitForPreparedTranscriptAsync(pane.Control);
                var text = pane.Control.GetVisualDescendants().OfType<TextBlock>().Where(item => item.IsEffectivelyVisible).Select(item => item.Text).ToArray();
                Assert.Contains("Attempt failed — Retry 1 of 5 started", text);
                Assert.Contains("Prompt failed — stopped", text);
                Assert.Contains("partial first attempt", text);
                Assert.Contains("partial second attempt", text);
                Assert.Same(session, pane.Control.Session);
                Assert.Contains(pane.Id, GetMountedPaneIds(window));
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceHeaderUnreadDotLateControlledChildReclassificationPreservesUnreadWithoutResurrection()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            var parentSessionId = "parent-late-controlled";
            var child = new OpenCodeSessionReference("child-late-controlled", parentSessionId, "Child Late", null, "agent", null, "msg-1", "tool-1");
            var childSession = new ZellijTestSession(child.SessionId);

            RaiseSessionNavigationRequested(source.Control, child);
            var childPane = window.ActiveTab.Panes.Single(pane => string.Equals(pane.RestoredSessionId, child.SessionId, StringComparison.Ordinal));
            StubPaneLifecycle(
                childPane,
                startOverride: (_, control, _) =>
                {
                    control.Session = childSession;
                    return Task.CompletedTask;
                });
            await WaitUntilAsync(() => childPane.IsStarted);
            Assert.False(childPane.IsControlledSubagentNavigationPane);
            Assert.Equal(OpenCodeControlInteractionMode.Interactive, childPane.Control.InteractionMode);
            Assert.Same(childSession, childPane.Control.Session);
            SetControlUnreadDwellIntervalForTesting(childPane.Control, TimeSpan.FromMilliseconds(80));
            childSession.SetPendingApproval("approval-late-controlled");
            await WaitUntilAsync(() => childPane.Control.HasUnreadOperatorInput && childPane.HasUnreadOperatorInput);
            await WaitForRenderHydrationAsync(window);
            Assert.Single(FindControls<Border>(window, "Unread operator input in Workspace A"));

            var sourceSession = new ZellijTestSession(parentSessionId);
            source.Control.Session = sourceSession;
            source.RestoredSessionId = parentSessionId;
            sourceSession.SetMessages(CreateAssistantTaskMessage("msg-1", "tool-1", OpenCodeToolStatus.Running));
            sourceSession.ChildTaskLifecycles = [CreateExactTaskLifecycle(child, parentSessionId, "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow)];
            sourceSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);

            await WaitUntilAsync(() => childPane.IsControlledSubagentNavigationPane);
            Assert.False(childPane.IsSubagentSlot);
            Assert.Equal(source.Id, childPane.ControlledSubagentSourcePaneId);
            Assert.Equal(OpenCodeControlInteractionMode.Monitor, childPane.Control.InteractionMode);
            Assert.False(childPane.Control.AllowUserInput);
            Assert.True(childPane.Control.AllowMonitorChildSessionApprovalActions);
            Assert.True(childPane.Control.HasUnreadOperatorInput);
            Assert.True(childPane.HasUnreadOperatorInput);
            Assert.Single(FindControls<Border>(window, "Unread operator input in Workspace A"));

            var approvalOnce = childPane.Control.FindControl<Button>("ApprovalOnceButton")!;
            approvalOnce.Focus();
            await WaitUntilAsync(() => approvalOnce.IsFocused);
            await WaitUntilAsync(() => !childPane.Control.HasUnreadOperatorInput && !childPane.HasUnreadOperatorInput);
            await WaitForRenderHydrationAsync(window);
            Assert.Empty(FindControls<Border>(window, "Unread operator input in Workspace A"));

            sourceSession.SetMessages(CreateAssistantTaskMessage("msg-1", "tool-1", OpenCodeToolStatus.Completed));
            sourceSession.ChildTaskLifecycles = [CreateExactTaskLifecycle(child, parentSessionId, "msg-1", "tool-1", OpenCodeToolStatus.Completed, DateTimeOffset.UtcNow)];
            sourceSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitUntilAsync(() => !childPane.IsControlledSubagentNavigationPane);
            Assert.Equal(OpenCodeControlInteractionMode.Interactive, childPane.Control.InteractionMode);
            Assert.False(childPane.Control.AllowMonitorChildSessionApprovalActions);
            Assert.False(childPane.Control.HasUnreadOperatorInput);

            var restartedChild = child with { SourceMessageId = "msg-2", SourceToolCallId = "tool-2" };
            sourceSession.SetMessages(CreateAssistantTaskMessage("msg-2", "tool-2", OpenCodeToolStatus.Running));
            sourceSession.ChildTaskLifecycles = [CreateExactTaskLifecycle(restartedChild, parentSessionId, "msg-2", "tool-2", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow)];
            sourceSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitUntilAsync(() => childPane.IsControlledSubagentNavigationPane);
            Assert.Equal(OpenCodeControlInteractionMode.Monitor, childPane.Control.InteractionMode);
            Assert.True(childPane.Control.AllowMonitorChildSessionApprovalActions);
            Assert.False(childPane.Control.HasUnreadOperatorInput);
            Assert.False(childPane.HasUnreadOperatorInput);
            Assert.Empty(FindControls<Border>(window, "Unread operator input in Workspace A"));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ControlledSubagentPaneClearsOnSourceResetAndBlocksWorkspaceRetarget()
    {
        using var workspace = TemporaryDirectory.Create();
        using var nextWorkspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            var parentSessionId = "parent-controlled-reset";
            var sourceSession = new ZellijTestSession(parentSessionId);
            source.Control.Session = sourceSession;
            source.RestoredSessionId = parentSessionId;
            var child = new OpenCodeSessionReference("child-controlled-reset", parentSessionId, "Child Reset", null, "agent", null, "msg-1", "tool-1");
            sourceSession.SetMessages(CreateAssistantTaskMessage("msg-1", "tool-1", OpenCodeToolStatus.Running));
            sourceSession.ChildTaskLifecycles = [CreateExactTaskLifecycle(child, parentSessionId, "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow)];
            sourceSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitUntilAsync(() => source.Control.SessionBoundTasks.Count == 1);

            RaiseSessionNavigationRequested(source.Control, child);
            var childPane = window.ActiveTab.Panes.Single(pane => string.Equals(pane.RestoredSessionId, child.SessionId, StringComparison.Ordinal));
            StubPaneLifecycle(childPane);
            await WaitUntilAsync(() => childPane.IsControlledSubagentNavigationPane);

            Assert.False(await window.ChangePaneWorkspaceAsync(childPane, ZellijSampleWorkspaceReference.Local(nextWorkspace.Path)));
            Assert.True(childPane.IsControlledSubagentNavigationPane);
            Assert.Contains("monitor-only subagent", window.StatusText, StringComparison.OrdinalIgnoreCase);

            await window.ResetPaneAsync(source.Id);

            Assert.False(childPane.IsControlledSubagentNavigationPane);
            Assert.Null(childPane.ControlledSubagentSourcePaneId);
            Assert.Null(childPane.SubagentSessionReference);
            Assert.Equal(OpenCodeControlInteractionMode.Interactive, childPane.Control.InteractionMode);
            Assert.True(childPane.Control.AllowUserInput);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ForkNavigationOpensInteractiveSiblingWhenControlledMonitorPaneHasSameSessionId()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            var parentSessionId = "parent-controlled-fork";
            var sourceSession = new ZellijTestSession(parentSessionId);
            source.Control.Session = sourceSession;
            source.RestoredSessionId = parentSessionId;
            var child = new OpenCodeSessionReference("child-controlled-fork", parentSessionId, "Child Fork", null, "agent", new OpenCodeModelSelection("provider", "model"), "msg-1", "tool-1");
            sourceSession.SetMessages(CreateAssistantTaskMessage("msg-1", "tool-1", OpenCodeToolStatus.Running));
            sourceSession.ChildTaskLifecycles = [CreateExactTaskLifecycle(child, parentSessionId, "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow)];
            sourceSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitUntilAsync(() => source.Control.SessionBoundTasks.Count == 1);

            RaiseSessionNavigationRequested(source.Control, child);
            var monitorPane = window.ActiveTab.Panes.Single(pane => string.Equals(pane.RestoredSessionId, child.SessionId, StringComparison.Ordinal));
            StubPaneLifecycle(monitorPane);
            await WaitUntilAsync(() => monitorPane.IsControlledSubagentNavigationPane);

            RaiseSessionNavigationRequested(source.Control, child, OpenCodeRuntimeActionKind.Fork.ToString());
            var panes = window.ActiveTab.Panes.Where(pane => string.Equals(pane.RestoredSessionId, child.SessionId, StringComparison.Ordinal)).ToArray();
            Assert.Equal(2, panes.Length);
            var sibling = panes.Single(pane => !pane.IsControlledSubagentNavigationPane);
            StubPaneLifecycle(sibling);
            await WaitUntilAsync(() => sibling.IsStarted);

            Assert.False(sibling.IsSubagentSlot);
            Assert.Equal(OpenCodeControlInteractionMode.Interactive, sibling.Control.InteractionMode);
            Assert.True(sibling.Control.AllowUserInput);

            sourceSession.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
            await Task.Delay(75);
            Assert.False(sibling.IsControlledSubagentNavigationPane);
            Assert.Equal(OpenCodeControlInteractionMode.Interactive, sibling.Control.InteractionMode);
            Assert.True(sibling.Control.AllowUserInput);

            var completed = CreateExactTaskLifecycle(child, parentSessionId, "msg-1", "tool-1", OpenCodeToolStatus.Completed, DateTimeOffset.UtcNow);
            sourceSession.SetMessages(CreateAssistantTaskMessage("msg-1", "tool-1", OpenCodeToolStatus.Completed));
            sourceSession.ChildTaskLifecycles = [completed];
            sourceSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await Task.Delay(75);
            Assert.False(sibling.IsControlledSubagentNavigationPane);
            Assert.Equal(OpenCodeControlInteractionMode.Interactive, sibling.Control.InteractionMode);
            Assert.True(sibling.Control.AllowUserInput);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FixedRecentSubagentPanelsKeepStablePlaceholderSlotsAndAttachRecentChildrenAsMonitorOnly()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];

            Assert.True(await window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 3));
            Assert.False(source.Control.AllowMonitorChildSessionApprovalActions);
            var slots = window.ActiveTab.Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).ToArray();
            Assert.Equal(3, slots.Length);
            Assert.All(slots, slot =>
            {
                StubPaneLifecycle(slot);
                Assert.Null(slot.SubagentSessionReference);
                Assert.Equal(OpenCodeControlInteractionMode.Monitor, slot.Control.InteractionMode);
                Assert.False(slot.Control.AllowMonitorChildSessionApprovalActions);
            });
            await WaitForRenderHydrationAsync(window);
            Assert.Contains(slots[0].Id, window.PlaceholderPaneIdsForTesting);
            Assert.Contains("Waiting for subagent", FindControl<TextBlock>(window, $"Pane placeholder status for {slots[0].Title}").Text, StringComparison.Ordinal);

            var child1 = new OpenCodeSessionReference("child-1", null, "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", null);
            var child2 = new OpenCodeSessionReference("child-2", null, "Child Two", null, "agent-b", new OpenCodeModelSelection("provider", "model-b"), "msg-2", null);
            var child3 = new OpenCodeSessionReference("child-3", null, "Child Three", null, "agent-c", new OpenCodeModelSelection("provider", "model-c"), "msg-3", null);

            window.ObserveChildSessionsForTesting(source.Id, child1, child2, child3);
            await WaitUntilAsync(() => slots.All(slot => slot.IsStarted));

            Assert.Equal(new[] { "child-3", "child-2", "child-1" }, slots.Select(slot => slot.SubagentSessionReference?.SessionId).ToArray());
            Assert.Equal(new[] { "child-3", "child-2", "child-1" }, slots.Select(slot => slot.Control.RuntimeConfiguration!.ExistingSessionId).ToArray());
            Assert.All(slots, slot =>
            {
                Assert.Equal(OpenCodeControlInteractionMode.Monitor, slot.Control.InteractionMode);
                Assert.False(slot.Control.AllowUserInput);
                Assert.True(slot.Control.AllowMonitorChildSessionApprovalActions);
                Assert.False(slot.Control.FeatureToggles.ShowRuntimeActions);
                Assert.False(slot.Control.FeatureToggles.ShowAgentPicker);
            });
            Assert.Equal(slots.Select(slot => slot.Id).ToArray(), window.ExportShellStateForTesting().Tabs[0].Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).Select(pane => pane.Id).ToArray());

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FixedRecentSubagentPanelsApplyAssignsSlotsFromTaskStarts()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            var parentSessionId = source.Control.ActiveSessionId ?? "parent-1";
            source.RestoredSessionId = parentSessionId;
            source.Control.Session = new ZellijTestSession(parentSessionId);
            await WaitUntilAsync(() => string.Equals(source.Control.ActiveSessionId, parentSessionId, StringComparison.Ordinal));
            var child1 = new OpenCodeSessionReference("child-1", parentSessionId, "Beta child", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var child2 = new OpenCodeSessionReference("child-2", parentSessionId, "Alpha child", null, "agent-b", new OpenCodeModelSelection("provider", "model-b"), "msg-2", "tool-2");
            var child3 = new OpenCodeSessionReference("child-3", parentSessionId, "Gamma child", null, "agent-c", new OpenCodeModelSelection("provider", "model-c"), "msg-3", "tool-3");

            Assert.True(await window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 3));

            var slots = window.ActiveTab.Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).ToArray();
            parentSessionId = source.Control.ActiveSessionId ?? source.RestoredSessionId ?? parentSessionId;
            source.RestoredSessionId = parentSessionId;
            child1 = child1 with { ParentSessionId = parentSessionId };
            child2 = child2 with { ParentSessionId = parentSessionId };
            child3 = child3 with { ParentSessionId = parentSessionId };
            window.ObserveTaskStartedForTesting(source.Id, CreateSessionBoundTask(child1, parentSessionId, "msg-1", "tool-1"));
            window.ObserveTaskStartedForTesting(source.Id, CreateSessionBoundTask(child2, parentSessionId, "msg-2", "tool-2"));
            window.ObserveTaskStartedForTesting(source.Id, CreateSessionBoundTask(child3, parentSessionId, "msg-3", "tool-3"));
            await WaitUntilAsync(() => slots.All(slot => slot.SubagentSessionReference is not null));
            Assert.Equal(new[] { "child-3", "child-2", "child-1" }, slots.Select(slot => slot.SubagentSessionReference?.SessionId).ToArray());
            Assert.Equal(new[] { "child-3", "child-2", "child-1" }, slots.Select(slot => slot.RestoredSessionId).ToArray());

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SessionMenuSubagentPanelsSectionAppliesCountFourAndAssignsStartedTasks()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            var parentSessionId = source.Control.ActiveSessionId ?? "parent-1";
            source.RestoredSessionId = parentSessionId;
            source.Control.Session = new ZellijTestSession(parentSessionId);
            await WaitUntilAsync(() => string.Equals(source.Control.ActiveSessionId, parentSessionId, StringComparison.Ordinal));
            var child1 = new OpenCodeSessionReference("child-1", parentSessionId, "First child", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var child2 = new OpenCodeSessionReference("child-2", parentSessionId, "Second child", null, "agent-b", new OpenCodeModelSelection("provider", "model-b"), "msg-2", "tool-2");
            var child3 = new OpenCodeSessionReference("child-3", parentSessionId, "Third child", null, "agent-c", new OpenCodeModelSelection("provider", "model-c"), "msg-3", "tool-3");
            var child4 = new OpenCodeSessionReference("child-4", parentSessionId, "Fourth child", null, "agent-d", new OpenCodeModelSelection("provider", "model-d"), "msg-4", "tool-4");

            var detailGrid = Assert.IsType<Grid>(source.Control.ToolbarDetailContent);
            var fixedRecent = detailGrid.GetLogicalDescendants().OfType<RadioButton>().Single(control => AutomationProperties.GetName(control) == "Subagent Panels fixed recent for Operator");
            var countSelector = detailGrid.GetLogicalDescendants().OfType<NumericUpDown>().Single(control => AutomationProperties.GetName(control) == "Fixed recent Subagent Panels count for Operator");
            var applyButton = detailGrid.GetLogicalDescendants().OfType<Button>().Single(control => AutomationProperties.GetName(control) == "Apply Subagent Panels settings for Operator");
            Assert.Empty(window.GetVisualDescendants().OfType<Button>().Where(button => AutomationProperties.GetName(button) == "Subagent Panels for Operator"));
            fixedRecent.IsChecked = true;
            countSelector.Value = 4;
            Assert.True(countSelector.IsEnabled);
            applyButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => source.SubagentPanelsFixedRecentCount == 4);

            var slots = window.ActiveTab.Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).ToArray();
            Assert.Equal(4, slots.Length);
            Assert.Equal(ZellijSampleSubagentPanelsMode.FixedRecent, source.SubagentPanelsMode);
            parentSessionId = source.Control.ActiveSessionId ?? source.RestoredSessionId ?? parentSessionId;
            source.RestoredSessionId = parentSessionId;
            child1 = child1 with { ParentSessionId = parentSessionId };
            child2 = child2 with { ParentSessionId = parentSessionId };
            child3 = child3 with { ParentSessionId = parentSessionId };
            child4 = child4 with { ParentSessionId = parentSessionId };
            window.ObserveTaskStartedForTesting(source.Id, CreateSessionBoundTask(child1, parentSessionId, "msg-1", "tool-1"));
            window.ObserveTaskStartedForTesting(source.Id, CreateSessionBoundTask(child2, parentSessionId, "msg-2", "tool-2"));
            window.ObserveTaskStartedForTesting(source.Id, CreateSessionBoundTask(child3, parentSessionId, "msg-3", "tool-3"));
            window.ObserveTaskStartedForTesting(source.Id, CreateSessionBoundTask(child4, parentSessionId, "msg-4", "tool-4"));
            await WaitUntilAsync(() => slots.All(slot => slot.SubagentSessionReference is not null));
            Assert.Equal(new[] { "child-4", "child-3", "child-2", "child-1" }, slots.Select(slot => slot.SubagentSessionReference?.SessionId).ToArray());
            Assert.Equal(new[] { "child-4", "child-3", "child-2", "child-1" }, slots.Select(slot => slot.RestoredSessionId).ToArray());
            Assert.Null(Assert.IsType<Button>(FindControl<Button>(Assert.IsType<Grid>(source.Control.ToolbarDetailContent), "Workspace for Operator")).ContextMenu);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SessionMenuFixedRecentApplyAssignsSlotsFromTaskStarts()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            var parentSessionId = source.Control.ActiveSessionId ?? "parent-1";
            source.RestoredSessionId = parentSessionId;
            source.Control.Session = new ZellijTestSession(parentSessionId);
            await WaitUntilAsync(() => string.Equals(source.Control.ActiveSessionId, parentSessionId, StringComparison.Ordinal));
            var child1 = new OpenCodeSessionReference("child-1", parentSessionId, "Beta child", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var child2 = new OpenCodeSessionReference("child-2", parentSessionId, "Alpha child", null, "agent-b", new OpenCodeModelSelection("provider", "model-b"), "msg-2", "tool-2");
            var child3 = new OpenCodeSessionReference("child-3", parentSessionId, "Gamma child", null, "agent-c", new OpenCodeModelSelection("provider", "model-c"), "msg-3", "tool-3");

            var detailGrid = Assert.IsType<Grid>(source.Control.ToolbarDetailContent);
            detailGrid.GetLogicalDescendants().OfType<RadioButton>().Single(control => AutomationProperties.GetName(control) == "Subagent Panels fixed recent for Operator").IsChecked = true;
            detailGrid.GetLogicalDescendants().OfType<NumericUpDown>().Single(control => AutomationProperties.GetName(control) == "Fixed recent Subagent Panels count for Operator").Value = 3;
            detailGrid.GetLogicalDescendants().OfType<Button>().Single(control => AutomationProperties.GetName(control) == "Apply Subagent Panels settings for Operator").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            await WaitUntilAsync(() => source.SubagentPanelsFixedRecentCount == 3);
            var slots = window.ActiveTab.Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).ToArray();
            parentSessionId = source.Control.ActiveSessionId ?? source.RestoredSessionId ?? parentSessionId;
            source.RestoredSessionId = parentSessionId;
            child1 = child1 with { ParentSessionId = parentSessionId };
            child2 = child2 with { ParentSessionId = parentSessionId };
            child3 = child3 with { ParentSessionId = parentSessionId };
            window.ObserveTaskStartedForTesting(source.Id, CreateSessionBoundTask(child1, parentSessionId, "msg-1", "tool-1"));
            window.ObserveTaskStartedForTesting(source.Id, CreateSessionBoundTask(child2, parentSessionId, "msg-2", "tool-2"));
            window.ObserveTaskStartedForTesting(source.Id, CreateSessionBoundTask(child3, parentSessionId, "msg-3", "tool-3"));
            await WaitUntilAsync(() => slots.All(slot => slot.SubagentSessionReference is not null));
            Assert.Equal(new[] { "child-3", "child-2", "child-1" }, slots.Select(slot => slot.SubagentSessionReference?.SessionId).ToArray());

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SessionMenuUnconfiguredFixedRecentSelectorShowsTwoWithoutPersistingHiddenState()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            var detailGrid = Assert.IsType<Grid>(source.Control.ToolbarDetailContent);
            var countSelector = detailGrid.GetLogicalDescendants().OfType<NumericUpDown>().Single(control => AutomationProperties.GetName(control) == "Fixed recent Subagent Panels count for Operator");

            Assert.Equal(2m, countSelector.Value);
            Assert.Equal(0, source.SubagentPanelsFixedRecentCount);
            Assert.Equal(ZellijSampleSubagentPanelsMode.Off, source.SubagentPanelsMode);
            Assert.DoesNotContain(window.ActiveTab.Panes, pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal));
            var exportedSource = window.ExportShellStateForTesting().Tabs[0].Panes.Single(pane => string.Equals(pane.Id, source.Id, StringComparison.Ordinal));
            Assert.Equal(0, exportedSource.SubagentPanelsFixedRecentCount);
            Assert.Equal(ZellijSampleSubagentPanelsMode.Off, exportedSource.SubagentPanelsMode);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SubagentPanelsRejectOutOfRangeFixedRecentCountsWithoutCreatingSlots()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];

            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 13));

            Assert.Equal(0, source.SubagentPanelsFixedRecentCount);
            Assert.DoesNotContain(window.ActiveTab.Panes, pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal));
            Assert.Empty(window.GetVisualDescendants().OfType<Button>().Where(button => AutomationProperties.GetName(button) == "Subagent Panels for Operator"));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SubagentPanelsOffApplyClosesSlotsAndDisablesSource()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            Assert.True(await window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 2));
            var detailGrid = Assert.IsType<Grid>(source.Control.ToolbarDetailContent);
            detailGrid.GetLogicalDescendants().OfType<RadioButton>().Single(control => AutomationProperties.GetName(control) == "Subagent Panels off for Operator").IsChecked = true;
            detailGrid.GetLogicalDescendants().OfType<Button>().Single(control => AutomationProperties.GetName(control) == "Apply Subagent Panels settings for Operator").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => source.SubagentPanelsFixedRecentCount == 0);

            Assert.DoesNotContain(window.ActiveTab.Panes, pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal));
            Assert.Equal(ZellijSampleSubagentPanelsMode.Off, source.SubagentPanelsMode);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SessionMenuFixedRecentInvalidCountsBlockAndPreservePriorSlots()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            Assert.True(await window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 3));
            var originalSlotIds = window.ActiveTab.Panes
                .Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal))
                .Select(pane => pane.Id)
                .ToArray();

            var firstDetail = Assert.IsType<Grid>(source.Control.ToolbarDetailContent);
            firstDetail.GetLogicalDescendants().OfType<RadioButton>().Single(control => AutomationProperties.GetName(control) == "Subagent Panels fixed recent for Operator").IsChecked = true;
            var firstCountSelector = firstDetail.GetLogicalDescendants().OfType<NumericUpDown>().Single(control => AutomationProperties.GetName(control) == "Fixed recent Subagent Panels count for Operator");
            firstCountSelector.Value = null;
            firstDetail.GetLogicalDescendants().OfType<Button>().Single(control => AutomationProperties.GetName(control) == "Apply Subagent Panels settings for Operator").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.Equal(3, source.SubagentPanelsFixedRecentCount);
            Assert.Equal(originalSlotIds, window.ActiveTab.Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).Select(pane => pane.Id).ToArray());
            Assert.Contains("whole number from 1 to 12", window.StatusText, StringComparison.Ordinal);
            Assert.Contains("whole number from 1 to 12", AutomationProperties.GetHelpText(firstCountSelector), StringComparison.Ordinal);

            var secondDetail = Assert.IsType<Grid>(source.Control.ToolbarDetailContent);
            secondDetail.GetLogicalDescendants().OfType<RadioButton>().Single(control => AutomationProperties.GetName(control) == "Subagent Panels fixed recent for Operator").IsChecked = true;
            secondDetail.GetLogicalDescendants().OfType<NumericUpDown>().Single(control => AutomationProperties.GetName(control) == "Fixed recent Subagent Panels count for Operator").Value = 2.5m;
            secondDetail.GetLogicalDescendants().OfType<Button>().Single(control => AutomationProperties.GetName(control) == "Apply Subagent Panels settings for Operator").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.Equal(3, source.SubagentPanelsFixedRecentCount);
            Assert.Equal(originalSlotIds, window.ActiveTab.Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).Select(pane => pane.Id).ToArray());
            Assert.DoesNotContain(window.ActiveTab.Panes, pane => string.Equals(pane.Id, "a-1-subagent-slot-4", StringComparison.Ordinal));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SubagentSlotsHideWorkspaceAffordanceAndCannotBecomeSources()
    {
        using var workspace = TemporaryDirectory.Create();
        using var nextWorkspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            Assert.True(await window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 1));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal));
            StubPaneLifecycle(slot);
            await WaitForRenderHydrationAsync(window);

            Assert.True(slot.IsSubagentSlot);
            Assert.False(slot.CurrentWorkspaceButton?.IsVisible ?? false);
            Assert.False(slot.CurrentResetWorkspaceButton?.IsVisible ?? false);
            Assert.Null(slot.CurrentSubagentPanelsButton);

            Assert.False(await window.ConfigureFixedRecentSubagentPanelsForTestingAsync(slot.Id, 1));

            Assert.Equal(0, slot.SubagentPanelsFixedRecentCount);
            Assert.Contains("source pane", window.StatusText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(window.ActiveTab.Panes, pane => string.Equals(pane.SubagentSourcePaneId, slot.Id, StringComparison.Ordinal));

            Assert.False(await window.ChangePaneWorkspaceAsync(slot, ZellijSampleWorkspaceReference.Local(nextWorkspace.Path)));

            Assert.True(slot.IsSubagentSlot);
            Assert.Equal(source.Id, slot.SubagentSourcePaneId);
            Assert.Null(slot.WorkspaceOverride);
            Assert.Contains("subagent slots", window.StatusText, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("cannot be retargeted", window.StatusText, StringComparison.OrdinalIgnoreCase);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PersistedSubagentSlotMetadataRestoresMonitorSlotAssignment()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "subagent-slot-roundtrip-state.json");

        await _session.Dispatch(async () =>
        {
            var first = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath));
            StubSeededPaneLifecycle(first);
            first.Show();
            await WaitForRenderHydrationAsync(first);
            var source = first.ActiveTab.Panes[0];
            Assert.True(await first.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 1));
            var childReference = new OpenCodeSessionReference(
                "child-1",
                null,
                "Child One",
                "subagent detail",
                "agent-a",
                new OpenCodeModelSelection("provider", "model-a", "variant-a"),
                "msg-1",
                "tool-1");

            first.ObserveChildSessionsForTesting(source.Id, childReference);
            var firstSlot = first.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal));
            await WaitUntilAsync(() => string.Equals(firstSlot.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));
            first.SaveShellStateForTesting(statePath);
            await CloseShownWindowAndDrainAsync(first);

            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            var recoveredSource = recovered.ActiveTab.Panes.Single(pane => string.Equals(pane.Id, source.Id, StringComparison.Ordinal));
            var recoveredSlot = recovered.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal));

            Assert.Equal(1, recoveredSource.SubagentPanelsFixedRecentCount);
            Assert.True(recoveredSlot.IsSubagentSlot);
            Assert.Equal(source.Id, recoveredSlot.SubagentSourcePaneId);
            Assert.Equal(0, recoveredSlot.SubagentSlotIndex);
            Assert.Equal("child-1", recoveredSlot.RestoredSessionId);
            Assert.Equal("child-1", recoveredSlot.SubagentSessionReference!.SessionId);
            Assert.Equal("Child One", recoveredSlot.SubagentSessionReference.Title);
            Assert.Equal("subagent detail", recoveredSlot.SubagentSessionReference.Description);
            Assert.Equal("agent-a", recoveredSlot.SubagentSessionReference.Agent);
            Assert.Equal("provider", recoveredSlot.SubagentSessionReference.Model!.ProviderId);
            Assert.Equal("model-a", recoveredSlot.SubagentSessionReference.Model.ModelId);
            Assert.Equal("variant-a", recoveredSlot.SubagentSessionReference.Model.Variant);
            Assert.Equal("msg-1", recoveredSlot.SubagentSessionReference.SourceMessageId);
            Assert.Equal("tool-1", recoveredSlot.SubagentSessionReference.SourceToolCallId);
            Assert.Equal(1, recoveredSlot.SubagentActivationOrdinal);
            Assert.Equal(OpenCodeControlInteractionMode.Monitor, recoveredSlot.Control.InteractionMode);
            Assert.False(recoveredSlot.Control.AllowUserInput);
            Assert.Equal("agent-a", recoveredSlot.SessionRunTarget!.Agent);
            Assert.Equal("model-a", recoveredSlot.SessionRunTarget.ModelId);

            recovered.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public void SubagentActivationKeysAcceptCanonicalAndLegacyShapesButRejectMalformedOrAmbiguousValues()
    {
        var method = typeof(MainWindow).GetMethod(
            "IsStableSubagentActivationKey",
            BindingFlags.Static | BindingFlags.NonPublic)!;
        var key = new OpenCodeSessionBoundTaskKey("parent", "message", "call");

        Assert.True((bool)method.Invoke(null, new object[] { key.StableId })!);
        Assert.True((bool)method.Invoke(null, new object[] { key.LegacyStableId })!);
        Assert.False((bool)method.Invoke(null, new object[] { "v2:YQ.Yg" })!);
        Assert.False((bool)method.Invoke(null, new object[] { "v2:YQ==.Yg.Yw" })!);
        Assert.False((bool)method.Invoke(null, new object[] { "parent\u001fmessage" })!);
        Assert.False((bool)method.Invoke(null, new object[] { "parent\u001fmessage\u001fcall\u001fextra" })!);
    }

    [Fact]
    public async Task RestoredFixedRecentTaskStartForSameChildDoesNotDuplicateOrPromoteActivation()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "subagent-restored-stable-key-state.json");
        var binding = new ZellijSampleSessionBindingState(ZellijSampleWorkspaceTargetKind.LocalCurrentRid, null, Path.GetFullPath(workspace.Path));
        var child = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
        var stableKey = new OpenCodeSessionBoundTaskKey("parent-1", "msg-1", "tool-1").StableId;
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-a",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 2,
            [
                new ZellijSampleShellTabState(
                    "tab-a",
                    "Recovered A",
                    workspace.Path,
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [
                        new ZellijSampleShellPaneState("a-1", "Operator", null, "parent-1")
                        {
                            SessionBinding = binding,
                            SubagentPanelsFixedRecentCount = 2,
                            SubagentPanelsMode = ZellijSampleSubagentPanelsMode.FixedRecent,
                            SubagentActivationRegistry = [new ZellijSampleSubagentActivationState(child, 5)],
                        },
                        new ZellijSampleShellPaneState("a-1-subagent-slot-1", "Subagent 1", null, "child-1")
                        {
                            SessionBinding = binding,
                            SubagentSourcePaneId = "a-1",
                            SubagentSlotIndex = 0,
                            SubagentSessionReference = child,
                            SubagentActivationOrdinal = 5,
                        },
                        new ZellijSampleShellPaneState("a-1-subagent-slot-2", "Subagent 2", null, null)
                        {
                            SubagentSourcePaneId = "a-1",
                            SubagentSlotIndex = 1,
                        },
                    ]),
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await _session.Dispatch(async () =>
        {
            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            var source = recovered.Tabs[0].Panes.Single(pane => string.Equals(pane.Id, "a-1", StringComparison.Ordinal));
            var sourceSession = new ZellijTestSession("parent-1");
            source.Control.Session = sourceSession;
            var slots = recovered.Tabs[0].Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).ToArray();

            Assert.Equal([stableKey], source.SubagentActivationRegistry.Keys.ToArray());
            Assert.Equal(["child-1", null], slots.Select(slot => slot.SubagentSessionReference?.SessionId).ToArray());
            var canonicalActivation = Assert.Single(source.SubagentActivationRegistry.Values);
            var legacyKey = new OpenCodeSessionBoundTaskKey("parent-1", "msg-1", "tool-1").LegacyStableId;
            source.SubagentActivationRegistry[legacyKey] = canonicalActivation with { ActivationOrdinal = 7 };

            recovered.ObserveTaskStartedForTesting(source.Id, CreateSessionBoundTask(child, "parent-1", "msg-1", "tool-1"));
            await Task.Delay(50);

            slots = recovered.Tabs[0].Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).ToArray();
            Assert.Equal([stableKey], source.SubagentActivationRegistry.Keys.ToArray());
            Assert.Equal(5, Assert.Single(source.SubagentActivationRegistry.Values).ActivationOrdinal);
            Assert.Equal(["child-1", null], slots.Select(slot => slot.SubagentSessionReference?.SessionId).ToArray());
            Assert.Equal(1, slots.Count(slot => string.Equals(slot.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal)));

            recovered.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RestoredFixedRecentSubagentChildSessionsChangedForSameChildDoesNotDuplicateOrPromoteActivation()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "subagent-restored-stable-key-child-snapshot-state.json");
        var binding = new ZellijSampleSessionBindingState(ZellijSampleWorkspaceTargetKind.LocalCurrentRid, null, Path.GetFullPath(workspace.Path));
        var child = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
        var stableKey = new OpenCodeSessionBoundTaskKey("parent-1", "msg-1", "tool-1").StableId;
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-a",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 2,
            [
                new ZellijSampleShellTabState(
                    "tab-a",
                    "Recovered A",
                    workspace.Path,
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [
                        new ZellijSampleShellPaneState("a-1", "Operator", null, "parent-1")
                        {
                            SessionBinding = binding,
                            SubagentPanelsFixedRecentCount = 2,
                            SubagentPanelsMode = ZellijSampleSubagentPanelsMode.FixedRecent,
                            SubagentActivationRegistry = [new ZellijSampleSubagentActivationState(child, 5)],
                        },
                        new ZellijSampleShellPaneState("a-1-subagent-slot-1", "Subagent 1", null, "child-1")
                        {
                            SessionBinding = binding,
                            SubagentSourcePaneId = "a-1",
                            SubagentSlotIndex = 0,
                            SubagentSessionReference = child,
                            SubagentActivationOrdinal = 5,
                        },
                        new ZellijSampleShellPaneState("a-1-subagent-slot-2", "Subagent 2", null, null)
                        {
                            SubagentSourcePaneId = "a-1",
                            SubagentSlotIndex = 1,
                        },
                    ]),
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await _session.Dispatch(async () =>
        {
            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            var source = recovered.Tabs[0].Panes.Single(pane => string.Equals(pane.Id, "a-1", StringComparison.Ordinal));
            var sourceSession = new ZellijTestSession("parent-1");
            source.Control.Session = sourceSession;
            var slots = recovered.Tabs[0].Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).ToArray();
            Assert.All(slots, slot => StubPaneLifecycle(slot));

            Assert.Equal([stableKey], source.SubagentActivationRegistry.Keys.ToArray());
            Assert.Equal(["child-1", null], slots.Select(slot => slot.SubagentSessionReference?.SessionId).ToArray());

            sourceSession.SetCapabilities(OpenCodeSessionCapabilities.Empty with
            {
                SupportsChildSessions = true,
                ChildSessions = [child with { Title = "Child One refreshed", SourceMessageId = null, SourceToolCallId = null }],
            });
            sourceSession.RaiseChanged(OpenCodeSessionChangeKind.Capabilities);

            await WaitUntilAsync(() => string.Equals(source.Control.ChildSessions.SingleOrDefault()?.Title, "Child One refreshed", StringComparison.Ordinal));
            await WaitUntilAsync(() => string.Equals(slots[0].SubagentSessionReference?.Title, "Child One refreshed", StringComparison.Ordinal));

            Assert.Equal([stableKey], source.SubagentActivationRegistry.Keys.ToArray());
            Assert.Equal(5, Assert.Single(source.SubagentActivationRegistry.Values).ActivationOrdinal);
            Assert.Equal("Child One refreshed", Assert.Single(source.SubagentActivationRegistry.Values).Reference.Title);
            Assert.Equal("msg-1", Assert.Single(source.SubagentActivationRegistry.Values).Reference.SourceMessageId);
            Assert.Equal("tool-1", Assert.Single(source.SubagentActivationRegistry.Values).Reference.SourceToolCallId);
            Assert.Equal(["child-1", null], slots.Select(slot => slot.SubagentSessionReference?.SessionId).ToArray());
            Assert.Equal(1, slots.Count(slot => string.Equals(slot.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal)));

            recovered.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RestoredInvalidFixedRecentSubagentPanelsStateFailsClosed()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "subagent-count-clamp-state.json");
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-a",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 2,
            [
                new ZellijSampleShellTabState(
                    "tab-a",
                    "Recovered A",
                    workspace.Path,
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [
                        new ZellijSampleShellPaneState("a-1", "Operator", null, null)
                        {
                            SubagentPanelsFixedRecentCount = 99,
                            SubagentPanelsMode = ZellijSampleSubagentPanelsMode.FixedRecent,
                        },
                        new ZellijSampleShellPaneState("a-1-subagent-slot-1", "Subagent 1", null, "child-stale-1")
                        {
                            SubagentSourcePaneId = "a-1",
                            SubagentSlotIndex = 0,
                            SubagentSessionReference = new OpenCodeSessionReference("child-stale-1", "parent-stale", "Stale 1", null, "agent-a", null, "msg-1", "tool-1"),
                            SubagentActivationOrdinal = 1,
                        },
                        new ZellijSampleShellPaneState("a-1-subagent-slot-2", "Subagent 2", null, "child-stale-2")
                        {
                            SubagentSourcePaneId = "a-1",
                            SubagentSlotIndex = 1,
                            SubagentSessionReference = new OpenCodeSessionReference("child-stale-2", "parent-stale", "Stale 2", null, "agent-b", null, "msg-2", "tool-2"),
                            SubagentActivationOrdinal = 2,
                        },
                    ]),
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await _session.Dispatch(() =>
        {
            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));

            Assert.Equal(0, recovered.Tabs[0].Panes[0].SubagentPanelsFixedRecentCount);
            Assert.Equal(ZellijSampleSubagentPanelsMode.Off, recovered.Tabs[0].Panes[0].SubagentPanelsMode);
            Assert.Single(recovered.Tabs[0].Panes);
            Assert.DoesNotContain(recovered.Tabs[0].Panes, pane => string.Equals(pane.SubagentSourcePaneId, "a-1", StringComparison.Ordinal));
            Assert.Empty(recovered.Tabs[0].Panes[0].SubagentActivationRegistry);

            recovered.Close();
            return Task.FromResult(true);
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RestoredCountOnlySubagentPanelsStateDoesNotReenableFixedRecent()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "subagent-count-only-state.json");
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-a",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 2,
            [
                new ZellijSampleShellTabState(
                    "tab-a",
                    "Recovered A",
                    workspace.Path,
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [
                        new ZellijSampleShellPaneState("a-1", "Operator", null, null)
                        {
                            SubagentPanelsFixedRecentCount = 3,
                        },
                        new ZellijSampleShellPaneState("a-1-subagent-slot-1", "Subagent 1", null, "child-stale-1")
                        {
                            SubagentSourcePaneId = "a-1",
                            SubagentSlotIndex = 0,
                            SubagentSessionReference = new OpenCodeSessionReference("child-stale-1", "parent-stale", "Stale 1", null, "agent-a", null, "msg-1", "tool-1"),
                            SubagentActivationOrdinal = 1,
                        },
                        new ZellijSampleShellPaneState("a-1-subagent-slot-2", "Subagent 2", null, "child-stale-2")
                        {
                            SubagentSourcePaneId = "a-1",
                            SubagentSlotIndex = 1,
                            SubagentSessionReference = new OpenCodeSessionReference("child-stale-2", "parent-stale", "Stale 2", null, "agent-b", null, "msg-2", "tool-2"),
                            SubagentActivationOrdinal = 2,
                        },
                    ]),
            ]);
        var json = JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web))
            .Replace(",\"subagentPanelsMode\":0", string.Empty, StringComparison.Ordinal);
        await File.WriteAllTextAsync(statePath, json);

        await _session.Dispatch(() =>
        {
            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));

            Assert.Equal(0, recovered.Tabs[0].Panes[0].SubagentPanelsFixedRecentCount);
            Assert.Equal(ZellijSampleSubagentPanelsMode.Off, recovered.Tabs[0].Panes[0].SubagentPanelsMode);
            Assert.Single(recovered.Tabs[0].Panes);
            Assert.DoesNotContain(recovered.Tabs[0].Panes, pane => string.Equals(pane.SubagentSourcePaneId, "a-1", StringComparison.Ordinal));
            Assert.Empty(recovered.Tabs[0].Panes[0].SubagentActivationRegistry);

            recovered.Close();
            return Task.FromResult(true);
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RestoredExplicitFixedRecentCountThreeRemainsConfigured()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "subagent-count-three-state.json");
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-a",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 2,
            [
                new ZellijSampleShellTabState(
                    "tab-a",
                    "Recovered A",
                    workspace.Path,
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [
                        new ZellijSampleShellPaneState("a-1", "Operator", null, null)
                        {
                            SubagentPanelsFixedRecentCount = 3,
                            SubagentPanelsMode = ZellijSampleSubagentPanelsMode.FixedRecent,
                        },
                        new ZellijSampleShellPaneState("a-1-subagent-slot-1", "Subagent 1", null, null)
                        {
                            SubagentSourcePaneId = "a-1",
                            SubagentSlotIndex = 0,
                        },
                        new ZellijSampleShellPaneState("a-1-subagent-slot-2", "Subagent 2", null, null)
                        {
                            SubagentSourcePaneId = "a-1",
                            SubagentSlotIndex = 1,
                        },
                        new ZellijSampleShellPaneState("a-1-subagent-slot-3", "Subagent 3", null, null)
                        {
                            SubagentSourcePaneId = "a-1",
                            SubagentSlotIndex = 2,
                        },
                    ]),
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await _session.Dispatch(() =>
        {
            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            var recoveredSource = recovered.Tabs[0].Panes.Single(pane => string.Equals(pane.Id, "a-1", StringComparison.Ordinal));
            var recoveredSlots = recovered.Tabs[0].Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, "a-1", StringComparison.Ordinal)).ToArray();

            Assert.Equal(3, recoveredSource.SubagentPanelsFixedRecentCount);
            Assert.Equal(ZellijSampleSubagentPanelsMode.FixedRecent, recoveredSource.SubagentPanelsMode);
            Assert.Equal(3, recoveredSlots.Length);
            Assert.All(recoveredSlots, slot => Assert.Equal(OpenCodeControlInteractionMode.Monitor, slot.Control.InteractionMode));

            recovered.Close();
            return Task.FromResult(true);
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FixedRecentSubagentPanelsReorderSequentialChildDiscoveryWithoutDuplicates()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];

            Assert.True(await window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 2));
            var slots = window.ActiveTab.Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).ToArray();
            Assert.All(slots, slot => StubPaneLifecycle(slot));

            var child1 = new OpenCodeSessionReference("child-1", null, "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", null);
            var child2 = new OpenCodeSessionReference("child-2", null, "Child Two", null, "agent-b", new OpenCodeModelSelection("provider", "model-b"), "msg-2", null);
            var child3 = new OpenCodeSessionReference("child-3", null, "Child Three", null, "agent-c", new OpenCodeModelSelection("provider", "model-c"), "msg-3", null);

            window.ObserveChildSessionsForTesting(source.Id, child1);
            Assert.Equal(new[] { "child-1", null }, slots.Select(slot => slot.SubagentSessionReference?.SessionId).ToArray());
            window.ObserveChildSessionsForTesting(source.Id, child2);
            Assert.Equal(new[] { "child-2", "child-1" }, slots.Select(slot => slot.SubagentSessionReference?.SessionId).ToArray());
            window.ObserveChildSessionsForTesting(source.Id, child3);

            Assert.Equal(new[] { "child-3", "child-2" }, slots.Select(slot => slot.SubagentSessionReference?.SessionId).ToArray());
            Assert.DoesNotContain(slots, slot => string.Equals(slot.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));
            Assert.Equal(2, slots.Select(slot => slot.SubagentSessionReference?.SessionId).Distinct(StringComparer.Ordinal).Count());

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FixedRecentSubagentPanelsDoNotPromoteDisplacedOlderChildWhenSeenAgain()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];

            Assert.True(await window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 2));
            var slots = window.ActiveTab.Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).ToArray();
            Assert.All(slots, slot => StubPaneLifecycle(slot));
            var child1 = new OpenCodeSessionReference("child-1", null, "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var child2 = new OpenCodeSessionReference("child-2", null, "Child Two", null, "agent-b", new OpenCodeModelSelection("provider", "model-b"), "msg-2", "tool-2");
            var child3 = new OpenCodeSessionReference("child-3", null, "Child Three", null, "agent-c", new OpenCodeModelSelection("provider", "model-c"), "msg-3", "tool-3");

            window.ObserveChildSessionsForTesting(source.Id, child1, child2, child3);
            Assert.Equal(new[] { "child-3", "child-2" }, slots.Select(slot => slot.SubagentSessionReference?.SessionId).ToArray());

            window.ObserveChildSessionsForTesting(source.Id, child1 with { Title = "Child One refreshed" });

            Assert.Equal(new[] { "child-3", "child-2" }, slots.Select(slot => slot.SubagentSessionReference?.SessionId).ToArray());
            Assert.Equal("Child One refreshed", source.SubagentActivationRegistry["child-1"].Reference.Title);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FixedRecentSubagentPanelsSameSessionMetadataDoesNotRestartOrReorderSlot()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];

            Assert.True(await window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 1));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal));
            var starts = 0;
            StubPaneLifecycle(slot);
            slot.StartControlAsync = (control, _) =>
            {
                starts++;
                return Task.CompletedTask;
            };
            var child = new OpenCodeSessionReference("child-1", null, "Old title", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");

            window.ObserveChildSessionsForTesting(source.Id, child);
            await WaitUntilAsync(() => slot.IsStarted && starts == 1);

            window.ObserveChildSessionsForTesting(source.Id, child with { Title = "New title", Agent = "agent-b", Model = new OpenCodeModelSelection("provider", "model-b") });

            Assert.Equal(1, starts);
            Assert.True(slot.IsStarted);
            Assert.Equal("child-1", slot.SubagentSessionReference?.SessionId);
            Assert.Equal("New title", slot.SubagentSessionReference?.Title);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FixedRecentSubagentPanelsRestartSlotWhenAssignmentChangesDuringStartup()
    {
        using var workspace = TemporaryDirectory.Create();
        var startupEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseStartup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            var starts = new List<string?>();
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(
                slot,
                startOverride: async (pane, control, token) =>
                {
                    starts.Add(control.RuntimeConfiguration?.ExistingSessionId);
                    startupEntered.TrySetResult();
                    await releaseStartup.Task.WaitAsync(token);
                });
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            Assert.True(await window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 1));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal));
            var child1 = new OpenCodeSessionReference("child-1", null, "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var child2 = new OpenCodeSessionReference("child-2", null, "Child Two", null, "agent-b", new OpenCodeModelSelection("provider", "model-b"), "msg-2", "tool-2");

            window.ObserveChildSessionsForTesting(source.Id, child1);
            await startupEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal("child-1", Assert.Single(starts));
            Assert.True(slot.IsOperationInProgress);
            Assert.Equal(ZellijSamplePaneOperationKind.Starting, slot.OperationKind);

            window.ObserveChildSessionsForTesting(source.Id, child1, child2);
            Assert.Equal("child-2", slot.RestoredSessionId);
            releaseStartup.SetResult();

            await WaitUntilAsync(() => slot.IsStarted
                && !slot.IsOperationInProgress
                && starts.Count >= 2
                && string.Equals(slot.Control.RuntimeConfiguration?.ExistingSessionId, "child-2", StringComparison.Ordinal));

            Assert.Equal(new string?[] { "child-1", "child-2" }, starts);
            Assert.Equal("child-2", slot.SubagentSessionReference?.SessionId);
            Assert.Equal("child-2", slot.Control.RuntimeConfiguration?.ExistingSessionId);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FixedRecentSubagentPanelsRestartSlotUsesLatestAssignmentWhenRealStartupReportsOriginalActiveSession()
    {
        using var workspace = TemporaryDirectory.Create();
        var startupEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseStartup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            var starts = new List<string?>();
            window.SubagentSlotCreatedForTesting = slot =>
            {
                StubPaneLifecycle(
                    slot,
                    startOverride: async (pane, control, token) =>
                    {
                        var requestedSessionId = control.RuntimeConfiguration?.ExistingSessionId;
                        starts.Add(requestedSessionId);
                        control.Session = new ZellijTestSession(requestedSessionId!);
                        startupEntered.TrySetResult();
                        await releaseStartup.Task.WaitAsync(token);
                    });
                slot.ResetControlAsync = static (control, token) => control.ResetAsync(token);
            };
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            Assert.True(await window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 1));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal));
            var child1 = new OpenCodeSessionReference("child-1", null, "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var child2 = new OpenCodeSessionReference("child-2", null, "Child Two", null, "agent-b", new OpenCodeModelSelection("provider", "model-b"), "msg-2", "tool-2");

            window.ObserveChildSessionsForTesting(source.Id, child1);
            await startupEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal("child-1", Assert.Single(starts));
            Assert.True(slot.IsOperationInProgress);
            Assert.Equal(ZellijSamplePaneOperationKind.Starting, slot.OperationKind);

            window.ObserveChildSessionsForTesting(source.Id, child1, child2);
            Assert.Equal("child-2", slot.RestoredSessionId);
            releaseStartup.SetResult();

            await WaitUntilAsync(() => slot.IsStarted
                && !slot.IsOperationInProgress
                && starts.Count >= 2
                && string.Equals(slot.Control.RuntimeConfiguration?.ExistingSessionId, "child-2", StringComparison.Ordinal));

            Assert.Equal(new string?[] { "child-1", "child-2" }, starts);
            Assert.Equal("child-2", slot.SubagentSessionReference?.SessionId);
            Assert.Equal("child-2", slot.RestoredSessionId);
            Assert.Equal("child-2", slot.Control.ActiveSessionId);
            Assert.Equal("child-2", slot.Control.RuntimeConfiguration?.ExistingSessionId);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FixedRecentSubagentPanelsPendingStartupReconfigureResetsWithoutShutdownPoisoningControl()
    {
        using var workspace = TemporaryDirectory.Create();
        var firstStartupEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirstStartup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            var starts = new List<string?>();
            var shutdowns = 0;
            window.SubagentSlotCreatedForTesting = slot =>
            {
                SetControlStartSessionFactoryForTesting(slot.Control, async (configuration, _, _, token) =>
                {
                    starts.Add(configuration.ExistingSessionId);
                    if (starts.Count == 1)
                    {
                        firstStartupEntered.TrySetResult();
                        await releaseFirstStartup.Task.WaitAsync(token);
                    }

                    return new ZellijTestSession(configuration.ExistingSessionId!);
                });
                slot.ResetControlAsync = static (control, token) => control.ResetAsync(token);
                slot.StartControlAsync = static (control, token) => control.StartAsync(token);
                slot.ShutdownControlAsync = (control, token) =>
                {
                    shutdowns++;
                    return control.ShutdownAsync(token);
                };
            };
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            Assert.True(await window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 1));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal));
            var child1 = new OpenCodeSessionReference("child-1", null, "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var child2 = new OpenCodeSessionReference("child-2", null, "Child Two", null, "agent-b", new OpenCodeModelSelection("provider", "model-b"), "msg-2", "tool-2");

            window.ObserveChildSessionsForTesting(source.Id, child1);
            await firstStartupEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal("child-1", Assert.Single(starts));
            Assert.True(slot.IsOperationInProgress);
            Assert.Equal(ZellijSamplePaneOperationKind.Starting, slot.OperationKind);

            window.ObserveChildSessionsForTesting(source.Id, child1, child2);
            releaseFirstStartup.SetResult();

            await WaitUntilAsync(() => slot.IsStarted
                && !slot.IsOperationInProgress
                && starts.Count == 2
                && string.Equals(slot.Control.RuntimeConfiguration?.ExistingSessionId, "child-2", StringComparison.Ordinal));

            Assert.Equal(new string?[] { "child-1", "child-2" }, starts);
            Assert.Equal(0, shutdowns);
            Assert.False(slot.StartupFailed);
            Assert.Equal("child-2", slot.Control.ActiveSessionId);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FixedRecentSubagentPanelsConvergeThreeSlotsAfterSequentialDiscoveriesDuringStartup()
    {
        using var workspace = TemporaryDirectory.Create();
        var firstThreeStartsEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseStartup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            var starts = new List<(string PaneId, string? SessionId)>();
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(
                slot,
                startOverride: async (pane, control, token) =>
                {
                    starts.Add((pane.Id, control.RuntimeConfiguration?.ExistingSessionId));
                    if (starts.Count >= 3)
                    {
                        firstThreeStartsEntered.TrySetResult();
                    }

                    await releaseStartup.Task.WaitAsync(token);
                });
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            Assert.True(await window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 3));
            var slots = window.ActiveTab.Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).ToArray();
            var child1 = new OpenCodeSessionReference("child-1", null, "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var child2 = new OpenCodeSessionReference("child-2", null, "Child Two", null, "agent-b", new OpenCodeModelSelection("provider", "model-b"), "msg-2", "tool-2");
            var child3 = new OpenCodeSessionReference("child-3", null, "Child Three", null, "agent-c", new OpenCodeModelSelection("provider", "model-c"), "msg-3", "tool-3");

            window.ObserveChildSessionsForTesting(source.Id, child1);
            await WaitUntilAsync(() => starts.Count >= 1);
            window.ObserveChildSessionsForTesting(source.Id, child1, child2);
            await WaitUntilAsync(() => starts.Count >= 2);
            window.ObserveChildSessionsForTesting(source.Id, child1, child2, child3);
            await firstThreeStartsEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));

            Assert.Equal(new string?[] { "child-3", "child-2", "child-1" }, slots.Select(slot => slot.RestoredSessionId).ToArray());
            Assert.All(slots, slot => Assert.True(slot.IsOperationInProgress));
            releaseStartup.SetResult();

            await WaitUntilAsync(() => slots.All(slot => slot.IsStarted && !slot.IsOperationInProgress)
                && slots.Select(slot => slot.Control.RuntimeConfiguration?.ExistingSessionId).SequenceEqual(new string?[] { "child-3", "child-2", "child-1" }));

            Assert.Equal(new string?[] { "child-3", "child-2", "child-1" }, slots.Select(slot => slot.SubagentSessionReference?.SessionId).ToArray());
            Assert.Contains(starts, start => start.PaneId == slots[0].Id && start.SessionId == "child-1");
            Assert.Contains(starts, start => start.PaneId == slots[0].Id && start.SessionId == "child-3");
            Assert.Contains(starts, start => start.PaneId == slots[1].Id && start.SessionId == "child-1");
            Assert.Contains(starts, start => start.PaneId == slots[1].Id && start.SessionId == "child-2");

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public void AllActiveSubagentIdentityIsStructuralAcrossDelimiterCollisions()
    {
        var method = typeof(MainWindow).GetMethod(
            "CreateAllActiveSubagentKey",
            BindingFlags.Static | BindingFlags.NonPublic,
            binder: null,
            types: [typeof(string), typeof(string), typeof(string), typeof(string)],
            modifiers: null)!;

        var left = method.Invoke(null, ["source\u001fparent", "message", "call", "tail"]);
        var right = method.Invoke(null, ["source", "parent", "message", "call\u001ftail"]);

        Assert.NotNull(left);
        Assert.NotNull(right);
        Assert.NotEqual(left, right);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsOpenGraceCancelAndRemoveShellOnly()
    {
        using var workspace = TemporaryDirectory.Create();
        var graceTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, token) => graceTcs.Task.WaitAsync(token);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));
            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var running = CreateExactTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var completed = running with { Status = OpenCodeToolStatus.Completed };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
            await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal)));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));
            await WaitUntilAsync(() => slot.IsStarted);
            var shutdowns = 0;
            slot.ShutdownControlAsync = (_, _) =>
            {
                shutdowns++;
                return Task.CompletedTask;
            };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, completed);
            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
            graceTcs.SetResult();
            await Task.Delay(50);
            Assert.Contains(slot, window.ActiveTab.Panes);
            Assert.Equal(0, shutdowns);

            graceTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, token) => graceTcs.Task.WaitAsync(token);
            window.ObserveChildTaskLifecyclesForTesting(source.Id, completed);
            graceTcs.SetResult();
            await WaitUntilAsync(() => !window.ActiveTab.Panes.Contains(slot));

            Assert.Equal(1, shutdowns);
            Assert.Equal(ZellijSampleSubagentPanelsMode.AllActive, source.SubagentPanelsMode);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsChildBusyStateCancelsGraceAndClosesAfterInactiveGrace()
    {
        using var workspace = TemporaryDirectory.Create();
        var graceDelays = new List<TaskCompletionSource>();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, token) =>
            {
                var delay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                graceDelays.Add(delay);
                return delay.Task.WaitAsync(token);
            };
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));
            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var running = CreateExactTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var completed = running with { Status = OpenCodeToolStatus.Completed };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
            await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal)));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));
            await WaitUntilAsync(() => slot.IsStarted);
            var childSession = new ZellijTestSession("child-1");
            slot.Control.Session = childSession;
            var shutdowns = 0;
            slot.ShutdownControlAsync = (_, _) =>
            {
                shutdowns++;
                return Task.CompletedTask;
            };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, completed);
            await WaitUntilAsync(() => graceDelays.Count == 1);
            childSession.SetState(OpenCodeSessionState.WaitingForApproval, "Waiting for approval");
            graceDelays[0].SetResult();
            await Task.Delay(50);

            Assert.Contains(slot, window.ActiveTab.Panes);
            Assert.Equal(0, shutdowns);
            Assert.Single(graceDelays);

            childSession.SetState(OpenCodeSessionState.Ready, "Ready");
            await WaitUntilAsync(() => graceDelays.Count == 2);
            graceDelays[1].SetResult();
            await WaitUntilAsync(() => !window.ActiveTab.Panes.Contains(slot));

            Assert.Equal(1, shutdowns);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsPendingApprovalRequestCancelsGraceAndClosesAfterInactiveGrace()
    {
        using var workspace = TemporaryDirectory.Create();
        var graceDelays = new List<TaskCompletionSource>();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, token) =>
            {
                var delay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                graceDelays.Add(delay);
                return delay.Task.WaitAsync(token);
            };
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));
            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var running = CreateExactTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var completed = running with { Status = OpenCodeToolStatus.Completed };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
            await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal)));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));
            await WaitUntilAsync(() => slot.IsStarted);
            var childSession = new ZellijTestSession("child-1");
            slot.Control.Session = childSession;
            var shutdowns = 0;
            slot.ShutdownControlAsync = (_, _) =>
            {
                shutdowns++;
                return Task.CompletedTask;
            };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, completed);
            await WaitUntilAsync(() => graceDelays.Count == 1);
            childSession.SetPendingApprovalRequestOnly("approval-1");
            await WaitUntilAsync(() => slot.HasPendingApprovalRequest);
            graceDelays[0].SetResult();
            await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);

            Assert.Contains(slot, window.ActiveTab.Panes);
            Assert.Equal(0, shutdowns);
            Assert.Single(graceDelays);

            // Keep the child busy while resolving approval; do not depend on shell rendering
            // coalescing an intermediate Ready state and its legitimate grace timer away.
            childSession.SetState(OpenCodeSessionState.WaitingForTool, "Tool still running");
            await WaitUntilAsync(() => slot.LastKnownSessionState == OpenCodeSessionState.WaitingForTool);
            childSession.ClearPendingApprovalRequestOnly();
            await WaitUntilAsync(() => !slot.HasPendingApprovalRequest);
            Assert.Single(graceDelays);
            childSession.SetState(OpenCodeSessionState.Ready, "Ready");
            await WaitUntilAsync(() => graceDelays.Count == 2);
            graceDelays[1].SetResult();
            await WaitUntilAsync(() => !window.ActiveTab.Panes.Contains(slot));

            Assert.Equal(1, shutdowns);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsBuiltInMonitorPendingApprovalCancelsGraceAndShowsDirectApprovalActions()
    {
        using var workspace = TemporaryDirectory.Create();
        var graceDelays = new List<TaskCompletionSource>();

        await _session.Dispatch(async () =>
        {
            var childSession = new ZellijTestSession("child-1");
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(
                slot,
                startOverride: (_, control, cancellationToken) =>
                {
                    SetControlStartSessionFactoryForTesting(
                        control,
                        (_, _, _, _) => Task.FromResult<IOpenCodeSession>(childSession));
                    return control.StartAsync(cancellationToken);
                });
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, token) =>
            {
                var delay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                graceDelays.Add(delay);
                return delay.Task.WaitAsync(token);
            };
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            var sourceSession = new ZellijTestSession("parent-1");
            source.Control.Session = sourceSession;
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));
            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var running = CreateExactTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var completed = running with { Status = OpenCodeToolStatus.Completed };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
            await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal)));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));
            await WaitUntilAsync(() => slot.IsStarted);
            var actionableRequests = 0;
            slot.Control.ApprovalRequested += (_, _) => actionableRequests++;
            var shutdowns = 0;
            slot.ShutdownControlAsync = (_, _) =>
            {
                shutdowns++;
                return Task.CompletedTask;
            };

            Assert.Null(slot.Control.Session);
            Assert.Equal(OpenCodeControlInteractionMode.Monitor, slot.Control.InteractionMode);
            Assert.False(slot.Control.AllowUserInput);
            Assert.True(slot.Control.AllowMonitorChildSessionApprovalActions);

            window.ObserveChildTaskLifecyclesForTesting(source.Id, completed);
            await WaitUntilAsync(() => graceDelays.Count == 1);
            childSession.SetPendingApprovalRequestOnly("approval-1");
            await WaitUntilAsync(() => slot.HasPendingApprovalRequest);
            graceDelays[0].SetResult();
            await Task.Delay(50);

            Assert.True(slot.HasPendingApprovalRequest);
            Assert.Equal(0, actionableRequests);
            Assert.True(IsEffectivelyVisible(slot.Control.FindControl<Border>("ApprovalCard")!));
            Assert.True(IsEffectivelyVisible(slot.Control.FindControl<Button>("ApprovalCopyDebugInfoButton")!));
            Assert.False(IsEffectivelyVisible(slot.Control.FindControl<TextBox>("ComposerTextBox")!));
            var copied = string.Empty;
            SetClipboardTextSetterForTesting(slot.Control, (text, _) =>
            {
                copied = text;
                return Task.CompletedTask;
            });
            slot.Control.FindControl<Button>("ApprovalCopyDebugInfoButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => !string.IsNullOrWhiteSpace(copied));
            using (var debugDocument = JsonDocument.Parse(copied))
            {
                var root = debugDocument.RootElement;
                Assert.Equal("opencode-permission-debug.v2", root.GetProperty("kind").GetString());
                Assert.Equal("subagent-slot", root.GetProperty("paneLink").GetProperty("linkMode").GetString());
                Assert.Equal(source.Id, root.GetProperty("paneLink").GetProperty("sourcePaneId").GetString());
                Assert.True(root.GetProperty("taskBinding").GetProperty("available").GetBoolean());
                Assert.Equal("parent-1", root.GetProperty("taskBinding").GetProperty("expectedParentSessionId").GetString());
                Assert.Equal("parent-1", root.GetProperty("parentSource").GetProperty("activeSessionId").GetString());
                Assert.False(root.GetProperty("eventRefreshStatus").GetProperty("available").GetBoolean());
                Assert.DoesNotContain("*", copied, StringComparison.Ordinal);
            }
            var inactiveStableKey = new OpenCodeSessionBoundTaskKey("parent-1", "msg-1", "tool-1").StableId;
            sourceSession.ChildTaskLifecycles = [completed];
            sourceSession.SetMessages(CreateAssistantTaskMessage("msg-1", "tool-1", OpenCodeToolStatus.Completed));
            sourceSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitUntilAsync(() => source.Control.SessionBoundTasks.Count == 1
                && source.Control.SessionBoundTasks[0].Status == OpenCodeToolStatus.Completed);
            copied = string.Empty;
            slot.Control.FindControl<Button>("ApprovalCopyDebugInfoButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => !string.IsNullOrWhiteSpace(copied));
            using (var inactiveDocument = JsonDocument.Parse(copied))
            {
                var root = inactiveDocument.RootElement;
                var taskBinding = root.GetProperty("taskBinding");
                Assert.Equal("safe-binding-missing", root.GetProperty("classification").GetString());
                Assert.False(taskBinding.GetProperty("available").GetBoolean());
                Assert.Equal(0, taskBinding.GetProperty("matchCount").GetInt32());
                Assert.Equal(JsonValueKind.Null, taskBinding.GetProperty("expectedParentSessionId").ValueKind);
                Assert.Equal(JsonValueKind.Null, taskBinding.GetProperty("expectedSourceMessageId").ValueKind);
                Assert.Equal(JsonValueKind.Null, taskBinding.GetProperty("expectedToolCallId").ValueKind);
                Assert.Equal(JsonValueKind.Null, taskBinding.GetProperty("selectedTaskKey").ValueKind);
                Assert.Equal(JsonValueKind.Null, taskBinding.GetProperty("selectedTaskStatus").ValueKind);
                Assert.Equal(JsonValueKind.Null, taskBinding.GetProperty("active").ValueKind);
                Assert.Equal(JsonValueKind.Null, taskBinding.GetProperty("foreground").ValueKind);
                Assert.Equal(JsonValueKind.Null, taskBinding.GetProperty("terminal").ValueKind);
                Assert.Equal(JsonValueKind.Null, taskBinding.GetProperty("background").ValueKind);
                Assert.Contains(taskBinding.GetProperty("rejectionReasons").EnumerateArray(), reason => reason.GetString() == "source-session-bound-task-not-active");
                Assert.DoesNotContain(inactiveStableKey, copied, StringComparison.Ordinal);
                Assert.DoesNotContain("parent-1", copied, StringComparison.Ordinal);
                Assert.DoesNotContain("msg-1", copied, StringComparison.Ordinal);
                Assert.DoesNotContain("tool-1", copied, StringComparison.Ordinal);
            }
            slot.SubagentSourcePaneId = "missing-source-pane";
            copied = string.Empty;
            slot.Control.FindControl<Button>("ApprovalCopyDebugInfoButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => !string.IsNullOrWhiteSpace(copied));
            using (var missingLinkDocument = JsonDocument.Parse(copied))
            {
                var root = missingLinkDocument.RootElement;
                Assert.Equal("no-source-pane-link", root.GetProperty("classification").GetString());
                Assert.False(root.GetProperty("paneLink").GetProperty("available").GetBoolean());
                Assert.Equal("source-pane-not-found", root.GetProperty("paneLink").GetProperty("unavailableReason").GetString());
            }
            slot.SubagentSourcePaneId = source.Id;
            var originalSubagentReference = slot.SubagentSessionReference;
            slot.SubagentSessionReference = slot.SubagentSessionReference! with { SourceToolCallId = "different-tool" };
            copied = string.Empty;
            slot.Control.FindControl<Button>("ApprovalCopyDebugInfoButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => !string.IsNullOrWhiteSpace(copied));
            using (var mismatchDocument = JsonDocument.Parse(copied))
            {
                var root = mismatchDocument.RootElement;
                Assert.Equal("safe-binding-missing", root.GetProperty("classification").GetString());
                Assert.False(root.GetProperty("taskBinding").GetProperty("available").GetBoolean());
                Assert.False(root.GetProperty("parentSource").GetProperty("available").GetBoolean());
                Assert.Equal("safe-task-binding-rejected", root.GetProperty("parentSource").GetProperty("unavailableReason").GetString());
                Assert.Equal(JsonValueKind.Null, root.GetProperty("parentSource").GetProperty("parentPaneId").ValueKind);
                Assert.Equal(JsonValueKind.Null, root.GetProperty("parentSource").GetProperty("activeSessionId").ValueKind);
                Assert.False(root.GetProperty("eventRefreshStatus").GetProperty("available").GetBoolean());
                Assert.Equal(JsonValueKind.Null, root.GetProperty("taskBinding").GetProperty("expectedParentSessionId").ValueKind);
                Assert.Equal(JsonValueKind.Null, root.GetProperty("taskBinding").GetProperty("expectedSourceMessageId").ValueKind);
                Assert.Equal(JsonValueKind.Null, root.GetProperty("taskBinding").GetProperty("expectedToolCallId").ValueKind);
                Assert.Contains(root.GetProperty("taskBinding").GetProperty("rejectionReasons").EnumerateArray(), reason => reason.GetString() == "source-session-bound-task-missing");
            }
            slot.SubagentSessionReference = originalSubagentReference;
            Assert.Contains(slot, window.ActiveTab.Panes);
            Assert.Equal(0, shutdowns);
            Assert.Single(graceDelays);

            slot.Control.FindControl<Button>("ApprovalRejectButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => childSession.LastApprovalDecision is not null);
            Assert.Equal("approval-1", childSession.LastApprovalDecision!.RequestId);
            Assert.Equal(OpenCodeApprovalReply.Reject, childSession.LastApprovalDecision.Reply);

            childSession.SetState(OpenCodeSessionState.WaitingForTool, "Tool still running");
            childSession.SetState(OpenCodeSessionState.Ready, "Ready");
            await WaitUntilAsync(() => graceDelays.Count >= 2);
            graceDelays[^1].SetResult();
            await WaitUntilAsync(() => !window.ActiveTab.Panes.Contains(slot));

            Assert.Equal(1, shutdowns);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceHeaderUnreadDotTracksHiddenBuiltInMonitorChildApprovalThroughResolution()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var childSession = new ZellijTestSession("child-unread");
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(
                slot,
                startOverride: (_, control, cancellationToken) =>
                {
                    SetControlStartSessionFactoryForTesting(
                        control,
                        (_, _, _, _) => Task.FromResult<IOpenCodeSession>(childSession));
                    return control.StartAsync(cancellationToken);
                });
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-unread";
            source.Control.Session = new ZellijTestSession("parent-unread");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));
            var child = new OpenCodeSessionReference(
                "child-unread",
                "parent-unread",
                "Child Unread",
                null,
                "agent-a",
                new OpenCodeModelSelection("provider", "model-a"),
                "msg-unread",
                "tool-unread");
            var running = new OpenCodeChildTaskLifecycle(
                child,
                "parent-unread",
                "msg-unread",
                "tool-unread",
                OpenCodeToolStatus.Running,
                DateTimeOffset.UtcNow);

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
            await WaitUntilAsync(() => window.Tabs[0].Panes.Any(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-unread", StringComparison.Ordinal)));
            var slot = window.Tabs[0].Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-unread", StringComparison.Ordinal));
            await WaitUntilAsync(() => slot.IsStarted);
            Assert.Null(slot.Control.Session);
            Assert.Equal(OpenCodeControlInteractionMode.Monitor, slot.Control.InteractionMode);
            Assert.True(slot.Control.AllowMonitorChildSessionApprovalActions);

            window.SelectTab(1);
            await WaitForRenderHydrationAsync(window);
            Assert.DoesNotContain(slot.Id, GetMountedPaneIds(window));

            childSession.SetPendingApproval("approval-hidden-child");
            await WaitUntilAsync(() => slot.Control.HasUnreadOperatorInput && slot.HasUnreadOperatorInput);
            await WaitForRenderHydrationAsync(window);

            Assert.True(slot.HasPendingApprovalRequest);
            Assert.Single(FindControls<Border>(window, "Unread operator input in Workspace A"));
            Assert.Empty(FindControls<Border>(window, "Unread operator input in Workspace B"));
            Assert.Contains("Contains unread operator input pane", AutomationProperties.GetHelpText(FindButton(window, "Select workspace Workspace A")) ?? string.Empty, StringComparison.Ordinal);
            Assert.DoesNotContain("Contains unread operator input pane", AutomationProperties.GetHelpText(FindButton(window, "Select workspace Workspace B")) ?? string.Empty, StringComparison.Ordinal);

            window.SelectTab(0);
            await WaitForRenderHydrationAsync(window);
            var reject = slot.Control.FindControl<Button>("ApprovalRejectButton");
            Assert.NotNull(reject);
            Assert.True(IsEffectivelyVisible(reject!));
            reject!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => childSession.LastApprovalDecision is not null);
            await WaitUntilAsync(() => !slot.Control.HasUnreadOperatorInput && !slot.HasUnreadOperatorInput);
            await WaitForRenderHydrationAsync(window);

            Assert.Equal("approval-hidden-child", childSession.LastApprovalDecision!.RequestId);
            Assert.Equal(OpenCodeApprovalReply.Reject, childSession.LastApprovalDecision.Reply);
            Assert.Empty(FindControls<Border>(window, "Unread operator input in Workspace A"));
            Assert.DoesNotContain("Contains unread operator input pane", AutomationProperties.GetHelpText(FindButton(window, "Select workspace Workspace A")) ?? string.Empty, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData("routed-approval", true, 1, "routed-selected-visible")]
    [InlineData("direct-approval", true, 1, "routed-selected-but-ui-suppressed")]
    [InlineData("none", false, 1, "request-stale")]
    [InlineData("none", false, 0, "permission-route-missing-target")]
    public void PermissionDebugClassificationDistinguishesVisibleSuppressedAndStaleRoutes(
        string visiblePendingKind,
        bool latestRouteContainsTarget,
        int historicalPresenceCount,
        string expectedClassification)
    {
        var parentSource = new OpenCodePermissionDebugInfoParentSourceSnapshot(
            true,
            ParentPaneId: "parent-pane",
            ActiveSessionId: "parent-session",
            State: "WaitingForApproval",
            RoutedPendingApprovalIds: latestRouteContainsTarget ? ["approval-target"] : [],
            VisiblePendingKind: visiblePendingKind);
        var taskBinding = new OpenCodePermissionDebugInfoTaskBindingSnapshot(
            true,
            ExpectedParentSessionId: "parent-session",
            ExpectedSourceMessageId: "msg-parent",
            ExpectedToolCallId: "call-task",
            ChildSessionId: "child-session",
            MatchCount: 1,
            Active: true,
            Foreground: true,
            Terminal: false,
            Background: false);
        var eventRefreshStatus = new OpenCodePermissionDebugInfoEventRefreshStatusSnapshot(
            true,
            RecentRelevantEventCount: 1,
            ChildOperatorEventObserved: true,
            PermissionRouteObserved: true,
            PermissionRouteContainedTarget: latestRouteContainsTarget,
            PermissionRouteTargetPresenceCount: historicalPresenceCount);
        var request = new OpenCodePermissionDebugInfoRequestContext(
            "approval-target",
            "child-session",
            "edit",
            1,
            "call-child",
            "msg-child",
            [],
            Current: true,
            Stale: false);

        Assert.Equal(expectedClassification, InvokePermissionDebugClassification(parentSource, taskBinding, eventRefreshStatus, request));
    }

    [Theory]
    [InlineData(true, null, null, "routed-selected-but-ui-suppressed")]
    [InlineData(false, "discarded:operator-state-revision", null, "apply-discarded")]
    [InlineData(false, "applied", "duplicate-child-session", "safe-route-rejected:duplicate-child-session")]
    public void PermissionDebugClassificationUsesSelectedTargetApplyStatusAndRuntimeSafeTaskReasons(
        bool routedSelectedContainedTarget,
        string? latestApplyStatus,
        string? safeTaskReason,
        string expectedClassification)
    {
        var parentSource = new OpenCodePermissionDebugInfoParentSourceSnapshot(
            true,
            ParentPaneId: "parent-pane",
            ActiveSessionId: "parent-session",
            State: "WaitingForApproval",
            RoutedPendingApprovalIds: ["different-visible-approval"],
            VisiblePendingKind: "routed-approval");
        var taskBinding = new OpenCodePermissionDebugInfoTaskBindingSnapshot(
            true,
            ExpectedParentSessionId: "parent-session",
            ExpectedSourceMessageId: "msg-parent",
            ExpectedToolCallId: "call-task",
            ChildSessionId: "child-session",
            MatchCount: 1,
            Active: true,
            Foreground: true,
            Terminal: false,
            Background: false);
        var eventRefreshStatus = new OpenCodePermissionDebugInfoEventRefreshStatusSnapshot(
            true,
            RecentRelevantEventCount: 1,
            ChildOperatorEventObserved: true,
            PermissionRouteObserved: true,
            PermissionRouteContainedTarget: true,
            PermissionRouteTargetPresenceCount: 1,
            RoutedSelectedContainedTarget: routedSelectedContainedTarget,
            LatestPermissionRouteApplyStatus: latestApplyStatus,
            TargetSafeTask: new OpenCodePermissionDebugInfoSafeTaskSnapshot(
                "child-session",
                CandidateCount: safeTaskReason is null ? 1 : 2,
                SafeCandidateCount: safeTaskReason is null ? 1 : 2,
                SelectedSafeTaskCount: safeTaskReason is null ? 1 : 0,
                RejectionReasonCounts: safeTaskReason is null ? [] : [new OpenCodePermissionDebugInfoIdCount(safeTaskReason, 1)]));
        var request = new OpenCodePermissionDebugInfoRequestContext(
            "approval-target",
            "child-session",
            "edit",
            1,
            "call-child",
            "msg-child",
            [],
            Current: true,
            Stale: false);

        Assert.Equal(expectedClassification, InvokePermissionDebugClassification(parentSource, taskBinding, eventRefreshStatus, request));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task AllActiveAuthoritativeSnapshotRemovalDetachesIdleSlotWithoutInventingTaskCompletion(bool faultedSource, bool busyChild)
    {
        using var workspace = TemporaryDirectory.Create();
        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            var graceEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseGrace = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, token) =>
            {
                graceEntered.TrySetResult();
                return releaseGrace.Task.WaitAsync(token);
            };
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            var session = new ZellijTestSession("parent-1");
            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child", null, "agent-a", null, "msg-1", "tool-1");
            session.ChildTaskLifecycles = [CreateExactTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow)];
            session.SetMessages(CreateAssistantTaskMessage("msg-1", "tool-1", OpenCodeToolStatus.Running));
            source.Control.Session = session;
            await WaitUntilAsync(() => source.Control.SessionBoundTasks.Count == 1);
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));
            await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => pane.IsSubagentSlot && pane.IsStarted));
            var slot = window.ActiveTab.Panes.Single(pane => pane.IsSubagentSlot);
            var childSession = new ZellijTestSession("child-1");
            slot.Control.Session = childSession;
            var finished = 0;
            var shutdowns = 0;
            source.Control.TaskFinished += (_, _) => finished++;
            slot.ShutdownControlAsync = (_, _) => { shutdowns++; return Task.CompletedTask; };
            if (busyChild) childSession.SetState(OpenCodeSessionState.WaitingForTool, "Genuinely running");
            if (faultedSource) session.RaiseError("Fixture transport failure");
            await WaitUntilAsync(() => !faultedSource || source.LastKnownSessionState == OpenCodeSessionState.Faulted);
            // A current native snapshot drops a settled invocation whose source is archived.
            // This notification is not a fresh TaskFinished event or a partial task-start signal.
            session.ChildTaskLifecycles = [];
            session.SetMessages();
            session.RaiseChanged(OpenCodeSessionChangeKind.Children | OpenCodeSessionChangeKind.Transcript);
            await WaitUntilAsync(() => source.Control.ChildTaskLifecycles.Count == 0 && source.Control.SessionBoundTasks.Count == 0);
            Assert.Equal(0, finished);
            if (faultedSource || busyChild)
            {
                Assert.Contains(slot, window.ActiveTab.Panes);
                Assert.Equal(0, shutdowns);
                if (faultedSource) session.SetState(OpenCodeSessionState.Ready, "Fresh baseline");
                if (busyChild) childSession.SetState(OpenCodeSessionState.Ready, "Idle");
            }
            await graceEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            releaseGrace.TrySetResult();
            await WaitUntilAsync(() => !window.ActiveTab.Panes.Contains(slot));
            Assert.Equal(1, shutdowns);
            Assert.Equal(0, finished);
            Assert.Equal(0, childSession.SubmittedPromptCount);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsEnableAfterRunningReplaysCurrentLifecycleSnapshot()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            var session = new ZellijTestSession("parent-1");
            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var running = CreateExactTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            session.ChildTaskLifecycles = [running];
            session.SetMessages(CreateAssistantTaskMessage("msg-1", "tool-1", OpenCodeToolStatus.Running));
            source.Control.Session = session;
            await WaitUntilAsync(() => source.Control.SessionBoundTasks.Count == 1);

            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));

            await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal)));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));
            Assert.True(slot.IsSubagentSlot);
            Assert.Equal("tool-1", slot.SubagentSessionReference?.SourceToolCallId);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsOpenThreeDistinctActiveForegroundTaskSlots()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));

            var child1 = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var child2 = new OpenCodeSessionReference("child-2", "parent-1", "Child Two", null, "agent-b", new OpenCodeModelSelection("provider", "model-b"), "msg-2", "tool-2");
            var child3 = new OpenCodeSessionReference("child-3", "parent-1", "Child Three", null, "agent-c", new OpenCodeModelSelection("provider", "model-c"), "msg-3", "tool-3");
            window.ObserveChildTaskLifecyclesForTesting(
                source.Id,
                CreateExactTaskLifecycle(child1, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow),
                CreateExactTaskLifecycle(child2, "parent-1", "msg-2", "tool-2", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow),
                CreateExactTaskLifecycle(child3, "parent-1", "msg-3", "tool-3", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow));

            await WaitUntilAsync(() =>
                window.ActiveTab.Panes.Count(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)) == 3
                && window.ActiveTab.Panes
                    .Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal))
                    .All(pane => pane.IsStarted));
            var slots = window.ActiveTab.Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).ToArray();
            Assert.Equal(new[] { "child-3", "child-2", "child-1" }, slots.Select(slot => slot.SubagentSessionReference?.SessionId).ToArray());
            Assert.Equal(new[] { "tool-3", "tool-2", "tool-1" }, slots.Select(slot => slot.SubagentSessionReference?.SourceToolCallId).ToArray());
            Assert.All(slots, slot =>
            {
                Assert.True(slot.IsSubagentSlot);
                Assert.Equal(OpenCodeControlInteractionMode.Monitor, slot.Control.InteractionMode);
                Assert.False(slot.Control.AllowUserInput);
                Assert.False(slot.Control.FeatureToggles.ShowRuntimeActions);
                Assert.False(slot.Control.FeatureToggles.ShowAgentPicker);
            });

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsKeepThreeStartedTasksThroughPartialSnapshotsWhileMonitorStartupIsDelayed()
    {
        using var workspace = TemporaryDirectory.Create();
        var firstThreeStartsEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseStartup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            var starts = new List<string?>();
            var shutdowns = 0;
            window.SubagentSlotCreatedForTesting = slot =>
            {
                StubPaneLifecycle(
                    slot,
                    startOverride: async (_, control, token) =>
                    {
                        starts.Add(control.RuntimeConfiguration?.ExistingSessionId);
                        if (starts.Count >= 3)
                        {
                            firstThreeStartsEntered.TrySetResult();
                        }

                        await releaseStartup.Task.WaitAsync(token);
                    });
                slot.ShutdownControlAsync = (_, _) =>
                {
                    shutdowns++;
                    return Task.CompletedTask;
                };
            };
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, _) => Task.CompletedTask;
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));

            var child1 = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var child2 = new OpenCodeSessionReference("child-2", "parent-1", "Child Two", null, "agent-b", new OpenCodeModelSelection("provider", "model-b"), "msg-2", "tool-2");
            var child3 = new OpenCodeSessionReference("child-3", "parent-1", "Child Three", null, "agent-c", new OpenCodeModelSelection("provider", "model-c"), "msg-3", "tool-3");
            var task1 = CreateSessionBoundTask(child1, "parent-1", "msg-1", "tool-1");
            var task2 = CreateSessionBoundTask(child2, "parent-1", "msg-2", "tool-2");
            var task3 = CreateSessionBoundTask(child3, "parent-1", "msg-3", "tool-3");

            window.ObserveTaskStartedForTesting(source.Id, task1);
            window.ObserveTaskStartedForTesting(source.Id, task2);
            window.ObserveTaskStartedForTesting(source.Id, task3);
            await firstThreeStartsEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(new string?[] { "child-1", "child-2", "child-3" }, starts.ToArray());

            window.ObserveTaskSnapshotForTesting(source.Id, task3);
            window.ObserveTaskSnapshotForTesting(source.Id);
            await Task.Delay(50);

            var slots = window.ActiveTab.Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).ToArray();
            Assert.Equal(3, slots.Length);
            Assert.Equal(new[] { "child-3", "child-2", "child-1" }, slots.Select(slot => slot.SubagentSessionReference?.SessionId).ToArray());
            Assert.All(slots, slot => Assert.True(slot.IsOperationInProgress));
            Assert.Equal(0, shutdowns);

            releaseStartup.SetResult();
            await WaitUntilAsync(() => window.ActiveTab.Panes.Count(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)) == 3
                && window.ActiveTab.Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).All(pane => pane.IsStarted && !pane.IsOperationInProgress));

            slots = window.ActiveTab.Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).ToArray();
            Assert.Equal(new[] { "child-3", "child-2", "child-1" }, slots.Select(slot => slot.SubagentSessionReference?.SessionId).ToArray());
            Assert.Equal(0, shutdowns);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsExportAndRestoreDropTransientSlots()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "all-active-transient-state.json");

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));

            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            window.ObserveChildTaskLifecyclesForTesting(
                source.Id,
                CreateExactTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow));

            await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal)));

            var exported = window.ExportShellStateForTesting();
            var exportedSource = exported.Tabs[0].Panes.Single(pane => string.Equals(pane.Id, source.Id, StringComparison.Ordinal));
            Assert.Equal(ZellijSampleSubagentPanelsMode.AllActive, exportedSource.SubagentPanelsMode);
            Assert.DoesNotContain(exported.Tabs[0].Panes, pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal));
            Assert.Empty(exportedSource.SubagentActivationRegistry);
            await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(exported, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
            window.Close();

            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            var recoveredSource = recovered.Tabs[0].Panes.Single(pane => string.Equals(pane.Id, source.Id, StringComparison.Ordinal));
            Assert.Equal(ZellijSampleSubagentPanelsMode.AllActive, recoveredSource.SubagentPanelsMode);
            Assert.Equal(0, recoveredSource.SubagentPanelsFixedRecentCount);
            Assert.DoesNotContain(recovered.Tabs[0].Panes, pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal));
            Assert.Empty(recoveredSource.SubagentActivationRegistry);

            recovered.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsDoNotOpenFromChildSessionsAndTaskRowsWhenSessionBoundFactsAreAbsent()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            var sourceSession = new ZellijTestSession("parent-1");
            source.Control.Session = sourceSession;
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));

            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            sourceSession.SetMessages(CreateAssistantTaskMessage("msg-1", "tool-1", OpenCodeToolStatus.Running));
            sourceSession.SetCapabilities(OpenCodeSessionCapabilities.Empty with
            {
                SupportsChildSessions = true,
                ChildSessions = [child],
            });
            sourceSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity | OpenCodeSessionChangeKind.Capabilities);

            await WaitUntilAsync(() => source.Control.ChildSessions.Count == 1);
            Assert.Empty(source.Control.ChildTaskLifecycles);
            Assert.Empty(source.Control.SessionBoundTasks);
            await Task.Delay(50);

            Assert.DoesNotContain(window.ActiveTab.Panes, pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsDoNotOpenThreeFromChildSessionsAndTaskRowsWhenSessionBoundFactsAreAbsent()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            var sourceSession = new ZellijTestSession("parent-1");
            source.Control.Session = sourceSession;
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));

            var child1 = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var child2 = new OpenCodeSessionReference("child-2", "parent-1", "Child Two", null, "agent-b", new OpenCodeModelSelection("provider", "model-b"), "msg-2", "tool-2");
            var child3 = new OpenCodeSessionReference("child-3", "parent-1", "Child Three", null, "agent-c", new OpenCodeModelSelection("provider", "model-c"), "msg-3", "tool-3");
            sourceSession.SetMessages(
            [
                CreateAssistantTaskMessage("msg-1", "tool-1", OpenCodeToolStatus.Running),
                CreateAssistantTaskMessage("msg-2", "tool-2", OpenCodeToolStatus.Running),
                CreateAssistantTaskMessage("msg-3", "tool-3", OpenCodeToolStatus.Running),
            ]);
            sourceSession.SetCapabilities(OpenCodeSessionCapabilities.Empty with
            {
                SupportsChildSessions = true,
                ChildSessions = [child1, child2, child3],
            });
            sourceSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity | OpenCodeSessionChangeKind.Capabilities);

            await WaitUntilAsync(() => source.Control.ChildSessions.Count == 3);
            Assert.Empty(source.Control.ChildTaskLifecycles);
            Assert.Empty(source.Control.SessionBoundTasks);
            await Task.Delay(50);

            Assert.DoesNotContain(window.ActiveTab.Panes, pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsOpenWhenChildSessionsArriveBeforeActiveTask()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            var sourceSession = new ZellijTestSession("parent-1");
            source.Control.Session = sourceSession;
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));

            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            sourceSession.SetCapabilities(OpenCodeSessionCapabilities.Empty with
            {
                SupportsChildSessions = true,
                ChildSessions = [child],
            });
            sourceSession.RaiseChanged(OpenCodeSessionChangeKind.Capabilities);
            await WaitUntilAsync(() => source.Control.ChildSessions.Count == 1);
            await Task.Delay(50);
            Assert.DoesNotContain(window.ActiveTab.Panes, pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal));

            var running = CreateExactTaskLifecycle(child with { Title = "Child One Live" }, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            sourceSession.ChildTaskLifecycles = [running];
            sourceSession.SetMessages(CreateAssistantTaskMessage("msg-1", "tool-1", OpenCodeToolStatus.Running));
            sourceSession.SetCapabilities(OpenCodeSessionCapabilities.Empty with
            {
                SupportsChildSessions = true,
                ChildSessions = [child with { Title = "Child One Live" }],
            });
            sourceSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity | OpenCodeSessionChangeKind.Capabilities);

            await WaitUntilAsync(() => source.Control.SessionBoundTasks.Count == 1);
            await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal)));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));
            Assert.True(slot.IsSubagentSlot);
            Assert.Equal(OpenCodeControlInteractionMode.Monitor, slot.Control.InteractionMode);
            Assert.Equal("tool-1", slot.SubagentSessionReference?.SourceToolCallId);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsDoNotOpenFromAmbiguousChildSessionTaskAssociation()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            var sourceSession = new ZellijTestSession("parent-1");
            source.Control.Session = sourceSession;
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));

            sourceSession.SetCapabilities(OpenCodeSessionCapabilities.Empty with
            {
                SupportsChildSessions = true,
                ChildSessions =
                [
                    new OpenCodeSessionReference("child-one", "parent-1", "Child One", null, null, null, "msg-1", "tool-1"),
                    new OpenCodeSessionReference("child-two", "parent-1", "Child Two", null, null, null, "msg-1", "tool-1"),
                ],
            });
            sourceSession.RaiseChanged(OpenCodeSessionChangeKind.Capabilities);
            await WaitUntilAsync(() => source.Control.ChildSessions.Count == 2);

            sourceSession.SetMessages(CreateAssistantTaskMessage("msg-1", "tool-1", OpenCodeToolStatus.Running));
            sourceSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await Task.Delay(50);

            Assert.Empty(source.Control.ChildTaskLifecycles);
            Assert.DoesNotContain(window.ActiveTab.Panes, pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsDoNotOpenFromChildSessionsWithoutActiveTaskAssociation()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            var sourceSession = new ZellijTestSession("parent-1");
            source.Control.Session = sourceSession;
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));

            sourceSession.SetMessages(CreateAssistantTaskMessage("msg-1", "tool-1", OpenCodeToolStatus.Running));
            sourceSession.SetCapabilities(OpenCodeSessionCapabilities.Empty with
            {
                SupportsChildSessions = true,
                ChildSessions =
                [
                    new OpenCodeSessionReference("child-no-tool", "parent-1", "No tool", null, null, null, "msg-1", null),
                    new OpenCodeSessionReference("child-other-parent", "parent-other", "Other parent", null, null, null, "msg-1", "tool-1"),
                ],
            });
            sourceSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity | OpenCodeSessionChangeKind.Capabilities);
            await WaitUntilAsync(() => source.Control.ChildSessions.Count == 2);
            await Task.Delay(50);

            Assert.Empty(source.Control.ChildTaskLifecycles);
            Assert.DoesNotContain(window.ActiveTab.Panes, pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsDoNotOpenFromBackgroundTaskMetadataFallback()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            var sourceSession = new ZellijTestSession("parent-1");
            source.Control.Session = sourceSession;
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));

            var child = new OpenCodeSessionReference("child-background", "parent-1", "Background", null, null, null, "msg-1", "tool-1");
            sourceSession.SetMessages(CreateAssistantTaskMessage("msg-1", "tool-1", OpenCodeToolStatus.Running, "{\"background\":true}"));
            sourceSession.SetCapabilities(OpenCodeSessionCapabilities.Empty with
            {
                SupportsChildSessions = true,
                ChildSessions = [child],
            });
            sourceSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity | OpenCodeSessionChangeKind.Capabilities);
            await WaitUntilAsync(() => source.Control.ChildSessions.Count == 1);
            await Task.Delay(50);

            Assert.Empty(source.Control.ChildTaskLifecycles);
            Assert.DoesNotContain(window.ActiveTab.Panes, pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-background", StringComparison.Ordinal));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsReapplyKeepsRunningPaneIdempotently()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            var sourceSession = new ZellijTestSession("parent-1");
            source.Control.Session = sourceSession;
            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var running = CreateExactTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);

            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));
            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
            await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal)));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));
            var shutdowns = 0;
            slot.ShutdownControlAsync = (_, _) =>
            {
                shutdowns++;
                return Task.CompletedTask;
            };
            sourceSession.ChildTaskLifecycles = [running];
            sourceSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitUntilAsync(() => source.Control.ChildTaskLifecycles.Count == 1);

            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));

            Assert.Contains(slot, window.ActiveTab.Panes);
            Assert.Single(window.ActiveTab.Panes.Where(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal)));
            Assert.Equal(0, shutdowns);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsRepeatedCompletedObservationDoesNotExtendGrace()
    {
        using var workspace = TemporaryDirectory.Create();
        var graceDelays = new List<TaskCompletionSource>();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, token) =>
            {
                var delay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                graceDelays.Add(delay);
                return delay.Task.WaitAsync(token);
            };
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));
            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var running = CreateExactTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var completed = running with { Status = OpenCodeToolStatus.Completed };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
            await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal)));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));

            window.ObserveChildTaskLifecyclesForTesting(source.Id, completed);
            await WaitUntilAsync(() => graceDelays.Count == 1);
            window.ObserveChildTaskLifecyclesForTesting(source.Id, completed);
            await Task.Delay(50);

            Assert.Single(graceDelays);
            graceDelays[0].SetResult();
            await WaitUntilAsync(() => !window.ActiveTab.Panes.Contains(slot));

            for (var replay = 0; replay < 5; replay++)
            {
                window.ObserveChildTaskLifecyclesForTesting(source.Id, completed);
                window.ObserveTaskFinishedForTesting(source.Id, CreateSessionBoundTask(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Completed));
            }
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            Assert.Single(graceDelays);
            Assert.Equal(0, ShellCollectionCount(window, "_terminalAllActiveSubagentKeys"));
            Assert.Equal(0, ShellCollectionCount(window, "_allActiveSubagentGraceTimers"));
            Assert.Equal(0, ShellCollectionCount(window, "_subagentGraceOperations"));

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
            await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => pane.IsSubagentSlot && pane.IsStarted));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsEmptySnapshotDoesNotCloseRunningSlotAndFinishedTaskClosesAfterGrace()
    {
        using var workspace = TemporaryDirectory.Create();
        var graceTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, token) => graceTcs.Task.WaitAsync(token);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));
            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var running = CreateExactTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var completed = running with { Status = OpenCodeToolStatus.Completed };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
            await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal)));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));
            var shutdowns = 0;
            slot.ShutdownControlAsync = (_, _) =>
            {
                shutdowns++;
                return Task.CompletedTask;
            };

            window.ObserveChildTaskLifecyclesForTesting(source.Id);
            await Task.Delay(50);

            Assert.Contains(slot, window.ActiveTab.Panes);
            Assert.Equal(0, shutdowns);

            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));
            await Task.Delay(50);

            Assert.Contains(slot, window.ActiveTab.Panes);
            Assert.Equal(0, shutdowns);

            graceTcs.SetResult();
            await Task.Delay(50);

            Assert.Contains(slot, window.ActiveTab.Panes);
            Assert.Equal(0, shutdowns);

            graceTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            window.ObserveChildTaskLifecyclesForTesting(source.Id, completed);
            await Task.Delay(50);
            Assert.Contains(slot, window.ActiveTab.Panes);
            graceTcs.SetResult();
            await WaitUntilAsync(() => !window.ActiveTab.Panes.Contains(slot));

            Assert.DoesNotContain(window.ActiveTab.Panes, pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));
            Assert.Equal(1, shutdowns);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsUnsupportedSnapshotDoesNotCloseRunningSlotAndFinishedTaskClosesAfterGrace()
    {
        using var workspace = TemporaryDirectory.Create();
        var graceTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, token) => graceTcs.Task.WaitAsync(token);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));
            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var running = CreateExactTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var completed = running with { Status = OpenCodeToolStatus.Completed };
            var unsupported = running with { ChildSession = child with { ParentSessionId = "other-parent" } };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
            await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal)));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));
            var shutdowns = 0;
            slot.ShutdownControlAsync = (_, _) =>
            {
                shutdowns++;
                return Task.CompletedTask;
            };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, unsupported);
            await Task.Delay(50);

            Assert.Contains(slot, window.ActiveTab.Panes);
            Assert.Equal(0, shutdowns);

            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));
            await Task.Delay(50);

            Assert.Contains(slot, window.ActiveTab.Panes);
            Assert.Equal(0, shutdowns);

            graceTcs.SetResult();
            await Task.Delay(50);

            Assert.Contains(slot, window.ActiveTab.Panes);
            Assert.Equal(0, shutdowns);

            graceTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            window.ObserveChildTaskLifecyclesForTesting(source.Id, completed);
            await Task.Delay(50);
            Assert.Contains(slot, window.ActiveTab.Panes);
            graceTcs.SetResult();
            await WaitUntilAsync(() => !window.ActiveTab.Panes.Contains(slot));

            Assert.DoesNotContain(window.ActiveTab.Panes, pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));
            Assert.Equal(1, shutdowns);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsRenewedActiveSnapshotCancelsInFlightStaleClose()
    {
        using var workspace = TemporaryDirectory.Create();
        var graceTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseShutdown = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var shutdowns = new List<string>();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, token) => graceTcs.Task.WaitAsync(token);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));

            var child1 = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var child2 = new OpenCodeSessionReference("child-2", "parent-1", "Child Two", null, "agent-b", new OpenCodeModelSelection("provider", "model-b"), "msg-2", "tool-2");
            var child3 = new OpenCodeSessionReference("child-3", "parent-1", "Child Three", null, "agent-c", new OpenCodeModelSelection("provider", "model-c"), "msg-3", "tool-3");
            var running1 = CreateExactTaskLifecycle(child1, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var running2 = CreateExactTaskLifecycle(child2, "parent-1", "msg-2", "tool-2", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var running3 = CreateExactTaskLifecycle(child3, "parent-1", "msg-3", "tool-3", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var completed1 = running1 with { Status = OpenCodeToolStatus.Completed };
            var completed2 = running2 with { Status = OpenCodeToolStatus.Completed };
            var completed3 = running3 with { Status = OpenCodeToolStatus.Completed };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running1, running2, running3);
            await WaitUntilAsync(() => window.ActiveTab.Panes.Count(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)) == 3
                && window.ActiveTab.Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).All(pane => pane.IsStarted));
            var slots = window.ActiveTab.Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).ToArray();
            foreach (var slot in slots)
            {
                var slotId = slot.Id;
                slot.ShutdownControlAsync = (_, _) =>
                {
                    shutdowns.Add(slotId);
                    return releaseShutdown.Task;
                };
            }

            window.ObserveChildTaskLifecyclesForTesting(source.Id, completed1, completed2, completed3);
            graceTcs.SetResult();
            await WaitUntilAsync(() => shutdowns.Count == 3);

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running1, running2, running3);
            releaseShutdown.SetResult();

            await WaitUntilAsync(() => window.ActiveTab.Panes.Count(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)) == 3
                && window.ActiveTab.Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).All(pane => pane.IsStarted && !pane.IsOperationInProgress));
            slots = window.ActiveTab.Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).ToArray();
            Assert.Equal(new[] { "child-3", "child-2", "child-1" }, slots.Select(slot => slot.SubagentSessionReference?.SessionId).ToArray());
            Assert.Equal(3, slots.Select(slot => slot.Id).Distinct(StringComparer.Ordinal).Count());
            Assert.All(slots, slot =>
            {
                Assert.True(slot.IsSubagentSlot);
                Assert.Equal(OpenCodeControlInteractionMode.Monitor, slot.Control.InteractionMode);
                Assert.False(slot.Control.AllowUserInput);
            });

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsSupersededCloseIntentWaitsForNewGraceAfterRenewedActiveFactGoesMissingAgain()
    {
        using var workspace = TemporaryDirectory.Create();
        var graceDelays = new List<TaskCompletionSource>();
        var releaseShutdown = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var shutdowns = 0;

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, token) =>
            {
                var delay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                graceDelays.Add(delay);
                return delay.Task.WaitAsync(token);
            };
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));

            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var running = CreateExactTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var completed = running with { Status = OpenCodeToolStatus.Completed };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
            await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal)));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));
            slot.ShutdownControlAsync = (_, _) =>
            {
                shutdowns++;
                return releaseShutdown.Task;
            };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, completed);
            await WaitUntilAsync(() => graceDelays.Count == 1);
            graceDelays[0].SetResult();
            await WaitUntilAsync(() => shutdowns == 1 && slot.IsOperationInProgress);

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
            window.ObserveChildTaskLifecyclesForTesting(source.Id, completed);
            await WaitUntilAsync(() => graceDelays.Count == 2);

            releaseShutdown.SetResult();
            await WaitUntilAsync(() => window.ActiveTab.Panes.Contains(slot) && !slot.IsOperationInProgress);
            Assert.Contains(slot, window.ActiveTab.Panes);
            Assert.False(slot.IsStarted);
            Assert.Equal(1, shutdowns);

            graceDelays[1].SetResult();
            await WaitUntilAsync(() => !window.ActiveTab.Panes.Contains(slot));
            Assert.Equal(1, shutdowns);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsNewerMissingIntentSurvivesOlderCloseInProgress()
    {
        using var workspace = TemporaryDirectory.Create();
        var graceDelays = new List<TaskCompletionSource>();
        var releaseShutdown = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var shutdowns = 0;

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, token) =>
            {
                var delay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                graceDelays.Add(delay);
                return delay.Task.WaitAsync(token);
            };
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));

            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var running = CreateExactTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var completed = running with { Status = OpenCodeToolStatus.Completed };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
            await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal)));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));
            slot.ShutdownControlAsync = (_, _) =>
            {
                shutdowns++;
                return releaseShutdown.Task;
            };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, completed);
            await WaitUntilAsync(() => graceDelays.Count == 1);
            graceDelays[0].SetResult();
            await WaitUntilAsync(() => shutdowns == 1 && slot.IsOperationInProgress);

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
            window.ObserveChildTaskLifecyclesForTesting(source.Id, completed);
            await WaitUntilAsync(() => graceDelays.Count == 2);
            graceDelays[1].SetResult();
            await Task.Delay(50);
            Assert.Contains(slot, window.ActiveTab.Panes);
            Assert.True(slot.IsOperationInProgress);
            Assert.Equal(1, shutdowns);

            releaseShutdown.SetResult();
            await WaitUntilAsync(() => !window.ActiveTab.Panes.Contains(slot));
            Assert.Equal(1, shutdowns);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsExpiredGraceDuringStartupClosesAfterStartupSettles()
    {
        using var workspace = TemporaryDirectory.Create();
        var graceTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var startupEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseStartup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var starts = 0;
        var shutdowns = 0;

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot =>
            {
                StubPaneLifecycle(slot);
                slot.StartControlAsync = (_, _) =>
                {
                    starts++;
                    startupEntered.TrySetResult();
                    return releaseStartup.Task;
                };
                slot.ShutdownControlAsync = (_, _) =>
                {
                    shutdowns++;
                    return Task.CompletedTask;
                };
            };
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, token) => graceTcs.Task.WaitAsync(token);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));

            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var running = CreateExactTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var completed = running with { Status = OpenCodeToolStatus.Completed };
            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
            await startupEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));
            await WaitUntilAsync(() => slot.IsOperationInProgress && slot.OperationKind == ZellijSamplePaneOperationKind.Starting);

            window.ObserveChildTaskLifecyclesForTesting(source.Id, completed);
            graceTcs.SetResult();
            await Task.Delay(50);

            Assert.Contains(slot, window.ActiveTab.Panes);
            Assert.True(slot.IsOperationInProgress);
            Assert.Equal(ZellijSamplePaneOperationKind.Starting, slot.OperationKind);
            Assert.Equal(1, starts);
            Assert.Equal(0, shutdowns);

            releaseStartup.SetResult();

            await WaitUntilAsync(() => !window.ActiveTab.Panes.Contains(slot));
            Assert.Equal(1, starts);
            Assert.Equal(1, shutdowns);
            Assert.DoesNotContain(window.ActiveTab.Panes, pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsDisableDuringStartupKeepsAutomaticStaleCloseAndClosesAfterStartupSettles()
    {
        using var workspace = TemporaryDirectory.Create();
        var graceTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var startupEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseStartup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var starts = 0;
        var shutdowns = 0;

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot =>
            {
                StubPaneLifecycle(slot);
                slot.StartControlAsync = (_, _) =>
                {
                    starts++;
                    startupEntered.TrySetResult();
                    return releaseStartup.Task;
                };
                slot.ShutdownControlAsync = (_, _) =>
                {
                    shutdowns++;
                    return Task.CompletedTask;
                };
            };
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, token) => graceTcs.Task.WaitAsync(token);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));

            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var running = CreateExactTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var completed = running with { Status = OpenCodeToolStatus.Completed };
            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
            await startupEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));
            await WaitUntilAsync(() => slot.IsOperationInProgress && slot.OperationKind == ZellijSamplePaneOperationKind.Starting);

            window.ObserveChildTaskLifecyclesForTesting(source.Id, completed);
            graceTcs.SetResult();
            await Task.Delay(50);
            Assert.Contains(slot, window.ActiveTab.Panes);
            Assert.Equal(ZellijSamplePaneOperationKind.Starting, slot.OperationKind);

            var disableTask = window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 0);
            await Task.Delay(50);
            Assert.False(disableTask.IsCompleted);
            Assert.Contains(slot, window.ActiveTab.Panes);
            Assert.Equal(1, starts);
            Assert.Equal(0, shutdowns);

            releaseStartup.SetResult();

            Assert.True(await disableTask);
            await WaitUntilAsync(() => !window.ActiveTab.Panes.Contains(slot));
            Assert.Equal(ZellijSampleSubagentPanelsMode.Off, source.SubagentPanelsMode);
            Assert.Equal(0, source.SubagentPanelsFixedRecentCount);
            Assert.Equal(1, starts);
            Assert.Equal(1, shutdowns);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsReapplyDuringStartupKeepsAutomaticStaleCloseAndClosesAfterStartupSettles()
    {
        using var workspace = TemporaryDirectory.Create();
        var graceTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var startupEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseStartup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var starts = 0;
        var shutdowns = 0;

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot =>
            {
                StubPaneLifecycle(slot);
                slot.StartControlAsync = (_, _) =>
                {
                    starts++;
                    startupEntered.TrySetResult();
                    return releaseStartup.Task;
                };
                slot.ShutdownControlAsync = (_, _) =>
                {
                    shutdowns++;
                    return Task.CompletedTask;
                };
            };
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, token) => graceTcs.Task.WaitAsync(token);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));

            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var running = CreateExactTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var completed = running with { Status = OpenCodeToolStatus.Completed };
            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
            await startupEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));
            await WaitUntilAsync(() => slot.IsOperationInProgress && slot.OperationKind == ZellijSamplePaneOperationKind.Starting);

            window.ObserveChildTaskLifecyclesForTesting(source.Id, completed);
            graceTcs.SetResult();
            await Task.Delay(50);
            Assert.Contains(slot, window.ActiveTab.Panes);
            Assert.Equal(ZellijSamplePaneOperationKind.Starting, slot.OperationKind);

            var reapplyTask = window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id);
            await Task.Delay(50);
            Assert.False(reapplyTask.IsCompleted);
            Assert.Contains(slot, window.ActiveTab.Panes);
            Assert.Equal(1, starts);
            Assert.Equal(0, shutdowns);

            releaseStartup.SetResult();

            Assert.True(await reapplyTask);
            await WaitUntilAsync(() => !window.ActiveTab.Panes.Contains(slot));
            Assert.Equal(ZellijSampleSubagentPanelsMode.AllActive, source.SubagentPanelsMode);
            Assert.Equal(0, source.SubagentPanelsFixedRecentCount);
            Assert.Equal(1, starts);
            Assert.Equal(1, shutdowns);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsDisableCompletesInFlightAutomaticStaleClose()
    {
        using var workspace = TemporaryDirectory.Create();
        var graceDelays = new List<TaskCompletionSource>();
        var releaseShutdown = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var shutdowns = 0;

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, token) =>
            {
                var delay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                graceDelays.Add(delay);
                return delay.Task.WaitAsync(token);
            };
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));

            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var running = CreateExactTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var completed = running with { Status = OpenCodeToolStatus.Completed };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
            await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal)));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));
            slot.ShutdownControlAsync = (_, _) =>
            {
                shutdowns++;
                return releaseShutdown.Task;
            };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, completed);
            await WaitUntilAsync(() => graceDelays.Count == 1);
            graceDelays[0].SetResult();
            await WaitUntilAsync(() => shutdowns == 1 && slot.IsOperationInProgress);

            var disableTask = window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 0);
            await Task.Delay(50);
            Assert.False(disableTask.IsCompleted);
            Assert.Contains(slot, window.ActiveTab.Panes);

            releaseShutdown.SetResult();

            Assert.True(await disableTask);
            await WaitUntilAsync(() => !window.ActiveTab.Panes.Contains(slot));
            Assert.DoesNotContain(window.ActiveTab.Panes, pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));
            Assert.Equal(ZellijSampleSubagentPanelsMode.Off, source.SubagentPanelsMode);
            Assert.Equal(1, shutdowns);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsSwitchToFixedRecentRestartsRetainedInFlightStaleCloseSlot()
    {
        using var workspace = TemporaryDirectory.Create();
        var graceDelays = new List<TaskCompletionSource>();
        var releaseShutdown = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var restarts = 0;

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, token) =>
            {
                var delay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                graceDelays.Add(delay);
                return delay.Task.WaitAsync(token);
            };
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));

            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var running = CreateExactTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var completed = running with { Status = OpenCodeToolStatus.Completed };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
            await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal)));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));
            await WaitUntilAsync(() => slot.IsStarted);
            var retainedSlotId = slot.Id;
            slot.StartControlAsync = (_, _) =>
            {
                restarts++;
                return Task.CompletedTask;
            };
            slot.ShutdownControlAsync = (_, _) => releaseShutdown.Task;

            window.ObserveChildTaskLifecyclesForTesting(source.Id, completed);
            await WaitUntilAsync(() => graceDelays.Count == 1);
            graceDelays[0].SetResult();
            await WaitUntilAsync(() => slot.IsOperationInProgress);

            Assert.True(await window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 1));
            Assert.Equal(ZellijSampleSubagentPanelsMode.FixedRecent, source.SubagentPanelsMode);
            Assert.Equal(1, source.SubagentPanelsFixedRecentCount);
            Assert.Contains(slot, window.ActiveTab.Panes);

            releaseShutdown.SetResult();

            await WaitUntilAsync(() => window.ActiveTab.Panes.Contains(slot) && slot.IsStarted && !slot.IsOperationInProgress && restarts == 1);
            var slots = window.ActiveTab.Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).ToArray();
            Assert.Single(slots);
            Assert.Same(slot, slots[0]);
            Assert.Equal(retainedSlotId, slots[0].Id);
            Assert.Equal(0, slots[0].SubagentSlotIndex);
            Assert.Equal("child-1", slots[0].SubagentSessionReference?.SessionId);
            Assert.Equal("child-1", slots[0].Control.RuntimeConfiguration!.ExistingSessionId);
            Assert.Equal(OpenCodeControlInteractionMode.Monitor, slots[0].Control.InteractionMode);
            Assert.False(slots[0].Control.AllowUserInput);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsDisableAfterRetainedFixedRecentHandoffCompletesPendingStaleClose()
    {
        using var workspace = TemporaryDirectory.Create();
        var graceDelays = new List<TaskCompletionSource>();
        var releaseShutdown = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var shutdowns = 0;
        var restarts = 0;

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, token) =>
            {
                var delay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                graceDelays.Add(delay);
                return delay.Task.WaitAsync(token);
            };
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));

            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var running = CreateExactTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var completed = running with { Status = OpenCodeToolStatus.Completed };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
            await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal)));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));
            await WaitUntilAsync(() => slot.IsStarted);
            slot.StartControlAsync = (_, _) =>
            {
                restarts++;
                return Task.CompletedTask;
            };
            slot.ShutdownControlAsync = (_, _) =>
            {
                shutdowns++;
                return releaseShutdown.Task;
            };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, completed);
            await WaitUntilAsync(() => graceDelays.Count == 1);
            graceDelays[0].SetResult();
            await WaitUntilAsync(() => shutdowns == 1 && slot.IsOperationInProgress);

            Assert.True(await window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 1));
            Assert.Equal(ZellijSampleSubagentPanelsMode.FixedRecent, source.SubagentPanelsMode);
            Assert.Equal(1, source.SubagentPanelsFixedRecentCount);
            Assert.Contains(slot, window.ActiveTab.Panes);

            var disableTask = window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 0);
            await Task.Delay(50);
            Assert.False(disableTask.IsCompleted);
            Assert.Contains(slot, window.ActiveTab.Panes);

            releaseShutdown.SetResult();

            Assert.True(await disableTask);
            await WaitUntilAsync(() => !window.ActiveTab.Panes.Contains(slot));
            Assert.Equal(ZellijSampleSubagentPanelsMode.Off, source.SubagentPanelsMode);
            Assert.Equal(0, source.SubagentPanelsFixedRecentCount);
            Assert.Equal(1, shutdowns);
            Assert.Equal(0, restarts);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsDisableAfterRetainedFixedRecentHandoffWithReassignedSlotCompletesPendingStaleClose()
    {
        using var workspace = TemporaryDirectory.Create();
        var graceDelays = new List<TaskCompletionSource>();
        var releaseShutdown = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var retainedShutdowns = 0;
        var retainedRestarts = 0;

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, token) =>
            {
                var delay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                graceDelays.Add(delay);
                return delay.Task.WaitAsync(token);
            };
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));

            var olderChild = new OpenCodeSessionReference("child-older", "parent-1", "Older Child", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var newerChild = new OpenCodeSessionReference("child-newer", "parent-1", "Newer Child", null, "agent-b", new OpenCodeModelSelection("provider", "model-b"), "msg-2", "tool-2");
            var olderRunning = CreateExactTaskLifecycle(olderChild, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var newerRunning = CreateExactTaskLifecycle(newerChild, "parent-1", "msg-2", "tool-2", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var olderCompleted = olderRunning with { Status = OpenCodeToolStatus.Completed };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, olderRunning, newerRunning);
            await WaitUntilAsync(() => window.ActiveTab.Panes.Count(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)) == 2
                && window.ActiveTab.Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).All(pane => pane.IsStarted));
            var retainedSlot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-older", StringComparison.Ordinal));
            var displacedNewerSlot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-newer", StringComparison.Ordinal));
            Assert.Equal(0, retainedSlot.SubagentSlotIndex);
            Assert.Equal(1, displacedNewerSlot.SubagentSlotIndex);
            retainedSlot.StartControlAsync = (_, _) =>
            {
                retainedRestarts++;
                return Task.CompletedTask;
            };
            retainedSlot.ShutdownControlAsync = (_, _) =>
            {
                retainedShutdowns++;
                return releaseShutdown.Task;
            };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, olderCompleted, newerRunning);
            await WaitUntilAsync(() => graceDelays.Count == 1);
            graceDelays[0].SetResult();
            await WaitUntilAsync(() => retainedShutdowns == 1 && retainedSlot.IsOperationInProgress);

            Assert.True(await window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 1));
            Assert.Equal(ZellijSampleSubagentPanelsMode.FixedRecent, source.SubagentPanelsMode);
            Assert.Equal(1, source.SubagentPanelsFixedRecentCount);
            Assert.Contains(retainedSlot, window.ActiveTab.Panes);
            Assert.DoesNotContain(displacedNewerSlot, window.ActiveTab.Panes);
            Assert.Equal("child-newer", retainedSlot.SubagentSessionReference?.SessionId);

            var disableTask = window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 0);
            await Task.Delay(50);
            Assert.False(disableTask.IsCompleted);
            Assert.Contains(retainedSlot, window.ActiveTab.Panes);

            releaseShutdown.SetResult();

            Assert.True(await disableTask);
            await WaitUntilAsync(() => !window.ActiveTab.Panes.Contains(retainedSlot));
            Assert.Equal(ZellijSampleSubagentPanelsMode.Off, source.SubagentPanelsMode);
            Assert.Equal(0, source.SubagentPanelsFixedRecentCount);
            Assert.Equal(1, retainedShutdowns);
            Assert.Equal(0, retainedRestarts);
            Assert.DoesNotContain(window.ActiveTab.Panes, pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsActiveObservationDuringSlowDisableDoesNotReopenSlots()
    {
        using var workspace = TemporaryDirectory.Create();
        var releaseShutdown = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var shutdowns = 0;

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));

            var child1 = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var child2 = new OpenCodeSessionReference("child-2", "parent-1", "Child Two", null, "agent-b", new OpenCodeModelSelection("provider", "model-b"), "msg-2", "tool-2");
            var running1 = CreateExactTaskLifecycle(child1, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var running2 = CreateExactTaskLifecycle(child2, "parent-1", "msg-2", "tool-2", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running1);
            await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal)));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));
            await WaitUntilAsync(() => slot.IsStarted);
            slot.ShutdownControlAsync = (_, _) =>
            {
                shutdowns++;
                return releaseShutdown.Task;
            };

            var disableTask = window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 0);
            await WaitUntilAsync(() => shutdowns == 1 && slot.IsOperationInProgress);

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running2);
            await Task.Delay(50);
            Assert.DoesNotContain(window.ActiveTab.Panes, pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-2", StringComparison.Ordinal));

            releaseShutdown.SetResult();

            Assert.True(await disableTask);
            await WaitUntilAsync(() => !window.ActiveTab.Panes.Any(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)));
            Assert.Equal(ZellijSampleSubagentPanelsMode.Off, source.SubagentPanelsMode);
            Assert.Equal(0, source.SubagentPanelsFixedRecentCount);
            Assert.Equal(1, shutdowns);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsActiveObservationDuringSlowFixedRecentTransitionDoesNotDuplicateSlots()
    {
        using var workspace = TemporaryDirectory.Create();
        var releaseShutdown = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var child2Shutdowns = 0;

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));

            var child1 = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var child2 = new OpenCodeSessionReference("child-2", "parent-1", "Child Two", null, "agent-b", new OpenCodeModelSelection("provider", "model-b"), "msg-2", "tool-2");
            var child3 = new OpenCodeSessionReference("child-3", "parent-1", "Child Three", null, "agent-c", new OpenCodeModelSelection("provider", "model-c"), "msg-3", "tool-3");
            var running1 = CreateExactTaskLifecycle(child1, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var running2 = CreateExactTaskLifecycle(child2, "parent-1", "msg-2", "tool-2", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var running3 = CreateExactTaskLifecycle(child3, "parent-1", "msg-3", "tool-3", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running1, running2);
            await WaitUntilAsync(() => window.ActiveTab.Panes.Count(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)) == 2
                && window.ActiveTab.Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).All(pane => pane.IsStarted));
            var staleSlot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-2", StringComparison.Ordinal));
            staleSlot.ShutdownControlAsync = (_, _) =>
            {
                child2Shutdowns++;
                return releaseShutdown.Task;
            };

            var fixedRecentTask = window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 1);
            await WaitUntilAsync(() => child2Shutdowns == 1 && staleSlot.IsOperationInProgress);

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running1, running2, running3);
            await Task.Delay(50);
            Assert.DoesNotContain(window.ActiveTab.Panes, pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-3", StringComparison.Ordinal));

            releaseShutdown.SetResult();

            Assert.True(await fixedRecentTask);
            await WaitUntilAsync(() => window.ActiveTab.Panes.Count(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)) == 1
                && window.ActiveTab.Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).All(pane => pane.IsStarted && !pane.IsOperationInProgress));
            var slots = window.ActiveTab.Panes.Where(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal)).ToArray();
            Assert.Single(slots);
            Assert.Equal(ZellijSampleSubagentPanelsMode.FixedRecent, source.SubagentPanelsMode);
            Assert.Equal(1, source.SubagentPanelsFixedRecentCount);
            Assert.Equal("child-2", slots[0].SubagentSessionReference?.SessionId);
            Assert.Equal(0, slots[0].SubagentSlotIndex);
            Assert.Equal(1, child2Shutdowns);

            await CloseShownWindowAndDrainAsync(window);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsRenewedActiveRestartsExistingNotStartedSlotAfterStaleClose()
    {
        using var workspace = TemporaryDirectory.Create();
        var graceDelays = new List<TaskCompletionSource>();
        var releaseShutdown = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var starts = 0;

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, token) =>
            {
                var delay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                graceDelays.Add(delay);
                return delay.Task.WaitAsync(token);
            };
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));

            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var running = CreateExactTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var completed = running with { Status = OpenCodeToolStatus.Completed };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
            await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal)));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));
            await WaitUntilAsync(() => slot.IsStarted);
            slot.StartControlAsync = (control, token) =>
            {
                starts++;
                return Task.CompletedTask;
            };
            slot.ShutdownControlAsync = (_, _) => releaseShutdown.Task;

            window.ObserveChildTaskLifecyclesForTesting(source.Id, completed);
            await WaitUntilAsync(() => graceDelays.Count == 1);
            graceDelays[0].SetResult();
            await WaitUntilAsync(() => slot.IsOperationInProgress);

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
            window.ObserveChildTaskLifecyclesForTesting(source.Id, completed);
            await WaitUntilAsync(() => graceDelays.Count == 2);
            releaseShutdown.SetResult();
            await WaitUntilAsync(() => window.ActiveTab.Panes.Contains(slot) && !slot.IsOperationInProgress && !slot.IsStarted);

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);

            await WaitUntilAsync(() => window.ActiveTab.Panes.Contains(slot) && slot.IsStarted && starts == 1);
            Assert.Equal("child-1", slot.SubagentSessionReference?.SessionId);
            Assert.Equal("tool-1", slot.SubagentSessionReference?.SourceToolCallId);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsErrorLifecycleStartsGraceAndRemovesAfterGrace()
    {
        using var workspace = TemporaryDirectory.Create();
        var graceTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, token) => graceTcs.Task.WaitAsync(token);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));
            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var running = CreateExactTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var errored = running with { Status = OpenCodeToolStatus.Error };

            window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
            await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal)));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, "child-1", StringComparison.Ordinal));

            window.ObserveChildTaskLifecyclesForTesting(source.Id, errored);
            await Task.Delay(50);
            Assert.Contains(slot, window.ActiveTab.Panes);

            graceTcs.SetResult();
            await WaitUntilAsync(() => !window.ActiveTab.Panes.Contains(slot));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllActiveSubagentPanelsIgnoreAmbiguousLifecycleFacts()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));
            var missingChildParent = new OpenCodeSessionReference("child-missing-parent", null, "Missing parent", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", "tool-1");
            var mismatchedChildParent = new OpenCodeSessionReference("child-other-parent", "parent-other", "Other parent", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-2", "tool-2");

            window.ObserveChildTaskLifecyclesForTesting(
                source.Id,
                CreateExactTaskLifecycle(missingChildParent, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow),
                CreateExactTaskLifecycle(mismatchedChildParent, "parent-1", "msg-2", "tool-2", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow));
            await Task.Delay(50);

            Assert.DoesNotContain(window.ActiveTab.Panes, pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FixedRecentSubagentPanelsRestartStartedSlotWhenRecentAssignmentChanges()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];

            Assert.True(await window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 1));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal));
            var slotControl = slot.Control;
            var resetCount = 0;
            var startedExistingSessionIds = new List<string?>();
            slot.ResetControlAsync = (_, _) =>
            {
                resetCount++;
                return Task.CompletedTask;
            };
            slot.StartControlAsync = (control, _) =>
            {
                startedExistingSessionIds.Add(control.RuntimeConfiguration?.ExistingSessionId);
                return Task.CompletedTask;
            };

            var child1 = new OpenCodeSessionReference("child-1", null, "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", null);
            var child2 = new OpenCodeSessionReference("child-2", null, "Child Two", null, "agent-b", new OpenCodeModelSelection("provider", "model-b"), "msg-2", null);

            window.ObserveChildSessionsForTesting(source.Id, child1);
            await WaitUntilAsync(() => slot.IsStarted && startedExistingSessionIds.Count == 1);

            Assert.Same(slotControl, slot.Control);
            Assert.Equal("child-1", slot.Control.RuntimeConfiguration!.ExistingSessionId);

            window.ObserveChildSessionsForTesting(source.Id, child2);
            await WaitUntilAsync(() => slot.IsStarted && startedExistingSessionIds.Count == 2 && string.Equals(slot.Control.RuntimeConfiguration?.ExistingSessionId, "child-2", StringComparison.Ordinal));

            Assert.Same(slotControl, slot.Control);
            Assert.Equal(new[] { "child-1", "child-2" }, startedExistingSessionIds.ToArray());
            Assert.Equal(2, resetCount);
            Assert.Equal("child-2", slot.SubagentSessionReference!.SessionId);
            Assert.Equal("child-2", slot.RestoredSessionId);
            Assert.Equal("child-2", slot.Control.RuntimeConfiguration!.ExistingSessionId);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SubagentSlotMetadataUpdatesWhenKnownChildSessionReferenceChanges()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];

            Assert.True(await window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 1));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal));
            StubPaneLifecycle(slot);
            window.ObserveChildSessionsForTesting(source.Id, new OpenCodeSessionReference("child-1", null, "Old title", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", null));

            window.ObserveChildSessionsForTesting(source.Id, new OpenCodeSessionReference("child-1", null, "New title", null, "agent-b", new OpenCodeModelSelection("provider", "model-b"), "msg-1", null));

            Assert.Equal("child-1", slot.SubagentSessionReference!.SessionId);
            Assert.Equal("New title", slot.SubagentSessionReference.Title);
            Assert.Equal("agent-b", slot.SessionRunTarget!.Agent);
            Assert.Equal("model-b", slot.SessionRunTarget.ModelId);
            Assert.Null(slot.Control.HeaderTitle);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task IncompatibleRestoredSubagentSlotClearsAssignmentMetadataAndRemainsPlaceholder()
    {
        using var workspace = TemporaryDirectory.Create();
        var preferredModel = new OpenCodeModelSelection("provider", "model");
        var staleChild = new OpenCodeSessionReference("child-stale", "parent-stale", "Stale child", null, "agent-a", preferredModel, "msg-1", null);
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-a",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 2,
            [
                new ZellijSampleShellTabState(
                    "tab-a",
                    "Recovered Local",
                    workspace.Path,
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [
                        new ZellijSampleShellPaneState("a-1", "Operator", null, null)
                        {
                            PreferredModel = preferredModel,
                            SubagentPanelsFixedRecentCount = 1,
                            SubagentPanelsMode = ZellijSampleSubagentPanelsMode.FixedRecent,
                        },
                        new ZellijSampleShellPaneState("a-1-subagent-slot-1", "Subagent 1", null, "child-stale")
                        {
                            PreferredModel = preferredModel,
                            SessionRunTarget = new ZellijSampleRunTargetState("provider", "model", null, "agent-a"),
                            SessionBinding = new ZellijSampleSessionBindingState(ZellijSampleWorkspaceTargetKind.WslDistro, "Ubuntu", "/home/operator/other-repo"),
                            SubagentSourcePaneId = "a-1",
                            SubagentSlotIndex = 0,
                            SubagentSessionReference = staleChild,
                            SubagentActivationOrdinal = 7,
                        },
                    ])
                {
                    WorkspaceDefaultModel = preferredModel,
                },
            ]);

        await _session.Dispatch(() =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            var createTabs = typeof(MainWindow)
                .GetMethods(BindingFlags.Instance | BindingFlags.NonPublic)
                .Single(method =>
                {
                    if (!string.Equals(method.Name, "CreateTabs", StringComparison.Ordinal))
                    {
                        return false;
                    }

                    var parameters = method.GetParameters();
                    return parameters.Length == 2 && parameters[0].ParameterType == typeof(ZellijSampleShellState);
                });
            var recoveredTabs = Assert.IsType<List<ZellijSampleTab>>(createTabs.Invoke(window, [state, workspace.Path]));
            var slot = recoveredTabs[0].Panes.Single(pane => string.Equals(pane.Id, "a-1-subagent-slot-1", StringComparison.Ordinal));

            Assert.True(slot.IsSubagentSlot);
            Assert.Equal("a-1", slot.SubagentSourcePaneId);
            Assert.Equal(0, slot.SubagentSlotIndex);
            Assert.Null(slot.SubagentSessionReference);
            Assert.Null(slot.SubagentActivationOrdinal);
            Assert.Null(slot.RestoredSessionId);
            Assert.Null(slot.SessionRunTarget);
            Assert.Null(slot.RestoredSessionBinding);
            Assert.Equal(OpenCodeControlInteractionMode.Monitor, slot.Control.InteractionMode);
            Assert.False(slot.Control.AllowUserInput);
            window.Close();
            return Task.FromResult(true);
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DisableSourceCloseAndSourceResetCloseOwnedSubagentSlotsThroughNormalPaneShutdown()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var disabledWindow = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(disabledWindow);
            disabledWindow.Show();
            await WaitForRenderHydrationAsync(disabledWindow);
            var disableSource = disabledWindow.ActiveTab.Panes[0];
            Assert.True(await disabledWindow.ConfigureFixedRecentSubagentPanelsForTestingAsync(disableSource.Id, 1));
            var disableSlot = disabledWindow.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSourcePaneId, disableSource.Id, StringComparison.Ordinal));
            var disableShutdowns = 0;
            StubPaneLifecycle(disableSlot);
            disableSlot.IsStarted = true;
            disableSlot.ShutdownControlAsync = (_, _) =>
            {
                disableShutdowns++;
                return Task.CompletedTask;
            };

            Assert.True(await disabledWindow.ConfigureFixedRecentSubagentPanelsForTestingAsync(disableSource.Id, 0));

            Assert.Equal(1, disableShutdowns);
            Assert.DoesNotContain(disableSlot, disabledWindow.ActiveTab.Panes);
            disabledWindow.Close();

            var closeWindow = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(closeWindow);
            closeWindow.Show();
            await WaitForDefaultStartupAsync(closeWindow);
            await WaitForRenderHydrationAsync(closeWindow);
            var closeSource = closeWindow.ActiveTab.Panes[0];
            Assert.True(await closeWindow.ConfigureFixedRecentSubagentPanelsForTestingAsync(closeSource.Id, 1));
            var closeSlot = closeWindow.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSourcePaneId, closeSource.Id, StringComparison.Ordinal));
            var closeSlotShutdowns = 0;
            StubPaneLifecycle(closeSlot);
            closeSlot.IsStarted = true;
            closeSlot.ShutdownControlAsync = (_, _) =>
            {
                closeSlotShutdowns++;
                return Task.CompletedTask;
            };

            await closeWindow.ClosePaneAsync(closeSource.Id);

            Assert.Equal(1, closeSlotShutdowns);
            Assert.DoesNotContain(closeSource, closeWindow.ActiveTab.Panes);
            Assert.DoesNotContain(closeSlot, closeWindow.ActiveTab.Panes);
            closeWindow.Close();

            var resetWindow = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(resetWindow);
            resetWindow.Show();
            await WaitForDefaultStartupAsync(resetWindow);
            await WaitForRenderHydrationAsync(resetWindow);
            var resetSource = resetWindow.ActiveTab.Panes[0];
            Assert.True(await resetWindow.ConfigureFixedRecentSubagentPanelsForTestingAsync(resetSource.Id, 1));
            var resetSlot = resetWindow.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSourcePaneId, resetSource.Id, StringComparison.Ordinal));
            var resetSlotShutdowns = 0;
            StubPaneLifecycle(resetSlot);
            resetSlot.IsStarted = true;
            resetSlot.ShutdownControlAsync = (_, _) =>
            {
                resetSlotShutdowns++;
                return Task.CompletedTask;
            };

            await resetWindow.ResetPaneAsync(resetSource.Id);

            Assert.Equal(1, resetSlotShutdowns);
            Assert.Contains(resetSource, resetWindow.ActiveTab.Panes);
            Assert.DoesNotContain(resetSlot, resetWindow.ActiveTab.Panes);
            Assert.Equal(0, resetSource.SubagentPanelsFixedRecentCount);
            resetWindow.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SourcePaneWorkspaceChangeClosesOwnedSubagentSlotsThroughNormalPaneShutdown()
    {
        using var workspace = TemporaryDirectory.Create();
        using var nextWorkspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            Assert.True(await window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 1));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal));
            var slotShutdowns = 0;
            StubPaneLifecycle(slot);
            slot.ShutdownControlAsync = (_, _) =>
            {
                slotShutdowns++;
                return Task.CompletedTask;
            };
            window.ObserveChildSessionsForTesting(
                source.Id,
                new OpenCodeSessionReference("child-1", null, "Child One", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", null));
            await WaitUntilAsync(() => slot.IsStarted);

            Assert.True(await window.ChangePaneWorkspaceAsync(source, ZellijSampleWorkspaceReference.Local(nextWorkspace.Path)));

            Assert.Equal(1, slotShutdowns);
            Assert.DoesNotContain(slot, window.ActiveTab.Panes);
            Assert.Equal(0, source.SubagentPanelsFixedRecentCount);
            Assert.Equal(Path.GetFullPath(nextWorkspace.Path), Path.GetFullPath(source.Control.RuntimeConfiguration!.WorkspacePath));
            Assert.Null(source.RestoredSessionBinding);
            Assert.Contains("workspace", window.StatusText, StringComparison.OrdinalIgnoreCase);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ForkNavigationOpensSiblingEvenWhenSubagentSlotHasSameSessionId()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            Assert.True(await window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 1));
            var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSourcePaneId, source.Id, StringComparison.Ordinal));
            StubPaneLifecycle(slot);
            var target = new OpenCodeSessionReference("shared-session", null, "Forked", null, "agent", new OpenCodeModelSelection("provider", "model"), "msg-1", null);
            window.ObserveChildSessionsForTesting(source.Id, target);
            Assert.Equal("shared-session", slot.SubagentSessionReference?.SessionId);

            RaiseSessionNavigationRequested(source.Control, target, OpenCodeRuntimeActionKind.Fork.ToString());
            var sibling = window.ActiveTab.Panes.Single(pane => !pane.IsSubagentSlot && string.Equals(pane.RestoredSessionId, "shared-session", StringComparison.Ordinal));
            StubPaneLifecycle(sibling);
            await WaitUntilAsync(() => sibling.IsStarted);

            Assert.NotSame(slot, sibling);
            Assert.Equal("shared-session", sibling.Control.RuntimeConfiguration!.ExistingSessionId);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AddPaneAutoStartFailureDoesNotAdvertiseCenterRetryWithoutRealSidecar()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            var messages = new List<ZellijSampleModalMessage>();
            window.ModalDialogForTesting = (_, message) =>
            {
                messages.Add(message);
                return Task.CompletedTask;
            };
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);

            var pane = window.AddPaneToActiveTab();
            Assert.NotNull(pane);
            var startAttempts = 0;
            StubPaneLifecycle(pane, startOverride: (_, _, _) => throw new InvalidOperationException("dynamic fake startup failure"));
            pane.StartControlAsync = (_, _) =>
            {
                startAttempts++;
                throw new InvalidOperationException("dynamic fake startup failure");
            };

            await WaitUntilAsync(() => pane.StartupFailed && !pane.IsOperationInProgress);

            Assert.False(pane.IsStarted);
            Assert.Null(pane.Control.Session);
            Assert.Contains(pane.Control, window.VisibleControls);
            Assert.Contains("but startup failed", window.StatusText, StringComparison.Ordinal);
            Assert.Contains("dynamic fake startup failure", window.StatusText, StringComparison.Ordinal);
            Assert.DoesNotContain("center start affordance", window.StatusText, StringComparison.Ordinal);
            Assert.Contains("host-level runtime reset", window.StatusText, StringComparison.Ordinal);
            Assert.Equal(ZellijSampleStartupFailureKind.RuntimeStartupFailed, pane.StartupFailureKind);
            await WaitUntilAsync(() => pane.CurrentWorkspaceButton is not null);
            Assert.True(pane.CurrentWorkspaceButton!.IsVisible);
            Assert.True(pane.CurrentWorkspaceButton.IsEnabled);
            Assert.True(await window.ChangePaneWorkspaceAsync(pane.Id, workspace.Path));
            Assert.Equal(1, startAttempts);
            Assert.Contains("still blocked", window.StatusText, StringComparison.OrdinalIgnoreCase);
            var message = Assert.Single(messages);
            Assert.Contains("Failed to start Pane 6", message.Title, StringComparison.Ordinal);
            Assert.DoesNotContain("center start affordance", message.Message, StringComparison.Ordinal);
            Assert.Contains("host-level runtime reset", message.Message, StringComparison.Ordinal);
            Assert.Contains("Pane: Pane 6", message.Details, StringComparison.Ordinal);
            Assert.Contains("dynamic fake startup failure", message.Details, StringComparison.Ordinal);

            var startupRequested = Assert.IsType<EventHandler>(typeof(OpenCodeControl)
                .GetField("StartupRequested", BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(pane.Control));
            startupRequested.Invoke(pane.Control, EventArgs.Empty);
            await Task.Delay(50);

            Assert.Equal(1, startAttempts);
            Assert.True(pane.StartupFailed);
            Assert.Contains("startup already failed", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WindowCloseCancelsQueuedAddPaneStartupBeforeStart()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);

            var pane = window.AddPaneToActiveTab();
            Assert.NotNull(pane);
            var attempts = 0;
            StubPaneLifecycle(pane, startOverride: (_, _, _) =>
            {
                attempts++;
                return Task.CompletedTask;
            });

            window.Close();
            await Task.Delay(100);

            Assert.Equal(0, attempts);
            Assert.False(pane.IsStarted);
            Assert.False(pane.IsOperationInProgress);

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task NewRenderCancelsAndDisposesPriorHydrationTokenAfterBlockedGateCompletes()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var gateEntered = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
            var observedToken = CancellationToken.None;
            var initialDisposalCount = window.RenderHydrationCancellationDisposalCountForTesting;
            window.RenderHydrationGateForTesting = context =>
            {
                observedToken = context.CancellationToken;
                gateEntered.TrySetResult(observedToken);
                return gate.Task;
            };

            window.SelectLayout("stacked");
            await gateEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));
            window.RenderHydrationGateForTesting = null;
            window.SelectTab(1);

            Assert.True(observedToken.IsCancellationRequested);

            gate.SetResult();
            await WaitUntilAsync(() => window.RenderHydrationCancellationDisposalCountForTesting > initialDisposalCount);
            await WaitForRenderHydrationAsync(window);
            Assert.Equal("tab-b", window.ActiveTab.Id);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AddWorkspaceCreatesSelectsAndStartsGeneratedWorkspacePane()
    {
        using var workspace = TemporaryDirectory.Create();
        using var addedWorkspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            await WaitForRenderHydrationAsync(window);

            var tab = window.AddWorkspace(" Workspace 3 ", addedWorkspace.Path);
            Assert.NotNull(tab);
            var pane = Assert.Single(tab.Panes);
            StubPaneLifecycle(pane, createVisibleSession: true);

            await WaitUntilAsync(() => pane.IsStarted);
            await WaitForRenderHydrationAsync(window);

            Assert.Equal(3, window.Tabs.Count);
            Assert.Equal("tab-dynamic-3", tab.Id);
            Assert.Equal("Workspace 3", tab.Title);
            Assert.Equal("tab-dynamic-3-1", pane.Id);
            Assert.Equal("Operator", pane.Title);
            Assert.Same(tab, window.ActiveTab);
            Assert.Equal(Path.GetFullPath(addedWorkspace.Path), tab.WorkspacePath);
            Assert.Equal(Path.GetFullPath(addedWorkspace.Path), pane.Control.RuntimeConfiguration!.WorkspacePath);
            Assert.NotNull(FindButton(window, "Select workspace Workspace 3"));
            Assert.Contains("Added and started Operator in Workspace 3", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AddWorkspaceRejectsInvalidPathAndDuplicateTitleBeforeMutatingTabs()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(() =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));

            Assert.Null(window.AddWorkspace("workspace a", workspace.Path));
            Assert.Contains("Workspace title must be unique", window.StatusText, StringComparison.Ordinal);
            Assert.Null(window.AddWorkspace("Workspace 3", Path.Combine(workspace.Path, "missing")));
            Assert.Contains("Workspace path must be an existing directory", window.StatusText, StringComparison.Ordinal);
            Assert.Equal(2, window.Tabs.Count);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AddRemoveAddWorkspaceKeepsGeneratedIdsAndDefaultTitlesUnique()
    {
        using var workspace = TemporaryDirectory.Create();
        using var thirdWorkspace = TemporaryDirectory.Create();
        using var fourthWorkspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);

            var firstDialog = window.CreateAddWorkspaceDialogForTesting();
            firstDialog.Show();
            await Task.Delay(50);
            Assert.True(firstDialog.CanResize);
            Assert.Equal(360, firstDialog.Height);
            var addShell = Assert.IsType<Border>(firstDialog.Content);
            var addScroller = Assert.IsType<ScrollViewer>(addShell.Child);
            Assert.Equal(ScrollBarVisibility.Auto, addScroller.VerticalScrollBarVisibility);
            var firstTitle = FindControl<TextBox>(firstDialog, "New workspace title editor").Text;
            firstDialog.Close();

            var third = window.AddWorkspace(firstTitle!, thirdWorkspace.Path);
            Assert.NotNull(third);
            StubPaneLifecycle(third.Panes[0]);
            await WaitUntilAsync(() => third.Panes[0].IsStarted);

            Assert.Equal("Workspace 3", third.Title);
            Assert.Equal("tab-dynamic-3", third.Id);

            Assert.True(await window.RemoveWorkspaceAsync(third.Id));

            var secondDialog = window.CreateAddWorkspaceDialogForTesting();
            secondDialog.Show();
            await Task.Delay(50);
            var secondTitle = FindControl<TextBox>(secondDialog, "New workspace title editor").Text;
            secondDialog.Close();

            var fourth = window.AddWorkspace(secondTitle!, fourthWorkspace.Path);
            Assert.NotNull(fourth);
            StubPaneLifecycle(fourth.Panes[0]);
            await WaitUntilAsync(() => fourth.Panes[0].IsStarted);

            Assert.Equal("Workspace 4", fourth.Title);
            Assert.Equal("tab-dynamic-4", fourth.Id);
            Assert.DoesNotContain(third, window.Tabs);
            Assert.Equal(window.Tabs.Select(tab => tab.Id).Distinct(StringComparer.Ordinal).Count(), window.Tabs.Count);
            Assert.Equal(window.Tabs.Select(tab => tab.Title).Distinct(StringComparer.OrdinalIgnoreCase).Count(), window.Tabs.Count);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RestoredSingleWorkspaceCanAddSecondRemoveOriginalThenFinalRemovalIsBlocked()
    {
        using var originalWorkspace = TemporaryDirectory.Create();
        using var addedWorkspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "one-workspace-state.json");
        var state = new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-original",
            "tab-original",
            WorkspaceHeadersOnLeft: false,
            NextWorkspaceOrdinal: 2,
            [
                new ZellijSampleShellTabState(
                    "tab-original",
                    "Original Workspace",
                    originalWorkspace.Path,
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [new ZellijSampleShellPaneState("original-1", "Operator", null, null)]),
            ]);
        await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(originalWorkspace.Path, statePath, RecoverShellState: true));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            var originalTab = Assert.Single(window.Tabs);
            var originalFinalRemove = Assert.IsType<HoldToCloseButton>(FindButton(window, "Cannot remove final workspace Original Workspace"));
            Assert.False(originalFinalRemove.IsEnabled);
            Assert.False(await window.RemoveWorkspaceAsync(originalTab.Id));

            var addedTab = window.AddWorkspace("Workspace B", addedWorkspace.Path);
            Assert.NotNull(addedTab);
            StubPaneLifecycle(addedTab.Panes[0]);
            await WaitUntilAsync(() => addedTab.Panes[0].IsStarted);

            Assert.Equal(2, window.Tabs.Count);
            Assert.Same(originalTab, window.Tabs[0]);
            Assert.Same(addedTab, window.Tabs[1]);
            var originalRemove = Assert.IsType<HoldToCloseButton>(FindButton(window, "Hold to remove workspace Original Workspace"));
            Assert.True(originalRemove.IsEnabled);

            var shutdowns = new List<string>();
            foreach (var pane in originalTab.Panes)
            {
                pane.ShutdownControlAsync = (_, _) =>
                {
                    shutdowns.Add(pane.Id);
                    return Task.CompletedTask;
                };
            }

            originalRemove.BeginHoldForTesting();
            await WaitUntilAsync(() => window.Tabs.Count == 1);

            Assert.Equal(originalTab.Panes.Select(pane => pane.Id), shutdowns);
            var remaining = Assert.Single(window.Tabs);
            Assert.Same(addedTab, remaining);
            Assert.DoesNotContain(originalTab, window.Tabs);
            Assert.Equal(addedTab.Id, window.ActiveTab.Id);
            Assert.Equal(addedTab.Id, window.ExportShellStateForTesting().PrimaryWorkspaceId);
            var finalRemove = Assert.IsType<HoldToCloseButton>(FindButton(window, "Cannot remove final workspace Workspace B"));
            Assert.False(finalRemove.IsEnabled);
            Assert.False(await window.RemoveWorkspaceAsync(addedTab.Id));
            Assert.Contains("at least one workspace is required", window.StatusText, StringComparison.Ordinal);

            await CloseShownWindowAndDrainAsync(window);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceRemovalHoldShutsDownStartedPanesAndDisablesFinalWorkspaceRemoval()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            var removedTab = window.Tabs[0];
            var shutdowns = new List<string>();
            foreach (var pane in removedTab.Panes)
            {
                pane.ShutdownControlAsync = (_, _) =>
                {
                    shutdowns.Add(pane.Id);
                    return Task.CompletedTask;
                };
            }

            var removeButton = Assert.IsType<HoldToCloseButton>(FindButton(window, "Hold to remove workspace Workspace A"));
            Assert.True(removeButton.IsEnabled);
            removeButton.BeginHoldForTesting();

            await WaitUntilAsync(() => window.Tabs.Count == 1);
            await WaitForRenderHydrationAsync(window);

            Assert.Equal(removedTab.Panes.Select(pane => pane.Id), shutdowns);
            Assert.Equal("Workspace B", window.ActiveTab.Title);
            Assert.DoesNotContain(removedTab, window.Tabs);
            var finalRemove = Assert.IsType<HoldToCloseButton>(FindButton(window, "Cannot remove final workspace Workspace B"));
            Assert.False(finalRemove.IsEnabled);
            Assert.False(await window.RemoveWorkspaceAsync(window.ActiveTab.Id));
            Assert.Contains("at least one workspace is required", window.StatusText, StringComparison.Ordinal);

            await CloseShownWindowAndDrainAsync(window);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceRemovalHoldCanCompleteFromKeyboard()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);

            var target = window.Tabs[1];
            var shutdowns = new List<string>();
            foreach (var pane in target.Panes)
            {
                pane.ShutdownControlAsync = (_, _) =>
                {
                    shutdowns.Add(pane.Id);
                    return Task.CompletedTask;
                };
            }

            var removeButton = Assert.IsType<HoldToCloseButton>(FindButton(window, "Hold to remove workspace Workspace B"));
            var keyDown = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter };

            removeButton.RaiseEvent(keyDown);

            Assert.True(keyDown.Handled);
            await WaitUntilAsync(() => window.Tabs.Count == 1);
            Assert.Equal(target.Panes.Select(pane => pane.Id), shutdowns);
            Assert.DoesNotContain(target, window.Tabs);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceRemovalHoldCancelsOnFocusLossAndDetach()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);

            var removeButton = Assert.IsType<HoldToCloseButton>(FindButton(window, "Hold to remove workspace Workspace B"));
            var selectButton = FindButton(window, "Select workspace Workspace B");
            removeButton.Focus();
            Assert.True(removeButton.IsFocused);
            removeButton.BeginHoldForTesting();

            selectButton.Focus();

            Assert.False(removeButton.IsHoldingForTesting);
            Assert.False(removeButton.IsTimerEnabledForTesting);

            removeButton.BeginHoldForTesting();
            Assert.True(removeButton.IsTimerEnabledForTesting);
            var buttonParent = Assert.IsAssignableFrom<Panel>(removeButton.Parent);
            buttonParent.Children.Remove(removeButton);
            await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);

            Assert.False(removeButton.IsHoldingForTesting);
            Assert.False(removeButton.IsTimerEnabledForTesting);
            Assert.Equal(2, window.Tabs.Count);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RemoveWorkspaceSelectsDeterministicNeighborAndKeepsActiveWorkspaceWhenRemovingBeforeIt()
    {
        using var workspace = TemporaryDirectory.Create();
        using var thirdWorkspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            var third = window.AddWorkspace("Workspace 3", thirdWorkspace.Path);
            Assert.NotNull(third);
            StubPaneLifecycle(third.Panes[0]);
            await WaitUntilAsync(() => third.Panes[0].IsStarted);

            window.SelectTab(2);
            var originalFirstTab = window.Tabs[0];
            var originalSecondTab = window.Tabs[1];
            Assert.True(await window.RemoveWorkspaceAsync(originalFirstTab.Id));

            Assert.Equal("Workspace 3", window.ActiveTab.Title);
            Assert.Equal(2, window.Tabs.Count);
            Assert.DoesNotContain(originalFirstTab, window.Tabs);
            Assert.Equal(originalSecondTab.Id, window.ExportShellStateForTesting().PrimaryWorkspaceId);

            Assert.True(await window.RemoveWorkspaceAsync(window.ActiveTab.Id));

            Assert.Equal("Workspace B", window.ActiveTab.Title);
            Assert.Equal(1, window.Tabs.Count);
            Assert.Equal(originalSecondTab.Id, window.ExportShellStateForTesting().PrimaryWorkspaceId);
            Assert.False(await window.RemoveWorkspaceAsync(window.ActiveTab.Id));
            Assert.Contains("at least one workspace is required", window.StatusText, StringComparison.Ordinal);

            await CloseShownWindowAndDrainAsync(window);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RemoveWorkspaceSerializesOverlappingRemovalAndRechecksFinalGuard()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            var firstTab = window.Tabs[0];
            var secondTab = window.Tabs[1];
            var secondShutdownGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var firstShutdowns = 0;
            var secondShutdowns = new List<string>();

            foreach (var pane in firstTab.Panes)
            {
                pane.ShutdownControlAsync = (_, _) =>
                {
                    firstShutdowns++;
                    return Task.CompletedTask;
                };
            }

            foreach (var pane in secondTab.Panes)
            {
                pane.ShutdownControlAsync = (_, _) =>
                {
                    secondShutdowns.Add(pane.Id);
                    return pane.Id == secondTab.Panes[0].Id ? secondShutdownGate.Task : Task.CompletedTask;
                };
            }

            var removeSecond = window.RemoveWorkspaceAsync(secondTab.Id);
            await WaitUntilAsync(() => secondTab.Panes[0].IsOperationInProgress);

            var removeFirst = window.RemoveWorkspaceAsync(firstTab.Id);
            await Task.Delay(50);

            Assert.Equal(0, firstShutdowns);
            Assert.Contains(firstTab, window.Tabs);
            Assert.Contains(secondTab, window.Tabs);

            secondShutdownGate.SetResult();
            var results = await Task.WhenAll(removeSecond, removeFirst);

            Assert.Equal(new[] { true, false }, results);
            Assert.Equal(secondTab.Panes.Select(pane => pane.Id), secondShutdowns);
            var remaining = Assert.Single(window.Tabs);
            Assert.Same(firstTab, remaining);
            Assert.Equal("Workspace A", window.ActiveTab.Title);
            Assert.Equal(0, firstShutdowns);
            Assert.Contains("at least one workspace is required", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RemoveWorkspaceBlocksTargetMutationsWhileShutdownIsPending()
    {
        using var workspace = TemporaryDirectory.Create();
        using var nextWorkspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            window.SelectTab(1);
            var target = window.ActiveTab;
            var originalTitle = target.Title;
            var originalWorkspacePath = target.WorkspacePath;
            var originalPaneIds = target.Panes.Select(pane => pane.Id).ToArray();
            var shutdownGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var shutdowns = new List<string>();
            foreach (var pane in target.Panes)
            {
                pane.ShutdownControlAsync = (_, _) =>
                {
                    shutdowns.Add(pane.Id);
                    return pane.Id == originalPaneIds[0] ? shutdownGate.Task : Task.CompletedTask;
                };
            }

            var removeTask = window.RemoveWorkspaceAsync(target.Id);
            await WaitUntilAsync(() => target.Panes[0].IsOperationInProgress);

            Assert.False(FindButton(window, "Add pane to active sample tab").IsEnabled);
            Assert.Null(window.AddPaneToActiveTab());
            Assert.False(window.RenameWorkspace(target.Id, "Blocked Rename"));
            Assert.False(window.ChangeWorkspacePath(target.Id, nextWorkspace.Path));
            Assert.Equal(originalPaneIds, target.Panes.Select(pane => pane.Id).ToArray());
            Assert.Equal(originalTitle, target.Title);
            Assert.Equal(originalWorkspacePath, target.WorkspacePath);

            shutdownGate.SetResult();
            Assert.True(await removeTask);

            Assert.Equal(originalPaneIds, shutdowns);
            Assert.DoesNotContain(target, window.Tabs);
            Assert.Equal("Workspace A", window.ActiveTab.Title);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceRemovalKeepsTargetDurableAndAllowsUnrelatedNavigationWhileShutdownIsPending()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            window.SelectTab(1);
            await WaitForRenderHydrationAsync(window);
            var target = window.ActiveTab;
            var shutdownGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            foreach (var pane in target.Panes)
            {
                pane.ShutdownControlAsync = (_, _) => shutdownGate.Task;
            }

            var removeTask = window.RemoveWorkspaceAsync(target.Id);
            await WaitUntilAsync(() => target.Panes.All(pane => pane.IsOperationInProgress && pane.OperationKind == ZellijSamplePaneOperationKind.WorkspaceRemoval));
            await WaitForRenderHydrationAsync(window);

            Assert.Contains(target, window.Tabs);
            Assert.Contains(window.ExportShellStateForTesting().Tabs, tab => tab.Id == target.Id);
            Assert.False(FindButton(window, "Select workspace Workspace B").IsEnabled);
            Assert.Contains(target.Panes.Select(pane => pane.Id), paneId => window.PlaceholderPaneIdsForTesting.Contains(paneId));

            window.SelectTab(0);
            await WaitForRenderHydrationAsync(window);

            Assert.Equal("Workspace A", window.ActiveTab.Title);
            Assert.True(FindButton(window, "Add pane to active sample tab").IsEnabled);
            Assert.Contains(target, window.Tabs);

            shutdownGate.SetResult();
            Assert.True(await removeTask);

            Assert.DoesNotContain(target, window.Tabs);
            Assert.Equal("Workspace A", window.ActiveTab.Title);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceRemovalShutsDownTargetPanesWithBoundedConcurrency()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            var target = window.Tabs[1];
            for (var i = 4; i <= 6; i++)
            {
                var extraPane = new ZellijSamplePane($"b-extra-{i}", $"Extra {i}") { IsStarted = true };
                StubPaneLifecycle(extraPane);
                target.Panes.Add(extraPane);
            }

            var entered = new List<string>();
            var running = 0;
            var maxRunning = 0;
            var releaseShutdown = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            foreach (var pane in target.Panes)
            {
                pane.IsStarted = true;
                pane.ShutdownControlAsync = async (_, _) =>
                {
                    entered.Add(pane.Id);
                    running++;
                    maxRunning = Math.Max(maxRunning, running);
                    await releaseShutdown.Task;
                    running--;
                };
            }

            var removeTask = window.RemoveWorkspaceAsync(target.Id);
            await WaitUntilAsync(() => entered.Count == 3);
            await Task.Delay(50);

            Assert.Equal(3, entered.Count);
            Assert.Equal(3, maxRunning);
            Assert.Contains(target, window.Tabs);

            releaseShutdown.SetResult();
            Assert.True(await removeTask);

            Assert.Equal(target.Panes.Count, entered.Count);
            Assert.DoesNotContain(target, window.Tabs);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RemoveWorkspaceBlocksInProgressPanesAndShutdownFailures()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            var target = window.Tabs[1];
            target.Panes[0].IsOperationInProgress = true;

            Assert.False(await window.RemoveWorkspaceAsync(target.Id));

            Assert.Contains(target, window.Tabs);
            Assert.Contains("pane operation is in progress", window.StatusText, StringComparison.Ordinal);

            target.Panes[0].IsOperationInProgress = false;
            target.Panes[0].ShutdownControlAsync = (_, _) => throw new InvalidOperationException("workspace shutdown failure");

            Assert.False(await window.RemoveWorkspaceAsync(target.Id));

            Assert.Contains(target, window.Tabs);
            Assert.Contains("workspace was kept", window.StatusText, StringComparison.Ordinal);
            Assert.Contains("workspace shutdown failure", window.StatusText, StringComparison.Ordinal);

            target.Panes[0].IsStarted = false;
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceRemovalBlocksWhileParallelDefaultStartupIsPending()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            var startupGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var attempts = new List<string>();
            StubSeededPaneLifecycle(window, startOverride: (pane, _, _) =>
            {
                attempts.Add(pane.Id);
                return startupGate.Task;
            });
            window.Show();
            await WaitUntilAsync(() => window.Tabs.SelectMany(tab => tab.Panes).All(pane => pane.IsOperationInProgress));

            Assert.False(await window.RemoveWorkspaceAsync(window.Tabs[1].Id));
            startupGate.SetResult();
            await WaitForDefaultStartupAsync(window);

            Assert.Equal(window.Tabs.SelectMany(tab => tab.Panes).Select(pane => pane.Id).Order(StringComparer.Ordinal), attempts.Order(StringComparer.Ordinal));
            Assert.Equal(2, window.Tabs.Count);
            Assert.Contains("Default pane startup finished", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MainWindowRendersStackedLayoutAsPaneLocalSubTabsWithoutRealSidecar()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);

            window.SelectLayout("stacked");
            await WaitForRenderHydrationAsync(window);

            Assert.Equal("stacked", window.CurrentArrangement.LayoutName);
            Assert.Equal(5, window.VisibleControls.Count);
            Assert.Empty(window.CurrentArrangement.HiddenPanes);
            var stackHost = FindControl<Grid>(window, "Stacked pane group stacked:slot.2");
            var stackTabs = FindControl<StackPanel>(window, "Stacked pane tabs stacked:slot.2");
            Assert.Equal(4, stackTabs.GetVisualDescendants().OfType<Button>().Count(button => AutomationProperties.GetName(button)?.StartsWith("Select stacked pane ", StringComparison.Ordinal) == true));
            Assert.Empty(FindControls<Border>(window, "Stacked pane group stacked:slot.2"));
            Assert.DoesNotContain(stackHost.Classes, @class => string.Equals(@class, "zellijStackedPaneHost", StringComparison.Ordinal));
            Assert.Equal(2, stackHost.RowDefinitions.Count);
            Assert.Equal(GridLength.Auto, stackHost.RowDefinitions[0].Height);
            Assert.Equal(GridLength.Star, stackHost.RowDefinitions[1].Height);
            Assert.Equal(ThinPaneGap, stackHost.RowSpacing);
            Assert.False(stackHost.Focusable);
            Assert.True(stackHost.ClipToBounds);
            Assert.Equal(2, stackHost.Children.Count);
            Assert.Same(stackHost, stackTabs.Parent);
            var stackContent = FindControl<Grid>(window, "Stacked pane content stacked:slot.2");
            Assert.Same(stackContent, stackHost.Children[1]);
            Assert.IsType<Grid>(stackHost.Parent);
            Assert.Contains("zellijStackedPaneTabs", stackTabs.Classes);
            Assert.Equal(new[] { "a-1", "a-2", "a-3", "a-4", "a-5" }, window.CurrentArrangement.VisiblePanes.Select(assignment => assignment.Pane.Id));
            Assert.Equal(new[] { "a-1", "a-2" }, window.GetVisualDescendants().OfType<OpenCodeControl>().Select(control => window.Tabs[0].Panes.Single(pane => ReferenceEquals(pane.Control, control)).Id));
            Assert.Contains("zellijChromeActive", FindButton(window, "Select stacked pane Reviewer").Classes);
            Assert.Equal("Current stacked pane", AutomationProperties.GetHelpText(FindButton(window, "Select stacked pane Reviewer")));
            Assert.DoesNotContain(stackTabs.GetVisualDescendants().OfType<Button>(), button => AutomationProperties.GetName(button) == "Add pane to active sample tab");
            Assert.DoesNotContain(stackTabs.GetVisualDescendants().OfType<Button>(), button => AutomationProperties.GetName(button) == "Add workspace");
            Assert.DoesNotContain(stackTabs.GetVisualDescendants().OfType<Button>(), button => AutomationProperties.GetName(button)?.StartsWith("Hold to remove workspace", StringComparison.Ordinal) == true);
            Assert.DoesNotContain(stackTabs.GetVisualDescendants().OfType<HoldToCloseButton>(), _ => true);
            var plannerButton = FindButton(window, "Select stacked pane Planner");
            Assert.Contains("zellijStackedPaneSelect", plannerButton.Classes);
            Assert.Equal(new Thickness(8, 2), plannerButton.Padding);
            Assert.Equal(26, plannerButton.MinHeight);
            AssertAligned(26, plannerButton.Bounds.Height);
            Assert.DoesNotContain("zellijWorkspaceControls", plannerButton.Classes);
            AssertStyleTextContains("Button.zellijChromeButton:pointerover", "#182231");
            Assert.All(window.VisibleControls, control => Assert.Null(control.Session));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StackedSubTabSelectionMountsOnlySelectedPaneAndPersistsAcrossRerender()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);
            window.SelectLayout("stacked");
            await WaitForRenderHydrationAsync(window);

            var plannerButton = FindButton(window, "Select stacked pane Planner");
            plannerButton.Focus();
            Assert.True(plannerButton.IsFocused);
            plannerButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForRenderHydrationAsync(window);

            Assert.Equal("a-3", window.Tabs[0].SelectedStackedPaneIds["stacked:slot.2"]);
            Assert.Equal(new[] { "a-1", "a-3" }, GetMountedPaneIds(window));
            Assert.DoesNotContain(window.Tabs[0].Panes[1].Control, window.GetVisualDescendants().OfType<OpenCodeControl>());
            var selectedPlannerButton = FindButton(window, "Select stacked pane Planner");
            Assert.Contains("zellijChromeActive", selectedPlannerButton.Classes);
            Assert.True(selectedPlannerButton.IsFocused);

            window.SelectTab(0);
            await WaitForRenderHydrationAsync(window);

            Assert.Equal("a-3", window.Tabs[0].SelectedStackedPaneIds["stacked:slot.2"]);
            Assert.Equal(new[] { "a-1", "a-3" }, GetMountedPaneIds(window));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StackedSelectionKeepsUnchangedSiblingAttachedAndSkipsRedundantWork()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            try
            {
                StubSeededPaneLifecycle(window);
                window.Show();
                await WaitForDefaultStartupAsync(window);
                window.SelectLayout("stacked");
                await WaitForRenderHydrationAsync(window);

                var operatorControl = window.Tabs[0].Panes.Single(pane => pane.Id == "a-1").Control;
                var operatorHost = operatorControl.Parent;
                var operatorDetail = operatorControl.ToolbarDetailContent;
                var stackHost = FindControl<Grid>(window, "Stacked pane group stacked:slot.2");
                var stackTabs = FindControl<StackPanel>(window, "Stacked pane tabs stacked:slot.2");
                var workspaceButton = FindButton(window, "Select workspace Workspace A");
                var attached = 0;
                var detached = 0;
                operatorControl.AttachedToVisualTree += (_, _) => attached++;
                operatorControl.DetachedFromVisualTree += (_, _) => detached++;
                var hydratedPaneIds = new List<string>();
                window.RenderHydrationGateForTesting = context =>
                {
                    hydratedPaneIds.Add(context.PaneId);
                    return Task.CompletedTask;
                };

                foreach (var title in new[] { "Planner", "Reviewer", "Planner", "Reviewer" })
                {
                    FindButton(window, $"Select stacked pane {title}").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await WaitForRenderHydrationAsync(window);
                    Assert.Equal(0, detached);
                    Assert.Equal(0, attached);
                    Assert.Same(operatorHost, operatorControl.Parent);
                    Assert.Same(operatorDetail, operatorControl.ToolbarDetailContent);
                    Assert.Same(stackHost, FindControl<Grid>(window, "Stacked pane group stacked:slot.2"));
                    Assert.Same(stackTabs, FindControl<StackPanel>(window, "Stacked pane tabs stacked:slot.2"));
                    Assert.Same(workspaceButton, FindButton(window, "Select workspace Workspace A"));
                    Assert.Equal(2, GetMountedPaneIds(window).Length);
                }

                Assert.Equal(new[] { "a-3", "a-2", "a-3", "a-2" }, hydratedPaneIds);
                var generation = window.RenderGenerationForTesting;
                FindButton(window, "Select stacked pane Reviewer").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                window.SelectTab(0);
                FindButton(window, "Select workspace Workspace A").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal(generation, window.RenderGenerationForTesting);
            }
            finally
            {
                window.RenderHydrationGateForTesting = null;
                window.Close();
            }

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StackedSubTabSelectionUsesStableTypography()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);
            window.SelectLayout("stacked");
            await WaitForRenderHydrationAsync(window);

            var stackTabs = FindControl<StackPanel>(window, "Stacked pane tabs stacked:slot.2");
            var reviewerBefore = FindButton(window, "Select stacked pane Reviewer");
            var plannerBefore = FindButton(window, "Select stacked pane Planner");
            var before = new Dictionary<string, Rect>
            {
                ["Reviewer"] = GetBoundsRelativeTo(reviewerBefore, stackTabs),
                ["Planner"] = GetBoundsRelativeTo(plannerBefore, stackTabs),
            };
            Assert.Contains("zellijChromeActive", reviewerBefore.Classes);
            Assert.DoesNotContain("zellijChromeActive", plannerBefore.Classes);
            Assert.Equal(FontWeight.Normal, reviewerBefore.FontWeight);
            Assert.Equal(FontWeight.Normal, plannerBefore.FontWeight);

            plannerBefore.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForRenderHydrationAsync(window);

            var stackTabsAfter = FindControl<StackPanel>(window, "Stacked pane tabs stacked:slot.2");
            var reviewerAfter = FindButton(window, "Select stacked pane Reviewer");
            var plannerAfter = FindButton(window, "Select stacked pane Planner");
            var after = new Dictionary<string, Rect>
            {
                ["Reviewer"] = GetBoundsRelativeTo(reviewerAfter, stackTabsAfter),
                ["Planner"] = GetBoundsRelativeTo(plannerAfter, stackTabsAfter),
            };
            Assert.DoesNotContain("zellijChromeActive", reviewerAfter.Classes);
            Assert.Contains("zellijChromeActive", plannerAfter.Classes);
            Assert.Equal(FontWeight.Normal, reviewerAfter.FontWeight);
            Assert.Equal(FontWeight.Normal, plannerAfter.FontWeight);
            AssertStableBounds(before, after);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StackedSelectedPaneChromeRenderKeepsRetainedSlotAndMountedControl()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            window.SelectLayout("stacked");
            FindButton(window, "Select stacked pane Planner").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForRenderHydrationAsync(window);

            var planner = window.Tabs[0].Panes.Single(pane => pane.Id == "a-3");
            var control = planner.Control;
            var originalParent = control.Parent;
            Assert.NotNull(originalParent);
            var attached = 0;
            var detached = 0;
            control.AttachedToVisualTree += (_, _) => attached++;
            control.DetachedFromVisualTree += (_, _) => detached++;

            window.RenameWorkspace(window.ActiveTab.Id, "Renamed Workspace A");
            await WaitForRenderHydrationAsync(window);

            Assert.Same(originalParent, control.Parent);
            Assert.Equal(0, detached);
            Assert.Equal(0, attached);
            Assert.Equal(new[] { "a-1", "a-3" }, GetMountedPaneIds(window));
            Assert.DoesNotContain("a-2", window.PlaceholderPaneIdsForTesting);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task VisiblePaneControlStaysAttachedAcrossUnchangedChromeRenders()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            await WaitForRenderHydrationAsync(window);

            var pane = window.Tabs[0].Panes.Single(pane => pane.Id == "a-1");
            var control = pane.Control;
            var originalParent = control.Parent;
            Assert.NotNull(originalParent);
            var attached = 0;
            var detached = 0;
            control.AttachedToVisualTree += (_, _) => attached++;
            control.DetachedFromVisualTree += (_, _) => detached++;

            window.ToggleWorkspaceHeaderPlacement();
            await WaitForRenderHydrationAsync(window);

            Assert.Same(control, pane.Control);
            Assert.Same(originalParent, control.Parent);
            Assert.Equal(0, detached);
            Assert.Equal(0, attached);

            window.RenameWorkspace(window.ActiveTab.Id, "Renamed Workspace A");
            await WaitForRenderHydrationAsync(window);

            Assert.Same(control, pane.Control);
            Assert.Same(originalParent, control.Parent);
            Assert.Equal(0, detached);
            Assert.Equal(0, attached);
            Assert.Contains(control, window.GetVisualDescendants().OfType<OpenCodeControl>());

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FocusedVisiblePaneControlKeepsFocusAcrossBackgroundChromeRender()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            await WaitForRenderHydrationAsync(window);

            var operatorPane = FindControl<OpenCodeControl>(window, "Sample pane Operator");
            operatorPane.Focusable = true;
            operatorPane.Focus();
            Assert.True(operatorPane.IsFocused);

            window.ToggleWorkspaceHeaderPlacement();
            await WaitForRenderHydrationAsync(window);

            Assert.True(operatorPane.IsFocused);
            Assert.False(FindButton(window, "Select workspace Workspace A").IsFocused);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StackedSubTabFocusRestoreUsesPaneIdWhenAutomationNamesAreDuplicated()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            var duplicateReviewerPane = new ZellijSamplePane("a-3", "Reviewer");
            StubPaneLifecycle(duplicateReviewerPane);
            window.Tabs[0].Panes[2] = duplicateReviewerPane;
            window.Show();
            await WaitForRenderHydrationAsync(window);
            window.SelectLayout("stacked");
            await WaitForRenderHydrationAsync(window);

            var duplicateReviewerButtons = FindButtons(window, "Select stacked pane Reviewer");
            Assert.Equal(2, duplicateReviewerButtons.Length);

            var secondReviewerButton = duplicateReviewerButtons[1];
            secondReviewerButton.Focus();
            Assert.True(secondReviewerButton.IsFocused);
            secondReviewerButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForRenderHydrationAsync(window);

            Assert.Equal("a-3", window.Tabs[0].SelectedStackedPaneIds["stacked:slot.2"]);
            duplicateReviewerButtons = FindButtons(window, "Select stacked pane Reviewer");
            var activeReviewerButton = Assert.Single(duplicateReviewerButtons.Where(button => AutomationProperties.GetHelpText(button) == "Current stacked pane"));
            Assert.True(activeReviewerButton.IsFocused);
            Assert.All(duplicateReviewerButtons.Where(button => !ReferenceEquals(button, activeReviewerButton)), button => Assert.False(button.IsFocused));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StackedSubTabSelectionPreservesStartedSessionDraftAndOperationState()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window, createVisibleSessions: true);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            window.SelectLayout("stacked");
            var reviewer = window.Tabs[0].Panes.Single(pane => pane.Id == "a-2");
            var planner = window.Tabs[0].Panes.Single(pane => pane.Id == "a-3");
            var reviewerSession = reviewer.Control.Session;
            var plannerSession = planner.Control.Session;
            Assert.NotNull(reviewerSession);
            Assert.NotNull(plannerSession);
            reviewer.Control.SetDraftText("reviewer draft");
            planner.Control.SetDraftText("planner draft");
            planner.IsOperationInProgress = true;

            FindButton(window, "Select stacked pane Planner").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForRenderHydrationAsync(window);

            Assert.Equal("a-3", window.Tabs[0].SelectedStackedPaneIds["stacked:slot.2"]);
            Assert.Equal(new[] { "a-1", "a-3" }, GetMountedPaneIds(window));
            Assert.True(planner.IsStarted);
            Assert.True(planner.IsOperationInProgress);
            Assert.Same(plannerSession, planner.Control.Session);
            Assert.Equal("planner draft", planner.Control.GetDraftText());

            FindButton(window, "Select stacked pane Reviewer").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForRenderHydrationAsync(window);

            Assert.Equal("a-2", window.Tabs[0].SelectedStackedPaneIds["stacked:slot.2"]);
            Assert.Equal(new[] { "a-1", "a-2" }, GetMountedPaneIds(window));
            Assert.True(reviewer.IsStarted);
            Assert.Same(reviewerSession, reviewer.Control.Session);
            Assert.Equal("reviewer draft", reviewer.Control.GetDraftText());
            Assert.True(planner.IsStarted);
            Assert.True(planner.IsOperationInProgress);
            Assert.Same(plannerSession, planner.Control.Session);
            Assert.Equal("planner draft", planner.Control.GetDraftText());

            planner.IsOperationInProgress = false;
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StartedStackedPaneCloseDoesNotOverwriteNewerStackSelectionAfterShutdownAwait()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window, createVisibleSessions: true);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            window.SelectLayout("stacked");
            FindButton(window, "Select stacked pane Reviewer").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForRenderHydrationAsync(window);
            var reviewer = window.Tabs[0].Panes.Single(pane => pane.Id == "a-2");
            var shutdownGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            reviewer.ShutdownControlAsync = (_, _) => shutdownGate.Task;

            var closeTask = window.ClosePaneAsync(reviewer.Id);
            await WaitUntilAsync(() => reviewer.IsOperationInProgress && reviewer.OperationKind == ZellijSamplePaneOperationKind.Closing);
            FindButton(window, "Select stacked pane Planner").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForRenderHydrationAsync(window);

            Assert.Equal("a-3", window.Tabs[0].SelectedStackedPaneIds["stacked:slot.2"]);

            shutdownGate.SetResult();
            await closeTask;
            await WaitForRenderHydrationAsync(window);

            Assert.DoesNotContain(window.Tabs[0].Panes, pane => pane.Id == "a-2");
            Assert.Equal("a-3", window.Tabs[0].SelectedStackedPaneIds["stacked:slot.2"]);
            Assert.Equal(new[] { "a-1", "a-3" }, GetMountedPaneIds(window));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StackedSelectionFallsBackAfterCloseAndPrunesWhenLayoutChanges()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            await WaitForRenderHydrationAsync(window);
            window.SelectLayout("stacked");
            await WaitForRenderHydrationAsync(window);
            FindButton(window, "Select stacked pane Verifier").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            await window.ClosePaneAsync("a-4");
            await WaitForRenderHydrationAsync(window);

            Assert.DoesNotContain(window.Tabs[0].Panes, pane => pane.Id == "a-4");
            Assert.Equal("a-5", window.Tabs[0].SelectedStackedPaneIds["stacked:slot.2"]);
            Assert.Equal(new[] { "a-1", "a-5" }, GetMountedPaneIds(window));

            window.SelectLayout("vertical3");
            await WaitForRenderHydrationAsync(window);

            Assert.Empty(window.Tabs[0].SelectedStackedPaneIds);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AddedPaneBecomesSelectedWhenItResolvesIntoStackedLayout()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);
            window.SelectLayout("stacked");
            await WaitForRenderHydrationAsync(window);

            var pane = window.AddPaneToActiveTab();
            Assert.NotNull(pane);
            StubPaneLifecycle(pane);
            await WaitUntilAsync(() => pane.IsStarted);
            await WaitForRenderHydrationAsync(window);

            Assert.Equal(pane.Id, window.Tabs[0].SelectedStackedPaneIds["stacked:slot.2"]);
            Assert.Equal(new[] { "a-1", pane.Id }, GetMountedPaneIds(window));
            Assert.Contains(pane.Control, window.GetVisualDescendants().OfType<OpenCodeControl>());

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MainWindowCyclesLayoutsAndKeepsSeededFakeStartedPanes()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);

            window.CycleLayout(1);
            await WaitForRenderHydrationAsync(window);

            Assert.Equal("vertical3", window.CurrentArrangement.LayoutName);
            Assert.Equal(5, window.VisibleControls.Count);
            Assert.Empty(window.CurrentArrangement.HiddenPanes);
            Assert.All(window.VisibleControls, control => Assert.Null(control.Session));

            window.SelectTab(1);
            await WaitForRenderHydrationAsync(window);

            Assert.Equal("Workspace B", window.ActiveTab.Title);
            Assert.Equal(3, window.VisibleControls.Count);
            Assert.All(window.VisibleControls, control => Assert.Null(control.Session));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ConfigurePaneForStartRequiresExistingWorkspaceAndKeepsEndpointNull()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            var model = new OpenCodeModelSelection("test-provider", "test-model");
            window.ModelCatalogLoaderForTesting = (_, _) => Task.FromResult(CreateCapabilities(model));
            window.Tabs[0].Panes[0].PreferredModel = model;
            Assert.True(await window.ChangeWorkspaceAsync(window.Tabs[0].Id, window.Tabs[0].Workspace));

            Assert.True(window.ConfigurePaneForStart("a-1", out var errorMessage));
            Assert.Null(errorMessage);
            var control = window.Tabs[0].Panes[0].Control;
            Assert.Equal(Path.GetFullPath(workspace.Path), control.RuntimeConfiguration!.WorkspacePath);
            Assert.Null(control.RuntimeConfiguration.ServerEndpoint);
            Assert.Equal("Lead", control.HeaderTitle);
            Assert.Null(control.Session);

            window.Tabs[0].Panes[0].WorkspaceOverride = Path.Combine(workspace.Path, "missing");

            Assert.False(window.ConfigurePaneForStart("a-1", out errorMessage));
            Assert.Equal("Workspace path must be an existing directory.", errorMessage);
            Assert.Null(control.Session);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StartedPaneKeepsAppliedRuntimeConfigurationUntilEmptyWorkspaceSwitch()
    {
        using var workspace = TemporaryDirectory.Create();
        using var nextWorkspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.ModelCatalogLoaderForTesting = (_, _) => Task.FromResult(CreateCapabilities(new OpenCodeModelSelection("test-provider", "test-model")));
            var pane = window.Tabs[0].Panes[0];
            pane.ResetControlAsync = (_, _) => Task.CompletedTask;
            pane.StartControlAsync = (_, _) => Task.CompletedTask;

            await window.StartPaneAsync("a-1");

            Assert.True(pane.IsStarted);
            Assert.Equal(Path.GetFullPath(workspace.Path), pane.Control.RuntimeConfiguration!.WorkspacePath);

            window.Tabs[0].WorkspacePath = nextWorkspace.Path;
            window.ToggleWorkspaceHeaderPlacement();

            Assert.True(pane.IsStarted);
            Assert.Equal(Path.GetFullPath(workspace.Path), pane.Control.RuntimeConfiguration!.WorkspacePath);
            Assert.Contains("Workspace changes pending", window.StatusText, StringComparison.Ordinal);

            await window.ResetPaneAsync("a-1");

            Assert.False(pane.IsStarted);
            Assert.Equal(Path.GetFullPath(nextWorkspace.Path), pane.Control.RuntimeConfiguration!.WorkspacePath);
            Assert.Contains("Reset Operator", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PaneStartAndResetHandlersSurfaceFailuresAndClearOperationGuard()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.ModelCatalogLoaderForTesting = (_, _) => Task.FromResult(CreateCapabilities(new OpenCodeModelSelection("test-provider", "test-model")));
            var messages = new List<ZellijSampleModalMessage>();
            window.ModalDialogForTesting = (_, message) =>
            {
                messages.Add(message);
                return Task.CompletedTask;
            };
            var pane = window.Tabs[0].Panes[0];
            pane.ResetControlAsync = (_, _) => Task.CompletedTask;
            pane.StartControlAsync = (_, _) => throw new InvalidOperationException("fake startup failure");

            await window.StartPaneAsync("a-1");

            Assert.False(pane.IsStarted);
            Assert.False(pane.IsOperationInProgress);
            Assert.Equal(ZellijSampleStartupFailureKind.RuntimeStartupFailed, pane.StartupFailureKind);
            Assert.Contains("Failed to start Operator: fake startup failure", window.StatusText, StringComparison.Ordinal);
            var message = Assert.Single(messages);
            Assert.Contains("Failed to start Operator", message.Title, StringComparison.Ordinal);
            Assert.Contains("The pane is off", message.Message, StringComparison.Ordinal);
            Assert.Contains("Pane: Operator (a-1)", message.Details, StringComparison.Ordinal);
            Assert.Contains("fake startup failure", message.Details, StringComparison.Ordinal);

            pane.IsStarted = true;
            pane.ResetControlAsync = (_, _) => throw new InvalidOperationException("fake reset failure");

            await window.ResetPaneAsync("a-1");

            Assert.True(pane.IsStarted);
            Assert.False(pane.IsOperationInProgress);
            Assert.Contains("Failed to reset Operator: fake reset failure", window.StatusText, StringComparison.Ordinal);

            pane.IsOperationInProgress = true;
            await window.StartPaneAsync("a-1");

            Assert.Contains("already has a pane operation in progress", window.StatusText, StringComparison.Ordinal);

            pane.IsOperationInProgress = false;
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StaleStartCompletionDoesNotMarkPaneStartedAfterOperationGenerationChanges()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.ModelCatalogLoaderForTesting = (_, _) => Task.FromResult(CreateCapabilities(new OpenCodeModelSelection("test-provider", "test-model")));
            var pane = window.Tabs[0].Panes[0];
            var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            pane.ResetControlAsync = (_, _) => Task.CompletedTask;
            pane.StartControlAsync = (_, _) => startGate.Task;

            var startTask = window.StartPaneAsync(pane.Id);
            await WaitUntilAsync(() => pane.IsOperationInProgress && pane.OperationKind == ZellijSamplePaneOperationKind.Starting);

            pane.OperationGeneration++;
            pane.OperationKind = ZellijSamplePaneOperationKind.None;
            pane.IsOperationInProgress = false;
            startGate.SetResult();

            await startTask;
            Assert.False(pane.IsStarted);
            Assert.False(pane.IsOperationInProgress);
            Assert.True(window.StaleHydrationDropCountForTesting > 0);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RuntimeStartupFailureKeepsWorkspaceButtonVisibleAndRetargetsWithoutRestarting()
    {
        using var workspace = TemporaryDirectory.Create();
        using var nextWorkspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.ModalDialogForTesting = (_, _) => Task.CompletedTask;
            var startAttempts = 0;
            StubSeededPaneLifecycle(window, startOverride: (pane, _, _) =>
            {
                startAttempts++;
                if (pane.Id == "a-1")
                {
                    throw new InvalidOperationException("fake startup failure");
                }

                return Task.CompletedTask;
            });
            window.Show();
            await WaitForDefaultStartupAsync(window);
            await WaitForRenderHydrationAsync(window);
            var pane = window.Tabs[0].Panes[0];

            Assert.True(pane.StartupFailed);
            Assert.Equal(ZellijSampleStartupFailureKind.RuntimeStartupFailed, pane.StartupFailureKind);
            Assert.True(pane.CurrentWorkspaceButton!.IsVisible);
            Assert.True(pane.CurrentWorkspaceButton.IsEnabled);

            Assert.True(await window.ChangePaneWorkspaceAsync("a-1", nextWorkspace.Path));

            Assert.Equal(Path.GetFullPath(nextWorkspace.Path), pane.Control.RuntimeConfiguration!.WorkspacePath);
            Assert.Equal(window.Tabs.SelectMany(tab => tab.Panes).Count(), startAttempts);
            Assert.Contains("still blocked", window.StatusText, StringComparison.OrdinalIgnoreCase);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ConfigurationBlockedManagedWslPaneRetargetsWithoutStartingAndClearsStaleSessionFacts()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path))
            {
                ModelCatalogLoaderForTesting = (_, _) => Task.FromResult(CreateCapabilities(new OpenCodeModelSelection("provider-a", "model-a"))),
            };
            var pane = window.Tabs[0].Panes[0];
            var startAttempts = 0;
            pane.StartControlAsync = (_, _) =>
            {
                startAttempts++;
                return Task.CompletedTask;
            };
            pane.StartupFailed = true;
            pane.StartupFailureKind = ZellijSampleStartupFailureKind.ConfigurationBlocked;
            pane.LastStartupErrorDetails = "stale configuration block";
            pane.PreferredModel = new OpenCodeModelSelection("provider-a", "model-a");
            pane.RestoredSessionId = "ses-stale";
            pane.SessionRunTarget = new ZellijSampleRunTargetState("provider-a", "model-a", null, "agent-a");
            pane.RestoredSessionBinding = ZellijSampleWorkspaceReference.Local(workspace.Path).ToSessionBinding();
            pane.ObservedActiveSessionInCurrentRun = true;
            pane.LastKnownSessionState = OpenCodeSessionState.Running;
            pane.LastKnownSessionStatusText = "stale running state";

            var managedWslWorkspace = new ZellijSampleWorkspaceReference(
                ZellijSampleWorkspaceTargetKind.WslDistro,
                "Ubuntu-24.04",
                "/home/operator/new-repo",
                "/home/operator/new-repo",
                null,
                OpenCodeRuntimeAcquisitionKind.ManagedWsl);

            Assert.True(await window.ChangePaneWorkspaceAsync(pane, managedWslWorkspace));

            Assert.Equal(0, startAttempts);
            Assert.False(pane.IsStarted);
            Assert.False(pane.IsOperationInProgress);
            Assert.False(pane.StartupFailed);
            Assert.Equal(ZellijSampleStartupFailureKind.None, pane.StartupFailureKind);
            Assert.Equal(ZellijSampleWorkspaceTargetKind.WslDistro, pane.WorkspaceOverrideReference?.TargetKind);
            Assert.Equal("Ubuntu-24.04", pane.Control.RuntimeConfiguration!.ExecutionTarget?.Authority);
            Assert.Equal("/home/operator/new-repo", pane.Control.RuntimeConfiguration.ExecutionTarget?.WorkspacePath);
            Assert.Null(pane.RestoredSessionId);
            Assert.Null(pane.SessionRunTarget);
            Assert.Null(pane.RestoredSessionBinding);
            Assert.False(pane.ObservedActiveSessionInCurrentRun);
            Assert.Contains("without starting", window.StatusText, StringComparison.OrdinalIgnoreCase);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PaneWorkspaceBrowseFailureKeepsDialogUsableAndReportsStatus()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.PaneWorkspaceFolderPickerForTesting = (_, _, _) => throw new InvalidOperationException("pane picker unavailable");
            StubSeededPaneLifecycle(window);
            window.Show();
            var dialog = window.CreatePaneWorkspaceDialogForTesting("a-1");
            dialog.Show();
            await Task.Delay(50);

            Assert.True(dialog.CanResize);
            AssertWorkspaceTargetChoices(FindControl<ComboBox>(dialog, "Workspace execution target"));
            var dialogShell = Assert.IsType<Border>(dialog.Content);
            var scroller = Assert.IsType<ScrollViewer>(dialogShell.Child);
            Assert.Equal(ScrollBarVisibility.Auto, scroller.VerticalScrollBarVisibility);
            Assert.Equal(ScrollBarVisibility.Disabled, scroller.HorizontalScrollBarVisibility);
            FindButton(dialog, "Browse workspace for Operator").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            var browseStatus = FindControl<TextBlock>(dialog, "Workspace browse status for Operator");
            await WaitUntilAsync(() => browseStatus.Text?.Contains("pane picker unavailable", StringComparison.Ordinal) == true);
            Assert.True(dialog.IsVisible);
            Assert.Equal(Path.GetFullPath(workspace.Path), FindControl<TextBox>(dialog, "Workspace path entry for Operator").Text);

            dialog.Close();
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PaneWorkspaceBrowseStartsFromEditedExistingPathAndFallsBackToHome()
    {
        using var workspace = TemporaryDirectory.Create();
        using var editedWorkspace = TemporaryDirectory.Create();
        var userHome = GetExistingUserHome();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            string? capturedExistingStart = null;
            string? capturedFallbackStart = null;
            window.PaneWorkspaceFolderPickerForTesting = (_, _, initialFolderPath) =>
            {
                if (capturedExistingStart is null)
                {
                    capturedExistingStart = initialFolderPath;
                }
                else
                {
                    capturedFallbackStart = initialFolderPath;
                }

                return Task.FromResult<string?>(null);
            };
            StubSeededPaneLifecycle(window);
            window.Show();
            var dialog = window.CreatePaneWorkspaceDialogForTesting("a-1");
            dialog.Show();
            await Task.Delay(50);

            var pathBox = FindControl<TextBox>(dialog, "Workspace path entry for Operator");
            pathBox.Text = editedWorkspace.Path;
            FindButton(dialog, "Browse workspace for Operator").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => capturedExistingStart is not null);

            pathBox.Text = Path.Combine(workspace.Path, "missing");
            FindButton(dialog, "Browse workspace for Operator").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => capturedFallbackStart is not null);

            Assert.Equal(Path.GetFullPath(editedWorkspace.Path), capturedExistingStart);
            Assert.Equal(Path.GetFullPath(userHome), capturedFallbackStart);

            dialog.Close();
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AddWorkspaceBrowseStartsFromEditedExistingPathAndFallsBackToHome()
    {
        using var workspace = TemporaryDirectory.Create();
        using var editedWorkspace = TemporaryDirectory.Create();
        var userHome = GetExistingUserHome();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            string? capturedExistingStart = null;
            string? capturedFallbackStart = null;
            window.WorkspaceFolderPickerForTesting = (_, _, initialFolderPath) =>
            {
                if (capturedExistingStart is null)
                {
                    capturedExistingStart = initialFolderPath;
                }
                else
                {
                    capturedFallbackStart = initialFolderPath;
                }

                return Task.FromResult<string?>(null);
            };
            StubSeededPaneLifecycle(window);
            window.Show();
            var dialog = window.CreateAddWorkspaceDialogForTesting();
            dialog.Show();
            await Task.Delay(50);

            AssertWorkspaceTargetChoices(FindControl<ComboBox>(dialog, "Workspace execution target"));
            var pathBox = FindControl<TextBox>(dialog, "New workspace path editor");
            pathBox.Text = editedWorkspace.Path;
            FindButton(dialog, "Browse new workspace folder").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => capturedExistingStart is not null);

            pathBox.Text = Path.Combine(workspace.Path, "missing");
            FindButton(dialog, "Browse new workspace folder").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => capturedFallbackStart is not null);

            Assert.Equal(Path.GetFullPath(editedWorkspace.Path), capturedExistingStart);
            Assert.Equal(Path.GetFullPath(userHome), capturedFallbackStart);

            dialog.Close();
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceButtonFollowsRecordedUserMessagesNotSessionCreation()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            var pane = window.Tabs[0].Panes[0];
            var session = new ZellijTestSession("ses-created-no-prompt");
            pane.Control.Session = session;
            await Task.Delay(50);

            Assert.Equal("ses-created-no-prompt", pane.Control.ActiveSessionId);
            Assert.False(pane.HasRecordedUserPrompt);
            await WaitUntilAsync(() => pane.CurrentWorkspaceButton is { IsVisible: true });
            Assert.True(pane.CurrentWorkspaceButton!.IsVisible);

            session.AddAssistantMessage("assistant-status", "Ready without a user prompt");
            await WaitUntilAsync(() => pane.CurrentWorkspaceButton is { IsVisible: true });

            Assert.False(pane.HasRecordedUserPrompt);
            Assert.True(pane.CurrentWorkspaceButton!.IsVisible);

            session.AddUserMessage("user-first", "first real prompt");
            await WaitUntilAsync(() => pane.HasRecordedUserPrompt && pane.CurrentWorkspaceButton is { IsVisible: true });

            Assert.True(pane.HasRecordedUserPrompt);
            Assert.True(pane.CurrentWorkspaceButton!.IsVisible);
            Assert.True(pane.CurrentWorkspaceButton.IsEnabled);

            session.ClearMessages();
            await WaitUntilAsync(() => !pane.HasRecordedUserPrompt && pane.CurrentWorkspaceButton is { IsVisible: true });

            Assert.False(pane.HasRecordedUserPrompt);
            Assert.True(pane.CurrentWorkspaceButton!.IsVisible);

            pane.IsStarted = false;
            window.Close();
            await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceSwitchResetFailureKeepsStartedPaneAndOriginalConfiguration()
    {
        using var workspace = TemporaryDirectory.Create();
        using var nextWorkspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.ModelCatalogLoaderForTesting = (_, _) => Task.FromResult(CreateCapabilities(new OpenCodeModelSelection("test-provider", "test-model")));
            var pane = window.Tabs[0].Panes[0];
            pane.ResetControlAsync = (_, _) => Task.CompletedTask;
            pane.StartControlAsync = (_, _) => Task.CompletedTask;

            await window.StartPaneAsync("a-1");

            var originalConfiguration = pane.Control.RuntimeConfiguration;
            var originalAppliedWorkspace = pane.AppliedWorkspacePath;
            var shutdowns = 0;
            pane.ResetControlAsync = (_, _) => throw new InvalidOperationException("fake reset failure");
            pane.ShutdownControlAsync = (_, _) =>
            {
                shutdowns++;
                return Task.CompletedTask;
            };

            Assert.False(await window.ChangePaneWorkspaceAsync("a-1", nextWorkspace.Path));

            Assert.True(pane.IsStarted);
            Assert.False(pane.StartupFailed);
            Assert.False(pane.IsOperationInProgress);
            Assert.Null(pane.WorkspaceOverride);
            Assert.Same(originalConfiguration, pane.Control.RuntimeConfiguration);
            Assert.Equal(originalAppliedWorkspace, pane.AppliedWorkspacePath);
            Assert.Contains("existing started pane was kept", window.StatusText, StringComparison.Ordinal);

            await window.ClosePaneAsync("a-1");

            Assert.Equal(1, shutdowns);
            Assert.DoesNotContain(pane, window.Tabs[0].Panes);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceSwitchStartupFailureShowsSingleDetailsModalAndKeepsAttemptedManagedWslTarget()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            var messages = new List<ZellijSampleModalMessage>();
            window.ModalDialogForTesting = (_, message) =>
            {
                messages.Add(message);
                return Task.CompletedTask;
            };
            window.ModelCatalogLoaderForTesting = (_, _) => Task.FromResult(CreateCapabilities(new OpenCodeModelSelection("test-provider", "test-model")));
            var pane = window.Tabs[0].Panes[0];
            pane.ResetControlAsync = (_, _) => Task.CompletedTask;
            pane.StartControlAsync = (_, _) => Task.CompletedTask;

            await window.StartPaneAsync("a-1");
            Assert.True(pane.IsStarted);

            var attemptedWorkspace = new ZellijSampleWorkspaceReference(
                ZellijSampleWorkspaceTargetKind.WslDistro,
                "Ubuntu",
                "/home/operator/repo",
                "/home/operator/repo",
                null,
                OpenCodeRuntimeAcquisitionKind.ManagedWsl);
            pane.StartControlAsync = (_, _) => throw new InvalidOperationException("managed launch failed before endpoint assignment");

            Assert.False(await window.ChangePaneWorkspaceAsync(pane, attemptedWorkspace));

            var message = Assert.Single(messages);
            Assert.Equal("Failed to switch Operator workspace", message.Title);
            Assert.Contains("could not switch to workspace 'Managed Ubuntu WSL: Ubuntu", message.Message, StringComparison.Ordinal);
            Assert.Contains("The pane is off on that attempted target", message.Message, StringComparison.Ordinal);
            Assert.Contains("host-level runtime reset", message.Message, StringComparison.Ordinal);
            Assert.Contains("Failed to switch Operator workspace", window.StatusText, StringComparison.Ordinal);
            Assert.Contains("The pane is off on attempted workspace", window.StatusText, StringComparison.Ordinal);
            Assert.Contains("managed launch failed before endpoint assignment", window.StatusText, StringComparison.Ordinal);

            Assert.False(pane.IsStarted);
            Assert.True(pane.StartupFailed);
            Assert.Equal(ZellijSampleStartupFailureKind.RuntimeStartupFailed, pane.StartupFailureKind);
            Assert.Equal("/home/operator/repo", pane.WorkspaceOverride);
            Assert.NotNull(pane.WorkspaceOverrideReference);
            Assert.Equal(ZellijSampleWorkspaceTargetKind.WslDistro, pane.WorkspaceOverrideReference.TargetKind);
            Assert.Equal(OpenCodeRuntimeAcquisitionKind.ManagedWsl, pane.WorkspaceOverrideReference.AcquisitionKind);
            Assert.Equal("Ubuntu", pane.WorkspaceOverrideReference.Authority);
            Assert.Equal("/home/operator/repo", pane.AppliedWorkspacePath);
            Assert.Equal(OpenCodeRuntimeAcquisitionKind.ManagedWsl, pane.Control.RuntimeConfiguration!.AcquisitionKind);
            Assert.Null(pane.Control.RuntimeConfiguration.ServerEndpoint);
            Assert.Equal(OpenCodeRuntimeTargetKind.WslDistro, pane.Control.RuntimeConfiguration.ExecutionTarget!.Kind);
            Assert.Equal("Ubuntu", pane.Control.RuntimeConfiguration.ExecutionTarget.Authority);
            Assert.Equal("/home/operator/repo", pane.Control.RuntimeConfiguration.ExecutionTarget.WorkspacePath);

            var details = Assert.IsType<string>(message.Details);
            Assert.Equal(pane.LastStartupErrorDetails, details);
            Assert.Contains("Pane: Operator (a-1)", details, StringComparison.Ordinal);
            Assert.Contains("Pane workspace override: /home/operator/repo", details, StringComparison.Ordinal);
            Assert.Contains("Applied workspace path: /home/operator/repo", details, StringComparison.Ordinal);
            Assert.Contains("Runtime workspace path: /home/operator/repo", details, StringComparison.Ordinal);
            Assert.Contains("Runtime acquisition: ManagedWsl", details, StringComparison.Ordinal);
            Assert.Contains("Runtime target: WslDistro", details, StringComparison.Ordinal);
            Assert.Contains("Runtime target authority: Ubuntu", details, StringComparison.Ordinal);
            Assert.Contains("Runtime target server path: /home/operator/repo", details, StringComparison.Ordinal);
            Assert.Contains("Runtime server endpoint: runtime-owned or built-in sidecar", details, StringComparison.Ordinal);
            Assert.Contains("managed launch failed before endpoint assignment", details, StringComparison.Ordinal);
            Assert.DoesNotContain("Runtime external endpoint URL", details, StringComparison.Ordinal);
            Assert.DoesNotContain("Runtime external server path", details, StringComparison.Ordinal);
            Assert.DoesNotContain("host-supplied endpoint", details, StringComparison.Ordinal);
            Assert.DoesNotContain("Authorization", details, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Bearer", details, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("password", details, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("http://127.0.0.1", details, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("process id", details, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("pid", details, StringComparison.OrdinalIgnoreCase);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceSwitchUsesOwningTabWorkspaceWhenActiveTabChangesDuringRestart()
    {
        using var workspace = TemporaryDirectory.Create();
        using var nextWorkspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            window.ModelCatalogLoaderForTesting = (_, _) => Task.FromResult(CreateCapabilities(new OpenCodeModelSelection("test-provider", "test-model")));
            var pane = window.Tabs[0].Panes[0];
            pane.ResetControlAsync = (_, _) => Task.CompletedTask;
            pane.StartControlAsync = (_, _) => Task.CompletedTask;

            await window.StartPaneAsync("a-1");

            var resetGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            pane.ResetControlAsync = (_, _) => resetGate.Task;
            window.Tabs[1].WorkspacePath = nextWorkspace.Path;

            var switchTask = window.ChangePaneWorkspaceAsync("a-1", nextWorkspace.Path);
            await WaitUntilAsync(() => pane.IsOperationInProgress);

            window.SelectTab(1);
            resetGate.SetResult();

            Assert.True(await switchTask);
            Assert.Equal(Path.GetFullPath(nextWorkspace.Path), pane.WorkspaceOverride);
            Assert.Equal(Path.GetFullPath(nextWorkspace.Path), pane.Control.RuntimeConfiguration!.WorkspacePath);
            Assert.Equal(Path.GetFullPath(nextWorkspace.Path), pane.AppliedWorkspacePath);
            Assert.Equal(Path.GetFullPath(workspace.Path), window.Tabs[0].WorkspacePath);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkspaceSwitchPathComparisonKeepsLinuxCaseSensitivePathsDistinct()
    {
        using var root = TemporaryDirectory.Create();
        var ownerWorkspace = Path.Combine(root.Path, "CaseWorkspace");
        var alternateWorkspace = Path.Combine(root.Path, "caseworkspace");
        Directory.CreateDirectory(ownerWorkspace);
        Directory.CreateDirectory(alternateWorkspace);

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(ownerWorkspace));
            window.ModelCatalogLoaderForTesting = (_, _) => Task.FromResult(CreateCapabilities(new OpenCodeModelSelection("test-provider", "test-model")));
            var pane = window.Tabs[0].Panes[0];
            pane.ResetControlAsync = (_, _) => Task.CompletedTask;
            pane.StartControlAsync = (_, _) => Task.CompletedTask;

            await window.StartPaneAsync("a-1");

            Assert.True(pane.IsStarted);

            Assert.True(await window.ChangePaneWorkspaceAsync("a-1", alternateWorkspace));

            var expectedOverride = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
                ? null
                : Path.GetFullPath(alternateWorkspace);
            Assert.Equal(expectedOverride, pane.WorkspaceOverride);
            Assert.Equal(Path.GetFullPath(alternateWorkspace), pane.Control.RuntimeConfiguration!.WorkspacePath);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PaneTabDefaultResetButtonRetargetsStartedPaneAfterTabDefaultChanges()
    {
        using var workspace = TemporaryDirectory.Create();
        using var nextWorkspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            await WaitForRenderHydrationAsync(window);

            var tab = window.Tabs[0];
            var pane = tab.Panes[0];
            Assert.True(pane.IsStarted);
            Assert.Null(pane.WorkspaceOverride);
            Assert.NotNull(pane.CurrentResetWorkspaceButton);
            Assert.False(pane.CurrentResetWorkspaceButton!.IsVisible);

            Assert.True(window.ChangeWorkspace(tab.Id, ZellijSampleWorkspaceReference.Local(nextWorkspace.Path)));
            await WaitForRenderHydrationAsync(window);

            Assert.Null(pane.WorkspaceOverride);
            Assert.Equal(Path.GetFullPath(workspace.Path), pane.AppliedWorkspacePath);
            Assert.True(pane.CurrentResetWorkspaceButton!.IsVisible);
            Assert.True(pane.CurrentResetWorkspaceButton.IsEnabled);
            Assert.Contains("Started panes keep their current workspace", window.StatusText, StringComparison.Ordinal);

            pane.CurrentResetWorkspaceButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => string.Equals(Path.GetFullPath(nextWorkspace.Path), pane.AppliedWorkspacePath, StringComparison.Ordinal));

            Assert.Null(pane.WorkspaceOverride);
            Assert.Null(pane.WorkspaceOverrideReference);
            Assert.Equal(Path.GetFullPath(nextWorkspace.Path), pane.Control.RuntimeConfiguration!.WorkspacePath);
            Assert.False(pane.CurrentResetWorkspaceButton!.IsVisible);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PaneTabDefaultResetButtonClearsOverrideAndPersistedOverrideState()
    {
        using var workspace = TemporaryDirectory.Create();
        using var overrideWorkspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "reset-tab-default-state.json");

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            await WaitForRenderHydrationAsync(window);

            var pane = window.Tabs[0].Panes[0];
            Assert.True(await window.ChangePaneWorkspaceAsync("a-1", overrideWorkspace.Path));
            Assert.Equal(Path.GetFullPath(overrideWorkspace.Path), pane.WorkspaceOverride);
            Assert.NotNull(pane.WorkspaceOverrideReference);
            Assert.True(pane.CurrentResetWorkspaceButton!.IsVisible);
            Assert.True(pane.CurrentResetWorkspaceButton.IsEnabled);

            pane.CurrentResetWorkspaceButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() =>
                !pane.IsOperationInProgress
                && pane.WorkspaceOverride is null
                && pane.WorkspaceOverrideReference is null
                && string.Equals(Path.GetFullPath(workspace.Path), pane.AppliedWorkspacePath, StringComparison.Ordinal)
                && string.Equals(Path.GetFullPath(workspace.Path), pane.Control.RuntimeConfiguration!.WorkspacePath, StringComparison.Ordinal));
            await window.FlushShellStateAutosaveForTestingAsync();

            Assert.Equal(Path.GetFullPath(workspace.Path), pane.AppliedWorkspacePath);
            Assert.Equal(Path.GetFullPath(workspace.Path), pane.Control.RuntimeConfiguration!.WorkspacePath);
            Assert.False(pane.CurrentResetWorkspaceButton!.IsVisible);

            var exported = JsonSerializer.Deserialize<ZellijSampleShellState>(await File.ReadAllTextAsync(statePath), new JsonSerializerOptions(JsonSerializerDefaults.Web));
            var exportedPane = Assert.Single(exported!.Tabs[0].Panes, candidate => candidate.Id == pane.Id);
            Assert.Null(exportedPane.WorkspaceOverride);
            Assert.Null(exportedPane.WorkspaceOverrideTarget);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AddPaneAppendsAutoStartedPaneWithoutRealSidecar()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);

            var pane = window.AddPaneToActiveTab();
            Assert.NotNull(pane);
            StubPaneLifecycle(pane);
            await WaitUntilAsync(() => pane.IsStarted);

            Assert.Equal(6, window.ActiveTab.Panes.Count);
            Assert.Equal("tab-a-dynamic-6", pane.Id);
            Assert.Equal("Pane 6", pane.Title);
            Assert.True(pane.IsStarted);
            Assert.False(pane.IsOperationInProgress);
            Assert.Null(pane.Control.Session);
            Assert.Contains(pane.Control, window.VisibleControls);
            Assert.Contains("Added and started Pane 6", window.StatusText, StringComparison.Ordinal);

            await window.ClosePaneAsync(pane.Id);
            var nextPane = window.AddPaneToActiveTab();
            Assert.NotNull(nextPane);
            StubPaneLifecycle(nextPane);
            await WaitUntilAsync(() => nextPane.IsStarted);

            Assert.Equal("tab-a-dynamic-7", nextPane.Id);
            Assert.Equal("Pane 7", nextPane.Title);
            Assert.True(nextPane.IsStarted);
            Assert.Null(nextPane.Control.Session);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CloseNotStartedPaneRemovesOnlySamplePaneAndDoesNotShutdownControl()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            var pane = window.Tabs[0].Panes[0];
            var shutdowns = 0;
            pane.ShutdownControlAsync = (_, _) =>
            {
                shutdowns++;
                return Task.CompletedTask;
            };

            await window.ClosePaneAsync("a-1");

            Assert.Equal(0, shutdowns);
            Assert.DoesNotContain(pane, window.Tabs[0].Panes);
            Assert.Contains("Closed not-started sample pane Operator", window.StatusText, StringComparison.Ordinal);
            Assert.Contains("No runtime shutdown, archive, or delete", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CloseStartedIdlePaneCallsShutdownThenRemovesPane()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);
            var pane = window.Tabs[0].Panes[0];
            var shutdowns = 0;
            var shutdownGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            pane.IsStarted = true;
            pane.ShutdownControlAsync = (_, _) =>
            {
                shutdowns++;
                return shutdownGate.Task;
            };

            var closeTask = window.ClosePaneAsync("a-1");
            await WaitUntilAsync(() => pane.IsOperationInProgress);
            await WaitForRenderHydrationAsync(window);

            Assert.Contains(pane, window.Tabs[0].Panes);
            Assert.Contains("a-1", window.PlaceholderPaneIdsForTesting);
            var pendingPlaceholder = FindControl<Border>(window, "Sample pane placeholder Operator");
            Assert.Contains("Shutting down before pane close", AutomationProperties.GetHelpText(pendingPlaceholder), StringComparison.Ordinal);
            Assert.Empty(FindButtons(window, "Hold to close sample pane Operator"));
            Assert.Empty(FindButtons(window, "Start Operator"));
            Assert.Empty(FindButtons(window, "Reset Operator"));
            Assert.Contains(window.ExportShellStateForTesting().Tabs[0].Panes, savedPane => savedPane.Id == pane.Id);

            shutdownGate.SetResult();
            await closeTask;

            Assert.Equal(1, shutdowns);
            Assert.False(pane.IsStarted);
            Assert.False(pane.IsOperationInProgress);
            Assert.DoesNotContain(pane, window.Tabs[0].Panes);
            Assert.Contains("Closed Operator after successful control shutdown", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StaleCloseCompletionDoesNotRemovePaneAfterOperationGenerationChanges()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            var pane = window.Tabs[0].Panes[0];
            var shutdownGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            pane.IsStarted = true;
            pane.ShutdownControlAsync = (_, _) => shutdownGate.Task;
            var originalGeneration = pane.OperationGeneration;

            var closeTask = window.ClosePaneAsync(pane.Id);
            await WaitUntilAsync(() => pane.IsOperationInProgress && pane.OperationKind == ZellijSamplePaneOperationKind.Closing);

            pane.OperationGeneration++;
            pane.OperationKind = ZellijSamplePaneOperationKind.None;
            pane.IsOperationInProgress = false;
            shutdownGate.SetResult();
            await closeTask;

            Assert.Contains(pane, window.Tabs[0].Panes);
            Assert.True(pane.IsStarted);
            Assert.False(pane.IsOperationInProgress);
            Assert.Equal(originalGeneration + 2, pane.OperationGeneration);
            Assert.True(window.StaleHydrationDropCountForTesting > 0);

            pane.IsStarted = false;
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CloseStartedPaneShutdownFailureKeepsPaneVisibleStartedAndReportsStatus()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await Task.Delay(50);
            var pane = window.Tabs[0].Panes[0];
            pane.IsStarted = true;
            pane.ShutdownControlAsync = (_, _) => throw new InvalidOperationException("fake shutdown failure");

            await window.ClosePaneAsync("a-1");

            Assert.True(pane.IsStarted);
            Assert.False(pane.IsOperationInProgress);
            Assert.Contains(pane, window.Tabs[0].Panes);
            Assert.Contains(pane.Control, window.VisibleControls);
            Assert.Contains("shutdown failed and the pane was kept", window.StatusText, StringComparison.Ordinal);
            Assert.Contains("fake shutdown failure", window.StatusText, StringComparison.Ordinal);

            pane.IsStarted = false;
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ClosePaneOperationInProgressIsRejectedAndKeepsPane()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            var pane = window.Tabs[0].Panes[0];
            var shutdowns = 0;
            pane.IsStarted = true;
            pane.IsOperationInProgress = true;
            pane.ShutdownControlAsync = (_, _) =>
            {
                shutdowns++;
                return Task.CompletedTask;
            };

            await window.ClosePaneAsync("a-1");

            Assert.Equal(0, shutdowns);
            Assert.True(pane.IsStarted);
            Assert.True(pane.IsOperationInProgress);
            Assert.Contains(pane, window.Tabs[0].Panes);
            Assert.Contains("Close blocked for Operator", window.StatusText, StringComparison.Ordinal);

            pane.IsStarted = false;
            pane.IsOperationInProgress = false;
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StartupRequestedAndWorkspaceButtonsUpdateCurrentlyRenderedToolbarContent()
    {
        using var workspace = TemporaryDirectory.Create();
        using var nextWorkspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            var pane = window.Tabs[0].Panes[0];
            var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            StubSeededPaneLifecycle(window, startOverride: (candidate, _, _) => candidate.Id == pane.Id ? startGate.Task : Task.CompletedTask);
            window.Show();

            await WaitUntilAsync(() => pane.IsOperationInProgress);

            window.SelectLayout("vertical3");
            await WaitForRenderHydrationAsync(window);

            var renderedCloseButtonDuringStart = FindButton(window, "Hold to close sample pane Operator");
            Assert.False(renderedCloseButtonDuringStart.IsEnabled);
            Assert.Empty(FindButtons(window, "Start Operator"));
            Assert.Empty(FindButtons(window, "Reset Operator"));

            startGate.SetResult();
            await WaitForDefaultStartupAsync(window);

            var renderedCloseButtonAfterStart = FindButton(window, "Hold to close sample pane Operator");
            Assert.True(pane.CurrentWorkspaceButton!.IsVisible);
            Assert.True(pane.CurrentWorkspaceButton.IsEnabled);
            Assert.True(renderedCloseButtonAfterStart.IsEnabled);
            Assert.Contains("Default pane startup finished", window.StatusText, StringComparison.Ordinal);

            pane.Control.SetDraftText("unsent draft");
            Assert.True(await window.ChangePaneWorkspaceAsync("a-1", nextWorkspace.Path));

            Assert.True(pane.IsStarted);
            Assert.False(pane.HasRecordedUserPrompt);
            Assert.Equal(Path.GetFullPath(nextWorkspace.Path), pane.Control.RuntimeConfiguration!.WorkspacePath);
            Assert.Equal("unsent draft", pane.Control.GetDraftText());
            Assert.True(pane.CurrentWorkspaceButton!.IsVisible);

            pane.HasRecordedUserPrompt = true;
            window.SelectLayout("test2");
            await WaitForRenderHydrationAsync(window);

            Assert.True(pane.CurrentWorkspaceButton!.IsVisible);
            Assert.True(pane.CurrentWorkspaceButton.IsEnabled);
            Assert.False(await window.ChangePaneWorkspaceAsync("a-1", nextWorkspace.Path));
            Assert.Contains("recorded or submitted prompt", window.StatusText, StringComparison.OrdinalIgnoreCase);

            pane.HasRecordedUserPrompt = false;
            window.SelectLayout("test2");
            await WaitForRenderHydrationAsync(window);

            Assert.True(pane.CurrentWorkspaceButton!.IsVisible);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PaneToolbarDetailUsesCompactGridAndCompactHeaderActions()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            await WaitForRenderHydrationAsync(window);

            var pane = window.Tabs[0].Panes[0];
            var detailGrid = Assert.IsType<Grid>(pane.Control.ToolbarDetailContent);
            var pathText = detailGrid.Children.OfType<TextBlock>().Single(block => AutomationProperties.GetName(block) == "Workspace path for Operator");
            var resetWorkspaceButton = Assert.IsType<Button>(detailGrid.Children.Single(child => AutomationProperties.GetName(child) == "Reset workspace to tab default for Operator"));
            var renameButton = Assert.IsType<Button>(detailGrid.Children.Single(child => AutomationProperties.GetName(child) == "Rename pane Lead"));
            var workspaceButton = Assert.IsType<Button>(detailGrid.Children.Single(child => AutomationProperties.GetName(child) == "Workspace for Operator"));
            var subagentPanelsSection = detailGrid.GetLogicalDescendants().OfType<StackPanel>().Single(panel => AutomationProperties.GetName(panel) == "Subagent Panels menu section for Operator");
            var subagentApplyButton = detailGrid.GetLogicalDescendants().OfType<Button>().Single(button => AutomationProperties.GetName(button) == "Apply Subagent Panels settings for Operator");
            var closeButton = Assert.IsType<HoldToCloseButton>(FindButton(window, "Hold to close sample pane Operator"));
            var contextSize = pane.Control.FindControl<TextBlock>("ContextSizeTextBlock");
            var toolbarPresenter = pane.Control.FindControl<ContentPresenter>("ToolbarPresenter");

            Assert.Equal("Pane toolbar detail for Operator", AutomationProperties.GetName(detailGrid));
            Assert.NotNull(contextSize);
            Assert.NotNull(toolbarPresenter);
            Assert.Equal("--", contextSize!.Text);
            Assert.Equal(1, Grid.GetColumn(contextSize));
            Assert.Equal(2, Grid.GetColumn(toolbarPresenter));
            Assert.Equal(3, detailGrid.ColumnDefinitions.Count);
            Assert.Equal(4, detailGrid.ColumnSpacing);
            Assert.True(detailGrid.ClipToBounds);
            Assert.Equal(TextTrimming.CharacterEllipsis, pathText.TextTrimming);
            Assert.True(double.IsPositiveInfinity(pathText.MaxWidth));
            Assert.Equal(1, pathText.MaxLines);
            Assert.Equal(HorizontalAlignment.Stretch, pathText.HorizontalAlignment);
            Assert.Equal(HorizontalAlignment.Stretch, detailGrid.HorizontalAlignment);
            Assert.Equal(pathText.Text, ToolTip.GetTip(pathText));
            Assert.Equal(pathText.Text, AutomationProperties.GetHelpText(pathText));
            Assert.Equal(1, Grid.GetColumn(resetWorkspaceButton));
            Assert.False(resetWorkspaceButton.IsVisible);
            Assert.False(resetWorkspaceButton.IsEnabled);
            Assert.Contains("ghost", resetWorkspaceButton.Classes);
            Assert.Contains("headerAction", resetWorkspaceButton.Classes);
            Assert.Equal("Tab default", resetWorkspaceButton.Content);
            Assert.Contains(Path.GetFullPath(workspace.Path), AutomationProperties.GetHelpText(resetWorkspaceButton), StringComparison.Ordinal);
            Assert.Equal(1, Grid.GetRow(renameButton));
            Assert.Equal(3, Grid.GetColumnSpan(renameButton));
            Assert.Contains("ghost", renameButton.Classes);
            Assert.Contains("headerAction", renameButton.Classes);
            Assert.Equal("Rename pane...", renameButton.Content);
            Assert.Contains("automatic/default", AutomationProperties.GetHelpText(renameButton), StringComparison.OrdinalIgnoreCase);
            Assert.Equal(2, Grid.GetColumn(workspaceButton));
            Assert.Contains("ghost", workspaceButton.Classes);
            Assert.Contains("headerAction", workspaceButton.Classes);
            Assert.Equal("Workspace...", workspaceButton.Content);
            Assert.Null(workspaceButton.ContextMenu);
            Assert.DoesNotContain("Subagent Panels", AutomationProperties.GetHelpText(workspaceButton), StringComparison.Ordinal);
            Assert.DoesNotContain("Subagent Panels", ToolTip.GetTip(workspaceButton)?.ToString(), StringComparison.Ordinal);
            Assert.Contains("ghost", subagentApplyButton.Classes);
            Assert.Contains("headerAction", subagentApplyButton.Classes);
            Assert.Contains("Subagent Panels", AutomationProperties.GetName(subagentPanelsSection), StringComparison.Ordinal);
            Assert.Empty(window.GetVisualDescendants().OfType<Button>().Where(button => AutomationProperties.GetName(button) == "Subagent Panels for Operator"));
            Assert.Equal(HoldToCloseButton.CompactSize, closeButton.Width);
            Assert.Equal(HoldToCloseButton.CompactSize, closeButton.Height);
            Assert.Equal(HoldToCloseButton.CompactSize, closeButton.MinHeight);
            Assert.Contains("ghost", closeButton.Classes);
            Assert.Contains("headerAction", closeButton.Classes);
            var contextBounds = GetBoundsRelativeTo(contextSize, window);
            var closeBounds = GetBoundsRelativeTo(closeButton, window);
            Assert.True(contextBounds.Right <= closeBounds.Left + 1, "The reusable control header should render context size immediately left of the sample close button.");

            FlyoutBase.ShowAttachedFlyout(pane.Control.FindControl<Button>("SessionMenuButton")!);
            await Task.Delay(50);

            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && ReferenceEquals(block, pathText));
            Assert.Contains(window.GetVisualDescendants().OfType<Button>(), button => button.IsVisible && ReferenceEquals(button, renameButton));
            Assert.Contains(window.GetVisualDescendants().OfType<Button>(), button => button.IsVisible && ReferenceEquals(button, workspaceButton));
            Assert.Contains(window.GetVisualDescendants().OfType<Button>(), button => button.IsVisible && ReferenceEquals(button, subagentApplyButton));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PaneToolbarDetailLongWorkspacePathStaysInsideSessionMenu()
    {
        using var workspace = TemporaryDirectory.Create();
        var longWorkspacePath = Path.Combine(
            workspace.Path,
            "workspace-detail-overflow",
            "segment-alpha-0123456789abcdef012345",
            "segment-beta-0123456789abcdef012345",
            "segment-gamma-0123456789abcdef012345",
            "segment-delta-0123456789abcdef012345");
        Directory.CreateDirectory(longWorkspacePath);

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(longWorkspacePath));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            await WaitForRenderHydrationAsync(window);

            var pane = window.Tabs[0].Panes[0];
            var expectedPath = $"Windows/local · {Path.GetFullPath(longWorkspacePath)}";
            await WaitUntilAsync(() => pane.Control.ToolbarDetailContent is Grid);
            var detailGrid = Assert.IsType<Grid>(pane.Control.ToolbarDetailContent);
            var pathText = detailGrid.Children.OfType<TextBlock>().Single(block => AutomationProperties.GetName(block) == "Workspace path for Operator");
            var renameButton = Assert.IsType<Button>(detailGrid.Children.Single(child => AutomationProperties.GetName(child) == "Rename pane Lead"));
            var workspaceButton = Assert.IsType<Button>(detailGrid.Children.Single(child => AutomationProperties.GetName(child) == "Workspace for Operator"));
            var subagentApplyButton = detailGrid.GetLogicalDescendants().OfType<Button>().Single(button => AutomationProperties.GetName(button) == "Apply Subagent Panels settings for Operator");

            Assert.Equal(expectedPath, pathText.Text);
            Assert.Equal(TextTrimming.CharacterEllipsis, pathText.TextTrimming);
            Assert.Equal(1, pathText.MaxLines);
            Assert.Equal(expectedPath, ToolTip.GetTip(pathText));
            Assert.Equal(expectedPath, AutomationProperties.GetHelpText(pathText));

            FlyoutBase.ShowAttachedFlyout(pane.Control.FindControl<Button>("SessionMenuButton")!);

            var detailPresenter = pane.Control.FindControl<ContentPresenter>("ToolbarDetailPresenter")!;
            await WaitUntilAsync(() =>
                detailGrid.TranslatePoint(new Point(0, 0), detailPresenter) is not null
                && pathText.TranslatePoint(new Point(0, 0), detailPresenter) is not null
                && workspaceButton.TranslatePoint(new Point(0, 0), detailPresenter) is not null);
            var presenterWidth = detailPresenter.Bounds.Width;
            var gridBounds = GetBoundsRelativeTo(detailGrid, detailPresenter);
            var pathBounds = GetBoundsRelativeTo(pathText, detailPresenter);
            var buttonBounds = GetBoundsRelativeTo(workspaceButton, detailPresenter);

            Assert.True(pathText.IsEffectivelyVisible);
            Assert.True(renameButton.IsEffectivelyVisible);
            Assert.True(workspaceButton.IsEffectivelyVisible);
            Assert.True(subagentApplyButton.IsEffectivelyVisible);
            Assert.True(workspaceButton.IsEnabled);
            Assert.True(detailGrid.ClipToBounds);
            Assert.True(presenterWidth > 0);
            Assert.True(gridBounds.Right <= presenterWidth + 1, "The Zellij detail grid should be contained by the session menu detail presenter.");
            Assert.True(buttonBounds.Right <= presenterWidth + 1, "Change workspace should remain visible inside the details surface.");
            Assert.True(pathBounds.Right <= buttonBounds.Left + 1, "The long workspace path should trim before the action button.");

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PaneWorkspaceMenuActionDismissesSessionFlyoutBeforeDialogOpens()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);

            var pane = window.Tabs[0].Panes[0];
            var workspaceButton = Assert.IsType<Button>(pane.CurrentWorkspaceButton);
            bool? flyoutVisibleWhenDialogOpened = null;
            window.PaneWorkspaceDialogOpenedForTesting = (dialog, targetPane) =>
            {
                Assert.Same(pane, targetPane);
                flyoutVisibleWhenDialogOpened = window.GetVisualDescendants()
                    .OfType<Button>()
                    .Any(button => ReferenceEquals(button, workspaceButton));
                dialog.Close(null);
                return Task.CompletedTask;
            };

            FlyoutBase.ShowAttachedFlyout(pane.Control.FindControl<Button>("SessionMenuButton")!);
            await Task.Delay(50);

            Assert.Contains(window.GetVisualDescendants().OfType<Button>(), button => ReferenceEquals(button, workspaceButton));

            workspaceButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => flyoutVisibleWhenDialogOpened.HasValue);

            Assert.False(flyoutVisibleWhenDialogOpened);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => ReferenceEquals(button, workspaceButton));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PaneRenameMenuActionDismissesSessionFlyoutBeforeDialogOpens()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);

            var pane = window.Tabs[0].Panes[0];
            var renameButton = Assert.IsType<Button>(pane.CurrentRenameButton);
            bool? flyoutVisibleWhenDialogOpened = null;
            window.PaneRenameDialogOpenedForTesting = (dialog, targetPane) =>
            {
                Assert.Same(pane, targetPane);
                flyoutVisibleWhenDialogOpened = window.GetVisualDescendants()
                    .OfType<Button>()
                    .Any(button => ReferenceEquals(button, renameButton));
                dialog.Close(null);
                return Task.CompletedTask;
            };

            FlyoutBase.ShowAttachedFlyout(pane.Control.FindControl<Button>("SessionMenuButton")!);
            await Task.Delay(50);

            Assert.Contains(window.GetVisualDescendants().OfType<Button>(), button => ReferenceEquals(button, renameButton));

            renameButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => flyoutVisibleWhenDialogOpened.HasValue);

            Assert.False(flyoutVisibleWhenDialogOpened);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => ReferenceEquals(button, renameButton));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RenamePanePinsHeaderTitleAndBlankClearsManualOverride()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForRenderHydrationAsync(window);

            var pane = window.Tabs[0].Panes[0];
            Assert.Equal("Lead", pane.Control.HeaderTitle);

            Assert.True(window.RenamePane(pane.Id, "  Custom lane  "));
            await WaitForRenderHydrationAsync(window);

            Assert.Equal("Custom lane", pane.CustomTitleOverride);
            Assert.Equal("Custom lane", pane.Control.HeaderTitle);
            Assert.Contains("Renamed pane Operator to Custom lane", window.StatusText, StringComparison.Ordinal);

            window.SelectLayout("vertical3");
            await WaitForRenderHydrationAsync(window);

            Assert.Equal("Custom lane", pane.Control.HeaderTitle);

            Assert.True(window.RenamePane(pane.Id, "   "));
            await WaitForRenderHydrationAsync(window);

            Assert.Null(pane.CustomTitleOverride);
            Assert.Null(pane.Control.HeaderTitle);
            Assert.Contains("automatic/default naming is active", window.StatusText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PaneRenameOverridePersistsAndRecovers()
    {
        using var workspace = TemporaryDirectory.Create();
        using var stateDirectory = TemporaryDirectory.Create();
        var statePath = Path.Combine(stateDirectory.Path, "pane-title-state.json");

        await _session.Dispatch(async () =>
        {
            var first = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath));
            StubSeededPaneLifecycle(first);
            first.Show();
            await WaitForRenderHydrationAsync(first);

            var pane = first.Tabs[0].Panes[0];
            Assert.True(first.RenamePane(pane.Id, "Pinned pane"));
            first.SaveShellStateForTesting(statePath);
            var exported = first.ExportShellStateForTesting();
            Assert.Equal("Pinned pane", exported.Tabs[0].Panes[0].CustomTitleOverride);
            await CloseShownWindowAndDrainAsync(first);

            var recovered = new MainWindow(new ZellijSampleHostSettings(workspace.Path, statePath, RecoverShellState: true));
            StubSeededPaneLifecycle(recovered);
            recovered.Show();
            await WaitForRenderHydrationAsync(recovered);

            Assert.Equal("Pinned pane", recovered.Tabs[0].Panes[0].CustomTitleOverride);
            Assert.Equal("Pinned pane", recovered.Tabs[0].Panes[0].Control.HeaderTitle);

            await CloseShownWindowAndDrainAsync(recovered);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HoldToCloseButtonTimerIsDormantUntilValidHoldAndStopsOnCancel()
    {
        await _session.Dispatch(() =>
        {
            var button = new HoldToCloseButton(TimeSpan.FromMilliseconds(120));

            Assert.False(button.IsTimerEnabledForTesting);
            Assert.False(button.TryBeginPointerHoldForTesting(isPrimary: false));
            Assert.False(button.IsHoldingForTesting);
            Assert.False(button.IsTimerEnabledForTesting);

            Assert.True(button.TryBeginPointerHoldForTesting(isPrimary: true));
            Assert.True(button.IsHoldingForTesting);
            Assert.True(button.IsTimerEnabledForTesting);

            button.CancelHoldForTesting();
            Assert.False(button.IsHoldingForTesting);
            Assert.False(button.IsTimerEnabledForTesting);

            button.CancelHoldForTesting();
            Assert.False(button.IsTimerEnabledForTesting);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HoldToCloseButtonSynchronousCompletionStopsBeforeReturningAndRaisesOnce()
    {
        await _session.Dispatch(() =>
        {
            var completionCount = 0;
            var wasHoldingDuringCompletion = true;
            var wasTimerEnabledDuringCompletion = true;
            var button = new HoldToCloseButton(TimeSpan.Zero);
            button.HoldCompleted += (_, _) =>
            {
                completionCount++;
                wasHoldingDuringCompletion = button.IsHoldingForTesting;
                wasTimerEnabledDuringCompletion = button.IsTimerEnabledForTesting;
            };

            button.BeginHoldForTesting();

            Assert.Equal(1, completionCount);
            Assert.False(wasHoldingDuringCompletion);
            Assert.False(wasTimerEnabledDuringCompletion);
            Assert.False(button.IsHoldingForTesting);
            Assert.False(button.IsTimerEnabledForTesting);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HoldToCloseButtonMountedIdleAndActiveDetachLeaveTimerStopped()
    {
        await _session.Dispatch(async () =>
        {
            var host = new StackPanel();
            var idleButton = new HoldToCloseButton(TimeSpan.FromSeconds(5));
            var activeButton = new HoldToCloseButton(TimeSpan.FromSeconds(5));
            host.Children.Add(idleButton);
            host.Children.Add(activeButton);
            var window = new Window { Content = host };
            window.Show();
            await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);

            Assert.Contains(idleButton, window.GetVisualDescendants());
            Assert.Contains(activeButton, window.GetVisualDescendants());
            Assert.False(idleButton.IsTimerEnabledForTesting);

            host.Children.Remove(idleButton);
            await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
            Assert.DoesNotContain(idleButton, window.GetVisualDescendants());
            Assert.False(idleButton.IsTimerEnabledForTesting);

            activeButton.BeginHoldForTesting();
            Assert.True(activeButton.IsTimerEnabledForTesting);
            host.Children.Remove(activeButton);
            await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
            Assert.DoesNotContain(activeButton, window.GetVisualDescendants());
            Assert.False(activeButton.IsHoldingForTesting);
            Assert.False(activeButton.IsTimerEnabledForTesting);

            await CloseShownWindowAndDrainAsync(window);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HoldToCloseButtonKeyboardReleaseStopsSpaceAndEnterHoldTimers()
    {
        await _session.Dispatch(() =>
        {
            var button = new HoldToCloseButton(TimeSpan.FromSeconds(5));

            var spaceDown = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Space };
            button.RaiseEvent(spaceDown);
            Assert.True(spaceDown.Handled);
            Assert.True(button.IsHoldingForTesting);
            Assert.True(button.IsTimerEnabledForTesting);

            var spaceUp = new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Space };
            button.RaiseEvent(spaceUp);
            Assert.True(spaceUp.Handled);
            Assert.False(button.IsHoldingForTesting);
            Assert.False(button.IsTimerEnabledForTesting);

            var enterDown = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter };
            button.RaiseEvent(enterDown);
            Assert.True(enterDown.Handled);
            Assert.True(button.IsTimerEnabledForTesting);

            var ordinaryKeyUp = new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.A };
            button.RaiseEvent(ordinaryKeyUp);
            Assert.False(ordinaryKeyUp.Handled);
            Assert.True(button.IsHoldingForTesting);
            Assert.True(button.IsTimerEnabledForTesting);

            var enterUp = new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Enter };
            button.RaiseEvent(enterUp);
            Assert.True(enterUp.Handled);
            Assert.False(button.IsHoldingForTesting);
            Assert.False(button.IsTimerEnabledForTesting);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HoldToCloseButtonWorkspaceHeaderReplacementStopsEveryRetainedTimer()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            await WaitForRenderHydrationAsync(window);
            var retained = new List<HoldToCloseButton>();

            for (var iteration = 0; iteration < 3; iteration++)
            {
                var current = window.GetVisualDescendants()
                    .OfType<HoldToCloseButton>()
                    .Where(button => AutomationProperties.GetName(button)?.StartsWith("Hold to remove workspace", StringComparison.Ordinal) == true)
                    .ToArray();
                Assert.Equal(2, current.Length);
                Assert.All(current, button => Assert.False(button.IsTimerEnabledForTesting));
                foreach (var button in current)
                {
                    button.BeginHoldForTesting();
                    Assert.True(button.IsTimerEnabledForTesting);
                }

                retained.AddRange(current);
                window.SelectTab(iteration % 2 == 0 ? 1 : 0);
                await WaitForRenderHydrationAsync(window);

                Assert.All(current, button =>
                {
                    Assert.DoesNotContain(button, window.GetVisualDescendants());
                    Assert.False(button.IsHoldingForTesting);
                    Assert.False(button.IsTimerEnabledForTesting);
                });
            }

            Assert.All(retained, button => Assert.False(button.IsTimerEnabledForTesting));
            await CloseShownWindowAndDrainAsync(window);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HoldToCloseButtonPaneToolbarReplacementStopsRetainedTimer()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            await WaitForRenderHydrationAsync(window);
            var pane = window.Tabs[0].Panes[0];
            var original = Assert.IsType<HoldToCloseButton>(pane.CurrentCloseButton);
            Assert.Same(original, pane.Control.ToolbarContent);
            Assert.False(original.IsTimerEnabledForTesting);

            original.BeginHoldForTesting();
            Assert.True(original.IsTimerEnabledForTesting);
            window.SelectTab(1);
            await WaitForRenderHydrationAsync(window);

            Assert.False(original.IsHoldingForTesting);
            Assert.False(original.IsTimerEnabledForTesting);

            window.SelectTab(0);
            await WaitForRenderHydrationAsync(window);
            var replacement = Assert.IsType<HoldToCloseButton>(pane.CurrentCloseButton);
            Assert.NotSame(original, replacement);
            Assert.Same(replacement, pane.Control.ToolbarContent);
            Assert.False(replacement.IsTimerEnabledForTesting);
            Assert.False(original.IsTimerEnabledForTesting);

            await CloseShownWindowAndDrainAsync(window);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HoldToCloseButtonRepeatedAllActiveTransientTurnoverStopsRetainedTimers()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, _) => Task.CompletedTask;
            window.Show();
            await WaitForRenderHydrationAsync(window);
            var source = window.ActiveTab.Panes[0];
            source.RestoredSessionId = "parent-1";
            source.Control.Session = new ZellijTestSession("parent-1");
            Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));
            var retained = new List<HoldToCloseButton>();

            for (var iteration = 1; iteration <= 2; iteration++)
            {
                var childId = $"child-timer-{iteration}";
                var messageId = $"msg-timer-{iteration}";
                var toolId = $"tool-timer-{iteration}";
                var child = new OpenCodeSessionReference(childId, "parent-1", $"Child {iteration}", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), messageId, toolId);
                var running = CreateExactTaskLifecycle(child, "parent-1", messageId, toolId, OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
                window.ObserveChildTaskLifecyclesForTesting(source.Id, running);
                await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => string.Equals(pane.SubagentSessionReference?.SessionId, childId, StringComparison.Ordinal)
                    && pane.IsStarted
                    && pane.CurrentCloseButton is HoldToCloseButton));
                var slot = window.ActiveTab.Panes.Single(pane => string.Equals(pane.SubagentSessionReference?.SessionId, childId, StringComparison.Ordinal));
                var closeButton = Assert.IsType<HoldToCloseButton>(slot.CurrentCloseButton);
                Assert.False(closeButton.IsTimerEnabledForTesting);
                closeButton.BeginHoldForTesting();
                Assert.True(closeButton.IsTimerEnabledForTesting);
                retained.Add(closeButton);

                window.ObserveChildTaskLifecyclesForTesting(source.Id, running with { Status = OpenCodeToolStatus.Completed });
                await WaitUntilAsync(() => !window.ActiveTab.Panes.Contains(slot));
                await WaitForRenderHydrationAsync(window);
                Assert.False(closeButton.IsHoldingForTesting);
                Assert.False(closeButton.IsTimerEnabledForTesting);
            }

            Assert.All(retained, button => Assert.False(button.IsTimerEnabledForTesting));
            await CloseShownWindowAndDrainAsync(window);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HoldToCloseButtonHasAutomationNameDurationAndNormalClickDoesNotClose()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            await WaitForRenderHydrationAsync(window);

            var pane = window.Tabs[0].Panes[0];
            var closeButton = Assert.IsType<HoldToCloseButton>(FindButton(window, "Hold to close sample pane Operator"));

            Assert.Equal(TimeSpan.FromMilliseconds(900), closeButton.HoldDuration);
            Assert.Same(closeButton, pane.Control.ToolbarContent);

            closeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.Contains(pane, window.Tabs[0].Panes);
            Assert.Contains(pane.Control, window.VisibleControls);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HoldToCloseButtonContinuesActiveHoldAfterPointerExitAndCompletesOnce()
    {
        await _session.Dispatch(async () =>
        {
            var completionCount = 0;
            var button = new HoldToCloseButton(TimeSpan.FromMilliseconds(80));
            button.HoldCompleted += (_, _) => completionCount++;

            button.BeginHoldForTesting();
            button.SimulatePointerExitForTesting();

            await WaitUntilAsync(() => completionCount == 1);

            Assert.False(button.IsHoldingForTesting);
            Assert.False(button.IsTimerEnabledForTesting);
            button.CancelHoldForTesting();
            await Task.Delay(120);

            Assert.Equal(1, completionCount);
            Assert.False(button.IsTimerEnabledForTesting);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HoldToCloseButtonReleaseBeforeDurationCancelsHold()
    {
        await _session.Dispatch(async () =>
        {
            var completionCount = 0;
            var button = new HoldToCloseButton(TimeSpan.FromMilliseconds(120));
            button.HoldCompleted += (_, _) => completionCount++;

            button.BeginHoldForTesting();
            Assert.True(button.IsTimerEnabledForTesting);
            await Task.Delay(40);
            button.CancelHoldForTesting();
            await Task.Delay(150);

            Assert.Equal(0, completionCount);
            Assert.False(button.IsHoldingForTesting);
            Assert.False(button.IsTimerEnabledForTesting);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HoldToCloseButtonStartsPointerHoldOnlyForPrimaryInput()
    {
        await _session.Dispatch(() =>
        {
            var button = new HoldToCloseButton(TimeSpan.FromMilliseconds(120));

            Assert.False(button.TryBeginPointerHoldForTesting(isPrimary: false));
            Assert.False(button.IsHoldingForTesting);
            Assert.False(button.IsTimerEnabledForTesting);

            Assert.True(button.TryBeginPointerHoldForTesting(isPrimary: true));
            Assert.True(button.IsHoldingForTesting);
            Assert.True(button.IsTimerEnabledForTesting);

            button.CancelHoldForTesting();
            Assert.False(button.IsHoldingForTesting);
            Assert.False(button.IsTimerEnabledForTesting);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ShutdownStartedPanesAggregatesFailuresAndContinuesToLaterPendingHiddenPanes()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            window.SelectLayout("test2");
            foreach (var pane in window.Tabs.SelectMany(tab => tab.Panes))
            {
                pane.IsStarted = false;
                pane.IsOperationInProgress = false;
            }

            var failingPane = window.Tabs[0].Panes.Single(pane => pane.Id == "a-1");
            var laterPendingPane = window.Tabs[0].Panes.Single(pane => pane.Id == "a-2");
            var hiddenPane = window.Tabs[1].Panes[0];
            var attempts = new List<string>();

            failingPane.ShutdownControlAsync = (_, _) =>
            {
                attempts.Add(failingPane.Id);
                throw new InvalidOperationException("fake close failure");
            };
            laterPendingPane.ShutdownControlAsync = (_, _) =>
            {
                attempts.Add(laterPendingPane.Id);
                return Task.CompletedTask;
            };
            hiddenPane.ShutdownControlAsync = (_, _) =>
            {
                attempts.Add(hiddenPane.Id);
                return Task.CompletedTask;
            };

            failingPane.IsStarted = true;
            laterPendingPane.IsOperationInProgress = true;
            hiddenPane.IsStarted = true;

            Assert.DoesNotContain(hiddenPane.Control, window.GetVisualDescendants().OfType<OpenCodeControl>());

            var ex = await Assert.ThrowsAsync<AggregateException>(() => window.ShutdownStartedPanesAsync(CancellationToken.None));

            Assert.Equal(new[] { "a-1", "a-2", hiddenPane.Id }, attempts);
            var failure = Assert.Single(ex.InnerExceptions);
            Assert.Contains("Operator (a-1)", failure.Message, StringComparison.Ordinal);
            Assert.Contains("fake close failure", failure.InnerException?.Message, StringComparison.Ordinal);
            Assert.True(failingPane.IsStarted);
            Assert.False(laterPendingPane.IsStarted);
            Assert.False(laterPendingPane.IsOperationInProgress);
            Assert.False(hiddenPane.IsStarted);
            Assert.False(hiddenPane.IsOperationInProgress);

            failingPane.IsStarted = false;
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WindowCloseUsesAttachedSessionStateInsteadOfStalePaneCache()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            var messages = new List<ZellijSampleModalMessage>();
            window.ModalDialogForTesting = (_, message) =>
            {
                messages.Add(message);
                return Task.CompletedTask;
            };
            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            window.Closed += (_, _) => closed.TrySetResult();
            window.Show();
            await WaitForDefaultStartupAsync(window);
            await WaitForRenderHydrationAsync(window);
            foreach (var candidate in window.Tabs.SelectMany(tab => tab.Panes))
            {
                candidate.IsStarted = false;
                candidate.IsOperationInProgress = false;
            }

            var pane = window.Tabs[0].Panes[0];
            var session = new ZellijTestSession("session-close-authority");
            session.SetState(OpenCodeSessionState.Running, "Working");
            pane.Control.Session = session;
            pane.IsStarted = true;
            pane.LastKnownSessionState = OpenCodeSessionState.Ready;
            pane.LastKnownSessionStatusText = "Stale ready cache";
            var shutdowns = 0;
            pane.ShutdownControlAsync = (_, _) =>
            {
                shutdowns++;
                return Task.CompletedTask;
            };

            window.Close();
            await WaitUntilAsync(() => messages.Count == 1);

            Assert.True(window.IsVisible);
            Assert.Equal(0, shutdowns);
            Assert.Contains("work is in progress", messages[0].Message, StringComparison.OrdinalIgnoreCase);

            session.SetState(OpenCodeSessionState.Ready, "Ready");
            pane.LastKnownSessionState = OpenCodeSessionState.Running;
            pane.LastKnownSessionStatusText = "Stale running cache";
            window.Close();
            await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));

            Assert.Equal(1, shutdowns);
            Assert.Single(messages);
            Assert.False(pane.IsStarted);
            await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WindowCloseAbsorbsPendingPaneOperationsAndShutsDownStartedHiddenPanes()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.Show();
            await WaitForDefaultStartupAsync(window);
            window.SelectLayout("test2");
            foreach (var pane in window.Tabs.SelectMany(tab => tab.Panes))
            {
                pane.IsStarted = false;
                pane.IsOperationInProgress = false;
            }

            var visibleStartedPane = window.Tabs[0].Panes.Single(pane => pane.Id == "a-1");
            var pendingPane = window.Tabs[0].Panes.Single(pane => pane.Id == "a-2");
            var hiddenPane = window.Tabs[1].Panes[0];
            var untouchedPane = window.Tabs[1].Panes[1];
            var shutdowns = new List<string>();
            var messages = new List<ZellijSampleModalMessage>();
            window.ModalDialogForTesting = (_, message) =>
            {
                messages.Add(message);
                return Task.CompletedTask;
            };

            foreach (var pane in new[] { visibleStartedPane, pendingPane, hiddenPane, untouchedPane })
            {
                pane.ShutdownControlAsync = (_, _) =>
                {
                    shutdowns.Add(pane.Id);
                    return Task.CompletedTask;
                };
            }

            visibleStartedPane.IsStarted = true;
            pendingPane.IsOperationInProgress = true;
            pendingPane.OperationKind = ZellijSamplePaneOperationKind.Starting;
            hiddenPane.IsStarted = true;

            Assert.DoesNotContain(hiddenPane.Control, window.GetVisualDescendants().OfType<OpenCodeControl>());

            window.Close();
            await WaitUntilAsync(() => shutdowns.Contains("a-1") && shutdowns.Contains("a-2") && shutdowns.Contains(hiddenPane.Id));

            Assert.Empty(messages);
            Assert.Contains("a-1", shutdowns);
            Assert.Contains("a-2", shutdowns);
            Assert.Contains(hiddenPane.Id, shutdowns);
            Assert.DoesNotContain(untouchedPane.Id, shutdowns);
            Assert.All(new[] { visibleStartedPane, pendingPane, hiddenPane }, pane =>
            {
                Assert.False(pane.IsStarted);
                Assert.False(pane.IsOperationInProgress);
            });

            return true;
        }, CancellationToken.None);
    }

    private static Button FindButton(Control root, string automationName)
    {
        return FindControl<Button>(root, automationName);
    }

    private static void RaiseSessionNavigationRequested(OpenCodeControl control, OpenCodeSessionReference target, string source = "test", OpenCodeEditablePrompt? seed = null)
    {
        var handler = Assert.IsType<EventHandler<OpenCodeControl.OpenCodeSessionNavigationRequestedEventArgs>>(typeof(OpenCodeControl)
            .GetField("SessionNavigationRequested", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(control));
        handler.Invoke(
            control,
            new OpenCodeControl.OpenCodeSessionNavigationRequestedEventArgs(new OpenCodeSessionNavigationRequest(target, OpenCodeSessionNavigationDirection.Specific, source) { DraftSeed = seed }));
    }

    private static void InvokeWorkspaceMenuItem(Window window, string workspaceTitle, string header)
    {
        var selectButton = FindButton(window, $"Select workspace {workspaceTitle}");
        var item = GetWorkspaceMenuItems(selectButton).Single(menuItem => string.Equals(menuItem.Header as string, header, StringComparison.Ordinal));
        Assert.True(item.IsEnabled, $"Workspace menu item '{header}' for '{workspaceTitle}' must be enabled before invoking it.");
        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
    }

    private static void InvokeWorkspaceIconMenuItem(Window window, string workspaceTitle, string header)
    {
        var selectButton = FindButton(window, $"Select workspace {workspaceTitle}");
        var item = GetWorkspaceIconMenuItems(selectButton).Single(menuItem => string.Equals(menuItem.Header as string, header, StringComparison.Ordinal));
        Assert.True(item.IsEnabled, $"Workspace icon menu item '{header}' for '{workspaceTitle}' must be enabled before invoking it.");
        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
    }

    private static MenuItem[] GetWorkspaceMenuItems(Button workspaceSelectButton)
    {
        var contextMenu = Assert.IsType<ContextMenu>(workspaceSelectButton.ContextMenu);
        return Assert.IsAssignableFrom<IEnumerable<MenuItem>>(contextMenu.ItemsSource).ToArray();
    }

    private static Border FindWorkspaceHeaderItem(Window window, string workspaceTitle)
    {
        return window.GetVisualDescendants()
            .OfType<Border>()
            .Single(border => string.Equals(AutomationProperties.GetName(border), $"Workspace header item {workspaceTitle}", StringComparison.Ordinal));
    }

    private static void AssertWorkspaceHeaderItemHasNoActivityBadge(Border item)
    {
        var content = Assert.IsType<Grid>(item.Child);
        Assert.Equal(2, content.ColumnDefinitions.Count);
        Assert.DoesNotContain(content.Children, child => child is Border border && border.Classes.Contains("zellijActivityBadge"));
        Assert.DoesNotContain(item.GetVisualDescendants().OfType<Border>(), border => border.Classes.Contains("zellijActivityBadge"));
        Assert.DoesNotContain(item.GetVisualDescendants().OfType<Control>(), control => AutomationProperties.GetName(control)?.StartsWith("Workspace activity for ", StringComparison.Ordinal) == true);
        Assert.DoesNotContain(item.GetVisualDescendants().OfType<TextBlock>(), text => IsWorkspaceActivityText(text.Text));
    }

    private static bool IsWorkspaceActivityText(string? text)
    {
        return text?.StartsWith("Session ", StringComparison.Ordinal) == true
            || text?.StartsWith("Working", StringComparison.Ordinal) == true
            || text?.StartsWith("Pending", StringComparison.Ordinal) == true
            || text?.StartsWith("Approval", StringComparison.Ordinal) == true
            || text?.StartsWith("Error", StringComparison.Ordinal) == true;
    }

    private static bool IsEffectivelyVisible(Control control)
    {
        return control.IsVisible
            && control.GetVisualAncestors().OfType<Control>().All(ancestor => ancestor.IsVisible);
    }

    private static ContentPresenter FindTemplatePresenter(Button button)
    {
        return Assert.Single(button.GetVisualDescendants()
            .OfType<ContentPresenter>()
            .Where(presenter => string.Equals(presenter.Name, "PART_ContentPresenter", StringComparison.Ordinal)));
    }

    private static string InvokePermissionDebugClassification(
        OpenCodePermissionDebugInfoParentSourceSnapshot parentSource,
        OpenCodePermissionDebugInfoTaskBindingSnapshot taskBinding,
        OpenCodePermissionDebugInfoEventRefreshStatusSnapshot eventRefreshStatus,
        OpenCodePermissionDebugInfoRequestContext request)
    {
        var method = typeof(MainWindow).GetMethod("ClassifyPermissionDebugInfo", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.NotNull(method);
        return Assert.IsType<string>(method!.Invoke(null, [parentSource, taskBinding, eventRefreshStatus, request]));
    }

    private static MenuItem[] GetWorkspaceIconMenuItems(Button workspaceSelectButton)
    {
        var iconMenu = GetWorkspaceMenuItems(workspaceSelectButton).Single(menuItem => string.Equals(menuItem.Header as string, "Workspace icon", StringComparison.Ordinal));
        return Assert.IsAssignableFrom<IEnumerable<MenuItem>>(iconMenu.ItemsSource).ToArray();
    }

    private static void StubSeededPaneLifecycle(
        MainWindow window,
        bool createVisibleSessions = false,
        Func<ZellijSamplePane, OpenCodeControl, CancellationToken, Task>? startOverride = null)
    {
        window.ModelCatalogLoaderForTesting ??= (_, _) => Task.FromResult(CreateCapabilities(new OpenCodeModelSelection("test-provider", "test-model", "max")));
        foreach (var pane in window.Tabs.SelectMany(tab => tab.Panes))
        {
            StubPaneLifecycle(pane, createVisibleSessions, startOverride);
        }
    }

    private static void StubPaneLifecycle(
        ZellijSamplePane pane,
        bool createVisibleSession = false,
        Func<ZellijSamplePane, OpenCodeControl, CancellationToken, Task>? startOverride = null)
    {
        pane.ResetControlAsync = (_, _) => Task.CompletedTask;
        pane.StartControlAsync = (control, cancellationToken) =>
        {
            if (startOverride is not null)
            {
                return startOverride(pane, control, cancellationToken);
            }

            if (createVisibleSession)
            {
                control.Session = new ZellijTestSession($"fake-{pane.Id}");
            }

            return Task.CompletedTask;
        };
        pane.ShutdownControlAsync = (_, _) => Task.CompletedTask;
    }

    private static void SetControlStartSessionFactoryForTesting(
        OpenCodeControl control,
        Func<OpenCodeRuntimeConfiguration, string?, OpenCodePersistenceOptions, CancellationToken, Task<IOpenCodeSession>> factory)
    {
        var field = typeof(OpenCodeControl).GetField("_startBuiltInSessionAsync", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field.SetValue(control, factory);
    }

    private static void SetControlUnreadDwellIntervalForTesting(OpenCodeControl control, TimeSpan interval)
    {
        var field = typeof(OpenCodeControl).GetField("_unreadOperatorInputClearTimer", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        Assert.IsType<DispatcherTimer>(field!.GetValue(control)).Interval = interval;
    }

    private static void SetClipboardTextSetterForTesting(
        OpenCodeControl control,
        Func<string, CancellationToken, Task> setter)
    {
        var method = typeof(OpenCodeControl).GetMethod("SetClipboardTextSetterForTesting", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        method.Invoke(control, [setter]);
    }

    private static OpenCodeChildTaskLifecycle CreateExactTaskLifecycle(
        OpenCodeSessionReference child,
        string parentSessionId,
        string sourceMessageId,
        string toolCallId,
        OpenCodeToolStatus status,
        DateTimeOffset timestamp)
    {
        return new OpenCodeChildTaskLifecycle(child, parentSessionId, sourceMessageId, toolCallId, status, timestamp)
        {
            Authority = OpenCodeTaskBindingAuthority.ExactLiveOrigin,
            OriginAgent = "general",
            OriginBackground = false,
            InputClassification = OpenCodeTaskInputClassification.Fresh,
        };
    }

    private static OpenCodeMessage CreateAssistantTaskMessage(string messageId, string toolCallId, OpenCodeToolStatus status, string? metadata = null)
    {
        var details = string.IsNullOrWhiteSpace(metadata)
            ? new Dictionary<string, string>()
            : new Dictionary<string, string> { ["metadata"] = metadata };
        return new OpenCodeMessage(
            messageId,
            OpenCodeMessageRole.Assistant,
            DateTimeOffset.UtcNow,
            [new OpenCodeToolMessagePart(toolCallId, "task", status, "Task", null, null) { Details = details }],
            new OpenCodeMessageMetadata(null, null),
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.None);
    }

    private static OpenCodeMessage CreateZellijMessage(string messageId, OpenCodeMessageRole role, string text, bool completed = false)
    {
        return new OpenCodeMessage(
            messageId,
            role,
            DateTimeOffset.UtcNow,
            [new OpenCodeTextMessagePart(text)],
            completed
                ? new OpenCodeMessageMetadata(null, null) { CompletedAt = DateTimeOffset.UtcNow }
                : new OpenCodeMessageMetadata(null, null),
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.None);
    }

    private static OpenCodeSessionBoundTask CreateSessionBoundTask(
        OpenCodeSessionReference childSession,
        string parentSessionId,
        string sourceMessageId,
        string toolCallId,
        OpenCodeToolStatus status = OpenCodeToolStatus.Running,
        DateTimeOffset? timestamp = null)
    {
        return new OpenCodeSessionBoundTask(
            new OpenCodeSessionBoundTaskKey(parentSessionId, sourceMessageId, toolCallId),
            childSession,
            status,
            childSession.Title,
            childSession.Description,
            null,
            null,
            timestamp ?? DateTimeOffset.UtcNow)
        {
            Authority = OpenCodeTaskBindingAuthority.ExactLiveOrigin,
            OriginAgent = "general",
            OriginBackground = false,
            InputClassification = OpenCodeTaskInputClassification.Fresh,
        };
    }

    private static OpenCodeSessionCapabilities CreateCapabilities(OpenCodeModelSelection model, string? agent = null)
    {
        return CreateCapabilities(model, [model], agent);
    }

    private static OpenCodeSessionCapabilities CreateCapabilities(OpenCodeModelSelection currentModel, IReadOnlyList<OpenCodeModelSelection> availableModels, string? agent = null)
    {
        var variants = string.IsNullOrWhiteSpace(currentModel.Variant)
            ? Array.Empty<string>()
            : new[] { currentModel.Variant };
        var agents = string.IsNullOrWhiteSpace(agent)
            ? Array.Empty<OpenCodeAgentOption>()
            : new[] { new OpenCodeAgentOption(agent, null, OpenCodeAgentMode.Primary, IsNative: true, IsHidden: false) };
        return new OpenCodeSessionCapabilities
        {
            ProviderCatalogRouteState = OpenCodeRuntimeRouteSupport.Supported,
            SupportsModelSelection = true,
            SupportsVariantSelection = variants.Length > 0,
            SupportsAgentSelection = agents.Length > 0,
            AvailableModels = availableModels
                .Select(model => new OpenCodeModelOption(
                    model.ProviderId,
                    model.ModelId,
                    model.ModelId,
                    string.IsNullOrWhiteSpace(model.Variant) ? Array.Empty<string>() : new[] { model.Variant },
                    SupportsReasoning: false)
                {
                    ProviderName = model.ProviderId,
                })
                .ToArray(),
            CurrentModel = new OpenCodeModelSelection(currentModel.ProviderId, currentModel.ModelId, currentModel.Variant),
            AvailableVariants = variants,
            CurrentVariant = currentModel.Variant,
            AvailableAgents = agents,
            CurrentAgent = agent,
        };
    }

    private static async Task<ZellijSampleShellState> ReadShellStateAsync(string statePath)
    {
        var state = JsonSerializer.Deserialize<ZellijSampleShellState>(
            await File.ReadAllTextAsync(statePath),
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return Assert.IsType<ZellijSampleShellState>(state);
    }

    private static void RaisePromptSubmitted(OpenCodeControl control, string text)
    {
        var handler = Assert.IsType<EventHandler<string>>(typeof(OpenCodeControl)
            .GetField("PromptSubmitted", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(control));
        handler.Invoke(control, text);
    }

    private static void AssertPaneRuntimePersistence(
        (string? StorageRoot, OpenCodePersistenceOptions PersistenceOptions, OpenCodeRuntimeConfiguration Configuration) pane,
        string expectedStorageRoot)
    {
        Assert.Equal(expectedStorageRoot, pane.StorageRoot);
        Assert.True(pane.PersistenceOptions.Enabled);
        Assert.False(pane.PersistenceOptions.AutosaveEnabled);
        Assert.Equal(1, pane.PersistenceOptions.MaxAutosaveSnapshots);
    }

    private static ZellijSampleShellState CreateSinglePaneState(string workspacePath, bool headersOnLeft)
    {
        return new ZellijSampleShellState(
            ZellijSampleShellState.CurrentSchemaVersion,
            "tab-a",
            WorkspaceHeadersOnLeft: headersOnLeft,
            NextWorkspaceOrdinal: 2,
            [
                new ZellijSampleShellTabState(
                    "tab-a",
                    "Workspace A",
                    workspacePath,
                    "test1",
                    2,
                    new Dictionary<string, string>(),
                    [new ZellijSampleShellPaneState("a-1", "Operator", null, null)]),
            ]);
    }

    private static ZellijSampleShellTabState CreateSinglePaneTabState(string id, string title, string workspacePath, ZellijSampleWorkspaceTargetState? target)
    {
        return new ZellijSampleShellTabState(
            id,
            title,
            workspacePath,
            "test1",
            2,
            new Dictionary<string, string>(),
            [new ZellijSampleShellPaneState($"{id}-1", "Operator", null, null)])
        {
            WorkspaceTarget = target,
        };
    }

    private static Task WaitForDefaultStartupAsync(MainWindow window)
    {
        return WaitUntilAsync(() => window.Tabs
            .SelectMany(tab => tab.Panes)
            .All(pane => !pane.IsOperationInProgress && (pane.IsStarted || pane.StartupFailed)));
    }

    private static IEnumerable<Grid> GetStartupOverlays(Window window)
    {
        return window.GetVisualDescendants()
            .OfType<Grid>()
            .Where(grid => string.Equals(AutomationProperties.GetName(grid), "OpenCode startup overlay", StringComparison.Ordinal));
    }

    private static string[] GetMountedPaneIds(MainWindow window)
    {
        return window.GetVisualDescendants()
            .OfType<OpenCodeControl>()
            .Select(control => window.Tabs.SelectMany(tab => tab.Panes).Single(pane => ReferenceEquals(pane.Control, control)).Id)
            .ToArray();
    }

    private static string FindStackGroupIdContainingPane(ZellijResolvedNode node, string paneId)
    {
        var stackGroupId = TryFindStackGroupIdContainingPane(node, paneId);
        return string.IsNullOrWhiteSpace(stackGroupId)
            ? throw new InvalidOperationException($"Expected arranged layout to contain a stacked pane group for pane '{paneId}'.")
            : stackGroupId;
    }

    private static string? TryFindStackGroupIdContainingPane(ZellijResolvedNode node, string paneId)
    {
        if (!string.IsNullOrWhiteSpace(node.StackGroupId))
        {
            return NodeContainsPane(node, paneId) ? node.StackGroupId : null;
        }

        foreach (var child in node.Children)
        {
            var stackGroupId = TryFindStackGroupIdContainingPane(child, paneId);
            if (!string.IsNullOrWhiteSpace(stackGroupId))
            {
                return stackGroupId;
            }
        }

        return null;
    }

    private static bool NodeContainsPane(ZellijResolvedNode node, string paneId)
    {
        return string.Equals(node.Assignment?.Pane.Id, paneId, StringComparison.Ordinal)
            || node.Children.Any(child => NodeContainsPane(child, paneId));
    }

    private static async Task WaitForRenderHydrationAsync(MainWindow window)
    {
        while (true)
        {
            var generation = window.RenderGenerationForTesting;
            await window.LatestRenderHydrationForTesting.WaitAsync(TimeSpan.FromSeconds(30));
            await WaitUntilAsync(
                () => window.RenderGenerationForTesting != generation
                    || (window.PlaceholderCommittedRenderGenerationForTesting >= generation
                        && window.HydratedRenderGenerationForTesting >= generation),
                TimeSpan.FromSeconds(30));
            if (window.RenderGenerationForTesting != generation)
            {
                continue;
            }

            await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
            if (window.RenderGenerationForTesting == generation
                && window.PlaceholderCommittedRenderGenerationForTesting >= generation
                && window.HydratedRenderGenerationForTesting >= generation)
            {
                return;
            }
        }
    }

    private static async Task CloseShownWindowAndDrainAsync(Window window)
    {
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnClosed(object? sender, EventArgs e) => closed.TrySetResult();

        window.Closed += OnClosed;
        try
        {
            window.Close();
            await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Render);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
        }
        finally
        {
            window.Closed -= OnClosed;
        }
    }

    private static T FindControl<T>(Control root, string automationName)
        where T : Control
    {
        return root.GetVisualDescendants()
            .OfType<T>()
            .Single(control => string.Equals(AutomationProperties.GetName(control), automationName, StringComparison.Ordinal));
    }

    private static T[] FindControls<T>(Control root, string automationName)
        where T : Control
    {
        return root.GetVisualDescendants()
            .OfType<T>()
            .Where(control => string.Equals(AutomationProperties.GetName(control), automationName, StringComparison.Ordinal))
            .ToArray();
    }

    private static ComboBoxItem FindLayoutSelectorItem(ComboBox selector, string layoutName)
    {
        return Assert.IsAssignableFrom<IEnumerable<ComboBoxItem>>(selector.ItemsSource)
            .Single(item => item.Tag is ZellijLayoutOption option && string.Equals(option.Name, layoutName, StringComparison.Ordinal));
    }

    private static void AssertWorkspaceTargetChoices(ComboBox selector)
    {
        var choices = Assert.IsAssignableFrom<IEnumerable<ComboBoxItem>>(selector.ItemsSource)
            .Select(item => Assert.IsType<string>(item.Content))
            .ToArray();
        Assert.Equal(["Windows/local current RID", "Managed Ubuntu WSL"], choices);
        Assert.DoesNotContain(choices, choice => choice.Contains("Manual", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(choices, choice => choice.Contains("external", StringComparison.OrdinalIgnoreCase));
    }

    private static void AssertManagedWslPickerVisibleAndEnabled(Window dialog, string automationName, string expectedDistro, string expectedLinuxPath)
    {
        var picker = FindControl<ManagedWslWorkspacePicker>(dialog, automationName);
        Assert.True(picker.IsVisible);
        Assert.True(picker.ConfigurationEnabled);
        Assert.Equal(expectedDistro, picker.Distro);
        Assert.Equal(expectedLinuxPath, picker.LinuxWorkspacePath);
        Assert.True(FindNamedPickerControl<Button>(picker, "BrowseWslWorkspaceButton").IsEnabled);
        Assert.True(FindNamedPickerControl<Button>(picker, "CheckWslPathButton").IsEnabled);
        Assert.True(FindNamedPickerControl<TextBox>(picker, "WslDistroBox").IsEnabled);
        Assert.True(FindNamedPickerControl<TextBox>(picker, "LinuxWorkspacePathBox").IsEnabled);
    }

    private static T FindNamedPickerControl<T>(ManagedWslWorkspacePicker picker, string name)
        where T : Control
    {
        return picker.GetLogicalDescendants()
            .OfType<T>()
            .Single(control => string.Equals(control.Name, name, StringComparison.Ordinal));
    }

    private static ComboBoxItem FindModelSelectorItem(ComboBox selector, OpenCodeModelSelection selection)
    {
        return Assert.IsAssignableFrom<IEnumerable<ComboBoxItem>>(selector.ItemsSource)
            .Single(item => string.Equals(ReadTagString(item.Tag, "ProviderId"), selection.ProviderId, StringComparison.Ordinal)
                && string.Equals(ReadTagString(item.Tag, "ModelId"), selection.ModelId, StringComparison.Ordinal));
    }

    private static ComboBoxItem FindProviderSelectorItem(ComboBox selector, OpenCodeModelSelection selection)
    {
        return Assert.IsAssignableFrom<IEnumerable<ComboBoxItem>>(selector.ItemsSource)
            .Single(item => string.Equals(ReadTagString(item.Tag, "ProviderId"), selection.ProviderId, StringComparison.Ordinal));
    }

    private static ComboBoxItem FindVariantSelectorItem(ComboBox selector, OpenCodeModelSelection selection)
    {
        return Assert.IsAssignableFrom<IEnumerable<ComboBoxItem>>(selector.ItemsSource)
            .Single(item => string.Equals(ReadTagString(item.Tag, "Variant"), selection.Variant, StringComparison.Ordinal));
    }

    private static void SelectWorkspaceDefaultModel(Window dialog, string workspaceTitle, OpenCodeModelSelection selection)
    {
        var providerSelector = FindControl<ComboBox>(dialog, $"Workspace default provider selector for {workspaceTitle}");
        var modelSelector = FindControl<ComboBox>(dialog, $"Workspace default model selector for {workspaceTitle}");
        var variantSelector = FindControl<ComboBox>(dialog, $"Workspace default variant selector for {workspaceTitle}");
        providerSelector.SelectedItem = FindProviderSelectorItem(providerSelector, selection);
        modelSelector.SelectedItem = FindModelSelectorItem(modelSelector, selection);
        variantSelector.SelectedItem = FindVariantSelectorItem(variantSelector, selection);
    }

    private static string? ReadTagString(object? tag, string propertyName)
    {
        return tag?.GetType().GetProperty(propertyName)?.GetValue(tag) as string;
    }

    private static Point GetTopLeft(Control control, Control relativeTo)
    {
        var point = control.TranslatePoint(new Point(0, 0), relativeTo);
        Assert.NotNull(point);
        return point.Value;
    }

    private static Dictionary<string, Rect> GetWorkspaceHeaderBounds(Window window, Visual relativeTo, params string[] titles)
    {
        return titles.ToDictionary(title => title, title => GetBoundsRelativeTo(FindWorkspaceHeaderItem(window, title), relativeTo));
    }

    private static void AssertStableBounds(IReadOnlyDictionary<string, Rect> expected, IReadOnlyDictionary<string, Rect> actual)
    {
        Assert.Equal(expected.Keys.Order(StringComparer.Ordinal), actual.Keys.Order(StringComparer.Ordinal));
        foreach (var (key, expectedBounds) in expected)
        {
            var actualBounds = actual[key];
            AssertAligned(expectedBounds.X, actualBounds.X);
            AssertAligned(expectedBounds.Y, actualBounds.Y);
            AssertAligned(expectedBounds.Width, actualBounds.Width);
            AssertAligned(expectedBounds.Height, actualBounds.Height);
        }
    }

    private static Rect GetBoundsRelativeTo(Control control, Visual relativeTo)
    {
        var point = control.TranslatePoint(new Point(0, 0), relativeTo);
        Assert.NotNull(point);
        return new Rect(point.Value, control.Bounds.Size);
    }

    private static Point CenterOf(Control control, Visual relativeTo)
    {
        var bounds = GetBoundsRelativeTo(control, relativeTo);
        return bounds.Center;
    }

    private static Point BlankWorkspaceShellPoint(Control shell, Control selectButton, Control closeButton, Visual relativeTo)
    {
        var shellBounds = GetBoundsRelativeTo(shell, relativeTo);
        var selectBounds = GetBoundsRelativeTo(selectButton, relativeTo);
        var closeBounds = GetBoundsRelativeTo(closeButton, relativeTo);
        var candidates = new[]
        {
            new Point(shellBounds.Left + 0.5, shellBounds.Center.Y),
            new Point((selectBounds.Right + closeBounds.Left) / 2, shellBounds.Center.Y),
            new Point(shellBounds.Right - 0.5, shellBounds.Center.Y),
        };
        var found = candidates.Any(candidate => shellBounds.Contains(candidate)
            && !selectBounds.Contains(candidate)
            && !closeBounds.Contains(candidate));
        var point = candidates.FirstOrDefault(candidate => shellBounds.Contains(candidate)
            && !selectBounds.Contains(candidate)
            && !closeBounds.Contains(candidate));
        Assert.True(found, "Workspace shell point must sit inside the workspace shell but outside child buttons.");
        return point;
    }

    private static void AssertBrushColor(IBrush? brush, string expectedColor, string label)
    {
        var solidBrush = Assert.IsAssignableFrom<ISolidColorBrush>(brush);
        Assert.True(
            Color.Parse(expectedColor) == solidBrush.Color,
            $"{label} should be {expectedColor} but was {solidBrush.Color}.");
    }

    private static Color BrushColor(IBrush? brush)
    {
        return Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
    }

    private static void AssertStyleTextContains(string selector, string expectedText)
    {
        var stylesPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "../../../../samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleChrome.Styles.axaml"));
        if (!File.Exists(stylesPath))
        {
            stylesPath = Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory,
                "../../../../../samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleChrome.Styles.axaml"));
        }

        var styles = File.ReadAllText(stylesPath);
        var selectorIndex = styles.IndexOf($"Selector=\"{selector}\"", StringComparison.Ordinal);
        Assert.True(selectorIndex >= 0, $"Missing style selector '{selector}'.");
        var nextStyleIndex = styles.IndexOf("<Style Selector=", selectorIndex + 1, StringComparison.Ordinal);
        var styleText = nextStyleIndex < 0 ? styles[selectorIndex..] : styles[selectorIndex..nextStyleIndex];
        Assert.Contains(expectedText, styleText, StringComparison.Ordinal);
    }

    private static void AssertDescendantOf(Control descendant, Control ancestor)
    {
        Assert.Contains(ancestor, descendant.GetVisualAncestors());
    }

    private static void AssertAligned(double expected, double actual)
    {
        Assert.InRange(Math.Abs(actual - expected), 0, 0.5);
    }

    private static Button[] FindButtons(Window window, string automationName)
    {
        return window.GetVisualDescendants()
            .OfType<Button>()
            .Where(button => string.Equals(AutomationProperties.GetName(button), automationName, StringComparison.Ordinal))
            .ToArray();
    }

    private sealed class FakeManagedWslWorkspacePickerService(
        Func<IReadOnlyList<string>>? discoverDistros = null,
        Func<string, ManagedWslWorkspacePickerValidationResult>? validateDistro = null,
        Func<string, string, ManagedWslWorkspacePickerPathValidationResult>? validatePath = null,
        Func<ManagedWslWorkspacePickerFolderPickResult>? pickFolder = null) : IManagedWslWorkspacePickerService
    {
        public Task<IReadOnlyList<string>> DiscoverUbuntuDistroNamesAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<string>>(discoverDistros?.Invoke() ?? new[] { "Ubuntu" });
        }

        public Task<ManagedWslWorkspacePickerValidationResult> ValidateDistroAsync(string distro, CancellationToken cancellationToken)
        {
            return Task.FromResult(validateDistro?.Invoke(distro) ?? ManagedWslWorkspacePickerValidationResult.Valid());
        }

        public Task<ManagedWslWorkspacePickerPathValidationResult> ValidatePathAsync(string distro, string linuxPath, CancellationToken cancellationToken)
        {
            return Task.FromResult(validatePath?.Invoke(distro, linuxPath) ?? ManagedWslWorkspacePickerPathValidationResult.Valid(linuxPath));
        }

        public Task<string?> ResolveDefaultUserHomePathAsync(string distro, CancellationToken cancellationToken)
        {
            return Task.FromResult<string?>("/home/user");
        }

        public Task<ManagedWslWorkspacePickerFolderPickResult> PickFolderAsync(TopLevel? owner, IReadOnlyList<string> suggestedUncPaths, CancellationToken cancellationToken)
        {
            return Task.FromResult(pickFolder?.Invoke() ?? ManagedWslWorkspacePickerFolderPickResult.Cancelled());
        }
    }

    private sealed class ZellijTestSession(string sessionId, OpenCodeSessionCapabilities? capabilities = null) : IOpenCodeSession, IOpenCodeChildTaskLifecycleSession, IOpenCodeConversationLifecycleSession, IOpenCodeBackgroundActivitySession, IOpenCodePromptSubmissionSession
    {
        public OpenCodeTranscriptInput CaptureTranscriptInput() => new(SessionId, Messages, State, Capabilities) { ChildTasks = ChildTaskLifecycles };
        public string SessionId { get; private set; } = sessionId;
        public string? ExecutionDirectory => null;

        public Task StartNewConversationAsync(CancellationToken cancellationToken = default)
        {
            ReplaceConversation(string.Empty);
            return Task.CompletedTask;
        }

        public void ReplaceConversation(string sessionId)
        {
            SessionId = sessionId;
            Messages = [];
            ToolActivities = [];
            ChildTaskLifecycles = [];
            Capabilities = Capabilities with { ChildSessions = [] };
            RaiseChanged(OpenCodeSessionChangeKind.All);
        }

        public string? Title => null;

        public OpenCodeSessionState State { get; private set; } = OpenCodeSessionState.Ready;

        public string StatusText { get; private set; } = "Ready";

        public bool IsBusy => State != OpenCodeSessionState.Ready;

        public bool CanCancel => false;

        public string? LastError { get; private set; }

        public IReadOnlyList<OpenCodeMessage> Messages { get; private set; } = Array.Empty<OpenCodeMessage>();

        public IReadOnlyList<OpenCodeToolActivity> ToolActivities { get; private set; } = Array.Empty<OpenCodeToolActivity>();

        public IReadOnlyList<OpenCodeChildTaskLifecycle> ChildTaskLifecycles { get; set; } = Array.Empty<OpenCodeChildTaskLifecycle>();

        public IReadOnlyList<OpenCodeBackgroundActivity> BackgroundActivities { get; set; } = [];
        public Task<OpenCodeBackgroundShellOutputPage> ReadBackgroundShellOutputAsync(OpenCodeBackgroundActivity activity, long cursor, int limit, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public OpenCodeApprovalRequest? PendingApproval { get; private set; }

        public OpenCodeQuestionRequest? PendingQuestion { get; set; }

        public OpenCodeSessionCapabilities Capabilities { get; private set; } = capabilities ?? OpenCodeSessionCapabilities.Empty;

        public event EventHandler<OpenCodeSessionChangedEventArgs>? Changed;

        public int ChangedSubscriberCount => Changed?.GetInvocationList().Length ?? 0;

        public OpenCodeApprovalDecision? LastApprovalDecision { get; private set; }

        public int SubmittedPromptCount { get; private set; }
        public OpenCodePromptSubmission? LastPromptSubmission { get; private set; }
        public Exception? DisposeException { get; set; }
        public int QuestionMutationCount { get; private set; }

        public void RaiseChanged(OpenCodeSessionChangeKind kind)
        {
            Changed?.Invoke(this, new OpenCodeSessionChangedEventArgs(kind));
        }

        public void SetMessages(params OpenCodeMessage[] messages)
        {
            Messages = messages;
            ToolActivities = messages
                .SelectMany(message => message.Parts.OfType<OpenCodeToolMessagePart>().Select(part => new OpenCodeToolActivity(
                    part.CallId,
                    part.ToolName,
                    part.Status,
                    part.Title,
                    part.Summary ?? part.ErrorText,
                    message.CreatedAt)))
                .ToArray();
        }

        public void SetCapabilities(OpenCodeSessionCapabilities nextCapabilities)
        {
            Capabilities = nextCapabilities;
        }

        public void SetState(OpenCodeSessionState state, string statusText)
        {
            State = state;
            StatusText = statusText;
            Changed?.Invoke(this, new OpenCodeSessionChangedEventArgs(OpenCodeSessionChangeKind.State));
        }

        public void SetPendingApproval(string requestId)
        {
            PendingApproval = new OpenCodeApprovalRequest(
                requestId,
                SessionId,
                "tool",
                ["*"],
                null,
                null,
                new Dictionary<string, string>());
            State = OpenCodeSessionState.WaitingForApproval;
            StatusText = "Waiting for approval";
            Changed?.Invoke(this, new OpenCodeSessionChangedEventArgs(OpenCodeSessionChangeKind.State | OpenCodeSessionChangeKind.Approval));
        }

        public void SetPendingApprovalRequestOnly(string requestId)
        {
            PendingApproval = new OpenCodeApprovalRequest(
                requestId,
                SessionId,
                "tool",
                ["*"],
                null,
                null,
                new Dictionary<string, string>());
            Changed?.Invoke(this, new OpenCodeSessionChangedEventArgs(OpenCodeSessionChangeKind.Approval));
        }

        public void ClearPendingApprovalRequestOnly()
        {
            PendingApproval = null;
            Changed?.Invoke(this, new OpenCodeSessionChangedEventArgs(OpenCodeSessionChangeKind.Approval));
        }

        public void RaiseError(string message)
        {
            LastError = message;
            State = OpenCodeSessionState.Faulted;
            StatusText = message;
            Changed?.Invoke(this, new OpenCodeSessionChangedEventArgs(OpenCodeSessionChangeKind.State | OpenCodeSessionChangeKind.Error));
        }

        public void AddAssistantMessage(string messageId, string text)
        {
            AddMessage(messageId, OpenCodeMessageRole.Assistant, text);
        }

        public void AddUserMessage(string messageId, string text)
        {
            AddMessage(messageId, OpenCodeMessageRole.User, text);
        }

        public void ClearMessages()
        {
            Messages = Array.Empty<OpenCodeMessage>();
            Changed?.Invoke(this, new OpenCodeSessionChangedEventArgs(OpenCodeSessionChangeKind.Transcript));
        }

        public ValueTask DisposeAsync()
        {
            if (DisposeException is { } error) return ValueTask.FromException(error);
            return ValueTask.CompletedTask;
        }

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SubmitAsync(string text, CancellationToken cancellationToken = default)
        {
            SubmittedPromptCount++;
            return Task.CompletedTask;
        }

        public Task SubmitAsync(OpenCodePromptSubmission submission, CancellationToken cancellationToken = default)
        {
            LastPromptSubmission = submission;
            return SubmitAsync(submission.Text, cancellationToken);
        }

        public Task CancelAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RetryLastTurnAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetModelAsync(OpenCodeModelSelection selection, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RespondToApprovalAsync(OpenCodeApprovalDecision decision, CancellationToken cancellationToken = default)
        {
            LastApprovalDecision = decision;
            PendingApproval = null;
            State = OpenCodeSessionState.Ready;
            StatusText = "Ready";
            Changed?.Invoke(this, new OpenCodeSessionChangedEventArgs(OpenCodeSessionChangeKind.State | OpenCodeSessionChangeKind.Approval));
            return Task.CompletedTask;
        }

        public Task RespondToQuestionAsync(OpenCodeQuestionResponse response, CancellationToken cancellationToken = default)
        {
            QuestionMutationCount++;
            return Task.CompletedTask;
        }

        public Task RejectQuestionAsync(string requestId, CancellationToken cancellationToken = default)
        {
            QuestionMutationCount++;
            return Task.CompletedTask;
        }

        private void AddMessage(string messageId, OpenCodeMessageRole role, string text)
        {
            Messages = Messages
                .Append(new OpenCodeMessage(
                    messageId,
                    role,
                    DateTimeOffset.UtcNow,
                    [new OpenCodeTextMessagePart(text)],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None))
                .ToArray();
            Changed?.Invoke(this, new OpenCodeSessionChangedEventArgs(OpenCodeSessionChangeKind.Transcript));
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition, TimeSpan? timeout = null)
    {
        var deadline = DateTimeOffset.UtcNow.Add(timeout ?? TimeSpan.FromSeconds(5));
        while (!condition())
        {
            if (DateTimeOffset.UtcNow >= deadline)
            {
                throw new TimeoutException("Timed out waiting for SampleHost test condition.");
            }

            await Task.Delay(10);
        }
    }

    private static string GetExistingUserHome()
    {
        var userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert.False(string.IsNullOrWhiteSpace(userHome));
        Assert.True(Directory.Exists(userHome));
        return userHome;
    }
}
