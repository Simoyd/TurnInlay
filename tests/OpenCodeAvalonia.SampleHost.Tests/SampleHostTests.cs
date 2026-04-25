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
            var window = new MainWindow(new SampleHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false));
            window.Show();
            await Task.Delay(50);

            Assert.Single(window.GetVisualDescendants().OfType<OpenCodeControl>());
            Assert.Null(window.ControlSurface.Session);
            Assert.Same(window.HostBridge, window.ControlSurface.HostBridge);
            Assert.False(window.HostDialogRoutingEnabled);
            Assert.False(window.ControlSurface.RoutePendingRequestsToHostBridge);
            Assert.Contains(window.DebugLogEntries, entry => entry.Contains("sample host initialized", StringComparison.Ordinal));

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
            var window = new MainWindow(new SampleHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false));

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
            var window = new MainWindow(new SampleHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false));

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
        var externalRequest = new OpenCodeExternalOpenRequest(OpenCodeExternalOpenKind.Url, "https://example.test", "Example");

        await bridge.OpenExternalAsync(externalRequest);

        Assert.Equal(externalRequest, opened);
        Assert.Contains(log, entry => entry.Contains("bridge external open", StringComparison.Ordinal));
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
}
