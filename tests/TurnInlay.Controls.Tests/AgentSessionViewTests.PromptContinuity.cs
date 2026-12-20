using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using System.Reflection;
using TurnInlay.Core;

namespace TurnInlay.Controls.Tests;

public sealed partial class AgentSessionViewTests
{
    [Fact]
    public async Task DraftModelDoesNotChangeCommittedContextPercentageOrMessageFooter()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateRich();
            session.Messages = [session.Messages[0] with { Metadata = session.Messages[0].Metadata with { FinishReason = "stop" } }];
            var control = new AgentSessionView { Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show(); await WaitForTranscriptAsync(control);
            var vm = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
            var footer = ReadProperty<string>(Assert.Single(ReadViewModelMessages(control)), "TurnFooterText");
            Assert.Equal("4.1K (1%)", vm.ContextSizeText);
            vm.SelectDraftModel(new("anthropic", "claude-opus", "thinking"));
            Assert.Equal("4.1K (1%)", vm.ContextSizeText);
            session.SetStateForTest(TurnInlaySessionState.Ready, "catalog echo", TurnInlaySessionChangeKind.Capabilities);
            await WaitForLayoutAsync(2);
            Assert.Equal("4.1K (1%)", vm.ContextSizeText);
            Assert.Equal(footer, ReadProperty<string>(Assert.Single(ReadViewModelMessages(control)), "TurnFooterText"));
            await control.SetModelAsync(new("anthropic", "claude-opus", "thinking"));
            Assert.Equal("4.1K (2%)", vm.ContextSizeText);
            Assert.Equal(footer, ReadProperty<string>(Assert.Single(ReadViewModelMessages(control)), "TurnFooterText"));
            window.Close(); await control.ResetAsync(); await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TextOnlyPublicSubmissionKeepsAllOptionsAndImperativeSelectionRemainsCommitted()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreatePowerUser();
            var control = new AgentSessionView { Session = session };
            var submitted = new TurnInlayPromptSubmission("text only", [])
            { Agent = "plan", Model = new("fixture", "model", null), Variant = null, Delivery = TurnInlayPromptDelivery.Queue };
            await control.SubmitPromptAsync(submitted);
            Assert.Equal(submitted, session.LastPromptSubmission);
            await control.SetAgentAsync("plan");
            await control.SetModelAsync(new("fixture", "committed", "high"));
            Assert.Equal("plan", session.LastSelectedAgent);
            Assert.Equal("committed", control.CurrentRunTarget!.Model.ModelId);
            Assert.Equal("high", control.CurrentRunTarget.Model.Variant);
            Assert.Equal("committed", Assert.IsType<AgentSessionViewViewModel>(control.DataContext).DraftModel!.ModelId);
            await control.ResetAsync(); await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LocalFileIntakeAndKeyboardRecallResendCapturedBytesAfterOriginalChange(bool delete)
    {
        await _session.Dispatch(async () =>
        {
            using var directory = TemporaryDirectory.Create();
            var path = Path.Combine(directory.Path, "original.txt");
            await File.WriteAllTextAsync(path, "captured bytes");
            var session = FakeSession.CreatePowerUser();
            var control = new AgentSessionView { Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show(); await WaitForLayoutAsync(3);
            using var item = await window.StorageProvider.TryGetFileFromPathAsync(path);
            Assert.NotNull(item);
            var capture = (Task<TurnInlayPromptAttachment?>)typeof(AgentSessionView).GetMethod("TryCreateAttachmentFromStorageItemAsync", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [item])!;
            var attachment = (await capture)!;
            Assert.True(attachment.IsHostLocal);
            Assert.Equal(new Uri(path).AbsoluteUri, attachment.SourceUri);
            Assert.Equal("data:text/plain;base64,Y2FwdHVyZWQgYnl0ZXM=", attachment.Url);
            var draft = new TurnInlayEditablePrompt("", [TurnInlayEditablePrompts.File(attachment)]);
            control.SetDraft(draft);
            await InvokeNonPublicTaskHandlerAsync(control, "SubmitComposerDraftAsync");
            if (delete) File.Delete(path); else await File.WriteAllTextAsync(path, "changed bytes");
            control.FocusComposer();
            await PressComposerKeyAsync(window, Key.Up);
            Assert.True(TurnInlayEditablePrompts.Equal(draft, control.GetDraft()));
            await InvokeNonPublicTaskHandlerAsync(control, "SubmitComposerDraftAsync");
            Assert.Equal(draft.Parts, session.LastPromptSubmission!.Parts);
            Assert.Equal(2, session.SubmitAsyncCallCount);
            control.SetDraft(new("", [new TurnInlayPromptSkillPart("skill-only")]));
            await InvokeNonPublicTaskHandlerAsync(control, "SubmitComposerDraftAsync");
            Assert.Equal("skill-only", Assert.IsType<TurnInlayPromptSkillPart>(Assert.Single(session.LastPromptSubmission.Parts)).Id);
            window.Close(); await control.ResetAsync(); await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(TurnInlayRuntimeActionKind.Undo, false)]
    [InlineData(TurnInlayRuntimeActionKind.Fork, false)]
    [InlineData(TurnInlayRuntimeActionKind.Undo, true)]
    public async Task HeldRestorationAppendsThenCurrentDraftOrSeedsForkWithoutChangingSource(TurnInlayRuntimeActionKind action, bool retire)
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateRich();
            session.Capabilities = session.Capabilities with
            { SupportsRuntimeActions = true, RuntimeActions = [new(action, action.ToString())] };
            session.RuntimeActionRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);
            session.RuntimeActionRestoredPrompt = ContinuityDraft();
            var control = new AgentSessionView { Session = session };
            TurnInlaySessionNavigationRequest? navigation = null;
            control.SessionNavigationRequested += (_, args) => navigation = args.Request;
            control.SetDraft(ContinuityDraft("old "));
            var pending = control.ExecuteRuntimeActionAsync(new TurnInlayRuntimeActionInvocation(action) { SourceMessageId = "msg-retained" });
            await WaitUntilAsync(() => session.RuntimeActionCallCount == 1, TimeSpan.FromSeconds(2));
            var newer = ContinuityDraft("then-current 😀 "); control.SetDraft(newer);
            if (retire) await control.ResetAsync();
            session.RuntimeActionRelease.SetResult(true); await pending;
            Assert.Equal("msg-retained", session.LastRuntimeActionSourceMessageId);
            Assert.True(TurnInlayEditablePrompts.Equal(action == TurnInlayRuntimeActionKind.Undo && !retire
                ? TurnInlayEditablePrompts.Append(newer, session.RuntimeActionRestoredPrompt) : newer, control.GetDraft()));
            if (action == TurnInlayRuntimeActionKind.Fork)
            {
                Assert.Equal("ses-fork", navigation!.Target.SessionId);
                Assert.True(TurnInlayEditablePrompts.Equal(session.RuntimeActionRestoredPrompt, navigation.DraftSeed));
            }
            else Assert.Null(navigation);
            await control.ResetAsync(); await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    private static TurnInlayEditablePrompt ContinuityDraft(string prefix = "😀 ") => new(prefix + "@same @same", [
        new TurnInlayPromptSkillPart("skill-one", new("@same", prefix.Length, prefix.Length + 5)),
        new TurnInlayPromptSkillPart("skill-two", new("@same", prefix.Length + 6, prefix.Length + 11)),
        new TurnInlayPromptAgentMentionPart("agent-id"),
        new TurnInlayPromptFilePart("data:text/plain;base64,Y2FwdHVyZWQ=", "text/plain", "original.txt")
        { SourceUri = "file:///fixture/original.txt", IsHostLocal = true, Description = "captured file" },
    ]);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HeldRichSubmitPreservesNewerTargetPayloadAndNativeEcho(bool fail)
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateRich();
            session.SubmitStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
            session.SubmitRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);
            if (fail) session.SubmitException = new InvalidOperationException("fixture rejection");
            var control = new AgentSessionView { Session = session };
            var vm = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
            var committed = control.CurrentRunTarget;
            var first = new TurnInlayModelSelection("fixture", "first", null);
            vm.SelectDraftModel(first);
            var draft = ContinuityDraft();
            control.SetDraft(draft);
            var submit = InvokeNonPublicTaskHandlerAsync(control, "SubmitComposerDraftAsync");
            await session.SubmitStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
            Assert.Equal(first, session.LastPromptSubmission!.Model);
            Assert.Null(session.LastPromptSubmission.Variant);
            Assert.True(TurnInlayEditablePrompts.Equal(draft, new(session.LastPromptSubmission.Text, session.LastPromptSubmission.Parts)));
            var newer = ContinuityDraft("new 😀 ");
            control.SetDraft(newer);
            var next = new TurnInlayModelSelection("fixture", "next", "high");
            vm.SelectDraftModel(next);
            session.SetStateForTest(TurnInlaySessionState.Ready, "echo", TurnInlaySessionChangeKind.Capabilities);
            await WaitForLayoutAsync(2);
            Assert.Equal(committed, control.CurrentRunTarget);
            Assert.Equal(next, vm.DraftModel);
            session.SubmitRelease.SetResult(true);
            if (fail) await Assert.ThrowsAsync<InvalidOperationException>(() => submit);
            else await submit;
            Assert.True(TurnInlayEditablePrompts.Equal(newer, control.GetDraft()));
            session.SetStateForTest(TurnInlaySessionState.Ready, "late echo", TurnInlaySessionChangeKind.Capabilities);
            await WaitForLayoutAsync(2);
            Assert.Equal(next, vm.DraftModel);
            Assert.Null(session.LastSelectedModel);
            Assert.Null(session.LastSelectedAgent);
            await control.ResetAsync(); await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HeldStartupCapturesRichDraftAndTargetBeforeAwait()
    {
        await _session.Dispatch(async () =>
        {
            using var workspace = TemporaryDirectory.Create();
            var session = FakeSession.CreateRich();
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var control = new AgentSessionView { WorkspacePath = workspace.Path };
            SetNonPublicField(control, "_startBuiltInSessionAsync",
                new Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions, CancellationToken, Task<ITurnInlaySession>>(async (_, _, _, _) =>
                { entered.SetResult(); await release.Task; return session; }));
            var vm = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
            vm.SelectDraftAgent(new("agent-id", "same", TurnInlayAgentMode.Primary, true, false));
            var target = new TurnInlayModelSelection("fixture", "captured", null);
            vm.SelectDraftModel(target);
            var draft = ContinuityDraft(); control.SetDraft(draft);
            var submit = InvokeNonPublicTaskHandlerAsync(control, "SubmitComposerDraftAsync");
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(2));
            var newer = ContinuityDraft("later 😀 "); control.SetDraft(newer);
            vm.SelectDraftModel(target with { ModelId = "later" });
            release.SetResult(); await submit;
            Assert.Equal(target, session.LastPromptSubmission!.Model);
            Assert.Equal("agent-id", session.LastPromptSubmission.Agent);
            Assert.True(TurnInlayEditablePrompts.Equal(draft, new(session.LastPromptSubmission.Text, session.LastPromptSubmission.Parts)));
            Assert.True(TurnInlayEditablePrompts.Equal(newer, control.GetDraft()));
            Assert.Equal("later", vm.DraftModel!.ModelId);
            await control.ResetAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PerAgentDraftMemoryAndNonSubmittingActionsNeverAcknowledgeTarget()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreatePowerUser();
            session.Capabilities = session.Capabilities with
            {
                SupportsRuntimeActions = true,
                RuntimeActions = [new(TurnInlayRuntimeActionKind.Compact, "Compact")],
            };
            var control = new AgentSessionView { Session = session };
            var vm = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
            var a = new TurnInlayAgentOption("a", "same", TurnInlayAgentMode.Primary, true, false);
            var b = a with { Name = "b" };
            vm.SelectDraftAgent(a); vm.SelectDraftModel(new("fixture", "a", "high"));
            vm.SelectDraftAgent(b); vm.SelectDraftModel(new("fixture", "b", null));
            vm.SelectDraftAgent(a); Assert.Equal("high", vm.DraftModel!.Variant);
            vm.SelectDraftAgent(b); Assert.Null(vm.DraftModel!.Variant);
            foreach (var text in new[] { "", "/compact" })
            {
                control.SetDraftText(text);
                await InvokeNonPublicTaskHandlerAsync(control, "SubmitComposerDraftAsync");
                session.SetStateForTest(TurnInlaySessionState.Ready, "echo", TurnInlaySessionChangeKind.Capabilities);
                await WaitForLayoutAsync(2);
                Assert.Equal("b", vm.DraftAgent);
                Assert.Equal("b", vm.DraftModel!.ModelId);
            }
            Assert.Null(session.LastSelectedModel);
            Assert.Null(session.LastSelectedAgent);
            await control.ResetAsync(); await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData("ordinary")]
    [InlineData("active")]
    [InlineData("command")]
    public async Task RichEditorIdentitySurvivesEditSubmissionRecallAndAppend(string route)
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreatePowerUser();
            if (route == "active")
            {
                session.Capabilities = session.Capabilities with { SupportsActiveRunPromptFollowUp = true };
                session.SetStateForTest(TurnInlaySessionState.Running, "Running");
            }
            var control = new AgentSessionView { Session = session };
            var prefix = route == "command" ? "/review 😀 " : "😀 ";
            // This fixture uses the mock headless shaper. Real Unicode caret/keyboard
            // recall and multiline append live in PromptContinuityShapingTests.
            control.SetDraft(ContinuityDraft(prefix));
            var editor = control.FindControl<TextBox>("ComposerTextBox")!;
            editor.Text = prefix + "文 @same @same";
            var edited = control.GetDraft();
            Assert.Equal(prefix.Length + 2, TurnInlayEditablePrompts.Mention(edited.Parts[0])!.Start);
            await InvokeNonPublicTaskHandlerAsync(control, "SubmitComposerDraftAsync");
            if (route == "command")
            {
                Assert.Equal("😀 文 @same @same", session.LastCommandInvocation!.Arguments);
                Assert.Equal(TurnInlayEditablePrompts.ForCommand(edited, 8), session.LastCommandInvocation.Parts);
            }
            else
            {
                var sent = route == "active" ? session.LastActiveRunPromptSubmission : session.LastPromptSubmission;
                Assert.NotNull(sent);
                Assert.True(TurnInlayEditablePrompts.Equal(edited, new(sent.Text, sent.Parts)));
            }
            var recalled = Assert.Single(control.GetPromptHistory());
            Assert.True(TurnInlayEditablePrompts.Equal(edited, recalled));
            control.SetDraft(recalled);
            control.AppendDraft(ContinuityDraft());
            var appended = control.GetDraft();
            Assert.Equal(edited.Text + "\n\n😀 @same @same", appended.Text);
            Assert.Equal(edited.Text.Length + 5, TurnInlayEditablePrompts.Mention(appended.Parts[4])!.Start);
            Assert.Equal("skill-one", Assert.IsType<TurnInlayPromptSkillPart>(appended.Parts[0]).Id);
            Assert.Equal("skill-two", Assert.IsType<TurnInlayPromptSkillPart>(appended.Parts[1]).Id);
            await control.ResetAsync(); await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }
}
