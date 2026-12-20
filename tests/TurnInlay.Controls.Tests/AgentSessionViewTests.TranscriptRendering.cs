using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Text;
using TurnInlay.Core;
using ShapeEllipse = Avalonia.Controls.Shapes.Ellipse;
using ShapePath = Avalonia.Controls.Shapes.Path;

namespace TurnInlay.Controls.Tests;


public sealed partial class AgentSessionViewTests
{
    [Theory]
    [InlineData("tool-calls")]
    [InlineData("tool_call")]
    [InlineData("unknown")]
    public void MessageRenderStateDoesNotTreatNonTerminalFinishAsTerminal(string finishReason)
    {
        Assert.False(TurnInlayMessageRenderState.IsAcceptedTerminalFinish(finishReason));
    }

    [Fact]
    public async Task SourceSummaryMessageRendersReasoningAndStructuredMarkdown()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateReady();
            fakeSession.Messages =
            [
                new TurnInlayMessage(
                    "msg-summary-source",
                    TurnInlayMessageRole.Assistant,
                    now,
                    [
                        new TurnInlayReasoningMessagePart("Updating the compaction summary") { StartedAt = now.AddSeconds(-1), CompletedAt = now },
                        new TurnInlayTextMessagePart("# Goal\n\n- Preserve **Markdown**", TurnInlayTextFormat.Markdown),
                    ],
                    new TurnInlayMessageMetadata(null, null)
                    {
                        ParentMessageId = "msg-marker",
                        IsSummaryMessage = true,
                        FinishReason = "stop",
                        CompletedAt = now,
                    },
                    Array.Empty<TurnInlayDiagnosticItem>(),
                    TurnInlayMessageActionAvailability.Copy),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsMarkdown = true,
                SupportsReasoning = true,
                SupportsMessageActions = true,
            };
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);
            await ((AgentSessionViewViewModel)control.DataContext!).DrainRenderOperationsAsync();
            await WaitForLayoutAsync(2);
            var message = Assert.Single(ReadViewModelMessages(control));

            Assert.Equal("Reasoning", ReadEnumName(ReadTranscriptBlocks(message).First(), "Kind"));
            Assert.Contains("Heading", ReadBlockKinds(message));
            Assert.Contains("ListItem", ReadBlockKinds(message));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ReasoningTraceRendersBeforeAssistantOutput()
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

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var textBlocks = window.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsVisible).ToArray();
            var reasoningText = Assert.Single(textBlocks.Where(block => Equals(block.Text, "Thought")).Take(1));
            var outputText = Assert.Single(textBlocks.Where(block => Equals(block.Text, "Summary")).Take(1));
            var reasoningPoint = reasoningText.TranslatePoint(new Point(0, 0), window);
            var outputPoint = outputText.TranslatePoint(new Point(0, 0), window);

            Assert.NotNull(reasoningPoint);
            Assert.NotNull(outputPoint);
            Assert.True(reasoningPoint!.Value.Y < outputPoint!.Value.Y);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ThinkingIndicatorShowsInsideActiveAssistantMessageWithSideCopyAction()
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
                Width = 900,
                Height = 700,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var indicator = window.GetVisualDescendants()
                .OfType<Border>()
                .SingleOrDefault(border => border.Name == "InlineThinkingIndicatorCard" && border.IsVisible);
            var indicatorText = window.GetVisualDescendants()
                .OfType<TextBlock>()
                .SingleOrDefault(block => block.Name == "InlineThinkingIndicatorTextBlock" && block.IsVisible);
            var indicatorDots = window.GetVisualDescendants()
                .OfType<TextBlock>()
                .SingleOrDefault(block => block.Name == "InlineThinkingIndicatorDotsBlock" && block.IsVisible);
            var copyButton = window.GetVisualDescendants()
                .OfType<Button>()
                .SingleOrDefault(button => IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Copy message");
            var retryButton = window.GetVisualDescendants()
                .OfType<Button>()
                .SingleOrDefault(button => IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Retry message");

            Assert.NotNull(indicator);
            Assert.NotNull(indicatorText);
            Assert.NotNull(indicatorDots);
            Assert.NotNull(copyButton);
            Assert.Null(retryButton);
            Assert.True(indicator!.IsVisible);
            Assert.Equal("Using tools", indicatorText!.Text);
            Assert.NotNull(indicator.DataContext);
            Assert.Equal("Assistant", ReadProperty<string>(indicator.DataContext!, "Role"));
            Assert.DoesNotContain(
                window.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "ThinkingIndicatorCard" && border.IsVisible);

            var bubble = FindTranscriptTextBubble(window, "Summary");
            var bubbleBounds = GetBoundsRelativeTo(bubble, control);
            var copyBounds = GetBoundsRelativeTo(copyButton!, control);
            var indicatorBounds = GetBoundsRelativeTo(indicator, control);
            Assert.InRange(copyBounds.Left - bubbleBounds.Right, 0, 8);
            Assert.InRange(Math.Abs(copyBounds.Bottom - bubbleBounds.Bottom), 0, 2.5);
            Assert.True(bubbleBounds.Bottom <= indicatorBounds.Top + 1);

            var initialDots = indicatorDots!.Text;
            for (var attempt = 0; attempt < 10 && string.Equals(indicatorDots.Text, initialDots, StringComparison.Ordinal); attempt++)
            {
                await Task.Delay(100);
            }

            Assert.NotEqual(initialDots, indicatorDots.Text);

            await fakeSession.CancelAsync();
            await WaitForLayoutAsync(4);

            Assert.False(indicator.IsVisible);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SubmittingPromptStatusRendersBelowSubmittedUserPromptWhileSubmitIsPending()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Running, "Submitting prompt...");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-prior-user", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("Prior prompt")]),
                CreateTestMessage("msg-prior-assistant", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("Prior response")]),
                new TurnInlayMessage(
                    "msg-submitted-prompt",
                    TurnInlayMessageRole.User,
                    now,
                    [new TurnInlayTextMessagePart("Pending prompt")],
                    new TurnInlayMessageMetadata(null, null),
                    Array.Empty<TurnInlayDiagnosticItem>(),
                    TurnInlayMessageActionAvailability.Copy),
            ];
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var messages = ReadViewModelMessages(control).ToArray();
            var priorAssistant = Assert.Single(messages, message => ReadStringProperty(message, "Id") == "msg-prior-assistant");
            var submittedPrompt = Assert.Single(messages, message => ReadStringProperty(message, "Id") == "msg-submitted-prompt");
            Assert.False(ReadBoolProperty(priorAssistant, "ShowInlineThinkingIndicator"));
            Assert.True(ReadBoolProperty(submittedPrompt, "ShowInlineThinkingIndicator"));
            Assert.True(ReadBoolProperty(submittedPrompt, "CanHostPendingPromptActivityIndicator"));

            var indicator = AssertVisibleInlineThinkingIndicator(window);
            Assert.Equal("msg-submitted-prompt", ReadStringProperty(indicator.DataContext!, "Id"));
            Assert.Equal("Submitting prompt...", AssertVisibleInlineThinkingIndicatorText(window).Text);
            var promptBubble = FindTranscriptTextBubble(window, "Pending prompt");
            Assert.True(
                GetBoundsRelativeTo(promptBubble, control).Bottom <= GetBoundsRelativeTo(indicator, control).Top + 1,
                "The inline submitting indicator should render below the submitted prompt bubble.");

            fakeSession.SetStateForTest(TurnInlaySessionState.Running, "Starting response");
            await WaitUntilAsync(
                () => string.Equals(AssertVisibleInlineThinkingIndicatorText(window).Text, "Starting response", StringComparison.Ordinal)
                    && HasVisibleInlineThinkingIndicatorHostedBy(window, "msg-submitted-prompt"),
                TimeSpan.FromSeconds(2));

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SubmittingPromptStatusWaitsForPromptWhenStateChangeArrivesFirst()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Running, "Submitting prompt...");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-prior-user", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("Prior prompt")]),
                CreateTestMessage("msg-prior-assistant", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("Prior response")]),
            ];
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            AssertNoVisibleInlineThinkingIndicator(window);
            Assert.False(ReadBoolProperty(ReadViewModelMessages(control).Single(message => ReadStringProperty(message, "Id") == "msg-prior-assistant"), "ShowInlineThinkingIndicator"));

            fakeSession.Messages = fakeSession.Messages
                .Append(CreateTestMessage("msg-submitted-prompt", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("State-first pending prompt")]))
                .ToArray();
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.Transcript);

            await WaitUntilAsync(
                () => HasVisibleInlineThinkingIndicatorHostedBy(window, "msg-submitted-prompt")
                    && ReadViewModelMessages(control).Any(message => ReadStringProperty(message, "Id") == "msg-submitted-prompt"),
                TimeSpan.FromSeconds(2));
            Assert.Equal("Submitting prompt...", AssertVisibleInlineThinkingIndicatorText(window).Text);
            Assert.True(ReadBoolProperty(ReadViewModelMessages(control).Single(message => ReadStringProperty(message, "Id") == "msg-submitted-prompt"), "ShowInlineThinkingIndicator"));

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SubmittingPromptStatusWaitsForSubmitTranscriptPinWhenTranscriptChangeArrivesFirst()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Ready, "Ready");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-prior-user", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("Prior prompt")]),
                CreateTestMessage("msg-prior-assistant", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("Prior response")]),
                CreateTestMessage("msg-submitted-prompt", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("Transcript-first pending prompt")]),
            ];
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);
            AssertNoVisibleInlineThinkingIndicator(window);

            fakeSession.SetStateForTest(TurnInlaySessionState.Running, "Submitting prompt...");
            await WaitForLayoutAsync(4);
            AssertNoVisibleInlineThinkingIndicator(window);

            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitUntilAsync(
                () => HasVisibleInlineThinkingIndicatorHostedBy(window, "msg-submitted-prompt")
                    && ReadViewModelMessages(control).Any(message => ReadStringProperty(message, "Id") == "msg-submitted-prompt"),
                TimeSpan.FromSeconds(2));
            await WaitForLayoutAsync(2);

            var indicator = AssertVisibleInlineThinkingIndicator(window);
            var promptBubble = FindTranscriptTextBubble(window, "Transcript-first pending prompt");
            Assert.Equal("Submitting prompt...", AssertVisibleInlineThinkingIndicatorText(window).Text);
            Assert.True(GetBoundsRelativeTo(promptBubble, control).Bottom <= GetBoundsRelativeTo(indicator, control).Top + 1);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SubmittingPromptStatusSurvivesTranscriptOnlyAssistantTail()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Running, "Submitting prompt...");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-submitted-prompt", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("Pending prompt before assistant tail")]),
            ];
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);
            Assert.True(HasVisibleInlineThinkingIndicatorHostedBy(window, "msg-submitted-prompt"));

            fakeSession.Messages = fakeSession.Messages
                .Append(CreateTestMessage("msg-empty-assistant-tail", TurnInlayMessageRole.Assistant, []))
                .ToArray();
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.Transcript);

            await WaitUntilAsync(
                () => HasVisibleInlineThinkingIndicatorHostedBy(window, "msg-submitted-prompt")
                    && ReadViewModelMessages(control).Any(message => ReadStringProperty(message, "Id") == "msg-empty-assistant-tail"),
                TimeSpan.FromSeconds(2));
            Assert.Equal("Submitting prompt...", AssertVisibleInlineThinkingIndicatorText(window).Text);
            var messages = ReadViewModelMessages(control).ToArray();
            Assert.False(ReadBoolProperty(messages.Single(message => ReadStringProperty(message, "Id") == "msg-empty-assistant-tail"), "ShowInlineThinkingIndicator"));

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SubmittingPromptStatusDoesNotAttachToOldPromptWhenStateArrivesAfterIdleTranscript()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Ready, "Ready");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-old-prompt", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("Old prompt")]),
            ];
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);
            AssertNoVisibleInlineThinkingIndicator(window);

            fakeSession.SetStateForTest(TurnInlaySessionState.Running, "Submitting prompt...");
            await WaitForLayoutAsync(4);

            AssertNoVisibleInlineThinkingIndicator(window);
            var messages = ReadViewModelMessages(control).ToArray();
            Assert.False(ReadBoolProperty(messages.Single(message => ReadStringProperty(message, "Id") == "msg-old-prompt"), "ShowInlineThinkingIndicator"));

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SubmittingPromptStatusClearsPriorPinAfterReadyTranscriptSync()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Running, "Submitting prompt...");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-completed-prompt", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("Completed prompt")]),
            ];
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);
            Assert.True(HasVisibleInlineThinkingIndicatorHostedBy(window, "msg-completed-prompt"));

            fakeSession.SetStateForTest(
                TurnInlaySessionState.Ready,
                "Ready",
                TurnInlaySessionChangeKind.State | TurnInlaySessionChangeKind.Transcript);
            await WaitForLayoutAsync(4);
            AssertNoVisibleInlineThinkingIndicator(window);

            fakeSession.SetStateForTest(TurnInlaySessionState.Running, "Submitting prompt...");
            await WaitForLayoutAsync(4);

            AssertNoVisibleInlineThinkingIndicator(window);
            Assert.False(ReadBoolProperty(ReadViewModelMessages(control).Single(message => ReadStringProperty(message, "Id") == "msg-completed-prompt"), "ShowInlineThinkingIndicator"));

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SubmittingPromptStatusClearsWhenPinnedPromptIsRemovedOrIneligible()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Running, "Submitting prompt...");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-submitted-prompt", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("Prompt that will disappear")]),
            ];
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);
            Assert.True(HasVisibleInlineThinkingIndicatorHostedBy(window, "msg-submitted-prompt"));

            fakeSession.Messages =
            [
                CreateTestMessage("msg-prior-assistant", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("Prior answer")]),
                CreateTestMessage(
                    "msg-generated-context",
                    TurnInlayMessageRole.User,
                    [new TurnInlayTextMessagePart("Generated context")
                    {
                        Metadata = new Dictionary<string, string>
                        {
                            ["source"] = "host_visible_context",
                        },
                    }]),
            ];
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.Transcript);

            await WaitForLayoutAsync(4);
            AssertNoVisibleInlineThinkingIndicator(window);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SubmittingPromptStatusStaysBelowFileOnlySubmittedPrompt()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Running, "Submitting prompt...");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-prior-assistant", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("Prior response")]),
                CreateTestMessage("msg-file-prompt", TurnInlayMessageRole.User, [new TurnInlayFileMessagePart("file:///repo/notes.txt", "text/plain", "notes.txt")]),
            ];
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            Assert.True(HasVisibleInlineThinkingIndicatorHostedBy(window, "msg-file-prompt"));
            var filePrompt = Assert.Single(ReadViewModelMessages(control), message => ReadStringProperty(message, "Id") == "msg-file-prompt");
            Assert.True(ReadBoolProperty(filePrompt, "CanHostPendingPromptActivityIndicator"));
            Assert.True(ReadBoolProperty(filePrompt, "ShowInlineThinkingIndicator"));

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SubmittingPromptStatusIgnoresGeneratedContextTailUntilRealPromptArrives()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Running, "Submitting prompt...");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-prior-assistant", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("Prior response")]),
                CreateTestMessage(
                    "msg-generated-context",
                    TurnInlayMessageRole.User,
                    [new TurnInlayTextMessagePart("Generated context rendered as text")
                    {
                        Metadata = new Dictionary<string, string>
                        {
                            ["source"] = "host_visible_context",
                        },
                    }]),
            ];
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            AssertNoVisibleInlineThinkingIndicator(window);
            var generatedContext = Assert.Single(ReadViewModelMessages(control), message => ReadStringProperty(message, "Id") == "msg-generated-context");
            Assert.False(ReadBoolProperty(generatedContext, "CanHostPendingPromptActivityIndicator"));

            fakeSession.Messages = fakeSession.Messages
                .Append(CreateTestMessage("msg-real-prompt", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("Real prompt after generated context")]))
                .ToArray();
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitUntilAsync(
                () => HasVisibleInlineThinkingIndicatorHostedBy(window, "msg-real-prompt"),
                TimeSpan.FromSeconds(2));

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptRetryMessageButtonIsNotRenderedWhenRetryIsAvailable()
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

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var retryButtons = window.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Retry message")
                .ToArray();
            var userCopyButton = Assert.Single(window.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => IsEffectivelyVisible(button)
                    && AutomationProperties.GetName(button) == "Copy message"
                    && ReadStringProperty(button.DataContext!, "Role") == "User"));

            Assert.Empty(retryButtons);
            Assert.Same(userCopyButton.DataContext, userCopyButton.CommandParameter);
            Assert.True(ReadBoolProperty(userCopyButton.DataContext!, "CanRetry"), "The retry-capable user message should keep its non-visual retry state for command palette and programmatic retry paths.");
            Assert.Equal(0, fakeSession.RetryLastTurnAsyncCallCount);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptMessageActionsRenderCopyOnlyBesideMessages()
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

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var retryButtons = window.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Retry message")
                .ToArray();
            var copyButtons = window.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Copy message")
                .ToArray();
            var actionClusters = window.GetVisualDescendants()
                .OfType<StackPanel>()
                .Where(panel => IsEffectivelyVisible(panel) && panel.Name == "MessageActionCluster")
                .ToArray();

            Assert.Empty(retryButtons);
            Assert.Equal(["User", "Assistant"], copyButtons.Select(button => ReadStringProperty(button.DataContext!, "Role")).ToArray());
            Assert.All(copyButtons.Concat(retryButtons), button => Assert.IsNotType<string>(button.Content));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => button.IsVisible && Equals(button.Content, "Copy text"));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Open message target");

            var assistantBubble = FindTranscriptTextBubble(window, "I need approval before editing files.");
            var assistantActions = Assert.Single(actionClusters, cluster => cluster.GetVisualDescendants().OfType<Button>().Any(button => IsEffectivelyVisible(button) && ReadStringProperty(button.DataContext!, "Role") == "Assistant"));
            var assistantBubbleBounds = GetBoundsRelativeTo(assistantBubble, control);
            var assistantActionBounds = GetBoundsRelativeTo(assistantActions, control);
            Assert.InRange(assistantActionBounds.Left - assistantBubbleBounds.Right, 0, 8);
            Assert.InRange(Math.Abs(assistantActionBounds.Bottom - assistantBubbleBounds.Bottom), 0, 2.5);

            var userActions = Assert.Single(actionClusters, cluster => cluster.GetVisualDescendants().OfType<Button>().Any(button => IsEffectivelyVisible(button) && ReadStringProperty(button.DataContext!, "Role") == "User"));
            var userBubble = FindTranscriptTextBubble(window, "Inspect the repo");
            var userBubbleBounds = GetBoundsRelativeTo(userBubble, control);
            var userActionBounds = GetBoundsRelativeTo(userActions, control);
            Assert.InRange(userActionBounds.Left - userBubbleBounds.Right, 0, 8);
            Assert.InRange(Math.Abs(userActionBounds.Bottom - userBubbleBounds.Bottom), 0, 2.5);

            var userActionNames = userActions.GetVisualDescendants()
                .OfType<Button>()
                .Where(IsEffectivelyVisible)
                .Select(AutomationProperties.GetName)
                .ToArray();
            Assert.Equal(["Copy message"], userActionNames);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptMessageContextMenuCopiesAndInvokesSourceAwareActionsOnlyWhenAdvertised()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateBaseline();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsRuntimeActions = true,
                RuntimeActions =
                [
                    new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Undo, "Undo") { SupportedSourceMessageIds = ["msg-user"] },
                    new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Fork, "Fork") { SupportedSourceMessageIds = ["msg-user"] },
                ],
            };
            var copied = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var invoked = new List<AgentSessionView.TurnInlayMessageInvokedEventArgs>();
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            InvokeNonPublicHandler(
                control,
                "SetClipboardTextSetterForTesting",
                (Func<string, CancellationToken, Task>)((text, _) =>
                {
                    copied.TrySetResult(text);
                    return Task.CompletedTask;
                }));
            control.MessageInvoked += (_, args) => invoked.Add(args);
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var userMenu = GetMessageContextMenu(window, "msg-user");
            var userItems = userMenu.Items.OfType<MenuItem>().Where(item => item.IsVisible).ToArray();
            Assert.Equal(["Copy all", "Fork", "Revert"], userItems.Select(item => item.Header?.ToString()).ToArray());
            Assert.IsType<TurnInlayMessageViewItem>(userItems.Single(item => Equals(item.Header, "Copy all")).CommandParameter);
            Assert.All(userItems.Where(item => !Equals(item.Header, "Copy all")), item => Assert.Equal("msg-user", item.CommandParameter));

            InvokeNonPublicHandler(control, "OnCopyAllContextMenuClick", userItems.Single(item => Equals(item.Header, "Copy all")), new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Equal("Inspect the repo", await copied.Task.WaitAsync(TimeSpan.FromSeconds(3)));
            Assert.Contains(invoked, args => args.MessageId == "msg-user" && args.Action == "copy");

            InvokeNonPublicHandler(control, "OnMessageForkContextMenuClick", userItems.Single(item => Equals(item.Header, "Fork")), new RoutedEventArgs(MenuItem.ClickEvent));
            await WaitUntilAsync(() => fakeSession.LastRuntimeAction == TurnInlayRuntimeActionKind.Fork, TimeSpan.FromSeconds(3));
            Assert.Equal("msg-user", fakeSession.LastRuntimeActionSourceMessageId);

            InvokeNonPublicHandler(control, "OnMessageRevertContextMenuClick", userItems.Single(item => Equals(item.Header, "Revert")), new RoutedEventArgs(MenuItem.ClickEvent));
            await WaitUntilAsync(() => fakeSession.LastRuntimeAction == TurnInlayRuntimeActionKind.Undo, TimeSpan.FromSeconds(3));
            Assert.Equal("msg-user", fakeSession.LastRuntimeActionSourceMessageId);

            var assistantItems = GetMessageContextMenu(window, "msg-assistant").Items.OfType<MenuItem>().Where(item => item.IsVisible).ToArray();
            Assert.Equal(["Copy all"], assistantItems.Select(item => item.Header?.ToString()).ToArray());

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptMessageContextMenuCopyAllPreservesMarkdownSourceBlankLines()
    {
        await _session.Dispatch(async () =>
        {
            const string markdown = "Alpha paragraph.\n\nBeta paragraph.\n\n```text\ncode fence\n```\n\nTail paragraph.";
            var fakeSession = FakeSession.CreateMarkdownMessage();
            fakeSession.UpdateTailMarkdownText(markdown);
            var copied = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            InvokeNonPublicHandler(
                control,
                "SetClipboardTextSetterForTesting",
                (Func<string, CancellationToken, Task>)((text, _) =>
                {
                    copied.TrySetResult(text);
                    return Task.CompletedTask;
                }));
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var messageMenu = GetMessageContextMenu(window, "msg-markdown");
            var copyAll = Assert.Single(messageMenu.Items.OfType<MenuItem>().Where(item => item.IsVisible && Equals(item.Header, "Copy all")));
            InvokeNonPublicHandler(control, "OnCopyAllContextMenuClick", copyAll, new RoutedEventArgs(MenuItem.ClickEvent));

            var copiedText = NormalizeNewlines(await copied.Task.WaitAsync(TimeSpan.FromSeconds(3)));
            Assert.NotNull(copiedText);
            Assert.Contains("\n\n", copiedText!, StringComparison.Ordinal);
            Assert.Equal(markdown, copiedText);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    public async Task TranscriptSelectableTextRightClickOpensMessageContextActions()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateBaseline();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsRuntimeActions = true,
                RuntimeActions =
                [
                    new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Undo, "Undo") { SupportedSourceMessageIds = ["msg-user"] },
                    new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Fork, "Fork") { SupportedSourceMessageIds = ["msg-user"] },
                ],
            };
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

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var text = AssertVisibleSelectableText(window, "Inspect the repo");
            var bounds = GetBoundsRelativeTo(text, window);
            var point = ResolveSelectableHitPoint(window, text, bounds, bounds.Center, ResolveLineHeight(text));
            window.MouseMove(point, RawInputModifiers.None);
            window.MouseDown(point, MouseButton.Right, RawInputModifiers.RightMouseButton);
            await WaitForLayoutAsync(2);
            Assert.False(GetMessageContextMenu(window, "msg-user", open: false).IsOpen);

            window.MouseUp(point, MouseButton.Right, RawInputModifiers.None);
            await WaitForLayoutAsync(2);

            var menu = GetMessageContextMenu(window, "msg-user", open: false);
            Assert.True(menu.IsOpen);
            var items = menu.Items.OfType<MenuItem>().Where(item => item.IsVisible).ToArray();
            Assert.Equal(["Copy all", "Fork", "Revert"], items.Select(item => item.Header?.ToString()).ToArray());
            var copyItem = items.Single(item => Equals(item.Header, "Copy all"));
            Assert.Equal("msg-user", ReadStringProperty(Assert.IsType<TurnInlayMessageViewItem>(copyItem.CommandParameter), "Id"));
            Assert.All(items.Where(item => !ReferenceEquals(item, copyItem)), item => Assert.Equal("msg-user", item.CommandParameter));

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    public async Task TranscriptSelectableTextRightClickClosesPreviousMessageContextMenu()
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

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var userText = AssertVisibleSelectableText(window, "Inspect the repo");
            var assistantText = AssertVisibleSelectableText(window, "I need approval before editing files.");
            var userMenu = GetMessageContextMenu(window, "msg-user", open: false);
            var assistantMenu = GetMessageContextMenu(window, "msg-assistant", open: false);

            RightClickSelectableText(window, userText);
            await WaitForLayoutAsync(2);
            Assert.True(userMenu.IsOpen);
            Assert.False(assistantMenu.IsOpen);

            RightClickSelectableText(window, assistantText);
            await WaitForLayoutAsync(2);
            Assert.False(userMenu.IsOpen);
            Assert.True(assistantMenu.IsOpen);

            var userGroupRequest = new ContextRequestedEventArgs
            {
                RoutedEvent = InputElement.ContextRequestedEvent,
                Source = GetMessageGroup(window, "msg-user"),
            };
            GetMessageGroup(window, "msg-user").RaiseEvent(userGroupRequest);
            await WaitForLayoutAsync(2);
            Assert.True(userGroupRequest.Handled);
            Assert.True(userMenu.IsOpen);
            Assert.False(assistantMenu.IsOpen);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptMessageContextMenuHidesRuntimeActionsWithoutSourceSupportAndPreservesLinkMenu()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
            fakeSession.Messages =
            [
                new TurnInlayMessage(
                    "msg-prior",
                    TurnInlayMessageRole.User,
                    DateTimeOffset.UtcNow.AddMinutes(-1),
                    [new TurnInlayTextMessagePart("Prior prompt")],
                    new TurnInlayMessageMetadata(null, null),
                    Array.Empty<TurnInlayDiagnosticItem>(),
                    TurnInlayMessageActionAvailability.Copy),
                fakeSession.Messages[0] with
                {
                    Parts = [new TurnInlayTextMessagePart("Plain [Docs](https://example.com/docs) tail.", TurnInlayTextFormat.Markdown)],
                },
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsRuntimeActions = true,
                RuntimeActions =
                [
                    new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Undo, "Undo"),
                    new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Fork, "Fork"),
                ],
            };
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

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var messageMenu = GetMessageContextMenu(window, "msg-markdown");
            var messageItems = messageMenu.Items.OfType<MenuItem>().Where(item => item.IsVisible).ToArray();
            Assert.Equal(["Copy all"], messageItems.Select(item => item.Header?.ToString()).ToArray());
            messageMenu.Close();
            await WaitForLayoutAsync(2);
            Assert.False(messageMenu.IsOpen);

            var richText = Assert.Single(window.GetVisualDescendants()
                .OfType<SelectableRichProseText>()
                .Where(text => text.IsVisible
                    && text.ContextMenu?.Items.OfType<MenuItem>().Any(item => Equals(item.Header, "Open link")) == true));
            var linkItems = richText.ContextMenu!.Items.OfType<MenuItem>().Select(item => item.Header?.ToString()).ToArray();
            Assert.Contains("Open link", linkItems);
            Assert.Contains("Copy link target", linkItems);
            Assert.Contains("Copy link text", linkItems);

            var richTextContent = NormalizeNewlines(ReadSelectableText(richText));
            Assert.NotNull(richTextContent);
            var nonLinkPoint = await GetNativeTextPositionPointAsync(window, richText, richTextContent!.IndexOf("Plain", StringComparison.Ordinal), "Plain".Length);
            window.MouseMove(nonLinkPoint, RawInputModifiers.None);
            window.MouseDown(nonLinkPoint, MouseButton.Right, RawInputModifiers.RightMouseButton);
            await WaitForLayoutAsync(2);
            window.MouseUp(nonLinkPoint, MouseButton.Right, RawInputModifiers.None);
            await WaitForLayoutAsync(2);

            Assert.True(messageMenu.IsOpen);
            Assert.Equal(["Copy all"], messageMenu.Items.OfType<MenuItem>().Where(item => item.IsVisible).Select(item => item.Header?.ToString()).ToArray());
            messageMenu.Close();
            await WaitForLayoutAsync(2);

            var linkPoint = await GetNativeTextPositionPointAsync(window, richText, richTextContent.IndexOf("Docs", StringComparison.Ordinal), "Docs".Length);
            window.MouseMove(linkPoint, RawInputModifiers.None);
            window.MouseDown(linkPoint, MouseButton.Right, RawInputModifiers.RightMouseButton);
            await WaitForLayoutAsync(2);
            window.MouseUp(linkPoint, MouseButton.Right, RawInputModifiers.None);
            await WaitForLayoutAsync(2);

            Assert.False(messageMenu.IsOpen);
            Assert.True(richText.ContextMenu.IsOpen);
            var openedLinkItems = richText.ContextMenu!.Items.OfType<MenuItem>().Select(item => item.Header?.ToString()).ToArray();
            Assert.Contains("Open link", openedLinkItems);
            Assert.DoesNotContain("Copy all", openedLinkItems);
            richText.ContextMenu.Close();
            await WaitForLayoutAsync(2);

            var priorMenu = GetMessageContextMenu(window, "msg-prior");
            Assert.True(priorMenu.IsOpen);
            richText.ContextMenu.Open(richText);
            await WaitForLayoutAsync(2);
            Assert.False(priorMenu.IsOpen);
            Assert.True(richText.ContextMenu.IsOpen);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    public async Task ShortAssistantResponseShowsCopyActionBottomAlignedToBubble()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateShortAssistantResponse();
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

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var copyButton = Assert.Single(window.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Copy message"));
            var actionCluster = Assert.Single(window.GetVisualDescendants()
                .OfType<StackPanel>()
                .Where(panel => IsEffectivelyVisible(panel) && panel.Name == "MessageActionCluster"));
            var bubble = FindTranscriptTextBubble(window, "pong");

            Assert.Equal("Assistant", ReadStringProperty(copyButton.DataContext!, "Role"));
            var bubbleBounds = GetBoundsRelativeTo(bubble, control);
            var actionBounds = GetBoundsRelativeTo(actionCluster, control);
            Assert.InRange(actionBounds.Left - bubbleBounds.Right, 0, 8);
            Assert.InRange(Math.Abs(actionBounds.Bottom - bubbleBounds.Bottom), 0, 2.5);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CompletedAssistantTurnShowsAgentAndConnectorModelFooter()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Ready, "Ready");
            fakeSession.Messages =
            [
                new TurnInlayMessage(
                    "msg-final",
                    TurnInlayMessageRole.Assistant,
                    now,
                    [new TurnInlayTextMessagePart("Final answer")],
                    new TurnInlayMessageMetadata(new TurnInlayModelSelection("openai", "gpt-5.5", "low"), "build") { FinishReason = "stop" },
                    Array.Empty<TurnInlayDiagnosticItem>(),
                    TurnInlayMessageActionAvailability.Copy),
            ];
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var message = Assert.Single(ReadViewModelMessages(control));
            Assert.True(ReadBoolProperty(message, "HasTurnFooter"));
            Assert.Equal("build - openai · gpt-5.5 · low", ReadProperty<string>(message, "TurnFooterText"));
            var footer = Assert.Single(window.GetVisualDescendants().OfType<TextBlock>(), block => IsEffectivelyVisible(block) && block.Name == "TurnFooterTextBlock" && block.Text == "build - openai · gpt-5.5 · low");
            var group = Assert.Single(window.GetVisualDescendants().OfType<Grid>(), grid => grid.Name == "TranscriptMessageGroup" && ReferenceEquals(grid.DataContext, message));
            var rail = Assert.Single(window.GetVisualDescendants().OfType<Border>(), border => border.Name == "TranscriptMessageRail" && ReferenceEquals(border.DataContext, message));
            Assert.DoesNotContain(group.GetVisualDescendants().OfType<TextBlock>(), block => ReferenceEquals(block, footer));
            Assert.True(GetBoundsRelativeTo(rail, control).Bottom <= GetBoundsRelativeTo(footer, control).Top + 1.5, "The completed-turn footer should sit below the role rail instead of extending the rail through the footer.");

            fakeSession.Messages =
            [
                fakeSession.Messages[0] with
                {
                    Metadata = new TurnInlayMessageMetadata(new TurnInlayModelSelection("openai", "gpt-5.5", "high"), "build") { FinishReason = "stop" },
                },
            ];
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitUntilAsync(
                () => string.Equals(ReadProperty<string>(Assert.Single(ReadViewModelMessages(control)), "TurnFooterText"), "build - openai · gpt-5.5 · high", StringComparison.Ordinal),
                TimeSpan.FromSeconds(2));

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptMessageSpacingIsTightBetweenFooterAndNextMessage()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Ready, "Ready");
            fakeSession.Messages =
            [
                new TurnInlayMessage(
                    "msg-first",
                    TurnInlayMessageRole.User,
                    now,
                    [new TurnInlayTextMessagePart("First prompt")],
                    new TurnInlayMessageMetadata(null, null),
                    Array.Empty<TurnInlayDiagnosticItem>(),
                    TurnInlayMessageActionAvailability.None),
                new TurnInlayMessage(
                    "msg-footer",
                    TurnInlayMessageRole.Assistant,
                    now.AddSeconds(2),
                    [new TurnInlayTextMessagePart("Final answer")],
                    new TurnInlayMessageMetadata(new TurnInlayModelSelection("openai", "gpt-5.5", "low"), "build") { FinishReason = "stop" },
                    Array.Empty<TurnInlayDiagnosticItem>(),
                    TurnInlayMessageActionAvailability.None),
                new TurnInlayMessage(
                    "msg-next",
                    TurnInlayMessageRole.User,
                    now.AddSeconds(3),
                    [new TurnInlayTextMessagePart("Next prompt")],
                    new TurnInlayMessageMetadata(null, null),
                    Array.Empty<TurnInlayDiagnosticItem>(),
                    TurnInlayMessageActionAvailability.None),
            ];
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            Assert.Equal(new Thickness(0, 0, 0, 4), ReadResource<Thickness>(control, "AgentSessionViewTranscriptGroupMargin"));

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            Assert.NotNull(transcript);
            var firstBubble = FindTranscriptTextBubble(window, "First prompt");
            var secondBubble = FindTranscriptTextBubble(window, "Final answer");
            var footer = Assert.Single(window.GetVisualDescendants().OfType<TextBlock>(), block => IsEffectivelyVisible(block) && block.Name == "TurnFooterTextBlock" && block.Text == "build - openai · gpt-5.5 · low");
            var nextBubble = FindTranscriptTextBubble(window, "Next prompt");

            var transcriptBounds = GetBoundsRelativeTo(transcript!, control);
            var firstBubbleBounds = GetBoundsRelativeTo(firstBubble, control);
            var secondBubbleBounds = GetBoundsRelativeTo(secondBubble, control);
            var footerBounds = GetBoundsRelativeTo(footer, control);
            var nextBubbleBounds = GetBoundsRelativeTo(nextBubble, control);

            Assert.InRange(firstBubbleBounds.Top - transcriptBounds.Top, 0, 1.5);
            Assert.InRange(secondBubbleBounds.Top - firstBubbleBounds.Bottom, 3, 4.75);
            Assert.InRange(nextBubbleBounds.Top - footerBounds.Bottom, 3, 4.75);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task CollapsedWorkingRowUsesTightTrailingSpacingBeforeNextMessage()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Ready, "Ready");
            fakeSession.Messages =
            [
                new TurnInlayMessage(
                    "msg-working-spacing-start",
                    TurnInlayMessageRole.User,
                    now,
                    [new TurnInlayTextMessagePart("Working spacing prompt")],
                    new TurnInlayMessageMetadata(null, null),
                    Array.Empty<TurnInlayDiagnosticItem>(),
                    TurnInlayMessageActionAvailability.None),
                new TurnInlayMessage(
                    "msg-working-spacing-hidden",
                    TurnInlayMessageRole.Assistant,
                    now.AddSeconds(1),
                    [new TurnInlayTextMessagePart("Working spacing hidden text")],
                    new TurnInlayMessageMetadata(null, null) { FinishReason = "tool-calls" },
                    Array.Empty<TurnInlayDiagnosticItem>(),
                    TurnInlayMessageActionAvailability.Copy),
                new TurnInlayMessage(
                    "msg-working-spacing-final",
                    TurnInlayMessageRole.Assistant,
                    now.AddSeconds(2),
                    [new TurnInlayTextMessagePart("Working spacing final answer")],
                    new TurnInlayMessageMetadata(null, null) { FinishReason = "stop" },
                    Array.Empty<TurnInlayDiagnosticItem>(),
                    TurnInlayMessageActionAvailability.None),
            ];
            fakeSession.SetSemanticRows(
                ("msg-working-spacing-hidden", TurnInlayTranscriptSemanticRowKind.Working, "msg-working-spacing-start"),
                ("msg-working-spacing-final", TurnInlayTranscriptSemanticRowKind.Final, "msg-working-spacing-start"));
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            Assert.Equal(new Thickness(0, 0, 0, 4), ReadResource<Thickness>(control, "AgentSessionViewTranscriptGroupMargin"));
            Assert.Equal(new Thickness(0), ReadResource<Thickness>(control, "AgentSessionViewTranscriptTightTrailingGroupMargin"));
            var messages = ReadViewModelMessages(control).ToArray();
            var workingMessage = Assert.Single(messages, message => ReadProperty<string>(message, "Id").StartsWith("turninlay-working:", StringComparison.Ordinal));
            Assert.True(ReadBoolProperty(workingMessage, "UsesTightTrailingSpacing"));
            var workingRoot = Assert.Single(window.GetVisualDescendants()
                .OfType<StackPanel>()
                .Where(panel => panel.Name == "TranscriptMessageRoot" && ReferenceEquals(panel.DataContext, workingMessage)));
            var workingGroup = Assert.Single(window.GetVisualDescendants()
                .OfType<Grid>()
                .Where(grid => grid.Name == "TranscriptMessageGroup" && ReferenceEquals(grid.DataContext, workingMessage)));
            var workingBracket = Assert.Single(window.GetVisualDescendants()
                .OfType<Grid>()
                .Where(grid => grid.Name == "TranscriptMessageBracket" && ReferenceEquals(grid.DataContext, workingMessage)));
            var workingButton = Assert.Single(window.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => IsEffectivelyVisible(button) && button.Name == "WorkingDetailToggleButton"));
            var finalBubble = FindTranscriptTextBubble(window, "Working spacing final answer");

            Assert.Equal(new Thickness(0), workingRoot.Margin);
            var buttonBounds = GetBoundsRelativeTo(workingButton, control);
            var groupBounds = GetBoundsRelativeTo(workingGroup, control);
            var bracketBounds = GetBoundsRelativeTo(workingBracket, control);
            var finalBubbleBounds = GetBoundsRelativeTo(finalBubble, control);
            var workingGap = finalBubbleBounds.Top - buttonBounds.Bottom;
            Assert.InRange(workingGap, 0, 2.5);
            Assert.True(groupBounds.Bottom - buttonBounds.Bottom <= 2.5, $"Compact Working row slack should stay small; group bottom was {groupBounds.Bottom}, button bottom was {buttonBounds.Bottom}, bracket bottom was {bracketBounds.Bottom}.");

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task ExpandedWorkingRowOnlyTightensLastNestedMessageBeforeNextMessage()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Ready, "Ready");
            fakeSession.Messages =
            [
                new TurnInlayMessage(
                    "msg-working-expanded-start",
                    TurnInlayMessageRole.User,
                    now,
                    [new TurnInlayTextMessagePart("Working expanded prompt")],
                    new TurnInlayMessageMetadata(null, null),
                    Array.Empty<TurnInlayDiagnosticItem>(),
                    TurnInlayMessageActionAvailability.None),
                new TurnInlayMessage(
                    "msg-working-expanded-hidden-first",
                    TurnInlayMessageRole.Assistant,
                    now.AddSeconds(1),
                    [new TurnInlayTextMessagePart("Working expanded hidden first")],
                    new TurnInlayMessageMetadata(null, null) { FinishReason = "tool-calls" },
                    Array.Empty<TurnInlayDiagnosticItem>(),
                    TurnInlayMessageActionAvailability.Copy),
                new TurnInlayMessage(
                    "msg-working-expanded-hidden-last",
                    TurnInlayMessageRole.Assistant,
                    now.AddSeconds(2),
                    [new TurnInlayTextMessagePart("Working expanded hidden last")],
                    new TurnInlayMessageMetadata(null, null) { FinishReason = "tool-calls" },
                    Array.Empty<TurnInlayDiagnosticItem>(),
                    TurnInlayMessageActionAvailability.Copy),
                new TurnInlayMessage(
                    "msg-working-expanded-final",
                    TurnInlayMessageRole.Assistant,
                    now.AddSeconds(3),
                    [new TurnInlayTextMessagePart("Working expanded final answer")],
                    new TurnInlayMessageMetadata(null, null) { FinishReason = "stop" },
                    Array.Empty<TurnInlayDiagnosticItem>(),
                    TurnInlayMessageActionAvailability.None),
            ];
            fakeSession.SetSemanticRows(
                ("msg-working-expanded-hidden-first", TurnInlayTranscriptSemanticRowKind.Working, "msg-working-expanded-start"),
                ("msg-working-expanded-hidden-last", TurnInlayTranscriptSemanticRowKind.Working, "msg-working-expanded-start"),
                ("msg-working-expanded-final", TurnInlayTranscriptSemanticRowKind.Final, "msg-working-expanded-start"));
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var workingMessage = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("turninlay-working:", StringComparison.Ordinal));
            var working = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(workingMessage)), "Working");
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = working }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForTranscriptAsync(control);

            var hiddenMessages = ReadProperty<IEnumerable<object>>(working, "Messages").ToArray();
            Assert.Equal(2, hiddenMessages.Length);
            Assert.False(ReadBoolProperty(hiddenMessages[0], "UsesTightTrailingSpacing"));
            Assert.True(ReadBoolProperty(hiddenMessages[1], "UsesTightTrailingSpacing"));
            Assert.All(hiddenMessages, hiddenMessage =>
            {
                var group = Assert.Single(window.GetVisualDescendants()
                    .OfType<Grid>()
                    .Where(grid => grid.Name == "TranscriptMessageGroup" && ReferenceEquals(grid.DataContext, hiddenMessage)));
                var rail = Assert.Single(window.GetVisualDescendants()
                    .OfType<Border>()
                    .Where(border => border.Name == "TranscriptMessageRail" && ReferenceEquals(border.DataContext, hiddenMessage)));
                Assert.True(group.IsVisible);
                Assert.True(rail.IsVisible);
                Assert.True(rail.Bounds.Height > 0, "Expanded Working detail should preserve original-message rails.");
            });

            var firstHiddenBubble = FindTranscriptTextBubble(window, "Working expanded hidden first");
            var lastHiddenBubble = FindTranscriptTextBubble(window, "Working expanded hidden last");
            var finalBubble = FindTranscriptTextBubble(window, "Working expanded final answer");
            var firstHiddenBounds = GetBoundsRelativeTo(firstHiddenBubble, control);
            var lastHiddenBounds = GetBoundsRelativeTo(lastHiddenBubble, control);
            var finalBounds = GetBoundsRelativeTo(finalBubble, control);
            var defaultBlockSpacing = ReadResource<double>(control, "AgentSessionViewTranscriptBlockSpacing");

            Assert.InRange(lastHiddenBounds.Top - firstHiddenBounds.Bottom, defaultBlockSpacing - 1, defaultBlockSpacing + 1.5);
            Assert.InRange(finalBounds.Top - lastHiddenBounds.Bottom, 0, 4.75);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CompletedAssistantTurnFooterHandlesMissingFieldsAndExclusions()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Ready, "Ready");
            fakeSession.Messages =
            [
                new TurnInlayMessage("msg-model-only", TurnInlayMessageRole.Assistant, now, [new TurnInlayTextMessagePart("model only")], new TurnInlayMessageMetadata(new TurnInlayModelSelection("openai", "gpt-5.5", "low"), null) { FinishReason = "stop" }, Array.Empty<TurnInlayDiagnosticItem>(), TurnInlayMessageActionAvailability.Copy),
                new TurnInlayMessage("msg-agent-only", TurnInlayMessageRole.Assistant, now.AddSeconds(1), [new TurnInlayTextMessagePart("agent only")], new TurnInlayMessageMetadata(null, "plan") { FinishReason = "end_turn" }, Array.Empty<TurnInlayDiagnosticItem>(), TurnInlayMessageActionAvailability.Copy),
                new TurnInlayMessage("msg-no-metadata", TurnInlayMessageRole.Assistant, now.AddSeconds(2), [new TurnInlayTextMessagePart("no metadata")], new TurnInlayMessageMetadata(null, null) { FinishReason = "stop" }, Array.Empty<TurnInlayDiagnosticItem>(), TurnInlayMessageActionAvailability.Copy),
                new TurnInlayMessage("msg-tool-call", TurnInlayMessageRole.Assistant, now.AddSeconds(3), [new TurnInlayTextMessagePart("calling tool")], new TurnInlayMessageMetadata(new TurnInlayModelSelection("openai", "gpt-5.5"), "build") { FinishReason = "tool_calls" }, Array.Empty<TurnInlayDiagnosticItem>(), TurnInlayMessageActionAvailability.Copy),
                new TurnInlayMessage("msg-intermediate", TurnInlayMessageRole.Assistant, now.AddSeconds(4), [new TurnInlayTextMessagePart("still streaming")], new TurnInlayMessageMetadata(new TurnInlayModelSelection("openai", "gpt-5.5"), "build"), Array.Empty<TurnInlayDiagnosticItem>(), TurnInlayMessageActionAvailability.Copy),
                new TurnInlayMessage("msg-summary", TurnInlayMessageRole.Assistant, now.AddSeconds(5), [new TurnInlayTextMessagePart("summary")], new TurnInlayMessageMetadata(new TurnInlayModelSelection("openai", "gpt-5.5"), "build") { FinishReason = "stop", IsSummaryMessage = true }, Array.Empty<TurnInlayDiagnosticItem>(), TurnInlayMessageActionAvailability.Copy),
            ];
            fakeSession.SetSemanticRows(
                ("msg-model-only", TurnInlayTranscriptSemanticRowKind.Final, null),
                ("msg-agent-only", TurnInlayTranscriptSemanticRowKind.Final, null),
                ("msg-no-metadata", TurnInlayTranscriptSemanticRowKind.Final, null),
                ("msg-tool-call", TurnInlayTranscriptSemanticRowKind.Ordinary, null),
                ("msg-intermediate", TurnInlayTranscriptSemanticRowKind.Ordinary, null),
                ("msg-summary", TurnInlayTranscriptSemanticRowKind.Ordinary, null));
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal("openai · gpt-5.5 · low", ReadProperty<string>(messages[0], "TurnFooterText"));
            Assert.Equal("plan", ReadProperty<string>(messages[1], "TurnFooterText"));
            Assert.False(ReadBoolProperty(messages[2], "HasTurnFooter"));
            Assert.False(ReadBoolProperty(messages[3], "HasTurnFooter"));
            Assert.False(ReadBoolProperty(messages[4], "HasTurnFooter"));
            Assert.False(ReadBoolProperty(messages[5], "HasTurnFooter"));

            var footerTexts = window.GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(block => IsEffectivelyVisible(block) && block.Name == "TurnFooterTextBlock")
                .Select(block => block.Text)
                .ToArray();
            Assert.Equal(["openai · gpt-5.5 · low", "plan"], footerTexts);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    public async Task AssistantCopyActionStaysBesideBubbleWhenDiagnosticsArePresent()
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

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var copyButton = Assert.Single(window.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Copy message"));
            var actionCluster = Assert.Single(window.GetVisualDescendants()
                .OfType<StackPanel>()
                .Where(panel => IsEffectivelyVisible(panel) && panel.Name == "MessageActionCluster"));
            var bubble = FindTranscriptTextBubble(window, "Summary");

            Assert.Equal("Assistant", ReadStringProperty(copyButton.DataContext!, "Role"));
            var bubbleBounds = GetBoundsRelativeTo(bubble, control);
            var actionBounds = GetBoundsRelativeTo(actionCluster, control);
            Assert.InRange(actionBounds.Left - bubbleBounds.Right, 0, 8);
            Assert.InRange(Math.Abs(actionBounds.Bottom - bubbleBounds.Bottom), 0, 2.5);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => button.IsVisible && button.Name == "DiagnosticsFooterButton");

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    public async Task MultiTextAssistantMessageUsesOneSideCopyClusterOnLastTextBlock()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages =
            [
                fakeSession.Messages[0] with
                {
                    Parts =
                    [
                        new TurnInlayTextMessagePart("first text"),
                        new TurnInlayToolMessagePart("call-side", "bash", TurnInlayToolStatus.Completed, "tool", "tool output", null),
                        new TurnInlayTextMessagePart("second text"),
                    ],
                    AvailableActions = TurnInlayMessageActionAvailability.Copy,
                },
            ];
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var copyButton = Assert.Single(window.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Copy message"));
            var actionCluster = Assert.Single(window.GetVisualDescendants()
                .OfType<StackPanel>()
                .Where(panel => IsEffectivelyVisible(panel) && panel.Name == "MessageActionCluster"));
            var lastBubble = FindTranscriptTextBubble(window, "second text");

            Assert.Equal("Assistant", ReadStringProperty(copyButton.DataContext!, "Role"));
            var bubbleBounds = GetBoundsRelativeTo(lastBubble, control);
            var actionBounds = GetBoundsRelativeTo(actionCluster, control);
            Assert.InRange(actionBounds.Left - bubbleBounds.Right, 0, 8);
            Assert.InRange(Math.Abs(actionBounds.Bottom - bubbleBounds.Bottom), 0, 2.5);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptHostDoesNotExposeSelectableTopLevelChrome()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongTranscript(320, includeCompactionMarkers: true);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 900,
                Height = 420,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            var transcriptScrollViewer = control.FindControl<ScrollViewer>("TranscriptScrollViewer");
            Assert.NotNull(transcript);
            Assert.NotNull(transcriptScrollViewer);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<ListBox>(), list => list.Name == "TranscriptItems");
            Assert.False(typeof(SelectingItemsControl).IsAssignableFrom(transcript.GetType()));

            var messages = ((IEnumerable<object>)transcript!.ItemsSource!).ToArray();
            var groups = window.GetVisualDescendants()
                .OfType<Grid>()
                .Where(group => group.Name == "TranscriptMessageGroup" && messages.Contains(group.DataContext))
                .ToArray();

            Assert.Equal(fakeSession.Messages.Count, messages.Length);
            Assert.True(groups.Length > 0);
            Assert.DoesNotContain(groups, group => group.GetVisualAncestors().Any(ancestor => ancestor is ListBoxItem));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<ListBoxItem>(), item => messages.Contains(item.DataContext));

            transcriptScrollViewer!.Offset = new Vector(transcriptScrollViewer.Offset.X, Math.Max(0, transcriptScrollViewer.Extent.Height - transcriptScrollViewer.Viewport.Height));
            await WaitForLayoutAsync(4);

            Assert.True(transcriptScrollViewer.Extent.Height >= transcriptScrollViewer.Viewport.Height);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MarkdownFormattedMessagesRenderStructuredBlocks()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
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

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            Assert.NotNull(transcript);
            Assert.NotNull(transcript!.ItemsSource);

            var message = ((IEnumerable<object>)transcript.ItemsSource!).Single();
            var blockKinds = ReadBlockKinds(message);

            Assert.Contains("Heading", blockKinds);
            Assert.Contains("ListItem", blockKinds);
            Assert.Contains("CodeBlock", blockKinds);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task SelectableTextBlockSelectionSpansMultilineTextAndInlineRuns()
    {
        await _session.Dispatch(async () =>
        {
            var multilineText = new SelectableTextBlock
            {
                Text = "alpha\nbeta\ngamma",
            };
            var inlineText = new SelectableTextBlock
            {
                Inlines = new InlineCollection
                {
                    new Run("alpha"),
                    new LineBreak(),
                    new Run("be"),
                    new Run("ta"),
                    new LineBreak(),
                    new Run("gamma"),
                },
            };
            var window = new Window
            {
                Width = 360,
                Height = 180,
                Content = new StackPanel
                {
                    Children =
                    {
                        multilineText,
                        inlineText,
                    },
                },
            };

            window.Show();
            await WaitForLayoutAsync(2);

            multilineText.SelectionStart = 3;
            multilineText.SelectionEnd = 10;
            Assert.Equal("ha\nbeta", NormalizeNewlines(multilineText.SelectedText));
            multilineText.SelectAll();
            Assert.Equal("alpha\nbeta\ngamma", NormalizeNewlines(multilineText.SelectedText));
            multilineText.Copy();
            Assert.NotNull(window.Clipboard);
            Assert.Equal("alpha\nbeta\ngamma", NormalizeNewlines(await window.Clipboard!.TryGetTextAsync()));

            inlineText.SelectionStart = 3;
            inlineText.SelectionEnd = 10;
            Assert.Equal("ha\nbeta", NormalizeNewlines(inlineText.SelectedText));
            inlineText.SelectAll();
            Assert.Equal("alpha\nbeta\ngamma", NormalizeNewlines(inlineText.SelectedText));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task RenderedTranscriptCodeBlockSupportsPointerSelectionWhileKeepingSyntaxCopyAndHorizontalScroll()
    {
        await _session.Dispatch(async () =>
        {
            var longLine = "var veryLongValueName = \"" + new string('x', 160) + "\";";
            var expectedCode = string.Join("\n", [
                "var answer = 42;",
                "return answer;",
                longLine,
            ]);
            var fakeSession = FakeSession.CreateMarkdownMessage();
            fakeSession.UpdateTailMarkdownText($"""
Here is code.

```csharp
{expectedCode}
```
""");
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window
            {
                Width = 520,
                Height = 360,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(6);

            var codeBlock = Assert.Single(window.GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.Name == "MarkdownCodeBlock" && IsEffectivelyVisible(border)));
            var codeContentOwner = Assert.Single(codeBlock.GetVisualDescendants()
                .OfType<SelectableCodeBlockText>()
                .Where(IsEffectivelyVisible));
            var codeScrollViewer = Assert.Single(codeBlock.GetVisualDescendants()
                .OfType<ScrollViewer>()
                .Where(viewer => viewer.HorizontalScrollBarVisibility == ScrollBarVisibility.Auto));
            var copyButton = Assert.Single(codeBlock.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => IsEffectivelyVisible(button) && Equals(button.Content, "Copy code")));

            Assert.True(codeScrollViewer.Extent.Width > codeScrollViewer.Viewport.Width, $"Expected wide code to preserve horizontal scrolling. Extent={codeScrollViewer.Extent.Width}, Viewport={codeScrollViewer.Viewport.Width}");
            Assert.Null(codeContentOwner.Text);
            Assert.NotNull(codeContentOwner.Inlines);
            Assert.Equal(expectedCode, NormalizeNewlines(codeContentOwner.Code));

            var runs = codeContentOwner.Inlines!.OfType<Run>().ToArray();
            var returnRun = Assert.Single(runs.Where(run => string.Equals(run.Text, "return", StringComparison.Ordinal)));
            var numberRun = Assert.Single(runs.Where(run => string.Equals(run.Text, "42", StringComparison.Ordinal)));
            var stringRun = Assert.Single(runs.Where(run => string.Equals(run.Text, "\"" + new string('x', 160) + "\"", StringComparison.Ordinal)));
            Assert.Equal(BrushColor(SyntaxTokenForegroundConverter.BrushFor(TurnInlaySyntaxTokenKind.Keyword)), BrushColor(returnRun.Foreground));
            Assert.Equal(BrushColor(SyntaxTokenForegroundConverter.BrushFor(TurnInlaySyntaxTokenKind.Number)), BrushColor(numberRun.Foreground));
            Assert.Equal(BrushColor(SyntaxTokenForegroundConverter.BrushFor(TurnInlaySyntaxTokenKind.String)), BrushColor(stringRun.Foreground));

            await DragSelectTextAsync(window, codeContentOwner);
            var selectedText = NormalizeNewlines(codeContentOwner.SelectedText);
            Assert.False(string.IsNullOrWhiteSpace(selectedText));
            Assert.Contains("\n", selectedText);
            Assert.Equal(selectedText, await CopySelectedTextThroughKeyboardAsync(window));

            copyButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(2);
            Assert.Equal(expectedCode, NormalizeNewlines(await window.Clipboard!.TryGetTextAsync()));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task RenderedTranscriptRichProseIslandGroupsHeadingAndSafeAdjacentMarkdown()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
            fakeSession.UpdateTailMarkdownText("""
> Lead-in quote remains separate.

# SelectionRichHeadingToken
Workspace directory contains:
- src/TurnInlay.Controls
- tests/TurnInlay.Controls.Tests
- docs/reference/transcript-projection.md
7. OrderedRichListToken first
8. OrderedRichListToken second
- [x] TaskRichListToken done
- [ ] TaskRichListToken pending
## BoundaryRichHeadingToken
Following paragraph carries BoundaryParagraphToken.
- BoundaryLowerListToken tail
[Docs](https://example.com/docs)
""");
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window
            {
                Width = 520,
                Height = 420,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(6);

            var expectedIslandText = string.Join("\n", [
                "SelectionRichHeadingToken",
                "Workspace directory contains:",
                "• src/TurnInlay.Controls",
                "• tests/TurnInlay.Controls.Tests",
                "• docs/reference/transcript-projection.md",
                "7. OrderedRichListToken first",
                "8. OrderedRichListToken second",
                "• [x] TaskRichListToken done",
                "• [ ] TaskRichListToken pending",
                "BoundaryRichHeadingToken",
                "Following paragraph carries BoundaryParagraphToken.",
                "• BoundaryLowerListToken tail",
                "Docs",
            ]);
            var transcriptBubble = FindTranscriptTextBubble(window, expectedIslandText);
            var proseIsland = Assert.Single(transcriptBubble.GetVisualDescendants()
                .OfType<SelectableRichProseText>()
                .Where(block => IsEffectivelyVisible(block)
                    && string.Equals(NormalizeNewlines(ReadSelectableText(block)), expectedIslandText, StringComparison.Ordinal)));

            AssertTranscriptSelectableHitArea(proseIsland);
            Assert.Null(proseIsland.Text);
            Assert.NotNull(proseIsland.Inlines);
            Assert.NotEmpty(proseIsland.Inlines!);
            Assert.Equal(TurnInlayMarkdownVisualSpacing.HeadingLineHeight, proseIsland.LineHeight);
            Assert.All(proseIsland.TextLayout.TextLines, line => Assert.True(line.Height >= TurnInlayMarkdownVisualSpacing.HeadingLineHeight - 0.1, $"Heading-rich transcript prose should use heading-safe line boxes. LineHeight={proseIsland.LineHeight}, TextLineHeight={line.Height}."));
            Assert.All(proseIsland.Inlines!, inline => Assert.True(inline is Run, $"Rich prose owner should use only top-level Run inlines, but found {inline.GetType().Name}."));
            var runs = proseIsland.Inlines!.OfType<Run>().ToArray();
            Assert.DoesNotContain(proseIsland.Inlines!, inline => inline is LineBreak);
            Assert.True(runs.Count(run => NormalizeNewlines(run.Text)?.EndsWith('\n') == true) >= proseIsland.Blocks.Count - 1, "Rich prose owner should separate logical blocks with native-safe trailing newlines in content runs.");
            Assert.True(runs.Length >= 2, "Rich prose owner should keep at least one styled heading run and one normal body/list run.");
            var headingRun = Assert.Single(runs.Where(run => string.Equals(NormalizeNewlines(run.Text), "SelectionRichHeadingToken\n", StringComparison.Ordinal)));
            Assert.Equal(FontWeight.SemiBold, headingRun.FontWeight);
            Assert.Contains(runs, run => NormalizeNewlines(run.Text)?.Contains("src/TurnInlay.Controls", StringComparison.Ordinal) == true);
            var blockKinds = proseIsland.Blocks.Select(block => block.Kind.ToString()).ToArray();
            Assert.True(blockKinds.Length >= 12, $"Expected the rich owner to retain adjacent safe Markdown blocks. Kinds={string.Join(",", blockKinds)}");
            Assert.Equal("Heading", blockKinds[0]);
            Assert.Equal(2, blockKinds.Count(kind => kind == "Heading"));
            Assert.True(blockKinds.Count(kind => kind == "ListItem") >= 7, $"Expected the rich owner to retain safe list lines. Kinds={string.Join(",", blockKinds)}");
            Assert.Contains("Paragraph", blockKinds);
            Assert.Contains(runs, run => string.Equals(NormalizeNewlines(run.Text), "BoundaryRichHeadingToken\n", StringComparison.Ordinal) && run.FontWeight == FontWeight.SemiBold);
            var boundaryInlineText = NormalizeNewlines(ReadSelectableText(proseIsland));
            Assert.Equal(expectedIslandText, boundaryInlineText);
            Assert.Contains("BoundaryRichHeadingToken\nFollowing paragraph carries BoundaryParagraphToken.\n• BoundaryLowerListToken tail", boundaryInlineText, StringComparison.Ordinal);
            Assert.Contains("7. OrderedRichListToken first\n8. OrderedRichListToken second\n• [x] TaskRichListToken done\n• [ ] TaskRichListToken pending", boundaryInlineText, StringComparison.Ordinal);
            Assert.Contains(window.GetVisualDescendants().OfType<SelectableRichProseText>(), block => IsEffectivelyVisible(block) && NormalizeNewlines(ReadSelectableText(block))?.Contains("Docs", StringComparison.Ordinal) == true);
            Assert.NotNull(AssertVisibleSelectableTextContaining(window, "BoundaryRichHeadingToken"));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => IsEffectivelyVisible(button) && Equals(button.Content, "Docs"));

            await AssertNativeDragSelectionAsync(
                window,
                proseIsland,
                expectedIslandText,
                "BoundaryRichHeadingToken",
                "BoundaryLowerListToken",
                expectedWrapped: true);
            var selectedText = NormalizeNewlines(proseIsland.SelectedText);
            Assert.False(string.IsNullOrWhiteSpace(selectedText));
            Assert.Contains("\n", selectedText);
            Assert.Contains("BoundaryRichHeadingToken", selectedText, StringComparison.Ordinal);
            Assert.Contains("BoundaryParagraphToken", selectedText, StringComparison.Ordinal);
            Assert.Contains("BoundaryLowerListToken", selectedText, StringComparison.Ordinal);
            Assert.True(selectedText!.IndexOf("BoundaryRichHeadingToken", StringComparison.Ordinal) < selectedText.IndexOf("BoundaryParagraphToken", StringComparison.Ordinal));
            Assert.True(selectedText.IndexOf("BoundaryParagraphToken", StringComparison.Ordinal) < selectedText.IndexOf("BoundaryLowerListToken", StringComparison.Ordinal));
            Assert.NotEqual(expectedIslandText, selectedText);

            Assert.Equal(selectedText, await CopySelectedTextThroughKeyboardAsync(window));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptStandaloneMarkdownHeadingsUseDescenderSafeLineHeight()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
            fakeSession.UpdateTailMarkdownText("# gypqgj standalone heading\n\n```text\ngypqgj code boundary\n```");
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window
            {
                Width = 420,
                Height = 320,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(5);

            var heading = Assert.Single(window.GetVisualDescendants()
                .OfType<SelectableTextBlock>()
                .Where(block => IsEffectivelyVisible(block)
                    && block.Classes.Contains("markdownHeading")
                    && string.Equals(block.Text, "gypqgj standalone heading", StringComparison.Ordinal)));
            Assert.Equal(TurnInlayMarkdownVisualSpacing.HeadingLineHeight, heading.LineHeight);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewMarkdownHeadingLineHeight"), heading.LineHeight);
            AssertDescenderSafeTextLayout(heading, "standalone transcript heading descenders");
            Assert.True(heading.Bounds.Height >= heading.TextLayout.Height - 0.5,
                $"Standalone heading owner should measure its descender-safe line box. Bounds={heading.Bounds.Height}, TextLayout={heading.TextLayout.Height}, Lines={FormatLineMetrics(heading)}.");
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<SelectableRichProseText>(), block => IsEffectivelyVisible(block) && NormalizeNewlines(ReadSelectableText(block))?.Contains("standalone heading", StringComparison.Ordinal) == true);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task RenderedTranscriptRichProseIslandKeepsNestedListItemsAsBoundaries()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
            fakeSession.UpdateTailMarkdownText("""
# Safe heading
Safe paragraph.
- simple flat item
  - nested item stays separate
- [ ] task item after nested boundary stays separate
""");
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window
            {
                Width = 520,
                Height = 420,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(6);

            var safeIslandText = string.Join("\n", [
                "Safe heading",
                "Safe paragraph.",
                "• simple flat item",
                "  • nested item stays separate",
                "• [ ] task item after nested boundary stays separate",
            ]);
            var safeIsland = Assert.Single(window.GetVisualDescendants()
                .OfType<SelectableRichProseText>()
                .Where(block => IsEffectivelyVisible(block)
                    && string.Equals(NormalizeNewlines(ReadSelectableText(block)), safeIslandText, StringComparison.Ordinal)));

            Assert.Equal(["Heading", "Paragraph", "ListItem", "ListItem", "ListItem"], safeIsland.Blocks.Select(block => block.Kind.ToString()).ToArray());
            Assert.Contains("nested item stays separate", ReadSelectableText(safeIsland), StringComparison.Ordinal);
            Assert.Contains("task item after nested boundary stays separate", ReadSelectableText(safeIsland), StringComparison.Ordinal);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptBodyAndCodeLeavesUseSelectableTextWithoutSelectingToggleChrome()
    {
        await _session.Dispatch(async () =>
        {
            var markdownSession = FakeSession.CreateMarkdownMessage();
            var markdownControl = new AgentSessionView
            {
                Session = markdownSession,
            };
            var markdownWindow = new Window
            {
                Width = 900,
                Height = 700,
                Content = markdownControl,
            };

            markdownWindow.Show();
            await WaitForTranscriptAsync(markdownControl);

            var transcriptTextBubble = Assert.Single(markdownWindow.GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.Name == "TranscriptTextBlock" && IsEffectivelyVisible(border)));
            var markdownLeaves = transcriptTextBubble.GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(block => IsEffectivelyVisible(block)
                    && (block.Classes.Contains("markdownText")
                        || block.Classes.Contains("markdownHeading")))
                .ToArray();
            var codeBlock = Assert.Single(transcriptTextBubble.GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.Name == "MarkdownCodeBlock" && IsEffectivelyVisible(border)));
            var codeContentOwner = Assert.Single(codeBlock.GetVisualDescendants()
                .OfType<SelectableCodeBlockText>()
                .Where(IsEffectivelyVisible));

            Assert.NotEmpty(markdownLeaves);
            Assert.All(markdownLeaves.Select(block => Assert.IsAssignableFrom<SelectableTextBlock>(block)), AssertTranscriptSelectableHitArea);
            AssertTranscriptSelectableHitArea(codeContentOwner);
            Assert.Empty(codeBlock.GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(block => IsEffectivelyVisible(block) && block.Classes.Contains("codeBlockToken")));

            var codeBlockLabel = Assert.Single(transcriptTextBubble.GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(block => IsEffectivelyVisible(block) && block.Classes.Contains("codeBlockLabel")));
            Assert.IsNotType<SelectableTextBlock>(codeBlockLabel);
            AssertNoTranscriptSelectableHitArea(codeBlockLabel);

            markdownWindow.Close();
            await markdownControl.ResetAsync();
            await markdownSession.DisposeAsync();

            var toolSession = FakeSession.CreateToolOnlyTranscript(TurnInlayToolStatus.Running);
            var toolControl = new AgentSessionView
            {
                Session = toolSession,
            };
            var toolWindow = new Window
            {
                Width = 900,
                Height = 700,
                Content = toolControl,
            };

            toolWindow.Show();
            await WaitForTranscriptAsync(toolControl);

            var toolToggle = FindToolDetailToggle(toolWindow, "Bash");
            Assert.NotNull(toolToggle);
            Assert.DoesNotContain(toolToggle!.GetVisualDescendants().OfType<SelectableTextBlock>(), IsEffectivelyVisible);
            Assert.All(
                toolToggle.GetVisualDescendants().OfType<TextBlock>().Where(IsEffectivelyVisible),
                AssertNoTranscriptSelectableHitArea);
            toolToggle.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(2);

            AssertTranscriptSelectableHitArea(AssertVisibleSelectableText(toolWindow, "{\"command\":\"ls ..\"}"));
            AssertTranscriptSelectableHitArea(AssertVisibleSelectableText(toolWindow, "AudioTunePipeline\nBlazorApp1"));
            AssertNoTranscriptSelectableHitArea(AssertVisibleNonSelectableText(toolWindow, "Input"));
            AssertNoTranscriptSelectableHitArea(AssertVisibleNonSelectableText(toolWindow, "Output"));

            toolWindow.Close();
            await toolControl.ResetAsync();
            await toolSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task FencedCodeBlockRendersOneSelectableOwnerWithInlineSyntaxAndExactSelectableText()
    {
        await _session.Dispatch(async () =>
        {
            var longLine = "var longValue = \"" + new string('x', 150) + "\";";
            var codeLines = new[]
            {
                "    var answer = 42;  ",
                string.Empty,
                "return answer;",
                longLine,
                string.Empty,
            };
            var expectedCode = string.Join("\n", codeLines);
            var fakeSession = FakeSession.CreateMarkdownMessage();
            fakeSession.UpdateTailMarkdownText("Before code.\n\n```csharp\n" + string.Join("\n", codeLines) + "\n```\n\nAfter code.");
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

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var codeBlock = Assert.Single(window.GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.Name == "MarkdownCodeBlock" && IsEffectivelyVisible(border)));
            var codeContentOwner = Assert.Single(codeBlock.GetVisualDescendants()
                .OfType<SelectableCodeBlockText>()
                .Where(IsEffectivelyVisible));
            var languageLabel = Assert.Single(codeBlock.GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(block => block.Classes.Contains("codeBlockLabel") && IsEffectivelyVisible(block)));
            var copyButton = Assert.Single(codeBlock.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => IsEffectivelyVisible(button) && Equals(button.Content, "Copy code")));

            Assert.Equal("csharp", languageLabel.Text);
            Assert.NotNull(copyButton);
            Assert.Null(codeContentOwner.Text);
            Assert.NotNull(codeContentOwner.Inlines);
            Assert.Equal(expectedCode, codeContentOwner.Code);
            AssertTranscriptSelectableHitArea(codeContentOwner);
            Assert.Empty(codeBlock.GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(block => block.Classes.Contains("codeBlockToken") && IsEffectivelyVisible(block)));

            codeContentOwner.SelectAll();
            Assert.Equal(expectedCode, NormalizeNewlines(codeContentOwner.SelectedText));

            var rangeStart = expectedCode.IndexOf("answer", StringComparison.Ordinal);
            var rangeEnd = expectedCode.IndexOf(longLine, StringComparison.Ordinal);
            codeContentOwner.SelectionStart = rangeStart;
            codeContentOwner.SelectionEnd = rangeEnd;
            Assert.Equal("answer = 42;  \n\nreturn answer;\n", NormalizeNewlines(codeContentOwner.SelectedText));
            Assert.True(codeContentOwner.Bounds.Height >= (codeLines.Length * 20) - 1, $"Expected code content to reserve a line box for each canonical code line. Lines={codeLines.Length}, Bounds={codeContentOwner.Bounds.Height}.");

            var runs = codeContentOwner.Inlines!.OfType<Run>().ToArray();
            var returnRun = Assert.Single(runs.Where(run => string.Equals(run.Text, "return", StringComparison.Ordinal)));
            var numberRun = Assert.Single(runs.Where(run => string.Equals(run.Text, "42", StringComparison.Ordinal)));
            var stringRun = Assert.Single(runs.Where(run => string.Equals(run.Text, "\"" + new string('x', 150) + "\"", StringComparison.Ordinal)));
            Assert.Equal(BrushColor(SyntaxTokenForegroundConverter.BrushFor(TurnInlaySyntaxTokenKind.Keyword)), BrushColor(returnRun.Foreground));
            Assert.Equal(BrushColor(SyntaxTokenForegroundConverter.BrushFor(TurnInlaySyntaxTokenKind.Number)), BrushColor(numberRun.Foreground));
            Assert.Equal(BrushColor(SyntaxTokenForegroundConverter.BrushFor(TurnInlaySyntaxTokenKind.String)), BrushColor(stringRun.Foreground));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptBubbleDensityResourcesApplyToRepresentativeBorders()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Ready, "Ready");
            fakeSession.Messages =
            [
                new TurnInlayMessage(
                    "msg-density-user",
                    TurnInlayMessageRole.User,
                    now.AddSeconds(-1),
                    [new TurnInlayTextMessagePart("Prompt density reference")],
                    new TurnInlayMessageMetadata(null, null),
                    Array.Empty<TurnInlayDiagnosticItem>(),
                    TurnInlayMessageActionAvailability.None),
                new TurnInlayMessage(
                    "msg-density-assistant",
                    TurnInlayMessageRole.Assistant,
                    now,
                    [
                        new TurnInlayTextMessagePart("> quoted bubble\n\n```text\ncode bubble\n```", TurnInlayTextFormat.Markdown),
                        new TurnInlayReasoningMessagePart("Reasoning trace"),
                        new TurnInlayToolMessagePart("tool-density", "bash", TurnInlayToolStatus.Completed, "Bash", "output", null)
                        {
                            Input = "input",
                        },
                        new TurnInlayFileMessagePart("file:///tmp/density.txt", "text/plain", "density.txt"),
                    ],
                    new TurnInlayMessageMetadata(null, null),
                    Array.Empty<TurnInlayDiagnosticItem>(),
                    TurnInlayMessageActionAvailability.Copy),
            ];
            fakeSession.Capabilities = new TurnInlaySessionCapabilities
            {
                SupportsMarkdown = true,
                SupportsReasoning = true,
                SupportsMessageActions = true,
            };
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var transcriptPadding = ReadResource<Thickness>(control, "AgentSessionViewTranscriptTextPadding");
            var detailPadding = ReadResource<Thickness>(control, "AgentSessionViewTranscriptDetailBubblePadding");
            var quotePadding = ReadResource<Thickness>(control, "AgentSessionViewMarkdownQuotePadding");
            var codeHeaderPadding = ReadResource<Thickness>(control, "AgentSessionViewCodeBlockHeaderPadding");
            var codeContentPadding = ReadResource<Thickness>(control, "AgentSessionViewCodeBlockContentPadding");
            var markdownLineHeight = ReadResource<double>(control, "AgentSessionViewMarkdownTextLineHeight");
            var composerLineHeight = ReadResource<double>(control, "AgentSessionViewComposerTextBoxLineHeight");
            var bubbleRadius = ReadResource<CornerRadius>(control, "AgentSessionViewTranscriptBubbleCornerRadius");
            var detailRadius = ReadResource<CornerRadius>(control, "AgentSessionViewTranscriptDetailBubbleCornerRadius");
            var nestedRadius = ReadResource<CornerRadius>(control, "AgentSessionViewTranscriptNestedContentCornerRadius");
            Assert.Equal(new Thickness(3, 0, 3, 2), transcriptPadding);
            Assert.Equal(new Thickness(4, 2), detailPadding);
            Assert.Equal(new Thickness(6, 4), quotePadding);
            Assert.Equal(new Thickness(6, 4), codeHeaderPadding);
            Assert.Equal(new Thickness(6), codeContentPadding);
            Assert.Equal(20, markdownLineHeight);
            Assert.Equal(composerLineHeight, markdownLineHeight);
            Assert.Equal(new CornerRadius(4), bubbleRadius);
            Assert.Equal(new CornerRadius(4), detailRadius);
            Assert.Equal(new CornerRadius(4), nestedRadius);

            foreach (var toggle in window.GetVisualDescendants().OfType<Button>().Where(button => button.Name == "ToolDetailToggleButton" && button.IsEffectivelyVisible).ToArray())
                toggle.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(3);
            var namedBorders = window.GetVisualDescendants().OfType<Border>().ToArray();
            Border[] NamedBorders(string name)
            {
                var matches = namedBorders.Where(border => border.Name == name).ToArray();
                Assert.NotEmpty(matches);
                return matches;
            }

            Assert.All(NamedBorders("TranscriptTextBlock"), border =>
            {
                Assert.Equal(bubbleRadius, border.CornerRadius);
            });
            var transcriptTextContents = window.GetVisualDescendants()
                .OfType<StackPanel>()
                .Where(panel => panel.Name == "TranscriptTextBlockContent")
                .ToArray();
            Assert.NotEmpty(transcriptTextContents);
            Assert.All(transcriptTextContents, panel => Assert.Equal(transcriptPadding, panel.Margin));
            var fileCards = window.GetVisualDescendants().OfType<Button>().Where(button => button.Name == "FilePartBlock").ToArray();
            Assert.NotEmpty(fileCards);
            Assert.All(fileCards, border =>
            {
                Assert.Equal(transcriptPadding, border.Padding);
                Assert.Equal(bubbleRadius, border.CornerRadius);
            });
            Assert.DoesNotContain(namedBorders, border => border.Name == "ReasoningDetailBubble");
            Assert.All(NamedBorders("ToolDetailBubble"), border =>
            {
                Assert.Equal(detailPadding, border.Padding);
                Assert.Equal(detailRadius, border.CornerRadius);
            });
            Assert.All(NamedBorders("MarkdownQuoteBlock"), border =>
            {
                Assert.Equal(quotePadding, border.Padding);
                Assert.Equal(nestedRadius, border.CornerRadius);
            });
            Assert.All(NamedBorders("MarkdownCodeBlock"), border => Assert.Equal(nestedRadius, border.CornerRadius));
            Assert.All(NamedBorders("MarkdownCodeBlockHeader"), border => Assert.Equal(codeHeaderPadding, border.Padding));

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task OneLineTranscriptTextBubbleUsesComposerDensityGeometry()
    {
        await _session.Dispatch(async () =>
        {
            const double tolerance = 1.5;
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Ready, "Ready");
            fakeSession.Messages =
            [
                new TurnInlayMessage(
                    "msg-tight-bubble",
                    TurnInlayMessageRole.User,
                    DateTimeOffset.UtcNow,
                    [new TurnInlayTextMessagePart("test")],
                    new TurnInlayMessageMetadata(null, null),
                    Array.Empty<TurnInlayDiagnosticItem>(),
                    TurnInlayMessageActionAvailability.None),
            ];
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var transcriptPadding = ReadResource<Thickness>(control, "AgentSessionViewTranscriptTextPadding");
            var markdownLineHeight = ReadResource<double>(control, "AgentSessionViewMarkdownTextLineHeight");
            var composerLineHeight = ReadResource<double>(control, "AgentSessionViewComposerTextBoxLineHeight");
            var textBubble = FindTranscriptTextBubble(window, "test");
            var paragraphs = textBubble.GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(block => block.IsVisible && string.Equals(block.Text, "test", StringComparison.Ordinal))
                .ToArray();
            var expectedBubbleHeight = markdownLineHeight
                + transcriptPadding.Top
                + transcriptPadding.Bottom
                + textBubble.BorderThickness.Top
                + textBubble.BorderThickness.Bottom;

            Assert.Equal(new Thickness(3, 0, 3, 2), transcriptPadding);
            Assert.Equal(composerLineHeight, markdownLineHeight);
            Assert.NotEmpty(paragraphs);
            Assert.All(paragraphs, paragraph =>
            {
                Assert.Contains("markdownText", paragraph.Classes);
                Assert.Equal(markdownLineHeight, paragraph.LineHeight);
            });
            Assert.InRange(Math.Abs(textBubble.Bounds.Height - expectedBubbleHeight), 0, tolerance);
            Assert.InRange(textBubble.Bounds.Height, 0, 24.5 + tolerance);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RuntimeDefaultedAssistantMarkdownRendersStructuredBlocks()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRuntimeDefaultedAssistantMarkdownMessage();
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            await using var mount = MountControlForPresentation(control, fakeSession);

            await WaitUntilAsync(() => ReadViewModelMessages(control).Count() == 1, TimeSpan.FromSeconds(2));

            Assert.NotNull(control.DataContext);
            var messages = ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages").ToArray();
            var message = Assert.Single(messages);
            var blockKinds = ReadBlockKinds(message);

            Assert.Contains("Heading", blockKinds);
            Assert.Contains("ListItem", blockKinds);
            Assert.Contains("CodeBlock", blockKinds);
            Assert.DoesNotContain("# Markdown Test", ReadBlockDisplayText(message, 0), StringComparison.Ordinal);

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MarkdownToggleFallsBackToRawParagraphRendering()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
            var viewModel = new AgentSessionViewViewModel();
            await using var lifetime = new AgentSessionViewPresentationLifetime(fakeSession, Dispatcher.CurrentDispatcher);
            try
            {
                viewModel.SyncFromSession(
                    fakeSession,
                    AgentSessionViewSyncScope.All,
                    true,
                    lifetime,
                    fakeSession.CaptureTranscriptInput(),
                    Array.Empty<TurnInlaySessionBoundTask>(),
                    new TurnInlayFeatureToggles
                    {
                        ShowMarkdown = false,
                    },
                    diagnosticsEnabled: false,
                    allowUserInput: true,
                    allowMutationAffordances: true,
                    allowMonitorChildSessionApprovalActions: false,
                    fixedHeaderTitle: null);

                await viewModel.DrainRenderOperationsAsync();
                var message = Assert.Single(viewModel.Messages);
                var blockKinds = ReadBlockKinds(message);

                Assert.Single(blockKinds);
                Assert.Equal("Paragraph", blockKinds[0]);
                Assert.Contains("# Build Plan", ReadBlockDisplayText(message, 0), StringComparison.Ordinal);
            }
            finally
            {
                await viewModel.DetachAndRetireAllRenderStatesAsync();
                await fakeSession.DisposeAsync();
            }

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task LargeGeneratedVisibleContextRendersAsCompactInspectableBlock()
    {
        await _session.Dispatch(async () =>
        {
            var payload = "generated context sentinel " + new string('A', 24_000);
            var fakeSession = FakeSession.CreateBaseline();
            fakeSession.Messages =
            [
                new TurnInlayMessage(
                    "msg-generated-context",
                    TurnInlayMessageRole.User,
                    DateTimeOffset.UtcNow,
                    [new TurnInlayTextMessagePart(payload)
                    {
                        Metadata = new Dictionary<string, string>
                        {
                            ["source"] = "host_visible_context",
                            ["label"] = "Debug host generated context",
                        },
                    }],
                    new TurnInlayMessageMetadata(null, null),
                    Array.Empty<TurnInlayDiagnosticItem>(),
                    TurnInlayMessageActionAvailability.Copy),
            ];
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            await using var mount = MountControlForPresentation(control, fakeSession);

            await WaitUntilAsync(() => ReadViewModelMessages(control).Count() == 1, TimeSpan.FromSeconds(2));

            var message = Assert.Single(ReadViewModelMessages(control));
            var transcriptBlock = Assert.Single(ReadTranscriptBlocks(message));
            Assert.Equal("GeneratedContext", ReadEnumName(transcriptBlock, "Kind"));
            Assert.Empty(ReadProperty<IEnumerable<object>>(message, "TextBlocks"));
            Assert.True(ReadBoolProperty(message, "HasDiagnostics"));
            Assert.Contains(
                ReadProperty<IEnumerable<object>>(message, "DiagnosticItems"),
                item => string.Equals(ReadStringProperty(item, "Label"), "Timestamp", StringComparison.Ordinal));
            Assert.DoesNotContain("Working", ReadProperty<string>(message, "PlainText"), StringComparison.Ordinal);
            Assert.DoesNotContain("Compacted", ReadProperty<string>(message, "PlainText"), StringComparison.Ordinal);

            var generatedContext = ReadProperty<object>(transcriptBlock, "GeneratedContext");
            Assert.Contains("Debug host generated context", ReadStringProperty(generatedContext, "DisplayText"), StringComparison.Ordinal);
            Assert.Contains("generated context sentinel", ReadStringProperty(generatedContext, "PreviewText"), StringComparison.Ordinal);
            Assert.Equal(payload, ReadStringProperty(generatedContext, "FullText"));
            Assert.Equal(string.Empty, ReadStringProperty(generatedContext, "ExpandedText"));

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MixedTranscriptRenderingSupportsTextReasoningToolsFilesMarkdownAndDiagnostics()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMixedTranscript();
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

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            Assert.NotNull(transcript);
            Assert.NotNull(transcript!.ItemsSource);

            var messages = ((IEnumerable<object>)transcript.ItemsSource!).ToArray();
            Assert.Equal(2, messages.Length);

            var mixedMessage = messages[1];
            Assert.True(ReadBoolProperty(mixedMessage, "HasText"));
            Assert.True(ReadBoolProperty(mixedMessage, "HasReasoning"));
            Assert.True(ReadBoolProperty(mixedMessage, "HasToolSegments"));
            Assert.True(ReadBoolProperty(mixedMessage, "HasFiles"));
            Assert.True(ReadBoolProperty(mixedMessage, "HasDiagnostics"));
            Assert.Contains("CodeBlock", ReadBlockKinds(mixedMessage));

            var toolSegments = ReadProperty<IEnumerable<object>>(mixedMessage, "ToolSegments").ToArray();
            var toolSegment = Assert.Single(toolSegments);
            Assert.Equal("bash", ReadProperty<string>(toolSegment, "ToolName"));
            Assert.Equal(" — Completed", ReadProperty<string>(toolSegment, "StatusText"));
            Assert.Equal("git status --short", ReadProperty<string>(toolSegment, "Output"));
            Assert.Contains("git status --short", ReadProperty<string>(toolSegment, "Input"));
            Assert.True(ReadBoolProperty(toolSegment, "HasOutput"));
            Assert.True(ReadBoolProperty(toolSegment, "HasInput"));

            Assert.False(ReadBoolProperty(toolSegment, "IsExpanded"));
            Assert.NotNull(FindToolDetailToggle(window, "bash"));

            var diagnostics = ReadProperty<IEnumerable<object>>(mixedMessage, "DiagnosticItems").ToArray();
            Assert.Contains(diagnostics, item => string.Equals(ReadStringProperty(item, "Label"), "Timestamp", StringComparison.Ordinal));
            Assert.Contains(diagnostics, item => string.Equals(ReadStringProperty(item, "Label"), "Tokens Total", StringComparison.Ordinal));
            Assert.Contains(diagnostics, item => string.Equals(ReadStringProperty(item, "Value"), "42", StringComparison.Ordinal));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptMessageGroupsProjectOrderedChildBlocksWithoutFlatteningMessages()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages =
            [
                new TurnInlayMessage(
                    "msg-ordered",
                    TurnInlayMessageRole.Assistant,
                    DateTimeOffset.UtcNow,
                    new TurnInlayMessagePart[]
                    {
                        new TurnInlayTextMessagePart("first"),
                        new TurnInlayTextMessagePart("second"),
                        new TurnInlayToolMessagePart("tool-ordered", "bash", TurnInlayToolStatus.Completed, "Bash", "done", null),
                        new TurnInlayTextMessagePart("after tool"),
                        new TurnInlayCompactionMessagePart(true, false) { MarkerId = "compact-ordered" },
                        new TurnInlayFileMessagePart("C:\\repo\\README.md", "text/markdown", "README.md"),
                    },
                    new TurnInlayMessageMetadata(null, null),
                    [new TurnInlayDiagnosticItem("tokens.total", "9")],
                    TurnInlayMessageActionAvailability.Copy),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsCompactionMarkers = true,
                SupportsDiagnostics = true,
                SupportsMessageActions = true,
            };
            var control = new AgentSessionView { Session = fakeSession };
            await using var mount = MountControlForPresentation(control, fakeSession);

            await WaitUntilAsync(() => ReadViewModelMessages(control).Count() == 1, TimeSpan.FromSeconds(2));

            var message = Assert.Single(ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages"));
            var transcriptBlocks = ReadTranscriptBlocks(message);

            Assert.Equal(5, transcriptBlocks.Length);
            Assert.Equal(["Text", "Tool", "Text", "Compaction", "File"], transcriptBlocks.Select(block => ReadEnumName(block, "Kind")).ToArray());
            Assert.Equal("first" + Environment.NewLine + "second", ReadProperty<string>(transcriptBlocks[0], "TextForCopy"));
            Assert.Equal("after tool", ReadProperty<string>(transcriptBlocks[2], "TextForCopy"));
            Assert.True(ReadBoolProperty(message, "HasDiagnostics"));
            Assert.True(ReadBoolProperty(message, "CanCopy"));
            Assert.False(ReadBoolProperty(message, "CanRetry"));

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptRenderingShowsDuplicateSubmittedPromptPartsAsJoinedLines()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages =
            [
                new TurnInlayMessage(
                    "msg-duplicate-submitted-prompt-parts",
                    TurnInlayMessageRole.User,
                    DateTimeOffset.UtcNow,
                    [
                        new TurnInlayTextMessagePart("test"),
                        new TurnInlayTextMessagePart("test"),
                    ],
                    new TurnInlayMessageMetadata(null, null),
                    Array.Empty<TurnInlayDiagnosticItem>(),
                    TurnInlayMessageActionAvailability.Copy),
            ];
            var control = new AgentSessionView { Session = fakeSession };
            await using var mount = MountControlForPresentation(control, fakeSession);

            await WaitUntilAsync(() => ReadViewModelMessages(control).Count() == 1, TimeSpan.FromSeconds(2));

            var message = Assert.Single(ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages"));
            var transcriptBlock = Assert.Single(ReadTranscriptBlocks(message));

            Assert.Equal("Text", ReadEnumName(transcriptBlock, "Kind"));
            Assert.Equal("test" + Environment.NewLine + "test", ReadProperty<string>(transcriptBlock, "TextForCopy"));

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptMessageGroupsUseRailInsteadOfOuterBubbleCard()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMixedTranscript();
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            Assert.NotNull(transcript);
            var messages = ((IEnumerable<object>)transcript!.ItemsSource!).ToArray();
            var groups = window.GetVisualDescendants()
                .OfType<Grid>()
                .Where(grid => grid.Name == "TranscriptMessageGroup" && messages.Contains(grid.DataContext))
                .ToArray();
            var rails = window.GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.Name == "TranscriptMessageRail" && messages.Contains(border.DataContext))
                .ToArray();

            Assert.Equal(messages.Length, groups.Length);
            Assert.Equal(messages.Length, rails.Length);
            Assert.All(rails, rail => Assert.True(rail.Bounds.Height > 0, "Each transcript group should have a visible rail."));
            Assert.DoesNotContain(
                window.GetVisualDescendants().OfType<Border>(),
                border => messages.Contains(border.DataContext)
                          && border.Background is not null
                          && border.BorderThickness == new Thickness(1)
                          && border.CornerRadius.TopLeft >= 16);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptUserTextBubblesRightAlignWhenShortAndUseAvailableWidthWhenLong()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            const string shortPrompt = "test";
            var longPrompt = string.Join(" ", Enumerable.Repeat("Long user prompt text should wrap across the available transcript width", 8));
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages =
            [
                new TurnInlayMessage(
                    "msg-short-user",
                    TurnInlayMessageRole.User,
                    now.AddMinutes(-2),
                    [new TurnInlayTextMessagePart(shortPrompt)],
                    new TurnInlayMessageMetadata(null, null),
                    Array.Empty<TurnInlayDiagnosticItem>(),
                    TurnInlayMessageActionAvailability.None),
                new TurnInlayMessage(
                    "msg-long-user",
                    TurnInlayMessageRole.User,
                    now.AddMinutes(-1),
                    [new TurnInlayTextMessagePart(longPrompt)],
                    new TurnInlayMessageMetadata(null, null),
                    Array.Empty<TurnInlayDiagnosticItem>(),
                    TurnInlayMessageActionAvailability.None),
            ];
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 520, Height = 520, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var messages = ReadViewModelMessages(control).ToArray();
            var shortMessage = Assert.Single(messages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-short-user", StringComparison.Ordinal));
            var longMessage = Assert.Single(messages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-long-user", StringComparison.Ordinal));
            var shortGroup = Assert.Single(window.GetVisualDescendants().OfType<Grid>().Where(grid => grid.Name == "TranscriptMessageGroup" && ReferenceEquals(grid.DataContext, shortMessage)));
            var longGroup = Assert.Single(window.GetVisualDescendants().OfType<Grid>().Where(grid => grid.Name == "TranscriptMessageGroup" && ReferenceEquals(grid.DataContext, longMessage)));
            var shortBubble = FindTranscriptTextBubble(window, shortPrompt);
            var longBubble = FindTranscriptTextBubble(window, longPrompt);
            var shortGroupBounds = GetBoundsRelativeTo(shortGroup, control);
            var longGroupBounds = GetBoundsRelativeTo(longGroup, control);
            var shortBubbleBounds = GetBoundsRelativeTo(shortBubble, control);
            var longBubbleBounds = GetBoundsRelativeTo(longBubble, control);
            var contentLaneMargin = ReadResource<Thickness>(control, "AgentSessionViewTranscriptContentLaneMargin");
            const double userRailColumnWidth = 6;
            var shortContentRight = shortGroupBounds.Right - userRailColumnWidth;
            var longContentRight = longGroupBounds.Right - userRailColumnWidth;
            var shortContentWidth = shortContentRight - (shortGroupBounds.Left + contentLaneMargin.Left);
            var longContentWidth = longContentRight - (longGroupBounds.Left + contentLaneMargin.Left);

            Assert.InRange(Math.Abs(shortBubbleBounds.Right - shortContentRight), 0, 1.5);
            Assert.True(shortBubbleBounds.Width < shortContentWidth * 0.5, "Short user prompts should shrink to content instead of filling the whole row.");
            Assert.InRange(Math.Abs(longBubbleBounds.Right - longContentRight), 0, 1.5);
            Assert.True(longBubbleBounds.Width > longContentWidth * 0.70, "Long user prompts should keep using the available transcript width before wrapping.");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task EmptyAssistantProtocolMessageShowsOneLineNoticeWithoutPlainText()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new TurnInlayMessage("msg-empty", TurnInlayMessageRole.Assistant, now, [], new TurnInlayMessageMetadata(null, null) { FinishReason = null }, Array.Empty<TurnInlayDiagnosticItem>(), TurnInlayMessageActionAvailability.None),
            ];
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var message = Assert.Single(ReadViewModelMessages(control));
            var block = Assert.Single(ReadTranscriptBlocks(message));
            Assert.Equal("ProtocolNotice", ReadEnumName(block, "Kind"));
            Assert.Equal(string.Empty, ReadProperty<string>(message, "PlainText"));
            var notice = Assert.Single(window.GetVisualDescendants().OfType<Border>(), candidate =>
                candidate.Name == "ProtocolNoticeBlock" && IsEffectivelyVisible(candidate));
            var selectable = Assert.Single(notice.GetVisualDescendants().OfType<SelectableTextBlock>(), IsEffectivelyVisible);
            Assert.True(selectable.IsHitTestVisible);
            Assert.Equal("Response opened. No visible Content.", selectable.Text);
            Assert.Equal(selectable.Text, AutomationProperties.GetName(notice));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Copy message");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task EmptyAssistantLiveTailSuppressesProtocolNoticeWhileThinking()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Running, "Thinking");
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new TurnInlayMessage("msg-empty", TurnInlayMessageRole.Assistant, now, [], new TurnInlayMessageMetadata(null, null) { FinishReason = null }, Array.Empty<TurnInlayDiagnosticItem>(), TurnInlayMessageActionAvailability.None),
            ];
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var message = Assert.Single(ReadViewModelMessages(control));
            Assert.Empty(ReadTranscriptBlocks(message));
            Assert.True(ReadProperty<bool>(message, "ShowInlineThinkingIndicator"));
            Assert.Equal(string.Empty, ReadProperty<string>(message, "PlainText"));
            Assert.DoesNotContain("Response opened. No visible Content.", VisibleText(window));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task EmptyAssistantLiveTailShowsProtocolNoticeAfterRunSettles()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Running, "Thinking");
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new TurnInlayMessage("msg-empty", TurnInlayMessageRole.Assistant, now, [], new TurnInlayMessageMetadata(null, null) { FinishReason = null }, Array.Empty<TurnInlayDiagnosticItem>(), TurnInlayMessageActionAvailability.None),
            ];
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);
            Assert.DoesNotContain("Response opened. No visible Content.", VisibleText(window));

            await fakeSession.CancelAsync();
            await WaitForTranscriptAsync(control);

            var message = Assert.Single(ReadViewModelMessages(control));
            var block = Assert.Single(ReadTranscriptBlocks(message));
            Assert.Equal("ProtocolNotice", ReadEnumName(block, "Kind"));
            Assert.False(ReadProperty<bool>(message, "ShowInlineThinkingIndicator"));
            Assert.Contains("Response opened. No visible Content.", VisibleText(window));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task EmptyAssistantLiveTailShowsProtocolNoticeAfterLaterMessageArrives()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Running, "Thinking");
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new TurnInlayMessage("msg-empty", TurnInlayMessageRole.Assistant, now, [], new TurnInlayMessageMetadata(null, null) { FinishReason = null }, Array.Empty<TurnInlayDiagnosticItem>(), TurnInlayMessageActionAvailability.None),
            ];
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);
            Assert.DoesNotContain("Response opened. No visible Content.", VisibleText(window));

            fakeSession.AppendAssistantMessage("msg-next", "Future response");
            await WaitForTranscriptAsync(control);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(2, messages.Length);
            var block = Assert.Single(ReadTranscriptBlocks(messages[0]));
            Assert.Equal("ProtocolNotice", ReadEnumName(block, "Kind"));
            Assert.Contains("Response opened. No visible Content.", VisibleText(window));
            Assert.Contains("Future response", VisibleText(window));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptGroupingKeepsPendingApprovalAndQuestionComposerSurfacesVisible()
    {
        await _session.Dispatch(async () =>
        {
            var approvalSession = FakeSession.CreateWithApproval("session-approval", "approval-visible");
            var questionSession = FakeSession.CreateWithQuestion("session-question", "question-visible");
            var approvalControl = new AgentSessionView { Session = approvalSession };
            var questionControl = new AgentSessionView { Session = questionSession };
            var window = new Window
            {
                Width = 900,
                Height = 900,
                Content = new StackPanel { Children = { approvalControl, questionControl } },
            };

            window.Show();
            await WaitForTranscriptAsync(approvalControl);
            await WaitForTranscriptAsync(questionControl);
            await WaitForLayoutAsync(4);

            Assert.True(approvalControl.FindControl<Border>("ApprovalCard")!.IsVisible);
            Assert.True(questionControl.FindControl<Border>("QuestionCard")!.IsVisible);
            Assert.Contains(window.GetVisualDescendants().OfType<Border>(), border => border.Name == "TranscriptMessageRail" && border.IsVisible);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && string.Equals(block.Text, "Working", StringComparison.Ordinal));

            window.Close();
            await approvalSession.DisposeAsync();
            await questionSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ToolOnlyAssistantMessageKeepsAssistantGroupWithToolChildBlock()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateToolOnlyTranscript(TurnInlayToolStatus.Running);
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

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            Assert.NotNull(transcript);
            Assert.NotNull(transcript!.ItemsSource);

            var message = Assert.Single((IEnumerable<object>)transcript.ItemsSource!);
            Assert.Equal("Assistant", ReadProperty<string>(message, "Role"));
            Assert.True(ReadBoolProperty(message, "HasToolSegments"));
            Assert.False(ReadBoolProperty(message, "HasText"));
            Assert.Equal("Tool", ReadEnumName(Assert.Single(ReadTranscriptBlocks(message)), "Kind"));

            var toolSegment = Assert.Single(ReadProperty<IEnumerable<object>>(message, "ToolSegments"));
            Assert.Equal("bash", ReadProperty<string>(toolSegment, "ToolName"));
            Assert.Equal(" — Running", ReadProperty<string>(toolSegment, "StatusText"));
            Assert.False(ReadBoolProperty(toolSegment, "IsExpandedByDefault"));

            var toolToggle = FindToolDetailToggle(window, "bash");
            Assert.NotNull(toolToggle);
            Assert.False(ReadBoolProperty(toolSegment, "IsExpanded"));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ToolDetailCopyButtonsCopyOnlySelectedToolField()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateToolOnlyTranscript(TurnInlayToolStatus.Running);
            var tool = Assert.IsType<TurnInlayToolMessagePart>(fakeSession.Messages[0].Parts[0]);
            fakeSession.Messages =
            [
                fakeSession.Messages[0] with
                {
                    Parts =
                    [
                        tool with
                        {
                            Input = "{\"command\":\"dotnet test\"}",
                            Summary = "tests passed",
                            ErrorText = "warning: none",
                        },
                    ],
                },
            ];
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var invokedActions = new List<string>();
            control.MessageInvoked += (_, args) => invokedActions.Add(args.Action);

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "ToolDetailToggleButton" && button.IsEffectivelyVisible)
                .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(2);
            foreach (var (content, expectedText, expectedAction) in new[]
                     {
                         ("Copy input", "{\"command\":\"dotnet test\"}", "copy-tool-input"),
                         ("Copy output", "tests passed", "copy-tool-output"),
                         ("Copy error", "warning: none", "copy-tool-error"),
                     })
            {
                var button = window.GetVisualDescendants()
                    .OfType<Button>()
                    .FirstOrDefault(candidate => candidate.IsVisible && Equals(candidate.Content, content));
                Assert.NotNull(button);
                button!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                await WaitForLayoutAsync(4);

                Assert.NotNull(window.Clipboard);
                Assert.Equal(expectedText, await window.Clipboard!.TryGetTextAsync());
                Assert.Contains(expectedAction, invokedActions);
            }

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ApplyPatchToolDetailsShowDerivedPatchProgress()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateApplyPatchToolTranscript(TurnInlayToolStatus.Running);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            await using var mount = MountControlForPresentation(control, fakeSession);

            await WaitUntilAsync(() => ReadViewModelMessages(control).Count() == 1, TimeSpan.FromSeconds(2));

            Assert.NotNull(control.DataContext);
            var message = Assert.Single(ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages"));
            var toolSegment = Assert.Single(ReadProperty<IEnumerable<object>>(message, "ToolSegments"));
            Assert.Equal("apply_patch", ReadProperty<string>(toolSegment, "ToolName"));
            Assert.Equal("Patch — Running", ReadProperty<string>(toolSegment, "Header"));
            Assert.True(ReadBoolProperty(toolSegment, "HasPatchProgress"));

            var patchProgress = ReadProperty<object>(toolSegment, "PatchProgress");
            Assert.Equal("Applying patch", ReadProperty<string>(patchProgress, "PhaseText"));
            Assert.Equal("3 files, +3/-1", ReadProperty<string>(patchProgress, "SummaryText"));

            var files = ReadProperty<IEnumerable<object>>(patchProgress, "Files").ToArray();
            Assert.Collection(
                files,
                file =>
                {
                    Assert.Equal("Patched", ReadProperty<string>(file, "Action"));
                    Assert.Equal("src/App.cs", ReadProperty<string>(file, "Path"));
                    Assert.Equal("+1/-1", ReadProperty<string>(file, "ChangeText"));
                },
                file =>
                {
                    Assert.Equal("Created", ReadProperty<string>(file, "Action"));
                    Assert.Equal("docs/new.md", ReadProperty<string>(file, "Path"));
                    Assert.Equal("+2/-0", ReadProperty<string>(file, "ChangeText"));
                },
                file =>
                {
                    Assert.Equal("Deleted", ReadProperty<string>(file, "Action"));
                    Assert.Equal("obsolete.txt", ReadProperty<string>(file, "Path"));
                    Assert.Equal("+0/-0", ReadProperty<string>(file, "ChangeText"));
                });

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ToolDisplayDescriptorOverridesDerivedToolDetailsWhenPresent()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateApplyPatchToolTranscript(TurnInlayToolStatus.Running);
            var tool = Assert.IsType<TurnInlayToolMessagePart>(fakeSession.Messages[0].Parts[0]);
            fakeSession.Messages =
            [
                fakeSession.Messages[0] with
                {
                    Parts =
                    [
                        tool with
                        {
                            Details = new Dictionary<string, string>
                            {
                                ["raw"] = "fallback detail",
                            },
                            DisplayDescriptor = new TurnInlayToolDisplayDescriptor("Descriptor patch - Half done", "Descriptor title", "Half done")
                            {
                                Details =
                                [
                                    new TurnInlayToolDisplayDetailDescriptor("Descriptor detail", "safe display value"),
                                ],
                                PatchProgress = new TurnInlayToolPatchProgressDescriptor("Reviewing patch", "descriptor scope")
                                {
                                    Files =
                                    [
                                        new TurnInlayToolPatchProgressFileDescriptor("src/Descriptor.cs", "Reviewed", 7, 2),
                                    ],
                                },
                            },
                        },
                    ],
                },
            ];
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            await using var mount = MountControlForPresentation(control, fakeSession);

            await WaitUntilAsync(() => ReadViewModelMessages(control).Count() == 1, TimeSpan.FromSeconds(2));

            Assert.NotNull(control.DataContext);
            var message = Assert.Single(ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages"));
            var toolSegment = Assert.Single(ReadProperty<IEnumerable<object>>(message, "ToolSegments"));
            Assert.Equal("Patch — Running", ReadProperty<string>(toolSegment, "Header"));
            Assert.Equal("Descriptor title", ReadProperty<string>(toolSegment, "Title"));
            Assert.Equal(" — Running", ReadProperty<string>(toolSegment, "StatusText"));
            Assert.Equal("Half done", ReadProperty<string>(toolSegment, "ExpandedStatusText"));
            Assert.True(ReadBoolProperty(toolSegment, "HasPatchProgress"));

            var patchProgress = ReadProperty<object>(toolSegment, "PatchProgress");
            Assert.Equal("Reviewing patch", ReadProperty<string>(patchProgress, "PhaseText"));
            Assert.Equal("descriptor scope", ReadProperty<string>(patchProgress, "SummaryText"));
            var file = Assert.Single(ReadProperty<IEnumerable<object>>(patchProgress, "Files"));
            Assert.Equal("Reviewed", ReadProperty<string>(file, "Action"));
            Assert.Equal("src/Descriptor.cs", ReadProperty<string>(file, "Path"));
            Assert.Equal("+7/-2", ReadProperty<string>(file, "ChangeText"));

            var details = ReadProperty<IEnumerable<object>>(toolSegment, "Details").ToArray();
            var detail = Assert.Single(details);
            Assert.Equal("Descriptor detail", ReadProperty<string>(detail, "Label"));
            Assert.Equal("safe display value", ReadProperty<string>(detail, "Value"));

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ToolDisplayDescriptorEmptyPatchProgressDoesNotParseRawInputOnUiThread()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateApplyPatchToolTranscript(TurnInlayToolStatus.Running);
            var tool = Assert.IsType<TurnInlayToolMessagePart>(fakeSession.Messages[0].Parts[0]);
            fakeSession.Messages =
            [
                fakeSession.Messages[0] with
                {
                    Parts =
                    [
                        tool with
                        {
                            DisplayDescriptor = new TurnInlayToolDisplayDescriptor(null, null, null)
                            {
                                PatchProgress = new TurnInlayToolPatchProgressDescriptor(null, null),
                            },
                        },
                    ],
                },
            ];
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            await using var mount = MountControlForPresentation(control, fakeSession);

            await WaitUntilAsync(() => ReadViewModelMessages(control).Count() == 1, TimeSpan.FromSeconds(2));

            Assert.NotNull(control.DataContext);
            var message = Assert.Single(ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages"));
            var toolSegment = Assert.Single(ReadProperty<IEnumerable<object>>(message, "ToolSegments"));
            Assert.Equal("Patch — Running", ReadProperty<string>(toolSegment, "Header"));
            var patchProgress = ReadProperty<object>(toolSegment, "PatchProgress");
            Assert.Equal("Applying patch", ReadProperty<string>(patchProgress, "PhaseText"));
            Assert.Equal("patch progress", ReadProperty<string>(patchProgress, "SummaryText"));

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ToolDetailExpansionSurvivesTranscriptRefresh()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateToolOnlyTranscript(TurnInlayToolStatus.Completed);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var externalFocus = new Button { Content = "External focus target" };
            var host = new DockPanel();
            DockPanel.SetDock(externalFocus, Dock.Bottom);
            host.Children.Add(externalFocus);
            host.Children.Add(control);
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = host,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            Assert.NotNull(transcript);

            var toolToggle = FindToolDetailToggle(window, "bash");
            Assert.NotNull(toolToggle);
            Assert.False(ReadBoolProperty(Assert.Single(ReadProperty<IEnumerable<object>>(Assert.Single((IEnumerable<object>)transcript!.ItemsSource!), "ToolSegments")), "IsExpanded"));

            toolToggle!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);
            Assert.True(toolToggle.Focus());
            await WaitUntilAsync(() => toolToggle.IsFocused, TimeSpan.FromSeconds(2));

            var message = Assert.Single((IEnumerable<object>)transcript!.ItemsSource!);
            var toolSegment = Assert.Single(ReadProperty<IEnumerable<object>>(message, "ToolSegments"));
            Assert.True(ReadBoolProperty(toolSegment, "IsExpanded"));

            fakeSession.UpdateToolOnlyOutput("AudioTunePipeline\nBlazorApp1\nTurnInlay");
            await WaitForLayoutAsync(4);

            message = Assert.Single((IEnumerable<object>)transcript.ItemsSource!);
            toolSegment = Assert.Single(ReadProperty<IEnumerable<object>>(message, "ToolSegments"));
            Assert.True(ReadBoolProperty(toolSegment, "IsExpanded"));

            toolToggle = FindToolDetailToggle(window, "bash");
            Assert.NotNull(toolToggle);
            Assert.True(ReadBoolProperty(toolSegment, "IsExpanded"));
            await WaitUntilAsync(() => toolToggle!.IsFocused, TimeSpan.FromSeconds(2));

            Assert.True(externalFocus.Focus());
            await WaitUntilAsync(() => externalFocus.IsFocused, TimeSpan.FromSeconds(2));
            fakeSession.UpdateToolOnlyOutput("A second source-only refresh");
            await WaitForLayoutAsync(4);
            Assert.True(externalFocus.IsFocused);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DuplicateToolCallExpansionStateSurvivesSecondTranscriptSyncInSourceOrder()
    {
        await _session.Dispatch(async () =>
        {
            const string messageId = "msg-duplicate-tools";
            const string callId = "call-shared";
            var fakeSession = FakeSession.CreateReady();
            fakeSession.Messages =
            [
                CreateTestMessage(messageId, TurnInlayMessageRole.Assistant,
                [
                    new TurnInlayToolMessagePart(callId, "bash", TurnInlayToolStatus.Running, "First tool", null, null),
                    new TurnInlayToolMessagePart(callId, "read", TurnInlayToolStatus.Pending, "Second tool", null, null),
                ]),
            ];
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitUntilAsync(() => ReadViewModelMessages(control).Count() == 1, TimeSpan.FromSeconds(2));

            var initialMessage = Assert.Single(ReadViewModelMessages(control));
            var initialTools = ReadTranscriptBlocks(initialMessage)
                .Select(block => Assert.IsType<TurnInlayTranscriptBlockViewItem>(block).Tool!)
                .ToArray();
            Assert.Equal(["Bash — Running", "Read — Pending"], initialTools.Select(tool => tool.Header).ToArray());
            initialTools[0].RestoreExpansionState(isExpanded: true, hasOperatorExpansionState: true);
            initialTools[1].RestoreExpansionState(isExpanded: false, hasOperatorExpansionState: true);

            fakeSession.Messages =
            [
                fakeSession.Messages[0] with
                {
                    Parts =
                    [
                        new TurnInlayToolMessagePart(callId, "bash", TurnInlayToolStatus.Completed, "First updated", "first result", null),
                        new TurnInlayToolMessagePart(callId, "read", TurnInlayToolStatus.Running, "Second updated", "second result", null),
                    ],
                },
            ];
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitUntilAsync(
                () => ReadTranscriptBlocks(Assert.Single(ReadViewModelMessages(control)))
                    .Select(block => ReadProperty<object>(block, "Tool"))
                    .All(tool => ReadProperty<string>(tool, "Title").Contains("updated", StringComparison.OrdinalIgnoreCase)),
                TimeSpan.FromSeconds(2));

            var updatedMessage = Assert.Single(ReadViewModelMessages(control));
            var updatedTools = ReadTranscriptBlocks(updatedMessage)
                .Select(block => Assert.IsType<TurnInlayTranscriptBlockViewItem>(block).Tool!)
                .ToArray();
            Assert.Equal(["Bash — Completed", "Read — Running"], updatedTools.Select(tool => tool.Header).ToArray());
            Assert.Equal(["First updated", "Second updated"], updatedTools.Select(tool => tool.Title).ToArray());
            Assert.Equal(["first result", "second result"], updatedTools.Select(tool => tool.Output).ToArray());
            Assert.True(updatedTools[0].IsExpanded);
            Assert.False(updatedTools[1].IsExpanded);
            Assert.All(updatedTools, tool => Assert.True(tool.HasOperatorExpansionState));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ToolDetailExpansionRoundTripsThroughControlSnapshotPresentationState()
    {
        await _session.Dispatch(async () =>
        {
            var exportSession = FakeSession.CreateToolOnlyTranscript(TurnInlayToolStatus.Completed);
            var exportControl = new AgentSessionView
            {
                Session = exportSession,
            };
            var exportWindow = new Window
            {
                Width = 900,
                Height = 700,
                Content = exportControl,
            };

            exportWindow.Show();
            await WaitForTranscriptAsync(exportControl);

            var toolToggle = FindToolDetailToggle(exportWindow, "bash");
            Assert.NotNull(toolToggle);

            toolToggle!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);

            var snapshot = await exportControl.ExportSessionSnapshotAsync();
            var detailState = Assert.Single(snapshot.TranscriptPresentationState!.DetailExpansionStates);
            Assert.True(detailState.IsExpanded);
            Assert.Equal(
                TurnInlayTranscriptProjectionKeys.CreateToolCallExpansionKey("msg-tool-only", "tool-1"),
                detailState.DetailKey);
            Assert.DoesNotContain("ls ..", detailState.DetailKey, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("command", detailState.DetailKey, StringComparison.OrdinalIgnoreCase);
            exportWindow.Close();

            var importSession = FakeSession.CreateToolOnlyTranscript(TurnInlayToolStatus.Completed);
            var importControl = new AgentSessionView
            {
                Session = importSession,
            };
            var importWindow = new Window
            {
                Width = 900,
                Height = 700,
                Content = importControl,
            };

            importWindow.Show();
            await importControl.ImportSessionSnapshotAsync(snapshot);
            await WaitForTranscriptAsync(importControl);

            var importedToggle = FindToolDetailToggle(importWindow, "bash");
            Assert.NotNull(importedToggle);
            var importedMessage = Assert.Single(ReadViewModelMessages(importControl));
            var importedToolSegment = Assert.Single(ReadProperty<IEnumerable<object>>(importedMessage, "ToolSegments"));
            Assert.True(ReadBoolProperty(importedToolSegment, "IsExpanded"));
            var importedSnapshot = await importControl.ExportSessionSnapshotAsync();
            var importedState = Assert.Single(importedSnapshot.TranscriptPresentationState!.DetailExpansionStates);
            Assert.Equal(detailState.DetailKey, importedState.DetailKey);
            Assert.True(importedState.IsExpanded);

            importWindow.Close();
            await exportSession.DisposeAsync();
            await importSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FailedSnapshotImportPreservesExistingPresentationExpansionState()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateToolOnlyTranscript(TurnInlayToolStatus.Completed);
            fakeSession.ImportSnapshotException = new InvalidDataException("snapshot rejected before runtime mutation");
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

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var toolToggle = FindToolDetailToggle(window, "bash");
            Assert.NotNull(toolToggle);
            toolToggle!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);

            var message = Assert.Single(ReadViewModelMessages(control));
            var toolSegment = Assert.Single(ReadProperty<IEnumerable<object>>(message, "ToolSegments"));
            Assert.True(ReadBoolProperty(toolSegment, "IsExpanded"));

            var snapshot = new TurnInlaySessionSnapshot(
                TurnInlaySessionSnapshot.CurrentSchemaVersion,
                "ses-import",
                DateTimeOffset.UtcNow,
                "C:/repo",
                TurnInlaySessionState.Ready,
                TurnInlaySessionState.Ready,
                "Ready",
                null,
                null,
                null,
                null,
                Array.Empty<TurnInlaySnapshotCheckpointReference>(),
                Array.Empty<TurnInlaySnapshotNotice>())
            {
                TranscriptPresentationState = null,
            };

            await Assert.ThrowsAsync<InvalidDataException>(() => control.ImportSessionSnapshotAsync(snapshot));
            await WaitForTranscriptAsync(control);

            message = Assert.Single(ReadViewModelMessages(control));
            toolSegment = Assert.Single(ReadProperty<IEnumerable<object>>(message, "ToolSegments"));
            Assert.True(ReadBoolProperty(toolSegment, "IsExpanded"));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FencedCodeBlockCopyCopiesOnlyCodeContent()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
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
            var invokedActions = new List<string>();

            control.MessageInvoked += (_, args) => invokedActions.Add(args.Action);

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var copyCodeButton = window.GetVisualDescendants()
                .OfType<Button>()
                .FirstOrDefault(button => button.IsVisible && Equals(button.Content, "Copy code"));

            Assert.NotNull(copyCodeButton);
            copyCodeButton!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);

            Assert.NotNull(window.Clipboard);
            var clipboardText = await window.Clipboard!.TryGetTextAsync();
            Assert.Equal("var answer = 42;\nConsole.WriteLine(answer);", clipboardText!.Replace("\r\n", "\n", StringComparison.Ordinal));
            Assert.Contains("copy-code", invokedActions);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CodeBlocksExposeSyntaxHighlightTokens()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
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

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);
            await ((AgentSessionViewViewModel)control.DataContext!).DrainRenderOperationsAsync();
            await WaitForLayoutAsync(2);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            Assert.NotNull(transcript);
            Assert.NotNull(transcript!.ItemsSource);

            var message = ((IEnumerable<object>)transcript.ItemsSource!).Single();
            var codeBlock = ReadBlocks(message).First(block => string.Equals(ReadEnumName(block, "Kind"), "CodeBlock", StringComparison.Ordinal));
            var codeLines = ReadProperty<IEnumerable<object>>(codeBlock, "CodeLines").ToArray();
            var tokenKinds = codeLines
                .SelectMany(line => ReadProperty<IEnumerable<object>>(line, "Tokens"))
                .Select(token => ReadEnumName(token, "Kind"))
                .ToArray();

            Assert.Contains(tokenKinds, kind => string.Equals(kind, "Keyword", StringComparison.Ordinal) || string.Equals(kind, "Type", StringComparison.Ordinal));
            Assert.Contains("Number", tokenKinds);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CodeBlockTextUsesExplicitNonClippingLineMetrics()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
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

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var codeContentOwner = window.GetVisualDescendants()
                .OfType<SelectableCodeBlockText>()
                .FirstOrDefault(block => block.IsVisible
                    && block.Classes.Contains("codeBlockContent"));

            Assert.NotNull(codeContentOwner);
            Assert.Equal(20, codeContentOwner!.LineHeight);
            Assert.True(codeContentOwner.Bounds.Height >= 39, $"Expected code content text to reserve non-clipping line boxes. Bounds={codeContentOwner.Bounds.Height}");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MarkdownMessageActionsRaiseExternalOpenRequests()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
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
            TurnInlayExternalOpenRequest? raisedRequest = null;
            AgentSessionView.TurnInlayMessageInvokedEventArgs? invoked = null;
            var defaultOpens = CaptureDefaultExternalOpens(control);

            control.ExternalOpenRequested += (_, args) => raisedRequest = args.Request;
            control.MessageInvoked += (_, args) => invoked = args;

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            await Assert.IsType<AgentSessionViewViewModel>(control.DataContext).DrainRenderOperationsAsync();
            await WaitForLayoutAsync(2);
            var message = Assert.Single(ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages"));
            var openButton = new Button { CommandParameter = ReadProperty<object>(message, "PrimaryExternalTarget") };
            InvokeNonPublicHandler(control, "OnOpenExternalClick", openButton, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);

            Assert.NotNull(raisedRequest);
            Assert.Equal(TurnInlayExternalOpenKind.Url, raisedRequest!.Kind);
            Assert.Equal("https://example.com/docs", raisedRequest.Target);
            Assert.Equal("msg-markdown", raisedRequest.MessageId);
            Assert.Equal("MarkdownLink", raisedRequest.SourceSurface);
            Assert.Equal("https://example.com/docs", raisedRequest.DisplayContext);
            Assert.Empty(defaultOpens);
            Assert.NotNull(invoked);
            Assert.Equal("open-external", invoked!.Action);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    public async Task FooterOpenMessageTargetAndInlineLinkButtonAreRemovedButInlineLinkAndFileOpenRemain()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
            fakeSession.Messages =
            [
                fakeSession.Messages[0] with
                {
                    Parts =
                    [
                        new TurnInlayTextMessagePart("Read [Docs](https://example.com/docs).", TurnInlayTextFormat.Markdown),
                        new TurnInlayFileMessagePart("C:/repo/README.md", "text/markdown", "README.md"),
                    ],
                    AvailableActions = TurnInlayMessageActionAvailability.Copy,
                },
            ];
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var visibleButtons = window.GetVisualDescendants()
                .OfType<Button>()
                .Where(IsEffectivelyVisible)
                .ToArray();

            Assert.DoesNotContain(visibleButtons, button => AutomationProperties.GetName(button) == "Open message target");
            Assert.DoesNotContain(visibleButtons, button => AutomationProperties.GetName(button) == "Open external target");
            Assert.Contains(visibleButtons, button => button.Name == "FilePartBlock" && AutomationProperties.GetName(button) == "README.md");
            Assert.Single(visibleButtons.Where(button => AutomationProperties.GetName(button) == "Copy message"));

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ExternalOpenUsesHostBridgeAsHandlerAndEventAsNotificationWhenBridgeIsPresent()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
            var hostBridge = new CountingPendingHostBridge();
            var control = new AgentSessionView
            {
                Session = fakeSession,
                HostBridge = hostBridge,
            };
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };
            AgentSessionView.TurnInlayExternalOpenRequestedEventArgs? raised = null;
            var defaultOpens = CaptureDefaultExternalOpens(control);

            control.ExternalOpenRequested += (_, args) => raised = args;

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            await Assert.IsType<AgentSessionViewViewModel>(control.DataContext).DrainRenderOperationsAsync();
            await WaitForLayoutAsync(2);
            var message = Assert.Single(ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages"));
            var openButton = new Button { CommandParameter = ReadProperty<object>(message, "PrimaryExternalTarget") };
            InvokeNonPublicHandler(control, "OnOpenExternalClick", openButton, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);

            Assert.NotNull(raised);
            Assert.True(raised!.HandledByHostBridge);
            Assert.Equal(1, hostBridge.ExternalOpenRequestCount);
            Assert.Equal("https://example.com/docs", hostBridge.LastExternalOpenRequest?.Target);
            Assert.Equal("MarkdownLink", hostBridge.LastExternalOpenRequest?.SourceSurface);
            Assert.Empty(defaultOpens);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    public async Task RichMarkdownLinkCtrlClickRoutesThroughExternalOpenEventAndHostBridgeExactlyOnce()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
            fakeSession.UpdateTailMarkdownText("Open [Docs](https://example.com/docs) through the rich owner.");
            var hostBridge = new CountingPendingHostBridge();
            var control = new AgentSessionView
            {
                Session = fakeSession,
                HostBridge = hostBridge,
            };
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };
            var raised = new List<AgentSessionView.TurnInlayExternalOpenRequestedEventArgs>();
            var defaultOpens = CaptureDefaultExternalOpens(control);
            control.ExternalOpenRequested += (_, args) => raised.Add(args);

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(6);

            var richOwner = Assert.Single(window.GetVisualDescendants()
                .OfType<SelectableRichProseText>()
                .Where(block => IsEffectivelyVisible(block)
                    && NormalizeNewlines(ReadSelectableText(block))?.Contains("Docs", StringComparison.Ordinal) == true));
            var ownerText = NormalizeNewlines(ReadSelectableText(richOwner))!;
            var docsPoint = await GetNativeTextPositionPointAsync(window, richOwner, ownerText.IndexOf("Docs", StringComparison.Ordinal), "Docs".Length);

            CtrlClick(window, docsPoint);
            await WaitUntilAsync(() => raised.Count == 1 && hostBridge.ExternalOpenRequestCount == 1, TimeSpan.FromSeconds(2));
            await WaitForLayoutAsync(2);

            var request = Assert.Single(raised).Request;
            Assert.True(raised[0].HandledByHostBridge);
            Assert.Equal(1, hostBridge.ExternalOpenRequestCount);
            Assert.Equal(TurnInlayExternalOpenKind.Url, request.Kind);
            Assert.Equal("https://example.com/docs", request.Target);
            Assert.Equal("msg-markdown", request.MessageId);
            Assert.Equal("MarkdownLink", request.SourceSurface);
            Assert.Equal("https://example.com/docs", hostBridge.LastExternalOpenRequest?.Target);
            Assert.Equal("MarkdownLink", hostBridge.LastExternalOpenRequest?.SourceSurface);
            Assert.Empty(defaultOpens);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    [Trait("Risk", "TranscriptRendering")]
    public async Task SourceBlankRowInsideRichLinksFailsClosedForCtrlClickAndKeepsAdjacentLinksActive()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
            fakeSession.UpdateTailMarkdownText("[First](https://example.com/first)\n\n[Second](https://example.com/second)");
            var hostBridge = new CountingPendingHostBridge();
            var control = new AgentSessionView
            {
                Session = fakeSession,
                HostBridge = hostBridge,
            };
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };
            var raised = new List<AgentSessionView.TurnInlayExternalOpenRequestedEventArgs>();
            control.ExternalOpenRequested += (_, args) => raised.Add(args);

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(6);

            var richOwner = Assert.Single(window.GetVisualDescendants()
                .OfType<SelectableRichProseText>()
                .Where(IsEffectivelyVisible)
                .Where(owner => string.Equals(NormalizeNewlines(ReadSelectableText(owner)), "First\nSecond", StringComparison.Ordinal)));
            var sourceGapHeight = Assert.Single(richOwner.GetSourceGapVisualHeightsForTesting());
            Assert.True(richOwner.Bounds.Height >= richOwner.TextLayout.Height + sourceGapHeight - 1, $"Expected source gap to add compact visual gap height. Bounds={richOwner.Bounds}, TextLayoutHeight={richOwner.TextLayout.Height}, Gap={sourceGapHeight}.");
            var secondLineRect = richOwner.TextLayout.HitTestTextPosition("First\n".Length);
            Assert.True(secondLineRect.Height > 0, $"Expected second line text position to expose a positive rectangle. Rect={secondLineRect}.");
            var blankLocalPoint = new Point(4, secondLineRect.Y + (sourceGapHeight / 2));
            var blankPoint = richOwner.TranslatePoint(blankLocalPoint, window);
            Assert.NotNull(blankPoint);
            Assert.False(richOwner.IsPointOverLink(blankLocalPoint));

            CtrlClick(window, blankPoint!.Value);
            await WaitForLayoutAsync(2);

            Assert.Empty(raised);
            Assert.Equal(0, hostBridge.ExternalOpenRequestCount);
            Assert.False(richOwner.ContextMenu?.IsOpen ?? false);

            window.MouseMove(blankPoint.Value, RawInputModifiers.None);
            window.MouseDown(blankPoint.Value, MouseButton.Right, RawInputModifiers.RightMouseButton);
            await WaitForLayoutAsync(2);
            window.MouseUp(blankPoint.Value, MouseButton.Right, RawInputModifiers.None);
            await WaitForLayoutAsync(2);

            Assert.Empty(raised);
            Assert.Equal(0, hostBridge.ExternalOpenRequestCount);
            Assert.False(richOwner.ContextMenu?.IsOpen ?? false);
            var messageMenu = GetMessageContextMenu(window, "msg-markdown", open: false);
            Assert.False(messageMenu.IsOpen);

            var firstPoint = await GetNativeTextPositionPointAsync(window, richOwner, 0, "First".Length);
            CtrlClick(window, firstPoint);
            await WaitUntilAsync(() => raised.Count == 1 && hostBridge.ExternalOpenRequestCount == 1, TimeSpan.FromSeconds(2));

            Assert.Equal("https://example.com/first", Assert.Single(raised).Request.Target);
            Assert.Equal("https://example.com/first", hostBridge.LastExternalOpenRequest?.Target);

            var secondPoint = GetShiftedTextPositionPoint(window, richOwner, "First\n".Length, "Second".Length, leadingEdge: false, sourceGapRowsBefore: 1);
            CtrlClick(window, secondPoint);
            await WaitUntilAsync(() => raised.Count == 2 && hostBridge.ExternalOpenRequestCount == 2, TimeSpan.FromSeconds(2));
            Assert.Equal("https://example.com/second", raised[^1].Request.Target);
            Assert.Equal("https://example.com/second", hostBridge.LastExternalOpenRequest?.Target);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    [Trait("Risk", "TranscriptRendering")]
    public async Task SourceGapRichTextRightClickRoutesActualTextContextsAndSuppressesBlankRow()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
            fakeSession.UpdateTailMarkdownText("Intro [Docs](https://example.com/docs)\n\nPlain tail");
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

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(6);

            var richOwner = Assert.Single(window.GetVisualDescendants()
                .OfType<SelectableRichProseText>()
                .Where(IsEffectivelyVisible)
                .Where(owner => string.Equals(NormalizeNewlines(ReadSelectableText(owner)), "Intro Docs\nPlain tail", StringComparison.Ordinal)));
            var ownerText = NormalizeNewlines(ReadSelectableText(richOwner))!;
            var messageMenu = GetMessageContextMenu(window, "msg-markdown", open: false);
            Assert.False(messageMenu.IsOpen);

            var sourceGapHeight = Assert.Single(richOwner.GetSourceGapVisualHeightsForTesting());
            var plainStart = ownerText.IndexOf("Plain", StringComparison.Ordinal);
            Assert.True(plainStart >= 0, $"Expected rich text owner to include plain text tail. Text={ownerText}.");
            var plainLineRect = richOwner.TextLayout.HitTestTextPosition(plainStart);
            Assert.True(plainLineRect.Height > 0, $"Expected plain text line position to expose a positive rectangle. Rect={plainLineRect}.");
            var blankLocalPoint = new Point(4, plainLineRect.Y + (sourceGapHeight / 2));
            var blankPoint = richOwner.TranslatePoint(blankLocalPoint, window);
            Assert.NotNull(blankPoint);
            window.MouseMove(blankPoint!.Value, RawInputModifiers.None);
            window.MouseDown(blankPoint.Value, MouseButton.Right, RawInputModifiers.RightMouseButton);
            await WaitForLayoutAsync(2);
            window.MouseUp(blankPoint.Value, MouseButton.Right, RawInputModifiers.None);
            await WaitForLayoutAsync(2);

            Assert.False(messageMenu.IsOpen);
            Assert.False(richOwner.ContextMenu?.IsOpen ?? false);

            var nonLinkPoint = GetShiftedTextPositionPoint(
                window,
                richOwner,
                plainStart,
                "Plain".Length,
                leadingEdge: false,
                sourceGapRowsBefore: 1);
            window.MouseMove(nonLinkPoint, RawInputModifiers.None);
            window.MouseDown(nonLinkPoint, MouseButton.Right, RawInputModifiers.RightMouseButton);
            await WaitForLayoutAsync(2);
            window.MouseUp(nonLinkPoint, MouseButton.Right, RawInputModifiers.None);
            await WaitForLayoutAsync(2);

            Assert.True(messageMenu.IsOpen);
            Assert.Equal(["Copy all"], messageMenu.Items.OfType<MenuItem>().Where(item => item.IsVisible).Select(item => item.Header?.ToString()).ToArray());
            Assert.False(richOwner.ContextMenu?.IsOpen ?? false);
            messageMenu.Close();
            await WaitForLayoutAsync(2);

            var linkPoint = await GetNativeTextPositionPointAsync(
                window,
                richOwner,
                ownerText.IndexOf("Docs", StringComparison.Ordinal),
                "Docs".Length);
            window.MouseMove(linkPoint, RawInputModifiers.None);
            window.MouseDown(linkPoint, MouseButton.Right, RawInputModifiers.RightMouseButton);
            await WaitForLayoutAsync(2);
            window.MouseUp(linkPoint, MouseButton.Right, RawInputModifiers.None);
            await WaitForLayoutAsync(2);

            Assert.False(messageMenu.IsOpen);
            Assert.True(richOwner.ContextMenu?.IsOpen ?? false);
            var linkItems = richOwner.ContextMenu!.Items.OfType<MenuItem>().Select(item => item.Header?.ToString()).ToArray();
            Assert.Contains("Open link", linkItems);
            Assert.Contains("Copy link target", linkItems);
            Assert.Contains("Copy link text", linkItems);
            Assert.DoesNotContain("Copy all", linkItems);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    [Trait("Risk", "TranscriptRendering")]
    public async Task NoSourceVisualGapRightClickRoutesAsOrdinaryMessageAreaAndNotLinkMenu()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
            fakeSession.UpdateTailMarkdownText("Intro [Docs](https://example.com/docs)\n## Section");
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

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(6);

            var richOwner = Assert.Single(window.GetVisualDescendants()
                .OfType<SelectableRichProseText>()
                .Where(IsEffectivelyVisible)
                .Where(owner => string.Equals(NormalizeNewlines(ReadSelectableText(owner)), "Intro Docs\nSection", StringComparison.Ordinal)));
            Assert.Empty(richOwner.GetSourceGapVisualHeightsForTesting());
            var gapHeight = Assert.Single(richOwner.GetVisualGapHeightsForTesting());
            var ownerText = NormalizeNewlines(ReadSelectableText(richOwner))!;
            var sectionStart = ownerText.IndexOf("Section", StringComparison.Ordinal);
            var sectionNativeRect = richOwner.TextLayout.HitTestTextPosition(sectionStart);
            Assert.True(sectionNativeRect.Height > 0, $"Expected Section text position to expose a positive rectangle. Rect={sectionNativeRect}.");
            var gapLocalPoint = new Point(4, sectionNativeRect.Y + (gapHeight / 2));
            var gapPoint = richOwner.TranslatePoint(gapLocalPoint, window);
            Assert.NotNull(gapPoint);
            Assert.False(richOwner.IsPointOverLink(gapLocalPoint));
            Assert.False(richOwner.IsPointOverSourceGap(gapLocalPoint));

            var messageMenu = GetMessageContextMenu(window, "msg-markdown", open: false);
            window.MouseMove(gapPoint!.Value, RawInputModifiers.None);
            window.MouseDown(gapPoint.Value, MouseButton.Right, RawInputModifiers.RightMouseButton);
            await WaitForLayoutAsync(2);
            window.MouseUp(gapPoint.Value, MouseButton.Right, RawInputModifiers.None);
            await WaitForLayoutAsync(2);

            Assert.True(messageMenu.IsOpen);
            Assert.Equal(["Copy all"], messageMenu.Items.OfType<MenuItem>().Where(item => item.IsVisible).Select(item => item.Header?.ToString()).ToArray());
            Assert.False(richOwner.ContextMenu?.IsOpen ?? false);
            messageMenu.Close();
            await WaitForLayoutAsync(2);

            var linkPoint = await GetNativeTextPositionPointAsync(
                window,
                richOwner,
                ownerText.IndexOf("Docs", StringComparison.Ordinal),
                "Docs".Length);
            window.MouseMove(linkPoint, RawInputModifiers.None);
            window.MouseDown(linkPoint, MouseButton.Right, RawInputModifiers.RightMouseButton);
            await WaitForLayoutAsync(2);
            window.MouseUp(linkPoint, MouseButton.Right, RawInputModifiers.None);
            await WaitForLayoutAsync(2);

            Assert.False(messageMenu.IsOpen);
            Assert.True(richOwner.ContextMenu?.IsOpen ?? false);
            var linkItems = richOwner.ContextMenu!.Items.OfType<MenuItem>().Select(item => item.Header?.ToString()).ToArray();
            Assert.Contains("Open link", linkItems);
            Assert.Contains("Copy link target", linkItems);
            Assert.Contains("Copy link text", linkItems);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ExternalOpenWithoutHostRouteUsesDefaultOpen()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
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
            var defaultOpens = CaptureDefaultExternalOpens(control);

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            await Assert.IsType<AgentSessionViewViewModel>(control.DataContext).DrainRenderOperationsAsync();
            await WaitForLayoutAsync(2);
            var message = Assert.Single(ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages"));
            var openButton = new Button { CommandParameter = ReadProperty<object>(message, "PrimaryExternalTarget") };
            InvokeNonPublicHandler(control, "OnOpenExternalClick", openButton, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);

            var defaultOpen = Assert.Single(defaultOpens);
            Assert.Equal(TurnInlayExternalOpenKind.Url, defaultOpen.Kind);
            Assert.Equal("https://example.com/docs", defaultOpen.Target);
            Assert.Equal("msg-markdown", defaultOpen.MessageId);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    public async Task RichMarkdownFileLinkFollowsSessionMovesWithoutChangingPaneWorkspace()
    {
        await _session.Dispatch(async () =>
        {
            var root = Path.Combine(Path.GetTempPath(), "file-link-root");
            var first = Path.Combine(Path.GetTempPath(), "file-link-worktree-one");
            var second = Path.Combine(Path.GetTempPath(), "file-link-worktree-two");
            var fakeSession = FakeSession.CreateMarkdownMessage();
            const string target = "Docs/Human/Authoring Playbook.md:1";
            fakeSession.UpdateTailMarkdownText($"Open [playbook](<{target}>) in this session.");
            var configuration = new TurnInlayRuntimeConfiguration { WorkspacePath = root };
            var control = new AgentSessionView { RuntimeConfiguration = configuration };
            BindOwnedSession(control, fakeSession);
            var window = new Window { Width = 900, Height = 700, Content = control };
            var defaultOpens = CaptureDefaultExternalOpens(control);
            try
            {
                window.Show();
                await WaitForLayoutAsync(4);
                await Assert.IsType<AgentSessionViewViewModel>(control.DataContext).DrainRenderOperationsAsync();
                await WaitForLayoutAsync(2);
                var richOwner = Assert.Single(window.GetVisualDescendants().OfType<SelectableRichProseText>()
                    .Where(block => IsEffectivelyVisible(block)
                        && ReadSelectableText(block)?.Contains("playbook", StringComparison.Ordinal) == true));
                var text = ReadSelectableText(richOwner)!;
                var point = await GetNativeTextPositionPointAsync(window, richOwner, text.IndexOf("playbook", StringComparison.Ordinal), "playbook".Length);
                foreach (var directory in new[] { root, first, root, second })
                {
                    fakeSession.ExecutionDirectory = directory;
                    var count = defaultOpens.Count;
                    CtrlClick(window, point);
                    await WaitUntilAsync(() => defaultOpens.Count == count + 1, TimeSpan.FromSeconds(2));
                    var opened = defaultOpens[^1];
                    Assert.Equal(Path.Combine(directory, "Docs", "Human", "Authoring Playbook.md"), opened.Target);
                    Assert.Equal(directory, opened.ExecutionDirectory);
                    Assert.Equal(target, opened.DisplayContext);
                    Assert.Equal(fakeSession.SessionId, opened.SessionId);
                    Assert.Equal(root, control.WorkspacePath);
                    Assert.Same(configuration, control.RuntimeConfiguration);
                }
            }
            finally
            {
                window.Close();
                await control.ResetAsync();
            }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    public async Task RichMarkdownFileLinkWithLineSuffixDefaultOpenResolvesWorkspacePath()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
            const string target = "Assets/Scripts/GameObjectBridge/OrbitalMissionRuntimeBridge.Presentation.cs:552";
            fakeSession.UpdateTailMarkdownText($"Open [bridge]({target}) through the rich owner.");
            var control = new AgentSessionView
            {
                Session = fakeSession,
                WorkspacePath = "/workspace/repo",
            };
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };
            var defaultOpens = CaptureDefaultExternalOpens(control);

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(6);

            var richOwner = Assert.Single(window.GetVisualDescendants()
                .OfType<SelectableRichProseText>()
                .Where(block => IsEffectivelyVisible(block)
                    && NormalizeNewlines(ReadSelectableText(block))?.Contains("bridge", StringComparison.Ordinal) == true));
            var ownerText = NormalizeNewlines(ReadSelectableText(richOwner))!;
            var linkPoint = await GetNativeTextPositionPointAsync(window, richOwner, ownerText.IndexOf("bridge", StringComparison.Ordinal), "bridge".Length);

            CtrlClick(window, linkPoint);
            await WaitUntilAsync(() => defaultOpens.Count == 1, TimeSpan.FromSeconds(2));

            var defaultOpen = Assert.Single(defaultOpens);
            Assert.Equal(TurnInlayExternalOpenKind.File, defaultOpen.Kind);
            Assert.Equal("/workspace/repo/Assets/Scripts/GameObjectBridge/OrbitalMissionRuntimeBridge.Presentation.cs", defaultOpen.Target);
            Assert.Equal(target, defaultOpen.DisplayContext);
            Assert.Equal("MarkdownLink", defaultOpen.SourceSurface);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [Trait("Risk", "ControlRichSurface")]
    [InlineData("C:\\Users\\operator\\source\\repos\\chat\\AGENTS.md#L3", null, "C:\\Users\\operator\\source\\repos\\chat\\AGENTS.md")]
    [InlineData("C:\\Users\\operator\\source\\repos\\chat\\AGENTS.md#L3C4", null, "C:\\Users\\operator\\source\\repos\\chat\\AGENTS.md")]
    [InlineData("docs/AGENTS.md#L3-L10", "/workspace/repo", "/workspace/repo/docs/AGENTS.md")]
    [InlineData("file:///tmp/AGENTS.md#L3", null, "file:///tmp/AGENTS.md")]
    [InlineData("https://example.test/AGENTS.md#L3", null, "https://example.test/AGENTS.md#L3")]
    public void DefaultFileOpenNormalizationHandlesOnlySafeLocalLineFragments(string target, string? workspacePath, string expectedTarget)
    {
        var request = new TurnInlayExternalOpenRequest(TurnInlayExternalOpenKind.File, target, target)
        {
            SourceSurface = "MarkdownLink",
            DisplayContext = target,
        };

        var defaultOpenRequest = TurnInlayDefaultExternalOpenLauncher.CreateDefaultOpenRequest(request, workspacePath);

        Assert.Equal(expectedTarget, defaultOpenRequest.Target);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    public async Task WindowsMarkdownFileLinkWithLineFragmentDefaultOpenUsesFilePathOnly()
    {
        await _session.Dispatch(async () =>
        {
            const string target = "C:\\Users\\operator\\source\\repos\\chat\\AGENTS.md#L3";
            var request = new TurnInlayExternalOpenRequest(TurnInlayExternalOpenKind.File, target, "AGENTS.md line 3")
            {
                SourceSurface = "MarkdownLink",
                DisplayContext = target,
            };
            var control = new AgentSessionView();
            var defaultOpens = CaptureDefaultExternalOpens(control);

            await InvokeNonPublicTaskHandlerAsync(control, "OpenExternalRequestAsync", request, "msg-windows-file-fragment");

            var defaultOpen = Assert.Single(defaultOpens);
            Assert.Equal(TurnInlayExternalOpenKind.File, defaultOpen.Kind);
            Assert.Equal("C:\\Users\\operator\\source\\repos\\chat\\AGENTS.md", defaultOpen.Target);
            Assert.Equal(target, defaultOpen.DisplayContext);
            Assert.Equal("MarkdownLink", defaultOpen.SourceSurface);

            await control.ResetAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DefaultFileOpenUsesOnlyCurrentlyBoundSessionDirectory()
    {
        await _session.Dispatch(async () =>
        {
            var root = Path.Combine(Path.GetTempPath(), "file-link-root");
            var first = FakeSession.CreateReady("first-session");
            first.ExecutionDirectory = Path.Combine(Path.GetTempPath(), "first-worktree");
            var second = FakeSession.CreateReady("second-session");
            var secondDirectory = Path.Combine(Path.GetTempPath(), "second-worktree");
            second.ExecutionDirectory = secondDirectory;
            var control = new AgentSessionView
            {
                RuntimeConfiguration = new() { WorkspacePath = root },
                Session = first,
            };
            var opens = CaptureDefaultExternalOpens(control);
            var request = new TurnInlayExternalOpenRequest(TurnInlayExternalOpenKind.File, "./guide.md:2") { SourceSurface = "MarkdownLink" };
            try
            {
                await InvokeNonPublicTaskHandlerAsync(control, "OpenExternalRequestAsync", request, null);
                await control.ResetAsync();
                await InvokeNonPublicTaskHandlerAsync(control, "OpenExternalRequestAsync", request, null);
                control.Session = second;
                await InvokeNonPublicTaskHandlerAsync(control, "OpenExternalRequestAsync", request, null);
                second.ExecutionDirectory = null;
                await InvokeNonPublicTaskHandlerAsync(control, "OpenExternalRequestAsync", request, null);
                Assert.Equal(new[] { first.ExecutionDirectory, root, secondDirectory, root },
                    opens.Select(open => open.ExecutionDirectory));
                Assert.All(opens, open => Assert.Equal(Path.Combine(open.ExecutionDirectory!, "guide.md"), open.Target));
                Assert.Equal(new string?[] { first.SessionId, null, second.SessionId, second.SessionId }, opens.Select(open => open.SessionId));
            }
            finally
            {
                await control.ResetAsync();
                await first.DisposeAsync();
                await second.DisposeAsync();
            }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HostOpenRoutesReceiveRawMarkdownFileLineSuffixAndSuppressDefaultOpen()
    {
        await _session.Dispatch(async () =>
        {
            const string target = "Assets/Scripts/GameObjectBridge/OrbitalMissionRuntimeBridge.Presentation.cs:552:17";
            var request = new TurnInlayExternalOpenRequest(TurnInlayExternalOpenKind.File, target, "bridge")
            {
                SourceSurface = "MarkdownLink",
                DisplayContext = target,
            };

            var eventSession = FakeSession.CreateReady();
            eventSession.ExecutionDirectory = "/workspace/worktree";
            var eventControl = new AgentSessionView { WorkspacePath = "/workspace/repo", Session = eventSession };
            eventControl.MessageInvoked += (_, _) => eventSession.ExecutionDirectory = "/workspace/later-move";
            var eventDefaultOpens = CaptureDefaultExternalOpens(eventControl);
            var eventRequests = new List<TurnInlayExternalOpenRequest>();
            eventControl.ExternalOpenRequested += (_, args) => eventRequests.Add(args.Request);
            await InvokeNonPublicTaskHandlerAsync(eventControl, "OpenExternalRequestAsync", request, "msg-event");

            Assert.Equal(target, Assert.Single(eventRequests).Target);
            Assert.Equal("/workspace/worktree", eventRequests[0].ExecutionDirectory);
            Assert.Empty(eventDefaultOpens);

            var hostBridge = new CountingPendingHostBridge();
            var hostSession = FakeSession.CreateReady();
            hostSession.ExecutionDirectory = "/workspace/worktree";
            var hostControl = new AgentSessionView
            {
                WorkspacePath = "/workspace/repo",
                Session = hostSession,
                HostBridge = hostBridge,
            };
            hostControl.MessageInvoked += (_, _) => hostSession.ExecutionDirectory = "/workspace/later-move";
            var hostDefaultOpens = CaptureDefaultExternalOpens(hostControl);
            await InvokeNonPublicTaskHandlerAsync(hostControl, "OpenExternalRequestAsync", request, "msg-host");

            Assert.Equal(1, hostBridge.ExternalOpenRequestCount);
            Assert.Equal(target, hostBridge.LastExternalOpenRequest?.Target);
            Assert.Equal("/workspace/worktree", hostBridge.LastExternalOpenRequest?.ExecutionDirectory);
            Assert.Empty(hostDefaultOpens);

            await eventControl.ResetAsync();
            await hostControl.ResetAsync();
            await eventSession.DisposeAsync();
            await hostSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ExternalOpenEventSubscriberSuppressesDefaultOpenWithoutHostBridge()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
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
            AgentSessionView.TurnInlayExternalOpenRequestedEventArgs? raised = null;
            var defaultOpens = CaptureDefaultExternalOpens(control);

            control.ExternalOpenRequested += (_, args) => raised = args;

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            await Assert.IsType<AgentSessionViewViewModel>(control.DataContext).DrainRenderOperationsAsync();
            await WaitForLayoutAsync(2);
            var message = Assert.Single(ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages"));
            var openButton = new Button { CommandParameter = ReadProperty<object>(message, "PrimaryExternalTarget") };
            InvokeNonPublicHandler(control, "OnOpenExternalClick", openButton, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);

            Assert.NotNull(raised);
            Assert.False(raised!.HandledByHostBridge);
            Assert.Equal("https://example.com/docs", raised.Request.Target);
            Assert.Empty(defaultOpens);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData("http://example.com", TurnInlayExternalOpenKind.Url)]
    [InlineData("https://example.com", TurnInlayExternalOpenKind.Url)]
    [InlineData("httpx://example.com", TurnInlayExternalOpenKind.File)]
    public void RawExternalOpenClassificationOnlyTreatsHttpAndHttpsAsUrls(string target, TurnInlayExternalOpenKind expectedKind)
    {
        var request = CreateExternalRequestForTest(target);

        Assert.Equal(expectedKind, request.Kind);
        Assert.Equal("RawTarget", request.SourceSurface);
    }

    [Fact]
    public async Task FileAndToolExternalOpenRequestsCarrySourceContext()
    {
        await _session.Dispatch(async () =>
        {
            var filePart = new TurnInlayFileMessagePart("", "text/markdown", "README.md")
            {
                RetainedFile = new(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("retained fixture")), "text/markdown", "README.md"),
            };
            var toolPart = new TurnInlayToolMessagePart("call-open", "bash", TurnInlayToolStatus.Running, "Open output", "Found file", null)
            {
                Details = new Dictionary<string, string> { ["path"] = "C:/repo/src/App.cs" },
            };
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages =
            [
                fakeSession.Messages[0] with { Parts = [filePart, toolPart], AvailableActions = TurnInlayMessageActionAvailability.Copy },
            ];
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var requests = new List<TurnInlayExternalOpenRequest>();
            var defaultOpens = CaptureDefaultExternalOpens(control);
            control.ExternalOpenRequested += (_, args) => requests.Add(args.Request);

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);
            var toolToggle = FindToolDetailToggle(window, "bash");
            Assert.NotNull(toolToggle);
            toolToggle!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);
            foreach (var button in window.GetVisualDescendants().OfType<Button>().Where(button => button.IsVisible && (button.Name == "FilePartBlock" || Equals(button.Content, "path"))).ToArray())
            {
                button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                await WaitForLayoutAsync(4);
            }

            await WaitUntilAsync(() => requests.Any(request => request.IsHostLocalRetainedCopy), TimeSpan.FromSeconds(2));
            var copy = Assert.Single(requests, request => request.SourceSurface == "FilePart" && request.MessageId == "msg-rich" && request.DisplayContext == "README.md");
            Assert.True(copy.IsHostLocalRetainedCopy);
            Assert.Equal("retained fixture", await File.ReadAllTextAsync(copy.Target));
            await File.WriteAllTextAsync(copy.Target, "edited independent copy");
            var fileButton = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "FilePartBlock" && button.IsEffectivelyVisible);
            fileButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => requests.Count(request => request.IsHostLocalRetainedCopy) == 2, TimeSpan.FromSeconds(2));
            var reopened = requests.Last(request => request.IsHostLocalRetainedCopy);
            Assert.NotEqual(copy.Target, reopened.Target);
            Assert.Equal("retained fixture", await File.ReadAllTextAsync(reopened.Target));
            Assert.Contains(requests, request => request.SourceSurface == "ToolDetail" && request.ToolCallId == "call-open" && request.MessageId == "msg-rich");
            Assert.Empty(defaultOpens);

            window.Close();
            await control.ResetAsync();
            Assert.True(File.Exists(copy.Target));
            Assert.True(File.Exists(reopened.Target));
            Directory.Delete(Path.GetDirectoryName(copy.Target)!, recursive: true);
            Directory.Delete(Path.GetDirectoryName(reopened.Target)!, recursive: true);
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(TurnInlayExternalOpenKind.Url, "http://example.com", "MarkdownLink", true)]
    [InlineData(TurnInlayExternalOpenKind.Url, "https://example.com", "MarkdownLink", true)]
    [InlineData(TurnInlayExternalOpenKind.Url, "file:///tmp/readme.md", "MarkdownLink", false)]
    [InlineData(TurnInlayExternalOpenKind.Url, "javascript:alert(1)", "MarkdownLink", false)]
    [InlineData(TurnInlayExternalOpenKind.File, "file:///tmp/readme.md", "FilePart", true)]
    [InlineData(TurnInlayExternalOpenKind.File, "C:/repo/README.md", "FilePart", true)]
    [InlineData(TurnInlayExternalOpenKind.File, "README.md", "FilePart", true)]
    [InlineData(TurnInlayExternalOpenKind.File, "src/App.cs", "ToolDetail", true)]
    [InlineData(TurnInlayExternalOpenKind.File, "README.md", "RawTarget", false)]
    [InlineData(TurnInlayExternalOpenKind.File, "README.md", null, false)]
    [InlineData(TurnInlayExternalOpenKind.File, "httpx://example.com", "ToolDetail", false)]
    [InlineData(TurnInlayExternalOpenKind.File, "data:text/plain,unsafe", "MarkdownLink", false)]
    [InlineData(TurnInlayExternalOpenKind.File, "<unsafe>", "MarkdownLink", false)]
    public void DefaultExternalOpenGuardAllowsOnlyAcceptedTargets(TurnInlayExternalOpenKind kind, string target, string? sourceSurface, bool expected)
    {
        var request = new TurnInlayExternalOpenRequest(kind, target, target)
        {
            SourceSurface = sourceSurface,
        };

        Assert.Equal(expected, TurnInlayDefaultExternalOpenLauncher.CanOpenByDefault(request));
    }

    [Fact]
    public async Task ManagedWslFileExternalOpenDoesNotUseDefaultHostShellButUrlsRemainDefaultOpenable()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady();
            session.ExecutionDirectory = "/home/user/worktree";
            var control = new AgentSessionView
            {
                Session = session,
                RuntimeConfiguration = new TurnInlayRuntimeConfiguration
                {
                    WorkspacePath = "/home/user/repo",
                    AcquisitionKind = TurnInlayRuntimeAcquisitionKind.ManagedWsl,
                    ExecutionTarget = new TurnInlayRuntimeExecutionTarget(TurnInlayRuntimeTargetKind.WslDistro, "Ubuntu", "/home/user/repo"),
                },
            };
            var defaultOpens = CaptureDefaultExternalOpens(control);
            var linuxFileRequest = new TurnInlayExternalOpenRequest(TurnInlayExternalOpenKind.File, "/home/user/repo/README.md", "README.md")
            {
                SourceSurface = "FilePart",
            };
            var mountedWindowsFileRequest = new TurnInlayExternalOpenRequest(TurnInlayExternalOpenKind.File, "/mnt/c/source/repo/README.md", "README.md")
            {
                SourceSurface = "ToolDetail",
            };
            var urlRequest = new TurnInlayExternalOpenRequest(TurnInlayExternalOpenKind.Url, "https://example.com/docs", "Docs")
            {
                SourceSurface = "MarkdownLink",
            };

            await InvokeNonPublicTaskHandlerAsync(control, "OpenExternalRequestAsync", linuxFileRequest, null);
            await InvokeNonPublicTaskHandlerAsync(control, "OpenExternalRequestAsync", linuxFileRequest with { Target = "./README.md:1" }, null);
            await InvokeNonPublicTaskHandlerAsync(control, "OpenExternalRequestAsync", mountedWindowsFileRequest, null);
            await InvokeNonPublicTaskHandlerAsync(control, "OpenExternalRequestAsync", urlRequest, null);

            var defaultOpen = Assert.Single(defaultOpens);
            Assert.Equal(TurnInlayExternalOpenKind.Url, defaultOpen.Kind);
            Assert.Equal("https://example.com/docs", defaultOpen.Target);
            await control.ResetAsync();
            await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task UnsafeDefaultExternalOpenRequestDoesNotInvokeDefaultOpen()
    {
        await _session.Dispatch(async () =>
        {
            var control = new AgentSessionView();
            var defaultOpens = CaptureDefaultExternalOpens(control);
            var request = new TurnInlayExternalOpenRequest(TurnInlayExternalOpenKind.File, "javascript:alert(1)", "unsafe")
            {
                SourceSurface = "RawTarget",
                DisplayContext = "javascript:alert(1)",
            };

            await InvokeNonPublicTaskHandlerAsync(control, "OpenExternalRequestAsync", request, null);

            Assert.Empty(defaultOpens);
            await control.ResetAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MarkdownAndMessageRenderCachesRemainBounded()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongMarkdownTranscript(320);
            var viewModel = new AgentSessionViewViewModel();
            await using var lifetime = new AgentSessionViewPresentationLifetime(fakeSession, Dispatcher.CurrentDispatcher);
            viewModel.StreamingMarkdownRenderAvailable += (_, args) => args.Complete(viewModel.ApplyStreamingMarkdownRenderAvailable(args));
            try
            {
                viewModel.SyncFromSession(
                    fakeSession,
                    AgentSessionViewSyncScope.All,
                    true,
                    lifetime,
                    fakeSession.CaptureTranscriptInput(),
                    Array.Empty<TurnInlaySessionBoundTask>(),
                    TurnInlayFeatureToggles.Default,
                    diagnosticsEnabled: false,
                    allowUserInput: true,
                    allowMutationAffordances: true,
                    allowMonitorChildSessionApprovalActions: false,
                    fixedHeaderTitle: null);
                await viewModel.DrainRenderOperationsAsync();
                await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
                var messageCache = ReadPrivateDictionaryCount(viewModel, "_messageRenderCache");
                var markdownCache = ReadPrivateDictionaryCount(viewModel, "_markdownRenderCache");

                Assert.InRange(messageCache, 0, 256);
                Assert.Equal(128, markdownCache);
            }
            finally
            {
                await viewModel.DetachAndRetireAllRenderStatesAsync();
                await fakeSession.DisposeAsync();
            }
            return true;
        }, CancellationToken.None);
    }
}
