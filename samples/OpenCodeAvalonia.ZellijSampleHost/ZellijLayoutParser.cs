using System.Globalization;

namespace OpenCodeAvalonia.ZellijSampleHost;

public static class ZellijLayoutParser
{
    public static ZellijLayoutDocument Parse(string text)
    {
        var parser = new Parser(text ?? string.Empty);
        return parser.ParseDocument();
    }

    private sealed class Parser
    {
        private readonly List<Token> _tokens;
        private readonly List<string> _diagnostics = new();
        private int _position;
        private int _generatedLayoutCount;

        public Parser(string text)
        {
            _tokens = Tokenize(text);
        }

        public ZellijLayoutDocument ParseDocument()
        {
            var layouts = new List<ZellijSwapLayout>();
            while (!Current.Is(TokenKind.End))
            {
                if (Current.IsIdentifier("layout"))
                {
                    Read();
                    if (TryRead(TokenKind.LeftBrace))
                    {
                        ParseLayoutBody(layouts);
                    }
                    else
                    {
                        _diagnostics.Add("Ignored malformed layout wrapper without a block.");
                    }
                }
                else if (Current.IsIdentifier("swap_tiled_layout"))
                {
                    var layout = ParseSwapLayout();
                    if (layout is not null)
                    {
                        layouts.Add(layout);
                    }
                }
                else
                {
                    var ignored = Current.Text;
                    SkipNodeOrToken();
                    _diagnostics.Add($"Ignored unsupported root node '{ignored}'.");
                }
            }

            return new ZellijLayoutDocument(layouts, _diagnostics);
        }

        private void ParseLayoutBody(List<ZellijSwapLayout> layouts)
        {
            while (!Current.Is(TokenKind.End) && !TryRead(TokenKind.RightBrace))
            {
                if (Current.IsIdentifier("swap_tiled_layout"))
                {
                    var layout = ParseSwapLayout();
                    if (layout is not null)
                    {
                        layouts.Add(layout);
                    }
                }
                else
                {
                    var ignored = Current.Text;
                    SkipNodeOrToken();
                    _diagnostics.Add($"Ignored unsupported layout child '{ignored}'.");
                }
            }
        }

        private ZellijSwapLayout? ParseSwapLayout()
        {
            Read();
            var properties = ReadProperties();
            var name = ReadStringProperty(properties, "name") ?? $"layout-{++_generatedLayoutCount}";
            if (!properties.ContainsKey("name"))
            {
                _diagnostics.Add($"Generated name '{name}' for swap_tiled_layout without name metadata.");
            }

            if (!TryRead(TokenKind.LeftBrace))
            {
                _diagnostics.Add($"Ignored malformed swap_tiled_layout '{name}' without a block.");
                return null;
            }

            var variants = new List<ZellijLayoutVariant>();
            while (!Current.Is(TokenKind.End) && !TryRead(TokenKind.RightBrace))
            {
                if (Current.IsIdentifier("tab"))
                {
                    var variant = ParseTabVariant(name);
                    if (variant is not null)
                    {
                        variants.Add(variant);
                    }
                }
                else
                {
                    var ignored = Current.Text;
                    SkipNodeOrToken();
                    _diagnostics.Add($"Ignored unsupported node '{ignored}' inside swap_tiled_layout '{name}'.");
                }
            }

            if (variants.Count == 0)
            {
                _diagnostics.Add($"Ignored swap_tiled_layout '{name}' because it has no supported tab variants.");
                return null;
            }

            return new ZellijSwapLayout(name, variants);
        }

