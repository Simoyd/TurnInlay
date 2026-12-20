using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Dispatcher = Avalonia.Threading.Dispatcher;
using System.Text.Json;
using TurnInlay.Core;

namespace TurnInlay.Controls;

public partial class AgentSessionView
{
    private void OnClearSessionErrorClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { IsKeyboardFocusWithin: true } && !_composerTextBox.Focus())
        {
            _sessionMenuButton.Focus();
        }

        _viewModel.DismissErrorNotice();
    }

    private void OnSubmitClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        RunUiAction(SubmitComposerDraftAsync);
    }

    private void OnAttachClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        RunUiAction(() => RunComposerImportAsync(AttachFilesAsync));
    }

    private sealed record ComposerImportOperation(long Lifecycle, string? SessionId);
    private ComposerImportOperation? _composerImportOperation;
    private bool IsCurrentComposerImport(ComposerImportOperation? operation) => operation is not null
        && ReferenceEquals(operation, _composerImportOperation)
        && operation.Lifecycle == Interlocked.Read(ref _lifecycleVersion)
        && (operation.SessionId is null || operation.SessionId == _activeSession?.SessionId)
        && !_shutdownCts.IsCancellationRequested;
    private bool IsComposerImportPending => IsCurrentComposerImport(_composerImportOperation);

    private async Task RunComposerImportAsync(Func<ComposerImportOperation, Task> import)
    {
        if (IsComposerImportPending || !AllowsOperatorInput || !_viewModel.HasNoPendingInteraction) return;
        var operation = new ComposerImportOperation(Interlocked.Read(ref _lifecycleVersion), _activeSession?.SessionId);
        _composerImportOperation = operation;
        ApplyPropertyState();
        try { await import(operation).ConfigureAwait(false); }
        catch when (!IsCurrentComposerImport(operation)) { }
        finally
        {
            await this.Dispatcher.InvokeAsync(() =>
            {
                if (ReferenceEquals(_composerImportOperation, operation)) _composerImportOperation = null;
                ApplyPropertyState();
            });
        }
    }

    private async Task SubmitComposerDraftAsync()
    {
        if (IsComposerImportPending) return;
        if (_viewModel.HasPendingApproval || _viewModel.HasPendingQuestion)
        {
            ClearComposerSuggestions();
            return;
        }

        var submittedDraft = CaptureComposerDraft();
        var text = submittedDraft.Text;
        if (!submittedDraft.HasContent) return;
        var capturedSubmission = new TurnInlayPromptSubmission(text, [])
        {
            Parts = submittedDraft.Parts, Model = _viewModel.DraftModel,
            Agent = _viewModel.DraftAgent, Variant = _viewModel.DraftModel?.Variant,
        };
        var targetRevision = _viewModel.DraftTargetRevision;
        var lifecycle = Interlocked.Read(ref _lifecycleVersion);
        var sourceSession = _activeSession;
        var submittedDraftVersion = _composerDraftVersion;
        await EnsureAutomaticStartupAsync().ConfigureAwait(false);
        if (sourceSession is not null && (lifecycle != Interlocked.Read(ref _lifecycleVersion) || !ReferenceEquals(sourceSession, _activeSession)))
            throw new OperationCanceledException("The originating composer session was retired.");
        lifecycle = Interlocked.Read(ref _lifecycleVersion);
        var historyEntry = CreatePromptHistoryEntry(submittedDraft);
        var isExactCompactCommand = IsExactEnabledCompactCommand(text);

        var restoreSubmittedDraft = false;
        var restoreVersion = 0L;
        await this.Dispatcher.InvokeAsync(() =>
        {
            if (_composerDraftVersion != submittedDraftVersion || lifecycle != Interlocked.Read(ref _lifecycleVersion))
            {
                return;
            }

            restoreSubmittedDraft = true;
            if (isExactCompactCommand)
            {
                ClearSubmittedComposerCommandText();
            }
            else
            {
                ClearSubmittedComposerDraft();
            }
            restoreVersion = _composerDraftVersion;
        });

        try
        {
            await SubmitComposerInputAsync(capturedSubmission).ConfigureAwait(false);
        }
        catch
        {
            if (restoreSubmittedDraft)
            {
                await this.Dispatcher.InvokeAsync(() =>
                {
                    if (lifecycle != Interlocked.Read(ref _lifecycleVersion)) return;
                    if (isExactCompactCommand)
                    {
                        RestoreSubmittedComposerCommandTextIfUnchanged(submittedDraft.Text, restoreVersion);
                    }
                    else
                    {
                        RestoreSubmittedComposerDraftIfUnchanged(submittedDraft, restoreVersion);
                    }
                });
            }
            throw;
        }

        await this.Dispatcher.InvokeAsync(() =>
        {
            if (lifecycle != Interlocked.Read(ref _lifecycleVersion)) return;
            if (historyEntry is not null) _viewModel.AcceptDraftTarget(targetRevision);
            if (historyEntry is not null)
            {
                AddPromptHistoryEntry(historyEntry);
            }
        });
    }

    private void ClearSubmittedComposerDraft()
    {
        ApplyEditableDraft(TurnInlayEditablePrompt.Empty);
        ClearComposerSuggestions();
        ResetPromptHistoryNavigation();
    }

    private void ClearSubmittedComposerCommandText()
    {
        _composerTextBox.Text = string.Empty;
        ClearComposerSuggestions();
        ResetPromptHistoryNavigation();
    }

    private void RestoreSubmittedComposerCommandTextIfUnchanged(string text, long restoreVersion)
    {
        if (_composerDraftVersion != restoreVersion)
        {
            return;
        }

        _composerTextBox.Text = text;
        _composerTextBox.CaretIndex = text.Length;
        _composerTextBox.SelectionStart = text.Length;
        _composerTextBox.SelectionEnd = text.Length;
        ResetPromptHistoryNavigation();
    }

    private void RestoreSubmittedComposerDraftIfUnchanged(TurnInlayEditablePrompt submittedDraft, long restoreVersion)
    {
        if (_composerDraftVersion != restoreVersion)
        {
            return;
        }

        ApplyEditableDraft(submittedDraft);
        ResetPromptHistoryNavigation();
    }

    private async Task SubmitComposerInputAsync(TurnInlayPromptSubmission submission)
    {
        var text = submission.Text;
        if (!submission.HasContent)
        {
            return;
        }

        await EnsureAutomaticStartupAsync().ConfigureAwait(false);
        var isActiveRunFollowUp = IsActiveRunFollowUpComposerMode();
        if (TryParseSlashCommandInput(text, out var commandName, out var commandArguments))
        {
            if (isActiveRunFollowUp)
            {
                throw new InvalidOperationException("Slash commands and runtime actions cannot be sent as active-run follow-ups.");
            }

            if (string.IsNullOrWhiteSpace(commandArguments) && TryGetEnabledControlBuiltinCommand(commandName, out var controlBuiltin))
            {
                await ExecuteControlBuiltinCommandAsync(controlBuiltin.Kind).ConfigureAwait(false);
                return;
            }

            if (string.IsNullOrWhiteSpace(commandArguments) && TryGetEnabledRuntimeActionCommand(commandName, out var actionOption, out _))
            {
                await ExecuteRuntimeActionAsync(actionOption.Kind).ConfigureAwait(false);
                return;
            }

            if (TryGetEnabledRuntimeCommand(commandName, out _))
            {
                await ExecuteCommandAsync(new TurnInlayCommandInvocation(commandName, commandArguments)
                {
                    Parts = TurnInlayEditablePrompts.ForCommand(new(text, submission.Parts.Concat(submission.Attachments.Select(TurnInlayEditablePrompts.File)).ToArray()), text.Length - commandArguments.Length),
                    Model = submission.Model, Agent = submission.Agent, Variant = submission.Variant,
                }).ConfigureAwait(false);
                return;
            }
        }

        if (TryParseShellCommandInput(text, out var shellCommand))
        {
            if (isActiveRunFollowUp)
            {
                throw new InvalidOperationException("Shell commands cannot be sent as active-run follow-ups.");
            }

            if (_viewModel.ShowShellCommands && _activeSession is ITurnInlayShellCommandSession)
            {
                await ExecuteShellCommandAsync(new TurnInlayShellCommandInvocation(shellCommand) { Model = submission.Model, Agent = submission.Agent }).ConfigureAwait(false);
                return;
            }
        }

        if (isActiveRunFollowUp)
        {
            await SubmitActiveRunFollowUpAsync(submission).ConfigureAwait(false);
        }
        else
        {
            await SubmitPromptAsync(submission).ConfigureAwait(false);
        }
    }

    private bool IsActiveRunFollowUpComposerMode()
    {
        return _activeSession is not null && AgentSessionViewSubmissionRules.CanSubmitActiveRunPromptFollowUp(_activeSession);
    }

    private async Task AttachFilesAsync(ComposerImportOperation operation)
    {
        var storageProvider = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storageProvider is null || !storageProvider.CanOpen)
        {
            return;
        }

        var files = await storageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Attach files",
            AllowMultiple = true,
            SuggestedStartLocation = await TurnInlayStoragePickerStartLocations.ResolveExistingDirectoryStartLocationAsync(storageProvider, WorkspacePath).ConfigureAwait(true),
        }).ConfigureAwait(false);

        if (files.Count == 0)
        {
            return;
        }

        var attachments = new List<TurnInlayPromptAttachment>();
        foreach (var file in files)
        {
            using (file)
            {
                var attachment = await TryCreateAttachmentFromStorageItemAsync(file).ConfigureAwait(false);
                if (attachment is not null)
                {
                    attachments.Add(attachment);
                }
            }
        }

        if (attachments.Count > 0)
        {
            await this.Dispatcher.InvokeAsync(() => { if (IsCurrentComposerImport(operation)) AddComposerAttachments(attachments); });
        }
    }

    private void OnCancelClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        RunUiAction(() => CancelCurrentRunAsync());
    }

    private void OnApprovalOnceClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        RunUiAction(() => RespondToApprovalAsync(TurnInlayApprovalReply.Once, GetApprovalRequestParameter(sender)));
    }

    private void OnApprovalAlwaysClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        RunUiAction(() => RespondToApprovalAsync(TurnInlayApprovalReply.Always, GetApprovalRequestParameter(sender)));
    }

    private void OnApprovalRejectClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        RunUiAction(() => RespondToApprovalAsync(TurnInlayApprovalReply.Reject, GetApprovalRequestParameter(sender)));
    }

    private void OnApprovalCopyDebugInfoClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        RunUiAction(() => CopyPendingApprovalDebugInfoAsync(GetApprovalRequestParameter(sender)));
    }

    private static TurnInlayApprovalRequest? GetApprovalRequestParameter(object? sender)
    {
        return sender is Button { CommandParameter: TurnInlayApprovalRequest request }
            ? request
            : null;
    }

    private long _approvalFeedbackLifecycle;
    private sealed record PendingReply(ITurnInlaySession Session, long Lifecycle, string SessionId, string RequestId, bool IsQuestion);
    private PendingReply? _pendingReply;

    private void UpdatePendingReplyPresentation()
    {
        var reply = _pendingReply;
        var current = reply is not null && ReferenceEquals(reply.Session, _activeSession)
            && reply.Lifecycle == Interlocked.Read(ref _lifecycleVersion);
        _viewModel.IsApprovalResponsePending = current && !reply!.IsQuestion
            && _viewModel.PendingApproval is { } approval && approval.SessionId == reply.SessionId && approval.RequestId == reply.RequestId;
        if (_viewModel.PendingQuestion is { } question)
            question.IsResponsePending = current && reply!.IsQuestion && question.SessionId == reply.SessionId && question.RequestId == reply.RequestId;
    }

    private PendingReply? BeginPendingReply(ITurnInlaySession session, string sessionId, string requestId, bool question)
    {
        var reply = new PendingReply(session, Interlocked.Read(ref _lifecycleVersion), sessionId, requestId, question);
        if (_pendingReply == reply) return null;
        _pendingReply = reply;
        UpdatePendingReplyPresentation();
        return reply;
    }

    private async Task EndPendingReplyAsync(PendingReply? reply)
    {
        if (reply is null) return;
        await this.Dispatcher.InvokeAsync(() =>
        {
            if (ReferenceEquals(_pendingReply, reply)) _pendingReply = null;
            UpdatePendingReplyPresentation();
        });
    }

    private void OnApprovalFeedbackConfirmClick(object? sender, RoutedEventArgs e) => ConfirmApprovalFeedback();
    private void OnApprovalFeedbackCancelClick(object? sender, RoutedEventArgs e) => CancelApprovalFeedback();
    private void OnApprovalFeedbackKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { e.Handled = true; CancelApprovalFeedback(); }
        if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None) { e.Handled = true; ConfirmApprovalFeedback(); }
    }
    private void CancelApprovalFeedback()
    {
        _viewModel.ApprovalFeedbackRequest = null;
        this.FindControl<Button>("ApprovalRejectButton")?.Focus();
    }
    private void ConfirmApprovalFeedback()
    {
        var request = _viewModel.ApprovalFeedbackRequest;
        var text = _viewModel.ApprovalFeedbackText;
        if (_approvalFeedbackLifecycle != Interlocked.Read(ref _lifecycleVersion)) { CancelApprovalFeedback(); return; }
        _viewModel.ApprovalFeedbackRequest = null;
        RunUiAction(() => RespondToApprovalAsync(TurnInlayApprovalReply.Reject, request, true, string.IsNullOrWhiteSpace(text) ? null : text));
    }

    private async Task RespondToApprovalAsync(TurnInlayApprovalReply reply, TurnInlayApprovalRequest? clickedRequest, bool feedbackConfirmed = false, string? feedback = null)
    {
        var lifecycleVersion = Interlocked.Read(ref _lifecycleVersion);
        PendingReply? pending = null;
        try
        {
            EnsureApprovalActionSurface("Approval response");
            EnsureSession();
            var activeSession = _activeSession!;
            var request = ResolveActionablePendingSnapshot(activeSession).Approval;
            if (request is null || !AgentSessionViewSubmissionRules.SamePendingApproval(request, clickedRequest))
            {
                QueueSyncFromSession(AgentSessionViewSyncScope.Approval | AgentSessionViewSyncScope.Question | AgentSessionViewSyncScope.State);
                return;
            }

            if (reply == TurnInlayApprovalReply.Always && !request.CanAlwaysAllow) return;
            if (reply == TurnInlayApprovalReply.Reject && request.IsChildOwned && !feedbackConfirmed)
            {
                await this.Dispatcher.InvokeAsync(() =>
                {
                    _approvalFeedbackLifecycle = lifecycleVersion;
                    _viewModel.ApprovalFeedbackRequest = request;
                    this.FindControl<TextBox>("ApprovalFeedbackEditor")?.Focus();
                });
                return;
            }
            var decision = new TurnInlayApprovalDecision(request.RequestId, reply, feedback);
            pending = BeginPendingReply(activeSession, request.SessionId, request.RequestId, question: false);
            if (pending is null) return;
            if (AgentSessionViewSubmissionRules.IsRoutedPendingApproval(activeSession, request)
                && activeSession is ITurnInlayRoutedPendingInteractionSession routedSession)
            {
                await routedSession.RespondToRoutedApprovalAsync(request, decision).ConfigureAwait(false);
            }
            else
            {
                await activeSession.RespondToApprovalAsync(decision).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            RaiseError(ex, () => lifecycleVersion == Interlocked.Read(ref _lifecycleVersion));
        }
        finally { await EndPendingReplyAsync(pending); }
    }

    private async Task CopyPendingApprovalDebugInfoAsync(TurnInlayApprovalRequest? clickedRequest)
    {
        var lifecycleVersion = Interlocked.Read(ref _lifecycleVersion);
        try
        {
            if (!AllowsMonitorChildSessionApprovalActions)
            {
                return;
            }

            EnsureSession();
            var activeSession = _activeSession!;
            var request = activeSession.PendingApproval;
            if (request is null || !AgentSessionViewSubmissionRules.SamePendingApproval(request, clickedRequest))
            {
                QueueSyncFromSession(AgentSessionViewSyncScope.Approval | AgentSessionViewSyncScope.Question | AgentSessionViewSyncScope.State);
                return;
            }

            var payload = BuildPendingApprovalDebugInfo(activeSession, request);
            await CopyTextToClipboardAsync(payload, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            RaiseError(ex, () => lifecycleVersion == Interlocked.Read(ref _lifecycleVersion));
        }
    }

    private void EnsureApprovalActionSurface(string operationName)
    {
        if (!AllowsApprovalActionSurface)
        {
            throw new InvalidOperationException($"{operationName} is not allowed while the control is in monitor interaction mode.");
        }
    }

    private string BuildPendingApprovalDebugInfo(ITurnInlaySession session, TurnInlayApprovalRequest request)
    {
        var childRequest = CreatePermissionDebugRequestContext(request, current: true, stale: false);
        var hostArgs = new TurnInlayPermissionDebugInfoRequestedEventArgs(childRequest);
        PermissionDebugInfoRequested?.Invoke(this, hostArgs);
        var hostSnapshot = NormalizePermissionDebugHostSnapshot(hostArgs.HostSnapshot);
        var payload = new
        {
            kind = "turninlay-permission-debug.v2",
            capturedAtUtc = DateTimeOffset.UtcNow,
            childRequest,
            childControl = new
            {
                interactionMode = InteractionMode.ToString(),
                allowUserInput = AllowUserInput,
                childMonitorApprovalOptIn = AllowMonitorChildSessionApprovalActions,
                source = "child-session-monitor-approval-card",
                activeSessionId = string.IsNullOrWhiteSpace(session.SessionId) ? null : session.SessionId,
                state = session.State.ToString(),
                pendingDirectApprovalIds = ToIdArray(session.PendingApproval?.RequestId),
                pendingDirectQuestionIds = ToIdArray(session.PendingQuestion?.RequestId),
            },
            paneLink = hostSnapshot.PaneLink,
            parentSource = hostSnapshot.ParentSource,
            taskBinding = hostSnapshot.TaskBinding,
            eventRefreshStatus = hostSnapshot.EventRefreshStatus,
            classification = hostSnapshot.Classification,
            limitations = hostSnapshot.Limitations ?? Array.Empty<string>(),
        };

        return JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
    }

    private static TurnInlayPermissionDebugInfoRequestContext CreatePermissionDebugRequestContext(
        TurnInlayApprovalRequest request,
        bool current,
        bool stale)
    {
        return new TurnInlayPermissionDebugInfoRequestContext(
            request.RequestId,
            request.SessionId,
            request.Permission,
            request.Patterns.Count,
            request.ToolCallId,
            request.MessageId,
            request.Metadata.Keys.OrderBy(key => key, StringComparer.Ordinal).ToArray(),
            current,
            stale);
    }

    private static TurnInlayPermissionDebugInfoHostSnapshot NormalizePermissionDebugHostSnapshot(TurnInlayPermissionDebugInfoHostSnapshot? snapshot)
    {
        if (snapshot is null)
        {
            return new TurnInlayPermissionDebugInfoHostSnapshot(
                PaneLink: new TurnInlayPermissionDebugInfoPaneLinkSnapshot(false, "host-context-unhandled"),
                ParentSource: new TurnInlayPermissionDebugInfoParentSourceSnapshot(false, "host-context-unhandled"),
                TaskBinding: new TurnInlayPermissionDebugInfoTaskBindingSnapshot(false, RejectionReasons: ["host-context-unhandled"]),
                EventRefreshStatus: new TurnInlayPermissionDebugInfoEventRefreshStatusSnapshot(false, "host-context-unhandled"),
                Classification: "no-source-pane-link",
                Limitations: ["No host handled PermissionDebugInfoRequested; only child-local redacted fields are authoritative."]);
        }

        var limitations = snapshot.Limitations?.Where(static limitation => !string.IsNullOrWhiteSpace(limitation)).ToArray()
            ?? Array.Empty<string>();
        return snapshot with
        {
            PaneLink = snapshot.PaneLink ?? new TurnInlayPermissionDebugInfoPaneLinkSnapshot(false, "host-context-missing-pane-link"),
            ParentSource = snapshot.ParentSource ?? new TurnInlayPermissionDebugInfoParentSourceSnapshot(false, "host-context-missing-parent-source"),
            TaskBinding = RedactUnavailablePermissionDebugTaskBinding(snapshot.TaskBinding)
                ?? new TurnInlayPermissionDebugInfoTaskBindingSnapshot(false, RejectionReasons: ["host-context-missing-task-binding"]),
            EventRefreshStatus = snapshot.EventRefreshStatus ?? new TurnInlayPermissionDebugInfoEventRefreshStatusSnapshot(false, "host-context-missing-event-refresh-status"),
            Classification = string.IsNullOrWhiteSpace(snapshot.Classification) ? "no-source-pane-link" : snapshot.Classification,
            Limitations = limitations,
        };
    }

    private static TurnInlayPermissionDebugInfoTaskBindingSnapshot? RedactUnavailablePermissionDebugTaskBinding(TurnInlayPermissionDebugInfoTaskBindingSnapshot? taskBinding)
    {
        if (taskBinding is null || taskBinding.Available)
        {
            return taskBinding;
        }

        return taskBinding with
        {
            ExpectedParentSessionId = null,
            ExpectedSourceMessageId = null,
            ExpectedToolCallId = null,
            MatchCount = 0,
            SelectedTaskKey = null,
            SelectedTaskStatus = null,
            Active = null,
            Foreground = null,
            Terminal = null,
            Background = null,
        };
    }

    private static IReadOnlyList<string> ToIdArray(string? id)
    {
        return string.IsNullOrWhiteSpace(id) ? Array.Empty<string>() : [id];
    }

    private async void OnQuestionSubmitClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var lifecycleVersion = Interlocked.Read(ref _lifecycleVersion);
        PendingReply? pending = null;
        try
        {
            EnsureInteractiveOperation("Question response");
            EnsureSession();
            var activeSession = _activeSession!;
            var response = _viewModel.BuildQuestionResponse();
            if (response is null)
            {
                return;
            }

            var request = ResolveActionablePendingSnapshot(activeSession).Question;
            if (request is null
                || !string.Equals(request.SessionId, _viewModel.PendingQuestion?.SessionId, StringComparison.Ordinal)
                || !string.Equals(request.RequestId, response.RequestId, StringComparison.Ordinal))
            {
                return;
            }

            pending = BeginPendingReply(activeSession, request.SessionId, request.RequestId, question: true);
            if (pending is null) return;
            if (AgentSessionViewSubmissionRules.IsRoutedPendingQuestion(activeSession, request)
                && activeSession is ITurnInlayRoutedPendingInteractionSession routedSession)
            {
                await routedSession.RespondToRoutedQuestionAsync(request, response).ConfigureAwait(false);
            }
            else
            {
                await activeSession.RespondToQuestionAsync(response).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            RaiseError(ex, () => lifecycleVersion == Interlocked.Read(ref _lifecycleVersion));
        }
        finally { await EndPendingReplyAsync(pending); }
    }

    private async void OnQuestionRejectClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var lifecycleVersion = Interlocked.Read(ref _lifecycleVersion);
        PendingReply? pending = null;
        try
        {
            EnsureInteractiveOperation("Question rejection");
            EnsureSession();
            var activeSession = _activeSession!;
            var renderedQuestion = sender is Button { CommandParameter: TurnInlayQuestionRequestViewItem question }
                ? question
                : null;
            var request = ResolveActionablePendingSnapshot(activeSession).Question;
            if (renderedQuestion is null
                || request is null
                || !string.Equals(request.SessionId, renderedQuestion.SessionId, StringComparison.Ordinal)
                || !string.Equals(request.RequestId, renderedQuestion.RequestId, StringComparison.Ordinal))
            {
                QueueSyncFromSession(AgentSessionViewSyncScope.Approval | AgentSessionViewSyncScope.Question | AgentSessionViewSyncScope.State);
                return;
            }

            pending = BeginPendingReply(activeSession, request.SessionId, request.RequestId, question: true);
            if (pending is null) return;
            if (AgentSessionViewSubmissionRules.IsRoutedPendingQuestion(activeSession, request)
                && activeSession is ITurnInlayRoutedPendingInteractionSession routedSession)
            {
                await routedSession.RejectRoutedQuestionAsync(request).ConfigureAwait(false);
            }
            else
            {
                await activeSession.RejectQuestionAsync(request.RequestId).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            RaiseError(ex, () => lifecycleVersion == Interlocked.Read(ref _lifecycleVersion));
        }
        finally { await EndPendingReplyAsync(pending); }
    }

    private void OnShareConfirmClick(object? sender, RoutedEventArgs e)
    {
        _shareConsentAccepted = true;
        _viewModel.HideShareConfirmationPrompt();
        RunUiAction(() => ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Share));
    }

    private void OnShareCancelClick(object? sender, RoutedEventArgs e)
    {
        _viewModel.HideShareConfirmationPrompt();
        _viewModel.SetShareNotice("Share was cancelled before publishing.");
    }

    private void OnCopyShareUrlClick(object? sender, RoutedEventArgs e)
    {
        var rawUrl = _viewModel.ShareNoticeUrl;
        if (string.IsNullOrWhiteSpace(rawUrl) || !Uri.TryCreate(rawUrl, UriKind.Absolute, out var shareUri))
        {
            return;
        }

        RunUiAction(() => CopyShareUriAsync(shareUri, "Share URL copied to the clipboard.", CancellationToken.None));
    }

    private void OnRunTargetClick(object? sender, RoutedEventArgs e)
    {
        FlyoutBase.ShowAttachedFlyout(_runTargetButton);
    }

    private void OnProviderSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelectionEvents)
        {
            return;
        }

        if (_providerPicker.SelectedItem is not TurnInlayModelProviderViewItem selectedProvider)
        {
            return;
        }

        if (IsSameProvider(_viewModel.SelectedModelProvider, selectedProvider))
        {
            return;
        }

        var selectedModel = _viewModel.GetDefaultModelForProvider(selectedProvider.ProviderId);
        if (selectedModel is null)
        {
            return;
        }

        var variant = ResolveSelectedModelVariant(selectedModel);
        ChangeDraftTarget(() => _viewModel.SelectDraftModel(new(selectedModel.ProviderId, selectedModel.ModelId, variant)));
    }

    private void OnAgentSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelectionEvents)
        {
            return;
        }

        if (_agentPicker.SelectedItem is not TurnInlayAgentOption selected)
        {
            return;
        }

        ChangeDraftTarget(() => _viewModel.SelectDraftAgent(selected));
    }

    private void OnModelSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelectionEvents)
        {
            return;
        }

        if (_modelPicker.SelectedItem is not TurnInlayModelOption selected)
        {
            return;
        }

        if (IsSameModel(_viewModel.SelectedModel, selected))
        {
            return;
        }

        var variant = ResolveSelectedModelVariant(selected);
        ChangeDraftTarget(() => _viewModel.SelectDraftModel(new(selected.ProviderId, selected.ModelId, variant)));
    }

    private string? ResolveSelectedModelVariant(TurnInlayModelOption selectedModel)
    {
        var currentVariant = _viewModel.SelectedVariant;
        return string.IsNullOrWhiteSpace(currentVariant)
            ? null
            : selectedModel.Variants.FirstOrDefault(variant => string.Equals(variant, currentVariant, StringComparison.OrdinalIgnoreCase));
    }

    private void OnVariantSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelectionEvents)
        {
            return;
        }

        if (_variantPicker.SelectedItem is not TurnInlayVariantPickerItem selectedItem)
        {
            return;
        }

        var selectedVariant = selectedItem.Variant;
        if (string.Equals(selectedVariant, _viewModel.SelectedVariant, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        ChangeDraftTarget(() => _viewModel.SelectDraftVariant(selectedVariant));
    }

    private static bool IsSameProvider(TurnInlayModelProviderViewItem? current, TurnInlayModelProviderViewItem selected)
    {
        return current is not null
            && string.Equals(current.ProviderId, selected.ProviderId, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSameModel(TurnInlayModelOption? current, TurnInlayModelOption selected)
    {
        return current is not null
            && string.Equals(current.ProviderId, selected.ProviderId, StringComparison.OrdinalIgnoreCase)
            && string.Equals(current.ModelId, selected.ModelId, StringComparison.OrdinalIgnoreCase);
    }

    private void OnComposerKeyDown(object? sender, KeyEventArgs e)
    {
        if (_composerSuggestions.Count > 0 && (e.Key == Key.Escape || (e.Key == Key.G && e.KeyModifiers.HasFlag(KeyModifiers.Control))))
        {
            e.Handled = true;
            ClearComposerSuggestions();
            return;
        }

        if (IsComposerPreeditActive())
        {
            return;
        }

        if (_composerSuggestions.Count > 0 && e.Key is Key.Down or Key.Up)
        {
            e.Handled = true;
            MoveComposerSuggestionSelection(e.Key == Key.Down ? 1 : -1);
            return;
        }

        CapturePromptHistoryFallbackRequest(e);

        if (e.Key == Key.Tab && _composerSuggestions.Count > 0)
        {
            e.Handled = true;
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            {
                MoveComposerSuggestionSelection(-1);
                return;
            }

            if (TryGetSelectedComposerSuggestion(out var selected))
            {
                ApplyComposerSuggestion(selected);
            }
            return;
        }

        if (e.Key == Key.T && e.KeyModifiers == KeyModifiers.Control && TryCycleComposerVariant())
        {
            e.Handled = true;
            return;
        }

        if (e.Key == Key.J && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            e.Handled = true;
            ReplaceComposerSelection(Environment.NewLine);
            return;
        }

        if (e.Key != Key.Enter)
        {
            return;
        }

        e.Handled = true;

        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift)
            || e.KeyModifiers.HasFlag(KeyModifiers.Control)
            || e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            ReplaceComposerSelection(Environment.NewLine);
            return;
        }

        if (_composerSuggestions.Count > 0 && TryGetSelectedComposerSuggestion(out var selectedSuggestion) && selectedSuggestion.CanApplyFromKeyboard)
        {
            ApplyComposerSuggestion(selectedSuggestion);
            return;
        }

        RunUiAction(SubmitComposerDraftAsync);
    }

    private bool TryCycleComposerVariant()
    {
        if (_composerSuggestions.Count > 0 || !AllowsOperatorInput || !_viewModel.ShowVariantPicker)
        {
            return false;
        }

        var items = _viewModel.AvailableVariantItems;
        if (items.Count < 2)
        {
            return false;
        }

        var selectedItem = _viewModel.SelectedVariantItem;
        var selectedIndex = selectedItem is null ? -1 : items.IndexOf(selectedItem);
        if (selectedIndex < 0)
        {
            selectedIndex = 0;
        }

        var nextItem = items[(selectedIndex + 1) % items.Count];
        if (string.Equals(nextItem.Variant, _viewModel.SelectedVariant, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        ChangeDraftTarget(() => _viewModel.SelectDraftVariant(nextItem.Variant));
        return true;
    }

    private void ChangeDraftTarget(Action change)
    {
        var previous = _suppressSelectionEvents;
        _suppressSelectionEvents = true;
        try { change(); }
        finally { _suppressSelectionEvents = previous; }
    }

    private void OnComposerKeyDownAfterTextBox(object? sender, KeyEventArgs e)
    {
        if (_pendingPromptHistoryKeyRequest is not { } request || request.Key != e.Key)
        {
            _pendingPromptHistoryKeyRequest = null;
            return;
        }

        _pendingPromptHistoryKeyRequest = null;
        if (IsComposerPreeditActive()
            || _composerSuggestions.Count > 0
            || e.KeyModifiers != KeyModifiers.None
            || !request.SelectionWasCollapsed
            || !IsComposerSelectionCollapsed())
        {
            return;
        }

        var currentText = _composerTextBox.Text ?? string.Empty;
        if (!string.Equals(request.Text, currentText, StringComparison.Ordinal)
            || request.CaretIndex != _composerTextBox.CaretIndex
            || request.SelectionStart != _composerTextBox.SelectionStart
            || request.SelectionEnd != _composerTextBox.SelectionEnd)
        {
            return;
        }

        if (TryNavigatePromptHistory(e.Key))
        {
            e.Handled = true;
        }
    }

    private void CapturePromptHistoryFallbackRequest(KeyEventArgs e)
    {
        if (e.Key is not (Key.Up or Key.Down)
            || e.KeyModifiers != KeyModifiers.None
            || _composerSuggestions.Count > 0
            || IsComposerPreeditActive()
            || !IsComposerSelectionCollapsed()
            || (_promptHistory.Count == 0 && _promptHistoryEditedRecallDraft is null))
        {
            _pendingPromptHistoryKeyRequest = null;
            return;
        }

        _pendingPromptHistoryKeyRequest = new ComposerPromptHistoryKeyRequest(
            e.Key,
            _composerTextBox.Text ?? string.Empty,
            _composerTextBox.CaretIndex,
            _composerTextBox.SelectionStart,
            _composerTextBox.SelectionEnd);
    }

    private bool TryNavigatePromptHistory(Key key)
    {
        if (_promptHistory.Count == 0 && _promptHistoryEditedRecallDraft is null)
        {
            return false;
        }

        return key switch
        {
            Key.Up => MovePromptHistory(-1),
            Key.Down => MovePromptHistory(1),
            _ => false,
        };
    }

    private bool MovePromptHistory(int direction)
    {
        if (direction < 0)
        {
            return MovePromptHistoryUp();
        }

        if (direction > 0)
        {
            return MovePromptHistoryDown();
        }

        return false;
    }

    private bool MovePromptHistoryUp()
    {
        switch (_promptHistorySlot)
        {
            case PromptHistorySlot.Live:
                _promptHistoryLiveDraft = CaptureComposerDraft();
                if (_promptHistoryEditedRecallDraft is not null)
                {
                    _promptHistorySlot = PromptHistorySlot.EditedRecall;
                    SetComposerTextFromHistory(_promptHistoryEditedRecallDraft);
                    return true;
                }

                if (_promptHistory.Count == 0)
                {
                    return false;
                }

                _promptHistorySlot = PromptHistorySlot.Submitted;
                _promptHistorySubmittedIndex = _promptHistory.Count - 1;
                SetComposerTextFromHistory(_promptHistory[_promptHistorySubmittedIndex.Value]);
                return true;

            case PromptHistorySlot.EditedRecall:
                if (_promptHistory.Count == 0)
                {
                    return false;
                }

                _promptHistorySlot = PromptHistorySlot.Submitted;
                _promptHistorySubmittedIndex = _promptHistory.Count - 1;
                SetComposerTextFromHistory(_promptHistory[_promptHistorySubmittedIndex.Value]);
                return true;

            case PromptHistorySlot.Submitted:
                if (_promptHistorySubmittedIndex is null || _promptHistorySubmittedIndex <= 0)
                {
                    return true;
                }

                _promptHistorySubmittedIndex--;
                SetComposerTextFromHistory(_promptHistory[_promptHistorySubmittedIndex.Value]);
                return true;

            default:
                return false;
        }
    }

    private bool MovePromptHistoryDown()
    {
        switch (_promptHistorySlot)
        {
            case PromptHistorySlot.Live:
                return true;

            case PromptHistorySlot.EditedRecall:
                _promptHistorySlot = PromptHistorySlot.Live;
                _promptHistorySubmittedIndex = null;
                SetComposerTextFromHistory(_promptHistoryLiveDraft ?? TurnInlayEditablePrompt.Empty);
                return true;

            case PromptHistorySlot.Submitted:
                if (_promptHistorySubmittedIndex is null)
                {
                    _promptHistorySlot = PromptHistorySlot.Live;
                    SetComposerTextFromHistory(_promptHistoryLiveDraft ?? TurnInlayEditablePrompt.Empty);
                    return true;
                }

                var nextIndex = _promptHistorySubmittedIndex.Value + 1;
                if (nextIndex < _promptHistory.Count)
                {
                    _promptHistorySubmittedIndex = nextIndex;
                    SetComposerTextFromHistory(_promptHistory[_promptHistorySubmittedIndex.Value]);
                    return true;
                }

                _promptHistorySubmittedIndex = null;
                if (_promptHistoryEditedRecallDraft is not null)
                {
                    _promptHistorySlot = PromptHistorySlot.EditedRecall;
                    SetComposerTextFromHistory(_promptHistoryEditedRecallDraft);
                    return true;
                }

                _promptHistorySlot = PromptHistorySlot.Live;
                SetComposerTextFromHistory(_promptHistoryLiveDraft ?? TurnInlayEditablePrompt.Empty);
                return true;

            default:
                return false;
        }
    }

    private void SetComposerTextFromHistory(TurnInlayEditablePrompt draft)
    {
        _isApplyingPromptHistory = true;
        try
        {
            ApplyEditableDraft(draft);
            ClearComposerSuggestions();
        }
        finally
        {
            _isApplyingPromptHistory = false;
        }
    }

    private TurnInlayEditablePrompt? CreatePromptHistoryEntry(TurnInlayEditablePrompt draft)
    {
        var text = draft.Text;
        if (TryParseSlashCommandInput(text, out var commandName, out var commandArguments))
        {
            if (string.IsNullOrWhiteSpace(commandArguments) && TryGetEnabledControlBuiltinCommand(commandName, out _))
            {
                return null;
            }

            if (string.IsNullOrWhiteSpace(commandArguments) && TryGetEnabledRuntimeActionCommand(commandName, out _, out _))
            {
                return null;
            }

        }
        return draft.HasContent ? draft : null;
    }

    private void AddPromptHistoryEntry(TurnInlayEditablePrompt entry)
    {
        if (_promptHistory.Count > 0 && TurnInlayEditablePrompts.Equal(_promptHistory[^1], entry))
        {
            return;
        }

        _promptHistory = _promptHistory.Append(entry).TakeLast(50).ToArray();
        PromptHistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ResetPromptHistoryNavigation()
    {
        _promptHistorySlot = PromptHistorySlot.Live;
        _promptHistorySubmittedIndex = null;
        _promptHistoryLiveDraft = null;
        _promptHistoryEditedRecallDraft = null;
        _pendingPromptHistoryKeyRequest = null;
    }

    private void OnComposerTextBoxPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TextBox.TextProperty)
        {
            _editableDraft = TurnInlayEditablePrompts.EditText(_editableDraft, _composerTextBox.Text ?? string.Empty);
            _composerDraftVersion++;
            _submitButton.IsEnabled = CanSubmitCurrentDraft() && _viewModel.HasNoPendingInteraction;
        }

        if (e.Property == TextBox.TextProperty || e.Property == TextBox.CaretIndexProperty)
        {
            if (_isApplyingPromptHistory)
            {
                return;
            }

            if (e.Property == TextBox.TextProperty)
            {
                CaptureEditedPromptHistoryDraft();
            }

            RefreshComposerSuggestions();
        }
    }

    private void CaptureEditedPromptHistoryDraft()
    {
        if (_promptHistorySlot == PromptHistorySlot.Submitted)
        {
            _promptHistorySlot = PromptHistorySlot.EditedRecall;
            _promptHistorySubmittedIndex = null;
            _promptHistoryEditedRecallDraft = CaptureComposerDraft();
            return;
        }

        if (_promptHistorySlot == PromptHistorySlot.EditedRecall)
        {
            _promptHistoryEditedRecallDraft = CaptureComposerDraft();
        }
    }

    private bool IsComposerSelectionCollapsed()
    {
        return _composerTextBox.SelectionStart == _composerTextBox.SelectionEnd;
    }

    private bool IsComposerPreeditActive()
    {
        var presenter = _composerTextBox.GetVisualDescendants().OfType<TextPresenter>().FirstOrDefault();
        return !string.IsNullOrEmpty(presenter?.PreeditText);
    }

    private void RefreshComposerSuggestions()
    {
        if (!AllowsOperatorInput || _viewModel.HasPendingApproval || _viewModel.HasPendingQuestion)
        {
            ClearComposerSuggestions();
            return;
        }

        if (IsComposerImportPending)
        {
            CancelFileMentionSearch();
            SyncComposerSuggestions([ComposerSuggestionViewItem.ForStatus("Preparing attachments or clipboard...", "You can keep editing; Send is available when preparation finishes.")]);
            return;
        }

        if (_promptHistorySlot == PromptHistorySlot.Submitted)
        {
            ClearComposerSuggestions();
            return;
        }

        var text = _composerTextBox.Text ?? string.Empty;
        if (TryGetCurrentComposerToken(text, _composerTextBox.CaretIndex, out var token, out var tokenStart, out var tokenEnd))
        {
            if (tokenStart == 0 && token.StartsWith("/", StringComparison.Ordinal) && ShouldShowSlashCommandSuggestions())
            {
                CancelFileMentionSearch();
                var query = token[1..];
                var controlBuiltinSuggestions = GetControlBuiltinCommandSuggestions(query, tokenStart, tokenEnd);
                var runtimeCommandSuggestions = _viewModel.AvailableCommands
                    .Where(command => !command.IsDisabled)
                    .Where(command => MatchesComposerQuery(command.Name, query) || MatchesComposerQuery(command.Description, query))
                    .Take(8)
                    .Select(command => ComposerSuggestionViewItem.ForCommand(command, tokenStart, tokenEnd));
                var actionSuggestions = GetRuntimeActionCommandSuggestions(query, tokenStart, tokenEnd);
                SyncComposerSuggestions(controlBuiltinSuggestions.Concat(runtimeCommandSuggestions).Concat(actionSuggestions).Take(10).ToArray());
                return;
            }

            if (token.StartsWith("@", StringComparison.Ordinal) && (_viewModel.ShowAgentMentions || _viewModel.ShowFileMentions || _activeSession?.Capabilities.AvailableSkills.Count > 0))
            {
                var query = token.TrimStart('@').TrimStart('"');
                var agentSuggestions = _viewModel.ShowAgentMentions
                    ? _viewModel.MentionableAgents
                        .Where(agent => MatchesComposerQuery(agent.Name, query) || MatchesComposerQuery(agent.Description, query))
                        .Take(6)
                        .Select(agent => ComposerSuggestionViewItem.ForAgentMention(agent, tokenStart, tokenEnd))
                        .ToArray()
                    : Array.Empty<ComposerSuggestionViewItem>();

                agentSuggestions = agentSuggestions.Concat((_activeSession?.Capabilities.AvailableSkills ?? Array.Empty<TurnInlaySkillOption>())
                    .Where(skill => MatchesComposerQuery(skill.Name, query) || MatchesComposerQuery(skill.Description, query))
                    .Select(skill => ComposerSuggestionViewItem.ForSkillMention(skill, tokenStart, tokenEnd))).ToArray();
                var identity = new FileMentionSearchIdentity(_activeSession, _activeSession?.SessionId,
                    query, tokenStart, tokenEnd, _viewModel.ShowFileMentions);
                if (identity == _fileMentionSearchIdentity
                    && ReferenceEquals(identity.Session, _fileMentionSearchIdentity?.Session))
                {
                    SyncComposerSuggestions(agentSuggestions.Concat(_composerSuggestions.Where(suggestion =>
                        suggestion.Kind is ComposerSuggestionKind.FileMention or ComposerSuggestionKind.Status)).ToArray());
                    return;
                }

                CancelFileMentionSearch();
                _fileMentionSearchIdentity = identity;
                SyncComposerSuggestions(agentSuggestions);
                StartFileMentionSearch(query, tokenStart, tokenEnd);
                return;
            }
        }

        if (!IsActiveRunFollowUpComposerMode()
            && text.TrimStart().StartsWith("!", StringComparison.Ordinal)
            && _viewModel.ShowShellCommands)
        {
            CancelFileMentionSearch();
            SyncComposerSuggestions([ComposerSuggestionViewItem.ForShellMode()]);
            return;
        }

        ClearComposerSuggestions();
        RefreshComposerCommandHint(text);
    }

    private sealed record FileMentionSearchIdentity(ITurnInlaySession? Session, string? ConversationId,
        string Query, int TokenStart, int TokenEnd, bool Enabled);

    private FileMentionSearchIdentity? _fileMentionSearchIdentity;

    private void CancelFileMentionSearch()
    {
        _fileMentionSearchIdentity = null;
        ++_fileMentionSearchGeneration;
        _fileMentionSearchCts?.Cancel();
        _fileMentionSearchCts = null;
        // The running search owns disposal, after the provider and UI publication settle.
    }

    private void StartFileMentionSearch(string query, int tokenStart, int tokenEnd)
    {
        if (!_viewModel.ShowFileMentions || _activeSession is not ITurnInlayFileMentionSession fileMentionSession)
        {
            return;
        }

        var generation = ++_fileMentionSearchGeneration;
        var cts = new CancellationTokenSource();
        _fileMentionSearchCts = cts;
        SyncComposerSuggestions(_composerSuggestions
            .Where(suggestion => suggestion.Kind != ComposerSuggestionKind.FileMention && suggestion.Kind != ComposerSuggestionKind.Status)
            .Append(ComposerSuggestionViewItem.ForStatus("Searching files", "File mention results are loading."))
            .ToArray());
        _ = SearchFileMentionsAsync(fileMentionSession, query, tokenStart, tokenEnd, generation, cts);
    }

    private async Task SearchFileMentionsAsync(
        ITurnInlayFileMentionSession fileMentionSession,
        string query,
        int tokenStart,
        int tokenEnd,
        long generation,
        CancellationTokenSource cts)
    {
        var cancellationToken = cts.Token;
        var conversationId = _activeSession?.SessionId;
        bool IsCurrentSearch() => generation == _fileMentionSearchGeneration
            && !cancellationToken.IsCancellationRequested
            && ReferenceEquals(fileMentionSession, _activeSession)
            && string.Equals(conversationId, _activeSession?.SessionId, StringComparison.Ordinal);
        try
        {
            var files = await fileMentionSession.SearchFilesAsync(query, includeDirectories: true, limit: 8, cancellationToken).ConfigureAwait(false);
            await this.Dispatcher.InvokeAsync(() =>
            {
                if (!IsCurrentSearch())
                {
                    return;
                }

                var text = _composerTextBox.Text ?? string.Empty;
                if (!TryGetCurrentComposerToken(text, _composerTextBox.CaretIndex, out var currentToken, out var currentStart, out var currentEnd)
                    || currentStart != tokenStart
                    || currentEnd != tokenEnd
                    || !currentToken.StartsWith("@", StringComparison.Ordinal))
                {
                    return;
                }

                var existing = _composerSuggestions
                    .Where(suggestion => suggestion.Kind != ComposerSuggestionKind.FileMention && suggestion.Kind != ComposerSuggestionKind.Status)
                    .ToArray();
                var fileSuggestions = files
                    .Select(file => ComposerSuggestionViewItem.ForFileMention(file, tokenStart, tokenEnd))
                    .ToArray();
                var next = fileSuggestions.Length == 0
                    ? existing.Append(ComposerSuggestionViewItem.ForStatus("No file matches", "Keep typing or choose an agent mention.")).ToArray()
                    : existing.Concat(fileSuggestions).Take(12).ToArray();
                SyncComposerSuggestions(next);
            });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            await this.Dispatcher.InvokeAsync(() =>
            {
                if (IsCurrentSearch())
                {
                    SyncComposerSuggestions(_composerSuggestions
                        .Where(suggestion => suggestion.Kind != ComposerSuggestionKind.FileMention && suggestion.Kind != ComposerSuggestionKind.Status)
                        .Append(ComposerSuggestionViewItem.ForStatus("File search failed", ex.Message))
                        .ToArray());
                }
            });
        }
        finally
        {
            await this.Dispatcher.InvokeAsync(() =>
            {
                if (ReferenceEquals(_fileMentionSearchCts, cts))
                {
                    _fileMentionSearchCts = null;
                }
                cts.Dispose();
            });
        }
    }

    private static bool MatchesComposerQuery(string? value, string query)
    {
        return string.IsNullOrWhiteSpace(query)
            || (!string.IsNullOrWhiteSpace(value) && value.Contains(query, StringComparison.OrdinalIgnoreCase));
    }

    private bool ShouldShowSlashCommandSuggestions()
    {
        return !IsActiveRunFollowUpComposerMode()
               && (_viewModel.ShowSlashCommands || HasEnabledControlBuiltinCommands());
    }

    private bool HasEnabledControlBuiltinCommands()
    {
        return ControlBuiltinCommandDescriptors.Any(descriptor => CanExecuteControlBuiltinCommand(descriptor.Kind));
    }

    private IReadOnlyList<ComposerSuggestionViewItem> GetControlBuiltinCommandSuggestions(string query, int tokenStart, int tokenEnd)
    {
        return ControlBuiltinCommandDescriptors
            .Where(descriptor => CanExecuteControlBuiltinCommand(descriptor.Kind))
            .Where(descriptor => MatchesControlBuiltinCommand(descriptor, query))
            .Select(descriptor => ComposerSuggestionViewItem.ForControlBuiltinCommand(descriptor, tokenStart, tokenEnd))
            .ToArray();
    }

    private IReadOnlyList<ComposerSuggestionViewItem> GetRuntimeActionCommandSuggestions(string query, int tokenStart, int tokenEnd)
    {
        if (!_viewModel.ShowRuntimeActions)
        {
            return Array.Empty<ComposerSuggestionViewItem>();
        }

        return RuntimeActionCommandDescriptors
            .Select(descriptor => (Descriptor: descriptor, Option: FindRuntimeActionOption(descriptor.Kind)))
            .Where(item => item.Option is not null && !item.Option.IsDisabled)
            .Where(item => MatchesRuntimeActionCommand(item.Descriptor, query))
            .Select(item => ComposerSuggestionViewItem.ForRuntimeActionCommand(item.Descriptor, item.Option!, tokenStart, tokenEnd))
            .ToArray();
    }

    private bool TryGetEnabledControlBuiltinCommand(string commandName, out ControlBuiltinCommandDescriptor descriptor)
    {
        descriptor = null!;
        if (!FeatureToggles.ShowSlashCommands)
        {
            return false;
        }

        descriptor = ControlBuiltinCommandDescriptors.FirstOrDefault(item => item.Matches(commandName))!;
        return descriptor is not null && CanExecuteControlBuiltinCommand(descriptor.Kind);
    }

    private bool CanExecuteControlBuiltinCommand(ControlBuiltinCommandKind kind)
    {
        return kind switch
        {
            ControlBuiltinCommandKind.NewConversation => CanExecuteNewConversationCommand(),
            _ => false,
        };
    }

    private bool CanExecuteNewConversationCommand()
    {
        return FeatureToggles.ShowSlashCommands
               && AllowsOperatorInput
               && _viewModel.HasNoPendingInteraction
               && _ownsSession
               && _activeSession is ITurnInlayConversationLifecycleSession
               && _activeSession.State is TurnInlaySessionState.Ready or TurnInlaySessionState.Faulted;
    }

    private bool TryGetEnabledRuntimeActionCommand(string commandName, out TurnInlayRuntimeActionOption option, out RuntimeActionCommandDescriptor descriptor)
    {
        option = null!;
        descriptor = null!;
        if (!_viewModel.ShowSlashCommands || !_viewModel.ShowRuntimeActions)
        {
            return false;
        }

        descriptor = RuntimeActionCommandDescriptors.FirstOrDefault(item => item.Matches(commandName))!;
        if (descriptor is null)
        {
            return false;
        }

        option = FindRuntimeActionOption(descriptor.Kind)!;
        if (option is null || option.IsDisabled)
        {
            return false;
        }

        return true;
    }

    private bool TryGetEnabledRuntimeCommand(string commandName, out TurnInlayCommandOption command)
    {
        command = null!;
        if (!_viewModel.ShowSlashCommands || _activeSession is not ITurnInlayCommandSession)
        {
            return false;
        }

        command = _viewModel.AvailableCommands.FirstOrDefault(item => string.Equals(item.Name, commandName, StringComparison.OrdinalIgnoreCase))!;
        return command is not null
            && !command.IsDisabled;
    }

    private TurnInlayRuntimeActionOption? FindRuntimeActionOption(TurnInlayRuntimeActionKind kind)
    {
        return _viewModel.RuntimeActions.FirstOrDefault(action => action.Kind == kind);
    }

    private static bool MatchesRuntimeActionCommand(RuntimeActionCommandDescriptor descriptor, string query)
    {
        return MatchesComposerQuery(descriptor.Name, query)
            || MatchesComposerQuery(descriptor.Title, query)
            || MatchesComposerQuery(descriptor.Description, query)
            || descriptor.Aliases.Any(alias => MatchesComposerQuery(alias, query));
    }

    private static bool MatchesControlBuiltinCommand(ControlBuiltinCommandDescriptor descriptor, string query)
    {
        return MatchesComposerQuery(descriptor.Name, query)
            || MatchesComposerQuery(descriptor.Title, query)
            || MatchesComposerQuery(descriptor.Description, query)
            || descriptor.Aliases.Any(alias => MatchesComposerQuery(alias, query));
    }

    private void SyncComposerSuggestions(IReadOnlyList<ComposerSuggestionViewItem> suggestions)
    {
        HideComposerCommandHint();
        _selectedComposerSuggestionIndex = suggestions.Count == 0 ? -1 : Math.Clamp(_selectedComposerSuggestionIndex, 0, suggestions.Count - 1);
        for (var index = 0; index < suggestions.Count; index++)
        {
            var next = suggestions[index].WithSelection(index == _selectedComposerSuggestionIndex);
            if (index == _composerSuggestions.Count) _composerSuggestions.Add(next);
            else if (_composerSuggestions[index] != next) _composerSuggestions[index] = next;
        }
        while (_composerSuggestions.Count > suggestions.Count) _composerSuggestions.RemoveAt(_composerSuggestions.Count - 1);

        SyncComposerSuggestionVisibility();
    }

    private void ClearComposerSuggestions()
    {
        CancelFileMentionSearch();
        if (_composerSuggestions.Count > 0) _composerSuggestions.Clear();
        _selectedComposerSuggestionIndex = -1;
        SyncComposerSuggestionVisibility();
        HideComposerCommandHint();
    }

    private void SyncComposerSuggestionVisibility()
    {
        _composerSuggestionCard.IsVisible = _composerSuggestions.Count > 0;
    }

    private void RefreshComposerCommandHint(string text)
    {
        if (_composerSuggestions.Count > 0
            || IsActiveRunFollowUpComposerMode()
            || !_viewModel.ShowSlashCommands
            || !TryParseSlashCommandInput(text, out var commandName, out var arguments)
            || string.IsNullOrWhiteSpace(arguments)
            || !TryGetEnabledRuntimeCommand(commandName, out var command))
        {
            HideComposerCommandHint();
            return;
        }

        var metadata = new[]
            {
                command.Description,
                command.Agent is null ? null : $"agent {command.Agent}",
                command.Model is null ? null : $"model {command.Model}",
                command.RunsAsSubtask == true ? "runs as subtask" : null,
                command.Hints.Count == 0 ? null : string.Join(", ", command.Hints),
            }
            .Where(value => !string.IsNullOrWhiteSpace(value));

        _composerCommandHintShortcut.Text = $"/{command.Name}";
        _composerCommandHintTitle.Text = command.Name;
        _composerCommandHintDescription.Text = string.Join(" - ", metadata.DefaultIfEmpty("Arguments will be sent with this slash command."));
        _composerCommandHintKind.Text = command.Source.ToString();
        _composerCommandHintCard.IsVisible = true;
    }

    private void HideComposerCommandHint()
    {
        _composerCommandHintCard.IsVisible = false;
    }

    private ComposerSuggestionViewItem? MoveComposerSuggestionSelection(int direction)
    {
        if (_composerSuggestions.Count == 0)
        {
            return null;
        }

        var next = _selectedComposerSuggestionIndex < 0
            ? 0
            : (_selectedComposerSuggestionIndex + direction + _composerSuggestions.Count) % _composerSuggestions.Count;
        _selectedComposerSuggestionIndex = next;
        for (var index = 0; index < _composerSuggestions.Count; index++)
        {
            var suggestion = _composerSuggestions[index];
            if (suggestion.IsSelected != (index == next))
                _composerSuggestions[index] = suggestion.WithSelection(index == next);
        }

        return _composerSuggestions[next];
    }

    private bool TryGetSelectedComposerSuggestion(out ComposerSuggestionViewItem suggestion)
    {
        var index = _selectedComposerSuggestionIndex < 0 ? 0 : _selectedComposerSuggestionIndex;
        if (index >= 0 && index < _composerSuggestions.Count)
        {
            suggestion = _composerSuggestions[index];
            return true;
        }

        suggestion = null!;
        return false;
    }

    private void OnComposerSuggestionClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { CommandParameter: ComposerSuggestionViewItem suggestion })
        {
            ApplyComposerSuggestion(suggestion);
        }
    }

    private void ApplyComposerSuggestion(ComposerSuggestionViewItem suggestion)
    {
        if (!suggestion.CanApplyFromKeyboard)
        {
            return;
        }

        if (suggestion.Kind == ComposerSuggestionKind.ShellMode)
        {
            _composerTextBox.Focus();
            return;
        }

        if (suggestion.RuntimeAction is not null)
        {
            ClearComposerSuggestions();
            _composerTextBox.Focus();
            RunUiAction(() => ExecuteSelectedRuntimeActionTransactionAsync(suggestion.RuntimeAction.Value));
            return;
        }

        if (suggestion.ControlBuiltin is not null)
        {
            ClearComposerSuggestions();
            _composerTextBox.Focus();
            RunUiAction(() => ExecuteSelectedControlBuiltinCommandTransactionAsync(suggestion.ControlBuiltin.Value));
            return;
        }

        var current = _composerTextBox.Text ?? string.Empty;
        var start = Math.Clamp(suggestion.TokenStart, 0, current.Length);
        var end = Math.Clamp(suggestion.TokenEnd, start, current.Length);
        var next = current.Remove(start, end - start).Insert(start, suggestion.ReplacementText);
        var nextCaret = start + suggestion.ReplacementText.Length;
        _composerTextBox.Text = next;
        _composerTextBox.CaretIndex = nextCaret;
        _composerTextBox.SelectionStart = nextCaret;
        _composerTextBox.SelectionEnd = nextCaret;

        var mention = new TurnInlayPromptMention(suggestion.SourceText, start, start + suggestion.SourceText.Length);
        TurnInlayPromptPart? part = suggestion.Kind switch
        {
            ComposerSuggestionKind.AgentMention => new TurnInlayPromptAgentMentionPart(suggestion.MentionValue, mention),
            ComposerSuggestionKind.SkillMention => new TurnInlayPromptSkillPart(suggestion.MentionValue, mention),
            ComposerSuggestionKind.FileMention when suggestion.FileMention is { } file => CreateFilePromptPart(file, mention),
            _ => null,
        };
        if (part is not null)
        {
            _editableDraft = _editableDraft with { Parts = _editableDraft.Parts.Append(part).ToArray() };
            _composerDraftVersion++;
            CaptureEditedPromptHistoryDraft();
        }

        ClearComposerSuggestions();
        _composerTextBox.Focus();
    }

    private async Task ExecuteSelectedRuntimeActionTransactionAsync(TurnInlayRuntimeActionKind action)
    {
        var submittedDraft = CaptureComposerDraft();
        var lifecycle = Interlocked.Read(ref _lifecycleVersion);
        await RunOnUiThreadAsync(() =>
        {
            if (IsCompactRuntimeAction(action))
            {
                ClearSubmittedComposerCommandText();
            }
            else
            {
                ClearSubmittedComposerDraft();
            }
            _composerTextBox.Focus();
        });
        var restoreVersion = _composerDraftVersion;

        try
        {
            await ExecuteRuntimeActionAsync(action).ConfigureAwait(false);
        }
        catch
        {
            await this.Dispatcher.InvokeAsync(() =>
            {
                if (lifecycle != Interlocked.Read(ref _lifecycleVersion)) return;
                if (IsCompactRuntimeAction(action))
                {
                    RestoreSubmittedComposerCommandTextIfUnchanged(submittedDraft.Text, restoreVersion);
                }
                else
                {
                    RestoreSubmittedComposerDraftIfUnchanged(submittedDraft, restoreVersion);
                }
            });
            throw;
        }
    }

    private bool IsExactEnabledCompactCommand(string text)
    {
        return TryParseSlashCommandInput(text, out var commandName, out var arguments)
            && string.IsNullOrWhiteSpace(arguments)
            && TryGetEnabledRuntimeActionCommand(commandName, out var option, out _)
            && IsCompactRuntimeAction(option.Kind);
    }

    private static bool IsCompactRuntimeAction(TurnInlayRuntimeActionKind action)
    {
        return action == TurnInlayRuntimeActionKind.Compact;
    }

    private async Task ExecuteSelectedControlBuiltinCommandTransactionAsync(ControlBuiltinCommandKind kind)
    {
        var submittedDraft = CaptureComposerDraft();
        var lifecycle = Interlocked.Read(ref _lifecycleVersion);
        await RunOnUiThreadAsync(() =>
        {
            ClearSubmittedComposerDraft();
            _composerTextBox.Focus();
        });
        var restoreVersion = _composerDraftVersion;

        try
        {
            await ExecuteControlBuiltinCommandAsync(kind).ConfigureAwait(false);
        }
        catch
        {
            await this.Dispatcher.InvokeAsync(() =>
            {
                if (lifecycle != Interlocked.Read(ref _lifecycleVersion)) return;
                RestoreSubmittedComposerDraftIfUnchanged(submittedDraft, restoreVersion);
            });
            throw;
        }
    }

    private TurnInlayEditablePrompt CaptureComposerDraft() => _editableDraft;

    private static bool TryGetCurrentComposerToken(string text, int caretIndex, out string token, out int tokenStart, out int tokenEnd)
    {
        var caret = Math.Clamp(caretIndex, 0, text.Length);
        tokenStart = caret;
        while (tokenStart > 0 && !char.IsWhiteSpace(text[tokenStart - 1]))
        {
            tokenStart--;
        }

        tokenEnd = caret;
        while (tokenEnd < text.Length && !char.IsWhiteSpace(text[tokenEnd]))
        {
            tokenEnd++;
        }

        if (tokenStart == tokenEnd)
        {
            token = string.Empty;
            return false;
        }

        token = text[tokenStart..tokenEnd];
        return true;
    }

    private static TurnInlayPromptFilePart CreateFilePromptPart(TurnInlayFileMentionOption fileMention, TurnInlayPromptMention mention)
    {
        var fileName = Path.GetFileName(fileMention.Path);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = fileMention.Display;
        }

        return new TurnInlayPromptFilePart(CreateFileMentionUrl(fileMention.Path), fileMention.IsDirectory ? "application/x-directory" : GuessMimeType(fileName), fileName)
        {
            Mention = mention,
        };
    }

    private static string CreateFileMentionUrl(string path)
    {
        if (Uri.TryCreate(path, UriKind.Absolute, out var absolute) && !string.IsNullOrWhiteSpace(absolute.Scheme))
        {
            return absolute.AbsoluteUri;
        }

        return $"file:///{path.Replace('\\', '/').TrimStart('/')}";
    }

    private static bool TryParseSlashCommandInput(string text, out string commandName, out string arguments)
    {
        var trimmed = text.TrimStart();
        if (!trimmed.StartsWith("/", StringComparison.Ordinal) || trimmed.Length == 1)
        {
            commandName = string.Empty;
            arguments = string.Empty;
            return false;
        }

        var body = trimmed[1..].TrimStart();
        var separator = body.IndexOfAny([' ', '\t', '\r', '\n']);
        commandName = separator < 0 ? body : body[..separator];
        arguments = separator < 0 ? string.Empty : body[(separator + 1)..];
        return !string.IsNullOrWhiteSpace(commandName);
    }

    private static bool TryParseShellCommandInput(string text, out string command)
    {
        var trimmed = text.TrimStart();
        if (!trimmed.StartsWith("!", StringComparison.Ordinal) || trimmed.Length == 1)
        {
            command = string.Empty;
            return false;
        }

        command = trimmed[1..].TrimStart();
        return !string.IsNullOrWhiteSpace(command);
    }

    private void OnComposerPastingFromClipboard(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        RunUiAction(() => RunComposerImportAsync(PasteComposerClipboardAsync));
    }

    private void OnComposerDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = e.DataTransfer.Contains(DataFormat.File)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnComposerDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true;
        RunUiAction(() => RunComposerImportAsync(operation => AddDataTransferAttachmentsAsync(e.DataTransfer, operation)));
    }

    private async Task PasteComposerClipboardAsync(ComposerImportOperation operation)
    {
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null)
        {
            return;
        }

        var attachments = await ReadClipboardAttachmentsAsync(clipboard).ConfigureAwait(false);
        if (attachments.Count > 0)
        {
            await this.Dispatcher.InvokeAsync(() => { if (IsCurrentComposerImport(operation)) AddComposerAttachments(attachments); });
            return;
        }

        var text = await clipboard.TryGetTextAsync().ConfigureAwait(false);
        if (!string.IsNullOrEmpty(text))
        {
            await this.Dispatcher.InvokeAsync(() => { if (IsCurrentComposerImport(operation)) ReplaceComposerSelection(text); });
        }
    }

    private async Task AddDataTransferAttachmentsAsync(IDataTransfer data, ComposerImportOperation operation)
    {
        var items = data.TryGetFiles();
        if (items is null)
        {
            return;
        }

        var attachments = new List<TurnInlayPromptAttachment>();
        foreach (var item in items)
        {
            using (item)
            {
                var attachment = await TryCreateAttachmentFromStorageItemAsync(item).ConfigureAwait(false);
                if (attachment is not null)
                {
                    attachments.Add(attachment);
                }
            }
        }

        if (attachments.Count > 0)
        {
            await this.Dispatcher.InvokeAsync(() => { if (IsCurrentComposerImport(operation)) AddComposerAttachments(attachments); });
        }
    }

    private static async Task<IReadOnlyList<TurnInlayPromptAttachment>> ReadClipboardAttachmentsAsync(IClipboard clipboard)
    {
        var attachments = new List<TurnInlayPromptAttachment>();
        var files = await clipboard.TryGetFilesAsync().ConfigureAwait(false);
        if (files is not null)
        {
            foreach (var item in files)
            {
                using (item)
                {
                    var attachment = await TryCreateAttachmentFromStorageItemAsync(item).ConfigureAwait(false);
                    if (attachment is not null)
                    {
                        attachments.Add(attachment);
                    }
                }
            }
        }

        if (attachments.Count > 0)
        {
            return attachments;
        }

        var bitmap = await clipboard.TryGetBitmapAsync().ConfigureAwait(false);
        if (bitmap is not null)
        {
            using (bitmap)
            {
                attachments.Add(await Task.Run(() => CreateBitmapAttachment(bitmap)).ConfigureAwait(false));
            }
        }

        return attachments;
    }

    private static async Task<TurnInlayPromptAttachment?> TryCreateAttachmentFromStorageItemAsync(IStorageItem item)
    {
        var name = string.IsNullOrWhiteSpace(item.Name) ? "attachment" : item.Name;
        var mimeType = item is IStorageFolder ? "application/x-directory" : GuessMimeType(name);

        if (item is IStorageFolder && item.Path is { Scheme: "file" } path)
        {
            return new TurnInlayPromptAttachment(path.AbsoluteUri, mimeType, name) { IsHostLocal = true };
        }

        if (item is not IStorageFile file)
        {
            return null;
        }

        var source = item.Path?.Scheme == "file" ? item.Path.AbsoluteUri : null;
        return await Task.Run(async () =>
        {
            await using var stream = await file.OpenReadAsync().ConfigureAwait(false);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer).ConfigureAwait(false);
            return new TurnInlayPromptAttachment(
                $"data:{mimeType};base64,{Convert.ToBase64String(buffer.GetBuffer(), 0, checked((int)buffer.Length))}",
                mimeType, name) { SourceUri = source, IsHostLocal = true };
        }).ConfigureAwait(false);
    }

    private static TurnInlayPromptAttachment CreateBitmapAttachment(Bitmap bitmap)
    {
        using var stream = new MemoryStream();
        bitmap.Save(stream);
        return new TurnInlayPromptAttachment(
            $"data:image/png;base64,{Convert.ToBase64String(stream.ToArray())}",
            "image/png",
            "clipboard.png");
    }

    private void AddComposerAttachments(IEnumerable<TurnInlayPromptAttachment> attachments)
    {
        var added = false;
        foreach (var attachment in attachments)
        {
            var part = TurnInlayEditablePrompts.File(attachment);
            _composerAttachments.Add(new ComposerAttachmentViewItem(part));
            _editableDraft = _editableDraft with { Parts = _editableDraft.Parts.Append(part).ToArray() };
            added = true;
        }

        if (added)
        {
            _composerDraftVersion++;
        }

        SyncComposerAttachmentVisibility();
        if (!_isApplyingPromptHistory) CaptureEditedPromptHistoryDraft();
    }

    private void SyncComposerAttachmentVisibility()
    {
        _composerAttachmentItems.IsVisible = _composerAttachments.Count > 0 && _viewModel.HasNoPendingInteraction;
    }

    private void OnRemoveComposerAttachmentClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { CommandParameter: ComposerAttachmentViewItem item })
        {
            if (_composerAttachments.Remove(item))
            {
                var parts = _editableDraft.Parts.ToList();
                parts.Remove(item.Part);
                _editableDraft = _editableDraft with { Parts = parts.ToArray() };
                _composerDraftVersion++;
                CaptureEditedPromptHistoryDraft();
            }

            SyncComposerAttachmentVisibility();
        }
    }

    private void ReplaceComposerSelection(string text)
    {
        var current = _composerTextBox.Text ?? string.Empty;
        var selectionStart = Math.Clamp(Math.Min(_composerTextBox.SelectionStart, _composerTextBox.SelectionEnd), 0, current.Length);
        var selectionEnd = Math.Clamp(Math.Max(_composerTextBox.SelectionStart, _composerTextBox.SelectionEnd), 0, current.Length);
        var next = current.Remove(selectionStart, selectionEnd - selectionStart).Insert(selectionStart, text);
        var nextCaret = selectionStart + text.Length;

        _composerTextBox.Text = next;
        _composerTextBox.CaretIndex = nextCaret;
        _composerTextBox.SelectionStart = nextCaret;
        _composerTextBox.SelectionEnd = nextCaret;
    }

    private static string GuessMimeType(string fileName)
    {
        return Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            ".bmp" => "image/bmp",
            ".svg" => "image/svg+xml",
            ".pdf" => "application/pdf",
            ".txt" or ".md" or ".markdown" or ".cs" or ".csproj" or ".sln" or ".json" or ".xml" or ".xaml" or ".axaml" or ".yaml" or ".yml" or ".js" or ".jsx" or ".ts" or ".tsx" or ".css" or ".html" or ".htm" or ".py" or ".ps1" or ".sh" or ".sql" or ".log" => "text/plain",
            _ => "application/octet-stream",
        };
    }

    private enum ComposerSuggestionKind
    {
        Command,
        ControlBuiltinCommand,
        RuntimeActionCommand,
        AgentMention,
        SkillMention,
        FileMention,
        ShellMode,
        Status,
    }

    private enum ControlBuiltinCommandKind
    {
        NewConversation,
    }

    private sealed record RuntimeActionCommandDescriptor(
        TurnInlayRuntimeActionKind Kind,
        string Name,
        string Title,
        string Description,
        IReadOnlyList<string>? CommandAliases = null)
    {
        public IReadOnlyList<string> Aliases { get; } = CommandAliases ?? Array.Empty<string>();

        public bool Matches(string name)
        {
            return string.Equals(Name, name, StringComparison.OrdinalIgnoreCase)
                || Aliases.Any(alias => string.Equals(alias, name, StringComparison.OrdinalIgnoreCase));
        }
    }

    private sealed record ControlBuiltinCommandDescriptor(
        ControlBuiltinCommandKind Kind,
        string Name,
        string Title,
        string Description,
        IReadOnlyList<string>? CommandAliases = null)
    {
        public IReadOnlyList<string> Aliases { get; } = CommandAliases ?? Array.Empty<string>();

        public bool Matches(string name)
        {
            return string.Equals(Name, name, StringComparison.OrdinalIgnoreCase)
                || Aliases.Any(alias => string.Equals(alias, name, StringComparison.OrdinalIgnoreCase));
        }
    }


    private sealed record ComposerSuggestionViewItem
    {
        private ComposerSuggestionViewItem(
            ComposerSuggestionKind kind,
            string shortcut,
            string title,
            string description,
            string kindText,
            string replacementText,
            string sourceText,
            string mentionValue,
            int tokenStart,
            int tokenEnd,
            TurnInlayRuntimeActionKind? runtimeAction = null,
            ControlBuiltinCommandKind? controlBuiltin = null,
            TurnInlayFileMentionOption? fileMention = null)
        {
            Kind = kind;
            Shortcut = shortcut;
            Title = title;
            Description = description;
            KindText = kindText;
            ReplacementText = replacementText;
            SourceText = sourceText;
            MentionValue = mentionValue;
            TokenStart = tokenStart;
            TokenEnd = tokenEnd;
            RuntimeAction = runtimeAction;
            ControlBuiltin = controlBuiltin;
            FileMention = fileMention;
        }

        public ComposerSuggestionKind Kind { get; }

        public string Shortcut { get; }

        public string Title { get; }

        public string Description { get; }

        public string KindText { get; }

        public string ReplacementText { get; }

        public string SourceText { get; }

        public string MentionValue { get; }

        public int TokenStart { get; }

        public int TokenEnd { get; }

        public TurnInlayRuntimeActionKind? RuntimeAction { get; }

        public ControlBuiltinCommandKind? ControlBuiltin { get; }

        public TurnInlayFileMentionOption? FileMention { get; }

        public bool IsSelected { get; private init; }

        public bool CanApplyFromKeyboard => Kind is ComposerSuggestionKind.Command or ComposerSuggestionKind.ControlBuiltinCommand or ComposerSuggestionKind.RuntimeActionCommand or ComposerSuggestionKind.AgentMention or ComposerSuggestionKind.SkillMention or ComposerSuggestionKind.FileMention;

        public string AutomationName => IsSelected
            ? $"Selected composer suggestion {Title}"
            : $"Composer suggestion {Title}";

        public string MetadataText => Description;

        public ComposerSuggestionViewItem WithSelection(bool isSelected)
        {
            return IsSelected == isSelected ? this : this with { IsSelected = isSelected };
        }

        public static ComposerSuggestionViewItem ForControlBuiltinCommand(ControlBuiltinCommandDescriptor descriptor, int tokenStart, int tokenEnd)
        {
            var aliases = descriptor.Aliases.Count == 0
                ? null
                : $"aliases {string.Join(", ", descriptor.Aliases.Select(alias => $"/{alias}"))}";
            var metadata = new[]
                {
                    descriptor.Description,
                    aliases,
                }
                .Where(value => !string.IsNullOrWhiteSpace(value));
            return new ComposerSuggestionViewItem(
                ComposerSuggestionKind.ControlBuiltinCommand,
                $"/{descriptor.Name}",
                descriptor.Title,
                string.Join(" - ", metadata.DefaultIfEmpty("Run control command")),
                "Control",
                string.Empty,
                $"/{descriptor.Name}",
                descriptor.Name,
                tokenStart,
                tokenEnd,
                controlBuiltin: descriptor.Kind);
        }

        public static ComposerSuggestionViewItem ForCommand(TurnInlayCommandOption command, int tokenStart, int tokenEnd)
        {
            var replacement = $"/{command.Name} ";
            var metadata = new[]
                {
                    command.Description,
                    command.Agent is null ? null : $"agent {command.Agent}",
                    command.Model is null ? null : $"model {command.Model}",
                    command.RunsAsSubtask == true ? "runs as subtask" : null,
                    command.Hints.Count == 0 ? null : string.Join(", ", command.Hints),
                    command.DisabledReason,
                }
                .Where(value => !string.IsNullOrWhiteSpace(value));
            return new ComposerSuggestionViewItem(
                ComposerSuggestionKind.Command,
                $"/{command.Name}",
                command.Name,
                string.Join(" - ", metadata.DefaultIfEmpty("Run slash command")),
                command.Source.ToString(),
                replacement,
                replacement.TrimEnd(),
                command.Name,
                tokenStart,
                tokenEnd);
        }

        public static ComposerSuggestionViewItem ForRuntimeActionCommand(RuntimeActionCommandDescriptor descriptor, TurnInlayRuntimeActionOption option, int tokenStart, int tokenEnd)
        {
            var aliases = descriptor.Aliases.Count == 0
                ? null
                : $"aliases {string.Join(", ", descriptor.Aliases.Select(alias => $"/{alias}"))}";
            var policy = option.RequiresHostPolicy ? "host policy" : null;
            var metadata = new[]
                {
                    option.Description,
                    descriptor.Description,
                    aliases,
                    policy,
                    option.DisabledReason,
                }
                .Where(value => !string.IsNullOrWhiteSpace(value));
            return new ComposerSuggestionViewItem(
                ComposerSuggestionKind.RuntimeActionCommand,
                $"/{descriptor.Name}",
                descriptor.Title,
                string.Join(" - ", metadata.DefaultIfEmpty("Run session action")),
                "Session action",
                string.Empty,
                $"/{descriptor.Name}",
                descriptor.Name,
                tokenStart,
                tokenEnd,
                descriptor.Kind);
        }

        public static ComposerSuggestionViewItem ForAgentMention(TurnInlayAgentOption agent, int tokenStart, int tokenEnd)
        {
            var replacement = $"@{agent.Name} ";
            return new ComposerSuggestionViewItem(
                ComposerSuggestionKind.AgentMention,
                $"@{agent.Name}",
                agent.Name,
                string.IsNullOrWhiteSpace(agent.Description) ? "Mention subagent" : agent.Description,
                "Agent",
                replacement,
                replacement.TrimEnd(),
                agent.Name,
                tokenStart,
                tokenEnd);
        }

        public static ComposerSuggestionViewItem ForSkillMention(TurnInlaySkillOption skill, int tokenStart, int tokenEnd)
        {
            var text = skill.Name.Any(char.IsWhiteSpace) ? $"@\"{skill.Name}\"" : $"@{skill.Name}";
            return new(ComposerSuggestionKind.SkillMention, text, skill.Name, skill.Description ?? "Mention skill", "Skill", text + " ", text, skill.Id, tokenStart, tokenEnd);
        }

        public static ComposerSuggestionViewItem ForFileMention(TurnInlayFileMentionOption file, int tokenStart, int tokenEnd)
        {
            var mentionValue = string.IsNullOrWhiteSpace(file.Display) ? file.Path : file.Display;
            var sourceText = mentionValue.Any(char.IsWhiteSpace)
                ? $"@\"{mentionValue}\""
                : $"@{mentionValue}";
            return new ComposerSuggestionViewItem(
                ComposerSuggestionKind.FileMention,
                "@file",
                mentionValue,
                file.Path,
                file.IsDirectory ? "Folder" : "File",
                $"{sourceText} ",
                sourceText,
                mentionValue,
                tokenStart,
                tokenEnd,
                fileMention: file);
        }

        public static ComposerSuggestionViewItem ForShellMode()
        {
            return new ComposerSuggestionViewItem(
                ComposerSuggestionKind.ShellMode,
                "!",
                "One-shot shell command",
                "Enter sends the command to the runtime shell seam; this is not an embedded terminal.",
                "Shell",
                string.Empty,
                string.Empty,
                string.Empty,
                0,
                0);
        }

        public static ComposerSuggestionViewItem ForStatus(string title, string description)
        {
            return new ComposerSuggestionViewItem(
                ComposerSuggestionKind.Status,
                string.Empty,
                title,
                description,
                "Status",
                string.Empty,
                string.Empty,
                string.Empty,
                0,
                0);
        }
    }

    private sealed class ComposerAttachmentViewItem
    {
        public ComposerAttachmentViewItem(TurnInlayPromptPart part)
        {
            Part = part;
            DisplayName = part switch
            {
                TurnInlayPromptFilePart file => string.IsNullOrWhiteSpace(file.FileName) ? "attachment" : file.FileName,
                TurnInlayPromptSkillPart skill => skill.Id,
                TurnInlayPromptAgentMentionPart agent => agent.AgentName,
                _ => "part",
            };
            Kind = part switch
            {
                TurnInlayPromptSkillPart => "Skill",
                TurnInlayPromptAgentMentionPart => "Agent",
                TurnInlayPromptFilePart { MimeType: "application/x-directory" } => "Folder",
                TurnInlayPromptFilePart file when file.MimeType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) => "Image",
                _ => "File",
            };
        }

        public TurnInlayPromptPart Part { get; }

        public string DisplayName { get; }

        public string Kind { get; }
    }
}
