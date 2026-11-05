using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls.Tests;

public sealed class PromptContinuityShapingTests(BalancedMiddleSkiaShapingTests.HeadlessFixture fixture)
    : IClassFixture<BalancedMiddleSkiaShapingTests.HeadlessFixture>
{
    [Fact]
    public async Task UnicodeRichKeyboardRecallAndBlankLineAppendUseRealShaping()
    {
        await fixture.Headless.Dispatch(async () =>
        {
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var draft = new OpenCodeEditablePrompt("😀 文 @same @same", [
                new OpenCodePromptSkillPart("one", new("@same", 5, 10)),
                new OpenCodePromptSkillPart("two", new("@same", 11, 16)),
                new OpenCodePromptFilePart("data:text/plain;base64,Y2FwdHVyZWQ=", "text/plain", "original.txt") { SourceUri = "file:///fixture/original.txt" },
            ]);
            try
            {
                window.Show();
                await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
                control.SetPromptHistory([draft]);
                control.FocusComposer();
                window.KeyPress(Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null);
                await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
                Assert.True(OpenCodeEditablePrompts.Equal(draft, control.GetDraft()));
                control.AppendDraft(draft);
                Assert.Equal(draft.Text + "\n\n" + draft.Text, control.GetDraft().Text);
                Assert.Equal(draft.Text.Length + 7, OpenCodeEditablePrompts.Mention(control.GetDraft().Parts[3])!.Start);
                Assert.Equal(control.GetDraft().Text.Length, control.FindControl<TextBox>("ComposerTextBox")!.CaretIndex);
            }
            finally { window.Close(); await control.ResetAsync(); }
            return true;
        }, CancellationToken.None);
    }
}
