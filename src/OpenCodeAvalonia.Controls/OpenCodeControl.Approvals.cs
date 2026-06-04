using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl
{
    private void OnApprovalsButtonClick(object? sender, RoutedEventArgs e)
    {
        OpenApprovalsManager();
    }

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
        if (sender is Button { CommandParameter: OpenCodeApprovalReviewItem { IsPending: true } })
        {
            RunUiAction(() => RespondToApprovalAsync(OpenCodeApprovalReply.Once));
        }
    }

    private void OnApprovalManagerAlwaysClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { CommandParameter: OpenCodeApprovalReviewItem { IsPending: true } })
        {
            RunUiAction(() => RespondToApprovalAsync(OpenCodeApprovalReply.Always));
        }
    }

    private void OnApprovalManagerRejectClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { CommandParameter: OpenCodeApprovalReviewItem { IsPending: true } })
        {
            RunUiAction(() => RespondToApprovalAsync(OpenCodeApprovalReply.Reject));
        }
    }

    private void OpenApprovalsManager()
    {
        CloseSessionMenu();
        CloseCommandPalette();
        _viewModel.OpenApprovalsManager();
        Dispatcher.UIThread.Post(() => _approvalsManagerOverlay.Focus(), DispatcherPriority.Background);
    }

    private void CloseApprovalsManager()
    {
        _viewModel.CloseApprovalsManager();
        Dispatcher.UIThread.Post(() => _approvalsButton.Focus(), DispatcherPriority.Background);
    }

    private async Task LoadApprovalHistoryForSessionAsync(IOpenCodeSession? session)
    {
        if (session is null)
        {
            await Dispatcher.UIThread.InvokeAsync(_viewModel.ClearApprovalHistoryRecords);
            return;
        }

        if (session is not IOpenCodeApprovalHistorySession historySession)
        {
            await Dispatcher.UIThread.InvokeAsync(_viewModel.ClearApprovalHistoryRecords);
            return;
        }

        try
        {
            var records = await historySession.LoadApprovalHistoryAsync(_shutdownCts.Token).ConfigureAwait(false);
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (ReferenceEquals(_activeSession, session))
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
            RaiseError(ex);
        }
    }

    private async Task RecordApprovalDecisionForReviewAsync(
        IOpenCodeSession session,
        OpenCodeApprovalRequest request,
        OpenCodeApprovalDecision decision,
        CancellationToken cancellationToken)
    {
        OpenCodeApprovalHistoryRecord record;
        if (session is IOpenCodeApprovalHistorySession historySession)
        {
            await historySession.RecordApprovalDecisionAsync(request, decision, cancellationToken).ConfigureAwait(false);
            record = historySession.ApprovalHistory
                .FirstOrDefault(item => string.Equals(item.RequestId, request.RequestId, StringComparison.Ordinal))
                ?? CreateControlApprovalHistoryRecord(request, decision);
        }
        else
        {
            record = CreateControlApprovalHistoryRecord(request, decision);
        }

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (ReferenceEquals(_activeSession, session))
            {
                _viewModel.UpsertApprovalHistoryRecord(record);
            }
        });
    }

    private static OpenCodeApprovalHistoryRecord CreateControlApprovalHistoryRecord(
        OpenCodeApprovalRequest request,
        OpenCodeApprovalDecision decision)
    {
        var status = decision.Reply switch
        {
            OpenCodeApprovalReply.Once => OpenCodeApprovalRecordStatus.AllowedOnce,
            OpenCodeApprovalReply.Always => OpenCodeApprovalRecordStatus.AlwaysAllowed,
            OpenCodeApprovalReply.Reject => OpenCodeApprovalRecordStatus.Rejected,
            _ => throw new ArgumentOutOfRangeException(nameof(decision)),
        };
        var recordedAt = DateTimeOffset.UtcNow;
        return new OpenCodeApprovalHistoryRecord(
            request.RequestId,
            request.SessionId,
            request.Permission,
            request.Patterns,
            request.ToolCallId,
            request.MessageId,
            status,
            recordedAt)
        {
            Reply = decision.Reply,
            DecisionMessage = decision.Message,
            ResolvedAtUtc = recordedAt,
        };
    }
}
