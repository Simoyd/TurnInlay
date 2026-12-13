using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Text;
using OpenCodeAvalonia.Core;
using ShapeEllipse = Avalonia.Controls.Shapes.Ellipse;
using ShapePath = Avalonia.Controls.Shapes.Path;

namespace OpenCodeAvalonia.Controls.Tests;


public sealed partial class OpenCodeControlTests
{
    [Fact]
    public void CurrentProjectionGroupsWholeIntervalIncludingEmptyRowsAndPreservesChildIdentities()
    {
        var prompt = CreateTestMessage("prompt-a", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Prompt A")]);
        var reasoning = new OpenCodeMessage(
            "working-reasoning",
            OpenCodeMessageRole.Assistant,
            DateTimeOffset.UnixEpoch.AddSeconds(1),
            [new OpenCodeReasoningMessagePart("Reasoning details")],
            new OpenCodeMessageMetadata(null, "build"),
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.Copy);
        var tool = new OpenCodeMessage(
            "working-tool",
            OpenCodeMessageRole.Assistant,
            DateTimeOffset.UnixEpoch.AddSeconds(2),
            [new OpenCodeToolMessagePart("call-a", "read", OpenCodeToolStatus.Completed, "Read", "tool output", null)],
            new OpenCodeMessageMetadata(null, "build"),
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.Copy);
        var contentless = CreateTestMessage("working-empty", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("   ")]);
        var later = CreateTestMessage("working-later", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Later visible work")]);
        var final = CreateTestMessage("final-a", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Final A")]);
        OpenCodeTranscriptSemanticRow[] rows =
        [
            new(prompt.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, prompt),
            new(reasoning.Id, OpenCodeTranscriptSemanticRowKind.Working, reasoning),
            new(tool.Id, OpenCodeTranscriptSemanticRowKind.Working, tool),
            new(contentless.Id, OpenCodeTranscriptSemanticRowKind.Working, contentless),
            new(later.Id, OpenCodeTranscriptSemanticRowKind.Working, later),
            new(final.Id, OpenCodeTranscriptSemanticRowKind.Final, final),
        ];

        var projected = OpenCodeTranscriptProjection.ProjectSemanticTranscriptRows(rows);

        Assert.Equal(3, projected.Count);
        Assert.Same(prompt, rows[0].Message);
        Assert.Equal(prompt.Id, projected[0].Id);
        Assert.Equal(
            OpenCodeTranscriptProjectionKeys.CreateWorkingMessageId(prompt.Id, reasoning.Id),
            projected[1].Id);
        Assert.Equal(final.Id, projected[2].Id);

        var firstRun = Assert.IsType<OpenCodeWorkingSpanMessagePart>(Assert.Single(projected[1].Parts));
        Assert.Equal([reasoning.Id, tool.Id, contentless.Id, later.Id], firstRun.Messages.Select(static message => message.Id));
        Assert.Same(reasoning, firstRun.Messages[0]);
        Assert.Same(tool, firstRun.Messages[1]);
        Assert.Equal(OpenCodeMessageActionAvailability.Copy, firstRun.Messages[0].AvailableActions);
        Assert.Equal("call-a", Assert.IsType<OpenCodeToolMessagePart>(Assert.Single(firstRun.Messages[1].Parts)).CallId);
        Assert.Same(later, firstRun.Messages[3]);
    }

    [Fact]
    public void ProjectionGroupsByHumanIntervalRatherThanPerStepSourceOwners()
    {
        var prompt = CreateTestMessage("selected-prompt", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Selected prompt")]);
        var first = CreateTestMessage("selected-working-a", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("A")]);
        var second = CreateTestMessage("selected-working-b", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("B")]);
        var final = CreateTestMessage("selected-final", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Final")]);
        OpenCodeTranscriptSemanticRow[] rows =
        [
            new(prompt.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, prompt),
            new(first.Id, OpenCodeTranscriptSemanticRowKind.Working, first) { SourceMessageId = "historical-owner-a" },
            new(second.Id, OpenCodeTranscriptSemanticRowKind.Working, second) { SourceMessageId = "historical-owner-b" },
            new(final.Id, OpenCodeTranscriptSemanticRowKind.Final, final),
        ];

        var current = OpenCodeTranscriptProjection.ProjectSemanticTranscriptRows(rows);

        Assert.Equal(3, current.Count);
        Assert.Equal(OpenCodeTranscriptProjectionKeys.CreateWorkingMessageId(prompt.Id, first.Id), current[1].Id);
        Assert.Equal([first.Id, second.Id], Assert.IsType<OpenCodeWorkingSpanMessagePart>(Assert.Single(current[1].Parts)).Messages.Select(static message => message.Id));
    }

    [Fact]
    public async Task ExpandedCurrentWorkingRunKeepsNestedReasoningToolAndCopyActions()
    {
        await _session.Dispatch(async () =>
        {
            var prompt = CreateTestMessage("prompt-actions", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Prompt")]);
            var child = new OpenCodeMessage(
                "working-actions",
                OpenCodeMessageRole.Assistant,
                DateTimeOffset.UnixEpoch,
                [
                    new OpenCodeTextMessagePart("Visible child text"),
                    new OpenCodeReasoningMessagePart("Reasoning body"),
                    new OpenCodeToolMessagePart("call-actions", "bash", OpenCodeToolStatus.Completed, "Run", "tool output", null)
                    {
                        Input = "pwd",
                    },
                ],
                new OpenCodeMessageMetadata(null, "build"),
                Array.Empty<OpenCodeDiagnosticItem>(),
                OpenCodeMessageActionAvailability.Copy);
            var final = CreateTestMessage("final-actions", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Final")]);
            var fakeSession = FakeSession.CreateReady();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsReasoning = true,
                SupportsMessageActions = true,
            };
            fakeSession.Messages = [prompt, child, final];
            fakeSession.TranscriptBaseline = new OpenCodeTranscriptBaseline(Array.Empty<OpenCodeCompactionRegionDescriptor>())
            {
                CurrentRows =
                [
                    new(prompt.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, prompt),
                    new(child.Id, OpenCodeTranscriptSemanticRowKind.Working, child),
                    new(final.Id, OpenCodeTranscriptSemanticRowKind.Final, final),
                ],
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 760, Height = 560, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(3);
            var hostMessage = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal));
            var working = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(hostMessage)), "Working");
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = working }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForTranscriptAsync(control);

            var nested = Assert.Single(ReadProperty<IEnumerable<object>>(working, "Messages"));
            Assert.Equal(child.Id, ReadProperty<string>(nested, "Id"));
            var nestedBlocks = ReadProperty<IEnumerable<object>>(nested, "Blocks").ToArray();
            var reasoningBlock = Assert.Single(nestedBlocks, block => ReadEnumName(block, "Kind") == "Reasoning");
            var toolBlock = Assert.Single(nestedBlocks, block => ReadEnumName(block, "Kind") == "Tool");
            var reasoning = ReadProperty<object>(reasoningBlock, "Reasoning");
            var tool = ReadProperty<object>(toolBlock, "Tool");
            Assert.Contains(child.Id, ReadProperty<string>(reasoning, "ExpansionKey"), StringComparison.Ordinal);
            Assert.Equal("call-actions", ReadProperty<string>(tool, "CallId"));
            Assert.Contains(control.GetVisualDescendants().OfType<Button>(), button =>
                IsEffectivelyVisible(button)
                && ReferenceEquals(button.DataContext, nested)
                && AutomationProperties.GetName(button) == "Copy message");

            var reasoningToggle = Assert.Single(control.GetVisualDescendants().OfType<Button>(), button =>
                button.Name == "ReasoningDetailToggleButton" && IsEffectivelyVisible(button));
            reasoningToggle.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            var toolToggle = Assert.Single(control.GetVisualDescendants().OfType<Button>(), button =>
                button.Name == "ToolDetailToggleButton" && IsEffectivelyVisible(button));
            toolToggle.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(2);
            Assert.Contains(control.GetVisualDescendants().OfType<Button>(), button =>
                IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Copy reasoning");
            Assert.Contains(control.GetVisualDescendants().OfType<Button>(), button =>
                IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Copy tool output");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task NativeFollowupUsesWorkingAndFinalRowsWithoutLegacyContinuationNotice()
    {
        await _session.Dispatch(async () =>
        {
            var promptA = CreateTestMessage("prompt-a", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Prompt A")]);
            var workingA = CreateTestMessage("working-a", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Working A")]);
            var promptB = CreateTestMessage("prompt-b", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Prompt B")]);
            var workingB = CreateTestMessage("working-b", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Working B")]);
            var finalB = new OpenCodeMessage(
                "final-b",
                OpenCodeMessageRole.Assistant,
                DateTimeOffset.UnixEpoch.AddSeconds(3),
                [new OpenCodeTextMessagePart("Final B")],
                new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.6", "low"), "build"),
                Array.Empty<OpenCodeDiagnosticItem>(),
                OpenCodeMessageActionAvailability.None);
            var currentRows = new OpenCodeTranscriptSemanticRow[]
            {
                new(promptA.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, promptA),
                new(workingA.Id, OpenCodeTranscriptSemanticRowKind.Working, workingA),
                new(promptB.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, promptB),
                new(workingB.Id, OpenCodeTranscriptSemanticRowKind.Working, workingB),
                new(finalB.Id, OpenCodeTranscriptSemanticRowKind.Final, finalB),
            };
            var fakeSession = FakeSession.CreateReady();
            fakeSession.Messages = [promptA, workingA, promptB, workingB, finalB];
            fakeSession.TranscriptBaseline = new OpenCodeTranscriptBaseline(Array.Empty<OpenCodeCompactionRegionDescriptor>())
            {
                CurrentRows = currentRows,
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 180, Height = 520, Content = control, RequestedThemeVariant = ThemeVariant.Dark };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            // Native inbox delivery adds the real follow-up row. It does not manufacture
            // the removed V1 continuation owner or a synthetic assistant notice.
            Assert.Equal([promptA.Id, OpenCodeTranscriptProjectionKeys.CreateWorkingMessageId(promptA.Id, workingA.Id),
                    promptB.Id, OpenCodeTranscriptProjectionKeys.CreateWorkingMessageId(promptB.Id, workingB.Id), finalB.Id],
                ReadViewModelMessages(control).Select(message => ReadProperty<string>(message, "Id")).ToArray());
            var finalMessage = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == finalB.Id);
            Assert.True(ReadBoolProperty(finalMessage, "HasTurnFooter"));
            Assert.Equal("build - openai · gpt-5.6 · low", ReadProperty<string>(finalMessage, "TurnFooterText"));

            window.RequestedThemeVariant = ThemeVariant.Light;
            await WaitForLayoutAsync(2);

            var firstWorking = Assert.Single(ReadViewModelMessages(control), message =>
                ReadProperty<string>(message, "Id") == OpenCodeTranscriptProjectionKeys.CreateWorkingMessageId(promptA.Id, workingA.Id));
            var working = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(firstWorking)), "Working");
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = working }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(2);
            var detailRegion = Assert.Single(control.GetVisualDescendants().OfType<ItemsControl>(), candidate =>
                candidate.Name == "WorkingTranscriptDetailRegion" && IsEffectivelyVisible(candidate));
            Assert.DoesNotContain(
                detailRegion.GetVisualDescendants().OfType<ScrollViewer>(),
                viewer => viewer.VerticalScrollBarVisibility is ScrollBarVisibility.Auto or ScrollBarVisibility.Visible);
            Assert.NotNull(control.FindControl<ScrollViewer>("TranscriptScrollViewer"));
            Assert.False(control.HasUnreadOperatorInput);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CompletedProjectionSetsUnreadFromFinalWithoutContinuationOrWorkingDuplicates()
    {
        await _session.Dispatch(async () =>
        {
            var promptA = CreateTestMessage("prompt-unread-a", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Prompt A")]);
            var workingA = CreateTestMessage("working-unread-a", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Working A")]);
            var promptB = CreateTestMessage("prompt-unread-b", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Prompt B")]);
            var workingB = CreateTestMessage("working-unread-b", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Working B")]);
            var finalB = CreateTestMessage("final-unread-b", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Final B")]);
            var continuation = new OpenCodeMessage(
                "oca-continuation:v1:unread",
                OpenCodeMessageRole.Assistant,
                DateTimeOffset.UnixEpoch,
                [new OpenCodeTextMessagePart("Continued with follow-up") { IsSynthetic = true }],
                new OpenCodeMessageMetadata(null, null),
                Array.Empty<OpenCodeDiagnosticItem>(),
                OpenCodeMessageActionAvailability.None);
            var fakeSession = FakeSession.CreateReady();
            fakeSession.Messages = [promptA, workingA, promptB, workingB];
            fakeSession.TranscriptBaseline = new OpenCodeTranscriptBaseline(Array.Empty<OpenCodeCompactionRegionDescriptor>())
            {
                CurrentRows =
                [
                    new(promptA.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, promptA),
                    new(workingA.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, workingA),
                    new(promptB.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, promptB),
                    new(workingB.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, workingB),
                ],
            };
            var events = new List<bool>();
            var control = new OpenCodeControl { Session = fakeSession };
            control.UnreadOperatorInputStateChanged += (_, args) => events.Add(args.HasUnreadOperatorInput);
            var window = new Window { Width = 760, Height = 560, Content = control };
            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(3);
            Assert.False(control.HasUnreadOperatorInput);

            fakeSession.Messages = [promptA, workingA, promptB, workingB, finalB];
            fakeSession.TranscriptBaseline = new OpenCodeTranscriptBaseline(Array.Empty<OpenCodeCompactionRegionDescriptor>())
            {
                CurrentRows =
                [
                    new(promptA.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, promptA),
                    new(workingA.Id, OpenCodeTranscriptSemanticRowKind.Working, workingA),
                    new(continuation.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, continuation),
                    new(promptB.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, promptB),
                    new(workingB.Id, OpenCodeTranscriptSemanticRowKind.Working, workingB),
                    new(finalB.Id, OpenCodeTranscriptSemanticRowKind.Final, finalB),
                ],
            };
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitUntilAsync(() => control.HasUnreadOperatorInput, TimeSpan.FromSeconds(2));

            Assert.Equal([true], events);
            Assert.Equal(2, ReadViewModelMessages(control).Count(message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal)));
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == continuation.Id);
            Assert.Null(((OpenCodeControlViewModel)control.DataContext!).GetMessage(continuation.Id));
            Assert.Contains(((OpenCodeControlViewModel)control.DataContext!).Messages.SelectMany(message => message.Blocks)
                .Where(block => block.Working is not null).SelectMany(block => block.Working!.Sources), source => source.Id == continuation.Id);
            Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == finalB.Id);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FocusedSelectionExpandsItsNewWorkingGroupWithoutStealingExternalFocus()
    {
        await _session.Dispatch(async () =>
        {
            var prompt = CreateTestMessage("prompt-selection", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Prompt")]);
            var child = CreateTestMessage("working-selection", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Selected working content")]);
            var final = CreateTestMessage("final-selection", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Final")]);
            var fakeSession = FakeSession.CreateReady();
            fakeSession.Messages = [prompt, child];
            fakeSession.TranscriptBaseline = new OpenCodeTranscriptBaseline(Array.Empty<OpenCodeCompactionRegionDescriptor>())
            {
                CurrentRows =
                [
                    new(prompt.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, prompt),
                    new(child.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, child),
                ],
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var externalFocus = new Button { Content = "External focus" };
            var host = new DockPanel();
            DockPanel.SetDock(externalFocus, Dock.Bottom);
            host.Children.Add(externalFocus);
            host.Children.Add(control);
            var window = new Window { Width = 760, Height = 560, Content = host };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(3);
            var selectable = AssertVisibleSelectableText(window, "Selected working content");
            selectable.SelectionStart = 0;
            selectable.SelectionEnd = "Selected".Length;
            selectable.Focus();
            await WaitUntilAsync(() => selectable.IsFocused, TimeSpan.FromSeconds(2));

            fakeSession.Messages = [prompt, child, final];
            fakeSession.TranscriptBaseline = new OpenCodeTranscriptBaseline(Array.Empty<OpenCodeCompactionRegionDescriptor>())
            {
                CurrentRows =
                [
                    new(prompt.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, prompt),
                    new(child.Id, OpenCodeTranscriptSemanticRowKind.Working, child),
                    new(final.Id, OpenCodeTranscriptSemanticRowKind.Final, final),
                ],
            };
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitUntilAsync(
                () => ReadViewModelMessages(control).Any(message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal)),
                TimeSpan.FromSeconds(2));

            var hostMessage = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal));
            var working = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(hostMessage)), "Working");
            Assert.True(ReadProperty<bool>(working, "IsExpanded"));
            Assert.Equal(child.Id, ReadProperty<string>(Assert.Single(ReadProperty<IEnumerable<object>>(working, "Messages")), "Id"));
            Assert.Contains("Selected working content", VisibleText(window));

            externalFocus.Focus();
            await WaitUntilAsync(() => externalFocus.IsFocused, TimeSpan.FromSeconds(2));
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitForTranscriptAsync(control);
            Assert.True(externalFocus.IsFocused);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task OffBottomRawWorkingChildRegroupPreservesMappedHostViewportThroughTranscriptSync()
    {
        await _session.Dispatch(async () =>
        {
            var priorMessages = Enumerable.Range(0, 24)
                .SelectMany(index => new[]
                {
                    CreateTestMessage($"prior-prompt-{index:D2}", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart($"Prior prompt {index:D2}")]),
                    CreateTestMessage($"prior-final-{index:D2}", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart($"Prior final {index:D2}")]),
                })
                .ToArray();
            var prompt = CreateTestMessage("prompt-anchor", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Prompt before grouped work")]);
            var children = Enumerable.Range(0, 5)
                .Select(index => CreateTestMessage(
                    $"working-anchor-{index:D2}",
                    OpenCodeMessageRole.Assistant,
                    [new OpenCodeTextMessagePart($"Raw working child {index:D2}")]))
                .ToArray();
            var anchoredChild = children[^1];
            var laterNotices = Enumerable.Range(0, 24)
                .Select(index => CreateTestMessage(
                    $"later-notice-{index:D2}",
                    OpenCodeMessageRole.System,
                    [new OpenCodeTextMessagePart($"Later notice {index:D2}")]))
                .ToArray();
            var continuation = new OpenCodeMessage(
                "oca-continuation:v1:viewport-anchor",
                OpenCodeMessageRole.Assistant,
                DateTimeOffset.UnixEpoch,
                [new OpenCodeTextMessagePart("Continued with follow-up") { IsSynthetic = true }],
                new OpenCodeMessageMetadata(null, null),
                Array.Empty<OpenCodeDiagnosticItem>(),
                OpenCodeMessageActionAvailability.None);
            var final = CreateTestMessage("final-anchor", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Final")]);
            var initialMessages = priorMessages
                .Append(prompt)
                .Concat(children)
                .Concat(laterNotices)
                .ToArray();
            var initialRows = priorMessages
                .Select((message, index) => new OpenCodeTranscriptSemanticRow(
                    message.Id,
                    index % 2 == 0 ? OpenCodeTranscriptSemanticRowKind.Ordinary : OpenCodeTranscriptSemanticRowKind.Final,
                    message))
                .Concat(new[] { new OpenCodeTranscriptSemanticRow(prompt.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, prompt) })
                .Concat(children.Select(static message => new OpenCodeTranscriptSemanticRow(
                    message.Id,
                    OpenCodeTranscriptSemanticRowKind.Ordinary,
                    message)))
                .Concat(laterNotices.Select(static message => new OpenCodeTranscriptSemanticRow(
                    message.Id,
                    OpenCodeTranscriptSemanticRowKind.Ordinary,
                    message)))
                .ToArray();
            var fakeSession = FakeSession.CreateReady();
            fakeSession.Messages = initialMessages;
            fakeSession.TranscriptBaseline = new OpenCodeTranscriptBaseline(Array.Empty<OpenCodeCompactionRegionDescriptor>())
            {
                CurrentRows = initialRows,
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var externalFocus = new Button { Content = "External focus" };
            var host = new DockPanel();
            DockPanel.SetDock(externalFocus, Dock.Bottom);
            host.Children.Add(externalFocus);
            host.Children.Add(control);
            var window = new Window { Width = 700, Height = 500, Content = host };
            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForInitialTranscriptFollowAsync();

            var scrollViewer = GetTranscriptScrollViewer(control);
            var anchoredGroup = GetMessageGroup(window, anchoredChild.Id);
            var anchoredPoint = anchoredGroup.TranslatePoint(new Point(0, 0), scrollViewer);
            Assert.NotNull(anchoredPoint);
            var targetOffsetY = scrollViewer.Offset.Y + anchoredPoint!.Value.Y - (scrollViewer.Viewport.Height / 2);
            await UserScrollToAsync(control, scrollViewer, targetOffsetY, settle: true);

            var anchorBefore = ReadNonPublicField<object?>(control, "_transcriptViewportAnchor");
            Assert.NotNull(anchorBefore);
            Assert.Equal(anchoredChild.Id, ReadProperty<string>(anchorBefore!, "MessageId"));
            var childYBefore = GetMessageGroup(window, anchoredChild.Id)
                .TranslatePoint(new Point(0, 0), scrollViewer)!.Value.Y;
            Assert.InRange(Math.Abs(childYBefore - ReadProperty<double>(anchorBefore!, "Y")), 0, 0.5);
            Assert.False(IsAtScrollBottom(scrollViewer));

            externalFocus.Focus();
            await WaitUntilAsync(() => externalFocus.IsFocused, TimeSpan.FromSeconds(2));
            var messages = ReadViewModelMessages(control);
            var collectionActions = new List<NotifyCollectionChangedAction>();
            Assert.IsAssignableFrom<INotifyCollectionChanged>(messages).CollectionChanged += (_, args) => collectionActions.Add(args.Action);

            fakeSession.Messages = priorMessages.Append(prompt).Concat(children).Append(continuation).Append(final).Concat(laterNotices).ToArray();
            fakeSession.TranscriptBaseline = new OpenCodeTranscriptBaseline(Array.Empty<OpenCodeCompactionRegionDescriptor>())
            {
                CurrentRows = initialRows
                    .Take(priorMessages.Length + 1)
                    .Concat(children.Select(static message => new OpenCodeTranscriptSemanticRow(
                        message.Id,
                        OpenCodeTranscriptSemanticRowKind.Working,
                        message)))
                    .Append(new OpenCodeTranscriptSemanticRow(
                        continuation.Id,
                        OpenCodeTranscriptSemanticRowKind.Ordinary,
                        continuation))
                    .Append(new OpenCodeTranscriptSemanticRow(
                        final.Id,
                        OpenCodeTranscriptSemanticRowKind.Final,
                        final))
                    .Concat(laterNotices.Select(static message => new OpenCodeTranscriptSemanticRow(
                        message.Id,
                        OpenCodeTranscriptSemanticRowKind.Ordinary,
                        message)))
                    .ToArray(),
            };
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);

            var workingHostId = OpenCodeTranscriptProjectionKeys.CreateWorkingMessageId(prompt.Id, children[0].Id);
            // The host row is staged before layout and the anchor handoff.
            await WaitForTranscriptAsync(control);

            Assert.DoesNotContain(NotifyCollectionChangedAction.Reset, collectionActions);
            Assert.Contains(NotifyCollectionChangedAction.Remove, collectionActions);
            var mappedAnchor = ReadNonPublicField<object?>(control, "_transcriptViewportAnchor");
            Assert.NotNull(mappedAnchor);
            Assert.Equal(workingHostId, ReadProperty<string>(mappedAnchor!, "MessageId"));
            var workingHostGroup = GetMessageGroup(window, workingHostId);
            var workingHostY = workingHostGroup.TranslatePoint(new Point(0, 0), scrollViewer);
            Assert.NotNull(workingHostY);
            Assert.InRange(Math.Abs(workingHostY!.Value.Y - childYBefore), 0, 8);
            Assert.False(IsAtScrollBottom(scrollViewer));
            Assert.True(externalFocus.IsFocused);
            Assert.Same(scrollViewer, GetTranscriptScrollViewer(control));
            Assert.DoesNotContain(
                workingHostGroup.GetVisualDescendants().OfType<ScrollViewer>(),
                viewer => viewer.VerticalScrollBarVisibility is ScrollBarVisibility.Auto or ScrollBarVisibility.Visible);
            Assert.DoesNotContain(
                window.GetVisualDescendants().OfType<Grid>(),
                group => group.Name == "TranscriptMessageGroup"
                    && group.DataContext is not null
                    && string.Equals(ReadProperty<string>(group.DataContext, "Id"), anchoredChild.Id, StringComparison.Ordinal));

            var hostMessage = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == workingHostId);
            var working = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(hostMessage)), "Working");
            Assert.Empty(((OpenCodeWorkingSpanViewItem)working).Messages);
            Assert.Equal(children.Append(continuation).Select(static child => child.Id), ((OpenCodeWorkingSpanViewItem)working).Sources.Select(message => message.Id));

            await CloseWindowAndDrainAsync(window);
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptTodoWriteToolRendersCompactTodoDoodadAndUpdatesInPlace()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady();
            fakeSession.SetStateForTest(OpenCodeSessionState.Running, "Running");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-user", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Build todo parity")]),
                CreateTestMessage("msg-assistant", OpenCodeMessageRole.Assistant, [new OpenCodeToolMessagePart("call-todo", "todowrite", OpenCodeToolStatus.Running, "Update todos", null, null)]),
            ];
            fakeSession.TodoItems =
            [
                new OpenCodeTodoItem("Inspect task progress", OpenCodeTodoStatus.InProgress, OpenCodeTodoPriority.High),
                new OpenCodeTodoItem("Run controls tests", OpenCodeTodoStatus.Pending, OpenCodeTodoPriority.Medium),
                new OpenCodeTodoItem("Resolve blocker", OpenCodeTodoStatus.Failed, OpenCodeTodoPriority.High),
                new OpenCodeTodoItem("Cancel obsolete task", OpenCodeTodoStatus.Cancelled, OpenCodeTodoPriority.Low),
                new OpenCodeTodoItem("Classify raw status", OpenCodeTodoStatus.Unknown, OpenCodeTodoPriority.Unknown) { RawStatus = "blocked-upstream" },
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsTaskProgress = true,
                TodoItems = fakeSession.TodoItems,
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.DoesNotContain(messages, message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));
            var assistant = Assert.Single(messages, message => ReadProperty<string>(message, "Id") == "msg-assistant");
            var toolBlock = Assert.Single(ReadTranscriptBlocks(assistant));
            Assert.Equal("Tool", ReadEnumName(toolBlock, "Kind"));
            var tool = ReadProperty<object>(toolBlock, "Tool");
            Assert.StartsWith("Todos — 0/5 complete — Running", ReadProperty<string>(tool, "Header"), StringComparison.Ordinal);
            Assert.False(ReadProperty<bool>(tool, "IsExpanded"));
            var collapsedTodoView = ReadProperty<object>(tool, "TodoDetails");
            Assert.Equal("# Todos", ReadProperty<string>(collapsedTodoView, "HeaderText"));
            Assert.Contains("# Todos", VisibleText(window));
            Assert.Contains("[•] Inspect task progress", VisibleText(window));
            var toolToggle = Assert.Single(control.GetVisualDescendants().OfType<Button>().Where(button => button.Name == "ToolDetailToggleButton" && IsEffectivelyVisible(button)));
            Assert.True(toolToggle.Focusable);
            Assert.Equal("Todos — 0/5 complete — Running; collapsed", AutomationProperties.GetName(toolToggle));
            Assert.Equal("Read-only todo list is visible. Press Enter or Space to show or hide original tool details.", AutomationProperties.GetHelpText(toolToggle));
            toolToggle.Focus();
            await WaitUntilAsync(() => toolToggle.IsFocused, TimeSpan.FromSeconds(2));
            toolToggle.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            await WaitForLayoutAsync(2);
            Assert.True(ReadProperty<bool>(tool, "IsExpanded"));
            Assert.Equal("Todos — 0/5 complete — Running; expanded", AutomationProperties.GetName(toolToggle));
            Assert.Equal(1, VisibleText(window).Count(text => string.Equals(text, "# Todos", StringComparison.Ordinal)));
            var todoView = ReadProperty<object>(tool, "TodoDetails");
            Assert.Equal("# Todos", ReadProperty<string>(todoView, "HeaderText"));
            Assert.Equal(["[•] Inspect task progress", "[ ] Run controls tests", "[ ] Resolve blocker (failed)", "[ ] Cancel obsolete task (cancelled)", "[ ] Classify raw status (blocked-upstream)"], ReadProperty<IEnumerable<object>>(todoView, "Items").Select(item => ReadProperty<string>(item, "DisplayText")).ToArray());
            Assert.Empty(window.GetVisualDescendants().OfType<CheckBox>().Where(IsEffectivelyVisible));
            var submitButton = control.FindControl<Button>("SubmitButton");
            Assert.NotNull(submitButton);
            Assert.Equal("Send", submitButton!.Content);

            fakeSession.SetTodoItemsForTest(
            [
                new OpenCodeTodoItem("Inspect task progress", OpenCodeTodoStatus.Completed, OpenCodeTodoPriority.High),
                new OpenCodeTodoItem("Run controls tests", OpenCodeTodoStatus.InProgress, OpenCodeTodoPriority.Medium),
            ]);
            await WaitForTranscriptAsync(control);

            var updatedMessages = ReadViewModelMessages(control).ToArray();
            Assert.DoesNotContain(updatedMessages, message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));
            var updatedAssistant = Assert.Single(updatedMessages, message => ReadProperty<string>(message, "Id") == "msg-assistant");
            Assert.Same(assistant, updatedAssistant);
            var updatedTool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(updatedAssistant)), "Tool");
            Assert.StartsWith("Todos — 1/2 complete — Running", ReadProperty<string>(updatedTool, "Header"), StringComparison.Ordinal);
            var updatedTodoView = ReadProperty<object>(updatedTool, "TodoDetails");
            Assert.Equal(["[✓] Inspect task progress", "[•] Run controls tests"], ReadProperty<IEnumerable<object>>(updatedTodoView, "Items").Select(item => ReadProperty<string>(item, "DisplayText")).ToArray());

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptTodoWriteParsesOwnInputPayloadBeforeLiveFallbackAndShowsCollapsedList()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady();
            fakeSession.SetStateForTest(OpenCodeSessionState.Running, "Running");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-user", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Plan from tool payload")]),
                CreateTestMessage("msg-assistant", OpenCodeMessageRole.Assistant, [new OpenCodeToolMessagePart("call-todo", "todowrite", OpenCodeToolStatus.Running, "Update todos", null, null)
                {
                    Input = """
                    {"todos":[{"content":"Inspect task progress","status":"completed"},{"content":"Run controls tests","status":"in_progress"},{"content":"Update docs","status":"pending"}]}
                    """,
                }]),
            ];
            fakeSession.TodoItems = [new OpenCodeTodoItem("Stale live todo should not replace payload", OpenCodeTodoStatus.InProgress, OpenCodeTodoPriority.High)];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsTaskProgress = true,
                TodoItems = fakeSession.TodoItems,
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);
            await WaitForLayoutAsync(2);

            var assistant = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == "msg-assistant");
            var tool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(assistant)), "Tool");
            Assert.Equal("Todos — 1/3 complete — Running", ReadProperty<string>(tool, "Header"));
            Assert.False(ReadProperty<bool>(tool, "IsExpanded"));
            var todoView = ReadProperty<object>(tool, "TodoDetails");
            Assert.Equal(["[✓] Inspect task progress", "[•] Run controls tests", "[ ] Update docs"], ReadProperty<IEnumerable<object>>(todoView, "Items").Select(item => ReadProperty<string>(item, "DisplayText")).ToArray());
            Assert.Contains("# Todos", VisibleText(window));
            Assert.Contains("[✓] Inspect task progress", VisibleText(window));

            var toggle = Assert.Single(control.GetVisualDescendants().OfType<Button>().Where(button => button.Name == "ToolDetailToggleButton" && IsEffectivelyVisible(button)));
            toggle.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            await WaitForLayoutAsync(2);
            Assert.True(ReadProperty<bool>(tool, "IsExpanded"));
            Assert.Equal(1, VisibleText(window).Count(text => string.Equals(text, "# Todos", StringComparison.Ordinal)));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptTodoWriteEmptyPayloadSuppressesLiveFallback()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady();
            fakeSession.SetStateForTest(OpenCodeSessionState.Running, "Running");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-user", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Empty tool payload")]),
                CreateTestMessage("msg-assistant", OpenCodeMessageRole.Assistant, [new OpenCodeToolMessagePart("call-todo-empty", "todowrite", OpenCodeToolStatus.Running, "Update todos", null, null)
                {
                    Input = "{\"todos\":[]}",
                }]),
            ];
            fakeSession.TodoItems = [new OpenCodeTodoItem("Live fallback should not attach", OpenCodeTodoStatus.InProgress, OpenCodeTodoPriority.High)];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsTaskProgress = true,
                TodoItems = fakeSession.TodoItems,
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var assistant = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == "msg-assistant");
            var tool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(assistant)), "Tool");
            Assert.Equal("Todos — 0/0 complete — Running", ReadProperty<string>(tool, "Header"));
            Assert.False(ReadProperty<bool>(tool, "HasTodoDetails"));
            var todoView = ReadProperty<object>(tool, "TodoDetails");
            Assert.Empty(ReadProperty<IEnumerable<object>>(todoView, "Items"));
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptHistoricalTodoWriteUsesOwnDetailsPayloadInsteadOfLaterLiveTodoItems()
    {
        await _session.Dispatch(async () =>
        {
            var completedMetadata = new OpenCodeMessageMetadata(null, null) { CompletedAt = DateTimeOffset.UtcNow.AddSeconds(-1) };
            var fakeSession = FakeSession.CreateReady();
            fakeSession.SetStateForTest(OpenCodeSessionState.Running, "Running");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-user-1", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("First turn")]),
                CreateTestMessage("msg-todo-old", OpenCodeMessageRole.Assistant, [new OpenCodeToolMessagePart("call-todo-old", "todowrite", OpenCodeToolStatus.Completed, "Update todos", null, null)
                {
                    Details = new Dictionary<string, string>
                    {
                        ["payload"] = "{\"todos\":[{\"content\":\"Historical complete\",\"status\":\"completed\"},{\"content\":\"Historical blocked\",\"status\":\"blocked-upstream\"}]}",
                    },
                }], completedMetadata),
                CreateTestMessage("msg-user-2", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Second turn without todo write")]),
            ];
            fakeSession.TodoItems = [new OpenCodeTodoItem("Fresh live item must not copy into history", OpenCodeTodoStatus.InProgress, OpenCodeTodoPriority.High)];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsTaskProgress = true,
                TodoItems = fakeSession.TodoItems,
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var priorAssistant = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == "msg-todo-old");
            var tool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(priorAssistant)), "Tool");
            Assert.Equal("Todos — 1/2 complete — Completed", ReadProperty<string>(tool, "Header"));
            var todoView = ReadProperty<object>(tool, "TodoDetails");
            Assert.Equal(["[✓] Historical complete", "[ ] Historical blocked (blocked-upstream)"], ReadProperty<IEnumerable<object>>(todoView, "Items").Select(item => ReadProperty<string>(item, "DisplayText")).ToArray());
            Assert.Contains("[✓] Historical complete", VisibleText(window));
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptNonTodoToolsDoNotParseTodoShapedPayloads()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateReady("parent-session");
            fakeSession.SetStateForTest(OpenCodeSessionState.WaitingForTool, "Using tools");
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsTaskProgress = true };
            fakeSession.Messages =
            [
                CreateTestMessage("msg-user", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Use tools")]),
                CreateTestMessage("msg-generic", OpenCodeMessageRole.Assistant, [new OpenCodeToolMessagePart("call-bash", "bash", OpenCodeToolStatus.Running, "Inspect", null, null)
                {
                    Input = "{\"todos\":[{\"content\":\"Generic should stay summary-only\",\"status\":\"completed\"}]}",
                }]),
                CreateTestMessage("msg-task", OpenCodeMessageRole.Assistant, [new OpenCodeToolMessagePart("call-task", "task", OpenCodeToolStatus.Running, "Review implementation", null, null)
                {
                    Input = "{\"todos\":[{\"content\":\"Task should stay title-only\",\"status\":\"completed\"}]}",
                }]),
            ];
            fakeSession.SetSemanticRows(("msg-generic", OpenCodeTranscriptSemanticRowKind.Ordinary, null),
                ("msg-task", OpenCodeTranscriptSemanticRowKind.Ordinary, null));
            fakeSession.ChildTaskLifecycles =
            [
                new OpenCodeChildTaskLifecycle(
                    new OpenCodeSessionReference("child-session", "parent-session", "Review task", "subagent", null, null, "msg-task", "call-task"),
                    "parent-session",
                    "msg-task",
                    "call-task",
                    OpenCodeToolStatus.Running,
                    now),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var messages = ReadViewModelMessages(control).ToArray();
            var genericTool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(Assert.Single(messages, message => ReadProperty<string>(message, "Id") == "msg-generic"))), "Tool");
            var taskTool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(Assert.Single(messages, message => ReadProperty<string>(message, "Id") == "msg-task"))), "Tool");
            Assert.Equal("Bash — Running", ReadProperty<string>(genericTool, "Header"));
            Assert.Equal("Tool — task: Review implementation — Running", ReadProperty<string>(taskTool, "Header"));
            Assert.False(ReadProperty<bool>(genericTool, "HasTodoDetails"));
            Assert.False(ReadProperty<bool>(taskTool, "HasTodoDetails"));
            Assert.DoesNotContain("# Todos", VisibleText(window));
            Assert.DoesNotContain("Generic should stay summary-only", VisibleText(window));
            Assert.DoesNotContain("Task should stay title-only", VisibleText(window));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptTodoAliasesStayGenericAtTopLevelAndInsideWorkingProjection()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady();
            fakeSession.SetStateForTest(OpenCodeSessionState.WaitingForTool, "Using tools");
            fakeSession.TodoItems = [new OpenCodeTodoItem("Must not attach", OpenCodeTodoStatus.InProgress, OpenCodeTodoPriority.High)];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsTaskProgress = true,
                TodoItems = fakeSession.TodoItems,
            };
            fakeSession.Messages =
            [
                CreateTestMessage("msg-top", OpenCodeMessageRole.Assistant, [new OpenCodeToolMessagePart("call-top", "plugin.todowrite", OpenCodeToolStatus.Running, "Plugin todos", null, null)
                {
                    Input = "{\"todos\":[{\"content\":\"Top alias\",\"status\":\"completed\"}]}",
                }]),
                CreateTestMessage("msg-start", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Start")]),
                CreateTestMessage("msg-nested", OpenCodeMessageRole.Assistant, [new OpenCodeToolMessagePart("call-nested", "todo", OpenCodeToolStatus.Running, "Alias todos", null, null)
                {
                    Input = "{\"todos\":[{\"content\":\"Nested alias\",\"status\":\"completed\"}]}",
                }]),
                CreateTestMessage("msg-final", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Final")]),
            ];
            fakeSession.SetSemanticRows(
                ("msg-nested", OpenCodeTranscriptSemanticRowKind.Working, "msg-start"),
                ("msg-final", OpenCodeTranscriptSemanticRowKind.Final, "msg-start"));
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var top = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(
                Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == "msg-top"))), "Tool");
            var workingMessage = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal));
            var working = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(workingMessage)), "Working");
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = working }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForTranscriptAsync(control);
            var nestedMessage = Assert.Single(ReadProperty<IEnumerable<object>>(working, "Messages"));
            var nested = ReadProperty<object>(Assert.Single(ReadProperty<IEnumerable<object>>(nestedMessage, "Blocks")), "Tool");

            Assert.Equal("Tool — plugin.todowrite: Plugin todos — Running", ReadProperty<string>(top, "Header"));
            Assert.Equal("Tool — todo: Alias todos — Running", ReadProperty<string>(nested, "Header"));
            Assert.False(ReadProperty<bool>(top, "HasTodoDetails"));
            Assert.False(ReadProperty<bool>(nested, "HasTodoDetails"));
            Assert.DoesNotContain("# Todos", VisibleText(window));
            Assert.DoesNotContain("Top alias", VisibleText(window));
            Assert.DoesNotContain("Nested alias", VisibleText(window));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptTodoWriteLiveDetailsDoNotAttachToPriorCompletedRowAfterNewTurnWithoutTodoWrite()
    {
        await _session.Dispatch(async () =>
        {
            var completedMetadata = new OpenCodeMessageMetadata(null, null) { CompletedAt = DateTimeOffset.UtcNow.AddSeconds(-1) };
            var fakeSession = FakeSession.CreateReady();
            fakeSession.SetStateForTest(OpenCodeSessionState.Running, "Running");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-user-1", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("First turn")]),
                CreateTestMessage("msg-assistant-1", OpenCodeMessageRole.Assistant, [new OpenCodeToolMessagePart("call-todo-old", "todowrite", OpenCodeToolStatus.Completed, "Update todos", null, null)], completedMetadata),
                CreateTestMessage("msg-user-2", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Second turn without todo write")]),
            ];
            fakeSession.TodoItems = [new OpenCodeTodoItem("Fresh later todo", OpenCodeTodoStatus.InProgress, OpenCodeTodoPriority.High)];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsTaskProgress = true,
                TodoItems = fakeSession.TodoItems,
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.DoesNotContain(messages, message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));
            var priorAssistant = Assert.Single(messages, message => ReadProperty<string>(message, "Id") == "msg-assistant-1");
            var tool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(priorAssistant)), "Tool");
            Assert.Equal("Todos — Completed", ReadProperty<string>(tool, "Header"));
            Assert.DoesNotContain("Todos — Todos", ReadProperty<string>(tool, "Header"), StringComparison.Ordinal);
            Assert.False(ReadProperty<bool>(tool, "HasTodoDetails"));
            Assert.Null(ReadProperty<object?>(tool, "TodoDetails"));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptMultipleCompletedTodoWritesRenderCompactDoodadsWithoutStandaloneTodoBlock()
    {
        await _session.Dispatch(async () =>
        {
            var completedMetadata = new OpenCodeMessageMetadata(null, null) { CompletedAt = DateTimeOffset.UtcNow.AddSeconds(-1) };
            var fakeSession = FakeSession.CreateReady();
            fakeSession.Messages =
            [
                CreateTestMessage("msg-user-1", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("First todo update")]),
                CreateTestMessage("msg-todo-1", OpenCodeMessageRole.Assistant, [new OpenCodeToolMessagePart("call-todo-1", "todowrite", OpenCodeToolStatus.Completed, "Update todos", null, null)], completedMetadata),
                CreateTestMessage("msg-user-2", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Second todo update")]),
                CreateTestMessage("msg-todo-2", OpenCodeMessageRole.Assistant, [new OpenCodeToolMessagePart("call-todo-2", "todowrite", OpenCodeToolStatus.Completed, "Update todos", null, null)], completedMetadata),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsTaskProgress = true };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(["msg-user-1", "msg-todo-1", "msg-user-2", "msg-todo-2"], messages.Select(message => ReadProperty<string>(message, "Id")).ToArray());
            Assert.DoesNotContain(messages, message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));
            Assert.DoesNotContain("# Todos", VisibleText(window));

            var todoTools = messages
                .Where(message => ReadProperty<string>(message, "Id").StartsWith("msg-todo-", StringComparison.Ordinal))
                .Select(message => ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(message)), "Tool"))
                .ToArray();
            Assert.Equal(2, todoTools.Length);
            Assert.All(todoTools, tool =>
            {
                Assert.Equal("Todos — Completed", ReadProperty<string>(tool, "Header"));
                Assert.False(ReadProperty<bool>(tool, "IsExpanded"));
                Assert.False(ReadProperty<bool>(tool, "HasTodoDetails"));
            });
            Assert.Equal(["Todos — Completed; collapsed", "Todos — Completed; collapsed"], control.GetVisualDescendants().OfType<Button>().Where(button => button.Name == "ToolDetailToggleButton" && IsEffectivelyVisible(button)).Select(AutomationProperties.GetName).ToArray());

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptTodoProgressWithoutTodoWriteDoesNotAppendFallbackRowsAcrossTurns()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady();
            fakeSession.SetStateForTest(OpenCodeSessionState.Running, "Running");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-user-1", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("First turn")]),
                CreateTestMessage("msg-assistant-1", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Working")], new OpenCodeMessageMetadata(null, null) { CompletedAt = DateTimeOffset.UtcNow.AddSeconds(-1) }),
            ];
            fakeSession.TodoItems = [new OpenCodeTodoItem("Carry retained todo", OpenCodeTodoStatus.InProgress, OpenCodeTodoPriority.High)];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsTaskProgress = true,
                TodoItems = fakeSession.TodoItems,
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));

            fakeSession.Messages =
            [
                .. fakeSession.Messages,
                CreateTestMessage("msg-user-2", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Second turn")]),
            ];
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitForTranscriptAsync(control);

            var staleTurnMessages = ReadViewModelMessages(control).ToArray();
            Assert.DoesNotContain(staleTurnMessages, message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));

            fakeSession.SetTodoItemsForTest([new OpenCodeTodoItem("Fresh second-turn todo", OpenCodeTodoStatus.Pending, OpenCodeTodoPriority.Medium)]);
            await WaitForLayoutAsync(4);

            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptTodoFallbackRowsRemainSuppressedWhenTaskProgressGateChanges()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady();
            fakeSession.SetStateForTest(OpenCodeSessionState.Running, "Running");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-user-1", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("First turn")]),
                CreateTestMessage("msg-assistant-1", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Working")], new OpenCodeMessageMetadata(null, null) { CompletedAt = DateTimeOffset.UtcNow.AddSeconds(-1) }),
            ];
            fakeSession.TodoItems = [new OpenCodeTodoItem("Initial gated todo", OpenCodeTodoStatus.InProgress, OpenCodeTodoPriority.High)];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsTaskProgress = true,
                TodoItems = fakeSession.TodoItems,
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            fakeSession.Messages =
            [
                .. fakeSession.Messages,
                CreateTestMessage("msg-user-2", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Second turn")]),
            ];
            fakeSession.SetTodoItemsForTest([new OpenCodeTodoItem("Second gated todo", OpenCodeTodoStatus.Pending, OpenCodeTodoPriority.Medium)]);
            await WaitForLayoutAsync(4);
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));

            control.FeatureToggles = OpenCodeFeatureToggles.Default with { ShowTaskProgress = false };
            await WaitForLayoutAsync(4);
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));

            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsTaskProgress = false };
            control.FeatureToggles = OpenCodeFeatureToggles.Default;
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Capabilities);
            await WaitForTranscriptAsync(control);
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptTodoFallbackRowsRemainSuppressedWithQueuedFollowUp()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Running, "Working");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-initial", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Initial prompt")]),
                CreateTestMessage("msg-assistant-streaming", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Still answering")]),
            ];
            fakeSession.TodoItems = [new OpenCodeTodoItem("Keep active work anchored", OpenCodeTodoStatus.InProgress, OpenCodeTodoPriority.High)];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsTaskProgress = true,
                TodoItems = fakeSession.TodoItems,
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));

            fakeSession.Messages =
            [
                .. fakeSession.Messages,
                CreateQueuedFollowUp(),
            ];
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitForTranscriptAsync(control);

            var messages = ReadViewModelMessages(control).ToArray();
            var followUp = Assert.Single(messages, message => ReadProperty<string>(message, "Id") == "msg-follow-up");
            Assert.True(ReadBoolProperty(followUp, "IsQueued"));
            Assert.DoesNotContain(messages, message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptTodoWriteReplacementReceivesFreshLiveTodoItemsWithSameFingerprint()
    {
        await _session.Dispatch(async () =>
        {
            var completedMetadata = new OpenCodeMessageMetadata(null, null) { CompletedAt = DateTimeOffset.UtcNow.AddSeconds(-1) };
            var todoItems = new[] { new OpenCodeTodoItem("Repeatable checklist", OpenCodeTodoStatus.Pending, OpenCodeTodoPriority.Medium) };
            var fakeSession = FakeSession.CreateReady();
            fakeSession.SetStateForTest(OpenCodeSessionState.Running, "Running");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-user-1", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("First turn")]),
                CreateTestMessage("msg-assistant-1", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Done")], completedMetadata),
            ];
            fakeSession.TodoItems = todoItems;
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsTaskProgress = true,
                TodoItems = fakeSession.TodoItems,
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));

            fakeSession.SetStateForTest(OpenCodeSessionState.WaitingForTool, "Using tools");
            fakeSession.Messages =
            [
                .. fakeSession.Messages,
                CreateTestMessage("msg-user-2", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Second turn")]),
                CreateTestMessage("msg-todo-write", OpenCodeMessageRole.Assistant, [new OpenCodeToolMessagePart("call-todo", "todowrite", OpenCodeToolStatus.Running, "Update todos", null, null)]),
            ];
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitForTranscriptAsync(control);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.DoesNotContain(messages, message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));
            var freshTodo = Assert.Single(messages, message => ReadProperty<string>(message, "Id") == "msg-todo-write");
            var tool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(freshTodo)), "Tool");
            Assert.StartsWith("Todos — 0/1 complete — Running", ReadProperty<string>(tool, "Header"), StringComparison.Ordinal);
            var todoView = ReadProperty<object>(tool, "TodoDetails");
            Assert.Equal(["[ ] Repeatable checklist"], ReadProperty<IEnumerable<object>>(todoView, "Items").Select(item => ReadProperty<string>(item, "DisplayText")).ToArray());

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptTodoWriteReplacementStaysInSourceMessageOrderWithoutDuplicateRows()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady();
            fakeSession.SetStateForTest(OpenCodeSessionState.WaitingForTool, "Using tools");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-user", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Plan the work")]),
                CreateTestMessage("msg-tools", OpenCodeMessageRole.Assistant, [new OpenCodeToolMessagePart("call-todo", "todowrite", OpenCodeToolStatus.Running, "Update todos", null, null)]),
                CreateTestMessage("msg-tail", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Continuing")]),
            ];
            fakeSession.SetSemanticRows(("msg-tools", OpenCodeTranscriptSemanticRowKind.Ordinary, null),
                ("msg-tail", OpenCodeTranscriptSemanticRowKind.Ordinary, null));
            fakeSession.TodoItems = [new OpenCodeTodoItem("Implement transcript todos", OpenCodeTodoStatus.InProgress, OpenCodeTodoPriority.High)];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsTaskProgress = true,
                TodoItems = fakeSession.TodoItems,
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.DoesNotContain(messages, message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));
            Assert.Equal(["msg-user", "msg-tools", "msg-tail"], messages.Select(message => ReadProperty<string>(message, "Id")).ToArray());
            var tool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(messages[1])), "Tool");
            Assert.StartsWith("Todos — 0/1 complete — Running", ReadProperty<string>(tool, "Header"), StringComparison.Ordinal);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptTodoWriteReplacementRendersInsideWorkingProjection()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady();
            fakeSession.SetStateForTest(OpenCodeSessionState.WaitingForTool, "Using tools");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-start", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Plan with hidden todo")]),
                CreateTestMessage("msg-todo-tool", OpenCodeMessageRole.Assistant, [new OpenCodeToolMessagePart("call-todo", "todowrite", OpenCodeToolStatus.Running, "Update todos", null, null)]),
                CreateTestMessage("msg-final", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Continuing")]),
            ];
            fakeSession.TodoItems = [new OpenCodeTodoItem("Anchor under working row", OpenCodeTodoStatus.InProgress, OpenCodeTodoPriority.High)];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsTaskProgress = true,
                TodoItems = fakeSession.TodoItems,
            };
            fakeSession.SetSemanticRows(
                ("msg-todo-tool", OpenCodeTranscriptSemanticRowKind.Working, "msg-start"),
                ("msg-final", OpenCodeTranscriptSemanticRowKind.Final, "msg-start"));
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal("msg-start", ReadProperty<string>(messages[0], "Id"));
            Assert.StartsWith("oca-working:", ReadProperty<string>(messages[1], "Id"), StringComparison.Ordinal);
            Assert.Equal("msg-final", ReadProperty<string>(messages[2], "Id"));
            Assert.DoesNotContain(messages, message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));
            var workingBlock = Assert.Single(ReadTranscriptBlocks(messages[1]));
            var working = ReadProperty<object>(workingBlock, "Working");
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = working }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForTranscriptAsync(control);
            var nestedMessages = ReadProperty<IEnumerable<object>>(working, "Messages").ToArray();
            var hiddenTool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(Assert.Single(nestedMessages))), "Tool");
            Assert.StartsWith("Todos — 0/1 complete — Running", ReadProperty<string>(hiddenTool, "Header"), StringComparison.Ordinal);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptActiveToolActivityStaysSuppressedWhenToolIsNestedInWorkingRow()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady();
            fakeSession.SetStateForTest(OpenCodeSessionState.WaitingForTool, "Using tools");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-start", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Run hidden tool")]),
                CreateTestMessage("msg-tool", OpenCodeMessageRole.Assistant, [new OpenCodeToolMessagePart("call-bash", "bash", OpenCodeToolStatus.Running, "Checking repo", "git status --short", null)]),
                CreateTestMessage("msg-final", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Tool result summarized")]),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsTaskProgress = true,
            };
            fakeSession.SetSemanticRows(
                ("msg-tool", OpenCodeTranscriptSemanticRowKind.Working, "msg-start"),
                ("msg-final", OpenCodeTranscriptSemanticRowKind.Final, "msg-start"));
            fakeSession.SetToolActivitiesForTest([new OpenCodeToolActivity("call-bash", "bash", OpenCodeToolStatus.Running, "Checking repo", "git status --short", DateTimeOffset.UtcNow)]);
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var messages = ReadViewModelMessages(control).ToArray();
            var rowIds = messages.Select(message => ReadProperty<string>(message, "Id")).ToArray();
            Assert.Equal(3, rowIds.Length);
            Assert.Equal("msg-start", rowIds[0]);
            Assert.StartsWith("oca-working:", rowIds[1], StringComparison.Ordinal);
            Assert.Equal("msg-final", rowIds[2]);
            Assert.DoesNotContain(rowIds, id => string.Equals(id, "msg-tool", StringComparison.Ordinal));
            Assert.DoesNotContain(rowIds, id => id.StartsWith("oca-activity:", StringComparison.Ordinal));
            var working = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(messages[1])), "Working");
            Assert.Empty(((OpenCodeWorkingSpanViewItem)working).Messages);
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = working }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForTranscriptAsync(control);
            var nestedMessage = Assert.Single(ReadProperty<IEnumerable<object>>(working, "Messages"));
            Assert.Equal("msg-tool", ReadProperty<string>(nestedMessage, "Id"));
            var nestedTool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(nestedMessage)), "Tool");
            Assert.Equal("Bash — Running", ReadProperty<string>(nestedTool, "Header"));

            var diagnostics = await control.ExportDiagnosticSnapshotAsync(new OpenCodeDiagnosticCaptureOptions(IncludeText: true));
            Assert.Contains(diagnostics.Projection.Rows, row => row.BlockKinds.Contains("Working") && row.Blocks.Any(block => block.NestedMessageIds.Contains("msg-tool")));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptSupplementsClearOnResetAndSessionRebind()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady("session-one");
            fakeSession.SetStateForTest(OpenCodeSessionState.WaitingForTool, "Using tools");
            fakeSession.Messages = [CreateTestMessage("msg-user", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Do work")])];
            fakeSession.TodoItems = [new OpenCodeTodoItem("Session one todo", OpenCodeTodoStatus.InProgress, OpenCodeTodoPriority.High)];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsTaskProgress = true,
                TodoItems = fakeSession.TodoItems,
            };
            fakeSession.SetToolActivitiesForTest([new OpenCodeToolActivity("call-bash", "bash", OpenCodeToolStatus.Running, "Checking", "git status", DateTimeOffset.UtcNow)]);
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-activity:", StringComparison.Ordinal));

            await control.ResetAsync();
            await WaitForLayoutAsync(4);
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-activity:", StringComparison.Ordinal));

            var otherSession = FakeSession.CreateReady("session-two");
            otherSession.Messages = [CreateTestMessage("msg-other", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Other session")])];
            otherSession.Capabilities = otherSession.Capabilities with { SupportsTaskProgress = true };
            control.Session = otherSession;
            await WaitForLayoutAsync(4);

            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-activity:", StringComparison.Ordinal));

            window.Close();
            await otherSession.DisposeAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptActivityRowsAreSuppressedWhenOnlyToolActivityChanges()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady();
            fakeSession.SetStateForTest(OpenCodeSessionState.WaitingForTool, "Using tools");
            fakeSession.Messages = [CreateTestMessage("msg-user", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("List files")])];
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsTaskProgress = true };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-activity:", StringComparison.Ordinal));

            fakeSession.SetToolActivitiesForTest(
            [
                new OpenCodeToolActivity("call-bash", "bash", OpenCodeToolStatus.Running, "Checking repo", "git status --short", DateTimeOffset.UtcNow),
            ]);
            await WaitForLayoutAsync(4);

            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-activity:", StringComparison.Ordinal));

            fakeSession.SetToolActivitiesForTest(
            [
                new OpenCodeToolActivity("call-bash", "bash", OpenCodeToolStatus.Running, "Checking repo", "dotnet test", DateTimeOffset.UtcNow.AddSeconds(1)),
            ]);
            await WaitForLayoutAsync(4);
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-activity:", StringComparison.Ordinal));

            fakeSession.CompleteToolActivities();
            await WaitForLayoutAsync(4);
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-activity:", StringComparison.Ordinal));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task FilePathOnlyFactChangesInvalidateTopLevelAndNestedToolRows()
    {
        await _session.Dispatch(async () =>
        {
            static OpenCodeToolMessagePart FileTool(string callId, string path) =>
                new(callId, callId == "call-read" ? "read" : "edit", OpenCodeToolStatus.Completed, null, null, null)
                {
                    Input = "{\"unchanged\":true}",
                    PresentationFacts = new OpenCodeToolPresentationFacts { FilePath = path, ReplaceAll = false },
                };

            var nested = CreateTestMessage("msg-nested-file", OpenCodeMessageRole.Assistant, [FileTool("call-edit", "nested/one.cs")]);
            var fakeSession = FakeSession.CreateReady();
            fakeSession.Messages =
            [
                CreateTestMessage("msg-top-file", OpenCodeMessageRole.Assistant, [FileTool("call-read", "top/one.cs")]),
                CreateTestMessage("msg-start-file", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("start")]),
                nested,
                CreateTestMessage("msg-final-file", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("done")]),
            ];
            fakeSession.SetSemanticRows(
                ("msg-nested-file", OpenCodeTranscriptSemanticRowKind.Working, "msg-start-file"),
                ("msg-final-file", OpenCodeTranscriptSemanticRowKind.Final, "msg-start-file"));
            var control = new OpenCodeControl { Session = fakeSession };
            await using var mount = MountControlForPresentation(control, fakeSession);
            await WaitUntilAsync(() => ReadViewModelMessages(control).Any(row => ReadProperty<string>(row, "Id").StartsWith("oca-working:", StringComparison.Ordinal)), TimeSpan.FromSeconds(2));
            var rows = ReadViewModelMessages(control).ToArray();
            var workingId = Assert.Single(rows.Select(row => ReadProperty<string>(row, "Id")), id => id.StartsWith("oca-working:", StringComparison.Ordinal));
            var topBefore = ReadRenderFingerprint(control, "msg-top-file");
            var nestedBefore = ReadRenderFingerprint(control, workingId);

            var changedNested = nested with { Parts = [FileTool("call-edit", "nested/two.cs")] };
            fakeSession.Messages =
            [
                CreateTestMessage("msg-top-file", OpenCodeMessageRole.Assistant, [FileTool("call-read", "top/two.cs")]),
                CreateTestMessage("msg-start-file", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("start")]),
                changedNested,
                CreateTestMessage("msg-final-file", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("done")]),
            ];
            fakeSession.SetSemanticRows(
                ("msg-nested-file", OpenCodeTranscriptSemanticRowKind.Working, "msg-start-file"),
                ("msg-final-file", OpenCodeTranscriptSemanticRowKind.Final, "msg-start-file"));
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitUntilAsync(
                () => ReadRenderFingerprint(control, "msg-top-file") != topBefore
                    && ReadRenderFingerprint(control, workingId) != nestedBefore,
                TimeSpan.FromSeconds(2));

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TaskActivitySummaryChangeUpdatesOnlyOwningTranscriptTaskRowAfterInputYield()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateReady("parent-session");
            fakeSession.SetStateForTest(OpenCodeSessionState.WaitingForTool, "Using tasks");
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsTaskProgress = true };
            fakeSession.Messages =
            [
                CreateTestMessage("msg-user", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Delegate work")]),
                CreateTestMessage("msg-task-one", OpenCodeMessageRole.Assistant, [new OpenCodeToolMessagePart("call-task-one", "task", OpenCodeToolStatus.Running, "Review implementation", "review src", null)]),
                CreateTestMessage("msg-task-two", OpenCodeMessageRole.Assistant, [new OpenCodeToolMessagePart("call-task-two", "task", OpenCodeToolStatus.Running, "Check tests", "test src", null)]),
            ];
            fakeSession.SetSemanticRows(("msg-task-one", OpenCodeTranscriptSemanticRowKind.Ordinary, null),
                ("msg-task-two", OpenCodeTranscriptSemanticRowKind.Ordinary, null));
            fakeSession.ChildTaskLifecycles =
            [
                CreateExactTaskLifecycle(
                    new OpenCodeSessionReference("child-one", "parent-session", "Review task", "subagent", null, null, "msg-task-one", "call-task-one"),
                    "parent-session",
                    "msg-task-one",
                    "call-task-one",
                    OpenCodeToolStatus.Running,
                    now),
                CreateExactTaskLifecycle(
                    new OpenCodeSessionReference("child-two", "parent-session", "Test task", "subagent", null, null, "msg-task-two", "call-task-two"),
                    "parent-session",
                    "msg-task-two",
                    "call-task-two",
                    OpenCodeToolStatus.Running,
                    now),
            ];
            fakeSession.ChildTaskActivitySummaries = new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>()
            {
                [new OpenCodeSessionBoundTaskKey("parent-session", "msg-task-one", "call-task-one")] = new("bash", OpenCodeToolStatus.Running, "initial one", now),
                [new OpenCodeSessionBoundTaskKey("parent-session", "msg-task-two", "call-task-two")] = new("bash", OpenCodeToolStatus.Running, "initial two", now),
            };
            var control = new OpenCodeControl { Session = fakeSession };
            await using var mount = MountControlForPresentation(control, fakeSession);

            await WaitUntilAsync(() => ReadViewModelMessages(control).Count() == 3, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(
                () => string.Equals(ReadTaskActivitySummaryText(control, "msg-task-one"), "↳ Bash: initial one", StringComparison.Ordinal)
                    && string.Equals(ReadTaskActivitySummaryText(control, "msg-task-two"), "↳ Bash: initial two", StringComparison.Ordinal),
                TimeSpan.FromSeconds(2));

            var firstBefore = ReadRenderFingerprint(control, "msg-task-one");
            var secondBefore = ReadRenderFingerprint(control, "msg-task-two");
            fakeSession.ChildTaskActivitySummaries = new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>()
            {
                [new OpenCodeSessionBoundTaskKey("parent-session", "msg-task-one", "call-task-one")] = new("bash", OpenCodeToolStatus.Running, "updated one", now.AddSeconds(1)),
                [new OpenCodeSessionBoundTaskKey("parent-session", "msg-task-two", "call-task-two")] = new("bash", OpenCodeToolStatus.Running, "initial two", now.AddSeconds(1)),
            };
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
            var inputCheckpoint = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            Dispatcher.UIThread.Post(
                () => inputCheckpoint.SetResult(ReadTaskActivitySummaryText(control, "msg-task-one")),
                DispatcherPriority.Input);

            Assert.Equal("↳ Bash: initial one", await inputCheckpoint.Task.WaitAsync(TimeSpan.FromSeconds(2)));
            await WaitUntilAsync(
                () => string.Equals(ReadTaskActivitySummaryText(control, "msg-task-one"), "↳ Bash: updated one", StringComparison.Ordinal),
                TimeSpan.FromSeconds(2));

            Assert.NotEqual(firstBefore, ReadRenderFingerprint(control, "msg-task-one"));
            Assert.Equal(secondBefore, ReadRenderFingerprint(control, "msg-task-two"));

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task ToolActivityNarrowSyncUpdatesTaskReplacementNestedInWorkingRow()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateReady("parent-session");
            fakeSession.SetStateForTest(OpenCodeSessionState.WaitingForTool, "Using task");
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsTaskProgress = true,
            };
            fakeSession.Messages =
            [
                CreateTestMessage("msg-start", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Delegate hidden work")]),
                CreateTestMessage("msg-task", OpenCodeMessageRole.Assistant, [new OpenCodeToolMessagePart("call-task", "task", OpenCodeToolStatus.Running, "Review implementation", "review src", null)]),
                CreateTestMessage("msg-final", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Continuing")]),
            ];
            fakeSession.SetSemanticRows(
                ("msg-task", OpenCodeTranscriptSemanticRowKind.Working, "msg-start"),
                ("msg-final", OpenCodeTranscriptSemanticRowKind.Final, "msg-start"));
            fakeSession.ChildTaskLifecycles =
            [
                CreateExactTaskLifecycle(
                    new OpenCodeSessionReference("child-session", "parent-session", "Review task", "subagent", null, null, "msg-task", "call-task"),
                    "parent-session",
                    "msg-task",
                    "call-task",
                    OpenCodeToolStatus.Running,
                    now),
            ];
            fakeSession.ChildTaskActivitySummaries = new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>()
            {
                [new OpenCodeSessionBoundTaskKey("parent-session", "msg-task", "call-task")] = new("bash", OpenCodeToolStatus.Running, "initial hidden", now),
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 360, Height = 700, Content = control };
            window.Show(); await WaitForTranscriptAsync(control);

            await WaitUntilAsync(() => ReadViewModelMessages(control).Any(), TimeSpan.FromSeconds(2));
            var initialIds = ReadViewModelMessages(control).Select(message => ReadProperty<string>(message, "Id")).ToArray();
            var workingRowId = Assert.Single(initialIds, id => id.StartsWith("oca-working:", StringComparison.Ordinal));
            Assert.Equal(["msg-start", workingRowId, "msg-final"], initialIds);
            Assert.DoesNotContain(initialIds, id => id.StartsWith("oca-activity:", StringComparison.Ordinal));
            var workingMessage = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == workingRowId);
            var working = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(workingMessage)), "Working");
            InvokeNonPublicHandler(
                control,
                "OnTranscriptDetailToggleClick",
                new Button { CommandParameter = working },
                new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForTranscriptAsync(control);
            Assert.Equal("↳ Bash: initial hidden", ReadWorkingNestedTaskActivitySummaryText(control, "msg-task"));
            var nestedToggle = Assert.Single(control.GetVisualDescendants().OfType<Button>(), button =>
                button.Name == "ToolDetailToggleButton" && IsEffectivelyVisible(button));
            var nestedGrid = Assert.IsType<Grid>(nestedToggle.Content);
            var nestedHeader = Assert.Single(nestedGrid.Children.OfType<DockPanel>(), panel => Grid.GetRow(panel) == 0);
            var nestedActivityRow = Assert.Single(nestedGrid.Children.OfType<DockPanel>(), panel => Grid.GetRow(panel) == 1);
            var nestedBody = Assert.Single(nestedHeader.Children.OfType<TextBlock>(), block => block.Classes.Contains("toolHeaderText"));
            var nestedStatus = Assert.Single(nestedHeader.Children.OfType<TextBlock>(), block => !block.Classes.Contains("toolHeaderText"));
            var nestedActivity = Assert.Single(nestedActivityRow.Children.OfType<TextBlock>(), block => block.Classes.Contains("toolActivityText"));
            var nestedIndicator = Assert.Single(nestedHeader.Children.OfType<Grid>());
            var nestedRunning = Assert.Single(nestedIndicator.Children.OfType<Grid>());
            var nestedRunningArc = Assert.Single(nestedRunning.Children.OfType<ShapePath>());
            AssertBrushColor(nestedBody.Foreground, "#9AA6B4", "Nested Working Task title foreground");
            AssertBrushColor(nestedStatus.Foreground, "#9AA6B4", "Nested Working Task literal status foreground");
            AssertBrushColor(nestedActivity.Foreground, "#6F7B89", "Nested Working Task activity foreground");
            AssertBrushColor(nestedRunningArc.Stroke, "#9AA6B4", "Nested Working Task running indicator foreground");
            Assert.False(nestedStatus.IsVisible);
            Assert.Contains("taskRunningIndicator", nestedRunning.Classes);
            Assert.Same(BalancedMiddleTextTrimming.Instance, nestedActivity.TextTrimming);
            var workingBefore = ReadRenderFingerprint(control, workingRowId);
            var tailBefore = ReadRenderFingerprint(control, "msg-final");
            var beforeDiagnostics = await control.ExportDiagnosticSnapshotAsync(new OpenCodeDiagnosticCaptureOptions(HistoryLimit: 100));
            var beforePresentationSequence = beforeDiagnostics.PresentationEvents
                .Where(static entry => string.Equals(entry.Phase, "sync-applied", StringComparison.Ordinal))
                .Select(static entry => entry.Sequence)
                .DefaultIfEmpty()
                .Max();

            fakeSession.ChildTaskActivitySummaries = new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>()
            {
                [new OpenCodeSessionBoundTaskKey("parent-session", "msg-task", "call-task")] = new("bash", OpenCodeToolStatus.Running, "updated hidden", now.AddSeconds(1)),
            };
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);

            // The replacement Working row is staged before its nested children.
            // Inspect the committed tree, not an intermediate empty collection.
            await WaitForTranscriptAsync(control);
            Assert.Equal("↳ Bash: updated hidden", ReadWorkingNestedTaskActivitySummaryText(control, "msg-task"));
            var afterIds = ReadViewModelMessages(control).Select(message => ReadProperty<string>(message, "Id")).ToArray();
            var afterDiagnostics = await control.ExportDiagnosticSnapshotAsync(new OpenCodeDiagnosticCaptureOptions(HistoryLimit: 100));

            Assert.Equal(initialIds, afterIds);
            Assert.NotEqual(workingBefore, ReadRenderFingerprint(control, workingRowId));
            Assert.Equal(tailBefore, ReadRenderFingerprint(control, "msg-final"));
            Assert.Contains(
                afterDiagnostics.PresentationEvents,
                entry => entry.Sequence > beforePresentationSequence
                    && string.Equals(entry.Phase, "sync-applied", StringComparison.Ordinal)
                    && string.Equals(entry.Scope, nameof(OpenCodeControlSyncScope.ToolActivity), StringComparison.Ordinal)
                    && entry.ProjectedRowCount == 3
                    && entry.RowsApplied == 1
                    && entry.RowsChanged == 1);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TimestampOnlyTaskActivityChangeDoesNotQueuePresentationSync()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateReady("parent-session");
            fakeSession.SetStateForTest(OpenCodeSessionState.WaitingForTool, "Using task");
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsTaskProgress = true };
            fakeSession.Messages =
            [
                CreateTestMessage("msg-task", OpenCodeMessageRole.Assistant, [new OpenCodeToolMessagePart("call-task", "task", OpenCodeToolStatus.Running, "Review implementation", "review src", null)]),
            ];
            fakeSession.ChildTaskLifecycles =
            [
                CreateExactTaskLifecycle(
                    new OpenCodeSessionReference("child-session", "parent-session", "Review task", "subagent", null, null, "msg-task", "call-task"),
                    "parent-session",
                    "msg-task",
                    "call-task",
                    OpenCodeToolStatus.Running,
                    now),
            ];
            fakeSession.ChildTaskActivitySummaries = new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>()
            {
                [new OpenCodeSessionBoundTaskKey("parent-session", "msg-task", "call-task")] = new("bash", OpenCodeToolStatus.Running, "same visible text", now),
            };
            var control = new OpenCodeControl { Session = fakeSession };
            await using var mount = MountControlForPresentation(control, fakeSession);

            await WaitUntilAsync(() => ReadViewModelMessages(control).Count() == 1, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(
                () => string.Equals(ReadTaskActivitySummaryText(control, "msg-task"), "↳ Bash: same visible text", StringComparison.Ordinal),
                TimeSpan.FromSeconds(2));
            await WaitForLayoutAsync(4);

            var beforeFingerprint = ReadRenderFingerprint(control, "msg-task");
            var beforeDiagnostics = await control.ExportDiagnosticSnapshotAsync(new OpenCodeDiagnosticCaptureOptions(HistoryLimit: 100));
            var beforeSyncAppliedSequence = beforeDiagnostics.SyncEvents
                .Where(static entry => string.Equals(entry.Phase, "sync-applied", StringComparison.Ordinal))
                .Select(static entry => entry.Sequence)
                .DefaultIfEmpty()
                .Max();
            fakeSession.ChildTaskActivitySummaries = new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>()
            {
                [new OpenCodeSessionBoundTaskKey("parent-session", "msg-task", "call-task")] = new("bash", OpenCodeToolStatus.Running, "same visible text", now.AddSeconds(30)),
            };
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
            await WaitForTranscriptAsync(control);

            var afterDiagnostics = await control.ExportDiagnosticSnapshotAsync(new OpenCodeDiagnosticCaptureOptions(HistoryLimit: 100));
            Assert.Equal(beforeFingerprint, ReadRenderFingerprint(control, "msg-task"));
            Assert.DoesNotContain(
                afterDiagnostics.SyncEvents,
                entry => entry.Sequence > beforeSyncAppliedSequence && string.Equals(entry.Phase, "sync-applied", StringComparison.Ordinal));

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task PureSessionCatalogChangeDoesNotRefreshControlPresentation()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady("parent-session");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-user", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Hello")]),
            ];
            var control = new OpenCodeControl { Session = fakeSession };

            await WaitUntilAsync(() => string.Equals(ReadProperty<string>(control.DataContext!, "TitleText"), "OpenCode", StringComparison.Ordinal), TimeSpan.FromSeconds(2));
            await WaitForLayoutAsync(4);
            var beforeDiagnostics = await control.ExportDiagnosticSnapshotAsync(new OpenCodeDiagnosticCaptureOptions(HistoryLimit: 100));
            var beforeSyncAppliedSequence = beforeDiagnostics.SyncEvents
                .Where(static entry => string.Equals(entry.Phase, "sync-applied", StringComparison.Ordinal))
                .Select(static entry => entry.Sequence)
                .DefaultIfEmpty()
                .Max();

            fakeSession.SetTitleForTest("Catalog-only title");
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.SessionCatalog);
            await WaitForTranscriptAsync(control);

            var afterDiagnostics = await control.ExportDiagnosticSnapshotAsync(new OpenCodeDiagnosticCaptureOptions(HistoryLimit: 100));
            Assert.Equal("OpenCode", ReadProperty<string>(control.DataContext!, "TitleText"));
            Assert.Contains(afterDiagnostics.SyncEvents, entry => entry.ChangeKind == nameof(OpenCodeSessionChangeKind.SessionCatalog) && entry.Scope == nameof(OpenCodeControlSyncScope.None));
            Assert.DoesNotContain(
                afterDiagnostics.SyncEvents,
                entry => entry.Sequence > beforeSyncAppliedSequence && string.Equals(entry.Phase, "sync-applied", StringComparison.Ordinal));

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    private static int ReadRenderFingerprint(OpenCodeControl control, string messageId)
    {
        var message = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == messageId);
        return ReadAnyProperty<int>(message, "RenderFingerprint");
    }

    private static string ReadRenderedText(TextBlock textBlock)
    {
        return string.Concat(
            textBlock.TextLayout.TextLines
                .SelectMany(static line => line.TextRuns)
                .Select(static run => run.Text.ToString()));
    }

    private static string ReadTaskActivitySummaryText(OpenCodeControl control, string messageId)
    {
        var message = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == messageId);
        var tool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(message)), "Tool");
        return ReadProperty<string>(tool, "ActivitySummaryText");
    }

    private static string ReadWorkingNestedTaskActivitySummaryText(OpenCodeControl control, string messageId)
    {
        var workingMessage = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal));
        var working = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(workingMessage)), "Working");
        var nestedMessage = Assert.Single(
            ReadProperty<IEnumerable<object>>(working, "Messages"),
            message => string.Equals(ReadProperty<string>(message, "Id"), messageId, StringComparison.Ordinal));
        var tool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(nestedMessage)), "Tool");
        return ReadProperty<string>(tool, "ActivitySummaryText");
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task SuppressedTranscriptActivityRowsDoNotExposeLiveEmptyAssistantProtocolNotice()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.WaitingForTool, "Using tools");
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-empty", OpenCodeMessageRole.Assistant, DateTimeOffset.UtcNow, [], new OpenCodeMessageMetadata(null, null) { FinishReason = null }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsTaskProgress = true };
            fakeSession.SetToolActivitiesForTest([new OpenCodeToolActivity("call-bash", "bash", OpenCodeToolStatus.Running, "Checking repo", "git status", DateTimeOffset.UtcNow)]);
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var messages = ReadViewModelMessages(control).ToArray();
            var emptyAssistant = Assert.Single(messages, message => ReadProperty<string>(message, "Id") == "msg-empty");
            Assert.Empty(ReadTranscriptBlocks(emptyAssistant));
            Assert.DoesNotContain(messages, message => ReadProperty<string>(message, "Id").StartsWith("oca-activity:", StringComparison.Ordinal));
            Assert.DoesNotContain("Response opened. No visible Content.", VisibleText(window));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptTaskReplacementRequiresDeterministicChildLifecycle()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateReady("parent-session");
            fakeSession.SetStateForTest(OpenCodeSessionState.WaitingForTool, "Using task");
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsTaskProgress = true };
            fakeSession.Messages =
            [
                CreateTestMessage("msg-user", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Delegate work")]),
                CreateTestMessage("msg-task", OpenCodeMessageRole.Assistant, [new OpenCodeToolMessagePart("call-task", "task", OpenCodeToolStatus.Running, "Review implementation", "review src", null)
                {
                    Input = "review src",
                    DisplayDescriptor = new OpenCodeToolDisplayDescriptor(null, null, "Decorated task status"),
                }]),
            ];
            fakeSession.SetToolActivitiesForTest([new OpenCodeToolActivity("call-task", "task", OpenCodeToolStatus.Running, "Review implementation", "review src", now)]);
            fakeSession.ChildTaskLifecycles =
            [
                CreateExactTaskLifecycle(
                    new OpenCodeSessionReference("child-session", "parent-session", "Review task", "subagent", null, null, "msg-task", "call-task"),
                    "parent-session",
                    "msg-task",
                    "call-task",
                    OpenCodeToolStatus.Running,
                    now),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var taskMessage = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == "msg-task");
            var taskTool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(taskMessage)), "Tool");
            Assert.Equal("General Task — Review implementation — Running", ReadProperty<string>(taskTool, "Header"));
            Assert.Equal("Running", ReadProperty<string>(taskTool, "ExpandedStatusText"));
            Assert.True(ReadProperty<bool>(taskTool, "IsSpecializedTask"));
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-activity:task:", StringComparison.Ordinal));

            fakeSession.ChildTaskLifecycles =
            [
                fakeSession.ChildTaskLifecycles[0] with { ChildSession = fakeSession.ChildTaskLifecycles[0].ChildSession with { SourceToolCallId = "other-call" } },
            ];
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
            await WaitForTranscriptAsync(control);
            taskMessage = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == "msg-task");
            taskTool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(taskMessage)), "Tool");
            Assert.Equal("Tool — task: Review implementation — Running", ReadProperty<string>(taskTool, "Header"));
            Assert.Equal("Decorated task status", ReadProperty<string>(taskTool, "ExpandedStatusText"));
            Assert.False(ReadProperty<bool>(taskTool, "IsSpecializedTask"));
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-activity:task:", StringComparison.Ordinal));

            var genericToggle = Assert.Single(control.GetVisualDescendants().OfType<Button>().Where(button => button.Name == "ToolDetailToggleButton" && IsEffectivelyVisible(button)));
            var genericGrid = Assert.IsType<Grid>(genericToggle.Content);
            Assert.Equal(2, genericGrid.ColumnDefinitions.Count);
            Assert.True(genericGrid.ColumnDefinitions[0].Width.IsAuto);
            Assert.True(genericGrid.ColumnDefinitions[1].Width.IsStar);
            var genericHeader = Assert.Single(genericGrid.Children.OfType<DockPanel>(), panel => Grid.GetRow(panel) == 0);
            var genericIndicator = Assert.Single(genericHeader.Children.OfType<Grid>());
            Assert.False(genericIndicator.IsVisible);
            var genericBody = Assert.Single(genericHeader.Children.OfType<TextBlock>(), block => block.Classes.Contains("toolHeaderText"));
            var genericStatus = Assert.Single(genericHeader.Children.OfType<TextBlock>(), block => !block.Classes.Contains("toolHeaderText"));
            AssertBrushColor(genericBody.Foreground, "#9AA6B4", "Generic Task title foreground");
            AssertBrushColor(genericStatus.Foreground, "#9AA6B4", "Generic Task literal status foreground");
            Assert.True(genericStatus.IsVisible);
            Assert.Equal(" — Running", ReadRenderedText(genericStatus));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SpecializedTaskRowUsesIndicatorTitleLayoutAndResponsiveActivityWithoutChangingExpansionSemantics()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var activityTitle = "/workspace/root/" + new string('p', 45) + "/ending/ActivityFile.cs";
            var expectedActivity = $"↳ Read: {activityTitle}";
            var fakeSession = FakeSession.CreateReady("parent-session");
            fakeSession.SetStateForTest(OpenCodeSessionState.WaitingForTool, "Using task");
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsTaskProgress = true };
            fakeSession.Messages =
            [
                CreateTestMessage("msg-task", OpenCodeMessageRole.Assistant, [new OpenCodeToolMessagePart("call-task", "task", OpenCodeToolStatus.Running, "Review implementation", "review src", null)]),
            ];
            fakeSession.ChildTaskLifecycles =
            [
                CreateExactTaskLifecycle(
                    new OpenCodeSessionReference("child-session", "parent-session", "Review task", "subagent", null, null, "msg-task", "call-task"),
                    "parent-session",
                    "msg-task",
                    "call-task",
                    OpenCodeToolStatus.Running,
                    now),
            ];
            fakeSession.ChildTaskActivitySummaries = new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>
            {
                [new OpenCodeSessionBoundTaskKey("parent-session", "msg-task", "call-task")] = new("read", OpenCodeToolStatus.Running, activityTitle, now),
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 1400, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var toolToggle = Assert.Single(control.GetVisualDescendants().OfType<Button>().Where(button => button.Name == "ToolDetailToggleButton" && IsEffectivelyVisible(button)));
            var grid = Assert.IsType<Grid>(toolToggle.Content);
            Assert.Equal(2, grid.ColumnDefinitions.Count);
            Assert.True(grid.ColumnDefinitions[0].Width.IsAuto);
            Assert.True(grid.ColumnDefinitions[1].Width.IsStar);
            Assert.Equal(2, grid.RowDefinitions.Count);

            var header = Assert.Single(grid.Children.OfType<DockPanel>(), panel => Grid.GetRow(panel) == 0);
            var activityRow = Assert.Single(grid.Children.OfType<DockPanel>(), panel => Grid.GetRow(panel) == 1);
            var body = Assert.Single(header.Children.OfType<TextBlock>(), block => block.Classes.Contains("toolHeaderText"));
            var status = Assert.Single(header.Children.OfType<TextBlock>(), block => !block.Classes.Contains("toolHeaderText"));
            var activity = Assert.Single(activityRow.Children.OfType<TextBlock>(), block => block.Classes.Contains("toolActivityText"));
            var indicator = Assert.Single(header.Children.OfType<Grid>());
            var runningIndicator = Assert.Single(indicator.Children.OfType<Grid>());
            var staticGlyph = Assert.Single(indicator.Children.OfType<TextBlock>());
            Assert.Equal("General Task — Review implementation", body.Text);
            AssertBrushColor(body.Foreground, "#9AA6B4", "Qualified Task title foreground");
            Assert.Equal(status.FontFamily, body.FontFamily);
            Assert.Equal(TextTrimming.CharacterEllipsis, body.TextTrimming);
            Assert.Equal(TextWrapping.NoWrap, body.TextWrapping);
            Assert.Equal(" — Running", status.Text);
            AssertBrushColor(status.Foreground, "#9AA6B4", "Qualified Task literal status foreground");
            Assert.False(status.IsVisible);
            Assert.Equal(TextTrimming.None, status.TextTrimming);
            Assert.Equal(TextWrapping.NoWrap, status.TextWrapping);
            Assert.False(indicator.Focusable);
            Assert.False(indicator.IsHitTestVisible);
            Assert.Equal(AccessibilityView.Raw, AutomationProperties.GetAccessibilityView(indicator));
            Assert.True(runningIndicator.IsVisible);
            Assert.Contains("taskRunningIndicator", runningIndicator.Classes);
            Assert.IsType<RotateTransform>(runningIndicator.RenderTransform);
            Assert.False(staticGlyph.IsVisible);
            Assert.Equal(string.Empty, staticGlyph.Text);
            Assert.Equal(expectedActivity, activity.Text);
            AssertBrushColor(activity.Foreground, "#6F7B89", "Qualified Task activity foreground");
            Assert.Equal(body.FontFamily, activity.FontFamily);
            Assert.Same(BalancedMiddleTextTrimming.Instance, activity.TextTrimming);
            Assert.Equal(TextWrapping.NoWrap, activity.TextWrapping);
            Assert.Equal(expectedActivity, ToolTip.GetTip(activity));
            Assert.Equal("General Task — Review implementation — Running; collapsed", AutomationProperties.GetName(toolToggle));
            Assert.StartsWith("Press Enter or Space to show or hide original tool details. Current task status: Running. Current child activity:", AutomationProperties.GetHelpText(toolToggle), StringComparison.Ordinal);
            Assert.Equal(expectedActivity, ReadRenderedText(activity));

            control.Resources["OpenCodeControlTextMutedBrush"] = new SolidColorBrush(Color.Parse("#557799"));
            control.Resources["OpenCodeControlTextFaintBrush"] = new SolidColorBrush(Color.Parse("#334455"));
            await WaitForLayoutAsync(1);
            AssertBrushColor(body.Foreground, "#557799", "Qualified Task overridden title foreground");
            AssertBrushColor(status.Foreground, "#557799", "Qualified Task overridden literal status foreground");
            AssertBrushColor(Assert.Single(runningIndicator.Children.OfType<ShapePath>()).Stroke, "#557799", "Qualified Task overridden running indicator foreground");
            AssertBrushColor(activity.Foreground, "#334455", "Qualified Task overridden activity foreground");

            window.Width = 500;
            await WaitForLayoutAsync(4);
            Assert.True(Assert.Single(body.TextLayout.TextLines).HasCollapsed);
            Assert.DoesNotContain("Running", VisibleText(window).Where(static text => text is not null), StringComparer.Ordinal);
            var narrowText = ReadRenderedText(activity);
            Assert.True(Assert.Single(activity.TextLayout.TextLines).HasCollapsed);
            Assert.Contains('…', narrowText);
            Assert.StartsWith("↳ Read: ", narrowText, StringComparison.Ordinal);
            Assert.EndsWith("ActivityFile.cs", narrowText, StringComparison.Ordinal);

            window.Width = 700;
            await WaitForLayoutAsync(4);
            var widerText = ReadRenderedText(activity);
            Assert.StartsWith("↳ Read: ", widerText, StringComparison.Ordinal);
            Assert.EndsWith("ActivityFile.cs", widerText, StringComparison.Ordinal);
            Assert.True(widerText.Length > narrowText.Length, $"Wider layout should reveal more text. Narrow='{narrowText}', wider='{widerText}'.");

            window.Width = 1400;
            await WaitForLayoutAsync(4);
            Assert.Equal("General Task — Review implementation", ReadRenderedText(body));
            Assert.Equal(expectedActivity, ReadRenderedText(activity));

            var toolDetail = ReadProperty<object>(toolToggle.DataContext!, "Tool");
            Assert.True(toolToggle.Focusable);
            toolToggle.Focus();
            await WaitUntilAsync(() => toolToggle.IsFocused, TimeSpan.FromSeconds(2));
            toolToggle.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            await WaitForLayoutAsync(2);
            Assert.True(ReadProperty<bool>(toolDetail, "IsExpanded"));
            Assert.Equal("General Task — Review implementation — Running; expanded", AutomationProperties.GetName(toolToggle));

            var togglePoint = toolToggle.TranslatePoint(new Point(toolToggle.Bounds.Width / 2, toolToggle.Bounds.Height / 2), window);
            Assert.NotNull(togglePoint);
            window.MouseDown(togglePoint!.Value, MouseButton.Left, RawInputModifiers.LeftMouseButton);
            window.MouseUp(togglePoint.Value, MouseButton.Left, RawInputModifiers.None);
            await WaitForLayoutAsync(2);
            Assert.False(ReadProperty<bool>(toolDetail, "IsExpanded"));
            Assert.Equal("General Task — Review implementation — Running; collapsed", AutomationProperties.GetName(toolToggle));

            toolToggle.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            await WaitForLayoutAsync(2);
            Assert.True(ReadProperty<bool>(toolDetail, "IsExpanded"));

            var runningPart = Assert.IsType<OpenCodeToolMessagePart>(fakeSession.Messages.Single().Parts.Single());
            fakeSession.Messages =
            [
                fakeSession.Messages.Single() with
                {
                    Parts = [runningPart with { Status = OpenCodeToolStatus.Completed }],
                },
            ];
            fakeSession.ChildTaskLifecycles =
            [
                fakeSession.ChildTaskLifecycles.Single() with { Status = OpenCodeToolStatus.Completed },
            ];
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForTranscriptAsync(control);

            var terminalToggle = Assert.Single(control.GetVisualDescendants().OfType<Button>().Where(button => button.Name == "ToolDetailToggleButton" && IsEffectivelyVisible(button)));
            var terminalTool = terminalToggle.CommandParameter!;
            var terminalGrid = Assert.IsType<Grid>(terminalToggle.Content);
            var terminalHeader = Assert.Single(terminalGrid.Children.OfType<DockPanel>(), panel => Grid.GetRow(panel) == 0);
            var terminalIndicator = Assert.Single(terminalHeader.Children.OfType<Grid>());
            var terminalRunning = Assert.Single(terminalIndicator.Children.OfType<Grid>());
            var terminalGlyph = Assert.Single(terminalIndicator.Children.OfType<TextBlock>());
            Assert.True(ReadProperty<bool>(terminalTool, "IsExpanded"));
            Assert.True(terminalToggle.IsFocused);
            Assert.False(terminalRunning.IsVisible);
            Assert.DoesNotContain("taskRunningIndicator", terminalRunning.Classes);
            Assert.True(terminalGlyph.IsVisible);
            Assert.Equal("✓", terminalGlyph.Text);
            Assert.Equal("General Task — Review implementation — Completed; expanded", AutomationProperties.GetName(terminalToggle));

            terminalToggle.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Space, PhysicalKey = PhysicalKey.Space });
            terminalToggle.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Space, PhysicalKey = PhysicalKey.Space });
            await WaitForLayoutAsync(2);
            Assert.False(ReadProperty<bool>(terminalTool, "IsExpanded"));
            Assert.True(terminalToggle.IsFocused);

            terminalToggle.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            await WaitForLayoutAsync(2);
            Assert.True(ReadProperty<bool>(terminalTool, "IsExpanded"));

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SpecializedTaskRowsRenderAllFourPassiveIndicatorsWithoutLiteralHeaderStatuses()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var statuses = new[]
            {
                OpenCodeToolStatus.Pending,
                OpenCodeToolStatus.Running,
                OpenCodeToolStatus.Completed,
                OpenCodeToolStatus.Error,
            };
            var fakeSession = FakeSession.CreateReady("task-state-session");
            fakeSession.SetStateForTest(OpenCodeSessionState.WaitingForTool, "Using tasks");
            fakeSession.Messages =
            [
                CreateTestMessage(
                    "msg-task-states",
                    OpenCodeMessageRole.Assistant,
                    statuses.Select((status, index) => (OpenCodeMessagePart)new OpenCodeToolMessagePart(
                        $"call-task-state-{index}",
                        "task",
                        status,
                        $"State {index} " + new string('W', 180),
                        null,
                        status == OpenCodeToolStatus.Error ? "Synthetic state error" : null)).ToArray()),
            ];
            fakeSession.ChildTaskLifecycles = statuses.Select((status, index) =>
                CreateExactTaskLifecycle(
                    new OpenCodeSessionReference(
                        $"child-task-state-{index}",
                        "task-state-session",
                        $"State {index} " + new string('W', 180),
                        "general",
                        null,
                        null,
                        "msg-task-states",
                        $"call-task-state-{index}"),
                    "task-state-session",
                    "msg-task-states",
                    $"call-task-state-{index}",
                    status,
                    now.AddMilliseconds(index))).ToArray();
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 360, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var buttons = control.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => button.Name == "ToolDetailToggleButton" && IsEffectivelyVisible(button))
                .OrderBy(button => ReadProperty<string>(button.CommandParameter!, "CallId"), StringComparer.Ordinal)
                .ToArray();
            Assert.Equal(4, buttons.Length);
            var expectedGlyphs = new[] { "~", string.Empty, "✓", "✕" };
            var expectedStates = new[] { "Pending", "Running", "Completed", "Error" };

            for (var index = 0; index < buttons.Length; index++)
            {
                var button = buttons[index];
                var tool = button.CommandParameter!;
                var grid = Assert.IsType<Grid>(button.Content);
                Assert.True(ReadProperty<bool>(tool, "IsSpecializedTask"));
                Assert.False(ReadProperty<bool>(tool, "ShowsLiteralStatus"));
                Assert.Equal(2, grid.ColumnDefinitions.Count);
                Assert.True(grid.ColumnDefinitions[0].Width.IsAuto);
                Assert.True(grid.ColumnDefinitions[1].Width.IsStar);

                var header = Assert.Single(grid.Children.OfType<DockPanel>(), panel => Grid.GetRow(panel) == 0);
                var body = Assert.Single(header.Children.OfType<TextBlock>(), block => block.Classes.Contains("toolHeaderText"));
                var literalStatus = Assert.Single(header.Children.OfType<TextBlock>(), block => !block.Classes.Contains("toolHeaderText"));
                var indicator = Assert.Single(header.Children.OfType<Grid>());
                var running = Assert.Single(indicator.Children.OfType<Grid>());
                var glyph = Assert.Single(indicator.Children.OfType<TextBlock>());
                var runningArc = Assert.Single(running.Children.OfType<ShapePath>());

                AssertBrushColor(body.Foreground, "#9AA6B4", $"Qualified {expectedStates[index]} Task title foreground");
                AssertBrushColor(literalStatus.Foreground, "#9AA6B4", $"Qualified {expectedStates[index]} Task literal status foreground");
                AssertBrushColor(glyph.Foreground, index == 3 ? "#FFB7C8" : "#9AA6B4", $"Qualified {expectedStates[index]} Task glyph foreground");
                AssertBrushColor(runningArc.Stroke, "#9AA6B4", $"Qualified {expectedStates[index]} Task running arc foreground");
                Assert.Equal(TextTrimming.CharacterEllipsis, body.TextTrimming);
                Assert.True(Assert.Single(body.TextLayout.TextLines).HasCollapsed);
                Assert.False(literalStatus.IsVisible);
                Assert.Equal($" — {expectedStates[index]}", literalStatus.Text);
                Assert.Equal(index == 1, running.IsVisible);
                Assert.Equal(index == 1, running.Classes.Contains("taskRunningIndicator"));
                Assert.Equal(8d, running.Width);
                Assert.Equal(8d, running.Height);
                Assert.Equal(new RelativePoint(0.5, 0.5, RelativeUnit.Relative), running.RenderTransformOrigin);
                Assert.IsType<RotateTransform>(running.RenderTransform);
                Assert.Equal(8d, runningArc.Width);
                Assert.Equal(8d, runningArc.Height);
                Assert.Equal(Stretch.None, runningArc.Stretch);
                Assert.Equal(index != 1, glyph.IsVisible);
                Assert.Equal(expectedGlyphs[index], glyph.Text);
                Assert.Equal(index == 3, glyph.Classes.Contains("error"));
                Assert.Contains($" — {expectedStates[index]}; collapsed", AutomationProperties.GetName(button), StringComparison.Ordinal);
                Assert.Contains($" — {expectedStates[index]}", ToolTip.GetTip(button)?.ToString(), StringComparison.Ordinal);
                Assert.Contains($"Current task status: {expectedStates[index]}.", AutomationProperties.GetHelpText(button), StringComparison.Ordinal);
                Assert.Empty(indicator.GetVisualDescendants().OfType<Button>());
            }

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task UnqualifiedPendingTaskRendersSafePlaceholderIndicatorAndLiteralAssistiveState()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady("pending-task-placeholder-session");
            fakeSession.SetStateForTest(OpenCodeSessionState.WaitingForTool, "Delegating task");
            fakeSession.Messages =
            [
                CreateTestMessage(
                    "msg-pending-task-placeholder",
                    OpenCodeMessageRole.Assistant,
                    [new OpenCodeToolMessagePart(
                        "call-pending-task-placeholder",
                        "task",
                        OpenCodeToolStatus.Pending,
                        "untrusted title",
                        null,
                        null)
                    {
                        DisplayDescriptor = new OpenCodeToolDisplayDescriptor(null, null, "Untrusted pending descriptor"),
                        PresentationFacts = new OpenCodeToolPresentationFacts
                        {
                            Description = "untrusted description",
                            SubagentType = "untrusted-agent",
                        },
                    }]),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 360, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var button = Assert.Single(control.GetVisualDescendants().OfType<Button>(), candidate =>
                candidate.Name == "ToolDetailToggleButton" && IsEffectivelyVisible(candidate));
            var tool = button.CommandParameter!;
            var grid = Assert.IsType<Grid>(button.Content);
            var header = Assert.Single(grid.Children.OfType<DockPanel>(), panel => Grid.GetRow(panel) == 0);
            var body = Assert.Single(header.Children.OfType<TextBlock>(), block => block.Classes.Contains("toolHeaderText"));
            var literalStatus = Assert.Single(header.Children.OfType<TextBlock>(), block => !block.Classes.Contains("toolHeaderText"));
            var indicator = Assert.Single(header.Children.OfType<Grid>());
            var running = Assert.Single(indicator.Children.OfType<Grid>());
            var glyph = Assert.Single(indicator.Children.OfType<TextBlock>());

            Assert.False(ReadProperty<bool>(tool, "IsSpecializedTask"));
            Assert.True(ReadProperty<bool>(tool, "IsPendingTaskPlaceholder"));
            Assert.True(ReadProperty<bool>(tool, "ShowsTaskStatusIndicator"));
            Assert.False(ReadProperty<bool>(tool, "ShowsLiteralStatus"));
            Assert.Equal("Delegating…", body.Text);
            AssertBrushColor(body.Foreground, "#9AA6B4", "Safe Pending Task title foreground");
            AssertBrushColor(literalStatus.Foreground, "#9AA6B4", "Safe Pending Task literal status foreground");
            AssertBrushColor(glyph.Foreground, "#9AA6B4", "Safe Pending Task glyph foreground");
            Assert.True(indicator.IsVisible);
            Assert.False(indicator.Focusable);
            Assert.False(indicator.IsHitTestVisible);
            Assert.Equal(AccessibilityView.Raw, AutomationProperties.GetAccessibilityView(indicator));
            Assert.False(running.IsVisible);
            Assert.DoesNotContain("taskRunningIndicator", running.Classes);
            Assert.True(glyph.IsVisible);
            Assert.Equal("~", glyph.Text);
            Assert.False(literalStatus.IsVisible);
            Assert.Equal(" — Pending", literalStatus.Text);
            Assert.Equal("Delegating… — Pending; collapsed", AutomationProperties.GetName(button));
            Assert.Equal("Delegating… — Pending", ToolTip.GetTip(button));
            Assert.Equal(
                "Press Enter or Space to show or hide original tool details. Current task status: Pending.",
                AutomationProperties.GetHelpText(button));
            Assert.Equal("Pending", ReadProperty<string>(tool, "ExpandedStatusText"));
            Assert.False(ReadProperty<bool>(tool, "HasActivitySummary"));
            Assert.DoesNotContain("untrusted", VisibleText(window).Where(static text => text is not null), StringComparer.OrdinalIgnoreCase);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PendingTaskPlaceholderBecomesQualifiedRunningThenCompletedWithoutLosingExpansionOrFocus()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var pendingPart = new OpenCodeToolMessagePart(
                "call-task-transition",
                "task",
                OpenCodeToolStatus.Pending,
                "untrusted pending title",
                "transition output",
                null)
            {
                DisplayDescriptor = new OpenCodeToolDisplayDescriptor(null, null, "Untrusted pending descriptor"),
                PresentationFacts = new OpenCodeToolPresentationFacts { Description = "qualified transition" },
            };
            var fakeSession = FakeSession.CreateReady("task-transition-session");
            fakeSession.SetStateForTest(OpenCodeSessionState.WaitingForTool, "Delegating task");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-task-transition", OpenCodeMessageRole.Assistant, [pendingPart]),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 700, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var pendingToggle = Assert.Single(control.GetVisualDescendants().OfType<Button>(), candidate =>
                candidate.Name == "ToolDetailToggleButton" && IsEffectivelyVisible(candidate));
            var pendingTool = pendingToggle.CommandParameter!;
            Assert.True(ReadProperty<bool>(pendingTool, "IsPendingTaskPlaceholder"));
            Assert.Equal("Delegating… — Pending; collapsed", AutomationProperties.GetName(pendingToggle));
            pendingToggle.Focus();
            await WaitUntilAsync(() => pendingToggle.IsFocused, TimeSpan.FromSeconds(2));
            pendingToggle.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            await WaitForLayoutAsync(2);
            Assert.True(ReadProperty<bool>(pendingTool, "IsExpanded"));

            fakeSession.Messages =
            [
                fakeSession.Messages.Single() with
                {
                    Parts = [pendingPart with { Status = OpenCodeToolStatus.Running }],
                },
            ];
            fakeSession.ChildTaskLifecycles =
            [
                CreateExactTaskLifecycle(
                    new OpenCodeSessionReference(
                        "child-task-transition",
                        "task-transition-session",
                        "Transition task",
                        "general",
                        null,
                        null,
                        "msg-task-transition",
                        "call-task-transition"),
                    "task-transition-session",
                    "msg-task-transition",
                    "call-task-transition",
                    OpenCodeToolStatus.Running,
                    now),
            ];
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForTranscriptAsync(control);

            var runningToggle = Assert.Single(control.GetVisualDescendants().OfType<Button>(), candidate =>
                candidate.Name == "ToolDetailToggleButton" && IsEffectivelyVisible(candidate));
            var runningTool = runningToggle.CommandParameter!;
            var runningHeader = Assert.Single(
                Assert.IsType<Grid>(runningToggle.Content).Children.OfType<DockPanel>(),
                panel => Grid.GetRow(panel) == 0);
            var runningIndicator = Assert.Single(runningHeader.Children.OfType<Grid>());
            Assert.True(ReadProperty<bool>(runningTool, "IsSpecializedTask"));
            Assert.False(ReadProperty<bool>(runningTool, "IsPendingTaskPlaceholder"));
            Assert.True(ReadProperty<bool>(runningTool, "IsExpanded"));
            Assert.True(runningToggle.IsFocused);
            Assert.True(Assert.Single(runningIndicator.Children.OfType<Grid>()).IsVisible);
            Assert.Equal("General Task — qualified transition — Running; expanded", AutomationProperties.GetName(runningToggle));

            var runningPart = Assert.IsType<OpenCodeToolMessagePart>(fakeSession.Messages.Single().Parts.Single());
            fakeSession.Messages =
            [
                fakeSession.Messages.Single() with
                {
                    Parts = [runningPart with { Status = OpenCodeToolStatus.Completed }],
                },
            ];
            fakeSession.ChildTaskLifecycles =
            [
                fakeSession.ChildTaskLifecycles.Single() with { Status = OpenCodeToolStatus.Completed },
            ];
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForTranscriptAsync(control);

            var completedToggle = Assert.Single(control.GetVisualDescendants().OfType<Button>(), candidate =>
                candidate.Name == "ToolDetailToggleButton" && IsEffectivelyVisible(candidate));
            var completedTool = completedToggle.CommandParameter!;
            var completedHeader = Assert.Single(
                Assert.IsType<Grid>(completedToggle.Content).Children.OfType<DockPanel>(),
                panel => Grid.GetRow(panel) == 0);
            var completedIndicator = Assert.Single(completedHeader.Children.OfType<Grid>());
            Assert.True(ReadProperty<bool>(completedTool, "IsExpanded"));
            Assert.True(completedToggle.IsFocused);
            Assert.False(Assert.Single(completedIndicator.Children.OfType<Grid>()).IsVisible);
            Assert.Equal("✓", Assert.Single(completedIndicator.Children.OfType<TextBlock>()).Text);
            Assert.Equal("General Task — qualified transition — Completed; expanded", AutomationProperties.GetName(completedToggle));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ToolRowsReserveCompleteLiteralStatusesWhileBodiesTrimAtNarrowWidth()
    {
        await _session.Dispatch(async () =>
        {
            var statuses = new[]
            {
                OpenCodeToolStatus.Pending,
                OpenCodeToolStatus.Running,
                OpenCodeToolStatus.Completed,
                OpenCodeToolStatus.Error,
            };
            var fakeSession = FakeSession.CreateReady("status-session");
            fakeSession.Messages =
            [
                CreateTestMessage(
                    "msg-statuses",
                    OpenCodeMessageRole.Assistant,
                    statuses.Select((status, index) => (OpenCodeMessagePart)new OpenCodeToolMessagePart(
                        $"call-status-{index}",
                        "bash",
                        status,
                        "Long narrow status fixture",
                        null,
                        status == OpenCodeToolStatus.Error ? "Synthetic status error" : null)
                    {
                        PresentationFacts = new OpenCodeToolPresentationFacts
                        {
                            Description = $"status fixture {index} " + new string('W', 180),
                        },
                    }).ToArray()),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 360, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var buttons = control.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => button.Name == "ToolDetailToggleButton" && IsEffectivelyVisible(button))
                .ToArray();
            Assert.Equal(4, buttons.Length);
            var expectedStatuses = new[] { " — Pending", " — Running", " — Completed", " — Error" };
            for (var index = 0; index < buttons.Length; index++)
            {
                var button = buttons[index];
                var grid = Assert.IsType<Grid>(button.Content);
                Assert.Equal(2, grid.ColumnDefinitions.Count);
                Assert.True(grid.ColumnDefinitions[0].Width.IsAuto);
                Assert.True(grid.ColumnDefinitions[1].Width.IsStar);
                Assert.Equal(2, grid.RowDefinitions.Count);
                var header = Assert.Single(grid.Children.OfType<DockPanel>(), panel => Grid.GetRow(panel) == 0);
                var activityRow = Assert.Single(grid.Children.OfType<DockPanel>(), panel => Grid.GetRow(panel) == 1);
                var body = Assert.Single(header.Children.OfType<TextBlock>(), block => block.Classes.Contains("toolHeaderText"));
                var status = Assert.Single(header.Children.OfType<TextBlock>(), block => !block.Classes.Contains("toolHeaderText"));
                var activity = Assert.Single(activityRow.Children.OfType<TextBlock>(), block => block.Classes.Contains("toolActivityText"));
                var indicator = Assert.Single(header.Children.OfType<Grid>());

                Assert.True(Assert.Single(body.TextLayout.TextLines).HasCollapsed);
                AssertBrushColor(body.Foreground, "#9AA6B4", $"Ordinary {statuses[index]} tool title foreground");
                Assert.Equal(TextTrimming.CharacterEllipsis, body.TextTrimming);
                Assert.Equal(expectedStatuses[index], status.Text);
                AssertBrushColor(status.Foreground, "#9AA6B4", $"Ordinary {statuses[index]} tool literal status foreground");
                Assert.Equal(expectedStatuses[index], ReadRenderedText(status));
                Assert.Equal(TextTrimming.None, status.TextTrimming);
                Assert.Equal(TextWrapping.NoWrap, status.TextWrapping);
                Assert.False(Assert.Single(status.TextLayout.TextLines).HasCollapsed);
                Assert.False(indicator.IsVisible);
                Assert.False(activity.IsVisible);
                Assert.True(
                    grid.RowDefinitions[1].ActualHeight < grid.RowDefinitions[0].ActualHeight,
                    $"Hidden activity row height {grid.RowDefinitions[1].ActualHeight} must stay below visible header height {grid.RowDefinitions[0].ActualHeight}.");
                Assert.Empty(grid.GetVisualDescendants().OfType<Button>());
                Assert.Equal($"{body.Text}{status.Text}", ToolTip.GetTip(button));
                Assert.Equal($"{body.Text}{status.Text}; collapsed", AutomationProperties.GetName(button));
            }

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptTaskReplacementShowsLiveChildActivitySummaryWithoutStandaloneRows()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateReady("parent-session");
            fakeSession.SetStateForTest(OpenCodeSessionState.WaitingForTool, "Using task");
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsTaskProgress = true };
            fakeSession.Messages =
            [
                CreateTestMessage("msg-user", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Delegate work")]),
                CreateTestMessage("msg-task", OpenCodeMessageRole.Assistant, [new OpenCodeToolMessagePart("call-task", "task", OpenCodeToolStatus.Running, "Review implementation", "review src", null)]),
            ];
            fakeSession.ChildTaskLifecycles =
            [
                CreateExactTaskLifecycle(
                    new OpenCodeSessionReference("child-session", "parent-session", "Review task", "subagent", null, null, "msg-task", "call-task"),
                    "parent-session",
                    "msg-task",
                    "call-task",
                    OpenCodeToolStatus.Running,
                    now),
            ];
            fakeSession.ChildTaskActivitySummaries = new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>()
            {
                [new OpenCodeSessionBoundTaskKey("parent-session", "other-message", "other-call")] = new("bash", OpenCodeToolStatus.Running, "Should not show", now),
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var taskMessage = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == "msg-task");
            var taskTool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(taskMessage)), "Tool");
            Assert.Equal("General Task — Review implementation — Running", ReadProperty<string>(taskTool, "Header"));
            Assert.False(ReadProperty<bool>(taskTool, "HasActivitySummary"));
            Assert.DoesNotContain("Should not show", VisibleText(window));

            var toolToggle = Assert.Single(control.GetVisualDescendants().OfType<Button>().Where(button => button.Name == "ToolDetailToggleButton" && IsEffectivelyVisible(button)));
            toolToggle.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            await WaitForLayoutAsync(2);
            Assert.True(ReadProperty<bool>(taskTool, "IsExpanded"));

            var completeLongActivityTitle = "Shows\ncurrent\tworking\u0001directory /workspace/root/" + new string('x', 300) + "/ending/ActivityFile.cs";
            fakeSession.ChildTaskActivitySummaries = new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>()
            {
                [new OpenCodeSessionBoundTaskKey("parent-session", "msg-task", "call-task")] = new("bash\nhelper\u0001", OpenCodeToolStatus.Running, completeLongActivityTitle, now.AddMilliseconds(1)),
            };
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
            await WaitForTranscriptAsync(control);

            taskMessage = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == "msg-task");
            taskTool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(taskMessage)), "Tool");
            Assert.Equal("General Task — Review implementation — Running", ReadProperty<string>(taskTool, "Header"));
            Assert.True(ReadProperty<bool>(taskTool, "HasActivitySummary"));
            var activitySummaryText = ReadProperty<string>(taskTool, "ActivitySummaryText");
            Assert.StartsWith("↳ Bash helper: Shows current working directory ", activitySummaryText, StringComparison.Ordinal);
            Assert.DoesNotContain('\n', activitySummaryText);
            Assert.DoesNotContain('\t', activitySummaryText);
            Assert.DoesNotContain(activitySummaryText, static character => char.IsControl(character));
            Assert.True(activitySummaryText.Length > 240);
            Assert.Equal("↳ Bash helper: Shows current working directory /workspace/root/" + new string('x', 300) + "/ending/ActivityFile.cs", activitySummaryText);
            Assert.True(ReadProperty<bool>(taskTool, "IsExpanded"));
            Assert.Contains(activitySummaryText, VisibleText(window));
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-activity:", StringComparison.Ordinal));

            toolToggle = Assert.Single(control.GetVisualDescendants().OfType<Button>().Where(button => button.Name == "ToolDetailToggleButton" && IsEffectivelyVisible(button)));
            Assert.Equal("General Task — Review implementation — Running; expanded", AutomationProperties.GetName(toolToggle));
            var automationHelp = AutomationProperties.GetHelpText(toolToggle);
            Assert.StartsWith("Press Enter or Space to show or hide original tool details. Current task status: Running. Current child activity:", automationHelp, StringComparison.Ordinal);
            Assert.EndsWith("…", automationHelp, StringComparison.Ordinal);
            Assert.Equal($"General Task — Review implementation — Running\n{activitySummaryText}", ToolTip.GetTip(toolToggle));

            fakeSession.ChildTaskActivitySummaries = new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>()
            {
                [new OpenCodeSessionBoundTaskKey("parent-session", "msg-task", "call-task")] = new("bash", OpenCodeToolStatus.Completed, "Finished should hide", now.AddMilliseconds(2)),
            };
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
            await WaitForTranscriptAsync(control);

            taskMessage = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == "msg-task");
            taskTool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(taskMessage)), "Tool");
            Assert.True(ReadProperty<bool>(taskTool, "HasActivitySummary"));
            Assert.Equal("↳ Bash: Finished should hide", ReadProperty<string>(taskTool, "ActivitySummaryText"));

            fakeSession.ChildTaskActivitySummaries = new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>()
            {
                [new OpenCodeSessionBoundTaskKey("parent-session", "msg-task", "call-task")] = new("toolcalls", OpenCodeToolStatus.Running, null, now.AddMilliseconds(3))
                {
                    Kind = OpenCodeTaskActivitySummaryKind.ToolCallCount,
                    ToolCallCount = 3,
                },
            };
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
            await WaitForTranscriptAsync(control);

            taskMessage = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == "msg-task");
            taskTool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(taskMessage)), "Tool");
            Assert.True(ReadProperty<bool>(taskTool, "HasActivitySummary"));
            Assert.Equal("↳ 3 toolcalls", ReadProperty<string>(taskTool, "ActivitySummaryText"));

            fakeSession.ChildTaskActivitySummaries = new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>()
            {
                [new OpenCodeSessionBoundTaskKey("parent-session", "msg-task", "call-task")] = new("toolcalls", OpenCodeToolStatus.Running, null, now.AddMilliseconds(4))
                {
                    Kind = OpenCodeTaskActivitySummaryKind.ToolCallCount,
                    ToolCallCount = 4,
                },
            };
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
            await WaitForTranscriptAsync(control);

            taskMessage = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == "msg-task");
            taskTool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(taskMessage)), "Tool");
            Assert.True(ReadProperty<bool>(taskTool, "HasActivitySummary"));
            Assert.Equal("↳ 4 toolcalls", ReadProperty<string>(taskTool, "ActivitySummaryText"));

            fakeSession.ChildTaskActivitySummaries = new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>()
            {
                [new OpenCodeSessionBoundTaskKey("parent-session", "msg-task", "call-task")] = new("retry", OpenCodeToolStatus.Running, "warming provider", now.AddMilliseconds(5))
                {
                    Kind = OpenCodeTaskActivitySummaryKind.Retry,
                    RetryAttempt = 2,
                },
            };
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
            await WaitForTranscriptAsync(control);

            taskMessage = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == "msg-task");
            taskTool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(taskMessage)), "Tool");
            Assert.True(ReadProperty<bool>(taskTool, "HasActivitySummary"));
            Assert.Equal("↳ Retrying (attempt 2) · warming provider", ReadProperty<string>(taskTool, "ActivitySummaryText"));

            fakeSession.ChildTaskActivitySummaries = new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>()
            {
                [new OpenCodeSessionBoundTaskKey("parent-session", "msg-task", "call-task")] = new("retry", OpenCodeToolStatus.Running, "warming provider", now.AddMilliseconds(6))
                {
                    Kind = OpenCodeTaskActivitySummaryKind.Retry,
                    RetryAttempt = 3,
                },
            };
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
            await WaitForTranscriptAsync(control);

            taskMessage = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == "msg-task");
            taskTool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(taskMessage)), "Tool");
            Assert.True(ReadProperty<bool>(taskTool, "HasActivitySummary"));
            Assert.Equal("↳ Retrying (attempt 3) · warming provider", ReadProperty<string>(taskTool, "ActivitySummaryText"));

            fakeSession.ChildTaskActivitySummaries = new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>()
            {
                [new OpenCodeSessionBoundTaskKey("parent-session", "msg-task", "call-task")] = new("task", OpenCodeToolStatus.Completed, null, now.AddMilliseconds(7))
                {
                    Kind = OpenCodeTaskActivitySummaryKind.FinalSummary,
                    ToolCallCount = 3,
                    Duration = TimeSpan.FromMilliseconds(1500),
                },
            };
            fakeSession.Messages =
            [
                fakeSession.Messages[0],
                CreateTestMessage("msg-task", OpenCodeMessageRole.Assistant,
                [
                    new OpenCodeToolMessagePart("call-task", "task", OpenCodeToolStatus.Completed, "Review implementation", "review src", null)
                    {
                        Details = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                        {
                            ["metadata"] = "{\"sessionID\":\"child-session\",\"toolCallCount\":3}",
                            ["time"] = "{\"durationMs\":1500}",
                        },
                    },
                ]),
            ];
            fakeSession.ChildTaskLifecycles =
            [
                fakeSession.ChildTaskLifecycles[0] with { Status = OpenCodeToolStatus.Completed },
            ];
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForTranscriptAsync(control);

            taskMessage = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == "msg-task");
            taskTool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(taskMessage)), "Tool");
            Assert.True(ReadProperty<bool>(taskTool, "HasActivitySummary"));
            Assert.Equal("↳ 3 toolcalls · 1.5s", ReadProperty<string>(taskTool, "ActivitySummaryText"));
            Assert.DoesNotContain("warming provider", VisibleText(window));

            fakeSession.ChildTaskActivitySummaries = new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>()
            {
                [new OpenCodeSessionBoundTaskKey("parent-session", "msg-task", "call-task")] = new("task", OpenCodeToolStatus.Completed, null, now.AddMilliseconds(8))
                {
                    Kind = OpenCodeTaskActivitySummaryKind.FinalSummary,
                    ToolCallCount = 3,
                    Duration = TimeSpan.FromMilliseconds(2400),
                },
            };
            fakeSession.Messages =
            [
                fakeSession.Messages[0],
                CreateTestMessage("msg-task", OpenCodeMessageRole.Assistant,
                [
                    new OpenCodeToolMessagePart("call-task", "task", OpenCodeToolStatus.Completed, "Review implementation", "review src", null)
                    {
                        Details = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                        {
                            ["metadata"] = "{\"sessionID\":\"child-session\",\"toolCallCount\":3}",
                            ["time"] = "{\"durationMs\":2400}",
                        },
                    },
                ]),
            ];
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForTranscriptAsync(control);

            taskMessage = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == "msg-task");
            taskTool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(taskMessage)), "Tool");
            Assert.True(ReadProperty<bool>(taskTool, "HasActivitySummary"));
            Assert.Equal("↳ 3 toolcalls · 2.4s", ReadProperty<string>(taskTool, "ActivitySummaryText"));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SelectedCompactionRegionReturnsReadOnlyBodyWithoutAppending()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages = [fakeSession.Messages[0] with { Parts = [new OpenCodeTextMessagePart("Summary"), new OpenCodeCompactionMessagePart(true, true) { MarkerId = "marker-1", TailStartMessageId = "tail-1" }] }];
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsCompactionRecall = true };
            var descriptor = CreateCompactionRegionDescriptor(
                fakeSession.Messages[0].Id,
                "marker-1",
                1,
                1,
                "msg-summary",
                "Summary");
            fakeSession.TranscriptBaseline = new OpenCodeTranscriptBaseline([descriptor]);
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);
            var initialMessages = ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages").ToArray();
            Assert.Equal(2, initialMessages.Length);
            var archiveRow = initialMessages[0];
            Assert.False(ReadBoolProperty(archiveRow, "CanCopy"));
            Assert.False(ReadBoolProperty(archiveRow, "CanRetry"));
            Assert.False(ReadBoolProperty(archiveRow, "CanFork"));
            Assert.False(ReadBoolProperty(archiveRow, "CanRevert"));
            Assert.False(ReadBoolProperty(archiveRow, "HasDiagnostics"));
            Assert.Contains(
                window.GetVisualDescendants().OfType<Grid>().Where(grid => grid.Name == "TranscriptMessageGroup"),
                group => ReferenceEquals(group.DataContext, archiveRow));
            var compactionBlock = Assert.Single(ReadTranscriptBlocks(archiveRow), block => string.Equals(ReadEnumName(block, "Kind"), "CompactionSummary", StringComparison.Ordinal));
            var compaction = ReadProperty<object>(compactionBlock, "CompactionSummary");
            Assert.Equal(descriptor, ReadProperty<OpenCodeCompactionRegionDescriptor>(compaction, "Descriptor"));
            Assert.Empty(ReadProperty<IEnumerable<object>>(compaction, "Messages"));
            await fakeSession.SelectCompactionRegionAsync(descriptor);
            await WaitForLayoutAsync(4);

            Assert.NotNull(fakeSession.LastSelectedRegionDescriptor);
            Assert.Equal("marker-1", fakeSession.LastSelectedRegionDescriptor!.MarkerId);
            Assert.Equal("recalled earlier turn", Assert.Single(fakeSession.SelectedCompactionRegion.Messages).Parts.OfType<OpenCodeTextMessagePart>().Single().Text);
            Assert.Equal(initialMessages.Length, ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages").Count());
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && string.Equals(block.Text, "recalled earlier turn", StringComparison.Ordinal));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SemanticBaselineAppendsOnlyExplicitRuntimePresentationSupplements()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady();
            var visible = CreateTestMessage("msg-visible", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("visible")]);
            var hidden = CreateTestMessage("msg-hidden", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("must stay hidden")]);
            var terminal = CreateTestMessage(
                "msg-terminal",
                OpenCodeMessageRole.Assistant,
                [new OpenCodeTextMessagePart("Prompt failed")
                {
                    Metadata = new Dictionary<string, string>
                    {
                        ["source"] = "opencodeavalonia_runtime_prompt_error",
                    },
                }]);
            var snapshotNotice = new OpenCodeMessage(
                "msg-snapshot-notice",
                OpenCodeMessageRole.Assistant,
                DateTimeOffset.UtcNow,
                [new OpenCodeTextMessagePart("Snapshot restored")],
                new OpenCodeMessageMetadata(null, null),
                [new OpenCodeDiagnosticItem("snapshotNotice", "restored")],
                OpenCodeMessageActionAvailability.None);
            fakeSession.Messages = [visible, hidden, terminal, snapshotNotice];
            fakeSession.TranscriptBaseline = new OpenCodeTranscriptBaseline(
                Array.Empty<OpenCodeCompactionRegionDescriptor>())
            {
                CurrentRows = [new OpenCodeTranscriptSemanticRow(visible.Id, OpenCodeTranscriptSemanticRowKind.Final, visible)],
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var ids = ReadViewModelMessages(control).Select(message => ReadProperty<string>(message, "Id")).ToArray();
            Assert.Contains(visible.Id, ids);
            Assert.Contains(terminal.Id, ids);
            Assert.Contains(snapshotNotice.Id, ids);
            Assert.DoesNotContain(hidden.Id, ids);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SelectedCompactionRegionLoadsOnlyWhileExpandedAndDrainPurgesBody()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady();
            var tail = CreateTestMessage("msg-tail", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("current tail")]);
            var descriptor = CreateCompactionRegionDescriptor("msg-compact", "marker-1", 1, 1, "msg-summary", "Earlier work");
            fakeSession.Messages = [tail];
            fakeSession.TranscriptBaseline = new OpenCodeTranscriptBaseline([descriptor]);
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsCompactionRecall = true };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForTranscriptAsync(control);
            var regionRow = ReadViewModelMessages(control).First();
            var regionBlock = Assert.Single(ReadTranscriptBlocks(regionRow));
            var summary = ReadProperty<object>(regionBlock, "CompactionSummary");

            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = summary }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => ReadProperty<IEnumerable<object>>(summary, "Messages").Count() == 1, TimeSpan.FromSeconds(2));

            Assert.Equal(descriptor, fakeSession.LastSelectedRegionDescriptor);
            Assert.Equal("msg-recalled", ReadProperty<string>(Assert.Single(ReadProperty<IEnumerable<object>>(summary, "Messages")), "Id"));

            await control.DrainPresentationAsync();

            Assert.Empty(ReadProperty<IEnumerable<object>>(summary, "Messages"));
            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task RealizedCompactionDisclosurePreservesKeyboardAutomationFocusErrorAndOneOpenContract()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady();
            var first = CreateCompactionRegionDescriptor("msg-first", "marker-1", 1, 1, "msg-summary-1", "First");
            var second = CreateCompactionRegionDescriptor("msg-second", "marker-2", 1, 1, "msg-summary-2", "Second");
            fakeSession.Messages = [CreateTestMessage("msg-tail", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("tail")])];
            fakeSession.TranscriptBaseline = new OpenCodeTranscriptBaseline([first, second]);
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsCompactionRecall = true };
            fakeSession.CompactionRegionHandler = (descriptor, _) =>
            {
                if (descriptor == first && fakeSession.CompactionRegionLoadCallCount == 1)
                {
                    return Task.FromResult(new OpenCodeCompactionRegionBody(
                        descriptor,
                        OpenCodeCompactionRegionBodyStatus.Error,
                        Array.Empty<OpenCodeMessage>(),
                        "Runtime-owned failure"));
                }

                var message = CreateTestMessage(
                    $"msg-{descriptor.MarkerId}",
                    OpenCodeMessageRole.Assistant,
                    [new OpenCodeTextMessagePart($"Body {descriptor.MarkerId}")]);
                return Task.FromResult(new OpenCodeCompactionRegionBody(
                    descriptor,
                    OpenCodeCompactionRegionBodyStatus.Complete,
                    [message])
                {
                    Rows = [new OpenCodeTranscriptSemanticRow(message.Id, OpenCodeTranscriptSemanticRowKind.Final, message)],
                });
            };
            var externalFocus = new Button { Content = "External focus" };
            var control = new OpenCodeControl { Session = fakeSession };
            var host = new DockPanel();
            DockPanel.SetDock(externalFocus, Dock.Bottom);
            host.Children.Add(externalFocus);
            host.Children.Add(control);
            var window = new Window { Width = 900, Height = 700, Content = host };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForTranscriptAsync(control);
            var toggles = control.GetVisualDescendants().OfType<Button>()
                .Where(static button => button.Name == "CompactionSummaryToggleButton" && IsEffectivelyVisible(button))
                .ToArray();
            Assert.Equal(2, toggles.Length);
            var firstSummary = ReadProperty<object>(toggles[0].CommandParameter!, "Descriptor") is OpenCodeCompactionRegionDescriptor firstDescriptor
                && firstDescriptor == first
                    ? toggles[0].CommandParameter!
                    : toggles[1].CommandParameter!;
            var firstToggle = toggles.Single(button => ReferenceEquals(button.CommandParameter, firstSummary));
            var secondToggle = toggles.Single(button => !ReferenceEquals(button, firstToggle));
            var secondSummary = secondToggle.CommandParameter!;

            Assert.True(firstToggle.Focusable);
            Assert.Equal("Compaction summary details, collapsed", AutomationProperties.GetName(firstToggle));
            Assert.Equal("Press Enter or Space to toggle compacted transcript details.", AutomationProperties.GetHelpText(firstToggle));
            firstToggle.Focus();
            await WaitUntilAsync(() => firstToggle.IsFocused, TimeSpan.FromSeconds(2));
            firstToggle.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            await WaitUntilAsync(() => ReadProperty<bool>(firstSummary, "HasRecallError"), TimeSpan.FromSeconds(2));

            Assert.True(ReadProperty<bool>(firstSummary, "IsExpanded"));
            Assert.Equal("Compaction summary details, expanded", AutomationProperties.GetName(firstToggle));
            Assert.True(firstToggle.IsFocused);
            Assert.Equal("Runtime-owned failure", ReadProperty<string>(firstSummary, "RecallErrorText"));
            Assert.DoesNotContain(control.GetVisualDescendants().OfType<Button>(), button =>
                IsEffectivelyVisible(button)
                && (AutomationProperties.GetName(button)?.Contains("Retry", StringComparison.OrdinalIgnoreCase) == true
                    || string.Equals(button.Content?.ToString(), "Retry", StringComparison.OrdinalIgnoreCase)));

            firstToggle.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Space, PhysicalKey = PhysicalKey.Space });
            firstToggle.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Space, PhysicalKey = PhysicalKey.Space });
            await WaitUntilAsync(() => !ReadProperty<bool>(firstSummary, "IsExpanded"), TimeSpan.FromSeconds(2));
            Assert.False(ReadProperty<bool>(firstSummary, "HasRecallError"));

            firstToggle.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            await WaitUntilAsync(() => ReadProperty<IEnumerable<object>>(firstSummary, "Messages").Count() == 1, TimeSpan.FromSeconds(2));
            Assert.Equal(2, fakeSession.CompactionRegionLoadCallCount);
            Assert.DoesNotContain(VisibleText(window), static text => string.Equals(text, "Compacted range loaded", StringComparison.OrdinalIgnoreCase));

            secondToggle.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            await WaitUntilAsync(() => ReadProperty<IEnumerable<object>>(secondSummary, "Messages").Count() == 1, TimeSpan.FromSeconds(2));
            Assert.False(ReadProperty<bool>(firstSummary, "IsExpanded"));
            Assert.True(ReadProperty<bool>(secondSummary, "IsExpanded"));

            externalFocus.Focus();
            await WaitUntilAsync(() => externalFocus.IsFocused, TimeSpan.FromSeconds(2));
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitForTranscriptAsync(control);
            Assert.True(externalFocus.IsFocused);

            await control.DrainPresentationAsync();
            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public void EachCompactionDescriptorTimestampInvalidatesCompactRowRenderFingerprintIndependently()
    {
        var baseline = CreateCompactionRegionDescriptor("msg-start", "marker-1", 1, 1, "msg-summary", "Summary");
        var startChanged = baseline with { StartCreatedAt = baseline.StartCreatedAt.AddTicks(1) };
        var markerChanged = baseline with { MarkerCreatedAt = baseline.MarkerCreatedAt.AddTicks(1) };
        var options = OpenCodeMessageRenderOptions.Create(
            new OpenCodeSessionCapabilities { SupportsCompactionRecall = true },
            OpenCodeFeatureToggles.Default,
            diagnosticsEnabled: false,
            new HashSet<string>(StringComparer.Ordinal));
        var baselineFingerprint = Fingerprint(baseline);

        Assert.NotEqual(baselineFingerprint, Fingerprint(startChanged));
        Assert.NotEqual(baselineFingerprint, Fingerprint(markerChanged));

        int Fingerprint(OpenCodeCompactionRegionDescriptor descriptor) =>
            OpenCodeMessageRenderState.ComputeFingerprint(
                CompactRow(descriptor),
                options,
                suppressEmptyAssistantNotice: false);

        static OpenCodeMessage CompactRow(OpenCodeCompactionRegionDescriptor descriptor) =>
            new(
                OpenCodeTranscriptProjectionKeys.CreateCompactionSummaryMessageId(descriptor.MarkerId),
                OpenCodeMessageRole.Assistant,
                DateTimeOffset.UnixEpoch,
                [new OpenCodeCompactionSummaryMessagePart(descriptor.SummaryPreview, descriptor)],
                new OpenCodeMessageMetadata(null, null),
                Array.Empty<OpenCodeDiagnosticItem>(),
                OpenCodeMessageActionAvailability.None);
    }

    [Fact]
    public async Task DescriptorArchiveRestoresNestedPromptWorkingFinalAndToolPresentation()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady();
            var now = DateTimeOffset.UtcNow;
            var archived = new[]
            {
                new OpenCodeMessage(
                    "msg-archive-pong-user",
                    OpenCodeMessageRole.User,
                    now.AddMinutes(-4),
                    [new OpenCodeTextMessagePart("output pong")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-archive-pong-final",
                    OpenCodeMessageRole.Assistant,
                    now.AddMinutes(-3),
                    [new OpenCodeTextMessagePart("pong")],
                    new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.6", "high"), "build")
                    {
                        ParentMessageId = "msg-archive-pong-user",
                        FinishReason = "stop",
                        CompletedAt = now.AddMinutes(-3),
                    },
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-archive-user",
                    OpenCodeMessageRole.User,
                    now.AddMinutes(-2),
                    [new OpenCodeTextMessagePart("Read the requested file")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-archive-tool",
                    OpenCodeMessageRole.Assistant,
                    now.AddMinutes(-1),
                    [new OpenCodeToolMessagePart("call-archive", "read", OpenCodeToolStatus.Completed, "Read file", "file contents", null)
                    {
                        Input = "AGENTS.md",
                    }],
                    new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.6", "high"), "build")
                    {
                        ParentMessageId = "msg-archive-user",
                        FinishReason = "tool-calls",
                    },
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-archive-final",
                    OpenCodeMessageRole.Assistant,
                    now,
                    [new OpenCodeTextMessagePart("Finished reading the file")],
                    new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.6", "high"), "build")
                    {
                        ParentMessageId = "msg-archive-user",
                        FinishReason = "stop",
                        CompletedAt = now,
                    },
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
            };
            var rows = archived.Select(message => new OpenCodeTranscriptSemanticRow(
                message.Id,
                message.Id == "msg-archive-tool"
                    ? OpenCodeTranscriptSemanticRowKind.Working
                    : message.Role == OpenCodeMessageRole.Assistant
                        ? OpenCodeTranscriptSemanticRowKind.Final
                        : OpenCodeTranscriptSemanticRowKind.Ordinary,
                message)
            {
                SourceMessageId = message.Metadata.ParentMessageId,
            }).ToArray();
            var descriptor = CreateCompactionRegionDescriptor(
                "msg-compact",
                "marker-1",
                archived.Length,
                archived.Length,
                "msg-summary",
                "Earlier work");
            var tail = CreateTestMessage("msg-tail", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("current tail")]);
            fakeSession.Messages = [tail];
            fakeSession.TranscriptBaseline = new OpenCodeTranscriptBaseline([descriptor]);
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsCompactionRecall = true };
            fakeSession.CompactionRegionResult = new OpenCodeCompactionRegionBody(
                descriptor,
                OpenCodeCompactionRegionBodyStatus.Complete,
                archived)
            {
                Rows = rows,
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitUntilAsync(() => ReadViewModelMessages(control).Count() == 2, TimeSpan.FromSeconds(2));
            var archiveRow = ReadViewModelMessages(control).First();
            var summary = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(archiveRow)), "CompactionSummary");
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = summary }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => ReadProperty<IEnumerable<object>>(summary, "Messages").Count() == 5, TimeSpan.FromSeconds(2));
            await WaitForLayoutAsync(4);

            var projected = ReadProperty<IEnumerable<object>>(summary, "Messages").ToArray();
            Assert.Equal("msg-archive-pong-user", ReadProperty<string>(projected[0], "Id"));
            Assert.Equal("msg-archive-pong-final", ReadProperty<string>(projected[1], "Id"));
            Assert.Equal("msg-archive-user", ReadProperty<string>(projected[2], "Id"));
            Assert.Equal("Working", ReadEnumName(Assert.Single(ReadTranscriptBlocks(projected[3])), "Kind"));
            Assert.Equal("msg-archive-final", ReadProperty<string>(projected[4], "Id"));

            var archiveRegion = Assert.Single(window.GetVisualDescendants().OfType<ItemsControl>(), region =>
                region.Name == "CompactionSummaryMessages" && IsEffectivelyVisible(region));
            var userGroup = Assert.Single(archiveRegion.GetVisualDescendants().OfType<Grid>(), group =>
                group.Name == "TranscriptMessageGroup" && ReferenceEquals(group.DataContext, projected[2]));
            var userRail = Assert.Single(userGroup.GetVisualDescendants().OfType<Border>(), border => border.Name == "TranscriptMessageRail");
            Assert.Equal(Color.Parse("#7AA2F7"), Assert.IsAssignableFrom<ISolidColorBrush>(userRail.Background).Color);
            var userTextHost = Assert.Single(userGroup.GetVisualDescendants().OfType<StackPanel>(), panel => panel.Name == "TranscriptTextBlockHost");
            Assert.Equal(HorizontalAlignment.Right, userTextHost.HorizontalAlignment);

            var workingToggle = Assert.Single(archiveRegion.GetVisualDescendants().OfType<Button>(), button =>
                button.Name == "WorkingDetailToggleButton" && IsEffectivelyVisible(button));
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", workingToggle, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(
                () => archiveRegion.GetVisualDescendants().OfType<Button>().Any(button => button.Name == "ToolDetailToggleButton" && IsEffectivelyVisible(button)),
                TimeSpan.FromSeconds(2));

            // Preparation can replace the projected row while expanding it. Assert the
            // live binding, not a pre-expansion view item whose volatile state retired.
            var working = Assert.Single(archiveRegion.GetVisualDescendants().OfType<Button>(), button =>
                button.Name == "WorkingDetailToggleButton" && IsEffectivelyVisible(button)).CommandParameter!;
            var workingMessage = Assert.Single(ReadProperty<IEnumerable<object>>(working, "Messages"));
            var tool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(workingMessage)), "Tool");
            var toolToggle = Assert.Single(archiveRegion.GetVisualDescendants().OfType<Button>(), button =>
                button.Name == "ToolDetailToggleButton" && IsEffectivelyVisible(button));
            InvokeNonPublicHandler(control, "OnToolDetailToggleClick", toolToggle, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.True(ReadProperty<bool>(tool, "IsExpanded"));
            Assert.Contains(archiveRegion.GetVisualDescendants().OfType<Border>(), border =>
                border.Name == "ToolDetailBubble" && IsEffectivelyVisible(border));
            Assert.Contains(archiveRegion.GetVisualDescendants().OfType<TextBlock>(), block =>
                block.Name == "TurnFooterTextBlock" && IsEffectivelyVisible(block) && block.Text == "build - openai · gpt-5.6 · high");

            await control.DrainPresentationAsync();
            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RecalledCompactionTaskActivityUsesSharedBalancedTrimmingTemplate()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var activityTitle = "fixture/e\u0301/😀/" + new string('W', 90) + "/ending/CompactionActivity.cs";
            var expectedActivity = $"↳ Read: {activityTitle}";
            var taskMessage = CreateTestMessage(
                "msg-recalled-task",
                OpenCodeMessageRole.Assistant,
                [new OpenCodeToolMessagePart("call-recalled-task", "task", OpenCodeToolStatus.Running, "Inspect recalled activity", "inspect recall", null)]);
            var descriptor = CreateCompactionRegionDescriptor(
                "msg-recalled-task",
                "marker-recalled-task",
                1,
                1,
                "msg-summary-recalled-task",
                "Recalled task activity");
            var fakeSession = FakeSession.CreateReady("parent-session");
            fakeSession.SetStateForTest(OpenCodeSessionState.WaitingForTool, "Using recalled task");
            fakeSession.Messages = [taskMessage];
            fakeSession.TranscriptBaseline = new OpenCodeTranscriptBaseline([descriptor]);
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsTaskProgress = true,
                SupportsCompactionRecall = true,
            };
            fakeSession.ChildTaskLifecycles =
            [
                CreateExactTaskLifecycle(
                    new OpenCodeSessionReference(
                        "child-recalled-task",
                        "parent-session",
                        "Recalled task",
                        "general",
                        null,
                        null,
                        taskMessage.Id,
                        "call-recalled-task"),
                    "parent-session",
                    taskMessage.Id,
                    "call-recalled-task",
                    OpenCodeToolStatus.Running,
                    now),
            ];
            fakeSession.ChildTaskActivitySummaries = new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>
            {
                [new OpenCodeSessionBoundTaskKey("parent-session", taskMessage.Id, "call-recalled-task")] = new("read", OpenCodeToolStatus.Running, activityTitle, now),
            };
            fakeSession.CompactionRegionResult = new OpenCodeCompactionRegionBody(
                descriptor,
                OpenCodeCompactionRegionBodyStatus.Complete,
                [taskMessage])
            {
                Rows =
                [
                    new OpenCodeTranscriptSemanticRow(taskMessage.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, taskMessage),
                ],
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 600, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);
            var summaryRow = Assert.Single(
                ReadViewModelMessages(control),
                message => ReadProperty<string>(message, "Id").StartsWith("oca-compacted:", StringComparison.Ordinal));
            var summary = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(summaryRow)), "CompactionSummary");
            InvokeNonPublicHandler(
                control,
                "OnTranscriptDetailToggleClick",
                new Button { CommandParameter = summary },
                new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => ReadProperty<IEnumerable<object>>(summary, "Messages").Count() == 1, TimeSpan.FromSeconds(2));
            await WaitForLayoutAsync(4);

            var archiveRegion = Assert.Single(window.GetVisualDescendants().OfType<ItemsControl>(), region =>
                region.Name == "CompactionSummaryMessages" && IsEffectivelyVisible(region));
            var recalledToggle = Assert.Single(archiveRegion.GetVisualDescendants().OfType<Button>(), button =>
                button.Name == "ToolDetailToggleButton" && IsEffectivelyVisible(button));
            var recalledGrid = Assert.IsType<Grid>(recalledToggle.Content);
            Assert.Equal(2, recalledGrid.ColumnDefinitions.Count);
            Assert.True(recalledGrid.ColumnDefinitions[0].Width.IsAuto);
            Assert.True(recalledGrid.ColumnDefinitions[1].Width.IsStar);
            var recalledHeader = Assert.Single(recalledGrid.Children.OfType<DockPanel>(), panel => Grid.GetRow(panel) == 0);
            var recalledActivityRow = Assert.Single(recalledGrid.Children.OfType<DockPanel>(), panel => Grid.GetRow(panel) == 1);
            var recalledBody = Assert.Single(recalledHeader.Children.OfType<TextBlock>(), block => block.Classes.Contains("toolHeaderText"));
            var recalledStatus = Assert.Single(recalledHeader.Children.OfType<TextBlock>(), block => !block.Classes.Contains("toolHeaderText"));
            var recalledActivity = Assert.Single(recalledActivityRow.Children.OfType<TextBlock>(), block => block.Classes.Contains("toolActivityText"));
            var recalledIndicator = Assert.Single(recalledHeader.Children.OfType<Grid>());
            var topLevelToggle = Assert.Single(control.GetVisualDescendants().OfType<Button>(), button =>
                button.Name == "ToolDetailToggleButton"
                && IsEffectivelyVisible(button)
                && !archiveRegion.GetVisualDescendants().Contains(button));
            var topLevelGrid = Assert.IsType<Grid>(topLevelToggle.Content);
            var topLevelActivityRow = Assert.Single(topLevelGrid.Children.OfType<DockPanel>(), panel => Grid.GetRow(panel) == 1);
            var topLevelActivity = Assert.Single(topLevelActivityRow.Children.OfType<TextBlock>(), block => block.Classes.Contains("toolActivityText"));

            Assert.Equal("General Task — Inspect recalled activity", recalledBody.Text);
            AssertBrushColor(recalledBody.Foreground, "#9AA6B4", "Recalled Task title foreground");
            Assert.Equal(" — Running", recalledStatus.Text);
            AssertBrushColor(recalledStatus.Foreground, "#9AA6B4", "Recalled Task literal status foreground");
            Assert.False(recalledStatus.IsVisible);
            var recalledRunning = Assert.Single(recalledIndicator.Children.OfType<Grid>());
            Assert.Contains("taskRunningIndicator", recalledRunning.Classes);
            AssertBrushColor(Assert.Single(recalledRunning.Children.OfType<ShapePath>()).Stroke, "#9AA6B4", "Recalled Task running indicator foreground");
            Assert.Equal(expectedActivity, recalledActivity.Text);
            AssertBrushColor(recalledActivity.Foreground, "#6F7B89", "Recalled Task activity foreground");
            Assert.Same(BalancedMiddleTextTrimming.Instance, recalledActivity.TextTrimming);
            Assert.Same(topLevelActivity.TextTrimming, recalledActivity.TextTrimming);
            Assert.Equal(expectedActivity, ToolTip.GetTip(recalledActivity));
            Assert.Equal($"General Task — Inspect recalled activity — Running\n{expectedActivity}", ToolTip.GetTip(recalledToggle));
            var nativeCollapsed = ReadRenderedText(recalledActivity);
            Assert.True(Assert.Single(recalledActivity.TextLayout.TextLines).HasCollapsed);
            AssertBalancedCollapsedText(expectedActivity, nativeCollapsed);
            Assert.StartsWith("↳ Read: ", nativeCollapsed, StringComparison.Ordinal);
            Assert.EndsWith("Activity.cs", nativeCollapsed, StringComparison.Ordinal);

            await control.DrainPresentationAsync();
            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RepeatedCompactionRendersPredecessorNestedAndNewestSummaryTopLevelExactlyOnce()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady();
            const string firstSummaryText = "# Goal\n\n- Preserve **Markdown**";
            const string firstReasoningText = "**Updating the compaction summary**";
            var first = CreateCompactionRegionDescriptor("msg-first", "marker-1", 1, 1, "msg-summary-1", "Goal Preserve Markdown");
            var second = CreateCompactionRegionDescriptor(
                "msg-second",
                "marker-2",
                1,
                1,
                "msg-summary-2",
                "Second compaction summary",
                precedingSummaryMessageId: first.SummaryMessageId);
            var newestSummary = CreateTestMessage(
                second.SummaryMessageId,
                OpenCodeMessageRole.Assistant,
                [new OpenCodeTextMessagePart("Second authoritative summary")],
                new OpenCodeMessageMetadata(null, null)
                {
                    ParentMessageId = second.MarkerId,
                    IsSummaryMessage = true,
                    FinishReason = "stop",
                });
            fakeSession.Messages = [newestSummary];
            fakeSession.TranscriptBaseline = new OpenCodeTranscriptBaseline([first, second]);
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsCompactionRecall = true,
                SupportsMarkdown = true,
                SupportsReasoning = true,
                SupportsMessageActions = true,
            };
            fakeSession.CompactionRegionHandler = (descriptor, _) =>
            {
                var message = CreateTestMessage(
                    $"msg-{descriptor.MarkerId}",
                    OpenCodeMessageRole.Assistant,
                    [new OpenCodeTextMessagePart($"Body for {descriptor.MarkerId}")]);
                var precedingSummary = descriptor == second
                    ? new OpenCodeMessage(
                        first.SummaryMessageId,
                        OpenCodeMessageRole.Assistant,
                        DateTimeOffset.UtcNow,
                        [
                            new OpenCodeReasoningMessagePart(firstReasoningText)
                            {
                                StartedAt = DateTimeOffset.UtcNow.AddSeconds(-1),
                                CompletedAt = DateTimeOffset.UtcNow,
                            },
                            new OpenCodeTextMessagePart(firstSummaryText, OpenCodeTextFormat.Markdown),
                        ],
                        new OpenCodeMessageMetadata(null, null)
                        {
                            ParentMessageId = first.MarkerId,
                            IsSummaryMessage = true,
                            FinishReason = "stop",
                            CompletedAt = DateTimeOffset.UtcNow,
                        },
                        Array.Empty<OpenCodeDiagnosticItem>(),
                        OpenCodeMessageActionAvailability.Copy)
                    : null;
                return Task.FromResult(new OpenCodeCompactionRegionBody(
                    descriptor,
                    OpenCodeCompactionRegionBodyStatus.Complete,
                    descriptor == second ? [message, newestSummary] : [message])
                {
                    Rows = (descriptor == second ? new[] { message, newestSummary } : new[] { message })
                        .Select(item => new OpenCodeTranscriptSemanticRow(item.Id, OpenCodeTranscriptSemanticRowKind.Final, item)).ToArray(),
                    PrecedingSummaryRow = precedingSummary is null
                        ? null
                        : new OpenCodeTranscriptSemanticRow(
                            precedingSummary.Id,
                            OpenCodeTranscriptSemanticRowKind.PrecedingSummary,
                            precedingSummary),
                });
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitUntilAsync(() => ReadViewModelMessages(control).Count() == 3, TimeSpan.FromSeconds(2));
            var topLevelRows = ReadViewModelMessages(control).ToArray();
            Assert.Equal(3, topLevelRows.Length);
            Assert.StartsWith("oca-compacted:", ReadProperty<string>(topLevelRows[0], "Id"), StringComparison.Ordinal);
            Assert.StartsWith("oca-compacted:", ReadProperty<string>(topLevelRows[1], "Id"), StringComparison.Ordinal);
            Assert.Equal(second.SummaryMessageId, ReadProperty<string>(topLevelRows[2], "Id"));
            Assert.DoesNotContain(topLevelRows, row => ReadProperty<string>(row, "Id") == first.SummaryMessageId);
            var archiveRows = topLevelRows.Take(2).ToArray();
            var secondSummary = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(archiveRows[1])), "CompactionSummary");
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = secondSummary }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => ReadProperty<IEnumerable<object>>(secondSummary, "Messages").Count() == 2, TimeSpan.FromSeconds(2));
            await WaitForLayoutAsync(4);

            var projected = ReadProperty<IEnumerable<object>>(secondSummary, "Messages").ToArray();
            var carriedId = ReadProperty<string>(projected[0], "Id");
            var bodyId = ReadProperty<string>(projected[1], "Id");
            var archiveRegion = Assert.Single(window.GetVisualDescendants().OfType<ItemsControl>(), region =>
                region.Name == "CompactionSummaryMessages" && IsEffectivelyVisible(region));
            var renderedMessages = archiveRegion.GetVisualDescendants().OfType<Grid>()
                .Where(grid => grid.Name == "TranscriptMessageGroup")
                .Select(grid => grid.DataContext)
                .Where(item => item is not null)
                .ToArray();
            var carriedBlocks = ReadTranscriptBlocks(projected[0]).ToArray();
            var carriedGroup = Assert.Single(archiveRegion.GetVisualDescendants().OfType<Grid>(), group =>
                group.Name == "TranscriptMessageGroup" && ReferenceEquals(group.DataContext, projected[0]));
            Assert.Equal(first.SummaryMessageId, carriedId);
            Assert.Equal("msg-marker-2", bodyId);
            Assert.Same(projected[0], renderedMessages[0]);
            Assert.Equal("Reasoning", ReadEnumName(carriedBlocks[0], "Kind"));
            Assert.Contains("Heading", ReadBlockKinds(projected[0]));
            Assert.Contains("ListItem", ReadBlockKinds(projected[0]));
            Assert.Contains(carriedGroup.GetVisualDescendants().OfType<TextBlock>(), block =>
                IsEffectivelyVisible(block) && block.Text is not null && block.Text.Contains("Thought: Updating the compaction summary", StringComparison.Ordinal));
            Assert.Contains(carriedGroup.GetVisualDescendants().OfType<Button>(), button =>
                IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Copy message");
            Assert.DoesNotContain(carriedGroup.GetVisualDescendants().OfType<Button>(), button =>
                IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Copy reasoning");

            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = secondSummary }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => !ReadProperty<bool>(secondSummary, "IsExpanded"), TimeSpan.FromSeconds(2));
            Assert.Empty(ReadProperty<IEnumerable<object>>(secondSummary, "Messages"));

            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = secondSummary }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => ReadProperty<IEnumerable<object>>(secondSummary, "Messages").Count() == 2, TimeSpan.FromSeconds(2));
            var rematerialized = ReadProperty<IEnumerable<object>>(secondSummary, "Messages").ToArray();
            Assert.Equal(first.SummaryMessageId, ReadProperty<string>(rematerialized[0], "Id"));
            Assert.DoesNotContain(rematerialized, row => ReadProperty<string>(row, "Id") == second.SummaryMessageId);
            Assert.Equal(second.SummaryMessageId, ReadProperty<string>(ReadViewModelMessages(control).Last(), "Id"));

            await control.DrainPresentationAsync();
            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SwitchingDescriptorArchivesKeepsOnlyLatestRuntimeSelectionProjection()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady();
            var tail = CreateTestMessage("msg-tail", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("current tail")]);
            var first = CreateCompactionRegionDescriptor("msg-compact-1", "marker-1", 1, 1, "msg-summary-1", "First");
            var second = CreateCompactionRegionDescriptor(
                "msg-compact-2",
                "marker-2",
                1,
                1,
                "msg-summary-2",
                "Second",
                precedingSummaryMessageId: first.SummaryMessageId);
            fakeSession.Messages = [tail];
            fakeSession.TranscriptBaseline = new OpenCodeTranscriptBaseline([first, second]);
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsCompactionRecall = true };
            var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            fakeSession.CompactionRegionHandler = async (descriptor, cancellationToken) =>
            {
                if (descriptor == first)
                {
                    firstStarted.TrySetResult();
                    await releaseFirst.Task.WaitAsync(cancellationToken);
                }
                var message = CreateTestMessage($"msg-{descriptor.MarkerId}", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart(descriptor.SummaryPreview)]);
                return new OpenCodeCompactionRegionBody(
                    descriptor,
                    OpenCodeCompactionRegionBodyStatus.Complete,
                    [message])
                {
                    Rows =
                    [
                        new OpenCodeTranscriptSemanticRow(message.Id, OpenCodeTranscriptSemanticRowKind.Final, message),
                    ],
                    PrecedingSummaryRow = descriptor == second
                        ? new OpenCodeTranscriptSemanticRow(
                            first.SummaryMessageId,
                            OpenCodeTranscriptSemanticRowKind.PrecedingSummary,
                            CreateTestMessage(
                                first.SummaryMessageId,
                                OpenCodeMessageRole.Assistant,
                                [new OpenCodeTextMessagePart("First")],
                                new OpenCodeMessageMetadata(null, null)
                                {
                                    ParentMessageId = first.MarkerId,
                                    IsSummaryMessage = true,
                                }))
                        : null,
                };
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);
            var archiveRows = ReadViewModelMessages(control).Take(2).ToArray();
            var firstSummary = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(archiveRows[0])), "CompactionSummary");
            var secondSummary = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(archiveRows[1])), "CompactionSummary");

            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = firstSummary }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = secondSummary }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => fakeSession.CompactionRegionLoadCallCount == 2, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => ReadProperty<IEnumerable<object>>(secondSummary, "Messages").Count() == 2, TimeSpan.FromSeconds(2));
            releaseFirst.TrySetResult();
            await WaitForLayoutAsync(4);

            Assert.Empty(ReadProperty<IEnumerable<object>>(firstSummary, "Messages"));
            await control.DrainPresentationAsync();
            Assert.Empty(ReadProperty<IEnumerable<object>>(secondSummary, "Messages"));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task SelectedCompactionOperationRetiresWithOldOwnerAndFreshOwnerRemainsIsolated()
    {
        await _session.Dispatch(async () =>
        {
            var descriptor = CreateCompactionRegionDescriptor(
                "msg-archive-start",
                "marker-owner-turnover",
                1,
                1,
                "msg-summary-owner-turnover",
                "Owner turnover summary");
            var fakeSession = FakeSession.CreateReady();
            fakeSession.Messages =
            [
                CreateTestMessage("msg-tail", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("current tail")]),
            ];
            fakeSession.TranscriptBaseline = new OpenCodeTranscriptBaseline([descriptor]);
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsCompactionRecall = true };
            var oldLoadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var oldCancellationObserved = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseOldLoad = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var freshLoadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseFreshLoad = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            CancellationToken oldToken = default;
            CancellationToken freshToken = default;
            fakeSession.CompactionRegionHandler = async (_, cancellationToken) =>
            {
                if (fakeSession.CompactionRegionLoadCallCount == 1)
                {
                    oldToken = cancellationToken;
                    oldLoadStarted.TrySetResult();
                    try
                    {
                        await releaseOldLoad.Task.WaitAsync(cancellationToken);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        oldCancellationObserved.TrySetResult();
                        throw;
                    }
                }
                else
                {
                    freshToken = cancellationToken;
                    freshLoadStarted.TrySetResult();
                    await releaseFreshLoad.Task.WaitAsync(cancellationToken);
                }

                var recalled = CreateTestMessage(
                    "msg-fresh-recalled",
                    OpenCodeMessageRole.Assistant,
                    [new OpenCodeTextMessagePart("fresh recalled body")]);
                return new OpenCodeCompactionRegionBody(
                    descriptor,
                    OpenCodeCompactionRegionBodyStatus.Complete,
                    [recalled]);
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var visibilityOwner = new Border { Child = control };
            await using var mount = MountControlForPresentation(control, visibilityOwner, fakeSession);

            try
            {
                await WaitUntilAsync(() => ReadViewModelMessages(control).Count() == 2, TimeSpan.FromSeconds(2));
                var oldSummary = ReadProperty<object>(
                    Assert.Single(ReadTranscriptBlocks(ReadViewModelMessages(control).First())),
                    "CompactionSummary");
                InvokeNonPublicHandler(
                    control,
                    "OnTranscriptDetailToggleClick",
                    new Button { CommandParameter = oldSummary },
                    new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                await oldLoadStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
                var oldLifetime = ReadNonPublicField<OpenCodeControlPresentationLifetime>(
                    control,
                    "_transcriptPresentationLifetime");

                visibilityOwner.IsVisible = false;
                await WaitUntilAsync(
                    () => ReadNonPublicField<OpenCodeControlPresentationLifetime?>(control, "_transcriptPresentationLifetime") is null,
                    TimeSpan.FromSeconds(2));
                await oldCancellationObserved.Task.WaitAsync(TimeSpan.FromSeconds(2));
                await fakeSession.DrainPresentationAsync().WaitAsync(TimeSpan.FromSeconds(2));
                await oldLifetime.DrainSelectedCompactionOperationAsync().WaitAsync(TimeSpan.FromSeconds(2));

                Assert.True(oldToken.IsCancellationRequested);
                Assert.Empty(ReadProperty<IEnumerable<object>>(oldSummary, "Messages"));

                visibilityOwner.IsVisible = true;
                await WaitUntilAsync(
                    () => ReadNonPublicField<OpenCodeControlPresentationLifetime?>(control, "_transcriptPresentationLifetime") is not null,
                    TimeSpan.FromSeconds(2));
                var freshLifetime = ReadNonPublicField<OpenCodeControlPresentationLifetime>(
                    control,
                    "_transcriptPresentationLifetime");
                Assert.NotSame(oldLifetime, freshLifetime);
                await WaitUntilAsync(() => ReadViewModelMessages(control).Count() == 2, TimeSpan.FromSeconds(2));
                var currentSummary = ReadProperty<object>(
                    Assert.Single(ReadTranscriptBlocks(ReadViewModelMessages(control).First())),
                    "CompactionSummary");
                if (ReadProperty<bool>(currentSummary, "IsExpanded"))
                {
                    InvokeNonPublicHandler(
                        control,
                        "OnTranscriptDetailToggleClick",
                        new Button { CommandParameter = currentSummary },
                        new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                    await WaitUntilAsync(
                        () => !ReadProperty<bool>(currentSummary, "IsExpanded"),
                        TimeSpan.FromSeconds(2));
                    await freshLifetime.DrainSelectedCompactionOperationAsync().WaitAsync(TimeSpan.FromSeconds(2));
                }

                InvokeNonPublicHandler(
                    control,
                    "OnTranscriptDetailToggleClick",
                    new Button { CommandParameter = currentSummary },
                    new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                await freshLoadStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));

                Assert.False(freshToken.IsCancellationRequested);
                await oldLifetime.RetireAsync();
                Assert.False(freshToken.IsCancellationRequested);

                releaseFreshLoad.TrySetResult();
                await fakeSession.DrainPresentationAsync().WaitAsync(TimeSpan.FromSeconds(2));
                await freshLifetime.DrainSelectedCompactionOperationAsync().WaitAsync(TimeSpan.FromSeconds(2));
                await WaitUntilAsync(
                    () => ReadProperty<IEnumerable<object>>(currentSummary, "Messages").Count() == 1,
                    TimeSpan.FromSeconds(2));

                Assert.Equal(
                    "fresh recalled body",
                    ReadProperty<string>(
                        Assert.Single(ReadProperty<IEnumerable<object>>(currentSummary, "Messages")),
                        "PlainText"));
                Assert.Equal(2, fakeSession.CompactionRegionLoadCallCount);
            }
            finally
            {
                releaseOldLoad.TrySetResult();
                releaseFreshLoad.TrySetResult();
            }

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public void CompactionSummaryDoesNotRequestRecallWhenRouteSupportIsUnknown()
    {
        var summary = CreateCompactionSummaryViewItem(canRecall: false, localMessages: []);

        summary.RestoreExpansionState(isExpanded: true, hasOperatorExpansionState: true);

        Assert.False(summary.CanRecall);
    }

    [Fact]
    public void HistoricalRecallRenderStatePreservesWholeMessageCopyAndSuppressesEveryGranularActionSurface()
    {
        var message = new OpenCodeMessage(
            "msg-historical-actions",
            OpenCodeMessageRole.Assistant,
            DateTimeOffset.UtcNow,
            [
                new OpenCodeTextMessagePart("[Docs](https://example.test)\n\n```csharp\nvar value = 1;\n```", OpenCodeTextFormat.Markdown),
                new OpenCodeReasoningMessagePart("Historical reasoning"),
                new OpenCodeToolMessagePart("call-1", "read", OpenCodeToolStatus.Completed, "Read", "output", "error")
                {
                    Input = "input",
                    Details = new Dictionary<string, string> { ["url"] = "https://example.test/tool" },
                },
                new OpenCodeChildSessionMessagePart(new OpenCodeSessionReference("ses-child", "ses-parent", "Child", "Description", null, null, null, null)),
                new OpenCodeFileMessagePart("file:///repo/README.md", "text/markdown", "README.md"),
            ],
            new OpenCodeMessageMetadata(null, null),
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.Copy | OpenCodeMessageActionAvailability.Retry);
        var options = new OpenCodeMessageRenderOptions(
            ShowMarkdown: true,
            ShowReasoning: true,
            ShowCompactionMarkers: true,
            ShowCompactionRecall: true,
            ShowDiagnostics: true,
            ShowMessageActions: true,
            AllowGranularActions: false,
            CompleteFinalOutputMessageIds: new HashSet<string>(StringComparer.Ordinal),
            ShowChildSessions: true,
            ReplacementContext: OpenCodeTranscriptToolReplacementContext.Empty);

        var render = OpenCodeMessageRenderState.Create(
            message,
            options,
            OpenCodeMessageRenderState.ComputeFingerprint(message, options, suppressEmptyAssistantNotice: false),
            suppressEmptyAssistantNotice: false,
            request => OpenCodeMarkdownRenderer.Render(request.Markdown),
            _ => { },
            _ => { });

        Assert.Equal(OpenCodeMessageActionAvailability.Copy, render.Actions);
        var text = Assert.Single(render.Blocks, static block => block.IsText);
        Assert.All(text.TextBlocks, static block => Assert.False(block.AllowsGranularActions));
        Assert.All(text.TextBlocks.SelectMany(static block => block.Links), static link => Assert.False(link.CanActivate));
        Assert.DoesNotContain(text.RenderedTextBlocks, static block => block.CanCopyCode || block.HasStandaloneLinks);
        var reasoning = Assert.Single(render.Blocks, static block => block.IsReasoning).Reasoning!;
        reasoning.RestoreExpansionState(isExpanded: true, hasOperatorExpansionState: true);
        Assert.False(reasoning.CanCopy);
        var tool = Assert.Single(render.Blocks, static block => block.IsTool).Tool!;
        Assert.False(tool.CanCopyInput);
        Assert.False(tool.CanCopyOutput);
        Assert.False(tool.CanCopyError);
        Assert.False(tool.HasExternalTargets);
        tool.SetChildSessionNavigationTarget(new OpenCodeSessionReference("ses-tool-child", "ses-parent", null, null, null, null, null, null));
        Assert.False(tool.CanOpenChildSession);
        Assert.False(Assert.Single(render.Blocks, static block => block.IsChildSession).AllowsGranularActions);
        var file = Assert.Single(render.Blocks, static block => block.IsFile);
        Assert.False(file.AllowsGranularActions);
        Assert.False(file.File!.CanActivate);
    }

    [Fact]
    public void CompactionSummaryProjectsRuntimeOwnedErrorWithoutLocalRetryState()
    {
        var summary = CreateCompactionSummaryViewItem(canRecall: true, localMessages: []);

        summary.RestoreExpansionState(isExpanded: true, hasOperatorExpansionState: true);
        var applied = summary.SetRecallState(new OpenCodeCompactionRegionBody(
            summary.Descriptor,
            OpenCodeCompactionRegionBodyStatus.Error,
            Array.Empty<OpenCodeMessage>(),
            "Runtime-owned failure"));

        Assert.True(applied);
        Assert.Empty(summary.Messages);
        Assert.True(summary.HasRecallError);
        Assert.Equal("Runtime-owned failure", summary.RecallErrorText);
        Assert.False(summary.IsRecallLoading);
    }

    [Fact]
    public void CompactionSummaryDoesNotRetainLocalArchiveBodies()
    {
        var safeLocal = new[]
        {
            CreateTestMessage("msg-safe-archive", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("archived answer")]),
        };
        var summary = CreateCompactionSummaryViewItem(canRecall: true, safeLocal);

        summary.RestoreExpansionState(isExpanded: true, hasOperatorExpansionState: true);

        Assert.Empty(summary.Messages);
    }

    [Fact]
    public void CompactionSummaryIgnoresRuntimeStateForDifferentDescriptor()
    {
        var summary = CreateCompactionSummaryViewItem(canRecall: true, localMessages: []);

        summary.RestoreExpansionState(isExpanded: true, hasOperatorExpansionState: true);
        var applied = summary.SetRecallState(new OpenCodeCompactionRegionBody(
            CreateCompactionRegionDescriptor("msg-start", "marker-other", 1, 1, "msg-summary", "Summary preview"),
            OpenCodeCompactionRegionBodyStatus.Complete,
            [CreateTestMessage("msg-runtime-archive", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("runtime archive")])],
            null));

        Assert.False(applied);
        Assert.False(summary.IsRecallLoading);
        Assert.False(summary.HasRecallError);
        Assert.Empty(summary.Messages);
    }

    [Fact]
    public async Task TranscriptBaselineProjectsSemanticWorkingRow()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var now = DateTimeOffset.UtcNow;
            var tail = new[]
            {
                new OpenCodeMessage("msg-start", OpenCodeMessageRole.User, now.AddMinutes(-2), [new OpenCodeTextMessagePart("Start work")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-tool", OpenCodeMessageRole.Assistant, now.AddMinutes(-1), [new OpenCodeToolMessagePart("call-1", "read", OpenCodeToolStatus.Completed, "Read", "intermediate", null)], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-final", OpenCodeMessageRole.Assistant, now, [new OpenCodeTextMessagePart("Final answer")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
            };
            fakeSession.Messages = tail;
            fakeSession.SetSemanticRows(
                ("msg-tool", OpenCodeTranscriptSemanticRowKind.Working, "msg-start"),
                ("msg-final", OpenCodeTranscriptSemanticRowKind.Final, "msg-start"));
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(3, messages.Length);
            Assert.Equal("msg-start", ReadProperty<string>(messages[0], "Id"));
            Assert.Equal("Working", ReadEnumName(Assert.Single(ReadTranscriptBlocks(messages[1])), "Kind"));
            Assert.Equal("msg-final", ReadProperty<string>(messages[2], "Id"));
            Assert.DoesNotContain("intermediate", VisibleText(window));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptGroupsSemanticWorkingRowsBeforeFinalOutput()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages =
            [
                new OpenCodeMessage(
                    "msg-start",
                    OpenCodeMessageRole.User,
                    DateTimeOffset.UtcNow.AddMinutes(-2),
                    [new OpenCodeTextMessagePart("Start work")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-tool",
                    OpenCodeMessageRole.Assistant,
                    DateTimeOffset.UtcNow.AddMinutes(-1),
                    [new OpenCodeToolMessagePart("call-1", "bash", OpenCodeToolStatus.Completed, "ls", "intermediate tool output", null)
                    {
                        Input = "ls -la",
                        Details = new Dictionary<string, string> { ["cwd"] = "C:\\workspace" },
                    }],
                    new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.5", "low"), "build") { FinishReason = "tool-calls" },
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage(
                    "msg-final",
                    OpenCodeMessageRole.Assistant,
                    DateTimeOffset.UtcNow,
                    [new OpenCodeTextMessagePart("Final answer")],
                    new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.5", "low"), "build") { FinishReason = "stop" },
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
            ];
            fakeSession.SetSemanticRows(
                ("msg-tool", OpenCodeTranscriptSemanticRowKind.Working, "msg-start"),
                ("msg-final", OpenCodeTranscriptSemanticRowKind.Final, "msg-start"));
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(3, messages.Length);
            Assert.Equal("msg-start", ReadProperty<string>(messages[0], "Id"));
            Assert.StartsWith("oca-working:", ReadProperty<string>(messages[1], "Id"), StringComparison.Ordinal);
            Assert.Equal("msg-final", ReadProperty<string>(messages[2], "Id"));
            Assert.Equal("Working", ReadEnumName(Assert.Single(ReadTranscriptBlocks(messages[1])), "Kind"));
            Assert.False(ReadBoolProperty(messages[1], "HasTurnFooter"));
            Assert.Equal("build - openai · gpt-5.5 · low", ReadProperty<string>(messages[2], "TurnFooterText"));
            var working = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(messages[1])), "Working");
            var diagnostics = await control.ExportDiagnosticSnapshotAsync(new OpenCodeDiagnosticCaptureOptions(IncludeText: true));
            Assert.Equal(["msg-start", "msg-tool", "msg-final"], diagnostics.Projection.RawMessageIds);
            Assert.Contains(diagnostics.Projection.ProjectedRowIds, id => id.StartsWith("oca-working:", StringComparison.Ordinal));
            Assert.Contains(diagnostics.Projection.Rows, row => row.BlockKinds.Contains("Working") && row.Blocks.Any(block => block.NestedMessageIds.Contains("msg-tool")));

            var visibleText = window.GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(block => block.IsVisible)
                .Select(block => block.Text)
                .ToArray();
            Assert.Contains("Start work", visibleText);
            Assert.Contains("Working", visibleText);
            Assert.Contains("Final answer", visibleText);
            Assert.DoesNotContain("intermediate tool output", visibleText);

            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = working }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForTranscriptAsync(control);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Border>(), border =>
                border.IsVisible
                && AutomationProperties.GetName(border) == "Working transcript detail region");
            var hiddenMessage = Assert.Single(ReadProperty<IEnumerable<object>>(working, "Messages"));
            Assert.Equal("Assistant", ReadProperty<string>(hiddenMessage, "Role"));
            Assert.False(ReadBoolProperty(hiddenMessage, "HasTurnFooter"));
            Assert.Single(window.GetVisualDescendants()
                .OfType<Grid>()
                .Where(grid => grid.Name == "TranscriptMessageGroup" && ReferenceEquals(grid.DataContext, hiddenMessage)));
            var hiddenMessageRail = Assert.Single(window.GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.Name == "TranscriptMessageRail" && ReferenceEquals(border.DataContext, hiddenMessage)));
            var hiddenMessageRailBackplate = Assert.Single(window.GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.Name == "TranscriptMessageRailBackplate" && ReferenceEquals(border.DataContext, hiddenMessage)));
            Assert.True(hiddenMessageRail.IsVisible);
            Assert.True(hiddenMessageRail.Bounds.Height > 0, "Expanded working rows should show the original assistant message rail.");
            AssertRailContrastBackplate(hiddenMessageRail, hiddenMessageRailBackplate, control, "expanded working assistant rail");
            Assert.Contains(window.GetVisualDescendants().OfType<Button>(), button =>
                IsEffectivelyVisible(button)
                && ReferenceEquals(button.DataContext, hiddenMessage)
                && AutomationProperties.GetName(button) == "Copy message");
            var hiddenToolBlock = Assert.Single(ReadProperty<IEnumerable<object>>(hiddenMessage, "Blocks"));
            Assert.Equal("Tool", ReadEnumName(hiddenToolBlock, "Kind"));
            var hiddenTool = ReadProperty<object>(hiddenToolBlock, "Tool");
            Assert.Equal("call-1", ReadProperty<string>(hiddenTool, "CallId"));
            Assert.Equal("ls -la", ReadProperty<string>(hiddenTool, "Input"));
            Assert.Equal("intermediate tool output", ReadProperty<string>(hiddenTool, "Output"));
            Assert.Contains(ReadProperty<IEnumerable<object>>(hiddenTool, "Details"), detail =>
                string.Equals(ReadProperty<string>(detail, "Label"), "Cwd", StringComparison.Ordinal)
                && string.Equals(ReadProperty<string>(detail, "Value"), "C:\\workspace", StringComparison.Ordinal));
            InvokeNonPublicHandler(control, "OnToolDetailToggleClick", new Button { CommandParameter = hiddenTool }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);
            Assert.Contains(window.GetVisualDescendants().OfType<Button>(), button =>
                IsEffectivelyVisible(button)
                && AutomationProperties.GetName(button) == "Copy tool output");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptProjectionPreservesSupersededRuntimeErrorInsideWorkingSpan()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages =
            [
                new OpenCodeMessage(
                    "msg-start",
                    OpenCodeMessageRole.User,
                    now.AddMinutes(-3),
                    [new OpenCodeTextMessagePart("Start work")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-tool",
                    OpenCodeMessageRole.Assistant,
                    now.AddMinutes(-2),
                    [new OpenCodeToolMessagePart("call-1", "bash", OpenCodeToolStatus.Completed, "ls", "hidden tool output", null)],
                    new OpenCodeMessageMetadata(null, "build") { FinishReason = "tool-calls" },
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-terminal-error",
                    OpenCodeMessageRole.Assistant,
                    now.AddMinutes(-1),
                    [new OpenCodeTextMessagePart("Bad Request: model unsupported")
                    {
                        IsSynthetic = true,
                        Metadata = new Dictionary<string, string>
                        {
                            ["source"] = "opencodeavalonia_runtime_prompt_error",
                            ["prompt_message_id"] = "msg-start",
                        },
                    }],
                    new OpenCodeMessageMetadata(null, null) { FinishReason = "error" },
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage(
                    "msg-final",
                    OpenCodeMessageRole.Assistant,
                    now,
                    [new OpenCodeTextMessagePart("Final answer")],
                    new OpenCodeMessageMetadata(null, "build") { FinishReason = "stop" },
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
            ];
            fakeSession.SetSemanticRows(
                ("msg-tool", OpenCodeTranscriptSemanticRowKind.Working, "msg-start"),
                ("msg-terminal-error", OpenCodeTranscriptSemanticRowKind.Final, "msg-start"),
                ("msg-final", OpenCodeTranscriptSemanticRowKind.Final, "msg-start"));
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(3, messages.Length);
            Assert.Equal("msg-final", ReadProperty<string>(messages[2], "Id"));
            Assert.Equal("Working", ReadEnumName(Assert.Single(ReadTranscriptBlocks(messages[1])), "Kind"));
            var working = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(messages[1])), "Working");
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = working }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForTranscriptAsync(control);
            var error = Assert.Single(ReadProperty<IEnumerable<object>>(working, "Messages"), message =>
                string.Equals(ReadProperty<string>(message, "Id"), "msg-terminal-error", StringComparison.Ordinal));
            Assert.Equal("PromptError", ReadEnumName(Assert.Single(ReadTranscriptBlocks(error)), "Kind"));
            var visibleText = window.GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(block => block.IsVisible)
                .Select(block => block.Text)
                .ToArray();
            Assert.Contains("Prompt failed", visibleText);
            Assert.Contains("Bad Request: model unsupported", visibleText);
            Assert.DoesNotContain("hidden tool output", visibleText);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptKeepsPriorWorkingProjectionBeforePendingPrompt()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages =
            [
                new OpenCodeMessage(
                    "msg-prior-user",
                    OpenCodeMessageRole.User,
                    now.AddMinutes(-4),
                    [new OpenCodeTextMessagePart("Prior prompt")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-prior-tool",
                    OpenCodeMessageRole.Assistant,
                    now.AddMinutes(-3),
                    [new OpenCodeTextMessagePart("prior hidden working output")],
                    new OpenCodeMessageMetadata(null, "build") { FinishReason = "tool-calls" },
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage(
                    "msg-prior-final",
                    OpenCodeMessageRole.Assistant,
                    now.AddMinutes(-2),
                    [new OpenCodeTextMessagePart("Prior final")],
                    new OpenCodeMessageMetadata(null, "build") { FinishReason = "stop" },
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage(
                    "msg-next-prompt",
                    OpenCodeMessageRole.User,
                    now.AddMinutes(-1),
                    [new OpenCodeTextMessagePart("Next prompt")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
            ];
            fakeSession.SetSemanticRows(
                ("msg-prior-tool", OpenCodeTranscriptSemanticRowKind.Working, "msg-prior-user"),
                ("msg-prior-final", OpenCodeTranscriptSemanticRowKind.Final, "msg-prior-user"));
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var ids = ReadViewModelMessages(control)
                .Select(message => ReadProperty<string>(message, "Id"))
                .ToArray();
            Assert.Equal("msg-prior-user", ids[0]);
            Assert.StartsWith("oca-working:", ids[1], StringComparison.Ordinal);
            Assert.Equal("msg-prior-final", ids[2]);
            Assert.Equal("msg-next-prompt", ids[3]);
            Assert.DoesNotContain("msg-prior-tool", ids);
            Assert.Single(ids.Where(id => id.StartsWith("oca-working:", StringComparison.Ordinal)));

            var visibleText = window.GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(block => block.IsVisible)
                .Select(block => block.Text)
                .ToArray();
            Assert.Contains("Prior prompt", visibleText);
            Assert.Contains("Working", visibleText);
            Assert.Contains("Prior final", visibleText);
            Assert.Contains("Next prompt", visibleText);
            Assert.DoesNotContain("prior hidden working output", visibleText);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public void LiveTranscriptScopeKeepsUnfinishedAssistantBehindQueuedUser()
    {
        var projected = new[]
        {
            CreateTestMessage("msg-initial", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Initial prompt")]),
            CreateTestMessage("msg-assistant-streaming", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("# Still answering", OpenCodeTextFormat.Markdown)]),
            CreateTestMessage("msg-follow-up", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Steer this run")]),
        };
        var options = OpenCodeMessageRenderOptions.Create(
            new OpenCodeSessionCapabilities { SupportsMarkdown = true },
            OpenCodeFeatureToggles.Default,
            diagnosticsEnabled: false,
            completeFinalOutputMessageIds: new HashSet<string>(StringComparer.Ordinal));

        var liveIndex = OpenCodeControlViewModel.ResolveLiveTranscriptMessageIndex(projected, OpenCodeSessionState.Running, options);
        Assert.Equal("msg-assistant-streaming", projected[liveIndex].Id);
    }

    [Fact]
    public async Task TranscriptShowsQueuedAdornmentForFollowUpBehindUnfinishedAssistant()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Running, "Working");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-initial", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Initial prompt")]),
                CreateTestMessage("msg-assistant-streaming", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Still answering")]),
                new OpenCodeMessage(
                    "msg-follow-up",
                    OpenCodeMessageRole.User,
                    now,
                    [new OpenCodeTextMessagePart("Steer this run")],
                    QueuedInputMetadata(),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.Copy | OpenCodeMessageActionAvailability.Retry),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var followUp = ReadViewModelMessages(control).Single(message => ReadProperty<string>(message, "Id") == "msg-follow-up");
            Assert.True(ReadBoolProperty(followUp, "IsQueued"));
            Assert.Contains("Queued", VisibleText(window));
            var queuedIndicator = Assert.Single(window.GetVisualDescendants().OfType<Border>(), border => border.Name == "QueuedFollowUpIndicator" && IsEffectivelyVisible(border));
            Assert.Equal("Pending input status", AutomationProperties.GetName(queuedIndicator));
            Assert.Equal("This input is pending consumption by the session", AutomationProperties.GetHelpText(queuedIndicator));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptShowsQueuedAdornmentForFollowUpBehindToolCallAssistant()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.WaitingForTool, "Waiting for tool");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-initial", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Initial prompt")]),
                CreateTestMessage(
                    "msg-assistant-tool-call",
                    OpenCodeMessageRole.Assistant,
                    [new OpenCodeTextMessagePart("Calling a tool")],
                    new OpenCodeMessageMetadata(null, null) { FinishReason = "tool-calls" }),
                CreateQueuedFollowUp(),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var followUp = ReadViewModelMessages(control).Single(message => ReadProperty<string>(message, "Id") == "msg-follow-up");
            Assert.True(ReadBoolProperty(followUp, "IsQueued"));
            Assert.Contains("Queued", VisibleText(window));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptKeepsQueuedAdornmentAfterPriorAssistantCompletesUntilNativeConsumption()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Running, "Working");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-initial", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Initial prompt")]),
                CreateTestMessage("msg-assistant-streaming", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Still answering")]),
                CreateQueuedFollowUp(),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);
            Assert.Contains("Queued", VisibleText(window));

            fakeSession.Messages =
            [
                CreateTestMessage("msg-initial", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Initial prompt")]),
                CreateTestMessage(
                    "msg-assistant-streaming",
                    OpenCodeMessageRole.Assistant,
                    [new OpenCodeTextMessagePart("Still answering")],
                    new OpenCodeMessageMetadata(null, null) { CompletedAt = now }),
                CreateQueuedFollowUp(),
            ];
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await AssertQueuedUntilNativeConsumption(control, window, fakeSession);

            await WaitUntilAsync(
                () => !ReadBoolProperty(ReadViewModelMessages(control).Single(message => ReadProperty<string>(message, "Id") == "msg-follow-up"), "IsQueued"),
                TimeSpan.FromSeconds(2));
            Assert.DoesNotContain("Queued", VisibleText(window));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptKeepsQueuedAdornmentAfterTerminalRowUntilNativeConsumption()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Running, "Working");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-initial", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Initial prompt")]),
                CreateTestMessage("msg-assistant-streaming", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Still answering")]),
                CreateQueuedFollowUp(),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);
            Assert.Contains("Queued", VisibleText(window));

            fakeSession.Messages =
            [
                CreateTestMessage("msg-initial", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Initial prompt")]),
                CreateTestMessage("msg-assistant-streaming", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Still answering")]),
                CreateQueuedFollowUp(),
                new OpenCodeMessage(
                    "oca:runtime:error:msg-follow-up",
                    OpenCodeMessageRole.Assistant,
                    now.AddTicks(1),
                    [new OpenCodeTextMessagePart("Follow-up failed")
                    {
                        IsSynthetic = true,
                        Metadata = new Dictionary<string, string>(StringComparer.Ordinal)
                        {
                            ["source"] = "opencodeavalonia_runtime_prompt_error",
                            ["prompt_message_id"] = "msg-follow-up",
                        },
                    }],
                    new OpenCodeMessageMetadata(null, null) { FinishReason = "error" },
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.Copy),
            ];
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await AssertQueuedUntilNativeConsumption(control, window, fakeSession);

            await WaitUntilAsync(
                () => !ReadBoolProperty(ReadViewModelMessages(control).Single(message => ReadProperty<string>(message, "Id") == "msg-follow-up"), "IsQueued"),
                TimeSpan.FromSeconds(2));
            Assert.DoesNotContain("Queued", VisibleText(window));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptKeepsQueuedAdornmentAfterLaterAssistantStartsUntilNativeConsumption()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Running, "Working");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-initial", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Initial prompt")]),
                CreateTestMessage("msg-assistant-streaming", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Still answering")]),
                CreateQueuedFollowUp(),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);
            Assert.Contains("Queued", VisibleText(window));

            fakeSession.Messages =
            [
                CreateTestMessage("msg-initial", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Initial prompt")]),
                CreateTestMessage("msg-assistant-streaming", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Still answering")]),
                CreateQueuedFollowUp(),
                CreateTestMessage("msg-assistant-after-follow-up", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Using the follow-up")]),
            ];
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await AssertQueuedUntilNativeConsumption(control, window, fakeSession);

            await WaitUntilAsync(
                () => !ReadBoolProperty(ReadViewModelMessages(control).Single(message => ReadProperty<string>(message, "Id") == "msg-follow-up"), "IsQueued"),
                TimeSpan.FromSeconds(2));
            Assert.DoesNotContain("Queued", VisibleText(window));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    private static OpenCodeMessageMetadata QueuedInputMetadata() => new(null, null)
    {
        PendingInput = new("input-follow-up", OpenCodePromptDelivery.Steer, OpenCodePendingInputStatus.Queued, "user"),
    };

    private static OpenCodeMessage CreateQueuedFollowUp() => CreateTestMessage(
        "msg-follow-up", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Steer this run")], QueuedInputMetadata());

    private static async Task AssertQueuedUntilNativeConsumption(OpenCodeControl control, Window window, FakeSession session)
    {
        await WaitForLayoutAsync(4);
        Assert.True(ReadBoolProperty(ReadViewModelMessages(control).Single(message => ReadProperty<string>(message, "Id") == "msg-follow-up"), "IsQueued"));
        Assert.Contains("Queued", VisibleText(window));
        session.Messages = session.Messages.Select(message => message.Id == "msg-follow-up"
            ? message with { Metadata = message.Metadata with { PendingInput = null } } : message).ToArray();
        session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
    }

    [Fact]
    public async Task TranscriptDoesNotShowQueuedAdornmentForReadyStatePrompt()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Ready, "Ready");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-ready-user", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Ready prompt")]),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var prompt = Assert.Single(ReadViewModelMessages(control));
            Assert.False(ReadBoolProperty(prompt, "IsQueued"));
            Assert.DoesNotContain("Queued", VisibleText(window));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Border>(), border => border.Name == "QueuedFollowUpIndicator" && IsEffectivelyVisible(border));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptRebuildsVisualRowsWhenRecordedCompletionPermitsWorking()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages =
            [
                new OpenCodeMessage(
                    "msg-start",
                    OpenCodeMessageRole.User,
                    now.AddMinutes(-2),
                    [new OpenCodeTextMessagePart("Use tools")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-tool",
                    OpenCodeMessageRole.Assistant,
                    now.AddMinutes(-1),
                    [
                        new OpenCodeTextMessagePart("I will inspect the workspace."),
                        new OpenCodeToolMessagePart("call-1", "glob", OpenCodeToolStatus.Completed, "glob", "stale tool output", null),
                    ],
                    new OpenCodeMessageMetadata(null, null) { FinishReason = "tool-calls" },
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage(
                    "msg-final",
                    OpenCodeMessageRole.Assistant,
                    now,
                    [new OpenCodeTextMessagePart("Final summarized answer")],
                    new OpenCodeMessageMetadata(null, null) { FinishReason = "stop" },
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.Copy),
            ];
            fakeSession.SetSemanticRows(("msg-tool", OpenCodeTranscriptSemanticRowKind.Ordinary, null),
                ("msg-final", OpenCodeTranscriptSemanticRowKind.Ordinary, null));
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var messages = ReadViewModelMessages(control);
            var collectionActions = new List<NotifyCollectionChangedAction>();
            Assert.IsAssignableFrom<INotifyCollectionChanged>(messages).CollectionChanged += (_, args) => collectionActions.Add(args.Action);
            Assert.Contains("I will inspect the workspace.", VisibleText(window));
            Assert.Contains("Final summarized answer", VisibleText(window));

            fakeSession.SetSemanticRows(
                ("msg-tool", OpenCodeTranscriptSemanticRowKind.Working, "msg-start"),
                ("msg-final", OpenCodeTranscriptSemanticRowKind.Final, "msg-start"));
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Capabilities);

            await WaitUntilAsync(
                () => ReadViewModelMessages(control).Select(message => ReadProperty<string>(message, "Id")).Any(id => id.StartsWith("oca-working:", StringComparison.Ordinal)),
                TimeSpan.FromSeconds(2));
            await WaitForLayoutAsync(4);

            var ids = ReadViewModelMessages(control).Select(message => ReadProperty<string>(message, "Id")).ToArray();
            Assert.Equal(3, ids.Length);
            Assert.Equal("msg-start", ids[0]);
            Assert.StartsWith("oca-working:", ids[1], StringComparison.Ordinal);
            Assert.Equal("msg-final", ids[2]);
            Assert.DoesNotContain(NotifyCollectionChangedAction.Reset, collectionActions);
            Assert.Contains(NotifyCollectionChangedAction.Remove, collectionActions);
            var visibleText = VisibleText(window);
            Assert.Contains("Working", visibleText);
            Assert.Contains("Final summarized answer", visibleText);
            Assert.DoesNotContain("I will inspect the workspace.", visibleText);
            Assert.DoesNotContain("stale tool output", visibleText);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptKeepsWorkingRowsDistinctAcrossSemanticOwners()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages =
            [
                new OpenCodeMessage(
                    "msg-first-user",
                    OpenCodeMessageRole.User,
                    now.AddMinutes(-5),
                    [new OpenCodeTextMessagePart("First prompt")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-first-tool",
                    OpenCodeMessageRole.Assistant,
                    now.AddMinutes(-4),
                    [new OpenCodeToolMessagePart("call-first", "read", OpenCodeToolStatus.Completed, "read first", "first tool output", null)],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-first-final",
                    OpenCodeMessageRole.Assistant,
                    now.AddMinutes(-3),
                    [new OpenCodeTextMessagePart("First final")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
            ];
            fakeSession.SetSemanticRows(
                ("msg-first-tool", OpenCodeTranscriptSemanticRowKind.Working, "msg-first-user"),
                ("msg-first-final", OpenCodeTranscriptSemanticRowKind.Final, "msg-first-user"));
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            fakeSession.Messages =
            [
                .. fakeSession.Messages,
                new OpenCodeMessage(
                    "msg-second-user",
                    OpenCodeMessageRole.User,
                    now.AddMinutes(-2),
                    [new OpenCodeTextMessagePart("Second prompt")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-second-tool",
                    OpenCodeMessageRole.Assistant,
                    now.AddMinutes(-1),
                    [new OpenCodeToolMessagePart("call-second", "read", OpenCodeToolStatus.Completed, "read second", "second tool output", null)],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-second-final",
                    OpenCodeMessageRole.Assistant,
                    now,
                    [new OpenCodeTextMessagePart("Second final")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
            ];
            fakeSession.SetSemanticRows(
                ("msg-first-tool", OpenCodeTranscriptSemanticRowKind.Working, "msg-first-user"),
                ("msg-first-final", OpenCodeTranscriptSemanticRowKind.Final, "msg-first-user"),
                ("msg-second-tool", OpenCodeTranscriptSemanticRowKind.Working, "msg-second-user"),
                ("msg-second-final", OpenCodeTranscriptSemanticRowKind.Final, "msg-second-user"));
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Capabilities);
            await WaitForTranscriptAsync(control);

            var messages = ReadViewModelMessages(control).ToArray();
            var workingMessages = messages
                .Where(message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal))
                .ToArray();
            Assert.Equal(2, workingMessages.Length);
            Assert.NotEqual(ReadProperty<string>(workingMessages[0], "Id"), ReadProperty<string>(workingMessages[1], "Id"));

            var firstWorking = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(workingMessages[0])), "Working");
            var secondWorking = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(workingMessages[1])), "Working");
            var vm = Assert.IsType<OpenCodeControlViewModel>(control.DataContext);
            vm.SetTranscriptDetailExpansion((OpenCodeWorkingSpanViewItem)firstWorking, true);
            vm.SetTranscriptDetailExpansion((OpenCodeWorkingSpanViewItem)secondWorking, true);
            await WaitForTranscriptAsync(control);
            var firstHiddenMessage = Assert.Single(ReadProperty<IEnumerable<object>>(firstWorking, "Messages"));
            var secondHiddenMessage = Assert.Single(ReadProperty<IEnumerable<object>>(secondWorking, "Messages"));
            var firstTool = ReadProperty<object>(Assert.Single(ReadProperty<IEnumerable<object>>(firstHiddenMessage, "Blocks")), "Tool");
            var secondTool = ReadProperty<object>(Assert.Single(ReadProperty<IEnumerable<object>>(secondHiddenMessage, "Blocks")), "Tool");

            Assert.Equal("first tool output", ReadProperty<string>(firstTool, "Output"));
            Assert.Equal("second tool output", ReadProperty<string>(secondTool, "Output"));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptWorkingRowUsesFilteredHiddenIdsAndKeepsFinalOutOfDetail()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages =
            [
                new OpenCodeMessage(
                    "msg-start",
                    OpenCodeMessageRole.User,
                    now.AddMinutes(-2),
                    [new OpenCodeTextMessagePart("Run some tools")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-tool",
                    OpenCodeMessageRole.Assistant,
                    now.AddMinutes(-1),
                    [new OpenCodeToolMessagePart("call-tool", "bash", OpenCodeToolStatus.Completed, "Inspect", "tool output", null)],
                    new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "tool-calls" },
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-final",
                    OpenCodeMessageRole.Assistant,
                    now,
                    [new OpenCodeTextMessagePart("Final tool summary")],
                    new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "stop" },
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
            ];
            fakeSession.SetSemanticRows(
                ("msg-tool", OpenCodeTranscriptSemanticRowKind.Working, "msg-start"),
                ("msg-final", OpenCodeTranscriptSemanticRowKind.Final, "msg-start"));
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var messages = ReadViewModelMessages(control).ToArray();
            var workingMessageId = Assert.Single(messages
                .Select(message => ReadProperty<string>(message, "Id")),
                id => id.StartsWith("oca-working:", StringComparison.Ordinal));
            Assert.Equal(["msg-start", workingMessageId, "msg-final"], messages.Select(message => ReadProperty<string>(message, "Id")).ToArray());
            var working = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(messages[1])), "Working");
            Assert.Empty(((OpenCodeWorkingSpanViewItem)working).Messages);
            Assert.Equal("msg-tool", Assert.Single(((OpenCodeWorkingSpanViewItem)working).Sources).Id);

            var visibleText = window.GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(block => block.IsVisible)
                .Select(block => block.Text)
                .ToArray();
            Assert.Contains("Final tool summary", visibleText);
            Assert.DoesNotContain("tool output", visibleText);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptProjectsEachSemanticWorkingMessageOnce()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-first-user", OpenCodeMessageRole.User, now.AddMinutes(-4), [new OpenCodeTextMessagePart("First")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-shared-tool", OpenCodeMessageRole.Assistant, now.AddMinutes(-3), [new OpenCodeToolMessagePart("call-shared", "bash", OpenCodeToolStatus.Completed, "Inspect", "shared output", null)], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-first-user", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-first-final", OpenCodeMessageRole.Assistant, now.AddMinutes(-2), [new OpenCodeTextMessagePart("First final")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-first-user", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-second-user", OpenCodeMessageRole.User, now.AddMinutes(-1), [new OpenCodeTextMessagePart("Second")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-second-final", OpenCodeMessageRole.Assistant, now, [new OpenCodeTextMessagePart("Second final")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-second-user", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
            ];
            fakeSession.SetSemanticRows(
                ("msg-shared-tool", OpenCodeTranscriptSemanticRowKind.Working, "msg-first-user"),
                ("msg-first-final", OpenCodeTranscriptSemanticRowKind.Final, "msg-first-user"),
                ("msg-second-final", OpenCodeTranscriptSemanticRowKind.Final, "msg-second-user"));
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Single(messages.Where(message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal)));
            Assert.Contains(messages, message => ReadProperty<string>(message, "Id") == "msg-second-final");

            var visibleText = window.GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(block => block.IsVisible)
                .Select(block => block.Text)
                .ToArray();
            Assert.Contains("First final", visibleText);
            Assert.Contains("Second final", visibleText);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptDoesNotInferFinalFromRepeatedToolPreamble()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-user", OpenCodeMessageRole.User, now.AddMinutes(-4), [new OpenCodeTextMessagePart("Use tools")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-tool-plan", OpenCodeMessageRole.Assistant, now.AddMinutes(-3), [new OpenCodeTextMessagePart("I'll exercise a few safe read-only workspace tools and report what they show."), new OpenCodeToolMessagePart("call-tool", "bash", OpenCodeToolStatus.Completed, "date", "done", null)], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-user", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-tool-result", OpenCodeMessageRole.Assistant, now.AddMinutes(-2), [new OpenCodeToolMessagePart("call-tool-result", "bash", OpenCodeToolStatus.Completed, "date", "done", null)], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-user", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-duplicate-preamble", OpenCodeMessageRole.Assistant, now.AddMinutes(-1), [new OpenCodeTextMessagePart("I'll exercise a few safe read-only workspace tools and report what they show.")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-user" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
            ];
            fakeSession.SetSemanticRows(fakeSession.Messages.Select(message =>
                (message.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, (string?)null)).ToArray());
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.DoesNotContain(messages, message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal));
            Assert.Equal(["msg-user", "msg-tool-plan", "msg-tool-result", "msg-duplicate-preamble"], messages.Select(message => ReadProperty<string>(message, "Id")).ToArray());

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptPreservesOrdinarySemanticRows()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages =
            [
                new OpenCodeMessage(
                    "msg-start",
                    OpenCodeMessageRole.User,
                    DateTimeOffset.UtcNow.AddMinutes(-2),
                    [new OpenCodeTextMessagePart("Start work")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-tool",
                    OpenCodeMessageRole.Assistant,
                    DateTimeOffset.UtcNow.AddMinutes(-1),
                    [new OpenCodeToolMessagePart("call-1", "bash", OpenCodeToolStatus.Completed, "ls", "intermediate tool output", null)],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage(
                    "msg-final",
                    OpenCodeMessageRole.Assistant,
                    DateTimeOffset.UtcNow,
                    [new OpenCodeTextMessagePart("Final answer")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
            ];
            fakeSession.SetSemanticRows(fakeSession.Messages.Select(message =>
                (message.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, (string?)null)).ToArray());
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(["msg-start", "msg-tool", "msg-final"], messages.Select(message => ReadProperty<string>(message, "Id")).ToArray());
            Assert.DoesNotContain(messages, message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptDoesNotShowWorkingRowWhenNoWorkingRowsExist()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages =
            [
                new OpenCodeMessage(
                    "msg-start",
                    OpenCodeMessageRole.User,
                    DateTimeOffset.UtcNow.AddMinutes(-1),
                    [new OpenCodeTextMessagePart("Start work")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-final",
                    OpenCodeMessageRole.Assistant,
                    DateTimeOffset.UtcNow,
                    [new OpenCodeTextMessagePart("Final answer")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(2, messages.Length);
            Assert.Equal("msg-start", ReadProperty<string>(messages[0], "Id"));
            Assert.Equal("msg-final", ReadProperty<string>(messages[1], "Id"));

            var visibleText = window.GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(block => block.IsVisible)
                .Select(block => block.Text)
                .ToArray();
            Assert.Contains("Start work", visibleText);
            Assert.Contains("Final answer", visibleText);
            Assert.DoesNotContain("Working", visibleText);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptKeepsMultipleFinalRowsVisible()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages =
            [
                new OpenCodeMessage(
                    "msg-first-start",
                    OpenCodeMessageRole.User,
                    DateTimeOffset.UtcNow.AddMinutes(-3),
                    [new OpenCodeTextMessagePart("First prompt")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-first-final",
                    OpenCodeMessageRole.Assistant,
                    DateTimeOffset.UtcNow.AddMinutes(-2),
                    [new OpenCodeTextMessagePart("First answer")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-second-start",
                    OpenCodeMessageRole.User,
                    DateTimeOffset.UtcNow.AddMinutes(-1),
                    [new OpenCodeTextMessagePart("Second prompt")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-second-final",
                    OpenCodeMessageRole.Assistant,
                    DateTimeOffset.UtcNow,
                    [new OpenCodeTextMessagePart("Second answer")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
            ];
            fakeSession.SetSemanticRows(
                ("msg-first-final", OpenCodeTranscriptSemanticRowKind.Final, "msg-first-start"),
                ("msg-second-final", OpenCodeTranscriptSemanticRowKind.Final, "msg-second-start"));
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var visibleText = window.GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(block => block.IsVisible)
                .Select(block => block.Text)
                .ToArray();
            Assert.Contains("First answer", visibleText);
            Assert.Contains("Second answer", visibleText);
            Assert.DoesNotContain("Working", visibleText);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptDoesNotCollapseStaticOrdinaryHistory()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages =
            [
                new OpenCodeMessage(
                    "msg-start",
                    OpenCodeMessageRole.User,
                    DateTimeOffset.UtcNow.AddMinutes(-1),
                    [new OpenCodeTextMessagePart("Start work")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-final",
                    OpenCodeMessageRole.Assistant,
                    DateTimeOffset.UtcNow,
                    [new OpenCodeTextMessagePart("Final answer")],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var visibleText = window.GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(block => block.IsVisible)
                .Select(block => block.Text)
                .ToArray();
            Assert.Contains("Start work", visibleText);
            Assert.Contains("Final answer", visibleText);
            Assert.DoesNotContain("Working", visibleText);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptBaselineUsesMatchingDescriptorAndCatalogRemovalSuppressesCompactionRegion()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Ready, "Ready");
            var now = DateTimeOffset.UtcNow;
            var tail = new[]
            {
                new OpenCodeMessage("msg-start", OpenCodeMessageRole.User, now.AddMinutes(-3), [new OpenCodeTextMessagePart("Original prompt")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-pre", OpenCodeMessageRole.Assistant, now.AddMinutes(-2), [new OpenCodeTextMessagePart("Raw work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact", OpenCodeMessageRole.User, now.AddMinutes(-1), [new OpenCodeCompactionMessagePart(true, false) { MarkerId = "marker-1", TailStartMessageId = "tail-1" }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary", OpenCodeMessageRole.Assistant, now, [new OpenCodeTextMessagePart("Summary body")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
            };
            var descriptor = CreateCompactionRegionDescriptor("msg-earlier-region-start", "marker-1", 2, 2, "msg-summary", "Summary preview");
            var current = new[] { tail[^1] };
            fakeSession.Messages = current;
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsCompactionMarkers = true,
                SupportsCompactionRecall = true,
            };
            fakeSession.TranscriptBaseline = new OpenCodeTranscriptBaseline([descriptor]);
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(2, messages.Length);
            var compacted = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(messages[0])), "CompactionSummary");
            Assert.Equal(descriptor, ReadProperty<OpenCodeCompactionRegionDescriptor>(compacted, "Descriptor"));
            Assert.True(ReadProperty<bool>(compacted, "CanRecall"));
            Assert.Equal("msg-summary", ReadProperty<string>(messages[1], "Id"));
            Assert.DoesNotContain("Original prompt", VisibleText(window));
            Assert.DoesNotContain("Raw work", VisibleText(window));
            Assert.Contains("Compacted - Summary preview", VisibleText(window));

            fakeSession.TranscriptBaseline = new OpenCodeTranscriptBaseline([]);
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitForTranscriptAsync(control);

            messages = ReadViewModelMessages(control).ToArray();
            Assert.DoesNotContain(messages, message => ReadProperty<string>(message, "Id").StartsWith("oca-compacted:", StringComparison.Ordinal));
            Assert.DoesNotContain("Compacted - Summary preview", VisibleText(window));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task LiveCompactionMarkerAndPhysicalSummaryStreamThroughExistingControlBeforeCatalogReplacement()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var ordinary = new OpenCodeMessage(
                "msg-live-source",
                OpenCodeMessageRole.User,
                now.AddMinutes(-2),
                [new OpenCodeTextMessagePart("Earlier visible row")],
                new OpenCodeMessageMetadata(null, null),
                Array.Empty<OpenCodeDiagnosticItem>(),
                OpenCodeMessageActionAvailability.None);
            var marker = new OpenCodeMessage(
                "msg-live-marker",
                OpenCodeMessageRole.User,
                now.AddMinutes(-1),
                [new OpenCodeCompactionMessagePart(true, false)],
                new OpenCodeMessageMetadata(null, null),
                Array.Empty<OpenCodeDiagnosticItem>(),
                OpenCodeMessageActionAvailability.None);
            var summary = new OpenCodeMessage(
                "msg-live-summary",
                OpenCodeMessageRole.Assistant,
                now,
                [
                    new OpenCodeReasoningMessagePart("reasoning one"),
                    new OpenCodeTextMessagePart("# Partial", OpenCodeTextFormat.Markdown),
                ],
                new OpenCodeMessageMetadata(null, null)
                {
                    ParentMessageId = marker.Id,
                    IsSummaryMessage = true,
                },
                Array.Empty<OpenCodeDiagnosticItem>(),
                OpenCodeMessageActionAvailability.Copy);
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Running, "Compacting context");
            fakeSession.Messages = [ordinary, marker, summary];
            fakeSession.TranscriptBaseline = new OpenCodeTranscriptBaseline([])
            {
                CurrentRows =
                [
                    new OpenCodeTranscriptSemanticRow(ordinary.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, ordinary),
                    new OpenCodeTranscriptSemanticRow(marker.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, marker),
                    new OpenCodeTranscriptSemanticRow(summary.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, summary),
                ],
            };
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsCompactionMarkers = true,
                SupportsCompactionRecall = true,
                SupportsMarkdown = true,
                SupportsReasoning = true,
                SupportsMessageActions = true,
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var externalFocus = new Button { Content = "External focus target" };
            var host = new DockPanel();
            DockPanel.SetDock(externalFocus, Dock.Bottom);
            host.Children.Add(externalFocus);
            host.Children.Add(control);
            var window = new Window { Width = 720, Height = 560, Content = host };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var initialRows = ReadViewModelMessages(control).ToArray();
            Assert.Equal([ordinary.Id, marker.Id, summary.Id], initialRows.Select(row => ReadProperty<string>(row, "Id")));
            var liveSummaryRow = initialRows[^1];
            var markerBlock = Assert.Single(control.GetVisualDescendants().OfType<Border>(), border =>
                border.Name == "CompactionMarkerBlock" && IsEffectivelyVisible(border));
            Assert.False(markerBlock.Focusable);
            Assert.Empty(markerBlock.GetVisualDescendants().OfType<Button>());
            Assert.Equal(
                "Compacted - earlier transcript content summarized",
                Assert.Single(markerBlock.GetVisualDescendants().OfType<SelectableTextBlock>()).Text);
            Assert.Contains("Earlier visible row", VisibleText(window));
            Assert.Contains("Partial", VisibleText(window));
            Assert.NotNull(control.FindControl<ScrollViewer>("TranscriptScrollViewer"));
            Assert.DoesNotContain(control.GetVisualDescendants().OfType<Button>(), button =>
                button.Name == "CompactionSummaryToggleButton" && IsEffectivelyVisible(button));
            Assert.True(externalFocus.Focus());

            var grownSummary = summary with
            {
                Parts =
                [
                    new OpenCodeReasoningMessagePart("reasoning one and two"),
                    new OpenCodeTextMessagePart("# Partial summary", OpenCodeTextFormat.Markdown),
                ],
            };
            fakeSession.Messages = [ordinary, marker, grownSummary];
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitUntilAsync(
                () => VisibleText(window).Contains("Partial summary", StringComparer.Ordinal),
                TimeSpan.FromSeconds(3));

            var grownRows = ReadViewModelMessages(control).ToArray();
            Assert.Same(liveSummaryRow, grownRows[^1]);
            var reasoningBlock = Assert.Single(ReadTranscriptBlocks(grownRows[^1]), block =>
                ReadEnumName(block, "Kind") == "Reasoning");
            var reasoning = ReadProperty<OpenCodeReasoningViewItem>(reasoningBlock, "Reasoning");
            Assert.Equal("reasoning one and two", reasoning.BodyText);
            Assert.True(externalFocus.IsFocused);
            Assert.Equal(3, grownRows.Length);

            var completedSummary = grownSummary with
            {
                Metadata = grownSummary.Metadata with { FinishReason = "stop" },
            };
            var descriptor = CreateCompactionRegionDescriptor(
                ordinary.Id,
                marker.Id,
                1,
                1,
                completedSummary.Id,
                "Partial summary");
            fakeSession.Messages = [completedSummary];
            fakeSession.TranscriptBaseline = new OpenCodeTranscriptBaseline([descriptor])
            {
                CurrentRows =
                [
                    new OpenCodeTranscriptSemanticRow(
                        completedSummary.Id,
                        OpenCodeTranscriptSemanticRowKind.Final,
                        completedSummary),
                ],
            };
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitUntilAsync(
                () => ReadViewModelMessages(control).Count() == 2
                      && control.GetVisualDescendants().OfType<Button>().Count(button =>
                          button.Name == "CompactionSummaryToggleButton" && IsEffectivelyVisible(button)) == 1,
                TimeSpan.FromSeconds(3));

            var completedRows = ReadViewModelMessages(control).ToArray();
            Assert.StartsWith("oca-compacted:", ReadProperty<string>(completedRows[0], "Id"), StringComparison.Ordinal);
            Assert.Same(liveSummaryRow, completedRows[1]);
            Assert.Equal(completedSummary.Id, ReadProperty<string>(completedRows[1], "Id"));
            Assert.DoesNotContain("Earlier visible row", VisibleText(window));
            Assert.DoesNotContain(control.GetVisualDescendants().OfType<Border>(), border =>
                border.Name == "CompactionMarkerBlock" && IsEffectivelyVisible(border));
            Assert.Single(control.GetVisualDescendants().OfType<Button>(), button =>
                button.Name == "CompactionSummaryToggleButton" && IsEffectivelyVisible(button));
            Assert.True(externalFocus.IsFocused);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FailedLiveCompactionKeepsEarlierRowsMarkerPartialSummaryAndExistingErrorSupplementVisible()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var ordinary = CreateTestMessage(
                "msg-failed-source",
                OpenCodeMessageRole.User,
                [new OpenCodeTextMessagePart("Earlier failed-compaction row")]);
            var marker = new OpenCodeMessage(
                "msg-failed-marker",
                OpenCodeMessageRole.User,
                now,
                [new OpenCodeCompactionMessagePart(false, false)],
                new OpenCodeMessageMetadata(null, null),
                Array.Empty<OpenCodeDiagnosticItem>(),
                OpenCodeMessageActionAvailability.None);
            var summary = new OpenCodeMessage(
                "msg-failed-summary",
                OpenCodeMessageRole.Assistant,
                now.AddSeconds(1),
                [new OpenCodeTextMessagePart("Partial summary retained")],
                new OpenCodeMessageMetadata(null, null)
                {
                    ParentMessageId = marker.Id,
                    IsSummaryMessage = true,
                },
                Array.Empty<OpenCodeDiagnosticItem>(),
                OpenCodeMessageActionAvailability.Copy);
            var errorPart = new OpenCodeTextMessagePart("Compaction failed")
            {
                Metadata = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["source"] = "opencodeavalonia_runtime_prompt_error",
                },
            };
            var errorSupplement = new OpenCodeMessage(
                "msg-failed-supplement",
                OpenCodeMessageRole.Assistant,
                now.AddSeconds(2),
                [errorPart],
                new OpenCodeMessageMetadata(null, null) { FinishReason = "error" },
                Array.Empty<OpenCodeDiagnosticItem>(),
                OpenCodeMessageActionAvailability.None);
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Ready, "Ready");
            fakeSession.Messages = [ordinary, marker, summary, errorSupplement];
            fakeSession.TranscriptBaseline = new OpenCodeTranscriptBaseline([])
            {
                CurrentRows =
                [
                    new OpenCodeTranscriptSemanticRow(ordinary.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, ordinary),
                    new OpenCodeTranscriptSemanticRow(marker.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, marker),
                    new OpenCodeTranscriptSemanticRow(summary.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, summary),
                ],
            };
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsCompactionMarkers = true,
                SupportsCompactionRecall = true,
                SupportsMessageActions = true,
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 620, Height = 480, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            Assert.Empty(fakeSession.TranscriptBaseline.Regions);
            Assert.Equal(4, ReadViewModelMessages(control).Count());
            Assert.Contains("Earlier failed-compaction row", VisibleText(window));
            var markerBlock = Assert.Single(control.GetVisualDescendants().OfType<Border>(), border =>
                border.Name == "CompactionMarkerBlock" && IsEffectivelyVisible(border));
            Assert.Equal(
                "Compacted - earlier transcript content summarized",
                Assert.Single(markerBlock.GetVisualDescendants().OfType<SelectableTextBlock>()).Text);
            Assert.Contains("Partial summary retained", VisibleText(window));
            Assert.Contains("Compaction failed", VisibleText(window));
            Assert.DoesNotContain(control.GetVisualDescendants().OfType<Button>(), button =>
                button.Name == "CompactionSummaryToggleButton" && IsEffectivelyVisible(button));
            Assert.NotNull(control.FindControl<ScrollViewer>("TranscriptScrollViewer"));

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task LegacyWaitingForFinalResponseStatusIsNormalizedBeforeDisplay()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Running, "Waiting for final response");
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);
            await OpenSessionMenuAsync(control);

            var status = control.FindControl<TextBlock>("StatusTextBlock");
            Assert.NotNull(status);
            Assert.Equal("Working", status!.Text);
            Assert.DoesNotContain("Waiting for final response", VisibleText(window));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptPreservesRawCompactionContentWhenCollapseFactsAreMissing()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-start", OpenCodeMessageRole.User, now.AddMinutes(-3), [new OpenCodeTextMessagePart("Start work")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact", OpenCodeMessageRole.User, now.AddMinutes(-2), [new OpenCodeCompactionMessagePart(true, false)], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary", OpenCodeMessageRole.Assistant, now.AddMinutes(-1), [new OpenCodeTextMessagePart("Raw summary")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-final", OpenCodeMessageRole.Assistant, now, [new OpenCodeTextMessagePart("Final answer")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(4, messages.Length);
            var visibleText = window.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsVisible).Select(block => block.Text).ToArray();
            Assert.Contains("Raw summary", visibleText);
            Assert.Contains("Final answer", visibleText);
            Assert.DoesNotContain("Working", visibleText);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ImportedPresentationStateIgnoresVolatileCompactionSummaryExpansion()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var capabilities = new OpenCodeSessionCapabilities
            {
                SupportsCompactionMarkers = true,
                SupportsMessageActions = true,
            };
            var compactionMessageId = OpenCodeTranscriptProjectionKeys.CreateCompactionSummaryMessageId("marker-1");
            var unloadedToolKey = OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey("msg-archived", "call-1");
            var importedVolatileState = new OpenCodeTranscriptPresentationState(
            [
                new OpenCodeTranscriptDetailExpansionState(OpenCodeTranscriptProjectionKeys.CreateCompactionSummaryExpansionKey(compactionMessageId), true, now),
                new OpenCodeTranscriptDetailExpansionState("v1:reasoning|message:msg-summary|part:0", true, now),
                new OpenCodeTranscriptDetailExpansionState("v1:unknown|message:msg-summary", true, now),
                new OpenCodeTranscriptDetailExpansionState(unloadedToolKey, true, now),
            ]);
            var snapshot = new OpenCodeSessionSnapshot(
                OpenCodeSessionSnapshot.CurrentSchemaVersion,
                "ses-import",
                now,
                "C:/repo",
                OpenCodeSessionState.Ready,
                OpenCodeSessionState.Ready,
                "Ready",
                null,
                null,
                null,
                null,
                Array.Empty<OpenCodeSnapshotCheckpointReference>(),
                Array.Empty<OpenCodeSnapshotNotice>())
            {
                TranscriptPresentationState = importedVolatileState,
            };
            var importSession = FakeSession.CreateWithState(OpenCodeSessionState.Ready, "Ready");
            importSession.TranscriptBaseline = new OpenCodeTranscriptBaseline(
                [CreateCompactionRegionDescriptor("msg-start", "marker-1", 2, 2, "msg-summary", "Summary preview")]);
            var control = new OpenCodeControl { Session = importSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await control.ImportSessionSnapshotAsync(snapshot);
            await WaitForTranscriptAsync(control);

            var archiveMessage = ReadViewModelMessages(control).Single(message => ReadProperty<string>(message, "Id").StartsWith("oca-compacted:", StringComparison.Ordinal));
            var compacted = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(archiveMessage)), "CompactionSummary");
            Assert.False(ReadProperty<bool>(compacted, "IsExpanded"));
            Assert.DoesNotContain("pre tool output", VisibleText(window));

            var exported = await control.ExportSessionSnapshotAsync();
            var exportedKeys = exported.TranscriptPresentationState?.DetailExpansionStates.Select(state => state.DetailKey).ToArray() ?? [];
            Assert.DoesNotContain(exportedKeys, key => key.StartsWith("v1:compaction-summary|", StringComparison.Ordinal));
            Assert.DoesNotContain(exportedKeys, key => key.StartsWith("v1:reasoning|", StringComparison.Ordinal));
            Assert.DoesNotContain(exportedKeys, key => key.StartsWith("v1:unknown|", StringComparison.Ordinal));
            Assert.DoesNotContain(unloadedToolKey, exportedKeys);

            window.Close();
            await importSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WorkingDetailExpansionRoundTripsThroughControlSnapshotPresentationState()
    {
        await _session.Dispatch(async () =>
        {
            var exportSession = FakeSession.CreateRich();
            exportSession.Messages =
            [
                new OpenCodeMessage("msg-start", OpenCodeMessageRole.User, DateTimeOffset.UtcNow.AddMinutes(-2), [new OpenCodeTextMessagePart("Start work")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-tool", OpenCodeMessageRole.Assistant, DateTimeOffset.UtcNow.AddMinutes(-1), [new OpenCodeToolMessagePart("call-1", "bash", OpenCodeToolStatus.Completed, "ls", "intermediate tool output", null)], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-final", OpenCodeMessageRole.Assistant, DateTimeOffset.UtcNow, [new OpenCodeTextMessagePart("Final answer")], new OpenCodeMessageMetadata(null, null) { FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
            ];
            exportSession.SetSemanticRows(
                ("msg-tool", OpenCodeTranscriptSemanticRowKind.Working, "msg-start"),
                ("msg-final", OpenCodeTranscriptSemanticRowKind.Final, "msg-start"));
            var exportControl = new OpenCodeControl { Session = exportSession };
            var exportWindow = new Window { Width = 900, Height = 700, Content = exportControl };

            exportWindow.Show();
            await WaitForTranscriptAsync(exportControl);

            var exportWorkingMessage = ReadViewModelMessages(exportControl).Single(message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal));
            var exportWorking = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(exportWorkingMessage)), "Working");
            InvokeNonPublicHandler(exportControl, "OnTranscriptDetailToggleClick", new Button { CommandParameter = exportWorking }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForTranscriptAsync(exportControl);
            Assert.True(ReadProperty<bool>(exportWorking, "IsExpanded"));
            var exportNestedMessage = Assert.Single(ReadProperty<IEnumerable<object>>(exportWorking, "Messages"));
            var exportNestedTool = ReadProperty<object>(Assert.Single(ReadProperty<IEnumerable<object>>(exportNestedMessage, "Blocks")), "Tool");
            InvokeNonPublicHandler(exportControl, "OnToolDetailToggleClick", new Button { CommandParameter = exportNestedTool }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);
            Assert.True(ReadProperty<bool>(exportNestedTool, "IsExpanded"));

            exportSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitForLayoutAsync(4);
            exportWorkingMessage = ReadViewModelMessages(exportControl).Single(message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal));
            exportWorking = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(exportWorkingMessage)), "Working");
            Assert.True(ReadProperty<bool>(exportWorking, "IsExpanded"));
            exportNestedMessage = Assert.Single(ReadProperty<IEnumerable<object>>(exportWorking, "Messages"));
            exportNestedTool = ReadProperty<object>(Assert.Single(ReadProperty<IEnumerable<object>>(exportNestedMessage, "Blocks")), "Tool");
            Assert.True(ReadProperty<bool>(exportNestedTool, "IsExpanded"));

            var snapshot = await exportControl.ExportSessionSnapshotAsync();
            var detailStates = snapshot.TranscriptPresentationState!.DetailExpansionStates;
            Assert.Equal(2, detailStates.Count);
            Assert.Contains(detailStates, state => state.IsExpanded && state.DetailKey.StartsWith("v1:working|message:oca-working:", StringComparison.Ordinal));
            Assert.Contains(detailStates, state => state.IsExpanded && state.DetailKey.StartsWith("v2:tool|", StringComparison.Ordinal));

            exportWindow.Close();

            var importSession = FakeSession.CreateWithState(OpenCodeSessionState.Ready, "Ready");
            importSession.Messages = exportSession.Messages;
            importSession.SetSemanticRows(
                ("msg-tool", OpenCodeTranscriptSemanticRowKind.Working, "msg-start"),
                ("msg-final", OpenCodeTranscriptSemanticRowKind.Final, "msg-start"));
            var importControl = new OpenCodeControl { Session = importSession };
            var importWindow = new Window { Width = 900, Height = 700, Content = importControl };

            importWindow.Show();
            await importControl.ImportSessionSnapshotAsync(snapshot);
            importSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitForTranscriptAsync(importControl);

            var importedWorkingMessage = ReadViewModelMessages(importControl).Single(message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal));
            var importedWorking = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(importedWorkingMessage)), "Working");
            Assert.True(ReadProperty<bool>(importedWorking, "IsExpanded"));
            var importedNestedMessage = Assert.Single(ReadProperty<IEnumerable<object>>(importedWorking, "Messages"));
            var importedNestedTool = ReadProperty<object>(Assert.Single(ReadProperty<IEnumerable<object>>(importedNestedMessage, "Blocks")), "Tool");
            Assert.True(ReadProperty<bool>(importedNestedTool, "IsExpanded"));

            importSession.Messages = Array.Empty<OpenCodeMessage>();
            importSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitUntilAsync(() => !ReadViewModelMessages(importControl).Any(), TimeSpan.FromSeconds(2));
            var retiredSnapshot = await importControl.ExportSessionSnapshotAsync();
            Assert.Empty(retiredSnapshot.TranscriptPresentationState?.DetailExpansionStates ?? []);

            importWindow.Close();
            await exportSession.DisposeAsync();
            await importSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public void PersistentExpansionKeysAcceptExactOwnerFamiliesAndRejectMalformedShapes()
    {
        var working = OpenCodeTranscriptProjectionKeys.CreateWorkingExpansionKey(
            OpenCodeTranscriptProjectionKeys.CreateWorkingMessageId("msg-working-owner", "span-1"));
        var generated = OpenCodeTranscriptProjectionKeys.CreateGeneratedContextExpansionKey("msg-generated-owner", 2);
        var toolCall = OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey("msg-tool-owner", "call-1");
        var toolOrdinal = OpenCodeTranscriptProjectionKeys.CreateToolOrdinalExpansionKey("msg-ordinal-owner", 3, "bash");

        AssertPersistentOwner(working, "msg-working-owner");
        AssertPersistentOwner(generated, "msg-generated-owner");
        AssertPersistentOwner(toolCall, "msg-tool-owner");
        AssertPersistentOwner(toolOrdinal, "msg-ordinal-owner");

        foreach (var malformed in new[]
                 {
                     "v1:working|message:msg-not-synthetic",
                     "v1:generated-context|message:msg-owner|part:01",
                     "v1:generated-context|message:msg-owner|part:-1",
                     "v2:tool|m:not*base64|c:Y2FsbA",
                     "v2:tool|m:bXNn|o:0|n:YmFzaA|extra:value",
                 })
        {
            Assert.False(OpenCodeTranscriptProjectionKeys.TryGetPersistentOwnerMessageId(malformed, out _));
        }

        static void AssertPersistentOwner(string key, string expectedOwner)
        {
            Assert.True(OpenCodeTranscriptProjectionKeys.TryGetPersistentOwnerMessageId(key, out var owner));
            Assert.Equal(expectedOwner, owner);
        }
    }

    [Fact]
    public async Task PresentationOwnerInventoryTracksOnlyRenderedSemanticOwnersAcrossLiveAndSnapshotState()
    {
        await _session.Dispatch(async () =>
        {
        var now = DateTimeOffset.UtcNow;
        var ordinaryCarrier = ToolMessage("msg-ordinary-carrier", "call-ordinary", now.AddMinutes(-8));
        var replayCarrier = ToolMessage("msg-replay-carrier", "call-replay", now.AddMinutes(-7));
        var currentPrompt = CreateTestMessage("msg-current-prompt", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Current prompt")]);
        var workingTool = ToolMessage("msg-working-tool", "call-working", now.AddMinutes(-6));
        var workingContext = ToolMessage("msg-working-context", "call-context", now.AddMinutes(-5));
        var finalCarrier = ToolMessage("msg-final-carrier", "call-final", now.AddMinutes(-4));
        var currentRows = new[]
        {
            new OpenCodeTranscriptSemanticRow("msg-ordinary-rendered", OpenCodeTranscriptSemanticRowKind.Ordinary, ordinaryCarrier)
            {
                SourceMessageId = "msg-ordinary-associated",
            },
            new OpenCodeTranscriptSemanticRow("msg-replay-rendered", OpenCodeTranscriptSemanticRowKind.Replay, replayCarrier)
            {
                SourceMessageId = "msg-replay-associated",
            },
            new OpenCodeTranscriptSemanticRow(currentPrompt.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, currentPrompt),
            new OpenCodeTranscriptSemanticRow(workingTool.Id, OpenCodeTranscriptSemanticRowKind.Working, workingTool)
            {
                SourceMessageId = "msg-working-outer",
            },
            new OpenCodeTranscriptSemanticRow(workingContext.Id, OpenCodeTranscriptSemanticRowKind.Working, workingContext)
            {
                SourceMessageId = "msg-working-outer",
            },
            new OpenCodeTranscriptSemanticRow("msg-final-rendered", OpenCodeTranscriptSemanticRowKind.Final, finalCarrier)
            {
                SourceMessageId = "msg-final-associated",
            },
        };

        var selectedOrdinary = ToolMessage("msg-selected-ordinary-carrier", "call-selected", now.AddMinutes(-3));
        var selectedWorking = ToolMessage("msg-selected-working", "call-selected-working", now.AddMinutes(-2));
        var suppressedContinuation = ToolMessage("msg-selected-continuation-carrier", "call-suppressed", now.AddMinutes(-1));
        var selectedRows = new[]
        {
            new OpenCodeTranscriptSemanticRow("msg-selected-ordinary-rendered", OpenCodeTranscriptSemanticRowKind.Ordinary, selectedOrdinary)
            {
                SourceMessageId = "msg-selected-associated",
            },
            new OpenCodeTranscriptSemanticRow(selectedWorking.Id, OpenCodeTranscriptSemanticRowKind.Working, selectedWorking)
            {
                SourceMessageId = "msg-selected-working-outer",
            },
        };
        var predecessorMessage = ToolMessage("msg-predecessor-carrier", "call-predecessor", now);
        var predecessorRow = new OpenCodeTranscriptSemanticRow(
            "msg-predecessor-rendered",
            OpenCodeTranscriptSemanticRowKind.PrecedingSummary,
            predecessorMessage)
        {
            SourceMessageId = "msg-predecessor-associated",
        };
        var descriptor = CreateCompactionRegionDescriptor(
            "msg-selected-ordinary-rendered",
            "marker-1",
            3,
            2,
            "msg-summary",
            "Summary");
        var session = FakeSession.CreateReady("ses-owner-a");
        session.Messages = currentRows.Select(static row => row.Message).ToArray();
        session.TranscriptBaseline = new OpenCodeTranscriptBaseline([descriptor]) { CurrentRows = currentRows };
        session.CompactionRegionResult = new OpenCodeCompactionRegionBody(
            descriptor,
            OpenCodeCompactionRegionBodyStatus.Complete,
            [selectedOrdinary, selectedWorking, suppressedContinuation])
        {
            Rows = selectedRows,
            PrecedingSummaryRow = predecessorRow,
        };
        await session.SelectCompactionRegionAsync(descriptor);

        var retained = new[]
        {
            OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey("msg-ordinary-rendered", "call-ordinary"),
            OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey("msg-replay-rendered", "call-replay"),
            OpenCodeTranscriptProjectionKeys.CreateWorkingExpansionKey(
                OpenCodeTranscriptProjectionKeys.CreateWorkingMessageId(currentPrompt.Id, workingTool.Id)),
            OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey("msg-working-tool", "call-working"),
            OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey("msg-working-context", "call-context"),
            OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey("msg-final-rendered", "call-final"),
            OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey("msg-selected-ordinary-rendered", "call-selected"),
            OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey("msg-selected-working", "call-selected-working"),
            OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey("msg-predecessor-rendered", "call-predecessor"),
        };
        var rejectedAliases = new[]
        {
            OpenCodeTranscriptProjectionKeys.CreateWorkingExpansionKey(
                OpenCodeTranscriptProjectionKeys.CreateWorkingMessageId("msg-selected-working-outer", "span-selected")),
            OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey("msg-ordinary-carrier", "call-ordinary"),
            OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey("msg-ordinary-associated", "call-associated"),
            OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey("msg-replay-carrier", "call-replay"),
            OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey("msg-replay-associated", "call-replay"),
            OpenCodeTranscriptProjectionKeys.CreateWorkingExpansionKey(
                OpenCodeTranscriptProjectionKeys.CreateWorkingMessageId("msg-working-outer", "span-current")),
            OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey("msg-final-carrier", "call-final"),
            OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey("msg-final-associated", "call-associated"),
            OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey("msg-selected-ordinary-carrier", "call-selected"),
            OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey("msg-selected-associated", "call-associated"),
            OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey("msg-selected-continuation-carrier", "call-suppressed"),
            OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey("msg-predecessor-carrier", "call-predecessor"),
            OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey("msg-predecessor-associated", "call-associated"),
            OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey("msg-never-materialized", "call-unloaded"),
        };
        var viewModel = new OpenCodeControlViewModel();
        var replacement = FakeSession.CreateReady("ses-owner-b");
        replacement.Messages = [ToolMessage("msg-replacement", "call-replacement", now.AddMinutes(1))];
        await using var sessionLifetime = new OpenCodeControlPresentationLifetime(session, Dispatcher.CurrentDispatcher);
        await using var replacementLifetime = new OpenCodeControlPresentationLifetime(replacement, Dispatcher.CurrentDispatcher);
        try
        {
            viewModel.ImportTranscriptPresentationState(new OpenCodeTranscriptPresentationState(
                retained.Concat(rejectedAliases)
                    .Select(key => new OpenCodeTranscriptDetailExpansionState(key, true, now))
                    .ToArray()));

            SyncTranscript(viewModel, session, sessionLifetime);
            await viewModel.DrainRenderOperationsAsync();
            Assert.Equal(retained.OrderBy(static key => key, StringComparer.Ordinal), ExportedKeys(viewModel));

            await session.SelectCompactionRegionAsync(null);
            SyncTranscript(viewModel, session, sessionLifetime);
            await viewModel.DrainRenderOperationsAsync();
            var currentRetained = retained.Take(6).ToArray();
            Assert.Equal(currentRetained.OrderBy(static key => key, StringComparer.Ordinal), ExportedKeys(viewModel));

            session.PhysicallyRetiredTranscriptOwnerIds = new HashSet<string>(["msg-ordinary-rendered"], StringComparer.Ordinal);
            SyncTranscript(viewModel, session, sessionLifetime);
            await viewModel.DrainRenderOperationsAsync();
            Assert.Equal(currentRetained.Skip(1).OrderBy(static key => key, StringComparer.Ordinal), ExportedKeys(viewModel));

            session.PhysicallyRetiredTranscriptOwnerIds = new HashSet<string>(StringComparer.Ordinal);
            viewModel.ImportTranscriptPresentationState(new OpenCodeTranscriptPresentationState(
                [new OpenCodeTranscriptDetailExpansionState(retained[0], true, now)]));
            SyncTranscript(viewModel, session, sessionLifetime);
            await viewModel.DrainRenderOperationsAsync();
            Assert.Equal([retained[0]], ExportedKeys(viewModel));

            SyncTranscript(viewModel, replacement, replacementLifetime);
            await viewModel.DrainRenderOperationsAsync();
            Assert.Empty(ExportedKeys(viewModel));
        }
        finally
        {
            await viewModel.DetachAndRetireAllRenderStatesAsync();
            await session.DisposeAsync();
            await replacement.DisposeAsync();
        }

        static string[] ExportedKeys(OpenCodeControlViewModel viewModel) =>
            viewModel.ExportTranscriptPresentationState()?.DetailExpansionStates
                .Select(state => state.DetailKey)
                .OrderBy(static key => key, StringComparer.Ordinal)
                .ToArray() ?? [];

        static void SyncTranscript(
            OpenCodeControlViewModel viewModel,
            IOpenCodeSession session,
            OpenCodeControlPresentationLifetime lifetime) =>
            viewModel.SyncFromSession(
                session,
                OpenCodeControlSyncScope.Transcript,
                true,
                lifetime,
                session.CaptureTranscriptInput(),
                Array.Empty<OpenCodeSessionBoundTask>(),
                OpenCodeFeatureToggles.Default,
                diagnosticsEnabled: false,
                allowUserInput: true,
                allowMutationAffordances: true,
                allowMonitorChildSessionApprovalActions: false,
                fixedHeaderTitle: null);

        static OpenCodeMessage ToolMessage(string id, string callId, DateTimeOffset createdAt) =>
            new(
                id,
                OpenCodeMessageRole.Assistant,
                createdAt,
                [new OpenCodeToolMessagePart(callId, "bash", OpenCodeToolStatus.Completed, "Tool", "output", null)],
                new OpenCodeMessageMetadata(null, null),
                Array.Empty<OpenCodeDiagnosticItem>(),
                OpenCodeMessageActionAvailability.Copy);
        return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "TranscriptRendering")]
    public async Task ReplayStableOwnerAloneSurvivesLiveReconciliationAndPresentationSnapshotRoundTrip()
    {
        await _session.Dispatch(async () =>
        {
            const string stableId = "msg-replay-stable";
            const string sourceMessageId = "msg-replay-source";
            const string carrierId = "msg-replay-carrier";
            var now = DateTimeOffset.UtcNow;
            var generatedContext = new OpenCodeTextMessagePart(new string('g', 16 * 1024))
            {
                Metadata = new Dictionary<string, string>
                {
                    ["source"] = "host_visible_context",
                    ["label"] = "Generated replay context",
                },
            };
            var carrier = new OpenCodeMessage(
                carrierId,
                OpenCodeMessageRole.Assistant,
                now,
                [
                    generatedContext,
                    new OpenCodeToolMessagePart(string.Empty, "bash", OpenCodeToolStatus.Completed, "Replay tool", "output", null),
                ],
                new OpenCodeMessageMetadata(null, null),
                Array.Empty<OpenCodeDiagnosticItem>(),
                OpenCodeMessageActionAvailability.Copy);

            static OpenCodeTranscriptSemanticRow ReplayRow(OpenCodeMessage message) =>
                new(stableId, OpenCodeTranscriptSemanticRowKind.Replay, message)
                {
                    SourceMessageId = sourceMessageId,
                };

            static FakeSession CreateSession(OpenCodeMessage message)
            {
                var session = FakeSession.CreateReady();
                session.Messages = [message];
                session.TranscriptBaseline = new OpenCodeTranscriptBaseline(Array.Empty<OpenCodeCompactionRegionDescriptor>())
                {
                    CurrentRows = [ReplayRow(message)],
                };
                return session;
            }

            static (object GeneratedContext, object Tool) ReadDetails(OpenCodeControl control)
            {
                var replay = Assert.Single(ReadViewModelMessages(control));
                Assert.Equal(stableId, ReadProperty<string>(replay, "Id"));
                var blocks = ReadTranscriptBlocks(replay).ToArray();
                var generated = ReadProperty<object>(Assert.Single(blocks, block => ReadEnumName(block, "Kind") == "GeneratedContext"), "GeneratedContext");
                var tool = ReadProperty<object>(Assert.Single(blocks, block => ReadEnumName(block, "Kind") == "Tool"), "Tool");
                return (generated, tool);
            }

            var stableGeneratedKey = OpenCodeTranscriptProjectionKeys.CreateGeneratedContextExpansionKey(stableId, 0);
            var stableOrdinalToolKey = OpenCodeTranscriptProjectionKeys.CreateToolOrdinalExpansionKey(stableId, 0, "bash");
            var exportSession = CreateSession(carrier);
            var exportControl = new OpenCodeControl { Session = exportSession };
            var exportWindow = new Window { Width = 900, Height = 700, Content = exportControl };
            exportWindow.Show();
            await WaitForTranscriptAsync(exportControl);

            var exportDetails = ReadDetails(exportControl);
            InvokeNonPublicHandler(exportControl, "OnTranscriptDetailToggleClick", new Button { CommandParameter = exportDetails.GeneratedContext }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            InvokeNonPublicHandler(exportControl, "OnToolDetailToggleClick", new Button { CommandParameter = exportDetails.Tool }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);
            Assert.True(ReadProperty<bool>(exportDetails.GeneratedContext, "IsExpanded"));
            Assert.True(ReadProperty<bool>(exportDetails.Tool, "IsExpanded"));

            exportSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitForLayoutAsync(4);
            exportDetails = ReadDetails(exportControl);
            Assert.True(ReadProperty<bool>(exportDetails.GeneratedContext, "IsExpanded"));
            Assert.True(ReadProperty<bool>(exportDetails.Tool, "IsExpanded"));

            var snapshot = await exportControl.ExportSessionSnapshotAsync();
            var stableStates = snapshot.TranscriptPresentationState!.DetailExpansionStates;
            Assert.Equal([stableGeneratedKey, stableOrdinalToolKey], stableStates.Select(static state => state.DetailKey).OrderBy(static key => key, StringComparer.Ordinal));
            Assert.All(stableStates, static state => Assert.True(state.IsExpanded));
            exportWindow.Close();

            var aliases = new[]
            {
                OpenCodeTranscriptProjectionKeys.CreateGeneratedContextExpansionKey(sourceMessageId, 0),
                OpenCodeTranscriptProjectionKeys.CreateToolOrdinalExpansionKey(sourceMessageId, 0, "bash"),
                OpenCodeTranscriptProjectionKeys.CreateGeneratedContextExpansionKey(carrierId, 0),
                OpenCodeTranscriptProjectionKeys.CreateToolOrdinalExpansionKey(carrierId, 0, "bash"),
            };
            var importedState = new OpenCodeTranscriptPresentationState(
                stableStates.Concat(aliases.Select(key => new OpenCodeTranscriptDetailExpansionState(key, true, now))).ToArray());
            var importSession = CreateSession(carrier);
            var importControl = new OpenCodeControl { Session = importSession };
            var importWindow = new Window { Width = 900, Height = 700, Content = importControl };
            importWindow.Show();
            await importControl.ImportSessionSnapshotAsync(snapshot with { TranscriptPresentationState = importedState });
            await WaitForTranscriptAsync(importControl);

            var importDetails = ReadDetails(importControl);
            Assert.True(ReadProperty<bool>(importDetails.GeneratedContext, "IsExpanded"));
            Assert.True(ReadProperty<bool>(importDetails.Tool, "IsExpanded"));
            var reexported = await importControl.ExportSessionSnapshotAsync();
            var reexportedKeys = reexported.TranscriptPresentationState!.DetailExpansionStates
                .Select(static state => state.DetailKey)
                .OrderBy(static key => key, StringComparer.Ordinal)
                .ToArray();
            Assert.Equal([stableGeneratedKey, stableOrdinalToolKey], reexportedKeys);
            Assert.DoesNotContain(reexportedKeys, aliases.Contains);

            importWindow.Close();
            await exportSession.DisposeAsync();
            await importSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }
}
