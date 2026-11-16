using Avalonia.Threading;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal sealed partial class OpenCodeControlViewModel
{
    private const int MaxMessageRenderCacheEntries = 256;
    private const int MaxMarkdownRenderCacheEntries = 128;
    private const long MaxMessageRenderCacheEstimatedBytes = 32L * 1024 * 1024;
    private const long MaxMarkdownRenderCacheEstimatedBytes = 16L * 1024 * 1024;
    private readonly object _renderDataGate = new();
    private readonly Dictionary<string, OpenCodeMessageRenderCacheEntry> _messageRenderCache = new(StringComparer.Ordinal);
    private readonly Dictionary<string, LinkedListNode<string>> _messageRenderCacheNodes = new(StringComparer.Ordinal);
    private readonly LinkedList<string> _messageRenderCacheLru = new();
    private readonly Dictionary<string, OpenCodeMarkdownRenderCacheEntry> _markdownRenderCache = new(StringComparer.Ordinal);
    private readonly Dictionary<string, LinkedListNode<string>> _markdownRenderCacheNodes = new(StringComparer.Ordinal);
    private readonly LinkedList<string> _markdownRenderCacheLru = new();
    private readonly OpenCodeStreamingMarkdownRenderCoordinator _streamingMarkdownRenderCoordinator;
    private OpenCodeControlPresentationLifetime? _streamingMarkdownPresentationLifetime;
    private long _messageRenderCacheEstimatedBytes;
    private long _markdownRenderCacheEstimatedBytes;
    private long _renderDataEpoch;

    public event EventHandler<OpenCodeStreamingMarkdownRenderAvailableEventArgs>? StreamingMarkdownRenderAvailable;

    public OpenCodeControlViewModel(Func<string, OpenCodeMarkdownParseResult>? markdownRenderer = null)
    {
        _streamingMarkdownRenderCoordinator = new(OnStreamingMarkdownRenderAvailable, markdownRenderer ?? OpenCodeMarkdownRenderer.Render);
    }

    private OpenCodePreparedMessageDescription DescribeMessage(OpenCodeMessage message, OpenCodeMessageRenderOptions options, bool suppressEmpty, bool streaming, long expectedEpoch)
    {
        long epoch;
        var dependencies = OpenCodeMessageRenderState.ComputeDependencies(message, options, suppressEmpty, streaming);
        lock (_renderDataGate)
        {
            epoch = _renderDataEpoch;
            if (_messageRenderCache.TryGetValue(message.Id, out var cached)
                && ReferenceEquals(cached.Source, message) && cached.Dependencies == dependencies)
            {
                if (epoch == expectedEpoch) Touch(_messageRenderCacheLru, _messageRenderCacheNodes, message.Id);
                return cached.Description;
            }
        }
        var description = OpenCodeMessageRenderState.Describe(message, options, suppressEmpty, streaming);
        lock (_renderDataGate)
        {
            if (epoch != _renderDataEpoch || epoch != expectedEpoch) return description;
            RemoveMessageRenderCacheEntry(message.Id);
            var bytes = EstimateMessageRenderBytes(message);
            _messageRenderCache[message.Id] = new(description.Fingerprint, streaming, description, bytes)
            { Source = message, Dependencies = dependencies };
            _messageRenderCacheEstimatedBytes += bytes;
            Touch(_messageRenderCacheLru, _messageRenderCacheNodes, message.Id);
            while ((_messageRenderCache.Count > MaxMessageRenderCacheEntries || _messageRenderCacheEstimatedBytes > MaxMessageRenderCacheEstimatedBytes)
                && _messageRenderCacheLru.First is { } oldest) RemoveMessageRenderCacheEntry(oldest.Value);
        }
        return description;
    }

    private bool TryGetMarkdown(OpenCodeMarkdownRenderRequest request, long expectedEpoch, out OpenCodeMarkdownParseResult result)
    {
        lock (_renderDataGate)
        {
            if (_markdownRenderCache.TryGetValue(request.Markdown, out var cached))
            {
                // Pure data may still serve a retiring batch, but that batch must
                // not reacquire cache ownership after a newer capture retired it.
                if (expectedEpoch == _renderDataEpoch)
                {
                    cached.Owners.Add(request.MessageId);
                    Touch(_markdownRenderCacheLru, _markdownRenderCacheNodes, request.Markdown);
                }
                result = cached.Result;
                return true;
            }
        }
        result = null!;
        return false;
    }

    private void CacheMarkdownParseResult(string messageId, string markdown, OpenCodeMarkdownParseResult result, long? expectedEpoch = null)
    {
        lock (_renderDataGate)
        {
            if (expectedEpoch is { } expected && expected != _renderDataEpoch) return;
            if (_markdownRenderCache.TryGetValue(markdown, out var existing))
            {
                existing.Owners.Add(messageId);
                Touch(_markdownRenderCacheLru, _markdownRenderCacheNodes, markdown);
                return;
            }
        }
        var bytes = EstimateMarkdownRenderBytes(markdown, result);
        lock (_renderDataGate)
        {
            if (expectedEpoch is { } expected && expected != _renderDataEpoch) return;
            if (_markdownRenderCache.TryGetValue(markdown, out var existing))
            {
                existing.Owners.Add(messageId);
                Touch(_markdownRenderCacheLru, _markdownRenderCacheNodes, markdown);
                return;
            }
            var entry = new OpenCodeMarkdownRenderCacheEntry(result, bytes);
            entry.Owners.Add(messageId);
            _markdownRenderCache.Add(markdown, entry);
            _markdownRenderCacheEstimatedBytes += bytes;
            Touch(_markdownRenderCacheLru, _markdownRenderCacheNodes, markdown);
            while ((_markdownRenderCache.Count > MaxMarkdownRenderCacheEntries || _markdownRenderCacheEstimatedBytes > MaxMarkdownRenderCacheEstimatedBytes)
                && _markdownRenderCacheLru.First is { } oldest) RemoveMarkdown(oldest.Value);
        }
    }

    private void RestoreToolExpansionOverride(OpenCodeToolDetailViewItem detail)
    {
        if (_detailExpansionOverrides.TryGetValue(detail.ExpansionKey, out var state)) detail.RestoreExpansionState(state.IsExpanded, true);
    }

    private void RestoreTranscriptDetailExpansionOverride(IOpenCodeExpandableTranscriptDetail detail)
    {
        if (detail.PersistsExpansionState && _detailExpansionOverrides.TryGetValue(detail.ExpansionKey, out var state))
            detail.RestoreExpansionState(state.IsExpanded, true);
    }

    private void OnStreamingMarkdownRenderAvailable(OpenCodeStreamingMarkdownRenderCompletion completion)
    {
        completion.Lifetime.Dispatcher.Post(() =>
        {
            if (StreamingMarkdownRenderAvailable is { } handler) handler(this, new(completion));
            else completion.Complete(false);
        }, DispatcherPriority.Background);
    }

    internal bool ApplyStreamingMarkdownRenderAvailable(OpenCodeStreamingMarkdownRenderAvailableEventArgs args)
    {
        // Acceptance depends on canonical prepared source membership, never mounting.
        if (!ReferenceEquals(_streamingMarkdownPresentationLifetime, args.Lifetime)
            || !_acceptedMarkdownDemand.TryGetValue((args.MessageId, args.BlockOrdinal), out var text)
            || text != args.Markdown || !_streamingMarkdownRenderCoordinator.TryAcceptCompletion(args.Completion)) return false;
        CacheMarkdownParseResult(args.MessageId, args.Markdown, args.Result);
        var message = GetMessage(args.MessageId);
        if (message is not null && message.Blocks.Any(block => block.UsesMarkdown && block.TextForCopy == args.Markdown))
            message.ApplyMarkdown(args.BlockOrdinal, args.Result);
        var key = (args.MessageId, args.BlockOrdinal);
        _acceptedMarkdownDemand.Remove(key);
        if (_markdownDemandOwners.Remove(key, out var owner) && !_markdownDemandOwners.ContainsValue(owner))
            _acceptedMarkdownSources.Remove(owner);
        return true;
    }

    private static void Touch(LinkedList<string> lru, Dictionary<string, LinkedListNode<string>> nodes, string key)
    {
        if (nodes.TryGetValue(key, out var node)) lru.Remove(node);
        else nodes[key] = node = new(key);
        lru.AddLast(node);
    }

    private void RemoveMessageRenderCacheEntry(string id)
    {
        lock (_renderDataGate)
        {
            if (_messageRenderCacheNodes.Remove(id, out var node)) _messageRenderCacheLru.Remove(node);
            if (_messageRenderCache.Remove(id, out var entry)) _messageRenderCacheEstimatedBytes -= entry.EstimatedBytes;
        }
    }

    private void RemoveMarkdown(string markdown)
    {
        if (_markdownRenderCacheNodes.Remove(markdown, out var node)) _markdownRenderCacheLru.Remove(node);
        if (_markdownRenderCache.Remove(markdown, out var entry)) _markdownRenderCacheEstimatedBytes -= entry.EstimatedBytes;
    }

    internal Task RetireMessageRenderStatesAsync(IEnumerable<string> messageIds)
    {
        var retired = messageIds.ToHashSet(StringComparer.Ordinal);
        lock (_renderDataGate)
        {
            ++_renderDataEpoch;
            // A cached synthetic/retry description owns its canonical dependencies
            // even before its row is published. Expand retirement under the same
            // gate as the epoch fence so an in-flight Describe cannot slip an old
            // dependent entry between inventory inspection and removal.
            foreach (var (id, entry) in _messageRenderCache)
                if (entry.Source is { } source
                    && (OpenCodeTranscriptProjection.EnumerateProjectedSourceIds(source).Any(retired.Contains)
                        || source.Parts.FirstOrDefault() is OpenCodeWorkingSpanMessagePart
                        && OpenCodeTranscriptProjectionKeys.TryGetPersistentOwnerMessageId(
                            OpenCodeTranscriptProjectionKeys.CreateWorkingExpansionKey(source.Id), out var owner)
                        && retired.Contains(owner)))
                    retired.Add(id);
            foreach (var id in retired) RemoveMessageRenderCacheEntry(id);
            foreach (var (text, entry) in _markdownRenderCache.ToArray())
            {
                entry.Owners.ExceptWith(retired);
                if (entry.Owners.Count == 0) RemoveMarkdown(text);
            }
        }
        foreach (var key in _acceptedMarkdownDemand.Keys.Where(key => retired.Contains(key.MessageId)
            || _markdownDemandOwners.TryGetValue(key, out var owner) && retired.Contains(owner)).ToArray())
        { _acceptedMarkdownDemand.Remove(key); _markdownDemandOwners.Remove(key); }
        return Task.WhenAll(retired.Select(_streamingMarkdownRenderCoordinator.RemoveAsync));
    }

    private Task ClearRenderCaches()
    {
        CancelTranscriptPreparation(clearPending: true);
        lock (_renderDataGate)
        {
            ++_renderDataEpoch;
            _messageRenderCache.Clear(); _messageRenderCacheNodes.Clear(); _messageRenderCacheLru.Clear();
            _markdownRenderCache.Clear(); _markdownRenderCacheNodes.Clear(); _markdownRenderCacheLru.Clear();
            _messageRenderCacheEstimatedBytes = _markdownRenderCacheEstimatedBytes = 0;
        }
        _acceptedMarkdownDemand.Clear();
        _markdownDemandOwners.Clear();
        _acceptedMarkdownSources.Clear();
        return Task.WhenAll(DrainPreparationAsync(), _streamingMarkdownRenderCoordinator.ClearAsync());
    }

    internal Task SuspendRenderOperationsAsync()
    {
        CancelTranscriptPreparation(clearPending: true);
        lock (_renderDataGate) ++_renderDataEpoch;
        _latestTranscriptInput = null;
        _latestSourceInventory = new Dictionary<string, OpenCodeMessage>();
        _latestPreparationRequest = null;
        _acceptedMarkdownDemand.Clear();
        _markdownDemandOwners.Clear();
        _acceptedMarkdownSources.Clear();
        _streamingMarkdownPresentationLifetime = null;
        Messages.Clear(); _messagesById.Clear(); _mountedNodes.Clear();
        _inlineThinkingIndicatorOwner = null;
        SetTranscriptPreparing(false);
        return Task.WhenAll(DrainPreparationAsync(), _streamingMarkdownRenderCoordinator.ClearAsync());
    }

    internal Task DetachAndRetireAllRenderStatesAsync()
    {
        _latestTranscriptInput = null;
        _latestSourceInventory = new Dictionary<string, OpenCodeMessage>();
        _latestPreparationRequest = null;
        _renderSourceOwners.Clear();
        _streamingMarkdownPresentationLifetime = null;
        var drain = Task.WhenAll(RetireBackgroundActivities(), ClearRenderCaches());
        Messages.Clear(); _messagesById.Clear(); _mountedNodes.Clear();
        _inlineThinkingIndicatorOwner = null;
        SetTranscriptPreparing(false);
        return drain;
    }

    internal async Task DrainRenderOperationsAsync()
    {
        await DrainPreparationAsync().ConfigureAwait(false);
        // A captured preparation can schedule its renderer after the drain starts.
        await _streamingMarkdownRenderCoordinator.DrainAsync().ConfigureAwait(false);
    }

    private static long EstimateMessageRenderBytes(OpenCodeMessage message)
    {
        if (message.Parts.FirstOrDefault() is OpenCodeRetrySegmentMessagePart retry) return EstimateMessageRenderBytes(retry.Source);
        if (message.Parts.FirstOrDefault() is OpenCodeWorkingSpanMessagePart working)
            return checked(working.Messages.Sum(EstimateMessageRenderBytes) + working.DisplayText.Length * 8L + 2_048L);
        var textUnits = message.Id.Length + (message.Metadata.Notice?.Label.Length ?? 0)
            + (message.Metadata.Notice?.InstructionSources.Sum(path => path.Length) ?? 0) + message.Parts.Sum(static part => part switch
        {
            OpenCodeTextMessagePart text => text.Text.Length,
            OpenCodeReasoningMessagePart reasoning => reasoning.Text.Length,
            OpenCodeRetryMessagePart retry => retry.Failure.Reason.Length,
            OpenCodeSkillMessagePart skill => skill.Id.Length + skill.Name.Length + (skill.Mention?.Text.Length ?? 0),
            OpenCodeFileMessagePart file => file.Target.Length + file.MimeType.Length + (file.FileName?.Length ?? 0) + (file.RetainedFile?.Base64?.Length ?? 0),
            OpenCodeToolMessagePart tool => tool.ToolName.Length + (tool.Title?.Length ?? 0) + (tool.Summary?.Length ?? 0)
                + (tool.ErrorText?.Length ?? 0) + (tool.Input?.Length ?? 0)
                + tool.ResultContent.OfType<OpenCodeFileMessagePart>().Sum(file => file.RetainedFile?.Base64?.Length ?? 0),
            _ => 0,
        });
        return checked(textUnits * 8L + message.Parts.Count * 2_048L + 2_048L);
    }

    private static long EstimateMarkdownRenderBytes(string markdown, OpenCodeMarkdownParseResult result)
    {
        var nodes = result.Blocks.Sum(block => block.CodeLines.Count + block.Links.Count + (block.RichLine?.Spans.Count ?? 0) + 1);
        return checked(markdown.Length * 8L + result.Blocks.Count * 2_048L + nodes * 512L + 2_048L);
    }
}

internal sealed class OpenCodeStreamingMarkdownRenderAvailableEventArgs(OpenCodeStreamingMarkdownRenderCompletion completion) : EventArgs
{
    internal string MessageId => completion.MessageId;
    internal int BlockOrdinal => completion.BlockOrdinal;
    internal OpenCodeControlPresentationLifetime Lifetime => completion.Lifetime;
    internal string Markdown => completion.Markdown;
    internal OpenCodeMarkdownParseResult Result => completion.Result;
    internal OpenCodeStreamingMarkdownRenderCompletion Completion => completion;
    internal void Complete(bool continueRendering) => completion.Complete(continueRendering);
}
