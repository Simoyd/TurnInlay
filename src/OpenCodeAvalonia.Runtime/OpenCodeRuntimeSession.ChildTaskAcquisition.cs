using System.Collections.ObjectModel;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

public sealed partial class OpenCodeRuntimeSession
{
    private const int ChildTaskPageLimit = 100;
    private const int ChildTaskMaxPages = 20;
    private const int ChildTaskMaxMessages = 2000;
    private const int ChildTaskMaxParts = 10_000;
    private const long ChildTaskMaxBytes = 8L * 1024 * 1024;
    private const int ChildTaskSchedulerCapacity = 64;
    private static readonly TimeSpan ChildTaskAcquisitionDeadline = TimeSpan.FromSeconds(10);

    private readonly object _childTaskSchedulerSync = new();
    private readonly LinkedList<OpenCodeSessionBoundTaskKey> _childTaskSchedulerQueue = new();
    private readonly Dictionary<OpenCodeSessionBoundTaskKey, ChildTaskScheduledState> _childTaskScheduledStates = [];
    private readonly Dictionary<OpenCodeSessionBoundTaskKey, VerifiedCompletedTaskReceipt> _verifiedCompletedTaskReceipts = [];
    private readonly SemaphoreSlim _childTaskSchedulerSignal = new(0);
    private readonly List<Task> _childTaskSchedulerWorkers = [];
    private CancellationTokenSource? _childTaskSchedulerCts;
    private HttpClient? _childTaskHttpClient;
    private bool _childTaskSchedulerDisposing;
    private long _childTaskParentGeneration;

    private IReadOnlyList<OpenCodeChildTaskLifecycle> GetChildTaskLifecycles()
    {
        var current = ExtractChildTaskLifecycles(GetChildTaskAcquisitionVisibleMessages(), SessionId, Capabilities.ChildSessions);
        var receipts = SnapshotVerifiedCompletedTaskReceipts();
        if (receipts.Count == 0)
        {
            return current;
        }

        var currentKeys = current
            .Where(static lifecycle => lifecycle.Authority == OpenCodeTaskBindingAuthority.ExactLiveOrigin)
            .Select(static lifecycle => new OpenCodeSessionBoundTaskKey(
                lifecycle.ParentSessionId,
                lifecycle.SourceMessageId,
                lifecycle.ToolCallId))
            .ToHashSet();
        var result = current.ToList();
        foreach (var receipt in receipts.OrderBy(static receipt => receipt.Timestamp))
        {
            if (currentKeys.Contains(receipt.TaskKey)
                || !IsInteractionVisible(receipt.TaskKey.SourceMessageId, receipt.TaskKey.ToolCallId))
            {
                continue;
            }

            result.RemoveAll(lifecycle => string.Equals(lifecycle.ParentSessionId, receipt.TaskKey.ParentSessionId, StringComparison.Ordinal)
                && string.Equals(lifecycle.SourceMessageId, receipt.TaskKey.SourceMessageId, StringComparison.Ordinal)
                && string.Equals(lifecycle.ToolCallId, receipt.TaskKey.ToolCallId, StringComparison.Ordinal));
            result.Add(new OpenCodeChildTaskLifecycle(
                new OpenCodeSessionReference(
                    receipt.ChildSessionId,
                    receipt.TaskKey.ParentSessionId,
                    null,
                    null,
                    null,
                    null,
                    receipt.TaskKey.SourceMessageId,
                    receipt.TaskKey.ToolCallId),
                receipt.TaskKey.ParentSessionId,
                receipt.TaskKey.SourceMessageId,
                receipt.TaskKey.ToolCallId,
                OpenCodeToolStatus.Completed,
                receipt.Timestamp)
            {
                Authority = OpenCodeTaskBindingAuthority.VerifiedCompletedReceipt,
                OriginAgent = receipt.Agent,
                OriginAgentProvenance = receipt.AgentProvenance,
                InputAgentProvenance = receipt.InputAgentProvenance,
                OriginBackground = false,
                VerifiedDescription = receipt.Description,
                InputClassification = receipt.InputClassification,
                InvocationActivityAuthorized = receipt.InvocationActivityAuthorized,
                ChildTurnMessageId = receipt.ChildTurnMessageId,
            });
        }

        return result.ToReadOnly();
    }

    private IReadOnlyList<OpenCodeMessage> GetChildTaskAcquisitionVisibleMessages()
    {
        return HasMissingRevertBoundary(_liveMessages)
            ? Array.Empty<OpenCodeMessage>()
            : GetVisibleLiveMessages(_liveMessages);
    }

    private void ReconcileChildTaskAcquisitionQueue()
    {
        if (_disposed || string.IsNullOrWhiteSpace(SessionId) || _httpClient?.BaseAddress is null)
        {
            CancelAllChildTaskAcquisition();
            return;
        }

        var expectedEventSessionId = SessionId;
        RuntimeEventConnectionOwnership connectionOwnership;
        try
        {
            connectionOwnership = CaptureCurrentEventConnectionOwnership();
            EnsureCurrentEventConnectionOwnership(expectedEventSessionId, connectionOwnership);
        }
        catch (OperationCanceledException)
        {
            CancelAllChildTaskAcquisition();
            return;
        }

        _ = PruneVerifiedCompletedTaskReceiptsToLiveTasks();
        var candidates = new List<ChildTaskAcquisitionRequest>();
        var staleReceiptKeys = new HashSet<OpenCodeSessionBoundTaskKey>();
        var eligible = new Dictionary<OpenCodeSessionBoundTaskKey, ChildTaskAcquisitionRequest>();
        foreach (var lifecycle in ExtractChildTaskLifecycles(GetChildTaskAcquisitionVisibleMessages(), SessionId, Capabilities.ChildSessions))
        {
            if (lifecycle.Status != OpenCodeToolStatus.Completed
                || lifecycle.Authority != OpenCodeTaskBindingAuthority.ExactLiveOrigin
                || lifecycle.OriginBackground != false
                || lifecycle.InputClassification is not (OpenCodeTaskInputClassification.Fresh or OpenCodeTaskInputClassification.Supplied)
                || !lifecycle.InvocationActivityAuthorized
                || string.IsNullOrWhiteSpace(lifecycle.OriginAgent)
                || string.IsNullOrWhiteSpace(lifecycle.ChildSession.SessionId))
            {
                continue;
            }

            var key = new OpenCodeSessionBoundTaskKey(
                lifecycle.ParentSessionId.Trim(),
                lifecycle.SourceMessageId.Trim(),
                lifecycle.ToolCallId.Trim());
            if (!TryFindLiveTaskTool(key, out var sourceMessage, out var sourceTool)
                || sourceTool.Status != OpenCodeToolStatus.Completed
                || sourceTool.PresentationFacts is not { } facts
                || facts.TaskInputClassification != lifecycle.InputClassification
                || facts.BackgroundMalformed
                || facts.Background == true)
            {
                continue;
            }

            var request = new ChildTaskAcquisitionRequest(
                key,
                lifecycle.ChildSession.SessionId.Trim(),
                NormalizeTaskAgent(lifecycle.OriginAgent),
                facts.Description ?? sourceTool.Title ?? "task",
                _requestWorkspacePath,
                _childTaskParentGeneration,
                expectedEventSessionId,
                connectionOwnership,
                CreateTaskRevision(lifecycle, sourceMessage, sourceTool),
                _timeProvider.GetTimestamp(),
                lifecycle.InputClassification,
                lifecycle.ChildTurnMessageId);
            candidates.Add(request);
            if (HasVerifiedCompletedTaskReceipt(request.TaskKey)
                && !HasCurrentVerifiedCompletedTaskReceipt(request))
            {
                staleReceiptKeys.Add(request.TaskKey);
            }
        }

        if (staleReceiptKeys.Count > 0)
        {
            _ = RemoveVerifiedCompletedTaskReceipts((key, _) => staleReceiptKeys.Contains(key));
        }

        foreach (var request in candidates)
        {
            if (!HasCurrentVerifiedCompletedTaskReceipt(request))
            {
                eligible[request.TaskKey] = request;
            }
        }

        CancelChildTaskAcquisitionExcept(eligible.Keys);
        foreach (var request in eligible.Values)
        {
            EnqueueChildTaskAcquisition(request);
        }

    }

