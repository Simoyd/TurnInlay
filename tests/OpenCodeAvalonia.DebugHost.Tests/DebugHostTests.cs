using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Automation;
using Avalonia.VisualTree;
using OpenCodeAvalonia.Controls;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;
using OpenCodeAvalonia.Testing;
using System.ComponentModel;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text.Json;

namespace OpenCodeAvalonia.DebugHost.Tests;

public sealed class DebugHostTests : IClassFixture<DebugHostTests.HeadlessFixture>
{
    private static string ExpectedDebugHostTempDirectoryName => OperatingSystem.IsWindows()
        ? "OpenCodeAvalonia.DebugHost"
        : "opencodeavalonia.debughost";

    private static string ExpectedDebugHostLocatorDirectoryName => OperatingSystem.IsWindows()
        ? "OpenCodeAvalonia"
        : "opencodeavalonia";

    private readonly SharedHeadlessTestSession _session;

    public DebugHostTests(HeadlessFixture fixture)
    {
        _session = fixture.Headless;
    }

    public sealed class HeadlessFixture : IDisposable
    {
        internal SharedHeadlessTestSession Headless { get; } = new(typeof(HeadlessDebugHostTestApp));

        public void Dispose()
        {
            Headless.Dispose();
        }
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

            Assert.Single(window.GetVisualDescendants().OfType<OpenCodeControl>());
            Assert.Null(window.ControlSurface.Session);
            Assert.Equal(OpenCodeControlStartupMode.HostManaged, window.ControlSurface.StartupMode);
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
            Assert.Single(window.GetVisualDescendants().OfType<OpenCodeControl>());

            var control = window.ControlSurface;
            var controlHost = Assert.IsType<Grid>(control.Parent);
            Assert.Equal(14, controlHost.ColumnSpacing);
            Assert.Equal(0, Grid.GetColumn(control));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Border>(), border => ReferenceEquals(border.Child, control));
            Assert.Equal("Embedded OpenCode control", AutomationProperties.GetName(control));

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
            Assert.Equal("Run OpenCodeControl remount performance probe", AutomationProperties.GetName(remountProbeButton));
            Assert.Equal("Copy redacted diagnostic JSON", AutomationProperties.GetName(copyButton));
            Assert.NotNull(ToolTip.GetTip(workspaceBox));
            Assert.NotNull(ToolTip.GetTip(linuxWorkspaceBox));
            Assert.NotNull(ToolTip.GetTip(appendButton));
            Assert.Equal("Temporarily detach and reattach the existing OpenCodeControl to measure remount cost. Use after appending visible context or growing a transcript.", ToolTip.GetTip(remountProbeButton));

            var startupCopy = window.GetVisualDescendants().OfType<TextBlock>().Select(textBlock => textBlock.Text ?? string.Empty).ToArray();
            Assert.Contains(startupCopy, text => text.Contains("app-owned OpenCode sidecar cache", StringComparison.Ordinal));
            Assert.Contains(startupCopy, text => text.Contains("does not use sudo", StringComparison.Ordinal));
            Assert.Contains(startupCopy, text => text.Contains("Provider configuration remains inside the target environment", StringComparison.Ordinal));
            Assert.Contains(startupCopy, text => text.Contains("remove the app-owned OpenCodeAvalonia cache directory", StringComparison.Ordinal));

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
            Assert.Equal(OpenCodeRuntimeAcquisitionKind.ManagedWsl, window.ControlSurface.RuntimeConfiguration.AcquisitionKind);
            Assert.Null(window.ControlSurface.RuntimeConfiguration.ServerEndpoint);
            Assert.Null(window.ControlSurface.RuntimeConfiguration.ServerWorkspacePath);
            Assert.Equal(OpenCodeRuntimeTargetKind.WslDistro, window.ControlSurface.RuntimeConfiguration.ExecutionTarget?.Kind);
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
            Assert.Equal(new OpenCodeModelSelection("openai", "gpt-5.5", "low"), window.ControlSurface.RuntimeConfiguration.PreferredModel);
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
            Assert.DoesNotContain(control, window.GetVisualDescendants().OfType<OpenCodeControl>());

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
            Assert.Contains(control, window.GetVisualDescendants().OfType<OpenCodeControl>());
            Assert.True(button.IsEnabled);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task BridgeDelegatesExternalOpenWithoutEmbeddingViewerSurface()
    {
        var log = new List<string>();
        OpenCodeExternalOpenRequest? opened = null;
        var bridge = new DebugHostBridge(
            () => null,
            log.Add,
            (request, _) =>
            {
                opened = request;
                return Task.CompletedTask;
            });
        var externalRequest = new OpenCodeExternalOpenRequest(OpenCodeExternalOpenKind.Url, "https://example.test", "Example")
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
        var opened = new List<OpenCodeExternalOpenRequest>();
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
        var windowsFile = new OpenCodeExternalOpenRequest(
            OpenCodeExternalOpenKind.File,
            "C:\\Users\\operator\\source\\repos\\chat\\AGENTS.md#L3",
            "AGENTS.md line 3")
        {
            SourceSurface = "MarkdownLink",
            DisplayContext = "C:\\Users\\operator\\source\\repos\\chat\\AGENTS.md#L3",
        };
        var relativeFile = new OpenCodeExternalOpenRequest(
            OpenCodeExternalOpenKind.File,
            "docs/guide.md#L3-L10",
            "Guide")
        {
            SourceSurface = "MarkdownLink",
            DisplayContext = "docs/guide.md#L3-L10",
        };

        await bridge.OpenExternalAsync(windowsFile);
        await bridge.OpenExternalAsync(relativeFile);

        Assert.Equal(2, opened.Count);
        Assert.Equal("C:\\Users\\operator\\source\\repos\\chat\\AGENTS.md", opened[0].Target);
        Assert.Equal("/workspace/repo/docs/guide.md", opened[1].Target);
        Assert.Equal(windowsFile.DisplayContext, opened[0].DisplayContext);
        Assert.Contains(structuredLog, entry => entry.Message.Contains("bridge external open: File", StringComparison.Ordinal));
    }

