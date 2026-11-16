using Avalonia.Controls;
using Avalonia.Threading;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls.Tests;

public sealed partial class OpenCodeControlTests
{
    [Fact]
    public async Task ColdSettledTranscriptPreparesBeforePublicationWithoutBlockingInput()
    {
        await _session.Dispatch(async () =>
        {
            var renderer = new ControlledControlMarkdownRenderer();
            var session = FakeSession.CreateReady();
            session.Capabilities = session.Capabilities with { SupportsMarkdown = true };
            var prompt = WorkingRow("prepare-prompt", OpenCodeMessageRole.User);
            var hidden = WorkingRow("prepare-hidden", kind: OpenCodeTranscriptSemanticRowKind.Working);
            hidden = hidden with { Message = hidden.Message with { Parts = [new OpenCodeTextMessagePart("# Hidden body", OpenCodeTextFormat.Markdown)] } };
            var final = WorkingRow("prepare-final", kind: OpenCodeTranscriptSemanticRowKind.Final);
            final = final with { Message = final.Message with { Parts = [new OpenCodeTextMessagePart("# Prepared final", OpenCodeTextFormat.Markdown)] } };
            session.Messages = [prompt.Message, hidden.Message, final.Message];
            session.TranscriptBaseline = new([]) { CurrentRows = [prompt, hidden, final] };
            var control = new OpenCodeControl(renderer.Render) { Session = session };
            await using var mount = MountControlForPresentation(control, session);
            try
            {
                var call = await renderer.WaitForStartAsync("# Prepared final");
                Assert.False(call.StartedOnUiThread);
                var input = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                Dispatcher.UIThread.Post(() =>
                {
                    control.FindControl<TextBox>("ComposerTextBox")!.Text = "Still responsive";
                    input.SetResult();
                }, DispatcherPriority.Input);
                await input.Task.WaitAsync(TimeSpan.FromSeconds(2));
                PublishHeadlessInputState();
                await WaitForLayoutAsync(2);
                var vm = Assert.IsType<OpenCodeControlViewModel>(control.DataContext);
                Assert.Empty(vm.Messages);
                Assert.DoesNotContain("# Hidden body", renderer.StartedMarkdown);
                var loading = control.FindControl<TextBlock>("TranscriptPreparationStatus");
                Assert.NotNull(loading);
                Assert.True(loading.IsEffectivelyVisible);
                Assert.Equal("Loading transcript...", loading.Text);

                call.Complete();
                await WaitUntilAsync(() => vm.GetMessage("prepare-final")?.TextBlocks.Any(block => block.Text == "Prepared final") == true,
                    TimeSpan.FromSeconds(5));
                await WaitForLayoutAsync(2);
                Assert.Equal(3, vm.Messages.Count);
                var working = Assert.Single(vm.Messages[1].Blocks).Working!;
                Assert.False(working.IsExpanded);
                Assert.Empty(working.Messages);
                Assert.False(loading.IsEffectivelyVisible);
                Assert.Equal("Still responsive", control.FindControl<TextBox>("ComposerTextBox")!.Text);
                Assert.Equal(1, renderer.StartCount);
            }
            finally { await renderer.ReleaseAllAndDrainAsync(); }
            return true;
        }, CancellationToken.None);
    }
}
