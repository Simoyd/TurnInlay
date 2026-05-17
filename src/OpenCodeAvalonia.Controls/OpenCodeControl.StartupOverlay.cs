using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Dispatcher = Avalonia.Threading.Dispatcher;
using DispatcherPriority = Avalonia.Threading.DispatcherPriority;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl
{
    private void ApplyPropertyState()
    {
        _composerTextBox.IsEnabled = AllowUserInput && _viewModel.HasNoPendingInteraction;
        _composerTextBox.PlaceholderText = PlaceholderText;
        _headerPresenter.Content = HeaderContent;
        _toolbarPresenter.Content = ToolbarContent;
        _toolbarDetailPresenter.Content = ToolbarDetailContent;
        _footerPresenter.Content = FooterContent;
        _attachButton.IsEnabled = AllowUserInput && _viewModel.HasNoPendingInteraction;
        _agentPicker.IsEnabled = AllowUserInput;
        _runTargetButton.IsEnabled = AllowUserInput;
        _providerPicker.IsEnabled = AllowUserInput;
        _modelPicker.IsEnabled = AllowUserInput;
        _variantPicker.IsEnabled = AllowUserInput;
        _cancelButton.IsEnabled = _viewModel.CanCancel;
        _submitButton.IsEnabled = _viewModel.CanSubmit && _viewModel.HasNoPendingInteraction;
        _suppressSelectionEvents = true;
        try
        {
            _agentPicker.SelectedItem = _viewModel.SelectedAgent;
            _providerPicker.SelectedItem = _viewModel.SelectedModelProvider;
            _modelPicker.SelectedItem = _viewModel.SelectedModel;
            _variantPicker.SelectedItem = _viewModel.SelectedVariant;
        }
        finally
        {
            _suppressSelectionEvents = false;
        }

        UpdateThinkingAnimation();
        SyncComposerAttachmentVisibility();
        RefreshComposerSuggestions();
        if (_commandPaletteCard.IsVisible)
        {
            RefreshCommandPaletteItems();
        }

        ApplyStartupOverlayState();
    }

    private void ApplyStartupOverlayState()
    {
        if (_viewModel.ShowStartupOverlay)
        {
            _startupOverlayHideTimer.Stop();
            _startupOverlay.IsVisible = true;
            _startupOverlay.Opacity = 1;
            _startupOverlay.IsHitTestVisible = true;
            QueueStartupBackdropRefresh();
            _chromeRoot.IsEnabled = true;
            _chromeRoot.IsHitTestVisible = !_viewModel.IsStarting;
            _startupOverlay.Focus();
            Dispatcher.UIThread.Post(() =>
            {
                if (_viewModel.ShowStartupOverlay && !_startupOverlay.IsFocused)
                {
                    _startupOverlay.Focus();
                }
            }, DispatcherPriority.Loaded);
            return;
        }

        _startupOverlay.Opacity = 0;
        _startupOverlay.IsHitTestVisible = false;
        _chromeRoot.IsEnabled = true;
        _chromeRoot.IsHitTestVisible = true;
        if (_startupOverlay.IsVisible && !_startupOverlayHideTimer.IsEnabled)
        {
            _startupOverlayHideTimer.Start();
        }
    }

    private void OnStartupOverlayHideTimerTick(object? sender, EventArgs e)
    {
        _startupOverlayHideTimer.Stop();
        if (!_viewModel.ShowStartupOverlay)
        {
            _startupOverlay.IsVisible = false;
            ClearStartupBackdropSnapshot();
        }
    }

    private void OnStartupOverlayPanelPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_viewModel.ShowStartupPowerIcon)
        {
            return;
        }

        e.Handled = true;
        RaiseOnUiThread(StartupRequested, EventArgs.Empty);
    }

    private void OnStartupOverlayPanelKeyDown(object? sender, KeyEventArgs e)
    {
        if (!_viewModel.ShowStartupPowerIcon || (e.Key != Key.Enter && e.Key != Key.Space))
        {
            return;
        }

        e.Handled = true;
        RaiseOnUiThread(StartupRequested, EventArgs.Empty);
    }

    private void QueueStartupBackdropRefresh()
    {
        if (!_viewModel.ShowStartupOverlay || _startupBackdropRefreshQueued)
        {
            return;
        }

        _startupBackdropRefreshQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _startupBackdropRefreshQueued = false;
            RefreshStartupBackdropSnapshot();
        }, DispatcherPriority.Render);
    }

    private void RefreshStartupBackdropSnapshot()
    {
        if (!_viewModel.ShowStartupOverlay || !_chromeRoot.IsEffectivelyVisible)
        {
            return;
        }

        var bounds = _chromeRoot.Bounds;
        if (bounds.Width < 1 || bounds.Height < 1)
        {
            return;
        }

        try
        {
            var scaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1d;
            var pixelWidth = Math.Max(1, (int)Math.Ceiling(bounds.Width * scaling));
            var pixelHeight = Math.Max(1, (int)Math.Ceiling(bounds.Height * scaling));
            var fullSize = new PixelSize(pixelWidth, pixelHeight);
            using var fullBitmap = new RenderTargetBitmap(fullSize, new Vector(96 * scaling, 96 * scaling));

            fullBitmap.Render(_chromeRoot);

            const int downscale = 7;
            var defocusedSize = new PixelSize(
                Math.Max(1, fullSize.Width / downscale),
                Math.Max(1, fullSize.Height / downscale));
            var defocusedBitmap = fullBitmap.CreateScaledBitmap(defocusedSize, BitmapInterpolationMode.MediumQuality);
            var previousBitmap = _startupBackdropBitmap;

            _startupBackdropBitmap = defocusedBitmap;
            _startupBackdropSnapshot.Source = defocusedBitmap;
            previousBitmap?.Dispose();
        }
        catch
        {
            ClearStartupBackdropSnapshot();
        }
    }

    private void ClearStartupBackdropSnapshot()
    {
        _startupBackdropSnapshot.Source = null;
        _startupBackdropBitmap?.Dispose();
        _startupBackdropBitmap = null;
    }

    private void UpdateThinkingAnimation()
    {
        if (_viewModel.IsThinking)
        {
            if (!_thinkingAnimationTimer.IsEnabled)
            {
                _thinkingAnimationFrame = 0;
                _viewModel.ResetThinkingIndicatorFrame();
                _thinkingAnimationTimer.Start();
            }

            return;
        }

        if (_thinkingAnimationTimer.IsEnabled)
        {
            _thinkingAnimationTimer.Stop();
        }

        _thinkingAnimationFrame = 0;
        _viewModel.ResetThinkingIndicatorFrame();
    }

    private void OnThinkingAnimationTick(object? sender, EventArgs e)
    {
        if (!_viewModel.IsThinking)
        {
            UpdateThinkingAnimation();
            return;
        }

        _thinkingAnimationFrame++;
        _viewModel.AdvanceThinkingIndicatorFrame(_thinkingAnimationFrame);
    }
}