    private bool TryFindLiveTaskTool(
        OpenCodeSessionBoundTaskKey key,
        out OpenCodeMessage message,
        out OpenCodeToolMessagePart tool)
    {
        return TryFindTaskTool(GetChildTaskAcquisitionVisibleMessages(), key, out message, out tool);
    }

    private bool TryFindCanonicalTaskTool(
        OpenCodeSessionBoundTaskKey key,
        out OpenCodeMessage message,
        out OpenCodeToolMessagePart tool)
    {
        return TryFindTaskTool(_liveMessages, key, out message, out tool);
    }

    private static bool TryFindTaskTool(
        IReadOnlyList<OpenCodeMessage> messages,
        OpenCodeSessionBoundTaskKey key,
        out OpenCodeMessage message,
        out OpenCodeToolMessagePart tool)
    {
        message = null!;
        tool = null!;
        var matches = messages
            .Where(candidate => string.Equals(candidate.Id, key.SourceMessageId, StringComparison.Ordinal))
            .SelectMany(candidate => candidate.Parts
                .OfType<OpenCodeToolMessagePart>()
                .Where(part => string.Equals(part.CallId, key.ToolCallId, StringComparison.Ordinal)
                    && OpenCodeToolIdentity.Is(part.ToolName, "task"))
                .Select(part => (Message: candidate, Tool: part)))
            .ToArray();
        if (matches.Length != 1)
        {
            return false;
        }

        (message, tool) = matches[0];
        return true;
    }

    private static ChildTaskRevision CreateTaskRevision(
        OpenCodeChildTaskLifecycle lifecycle,
        OpenCodeMessage message,
        OpenCodeToolMessagePart tool)
    {
        return new ChildTaskRevision(
            lifecycle.ChildSession.SessionId.Trim(),
            lifecycle.OriginAgent?.Trim(),
            lifecycle.OriginAgentProvenance,
            lifecycle.InputAgentProvenance,
            lifecycle.OriginBackground,
            lifecycle.InputClassification,
            tool.Status,
            tool.PresentationFacts?.TaskInputClassification ?? OpenCodeTaskInputClassification.Unknown,
            tool.PresentationFacts?.Background,
            tool.PresentationFacts?.BackgroundMalformed ?? false,
            message.CreatedAt,
            lifecycle.ChildTurnMessageId);
    }

    private void EnqueueChildTaskAcquisition(ChildTaskAcquisitionRequest request)
    {
        lock (_childTaskSchedulerSync)
        {
            if (_disposed || _disposeCts.IsCancellationRequested || _childTaskSchedulerDisposing)
            {
                return;
            }

            EnsureChildTaskSchedulerStartedUnderLock();
            if (_childTaskScheduledStates.TryGetValue(request.TaskKey, out var existing))
            {
                var sameRevision = existing.Latest with { EnqueuedTimestamp = request.EnqueuedTimestamp }
                    == request;
                if (sameRevision && !existing.Cancelled)
                {
                    return;
                }

                existing.Latest = request;
                existing.RevisionEpoch++;
                existing.Cancelled = false;
                if (existing.Running)
                {
                }
                else if (!existing.Queued)
                {
                    QueueChildTaskStateUnderLock(existing);
                }

                return;
            }

            if (_childTaskScheduledStates.Count >= ChildTaskSchedulerCapacity)
            {
                return;
            }

            var state = new ChildTaskScheduledState(request);
            _childTaskScheduledStates.Add(request.TaskKey, state);
            QueueChildTaskStateUnderLock(state);
        }
    }

    private void QueueChildTaskStateUnderLock(ChildTaskScheduledState state)
    {
        if (state.Queued || state.QueueNode is not null)
        {
            return;
        }

        state.Queued = true;
        state.QueueNode = _childTaskSchedulerQueue.AddLast(state.Latest.TaskKey);
        _childTaskSchedulerSignal.Release();
    }

    private void RemoveQueuedChildTaskStateUnderLock(ChildTaskScheduledState state)
    {
        if (state.QueueNode is { } node)
        {
            _childTaskSchedulerQueue.Remove(node);
            state.QueueNode = null;
            state.Queued = false;
            _childTaskSchedulerSignal.Wait(0);
        }
    }

