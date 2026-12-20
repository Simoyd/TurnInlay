using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.VisualTree;
using TurnInlay.Core;

namespace TurnInlay.Controls.Tests;

public sealed partial class AgentSessionViewTests
{
    [Fact]
    public async Task RetryReplacementPreservesDisclosureKeyboardFocusSelectionAndCopy()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var marker = new TurnInlayRetryMessagePart("keyboard-boundary", 1, 5, new("APIError", "Connection interrupted", false), now, null, null);
            var source = CreateTestMessage("keyboard-source", TurnInlayMessageRole.Assistant,
                [new TurnInlayReasoningMessagePart("**First**\n\nFirst body"), marker,
                 new TurnInlayReasoningMessagePart("**Second**\n\nSecond body")]);
            var fake = FakeSession.CreateRich();
            fake.Messages = [source];
            var control = new AgentSessionView { Session = fake };
            var window = new Window { Width = 360, Height = 700, Content = control };
            try
            {
                window.Show(); await WaitForTranscriptAsync(control);
                await WaitForLayoutAsync(4);
                var toggle = control.GetVisualDescendants().OfType<Button>().Last(button => button.Name == "ReasoningDetailToggleButton" && button.IsEffectivelyVisible);
                Assert.True(toggle.Focus());
                toggle.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
                await WaitForLayoutAsync(3);
                var reasoning = Assert.IsType<TurnInlayReasoningViewItem>(toggle.CommandParameter);
                Assert.True(reasoning.IsExpanded);
                fake.Messages = [source with { Parts = [source.Parts[0], marker with { StartedAt = now, Disposition = TurnInlayRetryDisposition.Completed }, source.Parts[2]] }];
                fake.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
                await WaitForLayoutAsync(4);
                var updated = control.GetVisualDescendants().OfType<Button>().Last(button => button.Name == "ReasoningDetailToggleButton" && button.IsEffectivelyVisible);
                Assert.True(updated.IsFocused);
                Assert.Equal(reasoning.ExpansionKey, Assert.IsType<TurnInlayReasoningViewItem>(updated.CommandParameter).ExpansionKey);
                Assert.True(((TurnInlayReasoningViewItem)updated.CommandParameter!).IsExpanded);
                var body = Assert.Single(control.GetVisualDescendants().OfType<SelectableTextBlock>(), block => block.IsEffectivelyVisible && block.Text == "Second body");
                body.SelectAll();
                Assert.Equal("Second body", body.SelectedText);
                var copy = Assert.Single(control.GetVisualDescendants().OfType<Button>(), button => button.Name == "ReasoningCopyButton" && button.IsEffectivelyVisible);
                copy.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                await WaitForLayoutAsync(3);
                Assert.NotNull(window.Clipboard);
                Assert.Equal("**Second**\n\nSecond body", await window.Clipboard.TryGetTextAsync());
                updated.Focus();
                updated.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Space, PhysicalKey = PhysicalKey.Space });
                updated.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Space, PhysicalKey = PhysicalKey.Space });
                await WaitForLayoutAsync(3);
                Assert.False(((TurnInlayReasoningViewItem)updated.CommandParameter!).IsExpanded);
            }
            finally { window.Close(); await fake.DisposeAsync(); }
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RetryBoundaryInsertionPreservesReaderAnchorOrBottomFollow(bool readingAbove)
    {
        await _session.Dispatch(async () =>
        {
            var fake = FakeSession.CreateLongTranscriptWithMarkdownTail(20);
            var control = new AgentSessionView { Session = fake };
            var window = new Window { Width = 360, Height = 480, Content = control };
            try
            {
                window.Show(); await WaitForTranscriptAsync(control);
                await WaitForLayoutAsync(4);
                var scroll = control.FindControl<ScrollViewer>("TranscriptScrollViewer")!;
                await WaitUntilAsync(() => IsAtScrollBottom(scroll), TimeSpan.FromSeconds(2));
                if (readingAbove)
                {
                    InvokeNonPublicHandler(control, "BeginTranscriptUserScrollInput");
                    scroll.Offset = new Avalonia.Vector(0, (scroll.Extent.Height - scroll.Viewport.Height) * 0.35);
                    await WaitForLayoutAsync(2);
                    InvokeNonPublicHandler(control, "EndTranscriptUserScrollInput");
                    await WaitForLayoutAsync(4);
                }
                var offset = scroll.Offset.Y;
                var extent = scroll.Extent.Height;
                var tail = fake.Messages[^1];
                var now = DateTimeOffset.UtcNow;
                fake.Messages = [.. fake.Messages.SkipLast(1), tail with
                {
                    Parts = [.. tail.Parts,
                        new TurnInlayRetryMessagePart("scroll-boundary", 1, 5, new("APIError", "Connection interrupted", false), now, now, TurnInlayRetryDisposition.Completed),
                        new TurnInlayTextMessagePart(CreateMultilineText("retry output", 20))],
                }];
                fake.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
                await WaitUntilAsync(() => scroll.Extent.Height > extent, TimeSpan.FromSeconds(2));
                await WaitForLayoutAsync(4);
                if (readingAbove)
                {
                    Assert.False(IsAtScrollBottom(scroll));
                    Assert.InRange(scroll.Offset.Y, offset - 2, offset + 2);
                }
                else Assert.True(IsAtScrollBottom(scroll));
            }
            finally { window.Close(); await fake.DisposeAsync(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RetryStreamingMarkdownAcceptsOnlyItsVisualSlotAndRetiresRemovedAttempt()
    {
        await _session.Dispatch(async () =>
        {
            var renderer = new ControlledControlMarkdownRenderer();
            var fake = FakeSession.CreateWithState(TurnInlaySessionState.Running, "Responding");
            fake.Capabilities = fake.Capabilities with { SupportsMarkdown = true };
            var now = DateTimeOffset.UtcNow;
            var marker = new TurnInlayRetryMessagePart("stream-boundary", 1, 5, new("APIError", "Connection interrupted", false), now, now, null);
            var source = CreateTestMessage("stream-source", TurnInlayMessageRole.Assistant,
                [new TurnInlayTextMessagePart("closed first attempt"), marker, new TurnInlayTextMessagePart("# retry A", TurnInlayTextFormat.Markdown)]);
            fake.Messages = [source];
            var control = new AgentSessionView(renderer.Render) { Session = fake };
            await using var mount = MountControlForPresentation(control, fake);
            try
            {
                var renderA = await renderer.WaitForStartAsync("# retry A");
                await WaitUntilAsync(() => ReadViewModelMessages(control).Count() == 2, TimeSpan.FromSeconds(2));
                var attempts = ReadViewModelMessages(control).ToArray();
                Assert.Equal(2, attempts.Length);
                var slotId = ReadProperty<string>(attempts[1], "Id");
                Assert.NotEqual(source.Id, slotId);
                Assert.Empty(ReadBlocks(attempts[1]));
                renderA.Complete();
                await WaitUntilAsync(() => ReadBlocks(attempts[1]).Any(block => ReadStringProperty(block, "DisplayText") == "retry A"), TimeSpan.FromSeconds(2));
                fake.Messages = [source with { Parts = [source.Parts[0], marker, new TurnInlayTextMessagePart("# retry B", TurnInlayTextFormat.Markdown)] }];
                fake.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
                var renderB = await renderer.WaitForStartAsync("# retry B");
                Assert.Same(attempts[0], ReadViewModelMessages(control).First());
                Assert.Contains(ReadBlocks(attempts[1]), block => ReadStringProperty(block, "DisplayText") == "retry A");
                fake.Messages = [];
                fake.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
                await WaitForLayoutAsync(4);
                renderB.Complete();
                await renderer.ReleaseAllAndDrainAsync();
                await WaitForLayoutAsync(4);
                Assert.Empty(ReadViewModelMessages(control));
            }
            finally { await renderer.ReleaseAllAndDrainAsync(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task OpenedRetryHistoryKeepsSeparateAttemptsAndReadOnlySourceActions()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var failure = new TurnInlayMessageFailure("APIError", "Connection interrupted", false);
            var source = CreateTestMessage("history-retry", TurnInlayMessageRole.Assistant,
                [new TurnInlayTextMessagePart("first attempt"),
                 new TurnInlayRetryMessagePart("history-boundary", 1, 5, failure, now, now, TurnInlayRetryDisposition.Completed),
                 new TurnInlayReasoningMessagePart("**Second thought**\n\nbody"),
                 new TurnInlayTextMessagePart("second attempt")]) with { AvailableActions = TurnInlayMessageActionAvailability.Copy };
            var descriptor = CreateCompactionRegionDescriptor("compact", "marker", 1, 1, "summary", "Retry history");
            var fake = FakeSession.CreateRich();
            fake.Messages = [];
            fake.TranscriptBaseline = new TurnInlayTranscriptBaseline([descriptor]);
            fake.Capabilities = fake.Capabilities with { SupportsCompactionRecall = true };
            fake.CompactionRegionResult = new TurnInlayCompactionRegionBody(descriptor, TurnInlayCompactionRegionBodyStatus.Complete, [source])
            {
                Rows = [new TurnInlayTranscriptSemanticRow(source.Id, TurnInlayTranscriptSemanticRowKind.Working, source)],
            };
            var control = new AgentSessionView { Session = fake };
            var window = new Window { Width = 360, Height = 700, Content = control };
            try
            {
                window.Show(); await WaitForTranscriptAsync(control);
                await WaitForLayoutAsync(4);
                var summary = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(Assert.Single(ReadViewModelMessages(control)))), "CompactionSummary");
                InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = summary }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                await WaitUntilAsync(() => ReadProperty<IEnumerable<object>>(summary, "Messages").Count() == 2, TimeSpan.FromSeconds(2));
                await WaitForLayoutAsync(4);
                var attempts = ReadProperty<IEnumerable<object>>(summary, "Messages").ToArray();
                Assert.True(ReadProperty<bool>(attempts[0], "CanCopy"));
                Assert.False(ReadProperty<bool>(attempts[1], "CanCopy"));
                Assert.Contains("second attempt", ReadProperty<string>(attempts[0], "PlainText"));
                Assert.All(attempts, item => Assert.False(ReadProperty<bool>(item, "CanFork")));
                Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsEffectivelyVisible && block.Text == "Attempt failed — Retry 1 of 5 started");
                Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => button.IsEffectivelyVisible && AutomationProperties.GetName(button) == "Copy reasoning");
                Assert.Equal(1, fake.SelectedCompactionRegion.Messages.Count);
                Assert.Single(fake.SelectedCompactionRegion.Rows);
            }
            finally { window.Close(); await fake.DisposeAsync(); }
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(360, false)]
    [InlineData(900, true)]
    public async Task SupersededRetryAttemptsRetainNoticesAndOneWholeSourceCopyInsideWorking(int width, bool success)
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var failure = new TurnInlayMessageFailure("APIError", "The connection was interrupted while the provider was generating a response. Partial content is preserved.", false);
            var marker = new TurnInlayRetryMessagePart("retry-boundary", 1, 5, failure, now, now,
                success ? TurnInlayRetryDisposition.Completed : TurnInlayRetryDisposition.Exhausted);
            var source = new TurnInlayMessage("retry-source", TurnInlayMessageRole.Assistant, now,
                [new TurnInlayReasoningMessagePart("[REDACTED]"),
                 new TurnInlayReasoningMessagePart("**Initial thought**") { StartedAt = now, CompletedAt = now.AddSeconds(1) },
                 new TurnInlayTextMessagePart("partial output", TurnInlayTextFormat.Markdown), marker,
                 new TurnInlayReasoningMessagePart("**Second thought**\n\nPreserved reasoning body") { StartedAt = now, CompletedAt = now.AddSeconds(1) },
                 new TurnInlayTextMessagePart("recovered output", TurnInlayTextFormat.Markdown)],
                new TurnInlayMessageMetadata(null, "build") { FinishReason = success ? "stop" : null, CompletedAt = now, Failure = success ? null : failure },
                [], TurnInlayMessageActionAvailability.Copy);
            var fake = FakeSession.CreateRich();
            fake.Messages =
            [
                new("retry-user", TurnInlayMessageRole.User, now.AddSeconds(-1), [new TurnInlayTextMessagePart("Try this")], new(null, null), [], TurnInlayMessageActionAvailability.Copy),
                source,
                new("later-final", TurnInlayMessageRole.Assistant, now.AddSeconds(2), [new TurnInlayTextMessagePart("Later final")], new(null, null) { FinishReason = "stop" }, [], TurnInlayMessageActionAvailability.None),
            ];
            fake.SetSemanticRows((source.Id, success ? TurnInlayTranscriptSemanticRowKind.Final : TurnInlayTranscriptSemanticRowKind.Working, "retry-user"),
                ("later-final", TurnInlayTranscriptSemanticRowKind.Final, "retry-user"));
            var control = new AgentSessionView { Session = fake };
            var window = new Window { Width = width, Height = 700, Content = control };
            try
            {
                window.Show(); await WaitForTranscriptAsync(control);
                await WaitForLayoutAsync(4);
                var messages = ReadViewModelMessages(control).ToArray();
                Assert.Equal(3, messages.Length);
                var working = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(messages[1])), "Working");
                InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = working }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                await WaitForTranscriptAsync(control);
                var attempts = ReadProperty<IEnumerable<object>>(working, "Messages").ToArray();
                Assert.Equal(2, attempts.Length);
                var first = attempts[0];
                var second = attempts[1];
                Assert.Equal("retry-source", ReadProperty<string>(first, "Id"));
                Assert.NotEqual("retry-source", ReadProperty<string>(second, "Id"));
                Assert.Contains("partial output", ReadProperty<string>(first, "PlainText"));
                Assert.Contains("recovered output", ReadProperty<string>(first, "PlainText"));
                Assert.True(ReadProperty<bool>(first, "CanCopy"));
                Assert.False(ReadProperty<bool>(second, "CanCopy"));
                Assert.False(ReadProperty<bool>(second, "CanFork"));
                Assert.False(ReadProperty<bool>(second, "CanRevert"));
                Assert.DoesNotContain(ReadTranscriptBlocks(first), block => ReadEnumName(block, "Kind") == "Working");
                Assert.DoesNotContain(ReadTranscriptBlocks(second), block => ReadEnumName(block, "Kind") == "Working");
                var reasons = new[] { first, second }.SelectMany(ReadTranscriptBlocks)
                    .Where(block => ReadEnumName(block, "Kind") == "Reasoning")
                    .Select(block => ReadProperty<object>(block, "Reasoning")).ToArray();
                Assert.Equal(2, reasons.Length);
                Assert.Equal(TurnInlayTranscriptProjectionKeys.CreateReasoningExpansionKey(source.Id, 1), ReadProperty<string>(reasons[0], "ExpansionKey"));
                Assert.Equal(TurnInlayTranscriptProjectionKeys.CreateReasoningExpansionKey(source.Id, 2), ReadProperty<string>(reasons[1], "ExpansionKey"));
                var labels = window.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsEffectivelyVisible).ToArray();
                Assert.Contains(labels, block => block.Text == "Attempt failed — Retry 1 of 5 started");
                Assert.Equal(!success, labels.Any(block => block.Text == "Prompt failed — stopped after 1 retry"));
                var notice = Assert.Single(labels, block => block.Text == failure.Reason);
                Assert.True(notice.Bounds.Width <= width);
                Assert.IsType<SelectableTextBlock>(notice);
                Assert.Contains(window.GetVisualDescendants().OfType<Control>(), item => (AutomationProperties.GetName(item) ?? "").Contains("Attempt failed", StringComparison.Ordinal));
                var composer = control.FindControl<TextBox>("ComposerTextBox");
                Assert.NotNull(composer);
                composer.Focus();
                fake.Messages = fake.Messages.Select(message => message.Id == source.Id
                    ? source with { Parts = source.Parts.Select(part => part is TurnInlayRetryMessagePart retry ? retry with { Disposition = TurnInlayRetryDisposition.Stopped } : part).ToArray() }
                    : message).ToArray();
                fake.SetSemanticRows((source.Id, success ? TurnInlayTranscriptSemanticRowKind.Final : TurnInlayTranscriptSemanticRowKind.Working, "retry-user"),
                    ("later-final", TurnInlayTranscriptSemanticRowKind.Final, "retry-user"));
                fake.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
                await WaitForLayoutAsync(4);
                Assert.True(composer.IsFocused);
                Assert.NotNull(((AgentSessionViewViewModel)control.DataContext!).GetMessage(ReadProperty<string>(second, "Id")));
            }
            finally { window.Close(); await fake.DisposeAsync(); }
            return true;
        }, CancellationToken.None);
    }
}
