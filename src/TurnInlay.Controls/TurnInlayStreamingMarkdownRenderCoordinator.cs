namespace TurnInlay.Controls;

internal sealed class TurnInlayStreamingMarkdownRenderCoordinator
{
    private const int MaxSlots = 64;
    private const int MaxMarkdownCodeUnitsPerSlot = 1_000_000;
    private const long MaxEstimatedSlotBytes = 32L * 1024 * 1024;
    private readonly object _gate = new();
    private readonly Dictionary<TurnInlayStreamingMarkdownRenderKey, RenderSlot> _slots = new();
    // Removing a publication slot cannot cancel synchronous parsing. Own unfinished
    // workers independently until settlement, including workers from earlier clears.
    private readonly Dictionary<Task, string> _operations = new();
    private readonly Action<TurnInlayStreamingMarkdownRenderCompletion> _renderAvailable;
    private readonly Func<string, TurnInlayMarkdownParseResult> _renderer;
    private long _accessCounter;
    private long _epoch;

    public TurnInlayStreamingMarkdownRenderCoordinator(
        Action<TurnInlayStreamingMarkdownRenderCompletion> renderAvailable,
        Func<string, TurnInlayMarkdownParseResult>? renderer = null)
    {
        _renderAvailable = renderAvailable;
        _renderer = renderer ?? TurnInlayMarkdownRenderer.Render;
    }

    public TurnInlayMarkdownParseResult GetOrSchedule(
        string messageId,
        int blockOrdinal,
        string markdown,
        AgentSessionViewPresentationLifetime lifetime,
        bool limitStreamingContent = true)
        => GetOrSchedule(messageId, blockOrdinal, markdown, lifetime, limitStreamingContent, null);

    internal Task<TurnInlayMarkdownParseResult> PrepareAsync(TurnInlayMarkdownRenderRequest request,
        AgentSessionViewPresentationLifetime lifetime, CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource<TurnInlayMarkdownParseResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        GetOrSchedule(request.MessageId, request.BlockOrdinal, request.Markdown, lifetime, false, completion);
        return completion.Task.WaitAsync(cancellationToken);
    }

