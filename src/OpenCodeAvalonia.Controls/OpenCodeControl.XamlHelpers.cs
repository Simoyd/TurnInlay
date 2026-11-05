using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.VisualTree;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

// The approval's auto-sized action row must never consume its entire message column.
// Keep the existing wide alignment; stack these same two slots when their measured
// widths do not fit. This has no screen-width breakpoint or minimum text truncation.
internal sealed class ApprovalResponsePanel : Panel
{
    public static readonly StyledProperty<double> ColumnSpacingProperty =
        AvaloniaProperty.Register<ApprovalResponsePanel, double>(nameof(ColumnSpacing));
    public static readonly StyledProperty<double> RowSpacingProperty =
        AvaloniaProperty.Register<ApprovalResponsePanel, double>(nameof(RowSpacing));
    static ApprovalResponsePanel() => AffectsMeasure<ApprovalResponsePanel>(ColumnSpacingProperty, RowSpacingProperty);
    public double ColumnSpacing { get => GetValue(ColumnSpacingProperty); set => SetValue(ColumnSpacingProperty, value); }
    public double RowSpacing { get => GetValue(RowSpacingProperty); set => SetValue(RowSpacingProperty, value); }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Children.Count != 2) return default;
        foreach (var child in Children) child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        var text = Children[0].DesiredSize;
        var actions = Children[1].DesiredSize;
        var combined = text.Width + ColumnSpacing + actions.Width;
        return combined <= availableSize.Width
            ? new Size(combined, Math.Max(text.Height, actions.Height))
            : new Size(Math.Max(text.Width, actions.Width), text.Height + RowSpacing + actions.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Children.Count != 2) return finalSize;
        var text = Children[0].DesiredSize;
        var actions = Children[1].DesiredSize;
        if (text.Width + ColumnSpacing + actions.Width <= finalSize.Width)
        {
            Children[0].Arrange(new Rect(0, 0, Math.Max(0, finalSize.Width - actions.Width - ColumnSpacing), finalSize.Height));
            Children[1].Arrange(new Rect(Math.Max(0, finalSize.Width - actions.Width), (finalSize.Height - actions.Height) / 2, actions.Width, actions.Height));
        }
        else
        {
            Children[0].Arrange(new Rect(0, 0, finalSize.Width, text.Height));
            Children[1].Arrange(new Rect(Math.Max(0, finalSize.Width - actions.Width), text.Height + RowSpacing, Math.Min(finalSize.Width, actions.Width), actions.Height));
        }
        return finalSize;
    }
}

internal sealed class MessageSideActionPanel : Panel
{
    public static readonly StyledProperty<double> ActionGapProperty =
        AvaloniaProperty.Register<MessageSideActionPanel, double>(nameof(ActionGap), 4);

    public static readonly StyledProperty<HorizontalAlignment> ContentHorizontalAlignmentProperty =
        AvaloniaProperty.Register<MessageSideActionPanel, HorizontalAlignment>(nameof(ContentHorizontalAlignment), HorizontalAlignment.Left);

    private ScrollViewer? _viewportScrollViewer;

    public double ActionGap
    {
        get => GetValue(ActionGapProperty);
        set => SetValue(ActionGapProperty, value);
    }

