using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace OpenCodeAvalonia.Controls.Tests;

public sealed partial class OpenCodeControlTests
{
    [Fact]
    public void BalancedMiddleSelectionRanksBothHalfBudgetsBeforeResidualAndUsesStableTieOrder()
    {
        Assert.Equal(
            (2, 2),
            BalancedMiddleTextTrimming.SelectEndpointCounts([1, 2, 2, 2, 3, 1], 7));
        Assert.Equal(
            (2, 2),
            BalancedMiddleTextTrimming.SelectEndpointCounts([1, 2, 2, 2, 3, 1], 8));
        Assert.Equal(
            (2, 2),
            BalancedMiddleTextTrimming.SelectEndpointCounts([1, 3, 2, 2, 2, 1], 7));
        Assert.Equal(
            (1, 2),
            BalancedMiddleTextTrimming.SelectEndpointCounts([2, 2, 4, 1], 7));
        Assert.Equal(
            (2, 1),
            BalancedMiddleTextTrimming.SelectEndpointCounts([1, 4, 2, 2], 7));
        Assert.Equal(
            (1, 2),
            BalancedMiddleTextTrimming.SelectEndpointCounts([1, 1, 1, 1], 3));

        var narrower = BalancedMiddleTextTrimming.SelectEndpointCounts([1, 1, 1, 2, 1], 3);
        var wider = BalancedMiddleTextTrimming.SelectEndpointCounts([1, 1, 1, 2, 1], 4);
        Assert.Equal((2, 1), narrower);
        Assert.Equal((1, 2), wider);
    }

