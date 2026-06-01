using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace OpenCodeAvalonia.Controls.Tests;

public sealed partial class OpenCodeControlTests
{
    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task SelectableRichProseTextRendersHeadingAndBodyInlinesWithoutTextFallback()
    {
        await _session.Dispatch(async () =>
        {
            var sourceBlocks = new[]
            {
                new OpenCodeTextBlockViewItem(
                    "msg-rich-prose",
                    OpenCodeTextBlockKind.Heading,
                    "AdapterHead",
                    1,
                    null,
                    string.Empty,
                    null,
                    Array.Empty<OpenCodeCodeLineViewItem>(),
                    Array.Empty<OpenCodeExternalTargetViewItem>()),
                OpenCodeTextBlockViewItem.CreateParagraph("msg-rich-prose", "AdapterBody wraps through alpha beta gamma delta AdapterEnd"),
            };
            var island = Assert.Single(OpenCodeTextBlockViewItem.CreateSelectableRenderBlocks(sourceBlocks));
            var block = new SelectableRichProseText
            {
                Width = 170,
                Background = Brushes.Transparent,
                Blocks = island.RichProseBlocks,
                FontSize = 16,
                LineHeight = 20,
                TextWrapping = TextWrapping.Wrap,
            };
            var window = CreateSelectableTextWindow(block);

            window.Show();
            await Task.Delay(75);
            await WaitForLayoutAsync(3);

            Assert.Null(block.Text);
            Assert.NotNull(block.Inlines);
            Assert.Contains(block.Inlines!.OfType<Run>(), run => string.Equals(run.Text, "AdapterHead\n", StringComparison.Ordinal) && run.FontWeight == FontWeight.SemiBold);
            Assert.Contains(block.Inlines!.OfType<Run>(), run => NormalizeNewlines(run.Text)?.Contains("AdapterBody", StringComparison.Ordinal) == true);
            Assert.DoesNotContain(block.Inlines!, inline => inline is LineBreak);
            Assert.True(block.Inlines!.OfType<Run>().Count(run => NormalizeNewlines(run.Text)?.EndsWith('\n') == true) >= sourceBlocks.Length - 1);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task NativePointerSelectionSpansPlainWrappedText()
    {
        await _session.Dispatch(async () =>
        {
            const string text = "PlainStart wraps through alpha beta gamma delta epsilon zeta eta theta iota kappa PlainEnd tail";
            var block = CreateWrappedSelectableTextBlock();
            block.Text = text;

            var window = CreateSelectableTextWindow(block);
            window.Show();
            await Task.Delay(75);
            await WaitForLayoutAsync(3);

            await AssertNativeDragSelectionAsync(window, block, text, "PlainStart", "PlainEnd", expectedWrapped: true);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task NativePointerSelectionSpansUniformRichWrappedRuns()
    {
        await _session.Dispatch(async () =>
        {
            var block = CreateWrappedSelectableTextBlock();
            block.Text = null;
            block.Inlines = new InlineCollection
            {
                new Run("RichStart wraps through alpha beta gamma delta epsilon zeta eta theta "),
                new Run("RichBody continues through iota kappa lambda RichEnd tail"),
            };

            const string text = "RichStart wraps through alpha beta gamma delta epsilon zeta eta theta RichBody continues through iota kappa lambda RichEnd tail";
            var window = CreateSelectableTextWindow(block);
            window.Show();
            await Task.Delay(75);
            await WaitForLayoutAsync(3);

            await AssertNativeDragSelectionAsync(window, block, text, "RichStart", "RichEnd", expectedWrapped: true);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task NativePointerSelectionSpansBoldHeadingRichWrappedRuns()
    {
        await _session.Dispatch(async () =>
        {
            var block = CreateWrappedSelectableTextBlock();
            block.Text = null;
            block.Inlines = new InlineCollection
            {
                new Run("HeadKey ") { FontWeight = FontWeight.Bold },
                new Run("BodyAlpha wraps through beta gamma delta epsilon zeta eta theta BodyOmega tail"),
            };

            const string text = "HeadKey BodyAlpha wraps through beta gamma delta epsilon zeta eta theta BodyOmega tail";
            var window = CreateSelectableTextWindow(block);
            window.Show();
            await Task.Delay(75);
            await WaitForLayoutAsync(3);

            await AssertNativeDragSelectionAsync(window, block, text, "HeadKey", "BodyOmega", expectedWrapped: true);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task NativePointerSelectionSpansLargerBoldHeadingRichWrappedRuns()
    {
        await _session.Dispatch(async () =>
        {
            var block = CreateWrappedSelectableTextBlock();
            block.Text = null;
            block.Inlines = new InlineCollection
            {
                new Run("BigHead ") { FontSize = 22, FontWeight = FontWeight.Bold },
                new Run("BigBody wraps through beta gamma delta epsilon zeta eta theta BigOmega tail"),
            };

            const string text = "BigHead BigBody wraps through beta gamma delta epsilon zeta eta theta BigOmega tail";
            var window = CreateSelectableTextWindow(block);
            window.Show();
            await Task.Delay(75);
            await WaitForLayoutAsync(3);

            await AssertNativeDragSelectionAsync(window, block, text, "BigHead", "BigOmega", expectedWrapped: true);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task NativePointerSelectionSpansSplitListPrefixRichWrappedRuns()
    {
        await _session.Dispatch(async () =>
        {
            var block = CreateWrappedSelectableTextBlock();
            block.Text = null;
            block.Inlines = new InlineCollection
            {
                new Run("•"),
                new Run(" "),
                new Run("ListAlpha") { FontWeight = FontWeight.Bold },
                new Run(" wraps through beta gamma delta epsilon zeta eta theta ListOmega tail"),
            };

            const string text = "• ListAlpha wraps through beta gamma delta epsilon zeta eta theta ListOmega tail";
            var window = CreateSelectableTextWindow(block);
            window.Show();
            await Task.Delay(75);
            await WaitForLayoutAsync(3);

            await AssertNativeDragSelectionAsync(window, block, text, "•", "ListOmega", expectedWrapped: true);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    private static SelectableTextBlock CreateWrappedSelectableTextBlock()
    {
        return new SelectableTextBlock
        {
            Width = 170,
            Background = Brushes.Transparent,
            FontSize = 16,
            TextWrapping = TextWrapping.Wrap,
        };
    }

    private static Window CreateSelectableTextWindow(SelectableTextBlock block)
    {
        return new Window
        {
            Width = 260,
            Height = 620,
            Content = new Border
            {
                Background = Brushes.Transparent,
                Padding = new Thickness(16, 96, 16, 16),
                Child = block,
            },
        };
    }

    private static async Task AssertNativeDragSelectionAsync(
        Window window,
        SelectableTextBlock block,
        string expectedText,
        string startToken,
        string endToken,
        bool expectedWrapped)
    {
        Assert.True(block.Bounds.Width > 0, "Selectable text must be laid out before dragging.");
        Assert.True(block.Bounds.Height > 0, "Selectable text must be laid out before dragging.");
        Assert.True(!expectedWrapped || block.TextLayout.TextLines.Count > 1, $"Expected wrapped text layout for '{expectedText}'.");

        var startIndex = expectedText.IndexOf(startToken, StringComparison.Ordinal);
        Assert.True(startIndex >= 0, $"Missing start token '{startToken}'.");
        var endTokenStart = expectedText.IndexOf(endToken, StringComparison.Ordinal);
        Assert.True(endTokenStart >= 0, $"Missing end token '{endToken}'.");
        var start = GetValidatedGlyphPoint(window, block, startIndex, startToken.Length, leadingEdge: true);
        var end = GetValidatedGlyphPoint(window, block, endTokenStart, endToken.Length, leadingEdge: false);

        window.MouseMove(start, RawInputModifiers.None);
        await WaitForLayoutAsync(1);
        window.MouseDown(start, MouseButton.Left, RawInputModifiers.LeftMouseButton);
        await WaitForLayoutAsync(1);
        Assert.True(block.IsFocused, "Pointer press should focus the native selectable text owner without test pre-focus.");
        window.MouseMove(end, RawInputModifiers.LeftMouseButton);
        await WaitForLayoutAsync(1);
        window.MouseUp(end, MouseButton.Left, RawInputModifiers.None);
        await WaitForLayoutAsync(2);

        var selectedText = NormalizeNewlines(block.SelectedText);
        Assert.False(string.IsNullOrWhiteSpace(selectedText));
        Assert.NotNull(selectedText);
        Assert.Contains(startToken, selectedText!, StringComparison.Ordinal);
        Assert.Contains(endToken, selectedText!, StringComparison.Ordinal);
        Assert.Equal(selectedText, await CopySelectedTextThroughKeyboardAsync(window));
    }

    private static Point GetValidatedGlyphPoint(
        Window window,
        SelectableTextBlock block,
        int tokenStart,
        int tokenLength,
        bool leadingEdge)
    {
        var glyphBounds = block.TextLayout.HitTestTextRange(tokenStart, tokenLength)
            .Where(rect => rect.Width > 0 && rect.Height > 0)
            .ToArray();
        var glyphRect = glyphBounds.Length == 0
            ? block.TextLayout.HitTestTextPosition(leadingEdge ? tokenStart : tokenStart + tokenLength - 1)
            : leadingEdge ? glyphBounds.First() : glyphBounds.Last();
        Assert.True(glyphRect.Width > 0 && glyphRect.Height > 0, $"Expected text layout to expose a positive rectangle for token range {tokenStart}..{tokenStart + tokenLength}. Lines={string.Join(";", block.TextLayout.TextLines.Select(line => $"{line.FirstTextSourceIndex}+{line.Length}@{line.Height}"))}.");
        var localPoint = new Point(
            glyphRect.X + (glyphRect.Width * (leadingEdge ? 0.01 : 0.99)),
            glyphRect.Y + (glyphRect.Height / 2));

        var hitPoint = localPoint;
        var layoutHit = block.TextLayout.HitTestPoint(hitPoint);
        Assert.InRange(layoutHit.TextPosition, tokenStart, tokenStart + tokenLength);

        var windowPoint = block.TranslatePoint(localPoint, window);
        Assert.NotNull(windowPoint);
        var ownerHit = window.InputHitTest(windowPoint!.Value);
        Assert.True(
            ownerHit is Visual visual && (ReferenceEquals(visual, block) || visual.GetVisualAncestors().Contains(block)),
            $"Expected glyph point for token range {tokenStart}..{tokenStart + tokenLength} to hit selectable owner, but hit '{ownerHit?.GetType().Name ?? "<null>"}'. Local={localPoint}, Window={windowPoint.Value}, Glyph={glyphRect}, BlockBounds={block.Bounds}.");
        return windowPoint.Value;
    }
}
