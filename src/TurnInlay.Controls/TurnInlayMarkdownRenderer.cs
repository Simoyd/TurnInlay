using System.Text;
using Markdig;
using Markdig.Extensions.EmphasisExtras;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using TurnInlay.Core;

namespace TurnInlay.Controls;

internal sealed class TurnInlayMarkdownParseResult
{
    public TurnInlayMarkdownParseResult(IReadOnlyList<TurnInlayMarkdownBlockSpec> blocks)
    {
        Blocks = blocks;
    }

    public IReadOnlyList<TurnInlayMarkdownBlockSpec> Blocks { get; }

    public IReadOnlyList<TurnInlayTextBlockViewItem> Bind(string messageId)
    {
        return Blocks.Select(block => block.Bind(messageId)).ToArray();
    }
}

internal sealed record TurnInlayMarkdownBlockSpec(
    TurnInlayTextBlockKind Kind,
    string Text,
    int HeadingLevel,
    string? Prefix,
    string Code,
    string? Language,
    IReadOnlyList<TurnInlayCodeLineSpec> CodeLines,
    IReadOnlyList<TurnInlayExternalTargetSpec> Links,
    TurnInlayRenderedSurfaceFacts SurfaceFacts,
    TurnInlayRichTextLineSpec? RichLine = null,
    bool IsSimpleFlatListItem = false,
    bool SourceBlankLineBefore = false)
{
    public TurnInlayTextBlockViewItem Bind(string messageId)
    {
        return new TurnInlayTextBlockViewItem(
            messageId,
            Kind,
            Text,
            HeadingLevel,
            Prefix,
            Code,
            Language,
            CodeLines.Select(line => line.Bind()).ToArray(),
            Links.Select(link => link.Bind(messageId)).ToArray(),
            RichLine?.Bind(messageId),
            surfaceFacts: SurfaceFacts,
            isSimpleFlatListItem: IsSimpleFlatListItem,
            sourceBlankLineBefore: SourceBlankLineBefore);
    }

    public static TurnInlayMarkdownBlockSpec CreateParagraph(
        string text,
        IReadOnlyList<TurnInlayExternalTargetSpec> links,
        TurnInlayRenderedSurfaceFacts? surfaceFacts = null,
        TurnInlayRichTextLineSpec? richLine = null,
        string? prefix = null)
    {
        return new TurnInlayMarkdownBlockSpec(
            TurnInlayTextBlockKind.Paragraph,
            text,
            0,
            prefix,
            string.Empty,
            null,
            Array.Empty<TurnInlayCodeLineSpec>(),
            links,
            surfaceFacts ?? TurnInlayRenderedSurfaceFacts.OrdinaryText(),
            richLine);
    }

    public static TurnInlayMarkdownBlockSpec CreateHeading(
        string text,
        int headingLevel,
        IReadOnlyList<TurnInlayExternalTargetSpec> links,
        TurnInlayRenderedSurfaceFacts? surfaceFacts = null,
        TurnInlayRichTextLineSpec? richLine = null)
    {
        return new TurnInlayMarkdownBlockSpec(
            TurnInlayTextBlockKind.Heading,
            text,
            headingLevel,
            null,
            string.Empty,
            null,
            Array.Empty<TurnInlayCodeLineSpec>(),
            links,
            surfaceFacts ?? TurnInlayRenderedSurfaceFacts.OrdinaryText(),
            richLine);
    }

    public static TurnInlayMarkdownBlockSpec CreateQuote(string text, IReadOnlyList<TurnInlayExternalTargetSpec> links)
    {
        return new TurnInlayMarkdownBlockSpec(
            TurnInlayTextBlockKind.Quote,
            text,
            0,
            null,
            string.Empty,
            null,
            Array.Empty<TurnInlayCodeLineSpec>(),
            links,
            TurnInlayRenderedSurfaceFacts.QuoteSurface(links.Count > 0));
    }

    public static TurnInlayMarkdownBlockSpec CreateListItem(
        string prefix,
        string text,
        IReadOnlyList<TurnInlayExternalTargetSpec> links,
        bool isSimpleFlatListItem,
        TurnInlayRenderedSurfaceFacts? surfaceFacts = null,
        TurnInlayRichTextLineSpec? richLine = null)
    {
        return new TurnInlayMarkdownBlockSpec(
            TurnInlayTextBlockKind.ListItem,
            text,
            0,
            prefix,
            string.Empty,
            null,
            Array.Empty<TurnInlayCodeLineSpec>(),
            links,
            surfaceFacts ?? TurnInlayRenderedSurfaceFacts.OrdinaryText(),
            richLine,
            isSimpleFlatListItem);
    }

    public static TurnInlayMarkdownBlockSpec CreateCodeBlock(string code, string? language, IReadOnlyList<TurnInlayCodeLineSpec> codeLines)
    {
        return new TurnInlayMarkdownBlockSpec(
            TurnInlayTextBlockKind.CodeBlock,
            string.Empty,
            0,
            null,
            code,
            language,
            codeLines,
            Array.Empty<TurnInlayExternalTargetSpec>(),
            TurnInlayRenderedSurfaceFacts.CodeSurface());
    }

    public static TurnInlayMarkdownBlockSpec CreateHorizontalRule()
    {
        return new TurnInlayMarkdownBlockSpec(
            TurnInlayTextBlockKind.HorizontalRule,
            string.Empty,
            0,
            null,
            string.Empty,
            null,
            Array.Empty<TurnInlayCodeLineSpec>(),
            Array.Empty<TurnInlayExternalTargetSpec>(),
            TurnInlayRenderedSurfaceFacts.VisualChrome());
    }

    public static TurnInlayMarkdownBlockSpec CreateTable(string text)
    {
        return new TurnInlayMarkdownBlockSpec(
            TurnInlayTextBlockKind.Table,
            text,
            0,
            null,
            string.Empty,
            null,
            Array.Empty<TurnInlayCodeLineSpec>(),
            Array.Empty<TurnInlayExternalTargetSpec>(),
            TurnInlayRenderedSurfaceFacts.TableSurface());
    }
}

