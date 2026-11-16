using Avalonia.Threading;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal sealed partial class OpenCodeControlViewModel
{
    private const int MaxMessageRenderCacheEntries = 256;
    private const int MaxMarkdownRenderCacheEntries = 128;
    private const long MaxMessageRenderCacheEstimatedBytes = 32L * 1024 * 1024;
    private const long MaxMarkdownRenderCacheEstimatedBytes = 16L * 1024 * 1024;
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

    public event EventHandler<OpenCodeStreamingMarkdownRenderAvailableEventArgs>? StreamingMarkdownRenderAvailable;

    public OpenCodeControlViewModel(Func<string, OpenCodeMarkdownParseResult>? markdownRenderer = null)
    {
        _streamingMarkdownRenderCoordinator = new OpenCodeStreamingMarkdownRenderCoordinator(
            OnStreamingMarkdownRenderAvailable,
            markdownRenderer ?? OpenCodeMarkdownRenderer.Render);
    }

    private bool ApplyMessageRenderState(OpenCodeMessageViewItem item, OpenCodeMessage message, OpenCodeMessageRenderOptions options, bool suppressEmptyAssistantNotice, bool useStreamingMarkdown)
    {
        var dependencies = OpenCodeMessageRenderState.ComputeDependencies(message, options, suppressEmptyAssistantNotice, useStreamingMarkdown);
        var fingerprint = _messageRenderCache.TryGetValue(message.Id, out var cached)
            && ReferenceEquals(cached.Source, message) && cached.Dependencies == dependencies
                ? cached.Fingerprint
                : OpenCodeMessageRenderState.ComputeFingerprint(message, options, suppressEmptyAssistantNotice, useStreamingMarkdown);
        // Mounted rows remain authoritative after bounded cache eviction. Invalidation on
        // accepted streaming completion or lifetime/options changes still forces reconstruction.
        if (item.HasRenderState && item.RenderFingerprint == fingerprint)
        {
            return false;
        }
        return item.Apply(GetOrCreateRenderState(message, options, suppressEmptyAssistantNotice, useStreamingMarkdown, fingerprint));
    }

    private OpenCodeMessageRenderState GetOrCreateRenderState(OpenCodeMessage message, OpenCodeMessageRenderOptions options, bool suppressEmptyAssistantNotice, bool useStreamingMarkdown, int fingerprint)
    {
        if (_messageRenderCache.TryGetValue(message.Id, out var cached)
            && cached.Fingerprint == fingerprint
            && cached.UsesStreamingMarkdown == useStreamingMarkdown)
        {
            TouchRenderCache(message.Id);
            return cached.RenderState;
        }

        var renderState = OpenCodeMessageRenderState.Create(
            message,
            options,
            fingerprint,
            suppressEmptyAssistantNotice,
            useStreamingMarkdown ? GetOrScheduleStreamingMarkdownParseResult : GetOrCreateMarkdownParseResult,
            RestoreToolExpansionOverride,
            RestoreTranscriptDetailExpansionOverride);
        RemoveMessageRenderCacheEntry(message.Id);
        var estimatedBytes = EstimateMessageRenderBytes(message);
        _messageRenderCache[message.Id] = new OpenCodeMessageRenderCacheEntry(fingerprint, useStreamingMarkdown, renderState, estimatedBytes)
        { Source = message, Dependencies = OpenCodeMessageRenderState.ComputeDependencies(message, options, suppressEmptyAssistantNotice, useStreamingMarkdown) };
        _messageRenderCacheEstimatedBytes += estimatedBytes;
        TouchRenderCache(message.Id);
        TrimRenderCache();
        return renderState;
    }

    private void RestoreToolExpansionOverride(OpenCodeToolDetailViewItem detail)
    {
        if (!OpenCodeTranscriptProjectionKeys.IsPersistentExpansionKey(detail.ExpansionKey))
        {
            return;
        }

        if (_detailExpansionOverrides.TryGetValue(detail.ExpansionKey, out var state))
        {
            detail.RestoreExpansionState(state.IsExpanded, hasOperatorExpansionState: true);
        }
    }

    private void RestoreTranscriptDetailExpansionOverride(IOpenCodeExpandableTranscriptDetail detail)
    {
        if (!detail.PersistsExpansionState || !OpenCodeTranscriptProjectionKeys.IsPersistentExpansionKey(detail.ExpansionKey))
        {
            return;
        }

        if (_detailExpansionOverrides.TryGetValue(detail.ExpansionKey, out var state))
        {
            detail.RestoreExpansionState(state.IsExpanded, hasOperatorExpansionState: true);
        }
    }

    private Task ClearRenderCaches()
    {
        _messageRenderCache.Clear();
        _messageRenderCacheNodes.Clear();
        _messageRenderCacheLru.Clear();
        _messageRenderCacheEstimatedBytes = 0;
        _markdownRenderCache.Clear();
        _markdownRenderCacheNodes.Clear();
        _markdownRenderCacheLru.Clear();
        _markdownRenderCacheEstimatedBytes = 0;
        return _streamingMarkdownRenderCoordinator.ClearAsync();
    }

    private OpenCodeMarkdownParseResult GetOrCreateMarkdownParseResult(OpenCodeMarkdownRenderRequest request)
    {
        var markdown = request.Markdown;
        if (_markdownRenderCache.TryGetValue(markdown, out var cached))
        {
            cached.Owners.Add(request.MessageId);
            TouchMarkdownRenderCache(markdown);
            return cached.Result;
        }

        // Cold/current/selected-history parsing uses the same owned single-flight worker
        // as live text. The dispatcher only binds immutable results and publishes UI state.
        return _streamingMarkdownPresentationLifetime is { } lifetime
            ? _streamingMarkdownRenderCoordinator.GetOrSchedule(request.MessageId, request.BlockOrdinal, markdown, lifetime, limitStreamingContent: false)
            : OpenCodeMarkdownRenderer.EmptyResult;
    }

    private void CacheMarkdownParseResult(string messageId, string markdown, OpenCodeMarkdownParseResult rendered)
    {
        if (_markdownRenderCache.TryGetValue(markdown, out var existing))
        {
            existing.Owners.Add(messageId);
            TouchMarkdownRenderCache(markdown);
            return;
        }

        var estimatedBytes = EstimateMarkdownRenderBytes(markdown, rendered);
        _markdownRenderCache[markdown] = new OpenCodeMarkdownRenderCacheEntry(rendered, estimatedBytes);
        _markdownRenderCache[markdown].Owners.Add(messageId);
        _markdownRenderCacheEstimatedBytes += estimatedBytes;
        TouchMarkdownRenderCache(markdown);
        TrimMarkdownRenderCache();
    }

    private OpenCodeMarkdownParseResult GetOrScheduleStreamingMarkdownParseResult(OpenCodeMarkdownRenderRequest request)
    {
        return _streamingMarkdownPresentationLifetime is { } lifetime
            ? _streamingMarkdownRenderCoordinator.GetOrSchedule(request.MessageId, request.BlockOrdinal, request.Markdown, lifetime)
            : OpenCodeMarkdownRenderer.EmptyResult;
    }

    private void OnStreamingMarkdownRenderAvailable(OpenCodeStreamingMarkdownRenderCompletion completion)
    {
        completion.Lifetime.Dispatcher.Post(() =>
        {
            var handler = StreamingMarkdownRenderAvailable;
            if (handler is null)
            {
                completion.Complete(false);
                return;
            }

            handler(this, new OpenCodeStreamingMarkdownRenderAvailableEventArgs(completion));
        }, DispatcherPriority.Background);
    }

    internal bool ApplyStreamingMarkdownRenderAvailable(OpenCodeStreamingMarkdownRenderAvailableEventArgs args)
    {
        var message = GetMessage(args.MessageId);
        if (message is null)
        {
            // A previously visible source may now belong to a closed Working group.
            // Accept its already-started pure parse into bounded data, not hidden UI.
            var source = _projectedMessages.SelectMany(EnumerateProjectedMessages).FirstOrDefault(candidate => candidate.Id == args.MessageId);
            var parts = source?.Parts.FirstOrDefault() is OpenCodeRetrySegmentMessagePart segment
                ? segment.Source.Parts.Skip(segment.Start).Take(segment.End - segment.Start) : source?.Parts;
            if (ReferenceEquals(_streamingMarkdownPresentationLifetime, args.Lifetime)
                && parts?.OfType<OpenCodeTextMessagePart>().Any(part => part.Text == args.Markdown) == true
                && _streamingMarkdownRenderCoordinator.TryAcceptCompletion(args.Completion))
            {
                CacheMarkdownParseResult(args.MessageId, args.Markdown, args.Result);
                return true;
            }
            return false;
        }
        if (!IsCurrentStreamingMarkdownOwner(message, args)
            || !_streamingMarkdownRenderCoordinator.TryAcceptCompletion(args.Completion))
        {
            return false;
        }

        CacheMarkdownParseResult(args.MessageId, args.Markdown, args.Result);
        // Update only this materialized row, not its entire Working/selected-history
        // parent. Otherwise bounded parse-cache eviction can repeatedly restart siblings.
        var owner = Messages.First(root => ReferenceEquals(root, message)
            || EnumeratePresentedMessages(root.Blocks.SelectMany(EnumerateNestedMessages)).Contains(message));
        RemoveMessageRenderCacheEntry(owner.Id);
        if (_messageRenderCacheNodes.Remove(owner.Id, out var node))
        {
            _messageRenderCacheLru.Remove(node);
        }

        message.ApplyMarkdown(args.BlockOrdinal, args.Result);
        return true;
    }

    private static bool IsCurrentStreamingMarkdownOwner(
        OpenCodeMessageViewItem message,
        OpenCodeStreamingMarkdownRenderAvailableEventArgs args)
    {
        return message.Blocks.Any(block =>
            block.IsText && block.UsesMarkdown
            && string.Equals(block.Key, OpenCodeTranscriptProjectionKeys.CreateTextBlockKey(block.MessageId, args.BlockOrdinal), StringComparison.Ordinal)
            && string.Equals(block.TextForCopy, args.Markdown, StringComparison.Ordinal));
    }

    private void TouchRenderCache(string messageId)
    {
        if (_messageRenderCacheNodes.TryGetValue(messageId, out var existingNode))
        {
            _messageRenderCacheLru.Remove(existingNode);
            _messageRenderCacheLru.AddLast(existingNode);
            return;
        }

        _messageRenderCacheNodes[messageId] = _messageRenderCacheLru.AddLast(messageId);
    }

    private void TrimRenderCache()
    {
        while ((_messageRenderCache.Count > MaxMessageRenderCacheEntries
                || _messageRenderCacheEstimatedBytes > MaxMessageRenderCacheEstimatedBytes)
               && _messageRenderCacheLru.First is not null)
        {
            var evictedId = _messageRenderCacheLru.First.Value;
            _messageRenderCacheLru.RemoveFirst();
            _messageRenderCacheNodes.Remove(evictedId);
            RemoveMessageRenderCacheEntry(evictedId);
        }
    }

    private void TouchMarkdownRenderCache(string markdown)
    {
        if (_markdownRenderCacheNodes.TryGetValue(markdown, out var existingNode))
        {
            _markdownRenderCacheLru.Remove(existingNode);
            _markdownRenderCacheLru.AddLast(existingNode);
            return;
        }

        _markdownRenderCacheNodes[markdown] = _markdownRenderCacheLru.AddLast(markdown);
    }

    private void TrimMarkdownRenderCache()
    {
        while ((_markdownRenderCache.Count > MaxMarkdownRenderCacheEntries
                || _markdownRenderCacheEstimatedBytes > MaxMarkdownRenderCacheEstimatedBytes)
               && _markdownRenderCacheLru.First is not null)
        {
            var evicted = _markdownRenderCacheLru.First.Value;
            _markdownRenderCacheLru.RemoveFirst();
            _markdownRenderCacheNodes.Remove(evicted);
            if (_markdownRenderCache.Remove(evicted, out var entry))
            {
                _markdownRenderCacheEstimatedBytes -= entry.EstimatedBytes;
            }
        }
    }

    internal Task RetireMessageRenderStatesAsync(IEnumerable<string> messageIds)
    {
        var drains = new List<Task>();
        var retired = messageIds.ToHashSet(StringComparer.Ordinal);
        foreach (var messageId in retired)
        {
            RemoveMessageRenderCacheEntry(messageId);
            if (_messageRenderCacheNodes.Remove(messageId, out var node))
            {
                _messageRenderCacheLru.Remove(node);
            }

            drains.Add(_streamingMarkdownRenderCoordinator.RemoveAsync(messageId));
        }

        foreach (var (text, entry) in _markdownRenderCache.ToArray())
        {
            entry.Owners.ExceptWith(retired);
            if (entry.Owners.Count != 0) continue;
            _markdownRenderCache.Remove(text);
            if (_markdownRenderCacheNodes.Remove(text, out var node)) _markdownRenderCacheLru.Remove(node);
            _markdownRenderCacheEstimatedBytes -= entry.EstimatedBytes;
        }
        return drains.Count == 0 ? Task.CompletedTask : Task.WhenAll(drains);
    }

    internal Task SuspendRenderOperationsAsync()
    {
        var pending = _streamingMarkdownRenderCoordinator.PendingMessageIds();
        foreach (var root in Messages)
        {
            var descendants = EnumeratePresentedMessages([root]).ToArray();
            if (!descendants.Any(message => pending.Contains(message.Id))) continue;
            foreach (var message in descendants.Where(message => pending.Contains(message.Id))) message.InvalidateRenderState();
            root.InvalidateRenderState();
            RemoveMessageRenderCacheEntry(root.Id);
        }
        _streamingMarkdownPresentationLifetime = null;
        // Reset the bound collection, not ItemsRepeater.ItemsSource: the latter
        // clears framework children before its recycle pool can release ownership.
        // Only budgeted render/parse cache entries survive a hidden presentation.
        Messages.Clear();
        _messagesById.Clear();
        _inlineThinkingIndicatorOwner = null;
        return _streamingMarkdownRenderCoordinator.ClearAsync();
    }

    internal Task DetachAndRetireAllRenderStatesAsync()
    {
        _projectedBaseline = null;
        _projectedSource = null;
        _projectedMessages = [];
        _renderSourceOwners.Clear();
        _streamingMarkdownPresentationLifetime = null;
        var backgroundDrain = RetireBackgroundActivities();
        var messageIds = Messages.Select(static message => message.Id).ToArray();
        InvalidateMessageRenderStates();
        var retired = RetireMessageRenderStatesAsync(messageIds);
        var cleared = ClearRenderCaches();
        Messages.Clear();
        _messagesById.Clear();
        _inlineThinkingIndicatorOwner = null;
        return retired.IsCompletedSuccessfully && cleared.IsCompletedSuccessfully && backgroundDrain.IsCompletedSuccessfully
            ? Task.CompletedTask
            : Task.WhenAll(retired, cleared, backgroundDrain);
    }

    internal Task DrainRenderOperationsAsync() => _streamingMarkdownRenderCoordinator.DrainAsync();

    private void RemoveMessageRenderCacheEntry(string messageId)
    {
        if (_messageRenderCache.Remove(messageId, out var entry))
        {
            _messageRenderCacheEstimatedBytes -= entry.EstimatedBytes;
        }
    }

    private static long EstimateMessageRenderBytes(OpenCodeMessage message)
    {
        if (message.Parts.FirstOrDefault() is OpenCodeRetrySegmentMessagePart segment)
        {
            return EstimateMessageRenderBytes(segment.Source);
        }
        if (message.Parts.FirstOrDefault() is OpenCodeWorkingSpanMessagePart group)
            return checked(group.Messages.Sum(EstimateMessageRenderBytes) + group.DisplayText.Length * 8L + 2_048L);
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
        var derivedNodes = result.Blocks.Sum(static block =>
            block.CodeLines.Count + block.Links.Count + (block.RichLine?.Spans.Count ?? 0) + 1);
        return checked(markdown.Length * 8L + result.Blocks.Count * 2_048L + derivedNodes * 512L + 2_048L);
    }

}

internal sealed class OpenCodeStreamingMarkdownRenderAvailableEventArgs : EventArgs
{
    private readonly OpenCodeStreamingMarkdownRenderCompletion _completion;

    internal OpenCodeStreamingMarkdownRenderAvailableEventArgs(OpenCodeStreamingMarkdownRenderCompletion completion)
    {
        _completion = completion;
    }

    internal string MessageId => _completion.MessageId;

    internal int BlockOrdinal => _completion.BlockOrdinal;

    internal OpenCodeControlPresentationLifetime Lifetime => _completion.Lifetime;

    internal string Markdown => _completion.Markdown;

    internal OpenCodeMarkdownParseResult Result => _completion.Result;

    internal OpenCodeStreamingMarkdownRenderCompletion Completion => _completion;

    internal void Complete(bool continueRendering) => _completion.Complete(continueRendering);
}
