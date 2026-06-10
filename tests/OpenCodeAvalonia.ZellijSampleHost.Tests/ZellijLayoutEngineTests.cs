namespace OpenCodeAvalonia.ZellijSampleHost.Tests;

public sealed class ZellijLayoutEngineTests
{
    [Fact]
    public void EngineUsesLaterCompatibleLayoutInsteadOfHidingPanes()
    {
        const string text = """
swap_tiled_layout name="test1" {
  tab max_panes=8 {
    pane split_direction="vertical" {
      pane name="Focus";
      pane name="Pair";
      pane name="Notes";
    }
  }
}

swap_tiled_layout name="test2" {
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

        var arranged = ZellijLayoutEngine.Arrange(document, "test1", panes);

        Assert.Equal("test2", arranged.LayoutName);
        Assert.Equal(5, arranged.VisiblePanes.Count);
        Assert.Empty(arranged.HiddenPanes);
        Assert.Contains(arranged.Diagnostics, diagnostic => diagnostic.Contains("using compatible layout 'test2'", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void EngineReportsOverflowWhenNoCompatibleLayoutCanShowAllPanes()
    {
        const string text = """
swap_tiled_layout name="test1" {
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

        var arranged = ZellijLayoutEngine.Arrange(document, "test1", panes);

        Assert.Equal("test1", arranged.LayoutName);
        Assert.Equal(new[] { "pane-1", "pane-2", "pane-3" }, arranged.VisiblePanes.Select(assignment => assignment.Pane.Id));
        Assert.Equal(new[] { "Focus", "Pair", "Notes" }, arranged.VisiblePanes.Select(assignment => assignment.DisplayTitle));
        Assert.Equal(new[] { "pane-4", "pane-5" }, arranged.HiddenPanes.Select(pane => pane.Id));
        Assert.Contains(arranged.Diagnostics, diagnostic => diagnostic.Contains("overflow pane", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void EngineExpandsChildrenPlaceholderForRemainingPanes()
    {
        const string text = """
swap_tiled_layout name="test2" {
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

        var arranged = ZellijLayoutEngine.Arrange(document, "test2", panes);

        Assert.Equal(4, arranged.VisiblePanes.Count);
        Assert.Empty(arranged.HiddenPanes);
        Assert.Equal("Lead", arranged.VisiblePanes[0].DisplayTitle);
        Assert.Equal("Pane 2", arranged.VisiblePanes[1].DisplayTitle);
        Assert.Equal("Lead", arranged.VisiblePanes[0].ExplicitLayoutPaneTitle);
        Assert.Null(arranged.VisiblePanes[1].ExplicitLayoutPaneTitle);
        Assert.Equal(ZellijSplitDirection.Horizontal, arranged.Root.SplitDirection);
    }

    [Fact]
    public void EngineTracksExplicitPaneTitlesSeparatelyFromFallbackDisplayTitles()
    {
        const string text = """
swap_tiled_layout name="custom" {
  tab exact_panes=3 {
    pane split_direction="vertical" {
      pane name="Pane 1";
      pane;
      pane name="  Custom  ";
    }
  }
}
""";
        var document = ZellijLayoutParser.Parse(text);
        var panes = CreatePanes(3);

        var arranged = ZellijLayoutEngine.ArrangeSpecificLayout(document, "custom", panes);

        Assert.NotNull(arranged);
        Assert.Equal(new[] { "Pane 1", "Pane 2", "Custom" }, arranged.VisiblePanes.Select(assignment => assignment.DisplayTitle));
        Assert.Equal(new string?[] { "Pane 1", null, "Custom" }, arranged.VisiblePanes.Select(assignment => assignment.ExplicitLayoutPaneTitle));
    }

    [Fact]
    public void SpecificLayoutArrangementDoesNotMaskHiddenPanesWithFallback()
    {
        var document = ZellijLayoutParser.Parse(ZellijSampleLayouts.LayoutText);
        var panes = CreatePanes(5);

        var specific = ZellijLayoutEngine.ArrangeSpecificLayout(document, "test1", panes);
        var fallbackAllowed = ZellijLayoutEngine.Arrange(document, "test1", panes);

        Assert.NotNull(specific);
        Assert.Equal("test1", specific.LayoutName);
        Assert.Equal(2, specific.HiddenPanes.Count);
        Assert.Equal("test2", fallbackAllowed.LayoutName);
        Assert.Empty(fallbackAllowed.HiddenPanes);
    }

    [Fact]
    public void Test2SplitsRemainingPanesAcrossTheBottom()
    {
        var document = ZellijLayoutParser.Parse(ZellijSampleLayouts.LayoutText);

        var arranged = ZellijLayoutEngine.ArrangeSpecificLayout(document, "test2", CreatePanes(5));

        Assert.NotNull(arranged);
        Assert.Empty(arranged.HiddenPanes);
        Assert.Equal(ZellijSplitDirection.Horizontal, arranged.Root.SplitDirection);
        Assert.Equal(2, arranged.Root.Children.Count);
        Assert.Equal("pane-1", arranged.Root.Children[0].Assignment?.Pane.Id);
        Assert.Equal(60, arranged.Root.Children[0].SizePercent);

        var bottomRow = arranged.Root.Children[1];
        Assert.Equal(ZellijSplitDirection.Vertical, bottomRow.SplitDirection);
        Assert.Equal(new[] { "pane-2", "pane-3", "pane-4", "pane-5" }, bottomRow.Children.Select(child => child.Assignment?.Pane.Id));
    }

    [Fact]
    public void EngineReservesLaterFixedSlotsBeforeEarlyChildrenPlaceholders()
    {
        var document = ZellijLayoutParser.Parse(ZellijSampleLayouts.LayoutText);
        var arranged = ZellijLayoutEngine.ArrangeSpecificLayout(document, "vertical", CreatePanes(6));

        Assert.NotNull(arranged);
        Assert.Empty(arranged.HiddenPanes);
        Assert.Equal(6, arranged.VisiblePanes.Count);
        Assert.Equal("slot.1.children.2", arranged.VisiblePanes[1].SlotId);
        Assert.Equal("slot.2.1", arranged.VisiblePanes[2].SlotId);
    }

    [Fact]
    public void SpecificLayoutArrangementUsesLaterViableVariantBeforeReportingHiddenPanes()
    {
        const string text = """
swap_tiled_layout name="target" {
  tab max_panes=4 {
    pane split_direction="vertical" {
      pane;
      pane;
    }
  }
  tab max_panes=4 {
    pane split_direction="vertical" {
      pane;
      pane;
      pane;
    }
  }
}

swap_tiled_layout name="fallback" {
  tab min_panes=1 {
    pane { children; }
  }
}
""";
        var document = ZellijLayoutParser.Parse(text);

        var specific = ZellijLayoutEngine.ArrangeSpecificLayout(document, "target", CreatePanes(3));
        var fallbackAllowed = ZellijLayoutEngine.Arrange(document, "target", CreatePanes(3));

        Assert.NotNull(specific);
        Assert.Equal("target", specific.LayoutName);
        Assert.Empty(specific.HiddenPanes);
        Assert.Equal(3, specific.VisiblePanes.Count);
        Assert.Equal("target", fallbackAllowed.LayoutName);
        Assert.Empty(fallbackAllowed.HiddenPanes);
    }

    [Fact]
    public void ImportedTemplateLayoutsUseUserPaneCountsAfterChromeNormalization()
    {
        var document = ZellijLayoutParser.Parse(ZellijSampleLayouts.LayoutText);

        var vertical3FourPanes = ZellijLayoutEngine.ArrangeSpecificLayout(document, "vertical3", CreatePanes(4));
        var stackedThreePanes = ZellijLayoutEngine.ArrangeSpecificLayout(document, "stacked", CreatePanes(3));
        var stackedTwoPanes = ZellijLayoutEngine.ArrangeSpecificLayout(document, "stacked", CreatePanes(2));

        Assert.NotNull(vertical3FourPanes);
        Assert.Empty(vertical3FourPanes.HiddenPanes);
        Assert.Equal(4, vertical3FourPanes.VisiblePanes.Count);
        Assert.NotNull(stackedThreePanes);
        Assert.Empty(stackedThreePanes.HiddenPanes);
        Assert.Equal(3, stackedThreePanes.VisiblePanes.Count);
        Assert.True(stackedThreePanes.Root.Children[1].IsStacked);
        Assert.Equal("stacked:slot.2", stackedThreePanes.Root.Children[1].StackGroupId);
        Assert.Null(stackedTwoPanes);
    }

    [Fact]
    public void ImportedStackedLayoutAssignsAllChildrenInsideStableStackGroup()
    {
        var document = ZellijLayoutParser.Parse(ZellijSampleLayouts.LayoutText);

        var arranged = ZellijLayoutEngine.ArrangeSpecificLayout(document, "stacked", CreatePanes(5));

        Assert.NotNull(arranged);
        Assert.Empty(arranged.HiddenPanes);
        Assert.Equal(5, arranged.VisiblePanes.Count);
        Assert.Equal(ZellijSplitDirection.Vertical, arranged.Root.SplitDirection);
        var stacked = arranged.Root.Children[1];
        Assert.True(stacked.IsStacked);
        Assert.Equal("stacked:slot.2", stacked.StackGroupId);
        Assert.Equal(new[] { "pane-2", "pane-3", "pane-4", "pane-5" }, stacked.Children.Select(child => child.Assignment?.Pane.Id));
    }

    [Fact]
    public void Vertical4FivePaneVariantStacksFourthAndFifthPanesInFourthColumn()
    {
        var document = ZellijLayoutParser.Parse(ZellijSampleLayouts.LayoutText);

        var arranged = ZellijLayoutEngine.ArrangeSpecificLayout(document, "vertical4", CreatePanes(5));

        Assert.NotNull(arranged);
        Assert.Empty(arranged.HiddenPanes);
        Assert.Equal(5, arranged.VisiblePanes.Count);
        Assert.Equal(ZellijSplitDirection.Vertical, arranged.Root.SplitDirection);
        Assert.Equal(4, arranged.Root.Children.Count);

        var stackedColumn = arranged.Root.Children[3];
        Assert.Equal(ZellijSplitDirection.Horizontal, stackedColumn.SplitDirection);
        Assert.Equal(new[] { "pane-4", "pane-5" }, stackedColumn.Children.Select(child => child.Assignment?.Pane.Id));
    }

    [Fact]
    public void Vertical3FivePaneVariantStacksGroupedColumnsWithoutHidingPanes()
    {
        var document = ZellijLayoutParser.Parse(ZellijSampleLayouts.LayoutText);

        var arranged = ZellijLayoutEngine.ArrangeSpecificLayout(document, "vertical3", CreatePanes(5));

        Assert.NotNull(arranged);
        Assert.Empty(arranged.HiddenPanes);
        Assert.Equal(5, arranged.VisiblePanes.Count);
        Assert.Equal(ZellijSplitDirection.Vertical, arranged.Root.SplitDirection);
        Assert.Equal(3, arranged.Root.Children.Count);

        var firstGroupedColumn = arranged.Root.Children[1];
        var secondGroupedColumn = arranged.Root.Children[2];
        Assert.Equal(ZellijSplitDirection.Horizontal, firstGroupedColumn.SplitDirection);
        Assert.Equal(ZellijSplitDirection.Horizontal, secondGroupedColumn.SplitDirection);
        Assert.Equal(new[] { "pane-2", "pane-3" }, firstGroupedColumn.Children.Select(child => child.Assignment?.Pane.Id));
        Assert.Equal(new[] { "pane-4", "pane-5" }, secondGroupedColumn.Children.Select(child => child.Assignment?.Pane.Id));
    }

    [Fact]
    public void Vertical3HighPaneVariantUsesStackedFirstColumnWithoutHidingPanes()
    {
        var document = ZellijLayoutParser.Parse(ZellijSampleLayouts.LayoutText);

        var arranged = ZellijLayoutEngine.ArrangeSpecificLayout(document, "vertical3", CreatePanes(10));

        Assert.NotNull(arranged);
        Assert.Empty(arranged.HiddenPanes);
        Assert.Equal(10, arranged.VisiblePanes.Count);
        var stackedColumn = arranged.Root.Children[0];
        Assert.True(stackedColumn.IsStacked);
        Assert.Equal("vertical3:slot.1", stackedColumn.StackGroupId);
        Assert.Equal(new[] { "pane-1", "pane-2", "pane-3", "pane-4" }, stackedColumn.Children.Select(child => child.Assignment?.Pane.Id));
    }

    [Fact]
    public void Vertical4HighPaneVariantUsesStackedFirstColumnWithoutHidingPanes()
    {
        var document = ZellijLayoutParser.Parse(ZellijSampleLayouts.LayoutText);

        var arranged = ZellijLayoutEngine.ArrangeSpecificLayout(document, "vertical4", CreatePanes(13));

        Assert.NotNull(arranged);
        Assert.Empty(arranged.HiddenPanes);
        Assert.Equal(13, arranged.VisiblePanes.Count);
        var stackedColumn = arranged.Root.Children[0];
        Assert.True(stackedColumn.IsStacked);
        Assert.Equal("vertical4:slot.1", stackedColumn.StackGroupId);
        Assert.Equal(new[] { "pane-1", "pane-2", "pane-3", "pane-4" }, stackedColumn.Children.Select(child => child.Assignment?.Pane.Id));
    }

    [Fact]
    public void OmittedSplitDirectionResolvesToHorizontalWithoutLayoutNameSpecialCase()
    {
        const string text = """
swap_tiled_layout name="custom" {
  tab exact_panes=2 {
    pane { pane; pane; }
  }
}
""";
        var document = ZellijLayoutParser.Parse(text);

        var arranged = ZellijLayoutEngine.ArrangeSpecificLayout(document, "custom", CreatePanes(2));

        Assert.NotNull(arranged);
        Assert.Empty(arranged.HiddenPanes);
        Assert.Equal(ZellijSplitDirection.Horizontal, arranged.Root.SplitDirection);
        Assert.Equal(new[] { "pane-1", "pane-2" }, arranged.Root.Children.Select(child => child.Assignment?.Pane.Id));
    }

    private static ZellijPaneDescriptor[] CreatePanes(int count)
    {
        return Enumerable.Range(1, count)
            .Select(index => new ZellijPaneDescriptor($"pane-{index}", $"Pane {index}", null))
            .ToArray();
    }
}
