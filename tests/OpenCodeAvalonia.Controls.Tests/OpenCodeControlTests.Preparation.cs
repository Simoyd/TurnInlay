using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls.Tests;

public sealed partial class OpenCodeControlTests
{
    [Theory]
    [InlineData(false, 900)]
    [InlineData(true, 900)]
    [InlineData(false, 360)]
    [InlineData(true, 360)]
    public async Task DisclosureFirstExposureUsesPreparedLayoutAndClickedHeaderAnchor(bool historical, int width)
    {
        await _session.Dispatch(async () =>
        {
            var renderer = new ControlledControlMarkdownRenderer();
            var session = FakeSession.CreateReady();
            session.Capabilities = session.Capabilities with { SupportsMarkdown = true, SupportsCompactionRecall = true };
            var markdown = "# Prepared disclosure\n\n" + string.Join("\n\n", Enumerable.Repeat("Complete body content with a [source link](https://example.test).", 30));
            var body = WorkingRow("detail-body", kind: OpenCodeTranscriptSemanticRowKind.Working);
            body = body with { Message = body.Message with { Parts = [new OpenCodeTextMessagePart(markdown, OpenCodeTextFormat.Markdown)] } };
            var rows = Enumerable.Range(0, 30).Select(index => WorkingRow("earlier-" + index, OpenCodeMessageRole.User)).ToList();
            var descriptor = CreateCompactionRegionDescriptor(body.StableId, "detail-marker", 1, 1, "detail-summary", "Earlier scope");
            if (historical)
                session.CompactionRegionResult = new(descriptor, OpenCodeCompactionRegionBodyStatus.Complete, [body.Message])
                { Rows = [body with { Kind = OpenCodeTranscriptSemanticRowKind.Ordinary }] };
            else rows.AddRange([WorkingRow("detail-prompt", OpenCodeMessageRole.User), body, WorkingRow("detail-final", kind: OpenCodeTranscriptSemanticRowKind.Final)]);
            session.Messages = rows.Select(row => row.Message).ToArray();
            session.TranscriptBaseline = new(historical ? [descriptor] : []) { CurrentRows = rows };
            var control = new OpenCodeControl(renderer.Render) { Session = session, Width = width };
            await using var mount = MountControlForPresentation(control, session);
            try
            {
                await WaitForTranscriptAsync(control);
                var scroll = GetTranscriptScrollViewer(control);
                if (historical) await UserScrollToAsync(control, scroll, 0, settle: true);
                var toggle = control.GetVisualDescendants().OfType<Button>().Single(button => button.Name ==
                    (historical ? "CompactionSummaryToggleButton" : "WorkingDetailToggleButton"));
                var region = control.GetVisualDescendants().OfType<ItemsControl>().Single(items => items.Name ==
                    (historical ? "CompactionSummaryMessages" : "WorkingTranscriptDetailRegion")
                    && items.DataContext is OpenCodeTranscriptBlockViewItem block
                    && (ReferenceEquals(block.Working, toggle.CommandParameter) || ReferenceEquals(block.CompactionSummary, toggle.CommandParameter)));
                var gate = region.GetVisualAncestors().OfType<TranscriptPresentationGate>().First();
                var before = toggle.TranslatePoint(default, scroll)!.Value.Y;
                double? firstExposed = null;
                gate.PropertyChanged += (_, args) =>
                {
                    if (args.Property == TranscriptPresentationGate.IsCommittedProperty && gate.IsCommitted)
                        firstExposed ??= toggle.TranslatePoint(default, scroll)!.Value.Y;
                };
                toggle.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                var held = await renderer.WaitForStartAsync(markdown);
                Assert.False(gate.IsCommitted);
                PublishHeadlessInputState();
                held.Complete();
                await WaitForTranscriptAsync(control);
                Assert.NotNull(firstExposed);
                Assert.InRange(Math.Abs(firstExposed.Value - before), 0, 8);
                var vm = Assert.IsType<OpenCodeControlViewModel>(control.DataContext);
                Assert.Equal("Prepared disclosure", vm.GetMessage("detail-body")!.TextBlocks[0].Text);
                Assert.Single(vm.GetMessage("detail-body")!.Blocks);
                Assert.Equal(1, renderer.StartCount);
            }
            finally { await renderer.ReleaseAllAndDrainAsync(); }
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WarmRemountFirstExposureRestoresReaderAnchorAtActualWidthWithoutStealingNewFocus(bool changeWidth)
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateVariableHeightTranscript(80);
            var control = new OpenCodeControl { Session = session };
            var external = new Button { Content = "Other pane action" };
            var host = new DockPanel();
            DockPanel.SetDock(external, Dock.Bottom);
            host.Children.Add(external);
            host.Children.Add(control);
            await using var mount = MountControlForPresentation(control, host, session);
            await WaitForTranscriptAsync(control);
            var scroll = GetTranscriptScrollViewer(control);
            await UserScrollToAsync(control, scroll, ReadScrollState(scroll).BottomY * 0.4, settle: true);
            var anchor = GetCenterVisibleMessageAnchor(control, scroll);
            Assert.NotNull(anchor);
            Assert.False(IsAtScrollBottom(scroll));
            MessageAnchor? exposedAnchor = null;
            ScrollState? exposedScroll = null;
            var gate = control.FindControl<TranscriptPresentationGate>("TranscriptScrollContentPaddingHost")!;
            gate.PropertyChanged += (_, args) =>
            {
                if (args.Property == TranscriptPresentationGate.IsCommittedProperty && gate.IsCommitted)
                {
                    exposedAnchor ??= GetCenterVisibleMessageAnchor(control, scroll);
                    exposedScroll ??= ReadScrollState(scroll);
                }
            };
            control.IsVisible = false;
            await control.DrainPresentationAsync();
            if (changeWidth) mount.Window.Width = 560;
            control.IsVisible = true;
            await Dispatcher.UIThread.InvokeAsync(() => external.Focus(), DispatcherPriority.Input);
            await WaitForTranscriptAsync(control);
            Assert.NotNull(exposedAnchor);
            Assert.NotNull(exposedScroll);
            Assert.Equal(anchor.Value.MessageId, exposedAnchor.Value.MessageId);
            Assert.InRange(Math.Abs(exposedAnchor.Value.Y - anchor.Value.Y), 0, 8);
            Assert.True(exposedScroll.Value.OffsetY < exposedScroll.Value.BottomY);
            Assert.True(external.IsFocused);
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task ContinuouslyChangingLiveTailDoesNotStarveColdSettledScope(bool markdown, bool queued)
    {
        await _session.Dispatch(async () =>
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var renderer = new ControlledControlMarkdownRenderer();
            var session = FakeSession.CreateWithState(OpenCodeSessionState.Running, "Streaming");
            session.Capabilities = session.Capabilities with { SupportsMarkdown = true };
            var settled = CreateTestMessage("settled", OpenCodeMessageRole.Assistant,
                [new OpenCodeTextMessagePart("# Settled", OpenCodeTextFormat.Markdown)],
                new(null, null) { CompletedAt = DateTimeOffset.UtcNow });
            OpenCodeMessage Live(int revision) => CreateTestMessage("live", OpenCodeMessageRole.Assistant,
                [new OpenCodeTextMessagePart($"Live {revision}", markdown ? OpenCodeTextFormat.Markdown : OpenCodeTextFormat.PlainText)]);
            var pending = CreateTestMessage("queued", OpenCodeMessageRole.User,
                [new OpenCodeTextMessagePart("Queued follow-up")], QueuedInputMetadata());
            void Update(int revision)
            {
                session.Messages = queued ? [settled, Live(revision), pending] : [settled, Live(revision)];
                session.SetSemanticRows(("live", OpenCodeTranscriptSemanticRowKind.Ordinary, null));
                session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            }
            Update(0);
            var control = new OpenCodeControl(text => text == "# Settled" ? renderer.Render(text) : OpenCodeMarkdownRenderer.Render(text)) { Session = session };
            await using var mount = MountControlForPresentation(control, session);
            Task? producer = null;
            try
            {
                var held = await renderer.WaitForStartAsync("# Settled");
                var vm = Assert.IsType<OpenCodeControlViewModel>(control.DataContext);
                var exposed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                vm.PropertyChanged += (_, args) =>
                {
                    if (args.PropertyName == nameof(vm.IsTranscriptPreparing) && !vm.IsTranscriptPreparing)
                        exposed.TrySetResult();
                };
                var inputs = 0;
                var lastRevision = 0;
                producer = Task.Run(async () =>
                {
                    while (!exposed.Task.IsCompleted)
                    {
                        deadline.Token.ThrowIfCancellationRequested();
                        var revision = ++lastRevision;
                        await Dispatcher.UIThread.InvokeAsync(() => Update(revision), DispatcherPriority.Background, deadline.Token);
                        if (revision == 4) held.Complete();
                        await Dispatcher.UIThread.InvokeAsync(() => inputs++, DispatcherPriority.Input, deadline.Token);
                    }
                }, deadline.Token);
                await exposed.Task.WaitAsync(deadline.Token);
                await producer;
                await WaitForTranscriptAsync(control);
                Assert.True(inputs >= 4);
                Assert.Equal("Settled", Assert.Single(vm.GetMessage("settled")!.TextBlocks).Text);
                Assert.Equal($"Live {lastRevision}", vm.GetMessage("live")!.PlainText);
                if (queued)
                {
                    Assert.Equal(new[] { "settled", "live", "queued" }, vm.Messages.Select(message => message.Id));
                    Assert.True(vm.GetMessage("queued")!.IsQueued);
                }
                Assert.Equal(1, renderer.StartCount);
            }
            finally
            {
                deadline.Cancel();
                await renderer.ReleaseAllAndDrainAsync();
                if (producer is not null)
                    try { await producer; } catch (OperationCanceledException) { }
            }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SelectedHistoryLocalPreparationRejectsLateAAfterSwitchToBAndCollapseOwnsParserDrain()
    {
        await _session.Dispatch(async () =>
        {
            var renderer = new ControlledControlMarkdownRenderer();
            var session = FakeSession.CreateReady();
            session.Capabilities = session.Capabilities with { SupportsMarkdown = true, SupportsCompactionRecall = true };
            var a = CreateCompactionRegionDescriptor("source-a", "marker-a", 1, 1, "summary-a", "First");
            var b = CreateCompactionRegionDescriptor("source-b", "marker-b", 1, 1, "summary-b", "Second");
            session.Messages = [CreateTestMessage("current-tail", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Current")])];
            session.TranscriptBaseline = new([a, b]);
            session.CompactionRegionHandler = (descriptor, _) =>
            {
                var text = descriptor == a ? "# Body A" : "# Body B";
                var message = CreateTestMessage(descriptor.StartMessageId, OpenCodeMessageRole.Assistant,
                    [new OpenCodeTextMessagePart(text, OpenCodeTextFormat.Markdown)]);
                return Task.FromResult(new OpenCodeCompactionRegionBody(descriptor, OpenCodeCompactionRegionBodyStatus.Complete, [message])
                { Rows = [new(message.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, message)] });
            };
            var control = new OpenCodeControl(renderer.Render) { Session = session };
            await using var mount = MountControlForPresentation(control, session);
            try
            {
                await WaitForTranscriptAsync(control);
                var vm = Assert.IsType<OpenCodeControlViewModel>(control.DataContext);
                var summaries = vm.Messages.SelectMany(message => message.Blocks).Select(block => block.CompactionSummary).OfType<OpenCodeCompactionSummaryViewItem>().ToArray();
                var first = summaries.Single(summary => summary.Descriptor == a);
                var second = summaries.Single(summary => summary.Descriptor == b);
                void Toggle(OpenCodeCompactionSummaryViewItem summary) => InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick",
                    new Button { CommandParameter = summary }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                Toggle(first);
                var heldA = await renderer.WaitForStartAsync("# Body A");
                Assert.True(first.IsRecallLoading);
                Assert.Null(vm.GetMessage("source-a"));
                Toggle(second);
                var heldB = await renderer.WaitForStartAsync("# Body B");
                Assert.False(first.IsExpanded);
                Assert.True(second.IsRecallLoading);
                heldA.Complete();
                await renderer.WaitForActiveRenderCountAsync(1);
                await WaitForLayoutAsync(2);
                Assert.Null(vm.GetMessage("source-a"));
                Assert.Empty(first.Messages);
                Toggle(second);
                Assert.False(second.IsExpanded);
                var drain = vm.DrainRenderOperationsAsync();
                Assert.False(drain.IsCompleted);
                heldB.Complete();
                await drain.WaitAsync(TimeSpan.FromSeconds(5));
                await WaitForTranscriptAsync(control);
                Assert.Null(vm.GetMessage("source-a"));
                Assert.Null(vm.GetMessage("source-b"));
                Assert.Empty(first.Messages);
                Assert.Empty(second.Messages);
                Assert.Equal(2, renderer.StartCount);
            }
            finally { await renderer.ReleaseAllAndDrainAsync(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SingleRichRowMaterializationYieldsToInputBeforeItsLastVisualAndExposure()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady();
            session.Capabilities = session.Capabilities with { SupportsMarkdown = true };
            var markdown = string.Join("\n\n", Enumerable.Range(0, 40).Select(index => $"## Section {index}\n\n```csharp\nvar value{index} = {index};\n```"));
            session.Messages = [CreateTestMessage("rich-stage", OpenCodeMessageRole.Assistant,
                [new OpenCodeTextMessagePart(markdown, OpenCodeTextFormat.Markdown)])];
            var control = new OpenCodeControl { Session = session };
            var gate = control.FindControl<TranscriptPresentationGate>("TranscriptScrollContentPaddingHost")!;
            var constructed = 0;
            var checkpoint = new TaskCompletionSource<(int Count, bool Exposed)>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var observer = ItemsControl.ItemsSourceProperty.Changed.AddClassHandler<ItemsControl>((items, _) =>
            {
                if (items.DataContext is not OpenCodeTranscriptBlockViewItem { MessageId: "rich-stage" }
                    || items.ItemsSource is not IReadOnlyList<OpenCodeTextBlockViewItem>) return;
                items.ContainerPrepared += (_, _) =>
                {
                    if (++constructed == 1)
                        Dispatcher.UIThread.Post(() => checkpoint.TrySetResult((constructed, gate.IsCommitted)), DispatcherPriority.Input);
                };
            });
            await using var mount = MountControlForPresentation(control, session);
            await WaitForTranscriptAsync(control);
            var during = await checkpoint.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.True(constructed >= 40);
            Assert.InRange(during.Count, 1, constructed - 1);
            Assert.False(during.Exposed);
            Assert.True(gate.IsCommitted);
            AssertAtBottom(ReadScrollState(GetTranscriptScrollViewer(control)));
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PreparationDrainIncludesPendingInputOwnedBeforeItsPredecessorFinishes()
    {
        await _session.Dispatch(async () =>
        {
            var renderer = new ControlledControlMarkdownRenderer();
            var session = FakeSession.CreateReady();
            session.Capabilities = session.Capabilities with { SupportsMarkdown = true };
            var viewModel = new OpenCodeControlViewModel(renderer.Render);
            await using var lifetime = new OpenCodeControlPresentationLifetime(session, Dispatcher.UIThread);
            var firstCommit = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseCommit = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var commits = 0;
            viewModel.CommitTranscriptPresentationAsync = async (_, _, expose, _) =>
            {
                if (Interlocked.Increment(ref commits) == 1)
                {
                    firstCommit.TrySetResult();
                    await releaseCommit.Task;
                }
                await Dispatcher.UIThread.InvokeAsync(expose, DispatcherPriority.Background);
            };
            void Sync(string markdown)
            {
                session.Messages = [CreateTestMessage("drain-source", OpenCodeMessageRole.Assistant,
                    [new OpenCodeTextMessagePart(markdown, OpenCodeTextFormat.Markdown)])];
                viewModel.SyncFromSession(session, OpenCodeControlSyncScope.Transcript, true, lifetime,
                    session.CaptureTranscriptInput(), [], OpenCodeFeatureToggles.Default, false, true, true, false, null);
            }
            try
            {
                Sync("# First");
                (await renderer.WaitForStartAsync("# First")).Complete();
                await firstCommit.Task.WaitAsync(TimeSpan.FromSeconds(5));
                Sync("# Pending");
                var drain = viewModel.DrainRenderOperationsAsync();
                releaseCommit.TrySetResult();
                var pending = await renderer.WaitForStartAsync("# Pending");
                await WaitForLayoutAsync(2);
                Assert.False(drain.IsCompleted);
                pending.Complete();
                await drain.WaitAsync(TimeSpan.FromSeconds(5));
                Assert.Equal("Pending", Assert.Single(viewModel.Messages).TextBlocks.Single().Text);
            }
            finally
            {
                releaseCommit.TrySetResult();
                await renderer.ReleaseAllAndDrainAsync();
                await viewModel.DetachAndRetireAllRenderStatesAsync();
                await session.DisposeAsync();
            }
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(900)]
    [InlineData(360)]
    public async Task ColdSettledTranscriptPreparesBeforePublicationWithoutBlockingInput(int width)
    {
        await _session.Dispatch(async () =>
        {
            var renderer = new ControlledControlMarkdownRenderer();
            var session = FakeSession.CreateReady();
            session.Capabilities = session.Capabilities with { SupportsMarkdown = true };
            var prompt = WorkingRow("prepare-prompt", OpenCodeMessageRole.User);
            var hidden = WorkingRow("prepare-hidden", kind: OpenCodeTranscriptSemanticRowKind.Working);
            hidden = hidden with { Message = hidden.Message with { Parts = [new OpenCodeTextMessagePart("# Hidden body", OpenCodeTextFormat.Markdown)] } };
            var final = WorkingRow("prepare-final", kind: OpenCodeTranscriptSemanticRowKind.Final);
            final = final with { Message = final.Message with { Parts = [new OpenCodeTextMessagePart("# Prepared final", OpenCodeTextFormat.Markdown)] } };
            var history = Enumerable.Range(0, 40).Select(index => WorkingRow($"prepare-history-{index}", OpenCodeMessageRole.User)).ToArray();
            OpenCodeTranscriptSemanticRow[] rows = [.. history, prompt, hidden, final];
            session.Messages = rows.Select(row => row.Message).ToArray();
            session.TranscriptBaseline = new([]) { CurrentRows = rows };
            var control = new OpenCodeControl(renderer.Render) { Session = session, Width = width };
            await using var mount = MountControlForPresentation(control, session);
            var gate = control.FindControl<TranscriptPresentationGate>("TranscriptScrollContentPaddingHost")!;
            ScrollState? firstExposed = null;
            gate.PropertyChanged += (_, args) =>
            {
                if (args.Property == TranscriptPresentationGate.IsCommittedProperty && gate.IsCommitted)
                    firstExposed ??= ReadScrollState(GetTranscriptScrollViewer(control));
            };
            try
            {
                var call = await renderer.WaitForStartAsync("# Prepared final");
                Assert.False(call.StartedOnUiThread);
                var input = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                Dispatcher.UIThread.Post(() =>
                {
                    control.FindControl<TextBox>("ComposerTextBox")!.Text = "Still responsive";
                    input.SetResult();
                }, DispatcherPriority.Input);
                await input.Task.WaitAsync(TimeSpan.FromSeconds(2));
                PublishHeadlessInputState();
                await WaitForLayoutAsync(2);
                var vm = Assert.IsType<OpenCodeControlViewModel>(control.DataContext);
                Assert.Empty(vm.Messages);
                var stagedInput = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
                vm.Messages.CollectionChanged += (_, _) =>
                {
                    if (vm.Messages.Count == 1)
                        Dispatcher.UIThread.Post(() => stagedInput.TrySetResult(vm.Messages.Count), DispatcherPriority.Input);
                };
                Assert.DoesNotContain("# Hidden body", renderer.StartedMarkdown);
                var loading = control.FindControl<TextBlock>("TranscriptPreparationStatus");
                Assert.NotNull(loading);
                Assert.True(loading.IsEffectivelyVisible);
                Assert.Equal("Loading transcript...", loading.Text);

                call.Complete();
                await WaitUntilAsync(() => vm.GetMessage("prepare-final")?.TextBlocks.Any(block => block.Text == "Prepared final") == true,
                    TimeSpan.FromSeconds(5));
                await WaitForTranscriptAsync(control);
                Assert.Equal(rows.Length, vm.Messages.Count);
                Assert.InRange(await stagedInput.Task.WaitAsync(TimeSpan.FromSeconds(2)), 1, rows.Length - 1);
                Assert.NotNull(firstExposed);
                Assert.True(firstExposed.Value.BottomY > 0);
                AssertAtBottom(firstExposed.Value);
                PublishHeadlessInputState();
                await WaitForLayoutAsync(2);
                AssertAtBottom(ReadScrollState(GetTranscriptScrollViewer(control)));
                var working = Assert.Single(vm.Messages[^2].Blocks).Working!;
                Assert.False(working.IsExpanded);
                Assert.Empty(working.Messages);
                Assert.False(loading.IsEffectivelyVisible);
                Assert.Equal("Still responsive", control.FindControl<TextBox>("ComposerTextBox")!.Text);
                Assert.Equal(1, renderer.StartCount);
            }
            finally { await renderer.ReleaseAllAndDrainAsync(); }
            return true;
        }, CancellationToken.None);
    }
}
