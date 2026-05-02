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
using OpenCodeAvalonia.Core;
using ShapeEllipse = Avalonia.Controls.Shapes.Ellipse;
using ShapePath = Avalonia.Controls.Shapes.Path;

namespace OpenCodeAvalonia.Controls.Tests;

public sealed class OpenCodeControlTests : IDisposable
{
    // Large enough to exceed render-cache capacity and cover every mixed part type without repeating equivalent rows thousands of times.
    private const int HugeMixedTranscriptMessageCount = 640;
    private const int HugeMixedTranscriptScrollStepCount = 24;

    private readonly HeadlessUnitTestSession _session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApp));

    public void Dispose()
    {
        _session.Dispose();
    }

    [Fact]
    public void XamlHelperImplementationTypesAreNotExportedPublicApi()
    {
        var assembly = typeof(OpenCodeControl).Assembly;
        string[] helperNames =
        [
            "MessageSideActionPanel",
            "MessageHorizontalAlignmentConverter",
            "MessageRoleForegroundConverter",
            "PositiveCountVisibilityConverter",
            "SyntaxTokenForegroundConverter",
        ];

        foreach (var helperName in helperNames)
        {
            var type = assembly.GetType($"OpenCodeAvalonia.Controls.{helperName}");

            Assert.NotNull(type);
            Assert.False(type!.IsPublic);
            Assert.DoesNotContain(assembly.GetExportedTypes(), exported => exported.FullName == type.FullName);
        }
    }

    [Fact]
    public void ControlsPublicExportSurfaceMatchesAllowlist()
    {
        var exported = typeof(OpenCodeControl).Assembly
            .GetExportedTypes()
            .Where(type => type.FullName?.StartsWith("OpenCodeAvalonia.Controls.", StringComparison.Ordinal) == true)
            .Select(type => type.FullName)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            [
                "OpenCodeAvalonia.Controls.OpenCodeControl",
                "OpenCodeAvalonia.Controls.OpenCodeControl+OpenCodeApprovalRequestedEventArgs",
                "OpenCodeAvalonia.Controls.OpenCodeControl+OpenCodeErrorRaisedEventArgs",
                "OpenCodeAvalonia.Controls.OpenCodeControl+OpenCodeExternalOpenRequestedEventArgs",
                "OpenCodeAvalonia.Controls.OpenCodeControl+OpenCodeMessageInvokedEventArgs",
                "OpenCodeAvalonia.Controls.OpenCodeControl+OpenCodeSessionNavigationRequestedEventArgs",
                "OpenCodeAvalonia.Controls.OpenCodeControl+OpenCodeSessionStateChangedEventArgs",
            ],
            exported);
    }

    [Fact]
    public void SyntheticTranscriptProjectionKeysPreserveGeneratedValues()
    {
        Assert.Equal("oca-working:work:pre", OpenCodeTranscriptProjectionKeys.CreateWorkingMessageId("work", OpenCodeTranscriptProjectionKeys.SpanPre));
        Assert.Equal("oca-compacted:work", OpenCodeTranscriptProjectionKeys.CreateCompactionSummaryMessageId("work"));
        Assert.Equal("oca-original-prompt:work", OpenCodeTranscriptProjectionKeys.CreateOriginalPromptMessageId("work"));
        Assert.Equal("v1:working|message:msg", OpenCodeTranscriptProjectionKeys.CreateWorkingExpansionKey("msg"));
        Assert.Equal("v1:compaction-summary|message:msg", OpenCodeTranscriptProjectionKeys.CreateCompactionSummaryExpansionKey("msg"));
        Assert.Equal("v1:generated-context|message:msg|part:2", OpenCodeTranscriptProjectionKeys.CreateGeneratedContextExpansionKey("msg", 2));
        Assert.Equal("v1:reasoning|message:msg|part:3", OpenCodeTranscriptProjectionKeys.CreateReasoningExpansionKey("msg", 3));
        Assert.Equal("v1:tool|message:msg|call:call-1", OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey("msg", "call-1"));
        Assert.Equal("v1:tool|message:unknown|ordinal:4|hash:abcdef", OpenCodeTranscriptProjectionKeys.CreateToolOrdinalExpansionKey(string.Empty, 4, "abcdef"));
        Assert.Equal("msg:working", OpenCodeTranscriptProjectionKeys.CreateWorkingBlockKey("msg"));
        Assert.Equal("msg:compaction-summary", OpenCodeTranscriptProjectionKeys.CreateCompactionSummaryBlockKey("msg"));
        Assert.Equal("msg:generated-context:2", OpenCodeTranscriptProjectionKeys.CreateGeneratedContextBlockKey("msg", 2));
        Assert.Equal("msg:text:2", OpenCodeTranscriptProjectionKeys.CreateTextBlockKey("msg", 2));
        Assert.Equal("msg:reasoning:2", OpenCodeTranscriptProjectionKeys.CreateReasoningBlockKey("msg", 2));
        Assert.Equal("msg:original-prompt", OpenCodeTranscriptProjectionKeys.CreateOriginalPromptBlockKey("msg"));
        Assert.Equal("msg:compaction:2", OpenCodeTranscriptProjectionKeys.CreateCompactionBlockKey("msg", 2));
        Assert.Equal("msg:child:ses", OpenCodeTranscriptProjectionKeys.CreateChildSessionBlockKey("msg", "ses"));
        Assert.Equal("msg:file:2", OpenCodeTranscriptProjectionKeys.CreateFileBlockKey("msg", 2));
        Assert.Equal("msg:protocol-notice", OpenCodeTranscriptProjectionKeys.CreateProtocolNoticeBlockKey("msg"));
        Assert.Equal("Projection", OpenCodeTranscriptProjectionKeys.DisplayOnlyFallbackDiagnosticKey);
        Assert.Equal("Display-only fallback prompt projected from archived/source content; not a real runtime message.", OpenCodeTranscriptProjectionKeys.DisplayOnlyFallbackDiagnosticValue);
        Assert.Equal("copy-reasoning", OpenCodeTranscriptProjectionKeys.CopyReasoningAction);
        Assert.Equal("copy-tool-input", OpenCodeTranscriptProjectionKeys.CopyToolInputAction);
        Assert.Equal("copy-tool-output", OpenCodeTranscriptProjectionKeys.CopyToolOutputAction);
        Assert.Equal("copy-tool-error", OpenCodeTranscriptProjectionKeys.CopyToolErrorAction);
    }

    [Fact]
    public void ControlAdvancedEscapeHatchesAreEditorBrowsableAdvanced()
    {
        AssertEditorBrowsable(typeof(OpenCodeControl).GetField(nameof(OpenCodeControl.SessionProperty))!, EditorBrowsableState.Advanced);
        AssertEditorBrowsable(typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.Session))!, EditorBrowsableState.Advanced);
        AssertEditorBrowsable(
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.StageContextAsync), [typeof(OpenCodeStagedContext), typeof(CancellationToken)])!,
            EditorBrowsableState.Advanced);
    }

    [Fact]
    public void ControlMainlineApiRemainsEditorBrowsableByDefault()
    {
        MemberInfo[] members =
        [
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.RuntimeConfiguration))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.AllowUserInput))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.PlaceholderText))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.HeaderTitle))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.HeaderContent))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.FooterContent))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.StorageRoot))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.PersistenceOptions))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.HostBridge))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.RoutePendingRequestsToHostBridge))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.DiagnosticsEnabled))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.FeatureToggles))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.ActiveSessionId))!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.StartAsync))!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.ShutdownAsync))!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.ResetAsync))!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.SubmitPromptAsync), [typeof(string), typeof(CancellationToken)])!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.AppendVisibleContextAsync), [typeof(OpenCodeVisibleContext), typeof(CancellationToken)])!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.CancelCurrentRunAsync))!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.RetryLastTurnAsync))!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.FocusComposer))!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.SetModelAsync), [typeof(OpenCodeModelSelection), typeof(CancellationToken)])!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.SetVariantAsync), [typeof(string), typeof(CancellationToken)])!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.SetAgentAsync), [typeof(string), typeof(CancellationToken)])!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.ExecuteCommandAsync), [typeof(OpenCodeCommandInvocation), typeof(CancellationToken)])!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.ExecuteShellCommandAsync), [typeof(OpenCodeShellCommandInvocation), typeof(CancellationToken)])!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.ExecuteRuntimeActionAsync), [typeof(OpenCodeRuntimeActionKind), typeof(CancellationToken)])!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.RecallCompactedRangeAsync), [typeof(OpenCodeCompactionRangeReference), typeof(CancellationToken)])!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.ExportSessionSnapshotAsync))!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.ImportSessionSnapshotAsync), [typeof(OpenCodeSessionSnapshot), typeof(CancellationToken)])!,
            typeof(OpenCodeControl).GetEvent(nameof(OpenCodeControl.PromptSubmitted))!,
            typeof(OpenCodeControl).GetEvent(nameof(OpenCodeControl.CancelRequested))!,
            typeof(OpenCodeControl).GetEvent(nameof(OpenCodeControl.ExternalOpenRequested))!,
            typeof(OpenCodeControl).GetEvent(nameof(OpenCodeControl.SessionStateChanged))!,
            typeof(OpenCodeControl).GetEvent(nameof(OpenCodeControl.MessageInvoked))!,
            typeof(OpenCodeControl).GetEvent(nameof(OpenCodeControl.ApprovalRequested))!,
            typeof(OpenCodeControl).GetEvent(nameof(OpenCodeControl.SessionNavigationRequested))!,
            typeof(OpenCodeControl).GetEvent(nameof(OpenCodeControl.ErrorRaised))!,
        ];

        foreach (var member in members)
        {
            Assert.Null(member.GetCustomAttribute<EditorBrowsableAttribute>());
        }
    }

    [Fact]
    public async Task ControlRendersBaselineTranscriptApprovalAndToolState()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateBaseline();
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

            window.Show();
            await Task.Delay(50);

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
    [Trait("Risk", "TranscriptRendering")]
    public async Task ControlScrollSurfacesReserveScrollbarGutters()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongTranscriptWithMarkdownTail(20);
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 520,
                Height = 420,
                Content = control,
            };

            window.Show();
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
                () => control.GetVisualDescendants()
                    .OfType<ScrollViewer>()
                    .Any(viewer => viewer.HorizontalScrollBarVisibility == ScrollBarVisibility.Auto
                        && viewer.VerticalScrollBarVisibility == ScrollBarVisibility.Disabled),
                TimeSpan.FromSeconds(2));

            var codeScrollViewer = control.GetVisualDescendants()
                .OfType<ScrollViewer>()
                .FirstOrDefault(viewer => viewer.HorizontalScrollBarVisibility == ScrollBarVisibility.Auto
                    && viewer.VerticalScrollBarVisibility == ScrollBarVisibility.Disabled);
            Assert.NotNull(codeScrollViewer);
            Assert.False(codeScrollViewer!.AllowAutoHide);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "ControlRichSurface")]
    public async Task ControlShowsThinRichSurfacesAndRespectsToggles()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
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

            window.Show();
            await Task.Delay(75);

            var runTargetButton = control.FindControl<Button>("RunTargetButton");
            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            var contextSize = control.FindControl<TextBlock>("ContextSizeTextBlock");

            Assert.NotNull(runTargetButton);
            Assert.NotNull(transcript);
            Assert.NotNull(contextSize);
            Assert.True(runTargetButton!.IsVisible);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text == "OpenAI/GPT 5.4 Mini Fast/balanced");
            Assert.Equal("Context 4.1K (1%)", contextSize!.Text);
            var richMessage = ((IEnumerable<object>)transcript!.ItemsSource!).Single();
            Assert.True(ReadBoolProperty(richMessage, "HasReasoning"));
            Assert.True(ReadBoolProperty(richMessage, "HasCompactionMarkers"));
            Assert.True(ReadBoolProperty(richMessage, "HasDiagnostics"));
            Assert.True(ReadBoolProperty(richMessage, "CanCopy"));

            control.FeatureToggles = new OpenCodeFeatureToggles
            {
                ShowModelPicker = false,
                ShowVariantPicker = false,
                ShowReasoning = false,
                ShowCompactionMarkers = false,
                ShowDiagnostics = false,
                ShowMessageActions = false,
            };

            await WaitForLayoutAsync(2);

            Assert.False(runTargetButton.IsVisible);
            richMessage = ((IEnumerable<object>)transcript.ItemsSource!).Single();
            Assert.False(ReadBoolProperty(richMessage, "HasReasoning"));
            Assert.False(ReadBoolProperty(richMessage, "HasCompactionMarkers"));
            Assert.False(ReadBoolProperty(richMessage, "HasDiagnostics"));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Copy message");
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => button.IsVisible && button.Name == "DiagnosticsFooterButton");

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

            window.Show();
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

            window.Show();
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

            window.Show();
            await WaitForLayoutAsync(2);

            Assert.Equal(new Thickness(8, 7), ReadResource<Thickness>(control, "OpenCodeControlCommandRowPadding"));
            Assert.Equal(new Thickness(0, 0, 6, 6), ReadResource<Thickness>(control, "OpenCodeControlComposerControlMargin"));
            Assert.Equal(new Thickness(0, 0, 0, 3), ReadResource<Thickness>(control, "OpenCodeControlDiagnosticsItemMargin"));
            Assert.Equal(8, ReadResource<double>(control, "OpenCodeControlToolbarInlineGap"));

            Assert.Equal(ReadResource<Thickness>(control, "OpenCodeControlErrorCardPadding"), control.FindControl<Border>("ErrorCard")!.Padding);
            Assert.Equal(ReadResource<Thickness>(control, "OpenCodeControlComposerCardPadding"), control.FindControl<Border>("CommandPaletteCard")!.Padding);
            Assert.Equal(ReadResource<Thickness>(control, "OpenCodeControlComposerSuggestionPadding"), control.FindControl<Border>("ComposerSuggestionCard")!.Padding);
            Assert.Equal(ReadResource<Thickness>(control, "OpenCodeControlComposerControlMargin"), control.FindControl<Button>("RunTargetButton")!.Margin);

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
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = width,
                Height = height,
                Content = control,
            };

            window.Show();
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
            var commandButton = control.FindControl<Button>("CommandPaletteButton");
            Assert.NotNull(composer);
            Assert.NotNull(attachButton);
            Assert.NotNull(submitButton);
            Assert.NotNull(commandButton);
            AssertContainedInControl(GetBoundsRelativeTo(composer!, control), control, "composer text box");
            AssertContainedInControl(GetBoundsRelativeTo(attachButton!, control), control, "attach button");
            AssertContainedInControl(GetBoundsRelativeTo(submitButton!, control), control, "submit button");
            AssertContainedInControl(GetBoundsRelativeTo(commandButton!, control), control, "command palette button");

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

            window.Show();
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
                new OpenCodeTodoItem("Inspect contracts", OpenCodeTodoStatus.InProgress, OpenCodeTodoPriority.High)
                {
                    RawStatus = "in_progress",
                    RawPriority = "high",
                },
                new OpenCodeTodoItem("Run focused tests", OpenCodeTodoStatus.Completed, OpenCodeTodoPriority.Medium),
                new OpenCodeTodoItem("Investigate unknown", OpenCodeTodoStatus.Unknown, OpenCodeTodoPriority.Unknown)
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

            window.Show();
            await Task.Delay(75);

            var panel = control.FindControl<Border>("TaskProgressPanel");
            Assert.NotNull(panel);
            Assert.True(panel!.IsVisible);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text == "Task progress");
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text == "Inspect contracts");
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text == "Active");
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text == "Done");
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text == "blocked");
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => button.IsVisible && Equals(button.Content, "Complete"));
            Assert.Empty(panel.GetVisualDescendants().OfType<Button>().Where(button => button.IsVisible));
            Assert.Empty(panel.GetVisualDescendants().OfType<CheckBox>().Where(checkBox => checkBox.IsVisible));
            Assert.Empty(panel.GetVisualDescendants().OfType<TextBox>().Where(textBox => textBox.IsVisible));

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
            unsupported.TodoItems = [new OpenCodeTodoItem("Hidden", OpenCodeTodoStatus.Pending, OpenCodeTodoPriority.Low)];
            var unsupportedControl = new OpenCodeControl { Session = unsupported };
            var disabled = FakeSession.CreateRich();
            disabled.TodoItems = [new OpenCodeTodoItem("Hidden", OpenCodeTodoStatus.Pending, OpenCodeTodoPriority.Low)];
            disabled.Capabilities = disabled.Capabilities with { SupportsTaskProgress = true, TodoItems = disabled.TodoItems };
            var disabledControl = new OpenCodeControl
            {
                Session = disabled,
                FeatureToggles = OpenCodeFeatureToggles.Default with { ShowTaskProgress = false },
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
            await WaitForLayoutAsync(2);

            Assert.False(unsupportedControl.FindControl<Border>("TaskProgressPanel")!.IsVisible);
            Assert.False(disabledControl.FindControl<Border>("TaskProgressPanel")!.IsVisible);

            window.Close();
            await unsupported.DisposeAsync();
            await disabled.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerToolbarPlacesAttachLeftAndRunTargetBeforeStop()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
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

            window.Show();
            await Task.Delay(75);

            var attachButton = control.FindControl<Button>("AttachButton");
            var runTargetButton = control.FindControl<Button>("RunTargetButton");
            var cancelButton = control.FindControl<Button>("CancelButton");
            var submitButton = control.FindControl<Button>("SubmitButton");

            Assert.NotNull(attachButton);
            Assert.NotNull(runTargetButton);
            Assert.NotNull(cancelButton);
            Assert.NotNull(submitButton);

            var attachPoint = attachButton!.TranslatePoint(new Point(0, 0), control);
            var runTargetPoint = runTargetButton!.TranslatePoint(new Point(0, 0), control);
            var cancelPoint = cancelButton!.TranslatePoint(new Point(0, 0), control);
            var submitPoint = submitButton!.TranslatePoint(new Point(0, 0), control);

            Assert.NotNull(attachPoint);
            Assert.NotNull(runTargetPoint);
            Assert.NotNull(cancelPoint);
            Assert.NotNull(submitPoint);

            Assert.True(attachPoint!.Value.X < runTargetPoint!.Value.X);
            Assert.True(runTargetPoint.Value.X + runTargetButton.Bounds.Width <= cancelPoint!.Value.X + 20);
            Assert.True(cancelPoint.Value.X < submitPoint!.Value.X);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerShowsAgentSelectorBeforeRunTargetSelector()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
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

            window.Show();
            await Task.Delay(75);

            var agentPicker = control.FindControl<ComboBox>("AgentPicker");
            var runTargetButton = control.FindControl<Button>("RunTargetButton");

            Assert.NotNull(agentPicker);
            Assert.NotNull(runTargetButton);
            Assert.True(agentPicker!.IsVisible);
            Assert.True(runTargetButton!.IsVisible);
            Assert.Equal(2, ((IEnumerable<object>)agentPicker.ItemsSource!).Count());
            Assert.Equal("build", Assert.IsType<OpenCodeAgentOption>(agentPicker.SelectedItem).Name);

            var planAgent = ((IEnumerable<object>)agentPicker.ItemsSource!)
                .Cast<OpenCodeAgentOption>()
                .Single(agent => agent.Name == "plan");
            agentPicker.SelectedItem = planAgent;
            await Task.Delay(100);

            Assert.Equal("plan", fakeSession.LastSelectedAgent);
            var agentPoint = agentPicker.TranslatePoint(new Point(0, 0), control);
            var runTargetPoint = runTargetButton.TranslatePoint(new Point(0, 0), control);
            Assert.NotNull(agentPoint);
            Assert.NotNull(runTargetPoint);
            Assert.True(agentPoint!.Value.X < runTargetPoint!.Value.X);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerExecutesSlashAndShellCommandsThroughRuntimeSeams()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(composer);

            composer!.Text = "/review branch";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await Task.Delay(100);

            Assert.NotNull(fakeSession.LastCommandInvocation);
            Assert.Equal("review", fakeSession.LastCommandInvocation!.Name);
            Assert.Equal("branch", fakeSession.LastCommandInvocation.Arguments);
            Assert.Equal(string.Empty, composer.Text);

            composer.Text = "!dotnet test";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await Task.Delay(100);

            Assert.NotNull(fakeSession.LastShellCommandInvocation);
            Assert.Equal("dotnet test", fakeSession.LastShellCommandInvocation!.Command);
            Assert.Equal(string.Empty, composer.Text);

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerBuildsStructuredPromptPartsForAgentAndFileMentions()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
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
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(composer);

            window.Show();
            await Task.Delay(75);

            composer!.Text = "@OpenCodeControl";
            composer.CaretIndex = composer.Text.Length;
            await Task.Delay(200);

            var suggestions = control.FindControl<ItemsControl>("ComposerSuggestionItems");
            var suggestionCard = control.FindControl<Border>("ComposerSuggestionCard");
            Assert.NotNull(suggestions);
            Assert.NotNull(suggestionCard);
            Assert.NotNull(suggestions!.ItemsSource);
            Assert.NotEmpty((IEnumerable<object>)suggestions.ItemsSource!);
            Assert.True(suggestionCard!.IsVisible);

            var suggestionPoint = suggestionCard.TranslatePoint(new Point(0, 0), control);
            var composerPoint = composer.TranslatePoint(new Point(0, 0), control);
            Assert.NotNull(suggestionPoint);
            Assert.NotNull(composerPoint);
            Assert.True(suggestionPoint!.Value.Y < composerPoint!.Value.Y);

            var tab = new KeyEventArgs
            {
                RoutedEvent = InputElement.KeyDownEvent,
                Key = Key.Tab,
                KeyModifiers = KeyModifiers.None,
            };
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, tab);
            Assert.True(tab.Handled);
            Assert.StartsWith("@src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs", composer.Text, StringComparison.Ordinal);

            composer.Text = $"Ask @explore to inspect {composer.Text}";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await Task.Delay(100);

            Assert.NotNull(fakeSession.LastPromptSubmission);
            Assert.Contains(fakeSession.LastPromptSubmission!.Parts, part => part is OpenCodePromptAgentMentionPart agent && agent.AgentName == "explore");
            Assert.Contains(fakeSession.LastPromptSubmission.Parts, part => part is OpenCodePromptFilePart file && file.SourcePath == "src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerNavigatesSelectedSuggestionsAndAppliesSelectedCommand()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                AvailableCommands =
                [
                    new OpenCodeCommandOption("review", "Review changes", OpenCodeCommandSource.RuntimeCommand)
                    {
                        RunsAsSubtask = true,
                        Agent = "build",
                        Hints = ["$ARGUMENTS"],
                    },
                    new OpenCodeCommandOption("test", "Run tests", OpenCodeCommandSource.RuntimeCommand),
                ],
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");

            window.Show();
            await Task.Delay(75);
            composer!.Text = "/";
            composer.CaretIndex = composer.Text.Length;
            await Task.Delay(75);

            var suggestions = control.FindControl<ItemsControl>("ComposerSuggestionItems");
            var rows = ((IEnumerable<object>)suggestions!.ItemsSource!).ToArray();
            Assert.Equal(2, rows.Length);
            Assert.True(ReadBoolProperty(rows[0], "IsSelected"));
            Assert.Contains("runs as subtask", ReadStringProperty(rows[0], "MetadataText"), StringComparison.OrdinalIgnoreCase);

            var down = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Down };
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, down);
            Assert.True(down.Handled);
            rows = ((IEnumerable<object>)suggestions.ItemsSource!).ToArray();
            Assert.True(ReadBoolProperty(rows[1], "IsSelected"));
            Assert.Contains("Selected composer suggestion", ReadStringProperty(rows[1], "AutomationName"), StringComparison.Ordinal);

            var enter = CreateEnterKeyArgs(KeyModifiers.None);
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, enter);
            Assert.True(enter.Handled);
            Assert.StartsWith("/test ", composer.Text, StringComparison.Ordinal);
            Assert.Null(fakeSession.LastCommandInvocation);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerShowsRuntimeActionsAsBuiltinSlashCommands()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsRuntimeActions = true,
                RuntimeActions = [new OpenCodeRuntimeActionOption(OpenCodeRuntimeActionKind.Compact, "Compact")],
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");

            window.Show();
            await Task.Delay(75);
            composer!.Text = "/sum";
            composer.CaretIndex = composer.Text.Length;
            await Task.Delay(75);

            var suggestions = control.FindControl<ItemsControl>("ComposerSuggestionItems");
            var rows = ((IEnumerable<object>)suggestions!.ItemsSource!).ToArray();
            Assert.Single(rows);
            Assert.Equal("/compact", ReadStringProperty(rows[0], "Shortcut"));
            Assert.Equal("Session action", ReadStringProperty(rows[0], "KindText"));
            Assert.DoesNotContain(rows, row => ReadStringProperty(row, "KindText") == "ControlBuiltin");
            Assert.Contains("/summarize", ReadStringProperty(rows[0], "MetadataText"), StringComparison.OrdinalIgnoreCase);

            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await Task.Delay(100);

            Assert.Equal(OpenCodeRuntimeActionKind.Compact, fakeSession.LastRuntimeAction);
            Assert.Null(fakeSession.LastCommandInvocation);
            Assert.Equal(string.Empty, composer.Text);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerClearsExactRuntimeActionSlashCommandBeforeActionCompletes()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsRuntimeActions = true,
                RuntimeActions = [new OpenCodeRuntimeActionOption(OpenCodeRuntimeActionKind.Compact, "Compact")],
            };
            fakeSession.RuntimeActionRelease = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");

            window.Show();
            await Task.Delay(75);
            composer!.Text = "/compact";
            composer.CaretIndex = composer.Text.Length;

            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => fakeSession.LastRuntimeAction == OpenCodeRuntimeActionKind.Compact, TimeSpan.FromSeconds(2));

            Assert.Equal(string.Empty, composer.Text);
            fakeSession.RuntimeActionRelease.SetResult(true);
            await Task.Delay(75);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerExecutesNewAsControlOwnedBuiltinCommand()
    {
        await _session.Dispatch(async () =>
        {
            var firstSession = FakeSession.CreatePowerUser();
            var startConfigurations = new List<OpenCodeRuntimeConfiguration>();
            var control = new OpenCodeControl
            {
                RuntimeConfiguration = new OpenCodeRuntimeConfiguration
                {
                    WorkspacePath = "C:/repo",
                    ExistingSessionId = "ses-existing",
                },
                StorageRoot = "C:/storage",
                PersistenceOptions = new OpenCodePersistenceOptions
                {
                    Enabled = true,
                    AutosaveEnabled = true,
                    MaxAutosaveSnapshots = 3,
                },
            };
            SetNonPublicField(
                control,
                "_startBuiltInSessionAsync",
                new Func<OpenCodeRuntimeConfiguration, string?, OpenCodePersistenceOptions, CancellationToken, Task<IOpenCodeSession>>((configuration, _, _, _) =>
                {
                    startConfigurations.Add(configuration);
                    return Task.FromResult<IOpenCodeSession>(firstSession);
                }));
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var attachments = control.FindControl<ItemsControl>("ComposerAttachmentItems");
            var suggestions = control.FindControl<ItemsControl>("ComposerSuggestionItems");

            window.Show();
            await control.StartAsync();
            await Task.Delay(75);
            composer!.Text = "/";
            composer.CaretIndex = composer.Text.Length;
            AddComposerAttachmentsForTest(control, [new OpenCodePromptAttachment("file:///C:/repo/README.md", "text/markdown", "README.md")]);
            await Task.Delay(75);

            var rows = ((IEnumerable<object>)suggestions!.ItemsSource!).ToArray();
            var newRow = rows.Single(row => ReadStringProperty(row, "Shortcut") == "/new");
            Assert.Equal("Control", ReadStringProperty(newRow, "KindText"));
            Assert.DoesNotContain(rows, row => ReadStringProperty(row, "KindText") == "ControlBuiltin");
            Assert.Contains("fresh", ReadStringProperty(newRow, "MetadataText"), StringComparison.OrdinalIgnoreCase);
            Assert.True(attachments!.IsVisible);

            composer.Text = "/new";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => firstSession.StartNewConversationAsyncCallCount == 1, TimeSpan.FromSeconds(2));
            await Task.Delay(75);

            Assert.Equal("ses-existing", startConfigurations[0].ExistingSessionId);
            Assert.Single(startConfigurations);
            Assert.Equal("ses-existing", control.RuntimeConfiguration!.ExistingSessionId);
            Assert.True(control.RuntimeConfiguration.RestoreLatestAutosaveOnStart);
            Assert.Null(control.ActiveSessionId);
            Assert.Equal(0, firstSession.DisposeAsyncCallCount);
            Assert.Null(firstSession.LastCommandInvocation);
            Assert.Null(firstSession.LastRuntimeAction);
            Assert.Empty(firstSession.Messages);
            Assert.Equal(string.Empty, composer.Text);
            Assert.False(attachments.IsVisible);

            window.Close();
            await control.ResetAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerFallsBackToPromptForUnknownDisabledOrHiddenSlashAndShellText()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsRuntimeActions = true,
                RuntimeActions =
                [
                    new OpenCodeRuntimeActionOption(OpenCodeRuntimeActionKind.Compact, "Compact"),
                    new OpenCodeRuntimeActionOption(OpenCodeRuntimeActionKind.Redo, "Redo") { DisabledReason = "Nothing to redo" },
                ],
                AvailableCommands =
                [
                    new OpenCodeCommandOption("disabled", "Disabled command", OpenCodeCommandSource.RuntimeCommand) { DisabledReason = "Policy" },
                ],
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var suggestions = control.FindControl<ItemsControl>("ComposerSuggestionItems");

            composer!.Text = "/";
            composer.CaretIndex = composer.Text.Length;
            await Task.Delay(75);

            var rows = ((IEnumerable<object>)suggestions!.ItemsSource!).ToArray();
            Assert.DoesNotContain(rows, row => ReadStringProperty(row, "Shortcut") == "/disabled");
            Assert.DoesNotContain(rows, row => ReadStringProperty(row, "Shortcut") == "/redo");
            Assert.DoesNotContain(rows, row => ReadStringProperty(row, "Shortcut") == "/new");

            composer.Text = "/new";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await Task.Delay(100);

            Assert.Equal("/new", fakeSession.LastSubmittedText);
            Assert.Null(fakeSession.LastCommandInvocation);

            composer.Text = "/notacommand hello";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await Task.Delay(100);

            Assert.Equal("/notacommand hello", fakeSession.LastSubmittedText);
            Assert.Null(fakeSession.LastCommandInvocation);

            composer.Text = "/redo";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await Task.Delay(100);

            Assert.Equal("/redo", fakeSession.LastSubmittedText);
            Assert.Null(fakeSession.LastCommandInvocation);
            Assert.Null(fakeSession.LastRuntimeAction);

            composer.Text = "/compact now";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await Task.Delay(100);

            Assert.Equal("/compact now", fakeSession.LastSubmittedText);
            Assert.Null(fakeSession.LastRuntimeAction);

            control.FeatureToggles = OpenCodeFeatureToggles.Default with { ShowSlashCommands = false, ShowShellCommands = false };
            composer.Text = "/disabled still prompt";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await Task.Delay(100);
            Assert.Equal("/disabled still prompt", fakeSession.LastSubmittedText);

            composer.Text = "!dotnet test";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await Task.Delay(100);
            Assert.Equal("!dotnet test", fakeSession.LastSubmittedText);
            Assert.Null(fakeSession.LastShellCommandInvocation);

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CommandPaletteOpensWithCtrlPAndInvokesControlLocalRuntimeActions()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRichWithActiveTool();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsRuntimeActions = true,
                RuntimeActions = [new OpenCodeRuntimeActionOption(OpenCodeRuntimeActionKind.Compact, "Compact")],
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");

            window.Show();
            await Task.Delay(75);
            composer!.Focus();

            var paletteKey = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.P, KeyModifiers = KeyModifiers.Control };
            InvokeNonPublicHandler(control, "OnControlKeyDown", control, paletteKey);
            Assert.True(paletteKey.Handled);

            var palette = control.FindControl<Border>("CommandPaletteCard");
            var paletteItems = control.FindControl<ItemsControl>("CommandPaletteItems");
            Assert.NotNull(palette);
            Assert.NotNull(paletteItems);
            Assert.True(palette!.IsVisible);
            var rows = ((IEnumerable<object>)paletteItems!.ItemsSource!).ToArray();
            Assert.Contains(rows, row => ReadStringProperty(row, "Title") == "Compact session");

            var compactRow = rows.Single(row => ReadStringProperty(row, "Title") == "Compact session");
            InvokeNonPublicHandler(control, "OnCommandPaletteItemClick", new Button { CommandParameter = compactRow }, new Avalonia.Interactivity.RoutedEventArgs());
            await Task.Delay(100);

            Assert.Equal(OpenCodeRuntimeActionKind.Compact, fakeSession.LastRuntimeAction);
            Assert.Null(fakeSession.LastCommandInvocation);
            Assert.False(palette.IsVisible);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CommandPaletteOpensFromRoutedCtrlPWithComposerAndControlFocus()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var palette = control.FindControl<Border>("CommandPaletteCard");

            window.Show();
            await Task.Delay(75);

            composer!.Focus();
            var composerKey = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.P, KeyModifiers = KeyModifiers.Control };
            composer.RaiseEvent(composerKey);
            Assert.True(composerKey.Handled);
            Assert.True(palette!.IsVisible);

            control.FindControl<Button>("CloseCommandPaletteButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(25);
            Assert.False(palette.IsVisible);

            var controlKey = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.P, KeyModifiers = KeyModifiers.Control };
            control.RaiseEvent(controlKey);
            Assert.True(controlKey.Handled);
            Assert.True(palette.IsVisible);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CommandPaletteRetryRowIsDisabledWithoutRetryableTurn()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Ready, "Ready");
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(75);
            control.FindControl<Button>("CommandPaletteButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

            var rows = ((IEnumerable<object>)control.FindControl<ItemsControl>("CommandPaletteItems")!.ItemsSource!).ToArray();
            var retry = rows.Single(row => ReadStringProperty(row, "Title") == "Retry last turn");
            Assert.False(ReadBoolProperty(retry, "IsEnabled"));
            Assert.Contains("No retryable turn", ReadStringProperty(retry, "Description"), StringComparison.Ordinal);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerShowsPassiveCommandHintAndPreservesCommandArguments()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                AvailableCommands =
                [
                    new OpenCodeCommandOption("review", "Review changes", OpenCodeCommandSource.RuntimeCommand)
                    {
                        Hints = ["$ARGUMENTS"],
                        RunsAsSubtask = true,
                    },
                ],
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var suggestions = control.FindControl<ItemsControl>("ComposerSuggestionItems");
            var suggestionCard = control.FindControl<Border>("ComposerSuggestionCard");
            var hintCard = control.FindControl<Border>("ComposerCommandHintCard");

            window.Show();
            await Task.Delay(75);
            composer!.Text = "/rev";
            composer.CaretIndex = composer.Text.Length;
            await Task.Delay(75);

            var rows = ((IEnumerable<object>)suggestions!.ItemsSource!).ToArray();
            Assert.Single(rows);
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            Assert.Equal("/review ", composer.Text);
            Assert.False(suggestionCard!.IsVisible);

            composer.Text = "/review   branch\nwith context";
            composer.CaretIndex = composer.Text.Length;
            await Task.Delay(75);

            Assert.True(hintCard!.IsVisible);
            var tab = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Tab };
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, tab);
            Assert.False(tab.Handled);

            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await Task.Delay(100);

            Assert.NotNull(fakeSession.LastCommandInvocation);
            Assert.Equal("review", fakeSession.LastCommandInvocation!.Name);
            Assert.Equal("  branch\nwith context", fakeSession.LastCommandInvocation.Arguments);
            Assert.Equal(string.Empty, composer.Text);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CommandPaletteFallbackButtonAndControlRowsStayLocal()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRichWithActiveTool();
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(75);

            var fallback = control.FindControl<Button>("CommandPaletteButton");
            Assert.NotNull(fallback);
            fallback!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

            var palette = control.FindControl<Border>("CommandPaletteCard");
            var paletteItems = control.FindControl<ItemsControl>("CommandPaletteItems");
            Assert.True(palette!.IsVisible);
            var rows = ((IEnumerable<object>)paletteItems!.ItemsSource!).ToArray();
            Assert.DoesNotContain(rows, row => ReadStringProperty(row, "KindText") == "RuntimeCommand");

            var cancelRow = rows.Single(row => ReadStringProperty(row, "Title") == "Stop current run");
            InvokeNonPublicHandler(control, "OnCommandPaletteItemClick", new Button { CommandParameter = cancelRow }, new Avalonia.Interactivity.RoutedEventArgs());
            await Task.Delay(100);

            Assert.Equal(1, fakeSession.CancelAsyncCallCount);
            Assert.Null(fakeSession.LastCommandInvocation);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerForwardsCommandFilePartsAndKeepsShellAttachmentsUnconsumed()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");

            window.Show();
            await Task.Delay(75);
            AddComposerAttachmentsForTest(control, new[]
            {
                new OpenCodePromptAttachment("data:image/png;base64,AA==", "image/png", "clip.png"),
            });

            const string mentionDraft = "/review @OpenCodeControl branch";
            composer!.Text = mentionDraft;
            composer.CaretIndex = "/review @OpenCodeControl".Length;
            var suggestions = control.FindControl<ItemsControl>("ComposerSuggestionItems");
            Assert.NotNull(suggestions);
            await WaitUntilAsync(
                () => ((IEnumerable<object>)suggestions!.ItemsSource!).Any(row => ReadStringProperty(row, "Title") == "src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs"),
                TimeSpan.FromSeconds(2));
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Tab });
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => fakeSession.LastCommandInvocation is not null, TimeSpan.FromSeconds(2));

            var commandInvocation = Assert.IsType<OpenCodeCommandInvocation>(fakeSession.LastCommandInvocation);
            Assert.Contains(commandInvocation.FileParts, part => part.SourcePath == "src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs");
            Assert.Contains(commandInvocation.FileParts, part => part.Url.StartsWith("data:image/png", StringComparison.Ordinal));
            await WaitUntilAsync(() => string.Equals(composer.Text, string.Empty, StringComparison.Ordinal), TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => !control.FindControl<ItemsControl>("ComposerAttachmentItems")!.IsVisible, TimeSpan.FromSeconds(2));

            AddComposerAttachmentsForTest(control, new[]
            {
                new OpenCodePromptAttachment("file:///C:/repo/notes.md", "text/plain", "notes.md"),
            });
            composer.Text = "!dotnet test";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => fakeSession.LastShellCommandInvocation is not null, TimeSpan.FromSeconds(2));

            Assert.NotNull(fakeSession.LastShellCommandInvocation);
            Assert.Equal("dotnet test", fakeSession.LastShellCommandInvocation!.Command);
            await WaitUntilAsync(() => !control.FindControl<ItemsControl>("ComposerAttachmentItems")!.IsVisible, TimeSpan.FromSeconds(2));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerHistoryRecallsPromptAndShellDraftsWithoutReplayingAttachments()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            var control = new OpenCodeControl { Session = fakeSession };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(composer);

            composer!.Text = "Explain the plan";
            composer.CaretIndex = composer.Text.Length;
            AddComposerAttachmentsForTest(control, [new OpenCodePromptAttachment("data:image/png;base64,AAAA", "image/png", "clipboard.png")]);
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await Task.Delay(100);

            composer.Text = "!dotnet test";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await Task.Delay(100);

            composer.Text = "current draft";
            composer.CaretIndex = 0;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Up });
            Assert.Equal("!dotnet test", composer.Text);

            composer.CaretIndex = 0;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Up });
            Assert.Equal("Explain the plan", composer.Text);

            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Down });
            Assert.Equal("!dotnet test", composer.Text);

            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Down });
            Assert.Equal("current draft", composer.Text);

            var attachments = control.FindControl<ItemsControl>("ComposerAttachmentItems");
            Assert.False(attachments!.IsVisible);

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerHistorySkipsExecutedRuntimeSlashCommands()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            var control = new OpenCodeControl { Session = fakeSession };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(composer);

            composer!.Text = "/review branch";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await Task.Delay(100);

            Assert.NotNull(fakeSession.LastCommandInvocation);
            Assert.Equal(string.Empty, composer.Text);

            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Up });
            Assert.Equal(string.Empty, composer.Text);

            composer.Text = "normal prompt";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await Task.Delay(100);

            composer.CaretIndex = 0;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Up });
            Assert.Equal("normal prompt", composer.Text);

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerTransactionsPreserveDraftAndAttachmentsOnFailureAndClearOnSuccess()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsRuntimeActions = true,
                RuntimeActions = [new OpenCodeRuntimeActionOption(OpenCodeRuntimeActionKind.Compact, "Compact")],
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var attachmentItems = control.FindControl<ItemsControl>("ComposerAttachmentItems");

            window.Show();
            await Task.Delay(75);

            fakeSession.SubmitException = new InvalidOperationException("prompt failed");
            AddComposerAttachmentsForTest(control, [new OpenCodePromptAttachment("file:///C:/repo/a.txt", "text/plain", "a.txt")]);
            composer!.Text = "prompt draft";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitForLayoutAsync(1);
            Assert.Equal("prompt draft", composer.Text);
            Assert.True(attachmentItems!.IsVisible);

            fakeSession.SubmitException = null;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitForLayoutAsync(1);
            Assert.Equal(string.Empty, composer.Text);
            Assert.False(attachmentItems.IsVisible);

            fakeSession.CommandException = new InvalidOperationException("command failed");
            AddComposerAttachmentsForTest(control, [new OpenCodePromptAttachment("file:///C:/repo/b.txt", "text/plain", "b.txt")]);
            composer.Text = "/review branch";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitForLayoutAsync(1);
            Assert.Equal("/review branch", composer.Text);
            Assert.True(attachmentItems.IsVisible);

            fakeSession.CommandException = null;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitForLayoutAsync(1);
            Assert.Equal(string.Empty, composer.Text);
            Assert.False(attachmentItems.IsVisible);

            fakeSession.ShellException = new InvalidOperationException("shell failed");
            AddComposerAttachmentsForTest(control, [new OpenCodePromptAttachment("file:///C:/repo/c.txt", "text/plain", "c.txt")]);
            composer.Text = "!dotnet test";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitForLayoutAsync(1);
            Assert.Equal("!dotnet test", composer.Text);
            Assert.True(attachmentItems.IsVisible);

            fakeSession.ShellException = null;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitForLayoutAsync(1);
            Assert.Equal(string.Empty, composer.Text);
            Assert.False(attachmentItems.IsVisible);

            fakeSession.RuntimeActionException = new InvalidOperationException("action failed");
            AddComposerAttachmentsForTest(control, [new OpenCodePromptAttachment("file:///C:/repo/d.txt", "text/plain", "d.txt")]);
            composer.Text = "/com";
            composer.CaretIndex = composer.Text.Length;
            await WaitForLayoutAsync(1);
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitForLayoutAsync(1);
            Assert.Equal("/com", composer.Text);
            Assert.True(attachmentItems.IsVisible);

            fakeSession.RuntimeActionException = null;
            composer.Text = "/com";
            composer.CaretIndex = composer.Text.Length;
            await WaitForLayoutAsync(1);
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitForLayoutAsync(1);
            Assert.Equal(string.Empty, composer.Text);
            Assert.False(attachmentItems.IsVisible);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DecisionReviewShowsPendingAndRecentApprovalInteractions()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithApproval("session-a", "approval-a");
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(75);

            var review = control.FindControl<Border>("DecisionReviewCard");
            var reviewItems = control.FindControl<ItemsControl>("DecisionReviewItems");
            Assert.True(review!.IsVisible);
            var rows = ((IEnumerable<object>)reviewItems!.ItemsSource!).ToArray();
            Assert.Contains(rows, row => ReadStringProperty(row, "Status") == "Pending" && ReadStringProperty(row, "Kind") == "Approval");

            var allowButton = control.FindControl<Button>("ApprovalOnceButton");
            allowButton!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);

            rows = ((IEnumerable<object>)reviewItems.ItemsSource!).ToArray();
            Assert.Contains(rows, row => ReadStringProperty(row, "Status") == "Allowed once" && ReadStringProperty(row, "Kind") == "Approval");
            Assert.Equal(OpenCodeApprovalReply.Once, fakeSession.LastApprovalDecision!.Reply);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DecisionReviewRecordsAlwaysAllowRejectAndHostBridgeApprovalOutcomes()
    {
        await _session.Dispatch(async () =>
        {
            var alwaysSession = FakeSession.CreateWithApproval("session-always", "approval-always");
            var alwaysControl = new OpenCodeControl { Session = alwaysSession };
            var alwaysWindow = new Window { Width = 900, Height = 700, Content = alwaysControl };

            alwaysWindow.Show();
            await Task.Delay(75);
            alwaysControl.FindControl<Button>("ApprovalAlwaysButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => alwaysSession.LastApprovalDecision is not null, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => ((IEnumerable<object>)alwaysControl.FindControl<ItemsControl>("DecisionReviewItems")!.ItemsSource!)
                .Any(row => ReadStringProperty(row, "Status") == "Always allowed" && ReadStringProperty(row, "Kind") == "Approval"), TimeSpan.FromSeconds(2));

            var alwaysRows = ((IEnumerable<object>)alwaysControl.FindControl<ItemsControl>("DecisionReviewItems")!.ItemsSource!).ToArray();
            Assert.Contains(alwaysRows, row => ReadStringProperty(row, "Status") == "Always allowed" && ReadStringProperty(row, "Kind") == "Approval");
            Assert.Equal(OpenCodeApprovalReply.Always, alwaysSession.LastApprovalDecision!.Reply);
            alwaysWindow.Close();

            var rejectSession = FakeSession.CreateWithApproval("session-reject", "approval-reject");
            var rejectControl = new OpenCodeControl { Session = rejectSession };
            var rejectWindow = new Window { Width = 900, Height = 700, Content = rejectControl };

            rejectWindow.Show();
            await Task.Delay(75);
            rejectControl.FindControl<Button>("ApprovalRejectButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => rejectSession.LastApprovalDecision is not null, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => ((IEnumerable<object>)rejectControl.FindControl<ItemsControl>("DecisionReviewItems")!.ItemsSource!)
                .Any(row => ReadStringProperty(row, "Status") == "Rejected" && ReadStringProperty(row, "Kind") == "Approval"), TimeSpan.FromSeconds(2));

            var rejectRows = ((IEnumerable<object>)rejectControl.FindControl<ItemsControl>("DecisionReviewItems")!.ItemsSource!).ToArray();
            Assert.Contains(rejectRows, row => ReadStringProperty(row, "Status") == "Rejected" && ReadStringProperty(row, "Kind") == "Approval");
            Assert.Equal(OpenCodeApprovalReply.Reject, rejectSession.LastApprovalDecision!.Reply);
            rejectWindow.Close();

            var bridgeSession = FakeSession.CreateWithApproval("session-bridge", "approval-bridge");
            var hostBridge = new FakeHostBridge();
            var bridgeControl = new OpenCodeControl
            {
                HostBridge = hostBridge,
                RoutePendingRequestsToHostBridge = true,
                Session = bridgeSession,
            };
            var bridgeWindow = new Window { Width = 900, Height = 700, Content = bridgeControl };

            bridgeWindow.Show();
            await hostBridge.WaitForApprovalRequestAsync();
            hostBridge.CompleteApproval(new OpenCodeApprovalDecision("approval-bridge", OpenCodeApprovalReply.Once));
            await WaitUntilAsync(() => bridgeSession.LastApprovalDecision is not null, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => ((IEnumerable<object>)bridgeControl.FindControl<ItemsControl>("DecisionReviewItems")!.ItemsSource!)
                .Any(row => ReadStringProperty(row, "Status") == "Allowed once" && ReadStringProperty(row, "Kind") == "Approval"), TimeSpan.FromSeconds(2));

            var bridgeRows = ((IEnumerable<object>)bridgeControl.FindControl<ItemsControl>("DecisionReviewItems")!.ItemsSource!).ToArray();
            Assert.Contains(bridgeRows, row => ReadStringProperty(row, "Status") == "Allowed once" && ReadStringProperty(row, "Kind") == "Approval");
            Assert.Equal(OpenCodeApprovalReply.Once, bridgeSession.LastApprovalDecision!.Reply);

            bridgeWindow.Close();
            await alwaysSession.DisposeAsync();
            await rejectSession.DisposeAsync();
            await bridgeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PendingQuestionReplacesComposerInputAndKeepsStopAvailable()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithQuestion("session-question", "question-1");
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var attachButton = control.FindControl<Button>("AttachButton");
            var submitButton = control.FindControl<Button>("SubmitButton");
            var stopButton = control.FindControl<Button>("CancelButton");
            var questionCard = control.FindControl<Border>("QuestionCard");
            var suggestions = control.FindControl<Border>("ComposerSuggestionCard");

            window.Show();
            await Task.Delay(75);

            Assert.True(questionCard!.IsVisible);
            Assert.False(composer!.IsVisible);
            Assert.False(attachButton!.IsVisible);
            Assert.False(submitButton!.IsVisible);
            Assert.True(stopButton!.IsVisible);
            Assert.True(stopButton.IsEnabled);

            composer.Text = "/review should not submit";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await Task.Delay(100);
            Assert.Null(fakeSession.LastCommandInvocation);
            Assert.Equal(0, fakeSession.SubmitAsyncCallCount);
            Assert.False(suggestions!.IsVisible);

            var submitQuestion = control.FindControl<Button>("QuestionSubmitButton");
            InvokeNonPublicHandler(control, "OnQuestionSubmitClick", submitQuestion, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            Assert.NotNull(fakeSession.LastQuestionResponse);

            fakeSession.ReplacePendingQuestion("question-2");
            await Task.Delay(75);
            var rejectQuestion = control.FindControl<Button>("QuestionRejectButton");
            InvokeNonPublicHandler(control, "OnQuestionRejectClick", rejectQuestion, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            Assert.Null(fakeSession.PendingQuestion);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PendingQuestionArrivalClearsSuggestionsAndDisablesNormalComposerInput()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var attachButton = control.FindControl<Button>("AttachButton");
            var submitButton = control.FindControl<Button>("SubmitButton");
            var attachments = control.FindControl<ItemsControl>("ComposerAttachmentItems");
            var suggestions = control.FindControl<Border>("ComposerSuggestionCard");

            window.Show();
            await Task.Delay(75);
            AddComposerAttachmentsForTest(control, [new OpenCodePromptAttachment("file:///C:/repo/context.md", "text/markdown", "context.md")]);
            composer!.Text = "/rev";
            composer.CaretIndex = composer.Text.Length;
            await Task.Delay(100);

            Assert.True(composer.IsVisible);
            Assert.True(attachButton!.IsVisible);
            Assert.True(submitButton!.IsVisible);
            Assert.True(attachments!.IsVisible);
            Assert.True(suggestions!.IsVisible);

            fakeSession.ReplacePendingQuestion("question-transition");
            await Task.Delay(100);

            Assert.True(control.FindControl<Border>("QuestionCard")!.IsVisible);
            Assert.False(composer.IsVisible);
            Assert.False(attachButton.IsVisible);
            Assert.False(submitButton.IsVisible);
            Assert.False(attachments.IsVisible);
            Assert.False(suggestions.IsVisible);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DecisionReviewRecordsQuestionSubmitAndDismissWithoutHostBridgePolicyChanges()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithQuestion("session-q", "question-q");
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(75);

            var reviewItems = control.FindControl<ItemsControl>("DecisionReviewItems");
            var rows = ((IEnumerable<object>)reviewItems!.ItemsSource!).ToArray();
            Assert.Contains(rows, row => ReadStringProperty(row, "Status") == "Pending" && ReadStringProperty(row, "Kind") == "Question");

            var submitButton = control.FindControl<Button>("QuestionSubmitButton");
            submitButton!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => fakeSession.LastQuestionResponse is not null, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(
                () => ((IEnumerable<object>)reviewItems.ItemsSource!).Any(row => ReadStringProperty(row, "Status") == "Answered" && ReadStringProperty(row, "Kind") == "Question"),
                TimeSpan.FromSeconds(2));
            rows = ((IEnumerable<object>)reviewItems.ItemsSource!).ToArray();
            Assert.Contains(rows, row => ReadStringProperty(row, "Status") == "Answered" && ReadStringProperty(row, "Kind") == "Question");
            Assert.NotNull(fakeSession.LastQuestionResponse);

            var dismissSession = FakeSession.CreateWithQuestion("session-dismiss", "question-dismiss");
            await control.ResetAsync();
            control.Session = dismissSession;
            await Task.Delay(75);
            var dismissButton = control.FindControl<Button>("QuestionRejectButton");
            dismissButton!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(
                () => ((IEnumerable<object>)reviewItems.ItemsSource!).Any(row => ReadStringProperty(row, "Status") == "Dismissed" && ReadStringProperty(row, "Kind") == "Question"),
                TimeSpan.FromSeconds(2));
            rows = ((IEnumerable<object>)reviewItems.ItemsSource!).ToArray();
            Assert.Contains(rows, row => ReadStringProperty(row, "Status") == "Dismissed" && ReadStringProperty(row, "Kind") == "Question");

            window.Close();
            await fakeSession.DisposeAsync();
            await dismissSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerShowsFileMentionLoadingAndEmptyStates()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            fakeSession.FileMentionOptions = [];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");

            window.Show();
            await Task.Delay(75);
            composer!.Text = "@missing";
            composer.CaretIndex = composer.Text.Length;

            var suggestions = control.FindControl<ItemsControl>("ComposerSuggestionItems");
            await WaitUntilAsync(() => ((IEnumerable<object>)suggestions!.ItemsSource!).Any(row => ReadStringProperty(row, "Title") == "Searching files"), TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => ((IEnumerable<object>)suggestions!.ItemsSource!).Any(row => ReadStringProperty(row, "Title") == "No file matches"), TimeSpan.FromSeconds(2));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ChildSessionAffordancesRaiseHostNavigationRequests()
    {
        await _session.Dispatch(async () =>
        {
            var child = new OpenCodeSessionReference("ses-child", "ses-test", "Child task", "Inspect child", "explore", null, "msg-rich", "call-child");
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages = [fakeSession.Messages[0] with { Parts = fakeSession.Messages[0].Parts.Append(new OpenCodeChildSessionMessagePart(child)).ToArray() }];
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsChildSessions = true, ChildSessions = [child] };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            OpenCodeSessionNavigationRequest? request = null;
            control.SessionNavigationRequested += (_, args) => request = args.Request;

            window.Show();
            await Task.Delay(100);
            var message = Assert.Single(ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages"));
            var childBlock = ReadTranscriptBlocks(message).Single(block => string.Equals(ReadEnumName(block, "Kind"), "ChildSession", StringComparison.Ordinal));
            var open = new Button { CommandParameter = ReadProperty<object>(childBlock, "ChildSession") };
            InvokeNonPublicHandler(control, "OnChildSessionClick", open, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(75);

            Assert.NotNull(request);
            Assert.Equal("ses-child", request!.Target.SessionId);
            Assert.Equal(OpenCodeSessionNavigationDirection.Specific, request.Direction);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PublicCompactionRecallReturnsReadOnlyRangeWithoutAppending()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages = [fakeSession.Messages[0] with { Parts = [new OpenCodeTextMessagePart("Summary"), new OpenCodeCompactionMessagePart(true, true) { MarkerId = "marker-1", TailStartMessageId = "tail-1" }] }];
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsCompactionRecall = true };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);
            var initialMessages = ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages").ToArray();
            var message = Assert.Single(initialMessages);
            var compactionBlock = ReadTranscriptBlocks(message).Single(block => string.Equals(ReadEnumName(block, "Kind"), "Compaction", StringComparison.Ordinal));
            var compaction = ReadProperty<object>(compactionBlock, "Compaction");
            var range = await control.RecallCompactedRangeAsync(ReadProperty<OpenCodeCompactionRangeReference>(compaction, "Reference"));
            await Task.Delay(50);

            Assert.NotNull(fakeSession.LastCompactionRecallReference);
            Assert.Equal("marker-1", fakeSession.LastCompactionRecallReference!.MarkerId);
            Assert.Equal("recalled earlier turn", Assert.Single(range.Messages).Parts.OfType<OpenCodeTextMessagePart>().Single().Text);
            Assert.Equal(initialMessages.Length, ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages").Count());
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && string.Equals(block.Text, "recalled earlier turn", StringComparison.Ordinal));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public void CompactionSummaryDoesNotRequestRecallWhenRouteSupportIsUnknown()
    {
        var summary = CreateCompactionSummaryViewItem(canRecall: false, localMessages: []);

        summary.RestoreExpansionState(isExpanded: true, hasOperatorExpansionState: true);

        Assert.False(summary.CanRecall);
        Assert.False(summary.ShouldRequestFallbackRecall);
        Assert.False(summary.CanRetryRecall);
    }

    [Fact]
    public void CompactionSummaryTreatsProtocolOnlyLocalMessagesAsUnsafeForRecall()
    {
        var protocolMessages = new[]
        {
            CreateTestMessage("msg-compaction", OpenCodeMessageRole.User, [new OpenCodeCompactionMessagePart(true, true)]),
            CreateTestMessage("msg-summary", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Summary")], metadata: new OpenCodeMessageMetadata(null, null) { IsSummaryMessage = true }),
            CreateTestMessage("msg-replay", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("replay") { Metadata = new Dictionary<string, string> { ["compaction_replay"] = "true" } }]),
        };
        var summary = CreateCompactionSummaryViewItem(canRecall: true, protocolMessages);

        summary.RestoreExpansionState(isExpanded: true, hasOperatorExpansionState: true);

        Assert.True(summary.HasLocalMessages);
        Assert.False(summary.HasSafeLocalMessages);
        Assert.True(summary.ShouldRequestFallbackRecall);
    }

    [Fact]
    public void CompactionSummaryKeepsSafeLocalArchivePrimaryOverRuntimeRecall()
    {
        var safeLocal = new[]
        {
            CreateTestMessage("msg-safe-archive", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("archived answer")]),
        };
        var summary = CreateCompactionSummaryViewItem(canRecall: true, safeLocal);

        summary.RestoreExpansionState(isExpanded: true, hasOperatorExpansionState: true);
        var generation = summary.BeginFallbackRecall();
        var applied = summary.ApplyFallbackRecall(generation, new OpenCodeCompactedTranscriptRange(
            new OpenCodeCompactionRangeReference("marker-1", "tail-1", "msg-compact"),
            [CreateTestMessage("msg-runtime-archive", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("runtime archive")])],
            true,
            null));

        Assert.True(summary.HasSafeLocalMessages);
        Assert.False(summary.ShouldRequestFallbackRecall);
        Assert.False(applied);
        Assert.Equal("msg-safe-archive", Assert.Single(summary.Messages).Id);
    }

    [Fact]
    public async Task RuntimeForkSlashCommandFeedsHostOwnedNavigationPath()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsRuntimeActions = true,
                RuntimeActions = [new OpenCodeRuntimeActionOption(OpenCodeRuntimeActionKind.Fork, "Fork")],
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            OpenCodeSessionNavigationRequest? request = null;
            control.SessionNavigationRequested += (_, args) => request = args.Request;

            window.Show();
            await Task.Delay(100);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => button.IsVisible && Equals(button.Content, "Fork"));

            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(composer);
            composer!.Text = "/fork";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await Task.Delay(100);

            Assert.Equal(OpenCodeRuntimeActionKind.Fork, fakeSession.LastRuntimeAction);
            Assert.NotNull(request);
            Assert.Equal("ses-fork", request!.Target.SessionId);
            Assert.Equal(string.Empty, composer.Text);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FirstShareShowsConfirmationAndCopiesReturnedUrl()
    {
        await _session.Dispatch(async () =>
        {
            var copied = string.Empty;
            var fakeSession = FakeSession.CreateRich();
            fakeSession.RuntimeActionShareUri = new Uri("https://share.example/new");
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsRuntimeActions = true,
                RuntimeActions = [new OpenCodeRuntimeActionOption(OpenCodeRuntimeActionKind.Share, "Share", RequiresHostPolicy: true)],
            };
            var control = new OpenCodeControl { Session = fakeSession };
            SetNonPublicField(control, "_clipboardTextSetterOverride", (Func<string, CancellationToken, Task>)((text, _) =>
            {
                copied = text;
                return Task.CompletedTask;
            }));
            var window = new Window { Width = 900, Height = 700, Content = control };
            var externalOpenRequests = 0;
            control.ExternalOpenRequested += (_, _) => externalOpenRequests++;

            window.Show();
            await Task.Delay(100);
            await control.ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Share);
            await Task.Delay(75);

            Assert.Null(fakeSession.LastRuntimeAction);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && string.Equals(block.Text, "Publish share link?", StringComparison.Ordinal));

            var confirm = window.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => button.IsVisible && Equals(button.Content, "Publish and copy"));
            Assert.NotNull(confirm);
            confirm!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(150);

            Assert.Equal(OpenCodeRuntimeActionKind.Share, fakeSession.LastRuntimeAction);
            Assert.Equal("https://share.example/new", copied);
            Assert.Equal(0, externalOpenRequests);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && string.Equals(block.Text, "Share URL copied to the clipboard.", StringComparison.Ordinal));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ShareCancelDoesNotExecuteRuntimeActionOrOpenUrl()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.RuntimeActionShareUri = new Uri("https://share.example/cancelled");
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsRuntimeActions = true,
                RuntimeActions = [new OpenCodeRuntimeActionOption(OpenCodeRuntimeActionKind.Share, "Share", RequiresHostPolicy: true)],
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var externalOpenRequests = 0;
            control.ExternalOpenRequested += (_, _) => externalOpenRequests++;

            window.Show();
            await Task.Delay(100);
            await control.ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Share);
            await Task.Delay(75);

            var cancel = window.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => button.IsVisible && Equals(button.Content, "Cancel"));
            Assert.NotNull(cancel);
            cancel!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);

            Assert.Null(fakeSession.LastRuntimeAction);
            Assert.Equal(0, externalOpenRequests);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && string.Equals(block.Text, "Share was cancelled before publishing.", StringComparison.Ordinal));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ExistingShareCopiesWithoutExecutingRuntimeAction()
    {
        await _session.Dispatch(async () =>
        {
            var copied = string.Empty;
            var shareUri = new Uri("https://share.example/existing");
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsRuntimeActions = true,
                RuntimeActions = [new OpenCodeRuntimeActionOption(OpenCodeRuntimeActionKind.Share, "Share", RequiresHostPolicy: true) { ShareUri = shareUri }],
            };
            var control = new OpenCodeControl { Session = fakeSession };
            SetNonPublicField(control, "_clipboardTextSetterOverride", (Func<string, CancellationToken, Task>)((text, _) =>
            {
                copied = text;
                return Task.CompletedTask;
            }));
            var window = new Window { Width = 900, Height = 700, Content = control };
            var externalOpenRequests = 0;
            control.ExternalOpenRequested += (_, _) => externalOpenRequests++;

            window.Show();
            await Task.Delay(100);
            await control.ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Share);
            await Task.Delay(75);

            Assert.Null(fakeSession.LastRuntimeAction);
            Assert.Equal("https://share.example/existing", copied);
            Assert.Equal(0, externalOpenRequests);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => button.IsVisible && Equals(button.Content, "Publish and copy"));
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && string.Equals(block.Text, "Existing share URL copied to the clipboard.", StringComparison.Ordinal));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ShareClipboardFailureKeepsUrlVisibleWithoutFailingRuntimeAction()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.RuntimeActionShareUri = new Uri("https://share.example/failure");
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsRuntimeActions = true,
                RuntimeActions = [new OpenCodeRuntimeActionOption(OpenCodeRuntimeActionKind.Share, "Share", RequiresHostPolicy: true)],
            };
            var control = new OpenCodeControl { Session = fakeSession };
            SetNonPublicField(control, "_shareConsentAccepted", true);
            SetNonPublicField(control, "_clipboardTextSetterOverride", (Func<string, CancellationToken, Task>)((_, _) => throw new InvalidOperationException("clipboard blocked")));
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);
            await control.ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Share);
            await Task.Delay(75);

            Assert.Equal(OpenCodeRuntimeActionKind.Share, fakeSession.LastRuntimeAction);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text?.Contains("clipboard copy failed", StringComparison.OrdinalIgnoreCase) == true);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && string.Equals(block.Text, "https://share.example/failure", StringComparison.Ordinal));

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
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Ready, statusText: "Ready");
            fakeSession.UpdateTitle("Inspect Repository Setup");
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

            window.Show();
            await Task.Delay(50);

            var title = control.FindControl<TextBlock>("HeaderTitleTextBlock");
            Assert.NotNull(title);
            Assert.Equal("Inspect Repository Setup", title!.Text);

            fakeSession.UpdateTitle("Generated Build Fix Title");
            await Task.Delay(50);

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
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Ready, statusText: "Ready");
            fakeSession.UpdateTitle("Generated Session Title");
            var control = new OpenCodeControl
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

            window.Show();
            await Task.Delay(50);

            var title = control.FindControl<TextBlock>("HeaderTitleTextBlock");
            Assert.NotNull(title);
            Assert.Equal("Pinned Host Title", title!.Text);

            fakeSession.UpdateTitle("Another Generated Title");
            await Task.Delay(50);

            Assert.Equal("Pinned Host Title", title.Text);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ReasoningTraceRendersBeforeAssistantOutput()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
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

            window.Show();
            await Task.Delay(75);

            var textBlocks = window.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsVisible).ToArray();
            var reasoningText = Assert.Single(textBlocks.Where(block => Equals(block.Text, "Reasoning trace")).Take(1));
            var outputText = Assert.Single(textBlocks.Where(block => Equals(block.Text, "Summary")).Take(1));
            var reasoningPoint = reasoningText.TranslatePoint(new Point(0, 0), window);
            var outputPoint = outputText.TranslatePoint(new Point(0, 0), window);

            Assert.NotNull(reasoningPoint);
            Assert.NotNull(outputPoint);
            Assert.True(reasoningPoint!.Value.Y < outputPoint!.Value.Y);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ThinkingIndicatorShowsInsideActiveAssistantMessageWithSideCopyAction()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRichWithActiveTool();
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

            window.Show();
            await Task.Delay(75);

            var indicator = window.GetVisualDescendants()
                .OfType<Border>()
                .SingleOrDefault(border => border.Name == "InlineThinkingIndicatorCard" && border.IsVisible);
            var indicatorText = window.GetVisualDescendants()
                .OfType<TextBlock>()
                .SingleOrDefault(block => block.Name == "InlineThinkingIndicatorTextBlock" && block.IsVisible);
            var indicatorDots = window.GetVisualDescendants()
                .OfType<TextBlock>()
                .SingleOrDefault(block => block.Name == "InlineThinkingIndicatorDotsBlock" && block.IsVisible);
            var copyButton = window.GetVisualDescendants()
                .OfType<Button>()
                .SingleOrDefault(button => IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Copy message");
            var retryButton = window.GetVisualDescendants()
                .OfType<Button>()
                .SingleOrDefault(button => IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Retry message");

            Assert.NotNull(indicator);
            Assert.NotNull(indicatorText);
            Assert.NotNull(indicatorDots);
            Assert.NotNull(copyButton);
            Assert.Null(retryButton);
            Assert.True(indicator!.IsVisible);
            Assert.Equal("Using tools", indicatorText!.Text);
            Assert.NotNull(indicator.DataContext);
            Assert.Equal("Assistant", ReadProperty<string>(indicator.DataContext!, "Role"));
            Assert.DoesNotContain(
                window.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "ThinkingIndicatorCard" && border.IsVisible);

            var bubble = FindTranscriptTextBubble(window, "Summary");
            var bubbleBounds = GetBoundsRelativeTo(bubble, control);
            var copyBounds = GetBoundsRelativeTo(copyButton!, control);
            var indicatorBounds = GetBoundsRelativeTo(indicator, control);
            Assert.InRange(copyBounds.Left - bubbleBounds.Right, 0, 8);
            Assert.InRange(Math.Abs(copyBounds.Bottom - bubbleBounds.Bottom), 0, 2.5);
            Assert.True(bubbleBounds.Bottom <= indicatorBounds.Top + 1);

            var initialDots = indicatorDots!.Text;
            for (var attempt = 0; attempt < 10 && string.Equals(indicatorDots.Text, initialDots, StringComparison.Ordinal); attempt++)
            {
                await Task.Delay(100);
            }

            Assert.NotEqual(initialDots, indicatorDots.Text);

            await fakeSession.CancelAsync();
            await Task.Delay(75);

            Assert.False(indicator.IsVisible);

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

            window.Show();
            await Task.Delay(75);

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
            await Task.Delay(100);

            Assert.Equal("anthropic", fakeSession.Capabilities.CurrentModel!.ProviderId);
            var filteredModels = ((IEnumerable<object>)modelPicker.ItemsSource!).ToArray();
            var filteredModel = Assert.Single(filteredModels);
            Assert.Equal("Claude Opus", ReadProperty<string>(filteredModel, "DisplayName"));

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
                new OpenCodeModelOption("openai", "gpt-5.5", "GPT-5.5", ["low", "high"], true)
                {
                    ProviderName = "OpenAI",
                },
                new OpenCodeModelOption("openai", "gpt-5.5-mini", "GPT-5.5 Mini", ["low", "high"], true)
                {
                    ProviderName = "OpenAI",
                },
            };
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                AvailableModels = models,
                CurrentModel = new OpenCodeModelSelection("openai", "gpt-5.5", "low"),
                AvailableVariants = ["low", "high"],
                CurrentVariant = "low",
            };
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

            window.Show();
            await Task.Delay(75);

            var runTargetButton = control.FindControl<Button>("RunTargetButton");
            Assert.NotNull(runTargetButton);
            FlyoutBase.ShowAttachedFlyout(runTargetButton!);
            await WaitForLayoutAsync(2);

            var modelPicker = control.FindControl<ComboBox>("ModelPicker");
            Assert.NotNull(modelPicker);
            var miniModel = ((IEnumerable<object>)modelPicker!.ItemsSource!)
                .Cast<OpenCodeModelOption>()
                .Single(model => model.ModelId == "gpt-5.5-mini");

            modelPicker.SelectedItem = miniModel;
            await WaitUntilAsync(
                () => fakeSession.LastSelectedModel == new OpenCodeModelSelection("openai", "gpt-5.5-mini", "low"),
                TimeSpan.FromSeconds(2));

            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text == "OpenAI/GPT-5.5 Mini/low");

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
                new OpenCodeModelOption("openai", "gpt-5-codex", "GPT-5 Codex", Array.Empty<string>(), true)
                {
                    ProviderName = "OpenAI",
                },
                new OpenCodeModelOption("openai", "gpt-5.5", "GPT-5.5", ["low", "high"], true)
                {
                    ProviderName = "OpenAI",
                },
            };
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                AvailableModels = models,
                CurrentModel = new OpenCodeModelSelection("openai", "gpt-5.5", "low"),
                AvailableVariants = ["low", "high"],
                CurrentVariant = "low",
            };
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

            window.Show();
            await Task.Delay(75);

            var runTargetButton = control.FindControl<Button>("RunTargetButton");
            Assert.NotNull(runTargetButton);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text == "OpenAI/GPT-5.5/low");

            FlyoutBase.ShowAttachedFlyout(runTargetButton!);
            await WaitForLayoutAsync(2);

            var providerPicker = control.FindControl<ComboBox>("ProviderPicker");
            var modelPicker = control.FindControl<ComboBox>("ModelPicker");
            var variantPicker = control.FindControl<ComboBox>("VariantPicker");

            Assert.NotNull(providerPicker);
            Assert.NotNull(modelPicker);
            Assert.NotNull(variantPicker);
            Assert.Equal("openai", ReadProperty<string>(providerPicker!.SelectedItem!, "ProviderId"));
            Assert.Equal("gpt-5.5", ((OpenCodeModelOption)modelPicker!.SelectedItem!).ModelId);
            Assert.Equal("low", variantPicker!.SelectedItem);

            FlyoutBase.GetAttachedFlyout(runTargetButton!)?.Hide();
            await WaitForLayoutAsync(2);

            Assert.Null(fakeSession.LastSelectedModel);
            Assert.Equal(0, fakeSession.SetVariantAsyncCallCount);
            Assert.Equal(new OpenCodeModelSelection("openai", "gpt-5.5", "low"), fakeSession.Capabilities.CurrentModel);
            Assert.Equal("low", fakeSession.Capabilities.CurrentVariant);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text == "OpenAI/GPT-5.5/low");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ApprovalButtonsInvokeSessionResponses()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateBaseline();
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var window = new Window { Content = control };

            window.Show();
            await Task.Delay(50);

            var button = control.FindControl<Button>("ApprovalOnceButton");
            Assert.NotNull(button);
            button!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(50);

            Assert.NotNull(fakeSession.LastApprovalDecision);
            Assert.Equal(OpenCodeApprovalReply.Once, fakeSession.LastApprovalDecision!.Reply);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ControlShowsOffOverlayBeforeSessionStarts()
    {
        await _session.Dispatch(async () =>
        {
            var control = new OpenCodeControl();
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            window.Show();
            await WaitForLayoutAsync(2);

            var chromeRoot = control.FindControl<Grid>("ChromeRoot");
            var overlay = control.FindControl<Grid>("StartupOverlay");
            var snapshot = control.FindControl<Image>("StartupBackdropSnapshot");
            var powerIcon = control.FindControl<ShapePath>("StartupPowerIcon");
            var spinner = control.FindControl<Grid>("StartupSpinner");
            var title = control.FindControl<TextBlock>("StartupOverlayTitleTextBlock");

            Assert.NotNull(chromeRoot);
            Assert.NotNull(overlay);
            Assert.NotNull(snapshot);
            Assert.NotNull(powerIcon);
            Assert.NotNull(spinner);
            Assert.NotNull(title);
            Assert.True(overlay!.IsVisible);
            Assert.Equal(1, overlay.Opacity);
            Assert.True(overlay.IsHitTestVisible);
            Assert.True(chromeRoot!.IsEnabled);
            Assert.False(chromeRoot.IsHitTestVisible);
            Assert.True(snapshot!.IsVisible);
            Assert.True(powerIcon!.IsVisible);
            Assert.False(spinner!.IsVisible);
            Assert.Null(control.FindControl<ProgressBar>("StartupProgressBar"));
            Assert.Equal("OpenCode is off", title!.Text);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StartAsyncShowsStartupOverlayUntilBuiltInSessionBinds()
    {
        await _session.Dispatch(async () =>
        {
            var started = new TaskCompletionSource<IOpenCodeSession>(TaskCreationOptions.RunContinuationsAsynchronously);
            var fakeSession = FakeSession.CreateRuntimeReadyNoActiveSession();
            var control = new OpenCodeControl
            {
                RuntimeConfiguration = new OpenCodeRuntimeConfiguration
                {
                    WorkspacePath = "C:/repo",
                },
            };
            SetNonPublicField(
                control,
                "_startBuiltInSessionAsync",
                new Func<OpenCodeRuntimeConfiguration, string?, OpenCodePersistenceOptions, CancellationToken, Task<IOpenCodeSession>>((_, _, _, _) => started.Task));
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            window.Show();
            var startTask = control.StartAsync();
            await WaitUntilAsync(
                () => control.FindControl<Grid>("StartupSpinner")?.IsVisible == true,
                TimeSpan.FromSeconds(2));

            var chromeRoot = control.FindControl<Grid>("ChromeRoot");
            var overlay = control.FindControl<Grid>("StartupOverlay");
            var snapshot = control.FindControl<Image>("StartupBackdropSnapshot");
            var powerIcon = control.FindControl<ShapePath>("StartupPowerIcon");
            var spinner = control.FindControl<Grid>("StartupSpinner");
            var title = control.FindControl<TextBlock>("StartupOverlayTitleTextBlock");

            Assert.NotNull(chromeRoot);
            Assert.NotNull(overlay);
            Assert.NotNull(snapshot);
            Assert.NotNull(powerIcon);
            Assert.NotNull(spinner);
            Assert.NotNull(title);
            Assert.True(overlay!.IsVisible);
            Assert.Equal(1, overlay.Opacity);
            Assert.True(overlay.IsHitTestVisible);
            Assert.True(chromeRoot!.IsEnabled);
            Assert.False(chromeRoot.IsHitTestVisible);
            Assert.True(snapshot!.IsVisible);
            Assert.False(powerIcon!.IsVisible);
            Assert.True(spinner!.IsVisible);
            Assert.IsNotType<ProgressBar>(spinner);
            Assert.Null(control.FindControl<ProgressBar>("StartupProgressBar"));
            Assert.Equal("Starting OpenCode", title!.Text);

            started.SetResult(fakeSession);
            await startTask;
            Assert.False(powerIcon!.IsVisible);
            Assert.True(spinner!.IsVisible);
            Assert.Equal("Starting OpenCode", title!.Text);
            await WaitUntilAsync(() => overlay.Opacity == 0 && !overlay.IsHitTestVisible, TimeSpan.FromSeconds(2));
            Assert.True(chromeRoot.IsEnabled);
            Assert.True(chromeRoot.IsHitTestVisible);
            await WaitUntilAsync(() => !overlay.IsVisible, TimeSpan.FromSeconds(2));

            window.Close();
            await control.ResetAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StartupOverlayUsesPolishedNonProgressBarSpinner()
    {
        await _session.Dispatch(async () =>
        {
            var control = new OpenCodeControl();
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            window.Show();
            await WaitForLayoutAsync(2);

            var spinner = control.FindControl<Grid>("StartupSpinner");
            var track = control.FindControl<ShapeEllipse>("StartupSpinnerTrack");
            var arc = control.FindControl<ShapePath>("StartupSpinnerArc");
            var dot = control.FindControl<ShapeEllipse>("StartupSpinnerDot");

            Assert.NotNull(spinner);
            Assert.Null(control.FindControl<ProgressBar>("StartupProgressBar"));
            Assert.IsNotType<ProgressBar>(spinner!);
            Assert.Equal("OpenCode startup spinner", AutomationProperties.GetName(spinner));
            Assert.IsType<RotateTransform>(spinner.RenderTransform);
            Assert.Contains("startupSpinner", spinner.Classes);
            Assert.NotNull(track);
            Assert.NotNull(arc);
            Assert.NotNull(dot);
            Assert.NotNull(track!.Stroke);
            Assert.NotNull(arc!.Stroke);
            Assert.NotNull(dot!.Fill);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StartupOverlayUsesChromeSnapshotDefocusLayer()
    {
        await _session.Dispatch(async () =>
        {
            var control = new OpenCodeControl();
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            window.Show();
            await WaitUntilAsync(
                () => control.FindControl<Image>("StartupBackdropSnapshot")?.Source is not null,
                TimeSpan.FromSeconds(2));

            var snapshot = control.FindControl<Image>("StartupBackdropSnapshot");
            var scrim = control.FindControl<Border>("StartupBackdropScrim");

            Assert.NotNull(snapshot);
            Assert.NotNull(scrim);
            Assert.Null(control.FindControl<ExperimentalAcrylicBorder>("StartupBlurLayer"));
            Assert.NotNull(snapshot!.Source);
            Assert.False(snapshot.IsHitTestVisible);
            Assert.False(scrim!.IsHitTestVisible);
            Assert.Equal(Stretch.Fill, snapshot.Stretch);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StartAsyncFailsWhenPreviewSessionIsAlreadySet()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateBaseline();
            var control = new OpenCodeControl
            {
                HostBridge = null,
                RuntimeConfiguration = new OpenCodeRuntimeConfiguration
                {
                    WorkspacePath = "C:\\repo",
                },
                Session = fakeSession,
            };

            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => control.StartAsync());
            Assert.Contains("black-box mode", error.Message, StringComparison.Ordinal);

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ActiveSessionIdIsNullForRuntimeReadySessionWithoutUpstreamSession()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRuntimeReadyNoActiveSession();
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };

            Assert.Null(control.ActiveSessionId);

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ReplacingPreviewSessionRequiresResetAsync()
    {
        await _session.Dispatch(async () =>
        {
            var firstSession = FakeSession.CreateBaseline();
            var secondSession = FakeSession.CreateRich();
            var control = new OpenCodeControl
            {
                Session = firstSession,
            };

            var error = Assert.Throws<InvalidOperationException>(() => control.Session = secondSession);
            Assert.Contains("ResetAsync", error.Message, StringComparison.Ordinal);

            await control.ResetAsync();
            control.Session = secondSession;

            Assert.Same(secondSession, control.Session);

            await control.ResetAsync();
            await firstSession.DisposeAsync();
            await secondSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AssigningSessionWhileOwnedBlackBoxSessionIsActiveFailsUntilResetAsyncCalled()
    {
        await _session.Dispatch(async () =>
        {
            var ownedSession = FakeSession.CreateBaseline();
            var hostSession = FakeSession.CreateRich();
            var control = new OpenCodeControl();

            BindOwnedSession(control, ownedSession);

            var error = Assert.Throws<InvalidOperationException>(() => control.Session = hostSession);
            Assert.Contains("ResetAsync", error.Message, StringComparison.Ordinal);

            await control.ResetAsync();
            control.Session = hostSession;

            Assert.Equal(1, ownedSession.DisposeAsyncCallCount);
            Assert.Same(hostSession, control.Session);

            await control.ResetAsync();
            await hostSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ResetAsyncDisposesOwnedSessionsAndClearsControlState()
    {
        await _session.Dispatch(async () =>
        {
            var ownedSession = FakeSession.CreateBaseline();
            var control = new OpenCodeControl();
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            BindOwnedSession(control, ownedSession);
            control.SetDraftText("draft text");
            window.Show();
            await Task.Delay(50);

            await control.ResetAsync();
            await Task.Delay(50);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            var approvalCard = control.FindControl<Border>("ApprovalCard");
            var toolItems = control.FindControl<ItemsControl>("ToolActivityItems");
            var status = control.FindControl<TextBlock>("StatusTextBlock");
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var chromeRoot = control.FindControl<Grid>("ChromeRoot");
            var overlay = control.FindControl<Grid>("StartupOverlay");
            var powerIcon = control.FindControl<ShapePath>("StartupPowerIcon");

            Assert.Equal(1, ownedSession.DisposeAsyncCallCount);
            Assert.Null(control.Session);
            Assert.NotNull(transcript);
            Assert.NotNull(approvalCard);
            Assert.NotNull(toolItems);
            Assert.NotNull(status);
            Assert.NotNull(composer);
            Assert.NotNull(chromeRoot);
            Assert.NotNull(overlay);
            Assert.NotNull(powerIcon);
            Assert.NotNull(transcript!.ItemsSource);
            Assert.Empty((IEnumerable<object>)transcript.ItemsSource!);
            Assert.NotNull(toolItems!.ItemsSource);
            Assert.Empty((IEnumerable<object>)toolItems.ItemsSource!);
            Assert.False(approvalCard!.IsVisible);
            Assert.Equal("Not started", status!.Text);
            Assert.Equal(string.Empty, composer!.Text);
            Assert.True(overlay!.IsVisible);
            Assert.True(powerIcon!.IsVisible);
            Assert.True(chromeRoot!.IsEnabled);
            Assert.False(chromeRoot.IsHitTestVisible);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ResetAsyncDoesNotDisposeHostProvidedSessions()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateBaseline();
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };

            await control.ResetAsync();

            Assert.Equal(0, fakeSession.DisposeAsyncCallCount);
            Assert.Null(control.Session);

            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ShutdownAsyncDisposesOwnedSessionsAndClearsControlState()
    {
        await _session.Dispatch(async () =>
        {
            var ownedSession = FakeSession.CreateBaseline();
            var control = new OpenCodeControl();
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            BindOwnedSession(control, ownedSession);
            control.SetDraftText("draft text");
            window.Show();
            await Task.Delay(50);

            await control.ShutdownAsync();
            await Task.Delay(50);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            var status = control.FindControl<TextBlock>("StatusTextBlock");
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var overlay = control.FindControl<Grid>("StartupOverlay");

            Assert.Equal(1, ownedSession.DisposeAsyncCallCount);
            Assert.Null(control.Session);
            Assert.NotNull(transcript);
            Assert.NotNull(transcript!.ItemsSource);
            Assert.Empty((IEnumerable<object>)transcript.ItemsSource!);
            Assert.Equal("Not started", status!.Text);
            Assert.Equal(string.Empty, composer!.Text);
            Assert.True(overlay!.IsVisible);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ShutdownAsyncDoesNotDisposeHostProvidedSessions()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateBaseline();
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };

            await control.ShutdownAsync();

            Assert.Equal(0, fakeSession.DisposeAsyncCallCount);
            Assert.Null(control.Session);

            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ShutdownAsyncCancelsInFlightStartupAndDisposesLateStartedSession()
    {
        await _session.Dispatch(async () =>
        {
            var startupEntered = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
            var startupReleased = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var shutdownCancelledStartup = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var fakeSession = FakeSession.CreateRuntimeReadyNoActiveSession();
            var control = new OpenCodeControl
            {
                RuntimeConfiguration = new OpenCodeRuntimeConfiguration
                {
                    WorkspacePath = "C:/repo",
                },
            };
            SetNonPublicField(
                control,
                "_startBuiltInSessionAsync",
                new Func<OpenCodeRuntimeConfiguration, string?, OpenCodePersistenceOptions, CancellationToken, Task<IOpenCodeSession>>(async (_, _, _, token) =>
                {
                    startupEntered.SetResult(token);
                    using var registration = token.Register(() => shutdownCancelledStartup.TrySetResult(true));
                    await startupReleased.Task.ConfigureAwait(false);
                    return fakeSession;
                }));

            var startTask = control.StartAsync();
            var startupToken = await startupEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));

            var shutdownTask = control.ShutdownAsync();
            await shutdownCancelledStartup.Task.WaitAsync(TimeSpan.FromSeconds(2));
            Assert.True(startupToken.IsCancellationRequested);

            startupReleased.SetResult(true);
            await shutdownTask.WaitAsync(TimeSpan.FromSeconds(2));
            await Assert.ThrowsAsync<InvalidOperationException>(() => startTask);

            Assert.Equal(1, fakeSession.DisposeAsyncCallCount);
            Assert.Null(control.Session);
            Assert.Null(control.ActiveSessionId);

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => control.StartAsync());
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StaleApprovalCompletionAfterResetRebindDoesNotTargetNewSession()
    {
        await _session.Dispatch(async () =>
        {
            var hostBridge = new FakeHostBridge();
            var firstSession = FakeSession.CreateWithApproval("session-a", "approval-a");
            var secondSession = FakeSession.CreateWithApproval("session-b", "approval-b");
            var control = new OpenCodeControl
            {
                HostBridge = hostBridge,
                RoutePendingRequestsToHostBridge = true,
                Session = firstSession,
            };

            var request = await hostBridge.WaitForApprovalRequestAsync().WaitAsync(TimeSpan.FromSeconds(2));
            Assert.Equal("approval-a", request.RequestId);

            await control.ResetAsync();
            control.HostBridge = null;
            control.Session = secondSession;
            hostBridge.CompleteApproval(new OpenCodeApprovalDecision("approval-a", OpenCodeApprovalReply.Once));
            await Task.Delay(50);

            Assert.Null(firstSession.LastApprovalDecision);
            Assert.Null(secondSession.LastApprovalDecision);

            await control.ResetAsync();
            await firstSession.DisposeAsync();
            await secondSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StaleQuestionCompletionAfterResetRebindDoesNotTargetNewSession()
    {
        await _session.Dispatch(async () =>
        {
            var hostBridge = new FakeHostBridge();
            var firstSession = FakeSession.CreateWithQuestion("session-a", "question-a");
            var secondSession = FakeSession.CreateWithQuestion("session-b", "question-b");
            var control = new OpenCodeControl
            {
                HostBridge = hostBridge,
                RoutePendingRequestsToHostBridge = true,
                Session = firstSession,
            };

            var request = await hostBridge.WaitForQuestionRequestAsync().WaitAsync(TimeSpan.FromSeconds(2));
            Assert.Equal("question-a", request.RequestId);

            await control.ResetAsync();
            control.HostBridge = null;
            control.Session = secondSession;
            hostBridge.CompleteQuestion(new OpenCodeQuestionResponse("question-a", [["continue"]]));
            await Task.Delay(50);

            Assert.Null(firstSession.LastQuestionResponse);
            Assert.Null(secondSession.LastQuestionResponse);

            await control.ResetAsync();
            await firstSession.DisposeAsync();
            await secondSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ResetAsyncCancelsPendingHostBridgeApprovalAwait()
    {
        await _session.Dispatch(async () =>
        {
            var hostBridge = new FakeHostBridge();
            var fakeSession = FakeSession.CreateWithApproval("session-a", "approval-a");
            var control = new OpenCodeControl
            {
                HostBridge = hostBridge,
                RoutePendingRequestsToHostBridge = true,
                Session = fakeSession,
            };

            await hostBridge.WaitForApprovalRequestAsync().WaitAsync(TimeSpan.FromSeconds(2));
            Assert.False(hostBridge.LastApprovalCancellationToken.IsCancellationRequested);

            await control.ResetAsync();

            Assert.True(hostBridge.LastApprovalCancellationToken.IsCancellationRequested);

            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ToolActivityRemainsVisibleForOwnedSessionPath()
    {
        await _session.Dispatch(async () =>
        {
            var ownedSession = FakeSession.CreateBaseline();
            var control = new OpenCodeControl();
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };

            BindOwnedSession(control, ownedSession);
            window.Show();
            await Task.Delay(50);

            var toolItems = control.FindControl<ItemsControl>("ToolActivityItems");

            Assert.NotNull(toolItems);
            Assert.NotNull(toolItems!.ItemsSource);
            Assert.Single((IEnumerable<object>)toolItems.ItemsSource!);

            await control.ResetAsync();
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CompletedToolActivityDisappearsFromToolbarChips()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateBaseline();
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

            window.Show();
            await Task.Delay(75);

            var toolItems = control.FindControl<ItemsControl>("ToolActivityItems");
            Assert.NotNull(toolItems);
            Assert.Single((IEnumerable<object>)toolItems!.ItemsSource!);
            Assert.True(toolItems.IsVisible);

            fakeSession.CompleteToolActivities();
            await Task.Delay(75);

            Assert.Empty((IEnumerable<object>)toolItems.ItemsSource!);
            Assert.False(toolItems.IsVisible);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ActiveToolActivityChipsRemainVisibleWithModelControls()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRichWithActiveTool();
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 540,
                Height = 700,
                Content = control,
            };

            window.Show();
            await Task.Delay(100);

            var toolItems = control.FindControl<ItemsControl>("ToolActivityItems");
            Assert.NotNull(toolItems);
            Assert.True(toolItems!.IsVisible);
            Assert.Single((IEnumerable<object>)toolItems.ItemsSource!);
            Assert.True(toolItems.Bounds.Width > 0);

            var origin = toolItems.TranslatePoint(new Point(0, 0), control);
            Assert.NotNull(origin);
            Assert.InRange(origin!.Value.X, 0, control.Bounds.Width - 1);
            Assert.InRange(origin.Value.Y, 0, control.Bounds.Height - 1);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(OpenCodeSessionState.Uninitialized)]
    [InlineData(OpenCodeSessionState.Initializing)]
    [InlineData(OpenCodeSessionState.Running)]
    [InlineData(OpenCodeSessionState.WaitingForTool)]
    [InlineData(OpenCodeSessionState.WaitingForApproval)]
    [InlineData(OpenCodeSessionState.Cancelling)]
    [InlineData(OpenCodeSessionState.Faulted)]
    [InlineData(OpenCodeSessionState.Disposed)]
    public async Task SubmitPromptAsyncRejectsBlockedSessionStates(OpenCodeSessionState state)
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(state);
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };

            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => control.SubmitPromptAsync("Inspect the repo"));

            Assert.Contains(state.ToString(), error.Message, StringComparison.Ordinal);
            Assert.Equal(0, fakeSession.SubmitAsyncCallCount);

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SubmitPromptAsyncRejectsWhenUserInputIsDisabled()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var control = new OpenCodeControl
            {
                Session = fakeSession,
                AllowUserInput = false,
            };

            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => control.SubmitPromptAsync("Inspect the repo"));

            Assert.Contains("disabled", error.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0, fakeSession.SubmitAsyncCallCount);

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StageContextAsyncDelegatesWithoutSubmittingPromptOrChangingDraft()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            control.SetDraftText("visible draft");

            await control.StageContextAsync(new OpenCodeStagedContext("hidden context") { Label = "Hidden" });

            Assert.Equal(1, fakeSession.StageContextAsyncCallCount);
            Assert.Equal("hidden context", fakeSession.LastStagedContext?.Text);
            Assert.Equal("Hidden", fakeSession.LastStagedContext?.Label);
            Assert.Equal(0, fakeSession.SubmitAsyncCallCount);
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.Equal("visible draft", composer?.Text);

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ContextFooterIncludesPendingStagedContextEstimate()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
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

            window.Show();
            await WaitForLayoutAsync(2);
            var contextSize = control.FindControl<TextBlock>("ContextSizeTextBlock");
            Assert.Equal("Context 4.1K (1%)", contextSize?.Text);

            await control.StageContextAsync(new OpenCodeStagedContext(new string('x', 8_000)) { Label = "Hidden" });
            await WaitUntilAsync(() => contextSize?.Text?.Contains("staged", StringComparison.Ordinal) == true, TimeSpan.FromSeconds(2));

            Assert.Equal("Context 6.1K (+~2K staged) (1%)", contextSize!.Text);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PromptSubmittedEventRaisedFromBackgroundCallerRunsOnUiThread()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var raisedOnUiThread = false;

            control.PromptSubmitted += (_, _) => raisedOnUiThread = Dispatcher.UIThread.CheckAccess();

            await Task.Run(() => control.SubmitPromptAsync("Inspect the repo"));

            Assert.True(raisedOnUiThread);
            Assert.Equal(1, fakeSession.SubmitAsyncCallCount);

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SubmitPromptAsyncWithAttachmentsUsesStructuredSubmissionSession()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var attachment = new OpenCodePromptAttachment("data:image/png;base64,AAA", "image/png", "clipboard.png");

            await control.SubmitPromptAsync(string.Empty, [attachment]);

            Assert.Equal(1, fakeSession.SubmitAsyncCallCount);
            Assert.NotNull(fakeSession.LastPromptSubmission);
            Assert.Equal(string.Empty, fakeSession.LastPromptSubmission!.Text);
            Assert.Equal(attachment, Assert.Single(fakeSession.LastPromptSubmission.Attachments));

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SubmitPromptAsyncWithStructuredPartsUsesStructuredSubmissionSession()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var submission = new OpenCodePromptSubmission(string.Empty, Array.Empty<OpenCodePromptAttachment>())
            {
                Parts = new OpenCodePromptPart[]
                {
                    new OpenCodePromptTextPart("Use "),
                    new OpenCodePromptAgentMentionPart("explore", "@explore", 4, 12),
                },
            };

            await control.SubmitPromptAsync(submission);

            Assert.Equal(1, fakeSession.SubmitAsyncCallCount);
            Assert.NotNull(fakeSession.LastPromptSubmission);
            Assert.Equal(2, fakeSession.LastPromptSubmission!.Parts.Count);
            Assert.IsType<OpenCodePromptAgentMentionPart>(fakeSession.LastPromptSubmission.Parts[1]);

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerEnterSubmitsAndModifiedEnterInsertsNewLine()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };

            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(composer);
            composer!.Text = "line 1";
            composer.CaretIndex = composer.Text.Length;
            composer.SelectionStart = composer.CaretIndex;
            composer.SelectionEnd = composer.CaretIndex;

            var shiftEnter = CreateEnterKeyArgs(KeyModifiers.Shift);
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, shiftEnter);

            Assert.True(shiftEnter.Handled);
            Assert.Equal($"line 1{Environment.NewLine}", composer.Text);
            Assert.Equal(0, fakeSession.SubmitAsyncCallCount);

            var controlEnter = CreateEnterKeyArgs(KeyModifiers.Control);
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, controlEnter);

            Assert.True(controlEnter.Handled);
            Assert.Equal($"line 1{Environment.NewLine}{Environment.NewLine}", composer.Text);
            Assert.Equal(0, fakeSession.SubmitAsyncCallCount);

            var enter = CreateEnterKeyArgs(KeyModifiers.None);
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, enter);
            await Task.Delay(100);

            Assert.True(enter.Handled);
            Assert.Equal(1, fakeSession.SubmitAsyncCallCount);
            Assert.Equal(string.Empty, composer.Text);

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PublicComposerMethodsMarshalToUiThread()
    {
        await _session.Dispatch(async () =>
        {
            var control = new OpenCodeControl();
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(composer);

            await Task.Run(() =>
            {
                control.SetDraftText("draft");
                control.AppendDraftText(" text");
            });

            Assert.Equal("draft text", composer!.Text);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerExposesReleaseInputAffordances()
    {
        await _session.Dispatch(() =>
        {
            var control = new OpenCodeControl();
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var attachButton = control.FindControl<Button>("AttachButton");
            var submitButton = control.FindControl<Button>("SubmitButton");
            var attachments = control.FindControl<ItemsControl>("ComposerAttachmentItems");

            Assert.NotNull(composer);
            Assert.NotNull(attachButton);
            Assert.NotNull(submitButton);
            Assert.NotNull(attachments);
            Assert.Contains("paste files/images", composer!.PlaceholderText, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("Attach", attachButton!.Content);
            Assert.Equal("Send", submitButton!.Content);
            Assert.False(attachments!.IsVisible);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task BlockedSubmitClickRaisesErrorWithoutCallingSession()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Running, statusText: "Running");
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
            var errors = new List<string>();

            control.ErrorRaised += (_, args) => errors.Add(args.Message);
            control.SetDraftText("Blocked prompt");

            window.Show();
            await Task.Delay(75);

            var submitButton = control.FindControl<Button>("SubmitButton");
            var composer = control.FindControl<TextBox>("ComposerTextBox");

            Assert.NotNull(submitButton);
            Assert.NotNull(composer);
            Assert.False(submitButton!.IsEnabled);

            InvokeNonPublicHandler(control, "OnSubmitClick", submitButton, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(75);

            Assert.Single(errors);
            Assert.Contains("Running", errors[0], StringComparison.Ordinal);
            Assert.Equal(0, fakeSession.SubmitAsyncCallCount);
            Assert.Equal("Blocked prompt", composer!.Text);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptRetryMessageButtonIsNotRenderedWhenRetryIsAvailable()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateBaseline();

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

            window.Show();
            await Task.Delay(100);

            var retryButtons = window.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Retry message")
                .ToArray();
            var userCopyButton = Assert.Single(window.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => IsEffectivelyVisible(button)
                    && AutomationProperties.GetName(button) == "Copy message"
                    && ReadStringProperty(button.DataContext!, "Role") == "User"));

            Assert.Empty(retryButtons);
            Assert.Equal("msg-user", userCopyButton.CommandParameter);
            Assert.True(ReadBoolProperty(userCopyButton.DataContext!, "CanRetry"), "The retry-capable user message should keep its non-visual retry state for command palette and programmatic retry paths.");
            Assert.Equal(0, fakeSession.RetryLastTurnAsyncCallCount);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptMessageActionsRenderCopyOnlyBesideMessages()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateBaseline();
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

            window.Show();
            await Task.Delay(100);

            var retryButtons = window.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Retry message")
                .ToArray();
            var copyButtons = window.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Copy message")
                .ToArray();
            var actionClusters = window.GetVisualDescendants()
                .OfType<StackPanel>()
                .Where(panel => IsEffectivelyVisible(panel) && panel.Name == "MessageActionCluster")
                .ToArray();

            Assert.Empty(retryButtons);
            Assert.Equal(["User", "Assistant"], copyButtons.Select(button => ReadStringProperty(button.DataContext!, "Role")).ToArray());
            Assert.All(copyButtons.Concat(retryButtons), button => Assert.IsNotType<string>(button.Content));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => button.IsVisible && Equals(button.Content, "Copy text"));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Open message target");

            var assistantBubble = FindTranscriptTextBubble(window, "I need approval before editing files.");
            var assistantActions = Assert.Single(actionClusters, cluster => cluster.GetVisualDescendants().OfType<Button>().Any(button => IsEffectivelyVisible(button) && ReadStringProperty(button.DataContext!, "Role") == "Assistant"));
            var assistantBubbleBounds = GetBoundsRelativeTo(assistantBubble, control);
            var assistantActionBounds = GetBoundsRelativeTo(assistantActions, control);
            Assert.InRange(assistantActionBounds.Left - assistantBubbleBounds.Right, 0, 8);
            Assert.InRange(Math.Abs(assistantActionBounds.Bottom - assistantBubbleBounds.Bottom), 0, 2.5);

            var userActions = Assert.Single(actionClusters, cluster => cluster.GetVisualDescendants().OfType<Button>().Any(button => IsEffectivelyVisible(button) && ReadStringProperty(button.DataContext!, "Role") == "User"));
            var userBubble = FindTranscriptTextBubble(window, "Inspect the repo");
            var userBubbleBounds = GetBoundsRelativeTo(userBubble, control);
            var userActionBounds = GetBoundsRelativeTo(userActions, control);
            Assert.InRange(userActionBounds.Left - userBubbleBounds.Right, 0, 8);
            Assert.InRange(Math.Abs(userActionBounds.Bottom - userBubbleBounds.Bottom), 0, 2.5);

            var userActionNames = userActions.GetVisualDescendants()
                .OfType<Button>()
                .Where(IsEffectivelyVisible)
                .Select(AutomationProperties.GetName)
                .ToArray();
            Assert.Equal(["Copy message"], userActionNames);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    public async Task ShortAssistantResponseShowsCopyActionBottomAlignedToBubble()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateShortAssistantResponse();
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

            window.Show();
            await WaitForLayoutAsync(4);

            var copyButton = Assert.Single(window.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Copy message"));
            var actionCluster = Assert.Single(window.GetVisualDescendants()
                .OfType<StackPanel>()
                .Where(panel => IsEffectivelyVisible(panel) && panel.Name == "MessageActionCluster"));
            var bubble = FindTranscriptTextBubble(window, "pong");

            Assert.Equal("Assistant", ReadStringProperty(copyButton.DataContext!, "Role"));
            var bubbleBounds = GetBoundsRelativeTo(bubble, control);
            var actionBounds = GetBoundsRelativeTo(actionCluster, control);
            Assert.InRange(actionBounds.Left - bubbleBounds.Right, 0, 8);
            Assert.InRange(Math.Abs(actionBounds.Bottom - bubbleBounds.Bottom), 0, 2.5);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CompletedAssistantTurnShowsAgentAndConnectorModelFooter()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Ready, "Ready");
            fakeSession.Messages =
            [
                new OpenCodeMessage(
                    "msg-final",
                    OpenCodeMessageRole.Assistant,
                    now,
                    [new OpenCodeTextMessagePart("Final answer")],
                    new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.5", "low"), "build") { FinishReason = "stop" },
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.Copy),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(4);

            var message = Assert.Single(ReadViewModelMessages(control));
            Assert.True(ReadBoolProperty(message, "HasTurnFooter"));
            Assert.Equal("build - openai/gpt-5.5/low", ReadProperty<string>(message, "TurnFooterText"));
            var footer = Assert.Single(window.GetVisualDescendants().OfType<TextBlock>(), block => IsEffectivelyVisible(block) && block.Name == "TurnFooterTextBlock" && block.Text == "build - openai/gpt-5.5/low");
            var group = Assert.Single(window.GetVisualDescendants().OfType<Grid>(), grid => grid.Name == "TranscriptMessageGroup" && ReferenceEquals(grid.DataContext, message));
            var rail = Assert.Single(window.GetVisualDescendants().OfType<Border>(), border => border.Name == "TranscriptMessageRail" && ReferenceEquals(border.DataContext, message));
            Assert.DoesNotContain(group.GetVisualDescendants().OfType<TextBlock>(), block => ReferenceEquals(block, footer));
            Assert.True(GetBoundsRelativeTo(rail, control).Bottom <= GetBoundsRelativeTo(footer, control).Top + 1.5, "The completed-turn footer should sit below the role rail instead of extending the rail through the footer.");

            fakeSession.Messages =
            [
                fakeSession.Messages[0] with
                {
                    Metadata = new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.5", "high"), "build") { FinishReason = "stop" },
                },
            ];
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitUntilAsync(
                () => string.Equals(ReadProperty<string>(Assert.Single(ReadViewModelMessages(control)), "TurnFooterText"), "build - openai/gpt-5.5/high", StringComparison.Ordinal),
                TimeSpan.FromSeconds(2));

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CompletedAssistantTurnFooterHandlesMissingFieldsAndExclusions()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Ready, "Ready");
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-model-only", OpenCodeMessageRole.Assistant, now, [new OpenCodeTextMessagePart("model only")], new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.5", "low"), null) { FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-agent-only", OpenCodeMessageRole.Assistant, now.AddSeconds(1), [new OpenCodeTextMessagePart("agent only")], new OpenCodeMessageMetadata(null, "plan") { FinishReason = "end_turn" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-no-metadata", OpenCodeMessageRole.Assistant, now.AddSeconds(2), [new OpenCodeTextMessagePart("no metadata")], new OpenCodeMessageMetadata(null, null) { FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-tool-call", OpenCodeMessageRole.Assistant, now.AddSeconds(3), [new OpenCodeTextMessagePart("calling tool")], new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.5"), "build") { FinishReason = "tool_calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-intermediate", OpenCodeMessageRole.Assistant, now.AddSeconds(4), [new OpenCodeTextMessagePart("still streaming")], new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.5"), "build"), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-summary", OpenCodeMessageRole.Assistant, now.AddSeconds(5), [new OpenCodeTextMessagePart("summary")], new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.5"), "build") { FinishReason = "stop", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(4);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal("openai/gpt-5.5/low", ReadProperty<string>(messages[0], "TurnFooterText"));
            Assert.Equal("plan", ReadProperty<string>(messages[1], "TurnFooterText"));
            Assert.False(ReadBoolProperty(messages[2], "HasTurnFooter"));
            Assert.False(ReadBoolProperty(messages[3], "HasTurnFooter"));
            Assert.False(ReadBoolProperty(messages[4], "HasTurnFooter"));
            Assert.False(ReadBoolProperty(messages[5], "HasTurnFooter"));

            var footerTexts = window.GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(block => IsEffectivelyVisible(block) && block.Name == "TurnFooterTextBlock")
                .Select(block => block.Text)
                .ToArray();
            Assert.Equal(["openai/gpt-5.5/low", "plan"], footerTexts);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    public async Task AssistantCopyActionStaysBesideBubbleWhenDiagnosticsArePresent()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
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

            window.Show();
            await WaitForLayoutAsync(4);

            var copyButton = Assert.Single(window.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Copy message"));
            var actionCluster = Assert.Single(window.GetVisualDescendants()
                .OfType<StackPanel>()
                .Where(panel => IsEffectivelyVisible(panel) && panel.Name == "MessageActionCluster"));
            var bubble = FindTranscriptTextBubble(window, "Summary");

            Assert.Equal("Assistant", ReadStringProperty(copyButton.DataContext!, "Role"));
            var bubbleBounds = GetBoundsRelativeTo(bubble, control);
            var actionBounds = GetBoundsRelativeTo(actionCluster, control);
            Assert.InRange(actionBounds.Left - bubbleBounds.Right, 0, 8);
            Assert.InRange(Math.Abs(actionBounds.Bottom - bubbleBounds.Bottom), 0, 2.5);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => button.IsVisible && button.Name == "DiagnosticsFooterButton");

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    public async Task MultiTextAssistantMessageUsesOneSideCopyClusterOnLastTextBlock()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages =
            [
                fakeSession.Messages[0] with
                {
                    Parts =
                    [
                        new OpenCodeTextMessagePart("first text"),
                        new OpenCodeToolMessagePart("call-side", "bash", OpenCodeToolStatus.Completed, "tool", "tool output", null),
                        new OpenCodeTextMessagePart("second text"),
                    ],
                    AvailableActions = OpenCodeMessageActionAvailability.Copy,
                },
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(4);

            var copyButton = Assert.Single(window.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Copy message"));
            var actionCluster = Assert.Single(window.GetVisualDescendants()
                .OfType<StackPanel>()
                .Where(panel => IsEffectivelyVisible(panel) && panel.Name == "MessageActionCluster"));
            var lastBubble = FindTranscriptTextBubble(window, "second text");

            Assert.Equal("Assistant", ReadStringProperty(copyButton.DataContext!, "Role"));
            var bubbleBounds = GetBoundsRelativeTo(lastBubble, control);
            var actionBounds = GetBoundsRelativeTo(actionCluster, control);
            Assert.InRange(actionBounds.Left - bubbleBounds.Right, 0, 8);
            Assert.InRange(Math.Abs(actionBounds.Bottom - bubbleBounds.Bottom), 0, 2.5);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task LongTranscriptStreamingUpdatesReuseStableItemsWithoutCollectionReset()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongTranscript(180);
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var messages = ReadViewModelMessages(control);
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

            await control.ResetAsync();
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
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var messages = ReadViewModelMessages(control);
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

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "TranscriptScroll")]
    public async Task TranscriptAutoFollowsOnlyWhileUserRemainsAtBottom()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongTranscript(80);
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 900,
                Height = 480,
                Content = control,
            };

            window.Show();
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
    public async Task TranscriptAutoFollowsWhenTailCodeBlockExpandsAfterLayout()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongTranscriptWithMarkdownTail(80);
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 520,
                Height = 520,
                Content = control,
            };

            window.Show();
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
    public async Task TranscriptAutoFollowSurvivesBurstyTailResizeUpdates()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongTranscript(80);
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 620,
                Height = 500,
                Content = control,
            };

            window.Show();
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
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 620,
                Height = 500,
                Content = control,
            };

            window.Show();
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
    public async Task TranscriptUserScrollNearBottomDoesNotSnapBackUntilActualBottom()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongTranscript(120);
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 620,
                Height = 500,
                Content = control,
            };

            window.Show();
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
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 620,
                Height = 500,
                Content = control,
            };

            window.Show();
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
            await WaitForLayoutAsync(6);

            Assert.True(ReadProperty<bool>(reasoning, "IsExpanded"));
            fakeSession.AppendAssistantMessage("msg-after-reasoning-inspection", CreateMultilineText("new output while reasoning is open", 30));
            await WaitForLayoutAsync(6);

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
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 760,
                Height = 520,
                Content = control,
            };

            window.Show();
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
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 720,
                Height = 480,
                Content = control,
            };

            window.Show();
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
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 820,
                Height = 520,
                Content = control,
            };

            window.Show();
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
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 760,
                Height = 520,
                Content = control,
            };

            window.Show();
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
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 780,
                Height = 520,
                Content = control,
            };

            window.Show();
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
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 760,
                Height = 520,
                Content = control,
            };

            window.Show();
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
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 900,
                Height = 640,
                Content = control,
            };

            window.Show();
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
            Assert.True(AreSameOrAdjacentHugeMessageIds(anchorBefore!.Value.MessageId, anchorAfter!.Value.MessageId), $"Expected resize to keep the same or adjacent center anchor. Before={anchorBefore.Value.MessageId}, After={anchorAfter.Value.MessageId}");
            Assert.False(IsAtScrollBottom(scrollViewer));
            Assert.True(Math.Abs(after.ExtentHeight - before.ExtentHeight) > 1 || Math.Abs(after.ViewportHeight - before.ViewportHeight) > 1);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task PendingApprovalDoesNotRouteToHostBridgeByDefault()
    {
        await _session.Dispatch(async () =>
        {
            var hostBridge = new CountingPendingHostBridge();
            var fakeSession = FakeSession.CreateWithApproval("session-default", "approval-default");
            var control = new OpenCodeControl
            {
                HostBridge = hostBridge,
            };
            var window = new Window { Content = control };
            var approvalEvents = 0;
            bool? handledByHostBridge = null;

            control.ApprovalRequested += (_, args) =>
            {
                if (args.Approval is not null)
                {
                    approvalEvents++;
                    handledByHostBridge = args.HandledByHostBridge;
                }
            };

            control.Session = fakeSession;
            window.Show();
            await Task.Delay(75);

            Assert.Equal(1, approvalEvents);
            Assert.True(handledByHostBridge.HasValue);
            Assert.False(handledByHostBridge.Value);
            Assert.Equal(0, hostBridge.ApprovalRequestCount);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ApprovalRequestedEventAndHostBridgeAreEdgeTriggeredForStablePendingApproval()
    {
        await _session.Dispatch(async () =>
        {
            var hostBridge = new CountingPendingHostBridge();
            var fakeSession = FakeSession.CreateWithApproval("session-edge", "approval-1");
            var control = new OpenCodeControl
            {
                HostBridge = hostBridge,
                RoutePendingRequestsToHostBridge = true,
            };
            var window = new Window { Content = control };
            var approvalEvents = 0;

            control.ApprovalRequested += (_, args) =>
            {
                if (args.Approval is not null)
                {
                    approvalEvents++;
                }
            };

            control.Session = fakeSession;

            window.Show();
            await Task.Delay(75);

            Assert.Equal(1, approvalEvents);
            Assert.Equal(1, hostBridge.ApprovalRequestCount);

            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.State);
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Approval);
            await Task.Delay(75);

            Assert.Equal(1, approvalEvents);
            Assert.Equal(1, hostBridge.ApprovalRequestCount);

            fakeSession.ReplacePendingApproval("approval-2");
            await Task.Delay(75);

            Assert.Equal(2, approvalEvents);
            Assert.Equal(2, hostBridge.ApprovalRequestCount);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task QuestionRequestedEventAndHostBridgeAreEdgeTriggeredForStablePendingQuestion()
    {
        await _session.Dispatch(async () =>
        {
            var hostBridge = new CountingPendingHostBridge();
            var fakeSession = FakeSession.CreateWithQuestion("session-edge", "question-1");
            var control = new OpenCodeControl
            {
                HostBridge = hostBridge,
                RoutePendingRequestsToHostBridge = true,
            };
            var window = new Window { Content = control };
            var questionEvents = 0;

            control.ApprovalRequested += (_, args) =>
            {
                if (args.Question is not null)
                {
                    questionEvents++;
                }
            };

            control.Session = fakeSession;

            window.Show();
            await Task.Delay(75);

            Assert.Equal(1, questionEvents);
            Assert.Equal(1, hostBridge.QuestionRequestCount);

            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.State);
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Question);
            await Task.Delay(75);

            Assert.Equal(1, questionEvents);
            Assert.Equal(1, hostBridge.QuestionRequestCount);

            fakeSession.ReplacePendingQuestion("question-2");
            await Task.Delay(75);

            Assert.Equal(2, questionEvents);
            Assert.Equal(2, hostBridge.QuestionRequestCount);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MultiLaneSessionChangeSyncsAllChangedControlSurfaces()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongTranscript(1);
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 900,
                Height = 480,
                Content = control,
            };
            var approvalEvents = 0;

            control.ApprovalRequested += (_, args) =>
            {
                if (args.Approval is not null)
                {
                    approvalEvents++;
                }
            };

            window.Show();
            await Task.Delay(75);

            fakeSession.ApplyCombinedTranscriptAndApprovalChange("msg-combined", "combined update", "approval-combined");
            await Task.Delay(75);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            var approvalCard = control.FindControl<Border>("ApprovalCard");

            Assert.NotNull(transcript);
            Assert.NotNull(approvalCard);
            Assert.Equal(2, ((IEnumerable<object>)transcript!.ItemsSource!).Count());
            Assert.True(approvalCard!.IsVisible);
            Assert.Equal(1, approvalEvents);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptHostDoesNotExposeSelectableTopLevelChrome()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongTranscript(320, includeCompactionMarkers: true);
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 900,
                Height = 420,
                Content = control,
            };

            window.Show();
            await Task.Delay(100);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            var transcriptScrollViewer = control.FindControl<ScrollViewer>("TranscriptScrollViewer");
            Assert.NotNull(transcript);
            Assert.NotNull(transcriptScrollViewer);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<ListBox>(), list => list.Name == "TranscriptItems");
            Assert.False(typeof(SelectingItemsControl).IsAssignableFrom(transcript.GetType()));

            var messages = ((IEnumerable<object>)transcript!.ItemsSource!).ToArray();
            var groups = window.GetVisualDescendants()
                .OfType<Grid>()
                .Where(group => group.Name == "TranscriptMessageGroup" && messages.Contains(group.DataContext))
                .ToArray();

            Assert.Equal(fakeSession.Messages.Count, messages.Length);
            Assert.True(groups.Length > 0);
            Assert.DoesNotContain(groups, group => group.GetVisualAncestors().Any(ancestor => ancestor is ListBoxItem));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<ListBoxItem>(), item => messages.Contains(item.DataContext));

            transcriptScrollViewer!.Offset = new Vector(transcriptScrollViewer.Offset.X, Math.Max(0, transcriptScrollViewer.Extent.Height - transcriptScrollViewer.Viewport.Height));
            await WaitForLayoutAsync(4);

            Assert.True(transcriptScrollViewer.Extent.Height >= transcriptScrollViewer.Viewport.Height);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MarkdownFormattedMessagesRenderStructuredBlocks()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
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

            window.Show();
            await Task.Delay(75);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            Assert.NotNull(transcript);
            Assert.NotNull(transcript!.ItemsSource);

            var message = ((IEnumerable<object>)transcript.ItemsSource!).Single();
            var blockKinds = ReadBlockKinds(message);

            Assert.Contains("Heading", blockKinds);
            Assert.Contains("ListItem", blockKinds);
            Assert.Contains("CodeBlock", blockKinds);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RuntimeDefaultedAssistantMarkdownRendersStructuredBlocks()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRuntimeDefaultedAssistantMarkdownMessage();
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };

            await Task.Delay(75);

            Assert.NotNull(control.DataContext);
            var messages = ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages").ToArray();
            var message = Assert.Single(messages);
            var blockKinds = ReadBlockKinds(message);

            Assert.Contains("Heading", blockKinds);
            Assert.Contains("ListItem", blockKinds);
            Assert.Contains("CodeBlock", blockKinds);
            Assert.DoesNotContain("# Markdown Test", ReadBlockDisplayText(message, 0), StringComparison.Ordinal);

            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MarkdownToggleFallsBackToRawParagraphRendering()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
            var control = new OpenCodeControl
            {
                Session = fakeSession,
                FeatureToggles = new OpenCodeFeatureToggles
                {
                    ShowMarkdown = false,
                },
            };

            await Task.Delay(75);

            Assert.NotNull(control.DataContext);
            var messages = ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages").ToArray();
            var message = Assert.Single(messages);
            var blockKinds = ReadBlockKinds(message);

            Assert.Single(blockKinds);
            Assert.Equal("Paragraph", blockKinds[0]);
            Assert.Contains("# Build Plan", ReadBlockDisplayText(message, 0), StringComparison.Ordinal);

            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task LargeGeneratedVisibleContextRendersAsCompactInspectableBlock()
    {
        await _session.Dispatch(async () =>
        {
            var payload = "generated context sentinel " + new string('A', 24_000);
            var fakeSession = FakeSession.CreateBaseline();
            fakeSession.Messages =
            [
                new OpenCodeMessage(
                    "msg-generated-context",
                    OpenCodeMessageRole.User,
                    DateTimeOffset.UtcNow,
                    [new OpenCodeTextMessagePart(payload)
                    {
                        Metadata = new Dictionary<string, string>
                        {
                            ["source"] = "host_visible_context",
                            ["label"] = "Sample host generated context",
                        },
                    }],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.Copy),
            ];
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };

            await Task.Delay(75);

            var message = Assert.Single(ReadViewModelMessages(control));
            var transcriptBlock = Assert.Single(ReadTranscriptBlocks(message));
            Assert.Equal("GeneratedContext", ReadEnumName(transcriptBlock, "Kind"));
            Assert.Empty(ReadProperty<IEnumerable<object>>(message, "TextBlocks"));
            Assert.True(ReadBoolProperty(message, "HasDiagnostics"));
            Assert.Contains(
                ReadProperty<IEnumerable<object>>(message, "DiagnosticItems"),
                item => string.Equals(ReadStringProperty(item, "Label"), "Timestamp", StringComparison.Ordinal));
            Assert.DoesNotContain("Working", ReadProperty<string>(message, "PlainText"), StringComparison.Ordinal);
            Assert.DoesNotContain("Compacted", ReadProperty<string>(message, "PlainText"), StringComparison.Ordinal);

            var generatedContext = ReadProperty<object>(transcriptBlock, "GeneratedContext");
            Assert.Contains("Sample host generated context", ReadStringProperty(generatedContext, "DisplayText"), StringComparison.Ordinal);
            Assert.Contains("generated context sentinel", ReadStringProperty(generatedContext, "PreviewText"), StringComparison.Ordinal);
            Assert.Equal(payload, ReadStringProperty(generatedContext, "FullText"));
            Assert.Equal(string.Empty, ReadStringProperty(generatedContext, "ExpandedText"));

            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MixedTranscriptRenderingSupportsTextReasoningToolsFilesMarkdownAndDiagnostics()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMixedTranscript();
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

            window.Show();
            await Task.Delay(75);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            Assert.NotNull(transcript);
            Assert.NotNull(transcript!.ItemsSource);

            var messages = ((IEnumerable<object>)transcript.ItemsSource!).ToArray();
            Assert.Equal(2, messages.Length);

            var mixedMessage = messages[1];
            Assert.True(ReadBoolProperty(mixedMessage, "HasText"));
            Assert.True(ReadBoolProperty(mixedMessage, "HasReasoning"));
            Assert.True(ReadBoolProperty(mixedMessage, "HasToolSegments"));
            Assert.True(ReadBoolProperty(mixedMessage, "HasFiles"));
            Assert.True(ReadBoolProperty(mixedMessage, "HasDiagnostics"));
            Assert.Contains("CodeBlock", ReadBlockKinds(mixedMessage));

            var toolSegments = ReadProperty<IEnumerable<object>>(mixedMessage, "ToolSegments").ToArray();
            var toolSegment = Assert.Single(toolSegments);
            Assert.Equal("bash", ReadProperty<string>(toolSegment, "ToolName"));
            Assert.Equal("Completed", ReadProperty<string>(toolSegment, "StatusText"));
            Assert.Equal("git status --short", ReadProperty<string>(toolSegment, "Output"));
            Assert.Contains("git status --short", ReadProperty<string>(toolSegment, "Input"));
            Assert.True(ReadBoolProperty(toolSegment, "HasOutput"));
            Assert.True(ReadBoolProperty(toolSegment, "HasInput"));

            Assert.False(ReadBoolProperty(toolSegment, "IsExpanded"));
            Assert.NotNull(FindToolDetailToggle(window, "bash"));

            var diagnostics = ReadProperty<IEnumerable<object>>(mixedMessage, "DiagnosticItems").ToArray();
            Assert.Contains(diagnostics, item => string.Equals(ReadStringProperty(item, "Label"), "Timestamp", StringComparison.Ordinal));
            Assert.Contains(diagnostics, item => string.Equals(ReadStringProperty(item, "Label"), "Tokens Total", StringComparison.Ordinal));
            Assert.Contains(diagnostics, item => string.Equals(ReadStringProperty(item, "Value"), "42", StringComparison.Ordinal));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptMessageGroupsProjectOrderedChildBlocksWithoutFlatteningMessages()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages =
            [
                new OpenCodeMessage(
                    "msg-ordered",
                    OpenCodeMessageRole.Assistant,
                    DateTimeOffset.UtcNow,
                    new OpenCodeMessagePart[]
                    {
                        new OpenCodeTextMessagePart("first"),
                        new OpenCodeTextMessagePart("second"),
                        new OpenCodeToolMessagePart("tool-ordered", "bash", OpenCodeToolStatus.Completed, "Bash", "done", null),
                        new OpenCodeTextMessagePart("after tool"),
                        new OpenCodeCompactionMessagePart(true, false) { MarkerId = "compact-ordered" },
                        new OpenCodeFileMessagePart("C:\\repo\\README.md", "text/markdown", "README.md"),
                    },
                    new OpenCodeMessageMetadata(null, null),
                    [new OpenCodeDiagnosticItem("tokens.total", "9")],
                    OpenCodeMessageActionAvailability.Copy),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsCompactionMarkers = true,
                SupportsDiagnostics = true,
                SupportsMessageActions = true,
            };
            var control = new OpenCodeControl { Session = fakeSession };

            await Task.Delay(75);

            var message = Assert.Single(ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages"));
            var transcriptBlocks = ReadTranscriptBlocks(message);

            Assert.Equal(5, transcriptBlocks.Length);
            Assert.Equal(["Text", "Tool", "Text", "Compaction", "File"], transcriptBlocks.Select(block => ReadEnumName(block, "Kind")).ToArray());
            Assert.Equal("first" + Environment.NewLine + "second", ReadProperty<string>(transcriptBlocks[0], "TextForCopy"));
            Assert.Equal("after tool", ReadProperty<string>(transcriptBlocks[2], "TextForCopy"));
            Assert.True(ReadBoolProperty(message, "HasDiagnostics"));
            Assert.True(ReadBoolProperty(message, "CanCopy"));
            Assert.False(ReadBoolProperty(message, "CanRetry"));

            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptMessageGroupsUseRailInsteadOfOuterBubbleCard()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMixedTranscript();
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            Assert.NotNull(transcript);
            var messages = ((IEnumerable<object>)transcript!.ItemsSource!).ToArray();
            var groups = window.GetVisualDescendants()
                .OfType<Grid>()
                .Where(grid => grid.Name == "TranscriptMessageGroup" && messages.Contains(grid.DataContext))
                .ToArray();
            var rails = window.GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.Name == "TranscriptMessageRail" && messages.Contains(border.DataContext))
                .ToArray();

            Assert.Equal(messages.Length, groups.Length);
            Assert.Equal(messages.Length, rails.Length);
            Assert.All(rails, rail => Assert.True(rail.Bounds.Height > 0, "Each transcript group should have a visible rail."));
            Assert.DoesNotContain(
                window.GetVisualDescendants().OfType<Border>(),
                border => messages.Contains(border.DataContext)
                          && border.Background is not null
                          && border.BorderThickness == new Thickness(1)
                          && border.CornerRadius.TopLeft >= 16);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "TranscriptRendering")]
    public async Task TranscriptUserTextBubblesRightAlignWhenShortAndUseAvailableWidthWhenLong()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            const string shortPrompt = "test";
            var longPrompt = string.Join(" ", Enumerable.Repeat("Long user prompt text should wrap across the available transcript width", 8));
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages =
            [
                new OpenCodeMessage(
                    "msg-short-user",
                    OpenCodeMessageRole.User,
                    now.AddMinutes(-2),
                    [new OpenCodeTextMessagePart(shortPrompt)],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage(
                    "msg-long-user",
                    OpenCodeMessageRole.User,
                    now.AddMinutes(-1),
                    [new OpenCodeTextMessagePart(longPrompt)],
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.None),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 520, Height = 520, Content = control };

            window.Show();
            await WaitForLayoutAsync(4);

            var messages = ReadViewModelMessages(control).ToArray();
            var shortMessage = Assert.Single(messages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-short-user", StringComparison.Ordinal));
            var longMessage = Assert.Single(messages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-long-user", StringComparison.Ordinal));
            var shortGroup = Assert.Single(window.GetVisualDescendants().OfType<Grid>().Where(grid => grid.Name == "TranscriptMessageGroup" && ReferenceEquals(grid.DataContext, shortMessage)));
            var longGroup = Assert.Single(window.GetVisualDescendants().OfType<Grid>().Where(grid => grid.Name == "TranscriptMessageGroup" && ReferenceEquals(grid.DataContext, longMessage)));
            var shortBubble = FindTranscriptTextBubble(window, shortPrompt);
            var longBubble = FindTranscriptTextBubble(window, longPrompt);
            var shortGroupBounds = GetBoundsRelativeTo(shortGroup, control);
            var longGroupBounds = GetBoundsRelativeTo(longGroup, control);
            var shortBubbleBounds = GetBoundsRelativeTo(shortBubble, control);
            var longBubbleBounds = GetBoundsRelativeTo(longBubble, control);
            var contentLaneMargin = ReadResource<Thickness>(control, "OpenCodeControlTranscriptContentLaneMargin");
            const double userRailColumnWidth = 6;
            var shortContentRight = shortGroupBounds.Right - userRailColumnWidth;
            var longContentRight = longGroupBounds.Right - userRailColumnWidth;
            var shortContentWidth = shortContentRight - (shortGroupBounds.Left + contentLaneMargin.Left);
            var longContentWidth = longContentRight - (longGroupBounds.Left + contentLaneMargin.Left);

            Assert.InRange(Math.Abs(shortBubbleBounds.Right - shortContentRight), 0, 1.5);
            Assert.True(shortBubbleBounds.Width < shortContentWidth * 0.5, "Short user prompts should shrink to content instead of filling the whole row.");
            Assert.InRange(Math.Abs(longBubbleBounds.Right - longContentRight), 0, 1.5);
            Assert.True(longBubbleBounds.Width > longContentWidth * 0.70, "Long user prompts should keep using the available transcript width before wrapping.");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptCollapsesCompletedRuntimeWorkBoundaryToWorkingRow()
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
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary(
                    "work-1",
                    "msg-start",
                    ["msg-tool"],
                    Array.Empty<string>(),
                    "msg-final",
                    OpenCodeTranscriptWorkBoundaryStatus.Complete),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(3, messages.Length);
            Assert.Equal("msg-start", ReadProperty<string>(messages[0], "Id"));
            Assert.StartsWith("oca-working:", ReadProperty<string>(messages[1], "Id"), StringComparison.Ordinal);
            Assert.Equal("msg-final", ReadProperty<string>(messages[2], "Id"));
            Assert.Equal("Working", ReadEnumName(Assert.Single(ReadTranscriptBlocks(messages[1])), "Kind"));
            Assert.False(ReadBoolProperty(messages[1], "HasTurnFooter"));
            Assert.Equal("build - openai/gpt-5.5/low", ReadProperty<string>(messages[2], "TurnFooterText"));
            var working = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(messages[1])), "Working");
            var diagnostics = await control.ExportDiagnosticSnapshotAsync(new OpenCodeDiagnosticCaptureOptions(IncludeText: true));
            Assert.Equal(["msg-start", "msg-tool", "msg-final"], diagnostics.Projection.RawMessageIds);
            Assert.Equal(["work-1"], diagnostics.Projection.WorkBoundaryIds);
            Assert.Contains(diagnostics.Projection.ProjectedRowIds, id => id.StartsWith("oca-working:", StringComparison.Ordinal));
            Assert.Contains(diagnostics.Projection.Decisions, decision => decision.Contains("work-1: accepted", StringComparison.Ordinal));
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
            await Task.Delay(100);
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
            await Task.Delay(100);
            Assert.Contains(window.GetVisualDescendants().OfType<Button>(), button =>
                IsEffectivelyVisible(button)
                && AutomationProperties.GetName(button) == "Copy tool output");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptRebuildsVisualRowsWhenWorkBoundaryReplacesToolRowWithWorkingRow()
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
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var messages = ReadViewModelMessages(control);
            var collectionActions = new List<NotifyCollectionChangedAction>();
            Assert.IsAssignableFrom<INotifyCollectionChanged>(messages).CollectionChanged += (_, args) => collectionActions.Add(args.Action);
            Assert.Contains("I will inspect the workspace.", VisibleText(window));
            Assert.Contains("Final summarized answer", VisibleText(window));

            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary(
                    "work-1",
                    "msg-start",
                    ["msg-tool"],
                    Array.Empty<string>(),
                    "msg-final",
                    OpenCodeTranscriptWorkBoundaryStatus.Complete),
            ];
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Capabilities);

            await WaitUntilAsync(
                () => ReadViewModelMessages(control).Select(message => ReadProperty<string>(message, "Id")).Any(id => id.StartsWith("oca-working:", StringComparison.Ordinal)),
                TimeSpan.FromSeconds(2));
            await Task.Delay(100);

            var ids = ReadViewModelMessages(control).Select(message => ReadProperty<string>(message, "Id")).ToArray();
            Assert.Equal(3, ids.Length);
            Assert.Equal("msg-start", ids[0]);
            Assert.StartsWith("oca-working:", ids[1], StringComparison.Ordinal);
            Assert.Equal("msg-final", ids[2]);
            Assert.Contains(NotifyCollectionChangedAction.Reset, collectionActions);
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
    public async Task TranscriptKeepsWorkingRowsDistinctWhenRuntimeReusesWorkIds()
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
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary(
                    "reused-work-id",
                    "msg-first-user",
                    ["msg-first-tool"],
                    Array.Empty<string>(),
                    "msg-first-final",
                    OpenCodeTranscriptWorkBoundaryStatus.Complete),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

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
            fakeSession.WorkBoundaries =
            [
                .. fakeSession.WorkBoundaries,
                new OpenCodeTranscriptWorkBoundary(
                    "reused-work-id",
                    "msg-second-user",
                    ["msg-second-tool"],
                    Array.Empty<string>(),
                    "msg-second-final",
                    OpenCodeTranscriptWorkBoundaryStatus.Complete),
            ];
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Capabilities);
            await Task.Delay(100);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(
                [
                    "msg-first-user",
                    "oca-working:reused-work-id:msg-first-user:msg-first-final:pre",
                    "msg-first-final",
                    "msg-second-user",
                    "oca-working:reused-work-id:msg-second-user:msg-second-final:pre",
                    "msg-second-final",
                ],
                messages.Select(message => ReadProperty<string>(message, "Id")).ToArray());

            var workingMessages = messages
                .Where(message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal))
                .ToArray();
            Assert.Equal(2, workingMessages.Length);
            Assert.NotEqual(ReadProperty<string>(workingMessages[0], "Id"), ReadProperty<string>(workingMessages[1], "Id"));

            var firstWorking = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(workingMessages[0])), "Working");
            var secondWorking = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(workingMessages[1])), "Working");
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
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary(
                    "work-final-filter",
                    "msg-start",
                    ["msg-tool", "msg-final"],
                    Array.Empty<string>(),
                    "msg-final",
                    OpenCodeTranscriptWorkBoundaryStatus.Complete),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(["msg-start", "oca-working:work-final-filter:msg-start:msg-final:pre", "msg-final"], messages.Select(message => ReadProperty<string>(message, "Id")).ToArray());
            var working = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(messages[1])), "Working");
            var hiddenMessage = Assert.Single(ReadProperty<IEnumerable<object>>(working, "Messages"));
            Assert.Equal("msg-tool", ReadProperty<string>(hiddenMessage, "Id"));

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
    public async Task TranscriptSuppressesDuplicateWorkingProjectionForOverlappingHiddenMessages()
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
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-first", "msg-first-user", ["msg-shared-tool"], Array.Empty<string>(), "msg-first-final", OpenCodeTranscriptWorkBoundaryStatus.Complete),
                new OpenCodeTranscriptWorkBoundary("work-second", "msg-second-user", ["msg-shared-tool"], Array.Empty<string>(), "msg-second-final", OpenCodeTranscriptWorkBoundaryStatus.Complete),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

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
    public async Task TranscriptDoesNotProjectWorkingRowWhenFinalOutputDuplicatesToolPreamble()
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
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-duplicate-final", "msg-user", ["msg-tool-plan", "msg-tool-result"], Array.Empty<string>(), "msg-duplicate-preamble", OpenCodeTranscriptWorkBoundaryStatus.Complete),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.DoesNotContain(messages, message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal));
            Assert.Equal(["msg-user", "msg-tool-plan", "msg-tool-result", "msg-duplicate-preamble"], messages.Select(message => ReadProperty<string>(message, "Id")).ToArray());

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptPreservesRawBoundaryContentWhenAuthoritativeBoundaryGateIsDisabled()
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
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary(
                    "work-1",
                    "msg-start",
                    ["msg-tool"],
                    Array.Empty<string>(),
                    "msg-final",
                    OpenCodeTranscriptWorkBoundaryStatus.Complete),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(["msg-start", "msg-tool", "msg-final"], messages.Select(message => ReadProperty<string>(message, "Id")).ToArray());
            Assert.DoesNotContain(messages, message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptDoesNotShowWorkingRowWhenBoundaryHidesNoMessages()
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
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary(
                    "work-1",
                    "msg-start",
                    Array.Empty<string>(),
                    Array.Empty<string>(),
                    "msg-final",
                    OpenCodeTranscriptWorkBoundaryStatus.Complete),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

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
    public async Task TranscriptKeepsLaterFinalOutputVisibleWhenBoundaryIntermediateIdsAreBroad()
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
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary(
                    "work-1",
                    "msg-first-start",
                    ["msg-second-final"],
                    Array.Empty<string>(),
                    "msg-first-final",
                    OpenCodeTranscriptWorkBoundaryStatus.Complete),
                new OpenCodeTranscriptWorkBoundary(
                    "work-2",
                    "msg-second-start",
                    Array.Empty<string>(),
                    Array.Empty<string>(),
                    "msg-second-final",
                    OpenCodeTranscriptWorkBoundaryStatus.Complete),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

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
    public async Task TranscriptDoesNotCollapseStaticHistoryWhenWorkBoundariesAreIncomplete()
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
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary(
                    "work-1",
                    "msg-start",
                    ["msg-intermediate"],
                    Array.Empty<string>(),
                    null,
                    OpenCodeTranscriptWorkBoundaryStatus.Incomplete),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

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
    public async Task TranscriptProjectsCompactionBoundaryWithExpandableArchiveFirst()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-start", OpenCodeMessageRole.User, now.AddMinutes(-6), [new OpenCodeTextMessagePart("Start work")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-pre", OpenCodeMessageRole.Assistant, now.AddMinutes(-5), [new OpenCodeToolMessagePart("call-pre", "bash", OpenCodeToolStatus.Completed, "pre tool", "pre tool output", null)], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact", OpenCodeMessageRole.User, now.AddMinutes(-4), [new OpenCodeCompactionMessagePart(true, false) { MarkerId = "marker-1", TailStartMessageId = "tail-1" }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary", OpenCodeMessageRole.Assistant, now.AddMinutes(-3), [new OpenCodeTextMessagePart("Summary preview with full details")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-continue", OpenCodeMessageRole.User, now.AddMinutes(-2), [new OpenCodeTextMessagePart("continue") { IsSynthetic = true, Metadata = new Dictionary<string, string> { ["compaction_continue"] = "true" } }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-post", OpenCodeMessageRole.Assistant, now.AddMinutes(-1), [new OpenCodeToolMessagePart("call-post", "bash", OpenCodeToolStatus.Completed, "post tool", "post tool output", null)], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-continue", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-final", OpenCodeMessageRole.Assistant, now, [new OpenCodeTextMessagePart("Final answer")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-continue", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-1", "msg-start", ["msg-pre", "msg-post"], ["msg-compact"], "msg-final", OpenCodeTranscriptWorkBoundaryStatus.Complete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse("msg-compact", "msg-summary", "Summary preview", "Summary preview with full details", ["msg-pre"], ["msg-post"], ["msg-continue"], [], "marker-1", "tail-1"),
                },
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 420, Height = 760, Content = control };

            window.Show();
            await Task.Delay(100);
            Assert.Equal(new Thickness(24, 0, 0, 0), ReadResource<Thickness>(control, "OpenCodeControlTranscriptContentLaneMargin"));
            Assert.False(control.Resources.TryGetResource("OpenCodeControlTranscriptNestedRegionMargin", null, out _));

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(5, messages.Length);
            Assert.StartsWith("oca-compacted:", ReadProperty<string>(messages[0], "Id"), StringComparison.Ordinal);
            Assert.Equal("CompactionSummary", ReadEnumName(Assert.Single(ReadTranscriptBlocks(messages[0])), "Kind"));
            Assert.Equal("Assistant", ReadProperty<string>(messages[0], "Role"));
            Assert.False(ReadBoolProperty(messages[0], "ShowHeader"));
            Assert.Equal("msg-summary", ReadProperty<string>(messages[1], "Id"));
            Assert.StartsWith("oca-original-prompt:", ReadProperty<string>(messages[2], "Id"), StringComparison.Ordinal);
            Assert.Equal("Working", ReadEnumName(Assert.Single(ReadTranscriptBlocks(messages[3])), "Kind"));
            Assert.Equal("Assistant", ReadProperty<string>(messages[3], "Role"));
            Assert.False(ReadBoolProperty(messages[3], "ShowHeader"));
            Assert.Equal("msg-final", ReadProperty<string>(messages[4], "Id"));
            var topLevelIds = messages.Select(message => ReadProperty<string>(message, "Id")).ToArray();
            Assert.Contains("msg-summary", topLevelIds);
            Assert.Contains(topLevelIds, id => id.StartsWith("oca-original-prompt:", StringComparison.Ordinal));

            var compacted = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(messages[0])), "CompactionSummary");
            Assert.Equal("Compacted - Summary preview", ReadProperty<string>(compacted, "DisplayText"));
            Assert.False(ReadProperty<bool>(compacted, "IsExpanded"));
            var secondWorking = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(messages[3])), "Working");

            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = compacted }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);

            Assert.True(ReadProperty<bool>(compacted, "IsExpanded"));
            var compactedMessages = ReadProperty<IEnumerable<object>>(compacted, "Messages").ToArray();
            Assert.DoesNotContain(compactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-start", StringComparison.Ordinal));
            Assert.DoesNotContain(compactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-summary", StringComparison.Ordinal));
            Assert.DoesNotContain(compactedMessages, message => ReadProperty<string>(message, "Id").StartsWith("oca-original-prompt:", StringComparison.Ordinal));
            var nestedOriginalPromptMessage = messages[2];
            Assert.Equal("User", ReadProperty<string>(nestedOriginalPromptMessage, "Role"));
            Assert.Equal(6, ReadProperty<int>(nestedOriginalPromptMessage, "TranscriptBracketColumn"));
            Assert.False(ReadBoolProperty(nestedOriginalPromptMessage, "CanRetry"));
            var originalPrompt = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(nestedOriginalPromptMessage)), "OriginalPrompt");
            Assert.Equal("Start work", ReadProperty<string>(originalPrompt, "Text"));
            var originalPromptCopy = Assert.Single(window.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => IsEffectivelyVisible(button)
                    && AutomationProperties.GetName(button) == "Copy message"
                    && ReadStringProperty(button.DataContext!, "Id").StartsWith("oca-original-prompt:", StringComparison.Ordinal)));
            var originalPromptBlock = Assert.Single(window.GetVisualDescendants()
                .OfType<Border>()
                .Where(border => IsEffectivelyVisible(border) && border.Name == "OriginalPromptBlock"));
            var originalPromptBounds = GetBoundsRelativeTo(originalPromptBlock, control);
            var originalPromptCopyBounds = GetBoundsRelativeTo(originalPromptCopy, control);
            Assert.InRange(originalPromptCopyBounds.Left - originalPromptBounds.Right, 0, 8);
            Assert.InRange(Math.Abs(originalPromptCopyBounds.Bottom - originalPromptBounds.Bottom), 0, 2.5);
            Assert.True(ReadBoolProperty(nestedOriginalPromptMessage, "HasDiagnostics"));
            var fallbackDiagnostics = ReadProperty<IEnumerable<object>>(nestedOriginalPromptMessage, "DiagnosticItems").ToArray();
            Assert.Contains(fallbackDiagnostics, item => string.Equals(ReadStringProperty(item, "Label"), "Projection", StringComparison.Ordinal));
            Assert.Contains(fallbackDiagnostics, item => ReadStringProperty(item, "Value").Contains("Display-only fallback prompt", StringComparison.Ordinal));
            var nestedPreWorkingMessage = Assert.Single(compactedMessages, message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal));
            var nestedPreWorking = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(nestedPreWorkingMessage)), "Working");
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = nestedPreWorking }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            var preMessage = Assert.Single(ReadProperty<IEnumerable<object>>(nestedPreWorking, "Messages"));
            var preTool = ReadProperty<object>(Assert.Single(ReadProperty<IEnumerable<object>>(preMessage, "Blocks")), "Tool");
            Assert.Equal("pre tool output", ReadProperty<string>(preTool, "Output"));

            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = secondWorking }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);

            Assert.True(ReadProperty<bool>(secondWorking, "IsExpanded"));
            Assert.Null(fakeSession.LastCompactionRecallReference);
            Assert.Contains(window.GetVisualDescendants().OfType<Control>(), element =>
                element.IsVisible
                && AutomationProperties.GetName(element) == "Compaction summary detail region");
            var secondWorkingMessage = Assert.Single(ReadProperty<IEnumerable<object>>(secondWorking, "Messages"));
            var secondWorkingTool = ReadProperty<object>(Assert.Single(ReadProperty<IEnumerable<object>>(secondWorkingMessage, "Blocks")), "Tool");
            Assert.Equal("post tool output", ReadProperty<string>(secondWorkingTool, "Output"));
            var workingDetailRegions = window.GetVisualDescendants().OfType<ItemsControl>().Where(element => element.Name == "WorkingTranscriptDetailRegion" && IsTranscriptBlockKind(element.DataContext, "Working")).ToArray();
            Assert.True(workingDetailRegions.Length >= 2, "Expanded archive and post-compaction Working rows should both expose normal transcript detail regions.");
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Control>(), element => element.Margin.Left < 0 || element.Margin.Top < 0 || element.Margin.Right < 0 || element.Margin.Bottom < 0);
            Assert.Contains(ReadViewModelMessages(control), message => ReadTranscriptBlocks(message).Any(block => IsTranscriptBlockKind(block, "CompactionSummary")));
            Assert.Contains("Compacted - Summary preview", VisibleText(window));
            var compactedRangeButtons = window.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => IsEffectivelyVisible(button) && Equals(button.Content, "Show compacted range"))
                .ToArray();
            Assert.Empty(compactedRangeButtons);
            Assert.All(
                window.GetVisualDescendants().OfType<Grid>().Where(grid => grid.Name == "TranscriptMessageGroup"),
                group => AssertHorizontallyContainedInControl(GetBoundsRelativeTo(group, control), control, "expanded transcript message group"));

            var snapshot = await control.ExportSessionSnapshotAsync();
            Assert.NotNull(snapshot.TranscriptPresentationState);
            var expansionKeys = snapshot.TranscriptPresentationState!.DetailExpansionStates.Select(state => state.DetailKey).ToArray();
            Assert.Contains(expansionKeys, key => key.StartsWith("v1:working|", StringComparison.Ordinal));
            Assert.DoesNotContain(expansionKeys, key => key.StartsWith("v1:compaction-summary|", StringComparison.Ordinal));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptProjectsOverflowReplayCompactionBoundaryAsArchiveRow()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-prior-user", OpenCodeMessageRole.User, now.AddMinutes(-8), [new OpenCodeTextMessagePart("Earlier prompt")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-prior-final", OpenCodeMessageRole.Assistant, now.AddMinutes(-7), [new OpenCodeTextMessagePart("Earlier answer")], new OpenCodeMessageMetadata(new OpenCodeModelSelection("anthropic", "claude-opus", "thinking"), "plan") { ParentMessageId = "msg-prior-user", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-start", OpenCodeMessageRole.User, now.AddMinutes(-6), [new OpenCodeTextMessagePart("Start work")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-pre", OpenCodeMessageRole.Assistant, now.AddMinutes(-5), [new OpenCodeTextMessagePart("Raw pre-compaction work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact", OpenCodeMessageRole.User, now.AddMinutes(-4), [new OpenCodeCompactionMessagePart(true, true) { MarkerId = "marker-1", TailStartMessageId = "tail-1" }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary", OpenCodeMessageRole.Assistant, now.AddMinutes(-3), [new OpenCodeTextMessagePart("Overflow summary with full details")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-replay", OpenCodeMessageRole.User, now.AddMinutes(-2), [new OpenCodeTextMessagePart("replayed prompt") { Metadata = new Dictionary<string, string> { ["compaction_replay"] = "true", ["compaction_replay_source_message_id"] = "msg-start" } }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-post", OpenCodeMessageRole.Assistant, now.AddMinutes(-1), [new OpenCodeTextMessagePart("Raw post-compaction work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-replay", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-final", OpenCodeMessageRole.Assistant, now, [new OpenCodeTextMessagePart("Final answer")], new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.5", "low"), "build") { ParentMessageId = "msg-replay", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-1", "msg-start", ["msg-pre", "msg-post"], ["msg-compact"], "msg-final", OpenCodeTranscriptWorkBoundaryStatus.Complete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse("msg-compact", "msg-summary", "Overflow summary", "Overflow summary with full details", ["msg-pre"], ["msg-post"], [], ["msg-replay"], "marker-1", "tail-1"),
                },
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(5, messages.Length);
            Assert.StartsWith("oca-compacted:", ReadProperty<string>(messages[0], "Id"), StringComparison.Ordinal);
            Assert.Equal("CompactionSummary", ReadEnumName(Assert.Single(ReadTranscriptBlocks(messages[0])), "Kind"));
            Assert.Equal("msg-summary", ReadProperty<string>(messages[1], "Id"));
            Assert.StartsWith("oca-original-prompt:", ReadProperty<string>(messages[2], "Id"), StringComparison.Ordinal);
            Assert.Equal("Working", ReadEnumName(Assert.Single(ReadTranscriptBlocks(messages[3])), "Kind"));
            Assert.Equal("msg-final", ReadProperty<string>(messages[4], "Id"));
            var topLevelIds = messages.Select(message => ReadProperty<string>(message, "Id")).ToArray();
            Assert.Contains("msg-summary", topLevelIds);
            Assert.Contains(topLevelIds, id => id.StartsWith("oca-original-prompt:", StringComparison.Ordinal));
            Assert.False(ReadBoolProperty(messages[0], "HasTurnFooter"));
            Assert.False(ReadBoolProperty(messages[1], "HasTurnFooter"));
            Assert.Equal("build - openai/gpt-5.5/low", ReadProperty<string>(messages[4], "TurnFooterText"));

            var compacted = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(messages[0])), "CompactionSummary");
            Assert.Equal("Compacted - Overflow summary", ReadProperty<string>(compacted, "DisplayText"));
            var visibleText = window.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsVisible).Select(block => block.Text).ToArray();
            Assert.Contains("Compacted - Overflow summary", visibleText);
            Assert.Contains("replayed prompt", visibleText);
            Assert.DoesNotContain("Original prompt", visibleText);
            Assert.Contains("Final answer", visibleText);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Copy original prompt");
            Assert.DoesNotContain("Earlier prompt", visibleText);
            Assert.DoesNotContain("Earlier answer", visibleText);
            Assert.DoesNotContain("Compacted - context overflow", visibleText);
            Assert.DoesNotContain("Start work", visibleText);

            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = compacted }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            var compactedMessages = ReadProperty<IEnumerable<object>>(compacted, "Messages").ToArray();
            var archivedFinal = Assert.Single(compactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-prior-final", StringComparison.Ordinal));
            Assert.Equal("plan - anthropic/claude-opus/thinking", ReadProperty<string>(archivedFinal, "TurnFooterText"));
            Assert.DoesNotContain(compactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-summary", StringComparison.Ordinal));
            Assert.DoesNotContain(compactedMessages, message => ReadProperty<string>(message, "Id").StartsWith("oca-original-prompt:", StringComparison.Ordinal));
            var nestedOriginalPromptMessage = messages[2];
            var originalPrompt = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(nestedOriginalPromptMessage)), "OriginalPrompt");
            Assert.Equal("replayed prompt", ReadProperty<string>(originalPrompt, "Text"));
            var replayDiagnostics = ReadProperty<IEnumerable<object>>(nestedOriginalPromptMessage, "DiagnosticItems").ToArray();
            Assert.DoesNotContain(replayDiagnostics, item => string.Equals(ReadStringProperty(item, "Label"), "Projection", StringComparison.Ordinal));
            visibleText = window.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsVisible).Select(block => block.Text).ToArray();
            Assert.Contains("Overflow summary with full details", visibleText);
            Assert.Contains("replayed prompt", visibleText);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptProjectsRepeatedRouteBackedCompactionsAsSeparateArchiveRows()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-start-1", OpenCodeMessageRole.User, now.AddMinutes(-13), [new OpenCodeTextMessagePart("First prompt")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-pre-1", OpenCodeMessageRole.Assistant, now.AddMinutes(-12), [new OpenCodeTextMessagePart("First raw work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start-1", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact-1", OpenCodeMessageRole.User, now.AddMinutes(-11), [new OpenCodeCompactionMessagePart(true, true) { MarkerId = "marker-1", TailStartMessageId = "tail-1" }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary-1", OpenCodeMessageRole.Assistant, now.AddMinutes(-10), [new OpenCodeTextMessagePart("First summary full text")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact-1", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-continue-1", OpenCodeMessageRole.User, now.AddMinutes(-9), [new OpenCodeTextMessagePart("continue") { IsSynthetic = true, Metadata = new Dictionary<string, string> { ["compaction_continue"] = "true" } }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-replay-1", OpenCodeMessageRole.User, now.AddMinutes(-8), [new OpenCodeTextMessagePart("Replay prompt one") { Metadata = new Dictionary<string, string> { ["compaction_replay"] = "true", ["compaction_replay_source_message_id"] = "msg-start-1" } }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-final-1", OpenCodeMessageRole.Assistant, now.AddMinutes(-7), [new OpenCodeTextMessagePart("First final answer")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-replay-1", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-start-2", OpenCodeMessageRole.User, now.AddMinutes(-6), [new OpenCodeTextMessagePart("Second prompt")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-pre-2", OpenCodeMessageRole.Assistant, now.AddMinutes(-5), [new OpenCodeTextMessagePart("Second raw work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start-2", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact-2", OpenCodeMessageRole.User, now.AddMinutes(-4), [new OpenCodeCompactionMessagePart(true, true) { MarkerId = "marker-2", TailStartMessageId = "tail-2" }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary-2", OpenCodeMessageRole.Assistant, now.AddMinutes(-3), [new OpenCodeTextMessagePart("Second summary full text")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact-2", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-continue-2", OpenCodeMessageRole.User, now.AddMinutes(-2), [new OpenCodeTextMessagePart("continue") { IsSynthetic = true, Metadata = new Dictionary<string, string> { ["compaction_continue"] = "true" } }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-replay-2", OpenCodeMessageRole.User, now.AddMinutes(-1), [new OpenCodeTextMessagePart("Replay prompt two") { Metadata = new Dictionary<string, string> { ["compaction_replay"] = "true", ["compaction_replay_source_message_id"] = "msg-start-2" } }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-final-2", OpenCodeMessageRole.Assistant, now, [new OpenCodeTextMessagePart("Second final answer")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-replay-2", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-start-3", OpenCodeMessageRole.User, now.AddMinutes(1), [new OpenCodeTextMessagePart("Third prompt")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-pre-3", OpenCodeMessageRole.Assistant, now.AddMinutes(2), [new OpenCodeTextMessagePart("Third raw work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start-3", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact-3", OpenCodeMessageRole.User, now.AddMinutes(3), [new OpenCodeCompactionMessagePart(true, true) { MarkerId = "marker-3", TailStartMessageId = "tail-3" }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary-3", OpenCodeMessageRole.Assistant, now.AddMinutes(4), [new OpenCodeTextMessagePart("Third summary full text")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact-3", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-continue-3", OpenCodeMessageRole.User, now.AddMinutes(5), [new OpenCodeTextMessagePart("continue") { IsSynthetic = true, Metadata = new Dictionary<string, string> { ["compaction_continue"] = "true" } }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-replay-3", OpenCodeMessageRole.User, now.AddMinutes(6), [new OpenCodeTextMessagePart("Replay prompt three") { Metadata = new Dictionary<string, string> { ["compaction_replay"] = "true", ["compaction_replay_source_message_id"] = "msg-start-3" } }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-final-3", OpenCodeMessageRole.Assistant, now.AddMinutes(7), [new OpenCodeTextMessagePart("Latest final answer")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-replay-3", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-1", "msg-start-1", ["msg-pre-1"], ["msg-compact-1"], "msg-final-1", OpenCodeTranscriptWorkBoundaryStatus.Complete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse("msg-compact-1", "msg-summary-1", "First summary", "First summary full text", ["msg-pre-1"], [], ["msg-continue-1"], ["msg-replay-1"], "marker-1", "tail-1"),
                },
                new OpenCodeTranscriptWorkBoundary("work-2", "msg-start-2", ["msg-pre-2"], ["msg-compact-2"], "msg-final-2", OpenCodeTranscriptWorkBoundaryStatus.Complete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse("msg-compact-2", "msg-summary-2", "Second summary", "Second summary full text", ["msg-pre-2"], [], ["msg-continue-2"], ["msg-replay-2"], "marker-2", "tail-2"),
                },
                new OpenCodeTranscriptWorkBoundary("work-3", "msg-start-3", ["msg-pre-3"], ["msg-compact-3"], "msg-final-3", OpenCodeTranscriptWorkBoundaryStatus.Complete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse("msg-compact-3", "msg-summary-3", "Third summary", "Third summary full text", ["msg-pre-3"], [], ["msg-continue-3"], ["msg-replay-3"], "marker-3", "tail-3"),
                },
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 760, Content = control };

            window.Show();
            await Task.Delay(100);

            var messages = ReadViewModelMessages(control).ToArray();
            var compactionBlocks = messages
                .SelectMany(ReadTranscriptBlocks)
                .Where(block => IsTranscriptBlockKind(block, "CompactionSummary"))
                .ToArray();
            Assert.Equal(3, compactionBlocks.Length);
            Assert.Contains(compactionBlocks, block => string.Equals(ReadProperty<string>(ReadProperty<object>(block, "CompactionSummary"), "DisplayText"), "Compacted - First summary", StringComparison.Ordinal));
            Assert.Contains(compactionBlocks, block => string.Equals(ReadProperty<string>(ReadProperty<object>(block, "CompactionSummary"), "DisplayText"), "Compacted - Second summary", StringComparison.Ordinal));
            Assert.Contains(compactionBlocks, block => string.Equals(ReadProperty<string>(ReadProperty<object>(block, "CompactionSummary"), "DisplayText"), "Compacted - Third summary", StringComparison.Ordinal));

            var topLevelIds = messages.Select(message => ReadProperty<string>(message, "Id")).ToArray();
            Assert.Equal(6, topLevelIds.Length);
            Assert.StartsWith("oca-compacted:", topLevelIds[0], StringComparison.Ordinal);
            Assert.StartsWith("oca-compacted:", topLevelIds[1], StringComparison.Ordinal);
            Assert.StartsWith("oca-compacted:", topLevelIds[2], StringComparison.Ordinal);
            Assert.DoesNotContain("msg-summary-1", topLevelIds);
            Assert.DoesNotContain("msg-summary-2", topLevelIds);
            Assert.Contains("msg-summary-3", topLevelIds);
            Assert.Single(topLevelIds, id => id.StartsWith("oca-original-prompt:", StringComparison.Ordinal));
            Assert.Contains("msg-final-3", topLevelIds);
            Assert.DoesNotContain("msg-final-2", topLevelIds);
            Assert.DoesNotContain("msg-final-1", topLevelIds);
            foreach (var hiddenId in new[] { "msg-start-1", "msg-pre-1", "msg-compact-1", "msg-continue-1", "msg-replay-1", "msg-start-2", "msg-pre-2", "msg-compact-2", "msg-continue-2", "msg-replay-2", "msg-start-3", "msg-pre-3", "msg-compact-3", "msg-continue-3", "msg-replay-3" })
            {
                Assert.DoesNotContain(hiddenId, topLevelIds);
            }

            var visibleText = VisibleText(window);
            Assert.Contains("Compacted - First summary", visibleText);
            Assert.Contains("Compacted - Second summary", visibleText);
            Assert.DoesNotContain("First summary full text", visibleText);
            Assert.DoesNotContain("Second summary full text", visibleText);
            Assert.Contains("Third summary full text", visibleText);
            Assert.DoesNotContain("Replay prompt one", visibleText);
            Assert.DoesNotContain("Replay prompt two", visibleText);
            Assert.Contains("Replay prompt three", visibleText);
            Assert.Contains("Latest final answer", visibleText);
            Assert.DoesNotContain("Second final answer", visibleText);
            Assert.DoesNotContain("First final answer", visibleText);
            Assert.DoesNotContain("First raw work", visibleText);
            Assert.DoesNotContain("Second raw work", visibleText);
            Assert.DoesNotContain("Compacted - context overflow", visibleText);
            Assert.DoesNotContain("continue", visibleText);

            var firstCompacted = ReadProperty<object>(compactionBlocks[0], "CompactionSummary");
            var secondCompacted = ReadProperty<object>(compactionBlocks[1], "CompactionSummary");
            var thirdCompacted = ReadProperty<object>(compactionBlocks[2], "CompactionSummary");
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = firstCompacted }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            Assert.True(ReadProperty<bool>(firstCompacted, "IsExpanded"));
            Assert.False(ReadProperty<bool>(secondCompacted, "IsExpanded"));
            Assert.False(ReadProperty<bool>(thirdCompacted, "IsExpanded"));
            var firstCompactedMessages = ReadProperty<IEnumerable<object>>(firstCompacted, "Messages").ToArray();
            Assert.DoesNotContain(firstCompactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-summary-1", StringComparison.Ordinal));
            Assert.DoesNotContain(firstCompactedMessages, message => ReadProperty<string>(message, "Id").StartsWith("oca-original-prompt:", StringComparison.Ordinal));

            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = secondCompacted }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            Assert.False(ReadProperty<bool>(firstCompacted, "IsExpanded"));
            Assert.True(ReadProperty<bool>(secondCompacted, "IsExpanded"));
            Assert.False(ReadProperty<bool>(thirdCompacted, "IsExpanded"));
            var secondCompactedMessages = ReadProperty<IEnumerable<object>>(secondCompacted, "Messages").ToArray();
            Assert.Equal("msg-summary-1", ReadProperty<string>(secondCompactedMessages[0], "Id"));
            Assert.DoesNotContain(secondCompactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-summary-2", StringComparison.Ordinal));
            var secondPromptMessage = Assert.Single(secondCompactedMessages, message => ReadProperty<string>(message, "Id").StartsWith("oca-original-prompt:", StringComparison.Ordinal));
            Assert.Equal(secondPromptMessage, secondCompactedMessages[1]);
            Assert.Equal("Replay prompt one", ReadProperty<string>(ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(secondPromptMessage)), "OriginalPrompt"), "Text"));
            Assert.DoesNotContain(secondCompactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-start-1", StringComparison.Ordinal));
            Assert.DoesNotContain(secondCompactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-continue-1", StringComparison.Ordinal));
            Assert.DoesNotContain(secondCompactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-replay-1", StringComparison.Ordinal));

            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = thirdCompacted }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            Assert.False(ReadProperty<bool>(secondCompacted, "IsExpanded"));
            Assert.True(ReadProperty<bool>(thirdCompacted, "IsExpanded"));
            var thirdCompactedMessages = ReadProperty<IEnumerable<object>>(thirdCompacted, "Messages").ToArray();
            Assert.Equal("msg-summary-2", ReadProperty<string>(thirdCompactedMessages[0], "Id"));
            var thirdCarriedPrompt = Assert.Single(thirdCompactedMessages, message => ReadProperty<string>(message, "Id").StartsWith("oca-original-prompt:", StringComparison.Ordinal));
            Assert.Equal(thirdCarriedPrompt, thirdCompactedMessages[1]);
            Assert.Equal("Replay prompt two", ReadProperty<string>(ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(thirdCarriedPrompt)), "OriginalPrompt"), "Text"));
            Assert.DoesNotContain(thirdCompactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-summary-3", StringComparison.Ordinal));
            Assert.DoesNotContain(thirdCompactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-start-2", StringComparison.Ordinal));
            Assert.DoesNotContain(thirdCompactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-continue-2", StringComparison.Ordinal));
            Assert.DoesNotContain(thirdCompactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-replay-2", StringComparison.Ordinal));
            Assert.Equal(3, ReadViewModelMessages(control).SelectMany(ReadTranscriptBlocks).Count(block => IsTranscriptBlockKind(block, "CompactionSummary")));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptFiltersSameTextCarriedAndLatestPromptSourcesFromFollowingArchive()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-start-1", OpenCodeMessageRole.User, now.AddMinutes(-9), [new OpenCodeTextMessagePart("test")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-pre-1", OpenCodeMessageRole.Assistant, now.AddMinutes(-8), [new OpenCodeTextMessagePart("First raw work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start-1", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact-1", OpenCodeMessageRole.User, now.AddMinutes(-7), [new OpenCodeCompactionMessagePart(true, true) { MarkerId = "marker-1", TailStartMessageId = "tail-1" }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary-1", OpenCodeMessageRole.Assistant, now.AddMinutes(-6), [new OpenCodeTextMessagePart("First summary full text")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact-1", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-replay-1", OpenCodeMessageRole.User, now.AddMinutes(-5), [new OpenCodeTextMessagePart("test") { Metadata = new Dictionary<string, string> { ["compaction_replay"] = "true", ["compaction_replay_source_message_id"] = "msg-start-1" } }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-final-1", OpenCodeMessageRole.Assistant, now.AddMinutes(-4), [new OpenCodeTextMessagePart("First answer")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-replay-1", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-start-2", OpenCodeMessageRole.User, now.AddMinutes(-3), [new OpenCodeTextMessagePart("test")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-pre-2", OpenCodeMessageRole.Assistant, now.AddMinutes(-2), [new OpenCodeTextMessagePart("Second raw work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start-2", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact-2", OpenCodeMessageRole.User, now.AddMinutes(-1), [new OpenCodeCompactionMessagePart(true, true) { MarkerId = "marker-2", TailStartMessageId = "tail-2" }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary-2", OpenCodeMessageRole.Assistant, now, [new OpenCodeTextMessagePart("Second summary full text")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact-2", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-replay-2", OpenCodeMessageRole.User, now.AddMinutes(1), [new OpenCodeTextMessagePart("test") { Metadata = new Dictionary<string, string> { ["compaction_replay"] = "true", ["compaction_replay_source_message_id"] = "msg-start-2" } }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-final-2", OpenCodeMessageRole.Assistant, now.AddMinutes(2), [new OpenCodeTextMessagePart("Latest answer")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-replay-2", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsAuthoritativeWorkBoundaries = true,
                SupportsCompactionMarkers = true,
            };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-1", "msg-start-1", ["msg-pre-1"], ["msg-compact-1"], "msg-final-1", OpenCodeTranscriptWorkBoundaryStatus.Complete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse("msg-compact-1", "msg-summary-1", "First summary", "First summary full text", ["msg-pre-1"], [], [], ["msg-replay-1"], "marker-1", "tail-1"),
                },
                new OpenCodeTranscriptWorkBoundary("work-2", "msg-start-2", ["msg-pre-2"], ["msg-compact-2"], "msg-final-2", OpenCodeTranscriptWorkBoundaryStatus.Complete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse("msg-compact-2", "msg-summary-2", "Second summary", "Second summary full text", ["msg-pre-2"], [], [], ["msg-replay-2"], "marker-2", "tail-2"),
                },
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 760, Content = control };

            window.Show();
            await Task.Delay(100);

            var messages = ReadViewModelMessages(control).ToArray();
            var compactionBlocks = messages.SelectMany(ReadTranscriptBlocks).Where(block => IsTranscriptBlockKind(block, "CompactionSummary")).ToArray();
            Assert.Equal(2, compactionBlocks.Length);
            Assert.Single(messages, message => ReadProperty<string>(message, "Id").StartsWith("oca-original-prompt:", StringComparison.Ordinal));
            Assert.DoesNotContain(messages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-start-1", StringComparison.Ordinal));
            Assert.DoesNotContain(messages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-start-2", StringComparison.Ordinal));

            var secondCompacted = ReadProperty<object>(compactionBlocks[1], "CompactionSummary");
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = secondCompacted }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);

            var secondCompactedMessages = ReadProperty<IEnumerable<object>>(secondCompacted, "Messages").ToArray();
            Assert.Single(secondCompactedMessages, message => ReadProperty<string>(message, "Id").StartsWith("oca-original-prompt:", StringComparison.Ordinal));
            Assert.DoesNotContain(secondCompactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-start-1", StringComparison.Ordinal));
            Assert.DoesNotContain(secondCompactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-replay-1", StringComparison.Ordinal));
            Assert.DoesNotContain(secondCompactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-start-2", StringComparison.Ordinal));
            Assert.DoesNotContain(secondCompactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-replay-2", StringComparison.Ordinal));
            Assert.Equal(2, VisibleText(window).Count(text => string.Equals(text, "test", StringComparison.Ordinal)));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptProjectsCompleteAndProvisionalCompactionsAsSeparateRowsBeforeFinalOutput()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Running, "Compacting");
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-start-1", OpenCodeMessageRole.User, now.AddMinutes(-9), [new OpenCodeTextMessagePart("First prompt")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-pre-1", OpenCodeMessageRole.Assistant, now.AddMinutes(-8), [new OpenCodeTextMessagePart("First raw work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start-1", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact-1", OpenCodeMessageRole.User, now.AddMinutes(-7), [new OpenCodeCompactionMessagePart(true, true) { MarkerId = "marker-1", TailStartMessageId = "tail-1" }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary-1", OpenCodeMessageRole.Assistant, now.AddMinutes(-6), [new OpenCodeTextMessagePart("First summary full text")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact-1", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-replay-1", OpenCodeMessageRole.User, now.AddMinutes(-5), [new OpenCodeTextMessagePart("First replay") { Metadata = new Dictionary<string, string> { ["compaction_replay"] = "true", ["compaction_replay_source_message_id"] = "msg-start-1" } }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-final-1", OpenCodeMessageRole.Assistant, now.AddMinutes(-4), [new OpenCodeTextMessagePart("First final answer")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-replay-1", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-start-2", OpenCodeMessageRole.User, now.AddMinutes(-3), [new OpenCodeTextMessagePart("Second prompt")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-pre-2", OpenCodeMessageRole.Assistant, now.AddMinutes(-2), [new OpenCodeTextMessagePart("Second raw work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start-2", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact-2", OpenCodeMessageRole.User, now.AddMinutes(-1), [new OpenCodeCompactionMessagePart(true, true) { MarkerId = "marker-2", TailStartMessageId = "tail-2" }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary-2", OpenCodeMessageRole.Assistant, now, [new OpenCodeTextMessagePart("Second streaming summary")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact-2", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-final-2", OpenCodeMessageRole.Assistant, now.AddMinutes(1), [new OpenCodeTextMessagePart("Latest final output")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-summary-2", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsAuthoritativeWorkBoundaries = true,
                SupportsCompactionMarkers = true,
            };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-1", "msg-start-1", ["msg-pre-1"], ["msg-compact-1"], "msg-final-1", OpenCodeTranscriptWorkBoundaryStatus.Complete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse("msg-compact-1", "msg-summary-1", "First summary", "First summary full text", ["msg-pre-1"], [], [], ["msg-replay-1"], "marker-1", "tail-1"),
                },
                new OpenCodeTranscriptWorkBoundary("work-2", "msg-start-2", ["msg-pre-2"], ["msg-compact-2"], null, OpenCodeTranscriptWorkBoundaryStatus.Incomplete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse("msg-compact-2", "msg-summary-2", "Second streaming summary", "Second streaming summary", ["msg-pre-2"], [], [], [], "marker-2", "tail-2"),
                },
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 760, Content = control };

            window.Show();
            await Task.Delay(100);

            var messages = ReadViewModelMessages(control).ToArray();
            var topLevelIds = messages.Select(message => ReadProperty<string>(message, "Id")).ToArray();
            Assert.Equal(2, messages.SelectMany(ReadTranscriptBlocks).Count(block => IsTranscriptBlockKind(block, "CompactionSummary")));
            Assert.StartsWith("oca-compacted:", topLevelIds[0], StringComparison.Ordinal);
            Assert.StartsWith("oca-compacted:", topLevelIds[1], StringComparison.Ordinal);
            Assert.Contains("msg-summary-2", topLevelIds);
            Assert.Contains("msg-final-2", topLevelIds);
            Assert.True(Array.IndexOf(topLevelIds, "msg-final-2") > 1);
            Assert.Contains("Compacted - First summary", VisibleText(window));
            Assert.Contains("Compacted - Second streaming summary", VisibleText(window));
            Assert.Contains("Latest final output", VisibleText(window));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptHidesPriorTurnFinalOutputsInsideCompactionArchive()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-prior-user", OpenCodeMessageRole.User, now.AddMinutes(-10), [new OpenCodeTextMessagePart("Earlier prompt")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-prior-final", OpenCodeMessageRole.Assistant, now.AddMinutes(-9), [new OpenCodeTextMessagePart("Earlier answer")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-prior-user", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-start", OpenCodeMessageRole.User, now.AddMinutes(-8), [new OpenCodeTextMessagePart("Start work")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-pre", OpenCodeMessageRole.Assistant, now.AddMinutes(-7), [new OpenCodeTextMessagePart("Raw pre-compaction work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact", OpenCodeMessageRole.User, now.AddMinutes(-6), [new OpenCodeCompactionMessagePart(true, true) { MarkerId = "marker-1", TailStartMessageId = "tail-1" }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary", OpenCodeMessageRole.Assistant, now.AddMinutes(-5), [new OpenCodeTextMessagePart("Overflow summary with full details")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-replay", OpenCodeMessageRole.User, now.AddMinutes(-4), [new OpenCodeTextMessagePart("Start work") { Metadata = new Dictionary<string, string> { ["compaction_replay"] = "true", ["compaction_replay_source_message_id"] = "msg-start" } }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-post", OpenCodeMessageRole.Assistant, now.AddMinutes(-3), [new OpenCodeTextMessagePart("Raw post-compaction work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-replay", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-final", OpenCodeMessageRole.Assistant, now, [new OpenCodeTextMessagePart("Final answer")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-replay", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsAuthoritativeWorkBoundaries = true,
                SupportsCompactionMarkers = true,
            };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("prior", "msg-prior-user", [], [], "msg-prior-final", OpenCodeTranscriptWorkBoundaryStatus.Complete),
                new OpenCodeTranscriptWorkBoundary("work-1", "msg-start", ["msg-pre", "msg-post"], ["msg-compact"], "msg-final", OpenCodeTranscriptWorkBoundaryStatus.Complete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse("msg-compact", "msg-summary", "Overflow summary", "Overflow summary with full details", ["msg-pre"], ["msg-post"], [], ["msg-replay"], "marker-1", "tail-1"),
                },
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.StartsWith("oca-compacted:", ReadProperty<string>(messages[0], "Id"), StringComparison.Ordinal);
            Assert.Equal("CompactionSummary", ReadEnumName(Assert.Single(ReadTranscriptBlocks(messages[0])), "Kind"));
            Assert.DoesNotContain(messages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-prior-final", StringComparison.Ordinal));
            Assert.Equal("msg-final", ReadProperty<string>(messages[^1], "Id"));
            var visibleText = window.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsVisible).Select(block => block.Text).ToArray();
            Assert.Contains("Compacted - Overflow summary", visibleText);
            Assert.DoesNotContain("Earlier answer", visibleText);
            Assert.Contains("Final answer", visibleText);

            var compacted = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(messages[0])), "CompactionSummary");
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = compacted }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            var compactedMessages = ReadProperty<IEnumerable<object>>(compacted, "Messages").ToArray();
            Assert.Contains(compactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-prior-final", StringComparison.Ordinal));

            window.Close();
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

            window.Show();
            await Task.Delay(75);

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
    public async Task TranscriptProjectsInProgressCompactionWithLiveSummaryMessage()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Running, "Waiting for final response");
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-prior-user", OpenCodeMessageRole.User, now.AddMinutes(-6), [new OpenCodeTextMessagePart("Earlier prompt")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-prior-final", OpenCodeMessageRole.Assistant, now.AddMinutes(-5), [new OpenCodeTextMessagePart("Earlier answer")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-prior-user", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-start", OpenCodeMessageRole.User, now.AddMinutes(-4), [new OpenCodeTextMessagePart("Start work")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-pre", OpenCodeMessageRole.Assistant, now.AddMinutes(-3), [new OpenCodeTextMessagePart("Raw pre-compaction work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact", OpenCodeMessageRole.User, now.AddMinutes(-2), [new OpenCodeCompactionMessagePart(true, false) { MarkerId = "marker-1", TailStartMessageId = "tail-1" }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary", OpenCodeMessageRole.Assistant, now.AddMinutes(-1), [new OpenCodeTextMessagePart("Streaming summary text")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsAuthoritativeWorkBoundaries = true,
                SupportsCompactionMarkers = true,
            };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("prior", "msg-prior-user", [], [], "msg-prior-final", OpenCodeTranscriptWorkBoundaryStatus.Complete),
                new OpenCodeTranscriptWorkBoundary("work-1", "msg-start", ["msg-pre"], ["msg-compact"], null, OpenCodeTranscriptWorkBoundaryStatus.Incomplete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse("msg-compact", "msg-summary", "Streaming summary", "Streaming summary text", ["msg-pre"], [], [], [], "marker-1", "tail-1"),
                },
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(2, messages.Length);
            Assert.StartsWith("oca-compacted:", ReadProperty<string>(messages[0], "Id"), StringComparison.Ordinal);
            Assert.Equal("CompactionSummary", ReadEnumName(Assert.Single(ReadTranscriptBlocks(messages[0])), "Kind"));
            Assert.Equal("msg-summary", ReadProperty<string>(messages[1], "Id"));
            Assert.True(ReadProperty<bool>(messages[1], "ShowInlineThinkingIndicator"));
            Assert.Equal("Compacting context", ReadProperty<string>(messages[1], "InlineThinkingIndicatorText"));
            Assert.DoesNotContain(messages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-prior-final", StringComparison.Ordinal));
            Assert.DoesNotContain(messages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-compact", StringComparison.Ordinal));
            var compacted = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(messages[0])), "CompactionSummary");
            Assert.Equal("Compacted - Streaming summary", ReadProperty<string>(compacted, "DisplayText"));
            var visibleText = window.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsVisible).Select(block => block.Text).ToArray();
            Assert.Contains("Compacted - Streaming summary", visibleText);
            Assert.Contains("Streaming summary text", visibleText);
            Assert.Contains("Compacting context", visibleText);
            Assert.DoesNotContain("Waiting for final response", visibleText);
            Assert.DoesNotContain("Start work", visibleText);
            Assert.DoesNotContain("Earlier answer", visibleText);
            var indicator = Assert.Single(window.GetVisualDescendants().OfType<Border>().Where(border => border.Name == "InlineThinkingIndicatorCard" && border.IsVisible));
            Assert.Equal(ReadProperty<string>(messages[1], "Id"), ReadProperty<string>(indicator.DataContext!, "Id"));
            Assert.Equal("Compacting context", ReadProperty<string>(indicator.DataContext!, "InlineThinkingIndicatorText"));

            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = compacted }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            Assert.DoesNotContain(ReadProperty<IEnumerable<object>>(compacted, "Messages"), message => string.Equals(ReadProperty<string>(message, "Id"), "msg-summary", StringComparison.Ordinal));
            Assert.Contains("Streaming summary text", VisibleText(window));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task LegacyCompactionFallbackUsesLatestPostCompactionAssistantActivity()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Running, "Waiting for final response");
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-start", OpenCodeMessageRole.User, now.AddMinutes(-5), [new OpenCodeTextMessagePart("Start work")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-pre", OpenCodeMessageRole.Assistant, now.AddMinutes(-4), [new OpenCodeTextMessagePart("Raw pre-compaction work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact", OpenCodeMessageRole.User, now.AddMinutes(-3), [new OpenCodeCompactionMessagePart(true, false) { MarkerId = "marker-1", TailStartMessageId = "tail-1" }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary", OpenCodeMessageRole.Assistant, now.AddMinutes(-2), [new OpenCodeTextMessagePart("Streaming summary text")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact", IsSummaryMessage = true, FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-post", OpenCodeMessageRole.Assistant, now.AddMinutes(-1), [new OpenCodeTextMessagePart("Continuing with the answer")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-summary" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsAuthoritativeWorkBoundaries = true,
                SupportsCompactionMarkers = true,
            };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-1", "msg-start", ["msg-pre"], ["msg-compact"], null, OpenCodeTranscriptWorkBoundaryStatus.Incomplete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse("msg-compact", "msg-summary", "Streaming summary", "Streaming summary text", ["msg-pre"], [], [], [], "marker-1", "tail-1"),
                },
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(3, messages.Length);
            Assert.StartsWith("oca-compacted:", ReadProperty<string>(messages[0], "Id"), StringComparison.Ordinal);
            Assert.Equal("msg-summary", ReadProperty<string>(messages[1], "Id"));
            Assert.Equal("msg-post", ReadProperty<string>(messages[2], "Id"));
            Assert.False(ReadProperty<bool>(messages[1], "ShowInlineThinkingIndicator"));
            Assert.True(ReadProperty<bool>(messages[2], "ShowInlineThinkingIndicator"));
            Assert.Equal("Responding", ReadProperty<string>(messages[2], "InlineThinkingIndicatorText"));

            var status = control.FindControl<TextBlock>("StatusTextBlock");
            Assert.NotNull(status);
            Assert.Equal("Responding", status!.Text);
            var visibleText = VisibleText(window);
            Assert.Contains("Compacted - Streaming summary", visibleText);
            Assert.Contains("Streaming summary text", visibleText);
            Assert.Contains("Continuing with the answer", visibleText);
            Assert.Contains("Responding", visibleText);
            Assert.DoesNotContain("Compacting context", visibleText);
            Assert.DoesNotContain("Waiting for final response", visibleText);

            var indicator = Assert.Single(window.GetVisualDescendants().OfType<Border>().Where(border => border.Name == "InlineThinkingIndicatorCard" && border.IsVisible));
            Assert.Equal("msg-post", ReadProperty<string>(indicator.DataContext!, "Id"));
            Assert.Equal("Responding", ReadProperty<string>(indicator.DataContext!, "InlineThinkingIndicatorText"));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptProjectsInProgressBlankSummaryCompactionWithoutRawMarkerOrEmptyNotice()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Running, "Compacting");
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-start", OpenCodeMessageRole.User, now.AddMinutes(-4), [new OpenCodeTextMessagePart("Start work")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-pre", OpenCodeMessageRole.Assistant, now.AddMinutes(-3), [new OpenCodeTextMessagePart("Raw pre-compaction work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact", OpenCodeMessageRole.User, now.AddMinutes(-2), [new OpenCodeCompactionMessagePart(true, true) { MarkerId = "marker-1", TailStartMessageId = "tail-1" }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary", OpenCodeMessageRole.Assistant, now.AddMinutes(-1), [new OpenCodeTextMessagePart(string.Empty)], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsAuthoritativeWorkBoundaries = true,
                SupportsCompactionMarkers = true,
            };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-1", "msg-start", ["msg-pre"], ["msg-compact"], null, OpenCodeTranscriptWorkBoundaryStatus.Incomplete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse("msg-compact", "msg-summary", "Compacted", "Compacted", ["msg-pre"], [], [], [], "marker-1", "tail-1"),
                },
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(2, messages.Length);
            Assert.StartsWith("oca-compacted:", ReadProperty<string>(messages[0], "Id"), StringComparison.Ordinal);
            Assert.Equal("CompactionSummary", ReadEnumName(Assert.Single(ReadTranscriptBlocks(messages[0])), "Kind"));
            Assert.Equal("msg-summary", ReadProperty<string>(messages[1], "Id"));
            Assert.True(ReadProperty<bool>(messages[1], "ShowInlineThinkingIndicator"));
            Assert.DoesNotContain(messages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-compact", StringComparison.Ordinal));

            var compacted = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(messages[0])), "CompactionSummary");
            Assert.Equal("Compacted", ReadProperty<string>(compacted, "DisplayText"));
            var visibleText = VisibleText(window);
            Assert.Contains("Compacted", visibleText);
            Assert.DoesNotContain("Compacted - context overflow", visibleText);
            Assert.DoesNotContain("Response opened. No visible Content.", visibleText);
            Assert.DoesNotContain("Start work", visibleText);
            Assert.DoesNotContain("Raw pre-compaction work", visibleText);

            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = compacted }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            Assert.DoesNotContain(ReadProperty<IEnumerable<object>>(compacted, "Messages"), message => string.Equals(ReadProperty<string>(message, "Id"), "msg-summary", StringComparison.Ordinal));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptProjectsProvisionalCompactionReplayMetadataWithOriginalPromptAndHiddenReplay()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Running, "Compacting");
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-start", OpenCodeMessageRole.User, now.AddMinutes(-5), [new OpenCodeTextMessagePart("Start work")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-pre", OpenCodeMessageRole.Assistant, now.AddMinutes(-4), [new OpenCodeTextMessagePart("Raw pre-compaction work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact", OpenCodeMessageRole.User, now.AddMinutes(-3), [new OpenCodeCompactionMessagePart(true, true) { MarkerId = "marker-1", TailStartMessageId = "tail-1" }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary", OpenCodeMessageRole.Assistant, now.AddMinutes(-2), [new OpenCodeTextMessagePart("Streaming summary text")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-replay", OpenCodeMessageRole.User, now.AddMinutes(-1), [new OpenCodeTextMessagePart("replayed prompt") { Metadata = new Dictionary<string, string> { ["compaction_replay"] = "true", ["compaction_replay_source_message_id"] = "msg-start" } }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsAuthoritativeWorkBoundaries = true,
                SupportsCompactionMarkers = true,
            };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-1", "msg-start", ["msg-pre"], ["msg-compact"], null, OpenCodeTranscriptWorkBoundaryStatus.Incomplete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse("msg-compact", "msg-summary", "Streaming summary", "Streaming summary text", ["msg-pre"], [], [], [], "marker-1", "tail-1"),
                },
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(3, messages.Length);
            Assert.Equal("CompactionSummary", ReadEnumName(Assert.Single(ReadTranscriptBlocks(messages[0])), "Kind"));
            Assert.Equal("msg-summary", ReadProperty<string>(messages[1], "Id"));
            Assert.StartsWith("oca-original-prompt:", ReadProperty<string>(messages[2], "Id"), StringComparison.Ordinal);
            Assert.DoesNotContain(messages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-replay", StringComparison.Ordinal));
            var visibleText = VisibleText(window);
            Assert.Contains("Compacted - Streaming summary", visibleText);
            Assert.Contains("replayed prompt", visibleText);
            Assert.Contains("Streaming summary text", visibleText);
            Assert.DoesNotContain("Start work", visibleText);
            Assert.DoesNotContain("Raw pre-compaction work", visibleText);

            var compacted = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(messages[0])), "CompactionSummary");
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = compacted }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            var compactedMessages = ReadProperty<IEnumerable<object>>(compacted, "Messages").ToArray();
            Assert.DoesNotContain(compactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-summary", StringComparison.Ordinal));
            Assert.DoesNotContain(compactedMessages, message => ReadProperty<string>(message, "Id").StartsWith("oca-original-prompt:", StringComparison.Ordinal));
            var nestedOriginalPromptMessage = messages[2];
            Assert.Equal("OriginalPrompt", ReadEnumName(Assert.Single(ReadTranscriptBlocks(nestedOriginalPromptMessage)), "Kind"));
            var originalPrompt = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(nestedOriginalPromptMessage)), "OriginalPrompt");
            Assert.Equal("replayed prompt", ReadProperty<string>(originalPrompt, "Text"));
            visibleText = VisibleText(window);
            Assert.Contains("replayed prompt", visibleText);
            Assert.Contains("Streaming summary text", visibleText);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptHidesProvisionalCompactionContinueWithoutOriginalPrompt()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Running, "Compacting");
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-start", OpenCodeMessageRole.User, now.AddMinutes(-5), [new OpenCodeTextMessagePart("Start work")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-pre", OpenCodeMessageRole.Assistant, now.AddMinutes(-4), [new OpenCodeTextMessagePart("Raw pre-compaction work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact", OpenCodeMessageRole.User, now.AddMinutes(-3), [new OpenCodeCompactionMessagePart(true, false) { MarkerId = "marker-1", TailStartMessageId = "tail-1" }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary", OpenCodeMessageRole.Assistant, now.AddMinutes(-2), [new OpenCodeTextMessagePart("Streaming summary text")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-continue", OpenCodeMessageRole.User, now.AddMinutes(-1), [new OpenCodeTextMessagePart("continue") { IsSynthetic = true, Metadata = new Dictionary<string, string> { ["compaction_continue"] = "true" } }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsAuthoritativeWorkBoundaries = true,
                SupportsCompactionMarkers = true,
            };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-1", "msg-start", ["msg-pre"], ["msg-compact"], null, OpenCodeTranscriptWorkBoundaryStatus.Incomplete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse("msg-compact", "msg-summary", "Streaming summary", "Streaming summary text", ["msg-pre"], [], [], [], "marker-1", "tail-1"),
                },
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(2, messages.Length);
            Assert.Equal("CompactionSummary", ReadEnumName(Assert.Single(ReadTranscriptBlocks(messages[0])), "Kind"));
            Assert.Equal("msg-summary", ReadProperty<string>(messages[1], "Id"));
            Assert.DoesNotContain(messages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-continue", StringComparison.Ordinal));
            var visibleText = VisibleText(window);
            Assert.Contains("Compacted - Streaming summary", visibleText);
            Assert.DoesNotContain("Start work", visibleText);
            Assert.Contains("Streaming summary text", visibleText);
            Assert.DoesNotContain("continue", visibleText);
            Assert.DoesNotContain("Raw pre-compaction work", visibleText);

            var compacted = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(messages[0])), "CompactionSummary");
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = compacted }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            Assert.DoesNotContain(ReadProperty<IEnumerable<object>>(compacted, "Messages"), message => string.Equals(ReadProperty<string>(message, "Id"), "msg-summary", StringComparison.Ordinal));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptKeepsCompactionSyntheticIdsStableAcrossPendingToCompleteRefresh()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Running, "Compacting");
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-start", OpenCodeMessageRole.User, now.AddMinutes(-6), [new OpenCodeTextMessagePart("Start work")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-pre", OpenCodeMessageRole.Assistant, now.AddMinutes(-5), [new OpenCodeTextMessagePart("Raw pre-compaction work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact", OpenCodeMessageRole.User, now.AddMinutes(-4), [new OpenCodeCompactionMessagePart(true, true) { MarkerId = "marker-1", TailStartMessageId = "tail-1" }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary", OpenCodeMessageRole.Assistant, now.AddMinutes(-3), [new OpenCodeTextMessagePart("Streaming summary text")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-replay", OpenCodeMessageRole.User, now.AddMinutes(-2), [new OpenCodeTextMessagePart("replayed prompt") { Metadata = new Dictionary<string, string> { ["compaction_replay"] = "true", ["compaction_replay_source_message_id"] = "msg-start" } }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsAuthoritativeWorkBoundaries = true,
                SupportsCompactionMarkers = true,
            };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-1", "msg-start", ["msg-pre"], ["msg-compact"], null, OpenCodeTranscriptWorkBoundaryStatus.Incomplete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse("msg-compact", "msg-summary", "Streaming summary", "Streaming summary text", ["msg-pre"], [], [], [], "marker-1", "tail-1"),
                },
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var initialMessages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(3, initialMessages.Length);
            var initialArchive = initialMessages[0];
            var initialArchiveId = ReadProperty<string>(initialArchive, "Id");
            var initialCompacted = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(initialArchive)), "CompactionSummary");
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = initialCompacted }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            var initialCompactedMessages = ReadProperty<IEnumerable<object>>(initialCompacted, "Messages").ToArray();
            Assert.DoesNotContain(initialCompactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-summary", StringComparison.Ordinal));
            Assert.DoesNotContain(initialCompactedMessages, message => ReadProperty<string>(message, "Id").StartsWith("oca-original-prompt:", StringComparison.Ordinal));
            var initialOriginalId = ReadProperty<string>(initialMessages[2], "Id");

            fakeSession.Messages =
            [
                fakeSession.Messages[0],
                fakeSession.Messages[1],
                fakeSession.Messages[2],
                fakeSession.Messages[3] with { Parts = [new OpenCodeTextMessagePart("Final summary text")] },
                fakeSession.Messages[4],
                new OpenCodeMessage("msg-post", OpenCodeMessageRole.Assistant, now.AddMinutes(-1), [new OpenCodeTextMessagePart("Raw post-compaction work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-replay", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-final", OpenCodeMessageRole.Assistant, now, [new OpenCodeTextMessagePart("Final answer")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-replay", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
            ];
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-1", "msg-start", ["msg-pre", "msg-post"], ["msg-compact"], "msg-final", OpenCodeTranscriptWorkBoundaryStatus.Complete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse("msg-compact", "msg-summary", "Streaming summary", "Final summary text", ["msg-pre"], ["msg-post"], [], ["msg-replay"], "marker-1", "tail-1"),
                },
            ];
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await Task.Delay(100);

            var updatedMessages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(5, updatedMessages.Length);
            Assert.Same(initialArchive, updatedMessages[0]);
            Assert.Equal(initialArchiveId, ReadProperty<string>(updatedMessages[0], "Id"));
            Assert.Equal("msg-summary", ReadProperty<string>(updatedMessages[1], "Id"));
            Assert.Equal(initialOriginalId, ReadProperty<string>(updatedMessages[2], "Id"));
            var updatedCompacted = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(updatedMessages[0])), "CompactionSummary");
            if (!ReadProperty<bool>(updatedCompacted, "IsExpanded"))
            {
                InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = updatedCompacted }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(100);
            }

            var updatedCompactedMessages = ReadProperty<IEnumerable<object>>(updatedCompacted, "Messages").ToArray();
            Assert.DoesNotContain(updatedCompactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-summary", StringComparison.Ordinal));
            Assert.DoesNotContain(updatedCompactedMessages, message => ReadProperty<string>(message, "Id").StartsWith("oca-original-prompt:", StringComparison.Ordinal));
            Assert.Equal("Working", ReadEnumName(Assert.Single(ReadTranscriptBlocks(updatedMessages[3])), "Kind"));
            Assert.Equal("msg-final", ReadProperty<string>(updatedMessages[4], "Id"));
            Assert.DoesNotContain(updatedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-replay", StringComparison.Ordinal));
            Assert.Contains("Final answer", VisibleText(window));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptInProgressCompactionRefreshesLiveSummaryMessageText()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Running, "Compacting");
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-start", OpenCodeMessageRole.User, now.AddMinutes(-4), [new OpenCodeTextMessagePart("Start work")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-pre", OpenCodeMessageRole.Assistant, now.AddMinutes(-3), [new OpenCodeTextMessagePart("Raw pre-compaction work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact", OpenCodeMessageRole.User, now.AddMinutes(-2), [new OpenCodeCompactionMessagePart(true, false) { MarkerId = "marker-1", TailStartMessageId = "tail-1" }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary", OpenCodeMessageRole.Assistant, now.AddMinutes(-1), [new OpenCodeTextMessagePart("First summary chunk")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsAuthoritativeWorkBoundaries = true,
                SupportsCompactionMarkers = true,
            };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-1", "msg-start", ["msg-pre"], ["msg-compact"], null, OpenCodeTranscriptWorkBoundaryStatus.Incomplete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse("msg-compact", "msg-summary", "First summary", "First summary chunk", ["msg-pre"], [], [], [], "marker-1", "tail-1"),
                },
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var initialMessages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(2, initialMessages.Length);
            Assert.Equal("CompactionSummary", ReadEnumName(Assert.Single(ReadTranscriptBlocks(initialMessages[0])), "Kind"));
            Assert.Contains(initialMessages, message => ReadTranscriptBlocks(message).Any(block => IsTranscriptBlockKind(block, "CompactionSummary")));
            var initialCompacted = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(initialMessages[0])), "CompactionSummary");
            Assert.Contains("First summary chunk", ReadProperty<string>(initialCompacted, "FullSummary"));
            Assert.Contains("First summary chunk", VisibleText(window));

            fakeSession.Messages =
            [
                fakeSession.Messages[0],
                fakeSession.Messages[1],
                fakeSession.Messages[2],
                fakeSession.Messages[3] with { Parts = [new OpenCodeTextMessagePart("First summary chunk plus streamed text")] },
            ];
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await Task.Delay(100);

            var updatedMessages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(2, updatedMessages.Length);
            Assert.Same(initialMessages[0], updatedMessages[0]);
            Assert.Contains(updatedMessages, message => ReadTranscriptBlocks(message).Any(block => IsTranscriptBlockKind(block, "CompactionSummary")));
            var updatedCompacted = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(updatedMessages[0])), "CompactionSummary");
            Assert.Contains("First summary chunk plus streamed text", VisibleText(window));
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = updatedCompacted }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            Assert.DoesNotContain(ReadProperty<IEnumerable<object>>(updatedCompacted, "Messages"), message => string.Equals(ReadProperty<string>(message, "Id"), "msg-summary", StringComparison.Ordinal));
            Assert.Contains("First summary chunk plus streamed text", ReadProperty<string>(updatedMessages[1], "PlainText"));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task EmptyAssistantProtocolMessageShowsOneLineNoticeWithoutPlainText()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-empty", OpenCodeMessageRole.Assistant, now, [], new OpenCodeMessageMetadata(null, null) { FinishReason = null }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var message = Assert.Single(ReadViewModelMessages(control));
            var block = Assert.Single(ReadTranscriptBlocks(message));
            Assert.Equal("ProtocolNotice", ReadEnumName(block, "Kind"));
            Assert.Equal(string.Empty, ReadProperty<string>(message, "PlainText"));
            Assert.Contains("Response opened. No visible Content.", VisibleText(window));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Copy message");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task EmptyAssistantLiveTailSuppressesProtocolNoticeWhileThinking()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Running, "Thinking");
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-empty", OpenCodeMessageRole.Assistant, now, [], new OpenCodeMessageMetadata(null, null) { FinishReason = null }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var message = Assert.Single(ReadViewModelMessages(control));
            Assert.Empty(ReadTranscriptBlocks(message));
            Assert.True(ReadProperty<bool>(message, "ShowInlineThinkingIndicator"));
            Assert.Equal(string.Empty, ReadProperty<string>(message, "PlainText"));
            Assert.DoesNotContain("Response opened. No visible Content.", VisibleText(window));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task EmptyAssistantLiveTailShowsProtocolNoticeAfterRunSettles()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Running, "Thinking");
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-empty", OpenCodeMessageRole.Assistant, now, [], new OpenCodeMessageMetadata(null, null) { FinishReason = null }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);
            Assert.DoesNotContain("Response opened. No visible Content.", VisibleText(window));

            await fakeSession.CancelAsync();
            await Task.Delay(100);

            var message = Assert.Single(ReadViewModelMessages(control));
            var block = Assert.Single(ReadTranscriptBlocks(message));
            Assert.Equal("ProtocolNotice", ReadEnumName(block, "Kind"));
            Assert.False(ReadProperty<bool>(message, "ShowInlineThinkingIndicator"));
            Assert.Contains("Response opened. No visible Content.", VisibleText(window));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task EmptyAssistantLiveTailShowsProtocolNoticeAfterLaterMessageArrives()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Running, "Thinking");
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-empty", OpenCodeMessageRole.Assistant, now, [], new OpenCodeMessageMetadata(null, null) { FinishReason = null }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);
            Assert.DoesNotContain("Response opened. No visible Content.", VisibleText(window));

            fakeSession.AppendAssistantMessage("msg-next", "Future response");
            await Task.Delay(100);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(2, messages.Length);
            var block = Assert.Single(ReadTranscriptBlocks(messages[0]));
            Assert.Equal("ProtocolNotice", ReadEnumName(block, "Kind"));
            Assert.Contains("Response opened. No visible Content.", VisibleText(window));
            Assert.Contains("Future response", VisibleText(window));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StreamingCompactionArchiveSupersedesOverlappingPriorWorkingProjection()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Running, "Compacting");
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-prior-user", OpenCodeMessageRole.User, now.AddMinutes(-8), [new OpenCodeTextMessagePart("Earlier prompt")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-prior-tool", OpenCodeMessageRole.Assistant, now.AddMinutes(-7), [new OpenCodeToolMessagePart("call-prior", "bash", OpenCodeToolStatus.Completed, "prior tool", "prior tool output", null)], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-prior-user", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-prior-final", OpenCodeMessageRole.Assistant, now.AddMinutes(-6), [new OpenCodeTextMessagePart("Earlier answer")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-prior-user", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-start", OpenCodeMessageRole.User, now.AddMinutes(-5), [new OpenCodeTextMessagePart("Start work")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-pre", OpenCodeMessageRole.Assistant, now.AddMinutes(-4), [new OpenCodeTextMessagePart("Raw pre-compaction work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact", OpenCodeMessageRole.User, now.AddMinutes(-3), [new OpenCodeCompactionMessagePart(true, false) { MarkerId = "marker-1", TailStartMessageId = "tail-1" }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary", OpenCodeMessageRole.Assistant, now.AddMinutes(-2), [new OpenCodeTextMessagePart("Streaming summary text")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsAuthoritativeWorkBoundaries = true,
                SupportsCompactionMarkers = true,
            };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("prior", "msg-prior-user", ["msg-prior-tool"], [], "msg-prior-final", OpenCodeTranscriptWorkBoundaryStatus.Complete),
                new OpenCodeTranscriptWorkBoundary("work-1", "msg-start", ["msg-pre"], ["msg-compact"], null, OpenCodeTranscriptWorkBoundaryStatus.Incomplete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse("msg-compact", "msg-summary", "Streaming summary", "Streaming summary text", ["msg-pre"], [], [], [], "marker-1", "tail-1"),
                },
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(2, messages.Length);
            Assert.StartsWith("oca-compacted:", ReadProperty<string>(messages[0], "Id"), StringComparison.Ordinal);
            Assert.Equal("CompactionSummary", ReadEnumName(Assert.Single(ReadTranscriptBlocks(messages[0])), "Kind"));
            Assert.DoesNotContain(messages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-prior-user", StringComparison.Ordinal));
            Assert.DoesNotContain(messages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-prior-final", StringComparison.Ordinal));
            Assert.DoesNotContain(messages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-compact", StringComparison.Ordinal));
            Assert.Equal("msg-summary", ReadProperty<string>(messages[1], "Id"));

            var visibleText = window.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsVisible).Select(block => block.Text).ToArray();
            Assert.Contains("Streaming summary text", visibleText);
            Assert.Contains("Compacted - Streaming summary", visibleText);
            Assert.DoesNotContain("Start work", visibleText);
            Assert.DoesNotContain("Earlier prompt", visibleText);
            Assert.DoesNotContain("Earlier answer", visibleText);
            Assert.DoesNotContain("Raw pre-compaction work", visibleText);
            Assert.DoesNotContain("Compacted - context", visibleText);

            var compacted = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(messages[0])), "CompactionSummary");
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = compacted }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);

            var compactedMessages = ReadProperty<IEnumerable<object>>(compacted, "Messages").ToArray();
            Assert.Contains(compactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-prior-user", StringComparison.Ordinal));
            Assert.Contains(compactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-prior-final", StringComparison.Ordinal));
            Assert.Contains(compactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-start", StringComparison.Ordinal));
            Assert.DoesNotContain(compactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-summary", StringComparison.Ordinal));
            Assert.Contains("Streaming summary text", VisibleText(window));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptHidesUnlistedDuplicateReplayPromptAndKeepsFinalOutputAfterCompaction()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-start", OpenCodeMessageRole.User, now.AddMinutes(-7), [new OpenCodeTextMessagePart("test")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-pre", OpenCodeMessageRole.Assistant, now.AddMinutes(-6), [new OpenCodeTextMessagePart("Raw pre-compaction work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact", OpenCodeMessageRole.User, now.AddMinutes(-5), [new OpenCodeCompactionMessagePart(true, false) { MarkerId = "marker-1", TailStartMessageId = "tail-1" }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary", OpenCodeMessageRole.Assistant, now.AddMinutes(-4), [new OpenCodeTextMessagePart("Summary preview with full details")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-continue", OpenCodeMessageRole.User, now.AddMinutes(-3), [new OpenCodeTextMessagePart("continue") { IsSynthetic = true, Metadata = new Dictionary<string, string> { ["compaction_continue"] = "true" } }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-unlisted-replay", OpenCodeMessageRole.User, now.AddMinutes(-2), [new OpenCodeTextMessagePart("test")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-post", OpenCodeMessageRole.Assistant, now.AddMinutes(-1), [new OpenCodeTextMessagePart("Raw post-compaction work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-continue", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-final", OpenCodeMessageRole.Assistant, now, [new OpenCodeTextMessagePart("Final answer")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-continue", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-1", "msg-start", ["msg-pre", "msg-post"], ["msg-compact"], "msg-final", OpenCodeTranscriptWorkBoundaryStatus.Complete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse("msg-compact", "msg-summary", "Summary preview", "Summary preview with full details", ["msg-pre"], ["msg-post"], ["msg-continue"], [], "marker-1", "tail-1"),
                },
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(5, messages.Length);
            Assert.StartsWith("oca-compacted:", ReadProperty<string>(messages[0], "Id"), StringComparison.Ordinal);
            Assert.Equal("CompactionSummary", ReadEnumName(Assert.Single(ReadTranscriptBlocks(messages[0])), "Kind"));
            Assert.Equal("msg-summary", ReadProperty<string>(messages[1], "Id"));
            Assert.StartsWith("oca-original-prompt:", ReadProperty<string>(messages[2], "Id"), StringComparison.Ordinal);
            Assert.Equal("Working", ReadEnumName(Assert.Single(ReadTranscriptBlocks(messages[3])), "Kind"));
            Assert.Equal("msg-final", ReadProperty<string>(messages[4], "Id"));
            Assert.DoesNotContain(messages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-unlisted-replay", StringComparison.Ordinal));

            var compacted = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(messages[0])), "CompactionSummary");
            var visibleText = window.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsVisible).Select(block => block.Text).ToArray();
            Assert.Equal(1, visibleText.Count(text => string.Equals(text, "test", StringComparison.Ordinal)));
            Assert.Contains("Compacted - Summary preview", visibleText);
            Assert.DoesNotContain("Original prompt", visibleText);
            Assert.Contains("Final answer", visibleText);

            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = compacted }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            var compactedMessages = ReadProperty<IEnumerable<object>>(compacted, "Messages").ToArray();
            Assert.DoesNotContain(compactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-start", StringComparison.Ordinal));
            Assert.DoesNotContain(compactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-summary", StringComparison.Ordinal));
            Assert.DoesNotContain(compactedMessages, message => ReadProperty<string>(message, "Id").StartsWith("oca-original-prompt:", StringComparison.Ordinal));
            var nestedOriginalPromptMessage = messages[2];
            var originalPrompt = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(nestedOriginalPromptMessage)), "OriginalPrompt");
            Assert.Equal("test", ReadProperty<string>(originalPrompt, "Text"));
            Assert.DoesNotContain(compactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-unlisted-replay", StringComparison.Ordinal));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptAnchorsCompactionBeforeAnyRepresentedPromptWhenBoundaryStartIsSynthetic()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-start", OpenCodeMessageRole.User, now.AddMinutes(-7), [new OpenCodeTextMessagePart("test")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-pre", OpenCodeMessageRole.Assistant, now.AddMinutes(-6), [new OpenCodeTextMessagePart("Raw pre-compaction work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact", OpenCodeMessageRole.User, now.AddMinutes(-5), [new OpenCodeCompactionMessagePart(true, false) { MarkerId = "marker-1", TailStartMessageId = "tail-1" }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary", OpenCodeMessageRole.Assistant, now.AddMinutes(-4), [new OpenCodeTextMessagePart("Summary preview with full details")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-continue", OpenCodeMessageRole.User, now.AddMinutes(-3), [new OpenCodeTextMessagePart("continue") { IsSynthetic = true, Metadata = new Dictionary<string, string> { ["compaction_continue"] = "true" } }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-replay", OpenCodeMessageRole.User, now.AddMinutes(-2), [new OpenCodeTextMessagePart("test") { Metadata = new Dictionary<string, string> { ["compaction_replay"] = "true", ["compaction_replay_source_message_id"] = "msg-start" } }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-post", OpenCodeMessageRole.Assistant, now.AddMinutes(-1), [new OpenCodeTextMessagePart("Raw post-compaction work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-replay", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-final", OpenCodeMessageRole.Assistant, now, [new OpenCodeTextMessagePart("pong")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-replay", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-1", "msg-continue", ["msg-pre", "msg-post"], ["msg-compact"], "msg-final", OpenCodeTranscriptWorkBoundaryStatus.Complete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse("msg-compact", "msg-summary", "Summary preview", "Summary preview with full details", ["msg-pre"], ["msg-post"], [], ["msg-replay"], "marker-1", "tail-1"),
                },
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(5, messages.Length);
            Assert.StartsWith("oca-compacted:", ReadProperty<string>(messages[0], "Id"), StringComparison.Ordinal);
            Assert.Equal("CompactionSummary", ReadEnumName(Assert.Single(ReadTranscriptBlocks(messages[0])), "Kind"));
            Assert.Equal("msg-summary", ReadProperty<string>(messages[1], "Id"));
            Assert.StartsWith("oca-original-prompt:", ReadProperty<string>(messages[2], "Id"), StringComparison.Ordinal);
            Assert.Equal("Working", ReadEnumName(Assert.Single(ReadTranscriptBlocks(messages[3])), "Kind"));
            Assert.Equal("msg-final", ReadProperty<string>(messages[4], "Id"));
            Assert.DoesNotContain(messages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-start", StringComparison.Ordinal));
            Assert.DoesNotContain(messages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-continue", StringComparison.Ordinal));
            Assert.DoesNotContain(messages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-replay", StringComparison.Ordinal));

            var compacted = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(messages[0])), "CompactionSummary");
            var visibleText = window.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsVisible).Select(block => block.Text).ToArray();
            Assert.Equal(1, visibleText.Count(text => string.Equals(text, "test", StringComparison.Ordinal)));
            Assert.Contains("Compacted - Summary preview", visibleText);
            Assert.Contains("pong", visibleText);
            Assert.DoesNotContain("continue", visibleText);

            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = compacted }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);

            var compactedMessages = ReadProperty<IEnumerable<object>>(compacted, "Messages").ToArray();
            Assert.DoesNotContain(compactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-start", StringComparison.Ordinal));
            Assert.DoesNotContain(compactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-summary", StringComparison.Ordinal));
            Assert.DoesNotContain(compactedMessages, message => ReadProperty<string>(message, "Id").StartsWith("oca-original-prompt:", StringComparison.Ordinal));
            var nestedOriginalPromptMessage = messages[2];
            var originalPrompt = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(nestedOriginalPromptMessage)), "OriginalPrompt");
            Assert.Equal("test", ReadProperty<string>(originalPrompt, "Text"));
            var nestedWorkingMessage = Assert.Single(compactedMessages, message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal));
            var nestedWorking = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(nestedWorkingMessage)), "Working");
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = nestedWorking }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            var preMessage = Assert.Single(ReadProperty<IEnumerable<object>>(nestedWorking, "Messages"));
            Assert.Equal("msg-pre", ReadProperty<string>(preMessage, "Id"));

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
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-1", "msg-start", ["msg-summary"], ["msg-compact"], "msg-final", OpenCodeTranscriptWorkBoundaryStatus.Complete),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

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
    public async Task TranscriptPreservesRawCompactionContentWhenCompactionCollapseFactsAreInconsistent()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            var now = DateTimeOffset.UtcNow;
            fakeSession.Messages =
            [
                new OpenCodeMessage("msg-start", OpenCodeMessageRole.User, now.AddMinutes(-5), [new OpenCodeTextMessagePart("Start work")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-pre", OpenCodeMessageRole.Assistant, now.AddMinutes(-4), [new OpenCodeTextMessagePart("Raw pre-compaction work")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact", OpenCodeMessageRole.User, now.AddMinutes(-3), [new OpenCodeCompactionMessagePart(true, true) { MarkerId = "marker-1", TailStartMessageId = "tail-1" }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary", OpenCodeMessageRole.Assistant, now.AddMinutes(-2), [new OpenCodeTextMessagePart("Raw summary")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-continue", OpenCodeMessageRole.User, now.AddMinutes(-1), [new OpenCodeTextMessagePart("continue") { IsSynthetic = true, Metadata = new Dictionary<string, string> { ["compaction_continue"] = "true" } }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-final", OpenCodeMessageRole.Assistant, now, [new OpenCodeTextMessagePart("Final answer")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-continue", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
            ];
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-1", "msg-start", ["msg-pre"], ["msg-compact"], "msg-final", OpenCodeTranscriptWorkBoundaryStatus.Complete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse("msg-compact", "msg-summary", "Misleading summary", "Misleading summary full text", ["msg-pre"], [], ["msg-continue"], [], "marker-1", "tail-1"),
                },
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(6, messages.Length);
            Assert.DoesNotContain(messages, message => ReadProperty<string>(message, "Id").StartsWith("oca-compacted:", StringComparison.Ordinal));
            var visibleText = window.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsVisible).Select(block => block.Text).ToArray();
            Assert.Contains("Raw pre-compaction work", visibleText);
            Assert.Contains("Raw summary", visibleText);
            Assert.Contains("Final answer", visibleText);
            Assert.DoesNotContain("Compacted - Misleading summary", visibleText);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptGroupingKeepsPendingApprovalAndQuestionComposerSurfacesVisible()
    {
        await _session.Dispatch(async () =>
        {
            var approvalSession = FakeSession.CreateWithApproval("session-approval", "approval-visible");
            var questionSession = FakeSession.CreateWithQuestion("session-question", "question-visible");
            var approvalControl = new OpenCodeControl { Session = approvalSession };
            var questionControl = new OpenCodeControl { Session = questionSession };
            var window = new Window
            {
                Width = 900,
                Height = 900,
                Content = new StackPanel { Children = { approvalControl, questionControl } },
            };

            window.Show();
            await Task.Delay(100);

            Assert.True(approvalControl.FindControl<Border>("ApprovalCard")!.IsVisible);
            Assert.True(questionControl.FindControl<Border>("QuestionCard")!.IsVisible);
            Assert.Contains(window.GetVisualDescendants().OfType<Border>(), border => border.Name == "TranscriptMessageRail" && border.IsVisible);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && string.Equals(block.Text, "Working", StringComparison.Ordinal));

            window.Close();
            await approvalSession.DisposeAsync();
            await questionSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ToolOnlyAssistantMessageKeepsAssistantGroupWithToolChildBlock()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateToolOnlyTranscript(OpenCodeToolStatus.Running);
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

            window.Show();
            await Task.Delay(75);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            Assert.NotNull(transcript);
            Assert.NotNull(transcript!.ItemsSource);

            var message = Assert.Single((IEnumerable<object>)transcript.ItemsSource!);
            Assert.Equal("Assistant", ReadProperty<string>(message, "Role"));
            Assert.True(ReadBoolProperty(message, "HasToolSegments"));
            Assert.False(ReadBoolProperty(message, "HasText"));
            Assert.Equal("Tool", ReadEnumName(Assert.Single(ReadTranscriptBlocks(message)), "Kind"));

            var toolSegment = Assert.Single(ReadProperty<IEnumerable<object>>(message, "ToolSegments"));
            Assert.Equal("bash", ReadProperty<string>(toolSegment, "ToolName"));
            Assert.Equal("Running", ReadProperty<string>(toolSegment, "StatusText"));
            Assert.True(ReadBoolProperty(toolSegment, "IsExpandedByDefault"));

            var toolToggle = FindToolDetailToggle(window, "bash");
            Assert.NotNull(toolToggle);
            Assert.True(ReadBoolProperty(toolSegment, "IsExpanded"));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ToolDetailCopyButtonsCopyOnlySelectedToolField()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateToolOnlyTranscript(OpenCodeToolStatus.Running);
            var tool = Assert.IsType<OpenCodeToolMessagePart>(fakeSession.Messages[0].Parts[0]);
            fakeSession.Messages =
            [
                fakeSession.Messages[0] with
                {
                    Parts =
                    [
                        tool with
                        {
                            Input = "{\"command\":\"dotnet test\"}",
                            Summary = "tests passed",
                            ErrorText = "warning: none",
                        },
                    ],
                },
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var invokedActions = new List<string>();
            control.MessageInvoked += (_, args) => invokedActions.Add(args.Action);

            window.Show();
            await Task.Delay(100);

            foreach (var (content, expectedText, expectedAction) in new[]
                     {
                         ("Copy input", "{\"command\":\"dotnet test\"}", "copy-tool-input"),
                         ("Copy output", "tests passed", "copy-tool-output"),
                         ("Copy error", "warning: none", "copy-tool-error"),
                     })
            {
                var button = window.GetVisualDescendants()
                    .OfType<Button>()
                    .FirstOrDefault(candidate => candidate.IsVisible && Equals(candidate.Content, content));
                Assert.NotNull(button);
                button!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(75);

                Assert.NotNull(window.Clipboard);
                Assert.Equal(expectedText, await window.Clipboard!.TryGetTextAsync());
                Assert.Contains(expectedAction, invokedActions);
            }

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ApplyPatchToolDetailsShowDerivedPatchProgress()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateApplyPatchToolTranscript(OpenCodeToolStatus.Running);
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };

            await Task.Delay(75);

            Assert.NotNull(control.DataContext);
            var message = Assert.Single(ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages"));
            var toolSegment = Assert.Single(ReadProperty<IEnumerable<object>>(message, "ToolSegments"));
            Assert.Equal("apply_patch", ReadProperty<string>(toolSegment, "ToolName"));
            Assert.Equal("Patch - Applying patch - 3 files, +3/-1", ReadProperty<string>(toolSegment, "Header"));
            Assert.True(ReadBoolProperty(toolSegment, "HasPatchProgress"));

            var patchProgress = ReadProperty<object>(toolSegment, "PatchProgress");
            Assert.Equal("Applying patch", ReadProperty<string>(patchProgress, "PhaseText"));
            Assert.Equal("3 files, +3/-1", ReadProperty<string>(patchProgress, "SummaryText"));

            var files = ReadProperty<IEnumerable<object>>(patchProgress, "Files").ToArray();
            Assert.Collection(
                files,
                file =>
                {
                    Assert.Equal("Patched", ReadProperty<string>(file, "Action"));
                    Assert.Equal("src/App.cs", ReadProperty<string>(file, "Path"));
                    Assert.Equal("+1/-1", ReadProperty<string>(file, "ChangeText"));
                },
                file =>
                {
                    Assert.Equal("Created", ReadProperty<string>(file, "Action"));
                    Assert.Equal("docs/new.md", ReadProperty<string>(file, "Path"));
                    Assert.Equal("+2/-0", ReadProperty<string>(file, "ChangeText"));
                },
                file =>
                {
                    Assert.Equal("Deleted", ReadProperty<string>(file, "Action"));
                    Assert.Equal("obsolete.txt", ReadProperty<string>(file, "Path"));
                    Assert.Equal("+0/-0", ReadProperty<string>(file, "ChangeText"));
                });

            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ToolDetailExpansionSurvivesTranscriptRefresh()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateToolOnlyTranscript(OpenCodeToolStatus.Completed);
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

            window.Show();
            await Task.Delay(100);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            Assert.NotNull(transcript);

            var toolToggle = FindToolDetailToggle(window, "bash");
            Assert.NotNull(toolToggle);
            Assert.False(ReadBoolProperty(Assert.Single(ReadProperty<IEnumerable<object>>(Assert.Single((IEnumerable<object>)transcript!.ItemsSource!), "ToolSegments")), "IsExpanded"));

            toolToggle!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);

            var message = Assert.Single((IEnumerable<object>)transcript!.ItemsSource!);
            var toolSegment = Assert.Single(ReadProperty<IEnumerable<object>>(message, "ToolSegments"));
            Assert.True(ReadBoolProperty(toolSegment, "IsExpanded"));

            fakeSession.UpdateToolOnlyOutput("AudioTunePipeline\nBlazorApp1\nOpenCodeAvalonia");
            await Task.Delay(150);

            message = Assert.Single((IEnumerable<object>)transcript.ItemsSource!);
            toolSegment = Assert.Single(ReadProperty<IEnumerable<object>>(message, "ToolSegments"));
            Assert.True(ReadBoolProperty(toolSegment, "IsExpanded"));

            toolToggle = FindToolDetailToggle(window, "bash");
            Assert.NotNull(toolToggle);
            Assert.True(ReadBoolProperty(toolSegment, "IsExpanded"));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ToolDetailExpansionRoundTripsThroughControlSnapshotPresentationState()
    {
        await _session.Dispatch(async () =>
        {
            var exportSession = FakeSession.CreateToolOnlyTranscript(OpenCodeToolStatus.Completed);
            var exportControl = new OpenCodeControl
            {
                Session = exportSession,
            };
            var exportWindow = new Window
            {
                Width = 900,
                Height = 700,
                Content = exportControl,
            };

            exportWindow.Show();
            await Task.Delay(100);

            var toolToggle = FindToolDetailToggle(exportWindow, "bash");
            Assert.NotNull(toolToggle);

            toolToggle!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);

            var snapshot = await exportControl.ExportSessionSnapshotAsync();
            var detailState = Assert.Single(snapshot.TranscriptPresentationState!.DetailExpansionStates);
            Assert.True(detailState.IsExpanded);
            Assert.DoesNotContain("ls ..", detailState.DetailKey, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("command", detailState.DetailKey, StringComparison.OrdinalIgnoreCase);

            exportWindow.Close();

            var importSession = FakeSession.CreateWithState(OpenCodeSessionState.Ready, "Ready");
            var importControl = new OpenCodeControl
            {
                Session = importSession,
            };
            var importWindow = new Window
            {
                Width = 900,
                Height = 700,
                Content = importControl,
            };

            importWindow.Show();
            await importControl.ImportSessionSnapshotAsync(snapshot);
            await Task.Delay(150);

            var importedToggle = FindToolDetailToggle(importWindow, "bash");
            Assert.NotNull(importedToggle);
            var importedMessage = Assert.Single(ReadViewModelMessages(importControl));
            var importedToolSegment = Assert.Single(ReadProperty<IEnumerable<object>>(importedMessage, "ToolSegments"));
            Assert.True(ReadBoolProperty(importedToolSegment, "IsExpanded"));

            importWindow.Close();
            await exportSession.DisposeAsync();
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
            exportSession.Capabilities = exportSession.Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            exportSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-1", "msg-start", ["msg-tool"], Array.Empty<string>(), "msg-final", OpenCodeTranscriptWorkBoundaryStatus.Complete),
            ];
            var exportControl = new OpenCodeControl { Session = exportSession };
            var exportWindow = new Window { Width = 900, Height = 700, Content = exportControl };

            exportWindow.Show();
            await Task.Delay(100);

            var exportWorkingMessage = ReadViewModelMessages(exportControl).Single(message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal));
            var exportWorking = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(exportWorkingMessage)), "Working");
            InvokeNonPublicHandler(exportControl, "OnTranscriptDetailToggleClick", new Button { CommandParameter = exportWorking }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            Assert.True(ReadProperty<bool>(exportWorking, "IsExpanded"));

            var snapshot = await exportControl.ExportSessionSnapshotAsync();
            var detailState = Assert.Single(snapshot.TranscriptPresentationState!.DetailExpansionStates);
            Assert.True(detailState.IsExpanded);
            Assert.StartsWith("v1:working|message:oca-working:", detailState.DetailKey, StringComparison.Ordinal);

            exportWindow.Close();

            var importSession = FakeSession.CreateWithState(OpenCodeSessionState.Ready, "Ready");
            importSession.WorkBoundaries = exportSession.WorkBoundaries;
            var importControl = new OpenCodeControl { Session = importSession };
            var importWindow = new Window { Width = 900, Height = 700, Content = importControl };

            importWindow.Show();
            await importControl.ImportSessionSnapshotAsync(snapshot);
            await Task.Delay(150);

            var importedWorkingMessage = ReadViewModelMessages(importControl).Single(message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal));
            var importedWorking = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(importedWorkingMessage)), "Working");
            Assert.True(ReadProperty<bool>(importedWorking, "IsExpanded"));

            importWindow.Close();
            await exportSession.DisposeAsync();
            await importSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FencedCodeBlockCopyCopiesOnlyCodeContent()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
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
            var invokedActions = new List<string>();

            control.MessageInvoked += (_, args) => invokedActions.Add(args.Action);

            window.Show();
            await Task.Delay(100);

            var copyCodeButton = window.GetVisualDescendants()
                .OfType<Button>()
                .FirstOrDefault(button => button.IsVisible && Equals(button.Content, "Copy code"));

            Assert.NotNull(copyCodeButton);
            copyCodeButton!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);

            Assert.NotNull(window.Clipboard);
            var clipboardText = await window.Clipboard!.TryGetTextAsync();
            Assert.Equal("var answer = 42;\nConsole.WriteLine(answer);", clipboardText!.Replace("\r\n", "\n", StringComparison.Ordinal));
            Assert.Contains("copy-code", invokedActions);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CodeBlocksExposeSyntaxHighlightTokens()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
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

            window.Show();
            await Task.Delay(75);

            var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
            Assert.NotNull(transcript);
            Assert.NotNull(transcript!.ItemsSource);

            var message = ((IEnumerable<object>)transcript.ItemsSource!).Single();
            var codeBlock = ReadBlocks(message).First(block => string.Equals(ReadEnumName(block, "Kind"), "CodeBlock", StringComparison.Ordinal));
            var codeLines = ReadProperty<IEnumerable<object>>(codeBlock, "CodeLines").ToArray();
            var tokenKinds = codeLines
                .SelectMany(line => ReadProperty<IEnumerable<object>>(line, "Tokens"))
                .Select(token => ReadEnumName(token, "Kind"))
                .ToArray();

            Assert.Contains(tokenKinds, kind => string.Equals(kind, "Keyword", StringComparison.Ordinal) || string.Equals(kind, "Type", StringComparison.Ordinal));
            Assert.Contains("Number", tokenKinds);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CodeBlockTextUsesExplicitNonClippingLineMetrics()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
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

            window.Show();
            await Task.Delay(100);

            var codeTokenTextBlock = window.GetVisualDescendants()
                .OfType<TextBlock>()
                .FirstOrDefault(block => block.IsVisible
                    && block.Classes.Contains("codeBlockToken")
                    && string.Equals(block.Text, "var", StringComparison.Ordinal));

            Assert.NotNull(codeTokenTextBlock);
            Assert.Equal(20, codeTokenTextBlock!.LineHeight);
            Assert.True(codeTokenTextBlock.Bounds.Height >= 19, $"Expected code token text to reserve a non-clipping line box. Bounds={codeTokenTextBlock.Bounds.Height}");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MarkdownMessageActionsRaiseExternalOpenRequests()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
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
            OpenCodeExternalOpenRequest? raisedRequest = null;
            OpenCodeControl.OpenCodeMessageInvokedEventArgs? invoked = null;

            control.ExternalOpenRequested += (_, args) => raisedRequest = args.Request;
            control.MessageInvoked += (_, args) => invoked = args;

            window.Show();
            await Task.Delay(100);

            var message = Assert.Single(ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages"));
            var openButton = new Button { CommandParameter = ReadProperty<object>(message, "PrimaryExternalTarget") };
            InvokeNonPublicHandler(control, "OnOpenExternalClick", openButton, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);

            Assert.NotNull(raisedRequest);
            Assert.Equal(OpenCodeExternalOpenKind.Url, raisedRequest!.Kind);
            Assert.Equal("https://example.com/docs", raisedRequest.Target);
            Assert.Equal("msg-markdown", raisedRequest.MessageId);
            Assert.Equal("MarkdownLink", raisedRequest.SourceSurface);
            Assert.Equal("Docs", raisedRequest.DisplayContext);
            Assert.NotNull(invoked);
            Assert.Equal("open-external", invoked!.Action);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    [Trait("Risk", "ControlRichSurface")]
    public async Task FooterOpenMessageTargetIsRemovedButInlineLinkAndFileOpenRemain()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
            fakeSession.Messages =
            [
                fakeSession.Messages[0] with
                {
                    Parts =
                    [
                        new OpenCodeTextMessagePart("Read [Docs](https://example.com/docs).", OpenCodeTextFormat.Markdown),
                        new OpenCodeFileMessagePart("C:/repo/README.md", "text/markdown", "README.md"),
                    ],
                    AvailableActions = OpenCodeMessageActionAvailability.Copy,
                },
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(4);

            var visibleButtons = window.GetVisualDescendants()
                .OfType<Button>()
                .Where(IsEffectivelyVisible)
                .ToArray();

            Assert.DoesNotContain(visibleButtons, button => AutomationProperties.GetName(button) == "Open message target");
            Assert.Contains(visibleButtons, button => AutomationProperties.GetName(button) == "Open external target");
            Assert.Contains(visibleButtons, button => AutomationProperties.GetName(button) == "Open file part");
            Assert.Single(visibleButtons.Where(button => AutomationProperties.GetName(button) == "Copy message"));

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ExternalOpenUsesHostBridgeAsHandlerAndEventAsNotificationWhenBridgeIsPresent()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
            var hostBridge = new CountingPendingHostBridge();
            var control = new OpenCodeControl
            {
                Session = fakeSession,
                HostBridge = hostBridge,
            };
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };
            OpenCodeControl.OpenCodeExternalOpenRequestedEventArgs? raised = null;

            control.ExternalOpenRequested += (_, args) => raised = args;

            window.Show();
            await Task.Delay(100);

            var message = Assert.Single(ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages"));
            var openButton = new Button { CommandParameter = ReadProperty<object>(message, "PrimaryExternalTarget") };
            InvokeNonPublicHandler(control, "OnOpenExternalClick", openButton, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);

            Assert.NotNull(raised);
            Assert.True(raised!.HandledByHostBridge);
            Assert.Equal(1, hostBridge.ExternalOpenRequestCount);
            Assert.Equal("https://example.com/docs", hostBridge.LastExternalOpenRequest?.Target);
            Assert.Equal("MarkdownLink", hostBridge.LastExternalOpenRequest?.SourceSurface);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ExternalOpenWithoutHostBridgeLeavesEventAsInteractionPath()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateMarkdownMessage();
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
            OpenCodeControl.OpenCodeExternalOpenRequestedEventArgs? raised = null;

            control.ExternalOpenRequested += (_, args) => raised = args;

            window.Show();
            await Task.Delay(100);

            var message = Assert.Single(ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages"));
            var openButton = new Button { CommandParameter = ReadProperty<object>(message, "PrimaryExternalTarget") };
            InvokeNonPublicHandler(control, "OnOpenExternalClick", openButton, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);

            Assert.NotNull(raised);
            Assert.False(raised!.HandledByHostBridge);
            Assert.Equal(OpenCodeExternalOpenKind.Url, raised.Request.Kind);
            Assert.Equal("msg-markdown", raised.Request.MessageId);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData("http://example.com", OpenCodeExternalOpenKind.Url)]
    [InlineData("https://example.com", OpenCodeExternalOpenKind.Url)]
    [InlineData("httpx://example.com", OpenCodeExternalOpenKind.File)]
    public void RawExternalOpenClassificationOnlyTreatsHttpAndHttpsAsUrls(string target, OpenCodeExternalOpenKind expectedKind)
    {
        var request = CreateExternalRequestForTest(target);

        Assert.Equal(expectedKind, request.Kind);
        Assert.Equal("RawTarget", request.SourceSurface);
    }

    [Fact]
    public async Task FileAndToolExternalOpenRequestsCarrySourceContext()
    {
        await _session.Dispatch(async () =>
        {
            var filePart = new OpenCodeFileMessagePart("C:/repo/README.md", "text/markdown", "README.md");
            var toolPart = new OpenCodeToolMessagePart("call-open", "bash", OpenCodeToolStatus.Running, "Open output", "Found file", null)
            {
                Details = new Dictionary<string, string> { ["path"] = "C:/repo/src/App.cs" },
            };
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages =
            [
                fakeSession.Messages[0] with { Parts = [filePart, toolPart], AvailableActions = OpenCodeMessageActionAvailability.Copy },
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var requests = new List<OpenCodeExternalOpenRequest>();
            control.ExternalOpenRequested += (_, args) => requests.Add(args.Request);

            window.Show();
            await Task.Delay(100);
            foreach (var button in window.GetVisualDescendants().OfType<Button>().Where(button => button.IsVisible && (Equals(button.Content, "Open") || Equals(button.Content, "path"))).ToArray())
            {
                button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(50);
            }

            Assert.Contains(requests, request => request.SourceSurface == "FilePart" && request.MessageId == "msg-rich" && request.DisplayContext == "README.md");
            Assert.Contains(requests, request => request.SourceSurface == "ToolDetail" && request.ToolCallId == "call-open" && request.MessageId == "msg-rich");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MarkdownAndMessageRenderCachesRemainBounded()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateLongMarkdownTranscript(320);
            var control = new OpenCodeControl
            {
                Session = fakeSession,
            };

            Assert.NotNull(control.DataContext);
            var viewModel = control.DataContext!;
            await WaitUntilAsync(
                () => ReadPrivateDictionaryCount(viewModel, "_messageRenderCache") == 256
                    && ReadPrivateDictionaryCount(viewModel, "_markdownRenderCache") == 128,
                TimeSpan.FromSeconds(2));
            var messageCache = ReadPrivateDictionaryCount(viewModel, "_messageRenderCache");
            var markdownCache = ReadPrivateDictionaryCount(viewModel, "_markdownRenderCache");

            Assert.Equal(256, messageCache);
            Assert.Equal(128, markdownCache);

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    private static OpenCodeCompactionSummaryViewItem CreateCompactionSummaryViewItem(bool canRecall, IReadOnlyList<OpenCodeMessage> localMessages)
    {
        return new OpenCodeCompactionSummaryViewItem(
            "v1:test-compaction-summary",
            "Summary preview",
            "Full summary",
            new OpenCodeCompactionRangeReference("marker-1", "tail-1", "msg-compact"),
            canRecall,
            localMessages,
            messages => messages.Select(message => new OpenCodeMessageViewItem(message.Id)).ToArray());
    }

    private static OpenCodeMessage CreateTestMessage(
        string id,
        OpenCodeMessageRole role,
        IReadOnlyList<OpenCodeMessagePart> parts,
        OpenCodeMessageMetadata? metadata = null)
    {
        return new OpenCodeMessage(
            id,
            role,
            DateTimeOffset.UtcNow,
            parts,
            metadata ?? new OpenCodeMessageMetadata(null, null),
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.None);
    }

    private sealed class FakeSession : IOpenCodeSession, IOpenCodePromptSubmissionSession, IOpenCodeStagedContextSession, IOpenCodeStagedContextStatusSession, IOpenCodeSnapshotSession, IOpenCodeAgentSession, IOpenCodeCommandSession, IOpenCodeShellCommandSession, IOpenCodeFileMentionSession, IOpenCodeConversationLifecycleSession, IOpenCodeCompactionRecallSession, IOpenCodeRuntimeActionSession, IOpenCodeTaskProgressSession, IOpenCodeTranscriptWorkBoundarySession
    {
        private const string MarkdownSample = """
# Build Plan

- review transcript
- render markdown

```csharp
var answer = 42;
Console.WriteLine(answer);
```

[Docs](https://example.com/docs)
""";

        private const string RuntimeDefaultedMarkdownSample = """
# Markdown Test

## List

- First bullet
- Second bullet

```js
console.log("markdown");
```
""";

        private FakeSession()
        {
        }

        public string SessionId { get; private set; } = "ses-test";

        public string? Title { get; private set; }

        public OpenCodeSessionState State { get; private set; } = OpenCodeSessionState.Ready;

        public string StatusText { get; private set; } = "Ready";

        public bool IsBusy => State != OpenCodeSessionState.Ready;

        public bool CanCancel { get; private set; }

        public string? LastError { get; private set; }

        public IReadOnlyList<OpenCodeMessage> Messages { get; set; } = Array.Empty<OpenCodeMessage>();

        public IReadOnlyList<OpenCodeToolActivity> ToolActivities { get; private set; } = Array.Empty<OpenCodeToolActivity>();

        public IReadOnlyList<OpenCodeTodoItem> TodoItems { get; set; } = Array.Empty<OpenCodeTodoItem>();

        public IReadOnlyList<OpenCodeTranscriptWorkBoundary> WorkBoundaries { get; set; } = Array.Empty<OpenCodeTranscriptWorkBoundary>();

        public OpenCodeApprovalRequest? PendingApproval { get; private set; }

        public OpenCodeQuestionRequest? PendingQuestion { get; private set; }

        public OpenCodeSessionCapabilities Capabilities { get; set; } = OpenCodeSessionCapabilities.Empty;

        public event EventHandler<OpenCodeSessionChangedEventArgs>? Changed;

        public OpenCodeApprovalDecision? LastApprovalDecision { get; private set; }

        public OpenCodeQuestionResponse? LastQuestionResponse { get; private set; }

        public OpenCodePromptSubmission? LastPromptSubmission { get; private set; }

        public OpenCodeStagedContext? LastStagedContext { get; private set; }

        public OpenCodeStagedContextStatus StagedContextStatus { get; private set; } = OpenCodeStagedContextStatus.Empty;

        public string? LastSubmittedText { get; private set; }

        public OpenCodeCommandInvocation? LastCommandInvocation { get; private set; }

        public OpenCodeShellCommandInvocation? LastShellCommandInvocation { get; private set; }

        public string? LastSelectedAgent { get; private set; }

        public OpenCodeModelSelection? LastSelectedModel { get; private set; }

        public string? LastSelectedVariant { get; private set; }

        public IReadOnlyList<OpenCodeFileMentionOption>? FileMentionOptions { get; set; }

        public OpenCodeRuntimeActionKind? LastRuntimeAction { get; private set; }

        public Uri? RuntimeActionShareUri { get; set; }

        public TaskCompletionSource<bool>? RuntimeActionRelease { get; set; }

        public OpenCodeCompactionRangeReference? LastCompactionRecallReference { get; private set; }

        public int SubmitAsyncCallCount { get; private set; }

        public int StageContextAsyncCallCount { get; private set; }

        public int CancelAsyncCallCount { get; private set; }

        public int RetryLastTurnAsyncCallCount { get; private set; }

        public int SetVariantAsyncCallCount { get; private set; }

        public int StartNewConversationAsyncCallCount { get; private set; }

        public int DisposeAsyncCallCount { get; private set; }

        public Exception? SubmitException { get; set; }

        public Exception? CommandException { get; set; }

        public Exception? ShellException { get; set; }

        public Exception? RuntimeActionException { get; set; }

        public Exception? RetryException { get; set; }

        public static FakeSession CreateBaseline()
        {
            var session = new FakeSession
            {
                State = OpenCodeSessionState.WaitingForApproval,
                StatusText = "Waiting for approval",
                CanCancel = true,
                Messages =
                [
                    new OpenCodeMessage(
                        "msg-user",
                        OpenCodeMessageRole.User,
                        DateTimeOffset.UtcNow.AddMinutes(-1),
                        [new OpenCodeTextMessagePart("Inspect the repo")],
                        new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.4-mini-fast"), "build"),
                        Array.Empty<OpenCodeDiagnosticItem>(),
                        OpenCodeMessageActionAvailability.Copy | OpenCodeMessageActionAvailability.Retry),
                    new OpenCodeMessage(
                        "msg-assistant",
                        OpenCodeMessageRole.Assistant,
                        DateTimeOffset.UtcNow,
                        [new OpenCodeTextMessagePart("I need approval before editing files.")],
                        new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.4-mini-fast"), "build"),
                        Array.Empty<OpenCodeDiagnosticItem>(),
                        OpenCodeMessageActionAvailability.Copy),
                ],
                ToolActivities =
                [
                    new OpenCodeToolActivity("call-1", "bash", OpenCodeToolStatus.Running, "Checking repo", "git status --short", DateTimeOffset.UtcNow),
                ],
                PendingApproval = new OpenCodeApprovalRequest(
                    "perm-1",
                    "ses-test",
                    "edit",
                    ["src/**"],
                    "call-1",
                    "msg-assistant",
                    new Dictionary<string, string>()),
                Capabilities = new OpenCodeSessionCapabilities
                {
                    SupportsApprovalHandling = true,
                    SupportsDiagnostics = true,
                    SupportsMessageActions = true,
                },
            };

            return session;
        }

        public static FakeSession CreateShortAssistantResponse()
        {
            return new FakeSession
            {
                State = OpenCodeSessionState.Ready,
                StatusText = "Ready",
                Messages =
                [
                    new OpenCodeMessage(
                        "msg-pong",
                        OpenCodeMessageRole.Assistant,
                        DateTimeOffset.UtcNow,
                        [new OpenCodeTextMessagePart("pong")],
                        new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.4-mini-fast"), "build"),
                        Array.Empty<OpenCodeDiagnosticItem>(),
                        OpenCodeMessageActionAvailability.Copy),
                ],
                Capabilities = new OpenCodeSessionCapabilities
                {
                    SupportsMessageActions = true,
                },
            };
        }

        public static FakeSession CreateRich()
        {
            var models = new[]
            {
                new OpenCodeModelOption("openai", "gpt-5.4-mini-fast", "GPT 5.4 Mini Fast", ["balanced", "deep"], true)
                {
                    ProviderName = "OpenAI",
                    ContextWindowTokens = 409_600,
                },
                new OpenCodeModelOption("anthropic", "claude-opus", "Claude Opus", ["thinking"], true)
                {
                    ProviderName = "Anthropic",
                    ContextWindowTokens = 200_000,
                },
            };

            return new FakeSession
            {
                State = OpenCodeSessionState.Ready,
                StatusText = "Ready",
                Messages =
                [
                    new OpenCodeMessage(
                        "msg-rich",
                        OpenCodeMessageRole.Assistant,
                        DateTimeOffset.UtcNow,
                        [
                            new OpenCodeReasoningMessagePart("Reasoning trace"),
                            new OpenCodeTextMessagePart("Summary"),
                            new OpenCodeCompactionMessagePart(true, false),
                        ],
                        new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.4-mini-fast", "balanced"), "build"),
                        [new OpenCodeDiagnosticItem("tokens.total", "4100")],
                        OpenCodeMessageActionAvailability.Copy),
                ],
                Capabilities = new OpenCodeSessionCapabilities
                {
                    SupportsModelSelection = true,
                    SupportsVariantSelection = true,
                    SupportsReasoning = true,
                    SupportsCompactionMarkers = true,
                    SupportsDiagnostics = true,
                    SupportsMessageActions = true,
                    AvailableModels = models,
                    CurrentModel = new OpenCodeModelSelection("openai", "gpt-5.4-mini-fast", "balanced"),
                    AvailableVariants = ["balanced", "deep"],
                    CurrentVariant = "balanced",
                },
            };
        }

        public static FakeSession CreateRichWithActiveTool()
        {
            var session = CreateRich();
            session.State = OpenCodeSessionState.WaitingForTool;
            session.StatusText = "Running tools";
            session.CanCancel = true;
            session.ToolActivities =
            [
                new OpenCodeToolActivity("call-1", "bash", OpenCodeToolStatus.Running, "Checking repo", "git status --short", DateTimeOffset.UtcNow),
            ];
            return session;
        }

        public static FakeSession CreatePowerUser()
        {
            var session = CreateRich();
            session.Capabilities = session.Capabilities with
            {
                SupportsAgentSelection = true,
                SupportsAgentMentions = true,
                SupportsFileMentions = true,
                SupportsSlashCommands = true,
                SupportsShellCommands = true,
                AvailableAgents =
                [
                    new OpenCodeAgentOption("build", "Build and modify code", OpenCodeAgentMode.Primary, true, false),
                    new OpenCodeAgentOption("plan", "Plan implementation work", OpenCodeAgentMode.Primary, true, false),
                    new OpenCodeAgentOption("explore", "Inspect code without edits", OpenCodeAgentMode.Subagent, true, false),
                ],
                CurrentAgent = "build",
                AvailableCommands =
                [
                    new OpenCodeCommandOption("review", "Review the current changes", OpenCodeCommandSource.RuntimeCommand),
                    new OpenCodeCommandOption("test", "Run test guidance", OpenCodeCommandSource.RuntimeCommand),
                ],
            };
            return session;
        }

        public static FakeSession CreateRuntimeReadyNoActiveSession()
        {
            return new FakeSession
            {
                SessionId = string.Empty,
                State = OpenCodeSessionState.Ready,
                StatusText = "Runtime ready",
                Capabilities = new OpenCodeSessionCapabilities
                {
                    SupportsAgentSelection = true,
                    SupportsSlashCommands = true,
                    SupportsShellCommands = true,
                    AvailableAgents =
                    [
                        new OpenCodeAgentOption("build", "Build and modify code", OpenCodeAgentMode.Primary, true, false),
                    ],
                    AvailableCommands =
                    [
                        new OpenCodeCommandOption("review", "Review the current changes", OpenCodeCommandSource.RuntimeCommand),
                    ],
                },
            };
        }

        public static FakeSession CreateWithState(OpenCodeSessionState state, string? statusText = null)
        {
            return new FakeSession
            {
                State = state,
                StatusText = statusText ?? state.ToString(),
                CanCancel = state is OpenCodeSessionState.Running or OpenCodeSessionState.WaitingForTool or OpenCodeSessionState.WaitingForApproval or OpenCodeSessionState.Cancelling,
            };
        }

        public static FakeSession CreateLongTranscript(int count, bool includeCompactionMarkers = false)
        {
            var start = DateTimeOffset.UtcNow.AddMinutes(-count);
            var messages = Enumerable.Range(0, count)
                .Select(index => CreateMessage(
                    $"msg-long-{index}",
                    index % 2 == 0 ? OpenCodeMessageRole.User : OpenCodeMessageRole.Assistant,
                    index % 2 == 0 ? $"user prompt {index}" : $"assistant response {index}",
                    start.AddSeconds(index),
                    includeCompactionMarker: includeCompactionMarkers && index > 0 && index % 12 == 0,
                    isOverflow: includeCompactionMarkers && index > 0 && index % 24 == 0))
                .ToArray();

            return new FakeSession
            {
                State = OpenCodeSessionState.Ready,
                StatusText = "Ready",
                Messages = messages,
                Capabilities = new OpenCodeSessionCapabilities
                {
                    SupportsCompactionMarkers = includeCompactionMarkers,
                    SupportsDiagnostics = true,
                    SupportsMessageActions = true,
                },
            };
        }

        public static FakeSession CreateVariableHeightTranscript(int count)
        {
            var start = DateTimeOffset.UtcNow.AddMinutes(-count);
            var messages = Enumerable.Range(0, count)
                .Select(index =>
                {
                    var text = index % 9 == 0
                        ? CreateMultilineText($"assistant wrapped response {index}", 24)
                        : index % 5 == 0
                            ? CreateMultilineText($"assistant medium response {index}", 8)
                            : $"message {index}";
                    var format = index % 11 == 0 ? OpenCodeTextFormat.Markdown : OpenCodeTextFormat.PlainText;
                    var parts = new List<OpenCodeMessagePart>();
                    if (index % 13 == 0)
                    {
                        parts.Add(new OpenCodeReasoningMessagePart(CreateMultilineText($"reasoning {index}", 5)));
                    }

                    if (index % 17 == 0)
                    {
                        parts.Add(new OpenCodeToolMessagePart($"tool-{index}", "bash", OpenCodeToolStatus.Completed, "List files", CreateMultilineText($"file {index}", 10), null)
                        {
                            Input = $"{{\"command\":\"ls fixture {index}\"}}",
                        });
                    }

                    return CreateMessage(
                        $"msg-variable-{index}",
                        index % 2 == 0 ? OpenCodeMessageRole.User : OpenCodeMessageRole.Assistant,
                        format == OpenCodeTextFormat.Markdown
                            ? $"# Message {index}\n\n{text}\n\n```text\n{CreateMultilineText($"code {index}", 12)}\n```"
                            : text,
                        start.AddSeconds(index),
                        includeCompactionMarker: index > 0 && index % 19 == 0,
                        isOverflow: false,
                        format: format,
                        additionalParts: parts);
                })
                .ToArray();

            return new FakeSession
            {
                State = OpenCodeSessionState.Ready,
                StatusText = "Ready",
                Messages = messages,
                Capabilities = new OpenCodeSessionCapabilities
                {
                    SupportsMarkdown = true,
                    SupportsReasoning = true,
                    SupportsCompactionMarkers = true,
                    SupportsDiagnostics = true,
                    SupportsMessageActions = true,
                },
            };
        }

        public static FakeSession CreateHugeMixedVariableTranscript(int count)
        {
            var start = DateTimeOffset.UtcNow.AddMinutes(-count);
            var messages = Enumerable.Range(0, count)
                .Select(index =>
                {
                    var text = index % 23 == 0
                        ? CreateMultilineText($"huge tall wrapped response {index:D4}", 24)
                        : index % 11 == 0
                            ? CreateMultilineText($"huge medium response {index:D4}", 7)
                            : $"huge transcript message {index:D4}";
                    var format = index % 41 == 0 ? OpenCodeTextFormat.Markdown : OpenCodeTextFormat.PlainText;
                    var parts = new List<OpenCodeMessagePart>();

                    if (index % 53 == 0)
                    {
                        parts.Add(new OpenCodeReasoningMessagePart(CreateMultilineText($"huge reasoning {index:D4}", 6)));
                    }

                    if (index % 47 == 0)
                    {
                        parts.Add(new OpenCodeToolMessagePart($"tool-huge-{index:D4}", "bash", OpenCodeToolStatus.Completed, "List generated fixture files", CreateMultilineText($"tool output {index:D4}", 8), null)
                        {
                            Input = $"{{\"command\":\"ls huge-fixture-{index:D4}\"}}",
                        });
                    }

                    if (index % 67 == 0)
                    {
                        parts.Add(new OpenCodeFileMessagePart($"file:///tmp/huge-{index:D4}.txt", "text/plain", $"huge-{index:D4}.txt"));
                    }

                    var messageText = format == OpenCodeTextFormat.Markdown
                        ? $"# Huge Message {index:D4}\n\n{text}\n\n- item {index:D4}\n- item {index + 1:D4}\n\n```text\n{CreateMultilineText($"huge code {index:D4}", 10)}\n```"
                        : text;

                    return CreateMessage(
                        $"msg-huge-{index:D4}",
                        index % 2 == 0 ? OpenCodeMessageRole.User : OpenCodeMessageRole.Assistant,
                        messageText,
                        start.AddSeconds(index),
                        includeCompactionMarker: index > 0 && index % 97 == 0,
                        isOverflow: index > 0 && index % 194 == 0,
                        format: format,
                        additionalParts: parts,
                        diagnostics: index % 89 == 0 ? [new OpenCodeDiagnosticItem("tokens.total", (1000 + index).ToString(CultureInfo.InvariantCulture))] : null);
                })
                .ToArray();

            return new FakeSession
            {
                State = OpenCodeSessionState.Ready,
                StatusText = "Ready",
                Messages = messages,
                Capabilities = new OpenCodeSessionCapabilities
                {
                    SupportsMarkdown = true,
                    SupportsReasoning = true,
                    SupportsCompactionMarkers = true,
                    SupportsDiagnostics = true,
                    SupportsMessageActions = true,
                },
            };
        }

        public static FakeSession CreateLongTranscriptWithMarkdownTail(int count)
        {
            var session = CreateLongTranscript(count);
            var tail = CreateMessage(
                "msg-markdown-tail",
                OpenCodeMessageRole.Assistant,
                "Preparing directory list...",
                DateTimeOffset.UtcNow,
                format: OpenCodeTextFormat.Markdown);

            session.Messages = session.Messages
                .Take(Math.Max(0, count - 1))
                .Append(tail)
                .ToArray();
            session.Capabilities = session.Capabilities with
            {
                SupportsMarkdown = true,
                SupportsDiagnostics = true,
                SupportsMessageActions = true,
            };

            return session;
        }

        public static FakeSession CreateLongTranscriptWithReasoningTail(int count)
        {
            var session = CreateLongTranscript(count);
            var reasoning = string.Join(Environment.NewLine, Enumerable.Range(0, 80).Select(index => $"reasoning step {index:D2}"));
            var tail = new OpenCodeMessage(
                "msg-reasoning-tail",
                OpenCodeMessageRole.Assistant,
                DateTimeOffset.UtcNow,
                [
                    new OpenCodeReasoningMessagePart(reasoning),
                    new OpenCodeTextMessagePart("Final answer after the reasoning trace."),
                ],
                new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.4-mini-fast"), "build"),
                Array.Empty<OpenCodeDiagnosticItem>(),
                OpenCodeMessageActionAvailability.Copy);

            session.Messages = session.Messages
                .Take(Math.Max(0, count - 1))
                .Append(tail)
                .ToArray();
            session.Capabilities = session.Capabilities with
            {
                SupportsReasoning = true,
                SupportsDiagnostics = true,
                SupportsMessageActions = true,
            };

            return session;
        }

        public static FakeSession CreateMarkdownMessage()
        {
            return new FakeSession
            {
                State = OpenCodeSessionState.Ready,
                StatusText = "Ready",
                Messages =
                [
                    CreateMessage(
                        "msg-markdown",
                        OpenCodeMessageRole.Assistant,
                        MarkdownSample,
                        DateTimeOffset.UtcNow,
                        format: OpenCodeTextFormat.Markdown),
                ],
                Capabilities = new OpenCodeSessionCapabilities
                {
                    SupportsMarkdown = true,
                    SupportsDiagnostics = true,
                    SupportsMessageActions = true,
                },
            };
        }

        public static FakeSession CreateRuntimeDefaultedAssistantMarkdownMessage()
        {
            return new FakeSession
            {
                State = OpenCodeSessionState.Ready,
                StatusText = "Ready",
                Messages =
                [
                    CreateMessage(
                        "msg-runtime-default-markdown",
                        OpenCodeMessageRole.Assistant,
                        RuntimeDefaultedMarkdownSample,
                        DateTimeOffset.UtcNow,
                        format: OpenCodeTextFormat.Markdown),
                ],
                Capabilities = new OpenCodeSessionCapabilities
                {
                    SupportsMarkdown = true,
                    SupportsDiagnostics = true,
                    SupportsMessageActions = true,
                },
            };
        }

        public static FakeSession CreateMixedTranscript()
        {
            return new FakeSession
            {
                State = OpenCodeSessionState.Ready,
                StatusText = "Ready",
                Messages =
                [
                    CreateMessage(
                        "msg-user-plain",
                        OpenCodeMessageRole.User,
                        "Inspect the current control state.",
                        DateTimeOffset.UtcNow.AddMinutes(-1),
                        actions: OpenCodeMessageActionAvailability.Copy),
                    new OpenCodeMessage(
                        "msg-mixed",
                        OpenCodeMessageRole.Assistant,
                        DateTimeOffset.UtcNow,
                        new OpenCodeMessagePart[]
                        {
                            new OpenCodeTextMessagePart("""
# Summary

```json
{"value": 42}
```
""", OpenCodeTextFormat.Markdown),
                            new OpenCodeReasoningMessagePart("Reasoning trace"),
                            new OpenCodeToolMessagePart("tool-1", "bash", OpenCodeToolStatus.Completed, "Bash", "git status --short", null)
                            {
                                Input = "{\"command\":\"git status --short\"}",
                                Details = new Dictionary<string, string>
                                {
                                    ["duration"] = "15ms",
                                },
                            },
                            new OpenCodeFileMessagePart("C:\\repo\\README.md", "text/markdown", "README.md"),
                        },
                        new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.4-mini-fast"), "build"),
                        new OpenCodeDiagnosticItem[]
                        {
                            new("tokens.total", "42"),
                            new("finish", "stop"),
                        },
                        OpenCodeMessageActionAvailability.Copy | OpenCodeMessageActionAvailability.OpenExternal),
                ],
                Capabilities = new OpenCodeSessionCapabilities
                {
                    SupportsMarkdown = true,
                    SupportsReasoning = true,
                    SupportsDiagnostics = true,
                    SupportsMessageActions = true,
                },
            };
        }

        public static FakeSession CreateToolOnlyTranscript(OpenCodeToolStatus status)
        {
            return new FakeSession
            {
                State = OpenCodeSessionState.WaitingForTool,
                StatusText = "Running tools",
                Messages =
                [
                    new OpenCodeMessage(
                        "msg-tool-only",
                        OpenCodeMessageRole.Assistant,
                        DateTimeOffset.UtcNow,
                        new OpenCodeMessagePart[]
                        {
                            new OpenCodeToolMessagePart("tool-1", "bash", status, "List parent directories", "AudioTunePipeline\nBlazorApp1", null)
                            {
                                Input = "{\"command\":\"ls ..\"}",
                            },
                        },
                        new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.4-mini-fast"), "build"),
                        Array.Empty<OpenCodeDiagnosticItem>(),
                        OpenCodeMessageActionAvailability.None),
                ],
                ToolActivities =
                [
                    new OpenCodeToolActivity("tool-1", "bash", status, "List parent directories", "ls ..", DateTimeOffset.UtcNow),
                ],
                Capabilities = new OpenCodeSessionCapabilities(),
            };
        }

        public static FakeSession CreateApplyPatchToolTranscript(OpenCodeToolStatus status)
        {
            const string patchText = """
*** Begin Patch
*** Update File: src/App.cs
@@
-old
+new
*** Add File: docs/new.md
+hello
+world
*** Delete File: obsolete.txt
*** End Patch
""";
            var input = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string>
            {
                ["patchText"] = patchText,
            });

            return new FakeSession
            {
                State = OpenCodeSessionState.WaitingForTool,
                StatusText = "Running tools",
                Messages =
                [
                    new OpenCodeMessage(
                        "msg-patch-tool",
                        OpenCodeMessageRole.Assistant,
                        DateTimeOffset.UtcNow,
                        new OpenCodeMessagePart[]
                        {
                            new OpenCodeToolMessagePart("tool-patch-1", "apply_patch", status, null, null, null)
                            {
                                Input = input,
                            },
                        },
                        new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.4-mini-fast"), "build"),
                        Array.Empty<OpenCodeDiagnosticItem>(),
                        OpenCodeMessageActionAvailability.None),
                ],
                ToolActivities =
                [
                    new OpenCodeToolActivity("tool-patch-1", "apply_patch", status, null, null, DateTimeOffset.UtcNow),
                ],
                Capabilities = new OpenCodeSessionCapabilities(),
            };
        }

        public static FakeSession CreateLongMarkdownTranscript(int count)
        {
            var start = DateTimeOffset.UtcNow.AddMinutes(-count);
            var messages = Enumerable.Range(0, count)
                .Select(index => CreateMessage(
                    $"msg-markdown-{index}",
                    OpenCodeMessageRole.Assistant,
                    $"""
# Message {index}

```csharp
var value = {index};
```
""",
                    start.AddSeconds(index),
                    format: OpenCodeTextFormat.Markdown))
                .ToArray();

            return new FakeSession
            {
                State = OpenCodeSessionState.Ready,
                StatusText = "Ready",
                Messages = messages,
                Capabilities = new OpenCodeSessionCapabilities
                {
                    SupportsMarkdown = true,
                    SupportsDiagnostics = true,
                    SupportsMessageActions = true,
                },
            };
        }

        public static FakeSession CreateWithApproval(string sessionId, string requestId)
        {
            var session = CreateBaseline();
            session.SessionId = sessionId;
            session.PendingApproval = new OpenCodeApprovalRequest(
                requestId,
                sessionId,
                "edit",
                ["src/**"],
                "call-1",
                "msg-assistant",
                new Dictionary<string, string>());
            return session;
        }

        public static FakeSession CreateWithQuestion(string sessionId, string requestId)
        {
            return new FakeSession
            {
                SessionId = sessionId,
                State = OpenCodeSessionState.WaitingForApproval,
                StatusText = "Waiting for input",
                CanCancel = true,
                Messages =
                [
                    new OpenCodeMessage(
                        "msg-assistant",
                        OpenCodeMessageRole.Assistant,
                        DateTimeOffset.UtcNow,
                        [new OpenCodeTextMessagePart("I need an answer before continuing.")],
                        new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.4-mini-fast"), "build"),
                        Array.Empty<OpenCodeDiagnosticItem>(),
                        OpenCodeMessageActionAvailability.Copy),
                ],
                PendingQuestion = new OpenCodeQuestionRequest(
                    requestId,
                    sessionId,
                    [
                        new OpenCodeQuestionPrompt(
                            "Continue",
                            "How should I continue?",
                            [new OpenCodeQuestionOption("continue", "Proceed with the task")],
                            false,
                            false),
                    ],
                    "call-2",
                    "msg-assistant"),
                Capabilities = new OpenCodeSessionCapabilities
                {
                    SupportsApprovalHandling = true,
                    SupportsDiagnostics = true,
                    SupportsMessageActions = true,
                },
            };
        }

        public ValueTask DisposeAsync()
        {
            DisposeAsyncCallCount++;
            return ValueTask.CompletedTask;
        }

        public Task StartNewConversationAsync(CancellationToken cancellationToken = default)
        {
            StartNewConversationAsyncCallCount++;
            SessionId = string.Empty;
            Title = null;
            State = OpenCodeSessionState.Ready;
            StatusText = "Runtime ready";
            Messages = Array.Empty<OpenCodeMessage>();
            ToolActivities = Array.Empty<OpenCodeToolActivity>();
            PendingApproval = null;
            PendingQuestion = null;
            TodoItems = Array.Empty<OpenCodeTodoItem>();
            WorkBoundaries = Array.Empty<OpenCodeTranscriptWorkBoundary>();
            Capabilities = Capabilities with
            {
                SupportsChildSessions = false,
                ChildSessions = Array.Empty<OpenCodeSessionReference>(),
                SupportsRuntimeActions = false,
                RuntimeActions = Array.Empty<OpenCodeRuntimeActionOption>(),
                SupportsTaskProgress = false,
                TodoItems = Array.Empty<OpenCodeTodoItem>(),
            };
            RaiseChanged(OpenCodeSessionChangeKind.All);
            return Task.CompletedTask;
        }

        public void UpdateTailText(string text)
        {
            if (Messages.Count == 0)
            {
                return;
            }

            var tail = Messages[^1];
            var updatedParts = tail.Parts
                .Where(part => part is not OpenCodeTextMessagePart)
                .Prepend(new OpenCodeTextMessagePart(text))
                .ToArray();

            Messages = Messages
                .Take(Messages.Count - 1)
                .Append(tail with { Parts = updatedParts })
                .ToArray();

            RaiseChanged(OpenCodeSessionChangeKind.Transcript);
        }

        public void UpdateTitle(string? title)
        {
            Title = title;
            RaiseChanged(OpenCodeSessionChangeKind.Title);
        }

        public void UpdateTailMarkdownText(string text)
        {
            if (Messages.Count == 0)
            {
                return;
            }

            var tail = Messages[^1];
            var updatedParts = tail.Parts
                .Where(part => part is not OpenCodeTextMessagePart)
                .Prepend(new OpenCodeTextMessagePart(text, OpenCodeTextFormat.Markdown))
                .ToArray();

            Messages = Messages
                .Take(Messages.Count - 1)
                .Append(tail with { Parts = updatedParts })
                .ToArray();

            RaiseChanged(OpenCodeSessionChangeKind.Transcript);
        }

        public void UpdateToolOnlyOutput(string output)
        {
            if (Messages.Count == 0)
            {
                return;
            }

            var message = Messages[^1];
            var updatedParts = message.Parts
                .Select(part => part is OpenCodeToolMessagePart tool
                    ? tool with { Summary = output }
                    : part)
                .ToArray();

            Messages = Messages
                .Take(Messages.Count - 1)
                .Append(message with { Parts = updatedParts })
                .ToArray();

            RaiseChanged(OpenCodeSessionChangeKind.Transcript);
        }

        public void AppendAssistantMessage(string messageId, string text, bool includeCompactionMarker = false, bool isOverflow = false)
        {
            Messages = Messages
                .Append(CreateMessage(
                    messageId,
                    OpenCodeMessageRole.Assistant,
                    text,
                    DateTimeOffset.UtcNow,
                    includeCompactionMarker,
                    isOverflow))
                .ToArray();

            RaiseChanged(OpenCodeSessionChangeKind.Transcript);
        }

        public void ReplacePendingApproval(string requestId)
        {
            PendingApproval = new OpenCodeApprovalRequest(
                requestId,
                SessionId,
                "edit",
                ["src/**"],
                "call-edge",
                Messages.LastOrDefault()?.Id,
                new Dictionary<string, string>());
            State = OpenCodeSessionState.WaitingForApproval;
            StatusText = "Waiting for approval";
            RaiseChanged(OpenCodeSessionChangeKind.Approval);
        }

        public void ApplyCombinedTranscriptAndApprovalChange(string messageId, string text, string requestId)
        {
            Messages = Messages
                .Append(CreateMessage(messageId, OpenCodeMessageRole.Assistant, text, DateTimeOffset.UtcNow))
                .ToArray();
            PendingApproval = new OpenCodeApprovalRequest(
                requestId,
                SessionId,
                "edit",
                ["src/**"],
                "call-combined",
                messageId,
                new Dictionary<string, string>());
            State = OpenCodeSessionState.WaitingForApproval;
            StatusText = "Waiting for approval";
            RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.State);
        }

        public void CompleteToolActivities()
        {
            ToolActivities = ToolActivities
                .Select(activity => activity with { Status = OpenCodeToolStatus.Completed })
                .ToArray();
            RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
        }

        public void ReplacePendingQuestion(string requestId)
        {
            PendingQuestion = new OpenCodeQuestionRequest(
                requestId,
                SessionId,
                [
                    new OpenCodeQuestionPrompt(
                        "Continue",
                        "How should I continue?",
                        [new OpenCodeQuestionOption("continue", "Proceed with the task")],
                        false,
                        false),
                ],
                "call-edge-question",
                Messages.LastOrDefault()?.Id);
            State = OpenCodeSessionState.WaitingForApproval;
            StatusText = "Waiting for input";
            RaiseChanged(OpenCodeSessionChangeKind.Question);
        }

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SubmitAsync(string text, CancellationToken cancellationToken = default)
        {
            SubmitAsyncCallCount++;
            LastSubmittedText = text;
            StagedContextStatus = OpenCodeStagedContextStatus.Empty;
            return SubmitException is null
                ? Task.CompletedTask
                : Task.FromException(SubmitException);
        }

        public Task SubmitAsync(OpenCodePromptSubmission submission, CancellationToken cancellationToken = default)
        {
            SubmitAsyncCallCount++;
            LastPromptSubmission = submission;
            LastSubmittedText = submission.Text;
            StagedContextStatus = OpenCodeStagedContextStatus.Empty;
            return SubmitException is null
                ? Task.CompletedTask
                : Task.FromException(SubmitException);
        }

        public Task StageContextAsync(OpenCodeStagedContext context, CancellationToken cancellationToken = default)
        {
            StageContextAsyncCallCount++;
            LastStagedContext = context;
            StagedContextStatus = new OpenCodeStagedContextStatus(
                1,
                Encoding.UTF8.GetByteCount(context.Text),
                (long)Math.Round(context.Text.Length / 4d, MidpointRounding.AwayFromZero));
            RaiseChanged(OpenCodeSessionChangeKind.State);
            return Task.CompletedTask;
        }

        public Task ClearStagedContextAsync(string? contextId = null, CancellationToken cancellationToken = default)
        {
            LastStagedContext = null;
            StagedContextStatus = OpenCodeStagedContextStatus.Empty;
            RaiseChanged(OpenCodeSessionChangeKind.State);
            return Task.CompletedTask;
        }

        public Task<OpenCodeSessionSnapshot> ExportSnapshotAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new OpenCodeSessionSnapshot(
                OpenCodeSessionSnapshot.CurrentSchemaVersion,
                SessionId,
                DateTimeOffset.UtcNow,
                "C:/repo",
                State,
                State,
                StatusText,
                LastError,
                Messages,
                ToolActivities,
                Capabilities,
                Capabilities.CurrentModel,
                Capabilities.CurrentVariant,
                null,
                PendingApproval,
                PendingQuestion,
                Array.Empty<OpenCodeSnapshotCheckpointReference>(),
                Array.Empty<OpenCodeSnapshotNotice>(),
                Title));
        }

        public Task ImportSnapshotAsync(OpenCodeSessionSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            SessionId = snapshot.SessionId;
            Title = snapshot.Title;
            State = snapshot.RestoredState;
            StatusText = snapshot.StatusText;
            LastError = snapshot.LastError;
            Messages = snapshot.Messages;
            ToolActivities = snapshot.ToolActivities;
            Capabilities = snapshot.Capabilities;
            PendingApproval = snapshot.PendingApproval;
            PendingQuestion = snapshot.PendingQuestion;
            RaiseChanged(
                OpenCodeSessionChangeKind.Transcript
                | OpenCodeSessionChangeKind.ToolActivity
                | OpenCodeSessionChangeKind.State
                | OpenCodeSessionChangeKind.Capabilities
                | OpenCodeSessionChangeKind.Approval
                | OpenCodeSessionChangeKind.Question
                | OpenCodeSessionChangeKind.Title);
            return Task.CompletedTask;
        }

        public Task CancelAsync(CancellationToken cancellationToken = default)
        {
            CancelAsyncCallCount++;
            State = OpenCodeSessionState.Ready;
            StatusText = "Ready";
            RaiseChanged(OpenCodeSessionChangeKind.State);
            return Task.CompletedTask;
        }

        public Task RetryLastTurnAsync(CancellationToken cancellationToken = default)
        {
            RetryLastTurnAsyncCallCount++;
            return RetryException is null
                ? Task.CompletedTask
                : Task.FromException(RetryException);
        }

        public Task SetModelAsync(OpenCodeModelSelection selection, CancellationToken cancellationToken = default)
        {
            LastSelectedModel = selection;
            var selectedModel = Capabilities.AvailableModels.FirstOrDefault(model =>
                string.Equals(model.ProviderId, selection.ProviderId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(model.ModelId, selection.ModelId, StringComparison.OrdinalIgnoreCase));
            Capabilities = Capabilities with
            {
                CurrentModel = selection,
                AvailableVariants = selectedModel?.Variants ?? Array.Empty<string>(),
                CurrentVariant = selection.Variant,
            };
            RaiseChanged(OpenCodeSessionChangeKind.Capabilities);
            return Task.CompletedTask;
        }

        public Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default)
        {
            LastSelectedVariant = variant;
            SetVariantAsyncCallCount++;
            var currentModel = Capabilities.CurrentModel;
            Capabilities = Capabilities with
            {
                CurrentModel = currentModel is null
                    ? null
                    : new OpenCodeModelSelection(currentModel.ProviderId, currentModel.ModelId, variant),
                CurrentVariant = variant,
            };
            RaiseChanged(OpenCodeSessionChangeKind.Capabilities);
            return Task.CompletedTask;
        }

        public Task SetAgentAsync(string agentName, CancellationToken cancellationToken = default)
        {
            LastSelectedAgent = agentName;
            Capabilities = Capabilities with { CurrentAgent = agentName };
            RaiseChanged(OpenCodeSessionChangeKind.Capabilities);
            return Task.CompletedTask;
        }

        public Task ExecuteCommandAsync(OpenCodeCommandInvocation invocation, CancellationToken cancellationToken = default)
        {
            LastCommandInvocation = invocation;
            return CommandException is null
                ? Task.CompletedTask
                : Task.FromException(CommandException);
        }

        public Task ExecuteShellCommandAsync(OpenCodeShellCommandInvocation invocation, CancellationToken cancellationToken = default)
        {
            LastShellCommandInvocation = invocation;
            return ShellException is null
                ? Task.CompletedTask
                : Task.FromException(ShellException);
        }

        public Task<IReadOnlyList<OpenCodeFileMentionOption>> SearchFilesAsync(string query, bool includeDirectories = true, int limit = 50, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<OpenCodeFileMentionOption> files = FileMentionOptions ??
            [
                new OpenCodeFileMentionOption("src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs", "src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs", false),
                new OpenCodeFileMentionOption("docs/architecture", "docs/architecture", true),
            ];

            return Task.FromResult<IReadOnlyList<OpenCodeFileMentionOption>>(files
                .Where(file => string.IsNullOrWhiteSpace(query)
                               || file.Display.Contains(query, StringComparison.OrdinalIgnoreCase)
                               || file.Path.Contains(query, StringComparison.OrdinalIgnoreCase))
                .Take(limit)
                .ToArray());
        }

        public Task<OpenCodeCompactedTranscriptRange> RecallCompactedRangeAsync(OpenCodeCompactionRangeReference reference, CancellationToken cancellationToken = default)
        {
            LastCompactionRecallReference = reference;
            return Task.FromResult(new OpenCodeCompactedTranscriptRange(
                reference,
                [CreateMessage("msg-recalled", OpenCodeMessageRole.Assistant, "recalled earlier turn", DateTimeOffset.UtcNow)],
                true,
                "Loaded compacted range."));
        }

        public async Task<OpenCodeRuntimeActionResult> ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind action, CancellationToken cancellationToken = default)
        {
            LastRuntimeAction = action;
            if (RuntimeActionRelease is not null)
            {
                await RuntimeActionRelease.Task.WaitAsync(cancellationToken);
            }

            if (RuntimeActionException is not null)
            {
                throw RuntimeActionException;
            }

            var result = new OpenCodeRuntimeActionResult(action, $"{action} completed");
            if (action == OpenCodeRuntimeActionKind.Fork)
            {
                result = result with
                {
                    SessionReference = new OpenCodeSessionReference("ses-fork", SessionId, "Forked session", null, "build", null, Messages.LastOrDefault()?.Id, null),
                };
            }
            else if (action == OpenCodeRuntimeActionKind.Share && RuntimeActionShareUri is not null)
            {
                result = result with { ShareUri = RuntimeActionShareUri };
            }

            return result;
        }

        public Task RespondToApprovalAsync(OpenCodeApprovalDecision decision, CancellationToken cancellationToken = default)
        {
            LastApprovalDecision = decision;
            PendingApproval = null;
            State = OpenCodeSessionState.Ready;
            StatusText = "Ready";
            RaiseChanged(OpenCodeSessionChangeKind.Approval);
            return Task.CompletedTask;
        }

        public Task RespondToQuestionAsync(OpenCodeQuestionResponse response, CancellationToken cancellationToken = default)
        {
            LastQuestionResponse = response;
            PendingQuestion = null;
            RaiseChanged(OpenCodeSessionChangeKind.Question);
            return Task.CompletedTask;
        }

        public Task RejectQuestionAsync(string requestId, CancellationToken cancellationToken = default)
        {
            PendingQuestion = null;
            RaiseChanged(OpenCodeSessionChangeKind.Question);
            return Task.CompletedTask;
        }

        public void RaiseChanged(OpenCodeSessionChangeKind kind)
        {
            Changed?.Invoke(this, new OpenCodeSessionChangedEventArgs(kind));
        }

        private static OpenCodeMessage CreateMessage(
            string id,
            OpenCodeMessageRole role,
            string text,
            DateTimeOffset createdAt,
            bool includeCompactionMarker = false,
            bool isOverflow = false,
            OpenCodeTextFormat format = OpenCodeTextFormat.PlainText,
            IReadOnlyList<OpenCodeMessagePart>? additionalParts = null,
            IReadOnlyList<OpenCodeDiagnosticItem>? diagnostics = null,
            OpenCodeMessageActionAvailability? actions = null)
        {
            var parts = new List<OpenCodeMessagePart>
            {
                new OpenCodeTextMessagePart(text, format),
            };

            if (includeCompactionMarker)
            {
                parts.Add(new OpenCodeCompactionMessagePart(true, isOverflow));
            }

            if (additionalParts is not null)
            {
                parts.AddRange(additionalParts);
            }

            var resolvedActions = actions ?? (OpenCodeMessageActionAvailability.Copy
                | (role == OpenCodeMessageRole.User ? OpenCodeMessageActionAvailability.Retry : OpenCodeMessageActionAvailability.None));

            return new OpenCodeMessage(
                id,
                role,
                createdAt,
                parts,
                new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.4-mini-fast"), "build"),
                diagnostics ?? Array.Empty<OpenCodeDiagnosticItem>(),
                resolvedActions);
        }
    }

    private sealed class FakeHostBridge : IOpenCodeHostBridge
    {
        private readonly TaskCompletionSource<OpenCodeApprovalRequest> _approvalRequest = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<OpenCodeApprovalDecision> _approvalDecision = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<OpenCodeQuestionRequest> _questionRequest = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<OpenCodeQuestionResponse> _questionResponse = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public CancellationToken LastApprovalCancellationToken { get; private set; }

        public Task<OpenCodeApprovalDecision> RequestApprovalAsync(OpenCodeApprovalRequest request, CancellationToken cancellationToken = default)
        {
            LastApprovalCancellationToken = cancellationToken;
            _approvalRequest.TrySetResult(request);
            return _approvalDecision.Task;
        }

        public Task<OpenCodeQuestionResponse> RequestQuestionAsync(OpenCodeQuestionRequest request, CancellationToken cancellationToken = default)
        {
            _questionRequest.TrySetResult(request);
            return _questionResponse.Task;
        }

        public Task OpenExternalAsync(OpenCodeExternalOpenRequest request, CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        public Task<OpenCodeApprovalRequest> WaitForApprovalRequestAsync() => _approvalRequest.Task;

        public Task<OpenCodeQuestionRequest> WaitForQuestionRequestAsync() => _questionRequest.Task;

        public void CompleteApproval(OpenCodeApprovalDecision decision)
        {
            _approvalDecision.TrySetResult(decision);
        }

        public void CompleteQuestion(OpenCodeQuestionResponse response)
        {
            _questionResponse.TrySetResult(response);
        }
    }

    private sealed class CountingPendingHostBridge : IOpenCodeHostBridge
    {
        public int ApprovalRequestCount { get; private set; }

        public int QuestionRequestCount { get; private set; }

        public int ExternalOpenRequestCount { get; private set; }

        public OpenCodeExternalOpenRequest? LastExternalOpenRequest { get; private set; }

        public Task<OpenCodeApprovalDecision> RequestApprovalAsync(OpenCodeApprovalRequest request, CancellationToken cancellationToken = default)
        {
            ApprovalRequestCount++;
            return new TaskCompletionSource<OpenCodeApprovalDecision>(TaskCreationOptions.RunContinuationsAsynchronously).Task;
        }

        public Task<OpenCodeQuestionResponse> RequestQuestionAsync(OpenCodeQuestionRequest request, CancellationToken cancellationToken = default)
        {
            QuestionRequestCount++;
            return new TaskCompletionSource<OpenCodeQuestionResponse>(TaskCreationOptions.RunContinuationsAsynchronously).Task;
        }

        public Task OpenExternalAsync(OpenCodeExternalOpenRequest request, CancellationToken cancellationToken = default)
        {
            ExternalOpenRequestCount++;
            LastExternalOpenRequest = request;
            return Task.CompletedTask;
        }
    }

    private static void BindOwnedSession(OpenCodeControl control, IOpenCodeSession session)
    {
        var method = typeof(OpenCodeControl).GetMethod("BindSession", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        method!.Invoke(control, new object?[] { session, true });
    }

    private static bool IsAtScrollBottom(ScrollViewer scrollViewer)
    {
        var bottom = Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height);
        return bottom - scrollViewer.Offset.Y <= 8;
    }

    private static ScrollViewer GetTranscriptScrollViewer(OpenCodeControl control)
    {
        var scrollViewer = control.FindControl<ScrollViewer>("TranscriptScrollViewer");
        Assert.NotNull(scrollViewer);
        return scrollViewer!;
    }

    private static ScrollState ReadScrollState(ScrollViewer scrollViewer)
    {
        return new ScrollState(
            scrollViewer.Offset.Y,
            scrollViewer.Extent.Height,
            scrollViewer.Viewport.Height,
            Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height));
    }

    private static void AssertAtBottom(ScrollState state, double tolerance = 8)
    {
        Assert.InRange(Math.Abs(state.BottomY - state.OffsetY), 0, tolerance);
    }

    private static void AssertOffBottomAnchorPreserved(OpenCodeControl control, ScrollViewer scrollViewer, MessageAnchor expectedAnchor, ScrollState expectedState, double tolerance)
    {
        var currentState = ReadScrollState(scrollViewer);
        var currentAnchor = GetFirstVisibleMessageAnchor(control, scrollViewer);
        Assert.NotNull(currentAnchor);
        Assert.Equal(expectedAnchor.MessageId, currentAnchor!.Value.MessageId);
        Assert.InRange(Math.Abs(currentAnchor.Value.Y - expectedAnchor.Y), 0, tolerance);
        Assert.InRange(Math.Abs(currentState.OffsetY - expectedState.OffsetY), 0, tolerance);
        Assert.False(IsAtScrollBottom(scrollViewer));
    }

    private static async Task UserScrollToAsync(OpenCodeControl control, ScrollViewer scrollViewer, double offsetY, bool settle)
    {
        InvokeNonPublicHandler(control, "BeginTranscriptUserScrollInput");
        scrollViewer.Offset = new Vector(scrollViewer.Offset.X, Math.Clamp(offsetY, 0, Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height)));
        await WaitForLayoutAsync(2);
        if (settle)
        {
            InvokeNonPublicHandler(control, "EndTranscriptUserScrollInput");
            await WaitForLayoutAsync(4);
        }
    }

    private static async Task WaitForLayoutAsync(int passes)
    {
        for (var index = 0; index < passes; index++)
        {
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Render);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
        }
    }

    private static async Task WaitForInitialTranscriptFollowAsync()
    {
        await WaitForLayoutAsync(4);
        await Task.Delay(125);
        await WaitForLayoutAsync(2);
    }

    private static async Task WaitUntilAsync(Func<bool> predicate, TimeSpan timeout)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (predicate())
            {
                return;
            }

            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            await Task.Delay(25);
        }

        Assert.True(predicate(), "Timed out waiting for condition.");
    }

    private static MessageAnchor? GetFirstVisibleMessageAnchor(OpenCodeControl control, ScrollViewer scrollViewer)
    {
        var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
        Assert.NotNull(transcript);
        var messages = ((IEnumerable<object>)transcript!.ItemsSource!).ToArray();
        return transcript!
            .GetVisualDescendants()
            .OfType<Grid>()
            .Where(group => group.Name == "TranscriptMessageGroup" && messages.Contains(group.DataContext))
            .Select(item => CreateMessageAnchor(scrollViewer, item))
            .Where(anchor => anchor is not null)
            .OrderBy(anchor => Math.Abs(Math.Min(0, anchor!.Value.Y)))
            .ThenBy(anchor => anchor!.Value.Y)
            .FirstOrDefault();
    }

    private static MessageAnchor? GetCenterVisibleMessageAnchor(OpenCodeControl control, ScrollViewer scrollViewer)
    {
        var transcript = control.FindControl<ItemsRepeater>("TranscriptItems");
        Assert.NotNull(transcript);
        var messages = ((IEnumerable<object>)transcript!.ItemsSource!).ToArray();
        var middleY = Math.Max(0, scrollViewer.Viewport.Height / 2);
        return transcript!
            .GetVisualDescendants()
            .OfType<Grid>()
            .Where(group => group.Name == "TranscriptMessageGroup" && messages.Contains(group.DataContext))
            .Select(item => CreateMessageAnchor(scrollViewer, item))
            .Where(anchor => anchor is not null)
            .OrderBy(anchor => Math.Abs(anchor!.Value.Y - middleY))
            .ThenBy(anchor => anchor!.Value.Y)
            .FirstOrDefault();
    }

    private static MessageAnchor? CreateMessageAnchor(ScrollViewer scrollViewer, Control item)
    {
        if (item.DataContext is null)
        {
            return null;
        }

        var property = item.DataContext.GetType().GetProperty("Id");
        var id = property?.GetValue(item.DataContext)?.ToString();
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        var point = item.TranslatePoint(new Point(0, 0), scrollViewer);
        if (point is null)
        {
            return null;
        }

        var y = point.Value.Y;
        if (y + item.Bounds.Height < 0 || y > scrollViewer.Viewport.Height)
        {
            return null;
        }

        return new MessageAnchor(id, y);
    }

    private readonly record struct ScrollState(double OffsetY, double ExtentHeight, double ViewportHeight, double BottomY)
    {
        public double DistanceFromBottom => BottomY - OffsetY;
    }

    private readonly record struct MessageAnchor(string MessageId, double Y);

    private static string CreateMultilineText(string prefix, int count)
    {
        return string.Join(Environment.NewLine, Enumerable.Range(0, count).Select(index => $"{prefix} {index}"));
    }

    private static KeyEventArgs CreateEnterKeyArgs(KeyModifiers modifiers)
    {
        return new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = Key.Enter,
            KeyModifiers = modifiers,
        };
    }

    private static void InvokeNonPublicHandler(object target, string methodName, params object?[] arguments)
    {
        var method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        method!.Invoke(target, arguments);
    }

    private static T ReadResource<T>(OpenCodeControl control, string key)
    {
        Assert.True(control.Resources.TryGetResource(key, null, out var value), $"Missing resource '{key}'.");
        return Assert.IsType<T>(value);
    }

    private static Rect GetBoundsRelativeTo(Control child, Visual ancestor)
    {
        var point = child.TranslatePoint(new Point(0, 0), ancestor);
        Assert.NotNull(point);
        return new Rect(point!.Value, child.Bounds.Size);
    }

    private static Border FindTranscriptTextBubble(Window window, string text)
    {
        var bubbles = window.GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(block => block.IsVisible && string.Equals(block.Text, text, StringComparison.Ordinal))
            .Select(block => block.GetVisualAncestors()
                .OfType<Border>()
                .FirstOrDefault(border => border.Name == "TranscriptTextBlock"))
            .Where(border => border is not null)
            .Distinct()
            .ToArray();
        return Assert.Single(bubbles)!;
    }

    private static void AssertContainedInControl(Rect bounds, Control control, string label)
    {
        Assert.True(bounds.Left >= -1, $"{label} should not start left of the control.");
        Assert.True(bounds.Top >= -1, $"{label} should not start above the control.");
        Assert.True(bounds.Right <= control.Bounds.Width + 1, $"{label} should not extend beyond the control width.");
        Assert.True(bounds.Bottom <= control.Bounds.Height + 1, $"{label} should not extend beyond the control height.");
    }

    private static void AssertRailContrastBackplate(Border rail, Border backplate, Control control, string label)
    {
        var railBounds = GetBoundsRelativeTo(rail, control);
        var backplateBounds = GetBoundsRelativeTo(backplate, control);
        Assert.True(rail.IsVisible, $"{label} should be visible.");
        Assert.True(backplate.IsVisible, $"{label} contrast backplate should be visible.");
        Assert.True(railBounds.Width >= 2, $"{label} should use a visible two-pixel color stroke.");
        Assert.True(backplateBounds.Width > railBounds.Width, $"{label} should have a contrast backplate wider than the color stroke.");
        Assert.InRange(Math.Abs(backplateBounds.Right - railBounds.Right), 0, 1.5);
    }

    private static void AssertRailUsesRoleColor(Border rail, string role, string label)
    {
        var expected = ExpectedRailRoleColor(role);
        var actual = Assert.IsAssignableFrom<ISolidColorBrush>(rail.Background);
        Assert.Equal(expected, actual.Color);
    }

    private static Color ExpectedRailRoleColor(string role)
    {
        return role switch
        {
            nameof(OpenCodeMessageRole.User) => Color.Parse("#7AA2F7"),
            nameof(OpenCodeMessageRole.Tool) => Color.Parse("#7DD3FC"),
            nameof(OpenCodeMessageRole.Assistant) => Color.Parse("#8FD694"),
            _ => Color.Parse("#B9C4D2"),
        };
    }

    private static void AssertEditorBrowsable(MemberInfo member, EditorBrowsableState expected)
    {
        var attribute = member.GetCustomAttribute<EditorBrowsableAttribute>();

        Assert.NotNull(attribute);
        Assert.Equal(expected, attribute!.State);
    }

    private static void AssertHorizontallyContainedInControl(Rect bounds, Control control, string label)
    {
        Assert.True(bounds.Left >= -1, $"{label} should not start left of the control.");
        Assert.True(bounds.Right <= control.Bounds.Width + 1, $"{label} should not extend beyond the control width.");
    }

    private static bool IsEffectivelyVisible(Control control)
    {
        return control.IsVisible
            && control.GetVisualAncestors().OfType<Control>().All(ancestor => ancestor.IsVisible);
    }

    private static IReadOnlyList<string?> VisibleText(Visual root)
    {
        return root.GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(IsEffectivelyVisible)
            .Select(block => block.Text)
            .ToArray();
    }

    private static void AddComposerAttachmentsForTest(OpenCodeControl control, IReadOnlyList<OpenCodePromptAttachment> attachments)
    {
        var method = typeof(OpenCodeControl).GetMethod("AddComposerAttachments", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        method!.Invoke(control, [attachments]);
    }

    private static OpenCodeExternalOpenRequest CreateExternalRequestForTest(string target)
    {
        var method = typeof(OpenCodeControl).GetMethod("TryCreateExternalRequest", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.NotNull(method);
        var arguments = new object?[] { target, null, null };
        var result = (bool)method!.Invoke(null, arguments)!;
        Assert.True(result);
        return Assert.IsType<OpenCodeExternalOpenRequest>(arguments[1]);
    }

    private static bool ReadBoolProperty(object instance, string propertyName)
    {
        return (bool)(instance.GetType().GetProperty(propertyName)!.GetValue(instance) ?? false);
    }

    private static string ReadStringProperty(object instance, string propertyName)
    {
        return instance.GetType().GetProperty(propertyName)!.GetValue(instance)?.ToString() ?? string.Empty;
    }

    private static string ReadEnumName(object instance, string propertyName)
    {
        return ReadStringProperty(instance, propertyName);
    }

    private static bool IsTranscriptBlockKind(object? instance, string expectedKind)
    {
        return instance is not null
            && string.Equals(ReadEnumName(instance, "Kind"), expectedKind, StringComparison.Ordinal);
    }

    private static T ReadProperty<T>(object instance, string propertyName)
    {
        return (T)instance.GetType().GetProperty(propertyName)!.GetValue(instance)!;
    }

    private static IEnumerable<object> ReadViewModelMessages(OpenCodeControl control)
    {
        Assert.NotNull(control.DataContext);
        return ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages");
    }

    private static Button? FindToolDetailToggle(Window window, string headerText)
    {
        return window.GetVisualDescendants()
            .OfType<Button>()
            .FirstOrDefault(button =>
            {
                if (!button.IsVisible || button.Name != "ToolDetailToggleButton" || button.DataContext is null)
                {
                    return false;
                }

                var tool = button.DataContext.GetType().GetProperty("Tool")?.GetValue(button.DataContext);
                return tool is not null
                       && ReadStringProperty(tool, "Header").Contains(headerText, StringComparison.OrdinalIgnoreCase);
            });
    }

    private static object[] ReadBlocks(object message)
    {
        return ReadProperty<IEnumerable<object>>(message, "TextBlocks").ToArray();
    }

    private static object[] ReadTranscriptBlocks(object message)
    {
        return ReadProperty<IEnumerable<object>>(message, "Blocks").ToArray();
    }

    private static string[] ReadBlockKinds(object message)
    {
        return ReadBlocks(message)
            .Select(block => ReadEnumName(block, "Kind"))
            .ToArray();
    }

    private static string ReadBlockDisplayText(object message, int index)
    {
        return ReadStringProperty(ReadBlocks(message)[index], "DisplayText");
    }

    private static int ReadPrivateDictionaryCount(object instance, string fieldName)
    {
        var field = instance.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        var value = Assert.IsAssignableFrom<System.Collections.IDictionary>(field!.GetValue(instance));
        return value.Count;
    }

    private static void SetNonPublicField(object instance, string fieldName, object? value)
    {
        var field = instance.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(instance, value);
    }

    private static bool AreSameOrAdjacentHugeMessageIds(string expected, string actual)
    {
        return AreSameOrAdjacentIndexedMessageIds(expected, actual, "msg-huge-");
    }

    private static bool AreSameOrAdjacentVariableMessageIds(string expected, string actual)
    {
        return AreSameOrAdjacentIndexedMessageIds(expected, actual, "msg-variable-");
    }

    private static bool AreSameOrAdjacentIndexedMessageIds(string expected, string actual, string prefix)
    {
        if (string.Equals(expected, actual, StringComparison.Ordinal))
        {
            return true;
        }

        if (!expected.StartsWith(prefix, StringComparison.Ordinal) || !actual.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        return int.TryParse(expected[prefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var expectedIndex)
            && int.TryParse(actual[prefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var actualIndex)
            && Math.Abs(expectedIndex - actualIndex) <= 1;
    }

    private static string ReadFirstStringSegment(object instance, string propertyName)
    {
        var value = instance.GetType().GetProperty(propertyName)!.GetValue(instance);
        var segments = Assert.IsAssignableFrom<IEnumerable<string>>(value);
        return segments.First();
    }
}
