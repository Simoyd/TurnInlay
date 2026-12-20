namespace TurnInlay.Controls;

[Flags]
internal enum TurnInlayRenderedSurfaceFlags
{
    None = 0,
    RendersAsOrdinaryTextLine = 1 << 0,
    HasInteractiveSurface = 1 << 1,
    HasVisualChrome = 1 << 2,
    OwnsScroll = 1 << 3,
    RequiresSeparateCopyAction = 1 << 4,
    IsCodeSurface = 1 << 5,
    IsTableSurface = 1 << 6,
    IsUnsupportedBoundary = 1 << 7,
    IsOverBudgetFallback = 1 << 8,
    IsParserFallback = 1 << 9,
    IsRenderedBlockBudgetFallback = 1 << 10,
    HasInlineContentTruncation = 1 << 11,
    HasLinkBudgetOverflow = 1 << 12,
    IsUnknownBlockFallback = 1 << 13,
    IsUnknownInlineFallback = 1 << 14,
    RequiresListFidelityBoundary = 1 << 15,
    IsSourceBlankLineSeparator = 1 << 16,
}

internal readonly record struct TurnInlayRenderedSurfaceFacts(TurnInlayRenderedSurfaceFlags Flags)
{
    private const TurnInlayRenderedSurfaceFlags BoundaryFlags =
        TurnInlayRenderedSurfaceFlags.HasInteractiveSurface
        | TurnInlayRenderedSurfaceFlags.HasVisualChrome
        | TurnInlayRenderedSurfaceFlags.OwnsScroll
        | TurnInlayRenderedSurfaceFlags.RequiresSeparateCopyAction
        | TurnInlayRenderedSurfaceFlags.IsCodeSurface
        | TurnInlayRenderedSurfaceFlags.IsTableSurface
        | TurnInlayRenderedSurfaceFlags.IsUnsupportedBoundary
        | TurnInlayRenderedSurfaceFlags.IsOverBudgetFallback
        | TurnInlayRenderedSurfaceFlags.IsParserFallback
        | TurnInlayRenderedSurfaceFlags.IsRenderedBlockBudgetFallback
        | TurnInlayRenderedSurfaceFlags.HasInlineContentTruncation
        | TurnInlayRenderedSurfaceFlags.HasLinkBudgetOverflow
        | TurnInlayRenderedSurfaceFlags.IsUnknownBlockFallback
        | TurnInlayRenderedSurfaceFlags.IsUnknownInlineFallback
        | TurnInlayRenderedSurfaceFlags.RequiresListFidelityBoundary
        | TurnInlayRenderedSurfaceFlags.IsSourceBlankLineSeparator;

    public bool RendersAsOrdinaryTextLine => Has(TurnInlayRenderedSurfaceFlags.RendersAsOrdinaryTextLine);

    public bool HasInteractiveSurface => Has(TurnInlayRenderedSurfaceFlags.HasInteractiveSurface);

    public bool HasVisualChrome => Has(TurnInlayRenderedSurfaceFlags.HasVisualChrome);

    public bool OwnsScroll => Has(TurnInlayRenderedSurfaceFlags.OwnsScroll);

    public bool RequiresSeparateCopyAction => Has(TurnInlayRenderedSurfaceFlags.RequiresSeparateCopyAction);

    public bool IsCodeSurface => Has(TurnInlayRenderedSurfaceFlags.IsCodeSurface);

    public bool IsTableSurface => Has(TurnInlayRenderedSurfaceFlags.IsTableSurface);

    public bool IsUnsupportedBoundary => Has(TurnInlayRenderedSurfaceFlags.IsUnsupportedBoundary);

    public bool IsOverBudgetFallback => Has(TurnInlayRenderedSurfaceFlags.IsOverBudgetFallback);

    public bool IsParserFallback => Has(TurnInlayRenderedSurfaceFlags.IsParserFallback);

    public bool IsRenderedBlockBudgetFallback => Has(TurnInlayRenderedSurfaceFlags.IsRenderedBlockBudgetFallback);

    public bool HasInlineContentTruncation => Has(TurnInlayRenderedSurfaceFlags.HasInlineContentTruncation);

    public bool HasLinkBudgetOverflow => Has(TurnInlayRenderedSurfaceFlags.HasLinkBudgetOverflow);

    public bool IsUnknownBlockFallback => Has(TurnInlayRenderedSurfaceFlags.IsUnknownBlockFallback);

    public bool IsUnknownInlineFallback => Has(TurnInlayRenderedSurfaceFlags.IsUnknownInlineFallback);

    public bool RequiresListFidelityBoundary => Has(TurnInlayRenderedSurfaceFlags.RequiresListFidelityBoundary);

    public bool IsSourceBlankLineSeparator => Has(TurnInlayRenderedSurfaceFlags.IsSourceBlankLineSeparator);

    public bool CanJoinSelectionIsland => RendersAsOrdinaryTextLine && (Flags & BoundaryFlags) == 0;

    public static TurnInlayRenderedSurfaceFacts OrdinaryText(bool hasInteractiveSurface = false)
    {
        var flags = TurnInlayRenderedSurfaceFlags.RendersAsOrdinaryTextLine;
        if (hasInteractiveSurface)
        {
            flags |= TurnInlayRenderedSurfaceFlags.HasInteractiveSurface;
        }

        return new TurnInlayRenderedSurfaceFacts(flags);
    }

    public static TurnInlayRenderedSurfaceFacts CodeSurface()
    {
        return new TurnInlayRenderedSurfaceFacts(
            TurnInlayRenderedSurfaceFlags.IsCodeSurface
            | TurnInlayRenderedSurfaceFlags.OwnsScroll
            | TurnInlayRenderedSurfaceFlags.RequiresSeparateCopyAction);
    }

    public static TurnInlayRenderedSurfaceFacts TableSurface()
    {
        return new TurnInlayRenderedSurfaceFacts(
            TurnInlayRenderedSurfaceFlags.IsTableSurface
            | TurnInlayRenderedSurfaceFlags.HasVisualChrome
            | TurnInlayRenderedSurfaceFlags.OwnsScroll);
    }

    public static TurnInlayRenderedSurfaceFacts VisualChrome()
    {
        return new TurnInlayRenderedSurfaceFacts(TurnInlayRenderedSurfaceFlags.HasVisualChrome);
    }

    public static TurnInlayRenderedSurfaceFacts QuoteSurface(bool hasInteractiveSurface)
    {
        var flags = TurnInlayRenderedSurfaceFlags.HasVisualChrome;
        if (hasInteractiveSurface)
        {
            flags |= TurnInlayRenderedSurfaceFlags.HasInteractiveSurface;
        }

        return new TurnInlayRenderedSurfaceFacts(flags);
    }

    public static TurnInlayRenderedSurfaceFacts UnsupportedBoundary(TurnInlayRenderedSurfaceFlags provenance)
    {
        return new TurnInlayRenderedSurfaceFacts(
            TurnInlayRenderedSurfaceFlags.RendersAsOrdinaryTextLine
            | TurnInlayRenderedSurfaceFlags.IsUnsupportedBoundary
            | provenance);
    }

    public static TurnInlayRenderedSurfaceFacts ListFidelityBoundary()
    {
        return new TurnInlayRenderedSurfaceFacts(
            TurnInlayRenderedSurfaceFlags.RendersAsOrdinaryTextLine
            | TurnInlayRenderedSurfaceFlags.RequiresListFidelityBoundary);
    }

    public static TurnInlayRenderedSurfaceFacts SourceBlankLineSeparator()
    {
        return new TurnInlayRenderedSurfaceFacts(
            TurnInlayRenderedSurfaceFlags.RendersAsOrdinaryTextLine
            | TurnInlayRenderedSurfaceFlags.IsSourceBlankLineSeparator);
    }

    public static TurnInlayRenderedSurfaceFacts FromLegacyKind(TurnInlayTextBlockKind kind, IReadOnlyList<TurnInlayExternalTargetViewItem> links, bool isSimpleFlatListItem)
    {
        return kind switch
        {
            TurnInlayTextBlockKind.Paragraph or TurnInlayTextBlockKind.Heading => OrdinaryText(),
            TurnInlayTextBlockKind.ListItem => OrdinaryText(),
            TurnInlayTextBlockKind.Quote => QuoteSurface(links.Count > 0),
            TurnInlayTextBlockKind.CodeBlock => CodeSurface(),
            TurnInlayTextBlockKind.HorizontalRule => VisualChrome(),
            TurnInlayTextBlockKind.Table => TableSurface(),
            TurnInlayTextBlockKind.SelectableProseIsland => OrdinaryText(),
            TurnInlayTextBlockKind.SourceBlankLineSeparator => SourceBlankLineSeparator(),
            _ => VisualChrome(),
        };
    }

    private bool Has(TurnInlayRenderedSurfaceFlags flag)
    {
        return (Flags & flag) != 0;
    }
}
