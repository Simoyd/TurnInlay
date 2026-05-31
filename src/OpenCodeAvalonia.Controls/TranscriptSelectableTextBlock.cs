using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Media.TextFormatting;

namespace OpenCodeAvalonia.Controls;

internal class TranscriptSelectableTextBlock : SelectableTextBlock
{
    private int? _selectionAnchor;

    protected virtual string PointerSelectableText => Text ?? TextFromInlines(Inlines);

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        var point = e.GetCurrentPoint(this);
        if (!point.Properties.IsLeftButtonPressed)
        {
            base.OnPointerPressed(e);
            return;
        }

        Focus();
        var position = GetTextPosition(point.Position);
        _selectionAnchor = position;
        SelectionStart = position;
        SelectionEnd = position;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (_selectionAnchor is not { } anchor || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            base.OnPointerMoved(e);
            return;
        }

        UpdateSelection(anchor, GetTextPosition(e.GetPosition(this)));
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (_selectionAnchor is not { } anchor)
        {
            base.OnPointerReleased(e);
            return;
        }

        UpdateSelection(anchor, GetTextPosition(e.GetPosition(this)));
        _selectionAnchor = null;
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        _selectionAnchor = null;
        base.OnPointerCaptureLost(e);
    }

    internal void BeginPointerSelection(Point point)
    {
        var position = GetTextPosition(point);
        _selectionAnchor = position;
        SelectionStart = position;
        SelectionEnd = position;
    }

    internal void ContinuePointerSelection(Point point)
    {
        if (_selectionAnchor is { } anchor)
        {
            UpdateSelection(anchor, GetTextPosition(point));
        }
    }

    internal void EndPointerSelection(Point point)
    {
        ContinuePointerSelection(point);
        _selectionAnchor = null;
    }

    private void UpdateSelection(int anchor, int position)
    {
        SelectionStart = Math.Min(anchor, position);
        SelectionEnd = Math.Max(anchor, position);
    }

    private int GetTextPosition(Point point)
    {
        var textLength = PointerSelectableText.Length;
        if (textLength == 0)
        {
            return 0;
        }

        var lines = TextLayout?.TextLines;
        if (lines is null || lines.Count == 0)
        {
            return point.X <= 0 ? 0 : textLength;
        }

        var line = FindLine(lines, point.Y);
        var distance = Math.Max(0, point.X - line.Start);
        var hit = line.GetCharacterHitFromDistance(distance);
        var position = hit.FirstCharacterIndex + hit.TrailingLength;
        if (position < line.FirstTextSourceIndex)
        {
            position += line.FirstTextSourceIndex;
        }

        return Math.Clamp(position, 0, textLength);
    }

    private static TextLine FindLine(IReadOnlyList<TextLine> lines, double y)
    {
        var top = 0.0;
        foreach (var line in lines)
        {
            var height = Math.Max(1, line.Height);
            if (y <= top + height)
            {
                return line;
            }

            top += height;
        }

        return lines[^1];
    }

    private static string TextFromInlines(InlineCollection? inlines)
    {
        if (inlines is null || inlines.Count == 0)
        {
            return string.Empty;
        }

        return string.Concat(inlines.Select(inline => inline switch
        {
            Run run => run.Text,
            LineBreak => "\n",
            _ => string.Empty,
        }));
    }
}
