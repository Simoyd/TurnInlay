using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls.Tests;

public sealed partial class OpenCodeControlTests
{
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
            var events = new List<bool>();
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, CreateCompletedAssistantMessage("assistant-1", "done")];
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
    public async Task CompletedAuthoritativeWorkBoundarySetsUnreadWithoutTerminalFinishMetadata()
    {
        await _session.Dispatch(async () =>
        {
            var user = CreateTestMessage("user-1", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("build")]);
            var assistant = CreateTestMessage("assistant-1", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("done")]);
            var session = FakeSession.CreateReady();
            session.Capabilities = session.Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            session.Messages = [user];
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-1", user.Id, [], [], assistant.Id, OpenCodeTranscriptWorkBoundaryStatus.Complete),
            ];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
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
            Assert.True(control.HasUnreadOperatorInput);

            session.SetStateForTest(OpenCodeSessionState.Ready, "Ready");
            await WaitUntilAsync(() => !control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.Equal([true, false], events);
            Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SameCompletedTurnWorkBoundaryEnrichmentDoesNotResurrectUnreadAfterClear()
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

            session.Capabilities = session.Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            session.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-1", user.Id, [], [], assistant.Id, OpenCodeTranscriptWorkBoundaryStatus.Complete),
            ];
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
            session.WorkBoundaries = [];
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
}
