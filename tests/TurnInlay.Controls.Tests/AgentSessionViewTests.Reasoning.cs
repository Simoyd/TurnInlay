using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.VisualTree;
using TurnInlay.Core;

namespace TurnInlay.Controls.Tests;

public sealed partial class AgentSessionViewTests
{
    [Theory]
    [InlineData("**Investigating diagnostics**\n\nDetails.\n\n**Later**\n\nMore.", "Investigating diagnostics", "Details.\n\n**Later**\n\nMore.")]
    [InlineData("**Title only**", "Title only", "")]
    [InlineData("**CRLF title**\r\n\r\n    indented\r\n", "CRLF title", "    indented")]
    [InlineData("**Important:** keep this in the body.", null, "**Important:** keep this in the body.")]
    [InlineData("**   **\n\nBody after empty title.", null, "Body after empty title.")]
    [InlineData("Details only.", null, "Details only.")]
    public void ReasoningPresentationUsesConservativeLeadingTitleGrammar(string source, string? expectedTitle, string expectedBody)
    {
        var presentation = TurnInlayReasoningPresentation.Create(new TurnInlayReasoningMessagePart(source));

        Assert.NotNull(presentation);
        Assert.Equal(expectedTitle, presentation!.Title);
        Assert.Equal(expectedBody, presentation.BodyText);
        Assert.Equal(source, presentation.SourceText);
    }

    [Theory]
    [InlineData(0, "0ms")]
    [InlineData(72, "72ms")]
    [InlineData(999, "999ms")]
    [InlineData(1_000, "1.0s")]
    [InlineData(13_700, "13.7s")]
    [InlineData(60_000, "1m 0s")]
    [InlineData(3_600_000, "1h 0m")]
    [InlineData(86_400_000, "1d 0h")]
    [InlineData(93_600_000, "1d 2h")]
    public void ReasoningDurationUsesInvariantCliGrammar(long milliseconds, string expected)
    {
        var start = DateTimeOffset.FromUnixTimeMilliseconds(1_750_000_000_000);

        Assert.Equal(expected, TurnInlayReasoningPresentation.FormatDuration(start, start.AddMilliseconds(milliseconds)));
    }

    [Fact]
    public void ReasoningPresentationCleansDisplayButPreservesCompleteCopySource()
    {
        const string source = "[REDACTED] **Review**\n\nBody [REDACTED] text";
        var presentation = TurnInlayReasoningPresentation.Create(new TurnInlayReasoningMessagePart(source));
        var redactedOnly = TurnInlayReasoningPresentation.Create(new TurnInlayReasoningMessagePart(" [REDACTED] \n"));

        Assert.NotNull(presentation);
        Assert.Equal("Review", presentation!.Title);
        Assert.Equal("Body  text", presentation.BodyText);
        Assert.Equal(source, presentation.SourceText);
        Assert.Null(redactedOnly);
        Assert.Null(TurnInlayReasoningPresentation.FormatDuration(DateTimeOffset.UnixEpoch.AddSeconds(1), DateTimeOffset.UnixEpoch));
    }

    [Fact]
    public void ReasoningLifecycleHeaderAndCopyTargetKeepIndependentFacts()
    {
        var start = DateTimeOffset.FromUnixTimeMilliseconds(1_750_000_000_000);
        const string source = "**Inspecting runtime**\n\nComplete original body";
        var active = TurnInlayReasoningPresentation.Create(new TurnInlayReasoningMessagePart(source) { StartedAt = start });
        var completed = TurnInlayReasoningPresentation.Create(new TurnInlayReasoningMessagePart(source)
        {
            StartedAt = start,
            CompletedAt = start.AddMilliseconds(3_100),
        });
        var timingFree = TurnInlayReasoningPresentation.Create(new TurnInlayReasoningMessagePart("Body only"));
        var item = new TurnInlayReasoningViewItem("msg", 0, completed!);

        Assert.Equal("Thinking: Inspecting runtime", active!.HeaderText);
        Assert.Equal("Thought: Inspecting runtime · 3.1s", completed!.HeaderText);
        Assert.Equal("Thought", timingFree!.HeaderText);
        Assert.Equal(source, item.CopyTarget.Text);
        Assert.Equal("Complete original body", item.BodyText);
    }

