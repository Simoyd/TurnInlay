namespace OpenCodeAvalonia.Controls;

internal sealed class OpenCodeStreamingMarkdownRenderCoordinator
{
    private readonly object _gate = new();
    private readonly Dictionary<OpenCodeStreamingMarkdownRenderKey, RenderSlot> _slots = new();
    private readonly Action<string, Action> _renderAvailable;
    private readonly Func<string, OpenCodeMarkdownParseResult> _renderer;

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

        StartRequest? startRequest = null;
        OpenCodeMarkdownParseResult? completed;
        lock (_gate)
        {
            var key = new OpenCodeStreamingMarkdownRenderKey(messageId, blockOrdinal);
            if (!_slots.TryGetValue(key, out var slot))
            {
                slot = new RenderSlot();
                _slots[key] = slot;
            }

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
        }

        StartRenderIfNeeded(startRequest);
        return completed ?? OpenCodeMarkdownRenderer.CreatePlainStreamingFallback(markdown);
    }

    public void Clear()
    {
        lock (_gate)
        {
            foreach (var slot in _slots.Values)
            {
                slot.Epoch++;
            }

            _slots.Clear();
        }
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

        _ = Task.Run(() => RenderInBackground(request.Value));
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
        StartRequest? nextRequest = null;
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
            slot.InFlightText = null;
            slot.InFlightGeneration = 0;

            if (request.Generation > slot.CompletedGeneration)
            {
                slot.CompletedGeneration = request.Generation;
                slot.CompletedText = request.Markdown;
                slot.CompletedResult = result;
                notify = request.Generation > slot.DisplayedGeneration;
            }

            if (!string.Equals(slot.CompletedText, slot.LatestText, StringComparison.Ordinal))
            {
                nextRequest = CreateStartRequest(request.Key, slot);
            }
        }

        if (notify)
        {
            _renderAvailable(request.Key.MessageId, () => StartRenderIfNeeded(nextRequest));
            return;
        }

        StartRenderIfNeeded(nextRequest);
    }

    private readonly record struct OpenCodeStreamingMarkdownRenderKey(string MessageId, int BlockOrdinal);

    private readonly record struct StartRequest(OpenCodeStreamingMarkdownRenderKey Key, string Markdown, long Generation, int Epoch);

    private sealed class RenderSlot
    {
        public string? LatestText { get; set; }

        public long LatestGeneration { get; set; }

        public bool IsInFlight { get; set; }

        public string? InFlightText { get; set; }

        public long InFlightGeneration { get; set; }

        public string? CompletedText { get; set; }

        public long CompletedGeneration { get; set; }

        public long DisplayedGeneration { get; set; }

        public int Epoch { get; set; }

        public OpenCodeMarkdownParseResult? CompletedResult { get; set; }
    }
}