internal sealed record TurnInlayExternalTargetSpec(string DisplayName, string Target, TurnInlayExternalOpenKind Kind)
{
    public TurnInlayExternalTargetViewItem Bind(string messageId)
    {
        return new TurnInlayExternalTargetViewItem(messageId, Target, DisplayName, Kind, "MarkdownLink", Target);
    }
}

internal sealed record InlineRenderResult(
    string Text,
    IReadOnlyList<TurnInlayExternalTargetSpec> Links,
    IReadOnlyList<TurnInlayRichTextSpanSpec> Spans,
    IReadOnlyList<TurnInlayRichTextLinkSpec> LinkSpans,
    TurnInlayRenderedSurfaceFacts SurfaceFacts);

internal static class TurnInlayMarkdownRenderer
{
    private const int MaxMarkdownCharacters = 200_000;
    private const int MaxRenderedBlocks = 800;
    private const int MaxInlineNodes = 4_000;
    private const int MaxLinksPerBlock = 64;
    private const int MaxTableRows = 128;
    private const int MaxTableColumns = 16;
    private const int MaxTableCells = 1_024;

    internal static TurnInlayMarkdownParseResult EmptyResult { get; } = new(Array.Empty<TurnInlayMarkdownBlockSpec>());

    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .DisableHtml()
        .UsePipeTables()
        .UseTaskLists()
        .UseEmphasisExtras(EmphasisExtraOptions.Strikethrough)
        .UseAutoLinks()
        .Build();

    public static TurnInlayMarkdownParseResult Render(string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return EmptyResult;
        }

        var normalized = NormalizeNewlines(markdown);
        if (normalized.Length > MaxMarkdownCharacters)
        {
            return CreatePlainFallback(normalized, TurnInlayRenderedSurfaceFlags.IsOverBudgetFallback);
        }

        MarkdownDocument document;
        try
        {
            document = Markdown.Parse(normalized, Pipeline);
        }
        catch (Exception)
        {
            return CreatePlainFallback(normalized, TurnInlayRenderedSurfaceFlags.IsParserFallback);
        }

        var blocks = new List<TurnInlayMarkdownBlockSpec>();
        Block? previousSourceBlock = null;
        foreach (var block in document)
        {
            var converted = ConvertBlock(block, nesting: 0, normalized);
            if (previousSourceBlock is not null && HasExplicitBlankSourceLineBetween(normalized, previousSourceBlock, block))
            {
                converted = MarkFirstRenderableBlockWithSourceBlankLine(converted);
            }

            AppendBlocks(blocks, converted);
            previousSourceBlock = block;
            if (blocks.Count > MaxRenderedBlocks)
            {
                return CreatePlainFallback(normalized, TurnInlayRenderedSurfaceFlags.IsRenderedBlockBudgetFallback);
            }
        }

