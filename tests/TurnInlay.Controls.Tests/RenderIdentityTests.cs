using TurnInlay.Core;

namespace TurnInlay.Controls.Tests;

public sealed class RenderIdentityTests
{
    [Fact]
    public void SharedWorkspaceStatusBrushesAreDispatcherIndependent()
    {
        foreach (var name in new[] { "StatusTextDefaultBrush", "StatusTextErrorBrush" })
        {
            var field = typeof(TurnInlayWorkspaceSelector).GetField(name, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
            Assert.IsType<Avalonia.Media.Immutable.ImmutableSolidColorBrush>(field.GetValue(null));
        }
    }

    private static readonly TurnInlayMessageRenderOptions Options = new(
        false, true, true, true, false, true, true, true,
        new HashSet<string>(), TurnInlayTranscriptToolReplacementContext.Empty);

    [Fact]
    public void ReconstructedEquivalentToolResultsKeepMountedBlocks()
    {
        var first = ToolMessage("unchanged");
        var second = ToolMessage("unchanged");
        var firstFingerprint = Fingerprint(first);
        Assert.Equal(firstFingerprint, Fingerprint(second));
        var item = new TurnInlayMessageViewItem(first.Id);
        Assert.True(item.Apply(Render(first)));
        var blocks = item.Blocks;
        var notifications = 0;
        item.PropertyChanged += (_, _) => notifications++;
        Assert.False(item.Apply(Render(second)));
        Assert.Same(blocks, item.Blocks);
        Assert.Equal(0, notifications);
    }

    [Fact]
    public void ChangedToolResultTextAndRetainedBytesInvalidateRendering()
    {
        Assert.NotEqual(Fingerprint(ToolMessage("before")), Fingerprint(ToolMessage("after")));
        Assert.NotEqual(Fingerprint(ToolMessage("same", "YQ==")), Fingerprint(ToolMessage("same", "Yg==")));
        Assert.Equal(Fingerprint(ToolMessage("same", new string('a', 100_000))),
            Fingerprint(ToolMessage("same", new string('a', 100_000))));
    }

    private static TurnInlayMessage ToolMessage(string text, string bytes = "YQ==") => new(
        "message", TurnInlayMessageRole.Assistant, DateTimeOffset.UnixEpoch,
        [new TurnInlayToolMessagePart("call", "read", TurnInlayToolStatus.Completed, "Read", "summary", null)
        {
            ResultContent = [new TurnInlayTextMessagePart(text), new TurnInlayFileMessagePart("", "text/plain", "file.txt")
            { RetainedFile = new(bytes, "text/plain", "file.txt") }],
        }], new(null, null), [], TurnInlayMessageActionAvailability.None);

    private static int Fingerprint(TurnInlayMessage message) => TurnInlayMessageRenderState.ComputeFingerprint(message, Options, false);
    private static TurnInlayMessageRenderState Render(TurnInlayMessage message) => TurnInlayMessageRenderState.Create(
        message, Options, Fingerprint(message), false, request => TurnInlayMarkdownRenderer.Render(request.Markdown), _ => { }, _ => { });
}