    [Fact]
    public void ReasoningProjectionSuppressesCleanedEmptyRowsAndPreservesPartOrder()
    {
        var message = CreateTestMessage(
            "msg-order",
            TurnInlayMessageRole.Assistant,
            [
                new TurnInlayReasoningMessagePart("[REDACTED]"),
                new TurnInlayReasoningMessagePart("**Visible**\n\nBody"),
                new TurnInlayReasoningMessagePart("Second visible reasoning"),
                new TurnInlayTextMessagePart("Answer"),
            ]);

        var render = CreateReasoningRenderState(message, CreateReasoningRenderOptions());

        Assert.Collection(
            render.Blocks,
            block =>
            {
                Assert.True(block.IsReasoning);
                Assert.Equal("Thought: Visible", block.Reasoning!.HeaderText);
                Assert.Equal("Body", block.Reasoning.BodyText);
            },
            block =>
            {
                Assert.True(block.IsReasoning);
                Assert.Equal("Thought", block.Reasoning!.HeaderText);
            },
            block => Assert.True(block.IsText));
        Assert.Equal(2, render.ReasoningSegments.Count);
        Assert.Equal(["**Visible**\n\nBody", "Second visible reasoning"], render.ReasoningSegments);
        Assert.Equal(TurnInlayTranscriptProjectionKeys.CreateReasoningExpansionKey("msg-order", 1), render.Blocks[0].Reasoning!.ExpansionKey);
        Assert.Equal(TurnInlayTranscriptProjectionKeys.CreateReasoningExpansionKey("msg-order", 2), render.Blocks[1].Reasoning!.ExpansionKey);
        Assert.NotEqual(render.Blocks[0].Reasoning!.ExpansionKey, render.Blocks[1].Reasoning!.ExpansionKey);
    }

    [Fact]
    public void ReasoningTimingChangesRenderFingerprintAndVolatileWorkingExpansionSurvivesReplacement()
    {
        var start = DateTimeOffset.FromUnixTimeMilliseconds(1_750_000_000_000);
        var activePart = new TurnInlayReasoningMessagePart("**Nested**\n\nBody") { StartedAt = start };
        var completedPart = activePart with { CompletedAt = start.AddMilliseconds(72) };
        var activeNested = CreateTestMessage("nested", TurnInlayMessageRole.Assistant, [activePart]);
        var completedNested = activeNested with { Parts = [completedPart] };
        var activeOuter = CreateTestMessage(TurnInlayTranscriptProjectionKeys.CreateWorkingMessageId("work", "pre"), TurnInlayMessageRole.Assistant, [new TurnInlayWorkingSpanMessagePart([activeNested])]);
        var completedOuter = activeOuter with { Parts = [new TurnInlayWorkingSpanMessagePart([completedNested])] };
        var options = CreateReasoningRenderOptions();
        var activeFingerprint = TurnInlayMessageRenderState.ComputeFingerprint(activeNested, options, false);
        var completedFingerprint = TurnInlayMessageRenderState.ComputeFingerprint(completedNested, options, false);
        var item = new TurnInlayMessageViewItem(activeOuter.Id);
        item.Apply(CreateReasoningRenderState(activeOuter, options));
        var currentWorking = Assert.Single(item.Blocks).Working!;
        currentWorking.RestoreExpansionState(true, true);
        var currentReasoning = Assert.Single(Assert.Single(currentWorking.Messages).Blocks).Reasoning!;
        currentReasoning.RestoreExpansionState(true, true);

        item.Apply(CreateReasoningRenderState(completedOuter, options));

        var updatedWorking = Assert.Single(item.Blocks).Working!;
        var updatedReasoning = Assert.Single(Assert.Single(updatedWorking.Messages).Blocks).Reasoning!;
        Assert.NotEqual(activeFingerprint, completedFingerprint);
        Assert.True(updatedWorking.IsExpanded);
        Assert.True(updatedReasoning.IsExpanded);
        Assert.Equal("Thought: Nested · 72ms", updatedReasoning.HeaderText);

    }

