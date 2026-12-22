using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Text;
using TurnInlay.Core;
using TurnInlay.Testing;
using ShapeEllipse = Avalonia.Controls.Shapes.Ellipse;
using ShapePath = Avalonia.Controls.Shapes.Path;

namespace TurnInlay.Controls.Tests;


public sealed partial class AgentSessionViewTests
{
    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task StreamingMarkdownPendingRevisionKeepsLastAcceptedStructuredRenderingUntilLatestCompletes()
    {
        await _session.Dispatch(async () =>
        {
            const string markdownA = "# A heading\n\n- A item with **strong text**";
            const string markdownB = "# B heading\n\n- B item with **strong text**";
            const string markdownC = "# C heading\n\n- C item with **strong text**";
            var renderer = new ControlledControlMarkdownRenderer();
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Running, "Streaming");
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsMarkdown = true };
            fakeSession.Messages =
            [
                CreateTestMessage("msg-sibling", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("stable sibling")]),
                CreateTestMessage("msg-stream", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart(markdownA, TurnInlayTextFormat.Markdown)]),
            ];
            fakeSession.SetSemanticRows(("msg-stream", TurnInlayTranscriptSemanticRowKind.Ordinary, null));
            var control = new AgentSessionView(renderer.Render) { Session = fakeSession };
            await using var mount = MountControlForPresentation(control, fakeSession);

            try
            {
                var first = await renderer.WaitForStartAsync(markdownA);
                Assert.False(first.StartedOnUiThread);
                await WaitUntilAsync(() => ReadViewModelMessages(control).Count() == 2, TimeSpan.FromSeconds(2));
                var sibling = ReadViewModelMessages(control).Single(message => ReadStringProperty(message, "Id") == "msg-sibling");
                var streaming = ReadViewModelMessages(control).Single(message => ReadStringProperty(message, "Id") == "msg-stream");
                Assert.Empty(ReadBlocks(streaming));
                Assert.Equal(markdownA, ReadMessagePlainText(control, "msg-stream"));
                Assert.Equal("stable sibling", ReadMessagePlainText(control, "msg-sibling"));

                first.Complete();
                await WaitUntilAsync(
                    () => ReadBlocks(streaming).Any(block => ReadStringProperty(block, "DisplayText") == "A heading"),
                    TimeSpan.FromSeconds(2));
                var acceptedA = ReadBlocks(streaming).Select(block => ReadStringProperty(block, "DisplayText")).ToArray();
                Assert.Contains("A heading", acceptedA);
                Assert.DoesNotContain(acceptedA, text => text.Contains(markdownA, StringComparison.Ordinal));

                fakeSession.UpdateTailMarkdownText(markdownB);
                fakeSession.SetSemanticRows(("msg-stream", TurnInlayTranscriptSemanticRowKind.Ordinary, null));
                var superseded = await renderer.WaitForStartAsync(markdownB);
                fakeSession.UpdateTailMarkdownText(markdownC);
                fakeSession.SetSemanticRows(("msg-stream", TurnInlayTranscriptSemanticRowKind.Ordinary, null));
                await WaitUntilAsync(
                    () => ReadMessagePlainText(control, "msg-stream") == markdownC,
                    TimeSpan.FromSeconds(2));

                var inputCheckpoint = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                Dispatcher.UIThread.Post(() => inputCheckpoint.TrySetResult(), DispatcherPriority.Input);
                await inputCheckpoint.Task.WaitAsync(TimeSpan.FromSeconds(2));

                Assert.Equal(acceptedA, ReadBlocks(streaming).Select(block => ReadStringProperty(block, "DisplayText")).ToArray());
                Assert.DoesNotContain(ReadBlocks(streaming), block => ReadStringProperty(block, "DisplayText") is "# B heading" or "# C heading");
                Assert.Same(sibling, ReadViewModelMessages(control).Single(message => ReadStringProperty(message, "Id") == "msg-sibling"));
                Assert.Equal("stable sibling", ReadMessagePlainText(control, "msg-sibling"));

                superseded.Complete();
                var latest = await renderer.WaitForStartAsync(markdownC);
                Assert.Equal(acceptedA, ReadBlocks(streaming).Select(block => ReadStringProperty(block, "DisplayText")).ToArray());
                Assert.DoesNotContain(ReadBlocks(streaming), block => ReadStringProperty(block, "DisplayText") == "B heading");

                latest.Complete();
                await WaitUntilAsync(
                    () => ReadBlocks(streaming).Any(block => ReadStringProperty(block, "DisplayText") == "C heading"),
                    TimeSpan.FromSeconds(2));

                var acceptedC = ReadBlocks(streaming).Select(block => ReadStringProperty(block, "DisplayText")).ToArray();
                Assert.Contains("C heading", acceptedC);
                Assert.DoesNotContain(acceptedC, text => text.Contains(markdownC, StringComparison.Ordinal));
                Assert.DoesNotContain(acceptedC, text => text == "B heading");
                Assert.Equal(markdownC, ReadMessagePlainText(control, "msg-stream"));
                Assert.Equal([markdownA, markdownB, markdownC], renderer.StartedMarkdown);
                Assert.Same(sibling, ReadViewModelMessages(control).Single(message => ReadStringProperty(message, "Id") == "msg-sibling"));
            }
            finally
            {
                await renderer.ReleaseAllAndDrainAsync();
            }

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task VisibleMixedUrgentChangePublishesOperatorFactsBeforeTranscriptPresentation()
    {
        await _session.Dispatch(async () =>
        {
            var renderer = new ControlledControlMarkdownRenderer();
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Running, "Streaming");
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsMarkdown = true };
            fakeSession.Messages =
            [
                CreateTestMessage("msg-initial", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("initial")]),
            ];
            var control = new AgentSessionView(renderer.Render) { Session = fakeSession };
            await using var mount = MountControlForPresentation(control, fakeSession);
            var approvalPublished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var statePublished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            control.ApprovalRequested += (_, args) =>
            {
                if (args.Approval?.RequestId == "approval-urgent")
                {
                    approvalPublished.TrySetResult();
                }
            };
            control.SessionStateChanged += (_, args) =>
            {
                if (args.State == TurnInlaySessionState.WaitingForApproval)
                {
                    statePublished.TrySetResult();
                }
            };

            try
            {
                await WaitUntilAsync(
                    () => ReadMessagePlainText(control, "msg-initial") == "initial",
                    TimeSpan.FromSeconds(2));

                var presentationObservation = Task.Run(async () =>
                {
                    var render = await renderer.WaitForStartAsync("# urgent transcript");
                    var urgentFactsPublished = approvalPublished.Task.IsCompletedSuccessfully
                                               && statePublished.Task.IsCompletedSuccessfully;
                    render.Complete();
                    return urgentFactsPublished;
                });

                fakeSession.ApplyCombinedTerminalMarkdownAndApprovalChange(
                    "msg-urgent",
                    "# urgent transcript",
                    "approval-urgent");

                Assert.True(await presentationObservation.WaitAsync(TimeSpan.FromSeconds(2)));
                await approvalPublished.Task.WaitAsync(TimeSpan.FromSeconds(2));
                await statePublished.Task.WaitAsync(TimeSpan.FromSeconds(2));
                await WaitUntilAsync(
                    () => ReadViewModelMessages(control).Where(message => ReadStringProperty(message, "Id") == "msg-urgent").SelectMany(ReadBlocks)
                        .Any(block => string.Equals(ReadStringProperty(block, "DisplayText"), "urgent transcript", StringComparison.Ordinal)),
                    TimeSpan.FromSeconds(2));
            }
            finally
            {
                await renderer.ReleaseAllAndDrainAsync();
            }

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task EffectiveAncestorVisibilitySuppressesMarkdownUntilOneLatestCatchUp()
    {
        await _session.Dispatch(async () =>
        {
            var renderer = new ControlledControlMarkdownRenderer();
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Running, "Streaming");
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsMarkdown = true };
            fakeSession.Messages =
            [
                CreateTestMessage("msg-stream", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("# A", TurnInlayTextFormat.Markdown)]),
            ];
            var control = new AgentSessionView(renderer.Render) { Session = fakeSession };
            var visibilityOwner = new Border { Child = control };
            await using var mount = MountControlForPresentation(control, visibilityOwner, fakeSession);

            try
            {
                var first = await renderer.WaitForStartAsync("# A");
                first.Complete();
                await WaitUntilAsync(
                    () => ReadViewModelMessages(control).SelectMany(ReadBlocks)
                        .Any(block => string.Equals(ReadStringProperty(block, "DisplayText"), "A", StringComparison.Ordinal)),
                    TimeSpan.FromSeconds(2));

                visibilityOwner.IsVisible = false;
                await WaitUntilAsync(
                    () => ReadNonPublicField<AgentSessionViewPresentationLifetime?>(control, "_transcriptPresentationLifetime") is null,
                    TimeSpan.FromSeconds(2));
                fakeSession.UpdateTailMarkdownText("# B");
                fakeSession.UpdateTailMarkdownText("# C");
                fakeSession.SetStateForTest(TurnInlaySessionState.WaitingForTool, "Hidden urgent state");
                await WaitUntilAsync(
                    () => ReadStringProperty(control.DataContext!, "StatusText") == "Hidden urgent state",
                    TimeSpan.FromSeconds(2));

                Assert.DoesNotContain(renderer.StartedMarkdown, markdown => markdown is "# B" or "# C");

                visibilityOwner.IsVisible = true;
                var latest = await renderer.WaitForStartAsync("# C");
                latest.Complete();
                await WaitUntilAsync(
                    () => ReadViewModelMessages(control).SelectMany(ReadBlocks)
                        .Any(block => string.Equals(ReadStringProperty(block, "DisplayText"), "C", StringComparison.Ordinal)),
                    TimeSpan.FromSeconds(2));

                Assert.Equal(["# A", "# C"], renderer.StartedMarkdown);
                Assert.Equal("# C", ReadMessagePlainText(control, "msg-stream"));
            }
            finally
            {
                await renderer.ReleaseAllAndDrainAsync();
            }

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task ResetAndRebindSameMessageIdRejectsBlockedRenderFromPriorSession()
    {
        await _session.Dispatch(async () =>
        {
            var renderer = new ControlledControlMarkdownRenderer();
            var firstSession = FakeSession.CreateWithState(TurnInlaySessionState.Running, "First");
            firstSession.Capabilities = firstSession.Capabilities with { SupportsMarkdown = true };
            firstSession.Messages =
            [
                CreateTestMessage("msg-same", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("# stale", TurnInlayTextFormat.Markdown)]),
            ];
            var secondSession = FakeSession.CreateWithState(TurnInlaySessionState.Running, "Second");
            secondSession.Capabilities = secondSession.Capabilities with { SupportsMarkdown = true };
            secondSession.Messages =
            [
                CreateTestMessage("msg-same", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("# current", TurnInlayTextFormat.Markdown)]),
            ];
            var control = new AgentSessionView(renderer.Render) { Session = firstSession };
            await using var mount = MountControlForPresentation(control, firstSession, secondSession);

            try
            {
                var stale = await renderer.WaitForStartAsync("# stale");
                var reset = control.ResetAsync();
                await WaitUntilAsync(
                    () => ReadNonPublicField<AgentSessionViewPresentationLifetime?>(control, "_transcriptPresentationLifetime") is null,
                    TimeSpan.FromSeconds(2));
                stale.Complete();
                await reset;

                control.Session = secondSession;
                var current = await renderer.WaitForStartAsync("# current");
                current.Complete();
                await WaitUntilAsync(
                    () => ReadViewModelMessages(control).SelectMany(ReadBlocks)
                        .Any(block => string.Equals(ReadStringProperty(block, "DisplayText"), "current", StringComparison.Ordinal)),
                    TimeSpan.FromSeconds(2));

                Assert.Equal("# current", ReadMessagePlainText(control, "msg-same"));
                Assert.DoesNotContain(
                    ReadBlocks(ReadViewModelMessages(control).Single()),
                    block => string.Equals(ReadStringProperty(block, "DisplayText"), "stale", StringComparison.Ordinal));
            }
            finally
            {
                await renderer.ReleaseAllAndDrainAsync();
            }

            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Risk", "TranscriptRendering")]
    public async Task LiveHistoryMarkdownRendererFailureConvergesToExactPlainText(bool cancellation)
    {
        await _session.Dispatch(async () =>
        {
            var renderAttempted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            TurnInlayMarkdownParseResult Render(string markdown)
            {
                renderAttempted.TrySetResult(Dispatcher.UIThread.CheckAccess());
                if (cancellation)
                {
                    throw new OperationCanceledException(markdown);
                }

                throw new InvalidOperationException(markdown);
            }

            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Running, "Streaming");
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsMarkdown = true };
            fakeSession.Messages =
            [
                CreateTestMessage("msg-live", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("# exact fallback", TurnInlayTextFormat.Markdown)]),
            ];
            var control = new AgentSessionView(Render) { Session = fakeSession };
            await using var mount = MountControlForPresentation(control, fakeSession);

            Assert.False(await renderAttempted.Task.WaitAsync(TimeSpan.FromSeconds(2)));
            await WaitUntilAsync(
                () => ReadViewModelMessages(control).SelectMany(ReadBlocks)
                    .Any(block => string.Equals(ReadStringProperty(block, "DisplayText"), "# exact fallback", StringComparison.Ordinal)),
                TimeSpan.FromSeconds(2));
            Assert.Equal("# exact fallback", ReadMessagePlainText(control, "msg-live"));
            Assert.Contains(
                ReadBlocks(ReadViewModelMessages(control).Single()),
                block => string.Equals(ReadStringProperty(block, "DisplayText"), "# exact fallback", StringComparison.Ordinal));
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task EmptySessionPresentationCatchUpSettlesWithoutReposting()
    {
        await _session.Dispatch(async () =>
        {
            var control = new AgentSessionView
            {
                FeatureToggles = TurnInlayFeatureToggles.Default with { ShowMarkdown = false },
            };
            await using var mount = MountControlForPresentation(control);

            await WaitUntilAsync(
                () => ReadNonPublicField<AgentSessionViewSyncScope>(control, "_transcriptPresentationPendingScope") == AgentSessionViewSyncScope.None
                    && !ReadNonPublicField<bool>(control, "_backgroundSyncQueued")
                    && !ReadNonPublicField<bool>(control, "_foregroundSyncQueued"),
                TimeSpan.FromSeconds(2));

            var inputCheckpoint = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Dispatcher.UIThread.Post(() => inputCheckpoint.TrySetResult(), DispatcherPriority.Input);
            await inputCheckpoint.Task.WaitAsync(TimeSpan.FromSeconds(2));
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task VisibilityOwnerTurnoverRejectsStaleMarkdownAndYieldsToInputAfterCatchUpBatch()
    {
        await _session.Dispatch(async () =>
        {
            var renderer = new ControlledControlMarkdownRenderer();
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Running, "Streaming");
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsMarkdown = true,
                SupportsTaskProgress = true,
            };
            fakeSession.TodoItems = [new TurnInlayTodoItem("First", TurnInlayTodoStatus.InProgress, TurnInlayTodoPriority.High)];
            fakeSession.Messages =
            [
                CreateTestMessage(
                    "msg-stream",
                    TurnInlayMessageRole.Assistant,
                    [
                        new TurnInlayTextMessagePart("# A", TurnInlayTextFormat.Markdown),
                        new TurnInlayToolMessagePart("call-stream", "todowrite", TurnInlayToolStatus.Running, "Streaming tool", "first", null),
                    ]),
            ];
            fakeSession.SetSemanticRows(("msg-stream", TurnInlayTranscriptSemanticRowKind.Ordinary, null));
            fakeSession.SetToolActivitiesForTest(
            [
                new TurnInlayToolActivity("call-stream", "todowrite", TurnInlayToolStatus.Running, "Streaming tool", "first", DateTimeOffset.UtcNow)
                {
                    SourceMessageId = "msg-stream",
                },
            ]);
            var control = new AgentSessionView(renderer.Render) { Session = fakeSession };
            await using var mount = MountControlForPresentation(control, fakeSession);

            try
            {
                var staleA = await renderer.WaitForStartAsync("# A");
                Assert.False(staleA.StartedOnUiThread);
                await WaitUntilAsync(() => ReadMessagePlainText(control, "msg-stream") == "# A", TimeSpan.FromSeconds(2));
                Assert.Empty(ReadBlocks(ReadViewModelMessages(control).Single()));
                var initialPresentationSequence = ReadNonPublicField<long>(control, "_presentationDiagnosticSequence");

                control.IsVisible = false;
                await WaitUntilAsync(
                    () => ReadNonPublicField<AgentSessionViewPresentationLifetime?>(control, "_transcriptPresentationLifetime") is null,
                    TimeSpan.FromSeconds(2));

                fakeSession.UpdateTailMarkdownText("# B");
                fakeSession.UpdateTailMarkdownText("# C");
                fakeSession.SetSemanticRows(("msg-stream", TurnInlayTranscriptSemanticRowKind.Ordinary, null));
                fakeSession.SetStateForTest(TurnInlaySessionState.WaitingForTool, "Urgent tool state");
                await WaitUntilAsync(
                    () => ReadStringProperty(control.DataContext!, "StatusText") == "Urgent tool state",
                    TimeSpan.FromSeconds(2));

            Assert.Empty(ReadViewModelMessages(control));
            Assert.Equal(initialPresentationSequence, ReadNonPublicField<long>(control, "_presentationDiagnosticSequence"));
            Assert.DoesNotContain(renderer.StartedMarkdown, markdown => markdown is "# B" or "# C");

            var catchUpCount = 0;
            var inputCheckpoint = new TaskCompletionSource<(string Text, long PresentationSequence)>(TaskCreationOptions.RunContinuationsAsynchronously);
            var collection = ((AgentSessionViewViewModel)control.DataContext!).Messages;
            collection.CollectionChanged += (_, _) =>
            {
                if (ReadMessagePlainText(control, "msg-stream") != "# C" || catchUpCount != 0)
                {
                    return;
                }

                catchUpCount++;
                fakeSession.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
                Dispatcher.UIThread.Post(
                    () => inputCheckpoint.TrySetResult((
                        ReadMessagePlainText(control, "msg-stream"),
                        ReadNonPublicField<long>(control, "_presentationDiagnosticSequence"))),
                    DispatcherPriority.Input);
            };

            control.IsVisible = true;
            var currentC = await renderer.WaitForStartAsync("# C");
            var checkpoint = await inputCheckpoint.Task.WaitAsync(TimeSpan.FromSeconds(2));

            Assert.Equal("# C", checkpoint.Text);
            Assert.Equal(1, catchUpCount);
             Assert.True(checkpoint.PresentationSequence > initialPresentationSequence);
            Assert.False(staleA.IsCompleted);
            Assert.Equal("Urgent tool state", ReadStringProperty(control.DataContext!, "StatusText"));
            Assert.Equal(2, fakeSession.TranscriptPresentationAttachCallCount);
            Assert.Equal(1, fakeSession.TranscriptPresentationDetachCallCount);

            await WaitUntilAsync(
                () => ReadNonPublicField<long>(control, "_presentationDiagnosticSequence") > checkpoint.PresentationSequence,
                TimeSpan.FromSeconds(2));

            staleA.Complete();
            await renderer.WaitForActiveRenderCountAsync(1);
            Assert.Equal("# C", ReadMessagePlainText(control, "msg-stream"));
            Assert.DoesNotContain(
                ReadBlocks(ReadViewModelMessages(control).Single()),
                block => string.Equals(ReadStringProperty(block, "DisplayText"), "A", StringComparison.Ordinal));

            currentC.Complete();
            await WaitUntilAsync(
                () => ReadBlocks(ReadViewModelMessages(control).Single())
                    .Any(block => string.Equals(ReadStringProperty(block, "DisplayText"), "C", StringComparison.Ordinal)),
                TimeSpan.FromSeconds(2));

            Assert.Equal("# C", ReadMessagePlainText(control, "msg-stream"));
            Assert.Equal(1, catchUpCount);
            Assert.Equal(["# A", "# C"], renderer.StartedMarkdown);
            Assert.Equal("Urgent tool state", ReadStringProperty(control.DataContext!, "StatusText"));

            }
            finally
            {
                await renderer.ReleaseAllAndDrainAsync();
            }

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task HistoryTaskActivitySyncUsesBackgroundMarkdownAndTerminalTransitionReusesAcceptedResult()
    {
        await _session.Dispatch(async () =>
        {
            var renderer = new ControlledControlMarkdownRenderer();
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Running, "Streaming");
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsMarkdown = true };
            fakeSession.Messages =
            [
                CreateTestMessage(
                    "msg-stream",
                    TurnInlayMessageRole.Assistant,
                    [new TurnInlayTextMessagePart("# A", TurnInlayTextFormat.Markdown)]),
            ];
            fakeSession.SetSemanticRows(("msg-stream", TurnInlayTranscriptSemanticRowKind.Ordinary, null));
            var control = new AgentSessionView(renderer.Render) { Session = fakeSession };
            await using var mount = MountControlForPresentation(control, fakeSession);

            try
            {
                var first = await renderer.WaitForStartAsync("# A");
            Assert.False(first.StartedOnUiThread);
            await WaitUntilAsync(() => ReadViewModelMessages(control).Count() == 1, TimeSpan.FromSeconds(2));
            Assert.Empty(ReadBlocks(ReadViewModelMessages(control).Single()));
            first.Complete();
            await WaitUntilAsync(
                () => ReadBlocks(ReadViewModelMessages(control).Single())
                    .Any(block => string.Equals(ReadStringProperty(block, "DisplayText"), "A", StringComparison.Ordinal)),
                TimeSpan.FromSeconds(2));

            var current = fakeSession.Messages.Single();
            fakeSession.Messages =
            [
                current with
                {
                    Parts =
                    [
                        new TurnInlayTextMessagePart("# B", TurnInlayTextFormat.Markdown),
                        new TurnInlayToolMessagePart("call-stream", "todowrite", TurnInlayToolStatus.Running, "Streaming tool", "second", null),
                    ],
                },
            ];
            fakeSession.TodoItems = [new TurnInlayTodoItem("Second", TurnInlayTodoStatus.InProgress, TurnInlayTodoPriority.High)];
            fakeSession.SetSemanticRows(("msg-stream", TurnInlayTranscriptSemanticRowKind.Ordinary, null));
            fakeSession.SetToolActivitiesForTest(
            [
                new TurnInlayToolActivity("call-stream", "todowrite", TurnInlayToolStatus.Running, "Streaming tool", "second", DateTimeOffset.UtcNow)
                {
                    SourceMessageId = "msg-stream",
                },
            ]);

            var second = await renderer.WaitForStartAsync("# B");
            Assert.False(second.StartedOnUiThread);
            Assert.Contains(
                ReadBlocks(ReadViewModelMessages(control).Single()),
                block => string.Equals(ReadStringProperty(block, "DisplayText"), "A", StringComparison.Ordinal));
            Assert.DoesNotContain(
                ReadBlocks(ReadViewModelMessages(control).Single()),
                block => string.Equals(ReadStringProperty(block, "DisplayText"), "# B", StringComparison.Ordinal));
            second.Complete();
            await WaitUntilAsync(
                () => ReadBlocks(ReadViewModelMessages(control).Single())
                    .Any(block => string.Equals(ReadStringProperty(block, "DisplayText"), "B", StringComparison.Ordinal)),
                TimeSpan.FromSeconds(2));

            fakeSession.Messages =
            [
                fakeSession.Messages.Single() with
                {
                    Metadata = fakeSession.Messages.Single().Metadata with { CompletedAt = DateTimeOffset.UtcNow },
                },
            ];
            fakeSession.SetStateForTest(
                TurnInlaySessionState.Ready,
                "Ready",
                TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.State);
            await WaitUntilAsync(
                () => ReadStringProperty(control.DataContext!, "StatusText") == "Ready"
                    && ReadBlocks(ReadViewModelMessages(control).Single())
                        .Any(block => string.Equals(ReadStringProperty(block, "DisplayText"), "B", StringComparison.Ordinal)),
                TimeSpan.FromSeconds(2));

                Assert.Equal(2, renderer.StartCount);
            }
            finally
            {
                await renderer.ReleaseAllAndDrainAsync();
            }

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TwoContinuouslyReplenishedControlsYieldToInputAndBothReachLatestState()
    {
        await _session.Dispatch(async () =>
        {
            var firstSession = FakeSession.CreateReady("first-session");
            firstSession.Messages = [CreateTestMessage("first-message", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("first-0")])];
            var secondSession = FakeSession.CreateReady("second-session");
            secondSession.Messages = [CreateTestMessage("second-message", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("second-0")])];
            var firstControl = new AgentSessionView { Session = firstSession };
            var secondControl = new AgentSessionView { Session = secondSession };
            var grid = new Grid { RowDefinitions = new RowDefinitions("*,*") };
            Grid.SetRow(secondControl, 1);
            grid.Children.Add(firstControl);
            grid.Children.Add(secondControl);
            await using var mount = MountControlsForPresentation(
                grid,
                [firstControl, secondControl],
                firstSession,
                secondSession);
            await WaitUntilAsync(
                () => ReadMessagePlainText(firstControl, "first-message") == "first-0"
                    && ReadMessagePlainText(secondControl, "second-message") == "second-0",
                TimeSpan.FromSeconds(2));

            var applyCount = 0;
            var latestAppliedRevision = new Dictionary<string, int>(StringComparer.Ordinal);
            var inputCheckpoint = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            AttachReplenisher(firstControl, firstSession, "first-message", "first");
            AttachReplenisher(secondControl, secondSession, "second-message", "second");

            firstSession.UpdateTailText("first-1");
            secondSession.UpdateTailText("second-1");

            Assert.Equal(1, await inputCheckpoint.Task.WaitAsync(TimeSpan.FromSeconds(2)));
            await WaitUntilAsync(
                () => ReadMessagePlainText(firstControl, "first-message") == "first-4"
                    && ReadMessagePlainText(secondControl, "second-message") == "second-4",
                TimeSpan.FromSeconds(2));
            Assert.Equal(8, applyCount);

            return true;

            void AttachReplenisher(AgentSessionView control, FakeSession session, string messageId, string prefix)
            {
                var message = Assert.IsAssignableFrom<INotifyPropertyChanged>(ReadViewModelMessages(control).Single());
                message.PropertyChanged += (_, _) =>
                {
                    var text = ReadMessagePlainText(control, messageId);
                    if (!text.StartsWith(prefix + "-", StringComparison.Ordinal)
                        || !int.TryParse(text[(prefix.Length + 1)..], out var revision)
                        || revision == 0)
                    {
                        return;
                    }

                    if (latestAppliedRevision.TryGetValue(prefix, out var latest) && revision <= latest)
                    {
                        return;
                    }

                    latestAppliedRevision[prefix] = revision;
                    applyCount++;
                    if (revision < 4)
                    {
                        session.UpdateTailText($"{prefix}-{revision + 1}");
                        Assert.True(ReadNonPublicField<bool>(control, "_backgroundSyncQueued"));
                    }

                    if (applyCount == 1)
                    {
                        Dispatcher.UIThread.Post(
                            () => inputCheckpoint.TrySetResult(applyCount),
                            DispatcherPriority.Input);
                    }
                };
            }
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task DetachedMixedUrgentScopeKeepsOutputsLiveWithoutConsumingLatestTranscriptCatchUp()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady("hidden-session");
            fakeSession.Messages = [CreateTestMessage("msg-initial", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("initial")])];
            var control = new AgentSessionView { Session = fakeSession };

            Assert.Empty(ReadViewModelMessages(control));
            Assert.NotEqual(AgentSessionViewSyncScope.None, ReadNonPublicField<AgentSessionViewSyncScope>(control, "_transcriptPresentationPendingScope"));

            await using var mount = MountControlForPresentation(control, fakeSession);
            await WaitUntilAsync(() => ReadMessagePlainText(control, "msg-initial") == "initial", TimeSpan.FromSeconds(2));
            mount.Window.Content = null;
            await WaitUntilAsync(
                () => ReadNonPublicField<AgentSessionViewPresentationLifetime?>(control, "_transcriptPresentationLifetime") is null,
                TimeSpan.FromSeconds(2));
            var hiddenPresentationSequence = ReadNonPublicField<long>(control, "_presentationDiagnosticSequence");
            var hiddenScrollSequence = ReadNonPublicField<long>(control, "_transcriptScrollDiagnosticSequence");

            fakeSession.ApplyCombinedTranscriptAndApprovalChange("msg-latest", "latest", "approval-hidden");
            fakeSession.UpdateTitle("Hidden title");
            await WaitUntilAsync(
                () => control.HasUnreadOperatorInput
                    && ReadStringProperty(control.DataContext!, "TitleText") == "Hidden title"
                    && ReadBoolProperty(control.DataContext!, "HasPendingApproval"),
                TimeSpan.FromSeconds(2));

            Assert.Empty(ReadViewModelMessages(control));
            Assert.Equal(string.Empty, ReadMessagePlainText(control, "msg-latest"));
            Assert.NotEqual(AgentSessionViewSyncScope.None, ReadNonPublicField<AgentSessionViewSyncScope>(control, "_transcriptPresentationPendingScope"));
            Assert.Equal(hiddenPresentationSequence, ReadNonPublicField<long>(control, "_presentationDiagnosticSequence"));
            Assert.Equal(hiddenScrollSequence, ReadNonPublicField<long>(control, "_transcriptScrollDiagnosticSequence"));

            mount.Window.Content = control;
            await WaitUntilAsync(() => ReadMessagePlainText(control, "msg-latest") == "latest", TimeSpan.FromSeconds(2));
            Assert.Equal(AgentSessionViewSyncScope.None, ReadNonPublicField<AgentSessionViewSyncScope>(control, "_transcriptPresentationPendingScope"));
            Assert.True(control.HasUnreadOperatorInput);
            Assert.True(ReadBoolProperty(control.DataContext!, "HasPendingApproval"));

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptOnlySessionChangeFromUiThreadYieldsToInputPriorityBeforeApplying()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady();
            fakeSession.Messages =
            [
                CreateTestMessage("msg-stream", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("initial")]),
            ];
            var control = new AgentSessionView { Session = fakeSession };
            await using var mount = MountControlForPresentation(control, fakeSession);
            await WaitUntilAsync(() => ReadMessagePlainText(control, "msg-stream") == "initial", TimeSpan.FromSeconds(2));

            fakeSession.UpdateTailText("updated");
            var inputCheckpoint = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            Dispatcher.UIThread.Post(
                () => inputCheckpoint.SetResult(ReadMessagePlainText(control, "msg-stream")),
                DispatcherPriority.Input);

            Assert.Equal("initial", await inputCheckpoint.Task.WaitAsync(TimeSpan.FromSeconds(2)));
            await WaitUntilAsync(() => ReadMessagePlainText(control, "msg-stream") == "updated", TimeSpan.FromSeconds(2));

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task UrgentScopeEscalatesAheadOfInputWhenBackgroundTranscriptPumpIsPending()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady();
            fakeSession.Messages =
            [
                CreateTestMessage("msg-stream", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("initial")]),
            ];
            var control = new AgentSessionView { Session = fakeSession };
            await using var mount = MountControlForPresentation(control, fakeSession);
            await WaitUntilAsync(() => ReadMessagePlainText(control, "msg-stream") == "initial", TimeSpan.FromSeconds(2));

            fakeSession.UpdateTailText("updated");
            fakeSession.ReplacePendingApproval("approval-urgent");
            var inputCheckpoint = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Dispatcher.UIThread.Post(
                () => inputCheckpoint.SetResult(ReadBoolProperty(control.DataContext!, "HasPendingApproval")),
                DispatcherPriority.Input);

            Assert.True(await inputCheckpoint.Task.WaitAsync(TimeSpan.FromSeconds(2)));

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task ReentrantTranscriptChangeDuringStateSyncAppliesAfterYieldBoundary()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady();
            fakeSession.Messages =
            [
                CreateTestMessage("msg-stream", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("initial")]),
            ];
            var control = new AgentSessionView { Session = fakeSession };
            await using var mount = MountControlForPresentation(control, fakeSession);
            await WaitUntilAsync(() => ReadMessagePlainText(control, "msg-stream") == "initial", TimeSpan.FromSeconds(2));

            var inputCheckpoint = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var raised = false;
            control.SessionStateChanged += (_, _) =>
            {
                if (raised)
                {
                    return;
                }

                raised = true;
                fakeSession.UpdateTailText("reentrant");
                Dispatcher.UIThread.Post(
                    () => inputCheckpoint.SetResult(ReadMessagePlainText(control, "msg-stream")),
                    DispatcherPriority.Input);
            };

            fakeSession.SetStateForTest(TurnInlaySessionState.Running, "Running");

            Assert.Equal("initial", await inputCheckpoint.Task.WaitAsync(TimeSpan.FromSeconds(2)));
            await WaitUntilAsync(() => ReadMessagePlainText(control, "msg-stream") == "reentrant", TimeSpan.FromSeconds(2));

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public void StoragePickerStartPathUsesExistingCurrentTextBeforeHome()
    {
        using var workspace = TemporaryDirectory.Create();

        var startPath = TurnInlayStoragePickerStartLocations.ResolveExistingDirectoryStartPath(workspace.Path);

        Assert.Equal(Path.GetFullPath(workspace.Path), startPath);
    }

    [Fact]
    public void StoragePickerStartPathFallsBackToCurrentPlatformHomeWhenTextIsInvalid()
    {
        using var workspace = TemporaryDirectory.Create();
        var userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert.True(Directory.Exists(userHome));

        var startPath = TurnInlayStoragePickerStartLocations.ResolveExistingDirectoryStartPath(Path.Combine(workspace.Path, "missing"));

        Assert.Equal(Path.GetFullPath(userHome), startPath);
    }

    [Fact]
    public async Task StoragePickerStartLocationRetriesHomeWhenPreferredFolderResolverFails()
    {
        using var workspace = TemporaryDirectory.Create();
        var userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert.True(Directory.Exists(userHome));
        var requestedPaths = new List<string>();

        var startLocation = await TurnInlayStoragePickerStartLocations.ResolveExistingDirectoryStartLocationAsync(workspace.Path, ResolveFolderAsync);

        Assert.Null(startLocation);
        Assert.Equal(new[] { Path.GetFullPath(workspace.Path), Path.GetFullPath(userHome) }, requestedPaths);

        Task<IStorageFolder?> ResolveFolderAsync(string path)
        {
            requestedPaths.Add(Path.GetFullPath(path));
            if (requestedPaths.Count == 1)
            {
                throw new InvalidOperationException("preferred folder cannot be resolved by storage provider");
            }

            return Task.FromResult<IStorageFolder?>(null);
        }
    }

    [Fact]
    public void WorkspaceBrowseAvailabilityUsesFolderPickerCapability()
    {
        Assert.False(AgentSessionView.CanUseWorkspaceFolderPicker(canApply: false, canPickFolder: true));
        Assert.False(AgentSessionView.CanUseWorkspaceFolderPicker(canApply: true, canPickFolder: false));
        Assert.True(AgentSessionView.CanUseWorkspaceFolderPicker(canApply: true, canPickFolder: true));
    }

    [Fact]
    public async Task AutomaticControlStartsInBackgroundWithoutBlockingComposer()
    {
        await _session.Dispatch(async () =>
        {
            using var workspace = TemporaryDirectory.Create();
            var startupCount = 0;
            var startupRelease = new TaskCompletionSource<ITurnInlaySession>(TaskCreationOptions.RunContinuationsAsynchronously);
            var control = new AgentSessionView
            {
                WorkspacePath = workspace.Path,
            };
            SetNonPublicField(
                control,
                "_startBuiltInSessionAsync",
                new Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions, CancellationToken, Task<ITurnInlaySession>>((configuration, _, _, _) =>
                {
                    Interlocked.Increment(ref startupCount);
                    Assert.Equal(Path.GetFullPath(workspace.Path), configuration.WorkspacePath);
                    Assert.False(configuration.CreateSessionOnStart);
                    return startupRelease.Task;
                }));
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            window.Show();
            await WaitUntilAsync(() => startupCount == 1, TimeSpan.FromSeconds(2));

            var chromeRoot = control.FindControl<Grid>("ChromeRoot");
            var overlay = control.FindControl<Grid>("StartupOverlay");
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var submit = control.FindControl<Button>("SubmitButton");
            var contextSize = control.FindControl<TextBlock>("ContextSizeTextBlock");

            Assert.NotNull(chromeRoot);
            Assert.NotNull(overlay);
            Assert.NotNull(composer);
            Assert.NotNull(submit);
            Assert.NotNull(contextSize);
            Assert.False(overlay!.IsHitTestVisible);
            Assert.True(chromeRoot!.IsEnabled);
            Assert.True(chromeRoot.IsHitTestVisible);
            Assert.True(composer!.IsEnabled);
            composer.Text = "hello";
            await WaitUntilAsync(() => submit!.IsEnabled, TimeSpan.FromSeconds(2));
            Assert.True(submit!.IsEnabled);
            Assert.Equal("--", contextSize!.Text);

            startupRelease.SetResult(FakeSession.CreateRuntimeReadyNoActiveSession());
            await WaitUntilAsync(() => ReadNonPublicField<ITurnInlaySession?>(control, "_activeSession") is not null, TimeSpan.FromSeconds(2));
            window.Close();
            await control.ResetAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PendingInteractionStateChangedTracksBuiltInMonitorSessionWithoutActionableApproval()
    {
        await _session.Dispatch(async () =>
        {
            using var workspace = TemporaryDirectory.Create();
            var runtimeSession = FakeSession.CreateReady("ses-internal");
            var pendingStates = new List<(bool Approval, bool Question)>();
            var actionableApprovalRequests = 0;
            var control = new AgentSessionView
            {
                StartupMode = AgentSessionViewStartupMode.HostManaged,
                InteractionMode = AgentSessionViewInteractionMode.Monitor,
                RuntimeConfiguration = new TurnInlayRuntimeConfiguration
                {
                    WorkspacePath = workspace.Path,
                },
            };
            control.PendingInteractionStateChanged += (_, args) =>
                pendingStates.Add((args.HasPendingApprovalRequest, args.HasPendingQuestionRequest));
            control.ApprovalRequested += (_, _) => actionableApprovalRequests++;
            SetNonPublicField(
                control,
                "_startBuiltInSessionAsync",
                new Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions, CancellationToken, Task<ITurnInlaySession>>((_, _, _, _) => Task.FromResult<ITurnInlaySession>(runtimeSession)));

            await control.StartAsync();

            Assert.Null(control.Session);
            Assert.Same(runtimeSession, ReadNonPublicField<ITurnInlaySession?>(control, "_activeSession"));

            runtimeSession.ReplacePendingApproval("approval-internal");
            await WaitUntilAsync(() => pendingStates.Any(state => state.Approval && !state.Question), TimeSpan.FromSeconds(2));

            Assert.Equal(0, actionableApprovalRequests);

            await runtimeSession.RespondToApprovalAsync(new TurnInlayApprovalDecision("approval-internal", TurnInlayApprovalReply.Once));
            await WaitUntilAsync(() => pendingStates.Count > 0 && !pendingStates[^1].Approval && !pendingStates[^1].Question, TimeSpan.FromSeconds(2));

            Assert.Equal(0, actionableApprovalRequests);

            await control.ResetAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AutomaticStartupFailureShowsActionableWorkspaceSelectorErrorAndRaisesError()
    {
        await _session.Dispatch(async () =>
        {
            using var workspace = TemporaryDirectory.Create();
            var raisedErrors = new List<string>();
            var control = new AgentSessionView
            {
                WorkspacePath = workspace.Path,
            };
            control.ErrorRaised += (_, args) => raisedErrors.Add(args.Message);
            SetNonPublicField(
                control,
                "_startBuiltInSessionAsync",
                new Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions, CancellationToken, Task<ITurnInlaySession>>((_, _, _, _) =>
                    throw new InvalidOperationException("provider credentials missing")));
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitUntilAsync(() => raisedErrors.Count == 1, TimeSpan.FromSeconds(2));

            var selector = control.FindControl<TurnInlayWorkspaceSelector>("WorkspaceSelector");
            Assert.NotNull(selector);
            Assert.Equal("Startup failed", ReadStringProperty(ReadNonPublicField<object>(control, "_viewModel"), "StatusText"));
            Assert.Contains("provider credentials missing", selector!.StatusText, StringComparison.Ordinal);
            Assert.Contains("Change workspace", selector.StatusText, StringComparison.Ordinal);
            Assert.True(selector.IsStatusError);
            Assert.Contains("provider credentials missing", raisedErrors[0], StringComparison.Ordinal);
            Assert.True(control.FindControl<Border>("SessionErrorCard")!.IsEffectivelyVisible);
            Assert.Contains("provider credentials missing", control.FindControl<SelectableTextBlock>("SessionErrorText")!.Text, StringComparison.Ordinal);
            var selectorStatus = selector.FindControl<TextBlock>("StatusTextBlock");
            var homeButton = selector.FindControl<Button>("HomeButton");
            var browseButton = selector.FindControl<Button>("BrowseButton");
            var cancelButton = selector.FindControl<Button>("CancelButton");
            Assert.NotNull(selectorStatus);
            Assert.Contains("error", selectorStatus!.Classes);
            await WaitForLayoutAsync(2);
            Assert.Equal(selector.StatusText, ToolTip.GetTip(selectorStatus));
            Assert.Equal("Shows workspace availability, picker errors, and startup validation guidance.", AutomationProperties.GetHelpText(selectorStatus));
            AssertBrushColor(selectorStatus.Foreground, "#FFB7C8", "Workspace selector error status foreground");
            Assert.Equal("Replace the editor path with the current user's home directory.", AutomationProperties.GetHelpText(homeButton!));
            Assert.Equal("Open the host folder picker to select an existing workspace directory.", AutomationProperties.GetHelpText(browseButton!));
            Assert.Equal("Close the workspace editor without changing the current workspace.", AutomationProperties.GetHelpText(cancelButton!));

            window.Close();
            await control.ResetAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HostProvidedSessionKeepsWorkspaceSelectorReadOnlyAndCannotSwitchWorkspace()
    {
        await _session.Dispatch(async () =>
        {
            using var initialWorkspace = TemporaryDirectory.Create();
            using var replacementWorkspace = TemporaryDirectory.Create();
            var startupCount = 0;
            var hostSession = FakeSession.CreateRuntimeReadyNoActiveSession();
            var control = new AgentSessionView
            {
                WorkspacePath = initialWorkspace.Path,
            };
            SetNonPublicField(
                control,
                "_startBuiltInSessionAsync",
                new Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions, CancellationToken, Task<ITurnInlaySession>>((_, _, _, _) =>
                {
                    startupCount++;
                    return Task.FromResult<ITurnInlaySession>(FakeSession.CreateRuntimeReadyNoActiveSession());
                }));
            var selector = control.FindControl<TurnInlayWorkspaceSelector>("WorkspaceSelector");
            Assert.NotNull(selector);

            InvokeNonPublicHandler(control, "OnWorkspaceChangeClick", null, EventArgs.Empty);
            Assert.True(selector!.IsEditing);

            control.Session = hostSession;
            selector.EditorPath = replacementWorkspace.Path;
            var applyMethod = typeof(AgentSessionView).GetMethod("ApplyWorkspacePathAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(applyMethod);
            await (Task)applyMethod!.Invoke(control, null)!;

            Assert.False(selector.IsEditing);
            Assert.False(selector.CanChange);
            Assert.False(selector.CanUseHome);
            Assert.False(selector.CanBrowse);
            Assert.False(selector.CanApply);
            Assert.Same(hostSession, control.Session);
            Assert.Same(hostSession, ReadNonPublicField<ITurnInlaySession?>(control, "_activeSession"));
            Assert.Equal(initialWorkspace.Path, control.WorkspacePath);
            Assert.Equal(0, startupCount);
            Assert.Contains("host-provided session", selector.StatusText, StringComparison.Ordinal);

            await control.ResetAsync();
            await hostSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AutomaticFirstSubmitRevalidatesWorkspaceAfterRuntimeReadyStartup()
    {
        await _session.Dispatch(async () =>
        {
            using var workspace = TemporaryDirectory.Create();
            var runtimeSession = FakeSession.CreateRuntimeReadyNoActiveSession();
            var startupCount = 0;
            var control = new AgentSessionView
            {
                WorkspacePath = workspace.Path,
            };
            SetNonPublicField(
                control,
                "_startBuiltInSessionAsync",
                new Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions, CancellationToken, Task<ITurnInlaySession>>((_, _, _, _) =>
                {
                    startupCount++;
                    return Task.FromResult<ITurnInlaySession>(runtimeSession);
                }));
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitUntilAsync(() => ReadNonPublicField<ITurnInlaySession?>(control, "_activeSession") is not null, TimeSpan.FromSeconds(2));
            Directory.Delete(workspace.Path, recursive: true);

            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => control.SubmitPromptAsync("first prompt after startup"));

            var selector = control.FindControl<TurnInlayWorkspaceSelector>("WorkspaceSelector");
            Assert.NotNull(selector);
            Assert.Equal(1, startupCount);
            Assert.Equal(0, runtimeSession.SubmitAsyncCallCount);
            Assert.Contains("Workspace path must be an existing directory", error.Message, StringComparison.Ordinal);
            Assert.Contains("workspace menu", error.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Workspace path must be an existing directory", selector!.StatusText, StringComparison.Ordinal);
            Assert.Contains("workspace menu", selector.StatusText, StringComparison.OrdinalIgnoreCase);
            Assert.True(selector.IsStatusError);

            window.Close();
            await control.ResetAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StartupOverlayPowerAffordanceIsRealAccessibleButtonAndRaisesStartupRequestedFromKeyboard()
    {
        await _session.Dispatch(async () =>
        {
            var requested = 0;
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged };
            control.StartupRequested += (_, _) => requested++;
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            window.Show();
            await WaitForLayoutAsync(2);

            var overlay = control.FindControl<Grid>("StartupOverlay");
            var startupButton = control.FindControl<Button>("StartupOverlayButton");
            Assert.NotNull(overlay);
            Assert.NotNull(startupButton);
            Assert.True(startupButton!.IsEnabled);
            Assert.True(startupButton.Focusable);
            Assert.Equal("Startup overlay", AutomationProperties.GetName(overlay!));
            Assert.Equal("Power icon", AutomationProperties.GetName(control.FindControl<ShapePath>("StartupPowerIcon")!));
            Assert.Equal("Not started", control.FindControl<TextBlock>("StartupOverlayTitleTextBlock")!.Text);
            Assert.Equal("Start session", AutomationProperties.GetName(startupButton));
            Assert.Equal("Requests session startup.", AutomationProperties.GetHelpText(startupButton));
            await WaitUntilAsync(() => startupButton.IsFocused, TimeSpan.FromSeconds(2));

            startupButton.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });

            Assert.Equal(1, requested);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StartAsyncShowsStartupOverlayUntilBuiltInSessionBinds()
    {
        await _session.Dispatch(async () =>
        {
            var started = new TaskCompletionSource<ITurnInlaySession>(TaskCreationOptions.RunContinuationsAsynchronously);
            var fakeSession = FakeSession.CreateRuntimeReadyNoActiveSession();
            using var workspace = TemporaryDirectory.Create();
            var control = new AgentSessionView
            {
                StartupMode = AgentSessionViewStartupMode.HostManaged,
                RuntimeConfiguration = new TurnInlayRuntimeConfiguration
                {
                    WorkspacePath = workspace.Path,
                },
            };
            SetNonPublicField(
                control,
                "_startBuiltInSessionAsync",
                new Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions, CancellationToken, Task<ITurnInlaySession>>((_, _, _, _) => started.Task));
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            window.Show();
            var startTask = control.StartAsync();
            await WaitUntilAsync(
                () => control.FindControl<Grid>("StartupSpinner")?.IsVisible == true,
                TimeSpan.FromSeconds(2));

            var chromeRoot = control.FindControl<Grid>("ChromeRoot");
            var overlay = control.FindControl<Grid>("StartupOverlay");
            var startupButton = control.FindControl<Button>("StartupOverlayButton");
            var snapshot = control.FindControl<Image>("StartupBackdropSnapshot");
            var powerIcon = control.FindControl<ShapePath>("StartupPowerIcon");
            var spinner = control.FindControl<Grid>("StartupSpinner");
            var title = control.FindControl<TextBlock>("StartupOverlayTitleTextBlock");

            Assert.NotNull(chromeRoot);
            Assert.NotNull(overlay);
            Assert.NotNull(startupButton);
            Assert.NotNull(snapshot);
            Assert.NotNull(powerIcon);
            Assert.NotNull(spinner);
            Assert.NotNull(title);
            Assert.True(overlay!.IsVisible);
            Assert.Equal(1, overlay.Opacity);
            Assert.True(overlay.IsHitTestVisible);
            Assert.False(startupButton!.IsEnabled);
            Assert.True(chromeRoot!.IsEnabled);
            Assert.False(chromeRoot.IsHitTestVisible);
            Assert.True(snapshot!.IsVisible);
            Assert.False(powerIcon!.IsVisible);
            Assert.True(spinner!.IsVisible);
            Assert.IsNotType<ProgressBar>(spinner);
            Assert.Null(control.FindControl<ProgressBar>("StartupProgressBar"));
            Assert.Equal("Starting…", title!.Text);

            started.SetResult(fakeSession);
            await startTask;
            Assert.False(powerIcon!.IsVisible);
            Assert.True(spinner!.IsVisible);
            Assert.Equal("Starting…", title!.Text);
            await WaitUntilAsync(() => overlay.Opacity == 0 && !overlay.IsHitTestVisible, TimeSpan.FromSeconds(2));
            Assert.True(chromeRoot.IsEnabled);
            Assert.True(chromeRoot.IsHitTestVisible);
            await WaitUntilAsync(() => !overlay.IsVisible, TimeSpan.FromSeconds(2));

            window.Close();
            await control.ResetAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StartAsyncAllowsManagedWslLinuxWorkspacePathWithoutHostLocalDirectory()
    {
        await _session.Dispatch(async () =>
        {
            var linuxWorkspacePath = $"/home/test/missing-{Guid.NewGuid():N}";
            Assert.False(Directory.Exists(linuxWorkspacePath));
            TurnInlayRuntimeConfiguration? observedConfiguration = null;
            var control = new AgentSessionView
            {
                StartupMode = AgentSessionViewStartupMode.HostManaged,
                RuntimeConfiguration = new TurnInlayRuntimeConfiguration
                {
                    WorkspacePath = linuxWorkspacePath,
                    AcquisitionKind = TurnInlayRuntimeAcquisitionKind.ManagedWsl,
                    ExecutionTarget = new TurnInlayRuntimeExecutionTarget(
                        TurnInlayRuntimeTargetKind.WslDistro,
                        "Ubuntu-24.04",
                        linuxWorkspacePath),
                },
            };
            SetNonPublicField(
                control,
                "_startBuiltInSessionAsync",
                new Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions, CancellationToken, Task<ITurnInlaySession>>((configuration, _, _, _) =>
                {
                    observedConfiguration = configuration;
                    return Task.FromResult<ITurnInlaySession>(FakeSession.CreateRuntimeReadyNoActiveSession());
                }));

            await control.StartAsync();

            Assert.NotNull(observedConfiguration);
            Assert.Equal(TurnInlayRuntimeAcquisitionKind.ManagedWsl, observedConfiguration!.AcquisitionKind);
            Assert.Equal(TurnInlayRuntimeTargetKind.WslDistro, observedConfiguration.ExecutionTarget?.Kind);
            Assert.Equal("Ubuntu-24.04", observedConfiguration.ExecutionTarget?.Authority);
            Assert.Equal(linuxWorkspacePath, observedConfiguration.ExecutionTarget?.WorkspacePath);

            await control.ResetAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StartAsyncRejectsInvalidManagedWslConfigurationBeforeSessionCreation()
    {
        await _session.Dispatch(async () =>
        {
            const string LinuxWorkspacePath = "/home/test/workspace";
            var cases = new[]
            {
                (
                    Name: "server endpoint",
                    Configuration: CreateManagedWslConfiguration(LinuxWorkspacePath) with
                    {
                        ServerEndpoint = new Uri("http://127.0.0.1:4096"),
                    },
                    ExpectedMessageFragment: "ServerEndpoint"),
                (
                    Name: "server workspace path",
                    Configuration: CreateManagedWslConfiguration(LinuxWorkspacePath) with
                    {
                        ServerWorkspacePath = LinuxWorkspacePath,
                    },
                    ExpectedMessageFragment: "ServerWorkspacePath"),
                (
                    Name: "missing authority",
                    Configuration: CreateManagedWslConfiguration(LinuxWorkspacePath) with
                    {
                        ExecutionTarget = new TurnInlayRuntimeExecutionTarget(
                            TurnInlayRuntimeTargetKind.WslDistro,
                            null,
                            LinuxWorkspacePath),
                    },
                    ExpectedMessageFragment: "authority"),
                (
                    Name: "relative Linux workspace path",
                    Configuration: CreateManagedWslConfiguration(LinuxWorkspacePath) with
                    {
                        ExecutionTarget = new TurnInlayRuntimeExecutionTarget(
                            TurnInlayRuntimeTargetKind.WslDistro,
                            "Ubuntu-24.04",
                            "relative/workspace"),
                    },
                    ExpectedMessageFragment: "absolute Linux workspace path"),
            };

            foreach (var testCase in cases)
            {
                var startupCount = 0;
                var control = new AgentSessionView
                {
                    StartupMode = AgentSessionViewStartupMode.HostManaged,
                    RuntimeConfiguration = testCase.Configuration,
                };
                SetNonPublicField(
                    control,
                    "_startBuiltInSessionAsync",
                    new Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions, CancellationToken, Task<ITurnInlaySession>>((_, _, _, _) =>
                    {
                        startupCount++;
                        return Task.FromResult<ITurnInlaySession>(FakeSession.CreateRuntimeReadyNoActiveSession());
                    }));

                var error = await Assert.ThrowsAsync<InvalidOperationException>(() => control.StartAsync());

                Assert.Equal(0, startupCount);
                Assert.Contains(testCase.ExpectedMessageFragment, error.Message, StringComparison.OrdinalIgnoreCase);
                await control.ResetAsync();
            }

            return true;
        }, CancellationToken.None);

        static TurnInlayRuntimeConfiguration CreateManagedWslConfiguration(string linuxWorkspacePath)
        {
            return new TurnInlayRuntimeConfiguration
            {
                WorkspacePath = linuxWorkspacePath,
                AcquisitionKind = TurnInlayRuntimeAcquisitionKind.ManagedWsl,
                ExecutionTarget = new TurnInlayRuntimeExecutionTarget(
                    TurnInlayRuntimeTargetKind.WslDistro,
                    "Ubuntu-24.04",
                    linuxWorkspacePath),
            };
        }
    }

    [Fact]
    public async Task StartAsyncRejectsMissingLocalWorkspaceBeforeSessionCreation()
    {
        await _session.Dispatch(async () =>
        {
            var missingWorkspacePath = Path.Combine(Path.GetTempPath(), "TurnInlay.Controls.Tests", Guid.NewGuid().ToString("N"));
            Assert.False(Directory.Exists(missingWorkspacePath));
            var startupCount = 0;
            var control = new AgentSessionView
            {
                StartupMode = AgentSessionViewStartupMode.HostManaged,
                RuntimeConfiguration = new TurnInlayRuntimeConfiguration
                {
                    WorkspacePath = missingWorkspacePath,
                },
            };
            SetNonPublicField(
                control,
                "_startBuiltInSessionAsync",
                new Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions, CancellationToken, Task<ITurnInlaySession>>((_, _, _, _) =>
                {
                    startupCount++;
                    return Task.FromResult<ITurnInlaySession>(FakeSession.CreateRuntimeReadyNoActiveSession());
                }));

            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => control.StartAsync());

            Assert.Equal(0, startupCount);
            Assert.Contains("Workspace path must be an existing directory", error.Message, StringComparison.Ordinal);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DifferentControlsStartBuiltInSessionsConcurrently()
    {
        await _session.Dispatch(async () =>
        {
            const int ControlCount = 4;
            var entered = 0;
            var allEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseStartup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var workspaces = Enumerable.Range(0, ControlCount).Select(_ => TemporaryDirectory.Create()).ToArray();
            var controls = Enumerable.Range(0, ControlCount)
                .Select(index => new AgentSessionView
                {
                    StartupMode = AgentSessionViewStartupMode.HostManaged,
                    RuntimeConfiguration = new TurnInlayRuntimeConfiguration
                    {
                        WorkspacePath = workspaces[index].Path,
                    },
                })
                .ToArray();
            var sessions = controls
                .Select(_ => (ITurnInlaySession)FakeSession.CreateRuntimeReadyNoActiveSession())
                .ToArray();

            for (var index = 0; index < controls.Length; index++)
            {
                var session = sessions[index];
                SetNonPublicField(
                    controls[index],
                    "_startBuiltInSessionAsync",
                    new Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions, CancellationToken, Task<ITurnInlaySession>>(async (_, _, _, _) =>
                    {
                        if (Interlocked.Increment(ref entered) == ControlCount)
                        {
                            allEntered.SetResult();
                        }

                        await releaseStartup.Task.ConfigureAwait(false);
                        return session;
                    }));
            }

            var startTasks = controls.Select(control => control.StartAsync()).ToArray();
            await allEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));

            Assert.All(startTasks, task => Assert.False(task.IsCompleted));

            releaseStartup.SetResult();
            await Task.WhenAll(startTasks);

            var activeSessions = controls
                .Select(control => ReadNonPublicField<ITurnInlaySession?>(control, "_activeSession"))
                .ToArray();
            Assert.Equal(ControlCount, activeSessions.Distinct().Count());
            Assert.All(activeSessions, Assert.NotNull);

            foreach (var control in controls)
            {
                await control.ResetAsync();
            }

            foreach (var workspace in workspaces)
            {
                workspace.Dispose();
            }

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DifferentControlStartupFailureDoesNotBlockOtherConcurrentStarts()
    {
        await _session.Dispatch(async () =>
        {
            const int ControlCount = 3;
            var entered = 0;
            var allEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseStartup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var workspaces = Enumerable.Range(0, ControlCount).Select(_ => TemporaryDirectory.Create()).ToArray();
            var controls = Enumerable.Range(0, ControlCount)
                .Select(index => new AgentSessionView
                {
                    StartupMode = AgentSessionViewStartupMode.HostManaged,
                    RuntimeConfiguration = new TurnInlayRuntimeConfiguration
                    {
                        WorkspacePath = workspaces[index].Path,
                    },
                })
                .ToArray();

            for (var index = 0; index < controls.Length; index++)
            {
                var capturedIndex = index;
                SetNonPublicField(
                    controls[index],
                    "_startBuiltInSessionAsync",
                    new Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions, CancellationToken, Task<ITurnInlaySession>>(async (_, _, _, _) =>
                    {
                        if (Interlocked.Increment(ref entered) == ControlCount)
                        {
                            allEntered.SetResult();
                        }

                        await releaseStartup.Task.ConfigureAwait(false);
                        if (capturedIndex == 0)
                        {
                            throw new InvalidOperationException("first startup failed");
                        }

                        return FakeSession.CreateRuntimeReadyNoActiveSession();
                    }));
            }

            var startTasks = controls.Select(control => control.StartAsync()).ToArray();
            await allEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));
            releaseStartup.SetResult();

            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Task.WhenAll(startTasks));

            Assert.Equal("first startup failed", error.Message);
            Assert.Null(ReadNonPublicField<ITurnInlaySession?>(controls[0], "_activeSession"));
            Assert.NotNull(ReadNonPublicField<ITurnInlaySession?>(controls[1], "_activeSession"));
            Assert.NotNull(ReadNonPublicField<ITurnInlaySession?>(controls[2], "_activeSession"));

            foreach (var control in controls.Skip(1))
            {
                await control.ResetAsync();
            }

            foreach (var workspace in workspaces)
            {
                workspace.Dispose();
            }

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StartupOverlayUsesPolishedNonProgressBarSpinner()
    {
        await _session.Dispatch(async () =>
        {
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged };
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            window.Show();
            await WaitForLayoutAsync(2);

            var spinner = control.FindControl<Grid>("StartupSpinner");
            var track = control.FindControl<ShapeEllipse>("StartupSpinnerTrack");
            var arc = control.FindControl<ShapePath>("StartupSpinnerArc");
            var dot = control.FindControl<ShapeEllipse>("StartupSpinnerDot");

            Assert.NotNull(spinner);
            Assert.Null(control.FindControl<ProgressBar>("StartupProgressBar"));
            Assert.IsNotType<ProgressBar>(spinner!);
            Assert.Equal("Startup spinner", AutomationProperties.GetName(spinner));
            Assert.IsType<RotateTransform>(spinner.RenderTransform);
            Assert.Contains("startupSpinner", spinner.Classes);
            Assert.NotNull(track);
            Assert.NotNull(arc);
            Assert.NotNull(dot);
            Assert.NotNull(track!.Stroke);
            Assert.NotNull(arc!.Stroke);
            Assert.NotNull(dot!.Fill);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StartupOverlayUsesChromeSnapshotDefocusLayer()
    {
        await _session.Dispatch(async () =>
        {
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged };
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            window.Show();
            await WaitUntilAsync(
                () => control.FindControl<Image>("StartupBackdropSnapshot")?.Source is not null,
                TimeSpan.FromSeconds(2));

            var snapshot = control.FindControl<Image>("StartupBackdropSnapshot");
            var scrim = control.FindControl<Border>("StartupBackdropScrim");

            Assert.NotNull(snapshot);
            Assert.NotNull(scrim);
            Assert.Null(control.FindControl<ExperimentalAcrylicBorder>("StartupBlurLayer"));
            Assert.NotNull(snapshot!.Source);
            Assert.False(snapshot.IsHitTestVisible);
            Assert.False(scrim!.IsHitTestVisible);
            Assert.Equal(Stretch.Fill, snapshot.Stretch);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StartAsyncFailsWhenPreviewSessionIsAlreadySet()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateBaseline();
            var control = new AgentSessionView
            {
                HostBridge = null,
                RuntimeConfiguration = new TurnInlayRuntimeConfiguration
                {
                    WorkspacePath = "C:\\repo",
                },
                Session = fakeSession,
            };

            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => control.StartAsync());
            Assert.Contains("black-box mode", error.Message, StringComparison.Ordinal);

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ActiveSessionIdIsNullForRuntimeReadySessionWithoutUpstreamSession()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRuntimeReadyNoActiveSession();
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };

            Assert.Null(control.ActiveSessionId);

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HasRecordedUserMessageFollowsTranscriptUserMessages()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRuntimeReadyNoActiveSession();
            fakeSession.Messages =
            [
                new TurnInlayMessage(
                    "msg-assistant",
                    TurnInlayMessageRole.Assistant,
                    DateTimeOffset.UtcNow,
                    [new TurnInlayTextMessagePart("Ready")],
                    new TurnInlayMessageMetadata(null, null),
                    Array.Empty<TurnInlayDiagnosticItem>(),
                    TurnInlayMessageActionAvailability.None),
            ];
            var changes = 0;
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            control.RecordedUserMessageStateChanged += (_, _) => changes++;
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            window.Show();
            await WaitForLayoutAsync(4);

            Assert.False(control.HasRecordedUserMessage);
            Assert.Equal(0, changes);

            fakeSession.Messages = fakeSession.Messages
                .Append(new TurnInlayMessage(
                    "msg-user",
                    TurnInlayMessageRole.User,
                    DateTimeOffset.UtcNow,
                    [new TurnInlayTextMessagePart("First prompt")],
                    new TurnInlayMessageMetadata(null, null),
                    Array.Empty<TurnInlayDiagnosticItem>(),
                    TurnInlayMessageActionAvailability.None))
                .ToArray();
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitForLayoutAsync(4);

            Assert.True(control.HasRecordedUserMessage);
            Assert.Equal(1, changes);

            fakeSession.Messages = Array.Empty<TurnInlayMessage>();
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitForLayoutAsync(4);

            Assert.False(control.HasRecordedUserMessage);
            Assert.Equal(2, changes);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ReplacingPreviewSessionRequiresResetAsync()
    {
        await _session.Dispatch(async () =>
        {
            var firstSession = FakeSession.CreateBaseline();
            var secondSession = FakeSession.CreateRich();
            var control = new AgentSessionView
            {
                Session = firstSession,
            };

            var error = Assert.Throws<InvalidOperationException>(() => control.Session = secondSession);
            Assert.Contains("ResetAsync", error.Message, StringComparison.Ordinal);

            await control.ResetAsync();
            control.Session = secondSession;

            Assert.Same(secondSession, control.Session);

            await control.ResetAsync();
            await firstSession.DisposeAsync();
            await secondSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AssigningSessionWhileOwnedBlackBoxSessionIsActiveFailsUntilResetAsyncCalled()
    {
        await _session.Dispatch(async () =>
        {
            var ownedSession = FakeSession.CreateBaseline();
            var hostSession = FakeSession.CreateRich();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged };

            BindOwnedSession(control, ownedSession);

            var error = Assert.Throws<InvalidOperationException>(() => control.Session = hostSession);
            Assert.Contains("ResetAsync", error.Message, StringComparison.Ordinal);

            await control.ResetAsync();
            control.Session = hostSession;

            Assert.Equal(1, ownedSession.DisposeAsyncCallCount);
            Assert.Same(hostSession, control.Session);

            await control.ResetAsync();
            await hostSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ResetAsyncDisposesOwnedSessionsAndClearsControlState()
    {
        await _session.Dispatch(async () =>
        {
            var ownedSession = FakeSession.CreateBaseline();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged };
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            BindOwnedSession(control, ownedSession);
            control.SetDraftText("draft text");
            window.Show();
            await WaitForLayoutAsync(4);
            Assert.True(control.HasRecordedUserMessage);
            var scrollViewer = GetTranscriptScrollViewer(control);
            InvokeNonPublicHandler(control, "BeginTranscriptUserScrollInput");
            SetNonPublicField(control, "_transcriptBottomLocked", false);
            SetNonPublicField(control, "_transcriptFollowQueued", true);
            SetNonPublicField(control, "_transcriptAnchorRestoreQueued", true);
            SetNonPublicField(control, "_pendingTranscriptDetailInteraction", new Button());
            SetNonPublicField(control, "_pendingTranscriptDetailAnchor", new Button());
            SetNonPublicField(control, "_hasPendingTranscriptDetailAnchorPoint", true);

            await control.ResetAsync();
            await WaitForLayoutAsync(4);
            await OpenSessionMenuAsync(control);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            var approvalCard = control.FindControl<Border>("ApprovalCard");
            var toolItems = control.FindControl<ItemsControl>("ToolActivityItems");
            var status = control.FindControl<TextBlock>("StatusTextBlock");
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var chromeRoot = control.FindControl<Grid>("ChromeRoot");
            var overlay = control.FindControl<Grid>("StartupOverlay");
            var powerIcon = control.FindControl<ShapePath>("StartupPowerIcon");

            Assert.Equal(1, ownedSession.DisposeAsyncCallCount);
            Assert.Null(control.Session);
            Assert.False(control.HasRecordedUserMessage);
            Assert.NotNull(transcript);
            Assert.NotNull(approvalCard);
            Assert.NotNull(toolItems);
            Assert.NotNull(status);
            Assert.NotNull(composer);
            Assert.NotNull(chromeRoot);
            Assert.NotNull(overlay);
            Assert.NotNull(powerIcon);
            Assert.NotNull(transcript!.ItemsSource);
            Assert.Empty((IEnumerable<object>)transcript.ItemsSource!);
            Assert.NotNull(toolItems!.ItemsSource);
            Assert.Empty((IEnumerable<object>)toolItems.ItemsSource!);
            Assert.False(approvalCard!.IsVisible);
            Assert.Equal("Not started", status!.Text);
            Assert.Equal("draft text", composer!.Text);
            Assert.True(overlay!.IsVisible);
            Assert.True(powerIcon!.IsVisible);
            Assert.True(chromeRoot!.IsEnabled);
            Assert.True(chromeRoot.IsHitTestVisible);
            AssertTranscriptInteractionStateReset(control);
            Assert.Equal(0, scrollViewer.Offset.Y);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ResetAsyncDoesNotDisposeHostProvidedSessions()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateBaseline();
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };

            await control.ResetAsync();

            Assert.Equal(0, fakeSession.DisposeAsyncCallCount);
            Assert.Null(control.Session);

            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ShutdownAsyncDisposesOwnedSessionsAndClearsControlState()
    {
        await _session.Dispatch(async () =>
        {
            var ownedSession = FakeSession.CreateBaseline();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged };
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            BindOwnedSession(control, ownedSession);
            control.SetDraftText("draft text");
            window.Show();
            await WaitForLayoutAsync(4);
            Assert.True(control.HasRecordedUserMessage);
            var scrollViewer = GetTranscriptScrollViewer(control);
            InvokeNonPublicHandler(control, "BeginTranscriptUserScrollInput");
            SetNonPublicField(control, "_transcriptBottomLocked", false);
            SetNonPublicField(control, "_transcriptFollowQueued", true);
            SetNonPublicField(control, "_transcriptAnchorRestoreQueued", true);
            SetNonPublicField(control, "_pendingTranscriptDetailInteraction", new Button());
            SetNonPublicField(control, "_pendingTranscriptDetailAnchor", new Button());
            SetNonPublicField(control, "_hasPendingTranscriptDetailAnchorPoint", true);

            await control.ShutdownAsync();
            await WaitForLayoutAsync(4);
            await OpenSessionMenuAsync(control);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            var status = control.FindControl<TextBlock>("StatusTextBlock");
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var overlay = control.FindControl<Grid>("StartupOverlay");

            Assert.Equal(1, ownedSession.DisposeAsyncCallCount);
            Assert.Null(control.Session);
            Assert.False(control.HasRecordedUserMessage);
            Assert.NotNull(transcript);
            Assert.NotNull(transcript!.ItemsSource);
            Assert.Empty((IEnumerable<object>)transcript.ItemsSource!);
            Assert.Equal("Not started", status!.Text);
            Assert.Equal("draft text", composer!.Text);
            Assert.True(overlay!.IsVisible);
            AssertTranscriptInteractionStateReset(control);
            Assert.Equal(0, scrollViewer.Offset.Y);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ShutdownAsyncDoesNotDisposeHostProvidedSessions()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateBaseline();
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };

            await control.ShutdownAsync();

            Assert.Equal(0, fakeSession.DisposeAsyncCallCount);
            Assert.Null(control.Session);

            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ShutdownAsyncCancelsInFlightStartupAndDisposesLateStartedSession()
    {
        await _session.Dispatch(async () =>
        {
            var startupEntered = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
            var startupReleased = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var shutdownCancelledStartup = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var fakeSession = FakeSession.CreateRuntimeReadyNoActiveSession();
            using var workspace = TemporaryDirectory.Create();
            var control = new AgentSessionView
            {
                StartupMode = AgentSessionViewStartupMode.HostManaged,
                RuntimeConfiguration = new TurnInlayRuntimeConfiguration
                {
                    WorkspacePath = workspace.Path,
                },
            };
            SetNonPublicField(
                control,
                "_startBuiltInSessionAsync",
                new Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions, CancellationToken, Task<ITurnInlaySession>>(async (_, _, _, token) =>
                {
                    startupEntered.SetResult(token);
                    using var registration = token.Register(() => shutdownCancelledStartup.TrySetResult(true));
                    await startupReleased.Task.ConfigureAwait(false);
                    return fakeSession;
                }));

            var startTask = control.StartAsync();
            var startupToken = await startupEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));

            var shutdownTask = control.ShutdownAsync();
            await shutdownCancelledStartup.Task.WaitAsync(TimeSpan.FromSeconds(2));
            Assert.True(startupToken.IsCancellationRequested);

            startupReleased.SetResult(true);
            await shutdownTask.WaitAsync(TimeSpan.FromSeconds(2));
            await Assert.ThrowsAsync<InvalidOperationException>(() => startTask);

            Assert.Equal(1, fakeSession.DisposeAsyncCallCount);
            Assert.Null(control.Session);
            Assert.Null(control.ActiveSessionId);

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => control.StartAsync());
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StaleApprovalCompletionAfterResetRebindDoesNotTargetNewSession()
    {
        await _session.Dispatch(async () =>
        {
            var hostBridge = new FakeHostBridge();
            var firstSession = FakeSession.CreateWithApproval("session-a", "approval-a");
            var secondSession = FakeSession.CreateWithApproval("session-b", "approval-b");
            var control = new AgentSessionView
            {
                HostBridge = hostBridge,
                RoutePendingRequestsToHostBridge = true,
                Session = firstSession,
            };

            var request = await hostBridge.WaitForApprovalRequestAsync().WaitAsync(TimeSpan.FromSeconds(2));
            Assert.Equal("approval-a", request.RequestId);

            await control.ResetAsync();
            control.HostBridge = null;
            control.Session = secondSession;
            hostBridge.CompleteApproval(new TurnInlayApprovalDecision("approval-a", TurnInlayApprovalReply.Once));
            await WaitForLayoutAsync(4);

            Assert.Null(firstSession.LastApprovalDecision);
            Assert.Null(secondSession.LastApprovalDecision);

            await control.ResetAsync();
            await firstSession.DisposeAsync();
            await secondSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StaleQuestionCompletionAfterResetRebindDoesNotTargetNewSession()
    {
        await _session.Dispatch(async () =>
        {
            var hostBridge = new FakeHostBridge();
            var firstSession = FakeSession.CreateWithQuestion("session-a", "question-a");
            var secondSession = FakeSession.CreateWithQuestion("session-b", "question-b");
            var control = new AgentSessionView
            {
                HostBridge = hostBridge,
                RoutePendingRequestsToHostBridge = true,
                Session = firstSession,
            };

            var request = await hostBridge.WaitForQuestionRequestAsync().WaitAsync(TimeSpan.FromSeconds(2));
            Assert.Equal("question-a", request.RequestId);

            await control.ResetAsync();
            control.HostBridge = null;
            control.Session = secondSession;
            hostBridge.CompleteQuestion(new TurnInlayQuestionResponse("question-a", [["continue"]]));
            await WaitForLayoutAsync(4);

            Assert.Null(firstSession.LastQuestionResponse);
            Assert.Null(secondSession.LastQuestionResponse);

            await control.ResetAsync();
            await firstSession.DisposeAsync();
            await secondSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ResetAsyncCancelsPendingHostBridgeApprovalAwait()
    {
        await _session.Dispatch(async () =>
        {
            var hostBridge = new FakeHostBridge();
            var fakeSession = FakeSession.CreateWithApproval("session-a", "approval-a");
            var control = new AgentSessionView
            {
                HostBridge = hostBridge,
                RoutePendingRequestsToHostBridge = true,
                Session = fakeSession,
            };

            await hostBridge.WaitForApprovalRequestAsync().WaitAsync(TimeSpan.FromSeconds(2));
            Assert.False(hostBridge.LastApprovalCancellationToken.IsCancellationRequested);

            await control.ResetAsync();

            Assert.True(hostBridge.LastApprovalCancellationToken.IsCancellationRequested);

            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ToolActivityRemainsVisibleForOwnedSessionPath()
    {
        await _session.Dispatch(async () =>
        {
            var ownedSession = FakeSession.CreateBaseline();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged };
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            BindOwnedSession(control, ownedSession);
            window.Show();
            await WaitForLayoutAsync(4);
            await OpenSessionMenuAsync(control);

            var toolItems = control.FindControl<ItemsControl>("ToolActivityItems");

            Assert.NotNull(toolItems);
            Assert.NotNull(toolItems!.ItemsSource);
            Assert.Single((IEnumerable<object>)toolItems.ItemsSource!);

            await control.ResetAsync();
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CompletedToolActivityDisappearsFromToolbarChips()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateBaseline();
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            window.Show();
            await WaitForLayoutAsync(4);
            await OpenSessionMenuAsync(control);

            var toolItems = control.FindControl<ItemsControl>("ToolActivityItems");
            Assert.NotNull(toolItems);
            Assert.Single((IEnumerable<object>)toolItems!.ItemsSource!);
            Assert.True(toolItems.IsVisible);

            fakeSession.CompleteToolActivities();
            await WaitForLayoutAsync(4);

            Assert.Empty((IEnumerable<object>)toolItems.ItemsSource!);
            Assert.False(toolItems.IsVisible);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ActiveToolActivityChipsRemainVisibleWithModelControls()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRichWithActiveTool();
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 540,
                Height = 700,
                Content = control,
            };

            window.Show();
            await WaitForLayoutAsync(4);
            await OpenSessionMenuAsync(control);

            var toolItems = control.FindControl<ItemsControl>("ToolActivityItems");
            var toolSection = control.FindControl<StackPanel>("ToolActivityMenuSection");
            Assert.NotNull(toolItems);
            Assert.NotNull(toolSection);
            Assert.True(IsEffectivelyVisible(toolSection!));
            Assert.True(toolItems!.IsVisible);
            Assert.Single((IEnumerable<object>)toolItems.ItemsSource!);
            Assert.True(toolItems.Bounds.Width > 0);
            Assert.True(IsEffectivelyVisible(toolItems));
            Assert.Contains(toolItems, toolSection!.GetVisualDescendants().OfType<ItemsControl>());

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(TurnInlaySessionState.Uninitialized)]
    [InlineData(TurnInlaySessionState.Initializing)]
    [InlineData(TurnInlaySessionState.Running)]
    [InlineData(TurnInlaySessionState.WaitingForTool)]
    [InlineData(TurnInlaySessionState.WaitingForApproval)]
    [InlineData(TurnInlaySessionState.Cancelling)]
    [InlineData(TurnInlaySessionState.Faulted)]
    [InlineData(TurnInlaySessionState.Disposed)]
    public async Task SubmitPromptAsyncRejectsBlockedSessionStates(TurnInlaySessionState state)
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(state);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };

            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => control.SubmitPromptAsync("Inspect the repo"));

            Assert.Contains(state.ToString(), error.Message, StringComparison.Ordinal);
            Assert.Equal(0, fakeSession.SubmitAsyncCallCount);

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SubmitPromptAsyncRejectsWhenUserInputIsDisabled()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var control = new AgentSessionView
            {
                Session = fakeSession,
                AllowUserInput = false,
            };

            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => control.SubmitPromptAsync("Inspect the repo"));

            Assert.Contains("disabled", error.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0, fakeSession.SubmitAsyncCallCount);

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StageContextAsyncDelegatesWithoutSubmittingPromptOrChangingDraft()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            control.SetDraftText("visible draft");

            await control.StageContextAsync(new TurnInlayStagedContext("hidden context") { Label = "Hidden" });

            Assert.Equal(1, fakeSession.StageContextAsyncCallCount);
            Assert.Equal("hidden context", fakeSession.LastStagedContext?.Text);
            Assert.Equal("Hidden", fakeSession.LastStagedContext?.Label);
            Assert.Equal(0, fakeSession.SubmitAsyncCallCount);
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.Equal("visible draft", composer?.Text);

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ContextHeaderIncludesPendingStagedContextEstimate()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            window.Show();
            await WaitForTranscriptAsync(control);
            var contextSize = control.FindControl<TextBlock>("ContextSizeTextBlock");
            Assert.Equal("4.1K (1%)", contextSize?.Text);

            await control.StageContextAsync(new TurnInlayStagedContext(new string('x', 8_000)) { Label = "Hidden" });
            await WaitUntilAsync(() => contextSize?.Text?.Contains("staged", StringComparison.Ordinal) == true, TimeSpan.FromSeconds(2));

            Assert.Equal("6.1K (+~2K staged) (1%)", contextSize!.Text);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ContextHeaderShowsStagedOnlyEstimateWithoutPrefix()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Ready, statusText: "Ready");
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            window.Show();
            await WaitForLayoutAsync(2);
            var contextSize = control.FindControl<TextBlock>("ContextSizeTextBlock");
            Assert.Equal("--", contextSize?.Text);

            await control.StageContextAsync(new TurnInlayStagedContext(new string('x', 8_000)) { Label = "Hidden" });
            await WaitUntilAsync(() => contextSize?.Text?.Contains("staged", StringComparison.Ordinal) == true, TimeSpan.FromSeconds(2));

            Assert.Equal("~2K staged", contextSize!.Text);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ContextHeaderUpdatesFromInputTokenDiagnosticOnTranscriptChange()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var currentModel = new TurnInlayModelSelection("openai", "gpt-5.4-mini-fast", "balanced");
            fakeSession.Messages = Array.Empty<TurnInlayMessage>();
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            window.Show();
            await WaitForLayoutAsync(2);
            var contextSize = control.FindControl<TextBlock>("ContextSizeTextBlock");
            Assert.Equal("--", contextSize?.Text);

            fakeSession.Messages =
            [
                new TurnInlayMessage(
                    "msg-input-tokens",
                    TurnInlayMessageRole.Assistant,
                    DateTimeOffset.UtcNow,
                    [new TurnInlayTextMessagePart("Done")],
                    new TurnInlayMessageMetadata(currentModel, "build"),
                    [new TurnInlayDiagnosticItem("input", "49152")],
                    TurnInlayMessageActionAvailability.Copy),
            ];
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.Transcript);

            await WaitUntilAsync(() => !string.Equals(contextSize?.Text, "--", StringComparison.Ordinal), TimeSpan.FromSeconds(2));
            Assert.Equal("49K (12%)", contextSize!.Text);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PromptSubmittedEventRaisedFromBackgroundCallerRunsOnUiThread()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var promptRaised = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            control.PromptSubmitted += (_, text) =>
                promptRaised.TrySetResult(Dispatcher.UIThread.CheckAccess() && string.Equals(text, "Inspect the repo", StringComparison.Ordinal));

            await Task.Run(() => control.SubmitPromptAsync("Inspect the repo"));

            Assert.True(await promptRaised.Task.WaitAsync(TimeSpan.FromSeconds(2)));
            Assert.Equal(1, fakeSession.SubmitAsyncCallCount);

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SessionLifecycleEventsRaisedFromBackgroundSessionChangeRunOnUiThreadInOrder()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRuntimeReadyNoActiveSession();
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var stateRaised = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var approvalRaised = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var eventOrder = new List<string>();

            control.SessionStateChanged += (_, args) =>
            {
                eventOrder.Add("state");
                stateRaised.TrySetResult(
                    Dispatcher.UIThread.CheckAccess()
                    && args.State == TurnInlaySessionState.WaitingForApproval
                    && string.Equals(args.StatusText, "Waiting for approval", StringComparison.Ordinal));
            };
            control.ApprovalRequested += (_, args) =>
            {
                if (args.Approval is null)
                {
                    return;
                }

                eventOrder.Add("approval");
                approvalRaised.TrySetResult(
                    Dispatcher.UIThread.CheckAccess()
                    && string.Equals(args.Approval.RequestId, "approval-background", StringComparison.Ordinal));
            };

            await Task.Run(() => fakeSession.ApplyCombinedTranscriptAndApprovalChange("msg-background", "background update", "approval-background"));

            Assert.True(await stateRaised.Task.WaitAsync(TimeSpan.FromSeconds(2)));
            Assert.True(await approvalRaised.Task.WaitAsync(TimeSpan.FromSeconds(2)));
            Assert.Equal(["state", "approval"], eventOrder);

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RecordedUserMessageStateChangedRaisedFromBackgroundSessionChangeRunsOnUiThread()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRuntimeReadyNoActiveSession();
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var recordedStateRaised = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            control.RecordedUserMessageStateChanged += (_, _) =>
                recordedStateRaised.TrySetResult(Dispatcher.UIThread.CheckAccess() && control.HasRecordedUserMessage);

            await Task.Run(() =>
            {
                fakeSession.Messages =
                [
                    new TurnInlayMessage(
                        "msg-background-user",
                        TurnInlayMessageRole.User,
                        DateTimeOffset.UtcNow,
                        [new TurnInlayTextMessagePart("Background prompt")],
                        new TurnInlayMessageMetadata(null, null),
                        Array.Empty<TurnInlayDiagnosticItem>(),
                        TurnInlayMessageActionAvailability.None),
                ];
                fakeSession.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            });

            Assert.True(await recordedStateRaised.Task.WaitAsync(TimeSpan.FromSeconds(2)));

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ErrorRaisedFromBackgroundLifecyclePathRunsOnUiThread()
    {
        await _session.Dispatch(async () =>
        {
            var control = new AgentSessionView();
            var errorRaised = new TaskCompletionSource<(bool OnUiThread, string Message)>(TaskCreationOptions.RunContinuationsAsynchronously);

            control.ErrorRaised += (_, args) =>
                errorRaised.TrySetResult((Dispatcher.UIThread.CheckAccess(), args.Message));

            await Task.Run(() => InvokeNonPublicHandler(control, "RaiseError", new InvalidOperationException("background failure"), null));

            var result = await errorRaised.Task.WaitAsync(TimeSpan.FromSeconds(2));
            Assert.True(result.OnUiThread);
            Assert.Equal("background failure", result.Message);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PendingApprovalDoesNotRouteToHostBridgeByDefault()
    {
        await _session.Dispatch(async () =>
        {
            var hostBridge = new CountingPendingHostBridge();
            var fakeSession = FakeSession.CreateWithApproval("session-default", "approval-default");
            var control = new AgentSessionView
            {
                HostBridge = hostBridge,
            };
            var window = new Window { Content = control };
            var approvalEvents = 0;
            bool? handledByHostBridge = null;

            control.ApprovalRequested += (_, args) =>
            {
                if (args.Approval is not null)
                {
                    approvalEvents++;
                    handledByHostBridge = args.HandledByHostBridge;
                }
            };

            control.Session = fakeSession;
            window.Show();
            await WaitForLayoutAsync(4);

            Assert.Equal(1, approvalEvents);
            Assert.True(handledByHostBridge.HasValue);
            Assert.False(handledByHostBridge.Value);
            Assert.Equal(0, hostBridge.ApprovalRequestCount);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ApprovalRequestedEventAndHostBridgeAreEdgeTriggeredForStablePendingApproval()
    {
        await _session.Dispatch(async () =>
        {
            var hostBridge = new CountingPendingHostBridge();
            var fakeSession = FakeSession.CreateWithApproval("session-edge", "approval-1");
            var control = new AgentSessionView
            {
                HostBridge = hostBridge,
                RoutePendingRequestsToHostBridge = true,
            };
            var window = new Window { Content = control };
            var approvalEvents = 0;

            control.ApprovalRequested += (_, args) =>
            {
                if (args.Approval is not null)
                {
                    approvalEvents++;
                }
            };

            control.Session = fakeSession;

            window.Show();
            await WaitForLayoutAsync(4);

            Assert.Equal(1, approvalEvents);
            Assert.Equal(1, hostBridge.ApprovalRequestCount);

            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.State);
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.Approval);
            await WaitForLayoutAsync(4);

            Assert.Equal(1, approvalEvents);
            Assert.Equal(1, hostBridge.ApprovalRequestCount);

            fakeSession.ReplacePendingApproval("approval-2");
            await WaitForLayoutAsync(4);

            Assert.Equal(2, approvalEvents);
            Assert.Equal(2, hostBridge.ApprovalRequestCount);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ParentRoutedChildApprovalUsesParentHostBridgeAndRoutedReply()
    {
        await _session.Dispatch(async () =>
        {
            var hostBridge = new FakeHostBridge();
            var fakeSession = FakeSession.CreateWithRoutedChildApproval("session-parent", "session-child", "approval-routed");
            var control = new AgentSessionView
            {
                HostBridge = hostBridge,
                RoutePendingRequestsToHostBridge = true,
            };
            var window = new Window { Content = control };
            AgentSessionView.TurnInlayApprovalRequestedEventArgs? raised = null;

            control.ApprovalRequested += (_, args) =>
            {
                if (args.Approval is not null)
                {
                    raised = args;
                }
            };

            control.Session = fakeSession;
            window.Show();

            var request = await hostBridge.WaitForApprovalRequestAsync().WaitAsync(TimeSpan.FromSeconds(2));
            Assert.Equal("approval-routed", request.RequestId);
            Assert.Equal("session-child", request.SessionId);
            Assert.NotNull(raised);
            Assert.True(raised!.HandledByHostBridge);

            hostBridge.CompleteApproval(new TurnInlayApprovalDecision("approval-routed", TurnInlayApprovalReply.Once));
            await WaitUntilAsync(() => fakeSession.LastRoutedApprovalDecision is not null, TimeSpan.FromSeconds(2));

            Assert.Equal("approval-routed", fakeSession.LastRoutedApprovalDecision!.RequestId);
            Assert.Null(fakeSession.LastApprovalDecision);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ActiveParentPendingInteractionSuppressesRoutedChildPendingAcrossKinds()
    {
        await _session.Dispatch(async () =>
        {
            var questionSession = FakeSession.CreateWithQuestionAndRoutedChildApproval(
                "session-parent-question-precedence",
                "session-child-approval-suppressed",
                "question-parent-precedence",
                "approval-child-suppressed");
            var questionBridge = new CountingPendingHostBridge();
            var questionStates = new List<(bool Approval, bool Question)>();
            var questionControl = new AgentSessionView
            {
                HostBridge = questionBridge,
                RoutePendingRequestsToHostBridge = true,
            };
            questionControl.PendingInteractionStateChanged += (_, args) =>
                questionStates.Add((args.HasPendingApprovalRequest, args.HasPendingQuestionRequest));
            var questionWindow = new Window { Content = questionControl, Width = 900, Height = 700 };

            questionControl.Session = questionSession;
            questionWindow.Show();
            await WaitUntilAsync(() => questionStates.Contains((false, true)), TimeSpan.FromSeconds(2));

            Assert.False(IsEffectivelyVisible(questionControl.FindControl<Border>("ApprovalCard")!));
            Assert.True(IsEffectivelyVisible(questionControl.FindControl<Border>("QuestionCard")!));
            Assert.DoesNotContain(questionStates, state => state.Approval && state.Question);
            Assert.Equal(0, questionBridge.ApprovalRequestCount);
            Assert.Equal(1, questionBridge.QuestionRequestCount);
            Assert.Null(questionSession.LastRoutedApprovalDecision);
            questionWindow.Close();
            await questionControl.ResetAsync();
            await questionSession.DisposeAsync();

            var approvalSession = FakeSession.CreateWithApprovalAndRoutedChildQuestion(
                "session-parent-approval-precedence",
                "session-child-question-suppressed",
                "approval-parent-precedence",
                "question-child-suppressed");
            var approvalBridge = new CountingPendingHostBridge();
            var approvalStates = new List<(bool Approval, bool Question)>();
            var approvalControl = new AgentSessionView
            {
                HostBridge = approvalBridge,
                RoutePendingRequestsToHostBridge = true,
            };
            approvalControl.PendingInteractionStateChanged += (_, args) =>
                approvalStates.Add((args.HasPendingApprovalRequest, args.HasPendingQuestionRequest));
            var approvalWindow = new Window { Content = approvalControl, Width = 900, Height = 700 };

            approvalControl.Session = approvalSession;
            approvalWindow.Show();
            await WaitUntilAsync(() => approvalStates.Contains((true, false)), TimeSpan.FromSeconds(2));

            Assert.True(IsEffectivelyVisible(approvalControl.FindControl<Border>("ApprovalCard")!));
            Assert.False(IsEffectivelyVisible(approvalControl.FindControl<Border>("QuestionCard")!));
            Assert.DoesNotContain(approvalStates, state => state.Approval && state.Question);
            Assert.Equal(1, approvalBridge.ApprovalRequestCount);
            Assert.Equal(0, approvalBridge.QuestionRequestCount);
            Assert.Null(approvalSession.LastRoutedQuestionResponse);
            approvalWindow.Close();
            await approvalControl.ResetAsync();
            await approvalSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ParentApprovalClearsRoutedChildQuestionAndBlocksStaleQuestionActions()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateWithRoutedChildQuestion(
                "session-parent-question-transition",
                "session-child-question-transition",
                "question-child-transition");
            var hostBridge = new FakeHostBridge();
            var states = new List<(bool Approval, bool Question)>();
            var control = new AgentSessionView
            {
                HostBridge = hostBridge,
                RoutePendingRequestsToHostBridge = true,
            };
            control.PendingInteractionStateChanged += (_, args) =>
                states.Add((args.HasPendingApprovalRequest, args.HasPendingQuestionRequest));
            var window = new Window { Content = control, Width = 900, Height = 700 };

            control.Session = session;
            window.Show();
            var childQuestion = await hostBridge.WaitForQuestionRequestAsync().WaitAsync(TimeSpan.FromSeconds(2));
            Assert.Equal("question-child-transition", childQuestion.RequestId);
            await WaitUntilAsync(() => states.Contains((false, true)), TimeSpan.FromSeconds(2));
            Assert.True(IsEffectivelyVisible(control.FindControl<Border>("QuestionCard")!));

            session.ReplacePendingApproval("approval-parent-transition");
            var parentApproval = await hostBridge.WaitForApprovalRequestAsync().WaitAsync(TimeSpan.FromSeconds(2));
            Assert.Equal("approval-parent-transition", parentApproval.RequestId);
            await WaitUntilAsync(() => states.Count > 0 && states[^1] == (true, false), TimeSpan.FromSeconds(2));

            Assert.True(IsEffectivelyVisible(control.FindControl<Border>("ApprovalCard")!));
            Assert.False(IsEffectivelyVisible(control.FindControl<Border>("QuestionCard")!));

            var questionButton = control.FindControl<Button>("QuestionSubmitButton");
            Assert.NotNull(questionButton);
            questionButton!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            hostBridge.CompleteQuestion(new TurnInlayQuestionResponse("question-child-transition", [["continue"]]));
            await WaitForLayoutAsync(4);

            Assert.Null(session.LastQuestionResponse);
            Assert.Null(session.LastRoutedQuestionResponse);
            Assert.Null(session.LastApprovalDecision);
            Assert.Null(session.LastRoutedApprovalDecision);

            window.Close();
            await control.ResetAsync();
            await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ParentQuestionClearsRoutedChildApprovalAndBlocksStaleApprovalActions()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateWithRoutedChildApproval(
                "session-parent-approval-transition",
                "session-child-approval-transition",
                "approval-child-transition");
            var hostBridge = new FakeHostBridge();
            var states = new List<(bool Approval, bool Question)>();
            var control = new AgentSessionView
            {
                HostBridge = hostBridge,
                RoutePendingRequestsToHostBridge = true,
            };
            control.PendingInteractionStateChanged += (_, args) =>
                states.Add((args.HasPendingApprovalRequest, args.HasPendingQuestionRequest));
            var window = new Window { Content = control, Width = 900, Height = 700 };

            control.Session = session;
            window.Show();
            var childApproval = await hostBridge.WaitForApprovalRequestAsync().WaitAsync(TimeSpan.FromSeconds(2));
            Assert.Equal("approval-child-transition", childApproval.RequestId);
            await WaitUntilAsync(() => states.Contains((true, false)), TimeSpan.FromSeconds(2));
            Assert.True(IsEffectivelyVisible(control.FindControl<Border>("ApprovalCard")!));

            session.ReplacePendingQuestion("question-parent-transition");
            var parentQuestion = await hostBridge.WaitForQuestionRequestAsync().WaitAsync(TimeSpan.FromSeconds(2));
            Assert.Equal("question-parent-transition", parentQuestion.RequestId);
            await WaitUntilAsync(() => states.Count > 0 && states[^1] == (false, true), TimeSpan.FromSeconds(2));

            Assert.False(IsEffectivelyVisible(control.FindControl<Border>("ApprovalCard")!));
            Assert.True(IsEffectivelyVisible(control.FindControl<Border>("QuestionCard")!));

            var approvalButton = control.FindControl<Button>("ApprovalOnceButton");
            Assert.NotNull(approvalButton);
            approvalButton!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            hostBridge.CompleteApproval(new TurnInlayApprovalDecision("approval-child-transition", TurnInlayApprovalReply.Once));
            await WaitForLayoutAsync(4);

            Assert.Null(session.LastApprovalDecision);
            Assert.Null(session.LastRoutedApprovalDecision);
            Assert.Null(session.LastQuestionResponse);
            Assert.Null(session.LastRoutedQuestionResponse);

            window.Close();
            await control.ResetAsync();
            await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PendingInteractionStateChangedIncludesParentRoutedChildPendingState()
    {
        await _session.Dispatch(async () =>
        {
            var approvalSession = FakeSession.CreateWithRoutedChildApproval("session-parent-routed-state", "session-child-routed-state", "approval-routed-state");
            var approvalStates = new List<(bool Approval, bool Question)>();
            var approvalControl = new AgentSessionView();
            approvalControl.PendingInteractionStateChanged += (_, args) =>
                approvalStates.Add((args.HasPendingApprovalRequest, args.HasPendingQuestionRequest));
            var approvalWindow = new Window { Content = approvalControl, Width = 900, Height = 700 };

            approvalControl.Session = approvalSession;
            approvalWindow.Show();
            await WaitUntilAsync(() => approvalStates.Contains((true, false)), TimeSpan.FromSeconds(2));

            await approvalSession.RespondToRoutedApprovalAsync(
                approvalSession.RoutedPendingApproval!,
                new TurnInlayApprovalDecision("approval-routed-state", TurnInlayApprovalReply.Once));
            await WaitUntilAsync(() => approvalStates.Count > 0 && approvalStates[^1] == (false, false), TimeSpan.FromSeconds(2));
            approvalWindow.Close();
            await approvalControl.ResetAsync();
            await approvalSession.DisposeAsync();

            var questionSession = FakeSession.CreateWithRoutedChildQuestion("session-parent-routed-question-state", "session-child-routed-question-state", "question-routed-state");
            var questionStates = new List<(bool Approval, bool Question)>();
            var questionControl = new AgentSessionView();
            questionControl.PendingInteractionStateChanged += (_, args) =>
                questionStates.Add((args.HasPendingApprovalRequest, args.HasPendingQuestionRequest));
            var questionWindow = new Window { Content = questionControl, Width = 900, Height = 700 };

            questionControl.Session = questionSession;
            questionWindow.Show();
            await WaitUntilAsync(() => questionStates.Contains((false, true)), TimeSpan.FromSeconds(2));

            await questionSession.RespondToRoutedQuestionAsync(
                questionSession.RoutedPendingQuestion!,
                new TurnInlayQuestionResponse("question-routed-state", [["continue"]]));
            await WaitUntilAsync(() => questionStates.Count > 0 && questionStates[^1] == (false, false), TimeSpan.FromSeconds(2));
            questionWindow.Close();
            await questionControl.ResetAsync();
            await questionSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task QuestionRequestedEventAndHostBridgeAreEdgeTriggeredForStablePendingQuestion()
    {
        await _session.Dispatch(async () =>
        {
            var hostBridge = new CountingPendingHostBridge();
            var fakeSession = FakeSession.CreateWithQuestion("session-edge", "question-1");
            var control = new AgentSessionView
            {
                HostBridge = hostBridge,
                RoutePendingRequestsToHostBridge = true,
            };
            var window = new Window { Content = control };
            var questionEvents = 0;

            control.ApprovalRequested += (_, args) =>
            {
                if (args.Question is not null)
                {
                    questionEvents++;
                }
            };

            control.Session = fakeSession;

            window.Show();
            await WaitForLayoutAsync(4);

            Assert.Equal(1, questionEvents);
            Assert.Equal(1, hostBridge.QuestionRequestCount);

            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.State);
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.Question);
            await WaitForLayoutAsync(4);

            Assert.Equal(1, questionEvents);
            Assert.Equal(1, hostBridge.QuestionRequestCount);

            fakeSession.ReplacePendingQuestion("question-2");
            await WaitForLayoutAsync(4);

            Assert.Equal(2, questionEvents);
            Assert.Equal(2, hostBridge.QuestionRequestCount);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MultiLaneSessionChangeSyncsAllChangedControlSurfaces()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongTranscript(1);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 900,
                Height = 480,
                Content = control,
            };
            var approvalEvents = 0;

            control.ApprovalRequested += (_, args) =>
            {
                if (args.Approval is not null)
                {
                    approvalEvents++;
                }
            };

            window.Show();
            await WaitForLayoutAsync(4);

            fakeSession.ApplyCombinedTranscriptAndApprovalChange("msg-combined", "combined update", "approval-combined");
            await WaitForTranscriptAsync(control);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            var approvalCard = control.FindControl<Border>("ApprovalCard");

            Assert.NotNull(transcript);
            Assert.NotNull(approvalCard);
            Assert.Equal(2, ((IEnumerable<object>)transcript!.ItemsSource!).Count());
            Assert.True(approvalCard!.IsVisible);
            Assert.Equal(1, approvalEvents);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

}
