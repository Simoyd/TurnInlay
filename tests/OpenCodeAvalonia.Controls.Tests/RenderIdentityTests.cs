using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls.Tests;

public sealed class RenderIdentityTests
{
    [Fact]
    public void SharedWorkspaceStatusBrushesAreDispatcherIndependent()
    {
        foreach (var name in new[] { "StatusTextDefaultBrush", "StatusTextErrorBrush" })
        {
            var field = typeof(OpenCodeWorkspaceSelector).GetField(name, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
            Assert.IsType<Avalonia.Media.Immutable.ImmutableSolidColorBrush>(field.GetValue(null));
        }
    }

    private static readonly OpenCodeMessageRenderOptions Options = new(
        false, true, true, true, false, true, true, true,
        new HashSet<string>(), OpenCodeTranscriptToolReplacementContext.Empty);

    [Fact]
    public void ReconstructedEquivalentToolResultsKeepMountedBlocks()
    {
        var first = ToolMessage("unchanged");
        var second = ToolMessage("unchanged");
        var firstFingerprint = Fingerprint(first);
        Assert.Equal(firstFingerprint, Fingerprint(second));
        var item = new OpenCodeMessageViewItem(first.Id);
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

    private static OpenCodeMessage ToolMessage(string text, string bytes = "YQ==") => new(
        "message", OpenCodeMessageRole.Assistant, DateTimeOffset.UnixEpoch,
        [new OpenCodeToolMessagePart("call", "read", OpenCodeToolStatus.Completed, "Read", "summary", null)
        {
            ResultContent = [new OpenCodeTextMessagePart(text), new OpenCodeFileMessagePart("", "text/plain", "file.txt")
            { RetainedFile = new(bytes, "text/plain", "file.txt") }],
        }], new(null, null), [], OpenCodeMessageActionAvailability.None);

    private static int Fingerprint(OpenCodeMessage message) => OpenCodeMessageRenderState.ComputeFingerprint(message, Options, false);
    private static OpenCodeMessageRenderState Render(OpenCodeMessage message) => OpenCodeMessageRenderState.Create(
        message, Options, Fingerprint(message), false, request => OpenCodeMarkdownRenderer.Render(request.Markdown), _ => { }, _ => { });
}
