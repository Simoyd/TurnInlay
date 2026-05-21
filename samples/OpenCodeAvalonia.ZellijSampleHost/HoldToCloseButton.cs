using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace OpenCodeAvalonia.ZellijSampleHost;

internal sealed class HoldToCloseButton : Button
{
    internal static readonly TimeSpan DefaultHoldDuration = TimeSpan.FromMilliseconds(900);
    internal const double CompactSize = 22;

    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _holdStopwatch = new();
    private bool _isHolding;
    private double _progress;

    public HoldToCloseButton()
        : this(DefaultHoldDuration)
    {
    }

    public HoldToCloseButton(TimeSpan holdDuration)
    {
        HoldDuration = holdDuration;
        Width = CompactSize;
        MinWidth = CompactSize;
        Height = CompactSize;
        MinHeight = CompactSize;
        Padding = new Thickness(0);
        HorizontalContentAlignment = HorizontalAlignment.Center;
        VerticalContentAlignment = VerticalAlignment.Center;

        Content = new TextBlock
        {
            Text = "X",
            FontSize = 11,
            FontWeight = FontWeight.Bold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };

        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(30), DispatcherPriority.Normal, (_, _) => UpdateHoldProgress());
    }

    public TimeSpan HoldDuration { get; }

    public event EventHandler? HoldCompleted;

    internal void BeginHoldForTesting()
    {
        BeginHold();
    }

    internal void CancelHoldForTesting()
    {
        CancelHold();
    }

    internal void SimulatePointerExitForTesting()
    {
        KeepCapturedHoldAfterPointerExit();
    }

    internal bool IsHoldingForTesting => _isHolding;

    internal bool TryBeginPointerHoldForTesting(bool isPrimary)
    {
        return TryBeginPointerHold(isPrimary, capturePointer: null);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
        var radius = Math.Max(0, (Math.Min(Bounds.Width, Bounds.Height) / 2) - 3.5);
        if (!_isHolding)
        {
            return;
        }

        var activePen = new Pen(Brush.Parse("#93C5FD"), 1.8);
        if (_progress <= 0)
        {
            context.DrawEllipse(null, activePen, center, radius, radius);
            return;
        }

        if (_progress >= 0.999)
        {
            context.DrawEllipse(null, activePen, center, radius, radius);
            return;
        }

        var geometry = new StreamGeometry();
        using (var stream = geometry.Open())
        {
            var start = PointOnCircle(center, radius, -90);
            var end = PointOnCircle(center, radius, -90 + (360 * _progress));
            stream.BeginFigure(start, isFilled: false);
            stream.ArcTo(end, new Size(radius, radius), rotationAngle: 0, isLargeArc: _progress > 0.5, SweepDirection.Clockwise);
        }

        context.DrawGeometry(null, activePen, geometry);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (!IsEnabled)
        {
            base.OnPointerPressed(e);
            return;
        }

        if (!TryBeginPointerHold(e.GetCurrentPoint(this).Properties.IsLeftButtonPressed, () => e.Pointer.Capture(this)))
        {
            base.OnPointerPressed(e);
            return;
        }

        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (!_isHolding)
        {
            base.OnPointerReleased(e);
            return;
        }

        CancelHold();
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        CancelHold();
        base.OnPointerCaptureLost(e);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        KeepCapturedHoldAfterPointerExit();
        base.OnPointerExited(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (!IsEnabled || (e.Key != Key.Space && e.Key != Key.Enter))
        {
            base.OnKeyDown(e);
            return;
        }

        BeginHold();
        e.Handled = true;
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        if (e.Key != Key.Space && e.Key != Key.Enter)
        {
            base.OnKeyUp(e);
            return;
        }

        CancelHold();
        e.Handled = true;
    }

    private void BeginHold()
    {
        if (_isHolding)
        {
            return;
        }

        _isHolding = true;
        _holdStopwatch.Restart();
        UpdateHoldProgress();
        _timer.Start();
    }

    private bool TryBeginPointerHold(bool isPrimary, Action? capturePointer)
    {
        if (!isPrimary)
        {
            return false;
        }

        BeginHold();
        capturePointer?.Invoke();
        return true;
    }

    private static void KeepCapturedHoldAfterPointerExit()
    {
        // Pointer capture keeps the deliberate hold alive even if the pointer drifts outside the small chrome button.
    }

    private void UpdateHoldProgress()
    {
        if (!_isHolding)
        {
            return;
        }

        _progress = Math.Clamp(_holdStopwatch.Elapsed.TotalMilliseconds / HoldDuration.TotalMilliseconds, 0, 1);
        InvalidateVisual();
        if (_progress < 1)
        {
            return;
        }

        _timer.Stop();
        _holdStopwatch.Reset();
        _isHolding = false;
        _progress = 0;
        InvalidateVisual();
        HoldCompleted?.Invoke(this, EventArgs.Empty);
    }

    private void CancelHold()
    {
        if (!_isHolding)
        {
            return;
        }

        _timer.Stop();
        _holdStopwatch.Reset();
        _isHolding = false;
        _progress = 0;
        InvalidateVisual();
    }

    private static Point PointOnCircle(Point center, double radius, double degrees)
    {
        var radians = degrees * Math.PI / 180;
        return new Point(center.X + (radius * Math.Cos(radians)), center.Y + (radius * Math.Sin(radians)));
    }
}
