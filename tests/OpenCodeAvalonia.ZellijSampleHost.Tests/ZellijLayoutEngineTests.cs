namespace OpenCodeAvalonia.ZellijSampleHost.Tests;

public sealed class ZellijLayoutEngineTests
{
    [Fact]
    public void EngineUsesLaterCompatibleLayoutInsteadOfHidingPanes()
    {
        const string text = """
swap_tiled_layout name="columns" {
  tab max_panes=8 {
    pane split_direction="vertical" {
      pane name="Focus";
      pane name="Pair";
      pane name="Notes";
    }
  }
}

swap_tiled_layout name="stacked" {
  tab min_panes=1 {
    pane split_direction="horizontal" {
      pane name="Lead";
      pane { children; }
    }
  }
}
""";
        var document = ZellijLayoutParser.Parse(text);
        var panes = Enumerable.Range(1, 5)
            .Select(index => new ZellijPaneDescriptor($"pane-{index}", $"Pane {index}", null))
            .ToArray();

        var arranged = ZellijLayoutEngine.Arrange(document, "columns", panes);

        Assert.Equal("stacked", arranged.LayoutName);
        Assert.Equal(5, arranged.VisiblePanes.Count);
        Assert.Empty(arranged.HiddenPanes);
        Assert.Contains(arranged.Diagnostics, diagnostic => diagnostic.Contains("using compatible layout 'stacked'", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void EngineReportsOverflowWhenNoCompatibleLayoutCanShowAllPanes()
    {
        const string text = """
swap_tiled_layout name="columns" {
  tab max_panes=8 {
    pane split_direction="vertical" {
      pane name="Focus";
      pane name="Pair";
      pane name="Notes";
    }
  }
}
""";
        var document = ZellijLayoutParser.Parse(text);
        var panes = Enumerable.Range(1, 5)
            .Select(index => new ZellijPaneDescriptor($"pane-{index}", $"Pane {index}", null))
            .ToArray();

        var arranged = ZellijLayoutEngine.Arrange(document, "columns", panes);

        Assert.Equal("columns", arranged.LayoutName);
        Assert.Equal(new[] { "pane-1", "pane-2", "pane-3" }, arranged.VisiblePanes.Select(assignment => assignment.Pane.Id));
        Assert.Equal(new[] { "Focus", "Pair", "Notes" }, arranged.VisiblePanes.Select(assignment => assignment.DisplayTitle));
        Assert.Equal(new[] { "pane-4", "pane-5" }, arranged.HiddenPanes.Select(pane => pane.Id));
        Assert.Contains(arranged.Diagnostics, diagnostic => diagnostic.Contains("overflow pane", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void EngineExpandsChildrenPlaceholderForRemainingPanes()
    {
        const string text = """
swap_tiled_layout name="stacked" {
  tab min_panes=1 {
    pane split_direction="horizontal" {
      pane name="Lead";
      pane { children; }
    }
  }
}
""";
        var document = ZellijLayoutParser.Parse(text);
        var panes = Enumerable.Range(1, 4)
            .Select(index => new ZellijPaneDescriptor($"pane-{index}", $"Pane {index}", null))
            .ToArray();

        var arranged = ZellijLayoutEngine.Arrange(document, "stacked", panes);

        Assert.Equal(4, arranged.VisiblePanes.Count);
        Assert.Empty(arranged.HiddenPanes);
        Assert.Equal("Lead", arranged.VisiblePanes[0].DisplayTitle);
        Assert.Equal("Pane 2", arranged.VisiblePanes[1].DisplayTitle);
        Assert.Equal(ZellijSplitDirection.Horizontal, arranged.Root.SplitDirection);
    }
}
