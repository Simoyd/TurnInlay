using System.Globalization;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace OpenCodeAvalonia.Controls;

internal sealed class BalancedMiddleTextTrimming : TextTrimming
{
    public static BalancedMiddleTextTrimming Instance { get; } = new();

    private BalancedMiddleTextTrimming()
    {
    }

    public override TextCollapsingProperties CreateCollapsingProperties(TextCollapsingCreateInfo createInfo)
    {
        return new BalancedMiddleCollapsingProperties(createInfo);
    }

    internal static (int PrefixCount, int SuffixCount) SelectEndpointCounts(
        IReadOnlyList<double> clusterWidths,
        double contentWidth)
    {
        if (clusterWidths.Count < 2)
        {
            return (0, 0);
        }

        var halfBudget = contentWidth / 2;
        var prefixWidth = clusterWidths[0];
        var suffixWidth = 0d;
        var suffixCount = clusterWidths.Count - 1;

        for (var index = 1; index < clusterWidths.Count; index++)
        {
            suffixWidth += clusterWidths[index];
        }

        var bestPrefixCount = 0;
        var bestSuffixCount = 0;
        var bestMinimumBudgetFill = 0d;
        var bestCombinedBudgetFill = 0d;
        var bestRetainedWidth = 0d;
        var bestImbalance = 0d;

        for (var prefixCount = 1; prefixCount < clusterWidths.Count; prefixCount++)
        {
            if (prefixCount > 1)
            {
                prefixWidth += clusterWidths[prefixCount - 1];
            }

            while (suffixCount > 0
                   && (prefixCount + suffixCount > clusterWidths.Count
                       || prefixWidth + suffixWidth > contentWidth))
            {
                suffixWidth -= clusterWidths[clusterWidths.Count - suffixCount];
                suffixCount--;
            }

            if (suffixCount == 0)
            {
                break;
            }

            var prefixBudgetFill = Math.Min(prefixWidth, halfBudget);
            var suffixBudgetFill = Math.Min(suffixWidth, halfBudget);
            var minimumBudgetFill = Math.Min(prefixBudgetFill, suffixBudgetFill);
            var combinedBudgetFill = prefixBudgetFill + suffixBudgetFill;
            var retainedWidth = prefixWidth + suffixWidth;
            var imbalance = Math.Abs(prefixWidth - suffixWidth);

            // Fill both half-budgets first, then maximize complete-cluster residual use.
            // Equal residual use prefers balance; exact ties keep the earlier logical prefix boundary.
            var isBetter = bestPrefixCount == 0
                           || minimumBudgetFill > bestMinimumBudgetFill
                           || (minimumBudgetFill == bestMinimumBudgetFill
                               && (combinedBudgetFill > bestCombinedBudgetFill
                                   || (combinedBudgetFill == bestCombinedBudgetFill
                                       && (retainedWidth > bestRetainedWidth
                                           || (retainedWidth == bestRetainedWidth
                                               && imbalance < bestImbalance)))));

            if (isBetter)
            {
                bestPrefixCount = prefixCount;
                bestSuffixCount = suffixCount;
                bestMinimumBudgetFill = minimumBudgetFill;
                bestCombinedBudgetFill = combinedBudgetFill;
                bestRetainedWidth = retainedWidth;
                bestImbalance = imbalance;
            }
        }

        return (bestPrefixCount, bestSuffixCount);
    }

    private sealed class BalancedMiddleCollapsingProperties : TextCollapsingProperties
    {
        public BalancedMiddleCollapsingProperties(TextCollapsingCreateInfo createInfo)
        {
            Width = createInfo.Width;
            FlowDirection = createInfo.FlowDirection;
            Symbol = new TextCharacters("\u2026", createInfo.TextRunProperties);
        }

        public override double Width { get; }

        public override TextRun Symbol { get; }

        public override FlowDirection FlowDirection { get; }