    [Fact]
    public void DuplicateNestedMessageIdsPreserveExpansionByOrderedOccurrence()
    {
        const string nestedId = "nested-duplicate";
        var initialNested = new[]
        {
            CreateTestMessage(nestedId, TurnInlayMessageRole.Assistant, [new TurnInlayReasoningMessagePart("**First initial**\n\nBody one")]),
            CreateTestMessage(nestedId, TurnInlayMessageRole.Assistant, [new TurnInlayReasoningMessagePart("**Second initial**\n\nBody two")]),
        };
        var updatedNested = new[]
        {
            CreateTestMessage(nestedId, TurnInlayMessageRole.Assistant, [new TurnInlayReasoningMessagePart("**First updated**\n\nBody one changed")]),
            CreateTestMessage(nestedId, TurnInlayMessageRole.Assistant, [new TurnInlayReasoningMessagePart("**Second updated**\n\nBody two changed")]),
        };
        var outerId = TurnInlayTranscriptProjectionKeys.CreateWorkingMessageId("work-duplicates", "first-child");
        var initialOuter = CreateTestMessage(outerId, TurnInlayMessageRole.Assistant, [new TurnInlayWorkingSpanMessagePart(initialNested)]);
        var updatedOuter = CreateTestMessage(outerId, TurnInlayMessageRole.Assistant, [new TurnInlayWorkingSpanMessagePart(updatedNested)]);
        var options = CreateReasoningRenderOptions();
        var item = new TurnInlayMessageViewItem(outerId);
        item.Apply(CreateReasoningRenderState(initialOuter, options));
        Assert.Single(item.Blocks).Working!.RestoreExpansionState(true, true);
        var initialMessages = Assert.Single(item.Blocks).Working!.Messages;
        Assert.Equal([nestedId, nestedId], initialMessages.Select(message => message.Id).ToArray());
        initialMessages[0].Blocks.Single().Reasoning!.RestoreExpansionState(isExpanded: true, hasOperatorExpansionState: true);
        initialMessages[1].Blocks.Single().Reasoning!.RestoreExpansionState(isExpanded: false, hasOperatorExpansionState: true);

        item.Apply(CreateReasoningRenderState(updatedOuter, options));

        var updatedMessages = Assert.Single(item.Blocks).Working!.Messages;
        var updatedReasoning = updatedMessages.Select(message => Assert.Single(message.Blocks).Reasoning!).ToArray();
        Assert.Equal([nestedId, nestedId], updatedMessages.Select(message => message.Id).ToArray());
        Assert.Equal(["Thought: First updated", "Thought: Second updated"], updatedReasoning.Select(reasoning => reasoning.HeaderText).ToArray());
        Assert.True(updatedReasoning[0].IsExpanded);
        Assert.False(updatedReasoning[1].IsExpanded);
        Assert.All(updatedReasoning, reasoning => Assert.True(reasoning.HasOperatorExpansionState));
    }

    [Fact]
    public void MultipleCompactionPartsUseDistinctOrdinalsAcrossRefresh()
    {
        const string messageId = "msg-compaction-parts";
        var options = CreateReasoningRenderOptions() with
        {
            ShowReasoning = false,
            ShowCompactionMarkers = true,
        };
        var initial = CreateTestMessage(messageId, TurnInlayMessageRole.Assistant,
        [
            new TurnInlayCompactionMessagePart(true, false) { MarkerId = "marker-1" },
            new TurnInlayCompactionMessagePart(false, false) { MarkerId = "marker-2" },
        ]);
        var updated = CreateTestMessage(messageId, TurnInlayMessageRole.Assistant,
        [
            new TurnInlayCompactionMessagePart(true, true) { MarkerId = "marker-1-updated" },
            new TurnInlayCompactionMessagePart(false, true) { MarkerId = "marker-2-updated" },
        ]);
        var item = new TurnInlayMessageViewItem(messageId);

        item.Apply(CreateReasoningRenderState(initial, options));
        Assert.Equal(
            [TurnInlayTranscriptProjectionKeys.CreateCompactionBlockKey(messageId, 0), TurnInlayTranscriptProjectionKeys.CreateCompactionBlockKey(messageId, 1)],
            item.Blocks.Select(block => block.Key).ToArray());

        item.Apply(CreateReasoningRenderState(updated, options));

        Assert.Equal(
            [TurnInlayTranscriptProjectionKeys.CreateCompactionBlockKey(messageId, 0), TurnInlayTranscriptProjectionKeys.CreateCompactionBlockKey(messageId, 1)],
            item.Blocks.Select(block => block.Key).ToArray());
        Assert.All(item.Blocks, block => Assert.Equal("Compacted - context overflow", block.Compaction!.DisplayText));
    }

