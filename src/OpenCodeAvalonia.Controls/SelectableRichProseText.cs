using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.VisualTree;

namespace OpenCodeAvalonia.Controls;

internal sealed class SelectableRichProseText : SelectableTextBlock
{
    private const double InfiniteMeasureFallbackWidth = 640;
    private const double MinimumWrappedMeasureWidth = 1;
    private const double ClickDragTolerance = 4;

    private readonly List<OwnerLinkSpan> _ownerLinkSpans = [];
    private PointerPressedLink? _pressedLink;

    public static readonly StyledProperty<IReadOnlyList<OpenCodeTextBlockViewItem>> BlocksProperty =
        AvaloniaProperty.Register<SelectableRichProseText, IReadOnlyList<OpenCodeTextBlockViewItem>>(
            nameof(Blocks),
            Array.Empty<OpenCodeTextBlockViewItem>());

    public IReadOnlyList<OpenCodeTextBlockViewItem> Blocks
    {
        get => GetValue(BlocksProperty);
        set => SetValue(BlocksProperty, value ?? Array.Empty<OpenCodeTextBlockViewItem>());
    }

    public event EventHandler<OpenCodeRichProseLinkRequestedEventArgs>? LinkOpenRequested;

    public event EventHandler<OpenCodeRichProseLinkCopyRequestedEventArgs>? LinkCopyRequested;

    public event EventHandler? LinkContextMenuOpened;

    protected override Type StyleKeyOverride => typeof(SelectableTextBlock);

    internal bool IsPointOverLink(Point point)
    {
        return TryGetLinkAt(point, out _);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (TextWrapping != TextWrapping.NoWrap
            && (!double.IsFinite(availableSize.Width) || availableSize.Width < MinimumWrappedMeasureWidth))
        {
            availableSize = new Size(FindFiniteMeasureWidth(), availableSize.Height);
        }

        return base.MeasureOverride(availableSize);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == BlocksProperty)
        {
            RebuildInlines();
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        _pressedLink = null;
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && TryGetLinkAt(e.GetPosition(this), out var link))
        {
            _pressedLink = new PointerPressedLink(link, e.GetPosition(this), e.KeyModifiers);
        }

        base.OnPointerPressed(e);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        var pressed = _pressedLink;
        _pressedLink = null;
        base.OnPointerReleased(e);

        if (pressed is null || e.InitialPressMouseButton != MouseButton.Left || (!IsLinkOpenModifier(e.KeyModifiers) && !IsLinkOpenModifier(pressed.Modifiers)))
        {
            return;
        }

        var releasePoint = e.GetPosition(this);
        if (Distance(pressed.Point, releasePoint) > ClickDragTolerance)
        {
            return;
        }

