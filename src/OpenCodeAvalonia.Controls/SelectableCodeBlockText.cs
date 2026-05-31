using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;

namespace OpenCodeAvalonia.Controls;

internal sealed class SelectableCodeBlockText : TranscriptSelectableTextBlock
{
    public static readonly StyledProperty<string> CodeProperty =
        AvaloniaProperty.Register<SelectableCodeBlockText, string>(nameof(Code), string.Empty);

    public static readonly StyledProperty<IReadOnlyList<OpenCodeCodeLineViewItem>> CodeLinesProperty =
        AvaloniaProperty.Register<SelectableCodeBlockText, IReadOnlyList<OpenCodeCodeLineViewItem>>(nameof(CodeLines), Array.Empty<OpenCodeCodeLineViewItem>());

    public string Code
    {
        get => GetValue(CodeProperty);
        set => SetValue(CodeProperty, value);
    }

    public IReadOnlyList<OpenCodeCodeLineViewItem> CodeLines
    {
        get => GetValue(CodeLinesProperty);
        set => SetValue(CodeLinesProperty, value);
    }

    protected override string PointerSelectableText => NormalizeLineEndings(Code);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == CodeProperty || change.Property == CodeLinesProperty)
        {
            RebuildInlines();
        }
    }

    private void RebuildInlines()
    {
        var normalizedCode = NormalizeLineEndings(Code);
        var codeLines = SplitLines(normalizedCode);
        var tokenLines = CodeLines ?? Array.Empty<OpenCodeCodeLineViewItem>();
        var inlines = new InlineCollection();

        Text = null;

        for (var lineIndex = 0; lineIndex < codeLines.Length; lineIndex++)
        {
            var lineText = codeLines[lineIndex];
            var tokenLine = lineIndex < tokenLines.Count ? tokenLines[lineIndex] : null;

            if (tokenLine is not null && TokensMatchLine(tokenLine.Tokens, lineText))
            {
                foreach (var token in lineText.Length == 0 ? Array.Empty<OpenCodeCodeTokenViewItem>() : tokenLine.Tokens)
                {
                    if (token.Text.Length == 0)
                    {
                        continue;
                    }

                    inlines.Add(new Run(token.Text)
                    {
                        Foreground = SyntaxTokenForegroundConverter.BrushFor(token.Kind),
                    });
                }
            }
            else if (lineText.Length > 0)
            {
                inlines.Add(new Run(lineText)
                {
                    Foreground = SyntaxTokenForegroundConverter.BrushFor(OpenCodeSyntaxTokenKind.Plain),
                });
            }

            if (lineIndex < codeLines.Length - 1)
            {
                inlines.Add(new LineBreak());
            }
        }

        Inlines = inlines;
    }

    private static string NormalizeLineEndings(string? code)
    {
        return string.IsNullOrEmpty(code)
            ? string.Empty
            : code.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
    }

    private static string[] SplitLines(string code)
    {
        return code.Split('\n');
    }

    private static bool TokensMatchLine(IReadOnlyList<OpenCodeCodeTokenViewItem> tokens, string lineText)
    {
        if (lineText.Length == 0)
        {
            return tokens.Count == 0 || tokens.All(IsBlankLinePlaceholder);
        }

        return string.Equals(string.Concat(tokens.Select(token => token.Text)), lineText, StringComparison.Ordinal);
    }

    private static bool IsBlankLinePlaceholder(OpenCodeCodeTokenViewItem token)
    {
        return token.Kind == OpenCodeSyntaxTokenKind.Plain && string.Equals(token.Text, " ", StringComparison.Ordinal);
    }
}
