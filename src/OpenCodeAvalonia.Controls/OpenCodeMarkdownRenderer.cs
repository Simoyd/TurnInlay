using System.Text;
using Markdig;
using Markdig.Extensions.EmphasisExtras;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal sealed class OpenCodeMarkdownParseResult
{
    public OpenCodeMarkdownParseResult(IReadOnlyList<OpenCodeMarkdownBlockSpec> blocks)
    {
        Blocks = blocks;
    }

    public IReadOnlyList<OpenCodeMarkdownBlockSpec> Blocks { get; }

    public IReadOnlyList<OpenCodeTextBlockViewItem> Bind(string messageId)
    {
        return Blocks.Select(block => block.Bind(messageId)).ToArray();
    }
}

internal sealed record OpenCodeMarkdownBlockSpec(
    OpenCodeTextBlockKind Kind,
    string Text,
    int HeadingLevel,
    string? Prefix,
    string Code,
    string? Language,
    IReadOnlyList<OpenCodeCodeLineSpec> CodeLines,
    IReadOnlyList<OpenCodeExternalTargetSpec> Links,
    OpenCodeRenderedSurfaceFacts SurfaceFacts,
    OpenCodeRichTextLineSpec? RichLine = null,
    bool IsSimpleFlatListItem = false,
    bool SourceBlankLineBefore = false)
{
    public OpenCodeTextBlockViewItem Bind(string messageId)
    {
        return new OpenCodeTextBlockViewItem(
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

    public static OpenCodeMarkdownBlockSpec CreateParagraph(
        string text,
        IReadOnlyList<OpenCodeExternalTargetSpec> links,
        OpenCodeRenderedSurfaceFacts? surfaceFacts = null,
        OpenCodeRichTextLineSpec? richLine = null,
        string? prefix = null)
    {
        return new OpenCodeMarkdownBlockSpec(
            OpenCodeTextBlockKind.Paragraph,
            text,
            0,
            prefix,
            string.Empty,
            null,
            Array.Empty<OpenCodeCodeLineSpec>(),
            links,
            surfaceFacts ?? OpenCodeRenderedSurfaceFacts.OrdinaryText(),
            richLine);
    }

    public static OpenCodeMarkdownBlockSpec CreateHeading(
        string text,
        int headingLevel,
        IReadOnlyList<OpenCodeExternalTargetSpec> links,
        OpenCodeRenderedSurfaceFacts? surfaceFacts = null,
        OpenCodeRichTextLineSpec? richLine = null)
    {
        return new OpenCodeMarkdownBlockSpec(
            OpenCodeTextBlockKind.Heading,
            text,
            headingLevel,
            null,
            string.Empty,
            null,
            Array.Empty<OpenCodeCodeLineSpec>(),
            links,
            surfaceFacts ?? OpenCodeRenderedSurfaceFacts.OrdinaryText(),
            richLine);
    }

    public static OpenCodeMarkdownBlockSpec CreateQuote(string text, IReadOnlyList<OpenCodeExternalTargetSpec> links)
    {
        return new OpenCodeMarkdownBlockSpec(
            OpenCodeTextBlockKind.Quote,
            text,
            0,
            null,
            string.Empty,
            null,
            Array.Empty<OpenCodeCodeLineSpec>(),
            links,
            OpenCodeRenderedSurfaceFacts.QuoteSurface(links.Count > 0));
    }

    public static OpenCodeMarkdownBlockSpec CreateListItem(
        string prefix,
        string text,
        IReadOnlyList<OpenCodeExternalTargetSpec> links,
        bool isSimpleFlatListItem,
        OpenCodeRenderedSurfaceFacts? surfaceFacts = null,
        OpenCodeRichTextLineSpec? richLine = null)
    {
        return new OpenCodeMarkdownBlockSpec(
            OpenCodeTextBlockKind.ListItem,
            text,
            0,
            prefix,
            string.Empty,
            null,
            Array.Empty<OpenCodeCodeLineSpec>(),
            links,
            surfaceFacts ?? OpenCodeRenderedSurfaceFacts.OrdinaryText(),
            richLine,
            isSimpleFlatListItem);
    }

    public static OpenCodeMarkdownBlockSpec CreateCodeBlock(string code, string? language, IReadOnlyList<OpenCodeCodeLineSpec> codeLines)
    {
        return new OpenCodeMarkdownBlockSpec(
            OpenCodeTextBlockKind.CodeBlock,
            string.Empty,
            0,
            null,
            code,
            language,
            codeLines,
            Array.Empty<OpenCodeExternalTargetSpec>(),
            OpenCodeRenderedSurfaceFacts.CodeSurface());
    }

    public static OpenCodeMarkdownBlockSpec CreateHorizontalRule()
    {
        return new OpenCodeMarkdownBlockSpec(
            OpenCodeTextBlockKind.HorizontalRule,
            string.Empty,
            0,
            null,
            string.Empty,
            null,
            Array.Empty<OpenCodeCodeLineSpec>(),
            Array.Empty<OpenCodeExternalTargetSpec>(),
            OpenCodeRenderedSurfaceFacts.VisualChrome());
    }

    public static OpenCodeMarkdownBlockSpec CreateTable(string text)
    {
        return new OpenCodeMarkdownBlockSpec(
            OpenCodeTextBlockKind.Table,
            text,
            0,
            null,
            string.Empty,
            null,
            Array.Empty<OpenCodeCodeLineSpec>(),
            Array.Empty<OpenCodeExternalTargetSpec>(),
            OpenCodeRenderedSurfaceFacts.TableSurface());
    }
}

internal sealed record OpenCodeExternalTargetSpec(string DisplayName, string Target, OpenCodeExternalOpenKind Kind)
{
    public OpenCodeExternalTargetViewItem Bind(string messageId)
    {
        return new OpenCodeExternalTargetViewItem(messageId, Target, DisplayName, Kind, "MarkdownLink", Target);
    }
}

internal sealed record InlineRenderResult(
    string Text,
    IReadOnlyList<OpenCodeExternalTargetSpec> Links,
    IReadOnlyList<OpenCodeRichTextSpanSpec> Spans,
    IReadOnlyList<OpenCodeRichTextLinkSpec> LinkSpans,
    OpenCodeRenderedSurfaceFacts SurfaceFacts);

internal static class OpenCodeMarkdownRenderer
{
    private const int MaxMarkdownCharacters = 200_000;
    private const int MaxRenderedBlocks = 800;
    private const int MaxInlineNodes = 4_000;
    private const int MaxLinksPerBlock = 64;
    private const int MaxTableRows = 128;
    private const int MaxTableColumns = 16;
    private const int MaxTableCells = 1_024;

    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .DisableHtml()
        .UsePipeTables()
        .UseTaskLists()
        .UseEmphasisExtras(EmphasisExtraOptions.Strikethrough)
        .UseAutoLinks()
        .Build();

    public static OpenCodeMarkdownParseResult Render(string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return new OpenCodeMarkdownParseResult(Array.Empty<OpenCodeMarkdownBlockSpec>());
        }

        var normalized = NormalizeNewlines(markdown);
        if (normalized.Length > MaxMarkdownCharacters)
        {
            return CreatePlainFallback(normalized, OpenCodeRenderedSurfaceFlags.IsOverBudgetFallback);
        }

        MarkdownDocument document;
        try
        {
            document = Markdown.Parse(normalized, Pipeline);
        }
        catch (Exception)
        {
            return CreatePlainFallback(normalized, OpenCodeRenderedSurfaceFlags.IsParserFallback);
        }

        var blocks = new List<OpenCodeMarkdownBlockSpec>();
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
                return CreatePlainFallback(normalized, OpenCodeRenderedSurfaceFlags.IsRenderedBlockBudgetFallback);
            }
        }

        return new OpenCodeMarkdownParseResult(blocks);
    }

    public static OpenCodeMarkdownParseResult CreatePlainStreamingFallback(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new OpenCodeMarkdownParseResult(Array.Empty<OpenCodeMarkdownBlockSpec>());
        }

        return new OpenCodeMarkdownParseResult([
            OpenCodeMarkdownBlockSpec.CreateParagraph(
                NormalizeNewlines(text).Trim(),
                Array.Empty<OpenCodeExternalTargetSpec>(),
                OpenCodeRenderedSurfaceFacts.OrdinaryText()),
        ]);
    }

    private static void AppendBlocks(List<OpenCodeMarkdownBlockSpec> destination, IEnumerable<OpenCodeMarkdownBlockSpec> blocks)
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

    private static bool IsDiscardableEmptyParagraph(OpenCodeMarkdownBlockSpec block)
    {
        return block.Kind == OpenCodeTextBlockKind.Paragraph && string.IsNullOrWhiteSpace(block.Text) && block.Links.Count == 0;
    }

    private static IReadOnlyList<OpenCodeMarkdownBlockSpec> MarkFirstRenderableBlockWithSourceBlankLine(
        IEnumerable<OpenCodeMarkdownBlockSpec> blocks,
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

    private static IReadOnlyList<OpenCodeMarkdownBlockSpec> ConvertBlock(Block block, int nesting, string source)
    {
        switch (block)
        {
            case HeadingBlock heading:
            {
                var inline = RenderInlines(heading.Inline);
                var level = Math.Clamp(heading.Level, 1, 6);
                return [OpenCodeMarkdownBlockSpec.CreateHeading(
                    inline.Text,
                    level,
                    inline.Links,
                    inline.SurfaceFacts,
                    CreateRichLine(inline, OpenCodeRichTextLineRole.Heading, level, 0, OpenCodeRichTextListContinuationKind.None))];
            }

            case ParagraphBlock paragraph:
            {
                var inline = RenderInlines(paragraph.Inline);
                return [OpenCodeMarkdownBlockSpec.CreateParagraph(
                    inline.Text,
                    inline.Links,
                    inline.SurfaceFacts,
                    CreateRichLine(inline, OpenCodeRichTextLineRole.Paragraph, 0, 0, OpenCodeRichTextListContinuationKind.None))];
            }

            case FencedCodeBlock fenced:
            {
                var code = NormalizeNewlines(fenced.Lines.ToString());
                var language = ParseCodeLanguage(fenced.Info);
                return [OpenCodeMarkdownBlockSpec.CreateCodeBlock(code, language, OpenCodeSyntaxHighlighter.Highlight(code, language))];
            }

            case CodeBlock codeBlock:
            {
                var code = NormalizeNewlines(codeBlock.Lines.ToString());
                return [OpenCodeMarkdownBlockSpec.CreateCodeBlock(code, null, OpenCodeSyntaxHighlighter.Highlight(code, null))];
            }

            case ThematicBreakBlock:
                return [OpenCodeMarkdownBlockSpec.CreateHorizontalRule()];

            case QuoteBlock quote:
                return [RenderQuote(quote, source)];

            case ListBlock list:
                return RenderList(list, nesting, source);

            case Table table:
                return [RenderTable(table)];

            case HtmlBlock html:
            {
                var text = NormalizeNewlines(html.Lines.ToString()).Trim();
                return [OpenCodeMarkdownBlockSpec.CreateParagraph(text, Array.Empty<OpenCodeExternalTargetSpec>())];
            }

            default:
            {
                var text = RenderBlockText(block).Trim();
                return string.IsNullOrWhiteSpace(text)
                    ? Array.Empty<OpenCodeMarkdownBlockSpec>()
                    : [OpenCodeMarkdownBlockSpec.CreateParagraph(
                        text,
                        Array.Empty<OpenCodeExternalTargetSpec>(),
                        OpenCodeRenderedSurfaceFacts.UnsupportedBoundary(OpenCodeRenderedSurfaceFlags.IsUnknownBlockFallback))];
            }
        }
    }

    private static OpenCodeMarkdownBlockSpec RenderQuote(QuoteBlock quote, string source)
    {
        var lines = new List<string>();
        var links = new List<OpenCodeExternalTargetSpec>();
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
        return OpenCodeMarkdownBlockSpec.CreateQuote(quoteText, links);
    }

    private static IReadOnlyList<OpenCodeMarkdownBlockSpec> RenderList(ListBlock list, int nesting, string source)
    {
        var blocks = new List<OpenCodeMarkdownBlockSpec>();
        var orderedStart = 1;
        if (list.IsOrdered && int.TryParse(list.OrderedStart, out var parsedStart))
        {
            orderedStart = parsedStart;
        }

        var index = 0;
        ListItemBlock? previousItem = null;
        foreach (var item in list.OfType<ListItemBlock>())
        {
            var itemBlocks = new List<OpenCodeMarkdownBlockSpec>();
            var marker = list.IsOrdered ? $"{orderedStart + index}." : "•";
            var children = item.ToArray();
            var paragraph = children.OfType<ParagraphBlock>().FirstOrDefault();
            var primaryBlock = paragraph ?? children.FirstOrDefault(child => child is not ListBlock);
            var inline = paragraph is null
                ? new InlineRenderResult(
                    primaryBlock is null ? string.Empty : RenderBlockText(primaryBlock).Trim(),
                    Array.Empty<OpenCodeExternalTargetSpec>(),
                    Array.Empty<OpenCodeRichTextSpanSpec>(),
                    Array.Empty<OpenCodeRichTextLinkSpec>(),
                    OpenCodeRenderedSurfaceFacts.UnsupportedBoundary(OpenCodeRenderedSurfaceFlags.IsUnknownBlockFallback))
                : RenderInlines(paragraph.Inline);
            var hasAdditionalNonListBlocks = children.Any(child => !ReferenceEquals(child, primaryBlock) && child is not ListBlock);
            var isSimpleFlatListItem = nesting == 0 && paragraph is not null && !hasAdditionalNonListBlocks;
            var markerPrefix = CreateListMarkerPrefix(marker, nesting);

            itemBlocks.Add(OpenCodeMarkdownBlockSpec.CreateListItem(
                markerPrefix,
                inline.Text,
                inline.Links,
                isSimpleFlatListItem,
                inline.SurfaceFacts,
                CreateRichLine(
                    inline,
                    OpenCodeRichTextLineRole.ListItem,
                    0,
                    nesting,
                    OpenCodeRichTextListContinuationKind.Marker,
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

    private static OpenCodeMarkdownBlockSpec CreateListContinuationBlock(OpenCodeMarkdownBlockSpec block, int nesting, int markerLength)
    {
        if (block.Kind is not (OpenCodeTextBlockKind.Paragraph or OpenCodeTextBlockKind.Heading or OpenCodeTextBlockKind.ListItem)
            || !CanJoinListContinuationSelectionIsland(block))
        {
            return block;
        }

        var prefix = new string(' ', (nesting * 2) + markerLength + 1);
        return block with
        {
            Prefix = prefix,
            RichLine = AddRichLinePrefix(block.RichLine, block.Text, prefix, OpenCodeRichTextListContinuationKind.Continuation, nesting),
        };
    }

    private static bool CanJoinListContinuationSelectionIsland(OpenCodeMarkdownBlockSpec block)
    {
        return block.SurfaceFacts.CanJoinSelectionIsland || CanJoinInlineLinkBlock(block);
    }

    private static bool CanJoinInlineLinkBlock(OpenCodeMarkdownBlockSpec block)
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

    private static OpenCodeRichTextLineSpec CreateRichLine(
        InlineRenderResult inline,
        OpenCodeRichTextLineRole role,
        int headingLevel,
        int listDepth,
        OpenCodeRichTextListContinuationKind continuationKind,
        string? prefix = null)
    {
        var text = string.IsNullOrEmpty(prefix)
            ? inline.Text
            : $"{prefix}{(prefix.EndsWith(' ') ? string.Empty : " ")}{inline.Text}";
        var prefixLength = text.Length - inline.Text.Length;
        var spans = new List<OpenCodeRichTextSpanSpec>();
        if (prefixLength > 0)
        {
            spans.Add(new OpenCodeRichTextSpanSpec(text[..prefixLength], OpenCodeRichTextSpanStyle.ListMarker));
        }

        spans.AddRange(inline.Spans);
        return new OpenCodeRichTextLineSpec(
            text,
            role,
            headingLevel,
            listDepth,
            continuationKind,
            spans,
            inline.LinkSpans.Select(link => link with { TextStart = link.TextStart + prefixLength }).ToArray());
    }

    private static OpenCodeRichTextLineSpec AddRichLinePrefix(
        OpenCodeRichTextLineSpec? line,
        string text,
        string prefix,
        OpenCodeRichTextListContinuationKind continuationKind,
        int listDepth)
    {
        var prefixText = prefix.EndsWith(' ') ? prefix : $"{prefix} ";
        if (line is null)
        {
            return new OpenCodeRichTextLineSpec(
                prefixText + text,
                OpenCodeRichTextLineRole.Paragraph,
                0,
                listDepth,
                continuationKind,
                [
                    new OpenCodeRichTextSpanSpec(prefixText, OpenCodeRichTextSpanStyle.ListMarker),
                    new OpenCodeRichTextSpanSpec(text, OpenCodeRichTextSpanStyle.None),
                ],
                Array.Empty<OpenCodeRichTextLinkSpec>());
        }

        return line with
        {
            Text = prefixText + line.Text,
            ListDepth = listDepth,
            ContinuationKind = continuationKind,
            Spans = new[] { new OpenCodeRichTextSpanSpec(prefixText, OpenCodeRichTextSpanStyle.ListMarker) }
                .Concat(line.Spans)
                .ToArray(),
            LinkSpans = line.LinkSpans.Select(link => link with { TextStart = link.TextStart + prefixText.Length }).ToArray(),
        };
    }

    private static OpenCodeMarkdownBlockSpec RenderTable(Table table)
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
            return OpenCodeMarkdownBlockSpec.CreateTable("[empty table]");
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

        return OpenCodeMarkdownBlockSpec.CreateTable(RemoveSingleTrailingNewline(builder.ToString()));
    }

    private static InlineRenderResult RenderInlines(ContainerInline? inline)
    {
        if (inline is null)
        {
            return new InlineRenderResult(
                string.Empty,
                Array.Empty<OpenCodeExternalTargetSpec>(),
                Array.Empty<OpenCodeRichTextSpanSpec>(),
                Array.Empty<OpenCodeRichTextLinkSpec>(),
                OpenCodeRenderedSurfaceFacts.OrdinaryText());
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
                using (state.PushStyle(OpenCodeRichTextSpanStyle.InlineCode))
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
            ? OpenCodeRichTextSpanStyle.Strikethrough
            : emphasis.DelimiterCount >= 3
                ? OpenCodeRichTextSpanStyle.Strong | OpenCodeRichTextSpanStyle.Emphasis
                : emphasis.DelimiterCount >= 2
                    ? OpenCodeRichTextSpanStyle.Strong
                    : OpenCodeRichTextSpanStyle.Emphasis;

        using (state.PushStyle(style))
        {
            RenderInlineChildren(emphasis, state);
        }
    }

    private static OpenCodeRenderedSurfaceFacts CreateInlineTextSurfaceFacts(InlineRenderState state)
    {
        var flags = OpenCodeRenderedSurfaceFlags.RendersAsOrdinaryTextLine;
        if (state.Links.Count > 0)
        {
            flags |= OpenCodeRenderedSurfaceFlags.HasInteractiveSurface;
        }

        if (state.HasTruncatedInlineContent)
        {
            flags |= OpenCodeRenderedSurfaceFlags.IsUnsupportedBoundary | OpenCodeRenderedSurfaceFlags.HasInlineContentTruncation;
        }

        if (state.HasLinkBudgetOverflow)
        {
            flags |= OpenCodeRenderedSurfaceFlags.IsUnsupportedBoundary | OpenCodeRenderedSurfaceFlags.HasLinkBudgetOverflow;
        }

        if (state.HasUnknownInlineFallback)
        {
            flags |= OpenCodeRenderedSurfaceFlags.IsUnsupportedBoundary | OpenCodeRenderedSurfaceFlags.IsUnknownInlineFallback;
        }

        return new OpenCodeRenderedSurfaceFacts(flags);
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
                using (state.PushStyle(OpenCodeRichTextSpanStyle.Link))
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
            using (state.PushStyle(OpenCodeRichTextSpanStyle.ListMarker))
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

    private static OpenCodeExternalOpenKind InferOpenKind(string target)
    {
        return Uri.TryCreate(target, UriKind.Absolute, out var uri)
               && (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            ? OpenCodeExternalOpenKind.Url
            : OpenCodeExternalOpenKind.File;
    }

    private static OpenCodeMarkdownParseResult CreatePlainFallback(string text, OpenCodeRenderedSurfaceFlags provenance)
    {
        return new OpenCodeMarkdownParseResult([
            OpenCodeMarkdownBlockSpec.CreateParagraph(
                text.Trim(),
                Array.Empty<OpenCodeExternalTargetSpec>(),
                OpenCodeRenderedSurfaceFacts.UnsupportedBoundary(provenance)),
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
        private readonly Stack<OpenCodeRichTextSpanStyle> _styleStack = new();
        private OpenCodeRichTextSpanStyle _currentStyle;

        public InlineRenderState(bool collectLinks)
        {
            _collectLinks = collectLinks;
        }

        public StringBuilder Text { get; } = new();

        public List<OpenCodeExternalTargetSpec> Links { get; } = [];

        public List<OpenCodeRichTextSpanSpec> Spans { get; } = [];

        public List<OpenCodeRichTextLinkSpec> LinkSpans { get; } = [];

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

        public IDisposable PushStyle(OpenCodeRichTextSpanStyle style)
        {
            _styleStack.Push(_currentStyle);
            _currentStyle |= style;
            return new PopStyleScope(this);
        }

        public bool TryBeginLink(string displayName, string target, OpenCodeExternalOpenKind kind, out IDisposable linkScope)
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

        private void AppendNormalized(string text, OpenCodeRichTextSpanStyle style, string? linkId)
        {
            Text.Append(text);
            AddSpan(text, style, linkId);
        }

        private void AddSpan(string text, OpenCodeRichTextSpanStyle style, string? linkId)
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

            Spans.Add(new OpenCodeRichTextSpanSpec(text, style, linkId));
        }

        private sealed class LinkScope : IDisposable
        {
            private readonly InlineRenderState _state;
            private readonly string _linkId;
            private readonly int _start;
            private readonly string _displayName;
            private readonly string _target;
            private readonly OpenCodeExternalOpenKind _kind;
            private bool _disposed;

            public LinkScope(InlineRenderState state, string linkId, int start, string displayName, string target, OpenCodeExternalOpenKind kind)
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
                _state.LinkSpans.Add(new OpenCodeRichTextLinkSpec(_linkId, _start, length, label, _target, _kind));
                if (_state._seenTargets.Add(_target))
                {
                    _state.Links.Add(new OpenCodeExternalTargetSpec(_displayName, _target, _kind));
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

    private static string DetailTextForQuote(this OpenCodeMarkdownBlockSpec block)
    {
        return block.Kind == OpenCodeTextBlockKind.CodeBlock
            ? block.Code
            : string.IsNullOrWhiteSpace(block.Prefix) ? block.Text : $"{block.Prefix} {block.Text}";
    }
}
