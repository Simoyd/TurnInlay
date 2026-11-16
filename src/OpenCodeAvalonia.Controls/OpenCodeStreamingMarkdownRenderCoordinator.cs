namespace OpenCodeAvalonia.Controls;

internal sealed class OpenCodeStreamingMarkdownRenderCoordinator
{
    private const int MaxSlots = 64;
    private const int MaxMarkdownCodeUnitsPerSlot = 1_000_000;
    private const long MaxEstimatedSlotBytes = 32L * 1024 * 1024;
    private readonly object _gate = new();
    private readonly Dictionary<OpenCodeStreamingMarkdownRenderKey, RenderSlot> _slots = new();
    // Removing a publication slot cannot cancel synchronous parsing. Own unfinished
    // workers independently until settlement, including workers from earlier clears.
    private readonly Dictionary<Task, string> _operations = new();
    private readonly Action<OpenCodeStreamingMarkdownRenderCompletion> _renderAvailable;
    private readonly Func<string, OpenCodeMarkdownParseResult> _renderer;
    private long _accessCounter;
    private long _epoch;

    public OpenCodeStreamingMarkdownRenderCoordinator(
        Action<OpenCodeStreamingMarkdownRenderCompletion> renderAvailable,
        Func<string, OpenCodeMarkdownParseResult>? renderer = null)
    {
        _renderAvailable = renderAvailable;
        _renderer = renderer ?? OpenCodeMarkdownRenderer.Render;
    }

    public OpenCodeMarkdownParseResult GetOrSchedule(
        string messageId,
        int blockOrdinal,
        string markdown,
        OpenCodeControlPresentationLifetime lifetime,
        bool limitStreamingContent = true)
        => GetOrSchedule(messageId, blockOrdinal, markdown, lifetime, limitStreamingContent, null);

    internal Task<OpenCodeMarkdownParseResult> PrepareAsync(OpenCodeMarkdownRenderRequest request,
        OpenCodeControlPresentationLifetime lifetime, CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource<OpenCodeMarkdownParseResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        GetOrSchedule(request.MessageId, request.BlockOrdinal, request.Markdown, lifetime, false, completion);
        return completion.Task.WaitAsync(cancellationToken);
    }

    private OpenCodeMarkdownParseResult GetOrSchedule(string messageId, int blockOrdinal, string markdown,
        OpenCodeControlPresentationLifetime lifetime, bool limitStreamingContent,
        TaskCompletionSource<OpenCodeMarkdownParseResult>? preparation)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            preparation?.TrySetResult(OpenCodeMarkdownRenderer.EmptyResult);
            return OpenCodeMarkdownRenderer.EmptyResult;
        }

        var isOverBudget = limitStreamingContent && markdown.Length > MaxMarkdownCodeUnitsPerSlot;
        StartRequest? startRequest = null;
        OpenCodeMarkdownParseResult? accepted;
        lock (_gate)
        {
            var key = new OpenCodeStreamingMarkdownRenderKey(messageId, blockOrdinal);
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
            return OpenCodeMarkdownRenderer.CreatePlainStreamingFallback(markdown[..MaxMarkdownCodeUnitsPerSlot]);
        }

        return accepted ?? OpenCodeMarkdownRenderer.EmptyResult;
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

    private StartRequest? CreateStartRequest(OpenCodeStreamingMarkdownRenderKey key, RenderSlot slot)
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
        OpenCodeMarkdownParseResult result;
        try
        {
            result = _renderer(request.Markdown);
        }
        catch (Exception)
        {
            result = OpenCodeMarkdownRenderer.CreatePlainStreamingFallback(request.Markdown);
        }

        CompleteRender(request, result);
    }

    private void CompleteRender(StartRequest request, OpenCodeMarkdownParseResult result)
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
                _renderAvailable(new OpenCodeStreamingMarkdownRenderCompletion(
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
        OpenCodeStreamingMarkdownRenderKey? protectedKey = null;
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

    internal bool TryAcceptCompletion(OpenCodeStreamingMarkdownRenderCompletion completion)
    {
        lock (_gate)
        {
            var key = new OpenCodeStreamingMarkdownRenderKey(completion.MessageId, completion.BlockOrdinal);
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
        OpenCodeControlPresentationLifetime? lifetime) =>
        lifetime is not null
        && string.Equals(slot.CompletedText, markdown, StringComparison.Ordinal)
        && ReferenceEquals(slot.CompletedLifetime, lifetime)
        && slot.CompletedResult is not null;

    private static bool HasAcceptedPresentation(
        RenderSlot slot,
        OpenCodeControlPresentationLifetime lifetime) =>
        slot.AcceptedPresentation is { } accepted
        && ReferenceEquals(accepted.Lifetime, lifetime);

    private static bool HasExactAcceptedResult(
        RenderSlot slot,
        string markdown,
        OpenCodeControlPresentationLifetime? lifetime) =>
        lifetime is not null
        && slot.AcceptedPresentation is { } accepted
        && string.Equals(accepted.Markdown, markdown, StringComparison.Ordinal)
        && ReferenceEquals(accepted.Lifetime, lifetime);

    private void TrimSlotsLocked(OpenCodeStreamingMarkdownRenderKey? protectedKey = null)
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

    private readonly record struct OpenCodeStreamingMarkdownRenderKey(string MessageId, int BlockOrdinal);

    private readonly record struct StartRequest(
        OpenCodeStreamingMarkdownRenderKey Key,
        string Markdown,
        long Generation,
        long Epoch,
        OpenCodeControlPresentationLifetime Lifetime,
        RenderSlot Slot);

    private sealed record AcceptedPresentation(
        string Markdown,
        long Generation,
        OpenCodeControlPresentationLifetime Lifetime,
        OpenCodeMarkdownParseResult Result);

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

        public OpenCodeControlPresentationLifetime? LatestLifetime { get; set; }

        public long LatestGeneration { get; set; }

        public bool IsInFlight { get; set; }

        public string? InFlightText { get; set; }

        public long InFlightGeneration { get; set; }

        public string? CompletedText { get; set; }

        public OpenCodeControlPresentationLifetime? CompletedLifetime { get; set; }

        public long CompletedGeneration { get; set; }

        public long CompletedPublicationGeneration { get; set; }

        public long Epoch { get; }

        public long LastAccess { get; set; }
        public bool LimitStreamingContent { get; set; } = true;

        public OpenCodeMarkdownParseResult? CompletedResult { get; set; }

        public AcceptedPresentation? AcceptedPresentation { get; set; }

        public HashSet<int>? RenderAvailableCallbackThreadIds { get; set; }
        public TaskCompletionSource<OpenCodeMarkdownParseResult>? Preparation { get; set; }
    }
}

internal sealed record OpenCodeStreamingMarkdownRenderCompletion(
    string MessageId,
    int BlockOrdinal,
    string Markdown,
    long Generation,
    long Epoch,
    OpenCodeControlPresentationLifetime Lifetime,
    object SlotIdentity,
    OpenCodeMarkdownParseResult Result,
    Action<bool> Complete);
