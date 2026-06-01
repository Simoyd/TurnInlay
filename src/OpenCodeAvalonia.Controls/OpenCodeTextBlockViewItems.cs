namespace OpenCodeAvalonia.Controls;

internal enum OpenCodeTextBlockKind
{
    Paragraph,
    Heading,
    Quote,
    ListItem,
    CodeBlock,
    HorizontalRule,
    Table,
    SelectableProseIsland,
}

internal sealed class OpenCodeTextBlockViewItem
{
    public OpenCodeTextBlockViewItem(
        string messageId,
        OpenCodeTextBlockKind kind,
        string text,
        int headingLevel,
        string? prefix,
        string code,
        string? language,
        IReadOnlyList<OpenCodeCodeLineViewItem> codeLines,
        IReadOnlyList<OpenCodeExternalTargetViewItem> links,
        OpenCodeRichTextLineViewItem? richLine = null,
        IReadOnlyList<OpenCodeTextBlockViewItem>? richProseBlocks = null,
        bool isSimpleFlatListItem = false,
        OpenCodeRenderedSurfaceFacts? surfaceFacts = null)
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
        RichProseBlocks = richProseBlocks ?? Array.Empty<OpenCodeTextBlockViewItem>();
        IsSimpleFlatListItem = isSimpleFlatListItem;
        SurfaceFacts = surfaceFacts ?? OpenCodeRenderedSurfaceFacts.FromLegacyKind(kind, links, isSimpleFlatListItem);
    }

    public string MessageId { get; }

    public OpenCodeTextBlockKind Kind { get; }

    public string Text { get; }

    public int HeadingLevel { get; }

    public string? Prefix { get; }

    public string Code { get; }

    public string? Language { get; }

    public IReadOnlyList<OpenCodeCodeLineViewItem> CodeLines { get; }

    public IReadOnlyList<OpenCodeExternalTargetViewItem> Links { get; }

    public OpenCodeRichTextLineViewItem? RichLine { get; }

    public IReadOnlyList<OpenCodeTextBlockViewItem> RichProseBlocks { get; }

    public bool IsSimpleFlatListItem { get; }

    public OpenCodeRenderedSurfaceFacts SurfaceFacts { get; }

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

    public bool HasStandaloneLinks => HasLinks && HasInteractiveSurface;

    public string DisplayText => string.IsNullOrEmpty(Prefix)
        ? Text
        : $"{Prefix}{(Prefix.EndsWith(' ') ? string.Empty : " ")}{Text}";

    public string DetailText => IsCodeBlock ? Code : DisplayText;

    public string LanguageLabel => string.IsNullOrWhiteSpace(Language)
        ? "code"
        : Language!;

    public bool IsParagraph => Kind == OpenCodeTextBlockKind.Paragraph;

    public bool IsHeading => Kind == OpenCodeTextBlockKind.Heading;

    public bool IsQuote => Kind == OpenCodeTextBlockKind.Quote;

    public bool IsListItem => Kind == OpenCodeTextBlockKind.ListItem;

    public bool IsCodeBlock => Kind == OpenCodeTextBlockKind.CodeBlock;

    public bool IsHorizontalRule => Kind == OpenCodeTextBlockKind.HorizontalRule;

    public bool IsTable => Kind == OpenCodeTextBlockKind.Table;

    public bool IsSelectableProseIsland => Kind == OpenCodeTextBlockKind.SelectableProseIsland;

    public bool HasLinks => Links.Count > 0;

    public bool CanCopyCode => IsCodeBlock && !string.IsNullOrWhiteSpace(Code);

    public double HeadingFontSize => HeadingLevel switch
    {
        1 => 20,
        2 => 18,
        3 => 16,
        _ => 14,
    };

    public static OpenCodeTextBlockViewItem CreateParagraph(string messageId, string text)
    {
        return new OpenCodeTextBlockViewItem(
            messageId,
            OpenCodeTextBlockKind.Paragraph,
            text,
            0,
            null,
            string.Empty,
                null,
                Array.Empty<OpenCodeCodeLineViewItem>(),
                Array.Empty<OpenCodeExternalTargetViewItem>());
    }

    public static IReadOnlyList<OpenCodeTextBlockViewItem> CreateSelectableRenderBlocks(IReadOnlyList<OpenCodeTextBlockViewItem> blocks)
    {
        if (blocks.Count == 0)
        {
            return Array.Empty<OpenCodeTextBlockViewItem>();
        }

        var rendered = new List<OpenCodeTextBlockViewItem>(blocks.Count);
        var pendingProse = new List<OpenCodeTextBlockViewItem>();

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
            var text = string.Join(Environment.NewLine, proseBlocks.Select(block => block.DisplayText));
            rendered.Add(new OpenCodeTextBlockViewItem(
                proseBlocks[0].MessageId,
                OpenCodeTextBlockKind.SelectableProseIsland,
                text,
                0,
                null,
                string.Empty,
                null,
                Array.Empty<OpenCodeCodeLineViewItem>(),
                Array.Empty<OpenCodeExternalTargetViewItem>(),
                null,
                proseBlocks,
                surfaceFacts: OpenCodeRenderedSurfaceFacts.OrdinaryText()));
            pendingProse.Clear();
        }

        for (var index = 0; index < blocks.Count; index++)
        {
            var block = blocks[index];
            if (block.CanJoinSelectionIsland)
            {
                pendingProse.Add(block);
                continue;
            }

            if (CanJoinInlineLinkBlock(block))
            {
                pendingProse.Add(block);
                continue;
            }

            FlushProseIsland();
            rendered.Add(block);
        }

        FlushProseIsland();
        return rendered;
    }

    private static bool CanJoinInlineLinkBlock(OpenCodeTextBlockViewItem block)
    {
        return block.RendersAsOrdinaryTextLine
            && block.HasLinks
            && block.RichLine?.LinkSpans.Count > 0
            && !block.IsUnsupportedBoundary
            && !block.HasInlineContentTruncation
            && !block.HasLinkBudgetOverflow;
    }

}

internal sealed record OpenCodeCodeLineViewItem(IReadOnlyList<OpenCodeCodeTokenViewItem> Tokens);

internal sealed record OpenCodeCodeTokenViewItem(string Text, OpenCodeSyntaxTokenKind Kind);
