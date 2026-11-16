using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenCodeAvalonia.Controls;
using OpenCodeAvalonia.Testing;
using System.Text.Json.Nodes;

namespace OpenCodeAvalonia.Runtime.Tests;

[Collection(RuntimeHeadlessCollection.Name)]
public sealed class NativeTurnPresentationTests(RuntimeHeadlessFixture fixture)
{
    private readonly SharedHeadlessTestSession _headless = fixture.Headless;

    [Theory]
    [InlineData(900, false)]
    [InlineData(900, true)]
    [InlineData(360, false)]
    [InlineData(360, true)]
    public async Task LiveWorkRemainsVisibleUntilTurnCompletionThenUsesExistingDisclosure(double width, bool dark)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var server = NativeWorkingProjectionTests.ActiveFixture();
        await using var session = server.Session();
        await session.InitializeAsync(deadline.Token);
        await _headless.Dispatch(async () =>
        {
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            var errors = new List<string>();
            control.ErrorRaised += (_, args) => errors.Add(args.Message);
            var window = new Window { Width = width, Height = 700, Content = control,
                RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light };
            async Task LayoutAsync()
            {
                // Mount/layout establishes the presentation lifetime before its
                // finite preparation can be drained; a drain is not a mount API.
                window.UpdateLayout();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                await NativePresentationTestHelpers.DrainPreparedTranscriptAsync(control, deadline.Token);
                await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
                window.UpdateLayout();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
            }
            Button[] WorkingButtons() => window.GetVisualDescendants().OfType<Button>()
                .Where(button => button.Name == "WorkingDetailToggleButton" && button.IsEffectivelyVisible).ToArray();
            bool WorkIsVisible() => window.GetVisualDescendants().OfType<TextBlock>()
                .Any(text => text.IsEffectivelyVisible && text.Text == "Live work remains visible");
            try
            {
                window.Show(); await LayoutAsync();
                Assert.Empty(WorkingButtons());
                Assert.Empty(errors);
                Assert.True(WorkIsVisible());

                await NativeWorkingProjectionTests.EndProviderStepAsync(session, server, deadline.Token);
                await LayoutAsync();
                Assert.Empty(WorkingButtons());
                Assert.True(WorkIsVisible());

                // Runtime observers have independent delivery lanes. Runtime settlement alone
                // does not mean the control observer has published its terminal UI state.
                var controlReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                control.SessionStateChanged += (_, args) =>
                {
                    if (args.State == OpenCodeSessionState.Ready) controlReady.TrySetResult();
                };
                await NativeWorkingProjectionTests.ApplyEventAsync(session, server,
                    NativeWire.Event("session.execution.succeeded", NativeWire.Data(), 6, directory: null), deadline.Token);
                await controlReady.Task.WaitAsync(deadline.Token);
                await LayoutAsync();
                var toggle = Assert.Single(WorkingButtons());
                Assert.False(WorkIsVisible());
                toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await LayoutAsync();
                Assert.True(WorkIsVisible());
            }
            finally { await control.ShutdownAsync(); window.Close(); }
        }, deadline.Token);
    }

    [Theory]
    [InlineData(900, false)]
    [InlineData(900, true)]
    [InlineData(360, false)]
    [InlineData(360, true)]
    public async Task CompletedNativeTurnsRenderOnlyContentRails(double width, bool dark)
    {
        using var server = new NativeSessionFixture();
        var entries = new List<JsonObject>();
        for (var turn = 0; turn < 2; turn++)
        {
            var user = new JsonObject
            {
                ["id"] = $"msg_user_{turn}", ["type"] = "user", ["text"] = $"Prompt {turn}",
                ["time"] = new JsonObject { ["created"] = turn * 3 + 1 },
            };
            var assistant = NativeWire.Assistant($"msg_answer_{turn}", $"Answer {turn}");
            assistant["finish"] = "stop";
            assistant["time"]!["completed"] = turn * 3 + 2;
            var idle = new JsonObject
            {
                ["id"] = $"msg_idle_{turn}", ["type"] = "idle", ["outcome"] = "succeeded",
                ["time"] = new JsonObject { ["created"] = turn * 3 + 3 },
            };
            entries.Add(NativeWire.Entry(turn * 3 + 1, user));
            entries.Add(NativeWire.Entry(turn * 3 + 2, assistant));
            entries.Add(NativeWire.Entry(turn * 3 + 3, idle));
        }
        server.Transcript = NativeWire.Transcript(6, entries.ToArray());
        await using var session = server.Session();
        await session.InitializeAsync();

        await _headless.Dispatch(async () =>
        {
            var control = new OpenCodeControl
            {
                StartupMode = OpenCodeControlStartupMode.HostManaged,
                Session = session,
            };
            var errors = new List<string>();
            control.ErrorRaised += (_, args) => errors.Add(args.Message);
            var window = new Window
            {
                Width = width, Height = 700, Content = control,
                RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light,
            };
            try
            {
                window.Show();
                window.UpdateLayout();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                await NativePresentationTestHelpers.DrainPreparedTranscriptAsync(control);
                await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
                window.UpdateLayout();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);

                var rails = window.GetVisualDescendants().OfType<Border>()
                    .Where(border => border.Name == "TranscriptMessageRail" && border.IsEffectivelyVisible).ToArray();
                Assert.Empty(errors);
                Assert.Equal(4, rails.Length); // Two user/answer pairs, never two extra empty system rails.
                Assert.All(rails, rail => Assert.True(rail.Bounds.Height >= 20));
            }
            finally
            {
                await control.ShutdownAsync();
                window.Close();
            }
        }, CancellationToken.None);
    }

}
