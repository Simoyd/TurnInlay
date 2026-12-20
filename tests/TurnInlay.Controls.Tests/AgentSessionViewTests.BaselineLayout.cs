using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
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
    [Fact]
    public async Task ControlRendersBaselineTranscriptApprovalAndToolState()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateBaseline();
            var control = new AgentSessionView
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
            FlyoutBase.ShowAttachedFlyout(control.FindControl<Button>("SessionMenuButton")!);
            await WaitForLayoutAsync(2);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            var approvalCard = control.FindControl<Border>("ApprovalCard");
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var toolItems = control.FindControl<ItemsControl>("ToolActivityItems");
            var status = control.FindControl<TextBlock>("StatusTextBlock");

            Assert.NotNull(transcript);
            Assert.NotNull(approvalCard);
            Assert.NotNull(composer);
            Assert.NotNull(toolItems);
            Assert.NotNull(status);
            Assert.NotNull(transcript!.ItemsSource);
            Assert.Equal(2, ((IEnumerable<object>)transcript.ItemsSource!).Count());
            Assert.True(approvalCard!.IsVisible);
            Assert.False(composer!.IsVisible);
            Assert.NotNull(toolItems!.ItemsSource);
            Assert.Single((IEnumerable<object>)toolItems.ItemsSource!);
            Assert.True(toolItems.IsVisible);
            var toolChip = ((IEnumerable<object>)toolItems.ItemsSource!).Single();
            Assert.Equal("bash", ReadProperty<string>(toolChip, "ToolName"));
            Assert.Equal("Running", ReadProperty<string>(toolChip, "StatusText"));
            Assert.Equal("Waiting for approval", status!.Text);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    public async Task ControlShowsThinRichSurfacesAndRespectsToggles()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var control = new AgentSessionView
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
            await WaitForLayoutAsync(3);

            var runTargetButton = control.FindControl<Button>("RunTargetButton");
            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            var contextSize = control.FindControl<TextBlock>("ContextSizeTextBlock");

            Assert.NotNull(runTargetButton);
            Assert.NotNull(transcript);
            Assert.NotNull(contextSize);
            Assert.True(runTargetButton!.IsVisible);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text == "OpenAI · GPT 5.4 Mini Fast · balanced");
            Assert.Equal("4.1K (1%)", contextSize!.Text);
            var richMessage = ((IEnumerable<object>)transcript!.ItemsSource!).Single();
            Assert.True(ReadBoolProperty(richMessage, "HasReasoning"));
            Assert.True(ReadBoolProperty(richMessage, "HasCompactionMarkers"));
            Assert.True(ReadBoolProperty(richMessage, "HasDiagnostics"));
            Assert.True(ReadBoolProperty(richMessage, "CanCopy"));

            control.FeatureToggles = new TurnInlayFeatureToggles
            {
                ShowModelPicker = false,
                ShowVariantPicker = false,
                ShowReasoning = false,
                ShowCompactionMarkers = false,
                ShowDiagnostics = false,
                ShowMessageActions = false,
            };

            await WaitForTranscriptAsync(control);

            Assert.False(runTargetButton.IsVisible);
            richMessage = ((IEnumerable<object>)transcript.ItemsSource!).Single();
            Assert.False(ReadBoolProperty(richMessage, "HasReasoning"));
            Assert.False(ReadBoolProperty(richMessage, "HasCompactionMarkers"));
            Assert.False(ReadBoolProperty(richMessage, "HasDiagnostics"));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Copy message");
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => button.IsVisible && button.Name == "DiagnosticsFooterButton");

            await CloseWindowAndDrainAsync(window);
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerUsesSingleInputSurfaceWithoutVisibleHelperText()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var control = new AgentSessionView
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
            await WaitForLayoutAsync(2);

            var composerRoot = control.FindControl<StackPanel>("ComposerRoot");
            var inputSurface = control.FindControl<Border>("ComposerInputSurface");
            var actionRow = control.FindControl<Grid>("ComposerActionRow");
            var titleRow = control.FindControl<Grid>("ToolbarTitleRow");
            var contextSize = control.FindControl<TextBlock>("ContextSizeTextBlock");

            Assert.NotNull(composerRoot);
            Assert.NotNull(inputSurface);
            Assert.NotNull(actionRow);
            Assert.NotNull(titleRow);
            Assert.NotNull(contextSize);
            Assert.Null(control.FindControl<Control>("FooterPresenter"));
            Assert.Null(control.FindControl<Grid>("ComposerHelperRow"));
            Assert.Contains(inputSurface!, composerRoot!.Children);
            Assert.Contains(contextSize!, titleRow!.Children);
            Assert.Empty(inputSurface.GetVisualAncestors().TakeWhile(ancestor => !ReferenceEquals(ancestor, composerRoot)).OfType<Border>());
            Assert.DoesNotContain(contextSize.GetVisualAncestors(), ancestor => ReferenceEquals(ancestor, inputSurface));
            Assert.DoesNotContain(
                window.GetVisualDescendants().OfType<TextBlock>(),
                block => block.IsVisible && string.Equals(block.Text, "Enter sends. Shift+Enter/Ctrl+Enter adds a line. Use / commands, @ mentions, and ! shell.", StringComparison.Ordinal));

            var inputBounds = GetBoundsRelativeTo(inputSurface, control);
            var actionBounds = GetBoundsRelativeTo(actionRow!, control);
            var contextBounds = GetBoundsRelativeTo(contextSize, control);
            Assert.True(contextBounds.Bottom <= inputBounds.Top, "The context size readout should live in the header, above the composer input surface.");
            Assert.True(actionBounds.Top >= inputBounds.Top);
            Assert.Equal(1, Grid.GetColumn(contextSize));
            Assert.Equal("4.1K (1%)", contextSize!.Text);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptDiagnosticsUseRailHoverPopup()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var control = new AgentSessionView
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
            await WaitForLayoutAsync(2);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            Assert.NotNull(transcript);
            var message = Assert.Single((IEnumerable<object>)transcript!.ItemsSource!);
            var diagnosticsRail = window.GetVisualDescendants()
                .OfType<Grid>()
                .SingleOrDefault(grid => grid.IsVisible && grid.Name == "TranscriptMessageBracket" && ReferenceEquals(grid.DataContext, message));

            Assert.NotNull(diagnosticsRail);
            Assert.Equal("Message debug details rail", AutomationProperties.GetName(diagnosticsRail!));
            Assert.True(diagnosticsRail!.Focusable);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => button.IsVisible && button.Name == "DiagnosticsFooterButton");
            Assert.DoesNotContain(
                window.GetVisualDescendants().OfType<TextBlock>(),
                block => block.IsVisible && string.Equals(block.Text, "Debug 1", StringComparison.Ordinal));
            Assert.DoesNotContain(
                window.GetVisualDescendants().OfType<TextBlock>(),
                block => block.IsVisible && string.Equals(block.Text, "Tokens Total", StringComparison.Ordinal));
            Assert.DoesNotContain(
                window.GetVisualDescendants().OfType<TextBlock>(),
                block => block.IsVisible && string.Equals(block.Text, "Timestamp", StringComparison.Ordinal));

            var diagnosticsPopup = Assert.Single(window.GetVisualDescendants()
                .OfType<Popup>()
                .Where(popup => popup.Name == "DiagnosticsRailPopup"));
            Assert.Equal(PlacementMode.RightEdgeAlignedTop, diagnosticsPopup.Placement);
            Assert.Equal(8, diagnosticsPopup.HorizontalOffset);
            Assert.False(diagnosticsPopup.IsLightDismissEnabled);
            Assert.False(diagnosticsPopup.ShouldUseOverlayLayer);
            Assert.True(diagnosticsPopup.OverlayDismissEventPassThrough);
            Assert.False(diagnosticsPopup.IsHitTestVisible);
            Assert.Same(diagnosticsRail, diagnosticsPopup.PlacementTarget);
            Assert.Same(diagnosticsRail, diagnosticsPopup.OverlayInputPassThroughElement);
            Assert.Null(ToolTip.GetTip(diagnosticsRail));
            Assert.False(diagnosticsPopup.IsOpen);

            InvokeNonPublicHandler(control, "OnDiagnosticsDisclosureOpenRequested", diagnosticsRail, new Avalonia.Interactivity.RoutedEventArgs(InputElement.PointerEnteredEvent));
            await WaitForLayoutAsync(2);

            Assert.Null(FlyoutBase.GetAttachedFlyout(diagnosticsRail));
            Assert.True(diagnosticsPopup.IsOpen);
            Assert.True(ReadBoolProperty(diagnosticsRail.DataContext!, "IsDiagnosticsDisclosureOpen"));
            var diagnosticsBorder = Assert.IsType<Border>(diagnosticsPopup.Child);
            var diagnosticsStack = Assert.IsType<StackPanel>(diagnosticsBorder.Child);
            Assert.Equal(6, ReadResource<double>(control, "AgentSessionViewDiagnosticsContentGap"));
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewDiagnosticsContentGap"), diagnosticsStack.Spacing);
            var diagnosticItems = ReadProperty<IEnumerable<object>>(diagnosticsRail.DataContext!, "DiagnosticItems").ToArray();
            Assert.Equal(2, diagnosticItems.Length);
            Assert.Equal("Timestamp", ReadStringProperty(diagnosticItems[0], "Label"));
            Assert.Contains(diagnosticItems, item => string.Equals(ReadStringProperty(item, "Label"), "Tokens Total", StringComparison.Ordinal));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptDiagnosticsDisclosureOpensFromRailHoverAndFocusPaths()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var control = new AgentSessionView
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
            await WaitForLayoutAsync(2);

            var diagnosticsRail = Assert.Single(window.GetVisualDescendants()
                .OfType<Grid>()
                .Where(grid => grid.IsVisible && grid.Name == "TranscriptMessageBracket"));
            var diagnosticsPopup = Assert.Single(window.GetVisualDescendants()
                .OfType<Popup>()
                .Where(popup => popup.Name == "DiagnosticsRailPopup"));
            Assert.Null(FlyoutBase.GetAttachedFlyout(diagnosticsRail));
            Assert.Equal(PlacementMode.RightEdgeAlignedTop, diagnosticsPopup.Placement);
            Assert.Equal(8, diagnosticsPopup.HorizontalOffset);
            Assert.False(diagnosticsPopup.IsLightDismissEnabled);
            Assert.False(diagnosticsPopup.ShouldUseOverlayLayer);
            Assert.True(diagnosticsPopup.OverlayDismissEventPassThrough);
            Assert.False(diagnosticsPopup.IsHitTestVisible);
            Assert.Same(diagnosticsRail, diagnosticsPopup.PlacementTarget);
            Assert.Same(diagnosticsRail, diagnosticsPopup.OverlayInputPassThroughElement);
            Assert.Null(ToolTip.GetTip(diagnosticsRail));
            Assert.False(diagnosticsPopup.IsOpen);

            InvokeNonPublicHandler(control, "OnDiagnosticsDisclosureOpenRequested", diagnosticsRail, new Avalonia.Interactivity.RoutedEventArgs(InputElement.PointerEnteredEvent));
            await WaitForLayoutAsync(2);
            Assert.True(diagnosticsPopup.IsOpen);
            Assert.True(ReadBoolProperty(diagnosticsRail.DataContext!, "IsDiagnosticsDisclosureOpen"));

            InvokeNonPublicHandler(control, "OnDiagnosticsDisclosureOpenRequested", diagnosticsRail, new Avalonia.Interactivity.RoutedEventArgs(InputElement.PointerEnteredEvent));
            await WaitForLayoutAsync(2);
            Assert.True(diagnosticsPopup.IsOpen);
            Assert.True(ReadBoolProperty(diagnosticsRail.DataContext!, "IsDiagnosticsDisclosureOpen"));

            InvokeNonPublicHandler(control, "OnDiagnosticsDisclosureCloseRequested", diagnosticsRail, new Avalonia.Interactivity.RoutedEventArgs(InputElement.PointerExitedEvent));
            await WaitForLayoutAsync(2);
            Assert.False(diagnosticsPopup.IsOpen);
            Assert.False(ReadBoolProperty(diagnosticsRail.DataContext!, "IsDiagnosticsDisclosureOpen"));

            InvokeNonPublicHandler(control, "OnDiagnosticsDisclosureOpenRequested", diagnosticsRail, new Avalonia.Interactivity.RoutedEventArgs(InputElement.GotFocusEvent));
            await WaitForLayoutAsync(2);
            Assert.True(diagnosticsPopup.IsOpen);
            Assert.True(ReadBoolProperty(diagnosticsRail.DataContext!, "IsDiagnosticsDisclosureOpen"));

            InvokeNonPublicHandler(control, "OnDiagnosticsDisclosureCloseRequested", diagnosticsRail, new Avalonia.Interactivity.RoutedEventArgs(InputElement.LostFocusEvent));
            await WaitForLayoutAsync(2);
            Assert.False(diagnosticsPopup.IsOpen);
            Assert.Equal(2, ReadProperty<IEnumerable<object>>(diagnosticsRail.DataContext!, "DiagnosticItems").Count());

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task VerticalitySpacingResourcesAreAppliedToRepresentativeSurfaces()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            var control = new AgentSessionView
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
            await WaitForLayoutAsync(2);

            Assert.Equal(new Thickness(8, 7), ReadResource<Thickness>(control, "AgentSessionViewCommandRowPadding"));
            Assert.Equal(new Thickness(5, 3), ReadResource<Thickness>(control, "AgentSessionViewComposerCommandRowPadding"));
            Assert.Equal(new Thickness(0, 0, 6, 6), ReadResource<Thickness>(control, "AgentSessionViewComposerControlMargin"));
            Assert.Equal(new Thickness(0, 0, 0, 3), ReadResource<Thickness>(control, "AgentSessionViewDiagnosticsItemMargin"));
            Assert.Equal(8, ReadResource<double>(control, "AgentSessionViewToolbarInlineGap"));
            Assert.Equal(4, ReadResource<double>(control, "AgentSessionViewComposerActionGap"));
            Assert.Equal(2, ReadResource<double>(control, "AgentSessionViewComposerPrimaryRailGap"));
            Assert.Equal(Color.Parse("#111821"), ReadResource<SolidColorBrush>(control, "AgentSessionViewPopupBackgroundBrush").Color);
            Assert.Equal(Color.Parse("#2F4053"), ReadResource<SolidColorBrush>(control, "AgentSessionViewToolStrokeBrush").Color);
            Assert.Equal(new CornerRadius(999), ReadResource<CornerRadius>(control, "AgentSessionViewPillCornerRadius"));

            Assert.Equal(ReadResource<Thickness>(control, "AgentSessionViewComposerCardPadding"), control.FindControl<Border>("CommandPaletteCard")!.Padding);
            Assert.Equal(ReadResource<Thickness>(control, "AgentSessionViewComposerSuggestionPadding"), control.FindControl<Border>("ComposerSuggestionCard")!.Padding);
            Assert.Equal(BrushColor(ReadResource<SolidColorBrush>(control, "AgentSessionViewPopupBackgroundBrush")), BrushColor(control.FindControl<Border>("CommandPaletteCard")!.Background));
            Assert.Equal(BrushColor(ReadResource<SolidColorBrush>(control, "AgentSessionViewPopupStrokeBrush")), BrushColor(control.FindControl<Border>("CommandPaletteCard")!.BorderBrush));
            Assert.Equal(ReadResource<CornerRadius>(control, "AgentSessionViewPillCornerRadius"), control.FindControl<Border>("HeaderStatusDot")!.CornerRadius);
            var composerRoot = control.FindControl<StackPanel>("ComposerRoot");
            Assert.NotNull(composerRoot);
            Assert.Null(control.FindControl<Border>("ErrorCard"));
            var composerPromptLayout = control.FindControl<ComposerPromptLayoutPanel>("ComposerPromptLayout");
            Assert.NotNull(composerPromptLayout);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerPromptRowSpacing"), composerPromptLayout!.RowSpacing);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerActionGap"), composerPromptLayout.ColumnSpacing);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerPrimaryRailGap"), composerPromptLayout.PrimaryRailSpacing);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    public async Task ControlLayoutKeepsFooterAndComposerContainedAtDesktopAndNarrowWidths()
    {
        await _session.Dispatch(async () =>
        {
            await AssertLayoutAsync(900, 700);
            await AssertLayoutAsync(420, 760);
            return true;
        }, CancellationToken.None);

        static async Task AssertLayoutAsync(double width, double height)
        {
            var fakeSession = FakeSession.CreatePowerUser();
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = width,
                Height = height,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var transcriptGroup = Assert.Single(window.GetVisualDescendants()
                .OfType<Grid>()
                .Where(grid => grid.Name == "TranscriptMessageGroup"));
            var rail = Assert.Single(window.GetVisualDescendants()
                .OfType<Grid>()
                .Where(grid => grid.IsVisible && grid.Name == "TranscriptMessageBracket"));

            var groupBounds = GetBoundsRelativeTo(transcriptGroup, control);
            var railBounds = GetBoundsRelativeTo(rail, control);

            AssertContainedInControl(groupBounds, control, "transcript group");
            AssertContainedInControl(railBounds, control, "message rail");

            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var attachButton = control.FindControl<Button>("AttachButton");
            var submitButton = control.FindControl<Button>("SubmitButton");
            var sessionMenuButton = control.FindControl<Button>("SessionMenuButton");
            Assert.NotNull(composer);
            Assert.NotNull(attachButton);
            Assert.NotNull(submitButton);
            Assert.NotNull(sessionMenuButton);
            AssertContainedInControl(GetBoundsRelativeTo(composer!, control), control, "composer text box");
            AssertContainedInControl(GetBoundsRelativeTo(attachButton!, control), control, "attach button");
            AssertContainedInControl(GetBoundsRelativeTo(submitButton!, control), control, "submit button");
            AssertContainedInControl(GetBoundsRelativeTo(sessionMenuButton!, control), control, "session menu button");

            Assert.DoesNotContain(
                window.GetVisualDescendants().OfType<TextBlock>(),
                block => block.IsVisible && string.Equals(block.Text, "Tokens Total", StringComparison.Ordinal));

            window.Close();
            await fakeSession.DisposeAsync();
        }
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    public async Task UserPromptSideActionsStayBesideContentEdge()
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
                Width = 900,
                Height = 700,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(4);

            var textBubble = FindTranscriptTextBubble(window, "user prompt 0");
            var actionCluster = Assert.Single(window.GetVisualDescendants()
                .OfType<StackPanel>()
                .Where(panel => IsEffectivelyVisible(panel) && panel.Name == "MessageActionCluster"));

            var bubbleBounds = GetBoundsRelativeTo(textBubble, control);
            var actionBounds = GetBoundsRelativeTo(actionCluster, control);
            Assert.InRange(actionBounds.Left - bubbleBounds.Right, 0, 8);
            Assert.InRange(Math.Abs(actionBounds.Bottom - bubbleBounds.Bottom), 0, 2.5);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Control>(), control => control.Name == "MessageFooterRow");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ControlRendersReadOnlyTaskProgressWhenCapabilityIsEnabled()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.TodoItems =
            [
                new TurnInlayTodoItem("Read plan first", TurnInlayTodoStatus.Pending, TurnInlayTodoPriority.Low),
                new TurnInlayTodoItem("Inspect contracts", TurnInlayTodoStatus.InProgress, TurnInlayTodoPriority.High)
                {
                    RawStatus = "in_progress",
                    RawPriority = "high",
                },
                new TurnInlayTodoItem("Run focused tests", TurnInlayTodoStatus.Completed, TurnInlayTodoPriority.Medium),
                new TurnInlayTodoItem("Investigate unknown", TurnInlayTodoStatus.Unknown, TurnInlayTodoPriority.Unknown)
                {
                    RawStatus = "blocked",
                    RawPriority = "later",
                },
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsTaskProgress = true,
                TodoItems = fakeSession.TodoItems,
            };
            var control = new AgentSessionView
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
            await WaitForLayoutAsync(2);

            var panel = control.FindControl<Button>("TaskProgressPanel");
            var chromeRoot = control.FindControl<Grid>("ChromeRoot");
            Assert.NotNull(panel);
            Assert.NotNull(chromeRoot);
            Assert.True(panel!.IsVisible);
            Assert.True(panel.Focusable);
            Assert.Equal(HorizontalAlignment.Stretch, panel.HorizontalAlignment);
            var panelBounds = GetBoundsRelativeTo(panel, chromeRoot!);
            Assert.InRange(Math.Abs(panelBounds.Left), 0, 1);
            Assert.InRange(Math.Abs(panelBounds.Width - chromeRoot.Bounds.Width), 0, 1);
            Assert.Equal("Read-only task progress, collapsed", AutomationProperties.GetName(panel));
            Assert.Equal("Read-only task progress. Collapsed to the current todo row. Activate to expand.", AutomationProperties.GetHelpText(panel));

            var collapsedText = panel.GetVisualDescendants().OfType<TextBlock>().Where(IsEffectivelyVisible).Select(block => block.Text).ToArray();
            Assert.Contains(">", collapsedText);
            Assert.Contains("Inspect contracts", collapsedText);
            Assert.Contains("Active", collapsedText);
            Assert.Contains("High", collapsedText);
            Assert.DoesNotContain("Read plan first", collapsedText);
            Assert.DoesNotContain("Run focused tests", collapsedText);
            Assert.DoesNotContain("Investigate unknown", collapsedText);
            var currentTodoText = Assert.Single(panel.GetVisualDescendants().OfType<TextBlock>().Where(block => IsEffectivelyVisible(block) && block.Text == "Inspect contracts"));
            Assert.Equal(TextAlignment.Left, currentTodoText.TextAlignment);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text == "Task progress");
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => button.IsVisible && Equals(button.Content, "Complete"));
            Assert.Empty(panel.GetVisualDescendants().OfType<Button>().Where(button => button.IsVisible));
            Assert.Empty(panel.GetVisualDescendants().OfType<CheckBox>().Where(checkBox => checkBox.IsVisible));
            Assert.Empty(panel.GetVisualDescendants().OfType<TextBox>().Where(textBox => textBox.IsVisible));

            panel.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(2);

            Assert.Equal("Read-only task progress, expanded", AutomationProperties.GetName(panel));
            Assert.Equal("Read-only task progress. Expanded to show all todo rows. Activate to collapse.", AutomationProperties.GetHelpText(panel));
            var expandedText = panel.GetVisualDescendants().OfType<TextBlock>().Where(IsEffectivelyVisible).Select(block => block.Text).ToArray();
            Assert.Contains("v", expandedText);
            Assert.Contains("Read plan first", expandedText);
            Assert.Contains("Inspect contracts", expandedText);
            Assert.Contains("Run focused tests", expandedText);
            Assert.Contains("Investigate unknown", expandedText);
            Assert.Contains("Done", expandedText);
            Assert.Contains("blocked", expandedText);

            FlyoutBase.ShowAttachedFlyout(control.FindControl<Button>("SessionMenuButton")!);
            await WaitForLayoutAsync(2);

            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text == "Task progress");
            Assert.Equal(1, window.GetVisualDescendants().OfType<TextBlock>().Count(block => block.IsVisible && block.Text == "Inspect contracts"));
            Assert.Equal(1, window.GetVisualDescendants().OfType<TextBlock>().Count(block => block.IsVisible && block.Text == "Run focused tests"));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ControlHidesTaskProgressWhenUnsupportedOrDisabled()
    {
        await _session.Dispatch(async () =>
        {
            var unsupported = FakeSession.CreateRich();
            unsupported.TodoItems = [new TurnInlayTodoItem("Hidden", TurnInlayTodoStatus.Pending, TurnInlayTodoPriority.Low)];
            var unsupportedControl = new AgentSessionView { Session = unsupported };
            var disabled = FakeSession.CreateRich();
            disabled.TodoItems = [new TurnInlayTodoItem("Hidden", TurnInlayTodoStatus.Pending, TurnInlayTodoPriority.Low)];
            disabled.Capabilities = disabled.Capabilities with { SupportsTaskProgress = true, TodoItems = disabled.TodoItems };
            var disabledControl = new AgentSessionView
            {
                Session = disabled,
                FeatureToggles = TurnInlayFeatureToggles.Default with { ShowTaskProgress = false },
            };
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = new StackPanel
                {
                    Children = { unsupportedControl, disabledControl },
                },
            };

            window.Show();
            await WaitForTranscriptAsync(unsupportedControl);
            await WaitForTranscriptAsync(disabledControl);
            await WaitForLayoutAsync(2);

            Assert.False(unsupportedControl.FindControl<Button>("TaskProgressPanel")!.IsVisible);
            Assert.False(disabledControl.FindControl<Button>("TaskProgressPanel")!.IsVisible);

            var finished = FakeSession.CreateRich();
            finished.TodoItems =
            [
                new TurnInlayTodoItem("Done", TurnInlayTodoStatus.Completed, TurnInlayTodoPriority.Low),
                new TurnInlayTodoItem("Cancelled", TurnInlayTodoStatus.Cancelled, TurnInlayTodoPriority.Low),
            ];
            finished.Capabilities = finished.Capabilities with { SupportsTaskProgress = true, TodoItems = finished.TodoItems };
            var finishedControl = new AgentSessionView { Session = finished };
            ((StackPanel)window.Content!).Children.Add(finishedControl);
            await WaitForLayoutAsync(2);

            Assert.False(finishedControl.FindControl<Button>("TaskProgressPanel")!.IsVisible);

            window.Close();
            await unsupported.DisposeAsync();
            await disabled.DisposeAsync();
            await finished.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    public async Task TaskProgressPanelTogglesWithKeyboardAndResetsOnlyWhenHidden()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.TodoItems =
            [
                new TurnInlayTodoItem("First pending", TurnInlayTodoStatus.Pending, TurnInlayTodoPriority.Low),
                new TurnInlayTodoItem("Second active", TurnInlayTodoStatus.InProgress, TurnInlayTodoPriority.High),
                new TurnInlayTodoItem("Finished context", TurnInlayTodoStatus.Completed, TurnInlayTodoPriority.Medium),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsTaskProgress = true,
                TodoItems = fakeSession.TodoItems,
            };
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(2);

            var panel = control.FindControl<Button>("TaskProgressPanel");
            Assert.NotNull(panel);
            Assert.True(panel!.IsVisible);
            Assert.True(panel.Focus());
            panel.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            await WaitForLayoutAsync(2);

            Assert.Equal("Read-only task progress, expanded", AutomationProperties.GetName(panel));
            Assert.Contains(panel.GetVisualDescendants().OfType<TextBlock>(), block => IsEffectivelyVisible(block) && block.Text == "Finished context");

            fakeSession.TodoItems =
            [
                new TurnInlayTodoItem("Updated pending", TurnInlayTodoStatus.Pending, TurnInlayTodoPriority.Low),
                new TurnInlayTodoItem("Second active", TurnInlayTodoStatus.InProgress, TurnInlayTodoPriority.High),
                new TurnInlayTodoItem("New raw status", TurnInlayTodoStatus.Unknown, TurnInlayTodoPriority.Unknown)
                {
                    RawStatus = "blocked",
                    RawPriority = "later",
                },
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with { TodoItems = fakeSession.TodoItems };
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.TaskProgress);
            await WaitForLayoutAsync(2);

            Assert.Equal("Read-only task progress, expanded", AutomationProperties.GetName(panel));
            Assert.Contains(panel.GetVisualDescendants().OfType<TextBlock>(), block => IsEffectivelyVisible(block) && block.Text == "Updated pending");
            Assert.Contains(panel.GetVisualDescendants().OfType<TextBlock>(), block => IsEffectivelyVisible(block) && block.Text == "blocked");

            panel.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Space });
            await WaitForLayoutAsync(2);

            Assert.Equal("Read-only task progress, expanded", AutomationProperties.GetName(panel));

            panel.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Space });
            await WaitForLayoutAsync(2);

            Assert.Equal("Read-only task progress, collapsed", AutomationProperties.GetName(panel));
            Assert.Contains(panel.GetVisualDescendants().OfType<TextBlock>(), block => IsEffectivelyVisible(block) && block.Text == "Second active");
            Assert.DoesNotContain(panel.GetVisualDescendants().OfType<TextBlock>(), block => IsEffectivelyVisible(block) && block.Text == "Updated pending");

            panel.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(2);
            Assert.Equal("Read-only task progress, expanded", AutomationProperties.GetName(panel));

            fakeSession.TodoItems =
            [
                new TurnInlayTodoItem("Finished", TurnInlayTodoStatus.Completed, TurnInlayTodoPriority.Low),
                new TurnInlayTodoItem("Cancelled", TurnInlayTodoStatus.Cancelled, TurnInlayTodoPriority.Low),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with { TodoItems = fakeSession.TodoItems };
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.TaskProgress);
            await WaitForLayoutAsync(2);

            Assert.False(panel.IsVisible);
            Assert.Equal("Read-only task progress, collapsed", AutomationProperties.GetName(panel));

            fakeSession.TodoItems = [new TurnInlayTodoItem("Visible again", TurnInlayTodoStatus.Pending, TurnInlayTodoPriority.Medium)];
            fakeSession.Capabilities = fakeSession.Capabilities with { TodoItems = fakeSession.TodoItems };
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.TaskProgress);
            await WaitForLayoutAsync(2);

            Assert.True(panel.IsVisible);
            Assert.Equal("Read-only task progress, collapsed", AutomationProperties.GetName(panel));
            Assert.Contains(panel.GetVisualDescendants().OfType<TextBlock>(), block => IsEffectivelyVisible(block) && block.Text == "Visible again");

            panel.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(2);
            Assert.Equal("Read-only task progress, expanded", AutomationProperties.GetName(panel));

            control.FeatureToggles = TurnInlayFeatureToggles.Default with { ShowTaskProgress = false };
            await WaitForLayoutAsync(2);
            Assert.False(panel.IsVisible);
            Assert.Equal("Read-only task progress, collapsed", AutomationProperties.GetName(panel));

            control.FeatureToggles = TurnInlayFeatureToggles.Default;
            await WaitForLayoutAsync(2);
            Assert.True(panel.IsVisible);
            Assert.Equal("Read-only task progress, collapsed", AutomationProperties.GetName(panel));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ToolbarTitleFollowsSessionTitleUpdates()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Ready, statusText: "Ready");
            fakeSession.UpdateTitle("Inspect Repository Setup");
            var control = new AgentSessionView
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

            var title = control.FindControl<TextBlock>("HeaderTitleTextBlock");
            Assert.NotNull(title);
            Assert.Equal("Inspect Repository Setup", title!.Text);

            fakeSession.UpdateTitle("Generated Build Fix Title");
            await WaitForLayoutAsync(4);

            Assert.Equal("Generated Build Fix Title", title.Text);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HeaderTitleOverridePinsToolbarTitle()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Ready, statusText: "Ready");
            fakeSession.UpdateTitle("Generated Session Title");
            var control = new AgentSessionView
            {
                HeaderTitle = "Pinned Host Title",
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

            var title = control.FindControl<TextBlock>("HeaderTitleTextBlock");
            Assert.NotNull(title);
            Assert.Equal("Pinned Host Title", title!.Text);

            fakeSession.UpdateTitle("Another Generated Title");
            await WaitForLayoutAsync(4);

            Assert.Equal("Pinned Host Title", title.Text);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HostToolbarContentStaysVisibleAndDetailMovesIntoSessionMenu()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Ready, statusText: "Ready");
            var action = new Button { Content = "X" };
            AutomationProperties.SetName(action, "Host toolbar action");
            var detail = new TextBlock { Text = "/workspace/sample" };
            AutomationProperties.SetName(detail, "Host toolbar detail");
            var control = new AgentSessionView
            {
                ToolbarContent = action,
                ToolbarDetailContent = detail,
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

            var toolbarPresenter = control.FindControl<ContentPresenter>("ToolbarPresenter");
            var detailPresenter = control.FindControl<ContentPresenter>("ToolbarDetailPresenter");
            var detailSection = control.FindControl<StackPanel>("ToolbarDetailMenuSection");
            var commandButton = control.FindControl<Button>("CommandPaletteButton");
            Assert.Same(action, toolbarPresenter?.Content);
            Assert.Same(detail, detailPresenter?.Content);
            Assert.True(toolbarPresenter!.IsVisible);
            Assert.True(detailSection!.IsVisible);
            Assert.Equal("Command palette...", commandButton?.Content);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), block => ReferenceEquals(block, detail));

            FlyoutBase.ShowAttachedFlyout(control.FindControl<Button>("SessionMenuButton")!);
            await WaitForLayoutAsync(2);

            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => ReferenceEquals(block, detail));

            var replacementDetail = new TextBlock { Text = "/workspace/replacement" };
            control.ToolbarDetailContent = replacementDetail;
            await WaitForLayoutAsync(2);

            Assert.Same(replacementDetail, detailPresenter!.Content);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), block => ReferenceEquals(block, detail));
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => ReferenceEquals(block, replacementDetail));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HostSlotContentDoesNotReceiveInternalChromeStyles()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Ready, statusText: "Ready");
            var headerText = new TextBlock { Classes = { "markdownText" }, Text = "Host header" };
            var toolbarButton = new Button { Classes = { "ghost", "headerAction" }, Content = "Host action" };
            var detailTextBox = new TextBox { Name = "ComposerTextBox", Text = "Host detail" };
            var detailComboBox = new ComboBox { Classes = { "composerSelector" }, ItemsSource = new[] { "Host choice" } };
            var detail = new StackPanel
            {
                Children =
                {
                    detailTextBox,
                    detailComboBox,
                },
            };
            var control = new AgentSessionView
            {
                HeaderContent = headerText,
                ToolbarContent = toolbarButton,
                ToolbarDetailContent = detail,
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(2);
            FlyoutBase.ShowAttachedFlyout(control.FindControl<Button>("SessionMenuButton")!);
            await WaitForLayoutAsync(2);

            Assert.DoesNotContain("turnInlayChrome", headerText.Classes);
            Assert.DoesNotContain("turnInlayChrome", toolbarButton.Classes);
            Assert.DoesNotContain("turnInlayChrome", detailTextBox.Classes);
            Assert.DoesNotContain("turnInlayChrome", detailComboBox.Classes);
            Assert.NotEqual(ReadResource<double>(control, "AgentSessionViewMarkdownTextLineHeight"), headerText.LineHeight);
            Assert.NotEqual(ReadResource<Thickness>(control, "AgentSessionViewHeaderActionPadding"), toolbarButton.Padding);
            Assert.NotEqual(ReadResource<double>(control, "AgentSessionViewHeaderActionMinHeight"), toolbarButton.MinHeight);
            Assert.NotEqual(ReadResource<double>(control, "AgentSessionViewComposerSelectorMinHeight"), detailComboBox.MinHeight);
            Assert.NotEqual(
                BrushColorKey(ReadResource<SolidColorBrush>(control, "AgentSessionViewComposerPromptBackgroundBrush")),
                BrushColorKey(detailTextBox.Background));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);

        static string? BrushColorKey(IBrush? brush)
        {
            return brush is ISolidColorBrush solidBrush ? solidBrush.Color.ToString() : brush?.ToString();
        }
    }

    [Fact]
    public async Task SessionMenuConstrainsToolbarDetailContentToFlyoutWidth()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Ready, statusText: "Ready");
            var pathText = new TextBlock
            {
                Text = "/workspace/" + new string('a', 220),
                TextTrimming = TextTrimming.CharacterEllipsis,
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            var action = new Button
            {
                Content = "Change workspace...",
                MinWidth = 120,
            };
            var detail = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                ColumnSpacing = 4,
                ClipToBounds = true,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Children =
                {
                    pathText,
                    action,
                },
            };
            Grid.SetColumn(action, 1);
            var control = new AgentSessionView
            {
                ToolbarDetailContent = detail,
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(2);

            var sessionMenuButton = control.FindControl<Button>("SessionMenuButton")!;
            var detailPresenter = control.FindControl<ContentPresenter>("ToolbarDetailPresenter")!;
            FlyoutBase.ShowAttachedFlyout(sessionMenuButton);
            await WaitForLayoutAsync(3);

            var expectedContentWidth = ReadResource<double>(control, "AgentSessionViewSessionMenuContentWidth");
            var menuWidth = ReadResource<double>(control, "AgentSessionViewSessionMenuWidth");
            var detailScrollViewer = detailPresenter.GetVisualAncestors().OfType<ScrollViewer>().First();
            var detailBounds = GetBoundsRelativeTo(detail, detailPresenter);
            var pathBounds = GetBoundsRelativeTo(pathText, detailPresenter);
            var actionBounds = GetBoundsRelativeTo(action, detailPresenter);

            Assert.Equal(360, menuWidth);
            Assert.Equal(340, expectedContentWidth);
            Assert.Equal(expectedContentWidth, detailPresenter.Width);
            Assert.Equal(expectedContentWidth, detailPresenter.MaxWidth);
            Assert.Equal(HorizontalAlignment.Stretch, detailPresenter.HorizontalAlignment);
            Assert.True(detailPresenter.ClipToBounds);
            Assert.Equal(ScrollBarVisibility.Disabled, detailScrollViewer.HorizontalScrollBarVisibility);
            Assert.True(detail.IsVisible);
            Assert.True(action.IsVisible);
            Assert.True(detailBounds.Right <= expectedContentWidth + 1, "Host detail content should stay inside the finite menu detail presenter.");
            Assert.True(actionBounds.Right <= expectedContentWidth + 1, "The action column should remain visible inside the details surface.");
            Assert.True(pathBounds.Right <= actionBounds.Left + 1, "The long text column should trim before the action column.");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptStartPaddingLivesInsideScrollContentOnly()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateShortAssistantResponse();
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 420,
                Height = 320,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(2);

            var chromeRoot = control.FindControl<Grid>("ChromeRoot");
            var toolbarPanel = control.FindControl<Border>("ToolbarPanel");
            var transcript = control.FindControl<ScrollViewer>("TranscriptScrollViewer");
            var paddingHost = control.FindControl<Border>("TranscriptScrollContentPaddingHost");
            var transcriptItems = control.FindControl<ItemsRepeater>("TranscriptItems");

            Assert.NotNull(chromeRoot);
            Assert.NotNull(toolbarPanel);
            Assert.NotNull(transcript);
            Assert.NotNull(paddingHost);
            Assert.NotNull(transcriptItems);
            var chromeSpacing = ReadResource<double>(control, "AgentSessionViewChromeRowSpacing");
            var startPadding = ReadResource<Thickness>(control, "AgentSessionViewTranscriptStartPadding");
            Assert.Equal(0, chromeSpacing);
            Assert.Equal(new Thickness(0, 8, 0, 0), startPadding);
            Assert.Equal(startPadding, paddingHost!.Padding);
            Assert.Contains(transcript!, paddingHost.GetVisualAncestors());
            Assert.Contains(paddingHost, transcriptItems!.GetVisualAncestors());

            var toolbarBounds = GetBoundsRelativeTo(toolbarPanel!, chromeRoot!);
            var transcriptBounds = GetBoundsRelativeTo(transcript!, chromeRoot);
            Assert.InRange(transcriptBounds.Top - toolbarBounds.Bottom, chromeSpacing - 1, chromeSpacing + 1);

            var topLevelMessageGroup = Assert.Single(window.GetVisualDescendants()
                .OfType<Grid>()
                .Where(grid => grid.Name == "TranscriptMessageGroup" && grid.DataContext is TurnInlayMessageViewItem));
            var paddingHostBounds = GetBoundsRelativeTo(paddingHost, transcript);
            var messageBounds = GetBoundsRelativeTo(topLevelMessageGroup, transcript);
            Assert.InRange(Math.Abs(paddingHostBounds.Top), 0, 1);
            Assert.InRange(messageBounds.Top - paddingHostBounds.Top, startPadding.Top - 1, startPadding.Top + 1);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HeaderUsesCompactNormalRowsAndDoesNotShowHiddenOptionalRows()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Ready, statusText: "Ready with a deliberately long status that must trim");
            var detail = new TextBlock { Text = "/workspace/sample/with/a/very/long/path", TextTrimming = TextTrimming.CharacterEllipsis };
            var control = new AgentSessionView
            {
                HeaderTitle = "Pinned host title that is intentionally long enough to require trimming",
                ToolbarDetailContent = detail,
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 420,
                Height = 520,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(2);

            var chromeRoot = control.FindControl<Grid>("ChromeRoot");
            var topChromeRows = control.FindControl<StackPanel>("TopChromeRows");
            var toolbarPanel = control.FindControl<Border>("ToolbarPanel");
            var toolbarRows = control.FindControl<StackPanel>("ToolbarRows");
            var titleRow = control.FindControl<Grid>("ToolbarTitleRow");
            var headerPresenter = control.FindControl<ContentPresenter>("HeaderPresenter");
            var detailPresenter = control.FindControl<ContentPresenter>("ToolbarDetailPresenter");
            var transcript = control.FindControl<ScrollViewer>("TranscriptScrollViewer");
            var composerRoot = control.FindControl<StackPanel>("ComposerRoot");
            var commandButton = control.FindControl<Button>("CommandPaletteButton");
            var sessionMenuButton = control.FindControl<Button>("SessionMenuButton");
            var titleText = control.FindControl<TextBlock>("HeaderTitleTextBlock");
            var statusText = control.FindControl<TextBlock>("StatusTextBlock");
            var statusDot = control.FindControl<Border>("HeaderStatusDot");
            var statusChip = control.FindControl<Border>("StatusChip");
            var toolItems = control.FindControl<ItemsControl>("ToolActivityItems");
            var taskProgress = control.FindControl<Button>("TaskProgressPanel");

            Assert.NotNull(chromeRoot);
            Assert.NotNull(topChromeRows);
            Assert.NotNull(toolbarPanel);
            Assert.NotNull(toolbarRows);
            Assert.NotNull(titleRow);
            Assert.NotNull(headerPresenter);
            Assert.NotNull(detailPresenter);
            Assert.NotNull(transcript);
            Assert.NotNull(composerRoot);
            Assert.NotNull(commandButton);
            Assert.NotNull(sessionMenuButton);
            Assert.NotNull(titleText);
            Assert.NotNull(statusText);
            Assert.NotNull(statusDot);
            Assert.NotNull(statusChip);
            var chromeSpacing = ReadResource<double>(control, "AgentSessionViewChromeRowSpacing");
            Assert.Equal(0, chromeSpacing);
            Assert.Equal(4, chromeRoot!.RowDefinitions.Count);
            Assert.Equal(chromeSpacing, chromeRoot.RowSpacing);
            Assert.Equal(chromeSpacing, topChromeRows!.Spacing);
            Assert.Collection(
                topChromeRows.Children.OfType<Control>(),
                row => Assert.Same(headerPresenter, row),
                row => Assert.Same(toolbarPanel, row));
            Assert.Equal(new Thickness(4, 2), ReadResource<Thickness>(control, "AgentSessionViewToolbarPadding"));
            Assert.Equal(new CornerRadius(6), ReadResource<CornerRadius>(control, "AgentSessionViewToolbarCornerRadius"));
            Assert.Equal(ReadResource<Thickness>(control, "AgentSessionViewToolbarPadding"), toolbarPanel!.Padding);
            Assert.Equal(ReadResource<CornerRadius>(control, "AgentSessionViewToolbarCornerRadius"), toolbarPanel.CornerRadius);
            Assert.Equal(0, ReadResource<double>(control, "AgentSessionViewToolbarRowSpacing"));
            Assert.Equal(0, toolbarRows!.Spacing);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewStatusDotSize"), statusDot!.Width);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewStatusDotSize"), statusDot.Height);
            Assert.NotNull(statusChip);
            Assert.Equal(6, ReadResource<double>(control, "AgentSessionViewTaskProgressGap"));
            Assert.Equal(3, ReadResource<double>(control, "AgentSessionViewHeaderTaskProgressGap"));
            Assert.Equal(150, ReadResource<double>(control, "AgentSessionViewTaskProgressExpandedMaxHeight"));
            Assert.Equal(TextTrimming.CharacterEllipsis, titleText!.TextTrimming);
            Assert.Equal(TextTrimming.CharacterEllipsis, statusText!.TextTrimming);
            Assert.False(statusDot.IsVisible);
            Assert.Equal("Unread operator input waiting", ToolTip.GetTip(statusDot));
            Assert.Equal("Unread operator input waiting.", AutomationProperties.GetHelpText(statusDot));
            Assert.Contains("headerAction", commandButton!.Classes);
            Assert.Contains("headerAction", sessionMenuButton!.Classes);
            Assert.Equal("Open session menu", AutomationProperties.GetName(sessionMenuButton));
            Assert.Equal("Session details and actions", ToolTip.GetTip(sessionMenuButton));
            Assert.False(headerPresenter!.IsVisible);
            Assert.True(detailPresenter!.IsVisible);
            Assert.Same(detail, detailPresenter.Content);

            var visibleTopRows = topChromeRows.Children.OfType<Control>().Where(IsEffectivelyVisible).ToArray();
            Assert.Collection(visibleTopRows, row => Assert.Same(toolbarPanel, row));
            var toolbarBounds = GetBoundsRelativeTo(toolbarPanel, chromeRoot);
            var transcriptBounds = GetBoundsRelativeTo(transcript!, chromeRoot);
            var composerBounds = GetBoundsRelativeTo(composerRoot!, chromeRoot);
            Assert.InRange(Math.Abs(toolbarBounds.Top), 0, 1);
            Assert.InRange(transcriptBounds.Top - toolbarBounds.Bottom, chromeSpacing - 1, chromeSpacing + 1);
            Assert.InRange(composerBounds.Top - transcriptBounds.Bottom, chromeSpacing - 1, chromeSpacing + 1);

            var visibleRows = toolbarRows.Children.OfType<Control>().Where(IsEffectivelyVisible).ToArray();
            Assert.Collection(
                visibleRows,
                row => Assert.Same(titleRow, row));

            FlyoutBase.ShowAttachedFlyout(sessionMenuButton);
            await WaitForLayoutAsync(2);

            Assert.False(toolItems!.IsVisible);
            Assert.Null(control.FindControl<ItemsControl>("ChildSessionItems"));
            Assert.False(taskProgress!.IsVisible);
            Assert.Contains("taskProgressPanel", taskProgress.Classes);
            Assert.Equal(ReadResource<Thickness>(control, "AgentSessionViewTaskProgressPadding"), taskProgress.Padding);
            Assert.Equal(ReadResource<CornerRadius>(control, "AgentSessionViewTaskProgressCornerRadius"), taskProgress.CornerRadius);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => ReferenceEquals(block, detail));
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text == "Details");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HeaderMenuButtonStaysAdjacentToTitleAndToolbarContentRightAligned()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Ready, statusText: "Ready");
            var action = new Button { Content = "X", Width = 24 };
            var control = new AgentSessionView
            {
                HeaderTitle = "Short",
                ToolbarContent = action,
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 900,
                Height = 520,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(2);

            var toolbarPanel = control.FindControl<Border>("ToolbarPanel")!;
            var titleText = control.FindControl<TextBlock>("HeaderTitleTextBlock")!;
            Assert.Null(control.FindControl<Button>("ApprovalsButton"));
            var sessionMenuButton = control.FindControl<Button>("SessionMenuButton")!;
            var toolbarPresenter = control.FindControl<ContentPresenter>("ToolbarPresenter")!;
            var contextSize = control.FindControl<TextBlock>("ContextSizeTextBlock")!;

            var titleBounds = GetBoundsRelativeTo(titleText, control);
            var menuBounds = GetBoundsRelativeTo(sessionMenuButton, control);
            var toolbarBounds = GetBoundsRelativeTo(toolbarPanel, control);
            var presenterBounds = GetBoundsRelativeTo(toolbarPresenter, control);
            var contextBounds = GetBoundsRelativeTo(contextSize, control);

            var headerGap = ReadResource<double>(control, "AgentSessionViewHeaderIdentityGap") + 1;
            Assert.InRange(menuBounds.Left - titleBounds.Right, 0, headerGap);
            Assert.Equal("--", contextSize.Text);
            Assert.Equal("Context size", AutomationProperties.GetName(contextSize));
            Assert.Equal(contextSize.Text, AutomationProperties.GetHelpText(contextSize));
            Assert.Equal(contextSize.Text, ToolTip.GetTip(contextSize));
            Assert.Equal(TextTrimming.CharacterEllipsis, contextSize.TextTrimming);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewHeaderContextMaxWidth"), contextSize.MaxWidth);
            Assert.Equal(1, Grid.GetColumn(contextSize));
            Assert.Equal(2, Grid.GetColumn(toolbarPresenter));
            Assert.True(contextBounds.Right <= presenterBounds.Left + 1, "The context readout should render immediately left of host toolbar content.");
            Assert.InRange(toolbarBounds.Right - presenterBounds.Right, 0, toolbarPanel.Padding.Right + 2);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task HeaderContentDisplaysAboveToolbarWithoutOuterTranscriptGaps()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Ready);
            var header = new Border
            {
                Height = 20,
                Child = new TextBlock { Text = "Host header" },
            };
            var control = new AgentSessionView
            {
                HeaderContent = header,
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 420,
                Height = 520,
                Content = control,
            };

            window.Show(); await WaitForTranscriptAsync(control);
            await WaitForLayoutAsync(2);

            var chromeRoot = control.FindControl<Grid>("ChromeRoot");
            var topChromeRows = control.FindControl<StackPanel>("TopChromeRows");
            var headerPresenter = control.FindControl<ContentPresenter>("HeaderPresenter");
            var toolbarPanel = control.FindControl<Border>("ToolbarPanel");
            var transcript = control.FindControl<ScrollViewer>("TranscriptScrollViewer");

            Assert.NotNull(chromeRoot);
            Assert.NotNull(topChromeRows);
            Assert.NotNull(headerPresenter);
            Assert.NotNull(toolbarPanel);
            Assert.NotNull(transcript);
            Assert.True(headerPresenter!.IsVisible);
            Assert.Same(header, headerPresenter.Content);
            var chromeSpacing = ReadResource<double>(control, "AgentSessionViewChromeRowSpacing");
            Assert.Equal(0, chromeSpacing);
            Assert.Equal(chromeSpacing, topChromeRows!.Spacing);
            Assert.Collection(
                topChromeRows.Children.OfType<Control>().Where(IsEffectivelyVisible),
                row => Assert.Same(headerPresenter, row),
                row => Assert.Same(toolbarPanel, row));

            var headerBounds = GetBoundsRelativeTo(headerPresenter, chromeRoot!);
            var toolbarBounds = GetBoundsRelativeTo(toolbarPanel!, chromeRoot);
            var transcriptBounds = GetBoundsRelativeTo(transcript!, chromeRoot);
            Assert.InRange(Math.Abs(headerBounds.Top), 0, 1);
            Assert.InRange(toolbarBounds.Top - headerBounds.Bottom, chromeSpacing - 1, chromeSpacing + 1);
            Assert.InRange(transcriptBounds.Top - toolbarBounds.Bottom, chromeSpacing - 1, chromeSpacing + 1);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ModelSelectorFiltersModelsBySelectedConnectedProvider()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var control = new AgentSessionView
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

            var runTargetButton = control.FindControl<Button>("RunTargetButton");
            Assert.NotNull(runTargetButton);
            Assert.True(runTargetButton!.IsVisible);
            FlyoutBase.ShowAttachedFlyout(runTargetButton);
            await WaitForLayoutAsync(2);

            var providerPicker = control.FindControl<ComboBox>("ProviderPicker");
            var modelPicker = control.FindControl<ComboBox>("ModelPicker");

            Assert.NotNull(providerPicker);
            Assert.NotNull(modelPicker);
            Assert.True(providerPicker!.IsVisible);
            Assert.True(modelPicker!.IsVisible);
            Assert.Equal(2, ((IEnumerable<object>)providerPicker.ItemsSource!).Count());
            Assert.Single((IEnumerable<object>)modelPicker.ItemsSource!);
            Assert.Equal("OpenAI", ReadProperty<string>(providerPicker.SelectedItem!, "DisplayName"));

            var anthropicProvider = ((IEnumerable<object>)providerPicker.ItemsSource!)
                .Single(item => ReadProperty<string>(item, "ProviderId") == "anthropic");
            providerPicker.SelectedItem = anthropicProvider;
            await WaitForLayoutAsync(4);

            Assert.Equal("openai", fakeSession.Capabilities.CurrentModel!.ProviderId);
            Assert.Equal("anthropic", ReadProperty<TurnInlayModelSelection>(control.DataContext!, "DraftModel").ProviderId);
            var filteredModels = ((IEnumerable<object>)modelPicker.ItemsSource!).ToArray();
            var filteredModel = Assert.Single(filteredModels);
            Assert.Equal("Claude Opus", ReadProperty<string>(filteredModel, "DisplayName"));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public void ModelDisplayFormatterUsesMiddleDotDisplayGrammar()
    {
        Assert.Equal(
            "OpenAI · GPT-5.5 · low",
            TurnInlayModelDisplayFormatter.FormatConnectorModelVariant("openai", "gpt-5.5", " low ", " OpenAI ", " GPT-5.5 "));
        Assert.Equal(
            "OpenAI · GPT-5.5",
            TurnInlayModelDisplayFormatter.FormatConnectorModelVariant("openai", "gpt-5.5", null, "OpenAI", "GPT-5.5"));
        Assert.Equal(
            "openai · gpt-5.5",
            TurnInlayModelDisplayFormatter.FormatConnectorModelVariant(new TurnInlayModelSelection(" openai ", " gpt-5.5 ", " ")));
        Assert.Null(TurnInlayModelDisplayFormatter.FormatConnectorModelVariant(null, "gpt-5.5", "low", null, null));
        Assert.Null(TurnInlayModelDisplayFormatter.FormatConnectorModelVariant("openai", " ", "low", null, null));
    }

    [Fact]
    public async Task VariantPickerDisplaysDefaultForNullVariantWithoutSyncChurn()
    {
        await _session.Dispatch(async () =>
        {
            var models = new[]
            {
                new TurnInlayModelOption("openai", "gpt-5.5", "GPT-5.5", ["low", "high"], true)
                {
                    ProviderName = "OpenAI",
                },
            };
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                AvailableModels = models,
                CurrentModel = new TurnInlayModelSelection("openai", "gpt-5.5"),
                AvailableVariants = ["low", "high"],
                CurrentVariant = null,
            };
            var control = new AgentSessionView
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

            var runTargetButton = control.FindControl<Button>("RunTargetButton");
            Assert.NotNull(runTargetButton);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text == "OpenAI · GPT-5.5");
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text == "OpenAI · GPT-5.5 · Default");

            FlyoutBase.ShowAttachedFlyout(runTargetButton!);
            await WaitForLayoutAsync(2);

            var variantPicker = control.FindControl<ComboBox>("VariantPicker");
            Assert.NotNull(variantPicker);
            var variantItems = ((IEnumerable<object>)variantPicker!.ItemsSource!).ToArray();
            Assert.Equal(3, variantItems.Length);
            Assert.Equal("Default", ReadProperty<string>(variantItems[0], "DisplayName"));
            Assert.Null(ReadProperty<string?>(variantItems[0], "Variant"));
            Assert.Equal("low", ReadProperty<string>(variantItems[1], "DisplayName"));
            Assert.Equal("low", ReadProperty<string>(variantItems[1], "Variant"));
            Assert.Same(variantItems[0], variantPicker.SelectedItem);
            Assert.Equal(0, fakeSession.SetVariantAsyncCallCount);
            Assert.Null(fakeSession.LastSelectedVariant);
            Assert.DoesNotContain(fakeSession.Capabilities.AvailableVariants, variant => string.Equals(variant, "Default", StringComparison.Ordinal));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task VariantPickerFallsBackToDefaultForStaleExplicitVariant()
    {
        await _session.Dispatch(async () =>
        {
            var models = new[]
            {
                new TurnInlayModelOption("openai", "gpt-5.5", "GPT-5.5", ["low", "high"], true)
                {
                    ProviderName = "OpenAI",
                },
            };
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                AvailableModels = models,
                CurrentModel = new TurnInlayModelSelection("openai", "gpt-5.5", "deep"),
                AvailableVariants = ["low", "high"],
                CurrentVariant = "deep",
            };
            var control = new AgentSessionView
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

            var runTargetButton = control.FindControl<Button>("RunTargetButton");
            Assert.NotNull(runTargetButton);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text == "OpenAI · GPT-5.5");
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text == "OpenAI · GPT-5.5 · deep");

            FlyoutBase.ShowAttachedFlyout(runTargetButton!);
            await WaitForLayoutAsync(2);

            var variantPicker = control.FindControl<ComboBox>("VariantPicker");
            Assert.NotNull(variantPicker);
            Assert.Equal("Default", ReadProperty<string>(variantPicker!.SelectedItem!, "DisplayName"));
            Assert.Null(ReadProperty<string?>(variantPicker.SelectedItem!, "Variant"));
            Assert.Equal(0, fakeSession.SetVariantAsyncCallCount);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task VariantPickerSelectingDefaultClearsExplicitVariant()
    {
        await _session.Dispatch(async () =>
        {
            var models = new[]
            {
                new TurnInlayModelOption("openai", "gpt-5.5", "GPT-5.5", ["low", "high"], true)
                {
                    ProviderName = "OpenAI",
                },
            };
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                AvailableModels = models,
                CurrentModel = new TurnInlayModelSelection("openai", "gpt-5.5", "low"),
                AvailableVariants = ["low", "high"],
                CurrentVariant = "low",
            };
            var control = new AgentSessionView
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

            var runTargetButton = control.FindControl<Button>("RunTargetButton");
            Assert.NotNull(runTargetButton);
            FlyoutBase.ShowAttachedFlyout(runTargetButton!);
            await WaitForLayoutAsync(2);

            var variantPicker = control.FindControl<ComboBox>("VariantPicker");
            Assert.NotNull(variantPicker);
            var variantItems = ((IEnumerable<object>)variantPicker!.ItemsSource!).ToArray();
            Assert.Equal("low", ReadProperty<string>(variantPicker.SelectedItem!, "Variant"));

            variantPicker.SelectedItem = variantItems[0];
            await WaitForLayoutAsync(2);
            Assert.Equal(0, fakeSession.SetVariantAsyncCallCount);
            Assert.Null(ReadProperty<TurnInlayModelSelection>(control.DataContext!, "DraftModel").Variant);
            Assert.Equal("low", control.CurrentRunTarget!.Model.Variant);
            control.SetDraftText("submit captured default");
            await InvokeNonPublicTaskHandlerAsync(control, "SubmitComposerDraftAsync");
            Assert.Null(fakeSession.LastPromptSubmission!.Model!.Variant);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text == "OpenAI · GPT-5.5");
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text == "OpenAI · GPT-5.5 · Default");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task VariantPickerSelectingExplicitVariantStillSendsVariant()
    {
        await _session.Dispatch(async () =>
        {
            var models = new[]
            {
                new TurnInlayModelOption("openai", "gpt-5.5", "GPT-5.5", ["low", "high"], true)
                {
                    ProviderName = "OpenAI",
                },
            };
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                AvailableModels = models,
                CurrentModel = new TurnInlayModelSelection("openai", "gpt-5.5"),
                AvailableVariants = ["low", "high"],
                CurrentVariant = null,
            };
            var control = new AgentSessionView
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

            var runTargetButton = control.FindControl<Button>("RunTargetButton");
            Assert.NotNull(runTargetButton);
            FlyoutBase.ShowAttachedFlyout(runTargetButton!);
            await WaitForLayoutAsync(2);

            var variantPicker = control.FindControl<ComboBox>("VariantPicker");
            Assert.NotNull(variantPicker);
            var lowItem = ((IEnumerable<object>)variantPicker!.ItemsSource!)
                .Single(item => string.Equals(ReadProperty<string?>(item, "Variant"), "low", StringComparison.Ordinal));

            variantPicker.SelectedItem = lowItem;
            await WaitForLayoutAsync(2);
            Assert.Equal(0, fakeSession.SetVariantAsyncCallCount);
            Assert.Equal("low", ReadProperty<TurnInlayModelSelection>(control.DataContext!, "DraftModel").Variant);
            control.SetDraftText("submit captured variant");
            await InvokeNonPublicTaskHandlerAsync(control, "SubmitComposerDraftAsync");
            Assert.Equal("low", fakeSession.LastPromptSubmission!.Model!.Variant);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task VariantPickerDistinguishesExplicitDefaultVariantFromControlDefault()
    {
        await _session.Dispatch(async () =>
        {
            var models = new[]
            {
                new TurnInlayModelOption("openai", "gpt-5.5", "GPT-5.5", ["Default", "low"], true)
                {
                    ProviderName = "OpenAI",
                },
            };
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                AvailableModels = models,
                CurrentModel = new TurnInlayModelSelection("openai", "gpt-5.5"),
                AvailableVariants = ["Default", "low"],
                CurrentVariant = null,
            };
            var control = new AgentSessionView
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

            var runTargetButton = control.FindControl<Button>("RunTargetButton");
            Assert.NotNull(runTargetButton);
            FlyoutBase.ShowAttachedFlyout(runTargetButton!);
            await WaitForLayoutAsync(2);

            var variantPicker = control.FindControl<ComboBox>("VariantPicker");
            Assert.NotNull(variantPicker);
            var variantItems = ((IEnumerable<object>)variantPicker!.ItemsSource!).ToArray();
            Assert.Equal(3, variantItems.Length);
            Assert.Equal("Default", ReadProperty<string>(variantItems[0], "DisplayName"));
            Assert.Null(ReadProperty<string?>(variantItems[0], "Variant"));
            Assert.Equal("Default", ReadProperty<string>(variantItems[1], "DisplayName"));
            Assert.Equal("Default", ReadProperty<string>(variantItems[1], "Variant"));
            Assert.Same(variantItems[0], variantPicker.SelectedItem);

            variantPicker.SelectedItem = variantItems[1];
            await WaitForLayoutAsync(2);
            Assert.Equal(0, fakeSession.SetVariantAsyncCallCount);
            Assert.Equal("Default", ReadProperty<TurnInlayModelSelection>(control.DataContext!, "DraftModel").Variant);
            Assert.Null(control.CurrentRunTarget!.Model.Variant);
            Assert.Equal("OpenAI · GPT-5.5 · Default", ReadProperty<string>(control.DataContext!, "RunTargetSummary"));

            variantPicker.SelectedItem = variantItems[0];
            await WaitForLayoutAsync(2);
            Assert.Equal(0, fakeSession.SetVariantAsyncCallCount);
            Assert.Null(ReadProperty<TurnInlayModelSelection>(control.DataContext!, "DraftModel").Variant);

            Assert.Null(fakeSession.LastSelectedVariant);
            Assert.Null(fakeSession.Capabilities.CurrentVariant);
            Assert.Null(fakeSession.Capabilities.CurrentModel!.Variant);
            Assert.Null(control.CurrentRunTarget!.Model.Variant);
            Assert.Equal("OpenAI · GPT-5.5", ReadProperty<string>(control.DataContext!, "RunTargetSummary"));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ModelSelectorPreservesCurrentLowVariantWhenTargetModelSupportsIt()
    {
        await _session.Dispatch(async () =>
        {
            var models = new[]
            {
                new TurnInlayModelOption("openai", "gpt-5.5", "GPT-5.5", ["low", "high"], true)
                {
                    ProviderName = "OpenAI",
                },
                new TurnInlayModelOption("openai", "gpt-5.5-mini", "GPT-5.5 Mini", ["low", "high"], true)
                {
                    ProviderName = "OpenAI",
                },
            };
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                AvailableModels = models,
                CurrentModel = new TurnInlayModelSelection("openai", "gpt-5.5", "low"),
                AvailableVariants = ["low", "high"],
                CurrentVariant = "low",
            };
            var control = new AgentSessionView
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

            var runTargetButton = control.FindControl<Button>("RunTargetButton");
            Assert.NotNull(runTargetButton);
            FlyoutBase.ShowAttachedFlyout(runTargetButton!);
            await WaitForLayoutAsync(2);

            var modelPicker = control.FindControl<ComboBox>("ModelPicker");
            Assert.NotNull(modelPicker);
            var miniModel = ((IEnumerable<object>)modelPicker!.ItemsSource!)
                .Cast<TurnInlayModelOption>()
                .Single(model => model.ModelId == "gpt-5.5-mini");

            modelPicker.SelectedItem = miniModel;
            await WaitForLayoutAsync(2);
            Assert.Equal(new TurnInlayModelSelection("openai", "gpt-5.5-mini", "low"),
                ReadProperty<TurnInlayModelSelection>(control.DataContext!, "DraftModel"));
            Assert.Null(fakeSession.LastSelectedModel);

            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text == "OpenAI · GPT-5.5 Mini · low");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RunTargetFlyoutUsesCommittedTargetAndNoOpsOnOpenClose()
    {
        await _session.Dispatch(async () =>
        {
            var models = new[]
            {
                new TurnInlayModelOption("openai", "gpt-5-codex", "GPT-5 Codex", Array.Empty<string>(), true)
                {
                    ProviderName = "OpenAI",
                },
                new TurnInlayModelOption("openai", "gpt-5.5", "GPT-5.5", ["low", "high"], true)
                {
                    ProviderName = "OpenAI",
                },
            };
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                AvailableModels = models,
                CurrentModel = new TurnInlayModelSelection("openai", "gpt-5.5", "low"),
                AvailableVariants = ["low", "high"],
                CurrentVariant = "low",
            };
            var control = new AgentSessionView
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

            var runTargetButton = control.FindControl<Button>("RunTargetButton");
            Assert.NotNull(runTargetButton);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text == "OpenAI · GPT-5.5 · low");

            FlyoutBase.ShowAttachedFlyout(runTargetButton!);
            await WaitForLayoutAsync(2);

            var providerPicker = control.FindControl<ComboBox>("ProviderPicker");
            var modelPicker = control.FindControl<ComboBox>("ModelPicker");
            var variantPicker = control.FindControl<ComboBox>("VariantPicker");
            var runTargetFlyoutBorder = control.FindControl<Border>("RunTargetFlyoutBorder");

            Assert.NotNull(providerPicker);
            Assert.NotNull(modelPicker);
            Assert.NotNull(variantPicker);
            Assert.NotNull(runTargetFlyoutBorder);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerRunTargetFlyoutWidth"), runTargetFlyoutBorder!.Width);
            Assert.Equal(ReadResource<Thickness>(control, "AgentSessionViewComposerRunTargetFlyoutPadding"), runTargetFlyoutBorder.Padding);
            Assert.Equal(ReadResource<CornerRadius>(control, "AgentSessionViewSelectorCornerRadius"), runTargetFlyoutBorder.CornerRadius);
            AssertBrushColor(runTargetFlyoutBorder.Background, "#171C25", "Run target flyout background");
            AssertBrushColor(runTargetFlyoutBorder.BorderBrush, "#26303D", "Run target flyout border");
            Assert.Equal("openai", ReadProperty<string>(providerPicker!.SelectedItem!, "ProviderId"));
            Assert.Equal("gpt-5.5", ((TurnInlayModelOption)modelPicker!.SelectedItem!).ModelId);
            Assert.Equal("low", ReadProperty<string>(variantPicker!.SelectedItem!, "Variant"));

            FlyoutBase.GetAttachedFlyout(runTargetButton!)?.Hide();
            await WaitForLayoutAsync(2);

            Assert.Null(fakeSession.LastSelectedModel);
            Assert.Equal(0, fakeSession.SetVariantAsyncCallCount);
            Assert.Equal(new TurnInlayModelSelection("openai", "gpt-5.5", "low"), fakeSession.Capabilities.CurrentModel);
            Assert.Equal("low", fakeSession.Capabilities.CurrentVariant);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text == "OpenAI · GPT-5.5 · low");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }
}
