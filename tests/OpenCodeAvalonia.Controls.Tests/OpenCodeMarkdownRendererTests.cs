using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls.Tests;

public sealed class OpenCodeMarkdownRendererTests
{
    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void RenderParsesCommonMarkAndCoreGfmConstructsThroughInternalBlocks()
    {
        var result = OpenCodeMarkdownRenderer.Render("""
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
            OpenCodeTextBlockKind.Heading,
            OpenCodeTextBlockKind.Paragraph,
            OpenCodeTextBlockKind.Paragraph,
            OpenCodeTextBlockKind.ListItem,
            OpenCodeTextBlockKind.ListItem,
            OpenCodeTextBlockKind.Table,
        ], result.Blocks.Select(block => block.Kind).ToArray());

        Assert.Equal("Setext Heading", result.Blocks[0].Text);
        Assert.Equal(1, result.Blocks[0].HeadingLevel);
        Assert.Contains("strong", result.Blocks[1].Text, StringComparison.Ordinal);
        Assert.Contains("inline code", result.Blocks[1].Text, StringComparison.Ordinal);
        Assert.Contains("strike", result.Blocks[1].Text, StringComparison.Ordinal);
        var link = Assert.Single(result.Blocks[1].Links);
        Assert.Equal("https://example.com/path", link.Target);
        Assert.Equal(OpenCodeExternalOpenKind.Url, link.Kind);
        var fileLink = Assert.Single(result.Blocks[2].Links);
        Assert.Equal("C:/repo/src/file.cs", fileLink.Target);
        Assert.Equal(OpenCodeExternalOpenKind.File, fileLink.Kind);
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
        var result = OpenCodeMarkdownRenderer.Render("""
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
        Assert.Contains(result.Blocks, block => block.Kind == OpenCodeTextBlockKind.Paragraph && block.Text.Contains("<script>", StringComparison.Ordinal));
        var imageBlock = Assert.Single(result.Blocks.Where(block => block.Kind == OpenCodeTextBlockKind.Paragraph && block.Text.Contains("Image: Architecture (https://example.com/diagram.png)", StringComparison.Ordinal)));
        Assert.Empty(imageBlock.Links);
        Assert.True(imageBlock.SurfaceFacts.CanJoinSelectionIsland);
        Assert.Contains(result.Blocks, block => block.Kind == OpenCodeTextBlockKind.Paragraph && block.Text.Contains("run it (javascript:alert(1))", StringComparison.Ordinal));
        var mermaid = Assert.Single(result.Blocks.Where(block => block.Kind == OpenCodeTextBlockKind.CodeBlock));
        Assert.Equal("mermaid", mermaid.Language);
        Assert.Contains("graph TD", mermaid.Code, StringComparison.Ordinal);
        Assert.Contains(result.Blocks, block => block.Kind == OpenCodeTextBlockKind.Paragraph && block.Text.Contains("$E = mc^2$", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void RenderHandlesHeadingListCodeAndTrailingLinkSample()
    {
        var result = OpenCodeMarkdownRenderer.Render("""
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
            OpenCodeTextBlockKind.Heading,
            OpenCodeTextBlockKind.ListItem,
            OpenCodeTextBlockKind.ListItem,
            OpenCodeTextBlockKind.CodeBlock,
            OpenCodeTextBlockKind.Paragraph,
        ], result.Blocks.Select(block => block.Kind).ToArray());
        Assert.Equal("Docs", Assert.Single(result.Blocks[^1].Links).DisplayName);

        var rendered = OpenCodeTextBlockViewItem.CreateSelectableRenderBlocks(result.Bind("msg-sample"));
        Assert.Equal([
            OpenCodeTextBlockKind.Heading,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.SelectableProseIsland,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.CodeBlock,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.SelectableProseIsland,
        ], rendered.Select(block => block.Kind).ToArray());
    }


    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void RenderKeepsCodeAndTableBlocksAsSelectionBoundaries()
    {
        var blocks = OpenCodeMarkdownRenderer.Render("""
Intro paragraph.

| A | B |
| - | - |
| 1 | 2 |

```csharp
var answer = 42;
```

Outro paragraph.
""").Bind("msg-markdown-boundaries");

        var rendered = OpenCodeTextBlockViewItem.CreateSelectableRenderBlocks(blocks);

        Assert.Equal([
            OpenCodeTextBlockKind.Paragraph,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.Table,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.CodeBlock,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.Paragraph,
        ], rendered.Select(block => block.Kind).ToArray());
        Assert.Equal(Environment.NewLine, rendered[1].DisplayText);
        Assert.Equal("var answer = 42;", rendered[4].Code);
        Assert.Equal("csharp", rendered[4].Language);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void RenderMarksOnlyExplicitSourceBlankLinesAndCapsMultipleBlankLines()
    {
        var explicitGap = OpenCodeMarkdownRenderer.Render("# Heading\n\n\nParagraph after multiple blank lines.");

        Assert.False(explicitGap.Blocks[0].SourceBlankLineBefore);
        Assert.True(explicitGap.Blocks[1].SourceBlankLineBefore);

        var noGap = OpenCodeMarkdownRenderer.Render("# Heading\nParagraph without blank line.");

        Assert.False(noGap.Blocks[0].SourceBlankLineBefore);
        Assert.False(noGap.Blocks[1].SourceBlankLineBefore);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void SelectableRenderBlocksPreservesExplicitSourceBlankRowsBetweenProseControls()
    {
        var explicitGap = OpenCodeTextBlockViewItem.CreateSelectableRenderBlocks(
            OpenCodeMarkdownRenderer.Render("# Heading\n\n\nParagraph with gap.").Bind("msg-gap"));

        Assert.Equal([
            OpenCodeTextBlockKind.Heading,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.Paragraph,
        ], explicitGap.Select(block => block.Kind).ToArray());
        Assert.Equal(Environment.NewLine, explicitGap[1].DisplayText);

        var noGap = OpenCodeTextBlockViewItem.CreateSelectableRenderBlocks(
            OpenCodeMarkdownRenderer.Render("# Heading\nParagraph without gap.").Bind("msg-no-gap"));

        var noGapIsland = Assert.Single(noGap);
        Assert.Equal(OpenCodeTextBlockKind.SelectableProseIsland, noGapIsland.Kind);
        Assert.Equal("Heading\nParagraph without gap.", noGapIsland.Text);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void RenderPreservesAdditionalBlocksInsideListItems()
    {
        var result = OpenCodeMarkdownRenderer.Render("""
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
            OpenCodeTextBlockKind.ListItem,
            OpenCodeTextBlockKind.Paragraph,
            OpenCodeTextBlockKind.Quote,
            OpenCodeTextBlockKind.CodeBlock,
            OpenCodeTextBlockKind.Table,
            OpenCodeTextBlockKind.ListItem,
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

        var block = Assert.Single(OpenCodeMarkdownRenderer.Render(overBudgetInlineText).Blocks);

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
        var block = Assert.Single(OpenCodeMarkdownRenderer.Render(new string('x', 200_001)).Blocks);

        Assert.True(block.SurfaceFacts.IsOverBudgetFallback);
        Assert.True(block.SurfaceFacts.IsUnsupportedBoundary);
        Assert.False(block.SurfaceFacts.CanJoinSelectionIsland);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void RenderMarksLinkBudgetOverflowAsUnsupportedInteractiveBoundary()
    {
        var links = string.Join(" ", Enumerable.Range(0, 66).Select(index => $"[link{index}](https://example.com/{index})"));
        var block = Assert.Single(OpenCodeMarkdownRenderer.Render(links).Blocks);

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
        var block = Assert.Single(OpenCodeMarkdownRenderer.Render("[safe label](https://example.com/actual-target)").Bind("msg-link"));

        var link = Assert.Single(block.Links);
        Assert.Equal("safe label", link.DisplayName);
        Assert.Equal("https://example.com/actual-target", link.Target);
        Assert.Equal("https://example.com/actual-target", link.DisplayContext);
    }

    [Theory]
    [Trait("Risk", "TranscriptRendering")]
    [InlineData("file:///tmp/readme.md", OpenCodeExternalOpenKind.File)]
    [InlineData("docs/readme.md", OpenCodeExternalOpenKind.File)]
    public void AcceptedFileAndRelativeMarkdownLinksRemainSelectableInlineSpans(string target, OpenCodeExternalOpenKind expectedKind)
    {
        var block = Assert.Single(OpenCodeMarkdownRenderer.Render($"[target label]({target})").Blocks);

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
        var result = OpenCodeMarkdownRenderer.Render("""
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
        var source = OpenCodeMarkdownRenderer.Render("""
Intro paragraph.

# Heading A

## Heading B

- simple item

```text
hard boundary
```

After boundary.
""").Bind("msg-selection");

        var rendered = OpenCodeTextBlockViewItem.CreateSelectableRenderBlocks(source);

        Assert.Equal([
            OpenCodeTextBlockKind.Paragraph,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.Heading,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.Heading,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.SelectableProseIsland,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.CodeBlock,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.Paragraph,
        ], rendered.Select(block => block.Kind).ToArray());
        Assert.Equal("Intro paragraph.", rendered[0].Text);
        Assert.Equal("Heading A", rendered[2].Text);
        Assert.Equal("Heading B", rendered[4].Text);
        Assert.Equal("simple item", Assert.Single(rendered[6].RichProseBlocks).Text);
        Assert.Equal("After boundary.", rendered[10].Text);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void SelectableRenderBlocksGroupsOrderedAndTaskListOrdinaryTextLines()
    {
        var source = OpenCodeMarkdownRenderer.Render("""
Intro paragraph.

3. ordered first
4. ordered second

- [x] completed task
- [ ] pending task

Outro paragraph.
""").Bind("msg-selection-lists");

        var rendered = OpenCodeTextBlockViewItem.CreateSelectableRenderBlocks(source);

        Assert.Equal([
            OpenCodeTextBlockKind.Paragraph,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.SelectableProseIsland,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.SelectableProseIsland,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.Paragraph,
        ], rendered.Select(block => block.Kind).ToArray());
        var orderedIsland = rendered[2];
        var taskIsland = rendered[4];
        Assert.Equal([
            "3. ordered first",
            "4. ordered second",
        ], orderedIsland.RichProseBlocks.Select(block => block.DisplayText).ToArray());
        Assert.Equal([
            "• [x] completed task",
            "• [ ] pending task",
        ], taskIsland.RichProseBlocks.Select(block => block.DisplayText).ToArray());
        Assert.All(orderedIsland.RichProseBlocks.Concat(taskIsland.RichProseBlocks), block => Assert.True(block.CanJoinSelectionIsland));
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void SelectableRenderBlocksPromotesSingleLeadingAndConsecutiveInlineLinkProseToRichOwners()
    {
        var singleLinkOnly = OpenCodeMarkdownRenderer.Render("[Only](https://example.com/only)").Bind("msg-single-link");

        var singleRendered = Assert.Single(OpenCodeTextBlockViewItem.CreateSelectableRenderBlocks(singleLinkOnly));
        Assert.Equal(OpenCodeTextBlockKind.SelectableProseIsland, singleRendered.Kind);
        var singleBlock = Assert.Single(singleRendered.RichProseBlocks);
        Assert.Equal("Only", singleBlock.DisplayText);
        Assert.Single(singleBlock.RichLine!.LinkSpans);

        var source = OpenCodeMarkdownRenderer.Render("""
        Leading [first](https://example.com/first) paragraph.

        Consecutive [second](https://example.com/second) paragraph.

        Consecutive [third](https://example.com/third) paragraph.
        """).Bind("msg-consecutive-links");

        var rendered = OpenCodeTextBlockViewItem.CreateSelectableRenderBlocks(source);

        Assert.Equal([
            OpenCodeTextBlockKind.SelectableProseIsland,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.SelectableProseIsland,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.SelectableProseIsland,
        ], rendered.Select(block => block.Kind).ToArray());
        Assert.Equal([
            "Leading first paragraph.",
            "Consecutive second paragraph.",
            "Consecutive third paragraph.",
        ], rendered.Where(block => block.IsSelectableProseIsland).Select(block => Assert.Single(block.RichProseBlocks).DisplayText).ToArray());
        Assert.All(rendered.Where(block => block.IsSelectableProseIsland).SelectMany(block => block.RichProseBlocks), block =>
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
        var source = OpenCodeMarkdownRenderer.Render($$"""
Intro paragraph.

{{overBudgetInlineText}}

Middle paragraph.

{{linkOverflowText}}

Outro paragraph.
""").Bind("msg-selection-fallback-boundaries");

        var rendered = OpenCodeTextBlockViewItem.CreateSelectableRenderBlocks(source);

        Assert.Equal([
            OpenCodeTextBlockKind.Paragraph,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.Paragraph,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.Paragraph,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.Paragraph,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.Paragraph,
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
        var block = Assert.Single(OpenCodeMarkdownRenderer.Render("This has **bold**, *italic*, ***both***, ~~strike~~, `code`, &amp;, and [GitHub](https://github.com).").Blocks);

        Assert.Equal("This has bold, italic, both, strike, code, &, and GitHub.", block.Text);
        Assert.NotNull(block.RichLine);
        Assert.Equal(block.Text, block.RichLine!.Text);
        Assert.Contains(block.RichLine.Spans, span => span.Text == "bold" && span.Style.HasFlag(OpenCodeRichTextSpanStyle.Strong));
        Assert.Contains(block.RichLine.Spans, span => span.Text == "italic" && span.Style.HasFlag(OpenCodeRichTextSpanStyle.Emphasis));
        Assert.Contains(block.RichLine.Spans, span => span.Text == "both" && span.Style.HasFlag(OpenCodeRichTextSpanStyle.Strong) && span.Style.HasFlag(OpenCodeRichTextSpanStyle.Emphasis));
        Assert.Contains(block.RichLine.Spans, span => span.Text == "strike" && span.Style.HasFlag(OpenCodeRichTextSpanStyle.Strikethrough));
        Assert.Contains(block.RichLine.Spans, span => span.Text == "code" && span.Style.HasFlag(OpenCodeRichTextSpanStyle.InlineCode));
        var linkSpan = Assert.Single(block.RichLine.LinkSpans);
        Assert.Equal("GitHub", block.Text.Substring(linkSpan.TextStart, linkSpan.TextLength));
        Assert.Contains(block.RichLine.Spans, span => span.Text == "GitHub" && span.Style.HasFlag(OpenCodeRichTextSpanStyle.Link));
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void ScreenshotFormattingPayloadGroupsHeadingParagraphAndLinkLabelIntoOneSelectableIsland()
    {
        var source = OpenCodeMarkdownRenderer.Render("""
        # Complex Markdown Example

        ## Text Formatting

        This paragraph includes **bold text**, *italic text*, ***bold italic text***, ~~strikethrough text~~, `inline code`, and a [link to GitHub](https://github.com).
        """).Bind("msg-screenshot");

        var rendered = OpenCodeTextBlockViewItem.CreateSelectableRenderBlocks(source);

        Assert.Equal([
            OpenCodeTextBlockKind.Heading,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.Heading,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.SelectableProseIsland,
        ], rendered.Select(block => block.Kind).ToArray());
        var island = rendered[4];
        Assert.Equal("This paragraph includes bold text, italic text, bold italic text, strikethrough text, inline code, and a link to GitHub.", island.Text);
        Assert.Contains(island.RichProseBlocks.SelectMany(block => block.RichLine?.LinkSpans ?? []), span => span.LabelText == "link to GitHub");
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void NestedAndLooseListsJoinOnlyAfterIndentedRenderedTextIsFaithful()
    {
        var source = OpenCodeMarkdownRenderer.Render("""
        Intro.

        3. Parent item

           continuation paragraph
           - Nested bullet
             - Deep bullet

        Outro.
        """).Bind("msg-nested-list");

        var rendered = OpenCodeTextBlockViewItem.CreateSelectableRenderBlocks(source);

        Assert.Equal([
            OpenCodeTextBlockKind.Paragraph,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.SelectableProseIsland,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.SelectableProseIsland,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.Paragraph,
        ], rendered.Select(block => block.Kind).ToArray());
        var island = rendered[4];
        Assert.Equal([
            "   continuation paragraph",
            "  • Nested bullet",
            "    • Deep bullet",
        ], island.RichProseBlocks.Select(block => block.DisplayText).ToArray());
        Assert.All(island.RichProseBlocks, block => Assert.True(block.CanJoinSelectionIsland));
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void LooseListContinuationParagraphWithAcceptedLinkKeepsIndentationWhenJoined()
    {
        var source = OpenCodeMarkdownRenderer.Render("""
        Intro.

        3. Parent item

           continuation with [Docs](https://example.com/docs)

        Outro.
        """).Bind("msg-link-list-continuation");

        var rendered = OpenCodeTextBlockViewItem.CreateSelectableRenderBlocks(source);

        Assert.Equal([
            OpenCodeTextBlockKind.Paragraph,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.SelectableProseIsland,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.SelectableProseIsland,
            OpenCodeTextBlockKind.SourceBlankLineSeparator,
            OpenCodeTextBlockKind.Paragraph,
        ], rendered.Select(block => block.Kind).ToArray());

        var continuation = Assert.Single(rendered[4].RichProseBlocks);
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