    private TurnInlayMarkdownParseResult GetOrSchedule(string messageId, int blockOrdinal, string markdown,
        AgentSessionViewPresentationLifetime lifetime, bool limitStreamingContent,
        TaskCompletionSource<TurnInlayMarkdownParseResult>? preparation)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            preparation?.TrySetResult(TurnInlayMarkdownRenderer.EmptyResult);
            return TurnInlayMarkdownRenderer.EmptyResult;
        }

        var isOverBudget = limitStreamingContent && markdown.Length > MaxMarkdownCodeUnitsPerSlot;
        StartRequest? startRequest = null;
        TurnInlayMarkdownParseResult? accepted;
        lock (_gate)
        {
            var key = new TurnInlayStreamingMarkdownRenderKey(messageId, blockOrdinal);
            if (!_slots.TryGetValue(key, out var slot))
            {
                slot = new RenderSlot(_epoch);
                _slots[key] = slot;
            }

            slot.LastAccess = ++_accessCounter;
            slot.LimitStreamingContent = limitStreamingContent;

            if (!string.Equals(slot.LatestText, markdown, StringComparison.Ordinal)
                || !ReferenceEquals(slot.LatestLifetime, lifetime))
            {
                if (slot.LatestLifetime is not null && !ReferenceEquals(slot.LatestLifetime, lifetime))
                {
                    slot.AcceptedPresentation = null;
                }

                slot.LatestText = markdown;
                slot.LatestLifetime = lifetime;
                slot.LatestGeneration++;
                slot.Preparation?.TrySetCanceled();
                slot.Preparation = null;
            }

            if (preparation is not null)
            {
                if (HasExactAcceptedResult(slot, markdown, lifetime)) preparation.TrySetResult(slot.AcceptedPresentation!.Result);
                else if (HasExactCompletedResult(slot, markdown, lifetime)) preparation.TrySetResult(slot.CompletedResult!);
                else slot.Preparation = preparation;
            }

            if (!isOverBudget
                && !slot.IsInFlight
                && HasUnrenderedLatest(slot)
                && CanStartBeforePublicationCompletes(slot))
            {
                startRequest = CreateStartRequest(key, slot);
            }

            accepted = HasAcceptedPresentation(slot, lifetime)
                ? slot.AcceptedPresentation!.Result
                : null;

            if (isOverBudget && !slot.IsInFlight && !HasPendingPublication(slot))
            {
                _slots.Remove(key);
            }
            else
            {
                TrimSlotsLocked(isOverBudget ? null : key);
            }
        }

        StartRenderIfNeeded(startRequest);
        if (isOverBudget)
        {
            return TurnInlayMarkdownRenderer.CreatePlainStreamingFallback(markdown[..MaxMarkdownCodeUnitsPerSlot]);
        }

        return accepted ?? TurnInlayMarkdownRenderer.EmptyResult;
    }

    public Task ClearAsync()
    {
        Task[] operations;
        lock (_gate)
        {
            _epoch++;
            operations = _operations.Keys.ToArray();
            foreach (var slot in _slots.Values) slot.Preparation?.TrySetCanceled();
            _slots.Clear();
        }

        return operations.Length == 0 ? Task.CompletedTask : Task.WhenAll(operations);
    }

    internal IReadOnlySet<string> PendingMessageIds()
    {
        lock (_gate)
            return _slots.Where(pair => pair.Value.IsInFlight || HasUnrenderedLatest(pair.Value) || HasPendingPublication(pair.Value))
                .Select(pair => pair.Key.MessageId).ToHashSet(StringComparer.Ordinal);
    }

    public Task RemoveAsync(string messageId)
    {
        Task[] operations;
        lock (_gate)
        {
            var keys = _slots.Keys.Where(key => string.Equals(key.MessageId, messageId, StringComparison.Ordinal)).ToArray();
            operations = _operations
                .Where(pair => string.Equals(pair.Value, messageId, StringComparison.Ordinal))
                .Select(static pair => pair.Key)
                .ToArray();
            foreach (var key in keys)
            {
                _slots[key].Preparation?.TrySetCanceled();
                _slots.Remove(key);
            }
        }

        return operations.Length == 0 ? Task.CompletedTask : Task.WhenAll(operations);
    }

    private StartRequest? CreateStartRequest(TurnInlayStreamingMarkdownRenderKey key, RenderSlot slot)
    {
        if (!_slots.TryGetValue(key, out var currentSlot) || !ReferenceEquals(currentSlot, slot))
        {
            return null;
        }

        slot.IsInFlight = true;
        slot.InFlightGeneration = slot.LatestGeneration;
        slot.InFlightText = slot.LatestText ?? string.Empty;
        return new StartRequest(
            key,
            slot.InFlightText,
            slot.InFlightGeneration,
            slot.Epoch,
            slot.LatestLifetime!,
            slot);
    }

    internal Task DrainAsync()
    {
        lock (_gate)
        {
            return Task.WhenAll(_operations.Keys);
        }
    }

    private void StartRenderIfNeeded(StartRequest? request)
    {
        if (request is null)
        {
            return;
        }

        lock (_gate)
        {
            if (_slots.TryGetValue(request.Value.Key, out var slot)
                && ReferenceEquals(slot, request.Value.Slot)
                && slot.IsInFlight
                && slot.InFlightGeneration == request.Value.Generation
                && slot.Epoch == request.Value.Epoch)
            {
                var operation = Task.Run(() => RenderInBackground(request.Value));
                _operations.Add(operation, request.Value.Key.MessageId);
                _ = operation.ContinueWith(completed =>
                {
                    lock (_gate)
                    {
                        _operations.Remove(completed);
                    }
                }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            }
        }
    }

    private void RenderInBackground(StartRequest request)
    {
        // Background thread: only pure Markdown parsing/projection into immutable specs happens here.
        // Avalonia-bound view items, collections, and property notifications are created/applied by the UI sync path.
        TurnInlayMarkdownParseResult result;
        try
        {
            result = _renderer(request.Markdown);
        }
        catch (Exception)
        {
            result = TurnInlayMarkdownRenderer.CreatePlainStreamingFallback(request.Markdown);
        }

        CompleteRender(request, result);
    }

    private void CompleteRender(StartRequest request, TurnInlayMarkdownParseResult result)
    {
        var notify = false;
        lock (_gate)
        {
            if (!_slots.TryGetValue(request.Key, out var slot)
                || !ReferenceEquals(slot, request.Slot)
                || slot.Epoch != request.Epoch
                || !slot.IsInFlight
                || slot.InFlightGeneration != request.Generation
                || !string.Equals(slot.InFlightText, request.Markdown, StringComparison.Ordinal))
            {
                return;
            }

            slot.IsInFlight = false;
            slot.InFlightText = null;
            slot.InFlightGeneration = 0;

            if (slot.LatestGeneration == request.Generation
                && string.Equals(slot.LatestText, request.Markdown, StringComparison.Ordinal)
                && ReferenceEquals(slot.LatestLifetime, request.Lifetime))
            {
                slot.CompletedGeneration = request.Generation;
                slot.CompletedText = request.Markdown;
                slot.CompletedLifetime = request.Lifetime;
                slot.CompletedResult = result;
                slot.CompletedPublicationGeneration = 0;
                if (slot.Preparation is { } preparation)
                {
                    // Settled preparation owns this result before any row exists.
                    slot.AcceptedPresentation = new(request.Markdown, request.Generation, request.Lifetime, result);
                    slot.Preparation = null;
                    ClearCompletedPublication(slot);
                    preparation.TrySetResult(result);
                }
                else notify = true;
            }
        }

        if (notify)
        {
            var callbackThreadId = Environment.CurrentManagedThreadId;
            lock (_gate)
            {
                var callbackThreads = request.Slot.RenderAvailableCallbackThreadIds ??= [];
                callbackThreads.Add(callbackThreadId);
            }

            try
            {
                _renderAvailable(new TurnInlayStreamingMarkdownRenderCompletion(
                    request.Key.MessageId,
                    request.Key.BlockOrdinal,
                    request.Markdown,
                    request.Generation,
                    request.Epoch,
                    request.Lifetime,
                    request.Slot,
                    result,
                    continueRendering => CompletePublication(request, continueRendering)));
            }
            finally
            {
                lock (_gate)
                {
                    var callbackThreads = request.Slot.RenderAvailableCallbackThreadIds;
                    if (callbackThreads is not null)
                    {
                        callbackThreads.Remove(callbackThreadId);
                        if (callbackThreads.Count == 0)
                        {
                            request.Slot.RenderAvailableCallbackThreadIds = null;
                        }
                    }
                }
            }

            return;
        }

        StartNextRenderIfNeeded(request);
    }

    private void StartNextRenderIfNeeded(StartRequest request)
    {
        StartRequest? nextRequest = null;
        TurnInlayStreamingMarkdownRenderKey? protectedKey = null;
        lock (_gate)
        {
            if (_slots.TryGetValue(request.Key, out var slot)
                && ReferenceEquals(slot, request.Slot))
            {
                if (!slot.IsInFlight && IsLatestOverBudget(slot) && !HasPendingPublication(slot))
                {
                    _slots.Remove(request.Key);
                }
                else if (!slot.IsInFlight
                         && HasUnrenderedLatest(slot)
                         && CanStartBeforePublicationCompletes(slot))
                {
                    slot.LastAccess = ++_accessCounter;
                    nextRequest = CreateStartRequest(request.Key, slot);
                }
                else if (slot.LatestLifetime is { } lifetime && HasAcceptedPresentation(slot, lifetime))
                {
                    protectedKey = request.Key;
                }
            }

            TrimSlotsLocked(protectedKey);
        }

        StartRenderIfNeeded(nextRequest);
    }

    private void CompletePublication(StartRequest request, bool continueRendering)
    {
        lock (_gate)
        {
            if (!_slots.TryGetValue(request.Key, out var slot)
                || !ReferenceEquals(slot, request.Slot)
                || slot.Epoch != request.Epoch)
            {
                return;
            }

            if (continueRendering
                && slot.CompletedGeneration == request.Generation
                && string.Equals(slot.CompletedText, request.Markdown, StringComparison.Ordinal)
                && ReferenceEquals(slot.CompletedLifetime, request.Lifetime))
            {
                slot.CompletedPublicationGeneration = request.Generation;
                if (slot.AcceptedPresentation is { } acceptedPublication
                    && acceptedPublication.Generation == request.Generation
                    && string.Equals(acceptedPublication.Markdown, request.Markdown, StringComparison.Ordinal)
                    && ReferenceEquals(acceptedPublication.Lifetime, request.Lifetime))
                {
                    ClearCompletedPublication(slot);
                }
            }

            if (!continueRendering
                && slot.CompletedGeneration == request.Generation
                && string.Equals(slot.CompletedText, request.Markdown, StringComparison.Ordinal)
                && ReferenceEquals(slot.CompletedLifetime, request.Lifetime))
            {
                ClearCompletedPublication(slot);
            }

            if (!continueRendering
                && slot.AcceptedPresentation is { } accepted
                && accepted.Generation == request.Generation
                && string.Equals(accepted.Markdown, request.Markdown, StringComparison.Ordinal)
                && ReferenceEquals(accepted.Lifetime, request.Lifetime))
            {
                slot.AcceptedPresentation = null;
            }

            if (!continueRendering
                && !slot.IsInFlight
                && slot.LatestGeneration == request.Generation
                && string.Equals(slot.LatestText, request.Markdown, StringComparison.Ordinal)
                && ReferenceEquals(slot.LatestLifetime, request.Lifetime))
            {
                _slots.Remove(request.Key);
            }
        }

        StartNextRenderIfNeeded(request);
    }

    internal bool TryAcceptCompletion(TurnInlayStreamingMarkdownRenderCompletion completion)
    {
        lock (_gate)
        {
            var key = new TurnInlayStreamingMarkdownRenderKey(completion.MessageId, completion.BlockOrdinal);
            if (!_slots.TryGetValue(key, out var slot)
                || !ReferenceEquals(slot, completion.SlotIdentity)
                || slot.Epoch != completion.Epoch
                || slot.LatestGeneration != completion.Generation
                || slot.CompletedGeneration != completion.Generation
                || !string.Equals(slot.LatestText, completion.Markdown, StringComparison.Ordinal)
                || !string.Equals(slot.CompletedText, completion.Markdown, StringComparison.Ordinal)
                || !ReferenceEquals(slot.LatestLifetime, completion.Lifetime)
                || !ReferenceEquals(slot.CompletedLifetime, completion.Lifetime)
                || !ReferenceEquals(slot.CompletedResult, completion.Result))
            {
                return false;
            }

            slot.AcceptedPresentation = new AcceptedPresentation(
                completion.Markdown,
                completion.Generation,
                completion.Lifetime,
                completion.Result);
            if (slot.CompletedPublicationGeneration == completion.Generation)
            {
                ClearCompletedPublication(slot);
            }

            return true;
        }
    }

    private static void ClearCompletedPublication(RenderSlot slot)
    {
        slot.CompletedGeneration = 0;
        slot.CompletedText = null;
        slot.CompletedLifetime = null;
        slot.CompletedResult = null;
        slot.CompletedPublicationGeneration = 0;
    }

    private static bool HasUnrenderedLatest(RenderSlot slot)
    {
        var latest = slot.LatestText ?? string.Empty;
        return !IsLatestOverBudget(slot)
            && !HasExactCompletedResult(slot, latest, slot.LatestLifetime)
            && !HasExactAcceptedResult(slot, latest, slot.LatestLifetime);
    }

    private static bool CanStartBeforePublicationCompletes(RenderSlot slot) =>
        !HasPendingPublication(slot)
        || slot.CompletedPublicationGeneration == slot.CompletedGeneration
        || slot.RenderAvailableCallbackThreadIds?.Contains(Environment.CurrentManagedThreadId) == true;

    private static bool IsLatestOverBudget(RenderSlot slot) =>
        slot.LimitStreamingContent && (slot.LatestText?.Length ?? 0) > MaxMarkdownCodeUnitsPerSlot;

    private static bool HasExactCompletedResult(
        RenderSlot slot,
        string markdown,
        AgentSessionViewPresentationLifetime? lifetime) =>
        lifetime is not null
        && string.Equals(slot.CompletedText, markdown, StringComparison.Ordinal)
        && ReferenceEquals(slot.CompletedLifetime, lifetime)
        && slot.CompletedResult is not null;

    private static bool HasAcceptedPresentation(
        RenderSlot slot,
        AgentSessionViewPresentationLifetime lifetime) =>
        slot.AcceptedPresentation is { } accepted
        && ReferenceEquals(accepted.Lifetime, lifetime);

    private static bool HasExactAcceptedResult(
        RenderSlot slot,
        string markdown,
        AgentSessionViewPresentationLifetime? lifetime) =>
        lifetime is not null
        && slot.AcceptedPresentation is { } accepted
        && string.Equals(accepted.Markdown, markdown, StringComparison.Ordinal)
        && ReferenceEquals(accepted.Lifetime, lifetime);

    private void TrimSlotsLocked(TurnInlayStreamingMarkdownRenderKey? protectedKey = null)
    {
        if (_slots.Count <= MaxSlots && EstimateSlotBytesLocked() <= MaxEstimatedSlotBytes)
        {
            return;
        }

        foreach (var key in _slots
                     .Where(pair => (!protectedKey.HasValue || pair.Key != protectedKey.Value)
                                    && !pair.Value.IsInFlight
                                    && !HasPendingPublication(pair.Value))
                     .OrderBy(static pair => pair.Value.AcceptedPresentation is null ? 0 : 1)
                     .ThenBy(static pair => pair.Value.LastAccess)
                     .Select(static pair => pair.Key)
                     .ToArray())
        {
            if (_slots.Count <= MaxSlots && EstimateSlotBytesLocked() <= MaxEstimatedSlotBytes)
            {
                break;
            }

            _slots.Remove(key);
        }
    }

    private long EstimateSlotBytesLocked()
    {
        return _slots.Values.Sum(static slot =>
            ((slot.LatestText?.Length ?? 0L)
             + (slot.InFlightText?.Length ?? 0L)
             + (slot.CompletedText?.Length ?? 0L)
             + (slot.AcceptedPresentation?.Markdown.Length ?? 0L)) * 2L
            + 1_024L);
    }

    private readonly record struct TurnInlayStreamingMarkdownRenderKey(string MessageId, int BlockOrdinal);

    private readonly record struct StartRequest(
        TurnInlayStreamingMarkdownRenderKey Key,
        string Markdown,
        long Generation,
        long Epoch,
        AgentSessionViewPresentationLifetime Lifetime,
        RenderSlot Slot);

    private sealed record AcceptedPresentation(
        string Markdown,
        long Generation,
        AgentSessionViewPresentationLifetime Lifetime,
        TurnInlayMarkdownParseResult Result);

    private static bool HasPendingPublication(RenderSlot slot) =>
        HasExactCompletedResult(
            slot,
            slot.CompletedText ?? string.Empty,
            slot.CompletedLifetime);

    private sealed class RenderSlot
    {
        public RenderSlot(long epoch)
        {
            Epoch = epoch;
        }

        public string? LatestText { get; set; }

        public AgentSessionViewPresentationLifetime? LatestLifetime { get; set; }

        public long LatestGeneration { get; set; }

        public bool IsInFlight { get; set; }

        public string? InFlightText { get; set; }

        public long InFlightGeneration { get; set; }

        public string? CompletedText { get; set; }

        public AgentSessionViewPresentationLifetime? CompletedLifetime { get; set; }

        public long CompletedGeneration { get; set; }

        public long CompletedPublicationGeneration { get; set; }

        public long Epoch { get; }

        public long LastAccess { get; set; }
        public bool LimitStreamingContent { get; set; } = true;

        public TurnInlayMarkdownParseResult? CompletedResult { get; set; }

        public AcceptedPresentation? AcceptedPresentation { get; set; }

        public HashSet<int>? RenderAvailableCallbackThreadIds { get; set; }
        public TaskCompletionSource<TurnInlayMarkdownParseResult>? Preparation { get; set; }
    }
}

internal sealed record TurnInlayStreamingMarkdownRenderCompletion(
    string MessageId,
    int BlockOrdinal,
    string Markdown,
    long Generation,
    long Epoch,
    AgentSessionViewPresentationLifetime Lifetime,
    object SlotIdentity,
    TurnInlayMarkdownParseResult Result,
    Action<bool> Complete);