        public override TextRun[]? Collapse(TextLine textLine)
        {
            if (textLine.WidthIncludingTrailingWhitespace <= Width)
            {
                return null;
            }

            var shapedSymbol = TextFormatter.CreateSymbol(Symbol, FlowDirection);

            if (Width < shapedSymbol.Size.Width)
            {
                shapedSymbol.Dispose();
                return [];
            }

            var clusters = GetLogicalClusters(textLine);

            if (clusters.Count < 2)
            {
                return [shapedSymbol];
            }

            var contentWidth = Width - shapedSymbol.Size.Width;
            var minimumEndpointWidth = clusters[0].Width + clusters[^1].Width;

            if (minimumEndpointWidth > contentWidth)
            {
                return [shapedSymbol];
            }

            var selection = SelectEndpointCounts(
                clusters.Select(static cluster => cluster.Width).ToArray(),
                contentWidth);
            var collapsedRuns = new List<TextRun>();
            AddRetainedRuns(collapsedRuns, clusters, 0, selection.PrefixCount);
            collapsedRuns.Add(shapedSymbol);
            AddRetainedRuns(
                collapsedRuns,
                clusters,
                clusters.Count - selection.SuffixCount,
                selection.SuffixCount);
            return collapsedRuns.ToArray();
        }

        private static List<LogicalClusterGroup> GetLogicalClusters(TextLine textLine)
        {
            var textLength = textLine.Length - textLine.NewLineLength;

            if (textLength <= 0)
            {
                return [];
            }

            var logicalRunBounds = new List<TextRunBounds>();
            var textBounds = textLine.GetTextBounds(textLine.FirstTextSourceIndex, textLength);

            foreach (var bounds in textBounds)
            {
                foreach (var runBounds in bounds.TextRunBounds)
                {
                    if (runBounds.Length <= 0 || runBounds.TextRun is not ShapedTextRun)
                    {
                        continue;
                    }

                    var alreadyAdded = false;

                    foreach (var existing in logicalRunBounds)
                    {
                        if (ReferenceEquals(existing.TextRun, runBounds.TextRun))
                        {
                            alreadyAdded = true;
                            break;
                        }
                    }

                    if (!alreadyAdded)
                    {
                        logicalRunBounds.Add(runBounds);
                    }
                }
            }

            logicalRunBounds.Sort(static (left, right) =>
                left.TextSourceCharacterIndex.CompareTo(right.TextSourceCharacterIndex));

            var clusters = new List<LogicalCluster>();

            foreach (var runBounds in logicalRunBounds)
            {
                var shapedRun = (ShapedTextRun)runBounds.TextRun;
                var shapedBuffer = shapedRun.ShapedBuffer;

                if (shapedBuffer.Length == 0)
                {
                    if (shapedRun.Text.Length > 0)
                    {
                        clusters.Add(new LogicalCluster(
                            shapedRun,
                            [],
                            0,
                            0,
                            0,
                            shapedRun.Text.Length,
                            0,
                            runBounds.TextSourceCharacterIndex));
                    }

                    continue;
                }

                var logicalGlyphs = new GlyphInfo[shapedBuffer.Length];

                for (var index = 0; index < shapedBuffer.Length; index++)
                {
                    logicalGlyphs[index] = shapedBuffer[index];
                }

                if (shapedRun.IsReversed)
                {
                    Array.Reverse(logicalGlyphs);
                }

                var baseCluster = logicalGlyphs[0].GlyphCluster;
                var glyphIndex = 0;

                while (glyphIndex < logicalGlyphs.Length)
                {
                    var cluster = logicalGlyphs[glyphIndex].GlyphCluster;
                    var clusterGlyphStart = glyphIndex;
                    var clusterWidth = 0d;

                    while (glyphIndex < logicalGlyphs.Length
                           && logicalGlyphs[glyphIndex].GlyphCluster == cluster)
                    {
                        clusterWidth += logicalGlyphs[glyphIndex].GlyphAdvance;
                        glyphIndex++;
                    }

                    var nextCluster = glyphIndex < logicalGlyphs.Length
                        ? logicalGlyphs[glyphIndex].GlyphCluster
                        : baseCluster + shapedRun.Text.Length;
                    var textStart = cluster - baseCluster;
                    var clusterTextLength = nextCluster - cluster;

                    if (textStart < 0
                        || clusterTextLength <= 0
                        || textStart + clusterTextLength > shapedRun.Text.Length)
                    {
                        throw new InvalidOperationException("Avalonia returned a non-logical shaped cluster sequence.");
                    }

                    clusters.Add(new LogicalCluster(
                        shapedRun,
                        logicalGlyphs,
                        clusterGlyphStart,
                        glyphIndex - clusterGlyphStart,
                        textStart,
                        clusterTextLength,
                        clusterWidth,
                        runBounds.TextSourceCharacterIndex + textStart));
                }
            }

            clusters.Sort(static (left, right) => left.TextSourceIndex.CompareTo(right.TextSourceIndex));
            return MergeTextElementSpanningClusters(
                clusters,
                logicalRunBounds,
                textLine.FirstTextSourceIndex,
                textLength);
        }

