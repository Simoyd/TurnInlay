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
        Assert.Contains("| Name", result.Blocks[5].Text, StringComparison.Ordinal);
        Assert.Contains("alpha", result.Blocks[5].Text, StringComparison.Ordinal);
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
        Assert.Contains(result.Blocks, block => block.Kind == OpenCodeTextBlockKind.Paragraph && block.Text.Contains("Image: Architecture (https://example.com/diagram.png)", StringComparison.Ordinal));
        Assert.Contains(result.Blocks, block => block.Kind == OpenCodeTextBlockKind.Paragraph && block.Text.Contains("run it (javascript:alert(1))", StringComparison.Ordinal));
        var mermaid = Assert.Single(result.Blocks.Where(block => block.Kind == OpenCodeTextBlockKind.CodeBlock));
        Assert.Equal("mermaid", mermaid.Language);
        Assert.Contains("graph TD", mermaid.Code, StringComparison.Ordinal);
        Assert.Contains(result.Blocks, block => block.Kind == OpenCodeTextBlockKind.Paragraph && block.Text.Contains("$E = mc^2$", StringComparison.Ordinal));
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
            OpenCodeTextBlockKind.Table,
            OpenCodeTextBlockKind.CodeBlock,
            OpenCodeTextBlockKind.Paragraph,
        ], rendered.Select(block => block.Kind).ToArray());
        Assert.Equal("var answer = 42;", rendered[2].Code);
        Assert.Equal("csharp", rendered[2].Language);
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
            OpenCodeTextBlockKind.SelectableProseIsland,
            OpenCodeTextBlockKind.CodeBlock,
            OpenCodeTextBlockKind.Paragraph,
        ], rendered.Select(block => block.Kind).ToArray());
        Assert.Equal([
            OpenCodeTextBlockKind.Paragraph,
            OpenCodeTextBlockKind.Heading,
            OpenCodeTextBlockKind.Heading,
            OpenCodeTextBlockKind.ListItem,
        ], rendered[0].RichProseBlocks.Select(block => block.Kind).ToArray());
        Assert.Equal("Intro paragraph.", rendered[0].RichProseBlocks[0].Text);
        Assert.Equal("Heading A", rendered[0].RichProseBlocks[1].Text);
        Assert.Equal("Heading B", rendered[0].RichProseBlocks[2].Text);
        Assert.Equal("simple item", rendered[0].RichProseBlocks[3].Text);
        Assert.Equal("After boundary.", rendered[2].Text);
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
