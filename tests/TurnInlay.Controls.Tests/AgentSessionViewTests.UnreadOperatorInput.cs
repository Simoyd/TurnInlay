using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using TurnInlay.Core;

namespace TurnInlay.Controls.Tests;

public sealed partial class AgentSessionViewTests
{
    [Theory]
    [InlineData(TurnInlayBackgroundActivityKind.Shell, false, false)]
    [InlineData(TurnInlayBackgroundActivityKind.Subagent, false, false)]
    [InlineData(TurnInlayBackgroundActivityKind.Image, false, false)]
    [InlineData(TurnInlayBackgroundActivityKind.Shell, true, false)]
    [InlineData(TurnInlayBackgroundActivityKind.Subagent, true, false)]
    [InlineData(TurnInlayBackgroundActivityKind.Image, true, false)]
    [InlineData(TurnInlayBackgroundActivityKind.Shell, true, true)]
    public async Task IdleCompletionWaitsForBackgroundResultAndFinal(TurnInlayBackgroundActivityKind kind, bool retireBeforeResult, bool summaryFinal)
    {
        await _session.Dispatch(async () =>
        {
            var user = CreateTestMessage("background-user", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("work")]);
            var interim = CreateCompletedAssistantMessage("background-interim", "Waiting for background work");
            var final = summaryFinal ? CreateCompletedSummaryMessage("background-final", "Terminal summary")
                : CreateCompletedAssistantMessage("background-final", "Actual final answer");
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            var events = new List<bool>();
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            try
            {
                await WaitForLayoutAsync(2);
                var activity = new TurnInlayBackgroundActivity("background-job", kind, "Background work", TurnInlayBackgroundActivityState.Running, null)
                { CompletionMessageId = "background-result" };
                session.BackgroundActivities = [activity];
                session.Messages = [user, interim];
                session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
                await WaitForLayoutAsync(2);
                Assert.False(control.HasUnreadOperatorInput);
                Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);

                // Settlement is not delivery, nor is delivery the parent's final response.
                session.BackgroundActivities = [activity with { State = TurnInlayBackgroundActivityState.Settled, Outcome = TurnInlayBackgroundOutcome.Completed }];
                session.RaiseChanged(TurnInlaySessionChangeKind.ToolActivity);
                await WaitForLayoutAsync(2);
                Assert.False(control.HasUnreadOperatorInput);

                if (retireBeforeResult)
                {
                    // The background HTTP read may see retirement before the parent SSE
                    // lane has reduced the already-admitted result. Never flash the interim.
                    session.BackgroundActivities = [];
                    session.RaiseChanged(TurnInlaySessionChangeKind.ToolActivity);
                    await WaitForLayoutAsync(2);
                    Assert.False(control.HasUnreadOperatorInput);
                }

                var result = CreateTestMessage("background-result", TurnInlayMessageRole.System, [new TurnInlayTextMessagePart("Result")]);
                result = result with { Metadata = result.Metadata with
                {
                    BackgroundResult = new(kind, "Background work", TurnInlayBackgroundOutcome.Completed),
                    PendingInput = new(result.Id, TurnInlayPromptDelivery.Queue, TurnInlayPendingInputStatus.Queued, "synthetic"),
                } };
                session.Messages = [user, interim, result];
                session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
                await WaitForLayoutAsync(2);
                Assert.False(control.HasUnreadOperatorInput);

                result = result with { Metadata = result.Metadata with { PendingInput = null } };
                session.Messages = [user, interim, result];
                session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
                await WaitForLayoutAsync(2);
                Assert.False(control.HasUnreadOperatorInput);
                Assert.Empty(events);

                session.SetStateForTest(TurnInlaySessionState.Running, "Finishing");
                session.Messages = [user, interim, result, final];
                session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
                await WaitForLayoutAsync(2);
                Assert.False(control.HasUnreadOperatorInput);
                session.SetStateForTest(TurnInlaySessionState.Ready, "Ready");
                if (!retireBeforeResult)
                {
                    // Conversely the final may already be reduced while the job snapshot
                    // still contains its settled notification. Do not lose that real final.
                    await WaitForLayoutAsync(2);
                    Assert.False(control.HasUnreadOperatorInput);
                    session.BackgroundActivities = [];
                    session.RaiseChanged(TurnInlaySessionChangeKind.ToolActivity);
                }
                await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
                Assert.True(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
                Assert.Equal([true], events);
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task IdleCompletionDotHidesWhenWorkResumes(bool background)
    {
        await _session.Dispatch(async () =>
        {
            var user = CreateTestMessage("resume-user", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("work")]);
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            try
            {
                await WaitForLayoutAsync(2);
                session.Messages = [user, CreateCompletedAssistantMessage("resume-final", "done")];
                session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
                await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
                if (background)
                {
                    session.BackgroundActivities = [new("late-job", TurnInlayBackgroundActivityKind.Image, "Image", TurnInlayBackgroundActivityState.Running, null)];
                    session.RaiseChanged(TurnInlaySessionChangeKind.ToolActivity);
                }
                else session.SetStateForTest(TurnInlaySessionState.Running, "Working again");
                await WaitForLayoutAsync(2);
                Assert.False(control.HasUnreadOperatorInput);
                Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);

                // Actionable input must still alert the operator while work is pending.
                if (background)
                {
                    session.ReplacePendingApproval("resume-approval");
                    await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
                    await session.RespondToApprovalAsync(new("resume-approval", TurnInlayApprovalReply.Once));
                    await WaitForLayoutAsync(2);
                    Assert.False(control.HasUnreadOperatorInput);
                }
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task IdleCompletionWaitsForEveryBackgroundResult()
    {
        await _session.Dispatch(async () =>
        {
            var user = CreateTestMessage("multi-user", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("work")]);
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            var events = new List<bool>();
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            try
            {
                await WaitForLayoutAsync(2);
                var result = CreateTestMessage("first-result", TurnInlayMessageRole.System, [new TurnInlayTextMessagePart("Result")]);
                result = result with { Metadata = result.Metadata with { BackgroundResult = new(TurnInlayBackgroundActivityKind.Subagent, "Review", TurnInlayBackgroundOutcome.Completed) } };
                session.BackgroundActivities = [new("remaining-job", TurnInlayBackgroundActivityKind.Shell, "Build", TurnInlayBackgroundActivityState.Running, null)
                    { CompletionMessageId = "second-result" }];
                session.Messages = [user, result, CreateCompletedAssistantMessage("first-final", "Review complete; build pending")];
                session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
                await WaitForLayoutAsync(2);
                Assert.False(control.HasUnreadOperatorInput);

                session.BackgroundActivities = [];
                session.RaiseChanged(TurnInlaySessionChangeKind.ToolActivity);
                await WaitForLayoutAsync(2);
                Assert.False(control.HasUnreadOperatorInput);
                Assert.Empty(events);

                session.Messages = [.. session.Messages, result with { Id = "second-result" }, CreateCompletedAssistantMessage("all-final", "All results handled")];
                session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
                await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
                Assert.Equal([true], events);
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task UnreadOperatorInputIgnoresInitialCompletedTranscriptAndIdleState()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady();
            session.Messages =
            [
                CreateTestMessage("user-1", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("hello")]),
                CreateCompletedAssistantMessage("assistant-1", "done"),
            ];
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            var headerDot = control.FindControl<Border>("HeaderStatusDot");
            Assert.NotNull(headerDot);
            Assert.False(control.HasUnreadOperatorInput);
            Assert.False(headerDot!.IsVisible);
            Assert.Equal("Unread operator input", AutomationProperties.GetName(headerDot));

            session.SetStateForTest(TurnInlaySessionState.Ready, "Ready");
            await WaitForLayoutAsync(1);

            Assert.False(control.HasUnreadOperatorInput);
            Assert.False(headerDot.IsVisible);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task NewlyCompletedAssistantTurnSetsUnreadOperatorInputStateEventAndHeaderDot()
    {
        await _session.Dispatch(async () =>
        {
            var user = CreateTestMessage("user-1", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("hello")]);
            var assistant = CreateTestMessage("assistant-1", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("working")]);
            var session = FakeSession.CreateReady();
            session.Messages = [user, assistant];
            session.SetSemanticRows((assistant.Id, TurnInlayTranscriptSemanticRowKind.Ordinary, user.Id));
            var events = new List<bool>();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, CreateCompletedAssistantMessage("assistant-1", "done")];
            session.SetSemanticRows((assistant.Id, TurnInlayTranscriptSemanticRowKind.Final, user.Id));
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            var headerDot = control.FindControl<Border>("HeaderStatusDot");
            var sessionMenu = control.FindControl<Button>("SessionMenuButton");
            Assert.NotNull(headerDot);
            Assert.NotNull(sessionMenu);
            Assert.True(headerDot!.IsVisible);
            Assert.Equal([true], events);
            Assert.Contains("Unread operator input waiting", AutomationProperties.GetHelpText(sessionMenu!) ?? string.Empty, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MonitorInteractionModeClearsUnreadOperatorInputAndSuppressesSameCompletedTurn()
    {
        await _session.Dispatch(async () =>
        {
            var user = CreateTestMessage("user-1", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("hello")]);
            var assistant = CreateCompletedAssistantMessage("assistant-1", "done");
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var events = new List<bool>();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            control.InteractionMode = AgentSessionViewInteractionMode.Monitor;
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
            Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);

            control.InteractionMode = AgentSessionViewInteractionMode.Interactive;
            await WaitForLayoutAsync(1);

            Assert.False(control.HasUnreadOperatorInput);
            Assert.Equal([true, false], events);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DisablingUserInputClearsUnreadOperatorInputAndSuppressesSameCompletedTurn()
    {
        await _session.Dispatch(async () =>
        {
            var user = CreateTestMessage("user-1", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("hello")]);
            var assistant = CreateCompletedAssistantMessage("assistant-1", "done");
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var events = new List<bool>();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            control.AllowUserInput = false;
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
            Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);

            control.AllowUserInput = true;
            await WaitForLayoutAsync(1);

            Assert.False(control.HasUnreadOperatorInput);
            Assert.Equal([true, false], events);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PendingApprovalSetsUnreadOperatorInputAndResolutionClearsImmediately()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady("ses-approval");
            session.ReplacePendingApproval("approval-1");
            var events = new List<bool>();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            control.Session = session;
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.True(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            Assert.Contains("Unread operator input waiting", AutomationProperties.GetHelpText(control.FindControl<Button>("SessionMenuButton")!) ?? string.Empty, StringComparison.Ordinal);

            await session.RespondToApprovalAsync(new TurnInlayApprovalDecision("approval-1", TurnInlayApprovalReply.Once));
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.Equal([true, false], events);
            Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ResolvingReadPendingApprovalWithSimultaneousCompletedTurnSetsUnreadOperatorInput()
    {
        await _session.Dispatch(async () =>
        {
            var user = CreateTestMessage("user-1", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("hello")]);
            var assistant = CreateCompletedAssistantMessage("assistant-1", "done");
            var session = FakeSession.CreateReady("ses-approval-completed-turn");
            session.Messages = [user];
            session.ReplacePendingApproval("approval-1");
            var events = new List<bool>();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            ReadNonPublicField<DispatcherTimer>(control, "_unreadOperatorInputClearTimer").Interval = TimeSpan.FromMilliseconds(80);
            control.Session = session;
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            var approvalOnce = control.FindControl<Button>("ApprovalOnceButton")!;
            approvalOnce.Focus();
            await WaitUntilAsync(() => approvalOnce.IsFocused, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            session.Messages = [user, assistant];
            await session.RespondToApprovalAsync(new TurnInlayApprovalDecision("approval-1", TurnInlayApprovalReply.Once));
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.True(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            Assert.Equal([true, false, true], events);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompletedTurnArrivingWhilePendingInteractionBecomesUnreadOperatorInputAfterResolution(bool useQuestion)
    {
        await _session.Dispatch(async () =>
        {
            var user = CreateTestMessage("user-pending-completion", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("hello")]);
            var assistant = CreateCompletedAssistantMessage("assistant-pending-completion", "done");
            var session = FakeSession.CreateReady("session-pending-completion");
            session.Messages = [user];
            if (useQuestion)
            {
                session.ReplacePendingQuestion("question-pending-completion");
            }
            else
            {
                session.ReplacePendingApproval("approval-pending-completion");
            }

            var events = new List<bool>();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            ReadNonPublicField<DispatcherTimer>(control, "_unreadOperatorInputClearTimer").Interval = TimeSpan.FromMilliseconds(80);
            control.Session = session;
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            session.Messages = [user, assistant];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitForLayoutAsync(2);

            if (useQuestion)
            {
                await session.RejectQuestionAsync("question-pending-completion");
            }
            else
            {
                await session.RespondToApprovalAsync(new TurnInlayApprovalDecision("approval-pending-completion", TurnInlayApprovalReply.Once));
            }

            await WaitUntilAsync(
                () => control.HasUnreadOperatorInput && IsEffectivelyVisible(control.FindControl<TextBox>("ComposerTextBox")!),
                TimeSpan.FromSeconds(2));
            Assert.Equal([true], events);

            var composer = control.FindControl<TextBox>("ComposerTextBox")!;
            composer.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
            Assert.Equal([true, false], events);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CompletedTurnObservedBeforePendingInteractionDoesNotResurrectUnreadOperatorInputAfterResolution()
    {
        await _session.Dispatch(async () =>
        {
            var user = CreateTestMessage("user-completion-first", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("hello")]);
            var assistant = CreateCompletedAssistantMessage("assistant-completion-first", "done");
            var session = FakeSession.CreateReady("session-completion-first");
            session.Messages = [user];
            var events = new List<bool>();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            ReadNonPublicField<DispatcherTimer>(control, "_unreadOperatorInputClearTimer").Interval = TimeSpan.FromMilliseconds(80);
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            session.ReplacePendingApproval("approval-completion-first");
            await WaitUntilAsync(
                () => IsEffectivelyVisible(control.FindControl<Border>("ApprovalCard")!),
                TimeSpan.FromSeconds(2));

            var approvalOnce = control.FindControl<Button>("ApprovalOnceButton")!;
            approvalOnce.Focus();
            await WaitUntilAsync(() => approvalOnce.IsFocused, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            await session.RespondToApprovalAsync(new TurnInlayApprovalDecision("approval-completion-first", TurnInlayApprovalReply.Once));
            await Task.Delay(180);
            await WaitForLayoutAsync(2);

            Assert.False(control.HasUnreadOperatorInput);
            Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            Assert.Equal([true, false], events);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PendingQuestionSetsUnreadOperatorInputAndResolutionClearsImmediately()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady("ses-question");
            session.ReplacePendingQuestion("question-1");
            var events = new List<bool>();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            control.Session = session;
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.True(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);

            await session.RejectQuestionAsync("question-1");
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.Equal([true, false], events);
            Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllowUserInputFalseInteractivePendingApprovalAndQuestionSetUnreadOperatorInput()
    {
        await _session.Dispatch(async () =>
        {
            var approvalSession = FakeSession.CreateWithApproval("ses-approval-allow-false", "approval-allow-false");
            var approvalEvents = new List<bool>();
            var approvalControl = new AgentSessionView
            {
                StartupMode = AgentSessionViewStartupMode.HostManaged,
                AllowUserInput = false,
                InteractionMode = AgentSessionViewInteractionMode.Interactive,
            };
            approvalControl.UnreadOperatorInputStateChanged += (_, args) => approvalEvents.Add(args.HasUnreadOperatorInput);
            ReadNonPublicField<DispatcherTimer>(approvalControl, "_unreadOperatorInputClearTimer").Interval = TimeSpan.FromMilliseconds(80);
            approvalControl.Session = approvalSession;
            var approvalWindow = new Window { Width = 900, Height = 700, Content = approvalControl };

            approvalWindow.Show();
            await WaitForLayoutAsync(2);
            await WaitUntilAsync(() => approvalControl.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.False(IsEffectivelyVisible(approvalControl.FindControl<TextBox>("ComposerTextBox")!));
            Assert.True(IsEffectivelyVisible(approvalControl.FindControl<Border>("ApprovalCard")!));
            Assert.True(approvalControl.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            var approvalOnce = approvalControl.FindControl<Button>("ApprovalOnceButton")!;
            Assert.True(approvalOnce.IsEnabled);
            approvalOnce.Focus();
            await WaitUntilAsync(() => approvalOnce.IsFocused, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => !approvalControl.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
            Assert.False(approvalControl.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            Assert.Equal([true, false], approvalEvents);
            approvalWindow.Close();

            var questionSession = FakeSession.CreateWithQuestion("ses-question-allow-false", "question-allow-false");
            var questionEvents = new List<bool>();
            var questionControl = new AgentSessionView
            {
                StartupMode = AgentSessionViewStartupMode.HostManaged,
                AllowUserInput = false,
                InteractionMode = AgentSessionViewInteractionMode.Interactive,
            };
            questionControl.UnreadOperatorInputStateChanged += (_, args) => questionEvents.Add(args.HasUnreadOperatorInput);
            ReadNonPublicField<DispatcherTimer>(questionControl, "_unreadOperatorInputClearTimer").Interval = TimeSpan.FromMilliseconds(80);
            questionControl.Session = questionSession;
            var questionWindow = new Window { Width = 900, Height = 700, Content = questionControl };

            questionWindow.Show();
            await WaitForLayoutAsync(2);
            await WaitUntilAsync(() => questionControl.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.False(IsEffectivelyVisible(questionControl.FindControl<TextBox>("ComposerTextBox")!));
            Assert.True(IsEffectivelyVisible(questionControl.FindControl<Border>("QuestionCard")!));
            Assert.True(questionControl.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            var questionSubmit = questionControl.FindControl<Button>("QuestionSubmitButton")!;
            Assert.True(questionSubmit.IsEnabled);
            questionSubmit.Focus();
            await WaitUntilAsync(() => questionSubmit.IsFocused, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => !questionControl.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
            Assert.False(questionControl.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            Assert.Equal([true, false], questionEvents);
            questionWindow.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PendingApprovalReadClearSuppressesSameRequestIdAndNewRequestIdRetriggers()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady("ses-approval-read");
            session.ReplacePendingApproval("approval-1");
            var events = new List<bool>();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            ReadNonPublicField<DispatcherTimer>(control, "_unreadOperatorInputClearTimer").Interval = TimeSpan.FromMilliseconds(80);
            control.Session = session;
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            var allowOnce = control.FindControl<Button>("ApprovalOnceButton")!;
            allowOnce.Focus();
            await WaitUntilAsync(() => allowOnce.IsFocused, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            session.ReplacePendingApproval("approval-1");
            await WaitForLayoutAsync(2);
            Assert.False(control.HasUnreadOperatorInput);

            session.ReplacePendingApproval("approval-2");
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.Equal([true, false, true], events);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PendingQuestionReadClearSuppressesSameRequestIdAndNewRequestIdRetriggers()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady("ses-question-read");
            session.ReplacePendingQuestion("question-1");
            var events = new List<bool>();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            ReadNonPublicField<DispatcherTimer>(control, "_unreadOperatorInputClearTimer").Interval = TimeSpan.FromMilliseconds(80);
            control.Session = session;
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            var submit = control.FindControl<Button>("QuestionSubmitButton")!;
            submit.Focus();
            await WaitUntilAsync(() => submit.IsFocused, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            session.ReplacePendingQuestion("question-1");
            await WaitForLayoutAsync(2);
            Assert.False(control.HasUnreadOperatorInput);

            session.ReplacePendingQuestion("question-2");
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.Equal([true, false, true], events);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WaitingForApprovalStateWithoutModeledPendingInputDoesNotSetUnreadOperatorInput()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady("ses-state-alone");
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.SetStateForTest(TurnInlaySessionState.WaitingForApproval, "Waiting for approval");
            await WaitForLayoutAsync(2);

            Assert.False(control.HasUnreadOperatorInput);
            Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MonitorInteractionModeSuppressesPendingApprovalUnreadOperatorInput()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady("ses-monitor-approval");
            var events = new List<bool>();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.ReplacePendingApproval("approval-1");
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            control.InteractionMode = AgentSessionViewInteractionMode.Monitor;
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            control.InteractionMode = AgentSessionViewInteractionMode.Interactive;
            await WaitForLayoutAsync(2);

            Assert.False(control.HasUnreadOperatorInput);
            Assert.Equal([true, false], events);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RoutedPendingApprovalAndQuestionSetUnreadOperatorInputAndClearOnExactResolution()
    {
        await _session.Dispatch(async () =>
        {
            var approvalSession = FakeSession.CreateWithRoutedChildApproval("parent-routed-approval", "child-routed-approval", "routed-approval");
            var approvalEvents = new List<bool>();
            var approvalControl = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged };
            approvalControl.UnreadOperatorInputStateChanged += (_, args) => approvalEvents.Add(args.HasUnreadOperatorInput);
            approvalControl.Session = approvalSession;
            var approvalWindow = new Window { Width = 900, Height = 700, Content = approvalControl };
            approvalWindow.Show();

            await WaitUntilAsync(() => approvalControl.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
            Assert.True(IsEffectivelyVisible(approvalControl.FindControl<Border>("ApprovalCard")!));
            Assert.True(approvalControl.FindControl<Border>("HeaderStatusDot")!.IsVisible);

            await approvalSession.RespondToRoutedApprovalAsync(
                approvalSession.RoutedPendingApproval!,
                new TurnInlayApprovalDecision("routed-approval", TurnInlayApprovalReply.Once));
            await WaitUntilAsync(() => !approvalControl.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
            Assert.Equal([true, false], approvalEvents);
            approvalWindow.Close();

            var questionSession = FakeSession.CreateWithRoutedChildQuestion("parent-routed-question", "child-routed-question", "routed-question");
            var questionEvents = new List<bool>();
            var questionControl = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged };
            questionControl.UnreadOperatorInputStateChanged += (_, args) => questionEvents.Add(args.HasUnreadOperatorInput);
            questionControl.Session = questionSession;
            var questionWindow = new Window { Width = 900, Height = 700, Content = questionControl };
            questionWindow.Show();

            await WaitUntilAsync(() => questionControl.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
            Assert.True(IsEffectivelyVisible(questionControl.FindControl<Border>("QuestionCard")!));

            await questionSession.RejectRoutedQuestionAsync(questionSession.RoutedPendingQuestion!);
            await WaitUntilAsync(() => !questionControl.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
            Assert.Equal([true, false], questionEvents);
            questionWindow.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MonitorChildApprovalOptInSetsUnreadOperatorInputWithoutBroadeningMonitorPendingKinds()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateWithApproval("monitor-child", "direct-approval");
            session.ReplacePendingQuestion("direct-question");
            session.ReplaceRoutedPendingApproval("routed-child", "routed-approval");
            var control = new AgentSessionView
            {
                StartupMode = AgentSessionViewStartupMode.HostManaged,
                InteractionMode = AgentSessionViewInteractionMode.Monitor,
                AllowUserInput = false,
                Session = session,
            };
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await WaitForLayoutAsync(2);

            Assert.False(control.HasUnreadOperatorInput);
            Assert.False(IsEffectivelyVisible(control.FindControl<Border>("ApprovalCard")!));
            Assert.False(IsEffectivelyVisible(control.FindControl<Border>("QuestionCard")!));

            control.AllowMonitorChildSessionApprovalActions = true;
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.True(IsEffectivelyVisible(control.FindControl<Border>("ApprovalCard")!));
            Assert.False(IsEffectivelyVisible(control.FindControl<Border>("QuestionCard")!));

            await session.RespondToApprovalAsync(new TurnInlayApprovalDecision("direct-approval", TurnInlayApprovalReply.Once));
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
            Assert.False(IsEffectivelyVisible(control.FindControl<Border>("ApprovalCard")!));
            Assert.False(IsEffectivelyVisible(control.FindControl<Border>("QuestionCard")!));
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SimultaneousApprovalAndQuestionUnreadOperatorInputUsesExactTypedIdentity()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady("active-session");
            session.ReplacePendingApproval("shared-id", "approval-session");
            session.ReplacePendingQuestion("shared-id", "question-session");
            var events = new List<bool>();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            ReadNonPublicField<DispatcherTimer>(control, "_unreadOperatorInputClearTimer").Interval = TimeSpan.FromMilliseconds(80);
            control.Session = session;
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();

            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
            var approvalOnce = control.FindControl<Button>("ApprovalOnceButton")!;
            approvalOnce.Focus();
            await WaitUntilAsync(() => approvalOnce.IsFocused, TimeSpan.FromSeconds(2));
            await Task.Delay(180);
            await WaitForLayoutAsync(1);

            Assert.True(control.HasUnreadOperatorInput);
            Assert.Equal([true], events);

            await session.RespondToApprovalAsync(new TurnInlayApprovalDecision("shared-id", TurnInlayApprovalReply.Once));
            await WaitForLayoutAsync(2);
            Assert.True(control.HasUnreadOperatorInput);

            var questionSubmit = control.FindControl<Button>("QuestionSubmitButton")!;
            questionSubmit.Focus();
            await WaitUntilAsync(() => questionSubmit.IsFocused, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            session.ReplacePendingQuestion("shared-id", "different-question-session");
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
            Assert.Equal([true, false, true], events);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RoutedUnreadOperatorInputPrecedencePreservesReadAndNeverExposedIdentityState()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateWithRoutedChildApproval("parent-precedence", "child-precedence", "routed-read");
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            ReadNonPublicField<DispatcherTimer>(control, "_unreadOperatorInputClearTimer").Interval = TimeSpan.FromMilliseconds(80);
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            var approvalOnce = control.FindControl<Button>("ApprovalOnceButton")!;
            approvalOnce.Focus();
            await WaitUntilAsync(() => approvalOnce.IsFocused, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            session.ReplacePendingQuestion("direct-question");
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
            await session.RejectQuestionAsync("direct-question");
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
            Assert.True(IsEffectivelyVisible(control.FindControl<Border>("ApprovalCard")!));

            session.ReplaceRoutedPendingQuestion("child-precedence", "routed-never-exposed");
            session.ReplacePendingApproval("direct-approval");
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
            await session.RespondToApprovalAsync(new TurnInlayApprovalDecision("direct-approval", TurnInlayApprovalReply.Once));
            await WaitUntilAsync(
                () => IsEffectivelyVisible(control.FindControl<Border>("ApprovalCard")!)
                    && IsEffectivelyVisible(control.FindControl<Border>("QuestionCard")!),
                TimeSpan.FromSeconds(2));

            Assert.True(control.HasUnreadOperatorInput);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task UnreadOperatorInputModeAndMonitorOptInTransitionsDoNotResurrectObservedIdentity()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateWithApproval("transition-session", "approval-1");
            var events = new List<bool>();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            control.Session = session;
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            control.InteractionMode = AgentSessionViewInteractionMode.Monitor;
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
            control.AllowMonitorChildSessionApprovalActions = true;
            await WaitForLayoutAsync(2);
            Assert.False(control.HasUnreadOperatorInput);

            session.ReplacePendingApproval("approval-2");
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
            control.AllowMonitorChildSessionApprovalActions = false;
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
            control.AllowMonitorChildSessionApprovalActions = true;
            await WaitForLayoutAsync(2);
            Assert.False(control.HasUnreadOperatorInput);

            session.ReplacePendingApproval("approval-3");
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
            Assert.Equal([true, false, true, false, true], events);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task UnreadOperatorInputReplacementDetachAndResetCancelStaleDwell()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateWithApproval("stale-dwell-session", "approval-1");
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            ReadNonPublicField<DispatcherTimer>(control, "_unreadOperatorInputClearTimer").Interval = TimeSpan.FromMilliseconds(120);
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            var approvalOnce = control.FindControl<Button>("ApprovalOnceButton")!;
            approvalOnce.Focus();
            await WaitUntilAsync(() => approvalOnce.IsFocused, TimeSpan.FromSeconds(2));
            await Task.Delay(80);
            session.ReplacePendingApproval("approval-2");
            await Task.Delay(80);
            Assert.True(control.HasUnreadOperatorInput);
            window.Content = null;
            await Task.Delay(180);

            Assert.True(control.HasUnreadOperatorInput);
            await control.ResetAsync();
            Assert.False(control.HasUnreadOperatorInput);
            await Task.Delay(180);
            Assert.False(control.HasUnreadOperatorInput);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DuplicateParentChildUnreadOperatorInputAcknowledgementStaysControlLocal()
    {
        await _session.Dispatch(async () =>
        {
            var parentSession = FakeSession.CreateWithRoutedChildApproval("duplicate-parent", "duplicate-child", "duplicate-approval");
            var childSession = FakeSession.CreateWithApproval("duplicate-child", "duplicate-approval");
            var parentControl = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = parentSession };
            var childControl = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = childSession };
            ReadNonPublicField<DispatcherTimer>(parentControl, "_unreadOperatorInputClearTimer").Interval = TimeSpan.FromMilliseconds(80);
            ReadNonPublicField<DispatcherTimer>(childControl, "_unreadOperatorInputClearTimer").Interval = TimeSpan.FromMilliseconds(80);
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = new Grid
                {
                    RowDefinitions = new RowDefinitions("*,*"),
                    Children =
                    {
                        parentControl,
                        childControl,
                    },
                },
            };
            Grid.SetRow(childControl, 1);
            window.Show();
            await WaitUntilAsync(() => parentControl.HasUnreadOperatorInput && childControl.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            var parentApprovalOnce = parentControl.FindControl<Button>("ApprovalOnceButton")!;
            parentApprovalOnce.Focus();
            await WaitUntilAsync(() => parentApprovalOnce.IsFocused, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => !parentControl.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.True(childControl.HasUnreadOperatorInput);

            await parentSession.RespondToRoutedApprovalAsync(
                parentSession.RoutedPendingApproval!,
                new TurnInlayApprovalDecision("duplicate-approval", TurnInlayApprovalReply.Once));
            await childSession.RespondToApprovalAsync(new TurnInlayApprovalDecision("duplicate-approval", TurnInlayApprovalReply.Once));
            await WaitUntilAsync(() => !parentControl.HasUnreadOperatorInput && !childControl.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SemanticFinalRowSetsUnreadWithoutTerminalFinishMetadata()
    {
        await _session.Dispatch(async () =>
        {
            var user = CreateTestMessage("user-1", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("build")]);
            var assistant = CreateTestMessage("assistant-1", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("done")]);
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.SetSemanticRows((assistant.Id, TurnInlayTranscriptSemanticRowKind.Final, user.Id));
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.True(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AutoCompactionReplacementUsesOrdinaryFinalForUnreadAndSuppressesRestoredBaseline()
    {
        await _session.Dispatch(async () =>
        {
            var working = CreateTestMessage("assistant-working", TurnInlayMessageRole.Assistant, [new TurnInlayTextMessagePart("working")]);
            var final = CreateCompletedAssistantMessage("assistant-final", "done");
            var summary = CreateCompletedSummaryMessage("assistant-summary", "summary");
            var marker = CreateTestMessage(
                "automatic-compaction-marker",
                TurnInlayMessageRole.User,
                [new TurnInlayCompactionMessagePart(true, true)]);
            var session = FakeSession.CreateReady();
            session.Messages = [working];
            session.SetSemanticRows((working.Id, TurnInlayTranscriptSemanticRowKind.Ordinary, "archived-user"));
            var events = new List<bool>();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.SetStateForTest(TurnInlaySessionState.Running, "Compacting context");
            session.Messages = [marker, summary];
            session.SetSemanticRows(
                (marker.Id, TurnInlayTranscriptSemanticRowKind.Ordinary, null),
                (summary.Id, TurnInlayTranscriptSemanticRowKind.Final, marker.Id));
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitForLayoutAsync(2);
            Assert.False(control.HasUnreadOperatorInput);

            session.Messages = [marker, summary, final];
            session.SetSemanticRows(
                (marker.Id, TurnInlayTranscriptSemanticRowKind.Ordinary, null),
                (summary.Id, TurnInlayTranscriptSemanticRowKind.Final, marker.Id),
                (final.Id, TurnInlayTranscriptSemanticRowKind.Final, "archived-user"));
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitForLayoutAsync(2);
            Assert.False(control.HasUnreadOperatorInput);

            session.SetStateForTest(TurnInlaySessionState.Ready, "Ready");
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.True(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            Assert.Equal([true], events);
            window.Close();

            var restoredEvents = new List<bool>();
            var restoredControl = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            restoredControl.UnreadOperatorInputStateChanged += (_, args) => restoredEvents.Add(args.HasUnreadOperatorInput);
            var restoredWindow = new Window { Width = 900, Height = 700, Content = restoredControl };
            restoredWindow.Show();
            await WaitForLayoutAsync(2);

            Assert.False(restoredControl.HasUnreadOperatorInput);
            Assert.False(restoredControl.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            Assert.Empty(restoredEvents);
            restoredWindow.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ManualCompactionSummarySetsUnreadOperatorInputOnlyWhenReady()
    {
        await _session.Dispatch(async () =>
        {
            var priorFinal = CreateCompletedAssistantMessage("assistant-prior-final", "prior done");
            var session = FakeSession.CreateReady();
            session.Messages = [priorFinal];
            session.SetSemanticRows((priorFinal.Id, TurnInlayTranscriptSemanticRowKind.Final, "user-prior"));
            var events = new List<bool>();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            ReadNonPublicField<DispatcherTimer>(control, "_unreadOperatorInputClearTimer").Interval = TimeSpan.FromMilliseconds(80);
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await WaitForLayoutAsync(2);

            Assert.False(control.HasUnreadOperatorInput);

            session.SetStateForTest(TurnInlaySessionState.Running, "Compacting context");
            var marker = CreateTestMessage(
                "manual-compaction-marker",
                TurnInlayMessageRole.User,
                [new TurnInlayCompactionMessagePart(false, false)]);
            var summary = CreateCompletedSummaryMessage("assistant-summary", "summary");
            session.Messages = [priorFinal, marker, summary];
            session.SetSemanticRows(
                (priorFinal.Id, TurnInlayTranscriptSemanticRowKind.Final, "user-prior"),
                (marker.Id, TurnInlayTranscriptSemanticRowKind.Ordinary, null),
                (summary.Id, TurnInlayTranscriptSemanticRowKind.Final, marker.Id));
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitForLayoutAsync(2);

            Assert.False(control.HasUnreadOperatorInput);
            Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            Assert.Empty(events);

            session.SetStateForTest(TurnInlaySessionState.Ready, "Ready");
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.True(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            Assert.Equal([true], events);

            var composer = control.FindControl<TextBox>("ComposerTextBox")!;
            composer.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            session.Messages = [summary];
            session.SetSemanticRows((summary.Id, TurnInlayTranscriptSemanticRowKind.Final, null));
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitForLayoutAsync(2);

            session.SetSemanticRows((summary.Id, TurnInlayTranscriptSemanticRowKind.Final, "catalog-compaction-marker"));
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.Capabilities);
            await WaitForLayoutAsync(2);

            Assert.False(control.HasUnreadOperatorInput);
            Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            Assert.Equal([true, false], events);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RestoredSummaryFinalBaselineDoesNotSetUnreadOperatorInput()
    {
        await _session.Dispatch(async () =>
        {
            var summary = CreateCompletedSummaryMessage("restored-assistant-summary", "restored summary");
            var session = FakeSession.CreateReady();
            session.Messages = [summary];
            session.SetSemanticRows((summary.Id, TurnInlayTranscriptSemanticRowKind.Final, "restored-compaction-marker"));
            var events = new List<bool>();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.Capabilities);
            await WaitForLayoutAsync(2);

            Assert.False(control.HasUnreadOperatorInput);
            Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            Assert.Empty(events);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HistorySessionWithoutSemanticFinalDoesNotUsePhysicalCompletionFallback()
    {
        await _session.Dispatch(async () =>
        {
            var user = CreateTestMessage("user-1", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("hello")]);
            var assistant = CreateCompletedAssistantMessage("assistant-1", "done");
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.SetSemanticRows((assistant.Id, TurnInlayTranscriptSemanticRowKind.Ordinary, user.Id));
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitForLayoutAsync(2);

            Assert.False(control.HasUnreadOperatorInput);
            Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(true, TurnInlayTranscriptSemanticRowKind.Ordinary)]
    [InlineData(false, TurnInlayTranscriptSemanticRowKind.Ordinary)]
    [InlineData(false, TurnInlayTranscriptSemanticRowKind.Working)]
    public async Task NewerUnfinishedSemanticBoundaryBlocksStaleSummaryAndFinalWhenSessionBecomesReady(
        bool useUserPrompt,
        TurnInlayTranscriptSemanticRowKind assistantKind)
    {
        await _session.Dispatch(async () =>
        {
            var priorFinal = CreateCompletedAssistantMessage("assistant-prior-final", "done");
            var summary = CreateCompletedSummaryMessage("assistant-prior-summary", "summary");
            var unfinished = CreateTestMessage(
                useUserPrompt ? "user-current" : "assistant-current",
                useUserPrompt ? TurnInlayMessageRole.User : TurnInlayMessageRole.Assistant,
                [new TurnInlayTextMessagePart(useUserPrompt ? "continue" : "working")]);
            var session = FakeSession.CreateReady();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await WaitForLayoutAsync(2);

            session.SetStateForTest(TurnInlaySessionState.Running, "Working");
            session.Messages = [priorFinal, summary, unfinished];
            session.SetSemanticRows(
                (priorFinal.Id, TurnInlayTranscriptSemanticRowKind.Final, "user-prior"),
                (summary.Id, TurnInlayTranscriptSemanticRowKind.Final, "prior-compaction-marker"),
                (unfinished.Id, useUserPrompt ? TurnInlayTranscriptSemanticRowKind.Ordinary : assistantKind, null));
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitForLayoutAsync(2);
            Assert.False(control.HasUnreadOperatorInput);

            session.SetStateForTest(TurnInlaySessionState.Ready, "Ready");
            await WaitForLayoutAsync(2);

            Assert.False(control.HasUnreadOperatorInput);
            Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task NonHistorySessionRetainsPhysicalCompletedTurnUnreadBehavior()
    {
        await _session.Dispatch(async () =>
        {
            var user = CreateTestMessage("user-1", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("hello")]);
            var session = new NonHistorySession { Messages = [user] };
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, CreateCompletedAssistantMessage("assistant-1", "done")];
            session.RaiseTranscriptChanged();
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.True(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CompletedTurnObservedBeforeReadySetsUnreadWhenReady()
    {
        await _session.Dispatch(async () =>
        {
            var user = CreateTestMessage("user-1", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("hello")]);
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.SetStateForTest(TurnInlaySessionState.Running, "Working");
            session.Messages = [user, CreateCompletedAssistantMessage("assistant-1", "done")];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitForLayoutAsync(1);

            Assert.False(control.HasUnreadOperatorInput);

            session.SetStateForTest(TurnInlaySessionState.Ready, "Ready");
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.True(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerFocusDwellClearsUnreadAndFocusLossCancelsDwell()
    {
        await _session.Dispatch(async () =>
        {
            var user = CreateTestMessage("user-1", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("hello")]);
            var assistant = CreateCompletedAssistantMessage("assistant-1", "done");
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var events = new List<bool>();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            ReadNonPublicField<DispatcherTimer>(control, "_unreadOperatorInputClearTimer").Interval = TimeSpan.FromMilliseconds(80);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            var composer = control.FindControl<TextBox>("ComposerTextBox")!;
            var transcript = control.FindControl<ScrollViewer>("TranscriptScrollViewer")!;
            composer.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));
            transcript.Focus();
            await WaitUntilAsync(() => transcript.IsFocused, TimeSpan.FromSeconds(2));
            await Task.Delay(180);
            await WaitForLayoutAsync(1);
            Assert.True(control.HasUnreadOperatorInput);

            composer.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.Equal([true, false], events);
            Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerFocusDwellReschedulesWhenSessionBecomesReadyAfterTransientBusyState()
    {
        await _session.Dispatch(async () =>
        {
            var user = CreateTestMessage("user-1", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("hello")]);
            var assistant = CreateCompletedAssistantMessage("assistant-1", "done");
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var events = new List<bool>();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            ReadNonPublicField<DispatcherTimer>(control, "_unreadOperatorInputClearTimer").Interval = TimeSpan.FromMilliseconds(80);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            var composer = control.FindControl<TextBox>("ComposerTextBox")!;
            composer.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));

            session.SetStateForTest(TurnInlaySessionState.Running, "Working");
            await WaitForLayoutAsync(1);
            Assert.True(composer.IsFocused);
            await Task.Delay(180);
            await WaitForLayoutAsync(1);
            Assert.False(control.HasUnreadOperatorInput);

            session.SetStateForTest(TurnInlaySessionState.Ready, "Ready");
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.Equal([true, false, true, false], events);
            Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SameCompletedTurnSemanticEnrichmentDoesNotResurrectUnreadAfterClear()
    {
        await _session.Dispatch(async () =>
        {
            var user = CreateTestMessage("user-1", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("hello")]);
            var assistant = CreateCompletedAssistantMessage("assistant-1", "done");
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var events = new List<bool>();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            ReadNonPublicField<DispatcherTimer>(control, "_unreadOperatorInputClearTimer").Interval = TimeSpan.FromMilliseconds(80);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            var composer = control.FindControl<TextBox>("ComposerTextBox")!;
            composer.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            var summary = CreateCompletedSummaryMessage("assistant-summary", "summary");
            session.Messages = [assistant, summary];
            session.SetSemanticRows(
                (assistant.Id, TurnInlayTranscriptSemanticRowKind.Final, user.Id),
                (summary.Id, TurnInlayTranscriptSemanticRowKind.Final, "compaction-marker"));
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.Capabilities);
            await WaitForLayoutAsync(2);

            Assert.False(control.HasUnreadOperatorInput);
            Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            Assert.Equal([true, false], events);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task UnreadOperatorInputClearsWhenQualifyingCompletedTurnDisappears()
    {
        await _session.Dispatch(async () =>
        {
            var user = CreateTestMessage("user-1", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("hello")]);
            var assistant = CreateCompletedAssistantMessage("assistant-1", "done");
            var newConversationUser = CreateTestMessage("user-2", TurnInlayMessageRole.User, [new TurnInlayTextMessagePart("new conversation")]);
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var events = new List<bool>();
            var control = new AgentSessionView { StartupMode = AgentSessionViewStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            session.Messages = [newConversationUser];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            Assert.Equal([true, false], events);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    private static TurnInlayMessage CreateCompletedAssistantMessage(string id, string text)
    {
        return CreateTestMessage(
            id,
            TurnInlayMessageRole.Assistant,
            [new TurnInlayTextMessagePart(text)],
            new TurnInlayMessageMetadata(null, null) { CompletedAt = DateTimeOffset.UtcNow });
    }

    private static TurnInlayMessage CreateCompletedSummaryMessage(string id, string text)
    {
        return CreateTestMessage(
            id,
            TurnInlayMessageRole.Assistant,
            [new TurnInlayTextMessagePart(text)],
            new TurnInlayMessageMetadata(null, null)
            {
                CompletedAt = DateTimeOffset.UtcNow,
                IsSummaryMessage = true,
            });
    }

    private sealed class NonHistorySession : ITurnInlaySession
    {
        public TurnInlayTranscriptInput CaptureTranscriptInput() => new(SessionId, Messages, State, Capabilities);
        public string SessionId { get; } = "non-history-session";
        public string? ExecutionDirectory => null;

        public string? Title => null;

        public TurnInlaySessionState State => TurnInlaySessionState.Ready;

        public string StatusText => "Ready";

        public bool IsBusy => false;

        public bool CanCancel => false;

        public string? LastError => null;

        public IReadOnlyList<TurnInlayMessage> Messages { get; set; } = Array.Empty<TurnInlayMessage>();

        public IReadOnlyList<TurnInlayToolActivity> ToolActivities => Array.Empty<TurnInlayToolActivity>();

        public TurnInlayApprovalRequest? PendingApproval => null;

        public TurnInlayQuestionRequest? PendingQuestion => null;

        public TurnInlaySessionCapabilities Capabilities => TurnInlaySessionCapabilities.Empty;

        public event EventHandler<TurnInlaySessionChangedEventArgs>? Changed;

        public void RaiseTranscriptChanged() => Changed?.Invoke(this, new TurnInlaySessionChangedEventArgs(TurnInlaySessionChangeKind.Transcript));

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SubmitAsync(string text, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task CancelAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RetryLastTurnAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetModelAsync(TurnInlayModelSelection selection, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RespondToApprovalAsync(TurnInlayApprovalDecision decision, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RespondToQuestionAsync(TurnInlayQuestionResponse response, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RejectQuestionAsync(string requestId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