        return new TurnInlayMarkdownParseResult(blocks);
    }

    public static TurnInlayMarkdownParseResult CreatePlainStreamingFallback(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return EmptyResult;
        }

        return new TurnInlayMarkdownParseResult([
            TurnInlayMarkdownBlockSpec.CreateParagraph(
                NormalizeNewlines(text).Trim(),
                Array.Empty<TurnInlayExternalTargetSpec>(),
                TurnInlayRenderedSurfaceFacts.OrdinaryText()),
        ]);
    }

    private static void AppendBlocks(List<TurnInlayMarkdownBlockSpec> destination, IEnumerable<TurnInlayMarkdownBlockSpec> blocks)
    {
        foreach (var block in blocks)
        {
            if (IsDiscardableEmptyParagraph(block))
            {
                continue;
            }

            destination.Add(block);
        }
    }

    private static bool IsDiscardableEmptyParagraph(TurnInlayMarkdownBlockSpec block)
    {
        return block.Kind == TurnInlayTextBlockKind.Paragraph && string.IsNullOrWhiteSpace(block.Text) && block.Links.Count == 0;
    }

    private static IReadOnlyList<TurnInlayMarkdownBlockSpec> MarkFirstRenderableBlockWithSourceBlankLine(
        IEnumerable<TurnInlayMarkdownBlockSpec> blocks,
        bool sourceBlankLineBefore = true)
    {
        var result = blocks.ToArray();
        if (!sourceBlankLineBefore)
        {
            return result;
        }

        for (var index = 0; index < result.Length; index++)
        {
            if (IsDiscardableEmptyParagraph(result[index]))
            {
                continue;
            }

            result[index] = result[index] with { SourceBlankLineBefore = true };
            break;
        }

        return result;
    }

    private static bool HasExplicitBlankSourceLineBetween(string source, Block previous, Block current)
    {
        var currentStart = current.Span.Start;
        var previousStart = previous.Span.Start;
        if (previousStart < 0 || currentStart < 0 || currentStart > source.Length)
        {
            return false;
        }

        var lowerBound = Math.Clamp(previousStart, 0, source.Length);
        var newlineCount = 0;
        for (var index = Math.Clamp(currentStart, 0, source.Length) - 1; index >= lowerBound; index--)
        {
            var character = source[index];
            if (character == '\n')
            {
                newlineCount++;
                if (newlineCount >= 2)
                {
                    return true;
                }

                continue;
            }

            if (character is ' ' or '\t')
            {
                continue;
            }

            break;
        }

        return false;
    }

    private static IReadOnlyList<TurnInlayMarkdownBlockSpec> ConvertBlock(Block block, int nesting, string source)
    {
        switch (block)
        {
            case HeadingBlock heading:
            {
                var inline = RenderInlines(heading.Inline);
                var level = Math.Clamp(heading.Level, 1, 6);
                return [TurnInlayMarkdownBlockSpec.CreateHeading(
                    inline.Text,
                    level,
                    inline.Links,
                    inline.SurfaceFacts,
                    CreateRichLine(inline, TurnInlayRichTextLineRole.Heading, level, 0, TurnInlayRichTextListContinuationKind.None))];
            }

            case ParagraphBlock paragraph:
            {
                var inline = RenderInlines(paragraph.Inline);
                return [TurnInlayMarkdownBlockSpec.CreateParagraph(
                    inline.Text,
                    inline.Links,
                    inline.SurfaceFacts,
                    CreateRichLine(inline, TurnInlayRichTextLineRole.Paragraph, 0, 0, TurnInlayRichTextListContinuationKind.None))];
            }

            case FencedCodeBlock fenced:
            {
                var code = NormalizeNewlines(fenced.Lines.ToString());
                var language = ParseCodeLanguage(fenced.Info);
                return [TurnInlayMarkdownBlockSpec.CreateCodeBlock(code, language, TurnInlaySyntaxHighlighter.Highlight(code, language))];
            }

            case CodeBlock codeBlock:
            {
                var code = NormalizeNewlines(codeBlock.Lines.ToString());
                return [TurnInlayMarkdownBlockSpec.CreateCodeBlock(code, null, TurnInlaySyntaxHighlighter.Highlight(code, null))];
            }

            case ThematicBreakBlock:
                return [TurnInlayMarkdownBlockSpec.CreateHorizontalRule()];

            case QuoteBlock quote:
                return [RenderQuote(quote, source)];

            case ListBlock list:
                return RenderList(list, nesting, source);

            case Table table:
                return [RenderTable(table)];

            case HtmlBlock html:
            {
                var text = NormalizeNewlines(html.Lines.ToString()).Trim();
                return [TurnInlayMarkdownBlockSpec.CreateParagraph(text, Array.Empty<TurnInlayExternalTargetSpec>())];
            }

            default:
            {
                var text = RenderBlockText(block).Trim();
                return string.IsNullOrWhiteSpace(text)
                    ? Array.Empty<TurnInlayMarkdownBlockSpec>()
                    : [TurnInlayMarkdownBlockSpec.CreateParagraph(
                        text,
                        Array.Empty<TurnInlayExternalTargetSpec>(),
                        TurnInlayRenderedSurfaceFacts.UnsupportedBoundary(TurnInlayRenderedSurfaceFlags.IsUnknownBlockFallback))];
            }
        }
    }

    private static TurnInlayMarkdownBlockSpec RenderQuote(QuoteBlock quote, string source)
    {
        var lines = new List<string>();
        var links = new List<TurnInlayExternalTargetSpec>();
        var seenTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Block? previousChild = null;

        foreach (var child in quote)
        {
            if (previousChild is not null && HasExplicitBlankSourceLineBetween(source, previousChild, child))
            {
                lines.Add(string.Empty);
            }

            foreach (var block in ConvertBlock(child, nesting: 0, source))
            {
                var text = block.DetailTextForQuote();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    lines.Add(text);
                }

                foreach (var link in block.Links)
                {
                    if (seenTargets.Add(link.Target))
                    {
                        links.Add(link);
                    }
                }
            }

            previousChild = child;
        }

        var quoteText = string.Join(Environment.NewLine, lines).Trim();
        quoteText = NormalizeCalloutText(quoteText);
        return TurnInlayMarkdownBlockSpec.CreateQuote(quoteText, links);
    }

    private static IReadOnlyList<TurnInlayMarkdownBlockSpec> RenderList(ListBlock list, int nesting, string source)
    {
        var blocks = new List<TurnInlayMarkdownBlockSpec>();
        var orderedStart = 1;
        if (list.IsOrdered && int.TryParse(list.OrderedStart, out var parsedStart))
        {
            orderedStart = parsedStart;
        }

        var index = 0;
        ListItemBlock? previousItem = null;
        foreach (var item in list.OfType<ListItemBlock>())
        {
            var itemBlocks = new List<TurnInlayMarkdownBlockSpec>();
            var marker = list.IsOrdered ? $"{orderedStart + index}." : "•";
            var children = item.ToArray();
            var paragraph = children.OfType<ParagraphBlock>().FirstOrDefault();
            var primaryBlock = paragraph ?? children.FirstOrDefault(child => child is not ListBlock);
            var inline = paragraph is null
                ? new InlineRenderResult(
                    primaryBlock is null ? string.Empty : RenderBlockText(primaryBlock).Trim(),
                    Array.Empty<TurnInlayExternalTargetSpec>(),
                    Array.Empty<TurnInlayRichTextSpanSpec>(),
                    Array.Empty<TurnInlayRichTextLinkSpec>(),
                    TurnInlayRenderedSurfaceFacts.UnsupportedBoundary(TurnInlayRenderedSurfaceFlags.IsUnknownBlockFallback))
                : RenderInlines(paragraph.Inline);
            var hasAdditionalNonListBlocks = children.Any(child => !ReferenceEquals(child, primaryBlock) && child is not ListBlock);
            var isSimpleFlatListItem = nesting == 0 && paragraph is not null && !hasAdditionalNonListBlocks;
            var markerPrefix = CreateListMarkerPrefix(marker, nesting);

            itemBlocks.Add(TurnInlayMarkdownBlockSpec.CreateListItem(
                markerPrefix,
                inline.Text,
                inline.Links,
                isSimpleFlatListItem,
                inline.SurfaceFacts,
                CreateRichLine(
                    inline,
                    TurnInlayRichTextLineRole.ListItem,
                    0,
                    nesting,
                    TurnInlayRichTextListContinuationKind.Marker,
                    markerPrefix)));

            Block? previousChild = primaryBlock;
            foreach (var child in children)
            {
                if (ReferenceEquals(child, primaryBlock))
                {
                    continue;
                }

                var hasSourceBlankLineBefore = previousChild is not null && HasExplicitBlankSourceLineBetween(source, previousChild, child);
                if (child is ListBlock childList)
                {
                    itemBlocks.AddRange(MarkFirstRenderableBlockWithSourceBlankLine(RenderList(childList, nesting + 1, source), hasSourceBlankLineBefore));
                    previousChild = child;
                    continue;
                }

                AppendBlocks(
                    itemBlocks,
                    MarkFirstRenderableBlockWithSourceBlankLine(
                        ConvertBlock(child, nesting, source).Select(block => CreateListContinuationBlock(block, nesting, marker.Length)).ToArray(),
                        hasSourceBlankLineBefore));
                previousChild = child;
            }

            if (previousItem is not null && HasExplicitBlankSourceLineBetween(source, previousItem, item))
            {
                itemBlocks = MarkFirstRenderableBlockWithSourceBlankLine(itemBlocks).ToList();
            }

            blocks.AddRange(itemBlocks);

            index++;
            previousItem = item;
        }

        return blocks;
    }

    private static TurnInlayMarkdownBlockSpec CreateListContinuationBlock(TurnInlayMarkdownBlockSpec block, int nesting, int markerLength)
    {
        if (block.Kind is not (TurnInlayTextBlockKind.Paragraph or TurnInlayTextBlockKind.Heading or TurnInlayTextBlockKind.ListItem)
            || !CanJoinListContinuationSelectionIsland(block))
        {
            return block;
        }

        var prefix = new string(' ', (nesting * 2) + markerLength + 1);
        return block with
        {
            Prefix = prefix,
            RichLine = AddRichLinePrefix(block.RichLine, block.Text, prefix, TurnInlayRichTextListContinuationKind.Continuation, nesting),
        };
    }

    private static bool CanJoinListContinuationSelectionIsland(TurnInlayMarkdownBlockSpec block)
    {
        return block.SurfaceFacts.CanJoinSelectionIsland || CanJoinInlineLinkBlock(block);
    }

    private static bool CanJoinInlineLinkBlock(TurnInlayMarkdownBlockSpec block)
    {
        return block.SurfaceFacts.RendersAsOrdinaryTextLine
            && block.Links.Count > 0
            && block.RichLine?.LinkSpans.Count > 0
            && !block.SurfaceFacts.IsUnsupportedBoundary
            && !block.SurfaceFacts.HasInlineContentTruncation
            && !block.SurfaceFacts.HasLinkBudgetOverflow;
    }

    private static string CreateListMarkerPrefix(string marker, int nesting)
    {
        return new string(' ', nesting * 2) + marker;
    }

    private static TurnInlayRichTextLineSpec CreateRichLine(
        InlineRenderResult inline,
        TurnInlayRichTextLineRole role,
        int headingLevel,
        int listDepth,
        TurnInlayRichTextListContinuationKind continuationKind,
        string? prefix = null)
    {
        var text = string.IsNullOrEmpty(prefix)
            ? inline.Text
            : $"{prefix}{(prefix.EndsWith(' ') ? string.Empty : " ")}{inline.Text}";
        var prefixLength = text.Length - inline.Text.Length;
        var spans = new List<TurnInlayRichTextSpanSpec>();
        if (prefixLength > 0)
        {
            spans.Add(new TurnInlayRichTextSpanSpec(text[..prefixLength], TurnInlayRichTextSpanStyle.ListMarker));
        }

        spans.AddRange(inline.Spans);
        return new TurnInlayRichTextLineSpec(
            text,
            role,
            headingLevel,
            listDepth,
            continuationKind,
            spans,
            inline.LinkSpans.Select(link => link with { TextStart = link.TextStart + prefixLength }).ToArray());
    }

    private static TurnInlayRichTextLineSpec AddRichLinePrefix(
        TurnInlayRichTextLineSpec? line,
        string text,
        string prefix,
        TurnInlayRichTextListContinuationKind continuationKind,
        int listDepth)
    {
        var prefixText = prefix.EndsWith(' ') ? prefix : $"{prefix} ";
        if (line is null)
        {
            return new TurnInlayRichTextLineSpec(
                prefixText + text,
                TurnInlayRichTextLineRole.Paragraph,
                0,
                listDepth,
                continuationKind,
                [
                    new TurnInlayRichTextSpanSpec(prefixText, TurnInlayRichTextSpanStyle.ListMarker),
                    new TurnInlayRichTextSpanSpec(text, TurnInlayRichTextSpanStyle.None),
                ],
                Array.Empty<TurnInlayRichTextLinkSpec>());
        }

        return line with
        {
            Text = prefixText + line.Text,
            ListDepth = listDepth,
            ContinuationKind = continuationKind,
            Spans = new[] { new TurnInlayRichTextSpanSpec(prefixText, TurnInlayRichTextSpanStyle.ListMarker) }
                .Concat(line.Spans)
                .ToArray(),
            LinkSpans = line.LinkSpans.Select(link => link with { TextStart = link.TextStart + prefixText.Length }).ToArray(),
        };
    }

    private static TurnInlayMarkdownBlockSpec RenderTable(Table table)
    {
        var rows = new List<IReadOnlyList<string>>();
        var rowCount = 0;
        var cellCount = 0;

        foreach (var row in table.OfType<TableRow>())
        {
            if (rowCount >= MaxTableRows)
            {
                rows.Add(["[table truncated: too many rows]"]);
                break;
            }

            var cells = new List<string>();
            foreach (var cell in row.OfType<TableCell>())
            {
                if (cells.Count >= MaxTableColumns || cellCount >= MaxTableCells)
                {
                    cells.Add("[truncated]");
                    break;
                }

                cells.Add(RenderBlockText(cell).Replace("|", "\\|", StringComparison.Ordinal).Trim());
                cellCount++;
            }

            rows.Add(cells);
            rowCount++;
        }

        if (rows.Count == 0)
        {
            return TurnInlayMarkdownBlockSpec.CreateTable("[empty table]");
        }

        var columnCount = rows.Max(row => row.Count);
        var widths = new int[columnCount];
        foreach (var row in rows)
        {
            for (var column = 0; column < row.Count; column++)
            {
                widths[column] = Math.Max(widths[column], row[column].Length);
            }
        }

        var builder = new StringBuilder();
        for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            var row = rows[rowIndex];
            builder.Append("| ");
            for (var column = 0; column < columnCount; column++)
            {
                var cell = column < row.Count ? row[column] : string.Empty;
                builder.Append(cell.PadRight(widths[column]));
                builder.Append(" | ");
            }

            TrimTrailingSpace(builder);
            builder.AppendLine();

            if (rowIndex == 0)
            {
                builder.Append("| ");
                for (var column = 0; column < columnCount; column++)
                {
                    builder.Append(new string('-', Math.Max(3, widths[column])));
                    builder.Append(" | ");
                }

                TrimTrailingSpace(builder);
                builder.AppendLine();
            }
        }

        return TurnInlayMarkdownBlockSpec.CreateTable(RemoveSingleTrailingNewline(builder.ToString()));
    }

    private static InlineRenderResult RenderInlines(ContainerInline? inline)
    {
        if (inline is null)
        {
            return new InlineRenderResult(
                string.Empty,
                Array.Empty<TurnInlayExternalTargetSpec>(),
                Array.Empty<TurnInlayRichTextSpanSpec>(),
                Array.Empty<TurnInlayRichTextLinkSpec>(),
                TurnInlayRenderedSurfaceFacts.OrdinaryText());
        }

        var state = new InlineRenderState(collectLinks: true);
        RenderInlineChildren(inline, state);
        state.TrimAndNormalize();
        return new InlineRenderResult(
            state.Text.ToString(),
            state.Links.ToArray(),
            state.Spans.ToArray(),
            state.LinkSpans.ToArray(),
            CreateInlineTextSurfaceFacts(state));
    }

    private static string RenderInlineTextOnly(ContainerInline? inline)
    {
        if (inline is null)
        {
            return string.Empty;
        }

        var state = new InlineRenderState(collectLinks: false);
        RenderInlineChildren(inline, state);
        state.TrimAndNormalize();
        return state.Text.ToString();
    }

    private static void RenderInlineChildren(ContainerInline inline, InlineRenderState state)
    {
        var child = inline.FirstChild;
        while (child is not null && !state.HasTruncatedInlineContent)
        {
            RenderInline(child, state);
            child = child.NextSibling;
        }
    }

    private static void RenderInline(Inline inline, InlineRenderState state)
    {
        state.NodeCount++;
        if (state.NodeCount > MaxInlineNodes)
        {
            state.AppendInlineTruncation();
            return;
        }

        switch (inline)
        {
            case LiteralInline literal:
                state.Append(literal.Content.ToString());
                break;
            case CodeInline code:
                using (state.PushStyle(TurnInlayRichTextSpanStyle.InlineCode))
                {
                    state.Append(code.Content);
                }
                break;
            case LineBreakInline:
                state.Append(Environment.NewLine);
                break;
            case EmphasisInline emphasis:
                RenderEmphasis(emphasis, state);
                break;
            case LinkInline link:
                RenderLink(link, state);
                break;
            case HtmlInline html:
                state.Append(html.Tag);
                break;
            case ContainerInline container:
                RenderInlineChildren(container, state);
                break;
            default:
                RenderKnownExtensionInline(inline, state);
                break;
        }
    }

    private static void RenderEmphasis(EmphasisInline emphasis, InlineRenderState state)
    {
        var style = emphasis.DelimiterChar == '~'
            ? TurnInlayRichTextSpanStyle.Strikethrough
            : emphasis.DelimiterCount >= 3
                ? TurnInlayRichTextSpanStyle.Strong | TurnInlayRichTextSpanStyle.Emphasis
                : emphasis.DelimiterCount >= 2
                    ? TurnInlayRichTextSpanStyle.Strong
                    : TurnInlayRichTextSpanStyle.Emphasis;

        using (state.PushStyle(style))
        {
            RenderInlineChildren(emphasis, state);
        }
    }

    private static TurnInlayRenderedSurfaceFacts CreateInlineTextSurfaceFacts(InlineRenderState state)
    {
        var flags = TurnInlayRenderedSurfaceFlags.RendersAsOrdinaryTextLine;
        if (state.Links.Count > 0)
        {
            flags |= TurnInlayRenderedSurfaceFlags.HasInteractiveSurface;
        }

        if (state.HasTruncatedInlineContent)
        {
            flags |= TurnInlayRenderedSurfaceFlags.IsUnsupportedBoundary | TurnInlayRenderedSurfaceFlags.HasInlineContentTruncation;
        }

        if (state.HasLinkBudgetOverflow)
        {
            flags |= TurnInlayRenderedSurfaceFlags.IsUnsupportedBoundary | TurnInlayRenderedSurfaceFlags.HasLinkBudgetOverflow;
        }

        if (state.HasUnknownInlineFallback)
        {
            flags |= TurnInlayRenderedSurfaceFlags.IsUnsupportedBoundary | TurnInlayRenderedSurfaceFlags.IsUnknownInlineFallback;
        }

        return new TurnInlayRenderedSurfaceFacts(flags);
    }

    private static void RenderLink(LinkInline link, InlineRenderState state)
    {
        var label = RenderInlineTextOnly(link);
        var target = link.Url?.Trim() ?? string.Empty;

        if (link.IsImage)
        {
            state.Append(string.IsNullOrWhiteSpace(label) ? "Image" : $"Image: {label}");
            if (!string.IsNullOrWhiteSpace(target))
            {
                state.Append($" ({target})");
            }

            return;
        }

        var displayName = string.IsNullOrWhiteSpace(label) ? target : label;
        if (string.IsNullOrWhiteSpace(target))
        {
            state.Append(displayName);
            return;
        }

        if (IsAllowedExternalTarget(target))
        {
            if (state.TryBeginLink(displayName, target, InferOpenKind(target), out var linkScope))
            {
                using (linkScope)
                using (state.PushStyle(TurnInlayRichTextSpanStyle.Link))
                {
                    if (string.IsNullOrWhiteSpace(label))
                    {
                        state.Append(target);
                    }
                    else
                    {
                        RenderInlineChildren(link, state);
                    }
                }
            }
            else
            {
                state.Append(displayName);
            }

            return;
        }

        state.Append(displayName);
        state.Append($" ({target})");
    }

    private static void RenderKnownExtensionInline(Inline inline, InlineRenderState state)
    {
        if (string.Equals(inline.GetType().Name, "HtmlEntityInline", StringComparison.Ordinal))
        {
            var transcoded = inline.GetType().GetProperty("Transcoded")?.GetValue(inline)?.ToString();
            if (!string.IsNullOrEmpty(transcoded))
            {
                state.Append(transcoded);
                return;
            }
        }

        if (string.Equals(inline.GetType().Name, "TaskList", StringComparison.Ordinal))
        {
            var checkedValue = inline.GetType().GetProperty("Checked")?.GetValue(inline) as bool?;
            using (state.PushStyle(TurnInlayRichTextSpanStyle.ListMarker))
            {
                state.Append(checkedValue == true ? "[x]" : "[ ]");
            }
            return;
        }

        var text = inline.ToString();
        if (!string.IsNullOrWhiteSpace(text) && !string.Equals(text, inline.GetType().FullName, StringComparison.Ordinal))
        {
            state.Append(text);
        }

        state.MarkUnknownInlineFallback();
    }

    private static string RenderBlockText(Block block)
    {
        switch (block)
        {
            case ParagraphBlock paragraph:
                return RenderInlineTextOnly(paragraph.Inline);
            case HeadingBlock heading:
                return RenderInlineTextOnly(heading.Inline);
            case LeafBlock leaf:
                return RemoveSingleTrailingNewline(NormalizeNewlines(leaf.Lines.ToString()));
            case ContainerBlock container:
            {
                var parts = new List<string>();
                foreach (var child in container)
                {
                    var text = RenderBlockText(child).Trim();
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        parts.Add(text);
                    }
                }

                return string.Join(Environment.NewLine, parts);
            }
            default:
                return block.ToString() ?? string.Empty;
        }
    }

    private static string NormalizeCalloutText(string text)
    {
        foreach (var marker in new[] { "NOTE", "TIP", "IMPORTANT", "WARNING", "CAUTION" })
        {
            var source = $"[!{marker}]";
            if (text.StartsWith(source, StringComparison.OrdinalIgnoreCase))
            {
                var rest = text[source.Length..].TrimStart();
                return string.IsNullOrWhiteSpace(rest) ? marker : $"{marker}{Environment.NewLine}{rest}";
            }
        }

        return text;
    }

    private static string NormalizeTaskMarkerSpacing(string text)
    {
        return text
            .Replace("[ ]  ", "[ ] ", StringComparison.Ordinal)
            .Replace("[x]  ", "[x] ", StringComparison.Ordinal)
            .Replace("[X]  ", "[X] ", StringComparison.Ordinal);
    }

    private static string? ParseCodeLanguage(string? info)
    {
        if (string.IsNullOrWhiteSpace(info))
        {
            return null;
        }

        return info.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
    }

    private static bool IsAllowedExternalTarget(string target)
    {
        if (target.IndexOfAny(['\r', '\n', '\0']) >= 0)
        {
            return false;
        }

        if (IsWindowsDrivePath(target))
        {
            return true;
        }

        if (!Uri.TryCreate(target, UriKind.Absolute, out var uri))
        {
            return !target.StartsWith('<') && !target.StartsWith('>');
        }

        return string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            || string.Equals(uri.Scheme, Uri.UriSchemeFile, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsWindowsDrivePath(string target)
    {
        return target.Length >= 3
            && char.IsAsciiLetter(target[0])
            && target[1] == ':'
            && (target[2] == '\\' || target[2] == '/');
    }

    private static TurnInlayExternalOpenKind InferOpenKind(string target)
    {
        return Uri.TryCreate(target, UriKind.Absolute, out var uri)
               && (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            ? TurnInlayExternalOpenKind.Url
            : TurnInlayExternalOpenKind.File;
    }

    private static TurnInlayMarkdownParseResult CreatePlainFallback(string text, TurnInlayRenderedSurfaceFlags provenance)
    {
        return new TurnInlayMarkdownParseResult([
            TurnInlayMarkdownBlockSpec.CreateParagraph(
                text.Trim(),
                Array.Empty<TurnInlayExternalTargetSpec>(),
                TurnInlayRenderedSurfaceFacts.UnsupportedBoundary(provenance)),
        ]);
    }

    private static string NormalizeNewlines(string text)
    {
        return text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
    }

    private static string RemoveSingleTrailingNewline(string text)
    {
        if (text.EndsWith("\r\n", StringComparison.Ordinal))
        {
            return text[..^2];
        }

        return text.EndsWith('\n') || text.EndsWith('\r') ? text[..^1] : text;
    }

    private static void TrimTrailingSpace(StringBuilder builder)
    {
        while (builder.Length > 0 && builder[^1] == ' ')
        {
            builder.Length--;
        }
    }

    private sealed class InlineRenderState
    {
        private readonly bool _collectLinks;
        private readonly HashSet<string> _seenTargets = new(StringComparer.OrdinalIgnoreCase);
        private readonly Stack<TurnInlayRichTextSpanStyle> _styleStack = new();
        private TurnInlayRichTextSpanStyle _currentStyle;

        public InlineRenderState(bool collectLinks)
        {
            _collectLinks = collectLinks;
        }

        public StringBuilder Text { get; } = new();

        public List<TurnInlayExternalTargetSpec> Links { get; } = [];

        public List<TurnInlayRichTextSpanSpec> Spans { get; } = [];

        public List<TurnInlayRichTextLinkSpec> LinkSpans { get; } = [];

        public int NodeCount { get; set; }

        public bool HasTruncatedInlineContent { get; private set; }

        public bool HasLinkBudgetOverflow { get; private set; }

        public bool HasUnknownInlineFallback { get; private set; }

        public void Append(string? text)
        {
            if (!string.IsNullOrEmpty(text))
            {
                AppendNormalized(NormalizeNewlines(text), _currentStyle, null);
            }
        }

        public IDisposable PushStyle(TurnInlayRichTextSpanStyle style)
        {
            _styleStack.Push(_currentStyle);
            _currentStyle |= style;
            return new PopStyleScope(this);
        }

        public bool TryBeginLink(string displayName, string target, TurnInlayExternalOpenKind kind, out IDisposable linkScope)
        {
            linkScope = NullScope.Instance;
            if (!_collectLinks)
            {
                return false;
            }

            if (LinkSpans.Count >= MaxLinksPerBlock)
            {
                HasLinkBudgetOverflow = true;
                return false;
            }

            var linkId = $"link-{LinkSpans.Count}";
            var start = Text.Length;
            linkScope = new LinkScope(this, linkId, start, displayName, target, kind);
            return true;
        }

        public void AppendInlineTruncation()
        {
            if (HasTruncatedInlineContent)
            {
                return;
            }

            Append(" [inline content truncated]");
            HasTruncatedInlineContent = true;
        }

        public void MarkUnknownInlineFallback()
        {
            HasUnknownInlineFallback = true;
        }

        public void TrimAndNormalize()
        {
            var originalText = Text.ToString();
            var text = originalText.Trim();
            if (text.Length == Text.Length && string.Equals(text, originalText, StringComparison.Ordinal))
            {
                return;
            }

            var leadingTrim = CountLeadingTrim(originalText);
            var trailingTrimStart = Text.Length - CountTrailingTrim(originalText);
            Text.Clear();
            Text.Append(text);

            var spans = Spans.ToArray();
            Spans.Clear();
            var originalStart = 0;
            foreach (var span in spans)
            {
                var originalEnd = originalStart + span.Text.Length;
                if (originalEnd <= leadingTrim || originalStart >= trailingTrimStart)
                {
                    originalStart = originalEnd;
                    continue;
                }

                var clippedStart = Math.Max(originalStart, leadingTrim);
                var clippedEnd = Math.Min(originalEnd, trailingTrimStart);
                var clippedText = span.Text.Substring(clippedStart - originalStart, clippedEnd - clippedStart);
                AddSpan(clippedText, span.Style, span.LinkId);
                originalStart = originalEnd;
            }

            RecalculateLinkSpansFromText();
        }

        private static int CountLeadingTrim(string value)
        {
            var count = 0;
            while (count < value.Length && char.IsWhiteSpace(value[count]))
            {
                count++;
            }

            return count;
        }

        private static int CountTrailingTrim(string value)
        {
            var count = 0;
            while (count < value.Length && char.IsWhiteSpace(value[^(count + 1)]))
            {
                count++;
            }

            return count;
        }

        private void RecalculateLinkSpansFromText()
        {
            if (LinkSpans.Count == 0)
            {
                return;
            }

            var existing = LinkSpans.ToArray();
            LinkSpans.Clear();
            var offset = 0;
            foreach (var span in Spans)
            {
                if (!string.IsNullOrWhiteSpace(span.LinkId))
                {
                    var link = existing.FirstOrDefault(item => string.Equals(item.LinkId, span.LinkId, StringComparison.Ordinal));
                    if (link is not null)
                    {
                        LinkSpans.Add(link with { TextStart = offset, TextLength = span.Text.Length, LabelText = span.Text });
                    }
                }

                offset += span.Text.Length;
            }
        }

        private void AppendNormalized(string text, TurnInlayRichTextSpanStyle style, string? linkId)
        {
            Text.Append(text);
            AddSpan(text, style, linkId);
        }

        private void AddSpan(string text, TurnInlayRichTextSpanStyle style, string? linkId)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            if (Spans.Count > 0)
            {
                var previous = Spans[^1];
                if (previous.Style == style && string.Equals(previous.LinkId, linkId, StringComparison.Ordinal))
                {
                    Spans[^1] = previous with { Text = previous.Text + text };
                    return;
                }
            }

            Spans.Add(new TurnInlayRichTextSpanSpec(text, style, linkId));
        }

        private sealed class LinkScope : IDisposable
        {
            private readonly InlineRenderState _state;
            private readonly string _linkId;
            private readonly int _start;
            private readonly string _displayName;
            private readonly string _target;
            private readonly TurnInlayExternalOpenKind _kind;
            private bool _disposed;

            public LinkScope(InlineRenderState state, string linkId, int start, string displayName, string target, TurnInlayExternalOpenKind kind)
            {
                _state = state;
                _linkId = linkId;
                _start = start;
                _displayName = displayName;
                _target = target;
                _kind = kind;
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                var length = _state.Text.Length - _start;
                if (length <= 0)
                {
                    return;
                }

                _state.ApplyLinkId(_start, length, _linkId);
                var label = _state.Text.ToString(_start, length);
                _state.LinkSpans.Add(new TurnInlayRichTextLinkSpec(_linkId, _start, length, label, _target, _kind));
                if (_state._seenTargets.Add(_target))
                {
                    _state.Links.Add(new TurnInlayExternalTargetSpec(_displayName, _target, _kind));
                }
            }
        }

        private void ApplyLinkId(int start, int length, string linkId)
        {
            var existing = Spans.ToArray();
            Spans.Clear();
            var offset = 0;
            foreach (var span in existing)
            {
                var spanStart = offset;
                var spanEnd = offset + span.Text.Length;
                var linkStart = start;
                var linkEnd = start + length;
                if (spanEnd <= linkStart || spanStart >= linkEnd)
                {
                    AddSpan(span.Text, span.Style, span.LinkId);
                    offset = spanEnd;
                    continue;
                }

                if (spanStart < linkStart)
                {
                    AddSpan(span.Text[..(linkStart - spanStart)], span.Style, span.LinkId);
                }

                var innerStart = Math.Max(spanStart, linkStart);
                var innerEnd = Math.Min(spanEnd, linkEnd);
                AddSpan(span.Text[(innerStart - spanStart)..(innerEnd - spanStart)], span.Style, linkId);

                if (spanEnd > linkEnd)
                {
                    AddSpan(span.Text[(linkEnd - spanStart)..], span.Style, span.LinkId);
                }

                offset = spanEnd;
            }
        }

        private sealed class PopStyleScope : IDisposable
        {
            private readonly InlineRenderState _state;
            private bool _disposed;

            public PopStyleScope(InlineRenderState state)
            {
                _state = state;
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _state._currentStyle = _state._styleStack.Pop();
            }
        }

        private sealed class NullScope : IDisposable
        {
            public static readonly NullScope Instance = new();

            public void Dispose()
            {
            }
        }
    }

    private static string DetailTextForQuote(this TurnInlayMarkdownBlockSpec block)
    {
        return block.Kind == TurnInlayTextBlockKind.CodeBlock
            ? block.Code
            : string.IsNullOrWhiteSpace(block.Prefix) ? block.Text : $"{block.Prefix} {block.Text}";
    }
}
