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
using System.Text.Json;
using TurnInlay.Core;
using TurnInlay.Testing;
using ShapeEllipse = Avalonia.Controls.Shapes.Ellipse;
using ShapePath = Avalonia.Controls.Shapes.Path;

namespace TurnInlay.Controls.Tests;


public sealed partial class AgentSessionViewTests
{
    [Fact]
    public async Task ComposerPrimaryActionsUseCompactDensityResourcesInWideLayout()
    {
        await _session.Dispatch(async () =>
        {
            const double tolerance = 1.5;
            var fakeSession = FakeSession.CreatePowerUser();
            fakeSession.SetCanCancelForTest(true);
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

            window.Show();
            await WaitForLayoutAsync(4);

            var cancelButton = control.FindControl<Button>("CancelButton");
            var submitButton = control.FindControl<Button>("SubmitButton");
            Assert.NotNull(cancelButton);
            Assert.NotNull(submitButton);
            Assert.Contains("danger", cancelButton!.Classes);
            Assert.Contains("primary", submitButton!.Classes);
            Assert.Contains("composerPrimaryAction", cancelButton.Classes);
            Assert.Contains("composerPrimaryAction", submitButton.Classes);

            var composerPadding = ReadResource<Thickness>(control, "AgentSessionViewComposerPrimaryActionPadding");
            var defaultPadding = ReadResource<Thickness>(control, "AgentSessionViewButtonPadding");
            var composerMinHeight = ReadResource<double>(control, "AgentSessionViewComposerPrimaryActionMinHeight");
            var defaultMinHeight = ReadResource<double>(control, "AgentSessionViewButtonMinHeight");
            var composerMinWidth = ReadResource<double>(control, "AgentSessionViewComposerPrimaryActionMinWidth");
            var composerRadius = ReadResource<CornerRadius>(control, "AgentSessionViewComposerSurfaceCornerRadius");
            Assert.Equal(new Thickness(5, 0), composerPadding);
            Assert.Equal(20, composerMinHeight);
            Assert.True(composerPadding.Top < defaultPadding.Top);
            Assert.True(composerPadding.Bottom < defaultPadding.Bottom);
            Assert.True(composerMinHeight < defaultMinHeight);
            Assert.Equal(composerPadding, cancelButton.Padding);
            Assert.Equal(composerPadding, submitButton.Padding);
            Assert.Equal(composerMinHeight, cancelButton.MinHeight);
            Assert.Equal(composerMinHeight, submitButton.MinHeight);
            Assert.Equal(composerMinWidth, cancelButton.MinWidth);
            Assert.Equal(composerMinWidth, submitButton.MinWidth);
            Assert.Equal(composerMinWidth, cancelButton.Width);
            Assert.Equal(composerMinWidth, submitButton.Width);
            Assert.Equal(composerRadius, cancelButton.CornerRadius);
            Assert.Equal(composerRadius, submitButton.CornerRadius);
            Assert.Equal(HorizontalAlignment.Center, cancelButton.HorizontalContentAlignment);
            Assert.Equal(HorizontalAlignment.Center, submitButton.HorizontalContentAlignment);
            Assert.Equal(VerticalAlignment.Center, cancelButton.VerticalContentAlignment);
            Assert.Equal(VerticalAlignment.Center, submitButton.VerticalContentAlignment);
            Assert.InRange(Math.Abs(cancelButton.Bounds.Height - submitButton.Bounds.Height), 0, tolerance);
            Assert.True(cancelButton.Bounds.Height < defaultMinHeight, "Wide Stop should render shorter than the broad default button height.");
            Assert.True(submitButton.Bounds.Height < defaultMinHeight, "Wide Send should render shorter than the broad default button height.");
            Assert.True(cancelButton.Bounds.Height >= composerMinHeight - tolerance);
            Assert.True(submitButton.Bounds.Height >= composerMinHeight - tolerance);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerPrimaryActionsKeepEqualBoundsWhenStopDisabled()
    {
        await _session.Dispatch(async () =>
        {
            const double tolerance = 1.5;
            var fakeSession = FakeSession.CreatePowerUser();
            fakeSession.SetCanCancelForTest(false);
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

            window.Show();
            await WaitForLayoutAsync(4);

            var cancelButton = control.FindControl<Button>("CancelButton");
            var submitButton = control.FindControl<Button>("SubmitButton");
            Assert.NotNull(cancelButton);
            Assert.NotNull(submitButton);
            Assert.False(cancelButton!.IsEnabled);
            Assert.True(submitButton!.IsEnabled);

            var composerMinHeight = ReadResource<double>(control, "AgentSessionViewComposerPrimaryActionMinHeight");
            var defaultMinHeight = ReadResource<double>(control, "AgentSessionViewButtonMinHeight");
            Assert.Equal(composerMinHeight, cancelButton.MinHeight);
            Assert.Equal(composerMinHeight, submitButton.MinHeight);
            Assert.InRange(Math.Abs(cancelButton.Bounds.Height - submitButton.Bounds.Height), 0, tolerance);
            var cancelBounds = GetBoundsRelativeTo(cancelButton, control);
            var submitBounds = GetBoundsRelativeTo(submitButton, control);
            Assert.InRange(Math.Abs(cancelBounds.Top - submitBounds.Top), 0, tolerance);
            Assert.InRange(Math.Abs(cancelBounds.Bottom - submitBounds.Bottom), 0, tolerance);
            Assert.True(cancelButton.Bounds.Height < defaultMinHeight, "Disabled Stop should preserve the approved compact composer height.");
            Assert.True(submitButton.Bounds.Height < defaultMinHeight, "Enabled Send should preserve the approved compact composer height.");
            Assert.True(cancelButton.Bounds.Height >= composerMinHeight - tolerance);
            Assert.True(submitButton.Bounds.Height >= composerMinHeight - tolerance);

            AssertBrushColor(cancelButton.Background, "#251D24", "Disabled Stop background");
            AssertBrushColor(cancelButton.BorderBrush, "#513443", "Disabled Stop border");
            AssertBrushColor(cancelButton.Foreground, "#B98292", "Disabled Stop foreground");
            Assert.Equal(1, cancelButton.Opacity);
            var cancelPresenter = Assert.Single(cancelButton.GetVisualDescendants()
                .OfType<ContentPresenter>()
                .Where(presenter => presenter.Name == "PART_ContentPresenter"));
            Assert.Equal(1, cancelPresenter.Opacity);
            AssertBrushColor(cancelPresenter.Background, "#251D24", "Disabled Stop presenter background");
            AssertBrushColor(cancelPresenter.BorderBrush, "#513443", "Disabled Stop presenter border");
            AssertBrushColor(cancelPresenter.Foreground, "#B98292", "Disabled Stop presenter foreground");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerBottomControlsUseComposerLocalDensityResources()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            fakeSession.SetCanCancelForTest(true);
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

            window.Show();
            await WaitForLayoutAsync(4);

            var attachButton = control.FindControl<Button>("AttachButton");
            var agentPicker = control.FindControl<ComboBox>("AgentPicker");
            var runTargetButton = control.FindControl<Button>("RunTargetButton");
            var cancelButton = control.FindControl<Button>("CancelButton");
            var submitButton = control.FindControl<Button>("SubmitButton");
            var composerPromptLayout = control.FindControl<ComposerPromptLayoutPanel>("ComposerPromptLayout");

            Assert.NotNull(attachButton);
            Assert.NotNull(agentPicker);
            Assert.NotNull(runTargetButton);
            Assert.NotNull(cancelButton);
            Assert.NotNull(submitButton);
            Assert.NotNull(composerPromptLayout);
            Assert.Contains("composerSecondaryAction", attachButton!.Classes);
            Assert.Contains("composerSelector", agentPicker!.Classes);
            Assert.Contains("composerSelector", runTargetButton!.Classes);
            Assert.DoesNotContain("runTargetSelector", runTargetButton.Classes);
            Assert.DoesNotContain("inlineSelector", agentPicker.Classes);
            Assert.DoesNotContain("inlineSelector", runTargetButton.Classes);
            Assert.Equal("Attach prompt file", AutomationProperties.GetName(attachButton));
            Assert.Equal("Attach prompt file", ToolTip.GetTip(attachButton));
            Assert.NotEqual("Attach", attachButton.Content);
            var attachIconHost = Assert.IsType<Viewbox>(attachButton.Content);
            Assert.IsType<ShapePath>(attachIconHost.Child);

            Assert.Equal(ReadResource<Thickness>(control, "AgentSessionViewComposerSecondaryActionPadding"), attachButton.Padding);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerSecondaryActionMinHeight"), attachButton.MinHeight);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerSecondaryActionFontSize"), attachButton.FontSize);
            Assert.Equal(ReadResource<Thickness>(control, "AgentSessionViewComposerSelectorPadding"), agentPicker.Padding);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerSelectorMinHeight"), agentPicker.MinHeight);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerSelectorFontSize"), agentPicker.FontSize);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerAgentSelectorWidth"), agentPicker.Width);
            Assert.Equal(BrushColor(agentPicker.Background), BrushColor(runTargetButton.Background));
            Assert.Equal(BrushColor(agentPicker.BorderBrush), BrushColor(runTargetButton.BorderBrush));
            Assert.Equal(agentPicker.BorderThickness, runTargetButton.BorderThickness);
            Assert.Equal(agentPicker.CornerRadius, runTargetButton.CornerRadius);
            Assert.Equal(Colors.Transparent, BrushColor(runTargetButton.Background));
            Assert.Equal(Colors.Transparent, BrushColor(runTargetButton.BorderBrush));
            Assert.Equal(ReadResource<Thickness>(control, "AgentSessionViewComposerSelectorPadding"), runTargetButton.Padding);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerSelectorMinHeight"), runTargetButton.MinHeight);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerSelectorFontSize"), runTargetButton.FontSize);
            Assert.Equal(agentPicker.Padding, runTargetButton.Padding);
            Assert.Equal(agentPicker.MinHeight, runTargetButton.MinHeight);
            Assert.Equal(agentPicker.FontSize, runTargetButton.FontSize);
            var agentTemplateBackground = Assert.Single(agentPicker.GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.Name == "Background"));
            var runTargetTemplatePresenter = Assert.Single(runTargetButton.GetVisualDescendants()
                .OfType<ContentPresenter>()
                .Where(presenter => presenter.Name == "PART_ContentPresenter"));
            Assert.Equal(BrushColor(agentTemplateBackground.Background), BrushColor(runTargetTemplatePresenter.Background));
            Assert.Equal(BrushColor(agentTemplateBackground.BorderBrush), BrushColor(runTargetTemplatePresenter.BorderBrush));

            window.MouseMove(CenterOf(agentPicker, window), RawInputModifiers.None);
            await WaitForLayoutAsync(2);
            AssertBrushColor(agentPicker.Background, "#17202C", "Agent selector hover background");
            AssertBrushColor(agentPicker.BorderBrush, "#273344", "Agent selector hover border");
            AssertBrushColor(agentTemplateBackground.Background, "#17202C", "Agent selector template hover background");
            AssertBrushColor(agentTemplateBackground.BorderBrush, "#273344", "Agent selector template hover border");
            var agentHoverBackground = BrushColor(agentPicker.Background);
            var agentHoverBorder = BrushColor(agentPicker.BorderBrush);
            var agentTemplateHoverBackground = BrushColor(agentTemplateBackground.Background);
            var agentTemplateHoverBorder = BrushColor(agentTemplateBackground.BorderBrush);

            window.MouseMove(CenterOf(runTargetButton, window), RawInputModifiers.None);
            await WaitForLayoutAsync(2);
            Assert.Equal(agentHoverBackground, BrushColor(runTargetButton.Background));
            Assert.Equal(agentHoverBorder, BrushColor(runTargetButton.BorderBrush));
            AssertBrushColor(runTargetButton.Background, "#17202C", "Run target selector hover background");
            AssertBrushColor(runTargetButton.BorderBrush, "#273344", "Run target selector hover border");
            Assert.Equal(agentTemplateHoverBackground, BrushColor(runTargetTemplatePresenter.Background));
            Assert.Equal(agentTemplateHoverBorder, BrushColor(runTargetTemplatePresenter.BorderBrush));
            AssertBrushColor(runTargetTemplatePresenter.Background, "#17202C", "Run target selector template hover background");
            AssertBrushColor(runTargetTemplatePresenter.BorderBrush, "#273344", "Run target selector template hover border");
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerPromptRowSpacing"), composerPromptLayout!.RowSpacing);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerActionGap"), composerPromptLayout.ColumnSpacing);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerPrimaryRailGap"), composerPromptLayout.PrimaryRailSpacing);

            var runTargetContent = Assert.IsType<Grid>(runTargetButton.Content);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerRunTargetContentGap"), runTargetContent.ColumnSpacing);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerRunTargetMaxWidth"), runTargetContent.MaxWidth);
            Assert.DoesNotContain(runTargetContent.Children.OfType<TextBlock>(), block => string.Equals(block.Text, "v", StringComparison.Ordinal));
            Assert.IsType<ShapePath>(runTargetContent.Children[1]);
            var selectorLineHeight = ReadResource<double>(control, "AgentSessionViewComposerSelectorLineHeight");
            var agentText = GetVisibleComposerSelectorText(agentPicker);
            var runTargetText = GetVisibleComposerSelectorText(runTargetButton);
            Assert.Equal(selectorLineHeight, agentText.LineHeight);
            Assert.Equal(selectorLineHeight, runTargetText.LineHeight);
            AssertComposerSelectorTextBaselinesAligned(agentPicker, runTargetButton, control, 1.0);

            Assert.Equal(ReadResource<Thickness>(control, "AgentSessionViewComposerPrimaryActionPadding"), cancelButton!.Padding);
            Assert.Equal(ReadResource<Thickness>(control, "AgentSessionViewComposerPrimaryActionPadding"), submitButton!.Padding);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerPrimaryActionMinHeight"), cancelButton.MinHeight);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerPrimaryActionMinHeight"), submitButton.MinHeight);
            Assert.True(attachButton.MinHeight <= 24);
            Assert.True(agentPicker.MinHeight <= 24);
            Assert.True(runTargetButton.MinHeight <= 24);
            Assert.True(cancelButton.MinHeight <= 24);
            Assert.True(submitButton.MinHeight <= 24);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;

            static Point CenterOf(Control child, Visual ancestor)
            {
                var bounds = GetBoundsRelativeTo(child, ancestor);
                return new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            }
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerPromptSurfaceUsesHeaderLikeCornerRadii()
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

            window.Show();
            await WaitForLayoutAsync(4);

            var inputSurface = control.FindControl<Border>("ComposerInputSurface");
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(inputSurface);
            Assert.NotNull(composer);

            var surfaceRadius = ReadResource<CornerRadius>(control, "AgentSessionViewComposerSurfaceCornerRadius");
            var promptRadius = ReadResource<CornerRadius>(control, "AgentSessionViewComposerPromptCornerRadius");
            var toolbarRadius = ReadResource<CornerRadius>(control, "AgentSessionViewToolbarCornerRadius");
            var statusChipRadius = ReadResource<CornerRadius>(control, "AgentSessionViewStatusChipCornerRadius");

            Assert.Equal(surfaceRadius, inputSurface!.CornerRadius);
            AssertBrushColor(inputSurface.Background, "#1A1F28", "Composer input surface background");
            AssertBrushColor(inputSurface.BorderBrush, "#26303D", "Composer input surface border");
            Assert.Equal(toolbarRadius, surfaceRadius);
            Assert.True(surfaceRadius.TopLeft <= 6, "Composer surface should use the tighter header radius, not the former 16px pill shape.");
            Assert.Equal(promptRadius, composer!.CornerRadius);
            Assert.Equal(statusChipRadius, promptRadius);
            Assert.True(composer.CornerRadius.TopLeft < surfaceRadius.TopLeft, "The prompt box should not inherit the broad base TextBox radius.");
            AssertBrushColor(composer.Background, "#171C25", "Composer text box inactive background");
            AssertBrushColor(composer.BorderBrush, "#303846", "Composer text box inactive border");
            Assert.Equal(new Thickness(1), composer.BorderThickness);

            var templateBorder = Assert.Single(composer.GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.Name == "PART_BorderElement"));
            AssertBrushColor(templateBorder.Background, "#171C25", "Composer text box template inactive background");
            AssertBrushColor(templateBorder.BorderBrush, "#303846", "Composer text box template inactive border");
            Assert.Equal(new Thickness(1), templateBorder.BorderThickness);

            composer.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));
            await WaitForLayoutAsync(2);
            AssertBrushColor(composer.Background, "#1A2333", "Composer text box focused background");
            AssertBrushColor(composer.BorderBrush, "#7AA2F7", "Composer text box focused border");
            AssertBrushColor(templateBorder.Background, "#1A2333", "Composer text box template focused background");
            AssertBrushColor(templateBorder.BorderBrush, "#7AA2F7", "Composer text box template focused border");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerReadySurfaceFitsTwoTightRows()
    {
        await _session.Dispatch(async () =>
        {
            const double tolerance = 2;
            var fakeSession = FakeSession.CreatePowerUser();
            fakeSession.SetCanCancelForTest(true);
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

            window.Show();
            await WaitForLayoutAsync(4);

            var inputSurface = control.FindControl<Border>("ComposerInputSurface");
            var composerPromptLayout = control.FindControl<ComposerPromptLayoutPanel>("ComposerPromptLayout");
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var attachButton = control.FindControl<Button>("AttachButton");
            var agentPicker = control.FindControl<ComboBox>("AgentPicker");
            var runTargetButton = control.FindControl<Button>("RunTargetButton");
            var cancelButton = control.FindControl<Button>("CancelButton");
            var submitButton = control.FindControl<Button>("SubmitButton");
            Assert.NotNull(inputSurface);
            Assert.NotNull(composerPromptLayout);
            Assert.NotNull(composer);
            Assert.NotNull(attachButton);
            Assert.NotNull(agentPicker);
            Assert.NotNull(runTargetButton);
            Assert.NotNull(cancelButton);
            Assert.NotNull(submitButton);

            var surfacePadding = ReadResource<Thickness>(control, "AgentSessionViewComposerSurfacePadding");
            var promptRowSpacing = ReadResource<double>(control, "AgentSessionViewComposerPromptRowSpacing");
            var composerLineHeight = ReadResource<double>(control, "AgentSessionViewComposerTextBoxLineHeight");
            var composerPadding = ReadResource<Thickness>(control, "AgentSessionViewComposerTextBoxPadding");
            var composerBorderThickness = composer!.BorderThickness;
            var expectedTwoLinePromptHeight = composerLineHeight * ReadResource<int>(control, "AgentSessionViewComposerTextBoxMinLines")
                + composerPadding.Top
                + composerPadding.Bottom
                + composerBorderThickness.Top
                + composerBorderThickness.Bottom;
            var actionRowHeight = new[]
            {
                attachButton!.Bounds.Height,
                agentPicker!.Bounds.Height,
                runTargetButton!.Bounds.Height,
                cancelButton!.Bounds.Height,
                submitButton!.Bounds.Height,
            }.Max();
            var expectedSurfaceHeight = inputSurface!.BorderThickness.Top
                + surfacePadding.Top
                + composer.Bounds.Height
                + promptRowSpacing
                + actionRowHeight
                + surfacePadding.Bottom
                + inputSurface.BorderThickness.Bottom;

            Assert.Equal(surfacePadding, inputSurface.Padding);
            Assert.Equal(promptRowSpacing, composerPromptLayout!.RowSpacing);
            Assert.True(promptRowSpacing < ReadResource<double>(control, "AgentSessionViewComposerInnerRowSpacing"));
            Assert.InRange(Math.Abs(composer.Bounds.Height - expectedTwoLinePromptHeight), 0, tolerance);
            Assert.InRange(inputSurface.Bounds.Height, 68, 78.5);
            Assert.InRange(Math.Abs(inputSurface.Bounds.Height - expectedSurfaceHeight), 0, tolerance);
            Assert.True(GetBoundsRelativeTo(cancelButton, control).Top > GetBoundsRelativeTo(composer, control).Bottom);
            Assert.True(GetBoundsRelativeTo(submitButton, control).Top > GetBoundsRelativeTo(composer, control).Bottom);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerDensityReducesWideFootprintAndKeepsHeaderContextVisible()
    {
        await _session.Dispatch(async () =>
        {
            const double tolerance = 1.5;
            var fakeSession = FakeSession.CreatePowerUser();
            fakeSession.SetCanCancelForTest(true);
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

            window.Show();
            await WaitForLayoutAsync(4);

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

            Assert.Null(control.FindControl<Grid>("ComposerHelperRow"));
            Assert.Contains(contextSize!, titleRow!.Children);
            Assert.Equal(11, contextSize!.FontSize);
            Assert.Equal(TextTrimming.CharacterEllipsis, contextSize.TextTrimming);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewHeaderContextMaxWidth"), contextSize.MaxWidth);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerSpacing"), composerRoot!.Spacing);
            Assert.Equal(ReadResource<Thickness>(control, "AgentSessionViewComposerSurfacePadding"), inputSurface!.Padding);
            Assert.True(ReadResource<Thickness>(control, "AgentSessionViewComposerSurfacePadding").Top < ReadResource<Thickness>(control, "AgentSessionViewComposerInnerPadding").Top);
            Assert.True(ReadResource<double>(control, "AgentSessionViewComposerPromptRowSpacing") < ReadResource<double>(control, "AgentSessionViewComposerInnerRowSpacing"));
            Assert.True(ReadResource<double>(control, "AgentSessionViewComposerInnerRowSpacing") < 8);
            Assert.DoesNotContain(
                window.GetVisualDescendants().OfType<TextBlock>(),
                block => block.IsVisible && string.Equals(block.Text, "Enter sends. Shift+Enter/Ctrl+Enter adds a line. Use / commands, @ mentions, and ! shell.", StringComparison.Ordinal));

            var inputBounds = GetBoundsRelativeTo(inputSurface, control);
            var actionBounds = GetBoundsRelativeTo(actionRow!, control);
            var contextBounds = GetBoundsRelativeTo(contextSize, control);
            Assert.True(inputBounds.Height <= 78.5, "The ready composer input surface should stay within the compact two-row plus two-line prompt target.");
            Assert.True(actionBounds.Top >= inputBounds.Top);
            Assert.True(contextBounds.Bottom <= inputBounds.Top + tolerance, "The context size readout should stay in the compact header, not below the composer.");
            Assert.True(contextSize.IsVisible);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerPromptDefaultsToTwoLinesAndPreservesTextTrim()
    {
        await _session.Dispatch(async () =>
        {
            const double tolerance = 1.5;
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

            window.Show();
            await WaitForLayoutAsync(4);

            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(composer);
            Assert.True(composer!.IsVisible);
            Assert.Equal(15, composer.FontSize);
            var lineHeight = ReadResource<double>(control, "AgentSessionViewComposerTextBoxLineHeight");
            var minLines = ReadResource<int>(control, "AgentSessionViewComposerTextBoxMinLines");
            var maxLines = ReadResource<int>(control, "AgentSessionViewComposerTextBoxMaxLines");
            Assert.Equal(lineHeight, composer.LineHeight);
            Assert.Equal(2, minLines);
            Assert.Equal(7, maxLines);
            Assert.Equal(minLines, composer.MinLines);
            Assert.Equal(maxLines, composer.MaxLines);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerTextBoxMinHeight"), composer.MinHeight);
            Assert.Equal(ReadResource<Thickness>(control, "AgentSessionViewComposerTextBoxPadding"), composer.Padding);
            Assert.Equal(0, composer.Padding.Top);
            Assert.Equal(2, composer.Padding.Bottom);
            Assert.Equal(new Thickness(1), composer.BorderThickness);
            var presenterTopTrim = ReadResource<double>(control, "AgentSessionViewComposerTextPresenterTopTrim");
            Assert.Equal(-1, presenterTopTrim);
            var placeholder = Assert.Single(composer.GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(block => block.Name == "PART_Placeholder"));
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerTextBoxLineHeight"), placeholder.Height);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerTextBoxLineHeight"), placeholder.MaxHeight);
            AssertComposerTextTopTrim(presenterTopTrim, placeholder.RenderTransform);
            var expectedTwoLineHeight = (lineHeight * minLines)
                + composer.Padding.Top
                + composer.Padding.Bottom
                + composer.BorderThickness.Top
                + composer.BorderThickness.Bottom;
            Assert.InRange(Math.Abs(composer.Bounds.Height - expectedTwoLineHeight), 0, tolerance);
            var emptyPromptHeight = composer.Bounds.Height;

            composer.Text = "Summarize this change";
            composer.CaretIndex = composer.Text.Length;
            await WaitForLayoutAsync(4);

            var textPresenter = Assert.Single(composer.GetVisualDescendants().OfType<TextPresenter>());
            var textPresenterBounds = GetBoundsRelativeTo(textPresenter, composer);
            Assert.True(textPresenter.IsVisible);
            AssertComposerTextTopTrim(presenterTopTrim, textPresenter.RenderTransform);
            Assert.True(textPresenter.Bounds.Height > 0, "A non-empty one-line prompt should arrange the live text presenter.");
            Assert.InRange(Math.Abs(composer.Bounds.Height - expectedTwoLineHeight), 0, tolerance);
            Assert.True(composer.Bounds.Height <= emptyPromptHeight + tolerance, "A short non-empty one-line prompt should keep the two-line baseline.");
            Assert.True(textPresenterBounds.Top >= presenterTopTrim - tolerance, "The one-line text presenter should only use the intentional top trim.");
            Assert.True(textPresenterBounds.Top <= presenterTopTrim + tolerance, "The one-line text presenter should trim the top by one pixel.");
            Assert.True(textPresenterBounds.Bottom <= composer.Bounds.Height - composer.Padding.Bottom + tolerance, "The one-line text presenter should preserve the prompt bottom inset.");

            composer.Text = "First line" + Environment.NewLine + "Second line";
            composer.CaretIndex = composer.Text.Length;
            await WaitForLayoutAsync(4);

            textPresenter = Assert.Single(composer.GetVisualDescendants().OfType<TextPresenter>());
            textPresenterBounds = GetBoundsRelativeTo(textPresenter, composer);
            AssertComposerTextTopTrim(presenterTopTrim, textPresenter.RenderTransform);
            Assert.InRange(Math.Abs(composer.Bounds.Height - expectedTwoLineHeight), 0, tolerance);
            Assert.True(textPresenterBounds.Top >= presenterTopTrim - tolerance, "The two-line text presenter should only use the intentional top trim.");
            Assert.True(textPresenterBounds.Top <= presenterTopTrim + tolerance, "The two-line text presenter should trim the top by one pixel.");
            Assert.True(textPresenterBounds.Bottom <= composer.Bounds.Height - composer.Padding.Bottom + tolerance, "The two-line text presenter should preserve the prompt bottom inset.");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    private static void AssertComposerTextTopTrim(double topTrim, ITransform? transform)
    {
        var translate = Assert.IsType<TranslateTransform>(transform);
        Assert.Equal(topTrim, translate.Y);
    }

    [Fact]
    public async Task ComposerTransientRowsAndAttachmentChipsUseTightLocalDensity()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                AvailableCommands =
                [
                    new TurnInlayCommandOption("review", "Review changes", TurnInlayCommandSource.RuntimeCommand)
                    {
                        Hints = ["$ARGUMENTS"],
                    },
                ],
            };
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var attachments = control.FindControl<ItemsControl>("ComposerAttachmentItems");
            var suggestionCard = control.FindControl<Border>("ComposerSuggestionCard");
            var hintCard = control.FindControl<Border>("ComposerCommandHintCard");

            window.Show();
            await WaitForLayoutAsync(4);
            AddComposerAttachmentsForTest(control, [new TurnInlayPromptAttachment("file:///C:/repo/README.md", "text/markdown", "README.md")]);
            await WaitUntilAsync(() => attachments!.IsVisible, TimeSpan.FromSeconds(2));
            await WaitForLayoutAsync(2);

            var removeButton = Assert.Single(window.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => IsEffectivelyVisible(button) && AutomationProperties.GetName(button) == "Remove prompt attachment"));
            var chipPadding = ReadResource<Thickness>(control, "AgentSessionViewComposerChipPadding");
            var attachmentBorder = attachments!.GetVisualDescendants()
                .OfType<Border>()
                .First(border => border.Padding == chipPadding && border.Child is StackPanel { Orientation: Orientation.Horizontal });
            var attachmentStack = Assert.IsType<StackPanel>(attachmentBorder.Child);
            Assert.Equal(chipPadding, attachmentBorder.Padding);
            Assert.Equal(ReadResource<Thickness>(control, "AgentSessionViewComposerChipRemovePadding"), removeButton.Padding);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerChipRemoveMinHeight"), removeButton.MinHeight);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerChipGap"), attachmentStack.Spacing);
            Assert.True(attachmentBorder.Bounds.Height < 34, "Composer attachment chips should be tighter than the old broad chip shape.");

            composer!.Text = "/";
            composer.CaretIndex = composer.Text.Length;
            await WaitUntilAsync(() => suggestionCard!.IsVisible, TimeSpan.FromSeconds(2));
            await WaitForLayoutAsync(2);

            Assert.Equal(ReadResource<Thickness>(control, "AgentSessionViewComposerSuggestionPadding"), suggestionCard!.Padding);
            var suggestionButton = Assert.Single(window.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => IsEffectivelyVisible(button)
                    && AutomationProperties.GetName(button) is { } name
                    && name.Contains("composer suggestion", StringComparison.OrdinalIgnoreCase)));
            Assert.Equal(ReadResource<Thickness>(control, "AgentSessionViewComposerCommandRowPadding"), suggestionButton.Padding);
            var suggestionGrid = Assert.IsType<Grid>(suggestionButton.Content);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerCommandRowColumnGap"), suggestionGrid.ColumnSpacing);
            var suggestionTextStack = Assert.IsType<StackPanel>(suggestionGrid.Children[1]);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerCommandRowTextGap"), suggestionTextStack.Spacing);

            composer.Text = "/review branch";
            composer.CaretIndex = composer.Text.Length;
            await WaitUntilAsync(() => hintCard!.IsVisible, TimeSpan.FromSeconds(2));
            await WaitForLayoutAsync(2);

            Assert.Equal(ReadResource<Thickness>(control, "AgentSessionViewComposerCommandHintPadding"), hintCard!.Padding);
            var hintGrid = Assert.IsType<Grid>(hintCard.Child);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerCommandRowColumnGap"), hintGrid.ColumnSpacing);
            var hintTextStack = Assert.IsType<StackPanel>(hintGrid.Children[1]);
            Assert.Equal(ReadResource<double>(control, "AgentSessionViewComposerCommandRowTextGap"), hintTextStack.Spacing);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerToolbarPlacesAttachLeftAndRunTargetBeforeStop()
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

            window.Show();
            await WaitForLayoutAsync(4);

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
    public async Task ComposerPromptDefaultsToTwoLinesAndCapsAtSevenLinesInWideLayout()
    {
        await _session.Dispatch(async () =>
        {
            const double tolerance = 1.5;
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

            window.Show();
            await WaitForLayoutAsync(2);

            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var cancelButton = control.FindControl<Button>("CancelButton");
            var submitButton = control.FindControl<Button>("SubmitButton");

            Assert.NotNull(composer);
            Assert.NotNull(cancelButton);
            Assert.NotNull(submitButton);
            Assert.True(composer!.IsVisible);
            var lineHeight = ReadResource<double>(control, "AgentSessionViewComposerTextBoxLineHeight");
            var padding = ReadResource<Thickness>(control, "AgentSessionViewComposerTextBoxPadding");
            var borderThickness = composer!.BorderThickness;
            var minLines = ReadResource<int>(control, "AgentSessionViewComposerTextBoxMinLines");
            var maxLines = ReadResource<int>(control, "AgentSessionViewComposerTextBoxMaxLines");
            var twoLineHeight = composer.Bounds.Height;
            var expectedTwoLineHeight = (lineHeight * minLines) + padding.Top + padding.Bottom + borderThickness.Top + borderThickness.Bottom;
            var expectedSevenLineHeight = (lineHeight * maxLines) + padding.Top + padding.Bottom + borderThickness.Top + borderThickness.Bottom;
            Assert.InRange(Math.Abs(twoLineHeight - expectedTwoLineHeight), 0, tolerance);

            var composerBounds = GetBoundsRelativeTo(composer, control);
            var cancelBounds = GetBoundsRelativeTo(cancelButton!, control);
            var submitBounds = GetBoundsRelativeTo(submitButton!, control);
            Assert.True(cancelBounds.Top > composerBounds.Bottom, "Wide Stop should stay in the lower action row.");
            Assert.True(submitBounds.Top > composerBounds.Bottom, "Wide Send should stay in the lower action row.");
            Assert.True(cancelBounds.Left < submitBounds.Left, "Wide primary actions should keep Stop before Send.");

            composer.Text = CreateMultilineText("line", maxLines);
            composer.CaretIndex = composer.Text.Length;
            await WaitForLayoutAsync(4);

            var sevenLineHeight = composer.Bounds.Height;
            Assert.True(sevenLineHeight > twoLineHeight + (lineHeight * 4), "Seven prompt lines should expand the composer from the two-line baseline.");
            Assert.InRange(Math.Abs(sevenLineHeight - expectedSevenLineHeight), 0, tolerance);

            composer.Text = CreateMultilineText("line", maxLines + 1);
            composer.CaretIndex = composer.Text.Length;
            await WaitForLayoutAsync(4);

            Assert.InRange(Math.Abs(composer.Bounds.Height - sevenLineHeight), 0, tolerance);
            var scrollViewer = Assert.Single(composer.GetVisualDescendants().OfType<ScrollViewer>());
            Assert.True(scrollViewer.Extent.Height > scrollViewer.Viewport.Height + tolerance, "Eight prompt lines should overflow the capped TextBox viewport so the internal TextBox scrolls instead of growing.");
            Assert.True(scrollViewer.Viewport.Height <= expectedSevenLineHeight + tolerance, "The internal TextBox viewport should stay bounded by the seven-line cap.");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerMovesPrimaryActionsToRightRailWhenNarrow()
    {
        await _session.Dispatch(async () =>
        {
            const double tolerance = 1.5;
            var fakeSession = FakeSession.CreatePowerUser();
            fakeSession.SetCanCancelForTest(true);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 360,
                Height = 700,
                Content = control,
            };

            window.Show();
            await WaitForLayoutAsync(4);

            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var cancelButton = control.FindControl<Button>("CancelButton");
            var submitButton = control.FindControl<Button>("SubmitButton");

            Assert.NotNull(composer);
            Assert.NotNull(cancelButton);
            Assert.NotNull(submitButton);
            Assert.Equal("Submit prompt", AutomationProperties.GetName(submitButton!));
            Assert.Equal("Stop current run", AutomationProperties.GetName(cancelButton!));
            Assert.Single(window.GetVisualDescendants().OfType<Button>().Where(button => button.Name == "SubmitButton"));
            Assert.Single(window.GetVisualDescendants().OfType<Button>().Where(button => button.Name == "CancelButton"));

            var composerBounds = GetBoundsRelativeTo(composer!, control);
            var submitBounds = GetBoundsRelativeTo(submitButton!, control);
            var cancelBounds = GetBoundsRelativeTo(cancelButton!, control);
            var railGap = ReadResource<double>(control, "AgentSessionViewComposerPrimaryRailGap");
            var primaryActionWidth = ReadResource<double>(control, "AgentSessionViewComposerPrimaryActionMinWidth");
            var promptPadding = ReadResource<Thickness>(control, "AgentSessionViewComposerTextBoxPadding");
            var expectedTwoLineHeight = ReadResource<double>(control, "AgentSessionViewComposerTextBoxLineHeight")
                * ReadResource<int>(control, "AgentSessionViewComposerTextBoxMinLines")
                + promptPadding.Top
                + promptPadding.Bottom
                + composer!.BorderThickness.Top
                + composer.BorderThickness.Bottom;
            var railHeight = submitBounds.Height + railGap + cancelBounds.Height;
            Assert.True(submitBounds.Left >= composerBounds.Right - tolerance, "Compact Send should sit to the right of the prompt.");
            Assert.True(cancelBounds.Left >= composerBounds.Right - tolerance, "Compact Stop should sit to the right of the prompt.");
            Assert.InRange(Math.Abs(submitBounds.Left - cancelBounds.Left), 0, tolerance);
            Assert.InRange(Math.Abs(submitBounds.Width - cancelBounds.Width), 0, tolerance);
            Assert.InRange(Math.Abs(submitBounds.Right - cancelBounds.Right), 0, tolerance);
            Assert.InRange(Math.Abs(submitBounds.Width - primaryActionWidth), 0, tolerance);
            Assert.InRange(Math.Abs(cancelBounds.Width - primaryActionWidth), 0, tolerance);
            Assert.True(submitBounds.Top < cancelBounds.Top, "Compact rail should place Send above Stop.");
            Assert.InRange(Math.Abs(cancelBounds.Top - submitBounds.Bottom - railGap), 0, tolerance);
            Assert.True(railHeight <= expectedTwoLineHeight + tolerance, "Compact Stop/Send rail should fit within the two-line prompt height.");
            Assert.InRange(Math.Abs(composerBounds.Height - expectedTwoLineHeight), 0, tolerance);
            Assert.InRange(Math.Abs(cancelBounds.Bottom - composerBounds.Bottom), 0, tolerance);

            composer.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            await WaitUntilAsync(() => submitButton.IsFocused, TimeSpan.FromSeconds(2));
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            await WaitUntilAsync(() => cancelButton.IsFocused, TimeSpan.FromSeconds(2));
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            await WaitUntilAsync(() => control.FindControl<Button>("AttachButton")!.IsFocused, TimeSpan.FromSeconds(2));
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            await WaitUntilAsync(() => control.FindControl<ComboBox>("AgentPicker")!.IsFocused, TimeSpan.FromSeconds(2));
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            await WaitUntilAsync(() => control.FindControl<Button>("RunTargetButton")!.IsFocused, TimeSpan.FromSeconds(2));

            window.Close();
            await fakeSession.DisposeAsync();

            var disabledSession = FakeSession.CreatePowerUser();
            var disabledControl = new AgentSessionView
            {
                Session = disabledSession,
            };
            var disabledWindow = new Window
            {
                Width = 360,
                Height = 700,
                Content = disabledControl,
            };

            disabledWindow.Show();
            await WaitForLayoutAsync(4);

            var disabledComposer = disabledControl.FindControl<TextBox>("ComposerTextBox");
            var disabledCancelButton = disabledControl.FindControl<Button>("CancelButton");
            var disabledSubmitButton = disabledControl.FindControl<Button>("SubmitButton");
            Assert.NotNull(disabledComposer);
            Assert.NotNull(disabledCancelButton);
            Assert.NotNull(disabledSubmitButton);
            Assert.False(disabledCancelButton!.IsEnabled);
            Assert.True(disabledSubmitButton!.IsVisible);
            Assert.True(disabledCancelButton.IsVisible);
            var disabledComposerBounds = GetBoundsRelativeTo(disabledComposer!, disabledControl);
            var disabledSubmitBounds = GetBoundsRelativeTo(disabledSubmitButton, disabledControl);
            var disabledCancelBounds = GetBoundsRelativeTo(disabledCancelButton, disabledControl);
            var disabledRailGap = ReadResource<double>(disabledControl, "AgentSessionViewComposerPrimaryRailGap");
            var disabledPrimaryActionWidth = ReadResource<double>(disabledControl, "AgentSessionViewComposerPrimaryActionMinWidth");
            var disabledPromptPadding = ReadResource<Thickness>(disabledControl, "AgentSessionViewComposerTextBoxPadding");
            var disabledRailHeight = disabledSubmitBounds.Height + disabledRailGap + disabledCancelBounds.Height;
            var disabledExpectedTwoLineHeight = ReadResource<double>(disabledControl, "AgentSessionViewComposerTextBoxLineHeight")
                * ReadResource<int>(disabledControl, "AgentSessionViewComposerTextBoxMinLines")
                + disabledPromptPadding.Top
                + disabledPromptPadding.Bottom
                + disabledComposer!.BorderThickness.Top
                + disabledComposer.BorderThickness.Bottom;
            Assert.True(disabledSubmitBounds.Left >= disabledComposerBounds.Right - tolerance, "Compact disabled Send should sit to the right of the prompt.");
            Assert.True(disabledCancelBounds.Left >= disabledComposerBounds.Right - tolerance, "Compact disabled Stop should sit to the right of the prompt.");
            Assert.InRange(Math.Abs(disabledSubmitBounds.Left - disabledCancelBounds.Left), 0, tolerance);
            Assert.InRange(Math.Abs(disabledSubmitBounds.Width - disabledCancelBounds.Width), 0, tolerance);
            Assert.InRange(Math.Abs(disabledSubmitBounds.Right - disabledCancelBounds.Right), 0, tolerance);
            Assert.InRange(Math.Abs(disabledSubmitBounds.Width - disabledPrimaryActionWidth), 0, tolerance);
            Assert.InRange(Math.Abs(disabledCancelBounds.Width - disabledPrimaryActionWidth), 0, tolerance);
            Assert.True(disabledSubmitBounds.Top < disabledCancelBounds.Top, "Compact disabled rail should place Send above Stop.");
            Assert.True(disabledRailHeight <= disabledExpectedTwoLineHeight + tolerance, "Compact disabled Stop/Send rail should fit within the two-line prompt height.");
            Assert.InRange(Math.Abs(disabledComposerBounds.Height - disabledExpectedTwoLineHeight), 0, tolerance);
            Assert.InRange(Math.Abs(disabledCancelBounds.Bottom - disabledComposerBounds.Bottom), 0, tolerance);
            Assert.InRange(Math.Abs(disabledSubmitBounds.Width - submitBounds.Width), 0, tolerance);
            Assert.InRange(Math.Abs(disabledCancelBounds.Width - cancelBounds.Width), 0, tolerance);

            disabledWindow.Close();
            await disabledSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerCompactRailStaysBottomAlignedWhenPromptExpands()
    {
        await _session.Dispatch(async () =>
        {
            const double tolerance = 1.5;
            var fakeSession = FakeSession.CreatePowerUser();
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 360,
                Height = 700,
                Content = control,
            };

            window.Show();
            await WaitForLayoutAsync(4);

            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var cancelButton = control.FindControl<Button>("CancelButton");
            var submitButton = control.FindControl<Button>("SubmitButton");
            Assert.NotNull(composer);
            Assert.NotNull(cancelButton);
            Assert.NotNull(submitButton);
            var initialHeight = composer!.Bounds.Height;

            composer.Text = CreateMultilineText("expanded compact prompt", 10);
            composer.CaretIndex = composer.Text.Length;
            await WaitForLayoutAsync(4);

            var composerBounds = GetBoundsRelativeTo(composer, control);
            var submitBounds = GetBoundsRelativeTo(submitButton!, control);
            var cancelBounds = GetBoundsRelativeTo(cancelButton!, control);
            Assert.True(composerBounds.Height > initialHeight + 20, "Compact prompt should still expand for multiline input.");
            Assert.True(submitBounds.Left >= composerBounds.Right - tolerance);
            Assert.True(submitBounds.Top < cancelBounds.Top);
            Assert.InRange(Math.Abs(cancelBounds.Bottom - composerBounds.Bottom), 0, tolerance);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerPrimaryActionsReturnToLowerRowAfterResize()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            fakeSession.SetCanCancelForTest(true);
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

            window.Show();
            await WaitForLayoutAsync(4);

            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var cancelButton = control.FindControl<Button>("CancelButton");
            var submitButton = control.FindControl<Button>("SubmitButton");
            Assert.NotNull(composer);
            Assert.NotNull(cancelButton);
            Assert.NotNull(submitButton);

            window.Width = 360;
            await WaitForLayoutAsync(4);
            var compactComposerBounds = GetBoundsRelativeTo(composer!, control);
            var compactSubmitBounds = GetBoundsRelativeTo(submitButton!, control);
            Assert.True(compactSubmitBounds.Left >= compactComposerBounds.Right - 1.5);

            window.Width = 900;
            await WaitForLayoutAsync(4);
            var wideComposerBounds = GetBoundsRelativeTo(composer, control);
            var wideCancelBounds = GetBoundsRelativeTo(cancelButton!, control);
            var wideSubmitBounds = GetBoundsRelativeTo(submitButton!, control);
            Assert.True(wideCancelBounds.Top > wideComposerBounds.Bottom, "Stop should return to the lower action row after resizing wide.");
            Assert.True(wideSubmitBounds.Top > wideComposerBounds.Bottom, "Send should return to the lower action row after resizing wide.");
            Assert.True(wideCancelBounds.Left < wideSubmitBounds.Left);

            composer.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            await WaitUntilAsync(() => control.FindControl<Button>("AttachButton")!.IsFocused, TimeSpan.FromSeconds(2));
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            await WaitUntilAsync(() => control.FindControl<ComboBox>("AgentPicker")!.IsFocused, TimeSpan.FromSeconds(2));
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            await WaitUntilAsync(() => control.FindControl<Button>("RunTargetButton")!.IsFocused, TimeSpan.FromSeconds(2));
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            await WaitUntilAsync(() => cancelButton.IsFocused, TimeSpan.FromSeconds(2));
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            await WaitUntilAsync(() => submitButton.IsFocused, TimeSpan.FromSeconds(2));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerCompactSecondaryActionsKeepAgentAndRunTargetTogetherWhenTheyFit()
    {
        await _session.Dispatch(async () =>
        {
            const double tolerance = 1.5;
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

            window.Show();
            await WaitForLayoutAsync(4);

            var attachButton = control.FindControl<Button>("AttachButton");
            var agentPicker = control.FindControl<ComboBox>("AgentPicker");
            var runTargetButton = control.FindControl<Button>("RunTargetButton");
            var composerPromptLayout = control.FindControl<ComposerPromptLayoutPanel>("ComposerPromptLayout");
            Assert.NotNull(attachButton);
            Assert.NotNull(agentPicker);
            Assert.NotNull(runTargetButton);
            Assert.NotNull(composerPromptLayout);
            Assert.True(attachButton!.IsVisible);
            Assert.True(agentPicker!.IsVisible);
            Assert.True(runTargetButton!.IsVisible);

            var actionGap = ReadResource<double>(control, "AgentSessionViewComposerActionGap");
            var selectorWidth = agentPicker.Bounds.Width + actionGap + runTargetButton.Bounds.Width;
            var sharedRowLayoutWidth = attachButton.Bounds.Width + actionGap + selectorWidth + 8;
            window.Width = Math.Ceiling(window.Bounds.Width - composerPromptLayout!.Bounds.Width + sharedRowLayoutWidth);
            await WaitForLayoutAsync(4);

            var attachBounds = GetBoundsRelativeTo(attachButton, control);
            var agentBounds = GetBoundsRelativeTo(agentPicker, control);
            var runTargetBounds = GetBoundsRelativeTo(runTargetButton, control);
            var layoutBounds = GetBoundsRelativeTo(composerPromptLayout, control);

            Assert.InRange(Math.Abs((attachBounds.Top + attachBounds.Height / 2) - (agentBounds.Top + agentBounds.Height / 2)), 0, tolerance);
            Assert.True(attachBounds.Right + actionGap <= agentBounds.Left + tolerance, "Compact Attach should occupy the left column while the selector group starts in the right column.");
            Assert.InRange(Math.Abs((agentBounds.Top + agentBounds.Height / 2) - (runTargetBounds.Top + runTargetBounds.Height / 2)), 0, tolerance);
            AssertComposerSelectorTextBaselinesAligned(agentPicker, runTargetButton, control, 1.0);
            Assert.True(agentBounds.Right <= runTargetBounds.Left + tolerance, "Primary agent and run target should stay on one compact row while they fit together.");
            Assert.InRange(Math.Abs(runTargetBounds.Right - layoutBounds.Right), 0, tolerance);
            Assert.True(new[] { attachBounds.Bottom, agentBounds.Bottom, runTargetBounds.Bottom }.Max() <= layoutBounds.Bottom + tolerance, "Compact secondary-row measure should contain every arranged control.");
            AssertHorizontallyContainedInControl(attachBounds, control, "Compact Attach button");
            AssertHorizontallyContainedInControl(agentBounds, control, "Compact agent selector");
            AssertHorizontallyContainedInControl(runTargetBounds, control, "Compact run-target selector");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerCompactSecondaryActionsKeepAttachWithAgentWhenSelectorsWrap()
    {
        await _session.Dispatch(async () =>
        {
            const double tolerance = 1.5;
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

            window.Show();
            await WaitForLayoutAsync(4);

            var attachButton = control.FindControl<Button>("AttachButton");
            var agentPicker = control.FindControl<ComboBox>("AgentPicker");
            var runTargetButton = control.FindControl<Button>("RunTargetButton");
            var composerPromptLayout = control.FindControl<ComposerPromptLayoutPanel>("ComposerPromptLayout");
            Assert.NotNull(attachButton);
            Assert.NotNull(agentPicker);
            Assert.NotNull(runTargetButton);
            Assert.NotNull(composerPromptLayout);

            var actionGap = ReadResource<double>(control, "AgentSessionViewComposerActionGap");
            var rightColumnWidth = Math.Max(agentPicker!.Bounds.Width, runTargetButton!.Bounds.Width) + 8;
            var wrappedSelectorLayoutWidth = attachButton!.Bounds.Width + actionGap + rightColumnWidth;
            window.Width = Math.Ceiling(window.Bounds.Width - composerPromptLayout!.Bounds.Width + wrappedSelectorLayoutWidth);
            await WaitForLayoutAsync(4);

            var attachBounds = GetBoundsRelativeTo(attachButton, control);
            var agentBounds = GetBoundsRelativeTo(agentPicker, control);
            var runTargetBounds = GetBoundsRelativeTo(runTargetButton, control);
            var layoutBounds = GetBoundsRelativeTo(composerPromptLayout, control);

            Assert.InRange(Math.Abs((attachBounds.Top + attachBounds.Height / 2) - (agentBounds.Top + agentBounds.Height / 2)), 0, tolerance);
            Assert.True(attachBounds.Right + actionGap <= agentBounds.Left + tolerance, "Attach should stay in the left column on the Agent row when the selector group wraps.");
            Assert.True(agentBounds.Bottom <= runTargetBounds.Top + tolerance, "Agent and run target should stack vertically when they do not fit in the right column.");
            Assert.InRange(Math.Abs(agentBounds.Right - runTargetBounds.Right), 0, tolerance);
            Assert.InRange(Math.Abs(agentBounds.Right - layoutBounds.Right), 0, tolerance);
            Assert.InRange(Math.Abs(runTargetBounds.Right - layoutBounds.Right), 0, tolerance);
            Assert.True(new[] { attachBounds.Bottom, agentBounds.Bottom, runTargetBounds.Bottom }.Max() <= layoutBounds.Bottom + tolerance, "Compact two-column secondary-row measure should include the wrapped selector column.");
            AssertHorizontallyContainedInControl(attachBounds, control, "Wrapped compact Attach button");
            AssertHorizontallyContainedInControl(agentBounds, control, "Wrapped compact agent selector");
            AssertHorizontallyContainedInControl(runTargetBounds, control, "Wrapped compact run-target selector");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerCompactSecondaryActionsPreserveOrderWhenAttachAndAgentCannotFit()
    {
        await _session.Dispatch(async () =>
        {
            const double tolerance = 1.5;
            var fakeSession = FakeSession.CreatePowerUser();
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 150,
                Height = 700,
                Content = control,
            };

            window.Show();
            await WaitForLayoutAsync(4);

            var attachButton = control.FindControl<Button>("AttachButton");
            var agentPicker = control.FindControl<ComboBox>("AgentPicker");
            var runTargetButton = control.FindControl<Button>("RunTargetButton");
            var composerPromptLayout = control.FindControl<ComposerPromptLayoutPanel>("ComposerPromptLayout");
            Assert.NotNull(attachButton);
            Assert.NotNull(agentPicker);
            Assert.NotNull(runTargetButton);
            Assert.NotNull(composerPromptLayout);

            var attachBounds = GetBoundsRelativeTo(attachButton!, control);
            var agentBounds = GetBoundsRelativeTo(agentPicker!, control);
            var runTargetBounds = GetBoundsRelativeTo(runTargetButton!, control);
            var layoutBounds = GetBoundsRelativeTo(composerPromptLayout!, control);

            Assert.InRange(Math.Abs((attachBounds.Top + attachBounds.Height / 2) - (agentBounds.Top + agentBounds.Height / 2)), 0, tolerance);
            Assert.True(attachBounds.Right <= agentBounds.Left + tolerance, "Attach should remain in the left column on the Agent row without using a separate row.");
            Assert.True(agentBounds.Bottom <= runTargetBounds.Top + tolerance, "Agent and run target should split into ordered right-aligned rows once they no longer fit together.");
            Assert.InRange(Math.Abs(agentBounds.Right - runTargetBounds.Right), 0, tolerance);
            Assert.InRange(Math.Abs(agentBounds.Right - layoutBounds.Right), 0, tolerance);
            Assert.InRange(Math.Abs(runTargetBounds.Right - layoutBounds.Right), 0, tolerance);
            Assert.True(new[] { attachBounds.Bottom, agentBounds.Bottom, runTargetBounds.Bottom }.Max() <= layoutBounds.Bottom + tolerance, "Compact wrapped secondary-row measure should contain every arranged control.");

            AssertHorizontallyContainedInControl(attachBounds, control, "Fallback compact Attach button");
            AssertHorizontallyContainedInControl(agentBounds, control, "Fallback compact agent selector");
            AssertHorizontallyContainedInControl(runTargetBounds, control, "Fallback compact run-target selector");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerPromptHiddenActionsWrapWithoutOverlapWhenNarrow()
    {
        await _session.Dispatch(async () =>
        {
            const double tolerance = 1.5;
            var fakeSession = FakeSession.CreatePowerUser();
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window
            {
                Width = 300,
                Height = 700,
                Content = control,
            };

            window.Show();
            await WaitForLayoutAsync(4);
            fakeSession.ReplacePendingQuestion("question-narrow");
            await WaitForLayoutAsync(4);

            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var agentPicker = control.FindControl<ComboBox>("AgentPicker");
            var runTargetButton = control.FindControl<Button>("RunTargetButton");
            var cancelButton = control.FindControl<Button>("CancelButton");
            Assert.NotNull(composer);
            Assert.NotNull(agentPicker);
            Assert.NotNull(runTargetButton);
            Assert.NotNull(cancelButton);
            Assert.False(composer!.IsVisible);
            Assert.True(agentPicker!.IsVisible);
            Assert.True(runTargetButton!.IsVisible);
            Assert.True(cancelButton!.IsVisible);

            var agentBounds = GetBoundsRelativeTo(agentPicker, control);
            var runTargetBounds = GetBoundsRelativeTo(runTargetButton, control);
            var cancelBounds = GetBoundsRelativeTo(cancelButton, control);

            Assert.True(agentBounds.Right <= runTargetBounds.Left + tolerance || agentBounds.Bottom <= runTargetBounds.Top + tolerance, "Prompt-hidden agent and run-target controls should not overlap.");
            Assert.True(runTargetBounds.Right <= cancelBounds.Left + tolerance || runTargetBounds.Bottom <= cancelBounds.Top + tolerance, "Prompt-hidden run-target and Stop controls should not overlap.");
            AssertHorizontallyContainedInControl(agentBounds, control, "Prompt-hidden agent selector");
            AssertHorizontallyContainedInControl(runTargetBounds, control, "Prompt-hidden run-target selector");
            AssertHorizontallyContainedInControl(cancelBounds, control, "Prompt-hidden Stop button");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerCompactPrimaryActionClicksKeepExistingSemantics()
    {
        await _session.Dispatch(async () =>
        {
            var submitSession = FakeSession.CreatePowerUser();
            var submitControl = new AgentSessionView { Session = submitSession };
            var submitWindow = new Window { Width = 360, Height = 700, Content = submitControl };
            submitWindow.Show();
            await WaitForLayoutAsync(4);

            var composer = submitControl.FindControl<TextBox>("ComposerTextBox");
            var submitButton = submitControl.FindControl<Button>("SubmitButton");
            composer!.Text = "compact send";
            composer.CaretIndex = composer.Text.Length;
            submitButton!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => submitSession.SubmitAsyncCallCount == 1, TimeSpan.FromSeconds(2));
            Assert.Equal("compact send", submitSession.LastSubmittedText);
            submitWindow.Close();

            var cancelSession = FakeSession.CreateRichWithActiveTool();
            var cancelControl = new AgentSessionView { Session = cancelSession };
            var cancelWindow = new Window { Width = 360, Height = 700, Content = cancelControl };
            cancelWindow.Show();
            await WaitForLayoutAsync(4);

            var cancelButton = cancelControl.FindControl<Button>("CancelButton");
            cancelButton!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => cancelSession.CancelAsyncCallCount == 1, TimeSpan.FromSeconds(2));

            cancelWindow.Close();
            await submitSession.DisposeAsync();
            await cancelSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerShowsAgentSelectorBeforeRunTargetSelector()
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

            window.Show();
            await WaitForLayoutAsync(4);

            var agentPicker = control.FindControl<ComboBox>("AgentPicker");
            var runTargetButton = control.FindControl<Button>("RunTargetButton");

            Assert.NotNull(agentPicker);
            Assert.NotNull(runTargetButton);
            Assert.True(agentPicker!.IsVisible);
            Assert.True(runTargetButton!.IsVisible);
            Assert.Equal(2, ((IEnumerable<object>)agentPicker.ItemsSource!).Count());
            Assert.Equal("build", Assert.IsType<TurnInlayAgentOption>(agentPicker.SelectedItem).Name);

            var planAgent = ((IEnumerable<object>)agentPicker.ItemsSource!)
                .Cast<TurnInlayAgentOption>()
                .Single(agent => agent.Name == "plan");
            agentPicker.SelectedItem = planAgent;
            await WaitForLayoutAsync(4);

            Assert.Null(fakeSession.LastSelectedAgent);
            Assert.Equal("plan", ReadProperty<string>(control.DataContext!, "DraftAgent"));
            var agentPoint = agentPicker.TranslatePoint(new Point(0, 0), control);
            var runTargetPoint = runTargetButton.TranslatePoint(new Point(0, 0), control);
            var cancelButton = control.FindControl<Button>("CancelButton");
            var submitButton = control.FindControl<Button>("SubmitButton");

            Assert.NotNull(cancelButton);
            Assert.NotNull(submitButton);

            var cancelPoint = cancelButton!.TranslatePoint(new Point(0, 0), control);
            var submitPoint = submitButton!.TranslatePoint(new Point(0, 0), control);
            Assert.NotNull(agentPoint);
            Assert.NotNull(runTargetPoint);
            Assert.NotNull(cancelPoint);
            Assert.NotNull(submitPoint);
            Assert.True(agentPoint!.Value.X < runTargetPoint!.Value.X);

            var agentCenterY = agentPoint.Value.Y + agentPicker.Bounds.Height / 2;
            var runTargetCenterY = runTargetPoint!.Value.Y + runTargetButton.Bounds.Height / 2;
            var cancelCenterY = cancelPoint!.Value.Y + cancelButton.Bounds.Height / 2;
            var submitCenterY = submitPoint!.Value.Y + submitButton.Bounds.Height / 2;
            var toolbarCenterY = (cancelCenterY + submitCenterY) / 2;

            Assert.InRange(Math.Abs(agentCenterY - toolbarCenterY), 0, 1);
            Assert.InRange(Math.Abs(runTargetCenterY - toolbarCenterY), 0, 1);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerCollapsesEmptyPrePromptSurfaceAbovePrompt()
    {
        await _session.Dispatch(async () =>
        {
            const double tolerance = 1.5;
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

            window.Show();
            await WaitForLayoutAsync(2);

            var inputSurface = control.FindControl<Border>("ComposerInputSurface");
            var composer = control.FindControl<TextBox>("ComposerTextBox");

            Assert.NotNull(inputSurface);
            Assert.NotNull(composer);
            Assert.True(composer!.IsVisible);

            var surfaceBounds = GetBoundsRelativeTo(inputSurface!, control);
            var composerBounds = GetBoundsRelativeTo(composer, control);
            var expectedPromptTop = inputSurface.BorderThickness.Top + inputSurface.Padding.Top;
            var actualPromptTop = composerBounds.Top - surfaceBounds.Top;

            Assert.InRange(Math.Abs(actualPromptTop - expectedPromptTop), 0, tolerance);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerVisibleSuggestionsOccupyPrePromptSpaceAbovePrompt()
    {
        await _session.Dispatch(async () =>
        {
            const double tolerance = 1.5;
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

            window.Show();
            await WaitForLayoutAsync(2);

            var inputSurface = control.FindControl<Border>("ComposerInputSurface");
            var suggestionCard = control.FindControl<Border>("ComposerSuggestionCard");
            var composer = control.FindControl<TextBox>("ComposerTextBox");

            Assert.NotNull(inputSurface);
            Assert.NotNull(suggestionCard);
            Assert.NotNull(composer);

            composer!.Text = "/";
            composer.CaretIndex = composer.Text.Length;
            await WaitUntilAsync(() => suggestionCard!.IsVisible, TimeSpan.FromSeconds(2));
            await WaitForLayoutAsync(2);

            var surfaceBounds = GetBoundsRelativeTo(inputSurface!, control);
            var suggestionBounds = GetBoundsRelativeTo(suggestionCard!, control);
            var composerBounds = GetBoundsRelativeTo(composer, control);
            var expectedContentTop = inputSurface.BorderThickness.Top + inputSurface.Padding.Top;
            var actualSuggestionTop = suggestionBounds.Top - surfaceBounds.Top;
            var actualComposerTop = composerBounds.Top - surfaceBounds.Top;

            Assert.InRange(Math.Abs(actualSuggestionTop - expectedContentTop), 0, tolerance);
            Assert.True(suggestionBounds.Bottom <= composerBounds.Top + tolerance, "Visible composer suggestions should stay above the prompt input.");
            Assert.InRange(Math.Abs(actualComposerTop - (expectedContentTop + suggestionBounds.Height + ReadResource<double>(control, "AgentSessionViewComposerInnerRowSpacing"))), 0, tolerance);
            Assert.True(actualComposerTop > expectedContentTop + suggestionBounds.Height - tolerance, "Visible composer suggestions should push the prompt input down.");

            composer.Text = string.Empty;
            composer.CaretIndex = 0;
            await WaitUntilAsync(() => !suggestionCard.IsVisible, TimeSpan.FromSeconds(2));
            await WaitForLayoutAsync(2);

            surfaceBounds = GetBoundsRelativeTo(inputSurface, control);
            composerBounds = GetBoundsRelativeTo(composer, control);
            actualComposerTop = composerBounds.Top - surfaceBounds.Top;
            Assert.InRange(Math.Abs(actualComposerTop - expectedContentTop), 0, tolerance);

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
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(composer);

            composer!.Text = "/review branch";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitForLayoutAsync(4);

            Assert.NotNull(fakeSession.LastCommandInvocation);
            Assert.Equal("review", fakeSession.LastCommandInvocation!.Name);
            Assert.Equal("branch", fakeSession.LastCommandInvocation.Arguments);
            Assert.Equal(string.Empty, composer.Text);

            composer.Text = "!dotnet test";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitForLayoutAsync(4);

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
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(composer);

            window.Show();
            await WaitForLayoutAsync(4);

            composer!.Text = "@AgentSessionView";
            composer.CaretIndex = composer.Text.Length;
            await WaitForLayoutAsync(4);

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
            Assert.StartsWith("@src/TurnInlay.Controls/AgentSessionView.axaml.cs", composer.Text, StringComparison.Ordinal);

            composer.Text = $"Ask @explore to inspect {composer.Text}";
            // Literal prose is not an identity selection. Capture the agent through the typed editor contract.
            control.SetDraft(control.GetDraft() with
            {
                Parts = control.GetDraft().Parts.Append(new TurnInlayPromptAgentMentionPart("explore", new("@explore", 4, 12))).ToArray(),
            });
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitForLayoutAsync(4);

            Assert.NotNull(fakeSession.LastPromptSubmission);
            Assert.Contains(fakeSession.LastPromptSubmission!.Parts, part => part is TurnInlayPromptAgentMentionPart agent && agent.AgentName == "explore");
            Assert.Contains(fakeSession.LastPromptSubmission.Parts, part => part is TurnInlayPromptFilePart file && file.Url == "file:///src/TurnInlay.Controls/AgentSessionView.axaml.cs");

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
                    new TurnInlayCommandOption("review", "Review changes", TurnInlayCommandSource.RuntimeCommand)
                    {
                        RunsAsSubtask = true,
                        Agent = "build",
                        Hints = ["$ARGUMENTS"],
                    },
                    new TurnInlayCommandOption("test", "Run tests", TurnInlayCommandSource.RuntimeCommand),
                ],
            };
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");

            window.Show();
            await WaitForLayoutAsync(4);
            composer!.Text = "/";
            composer.CaretIndex = composer.Text.Length;
            await WaitForLayoutAsync(4);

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
                RuntimeActions = [new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Compact, "Compact")],
            };
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");

            window.Show();
            await WaitForLayoutAsync(4);
            composer!.Text = "/sum";
            composer.CaretIndex = composer.Text.Length;
            await WaitForLayoutAsync(4);

            var suggestions = control.FindControl<ItemsControl>("ComposerSuggestionItems");
            var rows = ((IEnumerable<object>)suggestions!.ItemsSource!).ToArray();
            Assert.Single(rows);
            Assert.Equal("/compact", ReadStringProperty(rows[0], "Shortcut"));
            Assert.Equal("Session action", ReadStringProperty(rows[0], "KindText"));
            Assert.DoesNotContain(rows, row => ReadStringProperty(row, "KindText") == "ControlBuiltin");
            Assert.Contains("/summarize", ReadStringProperty(rows[0], "MetadataText"), StringComparison.OrdinalIgnoreCase);

            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitForLayoutAsync(4);

            Assert.Equal(TurnInlayRuntimeActionKind.Compact, fakeSession.LastRuntimeAction);
            Assert.Null(fakeSession.LastCommandInvocation);
            Assert.Equal(string.Empty, composer.Text);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FailedSuggestionActionCannotRestoreDraftAfterOwnerRetirement()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsRuntimeActions = true,
                RuntimeActions = [new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Compact, "Compact")],
            };
            fakeSession.RuntimeActionRelease = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            fakeSession.RuntimeActionException = new InvalidOperationException("held action failed");
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await WaitForLayoutAsync(4);
            control.SetDraftText("/compact");
            var transaction = InvokeNonPublicTaskHandlerAsync(control,
                "ExecuteSelectedRuntimeActionTransactionAsync", TurnInlayRuntimeActionKind.Compact);
            await WaitUntilAsync(() => fakeSession.RuntimeActionCallCount == 1, TimeSpan.FromSeconds(2));
            Assert.Equal(string.Empty, control.GetDraftText());

            var replacement = FakeSession.CreateRich();
            await control.ResetAsync();
            control.Session = replacement;
            await WaitForLayoutAsync(4);
            fakeSession.RuntimeActionRelease.SetResult(true);
            await Assert.ThrowsAsync<InvalidOperationException>(() => transaction);
            Assert.Equal(string.Empty, control.GetDraftText());

            window.Close();
            await control.ResetAsync();
            await replacement.DisposeAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerCompactClearsOnlyCommandTextAndPreservesAttachmentsAndNewerDraft()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsRuntimeActions = true,
                RuntimeActions = [new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Compact, "Compact")],
            };
            fakeSession.RuntimeActionRelease = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var attachments = control.FindControl<ItemsControl>("ComposerAttachmentItems");
            var suggestionCard = control.FindControl<Border>("ComposerSuggestionCard");

            window.Show();
            await WaitForLayoutAsync(4);
            composer!.Text = "/compact";
            composer.CaretIndex = composer.Text.Length;
            AddComposerAttachmentsForTest(control, [new TurnInlayPromptAttachment("file:///C:/repo/runtime-action.md", "text/markdown", "runtime-action.md")]);
            await WaitUntilAsync(() => suggestionCard!.IsVisible && attachments!.IsVisible, TimeSpan.FromSeconds(2));

            var transactionTask = InvokeNonPublicTaskHandlerAsync(
                control,
                "ExecuteSelectedRuntimeActionTransactionAsync",
                TurnInlayRuntimeActionKind.Compact);
            await WaitUntilAsync(() => fakeSession.RuntimeActionCallCount == 1, TimeSpan.FromSeconds(2));

            Assert.False(transactionTask.IsCompleted);
            Assert.Equal(string.Empty, composer.Text);
            Assert.Equal(string.Empty, control.GetDraftText());
            Assert.True(attachments!.IsVisible);
            Assert.Equal("runtime-action.md", ReadStringProperty(Assert.Single((IEnumerable<object>)attachments.ItemsSource!), "DisplayName"));
            Assert.False(suggestionCard!.IsVisible);

            composer.Text = "keep this newer draft";
            composer.CaretIndex = composer.Text.Length;
            AddComposerAttachmentsForTest(control, [new TurnInlayPromptAttachment("file:///C:/repo/newer-runtime-action.md", "text/markdown", "newer-runtime-action.md")]);

            fakeSession.RuntimeActionRelease.SetResult(true);
            await transactionTask.WaitAsync(TimeSpan.FromSeconds(2));

            Assert.Equal("keep this newer draft", composer.Text);
            Assert.Equal("keep this newer draft", control.GetDraftText());
            Assert.Equal(
                ["runtime-action.md", "newer-runtime-action.md"],
                ((IEnumerable<object>)attachments.ItemsSource!).Select(item => ReadStringProperty(item, "DisplayName")));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerDirectCompactSubmitClearsOnlyCommandTextBeforeCompletion()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsRuntimeActions = true,
                RuntimeActions = [new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Compact, "Compact")],
            };
            fakeSession.RuntimeActionRelease = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var attachments = control.FindControl<ItemsControl>("ComposerAttachmentItems");
            var suggestionCard = control.FindControl<Border>("ComposerSuggestionCard");

            window.Show();
            await WaitForLayoutAsync(4);
            composer!.Text = "/compact";
            composer.CaretIndex = composer.Text.Length;
            AddComposerAttachmentsForTest(control, [new TurnInlayPromptAttachment("file:///C:/repo/submitted.md", "text/markdown", "submitted.md")]);
            await WaitUntilAsync(() => suggestionCard!.IsVisible && attachments!.IsVisible, TimeSpan.FromSeconds(2));

            var transactionTask = InvokeNonPublicTaskHandlerAsync(control, "SubmitComposerDraftAsync");
            await WaitUntilAsync(() => fakeSession.RuntimeActionCallCount == 1, TimeSpan.FromSeconds(2));

            Assert.False(transactionTask.IsCompleted);
            Assert.Equal(string.Empty, composer.Text);
            Assert.True(attachments!.IsVisible);
            Assert.Equal("submitted.md", ReadStringProperty(Assert.Single((IEnumerable<object>)attachments.ItemsSource!), "DisplayName"));
            Assert.False(suggestionCard!.IsVisible);

            composer.Text = "next draft";
            composer.CaretIndex = composer.Text.Length;
            AddComposerAttachmentsForTest(control, [new TurnInlayPromptAttachment("file:///C:/repo/next.md", "text/markdown", "next.md")]);
            fakeSession.RuntimeActionRelease.SetResult(true);
            await transactionTask.WaitAsync(TimeSpan.FromSeconds(2));

            Assert.Equal("next draft", composer.Text);
            Assert.Equal(
                ["submitted.md", "next.md"],
                ((IEnumerable<object>)attachments.ItemsSource!).Select(item => ReadStringProperty(item, "DisplayName")));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerAppliesRuntimeActionSuggestionsThroughTabAndClick()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsRuntimeActions = true,
                RuntimeActions = [new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Compact, "Compact")],
            };
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var suggestions = control.FindControl<ItemsControl>("ComposerSuggestionItems")!;
            var attachments = control.FindControl<ItemsControl>("ComposerAttachmentItems")!;

            window.Show();
            await WaitForLayoutAsync(4);
            composer!.Text = "/compac";
            composer.CaretIndex = composer.Text.Length;
            AddComposerAttachmentsForTest(control, [new TurnInlayPromptAttachment("file:///C:/repo/tab.md", "text/markdown", "tab.md")]);
            await WaitUntilAsync(() => ((IEnumerable<object>)suggestions!.ItemsSource!).Count() == 1, TimeSpan.FromSeconds(2));

            var tab = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Tab };
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, tab);
            await WaitUntilAsync(() => fakeSession.RuntimeActionCallCount == 1, TimeSpan.FromSeconds(2));

            Assert.True(tab.Handled);
            Assert.Equal(string.Empty, composer.Text);
            Assert.Equal("tab.md", ReadStringProperty(Assert.Single((IEnumerable<object>)attachments.ItemsSource!), "DisplayName"));

            composer.Text = "/summarize";
            composer.CaretIndex = composer.Text.Length;
            await WaitUntilAsync(() => ((IEnumerable<object>)suggestions.ItemsSource!).Count() == 1, TimeSpan.FromSeconds(2));
            var aliasSuggestion = Assert.Single((IEnumerable<object>)suggestions.ItemsSource!);
            InvokeNonPublicHandler(
                control,
                "OnComposerSuggestionClick",
                new Button { CommandParameter = aliasSuggestion },
                new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => fakeSession.RuntimeActionCallCount == 2, TimeSpan.FromSeconds(2));

            Assert.Equal(TurnInlayRuntimeActionKind.Compact, fakeSession.LastRuntimeAction);
            Assert.Equal(string.Empty, composer.Text);
            Assert.Equal("tab.md", ReadStringProperty(Assert.Single((IEnumerable<object>)attachments.ItemsSource!), "DisplayName"));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerDelayedNonCompactRuntimeActionKeepsFullDraftConsumptionSemantics()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsRuntimeActions = true,
                RuntimeActions = [new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Unshare, "Unshare")],
            };
            fakeSession.RuntimeActionRelease = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox")!;
            var attachments = control.FindControl<ItemsControl>("ComposerAttachmentItems")!;

            window.Show();
            composer.Text = "/unshare";
            AddComposerAttachmentsForTest(control, [new TurnInlayPromptAttachment("file:///C:/repo/unshare.md", "text/markdown", "unshare.md")]);
            var transaction = InvokeNonPublicTaskHandlerAsync(
                control,
                "ExecuteSelectedRuntimeActionTransactionAsync",
                TurnInlayRuntimeActionKind.Unshare);
            await WaitUntilAsync(() => fakeSession.RuntimeActionCallCount == 1, TimeSpan.FromSeconds(2));

            Assert.False(transaction.IsCompleted);
            Assert.Equal(string.Empty, composer.Text);
            Assert.False(attachments.IsVisible);

            fakeSession.RuntimeActionRelease.SetResult(true);
            await transaction.WaitAsync(TimeSpan.FromSeconds(2));
            Assert.Equal(string.Empty, composer.Text);
            Assert.False(attachments.IsVisible);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerCompactPreStartFailureRestoresOnlyOwnedTextAndKeepsAttachments()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsRuntimeActions = true,
                RuntimeActions = [new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Compact, "Compact")],
            };
            fakeSession.RuntimeActionException = new InvalidOperationException("action failed");
            fakeSession.RuntimeActionRelease = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var attachments = control.FindControl<ItemsControl>("ComposerAttachmentItems");
            var errors = new List<string>();
            control.ErrorRaised += (_, args) => errors.Add(args.Message);

            window.Show();
            await WaitForLayoutAsync(4);
            composer!.Text = "/compact";
            composer.CaretIndex = composer.Text.Length;
            AddComposerAttachmentsForTest(control, [new TurnInlayPromptAttachment("file:///C:/repo/runtime-action.md", "text/markdown", "runtime-action.md")]);

            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => fakeSession.RuntimeActionCallCount == 1, TimeSpan.FromSeconds(2));

            Assert.Equal(TurnInlayRuntimeActionKind.Compact, fakeSession.LastRuntimeAction);
            Assert.Equal(string.Empty, composer.Text);
            Assert.True(attachments!.IsVisible);

            fakeSession.RuntimeActionRelease.SetResult(true);
            await WaitUntilAsync(() => errors.Count == 1, TimeSpan.FromSeconds(2));

            Assert.Equal("/compact", composer.Text);
            Assert.Equal("/compact", control.GetDraftText());
            Assert.True(attachments.IsVisible);
            Assert.Equal("runtime-action.md", ReadStringProperty(Assert.Single((IEnumerable<object>)attachments.ItemsSource!), "DisplayName"));

            errors.Clear();
            fakeSession.RuntimeActionRelease = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            InvokeNonPublicHandler(control, "OnSubmitClick", control.FindControl<Button>("SubmitButton"), new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => fakeSession.RuntimeActionCallCount == 2, TimeSpan.FromSeconds(2));

            Assert.Equal(string.Empty, composer.Text);
            Assert.True(attachments.IsVisible);

            composer.Text = "newer draft";
            composer.CaretIndex = composer.Text.Length;
            AddComposerAttachmentsForTest(control, [new TurnInlayPromptAttachment("file:///C:/repo/newer.md", "text/markdown", "newer.md")]);
            fakeSession.RuntimeActionRelease.SetResult(true);
            await WaitUntilAsync(() => errors.Count == 1, TimeSpan.FromSeconds(2));

            Assert.Equal("newer draft", composer.Text);
            Assert.Equal(
                ["runtime-action.md", "newer.md"],
                ((IEnumerable<object>)attachments.ItemsSource!).Select(item => ReadStringProperty(item, "DisplayName")));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FirstPromptSubmissionAwaitsAutomaticStartupAndSubmitsOnce()
    {
        await _session.Dispatch(async () =>
        {
            using var workspace = TemporaryDirectory.Create();
            var fakeSession = FakeSession.CreateRuntimeReadyNoActiveSession();
            var startupEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var startupRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var startupCount = 0;
            var control = new AgentSessionView
            {
                WorkspacePath = workspace.Path,
            };
            SetNonPublicField(
                control,
                "_startBuiltInSessionAsync",
                new Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions, CancellationToken, Task<ITurnInlaySession>>(async (_, _, _, _) =>
                {
                    Interlocked.Increment(ref startupCount);
                    startupEntered.SetResult();
                    await startupRelease.Task.ConfigureAwait(false);
                    return fakeSession;
                }));
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await startupEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));

            var submitTask = control.SubmitPromptAsync("first prompt");
            await Task.Delay(100);
            Assert.False(submitTask.IsCompleted);
            Assert.Equal(0, fakeSession.SubmitAsyncCallCount);

            startupRelease.SetResult();
            await submitTask.WaitAsync(TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => fakeSession.SubmitAsyncCallCount == 1, TimeSpan.FromSeconds(2));

            Assert.Equal(1, startupCount);
            Assert.Equal("first prompt", fakeSession.LastSubmittedText);

            window.Close();
            await control.ResetAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FirstComposerSubmitPreservesNewerDraftTypedWhileAutomaticStartupIsPending()
    {
        await _session.Dispatch(async () =>
        {
            using var workspace = TemporaryDirectory.Create();
            var fakeSession = FakeSession.CreateRuntimeReadyNoActiveSession();
            var startupEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var startupRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var control = new AgentSessionView
            {
                WorkspacePath = workspace.Path,
            };
            SetNonPublicField(
                control,
                "_startBuiltInSessionAsync",
                new Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions, CancellationToken, Task<ITurnInlaySession>>(async (_, _, _, _) =>
                {
                    startupEntered.SetResult();
                    await startupRelease.Task.ConfigureAwait(false);
                    return fakeSession;
                }));
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var attachments = control.FindControl<ItemsControl>("ComposerAttachmentItems")!;

            window.Show();
            await startupEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));
            composer!.Text = "send this";
            composer.CaretIndex = composer.Text.Length;

            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitForLayoutAsync(4);
            composer.Text = "keep this newer draft";
            composer.CaretIndex = composer.Text.Length;

            startupRelease.SetResult();
            await WaitUntilAsync(() => fakeSession.SubmitAsyncCallCount == 1, TimeSpan.FromSeconds(2));

            Assert.Equal("send this", fakeSession.LastSubmittedText);
            Assert.Equal("keep this newer draft", composer.Text);
            Assert.Equal("keep this newer draft", control.GetDraftText());

            window.Close();
            await control.ResetAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerExecutesNewAsControlOwnedBuiltinCommand()
    {
        await _session.Dispatch(async () =>
        {
            var firstSession = FakeSession.CreatePowerUser();
            var startConfigurations = new List<TurnInlayRuntimeConfiguration>();
            using var workspace = TemporaryDirectory.Create();
            using var storage = TemporaryDirectory.Create();
            var control = new AgentSessionView
            {
                StartupMode = AgentSessionViewStartupMode.HostManaged,
                RuntimeConfiguration = new TurnInlayRuntimeConfiguration
                {
                    WorkspacePath = workspace.Path,
                    ExistingSessionId = "ses-existing",
                },
                StorageRoot = storage.Path,
                PersistenceOptions = new TurnInlayPersistenceOptions
                {
                    Enabled = true,
                    AutosaveEnabled = true,
                    MaxAutosaveSnapshots = 3,
                },
            };
            SetNonPublicField(
                control,
                "_startBuiltInSessionAsync",
                new Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions, CancellationToken, Task<ITurnInlaySession>>((configuration, _, _, _) =>
                {
                    startConfigurations.Add(configuration);
                    return Task.FromResult<ITurnInlaySession>(firstSession);
                }));
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var attachments = control.FindControl<ItemsControl>("ComposerAttachmentItems");
            var suggestions = control.FindControl<ItemsControl>("ComposerSuggestionItems");

            window.Show();
            await control.StartAsync();
            await WaitForLayoutAsync(4);
            composer!.Text = "/";
            composer.CaretIndex = composer.Text.Length;
            AddComposerAttachmentsForTest(control, [new TurnInlayPromptAttachment($"file:///{workspace.Path}/README.md", "text/markdown", "README.md")]);
            await WaitForLayoutAsync(4);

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
            await WaitForLayoutAsync(4);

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
    public async Task ComposerExecutesNewForAutomaticControlOwnedSessionWithoutPublicRuntimeConfiguration()
    {
        await _session.Dispatch(async () =>
        {
            using var workspace = TemporaryDirectory.Create();
            var fakeSession = FakeSession.CreatePowerUser();
            var control = new AgentSessionView
            {
                WorkspacePath = workspace.Path,
            };
            SetNonPublicField(
                control,
                "_startBuiltInSessionAsync",
                new Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions, CancellationToken, Task<ITurnInlaySession>>((_, _, _, _) => Task.FromResult<ITurnInlaySession>(fakeSession)));
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");

            window.Show();
            await WaitUntilAsync(() => ReadNonPublicField<ITurnInlaySession?>(control, "_activeSession") is not null, TimeSpan.FromSeconds(2));
            Assert.Null(control.RuntimeConfiguration);

            var draftTarget = new TurnInlayModelSelection("fixture", "uncommitted", null);
            var draftViewModel = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
            draftViewModel.SelectDraftModel(draftTarget);
            composer!.Text = "/new";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => fakeSession.StartNewConversationAsyncCallCount == 1, TimeSpan.FromSeconds(2));

            Assert.Null(control.RuntimeConfiguration);
            Assert.Equal(string.Empty, composer.Text);
            fakeSession.SetStateForTest(TurnInlaySessionState.Ready, "echo", TurnInlaySessionChangeKind.Capabilities);
            await WaitForLayoutAsync(2);
            Assert.Equal(draftTarget, draftViewModel.DraftModel);
            Assert.Null(fakeSession.LastSelectedModel);

            window.Close();
            await control.ResetAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerNewClearsApprovalManagerHistoryForControlOwnedSession()
    {
        await _session.Dispatch(async () =>
        {
            using var workspace = TemporaryDirectory.Create();
            var records = new[]
            {
                CreateApprovalHistoryRecord("approval-old-always", TurnInlayApprovalRecordStatus.AlwaysAllowed, DateTimeOffset.UtcNow.AddMinutes(-2)),
                CreateApprovalHistoryRecord("approval-old-once", TurnInlayApprovalRecordStatus.AllowedOnce, DateTimeOffset.UtcNow.AddMinutes(-1)),
            };
            var fakeSession = FakeSession.CreatePowerUser();
            fakeSession.SetApprovalHistoryForTest(records);
            var control = new AgentSessionView
            {
                WorkspacePath = workspace.Path,
            };
            SetNonPublicField(
                control,
                "_startBuiltInSessionAsync",
                new Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions, CancellationToken, Task<ITurnInlaySession>>((_, _, _, _) => Task.FromResult<ITurnInlaySession>(fakeSession)));
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");

            window.Show();
            await WaitUntilAsync(() => ReadNonPublicField<ITurnInlaySession?>(control, "_activeSession") is not null, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(
                () => ReadStringProperty(control.DataContext!, "ApprovalManageMenuText") == "Manage approvals (2)",
                TimeSpan.FromSeconds(2));

            await OpenSessionMenuAsync(control);
            control.FindControl<Button>("ManageApprovalsButton")!
                .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(2);
            Assert.True(control.FindControl<Grid>("ApprovalsManagerOverlay")!.IsVisible);
            Assert.Equal(2, ReadProperty<IEnumerable<object>>(control.DataContext!, "ApprovalReviewItems").Count());

            composer!.Text = "/new";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => fakeSession.StartNewConversationAsyncCallCount == 1, TimeSpan.FromSeconds(2));

            await WaitUntilAsync(
                () => !ReadProperty<IEnumerable<object>>(control.DataContext!, "ApprovalReviewItems").Any()
                    && ReadStringProperty(control.DataContext!, "ApprovalManageMenuText") == "Manage approvals (0)",
                TimeSpan.FromSeconds(2));
            Assert.False(control.FindControl<Grid>("ApprovalsManagerOverlay")!.IsVisible);

            window.Close();
            await control.ResetAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerNewIgnoresDelayedApprovalHistoryLoadFromPreviousConversation()
    {
        await _session.Dispatch(async () =>
        {
            using var workspace = TemporaryDirectory.Create();
            var records = new[]
            {
                CreateApprovalHistoryRecord("approval-delayed-old", TurnInlayApprovalRecordStatus.AlwaysAllowed, DateTimeOffset.UtcNow.AddMinutes(-1)),
            };
            var fakeSession = FakeSession.CreatePowerUser();
            fakeSession.SetApprovalHistoryForTest(records);
            fakeSession.LoadApprovalHistoryStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            fakeSession.LoadApprovalHistoryRelease = new TaskCompletionSource<IReadOnlyList<TurnInlayApprovalHistoryRecord>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var control = new AgentSessionView
            {
                WorkspacePath = workspace.Path,
            };
            SetNonPublicField(
                control,
                "_startBuiltInSessionAsync",
                new Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions, CancellationToken, Task<ITurnInlaySession>>((_, _, _, _) => Task.FromResult<ITurnInlaySession>(fakeSession)));
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");

            window.Show();
            await WaitUntilAsync(() => ReadNonPublicField<ITurnInlaySession?>(control, "_activeSession") is not null, TimeSpan.FromSeconds(2));
            await fakeSession.LoadApprovalHistoryStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
            Assert.Empty(ReadProperty<IEnumerable<object>>(control.DataContext!, "ApprovalReviewItems"));

            composer!.Text = "/new";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => fakeSession.StartNewConversationAsyncCallCount == 1, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(
                () => !ReadProperty<IEnumerable<object>>(control.DataContext!, "ApprovalReviewItems").Any()
                    && ReadStringProperty(control.DataContext!, "ApprovalManageMenuText") == "Manage approvals (0)",
                TimeSpan.FromSeconds(2));

            fakeSession.LoadApprovalHistoryRelease.SetResult(records);
            await WaitForLayoutAsync(4);

            Assert.Empty(ReadProperty<IEnumerable<object>>(control.DataContext!, "ApprovalReviewItems"));
            Assert.Equal("Manage approvals (0)", ReadStringProperty(control.DataContext!, "ApprovalManageMenuText"));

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
                    new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Compact, "Compact"),
                    new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Redo, "Redo") { DisabledReason = "Nothing to redo" },
                ],
                AvailableCommands =
                [
                    new TurnInlayCommandOption("disabled", "Disabled command", TurnInlayCommandSource.RuntimeCommand) { DisabledReason = "Policy" },
                ],
            };
            var control = new AgentSessionView { Session = fakeSession };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var suggestions = control.FindControl<ItemsControl>("ComposerSuggestionItems");

            composer!.Text = "/";
            composer.CaretIndex = composer.Text.Length;
            await WaitForLayoutAsync(4);

            var rows = ((IEnumerable<object>)suggestions!.ItemsSource!).ToArray();
            Assert.DoesNotContain(rows, row => ReadStringProperty(row, "Shortcut") == "/disabled");
            Assert.DoesNotContain(rows, row => ReadStringProperty(row, "Shortcut") == "/redo");
            Assert.DoesNotContain(rows, row => ReadStringProperty(row, "Shortcut") == "/new");

            composer.Text = "/new";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitForLayoutAsync(4);

            Assert.Equal("/new", fakeSession.LastSubmittedText);
            Assert.Null(fakeSession.LastCommandInvocation);

            composer.Text = "/notacommand hello";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitForLayoutAsync(4);

            Assert.Equal("/notacommand hello", fakeSession.LastSubmittedText);
            Assert.Null(fakeSession.LastCommandInvocation);

            composer.Text = "/redo";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitForLayoutAsync(4);

            Assert.Equal("/redo", fakeSession.LastSubmittedText);
            Assert.Null(fakeSession.LastCommandInvocation);
            Assert.Null(fakeSession.LastRuntimeAction);

            composer.Text = "/compact now";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitForLayoutAsync(4);

            Assert.Equal("/compact now", fakeSession.LastSubmittedText);
            Assert.Null(fakeSession.LastRuntimeAction);

            control.FeatureToggles = TurnInlayFeatureToggles.Default with { ShowSlashCommands = false, ShowShellCommands = false };
            composer.Text = "/disabled still prompt";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitForLayoutAsync(4);
            Assert.Equal("/disabled still prompt", fakeSession.LastSubmittedText);

            composer.Text = "!dotnet test";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitForLayoutAsync(4);
            Assert.Equal("!dotnet test", fakeSession.LastSubmittedText);
            Assert.Null(fakeSession.LastShellCommandInvocation);

            await Assert.ThrowsAsync<NotSupportedException>(() =>
                control.ExecuteCommandAsync(new TurnInlayCommandInvocation("missing", "args")));
            var disabled = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                control.ExecuteCommandAsync(new TurnInlayCommandInvocation("disabled", "args")));
            Assert.Contains("Policy", disabled.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Null(fakeSession.LastCommandInvocation);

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
                RuntimeActions = [new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Compact, "Compact")],
            };
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var attachments = control.FindControl<ItemsControl>("ComposerAttachmentItems")!;

            window.Show();
            await WaitForLayoutAsync(4);
            composer!.Focus();
            composer.Text = "keep populated draft";
            AddComposerAttachmentsForTest(control, [new TurnInlayPromptAttachment("file:///C:/repo/palette.md", "text/markdown", "palette.md")]);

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
            await WaitForLayoutAsync(4);

            Assert.Equal(TurnInlayRuntimeActionKind.Compact, fakeSession.LastRuntimeAction);
            Assert.Null(fakeSession.LastCommandInvocation);
            Assert.False(palette.IsVisible);
            Assert.Equal("keep populated draft", composer.Text);
            Assert.Equal("palette.md", ReadStringProperty(Assert.Single((IEnumerable<object>)attachments.ItemsSource!), "DisplayName"));

            await control.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Compact);
            Assert.Equal("keep populated draft", composer.Text);
            Assert.Equal("palette.md", ReadStringProperty(Assert.Single((IEnumerable<object>)attachments.ItemsSource!), "DisplayName"));

            await Assert.ThrowsAsync<NotSupportedException>(() => control.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Fork));
            Assert.Equal(TurnInlayRuntimeActionKind.Compact, fakeSession.LastRuntimeAction);

            var disabledSession = FakeSession.CreateRich();
            disabledSession.Capabilities = disabledSession.Capabilities with
            {
                SupportsRuntimeActions = true,
                RuntimeActions = [new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Redo, "Redo") { DisabledReason = "Nothing to redo" }],
            };
            var disabledControl = new AgentSessionView { Session = disabledSession };
            var disabledAction = await Assert.ThrowsAsync<InvalidOperationException>(() => disabledControl.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Redo));
            Assert.Contains("Nothing to redo", disabledAction.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Null(disabledSession.LastRuntimeAction);
            await disabledControl.ResetAsync();
            await disabledSession.DisposeAsync();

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
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var palette = control.FindControl<Border>("CommandPaletteCard");

            window.Show();
            await WaitForLayoutAsync(4);

            composer!.Focus();
            var composerKey = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.P, KeyModifiers = KeyModifiers.Control };
            composer.RaiseEvent(composerKey);
            Assert.True(composerKey.Handled);
            Assert.True(palette!.IsVisible);

            control.FindControl<Button>("CloseCommandPaletteButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);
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
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Ready, "Ready");
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(4);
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
    public async Task MonitorModeDoesNotOpenCommandPaletteFromKeyboardOrMenu()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateBaseline();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsRuntimeActions = true,
                RuntimeActions = [new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Compact, "Compact")],
            };
            var control = new AgentSessionView
            {
                Session = fakeSession,
                InteractionMode = AgentSessionViewInteractionMode.Monitor,
            };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(4);

            var palette = control.FindControl<Border>("CommandPaletteCard");
            var paletteItems = control.FindControl<ItemsControl>("CommandPaletteItems");
            var commandButton = control.FindControl<Button>("CommandPaletteButton");
            Assert.NotNull(palette);
            Assert.NotNull(paletteItems);
            Assert.NotNull(commandButton);
            Assert.False(commandButton!.IsVisible);
            Assert.False(commandButton.IsEnabled);

            var paletteKey = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.P, KeyModifiers = KeyModifiers.Control };
            InvokeNonPublicHandler(control, "OnControlKeyDown", control, paletteKey);

            Assert.True(paletteKey.Handled);
            Assert.False(palette!.IsVisible);
            Assert.Empty(((IEnumerable<object>)paletteItems!.ItemsSource!).ToArray());

            commandButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

            Assert.False(palette.IsVisible);
            Assert.Empty(((IEnumerable<object>)paletteItems.ItemsSource!).ToArray());

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MonitorModeIgnoresStaleCommandPaletteMutationItems()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateBaseline();
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(4);

            await WaitForTranscriptAsync(control);
            control.FindControl<Button>("CommandPaletteButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            var palette = control.FindControl<Border>("CommandPaletteCard");
            var rows = ((IEnumerable<object>)control.FindControl<ItemsControl>("CommandPaletteItems")!.ItemsSource!).ToArray();
            var focusRow = rows.Single(row => ReadStringProperty(row, "Title") == "Focus composer");
            var retryRow = rows.Single(row => ReadStringProperty(row, "Title") == "Retry last turn");
            Assert.True(ReadBoolProperty(retryRow, "IsEnabled"));

            control.InteractionMode = AgentSessionViewInteractionMode.Monitor;
            await WaitForLayoutAsync(4);

            Assert.False(palette!.IsVisible);
            InvokeNonPublicHandler(control, "OnCommandPaletteItemClick", new Button { CommandParameter = focusRow }, new Avalonia.Interactivity.RoutedEventArgs());
            InvokeNonPublicHandler(control, "OnCommandPaletteItemClick", new Button { CommandParameter = retryRow }, new Avalonia.Interactivity.RoutedEventArgs());
            await WaitForLayoutAsync(4);

            Assert.False(palette.IsVisible);
            Assert.Equal(0, fakeSession.RetryLastTurnAsyncCallCount);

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
                    new TurnInlayCommandOption("review", "Review changes", TurnInlayCommandSource.RuntimeCommand)
                    {
                        Hints = ["$ARGUMENTS"],
                        RunsAsSubtask = true,
                    },
                ],
            };
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var suggestions = control.FindControl<ItemsControl>("ComposerSuggestionItems");
            var suggestionCard = control.FindControl<Border>("ComposerSuggestionCard");
            var hintCard = control.FindControl<Border>("ComposerCommandHintCard");

            window.Show();
            await WaitForLayoutAsync(4);
            composer!.Text = "/rev";
            composer.CaretIndex = composer.Text.Length;
            await WaitForLayoutAsync(4);

            var rows = ((IEnumerable<object>)suggestions!.ItemsSource!).ToArray();
            Assert.Single(rows);
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            Assert.Equal("/review ", composer.Text);
            Assert.False(suggestionCard!.IsVisible);

            composer.Text = "/review   branch\nwith context";
            composer.CaretIndex = composer.Text.Length;
            await WaitForLayoutAsync(4);

            Assert.True(hintCard!.IsVisible);
            var tab = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Tab };
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, tab);
            Assert.False(tab.Handled);

            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitForLayoutAsync(4);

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
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(4);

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
            await WaitForLayoutAsync(4);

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
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");

            window.Show();
            await WaitForLayoutAsync(4);
            AddComposerAttachmentsForTest(control, new[]
            {
                new TurnInlayPromptAttachment("data:image/png;base64,AA==", "image/png", "clip.png"),
            });

            const string mentionDraft = "/review @AgentSessionView branch";
            composer!.Text = mentionDraft;
            composer.CaretIndex = "/review @AgentSessionView".Length;
            var suggestions = control.FindControl<ItemsControl>("ComposerSuggestionItems");
            Assert.NotNull(suggestions);
            await WaitUntilAsync(
                () => ((IEnumerable<object>)suggestions!.ItemsSource!).Any(row => ReadStringProperty(row, "Title") == "src/TurnInlay.Controls/AgentSessionView.axaml.cs"),
                TimeSpan.FromSeconds(2));
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Tab });
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => fakeSession.LastCommandInvocation is not null, TimeSpan.FromSeconds(2));

            var commandInvocation = Assert.IsType<TurnInlayCommandInvocation>(fakeSession.LastCommandInvocation);
            Assert.Contains(commandInvocation.Parts, part => part is TurnInlayPromptFilePart file && file.Url == "file:///src/TurnInlay.Controls/AgentSessionView.axaml.cs");
            Assert.Contains(commandInvocation.Parts, part => part is TurnInlayPromptFilePart file && file.Url.StartsWith("data:image/png", StringComparison.Ordinal));
            await WaitUntilAsync(() => string.Equals(composer.Text, string.Empty, StringComparison.Ordinal), TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => !control.FindControl<ItemsControl>("ComposerAttachmentItems")!.IsVisible, TimeSpan.FromSeconds(2));

            AddComposerAttachmentsForTest(control, new[]
            {
                new TurnInlayPromptAttachment("file:///C:/repo/notes.md", "text/plain", "notes.md"),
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
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(composer);

            window.Show();
            await WaitForLayoutAsync(4);
            composer!.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));

            composer.Text = "Explain the plan";
            composer.CaretIndex = composer.Text.Length;
            AddComposerAttachmentsForTest(control, [new TurnInlayPromptAttachment("data:image/png;base64,AAAA", "image/png", "clipboard.png")]);
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => string.Equals(composer.Text, string.Empty, StringComparison.Ordinal), TimeSpan.FromSeconds(2));

            composer.Text = "!dotnet test";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => string.Equals(composer.Text, string.Empty, StringComparison.Ordinal), TimeSpan.FromSeconds(2));

            composer.Text = "current draft";
            composer.CaretIndex = composer.Text.Length;
            await PressComposerKeyAsync(window, Key.Down);
            Assert.Equal("current draft", composer.Text);

            composer.CaretIndex = 0;
            await PressComposerKeyAsync(window, Key.Up);
            Assert.Equal("!dotnet test", composer.Text);

            composer.CaretIndex = 0;
            await PressComposerKeyAsync(window, Key.Up);
            Assert.Equal("Explain the plan", composer.Text);

            composer.CaretIndex = composer.Text.Length;
            await PressComposerKeyAsync(window, Key.Down);
            Assert.Equal("!dotnet test", composer.Text);

            composer.CaretIndex = composer.Text.Length;
            await PressComposerKeyAsync(window, Key.Down);
            Assert.Equal("current draft", composer.Text);

            var attachments = control.FindControl<ItemsControl>("ComposerAttachmentItems");
            Assert.False(attachments!.IsVisible);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerHistoryWaitsForNativeWrappedVisualLineMovement()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 360, Height = 520, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(composer);

            window.Show();
            await WaitForLayoutAsync(4);
            composer!.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));

            composer.Text = "previous prompt";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => string.Equals(composer.Text, string.Empty, StringComparison.Ordinal), TimeSpan.FromSeconds(2));

            var wrappedDraft = string.Join(' ', Enumerable.Repeat("wrapped-navigation-token", 10));
            composer.Text = wrappedDraft;
            composer.CaretIndex = wrappedDraft.Length;
            composer.SelectionStart = composer.CaretIndex;
            composer.SelectionEnd = composer.CaretIndex;
            await WaitForLayoutAsync(6);
            Assert.True(composer.GetLineCount() > 1, "The draft must soft-wrap to prove visual-line, not newline, navigation.");

            var endCaret = composer.CaretIndex;
            await PressComposerKeyAsync(window, Key.Up);
            Assert.Equal(wrappedDraft, composer.Text);
            Assert.True(composer.CaretIndex < endCaret, "The first Up should be owned by the TextBox visual-line movement.");

            for (var attempt = 0; attempt < composer.GetLineCount() + 3 && string.Equals(composer.Text, wrappedDraft, StringComparison.Ordinal); attempt++)
            {
                await PressComposerKeyAsync(window, Key.Up);
            }

            Assert.Equal("previous prompt", composer.Text);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerHistoryWaitsForNativeWrappedVisualLineDownMovement()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 360, Height = 520, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(composer);

            window.Show();
            await WaitForLayoutAsync(4);
            composer!.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));

            composer.Text = "previous prompt";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => string.Equals(composer.Text, string.Empty, StringComparison.Ordinal), TimeSpan.FromSeconds(2));

            var wrappedDraft = string.Join(' ', Enumerable.Repeat("wrapped-navigation-token", 10));
            Assert.DoesNotContain('\r', wrappedDraft);
            Assert.DoesNotContain('\n', wrappedDraft);
            composer.Text = wrappedDraft;
            composer.CaretIndex = 0;
            composer.SelectionStart = 0;
            composer.SelectionEnd = 0;
            await WaitForLayoutAsync(6);
            Assert.True(composer.GetLineCount() > 1, "The draft must soft-wrap to prove visual-line, not newline, navigation.");

            var startCaret = composer.CaretIndex;
            await PressComposerKeyAsync(window, Key.Down);
            Assert.Equal(wrappedDraft, composer.Text);
            Assert.True(composer.CaretIndex > startCaret, "Plain Down inside wrapped live draft should be owned by TextBox visual-line movement before prompt history runs.");

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerHistoryKeepsEditedRecallAsTransientSlotAboveLiveDraft()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(composer);

            window.Show();
            await WaitForLayoutAsync(4);
            composer!.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));

            composer.Text = "matching older history";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => string.Equals(composer.Text, string.Empty, StringComparison.Ordinal), TimeSpan.FromSeconds(2));

            composer.Text = "newest submitted history";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => string.Equals(composer.Text, string.Empty, StringComparison.Ordinal), TimeSpan.FromSeconds(2));

            composer.Text = "absolute live draft";
            composer.CaretIndex = 0;
            await PressComposerKeyAsync(window, Key.Up);
            Assert.Equal("newest submitted history", composer.Text);

            composer.Text = "matching older history";
            composer.CaretIndex = composer.Text.Length;
            composer.SelectionStart = composer.CaretIndex;
            composer.SelectionEnd = composer.CaretIndex;

            await PressComposerKeyAsync(window, Key.Down);
            Assert.Equal("absolute live draft", composer.Text);

            composer.CaretIndex = 0;
            await PressComposerKeyAsync(window, Key.Up);
            Assert.Equal("matching older history", composer.Text);

            composer.CaretIndex = 0;
            await PressComposerKeyAsync(window, Key.Up);
            Assert.Equal("newest submitted history", composer.Text);

            composer.CaretIndex = composer.Text.Length;
            await PressComposerKeyAsync(window, Key.Down);
            Assert.Equal("matching older history", composer.Text);

            composer.CaretIndex = composer.Text.Length;
            await PressComposerKeyAsync(window, Key.Down);
            Assert.Equal("absolute live draft", composer.Text);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerHistoryDoesNotRunForSelectionModifiersOrPreedit()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(composer);

            window.Show();
            await WaitForLayoutAsync(4);
            composer!.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));

            composer.Text = "history prompt";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => string.Equals(composer.Text, string.Empty, StringComparison.Ordinal), TimeSpan.FromSeconds(2));

            composer.Text = "selected draft";
            composer.CaretIndex = 0;
            composer.SelectionStart = 0;
            composer.SelectionEnd = composer.Text.Length;
            await PressComposerKeyAsync(window, Key.Up);
            Assert.NotEqual("history prompt", composer.Text);

            composer.Text = "modified draft";
            composer.CaretIndex = 0;
            composer.SelectionStart = 0;
            composer.SelectionEnd = 0;
            await PressComposerKeyAsync(window, Key.Up, KeyModifiers.Control);
            Assert.Equal("modified draft", composer.Text);

            composer.Text = "preedit draft";
            composer.CaretIndex = 0;
            composer.SelectionStart = 0;
            composer.SelectionEnd = 0;
            await WaitForLayoutAsync(2);
            var presenter = Assert.Single(composer.GetVisualDescendants().OfType<TextPresenter>());
            presenter.SetCurrentValue(TextPresenter.PreeditTextProperty, "ni");
            await PressComposerKeyAsync(window, Key.Up);
            Assert.Equal("preedit draft", composer.Text);
            presenter.SetCurrentValue(TextPresenter.PreeditTextProperty, string.Empty);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerHistoryRetainsSubmittedServerCommands()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(composer);

            window.Show();
            await WaitForLayoutAsync(4);
            composer!.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));

            composer.Text = "/review branch";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => string.Equals(composer.Text, string.Empty, StringComparison.Ordinal), TimeSpan.FromSeconds(2));

            Assert.NotNull(fakeSession.LastCommandInvocation);
            Assert.Equal(string.Empty, composer.Text);

            await PressComposerKeyAsync(window, Key.Up);
            Assert.Equal("/review branch", composer.Text);

            composer.Text = "normal prompt";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => string.Equals(composer.Text, string.Empty, StringComparison.Ordinal), TimeSpan.FromSeconds(2));

            composer.CaretIndex = 0;
            await PressComposerKeyAsync(window, Key.Up);
            Assert.Equal("normal prompt", composer.Text);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FirstAutomaticComposerRuntimeCommandEntersPromptHistory()
    {
        await _session.Dispatch(async () =>
        {
            using var workspace = TemporaryDirectory.Create();
            var fakeSession = FakeSession.CreateRuntimeReadyNoActiveSession();
            var startupEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var startupRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var control = new AgentSessionView
            {
                WorkspacePath = workspace.Path,
            };
            SetNonPublicField(
                control,
                "_startBuiltInSessionAsync",
                new Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions, CancellationToken, Task<ITurnInlaySession>>(async (_, _, _, _) =>
                {
                    startupEntered.SetResult();
                    await startupRelease.Task.ConfigureAwait(false);
                    return fakeSession;
                }));
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");

            window.Show();
            await startupEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));
            composer!.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));
            composer.Text = "/review branch";
            composer.CaretIndex = composer.Text.Length;

            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitForLayoutAsync(4);
            startupRelease.SetResult();
            await WaitUntilAsync(() => fakeSession.LastCommandInvocation is not null, TimeSpan.FromSeconds(2));

            Assert.Equal("review", fakeSession.LastCommandInvocation!.Name);
            Assert.Equal("branch", fakeSession.LastCommandInvocation.Arguments);
            Assert.Equal(string.Empty, composer.Text);

            composer.CaretIndex = 0;
            await PressComposerKeyAsync(window, Key.Up);
            Assert.Equal("/review branch", composer.Text);

            window.Close();
            await control.ResetAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FirstAutomaticComposerRuntimeActionDoesNotEnterPromptHistory()
    {
        await _session.Dispatch(async () =>
        {
            using var workspace = TemporaryDirectory.Create();
            var fakeSession = FakeSession.CreateRuntimeReadyNoActiveSession();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsRuntimeActions = true,
                RuntimeActions = [new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Compact, "Compact")],
            };
            var startupEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var startupRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var control = new AgentSessionView
            {
                WorkspacePath = workspace.Path,
            };
            SetNonPublicField(
                control,
                "_startBuiltInSessionAsync",
                new Func<TurnInlayRuntimeConfiguration, string?, TurnInlayPersistenceOptions, CancellationToken, Task<ITurnInlaySession>>(async (_, _, _, _) =>
                {
                    startupEntered.SetResult();
                    await startupRelease.Task.ConfigureAwait(false);
                    return fakeSession;
                }));
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");

            window.Show();
            await startupEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));
            composer!.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));
            composer.Text = "/compact";
            composer.CaretIndex = composer.Text.Length;

            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitForLayoutAsync(4);
            startupRelease.SetResult();
            await WaitUntilAsync(() => fakeSession.LastRuntimeAction == TurnInlayRuntimeActionKind.Compact, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => composer.Text == string.Empty, TimeSpan.FromSeconds(2));

            composer.CaretIndex = 0;
            await PressComposerKeyAsync(window, Key.Up);
            Assert.Equal(string.Empty, composer.Text);

            window.Close();
            await control.ResetAsync();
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
                RuntimeActions = [new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Compact, "Compact")],
            };
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var attachmentItems = control.FindControl<ItemsControl>("ComposerAttachmentItems");

            window.Show();
            await WaitForLayoutAsync(4);

            fakeSession.SubmitException = new InvalidOperationException("prompt failed");
            AddComposerAttachmentsForTest(control, [new TurnInlayPromptAttachment("file:///C:/repo/a.txt", "text/plain", "a.txt")]);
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
            AddComposerAttachmentsForTest(control, [new TurnInlayPromptAttachment("file:///C:/repo/b.txt", "text/plain", "b.txt")]);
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
            AddComposerAttachmentsForTest(control, [new TurnInlayPromptAttachment("file:///C:/repo/c.txt", "text/plain", "c.txt")]);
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
            AddComposerAttachmentsForTest(control, [new TurnInlayPromptAttachment("file:///C:/repo/d.txt", "text/plain", "d.txt")]);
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
            Assert.True(attachmentItems.IsVisible);
            Assert.Equal("d.txt", ReadStringProperty(Assert.Single((IEnumerable<object>)attachmentItems.ItemsSource!), "DisplayName"));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ApprovalManagerKeepsPendingInlineAndSessionMenuBounded()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithApproval("session-a", "approval-a");
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(4);

            Assert.True(control.FindControl<Border>("ApprovalCard")!.IsVisible);
            Assert.False(IsEffectivelyVisible(control.FindControl<Button>("ApprovalCopyDebugInfoButton")!));
            Assert.Null(control.FindControl<Button>("ApprovalsButton"));
            Assert.Equal("Manage approvals (1)", ReadStringProperty(control.DataContext!, "ApprovalManageMenuText"));
            Assert.Contains(ReadProperty<IEnumerable<object>>(control.DataContext!, "ApprovalReviewItems"), row => ReadStringProperty(row, "Status") == "Pending");

            await OpenSessionMenuAsync(control);
            var manageApprovalsButton = control.FindControl<Button>("ManageApprovalsButton")!;
            Assert.Equal("Manage approvals (1)", manageApprovalsButton.Content);
            Assert.Equal(HorizontalAlignment.Stretch, manageApprovalsButton.HorizontalAlignment);
            Assert.Equal(HorizontalAlignment.Left, manageApprovalsButton.HorizontalContentAlignment);
            Assert.True(manageApprovalsButton.Bounds.Width <= ReadResource<double>(control, "AgentSessionViewSessionMenuWidth"));
            Assert.Single(window.GetVisualDescendants().OfType<Button>(), button => string.Equals(button.Name, "ManageApprovalsButton", StringComparison.Ordinal));
            Assert.Null(control.FindControl<ItemsControl>("DecisionReviewItems"));

            manageApprovalsButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(2);
            Assert.True(control.FindControl<Grid>("ApprovalsManagerOverlay")!.IsVisible);
            var managerRows = ((IEnumerable<object>)control.FindControl<ListBox>("ApprovalReviewItems")!.ItemsSource!).ToArray();
            Assert.Contains(managerRows, row => ReadStringProperty(row, "Status") == "Pending" && ReadStringProperty(row, "RequestId") == "approval-a");
            control.FindControl<Button>("CloseApprovalsManagerButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(1);

            var allowButton = control.FindControl<Button>("ApprovalOnceButton");
            allowButton!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => fakeSession.LastApprovalDecision is not null, TimeSpan.FromSeconds(2));

            await WaitUntilAsync(() => ReadProperty<IEnumerable<object>>(control.DataContext!, "ApprovalReviewItems")
                .Any(row => ReadStringProperty(row, "Status") == "Allowed once" && ReadStringProperty(row, "RequestId") == "approval-a"), TimeSpan.FromSeconds(2));
            var rows = ReadProperty<IEnumerable<object>>(control.DataContext!, "ApprovalReviewItems").ToArray();
            Assert.Contains(rows, row => ReadStringProperty(row, "Status") == "Allowed once" && ReadStringProperty(row, "RequestId") == "approval-a");
            Assert.Equal(TurnInlayApprovalReply.Once, fakeSession.LastApprovalDecision!.Reply);

            fakeSession.ReplacePendingApproval("approval-b");
            await WaitForLayoutAsync(4);
            Assert.True(control.FindControl<Border>("ApprovalCard")!.IsVisible);
            Assert.Equal("Manage approvals (2)", ReadStringProperty(control.DataContext!, "ApprovalManageMenuText"));
            Assert.Equal("1 pending, 1 decided", ReadStringProperty(control.DataContext!, "ApprovalSummaryText"));
            rows = ReadProperty<IEnumerable<object>>(control.DataContext!, "ApprovalReviewItems").ToArray();
            Assert.Contains(rows, row => ReadStringProperty(row, "Status") == "Pending" && ReadStringProperty(row, "RequestId") == "approval-b");
            Assert.Contains(rows, row => ReadStringProperty(row, "Status") == "Allowed once" && ReadStringProperty(row, "RequestId") == "approval-a");

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ChildMonitorApprovalCopyDebugInfoCopiesFocusedRedactedRequestSnapshotOnly()
    {
        await _session.Dispatch(async () =>
        {
            var copied = string.Empty;
            const string sensitiveStatusSentinel = "SECRET_STATUS_SENTINEL_do_not_copy_7e29";
            const string sensitivePatternSentinel = "SECRET_PATTERN_SENTINEL_do_not_copy_82c1";
            const string sensitiveMetadataValueSentinel = "SECRET_METADATA_VALUE_SENTINEL_do_not_copy_91f4";
            var fakeSession = FakeSession.CreateWithApproval("session-child-copy", "approval-copy");
            fakeSession.ReplacePendingApprovalWithSensitiveCanaries(
                "approval-copy",
                sensitivePatternSentinel,
                "safe-metadata-key",
                sensitiveMetadataValueSentinel);
            fakeSession.SetStateForTest(TurnInlaySessionState.WaitingForApproval, sensitiveStatusSentinel);
            var control = new AgentSessionView
            {
                InteractionMode = AgentSessionViewInteractionMode.Monitor,
                AllowUserInput = false,
                AllowMonitorChildSessionApprovalActions = true,
                Session = fakeSession,
            };
            InvokeNonPublicHandler(
                control,
                "SetClipboardTextSetterForTesting",
                (Func<string, CancellationToken, Task>)((text, _) =>
                {
                    copied = text;
                    return Task.CompletedTask;
                }));
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(4);

            var copyButton = control.FindControl<Button>("ApprovalCopyDebugInfoButton")!;
            Assert.True(IsEffectivelyVisible(copyButton));
            Assert.Equal("Copy permission debug info", AutomationProperties.GetName(copyButton));
            Assert.Equal("Copy a redacted diagnostic snapshot for this exact permission request.", ToolTip.GetTip(copyButton));

            copyButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => !string.IsNullOrWhiteSpace(copied), TimeSpan.FromSeconds(2));

            using var document = JsonDocument.Parse(copied);
            var root = document.RootElement;
            Assert.Equal("turninlay-permission-debug.v2", root.GetProperty("kind").GetString());
            Assert.Equal("no-source-pane-link", root.GetProperty("classification").GetString());
            Assert.False(root.GetProperty("parentSource").GetProperty("available").GetBoolean());
            Assert.Equal("child-session-monitor-approval-card", root.GetProperty("childControl").GetProperty("source").GetString());
            Assert.Equal("Monitor", root.GetProperty("childControl").GetProperty("interactionMode").GetString());
            Assert.False(root.GetProperty("childControl").GetProperty("allowUserInput").GetBoolean());
            Assert.True(root.GetProperty("childControl").GetProperty("childMonitorApprovalOptIn").GetBoolean());
            Assert.Equal("session-child-copy", root.GetProperty("childControl").GetProperty("activeSessionId").GetString());
            Assert.Equal("WaitingForApproval", root.GetProperty("childControl").GetProperty("state").GetString());
            Assert.False(root.GetProperty("childControl").TryGetProperty("statusText", out _));
            var childRequest = root.GetProperty("childRequest");
            Assert.Equal("approval-copy", childRequest.GetProperty("requestId").GetString());
            Assert.Equal("session-child-copy", childRequest.GetProperty("sessionId").GetString());
            Assert.Equal("edit", childRequest.GetProperty("permission").GetString());
            Assert.Equal(1, childRequest.GetProperty("patternCount").GetInt32());
            Assert.Equal("call-edge", childRequest.GetProperty("toolCallId").GetString());
            Assert.Contains(childRequest.GetProperty("metadataKeys").EnumerateArray(), key => key.GetString() == "safe-metadata-key");
            Assert.True(childRequest.GetProperty("current").GetBoolean());
            Assert.False(childRequest.GetProperty("stale").GetBoolean());
            Assert.DoesNotContain(sensitiveStatusSentinel, copied, StringComparison.Ordinal);
            Assert.DoesNotContain(sensitivePatternSentinel, copied, StringComparison.Ordinal);
            Assert.DoesNotContain(sensitiveMetadataValueSentinel, copied, StringComparison.Ordinal);
            Assert.DoesNotContain("src/**", copied, StringComparison.Ordinal);
            Assert.DoesNotContain("Patterns", copied, StringComparison.Ordinal);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ChildMonitorApprovalCopyDebugInfoRedactsUnavailableTaskBindingExpectedIds()
    {
        await _session.Dispatch(async () =>
        {
            var copied = string.Empty;
            const string sensitiveParentSessionId = "SECRET_PARENT_SESSION_do_not_copy";
            const string sensitiveSourceMessageId = "SECRET_SOURCE_MESSAGE_do_not_copy";
            const string sensitiveToolCallId = "SECRET_TOOL_CALL_do_not_copy";
            const string sensitiveSelectedTaskStatus = "SECRET_SELECTED_TASK_STATUS_do_not_copy";
            var sensitiveSelectedTaskKey = new TurnInlaySessionBoundTaskKey(
                sensitiveParentSessionId,
                sensitiveSourceMessageId,
                sensitiveToolCallId).StableId;
            var fakeSession = FakeSession.CreateWithApproval("session-child-copy", "approval-copy");
            var control = new AgentSessionView
            {
                InteractionMode = AgentSessionViewInteractionMode.Monitor,
                AllowUserInput = false,
                AllowMonitorChildSessionApprovalActions = true,
                Session = fakeSession,
            };
            control.PermissionDebugInfoRequested += (_, args) =>
            {
                args.SetHostSnapshot(new TurnInlayPermissionDebugInfoHostSnapshot(
                    new TurnInlayPermissionDebugInfoPaneLinkSnapshot(true, ChildPaneId: "child-pane", ChildPaneKind: "subagent-slot", SourcePaneId: "parent-pane", LinkMode: "subagent-slot", SlotIndex: 0),
                    new TurnInlayPermissionDebugInfoParentSourceSnapshot(false, "safe-task-binding-rejected"),
                    new TurnInlayPermissionDebugInfoTaskBindingSnapshot(
                        false,
                        ExpectedParentSessionId: sensitiveParentSessionId,
                        ExpectedSourceMessageId: sensitiveSourceMessageId,
                        ExpectedToolCallId: sensitiveToolCallId,
                        ChildSessionId: "session-child-copy",
                        ChildToolCallId: "call-1",
                        ChildMessageId: "msg-assistant",
                        MatchCount: 1,
                        SelectedTaskKey: sensitiveSelectedTaskKey,
                        SelectedTaskStatus: sensitiveSelectedTaskStatus,
                        Active: true,
                        Foreground: true,
                        Terminal: false,
                        Background: false,
                        RejectionReasons: ["source-session-bound-task-missing"]),
                    new TurnInlayPermissionDebugInfoEventRefreshStatusSnapshot(false, "safe-task-binding-rejected"),
                    "safe-binding-missing"));
            };
            InvokeNonPublicHandler(
                control,
                "SetClipboardTextSetterForTesting",
                (Func<string, CancellationToken, Task>)((text, _) =>
                {
                    copied = text;
                    return Task.CompletedTask;
                }));
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(4);

            control.FindControl<Button>("ApprovalCopyDebugInfoButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => !string.IsNullOrWhiteSpace(copied), TimeSpan.FromSeconds(2));

            using var document = JsonDocument.Parse(copied);
            var taskBinding = document.RootElement.GetProperty("taskBinding");
            Assert.False(taskBinding.GetProperty("available").GetBoolean());
            Assert.Equal(JsonValueKind.Null, taskBinding.GetProperty("expectedParentSessionId").ValueKind);
            Assert.Equal(JsonValueKind.Null, taskBinding.GetProperty("expectedSourceMessageId").ValueKind);
            Assert.Equal(JsonValueKind.Null, taskBinding.GetProperty("expectedToolCallId").ValueKind);
            Assert.Equal(0, taskBinding.GetProperty("matchCount").GetInt32());
            Assert.Equal(JsonValueKind.Null, taskBinding.GetProperty("selectedTaskKey").ValueKind);
            Assert.Equal(JsonValueKind.Null, taskBinding.GetProperty("selectedTaskStatus").ValueKind);
            Assert.Equal(JsonValueKind.Null, taskBinding.GetProperty("active").ValueKind);
            Assert.Equal(JsonValueKind.Null, taskBinding.GetProperty("foreground").ValueKind);
            Assert.Equal(JsonValueKind.Null, taskBinding.GetProperty("terminal").ValueKind);
            Assert.Equal(JsonValueKind.Null, taskBinding.GetProperty("background").ValueKind);
            Assert.DoesNotContain(sensitiveParentSessionId, copied, StringComparison.Ordinal);
            Assert.DoesNotContain(sensitiveSourceMessageId, copied, StringComparison.Ordinal);
            Assert.DoesNotContain(sensitiveToolCallId, copied, StringComparison.Ordinal);
            Assert.DoesNotContain(sensitiveSelectedTaskStatus, copied, StringComparison.Ordinal);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ChildMonitorApprovalCopyDebugInfoIncludesHostProvidedRoutingContext()
    {
        await _session.Dispatch(async () =>
        {
            var copied = string.Empty;
            var fakeSession = FakeSession.CreateWithApproval("session-child-copy", "approval-copy");
            var control = new AgentSessionView
            {
                InteractionMode = AgentSessionViewInteractionMode.Monitor,
                AllowUserInput = false,
                AllowMonitorChildSessionApprovalActions = true,
                Session = fakeSession,
            };
            control.PermissionDebugInfoRequested += (_, args) =>
            {
                Assert.Equal("approval-copy", args.Request.RequestId);
                args.SetHostSnapshot(new TurnInlayPermissionDebugInfoHostSnapshot(
                    new TurnInlayPermissionDebugInfoPaneLinkSnapshot(true, ChildPaneId: "child-pane", ChildPaneKind: "subagent-slot", SourcePaneId: "parent-pane", LinkMode: "subagent-slot", SlotIndex: 0),
                    new TurnInlayPermissionDebugInfoParentSourceSnapshot(true, ParentPaneId: "parent-pane", ActiveSessionId: "session-parent", State: "WaitingForApproval", RoutedPendingApprovalIds: ["approval-copy"], VisiblePendingKind: "routed-approval"),
                    new TurnInlayPermissionDebugInfoTaskBindingSnapshot(true, ExpectedParentSessionId: "session-parent", ExpectedSourceMessageId: "msg-parent", ExpectedToolCallId: "call-parent", ChildSessionId: "session-child-copy", ChildToolCallId: "call-1", ChildMessageId: "msg-assistant", MatchCount: 1, SelectedTaskKey: "task-key", SelectedTaskStatus: "Running", Active: true, Foreground: true, Terminal: false, Background: false),
                    new TurnInlayPermissionDebugInfoEventRefreshStatusSnapshot(true, RecentRelevantEventCount: 1, ChildOperatorEventObserved: true, ChildOperatorRepairQueued: true, PermissionRouteObserved: true, PermissionRouteContainedTarget: true, PermissionRouteTargetPresenceCount: 1, PermissionRouteRequestCount: 1, RoutedSelectedRequestCount: 1),
                    "routed-selected-visible"));
            };
            InvokeNonPublicHandler(
                control,
                "SetClipboardTextSetterForTesting",
                (Func<string, CancellationToken, Task>)((text, _) =>
                {
                    copied = text;
                    return Task.CompletedTask;
                }));
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(4);

            control.FindControl<Button>("ApprovalCopyDebugInfoButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => !string.IsNullOrWhiteSpace(copied), TimeSpan.FromSeconds(2));

            using var document = JsonDocument.Parse(copied);
            var root = document.RootElement;
            Assert.Equal("turninlay-permission-debug.v2", root.GetProperty("kind").GetString());
            Assert.True(root.GetProperty("paneLink").GetProperty("available").GetBoolean());
            Assert.Equal("parent-pane", root.GetProperty("paneLink").GetProperty("sourcePaneId").GetString());
            Assert.True(root.GetProperty("taskBinding").GetProperty("available").GetBoolean());
            Assert.Equal("session-parent", root.GetProperty("parentSource").GetProperty("activeSessionId").GetString());
            Assert.True(root.GetProperty("eventRefreshStatus").GetProperty("permissionRouteContainedTarget").GetBoolean());
            Assert.DoesNotContain("src/**", copied, StringComparison.Ordinal);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ApprovalActionsAndDebugCopyIgnoreStaleClickedRequestIdentity()
    {
        await _session.Dispatch(async () =>
        {
            var copied = string.Empty;
            var fakeSession = FakeSession.CreateWithApproval("session-stale", "approval-old");
            var control = new AgentSessionView
            {
                InteractionMode = AgentSessionViewInteractionMode.Monitor,
                AllowUserInput = false,
                AllowMonitorChildSessionApprovalActions = true,
                Session = fakeSession,
            };
            InvokeNonPublicHandler(
                control,
                "SetClipboardTextSetterForTesting",
                (Func<string, CancellationToken, Task>)((text, _) =>
                {
                    copied = text;
                    return Task.CompletedTask;
                }));
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(4);
            var staleRequest = Assert.IsType<TurnInlayApprovalRequest>(control.FindControl<Button>("ApprovalOnceButton")!.CommandParameter);

            fakeSession.ReplacePendingApproval("approval-new");
            await WaitUntilAsync(() => ReadStringProperty(control.FindControl<Button>("ApprovalOnceButton")!.CommandParameter!, "RequestId") == "approval-new", TimeSpan.FromSeconds(2));

            InvokeNonPublicHandler(control, "OnApprovalOnceClick", new Button { CommandParameter = staleRequest }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            InvokeNonPublicHandler(control, "OnApprovalAlwaysClick", new Button { CommandParameter = staleRequest }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            InvokeNonPublicHandler(control, "OnApprovalRejectClick", new Button { CommandParameter = staleRequest }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            InvokeNonPublicHandler(control, "OnApprovalCopyDebugInfoClick", new Button { CommandParameter = staleRequest }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);

            Assert.Null(fakeSession.LastApprovalDecision);
            Assert.Equal(0, fakeSession.ApprovalDecisionCount);
            Assert.Equal(string.Empty, copied);
            Assert.Equal("approval-new", fakeSession.PendingApproval?.RequestId);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ApprovalManagerShowsAllRecordsCapsBadgeAndAllowsPendingActions()
    {
        await _session.Dispatch(async () =>
        {
            var records = Enumerable.Range(1, 105)
                .Select(index => CreateApprovalHistoryRecord($"approval-{index:D3}", index % 2 == 0 ? TurnInlayApprovalRecordStatus.AlwaysAllowed : TurnInlayApprovalRecordStatus.AllowedOnce, DateTimeOffset.UtcNow.AddMinutes(-index)))
                .ToArray();
            var fakeSession = FakeSession.CreateWithApproval("session-many", "approval-pending");
            fakeSession.SetApprovalHistoryForTest(records);
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 980, Height = 740, Content = control };

            window.Show();
            await WaitForLayoutAsync(4);
            await WaitUntilAsync(() => ReadStringProperty(control.DataContext!, "ApprovalManageMenuText") == "Manage approvals (106)", TimeSpan.FromSeconds(2));
            Assert.Null(control.FindControl<Button>("ApprovalsButton"));

            await OpenSessionMenuAsync(control);
            var manageApprovalsButton = control.FindControl<Button>("ManageApprovalsButton")!;
            Assert.Equal("Manage approvals (106)", manageApprovalsButton.Content);
            Assert.Null(control.FindControl<ItemsControl>("DecisionReviewItems"));

            manageApprovalsButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(3);
            Assert.True(control.FindControl<Grid>("ApprovalsManagerOverlay")!.IsVisible);
            var approvalReviewItems = control.FindControl<ListBox>("ApprovalReviewItems")!;
            Assert.Equal(430, approvalReviewItems.MaxHeight);
            Assert.Equal(ScrollBarVisibility.Disabled, approvalReviewItems.GetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty));
            Assert.Equal(ScrollBarVisibility.Auto, approvalReviewItems.GetValue(ScrollViewer.VerticalScrollBarVisibilityProperty));
            var rows = ((IEnumerable<object>)approvalReviewItems.ItemsSource!).ToArray();
            Assert.Equal(106, rows.Length);
            Assert.Contains(rows, row => ReadStringProperty(row, "RequestId") == "approval-001");
            Assert.Contains(rows, row => ReadStringProperty(row, "RequestId") == "approval-105");
            Assert.Contains(rows, row => ReadStringProperty(row, "RequestId") == "approval-pending" && ReadStringProperty(row, "Status") == "Pending");

            var managerRejectButton = window.GetVisualDescendants()
                .OfType<Button>()
                .First(button => Equals(button.Content, "Reject") && button.CommandParameter is not null);
            managerRejectButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => fakeSession.LastApprovalDecision is not null, TimeSpan.FromSeconds(2));
            Assert.Equal(TurnInlayApprovalReply.Reject, fakeSession.LastApprovalDecision!.Reply);
            await WaitUntilAsync(() => ReadProperty<IEnumerable<object>>(control.DataContext!, "ApprovalReviewItems")
                .Any(row => ReadStringProperty(row, "RequestId") == "approval-pending" && ReadStringProperty(row, "Status") == "Rejected"), TimeSpan.FromSeconds(2));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ApprovalManagerRecordsHostBridgeApprovalOutcome()
    {
        await _session.Dispatch(async () =>
        {
            var bridgeSession = FakeSession.CreateWithApproval("session-bridge", "approval-bridge");
            var hostBridge = new FakeHostBridge();
            var control = new AgentSessionView
            {
                HostBridge = hostBridge,
                RoutePendingRequestsToHostBridge = true,
                Session = bridgeSession,
            };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await hostBridge.WaitForApprovalRequestAsync();
            hostBridge.CompleteApproval(new TurnInlayApprovalDecision("approval-bridge", TurnInlayApprovalReply.Once));
            await WaitUntilAsync(() => bridgeSession.LastApprovalDecision is not null, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => ReadProperty<IEnumerable<object>>(control.DataContext!, "ApprovalReviewItems")
                .Any(row => ReadStringProperty(row, "Status") == "Allowed once" && ReadStringProperty(row, "RequestId") == "approval-bridge"), TimeSpan.FromSeconds(2));

            Assert.Equal(TurnInlayApprovalReply.Once, bridgeSession.LastApprovalDecision!.Reply);
            window.Close();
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
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var attachButton = control.FindControl<Button>("AttachButton");
            var submitButton = control.FindControl<Button>("SubmitButton");
            var stopButton = control.FindControl<Button>("CancelButton");
            var questionCard = control.FindControl<Border>("QuestionCard");
            var suggestions = control.FindControl<Border>("ComposerSuggestionCard");

            window.Show();
            await WaitForLayoutAsync(4);

            Assert.True(questionCard!.IsVisible);
            Assert.False(composer!.IsVisible);
            Assert.False(attachButton!.IsVisible);
            Assert.False(submitButton!.IsVisible);
            Assert.True(stopButton!.IsVisible);
            Assert.True(stopButton.IsEnabled);

            composer.Text = "/review should not submit";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitForLayoutAsync(4);
            Assert.Null(fakeSession.LastCommandInvocation);
            Assert.Equal(0, fakeSession.SubmitAsyncCallCount);
            Assert.False(suggestions!.IsVisible);

            var submitQuestion = control.FindControl<Button>("QuestionSubmitButton");
            InvokeNonPublicHandler(control, "OnQuestionSubmitClick", submitQuestion, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);
            Assert.NotNull(fakeSession.LastQuestionResponse);

            fakeSession.ReplacePendingQuestion("question-2");
            await WaitForLayoutAsync(4);
            var rejectQuestion = control.FindControl<Button>("QuestionRejectButton");
            InvokeNonPublicHandler(control, "OnQuestionRejectClick", rejectQuestion, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);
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
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var attachButton = control.FindControl<Button>("AttachButton");
            var submitButton = control.FindControl<Button>("SubmitButton");
            var attachments = control.FindControl<ItemsControl>("ComposerAttachmentItems");
            var suggestions = control.FindControl<Border>("ComposerSuggestionCard");

            window.Show();
            await WaitForLayoutAsync(4);
            AddComposerAttachmentsForTest(control, [new TurnInlayPromptAttachment("file:///C:/repo/context.md", "text/markdown", "context.md")]);
            composer!.Text = "/rev";
            composer.CaretIndex = composer.Text.Length;
            await WaitForLayoutAsync(4);

            Assert.True(composer.IsVisible);
            Assert.True(attachButton!.IsVisible);
            Assert.True(submitButton!.IsVisible);
            Assert.True(attachments!.IsVisible);
            Assert.True(suggestions!.IsVisible);

            fakeSession.ReplacePendingQuestion("question-transition");
            await WaitForLayoutAsync(4);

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
    public async Task StaleRenderedQuestionDismissDoesNotRejectReplacementQuestion()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateWithQuestion("session-stale-question", "question-1");
            var control = new AgentSessionView { Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await WaitForLayoutAsync(2);

            var dismissButton = control.FindControl<Button>("QuestionRejectButton")!;
            var staleRenderedQuestion = Assert.IsType<TurnInlayQuestionRequestViewItem>(dismissButton.CommandParameter);
            Assert.Equal("question-1", staleRenderedQuestion.RequestId);

            session.ReplacePendingQuestion("question-2");
            await WaitUntilAsync(
                () => control.FindControl<Button>("QuestionRejectButton")!.CommandParameter is TurnInlayQuestionRequestViewItem { RequestId: "question-2" },
                TimeSpan.FromSeconds(2));

            InvokeNonPublicHandler(
                control,
                "OnQuestionRejectClick",
                new Button { CommandParameter = staleRenderedQuestion },
                new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(2);

            Assert.Equal("question-2", session.PendingQuestion?.RequestId);
            Assert.Null(session.LastQuestionRejectRequestId);

            dismissButton = control.FindControl<Button>("QuestionRejectButton")!;
            InvokeNonPublicHandler(control, "OnQuestionRejectClick", dismissButton, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => session.LastQuestionRejectRequestId == "question-2", TimeSpan.FromSeconds(2));
            Assert.Null(session.PendingQuestion);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ApprovalManagerDoesNotRecordQuestionSubmitOrDismiss()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithQuestion("session-q", "question-q");
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(4);

            Assert.True(control.FindControl<Border>("QuestionCard")!.IsVisible);
            Assert.Empty(ReadProperty<IEnumerable<object>>(control.DataContext!, "ApprovalReviewItems"));

            var submitButton = control.FindControl<Button>("QuestionSubmitButton");
            submitButton!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => fakeSession.LastQuestionResponse is not null, TimeSpan.FromSeconds(2));
            Assert.Empty(ReadProperty<IEnumerable<object>>(control.DataContext!, "ApprovalReviewItems"));
            Assert.NotNull(fakeSession.LastQuestionResponse);

            var dismissSession = FakeSession.CreateWithQuestion("session-dismiss", "question-dismiss");
            await control.ResetAsync();
            control.Session = dismissSession;
            await WaitForLayoutAsync(4);
            var dismissButton = control.FindControl<Button>("QuestionRejectButton");
            dismissButton!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(2);
            Assert.Empty(ReadProperty<IEnumerable<object>>(control.DataContext!, "ApprovalReviewItems"));

            window.Close();
            await fakeSession.DisposeAsync();
            await dismissSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    private static TurnInlayApprovalHistoryRecord CreateApprovalHistoryRecord(
        string requestId,
        TurnInlayApprovalRecordStatus status,
        DateTimeOffset recordedAt)
    {
        var reply = status switch
        {
            TurnInlayApprovalRecordStatus.AllowedOnce => TurnInlayApprovalReply.Once,
            TurnInlayApprovalRecordStatus.AlwaysAllowed => TurnInlayApprovalReply.Always,
            TurnInlayApprovalRecordStatus.Rejected => TurnInlayApprovalReply.Reject,
            _ => (TurnInlayApprovalReply?)null,
        };
        return new TurnInlayApprovalHistoryRecord(
            requestId,
            "session-many",
            "edit",
            [$"src/{requestId}.cs", $"tests/{requestId}.cs"],
            $"tool-{requestId}",
            $"msg-{requestId}",
            status,
            recordedAt)
        {
            Reply = reply,
            ResolvedAtUtc = reply is null ? null : recordedAt,
        };
    }

    [Fact]
    public async Task ComposerShowsFileMentionLoadingAndEmptyStates()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            fakeSession.FileMentionOptions = [];
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");

            window.Show();
            await WaitForLayoutAsync(4);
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
            var child = new TurnInlaySessionReference("ses-child", "ses-test", "Child task", "Inspect child", "explore", null, "msg-rich", "call-child");
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages = [fakeSession.Messages[0] with { Parts = fakeSession.Messages[0].Parts.Append(new TurnInlayChildSessionMessagePart(child)).ToArray() }];
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsChildSessions = true, ChildSessions = [child] };
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            TurnInlaySessionNavigationRequest? request = null;
            control.SessionNavigationRequested += (_, args) => request = args.Request;

            window.Show();
            await WaitForTranscriptAsync(control);
            var message = Assert.Single(ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages"));
            var childBlock = ReadTranscriptBlocks(message).Single(block => string.Equals(ReadEnumName(block, "Kind"), "ChildSession", StringComparison.Ordinal));
            var open = new Button { CommandParameter = ReadProperty<object>(childBlock, "ChildSession") };
            InvokeNonPublicHandler(control, "OnChildSessionClick", open, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);

            Assert.NotNull(request);
            Assert.Equal("ses-child", request!.Target.SessionId);
            Assert.Equal("ses-test", request.Target.ParentSessionId);
            Assert.Equal("msg-rich", request.Target.SourceMessageId);
            Assert.Equal("call-child", request.Target.SourceToolCallId);
            Assert.Equal(TurnInlaySessionNavigationDirection.Specific, request.Direction);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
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
                RuntimeActions = [new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Fork, "Fork")],
            };
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            TurnInlaySessionNavigationRequest? request = null;
            control.SessionNavigationRequested += (_, args) => request = args.Request;

            window.Show();
            await WaitForLayoutAsync(4);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => button.IsVisible && Equals(button.Content, "Fork"));

            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(composer);
            composer!.Text = "/fork";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitForLayoutAsync(4);

            Assert.Equal(TurnInlayRuntimeActionKind.Fork, fakeSession.LastRuntimeAction);
            Assert.Null(fakeSession.LastRuntimeActionSourceMessageId);
            Assert.NotNull(request);
            Assert.Equal("ses-fork", request!.Target.SessionId);
            Assert.Equal("ses-test", request.Target.ParentSessionId);
            Assert.Equal("msg-rich", request.Target.SourceMessageId);
            Assert.Equal(string.Empty, composer.Text);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DirectRuntimeActionInvocationForwardsSourceMessageContext()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsRuntimeActions = true,
                RuntimeActions = [new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Fork, "Fork")],
            };
            var control = new AgentSessionView { Session = fakeSession };
            TurnInlaySessionNavigationRequest? request = null;
            control.SessionNavigationRequested += (_, args) => request = args.Request;

            await control.ExecuteRuntimeActionAsync(new TurnInlayRuntimeActionInvocation(TurnInlayRuntimeActionKind.Fork)
            {
                SourceMessageId = "msg-selected",
            });

            Assert.Equal(TurnInlayRuntimeActionKind.Fork, fakeSession.LastRuntimeAction);
            Assert.Equal("msg-selected", fakeSession.LastRuntimeActionSourceMessageId);
            Assert.NotNull(request);
            Assert.Equal("ses-fork", request!.Target.SessionId);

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
                RuntimeActions = [new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Share, "Share", RequiresHostPolicy: true)],
            };
            var control = new AgentSessionView { Session = fakeSession };
            SetNonPublicField(control, "_clipboardTextSetterOverride", (Func<string, CancellationToken, Task>)((text, _) =>
            {
                copied = text;
                return Task.CompletedTask;
            }));
            var window = new Window { Width = 900, Height = 700, Content = control };
            var externalOpenRequests = 0;
            control.ExternalOpenRequested += (_, _) => externalOpenRequests++;

            window.Show();
            await WaitForLayoutAsync(4);
            await control.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Share);
            await WaitForLayoutAsync(4);

            Assert.Null(fakeSession.LastRuntimeAction);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && string.Equals(block.Text, "Publish share link?", StringComparison.Ordinal));

            var confirm = window.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => button.IsVisible && Equals(button.Content, "Publish and copy"));
            Assert.NotNull(confirm);
            confirm!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);

            Assert.Equal(TurnInlayRuntimeActionKind.Share, fakeSession.LastRuntimeAction);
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
                RuntimeActions = [new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Share, "Share", RequiresHostPolicy: true)],
            };
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var externalOpenRequests = 0;
            control.ExternalOpenRequested += (_, _) => externalOpenRequests++;

            window.Show();
            await WaitForLayoutAsync(4);
            await control.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Share);
            await WaitForLayoutAsync(4);

            var cancel = window.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => button.IsEffectivelyVisible && AutomationProperties.GetName(button) == "Cancel share");
            Assert.NotNull(cancel);
            cancel!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);

            Assert.Null(fakeSession.LastRuntimeAction);
            Assert.Equal(0, externalOpenRequests);
            Assert.Equal("Share was cancelled before publishing.", ReadProperty<string>(control.DataContext!, "ShareNoticeText"));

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
                RuntimeActions = [new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Share, "Share", RequiresHostPolicy: true) { ShareUri = shareUri }],
            };
            var control = new AgentSessionView { Session = fakeSession };
            SetNonPublicField(control, "_clipboardTextSetterOverride", (Func<string, CancellationToken, Task>)((text, _) =>
            {
                copied = text;
                return Task.CompletedTask;
            }));
            var window = new Window { Width = 900, Height = 700, Content = control };
            var externalOpenRequests = 0;
            control.ExternalOpenRequested += (_, _) => externalOpenRequests++;

            window.Show();
            await WaitForLayoutAsync(4);
            await control.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Share);
            await WaitForLayoutAsync(4);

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
                RuntimeActions = [new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Share, "Share", RequiresHostPolicy: true)],
            };
            var control = new AgentSessionView { Session = fakeSession };
            SetNonPublicField(control, "_shareConsentAccepted", true);
            SetNonPublicField(control, "_clipboardTextSetterOverride", (Func<string, CancellationToken, Task>)((_, _) => throw new InvalidOperationException("clipboard blocked")));
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await WaitForLayoutAsync(4);
            await control.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Share);
            await WaitForLayoutAsync(4);

            Assert.Equal(TurnInlayRuntimeActionKind.Share, fakeSession.LastRuntimeAction);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text?.Contains("clipboard copy failed", StringComparison.OrdinalIgnoreCase) == true);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && string.Equals(block.Text, "https://share.example/failure", StringComparison.Ordinal));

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
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var window = new Window { Content = control };

            window.Show();
            await WaitForLayoutAsync(4);

            var button = control.FindControl<Button>("ApprovalOnceButton");
            Assert.NotNull(button);
            button!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);

            Assert.NotNull(fakeSession.LastApprovalDecision);
            Assert.Equal(TurnInlayApprovalReply.Once, fakeSession.LastApprovalDecision!.Reply);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerSendsPromptOnlyActiveRunFollowUpWithStopStillAvailable()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            fakeSession.SetStateForTest(TurnInlaySessionState.Running, "Working");
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsActiveRunPromptFollowUp = true };
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 360, Height = 700, Content = control };
            window.Show();
            await WaitForLayoutAsync(4);

            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var submitButton = control.FindControl<Button>("SubmitButton");
            var cancelButton = control.FindControl<Button>("CancelButton");
            Assert.NotNull(composer);
            Assert.NotNull(submitButton);
            Assert.NotNull(cancelButton);
            Assert.True(cancelButton!.IsEnabled);
            Assert.True(submitButton!.IsEnabled);
            Assert.Equal("Send", submitButton.Content);
            Assert.Equal("Stop", cancelButton.Content);
            Assert.Equal("Send follow-up to active run", ToolTip.GetTip(submitButton));
            Assert.Equal("Send follow-up to active run", AutomationProperties.GetName(submitButton));
            var submitBounds = GetBoundsRelativeTo(submitButton, control);
            var cancelBounds = GetBoundsRelativeTo(cancelButton, control);
            Assert.InRange(Math.Abs(submitBounds.Width - cancelBounds.Width), 0, 1.5);

            composer!.Text = "steer the active run";
            composer.CaretIndex = composer.Text.Length;
            submitButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => fakeSession.ActiveRunSubmitAsyncCallCount == 1, TimeSpan.FromSeconds(2));

            Assert.Equal(0, fakeSession.SubmitAsyncCallCount);
            Assert.Equal("steer the active run", fakeSession.LastActiveRunPromptSubmission?.Text);
            Assert.Equal(string.Empty, composer.Text);

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerPreservesActiveRunFollowUpDraftOnRejectionOrUnsupportedState()
    {
        await _session.Dispatch(async () =>
        {
            var attachment = new TurnInlayPromptAttachment("file:///C:/repo/active-run.md", "text/markdown", "active-run.md");
            var fakeSession = FakeSession.CreatePowerUser();
            fakeSession.SetStateForTest(TurnInlaySessionState.Running, "Working");
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsActiveRunPromptFollowUp = true };
            fakeSession.SubmitException = new InvalidOperationException("sidecar rejected follow-up");
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var errors = new List<string>();
            control.ErrorRaised += (_, e) => errors.Add(e.Message);
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var attachmentItems = control.FindControl<ItemsControl>("ComposerAttachmentItems");
            Assert.NotNull(composer);
            Assert.NotNull(attachmentItems);

            window.Show();
            await WaitForLayoutAsync(2);

            composer!.Text = "preserve me";
            composer.CaretIndex = composer.Text.Length;
            AddComposerAttachmentsForTest(control, [attachment]);
            await WaitForLayoutAsync(2);
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => errors.Count > 0, TimeSpan.FromSeconds(2));

            Assert.Contains(errors, error => error.Contains("sidecar rejected", StringComparison.OrdinalIgnoreCase));
            Assert.Equal("preserve me", composer.Text);
            Assert.True(attachmentItems!.IsVisible);
            Assert.Single((IEnumerable<object>)attachmentItems.ItemsSource!);
            Assert.Equal(1, fakeSession.ActiveRunSubmitAsyncCallCount);
            Assert.Equal(TurnInlayEditablePrompts.File(attachment), Assert.Single(fakeSession.LastActiveRunPromptSubmission!.Parts));

            fakeSession.SubmitException = null;
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsActiveRunPromptFollowUp = false };
            fakeSession.RaiseChanged(TurnInlaySessionChangeKind.Capabilities | TurnInlaySessionChangeKind.State);
            await WaitForLayoutAsync(2);
            errors.Clear();
            composer.Text = "unsupported preserve";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => errors.Count > 0, TimeSpan.FromSeconds(2));

            Assert.Contains(errors, error => error.Contains("Running", StringComparison.OrdinalIgnoreCase));
            Assert.Equal("unsupported preserve", composer.Text);
            Assert.True(attachmentItems.IsVisible);
            Assert.Single((IEnumerable<object>)attachmentItems.ItemsSource!);
            Assert.Equal(1, fakeSession.ActiveRunSubmitAsyncCallCount);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ActiveRunFollowUpDoesNotRouteStagedOrVisibleContext()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            fakeSession.SetStateForTest(TurnInlaySessionState.Running, "Working");
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsActiveRunPromptFollowUp = true,
                SupportsVisibleContextHistory = true,
            };
            var control = new AgentSessionView { Session = fakeSession };
            control.SetDraftText("active draft");

            var stagedError = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                control.StageContextAsync(new TurnInlayStagedContext("hidden context") { Label = "Hidden" }));
            var visibleError = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                control.AppendVisibleContextAsync(new TurnInlayVisibleContext("visible context") { Label = "Visible" }));

            Assert.Contains("Running", stagedError.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Running", visibleError.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0, fakeSession.StageContextAsyncCallCount);
            Assert.Equal(0, fakeSession.AppendVisibleContextAsyncCallCount);
            Assert.Equal(0, fakeSession.ActiveRunSubmitAsyncCallCount);
            Assert.Equal(0, fakeSession.SubmitAsyncCallCount);
            Assert.Null(fakeSession.LastStagedContext);
            Assert.Null(fakeSession.LastVisibleContext);
            Assert.Equal("active draft", control.GetDraftText());

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerBlocksSlashRuntimeActionAndShellBranchesDuringActiveRunFollowUp()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsActiveRunPromptFollowUp = true,
                SupportsRuntimeActions = true,
                RuntimeActions = [new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Compact, "Compact")],
            };
            fakeSession.SetStateForTest(TurnInlaySessionState.Running, "Working");
            var control = new AgentSessionView { Session = fakeSession };
            var errors = new List<string>();
            control.ErrorRaised += (_, e) => errors.Add(e.Message);
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(composer);

            composer!.Text = "/review branch";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => errors.Count > 0, TimeSpan.FromSeconds(2));
            Assert.Contains(errors, error => error.Contains("Slash commands", StringComparison.OrdinalIgnoreCase));
            Assert.Equal("/review branch", composer.Text);

            errors.Clear();
            composer.Text = "/compact";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => errors.Count > 0, TimeSpan.FromSeconds(2));
            Assert.Contains(errors, error => error.Contains("runtime actions", StringComparison.OrdinalIgnoreCase));
            Assert.Equal("/compact", composer.Text);

            errors.Clear();
            composer.Text = "/unknown branch";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => errors.Count > 0, TimeSpan.FromSeconds(2));
            Assert.Contains(errors, error => error.Contains("Slash commands", StringComparison.OrdinalIgnoreCase));
            Assert.Equal("/unknown branch", composer.Text);

            errors.Clear();
            composer.Text = "/new";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => errors.Count > 0, TimeSpan.FromSeconds(2));
            Assert.Contains(errors, error => error.Contains("Slash commands", StringComparison.OrdinalIgnoreCase));
            Assert.Equal("/new", composer.Text);

            errors.Clear();
            composer.Text = "!dotnet test";
            composer.CaretIndex = composer.Text.Length;
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));
            await WaitUntilAsync(() => errors.Count > 0, TimeSpan.FromSeconds(2));
            Assert.Contains(errors, error => error.Contains("Shell commands", StringComparison.OrdinalIgnoreCase));
            Assert.Equal("!dotnet test", composer.Text);

            Assert.Equal(0, fakeSession.ActiveRunSubmitAsyncCallCount);
            Assert.Equal(0, fakeSession.SubmitAsyncCallCount);
            Assert.Equal(0, fakeSession.StartNewConversationAsyncCallCount);
            Assert.Null(fakeSession.LastCommandInvocation);
            Assert.Null(fakeSession.LastRuntimeAction);
            Assert.Null(fakeSession.LastShellCommandInvocation);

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
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var attachment = new TurnInlayPromptAttachment("data:image/png;base64,AAA", "image/png", "clipboard.png");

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
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var submission = new TurnInlayPromptSubmission(string.Empty, Array.Empty<TurnInlayPromptAttachment>())
            {
                Parts = new TurnInlayPromptPart[]
                {
                    new TurnInlayPromptTextPart("Use "),
                    new TurnInlayPromptAgentMentionPart("explore", new("@explore", 4, 12)),
                },
            };

            await control.SubmitPromptAsync(submission);

            Assert.Equal(1, fakeSession.SubmitAsyncCallCount);
            Assert.NotNull(fakeSession.LastPromptSubmission);
            Assert.Equal(2, fakeSession.LastPromptSubmission!.Parts.Count);
            Assert.IsType<TurnInlayPromptAgentMentionPart>(fakeSession.LastPromptSubmission.Parts[1]);

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerCtrlTCyclesDefaultToNextVariantAndKeepsFocus()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            ConfigureVariantSelectionForTest(fakeSession, ["balanced", "deep"], null);
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(composer);

            window.Show();
            await WaitForLayoutAsync(4);
            composer!.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));

            await PressComposerKeyAsync(window, Key.T, KeyModifiers.Control);

            Assert.Equal("balanced", ReadProperty<TurnInlayModelSelection>(control.DataContext!, "DraftModel").Variant);
            Assert.Equal(0, fakeSession.SetVariantAsyncCallCount);
            Assert.Null(fakeSession.Capabilities.CurrentVariant);
            Assert.Null(control.CurrentRunTarget!.Model.Variant);
            Assert.True(composer.IsFocused);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerCtrlTWrapsLastVariantToDefaultNull()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            ConfigureVariantSelectionForTest(fakeSession, ["balanced", "deep"], "deep");
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(composer);

            window.Show();
            await WaitForLayoutAsync(4);
            composer!.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));

            await PressComposerKeyAsync(window, Key.T, KeyModifiers.Control);

            Assert.Null(ReadProperty<TurnInlayModelSelection>(control.DataContext!, "DraftModel").Variant);
            Assert.Equal(0, fakeSession.SetVariantAsyncCallCount);
            Assert.Equal("deep", fakeSession.Capabilities.CurrentVariant);
            Assert.Equal("deep", control.CurrentRunTarget!.Model.Variant);
            Assert.True(composer.IsFocused);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerCtrlTNoOpsWhenVariantSelectionUnavailable()
    {
        await _session.Dispatch(async () =>
        {
            var unsupportedSession = FakeSession.CreatePowerUser();
            ConfigureVariantSelectionForTest(unsupportedSession, ["balanced", "deep"], null, supportsVariantSelection: false);
            var unsupportedControl = new AgentSessionView { Session = unsupportedSession };
            var unsupportedWindow = new Window { Width = 900, Height = 700, Content = unsupportedControl };
            var unsupportedComposer = unsupportedControl.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(unsupportedComposer);

            unsupportedWindow.Show();
            await WaitForLayoutAsync(4);
            var unsupportedKey = CreateComposerKeyArgs(Key.T, KeyModifiers.Control);
            InvokeNonPublicHandler(unsupportedControl, "OnComposerKeyDown", unsupportedComposer, unsupportedKey);
            await WaitForLayoutAsync(2);

            Assert.False(unsupportedKey.Handled);
            Assert.Equal(0, unsupportedSession.SetVariantAsyncCallCount);

            unsupportedWindow.Close();
            await unsupportedControl.ResetAsync();
            await unsupportedSession.DisposeAsync();

            var emptyVariantSession = FakeSession.CreatePowerUser();
            ConfigureVariantSelectionForTest(emptyVariantSession, [], null);
            var emptyVariantControl = new AgentSessionView { Session = emptyVariantSession };
            var emptyVariantWindow = new Window { Width = 900, Height = 700, Content = emptyVariantControl };
            var emptyVariantComposer = emptyVariantControl.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(emptyVariantComposer);

            emptyVariantWindow.Show();
            await WaitForLayoutAsync(4);
            var emptyVariantKey = CreateComposerKeyArgs(Key.T, KeyModifiers.Control);
            InvokeNonPublicHandler(emptyVariantControl, "OnComposerKeyDown", emptyVariantComposer, emptyVariantKey);
            await WaitForLayoutAsync(2);

            Assert.False(emptyVariantKey.Handled);
            Assert.Equal(0, emptyVariantSession.SetVariantAsyncCallCount);

            emptyVariantWindow.Close();
            await emptyVariantControl.ResetAsync();
            await emptyVariantSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerCtrlTNoOpsWhenOperatorInputIsBlocked()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            ConfigureVariantSelectionForTest(fakeSession, ["balanced", "deep"], null);
            var control = new AgentSessionView
            {
                Session = fakeSession,
                AllowUserInput = false,
            };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(composer);

            window.Show();
            await WaitForLayoutAsync(4);

            var blockedKey = CreateComposerKeyArgs(Key.T, KeyModifiers.Control);
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, blockedKey);
            await WaitForLayoutAsync(2);

            Assert.False(blockedKey.Handled);
            Assert.Equal(0, fakeSession.SetVariantAsyncCallCount);
            Assert.Null(fakeSession.LastSelectedVariant);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerCtrlTNoOpsWhileSuggestionsOrPreeditAreActive()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            ConfigureVariantSelectionForTest(fakeSession, ["balanced", "deep"], null);
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var suggestions = control.FindControl<ItemsControl>("ComposerSuggestionItems");
            Assert.NotNull(composer);
            Assert.NotNull(suggestions);

            window.Show();
            await WaitForLayoutAsync(4);
            composer!.Text = "/";
            composer.CaretIndex = composer.Text.Length;
            await WaitUntilAsync(() => ((IEnumerable<object>)suggestions!.ItemsSource!).Any(), TimeSpan.FromSeconds(2));

            var suggestionsKey = CreateComposerKeyArgs(Key.T, KeyModifiers.Control);
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, suggestionsKey);
            await WaitForLayoutAsync(2);

            Assert.False(suggestionsKey.Handled);
            Assert.Equal(0, fakeSession.SetVariantAsyncCallCount);

            composer.Text = "preedit draft";
            composer.CaretIndex = composer.Text.Length;
            await WaitUntilAsync(() => !((IEnumerable<object>)suggestions.ItemsSource!).Any(), TimeSpan.FromSeconds(2));
            var presenter = Assert.Single(composer.GetVisualDescendants().OfType<TextPresenter>());
            presenter.SetCurrentValue(TextPresenter.PreeditTextProperty, "ni");

            var preeditKey = CreateComposerKeyArgs(Key.T, KeyModifiers.Control);
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, preeditKey);
            await WaitForLayoutAsync(2);

            Assert.False(preeditKey.Handled);
            Assert.Equal(0, fakeSession.SetVariantAsyncCallCount);
            presenter.SetCurrentValue(TextPresenter.PreeditTextProperty, string.Empty);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerCtrlTRequiresExactControlModifier()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            ConfigureVariantSelectionForTest(fakeSession, ["balanced", "deep"], null);
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(composer);

            window.Show();
            await WaitForLayoutAsync(4);

            var controlShift = CreateComposerKeyArgs(Key.T, KeyModifiers.Control | KeyModifiers.Shift);
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, controlShift);
            var controlAlt = CreateComposerKeyArgs(Key.T, KeyModifiers.Control | KeyModifiers.Alt);
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, controlAlt);
            await WaitForLayoutAsync(2);

            Assert.False(controlShift.Handled);
            Assert.False(controlAlt.Handled);
            Assert.Equal(0, fakeSession.SetVariantAsyncCallCount);
            Assert.Null(fakeSession.LastSelectedVariant);

            window.Close();
            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerCtrlTSelectsExplicitDefaultVariantDistinctFromControlDefault()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreatePowerUser();
            ConfigureVariantSelectionForTest(fakeSession, ["Default", "low"], null);
            var control = new AgentSessionView { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(composer);

            window.Show();
            await WaitForLayoutAsync(4);
            composer!.Focus();
            await WaitUntilAsync(() => composer.IsFocused, TimeSpan.FromSeconds(2));

            await PressComposerKeyAsync(window, Key.T, KeyModifiers.Control);

            Assert.Equal("Default", ReadProperty<TurnInlayModelSelection>(control.DataContext!, "DraftModel").Variant);
            Assert.Equal(0, fakeSession.SetVariantAsyncCallCount);
            Assert.Null(fakeSession.Capabilities.CurrentVariant);
            Assert.Null(control.CurrentRunTarget!.Model.Variant);
            Assert.True(composer.IsFocused);

            window.Close();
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
            var control = new AgentSessionView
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
            await WaitForLayoutAsync(4);

            Assert.True(enter.Handled);
            Assert.Equal(1, fakeSession.SubmitAsyncCallCount);
            Assert.Equal(string.Empty, composer.Text);

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerEnterKeepsNextDraftTypedBeforeSubmitCompletes()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.SubmitStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            fakeSession.SubmitRelease = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var promptSubmitted = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            control.PromptSubmitted += (_, text) => promptSubmitted.TrySetResult(text);

            var composer = control.FindControl<TextBox>("ComposerTextBox");
            Assert.NotNull(composer);
            composer!.Text = "first prompt";
            composer.CaretIndex = composer.Text.Length;
            composer.SelectionStart = composer.CaretIndex;
            composer.SelectionEnd = composer.CaretIndex;

            var enter = CreateEnterKeyArgs(KeyModifiers.None);
            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, enter);

            await fakeSession.SubmitStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
            Assert.True(enter.Handled);
            Assert.Equal("first prompt", fakeSession.LastSubmittedText);
            Assert.Equal(string.Empty, composer.Text);

            composer.Text = "n";
            composer.CaretIndex = composer.Text.Length;
            fakeSession.SubmitRelease.SetResult(true);

            Assert.Equal("first prompt", await promptSubmitted.Task.WaitAsync(TimeSpan.FromSeconds(2)));
            await WaitForLayoutAsync(1);
            Assert.Equal("n", composer.Text);

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ComposerSubmitFailureRestoresDraftOnlyWhenUneditedSinceClear()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.SubmitException = new InvalidOperationException("prompt failed");
            fakeSession.SubmitStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            fakeSession.SubmitRelease = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var control = new AgentSessionView
            {
                Session = fakeSession,
            };
            var errors = new List<string>();
            control.ErrorRaised += (_, args) => errors.Add(args.Message);

            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var attachmentItems = control.FindControl<ItemsControl>("ComposerAttachmentItems");
            Assert.NotNull(composer);
            Assert.NotNull(attachmentItems);
            AddComposerAttachmentsForTest(control, [new TurnInlayPromptAttachment("file:///C:/repo/a.txt", "text/plain", "a.txt")]);
            composer!.Text = "failed prompt";
            composer.CaretIndex = composer.Text.Length;

            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));

            await fakeSession.SubmitStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
            Assert.Equal(string.Empty, composer.Text);
            Assert.False(attachmentItems!.IsVisible);

            fakeSession.SubmitRelease.SetResult(true);

            await WaitUntilAsync(() => errors.Count == 1, TimeSpan.FromSeconds(2));
            Assert.Equal("failed prompt", composer.Text);
            Assert.True(attachmentItems.IsVisible);

            errors.Clear();
            fakeSession.SubmitStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            fakeSession.SubmitRelease = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            composer.Text = "second failed prompt";
            composer.CaretIndex = composer.Text.Length;

            InvokeNonPublicHandler(control, "OnComposerKeyDown", composer, CreateEnterKeyArgs(KeyModifiers.None));

            await fakeSession.SubmitStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
            Assert.Equal(string.Empty, composer.Text);

            composer.Text = "n";
            composer.CaretIndex = composer.Text.Length;
            fakeSession.SubmitRelease.SetResult(true);

            await WaitUntilAsync(() => errors.Count == 1, TimeSpan.FromSeconds(2));
            Assert.Equal("n", composer.Text);
            Assert.False(attachmentItems.IsVisible);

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
            var control = new AgentSessionView();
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
            var control = new AgentSessionView();
            var composer = control.FindControl<TextBox>("ComposerTextBox");
            var attachButton = control.FindControl<Button>("AttachButton");
            var submitButton = control.FindControl<Button>("SubmitButton");
            var attachments = control.FindControl<ItemsControl>("ComposerAttachmentItems");

            Assert.NotNull(composer);
            Assert.NotNull(attachButton);
            Assert.NotNull(submitButton);
            Assert.NotNull(attachments);
            Assert.Contains("paste files/images", composer!.PlaceholderText, StringComparison.OrdinalIgnoreCase);
            Assert.NotEqual("Attach", attachButton!.Content);
            Assert.Equal("Attach prompt file", AutomationProperties.GetName(attachButton));
            Assert.Equal("Attach prompt file", ToolTip.GetTip(attachButton));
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
            var fakeSession = FakeSession.CreateWithState(TurnInlaySessionState.Running, statusText: "Running");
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
            var errors = new List<string>();
            var errorRaised = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            control.ErrorRaised += (_, args) =>
            {
                errors.Add(args.Message);
                errorRaised.TrySetResult();
            };
            control.SetDraftText("Blocked prompt");

            window.Show();
            await WaitForLayoutAsync(4);

            var submitButton = control.FindControl<Button>("SubmitButton");
            var composer = control.FindControl<TextBox>("ComposerTextBox");

            Assert.NotNull(submitButton);
            Assert.NotNull(composer);
            Assert.False(submitButton!.IsEnabled);

            InvokeNonPublicHandler(control, "OnSubmitClick", submitButton, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await errorRaised.Task.WaitAsync(TimeSpan.FromSeconds(2));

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

    private static void ConfigureVariantSelectionForTest(
        FakeSession session,
        IReadOnlyList<string> availableVariants,
        string? currentVariant,
        bool supportsVariantSelection = true)
    {
        var currentModel = session.Capabilities.CurrentModel;
        session.Capabilities = session.Capabilities with
        {
            SupportsVariantSelection = supportsVariantSelection,
            AvailableVariants = availableVariants,
            AvailableModels = session.Capabilities.AvailableModels.Select(model =>
                model.ProviderId == currentModel?.ProviderId && model.ModelId == currentModel?.ModelId
                    ? model with { Variants = availableVariants } : model).ToArray(),
            CurrentVariant = currentVariant,
            CurrentModel = currentModel is null
                ? null
                : new TurnInlayModelSelection(currentModel.ProviderId, currentModel.ModelId, currentVariant),
        };
    }

    private static KeyEventArgs CreateComposerKeyArgs(Key key, KeyModifiers modifiers = KeyModifiers.None)
    {
        return new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = key,
            KeyModifiers = modifiers,
        };
    }

    private static async Task PressComposerKeyAsync(Window window, Key key, KeyModifiers modifiers = KeyModifiers.None)
    {
        var rawModifiers = RawInputModifiers.None;
        if (modifiers.HasFlag(KeyModifiers.Shift))
        {
            rawModifiers |= RawInputModifiers.Shift;
        }

        if (modifiers.HasFlag(KeyModifiers.Control))
        {
            rawModifiers |= RawInputModifiers.Control;
        }

        if (modifiers.HasFlag(KeyModifiers.Alt))
        {
            rawModifiers |= RawInputModifiers.Alt;
        }

        window.KeyPress(key, rawModifiers, default, null);
        await WaitForLayoutAsync(2);
    }

    private static TextBlock GetVisibleComposerSelectorText(Control selector)
    {
        return Assert.Single(selector.GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(block => IsEffectivelyVisible(block) && !string.IsNullOrWhiteSpace(block.Text)));
    }

    private static void AssertComposerSelectorTextBaselinesAligned(ComboBox agentPicker, Button runTargetButton, Visual ancestor, double tolerance)
    {
        var agentText = GetVisibleComposerSelectorText(agentPicker);
        var runTargetText = GetVisibleComposerSelectorText(runTargetButton);
        var agentBounds = GetBoundsRelativeTo(agentText, ancestor);
        var runTargetBounds = GetBoundsRelativeTo(runTargetText, ancestor);

        Assert.InRange(Math.Abs(agentText.LineHeight - runTargetText.LineHeight), 0, tolerance);
        Assert.InRange(Math.Abs(agentBounds.Top - runTargetBounds.Top), 0, tolerance);
        Assert.InRange(Math.Abs(agentBounds.Height - runTargetBounds.Height), 0, tolerance);
    }
}
