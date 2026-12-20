using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.VisualTree;

namespace TurnInlay.Controls;

internal sealed class SelectableRichProseText : SelectableTextBlock
{
    private const double InfiniteMeasureFallbackWidth = 640;
    private const double MinimumWrappedMeasureWidth = 1;
    private const double ClickDragTolerance = 4;
    private const double SourceGapSelectionMarkerWidth = 2;

    private readonly List<OwnerLinkSpan> _ownerLinkSpans = [];
    private readonly List<RichProseVisualGapBoundary> _visualGapBoundaries = [];
    private readonly List<SourceGapBoundary> _sourceGapBoundaries = [];
    private PointerPressedLink? _pressedLink;
    private string? _hoverDisclosureLinkId;
    private bool _hasLogicalPointerCapture;
    private bool _hasLogicalPointerSelection;
    private int _logicalSelectionStart;
    private int _logicalSelectionEnd;
    private bool _updatingSelectionFromLogicalPointer;
    private string _logicalText = string.Empty;
    private int _nativeTextLength;

    public static readonly StyledProperty<IReadOnlyList<TurnInlayTextBlockViewItem>> BlocksProperty =
        AvaloniaProperty.Register<SelectableRichProseText, IReadOnlyList<TurnInlayTextBlockViewItem>>(
            nameof(Blocks),
            Array.Empty<TurnInlayTextBlockViewItem>());

    public static readonly StyledProperty<bool> AreLinksEnabledProperty =
        AvaloniaProperty.Register<SelectableRichProseText, bool>(nameof(AreLinksEnabled), true);

    public IReadOnlyList<TurnInlayTextBlockViewItem> Blocks
    {
        get => GetValue(BlocksProperty);
        set => SetValue(BlocksProperty, value ?? Array.Empty<TurnInlayTextBlockViewItem>());
    }

    public bool AreLinksEnabled
    {
        get => GetValue(AreLinksEnabledProperty);
        set => SetValue(AreLinksEnabledProperty, value);
    }

    public event EventHandler<TurnInlayRichProseLinkRequestedEventArgs>? LinkOpenRequested;

    public event EventHandler<TurnInlayRichProseLinkCopyRequestedEventArgs>? LinkCopyRequested;

    public event EventHandler? LinkContextMenuOpened;

    public SelectableRichProseText()
    {
        CopyingToClipboard += OnCopyingToClipboard;
    }

    protected override Type StyleKeyOverride => typeof(SelectableTextBlock);

    internal bool IsPointOverLink(Point point)
    {
        return TryGetLinkAt(point, out _);
    }

    internal bool IsPointOverSourceGap(Point point)
    {
        return _sourceGapBoundaries.Count > 0
               && TryMapVisualPointToSelection(point, out var mapped)
               && mapped.IsSourceGap;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (TextWrapping != TextWrapping.NoWrap
            && (!double.IsFinite(availableSize.Width) || availableSize.Width < MinimumWrappedMeasureWidth))
        {
            availableSize = new Size(FindFiniteMeasureWidth(), availableSize.Height);
        }

        var desired = base.MeasureOverride(availableSize);
        if (_visualGapBoundaries.Count == 0)
        {
            return desired;
        }

        var visualGapHeight = _visualGapBoundaries.Sum(static boundary => boundary.VisualHeight);
        return new Size(desired.Width, desired.Height + visualGapHeight + ResolvePositiveVisualTextBottomOverhang());
    }

