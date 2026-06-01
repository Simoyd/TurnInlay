namespace OpenCodeAvalonia.Controls;

internal enum OpenCodeTextBlockKind
{
    Paragraph,
    Heading,
    Quote,
    ListItem,
    CodeBlock,
    HorizontalRule,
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
        IReadOnlyList<OpenCodeTextBlockViewItem>? richProseBlocks = null,
        bool isSimpleFlatListItem = false)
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
        RichProseBlocks = richProseBlocks ?? Array.Empty<OpenCodeTextBlockViewItem>();
        IsSimpleFlatListItem = isSimpleFlatListItem;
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

    public IReadOnlyList<OpenCodeTextBlockViewItem> RichProseBlocks { get; }

    public bool IsSimpleFlatListItem { get; }

    public string DisplayText => string.IsNullOrWhiteSpace(Prefix)
        ? Text
        : $"{Prefix} {Text}";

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

            if (pendingProse.Count == 1)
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
                proseBlocks));
            pendingProse.Clear();
        }

        foreach (var block in blocks)
        {
            if (IsSafeSelectableHeading(block))
            {
                FlushProseIsland();
                pendingProse.Add(block);
                continue;
            }

            if (IsSafeSelectableProse(block))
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

    private static bool IsSafeSelectableProse(OpenCodeTextBlockViewItem block)
    {
        return block.Links.Count == 0
            && (block.Kind == OpenCodeTextBlockKind.Paragraph
                || (block.Kind == OpenCodeTextBlockKind.ListItem && block.IsSimpleFlatListItem));
    }

    private static bool IsSafeSelectableHeading(OpenCodeTextBlockViewItem block)
    {
        return block.Links.Count == 0 && block.Kind == OpenCodeTextBlockKind.Heading;
    }
}

internal sealed record OpenCodeCodeLineViewItem(IReadOnlyList<OpenCodeCodeTokenViewItem> Tokens);

internal sealed record OpenCodeCodeTokenViewItem(string Text, OpenCodeSyntaxTokenKind Kind);
