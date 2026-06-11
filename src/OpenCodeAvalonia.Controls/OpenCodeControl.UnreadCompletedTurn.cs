using Avalonia.Automation;
using Avalonia.Controls;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl
{
    private const string UnreadCompletedTurnHelpText = "Unread completed turn waiting for operator input.";
    private const string SessionMenuDefaultHelpText = "Open session details and actions.";

    private void ObserveUnreadCompletedTurnFromSession(IOpenCodeSession session)
    {
        var nextKey = ResolveLatestCompletedTurnKey(session);
        if (!_hasObservedCompletedTurnBaseline)
        {
            _hasObservedCompletedTurnBaseline = true;
            _lastObservedCompletedTurnKey = nextKey;
            return;
        }

        if (!AllowsOperatorInput || !IsInteractive)
        {
            _lastObservedCompletedTurnKey = nextKey;
            SetHasUnreadCompletedTurn(false);
            return;
        }

        if (nextKey is null)
        {
            _lastObservedCompletedTurnKey = null;
            SetHasUnreadCompletedTurn(false);
            return;
        }

        if (string.Equals(_lastObservedCompletedTurnKey, nextKey, StringComparison.Ordinal))
        {
            ScheduleUnreadCompletedTurnClearIfComposerFocused();
            return;
        }

        if (!IsSessionReadyForUnreadCompletedTurnAcknowledgement(session))
        {
            return;
        }

        _lastObservedCompletedTurnKey = nextKey;
        SetHasUnreadCompletedTurn(true);
        ScheduleUnreadCompletedTurnClearIfComposerFocused();
    }

    private void ResetUnreadCompletedTurnObservation()
    {
        _hasObservedCompletedTurnBaseline = false;
        _lastObservedCompletedTurnKey = null;
        SetHasUnreadCompletedTurn(false);
    }

    private void SetHasUnreadCompletedTurn(bool value)
    {
        _unreadCompletedTurnGeneration++;
        _unreadCompletedTurnClearTimer.Stop();
        if (_hasUnreadCompletedTurn == value)
        {
            return;
        }

        SetAndRaise(HasUnreadCompletedTurnProperty, ref _hasUnreadCompletedTurn, value);
        _headerStatusDot.IsVisible = value;
        UpdateUnreadCompletedTurnAccessibility(value);
        RaiseOnUiThread(UnreadCompletedTurnStateChanged, new OpenCodeUnreadCompletedTurnStateChangedEventArgs(value));
    }

    private void UpdateUnreadCompletedTurnAccessibility(bool hasUnread)
    {
        AutomationProperties.SetHelpText(
            _sessionMenuButton,
            hasUnread
                ? $"{UnreadCompletedTurnHelpText} {SessionMenuDefaultHelpText}"
                : SessionMenuDefaultHelpText);
        ToolTip.SetTip(
            _sessionMenuButton,
            hasUnread
                ? $"Unread completed turn waiting\n{SessionMenuDefaultHelpText}"
                : "Session details and actions");
    }

    private void OnComposerFocusChanged(object? sender, EventArgs e)
    {
        ScheduleUnreadCompletedTurnClearIfComposerFocused();
    }

    private void ScheduleUnreadCompletedTurnClearIfComposerFocused()
    {
        if (!HasUnreadCompletedTurn
            || !_isAttachedToVisualTree
            || !CanUseUnreadCompletedTurnAcknowledgementPath(_activeSession)
            || !_composerTextBox.IsFocused)
        {
            _unreadCompletedTurnClearTimer.Stop();
            return;
        }

        if (_unreadCompletedTurnClearTimer.IsEnabled
            && _unreadCompletedTurnClearGeneration == _unreadCompletedTurnGeneration)
        {
            return;
        }

        _unreadCompletedTurnClearTimer.Stop();

        _unreadCompletedTurnClearGeneration = _unreadCompletedTurnGeneration;
        _unreadCompletedTurnClearTimer.Start();
    }

    private void CancelUnreadCompletedTurnClearTimer()
    {
        _unreadCompletedTurnClearTimer.Stop();
    }

    private void OnUnreadCompletedTurnClearTimerTick(object? sender, EventArgs e)
    {
        _unreadCompletedTurnClearTimer.Stop();
        if (HasUnreadCompletedTurn
            && _unreadCompletedTurnClearGeneration == _unreadCompletedTurnGeneration
            && CanUseUnreadCompletedTurnAcknowledgementPath(_activeSession)
            && _composerTextBox.IsFocused)
        {
            SetHasUnreadCompletedTurn(false);
        }
    }

    private bool CanUseUnreadCompletedTurnAcknowledgementPath(IOpenCodeSession? session)
    {
        return session is not null
            && AllowsOperatorInput
            && IsInteractive
            && IsSessionReadyForUnreadCompletedTurnAcknowledgement(session);
    }

    private static bool IsSessionReadyForUnreadCompletedTurnAcknowledgement(IOpenCodeSession session)
    {
        return session.State == OpenCodeSessionState.Ready
            && session.PendingApproval is null
            && session.PendingQuestion is null;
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
