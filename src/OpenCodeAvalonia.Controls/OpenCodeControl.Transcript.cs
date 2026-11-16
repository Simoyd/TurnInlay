using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl
{
    private void OnTranscriptMessagesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_transcriptPresentationLifetime is null || _transcriptPresentationPendingScope != OpenCodeControlSyncScope.None || !TranscriptCommitGate.IsCommitted)
        {
            return;
        }

        RecordTranscriptScrollDiagnosticEvent("messages-changed");
        if (_transcriptBottomLocked)
        {
            QueueTranscriptAutoFollow();
            return;
        }

        QueueTranscriptAnchorRestore();
    }

    private void OnTranscriptLayoutUpdated(object? sender, EventArgs e)
    {
        if (_transcriptPresentationLifetime is null || _transcriptPresentationPendingScope != OpenCodeControlSyncScope.None || !TranscriptCommitGate.IsCommitted)
        {
            return;
        }

        EnsureTranscriptScrollViewer();
        var geometryChanged = TrackTranscriptScrollGeometry(_transcriptScrollViewer);
        RecordTranscriptScrollDiagnosticEvent("layout-updated", geometryChanged);
        if (!_transcriptBottomLocked || _transcriptUserScrollActive)
        {
            return;
        }

        if (!IsTranscriptAtBottom(_transcriptScrollViewer))
        {
            ScrollTranscriptToBottom();
            QueueTranscriptAutoFollow();
            return;
        }

        if (geometryChanged)
        {
            QueueTranscriptAutoFollow();
        }
    }

    private void OnTranscriptSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (_transcriptPresentationLifetime is null || _transcriptPresentationPendingScope != OpenCodeControlSyncScope.None || !TranscriptCommitGate.IsCommitted)
        {
            return;
        }

        EnsureTranscriptScrollViewer();
        var geometryChanged = TrackTranscriptScrollGeometry(_transcriptScrollViewer);
        RecordTranscriptScrollDiagnosticEvent("size-changed", geometryChanged);
        if (_transcriptBottomLocked)
        {
            QueueTranscriptAutoFollow();
            return;
        }

        QueueTranscriptAnchorRestore();
    }

    private void OnTranscriptPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (Math.Abs(e.Delta.Y) > 0.01)
        {
            BeginTranscriptUserScrollInput();
        }
    }

    private void OnTranscriptKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Up or Key.Down or Key.PageUp or Key.PageDown or Key.Home or Key.End or Key.Space)
        {
            BeginTranscriptUserScrollInput();
        }
    }

    private void OnTranscriptPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (IsTranscriptScrollbarInput(e.Source))
        {
            BeginTranscriptUserScrollInput();
            return;
        }

        if (TryGetTranscriptSelectableTextBlock(e.Source) is { } selectableText)
        {
            BeginTranscriptSelectableTextFocusSuppression(selectableText);
        }
    }

    private bool TryOpenMessageContextMenuFromSelectableText(SelectableTextBlock selectableText, ContextRequestedEventArgs e)
    {
        if (selectableText is SelectableRichProseText richText
            && e.TryGetPosition(richText, out var point))
        {
            if (richText.IsPointOverSourceGap(point))
            {
                CloseTranscriptContextMenusExcept(null);
                e.Handled = true;
                return true;
            }

            if (richText.IsPointOverLink(point))
            {
                CloseTranscriptContextMenusExcept(richText.ContextMenu);
                return false;
            }
        }

        var opened = TryOpenMessageContextMenuFromSelectableText(selectableText);
        if (opened)
        {
            e.Handled = true;
        }

        return opened;
    }

    private bool TryOpenMessageContextMenuFromSelectableText(SelectableTextBlock selectableText)
    {
        var group = TryGetTranscriptMessageGroup(selectableText);
        return TryOpenMessageContextMenuFromGroup(group);
    }

    private bool TryOpenMessageContextMenuFromGroup(Grid? group)
    {
        if (group?.ContextMenu is null || group.DataContext is not OpenCodeMessageViewItem { HasMessageContextActions: true })
        {
            return false;
        }

        CloseTranscriptContextMenusExcept(group.ContextMenu);
        group.ContextMenu.PlacementTarget = group;
        if (!group.ContextMenu.IsOpen)
        {
            group.ContextMenu.Open(group);
        }

        return true;
    }

    private void CloseTranscriptContextMenusExcept(ContextMenu? except)
    {
        foreach (var group in _transcriptItems.GetVisualDescendants().OfType<Grid>().Where(IsTopLevelTranscriptMessageGroup))
        {
            CloseTranscriptContextMenu(group.ContextMenu, except);
        }

        foreach (var richText in _transcriptItems.GetVisualDescendants().OfType<SelectableRichProseText>())
        {
            CloseTranscriptContextMenu(richText.ContextMenu, except);
        }
    }

    private static void CloseTranscriptContextMenu(ContextMenu? menu, ContextMenu? except)
    {
        if (menu is not null && !ReferenceEquals(menu, except) && menu.IsOpen)
        {
            menu.Close();
        }
    }

    private void OnTranscriptPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        _transcriptSelectableTextFocusInputActive = false;
        QueueTranscriptSelectableTextFocusSuppressionCleanup();

        if (_transcriptUserScrollActive)
        {
            EndTranscriptUserScrollInput();
        }
    }

    private void OnTranscriptContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (TryGetTranscriptSelectableTextBlock(e.Source) is { } selectableText)
        {
            TryOpenMessageContextMenuFromSelectableText(selectableText, e);
            return;
        }

        if (TryOpenMessageContextMenuFromGroup(TryGetTranscriptMessageGroup(e.Source)))
        {
            e.Handled = true;
        }
    }

    private void OnTranscriptRequestBringIntoView(object? sender, RequestBringIntoViewEventArgs e)
    {
        if (!ShouldSuppressTranscriptSelectableTextBringIntoView(e.TargetObject))
        {
            return;
        }

        e.Handled = true;
        if (_transcriptScrollViewer.Offset != _pendingTranscriptSelectableTextFocusOffset)
        {
            _transcriptProgrammaticScroll = true;
            try
            {
                _transcriptScrollViewer.Offset = _pendingTranscriptSelectableTextFocusOffset;
            }
            finally
            {
                _transcriptProgrammaticScroll = false;
            }
        }
    }

    private void BeginTranscriptSelectableTextFocusSuppression(SelectableTextBlock selectableText)
    {
        _pendingTranscriptSelectableTextFocusTarget = selectableText;
        _pendingTranscriptSelectableTextFocusOffset = _transcriptScrollViewer.Offset;
        _transcriptSelectableTextFocusInputActive = true;
        _transcriptSelectableTextFocusGeneration++;
        QueueTranscriptSelectableTextFocusSuppressionCleanup();
    }

    private void QueueTranscriptSelectableTextFocusSuppressionCleanup()
    {
        var generation = _transcriptSelectableTextFocusGeneration;
        if (_transcriptPresentationLifetime is not { } lifetime)
        {
            return;
        }

        PostTranscriptPresentation(lifetime, () =>
        {
            if (generation == _transcriptSelectableTextFocusGeneration
                && !_transcriptSelectableTextFocusInputActive)
            {
                ClearTranscriptSelectableTextFocusSuppression();
            }
        });
    }

    private void ClearTranscriptSelectableTextFocusSuppression()
    {
        _transcriptSelectableTextFocusInputActive = false;
        _pendingTranscriptSelectableTextFocusTarget = null;
        _pendingTranscriptSelectableTextFocusOffset = default;
        _transcriptSelectableTextFocusGeneration++;
    }

    private bool ShouldSuppressTranscriptSelectableTextBringIntoView(Visual? targetObject)
    {
        if (_pendingTranscriptSelectableTextFocusTarget is not { } selectableText || targetObject is null)
        {
            return false;
        }

        return ReferenceEquals(targetObject, selectableText)
            || targetObject.GetVisualAncestors().Any(ancestor => ReferenceEquals(ancestor, selectableText))
            || TryGetTranscriptSelectableHitArea(targetObject) is not null;
    }

    private static SelectableTextBlock? TryGetTranscriptSelectableTextBlock(object? source)
    {
        if (source is Visual visual)
        {
            return TryGetTranscriptSelectableHitArea(visual)
                ?? visual.GetVisualAncestors().OfType<SelectableTextBlock>().FirstOrDefault();
        }

        return source switch
        {
            SelectableTextBlock selectableText => selectableText,
            _ => null,
        };
    }

    private Grid? TryGetTranscriptMessageGroup(object? source)
    {
        if (source is Grid grid && IsTopLevelTranscriptMessageGroup(grid))
        {
            return grid;
        }

        return source is Visual visual
            ? visual.GetVisualAncestors().OfType<Grid>().FirstOrDefault(IsTopLevelTranscriptMessageGroup)
            : null;
    }

    private string? GetFocusedSelectedTranscriptMessageId()
    {
        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        if (focused is not SelectableTextBlock selectableText
            || selectableText.SelectionStart == selectableText.SelectionEnd)
        {
            return null;
        }

        return TryGetTranscriptMessageGroup(selectableText)?.DataContext is OpenCodeMessageViewItem message
            ? message.Id
            : null;
    }

    private void ExpandWorkingPresentationContainingFocusedSelection(string? childMessageId)
    {
        if (childMessageId is null
            || !_viewModel.TryGetDirectWorkingPresentation(childMessageId, out _, out var working)
            || working.IsExpanded)
        {
            return;
        }

        _viewModel.SetTranscriptDetailExpansion(working, isExpanded: true);
    }

    private void RemapTranscriptViewportAnchorToWorkingPresentation()
    {
        if (_transcriptViewportAnchor is not { } anchor
            || !_viewModel.TryGetDirectWorkingPresentation(anchor.MessageId, out var hostMessageId, out _))
        {
            return;
        }

        _transcriptViewportAnchor = new TranscriptViewportAnchor(hostMessageId, anchor.Y);
    }

    private static SelectableTextBlock? TryGetTranscriptSelectableHitArea(Visual visual)
    {
        if (visual is SelectableTextBlock selectableText && selectableText.Classes.Contains("transcriptSelectableHitArea"))
        {
            return selectableText;
        }

        return visual.GetVisualAncestors()
            .OfType<SelectableTextBlock>()
            .FirstOrDefault(block => block.Classes.Contains("transcriptSelectableHitArea"));
    }

    private void OnTranscriptDetailExpanderPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Expander expander)
        {
            BeginTranscriptDetailExpanderInteraction(expander);
        }
    }

    private void OnTranscriptDetailExpanderKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is Expander expander && e.Key is Key.Enter or Key.Space)
        {
            BeginTranscriptDetailExpanderInteraction(expander);
        }
    }

    private void OnToolDetailTogglePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Control control)
        {
            BeginTranscriptDetailInteraction(control);
        }
    }

    private void OnToolDetailToggleKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is Control control && e.Key is Key.Enter or Key.Space)
        {
            BeginTranscriptDetailInteraction(control);
        }
    }

    private void OnTranscriptDetailTogglePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Control control)
        {
            BeginTranscriptDetailInteraction(control);
        }
    }

    private void OnTranscriptDetailToggleKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is Control control && e.Key is Key.Enter or Key.Space)
        {
            BeginTranscriptDetailInteraction(control);
        }
    }

    private void OnTranscriptDetailToggleClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button button)
        {
            return;
        }

        var detail = button.CommandParameter as IOpenCodeExpandableTranscriptDetail
            ?? button.DataContext as IOpenCodeExpandableTranscriptDetail;
        if (detail is null)
        {
            return;
        }

        Control control = button;
        var isOperatorInteraction = ReferenceEquals(_pendingTranscriptDetailExpanderInteraction, control);
        if (!isOperatorInteraction)
        {
            BeginTranscriptDetailInteraction(control);
        }

        _viewModel.SetTranscriptDetailExpansion(detail, !detail.IsExpanded);
        if (detail is OpenCodeWorkingSpanViewItem { IsExpanded: true })
        {
            _viewModel.RefreshMaterializedToolChildSessionNavigationTargets(
                _lastPublishedSessionBoundTasks, EffectiveFeatureToggles().ShowChildSessions);
        }
        if (detail is OpenCodeCompactionSummaryViewItem summary)
        {
            if (summary.IsExpanded)
            {
                _viewModel.RefreshMaterializedToolChildSessionNavigationTargets(
                    _lastPublishedSessionBoundTasks,
                    EffectiveFeatureToggles().ShowChildSessions);
            }

            RequestSelectedCompactionRegionTransition(summary);
        }

        QueueTranscriptDetailAnchorRestore(control, _transcriptDetailAnchorGeneration, 0);
        _pendingTranscriptDetailExpanderInteraction = null;
    }

    private void OnToolDetailToggleClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { CommandParameter: OpenCodeToolDetailViewItem detail } button)
        {
            return;
        }

        Control control = button;
        var isOperatorInteraction = ReferenceEquals(_pendingTranscriptDetailExpanderInteraction, control);
        if (!isOperatorInteraction)
        {
            BeginTranscriptDetailInteraction(control);
        }

        _viewModel.SetToolDetailExpansion(detail, !detail.IsExpanded);
        QueueTranscriptDetailAnchorRestore(control, _transcriptDetailAnchorGeneration, 0);
        _pendingTranscriptDetailExpanderInteraction = null;
    }

    private void OnDiagnosticsDisclosureOpenRequested(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: OpenCodeMessageViewItem { HasDiagnostics: true } message })
        {
            message.SetDiagnosticsDisclosureOpen(true);
        }
    }

    private void OnDiagnosticsDisclosureCloseRequested(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: OpenCodeMessageViewItem message })
        {
            message.SetDiagnosticsDisclosureOpen(false);
        }
    }

    private void OnTranscriptDetailExpanderExpansionChanged(object? sender, RoutedEventArgs e)
    {
        if (sender is not Expander expander)
        {
            return;
        }

        var isOperatorInteraction = ReferenceEquals(_pendingTranscriptDetailExpanderInteraction, expander);
        var toolDetail = expander.DataContext switch
        {
            OpenCodeToolDetailViewItem detail => detail,
            OpenCodeTranscriptBlockViewItem { Tool: { } detail } => detail,
            _ => null,
        };
        if (isOperatorInteraction && toolDetail is not null)
        {
            _viewModel.SetToolDetailExpansion(toolDetail, expander.IsExpanded);
        }

        if (isOperatorInteraction)
        {
            QueueTranscriptDetailAnchorRestore(expander, _transcriptDetailAnchorGeneration, 0);
            _pendingTranscriptDetailExpanderInteraction = null;
        }
    }

    private void OnTranscriptScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (_transcriptPresentationLifetime is null
            || _transcriptPresentationPendingScope != OpenCodeControlSyncScope.None
            || !TranscriptCommitGate.IsCommitted && !_transcriptUserScrollActive && !_transcriptUserScrollPending
            || sender is not ScrollViewer scrollViewer)
        {
            return;
        }

        var geometryChanged = TrackTranscriptScrollGeometry(scrollViewer);
        RecordTranscriptScrollDiagnosticEvent("scroll-changed", geometryChanged);

        if (_transcriptProgrammaticScroll)
        {
            if (_transcriptBottomLocked && !_transcriptUserScrollActive && !IsTranscriptAtBottom(scrollViewer))
            {
                QueueTranscriptAutoFollow();
            }

            return;
        }

        if ((_transcriptUserScrollActive || _transcriptUserScrollPending) && ApplyTranscriptUserScrollInput(scrollViewer))
        {
            return;
        }

        if (_pendingTranscriptDetailAnchor is { } anchor)
        {
            RestoreTranscriptDetailAnchor(anchor);
            return;
        }

        if (_transcriptBottomLocked && !_transcriptUserScrollActive && !IsTranscriptAtBottom(scrollViewer))
        {
            QueueTranscriptAutoFollow();
            return;
        }

        if (_transcriptBottomLocked && !_transcriptUserScrollActive && geometryChanged)
        {
            QueueTranscriptAutoFollow();
        }

    }

    private void EnsureTranscriptScrollViewer()
    {
        // The transcript owns an explicit named scroll host; keep this guard for older call sites.
    }

    private void QueueTranscriptAutoFollow()
    {
        if (_transcriptPresentationLifetime is not { } lifetime
            || _transcriptPresentationPendingScope != OpenCodeControlSyncScope.None
            || !TranscriptCommitGate.IsCommitted
            || _activeSession is null
            || !_transcriptBottomLocked
            || _transcriptUserScrollActive)
        {
            return;
        }

        if (_transcriptFollowQueued)
        {
            return;
        }

        _transcriptFollowQueued = true;
        RecordTranscriptScrollDiagnosticEvent("follow-queued");
        var generation = _transcriptFollowGeneration;
        PostTranscriptPresentation(lifetime, () =>
        {
            if (generation != _transcriptFollowGeneration)
            {
                return;
            }

            _transcriptFollowQueued = false;
            FollowTranscriptToBottomIfNeeded();
        });
    }

    private void FollowTranscriptToBottomIfNeeded(int pass = 0)
    {
        if (_transcriptPresentationLifetime is null || !_transcriptBottomLocked || _transcriptUserScrollActive)
        {
            return;
        }

        EnsureTranscriptScrollViewer();
        ScrollTranscriptToBottom();
        RecordTranscriptScrollDiagnosticEvent("follow-pass");

        if (_transcriptBottomLocked && !_transcriptUserScrollActive && pass < 4)
        {
            var generation = _transcriptFollowGeneration;
            if (_transcriptPresentationLifetime is { } lifetime)
            {
                QueueTranscriptFollowCorrection(generation, lifetime, 3);
            }
        }
    }

    private void QueueTranscriptFollowCorrection(
        long generation,
        OpenCodeControlPresentationLifetime lifetime,
        int remainingPasses)
    {
        PostTranscriptPresentation(lifetime, () =>
        {
            if (!_transcriptBottomLocked
                || _transcriptUserScrollActive
                || generation != _transcriptFollowGeneration)
            {
                return;
            }

            ScrollTranscriptToBottom();
            if (remainingPasses > 1 && !IsTranscriptPinnedToBottom())
            {
                QueueTranscriptFollowCorrection(generation, lifetime, remainingPasses - 1);
            }
        });
    }

    private void ScrollTranscriptToBottom()
    {
        EnsureTranscriptScrollViewer();
        _transcriptProgrammaticScroll = true;
        try
        {
            _transcriptViewportAnchor = null;
            _transcriptScrollViewer.ScrollToEnd();
            var bottom = Math.Max(0, _transcriptScrollViewer.Extent.Height - _transcriptScrollViewer.Viewport.Height);
            _transcriptScrollViewer.Offset = new Vector(_transcriptScrollViewer.Offset.X, bottom);
            if (IsTranscriptAtBottom(_transcriptScrollViewer))
            {
                _transcriptUserScrollPending = false;
            }

            _ = TrackTranscriptScrollGeometry(_transcriptScrollViewer);
            RecordTranscriptScrollDiagnosticEvent("scroll-to-bottom");
        }
        finally
        {
            _transcriptProgrammaticScroll = false;
        }
    }

    private void CaptureTranscriptViewportAnchor()
    {
        EnsureTranscriptScrollViewer();
        CaptureTranscriptViewportAnchor(_transcriptScrollViewer);
    }

    private void CaptureTranscriptViewportAnchor(ScrollViewer scrollViewer)
    {
        var anchor = FindFirstVisibleTranscriptAnchor(scrollViewer);
        if (anchor is not null)
        {
            _transcriptViewportAnchor = anchor;
        }
    }

    private void QueueTranscriptAnchorRestore()
    {
        if (_transcriptPresentationLifetime is not { } lifetime || _transcriptBottomLocked || _transcriptUserScrollActive || !TranscriptCommitGate.IsCommitted)
        {
            return;
        }

        if (_transcriptViewportAnchor is null)
        {
            CaptureTranscriptViewportAnchor();
        }

        if (_transcriptViewportAnchor is null || _transcriptAnchorRestoreQueued)
        {
            return;
        }

        _transcriptAnchorRestoreQueued = true;
        var generation = ++_transcriptAnchorGeneration;
        QueueTranscriptAnchorRestore(
            generation,
            lifetime,
            0);
    }

    private void QueueTranscriptAnchorRestore(
        long generation,
        OpenCodeControlPresentationLifetime lifetime,
        int pass)
    {
        PostTranscriptPresentation(lifetime, () =>
        {
            if (generation != _transcriptAnchorGeneration)
            {
                return;
            }

            RestoreTranscriptViewportAnchorIfNeeded(captureAfterRestore: pass >= 2);
            if (pass < 2 && !_transcriptBottomLocked && !_transcriptUserScrollActive)
            {
                QueueTranscriptAnchorRestore(generation, lifetime, pass + 1);
                return;
            }

            _transcriptAnchorRestoreQueued = false;
        });
    }

    private void RestoreTranscriptViewportAnchorIfNeeded(bool captureAfterRestore)
    {
        if (_transcriptBottomLocked || _transcriptUserScrollActive || _transcriptViewportAnchor is null)
        {
            return;
        }

        EnsureTranscriptScrollViewer();
        var scrollViewer = _transcriptScrollViewer;
        var anchor = _transcriptViewportAnchor.Value;
        var current = FindTranscriptAnchor(scrollViewer, anchor.MessageId);
        if (current is null)
        {
            return;
        }

        var deltaY = current.Value.Y - anchor.Y;
        if (Math.Abs(deltaY) > 0.5)
        {
            var bottom = Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height);
            var offsetY = Math.Clamp(scrollViewer.Offset.Y + deltaY, 0, bottom);
            _transcriptProgrammaticScroll = true;
            try
            {
                scrollViewer.Offset = new Vector(scrollViewer.Offset.X, offsetY);
            }
            finally
            {
                _transcriptProgrammaticScroll = false;
            }
        }

        if (captureAfterRestore)
        {
            CaptureTranscriptViewportAnchor(scrollViewer);
        }
    }

    private TranscriptViewportAnchor? FindFirstVisibleTranscriptAnchor(ScrollViewer scrollViewer)
    {
        var middleY = Math.Max(0, scrollViewer.Viewport.Height / 2);
        return _transcriptItems
            .GetVisualDescendants()
            .OfType<Grid>()
            .Where(IsTopLevelTranscriptMessageGroup)
            .Select(item => CreateTranscriptAnchor(scrollViewer, item, visibleOnly: true))
            .Where(anchor => anchor is not null)
            .OrderBy(anchor => Math.Abs(anchor!.Value.Y - middleY))
            .ThenBy(anchor => anchor!.Value.Y)
            .FirstOrDefault();
    }

    private TranscriptViewportAnchor? FindTranscriptAnchor(ScrollViewer scrollViewer, string messageId)
    {
        return _transcriptItems
            .GetVisualDescendants()
            .OfType<Grid>()
            .Where(IsTopLevelTranscriptMessageGroup)
            .Select(item => CreateTranscriptAnchor(scrollViewer, item, visibleOnly: false))
            .FirstOrDefault(anchor => anchor is not null && string.Equals(anchor.Value.MessageId, messageId, StringComparison.Ordinal));
    }

    private bool IsTopLevelTranscriptMessageGroup(Grid group)
    {
        return string.Equals(group.Name, "TranscriptMessageGroup", StringComparison.Ordinal)
            && group.DataContext is OpenCodeMessageViewItem message
            && _viewModel.Messages.Contains(message);
    }

    private static TranscriptViewportAnchor? CreateTranscriptAnchor(ScrollViewer scrollViewer, Control item, bool visibleOnly)
    {
        if (item.DataContext is not OpenCodeMessageViewItem message)
        {
            return null;
        }

        var point = item.TranslatePoint(new Point(0, 0), scrollViewer);
        if (point is null)
        {
            return null;
        }

        var y = point.Value.Y;
        if (visibleOnly && (y + item.Bounds.Height < 0 || y > scrollViewer.Viewport.Height))
        {
            return null;
        }

        return new TranscriptViewportAnchor(message.Id, y);
    }

    private static bool IsTranscriptAtBottom(ScrollViewer scrollViewer)
    {
        var bottom = Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height);
        return bottom - scrollViewer.Offset.Y <= TranscriptBottomTolerance;
    }

    private bool TrackTranscriptScrollGeometry(ScrollViewer scrollViewer)
    {
        var extentHeight = scrollViewer.Extent.Height;
        var viewportHeight = scrollViewer.Viewport.Height;
        var bottomY = Math.Max(0, extentHeight - viewportHeight);
        var bottomOffsetY = bottomY - scrollViewer.Offset.Y;

        var changed = !_hasTranscriptScrollGeometry
            || Math.Abs(_lastTranscriptExtentHeight - extentHeight) > 0.5
            || Math.Abs(_lastTranscriptViewportHeight - viewportHeight) > 0.5
            || Math.Abs(_lastTranscriptBottomOffsetY - bottomOffsetY) > 0.5;

        _hasTranscriptScrollGeometry = true;
        _lastTranscriptExtentHeight = extentHeight;
        _lastTranscriptViewportHeight = viewportHeight;
        _lastTranscriptBottomOffsetY = bottomOffsetY;
        return changed;
    }

    private bool IsTranscriptPinnedToBottom()
    {
        EnsureTranscriptScrollViewer();
        return IsTranscriptAtBottom(_transcriptScrollViewer);
    }

    private void BeginTranscriptUserScrollInput()
    {
        if (_transcriptPresentationLifetime is not { } lifetime)
        {
            return;
        }

        EnsureTranscriptScrollViewer();
        _transcriptUserScrollActive = true;
        _transcriptUserScrollPending = true;
        _transcriptUserScrollGeneration++;
        _transcriptFollowGeneration++;
        _transcriptUserScrollStartOffsetY = _transcriptScrollViewer.Offset.Y;
        _transcriptUserScrollStartBottomY = Math.Max(0, _transcriptScrollViewer.Extent.Height - _transcriptScrollViewer.Viewport.Height);
        RecordTranscriptScrollDiagnosticEvent("user-scroll-begin");

        QueueTranscriptUserScrollIdleCheck(
            _transcriptUserScrollGeneration,
            lifetime);
    }

    private void PauseTranscriptAutoFollowForDetailInteraction()
    {
        CaptureTranscriptViewportAnchor();
        _transcriptBottomLocked = false;
        _transcriptUserScrollActive = false;
        _transcriptUserScrollPending = false;
        _transcriptUserScrollGeneration++;
        _transcriptFollowGeneration++;
    }

    private void BeginTranscriptDetailExpanderInteraction(Expander expander)
    {
        BeginTranscriptDetailInteraction(expander);
    }

    private void BeginTranscriptDetailInteraction(Control control)
    {
        _pendingTranscriptDetailExpanderInteraction = control;
        CaptureTranscriptDetailAnchor(control);
        PauseTranscriptAutoFollowForDetailInteraction();
        QueueTranscriptDetailAnchorRestore(control, _transcriptDetailAnchorGeneration, 0);
    }

    private void CaptureTranscriptDetailAnchor(Control anchor)
    {
        EnsureTranscriptScrollViewer();
        _transcriptDetailAnchorGeneration++;
        _pendingTranscriptDetailAnchor = null;
        _hasPendingTranscriptDetailAnchorPoint = false;

        _pendingTranscriptDetailAnchor = anchor;
        _pendingTranscriptDetailOffsetY = _transcriptScrollViewer.Offset.Y;

        var point = anchor.TranslatePoint(new Point(0, 0), _transcriptScrollViewer);
        if (point is null)
        {
            return;
        }

        _hasPendingTranscriptDetailAnchorPoint = true;
        _pendingTranscriptDetailAnchorY = point.Value.Y;
    }

    private void QueueTranscriptDetailAnchorRestore(Control anchor, long generation, int pass)
    {
        if (_transcriptPresentationLifetime is not { } lifetime)
        {
            return;
        }

        QueueTranscriptDetailAnchorRestore(
            anchor,
            generation,
            lifetime,
            pass);
    }

    private void QueueTranscriptDetailAnchorRestore(
        Control anchor,
        long generation,
        OpenCodeControlPresentationLifetime lifetime,
        int pass)
    {
        PostTranscriptPresentation(lifetime, () =>
        {
            if (generation != _transcriptDetailAnchorGeneration
                || !ReferenceEquals(_pendingTranscriptDetailAnchor, anchor))
            {
                return;
            }

            RestoreTranscriptDetailAnchor(anchor);
            if (pass < 2)
            {
                QueueTranscriptDetailAnchorRestore(anchor, generation, lifetime, pass + 1);
                return;
            }

            QueueTranscriptDetailAnchorCleanup(generation, lifetime);
        });
    }

    private void QueueTranscriptDetailAnchorCleanup(
        long generation,
        OpenCodeControlPresentationLifetime lifetime)
    {
        _ = ClearTranscriptDetailAnchorAfterDelayAsync(generation, lifetime);
    }

    private async Task ClearTranscriptDetailAnchorAfterDelayAsync(
        long generation,
        OpenCodeControlPresentationLifetime lifetime)
    {
        await Task.Delay(500).ConfigureAwait(false);
        PostTranscriptPresentation(lifetime, () =>
        {
            if (generation == _transcriptDetailAnchorGeneration)
            {
                _pendingTranscriptDetailAnchor = null;
                _hasPendingTranscriptDetailAnchorPoint = false;
            }
        });
    }

    private void RestoreTranscriptDetailAnchor(Control anchor)
    {
        EnsureTranscriptScrollViewer();
        var point = anchor.TranslatePoint(new Point(0, 0), _transcriptScrollViewer);
        var hasAnchorPoint = _hasPendingTranscriptDetailAnchorPoint && point is not null;
        if (!hasAnchorPoint
            && Math.Abs(_transcriptScrollViewer.Offset.Y - _pendingTranscriptDetailOffsetY) <= TranscriptBottomTolerance)
        {
            return;
        }

        var deltaY = hasAnchorPoint ? point!.Value.Y - _pendingTranscriptDetailAnchorY : 0;
        if (Math.Abs(deltaY) <= 0.5
            && Math.Abs(_transcriptScrollViewer.Offset.Y - _pendingTranscriptDetailOffsetY) <= TranscriptBottomTolerance)
        {
            return;
        }

        var maximumOffsetY = Math.Max(0, _transcriptScrollViewer.Extent.Height - _transcriptScrollViewer.Viewport.Height);
        var targetOffsetY = Math.Abs(deltaY) > 0.5
            ? _transcriptScrollViewer.Offset.Y + deltaY
            : _pendingTranscriptDetailOffsetY;
        targetOffsetY = Math.Clamp(targetOffsetY, 0, maximumOffsetY);

        _transcriptProgrammaticScroll = true;
        try
        {
            _transcriptScrollViewer.Offset = new Vector(_transcriptScrollViewer.Offset.X, targetOffsetY);
        }
        finally
        {
            _transcriptProgrammaticScroll = false;
        }
    }

    private bool ApplyTranscriptUserScrollInput(ScrollViewer scrollViewer)
    {
        if (!_transcriptUserScrollActive && !_transcriptUserScrollPending)
        {
            return false;
        }

        _transcriptUserScrollGeneration++;

        if (IsTranscriptAtBottom(scrollViewer))
        {
            _transcriptBottomLocked = true;
            _transcriptViewportAnchor = null;
            _transcriptUserScrollPending = false;
            QueueTranscriptAutoFollow();
            if (_transcriptPresentationLifetime is { } lifetime)
            {
                QueueTranscriptUserScrollIdleCheck(_transcriptUserScrollGeneration, lifetime);
            }
            return true;
        }

        _transcriptBottomLocked = false;
        _transcriptUserScrollPending = false;
        CaptureTranscriptViewportAnchor(scrollViewer);
        if (_transcriptPresentationLifetime is { } currentLifetime)
        {
            QueueTranscriptUserScrollIdleCheck(_transcriptUserScrollGeneration, currentLifetime);
        }
        return true;
    }

    private void EndTranscriptUserScrollInput()
    {
        if (!_transcriptUserScrollActive && !_transcriptUserScrollPending)
        {
            return;
        }

        var wasPending = _transcriptUserScrollPending;
        _transcriptUserScrollGeneration++;
        _transcriptUserScrollActive = false;
        _transcriptUserScrollPending = false;
        RecordTranscriptScrollDiagnosticEvent("user-scroll-end");

        EnsureTranscriptScrollViewer();
        var bottom = Math.Max(0, _transcriptScrollViewer.Extent.Height - _transcriptScrollViewer.Viewport.Height);
        var bottomIntentTolerance = Math.Max(TranscriptBottomTolerance, _transcriptScrollViewer.Viewport.Height * 0.08);
        if (bottom - _transcriptScrollViewer.Offset.Y <= bottomIntentTolerance
            || _transcriptScrollViewer.Offset.Y >= _transcriptUserScrollStartBottomY - TranscriptBottomTolerance)
        {
            _transcriptBottomLocked = true;
            _transcriptViewportAnchor = null;
            ScrollTranscriptToBottom();
            QueueTranscriptAutoFollow();
        }
        else if (wasPending
            && Math.Abs(_transcriptScrollViewer.Offset.Y - _transcriptUserScrollStartOffsetY) > TranscriptBottomTolerance)
        {
            _transcriptBottomLocked = false;
        }
        else if (_transcriptBottomLocked)
        {
            QueueTranscriptAutoFollow();
        }

        if (!_transcriptBottomLocked)
        {
            CaptureTranscriptViewportAnchor(_transcriptScrollViewer);
        }
    }

    private void ResetTranscriptInteractionState()
    {
        _transcriptBottomLocked = true;
        _transcriptProgrammaticScroll = false;
        _transcriptFollowQueued = false;
        _transcriptFollowGeneration++;
        _hasTranscriptScrollGeometry = false;
        _lastTranscriptExtentHeight = 0;
        _lastTranscriptViewportHeight = 0;
        _lastTranscriptBottomOffsetY = 0;
        _transcriptUserScrollActive = false;
        _transcriptUserScrollPending = false;
        _transcriptUserScrollGeneration++;
        _transcriptUserScrollStartOffsetY = 0;
        _transcriptUserScrollStartBottomY = 0;
        _transcriptViewportAnchor = null;
        _transcriptAnchorRestoreQueued = false;
        _transcriptAnchorGeneration++;
        _pendingTranscriptDetailExpanderInteraction = null;
        _pendingTranscriptDetailAnchor = null;
        _hasPendingTranscriptDetailAnchorPoint = false;
        _pendingTranscriptDetailAnchorY = 0;
        _pendingTranscriptDetailOffsetY = 0;
        _transcriptDetailAnchorGeneration++;
        _transcriptSelectableTextFocusInputActive = false;
        _pendingTranscriptSelectableTextFocusTarget = null;
        _pendingTranscriptSelectableTextFocusOffset = default;
        _transcriptSelectableTextFocusGeneration++;

        _transcriptProgrammaticScroll = true;
        try
        {
            _transcriptScrollViewer.Offset = new Vector(_transcriptScrollViewer.Offset.X, 0);
        }
        finally
        {
            _transcriptProgrammaticScroll = false;
        }
    }

    private void QueueTranscriptUserScrollIdleCheck(
        long generation,
        OpenCodeControlPresentationLifetime lifetime)
    {
        _ = EndTranscriptUserScrollInputAfterIdleAsync(generation, lifetime);
    }

    private async Task EndTranscriptUserScrollInputAfterIdleAsync(
        long generation,
        OpenCodeControlPresentationLifetime lifetime)
    {
        await Task.Delay(250).ConfigureAwait(false);
        PostTranscriptPresentation(lifetime, () =>
        {
            if (generation == _transcriptUserScrollGeneration
                && _transcriptUserScrollActive)
            {
                EndTranscriptUserScrollInput();
            }
        });
    }

    private static bool IsTranscriptScrollbarInput(object? source)
    {
        return source is Visual visual
            && (visual is ScrollBar or Thumb
                || visual.GetVisualAncestors().Any(ancestor => ancestor is ScrollBar or Thumb));
    }

    private void OnCopyMessageClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        RunUiAction(async () =>
        {
            if (sender is Button button)
            {
                await CopyMessageAsync(button.CommandParameter as OpenCodeMessageViewItem).ConfigureAwait(false);
            }
        });
    }

    private void OnTranscriptMessageContextMenuOpened(object? sender, RoutedEventArgs e)
    {
        if (sender is not ContextMenu menu)
        {
            return;
        }

        var message = ResolveTranscriptMessageContextMenuMessage(menu);
        foreach (var item in menu.Items.OfType<MenuItem>())
        {
            var header = item.Header?.ToString();
            item.CommandParameter = string.Equals(header, "Copy all", StringComparison.Ordinal) ? message : message?.Id;
            item.IsVisible = header switch
            {
                "Copy all" => message?.CanCopy == true,
                "Fork" => message?.CanFork == true,
                "Revert" => message?.CanRevert == true,
                _ => false,
            };
        }
    }

    private OpenCodeMessageViewItem? ResolveTranscriptMessageContextMenuMessage(ContextMenu menu)
    {
        if (menu.PlacementTarget is not Control target)
        {
            return null;
        }

        if (target.DataContext is OpenCodeMessageViewItem directMessage)
        {
            return directMessage;
        }

        if (target is Visual visual)
        {
            return visual.GetVisualAncestors()
                .OfType<Grid>()
                .FirstOrDefault(static group => string.Equals(group.Name, "TranscriptMessageGroup", StringComparison.Ordinal)
                                                && group.DataContext is OpenCodeMessageViewItem)
                ?.DataContext as OpenCodeMessageViewItem;
        }

        return null;
    }

    private void OnCopyAllContextMenuClick(object? sender, RoutedEventArgs e)
    {
        RunUiAction(async () =>
        {
            if (sender is MenuItem item)
            {
                await CopyMessageAsync(item.CommandParameter as OpenCodeMessageViewItem).ConfigureAwait(false);
            }
        });
    }

    private async Task CopyMessageAsync(OpenCodeMessageViewItem? message)
    {
        if (message is null || !message.CanCopy)
        {
            return;
        }

        await RaiseOnUiThreadAsync(MessageInvoked, new OpenCodeMessageInvokedEventArgs(message.Id, "copy")).ConfigureAwait(false);
        if (_clipboardTextSetterOverride is not null)
        {
            await CopyTextToClipboardAsync(message.PlainText, CancellationToken.None).ConfigureAwait(false);
            return;
        }

        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is not null)
        {
            await clipboard.SetTextAsync(message.PlainText).ConfigureAwait(false);
        }
    }

    private void OnMessageForkContextMenuClick(object? sender, RoutedEventArgs e)
    {
        ExecuteSelectedMessageRuntimeAction(sender, OpenCodeRuntimeActionKind.Fork);
    }

    private void OnMessageRevertContextMenuClick(object? sender, RoutedEventArgs e)
    {
        ExecuteSelectedMessageRuntimeAction(sender, OpenCodeRuntimeActionKind.Undo);
    }

    private void ExecuteSelectedMessageRuntimeAction(object? sender, OpenCodeRuntimeActionKind action)
    {
        RunUiAction(async () =>
        {
            if (sender is not MenuItem item || item.CommandParameter is not string messageId || string.IsNullOrWhiteSpace(messageId))
            {
                return;
            }

            var message = _viewModel.GetMessage(messageId);
            var allowed = action switch
            {
                OpenCodeRuntimeActionKind.Fork => message?.CanFork == true,
                OpenCodeRuntimeActionKind.Undo => message?.CanRevert == true,
                _ => false,
            };
            if (!allowed)
            {
                return;
            }

            await ExecuteRuntimeActionAsync(new OpenCodeRuntimeActionInvocation(action)
            {
                SourceMessageId = messageId,
                SourceSessionId = _activeSession?.SessionId,
            }).ConfigureAwait(false);
        });
    }

    private void OnCopyCodeBlockClick(object? sender, RoutedEventArgs e)
    {
        RunUiAction(async () =>
        {
            if (sender is not Button button || button.CommandParameter is not OpenCodeTextBlockViewItem block || !block.CanCopyCode)
            {
                return;
            }

            await RaiseOnUiThreadAsync(MessageInvoked, new OpenCodeMessageInvokedEventArgs(block.MessageId, "copy-code")).ConfigureAwait(false);
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
            {
                await clipboard.SetTextAsync(block.Code).ConfigureAwait(false);
            }
        });
    }

    private void OnCopyTextBlockClick(object? sender, RoutedEventArgs e)
    {
        RunUiAction(async () =>
        {
            if (sender is not Button button)
            {
                return;
            }

            var text = button.CommandParameter switch
            {
                OpenCodeTranscriptBlockViewItem block when block.CanCopyText => block.TextForCopy,
                OpenCodeGeneratedContextViewItem generatedContext => generatedContext.FullText,
                _ => null,
            };
            var messageId = button.CommandParameter switch
            {
                OpenCodeTranscriptBlockViewItem block => block.MessageId,
                OpenCodeGeneratedContextViewItem generatedContext => generatedContext.MessageId,
                _ => null,
            };
            if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(messageId))
            {
                return;
            }

            await RaiseOnUiThreadAsync(MessageInvoked, new OpenCodeMessageInvokedEventArgs(messageId, "copy-text")).ConfigureAwait(false);
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
            {
                await clipboard.SetTextAsync(text).ConfigureAwait(false);
            }
        });
    }

    private void OnCopyToolFieldClick(object? sender, RoutedEventArgs e)
    {
        RunUiAction(async () =>
        {
            if (sender is not Button button
                || button.CommandParameter is not OpenCodeToolCopyTargetViewItem target
                || !target.CanCopy)
            {
                return;
            }

            await RaiseOnUiThreadAsync(MessageInvoked, new OpenCodeMessageInvokedEventArgs(target.MessageId, target.Action)).ConfigureAwait(false);
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
            {
                await clipboard.SetTextAsync(target.Text).ConfigureAwait(false);
            }
        });
    }

    private void OnOpenExternalClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        RunUiAction(async () =>
        {
            if (sender is Button { CommandParameter: OpenCodeExternalTargetViewItem { RetainedFile: not null, CanActivate: true } target })
            {
                await OpenRetainedFileAsync(target).ConfigureAwait(false);
                return;
            }
            if (sender is not Button button || !TryCreateExternalRequest(button.CommandParameter, out var request, out var messageId))
            {
                return;
            }

            await OpenExternalRequestAsync(request, messageId).ConfigureAwait(false);
        });
    }

    private void OnRichProseLinkOpenRequested(object? sender, OpenCodeRichProseLinkRequestedEventArgs e)
    {
        RunUiAction(async () =>
        {
            if (!TryCreateExternalRequest(e.Target, out var request, out var messageId))
            {
                return;
            }

            await OpenExternalRequestAsync(request, messageId).ConfigureAwait(false);
        });
    }

    private void OnRichProseLinkContextMenuOpened(object? sender, EventArgs e)
    {
        if (sender is SelectableRichProseText richText)
        {
            CloseTranscriptContextMenusExcept(richText.ContextMenu);
        }
    }

    private void OnRichProseLinkCopyRequested(object? sender, OpenCodeRichProseLinkCopyRequestedEventArgs e)
    {
        RunUiAction(async () =>
        {
            if (string.IsNullOrWhiteSpace(e.Text) || string.IsNullOrWhiteSpace(e.MessageId))
            {
                return;
            }

            await RaiseOnUiThreadAsync(MessageInvoked, new OpenCodeMessageInvokedEventArgs(e.MessageId, e.Action)).ConfigureAwait(false);
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
            {
                await clipboard.SetTextAsync(e.Text).ConfigureAwait(false);
            }
        });
    }

    private async Task OpenExternalRequestAsync(OpenCodeExternalOpenRequest request, string? messageId, Action? beforeHandoff = null)
    {
        // Capture placement before callbacks/awaits; a later move must not rebase this click.
        if (string.IsNullOrWhiteSpace(request.SessionId) && !string.IsNullOrWhiteSpace(_activeSession?.SessionId))
        {
            request = request with { SessionId = _activeSession.SessionId };
        }

        request = request with { ExecutionDirectory = ResolveExternalOpenDirectory() };
        if (!string.IsNullOrWhiteSpace(messageId))
        {
            await RaiseOnUiThreadAsync(MessageInvoked, new OpenCodeMessageInvokedEventArgs(messageId, "open-external")).ConfigureAwait(false);
        }

        var hostBridge = HostBridge;
        var externalOpenRequested = ExternalOpenRequested;
        if (externalOpenRequested is not null)
        {
            beforeHandoff?.Invoke();
            await RaiseOnUiThreadAsync(externalOpenRequested, new OpenCodeExternalOpenRequestedEventArgs(request, hostBridge is not null)).ConfigureAwait(false);
        }

        if (hostBridge is not null)
        {
            beforeHandoff?.Invoke();
            var cancellationToken = _hostBridgeCts.Token;
            try
            {
                await hostBridge.OpenExternalAsync(request, cancellationToken).WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }

            return;
        }

        if (externalOpenRequested is not null || !TryCreateDefaultExternalOpenRequest(request, out var defaultOpenRequest))
        {
            return;
        }

        var defaultOpenCancellationToken = _shutdownCts.Token;
        try
        {
            beforeHandoff?.Invoke();
            await _defaultExternalOpenAsync(defaultOpenRequest, defaultOpenCancellationToken).WaitAsync(defaultOpenCancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (defaultOpenCancellationToken.IsCancellationRequested)
        {
        }
    }

    private bool TryCreateDefaultExternalOpenRequest(OpenCodeExternalOpenRequest request, out OpenCodeExternalOpenRequest defaultOpenRequest)
    {
        defaultOpenRequest = default!;
        if (RuntimeConfiguration?.AcquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl
            && request.Kind == OpenCodeExternalOpenKind.File && !request.IsHostLocalRetainedCopy)
        {
            return false;
        }

        defaultOpenRequest = OpenCodeDefaultExternalOpenLauncher.CreateDefaultOpenRequest(request);
        return OpenCodeDefaultExternalOpenLauncher.CanOpenByDefault(defaultOpenRequest);
    }

    private string? ResolveExternalOpenDirectory()
    {
        if (_activeSession?.ExecutionDirectory is { } directory && !string.IsNullOrWhiteSpace(directory))
        {
            return directory;
        }

        if (!string.IsNullOrWhiteSpace(RuntimeConfiguration?.WorkspacePath))
        {
            return RuntimeConfiguration.WorkspacePath;
        }

        return string.IsNullOrWhiteSpace(WorkspacePath) ? null : WorkspacePath;
    }

    private void OnChildSessionClick(object? sender, RoutedEventArgs e)
    {
        // A typed result points to an exact existing child; opening it neither resumes
        // its invocation nor grants historical tool mutation authority.
        if (sender is not Button { CommandParameter: OpenCodeSessionReference reference } button)
        {
            return;
        }

        if (IsHistoricalCompactionActionSource(button)
            && (button.DataContext is not OpenCodeGeneratedContextViewItem { CanNavigate: true } result
                || result.ChildSession != reference))
        {
            return;
        }

        CloseSessionMenu();
        RaiseOnUiThread(
            SessionNavigationRequested,
            new OpenCodeSessionNavigationRequestedEventArgs(new OpenCodeSessionNavigationRequest(reference, OpenCodeSessionNavigationDirection.Specific, "child-session")));
    }

    private static bool IsHistoricalCompactionActionSource(object? sender)
    {
        return sender is Visual visual
               && visual.GetVisualAncestors().OfType<Control>().Any(static ancestor => ancestor.Classes.Contains("historicalCompactionRegion"));
    }

    private static bool TryCreateExternalRequest(object? parameter, out OpenCodeExternalOpenRequest request, out string? messageId)
    {
        switch (parameter)
        {
            case OpenCodeExternalTargetViewItem { RetainedFile: null, CanActivate: true } target:
                request = new OpenCodeExternalOpenRequest(target.Kind, target.Target, target.DisplayName)
                {
                    MessageId = target.MessageId,
                    MessagePartId = target.MessagePartId,
                    ToolCallId = target.ToolCallId,
                    SourceSurface = target.SourceSurface,
                    DisplayContext = target.DisplayContext,
                };
                messageId = target.MessageId;
                return true;
            case string rawTarget when !string.IsNullOrWhiteSpace(rawTarget):
                request = new OpenCodeExternalOpenRequest(
                    Uri.TryCreate(rawTarget, UriKind.Absolute, out var uri) && IsHttpOrHttps(uri)
                        ? OpenCodeExternalOpenKind.Url
                        : OpenCodeExternalOpenKind.File,
                    rawTarget,
                    rawTarget)
                {
                    SourceSurface = "RawTarget",
                    DisplayContext = rawTarget,
                };
                messageId = null;
                return true;
            default:
                request = default!;
                messageId = null;
                return false;
        }
    }

    private static bool IsHttpOrHttps(Uri uri)
    {
        return string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
               || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
    }
}
