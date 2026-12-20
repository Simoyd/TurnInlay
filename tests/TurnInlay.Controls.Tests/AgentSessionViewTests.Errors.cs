using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using TurnInlay.Core;

namespace TurnInlay.Controls.Tests;

public sealed partial class AgentSessionViewTests
{
    [Theory]
    [InlineData(900, false, false, null)]
    [InlineData(360, false, false, Key.Enter)]
    [InlineData(900, true, false, Key.Space)]
    [InlineData(360, true, true, null)]
    [InlineData(360, false, true, Key.Enter)]
    [InlineData(900, true, true, Key.Space)]
    public async Task ClearSessionErrorDismissesOnlyNoticeAndAllowsLaterErrors(int width, bool dark, bool monitor, Key? key)
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady("ses-dismiss-error");
            var replacement = FakeSession.CreateReady("ses-replacement-error");
            var control = new AgentSessionView
            {
                Session = session,
                InteractionMode = monitor ? AgentSessionViewInteractionMode.Monitor : AgentSessionViewInteractionMode.Interactive,
            };
            var window = new Window { Width = width, Height = 700, Content = control, RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light };
            var raised = new List<string>();
            control.ErrorRaised += (_, args) => raised.Add(args.Message);
            try
            {
                window.Show();
                await WaitForLayoutAsync(3);
                var card = control.FindControl<Border>("SessionErrorCard")!;
                var text = control.FindControl<SelectableTextBlock>("SessionErrorText")!;
                var clear = control.FindControl<Button>("ClearSessionErrorButton")!;
                var composer = control.FindControl<TextBox>("ComposerTextBox")!;
                composer.Text = "unsent draft";
                var messages = session.Messages;
                const string error = "An action could not finish. This long explanation should wrap without hiding the Clear action or discarding the unsent draft.";
                session.SetErrorForTest(TurnInlaySessionState.Faulted, error);
                await WaitForLayoutAsync(3);
                Assert.True(card.IsEffectivelyVisible);
                Assert.True(clear.IsEffectivelyVisible);
                Assert.True(clear.IsEnabled);
                Assert.True(clear.IsTabStop);
                Assert.Equal("Clear session error", AutomationProperties.GetName(clear));
                Assert.NotEmpty(AutomationProperties.GetHelpText(clear)!);
                Assert.NotNull(ToolTip.GetTip(clear));
                var label = Assert.IsType<TextBlock>(clear.Content);
                Assert.Equal("Clear", label.Text);
                Assert.Contains(label.TextDecorations!, decoration => decoration.Location == TextDecorationLocation.Underline);
                var clearPoint = clear.TranslatePoint(default, card)!.Value;
                var textPoint = text.TranslatePoint(default, card)!.Value;
                Assert.True(clearPoint.X >= textPoint.X + text.Bounds.Width);
                Assert.True(clearPoint.X + clear.Bounds.Width <= card.Bounds.Width);
                Assert.True(clearPoint.Y + clear.Bounds.Height <= card.Bounds.Height);
                Assert.True(card.Bounds.Width <= width);

                var center = clear.TranslatePoint(new Point(clear.Bounds.Width / 2, clear.Bounds.Height / 2), window)!.Value;
                window.MouseMove(center);
                await WaitForLayoutAsync(2);
                var presenter = clear.GetVisualDescendants().OfType<ContentPresenter>().Single(p => p.Name == "PART_ContentPresenter");
                Assert.True(clear.IsPointerOver);
                Assert.Equal(((ISolidColorBrush)control.FindResource("AgentSessionViewAccentStrongBrush")!).Color, ((ISolidColorBrush)presenter.Foreground!).Color);
                clear.Focus(NavigationMethod.Tab);
                await WaitForLayoutAsync(2);
                Assert.True(clear.IsFocused);
                Assert.Equal(((ISolidColorBrush)control.FindResource("AgentSessionViewAccentBrush")!).Color, ((ISolidColorBrush)presenter.BorderBrush!).Color);
                var eventsBeforeClear = raised.Count;
                if (key is { } activationKey)
                {
                    var physicalKey = activationKey == Key.Enter ? PhysicalKey.Enter : PhysicalKey.Space;
                    var symbol = activationKey == Key.Space ? " " : null;
                    window.KeyPress(activationKey, RawInputModifiers.None, physicalKey, symbol);
                    window.KeyRelease(activationKey, RawInputModifiers.None, physicalKey, symbol);
                }
                else
                {
                    window.MouseDown(center, MouseButton.Left);
                    window.MouseUp(center, MouseButton.Left);
                }
                await WaitForLayoutAsync(2);
                Assert.False(card.IsVisible);
                Assert.False(clear.IsEffectivelyVisible);
                Assert.Equal(error, session.LastError);
                Assert.Equal(TurnInlaySessionState.Faulted, session.State);
                Assert.Equal("unsent draft", composer.Text);
                Assert.Same(messages, session.Messages);
                Assert.Equal(eventsBeforeClear, raised.Count);
                Assert.False(control.FindControl<Button>("SubmitButton")!.IsEnabled);
                Assert.True(monitor ? control.FindControl<Button>("SessionMenuButton")!.IsFocused : composer.IsFocused);

                session.RaiseChanged(TurnInlaySessionChangeKind.All);
                await WaitForLayoutAsync(3);
                Assert.False(card.IsVisible);
                Assert.Equal(eventsBeforeClear, raised.Count);
                session.SetErrorForTest(TurnInlaySessionState.Ready, "A different nonfatal error.");
                await WaitForLayoutAsync(2);
                Assert.True(card.IsVisible);
                Assert.Equal("A different nonfatal error.", text.Text);
                clear.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                Assert.False(card.IsVisible);
                session.SetErrorForTest(TurnInlaySessionState.Ready, null);
                await WaitForLayoutAsync(2);
                session.SetErrorForTest(TurnInlaySessionState.Ready, "A different nonfatal error.");
                await WaitForLayoutAsync(2);
                Assert.True(card.IsVisible);
                clear.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                await control.ResetAsync();
                replacement.SetErrorForTest(TurnInlaySessionState.Ready, "A different nonfatal error.");
                control.Session = replacement;
                await WaitForLayoutAsync(3);
                Assert.True(card.IsVisible);
            }
            finally { window.Close(); await control.ResetAsync(); await session.DisposeAsync(); await replacement.DisposeAsync(); }
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ClearControlOnlyErrorAllowsRepeatedActionOrStartupFailure(bool startup)
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady("ses-action-clear");
            var control = new AgentSessionView { Session = startup ? null : session };
            await WaitForLayoutAsync(2);
            var viewModel = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
            var clear = control.FindControl<Button>("ClearSessionErrorButton")!;
            var card = control.FindControl<Border>("SessionErrorCard")!;
            for (var attempt = 0; attempt < 2; attempt++)
            {
                if (startup) viewModel.SetControlStatus("Startup failed", "Startup could not finish.");
                else InvokeNonPublicHandler(control, "RaiseError", new InvalidOperationException("Action could not finish."), null);
                await WaitForLayoutAsync(2);
                Assert.True(card.IsVisible);
                clear.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                Assert.False(card.IsVisible);
                Assert.True(viewModel.HasError);
                Assert.Null(session.LastError);
                Assert.Equal(TurnInlaySessionState.Ready, session.State);
            }
            await control.ResetAsync(); await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RetiredHistoryOrActionFailureCannotContaminateReplacementSession(bool history)
    {
        await _session.Dispatch(async () =>
        {
            var original = FakeSession.CreateReady("ses-original");
            var replacement = FakeSession.CreateReady("ses-replacement");
            var control = new AgentSessionView { Session = original };
            var raised = new List<string>();
            control.ErrorRaised += (_, args) => raised.Add(args.Message);
            await WaitForLayoutAsync(2);
            var release = new TaskCompletionSource<IReadOnlyList<TurnInlayApprovalHistoryRecord>>(TaskCreationOptions.RunContinuationsAsynchronously);
            original.LoadApprovalHistoryRelease = release;
            var method = typeof(AgentSessionView).GetMethod(history ? "LoadApprovalHistoryForSessionAsync" : "RunUiActionAsync",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            var operation = (Task)method.Invoke(control, history
                ? new object[] { original, ReadNonPublicField<long>(control, "_approvalHistoryLoadVersion") }
                : new object[] { (Func<Task>)(() => release.Task) })!;
            await control.ResetAsync();
            control.Session = replacement;
            await WaitForLayoutAsync(2);
            release.TrySetException(new InvalidOperationException("Retired session failure."));
            await operation;
            await WaitForLayoutAsync(3);
            Assert.False(control.FindControl<Border>("SessionErrorCard")!.IsVisible);
            Assert.Empty(raised);
            Assert.Equal(TurnInlaySessionState.Ready, replacement.State);
            await control.ResetAsync(); await original.DisposeAsync(); await replacement.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(900, false, false)]
    [InlineData(360, false, false)]
    [InlineData(900, true, false)]
    [InlineData(360, true, true)]
    public async Task SessionErrorIsVisibleWithoutFlyoutPreservesDraftAndClearsWithSession(int width, bool dark, bool monitor)
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady("ses-error");
            var control = new AgentSessionView
            {
                Session = session,
                InteractionMode = monitor ? AgentSessionViewInteractionMode.Monitor : AgentSessionViewInteractionMode.Interactive,
            };
            var window = new Window { Width = width, Height = 700, Content = control, RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light };
            try
            {
                window.Show();
                await WaitForLayoutAsync(3);
                var card = control.FindControl<Border>("SessionErrorCard")!;
                var text = control.FindControl<SelectableTextBlock>("SessionErrorText")!;
                var composer = control.FindControl<TextBox>("ComposerTextBox")!;
                Assert.False(card.IsVisible);
                composer.Text = "unsent draft";
                if (!monitor) composer.Focus();
                const string error = "The conversation could not continue. The runtime reported a session-location failure; the unsent draft has been preserved.";
                session.SetErrorForTest(TurnInlaySessionState.Faulted, error);
                await WaitUntilAsync(() => card.IsVisible, TimeSpan.FromSeconds(2));
                await WaitForLayoutAsync(3);
                Assert.True(card.IsEffectivelyVisible);
                Assert.Equal(error, text.Text);
                Assert.Equal("Session error", AutomationProperties.GetName(card));
                Assert.Equal(error, AutomationProperties.GetHelpText(card));
                Assert.Equal(error, AutomationProperties.GetName(text));
                Assert.True(card.Bounds.Width <= width);
                Assert.True(card.Bounds.Height > 0);
                Assert.Equal("unsent draft", composer.Text);
                Assert.False(control.FindControl<Button>("SubmitButton")!.IsEnabled);
                if (!monitor)
                {
                    Assert.True(composer.IsFocused);
                    InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, new KeyEventArgs { Key = Key.Enter });
                    await WaitUntilAsync(() => composer.Text == "unsent draft", TimeSpan.FromSeconds(2));
                    Assert.Equal(error, text.Text);
                }

                session.SetErrorForTest(TurnInlaySessionState.Ready, null);
                await WaitUntilAsync(() => !card.IsVisible, TimeSpan.FromSeconds(2));
                session.SetErrorForTest(TurnInlaySessionState.Ready, "Previous execution failed.");
                await WaitUntilAsync(() => card.IsVisible, TimeSpan.FromSeconds(2));
                await control.ResetAsync();
                control.Session = FakeSession.CreateReady("ses-replacement");
                await WaitUntilAsync(() => !card.IsVisible, TimeSpan.FromSeconds(2));
            }
            finally { window.Close(); await control.ResetAsync(); await session.DisposeAsync(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AttachedSessionActionFailureIsShownWithoutReplacingSessionState()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady("ses-action-error");
            var control = new AgentSessionView { Session = session };
            InvokeNonPublicHandler(control, "RaiseError", new InvalidOperationException("Action could not be completed."), null);
            await WaitForLayoutAsync(2);
            Assert.True(control.FindControl<Border>("SessionErrorCard")!.IsVisible);
            Assert.Equal("Action could not be completed.", control.FindControl<SelectableTextBlock>("SessionErrorText")!.Text);
            Assert.Equal(TurnInlaySessionState.Ready, session.State);
            session.SetErrorForTest(TurnInlaySessionState.Ready, null);
            await WaitUntilAsync(() => !control.FindControl<Border>("SessionErrorCard")!.IsVisible, TimeSpan.FromSeconds(2));
            await control.ResetAsync(); await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }
}
