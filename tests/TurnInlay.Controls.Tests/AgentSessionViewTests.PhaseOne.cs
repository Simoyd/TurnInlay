using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using TurnInlay.Core;

namespace TurnInlay.Controls.Tests;

public sealed partial class AgentSessionViewTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NativeNoticeGroupingDisclosureKeyboardCopyAndFocusMatchSelectedHistory(bool selected)
    {
        await _session.Dispatch(async () =>
        {
            TurnInlayMessage Notice(string id, string path, string body) => CreateTestMessage(id, TurnInlayMessageRole.System, [new TurnInlayTextMessagePart(body)]) with
            { Metadata = new(null, null) { Notice = new(TurnInlayNativeNoticeKind.InstructionLoad, "Loaded " + path) { InstructionSources = [path] } } };
            var messages = new[] { Notice("notice-one", "AGENTS.md", "First complete body\n終"), Notice("notice-two", "nested/AGENTS.md", "Second complete body"), Notice("notice-three", "AGENTS.md", "Third body, same file") };
            var session = FakeSession.CreateRich();
            var descriptor = CreateCompactionRegionDescriptor("notice-one", "compact", 3, 3, "summary", "Earlier instructions");
            session.Messages = selected ? [] : messages;
            if (selected)
            {
                session.TranscriptBaseline = new([descriptor]);
                session.Capabilities = session.Capabilities with { SupportsCompactionRecall = true };
                session.CompactionRegionResult = new(descriptor, TurnInlayCompactionRegionBodyStatus.Complete, messages);
            }
            var control = new AgentSessionView { Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show(); await WaitForTranscriptAsync(control);
            if (selected)
            {
                var summary = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(ReadViewModelMessages(control).First())), "CompactionSummary");
                InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = summary }, new RoutedEventArgs(Button.ClickEvent));
                await WaitUntilAsync(() => window.GetVisualDescendants().OfType<Button>().Any(b => b.Name == "WorkingDetailToggleButton" && b.IsEffectivelyVisible), TimeSpan.FromSeconds(2));
            }
            var group = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "WorkingDetailToggleButton" && b.IsEffectivelyVisible);
            Assert.Contains("Loaded 2 instruction files", group.GetVisualDescendants().OfType<TextBlock>().Select(b => b.Text));
            group.Focus(); window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            await WaitForTranscriptAsync(control);
            var toggles = window.GetVisualDescendants().OfType<Button>().Where(b => b.Name == "GeneratedContextToggleButton" && b.IsEffectivelyVisible).ToArray();
            Assert.Equal(3, toggles.Length);
            Assert.Equal(new[] { "notice-one", "notice-two", "notice-three" }, toggles.Select(b => ((TurnInlayGeneratedContextViewItem)b.CommandParameter!).MessageId));
            var scroll = GetTranscriptScrollViewer(control);
            var offset = scroll.Offset;
            toggles[0].Focus();
            window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            await WaitForLayoutAsync(4);
            Assert.True(toggles[0].IsFocused);
            var detail = (TurnInlayGeneratedContextViewItem)toggles[0].CommandParameter!;
            Assert.True(detail.IsExpanded);
            Assert.Equal("First complete body\n終", detail.ExpandedText);
            Assert.Equal(offset, scroll.Offset);
            var copy = window.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && ReferenceEquals(b.CommandParameter, detail) && !ReferenceEquals(b, toggles[0]));
            copy.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(3);
            Assert.Equal("First complete body\n終", await window.Clipboard!.TryGetTextAsync());
            window.Close(); await control.ResetAsync(); await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData("application/pdf", ".pdf", 0, false, true)]
    [InlineData("image/png", ".png", 1, true)]
    [InlineData("text/plain", ".txt", 2, false)]
    [InlineData("application/x-unknown", ".bin", 3, true)]
    public async Task RetainedCopyProductionDispatchPreservesBytesAndHandoffLifetime(string mime, string suffix, int route, bool tool, bool selected = false)
    {
        await _session.Dispatch(async () =>
        {
            byte[] bytes = [0, 1, 2, 13, 10, 127, 255];
            var originalRoot = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "copy-source-" + Guid.NewGuid().ToString("N"))).FullName;
            var original = Path.Combine(originalRoot, "original");
            await File.WriteAllBytesAsync(original, bytes);
            var native = new TurnInlayRetainedFile(Convert.ToBase64String(bytes), mime, "../../unsafe.exe") { SourceUri = new Uri(original).AbsoluteUri };
            await File.WriteAllTextAsync(original, "changed original after native capture");
            if (tool) File.Delete(original);
            var file = new TurnInlayFileMessagePart("", mime, "../../unsafe.exe") { RetainedFile = native };
            var session = FakeSession.CreateRich();
            session.Messages = [session.Messages[0] with { Parts = tool
                ? [new TurnInlayToolMessagePart("call-copy", "read", TurnInlayToolStatus.Completed, "Read fixture", "output", null) { ResultContent = [new TurnInlayTextMessagePart("before"), file, new TurnInlayTextMessagePart("after")] }]
                : [file] }];
            if (selected)
            {
                var retained = session.Messages;
                session.Messages = [];
                var descriptor = CreateCompactionRegionDescriptor(retained[0].Id, "compact-copy", 1, 1, "summary-copy", "Earlier file");
                session.TranscriptBaseline = new([descriptor]);
                session.Capabilities = session.Capabilities with { SupportsCompactionRecall = true };
                session.CompactionRegionResult = new(descriptor, TurnInlayCompactionRegionBodyStatus.Complete, retained);
            }
            var bridge = new CountingPendingHostBridge();
            var control = new AgentSessionView { Session = session, HostBridge = route == 2 ? bridge : null,
                RuntimeConfiguration = new TurnInlayRuntimeConfiguration { AcquisitionKind = TurnInlayRuntimeAcquisitionKind.ManagedWsl, WorkspacePath = "/fixture" } };
            var defaults = CaptureDefaultExternalOpens(control);
            var events = new List<TurnInlayExternalOpenRequest>();
            if (route != 0) control.ExternalOpenRequested += (_, e) =>
            {
                events.Add(e.Request);
                Assert.Equal(route == 2, e.HandledByHostBridge);
                if (route == 3) throw new IOException("Fixture callback launched then threw");
            };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var copies = new List<string>();
            try
            {
                window.Show(); await WaitForTranscriptAsync(control);
                if (selected)
                {
                    var summary = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(ReadViewModelMessages(control).First())), "CompactionSummary");
                    InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = summary }, new RoutedEventArgs(Button.ClickEvent));
                    await WaitForTranscriptAsync(control);
                }
                if (tool)
                {
                    FindToolDetailToggle(window, "read")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await WaitForLayoutAsync(3);
                }
                var button = window.GetVisualDescendants().OfType<Button>().Single(b => b.CommandParameter is TurnInlayExternalTargetViewItem { RetainedFile: not null } && b.IsEffectivelyVisible);
                for (var i = 0; i < 2; i++)
                {
                    // This is the production activation, with only the existing OS boundary recorded.
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await WaitUntilAsync(() => (route == 0 ? defaults.Count : events.Count) == i + 1, TimeSpan.FromSeconds(2));
                    await WaitForLayoutAsync(2);
                    var request = route == 0 ? defaults[^1] : events[^1];
                    copies.Add(request.Target);
                    Assert.True(request.IsHostLocalRetainedCopy);
                    Assert.Equal(tool ? "call-copy" : null, request.ToolCallId);
                    Assert.Equal("unsafe.exe", request.Title);
                    Assert.Equal("attachment" + suffix, Path.GetFileName(request.Target));
                    Assert.StartsWith("turninlay-attachment-", Path.GetFileName(Path.GetDirectoryName(request.Target)));
                    Assert.DoesNotContain(native.Base64!, request.Target);
                    Assert.Equal(bytes, await File.ReadAllBytesAsync(request.Target));
                    await File.WriteAllTextAsync(request.Target, "external edit");
                }
                Assert.NotEqual(copies[0], copies[1]);
                Assert.Equal(Convert.ToBase64String(bytes), native.Base64);
                if (tool) Assert.False(File.Exists(original));
                else Assert.Equal("changed original after native capture", await File.ReadAllTextAsync(original));
                Assert.Equal(route == 0 ? 2 : 0, defaults.Count);
                Assert.Equal(route == 2 ? 2 : 0, bridge.ExternalOpenRequestCount);
                if (route == 3) Assert.DoesNotContain(native.Base64!, ReadStringProperty(control.DataContext!, "ErrorText"));
                await control.ResetAsync();
                Assert.All(copies, path => Assert.True(File.Exists(path)));
            }
            finally
            {
                window.Close(); await control.ResetAsync(); await session.DisposeAsync();
                foreach (var path in copies) Directory.Delete(Path.GetDirectoryName(path)!, true);
                Directory.Delete(originalRoot, true);
            }
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData("cancel")]
    [InlineData("source")]
    [InlineData("malformed")]
    [InlineData("unavailable")]
    public async Task RetainedCopyRejectsUnusableOrRetiredSourceWithoutDispatchOrOwnedPartials(string scenario)
    {
        await _session.Dispatch(async () =>
        {
            var payload = scenario == "unavailable" ? null : scenario == "malformed" ? "data:SECRET_MALFORMED" : "cHJpc3RpbmU=";
            var file = new TurnInlayFileMessagePart("", "text/plain", "data:SECRET_NAME") { RetainedFile = new(payload, "text/plain", "data:SECRET_NAME") };
            var session = FakeSession.CreateRich(); session.Messages = [session.Messages[0] with { Parts = [file] }];
            var control = new AgentSessionView { Session = session };
            var opens = CaptureDefaultExternalOpens(control);
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show(); await WaitForTranscriptAsync(control);
            var button = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "FilePartBlock" && b.IsEffectivelyVisible);
            var before = Directory.GetDirectories(Path.GetTempPath(), "turninlay-attachment-*").Order().ToArray();
            Assert.Equal("Attachment", ((TurnInlayExternalTargetViewItem)button.CommandParameter!).DisplayName);
            if (scenario == "unavailable")
            {
                Assert.False(button.IsEnabled);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            else
            {
                if (scenario == "source") control.MessageInvoked += (_, _) => session.Messages = [];
                var opening = InvokeNonPublicTaskHandlerAsync(control, "OpenRetainedFileAsync", button.CommandParameter);
                if (scenario == "cancel") { await control.ResetAsync(); await opening; }
                else
                {
                    var error = await Assert.ThrowsAnyAsync<Exception>(() => opening);
                    Assert.DoesNotContain("SECRET", error.ToString());
                    Assert.DoesNotContain(payload!, error.ToString());
                }
            }
            await WaitForLayoutAsync(3);
            Assert.Empty(opens);
            Assert.Equal(before, Directory.GetDirectories(Path.GetTempPath(), "turninlay-attachment-*").Order().ToArray());
            window.Close(); await control.ResetAsync(); await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(false, false, "", false)]
    [InlineData(false, false, "Use a narrower change", true)]
    [InlineData(true, false, "", true)]
    [InlineData(true, false, "Use a narrower change", false)]
    [InlineData(false, true, "Manager correction", false)]
    [InlineData(true, true, "", true)]
    public async Task ChildRejectUsesOneCapturedFeedbackCard(bool routed, bool manager, string feedback, bool keyboard)
    {
        await _session.Dispatch(async () =>
        {
            var session = routed ? FakeSession.CreateWithRoutedChildApproval("parent", "child", "ask") : FakeSession.CreateWithApproval("child", "ask");
            var request = (routed ? session.RoutedPendingApproval : session.PendingApproval)! with
            { IsChildOwned = true, SavePatterns = ["src/**"], Explanation = "Edit the fixture" };
            session.SetApprovalForFeedbackTest(request, routed);
            var control = new AgentSessionView { Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show(); await WaitForLayoutAsync(4);
            if (manager)
            {
                await OpenSessionMenuAsync(control);
                control.FindControl<Button>("ManageApprovalsButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await WaitForLayoutAsync(3);
                var button = control.FindControl<Grid>("ApprovalsManagerOverlay")!.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && Equals(b.Content, "Reject"));
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            else control.FindControl<Button>("ApprovalRejectButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);
            var editor = control.FindControl<TextBox>("ApprovalFeedbackEditor")!;
            Assert.True(editor.IsEffectivelyVisible);
            Assert.True(editor.IsFocused);
            Assert.False(control.FindControl<Grid>("ApprovalsManagerOverlay")!.IsVisible);
            Assert.Equal(0, session.ApprovalDecisionCount + session.RoutedApprovalDecisionCount);
            editor.Text = feedback;
            if (keyboard) window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
            else window.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && Equals(b.Content, "Confirm rejection")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => session.ApprovalDecisionCount + session.RoutedApprovalDecisionCount == 1, TimeSpan.FromSeconds(2));
            var decision = (routed ? session.LastRoutedApprovalDecision : session.LastApprovalDecision)!;
            Assert.Equal("ask", decision.RequestId);
            Assert.Equal(TurnInlayApprovalReply.Reject, decision.Reply);
            Assert.Equal(string.IsNullOrWhiteSpace(feedback) ? null : feedback, decision.Message);
            window.Close(); await control.ResetAsync(); await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData("cancel")]
    [InlineData("escape")]
    [InlineData("save")]
    [InlineData("explanation")]
    [InlineData("owner")]
    [InlineData("retire")]
    public async Task ChildFeedbackCannotReplyAfterCancellationOrRequestReplacement(string change)
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateWithApproval("child", "ask");
            var request = session.PendingApproval! with { IsChildOwned = true, SavePatterns = ["src/**"], Explanation = "Original" };
            session.SetApprovalForFeedbackTest(request, false);
            var control = new AgentSessionView { Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show(); await WaitForLayoutAsync(4);
            control.FindControl<Button>("ApprovalRejectButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(3);
            var editor = control.FindControl<TextBox>("ApprovalFeedbackEditor")!;
            editor.Text = "stale correction";
            if (change == "escape") window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            else if (change == "cancel") window.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && Equals(b.Content, "Cancel")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            else if (change == "retire") await control.ResetAsync();
            else session.SetApprovalForFeedbackTest(change switch
            {
                "save" => request with { SavePatterns = ["other/**"] },
                "explanation" => request with { Explanation = "Replacement" },
                _ => request with { SessionId = "different-child" },
            }, false);
            await WaitForLayoutAsync(4);
            Assert.False(editor.IsEffectivelyVisible);
            InvokeNonPublicHandler(control, "OnApprovalFeedbackConfirmClick", null, new RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(3);
            Assert.Equal(0, session.ApprovalDecisionCount + session.RoutedApprovalDecisionCount);
            if (change is "cancel" or "escape") Assert.True(control.FindControl<Button>("ApprovalRejectButton")!.IsFocused);
            window.Close(); await control.ResetAsync(); await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }
}
