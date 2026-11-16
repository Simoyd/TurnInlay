using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls.Tests;

public sealed partial class OpenCodeControlTests
{
    [Theory]
    [InlineData(OpenCodeBackgroundActivityKind.Shell, false, false)]
    [InlineData(OpenCodeBackgroundActivityKind.Subagent, false, false)]
    [InlineData(OpenCodeBackgroundActivityKind.Image, false, false)]
    [InlineData(OpenCodeBackgroundActivityKind.Shell, true, false)]
    [InlineData(OpenCodeBackgroundActivityKind.Subagent, true, false)]
    [InlineData(OpenCodeBackgroundActivityKind.Image, true, false)]
    [InlineData(OpenCodeBackgroundActivityKind.Shell, true, true)]
    public async Task IdleCompletionWaitsForBackgroundResultAndFinal(OpenCodeBackgroundActivityKind kind, bool retireBeforeResult, bool summaryFinal)
    {
        await _session.Dispatch(async () =>
        {
            var user = CreateTestMessage("background-user", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("work")]);
            var interim = CreateCompletedAssistantMessage("background-interim", "Waiting for background work");
            var final = summaryFinal ? CreateCompletedSummaryMessage("background-final", "Terminal summary")
                : CreateCompletedAssistantMessage("background-final", "Actual final answer");
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            var events = new List<bool>();
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            try
            {
                await WaitForLayoutAsync(2);
                var activity = new OpenCodeBackgroundActivity("background-job", kind, "Background work", OpenCodeBackgroundActivityState.Running, null)
                { CompletionMessageId = "background-result" };
                session.BackgroundActivities = [activity];
                session.Messages = [user, interim];
                session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
                await WaitForLayoutAsync(2);
                Assert.False(control.HasUnreadOperatorInput);
                Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);

                // Settlement is not delivery, nor is delivery the parent's final response.
                session.BackgroundActivities = [activity with { State = OpenCodeBackgroundActivityState.Settled, Outcome = OpenCodeBackgroundOutcome.Completed }];
                session.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
                await WaitForLayoutAsync(2);
                Assert.False(control.HasUnreadOperatorInput);

                if (retireBeforeResult)
                {
                    // The background HTTP read may see retirement before the parent SSE
                    // lane has reduced the already-admitted result. Never flash the interim.
                    session.BackgroundActivities = [];
                    session.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
                    await WaitForLayoutAsync(2);
                    Assert.False(control.HasUnreadOperatorInput);
                }

                var result = CreateTestMessage("background-result", OpenCodeMessageRole.System, [new OpenCodeTextMessagePart("Result")]);
                result = result with { Metadata = result.Metadata with
                {
                    BackgroundResult = new(kind, "Background work", OpenCodeBackgroundOutcome.Completed),
                    PendingInput = new(result.Id, OpenCodePromptDelivery.Queue, OpenCodePendingInputStatus.Queued, "synthetic"),
                } };
                session.Messages = [user, interim, result];
                session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
                await WaitForLayoutAsync(2);
                Assert.False(control.HasUnreadOperatorInput);

                result = result with { Metadata = result.Metadata with { PendingInput = null } };
                session.Messages = [user, interim, result];
                session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
                await WaitForLayoutAsync(2);
                Assert.False(control.HasUnreadOperatorInput);
                Assert.Empty(events);

                session.SetStateForTest(OpenCodeSessionState.Running, "Finishing");
                session.Messages = [user, interim, result, final];
                session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
                await WaitForLayoutAsync(2);
                Assert.False(control.HasUnreadOperatorInput);
                session.SetStateForTest(OpenCodeSessionState.Ready, "Ready");
                if (!retireBeforeResult)
                {
                    // Conversely the final may already be reduced while the job snapshot
                    // still contains its settled notification. Do not lose that real final.
                    await WaitForLayoutAsync(2);
                    Assert.False(control.HasUnreadOperatorInput);
                    session.BackgroundActivities = [];
                    session.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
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
            var user = CreateTestMessage("resume-user", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("work")]);
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            try
            {
                await WaitForLayoutAsync(2);
                session.Messages = [user, CreateCompletedAssistantMessage("resume-final", "done")];
                session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
                await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
                if (background)
                {
                    session.BackgroundActivities = [new("late-job", OpenCodeBackgroundActivityKind.Image, "Image", OpenCodeBackgroundActivityState.Running, null)];
                    session.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
                }
                else session.SetStateForTest(OpenCodeSessionState.Running, "Working again");
                await WaitForLayoutAsync(2);
                Assert.False(control.HasUnreadOperatorInput);
                Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);

                // Actionable input must still alert the operator while work is pending.
                if (background)
                {
                    session.ReplacePendingApproval("resume-approval");
                    await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
                    await session.RespondToApprovalAsync(new("resume-approval", OpenCodeApprovalReply.Once));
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
            var user = CreateTestMessage("multi-user", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("work")]);
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            var events = new List<bool>();
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            try
            {
                await WaitForLayoutAsync(2);
                var result = CreateTestMessage("first-result", OpenCodeMessageRole.System, [new OpenCodeTextMessagePart("Result")]);
                result = result with { Metadata = result.Metadata with { BackgroundResult = new(OpenCodeBackgroundActivityKind.Subagent, "Review", OpenCodeBackgroundOutcome.Completed) } };
                session.BackgroundActivities = [new("remaining-job", OpenCodeBackgroundActivityKind.Shell, "Build", OpenCodeBackgroundActivityState.Running, null)
                    { CompletionMessageId = "second-result" }];
                session.Messages = [user, result, CreateCompletedAssistantMessage("first-final", "Review complete; build pending")];
                session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
                await WaitForLayoutAsync(2);
                Assert.False(control.HasUnreadOperatorInput);

                session.BackgroundActivities = [];
                session.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
                await WaitForLayoutAsync(2);
                Assert.False(control.HasUnreadOperatorInput);
                Assert.Empty(events);

                session.Messages = [.. session.Messages, result with { Id = "second-result" }, CreateCompletedAssistantMessage("all-final", "All results handled")];
                session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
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
                CreateTestMessage("user-1", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("hello")]),
                CreateCompletedAssistantMessage("assistant-1", "done"),
            ];
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            var headerDot = control.FindControl<Border>("HeaderStatusDot");
            Assert.NotNull(headerDot);
            Assert.False(control.HasUnreadOperatorInput);
            Assert.False(headerDot!.IsVisible);
            Assert.Equal("Unread operator input", AutomationProperties.GetName(headerDot));

            session.SetStateForTest(OpenCodeSessionState.Ready, "Ready");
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
            var user = CreateTestMessage("user-1", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("hello")]);
            var assistant = CreateTestMessage("assistant-1", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("working")]);
            var session = FakeSession.CreateReady();
            session.Messages = [user, assistant];
            session.SetSemanticRows((assistant.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, user.Id));
            var events = new List<bool>();
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, CreateCompletedAssistantMessage("assistant-1", "done")];
            session.SetSemanticRows((assistant.Id, OpenCodeTranscriptSemanticRowKind.Final, user.Id));
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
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
            var user = CreateTestMessage("user-1", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("hello")]);
            var assistant = CreateCompletedAssistantMessage("assistant-1", "done");
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var events = new List<bool>();
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            control.InteractionMode = OpenCodeControlInteractionMode.Monitor;
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
            Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);

            control.InteractionMode = OpenCodeControlInteractionMode.Interactive;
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
            var user = CreateTestMessage("user-1", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("hello")]);
            var assistant = CreateCompletedAssistantMessage("assistant-1", "done");
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var events = new List<bool>();
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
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
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            control.Session = session;
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.True(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            Assert.Contains("Unread operator input waiting", AutomationProperties.GetHelpText(control.FindControl<Button>("SessionMenuButton")!) ?? string.Empty, StringComparison.Ordinal);

            await session.RespondToApprovalAsync(new OpenCodeApprovalDecision("approval-1", OpenCodeApprovalReply.Once));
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
            var user = CreateTestMessage("user-1", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("hello")]);
            var assistant = CreateCompletedAssistantMessage("assistant-1", "done");
            var session = FakeSession.CreateReady("ses-approval-completed-turn");
            session.Messages = [user];
            session.ReplacePendingApproval("approval-1");
            var events = new List<bool>();
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged };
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
            await session.RespondToApprovalAsync(new OpenCodeApprovalDecision("approval-1", OpenCodeApprovalReply.Once));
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
            var user = CreateTestMessage("user-pending-completion", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("hello")]);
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
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            ReadNonPublicField<DispatcherTimer>(control, "_unreadOperatorInputClearTimer").Interval = TimeSpan.FromMilliseconds(80);
            control.Session = session;
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            session.Messages = [user, assistant];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitForLayoutAsync(2);

            if (useQuestion)
            {
                await session.RejectQuestionAsync("question-pending-completion");
            }
            else
            {
                await session.RespondToApprovalAsync(new OpenCodeApprovalDecision("approval-pending-completion", OpenCodeApprovalReply.Once));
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
            var user = CreateTestMessage("user-completion-first", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("hello")]);
            var assistant = CreateCompletedAssistantMessage("assistant-completion-first", "done");
            var session = FakeSession.CreateReady("session-completion-first");
            session.Messages = [user];
            var events = new List<bool>();
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            ReadNonPublicField<DispatcherTimer>(control, "_unreadOperatorInputClearTimer").Interval = TimeSpan.FromMilliseconds(80);
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            session.ReplacePendingApproval("approval-completion-first");
            await WaitUntilAsync(
                () => IsEffectivelyVisible(control.FindControl<Border>("ApprovalCard")!),
                TimeSpan.FromSeconds(2));

            var approvalOnce = control.FindControl<Button>("ApprovalOnceButton")!;
            approvalOnce.Focus();
            await WaitUntilAsync(() => approvalOnce.IsFocused, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            await session.RespondToApprovalAsync(new OpenCodeApprovalDecision("approval-completion-first", OpenCodeApprovalReply.Once));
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
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged };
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
            var approvalControl = new OpenCodeControl
            {
                StartupMode = OpenCodeControlStartupMode.HostManaged,
                AllowUserInput = false,
                InteractionMode = OpenCodeControlInteractionMode.Interactive,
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
            var questionControl = new OpenCodeControl
            {
                StartupMode = OpenCodeControlStartupMode.HostManaged,
                AllowUserInput = false,
                InteractionMode = OpenCodeControlInteractionMode.Interactive,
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
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged };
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
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged };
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
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.SetStateForTest(OpenCodeSessionState.WaitingForApproval, "Waiting for approval");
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
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.ReplacePendingApproval("approval-1");
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            control.InteractionMode = OpenCodeControlInteractionMode.Monitor;
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            control.InteractionMode = OpenCodeControlInteractionMode.Interactive;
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
            var approvalControl = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged };
            approvalControl.UnreadOperatorInputStateChanged += (_, args) => approvalEvents.Add(args.HasUnreadOperatorInput);
            approvalControl.Session = approvalSession;
            var approvalWindow = new Window { Width = 900, Height = 700, Content = approvalControl };
            approvalWindow.Show();

            await WaitUntilAsync(() => approvalControl.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
            Assert.True(IsEffectivelyVisible(approvalControl.FindControl<Border>("ApprovalCard")!));
            Assert.True(approvalControl.FindControl<Border>("HeaderStatusDot")!.IsVisible);

            await approvalSession.RespondToRoutedApprovalAsync(
                approvalSession.RoutedPendingApproval!,
                new OpenCodeApprovalDecision("routed-approval", OpenCodeApprovalReply.Once));
            await WaitUntilAsync(() => !approvalControl.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));
            Assert.Equal([true, false], approvalEvents);
            approvalWindow.Close();

            var questionSession = FakeSession.CreateWithRoutedChildQuestion("parent-routed-question", "child-routed-question", "routed-question");
            var questionEvents = new List<bool>();
            var questionControl = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged };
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
            var control = new OpenCodeControl
            {
                StartupMode = OpenCodeControlStartupMode.HostManaged,
                InteractionMode = OpenCodeControlInteractionMode.Monitor,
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

            await session.RespondToApprovalAsync(new OpenCodeApprovalDecision("direct-approval", OpenCodeApprovalReply.Once));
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
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged };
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

            await session.RespondToApprovalAsync(new OpenCodeApprovalDecision("shared-id", OpenCodeApprovalReply.Once));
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
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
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
            await session.RespondToApprovalAsync(new OpenCodeApprovalDecision("direct-approval", OpenCodeApprovalReply.Once));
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
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            control.Session = session;
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            control.InteractionMode = OpenCodeControlInteractionMode.Monitor;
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
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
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
            var parentControl = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = parentSession };
            var childControl = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = childSession };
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
                new OpenCodeApprovalDecision("duplicate-approval", OpenCodeApprovalReply.Once));
            await childSession.RespondToApprovalAsync(new OpenCodeApprovalDecision("duplicate-approval", OpenCodeApprovalReply.Once));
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
            var user = CreateTestMessage("user-1", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("build")]);
            var assistant = CreateTestMessage("assistant-1", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("done")]);
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.SetSemanticRows((assistant.Id, OpenCodeTranscriptSemanticRowKind.Final, user.Id));
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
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
            var working = CreateTestMessage("assistant-working", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("working")]);
            var final = CreateCompletedAssistantMessage("assistant-final", "done");
            var summary = CreateCompletedSummaryMessage("assistant-summary", "summary");
            var marker = CreateTestMessage(
                "automatic-compaction-marker",
                OpenCodeMessageRole.User,
                [new OpenCodeCompactionMessagePart(true, true)]);
            var session = FakeSession.CreateReady();
            session.Messages = [working];
            session.SetSemanticRows((working.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, "archived-user"));
            var events = new List<bool>();
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.SetStateForTest(OpenCodeSessionState.Running, "Compacting context");
            session.Messages = [marker, summary];
            session.SetSemanticRows(
                (marker.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, null),
                (summary.Id, OpenCodeTranscriptSemanticRowKind.Final, marker.Id));
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitForLayoutAsync(2);
            Assert.False(control.HasUnreadOperatorInput);

            session.Messages = [marker, summary, final];
            session.SetSemanticRows(
                (marker.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, null),
                (summary.Id, OpenCodeTranscriptSemanticRowKind.Final, marker.Id),
                (final.Id, OpenCodeTranscriptSemanticRowKind.Final, "archived-user"));
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitForLayoutAsync(2);
            Assert.False(control.HasUnreadOperatorInput);

            session.SetStateForTest(OpenCodeSessionState.Ready, "Ready");
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.True(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            Assert.Equal([true], events);
            window.Close();

            var restoredEvents = new List<bool>();
            var restoredControl = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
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
            session.SetSemanticRows((priorFinal.Id, OpenCodeTranscriptSemanticRowKind.Final, "user-prior"));
            var events = new List<bool>();
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            ReadNonPublicField<DispatcherTimer>(control, "_unreadOperatorInputClearTimer").Interval = TimeSpan.FromMilliseconds(80);
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await WaitForLayoutAsync(2);

            Assert.False(control.HasUnreadOperatorInput);

            session.SetStateForTest(OpenCodeSessionState.Running, "Compacting context");
            var marker = CreateTestMessage(
                "manual-compaction-marker",
                OpenCodeMessageRole.User,
                [new OpenCodeCompactionMessagePart(false, false)]);
            var summary = CreateCompletedSummaryMessage("assistant-summary", "summary");
            session.Messages = [priorFinal, marker, summary];
            session.SetSemanticRows(
                (priorFinal.Id, OpenCodeTranscriptSemanticRowKind.Final, "user-prior"),
                (marker.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, null),
                (summary.Id, OpenCodeTranscriptSemanticRowKind.Final, marker.Id));
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitForLayoutAsync(2);

            Assert.False(control.HasUnreadOperatorInput);
            Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            Assert.Empty(events);

            session.SetStateForTest(OpenCodeSessionState.Ready, "Ready");
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.True(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            Assert.Equal([true], events);

            var composer = control.FindControl<TextBox>("ComposerTextBox")!;
            composer.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            session.Messages = [summary];
            session.SetSemanticRows((summary.Id, OpenCodeTranscriptSemanticRowKind.Final, null));
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitForLayoutAsync(2);

            session.SetSemanticRows((summary.Id, OpenCodeTranscriptSemanticRowKind.Final, "catalog-compaction-marker"));
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Capabilities);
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
            session.SetSemanticRows((summary.Id, OpenCodeTranscriptSemanticRowKind.Final, "restored-compaction-marker"));
            var events = new List<bool>();
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Capabilities);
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
            var user = CreateTestMessage("user-1", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("hello")]);
            var assistant = CreateCompletedAssistantMessage("assistant-1", "done");
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.SetSemanticRows((assistant.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, user.Id));
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitForLayoutAsync(2);

            Assert.False(control.HasUnreadOperatorInput);
            Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(true, OpenCodeTranscriptSemanticRowKind.Ordinary)]
    [InlineData(false, OpenCodeTranscriptSemanticRowKind.Ordinary)]
    [InlineData(false, OpenCodeTranscriptSemanticRowKind.Working)]
    public async Task NewerUnfinishedSemanticBoundaryBlocksStaleSummaryAndFinalWhenSessionBecomesReady(
        bool useUserPrompt,
        OpenCodeTranscriptSemanticRowKind assistantKind)
    {
        await _session.Dispatch(async () =>
        {
            var priorFinal = CreateCompletedAssistantMessage("assistant-prior-final", "done");
            var summary = CreateCompletedSummaryMessage("assistant-prior-summary", "summary");
            var unfinished = CreateTestMessage(
                useUserPrompt ? "user-current" : "assistant-current",
                useUserPrompt ? OpenCodeMessageRole.User : OpenCodeMessageRole.Assistant,
                [new OpenCodeTextMessagePart(useUserPrompt ? "continue" : "working")]);
            var session = FakeSession.CreateReady();
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await WaitForLayoutAsync(2);

            session.SetStateForTest(OpenCodeSessionState.Running, "Working");
            session.Messages = [priorFinal, summary, unfinished];
            session.SetSemanticRows(
                (priorFinal.Id, OpenCodeTranscriptSemanticRowKind.Final, "user-prior"),
                (summary.Id, OpenCodeTranscriptSemanticRowKind.Final, "prior-compaction-marker"),
                (unfinished.Id, useUserPrompt ? OpenCodeTranscriptSemanticRowKind.Ordinary : assistantKind, null));
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitForLayoutAsync(2);
            Assert.False(control.HasUnreadOperatorInput);

            session.SetStateForTest(OpenCodeSessionState.Ready, "Ready");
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
            var user = CreateTestMessage("user-1", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("hello")]);
            var session = new NonHistorySession { Messages = [user] };
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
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
            var user = CreateTestMessage("user-1", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("hello")]);
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.SetStateForTest(OpenCodeSessionState.Running, "Working");
            session.Messages = [user, CreateCompletedAssistantMessage("assistant-1", "done")];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitForLayoutAsync(1);

            Assert.False(control.HasUnreadOperatorInput);

            session.SetStateForTest(OpenCodeSessionState.Ready, "Ready");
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
            var user = CreateTestMessage("user-1", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("hello")]);
            var assistant = CreateCompletedAssistantMessage("assistant-1", "done");
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var events = new List<bool>();
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            ReadNonPublicField<DispatcherTimer>(control, "_unreadOperatorInputClearTimer").Interval = TimeSpan.FromMilliseconds(80);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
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
            var user = CreateTestMessage("user-1", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("hello")]);
            var assistant = CreateCompletedAssistantMessage("assistant-1", "done");
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var events = new List<bool>();
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            ReadNonPublicField<DispatcherTimer>(control, "_unreadOperatorInputClearTimer").Interval = TimeSpan.FromMilliseconds(80);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            var composer = control.FindControl<TextBox>("ComposerTextBox")!;
            composer.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));

            session.SetStateForTest(OpenCodeSessionState.Running, "Working");
            await WaitForLayoutAsync(1);
            Assert.True(composer.IsFocused);
            await Task.Delay(180);
            await WaitForLayoutAsync(1);
            Assert.False(control.HasUnreadOperatorInput);

            session.SetStateForTest(OpenCodeSessionState.Ready, "Ready");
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
            var user = CreateTestMessage("user-1", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("hello")]);
            var assistant = CreateCompletedAssistantMessage("assistant-1", "done");
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var events = new List<bool>();
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            ReadNonPublicField<DispatcherTimer>(control, "_unreadOperatorInputClearTimer").Interval = TimeSpan.FromMilliseconds(80);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            var composer = control.FindControl<TextBox>("ComposerTextBox")!;
            composer.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            var summary = CreateCompletedSummaryMessage("assistant-summary", "summary");
            session.Messages = [assistant, summary];
            session.SetSemanticRows(
                (assistant.Id, OpenCodeTranscriptSemanticRowKind.Final, user.Id),
                (summary.Id, OpenCodeTranscriptSemanticRowKind.Final, "compaction-marker"));
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Capabilities);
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
            var user = CreateTestMessage("user-1", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("hello")]);
            var assistant = CreateCompletedAssistantMessage("assistant-1", "done");
            var newConversationUser = CreateTestMessage("user-2", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("new conversation")]);
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var events = new List<bool>();
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            session.Messages = [newConversationUser];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            Assert.Equal([true, false], events);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    private static OpenCodeMessage CreateCompletedAssistantMessage(string id, string text)
    {
        return CreateTestMessage(
            id,
            OpenCodeMessageRole.Assistant,
            [new OpenCodeTextMessagePart(text)],
            new OpenCodeMessageMetadata(null, null) { CompletedAt = DateTimeOffset.UtcNow });
    }

    private static OpenCodeMessage CreateCompletedSummaryMessage(string id, string text)
    {
        return CreateTestMessage(
            id,
            OpenCodeMessageRole.Assistant,
            [new OpenCodeTextMessagePart(text)],
            new OpenCodeMessageMetadata(null, null)
            {
                CompletedAt = DateTimeOffset.UtcNow,
                IsSummaryMessage = true,
            });
    }

    private sealed class NonHistorySession : IOpenCodeSession
    {
        public OpenCodeTranscriptInput CaptureTranscriptInput() => new(SessionId, Messages, State, Capabilities);
        public string SessionId { get; } = "non-history-session";
        public string? ExecutionDirectory => null;

        public string? Title => null;

        public OpenCodeSessionState State => OpenCodeSessionState.Ready;

        public string StatusText => "Ready";

        public bool IsBusy => false;

        public bool CanCancel => false;

        public string? LastError => null;

        public IReadOnlyList<OpenCodeMessage> Messages { get; set; } = Array.Empty<OpenCodeMessage>();

        public IReadOnlyList<OpenCodeToolActivity> ToolActivities => Array.Empty<OpenCodeToolActivity>();

        public OpenCodeApprovalRequest? PendingApproval => null;

        public OpenCodeQuestionRequest? PendingQuestion => null;

        public OpenCodeSessionCapabilities Capabilities => OpenCodeSessionCapabilities.Empty;

        public event EventHandler<OpenCodeSessionChangedEventArgs>? Changed;

        public void RaiseTranscriptChanged() => Changed?.Invoke(this, new OpenCodeSessionChangedEventArgs(OpenCodeSessionChangeKind.Transcript));

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SubmitAsync(string text, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task CancelAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RetryLastTurnAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetModelAsync(OpenCodeModelSelection selection, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RespondToApprovalAsync(OpenCodeApprovalDecision decision, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RespondToQuestionAsync(OpenCodeQuestionResponse response, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RejectQuestionAsync(string requestId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
