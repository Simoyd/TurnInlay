namespace OpenCodeAvalonia.ZellijSampleHost;

public static class ZellijLayoutEngine
{
    public static ZellijArrangedLayout Arrange(
        ZellijLayoutDocument document,
        string? preferredLayoutName,
        IReadOnlyList<ZellijPaneDescriptor> panes)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(panes);

        var diagnostics = new List<string>(document.Diagnostics);
        if (panes.Count == 0)
        {
            return new ZellijArrangedLayout(
                preferredLayoutName ?? "empty",
                new ZellijResolvedNode(null, Array.Empty<ZellijResolvedNode>(), null, null),
                Array.Empty<ZellijPaneAssignment>(),
                Array.Empty<ZellijPaneDescriptor>(),
                diagnostics);
        }

        if (document.SwapLayouts.Count == 0)
        {
            diagnostics.Add("No swap_tiled_layout blocks were loaded; using a simple host-owned fallback row.");
            return ArrangeFallback(preferredLayoutName ?? "fallback", panes, diagnostics);
        }

        var candidates = OrderCandidates(document.SwapLayouts, preferredLayoutName).ToArray();
        ZellijArrangedLayout? bestArrangement = null;
        foreach (var layout in candidates)
        {
            var arrangement = ArrangeLayout(layout, panes, diagnostics);
            if (arrangement is null)
            {
                continue;
            }

            var hidden = arrangement.HiddenPanes;
            if (hidden.Count == 0)
            {
                if (bestArrangement is not null && !string.Equals(bestArrangement.LayoutName, arrangement.LayoutName, StringComparison.Ordinal))
                {
                    diagnostics.Add($"Preferred layout '{bestArrangement.LayoutName}' would hide {bestArrangement.HiddenPanes.Count} pane(s); using compatible layout '{arrangement.LayoutName}' instead.");
                }

                return arrangement;
            }

            if (bestArrangement is null || hidden.Count < bestArrangement.HiddenPanes.Count)
            {
                bestArrangement = arrangement;
            }
        }

        if (bestArrangement is not null)
        {
            diagnostics.Add($"Layout '{bestArrangement.LayoutName}' has {bestArrangement.HiddenPanes.Count} overflow pane(s) hidden by the sample shell; no sessions were killed or archived.");
            return bestArrangement;
        }

