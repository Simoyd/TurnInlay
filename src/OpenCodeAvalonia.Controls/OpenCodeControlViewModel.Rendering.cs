using Avalonia.Threading;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal sealed partial class OpenCodeControlViewModel
{
    private const int MaxMessageRenderCacheEntries = 256;
    private const int MaxMarkdownRenderCacheEntries = 128;
    private readonly Dictionary<string, OpenCodeMessageRenderCacheEntry> _messageRenderCache = new(StringComparer.Ordinal);
    private readonly Dictionary<string, LinkedListNode<string>> _messageRenderCacheNodes = new(StringComparer.Ordinal);
    private readonly LinkedList<string> _messageRenderCacheLru = new();
    private readonly Dictionary<string, OpenCodeMarkdownParseResult> _markdownRenderCache = new(StringComparer.Ordinal);
    private readonly Dictionary<string, LinkedListNode<string>> _markdownRenderCacheNodes = new(StringComparer.Ordinal);
    private readonly LinkedList<string> _markdownRenderCacheLru = new();
    private readonly OpenCodeStreamingMarkdownRenderCoordinator _streamingMarkdownRenderCoordinator;

    public event EventHandler? StreamingMarkdownRenderAvailable;

    public OpenCodeControlViewModel()
    {
        _streamingMarkdownRenderCoordinator = new OpenCodeStreamingMarkdownRenderCoordinator(OnStreamingMarkdownRenderAvailable);
    }

    private OpenCodeMessageRenderState GetOrCreateRenderState(OpenCodeMessage message, OpenCodeMessageRenderOptions options, bool suppressEmptyAssistantNotice, bool useStreamingMarkdown = false)
    {
        var fingerprint = OpenCodeMessageRenderState.ComputeFingerprint(message, options, suppressEmptyAssistantNotice, useStreamingMarkdown);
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
        _messageRenderCache[message.Id] = new OpenCodeMessageRenderCacheEntry(fingerprint, useStreamingMarkdown, renderState);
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

    private void ClearRenderCaches()
    {
        _messageRenderCache.Clear();
        _messageRenderCacheNodes.Clear();
        _messageRenderCacheLru.Clear();
        _markdownRenderCache.Clear();
        _markdownRenderCacheNodes.Clear();
        _markdownRenderCacheLru.Clear();
        _streamingMarkdownRenderCoordinator.Clear();
    }

    private OpenCodeMarkdownParseResult GetOrCreateMarkdownParseResult(OpenCodeMarkdownRenderRequest request)
    {
        var markdown = request.Markdown;
        if (_markdownRenderCache.TryGetValue(markdown, out var cached))
        {
            TouchMarkdownRenderCache(markdown);
            return cached;
        }

        var rendered = OpenCodeMarkdownRenderer.Render(markdown);
        _markdownRenderCache[markdown] = rendered;
        TouchMarkdownRenderCache(markdown);
        TrimMarkdownRenderCache();
        return rendered;
    }

    private OpenCodeMarkdownParseResult GetOrScheduleStreamingMarkdownParseResult(OpenCodeMarkdownRenderRequest request)
    {
        return _streamingMarkdownRenderCoordinator.GetOrSchedule(request.MessageId, request.BlockOrdinal, request.Markdown);
    }

    private void OnStreamingMarkdownRenderAvailable(string messageId, Action continueRendering)
    {
        Dispatcher.UIThread.Post(() =>
        {
            // UI thread required: invalidates render caches and raises a control sync request that mutates bound state.
            _messageRenderCache.Remove(messageId);
            if (_messageRenderCacheNodes.Remove(messageId, out var node))
            {
                _messageRenderCacheLru.Remove(node);
            }

            var handler = StreamingMarkdownRenderAvailable;
            if (_messagesById.TryGetValue(messageId, out var message))
            {
                message.InvalidateRenderState();
                if (handler is not null)
                {
                    handler(this, EventArgs.Empty);
                    Dispatcher.UIThread.Post(continueRendering, DispatcherPriority.Background);
                    return;
                }
            }

            continueRendering();
        }, DispatcherPriority.Background);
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
        while (_messageRenderCache.Count > MaxMessageRenderCacheEntries && _messageRenderCacheLru.First is not null)
        {
            var evictedId = _messageRenderCacheLru.First.Value;
            _messageRenderCacheLru.RemoveFirst();
            _messageRenderCacheNodes.Remove(evictedId);
            _messageRenderCache.Remove(evictedId);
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
        while (_markdownRenderCache.Count > MaxMarkdownRenderCacheEntries && _markdownRenderCacheLru.First is not null)
        {
            var evicted = _markdownRenderCacheLru.First.Value;
            _markdownRenderCacheLru.RemoveFirst();
            _markdownRenderCacheNodes.Remove(evicted);
            _markdownRenderCache.Remove(evicted);
        }
    }

}