        if (TryGetLinkAt(releasePoint, out var released)
            && string.Equals(released.Link.LinkId, pressed.Link.Link.LinkId, StringComparison.Ordinal))
        {
            LinkOpenRequested?.Invoke(this, new OpenCodeRichProseLinkRequestedEventArgs(released.Link.Target));
            e.Handled = true;
        }
    }

    private void RebuildInlines()
    {
        var inlines = new InlineCollection();
        _ownerLinkSpans.Clear();

        Text = null;
        var textOffset = 0;
        for (var index = 0; index < Blocks.Count; index++)
        {
            var block = Blocks[index];
            var separator = index < Blocks.Count - 1 ? "\n" : string.Empty;
            var line = block.RichLine;

            if (line is not null)
            {
                for (var spanIndex = 0; spanIndex < line.Spans.Count; spanIndex++)
                {
                    var span = line.Spans[spanIndex];
                    var runText = spanIndex == line.Spans.Count - 1 ? span.Text + separator : span.Text;
                    AddStyledRun(inlines, runText, span.Style, block);
                }

                foreach (var link in line.LinkSpans)
                {
                    _ownerLinkSpans.Add(new OwnerLinkSpan(textOffset + link.TextStart, link.TextLength, link));
                }

                textOffset += line.Text.Length + separator.Length;
                continue;
            }

            var displayText = block.IsHeading ? block.Text : block.DisplayText;
            var text = displayText + separator;
            if (text.Length > 0)
            {
                var run = new Run(text);
                if (block.IsHeading)
                {
                    run.FontWeight = FontWeight.SemiBold;
                }

                inlines.Add(run);
                textOffset += text.Length;
            }
        }

        Inlines = inlines;
        UpdateLinkDisclosure();
    }

    private static void AddStyledRun(InlineCollection inlines, string text, OpenCodeRichTextSpanStyle style, OpenCodeTextBlockViewItem block)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        var run = new Run(text);
        if (block.IsHeading || style.HasFlag(OpenCodeRichTextSpanStyle.Strong))
        {
            run.FontWeight = FontWeight.SemiBold;
        }

        if (style.HasFlag(OpenCodeRichTextSpanStyle.Emphasis))
        {
            run.FontStyle = FontStyle.Italic;
        }

        if (style.HasFlag(OpenCodeRichTextSpanStyle.InlineCode))
        {
            run.FontFamily = new FontFamily("Cascadia Mono,Consolas,monospace");
        }

        if (style.HasFlag(OpenCodeRichTextSpanStyle.Link))
        {
            run.Foreground = Brushes.DodgerBlue;
        }

        var textDecorations = CreateTextDecorations(style);
        if (textDecorations is not null)
        {
            run.TextDecorations = textDecorations;
        }

        inlines.Add(run);
    }

    private static TextDecorationCollection? CreateTextDecorations(OpenCodeRichTextSpanStyle style)
    {
        TextDecorationCollection? decorations = null;

        void Add(TextDecorationCollection source)
        {
            decorations ??= new TextDecorationCollection();
            foreach (var decoration in source)
            {
                decorations.Add(decoration);
            }
        }

        if (style.HasFlag(OpenCodeRichTextSpanStyle.Link))
        {
            Add(Avalonia.Media.TextDecorations.Underline);
        }

        if (style.HasFlag(OpenCodeRichTextSpanStyle.Strikethrough))
        {
            Add(Avalonia.Media.TextDecorations.Strikethrough);
        }

        return decorations;
    }

    private void UpdateLinkDisclosure()
    {
        if (_ownerLinkSpans.Count == 0)
        {
            ToolTip.SetTip(this, null);
            AutomationProperties.SetHelpText(this, null);
            ContextMenu = null;
            return;
        }

        var targets = _ownerLinkSpans
            .Select(static span => span.Link.Target.Target)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var modifier = RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? "Cmd" : "Ctrl";
        var help = $"Markdown link text is selectable. {modifier}+click opens accepted targets: {string.Join(", ", targets)}";
        ToolTip.SetTip(this, help);
        AutomationProperties.SetHelpText(this, help);
        ContextMenu = CreateLinkContextMenu();
    }

    private ContextMenu CreateLinkContextMenu()
    {
        var menu = new ContextMenu();
        menu.Opened += (_, _) => LinkContextMenuOpened?.Invoke(this, EventArgs.Empty);
        foreach (var link in _ownerLinkSpans.Select(static span => span.Link).DistinctBy(static link => (link.Target.Target, link.LabelText)))
        {
            var hasOneLink = _ownerLinkSpans.Count == 1;
            var open = new MenuItem { Header = hasOneLink ? "Open link" : $"Open link: {link.LabelText}" };
            ToolTip.SetTip(open, link.Target.Target);
            open.Click += (_, _) => LinkOpenRequested?.Invoke(this, new OpenCodeRichProseLinkRequestedEventArgs(link.Target));
            menu.Items.Add(open);

            var copyTarget = new MenuItem { Header = hasOneLink ? "Copy link target" : $"Copy target: {link.LabelText}" };
            ToolTip.SetTip(copyTarget, link.Target.Target);
            copyTarget.Click += (_, _) => LinkCopyRequested?.Invoke(this, new OpenCodeRichProseLinkCopyRequestedEventArgs(link.Target.MessageId, "copy-link-target", link.Target.Target));
            menu.Items.Add(copyTarget);

            var copyText = new MenuItem { Header = hasOneLink ? "Copy link text" : $"Copy text: {link.LabelText}" };
            copyText.Click += (_, _) => LinkCopyRequested?.Invoke(this, new OpenCodeRichProseLinkCopyRequestedEventArgs(link.Target.MessageId, "copy-link-text", link.LabelText));
            menu.Items.Add(copyText);
        }

        return menu;
    }

    private bool TryGetLinkAt(Point point, out OwnerLinkSpan link)
    {
        link = default;
        if (_ownerLinkSpans.Count == 0 || TextLayout is null)
        {
            return false;
        }

        if (!TryFindTextLineAt(point, out var line) || point.X < 0 || point.X > line.Width)
        {
            return false;
        }

        var hit = TextLayout.HitTestPoint(point);
        foreach (var candidate in _ownerLinkSpans)
        {
            if (candidate.Contains(hit.TextPosition) || (hit.IsTrailing && candidate.Contains(hit.TextPosition - 1)))
            {
                link = candidate;
                return true;
            }
        }

        return false;
    }

    private bool TryFindTextLineAt(Point point, out TextLine line)
    {
        line = default!;
        if (TextLayout is null || point.Y < 0)
        {
            return false;
        }

        var currentY = 0d;
        foreach (var candidate in TextLayout.TextLines)
        {
            if (point.Y < currentY + candidate.Height)
            {
                line = candidate;
                return true;
            }

            currentY += candidate.Height;
        }

        return false;
    }

    private static bool IsLinkOpenModifier(KeyModifiers modifiers)
    {
        return RuntimeInformation.IsOSPlatform(OSPlatform.OSX)
            ? modifiers.HasFlag(KeyModifiers.Meta)
            : modifiers.HasFlag(KeyModifiers.Control);
    }

    private static double Distance(Point first, Point second)
    {
        var x = first.X - second.X;
        var y = first.Y - second.Y;
        return Math.Sqrt((x * x) + (y * y));
    }

    private double FindFiniteMeasureWidth()
    {
        foreach (var ancestor in this.GetVisualAncestors().OfType<Control>())
        {
            var width = ancestor.Bounds.Width;
            if (double.IsFinite(width) && width >= MinimumWrappedMeasureWidth)
            {
                return width;
            }
        }

        return InfiniteMeasureFallbackWidth;
    }

    private readonly record struct OwnerLinkSpan(int Start, int Length, OpenCodeRichTextLinkViewItem Link)
    {
        public bool Contains(int textPosition)
        {
            return Length > 0 && textPosition >= Start && textPosition < Start + Length;
        }
    }

    private sealed record PointerPressedLink(OwnerLinkSpan Link, Point Point, KeyModifiers Modifiers);
}

internal sealed class OpenCodeRichProseLinkRequestedEventArgs : EventArgs
{
    public OpenCodeRichProseLinkRequestedEventArgs(OpenCodeExternalTargetViewItem target)
    {
        Target = target;
    }

    public OpenCodeExternalTargetViewItem Target { get; }
}

internal sealed class OpenCodeRichProseLinkCopyRequestedEventArgs : EventArgs
{
    public OpenCodeRichProseLinkCopyRequestedEventArgs(string messageId, string action, string text)
    {
        MessageId = messageId;
        Action = action;
        Text = text;
    }

    public string MessageId { get; }

    public string Action { get; }

    public string Text { get; }
}
