using Avalonia;

namespace TurnInlay.Controls;

internal enum TurnInlayTextBlockKind
{
    Paragraph,
    Heading,
    Quote,
    ListItem,
    CodeBlock,
    HorizontalRule,
    Table,
    SelectableProseIsland,
    SourceBlankLineSeparator,
}

internal sealed class TurnInlayTextBlockViewItem
{
    public TurnInlayTextBlockViewItem(
        string messageId,
        TurnInlayTextBlockKind kind,
        string text,
        int headingLevel,
        string? prefix,
        string code,
        string? language,
        IReadOnlyList<TurnInlayCodeLineViewItem> codeLines,
        IReadOnlyList<TurnInlayExternalTargetViewItem> links,
        TurnInlayRichTextLineViewItem? richLine = null,
        IReadOnlyList<TurnInlayTextBlockViewItem>? richProseBlocks = null,
        bool isSimpleFlatListItem = false,
        TurnInlayRenderedSurfaceFacts? surfaceFacts = null,
        bool sourceBlankLineBefore = false,
        double visualSpacingBefore = 0,
        double sourceBlankLineVisualHeight = 0,
        bool allowsGranularActions = true)
    {
        MessageId = messageId;
        Kind = kind;
        Text = text;
        HeadingLevel = headingLevel;
        Prefix = prefix;
        Code = code;
        Language = language;
        CodeLines = codeLines;
        Links = links;
        RichLine = richLine;
        RichProseBlocks = richProseBlocks ?? Array.Empty<TurnInlayTextBlockViewItem>();
        IsSimpleFlatListItem = isSimpleFlatListItem;
        SurfaceFacts = surfaceFacts ?? TurnInlayRenderedSurfaceFacts.FromLegacyKind(kind, links, isSimpleFlatListItem);
        SourceBlankLineBefore = sourceBlankLineBefore;
        VisualSpacingBefore = Math.Max(0, visualSpacingBefore);
        SourceBlankLineVisualHeight = Math.Max(0, sourceBlankLineVisualHeight);
        AllowsGranularActions = allowsGranularActions;
    }

    public string MessageId { get; }

    public TurnInlayTextBlockKind Kind { get; }

    public string Text { get; }

    public int HeadingLevel { get; }

    public string? Prefix { get; }

    public string Code { get; }

    public string? Language { get; }

    public IReadOnlyList<TurnInlayCodeLineViewItem> CodeLines { get; }

    public IReadOnlyList<TurnInlayExternalTargetViewItem> Links { get; }

    public TurnInlayRichTextLineViewItem? RichLine { get; }

    public IReadOnlyList<TurnInlayTextBlockViewItem> RichProseBlocks { get; }

    public bool IsSimpleFlatListItem { get; }

    public TurnInlayRenderedSurfaceFacts SurfaceFacts { get; }

    public bool SourceBlankLineBefore { get; }

    public double VisualSpacingBefore { get; }

    public Thickness VisualMargin => new(0, VisualSpacingBefore, 0, 0);

    public double SourceBlankLineVisualHeight { get; }

    public bool AllowsGranularActions { get; }

    public bool RendersAsOrdinaryTextLine => SurfaceFacts.RendersAsOrdinaryTextLine;

    public bool HasInteractiveSurface => SurfaceFacts.HasInteractiveSurface;

    public bool HasVisualChrome => SurfaceFacts.HasVisualChrome;

    public bool OwnsScroll => SurfaceFacts.OwnsScroll;

    public bool RequiresSeparateCopyAction => SurfaceFacts.RequiresSeparateCopyAction;

    public bool IsUnsupportedBoundary => SurfaceFacts.IsUnsupportedBoundary;

    public bool IsOverBudgetFallback => SurfaceFacts.IsOverBudgetFallback;

    public bool IsParserFallback => SurfaceFacts.IsParserFallback;

    public bool IsRenderedBlockBudgetFallback => SurfaceFacts.IsRenderedBlockBudgetFallback;