    public HorizontalAlignment ContentHorizontalAlignment
    {
        get => GetValue(ContentHorizontalAlignmentProperty);
        set => SetValue(ContentHorizontalAlignmentProperty, value);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        AttachViewportScrollViewer();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        DetachViewportScrollViewer();
        base.OnDetachedFromVisualTree(e);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var content = Children.Count > 0 ? Children[0] : null;
        var actions = Children.Count > 1 ? Children[1] : null;
        var actionsVisible = actions?.IsVisible == true;

        var actionSize = default(Size);
        if (actionsVisible)
        {
            actions!.Measure(availableSize);
            actionSize = actions.DesiredSize;
        }

        var gap = actionsVisible ? ActionGap : 0;
        var contentAvailableWidth = double.IsInfinity(availableSize.Width)
            ? availableSize.Width
            : Math.Max(0, availableSize.Width - actionSize.Width - gap);

        content?.Measure(new Size(contentAvailableWidth, availableSize.Height));
        var contentSize = content?.DesiredSize ?? default;
        var desiredWidth = contentSize.Width + (actionsVisible ? gap + actionSize.Width : 0);
        var desiredHeight = Math.Max(contentSize.Height, actionSize.Height);

        if (!double.IsInfinity(availableSize.Width))
        {
            desiredWidth = Math.Min(desiredWidth, availableSize.Width);
        }

        return new Size(desiredWidth, desiredHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var content = Children.Count > 0 ? Children[0] : null;
        var actions = Children.Count > 1 ? Children[1] : null;
        var actionsVisible = actions?.IsVisible == true;
        var actionWidth = actionsVisible ? actions!.DesiredSize.Width : 0;
        var gap = actionsVisible ? ActionGap : 0;
        var contentWidth = Math.Min(content?.DesiredSize.Width ?? 0, Math.Max(0, finalSize.Width - actionWidth - gap));
        var totalWidth = contentWidth + (actionsVisible ? gap + actionWidth : 0);
        var startX = ContentHorizontalAlignment switch
        {
            HorizontalAlignment.Right => Math.Max(0, finalSize.Width - totalWidth),
            HorizontalAlignment.Center => Math.Max(0, (finalSize.Width - totalWidth) / 2),
            HorizontalAlignment.Stretch => 0,
            _ => 0,
        };

        if (ContentHorizontalAlignment == HorizontalAlignment.Stretch)
        {
            contentWidth = Math.Max(0, finalSize.Width - actionWidth - gap);
        }

        content?.Arrange(new Rect(startX, 0, contentWidth, finalSize.Height));
        if (actionsVisible)
        {
            var actionControl = actions!;
            var actionY = ResolveActionY(actionControl, content, finalSize);
            actionControl.Arrange(new Rect(startX + contentWidth + gap, actionY, actionWidth, actionControl.DesiredSize.Height));
        }

        return finalSize;
    }

    private void AttachViewportScrollViewer()
    {
        var scrollViewer = this.GetVisualAncestors().OfType<ScrollViewer>().FirstOrDefault();
        if (ReferenceEquals(_viewportScrollViewer, scrollViewer))
        {
            return;
        }

        DetachViewportScrollViewer();
        if (scrollViewer is null)
        {
            return;
        }

        _viewportScrollViewer = scrollViewer;
        _viewportScrollViewer.ScrollChanged += OnViewportScrollChanged;
        _viewportScrollViewer.SizeChanged += OnViewportSizeChanged;
        InvalidateArrange();
    }

    private void DetachViewportScrollViewer()
    {
        if (_viewportScrollViewer is null)
        {
            return;
        }

        _viewportScrollViewer.ScrollChanged -= OnViewportScrollChanged;
        _viewportScrollViewer.SizeChanged -= OnViewportSizeChanged;
        _viewportScrollViewer = null;
    }

    private double ResolveActionY(Control actions, Control? content, Size finalSize)
    {
        var contentHeight = Math.Min(finalSize.Height, content?.DesiredSize.Height ?? finalSize.Height);
        var actionHeight = actions.DesiredSize.Height;
        var naturalY = Math.Max(0, contentHeight - actionHeight);
        var scrollViewer = _viewportScrollViewer;
        if (scrollViewer is null)
        {
            return naturalY;
        }

        var viewportHeight = scrollViewer.Viewport.Height;
        if (viewportHeight <= 0 || double.IsInfinity(viewportHeight) || double.IsNaN(viewportHeight))
        {
            return naturalY;
        }

        var viewportBottom = scrollViewer.TranslatePoint(new Point(0, viewportHeight), this);
        if (viewportBottom is null)
        {
            return naturalY;
        }

        return Math.Clamp(viewportBottom.Value.Y - actionHeight, 0, naturalY);
    }

    private void OnViewportScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        InvalidateArrange();
    }

    private void OnViewportSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        InvalidateArrange();
    }
}

internal sealed class HeaderIdentityPanel : Panel
{
    public static readonly StyledProperty<double> GapProperty =
        AvaloniaProperty.Register<HeaderIdentityPanel, double>(nameof(Gap), 4);

