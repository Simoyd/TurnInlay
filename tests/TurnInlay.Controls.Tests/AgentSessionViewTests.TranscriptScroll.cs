using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Text;
using TurnInlay.Core;
using ShapeEllipse = Avalonia.Controls.Shapes.Ellipse;
using ShapePath = Avalonia.Controls.Shapes.Path;

namespace TurnInlay.Controls.Tests;


public sealed partial class AgentSessionViewTests
{
    // Large enough to exceed render-cache capacity and cover every mixed part type without repeating equivalent rows thousands of times.
    private const int HugeMixedTranscriptMessageCount = 640;
    private const int HugeMixedTranscriptScrollStepCount = 24;

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task ControlScrollSurfacesReserveScrollbarGutters()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongTranscriptWithMarkdownTail(20);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 520,
                Height = 420,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            Assert.NotNull(transcript);
            var transcriptScrollViewer = control.FindControl<ScrollViewer>("TranscriptScrollViewer");
            Assert.NotNull(transcriptScrollViewer);
            Assert.False(transcriptScrollViewer!.AllowAutoHide);
            Assert.Equal(ScrollBarVisibility.Disabled, transcriptScrollViewer.HorizontalScrollBarVisibility);
            Assert.Equal(ScrollBarVisibility.Auto, transcriptScrollViewer.VerticalScrollBarVisibility);

            var code = string.Join("\n", Enumerable.Range(0, 6).Select(index => $"const veryLongValueName{index} = \"{new string('x', 140)}\";"));
            fakeSession.UpdateTailMarkdownText($"""
Here is wide code.

```typescript
{code}
```
""");
            await WaitUntilAsync(
                () => FindCodeScrollViewer(control) is { } viewer
                    && FindVisibleHorizontalScrollBar(viewer) is not null,
                TimeSpan.FromSeconds(2));
            await WaitForLayoutAsync(4);

            var codeScrollViewer = FindCodeScrollViewer(control);
            Assert.NotNull(codeScrollViewer);
            Assert.False(codeScrollViewer!.AllowAutoHide);
            Assert.True(codeScrollViewer.Extent.Width > codeScrollViewer.Viewport.Width, $"Expected wide fenced code to require horizontal scrolling. Extent={codeScrollViewer.Extent.Width}, Viewport={codeScrollViewer.Viewport.Width}");

            var horizontalScrollBar = FindVisibleHorizontalScrollBar(codeScrollViewer);
            Assert.NotNull(horizontalScrollBar);
            var codeContentOwner = FindCodeContentOwner(codeScrollViewer);
            Assert.NotNull(codeContentOwner);

            var codeContentBottom = GetBoundsRelativeTo(codeContentOwner!, codeScrollViewer).Bottom;
            var scrollBarBounds = GetBoundsRelativeTo(horizontalScrollBar!, codeScrollViewer);
            var codeContentPadding = ReadResource<Thickness>(control, "AgentSessionViewCodeBlockContentPadding");
            const double layoutTolerance = 1.0;
            var readableClearance = scrollBarBounds.Top - codeContentBottom;
            Assert.True(
                readableClearance >= -layoutTolerance,
                $"Expected code content bottom not to overlap the visible horizontal scrollbar. ContentBottom={codeContentBottom}, ScrollbarTop={scrollBarBounds.Top}, ScrollbarHeight={horizontalScrollBar!.Bounds.Height}, Clearance={readableClearance}.");
            Assert.True(
                readableClearance <= codeContentPadding.Bottom + layoutTolerance,
                $"Expected tight code-block clearance to come only from base content padding. ContentBottom={codeContentBottom}, ScrollbarTop={scrollBarBounds.Top}, PaddingBottom={codeContentPadding.Bottom}, Clearance={readableClearance}.");

            fakeSession.UpdateTailMarkdownText("""
Here is narrow code.

```typescript
const shortLine = 1;
```
""");
            await WaitUntilAsync(
                () => FindCodeScrollViewer(control) is { } viewer
                    && viewer.Extent.Width <= viewer.Viewport.Width
                    && FindVisibleHorizontalScrollBar(viewer) is null,
                TimeSpan.FromSeconds(2));
            await WaitForLayoutAsync(4);

