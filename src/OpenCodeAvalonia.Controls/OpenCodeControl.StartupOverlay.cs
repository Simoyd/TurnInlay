using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Dispatcher = Avalonia.Threading.Dispatcher;
using DispatcherPriority = Avalonia.Threading.DispatcherPriority;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl
{
    private void ApplyPropertyState()
    {
        UpdatePendingReplyPresentation();
        var allowsOperatorInput = AllowsOperatorInput;
        _composerTextBox.IsEnabled = allowsOperatorInput && _viewModel.HasNoPendingInteraction;
        _composerTextBox.PlaceholderText = PlaceholderText;
        _headerPresenter.Content = HeaderContent;
        _toolbarPresenter.Content = ToolbarContent;
        ApplyToolbarDetailContent(ToolbarDetailContent);
        _attachButton.IsEnabled = allowsOperatorInput && _viewModel.HasNoPendingInteraction && !IsComposerImportPending;
        _agentPicker.IsEnabled = allowsOperatorInput;
        _runTargetButton.IsEnabled = allowsOperatorInput;
        _providerPicker.IsEnabled = allowsOperatorInput;
        _modelPicker.IsEnabled = allowsOperatorInput;
        _variantPicker.IsEnabled = allowsOperatorInput;
        _commandPaletteButton.IsVisible = IsInteractive;
        _commandPaletteButton.IsEnabled = IsInteractive;
        _cancelButton.IsEnabled = IsInteractive && _viewModel.CanCancel;
        _submitButton.IsEnabled = CanSubmitCurrentDraft() && _viewModel.HasNoPendingInteraction;
        _suppressSelectionEvents = true;
        try
        {
            _agentPicker.SelectedItem = _viewModel.SelectedAgent;
            _providerPicker.SelectedItem = _viewModel.SelectedModelProvider;
            _modelPicker.SelectedItem = _viewModel.SelectedModel;
            _variantPicker.SelectedItem = _viewModel.SelectedVariantItem;
        }
        finally
        {
            _suppressSelectionEvents = false;
        }

        UpdateThinkingAnimation();
        SyncComposerAttachmentVisibility();
        UpdateWorkspaceMenuState();
        RefreshComposerSuggestions();
        if (_commandPaletteCard.IsVisible)
        {
            RefreshCommandPaletteItems();
        }

        ApplyStartupOverlayState();
    }

    private void ApplyStartupOverlayState()
    {
        if (StartupMode == OpenCodeControlStartupMode.HostManaged && _viewModel.ShowStartupOverlay)
        {
            _startupOverlayHideTimer.Stop();
            _startupOverlay.IsVisible = true;
            _startupOverlay.Opacity = 1;
            _startupOverlay.IsHitTestVisible = true;
            _startupOverlayButton.IsEnabled = _viewModel.ShowStartupPowerIcon;
            QueueStartupBackdropRefresh();
            _chromeRoot.IsEnabled = true;
            _chromeRoot.IsHitTestVisible = !_viewModel.IsStarting;
            InputElement focusTarget = _viewModel.ShowStartupPowerIcon ? _startupOverlayButton : _startupOverlay;
            focusTarget.Focus();
            Dispatcher.UIThread.Post(() =>
            {
                InputElement currentFocusTarget = _viewModel.ShowStartupPowerIcon ? _startupOverlayButton : _startupOverlay;
                if (_viewModel.ShowStartupOverlay && !currentFocusTarget.IsFocused)
                {
                    currentFocusTarget.Focus();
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

    private bool CanSubmitCurrentDraft()
    {
        if (IsComposerImportPending) return false;
        if (_viewModel.CanSubmit)
        {
            return true;
        }

        if (StartupMode != OpenCodeControlStartupMode.Automatic || !AllowsOperatorInput || _shutdownCts.IsCancellationRequested)
        {
            return false;
        }

        if (_activeSession is not null || _viewModel.HasPendingApproval || _viewModel.HasPendingQuestion)
        {
            return false;
        }

        return _editableDraft.HasContent;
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

    private void OnStartupOverlayButtonClick(object? sender, RoutedEventArgs e)
    {
        if (!_viewModel.ShowStartupPowerIcon)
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
        if (_transcriptPresentationLifetime is null)
        {
            StopThinkingAnimation();
            _thinkingAnimationFrame = 0;
            return;
        }

        if (_viewModel.IsThinking)
        {
            if (_thinkingAnimationTimer is null)
            {
                _thinkingAnimationFrame = 0;
                _viewModel.ResetThinkingIndicatorFrame();
                var lifetime = _transcriptPresentationLifetime;
                var timer = new Avalonia.Threading.DispatcherTimer(DispatcherPriority.Background)
                {
                    Interval = TimeSpan.FromMilliseconds(450),
                };
                timer.Tick += (_, _) => OnThinkingAnimationTick(timer, lifetime);
                _thinkingAnimationTimer = timer;
                timer.Start();
            }

            return;
        }

        StopThinkingAnimation();

        _thinkingAnimationFrame = 0;
        _viewModel.ResetThinkingIndicatorFrame();
    }

    private void StopThinkingAnimation()
    {
        _thinkingAnimationTimer?.Stop();
        // A stopped timer still owns its delegate and the captured presentation lifetime.
        _thinkingAnimationTimer = null;
    }

    private void OnThinkingAnimationTick(
        Avalonia.Threading.DispatcherTimer timer,
        OpenCodeControlPresentationLifetime? lifetime)
    {
        if (!ReferenceEquals(timer, _thinkingAnimationTimer)
            || !IsCurrentTranscriptPresentationLifetime(lifetime)
            || !_viewModel.IsThinking)
        {
            timer.Stop();
            if (ReferenceEquals(timer, _thinkingAnimationTimer))
            {
                UpdateThinkingAnimation();
            }
            return;
        }

        _thinkingAnimationFrame++;
        _viewModel.AdvanceThinkingIndicatorFrame(_thinkingAnimationFrame);
    }
}
