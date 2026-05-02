using System.Text.RegularExpressions;

namespace OpenCodeAvalonia.Controls;

internal enum OpenCodeSyntaxTokenKind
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

internal sealed record OpenCodeCodeLineSpec(IReadOnlyList<OpenCodeCodeTokenSpec> Tokens)
{
    public OpenCodeCodeLineViewItem Bind()
    {
        return new OpenCodeCodeLineViewItem(Tokens.Select(token => token.Bind()).ToArray());
    }
}

internal sealed record OpenCodeCodeTokenSpec(string Text, OpenCodeSyntaxTokenKind Kind)
{
    public OpenCodeCodeTokenViewItem Bind()
    {
        return new OpenCodeCodeTokenViewItem(Text, Kind);
    }
}

internal static class OpenCodeSyntaxHighlighter
{
    private static readonly Regex CStyleTokenPattern = new("""(?<comment>//.*$)|(?<string>@?"(?:""|[^"])*"|'(?:\\.|[^'])*')|(?<number>\b\d+(?:\.\d+)?\b)|(?<type>\b(?:string|int|bool|void|Task|var|object|decimal|double|float|long|short)\b)|(?<keyword>\b(?:using|namespace|class|record|enum|public|private|internal|protected|static|async|await|return|new|if|else|switch|case|break|continue|for|foreach|while|do|true|false|null|sealed)\b)|(?<operator>[{}()\[\].,;:+\-*/=<>!|&%]+)""", RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.Multiline);
    private static readonly Regex JsonTokenPattern = new("""(?<property>"(?:\\.|[^"])*"\s*:)|(?<string>"(?:\\.|[^"])*")|(?<number>\b\d+(?:\.\d+)?\b)|(?<keyword>\b(?:true|false|null)\b)|(?<punctuation>[{}\[\],:])""", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex XmlTokenPattern = new("""(?<comment><!--.*?-->)|(?<tag></?[A-Za-z_:][-A-Za-z0-9_:.]*)|(?<attribute>[A-Za-z_:][-A-Za-z0-9_:.]*(?==))|(?<string>"(?:\\.|[^"])*"|'(?:\\.|[^'])*')|(?<punctuation>/?>)""", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex ShellTokenPattern = new("""(?<comment>#.*$)|(?<string>"(?:\\.|[^"])*"|'(?:\\.|[^'])*')|(?<attribute>\$[A-Za-z_][A-Za-z0-9_]*)|(?<number>\b\d+(?:\.\d+)?\b)|(?<keyword>\b(?:if|then|else|fi|for|do|done|case|esac|while|function|in)\b)|(?<operator>--?[A-Za-z][A-Za-z-]*|[(){}\[\];|&<>]+)""", RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.Multiline);

    public static IReadOnlyList<OpenCodeCodeLineSpec> Highlight(string code, string? language)
    {
        var normalized = code.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var lines = normalized.Split('\n');
        if (lines.Length == 0)
        {
            return new[]
            {
                new OpenCodeCodeLineSpec(new[]
                {
                    new OpenCodeCodeTokenSpec(" ", OpenCodeSyntaxTokenKind.Plain),
                }),
            };
        }

        var normalizedLanguage = NormalizeLanguage(language);
        return lines.Select(line => new OpenCodeCodeLineSpec(Tokenize(line, normalizedLanguage))).ToArray();
    }

    private static IReadOnlyList<OpenCodeCodeTokenSpec> Tokenize(string line, string language)
    {
        if (string.IsNullOrEmpty(line))
        {
            return new[]
            {
                new OpenCodeCodeTokenSpec(" ", OpenCodeSyntaxTokenKind.Plain),
            };
        }

        var pattern = language switch
        {
            "json" => JsonTokenPattern,
            "xml" => XmlTokenPattern,
            "shell" => ShellTokenPattern,
            _ => CStyleTokenPattern,
        };

        var tokens = new List<OpenCodeCodeTokenSpec>();
        var lastIndex = 0;
        foreach (Match match in pattern.Matches(line))
        {
            if (match.Index > lastIndex)
            {
                tokens.Add(new OpenCodeCodeTokenSpec(line[lastIndex..match.Index], OpenCodeSyntaxTokenKind.Plain));
            }

            tokens.Add(new OpenCodeCodeTokenSpec(match.Value, Classify(match)));
            lastIndex = match.Index + match.Length;
        }

        if (lastIndex < line.Length)
        {
            tokens.Add(new OpenCodeCodeTokenSpec(line[lastIndex..], OpenCodeSyntaxTokenKind.Plain));
        }

        return tokens.Count == 0
            ? new[] { new OpenCodeCodeTokenSpec(line, OpenCodeSyntaxTokenKind.Plain) }
            : tokens;
    }

    private static OpenCodeSyntaxTokenKind Classify(Match match)
    {
        if (match.Groups["comment"].Success)
        {
            return OpenCodeSyntaxTokenKind.Comment;
        }

        if (match.Groups["property"].Success || match.Groups["attribute"].Success)
        {
            return OpenCodeSyntaxTokenKind.Attribute;
        }

        if (match.Groups["tag"].Success)
        {
            return OpenCodeSyntaxTokenKind.Tag;
        }

        if (match.Groups["string"].Success)
        {
            return OpenCodeSyntaxTokenKind.String;
        }

        if (match.Groups["number"].Success)
        {
            return OpenCodeSyntaxTokenKind.Number;
        }

        if (match.Groups["type"].Success)
        {
            return OpenCodeSyntaxTokenKind.Type;
        }

        if (match.Groups["keyword"].Success)
        {
            return OpenCodeSyntaxTokenKind.Keyword;
        }

        if (match.Groups["operator"].Success)
        {
            return OpenCodeSyntaxTokenKind.Operator;
        }

        if (match.Groups["punctuation"].Success)
        {
            return OpenCodeSyntaxTokenKind.Punctuation;
        }

        return OpenCodeSyntaxTokenKind.Plain;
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
