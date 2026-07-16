using System.Reflection;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls.Tests;

public sealed class OpenCodeStreamingMarkdownRenderCoordinatorTests
{
    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task GetOrScheduleRunsOneMarkdownRenderPerKeyAndCoalescesPendingText()
    {
        var renderer = new ControlledMarkdownRenderer();
        var completedMessages = new List<string>();
        var coordinator = new OpenCodeStreamingMarkdownRenderCoordinator(
            (messageId, continueRendering) =>
            {
                lock (completedMessages)
                {
                    completedMessages.Add(messageId);
                }

                continueRendering();
            },
            renderer.Render);

        var firstFallback = coordinator.GetOrSchedule("msg", 0, "# first");
        coordinator.GetOrSchedule("msg", 0, "# second");
        coordinator.GetOrSchedule("msg", 0, "# third");

        var first = await renderer.WaitForStartAsync("# first");
        Assert.Equal("# first", first.Markdown);
        Assert.Equal(1, renderer.StartCount);
        Assert.Equal(1, renderer.MaxConcurrentRenders);
        Assert.Equal("# first", Assert.Single(firstFallback.Blocks).Text);

        first.Complete();
        var third = await renderer.WaitForStartAsync("# third");

        Assert.Equal(2, renderer.StartCount);
        Assert.Equal(1, renderer.MaxConcurrentRenders);
        Assert.DoesNotContain("# second", renderer.StartedMarkdown);
        Assert.Contains("msg", Snapshot(completedMessages));
        third.Complete();
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task NotificationContinuationStartsLatestPendingTextObservedDuringCallback()
    {
        var renderer = new ControlledMarkdownRenderer();
        OpenCodeStreamingMarkdownRenderCoordinator? coordinator = null;
        var updatedDuringNotification = false;
        coordinator = new OpenCodeStreamingMarkdownRenderCoordinator(
            (_, continueRendering) =>
            {
                if (!updatedDuringNotification)
                {
                    updatedDuringNotification = true;
                    coordinator!.GetOrSchedule("msg", 0, "# third");
                }

                continueRendering();
            },
            renderer.Render);

        coordinator.GetOrSchedule("msg", 0, "# first");
        var first = await renderer.WaitForStartAsync("# first");
        coordinator.GetOrSchedule("msg", 0, "# second");

        first.Complete();
        var third = await renderer.WaitForStartAsync("# third");

        Assert.Equal(2, renderer.StartCount);
        Assert.DoesNotContain("# second", renderer.StartedMarkdown);
        third.Complete();
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void MessageRenderCacheSeparatesStreamingFallbackFromNonStreamingFullMarkdown()
    {
        var viewModel = new OpenCodeControlViewModel();
        var message = new OpenCodeMessage(
            "msg",
            OpenCodeMessageRole.Assistant,
            DateTimeOffset.UtcNow,
            [new OpenCodeTextMessagePart("# Heading", OpenCodeTextFormat.Markdown)],
            new OpenCodeMessageMetadata(null, null),
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.None);
        var options = OpenCodeMessageRenderOptions.Create(
            new OpenCodeSessionCapabilities { SupportsMarkdown = true },
            OpenCodeFeatureToggles.Default,
            diagnosticsEnabled: false,
            completeFinalOutputMessageIds: new HashSet<string>(StringComparer.Ordinal));

        var streaming = InvokeGetOrCreateRenderState(viewModel, message, options, useStreamingMarkdown: true);
        var nonStreaming = InvokeGetOrCreateRenderState(viewModel, message, options, useStreamingMarkdown: false);

        Assert.Equal("# Heading", Assert.Single(streaming.TextBlocks).Text);
        Assert.Equal("Heading", Assert.Single(nonStreaming.TextBlocks).Text);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void MessageViewItemApplyUpdatesWhenStreamingFallbackSwitchesToNonStreamingMarkdown()
    {
        var viewModel = new OpenCodeControlViewModel();
        var message = new OpenCodeMessage(
            "msg",
            OpenCodeMessageRole.Assistant,
            DateTimeOffset.UtcNow,
            [new OpenCodeTextMessagePart("# Heading", OpenCodeTextFormat.Markdown)],
            new OpenCodeMessageMetadata(null, null),
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.None);
        var options = OpenCodeMessageRenderOptions.Create(
            new OpenCodeSessionCapabilities { SupportsMarkdown = true },
            OpenCodeFeatureToggles.Default,
            diagnosticsEnabled: false,
            completeFinalOutputMessageIds: new HashSet<string>(StringComparer.Ordinal));
        var item = new OpenCodeMessageViewItem(message.Id);

        var streaming = InvokeGetOrCreateRenderState(viewModel, message, options, useStreamingMarkdown: true);
        var nonStreaming = InvokeGetOrCreateRenderState(viewModel, message, options, useStreamingMarkdown: false);

        Assert.NotEqual(streaming.Fingerprint, nonStreaming.Fingerprint);
        Assert.True(item.Apply(streaming));
        Assert.Equal("# Heading", Assert.Single(item.TextBlocks).Text);
        Assert.True(item.Apply(nonStreaming));
        Assert.Equal("Heading", Assert.Single(item.TextBlocks).Text);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task CompletedIntermediateRenderIsReturnedBeforeLatestPendingRenderFinishes()
    {
        var renderer = new ControlledMarkdownRenderer();
        var coordinator = new OpenCodeStreamingMarkdownRenderCoordinator((_, continueRendering) => continueRendering(), renderer.Render);

        coordinator.GetOrSchedule("msg", 0, "# first");
        var first = await renderer.WaitForStartAsync("# first");
        coordinator.GetOrSchedule("msg", 0, "# final");

        first.Complete();
        var final = await renderer.WaitForStartAsync("# final");

        var visibleIntermediate = coordinator.GetOrSchedule("msg", 0, "# final");

        Assert.Equal("first", Assert.Single(visibleIntermediate.Blocks).Text);
        Assert.Equal(2, renderer.StartCount);
        Assert.Equal(1, renderer.MaxConcurrentRenders);
        final.Complete();
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task NotificationContinuationCanBeDelayedUntilIntermediateRenderIsObserved()
    {
        var renderer = new ControlledMarkdownRenderer();
        Action? continueRendering = null;
        var coordinator = new OpenCodeStreamingMarkdownRenderCoordinator(
            (_, continuation) => continueRendering = continuation,
            renderer.Render);

        coordinator.GetOrSchedule("msg", 0, "# first");
        var first = await renderer.WaitForStartAsync("# first");
        coordinator.GetOrSchedule("msg", 0, "# final");

        first.Complete();
        await WaitUntilAsync(() => continueRendering is not null, TimeSpan.FromSeconds(2));

        Assert.Equal(1, renderer.StartCount);
        var visibleIntermediate = coordinator.GetOrSchedule("msg", 0, "# final");
        Assert.Equal("first", Assert.Single(visibleIntermediate.Blocks).Text);

        continueRendering!();
        var final = await renderer.WaitForStartAsync("# final");

        Assert.Equal(2, renderer.StartCount);
        final.Complete();
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task ClearDiscardsStaleInFlightResult()
    {
        var renderer = new ControlledMarkdownRenderer();
        var completedMessages = new List<string>();
        var coordinator = new OpenCodeStreamingMarkdownRenderCoordinator(
            (messageId, continueRendering) =>
            {
                lock (completedMessages)
                {
                    completedMessages.Add(messageId);
                }

                continueRendering();
            },
            renderer.Render);

        coordinator.GetOrSchedule("msg", 0, "# stale");
        var stale = await renderer.WaitForStartAsync("# stale");

        var drain = coordinator.ClearAsync();
        Assert.False(drain.IsCompleted);
        stale.Complete();
        await drain;

        await Task.Delay(50);

        Assert.Empty(Snapshot(completedMessages));
        var freshFallback = coordinator.GetOrSchedule("msg", 0, "# fresh");
        var fresh = await renderer.WaitForStartAsync("# fresh");

        Assert.Equal("# fresh", Assert.Single(freshFallback.Blocks).Text);
        Assert.Equal(2, renderer.StartCount);
        Assert.Equal(1, renderer.MaxConcurrentRenders);
        fresh.Complete();
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task ClearDiscardsStaleInFlightResultWhenSameKeyAndTextAreReused()
    {
        var renderer = new ControlledMarkdownRenderer();
        var completedMessages = new List<string>();
        var coordinator = new OpenCodeStreamingMarkdownRenderCoordinator(
            (messageId, continueRendering) =>
            {
                lock (completedMessages)
                {
                    completedMessages.Add(messageId);
                }

                continueRendering();
            },
            renderer.Render);

        coordinator.GetOrSchedule("msg", 0, "# same");
        var stale = await renderer.WaitForStartAsync("# same", occurrence: 1);

        var drain = coordinator.ClearAsync();
        Assert.False(drain.IsCompleted);
        stale.Complete();
        await drain;
        coordinator.GetOrSchedule("msg", 0, "# same");
        var fresh = await renderer.WaitForStartAsync("# same", occurrence: 2);

        await Task.Delay(50);

        Assert.Empty(Snapshot(completedMessages));
        fresh.Complete();
        await WaitUntilAsync(
            () => Snapshot(completedMessages).SequenceEqual(["msg"]),
            TimeSpan.FromSeconds(5));
        Assert.Equal(["msg"], Snapshot(completedMessages));
    }

    private static OpenCodeMessageRenderState InvokeGetOrCreateRenderState(
        OpenCodeControlViewModel viewModel,
        OpenCodeMessage message,
        OpenCodeMessageRenderOptions options,
        bool useStreamingMarkdown)
    {
        var method = typeof(OpenCodeControlViewModel).GetMethod("GetOrCreateRenderState", BindingFlags.Instance | BindingFlags.NonPublic)
                     ?? throw new MissingMethodException(nameof(OpenCodeControlViewModel), "GetOrCreateRenderState");
        return (OpenCodeMessageRenderState)method.Invoke(viewModel, [message, options, false, useStreamingMarkdown])!;
    }

    private static T[] Snapshot<T>(List<T> values)
    {
        lock (values)
        {
            return values.ToArray();
        }
    }

    private static async Task WaitUntilAsync(Func<bool> predicate, TimeSpan timeout)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (predicate())
            {
                return;
            }

            await Task.Delay(25);
        }

        Assert.True(predicate(), "Timed out waiting for condition.");
    }

    private sealed class ControlledMarkdownRenderer
    {
        private readonly object _gate = new();
        private readonly List<RenderCall> _calls = new();
        private int _activeRenders;

        public int StartCount
        {
            get
            {
                lock (_gate)
                {
                    return _calls.Count;
                }
            }
        }

        public int MaxConcurrentRenders { get; private set; }

        public IReadOnlyList<string> StartedMarkdown
        {
            get
            {
                lock (_gate)
                {
                    return _calls.Select(call => call.Markdown).ToArray();
                }
            }
        }

        public OpenCodeMarkdownParseResult Render(string markdown)
        {
            var call = new RenderCall(markdown);
            lock (_gate)
            {
                _calls.Add(call);
                _activeRenders++;
                MaxConcurrentRenders = Math.Max(MaxConcurrentRenders, _activeRenders);
                Monitor.PulseAll(_gate);
            }

            try
            {
                call.WaitForCompletion();
                return OpenCodeMarkdownRenderer.Render(markdown);
            }
            finally
            {
                lock (_gate)
                {
                    _activeRenders--;
                    Monitor.PulseAll(_gate);
                }
            }
        }

        public Task<RenderCall> WaitForStartAsync(string markdown, int occurrence = 1)
        {
            return Task.Run(() =>
            {
                var deadline = DateTime.UtcNow.AddSeconds(5);
                lock (_gate)
                {
                    while (true)
                    {
                        var call = _calls.Where(candidate => string.Equals(candidate.Markdown, markdown, StringComparison.Ordinal)).Skip(occurrence - 1).FirstOrDefault();
                        if (call is not null)
                        {
                            return call;
                        }

                        var remaining = deadline - DateTime.UtcNow;
                        if (remaining <= TimeSpan.Zero)
                        {
                            throw new TimeoutException($"Timed out waiting for render start: {markdown}");
                        }

                        Monitor.Wait(_gate, remaining);
                    }
                }
            });
        }

        public Task WaitForActiveRenderCountAsync(int activeRenderCount)
        {
            return Task.Run(() =>
            {
                var deadline = DateTime.UtcNow.AddSeconds(5);
                lock (_gate)
                {
                    while (true)
                    {
                        if (_activeRenders == activeRenderCount)
                        {
                            return;
                        }

                        var remaining = deadline - DateTime.UtcNow;
                        if (remaining <= TimeSpan.Zero)
                        {
                            throw new TimeoutException($"Timed out waiting for active render count: {activeRenderCount}");
                        }

                        Monitor.Wait(_gate, remaining);
                    }
                }
            });
        }
    }

    private sealed class RenderCall
    {
        private readonly ManualResetEventSlim _complete = new();

        public RenderCall(string markdown)
        {
            Markdown = markdown;
        }

        public string Markdown { get; }

        public void Complete()
        {
            _complete.Set();
        }

        public void WaitForCompletion()
        {
            if (!_complete.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException($"Timed out waiting to complete render: {Markdown}");
            }
        }
    }
}