    public bool HasInlineContentTruncation => SurfaceFacts.HasInlineContentTruncation;

    public bool HasLinkBudgetOverflow => SurfaceFacts.HasLinkBudgetOverflow;

    public bool IsUnknownBlockFallback => SurfaceFacts.IsUnknownBlockFallback;

    public bool IsUnknownInlineFallback => SurfaceFacts.IsUnknownInlineFallback;

    public bool RequiresListFidelityBoundary => SurfaceFacts.RequiresListFidelityBoundary;

    public bool CanJoinSelectionIsland => SurfaceFacts.CanJoinSelectionIsland;

    public bool RequiresRichProseOwner => RichLine?.RequiresRichOwner == true;

    public bool HasRichProseHeading => IsHeading || RichProseBlocks.Any(static block => block.HasRichProseHeading);

    public double RichProseLineHeight => HasRichProseHeading
        ? TurnInlayMarkdownVisualSpacing.HeadingLineHeight
        : TurnInlayMarkdownVisualSpacing.ReferenceLineHeight;

    public bool HasStandaloneLinks => AllowsGranularActions && HasLinks && HasInteractiveSurface;

    public string DisplayText => string.IsNullOrEmpty(Prefix)
        ? Text
        : $"{Prefix}{(Prefix.EndsWith(' ') ? string.Empty : " ")}{Text}";

    public string DetailText => IsCodeBlock ? Code : DisplayText;

    public string LanguageLabel => string.IsNullOrWhiteSpace(Language)
        ? "code"
        : Language!;

    public bool IsParagraph => Kind == TurnInlayTextBlockKind.Paragraph;

    public bool IsHeading => Kind == TurnInlayTextBlockKind.Heading;

    public bool IsQuote => Kind == TurnInlayTextBlockKind.Quote;

    public bool IsListItem => Kind == TurnInlayTextBlockKind.ListItem;

    public bool IsCodeBlock => Kind == TurnInlayTextBlockKind.CodeBlock;

    public bool IsHorizontalRule => Kind == TurnInlayTextBlockKind.HorizontalRule;

    public bool IsTable => Kind == TurnInlayTextBlockKind.Table;

    public bool IsSelectableProseIsland => Kind == TurnInlayTextBlockKind.SelectableProseIsland;

    public bool IsSourceBlankLineSeparator => Kind == TurnInlayTextBlockKind.SourceBlankLineSeparator;

    public bool HasLinks => Links.Count > 0;

    public bool CanCopyCode => AllowsGranularActions && IsCodeBlock && !string.IsNullOrWhiteSpace(Code);

    public double HeadingFontSize => HeadingLevel switch
    {
        1 => TurnInlayMarkdownVisualSpacing.Heading1FontSize,
        2 => TurnInlayMarkdownVisualSpacing.Heading2FontSize,
        3 => TurnInlayMarkdownVisualSpacing.Heading3FontSize,
        _ => TurnInlayMarkdownVisualSpacing.BodyFontSize,
    };

    public static TurnInlayTextBlockViewItem CreateParagraph(string messageId, string text)
    {
        return new TurnInlayTextBlockViewItem(
            messageId,
            TurnInlayTextBlockKind.Paragraph,
            text,
            0,
            null,
            string.Empty,
                null,
                Array.Empty<TurnInlayCodeLineViewItem>(),
                Array.Empty<TurnInlayExternalTargetViewItem>());
    }

    public TurnInlayTextBlockViewItem WithoutGranularActions()
    {
        if (!AllowsGranularActions)
        {
            return this;
        }

        return new TurnInlayTextBlockViewItem(
            MessageId,
            Kind,
            Text,
            HeadingLevel,
            Prefix,
            Code,
            Language,
            CodeLines,
            Links.Select(static link => link with { CanActivate = false }).ToArray(),
            RichLine,
            RichProseBlocks.Select(static block => block.WithoutGranularActions()).ToArray(),
            IsSimpleFlatListItem,
            SurfaceFacts,
            SourceBlankLineBefore,
            VisualSpacingBefore,
            SourceBlankLineVisualHeight,
            allowsGranularActions: false);
    }