    private void EnsureChildTaskSchedulerStartedUnderLock()
    {
        if (_childTaskSchedulerCts is not null)
        {
            return;
        }

        if (_childTaskSchedulerDisposing)
        {
            return;
        }

        _childTaskSchedulerCts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token);
        for (var index = 0; index < OpenCodeSlowLaneLimiter.DefaultLimit; index++)
        {
            _childTaskSchedulerWorkers.Add(Task.Run(() => RunChildTaskSchedulerWorkerAsync(_childTaskSchedulerCts.Token)));
        }
    }

    private async Task RunChildTaskSchedulerWorkerAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await _childTaskSchedulerSignal.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            ChildTaskScheduledState? state = null;
            ChildTaskAcquisitionRequest request = default!;
            CancellationTokenSource? activeCts = null;
            long activeRevisionEpoch = 0;
            lock (_childTaskSchedulerSync)
            {
                while (_childTaskSchedulerQueue.First is { } node)
                {
                    _childTaskSchedulerQueue.RemoveFirst();
                    var key = node.Value;
                    if (!_childTaskScheduledStates.TryGetValue(key, out state)
                        || !ReferenceEquals(state.QueueNode, node)
                        || !state.Queued)
                    {
                        state = null;
                        continue;
                    }

                    state.QueueNode = null;
                    state.Queued = false;
                    if (state.Cancelled)
                    {
                        _childTaskScheduledStates.Remove(key);
                        state = null;
                        continue;
                    }

                    state.Running = true;
                    request = state.Latest;
                    activeRevisionEpoch = state.RevisionEpoch;
                    activeCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    state.ActiveCts = activeCts;
                    break;
                }
            }

            if (state is null || activeCts is null)
            {
                continue;
            }

            var remaining = ChildTaskAcquisitionDeadline - _timeProvider.GetElapsedTime(request.EnqueuedTimestamp);
            ITimer? deadlineTimer = null;
            if (remaining <= TimeSpan.Zero)
            {
                activeCts.Cancel();
            }
            else
            {
                deadlineTimer = _timeProvider.CreateTimer(
                    static state => ((CancellationTokenSource)state!).Cancel(),
                    activeCts,
                    remaining,
                    Timeout.InfiniteTimeSpan);
            }

            try
            {
                await AcquireCompletedTaskReceiptAsync(request, activeCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            catch (ChildTaskAcquisitionException)
            {
            }
            catch
            {
                // Privacy boundary: acquisition failure is intentionally omitted rather than promoted to LastError.
            }
            finally
            {
                lock (_childTaskSchedulerSync)
                {
                    if (ReferenceEquals(state.ActiveCts, activeCts))
                    {
                        state.ActiveCts = null;
                    }

                    state.Running = false;
                    if (!state.Cancelled
                        && state.RevisionEpoch != activeRevisionEpoch
                        && !cancellationToken.IsCancellationRequested
                        && !_childTaskSchedulerDisposing)
                    {
                        QueueChildTaskStateUnderLock(state);
                    }
                    else
                    {
                        _childTaskScheduledStates.Remove(request.TaskKey);
                    }
                }

                if (deadlineTimer is not null)
                {
                    await deadlineTimer.DisposeAsync().ConfigureAwait(false);
                }

                activeCts.Dispose();
            }
        }
    }

    private void CancelChildTaskAcquisitionExcept(IEnumerable<OpenCodeSessionBoundTaskKey> eligibleKeys)
    {
        var eligible = eligibleKeys.ToHashSet();
        lock (_childTaskSchedulerSync)
        {
            var remove = new List<OpenCodeSessionBoundTaskKey>();
            foreach (var pair in _childTaskScheduledStates)
            {
                if (eligible.Contains(pair.Key))
                {
                    continue;
                }

                pair.Value.Cancelled = true;
                pair.Value.RevisionEpoch++;
                pair.Value.ActiveCts?.Cancel();
                if (!pair.Value.Running)
                {
                    RemoveQueuedChildTaskStateUnderLock(pair.Value);
                    remove.Add(pair.Key);
                }
            }

            foreach (var key in remove)
            {
                _childTaskScheduledStates.Remove(key);
            }
        }
    }

    private void CancelAllChildTaskAcquisition()
    {
        lock (_childTaskSchedulerSync)
        {
            var remove = new List<OpenCodeSessionBoundTaskKey>();
            foreach (var pair in _childTaskScheduledStates)
            {
                pair.Value.Cancelled = true;
                pair.Value.RevisionEpoch++;
                pair.Value.ActiveCts?.Cancel();
                if (!pair.Value.Running)
                {
                    RemoveQueuedChildTaskStateUnderLock(pair.Value);
                    remove.Add(pair.Key);
                }
            }

            foreach (var key in remove)
            {
                _childTaskScheduledStates.Remove(key);
            }
        }
    }

    private void RetireChildTaskAcquisitionsForConnection(RuntimeEventConnectionOwnership connectionOwnership)
    {
        lock (_childTaskSchedulerSync)
        {
            var remove = new List<OpenCodeSessionBoundTaskKey>();
            foreach (var pair in _childTaskScheduledStates)
            {
                if (pair.Value.Latest.ConnectionOwnership != connectionOwnership)
                {
                    continue;
                }

                pair.Value.Cancelled = true;
                pair.Value.RevisionEpoch++;
                pair.Value.ActiveCts?.Cancel();
                if (!pair.Value.Running)
                {
                    RemoveQueuedChildTaskStateUnderLock(pair.Value);
                    remove.Add(pair.Key);
                }
            }

            foreach (var key in remove)
            {
                _childTaskScheduledStates.Remove(key);
            }

        }
    }

    private IReadOnlyList<VerifiedCompletedTaskReceipt> SnapshotVerifiedCompletedTaskReceipts()
    {
        lock (_childTaskSchedulerSync)
        {
            return _verifiedCompletedTaskReceipts.Values.ToArray();
        }
    }

    private bool HasCurrentVerifiedCompletedTaskReceipt(ChildTaskAcquisitionRequest request)
    {
        var revisionFingerprint = CreateTaskRevisionFingerprint(request.Revision);
        lock (_childTaskSchedulerSync)
        {
            if (!_verifiedCompletedTaskReceipts.TryGetValue(request.TaskKey, out var receipt))
            {
                return false;
            }

            return receipt.ParentGeneration == request.ParentGeneration
                && string.Equals(receipt.RevisionFingerprint, revisionFingerprint, StringComparison.Ordinal);
        }
    }

    private bool HasVerifiedCompletedTaskReceipt(OpenCodeSessionBoundTaskKey taskKey)
    {
        lock (_childTaskSchedulerSync)
        {
            return _verifiedCompletedTaskReceipts.ContainsKey(taskKey);
        }
    }

    private bool StoreVerifiedCompletedTaskReceipt(
        VerifiedCompletedTaskReceipt receipt)
    {
        var changed = false;
        lock (_childTaskSchedulerSync)
        {
            if (!_verifiedCompletedTaskReceipts.TryGetValue(receipt.TaskKey, out var existing)
                || existing != receipt)
            {
                _verifiedCompletedTaskReceipts[receipt.TaskKey] = receipt;
                changed = true;
            }
        }
        return changed;
    }

    private void ClearVerifiedCompletedTaskReceipts()
    {
        lock (_childTaskSchedulerSync)
        {
            _verifiedCompletedTaskReceipts.Clear();
        }
    }

    private bool RemoveVerifiedCompletedTaskReceipts(
        Func<OpenCodeSessionBoundTaskKey, VerifiedCompletedTaskReceipt, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        var changed = false;
        lock (_childTaskSchedulerSync)
        {
            foreach (var key in _verifiedCompletedTaskReceipts
                         .Where(pair => predicate(pair.Key, pair.Value))
                         .Select(static pair => pair.Key)
                         .ToArray())
            {
                changed |= _verifiedCompletedTaskReceipts.Remove(key);
            }
        }
        return changed;
    }

    private bool PruneVerifiedCompletedTaskReceiptsToLiveTasks()
    {
        var exactLifecyclesByKey = ExtractChildTaskLifecycles(
                _liveMessages,
                SessionId,
                Capabilities.ChildSessions)
            .Where(static lifecycle => lifecycle.Authority == OpenCodeTaskBindingAuthority.ExactLiveOrigin)
            .GroupBy(static lifecycle => new OpenCodeSessionBoundTaskKey(
                lifecycle.ParentSessionId,
                lifecycle.SourceMessageId,
                lifecycle.ToolCallId))
            .ToDictionary(static group => group.Key, static group => group.ToArray());
        var validKeys = SnapshotVerifiedCompletedTaskReceipts()
            .Where(receipt =>
            {
                if (!TryFindCanonicalTaskTool(receipt.TaskKey, out var message, out var tool)
                    || tool.Status != OpenCodeToolStatus.Completed
                    || tool.PresentationFacts is not { } facts
                    || facts.TaskInputClassification != receipt.InputClassification
                    || facts.BackgroundMalformed
                    || facts.Background == true
                    || receipt.ParentGeneration != _childTaskParentGeneration
                    || !string.Equals(
                        receipt.SourceRevisionFingerprint,
                        CreateTaskSourceRevisionFingerprint(message, tool),
                        StringComparison.Ordinal)
                    || !CurrentChildRouteAllowsVerifiedReceipt(receipt))
                {
                    return false;
                }

                if (!exactLifecyclesByKey.TryGetValue(receipt.TaskKey, out var exact))
                {
                    return true;
                }

                return exact.Length == 1
                    && string.Equals(
                        receipt.RevisionFingerprint,
                        CreateTaskRevisionFingerprint(CreateTaskRevision(exact[0], message, tool)),
                        StringComparison.Ordinal);
            })
            .Select(static receipt => receipt.TaskKey)
            .ToHashSet();
        return RemoveVerifiedCompletedTaskReceipts((key, _) => !validKeys.Contains(key));
    }

    private bool CurrentChildRouteAllowsVerifiedReceipt(VerifiedCompletedTaskReceipt receipt)
    {
        var currentChildRows = Capabilities.ChildSessions
            .Where(reference => string.Equals(reference.SessionId?.Trim(), receipt.ChildSessionId, StringComparison.Ordinal))
            .ToArray();
        var currentTaskRows = Capabilities.ChildSessions
            .Where(reference => reference.TaskOrigin is { } origin
                && string.Equals(origin.ParentSessionId, receipt.TaskKey.ParentSessionId, StringComparison.Ordinal)
                && string.Equals(origin.SourceMessageId, receipt.TaskKey.SourceMessageId, StringComparison.Ordinal)
                && string.Equals(origin.ToolCallId, receipt.TaskKey.ToolCallId, StringComparison.Ordinal))
            .ToArray();
        if (currentChildRows.Length == 0)
        {
            return currentTaskRows.Length == 0;
        }

        if (currentChildRows is not [var child]
            || child.TaskOriginAmbiguous
            || child.TaskOrigin is not { } origin
            || origin.Background
            || !string.Equals(origin.ParentSessionId, receipt.TaskKey.ParentSessionId, StringComparison.Ordinal)
            || !string.Equals(origin.SourceMessageId, receipt.TaskKey.SourceMessageId, StringComparison.Ordinal)
            || !string.Equals(origin.ToolCallId, receipt.TaskKey.ToolCallId, StringComparison.Ordinal)
            || !string.Equals(origin.ChildSessionId, receipt.ChildSessionId, StringComparison.Ordinal)
            || !string.Equals(origin.ChildTurnMessageId, receipt.ChildTurnMessageId, StringComparison.Ordinal)
            || origin.AgentProvenance != receipt.AgentProvenance
            || origin.AgentProvenance == OpenCodeTaskOriginAgentProvenance.Valid
                && !string.Equals(NormalizeTaskAgent(origin.Agent), receipt.Agent, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return currentTaskRows.Length == 1
            && string.Equals(currentTaskRows[0].SessionId?.Trim(), receipt.ChildSessionId, StringComparison.Ordinal);
    }

    private async Task DisposeChildTaskAcquisitionAsync()
    {
        Task[] workers;
        HttpClient? client;
        lock (_childTaskSchedulerSync)
        {
            _childTaskSchedulerDisposing = true;
            _childTaskSchedulerCts?.Cancel();
            foreach (var state in _childTaskScheduledStates.Values)
            {
                state.Cancelled = true;
                state.ActiveCts?.Cancel();
            }

            workers = _childTaskSchedulerWorkers.ToArray();
            client = _childTaskHttpClient;
            _childTaskHttpClient = null;
        }

        if (workers.Length > 0)
        {
            try
            {
                await Task.WhenAll(workers).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }

        client?.Dispose();
        lock (_childTaskSchedulerSync)
        {
            _childTaskSchedulerWorkers.Clear();
            _childTaskScheduledStates.Clear();
            _childTaskSchedulerQueue.Clear();
            _childTaskSchedulerCts?.Dispose();
            _childTaskSchedulerCts = null;
        }
    }

    private async Task AcquireCompletedTaskReceiptAsync(ChildTaskAcquisitionRequest request, CancellationToken cancellationToken)
    {
        EnsureCurrentEventConnectionOwnership(request.ExpectedEventSessionId, request.ConnectionOwnership);
        var preflight = await FetchExactTaskOriginAsync(request, cancellationToken).ConfigureAwait(false);
        EnsureCurrentEventConnectionOwnership(request.ExpectedEventSessionId, request.ConnectionOwnership);
        var aggregate = await FetchCompleteChildAggregateAsync(
            request.ChildSessionId,
            request.InputClassification == OpenCodeTaskInputClassification.Supplied
                ? request.ChildTurnMessageId
                : null,
            request.ConnectionOwnership,
            cancellationToken).ConfigureAwait(false);
        EnsureCurrentEventConnectionOwnership(request.ExpectedEventSessionId, request.ConnectionOwnership);
        var postflight = await FetchExactTaskOriginAsync(request, cancellationToken).ConfigureAwait(false);
        if (!Equals(preflight, postflight)
            || preflight.ConnectionOwnership != request.ConnectionOwnership
            || aggregate.ConnectionOwnership != request.ConnectionOwnership)
        {
            throw new ChildTaskAcquisitionException("origin-changed");
        }

        var summary = aggregate.ToolCallCount > 0 || aggregate.Duration is not null
            ? new OpenCodeTaskActivitySummary("task", OpenCodeToolStatus.Completed, null, DateTimeOffset.UtcNow)
            {
                Kind = OpenCodeTaskActivitySummaryKind.FinalSummary,
                ToolCallCount = aggregate.ToolCallCount > 0 ? aggregate.ToolCallCount : null,
                Duration = aggregate.Duration,
            }
            : null;
        var visibleChangeKind = OpenCodeSessionChangeKind.None;
        await _eventApplicationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureCurrentEventConnectionOwnership(request.ExpectedEventSessionId, request.ConnectionOwnership);
            var commit = await MutatePublicStateAsync(
                () =>
                {
                EnsureCurrentEventConnectionOwnership(request.ExpectedEventSessionId, request.ConnectionOwnership);
                if (_childTaskParentGeneration != request.ParentGeneration
                    || !TryFindLiveTaskTool(request.TaskKey, out var sourceMessage, out var sourceTool)
                    || sourceTool.Status != OpenCodeToolStatus.Completed
                    || !string.Equals(
                        sourceTool.PresentationFacts?.Description ?? sourceTool.Title ?? "task",
                        request.Description,
                        StringComparison.Ordinal))
                {
                    return false;
                }

                var current = ExtractChildTaskLifecycles(GetChildTaskAcquisitionVisibleMessages(), SessionId, Capabilities.ChildSessions)
                    .Where(lifecycle => lifecycle.Authority == OpenCodeTaskBindingAuthority.ExactLiveOrigin
                        && string.Equals(lifecycle.ParentSessionId, request.TaskKey.ParentSessionId, StringComparison.Ordinal)
                        && string.Equals(lifecycle.SourceMessageId, request.TaskKey.SourceMessageId, StringComparison.Ordinal)
                        && string.Equals(lifecycle.ToolCallId, request.TaskKey.ToolCallId, StringComparison.Ordinal))
                    .ToArray();
                if (current.Length != 1
                    || !string.Equals(current[0].ChildSession.SessionId, request.ChildSessionId, StringComparison.Ordinal)
                    || !string.Equals(NormalizeTaskAgent(current[0].OriginAgent), request.Agent, StringComparison.OrdinalIgnoreCase)
                    || CreateTaskRevision(current[0], sourceMessage, sourceTool) != request.Revision)
                {
                    return false;
                }

                var receipt = new VerifiedCompletedTaskReceipt(
                    request.TaskKey,
                    request.ChildSessionId,
                    request.ChildTurnMessageId,
                    request.Agent,
                    current[0].OriginAgentProvenance,
                    current[0].InputAgentProvenance,
                    request.Description,
                    summary,
                    DateTimeOffset.UtcNow,
                    request.ParentGeneration,
                    request.ConnectionOwnership,
                    CreateTaskRevisionFingerprint(request.Revision),
                    CreateTaskSourceRevisionFingerprint(sourceMessage, sourceTool),
                    request.InputClassification,
                    InvocationActivityAuthorized: true);
                var receiptStored = StoreVerifiedCompletedTaskReceipt(receipt);
                if (!receiptStored)
                {
                    return false;
                }
                RebuildCombinedState();
                return true;
                },
                cancellationToken).ConfigureAwait(false);
            visibleChangeKind = commit.ChangeKind;

            if (visibleChangeKind != OpenCodeSessionChangeKind.None)
            {
                EnsureCurrentEventConnectionOwnership(request.ExpectedEventSessionId, request.ConnectionOwnership);
                PublishCommittedProjectionChange(
                    visibleChangeKind,
                    request.ConnectionOwnership,
                    request.ExpectedEventSessionId);
            }
        }
        finally
        {
            _eventApplicationLock.Release();
        }
    }

    private async Task<ExactTaskOriginReceipt> FetchExactTaskOriginAsync(
        ChildTaskAcquisitionRequest request,
        CancellationToken cancellationToken)
    {
        var path = $"/session/{Uri.EscapeDataString(request.TaskKey.ParentSessionId)}/children";
        using var document = await SendChildTaskJsonRequestAsync(path, remainingBytes: ChildTaskMaxBytes, cancellationToken).ConfigureAwait(false);
        var references = ParseSessionReferences(
            document.RootElement,
            request.TaskKey.ParentSessionId,
            sourceMessageId: null,
            sourceToolCallId: null,
            _requestWorkspacePath,
            _workspaceIdentityComparer,
            _usesExplicitServerWorkspacePath);
        var childRows = references
            .Where(reference => reference.TaskOrigin is { } candidateOrigin
                && string.Equals(candidateOrigin.ParentSessionId, request.TaskKey.ParentSessionId, StringComparison.Ordinal)
                && string.Equals(candidateOrigin.SourceMessageId, request.TaskKey.SourceMessageId, StringComparison.Ordinal)
                && string.Equals(candidateOrigin.ToolCallId, request.TaskKey.ToolCallId, StringComparison.Ordinal))
            .ToArray();
        if (childRows.Length != 1
            || !string.Equals(childRows[0].SessionId, request.ChildSessionId, StringComparison.Ordinal)
            || childRows[0].TaskOrigin is not { } origin
            || !string.Equals(origin.ParentSessionId, request.TaskKey.ParentSessionId, StringComparison.Ordinal)
            || !string.Equals(origin.SourceMessageId, request.TaskKey.SourceMessageId, StringComparison.Ordinal)
            || !string.Equals(origin.ToolCallId, request.TaskKey.ToolCallId, StringComparison.Ordinal)
            || !string.Equals(origin.ChildSessionId, request.ChildSessionId, StringComparison.Ordinal)
            || origin.AgentProvenance != request.Revision.AgentProvenance
            || origin.AgentProvenance == OpenCodeTaskOriginAgentProvenance.Valid
                && !string.Equals(NormalizeTaskAgent(origin.Agent), request.Agent, StringComparison.OrdinalIgnoreCase)
            || request.InputClassification == OpenCodeTaskInputClassification.Supplied
                && (string.IsNullOrWhiteSpace(request.ChildTurnMessageId)
                    || !string.Equals(origin.ChildTurnMessageId, request.ChildTurnMessageId, StringComparison.Ordinal))
            || origin.Background)
        {
            throw new ChildTaskAcquisitionException("origin-unavailable");
        }

        return new ExactTaskOriginReceipt(
            request.TaskKey,
            request.ChildSessionId,
            request.Agent,
            request.Revision.AgentProvenance,
            request.ChildTurnMessageId,
            Background: false,
            WorkspaceTarget: request.WorkspaceTarget,
            ConnectionOwnership: request.ConnectionOwnership);
    }

    private async Task<ChildTaskAggregate> FetchCompleteChildAggregateAsync(
        string childSessionId,
        string? exactTurnMessageId,
        RuntimeEventConnectionOwnership connectionOwnership,
        CancellationToken cancellationToken)
    {
        var messages = new Dictionary<string, ChildAggregateMessage>(StringComparer.Ordinal);
        var cursorSet = new HashSet<string>(StringComparer.Ordinal);
        var totalBytes = 0L;
        var totalMessages = 0;
        var totalParts = 0;
        string? cursor = null;
        for (var page = 1; page <= ChildTaskMaxPages; page++)
        {
            var escapedChild = Uri.EscapeDataString(childSessionId);
            var path = cursor is null
                ? $"/session/{escapedChild}/message?limit={ChildTaskPageLimit.ToString(CultureInfo.InvariantCulture)}"
                : $"/session/{escapedChild}/message?limit={ChildTaskPageLimit.ToString(CultureInfo.InvariantCulture)}&before={Uri.EscapeDataString(cursor)}";
            using var pageResult = await SendChildTaskPageRequestAsync(path, ChildTaskMaxBytes - totalBytes, cancellationToken).ConfigureAwait(false);
            totalBytes += pageResult.BytesRead;
            var root = pageResult.Document.RootElement;
            if (root.ValueKind != JsonValueKind.Array)
            {
                throw new ChildTaskAcquisitionException("page-shape");
            }

            foreach (var element in root.EnumerateArray())
            {
                totalMessages++;
                if (totalMessages > ChildTaskMaxMessages)
                {
                    throw new ChildTaskAcquisitionException("aggregate-cap");
                }

                var message = ParseAggregateMessage(element, childSessionId, ref totalParts);
                if (messages.TryGetValue(message.Id, out var existing) && !AggregateMessageEquals(existing, message))
                {
                    throw new ChildTaskAcquisitionException("message-conflict");
                }

                messages.TryAdd(message.Id, message);
            }

            var next = pageResult.NextCursor;
            if (next is null)
            {
                return AggregateMessages(messages.Values, exactTurnMessageId, connectionOwnership);
            }

            if (page == ChildTaskMaxPages || !cursorSet.Add(next))
            {
                throw new ChildTaskAcquisitionException(page == ChildTaskMaxPages ? "page-cap" : "cursor-cycle");
            }

            cursor = next;
        }

        throw new ChildTaskAcquisitionException("page-cap");
    }

    private static ChildAggregateMessage ParseAggregateMessage(JsonElement element, string childSessionId, ref int totalParts)
    {
        if (element.ValueKind != JsonValueKind.Object
            || !TryGetSingleProperty(element, "info", out var info, out var duplicateInfo)
            || duplicateInfo
            || info.ValueKind != JsonValueKind.Object
            || !TryGetSingleProperty(element, "parts", out var parts, out var duplicateParts)
            || duplicateParts
            || parts.ValueKind != JsonValueKind.Array)
        {
            throw new ChildTaskAcquisitionException("message-shape");
        }

        if (!TryGetRequiredSingleString(info, "id", out var id)
            || !TryGetRequiredSingleString(info, "role", out var roleText)
            || !TryGetOptionalAggregateString(info, "sessionID", out var owner)
            || !TryGetOptionalAggregateString(info, "parentID", out var parentMessageId)
            || roleText is not ("user" or "assistant")
            || !string.IsNullOrWhiteSpace(owner) && !string.Equals(owner.Trim(), childSessionId, StringComparison.Ordinal))
        {
            throw new ChildTaskAcquisitionException("message-identity");
        }

        var created = TryReadAggregateTime(info, "created");
        var completed = TryReadAggregateTime(info, "completed");
        var normalizedParts = new List<ChildAggregatePart>();
        var ordinal = 0;
        foreach (var part in parts.EnumerateArray())
        {
            totalParts++;
            if (totalParts > ChildTaskMaxParts)
            {
                throw new ChildTaskAcquisitionException("aggregate-cap");
            }

            if (part.ValueKind != JsonValueKind.Object
                || !TryGetRequiredSingleString(part, "id", out var partId)
                || !TryGetRequiredSingleString(part, "type", out var type)
                || !TryGetOptionalAggregateString(part, "messageID", out var partMessageId)
                || !TryGetOptionalAggregateString(part, "sessionID", out var partOwner)
                || !string.IsNullOrWhiteSpace(partMessageId)
                    && !string.Equals(partMessageId.Trim(), id.Trim(), StringComparison.Ordinal)
                || !string.IsNullOrWhiteSpace(partOwner)
                    && !string.Equals(partOwner.Trim(), childSessionId, StringComparison.Ordinal))
            {
                throw new ChildTaskAcquisitionException("part-identity");
            }

            string? toolName = null;
            string? toolCallId = null;
            if (type == "tool"
                && (!TryGetRequiredSingleString(part, "tool", out toolName)
                    || string.IsNullOrWhiteSpace(toolName)
                    || !TryGetRequiredSingleString(part, "callID", out toolCallId)
                    || string.IsNullOrWhiteSpace(toolCallId)))
            {
                throw new ChildTaskAcquisitionException("tool-identity");
            }

            normalizedParts.Add(new ChildAggregatePart(
                HashStructuralIdentity(partId.Trim()),
                HashStructuralIdentity(id.Trim()),
                type,
                toolName,
                toolCallId?.Trim(),
                ordinal++));
        }

        return new ChildAggregateMessage(
            id.Trim(),
            roleText == "user" ? OpenCodeMessageRole.User : OpenCodeMessageRole.Assistant,
            string.IsNullOrWhiteSpace(owner) ? null : owner.Trim(),
            string.IsNullOrWhiteSpace(parentMessageId) ? null : parentMessageId.Trim(),
            created,
            completed,
            normalizedParts.ToArray());
    }

    private static bool TryGetOptionalAggregateString(JsonElement source, string propertyName, out string? value)
    {
        value = null;
        if (!TryGetSingleProperty(source, propertyName, out var element, out var duplicate))
        {
            return true;
        }

        if (duplicate || element.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = element.GetString();
        return true;
    }

    private static DateTimeOffset? TryReadAggregateTime(JsonElement info, string name)
    {
        if (!TryGetSingleProperty(info, "time", out var time, out var duplicateTime))
        {
            return null;
        }

        if (duplicateTime)
        {
            throw new ChildTaskAcquisitionException("time-conflict");
        }

        if (time.ValueKind != JsonValueKind.Object
            || !TryGetSingleProperty(time, name, out var value, out var duplicateValue))
        {
            return null;
        }

        if (duplicateValue)
        {
            throw new ChildTaskAcquisitionException("time-conflict");
        }

        if (value.ValueKind != JsonValueKind.Number
            || !value.TryGetInt64(out var milliseconds)
            || milliseconds < 0)
        {
            return null;
        }

        try
        {
            return DateTimeOffset.FromUnixTimeMilliseconds(milliseconds);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private static ChildTaskAggregate AggregateMessages(
        IEnumerable<ChildAggregateMessage> source,
        string? exactTurnMessageId,
        RuntimeEventConnectionOwnership connectionOwnership)
    {
        var messages = source.ToArray();
        Array.Sort(messages, static (left, right) => ComparePhysicalPosition(
            left.CreatedAt ?? DateTimeOffset.MaxValue,
            left.Id,
            right.CreatedAt ?? DateTimeOffset.MaxValue,
            right.Id));
        if (!string.IsNullOrWhiteSpace(exactTurnMessageId))
        {
            if (messages.Count(message => message.Role == OpenCodeMessageRole.User
                    && string.Equals(message.Id, exactTurnMessageId, StringComparison.Ordinal)) != 1)
            {
                throw new ChildTaskAcquisitionException("turn-boundary-unavailable");
            }

            messages = messages
                .Where(message => message.Role == OpenCodeMessageRole.User
                        && string.Equals(message.Id, exactTurnMessageId, StringComparison.Ordinal)
                    || message.Role == OpenCodeMessageRole.Assistant
                        && string.Equals(message.ParentMessageId, exactTurnMessageId, StringComparison.Ordinal))
                .ToArray();
        }
        var identifiedParts = new Dictionary<string, ChildAggregatePartFact>(StringComparer.Ordinal);
        var identifiedToolCalls = new Dictionary<string, ChildAggregateToolCallFact>(StringComparer.Ordinal);
        foreach (var message in messages)
        {
            foreach (var part in message.Parts.OrderBy(static part => part.Ordinal))
            {
                var fact = new ChildAggregatePartFact(part.MessageIdentityHash, part.Type, part.ToolName, part.ToolCallId);
                if (identifiedParts.TryGetValue(part.IdentityHash, out var existing) && existing != fact)
                {
                    throw new ChildTaskAcquisitionException("part-conflict");
                }

                identifiedParts.TryAdd(part.IdentityHash, fact);
                if (part.Type == "tool")
                {
                    if (string.IsNullOrWhiteSpace(part.ToolCallId))
                    {
                        throw new ChildTaskAcquisitionException("tool-identity");
                    }

                    var toolCallIdentity = HashStructuralIdentity(part.MessageIdentityHash, part.ToolCallId);
                    var toolCallFact = new ChildAggregateToolCallFact(part.IdentityHash, part.MessageIdentityHash, part.ToolName);
                    if (identifiedToolCalls.TryGetValue(toolCallIdentity, out var existingToolCall) && existingToolCall != toolCallFact)
                    {
                        throw new ChildTaskAcquisitionException("call-conflict");
                    }

                    identifiedToolCalls.TryAdd(toolCallIdentity, toolCallFact);
                }
            }
        }

        TimeSpan? duration = null;
        var firstUser = messages.FirstOrDefault(static message => message.Role == OpenCodeMessageRole.User);
        var latestAssistant = messages.LastOrDefault(static message => message.Role == OpenCodeMessageRole.Assistant);
        if (messages.All(static message => message.CreatedAt is not null)
            && firstUser is not null
            && latestAssistant?.CompletedAt is { } completed
            && latestAssistant.CreatedAt is { } latestAssistantCreated
            && firstUser.CreatedAt is { } created
            && completed >= latestAssistantCreated
            && completed >= created)
        {
            duration = completed - created;
        }

        return new ChildTaskAggregate(identifiedToolCalls.Count, duration, connectionOwnership);
    }

    private async Task<JsonDocument> SendChildTaskJsonRequestAsync(
        string path,
        long remainingBytes,
        CancellationToken cancellationToken)
    {
        using var result = await SendChildTaskPageRequestAsync(path, remainingBytes, cancellationToken).ConfigureAwait(false);
        if (result.NextCursor is not null)
        {
            throw new ChildTaskAcquisitionException("unexpected-continuation");
        }

        return JsonDocument.Parse(result.Document.RootElement.GetRawText());
    }

    private async Task<ChildTaskPageResult> SendChildTaskPageRequestAsync(
        string path,
        long remainingBytes,
        CancellationToken cancellationToken)
    {
        if (remainingBytes < 0)
        {
            throw new ChildTaskAcquisitionException("byte-cap");
        }

        EnsureServerLeaseRunning();
        var client = GetOrCreateChildTaskHttpClient();
        var expectedUri = new Uri(client.BaseAddress!, path);
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        using var limiterLease = await ResolveSlowLaneLimiter().AcquireAsync(cancellationToken).ConfigureAwait(false);
        EnsureServerLeaseRunning();
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        ValidateChildTaskResponse(response, expectedUri);
        if (response.Content.Headers.ContentLength is { } contentLength && contentLength > remainingBytes)
        {
            throw new ChildTaskAcquisitionException("byte-cap");
        }

        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using var limited = new CountingLimitStream(source, remainingBytes);
        JsonDocument document;
        try
        {
            document = await JsonDocument.ParseAsync(limited, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch (JsonException)
        {
            throw new ChildTaskAcquisitionException("json-malformed");
        }
        catch (InvalidDataException)
        {
            throw new ChildTaskAcquisitionException("byte-cap");
        }

        var nextCursor = ValidatePaginationHeaders(response, expectedUri);
        return new ChildTaskPageResult(document, limited.BytesRead, nextCursor);
    }

    private HttpClient GetOrCreateChildTaskHttpClient()
    {
        lock (_childTaskSchedulerSync)
        {
            if (_childTaskSchedulerDisposing || _disposed || _disposeCts.IsCancellationRequested)
            {
                throw new ChildTaskAcquisitionException("transport-unavailable");
            }

            if (_childTaskHttpClient is not null)
            {
                return _childTaskHttpClient;
            }

            var endpoint = _httpClient?.BaseAddress ?? throw new ChildTaskAcquisitionException("transport-unavailable");
            HttpClient client;
            if (_httpClientFactory is not null)
            {
                client = _httpClientFactory(endpoint);
            }
            else
            {
                client = OpenCodeSidecarConnectionSecurity.CreateNoRedirectHttpClient(endpoint);
            }

            client.BaseAddress = endpoint;
            client.Timeout = Timeout.InfiniteTimeSpan;
            OpenCodeSidecarConnectionSecurity.ApplyAuthorization(client, _sidecarCredentials);
            client.DefaultRequestHeaders.Remove("x-opencode-directory");
            client.DefaultRequestHeaders.Add("x-opencode-directory", Uri.EscapeDataString(_requestWorkspacePath));
            _childTaskHttpClient = client;
            return client;
        }
    }

    private static void ValidateChildTaskResponse(HttpResponseMessage response, Uri expectedUri)
    {
        if (response.StatusCode != HttpStatusCode.OK)
        {
            throw new ChildTaskAcquisitionException("http-status", (int)response.StatusCode);
        }

        var finalUri = response.RequestMessage?.RequestUri;
        if (finalUri is null
            || !SameOrigin(finalUri, expectedUri)
            || finalUri.UserInfo.Length != 0
            || finalUri.Fragment.Length != 0
            || !string.Equals(finalUri.GetComponents(UriComponents.PathAndQuery, UriFormat.UriEscaped), expectedUri.GetComponents(UriComponents.PathAndQuery, UriFormat.UriEscaped), StringComparison.Ordinal))
        {
            throw new ChildTaskAcquisitionException("origin-or-route");
        }

        var mediaType = response.Content.Headers.ContentType?.MediaType;
        var contentEncodings = response.Content.Headers.ContentEncoding.ToArray();
        var transferCodings = response.Headers.TransferEncoding
            .Select(static coding => coding.Value)
            .Where(static coding => !string.IsNullOrWhiteSpace(coding))
            .ToArray();
        var validTransferCoding = transferCodings.Length == 0
            || transferCodings.Length == 1
                && string.Equals(transferCodings[0], "chunked", StringComparison.OrdinalIgnoreCase)
                && response.Content.Headers.ContentLength is null;
        if (string.IsNullOrWhiteSpace(mediaType)
            || !(string.Equals(mediaType, "application/json", StringComparison.OrdinalIgnoreCase)
                || mediaType.EndsWith("+json", StringComparison.OrdinalIgnoreCase))
            || response.Content.Headers.ContentRange is not null
            || contentEncodings.Length > 1
            || contentEncodings.Any(encoding => !string.Equals(encoding, "identity", StringComparison.OrdinalIgnoreCase))
            || !validTransferCoding)
        {
            throw new ChildTaskAcquisitionException("response-headers");
        }
    }

    private static string? ValidatePaginationHeaders(HttpResponseMessage response, Uri expectedUri)
    {
        var cursorValues = response.Headers.TryGetValues("X-Next-Cursor", out var values)
            ? values.ToArray()
            : Array.Empty<string>();
        if (cursorValues.Length > 1)
        {
            throw new ChildTaskAcquisitionException("cursor-duplicate");
        }

        var cursor = cursorValues.Length == 0 ? null : cursorValues[0];
        if (cursor is not null && !IsValidCursor(cursor))
        {
            throw new ChildTaskAcquisitionException("cursor-malformed");
        }

        var linkValues = response.Headers.TryGetValues("Link", out var links) ? links.ToArray() : Array.Empty<string>();
        if (linkValues.Length > 0)
        {
            if (cursor is null || linkValues.Length != 1 || !TryParseExactNextLink(linkValues[0], out var linkUri))
            {
                throw new ChildTaskAcquisitionException("link-malformed");
            }

            var expectedNext = AppendBeforeCursor(expectedUri, cursor);
            if (!SameOrigin(linkUri, expectedNext)
                || linkUri.UserInfo.Length != 0
                || linkUri.Fragment.Length != 0
                || !string.Equals(linkUri.GetComponents(UriComponents.PathAndQuery, UriFormat.UriEscaped), expectedNext.GetComponents(UriComponents.PathAndQuery, UriFormat.UriEscaped), StringComparison.Ordinal))
            {
                throw new ChildTaskAcquisitionException("link-disagreement");
            }
        }

        return cursor;
    }

    private static bool IsValidCursor(string cursor)
    {
        return cursor.Length is > 0 and <= 1024
            && cursor.All(static character => character <= 0x7f
                && ((character >= 'A' && character <= 'Z')
                    || (character >= 'a' && character <= 'z')
                    || (character >= '0' && character <= '9')
                    || character is '-' or '_'));
    }

    private static bool TryParseExactNextLink(string value, out Uri uri)
    {
        uri = null!;
        if (value.Length > 4096 || value.Contains(','))
        {
            return false;
        }

        var separator = value.IndexOf('>');
        if (value.Length < 3 || value[0] != '<' || separator <= 1)
        {
            return false;
        }

        var attributes = value[(separator + 1)..].Trim();
        if (!string.Equals(attributes, "; rel=next", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(attributes, "; rel=\"next\"", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!Uri.TryCreate(value[1..separator], UriKind.Absolute, out var parsed) || parsed is null)
        {
            return false;
        }

        uri = parsed;
        return true;
    }

    private static Uri AppendBeforeCursor(Uri current, string cursor)
    {
        var builder = new UriBuilder(current);
        var query = builder.Query.TrimStart('?');
        if (query.Contains("before=", StringComparison.Ordinal))
        {
            var parts = query.Split('&')
                .Where(static part => !part.StartsWith("before=", StringComparison.Ordinal))
                .ToArray();
            query = string.Join("&", parts);
        }

        builder.Query = string.IsNullOrEmpty(query)
            ? $"before={Uri.EscapeDataString(cursor)}"
            : $"{query}&before={Uri.EscapeDataString(cursor)}";
        return builder.Uri;
    }

    private static bool SameOrigin(Uri left, Uri right)
    {
        return string.Equals(left.Scheme, right.Scheme, StringComparison.OrdinalIgnoreCase)
            && string.Equals(left.Host, right.Host, StringComparison.OrdinalIgnoreCase)
            && EffectivePort(left) == EffectivePort(right);
    }

    private static int EffectivePort(Uri uri)
    {
        if (!uri.IsDefaultPort)
        {
            return uri.Port;
        }

        return string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ? 443 : 80;
    }

    private static bool AggregateMessageEquals(ChildAggregateMessage left, ChildAggregateMessage right)
    {
        return left.Role == right.Role
            && string.Equals(left.OwnerSessionId, right.OwnerSessionId, StringComparison.Ordinal)
            && string.Equals(left.ParentMessageId, right.ParentMessageId, StringComparison.Ordinal)
            && left.CreatedAt == right.CreatedAt
            && left.CompletedAt == right.CompletedAt
            && left.Parts.Count == right.Parts.Count
            && left.Parts.Zip(right.Parts).All(static pair => pair.First == pair.Second);
    }

    private static string NormalizeTaskAgent(string? agent)
    {
        return OpenCodeTextNormalization.NormalizeSingleLine(agent) ?? string.Empty;
    }

    private static string HashStructuralIdentity(params string[] components)
    {
        var builder = new StringBuilder();
        foreach (var component in components)
        {
            var value = component ?? string.Empty;
            builder.Append(value.Length.ToString(CultureInfo.InvariantCulture));
            builder.Append(':');
            builder.Append(value);
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
    }

    private static string CreateTaskRevisionFingerprint(ChildTaskRevision revision)
    {
        return HashStructuralIdentity(
            revision.ChildSessionId,
            revision.Agent ?? string.Empty,
            revision.AgentProvenance.ToString(),
            revision.InputAgentProvenance.ToString(),
            revision.OriginBackground?.ToString() ?? string.Empty,
            revision.OriginInputClassification.ToString(),
            revision.Status.ToString(),
            revision.InputClassification.ToString(),
            revision.InputBackground?.ToString() ?? string.Empty,
            revision.BackgroundMalformed.ToString(),
            revision.SourceCreatedAt.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture),
            revision.ChildTurnMessageId ?? string.Empty);
    }

    private static string CreateTaskSourceRevisionFingerprint(OpenCodeMessage message, OpenCodeToolMessagePart tool)
    {
        var facts = tool.PresentationFacts;
        return HashStructuralIdentity(
            tool.Status.ToString(),
            message.CreatedAt.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture),
            tool.Title ?? string.Empty,
            tool.Input ?? string.Empty,
            tool.Summary ?? string.Empty,
            tool.ErrorText ?? string.Empty,
            facts?.Description ?? string.Empty,
            facts?.SubagentType ?? string.Empty,
            facts?.InputAgentProvenance.ToString() ?? string.Empty,
            facts?.Background?.ToString() ?? string.Empty,
            facts?.BackgroundMalformed.ToString() ?? string.Empty,
            facts?.TaskChildSessionId ?? string.Empty,
            facts?.TaskParentSessionId ?? string.Empty,
            facts?.TaskSuppliedSessionId ?? string.Empty,
            facts?.TaskChildTurnMessageId ?? string.Empty,
            facts?.TaskMetadataTitle ?? string.Empty,
            facts?.TaskMetadataDescription ?? string.Empty,
            facts?.TaskMetadataAgent ?? string.Empty,
            facts?.TaskMetadataModel?.ProviderId ?? string.Empty,
            facts?.TaskMetadataModel?.ModelId ?? string.Empty,
            facts?.TaskMetadataModel?.Variant ?? string.Empty,
            facts?.TaskMetadataBackground?.ToString() ?? string.Empty,
            facts?.TaskMetadataMalformed.ToString() ?? string.Empty,
            facts?.TaskInputClassification.ToString() ?? string.Empty);
    }

    private sealed class ChildTaskScheduledState(ChildTaskAcquisitionRequest latest)
    {
        public ChildTaskAcquisitionRequest Latest { get; set; } = latest;
        public long RevisionEpoch { get; set; } = 1;
        public bool Queued { get; set; }
        public LinkedListNode<OpenCodeSessionBoundTaskKey>? QueueNode { get; set; }
        public bool Running { get; set; }
        public bool Cancelled { get; set; }
        public CancellationTokenSource? ActiveCts { get; set; }
    }

    private sealed record ChildTaskAcquisitionRequest(
        OpenCodeSessionBoundTaskKey TaskKey,
        string ChildSessionId,
        string Agent,
        string Description,
        string WorkspaceTarget,
        long ParentGeneration,
        string ExpectedEventSessionId,
        RuntimeEventConnectionOwnership ConnectionOwnership,
        ChildTaskRevision Revision,
        long EnqueuedTimestamp,
        OpenCodeTaskInputClassification InputClassification,
        string? ChildTurnMessageId);

    private sealed record ChildTaskRevision(
        string ChildSessionId,
        string? Agent,
        OpenCodeTaskOriginAgentProvenance AgentProvenance,
        OpenCodeTaskInputAgentProvenance InputAgentProvenance,
        bool? OriginBackground,
        OpenCodeTaskInputClassification OriginInputClassification,
        OpenCodeToolStatus Status,
        OpenCodeTaskInputClassification InputClassification,
        bool? InputBackground,
        bool BackgroundMalformed,
        DateTimeOffset SourceCreatedAt,
        string? ChildTurnMessageId);

    private sealed record ExactTaskOriginReceipt(
        OpenCodeSessionBoundTaskKey TaskKey,
        string ChildSessionId,
        string Agent,
        OpenCodeTaskOriginAgentProvenance AgentProvenance,
        string? ChildTurnMessageId,
        bool Background,
        string WorkspaceTarget,
        RuntimeEventConnectionOwnership ConnectionOwnership);

    private sealed record VerifiedCompletedTaskReceipt(
        OpenCodeSessionBoundTaskKey TaskKey,
        string ChildSessionId,
        string? ChildTurnMessageId,
        string Agent,
        OpenCodeTaskOriginAgentProvenance AgentProvenance,
        OpenCodeTaskInputAgentProvenance InputAgentProvenance,
        string Description,
        OpenCodeTaskActivitySummary? Summary,
        DateTimeOffset Timestamp,
        long ParentGeneration,
        RuntimeEventConnectionOwnership ConnectionOwnership,
        string RevisionFingerprint,
        string SourceRevisionFingerprint,
        OpenCodeTaskInputClassification InputClassification,
        bool InvocationActivityAuthorized);

    private sealed record ChildAggregateMessage(
        string Id,
        OpenCodeMessageRole Role,
        string? OwnerSessionId,
        string? ParentMessageId,
        DateTimeOffset? CreatedAt,
        DateTimeOffset? CompletedAt,
        IReadOnlyList<ChildAggregatePart> Parts);

    private sealed record ChildAggregatePart(
        string IdentityHash,
        string MessageIdentityHash,
        string Type,
        string? ToolName,
        string? ToolCallId,
        int Ordinal);

    private readonly record struct ChildAggregatePartFact(
        string MessageIdentityHash,
        string Type,
        string? ToolName,
        string? ToolCallId);

    private readonly record struct ChildAggregateToolCallFact(
        string PartIdentityHash,
        string MessageIdentityHash,
        string? ToolName);

    private sealed record ChildTaskAggregate(
        int ToolCallCount,
        TimeSpan? Duration,
        RuntimeEventConnectionOwnership ConnectionOwnership);

    private sealed class ChildTaskPageResult(JsonDocument document, long bytesRead, string? nextCursor) : IDisposable
    {
        public JsonDocument Document { get; } = document;
        public long BytesRead { get; } = bytesRead;
        public string? NextCursor { get; } = nextCursor;
        public void Dispose() => Document.Dispose();
    }

    private sealed class ChildTaskAcquisitionException(string code, int? statusCode = null) : Exception
    {
        public string Code { get; } = code;
        public int? StatusCode { get; } = statusCode;
    }

    private sealed class CountingLimitStream(Stream inner, long limit) : Stream
    {
        public long BytesRead { get; private set; }
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => BytesRead; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = inner.Read(buffer, offset, LimitCount(count));
            Record(read);
            return read;
        }
        public override int Read(Span<byte> buffer)
        {
            var read = inner.Read(buffer[..LimitCount(buffer.Length)]);
            Record(read);
            return read;
        }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var read = await inner.ReadAsync(buffer[..LimitCount(buffer.Length)], cancellationToken).ConfigureAwait(false);
            Record(read);
            return read;
        }
        private int LimitCount(int requested)
        {
            if (requested == 0)
            {
                return 0;
            }

            if (BytesRead >= limit)
            {
                return 1;
            }

            return (int)Math.Min(requested, limit - BytesRead);
        }
        private void Record(int read)
        {
            BytesRead += read;
            if (BytesRead > limit)
            {
                throw new InvalidDataException("response byte limit exceeded");
            }
        }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing) { }
        public override ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
