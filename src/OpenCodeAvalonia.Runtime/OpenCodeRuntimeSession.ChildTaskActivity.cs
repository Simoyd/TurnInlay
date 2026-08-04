using System.Globalization;
using System.Text.Json;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

public sealed partial class OpenCodeRuntimeSession
{
    private const int ChildTaskActivityBootstrapMessageLimit = 80;
    private const int ChildTaskActivityBootstrapMaxParts = 512;
    private const long ChildTaskActivityBootstrapMaxBytes = 1024 * 1024;

    private readonly Dictionary<OpenCodeSessionBoundTaskKey, ChildTaskActivitySubscriptionState> _childTaskActivitySubscriptions = [];
    private readonly object _childTaskActivityInitializationSync = new();
    private readonly HashSet<Task> _childTaskActivityInitializationTasks = [];
    private long _childTaskActivityConnectionGeneration;

    private async Task<OpenCodeSessionChangeKind> RestartChildTaskActivitySubscriptionsAsync(
        string expectedSessionId,
        RuntimeEventConnectionOwnership connectionOwnership,
        CancellationToken cancellationToken)
    {
        var commit = await MutatePublicStateAsync(
            () =>
            {
                EnsureCurrentEventConnectionOwnership(expectedSessionId, connectionOwnership);
                _childTaskActivityConnectionGeneration++;
                var changed = ReconcileChildTaskActivitySubscriptions(
                    GetPublishableChildTasks(),
                    allowDurableBoundaryBootstrap: true);
                _ = changed && RebuildChildTaskActivitySummaries();
                return changed;
            },
            cancellationToken).ConfigureAwait(false);
        return commit.ChangeKind;
    }

    private OpenCodeSessionBoundTask[] GetPublishableChildTasks()
    {
        return GetSafeActiveChildTasksInOrder(includeResumedActivity: true)
            .Where(static task => task.CanPublishInvocationActivity
                && task.Status == OpenCodeToolStatus.Running
                && IsBoundedChildTaskActivityIdentity(task.ChildSession.SessionId))
            .TakeLast(PendingChildTaskActivityMaxChildren)
            .ToArray();
    }

    private bool ReconcileChildTaskActivitySubscriptions(
        IReadOnlyList<OpenCodeSessionBoundTask> safeActiveTasks,
        bool allowDurableBoundaryBootstrap = false)
    {
        var eligibleKeys = safeActiveTasks.Select(static task => task.TaskKey).ToHashSet();
        foreach (var pair in _childTaskActivitySubscriptions.ToArray())
        {
            if (eligibleKeys.Contains(pair.Key))
            {
                continue;
            }

            CancelChildTaskActivitySubscription(pair.Value);
            _childTaskActivitySubscriptions.Remove(pair.Key);
        }

        var changed = false;
        foreach (var task in safeActiveTasks)
        {
            _ = EnsureChildTaskActivitySubscription(
                task,
                out var subscriptionChanged,
                allowDurableBoundaryBootstrap);
            changed |= subscriptionChanged;
        }

        return changed;
    }

