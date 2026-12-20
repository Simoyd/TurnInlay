using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using TurnInlay.Core;

namespace TurnInlay.Controls.Tests;

public sealed partial class AgentSessionViewTests
{
    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task SelectableRichProseTextRendersHeadingAndBodyInlinesWithoutTextFallback()
    {
        await _session.Dispatch(async () =>
        {
            var sourceBlocks = new[]
            {
                new TurnInlayTextBlockViewItem(
                    "msg-rich-prose",
                    TurnInlayTextBlockKind.Heading,
                    "AdapterHead",
                    1,
                    null,
                    string.Empty,
                    null,
                    Array.Empty<TurnInlayCodeLineViewItem>(),
                    Array.Empty<TurnInlayExternalTargetViewItem>()),
                TurnInlayTextBlockViewItem.CreateParagraph("msg-rich-prose", "AdapterBody wraps through alpha beta gamma delta AdapterEnd"),
            };
            var island = Assert.Single(TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(sourceBlocks));
            var block = new SelectableRichProseText
            {
                Width = 170,
                Background = Brushes.Transparent,
                Blocks = island.RichProseBlocks,
                FontSize = 16,
                LineHeight = island.RichProseLineHeight,
                TextWrapping = TextWrapping.Wrap,
            };
            var window = CreateSelectableTextWindow(block);

            window.Show();
            await WaitForLayoutAsync(4);
            await WaitForLayoutAsync(3);

            Assert.Null(block.Text);
            Assert.NotNull(block.Inlines);
            Assert.Contains(block.Inlines!.OfType<Run>(), run => string.Equals(run.Text, "AdapterHead\n", StringComparison.Ordinal)
                && run.FontWeight == FontWeight.SemiBold
                && run.FontSize == TurnInlayMarkdownVisualSpacing.Heading1FontSize);
            Assert.Contains(block.Inlines!.OfType<Run>(), run => NormalizeNewlines(run.Text)?.Contains("AdapterBody", StringComparison.Ordinal) == true);
            Assert.DoesNotContain(block.Inlines!, inline => inline is LineBreak);
            Assert.True(block.Inlines!.OfType<Run>().Count(run => NormalizeNewlines(run.Text)?.EndsWith('\n') == true) >= sourceBlocks.Length - 1);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    [Trait("Risk", "TranscriptRendering")]
    public async Task SelectableRichProseTextAppliesHeadingHierarchyAndCompactPairwiseSourceGaps()
    {
        await _session.Dispatch(async () =>
        {
            var sourceBlocks = TurnInlayMarkdownRenderer.Render("# H1 Title\n\n## H2 Title\n\n### H3 Title\n\nBody paragraph.")
                .Bind("msg-rich-heading-gaps");
            var island = Assert.Single(TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(sourceBlocks));
            var block = new SelectableRichProseText
            {
                Width = 320,
                Background = Brushes.Transparent,
                Blocks = island.RichProseBlocks,
                FontSize = TurnInlayMarkdownVisualSpacing.BodyFontSize,
                LineHeight = island.RichProseLineHeight,
                TextWrapping = TextWrapping.Wrap,
            };
            var window = CreateSelectableTextWindow(block);

            window.Show();
            await WaitForLayoutAsync(4);
            await WaitForLayoutAsync(3);

            var runs = block.Inlines!.OfType<Run>().ToArray();
            var h1 = Assert.Single(runs.Where(run => string.Equals(NormalizeNewlines(run.Text), "H1 Title\n", StringComparison.Ordinal)));
            var h2 = Assert.Single(runs.Where(run => string.Equals(NormalizeNewlines(run.Text), "H2 Title\n", StringComparison.Ordinal)));
            var h3 = Assert.Single(runs.Where(run => string.Equals(NormalizeNewlines(run.Text), "H3 Title\n", StringComparison.Ordinal)));
            var body = Assert.Single(runs.Where(run => string.Equals(run.Text, "Body paragraph.", StringComparison.Ordinal)));
            Assert.Equal(TurnInlayMarkdownVisualSpacing.Heading1FontSize, h1.FontSize);
            Assert.Equal(TurnInlayMarkdownVisualSpacing.Heading2FontSize, h2.FontSize);
            Assert.Equal(TurnInlayMarkdownVisualSpacing.Heading3FontSize, h3.FontSize);
            Assert.True(h1.FontSize > h2.FontSize);
            Assert.True(h2.FontSize > h3.FontSize);
            Assert.True(h3.FontSize > body.FontSize);
            Assert.Equal(TurnInlayMarkdownVisualSpacing.HeadingLineHeight, block.LineHeight);
            Assert.All(block.TextLayout.TextLines, line => Assert.True(line.Height >= TurnInlayMarkdownVisualSpacing.HeadingLineHeight - 0.1, $"Heading-rich line boxes should use heading-safe line height. LineHeight={block.LineHeight}, TextLineHeight={line.Height}."));
            Assert.Equal(FontWeight.SemiBold, h1.FontWeight);
            Assert.Equal(FontWeight.SemiBold, h2.FontWeight);
            Assert.Equal(FontWeight.SemiBold, h3.FontWeight);

            var sourceGaps = block.GetSourceGapVisualHeightsForTesting();
            var roundedSourceGaps = sourceGaps.Select(static value => (int)Math.Round(value)).ToArray();
            Assert.Equal([25, 9, 7], roundedSourceGaps);
            Assert.True(sourceGaps[0] > sourceGaps[1], $"Explicit H1→H2 source gap should be roomier than compact H2→H3. Gaps={string.Join(',', sourceGaps)}");
            Assert.Equal((int)Math.Round(TurnInlayMarkdownVisualSpacing.ReferenceLineHeight * 0.45), roundedSourceGaps[1]);
            Assert.Equal((int)Math.Round(TurnInlayMarkdownVisualSpacing.ReferenceLineHeight * 0.35), roundedSourceGaps[2]);
            Assert.True(block.DesiredSize.Height < block.TextLayout.Height + (TurnInlayMarkdownVisualSpacing.ReferenceLineHeight * sourceGaps.Count) - 1,
                $"Source gaps should be compact pairwise gaps, not full blank rows. Desired={block.DesiredSize.Height}, TextLayout={block.TextLayout.Height}, Gaps={string.Join(',', sourceGaps)}");
            block.SelectionStart = 0;
            block.SelectionEnd = "H1 Title\nH2 Title".Length;
            block.Focus();
            await WaitForLayoutAsync(1);
            Assert.Equal("H1 Title\n\nH2 Title", await CopySelectedTextThroughKeyboardAsync(window));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    [Trait("Risk", "TranscriptRendering")]
    public async Task SelectableRichProseTextAddsVisualOnlyNoSourceGapsWithoutCopyingBlankLines()
    {
        await _session.Dispatch(async () =>
        {
            var sourceBlocks = TurnInlayMarkdownRenderer.Render("""
            # H1 Title
            ## H2 Title
            ### H3 Title
            Body paragraph.
            - Item one
            - Item two
            """).Bind("msg-no-source-gaps");
            Assert.Equal([
                TurnInlayTextBlockKind.Heading,
                TurnInlayTextBlockKind.Heading,
                TurnInlayTextBlockKind.Heading,
                TurnInlayTextBlockKind.Paragraph,
                TurnInlayTextBlockKind.ListItem,
                TurnInlayTextBlockKind.ListItem,
            ], sourceBlocks.Select(static block => block.Kind).ToArray());
            Assert.DoesNotContain(sourceBlocks, static block => block.SourceBlankLineBefore);

            var island = Assert.Single(TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(sourceBlocks));
            var block = new SelectableRichProseText
            {
                Width = 320,
                Background = Brushes.Transparent,
                Blocks = island.RichProseBlocks,
                FontSize = TurnInlayMarkdownVisualSpacing.BodyFontSize,
                LineHeight = island.RichProseLineHeight,
                TextWrapping = TextWrapping.Wrap,
            };
            var window = CreateSelectableTextWindow(block);

            window.Show();
            await WaitForLayoutAsync(4);
            await WaitForLayoutAsync(3);

            Assert.Empty(block.GetSourceGapVisualHeightsForTesting());
            var visualGaps = block.GetVisualGapHeightsForTesting().Select(static value => (int)Math.Round(value)).ToArray();
            Assert.Equal([12, 9, 7, 7], visualGaps);
            Assert.DoesNotContain(0, visualGaps);
            Assert.True(block.DesiredSize.Height >= block.TextLayout.Height + visualGaps.Sum() - 1,
                $"Expected no-source visual gaps to affect only layout height. Desired={block.DesiredSize}, TextLayout={block.TextLayout.Height}, Gaps={string.Join(',', visualGaps)}.");

            var expectedText = string.Join("\n", [
                "H1 Title",
                "H2 Title",
                "H3 Title",
                "Body paragraph.",
                "• Item one",
                "• Item two",
            ]);
            Assert.Equal(expectedText, NormalizeNewlines(ReadSelectableText(block)));
            block.SelectionStart = 0;
            block.SelectionEnd = expectedText.Length;
            block.Focus();
            await WaitForLayoutAsync(1);
            Assert.Equal(expectedText, await CopySelectedTextThroughKeyboardAsync(window));
            Assert.DoesNotContain("\n\n", await CopySelectedTextThroughKeyboardAsync(window), StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    [Trait("Risk", "TranscriptRendering")]
    public async Task SelectableRichProseTextNoSourceVisualGapFailsClosedForLinksAndKeepsAdjacentLinksActive()
    {
        await _session.Dispatch(async () =>
        {
            var sourceBlocks = TurnInlayMarkdownRenderer.Render("Intro [Docs](https://example.com/docs)\n## [Section](https://example.com/section)")
                .Bind("msg-no-source-link-gap");
            Assert.Equal([TurnInlayTextBlockKind.Paragraph, TurnInlayTextBlockKind.Heading], sourceBlocks.Select(static block => block.Kind).ToArray());
            Assert.DoesNotContain(sourceBlocks, static block => block.SourceBlankLineBefore);
            var island = Assert.Single(TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(sourceBlocks));
            var block = new SelectableRichProseText
            {
                Width = 320,
                Background = Brushes.Transparent,
                Blocks = island.RichProseBlocks,
                FontSize = TurnInlayMarkdownVisualSpacing.BodyFontSize,
                LineHeight = island.RichProseLineHeight,
                TextWrapping = TextWrapping.Wrap,
            };
            var opened = new List<TurnInlayExternalTargetViewItem>();
            block.LinkOpenRequested += (_, args) => opened.Add(args.Target);
            var window = CreateSelectableTextWindow(block);

            window.Show();
            await WaitForLayoutAsync(4);
            await WaitForLayoutAsync(3);

            Assert.Empty(block.GetSourceGapVisualHeightsForTesting());
            var gapHeight = Assert.Single(block.GetVisualGapHeightsForTesting());
            Assert.Equal(16, (int)Math.Round(gapHeight));
            var ownerText = NormalizeNewlines(ReadSelectableText(block))!;
            Assert.Equal("Intro Docs\nSection", ownerText);
            var sectionStart = ownerText.IndexOf("Section", StringComparison.Ordinal);
            var sectionNativeRect = block.TextLayout.HitTestTextPosition(sectionStart);
            Assert.True(sectionNativeRect.Height > 0, $"Expected Section text position to expose a positive rectangle. Rect={sectionNativeRect}.");
            var gapLocalPoint = new Point(4, sectionNativeRect.Y + (gapHeight / 2));
            var gapPoint = block.TranslatePoint(gapLocalPoint, window);
            Assert.NotNull(gapPoint);
            Assert.False(block.IsPointOverLink(gapLocalPoint));

            CtrlClick(window, gapPoint!.Value);
            await WaitForLayoutAsync(2);
            Assert.Empty(opened);

            var docsPoint = await GetNativeTextPositionPointAsync(window, block, ownerText.IndexOf("Docs", StringComparison.Ordinal), "Docs".Length);
            CtrlClick(window, docsPoint);
            await WaitForLayoutAsync(2);
            Assert.Equal("https://example.com/docs", Assert.Single(opened).Target);

            var sectionPoint = GetVisualGapShiftedTextPoint(window, block, sectionStart, "Section".Length, gapHeight, leadingEdge: false);
            CtrlClick(window, sectionPoint);
            await WaitForLayoutAsync(2);
            Assert.Equal(2, opened.Count);
            Assert.Equal("https://example.com/section", opened[^1].Target);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    [Trait("Risk", "TranscriptRendering")]
    public async Task SelectableRichProseTextMixesNoSourceAndExplicitSourceGapsInCopiedText()
    {
        await _session.Dispatch(async () =>
        {
            var sourceBlocks = TurnInlayMarkdownRenderer.Render("# H1\n## H2\n\n### H3\nParagraph")
                .Bind("msg-mixed-source-gaps");
            Assert.Equal([false, false, true, false], sourceBlocks.Select(static block => block.SourceBlankLineBefore).ToArray());
            var island = Assert.Single(TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(sourceBlocks));
            var block = new SelectableRichProseText
            {
                Width = 320,
                Background = Brushes.Transparent,
                Blocks = island.RichProseBlocks,
                FontSize = TurnInlayMarkdownVisualSpacing.BodyFontSize,
                LineHeight = island.RichProseLineHeight,
                TextWrapping = TextWrapping.Wrap,
            };
            var window = CreateSelectableTextWindow(block);

            window.Show();
            await WaitForLayoutAsync(4);
            await WaitForLayoutAsync(3);

            Assert.Equal([9], block.GetSourceGapVisualHeightsForTesting().Select(static value => (int)Math.Round(value)).ToArray());
            Assert.Equal([12, 9, 7], block.GetVisualGapHeightsForTesting().Select(static value => (int)Math.Round(value)).ToArray());
            block.SelectionStart = 0;
            block.SelectionEnd = "H1\nH2\nH3\nParagraph".Length;
            block.Focus();
            await WaitForLayoutAsync(1);
            Assert.Equal("H1\nH2\n\nH3\nParagraph", await CopySelectedTextThroughKeyboardAsync(window));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    [Trait("Risk", "TranscriptRendering")]
    public async Task SelectableRichProseTextShiftsNativeSelectionBackgroundsAcrossVisualGaps()
    {
        await _session.Dispatch(async () =>
        {
            var sourceBlocks = TurnInlayMarkdownRenderer.Render("Intro paragraph\n## Section heading\nBody paragraph")
                .Bind("msg-selection-background-gap");
            Assert.DoesNotContain(sourceBlocks, static block => block.SourceBlankLineBefore);
            var island = Assert.Single(TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(sourceBlocks));
            var block = new SelectableRichProseText
            {
                Width = 360,
                Background = Brushes.Transparent,
                Blocks = island.RichProseBlocks,
                FontSize = TurnInlayMarkdownVisualSpacing.BodyFontSize,
                LineHeight = island.RichProseLineHeight,
                TextWrapping = TextWrapping.Wrap,
            };
            var window = CreateSelectableTextWindow(block);

            window.Show();
            await WaitForLayoutAsync(4);
            await WaitForLayoutAsync(3);

            var visualGaps = block.GetVisualGapHeightsForTesting();
            Assert.NotEmpty(visualGaps);
            Assert.Empty(block.GetSourceGapVisualHeightsForTesting());
            var selectedText = NormalizeNewlines(ReadSelectableText(block))!;
            var sectionStart = selectedText.IndexOf("Section heading", StringComparison.Ordinal);
            Assert.True(sectionStart > 0, $"Expected section text in selectable rich prose. Text={selectedText}");
            var nativeSectionRect = Assert.Single(block.TextLayout.HitTestTextRange(sectionStart, "Section heading".Length).Where(static rect => rect.Width > 0 && rect.Height > 0));

            block.SelectionStart = sectionStart;
            block.SelectionEnd = sectionStart + "Section heading".Length;
            block.Focus();
            await WaitForLayoutAsync(1);

            var selectionRects = block.GetSelectedNativeTextBackgroundRectsForTesting();
            var selectionRect = Assert.Single(selectionRects);
            var expectedShift = block.GetVisualGapShiftBeforeNativeOffsetForTesting(sectionStart);
            Assert.True(expectedShift > 0, $"Expected heading selection to live after a visual gap. Gaps={string.Join(',', visualGaps)}");
            Assert.Equal(nativeSectionRect.X, selectionRect.X, precision: 3);
            Assert.Equal(nativeSectionRect.Width, selectionRect.Width, precision: 3);
            Assert.Equal(nativeSectionRect.Y + expectedShift, selectionRect.Y, precision: 3);
            Assert.Equal(nativeSectionRect.Height, selectionRect.Height, precision: 3);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    [Trait("Risk", "TranscriptRendering")]
    public async Task SelectableRichProseTextUsesHeadingSafeLineHeightForWrappedHeadingIslandOnly()
    {
        await _session.Dispatch(async () =>
        {
            var headingFixture = TurnInlayMarkdownRenderer.Render("""
            # Wrapped Heading Alpha Beta Gamma Delta Epsilon Zeta Eta Theta Iota Kappa Lambda

            Following paragraph includes ![diagram](https://example.com/diagram.png) and escaped \*literal\* text.
            """).Bind("msg-wrapped-heading-line-height");
            var headingIsland = Assert.Single(TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(headingFixture));
            Assert.True(headingIsland.HasRichProseHeading);
            Assert.Equal(TurnInlayMarkdownVisualSpacing.HeadingLineHeight, headingIsland.RichProseLineHeight);
            Assert.True(headingIsland.RichProseLineHeight > TurnInlayMarkdownVisualSpacing.ReferenceLineHeight);

            var bodyFixture = TurnInlayMarkdownRenderer.Render("Body first paragraph.\nBody second paragraph with **strong** text.")
                .Bind("msg-body-line-height");
            var bodyIsland = Assert.Single(TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(bodyFixture));
            Assert.False(bodyIsland.HasRichProseHeading);
            Assert.Equal(TurnInlayMarkdownVisualSpacing.ReferenceLineHeight, bodyIsland.RichProseLineHeight);

            var block = new SelectableRichProseText
            {
                Width = 140,
                Background = Brushes.Transparent,
                Blocks = headingIsland.RichProseBlocks,
                FontSize = TurnInlayMarkdownVisualSpacing.BodyFontSize,
                LineHeight = headingIsland.RichProseLineHeight,
                TextWrapping = TextWrapping.Wrap,
            };
            var window = CreateSelectableTextWindow(block);

            window.Show();
            await WaitForLayoutAsync(4);
            await WaitForLayoutAsync(3);

            Assert.Equal(TurnInlayMarkdownVisualSpacing.HeadingLineHeight, block.LineHeight);
            Assert.True(block.TextLayout.TextLines.Count > headingIsland.RichProseBlocks.Count, "The long heading fixture should wrap inside the rich prose owner.");
            Assert.All(block.TextLayout.TextLines, line => Assert.True(line.Height >= TurnInlayMarkdownVisualSpacing.HeadingLineHeight - 0.1, $"Heading-rich line boxes must not stay at body height. LineHeight={block.LineHeight}, TextLineHeight={line.Height}."));
            Assert.Contains(block.Inlines!.OfType<Run>(), run => NormalizeNewlines(run.Text)?.StartsWith("Wrapped Heading", StringComparison.Ordinal) == true
                && run.FontSize == TurnInlayMarkdownVisualSpacing.Heading1FontSize
                && run.FontSize <= block.LineHeight);
            var selectableText = NormalizeNewlines(ReadSelectableText(block));
            Assert.Contains("Following paragraph includes Image: diagram", selectableText, StringComparison.Ordinal);
            Assert.Contains("*literal*", selectableText, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    [Trait("Risk", "TranscriptRendering")]
    public async Task SelectableRichProseTextKeepsHeadingDescendersWithinLineBoxesAcrossHeadingLevels()
    {
        await _session.Dispatch(async () =>
        {
            var (island, block) = CreateRichProseTextForMarkdown(
                "# gypqgj H1\n## gypqgj H2\n### gypqgj H3\n#### gypqgj H4\n##### gypqgj H5\n###### gypqgj H6\nBody gypqgj tail",
                "msg-heading-descenders-levels",
                width: 360);
            var window = CreateSelectableTextWindow(block);

            window.Show();
            await WaitForLayoutAsync(4);
            await WaitForLayoutAsync(3);

            Assert.Equal(TurnInlayMarkdownVisualSpacing.HeadingLineHeight, island.RichProseLineHeight);
            Assert.Equal(TurnInlayMarkdownVisualSpacing.HeadingLineHeight, block.LineHeight);
            Assert.Equal(6, island.RichProseBlocks.Count(static item => item.IsHeading));
            AssertDescenderSafeTextLayout(block, "H1-H6 rich heading descenders");
            Assert.True(block.Bounds.Height >= block.GetRequiredVisualTextHeightForTesting() - 0.5,
                $"Rich prose owner should measure all shifted descender ink. Bounds={block.Bounds.Height}, Required={block.GetRequiredVisualTextHeightForTesting()}, Lines={FormatLineMetrics(block)}.");

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptRichProseHeadingDescendersStayWithinMeasuredBubbleAcrossSourceAndNoSourceGaps()
    {
        await _session.Dispatch(async () =>
        {
            var (_, block) = CreateRichProseTextForMarkdown("# gypqgj H1\n## gypqgj H2\n\n### gypqgj H3\nBody gypqgj paragraph", "msg-heading-descenders-gaps", width: 320);
            var window = CreateSelectableTextWindow(block);

            window.Show();
            await WaitForLayoutAsync(4);
            await WaitForLayoutAsync(3);

            Assert.Equal([9], block.GetSourceGapVisualHeightsForTesting().Select(static value => (int)Math.Round(value)).ToArray());
            Assert.Equal([12, 9, 7], block.GetVisualGapHeightsForTesting().Select(static value => (int)Math.Round(value)).ToArray());
            AssertDescenderSafeTextLayout(block, "heading descenders around source/no-source gaps");
            Assert.True(block.Bounds.Height >= block.GetRequiredVisualTextHeightForTesting() - 0.5,
                $"Source/no-source heading gaps should measure shifted descender ink. Bounds={block.Bounds.Height}, Required={block.GetRequiredVisualTextHeightForTesting()}, Lines={FormatLineMetrics(block)}.");
            block.SelectionStart = 0;
            block.SelectionEnd = "gypqgj H1\ngypqgj H2\ngypqgj H3\nBody gypqgj paragraph".Length;
            block.Focus();
            await WaitForLayoutAsync(1);
            Assert.Equal("gypqgj H1\ngypqgj H2\n\ngypqgj H3\nBody gypqgj paragraph", await CopySelectedTextThroughKeyboardAsync(window));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    [Trait("Risk", "TranscriptRendering")]
    public async Task SelectableRichProseTextKeepsStyledHeadingDescendersWithinLineBoxes()
    {
        await _session.Dispatch(async () =>
        {
            var (_, block) = CreateRichProseTextForMarkdown("# **gypqgj** `gypqgj` [gypqgj](https://example.com/descenders)\nBody gypqgj", "msg-styled-heading-descenders", width: 360);
            var window = CreateSelectableTextWindow(block);

            window.Show();
            await WaitForLayoutAsync(4);
            await WaitForLayoutAsync(3);

            var runs = block.Inlines!.OfType<Run>().ToArray();
            Assert.Contains(runs, run => run.Text == "gypqgj" && run.FontWeight == FontWeight.SemiBold);
            Assert.Contains(runs, run => run.Text == "gypqgj" && run.FontFamily?.ToString().Contains("Cascadia", StringComparison.Ordinal) == true);
            Assert.Contains("gypqgj", NormalizeNewlines(ReadSelectableText(block)), StringComparison.Ordinal);
            AssertDescenderSafeTextLayout(block, "styled rich heading descenders");
            Assert.True(block.Bounds.Height >= block.GetRequiredVisualTextHeightForTesting() - 0.5,
                $"Styled heading descenders should stay inside measured rich owner bounds. Bounds={block.Bounds.Height}, Required={block.GetRequiredVisualTextHeightForTesting()}, Lines={FormatLineMetrics(block)}.");

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    [Trait("Risk", "TranscriptRendering")]
    public async Task SelectableRichProseTextKeepsWrappedHeadingDescendersWithinShiftedBounds()
    {
        await _session.Dispatch(async () =>
        {
            var (_, block) = CreateRichProseTextForMarkdown("# gypqgj alpha gypqgj beta gypqgj gamma gypqgj delta\nFollowing gypqgj paragraph", "msg-wrapped-heading-descenders", width: 115);
            var window = CreateSelectableTextWindow(block);

            window.Show();
            await WaitForLayoutAsync(4);
            await WaitForLayoutAsync(3);

            Assert.True(block.TextLayout.TextLines.Count > 2, $"Expected wrapped H1 plus body lines. Lines={FormatLineMetrics(block)}.");
            AssertDescenderSafeTextLayout(block, "wrapped H1 descenders");
            Assert.True(block.Bounds.Height >= block.GetRequiredVisualTextHeightForTesting() - 0.5,
                $"Wrapped H1 descenders should stay inside shifted rich owner bounds. Bounds={block.Bounds.Height}, Required={block.GetRequiredVisualTextHeightForTesting()}, Lines={FormatLineMetrics(block)}.");

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void MarkdownPairwiseSpacingCompactsHardBoundarySourceSeparatorsWithoutJoiningThem()
    {
        var rendered = TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(
            TurnInlayMarkdownRenderer.Render("Paragraph before code.\n\n```text\ncode\n```\n\n# Heading after code")
                .Bind("msg-hard-spacing"));

        Assert.Equal([
            TurnInlayTextBlockKind.Paragraph,
            TurnInlayTextBlockKind.SourceBlankLineSeparator,
            TurnInlayTextBlockKind.CodeBlock,
            TurnInlayTextBlockKind.SourceBlankLineSeparator,
            TurnInlayTextBlockKind.Heading,
        ], rendered.Select(static block => block.Kind).ToArray());
        Assert.All(rendered.Where(static block => block.IsSourceBlankLineSeparator), block => Assert.Equal(12, block.SourceBlankLineVisualHeight));
        Assert.DoesNotContain(rendered, static block => block.IsSelectableProseIsland);
        Assert.Equal(0, rendered[2].VisualSpacingBefore);
        Assert.Equal(0, rendered[4].VisualSpacingBefore);
        Assert.Equal(TurnInlayMarkdownVisualSpacing.Heading1FontSize, rendered[4].HeadingFontSize);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    [Trait("Risk", "TranscriptRendering")]
    public async Task SelectableRichProseTextRendersStyledMarkdownRunsAndContextLinkActions()
    {
        await _session.Dispatch(async () =>
        {
            var sourceBlocks = TurnInlayMarkdownRenderer.Render("## Text Formatting\nThis has **bold**, *italic*, ~~strike~~, `code`, a [link label](https://example.com/docs), and ~~[struck link](https://example.com/strike)~~.")
                .Bind("msg-rich-inline");
            var island = Assert.Single(TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(sourceBlocks));
            var block = new SelectableRichProseText
            {
                Width = 260,
                Background = Brushes.Transparent,
                Blocks = island.RichProseBlocks,
                FontSize = 16,
                LineHeight = island.RichProseLineHeight,
                TextWrapping = TextWrapping.Wrap,
            };
            var window = CreateSelectableTextWindow(block);

            window.Show();
            await WaitForLayoutAsync(4);
            await WaitForLayoutAsync(3);

            Assert.Null(block.Text);
            var runs = block.Inlines!.OfType<Run>().ToArray();
            Assert.Contains(runs, run => run.Text?.StartsWith("Text Formatting", StringComparison.Ordinal) == true && run.FontWeight == FontWeight.SemiBold);
            Assert.Contains(runs, run => run.Text?.StartsWith("Text Formatting", StringComparison.Ordinal) == true && run.FontSize == TurnInlayMarkdownVisualSpacing.Heading2FontSize);
            Assert.Contains(runs, run => run.Text == "bold" && run.FontWeight == FontWeight.SemiBold);
            Assert.Contains(runs, run => run.Text == "italic" && run.FontStyle == FontStyle.Italic);
            Assert.Contains(runs, run => run.Text == "strike" && run.TextDecorations is { Count: 1 });
            Assert.Contains(runs, run => run.Text == "code" && run.FontFamily?.ToString().Contains("Cascadia", StringComparison.Ordinal) == true);
            Assert.Contains(runs, run => run.Text == "link label" && run.TextDecorations is { Count: 1 });
            Assert.Contains(runs, run => run.Text == "struck link" && run.TextDecorations is { Count: >= 2 });
            Assert.NotNull(block.ContextMenu);
            var menuItems = block.ContextMenu!.Items.OfType<MenuItem>().ToArray();
            Assert.Contains(menuItems, item => item.Header?.ToString()?.StartsWith("Open link", StringComparison.Ordinal) == true);
            Assert.Contains(menuItems, item => item.Header?.ToString()?.StartsWith("Copy target", StringComparison.Ordinal) == true);
            Assert.Contains(menuItems, item => item.Header?.ToString()?.StartsWith("Copy text", StringComparison.Ordinal) == true);
            Assert.Null(ToolTip.GetTip(block));

            var ownerText = NormalizeNewlines(ReadSelectableText(block))!;
            var nonLinkPoint = await GetNativeTextPositionPointAsync(window, block, ownerText.IndexOf("This has", StringComparison.Ordinal), "This".Length);
            window.MouseMove(nonLinkPoint, RawInputModifiers.None);
            await WaitForLayoutAsync(2);
            Assert.Null(ToolTip.GetTip(block));

            var linkPoint = await GetNativeTextPositionPointAsync(window, block, ownerText.IndexOf("link label", StringComparison.Ordinal), "link label".Length);
            window.MouseMove(linkPoint, RawInputModifiers.None);
            await WaitForLayoutAsync(2);
            Assert.Contains("click opens this link", ToolTip.GetTip(block)?.ToString(), StringComparison.Ordinal);

            var tailPoint = await GetNativeTextPositionPointAsync(window, block, ownerText.IndexOf("and", StringComparison.Ordinal), "and".Length);
            window.MouseMove(tailPoint, RawInputModifiers.None);
            await WaitForLayoutAsync(2);
            Assert.Null(ToolTip.GetTip(block));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    [Trait("Risk", "TranscriptRendering")]
    public async Task SelectableRichProseTextCtrlClickOpensExactlyOnceAndCtrlDragDoesNotOpen()
    {
        await _session.Dispatch(async () =>
        {
            var sourceBlocks = TurnInlayMarkdownRenderer.Render("Plain [link label](https://example.com/docs) tail.")
                .Bind("msg-link-click-once");
            var block = new SelectableRichProseText
            {
                Width = 220,
                Background = Brushes.Transparent,
                Blocks = sourceBlocks,
                FontSize = 16,
                LineHeight = 20,
                TextWrapping = TextWrapping.Wrap,
            };
            var opened = new List<TurnInlayExternalTargetViewItem>();
            block.LinkOpenRequested += (_, args) => opened.Add(args.Target);
            var window = CreateSelectableTextWindow(block);

            window.Show();
            await WaitForLayoutAsync(4);
            await WaitForLayoutAsync(3);

            const string expectedText = "Plain link label tail.";
            var linkPoint = await GetNativeTextPositionPointAsync(window, block, expectedText.IndexOf("link label", StringComparison.Ordinal), "link label".Length);
            window.MouseMove(linkPoint, RawInputModifiers.Control);
            window.MouseDown(linkPoint, MouseButton.Left, RawInputModifiers.LeftMouseButton | RawInputModifiers.Control);
            await WaitForLayoutAsync(1);
            window.MouseUp(linkPoint, MouseButton.Left, RawInputModifiers.Control);
            await WaitForLayoutAsync(2);

            var openedTarget = Assert.Single(opened);
            Assert.Equal("https://example.com/docs", openedTarget.Target);

            block.SelectionStart = 0;
            block.SelectionEnd = "Plain".Length;
            Assert.Equal("Plain", block.SelectedText);
            CtrlClick(window, linkPoint);
            await WaitForLayoutAsync(2);
            Assert.Equal(2, opened.Count);
            Assert.Equal("https://example.com/docs", opened[^1].Target);

            CtrlDrag(window, linkPoint, new Point(linkPoint.X + 2, linkPoint.Y));
            await WaitForLayoutAsync(2);
            Assert.Equal(3, opened.Count);
            Assert.Equal("https://example.com/docs", opened[^1].Target);

            var tailPoint = GetValidatedGlyphPoint(window, block, expectedText.IndexOf("tail", StringComparison.Ordinal), "tail".Length, leadingEdge: false);
            CtrlDrag(window, linkPoint, tailPoint);
            await WaitForLayoutAsync(2);

            Assert.Equal(3, opened.Count);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    [Trait("Risk", "TranscriptRendering")]
    public async Task SelectableRichProseTextHitsDuplicateAndWrappedLinksByTextPositionAndFailsClosedInBlankSpace()
    {
        await _session.Dispatch(async () =>
        {
            var sourceBlocks = TurnInlayMarkdownRenderer.Render("Alpha [same](https://example.com/first) filler words force wrap before [same](https://example.com/second) tail")
                .Bind("msg-link-hit-test");
            var block = new SelectableRichProseText
            {
                Width = 210,
                Background = Brushes.Transparent,
                Blocks = sourceBlocks,
                FontSize = 16,
                LineHeight = 20,
                TextWrapping = TextWrapping.Wrap,
            };
            var opened = new List<TurnInlayExternalTargetViewItem>();
            block.LinkOpenRequested += (_, args) => opened.Add(args.Target);
            var window = CreateSelectableTextWindow(block);

            window.Show();
            await WaitForLayoutAsync(4);
            await WaitForLayoutAsync(3);

            const string expectedText = "Alpha same filler words force wrap before same tail";
            Assert.True(block.TextLayout.TextLines.Count > 1, "Expected wrapped link test text.");
            var firstStart = expectedText.IndexOf("same", StringComparison.Ordinal);
            var secondStart = expectedText.LastIndexOf("same", StringComparison.Ordinal);
            Assert.NotEqual(firstStart, secondStart);

            var secondPoint = await GetNativeTextPositionPointAsync(window, block, secondStart, "same".Length);
            CtrlClick(window, secondPoint);
            await WaitForLayoutAsync(2);
            Assert.Equal("https://example.com/second", Assert.Single(opened).Target);

            var firstPoint = await GetNativeTextPositionPointAsync(window, block, firstStart, "same".Length);
            CtrlClick(window, firstPoint);
            await WaitForLayoutAsync(2);
            Assert.Equal(2, opened.Count);
            Assert.Equal("https://example.com/first", opened[^1].Target);

            var (line, lineTop) = GetTextLineForPosition(block, secondStart);
            var blankLocalPoint = new Point(Math.Min(block.Bounds.Width - 3, line.Width + 12), lineTop + (line.Height / 2));
            Assert.True(blankLocalPoint.X > line.Width + 1, $"Expected blank point after wrapped link. Blank={blankLocalPoint}, LineWidth={line.Width}, Bounds={block.Bounds}.");
            var blankWindowPoint = block.TranslatePoint(blankLocalPoint, window);
            Assert.NotNull(blankWindowPoint);

            CtrlClick(window, blankWindowPoint!.Value);
            await WaitForLayoutAsync(2);
            Assert.Equal(2, opened.Count);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    [Trait("Risk", "TranscriptRendering")]
    public async Task SelectableRichProseTextCopiesLogicalSourceBlankLineAndFailsClosedOnBlankRowLinkHits()
    {
        await _session.Dispatch(async () =>
        {
            var sourceBlocks = TurnInlayMarkdownRenderer.Render("[First](https://example.com/first)\n\n[Second](https://example.com/second)")
                .Bind("msg-link-gap");
            var rendered = TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(sourceBlocks);
            Assert.Equal([
                TurnInlayTextBlockKind.SelectableProseIsland,
            ], rendered.Select(block => block.Kind).ToArray());
            var island = rendered[0];
            Assert.Equal("First\n\nSecond", island.Text);
            var block = new SelectableRichProseText
            {
                Width = 220,
                Background = Brushes.Transparent,
                Blocks = island.RichProseBlocks,
                FontSize = 16,
                LineHeight = island.RichProseLineHeight,
                TextWrapping = TextWrapping.Wrap,
            };
            var opened = new List<TurnInlayExternalTargetViewItem>();
            block.LinkOpenRequested += (_, args) => opened.Add(args.Target);
            var window = CreateSelectableTextWindow(block);

            window.Show();
            await WaitForLayoutAsync(4);
            await WaitForLayoutAsync(3);

            Assert.Equal("First\nSecond", NormalizeNewlines(ReadSelectableText(block)));
            var sourceGapHeight = Assert.Single(block.GetSourceGapVisualHeightsForTesting());
            Assert.Equal(10, sourceGapHeight);
            Assert.True(block.DesiredSize.Height >= block.TextLayout.Height + sourceGapHeight - 1, $"Expected source gap to add compact visual gap height. Desired={block.DesiredSize}, TextLayoutHeight={block.TextLayout.Height}, Gap={sourceGapHeight}.");
            Assert.True(block.DesiredSize.Height < block.TextLayout.Height + block.LineHeight - 1, $"Expected source gap to avoid a full blank-row height. Desired={block.DesiredSize}, TextLayoutHeight={block.TextLayout.Height}, LineHeight={block.LineHeight}.");

            var firstPoint = GetValidatedGlyphPoint(window, block, 0, "First".Length, leadingEdge: true);
            var secondStart = "First\n".Length;
            var secondPoint = GetShiftedTextPositionPoint(window, block, secondStart, "Second".Length, leadingEdge: false, sourceGapRowsBefore: 1);
            var blankLocalPoint = new Point(4, block.LineHeight + (sourceGapHeight / 2));
            var blankPoint = block.TranslatePoint(blankLocalPoint, window);
            Assert.NotNull(blankPoint);
            Assert.False(block.IsPointOverLink(blankLocalPoint));

            window.MouseMove(firstPoint, RawInputModifiers.None);
            window.MouseDown(firstPoint, MouseButton.Left, RawInputModifiers.LeftMouseButton);
            await WaitForLayoutAsync(1);
            window.MouseMove(secondPoint, RawInputModifiers.LeftMouseButton);
            await WaitForLayoutAsync(1);
            window.MouseUp(secondPoint, MouseButton.Left, RawInputModifiers.None);
            await WaitForLayoutAsync(2);
            Assert.Equal("First\n\nSecond", await CopySelectedTextThroughKeyboardAsync(window));
            var sourceGapMarker = Assert.Single(block.GetSelectedSourceGapMarkerRectsForTesting());
            Assert.InRange(sourceGapMarker.Width, 1, 3);
            Assert.Equal(sourceGapHeight, sourceGapMarker.Height, precision: 3);
            Assert.True(sourceGapMarker.Right <= 3, $"Selected blank source gap should render as a start-of-line marker, not a full-row highlight. Marker={sourceGapMarker}, Bounds={block.Bounds}.");

            window.MouseMove(blankPoint!.Value, RawInputModifiers.None);
            window.MouseDown(blankPoint.Value, MouseButton.Left, RawInputModifiers.LeftMouseButton);
            await WaitForLayoutAsync(1);
            window.MouseMove(secondPoint, RawInputModifiers.LeftMouseButton);
            await WaitForLayoutAsync(1);
            window.MouseUp(secondPoint, MouseButton.Left, RawInputModifiers.None);
            await WaitForLayoutAsync(2);
            Assert.Equal("\nSecond", await CopySelectedTextThroughKeyboardAsync(window));

            CtrlClick(window, blankPoint.Value);
            await WaitForLayoutAsync(2);
            Assert.Empty(opened);

            CtrlClick(window, firstPoint);
            await WaitForLayoutAsync(2);
            Assert.Equal("https://example.com/first", Assert.Single(opened).Target);

            CtrlClick(window, secondPoint);
            await WaitForLayoutAsync(2);
            Assert.Equal(2, opened.Count);
            Assert.Equal("https://example.com/second", opened[^1].Target);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    [Trait("Risk", "TranscriptRendering")]
    public async Task SelectableRichProseTextSelectsThroughScreenshotPayloadIncludingLinkLabel()
    {
        await _session.Dispatch(async () =>
        {
            var sourceBlocks = TurnInlayMarkdownRenderer.Render("""
            ## Text Formatting

            This paragraph includes **bold text**, *italic text*, ***bold italic text***, ~~strikethrough text~~, `inline code`, and a [link to GitHub](https://github.com).
            """).Bind("msg-screenshot-select");
            var rendered = TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(sourceBlocks);
            Assert.Equal([
                TurnInlayTextBlockKind.SelectableProseIsland,
            ], rendered.Select(block => block.Kind).ToArray());
            var island = rendered[0];
            var block = new SelectableRichProseText
            {
                Width = 620,
                Background = Brushes.Transparent,
                Blocks = island.RichProseBlocks,
                FontSize = 16,
                LineHeight = 20,
                TextWrapping = TextWrapping.Wrap,
            };
            var expectedText = NormalizeNewlines(ReadSelectableText(block))!;
            var window = new Window
            {
                Width = 760,
                Height = 620,
                Content = new Border
                {
                    Background = Brushes.Transparent,
                    Padding = new Thickness(16, 96, 16, 16),
                    Child = block,
                },
            };

            window.Show();
            await WaitForLayoutAsync(4);
            await WaitForLayoutAsync(3);

            var startIndex = expectedText.IndexOf("This paragraph", StringComparison.Ordinal);
            var endIndex = expectedText.IndexOf("link to GitHub", StringComparison.Ordinal);
            var start = GetShiftedTextPositionPoint(window, block, startIndex, "This paragraph".Length, leadingEdge: true, sourceGapRowsBefore: 1);
            var end = GetShiftedTextPositionPoint(window, block, endIndex, "link to GitHub".Length, leadingEdge: false, sourceGapRowsBefore: 1);
            window.MouseMove(start, RawInputModifiers.None);
            await WaitForLayoutAsync(1);
            window.MouseDown(start, MouseButton.Left, RawInputModifiers.LeftMouseButton);
            await WaitForLayoutAsync(1);
            window.MouseMove(end, RawInputModifiers.LeftMouseButton);
            await WaitForLayoutAsync(1);
            window.MouseUp(end, MouseButton.Left, RawInputModifiers.None);
            await WaitForLayoutAsync(2);

            var selected = NormalizeNewlines(block.SelectedText);
            Assert.Contains("This paragraph", selected, StringComparison.Ordinal);
            Assert.Contains("link to GitHub", selected, StringComparison.Ordinal);
            Assert.Equal(selected, await CopySelectedTextThroughKeyboardAsync(window));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    [Trait("Risk", "TranscriptRendering")]
    public async Task SelectableRichProseTextPlainClickSelectsAndContextMenuOpensLink()
    {
        await _session.Dispatch(async () =>
        {
            var sourceBlocks = TurnInlayMarkdownRenderer.Render("Plain [link label](https://example.com/docs) tail.")
                .Bind("msg-link-click");
            var block = new SelectableRichProseText
            {
                Width = 240,
                Background = Brushes.Transparent,
                Blocks = sourceBlocks,
                FontSize = 16,
                LineHeight = 20,
                TextWrapping = TextWrapping.Wrap,
            };
            TurnInlayExternalTargetViewItem? opened = null;
            block.LinkOpenRequested += (_, args) => opened = args.Target;
            var window = CreateSelectableTextWindow(block);

            window.Show();
            await WaitForLayoutAsync(4);
            await WaitForLayoutAsync(3);

            const string expectedText = "Plain link label tail.";
            var linkPoint = await GetNativeTextPositionPointAsync(window, block, expectedText.IndexOf("link label", StringComparison.Ordinal), "link label".Length);
            window.MouseMove(linkPoint, RawInputModifiers.None);
            window.MouseDown(linkPoint, MouseButton.Left, RawInputModifiers.LeftMouseButton);
            window.MouseUp(linkPoint, MouseButton.Left, RawInputModifiers.None);
            await WaitForLayoutAsync(2);
            Assert.Null(opened);

            var tailPoint = GetValidatedGlyphPoint(window, block, expectedText.IndexOf("tail", StringComparison.Ordinal), "tail".Length, leadingEdge: false);
            window.MouseMove(linkPoint, RawInputModifiers.None);
            window.MouseDown(linkPoint, MouseButton.Left, RawInputModifiers.LeftMouseButton);
            await WaitForLayoutAsync(1);
            window.MouseMove(tailPoint, RawInputModifiers.LeftMouseButton);
            await WaitForLayoutAsync(1);
            window.MouseUp(tailPoint, MouseButton.Left, RawInputModifiers.None);
            await WaitForLayoutAsync(2);
            Assert.Null(opened);

            var openItem = block.ContextMenu!.Items.OfType<MenuItem>().First(item => Equals(item.Header, "Open link"));
            openItem.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
            await WaitForLayoutAsync(2);
            Assert.NotNull(opened);
            Assert.Equal("https://example.com/docs", opened!.Target);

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
            await WaitForLayoutAsync(4);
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
            await WaitForLayoutAsync(4);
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
            await WaitForLayoutAsync(4);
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
            await WaitForLayoutAsync(4);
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
            await WaitForLayoutAsync(4);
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

    private static (TurnInlayTextBlockViewItem Island, SelectableRichProseText Block) CreateRichProseTextForMarkdown(string markdown, string messageId, double width)
    {
        var sourceBlocks = TurnInlayMarkdownRenderer.Render(markdown).Bind(messageId);
        var island = Assert.Single(TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(sourceBlocks));
        var block = new SelectableRichProseText
        {
            Width = width,
            Background = Brushes.Transparent,
            Blocks = island.RichProseBlocks,
            FontSize = TurnInlayMarkdownVisualSpacing.BodyFontSize,
            LineHeight = island.RichProseLineHeight,
            TextWrapping = TextWrapping.Wrap,
        };

        return (island, block);
    }

    private static void AssertDescenderSafeTextLayout(SelectableTextBlock block, string label)
    {
        Assert.NotNull(block.TextLayout);
        Assert.NotEmpty(block.TextLayout.TextLines);
        Assert.All(block.TextLayout.TextLines, line => Assert.True(line.OverhangAfter <= 0.5,
            $"{label} should fit within each text line box. OverhangAfter={line.OverhangAfter}, Height={line.Height}, Baseline={line.Baseline}, Extent={line.Extent}, Lines={FormatLineMetrics(block)}."));
    }

    private static string FormatLineMetrics(SelectableTextBlock block)
    {
        return string.Join(";", block.TextLayout.TextLines.Select(static line => $"{line.FirstTextSourceIndex}+{line.Length}@h{line.Height:0.###}/o{line.OverhangAfter:0.###}/b{line.Baseline:0.###}"));
    }

    private static async Task AssertNativeDragSelectionAsync(
        Window window,
        SelectableTextBlock block,
        string expectedText,
        string startToken,
        string endToken,
        bool expectedWrapped)
    {
        PublishHeadlessInputState();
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
        PublishHeadlessInputState();
        var glyphRect = GetValidatedGlyphRect(block, tokenStart, tokenLength, leadingEdge);
        var visualShift = block is SelectableRichProseText richProseText
            ? richProseText.GetVisualGapShiftBeforeNativeOffsetForTesting(tokenStart)
            : 0;
        var localPoint = new Point(
            glyphRect.X + (glyphRect.Width * (leadingEdge ? 0.01 : 0.99)),
            glyphRect.Y + (glyphRect.Height / 2));

        var hitPoint = localPoint;
        var layoutHit = block.TextLayout.HitTestPoint(hitPoint);
        Assert.InRange(layoutHit.TextPosition, tokenStart, tokenStart + tokenLength);

        var shiftedLocalPoint = new Point(localPoint.X, localPoint.Y + visualShift);
        var windowPoint = block.TranslatePoint(shiftedLocalPoint, window);
        Assert.NotNull(windowPoint);
        var ownerHit = window.InputHitTest(windowPoint!.Value);
        Assert.True(
            ownerHit is Visual visual && (ReferenceEquals(visual, block) || visual.GetVisualAncestors().Contains(block)),
            $"Expected glyph point for token range {tokenStart}..{tokenStart + tokenLength} to hit selectable owner, but hit '{ownerHit?.GetType().Name ?? "<null>"}'. Local={shiftedLocalPoint}, NativeLocal={localPoint}, Window={windowPoint.Value}, Glyph={glyphRect}, BlockBounds={block.Bounds}.");
        return windowPoint.Value;
    }

    private static Point GetShiftedTextPositionPoint(
        Window window,
        SelectableTextBlock block,
        int tokenStart,
        int tokenLength,
        bool leadingEdge,
        int sourceGapRowsBefore)
    {
        PublishHeadlessInputState();
        var glyphRect = GetValidatedGlyphRect(block, tokenStart, tokenLength, leadingEdge);
        var localPoint = new Point(
            glyphRect.X + (glyphRect.Width * (leadingEdge ? 0.01 : 0.99)),
            glyphRect.Y + (glyphRect.Height / 2) + ResolveSourceGapShift(block, sourceGapRowsBefore));
        var windowPoint = block.TranslatePoint(localPoint, window);
        Assert.NotNull(windowPoint);
        var ownerHit = window.InputHitTest(windowPoint!.Value);
        Assert.True(
            ownerHit is Visual visual && (ReferenceEquals(visual, block) || visual.GetVisualAncestors().Contains(block)),
            $"Expected shifted glyph point for token range {tokenStart}..{tokenStart + tokenLength} to hit selectable owner, but hit '{ownerHit?.GetType().Name ?? "<null>"}'. Local={localPoint}, Window={windowPoint.Value}, Glyph={glyphRect}, BlockBounds={block.Bounds}.");
        return windowPoint.Value;
    }

    private static Point GetVisualGapShiftedTextPoint(
        Window window,
        SelectableTextBlock block,
        int tokenStart,
        int tokenLength,
        double visualGapShift,
        bool leadingEdge)
    {
        PublishHeadlessInputState();
        var glyphRect = GetValidatedGlyphRect(block, tokenStart, tokenLength, leadingEdge);
        var localPoint = new Point(
            glyphRect.X + (glyphRect.Width * (leadingEdge ? 0.01 : 0.99)),
            glyphRect.Y + (glyphRect.Height / 2) + visualGapShift);
        var windowPoint = block.TranslatePoint(localPoint, window);
        Assert.NotNull(windowPoint);
        var ownerHit = window.InputHitTest(windowPoint!.Value);
        Assert.True(
            ownerHit is Visual visual && (ReferenceEquals(visual, block) || visual.GetVisualAncestors().Contains(block)),
            $"Expected visual-gap-shifted glyph point for token range {tokenStart}..{tokenStart + tokenLength} to hit selectable owner, but hit '{ownerHit?.GetType().Name ?? "<null>"}'. Local={localPoint}, Window={windowPoint.Value}, Glyph={glyphRect}, BlockBounds={block.Bounds}.");
        return windowPoint.Value;
    }

    private static double ResolveSourceGapShift(SelectableTextBlock block, int sourceGapRowsBefore)
    {
        if (sourceGapRowsBefore <= 0)
        {
            return 0;
        }

        if (block is SelectableRichProseText richProseText)
        {
            var sourceGaps = richProseText.GetSourceGapVisualHeightsForTesting();
            if (sourceGaps.Count >= sourceGapRowsBefore)
            {
                return sourceGaps.Take(sourceGapRowsBefore).Sum();
            }
        }

        return ResolveLineHeight(block) * sourceGapRowsBefore;
    }

    private static Rect GetValidatedGlyphRect(SelectableTextBlock block, int tokenStart, int tokenLength, bool leadingEdge)
    {
        var glyphBounds = block.TextLayout.HitTestTextRange(tokenStart, tokenLength)
            .Where(rect => rect.Width > 0 && rect.Height > 0)
            .ToArray();
        var glyphRect = glyphBounds.Length == 0
            ? block.TextLayout.HitTestTextPosition(leadingEdge ? tokenStart : tokenStart + tokenLength - 1)
            : leadingEdge ? glyphBounds.First() : glyphBounds.Last();
        Assert.True(glyphRect.Width > 0 && glyphRect.Height > 0, $"Expected text layout to expose a positive rectangle for token range {tokenStart}..{tokenStart + tokenLength}. Lines={string.Join(";", block.TextLayout.TextLines.Select(line => $"{line.FirstTextSourceIndex}+{line.Length}@{line.Height}"))}.");
        return glyphRect;
    }

    private static async Task<Point> GetNativeTextPositionPointAsync(Window window, SelectableTextBlock block, int tokenStart, int tokenLength)
    {
        PublishHeadlessInputState();
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(2);
        var diagnostic = string.Empty;
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (TryGetNativeTextPositionPoint(window, block, tokenStart, tokenLength, out var point, out diagnostic))
            {
                return point;
            }

            await WaitForLayoutAsync(1);
        }

        Assert.True(TryGetNativeTextPositionPoint(window, block, tokenStart, tokenLength, out var finalPoint, out diagnostic), diagnostic);
        return finalPoint;
    }

    private static bool TryGetNativeTextPositionPoint(Window window, SelectableTextBlock block, int tokenStart, int tokenLength, out Point point, out string diagnostic)
    {
        point = default;
        diagnostic = string.Empty;
        var textPosition = tokenStart + Math.Min(tokenLength - 1, Math.Max(0, tokenLength / 2));
        var positionRect = block.TextLayout.HitTestTextPosition(textPosition);
        if (positionRect.Width <= 0 || positionRect.Height <= 0)
        {
            diagnostic = $"Expected text position {textPosition} in token range {tokenStart}..{tokenStart + tokenLength} to expose a positive rectangle.";
            return false;
        }

        foreach (var localPoint in GetNativeTextPositionCandidatePoints(block, tokenStart, tokenLength, positionRect))
        {
            var hit = block.TextLayout.HitTestPoint(localPoint);
            if (!IsHitInsideRange(hit.TextPosition, hit.IsTrailing, tokenStart, tokenLength))
            {
                diagnostic = $"Expected native text hit at {localPoint} to resolve inside token range {tokenStart}..{tokenStart + tokenLength}, but got position {hit.TextPosition} trailing={hit.IsTrailing}.";
                continue;
            }

            var windowPoint = block.TranslatePoint(localPoint, window);
            if (windowPoint is null)
            {
                diagnostic = $"Expected text-position point for token range {tokenStart}..{tokenStart + tokenLength} to translate to window coordinates. Local={localPoint}, PositionRect={positionRect}, BlockBounds={block.Bounds}.";
                continue;
            }

            var ownerHit = window.InputHitTest(windowPoint.Value);
            if (ownerHit is Visual visual && (ReferenceEquals(visual, block) || visual.GetVisualAncestors().Contains(block)))
            {
                point = windowPoint.Value;
                return true;
            }

            diagnostic = $"Expected text-position point for token range {tokenStart}..{tokenStart + tokenLength} to hit selectable owner, but hit '{ownerHit?.GetType().Name ?? "<null>"}'. Local={localPoint}, Window={windowPoint.Value}, PositionRect={positionRect}, BlockBounds={block.Bounds}.";
        }

        return false;
    }

    private static IEnumerable<Point> GetNativeTextPositionCandidatePoints(SelectableTextBlock block, int tokenStart, int tokenLength, Rect positionRect)
    {
        foreach (var rect in block.TextLayout.HitTestTextRange(tokenStart, tokenLength).Where(rect => rect.Width > 0 && rect.Height > 0))
        {
            yield return new Point(rect.X + (rect.Width / 2), rect.Y + (rect.Height / 2));
        }

        yield return new Point(positionRect.X + (positionRect.Width / 2), positionRect.Y + (positionRect.Height / 2));
    }

    private static (Avalonia.Media.TextFormatting.TextLine Line, double Top) GetTextLineForPosition(SelectableTextBlock block, int textPosition)
    {
        var lineIndex = block.TextLayout.GetLineIndexFromCharacterIndex(textPosition, trailingEdge: false);
        var top = block.TextLayout.TextLines.Take(lineIndex).Sum(line => line.Height);
        return (block.TextLayout.TextLines[lineIndex], top);
    }

    private static bool IsHitInsideRange(int textPosition, bool isTrailing, int tokenStart, int tokenLength)
    {
        return IsInsideRange(textPosition, tokenStart, tokenLength)
            || (isTrailing && IsInsideRange(textPosition - 1, tokenStart, tokenLength));
    }

    private static bool IsInsideRange(int textPosition, int tokenStart, int tokenLength)
    {
        return textPosition >= tokenStart && textPosition < tokenStart + tokenLength;
    }

    private static void CtrlClick(Window window, Point point)
    {
        window.MouseMove(point, RawInputModifiers.Control);
        window.MouseDown(point, MouseButton.Left, RawInputModifiers.LeftMouseButton | RawInputModifiers.Control);
        window.MouseUp(point, MouseButton.Left, RawInputModifiers.Control);
    }

    private static void CtrlDrag(Window window, Point start, Point end)
    {
        window.MouseMove(start, RawInputModifiers.Control);
        window.MouseDown(start, MouseButton.Left, RawInputModifiers.LeftMouseButton | RawInputModifiers.Control);
        window.MouseMove(end, RawInputModifiers.LeftMouseButton | RawInputModifiers.Control);
        window.MouseUp(end, MouseButton.Left, RawInputModifiers.Control);
    }
}
