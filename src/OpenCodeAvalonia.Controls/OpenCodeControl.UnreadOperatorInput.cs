using Avalonia.Automation;
using Avalonia.Controls;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl
{
    private const string UnreadOperatorInputHelpText = "Unread operator input waiting.";
    private const string SessionMenuDefaultHelpText = "Open session details and actions.";

    private enum UnreadOperatorInputKind
    {
        CompletedTurn,
        Approval,
        Question,
    }

    private readonly record struct UnreadOperatorInputIdentity(UnreadOperatorInputKind Kind, string Key);

    private void ObserveUnreadOperatorInputFromSession(IOpenCodeSession session)
    {
        var nextIdentity = ResolveUnreadOperatorInputIdentity(session);
        var completedTurnKey = nextIdentity is { Kind: UnreadOperatorInputKind.CompletedTurn }
            ? nextIdentity.Value.Key
            : ResolveLatestCompletedTurnKey(session);
        var pendingIdentity = nextIdentity is { Kind: UnreadOperatorInputKind.Approval or UnreadOperatorInputKind.Question }
            ? nextIdentity
            : null;

        if (!_hasObservedUnreadOperatorInputBaseline)
        {
            _hasObservedUnreadOperatorInputBaseline = true;
            _lastObservedUnreadOperatorInputKey = nextIdentity?.Key;
            _lastObservedPendingOperatorInputKey = pendingIdentity?.Key;
            _lastObservedCompletedTurnOperatorInputKey = completedTurnKey;

            if (pendingIdentity is { } initialPending && AllowsUnreadOperatorInput(initialPending.Kind))
            {
                SetHasUnreadOperatorInput(true, initialPending.Key);
                ScheduleUnreadOperatorInputClearIfSurfaceFocused();
            }

            return;
        }

        if (nextIdentity is { } gatedIdentity && !AllowsUnreadOperatorInput(gatedIdentity.Kind))
        {
            _lastObservedUnreadOperatorInputKey = nextIdentity?.Key;
            _lastObservedPendingOperatorInputKey = pendingIdentity?.Key;
            _lastObservedCompletedTurnOperatorInputKey = completedTurnKey;
            SetHasUnreadOperatorInput(false);
            return;
        }

        var resolvedPendingOperatorInputKey = pendingIdentity is null
            ? _lastObservedPendingOperatorInputKey
            : null;
        if (resolvedPendingOperatorInputKey is not null)
        {
            _lastObservedPendingOperatorInputKey = null;
        }

        if (nextIdentity is null)
        {
            if (resolvedPendingOperatorInputKey is not null)
            {
                _lastObservedUnreadOperatorInputKey = null;
            }

            SetHasUnreadOperatorInput(false);
            return;
        }

        if (nextIdentity.Value.Kind == UnreadOperatorInputKind.CompletedTurn
            && !IsSessionReadyForCompletedTurnAcknowledgement(session))
        {
            if (resolvedPendingOperatorInputKey is not null)
            {
                _lastObservedUnreadOperatorInputKey = null;
            }

            if (string.Equals(_activeUnreadOperatorInputKey, resolvedPendingOperatorInputKey, StringComparison.Ordinal))
            {
                SetHasUnreadOperatorInput(false);
            }

            return;
        }

        if (resolvedPendingOperatorInputKey is not null
            && nextIdentity.Value.Kind == UnreadOperatorInputKind.CompletedTurn
            && string.Equals(_lastObservedCompletedTurnOperatorInputKey, nextIdentity.Value.Key, StringComparison.Ordinal))
        {
            _lastObservedUnreadOperatorInputKey = nextIdentity.Value.Key;
            SetHasUnreadOperatorInput(false);
            return;
        }

        if (pendingIdentity is { } nextPending)
        {
            _lastObservedPendingOperatorInputKey = nextPending.Key;
        }

        if (string.Equals(_lastObservedUnreadOperatorInputKey, nextIdentity.Value.Key, StringComparison.Ordinal))
        {
            if (nextIdentity.Value.Kind == UnreadOperatorInputKind.CompletedTurn)
            {
                _lastObservedCompletedTurnOperatorInputKey = nextIdentity.Value.Key;
            }

            ScheduleUnreadOperatorInputClearIfSurfaceFocused();
            return;
        }

        _lastObservedUnreadOperatorInputKey = nextIdentity.Value.Key;
        if (nextIdentity.Value.Kind == UnreadOperatorInputKind.CompletedTurn)
        {
            _lastObservedCompletedTurnOperatorInputKey = nextIdentity.Value.Key;
        }

        SetHasUnreadOperatorInput(true, nextIdentity.Value.Key);
        ScheduleUnreadOperatorInputClearIfSurfaceFocused();
    }

    private void ResetUnreadOperatorInputObservation()
    {
        _hasObservedUnreadOperatorInputBaseline = false;
        _lastObservedUnreadOperatorInputKey = null;
        _lastObservedPendingOperatorInputKey = null;
        _lastObservedCompletedTurnOperatorInputKey = null;
        SetHasUnreadOperatorInput(false);
    }

    private void SetHasUnreadOperatorInput(bool value, string? key = null)
    {
        _unreadOperatorInputGeneration++;
        _unreadOperatorInputClearTimer.Stop();
        if (value)
        {
            _activeUnreadOperatorInputKey = key;
        }
        else
        {
            _activeUnreadOperatorInputKey = null;
        }

        if (_hasUnreadOperatorInput == value)
        {
            return;
        }

        SetAndRaise(HasUnreadOperatorInputProperty, ref _hasUnreadOperatorInput, value);
        _headerStatusDot.IsVisible = value;
        UpdateUnreadOperatorInputAccessibility(value);
        RaiseOnUiThread(UnreadOperatorInputStateChanged, new OpenCodeUnreadOperatorInputStateChangedEventArgs(value));
    }

    private void UpdateUnreadOperatorInputAccessibility(bool hasUnread)
    {
        AutomationProperties.SetHelpText(
            _sessionMenuButton,
            hasUnread
                ? $"{UnreadOperatorInputHelpText} {SessionMenuDefaultHelpText}"
                : SessionMenuDefaultHelpText);
        ToolTip.SetTip(
            _sessionMenuButton,
            hasUnread
                ? $"Unread operator input waiting\n{SessionMenuDefaultHelpText}"
                : "Session details and actions");
    }

    private void OnComposerFocusChanged(object? sender, EventArgs e)
    {
        ScheduleUnreadOperatorInputClearIfSurfaceFocused();
    }

    private void OnPendingOperatorInputSurfaceFocusChanged(object? sender, EventArgs e)
    {
        ScheduleUnreadOperatorInputClearIfSurfaceFocused();
    }

    private void ScheduleUnreadOperatorInputClearIfSurfaceFocused()
    {
        if (!HasUnreadOperatorInput
            || !_isAttachedToVisualTree
            || !CanAcknowledgeUnreadOperatorInput(_activeSession))
        {
            _unreadOperatorInputClearTimer.Stop();
            return;
        }

        if (_unreadOperatorInputClearTimer.IsEnabled
            && _unreadOperatorInputClearGeneration == _unreadOperatorInputGeneration)
        {
            return;
        }

        _unreadOperatorInputClearTimer.Stop();

        _unreadOperatorInputClearGeneration = _unreadOperatorInputGeneration;
        _unreadOperatorInputClearTimer.Start();
    }

    private void CancelUnreadOperatorInputClearTimer()
    {
        _unreadOperatorInputClearTimer.Stop();
    }

    private void OnUnreadOperatorInputClearTimerTick(object? sender, EventArgs e)
    {
        _unreadOperatorInputClearTimer.Stop();
        if (HasUnreadOperatorInput
            && _unreadOperatorInputClearGeneration == _unreadOperatorInputGeneration
            && CanAcknowledgeUnreadOperatorInput(_activeSession))
        {
            SetHasUnreadOperatorInput(false);
        }
    }

    private bool CanAcknowledgeUnreadOperatorInput(IOpenCodeSession? session)
    {
        if (session is null || string.IsNullOrWhiteSpace(_activeUnreadOperatorInputKey))
        {
            return false;
        }

        if (session.PendingApproval is { } approval)
        {
            return AllowsUnreadOperatorInput(UnreadOperatorInputKind.Approval)
                && string.Equals(_activeUnreadOperatorInputKey, CreateApprovalOperatorInputKey(approval), StringComparison.Ordinal)
                && _approvalCard.IsKeyboardFocusWithin;
        }

        if (session.PendingQuestion is { } question)
        {
            return AllowsUnreadOperatorInput(UnreadOperatorInputKind.Question)
                && string.Equals(_activeUnreadOperatorInputKey, CreateQuestionOperatorInputKey(question), StringComparison.Ordinal)
                && _questionCard.IsKeyboardFocusWithin;
        }

        return AllowsUnreadOperatorInput(UnreadOperatorInputKind.CompletedTurn)
            && string.Equals(_activeUnreadOperatorInputKey, ResolveLatestCompletedTurnKey(session), StringComparison.Ordinal)
            && IsSessionReadyForCompletedTurnAcknowledgement(session)
            && _composerTextBox.IsFocused;
    }

    private bool AllowsUnreadOperatorInput(UnreadOperatorInputKind kind)
    {
        return kind switch
        {
            UnreadOperatorInputKind.CompletedTurn => AllowsOperatorInput,
            UnreadOperatorInputKind.Approval or UnreadOperatorInputKind.Question => IsInteractive,
            _ => false,
        };
    }

    private static bool IsSessionReadyForCompletedTurnAcknowledgement(IOpenCodeSession session)
    {
        return session.State == OpenCodeSessionState.Ready
            && session.PendingApproval is null
            && session.PendingQuestion is null;
    }

    private static UnreadOperatorInputIdentity? ResolveUnreadOperatorInputIdentity(IOpenCodeSession session)
    {
        if (session.PendingApproval is { } approval)
        {
            return new UnreadOperatorInputIdentity(UnreadOperatorInputKind.Approval, CreateApprovalOperatorInputKey(approval));
        }

        if (session.PendingQuestion is { } question)
        {
            return new UnreadOperatorInputIdentity(UnreadOperatorInputKind.Question, CreateQuestionOperatorInputKey(question));
        }

        var completedTurnKey = ResolveLatestCompletedTurnKey(session);
        return completedTurnKey is null
            ? null
            : new UnreadOperatorInputIdentity(UnreadOperatorInputKind.CompletedTurn, completedTurnKey);
    }

    private static string CreateApprovalOperatorInputKey(OpenCodeApprovalRequest approval)
    {
        return $"approval:{approval.SessionId}:{approval.RequestId}";
    }

    private static string CreateQuestionOperatorInputKey(OpenCodeQuestionRequest question)
    {
        return $"question:{question.SessionId}:{question.RequestId}";
    }

    private static string? ResolveLatestCompletedTurnKey(IOpenCodeSession session)
    {
        var messages = session.Messages;
        var latestPromptIndex = FindLatestUserAuthoredPromptIndex(messages);
        if (latestPromptIndex < 0)
        {
            return null;
        }

        var sourceById = messages.ToDictionary(message => message.Id, StringComparer.Ordinal);
        if (session.Capabilities.SupportsAuthoritativeWorkBoundaries
            && session is IOpenCodeTranscriptWorkBoundarySession boundarySession)
        {
            var boundaryKey = boundarySession.WorkBoundaries
                .Where(static boundary => boundary.Status == OpenCodeTranscriptWorkBoundaryStatus.Complete
                    && !string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId))
                .Select(boundary => new
                {
                    Boundary = boundary,
                    FinalIndex = FindMessageIndex(messages, boundary.FinalOutputMessageId!),
                })
                .Where(item => item.FinalIndex > latestPromptIndex
                    && sourceById.TryGetValue(item.Boundary.FinalOutputMessageId!, out var finalMessage)
                    && IsAssistantTurnMessage(finalMessage))
                .OrderBy(item => item.FinalIndex)
                .LastOrDefault();
            if (boundaryKey is not null)
            {
                return CreateCompletedTurnKey(messages[latestPromptIndex].Id, boundaryKey.Boundary.FinalOutputMessageId!);
            }
        }

        for (var index = messages.Count - 1; index > latestPromptIndex; index--)
        {
            var message = messages[index];
            if (IsCompletedAssistantTurnMessage(message))
            {
                return CreateCompletedTurnKey(messages[latestPromptIndex].Id, message.Id);
            }
        }

        return null;
    }

    private static string CreateCompletedTurnKey(string promptMessageId, string assistantMessageId)
    {
        return $"turn:{promptMessageId}:{assistantMessageId}";
    }

    private static int FindLatestUserAuthoredPromptIndex(IReadOnlyList<OpenCodeMessage> messages)
    {
        for (var index = messages.Count - 1; index >= 0; index--)
        {
            if (IsUserAuthoredPromptMessage(messages[index]))
            {
                return index;
            }
        }

        return -1;
    }

    private static int FindMessageIndex(IReadOnlyList<OpenCodeMessage> messages, string messageId)
    {
        for (var index = 0; index < messages.Count; index++)
        {
            if (string.Equals(messages[index].Id, messageId, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    private static bool IsCompletedAssistantTurnMessage(OpenCodeMessage message)
    {
        return IsAssistantTurnMessage(message)
            && (message.Metadata.CompletedAt is not null
                || OpenCodeMessageRenderState.IsAcceptedTerminalFinish(message.Metadata.FinishReason));
    }

    private static bool IsAssistantTurnMessage(OpenCodeMessage message)
    {
        return message.Role == OpenCodeMessageRole.Assistant
            && !message.Metadata.IsSummaryMessage;
    }

    private static bool IsUserAuthoredPromptMessage(OpenCodeMessage message)
    {
        if (message.Role != OpenCodeMessageRole.User
            || message.Parts.OfType<OpenCodeCompactionMessagePart>().Any())
        {
            return false;
        }

        var textParts = message.Parts.OfType<OpenCodeTextMessagePart>().ToArray();
        return message.Parts.OfType<OpenCodeFileMessagePart>().Any()
            || (textParts.Any(part => !string.IsNullOrWhiteSpace(part.Text))
                && textParts.All(part => !part.IsSynthetic && !part.IsCompactionContinue && !part.IsCompactionReplay));
    }
}