    public double Gap
    {
        get => GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var status = Children.Count > 0 ? Children[0] : null;
        var title = Children.Count > 1 ? Children[1] : null;
        var action = Children.Count > 2 ? Children[2] : null;
        var infinite = new Size(double.PositiveInfinity, availableSize.Height);

        MeasureIfVisible(status, infinite);
        MeasureIfVisible(action, infinite);

        var fixedWidth = GetVisibleWidth(status) + GetVisibleWidth(action) + GetVisibleGap(status, title) + GetVisibleGap(title, action);
        var titleWidth = double.IsInfinity(availableSize.Width)
            ? double.PositiveInfinity
            : Math.Max(0, availableSize.Width - fixedWidth);
        MeasureIfVisible(title, new Size(titleWidth, availableSize.Height));

        var desiredWidth = fixedWidth + GetVisibleWidth(title);
        if (!double.IsInfinity(availableSize.Width))
        {
            desiredWidth = Math.Min(desiredWidth, availableSize.Width);
        }

        return new Size(desiredWidth, Math.Max(GetVisibleHeight(status), Math.Max(GetVisibleHeight(title), GetVisibleHeight(action))));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var status = Children.Count > 0 ? Children[0] : null;
        var title = Children.Count > 1 ? Children[1] : null;
        var action = Children.Count > 2 ? Children[2] : null;
        var x = 0d;

        if (IsVisibleLayoutChild(status))
        {
            var size = status!.DesiredSize;
            status.Arrange(new Rect(x, CenterY(finalSize.Height, size.Height), size.Width, size.Height));
            x += size.Width + GetVisibleGap(status, title);
        }

        var actionWidth = GetVisibleWidth(action);
        var menuGap = GetVisibleGap(title, action);
        if (IsVisibleLayoutChild(title))
        {
            var availableTitleWidth = Math.Max(0, finalSize.Width - x - menuGap - actionWidth);
            var titleWidth = Math.Min(title!.DesiredSize.Width, availableTitleWidth);
            title.Arrange(new Rect(x, CenterY(finalSize.Height, title.DesiredSize.Height), titleWidth, title.DesiredSize.Height));
            x += titleWidth + menuGap;
        }

        if (IsVisibleLayoutChild(action))
        {
            var size = action!.DesiredSize;
            action.Arrange(new Rect(Math.Min(x, Math.Max(0, finalSize.Width - size.Width)), CenterY(finalSize.Height, size.Height), size.Width, size.Height));
        }

        return finalSize;
    }

    private double GetVisibleGap(Control? left, Control? right)
    {
        return IsVisibleLayoutChild(left) && IsVisibleLayoutChild(right) ? Gap : 0;
    }

    private static void MeasureIfVisible(Control? control, Size availableSize)
    {
        if (IsVisibleLayoutChild(control))
        {
            control!.Measure(availableSize);
        }
    }

    private static double GetVisibleWidth(Control? control)
    {
        return IsVisibleLayoutChild(control) ? control!.DesiredSize.Width : 0;
    }

    private static double GetVisibleHeight(Control? control)
    {
        return IsVisibleLayoutChild(control) ? control!.DesiredSize.Height : 0;
    }

    private static bool IsVisibleLayoutChild(Control? control)
    {
        return control?.IsVisible == true;
    }

    private static double CenterY(double height, double childHeight)
    {
        return Math.Max(0, (height - childHeight) / 2);
    }
}

internal sealed class ComposerPromptLayoutPanel : Panel
{
    public static readonly StyledProperty<double> RowSpacingProperty =
        AvaloniaProperty.Register<ComposerPromptLayoutPanel, double>(nameof(RowSpacing), 8);

    public static readonly StyledProperty<double> ColumnSpacingProperty =
        AvaloniaProperty.Register<ComposerPromptLayoutPanel, double>(nameof(ColumnSpacing), 8);

    public static readonly StyledProperty<double> PrimaryRailSpacingProperty =
        AvaloniaProperty.Register<ComposerPromptLayoutPanel, double>(nameof(PrimaryRailSpacing), 6);

    private bool _isCompact;

    public double RowSpacing
    {
        get => GetValue(RowSpacingProperty);
        set => SetValue(RowSpacingProperty, value);
    }

    public double ColumnSpacing
    {
        get => GetValue(ColumnSpacingProperty);
        set => SetValue(ColumnSpacingProperty, value);
    }