    public static IReadOnlyList<TurnInlayTextBlockViewItem> CreateSelectableRenderBlocks(IReadOnlyList<TurnInlayTextBlockViewItem> blocks)
    {
        if (blocks.Count == 0)
        {
            return Array.Empty<TurnInlayTextBlockViewItem>();
        }

        var rendered = new List<TurnInlayTextBlockViewItem>(blocks.Count);
        var pendingProse = new List<TurnInlayTextBlockViewItem>();

        void FlushProseIsland()
        {
            if (pendingProse.Count == 0)
            {
                return;
            }

            if (pendingProse.Count == 1 && !pendingProse[0].RequiresRichProseOwner)
            {
                rendered.Add(pendingProse[0]);
                pendingProse.Clear();
                return;
            }

            var proseBlocks = pendingProse.ToArray();
            var text = JoinProseDisplayText(proseBlocks);
            rendered.Add(new TurnInlayTextBlockViewItem(
                proseBlocks[0].MessageId,
                TurnInlayTextBlockKind.SelectableProseIsland,
                text,
                0,
                null,
                string.Empty,
                null,
                Array.Empty<TurnInlayCodeLineViewItem>(),
                Array.Empty<TurnInlayExternalTargetViewItem>(),
                null,
                proseBlocks,
                surfaceFacts: TurnInlayRenderedSurfaceFacts.OrdinaryText(),
                allowsGranularActions: proseBlocks.All(static block => block.AllowsGranularActions)));
            pendingProse.Clear();
        }

        void AddSourceBlankLineSeparatorIfNeeded(TurnInlayTextBlockViewItem block)
        {
            if (block.SourceBlankLineBefore && rendered.Count > 0)
            {
                rendered.Add(CreateSourceBlankLineSeparator(block.MessageId, rendered[^1], block));
            }
        }

        for (var index = 0; index < blocks.Count; index++)
        {
            var block = blocks[index];
            if (block.CanJoinSelectionIsland)
            {
                if (pendingProse.Count == 0)
                {
                    AddSourceBlankLineSeparatorIfNeeded(block);
                }

                pendingProse.Add(block);
                continue;
            }

            if (CanJoinInlineLinkBlock(block))
            {
                if (pendingProse.Count == 0)
                {
                    AddSourceBlankLineSeparatorIfNeeded(block);
                }

                pendingProse.Add(block);
                continue;
            }

            FlushProseIsland();
            AddSourceBlankLineSeparatorIfNeeded(block);
            rendered.Add(block);
        }

        FlushProseIsland();
        return ApplyPairwiseVisualSpacing(rendered);
    }

    private static bool CanJoinInlineLinkBlock(TurnInlayTextBlockViewItem block)
    {
        return block.RendersAsOrdinaryTextLine
            && block.HasLinks
            && block.RichLine?.LinkSpans.Count > 0
            && !block.IsUnsupportedBoundary
            && !block.HasInlineContentTruncation
            && !block.HasLinkBudgetOverflow;
    }

    private static string JoinProseDisplayText(IReadOnlyList<TurnInlayTextBlockViewItem> proseBlocks)
    {
        var builder = new System.Text.StringBuilder();
        for (var index = 0; index < proseBlocks.Count; index++)
        {
            if (index > 0)
            {
                builder.Append(Environment.NewLine);
                if (proseBlocks[index].SourceBlankLineBefore)
                {
                    builder.Append(Environment.NewLine);
                }
            }

            builder.Append(proseBlocks[index].DisplayText);
        }

        return builder.ToString();
    }