    [Fact]
    public void ToolExpansionKeysRetainMessageOwnershipAndBlankCallOrdinalFallback()
    {
        var sharedCallFirstMessage = TurnInlayToolDetailViewItem.Create(
            new TurnInlayToolMessagePart("call-shared", "bash", TurnInlayToolStatus.Completed, null, null, null),
            "message-a",
            0,
            TurnInlayTranscriptToolReplacementContext.Empty);
        var sharedCallSecondMessage = TurnInlayToolDetailViewItem.Create(
            new TurnInlayToolMessagePart("call-shared", "bash", TurnInlayToolStatus.Completed, null, null, null),
            "message-b",
            0,
            TurnInlayTranscriptToolReplacementContext.Empty);
        var blankCallFirst = TurnInlayToolDetailViewItem.Create(
            new TurnInlayToolMessagePart(string.Empty, "bash", TurnInlayToolStatus.Completed, null, null, null),
            "message-blank",
            0,
            TurnInlayTranscriptToolReplacementContext.Empty);
        var blankCallSecond = TurnInlayToolDetailViewItem.Create(
            new TurnInlayToolMessagePart("  ", "bash", TurnInlayToolStatus.Completed, null, null, null),
            "message-blank",
            1,
            TurnInlayTranscriptToolReplacementContext.Empty);

        Assert.NotEqual(sharedCallFirstMessage.ExpansionKey, sharedCallSecondMessage.ExpansionKey);
        Assert.Equal(
            TurnInlayTranscriptProjectionKeys.CreateToolOrdinalExpansionKey("message-blank", 0, "bash"),
            blankCallFirst.ExpansionKey);
        Assert.Equal(
            TurnInlayTranscriptProjectionKeys.CreateToolOrdinalExpansionKey("message-blank", 1, "bash"),
            blankCallSecond.ExpansionKey);
        Assert.NotEqual(blankCallFirst.ExpansionKey, blankCallSecond.ExpansionKey);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    [Trait("Risk", "ControlRichSurface")]
    public async Task ReasoningLineUsesSiblingActionsKeyboardAutomationSelectionAndNarrowLayout()
    {
        await _session.Dispatch(async () =>
        {
            var start = DateTimeOffset.FromUnixTimeMilliseconds(1_750_000_000_000);
            const string source = "**A very long reasoning title that must trim before it can displace the copy action at narrow width**\n\nSelectable reasoning body";
            var fakeSession = FakeSession.CreateReady();
            fakeSession.Messages =
            [
                CreateTestMessage("msg-reasoning", TurnInlayMessageRole.Assistant,
                [
                    new TurnInlayReasoningMessagePart(source)
                    {
                        StartedAt = start,
                        CompletedAt = start.AddMilliseconds(13_700),
                    },
                ]),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsReasoning = true };
            var overrideBrush = new SolidColorBrush(Color.Parse("#55CC99"));
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 360, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var toggle = Assert.Single(control.GetVisualDescendants().OfType<Button>().Where(button => button.Name == "ReasoningDetailToggleButton" && IsEffectivelyVisible(button)));
            Assert.Equal("Thought: A very long reasoning title that must trim before it can displace the copy action at narrow width · 13.7s, collapsed", AutomationProperties.GetName(toggle));
            Assert.Contains("Enter or Space", AutomationProperties.GetHelpText(toggle), StringComparison.Ordinal);
            Assert.Equal("Thought: A very long reasoning title that must trim before it can displace the copy action at narrow width · 13.7s", ToolTip.GetTip(toggle));
            Assert.DoesNotContain(toggle.GetVisualDescendants(), descendant => descendant is Button);
            var marker = toggle.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Text == "+");
            var header = toggle.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Text?.StartsWith("Thought:", StringComparison.Ordinal) == true);
            var mutedColor = Color.Parse("#9AA6B4");
            Assert.Equal(mutedColor, Assert.IsType<SolidColorBrush>(marker.Foreground).Color);
            Assert.Equal(mutedColor, Assert.IsType<SolidColorBrush>(header.Foreground).Color);
            Assert.Equal(header.FontFamily, marker.FontFamily);
            Assert.Equal(header.FontSize, marker.FontSize);
            control.Resources["AgentSessionViewReasoningBrush"] = overrideBrush;
            await WaitForLayoutAsync(1);
            Assert.Equal(overrideBrush.Color, Assert.IsType<SolidColorBrush>(marker.Foreground).Color);
            Assert.Equal(overrideBrush.Color, Assert.IsType<SolidColorBrush>(header.Foreground).Color);
            Assert.Equal(TextWrapping.NoWrap, header.TextWrapping);
            Assert.Equal(TextTrimming.CharacterEllipsis, header.TextTrimming);
            var diagnostics = await control.ExportDiagnosticSnapshotAsync(new TurnInlayDiagnosticCaptureOptions(IncludeText: true));
            var diagnosticPart = Assert.Single(Assert.Single(diagnostics.Messages).Parts);
            Assert.Equal(start, diagnosticPart.ReasoningStartedAt);
            Assert.Equal(start.AddMilliseconds(13_700), diagnosticPart.ReasoningCompletedAt);

            toggle.Focus();
            await WaitUntilAsync(() => toggle.IsFocused, TimeSpan.FromSeconds(2));
            var togglePoint = toggle.TranslatePoint(new Point(toggle.Bounds.Width / 2, toggle.Bounds.Height / 2), window);
            Assert.NotNull(togglePoint);
            window.MouseMove(togglePoint!.Value, RawInputModifiers.None);
            window.MouseDown(togglePoint.Value, MouseButton.Left, RawInputModifiers.LeftMouseButton);
            window.MouseUp(togglePoint.Value, MouseButton.Left, RawInputModifiers.None);
            await WaitForLayoutAsync(3);
            var reasoning = (TurnInlayReasoningViewItem)toggle.CommandParameter!;
            Assert.True(reasoning.IsExpanded);

            toggle.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            await WaitForLayoutAsync(3);
            Assert.False(reasoning.IsExpanded);
            toggle.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            await WaitForLayoutAsync(3);
            Assert.True(reasoning.IsExpanded);
            Assert.True(toggle.IsFocused);
            Assert.Equal("-", reasoning.ToggleGlyph);
            Assert.Equal(0.70, reasoning.HeaderOpacity);
            Assert.EndsWith(", expanded", AutomationProperties.GetName(toggle), StringComparison.Ordinal);

            var copy = Assert.Single(control.GetVisualDescendants().OfType<Button>().Where(button => button.Name == "ReasoningCopyButton" && IsEffectivelyVisible(button)));
            Assert.DoesNotContain(copy.GetVisualAncestors(), ancestor => ReferenceEquals(ancestor, toggle));
            Assert.True(copy.Focusable);
            Assert.Contains("complete reasoning", AutomationProperties.GetHelpText(copy), StringComparison.OrdinalIgnoreCase);
            var copyRight = copy.TranslatePoint(new Point(copy.Bounds.Width, 0), window);
            Assert.NotNull(copyRight);
            Assert.True(copyRight!.Value.X <= window.ClientSize.Width + 0.5, $"Copy action exceeded narrow window bounds: {copyRight.Value.X} > {window.ClientSize.Width}.");
            toggle.Focus();
            for (var tabIndex = 0; tabIndex < 12 && !copy.IsFocused; tabIndex++)
            {
                window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
                await WaitForLayoutAsync(1);
            }
            await WaitUntilAsync(() => copy.IsFocused, TimeSpan.FromSeconds(2));
            copy.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);
            Assert.True(reasoning.IsExpanded);
            Assert.NotNull(window.Clipboard);
            Assert.Equal(source, await window.Clipboard!.TryGetTextAsync());

            var body = Assert.Single(control.GetVisualDescendants().OfType<SelectableTextBlock>().Where(block => block.Text == "Selectable reasoning body" && IsEffectivelyVisible(block)));
            body.SelectAll();
            Assert.Equal("Selectable reasoning body", body.SelectedText);
            Assert.True(reasoning.IsExpanded);

            Assert.True(toggle.Focus());
            await WaitUntilAsync(() => toggle.IsFocused, TimeSpan.FromSeconds(2));
            toggle.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Space, PhysicalKey = PhysicalKey.Space });
            toggle.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Space, PhysicalKey = PhysicalKey.Space });
            await WaitForLayoutAsync(3);
            Assert.False(reasoning.IsExpanded);
            Assert.Equal("+", reasoning.ToggleGlyph);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task ReasoningTimeOnlyCompletionPreservesExpansionAndFocus()
    {
        await _session.Dispatch(async () =>
        {
            var start = DateTimeOffset.FromUnixTimeMilliseconds(1_750_000_000_000);
            var fakeSession = FakeSession.CreateReady();
            fakeSession.Messages =
            [
                CreateTestMessage("msg-live-reasoning", TurnInlayMessageRole.Assistant,
                [new TurnInlayReasoningMessagePart("**Streaming**\n\nBody") { StartedAt = start }]),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsReasoning = true };
            var control = new AgentSessionView { Session = fakeSession };
            var externalFocus = new Button { Content = "External focus target" };
            var host = new DockPanel();
            DockPanel.SetDock(externalFocus, Dock.Bottom);
            host.Children.Add(externalFocus);
            host.Children.Add(control);
            var window = new Window { Width = 900, Height = 700, Content = host };
            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var toggle = Assert.Single(control.GetVisualDescendants().OfType<Button>().Where(button => button.Name == "ReasoningDetailToggleButton" && IsEffectivelyVisible(button)));
            toggle.Focus();
            toggle.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            await WaitForLayoutAsync(3);
            Assert.True(((TurnInlayReasoningViewItem)toggle.CommandParameter!).IsExpanded);

            var message = Assert.Single(fakeSession.Messages);
            fakeSession.Messages =
            [
                message with
                {
                    Parts = [new TurnInlayReasoningMessagePart("**Streaming**\n\nBody")
                    {
                        StartedAt = start,
                        CompletedAt = start.AddMilliseconds(72),
                    }],
                },
            ];
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitUntilAsync(
                () => control.GetVisualDescendants().OfType<Button>().Any(button => button.Name == "ReasoningDetailToggleButton"
                    && button.CommandParameter is TurnInlayReasoningViewItem { IsExpanded: true, HeaderText: "Thought: Streaming · 72ms" }
                    && button.IsFocused),
                TimeSpan.FromSeconds(3));

            var updatedToggle = Assert.Single(control.GetVisualDescendants().OfType<Button>().Where(button => button.Name == "ReasoningDetailToggleButton" && IsEffectivelyVisible(button)));
            var updated = Assert.IsType<TurnInlayReasoningViewItem>(updatedToggle.CommandParameter);
            Assert.True(updated.IsExpanded);
            Assert.True(updatedToggle.IsFocused);
            Assert.Equal("Thought: Streaming · 72ms", updated.HeaderText);

            var copy = Assert.Single(control.GetVisualDescendants().OfType<Button>().Where(button => button.Name == "ReasoningCopyButton" && IsEffectivelyVisible(button)));
            copy.Focus();
            fakeSession.Messages =
            [
                message with
                {
                    Parts = [new TurnInlayReasoningMessagePart("**Streaming**\n\nBody")
                    {
                        StartedAt = start,
                        CompletedAt = start.AddMilliseconds(73),
                    }],
                },
            ];
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitUntilAsync(
                () => control.GetVisualDescendants().OfType<Button>().Any(button => button.Name == "ReasoningCopyButton" && button.IsFocused),
                TimeSpan.FromSeconds(3));

            var body = Assert.Single(control.GetVisualDescendants().OfType<SelectableTextBlock>().Where(block => block.Name == "ReasoningBodyText" && IsEffectivelyVisible(block)));
            body.Focus();
            Assert.True(body.IsFocused);
            fakeSession.Messages =
            [
                message with
                {
                    Parts = [new TurnInlayReasoningMessagePart("**Streaming**\n\nBody")
                    {
                        StartedAt = start,
                        CompletedAt = start.AddMilliseconds(74),
                    }],
                },
            ];
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitUntilAsync(
                () => control.GetVisualDescendants().OfType<SelectableTextBlock>().Any(block => block.Name == "ReasoningBodyText" && block.IsFocused),
                TimeSpan.FromSeconds(3));

            var currentCopy = Assert.Single(control.GetVisualDescendants().OfType<Button>().Where(button => button.Name == "ReasoningCopyButton" && IsEffectivelyVisible(button)));
            currentCopy.Focus();
            fakeSession.Messages =
            [
                message with
                {
                    Parts = [new TurnInlayReasoningMessagePart("**Streaming**\n\nBody")
                    {
                        StartedAt = start,
                        CompletedAt = start.AddMilliseconds(75),
                    }],
                },
            ];
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            externalFocus.Focus();
            await WaitForLayoutAsync(4);
            Assert.True(externalFocus.IsFocused);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ReasoningExpansionIsExcludedFromPresentationStateExportAndImport()
    {
        await _session.Dispatch(async () =>
        {
            var exportSession = FakeSession.CreateRich();
            exportSession.Messages =
            [
                CreateTestMessage("msg-reasoning-state", TurnInlayMessageRole.Assistant,
                [new TurnInlayReasoningMessagePart("**Volatile**\n\nReasoning body")]),
            ];
            exportSession.Capabilities = exportSession.Capabilities with { SupportsReasoning = true };
            var exportControl = new AgentSessionView { Session = exportSession };
            var exportWindow = new Window { Width = 900, Height = 700, Content = exportControl };
            exportWindow.Show();
            await WaitForTranscriptAsync(exportControl);

            var toggle = Assert.Single(exportControl.GetVisualDescendants().OfType<Button>().Where(button => button.Name == "ReasoningDetailToggleButton" && IsEffectivelyVisible(button)));
            toggle.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            await WaitForLayoutAsync(3);
            Assert.True(Assert.IsType<TurnInlayReasoningViewItem>(toggle.CommandParameter).IsExpanded);

            var snapshot = await exportControl.ExportSessionSnapshotAsync();
            var exportedKeys = snapshot.TranscriptPresentationState?.DetailExpansionStates.Select(state => state.DetailKey).ToArray() ?? [];
            Assert.DoesNotContain(exportedKeys, key => key.StartsWith("v1:reasoning|", StringComparison.Ordinal));
            exportWindow.Close();

            var importedSnapshot = snapshot with
            {
                TranscriptPresentationState = new TurnInlayTranscriptPresentationState(
                [
                    new TurnInlayTranscriptDetailExpansionState(
                        TurnInlayTranscriptProjectionKeys.CreateReasoningExpansionKey("msg-reasoning-state", 0),
                        true,
                        DateTimeOffset.UtcNow),
                ]),
            };
            var importSession = FakeSession.CreateWithState(TurnInlaySessionState.Ready, "Ready");
            importSession.Messages = exportSession.Messages;
            importSession.Capabilities = exportSession.Capabilities;
            var importControl = new AgentSessionView { Session = importSession };
            var importWindow = new Window { Width = 900, Height = 700, Content = importControl };
            importWindow.Show();
            await importControl.ImportSessionSnapshotAsync(importedSnapshot);
            await WaitForTranscriptAsync(importControl);

            var importedToggle = Assert.Single(importControl.GetVisualDescendants().OfType<Button>().Where(button => button.Name == "ReasoningDetailToggleButton" && IsEffectivelyVisible(button)));
            Assert.False(Assert.IsType<TurnInlayReasoningViewItem>(importedToggle.CommandParameter).IsExpanded);
            var reexported = await importControl.ExportSessionSnapshotAsync();
            Assert.DoesNotContain(
                reexported.TranscriptPresentationState?.DetailExpansionStates ?? [],
                state => state.DetailKey.StartsWith("v1:reasoning|", StringComparison.Ordinal));

            importWindow.Close();
            await exportControl.ResetAsync();
            await importControl.ResetAsync();
            await exportSession.DisposeAsync();
            await importSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    private static TurnInlayMessageRenderOptions CreateReasoningRenderOptions()
    {
        return new TurnInlayMessageRenderOptions(
            ShowMarkdown: false,
            ShowReasoning: true,
            ShowCompactionMarkers: false,
            ShowCompactionRecall: false,
            ShowDiagnostics: false,
            ShowMessageActions: false,
            AllowGranularActions: true,
            CompleteFinalOutputMessageIds: new HashSet<string>(StringComparer.Ordinal),
            ShowChildSessions: true,
            ReplacementContext: TurnInlayTranscriptToolReplacementContext.Empty);
    }

    private static TurnInlayMessageRenderState CreateReasoningRenderState(TurnInlayMessage message, TurnInlayMessageRenderOptions options)
    {
        var fingerprint = TurnInlayMessageRenderState.ComputeFingerprint(message, options, false);
        var state = TurnInlayMessageRenderState.Create(
            message,
            options,
            fingerprint,
            suppressEmptyAssistantNotice: false,
            request => TurnInlayMarkdownRenderer.Render(request.Markdown),
            _ => { },
            _ => { });
        // These adapter-merge unit fixtures supply prepared children explicitly;
        // reading Messages must no longer invoke a render factory.
        foreach (var working in state.Blocks.Select(block => block.Working).OfType<TurnInlayWorkingSpanViewItem>())
            working.SetPreparedMessages(working.Sources.Select(source =>
            {
                var child = new TurnInlayMessageViewItem(source.Id);
                child.Apply(CreateReasoningRenderState(source, options));
                return child;
            }).ToArray());
        return state;
    }
}
