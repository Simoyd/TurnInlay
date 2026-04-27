using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using OpenCodeAvalonia.Controls;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.SampleHost.Tests;

public sealed class SampleHostTests : IDisposable
{
    private readonly HeadlessUnitTestSession _session = HeadlessUnitTestSession.StartNew(typeof(HeadlessSampleHostTestApp));

    public void Dispose()
    {
        _session.Dispose();
    }

    [Fact]
    public async Task MainWindowEmbedsOneControlInBlackBoxMode()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new SampleHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false) { AutoStartEnabled = false });
            window.Show();
            await Task.Delay(50);

            Assert.Single(window.GetVisualDescendants().OfType<OpenCodeControl>());
            Assert.Null(window.ControlSurface.Session);
            Assert.Same(window.HostBridge, window.ControlSurface.HostBridge);
            Assert.False(window.HostDialogRoutingEnabled);
            Assert.False(window.ControlSurface.RoutePendingRequestsToHostBridge);
            Assert.Contains(window.DebugLogEntries, entry => entry.Contains("sample host initialized; auto-start disabled", StringComparison.Ordinal));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SampleConfigurationMapsRuntimeAndAutosavePolicy()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(() =>
        {
            var window = new MainWindow(new SampleHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false) { AutoStartEnabled = false });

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
    public async Task SampleConfigurationMapsHostDialogRoutingOnlyWhenOptedIn()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(() =>
        {
            var window = new MainWindow(new SampleHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false) { AutoStartEnabled = false });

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
    public async Task SampleHostStagesHiddenContextWithoutSubmittingPromptOrEditingComposer()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var stagedSession = new StagedContextTestSession();
            var window = new StagedContextTestWindow(new SampleHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false) { AutoStartEnabled = false }, stagedSession);
            window.Show();
            await Task.Delay(50);
            Assert.True(window.TryConfigureControlForStart(out var errorMessage));
            Assert.Null(errorMessage);
            var runtimeConfiguration = window.ControlSurface.RuntimeConfiguration;
            var submitted = false;
            window.ControlSurface.PromptSubmitted += (_, _) => submitted = true;
            window.ContextByteCount = 2_048;

            var stageButton = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "StageContextButton");
            stageButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

            await WaitUntilAsync(() => stagedSession.StageContextAsyncCallCount == 1, TimeSpan.FromSeconds(2));

            Assert.Same(runtimeConfiguration, window.ControlSurface.RuntimeConfiguration);
            Assert.Same(stagedSession, window.ControlSurface.Session);
            Assert.True(window.ControlSurface.AllowUserInput);
            Assert.False(submitted);
            Assert.Equal("ses-staged-context-test", window.ControlSurface.ActiveSessionId);
            Assert.NotNull(stagedSession.LastStagedContext);
            Assert.Contains("sample-host generated ASCII context payload", stagedSession.LastStagedContext!.Text, StringComparison.Ordinal);
            Assert.Equal(2_048, stagedSession.LastStagedContext.Text.Length);
            Assert.Contains("Sample host generated context", stagedSession.LastStagedContext.Label, StringComparison.Ordinal);
            var composer = window.ControlSurface.GetVisualDescendants().OfType<TextBox>().Single(textBox => textBox.Name == "ComposerTextBox");
            Assert.True(string.IsNullOrEmpty(composer.Text));
            await WaitUntilAsync(
                () => window.ControlSurface.GetVisualDescendants().OfType<TextBlock>().Any(textBlock =>
                    textBlock.Name == "ContextSizeTextBlock"
                    && string.Equals(textBlock.Text, "Context ~512 staged", StringComparison.Ordinal)),
                TimeSpan.FromSeconds(2));
            Assert.Contains(window.DebugLogEntries, entry => entry.Contains("context staged server-side: bytes=2048; no prompt submitted", StringComparison.Ordinal));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SampleHostReportsUnsupportedHiddenContextWithoutSubmittingPrompt()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var stagedSession = new StagedContextTestSession(throwUnsupportedOnStage: true);
            var window = new StagedContextTestWindow(new SampleHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false) { AutoStartEnabled = false }, stagedSession);
            window.Show();
            await Task.Delay(50);
            Assert.True(window.TryConfigureControlForStart(out var errorMessage));
            Assert.Null(errorMessage);
            var submitted = false;
            window.ControlSurface.PromptSubmitted += (_, _) => submitted = true;
            window.ContextByteCount = 1_024;

            var stageButton = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "StageContextButton");
            stageButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

            await WaitUntilAsync(
                () => window.GetVisualDescendants().OfType<TextBlock>().Any(textBlock =>
                    textBlock.Name == "SampleStatusText"
                    && textBlock.Text?.Contains("Hidden context staging is not supported", StringComparison.Ordinal) == true),
                TimeSpan.FromSeconds(2));

            Assert.False(submitted);
            Assert.Equal(1, stagedSession.StageContextAsyncCallCount);
            Assert.Null(stagedSession.LastStagedContext);
            Assert.Contains(window.DebugLogEntries, entry => entry.Contains("context staging failed:", StringComparison.Ordinal));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task BridgeDelegatesExternalOpenWithoutEmbeddingViewerSurface()
    {
        var log = new List<string>();
        OpenCodeExternalOpenRequest? opened = null;
        var bridge = new SampleHostBridge(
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
    public async Task SampleHostAutoStartsAndRestartAppliesPendingTopConfiguration()
    {
        using var initialWorkspace = TemporaryDirectory.Create();
        using var restartedWorkspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new StartupTestWindow(new SampleHostSettings(initialWorkspace.Path, storage.Path, AutosaveEnabled: false));
            window.Show();

            await WaitUntilAsync(() => window.StartCount == 1, TimeSpan.FromSeconds(2));

            Assert.Equal(Path.GetFullPath(initialWorkspace.Path), window.ControlSurface.RuntimeConfiguration?.WorkspacePath);
            Assert.Contains(window.DebugLogEntries, entry => entry.Contains("auto-start completed", StringComparison.Ordinal));
            Assert.True(GetTopConfigurationTextBoxes(window).All(textBox => textBox.IsEnabled));

            window.WorkspacePath = restartedWorkspace.Path;
            Assert.Equal(Path.GetFullPath(initialWorkspace.Path), window.ControlSurface.RuntimeConfiguration?.WorkspacePath);

            var restartButton = window.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => Equals(button.Content, "Restart"));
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
            var window = new NavigationTestWindow(new SampleHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false) { AutoStartEnabled = false });
            window.Show();
            await Task.Delay(50);
            SetNonPublicField(window, "_activeSessionId", "ses-parent");
            InvokeSessionNavigationRequested(
                window.ControlSurface,
                new OpenCodeSessionNavigationRequest(
                    new OpenCodeSessionReference("ses-child", "ses-parent", "Child", null, null, null, null, null),
                    OpenCodeSessionNavigationDirection.Specific,
                    "test"));

            await WaitUntilAsync(() => window.StartNavigationCount == 1, TimeSpan.FromSeconds(2));

            Assert.Equal(1, window.ResetNavigationCount);
            Assert.Equal("ses-child", window.ControlSurface.RuntimeConfiguration?.ExistingSessionId);
            Assert.Single(window.GetVisualDescendants().OfType<OpenCodeControl>());
            Assert.Contains(window.DebugLogEntries, entry => entry.Contains("navigation requested: Specific ses-child", StringComparison.Ordinal));
            Assert.Contains(window.DebugLogEntries, entry => entry.Contains("opened existing session: ses-child", StringComparison.Ordinal));
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.Text?.Contains("back stack 1", StringComparison.Ordinal) == true);

            var backButton = window.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => Equals(button.Content, "Back"));
            Assert.NotNull(backButton);
            Assert.True(backButton!.IsEnabled);
            backButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

            await WaitUntilAsync(() => window.StartNavigationCount == 2, TimeSpan.FromSeconds(2));
            Assert.Equal(2, window.ResetNavigationCount);
            Assert.Equal("ses-parent", window.ControlSurface.RuntimeConfiguration?.ExistingSessionId);
            Assert.Contains(window.DebugLogEntries, entry => entry.Contains("opened existing session: ses-parent", StringComparison.Ordinal));
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.Text?.Contains("back stack 0", StringComparison.Ordinal) == true);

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
            var window = new ShutdownTestWindow(new SampleHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false) { AutoStartEnabled = false });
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
        var settings = SampleHostSettings.FromArgs(new[]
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
    }

    [Fact]
    public void DefaultSettingsUseChatWorkspace()
    {
        var settings = SampleHostSettings.CreateDefault();

        Assert.Equal(@"C:\Users\operator\source\repos\chat", settings.WorkspacePath);
        Assert.Equal(new OpenCodeModelSelection("openai", "gpt-5.5", "low"), settings.PreferredModel);
        Assert.True(settings.AutoStartEnabled);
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
            return new TemporaryDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "OpenCodeAvalonia.SampleHost.Tests", Guid.NewGuid().ToString("N")));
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
        public NavigationTestWindow(SampleHostSettings settings)
            : base(settings)
        {
        }

        public int ResetNavigationCount { get; private set; }

        public int StartNavigationCount { get; private set; }

        protected override Task ResetControlForNavigationAsync()
        {
            ResetNavigationCount++;
            return Task.CompletedTask;
        }

        protected override Task StartControlForNavigationAsync()
        {
            StartNavigationCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class StartupTestWindow : MainWindow
    {
        public StartupTestWindow(SampleHostSettings settings)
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
        public ShutdownTestWindow(SampleHostSettings settings)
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

    private sealed class StagedContextTestWindow : MainWindow
    {
        private readonly StagedContextTestSession _session;

        public StagedContextTestWindow(SampleHostSettings settings, StagedContextTestSession session)
            : base(settings)
        {
            _session = session;
        }

        protected override Task StartControlAsync()
        {
            ControlSurface.Session = _session;
            return Task.CompletedTask;
        }
    }

    private sealed class StagedContextTestSession : IOpenCodeSession, IOpenCodeStagedContextSession, IOpenCodeStagedContextStatusSession
    {
        private readonly bool _throwUnsupportedOnStage;

        public StagedContextTestSession(bool throwUnsupportedOnStage = false)
        {
            _throwUnsupportedOnStage = throwUnsupportedOnStage;
        }

        public string SessionId { get; } = "ses-staged-context-test";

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

        public OpenCodeSessionCapabilities Capabilities { get; } = new() { SupportsStagedContext = true };

        public OpenCodeStagedContext? LastStagedContext { get; private set; }

        public OpenCodeStagedContextStatus StagedContextStatus => LastStagedContext is null
            ? OpenCodeStagedContextStatus.Empty
            : new OpenCodeStagedContextStatus(
                1,
                System.Text.Encoding.UTF8.GetByteCount(LastStagedContext.Text),
                (long)Math.Round(LastStagedContext.Text.Length / 4d, MidpointRounding.AwayFromZero));

        public int StageContextAsyncCallCount { get; private set; }

        public event EventHandler<OpenCodeSessionChangedEventArgs>? Changed;

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task StageContextAsync(OpenCodeStagedContext context, CancellationToken cancellationToken = default)
        {
            StageContextAsyncCallCount++;
            if (_throwUnsupportedOnStage)
            {
                throw new NotSupportedException("The active OpenCode runtime does not expose staged context staging.");
            }

            LastStagedContext = context;
            Changed?.Invoke(this, new OpenCodeSessionChangedEventArgs(OpenCodeSessionChangeKind.State));
            return Task.CompletedTask;
        }

        public Task ClearStagedContextAsync(string? contextId = null, CancellationToken cancellationToken = default)
        {
            LastStagedContext = null;
            Changed?.Invoke(this, new OpenCodeSessionChangedEventArgs(OpenCodeSessionChangeKind.State));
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
            .Where(textBox => textBox.Name is "WorkspacePathBox" or "StorageRootBox")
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