    private ChildTaskActivitySubscriptionState EnsureChildTaskActivitySubscription(
        OpenCodeSessionBoundTask task,
        out bool changed,
        bool allowDurableBoundaryBootstrap = false,
        ChildTaskMessageOwnership? messageOwnership = null)
    {
        var childSessionId = task.ChildSession.SessionId.Trim();
        var activityGeneration = Interlocked.Read(ref _childTaskActivityGeneration);
        var parentSessionId = SessionId;
        var connectionOwnership = CaptureCurrentEventConnectionOwnership();
        if (_childTaskActivitySubscriptions.TryGetValue(task.TaskKey, out var existing)
            && string.Equals(existing.ChildSessionId, childSessionId, StringComparison.Ordinal)
            && string.Equals(existing.ParentSessionId, parentSessionId, StringComparison.Ordinal)
            && existing.ConnectionOwnership == connectionOwnership
            && string.Equals(existing.ExactTurnMessageId, task.ChildTurnMessageId, StringComparison.Ordinal)
            && existing.RequiresExactTurnBoundary == (task.InputClassification == OpenCodeTaskInputClassification.Supplied)
            && existing.ConnectionGeneration == _childTaskActivityConnectionGeneration
            && existing.ActivityGeneration == activityGeneration)
        {
            changed = false;
            if (ApplyChildTaskMessageOwnership(existing, messageOwnership))
            {
                MarkChildTaskActivitySubscriptionFailed(existing);
                changed = true;
            }

            if (!existing.Failed
                && !existing.InitializationStarted
                && (!existing.RequiresExactTurnBoundary
                    || existing.BoundaryObserved
                    || allowDurableBoundaryBootstrap
                    || HasBufferedChildTaskToolObservation(existing)))
            {
                StartChildTaskActivityInitialization(task.TaskKey, existing);
            }

            return existing;
        }

        if (existing is not null)
        {
            CancelChildTaskActivitySubscription(existing);
        }

        changed = _retainedChildTaskActivitySummaries.Remove(task.TaskKey);
        changed |= _retryChildTaskActivitySummaries.Remove(task.TaskKey);
        changed |= _observedChildTaskActivity.Remove(task.TaskKey);

        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token);
        var state = new ChildTaskActivitySubscriptionState(
            childSessionId,
            parentSessionId,
            connectionOwnership,
            _childTaskActivityConnectionGeneration,
            activityGeneration,
            task.ChildTurnMessageId,
            task.InputClassification == OpenCodeTaskInputClassification.Supplied,
            cancellation);
        if (_pendingChildTaskActivity.TryGetValue(childSessionId, out var pending))
        {
            if (pending.ConflictDetected || pending.ObservedActivity.ConflictDetected)
            {
                MarkChildTaskActivitySubscriptionFailed(state);
            }
            else
            {
                foreach (var ownership in pending.MessageOwnership.Values)
                {
                    if (ApplyChildTaskMessageOwnership(state, ownership))
                    {
                        MarkChildTaskActivitySubscriptionFailed(state);
                        break;
                    }
                }

                var pendingObservation = FilterChildTaskActivityObservation(
                    state,
                    new ChildTaskActivityObservation(pending.ObservedActivity.Tools.Values.ToArray()));
                if (!state.Failed && pendingObservation is not null)
                {
                    ApplyChildTaskActivityObservation(
                        state.BufferedActivity,
                        pendingObservation,
                        PendingChildTaskActivityMaxParts);
                    if (state.BufferedActivity.ConflictDetected)
                    {
                        MarkChildTaskActivitySubscriptionFailed(state);
                    }
                }
                if (!state.Failed && !state.RequiresExactTurnBoundary)
                {
                    state.BufferedRetrySummary = pending.RetrySummary;
                    state.HasBufferedRetryUpdate = pending.RetrySummary is not null;
                }
            }
            RemovePendingChildTaskActivity(childSessionId);
        }

        if (ApplyChildTaskMessageOwnership(state, messageOwnership))
        {
            MarkChildTaskActivitySubscriptionFailed(state);
        }

        _childTaskActivitySubscriptions[task.TaskKey] = state;
        if (!state.Failed
            && (!state.RequiresExactTurnBoundary
                || state.BoundaryObserved
                || allowDurableBoundaryBootstrap
                || HasBufferedChildTaskToolObservation(state)))
        {
            StartChildTaskActivityInitialization(task.TaskKey, state);
        }