        diagnostics.Add("No tab variant matched the current pane count; using a simple host-owned fallback row.");
        return ArrangeFallback(preferredLayoutName ?? document.SwapLayouts[0].Name, panes, diagnostics);
    }

    public static ZellijArrangedLayout? ArrangeSpecificLayout(
        ZellijLayoutDocument document,
        string layoutName,
        IReadOnlyList<ZellijPaneDescriptor> panes)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(layoutName);
        ArgumentNullException.ThrowIfNull(panes);

        var diagnostics = new List<string>(document.Diagnostics);
        var layout = document.SwapLayouts.FirstOrDefault(candidate => string.Equals(candidate.Name, layoutName, StringComparison.OrdinalIgnoreCase));
        if (layout is null)
        {
            diagnostics.Add($"Layout '{layoutName}' is not a supported tiled layout.");
            return null;
        }

        var arrangement = ArrangeLayout(layout, panes, diagnostics);
        if (arrangement is null)
        {
            diagnostics.Add($"Layout '{layout.Name}' has no tab variant for {panes.Count} pane(s).");
            return null;
        }

        return arrangement;
    }

    private static IEnumerable<ZellijSwapLayout> OrderCandidates(IReadOnlyList<ZellijSwapLayout> layouts, string? preferredLayoutName)
    {
        if (string.IsNullOrWhiteSpace(preferredLayoutName))
        {
            return layouts;
        }

        var preferredIndex = -1;
        for (var i = 0; i < layouts.Count; i++)
        {
            if (string.Equals(layouts[i].Name, preferredLayoutName, StringComparison.OrdinalIgnoreCase))
            {
                preferredIndex = i;
                break;
            }
        }

        if (preferredIndex < 0)
        {
            return layouts;
        }

        return layouts.Skip(preferredIndex).Concat(layouts.Take(preferredIndex));
    }

    private static ZellijArrangedLayout? ArrangeLayout(
        ZellijSwapLayout layout,
        IReadOnlyList<ZellijPaneDescriptor> panes,
        IReadOnlyList<string> diagnostics)
    {
        ZellijArrangedLayout? bestArrangement = null;
        foreach (var variant in SelectMatchingVariants(layout, panes.Count))
        {
            var arrangement = ArrangeVariant(layout.Name, variant, panes, diagnostics);
            if (arrangement.HiddenPanes.Count == 0)
            {
                return arrangement;
            }

            if (bestArrangement is null || arrangement.HiddenPanes.Count < bestArrangement.HiddenPanes.Count)
            {
                bestArrangement = arrangement;
            }
        }

        return bestArrangement;
    }

    private static IEnumerable<ZellijLayoutVariant> SelectMatchingVariants(ZellijSwapLayout layout, int paneCount)
    {
        var exact = layout.Variants
            .Where(variant => variant.ExactPanes == paneCount)
            .OrderBy(variant => CountLeafSlots(variant.Root));

        var max = layout.Variants
            .Where(variant => variant.ExactPanes is null && variant.MaxPanes is not null && paneCount <= variant.MaxPanes)
            .OrderBy(variant => variant.MaxPanes)
            .ThenBy(variant => CountLeafSlots(variant.Root));

        var min = layout.Variants
            .Where(variant => variant.ExactPanes is null && variant.MaxPanes is null && variant.MinPanes is not null && paneCount >= variant.MinPanes)
            .OrderByDescending(variant => variant.MinPanes)
            .ThenBy(variant => CountLeafSlots(variant.Root));

        var unconstrained = layout.Variants
            .Where(variant => variant.ExactPanes is null && variant.MinPanes is null && variant.MaxPanes is null);

        return exact.Concat(max).Concat(min).Concat(unconstrained);
    }

    private static ZellijResolvedNode ResolveNode(
        ZellijPaneNode node,
        IReadOnlyList<ZellijPaneDescriptor> panes,
        List<ZellijPaneAssignment> assigned,
        string slotPrefix,
        int maxAssignments,
        string layoutName)
    {
        if (node.Children.Count == 0 && !node.HasChildrenPlaceholder)
        {
            return ResolveLeaf(node, panes, assigned, slotPrefix, maxAssignments);
        }

        var children = new List<ZellijResolvedNode>();
        for (var i = 0; i < node.Children.Count; i++)
        {
            var laterReservedSlots = CountRequiredLeafSlots(node.Children.Skip(i + 1));
            var childMaxAssignments = Math.Max(assigned.Count, maxAssignments - laterReservedSlots);
            var child = ResolveNode(node.Children[i], panes, assigned, $"{slotPrefix}.{i + 1}", childMaxAssignments, layoutName);
            if (child.Assignment is not null || child.Children.Count > 0)
            {
                children.Add(child);
            }
        }

        if (node.HasChildrenPlaceholder)
        {
            var placeholderIndex = 1;
            while (assigned.Count < maxAssignments)
            {
                children.Add(ResolveLeaf(node, panes, assigned, $"{slotPrefix}.children.{placeholderIndex++}", maxAssignments));
            }
        }

        var stackGroupId = node.IsStacked ? $"{layoutName}:{slotPrefix}" : null;
        return new ZellijResolvedNode(node.SplitDirection ?? ZellijSplitDirection.Horizontal, children, null, node.SizePercent, stackGroupId);
    }

    private static ZellijResolvedNode ResolveLeaf(
        ZellijPaneNode node,
        IReadOnlyList<ZellijPaneDescriptor> panes,
        List<ZellijPaneAssignment> assigned,
        string slotId,
        int maxAssignments)
    {
        if (assigned.Count >= panes.Count || assigned.Count >= maxAssignments)
        {
            return new ZellijResolvedNode(null, Array.Empty<ZellijResolvedNode>(), null, node.SizePercent);
        }

        var pane = panes[assigned.Count];
        var explicitLayoutPaneTitle = string.IsNullOrWhiteSpace(node.Name) ? null : node.Name.Trim();
        var assignment = new ZellijPaneAssignment(
            pane,
            slotId,
            explicitLayoutPaneTitle ?? pane.Title,
            explicitLayoutPaneTitle,
            node.SizePercent);
        assigned.Add(assignment);
        return new ZellijResolvedNode(null, Array.Empty<ZellijResolvedNode>(), assignment, node.SizePercent);
    }

    private static ZellijArrangedLayout ArrangeVariant(
        string layoutName,
        ZellijLayoutVariant variant,
        IReadOnlyList<ZellijPaneDescriptor> panes,
        IReadOnlyList<string> diagnostics)
    {
        var assigned = new List<ZellijPaneAssignment>();
        var resolvedRoot = ResolveNode(variant.Root, panes, assigned, "slot", panes.Count, layoutName);
        var hidden = panes.Skip(assigned.Count).ToArray();
        return new ZellijArrangedLayout(layoutName, resolvedRoot, assigned, hidden, diagnostics);
    }

    private static int CountRequiredLeafSlots(IEnumerable<ZellijPaneNode> nodes)
    {
        var count = 0;
        foreach (var node in nodes)
        {
            count += CountRequiredLeafSlots(node);
        }

        return count;
    }

    private static int CountRequiredLeafSlots(ZellijPaneNode node)
    {
        if (node.Children.Count == 0)
        {
            return node.HasChildrenPlaceholder ? 0 : 1;
        }

        return CountRequiredLeafSlots(node.Children);
    }

    private static int CountLeafSlots(ZellijPaneNode node)
    {
        if (node.Children.Count == 0)
        {
            return node.HasChildrenPlaceholder ? int.MaxValue : 1;
        }

        var count = 0;
        foreach (var child in node.Children)
        {
            var childCount = CountLeafSlots(child);
            if (childCount == int.MaxValue)
            {
                return int.MaxValue;
            }

            count += childCount;
        }

        return node.HasChildrenPlaceholder ? int.MaxValue : count;
    }

    private static ZellijArrangedLayout ArrangeFallback(string layoutName, IReadOnlyList<ZellijPaneDescriptor> panes, IReadOnlyList<string> diagnostics)
    {
        var assigned = panes
            .Select((pane, index) => new ZellijPaneAssignment(pane, $"fallback.{index + 1}", pane.Title, null, null))
            .ToArray();
        var root = new ZellijResolvedNode(
            ZellijSplitDirection.Vertical,
            assigned.Select(assignment => new ZellijResolvedNode(null, Array.Empty<ZellijResolvedNode>(), assignment, null)).ToArray(),
            null,
            null);
        return new ZellijArrangedLayout(layoutName, root, assigned, Array.Empty<ZellijPaneDescriptor>(), diagnostics);
    }
}
