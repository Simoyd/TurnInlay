using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls.Tests;

public sealed partial class OpenCodeControlTests
{
    [Fact]
    public async Task UnreadCompletedTurnIgnoresInitialCompletedTranscriptAndIdleState()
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
            Assert.False(control.HasUnreadCompletedTurn);
            Assert.False(headerDot!.IsVisible);
            Assert.Equal("Unread completed turn", AutomationProperties.GetName(headerDot));

            session.SetStateForTest(OpenCodeSessionState.Ready, "Ready");
            await WaitForLayoutAsync(1);

            Assert.False(control.HasUnreadCompletedTurn);
            Assert.False(headerDot.IsVisible);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task NewlyCompletedAssistantTurnSetsUnreadStateEventAndHeaderDot()
    {
        await _session.Dispatch(async () =>
        {
            var user = CreateTestMessage("user-1", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("hello")]);
            var assistant = CreateTestMessage("assistant-1", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("working")]);
            var session = FakeSession.CreateReady();
            session.Messages = [user, assistant];
            var events = new List<bool>();
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            control.UnreadCompletedTurnStateChanged += (_, args) => events.Add(args.HasUnreadCompletedTurn);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, CreateCompletedAssistantMessage("assistant-1", "done")];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitUntilAsync(() => control.HasUnreadCompletedTurn, TimeSpan.FromSeconds(2));

            var headerDot = control.FindControl<Border>("HeaderStatusDot");
            var sessionMenu = control.FindControl<Button>("SessionMenuButton");
            Assert.NotNull(headerDot);
            Assert.NotNull(sessionMenu);
            Assert.True(headerDot!.IsVisible);
            Assert.Equal([true], events);
            Assert.Contains("Unread completed turn waiting", AutomationProperties.GetHelpText(sessionMenu!) ?? string.Empty, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MonitorInteractionModeClearsUnreadCompletedTurnAndSuppressesSameCompletedTurn()
    {
        await _session.Dispatch(async () =>
        {
            var user = CreateTestMessage("user-1", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("hello")]);
            var assistant = CreateCompletedAssistantMessage("assistant-1", "done");
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var events = new List<bool>();
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            control.UnreadCompletedTurnStateChanged += (_, args) => events.Add(args.HasUnreadCompletedTurn);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitUntilAsync(() => control.HasUnreadCompletedTurn, TimeSpan.FromSeconds(2));

            control.InteractionMode = OpenCodeControlInteractionMode.Monitor;
            await WaitUntilAsync(() => !control.HasUnreadCompletedTurn, TimeSpan.FromSeconds(2));
            Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);

            control.InteractionMode = OpenCodeControlInteractionMode.Interactive;
            await WaitForLayoutAsync(1);

            Assert.False(control.HasUnreadCompletedTurn);
            Assert.Equal([true, false], events);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DisablingUserInputClearsUnreadCompletedTurnAndSuppressesSameCompletedTurn()
    {
        await _session.Dispatch(async () =>
        {
            var user = CreateTestMessage("user-1", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("hello")]);
            var assistant = CreateCompletedAssistantMessage("assistant-1", "done");
            var session = FakeSession.CreateReady();
            session.Messages = [user];
            var events = new List<bool>();
            var control = new OpenCodeControl { StartupMode = OpenCodeControlStartupMode.HostManaged, Session = session };
            control.UnreadCompletedTurnStateChanged += (_, args) => events.Add(args.HasUnreadCompletedTurn);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitUntilAsync(() => control.HasUnreadCompletedTurn, TimeSpan.FromSeconds(2));

            control.AllowUserInput = false;
            await WaitUntilAsync(() => !control.HasUnreadCompletedTurn, TimeSpan.FromSeconds(2));
            Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);

            control.AllowUserInput = true;
            await WaitForLayoutAsync(1);

            Assert.False(control.HasUnreadCompletedTurn);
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
            await WaitUntilAsync(() => control.HasUnreadCompletedTurn, TimeSpan.FromSeconds(2));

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

            Assert.False(control.HasUnreadCompletedTurn);

            session.SetStateForTest(OpenCodeSessionState.Ready, "Ready");
            await WaitUntilAsync(() => control.HasUnreadCompletedTurn, TimeSpan.FromSeconds(2));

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
            control.UnreadCompletedTurnStateChanged += (_, args) => events.Add(args.HasUnreadCompletedTurn);
            ReadNonPublicField<DispatcherTimer>(control, "_unreadCompletedTurnClearTimer").Interval = TimeSpan.FromMilliseconds(80);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitUntilAsync(() => control.HasUnreadCompletedTurn, TimeSpan.FromSeconds(2));

            var composer = control.FindControl<TextBox>("ComposerTextBox")!;
            var transcript = control.FindControl<ScrollViewer>("TranscriptScrollViewer")!;
            composer.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));
            transcript.Focus();
            await WaitUntilAsync(() => transcript.IsFocused, TimeSpan.FromSeconds(2));
            await Task.Delay(180);
            await WaitForLayoutAsync(1);
            Assert.True(control.HasUnreadCompletedTurn);

            composer.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => !control.HasUnreadCompletedTurn, TimeSpan.FromSeconds(2));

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
            control.UnreadCompletedTurnStateChanged += (_, args) => events.Add(args.HasUnreadCompletedTurn);
            ReadNonPublicField<DispatcherTimer>(control, "_unreadCompletedTurnClearTimer").Interval = TimeSpan.FromMilliseconds(80);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitUntilAsync(() => control.HasUnreadCompletedTurn, TimeSpan.FromSeconds(2));

