using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using TurnInlay.Core;

namespace TurnInlay.Controls;

public partial class AgentSessionView
{
    private void OnManageApprovalsClick(object? sender, RoutedEventArgs e)
    {
        OpenApprovalsManager();
    }

    private void OnCloseApprovalsManagerClick(object? sender, RoutedEventArgs e)
    {
        CloseApprovalsManager();
    }

    private void OnApprovalManagerOverlayKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CloseApprovalsManager();
        }
    }

    private void OnApprovalManagerOnceClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { CommandParameter: TurnInlayApprovalReviewItem { IsPending: true } item })
        {
            RunUiAction(() => RespondToApprovalAsync(TurnInlayApprovalReply.Once, item.PendingRequest));
        }
    }

    private void OnApprovalManagerAlwaysClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { CommandParameter: TurnInlayApprovalReviewItem { IsPending: true } item })
        {
            RunUiAction(() => RespondToApprovalAsync(TurnInlayApprovalReply.Always, item.PendingRequest));
        }
    }

    private void OnApprovalManagerRejectClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { CommandParameter: TurnInlayApprovalReviewItem { IsPending: true } item })
        {
            if (item.PendingRequest?.IsChildOwned == true) _viewModel.CloseApprovalsManager();
            RunUiAction(() => RespondToApprovalAsync(TurnInlayApprovalReply.Reject, item.PendingRequest));
        }
    }

    private void OpenApprovalsManager()
    {
        CloseSessionMenu();
        CloseCommandPalette();
        _viewModel.OpenApprovalsManager();
        this.Dispatcher.Post(() => _approvalsManagerOverlay.Focus(), DispatcherPriority.Background);
    }

    private void CloseApprovalsManager()
    {
        _viewModel.CloseApprovalsManager();
        this.Dispatcher.Post(() => _sessionMenuButton.Focus(), DispatcherPriority.Background);
    }

    private long InvalidateApprovalHistoryLoads()
    {
        return Interlocked.Increment(ref _approvalHistoryLoadVersion);
    }

    private bool IsCurrentApprovalHistoryLoad(ITurnInlaySession? session, long loadVersion)
    {
        return loadVersion == Interlocked.Read(ref _approvalHistoryLoadVersion)
            && ReferenceEquals(_activeSession, session);
    }

    private async Task LoadApprovalHistoryForSessionAsync(ITurnInlaySession? session, long loadVersion)
    {
        if (session is null)
        {
            await this.Dispatcher.InvokeAsync(() =>
            {
                if (IsCurrentApprovalHistoryLoad(session, loadVersion))
                {
                    _viewModel.ClearApprovalHistoryRecords();
                }
            });
            return;
        }

        if (session is not ITurnInlayApprovalHistorySession historySession)
        {
            await this.Dispatcher.InvokeAsync(() =>
            {
                if (IsCurrentApprovalHistoryLoad(session, loadVersion))
                {
                    _viewModel.ClearApprovalHistoryRecords();
                }
            });
            return;
        }

        try
        {
            var records = await historySession.LoadApprovalHistoryAsync(_shutdownCts.Token).ConfigureAwait(false);
            await this.Dispatcher.InvokeAsync(() =>
            {
                if (IsCurrentApprovalHistoryLoad(session, loadVersion))
                {
                    _viewModel.SetApprovalHistoryRecords(records);
                }
            });
        }
        catch (OperationCanceledException) when (_shutdownCts.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            RaiseError(ex, () => IsCurrentApprovalHistoryLoad(session, loadVersion));
        }
    }

}