    protected override void RenderTextLayout(DrawingContext context, Point origin)
    {
        if (_visualGapBoundaries.Count == 0 || TextLayout is null)
        {
            base.RenderTextLayout(context, origin);
            return;
        }

        RenderNativeSelectionBackgrounds(context, origin);
        RenderSourceGapSelectionRows(context, origin);

        var lineTops = GetTextLineTops();
        for (var lineIndex = 0; lineIndex < TextLayout.TextLines.Count; lineIndex++)
        {
            var line = TextLayout.TextLines[lineIndex];
            var nativeTop = lineTops[lineIndex];
            var shift = SumVisualGapHeightsBeforeLine(line);
            line.Draw(context, new Point(origin.X, origin.Y + nativeTop + shift));
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == BlocksProperty)
        {
            RebuildInlines();
        }

        else if (change.Property == AreLinksEnabledProperty)
        {
            UpdateLinkDisclosure();
        }

        if ((change.Property == SelectionStartProperty || change.Property == SelectionEndProperty) && !_updatingSelectionFromLogicalPointer)
        {
            _hasLogicalPointerSelection = false;
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        _pressedLink = null;
        if (_visualGapBoundaries.Count == 0)
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && TryGetLinkAt(e.GetPosition(this), out var ownerLink))
            {
                _pressedLink = new PointerPressedLink(ownerLink, e.GetPosition(this), e.KeyModifiers);
            }

            base.OnPointerPressed(e);
            return;
        }