        private ZellijLayoutVariant? ParseTabVariant(string layoutName)
        {
            Read();
            var properties = ReadProperties();
            var minPanes = ReadIntProperty(properties, "min_panes");
            var maxPanes = ReadIntProperty(properties, "max_panes");
            var exactPanes = ReadIntProperty(properties, "exact_panes");
            WarnUnsupportedProperties(properties, "tab", "min_panes", "max_panes", "exact_panes");

            if (!TryRead(TokenKind.LeftBrace))
            {
                _diagnostics.Add($"Ignored malformed tab in swap_tiled_layout '{layoutName}' without a block.");
                return null;
            }

            ZellijPaneNode? root = null;
            while (!Current.Is(TokenKind.End) && !TryRead(TokenKind.RightBrace))
            {
                if (Current.IsIdentifier("pane"))
                {
                    var pane = ParsePane();
                    root ??= pane;
                }
                else
                {
                    var ignored = Current.Text;
                    SkipNodeOrToken();
                    _diagnostics.Add($"Ignored unsupported tab child '{ignored}' in swap_tiled_layout '{layoutName}'.");
                }
            }

            if (root is null)
            {
                _diagnostics.Add($"Ignored tab in swap_tiled_layout '{layoutName}' because it has no supported pane root.");
                return null;
            }

            return new ZellijLayoutVariant(minPanes, maxPanes, exactPanes, root);
        }

        private ZellijPaneNode ParsePane()
        {
            Read();
            var properties = ReadProperties();
            var splitDirection = ReadSplitDirection(properties);
            var sizePercent = ReadPercentProperty(properties, "size");
            var name = ReadStringProperty(properties, "name");
            WarnUnsupportedProperties(properties, "pane", "split_direction", "size", "name");

            var children = new List<ZellijPaneNode>();
            var hasChildrenPlaceholder = false;
            if (TryRead(TokenKind.LeftBrace))
            {
                while (!Current.Is(TokenKind.End) && !TryRead(TokenKind.RightBrace))
                {
                    if (Current.IsIdentifier("pane"))
                    {
                        children.Add(ParsePane());
                    }
                    else if (Current.IsIdentifier("children"))
                    {
                        Read();
                        _ = TryRead(TokenKind.Semicolon);
                        hasChildrenPlaceholder = true;
                    }
                    else
                    {
                        var ignored = Current.Text;
                        SkipNodeOrToken();
                        _diagnostics.Add($"Ignored unsupported pane child '{ignored}'.");
                    }
                }
            }

            _ = TryRead(TokenKind.Semicolon);
            return new ZellijPaneNode(splitDirection, sizePercent, name, children, hasChildrenPlaceholder);
        }

        private Dictionary<string, string> ReadProperties()
        {
            var properties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            while (Current.Kind == TokenKind.Identifier && Peek().Is(TokenKind.Equals))
            {
                var name = Read().Text;
                Read();
                if (Current.Kind is TokenKind.String or TokenKind.Identifier or TokenKind.Number)
                {
                    properties[name] = Read().Text;
                }
                else
                {
                    _diagnostics.Add($"Ignored malformed property '{name}' without a scalar value.");
                }
            }

            return properties;
        }

        private void WarnUnsupportedProperties(Dictionary<string, string> properties, string nodeName, params string[] supported)
        {
            foreach (var property in properties.Keys)
            {
                if (!supported.Contains(property, StringComparer.OrdinalIgnoreCase))
                {
                    _diagnostics.Add($"Ignored unsupported {nodeName} property '{property}'.");
                }
            }
        }

        private static string? ReadStringProperty(Dictionary<string, string> properties, string name)
        {
            return properties.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;
        }

        private int? ReadIntProperty(Dictionary<string, string> properties, string name)
        {
            if (!properties.TryGetValue(name, out var value))
            {
                return null;
            }

            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) && number >= 0)
            {
                return number;
            }

