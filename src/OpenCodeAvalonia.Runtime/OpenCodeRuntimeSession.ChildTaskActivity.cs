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

    private async Task<bool> RestartChildTaskActivitySubscriptionsAsync(CancellationToken cancellationToken)
    {
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _childTaskActivityConnectionGeneration++;
            var changed = ReconcileChildTaskActivitySubscriptions(GetPublishableChildTasks());
            return changed && RebuildChildTaskActivitySummaries();
        }
        finally
        {
            _stateLock.Release();
        }
    }

    private OpenCodeSessionBoundTask[] GetPublishableChildTasks()
    {
        return GetSafeActiveChildTasksInOrder()
            .Where(static task => task.CanPublishTaskEvents
                && task.Status == OpenCodeToolStatus.Running
                && IsBoundedChildTaskActivityIdentity(task.ChildSession.SessionId))
            .TakeLast(PendingChildTaskActivityMaxChildren)
            .ToArray();
    }

    private bool ReconcileChildTaskActivitySubscriptions(IReadOnlyList<OpenCodeSessionBoundTask> safeActiveTasks)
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
            _ = EnsureChildTaskActivitySubscription(task, out var subscriptionChanged);
            changed |= subscriptionChanged;
        }

        return changed;
    }

    private ChildTaskActivitySubscriptionState EnsureChildTaskActivitySubscription(
        OpenCodeSessionBoundTask task,
        out bool changed)
    {
        var childSessionId = task.ChildSession.SessionId.Trim();
        var activityGeneration = Interlocked.Read(ref _childTaskActivityGeneration);
        if (_childTaskActivitySubscriptions.TryGetValue(task.TaskKey, out var existing)
            && string.Equals(existing.ChildSessionId, childSessionId, StringComparison.Ordinal)
            && existing.ConnectionGeneration == _childTaskActivityConnectionGeneration
            && existing.ActivityGeneration == activityGeneration)
        {
            changed = false;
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
            _childTaskActivityConnectionGeneration,
            activityGeneration,
            cancellation);
        if (_pendingChildTaskActivity.TryGetValue(childSessionId, out var pending))
        {
            ApplyChildTaskActivityObservation(
                state.BufferedActivity,
                new ChildTaskActivityObservation(pending.ObservedActivity.Tools.Values.ToArray()),
                PendingChildTaskActivityMaxParts);
            state.BufferedRetrySummary = pending.RetrySummary;
            state.HasBufferedRetryUpdate = pending.RetrySummary is not null;
            RemovePendingChildTaskActivity(childSessionId);
        }

        _childTaskActivitySubscriptions[task.TaskKey] = state;
        var initialization = Task.Run(
            () => InitializeChildTaskActivitySubscriptionAsync(task.TaskKey, state, cancellation.Token),
            CancellationToken.None);
        TrackChildTaskActivityInitialization(initialization);
        RecordDiagnosticEvent(
            "child-task-activity",
            "session.messages",
            false,
            "state-init:started",
            task.TaskKey.SourceMessageId,
            null,
            null,
            null,
            routeMode: "state-plus-stream");
        return state;
    }

    private async Task InitializeChildTaskActivitySubscriptionAsync(
        OpenCodeSessionBoundTaskKey taskKey,
        ChildTaskActivitySubscriptionState state,
        CancellationToken cancellationToken)
    {
        try
        {
            var snapshot = await FetchChildTaskActivitySnapshotAsync(state.ChildSessionId, cancellationToken).ConfigureAwait(false);
            var changed = false;
            await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (!_childTaskActivitySubscriptions.TryGetValue(taskKey, out var current)
                    || !ReferenceEquals(current, state)
                    || state.ActivityGeneration != Interlocked.Read(ref _childTaskActivityGeneration)
                    || state.ConnectionGeneration != _childTaskActivityConnectionGeneration
                    || !TryGetCurrentPublishableChildTask(taskKey, state.ChildSessionId, out _))
                {
                    return;
                }

                var merged = new ChildTaskObservedActivityState();
                ApplyChildTaskActivityObservation(merged, snapshot, ChildTaskMaxParts);
                ApplyChildTaskActivityObservation(
                    merged,
                    new ChildTaskActivityObservation(state.BufferedActivity.Tools.Values.ToArray()),
                    ChildTaskMaxParts);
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
                changed = RebuildChildTaskActivitySummaries();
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
            }
            finally
            {
                _stateLock.Release();
            }

            if (changed)
            {
                NotifyChanged(OpenCodeSessionChangeKind.ToolActivity);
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
        await _stateLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_childTaskActivitySubscriptions.TryGetValue(taskKey, out var current)
                && ReferenceEquals(current, state))
            {
                state.BufferedActivity.Tools.Clear();
                state.BufferedRetrySummary = null;
                state.HasBufferedRetryUpdate = false;
                state.Failed = true;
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

    private bool TryGetCurrentPublishableChildTask(
        OpenCodeSessionBoundTaskKey taskKey,
        string childSessionId,
        out OpenCodeSessionBoundTask task)
    {
        task = GetPublishableChildTasks()
            .SingleOrDefault(candidate => candidate.TaskKey == taskKey
                && string.Equals(candidate.ChildSession.SessionId, childSessionId, StringComparison.Ordinal))!;
        return task is not null;
    }

    private async Task<ChildTaskActivityObservation> FetchChildTaskActivitySnapshotAsync(
        string childSessionId,
        CancellationToken cancellationToken)
    {
        var path = $"/session/{Uri.EscapeDataString(childSessionId)}/message?limit={ChildTaskActivityBootstrapMessageLimit.ToString(CultureInfo.InvariantCulture)}";
        using var page = await SendChildTaskPageRequestAsync(path, ChildTaskActivityBootstrapMaxBytes, cancellationToken).ConfigureAwait(false);
        if (page.Document.RootElement.ValueKind != JsonValueKind.Array)
        {
            throw new ChildTaskAcquisitionException("activity-page-shape");
        }

        var tools = new List<ObservedChildToolPart>();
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
            foreach (var part in parts.EnumerateArray())
            {
                partCount++;
                if (partCount > ChildTaskActivityBootstrapMaxParts)
                {
                    throw new ChildTaskAcquisitionException("activity-part-cap");
                }

                if (role == "assistant"
                    && part.ValueKind == JsonValueKind.Object
                    && IsToolPart(part)
                    && TryReadObservedChildToolPart(
                        part,
                        messageId.Trim(),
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

        return new ChildTaskActivityObservation(tools);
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
        }

        if (replaceRetrySummary)
        {
            state.HasBufferedRetryUpdate = true;
            state.BufferedRetrySummary = NormalizePendingChildTaskActivitySummary(retrySummary);
        }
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
        long connectionGeneration,
        long activityGeneration,
        CancellationTokenSource initializationCts)
    {
        public string ChildSessionId { get; } = childSessionId;

        public long ConnectionGeneration { get; } = connectionGeneration;

        public long ActivityGeneration { get; } = activityGeneration;

        public CancellationTokenSource InitializationCts { get; } = initializationCts;

        public ChildTaskObservedActivityState BufferedActivity { get; } = new();

        public OpenCodeTaskActivitySummary? BufferedRetrySummary { get; set; }

        public bool HasBufferedRetryUpdate { get; set; }

        public bool Initialized { get; set; }

        public bool Failed { get; set; }
    }
}