            var composer = control.FindControl<TextBox>("ComposerTextBox")!;
            composer.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));

            session.SetStateForTest(OpenCodeSessionState.Running, "Working");
            await WaitForLayoutAsync(1);
            Assert.True(composer.IsFocused);
            await Task.Delay(180);
            await WaitForLayoutAsync(1);
            Assert.True(control.HasUnreadCompletedTurn);

            session.SetStateForTest(OpenCodeSessionState.Ready, "Ready");
            await WaitUntilAsync(() => !control.HasUnreadCompletedTurn, TimeSpan.FromSeconds(2));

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
            control.UnreadCompletedTurnStateChanged += (_, args) => events.Add(args.HasUnreadCompletedTurn);
            ReadNonPublicField<DispatcherTimer>(control, "_unreadCompletedTurnClearTimer").Interval = TimeSpan.FromMilliseconds(80);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitUntilAsync(() => control.HasUnreadCompletedTurn, TimeSpan.FromSeconds(2));

            var composer = control.FindControl<TextBox>("ComposerTextBox")!;
            composer.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => !control.HasUnreadCompletedTurn, TimeSpan.FromSeconds(2));

            session.Capabilities = session.Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            session.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-1", user.Id, [], [], assistant.Id, OpenCodeTranscriptWorkBoundaryStatus.Complete),
            ];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Capabilities);
            await WaitForLayoutAsync(2);

            Assert.False(control.HasUnreadCompletedTurn);
            Assert.False(control.FindControl<Border>("HeaderStatusDot")!.IsVisible);
            Assert.Equal([true, false], events);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task UnreadCompletedTurnClearsWhenQualifyingCompletedTurnDisappears()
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
            control.UnreadCompletedTurnStateChanged += (_, args) => events.Add(args.HasUnreadCompletedTurn);
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(2);

            session.Messages = [user, assistant];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitUntilAsync(() => control.HasUnreadCompletedTurn, TimeSpan.FromSeconds(2));

            session.Messages = [newConversationUser];
            session.WorkBoundaries = [];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitUntilAsync(() => !control.HasUnreadCompletedTurn, TimeSpan.FromSeconds(2));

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
