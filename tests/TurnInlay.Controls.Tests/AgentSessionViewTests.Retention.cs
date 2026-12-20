using Avalonia.Controls;
using Avalonia.Threading;
using TurnInlay.Core;

namespace TurnInlay.Controls.Tests;

public sealed partial class AgentSessionViewTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NewConversationReleasesRetiredContainersEvenWhenHidden(bool hidden)
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreatePowerUser();
            var control = new AgentSessionView
            {
                StartupMode = AgentSessionViewStartupMode.HostManaged,
                RuntimeConfiguration = new TurnInlayRuntimeConfiguration { WorkspacePath = Environment.CurrentDirectory },
            };
            SetNonPublicField(control, "_startBuiltInSessionAsync",
                new Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions, CancellationToken, Task<ITurnInlaySession>>(
                    (_, _, _, _) => Task.FromResult<ITurnInlaySession>(session)));
            await using var mount = MountControlForPresentation(control);
            await control.StartAsync();
            await WaitForInitialTranscriptFollowAsync();
            var repeater = control.FindControl<ItemsRepeater>("TranscriptItems")!;
            Assert.NotEmpty(repeater.Children);
            control.IsVisible = !hidden;
            var startNew = typeof(AgentSessionView).GetMethod("StartNewConversationAsync",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            await (Task)startNew.Invoke(control, [CancellationToken.None])!;
            await WaitForLayoutAsync(3);
            Assert.Empty(ReadViewModelMessages(control));
            Assert.Empty(repeater.Children);
            Assert.Equal(0, session.DisposeAsyncCallCount);
            control.IsVisible = true;
            session.Messages = [CreateTestMessage("new-row", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("New conversation")])];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitForTranscriptAsync(control);
            Assert.Equal("New conversation", ReadMessagePlainText(control, "new-row"));
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FileMentionSearchDeduplicatesCurrentIdentityAndDisposesSettledCancellation()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateWithState(TurnInlaySessionState.Ready, "Ready");
            session.Capabilities = session.Capabilities with { SupportsFileMentions = true };
            var requests = new List<(string Query, CancellationToken Token, TaskCompletionSource<IReadOnlyList<TurnInlayFileMentionOption>> Completion)>();
            session.FileSearch = (query, token) =>
            {
                var completion = new TaskCompletionSource<IReadOnlyList<TurnInlayFileMentionOption>>(TaskCreationOptions.RunContinuationsAsynchronously);
                requests.Add((query, token, completion));
                return completion.Task;
            };
            var control = new AgentSessionView { Session = session };
            await using var mount = MountControlForPresentation(control, session);
            try
            {
                await WaitForLayoutAsync(3);
                var composer = control.FindControl<TextBox>("ComposerTextBox")!;
                composer.Text = "@src";
                composer.CaretIndex = composer.Text.Length;
                await WaitForLayoutAsync(3);
                var current = requests[^1];
                var count = requests.Count;
                var cts = ReadNonPublicField<CancellationTokenSource>(control, "_fileMentionSearchCts");
                session.RaiseChanged(TurnInlaySessionChangeKind.Title);
                await WaitForLayoutAsync(3);
                Assert.Equal(count, requests.Count);
                Assert.False(current.Token.IsCancellationRequested);
                current.Completion.SetResult([new TurnInlayFileMentionOption("src/current.cs", "src/current.cs", false)]);
                await WaitUntilAsync(() => ReadNonPublicField<CancellationTokenSource?>(control, "_fileMentionSearchCts") is null, TimeSpan.FromSeconds(2));
                Assert.Throws<ObjectDisposedException>(() => cts.Cancel());
                var suggestions = ReadNonPublicField<System.Collections.IEnumerable>(control, "_composerSuggestions")
                    .Cast<object>().ToArray();
                session.RaiseChanged(TurnInlaySessionChangeKind.Title);
                await WaitForLayoutAsync(3);
                Assert.Equal(count, requests.Count);
                Assert.Equal(suggestions.Select(item => ReadStringProperty(item, "Title")),
                    ReadNonPublicField<System.Collections.IEnumerable>(control, "_composerSuggestions").Cast<object>().Select(item => ReadStringProperty(item, "Title")));

                composer.Text = "@docs";
                composer.CaretIndex = composer.Text.Length;
                await WaitForLayoutAsync(3);
                var obsolete = requests[^1];
                var obsoleteCts = ReadNonPublicField<CancellationTokenSource>(control, "_fileMentionSearchCts");
                composer.Text = "prefix @docs";
                composer.CaretIndex = composer.Text.Length;
                await WaitForLayoutAsync(3);
                Assert.True(obsolete.Token.IsCancellationRequested);
                var latest = requests[^1];
                Assert.NotSame(obsolete.Completion, latest.Completion);
                obsolete.Completion.SetResult([new TurnInlayFileMentionOption("obsolete.cs", "obsolete.cs", false)]);
                await WaitUntilAsync(() =>
                {
                    try { _ = obsoleteCts.Token; return false; }
                    catch (ObjectDisposedException) { return true; }
                }, TimeSpan.FromSeconds(2));
                Assert.Throws<ObjectDisposedException>(() => obsoleteCts.Cancel());
                Assert.DoesNotContain(ReadNonPublicField<System.Collections.IEnumerable>(control, "_composerSuggestions").Cast<object>(),
                    item => ReadStringProperty(item, "Title") == "obsolete.cs");
                latest.Completion.SetResult([]);
                await WaitUntilAsync(() => ReadNonPublicField<CancellationTokenSource?>(control, "_fileMentionSearchCts") is null, TimeSpan.FromSeconds(2));
                count = requests.Count;
                session.Capabilities = session.Capabilities with { SupportsFileMentions = false };
                session.RaiseChanged(TurnInlaySessionChangeKind.Capabilities);
                await WaitForLayoutAsync(3);
                session.Capabilities = session.Capabilities with { SupportsFileMentions = true };
                session.RaiseChanged(TurnInlaySessionChangeKind.Capabilities);
                await WaitForLayoutAsync(3);
                Assert.Equal(count + 1, requests.Count);
                var beforeConversationChange = requests[^1];
                await session.StartNewConversationAsync();
                await WaitForLayoutAsync(3);
                Assert.True(beforeConversationChange.Token.IsCancellationRequested);
                Assert.Equal(count + 2, requests.Count);
                count = requests.Count;
                control.FeatureToggles = new TurnInlayFeatureToggles { ShowFileMentions = false };
                await WaitForLayoutAsync(3);
                Assert.True(requests[^1].Token.IsCancellationRequested);
                control.FeatureToggles = new TurnInlayFeatureToggles { ShowFileMentions = true };
                await WaitForLayoutAsync(3);
                Assert.Equal(count + 1, requests.Count);
                requests[^1].Completion.SetException(new InvalidOperationException("Expected search failure"));
                await WaitUntilAsync(() => ReadNonPublicField<CancellationTokenSource?>(control, "_fileMentionSearchCts") is null, TimeSpan.FromSeconds(2));
                count = requests.Count;
                session.RaiseChanged(TurnInlaySessionChangeKind.Title);
                await WaitForLayoutAsync(3);
                Assert.Equal(count, requests.Count);
                Assert.Contains(ReadNonPublicField<System.Collections.IEnumerable>(control, "_composerSuggestions").Cast<object>(),
                    item => ReadStringProperty(item, "Title") == "File search failed");

                foreach (var request in requests) request.Completion.TrySetResult([]);
                await control.ResetAsync();
                var replacement = FakeSession.CreateWithState(TurnInlaySessionState.Ready, "Ready");
                replacement.Capabilities = replacement.Capabilities with { SupportsFileMentions = true };
                replacement.FileSearch = session.FileSearch;
                mount.Own(replacement);
                control.Session = replacement;
                await WaitForLayoutAsync(3);
                composer.Text = "prefix @docs";
                composer.CaretIndex = composer.Text.Length;
                await WaitForLayoutAsync(3);
                Assert.True(requests.Count > count);
            }
            finally
            {
                foreach (var request in requests) request.Completion.TrySetResult([]);
                await control.ResetAsync();
                await WaitForLayoutAsync(3);
            }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ResetAllowsRetiredSessionLifetimeAndVisualsToCollectWithControlAlive()
    {
        await _session.Dispatch(async () =>
        {
            var control = new AgentSessionView();
            await using var mount = MountControlForPresentation(control);
            for (var cycle = 0; cycle < 3; cycle++)
            {
                var retired = await PopulateAndResetForCollectionAsync(control);
                await WaitForInitialTranscriptFollowAsync();
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                Assert.All(retired, reference => Assert.False(reference.IsAlive));
            }
            GC.KeepAlive(control);
            return true;
        }, CancellationToken.None);
    }

    private static async Task<WeakReference[]> PopulateAndResetForCollectionAsync(AgentSessionView control)
    {
        var session = FakeSession.CreateWithState(TurnInlaySessionState.Running, "Thinking");
        session.Messages = [CreateTestMessage("retired", TurnInlayMessageRole.Assistant,
            [new TurnInlayTextMessagePart("Retired content")])];
        control.Session = session;
        await WaitForInitialTranscriptFollowAsync();
        var repeater = control.FindControl<ItemsRepeater>("TranscriptItems")!;
        WeakReference[] references =
        [
            new(session),
            new(ReadNonPublicField<AgentSessionViewPresentationLifetime>(control, "_transcriptPresentationLifetime")),
            new(ReadNonPublicField<DispatcherTimer>(control, "_thinkingAnimationTimer")),
            new(ReadViewModelMessages(control).Single()),
            new(repeater.Children.First()),
        ];
        await control.ResetAsync();
        // A host-provided session remains host-owned even after the control releases it.
        Assert.Equal(0, session.DisposeAsyncCallCount);
        await session.DisposeAsync();
        await WaitForLayoutAsync(3);
        return references;
    }

    [Theory]
    [InlineData("drain")]
    [InlineData("reset")]
    [InlineData("shutdown")]
    public async Task RetiredHiddenRenderRemainsOwnedByTerminalDrain(string operation)
    {
        await _session.Dispatch(async () =>
        {
            var renderer = new ControlledControlMarkdownRenderer();
            var session = FakeSession.CreateWithState(TurnInlaySessionState.Running, "Thinking");
            session.Capabilities = session.Capabilities with { SupportsMarkdown = true };
            session.Messages = [CreateTestMessage("old", TurnInlayMessageRole.Assistant,
                [new TurnInlayTextMessagePart("# retired", TurnInlayTextFormat.Markdown)])];
            var control = new AgentSessionView(renderer.Render) { Session = session };
            await using var mount = MountControlForPresentation(control, session);
            Task? drain = null;
            try
            {
                var old = await renderer.WaitForStartAsync("# retired");
                var retiredLifetime = new WeakReference(ReadNonPublicField<AgentSessionViewPresentationLifetime>(control, "_transcriptPresentationLifetime"));
                control.IsVisible = false;
                session.UpdateTailMarkdownText("# fresh");
                control.IsVisible = true;
                var fresh = await renderer.WaitForStartAsync("# fresh");
                fresh.Complete();
                await WaitUntilAsync(() => ReadViewModelMessages(control).SelectMany(ReadBlocks)
                    .Any(block => ReadStringProperty(block, "DisplayText") == "fresh"), TimeSpan.FromSeconds(2));
                control.IsVisible = false;
                drain = operation switch
                {
                    "reset" => control.ResetAsync(),
                    "shutdown" => control.ShutdownAsync(),
                    _ => control.DrainPresentationAsync(),
                };
                await WaitForLayoutAsync(3);
                Assert.False(drain.IsCompleted);
                old.Complete();
                await drain.WaitAsync(TimeSpan.FromSeconds(2));
                await WaitForLayoutAsync(3);
                Assert.DoesNotContain(ReadViewModelMessages(control).SelectMany(ReadBlocks),
                    block => ReadStringProperty(block, "DisplayText") == "retired");
                await WaitUntilAsync(() =>
                {
                    lock (ReadNonPublicField<object>(control, "_retiredPresentationGate"))
                    {
                        return ReadNonPublicField<HashSet<Task>>(control, "_retiredPresentationDrains").Count == 0;
                    }
                }, TimeSpan.FromSeconds(2));
                await WaitForInitialTranscriptFollowAsync();
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                Assert.False(retiredLifetime.IsAlive);
                GC.KeepAlive(control);
            }
            finally
            {
                await renderer.ReleaseAllAndDrainAsync();
                if (drain is not null) await drain;
            }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MountedRowsBeyondCacheCapacitySkipUnchangedMarkdownReconstruction()
    {
        await _session.Dispatch(async () =>
        {
            var parses = 0;
            var viewModel = new AgentSessionViewViewModel(text =>
            {
                Interlocked.Increment(ref parses);
                return TurnInlayMarkdownRenderer.Render(text);
            });
            var session = FakeSession.CreateWithState(TurnInlaySessionState.Ready, "Ready");
            session.Capabilities = session.Capabilities with { SupportsMarkdown = true };
            session.Messages = Enumerable.Range(0, 321).Select(index => CreateTestMessage(
                $"row-{index}", TurnInlayMessageRole.Assistant,
                [new TurnInlayTextMessagePart($"# Row {index}", TurnInlayTextFormat.Markdown)])).ToArray();
            await using var lifetime = new AgentSessionViewPresentationLifetime(session, Dispatcher.CurrentDispatcher);
            viewModel.StreamingMarkdownRenderAvailable += (_, args) => args.Complete(viewModel.ApplyStreamingMarkdownRenderAvailable(args));
            void Sync() => viewModel.SyncFromSession(session, AgentSessionViewSyncScope.All, true, lifetime,
                session.CaptureTranscriptInput(), [], new TurnInlayFeatureToggles(), false, true, true, false, null);
            Sync();
            await WaitUntilAsync(() => viewModel.Messages.Count == 321 && viewModel.Messages.All(row => row.TextBlocks.Count > 0), TimeSpan.FromSeconds(5));
            Assert.Equal(321, parses);
            var rows = viewModel.Messages.ToArray();
            await viewModel.DrainRenderOperationsAsync();
            Assert.Empty(ReadNonPublicField<System.Collections.IDictionary>(viewModel, "_acceptedMarkdownDemand"));
            Assert.Empty(ReadNonPublicField<System.Collections.IDictionary>(viewModel, "_acceptedMarkdownSources"));
            Sync();
            Assert.Equal(321, parses);
            session.UpdateTailMarkdownText("# changed tail");
            Sync();
            await WaitUntilAsync(() => viewModel.Messages[^1].TextBlocks.Any(block => block.Text == "changed tail"), TimeSpan.FromSeconds(2));
            Assert.Equal(322, parses);
            Assert.Equal(rows, viewModel.Messages);
            viewModel.ImportTranscriptPresentationState(null);
            Sync();
            await viewModel.DrainRenderOperationsAsync();
            await WaitUntilAsync(() => viewModel.Messages.All(row => row.TextBlocks.Count > 0), TimeSpan.FromSeconds(5));
            Assert.Equal(643, parses);
            await viewModel.DetachAndRetireAllRenderStatesAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ThinkingAnimationNotifiesOnlyCurrentOwnerAndClearsPredecessor()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateWithState(TurnInlaySessionState.Running, "Thinking");
            session.Messages = Enumerable.Range(0, 20).Select(index => CreateTestMessage(
                $"row-{index}", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart($"Row {index}")])).ToArray();
            var viewModel = new AgentSessionViewViewModel();
            await using var lifetime = new AgentSessionViewPresentationLifetime(session, Dispatcher.UIThread);
            void Sync() => viewModel.SyncFromSession(session, AgentSessionViewSyncScope.All, true, lifetime,
                session.CaptureTranscriptInput(), [], new TurnInlayFeatureToggles(), false, true, true, false, null);
            Sync();
            await viewModel.DrainRenderOperationsAsync();
            var notified = new List<string>();
            foreach (var row in viewModel.Messages)
                row.PropertyChanged += (_, args) => { if (args.PropertyName == "InlineThinkingIndicatorDots") notified.Add(row.Id); };
            viewModel.AdvanceThinkingIndicatorFrame(1);
            Assert.Equal(["row-19"], notified);
            var predecessor = viewModel.Messages[^1];
            session.Messages = session.Messages.Take(19).ToArray();
            Sync();
            await viewModel.DrainRenderOperationsAsync();
            Assert.False(predecessor.ShowInlineThinkingIndicator);
            Assert.True(viewModel.Messages[^1].ShowInlineThinkingIndicator);
            await viewModel.DetachAndRetireAllRenderStatesAsync();
            await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ThinkingTimerReleasesCaptureOnReadyAndRetirement()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateWithState(TurnInlaySessionState.Running, "Thinking");
            var control = new AgentSessionView { Session = session };
            await using var mount = MountControlForPresentation(control, session);
            await WaitForLayoutAsync(3);
            Assert.True(ReadNonPublicField<DispatcherTimer?>(control, "_thinkingAnimationTimer")?.IsEnabled);
            session.SetStateForTest(TurnInlaySessionState.Ready, "Ready");
            await WaitForLayoutAsync(3);
            Assert.Null(ReadNonPublicField<DispatcherTimer?>(control, "_thinkingAnimationTimer"));
            session.SetStateForTest(TurnInlaySessionState.Running, "Thinking again");
            await WaitForLayoutAsync(3);
            Assert.True(ReadNonPublicField<DispatcherTimer?>(control, "_thinkingAnimationTimer")?.IsEnabled);
            control.IsVisible = false;
            Assert.Null(ReadNonPublicField<DispatcherTimer?>(control, "_thinkingAnimationTimer"));
            control.IsVisible = true;
            await WaitForLayoutAsync(3);
            Assert.True(ReadNonPublicField<DispatcherTimer?>(control, "_thinkingAnimationTimer")?.IsEnabled);
            await control.ShutdownAsync();
            Assert.Null(ReadNonPublicField<DispatcherTimer?>(control, "_thinkingAnimationTimer"));
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ResetReleasesTranscriptRecycleOwnersAndAllowsRepopulation()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateWithState(TurnInlaySessionState.Ready, "Ready");
            session.Messages = Enumerable.Range(0, 12).Select(index => CreateTestMessage(
                $"old-{index}", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart($"Old row {index}")])).ToArray();
            var control = new AgentSessionView { Session = session };
            await using var mount = MountControlForPresentation(control, session);
            await WaitForTranscriptAsync(control);
            var repeater = control.FindControl<ItemsRepeater>("TranscriptItems")!;
            Assert.NotEmpty(repeater.Children);
            await control.ResetAsync();
            await WaitForLayoutAsync(3);
            Assert.Empty(ReadViewModelMessages(control));
            Assert.Empty(repeater.Children);
            var pool = RecyclePool.GetPoolInstance(repeater.ItemTemplate!);
            Assert.Null(pool?.TryGetElement(string.Empty, null));
            session.Messages = [CreateTestMessage("fresh", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("Fresh row")])];
            control.Session = session;
            await WaitForTranscriptAsync(control);
            Assert.Same(repeater, control.FindControl<ItemsRepeater>("TranscriptItems"));
            Assert.NotEmpty(repeater.Children);
            Assert.Equal("Fresh row", ReadMessagePlainText(control, "fresh"));
            return true;
        }, CancellationToken.None);
    }
}
