namespace OpenCodeAvalonia.ZellijSampleHost;

public enum ZellijSplitDirection
{
    Vertical,
    Horizontal,
}

public sealed record ZellijLayoutDocument(
    IReadOnlyList<ZellijSwapLayout> SwapLayouts,
    IReadOnlyList<string> FloatingLayouts,
    IReadOnlyList<string> Diagnostics);

public sealed record ZellijSwapLayout(
    string Name,
    IReadOnlyList<ZellijLayoutVariant> Variants);

public sealed record ZellijLayoutVariant(
    int? MinPanes,
    int? MaxPanes,
    int? ExactPanes,
    ZellijPaneNode Root);

public sealed record ZellijPaneNode(
    ZellijSplitDirection? SplitDirection,
    int? SizePercent,
    string? Name,
    IReadOnlyList<ZellijPaneNode> Children,
    bool HasChildrenPlaceholder,
    bool IsStacked = false);

public sealed record ZellijPaneDescriptor(
    string Id,
    string Title,
    string? WorkspaceOverride);

public sealed record ZellijPaneAssignment(
    ZellijPaneDescriptor Pane,
    string SlotId,
    string DisplayTitle,
    string? ExplicitLayoutPaneTitle,
    int? SizePercent);

public sealed record ZellijResolvedNode(
    ZellijSplitDirection? SplitDirection,
    IReadOnlyList<ZellijResolvedNode> Children,
    ZellijPaneAssignment? Assignment,
    int? SizePercent,
    string? StackGroupId = null)
{
    public bool IsLeaf => Assignment is not null;

    public bool IsStacked => StackGroupId is not null;
}

public sealed record ZellijArrangedLayout(
    string LayoutName,
    ZellijResolvedNode Root,
    IReadOnlyList<ZellijPaneAssignment> VisiblePanes,
    IReadOnlyList<ZellijPaneDescriptor> HiddenPanes,
    IReadOnlyList<string> Diagnostics);
