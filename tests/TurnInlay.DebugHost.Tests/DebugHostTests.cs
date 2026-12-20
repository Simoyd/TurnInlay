using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Automation;
using Avalonia.VisualTree;
using TurnInlay.Controls;
using TurnInlay.Core;
using TurnInlay.Runtime;
using TurnInlay.Testing;
using System.ComponentModel;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text.Json;

namespace TurnInlay.DebugHost.Tests;

[Collection(DebugHostHeadlessCollection.Name)]
public sealed class DebugHostTests
{
    private static string ExpectedDebugHostTempDirectoryName => OperatingSystem.IsWindows()
        ? "TurnInlay.DebugHost"
        : "turninlay.debughost";

    private static string ExpectedDebugHostLocatorDirectoryName => OperatingSystem.IsWindows()
        ? "TurnInlay"
        : "turninlay";

    private readonly SharedHeadlessTestSession _session;

    public DebugHostTests(DebugHostHeadlessFixture fixture)
    {
        _session = fixture.Headless;
    }

    [Fact]
    public async Task MainWindowEmbedsOneControlInBlackBoxMode()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new DebugHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false) { AutoStartEnabled = false });
            window.Show();
            await Task.Delay(50);

            Assert.Single(window.GetVisualDescendants().OfType<AgentSessionView>());
            Assert.Null(window.ControlSurface.Session);
            Assert.Equal(AgentSessionViewStartupMode.HostManaged, window.ControlSurface.StartupMode);
            Assert.Same(window.HostBridge, window.ControlSurface.HostBridge);
            Assert.False(window.HostDialogRoutingEnabled);
            Assert.False(window.ControlSurface.RoutePendingRequestsToHostBridge);
            Assert.Contains(window.DebugLogEntries, entry => entry.Contains("debug host initialized; auto-start disabled", StringComparison.Ordinal));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MainWindowUsesSideBySideDebugHostLayoutWithAccessibleControls()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new DebugHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false) { AutoStartEnabled = false });
            window.Show();
            await Task.Delay(50);

            Assert.Equal(1536, window.Width);
            Assert.Equal(832, window.Height);
            Assert.Equal(WindowStartupLocation.CenterScreen, window.WindowStartupLocation);
            Assert.Equal(1120, window.MinWidth);
            Assert.Equal(720, window.MinHeight);
            Assert.Single(window.GetVisualDescendants().OfType<AgentSessionView>());

            var control = window.ControlSurface;
            var controlHost = Assert.IsType<Grid>(control.Parent);
            Assert.Equal(14, controlHost.ColumnSpacing);
            Assert.Equal(0, Grid.GetColumn(control));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Border>(), border => ReferenceEquals(border.Child, control));
            Assert.Equal("Embedded TurnInlay control", AutomationProperties.GetName(control));

            var workspaceBox = window.GetVisualDescendants().OfType<TextBox>().Single(textBox => textBox.Name == "WorkspacePathBox");
            var targetSelector = window.GetVisualDescendants().OfType<ComboBox>().Single(comboBox => comboBox.Name == "TargetSelector");
            var distroBox = window.GetVisualDescendants().OfType<TextBox>().Single(textBox => textBox.Name == "WslDistroBox");
            var linuxWorkspaceBox = window.GetVisualDescendants().OfType<TextBox>().Single(textBox => textBox.Name == "LinuxWorkspacePathBox");
            var storageBox = window.GetVisualDescendants().OfType<TextBox>().Single(textBox => textBox.Name == "StorageRootBox");
            var appendButton = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "AppendVisibleContextButton");
            var remountProbeButton = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "RunRemountProbeButton");
            var copyButton = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "CopyDiagnosticsButton");

            Assert.Equal("Debug host runtime target", AutomationProperties.GetName(targetSelector));
            Assert.Equal("Workspace path", AutomationProperties.GetName(workspaceBox));
            Assert.Equal("Ubuntu WSL distro", AutomationProperties.GetName(distroBox));
            Assert.Equal("Linux workspace path", AutomationProperties.GetName(linuxWorkspaceBox));
            Assert.Equal("Debug host storage root", AutomationProperties.GetName(storageBox));
            Assert.Equal("Append visible context", AutomationProperties.GetName(appendButton));
            Assert.Equal("Run AgentSessionView remount performance probe", AutomationProperties.GetName(remountProbeButton));
            Assert.Equal("Copy redacted diagnostic JSON", AutomationProperties.GetName(copyButton));
            Assert.NotNull(ToolTip.GetTip(workspaceBox));
            Assert.NotNull(ToolTip.GetTip(linuxWorkspaceBox));
            Assert.NotNull(ToolTip.GetTip(appendButton));
            Assert.Equal("Temporarily detach and reattach the existing AgentSessionView to measure remount cost. Use after appending visible context or growing a transcript.", ToolTip.GetTip(remountProbeButton));

            var startupCopy = window.GetVisualDescendants().OfType<TextBlock>().Select(textBlock => textBlock.Text ?? string.Empty).ToArray();
            Assert.Contains(startupCopy, text => text.Contains("app-owned OpenCode sidecar cache", StringComparison.Ordinal));
            Assert.Contains(startupCopy, text => text.Contains("does not use sudo", StringComparison.Ordinal));
            Assert.Contains(startupCopy, text => text.Contains("Provider configuration remains inside the target environment", StringComparison.Ordinal));
            Assert.Contains(startupCopy, text => text.Contains("remove the app-owned TurnInlay cache directory", StringComparison.Ordinal));

            var debugLog = window.GetVisualDescendants().OfType<ListBox>().Single(listBox => listBox.Name == "DebugLogList");
            Assert.Equal("Debug log entries", AutomationProperties.GetName(debugLog));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DebugHostConfigurationMapsManagedUbuntuWslRuntimeTarget()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(() =>
        {
            var window = new MainWindow(new DebugHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false) { AutoStartEnabled = false });
            window.ManagedUbuntuWslEnabled = true;
            window.WslDistro = "Ubuntu-24.04";
            window.LinuxWorkspacePath = "/home/operator/repo/";

            Assert.True(window.TryConfigureControlForStart(out var errorMessage));
            Assert.Null(errorMessage);
            Assert.NotNull(window.ControlSurface.RuntimeConfiguration);
            Assert.Equal("/home/operator/repo", window.ControlSurface.RuntimeConfiguration!.WorkspacePath);
            Assert.Equal(TurnInlayRuntimeAcquisitionKind.ManagedWsl, window.ControlSurface.RuntimeConfiguration.AcquisitionKind);
            Assert.Null(window.ControlSurface.RuntimeConfiguration.ServerEndpoint);
            Assert.Null(window.ControlSurface.RuntimeConfiguration.ServerWorkspacePath);
            Assert.Equal(TurnInlayRuntimeTargetKind.WslDistro, window.ControlSurface.RuntimeConfiguration.ExecutionTarget?.Kind);
            Assert.Equal("Ubuntu-24.04", window.ControlSurface.RuntimeConfiguration.ExecutionTarget?.Authority);
            Assert.Equal("/home/operator/repo", window.ControlSurface.RuntimeConfiguration.ExecutionTarget?.WorkspacePath);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DebugHostConfigurationMapsRuntimeAndAutosavePolicy()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(() =>
        {
            var window = new MainWindow(new DebugHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false) { AutoStartEnabled = false });

            Assert.True(window.TryConfigureControlForStart(out var errorMessage));
            Assert.Null(errorMessage);
            Assert.NotNull(window.ControlSurface.RuntimeConfiguration);
            Assert.Equal(Path.GetFullPath(workspace.Path), window.ControlSurface.RuntimeConfiguration!.WorkspacePath);
            Assert.Equal(new TurnInlayModelSelection("openai", "gpt-5.5", "low"), window.ControlSurface.RuntimeConfiguration.PreferredModel);
            Assert.False(window.ControlSurface.RuntimeConfiguration.CreateSessionOnStart);
            Assert.Null(window.ControlSurface.StorageRoot);
            Assert.False(window.ControlSurface.PersistenceOptions.Enabled);
            Assert.False(window.ControlSurface.PersistenceOptions.AutosaveEnabled);
            Assert.False(window.ControlSurface.RoutePendingRequestsToHostBridge);
            Assert.Null(window.ControlSurface.Session);

            window.AutosaveEnabled = true;

            Assert.True(window.TryConfigureControlForStart(out errorMessage));
            Assert.Null(errorMessage);
            Assert.Equal(Path.GetFullPath(storage.Path), window.ControlSurface.StorageRoot);
            Assert.True(window.ControlSurface.PersistenceOptions.Enabled);
            Assert.True(window.ControlSurface.PersistenceOptions.AutosaveEnabled);
            Assert.Equal(1, window.ControlSurface.PersistenceOptions.MaxAutosaveSnapshots);
            Assert.False(window.ControlSurface.RoutePendingRequestsToHostBridge);
            Assert.Null(window.ControlSurface.Session);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DebugHostConfigurationMapsHostDialogRoutingOnlyWhenOptedIn()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(() =>
        {
            var window = new MainWindow(new DebugHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false) { AutoStartEnabled = false });

            Assert.False(window.HostDialogRoutingEnabled);
            Assert.True(window.TryConfigureControlForStart(out var errorMessage));
            Assert.Null(errorMessage);
            Assert.Same(window.HostBridge, window.ControlSurface.HostBridge);
            Assert.False(window.ControlSurface.RoutePendingRequestsToHostBridge);

            window.HostDialogRoutingEnabled = true;

            Assert.True(window.TryConfigureControlForStart(out errorMessage));
            Assert.Null(errorMessage);
            Assert.Same(window.HostBridge, window.ControlSurface.HostBridge);
            Assert.True(window.ControlSurface.RoutePendingRequestsToHostBridge);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DebugHostAppendsVisibleContextWithoutSubmittingPromptOrEditingComposer()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var visibleSession = new VisibleContextTestSession();
            var window = new VisibleContextTestWindow(new DebugHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false) { AutoStartEnabled = false }, visibleSession);
            window.Show();
            await Task.Delay(50);
            Assert.True(window.TryConfigureControlForStart(out var errorMessage));
            Assert.Null(errorMessage);
            var runtimeConfiguration = window.ControlSurface.RuntimeConfiguration;
            var submitted = false;
            window.ControlSurface.PromptSubmitted += (_, _) => submitted = true;
            window.ContextByteCount = 2_048;

            var appendVisibleContextButton = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "AppendVisibleContextButton");
            appendVisibleContextButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

            await WaitUntilAsync(() => visibleSession.AppendVisibleContextAsyncCallCount == 1, TimeSpan.FromSeconds(2));

            Assert.Same(runtimeConfiguration, window.ControlSurface.RuntimeConfiguration);
            Assert.Same(visibleSession, window.ControlSurface.Session);
            Assert.True(window.ControlSurface.AllowUserInput);
            Assert.False(submitted);
            Assert.Equal("ses-visible-context-test", window.ControlSurface.ActiveSessionId);
            Assert.NotNull(visibleSession.LastVisibleContext);
            Assert.Contains("debug-host generated ASCII context payload", visibleSession.LastVisibleContext!.Text, StringComparison.Ordinal);
            Assert.Equal(2_048, visibleSession.LastVisibleContext.Text.Length);
            Assert.Contains("Debug host generated context", visibleSession.LastVisibleContext.Label, StringComparison.Ordinal);
            var composer = window.ControlSurface.GetVisualDescendants().OfType<TextBox>().Single(textBox => textBox.Name == "ComposerTextBox");
            Assert.True(string.IsNullOrEmpty(composer.Text));
            Assert.Contains(window.DebugLogEntries, entry => entry.Contains("visible context appended: bytes=2048; no assistant run started", StringComparison.Ordinal));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DebugHostReportsUnsupportedVisibleContextWithoutSubmittingPrompt()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var visibleSession = new VisibleContextTestSession(throwUnsupportedOnAppend: true);
            var window = new VisibleContextTestWindow(new DebugHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false) { AutoStartEnabled = false }, visibleSession);
            window.Show();
            await Task.Delay(50);
            Assert.True(window.TryConfigureControlForStart(out var errorMessage));
            Assert.Null(errorMessage);
            var submitted = false;
            window.ControlSurface.PromptSubmitted += (_, _) => submitted = true;
            window.ContextByteCount = 1_024;

            var appendVisibleContextButton = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "AppendVisibleContextButton");
            appendVisibleContextButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

            await WaitUntilAsync(
                () => window.GetVisualDescendants().OfType<TextBlock>().Any(textBlock =>
                    textBlock.Name == "SampleStatusText"
                    && textBlock.Text?.Contains("Visible context history is not supported", StringComparison.Ordinal) == true),
                TimeSpan.FromSeconds(2));

            Assert.False(submitted);
            Assert.Equal(1, visibleSession.AppendVisibleContextAsyncCallCount);
            Assert.Null(visibleSession.LastVisibleContext);
            Assert.Contains(window.DebugLogEntries, entry => entry.Contains("visible context append failed:", StringComparison.Ordinal));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DebugHostVisibleContextDoesNotRestartFromStartedStateAfterAppendFailure()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var visibleSession = new VisibleContextTestSession(throwInvalidNoActiveOnAppend: true);
            var window = new VisibleContextTestWindow(new DebugHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false) { AutoStartEnabled = false }, visibleSession);
            window.Show();
            await Task.Delay(50);
            window.ContextByteCount = 1_024;

            var appendVisibleContextButton = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "AppendVisibleContextButton");
            appendVisibleContextButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => visibleSession.AppendVisibleContextAsyncCallCount == 1, TimeSpan.FromSeconds(2));

            appendVisibleContextButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => visibleSession.AppendVisibleContextAsyncCallCount == 2, TimeSpan.FromSeconds(2));

            Assert.Equal(1, window.StartCount);
            Assert.Contains(window.DebugLogEntries, entry => entry.Contains("visible context append failed: no active session in test", StringComparison.Ordinal));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task VisibleContextCanStartAfterAutoStartFailure()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var session = new VisibleContextTestSession();
            var window = new VisibleContextTestWindow(
                new DebugHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false) { AutoStartEnabled = true },
                session)
            {
                FirstStartError = "startup failed in fixture",
                ContextByteCount = 1_024,
            };
            window.Show();
            var status = window.FindControl<TextBlock>("SampleStatusText")!;
            await WaitUntilAsync(() => status.Text == "Start failed: startup failed in fixture", TimeSpan.FromSeconds(2));

            var append = window.FindControl<Button>("AppendVisibleContextButton")!;
            Assert.True(append.IsEnabled);
            Assert.Equal(1, window.StartCount);
            Assert.Equal(0, session.AppendVisibleContextAsyncCallCount);
            append.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => session.AppendVisibleContextAsyncCallCount == 1, TimeSpan.FromSeconds(2));

            Assert.Equal(2, window.StartCount);
            Assert.Same(session, window.ControlSurface.Session);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DebugHostRemountProbePreservesControlAndSessionAndLogsTiming()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var probeGateEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseProbe = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var session = new RemountProbeTestSession();
            var window = new RemountProbeTestWindow(new DebugHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false) { AutoStartEnabled = false })
            {
                ProbeSchedulingDelay = () =>
                {
                    probeGateEntered.TrySetResult();
                    return releaseProbe.Task;
                },
            };
            window.Show();
            await Task.Delay(50);
            window.ControlSurface.Session = session;
            var control = window.ControlSurface;
            var parent = control.Parent;
            var button = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "RunRemountProbeButton");

            button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await probeGateEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));

            Assert.False(button.IsEnabled);
            Assert.DoesNotContain(control, window.GetVisualDescendants().OfType<AgentSessionView>());

            releaseProbe.SetResult();
            await WaitUntilAsync(
                () => window.DebugLogEntries.Any(entry => entry.Contains("remount probe completed", StringComparison.Ordinal)),
                TimeSpan.FromSeconds(2));

            Assert.Same(control, window.ControlSurface);
            Assert.Same(session, window.ControlSurface.Session);
            Assert.Same(parent, control.Parent);
            Assert.True(button.IsEnabled);
            Assert.Contains(window.DebugLogEntries, entry => entry.Contains("transcriptRows=2", StringComparison.Ordinal));
            Assert.Contains(window.DebugLogEntries, entry => entry.Contains("activeSession=ses-remount-probe-test", StringComparison.Ordinal));
            Assert.Contains(window.DebugLogEntries, entry => entry.Contains("sameControl=True", StringComparison.Ordinal));
            Assert.Contains(window.DebugLogEntries, entry => entry.Contains("sameSession=True", StringComparison.Ordinal));
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block =>
                block.Name == "SampleStatusText"
                && block.Text?.Contains("Remount probe completed", StringComparison.Ordinal) == true);

            window.Close();
            await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DebugHostRemountProbeReattachesControlWhenSchedulingWaitFails()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new RemountProbeTestWindow(new DebugHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false) { AutoStartEnabled = false })
            {
                ProbeSchedulingDelay = () => throw new InvalidOperationException("probe scheduling fault"),
            };
            window.Show();
            await Task.Delay(50);
            var control = window.ControlSurface;
            var parent = control.Parent;
            var button = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "RunRemountProbeButton");

            button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

            await WaitUntilAsync(
                () => window.DebugLogEntries.Any(entry => entry.Contains("remount probe failed: probe scheduling fault", StringComparison.Ordinal)),
                TimeSpan.FromSeconds(2));

            Assert.Same(control, window.ControlSurface);
            Assert.Same(parent, control.Parent);
            Assert.Contains(control, window.GetVisualDescendants().OfType<AgentSessionView>());
            Assert.True(button.IsEnabled);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task BridgeDelegatesExternalOpenWithoutEmbeddingViewerSurface()
    {
        var log = new List<string>();
        TurnInlayExternalOpenRequest? opened = null;
        var bridge = new DebugHostBridge(
            () => null,
            log.Add,
            (request, _) =>
            {
                opened = request;
                return Task.CompletedTask;
            });
        var externalRequest = new TurnInlayExternalOpenRequest(TurnInlayExternalOpenKind.Url, "https://example.test", "Example")
        {
            SourceSurface = "MarkdownLink",
            MessageId = "msg-1",
            MessagePartId = "msg-1:text:0",
        };

        await bridge.OpenExternalAsync(externalRequest);

        Assert.Equal(externalRequest, opened);
        Assert.Contains(log, entry => entry.Contains("bridge external open", StringComparison.Ordinal));
        Assert.Contains(log, entry => entry.Contains("source=MarkdownLink", StringComparison.Ordinal));
        Assert.Contains(log, entry => entry.Contains("part=msg-1:text:0", StringComparison.Ordinal));
    }

    [Fact]
    public async Task BridgeDefaultExternalOpenUsesControlOwnedNormalization()
    {
        var structuredLog = new List<DebugHostDebugLogEntry>();
        var opened = new List<TurnInlayExternalOpenRequest>();
        var bridge = new DebugHostBridge(
            () => null,
            _ => { },
            structuredLog.Add,
            defaultOpenWorkspacePathProvider: () => "/workspace/repo",
            defaultExternalOpenAsync: (request, _) =>
            {
                opened.Add(request);
                return Task.CompletedTask;
            });
        var windowsFile = new TurnInlayExternalOpenRequest(
            TurnInlayExternalOpenKind.File,
            "C:\\Users\\operator\\source\\repos\\chat\\AGENTS.md#L3",
            "AGENTS.md line 3")
        {
            SourceSurface = "MarkdownLink",
            DisplayContext = "C:\\Users\\operator\\source\\repos\\chat\\AGENTS.md#L3",
        };
        var relativeFile = new TurnInlayExternalOpenRequest(
            TurnInlayExternalOpenKind.File,
            "docs/guide.md#L3-L10",
            "Guide")
        {
            SourceSurface = "MarkdownLink",
            DisplayContext = "docs/guide.md#L3-L10",
            ExecutionDirectory = "/workspace/worktree",
        };

        await bridge.OpenExternalAsync(windowsFile);
        await bridge.OpenExternalAsync(relativeFile);

        Assert.Equal(2, opened.Count);
        Assert.Equal("C:\\Users\\operator\\source\\repos\\chat\\AGENTS.md", opened[0].Target);
        Assert.Equal("/workspace/worktree/docs/guide.md", opened[1].Target);
        Assert.Equal(windowsFile.DisplayContext, opened[0].DisplayContext);
        Assert.Contains(structuredLog, entry => entry.Message.Contains("bridge external open: File", StringComparison.Ordinal));
    }

    [Fact]
    public async Task BridgeManagedWslSuppressionPreventsDefaultExternalOpen()
    {
        var opened = new List<TurnInlayExternalOpenRequest>();
        var bridge = new DebugHostBridge(
            () => null,
            _ => { },
            _ => { },
            suppressDefaultShellOpen: _ => true,
            defaultExternalOpenAsync: (request, _) =>
            {
                opened.Add(request);
                return Task.CompletedTask;
            });
        var request = new TurnInlayExternalOpenRequest(TurnInlayExternalOpenKind.File, "/home/user/repo/README.md#L3")
        {
            SourceSurface = "MarkdownLink",
        };

        await bridge.OpenExternalAsync(request);

        Assert.Empty(opened);
    }

    [Fact]
    public void ManagedWslFileExternalOpenSuppressionAppliesOnlyToFileTargets()
    {
        var managedWslConfiguration = new TurnInlayRuntimeConfiguration
        {
            WorkspacePath = "/home/user/repo",
            AcquisitionKind = TurnInlayRuntimeAcquisitionKind.ManagedWsl,
            ExecutionTarget = new TurnInlayRuntimeExecutionTarget(TurnInlayRuntimeTargetKind.WslDistro, "Ubuntu", "/home/user/repo"),
        };
        var localConfiguration = new TurnInlayRuntimeConfiguration
        {
            WorkspacePath = "C:\\Users\\operator\\source\\repos\\chat",
        };
        var linuxFile = new TurnInlayExternalOpenRequest(TurnInlayExternalOpenKind.File, "/home/user/repo/README.md");
        var mountedWindowsFile = new TurnInlayExternalOpenRequest(TurnInlayExternalOpenKind.File, "/mnt/c/source/repo/README.md");
        var url = new TurnInlayExternalOpenRequest(TurnInlayExternalOpenKind.Url, "https://example.test");

        Assert.True(MainWindow.ShouldSuppressDefaultShellOpenForManagedWsl(managedWslConfiguration, linuxFile));
        Assert.False(MainWindow.ShouldSuppressDefaultShellOpenForManagedWsl(managedWslConfiguration, linuxFile with { IsHostLocalRetainedCopy = true }));
        Assert.True(MainWindow.ShouldSuppressDefaultShellOpenForManagedWsl(managedWslConfiguration, mountedWindowsFile));
        Assert.False(MainWindow.ShouldSuppressDefaultShellOpenForManagedWsl(managedWslConfiguration, url));
        Assert.False(MainWindow.ShouldSuppressDefaultShellOpenForManagedWsl(localConfiguration, linuxFile));
        Assert.False(MainWindow.ShouldSuppressDefaultShellOpenForManagedWsl(null, linuxFile));
    }

    [Fact]
    public async Task BridgeStructuredExternalOpenLogRedactsTargetAndDisplayContextForDiagnostics()
    {
        var structuredLog = new List<DebugHostDebugLogEntry>();
        TurnInlayExternalOpenRequest? opened = null;
        const string targetPath = "C:\\Users\\operator\\source\\repos\\chat\\docs\\guide.md";
        const string displayContextPath = "C:\\Users\\operator\\source\\repos\\chat\\docs\\guide.md:12";
        var bridge = new DebugHostBridge(
            () => null,
            _ => { },
            structuredLog.Add,
            (request, _) =>
            {
                opened = request;
                return Task.CompletedTask;
            });
        var externalRequest = new TurnInlayExternalOpenRequest(TurnInlayExternalOpenKind.File, targetPath, "Guide")
        {
            SourceSurface = "ToolDetail",
            SessionId = "session-1",
            DisplayContext = displayContextPath,
        };

        await bridge.OpenExternalAsync(externalRequest);

        Assert.Equal(externalRequest, opened);
        Assert.Single(structuredLog);
        Assert.Contains("bridge external open: File", structuredLog[0].Message, StringComparison.Ordinal);
        Assert.Contains(targetPath, structuredLog[0].Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("source=ToolDetail", structuredLog[0].Message, StringComparison.Ordinal);
        Assert.Contains("session=session-1", structuredLog[0].Message, StringComparison.Ordinal);
        Assert.Contains($"context={displayContextPath}", structuredLog[0].Message, StringComparison.OrdinalIgnoreCase);

        var redacted = MainWindow.RedactDiagnosticLogEntries(structuredLog, null, 300, includePaths: false);

        Assert.DoesNotContain(redacted, entry => entry.Contains(targetPath, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(redacted, entry => entry.Contains(displayContextPath, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(redacted, entry => entry.Contains("bridge external open: File [external-open-target-redacted]", StringComparison.Ordinal));
        Assert.Contains(redacted, entry => entry.Contains("source=ToolDetail", StringComparison.Ordinal));
        Assert.Contains(redacted, entry => entry.Contains("session=session-1", StringComparison.Ordinal));
        Assert.Contains(redacted, entry => entry.Contains("context=[external-open-context-redacted]", StringComparison.Ordinal));
    }

    [Fact]
    public void DiagnosticsStartupFailureLogIncludesEndpointAndWin32Details()
    {
        var exception = new Win32Exception(32, "The process cannot access the file because it is being used by another process.");

        var message = DebugHostDiagnosticsServer.FormatStartupFailure(
            "http://127.0.0.1:49152/",
            "127.0.0.1",
            0,
            49152,
            exception);

        Assert.Contains("attemptedEndpoint=http://127.0.0.1:49152/", message, StringComparison.Ordinal);
        Assert.Contains("prefix=http://127.0.0.1:49152/", message, StringComparison.Ordinal);
        Assert.Contains("bindHost=127.0.0.1", message, StringComparison.Ordinal);
        Assert.Contains("configuredPort=0", message, StringComparison.Ordinal);
        Assert.Contains("selectedPort=49152", message, StringComparison.Ordinal);
        Assert.Contains("exception=Win32Exception", message, StringComparison.Ordinal);
        Assert.Contains("message=The process cannot access the file because it is being used by another process.", message, StringComparison.Ordinal);
        Assert.Contains("hresult=0x", message, StringComparison.Ordinal);
        Assert.Contains("win32ErrorCode=", message, StringComparison.Ordinal);
        Assert.Contains("nativeErrorCode=32", message, StringComparison.Ordinal);
    }

    [Fact]
    public void DiagnosticsAggregateStartupFailureIncludesEveryAttempt()
    {
        var first = new Win32Exception(32, "The process cannot access the file because it is being used by another process.");
        var second = new InvalidOperationException("second attempt failed");

        var message = DebugHostDiagnosticsServer.FormatAggregateStartupFailure(
            51234,
            [
                new DebugHostDiagnosticsStartupFailure("http://127.0.0.1:51234/", 51234, 51234, first),
                new DebugHostDiagnosticsStartupFailure("http://127.0.0.1:49152/", 51234, 49152, second),
            ]);

        Assert.Contains("initialConfiguredPort=51234", message, StringComparison.Ordinal);
        Assert.Contains("attemptCount=2", message, StringComparison.Ordinal);
        Assert.Contains("attempt[0]=attemptedEndpoint=http://127.0.0.1:51234/", message, StringComparison.Ordinal);
        Assert.Contains("selectedPort=51234", message, StringComparison.Ordinal);
        Assert.Contains("nativeErrorCode=32", message, StringComparison.Ordinal);
        Assert.Contains("attempt[1]=attemptedEndpoint=http://127.0.0.1:49152/", message, StringComparison.Ordinal);
        Assert.Contains("selectedPort=49152", message, StringComparison.Ordinal);
        Assert.Contains("exception=InvalidOperationException", message, StringComparison.Ordinal);
        Assert.DoesNotContain("test-token", message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DiagnosticsServerFallsBackFromOccupiedConfiguredPortAndWritesLocator()
    {
        using var locatorDirectory = TemporaryDirectory.Create();
        var locatorPath = Path.Combine(locatorDirectory.Path, "debug-host-diagnostics.json");
        using var blockedPort = StartLoopbackPortBlocker();
        var configuredPort = ((IPEndPoint)blockedPort.LocalEndPoint!).Port;
        var logEntries = new List<string>();
        await using var server = new DebugHostDiagnosticsServer(
            new DebugHostDiagnosticsSettings(true, configuredPort, "test-token"),
            (request, _) => Task.FromResult(CreateDiagnosticSnapshot(request)),
            logEntries.Add,
            locatorPath: locatorPath);

        await server.StartAsync();

        Assert.NotNull(server.Endpoint);
        Assert.NotEqual(configuredPort, server.Endpoint!.Port);
        Assert.Contains(logEntries, entry => entry.Contains("diagnostics HTTP start attempt failed:", StringComparison.Ordinal)
                                             && entry.Contains($"configuredPort={configuredPort}", StringComparison.Ordinal)
                                             && entry.Contains($"selectedPort={configuredPort}", StringComparison.Ordinal));
        Assert.Contains(logEntries, entry => entry.Contains("diagnostics HTTP port fallback used:", StringComparison.Ordinal)
                                             && entry.Contains($"configuredPort={configuredPort}", StringComparison.Ordinal)
                                             && entry.Contains($"selectedPort={server.Endpoint.Port}", StringComparison.Ordinal));
        Assert.Contains(logEntries, entry => entry.Contains($"diagnostics locator written: {locatorPath}", StringComparison.Ordinal));
        Assert.True(File.Exists(locatorPath));

        using (var locator = JsonDocument.Parse(await File.ReadAllTextAsync(locatorPath)))
        {
            var root = locator.RootElement;
            Assert.Equal("turninlay.debug-host-diagnostics.locator.v1", root.GetProperty("schema").GetString());
            Assert.Equal(1, root.GetProperty("version").GetInt32());
            Assert.Equal(Environment.ProcessId, root.GetProperty("processId").GetInt32());
            Assert.Equal(server.Endpoint.ToString(), root.GetProperty("endpoint").GetString());
            Assert.Equal(new Uri(server.Endpoint, "debug/health").ToString(), root.GetProperty("healthUrl").GetString());
            Assert.Equal(new Uri(server.Endpoint, "debug/diagnostic-snapshot").ToString(), root.GetProperty("snapshotUrl").GetString());
            Assert.Equal("provided", root.GetProperty("tokenMode").GetString());
            Assert.Equal("test-token", root.GetProperty("token").GetString());
            Assert.Equal(configuredPort, root.GetProperty("configuredPort").GetInt32());
            Assert.Equal(server.Endpoint.Port, root.GetProperty("selectedPort").GetInt32());
            Assert.True(root.GetProperty("fallbackUsed").GetBoolean());
        }

        using var client = new HttpClient();
        var health = await SendAuthorizedAsync(client, server.Endpoint, "debug/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);

        await server.StopAsync();

        Assert.False(File.Exists(locatorPath));
    }

    [Fact]
    public async Task DebugHostAutoStartsAndRestartAppliesPendingConfiguration()
    {
        using var initialWorkspace = TemporaryDirectory.Create();
        using var restartedWorkspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new StartupTestWindow(new DebugHostSettings(initialWorkspace.Path, storage.Path, AutosaveEnabled: false));
            window.Show();

            await WaitUntilAsync(() => window.StartCount == 1, TimeSpan.FromSeconds(2));

            Assert.Equal(Path.GetFullPath(initialWorkspace.Path), window.ControlSurface.RuntimeConfiguration?.WorkspacePath);
            Assert.Contains(window.DebugLogEntries, entry => entry.Contains("auto-start completed", StringComparison.Ordinal));
            Assert.True(GetTopConfigurationTextBoxes(window).All(textBox => textBox.IsEnabled));

            window.WorkspacePath = restartedWorkspace.Path;
            Assert.Equal(Path.GetFullPath(initialWorkspace.Path), window.ControlSurface.RuntimeConfiguration?.WorkspacePath);

            var restartButton = window.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => Equals(button.Content, "Start / Restart"));
            Assert.NotNull(restartButton);
            Assert.True(restartButton!.IsEnabled);

            restartButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

            await WaitUntilAsync(() => window.StartCount == 2, TimeSpan.FromSeconds(2));

            Assert.Equal(1, window.ResetCount);
            Assert.Equal(Path.GetFullPath(restartedWorkspace.Path), window.ControlSurface.RuntimeConfiguration?.WorkspacePath);
            Assert.True(GetTopConfigurationTextBoxes(window).All(textBox => textBox.IsEnabled));
            Assert.Contains(window.DebugLogEntries, entry => entry.Contains("control restart completed", StringComparison.Ordinal));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HostOwnedNavigationUsesExistingSessionResetRestartAndSingleControl()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new NavigationTestWindow(new DebugHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false) { AutoStartEnabled = false });
            window.Show();
            await Task.Delay(50);
            SetNonPublicField(window, "_activeSessionId", "ses-parent");
            var parentDraft = new TurnInlayEditablePrompt("parent 😀 @same", [new TurnInlayPromptSkillPart("parent-skill", new("@same", 10, 15))]);
            var seed = new TurnInlayEditablePrompt("restored 😀", [new TurnInlayPromptFilePart("data:text/plain;base64,Y2FwdHVyZWQ=", "text/plain", "captured.txt") { SourceUri = "file:///original.txt" }]);
            window.ControlSurface.SetDraft(parentDraft);
            var remountProbeButton = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "RunRemountProbeButton");
            var firstNavigationEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseFirstNavigation = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            window.StartNavigationGate = firstNavigationEntered;
            window.ReleaseStartNavigation = releaseFirstNavigation;
            InvokeSessionNavigationRequested(
                window.ControlSurface,
                new TurnInlaySessionNavigationRequest(
                    new TurnInlaySessionReference("ses-child", "ses-parent", "Child", null, null, null, null, null),
                    TurnInlaySessionNavigationDirection.Specific,
                    "Fork") { DraftSeed = seed });

            await firstNavigationEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));
            Assert.False(remountProbeButton.IsEnabled);
            releaseFirstNavigation.SetResult();
            await WaitUntilAsync(
                () => window.DebugLogEntries.Any(entry => entry.Contains("opened existing session: ses-child", StringComparison.Ordinal)),
                TimeSpan.FromSeconds(2));

            Assert.Equal(1, window.ResetNavigationCount);
            Assert.True(TurnInlayEditablePrompts.Equal(seed, window.ControlSurface.GetDraft()));
            Assert.Equal("ses-child", window.ControlSurface.RuntimeConfiguration?.ExistingSessionId);
            Assert.Single(window.GetVisualDescendants().OfType<AgentSessionView>());
            Assert.Contains(window.DebugLogEntries, entry => entry.Contains("navigation requested: Specific ses-child", StringComparison.Ordinal));
            Assert.Contains(window.DebugLogEntries, entry => entry.Contains("opened existing session: ses-child", StringComparison.Ordinal));
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.Text?.Contains("back stack 1", StringComparison.Ordinal) == true);
            Assert.True(remountProbeButton.IsEnabled);

            var backButton = window.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => Equals(button.Content, "Back"));
            Assert.NotNull(backButton);
            Assert.True(backButton!.IsEnabled);
            var secondNavigationEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseSecondNavigation = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            window.StartNavigationGate = secondNavigationEntered;
            window.ReleaseStartNavigation = releaseSecondNavigation;
            backButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

            await secondNavigationEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));
            Assert.False(remountProbeButton.IsEnabled);
            releaseSecondNavigation.SetResult();
            await WaitUntilAsync(
                () => window.DebugLogEntries.Any(entry => entry.Contains("opened existing session: ses-parent", StringComparison.Ordinal)),
                TimeSpan.FromSeconds(2));
            Assert.Equal(2, window.ResetNavigationCount);
            Assert.True(TurnInlayEditablePrompts.Equal(parentDraft, window.ControlSurface.GetDraft()));
            Assert.Equal("ses-parent", window.ControlSurface.RuntimeConfiguration?.ExistingSessionId);
            Assert.Contains(window.DebugLogEntries, entry => entry.Contains("opened existing session: ses-parent", StringComparison.Ordinal));
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.Text?.Contains("back stack 0", StringComparison.Ordinal) == true);
            Assert.True(remountProbeButton.IsEnabled);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MainWindowCloseRunsDeterministicControlShutdown()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new ShutdownTestWindow(new DebugHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false) { AutoStartEnabled = false });
            window.Show();
            await Task.Delay(50);

            window.Close();

            await WaitUntilAsync(() => window.ShutdownCount == 1, TimeSpan.FromSeconds(2));
            Assert.Contains(window.DebugLogEntries, entry => entry.Contains("host close requested; shutting down control", StringComparison.Ordinal));
            Assert.Contains(window.DebugLogEntries, entry => entry.Contains("host close shutdown completed", StringComparison.Ordinal));
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public void SettingsParserAcceptsWorkspaceStorageAndAutosaveFlags()
    {
        var settings = DebugHostSettings.FromArgs(new[]
        {
            "--workspace",
            "C:\\repo",
            "--storage-root",
            "C:\\temp\\opencode-sample",
            "--autosave",
            "true",
        });

        Assert.Equal("C:\\repo", settings.WorkspacePath);
        Assert.Equal("C:\\temp\\opencode-sample", settings.StorageRoot);
        Assert.True(settings.AutosaveEnabled);
        Assert.True(settings.AutoStartEnabled);

        var positional = DebugHostSettings.FromArgs(["C:\\positional-repo"]);
        Assert.Equal("C:\\positional-repo", positional.WorkspacePath);
        Assert.True(positional.AutoStartEnabled);
    }

    [Fact]
    public void DiagnosticsSettingsAreDisabledByDefaultAndParseHttpFlags()
    {
        var defaults = DebugHostSettings.CreateDefault();
        Assert.False(defaults.Diagnostics.HttpEnabled);
        Assert.Equal(0, defaults.Diagnostics.Port);
        Assert.Null(defaults.Diagnostics.Token);
        Assert.Equal(
            Path.Combine(Path.GetTempPath(), ExpectedDebugHostLocatorDirectoryName, "debug-host-diagnostics.json"),
            DebugHostDiagnosticsServer.GetLocatorPath());

        var settings = DebugHostSettings.FromArgs(new[]
        {
            "--diagnostics-http",
            "true",
            "--diagnostics-port",
            "51234",
            "--diagnostics-token",
            "test-token",
        });

        Assert.True(settings.Diagnostics.HttpEnabled);
        Assert.Equal(51234, settings.Diagnostics.Port);
        Assert.Equal("test-token", settings.Diagnostics.Token);
    }

    [Fact]
    public async Task DiagnosticsServerRequiresBearerTokenAndRejectsMutatingMethods()
    {
        using var locatorDirectory = TemporaryDirectory.Create();
        await using var server = new DebugHostDiagnosticsServer(
            new DebugHostDiagnosticsSettings(true, 0, "test-token"),
            (request, _) => Task.FromResult(CreateDiagnosticSnapshot(request)),
            _ => { },
            locatorPath: Path.Combine(locatorDirectory.Path, "debug-host-diagnostics.json"));
        await server.StartAsync();
        using var client = new HttpClient();

        var unauthorized = await client.GetAsync(new Uri(server.Endpoint!, "debug/health"));
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);

        var post = new HttpRequestMessage(HttpMethod.Post, new Uri(server.Endpoint!, "debug/health"));
        post.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "test-token");
        var methodRejected = await client.SendAsync(post);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, methodRejected.StatusCode);

        var get = new HttpRequestMessage(HttpMethod.Get, new Uri(server.Endpoint!, "debug/health"));
        get.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "test-token");
        var ok = await client.SendAsync(get);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        using var body = JsonDocument.Parse(await ok.Content.ReadAsStringAsync());
        Assert.True(body.RootElement.GetProperty("readOnly").GetBoolean());
        Assert.Equal("TurnInlay.DebugHost.Diagnostics", body.RootElement.GetProperty("service").GetString());
    }

    [Fact]
    public async Task DiagnosticsServerHardDisablesRawPayloadQueryOption()
    {
        using var locatorDirectory = TemporaryDirectory.Create();
        DebugHostDiagnosticsRequest? capturedRequest = null;
        await using var server = new DebugHostDiagnosticsServer(
            new DebugHostDiagnosticsSettings(true, 0, "test-token"),
            (request, _) =>
            {
                capturedRequest = request;
                return Task.FromResult(CreateDiagnosticSnapshot(request));
            },
            _ => { },
            locatorPath: Path.Combine(locatorDirectory.Path, "debug-host-diagnostics.json"));
        await server.StartAsync();
        using var client = new HttpClient();

        var response = await SendAuthorizedAsync(client, server.Endpoint!, "debug/diagnostic-snapshot?includeRawPayload=true");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(capturedRequest);
        Assert.False(capturedRequest!.IncludeRawPayload);
        Assert.False(capturedRequest.ToControlOptions().IncludeRawPayload);
    }

    [Fact]
    public async Task DiagnosticsSnapshotRedactsTextPathsAndToolInputsByDefault()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var diagnosticSession = new DiagnosticTestSession();
            var window = new DiagnosticTestWindow(new DebugHostSettings(workspace.Path, storage.Path, AutosaveEnabled: true) { AutoStartEnabled = false }, diagnosticSession);
            window.Show();
            await Task.Delay(50);
            Assert.True(window.TryConfigureControlForStart(out var errorMessage));
            Assert.Null(errorMessage);
            await window.StartControlForDiagnosticsAsync();

            var snapshot = await window.CaptureDiagnosticsAsync(new DebugHostDiagnosticsRequest(
                "/debug/diagnostic-snapshot",
                IncludeText: false,
                MaxTextChars: 240,
                IncludeToolInputs: false,
                IncludePaths: false,
                IncludeRawPayload: false,
                HistoryLimit: 200,
                DebugLogLimit: 100), CancellationToken.None);

            Assert.Null(snapshot.DebugHost.WorkspacePath);
            Assert.True(snapshot.DebugHost.WorkspacePathRedacted);
            Assert.Null(snapshot.DebugHost.StorageRoot);
            Assert.Null(snapshot.Control.Messages[0].Parts[0].Text!.Preview);
            Assert.Equal("disabled", snapshot.Control.Messages[0].Parts[0].Text!.Hash);
            Assert.Null(snapshot.Control.Messages[0].Parts[1].FileTarget);
            Assert.Equal("tool-call", snapshot.Control.Messages[1].Parts[0].ToolCallId);
            Assert.True(snapshot.Control.Messages[1].Parts[0].HasToolInput);
            Assert.Null(snapshot.Control.Messages[1].Parts[0].ToolInput);

            var pathSnapshot = await window.CaptureDiagnosticsAsync(new DebugHostDiagnosticsRequest(
                "/debug/diagnostic-snapshot",
                IncludeText: false,
                MaxTextChars: 240,
                IncludeToolInputs: false,
                IncludePaths: true,
                IncludeRawPayload: false,
                HistoryLimit: 200,
                DebugLogLimit: 100), CancellationToken.None);

            Assert.Equal(workspace.Path, pathSnapshot.DebugHost.WorkspacePath);
            Assert.False(pathSnapshot.DebugHost.WorkspacePathRedacted);
            Assert.Equal(storage.Path, pathSnapshot.DebugHost.StorageRoot);
            Assert.Equal("C:\\repo\\secret.txt", pathSnapshot.Control.Messages[0].Parts[1].FileTarget);
            Assert.Null(pathSnapshot.Control.Messages[0].Parts[0].Text!.Preview);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public void DiagnosticsLogExportRedactsBearerToken()
    {
        var entries = MainWindow.RedactDiagnosticLogEntries(
        [
            "diagnostics HTTP enabled at http://127.0.0.1:5000/; bearer token: secret-token",
            "diagnostics example: Invoke-WebRequest -Headers @{Authorization='Bearer secret-token'} 'http://127.0.0.1:5000/debug/diagnostic-snapshot'",
            "other entry",
        ], "secret-token", 300);

        Assert.DoesNotContain(entries, entry => entry.Contains("secret-token", StringComparison.Ordinal));
        Assert.Contains(entries, entry => entry.Contains("[diagnostics-token-redacted]", StringComparison.Ordinal));
        Assert.Contains("other entry", entries);
    }

    [Fact]
    public void DiagnosticsLogExportRedactsStructuredPathFieldsWhenPathInclusionIsDisabled()
    {
        const string workspacePath = "C:\\Users\\operator\\source\\repos\\chat";
        const string storagePath = "C:\\Users\\operator\\AppData\\Local\\TurnInlay\\storage";
        const string externalPath = "C:\\Users\\operator\\source\\repos\\chat\\README.md";
        const string bridgeExternalPath = "C:\\Users\\operator\\source\\repos\\chat\\docs\\guide.md";
        const string externalDisplayContext = "C:\\Users\\operator\\source\\repos\\chat\\README.md:4";
        const string bridgeDisplayContext = "C:\\Users\\operator\\source\\repos\\chat\\docs\\guide.md:9";

        var entries = MainWindow.RedactDiagnosticLogEntries(
        [
            DebugHostDebugLogEntry.CreatePathEntry($"start initializing control for workspace '{workspacePath}' with model 'openai/gpt-5.5 (low)'", workspacePath),
            DebugHostDebugLogEntry.Create($"diagnostics storage root: {storagePath}; bearer token: secret-token"),
            DebugHostDebugLogEntry.CreateExternalOpenEntry(
                "external open requested",
                new TurnInlayExternalOpenRequest(TurnInlayExternalOpenKind.File, externalPath)
                {
                    SourceSurface = "TranscriptLink",
                    SessionId = "session-1",
                    DisplayContext = externalDisplayContext,
                },
                "; hostBridge=False"),
            DebugHostDebugLogEntry.CreateExternalOpenEntry(
                "bridge external open",
                new TurnInlayExternalOpenRequest(TurnInlayExternalOpenKind.File, bridgeExternalPath)
                {
                    SourceSurface = "sample",
                    SessionId = "session-1",
                    DisplayContext = bridgeDisplayContext,
                }),
        ],
        "secret-token",
        300,
        includePaths: false,
        workspacePath,
        storagePath);

        Assert.DoesNotContain(entries, entry => entry.Contains("secret-token", StringComparison.Ordinal));
        Assert.DoesNotContain(entries, entry => entry.Contains(workspacePath, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(entries, entry => entry.Contains(storagePath, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(entries, entry => entry.Contains(externalPath, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(entries, entry => entry.Contains(bridgeExternalPath, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(entries, entry => entry.Contains(externalDisplayContext, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(entries, entry => entry.Contains(bridgeDisplayContext, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(entries, entry => entry.Contains("[path-redacted]", StringComparison.Ordinal));
        Assert.Contains(entries, entry => entry.Contains("[external-open-target-redacted]", StringComparison.Ordinal));
        Assert.Contains(entries, entry => entry.Contains("[external-open-context-redacted]", StringComparison.Ordinal));
        Assert.Contains(entries, entry => entry.Contains("external open requested: File [external-open-target-redacted]", StringComparison.Ordinal));
        Assert.Contains(entries, entry => entry.Contains("source=TranscriptLink", StringComparison.Ordinal));
        Assert.Contains(entries, entry => entry.Contains("bridge external open: File [external-open-target-redacted] (source=sample, session=session-1, context=[external-open-context-redacted])", StringComparison.Ordinal));
    }

    [Fact]
    public void DiagnosticsLogExportPreservesStructuredPathFieldsWhenPathInclusionIsEnabledButRedactsToken()
    {
        const string workspacePath = "C:\\Users\\operator\\source\\repos\\chat";
        const string storagePath = "C:\\Users\\operator\\AppData\\Local\\TurnInlay\\storage";
        const string externalPath = "C:\\Users\\operator\\source\\repos\\chat\\README.md";
        const string externalDisplayContext = "C:\\Users\\operator\\source\\repos\\chat\\README.md:4";

        var entries = MainWindow.RedactDiagnosticLogEntries(
        [
            DebugHostDebugLogEntry.CreatePathEntry($"start initializing control for workspace '{workspacePath}' with model 'openai/gpt-5.5 (low)'", workspacePath),
            DebugHostDebugLogEntry.Create($"diagnostics storage root: {storagePath}; bearer token: secret-token"),
            DebugHostDebugLogEntry.CreateExternalOpenEntry(
                "external open requested",
                new TurnInlayExternalOpenRequest(TurnInlayExternalOpenKind.File, externalPath)
                {
                    SourceSurface = "TranscriptLink",
                    SessionId = "session-1",
                    DisplayContext = externalDisplayContext,
                },
                "; hostBridge=True"),
        ],
        "secret-token",
        300,
        includePaths: true,
        workspacePath,
        storagePath);

        Assert.DoesNotContain(entries, entry => entry.Contains("secret-token", StringComparison.Ordinal));
        Assert.Contains(entries, entry => entry.Contains("[diagnostics-token-redacted]", StringComparison.Ordinal));
        Assert.Contains(entries, entry => entry.Contains(workspacePath, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(entries, entry => entry.Contains(storagePath, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(entries, entry => entry.Contains(externalPath, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(entries, entry => entry.Contains(externalDisplayContext, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(entries, entry => entry.Contains("[path-redacted]", StringComparison.Ordinal));
        Assert.DoesNotContain(entries, entry => entry.Contains("[external-open-target-redacted]", StringComparison.Ordinal));
        Assert.DoesNotContain(entries, entry => entry.Contains("[external-open-context-redacted]", StringComparison.Ordinal));
    }

    [Fact]
    public void DefaultSettingsUseUserHomeWithoutAutoStart()
    {
        var settings = DebugHostSettings.CreateDefault();
        var userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        Assert.False(string.IsNullOrWhiteSpace(userHome));
        Assert.Equal(userHome, settings.WorkspacePath);
        Assert.Equal(Path.Combine(Path.GetTempPath(), ExpectedDebugHostTempDirectoryName), settings.StorageRoot);
        Assert.Equal(new TurnInlayModelSelection("openai", "gpt-5.5", "low"), settings.PreferredModel);
        Assert.False(settings.AutoStartEnabled);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        private TemporaryDirectory(string path)
        {
            Path = path;
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public static TemporaryDirectory Create()
        {
            return new TemporaryDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "TurnInlay.DebugHost.Tests", Guid.NewGuid().ToString("N")));
        }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }

    private sealed class NavigationTestWindow : MainWindow
    {
        public NavigationTestWindow(DebugHostSettings settings)
            : base(settings)
        {
        }

        public int ResetNavigationCount { get; private set; }

        public TaskCompletionSource? StartNavigationGate { get; set; }

        public TaskCompletionSource? ReleaseStartNavigation { get; set; }

        protected override Task ResetControlAsync()
        {
            ResetNavigationCount++;
            return Task.CompletedTask;
        }

        protected override async Task StartControlAsync()
        {
            StartNavigationGate?.TrySetResult();
            if (ReleaseStartNavigation is { } release)
            {
                await release.Task;
            }
        }
    }

    private sealed class StartupTestWindow : MainWindow
    {
        public StartupTestWindow(DebugHostSettings settings)
            : base(settings)
        {
        }

        public int ResetCount { get; private set; }

        public int StartCount { get; private set; }

        protected override Task ResetControlAsync()
        {
            ResetCount++;
            return Task.CompletedTask;
        }

        protected override Task StartControlAsync()
        {
            StartCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class ShutdownTestWindow : MainWindow
    {
        public ShutdownTestWindow(DebugHostSettings settings)
            : base(settings)
        {
        }

        public int ShutdownCount { get; private set; }

        protected override Task ShutdownControlAsync()
        {
            ShutdownCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class RemountProbeTestWindow : MainWindow
    {
        public RemountProbeTestWindow(DebugHostSettings settings)
            : base(settings)
        {
        }

        public Func<Task>? ProbeSchedulingDelay { get; set; }

        protected override Task WaitForRemountProbeSchedulingAsync()
        {
            return ProbeSchedulingDelay?.Invoke() ?? base.WaitForRemountProbeSchedulingAsync();
        }
    }

    private sealed class VisibleContextTestWindow : MainWindow
    {
        private readonly VisibleContextTestSession _session;

        public VisibleContextTestWindow(DebugHostSettings settings, VisibleContextTestSession session)
            : base(settings)
        {
            _session = session;
        }

        public int StartCount { get; private set; }

        public string? FirstStartError { get; init; }

        protected override Task StartControlAsync()
        {
            StartCount++;
            if (StartCount == 1 && FirstStartError is { } errorMessage)
            {
                throw new InvalidOperationException(errorMessage);
            }

            ControlSurface.Session = _session;
            return Task.CompletedTask;
        }
    }

    private sealed class VisibleContextTestSession : ITurnInlaySession, ITurnInlayVisibleContextSession
    {
        public TurnInlayTranscriptInput CaptureTranscriptInput() => new(SessionId, Messages, State, Capabilities);
        private readonly bool _throwUnsupportedOnAppend;
        private readonly bool _throwInvalidNoActiveOnAppend;

        public VisibleContextTestSession(bool throwUnsupportedOnAppend = false, bool throwInvalidNoActiveOnAppend = false)
        {
            _throwUnsupportedOnAppend = throwUnsupportedOnAppend;
            _throwInvalidNoActiveOnAppend = throwInvalidNoActiveOnAppend;
        }

        public string SessionId { get; } = "ses-visible-context-test";
        public string? ExecutionDirectory => null;

        public string? Title => null;

        public TurnInlaySessionState State { get; } = TurnInlaySessionState.Ready;

        public string StatusText { get; } = "Ready";

        public bool IsBusy => false;

        public bool CanCancel => false;

        public string? LastError => null;

        public IReadOnlyList<TurnInlayMessage> Messages { get; } = Array.Empty<TurnInlayMessage>();

        public IReadOnlyList<TurnInlayToolActivity> ToolActivities { get; } = Array.Empty<TurnInlayToolActivity>();

        public TurnInlayApprovalRequest? PendingApproval => null;

        public TurnInlayQuestionRequest? PendingQuestion => null;

        public TurnInlaySessionCapabilities Capabilities { get; } = new() { SupportsVisibleContextHistory = true };

        public TurnInlayVisibleContext? LastVisibleContext { get; private set; }

        public int AppendVisibleContextAsyncCallCount { get; private set; }

        public event EventHandler<TurnInlaySessionChangedEventArgs>? Changed;

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task AppendVisibleContextAsync(TurnInlayVisibleContext context, CancellationToken cancellationToken = default)
        {
            AppendVisibleContextAsyncCallCount++;
            if (_throwUnsupportedOnAppend)
            {
                throw new NotSupportedException("The active OpenCode runtime does not expose visible context history append.");
            }

            if (_throwInvalidNoActiveOnAppend)
            {
                throw new InvalidOperationException("no active session in test");
            }

            LastVisibleContext = context;
            Changed?.Invoke(this, new TurnInlaySessionChangedEventArgs(TurnInlaySessionChangeKind.Transcript));
            return Task.CompletedTask;
        }

        public Task SubmitAsync(string text, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task CancelAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RetryLastTurnAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetModelAsync(TurnInlayModelSelection selection, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RespondToApprovalAsync(TurnInlayApprovalDecision decision, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RespondToQuestionAsync(TurnInlayQuestionResponse response, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RejectQuestionAsync(string requestId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class RemountProbeTestSession : ITurnInlaySession
    {
        public TurnInlayTranscriptInput CaptureTranscriptInput() => new(SessionId, Messages, State, Capabilities);
        private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

        public string SessionId { get; } = "ses-remount-probe-test";
        public string? ExecutionDirectory => null;

        public string? Title => "Remount probe";

        public TurnInlaySessionState State { get; } = TurnInlaySessionState.Ready;

        public string StatusText { get; } = "Ready";

        public bool IsBusy => false;

        public bool CanCancel => false;

        public string? LastError => null;

        public IReadOnlyList<TurnInlayMessage> Messages { get; } =
        [
            new TurnInlayMessage("msg-remount-user", TurnInlayMessageRole.User, Now, [new TurnInlayTextMessagePart("probe prompt")], new TurnInlayMessageMetadata(null, null), Array.Empty<TurnInlayDiagnosticItem>(), TurnInlayMessageActionAvailability.None),
            new TurnInlayMessage("msg-remount-assistant", TurnInlayMessageRole.Assistant, Now.AddSeconds(1), [new TurnInlayTextMessagePart("probe answer")], new TurnInlayMessageMetadata(null, null), Array.Empty<TurnInlayDiagnosticItem>(), TurnInlayMessageActionAvailability.None),
        ];

        public IReadOnlyList<TurnInlayToolActivity> ToolActivities { get; } = Array.Empty<TurnInlayToolActivity>();

        public TurnInlayApprovalRequest? PendingApproval => null;

        public TurnInlayQuestionRequest? PendingQuestion => null;

        public TurnInlaySessionCapabilities Capabilities { get; } = new();

        public event EventHandler<TurnInlaySessionChangedEventArgs>? Changed
        {
            add { }
            remove { }
        }

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SubmitAsync(string text, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task CancelAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RetryLastTurnAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetModelAsync(TurnInlayModelSelection selection, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RespondToApprovalAsync(TurnInlayApprovalDecision decision, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RespondToQuestionAsync(TurnInlayQuestionResponse response, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RejectQuestionAsync(string requestId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class DiagnosticTestWindow : MainWindow
    {
        private readonly DiagnosticTestSession _session;

        public DiagnosticTestWindow(DebugHostSettings settings, DiagnosticTestSession session)
            : base(settings)
        {
            _session = session;
        }

        public Task StartControlForDiagnosticsAsync()
        {
            return StartControlAsync();
        }

        protected override Task StartControlAsync()
        {
            ControlSurface.Session = _session;
            return Task.CompletedTask;
        }
    }

    private sealed class DiagnosticTestSession : ITurnInlaySession, ITurnInlayTranscriptHistorySession
    {
        public TurnInlayTranscriptInput CaptureTranscriptInput() => new(SessionId, Messages, State, Capabilities)
        { Baseline = TranscriptBaseline, SelectedRegion = SelectedCompactionRegion, RetiredOwnerIds = PhysicallyRetiredTranscriptOwnerIds };
        private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

        public string SessionId { get; } = "ses-diagnostic-test";
        public string? ExecutionDirectory => null;

        public string? Title => "Diagnostics";

        public TurnInlaySessionState State { get; } = TurnInlaySessionState.Ready;

        public string StatusText { get; } = "Ready";

        public bool IsBusy => false;

        public bool CanCancel => false;

        public string? LastError => null;

        public IReadOnlyList<TurnInlayMessage> Messages { get; } =
        [
            new TurnInlayMessage("msg-user", TurnInlayMessageRole.User, Now, [new TurnInlayTextMessagePart("secret prompt text"), new TurnInlayFileMessagePart("C:\\repo\\secret.txt", "text/plain", "secret.txt")], new TurnInlayMessageMetadata(null, null), Array.Empty<TurnInlayDiagnosticItem>(), TurnInlayMessageActionAvailability.None),
            new TurnInlayMessage("msg-tool", TurnInlayMessageRole.Assistant, Now.AddSeconds(1), [new TurnInlayToolMessagePart("tool-call", "bash", TurnInlayToolStatus.Completed, "bash", "tool output", null) { Input = "secret tool input" }], new TurnInlayMessageMetadata(null, null) { ParentMessageId = "msg-user", FinishReason = "tool-calls" }, Array.Empty<TurnInlayDiagnosticItem>(), TurnInlayMessageActionAvailability.None),
            new TurnInlayMessage("msg-final", TurnInlayMessageRole.Assistant, Now.AddSeconds(2), [new TurnInlayTextMessagePart("final answer")], new TurnInlayMessageMetadata(null, null) { ParentMessageId = "msg-user", FinishReason = "stop" }, Array.Empty<TurnInlayDiagnosticItem>(), TurnInlayMessageActionAvailability.None),
        ];

        public IReadOnlyList<TurnInlayToolActivity> ToolActivities { get; } = Array.Empty<TurnInlayToolActivity>();

        public TurnInlayApprovalRequest? PendingApproval => null;

        public TurnInlayQuestionRequest? PendingQuestion => null;

        public TurnInlaySessionCapabilities Capabilities { get; } = TurnInlaySessionCapabilities.Empty;

        public TurnInlayTranscriptBaseline TranscriptBaseline => new([])
        {
            CurrentRows =
            [
                new TurnInlayTranscriptSemanticRow("msg-user", TurnInlayTranscriptSemanticRowKind.Ordinary, Messages[0]),
                new TurnInlayTranscriptSemanticRow("msg-tool", TurnInlayTranscriptSemanticRowKind.Working, Messages[1]) { SourceMessageId = "msg-user" },
                new TurnInlayTranscriptSemanticRow("msg-final", TurnInlayTranscriptSemanticRowKind.Final, Messages[2]) { SourceMessageId = "msg-user" },
            ],
        };

        public TurnInlayCompactionRegionBody SelectedCompactionRegion => TurnInlayCompactionRegionBody.Empty;

        public IReadOnlySet<string> PhysicallyRetiredTranscriptOwnerIds { get; } = new HashSet<string>(StringComparer.Ordinal);

        public void AttachTranscriptPresentation(object owner)
        {
        }

        public void DetachTranscriptPresentation(object owner)
        {
        }

        public Task SelectCompactionRegionAsync(TurnInlayCompactionRegionDescriptor? descriptor, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task DrainPresentationAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public event EventHandler<TurnInlaySessionChangedEventArgs>? Changed
        {
            add { }
            remove { }
        }

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SubmitAsync(string text, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task CancelAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RetryLastTurnAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetModelAsync(TurnInlayModelSelection selection, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RespondToApprovalAsync(TurnInlayApprovalDecision decision, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RespondToQuestionAsync(TurnInlayQuestionResponse response, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RejectQuestionAsync(string requestId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private static DebugHostDiagnosticSnapshot CreateDiagnosticSnapshot(DebugHostDiagnosticsRequest request)
    {
        var redaction = new DebugHostDiagnosticsRedaction(request.IncludeText, request.MaxTextChars, request.IncludeToolInputs, request.IncludePaths, request.IncludeRawPayload);
        var control = new AgentSessionViewDiagnosticSnapshot(
            DateTimeOffset.UtcNow,
            new TurnInlaySessionDiagnosticSummary("ses-test", null, TurnInlaySessionState.Ready, "Ready", false, false, null, 0, 0, false, false, false, null, null, null, null, null),
            Array.Empty<TurnInlayMessageDiagnosticView>(),
            TurnInlayProjectionDiagnosticSnapshot.Empty,
            TurnInlayRuntimeDiagnosticView.Empty,
            Array.Empty<AgentSessionViewSyncDiagnosticEvent>(),
            Array.Empty<AgentSessionViewPresentationDiagnosticEvent>(),
            Array.Empty<AgentSessionViewTranscriptScrollDiagnosticEvent>());
        return new DebugHostDiagnosticSnapshot(
            new DebugHostDiagnosticsHealth("TurnInlay.DebugHost.Diagnostics", "test", DateTimeOffset.UtcNow, "ses-test", Environment.ProcessId, true),
            new DebugHostDiagnosticsConfig(true, "127.0.0.1", 0, "provided", ["/debug/health"], redaction),
            new DebugHostDiagnosticsState("ses-test", "ses-test", null, true, null, true, false, false, 0, 0, "Ready", "Navigation", Array.Empty<string>()),
            control,
            redaction);
    }

    private static Task<HttpResponseMessage> SendAuthorizedAsync(HttpClient client, Uri endpoint, string relativePath)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, new Uri(endpoint, relativePath));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "test-token");
        return client.SendAsync(request);
    }

    private static Socket StartLoopbackPortBlocker()
    {
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        socket.Listen(1);
        return socket;
    }

    private static void InvokeSessionNavigationRequested(AgentSessionView control, TurnInlaySessionNavigationRequest request)
    {
        var field = typeof(AgentSessionView).GetField("SessionNavigationRequested", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(field);
        var handler = Assert.IsAssignableFrom<EventHandler<AgentSessionView.TurnInlaySessionNavigationRequestedEventArgs>>(field!.GetValue(control));
        handler.Invoke(control, new AgentSessionView.TurnInlaySessionNavigationRequestedEventArgs(request));
    }

    private static IReadOnlyList<TextBox> GetTopConfigurationTextBoxes(MainWindow window)
    {
        return window.GetVisualDescendants()
            .OfType<TextBox>()
            .Where(textBox => textBox.Name is "WorkspacePathBox" or "WslDistroBox" or "LinuxWorkspacePathBox" or "StorageRootBox")
            .ToArray();
    }

    private static void SetNonPublicField(object instance, string fieldName, object? value)
    {
        var field = instance.GetType().BaseType?.GetField(fieldName, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    ?? instance.GetType().GetField(fieldName, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(instance, value);
    }

    private static async Task WaitUntilAsync(Func<bool> predicate, TimeSpan timeout)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (predicate())
            {
                return;
            }

            await Task.Delay(25);
        }

        Assert.True(predicate(), "Timed out waiting for condition.");
    }
}
