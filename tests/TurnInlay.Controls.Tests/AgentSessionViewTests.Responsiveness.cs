using System.Collections;
using System.Collections.Specialized;
using System.Linq.Expressions;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TurnInlay.Core;

namespace TurnInlay.Controls.Tests;

public sealed partial class AgentSessionViewTests
{
    [Fact]
    public async Task MultilineMarkdownCompletionCannotReplacePlainViewModelState()
    {
        await _session.Dispatch(async () =>
        {
            const string source = "# Heading\n\n[Fixture](https://example.test)";
            var renderer = new ControlledControlMarkdownRenderer();
            var session = FakeSession.CreateReady();
            session.Capabilities = session.Capabilities with { SupportsMarkdown = true };
            session.Messages = [CreateTestMessage("multiline", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart(source, TurnInlayTextFormat.Markdown)])];
            var viewModel = new AgentSessionViewViewModel(renderer.Render);
            await using var lifetime = new AgentSessionViewPresentationLifetime(session, Dispatcher.CurrentDispatcher);
            viewModel.StreamingMarkdownRenderAvailable += (_, args) => args.Complete(viewModel.ApplyStreamingMarkdownRenderAvailable(args));
            void Sync(bool markdown) => viewModel.SyncFromSession(session, AgentSessionViewSyncScope.All, true, lifetime, session.CaptureTranscriptInput(), [],
                TurnInlayFeatureToggles.Default with { ShowMarkdown = markdown }, false, true, true, false, null);
            try
            {
                Sync(true);
                var call = await renderer.WaitForStartAsync(source);
                Sync(false);
                await WaitUntilAsync(() => viewModel.GetMessage("multiline")?.TextBlocks.Any(block => block.Text == source) == true,
                    TimeSpan.FromSeconds(2));
                Assert.Equal(source, Assert.Single(viewModel.Messages[0].TextBlocks).Text);
                call.Complete();
                await renderer.WaitForActiveRenderCountAsync(0);
                await viewModel.DrainRenderOperationsAsync();
                await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
                Assert.Equal(source, Assert.Single(viewModel.Messages[0].TextBlocks).Text);
                Assert.Empty(viewModel.Messages[0].TextBlocks.SelectMany(block => block.Links));
            }
            finally { await renderer.ReleaseAllAndDrainAsync(); await viewModel.DetachAndRetireAllRenderStatesAsync(); }
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PendingMarkdownSurvivesWorkingRegroupingButNotSourceRemoval(bool removeSource)
    {
        await _session.Dispatch(async () =>
        {
            var renderer = new ControlledControlMarkdownRenderer();
            var session = FakeSession.CreateWithState(TurnInlaySessionState.Running, "Running");
            session.Capabilities = session.Capabilities with { SupportsMarkdown = true };
            var prompt = CreateTestMessage("prompt", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("Question")]);
            var intermediate = CreateTestMessage("intermediate", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("# Intermediate body", TurnInlayTextFormat.Markdown)]);
            session.Messages = [prompt, intermediate];
            session.SetSemanticRows(("intermediate", TurnInlayTranscriptSemanticRowKind.Ordinary, null));
            var control = new AgentSessionView(renderer.Render) { Session = session };
            await using var mount = MountControlForPresentation(control, session);
            try
            {
                var call = await renderer.WaitForStartAsync("# Intermediate body");
                var final = CreateTestMessage("final", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("Final")]);
                session.Messages = [prompt, intermediate, final];
                session.SetSemanticRows(("intermediate", TurnInlayTranscriptSemanticRowKind.Working, "prompt"));
                session.SetStateForTest(TurnInlaySessionState.Ready, "Ready");
                session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
                var viewModel = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
                await WaitUntilAsync(() => viewModel.Messages.Any(message => message.Blocks.Any(block => block.IsWorking)), TimeSpan.FromSeconds(2));
                Assert.Null(viewModel.GetMessage("intermediate"));
                if (removeSource)
                {
                    session.Messages = [prompt];
                    session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
                    await WaitUntilAsync(() => viewModel.GetMessage("intermediate") is null, TimeSpan.FromSeconds(2));
                }
                call.Complete();
                await renderer.WaitForActiveRenderCountAsync(0);
                await viewModel.DrainRenderOperationsAsync();
                await WaitForLayoutAsync(3);
                if (removeSource) Assert.Null(viewModel.GetMessage("intermediate"));
                else
                {
                    var group = viewModel.Messages.SelectMany(message => message.Blocks).Single(block => block.IsWorking).Working!;
                    viewModel.SetTranscriptDetailExpansion(group, true);
                    await WaitForTranscriptAsync(control);
                    var nested = viewModel.GetMessage("intermediate")!;
                    Assert.Equal("Intermediate body", Assert.Single(nested.TextBlocks).Text);
                    Assert.Equal(1, renderer.StartCount);
                    session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
                    await WaitForLayoutAsync(3);
                    Assert.Same(nested, viewModel.GetMessage("intermediate"));
                    Assert.Equal("Intermediate body", Assert.Single(nested.TextBlocks).Text);
                }
            }
            finally { await renderer.ReleaseAllAndDrainAsync(); }
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task PendingMarkdownCannotOverridePlainPresentationAfterToggleOrCapabilityWithdrawal(bool streaming, bool withdrawCapability)
    {
        await _session.Dispatch(async () =>
        {
            const string source = "**Heading** [Fixture](https://example.test)";
            var renderer = new ControlledControlMarkdownRenderer();
            var parses = 0;
            TurnInlayMarkdownParseResult Render(string text) => Interlocked.Increment(ref parses) == 1
                ? renderer.Render(text) : TurnInlayMarkdownRenderer.Render(text);
            var session = FakeSession.CreateWithState(streaming ? TurnInlaySessionState.Running : TurnInlaySessionState.Ready, "Fixture");
            session.Capabilities = session.Capabilities with { SupportsMarkdown = true };
            session.Messages = [CreateTestMessage("markdown", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart(source, TurnInlayTextFormat.Markdown)])];
            var control = new AgentSessionView(Render) { Session = session };
            var errors = new List<string>();
            control.ErrorRaised += (_, args) => errors.Add(args.Message);
            await using var mount = MountControlForPresentation(control, session);
            try
            {
                var call = await renderer.WaitForStartAsync(source);
                var viewModel = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
                if (withdrawCapability)
                {
                    session.Capabilities = session.Capabilities with { SupportsMarkdown = false };
                    session.RaiseChanged(TurnInlaySessionChangeKind.Capabilities);
                }
                else control.FeatureToggles = TurnInlayFeatureToggles.Default with { ShowMarkdown = false };
                await WaitUntilAsync(() => viewModel.GetMessage("markdown")?.TextBlocks.Any(block => block.Text == source) == true, TimeSpan.FromSeconds(2));
                call.Complete();
                await renderer.WaitForActiveRenderCountAsync(0);
                await viewModel.DrainRenderOperationsAsync();
                await WaitForLayoutAsync(3);
                Assert.Equal(source, Assert.Single(viewModel.GetMessage("markdown")!.TextBlocks).Text);
                Assert.Empty(viewModel.GetMessage("markdown")!.TextBlocks.SelectMany(block => block.Links));
                session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
                await WaitForLayoutAsync(3);
                Assert.Equal(source, Assert.Single(viewModel.GetMessage("markdown")!.TextBlocks).Text);
                if (withdrawCapability)
                {
                    session.Capabilities = session.Capabilities with { SupportsMarkdown = true };
                    session.RaiseChanged(TurnInlaySessionChangeKind.Capabilities);
                }
                else control.FeatureToggles = TurnInlayFeatureToggles.Default;
                await WaitForTranscriptAsync(control);
                Assert.True(viewModel.GetMessage("markdown")?.TextBlocks.SelectMany(block => block.Links).Any() == true,
                    $"Calls={parses}; preparing={viewModel.IsTranscriptPreparing}; rowPreparing={viewModel.GetMessage("markdown")?.IsPresentationPreparing}; errors={string.Join("; ", errors)}");
            }
            finally { await renderer.ReleaseAllAndDrainAsync(); }
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PendingApprovalFeedbackIsImmediateDeduplicatedAndOwnedByTheRequest(bool fail)
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreatePowerUser();
            session.ReplacePendingApproval("held");
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            session.ApprovalReplyHandler = () => release.Task;
            var control = new AgentSessionView { Session = session, Width = 360 };
            await using var mount = MountControlForPresentation(control, session);
            await WaitForInitialTranscriptFollowAsync();
            var button = control.FindControl<Button>("ApprovalOnceButton")!;
            var request = session.PendingApproval;
            var operation = InvokeNonPublicTaskHandlerAsync(control, "RespondToApprovalAsync", TurnInlayApprovalReply.Once, request, false, null);
            var viewModel = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
            Assert.True(viewModel.IsApprovalResponsePending);
            await WaitForLayoutAsync(2);
            Assert.False(button.IsEffectivelyEnabled);
            Assert.True(control.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == "Sending approval response...").Bounds.Width > 0);
            Assert.True(control.FindControl<Button>("ApprovalCopyDebugInfoButton")!.IsEnabled);
            await InvokeNonPublicTaskHandlerAsync(control, "RespondToApprovalAsync", TurnInlayApprovalReply.Once, request, false, null);
            Assert.Equal(1, session.ApprovalDecisionCount);
            if (fail) release.SetException(new IOException("Fixture reply failed"));
            else
            {
                session.ReplacePendingApproval("replacement");
                await WaitForLayoutAsync(2);
                Assert.False(viewModel.IsApprovalResponsePending);
                Assert.True(button.IsEffectivelyEnabled);
                release.SetResult();
            }
            await operation;
            Assert.False(viewModel.IsApprovalResponsePending);
            Assert.Equal(fail ? "held" : "replacement", viewModel.PendingApproval!.RequestId);
            if (fail) Assert.True(viewModel.HasError);
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(300, true)]
    [InlineData(700, false)]
    public async Task ApprovalSlotsWrapOnlyWhenTheirMeasuredWidthsDoNotFit(double width, bool stacked)
    {
        await _session.Dispatch(() =>
        {
            var text = new Border { Width = 220, Height = 60 };
            var actions = new Border { Width = 240, Height = 30 };
            var panel = new ApprovalResponsePanel { ColumnSpacing = 12, RowSpacing = 6, Children = { text, actions } };
            panel.Measure(new Size(width, double.PositiveInfinity));
            panel.Arrange(new Rect(0, 0, width, panel.DesiredSize.Height));
            Assert.Equal(stacked, actions.Bounds.Y >= text.Bounds.Bottom);
            Assert.Equal(width, actions.Bounds.Right);
            Assert.True(text.Bounds.Width > 0);
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ComposerImportFeedbackKeepsTypingResponsiveAndRetiresWithItsLifecycle(bool retire)
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady();
            var control = new AgentSessionView { Session = session };
            await using var mount = MountControlForPresentation(control, session);
            await WaitForInitialTranscriptFollowAsync();
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var method = typeof(AgentSessionView).GetMethod("RunComposerImportAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var callbackType = method.GetParameters()[0].ParameterType;
            var parameter = Expression.Parameter(callbackType.GenericTypeArguments[0]);
            var callback = Expression.Lambda(callbackType, Expression.Constant(release.Task, typeof(Task)), parameter).Compile();
            var import = (Task)method.Invoke(control, [callback])!;
            var owner = ReadNonPublicField<object>(control, "_composerImportOperation");
            Assert.False(control.FindControl<Button>("SubmitButton")!.IsEnabled);
            Assert.True(control.FindControl<TextBox>("ComposerTextBox")!.IsEnabled);
            control.SetDraftText("Still typing");
            Assert.True(control.FindControl<Border>("ComposerSuggestionCard")!.IsVisible);
            if (retire) await control.ResetAsync();
            var current = (bool)typeof(AgentSessionView).GetMethod("IsCurrentComposerImport", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(control, [owner])!;
            Assert.Equal(!retire, current);
            release.SetResult();
            await import;
            Assert.Equal("Still typing", control.GetDraft().Text);
            Assert.Null(ReadNonPublicField<object?>(control, "_composerImportOperation"));
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ColdMarkdownLeavesInputResponsiveAndUpdatesOnlyItsMaterializedRow(bool nested)
    {
        await _session.Dispatch(async () =>
        {
            var renderer = new ControlledControlMarkdownRenderer();
            var session = FakeSession.CreateReady();
            session.Capabilities = session.Capabilities with { SupportsMarkdown = true };
            var prompt = WorkingRow("prompt", TurnInlayMessageRole.User);
            var cold = WorkingRow("cold", kind: TurnInlayTranscriptSemanticRowKind.Working);
            cold = cold with { Message = cold.Message with { Parts = [new TurnInlayTextMessagePart("# Cold body", TurnInlayTextFormat.Markdown)] } };
            var final = WorkingRow("final", kind: TurnInlayTranscriptSemanticRowKind.Final);
            session.Messages = nested ? [prompt.Message, cold.Message, final.Message] : [prompt.Message];
            session.TranscriptBaseline = new([]) { CurrentRows = nested ? [prompt, cold, final] : [prompt] };
            var control = new AgentSessionView(renderer.Render) { Session = session };
            await using var mount = MountControlForPresentation(control, session);
            try
            {
                await WaitForTranscriptAsync(control);
                var viewModel = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
                var sibling = viewModel.Messages[0];
                var root = viewModel.Messages.Last();
                if (nested) viewModel.SetTranscriptDetailExpansion(viewModel.Messages[1].Blocks.Single().Working!, true);
                else
                {
                    session.Messages = [prompt.Message, cold.Message];
                    session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
                }
                var call = await renderer.WaitForStartAsync("# Cold body");
                Assert.False(call.StartedOnUiThread);
                Assert.Null(viewModel.GetMessage("cold"));
                var checkpoint = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                Dispatcher.UIThread.Post(() => checkpoint.SetResult(), DispatcherPriority.Input);
                await checkpoint.Task.WaitAsync(TimeSpan.FromSeconds(2));
                call.Complete();
                await WaitForTranscriptAsync(control);
                var row = viewModel.GetMessage("cold")!;
                Assert.Equal("Cold body", Assert.Single(row.TextBlocks).Text);
                Assert.Equal("# Cold body", row.PlainText);
                Assert.Same(row, viewModel.GetMessage("cold"));
                Assert.Same(sibling, viewModel.Messages[0]);
                if (nested) Assert.Same(root, viewModel.Messages.Last());
                Assert.Equal(1, renderer.StartCount);
            }
            finally { await renderer.ReleaseAllAndDrainAsync(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task UnchangedComposerSuggestionsKeepItemsAndKeyboardSelectionDoesNotResetCollection()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreatePowerUser();
            var control = new AgentSessionView { Session = session };
            await using var mount = MountControlForPresentation(control, session);
            await WaitForInitialTranscriptFollowAsync();
            var composer = control.FindControl<TextBox>("ComposerTextBox")!;
            composer.Text = "/";
            composer.CaretIndex = 1;
            var collection = ReadNonPublicField<IEnumerable>(control, "_composerSuggestions");
            var before = collection.Cast<object>().ToArray();
            Assert.True(before.Length > 1);
            var notifications = new List<NotifyCollectionChangedAction>();
            ((INotifyCollectionChanged)collection).CollectionChanged += (_, e) => notifications.Add(e.Action);
            InvokeNonPublicHandler(control, "RefreshComposerSuggestions");
            Assert.Empty(notifications);
            Assert.All(before.Select((item, index) => (item, index)), pair => Assert.Same(pair.item, collection.Cast<object>().ElementAt(pair.index)));
            InvokeNonPublicHandler(control, "MoveComposerSuggestionSelection", 1);
            Assert.Equal([NotifyCollectionChangedAction.Replace, NotifyCollectionChangedAction.Replace], notifications);
            return true;
        }, CancellationToken.None);
    }
}
