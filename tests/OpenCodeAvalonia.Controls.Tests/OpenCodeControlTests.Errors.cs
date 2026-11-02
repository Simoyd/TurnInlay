using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Styling;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls.Tests;

public sealed partial class OpenCodeControlTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RetiredHistoryOrActionFailureCannotContaminateReplacementSession(bool history)
    {
        await _session.Dispatch(async () =>
        {
            var original = FakeSession.CreateReady("ses-original");
            var replacement = FakeSession.CreateReady("ses-replacement");
            var control = new OpenCodeControl { Session = original };
            var raised = new List<string>();
            control.ErrorRaised += (_, args) => raised.Add(args.Message);
            await WaitForLayoutAsync(2);
            var release = new TaskCompletionSource<IReadOnlyList<OpenCodeApprovalHistoryRecord>>(TaskCreationOptions.RunContinuationsAsynchronously);
            original.LoadApprovalHistoryRelease = release;
            var method = typeof(OpenCodeControl).GetMethod(history ? "LoadApprovalHistoryForSessionAsync" : "RunUiActionAsync",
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
            Assert.Equal(OpenCodeSessionState.Ready, replacement.State);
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
            var control = new OpenCodeControl
            {
                Session = session,
                InteractionMode = monitor ? OpenCodeControlInteractionMode.Monitor : OpenCodeControlInteractionMode.Interactive,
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
                session.SetErrorForTest(OpenCodeSessionState.Faulted, error);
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

                session.SetErrorForTest(OpenCodeSessionState.Ready, null);
                await WaitUntilAsync(() => !card.IsVisible, TimeSpan.FromSeconds(2));
                session.SetErrorForTest(OpenCodeSessionState.Ready, "Previous execution failed.");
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
            var control = new OpenCodeControl { Session = session };
            InvokeNonPublicHandler(control, "RaiseError", new InvalidOperationException("Action could not be completed."), null);
            await WaitForLayoutAsync(2);
            Assert.True(control.FindControl<Border>("SessionErrorCard")!.IsVisible);
            Assert.Equal("Action could not be completed.", control.FindControl<SelectableTextBlock>("SessionErrorText")!.Text);
            Assert.Equal(OpenCodeSessionState.Ready, session.State);
            session.SetErrorForTest(OpenCodeSessionState.Ready, null);
            await WaitUntilAsync(() => !control.FindControl<Border>("SessionErrorCard")!.IsVisible, TimeSpan.FromSeconds(2));
            await control.ResetAsync(); await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }
}