    [Fact]
    public async Task BridgeManagedWslSuppressionPreventsDefaultExternalOpen()
    {
        var opened = new List<OpenCodeExternalOpenRequest>();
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
        var request = new OpenCodeExternalOpenRequest(OpenCodeExternalOpenKind.File, "/home/user/repo/README.md#L3")
        {
            SourceSurface = "MarkdownLink",
        };

        await bridge.OpenExternalAsync(request);

        Assert.Empty(opened);
    }

    [Fact]
    public void ManagedWslFileExternalOpenSuppressionAppliesOnlyToFileTargets()
    {
        var managedWslConfiguration = new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = "/home/user/repo",
            AcquisitionKind = OpenCodeRuntimeAcquisitionKind.ManagedWsl,
            ExecutionTarget = new OpenCodeRuntimeExecutionTarget(OpenCodeRuntimeTargetKind.WslDistro, "Ubuntu", "/home/user/repo"),
        };
        var localConfiguration = new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = "C:\\Users\\operator\\source\\repos\\chat",
        };
        var linuxFile = new OpenCodeExternalOpenRequest(OpenCodeExternalOpenKind.File, "/home/user/repo/README.md");
        var mountedWindowsFile = new OpenCodeExternalOpenRequest(OpenCodeExternalOpenKind.File, "/mnt/c/source/repo/README.md");
        var url = new OpenCodeExternalOpenRequest(OpenCodeExternalOpenKind.Url, "https://example.test");

        Assert.True(MainWindow.ShouldSuppressDefaultShellOpenForManagedWsl(managedWslConfiguration, linuxFile));
        Assert.True(MainWindow.ShouldSuppressDefaultShellOpenForManagedWsl(managedWslConfiguration, mountedWindowsFile));
        Assert.False(MainWindow.ShouldSuppressDefaultShellOpenForManagedWsl(managedWslConfiguration, url));
        Assert.False(MainWindow.ShouldSuppressDefaultShellOpenForManagedWsl(localConfiguration, linuxFile));
        Assert.False(MainWindow.ShouldSuppressDefaultShellOpenForManagedWsl(null, linuxFile));
    }

    [Fact]
    public async Task BridgeStructuredExternalOpenLogRedactsTargetAndDisplayContextForDiagnostics()
    {
        var structuredLog = new List<DebugHostDebugLogEntry>();
        OpenCodeExternalOpenRequest? opened = null;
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
        var externalRequest = new OpenCodeExternalOpenRequest(OpenCodeExternalOpenKind.File, targetPath, "Guide")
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
            Assert.Equal("opencode-avalonia.debug-host-diagnostics.locator.v1", root.GetProperty("schema").GetString());
            Assert.Equal(1, root.GetProperty("version").GetInt32());
            Assert.Equal(Environment.ProcessId, root.GetProperty("processId").GetInt32());
            Assert.Equal(server.Endpoint.ToString(), root.GetProperty("endpoint").GetString());
            Assert.Equal(new Uri(server.Endpoint, "debug/health").ToString(), root.GetProperty("healthUrl").GetString());
            Assert.Equal(new Uri(server.Endpoint, "debug/diagnostic-snapshot").ToString(), root.GetProperty("snapshotUrl").GetString());
            Assert.Equal(new Uri(server.Endpoint, "debug/diagnostic-windows/latest").ToString(), root.GetProperty("diagnosticWindowsLatestUrl").GetString());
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
            var remountProbeButton = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "RunRemountProbeButton");
            var firstNavigationEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseFirstNavigation = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            window.StartNavigationGate = firstNavigationEntered;
            window.ReleaseStartNavigation = releaseFirstNavigation;
            InvokeSessionNavigationRequested(
                window.ControlSurface,
                new OpenCodeSessionNavigationRequest(
                    new OpenCodeSessionReference("ses-child", "ses-parent", "Child", null, null, null, null, null),
                    OpenCodeSessionNavigationDirection.Specific,
                    "test"));

            await firstNavigationEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));
            Assert.False(remountProbeButton.IsEnabled);
            releaseFirstNavigation.SetResult();
            await WaitUntilAsync(
                () => window.DebugLogEntries.Any(entry => entry.Contains("opened existing session: ses-child", StringComparison.Ordinal)),
                TimeSpan.FromSeconds(2));

            Assert.Equal(1, window.ResetNavigationCount);
            Assert.Equal("ses-child", window.ControlSurface.RuntimeConfiguration?.ExistingSessionId);
            Assert.Single(window.GetVisualDescendants().OfType<OpenCodeControl>());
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
        Assert.Equal("OpenCodeAvalonia.DebugHost.Diagnostics", body.RootElement.GetProperty("service").GetString());
    }

    [Fact]
    public async Task DiagnosticWindowEndpointsReturnRetainedWindowsWithoutLiveSnapshotCapture()
    {
        using var locatorDirectory = TemporaryDirectory.Create();
        var snapshotCaptureCount = 0;
        var windowsCaptureCount = 0;
        var diagnosticWindowsSnapshot = CreateDiagnosticWindowsSnapshot();
        var fixtureJson = JsonSerializer.Serialize(diagnosticWindowsSnapshot);
        Assert.Contains("SECRET_PROMPT_TRACE_CANARY", fixtureJson, StringComparison.Ordinal);
        Assert.Contains("SECRET_DELTA_TRACE_CANARY", fixtureJson, StringComparison.Ordinal);
        Assert.Contains("SECRET_EVENT_TYPE_CANARY", fixtureJson, StringComparison.Ordinal);
        Assert.Contains("SECRET_ACTION_CANARY", fixtureJson, StringComparison.Ordinal);
        Assert.Contains("delivered-session-id-directory-mismatch", fixtureJson, StringComparison.Ordinal);
        Assert.Contains("SECRET_MESSAGE_ID_CANARY", fixtureJson, StringComparison.Ordinal);
        Assert.Contains("SECRET_PART_ID_CANARY", fixtureJson, StringComparison.Ordinal);
        Assert.Contains("SECRET_TRIGGER_CANARY", fixtureJson, StringComparison.Ordinal);
        Assert.Contains("C:\\\\repo\\\\secret.txt", fixtureJson, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("C%3A%5Crepo%5Csecret.txt", fixtureJson, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("gpt-5.5", fixtureJson, StringComparison.OrdinalIgnoreCase);
        await using var server = new DebugHostDiagnosticsServer(
            new DebugHostDiagnosticsSettings(true, 0, "test-token"),
            (request, _) =>
            {
                snapshotCaptureCount++;
                return Task.FromResult(CreateDiagnosticSnapshot(request));
            },
            _ => { },
            _ =>
            {
                windowsCaptureCount++;
                return Task.FromResult(diagnosticWindowsSnapshot);
            },
            locatorPath: Path.Combine(locatorDirectory.Path, "debug-host-diagnostics.json"));
        await server.StartAsync();
        using var client = new HttpClient();

        var unauthorized = await client.GetAsync(new Uri(server.Endpoint!, "debug/diagnostic-windows/latest"));
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);

        var post = new HttpRequestMessage(HttpMethod.Post, new Uri(server.Endpoint!, "debug/diagnostic-windows/latest"));
        post.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "test-token");
        var methodRejected = await client.SendAsync(post);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, methodRejected.StatusCode);

        var latest = await SendAuthorizedAsync(client, server.Endpoint!, "debug/diagnostic-windows/latest");
        Assert.Equal(HttpStatusCode.OK, latest.StatusCode);
        Assert.Equal("no-store", latest.Headers.CacheControl?.ToString());
        var latestJson = await latest.Content.ReadAsStringAsync();
        using (var latestBody = JsonDocument.Parse(latestJson))
        {
            Assert.Equal("rtw-retained-2", latestBody.RootElement.GetProperty("windowId").GetString());
            Assert.Equal("completed", latestBody.RootElement.GetProperty("status").GetString());
            Assert.Equal("redacted", latestBody.RootElement.GetProperty("trigger").GetString());
            Assert.Equal("delta-streaming", latestBody.RootElement.GetProperty("classifications").GetProperty("outputSource").GetString());
            Assert.True(latestBody.RootElement.GetProperty("textGrowth").GetProperty("assistantAnswerTextGrew").GetBoolean());
            Assert.True(latestBody.RootElement.GetProperty("sseReceive").GetProperty("rawEventsRead").GetInt32() >= 1);
            Assert.True(latestBody.RootElement.GetProperty("refreshSummaries").GetArrayLength() >= 1);
            Assert.Contains(latestBody.RootElement.GetProperty("events").EnumerateArray(), entry =>
                entry.GetProperty("status").GetString() == "delivered-session-id-directory-mismatch");
            Assert.StartsWith("local:", latestBody.RootElement.GetProperty("runtimeInstanceId").GetString(), StringComparison.Ordinal);
            Assert.StartsWith("local:", latestBody.RootElement.GetProperty("sessionId").GetString(), StringComparison.Ordinal);
        }

        Assert.DoesNotContain("SECRET_PROMPT_TRACE_CANARY", latestJson, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_DELTA_TRACE_CANARY", latestJson, StringComparison.Ordinal);
        Assert.DoesNotContain("C:\\repo\\secret.txt", latestJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("C%3A%5Crepo%5Csecret.txt", latestJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("gpt-5.5", latestJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("provider%2FID", latestJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("model%3Asecret", latestJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("agent%23secret", latestJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("hash%23value", latestJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("providerID", latestJson, StringComparison.Ordinal);
        Assert.DoesNotContain("modelID", latestJson, StringComparison.Ordinal);
        Assert.DoesNotContain("rt-local-diagnostic-id", latestJson, StringComparison.Ordinal);
        Assert.DoesNotContain("ses-diagnostic-test", latestJson, StringComparison.Ordinal);
        Assert.DoesNotContain("msg-redacted-local-id", latestJson, StringComparison.Ordinal);
        Assert.DoesNotContain("part-redacted-local-id", latestJson, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_EVENT_TYPE_CANARY", latestJson, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_ACTION_CANARY", latestJson, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_MESSAGE_ID_CANARY", latestJson, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_PART_ID_CANARY", latestJson, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_TRIGGER_CANARY", latestJson, StringComparison.Ordinal);
        Assert.Contains("bus.global", latestJson, StringComparison.Ordinal);
        Assert.Contains("global.bus", latestJson, StringComparison.Ordinal);
        Assert.Contains("delivered-session-id-directory-mismatch", latestJson, StringComparison.Ordinal);
        Assert.Contains("emit-attempt", latestJson, StringComparison.Ordinal);
        Assert.Contains("emit-returned", latestJson, StringComparison.Ordinal);
        Assert.Contains("observed", latestJson, StringComparison.Ordinal);
        Assert.Contains("updated", latestJson, StringComparison.Ordinal);
        Assert.DoesNotContain("route.SECRET_STAGE_CANARY", latestJson, StringComparison.Ordinal);

        var list = await SendAuthorizedAsync(client, server.Endpoint!, "debug/diagnostic-windows");
        var listJson = await list.Content.ReadAsStringAsync();
        using (var listBody = JsonDocument.Parse(listJson))
        {
            Assert.Equal(5, listBody.RootElement.GetProperty("retentionLimit").GetInt32());
            Assert.Equal(2, listBody.RootElement.GetProperty("droppedWindowCount").GetInt32());
            Assert.Equal(2, listBody.RootElement.GetProperty("completed").GetArrayLength());
            Assert.Equal("rtw-current", listBody.RootElement.GetProperty("current").GetProperty("windowId").GetString());
            Assert.Equal("redacted", listBody.RootElement.GetProperty("completed")[1].GetProperty("trigger").GetString());
        }
        Assert.DoesNotContain("SECRET_TRIGGER_CANARY", listJson, StringComparison.Ordinal);

        var current = await SendAuthorizedAsync(client, server.Endpoint!, "debug/diagnostic-windows/current");
        using (var currentBody = JsonDocument.Parse(await current.Content.ReadAsStringAsync()))
        {
            Assert.Equal("rtw-current", currentBody.RootElement.GetProperty("windowId").GetString());
            Assert.Equal("current", currentBody.RootElement.GetProperty("status").GetString());
        }

        var byId = await SendAuthorizedAsync(client, server.Endpoint!, "debug/diagnostic-windows/rtw-retained-1");
        var byIdJson = await byId.Content.ReadAsStringAsync();
        using (var byIdBody = JsonDocument.Parse(byIdJson))
        {
            Assert.Equal("rtw-retained-1", byIdBody.RootElement.GetProperty("windowId").GetString());
        }
        Assert.DoesNotContain("SECRET_PROMPT_TRACE_CANARY", byIdJson, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_DELTA_TRACE_CANARY", byIdJson, StringComparison.Ordinal);
        Assert.DoesNotContain("C:\\repo\\secret.txt", byIdJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("C%3A%5Crepo%5Csecret.txt", byIdJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("gpt-5.5", byIdJson, StringComparison.OrdinalIgnoreCase);

        var export = await SendAuthorizedAsync(client, server.Endpoint!, "debug/diagnostic-windows/export");
        var exportJson = await export.Content.ReadAsStringAsync();
        using (var exportBody = JsonDocument.Parse(exportJson))
        {
            Assert.Equal(2, exportBody.RootElement.GetProperty("completed").GetArrayLength());
            Assert.True(exportBody.RootElement.GetProperty("redaction").GetProperty("includeText").ValueKind == JsonValueKind.False);
        }
        Assert.DoesNotContain("SECRET_PROMPT_TRACE_CANARY", exportJson, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_DELTA_TRACE_CANARY", exportJson, StringComparison.Ordinal);
        Assert.DoesNotContain("C:\\repo\\secret.txt", exportJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("C%3A%5Crepo%5Csecret.txt", exportJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("gpt-5.5", exportJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("provider%2FID", exportJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("model%3Asecret", exportJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("agent%23secret", exportJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("hash%23value", exportJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ses-diagnostic-test", exportJson, StringComparison.Ordinal);
        Assert.DoesNotContain("msg-redacted-local-id", exportJson, StringComparison.Ordinal);
        Assert.DoesNotContain("part-redacted-local-id", exportJson, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_EVENT_TYPE_CANARY", exportJson, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_ACTION_CANARY", exportJson, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_MESSAGE_ID_CANARY", exportJson, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_PART_ID_CANARY", exportJson, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_TRIGGER_CANARY", exportJson, StringComparison.Ordinal);
        Assert.Contains("bus.global", exportJson, StringComparison.Ordinal);
        Assert.Contains("global.bus", exportJson, StringComparison.Ordinal);
        Assert.Contains("delivered-session-id-directory-mismatch", exportJson, StringComparison.Ordinal);
        Assert.DoesNotContain("route.SECRET_STAGE_CANARY", exportJson, StringComparison.Ordinal);

        var missing = await SendAuthorizedAsync(client, server.Endpoint!, "debug/diagnostic-windows/missing");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(0, snapshotCaptureCount);
        Assert.True(windowsCaptureCount >= 5);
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
        const string storagePath = "C:\\Users\\operator\\AppData\\Local\\OpenCodeAvalonia\\storage";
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
                new OpenCodeExternalOpenRequest(OpenCodeExternalOpenKind.File, externalPath)
                {
                    SourceSurface = "TranscriptLink",
                    SessionId = "session-1",
                    DisplayContext = externalDisplayContext,
                },
                "; hostBridge=False"),
            DebugHostDebugLogEntry.CreateExternalOpenEntry(
                "bridge external open",
                new OpenCodeExternalOpenRequest(OpenCodeExternalOpenKind.File, bridgeExternalPath)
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
        const string storagePath = "C:\\Users\\operator\\AppData\\Local\\OpenCodeAvalonia\\storage";
        const string externalPath = "C:\\Users\\operator\\source\\repos\\chat\\README.md";
        const string externalDisplayContext = "C:\\Users\\operator\\source\\repos\\chat\\README.md:4";

        var entries = MainWindow.RedactDiagnosticLogEntries(
        [
            DebugHostDebugLogEntry.CreatePathEntry($"start initializing control for workspace '{workspacePath}' with model 'openai/gpt-5.5 (low)'", workspacePath),
            DebugHostDebugLogEntry.Create($"diagnostics storage root: {storagePath}; bearer token: secret-token"),
            DebugHostDebugLogEntry.CreateExternalOpenEntry(
                "external open requested",
                new OpenCodeExternalOpenRequest(OpenCodeExternalOpenKind.File, externalPath)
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
        Assert.Equal(new OpenCodeModelSelection("openai", "gpt-5.5", "low"), settings.PreferredModel);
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
            return new TemporaryDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "OpenCodeAvalonia.DebugHost.Tests", Guid.NewGuid().ToString("N")));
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

        public int StartNavigationCount { get; private set; }

        public TaskCompletionSource? StartNavigationGate { get; set; }

        public TaskCompletionSource? ReleaseStartNavigation { get; set; }

        protected override Task ResetControlForNavigationAsync()
        {
            ResetNavigationCount++;
            return Task.CompletedTask;
        }

        protected override async Task StartControlForNavigationAsync()
        {
            StartNavigationCount++;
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

        protected override Task StartControlAsync()
        {
            StartCount++;
            ControlSurface.Session = _session;
            return Task.CompletedTask;
        }
    }

    private sealed class VisibleContextTestSession : IOpenCodeSession, IOpenCodeVisibleContextSession
    {
        private readonly bool _throwUnsupportedOnAppend;
        private readonly bool _throwInvalidNoActiveOnAppend;

        public VisibleContextTestSession(bool throwUnsupportedOnAppend = false, bool throwInvalidNoActiveOnAppend = false)
        {
            _throwUnsupportedOnAppend = throwUnsupportedOnAppend;
            _throwInvalidNoActiveOnAppend = throwInvalidNoActiveOnAppend;
        }

        public string SessionId { get; } = "ses-visible-context-test";

        public string? Title => null;

        public OpenCodeSessionState State { get; } = OpenCodeSessionState.Ready;

        public string StatusText { get; } = "Ready";

        public bool IsBusy => false;

        public bool CanCancel => false;

        public string? LastError => null;

        public IReadOnlyList<OpenCodeMessage> Messages { get; } = Array.Empty<OpenCodeMessage>();

        public IReadOnlyList<OpenCodeToolActivity> ToolActivities { get; } = Array.Empty<OpenCodeToolActivity>();

        public OpenCodeApprovalRequest? PendingApproval => null;

        public OpenCodeQuestionRequest? PendingQuestion => null;

        public OpenCodeSessionCapabilities Capabilities { get; } = new() { SupportsVisibleContextHistory = true };

        public OpenCodeVisibleContext? LastVisibleContext { get; private set; }

        public int AppendVisibleContextAsyncCallCount { get; private set; }

        public event EventHandler<OpenCodeSessionChangedEventArgs>? Changed;

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task AppendVisibleContextAsync(OpenCodeVisibleContext context, CancellationToken cancellationToken = default)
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
            Changed?.Invoke(this, new OpenCodeSessionChangedEventArgs(OpenCodeSessionChangeKind.Transcript));
            return Task.CompletedTask;
        }

        public Task SubmitAsync(string text, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task CancelAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RetryLastTurnAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetModelAsync(OpenCodeModelSelection selection, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RespondToApprovalAsync(OpenCodeApprovalDecision decision, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RespondToQuestionAsync(OpenCodeQuestionResponse response, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RejectQuestionAsync(string requestId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class RemountProbeTestSession : IOpenCodeSession
    {
        private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

        public string SessionId { get; } = "ses-remount-probe-test";

        public string? Title => "Remount probe";

        public OpenCodeSessionState State { get; } = OpenCodeSessionState.Ready;

        public string StatusText { get; } = "Ready";

        public bool IsBusy => false;

        public bool CanCancel => false;

        public string? LastError => null;

        public IReadOnlyList<OpenCodeMessage> Messages { get; } =
        [
            new OpenCodeMessage("msg-remount-user", OpenCodeMessageRole.User, Now, [new OpenCodeTextMessagePart("probe prompt")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
            new OpenCodeMessage("msg-remount-assistant", OpenCodeMessageRole.Assistant, Now.AddSeconds(1), [new OpenCodeTextMessagePart("probe answer")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
        ];

        public IReadOnlyList<OpenCodeToolActivity> ToolActivities { get; } = Array.Empty<OpenCodeToolActivity>();

        public OpenCodeApprovalRequest? PendingApproval => null;

        public OpenCodeQuestionRequest? PendingQuestion => null;

        public OpenCodeSessionCapabilities Capabilities { get; } = new();

        public event EventHandler<OpenCodeSessionChangedEventArgs>? Changed
        {
            add { }
            remove { }
        }

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SubmitAsync(string text, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task CancelAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RetryLastTurnAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetModelAsync(OpenCodeModelSelection selection, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RespondToApprovalAsync(OpenCodeApprovalDecision decision, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RespondToQuestionAsync(OpenCodeQuestionResponse response, CancellationToken cancellationToken = default) => Task.CompletedTask;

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

    private sealed class DiagnosticTestSession : IOpenCodeSession, IOpenCodeTranscriptHistorySession
    {
        private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

        public string SessionId { get; } = "ses-diagnostic-test";

        public string? Title => "Diagnostics";

        public OpenCodeSessionState State { get; } = OpenCodeSessionState.Ready;

        public string StatusText { get; } = "Ready";

        public bool IsBusy => false;

        public bool CanCancel => false;

        public string? LastError => null;

        public IReadOnlyList<OpenCodeMessage> Messages { get; } =
        [
            new OpenCodeMessage("msg-user", OpenCodeMessageRole.User, Now, [new OpenCodeTextMessagePart("secret prompt text"), new OpenCodeFileMessagePart("C:\\repo\\secret.txt", "text/plain", "secret.txt")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
            new OpenCodeMessage("msg-tool", OpenCodeMessageRole.Assistant, Now.AddSeconds(1), [new OpenCodeToolMessagePart("tool-call", "bash", OpenCodeToolStatus.Completed, "bash", "tool output", null) { Input = "secret tool input" }], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-user", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
            new OpenCodeMessage("msg-final", OpenCodeMessageRole.Assistant, Now.AddSeconds(2), [new OpenCodeTextMessagePart("final answer")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-user", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
        ];

        public IReadOnlyList<OpenCodeToolActivity> ToolActivities { get; } = Array.Empty<OpenCodeToolActivity>();

        public OpenCodeApprovalRequest? PendingApproval => null;

        public OpenCodeQuestionRequest? PendingQuestion => null;

        public OpenCodeSessionCapabilities Capabilities { get; } = OpenCodeSessionCapabilities.Empty;

        public OpenCodeTranscriptBaseline TranscriptBaseline => new([], Messages)
        {
            CurrentRows =
            [
                new OpenCodeTranscriptSemanticRow("msg-user", OpenCodeTranscriptSemanticRowKind.Ordinary, Messages[0]),
                new OpenCodeTranscriptSemanticRow("msg-tool", OpenCodeTranscriptSemanticRowKind.Working, Messages[1]) { SourceMessageId = "msg-user" },
                new OpenCodeTranscriptSemanticRow("msg-final", OpenCodeTranscriptSemanticRowKind.Final, Messages[2]) { SourceMessageId = "msg-user" },
            ],
        };

        public OpenCodeCompactionRegionBody SelectedCompactionRegion => OpenCodeCompactionRegionBody.Empty;

        public void AttachTranscriptPresentation(object owner)
        {
        }

        public void DetachTranscriptPresentation(object owner)
        {
        }

        public Task SelectCompactionRegionAsync(OpenCodeCompactionRegionDescriptor? descriptor, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task DrainPresentationAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public event EventHandler<OpenCodeSessionChangedEventArgs>? Changed
        {
            add { }
            remove { }
        }

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SubmitAsync(string text, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task CancelAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RetryLastTurnAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetModelAsync(OpenCodeModelSelection selection, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RespondToApprovalAsync(OpenCodeApprovalDecision decision, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RespondToQuestionAsync(OpenCodeQuestionResponse response, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RejectQuestionAsync(string requestId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private static DebugHostDiagnosticSnapshot CreateDiagnosticSnapshot(DebugHostDiagnosticsRequest request)
    {
        var redaction = new DebugHostDiagnosticsRedaction(request.IncludeText, request.MaxTextChars, request.IncludeToolInputs, request.IncludePaths, request.IncludeRawPayload);
        var control = new OpenCodeControlDiagnosticSnapshot(
            DateTimeOffset.UtcNow,
            new OpenCodeSessionDiagnosticSummary("ses-test", null, OpenCodeSessionState.Ready, "Ready", false, false, null, 0, 0, false, false, false, null, null, null, null, null),
            Array.Empty<OpenCodeMessageDiagnosticView>(),
            OpenCodeProjectionDiagnosticSnapshot.Empty,
            OpenCodeRuntimeDiagnosticView.Empty,
            Array.Empty<OpenCodeControlSyncDiagnosticEvent>(),
            Array.Empty<OpenCodeControlPresentationDiagnosticEvent>(),
            Array.Empty<OpenCodeControlTranscriptScrollDiagnosticEvent>());
        return new DebugHostDiagnosticSnapshot(
            new DebugHostDiagnosticsHealth("OpenCodeAvalonia.DebugHost.Diagnostics", "test", DateTimeOffset.UtcNow, "ses-test", Environment.ProcessId, true),
            new DebugHostDiagnosticsConfig(true, "127.0.0.1", 0, "provided", ["/debug/health"], redaction),
            new DebugHostDiagnosticsState("ses-test", "ses-test", null, true, null, true, false, false, 0, 0, "Ready", "Navigation", Array.Empty<string>()),
            control,
            redaction);
    }

    private static DebugHostDiagnosticWindowsSnapshot CreateDiagnosticWindowsSnapshot()
    {
        var redaction = new DebugHostDiagnosticsRedaction(false, 0, false, false, false);
        var started = DateTimeOffset.UtcNow.AddSeconds(-3);
        var first = CreateDiagnosticWindow("rtw-retained-1", 4, "completed", started, redaction);
        var second = CreateDiagnosticWindow("rtw-retained-2", 5, "completed", started.AddSeconds(1), redaction, "SECRET_TRIGGER_CANARY");
        var current = CreateDiagnosticWindow("rtw-current", 6, "current", started.AddSeconds(2), redaction) with
        {
            CompletedAtUtc = null,
            SettledAtUtc = null,
            DurationMs = null,
            SettledAfterMs = null,
        };
        return new DebugHostDiagnosticWindowsSnapshot(
            "debug-host-diagnostic-windows.v1",
            DateTimeOffset.UtcNow,
            RetentionLimit: 5,
            EventLimitPerWindow: 300,
            DroppedWindowCount: 2,
            current,
            [first, second],
            redaction);
    }

    private static DebugHostDiagnosticWindow CreateDiagnosticWindow(
        string windowId,
        long sequence,
        string status,
        DateTimeOffset started,
        DebugHostDiagnosticsRedaction redaction,
        string trigger = "submit")
    {
        var completed = status == "current" ? (DateTimeOffset?)null : started.AddMilliseconds(250);
        var events = new[]
        {
            new OpenCodeRuntimeDiagnosticTraceEvent(
                sequence * 10,
                started,
                0,
                "prompt-post",
                "complete",
                "session.prompt_async",
                "msg-redacted-local-id",
                null,
                null,
                null,
                null,
                null,
                "200",
                12,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null),
            new OpenCodeRuntimeDiagnosticTraceEvent(
                sequence * 10 + 1,
                started.AddMilliseconds(25),
                25,
                "stream-delta",
                "applied SECRET_ACTION_CANARY",
                "message.part.delta SECRET_EVENT_TYPE_CANARY",
                "msg-redacted-local-id SECRET_MESSAGE_ID_CANARY",
                "part-redacted-local-id SECRET_PART_ID_CANARY",
                25,
                true,
                "SECRET_PROMPT_TRACE_CANARY SECRET_DELTA_TRACE_CANARY C:\\repo\\secret.txt C%3A%5Crepo%5Csecret.txt gpt-5.5 providerID modelID provider%2FID model%3Asecret agent%23secret hash%23value",
                null,
                "delivered-session-id-directory-mismatch",
                null,
                null,
                null,
                "parsed",
                null,
                "properties.sessionID",
                true,
                false,
                true,
                true,
                true,
                1),
        };
        return new DebugHostDiagnosticWindow(
            "runtime-trace-window.v1",
            windowId,
            sequence,
            "rt-local-diagnostic-id",
            "ses-diagnostic-test",
            status,
            trigger,
            started,
            completed,
            completed,
            completed is null ? null : 250,
            completed is null ? null : 250,
            DroppedEventCount: 0,
            DroppedRefreshSummaryCount: 0,
            DroppedWindowCountBeforeCapture: 2,
            new OpenCodeRuntimeDiagnosticTraceCounters(1, 1, 0, 1, 1, 0, 1, 0, 1, 1, 1, 1, 0, 1),
            new OpenCodeRuntimeDiagnosticTraceClassifications("delta-streaming", "applied-visible-growth", "route-response-limited"),
            new OpenCodeRuntimeDiagnosticTextGrowthSummary(true, 40, 0, 25, 25, 0, [25], 0, "sse-delta", null, sequence * 10 + 1, true, false, false, false, true),
            new OpenCodeRuntimeDiagnosticStreamingDeltaSummary(1, 0, 1, 0, 0, 25, 25, 25, 25, 1, 1, 0, 0, 0, 0, 1, 1, null, null),
            new OpenCodeRuntimeDiagnosticRefreshInterferenceSummary(1, 0, 0, 0, 0, 0, 0, 0, 0, 0),
            new OpenCodeRuntimeDiagnosticSseReceiveSummary("managed-global-event", "connected", false, true, true, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 1, 0, 1, 0, 0, 25, 1, 1, [new OpenCodeRuntimeDiagnosticEventTypeCount("message.part.delta SECRET_EVENT_TYPE_CANARY", "applied SECRET_ACTION_CANARY", 1)]),
            new OpenCodeRuntimeDiagnosticSidecarProvenance("dev-artifact", "linux-x64", OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit, true, true, "opencode.avalonia.stream.diagnostics.v1", true, OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion, "launch-test"),
            new OpenCodeRuntimeDiagnosticUpstreamChain(
                "opencode.avalonia.stream.diagnostics.v1",
                true,
                1,
                0,
                false,
                true,
                [
                    new OpenCodeRuntimeDiagnosticUpstreamStageSummary("prompt.route", "returned", "unknown", 1, true),
                    new OpenCodeRuntimeDiagnosticUpstreamStageSummary("bus.global", "emit-attempt", "message.part.delta", 1, true),
                    new OpenCodeRuntimeDiagnosticUpstreamStageSummary("global.bus", "emit", "message.part.delta", 1, true),
                    new OpenCodeRuntimeDiagnosticUpstreamStageSummary("route.SECRET_STAGE_CANARY", "observed", "message.part.delta", 1, true),
                ],
                [
                    new OpenCodeRuntimeDiagnosticUpstreamEvent(1, 12, "prompt.route", "returned", null, null, null, null, null, "prompt-async", "unknown", true, true),
                    new OpenCodeRuntimeDiagnosticUpstreamEvent(2, 13, "processor.delta", "observed", "message.part.delta", null, null, null, null, null, null, true, true),
                    new OpenCodeRuntimeDiagnosticUpstreamEvent(3, 14, "session.updatePartDelta", "updated", "message.part.delta", null, null, null, null, null, null, true, true),
                    new OpenCodeRuntimeDiagnosticUpstreamEvent(4, 15, "bus.global", "emit-attempt", "message.part.delta", null, null, null, null, "global", "global-envelope", true, true),
                    new OpenCodeRuntimeDiagnosticUpstreamEvent(5, 16, "bus.global", "emit-returned", "message.part.delta", null, null, null, null, "global", "global-envelope", true, true),
                    new OpenCodeRuntimeDiagnosticUpstreamEvent(6, 17, "global.bus", "emit", "message.part.delta", null, null, null, null, "global", "global-envelope", true, true),
                    new OpenCodeRuntimeDiagnosticUpstreamEvent(7, 18, "route.SECRET_STAGE_CANARY", "observed", "message.part.delta", null, null, null, null, "global", "global-envelope", true, true),
                ]),
            new OpenCodeRuntimeDiagnosticProtocolProbe(
                true,
                true,
                "ready",
                0,
                [new OpenCodeRuntimeDiagnosticProtocolProbeRoute("managed-global-event", "connected", true, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0, 12, 20, "active", "global-envelope")]),
            new OpenCodeRuntimeDiagnosticRouteCorrelation(true, true, true, true, false, false, true, false),
            new OpenCodeRuntimeDiagnosticEventLossTree("insufficient/unclassified", "unknown", "insufficient", true, "SECRET_PROMPT_TRACE_CANARY C:\\repo\\secret.txt"),
            [new OpenCodeRuntimeDiagnosticRefreshSummary(sequence, started, started.AddMilliseconds(10), completed, "sse-event", "Transcript", "FinalReconcile", "session.messages,session.status", "permission,question,todo,children", false, 0, "complete", 20, 0, null, 0, 0, 0, 20, 20, 1, 1, 2, Array.Empty<OpenCodeRuntimeDiagnosticRouteSummary>(), 0, 25, 25, 0, 0, 0, 0, null, 1, null, "route-response-limited")],
            events,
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

    private static void InvokeSessionNavigationRequested(OpenCodeControl control, OpenCodeSessionNavigationRequest request)
    {
        var field = typeof(OpenCodeControl).GetField("SessionNavigationRequested", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(field);
        var handler = Assert.IsAssignableFrom<EventHandler<OpenCodeControl.OpenCodeSessionNavigationRequestedEventArgs>>(field!.GetValue(control));
        handler.Invoke(control, new OpenCodeControl.OpenCodeSessionNavigationRequestedEventArgs(request));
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