    private static IReadOnlyList<TurnInlayTextBlockViewItem> ApplyPairwiseVisualSpacing(IReadOnlyList<TurnInlayTextBlockViewItem> blocks)
    {
        if (blocks.Count <= 1)
        {
            return blocks;
        }

        var spaced = new TurnInlayTextBlockViewItem[blocks.Count];
        spaced[0] = blocks[0].WithVisualSpacingBefore(0);
        for (var index = 1; index < blocks.Count; index++)
        {
            var previous = spaced[index - 1];
            var current = blocks[index];
            var spacing = previous.IsSourceBlankLineSeparator || current.IsSourceBlankLineSeparator
                ? 0
                : TurnInlayMarkdownVisualSpacing.ResolveAdjacentBlockSpacing(previous, current, hasExplicitSourceBlankLine: false);
            spaced[index] = current.WithVisualSpacingBefore(spacing);
        }

        return spaced;
    }

    private TurnInlayTextBlockViewItem WithVisualSpacingBefore(double visualSpacingBefore)
    {
        return new TurnInlayTextBlockViewItem(
            MessageId,
            Kind,
            Text,
            HeadingLevel,
            Prefix,
            Code,
            Language,
            CodeLines,
            Links,
            RichLine,
            RichProseBlocks,
            IsSimpleFlatListItem,
            SurfaceFacts,
            SourceBlankLineBefore,
            visualSpacingBefore,
            SourceBlankLineVisualHeight,
            AllowsGranularActions);
    }

    private static TurnInlayTextBlockViewItem CreateSourceBlankLineSeparator(
        string messageId,
        TurnInlayTextBlockViewItem previous,
        TurnInlayTextBlockViewItem next)
    {
        return new TurnInlayTextBlockViewItem(
            messageId,
            TurnInlayTextBlockKind.SourceBlankLineSeparator,
            string.Empty,
            0,
            null,
            string.Empty,
            null,
            Array.Empty<TurnInlayCodeLineViewItem>(),
            Array.Empty<TurnInlayExternalTargetViewItem>(),
            surfaceFacts: TurnInlayRenderedSurfaceFacts.SourceBlankLineSeparator(),
            sourceBlankLineVisualHeight: TurnInlayMarkdownVisualSpacing.ResolveSourceBlankLineGap(previous, next));
    }

}

internal static class TurnInlayMarkdownVisualSpacing
{
    internal const double BodyFontSize = 15;
    internal const double Heading1FontSize = 22;
    internal const double Heading2FontSize = 18;
    internal const double Heading3FontSize = 16;
    internal const double ReferenceLineHeight = 20;
    internal const double HeadingLineHeight = 26;

    internal static double ResolveSourceBlankLineGap(TurnInlayTextBlockViewItem previous, TurnInlayTextBlockViewItem next)
    {
        return ResolveAdjacentBlockSpacing(previous, next, hasExplicitSourceBlankLine: true);
    }

