using System.Text.RegularExpressions;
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
            isSimpleFlatListItem: IsSimpleFlatListItem);
    }

    public static OpenCodeMarkdownBlockSpec CreateParagraph(string text, IReadOnlyList<OpenCodeExternalTargetSpec> links)
    {
        return new OpenCodeMarkdownBlockSpec(
            OpenCodeTextBlockKind.Paragraph,
            text,
            0,
            null,
            string.Empty,
            null,
            Array.Empty<OpenCodeCodeLineSpec>(),
            links);
    }

    public static OpenCodeMarkdownBlockSpec CreateHeading(string text, int headingLevel, IReadOnlyList<OpenCodeExternalTargetSpec> links)
    {
        return new OpenCodeMarkdownBlockSpec(
            OpenCodeTextBlockKind.Heading,
            text,
            headingLevel,
            null,
            string.Empty,
            null,
            Array.Empty<OpenCodeCodeLineSpec>(),
            links);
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
            links);
    }

    public static OpenCodeMarkdownBlockSpec CreateListItem(string prefix, string text, IReadOnlyList<OpenCodeExternalTargetSpec> links, bool isSimpleFlatListItem)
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
            Array.Empty<OpenCodeExternalTargetSpec>());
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
            Array.Empty<OpenCodeExternalTargetSpec>());
    }
}

internal sealed record OpenCodeExternalTargetSpec(string DisplayName, string Target, OpenCodeExternalOpenKind Kind)
{
    public OpenCodeExternalTargetViewItem Bind(string messageId)
    {
        return new OpenCodeExternalTargetViewItem(messageId, Target, DisplayName, Kind, "MarkdownLink", DisplayName);
    }
}

