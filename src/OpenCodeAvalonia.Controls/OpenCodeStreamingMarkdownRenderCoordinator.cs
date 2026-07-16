namespace OpenCodeAvalonia.Controls;

internal sealed class OpenCodeStreamingMarkdownRenderCoordinator
{
    private const int MaxSlots = 64;
    private const int MaxMarkdownCodeUnitsPerSlot = 1_000_000;
    private const long MaxEstimatedSlotBytes = 32L * 1024 * 1024;
    private readonly object _gate = new();
    private readonly Dictionary<OpenCodeStreamingMarkdownRenderKey, RenderSlot> _slots = new();
    private readonly Action<string, Action> _renderAvailable;
    private readonly Func<string, OpenCodeMarkdownParseResult> _renderer;
    private long _accessCounter;
    private long _epoch;

    public OpenCodeStreamingMarkdownRenderCoordinator(
        Action<string, Action> renderAvailable,
        Func<string, OpenCodeMarkdownParseResult>? renderer = null)
    {
        _renderAvailable = renderAvailable;
        _renderer = renderer ?? OpenCodeMarkdownRenderer.Render;
    }

    public OpenCodeMarkdownParseResult GetOrSchedule(string messageId, int blockOrdinal, string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return OpenCodeMarkdownRenderer.CreatePlainStreamingFallback(markdown);
        }

        if (markdown.Length > MaxMarkdownCodeUnitsPerSlot)
        {
            return OpenCodeMarkdownRenderer.CreatePlainStreamingFallback(markdown[..MaxMarkdownCodeUnitsPerSlot]);
        }

        StartRequest? startRequest = null;
        OpenCodeMarkdownParseResult? completed;
        lock (_gate)
        {
            var key = new OpenCodeStreamingMarkdownRenderKey(messageId, blockOrdinal);
            if (!_slots.TryGetValue(key, out var slot))
            {
                slot = new RenderSlot(_epoch);
                _slots[key] = slot;
            }

            slot.LastAccess = ++_accessCounter;

            if (!string.Equals(slot.LatestText, markdown, StringComparison.Ordinal))
            {
                slot.LatestText = markdown;
                slot.LatestGeneration++;
            }

            if (!slot.IsInFlight && !string.Equals(slot.CompletedText, slot.LatestText, StringComparison.Ordinal))
            {
                startRequest = CreateStartRequest(key, slot);
            }

            completed = slot.CompletedResult;
            if (completed is not null && slot.CompletedGeneration > slot.DisplayedGeneration)
            {
                slot.DisplayedGeneration = slot.CompletedGeneration;
            }

            TrimSlotsLocked();
        }

        StartRenderIfNeeded(startRequest);
        return completed ?? OpenCodeMarkdownRenderer.CreatePlainStreamingFallback(markdown);
    }

    public Task ClearAsync()
    {
        Task[] operations;
        lock (_gate)
        {
            _epoch++;
            operations = _slots.Values
                .Select(static slot => slot.Operation)
                .Where(static operation => operation is not null)
                .Cast<Task>()
                .ToArray();
            _slots.Clear();
        }

        return operations.Length == 0 ? Task.CompletedTask : Task.WhenAll(operations);
    }

    public Task RemoveAsync(string messageId)
    {
        Task[] operations;
        lock (_gate)
        {
            var keys = _slots.Keys.Where(key => string.Equals(key.MessageId, messageId, StringComparison.Ordinal)).ToArray();
            operations = keys
                .Select(key => _slots[key].Operation)
                .Where(static operation => operation is not null)
                .Cast<Task>()
                .ToArray();
            foreach (var key in keys)
            {
                _slots.Remove(key);
            }
        }

        return operations.Length == 0 ? Task.CompletedTask : Task.WhenAll(operations);
    }

    private StartRequest CreateStartRequest(OpenCodeStreamingMarkdownRenderKey key, RenderSlot slot)
    {
        slot.IsInFlight = true;
        slot.InFlightGeneration = slot.LatestGeneration;
        slot.InFlightText = slot.LatestText ?? string.Empty;
        return new StartRequest(key, slot.InFlightText, slot.InFlightGeneration, slot.Epoch);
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
                && slot.IsInFlight
                && slot.InFlightGeneration == request.Value.Generation
                && slot.Epoch == request.Value.Epoch)
            {
                slot.Operation = Task.Run(() => RenderInBackground(request.Value));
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
                || slot.Epoch != request.Epoch
                || !slot.IsInFlight
                || slot.InFlightGeneration != request.Generation
                || !string.Equals(slot.InFlightText, request.Markdown, StringComparison.Ordinal))
            {
                return;
            }

            slot.IsInFlight = false;
            slot.Operation = null;
            slot.InFlightText = null;
            slot.InFlightGeneration = 0;

            if (request.Generation > slot.CompletedGeneration)
            {
                slot.CompletedGeneration = request.Generation;
                slot.CompletedText = request.Markdown;
                slot.CompletedResult = result;
                notify = request.Generation > slot.DisplayedGeneration;
            }
        }

        if (notify)
        {
            _renderAvailable(request.Key.MessageId, () => StartNextRenderIfNeeded(request.Key));
            return;
        }

        StartNextRenderIfNeeded(request.Key);
    }

    private void StartNextRenderIfNeeded(OpenCodeStreamingMarkdownRenderKey key)
    {
        StartRequest? nextRequest = null;
        lock (_gate)
        {
            if (_slots.TryGetValue(key, out var slot)
                && !slot.IsInFlight
                && !string.Equals(slot.CompletedText, slot.LatestText, StringComparison.Ordinal))
            {
                slot.LastAccess = ++_accessCounter;
                nextRequest = CreateStartRequest(key, slot);
            }

            TrimSlotsLocked();
        }

        StartRenderIfNeeded(nextRequest);
    }

    private void TrimSlotsLocked()
    {
        if (_slots.Count <= MaxSlots && EstimateSlotBytesLocked() <= MaxEstimatedSlotBytes)
        {
            return;
        }

        foreach (var key in _slots
                     .Where(static pair => !pair.Value.IsInFlight)
                     .OrderBy(static pair => pair.Value.LastAccess)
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
            ((slot.LatestText?.Length ?? 0L) + (slot.InFlightText?.Length ?? 0L) + (slot.CompletedText?.Length ?? 0L)) * 2L
            + 1_024L);
    }

    private readonly record struct OpenCodeStreamingMarkdownRenderKey(string MessageId, int BlockOrdinal);

    private readonly record struct StartRequest(OpenCodeStreamingMarkdownRenderKey Key, string Markdown, long Generation, long Epoch);

    private sealed class RenderSlot
    {
        public RenderSlot(long epoch)
        {
            Epoch = epoch;
        }

        public string? LatestText { get; set; }

        public long LatestGeneration { get; set; }

        public bool IsInFlight { get; set; }

        public string? InFlightText { get; set; }

        public long InFlightGeneration { get; set; }

        public string? CompletedText { get; set; }

        public long CompletedGeneration { get; set; }

        public long DisplayedGeneration { get; set; }

        public long Epoch { get; }

        public long LastAccess { get; set; }

        public OpenCodeMarkdownParseResult? CompletedResult { get; set; }

        public Task? Operation { get; set; }
    }
}
