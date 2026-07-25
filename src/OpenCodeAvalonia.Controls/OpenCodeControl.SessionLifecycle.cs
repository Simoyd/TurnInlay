using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl
{
    private readonly List<Visual> _presentationVisibilityAncestors = [];
    private bool _transcriptPresentationAttached;
    private bool _transcriptPresentationHandoffInProgress;
    private long _transcriptPresentationHandoffGeneration;
    private TranscriptPresentationHandoff? _activeTranscriptPresentationHandoff;

    private void EnsureCanAssignSession(IOpenCodeSession? session)
    {
        if (_activeSession is null || ReferenceEquals(_activeSession, session))
        {
            return;
        }

        throw new InvalidOperationException("ResetAsync() is required before replacing the active session.");
    }

    private void BindSession(IOpenCodeSession? session, bool ownsSession)
    {
        if (_activeSession is not null && !ReferenceEquals(_activeSession, session))
        {
            throw new InvalidOperationException("ResetAsync() is required before replacing the active session.");
        }

        if (ReferenceEquals(_activeSession, session))
        {
            _ownsSession = ownsSession;
            AttachTranscriptPresentationIfNeeded();
            QueueSyncFromSession(OpenCodeControlSyncScope.All);
            return;
        }

        if (_activeSession is not null)
        {
            _activeSession.Changed -= OnSessionChanged;
            DetachTranscriptPresentationIfNeeded(_activeSession);
        }

        var attachPresentation = _isAttachedToVisualTree
                                 && session is IOpenCodeTranscriptHistorySession;
        if (attachPresentation)
        {
            ((IOpenCodeTranscriptHistorySession)session!).AttachTranscriptPresentation(this);
        }

        _activeSession = session;
        _ownsSession = ownsSession;
        _transcriptPresentationAttached = attachPresentation;
        _transcriptPresentationHandoffInProgress = false;
        _activeTranscriptPresentationHandoff = null;
        ResetPublishedEventState();
        ResetHandledPendingRequestState();
        ClearQueuedSync();
        var approvalHistoryLoadVersion = InvalidateApprovalHistoryLoads();
        _shareConsentAccepted = false;
        ResetTranscriptInteractionState();
        ResetUnreadOperatorInputObservation();

        if (session is not null)
        {
            session.Changed += OnSessionChanged;
        }

        QueueSyncFromSession(OpenCodeControlSyncScope.All);
        _ = LoadApprovalHistoryForSessionAsync(session, approvalHistoryLoadVersion);
    }

    private (IOpenCodeSession? Session, bool OwnsSession) ResetBoundSession()
    {
        Interlocked.Increment(ref _lifecycleVersion);
        InvalidateApprovalHistoryLoads();
        ResetHostBridgeAwaitState();
        var previous = _activeSession;
        var previousOwnsSession = _ownsSession;

        if (previous is not null)
        {
            previous.Changed -= OnSessionChanged;
            DetachTranscriptPresentationIfNeeded(previous);
        }

        _activeSession = null;
        _ownsSession = false;
        _transcriptPresentationHandoffInProgress = false;
        _activeTranscriptPresentationHandoff = null;
        Interlocked.Increment(ref _transcriptPresentationHandoffGeneration);
        ResetPublishedEventState();
        ResetHandledPendingRequestState();
        ClearQueuedSync();
        _shareConsentAccepted = false;

        if (_session is not null)
        {
            SetAndRaise(SessionProperty, ref _session, null);
        }
        else
        {
            _session = null;
        }

        _composerTextBox.Text = string.Empty;
        ClearComposerAttachments();
        ClearComposerSuggestions();
        CloseCommandPalette();
        ClearPromptHistory();
        _selectedFileMentions.Clear();
        ResetTranscriptInteractionState();
        ResetUnreadOperatorInputObservation();
        _viewModel.ClearApprovalHistoryRecords();
        _viewModel.CloseApprovalsManager();
        _viewModel.ImportTranscriptPresentationState(null);
        _viewModel.SetStartupInProgress(false);
        _viewModel.SyncFromSession(EmptySessionInstance, OpenCodeControlSyncScope.All, Array.Empty<OpenCodeSessionBoundTask>(), EffectiveFeatureToggles(), DiagnosticsEnabled, AllowsOperatorInput, IsInteractive, AllowsMonitorChildSessionApprovalActions, HeaderTitle);
        UpdateRecordedUserMessageState(EmptySessionInstance.Messages);
        PublishChildSessionsIfChanged(Array.Empty<OpenCodeSessionReference>(), force: true);
        ApplyPropertyState();
        ResetTranscriptInteractionState();

        return (previous, previousOwnsSession);
    }

    private void QueueSyncFromSession(OpenCodeControlSyncScope scope)
    {
        if (scope == OpenCodeControlSyncScope.None)
        {
            return;
        }

        var shouldQueueBackground = false;
        var shouldQueueForeground = false;
        var canFlushForegroundInline = false;
        lock (_syncGate)
        {
            _queuedSyncScope |= scope;
            if (RequiresForegroundSyncPump(scope))
            {
                if (!_foregroundSyncQueued)
                {
                    _foregroundSyncQueued = true;
                    shouldQueueForeground = true;
                    canFlushForegroundInline = Dispatcher.UIThread.CheckAccess() && !_syncFlushInProgress;
                }
            }
            else if (!_backgroundSyncQueued && !_foregroundSyncQueued)
            {
                _backgroundSyncQueued = true;
                shouldQueueBackground = true;
            }
        }

        var startedDispatcherQueue = shouldQueueForeground || shouldQueueBackground;
        RecordControlSyncDiagnosticEvent(
            "sync-queued",
            scope,
            changeKind: null,
            startedDispatcherQueue: startedDispatcherQueue,
            messageCount: _activeSession?.Messages.Count);
        if (shouldQueueForeground)
        {
            if (canFlushForegroundInline)
            {
                FlushQueuedSyncFromSession(foreground: true);
            }
            else
            {
                PostSyncPump(foreground: true);
            }

            return;
        }

        if (shouldQueueBackground)
        {
            PostSyncPump(foreground: false);
        }
    }

    private void OnSessionChanged(object? sender, OpenCodeSessionChangedEventArgs e)
    {
        if (_isAttachedToVisualTree
            && !_transcriptPresentationHandoffInProgress
            && !_transcriptPresentationAttached
            && ReferenceEquals(sender, _activeSession)
            && sender is IOpenCodeTranscriptHistorySession history)
        {
            history.AttachTranscriptPresentation(this);
            _transcriptPresentationAttached = true;
        }

        var scope = MapSyncScope(e.Kind);
        if (scope == OpenCodeControlSyncScope.ToolActivity
            && sender is IOpenCodeSession changedSession
            && IsNoOpToolActivityPresentationChange(changedSession))
        {
            scope = OpenCodeControlSyncScope.None;
        }

        RecordControlSyncDiagnosticEvent(
            "session-changed",
            scope,
            e.Kind.ToString(),
            startedDispatcherQueue: null,
            messageCount: sender is IOpenCodeSession session ? session.Messages.Count : null);
        QueueSyncFromSession(scope);

        if (e.Kind.HasFlag(OpenCodeSessionChangeKind.Approval)
            && sender is IOpenCodeSession approvalSession
            && ReferenceEquals(approvalSession, _activeSession))
        {
            var approvalHistoryLoadVersion = InvalidateApprovalHistoryLoads();
            _ = LoadApprovalHistoryForSessionAsync(approvalSession, approvalHistoryLoadVersion);
        }
    }

    private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _isAttachedToVisualTree = true;
        AttachTranscriptPresentationIfNeeded();
        TrackPresentationVisibilityAncestors();
        EnsureTranscriptScrollViewer();
        _transcriptFollowQueued = false;
        QueueTranscriptAutoFollow();
        Dispatcher.UIThread.Post(() => FollowTranscriptToBottomIfNeeded(), DispatcherPriority.Loaded);
        DispatcherTimer.RunOnce(() =>
        {
            if (_transcriptBottomLocked && !_transcriptUserScrollActive)
            {
                FollowTranscriptToBottomIfNeeded();
            }
        }, TimeSpan.FromMilliseconds(100), DispatcherPriority.Background);
        _ = QueueDelayedInitialTranscriptFollowAsync();
        UpdateThinkingAnimation();
        QueueStartupBackdropRefresh();
        ScheduleAutomaticStartup();
    }

    private async Task QueueDelayedInitialTranscriptFollowAsync()
    {
        await Task.Delay(75).ConfigureAwait(false);
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (_transcriptBottomLocked && !_transcriptUserScrollActive)
            {
                _transcriptFollowQueued = false;
                QueueTranscriptAutoFollow();
            }
        });
    }

    private void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _isAttachedToVisualTree = false;
        DetachTranscriptPresentationIfNeeded(_activeSession);
        UntrackPresentationVisibilityAncestors();
        ResetSelectedCompactionPresentation();
        RunUiAction(DrainPresentationAsync);
        _thinkingAnimationTimer.Stop();
        _startupOverlayHideTimer.Stop();
        CancelUnreadOperatorInputClearTimer();
        ClearStartupBackdropSnapshot();
    }

    private void AttachTranscriptPresentationIfNeeded()
    {
        if (!_isAttachedToVisualTree
            || _transcriptPresentationHandoffInProgress
            || _transcriptPresentationAttached
            || _activeSession is not IOpenCodeTranscriptHistorySession history)
        {
            return;
        }

        history.AttachTranscriptPresentation(this);
        _transcriptPresentationAttached = true;
    }

    private void DetachTranscriptPresentationIfNeeded(IOpenCodeSession? session)
    {
        if (!_transcriptPresentationAttached)
        {
            return;
        }

        if (session is IOpenCodeTranscriptHistorySession history)
        {
            history.DetachTranscriptPresentation(this);
        }

        _transcriptPresentationAttached = false;
    }

    private TranscriptPresentationHandoff? BeginTranscriptPresentationHandoff(IOpenCodeSession session)
    {
        if (!ReferenceEquals(_activeSession, session)
            || session is not IOpenCodeTranscriptHistorySession history)
        {
            return null;
        }

        if (_activeTranscriptPresentationHandoff is not null)
        {
            throw new InvalidOperationException("Another transcript presentation lifecycle handoff is already active.");
        }

        var handoff = new TranscriptPresentationHandoff(
            Interlocked.Increment(ref _transcriptPresentationHandoffGeneration),
            session,
            history,
            session.SessionId,
            session.State,
            Interlocked.Read(ref _lifecycleVersion),
            _transcriptPresentationAttached);
        _activeTranscriptPresentationHandoff = handoff;
        _transcriptPresentationHandoffInProgress = true;
        return handoff;
    }

    private void EndTranscriptPresentationHandoff(
        TranscriptPresentationHandoff handoff,
        bool restoreAttachment)
    {
        if (!_transcriptPresentationHandoffInProgress
            || _activeTranscriptPresentationHandoff is not { } active
            || active.Generation != handoff.Generation)
        {
            return;
        }

        _activeTranscriptPresentationHandoff = null;
        _transcriptPresentationHandoffInProgress = false;
        if (restoreAttachment
            && handoff.WasPresentationAttached
            && _isAttachedToVisualTree
            && !_shutdownCts.IsCancellationRequested
            && ReferenceEquals(_activeSession, handoff.Session))
        {
            handoff.History.AttachTranscriptPresentation(this);
            _transcriptPresentationAttached = true;
        }
        else
        {
            _transcriptPresentationAttached = false;
        }
    }

    private bool IsCurrentTranscriptPresentationHandoff(TranscriptPresentationHandoff handoff) =>
        _activeTranscriptPresentationHandoff is { } active
        && active.Generation == handoff.Generation
        && ReferenceEquals(_activeSession, handoff.Session)
        && handoff.LifecycleVersion == Interlocked.Read(ref _lifecycleVersion);

    private async Task DrainTranscriptPresentationHandoffAsync(TranscriptPresentationHandoff handoff)
    {
        await handoff.History.DrainPresentationAsync().ConfigureAwait(false);
        Task renderDrain = Task.CompletedTask;
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (_activeTranscriptPresentationHandoff is { } active
                && active.Generation == handoff.Generation)
            {
                var summaries = EnumerateCompactionSummaries().ToArray();
                foreach (var summary in summaries)
                {
                    _viewModel.DiscardNestedTranscriptExpansionState(summary.Messages);
                }
                renderDrain = _viewModel.RetireMessageRenderStatesAsync(
                    summaries.SelectMany(static summary => summary.Messages).Select(static message => message.Id));
                ResetSelectedCompactionPresentation();
            }
        });
        await renderDrain.ConfigureAwait(false);
    }

    private async Task RestoreTranscriptPresentationHandoffAfterFailureAsync(
        TranscriptPresentationHandoff handoff,
        bool allowPrecommitRecovery)
    {
        var recoverable = false;
        var handoffStillOwned = false;
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            handoffStillOwned = _activeTranscriptPresentationHandoff is { } active
                && active.Generation == handoff.Generation;
            if (!handoffStillOwned)
            {
                return;
            }

            recoverable = allowPrecommitRecovery
                && IsTranscriptPresentationHandoffRecoverable(handoff);
        });

        if (!handoffStillOwned)
        {
            return;
        }

        if (!recoverable)
        {
            try
            {
                await DrainTranscriptPresentationHandoffAsync(handoff).ConfigureAwait(false);
            }
            catch
            {
                // Preserve the transition failure while the final bookkeeping below
                // still follows the Runtime's already-destructive lifecycle state.
            }
        }

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (!IsCurrentTranscriptPresentationHandoff(handoff))
            {
                return;
            }

            recoverable = allowPrecommitRecovery
                && IsTranscriptPresentationHandoffRecoverable(handoff);
            EndTranscriptPresentationHandoff(handoff, recoverable);
            if (!recoverable)
            {
                ResetSelectedCompactionPresentation();
                _viewModel.ImportTranscriptPresentationState(null);
            }
            QueueSyncFromSession(OpenCodeControlSyncScope.All);
        });
    }

    private bool IsTranscriptPresentationHandoffRecoverable(TranscriptPresentationHandoff handoff) =>
        !_shutdownCts.IsCancellationRequested
        && ReferenceEquals(_activeSession, handoff.Session)
        && handoff.LifecycleVersion == Interlocked.Read(ref _lifecycleVersion)
        && !string.IsNullOrWhiteSpace(handoff.SessionId)
        && string.Equals(handoff.Session.SessionId, handoff.SessionId, StringComparison.Ordinal)
        && handoff.Session.State == handoff.State;

    private readonly record struct TranscriptPresentationHandoff(
        long Generation,
        IOpenCodeSession Session,
        IOpenCodeTranscriptHistorySession History,
        string SessionId,
        OpenCodeSessionState State,
        long LifecycleVersion,
        bool WasPresentationAttached);

    private void TrackPresentationVisibilityAncestors()
    {
        UntrackPresentationVisibilityAncestors();
        _presentationVisibilityAncestors.Add(this);
        _presentationVisibilityAncestors.AddRange(this.GetVisualAncestors());
        foreach (var visual in _presentationVisibilityAncestors)
        {
            visual.PropertyChanged += OnPresentationVisibilityPropertyChanged;
        }
    }

    private void UntrackPresentationVisibilityAncestors()
    {
        foreach (var visual in _presentationVisibilityAncestors)
        {
            visual.PropertyChanged -= OnPresentationVisibilityPropertyChanged;
        }

        _presentationVisibilityAncestors.Clear();
    }

    private void OnPresentationVisibilityPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != Visual.IsVisibleProperty || IsEffectivelyVisible)
        {
            return;
        }

        ResetSelectedCompactionPresentation();
        RunUiAction(DrainPresentationAsync);
    }

    private void OnChromeRootSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        QueueStartupBackdropRefresh();
    }


    private void PostSyncPump(bool foreground)
    {
        if (foreground)
        {
            Dispatcher.UIThread.Post(() => FlushQueuedSyncFromSession(foreground: true));
            return;
        }

        Dispatcher.UIThread.Post(
            () => FlushQueuedSyncFromSession(foreground: false),
            DispatcherPriority.Background);
    }

    private void FlushQueuedSyncFromSession(bool foreground)
    {
        OpenCodeControlSyncScope scope;
        lock (_syncGate)
        {
            if (foreground)
            {
                _foregroundSyncQueued = false;
            }
            else
            {
                _backgroundSyncQueued = false;
            }

            scope = _queuedSyncScope;
            _queuedSyncScope = OpenCodeControlSyncScope.None;
            if (scope != OpenCodeControlSyncScope.None)
            {
                _syncFlushInProgress = true;
            }
        }

        if (scope == OpenCodeControlSyncScope.None)
        {
            return;
        }

        try
        {
            RecordControlSyncDiagnosticEvent(
                "flush-start",
                scope,
                changeKind: null,
                startedDispatcherQueue: null,
                messageCount: _activeSession?.Messages.Count);
            SyncFromSession(scope);
            RecordControlSyncDiagnosticEvent(
                "sync-applied",
                scope,
                changeKind: null,
                startedDispatcherQueue: null,
                messageCount: _activeSession?.Messages.Count);
            RecordControlPresentationDiagnosticEvent("sync-applied", scope);
            QueueRenderPriorityPresentationDiagnostic(scope);
        }
        finally
        {
            lock (_syncGate)
            {
                _syncFlushInProgress = false;
            }
        }

        RepostQueuedSyncIfNeeded();
    }

    private void RepostQueuedSyncIfNeeded()
    {
        var shouldQueueBackground = false;
        var shouldQueueForeground = false;
        lock (_syncGate)
        {
            if (_queuedSyncScope == OpenCodeControlSyncScope.None)
            {
                return;
            }

            if (RequiresForegroundSyncPump(_queuedSyncScope))
            {
                if (!_foregroundSyncQueued)
                {
                    _foregroundSyncQueued = true;
                    shouldQueueForeground = true;
                }
            }
            else if (!_backgroundSyncQueued && !_foregroundSyncQueued)
            {
                _backgroundSyncQueued = true;
                shouldQueueBackground = true;
            }
        }

        if (shouldQueueForeground)
        {
            PostSyncPump(foreground: true);
        }
        else if (shouldQueueBackground)
        {
            PostSyncPump(foreground: false);
        }
    }

    private static bool RequiresForegroundSyncPump(OpenCodeControlSyncScope scope)
    {
        return (scope & ~(OpenCodeControlSyncScope.Transcript | OpenCodeControlSyncScope.ToolActivity)) != OpenCodeControlSyncScope.None;
    }

    private static bool IsTranscriptOnlyStreamingSync(OpenCodeControlSyncScope scope)
    {
        return scope == OpenCodeControlSyncScope.Transcript;
    }

    private void RecordControlSyncDiagnosticEvent(
        string phase,
        OpenCodeControlSyncScope scope,
        string? changeKind,
        bool? startedDispatcherQueue,
        int? messageCount)
    {
        var now = DateTimeOffset.UtcNow;
        lock (_syncDiagnosticGate)
        {
            var elapsedSinceSessionChanged = _lastSessionChangedDiagnosticUtc == DateTimeOffset.MinValue
                ? null
                : (double?)(now - _lastSessionChangedDiagnosticUtc).TotalMilliseconds;
            var elapsedSinceSyncQueued = _lastSyncQueuedDiagnosticUtc == DateTimeOffset.MinValue
                ? null
                : (double?)(now - _lastSyncQueuedDiagnosticUtc).TotalMilliseconds;
            _syncDiagnosticEvents.Enqueue(new OpenCodeControlSyncDiagnosticEvent(
                ++_syncDiagnosticSequence,
                now,
                phase,
                scope.ToString(),
                changeKind,
                Dispatcher.UIThread.CheckAccess(),
                startedDispatcherQueue,
                messageCount,
                elapsedSinceSessionChanged,
                elapsedSinceSyncQueued));
            while (_syncDiagnosticEvents.Count > MaxControlSyncDiagnosticEvents)
            {
                _syncDiagnosticEvents.Dequeue();
            }

            if (string.Equals(phase, "session-changed", StringComparison.Ordinal))
            {
                _lastSessionChangedDiagnosticUtc = now;
            }
            else if (string.Equals(phase, "sync-queued", StringComparison.Ordinal))
            {
                _lastSyncQueuedDiagnosticUtc = now;
            }
        }
    }

    private void SyncFromSession(OpenCodeControlSyncScope scope)
    {
        var focusedSelectedMessageId = scope.HasFlag(OpenCodeControlSyncScope.Transcript)
            ? GetFocusedSelectedTranscriptMessageId()
            : null;
        ReasoningFocusRestoreRequest? reasoningFocusRequest = null;
        var reasoningFocusGeneration = 0L;
        if (scope.HasFlag(OpenCodeControlSyncScope.Transcript))
        {
            reasoningFocusGeneration = ++_reasoningFocusRestoreGeneration;
            reasoningFocusRequest = GetFocusedReasoningRestoreRequest();
        }
        var compactionFocusRequest = scope.HasFlag(OpenCodeControlSyncScope.Transcript)
            ? GetFocusedCompactionRestoreRequest()
            : null;

        var toolFocusGeneration = ++_toolFocusRestoreGeneration;
        var toolFocusRequest = scope.HasFlag(OpenCodeControlSyncScope.Transcript)
            || scope.HasFlag(OpenCodeControlSyncScope.ToolActivity)
            || scope.HasFlag(OpenCodeControlSyncScope.TaskProgress)
                ? GetFocusedToolRestoreRequest()
                : null;

        var activeSession = _activeSession;
        if (activeSession is null)
        {
            _viewModel.SyncFromSession(EmptySessionInstance, scope, Array.Empty<OpenCodeSessionBoundTask>(), EffectiveFeatureToggles(), DiagnosticsEnabled, AllowsOperatorInput, IsInteractive, AllowsMonitorChildSessionApprovalActions, HeaderTitle);
            UpdateRecordedUserMessageState(EmptySessionInstance.Messages);
            PublishPendingInteractionStateIfChanged(null, null, force: false);
            PublishChildSessionsIfChanged(Array.Empty<OpenCodeSessionReference>(), scope.HasFlag(OpenCodeControlSyncScope.Capabilities));
            PublishChildTaskLifecyclesIfChanged(Array.Empty<OpenCodeChildTaskLifecycle>(), force: true);
            PublishSessionBoundTasksIfChanged(Array.Empty<OpenCodeSessionBoundTask>(), force: true);
            ApplyPropertyState();
            return;
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.Transcript)
            || scope.HasFlag(OpenCodeControlSyncScope.State)
            || scope.HasFlag(OpenCodeControlSyncScope.Capabilities))
        {
            var presentationDrain = BeginPresentationDrainIfInvalid(out var startedPresentationDrain);
            if (presentationDrain is not null)
            {
                if (startedPresentationDrain)
                {
                    _ = ResumeSyncAfterPresentationDrainAsync(presentationDrain, scope);
                }

                return;
            }
        }

        IReadOnlyList<OpenCodeChildTaskLifecycle>? childTaskLifecycles = null;
        IReadOnlyList<OpenCodeSessionBoundTask>? normalizedSessionBoundTasks = null;
        if (scope.HasFlag(OpenCodeControlSyncScope.Transcript) || scope.HasFlag(OpenCodeControlSyncScope.ToolActivity) || scope.HasFlag(OpenCodeControlSyncScope.Capabilities))
        {
            childTaskLifecycles = activeSession is IOpenCodeChildTaskLifecycleSession lifecycleSession
                ? lifecycleSession.ChildTaskLifecycles
                : Array.Empty<OpenCodeChildTaskLifecycle>();
            normalizedSessionBoundTasks = NormalizeSessionBoundTasks(ProjectSessionBoundTasks(activeSession, childTaskLifecycles));
        }

        _viewModel.SyncFromSession(activeSession, scope, normalizedSessionBoundTasks ?? _lastPublishedSessionBoundTasks, EffectiveFeatureToggles(), DiagnosticsEnabled, AllowsOperatorInput, IsInteractive, AllowsMonitorChildSessionApprovalActions, HeaderTitle);
        ExpandWorkingPresentationContainingFocusedSelection(focusedSelectedMessageId);
        RemapTranscriptViewportAnchorToWorkingPresentation();
        RestoreReasoningFocus(reasoningFocusRequest, reasoningFocusGeneration);
        RestoreToolFocus(toolFocusRequest, toolFocusGeneration);
        RestoreCompactionFocus(compactionFocusRequest);
        _lastToolActivityPresentationFingerprint = CreateToolActivityPresentationFingerprint(activeSession);
        UpdateRecordedUserMessageState(activeSession.Messages);
        if (scope.HasFlag(OpenCodeControlSyncScope.Transcript)
            || scope.HasFlag(OpenCodeControlSyncScope.State)
            || scope.HasFlag(OpenCodeControlSyncScope.Capabilities)
            || scope.HasFlag(OpenCodeControlSyncScope.Approval)
            || scope.HasFlag(OpenCodeControlSyncScope.Question))
        {
            ObserveUnreadOperatorInputFromSession(activeSession);
        }
        if (scope.HasFlag(OpenCodeControlSyncScope.Capabilities) || scope.HasFlag(OpenCodeControlSyncScope.Transcript))
        {
            PublishChildSessionsIfChanged(activeSession.Capabilities.ChildSessions, force: false);
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.Transcript) || scope.HasFlag(OpenCodeControlSyncScope.ToolActivity) || scope.HasFlag(OpenCodeControlSyncScope.Capabilities))
        {
            PublishChildTaskLifecyclesIfChanged(childTaskLifecycles ?? Array.Empty<OpenCodeChildTaskLifecycle>(), force: false);
            PublishNormalizedSessionBoundTasksIfChanged(normalizedSessionBoundTasks ?? Array.Empty<OpenCodeSessionBoundTask>(), force: false);
        }

        ApplyPropertyState();

        if (scope.HasFlag(OpenCodeControlSyncScope.Transcript)
            || scope.HasFlag(OpenCodeControlSyncScope.ToolActivity)
            || scope.HasFlag(OpenCodeControlSyncScope.TaskProgress))
        {
            QueueTranscriptAutoFollow();
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.State)
            && (!_hasPublishedState
                || _lastPublishedState != activeSession.State
                || !string.Equals(_lastPublishedStatusText, activeSession.StatusText, StringComparison.Ordinal)))
        {
            _hasPublishedState = true;
            _lastPublishedState = activeSession.State;
            _lastPublishedStatusText = activeSession.StatusText;
            RaiseOnUiThread(SessionStateChanged, new OpenCodeSessionStateChangedEventArgs(activeSession.State, activeSession.StatusText));
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.Error))
        {
            if (string.IsNullOrWhiteSpace(activeSession.LastError))
            {
                _lastRaisedErrorText = null;
            }
            else if (!string.Equals(_lastRaisedErrorText, activeSession.LastError, StringComparison.Ordinal))
            {
                _lastRaisedErrorText = activeSession.LastError;
                RaiseOnUiThread(ErrorRaised, new OpenCodeErrorRaisedEventArgs(activeSession.LastError));
            }
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.Approval))
        {
            PublishPendingInteractionStateIfChanged(activeSession, force: false);

            var approval = OpenCodeControlSubmissionRules.ResolveActionablePendingSnapshot(
                activeSession,
                IsInteractive,
                allowMonitorChildSessionApprovalActions: false).Approval;
            var approvalRequestId = CreatePublishedPendingRequestKey(approval?.SessionId, approval?.RequestId);
            if (_lastPublishedApprovalRequestId != approvalRequestId)
            {
                _lastPublishedApprovalRequestId = approvalRequestId;
                if (approval is not null)
                {
                    RaiseOnUiThread(ApprovalRequested, new OpenCodeApprovalRequestedEventArgs(approval, null, ShouldRoutePendingRequestsToHostBridge));
                }
            }

            if (approval is null)
            {
                _handledApprovalRequestId = null;
            }
            else if (ShouldRoutePendingRequestsToHostBridge && _handledApprovalRequestId != approvalRequestId)
            {
                _handledApprovalRequestId = approvalRequestId;
                _ = HandleApprovalThroughHostBridgeAsync(activeSession, approval);
            }
        }

        if (scope.HasFlag(OpenCodeControlSyncScope.Question))
        {
            PublishPendingInteractionStateIfChanged(activeSession, force: false);

            var question = OpenCodeControlSubmissionRules.ResolveActionablePendingSnapshot(
                activeSession,
                IsInteractive,
                allowMonitorChildSessionApprovalActions: false).Question;
            var questionRequestId = CreatePublishedPendingRequestKey(question?.SessionId, question?.RequestId);
            if (_lastPublishedQuestionRequestId != questionRequestId)
            {
                _lastPublishedQuestionRequestId = questionRequestId;
                if (question is not null)
                {
                    RaiseOnUiThread(ApprovalRequested, new OpenCodeApprovalRequestedEventArgs(null, question, ShouldRoutePendingRequestsToHostBridge));
                }
            }

            if (question is null)
            {
                _handledQuestionRequestId = null;
            }
            else if (ShouldRoutePendingRequestsToHostBridge && _handledQuestionRequestId != questionRequestId)
            {
                _handledQuestionRequestId = questionRequestId;
                _ = HandleQuestionThroughHostBridgeAsync(activeSession, question);
            }
        }
    }

    private async Task ResumeSyncAfterPresentationDrainAsync(Task presentationDrain, OpenCodeControlSyncScope scope)
    {
        try
        {
            await presentationDrain.ConfigureAwait(false);
        }
        finally
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (ReferenceEquals(_presentationPreSyncDrainTask, presentationDrain))
                {
                    _presentationPreSyncDrainTask = null;
                }

                QueueSyncFromSession(scope);
            });
        }
    }

    private ToolFocusRestoreRequest? GetFocusedToolRestoreRequest()
    {
        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        return focused is Button
        {
            CommandParameter: OpenCodeToolDetailViewItem tool,
            Name: "ToolDetailToggleButton",
        }
            ? new ToolFocusRestoreRequest(tool.ExpansionKey, focused)
            : null;
    }

    private void RestoreToolFocus(ToolFocusRestoreRequest? request, long generation)
    {
        if (request is null)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (generation != _toolFocusRestoreGeneration)
            {
                return;
            }

            var target = this.GetVisualDescendants()
                .OfType<Button>()
                .FirstOrDefault(candidate => candidate.Name == "ToolDetailToggleButton"
                    && candidate.CommandParameter is OpenCodeToolDetailViewItem tool
                    && string.Equals(tool.ExpansionKey, request.ExpansionKey, StringComparison.Ordinal));
            if (target is null)
            {
                return;
            }

            var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
            if (ReferenceEquals(focused, target))
            {
                return;
            }

            if (focused is not null && !ReferenceEquals(focused, request.OriginalFocusedElement))
            {
                return;
            }

            target.Focus();
        }, DispatcherPriority.Loaded);
    }

    private sealed record ToolFocusRestoreRequest(
        string ExpansionKey,
        IInputElement OriginalFocusedElement);

    private CompactionFocusRestoreRequest? GetFocusedCompactionRestoreRequest()
    {
        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        return focused is Button
        {
            CommandParameter: OpenCodeCompactionSummaryViewItem summary,
            Name: "CompactionSummaryToggleButton",
        }
            ? new CompactionFocusRestoreRequest(summary.ExpansionKey, focused)
            : null;
    }

    private void RestoreCompactionFocus(CompactionFocusRestoreRequest? request)
    {
        if (request is null) return;
        Dispatcher.UIThread.Post(() =>
        {
            var target = this.GetVisualDescendants()
                .OfType<Button>()
                .FirstOrDefault(candidate => candidate.Name == "CompactionSummaryToggleButton"
                    && candidate.CommandParameter is OpenCodeCompactionSummaryViewItem summary
                    && string.Equals(summary.ExpansionKey, request.ExpansionKey, StringComparison.Ordinal));
            var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
            if (target is not null
                && !ReferenceEquals(focused, target)
                && (focused is null || ReferenceEquals(focused, request.OriginalFocusedElement)))
            {
                target.Focus();
            }
        }, DispatcherPriority.Loaded);
    }

    private sealed record CompactionFocusRestoreRequest(
        string ExpansionKey,
        IInputElement OriginalFocusedElement);

    private ReasoningFocusRestoreRequest? GetFocusedReasoningRestoreRequest()
    {
        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        if (focused is Button
        {
            CommandParameter: OpenCodeReasoningViewItem reasoning,
            Name: "ReasoningDetailToggleButton",
        })
        {
            return new ReasoningFocusRestoreRequest(reasoning.ExpansionKey, ReasoningFocusRole.Disclosure, focused);
        }

        if (focused is Button
            {
                DataContext: OpenCodeReasoningViewItem copyReasoning,
                Name: "ReasoningCopyButton",
            })
        {
            return new ReasoningFocusRestoreRequest(copyReasoning.ExpansionKey, ReasoningFocusRole.Copy, focused);
        }

        if (focused is SelectableTextBlock
            {
                DataContext: OpenCodeTranscriptBlockViewItem { Reasoning: { } bodyReasoning },
                Name: "ReasoningBodyText",
            })
        {
            return new ReasoningFocusRestoreRequest(bodyReasoning.ExpansionKey, ReasoningFocusRole.Body, focused);
        }

        return null;
    }

    private void RestoreReasoningFocus(ReasoningFocusRestoreRequest? request, long generation)
    {
        if (request is null)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (generation != _reasoningFocusRestoreGeneration)
            {
                return;
            }

            var target = FindReasoningFocusTarget(request);
            if (target is null)
            {
                return;
            }

            var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
            if (ReferenceEquals(focused, target))
            {
                return;
            }

            if (focused is not null && !ReferenceEquals(focused, request.OriginalFocusedElement))
            {
                return;
            }

            target.Focus();
        }, DispatcherPriority.Loaded);
    }

    private Control? FindReasoningFocusTarget(ReasoningFocusRestoreRequest request)
    {
        return request.Role switch
        {
            ReasoningFocusRole.Disclosure => this.GetVisualDescendants()
                .OfType<Button>()
                .FirstOrDefault(candidate => candidate.Name == "ReasoningDetailToggleButton"
                    && candidate.CommandParameter is OpenCodeReasoningViewItem reasoning
                    && string.Equals(reasoning.ExpansionKey, request.ExpansionKey, StringComparison.Ordinal)),
            ReasoningFocusRole.Copy => this.GetVisualDescendants()
                .OfType<Button>()
                .FirstOrDefault(candidate => candidate.Name == "ReasoningCopyButton"
                    && candidate.DataContext is OpenCodeReasoningViewItem reasoning
                    && string.Equals(reasoning.ExpansionKey, request.ExpansionKey, StringComparison.Ordinal)),
            ReasoningFocusRole.Body => this.GetVisualDescendants()
                .OfType<SelectableTextBlock>()
                .FirstOrDefault(candidate => candidate.Name == "ReasoningBodyText"
                    && candidate.DataContext is OpenCodeTranscriptBlockViewItem { Reasoning: { } reasoning }
                    && string.Equals(reasoning.ExpansionKey, request.ExpansionKey, StringComparison.Ordinal)),
            _ => null,
        };
    }

    private enum ReasoningFocusRole
    {
        Disclosure,
        Copy,
        Body,
    }

    private sealed record ReasoningFocusRestoreRequest(
        string ExpansionKey,
        ReasoningFocusRole Role,
        IInputElement OriginalFocusedElement);

    private void PublishPendingInteractionStateIfChanged(OpenCodeApprovalRequest? approval, OpenCodeQuestionRequest? question, bool force)
    {
        var hasApproval = approval is not null;
        var hasQuestion = question is not null;
        if (!force
            && _hasPublishedPassivePendingInteractionState
            && _lastPublishedHasPendingApprovalRequest == hasApproval
            && _lastPublishedHasPendingQuestionRequest == hasQuestion)
        {
            return;
        }

        _hasPublishedPassivePendingInteractionState = true;
        _lastPublishedHasPendingApprovalRequest = hasApproval;
        _lastPublishedHasPendingQuestionRequest = hasQuestion;
        RaiseOnUiThread(PendingInteractionStateChanged, new OpenCodePendingInteractionStateChangedEventArgs(hasApproval, hasQuestion));
    }

    private void PublishPendingInteractionStateIfChanged(IOpenCodeSession session, bool force)
    {
        PublishPendingInteractionStateIfChanged(
            OpenCodeControlSubmissionRules.ResolvePendingApproval(session),
            OpenCodeControlSubmissionRules.ResolvePendingQuestion(session),
            force);
    }

    private void UpdateRecordedUserMessageState(IReadOnlyList<OpenCodeMessage> messages)
    {
        var hasRecordedUserMessage = messages.Any(static message => message.Role == OpenCodeMessageRole.User);
        if (_hasRecordedUserMessage == hasRecordedUserMessage)
        {
            return;
        }

        SetAndRaise(HasRecordedUserMessageProperty, ref _hasRecordedUserMessage, hasRecordedUserMessage);
        RaiseOnUiThread(RecordedUserMessageStateChanged, EventArgs.Empty);
    }

    private bool ShouldRoutePendingRequestsToHostBridge => IsInteractive && RoutePendingRequestsToHostBridge && HostBridge is not null;

    private static bool SamePendingApproval(OpenCodeApprovalRequest? left, OpenCodeApprovalRequest right)
    {
        return left is not null
            && string.Equals(left.RequestId, right.RequestId, StringComparison.Ordinal)
            && string.Equals(left.SessionId, right.SessionId, StringComparison.Ordinal);
    }

    private static bool SamePendingQuestion(OpenCodeQuestionRequest? left, OpenCodeQuestionRequest right)
    {
        return left is not null
            && string.Equals(left.RequestId, right.RequestId, StringComparison.Ordinal)
            && string.Equals(left.SessionId, right.SessionId, StringComparison.Ordinal);
    }

    private static PendingRequestIdentity? CreatePublishedPendingRequestKey(string? sessionId, string? requestId)
    {
        if (string.IsNullOrWhiteSpace(requestId))
        {
            return null;
        }

        return new PendingRequestIdentity(
            string.IsNullOrWhiteSpace(sessionId) ? null : sessionId.Trim(),
            requestId.Trim());
    }

    private readonly record struct PendingRequestIdentity(string? SessionId, string RequestId);

    private static OpenCodeControlSyncScope MapSyncScope(OpenCodeSessionChangeKind changeKind)
    {
        if (changeKind == OpenCodeSessionChangeKind.None)
        {
            return OpenCodeControlSyncScope.None;
        }

        var scope = OpenCodeControlSyncScope.None;
        if (changeKind.HasFlag(OpenCodeSessionChangeKind.State))
        {
            scope |= OpenCodeControlSyncScope.State;
        }

        if (changeKind.HasFlag(OpenCodeSessionChangeKind.Transcript))
        {
            scope |= OpenCodeControlSyncScope.Transcript;
        }

        if (changeKind.HasFlag(OpenCodeSessionChangeKind.Approval))
        {
            scope |= OpenCodeControlSyncScope.Approval | OpenCodeControlSyncScope.Question | OpenCodeControlSyncScope.State;
        }

        if (changeKind.HasFlag(OpenCodeSessionChangeKind.Question))
        {
            scope |= OpenCodeControlSyncScope.Approval | OpenCodeControlSyncScope.Question | OpenCodeControlSyncScope.State;
        }

        if (changeKind.HasFlag(OpenCodeSessionChangeKind.ToolActivity))
        {
            scope |= OpenCodeControlSyncScope.ToolActivity;
        }

        if (changeKind.HasFlag(OpenCodeSessionChangeKind.TaskProgress))
        {
            scope |= OpenCodeControlSyncScope.TaskProgress;
        }

        if (changeKind.HasFlag(OpenCodeSessionChangeKind.Capabilities))
        {
            scope |= OpenCodeControlSyncScope.Capabilities | OpenCodeControlSyncScope.Transcript;
        }

        if (changeKind.HasFlag(OpenCodeSessionChangeKind.Children))
        {
            scope |= OpenCodeControlSyncScope.Capabilities | OpenCodeControlSyncScope.Transcript;
        }

        if (changeKind.HasFlag(OpenCodeSessionChangeKind.Error))
        {
            scope |= OpenCodeControlSyncScope.Error | OpenCodeControlSyncScope.State;
        }

        if (changeKind.HasFlag(OpenCodeSessionChangeKind.Title))
        {
            scope |= OpenCodeControlSyncScope.Title;
        }

        if (scope == OpenCodeControlSyncScope.None
            && (changeKind & ~OpenCodeSessionChangeKind.SessionCatalog) != OpenCodeSessionChangeKind.None)
        {
            return OpenCodeControlSyncScope.All;
        }

        return scope;
    }

    private void ClearQueuedSync()
    {
        lock (_syncGate)
        {
            _queuedSyncScope = OpenCodeControlSyncScope.None;
            _backgroundSyncQueued = false;
            _foregroundSyncQueued = false;
            _syncFlushInProgress = false;
        }
    }

    private void ResetHandledPendingRequestState()
    {
        _handledApprovalRequestId = null;
        _handledQuestionRequestId = null;
    }

    private void ResetPublishedEventState()
    {
        _hasPublishedState = false;
        _lastPublishedStatusText = null;
        _lastRaisedErrorText = null;
        _lastPublishedApprovalRequestId = null;
        _lastPublishedQuestionRequestId = null;
        _lastPublishedChildSessions = Array.Empty<OpenCodeSessionReference>();
        _lastPublishedChildTaskLifecycles = Array.AsReadOnly(Array.Empty<OpenCodeChildTaskLifecycle>());
        _lastPublishedSessionBoundTasks = Array.AsReadOnly(Array.Empty<OpenCodeSessionBoundTask>());
        _lastToolActivityPresentationFingerprint = null;
        _startedSessionBoundTaskKeys.Clear();
        _finishedSessionBoundTaskKeys.Clear();
    }

    private bool IsNoOpToolActivityPresentationChange(IOpenCodeSession session)
    {
        lock (_syncGate)
        {
            if (_queuedSyncScope != OpenCodeControlSyncScope.None || _foregroundSyncQueued || _backgroundSyncQueued || _syncFlushInProgress)
            {
                return false;
            }
        }

        var previous = _lastToolActivityPresentationFingerprint;
        return previous is not null
               && string.Equals(previous, CreateToolActivityPresentationFingerprint(session), StringComparison.Ordinal);
    }

    private static string CreateToolActivityPresentationFingerprint(IOpenCodeSession session)
    {
        var builder = new System.Text.StringBuilder();
        AppendFingerprintValue(builder, "tool-activities");
        foreach (var activity in session.ToolActivities)
        {
            AppendFingerprintValue(builder, activity.CallId);
            AppendFingerprintValue(builder, activity.ToolName);
            AppendFingerprintValue(builder, ((int)activity.Status).ToString(System.Globalization.CultureInfo.InvariantCulture));
            AppendFingerprintValue(builder, activity.Title);
            AppendFingerprintValue(builder, activity.Summary);
            AppendFingerprintValue(builder, activity.SourceMessageId);
            AppendFingerprintValue(builder, activity.Timestamp.UtcTicks.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        AppendFingerprintValue(builder, "child-lifecycles");
        if (session is IOpenCodeChildTaskLifecycleSession lifecycleSession)
        {
            foreach (var lifecycle in lifecycleSession.ChildTaskLifecycles)
            {
                AppendFingerprintValue(builder, lifecycle.ParentSessionId);
                AppendFingerprintValue(builder, lifecycle.SourceMessageId);
                AppendFingerprintValue(builder, lifecycle.ToolCallId);
                AppendFingerprintValue(builder, ((int)lifecycle.Status).ToString(System.Globalization.CultureInfo.InvariantCulture));
                AppendFingerprintValue(builder, ((int)lifecycle.Authority).ToString(System.Globalization.CultureInfo.InvariantCulture));
                AppendFingerprintValue(builder, lifecycle.OriginAgent);
                AppendFingerprintValue(builder, ((int)lifecycle.OriginAgentProvenance).ToString(System.Globalization.CultureInfo.InvariantCulture));
                AppendFingerprintValue(builder, ((int)lifecycle.InputAgentProvenance).ToString(System.Globalization.CultureInfo.InvariantCulture));
                AppendFingerprintValue(builder, lifecycle.OriginBackground?.ToString(System.Globalization.CultureInfo.InvariantCulture));
                AppendFingerprintValue(builder, lifecycle.VerifiedDescription);
                AppendFingerprintValue(builder, ((int)lifecycle.InputClassification).ToString(System.Globalization.CultureInfo.InvariantCulture));
                AppendFingerprintValue(builder, lifecycle.ChildTurnMessageId);
                AppendFingerprintValue(builder, lifecycle.InvocationActivityAuthorized.ToString(System.Globalization.CultureInfo.InvariantCulture));
                AppendFingerprintValue(builder, lifecycle.ChildSession.SessionId);
                AppendFingerprintValue(builder, lifecycle.ChildSession.ParentSessionId);
                AppendFingerprintValue(builder, lifecycle.ChildSession.Title);
                AppendFingerprintValue(builder, lifecycle.ChildSession.Description);
                AppendFingerprintValue(builder, lifecycle.ChildSession.Agent);
                AppendFingerprintValue(builder, lifecycle.ChildSession.Model?.ProviderId);
                AppendFingerprintValue(builder, lifecycle.ChildSession.Model?.ModelId);
                AppendFingerprintValue(builder, lifecycle.ChildSession.Model?.Variant);
                AppendFingerprintValue(builder, lifecycle.ChildSession.SourceMessageId);
                AppendFingerprintValue(builder, lifecycle.ChildSession.SourceToolCallId);
                AppendFingerprintValue(builder, lifecycle.ChildSession.TaskOriginAmbiguous.ToString(System.Globalization.CultureInfo.InvariantCulture));
                if (lifecycle.ChildSession.TaskOrigin is { } origin)
                {
                    AppendFingerprintValue(builder, origin.ParentSessionId);
                    AppendFingerprintValue(builder, origin.SourceMessageId);
                    AppendFingerprintValue(builder, origin.ToolCallId);
                    AppendFingerprintValue(builder, origin.ChildSessionId);
                    AppendFingerprintValue(builder, origin.ChildTurnMessageId);
                    AppendFingerprintValue(builder, origin.Agent);
                    AppendFingerprintValue(builder, ((int)origin.AgentProvenance).ToString(System.Globalization.CultureInfo.InvariantCulture));
                    AppendFingerprintValue(builder, origin.Background.ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
            }
        }

        AppendFingerprintValue(builder, "child-summaries");
        if (session is IOpenCodeChildTaskActivitySession activitySession)
        {
            foreach (var pair in activitySession.ChildTaskActivitySummaries
                         .OrderBy(static pair => pair.Key.ParentSessionId, StringComparer.Ordinal)
                         .ThenBy(static pair => pair.Key.SourceMessageId, StringComparer.Ordinal)
                         .ThenBy(static pair => pair.Key.ToolCallId, StringComparer.Ordinal))
            {
                AppendFingerprintValue(builder, pair.Key.ParentSessionId);
                AppendFingerprintValue(builder, pair.Key.SourceMessageId);
                AppendFingerprintValue(builder, pair.Key.ToolCallId);
                AppendTaskActivitySummaryFingerprint(builder, pair.Value);
            }
        }

        return builder.ToString();
    }

    private static void AppendTaskActivitySummaryFingerprint(System.Text.StringBuilder builder, OpenCodeTaskActivitySummary summary)
    {
        AppendFingerprintValue(builder, ((int)summary.Kind).ToString(System.Globalization.CultureInfo.InvariantCulture));
        AppendFingerprintValue(builder, summary.ToolName);
        AppendFingerprintValue(builder, summary.Title);
        AppendFingerprintValue(builder, ((int)summary.Status).ToString(System.Globalization.CultureInfo.InvariantCulture));
        AppendFingerprintValue(builder, summary.ToolCallCount?.ToString(System.Globalization.CultureInfo.InvariantCulture));
        AppendFingerprintValue(builder, summary.Duration?.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));
        AppendFingerprintValue(builder, summary.RetryAttempt?.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    private static void AppendFingerprintValue(System.Text.StringBuilder builder, string? value)
    {
        value ??= string.Empty;
        builder.Append('|');
        builder.Append(value.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.Append(':');
        builder.Append(value);
    }

    private OpenCodeFeatureToggles EffectiveFeatureToggles()
    {
        if (IsInteractive)
        {
            return FeatureToggles;
        }

        return FeatureToggles with
        {
            ShowAgentPicker = false,
            ShowModelPicker = false,
            ShowVariantPicker = false,
            ShowSlashCommands = false,
            ShowAgentMentions = false,
            ShowFileMentions = false,
            ShowShellCommands = false,
            ShowRuntimeActions = false,
        };
    }

    private void PublishChildSessionsIfChanged(IReadOnlyList<OpenCodeSessionReference> childSessions, bool force)
    {
        var normalized = childSessions
            .Where(static session => !string.IsNullOrWhiteSpace(session.SessionId))
            .GroupBy(static session => session.SessionId, StringComparer.Ordinal)
            .Select(static group => group.First())
            .ToArray();
        if (!force && ChildSessionListsEqual(_lastPublishedChildSessions, normalized))
        {
            return;
        }

        _lastPublishedChildSessions = normalized;
        RaiseOnUiThread(ChildSessionsChanged, new OpenCodeChildSessionsChangedEventArgs(normalized));
    }

    private static bool ChildSessionListsEqual(IReadOnlyList<OpenCodeSessionReference> left, IReadOnlyList<OpenCodeSessionReference> right)
    {
        return left.Count == right.Count
            && left.Zip(right).All(pair => Equals(pair.First, pair.Second));
    }

    private void PublishChildTaskLifecyclesIfChanged(IReadOnlyList<OpenCodeChildTaskLifecycle> childTaskLifecycles, bool force)
    {
        var normalized = childTaskLifecycles
            .Where(static lifecycle => !string.IsNullOrWhiteSpace(lifecycle.ParentSessionId)
                && !string.IsNullOrWhiteSpace(lifecycle.SourceMessageId)
                && !string.IsNullOrWhiteSpace(lifecycle.ToolCallId)
                && (lifecycle.Authority == OpenCodeTaskBindingAuthority.VerifiedCompletedReceipt
                    ? lifecycle.Status == OpenCodeToolStatus.Completed && string.IsNullOrWhiteSpace(lifecycle.ChildSession.SessionId)
                    : !string.IsNullOrWhiteSpace(lifecycle.ChildSession.SessionId)))
            .Select(static lifecycle => lifecycle.Authority == OpenCodeTaskBindingAuthority.VerifiedCompletedReceipt
                ? lifecycle with
                {
                    ChildSession = new OpenCodeSessionReference(
                        string.Empty,
                        lifecycle.ParentSessionId.Trim(),
                        null,
                        null,
                        null,
                        null,
                        lifecycle.SourceMessageId.Trim(),
                        lifecycle.ToolCallId.Trim()),
                }
                : lifecycle)
            .GroupBy(static lifecycle => (
                TaskKey: new OpenCodeSessionBoundTaskKey(lifecycle.ParentSessionId.Trim(), lifecycle.SourceMessageId.Trim(), lifecycle.ToolCallId.Trim()),
                ChildSessionId: lifecycle.ChildSession.SessionId.Trim()))
            .Select(static group => group.Last())
            .ToArray();
        if (!force && ChildTaskLifecycleListsEqual(_lastPublishedChildTaskLifecycles, normalized))
        {
            return;
        }

        _lastPublishedChildTaskLifecycles = Array.AsReadOnly(normalized);
        RaiseOnUiThread(ChildTaskLifecyclesChanged, new OpenCodeChildTaskLifecyclesChangedEventArgs(_lastPublishedChildTaskLifecycles));
    }

    private static bool ChildTaskLifecycleListsEqual(IReadOnlyList<OpenCodeChildTaskLifecycle> left, IReadOnlyList<OpenCodeChildTaskLifecycle> right)
    {
        return left.Count == right.Count
            && left.Zip(right).All(pair => ChildTaskLifecyclesEqual(pair.First, pair.Second));
    }

    private static bool ChildTaskLifecyclesEqual(OpenCodeChildTaskLifecycle left, OpenCodeChildTaskLifecycle right)
    {
        return Equals(left.ChildSession, right.ChildSession)
            && string.Equals(left.ParentSessionId, right.ParentSessionId, StringComparison.Ordinal)
            && string.Equals(left.SourceMessageId, right.SourceMessageId, StringComparison.Ordinal)
            && string.Equals(left.ToolCallId, right.ToolCallId, StringComparison.Ordinal)
            && left.Status == right.Status
            && left.Authority == right.Authority
            && string.Equals(left.OriginAgent, right.OriginAgent, StringComparison.Ordinal)
            && left.OriginAgentProvenance == right.OriginAgentProvenance
            && left.InputAgentProvenance == right.InputAgentProvenance
            && left.OriginBackground == right.OriginBackground
            && string.Equals(left.VerifiedDescription, right.VerifiedDescription, StringComparison.Ordinal)
            && left.InputClassification == right.InputClassification
            && string.Equals(left.ChildTurnMessageId, right.ChildTurnMessageId, StringComparison.Ordinal)
            && left.InvocationActivityAuthorized == right.InvocationActivityAuthorized;
    }

    private void PublishSessionBoundTasksIfChanged(IReadOnlyList<OpenCodeSessionBoundTask> tasks, bool force)
    {
        PublishNormalizedSessionBoundTasksIfChanged(NormalizeSessionBoundTasks(tasks), force);
    }

    private void PublishNormalizedSessionBoundTasksIfChanged(IReadOnlyList<OpenCodeSessionBoundTask> normalizedTasks, bool force)
    {
        var normalized = normalizedTasks.ToArray();
        if (!force && SessionBoundTaskListsEqual(_lastPublishedSessionBoundTasks, normalized))
        {
            return;
        }

        _lastPublishedSessionBoundTasks = Array.AsReadOnly(normalized);

        foreach (var task in normalized)
        {
            var key = task.TaskKey;
            if (task.CanPublishTaskEvents && task.Status == OpenCodeToolStatus.Running && _startedSessionBoundTaskKeys.Add(key))
            {
                RaiseOnUiThread(TaskStarted, new OpenCodeTaskStartedEventArgs(task));
            }
            else if (task.CanPublishTaskEvents && task.IsFinished && _startedSessionBoundTaskKeys.Contains(key) && _finishedSessionBoundTaskKeys.Add(key))
            {
                RaiseOnUiThread(TaskFinished, new OpenCodeTaskFinishedEventArgs(task));
            }
        }
    }

    private static IReadOnlyList<OpenCodeSessionBoundTask> NormalizeSessionBoundTasks(IReadOnlyList<OpenCodeSessionBoundTask> tasks)
    {
        return tasks
            .Where(static task => IsValidSessionBoundTask(task)
                && task.Authority is OpenCodeTaskBindingAuthority.ExactLiveOrigin or OpenCodeTaskBindingAuthority.VerifiedCompletedReceipt)
            .GroupBy(static task => task.TaskKey)
            .Where(static group => group.Select(task => task.ChildSession.SessionId).Distinct(StringComparer.Ordinal).Count() == 1)
            .Select(static group => group.Last())
            .OrderBy(static task => task.Timestamp)
            .ToArray();
    }

    private static IReadOnlyList<OpenCodeSessionBoundTask> ProjectSessionBoundTasks(
        IOpenCodeSession session,
        IReadOnlyList<OpenCodeChildTaskLifecycle> childTaskLifecycles)
    {
        if (childTaskLifecycles.Count == 0 || string.IsNullOrWhiteSpace(session.SessionId))
        {
            return Array.Empty<OpenCodeSessionBoundTask>();
        }

        var activitySummariesByTaskKey = session is IOpenCodeChildTaskActivitySession activitySession
            ? activitySession.ChildTaskActivitySummaries
            : new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>();
        var toolParts = OpenCodeTaskToolPartIndex.Create(session.Messages);
        var projected = new List<OpenCodeSessionBoundTask>();
        foreach (var lifecycle in childTaskLifecycles)
        {
            if (TryCreateSessionBoundTask(session.SessionId, lifecycle, toolParts, activitySummariesByTaskKey, out var task))
            {
                projected.Add(task);
            }
        }

        return projected
            .OrderBy(task => GetSessionBoundTaskSourceOrder(task, toolParts.SourceOrder))
            .ToArray();
    }

    private static int GetSessionBoundTaskSourceOrder(OpenCodeSessionBoundTask task, IReadOnlyDictionary<OpenCodeToolKey, int> toolPartOrderByKey)
    {
        return toolPartOrderByKey.TryGetValue(new OpenCodeToolKey(task.SourceMessageId, task.ToolCallId), out var order)
            ? order
            : int.MaxValue;
    }

    private static bool TryCreateSessionBoundTask(
        string activeSessionId,
        OpenCodeChildTaskLifecycle lifecycle,
        OpenCodeTaskToolPartIndex toolParts,
        IReadOnlyDictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary> activitySummariesByTaskKey,
        out OpenCodeSessionBoundTask task)
    {
        task = null!;
        var eligibility = OpenCodeSessionBoundTaskEligibilityEvaluator.Evaluate(activeSessionId, lifecycle, toolParts);
        if (!eligibility.IsEligible || eligibility.Source is null)
        {
            return false;
        }

        var source = eligibility.Source;
        var taskKey = new OpenCodeSessionBoundTaskKey(
            lifecycle.ParentSessionId.Trim(),
            lifecycle.SourceMessageId.Trim(),
            lifecycle.ToolCallId.Trim());
        var childSession = eligibility.IsVerifiedReceipt
            ? new OpenCodeSessionReference(
                string.Empty,
                taskKey.ParentSessionId,
                null,
                null,
                null,
                null,
                taskKey.SourceMessageId,
                taskKey.ToolCallId)
            : lifecycle.ChildSession with
            {
                SessionId = lifecycle.ChildSession.SessionId.Trim(),
                ParentSessionId = taskKey.ParentSessionId,
                SourceMessageId = taskKey.SourceMessageId,
                SourceToolCallId = taskKey.ToolCallId,
            };
        task = new OpenCodeSessionBoundTask(
            taskKey,
            childSession,
            source.ToolPart.Status,
            source.ToolPart.Title,
            source.ToolPart.Input,
            source.ToolPart.Summary,
            source.ToolPart.ErrorText,
            lifecycle.Timestamp,
            OpenCodeTaskActivitySummaryProjection.SelectForTask(lifecycle, eligibility.InputClassification, activitySummariesByTaskKey))
        {
            Authority = lifecycle.Authority,
            OriginAgent = lifecycle.OriginAgent,
            OriginAgentProvenance = lifecycle.OriginAgentProvenance,
            InputAgentProvenance = eligibility.InputAgentProvenance,
            OriginBackground = lifecycle.OriginBackground,
            VerifiedDescription = lifecycle.VerifiedDescription,
            InputClassification = eligibility.InputClassification,
            ChildTurnMessageId = lifecycle.ChildTurnMessageId,
            InvocationActivityAuthorized = lifecycle.InvocationActivityAuthorized,
        };
        return true;
    }

    private static bool IsValidSessionBoundTask(OpenCodeSessionBoundTask task)
    {
        if (string.IsNullOrWhiteSpace(task.ParentSessionId)
            || string.IsNullOrWhiteSpace(task.SourceMessageId)
            || string.IsNullOrWhiteSpace(task.ToolCallId))
        {
            return false;
        }

        if (task.Authority == OpenCodeTaskBindingAuthority.VerifiedCompletedReceipt)
        {
            return task.Status == OpenCodeToolStatus.Completed
                && string.IsNullOrWhiteSpace(task.ChildSession.SessionId);
        }

        return !string.IsNullOrWhiteSpace(task.ChildSession.SessionId)
            && !string.IsNullOrWhiteSpace(task.ChildSession.ParentSessionId)
            && string.Equals(task.ParentSessionId, task.ChildSession.ParentSessionId, StringComparison.Ordinal)
            && string.Equals(task.SourceMessageId, task.ChildSession.SourceMessageId, StringComparison.Ordinal)
            && string.Equals(task.ToolCallId, task.ChildSession.SourceToolCallId, StringComparison.Ordinal);
    }

    private static bool SessionBoundTaskListsEqual(IReadOnlyList<OpenCodeSessionBoundTask> left, IReadOnlyList<OpenCodeSessionBoundTask> right)
    {
        return left.Count == right.Count
            && left.Zip(right).All(pair => Equals(pair.First, pair.Second));
    }

    private void ResetHostBridgeAwaitState()
    {
        Interlocked.Increment(ref _hostBridgeVersion);
        var previous = _hostBridgeCts;
        _hostBridgeCts = new CancellationTokenSource();
        previous.Cancel();
    }

    private (IOpenCodeHostBridge HostBridge, long Version, CancellationToken CancellationToken)? CaptureHostBridgeInvocation()
    {
        if (!IsInteractive)
        {
            return null;
        }

        var hostBridge = HostBridge;
        return hostBridge is null
            ? null
            : (hostBridge, Interlocked.Read(ref _hostBridgeVersion), _hostBridgeCts.Token);
    }

    private async Task HandleApprovalThroughHostBridgeAsync(IOpenCodeSession originatingSession, OpenCodeApprovalRequest request)
    {
        var invocation = CaptureHostBridgeInvocation();
        if (invocation is null)
        {
            return;
        }

        try
        {
            var (hostBridge, version, cancellationToken) = invocation.Value;
            var decision = await hostBridge.RequestApprovalAsync(request, cancellationToken).WaitAsync(cancellationToken).ConfigureAwait(false);
            if (version == Interlocked.Read(ref _hostBridgeVersion)
                && IsInteractive
                && ReferenceEquals(originatingSession, _activeSession)
                && SamePendingApproval(OpenCodeControlSubmissionRules.ResolvePendingApproval(originatingSession), request))
            {
                if (OpenCodeControlSubmissionRules.IsRoutedPendingApproval(originatingSession, request)
                    && originatingSession is IOpenCodeRoutedPendingInteractionSession routedSession)
                {
                    await routedSession.RespondToRoutedApprovalAsync(request, decision, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    await originatingSession.RespondToApprovalAsync(decision, cancellationToken).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException) when (invocation.Value.CancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            RaiseError(ex);
        }
    }

    private async Task HandleQuestionThroughHostBridgeAsync(IOpenCodeSession originatingSession, OpenCodeQuestionRequest request)
    {
        var invocation = CaptureHostBridgeInvocation();
        if (invocation is null)
        {
            return;
        }

        try
        {
            var (hostBridge, version, cancellationToken) = invocation.Value;
            var response = await hostBridge.RequestQuestionAsync(request, cancellationToken).WaitAsync(cancellationToken).ConfigureAwait(false);
            if (version == Interlocked.Read(ref _hostBridgeVersion)
                && IsInteractive
                && ReferenceEquals(originatingSession, _activeSession)
                && SamePendingQuestion(OpenCodeControlSubmissionRules.ResolvePendingQuestion(originatingSession), request))
            {
                if (OpenCodeControlSubmissionRules.IsRoutedPendingQuestion(originatingSession, request)
                    && originatingSession is IOpenCodeRoutedPendingInteractionSession routedSession)
                {
                    await routedSession.RespondToRoutedQuestionAsync(request, response, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    await originatingSession.RespondToQuestionAsync(response, cancellationToken).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException) when (invocation.Value.CancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            RaiseError(ex);
        }
    }

    private void RaiseError(Exception ex)
    {
        if (_activeSession is null)
        {
            PostOnUiThread(() =>
            {
                if (!_viewModel.HasError || !string.Equals(_viewModel.ErrorText, ex.Message, StringComparison.Ordinal))
                {
                    _viewModel.SetControlStatus("Error", ex.Message);
                }

                ApplyPropertyState();
            });
        }

        RaiseOnUiThread(ErrorRaised, new OpenCodeErrorRaisedEventArgs(ex.Message));
    }

    private void RaiseOnUiThread(EventHandler? handler, EventArgs args)
    {
        if (handler is null)
        {
            return;
        }

        PostOnUiThread(() => handler(this, args));
    }

    private void RaiseOnUiThread<TEventArgs>(EventHandler<TEventArgs>? handler, TEventArgs args)
    {
        if (handler is null)
        {
            return;
        }

        PostOnUiThread(() => handler(this, args));
    }

    private static void PostOnUiThread(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            action();
            return;
        }

        Dispatcher.UIThread.Post(action);
    }

    private async Task RaiseOnUiThreadAsync(EventHandler? handler, EventArgs args)
    {
        if (handler is null)
        {
            return;
        }

        await RunOnUiThreadAsync(() => handler(this, args)).ConfigureAwait(false);
    }

    private async Task RaiseOnUiThreadAsync<TEventArgs>(EventHandler<TEventArgs>? handler, TEventArgs args)
    {
        if (handler is null)
        {
            return;
        }

        await RunOnUiThreadAsync(() => handler(this, args)).ConfigureAwait(false);
    }

    private static void RunOnUiThread(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            action();
            return;
        }

        Dispatcher.UIThread.InvokeAsync(action).GetAwaiter().GetResult();
    }

    private static T RunOnUiThread<T>(Func<T> action)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            return action();
        }

        return Dispatcher.UIThread.InvokeAsync(action).GetAwaiter().GetResult();
    }

    private static async Task RunOnUiThreadAsync(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            action();
            return;
        }

        await Dispatcher.UIThread.InvokeAsync(action);
    }

    private void RunUiAction(Func<Task> action)
    {
        _ = RunUiActionAsync(action);
    }

    private async Task RunUiActionAsync(Func<Task> action)
    {
        try
        {
            await action().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            RaiseError(ex);
        }
    }

    private IOpenCodeSession EnsureSession()
    {
        if (_activeSession is null)
        {
            throw new InvalidOperationException("There is no active session bound to the control.");
        }

        return _activeSession;
    }
}
