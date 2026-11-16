using System.Reflection;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls.Tests;

public sealed class OpenCodeStreamingMarkdownRenderCoordinatorTests
{
    [Fact]
    public async Task ClearAndDrainIncludePreviouslyRemovedParserWithoutBlockingFreshSlot()
    {
        using var renderer = new ControlledMarkdownRenderer();
        await using var lifetime = new OpenCodeControlPresentationLifetime(null, Avalonia.Threading.Dispatcher.CurrentDispatcher);
        var completions = new List<OpenCodeStreamingMarkdownRenderCompletion>();
        var coordinator = new OpenCodeStreamingMarkdownRenderCoordinator(completion =>
        {
            lock (completions) completions.Add(completion);
            completion.Complete(false);
        }, renderer.Render);
        coordinator.GetOrSchedule("removed", 0, "# old", lifetime);
        var old = await renderer.WaitForStartAsync("# old");
        var removed = coordinator.RemoveAsync("removed");
        var cleared = coordinator.ClearAsync();
        var drained = coordinator.DrainAsync();
        try
        {
            Assert.False(removed.IsCompleted);
            Assert.False(cleared.IsCompleted);
            Assert.False(drained.IsCompleted);
            coordinator.GetOrSchedule("removed", 0, "# fresh", lifetime);
            var fresh = await renderer.WaitForStartAsync("# fresh");
            fresh.Complete();
            await WaitUntilAsync(() => Snapshot(completions).Length == 1, TimeSpan.FromSeconds(2));
            Assert.Equal("# fresh", Assert.Single(Snapshot(completions)).Markdown);
        }
        finally
        {
            old.Complete();
            await Task.WhenAll(removed, cleared, drained).WaitAsync(TimeSpan.FromSeconds(2));
            await coordinator.ClearAsync();
        }
        Assert.Single(Snapshot(completions));
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task GetOrScheduleRunsOneMarkdownRenderPerKeyAndCoalescesPendingText()
    {
        using var renderer = new ControlledMarkdownRenderer();
        var completedMessages = new List<string>();
        await using var lifetime = new OpenCodeControlPresentationLifetime(null, Avalonia.Threading.Dispatcher.CurrentDispatcher);
        var coordinator = new OpenCodeStreamingMarkdownRenderCoordinator(
            completion =>
            {
                lock (completedMessages)
                {
                    completedMessages.Add(completion.MessageId);
                }

                completion.Complete(true);
            },
            renderer.Render);

        var firstPending = coordinator.GetOrSchedule("msg", 0, "# first", lifetime);
        coordinator.GetOrSchedule("msg", 0, "# second", lifetime);
        coordinator.GetOrSchedule("msg", 0, "# third", lifetime);

        var first = await renderer.WaitForStartAsync("# first");
        Assert.Equal("# first", first.Markdown);
        Assert.Equal(1, renderer.StartCount);
        Assert.Equal(1, renderer.MaxConcurrentRenders);
        Assert.Empty(firstPending.Blocks);

        first.Complete();
        var third = await renderer.WaitForStartAsync("# third");

        Assert.Equal(2, renderer.StartCount);
        Assert.Equal(1, renderer.MaxConcurrentRenders);
        Assert.DoesNotContain("# second", renderer.StartedMarkdown);
        third.Complete();
        await WaitUntilAsync(() => Snapshot(completedMessages).Contains("msg"), TimeSpan.FromSeconds(2));
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task NotificationContinuationStartsLatestPendingTextObservedDuringCallback()
    {
        using var renderer = new ControlledMarkdownRenderer();
        await using var lifetime = new OpenCodeControlPresentationLifetime(null, Avalonia.Threading.Dispatcher.CurrentDispatcher);
        OpenCodeStreamingMarkdownRenderCoordinator? coordinator = null;
        var updatedDuringNotification = false;
        coordinator = new OpenCodeStreamingMarkdownRenderCoordinator(
            completion =>
            {
                if (!updatedDuringNotification)
                {
                    updatedDuringNotification = true;
                    coordinator!.GetOrSchedule("msg", 0, "# second", lifetime);
                    coordinator!.GetOrSchedule("msg", 0, "# third", lifetime);
                }

                completion.Complete(true);
            },
            renderer.Render);

        coordinator.GetOrSchedule("msg", 0, "# first", lifetime);
        var first = await renderer.WaitForStartAsync("# first");

        first.Complete();
        var second = await renderer.WaitForStartAsync("# second");
        Assert.DoesNotContain("# third", renderer.StartedMarkdown);
        second.Complete();
        var third = await renderer.WaitForStartAsync("# third");

        Assert.Equal(3, renderer.StartCount);
        Assert.Equal(["# first", "# second", "# third"], renderer.StartedMarkdown);
        third.Complete();
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task StaleInFlightCompletionWaitsForEarlierPublicationBeforeStartingLatestText()
    {
        using var renderer = new ControlledMarkdownRenderer();
        await using var lifetime = new OpenCodeControlPresentationLifetime(null, Avalonia.Threading.Dispatcher.CurrentDispatcher);
        var completions = new List<OpenCodeStreamingMarkdownRenderCompletion>();
        var firstCallbackReturned = false;
        OpenCodeStreamingMarkdownRenderCoordinator? coordinator = null;
        coordinator = new OpenCodeStreamingMarkdownRenderCoordinator(
            completion =>
            {
                lock (completions)
                {
                    completions.Add(completion);
                }

                if (string.Equals(completion.Markdown, "# first", StringComparison.Ordinal))
                {
                    coordinator!.GetOrSchedule("msg", 0, "# second", lifetime);
                    Volatile.Write(ref firstCallbackReturned, true);
                }
            },
            renderer.Render);

        coordinator.GetOrSchedule("msg", 0, "# first", lifetime);
        var first = await renderer.WaitForStartAsync("# first");
        first.Complete();
        var second = await renderer.WaitForStartAsync("# second");
        await WaitUntilAsync(() => Volatile.Read(ref firstCallbackReturned), TimeSpan.FromSeconds(2));

        coordinator.GetOrSchedule("msg", 0, "# third", lifetime);
        second.Complete();
        await renderer.WaitForActiveRenderCountAsync(0);

        Assert.Equal(["# first", "# second"], renderer.StartedMarkdown);
        Assert.Single(Snapshot(completions));
        Assert.Empty(coordinator.GetOrSchedule("msg", 0, "# third", lifetime).Blocks);

        var firstCompletion = Assert.Single(Snapshot(completions));
        firstCompletion.Complete(true);
        var third = await renderer.WaitForStartAsync("# third");

        Assert.Equal(["# first", "# second", "# third"], renderer.StartedMarkdown);
        Assert.Equal(3, renderer.StartCount);
        third.Complete();
        await WaitUntilAsync(() => Snapshot(completions).Length == 2, TimeSpan.FromSeconds(2));
        var thirdCompletion = Snapshot(completions)[1];
        Assert.Equal("# third", thirdCompletion.Markdown);
        Assert.True(coordinator.TryAcceptCompletion(thirdCompletion));
        thirdCompletion.Complete(true);
        Assert.Equal("third", Assert.Single(coordinator.GetOrSchedule("msg", 0, "# third", lifetime).Blocks).Text);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void MessageRenderCacheSeparatesFirstPendingStreamingMarkdownFromNonStreamingFullMarkdown()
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
        // Terminal reuse consumes an accepted worker result, never parses on the UI thread.
        typeof(OpenCodeControlViewModel).GetMethod("CacheMarkdownParseResult", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(viewModel, [message.Id, "# Heading", OpenCodeMarkdownRenderer.Render("# Heading")]);
        var nonStreaming = InvokeGetOrCreateRenderState(viewModel, message, options, useStreamingMarkdown: false);

        Assert.Empty(streaming.TextBlocks);
        Assert.Equal("Heading", Assert.Single(nonStreaming.TextBlocks).Text);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void MessageViewItemApplyUpdatesWhenFirstPendingStreamingMarkdownSwitchesToNonStreamingMarkdown()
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
        typeof(OpenCodeControlViewModel).GetMethod("CacheMarkdownParseResult", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(viewModel, [message.Id, "# Heading", OpenCodeMarkdownRenderer.Render("# Heading")]);
        var nonStreaming = InvokeGetOrCreateRenderState(viewModel, message, options, useStreamingMarkdown: false);

        Assert.NotEqual(streaming.Fingerprint, nonStreaming.Fingerprint);
        Assert.True(item.Apply(streaming));
        Assert.Empty(item.TextBlocks);
        Assert.True(item.Apply(nonStreaming));
        Assert.Equal("Heading", Assert.Single(item.TextBlocks).Text);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task StaleIntermediateRenderIsNotReturnedWhileLatestPendingRenderFinishes()
    {
        using var renderer = new ControlledMarkdownRenderer();
        await using var lifetime = new OpenCodeControlPresentationLifetime(null, Avalonia.Threading.Dispatcher.CurrentDispatcher);
        var coordinator = new OpenCodeStreamingMarkdownRenderCoordinator(completion => completion.Complete(true), renderer.Render);

        coordinator.GetOrSchedule("msg", 0, "# first", lifetime);
        var first = await renderer.WaitForStartAsync("# first");
        coordinator.GetOrSchedule("msg", 0, "# final", lifetime);

        first.Complete();
        var final = await renderer.WaitForStartAsync("# final");

        var visiblePending = coordinator.GetOrSchedule("msg", 0, "# final", lifetime);

        Assert.Empty(visiblePending.Blocks);
        Assert.Equal(2, renderer.StartCount);
        Assert.Equal(1, renderer.MaxConcurrentRenders);
        final.Complete();
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task LastAcceptedStructuredResultRemainsVisibleUntilExactLatestCompletionIsAccepted()
    {
        using var renderer = new ControlledMarkdownRenderer();
        var completions = new List<OpenCodeStreamingMarkdownRenderCompletion>();
        await using var lifetime = new OpenCodeControlPresentationLifetime(null, Avalonia.Threading.Dispatcher.CurrentDispatcher);
        var coordinator = new OpenCodeStreamingMarkdownRenderCoordinator(
            completion =>
            {
                lock (completions)
                {
                    completions.Add(completion);
                }
            },
            renderer.Render);

        Assert.Empty(coordinator.GetOrSchedule("msg", 0, "# accepted", lifetime).Blocks);
        var acceptedRender = await renderer.WaitForStartAsync("# accepted");
        acceptedRender.Complete();
        await WaitUntilAsync(() => Snapshot(completions).Length == 1, TimeSpan.FromSeconds(2));
        var acceptedCompletion = Assert.Single(Snapshot(completions));
        Assert.True(coordinator.TryAcceptCompletion(acceptedCompletion));
        acceptedCompletion.Complete(true);
        Assert.Equal("accepted", Assert.Single(coordinator.GetOrSchedule("msg", 0, "# accepted", lifetime).Blocks).Text);

        var pendingB = coordinator.GetOrSchedule("msg", 0, "# superseded", lifetime);
        var supersededRender = await renderer.WaitForStartAsync("# superseded");
        var pendingC = coordinator.GetOrSchedule("msg", 0, "# latest", lifetime);
        Assert.Equal("accepted", Assert.Single(pendingB.Blocks).Text);
        Assert.Equal("accepted", Assert.Single(pendingC.Blocks).Text);

        supersededRender.Complete();
        var latestRender = await renderer.WaitForStartAsync("# latest");
        Assert.Single(Snapshot(completions));
        Assert.Equal("accepted", Assert.Single(coordinator.GetOrSchedule("msg", 0, "# latest", lifetime).Blocks).Text);

        latestRender.Complete();
        await WaitUntilAsync(() => Snapshot(completions).Length == 2, TimeSpan.FromSeconds(2));
        var latestCompletion = Snapshot(completions)[1];
        Assert.Equal("# latest", latestCompletion.Markdown);
        Assert.Equal("accepted", Assert.Single(coordinator.GetOrSchedule("msg", 0, "# latest", lifetime).Blocks).Text);
        Assert.True(coordinator.TryAcceptCompletion(latestCompletion));
        latestCompletion.Complete(true);
        Assert.Equal("latest", Assert.Single(coordinator.GetOrSchedule("msg", 0, "# latest", lifetime).Blocks).Text);
        Assert.Equal(["# accepted", "# superseded", "# latest"], renderer.StartedMarkdown);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task NotificationCompletionCanDelayTheLatestSuccessorWithoutPublishingStaleText()
    {
        using var renderer = new ControlledMarkdownRenderer();
        await using var lifetime = new OpenCodeControlPresentationLifetime(null, Avalonia.Threading.Dispatcher.CurrentDispatcher);
        OpenCodeStreamingMarkdownRenderCompletion? completion = null;
        var coordinator = new OpenCodeStreamingMarkdownRenderCoordinator(
            available => completion = available,
            renderer.Render);

        coordinator.GetOrSchedule("msg", 0, "# first", lifetime);
        var first = await renderer.WaitForStartAsync("# first");

        first.Complete();
        await WaitUntilAsync(() => completion is not null, TimeSpan.FromSeconds(2));
        coordinator.GetOrSchedule("msg", 0, "# final", lifetime);

        Assert.Equal(1, renderer.StartCount);
        var visiblePending = coordinator.GetOrSchedule("msg", 0, "# final", lifetime);
        Assert.Empty(visiblePending.Blocks);

        completion!.Complete(true);
        var final = await renderer.WaitForStartAsync("# final");

        Assert.Equal(2, renderer.StartCount);
        final.Complete();
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task AcceptedCompletionWaitsForExactPublicationBeforeStartingLatestSuccessor()
    {
        using var renderer = new ControlledMarkdownRenderer();
        var completions = new List<OpenCodeStreamingMarkdownRenderCompletion>();
        await using var lifetime = new OpenCodeControlPresentationLifetime(null, Avalonia.Threading.Dispatcher.CurrentDispatcher);
        var coordinator = new OpenCodeStreamingMarkdownRenderCoordinator(
            completion =>
            {
                lock (completions)
                {
                    completions.Add(completion);
                }
            },
            renderer.Render);

        coordinator.GetOrSchedule("msg", 0, "# accepted", lifetime);
        var acceptedRender = await renderer.WaitForStartAsync("# accepted");
        acceptedRender.Complete();
        await WaitUntilAsync(() => Snapshot(completions).Length == 1, TimeSpan.FromSeconds(2));
        var acceptedCompletion = Assert.Single(Snapshot(completions));
        Assert.True(coordinator.TryAcceptCompletion(acceptedCompletion));

        coordinator.GetOrSchedule("msg", 0, "# latest", lifetime);

        await coordinator.DrainAsync();
        Assert.Equal(["# accepted"], renderer.StartedMarkdown);
        Assert.Single(Snapshot(completions));

        acceptedCompletion.Complete(true);
        var latestRender = await renderer.WaitForStartAsync("# latest");

        Assert.Equal(2, renderer.StartCount);
        latestRender.Complete();
        await WaitUntilAsync(() => Snapshot(completions).Length == 2, TimeSpan.FromSeconds(2));
        var latestCompletion = Snapshot(completions)[1];
        Assert.False(coordinator.TryAcceptCompletion(acceptedCompletion));
        Assert.True(coordinator.TryAcceptCompletion(latestCompletion));
        latestCompletion.Complete(true);
        Assert.Equal("latest", Assert.Single(coordinator.GetOrSchedule("msg", 0, "# latest", lifetime).Blocks).Text);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task ClearDiscardsStaleInFlightResult()
    {
        using var renderer = new ControlledMarkdownRenderer();
        var completedMessages = new List<string>();
        await using var lifetime = new OpenCodeControlPresentationLifetime(null, Avalonia.Threading.Dispatcher.CurrentDispatcher);
        var coordinator = new OpenCodeStreamingMarkdownRenderCoordinator(
            completion =>
            {
                lock (completedMessages)
                {
                    completedMessages.Add(completion.MessageId);
                }

                completion.Complete(true);
            },
            renderer.Render);

        coordinator.GetOrSchedule("msg", 0, "# stale", lifetime);
        var stale = await renderer.WaitForStartAsync("# stale");

        var drain = coordinator.ClearAsync();
        Assert.False(drain.IsCompleted);
        stale.Complete();
        await drain;

        Assert.Empty(Snapshot(completedMessages));
        await using var freshLifetime = new OpenCodeControlPresentationLifetime(null, Avalonia.Threading.Dispatcher.CurrentDispatcher);
        var freshPending = coordinator.GetOrSchedule("msg", 0, "# fresh", freshLifetime);
        var fresh = await renderer.WaitForStartAsync("# fresh");

        Assert.Empty(freshPending.Blocks);
        Assert.Equal(2, renderer.StartCount);
        Assert.Equal(1, renderer.MaxConcurrentRenders);
        fresh.Complete();
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task ClearDiscardsStaleInFlightResultWhenSameKeyAndTextAreReused()
    {
        using var renderer = new ControlledMarkdownRenderer();
        var completedMessages = new List<string>();
        await using var lifetime = new OpenCodeControlPresentationLifetime(null, Avalonia.Threading.Dispatcher.CurrentDispatcher);
        var coordinator = new OpenCodeStreamingMarkdownRenderCoordinator(
            completion =>
            {
                lock (completedMessages)
                {
                    completedMessages.Add(completion.MessageId);
                }

                completion.Complete(true);
            },
            renderer.Render);

        coordinator.GetOrSchedule("msg", 0, "# same", lifetime);
        var stale = await renderer.WaitForStartAsync("# same", occurrence: 1);

        var drain = coordinator.ClearAsync();
        Assert.False(drain.IsCompleted);
        stale.Complete();
        await drain;
        await using var freshLifetime = new OpenCodeControlPresentationLifetime(null, Avalonia.Threading.Dispatcher.CurrentDispatcher);
        coordinator.GetOrSchedule("msg", 0, "# same", freshLifetime);
        var fresh = await renderer.WaitForStartAsync("# same", occurrence: 2);

        Assert.Empty(Snapshot(completedMessages));
        fresh.Complete();
        await WaitUntilAsync(
            () => Snapshot(completedMessages).SequenceEqual(["msg"]),
            TimeSpan.FromSeconds(5));
        Assert.Equal(["msg"], Snapshot(completedMessages));
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task RemoveAndRecreateSameKeyRejectsTheOldSlotIncarnation()
    {
        using var renderer = new ControlledMarkdownRenderer();
        var completions = new List<OpenCodeStreamingMarkdownRenderCompletion>();
        var coordinator = new OpenCodeStreamingMarkdownRenderCoordinator(
            completion =>
            {
                lock (completions)
                {
                    completions.Add(completion);
                }

                completion.Complete(true);
            },
            renderer.Render);
        await using var oldLifetime = new OpenCodeControlPresentationLifetime(null, Avalonia.Threading.Dispatcher.CurrentDispatcher);
        await using var freshLifetime = new OpenCodeControlPresentationLifetime(null, Avalonia.Threading.Dispatcher.CurrentDispatcher);

        coordinator.GetOrSchedule("msg", 0, "# same", oldLifetime);
        var old = await renderer.WaitForStartAsync("# same", occurrence: 1);
        var oldDrain = coordinator.RemoveAsync("msg");
        coordinator.GetOrSchedule("msg", 0, "# same", freshLifetime);
        var fresh = await renderer.WaitForStartAsync("# same", occurrence: 2);

        old.Complete();
        await oldDrain;
        Assert.Empty(Snapshot(completions));

        fresh.Complete();
        await WaitUntilAsync(() => Snapshot(completions).Length == 1, TimeSpan.FromSeconds(2));

        var completion = Assert.Single(Snapshot(completions));
        Assert.Same(freshLifetime, completion.Lifetime);
        Assert.True(coordinator.TryAcceptCompletion(completion));
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task PendingPublicationSurvivesTrimPressureThenReturnsToNormalEviction()
    {
        OpenCodeStreamingMarkdownRenderCompletion? protectedCompletion = null;
        var completedCount = 0;
        await using var lifetime = new OpenCodeControlPresentationLifetime(null, Avalonia.Threading.Dispatcher.CurrentDispatcher);
        OpenCodeStreamingMarkdownRenderCoordinator? coordinator = null;
        coordinator = new OpenCodeStreamingMarkdownRenderCoordinator(
            completion =>
            {
                if (string.Equals(completion.MessageId, "protected", StringComparison.Ordinal))
                {
                    protectedCompletion = completion;
                    return;
                }

                Assert.True(coordinator!.TryAcceptCompletion(completion));
                Interlocked.Increment(ref completedCount);
                completion.Complete(true);
            });
        coordinator.GetOrSchedule("protected", 0, "# protected", lifetime);
        await WaitUntilAsync(() => protectedCompletion is not null, TimeSpan.FromSeconds(2));

        for (var index = 0; index < 80; index++)
        {
            coordinator.GetOrSchedule($"pressure-a-{index}", 0, $"# pressure {index}", lifetime);
        }

        await WaitUntilAsync(() => Volatile.Read(ref completedCount) == 80, TimeSpan.FromSeconds(5));
        var firstProtectedCompletion = protectedCompletion!;
        Assert.True(coordinator.TryAcceptCompletion(firstProtectedCompletion));
        firstProtectedCompletion.Complete(true);
        var protectedResult = coordinator.GetOrSchedule("protected", 0, "# protected", lifetime);
        Assert.Equal("protected", Assert.Single(protectedResult.Blocks).Text);

        for (var index = 0; index < 80; index++)
        {
            coordinator.GetOrSchedule($"pressure-b-{index}", 0, $"# later {index}", lifetime);
        }

        await WaitUntilAsync(() => Volatile.Read(ref completedCount) == 160, TimeSpan.FromSeconds(5));
        var evictedPending = coordinator.GetOrSchedule("protected", 0, "# protected", lifetime);
        Assert.Empty(evictedPending.Blocks);
        await WaitUntilAsync(
            () => protectedCompletion is not null && !ReferenceEquals(protectedCompletion, firstProtectedCompletion),
            TimeSpan.FromSeconds(2));
        Assert.True(coordinator.TryAcceptCompletion(protectedCompletion!));
        protectedCompletion!.Complete(true);
        var rematerialized = coordinator.GetOrSchedule("protected", 0, "# protected", lifetime);
        Assert.Equal("protected", Assert.Single(rematerialized.Blocks).Text);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task SameMessageDistinctBlockOrdinalsRetainIndependentRenderIdentity()
    {
        using var renderer = new ControlledMarkdownRenderer();
        var completions = new List<OpenCodeStreamingMarkdownRenderCompletion>();
        await using var lifetime = new OpenCodeControlPresentationLifetime(null, Avalonia.Threading.Dispatcher.CurrentDispatcher);
        var coordinator = new OpenCodeStreamingMarkdownRenderCoordinator(
            completion =>
            {
                lock (completions)
                {
                    completions.Add(completion);
                }

                completion.Complete(true);
            },
            renderer.Render);

        coordinator.GetOrSchedule("msg", 0, "# first block", lifetime);
        coordinator.GetOrSchedule("msg", 1, "# second block", lifetime);
        var first = await renderer.WaitForStartAsync("# first block");
        var second = await renderer.WaitForStartAsync("# second block");
        first.Complete();
        second.Complete();
        await WaitUntilAsync(() => Snapshot(completions).Length == 2, TimeSpan.FromSeconds(2));

        var published = Snapshot(completions).OrderBy(static completion => completion.BlockOrdinal).ToArray();
        Assert.Equal([0, 1], published.Select(static completion => completion.BlockOrdinal).ToArray());
        Assert.Equal(["# first block", "# second block"], published.Select(static completion => completion.Markdown).ToArray());
        Assert.All(published, completion => Assert.True(coordinator.TryAcceptCompletion(completion)));
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task RendererFailurePublishesExactPlainFallbackAndDoesNotLoseLatestRequest()
    {
        var completions = new List<OpenCodeStreamingMarkdownRenderCompletion>();
        await using var lifetime = new OpenCodeControlPresentationLifetime(null, Avalonia.Threading.Dispatcher.CurrentDispatcher);
        var coordinator = new OpenCodeStreamingMarkdownRenderCoordinator(
            completion =>
            {
                lock (completions)
                {
                    completions.Add(completion);
                }

                completion.Complete(true);
            },
            markdown => throw new InvalidOperationException(markdown));

        coordinator.GetOrSchedule("msg", 0, "# latest", lifetime);
        await WaitUntilAsync(() => Snapshot(completions).Length == 1, TimeSpan.FromSeconds(2));

        var completion = Assert.Single(Snapshot(completions));
        Assert.True(coordinator.TryAcceptCompletion(completion));
        var result = coordinator.GetOrSchedule("msg", 0, "# latest", lifetime);
        Assert.Equal("# latest", Assert.Single(result.Blocks).Text);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task OversizeStreamingMarkdownKeepsExactTruncatedPlainFallbackWithoutStartingRenderer()
    {
        var rendererCalls = 0;
        await using var lifetime = new OpenCodeControlPresentationLifetime(null, Avalonia.Threading.Dispatcher.CurrentDispatcher);
        var coordinator = new OpenCodeStreamingMarkdownRenderCoordinator(
            completion => completion.Complete(true),
            markdown =>
            {
                rendererCalls++;
                return OpenCodeMarkdownRenderer.Render(markdown);
            });
        var markdown = "#" + new string('x', 1_000_000);

        var result = coordinator.GetOrSchedule("msg", 0, markdown, lifetime);

        Assert.Equal(1_000_000, Assert.Single(result.Blocks).Text.Length);
        Assert.Equal(markdown[..1_000_000], Assert.Single(result.Blocks).Text);
        Assert.Equal(0, rendererCalls);
    }

    private static OpenCodeMessageRenderState InvokeGetOrCreateRenderState(
        OpenCodeControlViewModel viewModel,
        OpenCodeMessage message,
        OpenCodeMessageRenderOptions options,
        bool useStreamingMarkdown)
    {
        var method = typeof(OpenCodeControlViewModel).GetMethod("GetOrCreateRenderState", BindingFlags.Instance | BindingFlags.NonPublic)
                     ?? throw new MissingMethodException(nameof(OpenCodeControlViewModel), "GetOrCreateRenderState");
        return (OpenCodeMessageRenderState)method.Invoke(viewModel, [message, options, false, useStreamingMarkdown,
            OpenCodeMessageRenderState.ComputeFingerprint(message, options, false, useStreamingMarkdown)])!;
    }

    [Fact]
    public async Task ColdMarkdownDoesNotInheritLiveStreamingTruncationLimit()
    {
        var completed = new TaskCompletionSource<OpenCodeStreamingMarkdownRenderCompletion>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var lifetime = new OpenCodeControlPresentationLifetime(null, Avalonia.Threading.Dispatcher.CurrentDispatcher);
        var coordinator = new OpenCodeStreamingMarkdownRenderCoordinator(completion => completed.TrySetResult(completion),
            OpenCodeMarkdownRenderer.CreatePlainStreamingFallback);
        var markdown = new string('x', 1_000_001);
        Assert.Empty(coordinator.GetOrSchedule("cold", 0, markdown, lifetime, limitStreamingContent: false).Blocks);
        var completion = await completed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(markdown, Assert.Single(completion.Result.Blocks).Text);
        Assert.True(coordinator.TryAcceptCompletion(completion));
        completion.Complete(true);
        await coordinator.ClearAsync();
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

    private sealed class ControlledMarkdownRenderer : IDisposable
    {
        private readonly object _gate = new();
        private readonly List<RenderCall> _calls = new();
        private int _activeRenders;
        private bool _disposed;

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
                if (_disposed)
                {
                    call.Dispose();
                    throw new ObjectDisposedException(nameof(ControlledMarkdownRenderer));
                }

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

        public void Dispose()
        {
            RenderCall[] calls;
            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                calls = _calls.ToArray();
            }

            foreach (var call in calls)
            {
                call.Complete();
            }

            WaitForActiveRenderCountAsync(0).GetAwaiter().GetResult();
            foreach (var call in calls)
            {
                call.Dispose();
            }
        }
    }

    private sealed class RenderCall : IDisposable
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

        public void Dispose() => _complete.Dispose();
    }
}
