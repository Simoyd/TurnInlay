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
            var variant = SelectVariant(layout, panes.Count);
            if (variant is null)
            {
                continue;
            }

            var assigned = new List<ZellijPaneAssignment>();
            var resolvedRoot = ResolveNode(variant.Root, panes, assigned, "slot");
            var hidden = panes.Skip(assigned.Count).ToArray();
            var arrangement = new ZellijArrangedLayout(layout.Name, resolvedRoot, assigned, hidden, diagnostics);
            if (hidden.Length == 0)
            {
                if (bestArrangement is not null && !string.Equals(bestArrangement.LayoutName, arrangement.LayoutName, StringComparison.Ordinal))
                {
                    diagnostics.Add($"Preferred layout '{bestArrangement.LayoutName}' would hide {bestArrangement.HiddenPanes.Count} pane(s); using compatible layout '{arrangement.LayoutName}' instead.");
                }

                return arrangement;
            }

            if (bestArrangement is null || hidden.Length < bestArrangement.HiddenPanes.Count)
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

    private static ZellijLayoutVariant? SelectVariant(ZellijSwapLayout layout, int paneCount)
    {
        var exact = layout.Variants
            .Where(variant => variant.ExactPanes == paneCount)
            .OrderBy(variant => CountLeafSlots(variant.Root))
            .FirstOrDefault();
        if (exact is not null)
        {
            return exact;
        }

        var max = layout.Variants
            .Where(variant => variant.ExactPanes is null && variant.MaxPanes is not null && paneCount <= variant.MaxPanes)
            .OrderBy(variant => variant.MaxPanes)
            .ThenBy(variant => CountLeafSlots(variant.Root))
            .FirstOrDefault();
        if (max is not null)
        {
            return max;
        }

        return layout.Variants
            .Where(variant => variant.ExactPanes is null && variant.MaxPanes is null && variant.MinPanes is not null && paneCount >= variant.MinPanes)
            .OrderByDescending(variant => variant.MinPanes)
            .ThenBy(variant => CountLeafSlots(variant.Root))
            .FirstOrDefault()
            ?? layout.Variants.FirstOrDefault(variant => variant.ExactPanes is null && variant.MinPanes is null && variant.MaxPanes is null);
    }

    private static ZellijResolvedNode ResolveNode(
        ZellijPaneNode node,
        IReadOnlyList<ZellijPaneDescriptor> panes,
        List<ZellijPaneAssignment> assigned,
        string slotPrefix)
    {
        if (node.Children.Count == 0 && !node.HasChildrenPlaceholder)
        {
            return ResolveLeaf(node, panes, assigned, slotPrefix);
        }

        var children = new List<ZellijResolvedNode>();
        for (var i = 0; i < node.Children.Count; i++)
        {
            var child = ResolveNode(node.Children[i], panes, assigned, $"{slotPrefix}.{i + 1}");
            if (child.Assignment is not null || child.Children.Count > 0)
            {
                children.Add(child);
            }
        }

        if (node.HasChildrenPlaceholder)
        {
            var placeholderIndex = 1;
            while (assigned.Count < panes.Count)
            {
                children.Add(ResolveLeaf(node, panes, assigned, $"{slotPrefix}.children.{placeholderIndex++}"));
            }
        }

        return new ZellijResolvedNode(node.SplitDirection ?? ZellijSplitDirection.Vertical, children, null, node.SizePercent);
    }

    private static ZellijResolvedNode ResolveLeaf(
        ZellijPaneNode node,
        IReadOnlyList<ZellijPaneDescriptor> panes,
        List<ZellijPaneAssignment> assigned,
        string slotId)
    {
        if (assigned.Count >= panes.Count)
        {
            return new ZellijResolvedNode(null, Array.Empty<ZellijResolvedNode>(), null, node.SizePercent);
        }

        var pane = panes[assigned.Count];
        var assignment = new ZellijPaneAssignment(
            pane,
            slotId,
            string.IsNullOrWhiteSpace(node.Name) ? pane.Title : node.Name!,
            node.SizePercent);
        assigned.Add(assignment);
        return new ZellijResolvedNode(null, Array.Empty<ZellijResolvedNode>(), assignment, node.SizePercent);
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
            .Select((pane, index) => new ZellijPaneAssignment(pane, $"fallback.{index + 1}", pane.Title, null))
            .ToArray();
        var root = new ZellijResolvedNode(
            ZellijSplitDirection.Vertical,
            assigned.Select(assignment => new ZellijResolvedNode(null, Array.Empty<ZellijResolvedNode>(), assignment, null)).ToArray(),
            null,
            null);
        return new ZellijArrangedLayout(layoutName, root, assigned, Array.Empty<ZellijPaneDescriptor>(), diagnostics);
    }
}