            codeScrollViewer = FindCodeScrollViewer(control);
            Assert.NotNull(codeScrollViewer);
            Assert.True(codeScrollViewer!.Extent.Width <= codeScrollViewer.Viewport.Width, $"Expected narrow fenced code to fit without horizontal scrolling. Extent={codeScrollViewer.Extent.Width}, Viewport={codeScrollViewer.Viewport.Width}");
            Assert.Null(FindVisibleHorizontalScrollBar(codeScrollViewer));
            codeContentOwner = FindCodeContentOwner(codeScrollViewer);
            Assert.NotNull(codeContentOwner);
            codeContentBottom = GetBoundsRelativeTo(codeContentOwner!, codeScrollViewer).Bottom;
            var bottomClearance = codeScrollViewer.Bounds.Height - codeContentBottom;
            Assert.True(
                bottomClearance >= -layoutTolerance,
                $"Expected non-overflow code block content not to clip below its viewport. ContentBottom={codeContentBottom}, ViewerHeight={codeScrollViewer.Bounds.Height}, Clearance={bottomClearance}.");
            Assert.True(
                bottomClearance <= codeContentPadding.Bottom + layoutTolerance,
                $"Expected non-overflow code block not to keep an extra bottom gutter. ContentBottom={codeContentBottom}, ViewerHeight={codeScrollViewer.Bounds.Height}, PaddingBottom={codeContentPadding.Bottom}, Clearance={bottomClearance}.");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);

        static ScrollViewer? FindCodeScrollViewer(AgentSessionView control)
        {
            return control.GetVisualDescendants()
                .OfType<ScrollViewer>()
                .FirstOrDefault(viewer => viewer.IsVisible
                    && viewer.HorizontalScrollBarVisibility == ScrollBarVisibility.Auto
                    && viewer.VerticalScrollBarVisibility == ScrollBarVisibility.Disabled
                    && viewer.GetVisualDescendants()
                        .OfType<SelectableCodeBlockText>()
                        .Any(block => block.IsVisible && block.Classes.Contains("codeBlockContent")));
        }

        static ScrollBar? FindVisibleHorizontalScrollBar(ScrollViewer viewer)
        {
            return viewer.GetVisualDescendants()
                .OfType<ScrollBar>()
                .FirstOrDefault(scrollBar => scrollBar.IsVisible
                    && scrollBar.Orientation == Avalonia.Layout.Orientation.Horizontal
                    && scrollBar.Bounds.Width > 0
                    && scrollBar.Bounds.Height > 0);
        }

        static SelectableCodeBlockText? FindCodeContentOwner(ScrollViewer viewer)
        {
            return viewer.GetVisualDescendants()
                .OfType<SelectableCodeBlockText>()
                .SingleOrDefault(block => block.IsVisible && block.Classes.Contains("codeBlockContent"));
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "TranscriptScroll")]
    public async Task LongMessageCopyActionSticksToTranscriptViewportUntilMessageBottomScrollsOff()
    {
        await _session.Dispatch(async () =>
        {
            const string longMessageId = "msg-sticky-copy-long";
            var longText = CreateMultilineText("sticky copy line", 180);
            var start = DateTimeOffset.UtcNow.AddMinutes(-10);
            var tailMessages = Enumerable.Range(0, 24)
                .Select(index => CreateCopyableMessage(
                    $"msg-sticky-copy-tail-{index:D2}",
                    TurnInlayMessageRole.User,
                    $"tail message {index:D2}",
                    start.AddSeconds(index + 1)))
                .ToArray();
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Ready, "Ready");
            fakeSession.Messages =
            [
                CreateCopyableMessage(longMessageId, TurnInlayMessageRole.Assistant, longText, start),
                .. tailMessages,
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsMessageActions = true,
            };

            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 720,
                Height = 360,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(6);

            var scrollViewer = GetTranscriptScrollViewer(control);
            var longBubble = FindTranscriptTextBubble(window, longText);
            var copyButton = FindMessageCopyButton(window, longMessageId);
            var initialBubbleBounds = GetBoundsRelativeTo(longBubble, scrollViewer);
            var contentTop = initialBubbleBounds.Top + scrollViewer.Offset.Y;
            var contentBottom = initialBubbleBounds.Bottom + scrollViewer.Offset.Y;
            var maxOffset = Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height);
            var viewportBottom = scrollViewer.Viewport.Height;
            Assert.True(initialBubbleBounds.Height > scrollViewer.Viewport.Height * 2, $"Expected the fixture bubble to span multiple viewports. BubbleHeight={initialBubbleBounds.Height}, Viewport={scrollViewer.Viewport.Height}.");
            Assert.True(maxOffset > contentBottom + 16, $"Expected tail content to allow scrolling past the long bubble. MaxOffset={maxOffset}, LongBubbleBottom={contentBottom}.");

            var naturalBottomOffset = Math.Clamp(contentBottom - viewportBottom + 20, 0, maxOffset);
            await UserScrollToAsync(control, scrollViewer, naturalBottomOffset, settle: true);
            var naturalBubbleBounds = GetBoundsRelativeTo(longBubble, scrollViewer);
            var naturalActionBounds = GetBoundsRelativeTo(copyButton, scrollViewer);
            Assert.InRange(naturalBubbleBounds.Bottom, 1, viewportBottom + 1);
            Assert.InRange(Math.Abs(naturalActionBounds.Bottom - naturalBubbleBounds.Bottom), 0, 2.5);

            var stickyOffset = Math.Clamp(contentTop + Math.Min(160, Math.Max(80, initialBubbleBounds.Height / 3)), 0, contentBottom - viewportBottom - 20);
            await UserScrollToAsync(control, scrollViewer, stickyOffset, settle: true);
            var stickyBubbleBounds = GetBoundsRelativeTo(longBubble, scrollViewer);
            var stickyActionBounds = GetBoundsRelativeTo(copyButton, scrollViewer);
            Assert.True(stickyBubbleBounds.Top < 0, $"Expected long bubble top above viewport while sticky. Top={stickyBubbleBounds.Top}.");
            Assert.True(stickyBubbleBounds.Bottom > viewportBottom + 20, $"Expected long bubble bottom below viewport while sticky. Bottom={stickyBubbleBounds.Bottom}, ViewportBottom={viewportBottom}.");
            Assert.InRange(Math.Abs(stickyActionBounds.Bottom - viewportBottom), 0, 2.5);
            Assert.InRange(stickyActionBounds.Left - stickyBubbleBounds.Right, 0, 8);

            await UserScrollToAsync(control, scrollViewer, contentBottom + 20, settle: true);
            var pastBubbleBounds = GetBoundsRelativeTo(longBubble, scrollViewer);
            var pastActionBounds = GetBoundsRelativeTo(copyButton, scrollViewer);
            Assert.True(pastBubbleBounds.Bottom < 0, $"Expected long bubble bottom above viewport after scrolling past it. Bottom={pastBubbleBounds.Bottom}.");
            Assert.True(pastActionBounds.Bottom < 0, $"Expected copy action to scroll off with its message. Bottom={pastActionBounds.Bottom}.");

            await CloseWindowAndDrainAsync(window);
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);

        static TurnInlayMessage CreateCopyableMessage(string id, TurnInlayMessageRole role, string text, DateTimeOffset createdAt)
        {
            return new TurnInlayMessage(
                id,
                role,
                createdAt,
                [new TurnInlayTextMessagePart(text)],
                new TurnInlayMessageMetadata(new TurnInlayModelSelection("openai", "gpt-5.4-mini-fast"), "build"),
                Array.Empty<TurnInlayDiagnosticItem>(),
                TurnInlayMessageActionAvailability.Copy | (role == TurnInlayMessageRole.User ? TurnInlayMessageActionAvailability.Retry : TurnInlayMessageActionAvailability.None));
        }

        static Button FindMessageCopyButton(Window window, string messageId)
        {
            return Assert.Single(window.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => AutomationProperties.GetName(button) == "Copy message"
                    && button.CommandParameter is TurnInlayMessageViewItem message
                    && string.Equals(message.Id, messageId, StringComparison.Ordinal)));
        }
    }

    [Fact]
    public async Task LongTranscriptStreamingUpdatesReuseStableItemsWithoutCollectionReset()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongTranscript(180);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            await using var mount = MountControlForPresentation(control, fakeSession);
            var messages = ReadViewModelMessages(control);
            await WaitUntilAsync(() => messages.Count() == 180, TimeSpan.FromSeconds(2));
            Assert.Equal(180, messages.Count());

            var itemsSource = Assert.IsAssignableFrom<INotifyCollectionChanged>(messages);
            var collectionActions = new List<NotifyCollectionChangedAction>();
            itemsSource.CollectionChanged += (_, args) =>
            {
                if (args.Action != NotifyCollectionChangedAction.Move)
                {
                    collectionActions.Add(args.Action);
                }
            };

            var before = messages.ToArray();
            var firstBefore = before[0];
            var tailBefore = before[^1];

            fakeSession.UpdateTailText("assistant streaming 1");
            fakeSession.UpdateTailText("assistant streaming 2");
            fakeSession.UpdateTailText("assistant streaming final");
            await WaitUntilAsync(
                () => string.Equals(ReadFirstStringSegment(ReadViewModelMessages(control).Last(), "TextSegments"), "assistant streaming final", StringComparison.Ordinal),
                TimeSpan.FromSeconds(2));

            var after = messages.ToArray();

            Assert.Equal(180, after.Length);
            Assert.Same(firstBefore, after[0]);
            Assert.Same(tailBefore, after[^1]);
            Assert.DoesNotContain(NotifyCollectionChangedAction.Reset, collectionActions);
            Assert.Equal("assistant streaming final", ReadFirstStringSegment(after[^1], "TextSegments"));

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task DiagnosticsCapturePresentationAndTranscriptScrollCheckpoints()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongTranscript(60);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 640,
                Height = 500,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);
            fakeSession.UpdateTailText(CreateMultilineText("diagnostic tail", 70));
            var publicationWait = System.Diagnostics.Stopwatch.StartNew();
            AgentSessionViewDiagnosticSnapshot diagnostics;
            do
            {
                await WaitForLayoutAsync(1);
                PublishHeadlessInputState();
                diagnostics = await control.ExportDiagnosticSnapshotAsync(new TurnInlayDiagnosticCaptureOptions(HistoryLimit: 300));
                if (diagnostics.PresentationEvents.Any(entry => entry.Phase == "sync-applied")
                    && diagnostics.PresentationEvents.Any(entry => entry.Phase == "render-priority")
                    && diagnostics.PresentationEvents.Any(entry => entry.RowsApplied > 0 && entry.TailRenderFingerprintAfter is not null)
                    && diagnostics.TranscriptScrollEvents.Any(entry => entry.Phase == "layout-updated")
                    && diagnostics.TranscriptScrollEvents.Any(entry => entry.Phase is "follow-pass" or "scroll-to-bottom"))
                {
                    break;
                }
            }
            while (publicationWait.Elapsed < TimeSpan.FromSeconds(2));

            Assert.Contains(diagnostics.PresentationEvents, entry => entry.Phase == "sync-applied" && entry.ProjectedRowCount > 0 && entry.TailTextLength > 0);
            Assert.Contains(diagnostics.PresentationEvents, entry => entry.Phase == "render-priority" && entry.MillisecondsSincePresentationQueued is >= 0);
            Assert.Contains(diagnostics.PresentationEvents, entry => entry.RowsApplied > 0 && entry.RowsChanged >= 0 && entry.RowsNoOp >= 0 && entry.ApplyDurationMs >= 0);
            Assert.Contains(diagnostics.PresentationEvents, entry => entry.TailMessageId is not null && entry.TailRole is not null && entry.TailKind is not null && entry.TailTextLength > 0 && entry.TailRenderFingerprintAfter is not null);
            Assert.Contains(diagnostics.PresentationEvents, entry => entry.Phase == "render-priority" && entry.TailRealizedVisual == true && entry.TailBounds is { Height: > 0, Width: > 0 });
            Assert.Contains(diagnostics.TranscriptScrollEvents, entry => entry.Phase == "layout-updated" && entry.ProjectedRowCount > 0);
            Assert.Contains(diagnostics.TranscriptScrollEvents, entry => entry.Phase is "follow-pass" or "scroll-to-bottom");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CompactionHeavyTranscriptAppendsIncrementallyWithoutResettingExistingItems()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongTranscript(120, includeCompactionMarkers: true);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            await using var mount = MountControlForPresentation(control, fakeSession);
            var messages = ReadViewModelMessages(control);
            await WaitUntilAsync(() => messages.Count() == 120, TimeSpan.FromSeconds(2));
            Assert.Equal(120, messages.Count());

            var itemsSource = Assert.IsAssignableFrom<INotifyCollectionChanged>(messages);
            var collectionActions = new List<NotifyCollectionChangedAction>();
            itemsSource.CollectionChanged += (_, args) => collectionActions.Add(args.Action);

            var before = messages.ToArray();
            var firstBefore = before[0];

            fakeSession.AppendAssistantMessage("msg-compaction-tail", "compaction summary", includeCompactionMarker: true, isOverflow: true);
            await WaitUntilAsync(() => ReadViewModelMessages(control).Count() == 121, TimeSpan.FromSeconds(2));

            var after = messages.ToArray();

            Assert.Equal(121, after.Length);
            Assert.Same(firstBefore, after[0]);
            Assert.Contains(collectionActions, action => action == NotifyCollectionChangedAction.Add);
            Assert.DoesNotContain(NotifyCollectionChangedAction.Reset, collectionActions);
            Assert.True(ReadBoolProperty(after[^1], "HasCompactionMarkers"));

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "TranscriptScroll")]
    public async Task ExpandedCompactionRegionInsertAndRemovePreserveDisclosureViewportAnchor()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongTranscript(90);
            var descriptor = CreateCompactionRegionDescriptor("msg-archive-start", "marker-anchor", 18, 18, "msg-summary-anchor", "Anchor region");
            fakeSession.TranscriptBaseline = new TurnInlayTranscriptBaseline([descriptor]);
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsCompactionRecall = true };
            var archived = Enumerable.Range(0, 18)
                .Select(index => CreateTestMessage(
                    $"msg-archived-{index:D2}",
                    index % 2 == 0 ? TurnInlayMessageRole.User : TurnInlayMessageRole.Assistant,
                    [new TurnInlayTextMessagePart(CreateMultilineText($"Archived row {index:D2}", 3))]))
                .ToArray();
            fakeSession.CompactionRegionResult = new TurnInlayCompactionRegionBody(
                descriptor,
                TurnInlayCompactionRegionBodyStatus.Complete,
                archived);
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 760, Height = 500, Content = control };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(6);
            var scrollViewer = GetTranscriptScrollViewer(control);
            await UserScrollToAsync(control, scrollViewer, 0, settle: true);
            var toggle = Assert.Single(control.GetVisualDescendants().OfType<Button>(), button =>
                button.Name == "CompactionSummaryToggleButton" && IsEffectivelyVisible(button));
            var summary = toggle.CommandParameter!;
            var beforeY = toggle.TranslatePoint(default, scrollViewer)!.Value.Y;

            toggle.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => ReadProperty<IEnumerable<object>>(summary, "Messages").Count() == archived.Length, TimeSpan.FromSeconds(2));
            await WaitForLayoutAsync(5);
            var expandedToggle = Assert.Single(control.GetVisualDescendants().OfType<Button>(), button =>
                button.Name == "CompactionSummaryToggleButton" && IsEffectivelyVisible(button));
            var expandedY = expandedToggle.TranslatePoint(default, scrollViewer)!.Value.Y;
            Assert.InRange(Math.Abs(expandedY - beforeY), 0, 1);

            expandedToggle.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => !ReadProperty<bool>(summary, "IsExpanded"), TimeSpan.FromSeconds(2));
            await WaitForLayoutAsync(5);
            var collapsedToggle = Assert.Single(control.GetVisualDescendants().OfType<Button>(), button =>
                button.Name == "CompactionSummaryToggleButton" && IsEffectivelyVisible(button));
            var collapsedY = collapsedToggle.TranslatePoint(default, scrollViewer)!.Value.Y;
            Assert.InRange(Math.Abs(collapsedY - beforeY), 0, 1);

            await CloseWindowAndDrainAsync(window);
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "TranscriptScroll")]
    public async Task TranscriptSelectableTextPointerFocusDoesNotChangeOffBottomOffset()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongTranscriptWithMarkdownTail(90);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 680,
                Height = 480,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var scrollViewer = GetTranscriptScrollViewer(control);
            await WaitUntilAsync(() => IsAtScrollBottom(scrollViewer), TimeSpan.FromSeconds(2));
            await UserScrollToAsync(control, scrollViewer, ReadScrollState(scrollViewer).BottomY * 0.38, settle: true);

            var before = ReadScrollState(scrollViewer);
            Assert.False(IsAtScrollBottom(scrollViewer));
            var selectableCandidates = window.GetVisualDescendants()
                .OfType<SelectableTextBlock>()
                .Where(block => block.IsVisible
                    && block.Classes.Contains("transcriptSelectableHitArea")
                    && !string.IsNullOrWhiteSpace(ReadSelectableText(block)))
                .ToArray();
            var viewportCandidates = selectableCandidates
                .Where(block => IsWithinTranscriptViewport(block, scrollViewer))
                .ToArray();
            PublishHeadlessInputState();
            SelectableTextBlock? selectableText = null;
            var dragStart = default(Point);
            var dragEnd = default(Point);
            foreach (var block in viewportCandidates)
            {
                if (TryGetSelectableDragInput(window, block, out var hitOwner, out dragStart, out dragEnd))
                {
                    selectableText = hitOwner;
                    break;
                }
            }

            Assert.True(
                selectableText is not null,
                $"Expected a visible transcript selectable text hit target. Candidates={selectableCandidates.Length}, ViewportCandidates={viewportCandidates.Length}, Diagnostics={DescribeSelectableHitCandidates(window, viewportCandidates)}");

            window.MouseMove(dragStart, RawInputModifiers.None);
            await WaitForLayoutAsync(1);
            window.MouseDown(dragStart, MouseButton.Left, RawInputModifiers.LeftMouseButton);
            var bringIntoView = new RequestBringIntoViewEventArgs
            {
                RoutedEvent = Control.RequestBringIntoViewEvent,
                TargetObject = selectableText!,
                TargetRect = new Rect(selectableText!.Bounds.Size),
                Source = selectableText,
            };
            selectableText.RaiseEvent(bringIntoView);
            await WaitForLayoutAsync(1);
            window.MouseMove(dragEnd, RawInputModifiers.LeftMouseButton);
            await WaitForLayoutAsync(1);
            window.MouseUp(dragEnd, MouseButton.Left, RawInputModifiers.None);
            await WaitForLayoutAsync(2);

            var after = ReadScrollState(scrollViewer);
            Assert.True(bringIntoView.Handled, "Expected the real pointer press path to arm transcript selectable-text RequestBringIntoView suppression.");
            Assert.Contains(window.GetVisualDescendants().OfType<SelectableTextBlock>(), block => !string.IsNullOrWhiteSpace(block.SelectedText));
            Assert.InRange(Math.Abs(after.OffsetY - before.OffsetY), 0, 0.5);
            Assert.False(IsAtScrollBottom(scrollViewer));

            await CloseWindowAndDrainAsync(window);
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);

        static bool IsWithinTranscriptViewport(Control control, ScrollViewer scrollViewer)
        {
            if (control.Bounds.Width <= 0 || control.Bounds.Height <= 0)
            {
                return false;
            }

            var point = control.TranslatePoint(new Point(0, 0), scrollViewer);
            return point is { } topLeft
                && topLeft.Y >= 0
                && topLeft.Y + control.Bounds.Height <= scrollViewer.Viewport.Height;
        }

        static string DescribeSelectableHitCandidates(Window window, IReadOnlyList<SelectableTextBlock> candidates)
        {
            return string.Join("; ", candidates.Take(5).Select(block =>
            {
                var bounds = GetBoundsRelativeTo(block, window);
                var point = new Point(bounds.Left + Math.Min(Math.Max(1, bounds.Width - 1), 12), bounds.Top + Math.Min(Math.Max(1, bounds.Height - 1), ResolveLineHeight(block) / 2));
                var hit = window.InputHitTest(point);
                var owner = hit is Visual visual
                    ? visual as SelectableTextBlock ?? visual.GetVisualAncestors().OfType<SelectableTextBlock>().FirstOrDefault()
                    : null;
                var ownerBounds = owner is null ? "<none>" : GetBoundsRelativeTo(owner, window).ToString();
                var ownerClasses = owner is null ? "<none>" : string.Join(",", owner.Classes);
                var text = NormalizeNewlines(ReadSelectableText(block)) ?? string.Empty;
                return $"Text='{text[..Math.Min(text.Length, 24)]}', Bounds={bounds}, Hit={hit?.GetType().Name ?? "<null>"}, OwnerBounds={ownerBounds}, OwnerClasses={ownerClasses}";
            }));
        }

        static bool TryGetSelectableDragInput(Window window, SelectableTextBlock block, out SelectableTextBlock owner, out Point start, out Point end)
        {
            owner = null!;
            start = default;
            end = default;
            var text = ReadSelectableText(block);
            if (string.IsNullOrWhiteSpace(text) || block.Bounds.Width <= 0 || block.Bounds.Height <= 0)
            {
                return false;
            }

            var bounds = GetBoundsRelativeTo(block, window);
            var lineHeight = ResolveLineHeight(block);
            foreach (var yOffset in new[] { lineHeight / 2, lineHeight, lineHeight * 1.5, lineHeight * 2 })
            {
                var y = bounds.Top + Math.Min(Math.Max(1, bounds.Height - 1), yOffset);
                var hits = new List<(SelectableTextBlock Owner, Point Point)>();
                foreach (var xOffset in CreateHitScanOffsets(bounds.Width))
                {
                    var candidate = new Point(bounds.Left + xOffset, y);
                    if (TryGetSelectableHitOwner(window, candidate, out var hitOwner))
                    {
                        hits.Add((hitOwner, candidate));
                    }
                }

                for (var left = 0; left < hits.Count - 1; left++)
                {
                    for (var right = hits.Count - 1; right > left; right--)
                    {
                        if (ReferenceEquals(hits[left].Owner, hits[right].Owner)
                            && hits[right].Point.X - hits[left].Point.X >= 4)
                        {
                            owner = hits[left].Owner;
                            start = hits[left].Point;
                            end = hits[right].Point;
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        static bool TryGetSelectableHitOwner(Window window, Point point, out SelectableTextBlock owner)
        {
            owner = null!;
            if (window.InputHitTest(point) is not Visual hit)
            {
                return false;
            }

            owner = hit as SelectableTextBlock
                ?? hit.GetVisualAncestors().OfType<SelectableTextBlock>().FirstOrDefault()!;
            return owner is not null;
        }

        static IEnumerable<double> CreateHitScanOffsets(double width)
        {
            var right = Math.Max(1, width - 2);
            foreach (var x in new[] { 2d, 4d, 8d, 12d, 18d, 24d, 32d, 48d, 64d, 96d, 128d, 192d, right })
            {
                if (x < right)
                {
                    yield return x;
                }
            }

            yield return right;
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "TranscriptScroll")]
    public async Task TranscriptAutoFollowsOnlyWhileUserRemainsAtBottom()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongTranscript(80);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 900,
                Height = 480,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            Assert.NotNull(transcript);
            var scrollViewer = control.FindControl<ScrollViewer>("TranscriptScrollViewer");
            Assert.NotNull(scrollViewer);
            await WaitUntilAsync(() => IsAtScrollBottom(scrollViewer!), TimeSpan.FromSeconds(2));
            Assert.True(IsAtScrollBottom(scrollViewer!), $"Expected transcript to start at bottom. Offset={scrollViewer!.Offset.Y}, Extent={scrollViewer.Extent.Height}, Viewport={scrollViewer.Viewport.Height}");

            fakeSession.AppendAssistantMessage("msg-follow-tail", "new message at bottom");
            await WaitUntilAsync(() => IsAtScrollBottom(scrollViewer), TimeSpan.FromSeconds(2));

            Assert.True(IsAtScrollBottom(scrollViewer), $"Expected transcript to keep following while at bottom. Offset={scrollViewer.Offset.Y}, Extent={scrollViewer.Extent.Height}, Viewport={scrollViewer.Viewport.Height}");

            var extentBeforeTailGrowth = scrollViewer.Extent.Height;
            fakeSession.UpdateTailText(CreateMultilineText("streamed folder", 80));
            await WaitUntilAsync(() => scrollViewer.Extent.Height > extentBeforeTailGrowth && IsAtScrollBottom(scrollViewer), TimeSpan.FromSeconds(2));

            Assert.True(IsAtScrollBottom(scrollViewer), $"Expected transcript to stay locked to bottom while the tail message grew. Offset={scrollViewer.Offset.Y}, Extent={scrollViewer.Extent.Height}, Viewport={scrollViewer.Viewport.Height}");

            InvokeNonPublicHandler(control, "BeginTranscriptUserScrollInput");
            scrollViewer.Offset = new Vector(scrollViewer.Offset.X, 0);
            await WaitForLayoutAsync(2);
            InvokeNonPublicHandler(control, "EndTranscriptUserScrollInput");
            await WaitForLayoutAsync(4);
            fakeSession.AppendAssistantMessage("msg-no-follow-tail", "new message while reading above");
            await WaitForLayoutAsync(4);

            Assert.True(scrollViewer.Offset.Y < Math.Max(1, scrollViewer.Extent.Height - scrollViewer.Viewport.Height - 40));

            InvokeNonPublicHandler(control, "BeginTranscriptUserScrollInput");
            scrollViewer.Offset = new Vector(scrollViewer.Offset.X, Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height));
            await WaitForLayoutAsync(2);
            InvokeNonPublicHandler(control, "EndTranscriptUserScrollInput");
            await WaitUntilAsync(() => IsAtScrollBottom(scrollViewer), TimeSpan.FromSeconds(2));
            Assert.True(IsAtScrollBottom(scrollViewer), $"Expected direct return to the bottom to relock follow mode. Offset={scrollViewer.Offset.Y}, Extent={scrollViewer.Extent.Height}, Viewport={scrollViewer.Viewport.Height}");

            var extentBeforeRelockedAppend = scrollViewer.Extent.Height;
            fakeSession.AppendAssistantMessage("msg-relocked-tail", CreateMultilineText("folder after relock", 60));
            await WaitUntilAsync(() => scrollViewer.Extent.Height > extentBeforeRelockedAppend && IsAtScrollBottom(scrollViewer), TimeSpan.FromSeconds(2));

            Assert.True(IsAtScrollBottom(scrollViewer), $"Expected transcript to follow again after the operator returned to the bottom. Offset={scrollViewer.Offset.Y}, Extent={scrollViewer.Extent.Height}, Viewport={scrollViewer.Viewport.Height}");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "TranscriptScroll")]
    public async Task TaskProgressPanelLayoutChangesPreserveTranscriptScrollMode()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongTranscript(70);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 760,
                Height = 500,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var scrollViewer = GetTranscriptScrollViewer(control);
            await WaitUntilAsync(() => IsAtScrollBottom(scrollViewer), TimeSpan.FromSeconds(2));
            AssertAtBottom(ReadScrollState(scrollViewer));

            fakeSession.TodoItems = Enumerable.Range(0, 18)
                .Select(index => new TurnInlayTodoItem(
                    $"Todo row {index:D2}",
                    index == 2 ? TurnInlayTodoStatus.InProgress : index < 2 ? TurnInlayTodoStatus.Completed : TurnInlayTodoStatus.Pending,
                    TurnInlayTodoPriority.Medium))
                .ToArray();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsTaskProgress = true,
                TodoItems = fakeSession.TodoItems,
            };
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.Capabilities);
            await WaitForLayoutAsync(4);

            var panel = control.FindControl<Button>("TaskProgressPanel");
            Assert.NotNull(panel);
            Assert.True(panel!.IsVisible);
            AssertAtBottom(ReadScrollState(scrollViewer));

            panel.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);

            Assert.Equal("Read-only task progress, expanded", AutomationProperties.GetName(panel));
            AssertAtBottom(ReadScrollState(scrollViewer));

            fakeSession.TodoItems =
            [
                new TurnInlayTodoItem("Finished", TurnInlayTodoStatus.Completed, TurnInlayTodoPriority.Low),
                new TurnInlayTodoItem("Cancelled", TurnInlayTodoStatus.Cancelled, TurnInlayTodoPriority.Low),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with { TodoItems = fakeSession.TodoItems };
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.TaskProgress);
            await WaitForLayoutAsync(4);

            Assert.False(panel.IsVisible);
            AssertAtBottom(ReadScrollState(scrollViewer));

            await UserScrollToAsync(control, scrollViewer, ReadScrollState(scrollViewer).BottomY * 0.35, settle: true);
            var before = ReadScrollState(scrollViewer);
            var anchorBefore = GetCenterVisibleMessageAnchor(control, scrollViewer);
            Assert.NotNull(anchorBefore);

            fakeSession.TodoItems = Enumerable.Range(0, 16)
                .Select(index => new TurnInlayTodoItem($"Off-bottom todo {index:D2}", TurnInlayTodoStatus.Pending, TurnInlayTodoPriority.Medium))
                .ToArray();
            fakeSession.Capabilities = fakeSession.Capabilities with { TodoItems = fakeSession.TodoItems };
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.TaskProgress);
            await WaitForLayoutAsync(4);

            Assert.True(panel.IsVisible);
            AssertOffBottomCenterAnchorPreserved(control, scrollViewer, anchorBefore!.Value, before, 3);

            panel.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);
            AssertOffBottomCenterAnchorPreserved(control, scrollViewer, anchorBefore.Value, before, 3);

            fakeSession.TodoItems =
            [
                new TurnInlayTodoItem("Finished again", TurnInlayTodoStatus.Completed, TurnInlayTodoPriority.Low),
                new TurnInlayTodoItem("Cancelled again", TurnInlayTodoStatus.Cancelled, TurnInlayTodoPriority.Low),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with { TodoItems = fakeSession.TodoItems };
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.TaskProgress);
            await WaitForLayoutAsync(4);
            AssertOffBottomCenterAnchorPreserved(control, scrollViewer, anchorBefore.Value, before, 3);

            await CloseWindowAndDrainAsync(window);
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "TranscriptScroll")]
    public async Task TranscriptAutoFollowSurvivesBurstyTailResizeUpdates()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongTranscript(80);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 620,
                Height = 500,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            Assert.NotNull(transcript);
            var scrollViewer = control.FindControl<ScrollViewer>("TranscriptScrollViewer");
            Assert.NotNull(scrollViewer);
            await WaitUntilAsync(() => IsAtScrollBottom(scrollViewer!), TimeSpan.FromSeconds(2));
            Assert.True(IsAtScrollBottom(scrollViewer!), $"Expected transcript to start at bottom. Offset={scrollViewer!.Offset.Y}, Extent={scrollViewer.Extent.Height}, Viewport={scrollViewer.Viewport.Height}");

            fakeSession.AppendAssistantMessage("msg-burst-resize-tail", "streaming tail seed");
            await WaitUntilAsync(() => IsAtScrollBottom(scrollViewer), TimeSpan.FromSeconds(2));
            fakeSession.UpdateTailText(CreateMultilineText("burst tail", 18));
            await WaitForLayoutAsync(1);
            fakeSession.UpdateTailText(CreateMultilineText("burst tail", 7));
            await WaitForLayoutAsync(1);
            fakeSession.UpdateTailText(CreateMultilineText("burst tail", 96));
            await WaitForLayoutAsync(1);
            fakeSession.UpdateTailText(CreateMultilineText("burst tail", 42));
            await WaitForLayoutAsync(1);
            fakeSession.UpdateTailText(CreateMultilineText("burst tail", 120));
            await WaitUntilAsync(() => IsAtScrollBottom(scrollViewer), TimeSpan.FromSeconds(2));

            Assert.True(IsAtScrollBottom(scrollViewer), $"Expected transcript to stay bottom-locked through bursty tail resizing. Offset={scrollViewer.Offset.Y}, Extent={scrollViewer.Extent.Height}, Viewport={scrollViewer.Viewport.Height}");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "TranscriptScroll")]
    public async Task TranscriptAutoFollowCorrectsNonUserOffsetDrift()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongTranscript(80);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 620,
                Height = 500,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            Assert.NotNull(transcript);
            var scrollViewer = control.FindControl<ScrollViewer>("TranscriptScrollViewer");
            Assert.NotNull(scrollViewer);
            await WaitUntilAsync(() => IsAtScrollBottom(scrollViewer!), TimeSpan.FromSeconds(2));
            Assert.True(IsAtScrollBottom(scrollViewer!), $"Expected transcript to start at bottom. Offset={scrollViewer!.Offset.Y}, Extent={scrollViewer.Extent.Height}, Viewport={scrollViewer.Viewport.Height}");

            scrollViewer.Offset = new Vector(scrollViewer.Offset.X, 0);
            await WaitUntilAsync(() => IsAtScrollBottom(scrollViewer), TimeSpan.FromSeconds(2));

            Assert.True(IsAtScrollBottom(scrollViewer), $"Expected non-user offset drift to be forced back to bottom. Offset={scrollViewer.Offset.Y}, Extent={scrollViewer.Extent.Height}, Viewport={scrollViewer.Viewport.Height}");

            var extentBeforeTailGrowth = scrollViewer.Extent.Height;
            fakeSession.UpdateTailText(CreateMultilineText("drift corrected tail", 120));
            await WaitUntilAsync(() => scrollViewer.Extent.Height > extentBeforeTailGrowth && IsAtScrollBottom(scrollViewer), TimeSpan.FromSeconds(2));

            Assert.True(IsAtScrollBottom(scrollViewer), $"Expected bottom follow to remain locked after non-user drift. Offset={scrollViewer.Offset.Y}, Extent={scrollViewer.Extent.Height}, Viewport={scrollViewer.Viewport.Height}");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "TranscriptScroll")]
    public async Task TranscriptAutoFollowsTailGrowthFromNoScrollbarToScrollable()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongTranscript(1);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 640,
                Height = 700,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(6);

            var scrollViewer = GetTranscriptScrollViewer(control);
            var initial = ReadScrollState(scrollViewer);
            Assert.True(initial.BottomY <= 1, $"Expected initial transcript to fit without a scrollbar. Offset={initial.OffsetY}, Extent={initial.ExtentHeight}, Viewport={initial.ViewportHeight}");

            fakeSession.UpdateTailText(CreateMultilineText("threshold tail growth", 140));
            await WaitUntilAsync(
                () =>
                {
                    var current = ReadScrollState(scrollViewer);
                    return current.BottomY > 16 && IsAtScrollBottom(scrollViewer);
                },
                TimeSpan.FromSeconds(2));

            AssertAtBottom(ReadScrollState(scrollViewer));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "TranscriptScroll")]
    public async Task TranscriptAutoFollowsCompactionSummaryTailGrowthFromNoScrollbarToScrollable()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var messages = new[]
            {
                new TurnInlayMessage("msg-start", TurnInlayMessageRole.User, now.AddMinutes(-6), [new TurnInlayTextMessagePart("Start compacted work")], new TurnInlayMessageMetadata(null, null), Array.Empty<TurnInlayDiagnosticItem>(), TurnInlayMessageActionAvailability.None),
                new TurnInlayMessage("msg-pre", TurnInlayMessageRole.Assistant, now.AddMinutes(-5), [new TurnInlayToolMessagePart("call-pre", "bash", TurnInlayToolStatus.Completed, "pre tool", "pre tool output", null)], new TurnInlayMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "tool-calls" }, Array.Empty<TurnInlayDiagnosticItem>(), TurnInlayMessageActionAvailability.None),
                new TurnInlayMessage("msg-compact", TurnInlayMessageRole.User, now.AddMinutes(-4), [new TurnInlayCompactionMessagePart(true, false) { MarkerId = "marker-1", TailStartMessageId = "tail-1" }], new TurnInlayMessageMetadata(null, null), Array.Empty<TurnInlayDiagnosticItem>(), TurnInlayMessageActionAvailability.None),
                new TurnInlayMessage("msg-summary", TurnInlayMessageRole.Assistant, now.AddMinutes(-3), [new TurnInlayTextMessagePart("Summary preview with compacted details")], new TurnInlayMessageMetadata(null, null) { ParentMessageId = "msg-compact", IsSummaryMessage = true }, Array.Empty<TurnInlayDiagnosticItem>(), TurnInlayMessageActionAvailability.Copy),
            };
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Running, "Waiting for final response");
            fakeSession.Messages = [messages[^1]];
            fakeSession.TranscriptBaseline = new TurnInlayTranscriptBaseline(
                [CreateCompactionRegionDescriptor("msg-start", "marker-1", 2, 2, "msg-summary", "Summary preview")]);
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsCompactionMarkers = true,
                SupportsMessageActions = true,
            };
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 680,
                Height = 720,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitUntilAsync(
                () => ReadViewModelMessages(control).Any(message => ReadProperty<string>(message, "Id").StartsWith("turninlay-compacted:", StringComparison.Ordinal)),
                TimeSpan.FromSeconds(2));
            await WaitForLayoutAsync(6);

            var scrollViewer = GetTranscriptScrollViewer(control);
            var projectedMessages = ReadViewModelMessages(control).ToArray();
            var compactionRow = Assert.Single(projectedMessages.Where(message => ReadProperty<string>(message, "Id").StartsWith("turninlay-compacted:", StringComparison.Ordinal)));
            Assert.Equal("CompactionSummary", ReadEnumName(Assert.Single(ReadTranscriptBlocks(compactionRow)), "Kind"));
            var liveSummaryTail = projectedMessages[^1];
            Assert.Equal("msg-summary", ReadProperty<string>(liveSummaryTail, "Id"));
            Assert.True(ReadProperty<bool>(liveSummaryTail, "IsSummaryMessage"));

            var initial = ReadScrollState(scrollViewer);
            Assert.True(initial.BottomY <= 1, $"Expected initial compacted transcript to fit without a scrollbar. Offset={initial.OffsetY}, Extent={initial.ExtentHeight}, Viewport={initial.ViewportHeight}");

            var grownSummary = CreateMultilineText("compacted summary growth", 140);
            fakeSession.UpdateTailText(grownSummary);
            await WaitUntilAsync(
                () =>
                {
                    var current = ReadScrollState(scrollViewer);
                    return current.BottomY > 16 && IsAtScrollBottom(scrollViewer);
                },
                TimeSpan.FromSeconds(2));

            AssertAtBottom(ReadScrollState(scrollViewer));
            Assert.Equal(grownSummary, ReadFirstStringSegment(ReadViewModelMessages(control).Last(), "TextSegments"));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "TranscriptScroll")]
    public async Task TranscriptAutoFollowsWhenTailCodeBlockExpandsAfterLayout()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongTranscriptWithMarkdownTail(80);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 520,
                Height = 520,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            Assert.NotNull(transcript);
            var scrollViewer = control.FindControl<ScrollViewer>("TranscriptScrollViewer");
            Assert.NotNull(scrollViewer);
            await WaitUntilAsync(() => IsAtScrollBottom(scrollViewer!), TimeSpan.FromSeconds(2));
            Assert.True(IsAtScrollBottom(scrollViewer!), $"Expected transcript to start at bottom. Offset={scrollViewer!.Offset.Y}, Extent={scrollViewer.Extent.Height}, Viewport={scrollViewer.Viewport.Height}");

            var extentBeforeCodeBlock = scrollViewer.Extent.Height;
            var code = string.Join("\n", Enumerable.Range(0, 80).Select(index => $"yolol {index:D2}"));
            fakeSession.UpdateTailMarkdownText($"""
Folders in the parent directory

```text
{code}
```
""");
            await WaitUntilAsync(() => scrollViewer.Extent.Height > extentBeforeCodeBlock && IsAtScrollBottom(scrollViewer), TimeSpan.FromSeconds(2));

            Assert.True(IsAtScrollBottom(scrollViewer), $"Expected transcript to follow expanded tail code block. Offset={scrollViewer.Offset.Y}, Extent={scrollViewer.Extent.Height}, Viewport={scrollViewer.Viewport.Height}");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "TranscriptScroll")]
    public async Task TranscriptUserScrollNearBottomDoesNotSnapBackUntilActualBottom()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongTranscript(120);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 620,
                Height = 500,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            Assert.NotNull(transcript);
            var scrollViewer = control.FindControl<ScrollViewer>("TranscriptScrollViewer");
            Assert.NotNull(scrollViewer);
            await WaitUntilAsync(() => IsAtScrollBottom(scrollViewer!), TimeSpan.FromSeconds(2));
            Assert.True(IsAtScrollBottom(scrollViewer!), $"Expected transcript to start at bottom. Offset={scrollViewer!.Offset.Y}, Extent={scrollViewer.Extent.Height}, Viewport={scrollViewer.Viewport.Height}");

            InvokeNonPublicHandler(control, "BeginTranscriptUserScrollInput");
            scrollViewer.Offset = new Vector(scrollViewer.Offset.X, 0);
            await WaitForLayoutAsync(2);
            InvokeNonPublicHandler(control, "EndTranscriptUserScrollInput");
            await WaitForLayoutAsync(4);

            var nearBottom = Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height - 200);
            Assert.True(nearBottom > 0, "The long transcript should have enough scrollable height for a near-bottom position.");

            InvokeNonPublicHandler(control, "BeginTranscriptUserScrollInput");
            scrollViewer.Offset = new Vector(scrollViewer.Offset.X, nearBottom);
            await WaitForLayoutAsync(2);
            InvokeNonPublicHandler(control, "EndTranscriptUserScrollInput");
            await WaitForLayoutAsync(4);

            Assert.False(IsAtScrollBottom(scrollViewer), $"Expected near-bottom user scrolling to remain operator-controlled instead of snapping to bottom. Offset={scrollViewer.Offset.Y}, Extent={scrollViewer.Extent.Height}, Viewport={scrollViewer.Viewport.Height}");

            fakeSession.AppendAssistantMessage("msg-near-bottom-no-follow", CreateMultilineText("tail while near bottom", 40));
            await WaitForLayoutAsync(6);

            Assert.False(IsAtScrollBottom(scrollViewer), $"Expected new output not to relock until the operator reaches the actual bottom. Offset={scrollViewer.Offset.Y}, Extent={scrollViewer.Extent.Height}, Viewport={scrollViewer.Viewport.Height}");

            InvokeNonPublicHandler(control, "BeginTranscriptUserScrollInput");
            scrollViewer.Offset = new Vector(scrollViewer.Offset.X, Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height));
            await WaitForLayoutAsync(2);
            InvokeNonPublicHandler(control, "EndTranscriptUserScrollInput");
            await WaitUntilAsync(() => IsAtScrollBottom(scrollViewer), TimeSpan.FromSeconds(2));

            Assert.True(IsAtScrollBottom(scrollViewer), $"Expected exact bottom return to relock follow mode. Offset={scrollViewer.Offset.Y}, Extent={scrollViewer.Extent.Height}, Viewport={scrollViewer.Viewport.Height}");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "TranscriptScroll")]
    public async Task ReasoningTraceExpansionPausesTranscriptAutoFollow()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongTranscriptWithReasoningTail(80);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 620,
                Height = 500,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var scrollViewer = GetTranscriptScrollViewer(control);
            await WaitUntilAsync(() => IsAtScrollBottom(scrollViewer), TimeSpan.FromSeconds(2));
            Assert.True(IsAtScrollBottom(scrollViewer), $"Expected transcript to start at bottom. Offset={scrollViewer.Offset.Y}, Extent={scrollViewer.Extent.Height}, Viewport={scrollViewer.Viewport.Height}");

            var reasoningButton = window.GetVisualDescendants()
                .OfType<Button>()
                .FirstOrDefault(button => button.Name == "ReasoningDetailToggleButton");
            Assert.NotNull(reasoningButton);
            var reasoning = ReadViewModelMessages(control)
                .SelectMany(ReadTranscriptBlocks)
                .Where(block => IsTranscriptBlockKind(block, "Reasoning"))
                .Select(block => ReadProperty<object>(block, "Reasoning"))
                .Single();
            Assert.False(ReadProperty<bool>(reasoning, "IsExpanded"));
            var offsetBeforeExpansion = scrollViewer.Offset.Y;
            var extentBeforeExpansion = scrollViewer.Extent.Height;

            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = reasoning }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForTranscriptAsync(control);

            Assert.True(ReadProperty<bool>(reasoning, "IsExpanded"));
            fakeSession.AppendAssistantMessage("msg-after-reasoning-inspection", CreateMultilineText("new output while reasoning is open", 30));
            await WaitForTranscriptAsync(control);

            Assert.False(IsAtScrollBottom(scrollViewer), $"Expected reasoning inspection to pause bottom-follow instead of snapping to later output. BeforeOffset={offsetBeforeExpansion}, BeforeExtent={extentBeforeExpansion}, Offset={scrollViewer.Offset.Y}, Extent={scrollViewer.Extent.Height}, Viewport={scrollViewer.Viewport.Height}");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "TranscriptScroll")]
    public async Task TranscriptBottomLockedResizeTracksRecalculatedBottom()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateVariableHeightTranscript(160);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 760,
                Height = 520,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(8);

            var scrollViewer = GetTranscriptScrollViewer(control);
            AssertAtBottom(ReadScrollState(scrollViewer));
            var before = ReadScrollState(scrollViewer);

            window.Width = 480;
            window.Height = 420;
            await WaitUntilAsync(
                () =>
                {
                    var current = ReadScrollState(scrollViewer);
                    return (Math.Abs(current.ExtentHeight - before.ExtentHeight) > 1 || Math.Abs(current.ViewportHeight - before.ViewportHeight) > 1)
                        && IsAtScrollBottom(scrollViewer);
                },
                TimeSpan.FromSeconds(2));

            var narrowed = ReadScrollState(scrollViewer);
            Assert.True(Math.Abs(narrowed.ExtentHeight - before.ExtentHeight) > 1 || Math.Abs(narrowed.ViewportHeight - before.ViewportHeight) > 1);
            AssertAtBottom(narrowed);

            window.Width = 900;
            window.Height = 620;
            await WaitUntilAsync(() => IsAtScrollBottom(scrollViewer), TimeSpan.FromSeconds(2));

            AssertAtBottom(ReadScrollState(scrollViewer));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "TranscriptScroll")]
    public async Task TranscriptOffBottomAppendAndTailResizePreserveOperatorAnchor()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateVariableHeightTranscript(180);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 720,
                Height = 480,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForInitialTranscriptFollowAsync();

            var scrollViewer = GetTranscriptScrollViewer(control);
            InvokeNonPublicHandler(control, "BeginTranscriptUserScrollInput");
            scrollViewer.Offset = new Vector(scrollViewer.Offset.X, ReadScrollState(scrollViewer).BottomY * 0.35);
            await WaitForLayoutAsync(2);
            InvokeNonPublicHandler(control, "EndTranscriptUserScrollInput");
            await WaitForLayoutAsync(6);

            var before = ReadScrollState(scrollViewer);
            var anchorBefore = GetFirstVisibleMessageAnchor(control, scrollViewer);
            Assert.NotNull(anchorBefore);

            fakeSession.AppendAssistantMessage("msg-stability-tail", CreateMultilineText("tail below viewport", 120));
            await WaitForLayoutAsync(6);
            fakeSession.UpdateTailText(CreateMultilineText("tail below viewport resized", 30));
            await WaitForLayoutAsync(6);

            var after = ReadScrollState(scrollViewer);
            var anchorAfter = GetFirstVisibleMessageAnchor(control, scrollViewer);
            Assert.NotNull(anchorAfter);
            Assert.Equal(anchorBefore!.Value.MessageId, anchorAfter!.Value.MessageId);
            Assert.InRange(Math.Abs(anchorAfter.Value.Y - anchorBefore.Value.Y), 0, 12);
            Assert.InRange(Math.Abs(after.OffsetY - before.OffsetY), 0, 16);
            Assert.False(IsAtScrollBottom(scrollViewer));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "TranscriptScroll")]
    public async Task TranscriptOffBottomResizePreservesVisibleMessageAnchor()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateVariableHeightTranscript(180);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 820,
                Height = 520,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForInitialTranscriptFollowAsync();

            var scrollViewer = GetTranscriptScrollViewer(control);
            InvokeNonPublicHandler(control, "BeginTranscriptUserScrollInput");
            scrollViewer.Offset = new Vector(scrollViewer.Offset.X, ReadScrollState(scrollViewer).BottomY * 0.35);
            await WaitForLayoutAsync(2);
            InvokeNonPublicHandler(control, "EndTranscriptUserScrollInput");
            await WaitForLayoutAsync(6);

            var anchorBefore = GetCenterVisibleMessageAnchor(control, scrollViewer);
            Assert.NotNull(anchorBefore);

            window.Width = 520;
            window.Height = 430;
            await WaitForLayoutAsync(8);

            var anchorAfter = GetCenterVisibleMessageAnchor(control, scrollViewer);
            Assert.NotNull(anchorAfter);
            Assert.True(AreSameOrAdjacentVariableMessageIds(anchorBefore!.Value.MessageId, anchorAfter!.Value.MessageId), $"Expected resize to keep the same or adjacent center anchor. Before={anchorBefore.Value.MessageId}, After={anchorAfter.Value.MessageId}");
            Assert.False(IsAtScrollBottom(scrollViewer));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "TranscriptScroll")]
    public async Task HugeMixedTranscriptSlowUserScrollTopToBottomStaysMonotonicAndRelocksOnlyAtBottom()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateHugeMixedVariableTranscript(HugeMixedTranscriptMessageCount);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 760,
                Height = 520,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(8);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            Assert.NotNull(transcript);
            Assert.Equal(HugeMixedTranscriptMessageCount, ((IEnumerable<object>)transcript!.ItemsSource!).Count());

            var scrollViewer = GetTranscriptScrollViewer(control);
            AssertAtBottom(ReadScrollState(scrollViewer));

            var panel = transcript.GetVisualDescendants().OfType<StackPanel>().FirstOrDefault();
            Assert.NotNull(panel);

            await UserScrollToAsync(control, scrollViewer, 0, settle: true);
            Assert.False(IsAtScrollBottom(scrollViewer));

            var states = new List<ScrollState> { ReadScrollState(scrollViewer) };
            for (var step = 1; step <= HugeMixedTranscriptScrollStepCount; step++)
            {
                var bottom = Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height);
                var target = bottom * step / HugeMixedTranscriptScrollStepCount;
                await UserScrollToAsync(control, scrollViewer, target, settle: false);
                var state = ReadScrollState(scrollViewer);
                states.Add(state);

                if (step < HugeMixedTranscriptScrollStepCount)
                {
                    Assert.True(state.DistanceFromBottom > 8, $"Expected slow user scroll step {step} not to snap to bottom. Offset={state.OffsetY}, Bottom={state.BottomY}");
                }
            }

            await UserScrollToAsync(control, scrollViewer, Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height), settle: true);
            states.Add(ReadScrollState(scrollViewer));

            for (var index = 1; index < states.Count; index++)
            {
                Assert.True(states[index].OffsetY + 2 >= states[index - 1].OffsetY, $"Expected monotonic slow scrolling at state {index}. Previous={states[index - 1].OffsetY}, Current={states[index].OffsetY}");
            }

            AssertAtBottom(states[^1]);

            fakeSession.AppendAssistantMessage("msg-huge-relocked-tail", "tail after relock");
            await WaitForLayoutAsync(8);
            AssertAtBottom(ReadScrollState(scrollViewer));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "TranscriptScroll")]
    public async Task HugeMixedTranscriptOffBottomAppendAndStreamingTailResizePreserveOperatorAnchor()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateHugeMixedVariableTranscript(HugeMixedTranscriptMessageCount);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 780,
                Height = 520,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(8);

            var scrollViewer = GetTranscriptScrollViewer(control);
            await UserScrollToAsync(control, scrollViewer, ReadScrollState(scrollViewer).BottomY * 0.42, settle: true);

            var before = ReadScrollState(scrollViewer);
            var anchorBefore = GetFirstVisibleMessageAnchor(control, scrollViewer);
            Assert.NotNull(anchorBefore);

            fakeSession.AppendAssistantMessage("msg-huge-stability-tail", CreateMultilineText("tail below viewport", 180));
            await WaitForLayoutAsync(8);
            AssertOffBottomAnchorPreserved(control, scrollViewer, anchorBefore!.Value, before, 20);

            var markdownCode = string.Join("\n", Enumerable.Range(0, 140).Select(index => $"code line {index:D3}"));
            fakeSession.UpdateTailText(CreateMultilineText("tail resized taller", 40));
            await WaitForLayoutAsync(5);
            AssertOffBottomAnchorPreserved(control, scrollViewer, anchorBefore.Value, before, 20);

            fakeSession.UpdateTailMarkdownText($"""
## Resized Tail

```text
{markdownCode}
```
""");
            await WaitForLayoutAsync(8);
            AssertOffBottomAnchorPreserved(control, scrollViewer, anchorBefore.Value, before, 20);

            fakeSession.UpdateTailText(CreateMultilineText("tail resized short", 8));
            await WaitForLayoutAsync(5);
            AssertOffBottomAnchorPreserved(control, scrollViewer, anchorBefore.Value, before, 20);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "TranscriptScroll")]
    public async Task HugeMixedTranscriptBottomLockedAppendAndStreamingTailResizeTrackBottom()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateHugeMixedVariableTranscript(HugeMixedTranscriptMessageCount);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 760,
                Height = 520,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(8);

            var scrollViewer = GetTranscriptScrollViewer(control);
            AssertAtBottom(ReadScrollState(scrollViewer));

            fakeSession.AppendAssistantMessage("msg-huge-bottom-tail", "bottom tail seed");
            await WaitForLayoutAsync(5);
            AssertAtBottom(ReadScrollState(scrollViewer));

            fakeSession.UpdateTailText(CreateMultilineText("bottom tail grows", 90));
            await WaitForLayoutAsync(8);
            AssertAtBottom(ReadScrollState(scrollViewer));

            fakeSession.UpdateTailText(CreateMultilineText("bottom tail shrinks", 7));
            await WaitForLayoutAsync(5);
            AssertAtBottom(ReadScrollState(scrollViewer));

            fakeSession.UpdateTailMarkdownText($"""
Bottom code block

```text
{CreateMultilineText("bottom code", 120)}
```
""");
            await WaitForLayoutAsync(8);
            AssertAtBottom(ReadScrollState(scrollViewer));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "TranscriptScroll")]
    public async Task HugeMixedTranscriptHostResizePreservesCorrectScrollMode()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateHugeMixedVariableTranscript(HugeMixedTranscriptMessageCount);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 900,
                Height = 640,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(8);

            var scrollViewer = GetTranscriptScrollViewer(control);
            AssertAtBottom(ReadScrollState(scrollViewer));

            window.Width = 520;
            window.Height = 430;
            await WaitForLayoutAsync(10);
            AssertAtBottom(ReadScrollState(scrollViewer));

            await UserScrollToAsync(control, scrollViewer, ReadScrollState(scrollViewer).BottomY * 0.36, settle: true);
            var before = ReadScrollState(scrollViewer);
            var anchorBefore = GetCenterVisibleMessageAnchor(control, scrollViewer);
            Assert.NotNull(anchorBefore);

            window.Width = 860;
            window.Height = 560;
            await WaitForLayoutAsync(10);

            var after = ReadScrollState(scrollViewer);
            var anchorAfter = GetCenterVisibleMessageAnchor(control, scrollViewer);
            Assert.NotNull(anchorAfter);
            Assert.True(AreWithinHugeMessageIds(anchorBefore!.Value.MessageId, anchorAfter!.Value.MessageId, tolerance: 3), $"Expected resize to keep the center anchor within the bounded row drift caused by host width/height reflow. Before={anchorBefore.Value.MessageId}, After={anchorAfter.Value.MessageId}");
            Assert.False(IsAtScrollBottom(scrollViewer));
            Assert.True(Math.Abs(after.ExtentHeight - before.ExtentHeight) > 1 || Math.Abs(after.ViewportHeight - before.ViewportHeight) > 1);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }
}