    public double PrimaryRailSpacing
    {
        get => GetValue(PrimaryRailSpacingProperty);
        set => SetValue(PrimaryRailSpacingProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var slots = GetSlots();
        var availableWidth = double.IsInfinity(availableSize.Width) ? double.PositiveInfinity : Math.Max(0, availableSize.Width);
        var infinite = new Size(double.PositiveInfinity, double.PositiveInfinity);

        MeasureIfVisible(slots.Attach, infinite);
        MeasureIfVisible(slots.Agent, infinite);
        MeasureIfVisible(slots.RunTarget, infinite);
        MeasureIfVisible(slots.Submit, infinite);
        MeasureIfVisible(slots.Cancel, infinite);

        var promptVisible = IsVisibleLayoutChild(slots.Prompt);
        var rowVisible = AnyVisible(slots.Attach, slots.Agent, slots.RunTarget, slots.Cancel, slots.Submit);
        var compact = promptVisible && ShouldUseCompactLayout(slots, availableWidth);
        _isCompact = compact;
        ApplyTabOrder(slots, compact);

        if (promptVisible)
        {
            var promptWidth = compact
                ? Math.Max(0, availableWidth - GetPrimaryRailWidth(slots) - ColumnSpacing)
                : availableWidth;
            MeasureIfVisible(slots.Prompt, new Size(promptWidth, double.PositiveInfinity));
        }

        var desiredHeight = 0d;
        var desiredWidth = 0d;
        if (!promptVisible)
        {
            desiredWidth = GetWideRowWidth(slots);
            desiredHeight = rowVisible ? GetWideRowHeight(slots, availableWidth) : 0;
        }
        else if (compact)
        {
            var promptHeight = Math.Max(slots.Prompt!.DesiredSize.Height, GetPrimaryRailHeight(slots));
            var secondaryRowHeight = GetSecondaryRowHeight(slots, availableWidth);
            desiredWidth = slots.Prompt.DesiredSize.Width + ColumnSpacing + GetPrimaryRailWidth(slots);
            desiredHeight = promptHeight + (secondaryRowHeight > 0 ? RowSpacing + secondaryRowHeight : 0);
        }
        else
        {
            var rowHeight = GetWideRowHeight(slots, availableWidth);
            desiredWidth = Math.Max(slots.Prompt!.DesiredSize.Width, GetWideRowWidth(slots));
            desiredHeight = slots.Prompt.DesiredSize.Height + (rowHeight > 0 ? RowSpacing + rowHeight : 0);
        }

        if (!double.IsInfinity(availableWidth))
        {
            desiredWidth = Math.Min(desiredWidth, availableWidth);
        }

        return new Size(desiredWidth, desiredHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var slots = GetSlots();
        if (!IsVisibleLayoutChild(slots.Prompt))
        {
            ArrangeWideRow(slots, 0, finalSize.Width);
            return finalSize;
        }

        if (_isCompact)
        {
            var railWidth = GetPrimaryRailWidth(slots);
            var promptWidth = Math.Max(0, finalSize.Width - railWidth - ColumnSpacing);
            var promptHeight = Math.Max(slots.Prompt!.DesiredSize.Height, GetPrimaryRailHeight(slots));
            slots.Prompt.Arrange(new Rect(0, 0, promptWidth, promptHeight));
            ArrangePrimaryRail(slots, promptWidth + ColumnSpacing, promptHeight, railWidth);

            var rowHeight = GetMaxHeight(slots.Attach, slots.Agent, slots.RunTarget);
            if (rowHeight > 0)
            {
                ArrangeSecondaryRow(slots, promptHeight + RowSpacing, finalSize.Width);
            }
        }
        else
        {
            var promptHeight = slots.Prompt!.DesiredSize.Height;
            slots.Prompt.Arrange(new Rect(0, 0, finalSize.Width, promptHeight));
            var rowHeight = GetMaxHeight(slots.Attach, slots.Agent, slots.RunTarget, slots.Cancel, slots.Submit);
            if (rowHeight > 0)
            {
                ArrangeWideRow(slots, promptHeight + RowSpacing, finalSize.Width);
            }
        }

        return finalSize;
    }

    private bool ShouldUseCompactLayout(ComposerSlots slots, double availableWidth)
    {
        if (double.IsInfinity(availableWidth))
        {
            return false;
        }

        return GetWideRowWidth(slots) > availableWidth;
    }

    private double GetWideRowWidth(ComposerSlots slots)
    {
        var leftWidth = IsVisibleLayoutChild(slots.Attach) ? slots.Attach!.DesiredSize.Width : 0;
        var rightWidth = SumHorizontal(slots.Agent, slots.RunTarget, slots.Cancel, slots.Submit);
        if (leftWidth > 0 && rightWidth > 0)
        {
            return leftWidth + ColumnSpacing + rightWidth;
        }

        return leftWidth + rightWidth;
    }

    private double GetPrimaryRailWidth(ComposerSlots slots)
    {
        return Math.Max(GetVisibleWidth(slots.Submit), GetVisibleWidth(slots.Cancel));
    }

    private double GetPrimaryRailHeight(ComposerSlots slots)
    {
        var submitHeight = GetVisibleHeight(slots.Submit);
        var cancelHeight = GetVisibleHeight(slots.Cancel);
        if (submitHeight > 0 && cancelHeight > 0)
        {
            return submitHeight + PrimaryRailSpacing + cancelHeight;
        }

        return submitHeight + cancelHeight;
    }

    private void ArrangeWideRow(ComposerSlots slots, double y, double width)
    {
        var attach = slots.Attach;
        var rightControls = VisibleControls(slots.Agent, slots.RunTarget, slots.Cancel, slots.Submit).ToArray();
        ArrangeSplitAwareRow(attach, rightControls, y, width);
    }

    private void ArrangeSecondaryRow(ComposerSlots slots, double y, double width)
    {
        var layout = GetCompactSecondaryLayout(slots, width);

        if (layout.AttachVisible)
        {
            ArrangeCentered(slots.Attach!, 0, y, layout.AttachWidth, layout.FirstRowHeight);
        }

        if (layout.Selectors.Length == 0)
        {
            return;
        }

        if (layout.SelectorsFitHorizontally)
        {
            var selectorX = layout.RightColumnX + Math.Max(0, layout.RightColumnWidth - layout.SelectorWidth);
            ArrangeHorizontal(layout.Selectors, selectorX, y, layout.FirstRowHeight);
            return;
        }

        ArrangeCompactSelectorColumn(layout.Selectors, y, layout.RightColumnX, layout.RightColumnWidth);
    }

    private void ArrangeSplitAwareRow(Control? leftControl, IReadOnlyList<Control> rightControls, double y, double width)
    {
        var leftVisible = IsVisibleLayoutChild(leftControl);
        var leftWidth = leftVisible ? leftControl!.DesiredSize.Width : 0;
        var leftHeight = leftVisible ? leftControl!.DesiredSize.Height : 0;
        var rightWidth = SumHorizontal(rightControls);
        var rightHeight = GetWrappedControlsHeight(rightControls, width);

        if (ShouldSplitActionRow(leftWidth, rightWidth, width))
        {
            ArrangeCentered(leftControl!, 0, y, leftWidth, leftHeight);
            ArrangeHorizontalWrapped(rightControls, y + leftHeight + RowSpacing, width);
            return;
        }

        var rowHeight = Math.Max(leftHeight, rightHeight);
        if (leftVisible)
        {
            ArrangeCentered(leftControl!, 0, y, leftWidth, rowHeight);
        }

        if (ShouldWrapControls(rightWidth, width))
        {
            ArrangeHorizontalWrapped(rightControls, y, width);
        }
        else
        {
            var x = Math.Max(0, width - rightWidth);
            ArrangeHorizontal(rightControls, x, y, rowHeight);
        }
    }

    private double GetWideRowHeight(ComposerSlots slots, double width)
    {
        var rightControls = VisibleControls(slots.Agent, slots.RunTarget, slots.Cancel, slots.Submit).ToArray();
        return GetSplitAwareRowHeight(slots.Attach, rightControls, width);
    }

    private double GetSecondaryRowHeight(ComposerSlots slots, double width)
    {
        var layout = GetCompactSecondaryLayout(slots, width);
        return Math.Max(layout.AttachHeight, layout.SelectorColumnHeight);
    }

    private CompactSecondaryLayout GetCompactSecondaryLayout(ComposerSlots slots, double width)
    {
        var selectors = VisibleControls(slots.Agent, slots.RunTarget).ToArray();
        var selectorWidth = SumHorizontal(selectors);
        var attachVisible = IsVisibleLayoutChild(slots.Attach);
        var attachWidth = GetVisibleWidth(slots.Attach);
        var attachHeight = GetVisibleHeight(slots.Attach);
        var columnSpacing = attachVisible && selectors.Length > 0 ? ColumnSpacing : 0;
        var rightColumnX = attachVisible ? attachWidth + columnSpacing : 0;
        var rightColumnWidth = double.IsInfinity(width)
            ? double.PositiveInfinity
            : Math.Max(0, Math.Max(0, width) - rightColumnX);
        var selectorsFitHorizontally = selectors.Length > 0 && !ShouldWrapControls(selectorWidth, rightColumnWidth);
        var selectorColumnHeight = selectorsFitHorizontally
            ? GetMaxHeight(selectors)
            : GetWrappedControlsHeight(selectors, rightColumnWidth);
        var firstSelectorRowHeight = selectors.Length == 0 ? 0 : selectors[0].DesiredSize.Height;
        var firstRowHeight = Math.Max(attachHeight, selectorsFitHorizontally ? selectorColumnHeight : firstSelectorRowHeight);

        return new CompactSecondaryLayout(
            selectors,
            attachVisible,
            attachWidth,
            attachHeight,
            selectorWidth,
            rightColumnX,
            rightColumnWidth,
            selectorColumnHeight,
            firstRowHeight,
            selectorsFitHorizontally);
    }

    private void ArrangeCompactSelectorColumn(IReadOnlyList<Control> controls, double y, double x, double width)
    {
        foreach (var control in controls)
        {
            var controlWidth = double.IsInfinity(width)
                ? control.DesiredSize.Width
                : Math.Min(control.DesiredSize.Width, Math.Max(0, width));
            var controlX = x + Math.Max(0, width - controlWidth);
            control.Arrange(new Rect(controlX, y, controlWidth, control.DesiredSize.Height));
            y += control.DesiredSize.Height + RowSpacing;
        }
    }

    private double GetSplitAwareRowHeight(Control? leftControl, IReadOnlyList<Control> rightControls, double width)
    {
        var leftWidth = GetVisibleWidth(leftControl);
        var leftHeight = GetVisibleHeight(leftControl);
        var rightWidth = SumHorizontal(rightControls);
        var rightHeight = GetWrappedControlsHeight(rightControls, width);

        if (ShouldSplitActionRow(leftWidth, rightWidth, width))
        {
            return leftHeight + RowSpacing + rightHeight;
        }

        return Math.Max(leftHeight, rightHeight);
    }

    private bool ShouldSplitActionRow(double leftWidth, double rightWidth, double width)
    {
        return leftWidth > 0
            && rightWidth > 0
            && !double.IsInfinity(width)
            && leftWidth + ColumnSpacing + rightWidth > Math.Max(0, width);
    }

    private static bool ShouldWrapControls(double controlsWidth, double width)
    {
        return controlsWidth > 0
            && !double.IsInfinity(width)
            && controlsWidth > Math.Max(0, width);
    }

    private void ArrangePrimaryRail(ComposerSlots slots, double x, double promptHeight, double railWidth)
    {
        var railHeight = GetPrimaryRailHeight(slots);
        var y = Math.Max(0, promptHeight - railHeight);
        if (IsVisibleLayoutChild(slots.Submit))
        {
            slots.Submit!.Arrange(new Rect(x, y, railWidth, slots.Submit.DesiredSize.Height));
            y += slots.Submit.DesiredSize.Height + (IsVisibleLayoutChild(slots.Cancel) ? PrimaryRailSpacing : 0);
        }

        if (IsVisibleLayoutChild(slots.Cancel))
        {
            slots.Cancel!.Arrange(new Rect(x, y, railWidth, slots.Cancel.DesiredSize.Height));
        }
    }

    private void ArrangeHorizontal(IReadOnlyList<Control> controls, double x, double y, double rowHeight)
    {
        foreach (var control in controls)
        {
            ArrangeCentered(control, x, y, control.DesiredSize.Width, rowHeight);
            x += control.DesiredSize.Width + ColumnSpacing;
        }
    }

    private void ArrangeHorizontalWrapped(IReadOnlyList<Control> controls, double y, double width)
    {
        ArrangeHorizontalWrapped(controls, y, width, alignRight: true);
    }

    private void ArrangeHorizontalWrapped(IReadOnlyList<Control> controls, double y, double width, bool alignRight)
    {
        var rowControls = new List<Control>();
        var rowWidth = 0d;
        var rowHeight = 0d;

        foreach (var control in controls)
        {
            var spacing = rowControls.Count > 0 ? ColumnSpacing : 0;
            if (rowControls.Count > 0 && rowWidth + spacing + control.DesiredSize.Width > width)
            {
                ArrangeWrappedRow(rowControls, rowWidth, y, width, rowHeight, alignRight);
                y += rowHeight + RowSpacing;
                rowControls.Clear();
                rowWidth = 0;
                rowHeight = 0;
                spacing = 0;
            }

            rowControls.Add(control);
            rowWidth += spacing + control.DesiredSize.Width;
            rowHeight = Math.Max(rowHeight, control.DesiredSize.Height);
        }

        if (rowControls.Count > 0)
        {
            ArrangeWrappedRow(rowControls, rowWidth, y, width, rowHeight, alignRight);
        }
    }

    private void ArrangeWrappedRow(IReadOnlyList<Control> controls, double rowWidth, double y, double width, double rowHeight, bool alignRight)
    {
        var x = alignRight ? Math.Max(0, width - rowWidth) : 0;
        foreach (var control in controls)
        {
            var controlWidth = double.IsInfinity(width)
                ? control.DesiredSize.Width
                : Math.Min(control.DesiredSize.Width, Math.Max(0, width - x));
            ArrangeCentered(control, x, y, controlWidth, rowHeight);
            x += controlWidth + ColumnSpacing;
        }
    }

    private static void ArrangeCentered(Control control, double x, double y, double width, double rowHeight)
    {
        var top = y + Math.Max(0, (rowHeight - control.DesiredSize.Height) / 2);
        control.Arrange(new Rect(x, top, width, control.DesiredSize.Height));
    }

    private void ApplyTabOrder(ComposerSlots slots, bool compact)
    {
        if (compact)
        {
            SetTabIndex(slots.Prompt, 0);
            SetTabIndex(slots.Submit, 1);
            SetTabIndex(slots.Cancel, 2);
            SetTabIndex(slots.Attach, 3);
            SetTabIndex(slots.Agent, 4);
            SetTabIndex(slots.RunTarget, 5);
            return;
        }

        SetTabIndex(slots.Prompt, 0);
        SetTabIndex(slots.Attach, 1);
        SetTabIndex(slots.Agent, 2);
        SetTabIndex(slots.RunTarget, 3);
        SetTabIndex(slots.Cancel, 4);
        SetTabIndex(slots.Submit, 5);
    }

    private static void SetTabIndex(Control? control, int tabIndex)
    {
        if (control is not null)
        {
            control.TabIndex = tabIndex;
        }
    }

    private double SumHorizontal(params Control?[] controls)
    {
        return SumHorizontal((IReadOnlyList<Control>)VisibleControls(controls).ToArray());
    }

    private double SumHorizontal(IReadOnlyList<Control> controls)
    {
        var width = controls.Sum(control => control.DesiredSize.Width);
        if (controls.Count > 1)
        {
            width += ColumnSpacing * (controls.Count - 1);
        }

        return width;
    }

    private double GetWrappedControlsHeight(IReadOnlyList<Control> controls, double width)
    {
        var totalHeight = 0d;
        var rowWidth = 0d;
        var rowHeight = 0d;

        foreach (var control in controls)
        {
            var spacing = rowWidth > 0 ? ColumnSpacing : 0;
            if (rowWidth > 0 && !double.IsInfinity(width) && rowWidth + spacing + control.DesiredSize.Width > Math.Max(0, width))
            {
                totalHeight += rowHeight + RowSpacing;
                rowWidth = 0;
                rowHeight = 0;
                spacing = 0;
            }

            rowWidth += spacing + control.DesiredSize.Width;
            rowHeight = Math.Max(rowHeight, control.DesiredSize.Height);
        }

        return totalHeight + rowHeight;
    }

    private static IEnumerable<Control> VisibleControls(params Control?[] controls)
    {
        return controls.Where(IsVisibleLayoutChild).Cast<Control>();
    }

    private static bool AnyVisible(params Control?[] controls)
    {
        return controls.Any(IsVisibleLayoutChild);
    }

    private static double GetMaxHeight(params Control?[] controls)
    {
        return controls.Where(IsVisibleLayoutChild).Select(control => control!.DesiredSize.Height).DefaultIfEmpty(0).Max();
    }

    private static double GetMaxHeight(IReadOnlyList<Control> controls)
    {
        return controls.Select(control => control.DesiredSize.Height).DefaultIfEmpty(0).Max();
    }

    private static double GetVisibleWidth(Control? control)
    {
        return IsVisibleLayoutChild(control) ? control!.DesiredSize.Width : 0;
    }

    private static double GetVisibleHeight(Control? control)
    {
        return IsVisibleLayoutChild(control) ? control!.DesiredSize.Height : 0;
    }

    private static void MeasureIfVisible(Control? control, Size size)
    {
        if (IsVisibleLayoutChild(control))
        {
            control!.Measure(size);
        }
    }

    private static bool IsVisibleLayoutChild(Control? control)
    {
        return control?.IsVisible == true;
    }

    private ComposerSlots GetSlots()
    {
        return new ComposerSlots(
            FindChild<TextBox>("ComposerTextBox"),
            FindChild<Button>("AttachButton"),
            FindChild<ComboBox>("AgentPicker"),
            FindChild<Button>("RunTargetButton"),
            FindChild<Button>("SubmitButton"),
            FindChild<Button>("CancelButton"));
    }

    private T? FindChild<T>(string name)
        where T : Control
    {
        return Children.OfType<T>().FirstOrDefault(child => string.Equals(child.Name, name, StringComparison.Ordinal));
    }

    private readonly record struct ComposerSlots(TextBox? Prompt, Button? Attach, ComboBox? Agent, Button? RunTarget, Button? Submit, Button? Cancel);

    private readonly record struct CompactSecondaryLayout(
        Control[] Selectors,
        bool AttachVisible,
        double AttachWidth,
        double AttachHeight,
        double SelectorWidth,
        double RightColumnX,
        double RightColumnWidth,
        double SelectorColumnHeight,
        double FirstRowHeight,
        bool SelectorsFitHorizontally);
}

internal sealed class MessageHorizontalAlignmentConverter : Avalonia.Data.Converters.IValueConverter
{
    public static MessageHorizontalAlignmentConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return IsUserRole(value) ? HorizontalAlignment.Right : HorizontalAlignment.Left;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }

    internal static bool IsUserRole(object? value)
    {
        return value is string role && string.Equals(role, nameof(OpenCodeMessageRole.User), StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsToolRole(object? value)
    {
        return value is string role && string.Equals(role, "Tool", StringComparison.OrdinalIgnoreCase);
    }
}

internal sealed class MessageRoleForegroundConverter : Avalonia.Data.Converters.IValueConverter
{
    public static MessageRoleForegroundConverter Instance { get; } = new();

    private static readonly IBrush UserBrush = CreateBrush("#7AA2F7");
    private static readonly IBrush ToolBrush = CreateBrush("#7DD3FC");
    private static readonly IBrush AssistantBrush = CreateBrush("#8FD694");
    private static readonly IBrush DefaultBrush = CreateBrush("#B9C4D2");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (MessageHorizontalAlignmentConverter.IsUserRole(value))
        {
            return UserBrush;
        }

        if (MessageHorizontalAlignmentConverter.IsToolRole(value))
        {
            return ToolBrush;
        }

        return value is string role && string.Equals(role, nameof(OpenCodeMessageRole.Assistant), StringComparison.OrdinalIgnoreCase)
            ? AssistantBrush
            : DefaultBrush;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }

    private static IBrush CreateBrush(string color)
    {
        return new ImmutableSolidColorBrush(Color.Parse(color));
    }
}

internal sealed class PositiveCountVisibilityConverter : Avalonia.Data.Converters.IValueConverter
{
    public static PositiveCountVisibilityConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is int count && count > 0;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

internal sealed class SyntaxTokenForegroundConverter : Avalonia.Data.Converters.IValueConverter
{
    public static SyntaxTokenForegroundConverter Instance { get; } = new();

    private static readonly IBrush KeywordBrush = CreateBrush("#8AA4FF");
    private static readonly IBrush StringBrush = CreateBrush("#A7D59C");
    private static readonly IBrush CommentBrush = CreateBrush("#7A8A99");
    private static readonly IBrush NumberBrush = CreateBrush("#F0C674");
    private static readonly IBrush TypeBrush = CreateBrush("#F7A072");
    private static readonly IBrush TagBrush = CreateBrush("#F28482");
    private static readonly IBrush AttributeBrush = CreateBrush("#84D2F6");
    private static readonly IBrush OperatorBrush = CreateBrush("#D0D7DE");
    private static readonly IBrush PunctuationBrush = CreateBrush("#9AA5B1");
    private static readonly IBrush DefaultBrush = CreateBrush("#E6EDF3");

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is OpenCodeSyntaxTokenKind kind ? BrushFor(kind) : DefaultBrush;
    }

    internal static IBrush BrushFor(OpenCodeSyntaxTokenKind kind)
    {
        return kind switch
        {
            OpenCodeSyntaxTokenKind.Keyword => KeywordBrush,
            OpenCodeSyntaxTokenKind.String => StringBrush,
            OpenCodeSyntaxTokenKind.Comment => CommentBrush,
            OpenCodeSyntaxTokenKind.Number => NumberBrush,
            OpenCodeSyntaxTokenKind.Type => TypeBrush,
            OpenCodeSyntaxTokenKind.Tag => TagBrush,
            OpenCodeSyntaxTokenKind.Attribute => AttributeBrush,
            OpenCodeSyntaxTokenKind.Operator => OperatorBrush,
            OpenCodeSyntaxTokenKind.Punctuation => PunctuationBrush,
            _ => DefaultBrush,
        };
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }

    private static IBrush CreateBrush(string color)
    {
        return new ImmutableSolidColorBrush(Color.Parse(color));
    }
}
