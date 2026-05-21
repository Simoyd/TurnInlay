namespace OpenCodeAvalonia.ZellijSampleHost.Tests;

public sealed class ZellijLayoutParserTests
{
    [Fact]
    public void ParserLoadsAcceptedSwapLayoutSubsetAndReportsUnsupportedNodes()
    {
        const string text = """
layout {
  pane command="ignored";
  swap_tiled_layout name="vertical" {
    tab max_panes=5 unsupported="ignored" {
      pane split_direction="vertical" size="70%" name="Root" {
        pane name="A" size="40%";
        pane split_direction="horizontal" {
          pane name="B";
          pane { children; }
        }
      }
    }
  }
  swap_floating_layout name="ignored" {}
}
""";

        var document = ZellijLayoutParser.Parse(text);

        var layout = Assert.Single(document.SwapLayouts);
        Assert.Equal("vertical", layout.Name);
        var variant = Assert.Single(layout.Variants);
        Assert.Equal(5, variant.MaxPanes);
        Assert.Equal(ZellijSplitDirection.Vertical, variant.Root.SplitDirection);
        Assert.Equal(70, variant.Root.SizePercent);
        Assert.Equal("Root", variant.Root.Name);
        Assert.Contains(document.Diagnostics, diagnostic => diagnostic.Contains("unsupported layout child 'pane'", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(document.Diagnostics, diagnostic => diagnostic.Contains("unsupported tab property 'unsupported'", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(document.Diagnostics, diagnostic => diagnostic.Contains("swap_floating_layout", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ParserLoadsImportedLocalLayoutSubsetAndFloatingCatalogNames()
    {
        var document = ZellijLayoutParser.Parse(ZellijSampleLayouts.LayoutText);

        Assert.Equal(
            new[] { "test1", "test2", "vertical3", "vertical4", "vertical", "horizontal", "stacked" },
            document.SwapLayouts.Select(layout => layout.Name));
        Assert.Equal(new[] { "staggered", "enlarged", "spread" }, document.FloatingLayouts);
        Assert.Contains(document.SwapLayouts.Single(layout => layout.Name == "vertical3").Variants, variant => variant.ExactPanes == 4);
        Assert.Contains(document.SwapLayouts.Single(layout => layout.Name == "vertical3").Variants, variant => variant.MinPanes == 10);
        Assert.DoesNotContain(document.Diagnostics, diagnostic => diagnostic.Contains("unsupported pane property 'stacked'", StringComparison.OrdinalIgnoreCase));
        Assert.True(document.SwapLayouts.Single(layout => layout.Name == "stacked").Variants.Single().Root.Children[1].IsStacked);
    }

    [Fact]
    public void ParserSubtractsTemplateChromePanesFromTemplateVariantCounts()
    {
        var document = ZellijLayoutParser.Parse(ZellijSampleLayouts.LayoutText);

        var vertical3 = document.SwapLayouts.Single(layout => layout.Name == "vertical3");
        var localStacked = document.SwapLayouts.Single(layout => layout.Name == "stacked");

        Assert.Contains(vertical3.Variants, variant => variant.ExactPanes == 4);
        Assert.Contains(localStacked.Variants, variant => variant.MinPanes == 3);
        Assert.Null(ZellijLayoutEngine.ArrangeSpecificLayout(document, localStacked.Name, CreatePanes(2)));
        Assert.NotNull(ZellijLayoutEngine.ArrangeSpecificLayout(document, localStacked.Name, CreatePanes(3)));
    }

    [Fact]
    public void ParserNormalizesMultipleTopLevelPaneSiblings()
    {
        var document = ZellijLayoutParser.Parse(ZellijSampleLayouts.LayoutText);
        var horizontal = document.SwapLayouts.Single(layout => layout.Name == "horizontal");
        var variant = horizontal.Variants.Single(candidate => candidate.MaxPanes == 2);

        Assert.Equal(2, variant.Root.Children.Count);
        Assert.Equal(ZellijSplitDirection.Horizontal, variant.Root.SplitDirection);
    }

    [Fact]
    public void ParserPreservesImportedVertical4FivePaneAnonymousGroup()
    {
        Assert.DoesNotContain("pane split_direction=\"horizontal\" { pane; pane; }", ZellijSampleLayouts.LayoutText);

        var document = ZellijLayoutParser.Parse(ZellijSampleLayouts.LayoutText);
        var vertical4 = document.SwapLayouts.Single(layout => layout.Name == "vertical4");
        var variant = vertical4.Variants.Single(candidate => candidate.ExactPanes == 5);

        Assert.Equal(ZellijSplitDirection.Vertical, variant.Root.SplitDirection);
        Assert.Equal(4, variant.Root.Children.Count);

        var anonymousGroup = variant.Root.Children[3];
        Assert.Null(anonymousGroup.SplitDirection);
        Assert.Equal(2, anonymousGroup.Children.Count);
        Assert.All(anonymousGroup.Children, child => Assert.Null(child.SplitDirection));
    }

    [Fact]
    public void ParserReadsStackedBooleanDeliberatelyAndReportsInvalidValues()
    {
        const string text = """
swap_tiled_layout name="custom" {
  tab exact_panes=3 {
    pane split_direction="vertical" {
      pane stacked=true { children; }
      pane stacked=false { pane; pane; }
      pane stacked=maybe { pane; pane; }
    }
  }
}
""";

        var document = ZellijLayoutParser.Parse(text);
        var children = document.SwapLayouts.Single().Variants.Single().Root.Children;

        Assert.True(children[0].IsStacked);
        Assert.False(children[1].IsStacked);
        Assert.False(children[2].IsStacked);
        Assert.Contains(document.Diagnostics, diagnostic => diagnostic.Contains("invalid boolean value 'maybe' for 'stacked'", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(document.Diagnostics, diagnostic => diagnostic.Contains("unsupported pane property 'stacked'", StringComparison.OrdinalIgnoreCase));
    }

    private static ZellijPaneDescriptor[] CreatePanes(int count)
    {
        return Enumerable.Range(1, count)
            .Select(index => new ZellijPaneDescriptor($"pane-{index}", $"Pane {index}", null))
            .ToArray();
    }
}
