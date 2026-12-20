using TurnInlay.Core;

namespace TurnInlay.Controls.Tests;

public sealed class TurnInlayMarkdownRendererTests
{
    [Fact]
    public void RenderPreservesCompactionSummaryHeadingAndList()
    {
        var result = TurnInlayMarkdownRenderer.Render("# Goal\n\n- Preserve **Markdown**");

        Assert.Equal(
            [TurnInlayTextBlockKind.Heading, TurnInlayTextBlockKind.ListItem],
            result.Blocks.Select(block => block.Kind).ToArray());
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void RenderParsesCommonMarkAndCoreGfmConstructsThroughInternalBlocks()
    {
        var result = TurnInlayMarkdownRenderer.Render("""
Setext Heading
==============

Paragraph with **strong**, *emphasis*, `inline code`, ~~strike~~, and https://example.com/path.

[local file](C:/repo/src/file.cs)

- [x] completed task
- [ ] pending task

| Name | Value |
| --- | ---: |
| alpha | 42 |
""");

        Assert.Equal([
            TurnInlayTextBlockKind.Heading,
            TurnInlayTextBlockKind.Paragraph,
            TurnInlayTextBlockKind.Paragraph,
            TurnInlayTextBlockKind.ListItem,
            TurnInlayTextBlockKind.ListItem,
            TurnInlayTextBlockKind.Table,
        ], result.Blocks.Select(block => block.Kind).ToArray());

        Assert.Equal("Setext Heading", result.Blocks[0].Text);
        Assert.Equal(1, result.Blocks[0].HeadingLevel);
        Assert.Contains("strong", result.Blocks[1].Text, StringComparison.Ordinal);
        Assert.Contains("inline code", result.Blocks[1].Text, StringComparison.Ordinal);
        Assert.Contains("strike", result.Blocks[1].Text, StringComparison.Ordinal);
        var link = Assert.Single(result.Blocks[1].Links);
        Assert.Equal("https://example.com/path", link.Target);
        Assert.Equal(TurnInlayExternalOpenKind.Url, link.Kind);
        var fileLink = Assert.Single(result.Blocks[2].Links);
        Assert.Equal("C:/repo/src/file.cs", fileLink.Target);
        Assert.Equal(TurnInlayExternalOpenKind.File, fileLink.Kind);
        Assert.Equal("[x] completed task", result.Blocks[3].Text);
        Assert.Equal("[ ] pending task", result.Blocks[4].Text);
        Assert.True(result.Blocks[3].SurfaceFacts.CanJoinSelectionIsland);
        Assert.True(result.Blocks[4].SurfaceFacts.CanJoinSelectionIsland);
        Assert.Contains("| Name", result.Blocks[5].Text, StringComparison.Ordinal);
        Assert.Contains("alpha", result.Blocks[5].Text, StringComparison.Ordinal);
        Assert.True(result.Blocks[5].SurfaceFacts.IsTableSurface);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void RenderKeepsUnsafeMarkdownInertAndVisible()
    {
        var result = TurnInlayMarkdownRenderer.Render("""
<script>alert('x')</script>

![Architecture](https://example.com/diagram.png "Diagram")

[run it](javascript:alert(1))

```mermaid
graph TD
  A --> B
```

$E = mc^2$
""");

        Assert.DoesNotContain(result.Blocks.SelectMany(block => block.Links), link => string.Equals(link.Target, "javascript:alert(1)", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Blocks, block => block.Kind == TurnInlayTextBlockKind.Paragraph && block.Text.Contains("<script>", StringComparison.Ordinal));
        var imageBlock = Assert.Single(result.Blocks.Where(block => block.Kind == TurnInlayTextBlockKind.Paragraph && block.Text.Contains("Image: Architecture (https://example.com/diagram.png)", StringComparison.Ordinal)));
        Assert.Empty(imageBlock.Links);
        Assert.True(imageBlock.SurfaceFacts.CanJoinSelectionIsland);
        Assert.Contains(result.Blocks, block => block.Kind == TurnInlayTextBlockKind.Paragraph && block.Text.Contains("run it (javascript:alert(1))", StringComparison.Ordinal));
        var mermaid = Assert.Single(result.Blocks.Where(block => block.Kind == TurnInlayTextBlockKind.CodeBlock));
        Assert.Equal("mermaid", mermaid.Language);
        Assert.Contains("graph TD", mermaid.Code, StringComparison.Ordinal);
        Assert.Contains(result.Blocks, block => block.Kind == TurnInlayTextBlockKind.Paragraph && block.Text.Contains("$E = mc^2$", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void RenderHandlesHeadingListCodeAndTrailingLinkSample()
    {
        var result = TurnInlayMarkdownRenderer.Render("""
        # Build Plan

        - review transcript
        - render markdown

        ```csharp
        var answer = 42;
        Console.WriteLine(answer);
        ```

        [Docs](https://example.com/docs)
        """);

        Assert.Equal([
            TurnInlayTextBlockKind.Heading,
            TurnInlayTextBlockKind.ListItem,
            TurnInlayTextBlockKind.ListItem,
            TurnInlayTextBlockKind.CodeBlock,
            TurnInlayTextBlockKind.Paragraph,
        ], result.Blocks.Select(block => block.Kind).ToArray());
        Assert.Equal("Docs", Assert.Single(result.Blocks[^1].Links).DisplayName);

        var rendered = TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(result.Bind("msg-sample"));
        Assert.Equal([
            TurnInlayTextBlockKind.SelectableProseIsland,
            TurnInlayTextBlockKind.SourceBlankLineSeparator,
            TurnInlayTextBlockKind.CodeBlock,
            TurnInlayTextBlockKind.SourceBlankLineSeparator,
            TurnInlayTextBlockKind.SelectableProseIsland,
        ], rendered.Select(block => block.Kind).ToArray());
    }


    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void RenderKeepsCodeAndTableBlocksAsSelectionBoundaries()
    {
        var blocks = TurnInlayMarkdownRenderer.Render("""
Intro paragraph.

| A | B |
| - | - |
| 1 | 2 |

```csharp
var answer = 42;
```

Outro paragraph.
""").Bind("msg-markdown-boundaries");

        var rendered = TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(blocks);

        Assert.Equal([
            TurnInlayTextBlockKind.Paragraph,
            TurnInlayTextBlockKind.SourceBlankLineSeparator,
            TurnInlayTextBlockKind.Table,
            TurnInlayTextBlockKind.SourceBlankLineSeparator,
            TurnInlayTextBlockKind.CodeBlock,
            TurnInlayTextBlockKind.SourceBlankLineSeparator,
            TurnInlayTextBlockKind.Paragraph,
        ], rendered.Select(block => block.Kind).ToArray());
        Assert.Equal(string.Empty, rendered[1].DisplayText);
        Assert.Equal("var answer = 42;", rendered[4].Code);
        Assert.Equal("csharp", rendered[4].Language);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void RenderMarksOnlyExplicitSourceBlankLinesAndCapsMultipleBlankLines()
    {
        var explicitGap = TurnInlayMarkdownRenderer.Render("# Heading\n\n\nParagraph after multiple blank lines.");

        Assert.False(explicitGap.Blocks[0].SourceBlankLineBefore);
        Assert.True(explicitGap.Blocks[1].SourceBlankLineBefore);

        var noGap = TurnInlayMarkdownRenderer.Render("# Heading\nParagraph without blank line.");

        Assert.False(noGap.Blocks[0].SourceBlankLineBefore);
        Assert.False(noGap.Blocks[1].SourceBlankLineBefore);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void SelectableRenderBlocksKeepsExplicitProseSourceBlankLinesInsideSelectableIsland()
    {
        var explicitGap = TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(
            TurnInlayMarkdownRenderer.Render("# Heading\n\n\nParagraph with gap.").Bind("msg-gap"));

        Assert.Equal([
            TurnInlayTextBlockKind.SelectableProseIsland,
        ], explicitGap.Select(block => block.Kind).ToArray());
        Assert.Equal("Heading\n\nParagraph with gap.", explicitGap[0].Text);

        var noGap = TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(
            TurnInlayMarkdownRenderer.Render("# Heading\nParagraph without gap.").Bind("msg-no-gap"));

        var noGapIsland = Assert.Single(noGap);
        Assert.Equal(TurnInlayTextBlockKind.SelectableProseIsland, noGapIsland.Kind);
        Assert.Equal("Heading\nParagraph without gap.", noGapIsland.Text);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void RenderPreservesAdditionalBlocksInsideListItems()
    {
        var result = TurnInlayMarkdownRenderer.Render("""
- Primary list paragraph.

  Follow-up paragraph inside the same item.

  > Quote inside the same item.

  ```csharp
  var item = 42;
  ```

  | Name | Value |
  | --- | --- |
  | preserved | yes |

  - Nested child item.
""");

        Assert.Equal([
            TurnInlayTextBlockKind.ListItem,
            TurnInlayTextBlockKind.Paragraph,
            TurnInlayTextBlockKind.Quote,
            TurnInlayTextBlockKind.CodeBlock,
            TurnInlayTextBlockKind.Table,
            TurnInlayTextBlockKind.ListItem,
        ], result.Blocks.Select(block => block.Kind).ToArray());
        Assert.Equal("Primary list paragraph.", result.Blocks[0].Text);
        Assert.Equal("Follow-up paragraph inside the same item.", result.Blocks[1].Text);
        Assert.Equal("Quote inside the same item.", result.Blocks[2].Text);
        Assert.Contains("var item = 42;", result.Blocks[3].Code, StringComparison.Ordinal);
        Assert.Contains("preserved", result.Blocks[4].Text, StringComparison.Ordinal);
        Assert.Equal("Nested child item.", result.Blocks[5].Text);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void RenderStopsInlineTraversalAfterSingleBudgetMarker()
    {
        var overBudgetInlineText = string.Concat(Enumerable.Repeat("`x` ", 4_050)) + "TAIL_SHOULD_NOT_RENDER";

        var block = Assert.Single(TurnInlayMarkdownRenderer.Render(overBudgetInlineText).Blocks);

        Assert.Equal(1, CountOccurrences(block.Text, "[inline content truncated]"));
        Assert.DoesNotContain("TAIL_SHOULD_NOT_RENDER", block.Text, StringComparison.Ordinal);
        Assert.True(block.SurfaceFacts.HasInlineContentTruncation);
        Assert.True(block.SurfaceFacts.IsUnsupportedBoundary);
        Assert.False(block.SurfaceFacts.CanJoinSelectionIsland);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void RenderMarksMarkdownBudgetFallbackAsUnsupportedSelectionBoundary()
    {
        var block = Assert.Single(TurnInlayMarkdownRenderer.Render(new string('x', 200_001)).Blocks);

        Assert.True(block.SurfaceFacts.IsOverBudgetFallback);
        Assert.True(block.SurfaceFacts.IsUnsupportedBoundary);
        Assert.False(block.SurfaceFacts.CanJoinSelectionIsland);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void RenderMarksLinkBudgetOverflowAsUnsupportedInteractiveBoundary()
    {
        var links = string.Join(" ", Enumerable.Range(0, 66).Select(index => $"[link{index}](https://example.com/{index})"));
        var block = Assert.Single(TurnInlayMarkdownRenderer.Render(links).Blocks);

        Assert.Equal(64, block.Links.Count);
        Assert.True(block.SurfaceFacts.HasInteractiveSurface);
        Assert.True(block.SurfaceFacts.HasLinkBudgetOverflow);
        Assert.True(block.SurfaceFacts.IsUnsupportedBoundary);
        Assert.False(block.SurfaceFacts.CanJoinSelectionIsland);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void MarkdownLinksBindRealTargetAsOpenContext()
    {
        var block = Assert.Single(TurnInlayMarkdownRenderer.Render("[safe label](https://example.com/actual-target)").Bind("msg-link"));

        var link = Assert.Single(block.Links);
        Assert.Equal("safe label", link.DisplayName);
        Assert.Equal("https://example.com/actual-target", link.Target);
        Assert.Equal("https://example.com/actual-target", link.DisplayContext);
    }

    [Theory]
    [Trait("Risk", "TranscriptRendering")]
    [InlineData("file:///tmp/readme.md", TurnInlayExternalOpenKind.File)]
    [InlineData("docs/readme.md", TurnInlayExternalOpenKind.File)]
    [InlineData("C:\\Users\\operator\\source\\repos\\chat\\AGENTS.md#L3", TurnInlayExternalOpenKind.File)]
    public void AcceptedFileAndRelativeMarkdownLinksRemainSelectableInlineSpans(string target, TurnInlayExternalOpenKind expectedKind)
    {
        var block = Assert.Single(TurnInlayMarkdownRenderer.Render($"[target label]({target})").Blocks);

        var link = Assert.Single(block.Links);
        Assert.Equal(target, link.Target);
        Assert.Equal(expectedKind, link.Kind);
        Assert.True(block.SurfaceFacts.HasInteractiveSurface);
        Assert.False(block.SurfaceFacts.CanJoinSelectionIsland);
        Assert.NotNull(block.RichLine);
        var linkSpan = Assert.Single(block.RichLine!.LinkSpans);
        Assert.Equal("target label", linkSpan.LabelText);
        Assert.Equal(0, linkSpan.TextStart);
        Assert.Equal("target label".Length, linkSpan.TextLength);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void ImagesWithAcceptedLookingTargetsStayInertOrdinaryText()
    {
        var result = TurnInlayMarkdownRenderer.Render("""
![Web](https://example.com/diagram.png)

![File](file:///tmp/diagram.png)

![Windows](C:/repo/diagram.png)

![Relative](docs/diagram.png)
""");

        Assert.Equal(4, result.Blocks.Count);
        Assert.All(result.Blocks, block =>
        {
            Assert.Empty(block.Links);
            Assert.StartsWith("Image:", block.Text, StringComparison.Ordinal);
            Assert.True(block.SurfaceFacts.CanJoinSelectionIsland);
        });
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void SelectableRenderBlocksGroupsSafeTextLinesAcrossHeadingPermutationsOnlyUntilHardBoundary()
    {
        var source = TurnInlayMarkdownRenderer.Render("""
Intro paragraph.

# Heading A

## Heading B

- simple item

```text
hard boundary
```

After boundary.
""").Bind("msg-selection");

        var rendered = TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(source);

        Assert.Equal([
            TurnInlayTextBlockKind.SelectableProseIsland,
            TurnInlayTextBlockKind.SourceBlankLineSeparator,
            TurnInlayTextBlockKind.CodeBlock,
            TurnInlayTextBlockKind.SourceBlankLineSeparator,
            TurnInlayTextBlockKind.Paragraph,
        ], rendered.Select(block => block.Kind).ToArray());
        Assert.Equal([
            "Intro paragraph.",
            "Heading A",
            "Heading B",
            "• simple item",
        ], rendered[0].RichProseBlocks.Select(block => block.DisplayText).ToArray());
        Assert.Equal("Intro paragraph.\n\nHeading A\n\nHeading B\n\n• simple item", rendered[0].Text);
        Assert.Equal("After boundary.", rendered[4].Text);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void SelectableRenderBlocksGroupsOrderedAndTaskListOrdinaryTextLines()
    {
        var source = TurnInlayMarkdownRenderer.Render("""
Intro paragraph.

3. ordered first
4. ordered second

- [x] completed task
- [ ] pending task

Outro paragraph.
""").Bind("msg-selection-lists");

        var rendered = TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(source);

        Assert.Equal([
            TurnInlayTextBlockKind.SelectableProseIsland,
        ], rendered.Select(block => block.Kind).ToArray());
        var island = Assert.Single(rendered);
        Assert.Equal([
            "Intro paragraph.",
            "3. ordered first",
            "4. ordered second",
            "• [x] completed task",
            "• [ ] pending task",
            "Outro paragraph.",
        ], island.RichProseBlocks.Select(block => block.DisplayText).ToArray());
        Assert.Equal("Intro paragraph.\n\n3. ordered first\n4. ordered second\n\n• [x] completed task\n• [ ] pending task\n\nOutro paragraph.", island.Text);
        Assert.All(island.RichProseBlocks, block => Assert.True(block.CanJoinSelectionIsland));
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void SelectableRenderBlocksPromotesSingleLeadingAndConsecutiveInlineLinkProseToRichOwners()
    {
        var singleLinkOnly = TurnInlayMarkdownRenderer.Render("[Only](https://example.com/only)").Bind("msg-single-link");

        var singleRendered = Assert.Single(TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(singleLinkOnly));
        Assert.Equal(TurnInlayTextBlockKind.SelectableProseIsland, singleRendered.Kind);
        var singleBlock = Assert.Single(singleRendered.RichProseBlocks);
        Assert.Equal("Only", singleBlock.DisplayText);
        Assert.Single(singleBlock.RichLine!.LinkSpans);

        var source = TurnInlayMarkdownRenderer.Render("""
        Leading [first](https://example.com/first) paragraph.

        Consecutive [second](https://example.com/second) paragraph.

        Consecutive [third](https://example.com/third) paragraph.
        """).Bind("msg-consecutive-links");

        var rendered = TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(source);

        Assert.Equal([
            TurnInlayTextBlockKind.SelectableProseIsland,
        ], rendered.Select(block => block.Kind).ToArray());
        Assert.Equal([
            "Leading first paragraph.",
            "Consecutive second paragraph.",
            "Consecutive third paragraph.",
        ], rendered[0].RichProseBlocks.Select(block => block.DisplayText).ToArray());
        Assert.Equal("Leading first paragraph.\n\nConsecutive second paragraph.\n\nConsecutive third paragraph.", rendered[0].Text);
        Assert.All(rendered[0].RichProseBlocks, block =>
        {
            Assert.True(block.HasLinks);
            Assert.NotNull(block.RichLine);
            Assert.Single(block.RichLine!.LinkSpans);
        });
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void SelectableRenderBlocksKeepsInlineTruncationAndLinkOverflowOutOfOrdinaryIslands()
    {
        var overBudgetInlineText = string.Concat(Enumerable.Repeat("`x` ", 4_050));
        var linkOverflowText = string.Join(" ", Enumerable.Range(0, 66).Select(index => $"[link{index}](https://example.com/{index})"));
        var source = TurnInlayMarkdownRenderer.Render($$"""
Intro paragraph.

{{overBudgetInlineText}}

Middle paragraph.

{{linkOverflowText}}

Outro paragraph.
""").Bind("msg-selection-fallback-boundaries");

        var rendered = TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(source);

        Assert.Equal([
            TurnInlayTextBlockKind.Paragraph,
            TurnInlayTextBlockKind.SourceBlankLineSeparator,
            TurnInlayTextBlockKind.Paragraph,
            TurnInlayTextBlockKind.SourceBlankLineSeparator,
            TurnInlayTextBlockKind.Paragraph,
            TurnInlayTextBlockKind.SourceBlankLineSeparator,
            TurnInlayTextBlockKind.Paragraph,
            TurnInlayTextBlockKind.SourceBlankLineSeparator,
            TurnInlayTextBlockKind.Paragraph,
        ], rendered.Select(block => block.Kind).ToArray());
        Assert.True(rendered[2].HasInlineContentTruncation);
        Assert.True(rendered[6].HasLinkBudgetOverflow);
        Assert.False(rendered[2].CanJoinSelectionIsland);
        Assert.False(rendered[6].CanJoinSelectionIsland);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void RichInlineModelPreservesRenderedTextStylesAndLinkOffsets()
    {
        var block = Assert.Single(TurnInlayMarkdownRenderer.Render("This has **bold**, *italic*, ***both***, ~~strike~~, `code`, &amp;, and [GitHub](https://github.com).").Blocks);

        Assert.Equal("This has bold, italic, both, strike, code, &, and GitHub.", block.Text);
        Assert.NotNull(block.RichLine);
        Assert.Equal(block.Text, block.RichLine!.Text);
        Assert.Contains(block.RichLine.Spans, span => span.Text == "bold" && span.Style.HasFlag(TurnInlayRichTextSpanStyle.Strong));
        Assert.Contains(block.RichLine.Spans, span => span.Text == "italic" && span.Style.HasFlag(TurnInlayRichTextSpanStyle.Emphasis));
        Assert.Contains(block.RichLine.Spans, span => span.Text == "both" && span.Style.HasFlag(TurnInlayRichTextSpanStyle.Strong) && span.Style.HasFlag(TurnInlayRichTextSpanStyle.Emphasis));
        Assert.Contains(block.RichLine.Spans, span => span.Text == "strike" && span.Style.HasFlag(TurnInlayRichTextSpanStyle.Strikethrough));
        Assert.Contains(block.RichLine.Spans, span => span.Text == "code" && span.Style.HasFlag(TurnInlayRichTextSpanStyle.InlineCode));
        var linkSpan = Assert.Single(block.RichLine.LinkSpans);
        Assert.Equal("GitHub", block.Text.Substring(linkSpan.TextStart, linkSpan.TextLength));
        Assert.Contains(block.RichLine.Spans, span => span.Text == "GitHub" && span.Style.HasFlag(TurnInlayRichTextSpanStyle.Link));
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void ScreenshotFormattingPayloadKeepsSourceBlankLinesInsideSelectableIslandAndKeepsLinkLabelSelectable()
    {
        var source = TurnInlayMarkdownRenderer.Render("""
        # Complex Markdown Example

        ## Text Formatting

        This paragraph includes **bold text**, *italic text*, ***bold italic text***, ~~strikethrough text~~, `inline code`, and a [link to GitHub](https://github.com).
        """).Bind("msg-screenshot");

        var rendered = TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(source);

        Assert.Equal([
            TurnInlayTextBlockKind.SelectableProseIsland,
        ], rendered.Select(block => block.Kind).ToArray());
        var island = Assert.Single(rendered);
        Assert.Equal("Complex Markdown Example\n\nText Formatting\n\nThis paragraph includes bold text, italic text, bold italic text, strikethrough text, inline code, and a link to GitHub.", island.Text);
        Assert.Contains(island.RichProseBlocks.SelectMany(block => block.RichLine?.LinkSpans ?? []), span => span.LabelText == "link to GitHub");
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void NestedAndLooseListsJoinOnlyAfterIndentedRenderedTextIsFaithful()
    {
        var source = TurnInlayMarkdownRenderer.Render("""
        Intro.

        3. Parent item

           continuation paragraph
           - Nested bullet
             - Deep bullet

        Outro.
        """).Bind("msg-nested-list");

        var rendered = TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(source);

        Assert.Equal([
            TurnInlayTextBlockKind.SelectableProseIsland,
        ], rendered.Select(block => block.Kind).ToArray());
        var island = Assert.Single(rendered);
        Assert.Equal([
            "Intro.",
            "3. Parent item",
            "   continuation paragraph",
            "  • Nested bullet",
            "    • Deep bullet",
            "Outro.",
        ], island.RichProseBlocks.Select(block => block.DisplayText).ToArray());
        Assert.All(island.RichProseBlocks, block => Assert.True(block.CanJoinSelectionIsland));
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void LooseListContinuationParagraphWithAcceptedLinkKeepsIndentationWhenJoined()
    {
        var source = TurnInlayMarkdownRenderer.Render("""
        Intro.

        3. Parent item

           continuation with [Docs](https://example.com/docs)

        Outro.
        """).Bind("msg-link-list-continuation");

        var rendered = TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(source);

        Assert.Equal([
            TurnInlayTextBlockKind.SelectableProseIsland,
        ], rendered.Select(block => block.Kind).ToArray());

        var island = Assert.Single(rendered);
        var continuation = Assert.Single(island.RichProseBlocks.Where(block => block.DisplayText.Contains("continuation", StringComparison.Ordinal)));
        Assert.False(continuation.CanJoinSelectionIsland);
        Assert.True(continuation.HasLinks);
        Assert.NotNull(continuation.RichLine);
        Assert.Equal("   continuation with Docs", continuation.RichLine!.Text);
        var link = Assert.Single(continuation.RichLine.LinkSpans);
        Assert.Equal("Docs", link.LabelText);
        Assert.Equal("   continuation with ".Length, link.TextStart);
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }
}