        var point = e.GetPosition(this);
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && TryGetLinkAt(point, out var link))
        {
            _pressedLink = new PointerPressedLink(link, point, e.KeyModifiers);
        }

        var current = e.GetCurrentPoint(this);
        if (current.Properties.IsLeftButtonPressed)
        {
            Focus();
            if (TryMapVisualPointToSelection(point, out var mapped))
            {
                ApplyPointerSelectionPress(mapped, e.ClickCount, e.KeyModifiers);
            }

            _hasLogicalPointerCapture = true;
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }

        if (current.Properties.IsRightButtonPressed && IsPointOverSourceGap(point))
        {
            e.Handled = true;
            return;
        }

        // Right-click/context routing is owned by the transcript tunnel handler and
        // the native context menu path.  The custom source-gap layer handles only
        // left-button selection so actual link and non-link text keep their normal
        // link/message context menus; blank source-gap rows are suppressed there.
        base.OnPointerPressed(e);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (_visualGapBoundaries.Count == 0)
        {
            base.OnPointerMoved(e);
            UpdateLinkHoverDisclosure(e.GetPosition(this));
            return;
        }

        if (_hasLogicalPointerCapture && e.Pointer.Captured == this && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            ClearLinkHoverDisclosure();
            if (TryMapVisualPointToSelection(e.GetPosition(this), out var mapped))
            {
                SetNativeAndLogicalSelection(SelectionStart, mapped.NativeOffset, _logicalSelectionStart, mapped.LogicalOffset);
            }

            e.Handled = true;
            return;
        }

        base.OnPointerMoved(e);
        UpdateLinkHoverDisclosure(e.GetPosition(this));
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        ClearLinkHoverDisclosure();
        base.OnPointerExited(e);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        var pressed = _pressedLink;
        _pressedLink = null;
        if (_visualGapBoundaries.Count == 0)
        {
            base.OnPointerReleased(e);
            RaiseLinkOpenIfRequested(e, pressed);
            return;
        }

        if (_hasLogicalPointerCapture && e.Pointer.Captured == this)
        {
            e.Pointer.Capture(null);
            _hasLogicalPointerCapture = false;
            RaiseLinkOpenIfRequested(e, pressed);
            return;
        }

        _hasLogicalPointerCapture = false;
        if (e.InitialPressMouseButton == MouseButton.Right && IsPointOverSourceGap(e.GetPosition(this)))
        {
            e.Handled = true;
            return;
        }

        base.OnPointerReleased(e);
        RaiseLinkOpenIfRequested(e, pressed);
    }

    private void RaiseLinkOpenIfRequested(PointerReleasedEventArgs e, PointerPressedLink? pressed)
    {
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
            LinkOpenRequested?.Invoke(this, new TurnInlayRichProseLinkRequestedEventArgs(released.Link.Target));
            e.Handled = true;
        }
    }

    private void RebuildInlines()
    {
        var inlines = new InlineCollection();
        _ownerLinkSpans.Clear();
        _visualGapBoundaries.Clear();
        _sourceGapBoundaries.Clear();
        _logicalText = string.Empty;
        _nativeTextLength = 0;
        _hasLogicalPointerSelection = false;

        Text = null;
        var textOffset = 0;
        var logicalOffset = 0;
        for (var index = 0; index < Blocks.Count; index++)
        {
            var block = Blocks[index];
            var separator = index < Blocks.Count - 1 ? "\n" : string.Empty;
            var logicalSeparator = separator;
            if (index < Blocks.Count - 1 && Blocks[index + 1].SourceBlankLineBefore)
            {
                logicalSeparator = "\n\n";
            }

            var line = block.RichLine;
            var contentText = line?.Text ?? (block.IsHeading ? block.Text : block.DisplayText);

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
                logicalOffset += line.Text.Length + logicalSeparator.Length;
                _logicalText += line.Text + logicalSeparator;
                if (index < Blocks.Count - 1)
                {
                    AddVisualGapBoundary(block, Blocks[index + 1], textOffset, logicalOffset);
                }

                continue;
            }

            var text = contentText + separator;
            if (text.Length > 0)
            {
                var run = new Run(text);
                if (block.IsHeading)
                {
                    run.FontWeight = FontWeight.SemiBold;
                    run.FontSize = block.HeadingFontSize;
                }

                inlines.Add(run);
                textOffset += text.Length;
            }

            logicalOffset += contentText.Length + logicalSeparator.Length;
            _logicalText += contentText + logicalSeparator;
            if (index < Blocks.Count - 1)
            {
                AddVisualGapBoundary(block, Blocks[index + 1], textOffset, logicalOffset);
            }
        }

        _nativeTextLength = textOffset;
        Inlines = inlines;
        UpdateLinkDisclosure();
        InvalidateMeasure();
    }

    private async void OnCopyingToClipboard(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (!TryGetLogicalSelectedText(out var text))
        {
            return;
        }

        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null)
        {
            return;
        }

        e.Handled = true;
        await clipboard.SetTextAsync(text).ConfigureAwait(false);
    }

    private bool TryGetLogicalSelectedText(out string text)
    {
        text = string.Empty;
        if (_sourceGapBoundaries.Count == 0 || string.IsNullOrEmpty(_logicalText))
        {
            return false;
        }

        var start = _hasLogicalPointerSelection
            ? _logicalSelectionStart
            : MapNativeOffsetToLogical(Math.Min(SelectionStart, SelectionEnd));
        var end = _hasLogicalPointerSelection
            ? _logicalSelectionEnd
            : MapNativeOffsetToLogical(Math.Max(SelectionStart, SelectionEnd));
        var first = Math.Clamp(Math.Min(start, end), 0, _logicalText.Length);
        var last = Math.Clamp(Math.Max(start, end), 0, _logicalText.Length);
        if (first == last)
        {
            return false;
        }

        text = _logicalText.Substring(first, last - first);
        return true;
    }

    private void ApplyPointerSelectionPress(MappedSelectionPoint mapped, int clickCount, KeyModifiers modifiers)
    {
        if (clickCount >= 3)
        {
            SetNativeAndLogicalSelection(0, _nativeTextLength, 0, _logicalText.Length);
            return;
        }

        if (clickCount == 2 && TryGetLogicalWordRange(mapped.LogicalOffset, out var logicalStart, out var logicalEnd, out var nativeStart, out var nativeEnd))
        {
            SetNativeAndLogicalSelection(nativeStart, nativeEnd, logicalStart, logicalEnd);
            return;
        }

        if (modifiers.HasFlag(KeyModifiers.Shift))
        {
            var nativeAnchor = SelectionStart;
            var logicalAnchor = _hasLogicalPointerSelection
                ? _logicalSelectionStart
                : MapNativeOffsetToLogical(nativeAnchor);
            SetNativeAndLogicalSelection(nativeAnchor, mapped.NativeOffset, logicalAnchor, mapped.LogicalOffset);
            return;
        }

        SetNativeAndLogicalSelection(mapped.NativeOffset, mapped.NativeOffset, mapped.LogicalOffset, mapped.LogicalOffset);
    }

    private void SetNativeAndLogicalSelection(int nativeStart, int nativeEnd, int logicalStart, int logicalEnd)
    {
        _hasLogicalPointerSelection = true;
        _logicalSelectionStart = Math.Clamp(logicalStart, 0, _logicalText.Length);
        _logicalSelectionEnd = Math.Clamp(logicalEnd, 0, _logicalText.Length);
        _updatingSelectionFromLogicalPointer = true;
        try
        {
            SetCurrentValue(SelectionStartProperty, Math.Clamp(nativeStart, 0, _nativeTextLength));
            SetCurrentValue(SelectionEndProperty, Math.Clamp(nativeEnd, 0, _nativeTextLength));
        }
        finally
        {
            _updatingSelectionFromLogicalPointer = false;
        }
    }

    private bool TryGetLogicalWordRange(int logicalOffset, out int logicalStart, out int logicalEnd, out int nativeStart, out int nativeEnd)
    {
        logicalStart = logicalEnd = nativeStart = nativeEnd = 0;
        if (string.IsNullOrEmpty(_logicalText))
        {
            return false;
        }

        var index = Math.Clamp(logicalOffset, 0, Math.Max(0, _logicalText.Length - 1));
        if (char.IsWhiteSpace(_logicalText[index]) && index > 0)
        {
            index--;
        }

        if (char.IsWhiteSpace(_logicalText[index]))
        {
            logicalStart = logicalEnd = logicalOffset;
            nativeStart = nativeEnd = MapLogicalOffsetToNative(logicalOffset);
            return true;
        }

        logicalStart = index;
        while (logicalStart > 0 && !char.IsWhiteSpace(_logicalText[logicalStart - 1]))
        {
            logicalStart--;
        }

        logicalEnd = index + 1;
        while (logicalEnd < _logicalText.Length && !char.IsWhiteSpace(_logicalText[logicalEnd]))
        {
            logicalEnd++;
        }

        nativeStart = MapLogicalOffsetToNative(logicalStart);
        nativeEnd = MapLogicalOffsetToNative(logicalEnd);
        return true;
    }

    private void RenderSourceGapSelectionRows(DrawingContext context, Point origin)
    {
        var selectionBrush = SelectionBrush;
        if (selectionBrush is null || TextLayout is null)
        {
            return;
        }

        foreach (var rect in GetSelectedSourceGapMarkerRects())
        {
            context.FillRectangle(selectionBrush, new Rect(origin.X + rect.X, origin.Y + rect.Y, rect.Width, rect.Height));
        }
    }

    private void RenderNativeSelectionBackgrounds(DrawingContext context, Point origin)
    {
        var selectionBrush = SelectionBrush;
        if (selectionBrush is null)
        {
            return;
        }

        foreach (var rect in GetSelectedNativeTextBackgroundRects())
        {
            context.FillRectangle(selectionBrush, new Rect(origin.X + rect.X, origin.Y + rect.Y, rect.Width, rect.Height));
        }
    }

    internal IReadOnlyList<Rect> GetSelectedSourceGapMarkerRectsForTesting()
    {
        return GetSelectedSourceGapMarkerRects();
    }

    internal IReadOnlyList<Rect> GetSelectedNativeTextBackgroundRectsForTesting()
    {
        return GetSelectedNativeTextBackgroundRects();
    }

    internal IReadOnlyList<double> GetSourceGapVisualHeightsForTesting()
    {
        return _sourceGapBoundaries.Select(static boundary => boundary.VisualHeight).ToArray();
    }

    internal IReadOnlyList<double> GetVisualGapHeightsForTesting()
    {
        return _visualGapBoundaries.Select(static boundary => boundary.VisualHeight).ToArray();
    }

    internal double GetVisualGapShiftBeforeNativeOffsetForTesting(int nativeOffset)
    {
        return _visualGapBoundaries
            .Where(boundary => nativeOffset >= boundary.NativeAfterSeparatorOffset)
            .Sum(static boundary => boundary.VisualHeight);
    }

    internal double GetRequiredVisualTextHeightForTesting()
    {
        return TextLayout is null
            ? 0
            : TextLayout.Height
              + _visualGapBoundaries.Sum(static boundary => boundary.VisualHeight)
              + ResolvePositiveVisualTextBottomOverhang();
    }

    private IReadOnlyList<Rect> GetSelectedSourceGapMarkerRects()
    {
        if (TextLayout is null || !TryGetSelectedLogicalRange(out var first, out var last))
        {
            return Array.Empty<Rect>();
        }

        var rects = new List<Rect>(_sourceGapBoundaries.Count);
        foreach (var boundary in _sourceGapBoundaries)
        {
            if (first <= boundary.LogicalBlankOffset && boundary.LogicalBlankOffset < last
                && TryGetVisualGapTop(boundary.NativeAfterSeparatorOffset, out var visualTop))
            {
                rects.Add(new Rect(Padding.Left, visualTop, SourceGapSelectionMarkerWidth, boundary.VisualHeight));
            }
        }

        return rects;
    }

    private IReadOnlyList<Rect> GetSelectedNativeTextBackgroundRects()
    {
        if (TextLayout is null)
        {
            return Array.Empty<Rect>();
        }

        var start = Math.Clamp(Math.Min(SelectionStart, SelectionEnd), 0, _nativeTextLength);
        var end = Math.Clamp(Math.Max(SelectionStart, SelectionEnd), 0, _nativeTextLength);
        if (start == end)
        {
            return Array.Empty<Rect>();
        }

        var rects = new List<Rect>();
        foreach (var rect in TextLayout.HitTestTextRange(start, end - start).Where(static rect => rect.Width > 0 && rect.Height > 0))
        {
            rects.Add(ShiftNativeSelectionRect(rect));
        }

        return rects;
    }

    private Rect ShiftNativeSelectionRect(Rect rect)
    {
        if (TextLayout is null || _visualGapBoundaries.Count == 0)
        {
            return rect;
        }

        var lineTops = GetTextLineTops();
        for (var lineIndex = 0; lineIndex < TextLayout.TextLines.Count; lineIndex++)
        {
            var lineTop = lineTops[lineIndex];
            var line = TextLayout.TextLines[lineIndex];
            if (rect.Y < lineTop + line.Height || lineIndex == TextLayout.TextLines.Count - 1)
            {
                return rect.WithY(rect.Y + SumVisualGapHeightsBeforeLine(line));
            }
        }

        return rect;
    }

    private bool TryGetSelectedLogicalRange(out int first, out int last)
    {
        var logicalStart = _hasLogicalPointerSelection
            ? _logicalSelectionStart
            : MapNativeOffsetToLogical(Math.Min(SelectionStart, SelectionEnd));
        var logicalEnd = _hasLogicalPointerSelection
            ? _logicalSelectionEnd
            : MapNativeOffsetToLogical(Math.Max(SelectionStart, SelectionEnd));
        first = Math.Min(logicalStart, logicalEnd);
        last = Math.Max(logicalStart, logicalEnd);
        return first != last;
    }

    private bool TryMapVisualPointToSelection(Point visualPoint, out MappedSelectionPoint mapped)
    {
        mapped = default;
        if (TextLayout is null)
        {
            return false;
        }

        var nativeY = visualPoint.Y;
        foreach (var boundary in _visualGapBoundaries)
        {
            if (!TryGetVisualGapTop(boundary.NativeAfterSeparatorOffset, out var visualTop))
            {
                continue;
            }

            if (visualPoint.Y >= visualTop && visualPoint.Y < visualTop + boundary.VisualHeight)
            {
                var logicalOffset = boundary.IsSourceGap
                    ? boundary.LogicalBlankOffset
                    : MapNativeOffsetToLogical(boundary.NativeAfterSeparatorOffset);
                mapped = new MappedSelectionPoint(boundary.NativeAfterSeparatorOffset, logicalOffset, boundary.IsSourceGap, true, new Point(visualPoint.X, nativeY));
                return true;
            }

            if (visualPoint.Y >= visualTop + boundary.VisualHeight)
            {
                nativeY -= boundary.VisualHeight;
            }
        }

        var point = new Point(
            Math.Clamp(visualPoint.X, 0, Math.Max(TextLayout.WidthIncludingTrailingWhitespace, 0)),
            Math.Clamp(nativeY, 0, Math.Max(TextLayout.Height, 0)));
        var hit = TextLayout.HitTestPoint(point);
        var nativeOffset = Math.Clamp(hit.TextPosition, 0, _nativeTextLength);
        mapped = new MappedSelectionPoint(nativeOffset, MapNativeOffsetToLogical(nativeOffset), false, false, point);
        return true;
    }

    private bool TryGetVisualGapTop(int nativeAfterSeparatorOffset, out double visualTop)
    {
        visualTop = 0;
        if (TextLayout is null || TextLayout.TextLines.Count == 0)
        {
            return false;
        }

        var lineTops = GetTextLineTops();
        var lineIndex = GetLineIndexAtOrAfterNativeOffset(nativeAfterSeparatorOffset);
        if (lineIndex < 0)
        {
            return false;
        }

        var previousGapHeight = _visualGapBoundaries
            .TakeWhile(candidate => candidate.NativeAfterSeparatorOffset < nativeAfterSeparatorOffset)
            .Sum(static candidate => candidate.VisualHeight);
        visualTop = lineTops[lineIndex] + previousGapHeight;
        return true;
    }

    private int GetLineIndexAtOrAfterNativeOffset(int nativeOffset)
    {
        if (TextLayout is null)
        {
            return -1;
        }

        for (var index = 0; index < TextLayout.TextLines.Count; index++)
        {
            if (TextLayout.TextLines[index].FirstTextSourceIndex >= nativeOffset)
            {
                return index;
            }
        }

        return TextLayout.TextLines.Count - 1;
    }

    private IReadOnlyList<double> GetTextLineTops()
    {
        if (TextLayout is null)
        {
            return Array.Empty<double>();
        }

        var tops = new double[TextLayout.TextLines.Count];
        var current = 0d;
        for (var index = 0; index < TextLayout.TextLines.Count; index++)
        {
            tops[index] = current;
            current += TextLayout.TextLines[index].Height;
        }

        return tops;
    }

    private double ResolvePositiveVisualTextBottomOverhang()
    {
        if (TextLayout is null || TextLayout.TextLines.Count == 0)
        {
            return 0;
        }

        var visualTextBottom = 0d;
        var lineTops = GetTextLineTops();
        for (var lineIndex = 0; lineIndex < TextLayout.TextLines.Count; lineIndex++)
        {
            var line = TextLayout.TextLines[lineIndex];
            var nativeTop = lineTops[lineIndex];
            var shift = SumVisualGapHeightsBeforeLine(line);
            visualTextBottom = Math.Max(visualTextBottom, nativeTop + shift + line.Height + Math.Max(0, line.OverhangAfter));
        }

        var shiftedLayoutBottom = TextLayout.Height + _visualGapBoundaries.Sum(static boundary => boundary.VisualHeight);
        return Math.Max(0, visualTextBottom - shiftedLayoutBottom);
    }

    private double SumVisualGapHeightsBeforeLine(TextLine line)
    {
        return _visualGapBoundaries
            .Where(boundary => line.FirstTextSourceIndex >= boundary.NativeAfterSeparatorOffset)
            .Sum(static boundary => boundary.VisualHeight);
    }

    private int MapNativeOffsetToLogical(int nativeOffset)
    {
        var clamped = Math.Clamp(nativeOffset, 0, _nativeTextLength);
        return Math.Clamp(clamped + _sourceGapBoundaries.Count(boundary => clamped >= boundary.NativeAfterSeparatorOffset), 0, _logicalText.Length);
    }

    private int MapLogicalOffsetToNative(int logicalOffset)
    {
        var clamped = Math.Clamp(logicalOffset, 0, _logicalText.Length);
        return Math.Clamp(clamped - _sourceGapBoundaries.Count(boundary => clamped > boundary.LogicalBlankOffset), 0, _nativeTextLength);
    }

    private double ResolveSourceGapHeight(TurnInlayTextBlockViewItem previous, TurnInlayTextBlockViewItem next)
    {
        var gap = TurnInlayMarkdownVisualSpacing.ResolveSourceBlankLineGap(previous, next);
        return gap > 0 && double.IsFinite(gap)
            ? gap
            : ResolveFallbackSourceGapHeight();
    }

    private double ResolveNoSourceVisualGapHeight(TurnInlayTextBlockViewItem previous, TurnInlayTextBlockViewItem next)
    {
        var gap = TurnInlayMarkdownVisualSpacing.ResolveAdjacentBlockSpacing(previous, next, hasExplicitSourceBlankLine: false);
        return gap > 0 && double.IsFinite(gap)
            ? gap
            : 0;
    }

    private void AddVisualGapBoundary(TurnInlayTextBlockViewItem previous, TurnInlayTextBlockViewItem next, int nativeAfterSeparatorOffset, int logicalOffset)
    {
        var isSourceGap = next.SourceBlankLineBefore;
        var visualHeight = isSourceGap
            ? ResolveSourceGapHeight(previous, next)
            : ResolveNoSourceVisualGapHeight(previous, next);
        if (visualHeight <= 0 || !double.IsFinite(visualHeight))
        {
            return;
        }

        var logicalBlankOffset = isSourceGap
            ? logicalOffset - 1
            : MapNativeOffsetToLogical(nativeAfterSeparatorOffset);
        _visualGapBoundaries.Add(new RichProseVisualGapBoundary(nativeAfterSeparatorOffset, logicalBlankOffset, visualHeight, isSourceGap));
        if (isSourceGap)
        {
            _sourceGapBoundaries.Add(new SourceGapBoundary(nativeAfterSeparatorOffset, logicalBlankOffset, visualHeight));
        }
    }

    private double ResolveFallbackSourceGapHeight()
    {
        if (LineHeight > 0 && double.IsFinite(LineHeight))
        {
            return Math.Max(1, LineHeight * 0.5);
        }

        var textLineHeight = TextLayout?.TextLines.FirstOrDefault()?.Height ?? 0;
        return textLineHeight > 0 && double.IsFinite(textLineHeight)
            ? textLineHeight
            : Math.Max(1, FontSize * 1.4);
    }

    private static void AddStyledRun(InlineCollection inlines, string text, TurnInlayRichTextSpanStyle style, TurnInlayTextBlockViewItem block)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        var run = new Run(text);
        if (block.IsHeading || style.HasFlag(TurnInlayRichTextSpanStyle.Strong))
        {
            run.FontWeight = FontWeight.SemiBold;
        }

        if (block.IsHeading)
        {
            run.FontSize = block.HeadingFontSize;
        }

        if (style.HasFlag(TurnInlayRichTextSpanStyle.Emphasis))
        {
            run.FontStyle = FontStyle.Italic;
        }

        if (style.HasFlag(TurnInlayRichTextSpanStyle.InlineCode))
        {
            run.FontFamily = new FontFamily("Cascadia Mono,Consolas,monospace");
        }

        if (style.HasFlag(TurnInlayRichTextSpanStyle.Link))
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

    private static TextDecorationCollection? CreateTextDecorations(TurnInlayRichTextSpanStyle style)
    {
        TextDecorationCollection? decorations = null;

        void Add(TextDecorationLocation location)
        {
            decorations ??= new TextDecorationCollection();
            // TextDecoration is dispatcher-owned. Framework static decorations
            // can belong to an earlier application/dispatcher; own ours locally.
            decorations.Add(new TextDecoration { Location = location });
        }

        if (style.HasFlag(TurnInlayRichTextSpanStyle.Link))
        {
            Add(TextDecorationLocation.Underline);
        }

        if (style.HasFlag(TurnInlayRichTextSpanStyle.Strikethrough))
        {
            Add(TextDecorationLocation.Strikethrough);
        }

        return decorations;
    }

    private void UpdateLinkDisclosure()
    {
        if (!AreLinksEnabled || _ownerLinkSpans.Count == 0)
        {
            ClearLinkHoverDisclosure();
            AutomationProperties.SetHelpText(this, null);
            ContextMenu = null;
            return;
        }

        var modifier = RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? "Cmd" : "Ctrl";
        ClearLinkHoverDisclosure();
        var help = $"Markdown link text is selectable. {modifier}+click opens the hovered link; the link context menu can open or copy targets.";
        AutomationProperties.SetHelpText(this, help);
        ContextMenu = CreateLinkContextMenu();
    }

    private void UpdateLinkHoverDisclosure(Point point)
    {
        if (!TryGetLinkAt(point, out var link))
        {
            ClearLinkHoverDisclosure();
            return;
        }

        if (string.Equals(_hoverDisclosureLinkId, link.Link.LinkId, StringComparison.Ordinal))
        {
            return;
        }

        _hoverDisclosureLinkId = link.Link.LinkId;
        var modifier = RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? "Cmd" : "Ctrl";
        ToolTip.SetTip(this, $"{modifier}-click opens this link");
    }

    private void ClearLinkHoverDisclosure()
    {
        if (_hoverDisclosureLinkId is null && ToolTip.GetTip(this) is null)
        {
            return;
        }

        _hoverDisclosureLinkId = null;
        ToolTip.SetIsOpen(this, false);
        ToolTip.SetTip(this, null);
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
            open.Click += (_, _) => LinkOpenRequested?.Invoke(this, new TurnInlayRichProseLinkRequestedEventArgs(link.Target));
            menu.Items.Add(open);

            var copyTarget = new MenuItem { Header = hasOneLink ? "Copy link target" : $"Copy target: {link.LabelText}" };
            ToolTip.SetTip(copyTarget, link.Target.Target);
            copyTarget.Click += (_, _) => LinkCopyRequested?.Invoke(this, new TurnInlayRichProseLinkCopyRequestedEventArgs(link.Target.MessageId, "copy-link-target", link.Target.Target));
            menu.Items.Add(copyTarget);

            var copyText = new MenuItem { Header = hasOneLink ? "Copy link text" : $"Copy text: {link.LabelText}" };
            copyText.Click += (_, _) => LinkCopyRequested?.Invoke(this, new TurnInlayRichProseLinkCopyRequestedEventArgs(link.Target.MessageId, "copy-link-text", link.LabelText));
            menu.Items.Add(copyText);
        }

        return menu;
    }

    private bool TryGetLinkAt(Point point, out OwnerLinkSpan link)
    {
        link = default;
        if (!AreLinksEnabled || _ownerLinkSpans.Count == 0 || TextLayout is null)
        {
            return false;
        }

        var hitPoint = point;
        if (_visualGapBoundaries.Count > 0)
        {
            if (!TryMapVisualPointToSelection(point, out var mapped) || mapped.IsVisualGap)
            {
                return false;
            }

            hitPoint = new Point(point.X, mapped.NativePoint.Y);
        }

        if (!TryFindTextLineAt(hitPoint, out var line) || hitPoint.X < 0 || hitPoint.X > line.Width)
        {
            return false;
        }

        var hit = TextLayout.HitTestPoint(hitPoint);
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

    private readonly record struct OwnerLinkSpan(int Start, int Length, TurnInlayRichTextLinkViewItem Link)
    {
        public bool Contains(int textPosition)
        {
            return Length > 0 && textPosition >= Start && textPosition < Start + Length;
        }
    }

    private readonly record struct RichProseVisualGapBoundary(int NativeAfterSeparatorOffset, int LogicalBlankOffset, double VisualHeight, bool IsSourceGap);

    private readonly record struct SourceGapBoundary(int NativeAfterSeparatorOffset, int LogicalBlankOffset, double VisualHeight);

    private readonly record struct MappedSelectionPoint(int NativeOffset, int LogicalOffset, bool IsSourceGap, bool IsVisualGap, Point NativePoint);

    private sealed record PointerPressedLink(OwnerLinkSpan Link, Point Point, KeyModifiers Modifiers);
}

internal sealed class TurnInlayRichProseLinkRequestedEventArgs : EventArgs
{
    public TurnInlayRichProseLinkRequestedEventArgs(TurnInlayExternalTargetViewItem target)
    {
        Target = target;
    }

    public TurnInlayExternalTargetViewItem Target { get; }
}

internal sealed class TurnInlayRichProseLinkCopyRequestedEventArgs : EventArgs
{
    public TurnInlayRichProseLinkCopyRequestedEventArgs(string messageId, string action, string text)
    {
        MessageId = messageId;
        Action = action;
        Text = text;
    }

    public string MessageId { get; }

    public string Action { get; }

    public string Text { get; }
}
