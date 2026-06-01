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
    bool IsSimpleFlatListItem = false)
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
            surfaceFacts: SurfaceFacts,
            isSimpleFlatListItem: IsSimpleFlatListItem);
    }

    public static OpenCodeMarkdownBlockSpec CreateParagraph(string text, IReadOnlyList<OpenCodeExternalTargetSpec> links, OpenCodeRenderedSurfaceFacts? surfaceFacts = null)
    {
        return new OpenCodeMarkdownBlockSpec(
            OpenCodeTextBlockKind.Paragraph,
            text,
            0,
            null,
            string.Empty,
            null,
            Array.Empty<OpenCodeCodeLineSpec>(),
            links,
            surfaceFacts ?? OpenCodeRenderedSurfaceFacts.OrdinaryText(links.Count > 0));
    }

    public static OpenCodeMarkdownBlockSpec CreateHeading(string text, int headingLevel, IReadOnlyList<OpenCodeExternalTargetSpec> links, OpenCodeRenderedSurfaceFacts? surfaceFacts = null)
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
            surfaceFacts ?? OpenCodeRenderedSurfaceFacts.OrdinaryText(links.Count > 0));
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

    public static OpenCodeMarkdownBlockSpec CreateListItem(string prefix, string text, IReadOnlyList<OpenCodeExternalTargetSpec> links, bool isSimpleFlatListItem, OpenCodeRenderedSurfaceFacts? surfaceFacts = null)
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
            surfaceFacts ?? (isSimpleFlatListItem ? OpenCodeRenderedSurfaceFacts.OrdinaryText(links.Count > 0) : OpenCodeRenderedSurfaceFacts.VisualChrome()),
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
        foreach (var block in document)
        {
            AppendBlocks(blocks, ConvertBlock(block, nesting: 0));
            if (blocks.Count > MaxRenderedBlocks)
            {
                return CreatePlainFallback(normalized, OpenCodeRenderedSurfaceFlags.IsRenderedBlockBudgetFallback);
            }
        }

        return new OpenCodeMarkdownParseResult(blocks);
    }

    private static void AppendBlocks(List<OpenCodeMarkdownBlockSpec> destination, IEnumerable<OpenCodeMarkdownBlockSpec> blocks)
    {
        foreach (var block in blocks)
        {
            if (block.Kind == OpenCodeTextBlockKind.Paragraph && string.IsNullOrWhiteSpace(block.Text) && block.Links.Count == 0)
            {
                continue;
            }

            destination.Add(block);
        }
    }

    private static IReadOnlyList<OpenCodeMarkdownBlockSpec> ConvertBlock(Block block, int nesting)
    {
        switch (block)
        {
            case HeadingBlock heading:
            {
                var inline = RenderInlines(heading.Inline);
                return [OpenCodeMarkdownBlockSpec.CreateHeading(inline.Text, Math.Clamp(heading.Level, 1, 6), inline.Links, inline.SurfaceFacts)];
            }

            case ParagraphBlock paragraph:
            {
                var inline = RenderInlines(paragraph.Inline);
                return [OpenCodeMarkdownBlockSpec.CreateParagraph(inline.Text, inline.Links, inline.SurfaceFacts)];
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
                return [RenderQuote(quote)];

            case ListBlock list:
                return RenderList(list, nesting);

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

    private static OpenCodeMarkdownBlockSpec RenderQuote(QuoteBlock quote)
    {
        var lines = new List<string>();
        var links = new List<OpenCodeExternalTargetSpec>();
        var seenTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var child in quote)
        {
            foreach (var block in ConvertBlock(child, nesting: 0))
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
        }

        var quoteText = string.Join(Environment.NewLine, lines).Trim();
        quoteText = NormalizeCalloutText(quoteText);
        return OpenCodeMarkdownBlockSpec.CreateQuote(quoteText, links);
    }

    private static IReadOnlyList<OpenCodeMarkdownBlockSpec> RenderList(ListBlock list, int nesting)
    {
        var blocks = new List<OpenCodeMarkdownBlockSpec>();
        var orderedStart = 1;
        if (list.IsOrdered && int.TryParse(list.OrderedStart, out var parsedStart))
        {
            orderedStart = parsedStart;
        }

        var index = 0;
        foreach (var item in list.OfType<ListItemBlock>())
        {
            var marker = list.IsOrdered ? $"{orderedStart + index}." : "•";
            var prefix = marker;
            var children = item.ToArray();
            var paragraph = children.OfType<ParagraphBlock>().FirstOrDefault();
            var primaryBlock = paragraph ?? children.FirstOrDefault(child => child is not ListBlock);
            var inline = paragraph is null
                ? new InlineRenderResult(
                    primaryBlock is null ? string.Empty : RenderBlockText(primaryBlock).Trim(),
                    Array.Empty<OpenCodeExternalTargetSpec>(),
                    OpenCodeRenderedSurfaceFacts.UnsupportedBoundary(OpenCodeRenderedSurfaceFlags.IsUnknownBlockFallback))
                : RenderInlines(paragraph.Inline);
            var hasAdditionalNonListBlocks = children.Any(child => !ReferenceEquals(child, primaryBlock) && child is not ListBlock);
            var isSimpleFlatListItem = nesting == 0 && paragraph is not null && !hasAdditionalNonListBlocks;
            var listSurfaceFacts = isSimpleFlatListItem
                ? inline.SurfaceFacts
                : OpenCodeRenderedSurfaceFacts.VisualChrome();

            blocks.Add(OpenCodeMarkdownBlockSpec.CreateListItem(prefix, inline.Text, inline.Links, isSimpleFlatListItem, listSurfaceFacts));

            foreach (var child in children)
            {
                if (ReferenceEquals(child, primaryBlock))
                {
                    continue;
                }

                if (child is ListBlock childList)
                {
                    blocks.AddRange(RenderList(childList, nesting + 1));
                    continue;
                }

                AppendBlocks(blocks, ConvertBlock(child, nesting).Select(KeepListContinuationOutOfOrdinarySelectionIsland));
            }

            index++;
        }

        return blocks;
    }

    private static OpenCodeMarkdownBlockSpec KeepListContinuationOutOfOrdinarySelectionIsland(OpenCodeMarkdownBlockSpec block)
    {
        return block.SurfaceFacts.CanJoinSelectionIsland
            ? block with { SurfaceFacts = OpenCodeRenderedSurfaceFacts.ListFidelityBoundary() }
            : block;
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
            return new InlineRenderResult(string.Empty, Array.Empty<OpenCodeExternalTargetSpec>(), OpenCodeRenderedSurfaceFacts.OrdinaryText());
        }

        var state = new InlineRenderState(collectLinks: true);
        RenderInlineChildren(inline, state);
        return new InlineRenderResult(
            NormalizeTaskMarkerSpacing(state.Text.ToString().Trim()),
            state.Links.ToArray(),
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
        return NormalizeTaskMarkerSpacing(state.Text.ToString().Trim());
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
                state.Append(code.Content);
                break;
            case LineBreakInline:
                state.Append(Environment.NewLine);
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
        state.Append(displayName);
        if (string.IsNullOrWhiteSpace(target))
        {
            return;
        }

        if (IsAllowedExternalTarget(target))
        {
            state.AddLink(displayName, target, InferOpenKind(target));
            return;
        }

        state.Append($" ({target})");
    }

    private static void RenderKnownExtensionInline(Inline inline, InlineRenderState state)
    {
        if (string.Equals(inline.GetType().Name, "TaskList", StringComparison.Ordinal))
        {
            var checkedValue = inline.GetType().GetProperty("Checked")?.GetValue(inline) as bool?;
            state.Append(checkedValue == true ? "[x] " : "[ ] ");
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

        public InlineRenderState(bool collectLinks)
        {
            _collectLinks = collectLinks;
        }

        public StringBuilder Text { get; } = new();

        public List<OpenCodeExternalTargetSpec> Links { get; } = [];

        public int NodeCount { get; set; }

        public bool HasTruncatedInlineContent { get; private set; }

        public bool HasLinkBudgetOverflow { get; private set; }

        public bool HasUnknownInlineFallback { get; private set; }

        public void Append(string? text)
        {
            if (!string.IsNullOrEmpty(text))
            {
                Text.Append(NormalizeNewlines(text));
            }
        }

        public void AddLink(string displayName, string target, OpenCodeExternalOpenKind kind)
        {
            if (!_collectLinks || !_seenTargets.Add(target))
            {
                return;
            }

            if (Links.Count >= MaxLinksPerBlock)
            {
                HasLinkBudgetOverflow = true;
                return;
            }

            Links.Add(new OpenCodeExternalTargetSpec(displayName, target, kind));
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
    }

    private static string DetailTextForQuote(this OpenCodeMarkdownBlockSpec block)
    {
        return block.Kind == OpenCodeTextBlockKind.CodeBlock
            ? block.Code
            : string.IsNullOrWhiteSpace(block.Prefix) ? block.Text : $"{block.Prefix} {block.Text}";
    }
}