    [Fact]
    public async Task BalancedMiddleTextBlockUsesCurrentWidthWithoutResizeHistoryAndRestoresExactFit()
    {
        await _session.Dispatch(async () =>
        {
            const string source = "↳ Read: WiWiWiWiWiWiWiWi/e\u0301/😀/middle/WWWWWWWW/ending/ActivityFile.cs";
            var activity = CreateBalancedTextBlock(source, 1400);
            var window = new Window { Width = 1500, Height = 180, Content = activity };

            window.Show();
            await WaitForLayoutAsync(4);

            var fullLine = Assert.Single(activity.TextLayout.TextLines);
            var exactFitWidth = fullLine.WidthIncludingTrailingWhitespace;
            Assert.False(fullLine.HasCollapsed);
            Assert.Equal(source, ReadRenderedText(activity));

            activity.Width = exactFitWidth;
            await WaitForLayoutAsync(4);
            Assert.False(Assert.Single(activity.TextLayout.TextLines).HasCollapsed);
            Assert.Equal(source, ReadRenderedText(activity));

            activity.Width = exactFitWidth - 2;
            await WaitForLayoutAsync(4);
            AssertBalancedCollapsedText(source, ReadRenderedText(activity));

            var repeatedWidth = exactFitWidth * 0.46;
            activity.Width = repeatedWidth;
            await WaitForLayoutAsync(4);
            var first = ReadRenderedText(activity);
            AssertBalancedCollapsedText(source, first);

            activity.Width = exactFitWidth * 0.71;
            await WaitForLayoutAsync(4);
            AssertBalancedCollapsedText(source, ReadRenderedText(activity));

            activity.Width = repeatedWidth;
            await WaitForLayoutAsync(4);
            Assert.Equal(first, ReadRenderedText(activity));

            var fresh = CreateBalancedTextBlock(source, repeatedWidth);
            window.Content = fresh;
            await WaitForLayoutAsync(4);
            Assert.Equal(first, ReadRenderedText(fresh));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task BalancedMiddleTextBlockCanSubstituteCompleteMultiRunEndpointsAtMeasuredWidthThresholds()
    {
        await _session.Dispatch(async () =>
        {
            var activity = new TextBlock
            {
                Width = 500,
                FontSize = 12,
                TextTrimming = BalancedMiddleTextTrimming.Instance,
                TextWrapping = TextWrapping.NoWrap,
            };
            activity.Inlines!.Add(new Run("i") { FontSize = 12 });
            activity.Inlines.Add(new Run("i") { FontSize = 12 });
            activity.Inlines.Add(new Run("i") { FontSize = 12 });
            activity.Inlines.Add(new Run("i") { FontSize = 12 });
            activity.Inlines.Add(new Run("i") { FontSize = 12 });
            activity.Inlines.Add(new Run("W") { FontSize = 24 });
            activity.Inlines.Add(new Run("i") { FontSize = 12 });
            var window = new Window { Width = 600, Height = 180, Content = activity };

            window.Show();
            await WaitForLayoutAsync(4);
            var fullWidth = Assert.Single(activity.TextLayout.TextLines).WidthIncludingTrailingWhitespace;
            (int Prefix, int Suffix)? previous = null;
            var substitutionObserved = false;
            var transitions = new List<string>();
            string? lastCollapsed = null;

            for (var width = 1d; width < fullWidth; width += 0.5)
            {
                activity.Width = width;
                await WaitForLayoutAsync(1);
                var collapsed = ReadRenderedText(activity);
                if (collapsed.Count(static character => character == '\u2026') != 1)
                {
                    continue;
                }

                var parts = collapsed.Split('\u2026');
                if (parts[0].Length == 0 || parts[1].Length == 0)
                {
                    continue;
                }

                if (!string.Equals(lastCollapsed, collapsed, StringComparison.Ordinal))
                {
                    transitions.Add($"{width:0.0}:{collapsed}");
                    lastCollapsed = collapsed;
                }

                var current = (parts[0].Length, parts[1].Length);
                if (previous is { } prior
                    && (current.Item1 < prior.Prefix || current.Item2 < prior.Suffix))
                {
                    substitutionObserved = true;
                    break;
                }

                previous = current;
            }

            Assert.True(substitutionObserved, $"Expected complete endpoint substitution; transitions={string.Join(",", transitions)}.");
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task BalancedMiddleTextBlockUsesEmptyEllipsisOnlyAndEndpointClusterTinyWidthRanges()
    {
        await _session.Dispatch(async () =>
        {
            const string source = "AWWWWWWWWZ";
            var activity = CreateBalancedTextBlock(source, 400);
            var window = new Window { Width = 500, Height = 180, Content = activity };

            window.Show();
            await WaitForLayoutAsync(4);

            var symbolWidth = await MeasureCurrentTextWidthAsync(activity, "…");
            var firstWidth = await MeasureCurrentTextWidthAsync(activity, "A");
            var lastWidth = await MeasureCurrentTextWidthAsync(activity, "Z");
            activity.Text = source;

            activity.Width = symbolWidth * 0.5;
            await WaitForLayoutAsync(4);
            Assert.True(Assert.Single(activity.TextLayout.TextLines).HasCollapsed);
            Assert.Equal(string.Empty, ReadRenderedText(activity));

            activity.Width = symbolWidth + Math.Min(firstWidth, lastWidth) * 0.5;
            await WaitForLayoutAsync(4);
            Assert.Equal("…", ReadRenderedText(activity));

            activity.Width = symbolWidth + firstWidth + lastWidth + 0.1;
            await WaitForLayoutAsync(4);
            Assert.Equal("A…Z", ReadRenderedText(activity));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task BalancedMiddleTextBlockPreservesClustersFallbackRunsAndNativeBidiFinalization()
    {
        await _session.Dispatch(async () =>
        {
            var cases = new[]
            {
                "e\u0301AAAAAAAo\u0308",
                "😀AAAAAAA🚀",
                "👩‍💻AAAAAAA👨‍🔧",
                "✈️AAAAAAA☕️",
                "office-affinity-ffi-suffix",
            };
            var activity = CreateBalancedTextBlock(cases[0], 500);
            var host = new Border { Child = activity };
            var window = new Window { Width = 650, Height = 180, Content = host };

            window.Show();
            await WaitForLayoutAsync(4);

            foreach (var source in cases)
            {
                activity.FlowDirection = FlowDirection.LeftToRight;
                activity.Text = source;
                activity.Width = 500;
                await WaitForLayoutAsync(3);
                var fullWidth = Assert.Single(activity.TextLayout.TextLines).WidthIncludingTrailingWhitespace;
                activity.Width = fullWidth * 0.55;
                await WaitForLayoutAsync(3);

                var collapsed = ReadRenderedText(activity);
                AssertBalancedCollapsedText(source, collapsed);
                AssertRetainsOnlyCompleteTextElements(source, collapsed);
            }

            const string fallbackSource = "A漢🙂العربيةWWWWWWZ";
            activity.FlowDirection = FlowDirection.LeftToRight;
            activity.Text = fallbackSource;
            activity.Width = 500;
            await WaitForLayoutAsync(3);
            var fullFallbackLine = Assert.Single(activity.TextLayout.TextLines);
            Assert.True(fullFallbackLine.TextRuns.OfType<ShapedTextRun>().Count() > 1, "The Linux headless fixture should establish a real fallback/multi-run seam.");
            activity.Width = fullFallbackLine.WidthIncludingTrailingWhitespace * 0.58;
            await WaitForLayoutAsync(3);
            AssertBalancedCollapsedText(fallbackSource, ReadRenderedText(activity));

            const string rtlSource = "אבגדהוזחטיכלמנסעפצקרשת";
            activity.ClearValue(Visual.FlowDirectionProperty);
            host.FlowDirection = FlowDirection.RightToLeft;
            activity.Text = rtlSource;
            activity.Width = 500;
            await WaitForLayoutAsync(3);
            var rtlWidth = Assert.Single(activity.TextLayout.TextLines).WidthIncludingTrailingWhitespace;
            activity.Width = rtlWidth * 0.55;
            await WaitForLayoutAsync(3);
            var rtlRuns = Assert.Single(activity.TextLayout.TextLines).TextRuns;
            Assert.Equal(1, rtlRuns.Count(run => run.Text.Span.SequenceEqual("…")));
            Assert.All(rtlRuns.OfType<ShapedTextRun>(), run => Assert.True((run.BidiLevel & 1) == 1));

            const string mixedSource = "LTR e\u0301 — עברית — 👩‍💻 END";
            activity.Text = mixedSource;
            activity.Width = 500;
            await WaitForLayoutAsync(3);
            var mixedWidth = Assert.Single(activity.TextLayout.TextLines).WidthIncludingTrailingWhitespace;
            activity.Width = mixedWidth * 0.62;
            await WaitForLayoutAsync(3);
            var mixedLine = Assert.Single(activity.TextLayout.TextLines);
            Assert.True(mixedLine.HasCollapsed);
            Assert.Equal(1, mixedLine.TextRuns.Count(run => run.Text.Span.SequenceEqual("…")));
            Assert.Contains(mixedLine.TextRuns.OfType<ShapedTextRun>(), run => (run.BidiLevel & 1) == 0);
            Assert.Contains(mixedLine.TextRuns.OfType<ShapedTextRun>(), run => (run.BidiLevel & 1) == 1);
            var mixedVisualRuns = ReadRenderedText(activity);
            Assert.Contains("👩", mixedVisualRuns, StringComparison.Ordinal);
            Assert.Contains("💻", mixedVisualRuns, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    private static TextBlock CreateBalancedTextBlock(string text, double width)
    {
        return new TextBlock
        {
            Width = width,
            FontFamily = new FontFamily("DejaVu Sans"),
            FontSize = 16,
            Text = text,
            TextTrimming = BalancedMiddleTextTrimming.Instance,
            TextWrapping = TextWrapping.NoWrap,
        };
    }

    private static async Task<double> MeasureCurrentTextWidthAsync(TextBlock textBlock, string text)
    {
        textBlock.Text = text;
        textBlock.Width = 400;
        await WaitForLayoutAsync(3);
        return Assert.Single(textBlock.TextLayout.TextLines).WidthIncludingTrailingWhitespace;
    }

    private static void AssertBalancedCollapsedText(string source, string collapsed)
    {
        Assert.Equal(1, collapsed.Count(static character => character == '\u2026'));
        var parts = collapsed.Split('\u2026');
        Assert.Equal(2, parts.Length);
        Assert.NotEmpty(parts[0]);
        Assert.NotEmpty(parts[1]);
        Assert.StartsWith(parts[0], source, StringComparison.Ordinal);
        Assert.EndsWith(parts[1], source, StringComparison.Ordinal);
    }

    private static void AssertRetainsOnlyCompleteTextElements(string source, string collapsed)
    {
        var sourceElements = ReadTextElements(source).ToHashSet(StringComparer.Ordinal);
        foreach (var element in ReadTextElements(collapsed).Where(static element => element != "…"))
        {
            Assert.True(sourceElements.Contains(element), $"Retained text element {element} was not complete in source {source}; collapsed={collapsed}.");
        }
    }

    private static IEnumerable<string> ReadTextElements(string value)
    {
        var enumerator = StringInfo.GetTextElementEnumerator(value);
        while (enumerator.MoveNext())
        {
            yield return enumerator.GetTextElement();
        }
    }
}