        private static List<LogicalClusterGroup> MergeTextElementSpanningClusters(
            IReadOnlyList<LogicalCluster> clusters,
            IReadOnlyList<TextRunBounds> logicalRunBounds,
            int firstTextSourceIndex,
            int textLength)
        {
            var source = new char[textLength];

            foreach (var runBounds in logicalRunBounds)
            {
                var shapedRun = (ShapedTextRun)runBounds.TextRun;
                var offset = runBounds.TextSourceCharacterIndex - firstTextSourceIndex;

                if (offset < 0 || offset + shapedRun.Text.Length > source.Length)
                {
                    throw new InvalidOperationException("Avalonia returned shaped text outside the collapsed line range.");
                }

                shapedRun.Text.Span.CopyTo(source.AsSpan(offset));
            }

            var textElementStarts = StringInfo.ParseCombiningCharacters(new string(source)).ToHashSet();
            var groups = new List<LogicalClusterGroup>();
            List<LogicalCluster>? currentParts = null;

            foreach (var cluster in clusters)
            {
                var relativeStart = cluster.TextSourceIndex - firstTextSourceIndex;

                if (currentParts is null || textElementStarts.Contains(relativeStart))
                {
                    currentParts = [cluster];
                    groups.Add(new LogicalClusterGroup(currentParts));
                }
                else
                {
                    currentParts.Add(cluster);
                    groups[^1] = new LogicalClusterGroup(currentParts);
                }
            }

            return groups;
        }

        private static void AddRetainedRuns(
            List<TextRun> result,
            IReadOnlyList<LogicalClusterGroup> clusters,
            int start,
            int count)
        {
            var atomicClusters = clusters
                .Skip(start)
                .Take(count)
                .SelectMany(static cluster => cluster.Parts)
                .ToArray();
            start = 0;
            var end = atomicClusters.Length;

            while (start < end)
            {
                var first = atomicClusters[start];
                var segmentEnd = start + 1;
                var textEnd = first.TextStart + first.TextLength;
                var glyphEnd = first.GlyphStart + first.GlyphCount;

                while (segmentEnd < end)
                {
                    var next = atomicClusters[segmentEnd];

                    if (!ReferenceEquals(first.Run, next.Run)
                        || !ReferenceEquals(first.LogicalGlyphs, next.LogicalGlyphs)
                        || next.TextStart != textEnd
                        || next.GlyphStart != glyphEnd)
                    {
                        break;
                    }

                    textEnd += next.TextLength;
                    glyphEnd += next.GlyphCount;
                    segmentEnd++;
                }

                var buffer = new ShapedBuffer(
                    first.Run.Text.Slice(first.TextStart, textEnd - first.TextStart),
                    glyphEnd - first.GlyphStart,
                    first.Run.ShapedBuffer.GlyphTypeface,
                    first.Run.ShapedBuffer.FontRenderingEmSize,
                    first.Run.BidiLevel);

                for (var index = first.GlyphStart; index < glyphEnd; index++)
                {
                    buffer[index - first.GlyphStart] = first.LogicalGlyphs[index];
                }

                result.Add(new ShapedTextRun(buffer, first.Run.Properties));
                start = segmentEnd;
            }
        }

        private readonly record struct LogicalClusterGroup(IReadOnlyList<LogicalCluster> Parts)
        {
            public double Width => Parts.Sum(static part => part.Width);
        }

        private readonly record struct LogicalCluster(
            ShapedTextRun Run,
            GlyphInfo[] LogicalGlyphs,
            int GlyphStart,
            int GlyphCount,
            int TextStart,
            int TextLength,
            double Width,
            int TextSourceIndex);
    }
}