internal static class OpenCodeMarkdownRenderer
{
    private static readonly Regex HeadingPattern = new(@"^\s*(#{1,6})\s+(.*)$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex ListPattern = new(@"^\s*((?:[-+*])|(?:\d+\.))\s+(.*)$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex QuotePattern = new(@"^\s*>\s?(.*)$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex FencePattern = new(@"^\s*(`{3,}|~{3,})(.*)$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex ImagePattern = new("""!\[(?<label>[^\]]*)\]\((?<target>[^)\s]+)(?:\s+"[^"]*")?\)""", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex LinkPattern = new("""\[(?<label>[^\]]+)\]\((?<target>[^)\s]+)(?:\s+"[^"]*")?\)""", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex BareUrlPattern = new(@"(?<target>https?://[^\s<>()]+)", RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly Regex InlineCodePattern = new(@"`(?<value>[^`]+)`", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex StrongPattern = new(@"\*\*(?<value>.+?)\*\*|__(?<value>.+?)__", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex EmphasisPattern = new(@"\*(?<value>[^*\n]+)\*|_(?<value>[^_\n]+)_", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex StrikePattern = new(@"~~(?<value>.+?)~~", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static OpenCodeMarkdownParseResult Render(string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return new OpenCodeMarkdownParseResult(Array.Empty<OpenCodeMarkdownBlockSpec>());
        }

        var normalized = markdown.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var blocks = new List<OpenCodeMarkdownBlockSpec>();
        var paragraphLines = new List<string>();
        var codeLines = new List<string>();
        string? fenceMarker = null;
        string? fenceLanguage = null;

        void FlushParagraph()
        {
            if (paragraphLines.Count == 0)
            {
                return;
            }

            var paragraphText = string.Join(Environment.NewLine, paragraphLines).Trim();
            paragraphLines.Clear();
            if (string.IsNullOrWhiteSpace(paragraphText))
            {
                return;
            }

            var (text, links) = ParseInlineText(paragraphText);
            if (!string.IsNullOrWhiteSpace(text) || links.Count > 0)
            {
                blocks.Add(OpenCodeMarkdownBlockSpec.CreateParagraph(text, links));
            }
        }

        void FlushCodeBlock()
        {
            var code = string.Join(Environment.NewLine, codeLines);
            codeLines.Clear();
            blocks.Add(OpenCodeMarkdownBlockSpec.CreateCodeBlock(code, fenceLanguage, OpenCodeSyntaxHighlighter.Highlight(code, fenceLanguage)));
            fenceLanguage = null;
        }

        foreach (var line in normalized.Split('\n'))
        {
            if (fenceMarker is not null)
            {
                if (IsFenceClose(line, fenceMarker))
                {
                    FlushCodeBlock();
                    fenceMarker = null;
                    continue;
                }

                codeLines.Add(line);
                continue;
            }

            if (TryParseFenceStart(line, out var marker, out var language))
            {
                FlushParagraph();
                fenceMarker = marker;
                fenceLanguage = language;
                continue;
            }

            if (string.IsNullOrWhiteSpace(line))
            {
                FlushParagraph();
                continue;
            }

            if (TryParseHeading(line, out var headingLevel, out var headingText))
            {
                FlushParagraph();
                var (text, links) = ParseInlineText(headingText);
                blocks.Add(OpenCodeMarkdownBlockSpec.CreateHeading(text, headingLevel, links));
                continue;
            }

            if (IsHorizontalRule(line))
            {
                FlushParagraph();
                blocks.Add(OpenCodeMarkdownBlockSpec.CreateHorizontalRule());
                continue;
            }

            if (TryParseQuote(line, out var quoteText))
            {
                FlushParagraph();
                var (text, links) = ParseInlineText(quoteText);
                blocks.Add(OpenCodeMarkdownBlockSpec.CreateQuote(text, links));
                continue;
            }

            if (TryParseListItem(line, out var prefix, out var listText, out var isSimpleFlatListItem))
            {
                FlushParagraph();
                var (text, links) = ParseInlineText(listText);
                blocks.Add(OpenCodeMarkdownBlockSpec.CreateListItem(prefix, text, links, isSimpleFlatListItem));
                continue;
            }

            paragraphLines.Add(line);
        }

        if (fenceMarker is not null)
        {
            FlushCodeBlock();
        }

        FlushParagraph();
        return new OpenCodeMarkdownParseResult(blocks);
    }

    private static (string Text, IReadOnlyList<OpenCodeExternalTargetSpec> Links) ParseInlineText(string text)
    {
        var links = new List<OpenCodeExternalTargetSpec>();
        var seenTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        text = ImagePattern.Replace(text, match =>
        {
            var label = match.Groups["label"].Value;
            return string.IsNullOrWhiteSpace(label) ? "Image" : $"Image: {label}";
        });

        text = LinkPattern.Replace(text, match =>
        {
            var label = match.Groups["label"].Value.Trim();
            var target = match.Groups["target"].Value.Trim();
            if (seenTargets.Add(target))
            {
                links.Add(new OpenCodeExternalTargetSpec(
                    string.IsNullOrWhiteSpace(label) ? target : label,
                    target,
                    InferOpenKind(target)));
            }

            return string.IsNullOrWhiteSpace(label) ? target : label;
        });

        foreach (Match match in BareUrlPattern.Matches(text))
        {
            var target = match.Groups["target"].Value.Trim();
            if (seenTargets.Add(target))
            {
                links.Add(new OpenCodeExternalTargetSpec(target, target, OpenCodeExternalOpenKind.Url));
            }
        }

        text = InlineCodePattern.Replace(text, match => match.Groups["value"].Value);
        text = StrongPattern.Replace(text, match => match.Groups["value"].Value);
        text = EmphasisPattern.Replace(text, match => match.Groups["value"].Value);
        text = StrikePattern.Replace(text, match => match.Groups["value"].Value);
        return (text.Trim(), links);
    }

    private static bool TryParseFenceStart(string line, out string marker, out string? language)
    {
        var match = FencePattern.Match(line);
        if (!match.Success)
        {
            marker = string.Empty;
            language = null;
            return false;
        }

        marker = match.Groups[1].Value;
        var info = match.Groups[2].Value.Trim();
        language = string.IsNullOrWhiteSpace(info)
            ? null
            : info.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
        return true;
    }

    private static bool IsFenceClose(string line, string marker)
    {
        var trimmed = line.Trim();
        if (trimmed.Length < marker.Length || trimmed[0] != marker[0])
        {
            return false;
        }

        return trimmed.All(character => character == marker[0]);
    }

    private static bool TryParseHeading(string line, out int level, out string text)
    {
        var match = HeadingPattern.Match(line);
        if (!match.Success)
        {
            level = 0;
            text = string.Empty;
            return false;
        }

        level = match.Groups[1].Value.Length;
        text = match.Groups[2].Value.Trim();
        return true;
    }

    private static bool TryParseListItem(string line, out string prefix, out string text, out bool isSimpleFlatListItem)
    {
        var match = ListPattern.Match(line);
        if (!match.Success)
        {
            prefix = string.Empty;
            text = string.Empty;
            isSimpleFlatListItem = false;
            return false;
        }

        prefix = match.Groups[1].Value.EndsWith(".", StringComparison.Ordinal) ? match.Groups[1].Value : "•";
        text = match.Groups[2].Value.Trim();
        isSimpleFlatListItem = match.Groups[1].Index == 0 && !IsTaskListText(text);
        return true;
    }

    private static bool IsTaskListText(string text)
    {
        return text.StartsWith("[ ] ", StringComparison.Ordinal)
            || text.StartsWith("[x] ", StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryParseQuote(string line, out string text)
    {
        var match = QuotePattern.Match(line);
        if (!match.Success)
        {
            text = string.Empty;
            return false;
        }

        text = match.Groups[1].Value.Trim();
        return true;
    }

    private static bool IsHorizontalRule(string line)
    {
        var trimmed = line.Trim().Replace(" ", string.Empty, StringComparison.Ordinal);
        if (trimmed.Length < 3)
        {
            return false;
        }

        var marker = trimmed[0];
        return (marker == '-' || marker == '*' || marker == '_') && trimmed.All(character => character == marker);
    }

    private static OpenCodeExternalOpenKind InferOpenKind(string target)
    {
        return Uri.TryCreate(target, UriKind.Absolute, out var uri)
               && (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            ? OpenCodeExternalOpenKind.Url
            : OpenCodeExternalOpenKind.File;
    }
}