            _diagnostics.Add($"Ignored invalid integer value '{value}' for '{name}'.");
            return null;
        }

        private int? ReadPercentProperty(Dictionary<string, string> properties, string name)
        {
            if (!properties.TryGetValue(name, out var value))
            {
                return null;
            }

            var normalized = value.EndsWith('%') ? value[..^1] : value;
            if (int.TryParse(normalized, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) && number is > 0 and <= 100)
            {
                return number;
            }

            _diagnostics.Add($"Ignored invalid percent value '{value}' for '{name}'.");
            return null;
        }

        private ZellijSplitDirection? ReadSplitDirection(Dictionary<string, string> properties)
        {
            if (!properties.TryGetValue("split_direction", out var value))
            {
                return null;
            }

            if (string.Equals(value, "vertical", StringComparison.OrdinalIgnoreCase))
            {
                return ZellijSplitDirection.Vertical;
            }

            if (string.Equals(value, "horizontal", StringComparison.OrdinalIgnoreCase))
            {
                return ZellijSplitDirection.Horizontal;
            }

            _diagnostics.Add($"Ignored unsupported split_direction '{value}'.");
            return null;
        }

        private void SkipNodeOrToken()
        {
            Read();
            while (Current.Kind == TokenKind.Identifier && Peek().Is(TokenKind.Equals))
            {
                Read();
                Read();
                if (Current.Kind is TokenKind.String or TokenKind.Identifier or TokenKind.Number)
                {
                    Read();
                }
            }

            if (!TryRead(TokenKind.LeftBrace))
            {
                _ = TryRead(TokenKind.Semicolon);
                return;
            }

            var depth = 1;
            while (!Current.Is(TokenKind.End) && depth > 0)
            {
                if (TryRead(TokenKind.LeftBrace))
                {
                    depth++;
                }
                else if (TryRead(TokenKind.RightBrace))
                {
                    depth--;
                }
                else
                {
                    Read();
                }
            }
        }

        private Token Current => _tokens[Math.Min(_position, _tokens.Count - 1)];

        private Token Peek()
        {
            return _tokens[Math.Min(_position + 1, _tokens.Count - 1)];
        }

        private Token Read()
        {
            var token = Current;
            if (!token.Is(TokenKind.End))
            {
                _position++;
            }

            return token;
        }

        private bool TryRead(TokenKind kind)
        {
            if (!Current.Is(kind))
            {
                return false;
            }

            Read();
            return true;
        }

        private static List<Token> Tokenize(string text)
        {
            var tokens = new List<Token>();
            for (var i = 0; i < text.Length;)
            {
                var c = text[i];
                if (char.IsWhiteSpace(c))
                {
                    i++;
                    continue;
                }

                if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
                {
                    while (i < text.Length && text[i] != '\n')
                    {
                        i++;
                    }

                    continue;
                }

                if (c == '{')
                {
                    tokens.Add(new Token(TokenKind.LeftBrace, "{"));
                    i++;
                    continue;
                }

                if (c == '}')
                {
                    tokens.Add(new Token(TokenKind.RightBrace, "}"));
                    i++;
                    continue;
                }

                if (c == '=')
                {
                    tokens.Add(new Token(TokenKind.Equals, "="));
                    i++;
                    continue;
                }

                if (c == ';')
                {
                    tokens.Add(new Token(TokenKind.Semicolon, ";"));
                    i++;
                    continue;
                }

                if (c == '"')
                {
                    i++;
                    var start = i;
                    while (i < text.Length && text[i] != '"')
                    {
                        i++;
                    }

                    tokens.Add(new Token(TokenKind.String, text[start..i]));
                    if (i < text.Length)
                    {
                        i++;
                    }

                    continue;
                }

                if (char.IsDigit(c))
                {
                    var start = i;
                    while (i < text.Length && (char.IsDigit(text[i]) || text[i] == '%'))
                    {
                        i++;
                    }

                    tokens.Add(new Token(TokenKind.Number, text[start..i]));
                    continue;
                }

                if (char.IsLetter(c) || c is '_' or '-')
                {
                    var start = i;
                    while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] is '_' or '-' or '.'))
                    {
                        i++;
                    }

                    tokens.Add(new Token(TokenKind.Identifier, text[start..i]));
                    continue;
                }

                i++;
            }

            tokens.Add(new Token(TokenKind.End, string.Empty));
            return tokens;
        }
    }

    private readonly record struct Token(TokenKind Kind, string Text)
    {
        public bool Is(TokenKind kind) => Kind == kind;

        public bool IsIdentifier(string value) => Kind == TokenKind.Identifier && string.Equals(Text, value, StringComparison.OrdinalIgnoreCase);
    }

    private enum TokenKind
    {
        Identifier,
        String,
        Number,
        Equals,
        LeftBrace,
        RightBrace,
        Semicolon,
        End,
    }
}
