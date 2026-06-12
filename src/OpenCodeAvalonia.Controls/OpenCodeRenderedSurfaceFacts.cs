namespace OpenCodeAvalonia.Controls;

[Flags]
internal enum OpenCodeRenderedSurfaceFlags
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

internal readonly record struct OpenCodeRenderedSurfaceFacts(OpenCodeRenderedSurfaceFlags Flags)
{
    private const OpenCodeRenderedSurfaceFlags BoundaryFlags =
        OpenCodeRenderedSurfaceFlags.HasInteractiveSurface
        | OpenCodeRenderedSurfaceFlags.HasVisualChrome
        | OpenCodeRenderedSurfaceFlags.OwnsScroll
        | OpenCodeRenderedSurfaceFlags.RequiresSeparateCopyAction
        | OpenCodeRenderedSurfaceFlags.IsCodeSurface
        | OpenCodeRenderedSurfaceFlags.IsTableSurface
        | OpenCodeRenderedSurfaceFlags.IsUnsupportedBoundary
        | OpenCodeRenderedSurfaceFlags.IsOverBudgetFallback
        | OpenCodeRenderedSurfaceFlags.IsParserFallback
        | OpenCodeRenderedSurfaceFlags.IsRenderedBlockBudgetFallback
        | OpenCodeRenderedSurfaceFlags.HasInlineContentTruncation
        | OpenCodeRenderedSurfaceFlags.HasLinkBudgetOverflow
        | OpenCodeRenderedSurfaceFlags.IsUnknownBlockFallback
        | OpenCodeRenderedSurfaceFlags.IsUnknownInlineFallback
        | OpenCodeRenderedSurfaceFlags.RequiresListFidelityBoundary
        | OpenCodeRenderedSurfaceFlags.IsSourceBlankLineSeparator;

    public bool RendersAsOrdinaryTextLine => Has(OpenCodeRenderedSurfaceFlags.RendersAsOrdinaryTextLine);

    public bool HasInteractiveSurface => Has(OpenCodeRenderedSurfaceFlags.HasInteractiveSurface);

    public bool HasVisualChrome => Has(OpenCodeRenderedSurfaceFlags.HasVisualChrome);

    public bool OwnsScroll => Has(OpenCodeRenderedSurfaceFlags.OwnsScroll);

    public bool RequiresSeparateCopyAction => Has(OpenCodeRenderedSurfaceFlags.RequiresSeparateCopyAction);

    public bool IsCodeSurface => Has(OpenCodeRenderedSurfaceFlags.IsCodeSurface);

    public bool IsTableSurface => Has(OpenCodeRenderedSurfaceFlags.IsTableSurface);

    public bool IsUnsupportedBoundary => Has(OpenCodeRenderedSurfaceFlags.IsUnsupportedBoundary);

    public bool IsOverBudgetFallback => Has(OpenCodeRenderedSurfaceFlags.IsOverBudgetFallback);

    public bool IsParserFallback => Has(OpenCodeRenderedSurfaceFlags.IsParserFallback);

    public bool IsRenderedBlockBudgetFallback => Has(OpenCodeRenderedSurfaceFlags.IsRenderedBlockBudgetFallback);

    public bool HasInlineContentTruncation => Has(OpenCodeRenderedSurfaceFlags.HasInlineContentTruncation);

    public bool HasLinkBudgetOverflow => Has(OpenCodeRenderedSurfaceFlags.HasLinkBudgetOverflow);

    public bool IsUnknownBlockFallback => Has(OpenCodeRenderedSurfaceFlags.IsUnknownBlockFallback);

    public bool IsUnknownInlineFallback => Has(OpenCodeRenderedSurfaceFlags.IsUnknownInlineFallback);

    public bool RequiresListFidelityBoundary => Has(OpenCodeRenderedSurfaceFlags.RequiresListFidelityBoundary);

    public bool IsSourceBlankLineSeparator => Has(OpenCodeRenderedSurfaceFlags.IsSourceBlankLineSeparator);

    public bool CanJoinSelectionIsland => RendersAsOrdinaryTextLine && (Flags & BoundaryFlags) == 0;

    public static OpenCodeRenderedSurfaceFacts OrdinaryText(bool hasInteractiveSurface = false)
    {
        var flags = OpenCodeRenderedSurfaceFlags.RendersAsOrdinaryTextLine;
        if (hasInteractiveSurface)
        {
            flags |= OpenCodeRenderedSurfaceFlags.HasInteractiveSurface;
        }

        return new OpenCodeRenderedSurfaceFacts(flags);
    }

    public static OpenCodeRenderedSurfaceFacts CodeSurface()
    {
        return new OpenCodeRenderedSurfaceFacts(
            OpenCodeRenderedSurfaceFlags.IsCodeSurface
            | OpenCodeRenderedSurfaceFlags.OwnsScroll
            | OpenCodeRenderedSurfaceFlags.RequiresSeparateCopyAction);
    }

    public static OpenCodeRenderedSurfaceFacts TableSurface()
    {
        return new OpenCodeRenderedSurfaceFacts(
            OpenCodeRenderedSurfaceFlags.IsTableSurface
            | OpenCodeRenderedSurfaceFlags.HasVisualChrome
            | OpenCodeRenderedSurfaceFlags.OwnsScroll);
    }

    public static OpenCodeRenderedSurfaceFacts VisualChrome()
    {
        return new OpenCodeRenderedSurfaceFacts(OpenCodeRenderedSurfaceFlags.HasVisualChrome);
    }

    public static OpenCodeRenderedSurfaceFacts QuoteSurface(bool hasInteractiveSurface)
    {
        var flags = OpenCodeRenderedSurfaceFlags.HasVisualChrome;
        if (hasInteractiveSurface)
        {
            flags |= OpenCodeRenderedSurfaceFlags.HasInteractiveSurface;
        }

        return new OpenCodeRenderedSurfaceFacts(flags);
    }

    public static OpenCodeRenderedSurfaceFacts UnsupportedBoundary(OpenCodeRenderedSurfaceFlags provenance)
    {
        return new OpenCodeRenderedSurfaceFacts(
            OpenCodeRenderedSurfaceFlags.RendersAsOrdinaryTextLine
            | OpenCodeRenderedSurfaceFlags.IsUnsupportedBoundary
            | provenance);
    }

    public static OpenCodeRenderedSurfaceFacts ListFidelityBoundary()
    {
        return new OpenCodeRenderedSurfaceFacts(
            OpenCodeRenderedSurfaceFlags.RendersAsOrdinaryTextLine
            | OpenCodeRenderedSurfaceFlags.RequiresListFidelityBoundary);
    }

    public static OpenCodeRenderedSurfaceFacts SourceBlankLineSeparator()
    {
        return new OpenCodeRenderedSurfaceFacts(
            OpenCodeRenderedSurfaceFlags.RendersAsOrdinaryTextLine
            | OpenCodeRenderedSurfaceFlags.IsSourceBlankLineSeparator);
    }

    public static OpenCodeRenderedSurfaceFacts FromLegacyKind(OpenCodeTextBlockKind kind, IReadOnlyList<OpenCodeExternalTargetViewItem> links, bool isSimpleFlatListItem)
    {
        return kind switch
        {
            OpenCodeTextBlockKind.Paragraph or OpenCodeTextBlockKind.Heading => OrdinaryText(),
            OpenCodeTextBlockKind.ListItem => OrdinaryText(),
            OpenCodeTextBlockKind.Quote => QuoteSurface(links.Count > 0),
            OpenCodeTextBlockKind.CodeBlock => CodeSurface(),
            OpenCodeTextBlockKind.HorizontalRule => VisualChrome(),
            OpenCodeTextBlockKind.Table => TableSurface(),
            OpenCodeTextBlockKind.SelectableProseIsland => OrdinaryText(),
            OpenCodeTextBlockKind.SourceBlankLineSeparator => SourceBlankLineSeparator(),
            _ => VisualChrome(),
        };
    }

    private bool Has(OpenCodeRenderedSurfaceFlags flag)
    {
        return (Flags & flag) != 0;
    }
}
