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

    private readonly Border _progressFill;
    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _holdStopwatch = new();
    private bool _isHolding;

    public HoldToCloseButton()
        : this(DefaultHoldDuration)
    {
    }

    public HoldToCloseButton(TimeSpan holdDuration)
    {
        HoldDuration = holdDuration;
        Width = 30;
        MinWidth = 30;
        Height = 26;
        Padding = new Thickness(0);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;

        _progressFill = new Border
        {
            Width = 0,
            HorizontalAlignment = HorizontalAlignment.Left,
            Background = Brush.Parse("#3B82F6"),
            Opacity = 0.65,
            CornerRadius = new CornerRadius(5),
        };

        Content = new Grid
        {
            Width = 24,
            Height = 20,
            ClipToBounds = true,
            Children =
            {
                _progressFill,
                new TextBlock
                {
                    Text = "X",
                    FontWeight = FontWeight.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            },
        };

        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(30), DispatcherPriority.Normal, (_, _) => UpdateHoldProgress());
    }

    public TimeSpan HoldDuration { get; }

    public event EventHandler? HoldCompleted;

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (!IsEnabled)
        {
            base.OnPointerPressed(e);
            return;
        }

        _isHolding = true;
        _holdStopwatch.Restart();
        e.Pointer.Capture(this);
        UpdateHoldProgress();
        _timer.Start();
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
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
        CancelHold();
        base.OnPointerExited(e);
    }

    private void UpdateHoldProgress()
    {
        if (!_isHolding)
        {
            return;
        }

        var progress = Math.Clamp(_holdStopwatch.Elapsed.TotalMilliseconds / HoldDuration.TotalMilliseconds, 0, 1);
        _progressFill.Width = 24 * progress;
        if (progress < 1)
        {
            return;
        }

        _timer.Stop();
        _holdStopwatch.Reset();
        _isHolding = false;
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
        _progressFill.Width = 0;
    }
}
