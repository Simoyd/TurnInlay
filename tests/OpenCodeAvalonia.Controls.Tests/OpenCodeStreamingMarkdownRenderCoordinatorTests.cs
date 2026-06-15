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

        coordinator.Clear();
        stale.Complete();

        await Task.Delay(50);

        Assert.Empty(Snapshot(completedMessages));
        var freshFallback = coordinator.GetOrSchedule("msg", 0, "# fresh");
        var fresh = await renderer.WaitForStartAsync("# fresh");

        Assert.Equal("# fresh", Assert.Single(freshFallback.Blocks).Text);
        Assert.Equal(2, renderer.StartCount);
        Assert.Equal(1, renderer.MaxConcurrentRenders);
        fresh.Complete();
    }

    private static T[] Snapshot<T>(List<T> values)
    {
        lock (values)
        {
            return values.ToArray();
        }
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

        public Task<RenderCall> WaitForStartAsync(string markdown)
        {
            return Task.Run(() =>
            {
                var deadline = DateTime.UtcNow.AddSeconds(5);
                lock (_gate)
                {
                    while (true)
                    {
                        var call = _calls.FirstOrDefault(candidate => string.Equals(candidate.Markdown, markdown, StringComparison.Ordinal));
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
