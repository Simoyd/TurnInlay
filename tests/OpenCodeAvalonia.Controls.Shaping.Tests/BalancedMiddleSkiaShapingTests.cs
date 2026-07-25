using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Threading;
using OpenCodeAvalonia.Testing;

namespace OpenCodeAvalonia.Controls.Tests;

public sealed class BalancedMiddleSkiaShapingTests : IClassFixture<BalancedMiddleSkiaShapingTests.HeadlessFixture>
{
    private static readonly FontFamily InterFamily = new("fonts:Inter#Inter");
    private readonly SharedHeadlessTestSession _session;

    public BalancedMiddleSkiaShapingTests(HeadlessFixture fixture)
    {
        _session = fixture.Headless;
    }

    [Fact]
    public async Task BalancedMiddleInterShapedSelectionMatchesIndependentExhaustiveObjective()
    {
        await _session.Dispatch(async () =>
        {
            var window = new Window { Width = 900, Height = 260 };
            window.Show();

            async Task<int> AssertFixtureAsync(string source, IReadOnlyList<double> fontSizes, bool exhaustive)
            {
                var activity = new TextBlock
                {
                    Width = 700,
                    FontFamily = InterFamily,
                    FontSize = 16,
                    TextTrimming = BalancedMiddleTextTrimming.Instance,
                    TextWrapping = TextWrapping.NoWrap,
                };
                for (var index = 0; index < source.Length; index++)
                {
                    activity.Inlines!.Add(new Run(source[index].ToString())
                    {
                        FontFamily = InterFamily,
                        FontSize = fontSizes[index],
                    });
                }

                var ellipsis = CreateInterTextBlock("…", 200);
                window.Content = new StackPanel { Children = { activity, ellipsis } };
                await WaitForLayoutAsync(4);

                var fullLine = Assert.Single(activity.TextLayout.TextLines);
                var shapedRuns = BalancedMiddleTextShapingOracle.ReadLogicalShapedRunsFromBounds(fullLine);
                Assert.Equal(source, string.Concat(shapedRuns.Select(static run => run.Text.ToString())));
                var clusters = BalancedMiddleTextShapingOracle.ReadLogicalShapedClusters(source, fullLine);
                Assert.Equal(source.Length, clusters.Sum(static cluster => cluster.Length));
                Assert.All(clusters, static cluster => Assert.True(cluster.Width > 0));
                var clusterWidths = clusters.Select(static cluster => cluster.Width).ToArray();
                var ellipsisWidth = Assert.Single(ellipsis.TextLayout.TextLines).WidthIncludingTrailingWhitespace;
                var maximumContentWidth = fullLine.WidthIncludingTrailingWhitespace - ellipsisWidth - 0.5;
                var minimumContentWidth = clusterWidths[0] + clusterWidths[^1] + 0.5;
                var budgets = exhaustive
                    ? EnumerateBudgets(minimumContentWidth, maximumContentWidth, 1d)
                    : new[] { clusterWidths[0] * 3 };
                var witnesses = 0;

                foreach (var contentWidth in budgets)
                {
                    if (contentWidth < minimumContentWidth || contentWidth > maximumContentWidth)
                    {
                        continue;
                    }

                    activity.Width = ellipsisWidth + contentWidth;
                    await WaitForLayoutAsync(2);
                    var collapsedLine = Assert.Single(activity.TextLayout.TextLines);
                    var collapsed = ReadRenderedText(activity);
                    AssertBalancedCollapsedText(source, collapsed);
                    var parts = collapsed.Split('…');
                    var symbolRun = Assert.Single(collapsedLine.TextRuns.OfType<ShapedTextRun>(), static run => run.Text.Span.SequenceEqual("…"));
                    var actualContentWidth = activity.TextLayout.MaxWidth - symbolRun.Size.Width;
                    var expected = BalancedMiddleTextShapingOracle.RankEndpointPairsIndependently(clusterWidths, actualContentWidth);
                    var expectedPrefixLength = clusters.Take(expected.PrefixCount).Sum(static cluster => cluster.Length);
                    var expectedSuffixLength = clusters.TakeLast(expected.SuffixCount).Sum(static cluster => cluster.Length);
                    Assert.True(
                        expectedPrefixLength == parts[0].Length && expectedSuffixLength == parts[1].Length,
                        $"Independent Inter objective mismatch: source={source}; requestedContent={contentWidth:0.###}; actualContent={actualContentWidth:0.###}; clusters={string.Join(',', clusterWidths.Select(static width => width.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)))}; expected={expectedPrefixLength}/{expectedSuffixLength}; actual={parts[0].Length}/{parts[1].Length}; collapsed={collapsed}.");
                    witnesses++;
                }

                return witnesses;
            }

            var proportionalWitnesses = await AssertFixtureAsync(
                "iWmZqX",
                [16, 27, 13, 22, 18, 16],
                exhaustive: true);
            Assert.True(proportionalWitnesses >= 8, $"Expected at least eight real Inter-shaped objective witnesses; saw {proportionalWitnesses}.");

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task BalancedMiddleSyntheticShapedClusterHasUnsplittableProductionCollapseTransition()
    {
        await _session.Dispatch(() =>
        {
            const string source = "AffMZ";
            var runProperties = new GenericTextRunProperties(
                new Typeface(InterFamily),
                16,
                foregroundBrush: Brushes.Black);
            var glyphTypeface = runProperties.Typeface.GlyphTypeface;
            Assert.Contains("Inter", glyphTypeface.FamilyName, StringComparison.OrdinalIgnoreCase);

            ushort GetRequiredGlyph(char character)
            {
                var glyph = glyphTypeface.CharacterToGlyphMap[character];
                Assert.NotEqual((ushort)0, glyph);
                return glyph;
            }

            var shapedBuffer = new ShapedBuffer(source.AsMemory(), 4, glyphTypeface, 16, 0);
            shapedBuffer[0] = new GlyphInfo(GetRequiredGlyph('A'), 0, 10);
            shapedBuffer[1] = new GlyphInfo(GetRequiredGlyph('f'), 1, 20);
            shapedBuffer[2] = new GlyphInfo(GetRequiredGlyph('M'), 3, 80);
            shapedBuffer[3] = new GlyphInfo(GetRequiredGlyph('Z'), 4, 10);
            var shapedRun = new ShapedTextRun(shapedBuffer, runProperties);
            var textSource = new SingleShapedRunTextSource(shapedRun);
            var paragraphProperties = new GenericTextParagraphProperties(
                FlowDirection.LeftToRight,
                TextAlignment.Left,
                firstLineInParagraph: true,
                alwaysCollapsible: false,
                runProperties,
                TextWrapping.NoWrap,
                lineHeight: 0,
                indent: 0,
                letterSpacing: 0);
            using var fullLine = TextFormatter.Current.FormatLine(textSource, 0, 500, paragraphProperties)
                ?? throw new InvalidOperationException("Expected the synthetic shaped source to format one line.");

            Assert.Equal(source, string.Concat(fullLine.TextRuns.Select(static run => run.Text.ToString())));
            var clusterSpans = BalancedMiddleTextShapingOracle.ReadLogicalShapedClusterSpans(source, fullLine);
            Assert.Equal([(0, 1), (1, 2), (3, 1), (4, 1)], clusterSpans);
            Assert.Contains(clusterSpans, static span => span.Start == 1 && span.Length == 2);
            Assert.DoesNotContain(clusterSpans.SelectMany(static span => new[] { span.Start, span.Start + span.Length }), static boundary => boundary == 2);

            using var shapedSymbol = TextFormatter.CreateSymbol(new TextCharacters("…", runProperties), FlowDirection.LeftToRight);
            var narrowerWidth = shapedSymbol.Size.Width + 20.5;
            var widerWidth = shapedSymbol.Size.Width + 40.5;
            Assert.True(fullLine.WidthIncludingTrailingWhitespace > widerWidth);

            var narrowerProperties = BalancedMiddleTextTrimming.Instance.CreateCollapsingProperties(
                new TextCollapsingCreateInfo(narrowerWidth, runProperties, FlowDirection.LeftToRight));
            var widerProperties = BalancedMiddleTextTrimming.Instance.CreateCollapsingProperties(
                new TextCollapsingCreateInfo(widerWidth, runProperties, FlowDirection.LeftToRight));
            using var narrowerLine = fullLine.Collapse(narrowerProperties);
            using var widerLine = fullLine.Collapse(widerProperties);

            var narrower = ReadRenderedText(narrowerLine);
            var wider = ReadRenderedText(widerLine);
            Assert.Equal("A…Z", narrower);
            Assert.Equal("Aff…Z", wider);
            Assert.NotEqual("Af…Z", wider);
            Assert.True(narrowerLine.HasCollapsed);
            Assert.True(widerLine.HasCollapsed);
            AssertCollapsedSourceEndpoints(source, narrower, [0, 1, 3, 4, 5]);
            AssertCollapsedSourceEndpoints(source, wider, [0, 1, 3, 4, 5]);
            Assert.Equal(1, narrower.Count(static character => character == '…'));
            Assert.Equal(1, wider.Count(static character => character == '…'));
            return Task.FromResult(true);
        }, CancellationToken.None);
    }

    [Fact]
    public async Task BalancedMiddleInterRetainsCrossRunDefaultIgnorableEndpointContentAtomically()
    {
        await _session.Dispatch(async () =>
        {
            const string beginning = "A\u2060B\u200DC\uFE0F";
            const string ending = "X\u2060Y\u200DZ\uFE0F";
            const string middle = "MMMMMMMMMMMMMMMMMMMM";
            const string source = beginning + middle + ending;
            var activity = new TextBlock
            {
                Width = 700,
                FontFamily = InterFamily,
                FontSize = 16,
                TextTrimming = BalancedMiddleTextTrimming.Instance,
                TextWrapping = TextWrapping.NoWrap,
            };
            foreach (var segment in new[]
                     {
                         "A", "\u2060", "B", "\u200D", "C", "\uFE0F", middle,
                         "X", "\u2060", "Y", "\u200D", "Z", "\uFE0F",
                     })
            {
                activity.Inlines!.Add(new Run(segment) { FontFamily = InterFamily, FontSize = 16 });
            }

            var window = new Window { Width = 800, Height = 180, Content = activity };
            window.Show();
            await WaitForLayoutAsync(4);

            var fullLine = Assert.Single(activity.TextLayout.TextLines);
            var shapedRuns = BalancedMiddleTextShapingOracle.ReadLogicalShapedRunsFromBounds(fullLine);
            Assert.Equal(source, string.Concat(shapedRuns.Select(static run => run.Text.ToString())));
            var zeroGlyphContent = string.Concat(shapedRuns
                .Where(static run => run.ShapedBuffer.Length == 0 || BalancedMiddleTextShapingOracle.MeasureShapedRunAdvance(run) == 0)
                .Select(static run => run.Text.ToString()));
            Assert.Contains("\u2060", zeroGlyphContent, StringComparison.Ordinal);
            Assert.Contains("\u200D", zeroGlyphContent, StringComparison.Ordinal);
            Assert.Contains("\uFE0F", zeroGlyphContent, StringComparison.Ordinal);

            string? witness = null;
            for (var width = 30d; width < fullLine.WidthIncludingTrailingWhitespace; width += 1)
            {
                activity.Width = width;
                await WaitForLayoutAsync(1);
                var collapsed = ReadRenderedText(activity);
                if (collapsed.StartsWith(beginning, StringComparison.Ordinal)
                    && collapsed.EndsWith(ending, StringComparison.Ordinal)
                    && collapsed.Count(static character => character == '…') == 1)
                {
                    witness = collapsed;
                    break;
                }
            }

            Assert.NotNull(witness);
            Assert.StartsWith(beginning, witness!, StringComparison.Ordinal);
            Assert.EndsWith(ending, witness!, StringComparison.Ordinal);
            Assert.Contains("\u2060", witness!, StringComparison.Ordinal);
            Assert.Contains("B\u200DC\uFE0F", witness!, StringComparison.Ordinal);
            Assert.Contains("Y\u200DZ\uFE0F", witness!, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task BalancedMiddleInterCrossesDistinctTypefaceMultiRunSeamWithoutLosingEndpointText()
    {
        await _session.Dispatch(async () =>
        {
            const string source = "AboldMMMMMMMMMMMMMMMMMMMMMMMMendingZ";
            var segments = new[]
            {
                (Text: "A", Weight: FontWeight.Normal),
                (Text: "bold", Weight: FontWeight.Bold),
                (Text: "MMMMMMMMMMMMMMMMMMMMMMMM", Weight: FontWeight.Normal),
                (Text: "ending", Weight: FontWeight.Bold),
                (Text: "Z", Weight: FontWeight.Normal),
            };
            var activity = new TextBlock
            {
                Width = 2000,
                FontFamily = InterFamily,
                FontSize = 16,
                TextTrimming = BalancedMiddleTextTrimming.Instance,
                TextWrapping = TextWrapping.NoWrap,
            };
            foreach (var segment in segments)
            {
                activity.Inlines!.Add(new Run(segment.Text)
                {
                    FontFamily = InterFamily,
                    FontSize = 16,
                    FontWeight = segment.Weight,
                });
            }

            var window = new Window { Width = 2100, Height = 180, Content = activity };
            window.Show();
            await WaitForLayoutAsync(4);

            var fullLine = Assert.Single(activity.TextLayout.TextLines);
            var shapedRuns = BalancedMiddleTextShapingOracle.ReadLogicalShapedRunsFromBounds(fullLine);
            Assert.Equal(source, string.Concat(shapedRuns.Select(static run => run.Text.ToString())));
            var regularFace = BalancedMiddleTextShapingOracle.FindResolvedFaceAtSourceIndex(shapedRuns, 0);
            var boldFace = BalancedMiddleTextShapingOracle.FindResolvedFaceAtSourceIndex(shapedRuns, 1);
            Assert.NotEqual(regularFace, boldFace);

            var runSeams = BalancedMiddleTextShapingOracle.ReadDistinctTypefaceSeams(shapedRuns);
            Assert.Contains(1, runSeams);
            Assert.Contains(5, runSeams);
            string? witness = null;
            int? crossedSeam = null;
            for (var width = 30d; width < fullLine.WidthIncludingTrailingWhitespace; width += 1)
            {
                activity.Width = width;
                await WaitForLayoutAsync(1);
                var collapsed = ReadRenderedText(activity);
                if (collapsed.Count(static character => character == '…') != 1)
                {
                    continue;
                }

                var parts = collapsed.Split('…');
                var suffixStart = source.Length - parts[1].Length;
                var seam = runSeams.FirstOrDefault(candidate =>
                    (candidate > 0 && candidate < parts[0].Length)
                    || (candidate > suffixStart && candidate < source.Length));
                if (seam == 0)
                {
                    continue;
                }

                Assert.StartsWith(parts[0], source, StringComparison.Ordinal);
                Assert.EndsWith(parts[1], source, StringComparison.Ordinal);
                witness = collapsed;
                crossedSeam = seam;
                break;
            }

            Assert.NotNull(witness);
            Assert.NotNull(crossedSeam);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task BalancedMiddleInterRetainsLogicalEndpointsAndNativeVisualOrderForInheritedRtlAndMixedBidi()
    {
        await _session.Dispatch(async () =>
        {
            var activity = CreateInterTextBlock(string.Empty, 600);
            activity.ClearValue(Visual.FlowDirectionProperty);
            var host = new Border { Child = activity };
            var window = new Window { Width = 750, Height = 180, Content = host };
            window.Show();

            const string rtlSource = "\u202EABCDEFGHIJKLMNOPQRSTUV\u202C";
            host.FlowDirection = FlowDirection.RightToLeft;
            activity.Text = rtlSource;
            await WaitForLayoutAsync(4);
            var rtlFullWidth = Assert.Single(activity.TextLayout.TextLines).WidthIncludingTrailingWhitespace;
            activity.Width = rtlFullWidth * 0.55;
            await WaitForLayoutAsync(3);
            var rtlLine = Assert.Single(activity.TextLayout.TextLines);
            var rtlVisual = ReadRenderedText(activity);
            var rtlVisualParts = rtlVisual.Split('…');
            Assert.Equal(2, rtlVisualParts.Length);
            Assert.EndsWith(rtlVisualParts[0], rtlSource, StringComparison.Ordinal);
            Assert.StartsWith(rtlVisualParts[1], rtlSource, StringComparison.Ordinal);
            Assert.Equal(
                rtlVisualParts[1] + "…" + rtlVisualParts[0],
                rtlSource[..rtlVisualParts[1].Length] + "…" + rtlSource[(rtlSource.Length - rtlVisualParts[0].Length)..]);
            var rtlRuns = rtlLine.TextRuns.ToArray();
            var rtlSymbolIndex = Array.FindIndex(rtlRuns, static run => run.Text.Span.SequenceEqual("…"));
            Assert.InRange(rtlSymbolIndex, 1, rtlRuns.Length - 2);
            Assert.Equal(rtlVisualParts[0], string.Concat(rtlRuns[..rtlSymbolIndex].Select(static run => run.Text.ToString())));
            Assert.Equal(rtlVisualParts[1], string.Concat(rtlRuns[(rtlSymbolIndex + 1)..].Select(static run => run.Text.ToString())));

            const string mixedSource = "START \u202EABCDEF\u202C MMMMMMMMMMMMMMMMMMMM SUFFIX";
            host.FlowDirection = FlowDirection.LeftToRight;
            activity.Text = mixedSource;
            activity.Width = 700;
            await WaitForLayoutAsync(4);
            var mixedFullWidth = Assert.Single(activity.TextLayout.TextLines).WidthIncludingTrailingWhitespace;
            string? mixedWitness = null;
            TextLine? mixedLine = null;
            for (var width = mixedFullWidth * 0.45; width < mixedFullWidth; width += 1)
            {
                activity.Width = width;
                await WaitForLayoutAsync(1);
                var candidateLine = Assert.Single(activity.TextLayout.TextLines);
                var candidate = ReadRenderedText(activity);
                if (candidate.Count(static character => character == '…') == 1
                    && candidate.Split('…')[0].Contains("ABC", StringComparison.Ordinal))
                {
                    mixedWitness = candidate;
                    mixedLine = candidateLine;
                    break;
                }
            }

            Assert.NotNull(mixedWitness);
            Assert.NotNull(mixedLine);
            var mixedParts = mixedWitness!.Split('…');
            Assert.StartsWith(mixedParts[0], mixedSource, StringComparison.Ordinal);
            Assert.EndsWith(mixedParts[1], mixedSource, StringComparison.Ordinal);
            var mixedRuns = mixedLine!.TextRuns.ToArray();
            var mixedSymbolIndex = Array.FindIndex(mixedRuns, static run => run.Text.Span.SequenceEqual("…"));
            Assert.InRange(mixedSymbolIndex, 1, mixedRuns.Length - 2);
            Assert.Equal(mixedParts[0], string.Concat(mixedRuns[..mixedSymbolIndex].Select(static run => run.Text.ToString())));
            Assert.Equal(mixedParts[1], string.Concat(mixedRuns[(mixedSymbolIndex + 1)..].Select(static run => run.Text.ToString())));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    private static TextBlock CreateInterTextBlock(string text, double width)
    {
        return new TextBlock
        {
            Width = width,
            FontFamily = InterFamily,
            FontSize = 16,
            Text = text,
            TextTrimming = BalancedMiddleTextTrimming.Instance,
            TextWrapping = TextWrapping.NoWrap,
        };
    }

    private static IReadOnlyList<double> EnumerateBudgets(double minimum, double maximum, double step)
    {
        var values = new List<double>();
        for (var value = minimum; value <= maximum; value += step)
        {
            values.Add(value);
        }

        return values;
    }

    private static string ReadRenderedText(TextBlock textBlock)
    {
        return string.Concat(
            textBlock.TextLayout.TextLines
                .SelectMany(static line => line.TextRuns)
                .Select(static run => run.Text.ToString()));
    }

    private static string ReadRenderedText(TextLine textLine)
    {
        return string.Concat(textLine.TextRuns.Select(static run => run.Text.ToString()));
    }

    private static void AssertCollapsedSourceEndpoints(
        string source,
        string collapsed,
        IReadOnlyCollection<int> legalBoundaries)
    {
        var parts = collapsed.Split('…');
        Assert.Equal(2, parts.Length);
        Assert.StartsWith(parts[0], source, StringComparison.Ordinal);
        Assert.EndsWith(parts[1], source, StringComparison.Ordinal);
        Assert.Contains(parts[0].Length, legalBoundaries);
        Assert.Contains(source.Length - parts[1].Length, legalBoundaries);
        Assert.NotEqual(2, parts[0].Length);
        Assert.NotEqual(2, source.Length - parts[1].Length);
    }

    private sealed class SingleShapedRunTextSource(ShapedTextRun run) : ITextSource
    {
        public TextRun? GetTextRun(int textSourceIndex)
        {
            return textSourceIndex switch
            {
                0 => run,
                var index when index == run.Length => new TextEndOfParagraph(1),
                _ => null,
            };
        }
    }

    private static void AssertBalancedCollapsedText(string source, string collapsed)
    {
        Assert.Equal(1, collapsed.Count(static character => character == '…'));
        var parts = collapsed.Split('…');
        Assert.Equal(2, parts.Length);
        Assert.NotEmpty(parts[0]);
        Assert.NotEmpty(parts[1]);
        Assert.StartsWith(parts[0], source, StringComparison.Ordinal);
        Assert.EndsWith(parts[1], source, StringComparison.Ordinal);
    }

    private static async Task WaitForLayoutAsync(int passes)
    {
        for (var index = 0; index < passes; index++)
        {
            await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Render);
            await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
        }
    }

    public sealed class HeadlessFixture : IDisposable
    {
        internal SharedHeadlessTestSession Headless { get; } = new(typeof(HeadlessTestApp));

        public void Dispose()
        {
            Headless.Dispose();
        }
    }
}

internal static class BalancedMiddleTextShapingOracle
{
    public static ShapedTextRun[] ReadLogicalShapedRunsFromBounds(TextLine line)
    {
        var textLength = line.Length - line.NewLineLength;
        var runs = new List<ShapedTextRun>();
        foreach (var bounds in line.GetTextBounds(line.FirstTextSourceIndex, textLength)
                     .SelectMany(static textBounds => textBounds.TextRunBounds)
                     .Where(static runBounds => runBounds.TextRun is ShapedTextRun)
                     .OrderBy(static runBounds => runBounds.TextSourceCharacterIndex))
        {
            var run = (ShapedTextRun)bounds.TextRun;
            if (runs.All(existing => !ReferenceEquals(existing, run)))
            {
                runs.Add(run);
            }
        }

        Assert.NotEmpty(runs);
        return runs.ToArray();
    }

    public static double MeasureShapedRunAdvance(ShapedTextRun run)
    {
        var width = 0d;
        for (var index = 0; index < run.ShapedBuffer.Length; index++)
        {
            width += run.ShapedBuffer[index].GlyphAdvance;
        }

        return width;
    }

    public static IReadOnlyList<(int Start, int Length)> ReadLogicalShapedClusterSpans(string source, TextLine line)
    {
        return ReadLogicalShapedClusters(source, line)
            .Select(static cluster => (cluster.Start, cluster.Length))
            .ToArray();
    }

    public static IReadOnlyList<(int Start, int Length, double Width)> ReadLogicalShapedClusters(string source, TextLine line)
    {
        var clusters = new List<(int Start, int Length, double Width)>();
        var runOffset = 0;
        var reconstructed = new System.Text.StringBuilder();
        foreach (var run in ReadLogicalShapedRunsFromBounds(line))
        {
            reconstructed.Append(run.Text.ToString());
            var glyphs = Enumerable.Range(0, run.ShapedBuffer.Length)
                .Select(index => run.ShapedBuffer[index])
                .ToArray();
            if (run.IsReversed)
            {
                Array.Reverse(glyphs);
            }

            Assert.NotEmpty(glyphs);
            var baseCluster = glyphs[0].GlyphCluster;
            var glyphIndex = 0;
            while (glyphIndex < glyphs.Length)
            {
                var clusterStart = glyphs[glyphIndex].GlyphCluster;
                var width = 0d;
                while (glyphIndex < glyphs.Length && glyphs[glyphIndex].GlyphCluster == clusterStart)
                {
                    width += glyphs[glyphIndex].GlyphAdvance;
                    glyphIndex++;
                }

                var nextCluster = glyphIndex < glyphs.Length
                    ? glyphs[glyphIndex].GlyphCluster
                    : baseCluster + run.Text.Length;
                var textStart = clusterStart - baseCluster;
                var textLength = nextCluster - clusterStart;
                Assert.InRange(textStart, 0, run.Text.Length - 1);
                Assert.InRange(textLength, 1, run.Text.Length - textStart);
                clusters.Add((runOffset + textStart, textLength, width));
            }

            runOffset += run.Text.Length;
        }

        Assert.Equal(source, reconstructed.ToString());
        return clusters.OrderBy(static cluster => cluster.Start).ToArray();
    }

    public static object FindResolvedFaceAtSourceIndex(IReadOnlyList<ShapedTextRun> runs, int sourceIndex)
    {
        var offset = 0;
        foreach (var run in runs)
        {
            if (sourceIndex >= offset && sourceIndex < offset + run.Text.Length)
            {
                return run.ShapedBuffer.GlyphTypeface;
            }

            offset += run.Text.Length;
        }

        throw new InvalidOperationException($"No shaped run contains source index {sourceIndex}.");
    }

    public static IReadOnlyList<int> ReadDistinctTypefaceSeams(IReadOnlyList<ShapedTextRun> runs)
    {
        var seams = new List<int>();
        var sourceOffset = 0;
        for (var index = 0; index < runs.Count - 1; index++)
        {
            sourceOffset += runs[index].Text.Length;
            if (!Equals(runs[index].ShapedBuffer.GlyphTypeface, runs[index + 1].ShapedBuffer.GlyphTypeface))
            {
                seams.Add(sourceOffset);
            }
        }

        return seams;
    }

    public static (int PrefixCount, int SuffixCount) RankEndpointPairsIndependently(
        IReadOnlyList<double> widths,
        double contentWidth)
    {
        var halfBudget = contentWidth / 2;
        var candidates = new List<(int PrefixCount, int SuffixCount, double MinimumFill, double CombinedFill, double RetainedWidth, double Imbalance)>();
        for (var prefixCount = 1; prefixCount < widths.Count; prefixCount++)
        {
            for (var suffixCount = 1; prefixCount + suffixCount <= widths.Count; suffixCount++)
            {
                var prefixWidth = widths.Take(prefixCount).Sum();
                var suffixWidth = widths.Skip(widths.Count - suffixCount).Sum();
                if (prefixWidth + suffixWidth > contentWidth)
                {
                    continue;
                }

                var prefixFill = Math.Min(prefixWidth, halfBudget);
                var suffixFill = Math.Min(suffixWidth, halfBudget);
                candidates.Add((
                    prefixCount,
                    suffixCount,
                    Math.Min(prefixFill, suffixFill),
                    prefixFill + suffixFill,
                    prefixWidth + suffixWidth,
                    Math.Abs(prefixWidth - suffixWidth)));
            }
        }

        var best = Assert.Single(candidates
            .OrderByDescending(static candidate => candidate.MinimumFill)
            .ThenByDescending(static candidate => candidate.CombinedFill)
            .ThenByDescending(static candidate => candidate.RetainedWidth)
            .ThenBy(static candidate => candidate.Imbalance)
            .ThenBy(static candidate => candidate.PrefixCount)
            .ThenByDescending(static candidate => candidate.SuffixCount)
            .Take(1));
        return (best.PrefixCount, best.SuffixCount);
    }
}
