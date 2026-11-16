using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using OpenCodeAvalonia.Controls;
using System.Text.Json.Nodes;

namespace OpenCodeAvalonia.Runtime.Tests;

[Collection(RuntimeHeadlessCollection.Name)]
public sealed class NativeContextUsageTests(RuntimeHeadlessFixture fixture)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NativeAssistantUsageReachesContextHeaderFromLiveEventsAndHydration(bool hydrate)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var server = new NativeSessionFixture();
        var usage = NativeWire.Json("""{"input":125,"output":197,"reasoning":0,"cache":{"read":584192,"write":0}}""");
        var assistant = NativeWire.Assistant("msg_usage", "answer");
        if (hydrate) assistant["tokens"] = usage.DeepClone();
        server.Transcript = NativeWire.Transcript(1, NativeWire.Entry(1, assistant));
        server.Override = (path, _) => Task.FromResult<JsonNode?>(path == "/api/model" ? NativeWire.Json("""
            {"location":{"directory":"/native-fixture"},"data":[{"providerID":"fixture","id":"model","modelID":"model",
             "name":"Model","enabled":true,"variants":[],"capabilities":{"tools":true,"input":["text"],"output":["text"]},
             "time":{"released":0},"cost":[],"status":"active","limit":{"context":1050000,"output":4096}}]}
            """) : null);
        await using var session = server.Session();
        await session.InitializeAsync(deadline.Token);

        await fixture.Headless.Dispatch(async () =>
        {
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };
            try
            {
                window.Show();
                window.UpdateLayout();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                await NativePresentationTestHelpers.DrainPreparedTranscriptAsync(control, deadline.Token);
                await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
                window.UpdateLayout();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
                var header = control.FindControl<TextBlock>("ContextSizeTextBlock")!;
                Assert.True(header.IsEffectivelyVisible);

                if (!hydrate)
                {
                    Assert.Equal("--", header.Text);
                    var updated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    header.PropertyChanged += (_, args) =>
                    {
                        if (args.Property == TextBlock.TextProperty && header.Text == "585K (56%)") updated.TrySetResult();
                    };
                    var ended = NativeWire.Data("msg_usage");
                    ended["tokens"] = usage.DeepClone();
                    ended["finish"] = "stop";
                    server.Events.Send(NativeWire.Event("session.step.ended", ended, 2));
                    await updated.Task.WaitAsync(deadline.Token);
                }

                Assert.Equal("585K (56%)", header.Text);
            }
            finally { await control.ShutdownAsync(); window.Close(); }
        }, deadline.Token);
    }
}
