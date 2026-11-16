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

    private readonly record struct UnreadOperatorInputIdentity(
        UnreadOperatorInputKind Kind,
        string SessionId,
        string RequestId);

    private void ObserveUnreadOperatorInputFromSession(IOpenCodeSession session)
    {
        var actionablePending = ResolveActionablePendingSnapshot(session);
        var visiblePendingIdentities = actionablePending.Identities.ToHashSet();
        var presentPendingIdentities = OpenCodeControlSubmissionRules.ResolvePresentPendingIdentities(session);
        var completedTurnKey = ResolveLatestCompletedTurnKey(session);

        if (!_hasObservedUnreadOperatorInputBaseline)
        {
            _hasObservedUnreadOperatorInputBaseline = true;
            _lastObservedCompletedTurnOperatorInputKey = completedTurnKey;

            foreach (var identity in visiblePendingIdentities)
            {
                _observedPendingOperatorInputIdentities.Add(identity);
                _unreadPendingOperatorInputIdentities.Add(identity);
            }

            UpdateVisibleUnreadOperatorInput(session, actionablePending);
            return;
        }

        if (completedTurnKey is not null
            && session is IOpenCodeBackgroundActivitySession backgroundSession
            && backgroundSession.BackgroundActivities.Any(activity => activity.CompletionMessageId is null
                || !session.Messages.Any(message => message.Id == activity.CompletionMessageId
                    && message.Metadata.BackgroundResult is not null && message.Metadata.PendingInput is null)))
        {
            // This Final predates an outstanding result, so it is an interim answer,
            // not deferred completion attention. Consume its identity now: a background
            // refresh can retire the job before the parent result event is reduced.
            // A newer Final after delivered results remains eligible when a stale job
            // snapshot is subsequently retired.
            _lastObservedCompletedTurnOperatorInputKey = completedTurnKey;
            _unreadCompletedTurnOperatorInputKey = null;
        }

        _unreadPendingOperatorInputIdentities.RemoveWhere(identity => !presentPendingIdentities.Contains(identity));
        if (!IsInteractive)
        {
            _unreadPendingOperatorInputIdentities.RemoveWhere(identity => !visiblePendingIdentities.Contains(identity));
        }

        foreach (var identity in visiblePendingIdentities)
        {
            if (_observedPendingOperatorInputIdentities.Add(identity))
            {
                _unreadPendingOperatorInputIdentities.Add(identity);
            }
        }

        if (visiblePendingIdentities.Count > 0)
        {
            if (!AllowsOperatorInput)
            {
                _lastObservedCompletedTurnOperatorInputKey = completedTurnKey;
                _unreadCompletedTurnOperatorInputKey = null;
            }
            else if (completedTurnKey is not null
                && !string.Equals(_lastObservedCompletedTurnOperatorInputKey, completedTurnKey, StringComparison.Ordinal))
            {
                _lastObservedCompletedTurnOperatorInputKey = completedTurnKey;
                _unreadCompletedTurnOperatorInputKey = completedTurnKey;
            }
            else if (string.Equals(
                _visibleUnreadCompletedTurnOperatorInputKey,
                completedTurnKey,
                StringComparison.Ordinal))
            {
                // Pending input suppresses a completion that was already exposed. Only a
                // completion first observed while pending remains latent until resolution.
                _unreadCompletedTurnOperatorInputKey = null;
            }
        }
        else if (!AllowsOperatorInput)
        {
            _lastObservedCompletedTurnOperatorInputKey = completedTurnKey;
            _unreadCompletedTurnOperatorInputKey = null;
        }
        else if (completedTurnKey is null)
        {
            _unreadCompletedTurnOperatorInputKey = null;
        }
        else if (IsSessionReadyForCompletedTurnAcknowledgement(session)
            && !string.Equals(_lastObservedCompletedTurnOperatorInputKey, completedTurnKey, StringComparison.Ordinal))
        {
            _lastObservedCompletedTurnOperatorInputKey = completedTurnKey;
            _unreadCompletedTurnOperatorInputKey = completedTurnKey;
        }

        UpdateVisibleUnreadOperatorInput(session, actionablePending);
    }

    private void ResetUnreadOperatorInputObservation()
    {
        _hasObservedUnreadOperatorInputBaseline = false;
        _observedPendingOperatorInputIdentities.Clear();
        _unreadPendingOperatorInputIdentities.Clear();
        _visibleUnreadPendingOperatorInputIdentities.Clear();
        _lastObservedCompletedTurnOperatorInputKey = null;
        _unreadCompletedTurnOperatorInputKey = null;
        _visibleUnreadCompletedTurnOperatorInputKey = null;
        _unreadOperatorInputClearIdentity = null;
        _unreadOperatorInputGeneration++;
        _unreadOperatorInputClearTimer.Stop();
        SetHasUnreadOperatorInput(false);
    }

    private void UpdateVisibleUnreadOperatorInput(IOpenCodeSession session, OpenCodeActionablePendingSnapshot actionablePending)
    {
        var nextVisiblePending = actionablePending.Identities
            .Where(_unreadPendingOperatorInputIdentities.Contains)
            .ToHashSet();
        var nextVisibleCompletedTurn = nextVisiblePending.Count == 0
            && AllowsOperatorInput
            && string.Equals(_unreadCompletedTurnOperatorInputKey, ResolveLatestCompletedTurnKey(session), StringComparison.Ordinal)
            && IsSessionReadyForCompletedTurnAcknowledgement(session)
                ? _unreadCompletedTurnOperatorInputKey
                : null;

        if (_visibleUnreadPendingOperatorInputIdentities.SetEquals(nextVisiblePending)
            && string.Equals(_visibleUnreadCompletedTurnOperatorInputKey, nextVisibleCompletedTurn, StringComparison.Ordinal))
        {
            ScheduleUnreadOperatorInputClearIfSurfaceFocused();
            return;
        }

        _visibleUnreadPendingOperatorInputIdentities.Clear();
        _visibleUnreadPendingOperatorInputIdentities.UnionWith(nextVisiblePending);
        _visibleUnreadCompletedTurnOperatorInputKey = nextVisibleCompletedTurn;
        _unreadOperatorInputGeneration++;
        _unreadOperatorInputClearTimer.Stop();
        _unreadOperatorInputClearIdentity = null;
        SetHasUnreadOperatorInput(nextVisiblePending.Count > 0 || nextVisibleCompletedTurn is not null);
        ScheduleUnreadOperatorInputClearIfSurfaceFocused();
    }

    private void SetHasUnreadOperatorInput(bool value)
    {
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
        var identity = ResolveFocusedUnreadOperatorInputIdentity(_activeSession);
        if (!HasUnreadOperatorInput || !_isAttachedToVisualTree || identity is null)
        {
            _unreadOperatorInputClearTimer.Stop();
            _unreadOperatorInputClearIdentity = null;
            return;
        }

        if (_unreadOperatorInputClearTimer.IsEnabled
            && _unreadOperatorInputClearGeneration == _unreadOperatorInputGeneration)
        {
            if (_unreadOperatorInputClearIdentity == identity)
            {
                return;
            }
        }

        _unreadOperatorInputClearTimer.Stop();

        _unreadOperatorInputClearGeneration = _unreadOperatorInputGeneration;
        _unreadOperatorInputClearIdentity = identity;
        _unreadOperatorInputClearTimer.Start();
    }

    private void CancelUnreadOperatorInputClearTimer()
    {
        _unreadOperatorInputClearTimer.Stop();
        _unreadOperatorInputClearIdentity = null;
    }

    private void OnUnreadOperatorInputClearTimerTick(object? sender, EventArgs e)
    {
        _unreadOperatorInputClearTimer.Stop();
        var identity = _unreadOperatorInputClearIdentity;
        _unreadOperatorInputClearIdentity = null;
        if (identity is not { } target
            || !HasUnreadOperatorInput
            || _unreadOperatorInputClearGeneration != _unreadOperatorInputGeneration
            || !CanAcknowledgeUnreadOperatorInput(_activeSession, target))
        {
            return;
        }

        if (target.Kind == UnreadOperatorInputKind.CompletedTurn)
        {
            if (string.Equals(_unreadCompletedTurnOperatorInputKey, target.RequestId, StringComparison.Ordinal))
            {
                _unreadCompletedTurnOperatorInputKey = null;
            }
        }
        else
        {
            _unreadPendingOperatorInputIdentities.Remove(ToPendingIdentity(target));
        }

        if (_activeSession is not null)
        {
            UpdateVisibleUnreadOperatorInput(_activeSession, ResolveActionablePendingSnapshot(_activeSession));
        }
    }

    private UnreadOperatorInputIdentity? ResolveFocusedUnreadOperatorInputIdentity(IOpenCodeSession? session)
    {
        if (session is null)
        {
            return null;
        }

        var actionablePending = ResolveActionablePendingSnapshot(session);
        if (actionablePending.Approval is { } approval)
        {
            var identity = OpenCodeControlSubmissionRules.CreatePendingIdentity(approval);
            if (_visibleUnreadPendingOperatorInputIdentities.Contains(identity) && _approvalCard.IsKeyboardFocusWithin)
            {
                return ToUnreadIdentity(identity);
            }
        }

        if (actionablePending.Question is { } question)
        {
            var identity = OpenCodeControlSubmissionRules.CreatePendingIdentity(question);
            if (_visibleUnreadPendingOperatorInputIdentities.Contains(identity) && _questionCard.IsKeyboardFocusWithin)
            {
                return ToUnreadIdentity(identity);
            }
        }

        return _visibleUnreadCompletedTurnOperatorInputKey is { } completedTurnKey
            && IsSessionReadyForCompletedTurnAcknowledgement(session)
            && _composerTextBox.IsFocused
            ? new UnreadOperatorInputIdentity(UnreadOperatorInputKind.CompletedTurn, session.SessionId, completedTurnKey)
            : null;
    }

    private bool CanAcknowledgeUnreadOperatorInput(IOpenCodeSession? session, UnreadOperatorInputIdentity identity)
    {
        if (session is null)
        {
            return false;
        }

        return ResolveFocusedUnreadOperatorInputIdentity(session) == identity;
    }

    private static bool IsSessionReadyForCompletedTurnAcknowledgement(IOpenCodeSession session)
    {
        return session.State == OpenCodeSessionState.Ready
            && session.PendingApproval is null
            && session.PendingQuestion is null
            // This is the outstanding notification set, not historical job history.
            // Settled jobs can still be waiting to admit their result to the parent.
            && session is not IOpenCodeBackgroundActivitySession { BackgroundActivities.Count: > 0 }
            && session is not IOpenCodePendingInputSession { PendingInputs.Count: > 0 }
            && !session.Messages.Any(message => message.Metadata.PendingInput is not null);
    }

    private OpenCodeActionablePendingSnapshot ResolveActionablePendingSnapshot(IOpenCodeSession session)
    {
        return OpenCodeControlSubmissionRules.ResolveActionablePendingSnapshot(
            session,
            IsInteractive,
            AllowsMonitorChildSessionApprovalActions);
    }

    private static UnreadOperatorInputIdentity ToUnreadIdentity(OpenCodePendingInteractionIdentity identity)
    {
        return new UnreadOperatorInputIdentity(
            identity.Kind == OpenCodePendingInteractionKind.Approval
                ? UnreadOperatorInputKind.Approval
                : UnreadOperatorInputKind.Question,
            identity.SessionId,
            identity.RequestId);
    }

    private static OpenCodePendingInteractionIdentity ToPendingIdentity(UnreadOperatorInputIdentity identity)
    {
        return new OpenCodePendingInteractionIdentity(
            identity.Kind == UnreadOperatorInputKind.Approval
                ? OpenCodePendingInteractionKind.Approval
                : OpenCodePendingInteractionKind.Question,
            identity.SessionId,
            identity.RequestId);
    }

    private static string? ResolveLatestCompletedTurnKey(IOpenCodeSession session)
    {
        if (session is IOpenCodeTranscriptHistorySession historySession)
        {
            var rows = historySession.TranscriptBaseline.CurrentRows;
            string? summaryKey = null;
            for (var index = rows.Count - 1; index >= 0; index--)
            {
                var row = rows[index];
                if (row.Kind == OpenCodeTranscriptSemanticRowKind.Final
                    && row.Message.Role == OpenCodeMessageRole.Assistant)
                {
                    var completedTurnKey = CreateCompletedTurnKey(row.StableId, row.Message.Id);
                    if (!row.Message.Metadata.IsSummaryMessage)
                    {
                        return completedTurnKey;
                    }

                    summaryKey ??= completedTurnKey;
                    continue;
                }

                // A result is a new work boundary, never permission to reuse the Final
                // before it. A newer terminal summary retains its existing eligibility.
                if (row.Message.Metadata.BackgroundResult is not null
                    || row.Message.Parts.OfType<OpenCodeCompactionMessagePart>().Any()
                    || IsUserAuthoredPromptMessage(row.Message)
                    || (row.Message.Role == OpenCodeMessageRole.Assistant
                        && row.Kind is OpenCodeTranscriptSemanticRowKind.Ordinary
                            or OpenCodeTranscriptSemanticRowKind.Working))
                {
                    return summaryKey;
                }
            }

            return summaryKey;
        }

        var messages = session.Messages;
        var latestPromptIndex = FindLatestUserAuthoredPromptIndex(messages);
        if (latestPromptIndex < 0)
        {
            return null;
        }

        for (var index = messages.Count - 1; index > latestPromptIndex; index--)
        {
            var message = messages[index];
            if (message.Metadata.BackgroundResult is not null)
            {
                return null;
            }
            if (IsCompletedAssistantTurnMessage(message))
            {
                return CreateCompletedTurnKey(messages[latestPromptIndex].Id, message.Id);
            }
        }

        return null;
    }

    private static string CreateCompletedTurnKey(string completionOwnerId, string assistantMessageId)
    {
        return $"turn:{completionOwnerId}:{assistantMessageId}";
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
            && message.Metadata.Failure is null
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
        return message.Parts.Any(part => part is OpenCodeFileMessagePart or OpenCodeSkillMessagePart)
            || (textParts.Any(part => !string.IsNullOrWhiteSpace(part.Text))
                && textParts.All(part => !part.IsSynthetic && !part.IsCompactionContinue && !part.IsCompactionReplay));
    }
}