    internal static double ResolveAdjacentBlockSpacing(
        TurnInlayTextBlockViewItem previous,
        TurnInlayTextBlockViewItem next,
        bool hasExplicitSourceBlankLine)
    {
        var previousRole = ResolveRole(previous, useLastRichBlock: true);
        var nextRole = ResolveRole(next, useLastRichBlock: false);
        var line = ReferenceLineHeight;

        if (previousRole == MarkdownVisualBlockRole.List && nextRole == MarkdownVisualBlockRole.List)
        {
            return 0;
        }

        if (previousRole == MarkdownVisualBlockRole.Rule || nextRole == MarkdownVisualBlockRole.Rule)
        {
            return hasExplicitSourceBlankLine ? line * 0.5 : line * 0.4;
        }

        if (IsChromeBoundary(previousRole) || IsChromeBoundary(nextRole))
        {
            return hasExplicitSourceBlankLine ? line * 0.6 : line * 0.4;
        }

        if (previousRole == MarkdownVisualBlockRole.Heading && nextRole is MarkdownVisualBlockRole.Paragraph or MarkdownVisualBlockRole.List)
        {
            return hasExplicitSourceBlankLine ? line * 0.35 : line * 0.35;
        }

        if (previousRole == MarkdownVisualBlockRole.Heading && nextRole == MarkdownVisualBlockRole.Heading)
        {
            if (ResolveHeadingLevel(previous, useLastRichBlock: true) == 1
                && ResolveHeadingLevel(next, useLastRichBlock: false) == 2)
            {
                return hasExplicitSourceBlankLine ? line * 1.25 : line * 0.6;
            }

            return hasExplicitSourceBlankLine ? line * 0.45 : line * 0.45;
        }

        if ((previousRole is MarkdownVisualBlockRole.Paragraph or MarkdownVisualBlockRole.List) && nextRole == MarkdownVisualBlockRole.Heading)
        {
            return hasExplicitSourceBlankLine ? line * 0.7 : line * 0.8;
        }

        if (previousRole == MarkdownVisualBlockRole.Paragraph && nextRole == MarkdownVisualBlockRole.Paragraph)
        {
            return hasExplicitSourceBlankLine ? line * 0.5 : 0;
        }

        if (previousRole == MarkdownVisualBlockRole.Paragraph && nextRole == MarkdownVisualBlockRole.List)
        {
            return hasExplicitSourceBlankLine ? line * 0.3 : line * 0.35;
        }

        if (previousRole == MarkdownVisualBlockRole.List && nextRole == MarkdownVisualBlockRole.Paragraph)
        {
            return hasExplicitSourceBlankLine ? line * 0.5 : line * 0.5;
        }

        return hasExplicitSourceBlankLine ? line * 0.5 : line * 0.25;
    }

    private static bool IsChromeBoundary(MarkdownVisualBlockRole role)
    {
        return role is MarkdownVisualBlockRole.Code or MarkdownVisualBlockRole.Table or MarkdownVisualBlockRole.Quote;
    }

    private static MarkdownVisualBlockRole ResolveRole(TurnInlayTextBlockViewItem block, bool useLastRichBlock)
    {
        if (block.IsSelectableProseIsland && block.RichProseBlocks.Count > 0)
        {
            return ResolveRole(useLastRichBlock ? block.RichProseBlocks[^1] : block.RichProseBlocks[0], useLastRichBlock);
        }

        if (block.IsHeading)
        {
            return MarkdownVisualBlockRole.Heading;
        }

        if (block.IsListItem)
        {
            return MarkdownVisualBlockRole.List;
        }

        if (block.IsParagraph)
        {
            return MarkdownVisualBlockRole.Paragraph;
        }

        if (block.IsQuote)
        {
            return MarkdownVisualBlockRole.Quote;
        }

        if (block.IsCodeBlock)
        {
            return MarkdownVisualBlockRole.Code;
        }

        if (block.IsTable)
        {
            return MarkdownVisualBlockRole.Table;
        }

        if (block.IsHorizontalRule)
        {
            return MarkdownVisualBlockRole.Rule;
        }

        return MarkdownVisualBlockRole.Other;
    }

    private static int ResolveHeadingLevel(TurnInlayTextBlockViewItem block, bool useLastRichBlock)
    {
        if (block.IsSelectableProseIsland && block.RichProseBlocks.Count > 0)
        {
            return ResolveHeadingLevel(useLastRichBlock ? block.RichProseBlocks[^1] : block.RichProseBlocks[0], useLastRichBlock);
        }

        return block.IsHeading ? block.HeadingLevel : 0;
    }

    private enum MarkdownVisualBlockRole
    {
        Paragraph,
        Heading,
        List,
        Quote,
        Code,
        Table,
        Rule,
        Other,
    }
}

internal sealed record TurnInlayCodeLineViewItem(IReadOnlyList<TurnInlayCodeTokenViewItem> Tokens);

internal sealed record TurnInlayCodeTokenViewItem(string Text, TurnInlaySyntaxTokenKind Kind);
