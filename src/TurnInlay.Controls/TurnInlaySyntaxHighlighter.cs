using System.Text.RegularExpressions;

namespace TurnInlay.Controls;

internal enum TurnInlaySyntaxTokenKind
{
    Plain,
    Keyword,
    String,
    Comment,
    Number,
    Type,
    Punctuation,
    Tag,
    Attribute,
    Operator,
}

internal sealed record TurnInlayCodeLineSpec(IReadOnlyList<TurnInlayCodeTokenSpec> Tokens)
{
    public TurnInlayCodeLineViewItem Bind()
    {
        return new TurnInlayCodeLineViewItem(Tokens.Select(token => token.Bind()).ToArray());
    }
}

internal sealed record TurnInlayCodeTokenSpec(string Text, TurnInlaySyntaxTokenKind Kind)
{
    public TurnInlayCodeTokenViewItem Bind()
    {
        return new TurnInlayCodeTokenViewItem(Text, Kind);
    }
}

internal static class TurnInlaySyntaxHighlighter
{
    private static readonly Regex CStyleTokenPattern = new("""(?<comment>//.*$)|(?<string>@?"(?:""|[^"])*"|'(?:\\.|[^'])*')|(?<number>\b\d+(?:\.\d+)?\b)|(?<type>\b(?:string|int|bool|void|Task|var|object|decimal|double|float|long|short)\b)|(?<keyword>\b(?:using|namespace|class|record|enum|public|private|internal|protected|static|async|await|return|new|if|else|switch|case|break|continue|for|foreach|while|do|true|false|null|sealed)\b)|(?<operator>[{}()\[\].,;:+\-*/=<>!|&%]+)""", RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.Multiline);
    private static readonly Regex JsonTokenPattern = new("""(?<property>"(?:\\.|[^"])*"\s*:)|(?<string>"(?:\\.|[^"])*")|(?<number>\b\d+(?:\.\d+)?\b)|(?<keyword>\b(?:true|false|null)\b)|(?<punctuation>[{}\[\],:])""", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex XmlTokenPattern = new("""(?<comment><!--.*?-->)|(?<tag></?[A-Za-z_:][-A-Za-z0-9_:.]*)|(?<attribute>[A-Za-z_:][-A-Za-z0-9_:.]*(?==))|(?<string>"(?:\\.|[^"])*"|'(?:\\.|[^'])*')|(?<punctuation>/?>)""", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex ShellTokenPattern = new("""(?<comment>#.*$)|(?<string>"(?:\\.|[^"])*"|'(?:\\.|[^'])*')|(?<attribute>\$[A-Za-z_][A-Za-z0-9_]*)|(?<number>\b\d+(?:\.\d+)?\b)|(?<keyword>\b(?:if|then|else|fi|for|do|done|case|esac|while|function|in)\b)|(?<operator>--?[A-Za-z][A-Za-z-]*|[(){}\[\];|&<>]+)""", RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.Multiline);

    public static IReadOnlyList<TurnInlayCodeLineSpec> Highlight(string code, string? language)
    {
        var normalized = code.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var lines = normalized.Split('\n');
        if (lines.Length == 0)
        {
            return new[]
            {
                new TurnInlayCodeLineSpec(new[]
                {
                    new TurnInlayCodeTokenSpec(" ", TurnInlaySyntaxTokenKind.Plain),
                }),
            };
        }

        var normalizedLanguage = NormalizeLanguage(language);
        return lines.Select(line => new TurnInlayCodeLineSpec(Tokenize(line, normalizedLanguage))).ToArray();
    }

    private static IReadOnlyList<TurnInlayCodeTokenSpec> Tokenize(string line, string language)
    {
        if (string.IsNullOrEmpty(line))
        {
            return new[]
            {
                new TurnInlayCodeTokenSpec(" ", TurnInlaySyntaxTokenKind.Plain),
            };
        }

        var pattern = language switch
        {
            "json" => JsonTokenPattern,
            "xml" => XmlTokenPattern,
            "shell" => ShellTokenPattern,
            _ => CStyleTokenPattern,
        };

        var tokens = new List<TurnInlayCodeTokenSpec>();
        var lastIndex = 0;
        foreach (Match match in pattern.Matches(line))
        {
            if (match.Index > lastIndex)
            {
                tokens.Add(new TurnInlayCodeTokenSpec(line[lastIndex..match.Index], TurnInlaySyntaxTokenKind.Plain));
            }

            tokens.Add(new TurnInlayCodeTokenSpec(match.Value, Classify(match)));
            lastIndex = match.Index + match.Length;
        }

        if (lastIndex < line.Length)
        {
            tokens.Add(new TurnInlayCodeTokenSpec(line[lastIndex..], TurnInlaySyntaxTokenKind.Plain));
        }

        return tokens.Count == 0
            ? new[] { new TurnInlayCodeTokenSpec(line, TurnInlaySyntaxTokenKind.Plain) }
            : tokens;
    }

    private static TurnInlaySyntaxTokenKind Classify(Match match)
    {
        if (match.Groups["comment"].Success)
        {
            return TurnInlaySyntaxTokenKind.Comment;
        }

        if (match.Groups["property"].Success || match.Groups["attribute"].Success)
        {
            return TurnInlaySyntaxTokenKind.Attribute;
        }

        if (match.Groups["tag"].Success)
        {
            return TurnInlaySyntaxTokenKind.Tag;
        }

        if (match.Groups["string"].Success)
        {
            return TurnInlaySyntaxTokenKind.String;
        }

        if (match.Groups["number"].Success)
        {
            return TurnInlaySyntaxTokenKind.Number;
        }

        if (match.Groups["type"].Success)
        {
            return TurnInlaySyntaxTokenKind.Type;
        }

        if (match.Groups["keyword"].Success)
        {
            return TurnInlaySyntaxTokenKind.Keyword;
        }

        if (match.Groups["operator"].Success)
        {
            return TurnInlaySyntaxTokenKind.Operator;
        }

        if (match.Groups["punctuation"].Success)
        {
            return TurnInlaySyntaxTokenKind.Punctuation;
        }

        return TurnInlaySyntaxTokenKind.Plain;
    }

    private static string NormalizeLanguage(string? language)
    {
        var normalized = language?.Trim().ToLowerInvariant();
        return normalized switch
        {
            "c#" or "cs" or "csharp" => "csharp",
            "js" or "jsx" or "ts" or "tsx" or "typescript" or "javascript" => "csharp",
            "jsonc" => "json",
            "bash" or "sh" or "zsh" or "pwsh" or "powershell" or "ps1" => "shell",
            "html" or "xml" or "svg" or "xaml" => "xml",
            _ => normalized ?? "csharp",
        };
    }
}