        return state;
    }

    private static bool ApplyChildTaskMessageOwnership(
        ChildTaskActivitySubscriptionState state,
        ChildTaskMessageOwnership? ownership)
    {
        if (ownership is null || string.IsNullOrWhiteSpace(state.ExactTurnMessageId))
        {
            return false;
        }

        if (state.ConflictingMessageIds.Contains(ownership.MessageId))
        {
            return true;
        }

        if (state.MessageOwnership.TryGetValue(ownership.MessageId, out var existing))
        {
            if (existing == ownership)
            {
                return false;
            }

            state.MessageOwnership.Remove(ownership.MessageId);
            state.ConflictingMessageIds.Add(ownership.MessageId);
            state.AuthorizedAssistantMessageIds.Remove(ownership.MessageId);
            if (string.Equals(ownership.MessageId, state.ExactTurnMessageId, StringComparison.Ordinal))
            {
                state.BoundaryObserved = false;
            }

            return true;
        }

        state.MessageOwnership.Add(ownership.MessageId, ownership);

        if (ownership.Role == OpenCodeMessageRole.User
            && string.Equals(ownership.MessageId, state.ExactTurnMessageId, StringComparison.Ordinal))
        {
            state.BoundaryObserved = true;
            return false;
        }

        if (ownership.Role == OpenCodeMessageRole.Assistant
            && string.Equals(ownership.ParentMessageId, state.ExactTurnMessageId, StringComparison.Ordinal))
        {
            state.AuthorizedAssistantMessageIds.Add(ownership.MessageId);
        }

        return false;
    }

    private static bool HasBufferedChildTaskToolObservation(ChildTaskActivitySubscriptionState state)
    {
        return state.BufferedActivity.Tools.Count > 0 || state.UnownedTools.Count > 0;
    }

    private static void MarkChildTaskActivitySubscriptionFailed(
        ChildTaskActivitySubscriptionState state,
        string failureReason = "conflicting-exact-turn-facts")
    {
        state.Failed = true;
        state.FailureReason = failureReason;
        state.BoundaryObserved = false;
        state.AuthorizedAssistantMessageIds.Clear();
        state.UnownedTools.Clear();
        state.BufferedActivity.Clear();
        state.BufferedRetrySummary = null;
        state.HasBufferedRetryUpdate = false;
        CancelChildTaskActivitySubscription(state);
    }

    private void StartChildTaskActivityInitialization(
        OpenCodeSessionBoundTaskKey taskKey,
        ChildTaskActivitySubscriptionState state)
    {
        if (state.InitializationStarted)
        {
            return;
        }

        state.InitializationStarted = true;
        var initialization = Task.Run(
            () => InitializeChildTaskActivitySubscriptionAsync(taskKey, state, state.InitializationCts.Token),
            CancellationToken.None);
        TrackChildTaskActivityInitialization(initialization);
        RecordDiagnosticEvent(
            "child-task-activity",
            "session.messages",
            false,
            "state-init:started",
            taskKey.SourceMessageId,
            null,
            null,
            null,
            routeMode: "state-plus-stream");
    }

    private async Task InitializeChildTaskActivitySubscriptionAsync(
        OpenCodeSessionBoundTaskKey taskKey,
        ChildTaskActivitySubscriptionState state,
        CancellationToken cancellationToken)
    {
        try
        {
            var snapshot = await FetchChildTaskActivitySnapshotAsync(
                state.ChildSessionId,
                state.RequiresExactTurnBoundary ? state.ExactTurnMessageId : null,
                cancellationToken).ConfigureAwait(false);
            var changeKind = OpenCodeSessionChangeKind.None;
            await _eventApplicationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                EnsureCurrentEventConnectionOwnership(state.ParentSessionId, state.ConnectionOwnership);
                var commit = await MutatePublicStateAsync(
                    () =>
                    {
                    EnsureCurrentEventConnectionOwnership(state.ParentSessionId, state.ConnectionOwnership);
                    if (!_childTaskActivitySubscriptions.TryGetValue(taskKey, out var current)
                        || !ReferenceEquals(current, state)
                        || state.ActivityGeneration != Interlocked.Read(ref _childTaskActivityGeneration)
                        || state.ConnectionGeneration != _childTaskActivityConnectionGeneration
                        || !TryGetCurrentPublishableChildTask(
                            taskKey,
                            state.ChildSessionId,
                            state.ExactTurnMessageId,
                            out _))
                    {
                        return false;
                    }

                    var merged = new ChildTaskObservedActivityState();
                    foreach (var ownership in snapshot.MessageOwnership)
                    {
                        if (ApplyChildTaskMessageOwnership(state, ownership))
                        {
                            throw new ChildTaskAcquisitionException("activity-message-conflict");
                        }
                    }
                    var promotedUnowned = TakeAuthorizedUnownedChildTaskActivity(state);

                    ApplyChildTaskActivityObservation(merged, snapshot.Observation, ChildTaskMaxParts);
                    ApplyChildTaskActivityObservation(
                        merged,
                        new ChildTaskActivityObservation(state.BufferedActivity.Tools.Values.ToArray()),
                        ChildTaskMaxParts);
                    if (promotedUnowned is not null)
                    {
                        ApplyChildTaskActivityObservation(merged, promotedUnowned, ChildTaskMaxParts);
                    }
                    if (merged.ConflictDetected)
                    {
                        throw new ChildTaskAcquisitionException("activity-tool-conflict");
                    }

                    if (merged.Tools.Count == 0)
                    {
                        _observedChildTaskActivity.Remove(taskKey);
                        _retainedChildTaskActivitySummaries.Remove(taskKey);
                    }
                    else
                    {
                        _observedChildTaskActivity[taskKey] = merged;
                        var summary = SelectChildTaskActivitySummary(merged);
                        if (summary is null)
                        {
                            _retainedChildTaskActivitySummaries.Remove(taskKey);
                        }
                        else
                        {
                            _retainedChildTaskActivitySummaries[taskKey] = summary;
                        }
                    }

                    if (state.HasBufferedRetryUpdate)
                    {
                        if (state.BufferedRetrySummary is null)
                        {
                            _retryChildTaskActivitySummaries.Remove(taskKey);
                        }
                        else
                        {
                            _retryChildTaskActivitySummaries[taskKey] = state.BufferedRetrySummary;
                        }
                    }

                    state.BufferedActivity.Tools.Clear();
                    state.BufferedRetrySummary = null;
                    state.HasBufferedRetryUpdate = false;
                    state.Initialized = true;
                    _ = RebuildChildTaskActivitySummaries();
                    RecordDiagnosticEvent(
                        "child-task-activity",
                        "session.messages",
                        false,
                        $"state-init:completed:tools{merged.Tools.Count}",
                        taskKey.SourceMessageId,
                        null,
                        null,
                        null,
                        routeMode: "state-plus-stream");
                    return true;
                    },
                    cancellationToken).ConfigureAwait(false);
                changeKind = commit.ChangeKind;

                if (changeKind != OpenCodeSessionChangeKind.None)
                {
                    EnsureCurrentEventConnectionOwnership(state.ParentSessionId, state.ConnectionOwnership);
                    PublishCommittedProjectionChange(
                        changeKind,
                        state.ConnectionOwnership,
                        state.ParentSessionId);
                }
            }
            finally
            {
                _eventApplicationLock.Release();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (ChildTaskAcquisitionException ex)
        {
            await MarkChildTaskActivityInitializationFailedAsync(taskKey, state, ex.Code).ConfigureAwait(false);
        }
        catch
        {
            await MarkChildTaskActivityInitializationFailedAsync(taskKey, state, "unexpected").ConfigureAwait(false);
        }
        finally
        {
            state.InitializationCts.Dispose();
        }
    }

    private async Task MarkChildTaskActivityInitializationFailedAsync(
        OpenCodeSessionBoundTaskKey taskKey,
        ChildTaskActivitySubscriptionState state,
        string reason)
    {
        await _eventApplicationLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!IsCurrentEventConnectionOwnership(state.ParentSessionId, state.ConnectionOwnership))
            {
                return;
            }

            await _stateLock.WaitAsync().ConfigureAwait(false);
            try
            {
                if (IsCurrentEventConnectionOwnership(state.ParentSessionId, state.ConnectionOwnership)
                    && _childTaskActivitySubscriptions.TryGetValue(taskKey, out var current)
                    && ReferenceEquals(current, state))
                {
                    state.BufferedActivity.Tools.Clear();
                    state.BufferedRetrySummary = null;
                    state.HasBufferedRetryUpdate = false;
                    state.Failed = true;
                    state.FailureReason = "state-init-failed";
                    RecordDiagnosticEvent(
                        "child-task-activity",
                        "session.messages",
                        false,
                        $"state-init:failed:{reason}",
                        taskKey.SourceMessageId,
                        null,
                        null,
                        null,
                        routeMode: "state-plus-stream");
                }
            }
            finally
            {
                _stateLock.Release();
            }
        }
        finally
        {
            _eventApplicationLock.Release();
        }
    }

    private bool TryGetCurrentPublishableChildTask(
        OpenCodeSessionBoundTaskKey taskKey,
        string childSessionId,
        string? exactTurnMessageId,
        out OpenCodeSessionBoundTask task)
    {
        task = GetPublishableChildTasks()
            .SingleOrDefault(candidate => candidate.TaskKey == taskKey
                && string.Equals(candidate.ChildSession.SessionId, childSessionId, StringComparison.Ordinal)
                && string.Equals(candidate.ChildTurnMessageId, exactTurnMessageId, StringComparison.Ordinal))!;
        return task is not null;
    }

    private async Task<ChildTaskActivitySnapshot> FetchChildTaskActivitySnapshotAsync(
        string childSessionId,
        string? exactTurnMessageId,
        CancellationToken cancellationToken)
    {
        var path = $"/session/{Uri.EscapeDataString(childSessionId)}/message?limit={ChildTaskActivityBootstrapMessageLimit.ToString(CultureInfo.InvariantCulture)}";
        using var page = await SendChildTaskPageRequestAsync(path, ChildTaskActivityBootstrapMaxBytes, cancellationToken).ConfigureAwait(false);
        if (page.Document.RootElement.ValueKind != JsonValueKind.Array)
        {
            throw new ChildTaskAcquisitionException("activity-page-shape");
        }

        var tools = new List<ObservedChildToolPart>();
        var messageOwnership = new Dictionary<string, ChildTaskMessageOwnership>(StringComparer.Ordinal);
        var boundaryFound = string.IsNullOrWhiteSpace(exactTurnMessageId);
        var messageCount = 0;
        var partCount = 0;
        foreach (var message in page.Document.RootElement.EnumerateArray())
        {
            messageCount++;
            if (messageCount > ChildTaskActivityBootstrapMessageLimit
                || message.ValueKind != JsonValueKind.Object
                || !TryGetSingleProperty(message, "info", out var info, out var duplicateInfo)
                || duplicateInfo
                || info.ValueKind != JsonValueKind.Object
                || !TryGetRequiredSingleString(info, "id", out var messageId)
                || !TryGetRequiredSingleString(info, "role", out var role)
                || role is not ("user" or "assistant")
                || !TryReadOptionalSingleText(info, out var parentMessageId, "parentID")
                || !TryReadOptionalSingleText(info, out var messageOwner, "sessionID")
                || !string.IsNullOrWhiteSpace(messageOwner)
                    && !string.Equals(messageOwner, childSessionId, StringComparison.Ordinal)
                || !IsBoundedChildTaskActivityIdentity(messageId)
                || !TryGetSingleProperty(message, "parts", out var parts, out var duplicateParts)
                || duplicateParts
                || parts.ValueKind != JsonValueKind.Array)
            {
                throw new ChildTaskAcquisitionException("activity-message-shape");
            }

            var ordinal = 0;
            var createdAt = TryReadChildActivityMessageCreatedAt(info);
            var normalizedMessageId = messageId.Trim();
            var ownership = new ChildTaskMessageOwnership(
                normalizedMessageId,
                string.IsNullOrWhiteSpace(parentMessageId) ? null : parentMessageId.Trim(),
                role == "user" ? OpenCodeMessageRole.User : OpenCodeMessageRole.Assistant);
            if (messageOwnership.TryGetValue(normalizedMessageId, out var existingOwnership)
                && existingOwnership != ownership)
            {
                throw new ChildTaskAcquisitionException("activity-message-conflict");
            }

            messageOwnership.TryAdd(normalizedMessageId, ownership);
            if (role == "user"
                && !string.IsNullOrWhiteSpace(exactTurnMessageId)
                && string.Equals(normalizedMessageId, exactTurnMessageId, StringComparison.Ordinal))
            {
                boundaryFound = true;
            }

            var assistantAuthorized = role == "assistant"
                && (string.IsNullOrWhiteSpace(exactTurnMessageId)
                    || string.Equals(parentMessageId, exactTurnMessageId, StringComparison.Ordinal));
            foreach (var part in parts.EnumerateArray())
            {
                partCount++;
                if (partCount > ChildTaskActivityBootstrapMaxParts)
                {
                    throw new ChildTaskAcquisitionException("activity-part-cap");
                }

                if (assistantAuthorized
                    && part.ValueKind == JsonValueKind.Object
                    && IsToolPart(part)
                    && TryReadObservedChildToolPart(
                        part,
                        normalizedMessageId,
                        childSessionId,
                        createdAt,
                        ordinal,
                        out var observed)
                    && IsBoundedPendingChildTaskActivityObservation(new ChildTaskActivityObservation([observed])))
                {
                    tools.Add(observed);
                }

                ordinal++;
            }
        }

        if (!boundaryFound)
        {
            throw new ChildTaskAcquisitionException("activity-turn-boundary-missing");
        }

        var validatedActivity = new ChildTaskObservedActivityState();
        ApplyChildTaskActivityObservation(
            validatedActivity,
            new ChildTaskActivityObservation(tools),
            ChildTaskActivityBootstrapMaxParts);
        if (validatedActivity.ConflictDetected)
        {
            throw new ChildTaskAcquisitionException("activity-tool-conflict");
        }

        return new ChildTaskActivitySnapshot(
            new ChildTaskActivityObservation(validatedActivity.Tools.Values.ToArray()),
            messageOwnership.Values.ToArray());
    }

    private void BufferChildTaskActivityObservation(
        ChildTaskActivitySubscriptionState state,
        ChildTaskActivityObservation? observation,
        bool replaceRetrySummary,
        OpenCodeTaskActivitySummary? retrySummary)
    {
        if (state.Failed)
        {
            return;
        }

        if (observation is not null && IsBoundedPendingChildTaskActivityObservation(observation))
        {
            ApplyChildTaskActivityObservation(state.BufferedActivity, observation, PendingChildTaskActivityMaxParts);
            if (state.BufferedActivity.ConflictDetected)
            {
                MarkChildTaskActivitySubscriptionFailed(state);
                return;
            }
        }

        if (replaceRetrySummary && !state.RequiresExactTurnBoundary)
        {
            state.HasBufferedRetryUpdate = true;
            state.BufferedRetrySummary = NormalizePendingChildTaskActivitySummary(retrySummary);
        }
    }

    private static ChildTaskActivityObservation? FilterChildTaskActivityObservation(
        ChildTaskActivitySubscriptionState state,
        ChildTaskActivityObservation? observation)
    {
        if (observation is null || !state.RequiresExactTurnBoundary)
        {
            return observation;
        }

        var tools = observation.Tools
            .Where(tool => state.AuthorizedAssistantMessageIds.Contains(tool.Identity.MessageId))
            .ToArray();
        foreach (var tool in observation.Tools.Where(tool => !state.AuthorizedAssistantMessageIds.Contains(tool.Identity.MessageId)))
        {
            if (state.MessageOwnership.ContainsKey(tool.Identity.MessageId))
            {
                continue;
            }

            if (state.UnownedTools.Keys.Any(identity =>
                    (string.Equals(identity.PartId, tool.Identity.PartId, StringComparison.Ordinal)
                        && identity != tool.Identity)
                    || (string.Equals(identity.MessageId, tool.Identity.MessageId, StringComparison.Ordinal)
                        && string.Equals(identity.ToolCallId, tool.Identity.ToolCallId, StringComparison.Ordinal)
                        && identity != tool.Identity)))
            {
                MarkChildTaskActivitySubscriptionFailed(state, "conflicting-tool-identity");
                return null;
            }

            if (state.UnownedTools.TryGetValue(tool.Identity, out var existing))
            {
                var order = MergeChildTaskActivityOrder(existing.Order, tool.Order);
                state.UnownedTools[tool.Identity] = tool.TitledSummary is null
                    ? existing with { Order = order }
                    : tool with { Order = order };
            }
            else if (state.UnownedTools.Count < PendingChildTaskActivityMaxParts)
            {
                state.UnownedTools.Add(tool.Identity, tool);
            }
            else
            {
                MarkChildTaskActivitySubscriptionFailed(state, "activity-buffer-overflow");
                return null;
            }
        }

        return tools.Length == 0 ? null : new ChildTaskActivityObservation(tools);
    }

    private static ChildTaskActivityObservation? TakeAuthorizedUnownedChildTaskActivity(
        ChildTaskActivitySubscriptionState state)
    {
        var tools = state.UnownedTools.Values
            .Where(tool => state.AuthorizedAssistantMessageIds.Contains(tool.Identity.MessageId))
            .ToArray();
        foreach (var tool in tools)
        {
            state.UnownedTools.Remove(tool.Identity);
        }

        return tools.Length == 0 ? null : new ChildTaskActivityObservation(tools);
    }

    private static void CancelChildTaskActivitySubscription(ChildTaskActivitySubscriptionState state)
    {
        try
        {
            state.InitializationCts.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private void CancelAllChildTaskActivitySubscriptions()
    {
        foreach (var state in _childTaskActivitySubscriptions.Values)
        {
            CancelChildTaskActivitySubscription(state);
        }

        _childTaskActivitySubscriptions.Clear();
    }

    private void TrackChildTaskActivityInitialization(Task task)
    {
        lock (_childTaskActivityInitializationSync)
        {
            _childTaskActivityInitializationTasks.Add(task);
        }

        _ = task.ContinueWith(
            completed =>
            {
                lock (_childTaskActivityInitializationSync)
                {
                    _childTaskActivityInitializationTasks.Remove(completed);
                }
            },
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private async Task DrainChildTaskActivityInitializationsAsync()
    {
        while (true)
        {
            Task[] tasks;
            lock (_childTaskActivityInitializationSync)
            {
                tasks = _childTaskActivityInitializationTasks.ToArray();
            }

            if (tasks.Length == 0)
            {
                return;
            }

            await Task.WhenAll(tasks).ConfigureAwait(false);
        }
    }

    private sealed class ChildTaskActivitySubscriptionState(
        string childSessionId,
        string parentSessionId,
        RuntimeEventConnectionOwnership connectionOwnership,
        long connectionGeneration,
        long activityGeneration,
        string? exactTurnMessageId,
        bool requiresExactTurnBoundary,
        CancellationTokenSource initializationCts)
    {
        public string ChildSessionId { get; } = childSessionId;

        public string ParentSessionId { get; } = parentSessionId;

        public RuntimeEventConnectionOwnership ConnectionOwnership { get; } = connectionOwnership;

        public long ConnectionGeneration { get; } = connectionGeneration;

        public long ActivityGeneration { get; } = activityGeneration;

        public string? ExactTurnMessageId { get; } = exactTurnMessageId;

        public bool RequiresExactTurnBoundary { get; } = requiresExactTurnBoundary;

        public bool BoundaryObserved { get; set; }

        public Dictionary<string, ChildTaskMessageOwnership> MessageOwnership { get; } = new(StringComparer.Ordinal);

        public HashSet<string> ConflictingMessageIds { get; } = new(StringComparer.Ordinal);

        public HashSet<string> AuthorizedAssistantMessageIds { get; } = new(StringComparer.Ordinal);

        public Dictionary<ObservedChildToolIdentity, ObservedChildToolPart> UnownedTools { get; } = [];

        public CancellationTokenSource InitializationCts { get; } = initializationCts;

        public ChildTaskObservedActivityState BufferedActivity { get; } = new();

        public OpenCodeTaskActivitySummary? BufferedRetrySummary { get; set; }

        public bool HasBufferedRetryUpdate { get; set; }

        public bool InitializationStarted { get; set; }

        public bool Initialized { get; set; }

        public bool Failed { get; set; }

        public string? FailureReason { get; set; }
    }

    private sealed record ChildTaskActivitySnapshot(
        ChildTaskActivityObservation Observation,
        IReadOnlyList<ChildTaskMessageOwnership> MessageOwnership);
}
