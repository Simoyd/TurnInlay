using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Interactivity;
using Avalonia.Controls.Documents;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System.Collections;
using System.Runtime.CompilerServices;
using TurnInlay.Core;

namespace TurnInlay.Controls.Tests;

public sealed partial class AgentSessionViewTests
{
    [Fact]
    public async Task TranscriptDecorationsAreNotSharedBetweenControlOwners()
    {
        await _session.Dispatch(async () =>
        {
            var island = Assert.Single(TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(
                TurnInlayMarkdownRenderer.Render("[link](https://example.test) ~~removed~~").Bind("fixture")));
            var first = new SelectableRichProseText { Blocks = island.RichProseBlocks };
            var second = new SelectableRichProseText { Blocks = island.RichProseBlocks };
            var firstDecorations = first.Inlines!.OfType<Run>().SelectMany(run => run.TextDecorations ?? []).ToArray();
            var secondDecorations = second.Inlines!.OfType<Run>().SelectMany(run => run.TextDecorations ?? []).ToArray();
            Assert.Equal(2, firstDecorations.Length);
            Assert.Equal(firstDecorations.Select(item => item.Location), secondDecorations.Select(item => item.Location));
            Assert.All(firstDecorations, decoration => Assert.DoesNotContain(secondDecorations, other => ReferenceEquals(decoration, other)));
            var firstControl = new AgentSessionView();
            var secondControl = new AgentSessionView();
            var firstLabel = Assert.IsType<TextBlock>(firstControl.FindControl<Button>("ClearSessionErrorButton")!.Content);
            var secondLabel = Assert.IsType<TextBlock>(secondControl.FindControl<Button>("ClearSessionErrorButton")!.Content);
            Assert.NotSame(firstLabel.TextDecorations![0], secondLabel.TextDecorations![0]);
            await firstControl.ResetAsync(); await secondControl.ResetAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CollapsedWorkingDoesNotMaterializeChildrenOrRequestMarkdown()
    {
        await _session.Dispatch(async () =>
        {
            var parses = 0;
            var session = FakeSession.CreateRich();
            session.Capabilities = session.Capabilities with { SupportsMarkdown = true };
            var prompt = WorkingRow("prompt", TurnInlayMessageRole.User);
            var children = Enumerable.Range(0, 20).Select(index => WorkingRow($"hidden-{index}", kind: TurnInlayTranscriptSemanticRowKind.Working))
                .Select(row => row with { Message = row.Message with { Parts = [new TurnInlayTextMessagePart("# " + row.StableId, TurnInlayTextFormat.Markdown)] } }).ToArray();
            var final = WorkingRow("final", kind: TurnInlayTranscriptSemanticRowKind.Final);
            TurnInlayTranscriptSemanticRow[] rows = [prompt, .. children, final];
            session.Messages = rows.Select(row => row.Message).ToArray();
            session.TranscriptBaseline = new([]) { CurrentRows = rows };
            var control = new AgentSessionView(text => { Interlocked.Increment(ref parses); return TurnInlayMarkdownRenderer.Render(text); }) { Session = session };
            var window = new Window { Width = 760, Height = 700, Content = control };
            try
            {
                window.Show(); await WaitForTranscriptAsync(control);
                var vm = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
                var working = vm.Messages[1].Blocks.Single().Working!;
                Assert.False(working.IsExpanded);
                Assert.Empty(working.Messages);
                Assert.Equal(0, parses);
                Assert.DoesNotContain(window.GetVisualDescendants().OfType<Control>(), item =>
                    item.DataContext is TurnInlayMessageViewItem message && message.Id.StartsWith("hidden-", StringComparison.Ordinal));
                var toggle = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "WorkingDetailToggleButton" && button.IsEffectivelyVisible);
                toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await WaitForLayoutAsync(4);
                await vm.DrainRenderOperationsAsync();
                await WaitForLayoutAsync(2);
                Assert.Equal(20, working.Messages.Count);
                Assert.Equal(20, parses);
                var retired = CaptureWorkingChildReferences(working, window);
                toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await WaitForLayoutAsync(3);
                Assert.Empty(working.Messages);
                Assert.DoesNotContain(window.GetVisualDescendants().OfType<Control>(), item =>
                    item.DataContext is TurnInlayMessageViewItem message && message.Id.StartsWith("hidden-", StringComparison.Ordinal));
                PublishHeadlessInputState();
                await WaitForLayoutAsync(2);
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                Assert.All(retired, reference => Assert.False(reference.IsAlive));
                GC.KeepAlive(control);
            }
            finally { window.Close(); await control.ResetAsync(); await session.DisposeAsync(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WarmTabSwitchesReleaseVisualsWithoutReparsingOrGrowingOwnerMaps()
    {
        await _session.Dispatch(async () =>
        {
            var parses = 0;
            var session = FakeSession.CreateMarkdownMessage();
            session.UpdateTailMarkdownText("# Warm content");
            var control = new AgentSessionView(text => { Interlocked.Increment(ref parses); return TurnInlayMarkdownRenderer.Render(text); }) { Session = session };
            var window = new Window { Width = 760, Height = 700, Content = control };
            try
            {
                window.Show(); await WaitForLayoutAsync(4);
                var vm = (AgentSessionViewViewModel)control.DataContext!;
                await vm.DrainRenderOperationsAsync(); await WaitForLayoutAsync(3);
                Assert.Equal(1, parses);
                var retired = new List<WeakReference>();
                for (var i = 0; i < 12; i++)
                {
                    retired.Add(CaptureMaterializedText(window));
                    window.Content = null;
                    await control.DrainPresentationAsync();
                    Assert.Empty(vm.Messages);
                    Assert.Empty(control.FindControl<ItemsRepeater>("TranscriptItems")!.Children);
                    Assert.Empty(ReadNonPublicField<IDictionary>(vm, "_messagesById"));
                    window.Content = control;
                    await WaitUntilAsync(() => vm.Messages.Count == 1 && vm.Messages[0].TextBlocks.Count > 0, TimeSpan.FromSeconds(2));
                    await WaitForLayoutAsync(2);
                    Assert.Equal(1, parses);
                    Assert.Single(ReadNonPublicField<IDictionary>(vm, "_markdownRenderCache"));
                }
                await WaitForInitialTranscriptFollowAsync();
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                Assert.All(retired, reference => Assert.False(reference.IsAlive));
                await control.ResetAsync();
                Assert.Empty(ReadNonPublicField<IDictionary>(vm, "_markdownRenderCache"));
                Assert.Empty(ReadNonPublicField<IDictionary>(vm, "_messageRenderCache"));
                Assert.Empty(ReadNonPublicField<IDictionary>(vm, "_messagesById"));
                GC.KeepAlive(control);
            }
            finally { window.Close(); await control.ResetAsync(); await session.DisposeAsync(); }
            return true;
        }, CancellationToken.None);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CaptureMaterializedText(Window window) =>
        new(window.GetVisualDescendants().OfType<SelectableTextBlock>().First(block => block.IsEffectivelyVisible));

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference[] CaptureWorkingChildReferences(TurnInlayWorkingSpanViewItem working, Window window) =>
        [new(working.Messages[0]), new(window.GetVisualDescendants().OfType<Grid>().First(grid =>
            grid.Name == "TranscriptMessageGroup" && grid.DataContext is TurnInlayMessageViewItem { Id: "hidden-0" }))];

    [Fact]
    public async Task DeferredTemplateReleasesItsBodyAndHasNoSourceSubscriptionAfterCollapse()
    {
        await _session.Dispatch(async () =>
        {
            var builds = 0;
            var source = new TurnInlayMessageViewItem("fixture");
            var deferred = new DeferredTranscriptContent
            {
                DataContext = source,
                BodyTemplate = new FuncDataTemplate(typeof(TurnInlayMessageViewItem), (_, _) => { builds++; return new Border { Child = new TextBlock { Text = "body" } }; }),
            };
            Assert.Null(deferred.Child);
            Assert.Equal(0, builds);
            var references = new List<WeakReference>();
            for (var index = 0; index < 20; index++) references.Add(OpenThenCloseDeferred(deferred));
            Assert.Equal(20, builds);
            Assert.Null(deferred.Child);
            await WaitForLayoutAsync(2);
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            Assert.All(references, reference => Assert.False(reference.IsAlive));
            GC.KeepAlive(deferred); GC.KeepAlive(source);
            return true;
        }, CancellationToken.None);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference OpenThenCloseDeferred(DeferredTranscriptContent deferred)
    {
        deferred.IsContentEnabled = true;
        var reference = new WeakReference(deferred.Child!);
        deferred.IsContentEnabled = false;
        return reference;
    }

    [Fact]
    public async Task ClosedWorkingSourceRemovalEvictsOnlyItsMarkdownOwner()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateRich();
            session.Capabilities = session.Capabilities with { SupportsMarkdown = true };
            var prompt = WorkingRow("prompt", TurnInlayMessageRole.User);
            var work = WorkingRow("work", kind: TurnInlayTranscriptSemanticRowKind.Working);
            work = work with { Message = work.Message with { Parts = [new TurnInlayTextMessagePart("# Retired body", TurnInlayTextFormat.Markdown)] } };
            var final = WorkingRow("final", kind: TurnInlayTranscriptSemanticRowKind.Final);
            final = final with { Message = final.Message with { Parts = [new TurnInlayTextMessagePart("# Current body", TurnInlayTextFormat.Markdown)] } };
            session.Messages = [prompt.Message, work.Message, final.Message];
            session.TranscriptBaseline = new([]) { CurrentRows = [prompt, work, final] };
            var control = new AgentSessionView { Session = session };
            var window = new Window { Width = 760, Height = 700, Content = control };
            try
            {
                window.Show(); await WaitForTranscriptAsync(control);
                var vm = (AgentSessionViewViewModel)control.DataContext!;
                var working = vm.Messages[1].Blocks.Single().Working!;
                vm.SetTranscriptDetailExpansion(working, true);
                await WaitForLayoutAsync(3); await vm.DrainRenderOperationsAsync(); await WaitForLayoutAsync(2);
                var cache = ReadNonPublicField<IDictionary>(vm, "_markdownRenderCache");
                Assert.True(cache.Contains("# Retired body")); Assert.True(cache.Contains("# Current body"));
                vm.SetTranscriptDetailExpansion(working, false);
                session.Messages = [prompt.Message, final.Message];
                session.TranscriptBaseline = new([]) { CurrentRows = [prompt, final] };
                session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
                await WaitForTranscriptAsync(control);
                Assert.False(cache.Contains("# Retired body"));
                Assert.True(cache.Contains("# Current body"));
            }
            finally { window.Close(); await control.ResetAsync(); await session.DisposeAsync(); }
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SuspendAfterParsingBeforePublicationReconstructsExactContent(bool nested)
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateRich();
            session.Capabilities = session.Capabilities with { SupportsMarkdown = true };
            var prompt = WorkingRow("prompt", TurnInlayMessageRole.User);
            var markdown = WorkingRow("markdown", kind: TurnInlayTranscriptSemanticRowKind.Working);
            markdown = markdown with { Message = markdown.Message with { Parts = [new TurnInlayTextMessagePart("# Exact content", TurnInlayTextFormat.Markdown)] } };
            var final = WorkingRow("final", kind: TurnInlayTranscriptSemanticRowKind.Final);
            session.Messages = nested ? [prompt.Message, markdown.Message, final.Message] : [markdown.Message];
            session.TranscriptBaseline = new([]) { CurrentRows = nested ? [prompt, markdown, final] : [markdown] };
            var vm = new AgentSessionViewViewModel();
            await using var oldLifetime = new AgentSessionViewPresentationLifetime(session, Dispatcher.CurrentDispatcher);
            await using var freshLifetime = new AgentSessionViewPresentationLifetime(session, Dispatcher.CurrentDispatcher);
            var commitEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseCommit = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var holdCommit = true;
            vm.CommitTranscriptPresentationAsync = async (_, _, expose, token) =>
            {
                if (holdCommit && await Dispatcher.UIThread.InvokeAsync(() => vm.GetMessage("markdown") is not null, DispatcherPriority.Background))
                {
                    commitEntered.TrySetResult();
                    await releaseCommit.Task.WaitAsync(token);
                }
                await Dispatcher.UIThread.InvokeAsync(expose, DispatcherPriority.Background);
            };
            void Sync(AgentSessionViewPresentationLifetime lifetime) => vm.SyncFromSession(session, AgentSessionViewSyncScope.All,
                true, lifetime, session.CaptureTranscriptInput(), [], TurnInlayFeatureToggles.Default, false, true, true, false, null);
            try
            {
                Sync(oldLifetime);
                if (nested)
                {
                    await vm.DrainRenderOperationsAsync();
                    vm.SetTranscriptDetailExpansion(vm.Messages[1].Blocks.Single().Working!, true);
                }
                await commitEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));
                Assert.True(vm.GetMessage("markdown")!.IsPresentationPreparing);
                await oldLifetime.RetireAsync();
                await vm.SuspendRenderOperationsAsync();
                holdCommit = false;
                Sync(freshLifetime);
                await vm.DrainRenderOperationsAsync();
                Assert.Equal("Exact content", Assert.Single(vm.GetMessage("markdown")!.TextBlocks).Text);
                Assert.False(vm.GetMessage("markdown")!.IsPresentationPreparing);
            }
            finally { releaseCommit.TrySetResult(); await vm.DetachAndRetireAllRenderStatesAsync(); await session.DisposeAsync(); }
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData("current", false, false)]
    [InlineData("current", true, false)]
    [InlineData("working", false, false)]
    [InlineData("working", true, false)]
    [InlineData("history", false, false)]
    [InlineData("history", true, false)]
    [InlineData("current", false, true)]
    [InlineData("current", true, true)]
    [InlineData("working", false, true)]
    [InlineData("working", true, true)]
    [InlineData("history", false, true)]
    [InlineData("history", true, true)]
    public async Task UnpublishedPreparationRetirementReleasesSourcesAndCachesWithoutReset(string scope, bool physical, bool hidden)
    {
        await _session.Dispatch(async () =>
        {
            using var release = new ManualResetEventSlim();
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var session = FakeSession.CreateReady();
            session.Capabilities = session.Capabilities with { SupportsMarkdown = true, SupportsCompactionRecall = true };
            var retired = PopulateUnpublishedRetirementFixture(session, scope);
            var control = new AgentSessionView(text =>
            {
                started.TrySetResult();
                release.Wait();
                return TurnInlayMarkdownRenderer.Render(text);
            }) { Session = session };
            await using var mount = MountControlForPresentation(control, session);
            var vm = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
            try
            {
                if (scope == "history")
                {
                    await WaitForTranscriptAsync(control);
                    var summary = Assert.Single(vm.Messages).Blocks.Single().CompactionSummary!;
                    InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick",
                        new Button { CommandParameter = summary }, new RoutedEventArgs(Button.ClickEvent));
                }
                await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
                if (scope != "history") Assert.Empty(vm.Messages);
                Assert.Null(vm.GetMessage("unpublished-source"));

                if (hidden) control.IsVisible = false;
                if (physical) session.PhysicallyRetiredTranscriptOwnerIds = new HashSet<string>(StringComparer.Ordinal)
                    { "unpublished-source", "unpublished-prompt", "unpublished-final", "unpublished-marker" };
                session.Messages = [];
                session.TranscriptBaseline = TurnInlayTranscriptBaseline.Empty;
                session.CompactionRegionResult = null;
                if (scope == "history") await session.SelectCompactionRegionAsync(null);
                session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
                await WaitForLayoutAsync(2);
                release.Set();
                if (hidden)
                {
                    await control.DrainPresentationAsync();
                    control.IsVisible = true;
                }
                await WaitForTranscriptAsync(control);
                PublishHeadlessInputState();
                await WaitForLayoutAsync(2);
                Assert.Empty(ReadNonPublicField<IDictionary>(vm, "_messageRenderCache"));
                Assert.Empty(ReadNonPublicField<IDictionary>(vm, "_messageRenderCacheNodes"));
                Assert.Empty(ReadNonPublicField<IEnumerable>(vm, "_messageRenderCacheLru"));
                Assert.Empty(ReadNonPublicField<IDictionary>(vm, "_markdownRenderCache"));
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                Assert.All(retired, reference => Assert.False(reference.IsAlive));
                GC.KeepAlive(control); GC.KeepAlive(session);
            }
            finally { release.Set(); await vm.DrainRenderOperationsAsync(); }
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RetiredPreparationCannotReadmitMarkdownCacheOwnershipAfterAnEarlierBlockSettles(bool cacheHit)
    {
        await _session.Dispatch(async () =>
        {
            const string shared = "# Shared accepted content";
            using var release = new ManualResetEventSlim();
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var parses = 0;
            var session = FakeSession.CreateReady();
            session.Capabilities = session.Capabilities with { SupportsMarkdown = true };
            TurnInlayMessage Message(string id, string text) => CreateTestMessage(id, TurnInlayMessageRole.Assistant,
                [new TurnInlayTextMessagePart(text, TurnInlayTextFormat.Markdown)]);
            session.Messages = [Message("accepted-owner", shared)];
            var control = new AgentSessionView(text =>
            {
                Interlocked.Increment(ref parses);
                if (text == "# Held middle") { started.TrySetResult(); release.Wait(); }
                return TurnInlayMarkdownRenderer.Render(text);
            }) { Session = session };
            await using var mount = MountControlForPresentation(control, session);
            var vm = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
            try
            {
                await WaitForTranscriptAsync(control);
                var retired = PopulatePendingMarkdownRetirementFixture(session, cacheHit);
                session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
                await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
                session.Messages = session.Messages.Where(message => message.Id != "retired-cache-owner").ToArray();
                session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
                await WaitForLayoutAsync(2);
                release.Set();
                await WaitForTranscriptAsync(control);
                Assert.Equal(2, parses);
                var cache = ReadNonPublicField<Dictionary<string, TurnInlayMarkdownRenderCacheEntry>>(vm, "_markdownRenderCache");
                Assert.DoesNotContain("retired-cache-owner", cache[shared].Owners);
                Assert.Contains("accepted-owner", cache[shared].Owners);
                PublishHeadlessInputState();
                await WaitForLayoutAsync(2);
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                Assert.All(retired, reference => Assert.False(reference.IsAlive));
                session.Messages = session.Messages.Where(message => message.Id != "accepted-owner").ToArray();
                session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
                await WaitForTranscriptAsync(control);
                Assert.False(cache.ContainsKey(shared));
                Assert.True(cache.ContainsKey("# Held middle"));
                GC.KeepAlive(control); GC.KeepAlive(session);
            }
            finally { release.Set(); await vm.DrainRenderOperationsAsync(); }
            return true;
        }, CancellationToken.None);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference[] PopulatePendingMarkdownRetirementFixture(FakeSession session, bool cacheHit)
    {
        var text = cacheHit ? "# Shared accepted content" : "# Uncached retired content " + new string('z', 2_000);
        var source = CreateTestMessage("retired-cache-owner", TurnInlayMessageRole.Assistant,
            [new TurnInlayTextMessagePart(text, TurnInlayTextFormat.Markdown)]);
        session.Messages = [session.Messages[0], CreateTestMessage("held-middle", TurnInlayMessageRole.Assistant,
            [new TurnInlayTextMessagePart("# Held middle", TurnInlayTextFormat.Markdown)]), source];
        return cacheHit ? [new(source)] : [new(source), new(text)];
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference[] PopulateUnpublishedRetirementFixture(FakeSession session, string scope)
    {
        var text = "# Unpublished source " + new string('x', 2_000);
        var source = WorkingRow("unpublished-source", kind: TurnInlayTranscriptSemanticRowKind.Working);
        source = source with { Message = source.Message with { Parts = [new TurnInlayTextMessagePart(text, TurnInlayTextFormat.Markdown)] } };
        if (scope == "history")
        {
            var descriptor = CreateCompactionRegionDescriptor(source.StableId, "unpublished-marker", 1, 1, source.StableId, "Retained scope");
            session.Messages = [];
            session.TranscriptBaseline = new([descriptor]);
            session.CompactionRegionResult = new(descriptor, TurnInlayCompactionRegionBodyStatus.Complete, [source.Message])
                { Rows = [source with { Kind = TurnInlayTranscriptSemanticRowKind.Ordinary }] };
        }
        else if (scope == "working")
        {
            var prompt = WorkingRow("unpublished-prompt", TurnInlayMessageRole.User);
            var final = WorkingRow("unpublished-final", kind: TurnInlayTranscriptSemanticRowKind.Final);
            final = final with { Message = final.Message with { Parts = [new TurnInlayTextMessagePart("# Held final", TurnInlayTextFormat.Markdown)] } };
            session.Messages = [prompt.Message, source.Message, final.Message];
            session.TranscriptBaseline = new([]) { CurrentRows = [prompt, source, final] };
        }
        else
        {
            session.Messages = [source.Message];
            session.TranscriptBaseline = new([]) { CurrentRows = [source] };
        }
        return [new(source.Message), new(text)];
    }

    [Fact]
    public async Task HiddenSourceRetirementReleasesCachedWorkingBodyWithoutReset()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateRich();
            var control = new AgentSessionView { Session = session };
            var window = new Window { Width = 760, Height = 700, Content = control };
            try
            {
                window.Show(); await WaitForTranscriptAsync(control);
                var retired = await PopulateHideAndRemoveWorkingAsync(session, control);
                PublishHeadlessInputState();
                await WaitForLayoutAsync(2);
                var vm = (AgentSessionViewViewModel)control.DataContext!;
                Assert.Empty(ReadNonPublicField<IDictionary>(vm, "_messageRenderCache"));
                Assert.Empty(ReadNonPublicField<IDictionary>(vm, "_messageRenderCacheNodes"));
                Assert.Empty(ReadNonPublicField<IEnumerable>(vm, "_messageRenderCacheLru"));
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                Assert.All(retired, reference => Assert.False(reference.IsAlive));
                GC.KeepAlive(control); GC.KeepAlive(session);
            }
            finally { window.Close(); await control.ResetAsync(); await session.DisposeAsync(); }
            return true;
        }, CancellationToken.None);
    }

    private static async Task<WeakReference[]> PopulateHideAndRemoveWorkingAsync(FakeSession session, AgentSessionView control)
    {
        var source = PopulateWorkingRetirementFixture(session);
        session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
        await WaitForTranscriptAsync(control);
        var group = CaptureClosedWorkingReference((AgentSessionViewViewModel)control.DataContext!);
        control.IsVisible = false;
        await control.DrainPresentationAsync();
        session.Messages = [];
        session.TranscriptBaseline = TurnInlayTranscriptBaseline.Empty;
        session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
        control.IsVisible = true;
        await WaitForTranscriptAsync(control);
        return [source, group];
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference PopulateWorkingRetirementFixture(FakeSession session)
    {
        var prompt = WorkingRow("retired-prompt", TurnInlayMessageRole.User);
        var work = WorkingRow("retired-work", kind: TurnInlayTranscriptSemanticRowKind.Working);
        var final = WorkingRow("retired-final", kind: TurnInlayTranscriptSemanticRowKind.Final);
        session.Messages = [prompt.Message, work.Message, final.Message];
        session.TranscriptBaseline = new([]) { CurrentRows = [prompt, work, final] };
        return new(work.Message);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CaptureClosedWorkingReference(AgentSessionViewViewModel vm)
    {
        var working = vm.Messages[1].Blocks.Single().Working!;
        Assert.Empty(working.Messages);
        return new(working);
    }

}
