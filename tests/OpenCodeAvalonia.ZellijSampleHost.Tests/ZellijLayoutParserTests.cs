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
}
